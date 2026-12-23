using System;
using System.Collections.Generic;
using Duckov.Weathers;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private struct Print
        {
            internal Vector3 At;
            internal float Until, Heading, Refreshed;
        }

        private readonly List<Print> tracks = new List<Print>(200);
        private ParticleSystem printAsh, printBoot;
        private Vector3 lastSole;
        private bool stepped, visitedAsh, calledPatrol, tracking, noTracks;
        private float followedSince, rushUntil, strikeAgain;
        private bool trackBark, firstBoots;
        private Vector3 retreatPrint;
        private Transform dial;
        private int dialStep;
        private float dialBegan;
        private readonly List<Transform> dustTiles = new List<Transform>(12);

        private void SpreadAsh()
        {
            for (int i = -2; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    Vector3 at = valve.position + new Vector3(i * 10, 0, j * 10);
                    float y;
                    if (!world.TryGroundAt(at, out y)) continue;
                    var tile = new GameObject("AshCurtain").transform;
                    tile.SetParent(root.transform, false);
                    tile.position = new Vector3(at.x, y, at.z);
                    dustTiles.Add(tile);
                    show?.Loop("silo_ash", 2, tile);
                }
        }

        private void SettleAsh()
        {
            foreach (var tile in dustTiles)
            {
                show?.Stop("silo_ash", 2, tile);
                Destroy(tile.gameObject);
            }
            dustTiles.Clear();
            if (printAsh) printAsh.Clear();
            if (printBoot) printBoot.Clear();
        }

        private void Stamp(bool mine, Vector3 foot, float y, float heading, float life)
        {
            ParticleSystem ps = mine ? printAsh : printBoot;
            if (!ps) return;
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(foot.x, y + .032f, foot.z),
                rotation3D = new Vector3(90, heading, 0), startLifetime = life
            }, 1);
        }

        private void LeavePrint(Transform walker, ref Vector3 last, bool mine, int life)
        {
            Vector3 foot = walker.position;
            if ((foot - last).sqrMagnitude < .55f) return;
            float y;
            if (!navigation.LeavesPrint(foot) || world.Sheltered(foot) ||
                !world.TryGroundAt(foot, out y) || Mathf.Abs(y - foot.y) > .28f) return;
            last = foot;
            if (mine)
            {
                if (surface != "main" || MoonwatchRuntimeModule.Gear?.NoPrint == true) return;
                stepped = true;
                if (tracks.Count >= 200) tracks.RemoveAt(0);
                tracks.Add(new Print { At = foot, Heading = walker.eulerAngles.y, Until = elapsed + life });
                sounds.Play("ash_step", walker);
            }
            Stamp(mine, foot, y, walker.eulerAngles.y, life);
        }

        private void FootstepsToSentinel(Post p, Vector3 at, int life)
        {
            if (firstBoots || p.Field != 30 || p.AI.searchedEnemy) return;
            for (int i = 1; i <= 8; i++)
            {
                var mark = at - p.Actor.transform.forward * (.78f * i);
                float y;
                if (!world.TryGroundAt(mark, out y) || Mathf.Abs(y - at.y) > .3f || world.Sheltered(mark)) break;
                Stamp(false, mark, y, p.Actor.transform.eulerAngles.y, life);
                firstBoots = true;
            }
        }

        private void Stalk(Post p, Vector3 at, Vector3 feet, bool inAsh)
        {
            if (rushUntil > elapsed)
            {
                if ((at - feet).sqrMagnitude > 3.24f || !Sees(p, feet)) return;
                if (!player.Dashing) Strike(playerHealth, .12f, feet);
                rushUntil = 0;
                p.AI.searchedEnemy = null;
                p.AI.patrolPosition = retreatPrint;
                p.AI.MoveToPos(retreatPrint);
                return;
            }
            if (p.AI.searchedEnemy && p.AI.searchedEnemy != player.mainDamageReceiver) return;
            if (!inAsh || tracks.Count == 0)
            {
                if (p.AI.searchedEnemy == player.mainDamageReceiver) p.AI.searchedEnemy = null;
                return;
            }
            bool watched = Vector3.Dot(player.CurrentAimDirection, (at - feet).normalized) > .55f;
            p.AI.searchedEnemy = null;
            if (!watched && elapsed >= strikeAgain && (dial || player.interactAction && player.interactAction.Running) &&
                (at - feet).sqrMagnitude <= 625 && Sees(p, feet))
            {
                retreatPrint = at;
                rushUntil = elapsed + 5;
                strikeAgain = elapsed + 11;
                p.AI.patrolPosition = feet;
                p.AI.MoveToPos(feet);
                return;
            }
            if (watched)
            {
                if (elapsed >= p.NextOrder && !p.AI.WaitingForPathResult())
                {
                    p.NextOrder = elapsed + 1.5f;
                    var retreat = at;
                    for (int i = 0; i < 8; ++i)
                    {
                        float a = i * Mathf.PI / 4;
                        Vector3 cover;
                        if (!TryLanding("main", at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4, out cover)) continue;
                        if (!Physics.Linecast(feet + Vector3.up, cover + Vector3.up, 1 << MoonwatchWorld.WallLayer)) continue;
                        retreat = cover;
                        break;
                    }
                    p.AI.patrolPosition = retreat;
                    p.AI.MoveToPos(retreat);
                }
                return;
            }
            for (int i = tracks.Count - 1; i >= 0; --i)
            {
                Print mark = tracks[i];
                if (mark.Until <= elapsed) continue;
                float behind = (feet - mark.At).sqrMagnitude;
                if (behind < 225 || behind > 625) continue;
                if ((mark.At - at).sqrMagnitude < 1.44f && mark.Refreshed == 0)
                {
                    Stamp(true, mark.At, mark.At.y, mark.Heading, mark.Until - elapsed);
                    mark.Refreshed = elapsed;
                    tracks[i] = mark;
                }
                if (elapsed >= p.NextOrder && !p.AI.WaitingForPathResult())
                {
                    p.NextOrder = elapsed + 1.5f;
                    p.AI.patrolPosition = mark.At;
                    p.AI.MoveToPos(mark.At);
                }
                return;
            }
            return;
        }

        private void TickTracks()
        {
            if (dial && elapsed >= dialBegan + dialStep * 2 && dialStep <= 4)
            {
                dialStep++;
                sounds.Play("safe_dial", dial);
                Noise(dial, 20);
            }
            Vector3 feet = player.transform.position;
            bool west = region == "main" && MoonwatchFieldRules.Ash(feet.x, feet.z);
            if (!west && !visitedAsh) return;
            if (!west)
            {
                tracking = false;
                foreach (var guard in posts)
                    if (guard.InDust && guard.Alive && guard.AI)
                    {
                        guard.AI.sightDistance = guard.ClearSight;
                        guard.InDust = false;
                    }
                return;
            }
            if (!visitedAsh)
            {
                visitedAsh = true;
                var fx = show?.Loop("footprints", 0, root.transform);
                if (fx)
                {
                    printBoot = fx.transform.Find("Emitter_NormalGround")?.GetComponent<ParticleSystem>();
                    printAsh = fx.transform.Find("Emitter_AshGround")?.GetComponent<ParticleSystem>();
                }
            }
            while (tracks.Count > 0 && tracks[0].Until <= elapsed) tracks.RemoveAt(0);
            var weather = WeatherManager.GetWeather();
            int life = weather == Weather.Rainy || weather == Weather.Stormy_I || weather == Weather.Stormy_II ? 30 : 90;
            bool inAsh = surface == "main" && !world.Sheltered(feet) && navigation.LeavesPrint(feet);
            LeavePrint(player.transform, ref lastSole, true, life);
            bool following = false;
            foreach (var p in posts)
            {
                if (p.Role != Role.Ash && p.Id != "genjiao" && p.Id != "baitouweng") continue;
                if (!p.Alive || p.Sleeping || !p.AI) continue;
                Vector3 at = p.Actor.transform.position;
                if (p.Id != "genjiao")
                {
                    FootstepsToSentinel(p, at, life);
                    LeavePrint(p.Actor.transform, ref p.LastSole, false, life);
                }
                bool fog = InDust(at);
                if (fog && !p.InDust)
                {
                    p.ClearSight = p.AI.sightDistance;
                    p.AI.sightDistance = 1;
                    p.AI.searchedEnemy = null;
                }
                if (!fog && p.InDust) p.AI.sightDistance = p.ClearSight;
                p.InDust = fog;
                if (p.Id == "genjiao") { Stalk(p, at, feet, inAsh); continue; }
                if (p.March != null || p.AI.searchedEnemy || p.Recalled) continue;
                for (int i = tracks.Count - 1; i >= 0; i--)
                {
                    var mark = tracks[i];
                    if ((mark.At - at).sqrMagnitude > 400 || mark.Until <= elapsed) continue;
                    if ((mark.At - at).sqrMagnitude < 1) break;
                    if (!trackBark)
                    {
                        trackBark = true;
                        sounds.Play("guard_call", p.Actor.transform);
                        Shout(p, L10n.T("脚印还是新的。", "These tracks are fresh."));
                    }
                    following = true;
                    if (elapsed >= p.NextOrder && !p.AI.WaitingForPathResult())
                    {
                        p.NextOrder = elapsed + 1.5f;
                        p.AI.patrolPosition = mark.At;
                        p.AI.MoveToPos(mark.At);
                    }
                    break;
                }
            }
            if (following && !tracking) followedSince = elapsed;
            tracking = following;
            if (!calledPatrol && tracking && elapsed - followedSince >= 30)
            {
                calledPatrol = true;
                Rally(Role.Ash, tracks[tracks.Count - 1].At, 3, 40);
            }
        }

        private bool InDust(Vector3 at)
        {
            return ashUntil > elapsed && Mathf.Abs(at.x - valve.position.x + 5) < 20 && Mathf.Abs(at.z - valve.position.z) < 15 ||
                bagUntil > elapsed && (bagAt - at).sqrMagnitude < 64;
        }

        private void DelayedCabinet(Cabinet box, bool safe)
        {
            box.Sealed = true;
            var device = MoonwatchDevices.Bind(box.Marker, safe ? 8 : 3,
                () => safe ? L10n.T("拨开厂长保险柜", "Dial Open the Director's Safe") :
                    box.Red ? L10n.T("打开珍品展柜", "Open the Treasure Case") : L10n.T("打开小展柜", "Open the Small Display Case"),
                () => IsReady && box.Sealed, () =>
                {
                    if (!box.Loot && !Stock(box)) return;
                    box.Loot.transform.SetParent(root.transform, true);
                    box.Loot.gameObject.SetActive(true);
                    if (!box.Loot.gameObject.activeInHierarchy) return;
                    box.Sealed = false;
                    box.Unlocked = true;
                    if (safe && !stepped && visitedAsh)
                    {
                        noTracks = true;
                        MoonwatchHonors.Award("no_tracks");
                    }
                });
            if (box.ExhibitGrade > 0)
            {
                // 锁和搜刮点都贴柜台前沿，读条结束后原地就能取物。
                box.Position += Vector3.back * .32f;
                device.transform.position += Vector3.back * .32f;
            }
            if (box.Id == TreasureCase)
            {
                // 中柜和货梯标记只隔 0.90 m，按钮移到通道侧接近格，标记与层间落点保持原位。
                var lift = root.transform.Find("Markers/Interact/archive_0:main>archive/Operate");
                if (lift) lift.position += Vector3.back * 1.5f;
            }
            if (safe) device.Operating = active =>
            {
                dial = active ? box.Marker : null;
                dialBegan = elapsed;
                dialStep = 1;
            };
        }
    }
}
