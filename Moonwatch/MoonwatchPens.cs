using System;
using BossRush.Utils;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Pen
        {
            internal Transform Gate;
            internal int Number;
            internal bool Occupied, Open, Busy, Spawned, Finished;
            internal float Released, Retry, CalledUntil, ExitOrder;
            internal bool Leaving;
            internal Vector3 Escape;
            internal CharacterMainControl Animal;
            internal BestiaryRaid Owner;
        }

        private Pen[] pens = new Pen[6];
        private bool vanLeaving;
        private bool coldOpen, switchPulled, rang, trailsPrepared;
        private float nextWhistle;
        private int placedOnTrail;
        private int rescueKills;
        private float penAlarm = float.PositiveInfinity;
        private Transform penSwitch, coldDoor;

        private void BindPens()
        {
            for (int i = 0; i < pens.Length; i++)
            {
                var gate = root.transform.Find("Markers/Interact/field-" + (48 + i));
                var pen = new Pen { Gate = gate, Number = i + 1, Occupied = i == 5 || rng.Next(100) < 70 };
                pens[i] = pen;
                var host = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MoonwatchDeviceInteractable>(
                    gate, "OpenPen", Vector3.up * .9f, x =>
                    {
                        SetPenReach(x);
                        x.Bind(gate.name, 2, () => PenName(pen),
                            () => IsReady && region == "main" && (!pen.Open || HasReading(gate)),
                            () => OpenPen(pen));
                        GroupAt(gate, x);
                    });
                if (!host) throw new InvalidOperationException(gate.name);
            }
            if (states?.Current("outer.van") == "van_in" && states.HasMotion("van"))
            {
                // 第七栏仅在有车的一趟存在，车门随车走，已获救的动物不随车回收。
                var gate = states.Mover("van");
                var pen = new Pen { Number = 7, Gate = gate, Occupied = true };
                Array.Resize(ref pens, 7);
                pens[6] = pen;
                var mark = new GameObject("MoonwatchVanCage").transform;
                mark.SetParent(root.transform, false);
                mark.position = gate.position + new Vector3(-1.5f, -.7f, 2);
                pen.Gate = mark;
                MoonwatchDevices.Bind(mark, 2, () => PenName(pen),
                    () => IsReady && region == "main" && !pen.Open && !pen.Finished && elapsed < 900,
                    () => OpenPen(pen));
            }
            penSwitch = root.transform.Find("Markers/Interact/zongzha");
            var alarm = MoonwatchDevices.Bind(penSwitch, 3, () => L10n.T("拉下兽栏总闸", "Pull the master switch"),
                () => IsReady && !switchPulled && region == "main", () =>
                {
                    switchPulled = true;
                    penAlarm = elapsed + 2;
                    sounds.Play("pen_alarm", penSwitch);
                    sounds.Play("pen_rattle", pens[0].Gate);
                });
            SetPenReach(alarm);
            coldDoor = new GameObject("ColdLock").transform;
            coldDoor.SetParent(root.transform, false);
            coldDoor.position = new Vector3(-168, 7.035f, -185);
            var pry = MoonwatchDevices.Bind(coldDoor, 10, () => L10n.T("撬冷库门", "Pry open the cold store"),
                () => IsReady && region == "main" && !coldOpen, OpenCold);
            SetPenReach(pry);
            pry.Operating = on =>
            {
                sounds.Stop("cold_pry");
                if (on) sounds.Play("cold_pry", coldDoor);
            };
        }

        private static void SetPenReach(MoonwatchDeviceInteractable device)
        {
            var sensor = device.GetComponent<SphereCollider>();
            if (!sensor) throw new InvalidOperationException(device.name);
            sensor.isTrigger = true;
            sensor.radius = 1.2f;
        }

        private bool HasReading(Transform gate)
        {
            foreach (var e in groupedSites)
                if (e.Spot.parent == gate && e.Active()) return true;
            return false;
        }

        private static string PenName(Pen p)
        {
            if (p.Open) return L10n.T("栏门已开", "Pen open");
            return p.Number == 6 ? L10n.T("打开六号重栏", "Open Pen 6 (Heavy Cage)") : L10n.T("打开兽栏", "Open the pen");
        }

        private void OpenCold()
        {
            if (coldOpen) return;
            states?.Switch("outer.cold", "open", FloodPhase == "peak", Wet, closedDoors);
            coldOpen = true;
            sounds.Play("cold_unlock", coldDoor);
            show?.Cue("breaker_cages", 3, coldDoor.position, 3.2f);
        }

        private void OpenPen(Pen pen)
        {
            if (pen.Open || pen.Finished) return;
            if (pen.Number <= 6) states?.Switch("outer.pen_" + pen.Number, "open", FloodPhase == "peak", Wet, closedDoors);
            pen.Open = true;
            sounds.Play("pen_open", pen.Gate);
            show?.Cue("breaker_cages", 2, pen.Gate.position, 2);
        }

        private void TickVan()
        {
            if (pens.Length < 7 || elapsed < 900 || states.Current("outer.van") != "van_in") return;
            if (!vanLeaving)
            {
                vanLeaving = true;
                if (!pens[6].Open) pens[6].Finished = true;
                foreach (var box in cabinets)
                {
                    if (!VanCabinet(box.Id)) continue;
                    box.Sealed = true;
                    if (box.Loot) box.Loot.gameObject.SetActive(false);
                }
                states.StartMotion("outer.van", "van");
            }
            float t = (elapsed - 900) / 4;
            states.Move("van", t);
            if (t < 1) return;
            ChangeField("outer.van", "van_out");
            states.EndMotion("outer.van", "van");
        }

        private static bool VanCabinet(string id)
        {
            return id == "field-box-59-0" || id == "field-box-59-1";
        }

        private void TickPens()
        {
            TickVan();
            if (!trailsPrepared && region == "main" && player.transform.position.x < -40 &&
                player.transform.position.z < -100) LayForestTraps();
            Whistle();
            if (!rang && elapsed >= penAlarm)
            {
                foreach (var pen in pens) OpenPen(pen);
                OpenCold();
                rang = true;
                sounds.Play("forest_birds", penSwitch);
                sounds.Play("herd", penSwitch);
                sounds.Play("beast", pens[0].Gate);
                BestiaryHitFx.Shake(BestiaryHitTier.Heavy, penSwitch.position, Vector3.up, player.transform.position, Time.time);
                int count = rng.Next(3, 5);
                foreach (var p in posts)
                {
                    if (p.Dead || p.Busy || p.Recalled || p.Boss != null || !Poacher(p) || p.March != null) continue;
                    if (p.Sleeping) SetSleep(p, false);
                    p.Recalled = true;
                    p.March = new Route { Id = "recall", Points = new[] { penSwitch.position }, Wait = new float[1] };
                    if (--count <= 0) break;
                }
            }
            bool started = false;
            for (int i = pens.Length - 1; i >= 0; i--)
            {
                Pen pen = pens[i];
                if (!pen.Open || !pen.Occupied || pen.Finished || pen.Busy) continue;
                if (pen.Spawned)
                {
                    var actor = pen.Animal;
                    bool alive = actor && actor.Health && !actor.Health.IsDead;
                    if (alive)
                    {
                        if (elapsed - pen.Released < 240) { DirectRescue(pen); continue; }
                        if (!ReachedWoods(pen)) continue;
                    }
                    pen.Finished = true;
                    pen.Owner.ReturnToWoods(actor);
                    if (alive && pen.Number == 6 && Pending(4)) Goal(4);
                    continue;
                }
                if (started || elapsed < pen.Retry) continue;
                var raid = BestiaryRuntimeModule.Current?.Raid;
                if (raid == null || raid.Biome != visitorMap) continue;
                Vector3 landing;
                if (!TryLanding("main", pen.Gate.position, out landing)) continue;
                pen.Busy = true;
                pen.Retry = elapsed + 1;
                // 完成回调可能在请求返回前同步执行。只在未发起时自行清 busy。
                started = raid.ReleasePen(pen.Number == 6, landing, rng, () => IsReady && !pen.Finished,
                    animal =>
                    {
                        pen.Owner = raid;
                        pen.Animal = animal;
                        pen.Released = elapsed;
                        pen.Spawned = true;
                        foreach (var seeker in animal.GetComponentsInChildren<Seeker>(true)) seeker.graphMask = navigation.Mask("main");
                    }, ok => pen.Busy = false);
                if (!started) pen.Busy = false;
            }
        }

        // 取 layout.js 的 sw_west / sw_stones / sw_ring / sw_rescue 道路折点。
        // 路网给出了林道，未单列十二枚夹子的坐标。只在实测可走的路面放道具。
        private void LayForestTraps()
        {
            var tools = MoonwatchRuntimeModule.Gear?.Tools;
            if (tools == null) return;
            trailsPrepared = true;
            Vector2[] paths =
            {
                new Vector2(-236,-234), new Vector2(-232,-258), new Vector2(-218,-298),
                new Vector2(-214,-334), new Vector2(-194,-200), new Vector2(-191,-220),
                new Vector2(-188,-256), new Vector2(-190,-280), new Vector2(-128,-249),
                new Vector2(-96,-249), new Vector2(-74,-266), new Vector2(-88,-320)
            };
            for (int i = paths.Length; i > 0 && placedOnTrail < 6; i--)
            {
                int k = rng.Next(i);
                var p = paths[k];
                paths[k] = paths[i - 1];
                Vector3 floor;
                if (!RoadPoint(p.x, p.y, out floor)) continue;
                if (tools.Deploy(floor, rng.Next(360), true)) placedOnTrail++;
            }
            ModBehaviour.DevLog("[Moonwatch] forest traps=" + placedOnTrail);
        }

        private bool RoadPoint(float x, float z, out Vector3 ground)
        {
            ground = default(Vector3);
            RaycastHit hit;
            if (!Physics.Raycast(new Vector3(x, 40, z), Vector3.down, out hit, 65,
                Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask.value, QueryTriggerInteraction.Ignore) ||
                !TryLanding("main", hit.point, out ground)) return false;
            ground.y -= .05f;
            return true;
        }

        private void Whistle()
        {
            if (elapsed < nextWhistle || region != "main") return;
            Post caller = posts.Find(p => p.Id == "shaozi");
            if (caller == null || !caller.Alive || caller.Sleeping) return;
            bool blew = false;
            foreach (Pen p in pens)
            {
                if (!p.Spawned || p.Finished || p.Leaving || !p.Animal || p.Animal.Health.IsDead ||
                    (p.Animal.transform.position - caller.Actor.transform.position).sqrMagnitude > 900) continue;
                p.CalledUntil = elapsed + 10;
                blew = true;
            }
            if (!blew) return;
            nextWhistle = elapsed + 30;
            show?.Act(caller.Actor, "boss_shaozi", "blow_whistle");
            var prop = MoonwatchModels.Copy("mw_bone_whistle", caller.Actor.RightHandSocket, caller.Actor);
            if (prop) Destroy(prop, 1.3f);
            sounds.Play("bone_whistle", caller.Actor.transform);
        }

        private void DirectRescue(Pen pen)
        {
            var ai = pen.Animal.aiCharacterController;
            if (!ai || !ai.enabled) return;
            var at = pen.Animal.transform.position;
            CharacterMainControl target = region == "main" && !playerHealth.IsDead ? player : null;
            float best = target ? (at - target.transform.position).sqrMagnitude : float.PositiveInfinity;
            if (elapsed >= pen.CalledUntil)
            {
                foreach (var p in posts)
                {
                    if (p.Region != "main" || !p.Alive || p.Sleeping || p.Id == "shaozi" ||
                        !Team.IsEnemy(pen.Animal.Team, p.Actor.Team)) continue;
                    float d = (at - p.Actor.transform.position).sqrMagnitude;
                    if (d < best) { best = d; target = p.Actor; }
                }
            }
            ai.searchedEnemy = target && (best < 3600 || elapsed < pen.CalledUntil) ? target.mainDamageReceiver : null;
        }

        private bool ReachedWoods(Pen p)
        {
            var animal = p.Animal;
            var ai = animal.aiCharacterController;
            if (!ai) return false;
            if (!p.Leaving)
            {
                if (!RoadPoint(-160 + p.Number * 10, -249, out p.Escape)) return false;
                p.Leaving = true;
            }
            ai.searchedEnemy = null;
            float d = Vector3.Distance(animal.transform.position, p.Escape);
            if (d <= 2.5f || Vector3.Distance(animal.transform.position, player.transform.position) > 95) return true;
            if (elapsed >= p.ExitOrder)
            {
                p.ExitOrder = elapsed + 1;
                ai.MoveToPos(p.Escape);
            }
            return false;
        }

        private static bool Poacher(Post p)
        {
            if (p.Role == MoonwatchCombatTuning.Role.Poacher || p.Id == "taosuo" || p.Id == "shaozi" || p.Id == "jugong") return true;
            int n;
            return p.Id.StartsWith("field-", StringComparison.Ordinal) && int.TryParse(p.Id.Substring(6), out n) && n >= 60 && n <= 66;
        }

        private void CountRescue(Post p, DamageInfo damage)
        {
            if (!IsReady || p.Dead || !damage.fromCharacter || !Poacher(p)) return;
            foreach (var pen in pens)
                if (pen != null && pen.Animal == damage.fromCharacter)
                {
                    if (++rescueKills == 3) MoonwatchHonors.Award("beasts_loose");
                    return;
                }
        }

        private void ClearPens()
        {
            foreach (var pen in pens)
                if (pen != null && !pen.Finished)
                {
                    pen.Finished = true;
                    if (pen.Spawned) pen.Owner.ReturnToWoods(pen.Animal);
                }
        }
    }
}
