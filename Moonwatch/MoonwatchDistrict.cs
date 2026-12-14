using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private readonly HashSet<string> background = new HashSet<string>();
        private Transform oldRadio, powerLine;
        private bool mixing, reedsStartled;
        private float broadcastUntil, nextCall, nextBark, nextDrop, nextLocate;
        private float relayDue = float.PositiveInfinity;
        private int nextPole;
        private Volume darkRoom;
        private VolumeProfile nightProfile;
        private string lightRegion;
        private Camera roomCamera;
        private Color savedBackdrop;
        private CameraClearFlags savedClear;
        private Renderer roomFog;
        private bool savedFogOff;

        private void SetUnderground(bool inside)
        {
            if (!inside)
            {
                if (roomFog) roomFog.forceRenderingOff = savedFogOff;
                roomFog = null;
                if (roomCamera)
                {
                    roomCamera.clearFlags = savedClear;
                    roomCamera.backgroundColor = savedBackdrop;
                }
                roomCamera = null;
                return;
            }
            if (roomCamera || !GameCamera.Instance) return;
            roomCamera = GameCamera.Instance.renderCamera;
            if (!roomCamera) return;
            savedBackdrop = roomCamera.backgroundColor;
            savedClear = roomCamera.clearFlags;
            roomCamera.backgroundColor = Color.black;
            roomCamera.clearFlags = CameraClearFlags.SolidColor;
            // 远景雾由相机前的 SunFogEntry 绘制，单改清屏色仍能看到亮天。
            // 只在副图屏蔽本相机的雾层，不改玩家选项或其他相机。
            var fog = roomCamera.GetComponentInChildren<SunFogEntry>(true);
            roomFog = fog ? fog.GetComponent<Renderer>() : null;
            if (roomFog)
            {
                savedFogOff = roomFog.forceRenderingOff;
                roomFog.forceRenderingOff = true;
            }
        }
        private float daylight = 1;
        private readonly List<Light> hopperLamps = new List<Light>();
        internal bool HasTunnelChart { get; private set; }

        private void BindDistrict()
        {
            mixing = states != null && states.HasMotion("mixer") && rng.Next(2) == 0;
            powerLine = root.transform.Find("Markers/PowerLine");
            if (states == null) return;
            var hopper = root.transform.Find("Navigation/conveyor/Map/hopper");
            if (hopper)
                foreach (Transform point in hopper)
                {
                    Vector3 at = ResolveFeet("conveyor", point.localPosition + Vector3.right * 1450);
                    var mount = new GameObject("MoonwatchHopperLight").transform;
                    mount.SetParent(root.transform, false);
                    mount.position = at + Vector3.up * 2.4f;
                    var light = mount.gameObject.AddComponent<Light>();
                    light.range = 6;
                    light.intensity = 4;
                    light.color = new Color(1, .76f, .42f);
                    light.enabled = false;
                    hopperLamps.Add(light);
                }
            oldRadio = root.transform.Find("Markers/Interact/air_radio");
            if (oldRadio) MoonwatchDevices.Bind(oldRadio, 1,
                () => L10n.T("播放防空演习录音", "Play the air raid drill"),
                () => IsReady && region == "air_raid" && broadcastUntil == 0, PlayRecording);
            var chart = root.transform.Find("Markers/Interact/air_chart");
            if (chart) MoonwatchDevices.Bind(chart, 1, () => L10n.T("看地道图", "Read the tunnel map"),
                () => IsReady && region == "air_raid" && !HasTunnelChart,
                () => { HasTunnelChart = true; map?.RevealTunnel(); });
        }

        private void PlayRecording()
        {
            if (broadcastUntil > 0 || !oldRadio) return;
            broadcastUntil = elapsed + 40;
            sounds.Play("air_drill", oldRadio);
            CallTunnel();
        }

        private void CallTunnel()
        {
            nextCall = elapsed + 2;
            Noise(oldRadio, 110);
            foreach (Post p in posts)
            {
                if (p.Region != "air_raid" || p.Dead) continue;
                if (p.Sleeping) SetSleep(p, false);
                Rouse(p);
                if (p.Alive && p.AI && !p.AI.searchedEnemy) p.AI.MoveToPos(oldRadio.position);
            }
        }

        private static bool NearDistrict(Vector3 at, float x, float z, float radius)
        {
            float dx = x - at.x, dz = z - at.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        private bool AtMixer(Vector3 at)
        {
            return region == "main" && NearDistrict(at, 35.3f, 75, 15);
        }

        // 环境底声跟随听者，边界切换才开停。机器声、广播、脚步另由现场挂点发出。
        private void Ambient(string name, bool on, Transform source = null)
        {
            if (on)
            {
                if (background.Add(name)) sounds.Play(name, source ? source : player.transform, true);
            }
            else if (background.Remove(name)) sounds.Stop(name);
        }

        private void TickDistrictSound()
        {
            Vector3 at = player.transform.position;
            bool outside = region == "main";
            bool peak = FloodPhase == "peak";
            bool low = outside && at.x >= 70 && at.x <= 159 && at.z >= -5 && at.z < 140;
            bool market = outside && InsideMarket(at);
            bool museum = outside && at.x >= 396 && at.x <= 418 && at.z >= -265 && at.z <= -207;
            bool model = outside && modelGate && NearDistrict(at, modelGate.position.x, modelGate.position.z, 20);
            bool station = outside && MoonwatchMap.InStation(at);
            bool conveyor = region == "conveyor";
            bool basement = region == "soundstage";
            bool observation = region.StartsWith("obs", System.StringComparison.Ordinal);
            bool outOfPower = elapsed < blackout && (museum || model);
            bool cinema = outside && at.x > 160 && at.x < 175 && at.z > 22 && at.z < 34 && world.Sheltered(at);
            if (region != lightRegion)
            {
                lightRegion = region;
                SetUnderground(!outside);
                foreach (var lamp in hopperLamps) lamp.enabled = conveyor;
                var marker = root.transform.Find("Navigation/" + region + "/Map");
                var dim = marker ? marker.Find("dim") : null;
                daylight = dim ? dim.localPosition.y : marker && (marker.Find("blackout") || marker.Find("hopper"))
                    ? 0 : marker && marker.Find("dark") ? .12f : 1;
            }
            SetDarkRoom(outOfPower || cinema || region == "air_raid" || region == "G" && tripped);

            Ambient("dam_hum_loop", outside && at.z >= 110 && at.z <= 200 && at.x >= -25 && at.x <= 250 || surface == "gallery");
            Ambient("tailwater_loop", low && at.z > 62 || region == "tunnel" && FloodPhase == "warning");
            Ambient("rapids_loop", peak && floodRemaining <= 177 && (low || region == "tunnel"));
            Ambient("mixer_loop", mixing && AtMixer(at), mixing ? states.Mover("mixer") : null);
            Ambient("kiln_loop", outside && NearDistrict(at, -117, 59, 48));
            Ambient("bandsaw_loop", outside && NearDistrict(at, -188, -336, 28));
            Ambient("crusher_loop", conveyor && kiln);
            Ambient("belt_loop", conveyor);
            Ambient("belt_ride_loop", conveyor && MoonwatchRooms.BeltEnd(at.x - 1450, at.z) > 0);
            Ambient("market_loop", market && !marketClosed && (!NightShift() || NearDistrict(at, 44, -170, 17)));
            Ambient("river_loop", outside && at.z < -35 && at.x >= 62 && at.x <= 127);
            Ambient("auto_guide_loop", !outOfPower && model && elapsed >= modelUntil);
            Ambient("aircon_loop", !outOfPower && (museum || model));
            Ambient("dish_loop", station && NearDistrict(at, 375, 113, 32));
            Ambient("current_loop", station);
            Ambient("wall_wind_loop", station && (surface == "tower" || !NearDistrict(at, 350, 95, 40)));
            Ambient("range_tube_loop", observation);
            Ambient("studio_fan_loop", basement);

            if (basement && at.x > 1655 && elapsed >= nextDrop)
            {
                nextDrop = elapsed + 9;
                sounds.Play("darkroom_drip", player.transform);
            }
            if (outside && NightShift() && at.z < -110 && at.x > -20 && at.x < 244 && elapsed >= nextBark)
            {
                nextBark = elapsed + 58;
                sounds.Play("dog", root.transform.Find("Markers/POI/field-87"));
            }
            if (!reedsStartled && outside && NearDistrict(at, 80, 8, 8))
            {
                reedsStartled = true;
                sounds.Play("reed_flock", player.transform);
            }
            Post guide;
            if (outOfPower && elapsed >= nextLocate && chiefs.TryGetValue("jinlaba", out guide) && guide.Alive)
            {
                nextLocate = elapsed + 6;
                sounds.Play("locator", guide.Actor.transform);
                Rally(Role.Museum, at, 3, 6);
            }
            if (oldRadio && elapsed < broadcastUntil && elapsed >= nextCall) CallTunnel();
            if (powerLine && elapsed >= relayDue && nextPole < powerLine.childCount)
            {
                Transform pole = powerLine.GetChild(nextPole++);
                show?.Cue("power_on", 2, pole.position, 1);
                sounds.Play("pole_relay", pole);
                relayDue = elapsed + .2f;
            }
        }

        // 使用本场景私有的官方 LightControl，仅遮蔽日光和环境光，手电、应急灯仍独立照明。
        private void SetDarkRoom(bool dim)
        {
            float weight = dim ? 1 : 1 - daylight;
            world.SetRoomBlackout(weight > 0);
            if (!darkRoom)
            {
                if (weight <= 0) return;
                var camera = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : null;
                if (!camera) return;
                var data = camera.GetComponent<UniversalAdditionalCameraData>();
                int mask = data ? data.volumeLayerMask.value : 1;
                var go = new GameObject("MoonwatchBlackout");
                go.transform.SetParent(root.transform, false);
                for (int i = 0; i < 32; i++)
                    if ((mask & (1 << i)) != 0) { go.layer = i; break; }
                darkRoom = go.AddComponent<Volume>();
                float priority = 1;
                foreach (var volume in FindObjectsOfType<Volume>())
                    if (volume != darkRoom && volume.priority >= priority) priority = volume.priority + 1;
                darkRoom.priority = priority;
                darkRoom.isGlobal = true;
                darkRoom.sharedProfile = nightProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                var light = nightProfile.Add<SodaCraft.LightControl>(false);
                light.enable.Override(true);
                light.sunIntensity.Override(0);
                light.skyColor.Override(Color.black);
                light.equatorColor.Override(Color.black);
                light.groundColor.Override(Color.black);
                light.fowColor.Override(Color.black);
                light.SodaLightTint.Override(Color.black);
            }
            darkRoom.weight = weight;
        }

        private void ClearDistrict()
        {
            SetUnderground(false);
            background.Clear();
            world?.SetRoomBlackout(false);
            if (darkRoom)
            {
                darkRoom.weight = 0;
                darkRoom.enabled = false;
                darkRoom.sharedProfile = null;
                Destroy(darkRoom.gameObject);
            }
            if (nightProfile)
            {
                foreach (var component in nightProfile.components) Destroy(component);
                Destroy(nightProfile);
            }
        }
    }
}
