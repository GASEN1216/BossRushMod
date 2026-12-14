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
            internal float Until;
        }

        private readonly List<Print> tracks = new List<Print>(200);
        private ParticleSystem printAsh, printBoot;
        private Vector3 lastSole;
        private bool stepped, visitedAsh, calledPatrol, tracking, noTracks;
        private float followedSince;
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

        private void LeavePrint(Transform walker, ref Vector3 last, bool mine, int life)
        {
            Vector3 foot = walker.position;
            if ((foot - last).sqrMagnitude < .55f) return;
            last = foot;
            float y;
            if (!world.TryGroundAt(foot, out y) || Mathf.Abs(y - foot.y) > .28f) return;
            if (mine)
            {
                if (world.Inside || MoonwatchRuntimeModule.Gear?.NoPrint == true) return;
                stepped = true;
                if (tracks.Count >= 200) tracks.RemoveAt(0);
                tracks.Add(new Print { At = foot, Until = elapsed + life });
                sounds.Play("ash_step", walker);
            }
            ParticleSystem ps = mine ? printAsh : printBoot;
            if (!ps) return;
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = new Vector3(foot.x, y + .032f, foot.z),
                rotation3D = new Vector3(90, walker.eulerAngles.y, 0), startLifetime = life
            }, 1);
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
            if (region != "main" || !MoonwatchFieldRules.Ash(feet.x, feet.z)) { tracking = false; return; }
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
            LeavePrint(player.transform, ref lastSole, true, life);
            bool following = false;
            foreach (var p in posts)
            {
                if (p.Role != Role.Ash && p.Id != "genjiao" && p.Id != "baitouweng") continue;
                if (!p.Alive || p.Sleeping || !p.AI) continue;
                Vector3 at = p.Actor.transform.position;
                if (p.Id != "genjiao") LeavePrint(p.Actor.transform, ref p.LastSole, false, life);
                bool fog = InDust(at);
                if (fog && !p.InDust)
                {
                    p.ClearSight = p.AI.sightDistance;
                    p.AI.sightDistance = 1;
                    p.AI.searchedEnemy = null;
                }
                if (!fog && p.InDust) p.AI.sightDistance = p.ClearSight;
                p.InDust = fog;
                if (p.March != null || p.AI.searchedEnemy || p.Recalled) continue;
                for (int i = tracks.Count - 1; i >= 0; i--)
                {
                    var mark = tracks[i];
                    if ((mark.At - at).sqrMagnitude > 400 || mark.Until <= elapsed) continue;
                    if (p.Id == "genjiao" && ((feet - mark.At).sqrMagnitude < 225 ||
                        Vector3.Dot(player.CurrentAimDirection, (at - feet).normalized) > .55f)) continue;
                    if (!tracking && !following) Shout(p, L10n.T("脚印还是新的。", "These tracks are fresh."));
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
                () => safe ? L10n.T("拨开厂长保险柜", "Dial Open the Director's Safe") : L10n.T("打开珍品展柜", "Open the Treasure Case"),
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
            if (safe) device.Operating = active =>
            {
                dial = active ? box.Marker : null;
                dialBegan = elapsed;
                dialStep = 1;
            };
        }
    }
}
