using System.Collections.Generic;
using UnityEngine;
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
        private string lightRegion;
        private Camera roomCamera;
        private Color savedBackdrop;
        private CameraClearFlags savedClear;
        private Renderer roomFog;
        private bool savedFogOff;
        private readonly HashSet<ParticleSystemRenderer> weatherParticles = new HashSet<ParticleSystemRenderer>();
        private readonly Dictionary<Renderer, bool> exteriorWeather = new Dictionary<Renderer, bool>();

        // 本趟的 GameCamera 下有雨、雪和两组风暴。官方会停用粒子，绑定时也要收进来。
        private void BindExteriorWeather()
        {
            var camera = GameCamera.Instance;
            if (!camera || camera.gameObject.scene != entryScene) return;
            foreach (var effect in camera.GetComponentsInChildren<WeatherFxControl>(true))
            {
                if (!effect.onlyOutDoor || effect.rainyFxParticles == null) continue;
                foreach (var system in effect.rainyFxParticles)
                {
                    if (!system) continue;
                    foreach (var particle in system.GetComponentsInChildren<ParticleSystemRenderer>(true))
                        weatherParticles.Add(particle);
                }
            }
        }

        // 进屋时记下原值，出门还回去；屋里反复调用、副图之间换层都沿用同一份快照。
        private void SetInteriorWeather(bool inside)
        {
            if (!inside)
            {
                foreach (var pair in exteriorWeather)
                    if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
                exteriorWeather.Clear();
                return;
            }
            foreach (var particle in weatherParticles)
            {
                if (!particle || exteriorWeather.ContainsKey(particle)) continue;
                exteriorWeather.Add(particle, particle.forceRenderingOff);
                particle.forceRenderingOff = true;
            }
        }

        private void SetUnderground(bool inside)
        {
            var camera = inside && GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if (camera != roomCamera || !inside)
            {
                if (roomFog) roomFog.forceRenderingOff = savedFogOff;
                if (roomCamera)
                {
                    roomCamera.clearFlags = savedClear;
                    roomCamera.backgroundColor = savedBackdrop;
                }
                roomFog = null;
                roomCamera = camera;
                if (!roomCamera) return;
                savedBackdrop = roomCamera.backgroundColor;
                savedClear = roomCamera.clearFlags;
            }
            if (!roomCamera) return;
            roomCamera.backgroundColor = Color.black;
            roomCamera.clearFlags = CameraClearFlags.SolidColor;
            // 远景雾由相机前的 SunFogEntry 绘制，单改清屏色仍能看到亮天。
            // 只在副图屏蔽本相机的雾层，不改玩家选项或其他相机。
            if (!roomFog)
            {
                var fog = roomCamera.GetComponentInChildren<SunFogEntry>(true);
                roomFog = fog ? fog.GetComponent<Renderer>() : null;
                if (roomFog) savedFogOff = roomFog.forceRenderingOff;
            }
            if (roomFog) roomFog.forceRenderingOff = true;
        }
        private readonly List<Light> hopperLamps = new List<Light>();
        // 副图的灯位表与房灯、主图夜灯，都是官方点光；Session.Build 创建、Cleanup 释放。
        private MoonwatchLamps lamps;
        private MoonwatchNightLamps nightLamps;
        private float litTo = float.PositiveInfinity;
        /// <summary>副图的底光、停电和手电。第一次用到时建，ClearDistrict 释放。</summary>
        private MoonwatchInteriorLight gloom;
        /// <summary>人在放映厅里：映亮座位的那盏灯只在这时点（<see cref="CastFilm"/>）。</summary>
        private bool inCinema;

        private void LightStreets()
        {
            nightLamps = new MoonwatchNightLamps(root.transform);
            lamps.Join(nightLamps);
        }
        internal bool HasTunnelChart { get; private set; }

        private void BindDistrict()
        {
            BindExteriorWeather();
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
            bool museum = InMuseum(at);
            bool model = InModelRoom(at);
            bool station = outside && MoonwatchMap.InStation(at);
            bool conveyor = region == "conveyor";
            bool basement = region == "soundstage";
            bool observation = region.StartsWith("obs", System.StringComparison.Ordinal);
            bool outOfPower = elapsed < blackout && (museum || model);
            ApplyRegionLighting(at);

            Ambient("dam_hum_loop", outside && at.z >= 110 && at.z <= 200 && at.x >= -25 && at.x <= 250 || surface == "gallery");
            Ambient("tailwater_loop", low && at.z > 62 || region == "tunnel" && FloodPhase == "warning");
            Ambient("rapids_loop", peak && floodRemaining <= 177 && (low || region == "tunnel"));
            Ambient("mixer_loop", mixing && AtMixer(at), mixing ? states.Mover("mixer") : null);
            Ambient("kiln_loop", outside && NearDistrict(at, -117, 59, 48));
            Ambient("kiln_fire_loop", outside && kilnOpen && NearDistrict(at, -88, 64, 48));
            Ambient("bandsaw_loop", outside && NearDistrict(at, -188, -336, 28));
            Ambient("crusher_loop", conveyor && kilnAtStart);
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
        }

        private void TickPowerLine()
        {
            if (!powerLine || nextPole >= powerLine.childCount)
            {
                relayDue = float.PositiveInfinity;
                return;
            }
            Transform pole = powerLine.Find("pole_" + (++nextPole).ToString("D2"));
            relayDue += .2f;
            // 坝顶路灯跟着电杆一盏盏亮过去。
            litTo = pole && nextPole < powerLine.childCount ? pole.position.x : float.NegativeInfinity;
            if (!pole)
            {
                ModBehaviour.DevLog("[Moonwatch] 缺电杆 " + nextPole);
                return;
            }
            show?.Cue("power_on", 2, pole.position, 1);
            sounds.Play("pole_relay", pole);
        }

        private bool InMuseum(Vector3 at)
        {
            return region == "main" && at.x >= 396 && at.x <= 418 && at.z >= -265 && at.z <= -207;
        }

        private bool InModelRoom(Vector3 at)
        {
            return region == "main" && modelGate && NearDistrict(at, modelGate.position.x, modelGate.position.z, 20);
        }

        // 换层当帧就要换背景，不能等下一次守备和环境声轮询。
        private void ApplyRegionLighting(Vector3 at)
        {
            bool outside = region == "main";
            bool outOfPower = elapsed < blackout && (InMuseum(at) || InModelRoom(at));
            SetUnderground(!outside);
            bool cinema = outside && at.x > 160 && at.x < 175 && at.z > 22 && at.z < 34 && world.Sheltered(at);
            bool changedCinema = inCinema != cinema;
            inCinema = cinema;
            // 切层落脚会在上一帧的屋顶和放映状态下先画一次。同步处理厅门两侧，不推进放映机或战斗时钟。
            if (changedCinema)
            {
                if (cinema)
                {
                    world.Focus(at, states?.Revision ?? 0, false);
                    foreach (var lamp in fixtures)
                        if (lamp.Projector && lamp.Hits < 3 && lamp.Head) RefreshFilm(lamp);
                }
                else screenGlow?.Hide();
            }
            // 副图和主图的楼里都收掉雨丝：官方的雨挂在镜头上，不认图里自己盖的房子。
            SetInteriorWeather(!outside || world.Inside);
            if (region != lightRegion)
            {
                lightRegion = region;
                finish?.Show(region);
                foreach (var lamp in hopperLamps) lamp.enabled = region == "conveyor";
            }
            // 卫队长拉闸：先黑透三秒，再亮起红色应急灯。
            bool cut = region == "G" && tripped, alarm = tripped && elapsed >= blackoutUntil;
            outOfPower |= cut;
            if (gloom == null) gloom = new MoonwatchInteriorLight(world);
            // 拉闸以后水轮机层、尾水层的灯也全灭，底光跟着用没送电那一档，不然比从没送过电还黑。
            gloom.Set(region, outOfPower || cinema, outOfPower, Powered && !tripped, cut && alarm);
            float night = MoonwatchNightLamps.Night((float)GameClock.TimeOfDay.TotalHours);
            if (outside) nightLamps?.Refresh(night, Powered, powerLine ? litTo : float.NegativeInfinity, TourLit);
            lamps?.Apply(region, at, Powered, tripped, alarm, InspectionUnit);
            show?.Relight(lamps != null ? lamps.Share : Vector3.one);
            lamps?.Enter(at, outside && !outOfPower && !cinema, Powered, night);
        }

        private void ClearDistrict()
        {
            if (gloom != null) gloom.Dispose();
            gloom = null;
            SetUnderground(false);
            SetInteriorWeather(false);
            weatherParticles.Clear();
            background.Clear();
            world?.SetRoomBlackout(false);
        }
    }
}
