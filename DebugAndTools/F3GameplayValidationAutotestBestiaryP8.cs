#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP8.cs - 百兽志全自动验收：世界事件（P8 赤月夜、斥候逃脱、兽潮与号角、蜂群群飞）的动作与断言
// ============================================================================
// 步骤在 Assets/Data/BestiaryAutotest.json 的 p8_* 阶段（BEST_AUTO_P8_*，清单 M_BESTIARY_81–89），排在 p1_ledger 之前：
// 本段打倒的怪会记进百兽志统计，P1 的 ledger_restore 按开跑前的原文整份换回。名单与分派各加一行在
// F3GameplayValidationAutotestBestiary.cs（tests/BestiaryAutotestTableGuard.py 核三方一致）。
// 强制事件只改这一趟的内存（BestiaryRaid 的 Dev 区块，Events/BestiaryRaidEvents.cs），不写存档：
//   p8_force_red_moon:on|off   开 / 关赤月夜（不看夜里与巢穴主门槛；开着时不按天亮收场）。
//   p8_red_moon_wait:<秒>      等普通刷怪自己刷出一只赤月夜家族（RedMoonPick 在窝醒来时换家族；名额被占满时打倒最远的一只普通家族怪腾位）。
//                              2026-12-19 改固定栖息地后，赤月夜家族只在赤月夜里醒来的窝里出：原地先等几秒，再一处处挪到还没醒的窝外围。
//   p8_doors:<米>              赤月夜里，对主角身边的门与全图要钥匙的门各取几扇，经赤月夜破门的同一条路处理一次
//                              （普通门开、钥匙门 / 任务门只记下）；收场时生产代码复核关卡数据。
//   p8_force_scout:<秒>        放一只斥候并等它刷出来（白名单照看）。
//   p8_scout_escape:<秒>       当作斥候逃掉，并把逃掉的时刻往前拨这么多秒（猎杀队仍按 60 秒判，验收不干等）。
//   p8_hunters_wait:<秒>       等猎杀队刷出来。          p8_hunters_clear:<秒>   打倒猎杀队，直到事件收场。
//   p8_scout_down              以主角为来源打下斥候。
//   p8_horn:<秒>               造一支兽潮号角，经官方 Item.IsUsable / Use 吹响（物品接线是真的），看完就销毁。
//   p8_horde_clear:<秒>        把兽潮一批批打倒到收场，同时每半秒记一次存活与上限。
//   p8_events_end              收掉本趟还开着的赤月夜、兽潮、斥候与猎杀队（同 EndEvents，场上成员照留）：同图合成一趟后，
//                              前一段中途失败留下的世界事件不再占着后面几段的刷怪（2026-12-01 农场镇兽潮没收场，P11 拟态一次没刷）。
// 断言（只读）：p8_red_moon:on|off、p8_red_moon_rate、p8_brood_noloot、p8_doors、p8_bodies:<只>、
//   p8_scout:out|escaped|hunting|chasing|gone|down、p8_horde:running|done、p8_swarm。
// 会写状态的入口第一句过 AutotestWriteAllowed（专用测试档门，F3AutotestOrchestratorGuard 的 MUST_GATE）。
// 天色、横幅与重击手感只能人看（覆盖表 M_BESTIARY_85 是人工行）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>名额被占满时多久尝试打倒一只普通敌人腾位（秒，真实时间）。</summary>
        private const float BestiaryP8RoomGap = 2f;
        /// <summary>p8_doors：主角身边取几扇门、全图要钥匙 / 任务门取几扇。</summary>
        private const int BestiaryP8NearDoors = 8, BestiaryP8KeyedDoors = 4;
        /// <summary>猎杀队刷出时刻允许比 60 秒晚多少（名额、刷点、每秒一只的节拍）。</summary>
        private const float BestiaryP8HunterSlack = 30f;

        /// <summary>下面几个字段属于哪一轮（每轮新建 AutotestRun；不是这一轮的一律作废）。</summary>
        private AutotestRun _bestiaryP8Run;
        private int _bestiaryP8DoorsHandled, _bestiaryP8DoorsKeyed, _bestiaryP8DoorsOpened;
        /// <summary>p8_horde_clear 每半秒采样：百兽志存活最多超出上限几只（不超为 0 或负数）、采样次数。</summary>
        private int _bestiaryP8HordeOver = int.MinValue, _bestiaryP8HordeSamples;

        private void BestiaryP8Own()
        {
            if (ReferenceEquals(_bestiaryP8Run, _autotest)) return;
            _bestiaryP8Run = _autotest;
            _bestiaryP8DoorsHandled = _bestiaryP8DoorsKeyed = _bestiaryP8DoorsOpened = 0;
            _bestiaryP8HordeOver = int.MinValue;
            _bestiaryP8HordeSamples = 0;
        }

        private static BestiaryRaid BestiaryP8Raid()
        {
            return BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
        }

        /// <summary>
        /// 事件那一只被存活上限 / 性能上限 / 附近敌对上限挡住时，打倒镜头实际看到的一只普通敌人腾名额（以主角为来源，照常结算）。
        /// 每 BestiaryP8RoomGap 秒最多一只；事件家族、手下、精英不碰。
        /// </summary>
        private IEnumerator BestiaryP8MakeRoom(F3AutotestStepRecord record, BestiaryRaid raid, ref float nextAt)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate) || Time.realtimeSinceStartup < nextAt) return null;
            nextAt = Time.realtimeSinceStartup + BestiaryP8RoomGap;
            var s = new BestiaryGuideSnapshot();
            raid.DevObserve(ref s);
            if (s.Block != BestiarySpawnBlock.AliveCap && s.Block != BestiarySpawnBlock.OfficialActive && s.Block != BestiarySpawnBlock.Crowded)
                return null;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return null;
            // 官方角色自身已经占满性能额度时，打倒百兽志成员也换不出位置。先尝试和玩家连通的清静站位。
            bool officialFull = s.OfficialActive >= s.OfficialCeiling;
            if (officialFull && BestiaryQuietRelocate(record, raid)) return null;
            BestiaryMember candidate = officialFull ? null : raid.DevAmbientRoomTarget(player);
            CharacterMainControl target = candidate != null ? candidate.Character : null;
            if (target == null && (officialFull || s.Block != BestiarySpawnBlock.AliveCap))
                target = raid.DevOrdinaryOpponent(player.transform.position);
            return target == null ? null : BestiaryP8ClearRoom(record, raid, player, target, s.Block);
        }

        private IEnumerator BestiaryP8ClearRoom(F3AutotestStepRecord record, BestiaryRaid raid, CharacterMainControl player,
            CharacterMainControl target, BestiarySpawnBlock block)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) yield break;
            bool seen = false;
            yield return BestiaryFrameActor(record, target, "event_room", onHordeVisible: () => seen = true);
            if (!seen || ShouldAbort() || !AutotestWriteAllowed(out gate) || _autotest.StepFailed || BestiaryP8Raid() != raid ||
                CharacterMainControl.Main != player || target == null || target.Health == null || target.Health.IsDead) yield break;
            var current = new BestiaryGuideSnapshot();
            raid.DevObserve(ref current);
            if (current.Block != block || (block != BestiarySpawnBlock.Crowded && raid.DevBlockNow != block)) yield break;
            BestiaryMember member = target.GetComponent<BestiaryMember>();
            if (member != null && !raid.DevAmbientRoomMember(member)) yield break;
            if (HurtAutotestToDeath(target, player))
            {
                _autotest.LastKilled++;
                record.Notes.Add("room:ordinary_opponent_down,block=" + block + ",family=" + (member != null ? member.FamilyId : "official"));
            }
        }

        // ---------------- 赤月夜 ----------------

        private void BestiaryP8ForceRedMoon(F3AutotestStepRecord record, string mode)
        {
            string label = "action:p8_force_red_moon:" + mode, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryRaid raid = BestiaryP8Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); return; }
            BestiaryP8Own();
            if (mode != "on" && mode != "off") { AutotestFail(record, label, "mode_must_be_on_or_off", mode, true); return; }
            string why = raid.DevForceRedMoon(mode == "on");
            string metrics = raid.DevEventSummary();
            record.Notes.Add("red_moon_" + mode + ":" + metrics);
            if (why != null) AutotestFail(record, label, why, metrics, true);
        }

        private void BestiaryP8EndEvents(F3AutotestStepRecord record)
        {
            const string label = "action:p8_events_end";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryRaid raid = BestiaryP8Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); return; }
            string before = raid.DevEventSummary();
            string why = raid.DevEndEvents();
            record.Notes.Add("events_end:" + before + " -> " + raid.DevEventSummary());
            if (why != null) AutotestFail(record, label, why, before, true);
        }

        /// <summary>等普通刷怪在赤月夜里自己刷出一只赤月夜家族（不经 spawn 动词，证明 RedMoonPick 接上了）。</summary>
        private IEnumerator BestiaryP8RedMoonWait(F3AutotestStepRecord record, float seconds)
        {
            string label = "action:p8_red_moon_wait", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP8Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            if (!raid.DevRedMoonActive) { AutotestFail(record, label, "red_moon_not_active", raid.DevEventSummary(), true); yield break; }
            int before = raid.DevRedMoonFamilySpawned, sinceBefore = raid.DevRedMoonSince;
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f), room = 0f;
            float nextHop = started + BestiaryP7HauntStillSeconds;
            var tried = new HashSet<int>();
            var hops = new List<string>();
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid.DevRedMoonFamilySpawned <= before)
            {
                yield return BestiaryP8MakeRoom(record, raid, ref room);
                if (ShouldAbort() || _autotest.StepFailed) yield break;
                yield return WaitAutotestReal(0.5f);
                if (Time.realtimeSinceStartup < nextHop || raid.DevRedMoonFamilySpawned > before) continue;
                string hop = BestiaryP7DenHop(raid, tried, true);
                if (hop != null) hops.Add(hop);
                nextHop = Time.realtimeSinceStartup + (hop != null && hop.Contains("@") ? BestiaryP7HauntHopSeconds : 0.5f);
            }
            string metrics = "red_moon_family_spawned=" + before + "->" + raid.DevRedMoonFamilySpawned + ",since=" + sinceBefore + "->" + raid.DevRedMoonSince
                + ",den_hops=" + (hops.Count == 0 ? "none" : string.Join(";", hops.ToArray()))
                + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture);
            record.Notes.Add("red_moon_wait:" + metrics);
            if (raid.DevRedMoonFamilySpawned <= before)
                AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "red_moon_family_not_spawned_naturally", metrics + "," + raid.DevEventSummary(), true);
        }

        /// <summary>
        /// 赤月夜破门的同一条路：主角 radius 米内最近的几扇门、全图最近的几扇要钥匙的门，各经 BestiaryRaid.DevRedMoonDoor 处理一次。
        /// 找门在这里（Dev 构建、只跑一次），生产代码不扫场景。
        /// </summary>
        private void BestiaryP8Doors(F3AutotestStepRecord record, float radius)
        {
            string label = "action:p8_doors", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryRaid raid = BestiaryP8Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); return; }
            if (!raid.DevRedMoonActive) { AutotestFail(record, label, "red_moon_not_active", null, true); return; }
            BestiaryP8Own();
            Vector3 at = player.transform.position;
            var near = new List<Door>();
            var keyed = new List<Door>();
            foreach (Door door in UnityEngine.Object.FindObjectsOfType<Door>())
            {
                if (door == null) continue;
                if (!door.NoRequireItem) keyed.Add(door);
                else if (Vector3.Distance(door.transform.position, at) <= radius) near.Add(door);
            }
            Comparison<Door> byDistance = (a, b) => Vector3.Distance(a.transform.position, at).CompareTo(Vector3.Distance(b.transform.position, at));
            near.Sort(byDistance);
            keyed.Sort(byDistance);
            int normal = 0, already = 0, keyedSeen = 0, locked = 0;
            var picked = new List<Door>();
            for (int i = 0; i < near.Count && i < BestiaryP8NearDoors; i++) picked.Add(near[i]);
            for (int i = 0; i < keyed.Count && i < BestiaryP8KeyedDoors; i++) picked.Add(keyed[i]);
            foreach (Door door in picked)
            {
                BestiaryDoorKind kind;
                string why = raid.DevRedMoonDoor(door, out kind);
                if (why != null) { AutotestFail(record, label, why, null, true); return; }
                switch (kind)
                {
                    case BestiaryDoorKind.Normal: normal++; break;
                    case BestiaryDoorKind.AlreadyOpen: already++; break;
                    case BestiaryDoorKind.Keyed: keyedSeen++; break;
                    default: locked++; break;
                }
            }
            _bestiaryP8DoorsHandled += picked.Count;
            _bestiaryP8DoorsKeyed += keyedSeen + locked;
            _bestiaryP8DoorsOpened += normal;
            string metrics = "near=" + near.Count + ",keyed_in_scene=" + keyed.Count + ",handled=" + picked.Count + ",normal_opened=" + normal
                + ",already_open=" + already + ",keyed=" + keyedSeen + ",locked=" + locked + ",radius=" + radius.ToString("F0", CultureInfo.InvariantCulture);
            record.Notes.Add("doors:" + metrics);
            if (picked.Count == 0) AutotestFail(record, label, "no_door_found", metrics, true);
        }

        // ---------------- 斥候逃脱与猎杀队 ----------------

        private IEnumerator BestiaryP8ForceScout(F3AutotestStepRecord record, float seconds)
        {
            string label = "action:p8_force_scout", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP8Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            string why = raid.DevForceScout();
            if (why != null) { AutotestFail(record, label, why, raid.DevEventSummary(), true); yield break; }
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f), room = 0f;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid.DevScoutPhase == BestiaryScoutPhase.Pending)
            {
                yield return BestiaryP8MakeRoom(record, raid, ref room);
                if (ShouldAbort() || _autotest.StepFailed) yield break;
                yield return WaitAutotestReal(0.5f);
            }
            string metrics = "phase=" + raid.DevScoutPhase + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture);
            record.Notes.Add("scout:" + metrics);
            if (raid.DevScoutPhase != BestiaryScoutPhase.Out)
                AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "scout_not_out", metrics + "," + raid.DevEventSummary(), true);
        }

        private void BestiaryP8ScoutEscape(F3AutotestStepRecord record, float skip)
        {
            string label = "action:p8_scout_escape", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryRaid raid = BestiaryP8Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); return; }
            // 贴近截图时它已经被惊动、自己跑出 60 m 逃掉了：照样往下走（猎杀队按真实的 60 秒判）。
            if (raid.DevScoutPhase == BestiaryScoutPhase.Escaped) { record.Notes.Add("scout_escaped_by_itself"); return; }
            string why = raid.DevEscapeScout(skip);
            if (why != null) AutotestFail(record, label, why, raid.DevEventSummary(), true);
        }

        private IEnumerator BestiaryP8HuntersWait(F3AutotestStepRecord record, float seconds)
        {
            string label = "action:p8_hunters_wait", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP8Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f), room = 0f;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid.DevScoutPhase == BestiaryScoutPhase.Escaped)
            {
                yield return BestiaryP8MakeRoom(record, raid, ref room);
                if (ShouldAbort() || _autotest.StepFailed) yield break;
                yield return WaitAutotestReal(0.5f);
            }
            string metrics = "phase=" + raid.DevScoutPhase + ",hunter_delay=" + raid.DevHunterDelay.ToString("F1", CultureInfo.InvariantCulture)
                + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture);
            record.Notes.Add("hunters:" + metrics);
            if (raid.DevScoutPhase != BestiaryScoutPhase.Hunting)
                AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "hunters_not_arrived", metrics + "," + raid.DevEventSummary(), true);
        }

        /// <summary>打倒猎杀队（领队与陆续补上的手下），直到斥候事件收场（Gone）。</summary>
        private IEnumerator BestiaryP8HuntersClear(F3AutotestStepRecord record, float seconds)
        {
            string label = "action:p8_hunters_clear", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP8Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); yield break; }
            var hunters = new List<BestiaryMember>();
            int killed = 0;
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f);
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid.DevScoutPhase == BestiaryScoutPhase.Hunting)
            {
                raid.DevHunterMembers(hunters);
                // 队长先倒会触发随从溃逃回收。事件按队长、随从登记，按逆序逐只完成击倒回执。
                for (int i = hunters.Count - 1; i >= 0; i--)
                {
                    BestiaryMember h = hunters[i];
                    if (h == null || !h.Alive) continue;
                    yield return BestiaryFrameActor(record, h.Character, h.FamilyId);
                    if (ShouldAbort() || _autotest.StepFailed) yield break;
                    if (HurtAutotestToDeath(h.Character, player)) { killed++; _autotest.LastKilled++; }
                }
                yield return WaitAutotestReal(0.5f);
            }
            string metrics = "phase=" + raid.DevScoutPhase + ",killed=" + killed + ",hunters_spawned=" + raid.DevHuntersSpawned
                + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture);
            record.Notes.Add("hunters_clear:" + metrics);
            if (raid.DevScoutPhase != BestiaryScoutPhase.Gone || killed == 0 || killed != raid.DevHuntersSpawned)
                AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : raid.DevScoutPhase != BestiaryScoutPhase.Gone
                    ? "hunters_not_cleared" : "hunter_kill_receipts_missing", metrics + "," + raid.DevEventSummary(), true);
        }

        private IEnumerator BestiaryP8ScoutDown(F3AutotestStepRecord record)
        {
            string label = "action:p8_scout_down", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP8Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); yield break; }
            BestiaryMember scout = raid.DevScout;
            if (scout == null || scout.Character == null || !scout.Alive) { AutotestFail(record, label, "scout_not_out", raid.DevEventSummary(), true); yield break; }
            yield return BestiaryFrameActor(record, scout.Character, scout.FamilyId);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            if (!HurtAutotestToDeath(scout.Character, player)) { AutotestFail(record, label, "kill_failed", null, true); yield break; }
            _autotest.LastKilled++;
            record.Notes.Add("scout_down");
            yield return WaitAutotestReal(1f);
        }

        // ---------------- 兽潮与号角 ----------------

        /// <summary>造一支号角，经官方 Item.IsUsable / Use 吹响（CanBeUsed、OnUse 走真的物品接线），吹完应当不能再吹；看完就销毁。</summary>
        private IEnumerator BestiaryP8Horn(F3AutotestStepRecord record, float seconds)
        {
            string label = "action:p8_horn", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP8Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); yield break; }
            BestiaryP8Own();
            string metrics;
            string why = BestiaryP8BlowHorn(player, out metrics);
            record.Notes.Add("horn:" + metrics);
            if (why != null) { AutotestFail(record, label, why, metrics + "," + raid.DevEventSummary(), true); yield break; }
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 1f, 60f);
            // 号角先登记兽潮；第一处合法落脚点可能在后续生态 Tick 才找到，地图图钉到那时才有坐标。
            bool watchBanner = record.Id == "BEST_AUTO_FXB2_REAL_HORDE";
            while (!ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                var banner = BestiaryFxInkBanner.Current;
                // 收场演练先拍真实开场横幅；地图用例单独核对图钉。官方 HUD 恢复显示后才开始横幅淡入。
                if (raid.DevHordeActive && (watchBanner ? banner != null && banner.CanvasVisible && banner.Alpha >= 0.5f : raid.DevHordePinned)) break;
                yield return WaitAutotestReal(0.25f);
            }
            if (!raid.DevHordeActive) AutotestFail(record, label, "horde_not_started", raid.DevEventSummary(), true);
        }

        private static string BestiaryP8BlowHorn(CharacterMainControl player, out string metrics)
        {
            metrics = "type=" + BestiaryItemIds.BeastTideHorn;
            Item item = null;
            try
            {
                if (!BossRushDynamicItemRegistry.EnsureRegistered(BestiaryItemIds.BeastTideHorn)) return "horn_not_registered";
                item = ItemAssetsCollection.InstantiateSync(BestiaryItemIds.BeastTideHorn);
                if (item == null) return "horn_instantiate_failed";
                bool behavior = item.GetComponent<BestiaryBeastTideHornUsage>() != null;
                bool usableBefore = item.IsUsable(player);
                metrics += ",behavior=" + behavior + ",usable_before=" + usableBefore + ",use_time=" + item.UseTime.ToString("F1", CultureInfo.InvariantCulture);
                if (!behavior) return "horn_has_no_usage_behavior";
                if (!usableBefore) return "horn_not_usable_in_raid";
                item.Use(player);
                bool usableAfter = item.IsUsable(player);
                metrics += ",usable_after=" + usableAfter;
                return usableAfter ? "horn_still_usable_during_horde" : null;
            }
            catch (Exception e)
            {
                return "horn_threw:" + e.GetType().Name + ":" + e.Message;
            }
            finally
            {
                if (item != null)
                {
                    try { item.DestroyTree(); }
                    catch (Exception e) { ModBehaviour.DevLog("[Validation] 兽潮号角用例销毁样品失败: " + e.Message); }
                }
            }
        }

        /// <summary>把兽潮一批批打倒到收场；每半秒记一次百兽志存活与上限（断言 p8_horde:done 核没有超过）。</summary>
        private IEnumerator BestiaryP8HordeClear(F3AutotestStepRecord record, float seconds)
        {
            string label = "action:p8_horde_clear", gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP8Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); yield break; }
            if (!raid.DevHordeActive) { AutotestFail(record, label, "horde_not_running", raid.DevEventSummary(), true); yield break; }
            BestiaryP8Own();
            var members = new List<BestiaryMember>();
            int killed = 0, chased = 0;
            _bestiaryP8HordeOver = int.MinValue;
            _bestiaryP8HordeSamples = 0;
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f);
            float nextProgress = started, nextRoom = started;
            float lastChange = started;
            int lastSpawned = -1, lastYielded = -1, lastAlive = -1;
            // 兽潮持续数分钟。进度和本步都进同一轮文字记录；即使进程退出也能定位到最后一批。
            WriteAutotestReport();
            bool returnedToStart = false;
            float noPointSince = -1f;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid.DevHordeActive)
            {
                var s = new BestiaryGuideSnapshot();
                raid.DevObserve(ref s);
                _bestiaryP8HordeOver = Math.Max(_bestiaryP8HordeOver, s.Alive - s.AliveCap);
                _bestiaryP8HordeSamples++;
                raid.DevHordeMembers(members);
                if (members.Count == 0 && s.Block == BestiarySpawnBlock.NoPoint)
                {
                    if (noPointSince < 0f) noPointSince = Time.realtimeSinceStartup;
                    if (!returnedToStart && Time.realtimeSinceStartup - noPointSince > 8f && BestiarySolidFloor(_bestiaryRaidStart))
                    {
                        player.SetPosition(_bestiaryRaidStart);
                        if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                        record.Notes.Add("horde_returned_to_raid_entry=" + _bestiaryRaidStart);
                        returnedToStart = true;
                    }
                }
                else noPointSince = -1f;
                bool capBlocked = s.Block == BestiarySpawnBlock.AliveCap || s.Block == BestiarySpawnBlock.OfficialActive;
                if (members.Count != 0 || !capBlocked || lastAlive != s.Alive || lastSpawned != raid.DevHordeSpawned || lastYielded != raid.DevHordeRoomYields)
                    lastChange = Time.realtimeSinceStartup;
                lastSpawned = raid.DevHordeSpawned;
                lastYielded = raid.DevHordeRoomYields;
                lastAlive = s.Alive;
                if (Time.realtimeSinceStartup - lastChange >= 45f)
                {
                    AutotestFail(record, label, "horde_capacity_stalled", "block=" + s.Block + ",awake=" + s.OfficialActive + "+" + s.Active
                        + "/" + s.OfficialCeiling + ",killed_here=" + killed + "," + raid.DevEventSummary(), true);
                    yield break;
                }
                if (Time.realtimeSinceStartup >= nextProgress)
                {
                    nextProgress = Time.realtimeSinceStartup + 10f;
                    WriteRaw("BESTIARY_HORDE_PROGRESS | " + record.Id + " | killed=" + raid.DevHordeKilled
                        + "/" + BestiaryEventRules.HordeTotal + ",spawned=" + raid.DevHordeSpawned + ",active_members=" + members.Count
                        + ",alive=" + s.Alive + "/" + s.AliveCap + ",awake=" + s.OfficialActive + "+" + s.Active + "/" + s.OfficialCeiling
                        + ",block=" + s.Block + ",room_yields=" + raid.DevHordeRoomYields);
                }
                // 没有兽潮目标且场上名额已满时，只打当前正常出击里可见的普通敌人。
                // 此击不计兽潮击杀；官方和百兽志原有的上限仍由 ContinueHorde 执行。
                if (members.Count == 0)
                {
                    yield return BestiaryP8MakeRoom(record, raid, ref nextRoom);
                    if (ShouldAbort() || _autotest.StepFailed) yield break;
                }
                chased = Math.Max(chased, raid.DevChasing(members));
                foreach (BestiaryMember m in members)
                {
                    if (m == null || !m.Alive) continue;
                    bool visible = false;
                    yield return BestiaryFrameActor(record, m.Character, m.FamilyId, onHordeVisible: () => visible = true);
                    if (ShouldAbort() || _autotest.StepFailed) yield break;
                    if (!visible || m == null || !m.Alive) continue;
                    if (HurtAutotestToDeath(m.Character, player)) { killed++; _autotest.LastKilled++; }
                }
                yield return WaitAutotestReal(0.5f);
            }
            string metrics = "killed_here=" + killed + ",horde_killed=" + raid.DevHordeKilled + ",spawned=" + raid.DevHordeSpawned + ",max_chasing=" + chased
                + ",max_over_cap=" + _bestiaryP8HordeOver + ",samples=" + _bestiaryP8HordeSamples
                + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture);
            record.Notes.Add("horde_clear:" + metrics);
            if (killed == 0 && !ShouldAbort()) AutotestFail(record, label, "no_visible_player_kill", metrics, true);
            if (raid.DevHordeActive)
                AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "horde_not_finished", metrics + "," + raid.DevEventSummary(), true);
        }

        // ---------------- 断言（只读） ----------------

        private F3AutotestAssertion EvaluateBestiaryP8Assert(string label, string[] args)
        {
            BestiaryRaid raid = BestiaryP8Raid();
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            string summary = raid.DevEventSummary();
            switch (Arg(args, 0))
            {
                case "p8_red_moon":
                {
                    string mode = Arg(args, 1);
                    string want = BestiaryRedMoon.FamilyFor(raid.Biome.Id);
                    string metrics = "mode=" + mode + ",family_for=" + (want ?? "none") + ",static_active=" + BestiaryRedMoon.Active + "," + summary;
                    if (mode == "on")
                        return AutotestBool(label, raid.DevRedMoonActive && BestiaryRedMoon.Active && raid.DevSkyShown && want != null
                            && string.Equals(want, raid.DevRedMoonFamilyId, StringComparison.Ordinal), "red_moon_not_on", metrics);
                    if (mode == "off")
                        return AutotestBool(label, !raid.DevRedMoonActive && !BestiaryRedMoon.Active && !raid.DevSkyShown, "red_moon_not_off", metrics);
                    return AutotestAssertion(label, "FAIL", "mode_must_be_on_or_off", mode);
                }
                case "p8_red_moon_rate":
                {
                    var s = new BestiaryGuideSnapshot();
                    raid.DevObserve(ref s);
                    bool ok = raid.DevRedMoonActive && raid.DevRedMoonSince >= 1 && raid.DevRedMoonFamilySpawned >= 1
                        && raid.DevEventAliveOver == 0 && s.Alive <= s.AliveCap;
                    return AutotestBool(label, ok, "red_moon_rate_wrong", "alive=" + s.Alive + "/" + s.AliveCap + ",block=" + s.Block + "," + summary);
                }
                case "p8_brood_noloot":
                    return AutotestBool(label, raid.DevRedMoonBrood >= 1 && raid.DevRedMoonBroodLoot == 0,
                        raid.DevRedMoonBrood < 1 ? "no_red_moon_brood" : "red_moon_brood_drops_loot", summary);
                case "p8_doors":
                {
                    string metrics = "handled=" + _bestiaryP8DoorsHandled + ",keyed_checked=" + _bestiaryP8DoorsKeyed + ",opened=" + _bestiaryP8DoorsOpened
                        + (_bestiaryP8DoorsKeyed == 0 ? ",note=no_key_or_quest_door_in_scene" : "") + "," + summary;
                    bool ok = !raid.DevRedMoonActive && raid.DevDoorChanged == -1 && raid.DevDoorCount > 0 && _bestiaryP8DoorsHandled > 0;
                    return AutotestBool(label, ok, raid.DevRedMoonActive ? "red_moon_still_active" : raid.DevDoorChanged != -1 ? "keyed_door_level_data_changed" : "no_door_recorded", metrics);
                }
                case "p8_bodies":
                {
                    int want = ArgInt(args, 1, 1);
                    return AutotestBool(label, raid.DevEventBodies >= want && raid.DevEventBodyFailures == 0,
                        raid.DevEventBodyFailures > 0 ? "event_body_failed" : "too_few_event_bodies", "want=" + want + "," + summary);
                }
                case "p8_scout": return BestiaryP8AssertScout(label, raid, Arg(args, 1), summary);
                case "p8_horde": return BestiaryP8AssertHorde(label, raid, Arg(args, 1), summary);
                case "p8_swarm":
                {
                    int live = 0;
                    foreach (BestiaryFxSwarm swarm in UnityEngine.Object.FindObjectsOfType<BestiaryFxSwarm>())
                        if (swarm != null && swarm.isActiveAndEnabled) live++;
                    return AutotestBool(label, live > 0 && BestiaryFxSwarm.Attached > 0 && BestiaryFxSwarm.Failures == 0,
                        BestiaryFxSwarm.Failures > 0 ? "swarm_body_failed" : "no_live_swarm",
                        "live=" + live + ",attached=" + BestiaryFxSwarm.Attached + ",failures=" + BestiaryFxSwarm.Failures);
                }
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }

        private static F3AutotestAssertion BestiaryP8AssertScout(string label, BestiaryRaid raid, string mode, string summary)
        {
            BestiaryScoutPhase phase = raid.DevScoutPhase;
            switch (mode)
            {
                case "out":
                    return AutotestBool(label, phase == BestiaryScoutPhase.Out && raid.DevScout != null && raid.DevScout.Alive && raid.DevScoutPinned,
                        phase != BestiaryScoutPhase.Out ? "scout_not_out" : "scout_not_pinned", summary);
                case "escaped":
                    return AutotestBool(label, phase == BestiaryScoutPhase.Escaped && raid.DevScout == null, "scout_not_escaped", summary);
                case "hunting":
                {
                    float delay = raid.DevHunterDelay;
                    bool onTime = delay >= BestiaryEventRules.HuntersDelay - 0.5f && delay <= BestiaryEventRules.HuntersDelay + BestiaryP8HunterSlack;
                    bool ok = phase == BestiaryScoutPhase.Hunting && raid.DevHuntersSpawned >= 1 && raid.DevHunterPinned && onTime;
                    return AutotestBool(label, ok, phase != BestiaryScoutPhase.Hunting ? "hunters_not_hunting" : !onTime ? "hunters_not_on_time" : "hunters_not_pinned", summary);
                }
                case "chasing":
                {
                    var hunters = new List<BestiaryMember>();
                    raid.DevHunterMembers(hunters);
                    int chasing = raid.DevChasing(hunters);
                    return AutotestBool(label, phase == BestiaryScoutPhase.Hunting && hunters.Count >= 1 && chasing >= 1,
                        hunters.Count == 0 ? "hunters_gone_before_killed" : "hunters_not_chasing", "alive=" + hunters.Count + ",chasing=" + chasing + "," + summary);
                }
                case "gone":
                    return AutotestBool(label, phase == BestiaryScoutPhase.Gone && raid.DevHuntersAlive == 0, "scout_event_not_over", summary);
                case "down":
                    return AutotestBool(label, phase == BestiaryScoutPhase.Down && raid.DevHuntersSpawned == 0 && raid.DevHuntersAlive == 0,
                        phase != BestiaryScoutPhase.Down ? "scout_not_down" : "hunters_came_after_scout_down", summary);
            }
            return AutotestAssertion(label, "FAIL", "unknown_scout_phase", mode);
        }

        private F3AutotestAssertion BestiaryP8AssertHorde(string label, BestiaryRaid raid, string mode, string summary)
        {
            BestiaryHordeHud hud = raid.DevHordeHud;
            switch (mode)
            {
                case "running":
                {
                    bool hudOk = hud != null && !hud.Closing && hud.ShownTotal == BestiaryEventRules.HordeTotal;
                    return AutotestBool(label, raid.DevHordeActive && hudOk && raid.DevHordePinned,
                        !raid.DevHordeActive ? "horde_not_running" : !hudOk ? "horde_hud_missing" : "horde_not_pinned", summary);
                }
                case "done":
                {
                    int huds = UnityEngine.Object.FindObjectsOfType<BestiaryHordeHud>().Length;
                    int closing = 0;
                    foreach (BestiaryHordeHud h in UnityEngine.Object.FindObjectsOfType<BestiaryHordeHud>()) if (h != null && h.Closing) closing++;
                    bool capOk = raid.DevEventAliveOver == 0 && _bestiaryP8HordeSamples > 0 && _bestiaryP8HordeOver <= 0;
                    bool ok = !raid.DevHordeActive && raid.DevHordeKilled >= BestiaryEventRules.HordeTotal && raid.DevHordeRewards > 0
                        && hud == null && !raid.DevHordePinned && huds == closing && capOk;
                    string why = raid.DevHordeActive ? "horde_still_running" : raid.DevHordeKilled < BestiaryEventRules.HordeTotal ? "horde_too_few_killed"
                        : raid.DevHordeRewards <= 0 ? "horde_no_reward" : !capOk ? "horde_over_alive_cap" : "horde_hud_or_pin_left";
                    return AutotestBool(label, ok, why, "huds=" + huds + ",closing=" + closing + ",max_over_cap=" + _bestiaryP8HordeOver + "," + summary);
                }
            }
            return AutotestAssertion(label, "FAIL", "unknown_horde_phase", mode);
        }
    }
}
#endif
