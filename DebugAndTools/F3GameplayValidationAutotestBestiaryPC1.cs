#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryPC1.cs - 百兽志全自动验收里 PC1「12 种消耗品的使用效果」的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的动词分派转进来（步骤 id BEST_AUTO_PC1_，清单 M_BESTIARY_45–50）。
// 两个出击阶段：pc1_gz（零号区，各件逐一用）与 pc1_gz_next（回基地再进零号区，核巢穴信物下一趟生效）。
// 每件都经官方使用入口：造一件样品，核挂着 BestiaryConsumableUsage、读条时长，再 item.IsUsable / item.Use（官方 CA_UseItem
//   只在 IsUsable 为真时读条并扣一个，所以「不扣」= IsUsable 为假）。样品用完即销毁，不进背包、不改背包数量。
//   pc1_lure                 诱饵三种情形：稀有已出用不了；本趟已用用不了；开图已掷中仍能用（照扣）；都没掷中时用掉，
//                            每个稀有家族 = BestiaryConsumableRules.AfterLure(同一个种子、同一个下标)；跑完按原样写回本趟内存
//   pc1_token_use            巢穴信物：能用，用掉后存档里待生效；再用一枚用不了（不叠、不扣）
//   pc1_base_refuse          回到基地：11 件出击用的都用不了；巢穴信物待生效时也用不了
//   pc1_token_spent          下一趟开图：待生效清掉、这张图的巢穴主都在家；原本就待生效的记回去
//   pc1_insulate             绝缘贴：官方 Health.ElementFactor(电) 正好减半，以固定电伤真打一下掉血也减半；生效中再用不了；到点还原
//   pc1_ward:<salve|neutralizer|heat>  三件免疫：先经真实施加入口挂上（中招）→ 用掉后摘掉（解除）→ 60 秒内再施加挂不上（免疫）
//                            → 生效中再用不了 → 拨到点后又挂得上。中和剂另核毒的元素系数为 0、官方来源的中毒每秒扫掉；
//                            暖炉贴另核官方寒冷保护 +10、寒冷 buff 摘掉且每秒扫掉
//   pc1_trap:<家族>          道钉夹：放满 3 个后第 4 个用不了；把那只挪到夹子上：0.1 秒内夹住（定身、中档打击感、夹子收掉）
//   pc1_trap_free            3 秒后放开；夹子少了一个，又能放
//   pc1_stake                引雷桩：8 米内的落雷落点改到桩上、外面的不改、不是落雷的不改；改劈的那一道到点落下（中档打击感）
//   pc1_pumice               浮石粉：先不撒、从 3 米高处落一次（对照），再撒了落一次：下落速度压在 2.5 米 / 秒附近；记落地前后生命
//   pc1_bait                 草籽饵：身边放 3 只小动物、撒饵、主角走开：它们的出生点挪到饵边上，并走到饵旁
//   pc1_repel:<candle|smoke>:<家族>  蜂蜡烛 / 驱兽烟：把这只挪进圈里，它开始背着跑（习性层的 Ward 逃跑），赶开计数 +1
//   pc1_clear                撤掉本趟全部消耗品效果（与出图同一个 Close），读回核对干净
// 写入纪律（tests/F3AutotestOrchestratorGuard.py 的 MUST_GATE）：每个动词第一句过 AutotestWriteAllowed。巢穴信物写进专用测试档的
// 百兽志存档缓存，pc1_token_spent 记回原状，P1 阶段的 ledger_restore 再按开跑前的快照整份换回（p1_ledger 排在本包之后）。
// 证明的只是「这一趟、这台机器上」的行为；夹住、落雷、烛火与烟的画面和打击感照旧人看截图。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Duckov.Utilities;
using ItemStatsSystem;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>巢穴信物用例开跑前原本有没有一枚待生效：-1 还没记，0 没有，1 有（下一趟开图后按它还原）。</summary>
        private int _bestiaryPC1TokenBefore = -1;

        /// <summary>绝缘贴真打的那一下电伤（关护甲、关难度系数、不暴击）；主角生命 40，打满不会倒。</summary>
        private const float BestiaryPC1ZapDamage = 8f;
        /// <summary>浮石粉：从多高落下（米）、对照组至少要快过多少才算「看到了自由落体」、撒了以后允许高出 2.5 多少（同帧重力先加一拍）。</summary>
        private const float BestiaryPC1DropMeters = 3f, BestiaryPC1FreeFallSeen = 4f, BestiaryPC1FallSlack = 0.6f;
        /// <summary>蜡烛 / 烟：把那只挪到离圈心多远（米），在 12 米圈里。</summary>
        private const float BestiaryPC1RepelPlace = 6f;

        private static BestiaryConsumableRuntime BestiaryPC1Runtime()
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module == null ? null : module.Consumables;
        }

        private static BestiaryRaid BestiaryPC1Raid()
        {
            return BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
        }

        /// <summary>
        /// 经官方使用入口试一件：造样品、核使用行为与读条，IsUsable 要与 expectUsable 一致；能用且 use 为真就 item.Use。
        /// 一致返回 null，否则返回原因（带上当时的判据结论）。样品用完销毁。
        /// </summary>
        private static string BestiaryPC1Use(BestiaryConsumable kind, CharacterMainControl player, bool expectUsable, bool use, List<string> notes)
        {
            int typeId = BestiaryConsumableRules.TypeIdOf(kind);
            Item item = null;
            try
            {
                if (!BossRushDynamicItemRegistry.EnsureRegistered(typeId)) return "item_not_registered:" + kind;
                item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null) return "item_instantiate_failed:" + kind;
                if (item.GetComponent<BestiaryConsumableUsage>() == null) return "item_has_no_usage_behavior:" + kind;
                bool usable = item.IsUsable(player);
                BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
                string verdict = runtime != null ? runtime.Verdict(kind, player, Time.time).ToString() : "no_runtime";
                notes.Add(kind + ".usable=" + usable + "(" + verdict + "),use_time=" + item.UseTime.ToString("F1", CultureInfo.InvariantCulture));
                if (usable != expectUsable) return (expectUsable ? "not_usable:" : "usable_but_should_not:") + kind + ":" + verdict;
                if (usable && use) item.Use(player);
                return null;
            }
            catch (Exception e)
            {
                return "use_threw:" + kind + ":" + e.GetType().Name + ":" + e.Message;
            }
            finally
            {
                if (item != null)
                {
                    try { item.DestroyTree(); }
                    catch (Exception e) { ModBehaviour.DevLog("[Validation] 百兽志消耗品用例销毁样品失败: " + e.Message); }
                }
            }
        }

        private static Vector3 BestiaryPC1Walkable(Vector3 want)
        {
            AstarPath astar = AstarPath.active;
            if (astar == null) return want;
            NNInfo near = astar.GetNearest(want, NNConstraint.Walkable);
            return near.node != null ? near.position : want;
        }

        private static float BestiaryPC1Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>
        /// 主角从 from 走开约 meters 米：8 个方向（先朝主角原来那一侧、再沿镜头左右）各试一次，落点要和 from 同一层（高差 ≤ 2 m）、
        /// 从 from 走得到、离 from 至少 0.7 × meters。草籽饵撒在主角脚下，「朝主角那一侧」没有方向，只试一个方向会落到楼上
        /// （2026-12-01 实机 cannot_step_away:landing_on_other_floor）。
        /// </summary>
        private static bool BestiaryPC1StepAway(Vector3 from, float meters, out Vector3 landed, out string why)
        {
            landed = from;
            why = "no_same_floor_point";
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { why = "no_player"; return false; }
            Vector3 first = player.transform.position - from;
            first.y = 0f;
            if (first.sqrMagnitude < 0.01f)
            {
                Camera camera = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : Camera.main;
                first = camera != null ? Vector3.ProjectOnPlane(camera.transform.right, Vector3.up) : Vector3.right;
                if (first.sqrMagnitude < 0.01f) first = Vector3.right;
            }
            first.Normalize();
            for (int k = 0; k < 8; k++)
            {
                // 0、180、90、270、45、225、135、315 度
                float yaw = (k % 2 == 0 ? 0f : 180f) + (k / 2 == 1 ? 90f : k / 2 == 2 ? 45f : k / 2 == 3 ? 135f : 0f);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * first;
                Vector3 point;
                if (!SpawnPositionHelper.TryResolveReachableFrom(from + dir * meters, from, 3f, 0f, out point)) continue;
                if (Mathf.Abs(point.y - from.y) > 2f || BestiaryPC1Flat(point, from) < meters * 0.7f) continue;
                landed = point;
                player.SetPosition(point);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                why = null;
                return true;
            }
            return false;
        }

        // ---------------- 诱饵 ----------------

        private void BestiaryPC1Lure(F3AutotestStepRecord record)
        {
            const string label = "pc1_lure";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryRaid raid = BestiaryPC1Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); return; }
            if (raid.RareFamilies < 1) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "no_rare_family_on_this_map", raid.Summary())); return; }
            bool[] rolled = raid.DevRareRolled();
            bool used = raid.LureUsed;
            int rareOut = raid.RareOut;
            var notes = new List<string> { "open_rolled=" + string.Join("", Array.ConvertAll(rolled, b => b ? "1" : "0")), "rare_out=" + rareOut, "used=" + used };
            string why = null;
            try
            {
                // 1. 本趟稀有已经出来了：用不了（不扣）。
                raid.DevRestoreLure(rolled, false, BestiaryRules.RarePerRaid);
                why = BestiaryPC1Use(BestiaryConsumable.Lure, player, false, false, notes);
                // 2. 开图时已经掷中、还没出来：照样能用（照扣）。
                if (why == null)
                {
                    bool[] all = new bool[rolled.Length];
                    for (int i = 0; i < all.Length; i++) all[i] = true;
                    raid.DevRestoreLure(all, false, 0);
                    why = BestiaryPC1Use(BestiaryConsumable.Lure, player, true, false, notes);
                }
                // 3. 都没掷中：用掉，每个稀有家族按同一个随机数改按 70% 判。
                if (why == null)
                {
                    raid.DevRestoreLure(new bool[rolled.Length], false, 0);
                    why = BestiaryPC1Use(BestiaryConsumable.Lure, player, true, true, notes);
                }
                if (why == null)
                {
                    bool[] after = raid.DevRareRolled();
                    IList<BestiaryFamily> families = raid.DevFamilies;
                    int gained = 0;
                    for (int i = 0; i < families.Count && i < after.Length && why == null; i++)
                    {
                        BestiaryFamily f = families[i];
                        bool want = f.Slot == BestiarySlot.Rare && BestiaryConsumableRules.AfterLure(false, raid.Seed, i, f.Chance);
                        if (after[i] != want) why = "lure_roll_mismatch:" + f.Id + ":got=" + after[i] + ",want=" + want;
                        if (after[i]) gained++;
                    }
                    notes.Add("lure_gained=" + gained);
                    if (why == null && !raid.LureUsed) why = "lure_not_marked_used";
                }
                // 4. 本趟已经用过一个：第二个用不了（不扣）。
                if (why == null) why = BestiaryPC1Use(BestiaryConsumable.Lure, player, false, false, notes);
            }
            finally
            {
                raid.DevRestoreLure(rolled, used, rareOut);
            }
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        // ---------------- 巢穴信物 ----------------

        private void BestiaryPC1TokenUse(F3AutotestStepRecord record)
        {
            const string label = "pc1_token_use";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiarySaveData d = BestiaryLedger.Data;
            if (player == null || d == null) { AutotestFail(record, label, player == null ? "no_player" : "ledger_not_ready", null, true); return; }
            var notes = new List<string>();
            bool before = d.LairTokenPending;
            if (_bestiaryPC1TokenBefore < 0) _bestiaryPC1TokenBefore = before ? 1 : 0;
            notes.Add("pending_before=" + before);
            // 原本就有一枚待生效：先撤掉（pc1_token_spent 记回去），好测「能用」。
            if (before) notes.Add("withdrawn=" + BestiaryLedger.SetLairTokenPending(false));
            string why = BestiaryPC1Use(BestiaryConsumable.LairToken, player, true, true, notes);
            if (why == null)
            {
                BestiarySaveData now = BestiaryLedger.Data;
                if (now == null || !now.LairTokenPending) why = "token_not_pending_after_use";
            }
            if (why == null) why = BestiaryPC1Use(BestiaryConsumable.LairToken, player, false, false, notes);
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        /// <summary>回到基地：出击用的 11 件都用不了；巢穴信物已有一枚待生效时也用不了。</summary>
        private void BestiaryPC1BaseRefuse(F3AutotestStepRecord record)
        {
            const string label = "pc1_base_refuse";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || !IsBaseScene()) { AutotestFail(record, label, player == null ? "no_player" : "not_in_base", null, true); return; }
            var notes = new List<string>();
            string why = null;
            for (int k = (int)BestiaryConsumable.SeedBait; k <= (int)BestiaryConsumable.InsulatingPatch && why == null; k++)
            {
                var kind = (BestiaryConsumable)k;
                if (kind == BestiaryConsumable.LairToken)
                {
                    BestiarySaveData d = BestiaryLedger.Data;
                    bool pending = d != null && d.LairTokenPending;
                    notes.Add("token_pending=" + pending);
                    why = BestiaryPC1Use(kind, player, !pending, false, notes);
                }
                else why = BestiaryPC1Use(kind, player, false, false, notes);
            }
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        private void BestiaryPC1TokenSpent(F3AutotestStepRecord record)
        {
            const string label = "pc1_token_spent";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryRaid raid = BestiaryPC1Raid();
            BestiarySaveData d = BestiaryLedger.Data;
            if (raid == null || d == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "ledger_not_ready", null, true); return; }
            string metrics = "pending=" + d.LairTokenPending + ",home=" + raid.Lairs.HomeCount + "/" + raid.Lairs.SiteCount + ",lairs=" + raid.Lairs.Describe()
                + ",before=" + _bestiaryPC1TokenBefore;
            if (_bestiaryPC1TokenBefore < 0) { record.Assertions.Add(AutotestAssertion(label, "SKIP", "token_use_step_did_not_run", metrics)); return; }
            string why = d.LairTokenPending ? "token_still_pending_after_raid_open"
                : raid.Lairs.SiteCount < 1 ? "no_lair_site_on_this_map"
                : raid.Lairs.HomeCount < raid.Lairs.SiteCount ? "lair_not_home_despite_token" : null;
            // 原本就有一枚待生效的记回去（不多耗玩家一枚）。
            BestiarySaveData now = BestiaryLedger.Data;
            if (_bestiaryPC1TokenBefore == 1 && now != null && !now.LairTokenPending) metrics += ",restored=" + BestiaryLedger.SetLairTokenPending(true);
            _bestiaryPC1TokenBefore = -1;
            record.Assertions.Add(AutotestBool(label, why == null, why, metrics));
        }

        // ---------------- 绝缘贴 ----------------

        private void BestiaryPC1Insulate(F3AutotestStepRecord record)
        {
            const string label = "pc1_insulate";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            Health h = player != null ? player.Health : null;
            if (h == null || runtime == null || BestiaryPC1Raid() == null)
            {
                AutotestFail(record, label, h == null ? "no_player" : runtime == null ? "bestiary_module_missing" : "bestiary_raid_not_open", null, true);
                return;
            }
            var notes = new List<string>();
            string why = null;
            bool invincible = h.Invincible;
            float hp = h.CurrentHealth;
            try
            {
                if (invincible) h.SetInvincible(false);
                h.SetHealth(h.MaxHealth);
                float f0 = h.ElementFactor(ElementTypes.electricity);
                float lost0 = BestiaryPC1Zap(player);
                h.SetHealth(h.MaxHealth);
                why = BestiaryPC1Use(BestiaryConsumable.InsulatingPatch, player, true, true, notes);
                float f1 = h.ElementFactor(ElementTypes.electricity);
                float lost1 = BestiaryPC1Zap(player);
                h.SetHealth(h.MaxHealth);
                notes.Add("factor=" + f0.ToString("F3", CultureInfo.InvariantCulture) + "->" + f1.ToString("F3", CultureInfo.InvariantCulture)
                    + ",zap_lost=" + lost0.ToString("F2", CultureInfo.InvariantCulture) + "->" + lost1.ToString("F2", CultureInfo.InvariantCulture));
                if (why == null && Mathf.Abs(f1 - 0.5f * f0) > 1e-3f) why = "electric_factor_not_halved";
                if (why == null && lost0 <= 0f) why = "zap_did_no_damage";
                if (why == null && Mathf.Abs(lost1 / lost0 - 0.5f) > 0.05f) why = "electric_damage_not_halved";
                if (why == null) why = BestiaryPC1Use(BestiaryConsumable.InsulatingPatch, player, false, false, notes);
                runtime.DevExpire(BestiaryConsumable.InsulatingPatch);
                float f2 = h.ElementFactor(ElementTypes.electricity);
                notes.Add("factor_after_expiry=" + f2.ToString("F3", CultureInfo.InvariantCulture));
                if (why == null && Mathf.Abs(f2 - f0) > 1e-3f) why = "electric_factor_not_restored_after_expiry";
            }
            catch (Exception e)
            {
                why = "insulate_threw:" + e.GetType().Name + ":" + e.Message;
            }
            finally
            {
                h.SetHealth(Mathf.Max(1f, hp));
                if (invincible) h.SetInvincible(true);
            }
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        /// <summary>以固定电伤打主角一下（关护甲、关难度系数、不暴击、不流血），返回掉了多少血。</summary>
        private static float BestiaryPC1Zap(CharacterMainControl player)
        {
            Health h = player.Health;
            float before = h.CurrentHealth;
            var damage = new DamageInfo(null);
            damage.damageValue = BestiaryPC1ZapDamage;
            damage.ignoreArmor = true;
            damage.ignoreDifficulty = true;
            damage.critRate = 0f;
            damage.bleedChance = 0f;
            damage.elementFactors.Add(new ElementFactor(ElementTypes.electricity, 1f));
            damage.toDamageReceiver = player.mainDamageReceiver;
            damage.damagePoint = player.transform.position + Vector3.up;
            h.Hurt(damage);
            return before - h.CurrentHealth;
        }

        // ---------------- 三件免疫 ----------------

        private IEnumerator BestiaryPC1Ward(F3AutotestStepRecord record, string which)
        {
            string label = "pc1_ward:" + which, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryPC1Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            BestiaryEcology eco = raid != null ? raid.Ecology : null;
            if (eco == null || player == null || runtime == null)
            {
                AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : player == null ? "no_player" : "ecology_or_runtime_missing", null, true);
                yield break;
            }
            BestiaryConsumable kind = which == "salve" ? BestiaryConsumable.TideMossSalve : which == "neutralizer" ? BestiaryConsumable.Neutralizer
                : which == "heat" ? BestiaryConsumable.HeatPatch : BestiaryConsumable.None;
            if (kind == BestiaryConsumable.None) { AutotestFail(record, label, "unknown_ward", null, true); yield break; }
            var notes = new List<string>();
            string why = null;
            Health h = player.Health;
            Duckov.Buffs.Buff cold = GameplayDataSettings.Buffs.Cold;
            List<BestiaryMember> found = BestiaryMembers("any");
            BestiaryMember by = found.Count > 0 ? found[0] : null;
            bool mudTook = false;
            float factor0 = 0f, shield0 = 0f;

            // 1. 先中招：经真实施加入口挂上。
            switch (kind)
            {
                case BestiaryConsumable.TideMossSalve:
                    if (by == null) { why = "no_member_for_latch"; break; }
                    mudTook = eco.DevWardTry(player, null, BestiaryWard.Mud, Time.time);
                    notes.Add("mud_took=" + mudTook + (mudTook ? "" : "(overweight_or_cap)"));
                    if (!eco.DevWardTry(player, by, BestiaryWard.Latch, Time.time)) why = "latch_did_not_take_before_salve";
                    break;
                case BestiaryConsumable.Neutralizer:
                    factor0 = h.ElementFactor(ElementTypes.poison);
                    if (!eco.DevWardTry(player, null, BestiaryWard.Poison, Time.time)) why = "poison_did_not_take_before_neutralizer";
                    break;
                default:
                    shield0 = player.ColdProtection;
                    if (!eco.DevWardTry(player, null, BestiaryWard.Slow, Time.time)) why = "slow_did_not_take_before_heat_patch";
                    if (cold != null) { player.AddBuff(cold, null, 0); notes.Add("cold_took=" + player.HasBuff(cold.ID)); }
                    break;
            }
            // 2. 用掉：解除。
            if (why == null) why = BestiaryPC1Use(kind, player, true, true, notes);
            if (why == null)
            {
                switch (kind)
                {
                    case BestiaryConsumable.TideMossSalve:
                        if (eco.DevWardOn(player, BestiaryWard.Mud) || eco.DevWardOn(player, BestiaryWard.Latch)) why = "mud_or_latch_not_cleared";
                        break;
                    case BestiaryConsumable.Neutralizer:
                        float f1 = h.ElementFactor(ElementTypes.poison);
                        notes.Add("poison_factor=" + factor0.ToString("F2", CultureInfo.InvariantCulture) + "->" + f1.ToString("F2", CultureInfo.InvariantCulture));
                        if (eco.DevWardOn(player, BestiaryWard.Poison)) why = "poison_not_cleared";
                        else if (Mathf.Abs(f1) > 1e-3f) why = "poison_factor_not_zero";
                        break;
                    default:
                        float s1 = player.ColdProtection;
                        notes.Add("cold_protection=" + shield0.ToString("F1", CultureInfo.InvariantCulture) + "->" + s1.ToString("F1", CultureInfo.InvariantCulture));
                        if (eco.DevWardOn(player, BestiaryWard.Slow)) why = "slow_not_cleared";
                        else if (cold != null && player.HasBuff(cold.ID)) why = "cold_buff_not_cleared";
                        else if (Mathf.Abs(s1 - shield0 - 10f) > 0.01f) why = "cold_protection_not_raised_by_10";
                        break;
                }
            }
            // 3. 生效中再施加：挂不上。
            if (why == null)
            {
                switch (kind)
                {
                    case BestiaryConsumable.TideMossSalve:
                        if (mudTook && eco.DevWardTry(player, null, BestiaryWard.Mud, Time.time)) why = "mud_took_while_immune";
                        else if (eco.DevWardTry(player, by, BestiaryWard.Latch, Time.time)) why = "latch_took_while_immune";
                        break;
                    case BestiaryConsumable.Neutralizer:
                        if (eco.DevWardTry(player, null, BestiaryWard.Poison, Time.time)) why = "bestiary_poison_took_while_immune";
                        else
                        {
                            // 官方来源（毒雾地带、别的 Mod 招式）直接挂上的毒：每秒扫掉。
                            Duckov.Buffs.Buff poison = GameplayDataSettings.Buffs.Poison;
                            if (poison != null) player.AddBuff(poison, null, 0);
                        }
                        break;
                    default:
                        if (eco.DevWardTry(player, null, BestiaryWard.Slow, Time.time)) why = "slow_took_while_immune";
                        else if (cold != null) player.AddBuff(cold, null, 0);
                        break;
                }
            }
            if (why == null && kind != BestiaryConsumable.TideMossSalve)
            {
                yield return WaitAutotestReal(1.3f);
                if (kind == BestiaryConsumable.Neutralizer)
                {
                    Duckov.Buffs.Buff poison = GameplayDataSettings.Buffs.Poison;
                    if (poison != null && player.HasBuff(poison.ID)) why = "official_poison_not_swept";
                }
                else if (cold != null && player.HasBuff(cold.ID)) why = "cold_buff_not_swept";
            }
            // 4. 生效中再用一个：用不了（不扣）。
            if (why == null) why = BestiaryPC1Use(kind, player, false, false, notes);
            // 5. 拨到点：又会中招，修饰撤干净。
            runtime.DevExpire(kind);
            if (why == null)
            {
                switch (kind)
                {
                    case BestiaryConsumable.TideMossSalve:
                        if (!eco.DevWardTry(player, by, BestiaryWard.Latch, Time.time)) why = "latch_blocked_after_expiry";
                        else if (mudTook && !eco.DevWardTry(player, null, BestiaryWard.Mud, Time.time)) why = "mud_blocked_after_expiry";
                        break;
                    case BestiaryConsumable.Neutralizer:
                        if (Mathf.Abs(h.ElementFactor(ElementTypes.poison) - factor0) > 1e-3f) why = "poison_factor_not_restored";
                        else if (!eco.DevWardTry(player, null, BestiaryWard.Poison, Time.time)) why = "poison_blocked_after_expiry";
                        break;
                    default:
                        if (Mathf.Abs(player.ColdProtection - shield0) > 0.01f) why = "cold_protection_not_restored";
                        else if (!eco.DevWardTry(player, null, BestiaryWard.Slow, Time.time)) why = "slow_blocked_after_expiry";
                        break;
                }
            }
            eco.DevWardCleanup(player);
            if (cold != null && player.HasBuff(cold.ID)) player.RemoveBuff(cold.ID, false);
            notes.Add(runtime.DevDescribe());
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        // ---------------- 道钉夹 ----------------

        private IEnumerator BestiaryPC1Trap(F3AutotestStepRecord record, string family)
        {
            string label = "pc1_trap:" + family, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            _bestiaryPC1TrapVictim = null;
            List<BestiaryMember> found = BestiaryMembers(family);
            BestiaryMember m = found.Count > 0 ? found[0] : null;
            if (player == null || runtime == null || m == null)
            {
                AutotestFail(record, label, player == null ? "no_player" : runtime == null ? "bestiary_module_missing" : "no_member_of_family", null, true);
                yield break;
            }
            Vector3 landed;
            string why;
            if (!BestiaryTeleportNear(m.Character.transform.position, 3f, out landed, out why)) { AutotestFail(record, label, why, null, true); yield break; }
            yield return WaitAutotestReal(0.3f);
            var notes = new List<string>();
            int sprung0 = runtime.TrapsSprung, feel0 = BestiaryHitFeel.FeedbackCount;
            // 放满 3 个，第 4 个用不了。
            for (int k = 0; k < BestiaryConsumableRules.TrapMax && why == null; k++) why = BestiaryPC1Use(BestiaryConsumable.SpikeTrap, player, true, true, notes);
            if (why == null) why = BestiaryPC1Use(BestiaryConsumable.SpikeTrap, player, false, false, notes);
            Vector3 trap;
            bool placed = runtime.DevTrapAt(0, out trap);
            if (why == null && !placed) why = "trap_not_placed";
            else if (why == null)
            {
                // 主角退开 2.5 米（截图看得清），再把那只挪到夹子上。
                player.SetPosition(BestiaryPC1Walkable(trap + new Vector3(2.5f, 0f, 0f)));
                m.Character.SetPosition(trap);
                float until = Time.realtimeSinceStartup + 1.5f;
                while (runtime.TrapsSprung == sprung0 && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
                notes.Add("armed=" + runtime.DevTrapsArmed + ",rooted=" + runtime.DevRooted + ",feel=" + (BestiaryHitFeel.FeedbackCount - feel0));
                if (runtime.TrapsSprung != sprung0)
                {
                    _bestiaryPC1TrapVictim = runtime.LastTrapped;
                    _bestiaryPC1TrapSprung = runtime.TrapsSprung;
                    _bestiaryPC1TrapAt = Time.time;
                }
                if (runtime.TrapsSprung == sprung0) why = "trap_not_sprung";
                else if (!ReferenceEquals(runtime.LastTrapped, m.Character)) why = "trap_caught_someone_else:" + (runtime.LastTrapped != null ? runtime.LastTrapped.name : "null");
                else if (runtime.DevRooted < 1) why = "victim_not_rooted";
                else if (runtime.DevTrapsArmed != BestiaryConsumableRules.TrapMax - 1) why = "sprung_trap_not_removed";
                else if (BestiaryHitFeel.FeedbackCount <= feel0) why = "no_hit_feel_on_spring";
            }
            notes.Add(runtime.DevDescribe());
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        /// <summary>pc1_trap 夹住的那只、夹住时的计数与游戏时间（pc1_trap_free 只看这一只的定身放没放）。</summary>
        private CharacterMainControl _bestiaryPC1TrapVictim;
        private int _bestiaryPC1TrapSprung;
        private float _bestiaryPC1TrapAt;

        /// <summary>
        /// 道钉夹放开：pc1_trap 夹住的那只定身满 3 秒到点撤掉；少了一个夹子，又能放。
        /// 三个夹子都放在主角脚下同一处，那只一放开就站在下一个夹子上、当场又被夹（生产 Steps 只跳过还被定着的，实机
        /// sprung 1→2、rooted 一直是 1）。所以不看全场定身数：这一只不再被定着，或者它又被夹了一次（新的一次夹住只会发生在放开之后），
        /// 都算放开；放开不能早于 3 秒（按游戏时间，同生产 Until）。
        /// </summary>
        private IEnumerator BestiaryPC1TrapFree(F3AutotestStepRecord record)
        {
            const string label = "pc1_trap_free";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            if (player == null || runtime == null) { AutotestFail(record, label, "no_player_or_runtime", null, true); yield break; }
            CharacterMainControl victim = _bestiaryPC1TrapVictim;
            if (victim == null) { AutotestFail(record, label, "no_trapped_victim_from_pc1_trap", runtime.DevDescribe(), true); yield break; }
            float until = Time.realtimeSinceStartup + BestiaryConsumableRules.TrapRootSeconds + 1.5f, releasedAt = -1f;
            bool recaught = false;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                recaught = runtime.TrapsSprung > _bestiaryPC1TrapSprung && ReferenceEquals(runtime.LastTrapped, victim);
                if (!runtime.DevIsRooted(victim) || recaught) { releasedAt = Time.time; break; }
                yield return null;
            }
            var notes = new List<string>();
            float held = releasedAt < 0f ? -1f : releasedAt - _bestiaryPC1TrapAt;
            notes.Add("held_s=" + held.ToString("F2", CultureInfo.InvariantCulture) + ",recaught=" + recaught);
            string why = releasedAt < 0f ? "still_rooted_after_3s"
                : held < BestiaryConsumableRules.TrapRootSeconds - 0.15f ? "released_early" : null;
            if (why == null) why = BestiaryPC1Use(BestiaryConsumable.SpikeTrap, player, true, false, notes);
            notes.Add(runtime.DevDescribe());
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        // ---------------- 引雷桩 ----------------

        private IEnumerator BestiaryPC1Stake(F3AutotestStepRecord record)
        {
            const string label = "pc1_stake";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            if (player == null || runtime == null || BestiaryPC1Raid() == null) { AutotestFail(record, label, "no_player_runtime_or_raid", null, true); yield break; }
            var notes = new List<string>();
            int landed0 = runtime.BoltsLanded, feel0 = BestiaryHitFeel.FeedbackCount;
            string why = BestiaryPC1Use(BestiaryConsumable.LightningStake, player, true, true, notes);
            BestiaryAbility bolt = BestiaryAbilityRules.Find("rod_lightning"), slam = BestiaryAbilityRules.Find("thunderslush_slam");
            if (why == null && (bolt == null || slam == null)) why = "ability_catalog_missing_rod_lightning_or_thunderslush_slam";
            if (why == null)
            {
                Vector3 stake = runtime.DevStakeAt;
                Vector3 inside = stake + new Vector3(BestiaryConsumableRules.StakeRadius - 0.5f, 0f, 0f);
                Vector3 outside = stake + new Vector3(BestiaryConsumableRules.StakeRadius + 1.5f, 0f, 0f);
                Vector3 a = BestiaryWards.BoltPoint(bolt, inside, 0.4f);
                Vector3 b = BestiaryWards.BoltPoint(bolt, outside, 0.4f);
                Vector3 c = BestiaryWards.BoltPoint(slam, inside, 0.4f);
                notes.Add("inside->" + (a - stake).magnitude.ToString("F2", CultureInfo.InvariantCulture) + ",outside_moved=" + (b - outside).magnitude.ToString("F2", CultureInfo.InvariantCulture)
                    + ",self_strike_moved=" + (c - inside).magnitude.ToString("F2", CultureInfo.InvariantCulture));
                if ((a - stake).sqrMagnitude > 1e-4f) why = "bolt_inside_8m_not_redirected";
                else if ((b - outside).sqrMagnitude > 1e-4f) why = "bolt_outside_8m_redirected";
                else if ((c - inside).sqrMagnitude > 1e-4f) why = "non_bolt_redirected";
            }
            if (why == null)
            {
                float until = Time.realtimeSinceStartup + 1.5f;
                while (runtime.BoltsLanded == landed0 && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
                notes.Add("landed=" + (runtime.BoltsLanded - landed0) + ",feel=" + (BestiaryHitFeel.FeedbackCount - feel0));
                if (runtime.BoltsLanded == landed0) why = "redirected_bolt_never_landed";
                else if (BestiaryHitFeel.FeedbackCount <= feel0) why = "no_hit_feel_on_landing";
            }
            if (why == null) why = BestiaryPC1Use(BestiaryConsumable.LightningStake, player, false, false, notes);
            notes.Add(runtime.DevDescribe());
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        // ---------------- 浮石粉 ----------------

        private IEnumerator BestiaryPC1Pumice(F3AutotestStepRecord record)
        {
            const string label = "pc1_pumice";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            if (player == null || runtime == null || BestiaryPC1Raid() == null) { AutotestFail(record, label, "no_player_runtime_or_raid", null, true); yield break; }
            Vector3 origin = player.transform.position;
            if (Physics.Raycast(origin + Vector3.up * 2.2f, Vector3.up, BestiaryPC1DropMeters, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "roof_overhead", "at=" + origin));
                yield break;
            }
            var notes = new List<string>();
            float hp0 = player.Health.CurrentHealth;
            var control = new float[2];
            yield return BestiaryPC1Drop(player, origin, control);
            int clampsBefore = runtime.DevPumiceClamps;
            string why = BestiaryPC1Use(BestiaryConsumable.PumicePowder, player, true, true, notes);
            var slowed = new float[2];
            if (why == null) yield return BestiaryPC1Drop(player, origin, slowed);
            int clamps = runtime.DevPumiceClamps - clampsBefore;
            if (why == null) why = BestiaryPC1Use(BestiaryConsumable.PumicePowder, player, false, false, notes);
            runtime.DevExpire(BestiaryConsumable.PumicePowder);
            notes.Add("fall_speed=" + control[0].ToString("F2", CultureInfo.InvariantCulture) + "->" + slowed[0].ToString("F2", CultureInfo.InvariantCulture)
                + ",air_frames=" + control[1] + "/" + slowed[1] + ",pumice_clamps=" + clamps + ",hp=" + hp0.ToString("F1", CultureInfo.InvariantCulture) + "->"
                + player.Health.CurrentHealth.ToString("F1", CultureInfo.InvariantCulture));
            if (why == null && control[0] < BestiaryPC1FreeFallSeen)
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "no_free_fall_observed", string.Join(",", notes.ToArray())));
                yield break;
            }
            if (why == null) why = BestiaryConsumableRules.DevPumiceProof(slowed[0], slowed[1], clamps, BestiaryPC1FallSlack);
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        /// <summary>从 origin 正上方 3 米落下，逐帧记最大下落速度（result[0]）与离地帧数（result[1]），落地或 3 秒为止。</summary>
        private IEnumerator BestiaryPC1Drop(CharacterMainControl player, Vector3 origin, float[] result)
        {
            Vector3 release = origin + Vector3.up * BestiaryPC1DropMeters;
            player.SetPosition(release);
            float until = Time.realtimeSinceStartup + 3f;
            bool airborne = false;
            while (Time.realtimeSinceStartup < until && !ShouldAbort())
            {
                yield return null;
                if (player == null) yield break;
                if (result.Length > 2) result[2] = Mathf.Max(result[2], release.y - player.transform.position.y);
                if (!player.IsOnGround)
                {
                    airborne = true;
                    result[1]++;
                    result[0] = Mathf.Max(result[0], -player.Velocity.y);
                }
                else if (airborne) break;
            }
            yield return WaitAutotestReal(0.3f);
        }

        // ---------------- 草籽饵 ----------------

        private IEnumerator BestiaryPC1Bait(F3AutotestStepRecord record)
        {
            const string label = "pc1_bait";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            BestiaryCritterRuntime critters = module != null ? module.Critters : null;
            if (player == null || runtime == null || critters == null || !critters.Open)
            {
                AutotestFail(record, label, player == null ? "no_player" : critters == null ? "bestiary_module_missing" : "critters_not_open", null, true);
                yield break;
            }
            var notes = new List<string>();
            critters.DevClear();
            int made = critters.DevSpawnNear(3, 9f, 14f, false, null);
            if (made == 0)
            {
                BestiarySnapToNavmesh(record);
                Vector3 home = player.transform.position;
                for (int k = 0; k < 24 && made == 0 && !ShouldAbort(); k++)
                {
                    Vector3 stand, nearby;
                    Vector3 raw = home + Quaternion.Euler(0f, (k % 8) * 45f, 0f) * Vector3.forward * (8f + 8f * (k / 8));
                    if (!SpawnPositionHelper.TryResolveReachableFrom(raw, home, 2f, 0f, out stand)
                        || !FieldAdventureSupport.TryFindGround(stand, 9f, 14f, out nearby)) continue;
                    if (!AutotestWriteAllowed(out gate)) yield break;
                    player.SetPosition(stand);
                    if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                    yield return null;
                    made = critters.DevSpawnNear(3, 9f, 14f, false, null);
                }
            }
            if (made < 1) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "no_critter_spawned", critters.DevDescribe())); yield break; }
            yield return WaitAutotestReal(0.5f);
            string why = BestiaryPC1Use(BestiaryConsumable.SeedBait, player, true, true, notes);
            Vector3 bait = runtime.DevBaitAt;
            // 主角走开 22 米（站着的受惊半径 8 米），免得把它们吓跑。
            Vector3 landed;
            string moved;
            if (why == null && !BestiaryPC1StepAway(bait, 22f, out landed, out moved)) why = "cannot_step_away:" + moved;
            int gathered = 0, near = 0;
            if (why == null)
            {
                float until = Time.realtimeSinceStartup + 25f;
                while (Time.realtimeSinceStartup < until && !ShouldAbort())
                {
                    yield return WaitAutotestReal(0.5f);
                    gathered = Math.Max(gathered, critters.DevGathered());
                    near = 0;
                    for (int i = 0; i < critters.Alive; i++)
                    {
                        string id;
                        Vector3 at;
                        bool fleeing, golden;
                        if (critters.DevRead(i, out id, out at, out fleeing, out golden) && BestiaryPC1Flat(at, bait) <= BestiaryConsumableRules.BaitSpotMax + 1.2f) near++;
                    }
                    if (near > 0) break;
                }
                notes.Add("made=" + made + ",gathered=" + gathered + ",at_bait=" + near);
                if (gathered < 1) why = "critters_not_pulled_to_bait";
                else if (near < 1) why = "critters_never_reached_bait";
            }
            if (why == null) why = BestiaryPC1Use(BestiaryConsumable.SeedBait, player, false, false, notes);
            // 截图：主角站到饵 10 米外（受惊半径外），画面里看得到饵和围着的小动物。
            if (why == null && !BestiaryPC1StepAway(bait, 10f, out landed, out moved)) notes.Add("shot_stand:" + moved);
            notes.Add(critters.DevDescribe());
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        // ---------------- 蜂蜡烛与驱兽烟 ----------------

        private IEnumerator BestiaryPC1Repel(F3AutotestStepRecord record, string which, string family)
        {
            string label = "pc1_repel:" + which + ":" + family, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryPC1Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            BestiaryEcology eco = raid != null ? raid.Ecology : null;
            List<BestiaryMember> found = BestiaryMembers(family);
            BestiaryMember m = found.Count > 0 ? found[0] : null;
            if (eco == null || player == null || runtime == null || m == null)
            {
                AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : m == null ? "no_member_of_family" : "no_player_or_runtime", null, true);
                yield break;
            }
            bool candle = which == "candle";
            BestiaryConsumable kind = candle ? BestiaryConsumable.BeeswaxCandle : BestiaryConsumable.RepellentSmoke;
            BestiaryFamily data = eco.FamilyOf(m);
            if (data == null || !(candle ? BestiaryConsumableRules.CandleRepels(data) : BestiaryConsumableRules.SmokeRepels(data)))
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "family_not_repelled_by_data_fields", "family=" + family));
                yield break;
            }
            var notes = new List<string>();
            int repels0 = eco.WardRepels;
            string why = BestiaryPC1Use(kind, player, true, true, notes);
            if (why == null)
            {
                Vector3 center = candle ? runtime.DevCandleAt : player.transform.position;
                Vector3 dir = m.Character.transform.position - center;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
                m.Character.SetPosition(BestiaryPC1Walkable(center + dir * BestiaryPC1RepelPlace));
                float d0 = BestiaryPC1Flat(m.Character.transform.position, center);
                float until = Time.realtimeSinceStartup + 4f;
                while ((m.Mode != BestiaryEcoMode.Flee || eco.WardRepels == repels0) && Time.realtimeSinceStartup < until && !ShouldAbort())
                    yield return WaitAutotestReal(0.2f);
                bool fled = m.Mode == BestiaryEcoMode.Flee && eco.WardRepels > repels0;
                yield return WaitAutotestReal(2f);
                float d1 = m != null && m.Character != null ? BestiaryPC1Flat(m.Character.transform.position, candle ? center : player.transform.position) : -1f;
                notes.Add("placed=" + d0.ToString("F1", CultureInfo.InvariantCulture) + "m,after_2s=" + d1.ToString("F1", CultureInfo.InvariantCulture)
                    + "m,repels=" + (eco.WardRepels - repels0) + ",mode=" + (m != null ? m.Mode.ToString() : "gone"));
                if (!fled) why = "member_not_repelled";
            }
            if (why == null) why = BestiaryPC1Use(kind, player, false, false, notes);
            notes.Add(runtime.DevDescribe());
            record.Assertions.Add(AutotestBool(label, why == null, why, string.Join(",", notes.ToArray())));
        }

        // ---------------- 收尾 ----------------

        /// <summary>撤掉本趟全部消耗品效果（与出图同一个 Close），读回核对：没有在生效的、夹子与定身都清零、小动物不再围饵。</summary>
        private void BestiaryPC1Clear(F3AutotestStepRecord record)
        {
            const string label = "pc1_clear";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryConsumableRuntime runtime = BestiaryPC1Runtime();
            if (runtime == null) { AutotestFail(record, label, "bestiary_module_missing", null, true); return; }
            runtime.Close();
            string why = null;
            for (int k = (int)BestiaryConsumable.SeedBait; k <= (int)BestiaryConsumable.InsulatingPatch && why == null; k++)
                if (runtime.DevActive((BestiaryConsumable)k)) why = "still_active:" + (BestiaryConsumable)k;
            if (why == null && (runtime.DevTrapsArmed != 0 || runtime.DevRooted != 0)) why = "traps_or_roots_left";
            if (why == null && module != null && module.Critters != null && module.Critters.DevGathered() != 0) why = "critters_still_gathered";
            record.Assertions.Add(AutotestBool(label, why == null, why, runtime.DevDescribe()));
        }
    }
}
#endif
