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
            internal float Released, Retry;
            internal CharacterMainControl Animal;
            internal BestiaryRaid Owner;
        }

        private readonly Pen[] pens = new Pen[6];
        private bool coldOpen, switchPulled, rang;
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
            pry.Operating = on => { if (on) sounds.Play("cold_pry", coldDoor); };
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
            if (p.Open) return L10n.T("栏门已开", "Open pen");
            return p.Number == 6 ? L10n.T("打开高档栏", "Open the high-tier pen") : L10n.T("打开兽栏", "Open the pen");
        }

        private void OpenCold()
        {
            if (coldOpen) return;
            states?.Switch("outer.cold", "open", FloodPhase == "peak", Wet, closedDoors);
            coldOpen = true;
            sounds.Play("cold_unlock", coldDoor);
        }

        private void OpenPen(Pen pen)
        {
            if (pen.Open) return;
            states?.Switch("outer.pen_" + pen.Number, "open", FloodPhase == "peak", Wet, closedDoors);
            pen.Open = true;
            sounds.Play("pen_open", pen.Gate);
        }

        private void TickPens()
        {
            if (!rang && elapsed >= penAlarm)
            {
                foreach (var pen in pens) OpenPen(pen);
                OpenCold();
                rang = true;
                sounds.Play("forest_birds", penSwitch);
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
                    if (alive && elapsed - pen.Released < 240) continue;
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

        private static bool Poacher(Post p)
        {
            if (p.Id == "taosuo" || p.Id == "shaozi" || p.Id == "jugong") return true;
            int n;
            return p.Id.StartsWith("field-", StringComparison.Ordinal) && int.TryParse(p.Id.Substring(6), out n) && n >= 60 && n <= 66;
        }

        private void CountRescue(Post p, DamageInfo damage)
        {
            if (!IsReady || p.Dead || !damage.fromCharacter || !Poacher(p)) return;
            foreach (var pen in pens)
                if (pen != null && pen.Animal == damage.fromCharacter) { rescueKills++; return; }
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
