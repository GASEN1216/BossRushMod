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
//   first_spawn:<秒>:<来源|来源>  先不动主角，等这一趟第一只按刷点刷出来；读回群系、性能上限 > 0、守备槽位或出没点 > 0、第一只的刷点来源
//                               在给的几种里（official / garrison / ring / haunt / habitat）。2026-12-19 改固定栖息地后各图都只在窝里出：
//                               原地等 8 秒没出，就每次先找通往最近一处窝的真路线、挪到窝外围，成功后等 12 秒，挪过哪些记进 den_hops。
//   lair_approach:<秒>           主角传到在家那处巢穴 25–75 m 带里、A* 连得过去的可走点，等巢穴主刷出、巢穴图钉在。
//                                巢穴在没加载的子场景（风暴区地下 B0）时先经官方 LoadAndTeleport 下去；巢穴主进图时已刷出的照样算。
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
            if (!TidegateStory.RouteUnlocked)
            {
                notes.Add("tidegate_route_locked:read_zhabo_letter_in_test_slot");
                yield break;
            }
            TidegateRaftInteractable raft = BestiaryP7FindActive<TidegateRaftInteractable>();
            if (raft == null)
            {
                // 联机版的船点按官方缓存路径整条交给 MultiSceneLocation 重载（缓存坐标已是世界坐标，不能再按子场景换算）。
                MultiSceneLocation boat;
                if (TryFindAutotestBoatLocation(out boat, notes)) yield return BestiaryP7LoadAndTeleport(boat, notes);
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

        private IEnumerator BestiaryP7LoadAndTeleport(string sceneId, Vector3 position, List<string> notes, bool subSceneLocation = true)
        {
            UniTask<bool> teleport = default(UniTask<bool>);
            bool started = false;
            try
            {
                teleport = MultiSceneCore.Instance.LoadAndTeleport(sceneId, position, subSceneLocation);
                started = true;
            }
            catch (Exception e) { notes.Add("load_and_teleport_threw:" + e.GetType().Name); }
            if (started) yield return BestiaryP7AwaitTeleport(teleport, notes);
        }

        private IEnumerator BestiaryP7LoadAndTeleport(MultiSceneLocation location, List<string> notes)
        {
            UniTask<bool> teleport = default(UniTask<bool>);
            bool started = false;
            try
            {
                teleport = MultiSceneCore.Instance.LoadAndTeleport(location);
                started = true;
            }
            catch (Exception e) { notes.Add("load_and_teleport_threw:" + e.GetType().Name); }
            if (started) yield return BestiaryP7AwaitTeleport(teleport, notes);
        }

        private IEnumerator BestiaryP7AwaitTeleport(UniTask<bool> teleport, List<string> notes)
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (teleport.Status == UniTaskStatus.Pending && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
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
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f);
            // 2026-12-19 改固定栖息地：每张图只在开图挑的几处窝里出，玩家走近（不超过群系环的外圈）才出来。
            // 先原地等 BestiaryP7HauntStillSeconds 秒（进图点附近就有窝时该在这里出），再像玩家循着地图上的兽窝图钉走一样，
            // 每 BestiaryP7HauntHopSeconds 秒换到下一处窝外围（由近到远），记下每次挪到哪一处。
            var hops = new List<string>();
            var tried = new HashSet<int>();
            var blocks = new HashSet<string>();
            float nextHop = started + BestiaryP7HauntStillSeconds;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid != null && raid.FirstSource == BestiaryPointSource.None)
            {
                yield return WaitAutotestReal(0.5f);
                BestiaryRaid now = BestiaryP7Raid();
                if (!ReferenceEquals(now, raid)) { raid = null; break; }
                blocks.Add(raid.DevLastBlock.ToString());
                if (Time.realtimeSinceStartup >= nextHop && raid.FirstSource == BestiaryPointSource.None)
                {
                    string hop = BestiaryP7DenHop(raid, tried);
                    if (hop != null) hops.Add(hop);
                    nextHop = Time.realtimeSinceStartup + (hop != null && hop.Contains("@") ? BestiaryP7HauntHopSeconds : 0.5f);
                }
            }
            if (raid == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "raid_closed_while_waiting", null)); yield break; }
            string metrics = "biome=" + raid.Biome.Id + ",ceiling=" + raid.CeilingValue + ",garrison_slots=" + raid.GarrisonSlots
                + ",den_hops=" + (hops.Count == 0 ? "none" : string.Join(";", hops.ToArray())) + ",dens=" + raid.Habitats.Count + "/" + raid.Habitats.Candidates
                + ",haunts=" + raid.HauntCount + ",first=" + raid.FirstSource + ",from_garrison=" + raid.SpawnedFrom(BestiaryPointSource.Garrison)
                + ",from_ring=" + raid.SpawnedFrom(BestiaryPointSource.Ring) + ",from_haunt=" + raid.SpawnedFrom(BestiaryPointSource.Haunt)
                + ",from_habitat=" + raid.SpawnedFrom(BestiaryPointSource.Habitat)
                + ",from_official=" + raid.SpawnedFrom(BestiaryPointSource.Official) + ",blocks_seen=" + string.Join("|", new List<string>(blocks).ToArray())
                + ",pipeline={" + raid.DevPipeline() + "},summary=" + AutotestShort(raid.Summary(), 400);
            string reason = null;
            if (raid.FirstSource == BestiaryPointSource.None) reason = ShouldAbort() ? DescribeAbortReason() : "no_natural_spawn_within_" + seconds.ToString("F0", CultureInfo.InvariantCulture) + "s";
            else if (raid.CeilingValue <= 0) reason = "ceiling_zero";
            else if (raid.Habitats.Count == 0) reason = "no_dens_planned";
            else if (raid.Biome.UsesHaunts ? raid.HauntCount == 0 : raid.GarrisonSlots == 0) reason = raid.Biome.UsesHaunts ? "no_haunts" : "no_garrison_slots_registered";
            else if (!allowed.Contains(raid.FirstSource)) reason = "first_spawn_from_unexpected_source";
            string outcome = reason == null ? "PASS" : ShouldAbort() ? "SKIP" : "FAIL";
            record.Assertions.Add(AutotestAssertion(label, outcome, reason, metrics));
        }

        /// <summary>原地先等几秒，之后每隔几秒换到下一处窝（或出没点）旁边（真实秒）。</summary>
        private const float BestiaryP7HauntStillSeconds = 8f, BestiaryP7HauntHopSeconds = 12f;

        /// <summary>
        /// 挪到还没去过的、离主角最近的那处窝外围：离窝中心「官方 25 m + 窝的半径 + 3」到群系环外圈之间（窝里的成员散在半径内，
        /// 出来时要离玩家不近于 25 m；超过外圈窝不醒），先验落点和通向窝中心的实际路线。返回「窝下标@落点离它多远」，挪不过去返回「窝下标:原因」，都去过了返回 null。
        /// unwokenOnly：只挑还没醒的窝（P8 赤月夜要等一处窝在赤月夜里醒来才换家族）。
        /// </summary>
        private static string BestiaryP7DenHop(BestiaryRaid raid, HashSet<int> tried, bool unwokenOnly = false)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryHabitats dens = raid.Habitats;
            if (player == null || dens == null) return null;
            Vector3 at = player.transform.position;
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < dens.Count; i++)
            {
                if (tried.Contains(i) || dens.SceneOf(i) == BestiaryHabitats.DevNotLoaded || (unwokenOnly && dens.NestOf(i).Woken)) continue;
                Vector3 c = dens.Center(i);
                float d = (new Vector3(c.x, at.y, c.z) - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) return null;
            tried.Add(best);
            Vector3 den = dens.Center(best);
            AstarPath astar = AstarPath.active;
            if (astar == null || astar.isScanning) { tried.Remove(best); return best + ":navigation_not_ready"; }
            NNInfo node = astar.GetNearest(den, NNConstraint.Walkable);
            if (node.node == null || (node.position - den).sqrMagnitude > 16f || Mathf.Abs(node.position.y - den.y) > 2.5f)
                return best + ":no_walkable_den";
            float outer = raid.Biome.RingMax - 2f, inner = Mathf.Min(outer, BestiaryRules.OfficialMinSpawnDistance + dens.Radius + 3f);
            Vector3 toward = Vector3.ProjectOnPlane(at - den, Vector3.up).normalized;
            if (toward.sqrMagnitude < 0.01f) toward = Vector3.forward;
            int snapped = 0, inBand = 0;
            for (int i = 0; i < 32; i++)
            {
                float radius = Mathf.Lerp(inner, outer, i < 16 ? 0f : i < 24 ? 0.4f : 0.8f);
                Vector3 raw = node.position + Quaternion.AngleAxis(i < 16 ? 22.5f * i : 45f * i + 22.5f, Vector3.up) * toward * radius;
                Vector3 landed;
                if (!SpawnPositionHelper.TryResolveReachableFrom(raw, node.position, 4f, 0f, out landed)) continue;
                snapped++;
                float h = BestiaryP7Horizontal(landed, den);
                if (h < inner - 2f || h > raid.Biome.RingMax) continue;
                inBand++;
                if (!FieldAdventureRoute.IsWalkable(landed, node.position)) continue;
                string gate;
                if (!AutotestWriteAllowed(out gate)) return best + ":" + gate;
                player.SetPosition(landed);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                return best + "@" + h.ToString("F0", CultureInfo.InvariantCulture) + "m";
            }
            return best + ":no_route_to_den(snapped=" + snapped + ",in_band=" + inBand + ")";
        }

        /// <summary>
        /// 挪到还没去过的、离主角最近的那处出没点的环带中段（先验落点和通向出没点的实际路线）。
        /// 返回「出没点 id@落点离它多远」，挪不过去返回「id:原因」，出没点都去过了返回 null。
        /// </summary>
        private static string BestiaryP7HauntHop(BestiaryBiome biome, HashSet<int> tried)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return null;
            Vector3 at = player.transform.position;
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < biome.Haunts.Count; i++)
            {
                if (tried.Contains(i)) continue;
                BestiaryHauntSite h = biome.Haunts[i];
                float d = (new Vector3(h.X, at.y, h.Z) - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) return null;
            tried.Add(best);
            BestiaryHauntSite site = biome.Haunts[best];
            Vector3 haunt = new Vector3(site.X, site.Y, site.Z);
            AstarPath astar = AstarPath.active;
            if (astar == null || astar.isScanning) { tried.Remove(best); return site.Id + ":navigation_not_ready"; }
            NNInfo node = astar.GetNearest(haunt, NNConstraint.Walkable);
            if (node.node == null || (node.position - haunt).sqrMagnitude > 16f || Mathf.Abs(node.position.y - haunt.y) > 2.5f)
                return site.Id + ":no_walkable_haunt";
            Vector3 toward = Vector3.ProjectOnPlane(at - haunt, Vector3.up).normalized;
            if (toward.sqrMagnitude < 0.01f) toward = Vector3.forward;
            int snapped = 0, inRing = 0;
            for (int i = 0; i < 32; i++)
            {
                // 小浮岛只容得下环带内沿；仍然用正式距离和整段路线验收。
                float radius = i < 16 ? biome.RingMin + 1f : Mathf.Lerp(biome.RingMin, biome.RingMax, i < 24 ? 0.3f : 0.65f);
                Vector3 raw = node.position + Quaternion.AngleAxis(i < 16 ? 22.5f * i : 45f * i + 22.5f, Vector3.up) * toward * radius;
                Vector3 landed;
                if (!SpawnPositionHelper.TryResolveReachableFrom(raw, node.position, 4f, 0f, out landed)) continue;
                snapped++;
                if (!BestiaryRules.InRing(biome, (haunt - landed).sqrMagnitude)
                    || !BestiaryRules.InRing(biome, (node.position - landed).sqrMagnitude)) continue;
                inRing++;
                if (!FieldAdventureRoute.IsWalkable(landed, node.position)) continue;
                string gate;
                if (!AutotestWriteAllowed(out gate)) return site.Id + ":" + gate;
                player.SetPosition(landed);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                return site.Id + "@" + BestiaryP7Horizontal(landed, haunt).ToString("F0", CultureInfo.InvariantCulture) + "m";
            }
            return site.Id + ":no_route_to_haunt(snapped=" + snapped + ",in_ring=" + inRing + ")";
        }

        private static float BestiaryP7Horizontal(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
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
            // 巢穴在别的子场景（风暴区的巢穴在地下 Level_StormZone_B0，进图落在地面 Level_StormZone_1）：生产按设计只在那一层加载了才挂图钉、
            // 才刷巢穴主。先经官方 MultiSceneCore.LoadAndTeleport 下到那一层（与 BossRush 进风暴区地下同一个入口），再找距离带里的落点。
            bool sceneLoaded;
            string lairScene = lairs.DevSceneOf(site, out sceneLoaded);
            if (!sceneLoaded && lairScene != null && MultiSceneCore.Instance != null)
            {
                record.Notes.Add("lair_subscene_load=" + lairScene);
                string sceneId = null;
                foreach (var entry in MultiSceneCore.Instance.SubScenes)
                    if (entry != null && (entry.sceneID == lairScene || (entry.Info != null && entry.Info.SceneReference.Name == lairScene)))
                    { sceneId = entry.sceneID; break; }
                if (sceneId == null) { AutotestFail(record, label, "lair_scene_id_not_registered", lairScene, true); yield break; }
                record.Notes.Add("lair_scene_id=" + sceneId);
                // 巢穴表里的中心直接用于世界刷点。官方传 true 会额外经小地图转换，缺映射时返回 false。
                yield return BestiaryP7LoadAndTeleport(sceneId, center, record.Notes, subSceneLocation: false);
                float settle = Time.realtimeSinceStartup + 10f;
                while (!ShouldAbort() && Time.realtimeSinceStartup < settle && !(lairs.DevSceneOf(site, out sceneLoaded) != null && sceneLoaded)) yield return null;
                yield return WaitAutotestReal(1f);
                if (!ReferenceEquals(BestiaryP7Raid(), raid)) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "raid_closed_while_loading_lair_subscene", lairScene)); yield break; }
            }
            if (!sceneLoaded)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "lair_subscene_not_loaded:" + lairScene, lairs.Describe()));
                yield break;
            }
            float distance;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || !BestiaryP7LairLanding(center, player.transform.position, out landed, out distance))
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", player == null ? "no_player" : "no_reachable_landing_in_trigger_band", lairs.Describe()));
                yield break;
            }
            // 进图落点已在距离带里时（enter_mod:<图>:lair），巢穴主在这一步之前就按生产规则刷出来了（2026-12-01 实机末班编组站：
            // 进图时离 74 m 刷出煤块魔像，这一步只数「新刷的」就等满 60 秒判没刷）。已在场的照样算刷出，图钉照核。
            bool already = lairs.DevBossAlive(site);
            player.SetPosition(landed);
            int spawnedBefore = lairs.Spawned, failuresBefore = lairs.BodyFailures;
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 5f, 590f);
            bool spawned = false, pinned = false;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                if (!ReferenceEquals(BestiaryP7Raid(), raid)) break;
                spawned = lairs.Spawned > spawnedBefore || (already && lairs.DevBossAlive(site));
                pinned = lairs.PinOfSite(site) != 0;
                if (spawned && pinned) break;
                if (lairs.BodyFailures > failuresBefore) break;
                yield return WaitAutotestReal(0.5f);
            }
            string metrics = "site=" + site + ",scene=" + lairScene + ",distance_m=" + distance.ToString("F0", CultureInfo.InvariantCulture) + ",spawned=" + lairs.Spawned
                + ",already_on_field=" + already + ",pin=" + lairs.PinOfSite(site) + ",body_failures=" + lairs.BodyFailures + ",last_failure=" + lairs.LastFailure + "," + lairs.Describe();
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
