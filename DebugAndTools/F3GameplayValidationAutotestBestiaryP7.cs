#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP7.cs - 百兽志全自动验收：P7 包（三张 Mod 图）的动作
// ============================================================================
// 计划 6.7 / 13.9：照玩家的入口进潮闸镇、末班编组站、天空岛（不经 spawn 强刷），等这一趟第一只自然刷出来，读回群系、性能上限与
// 刷点来源；再在每张图上走一遍「巢穴在家 → 走近 → 巢穴主刷出、图钉在」。动词登记在 F3GameplayValidationAutotestBestiary.cs 的
// 名单与分派里，步骤在 Assets/Data/BestiaryAutotest.json 的 p7_* 三个阶段（M_BESTIARY_71–79）。
//   enter_mod:Tidegate[:lair]   从基地走竹筏：地堡下水道（与船点同一个子场景）里的「去潮闸镇」交互，主角真按交互、读条走完。
//   enter_mod:SkyIsland[:lair]  从基地走船点：复用天空岛全自动的 AutotestDepart（同一个船点交互，读条没开始才退到生产入口）。
//   enter_mod:LastShift[:lair]  在仓库区出击里走剪票处：余响在场时调剪票处的 Depart——那是对白收尾那一步（剪票、发绷带、0.6 秒后
//                               LastShiftSession.Enter），跳过的只是对白界面。
//   :lair 进图前把巢穴信物记成待生效（玩家用巢穴信物写的同一个存档字段），开局用掉，这张图的巢穴主就在家；
//         原本就待生效的进图后记回去，没进成图的撤掉，不多耗也不多给玩家一枚。
//   first_spawn:<秒>:<来源|来源>  不动主角，等这一趟第一只按刷点刷出来；读回群系、性能上限 > 0、守备槽位或出没点 > 0、第一只的刷点来源
//                               在给的几种里（official / garrison / ring / haunt）。
//   lair_approach:<秒>           主角传到在家那处巢穴 25–75 m 带里、A* 连得过去的可走点，等巢穴主刷出、巢穴图钉在。
//                               巢穴主身体资源缺失时照 P2 硬失败不刷，这一步记 FAIL 并带上原因。
// 写入纪律（tests/F3AutotestOrchestratorGuard.py 的 MUST_GATE）：enter_mod、lair_approach 第一句过 AutotestWriteAllowed。
// 证明的只是「这一趟、这台机器上」的行为；画面与手感照旧人看截图。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using Duckov.Scenes;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>剪票处东侧、余响跟前的站位（台在 (148, 0, 245)，余响在 (150, 0, 245)）。</summary>
        private static readonly Vector3 BestiaryP7DeskStand = new Vector3(149.2f, 0f, 245f);
        /// <summary>进图后等百兽志把这张图认出来（每秒建一次出击状态，Mod 图还要等守备槽位报进来）。</summary>
        private const float BestiaryP7RaidOpenSeconds = 60f;

        private static BestiaryRaid BestiaryP7Raid()
        {
            return BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
        }

        private bool BestiaryP7ModSessionOpen()
        {
            return TidegateSessionOrNull() != null || LastShiftSessionOrNull() != null || SkyIslandSessionOrNull() != null;
        }

        private static T BestiaryP7FindActive<T>() where T : MonoBehaviour
        {
            foreach (T candidate in UnityEngine.Object.FindObjectsOfType<T>())
                if (candidate != null && candidate.isActiveAndEnabled) return candidate;
            return null;
        }

        // ---------------- enter_mod ----------------

        private IEnumerator BestiaryP7EnterModMap(F3AutotestStepRecord record, string biomeId, bool lair)
        {
            string label = "action:enter_mod:" + biomeId;
            _operationSucceeded = false;
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryBiome biome = null;
            foreach (BestiaryBiome candidate in BestiaryData.Catalog.Biomes)
                if (string.Equals(candidate.Id, biomeId, StringComparison.Ordinal)) biome = candidate;
            if (biome == null || biome.Official || !biome.Wired) { AutotestFail(record, label, "biome_unknown_or_not_wired_mod_map", null, true); yield break; }
            bool fromRaid = biomeId == "LastShift";
            BestiaryRaid here = BestiaryP7Raid();
            if (fromRaid ? IsBaseScene() || here == null || here.Biome.Id != "Warehouse" : !IsBaseScene())
            {
                AutotestFail(record, label, fromRaid ? "lastshift_boards_from_a_warehouse_raid" : "not_in_base", DescribeSceneReadiness(BaseSceneNameForValidation()), true);
                yield break;
            }
            // 上一张 Mod 图的会话在切图时自己收尾；三处入口都要它们先走干净（CanEnter 互斥）。
            float settle = Time.realtimeSinceStartup + 30f;
            while (BestiaryP7ModSessionOpen() && Time.realtimeSinceStartup < settle && !ShouldAbort()) yield return null;
            if (BestiaryP7ModSessionOpen()) { AutotestFail(record, label, "previous_mod_session_still_open", null, true); yield break; }
            var notes = new List<string>();
            BestiarySaveData save = BestiaryLedger.Data;
            bool tokenBefore = save != null && save.LairTokenPending;
            if (lair && !tokenBefore) notes.Add("lair_token_set=" + BestiaryLedger.SetLairTokenPending(true));

            if (biomeId == "SkyIsland") yield return AutotestDepart();
            else if (biomeId == "Tidegate") yield return BestiaryP7BoardRaft(notes);
            else yield return BestiaryP7PunchTicket(notes);

            float until = Time.realtimeSinceStartup + AutotestLoadWatchdogSeconds + BestiaryP7RaidOpenSeconds;
            BestiaryRaid raid = BestiaryP7Raid();
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && (raid == null || !string.Equals(raid.Biome.Id, biomeId, StringComparison.Ordinal)))
            {
                yield return WaitAutotestReal(0.5f);
                raid = BestiaryP7Raid();
            }
            bool opened = raid != null && string.Equals(raid.Biome.Id, biomeId, StringComparison.Ordinal);
            if (lair)
            {
                // 开局用掉了信物：原本就待生效的记回去；没进成图、信物还挂着的撤掉。
                BestiarySaveData now = BestiaryLedger.Data;
                bool pending = now != null && now.LairTokenPending;
                if (tokenBefore && !pending) notes.Add("lair_token_restored=" + BestiaryLedger.SetLairTokenPending(true));
                else if (!tokenBefore && pending) notes.Add("lair_token_withdrawn=" + BestiaryLedger.SetLairTokenPending(false));
                if (opened) notes.Add("lairs=" + raid.Lairs.Describe());
            }
            notes.Add(opened ? "raid=" + raid.Summary() : "raid=" + (raid == null ? "none" : raid.Biome.Id));
            record.Notes.Add(string.Join(",", notes.ToArray()));
            _operationSucceeded = opened;
            if (!opened) { AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "bestiary_raid_not_open_on_mod_map", string.Join(",", notes.ToArray()), true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            _bestiaryRaidStart = player != null ? player.transform.position : Vector3.zero;
            _bestiaryRoamVisited.Clear();
        }

        /// <summary>
        /// 潮闸镇：竹筏在地堡下水道（船点所在的同一个子场景）。没加载就照天空岛全自动找船点、经官方 LoadAndTeleport 过去，
        /// 再站到交互点上，主角真按交互；放行窗口只开在这一次交互上（TidegateSession.CanEnter 读 IsRunning）。
        /// </summary>
        private IEnumerator BestiaryP7BoardRaft(List<string> notes)
        {
            TidegateRaftInteractable raft = BestiaryP7FindActive<TidegateRaftInteractable>();
            if (raft == null)
            {
                string sceneId;
                Vector3 boat;
                if (TryFindAutotestBoatLocation(out sceneId, out boat, notes)) yield return BestiaryP7LoadAndTeleport(sceneId, boat, notes);
                float until = Time.realtimeSinceStartup + 20f;
                while (raft == null && Time.realtimeSinceStartup < until && !ShouldAbort())
                {
                    yield return null;
                    raft = BestiaryP7FindActive<TidegateRaftInteractable>();
                }
            }
            notes.Add("raft_loaded=" + (raft != null));
            if (raft == null) yield break;
            notes.Add("stand=" + BestiaryP7StandAt(raft.transform.position));
            yield return WaitAutotestReal(0.6f);
            _autotestDepartureOpen = true;
            try
            {
                bool interacted = false, started = false;
                try { CharacterMainControl.Main.Interact(raft); interacted = true; }
                catch (Exception e) { notes.Add("interact_threw:" + e.GetType().Name); }
                float startBy = Time.realtimeSinceStartup + 1.5f;
                while (interacted && raft != null && !started && TidegateSessionOrNull() == null && Time.realtimeSinceStartup < startBy && !ShouldAbort())
                {
                    started = raft.Interacting;
                    if (!started) yield return null;
                }
                float until = Time.realtimeSinceStartup + Mathf.Max(1f, raft == null ? 1f : raft.InteractTime) + 8f;
                while (started && TidegateSessionOrNull() == null && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
                notes.Add("raft_interact=" + interacted + ",interact_started=" + started + ",session_created=" + (TidegateSessionOrNull() != null));
            }
            finally { _autotestDepartureOpen = false; }
        }

        /// <summary>
        /// 末班编组站：仓库区出击里的剪票处。剪票处所在子场景没加载就经官方 LoadAndTeleport 过去；站到余响跟前，
        /// 每秒调一次 Depart（余响没到、正在剪票时它自己不做），直到末班编组站的会话建起来；放行窗口只开在这一段上。
        /// </summary>
        private IEnumerator BestiaryP7PunchTicket(List<string> notes)
        {
            LastShiftEntryInteractable desk = BestiaryP7FindActive<LastShiftEntryInteractable>();
            float until = Time.realtimeSinceStartup + 30f;
            if (desk == null) yield return BestiaryP7LoadAndTeleport(LastShiftEntryPoint.SceneName, BestiaryP7DeskStand, notes);
            while (desk == null && Time.realtimeSinceStartup < until && !ShouldAbort())
            {
                yield return null;
                desk = BestiaryP7FindActive<LastShiftEntryInteractable>();
            }
            notes.Add("desk_loaded=" + (desk != null));
            if (desk == null) yield break;
            notes.Add("stand=" + BestiaryP7StandAt(BestiaryP7DeskStand));
            yield return WaitAutotestReal(0.6f);
            int tries = 0;
            _autotestDepartureOpen = true;
            try
            {
                until = Time.realtimeSinceStartup + 30f;
                while (desk != null && LastShiftSessionOrNull() == null && Time.realtimeSinceStartup < until && !ShouldAbort())
                {
                    try { desk.Depart(CharacterMainControl.Main); tries++; }
                    catch (Exception e) { notes.Add("depart_threw:" + e.GetType().Name); break; }
                    float next = Time.realtimeSinceStartup + 1f;
                    while (LastShiftSessionOrNull() == null && Time.realtimeSinceStartup < next) yield return null;
                }
            }
            finally { _autotestDepartureOpen = false; }
            notes.Add("depart_tries=" + tries + ",session_created=" + (LastShiftSessionOrNull() != null));
        }

        private IEnumerator BestiaryP7LoadAndTeleport(string sceneId, Vector3 position, List<string> notes)
        {
            UniTask<bool> teleport = default(UniTask<bool>);
            bool started = false;
            try
            {
                teleport = MultiSceneCore.Instance.LoadAndTeleport(sceneId, position, true);
                started = true;
            }
            catch (Exception e) { notes.Add("load_and_teleport_threw:" + e.GetType().Name); }
            float until = Time.realtimeSinceStartup + 30f;
            while (started && teleport.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
            if (!started) yield break;
            notes.Add("teleport_status=" + teleport.Status);
            if (teleport.Status == UniTaskStatus.Pending) { teleport.Forget(); yield break; }
            try { notes.Add("teleport_result=" + teleport.GetAwaiter().GetResult()); }
            catch (Exception e) { notes.Add("teleport_threw:" + e.GetType().Name); }
        }

        /// <summary>主角站到某点上（A* 最近的可走点；没有 A* 时原地放）。返回落点与离目标的水平距离。</summary>
        private static string BestiaryP7StandAt(Vector3 at)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return "no_player";
            Vector3 landed = at;
            AstarPath astar = AstarPath.active;
            if (astar != null)
            {
                NNInfo near = astar.GetNearest(at, NNConstraint.Walkable);
                if (near.node != null) landed = near.position;
            }
            player.SetPosition(landed);
            Vector3 d = landed - at;
            d.y = 0f;
            return landed.ToString("F1") + "@" + d.magnitude.ToString("F1", CultureInfo.InvariantCulture) + "m";
        }

        // ---------------- first_spawn ----------------

        private IEnumerator BestiaryP7FirstSpawn(F3AutotestStepRecord record, float seconds, string sources)
        {
            const string label = "first_spawn";
            BestiaryRaid raid = BestiaryP7Raid();
            if (raid == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null)); yield break; }
            var allowed = new HashSet<BestiaryPointSource>();
            foreach (string name in (sources ?? string.Empty).Split('|'))
                foreach (BestiaryPointSource source in Enum.GetValues(typeof(BestiaryPointSource)))
                    if (source != BestiaryPointSource.None && string.Equals(source.ToString(), name, StringComparison.OrdinalIgnoreCase)) allowed.Add(source);
            if (allowed.Count == 0) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "source_list_unknown:" + sources, null)); yield break; }
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 5f, 590f);
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid != null && raid.FirstSource == BestiaryPointSource.None)
            {
                yield return WaitAutotestReal(0.5f);
                BestiaryRaid now = BestiaryP7Raid();
                if (!ReferenceEquals(now, raid)) raid = null;
            }
            if (raid == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "raid_closed_while_waiting", null)); yield break; }
            string metrics = "biome=" + raid.Biome.Id + ",ceiling=" + raid.CeilingValue + ",garrison_slots=" + raid.GarrisonSlots
                + ",haunts=" + raid.HauntCount + ",first=" + raid.FirstSource + ",from_garrison=" + raid.SpawnedFrom(BestiaryPointSource.Garrison)
                + ",from_ring=" + raid.SpawnedFrom(BestiaryPointSource.Ring) + ",from_haunt=" + raid.SpawnedFrom(BestiaryPointSource.Haunt)
                + ",from_official=" + raid.SpawnedFrom(BestiaryPointSource.Official) + ",summary=" + AutotestShort(raid.Summary(), 400);
            string reason = null;
            if (raid.FirstSource == BestiaryPointSource.None) reason = ShouldAbort() ? DescribeAbortReason() : "no_natural_spawn_within_" + seconds.ToString("F0", CultureInfo.InvariantCulture) + "s";
            else if (raid.CeilingValue <= 0) reason = "ceiling_zero";
            else if (raid.Biome.UsesHaunts ? raid.HauntCount == 0 : raid.GarrisonSlots == 0) reason = raid.Biome.UsesHaunts ? "no_haunts" : "no_garrison_slots_registered";
            else if (!allowed.Contains(raid.FirstSource)) reason = "first_spawn_from_unexpected_source";
            string outcome = reason == null ? "PASS" : ShouldAbort() ? "SKIP" : "FAIL";
            record.Assertions.Add(AutotestAssertion(label, outcome, reason, metrics));
        }

        // ---------------- lair_approach ----------------

        private IEnumerator BestiaryP7LairApproach(F3AutotestStepRecord record, float seconds)
        {
            const string label = "lair_approach";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP7Raid();
            if (raid == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null)); yield break; }
            BestiaryLairs lairs = raid.Lairs;
            int site = -1;
            for (int i = 0; site < 0 && i < lairs.SiteCount; i++) if (lairs.HomeAt(i)) site = i;
            if (site < 0)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", lairs.SiteCount == 0 ? "biome_has_no_lair" : "lair_not_home_this_raid", lairs.Describe()));
                yield break;
            }
            Vector3 center = lairs.Center(site), landed;
            float distance;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || !BestiaryP7LairLanding(center, player.transform.position, out landed, out distance))
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", player == null ? "no_player" : "no_reachable_landing_in_trigger_band", lairs.Describe()));
                yield break;
            }
            player.SetPosition(landed);
            int spawnedBefore = lairs.Spawned, failuresBefore = lairs.BodyFailures;
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 5f, 590f);
            bool spawned = false, pinned = false;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                if (!ReferenceEquals(BestiaryP7Raid(), raid)) break;
                spawned = lairs.Spawned > spawnedBefore;
                pinned = lairs.PinOfSite(site) != 0;
                if (spawned && pinned) break;
                if (lairs.BodyFailures > failuresBefore) break;
                yield return WaitAutotestReal(0.5f);
            }
            string metrics = "site=" + site + ",distance_m=" + distance.ToString("F0", CultureInfo.InvariantCulture) + ",spawned=" + lairs.Spawned
                + ",pin=" + lairs.PinOfSite(site) + ",body_failures=" + lairs.BodyFailures + ",last_failure=" + lairs.LastFailure + "," + lairs.Describe();
            string reason = spawned && pinned ? null
                : lairs.BodyFailures > failuresBefore ? "lair_boss_body_failed:" + lairs.LastFailure
                : !spawned ? "lair_boss_not_spawned" : "lair_pin_missing";
            record.Assertions.Add(AutotestAssertion(label, reason == null ? "PASS" : ShouldAbort() ? "SKIP" : "FAIL", reason, metrics));
            if (spawned) yield return WaitAutotestReal(1.2f);
        }

        /// <summary>
        /// 巢穴 25–75 m 带里的落点：先朝主角这一侧、再每 30° 一圈，半径 40 / 50 / 33 / 60 m，取 A* 最近的可走点；
        /// 落点离巢穴中心在带里（两头各留余量）、高差不过 3.5 m、A* 从落点连得到巢穴中心。
        /// </summary>
        private static bool BestiaryP7LairLanding(Vector3 center, Vector3 from, out Vector3 landed, out float distance)
        {
            landed = center;
            distance = 0f;
            AstarPath astar = AstarPath.active;
            if (astar == null) return false;
            Vector3 away = from - center;
            away.y = 0f;
            float start = away.sqrMagnitude > 0.01f ? Mathf.Atan2(away.z, away.x) : 0f;
            float[] radii = { 40f, 50f, 33f, 60f };
            foreach (float radius in radii)
            {
                for (int k = 0; k < 12; k++)
                {
                    float angle = start + k * Mathf.PI / 6f;
                    Vector3 want = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    NNInfo near = astar.GetNearest(want, NNConstraint.Walkable);
                    if (near.node == null) continue;
                    Vector3 p = near.position;
                    float h = Mathf.Sqrt((p.x - center.x) * (p.x - center.x) + (p.z - center.z) * (p.z - center.z));
                    if (h < BestiaryLairRules.TriggerMin + 3f || h > BestiaryLairRules.TriggerMax - 10f || Mathf.Abs(p.y - center.y) > 3.5f) continue;
                    Vector3 resolved;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(center, p, 1.5f, 0f, out resolved)) continue;
                    landed = p;
                    distance = h;
                    return true;
                }
            }
            return false;
        }
    }
}
#endif
