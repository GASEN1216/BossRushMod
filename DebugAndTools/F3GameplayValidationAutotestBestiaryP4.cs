#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP4.cs - 百兽志全自动验收里 P4「旗帜」的用例（Dev 构建）
// ============================================================================
// 步骤在 Assets/Data/BestiaryAutotest.json 的 p4_banner 阶段（BEST_AUTO_P4_*，清单 M_BESTIARY_41–44），排在 p1_ledger 之前：
// P1 的 ledger_restore 按开跑前的原文整份换回，本段改过的击杀数与「已发旗帜」一并撤掉。这里只放动作实现，
// 名单与分派各加一行在 F3GameplayValidationAutotestBestiary.cs（tests/BestiaryAutotestTableGuard.py 核三方一致）。
//   p4_banner_gift                     只读：89 面旗在叮当 / 羽织礼物表里的登记与纯判据一致；抽三面实例化，经 NPCGiftSystem
//                                      核喜欢的是「正向反应、好感 100」，不喜欢的不是正向反应。看完就销毁。
//   p4_banner_prime:<家族>:<对照家族>   把这个家族的合计击杀写成门槛减一、撤掉「已发」，对照家族压到门槛以下；记下背包 + 仓库 +
//                                      缓冲区里这面旗的件数（收尾按它收回）。
//   p4_banner_light:<家族>             主角亲手打倒一只到门槛，核出击内点亮。再打倒一只核仍点亮，实物与已发状态等回基地再交付。
//   assert:banner_row:<家族>           图鉴详情里「旗帜」一行的字与纯判据 ProgressText 一致（数字与「已点亮」）。
//   p4_banner_bonus:<家族>:<对照家族>   经官方 DamageReceiver.Hurt（走受击前缀）打固定伤害：主角打点亮家族 ×1.15、打对照家族 ×1；
//                                      点亮家族打主角 ×0.9、对照家族打主角 ×1；招式伤害的倍率读数同样核。
//   p4_banner_reclaim:<家族>           回基地核实物与已发状态，再按 prime 记下的件数收回本段发出的旗。
// 写入纪律：会写的 prime / light / bonus / reclaim 第一句过 AutotestWriteAllowed（tests/F3AutotestOrchestratorGuard.py 的 MUST_GATE）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;
using TMPro;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>回基地后等仓库和统计写入就绪，再由每秒检查发旗（真实秒）。</summary>
        private const float BestiaryP4IssueWaitSeconds = 10f;
        /// <summary>第二只打倒之后等多久再核「没有再发」（模块每秒一次，留两轮余量）。</summary>
        private const float BestiaryP4OnceWaitSeconds = 2.5f;
        /// <summary>加成读数用的固定伤害：主角生命 40，单次打 10，打完就回满。</summary>
        private const float BestiaryP4ProbeDamage = 10f;
        private const float BestiaryP4RatioTolerance = 0.01f;

        /// <summary>下面几个字段属于哪一轮（每轮新建 AutotestRun；不是这一轮的一律作废）。</summary>
        private AutotestRun _bestiaryP4Run;
        private string _bestiaryP4Family;
        /// <summary>prime 时这面旗在背包、仓库、缓冲区里的件数；收尾按它收回。负数表示没记到。</summary>
        private int _bestiaryP4Baseline = -1;
        /// <summary>prime 时本次运行已发出的旗数（BestiaryBanners.DevIssued）。</summary>
        private int _bestiaryP4IssuedBefore;

        private void BestiaryP4Own()
        {
            if (ReferenceEquals(_bestiaryP4Run, _autotest)) return;
            _bestiaryP4Run = _autotest;
            _bestiaryP4Family = null;
            _bestiaryP4Baseline = -1;
            _bestiaryP4IssuedBefore = 0;
        }

        /// <summary>p4_banner_gift：礼物表登记与 NPCGiftSystem 的反应、好感。只读。</summary>
        private void BestiaryP4Gift(F3AutotestStepRecord record)
        {
            const string label = "p4_banner_gift";
            INPCGiftConfig dingdang = AffinityManager.GetNPCConfig(BestiaryBannerRules.DingdangNpcId) as INPCGiftConfig;
            INPCGiftConfig yuZhi = AffinityManager.GetNPCConfig(BestiaryBannerRules.YuZhiNpcId) as INPCGiftConfig;
            if (BestiaryBannerRules.DingdangNpcId != GoblinAffinityConfig.NPC_ID || BestiaryBannerRules.YuZhiNpcId != NurseAffinityConfig.NPC_ID)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "npc_id_mismatch", null));
                return;
            }
            if (dingdang == null || yuZhi == null || !BestiaryBanners.DevGiftsRegistered)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "gifts_not_registered",
                    "dingdang=" + (dingdang != null) + ",yuzhi=" + (yuZhi != null) + ",registered=" + BestiaryBanners.DevGiftsRegistered));
                return;
            }
            var wrong = new List<string>();
            int liked = 0;
            for (int i = 0; i < BestiaryItemIds.BannerCount; i++)
            {
                int typeId = BestiaryItemIds.BannerFirst + i;
                string family = BestiaryP4FamilyOf(typeId);
                bool wantDing = BestiaryBannerRules.IsLikedBy(family, BestiaryBannerRules.DingdangNpcId);
                bool wantYu = BestiaryBannerRules.IsLikedBy(family, BestiaryBannerRules.YuZhiNpcId);
                if (!wantDing && !wantYu) wrong.Add(family + ":nobody");
                if (BestiaryP4Liked(dingdang, typeId) != wantDing) wrong.Add(family + ":dingdang");
                if (BestiaryP4Liked(yuZhi, typeId) != wantYu) wrong.Add(family + ":yuzhi");
                if (wantDing) liked++;
                if (wantYu) liked++;
            }
            var samples = new List<string>();
            foreach (string family in new[] { "gz_golden_duck", "fm_beekeeper", "all_windscar" })
            {
                string problem = BestiaryP4GiftReaction(family, samples);
                if (problem != null) wrong.Add(family + ":" + problem);
            }
            string metrics = "banners=" + BestiaryItemIds.BannerCount + ",liked_entries=" + liked + ",samples=" + string.Join("|", samples.ToArray());
            if (wrong.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "gift_table_wrong:" + string.Join(";", wrong.GetRange(0, Math.Min(6, wrong.Count)).ToArray()), metrics));
        }

        private static bool BestiaryP4Liked(INPCGiftConfig config, int typeId)
        {
            int value;
            return config.PositiveItems != null && config.PositiveItems.TryGetValue(typeId, out value) && value == BestiaryBannerRules.GiftAffinity;
        }

        private static string BestiaryP4FamilyOf(int bannerTypeId)
        {
            string key = BestiaryItemIds.Key(bannerTypeId);
            return key != null && key.StartsWith("Banner_", StringComparison.Ordinal) ? key.Substring("Banner_".Length) : null;
        }

        /// <summary>实例化一面旗，问两位 NPC 的反应与好感（喜欢的：正向、100；不喜欢的：不是正向）。看完就销毁。</summary>
        private static string BestiaryP4GiftReaction(string family, List<string> samples)
        {
            int typeId = BestiaryItemIds.Banner(family);
            Item item = null;
            try
            {
                if (typeId == 0 || !BossRushDynamicItemRegistry.EnsureRegistered(typeId)) return "not_registered";
                item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null) return "instantiate_failed";
                foreach (string npc in new[] { BestiaryBannerRules.DingdangNpcId, BestiaryBannerRules.YuZhiNpcId })
                {
                    bool want = BestiaryBannerRules.IsLikedBy(family, npc);
                    GiftReactionType reaction = NPCGiftSystem.GetGiftReactionType(npc, item);
                    int value = NPCGiftSystem.CalculateGiftValue(npc, item);
                    samples.Add(family + "@" + npc + "=" + reaction + "/" + value);
                    if (want && (reaction != GiftReactionType.Positive || value != BestiaryBannerRules.GiftAffinity)) return npc + "_not_favorite";
                    if (!want && reaction == GiftReactionType.Positive) return npc + "_should_not_like";
                }
                return null;
            }
            catch (Exception e)
            {
                return "threw:" + e.GetType().Name;
            }
            finally
            {
                if (item != null)
                {
                    try { item.DestroyTree(); }
                    catch (Exception e) { ModBehaviour.DevLog("[Validation] 旗帜礼物用例销毁样品失败: " + e.Message); }
                }
            }
        }

        /// <summary>p4_banner_prime：家族合计击杀写成门槛减一、撤「已发」，对照家族压到门槛以下；记下旗帜件数作收回基准。</summary>
        private void BestiaryP4Prime(F3AutotestStepRecord record, string familyId, string controlId)
        {
            string label = "p4_banner_prime:" + familyId, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP4Own();
            int threshold = BestiaryBanners.ThresholdOf(familyId), controlThreshold = BestiaryBanners.ThresholdOf(controlId);
            int typeId = BestiaryItemIds.Banner(familyId);
            if (threshold <= 0 || typeId == 0 || controlThreshold <= 0 || string.Equals(familyId, controlId, StringComparison.Ordinal))
            {
                AutotestFail(record, label, "family_has_no_banner", "threshold=" + threshold + ",control_threshold=" + controlThreshold, true);
                return;
            }
            string encoded = BestiaryLedger.DevEncodeCurrent();
            BestiarySaveData next = encoded == null ? null : BestiarySaveCodec.Decode(encoded);
            if (next == null || BestiaryLedger.HasWriteBarrier || BestiaryLedger.IsStoreFaulted)
            {
                AutotestFail(record, label, "ledger_not_writable", BestiaryLedger.DevDescribe(), true);
                return;
            }
            BestiaryP4Clamp(next, familyId, threshold - 1, true);
            next.BannersIssued.Remove(familyId);
            BestiaryP4Clamp(next, controlId, controlThreshold - 1, false);
            string error;
            bool written = BestiaryLedger.DevAutotestLedgerRestore(BestiarySaveCodec.Encode(next), out error);
            BestiaryBanners.DevInvalidate();
            string where;
            _bestiaryP4Family = familyId;
            _bestiaryP4Baseline = CountOwnedItems(typeId, out where);
            _bestiaryP4IssuedBefore = BestiaryBanners.DevIssued;
            BestiarySaveData now = BestiaryLedger.Data;
            bool primed = written && now != null && BestiaryLedgerRules.Kills(now, familyId) == threshold - 1 && !now.BannersIssued.Contains(familyId)
                && BestiaryLedgerRules.Kills(now, controlId) < controlThreshold;
            string metrics = "family=" + familyId + ",threshold=" + threshold + ",kills=" + BestiaryLedgerRules.Kills(now, familyId)
                + ",control=" + controlId + ":" + BestiaryLedgerRules.Kills(now, controlId) + "/" + controlThreshold
                + ",owned=" + _bestiaryP4Baseline + "(" + where + ")";
            record.Assertions.Add(AutotestBool(label, primed, !written ? "restore_failed:" + error : "prime_not_in_effect", metrics));
        }

        /// <summary>合计击杀不超过 max（岚染数跟着压，不超过合计）；exact 时直接写成 max。</summary>
        private static void BestiaryP4Clamp(BestiarySaveData d, string familyId, int max, bool exact)
        {
            int kills;
            d.Kills.TryGetValue(familyId, out kills);
            if (exact || kills > max)
            {
                kills = Math.Max(0, max);
                d.Kills[familyId] = kills;
            }
            int storm;
            if (d.StormKills.TryGetValue(familyId, out storm) && storm > kills) d.StormKills[familyId] = kills;
        }

        /// <summary>p4_banner_light：出击中打倒一只到门槛即点亮；再打倒一只仍点亮，两次都等回基地才发实物。</summary>
        private IEnumerator BestiaryP4Light(F3AutotestStepRecord record, string familyId)
        {
            string label = "p4_banner_light:" + familyId, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP4Own();
            int threshold = BestiaryBanners.ThresholdOf(familyId), typeId = BestiaryItemIds.Banner(familyId);
            if (_bestiaryP4Baseline < 0 || !string.Equals(_bestiaryP4Family, familyId, StringComparison.Ordinal))
            {
                AutotestFail(record, label, "not_primed", null, true);
                yield break;
            }
            int kills0 = BestiaryLedger.Kills(familyId);
            if (kills0 != threshold - 1 || BestiaryBanners.IsLit(familyId))
            {
                AutotestFail(record, label, "prime_not_in_effect", "kills=" + kills0 + ",lit=" + BestiaryBanners.IsLit(familyId), true);
                yield break;
            }
            CharacterMainControl player = CharacterMainControl.Main;
            List<BestiaryMember> members = BestiaryMembers(familyId);
            if (player == null || members.Count < 2)
            {
                AutotestFail(record, label, player == null ? "no_player" : "need_two_members", "candidates=" + members.Count, true);
                yield break;
            }
            yield return BestiaryFrameActor(record, members[0].Character, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            BestiaryMember second = members[1];
            if (!HurtAutotestToDeath(members[0].Character, player)) { AutotestFail(record, label, "not_killed", null, true); yield break; }
            _autotest.LastKilled++;
            yield return WaitAutotestReal(1.5f);

            string where;
            BestiarySaveData d = BestiaryLedger.Data;
            int kills1 = BestiaryLedger.Kills(familyId), owned1 = CountOwnedItems(typeId, out where), issued1 = BestiaryBanners.DevIssued;
            bool lit1 = BestiaryBanners.IsLit(familyId), marked = d != null && d.BannersIssued.Contains(familyId);
            string metrics = "kills=" + kills0 + "->" + kills1 + "/" + threshold + ",lit=" + lit1 + ",marked=" + marked + ",owned=" + _bestiaryP4Baseline + "->" + owned1
                + "(" + where + "),issued=" + _bestiaryP4IssuedBefore + "->" + issued1 + ",last=" + (BestiaryBanners.DevLastIssued ?? "none")
                + ",stored=" + BestiaryBanners.DevLastStored;
            string reason = kills1 != threshold ? "kill_not_counted" : !lit1 ? "not_lit_at_threshold"
                : marked || owned1 != _bestiaryP4Baseline || issued1 != _bestiaryP4IssuedBefore ? "banner_issued_outside_base" : null;
            record.Assertions.Add(AutotestBool(label + ":lit", reason == null, reason, metrics));

            if (second == null || !second.Alive)
            {
                List<BestiaryMember> rest = BestiaryMembers(familyId);
                second = rest.Count > 0 ? rest[0] : null;
            }
            yield return BestiaryFrameActor(record, second == null ? null : second.Character, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            if (second == null || !HurtAutotestToDeath(second.Character, player))
            {
                AutotestFail(record, label + ":once", second == null ? "no_second_member" : "not_killed", null, false);
                yield break;
            }
            _autotest.LastKilled++;
            yield return WaitAutotestReal(BestiaryP4OnceWaitSeconds);
            int kills2 = BestiaryLedger.Kills(familyId), owned2 = CountOwnedItems(typeId, out where), issued2 = BestiaryBanners.DevIssued;
            string metrics2 = "kills=" + kills1 + "->" + kills2 + ",owned=" + owned1 + "->" + owned2 + "(" + where + "),issued=" + issued1 + "->" + issued2
                + ",lit=" + BestiaryBanners.IsLit(familyId);
            string reason2 = kills2 != kills1 + 1 ? "kill_not_counted" : issued2 != issued1 || owned2 != owned1 ? "banner_issued_outside_base"
                : !BestiaryBanners.IsLit(familyId) ? "unlit_after_more_kills" : null;
            record.Assertions.Add(AutotestBool(label + ":once", reason2 == null, reason2, metrics2));
        }

        /// <summary>assert:banner_row:&lt;家族&gt;：图鉴详情「旗帜」一行与纯判据一致。只读。</summary>
        private static F3AutotestAssertion BestiaryP4AssertRow(string label, string[] args)
        {
            string familyId = Arg(args, 1);
            if (!CodexView.IsInstanceAlive) return AutotestAssertion(label, "FAIL", "codex_view_missing", null);
            Transform value = CodexView.Instance.transform.Find("CodexDetailCanvas/DetailPanel/BeastValue_Banner");
            Transform name = CodexView.Instance.transform.Find("CodexDetailCanvas/DetailPanel/BeastRow_Banner");
            TextMeshProUGUI text = value != null ? value.GetComponent<TextMeshProUGUI>() : null;
            TextMeshProUGUI caption = name != null ? name.GetComponent<TextMeshProUGUI>() : null;
            if (text == null || caption == null) return AutotestAssertion(label, "FAIL", "banner_row_missing", "family=" + familyId);
            int kills = BestiaryLedger.Kills(familyId), threshold = BestiaryBanners.ThresholdOf(familyId);
            bool zh = L10n.IsChinese;
            string expected = BestiaryBannerRules.ProgressText(kills, threshold, zh);
            bool lit = BestiaryBannerRules.IsLit(kills, threshold);
            string shown = text.text;
            string metrics = "family=" + familyId + ",shown=" + shown + ",expected=" + expected + ",caption=" + caption.text + ",lit=" + lit;
            string reason = threshold <= 0 ? "family_has_no_banner" : !string.Equals(shown, expected, StringComparison.Ordinal) ? "banner_row_differs"
                : shown.IndexOf(" / " + threshold.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal) < 0 ? "threshold_not_shown"
                : lit != (shown.IndexOf(zh ? "已点亮" : "Earned", StringComparison.Ordinal) >= 0) ? "lit_mark_wrong" : null;
            return AutotestBool(label, reason == null, reason, metrics);
        }

        /// <summary>
        /// p4_banner_bonus：经官方 DamageReceiver.Hurt（Harmony 受击前缀在这条链上）打固定伤害，比「有来源 / 无来源」两次掉血：
        /// 主角打点亮家族 ×1.15、打对照家族 ×1；点亮家族打主角 ×0.9、对照家族打主角 ×1；招式伤害倍率读数 0.9 / 1。打完都回满。
        /// </summary>
        private IEnumerator BestiaryP4Bonus(F3AutotestStepRecord record, string familyId, string controlId)
        {
            string label = "p4_banner_bonus:" + familyId, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            List<BestiaryMember> lit = BestiaryMembers(familyId), plain = BestiaryMembers(controlId);
            BestiaryMember a = lit.Count > 0 ? lit[0] : null, b = plain.Count > 0 ? plain[0] : null;
            if (player == null || a == null || b == null)
            {
                AutotestFail(record, label, player == null ? "no_player" : "no_member_of_family", "lit=" + lit.Count + ",control=" + plain.Count, true);
                yield break;
            }
            if (!BestiaryBanners.IsLit(familyId) || BestiaryBanners.IsLit(controlId))
            {
                AutotestFail(record, label, "lit_state_not_prepared", "lit=" + BestiaryBanners.IsLit(familyId) + ",control_lit=" + BestiaryBanners.IsLit(controlId), true);
                yield break;
            }
            float dealtLit = 0f, dealtPlain = 0f, takenLit = 0f, takenPlain = 0f;
            float abilityLit = BestiaryBanners.TakenScale(a.Character), abilityPlain = BestiaryBanners.TakenScale(b.Character);
            string error = null;
            try
            {
                _autotest.PlayerExposed = true;
                RestoreProtectedPlayers();
                dealtLit = BestiaryP4Ratio(a.Character, player);
                dealtPlain = BestiaryP4Ratio(b.Character, player);
                takenLit = BestiaryP4Ratio(player, a.Character);
                takenPlain = BestiaryP4Ratio(player, b.Character);
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ":" + e.Message;
            }
            finally
            {
                _autotest.PlayerExposed = false;
                BestiaryKeepPlayerAlive();
            }
            yield return WaitAutotestReal(0.3f);
            string metrics = "dealt_lit=" + BestiaryP4F(dealtLit) + ",dealt_control=" + BestiaryP4F(dealtPlain) + ",taken_lit=" + BestiaryP4F(takenLit)
                + ",taken_control=" + BestiaryP4F(takenPlain) + ",ability_lit=" + BestiaryP4F(abilityLit) + ",ability_control=" + BestiaryP4F(abilityPlain);
            if (error != null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "probe_threw:" + AutotestShort(error, 120), metrics)); yield break; }
            record.Assertions.Add(AutotestBool(label + ":dealt", BestiaryP4Near(dealtLit, BestiaryBannerRules.DamageDealtMultiplier) && BestiaryP4Near(dealtPlain, 1f),
                "dealt_ratio_wrong", metrics));
            record.Assertions.Add(AutotestBool(label + ":taken", BestiaryP4Near(takenLit, BestiaryBannerRules.DamageTakenMultiplier) && BestiaryP4Near(takenPlain, 1f),
                "taken_ratio_wrong", metrics));
            record.Assertions.Add(AutotestBool(label + ":ability", BestiaryP4Near(abilityLit, BestiaryBannerRules.DamageTakenMultiplier) && BestiaryP4Near(abilityPlain, 1f),
                "ability_ratio_wrong", metrics));
        }

        /// <summary>同一受击者：有来源一次、无来源一次，固定伤害、无视护甲与难度、不暴击；返回两次掉血之比。前后都回满。</summary>
        private static float BestiaryP4Ratio(CharacterMainControl victim, CharacterMainControl source)
        {
            Health health = victim != null ? victim.Health : null;
            DamageReceiver receiver = victim != null ? victim.mainDamageReceiver : null;
            if (health == null || receiver == null || health.IsDead) throw new InvalidOperationException("victim_unavailable");
            float withSource = BestiaryP4Lost(health, receiver, source);
            float without = BestiaryP4Lost(health, receiver, null);
            if (!(without > 0f)) throw new InvalidOperationException("no_damage_without_source");
            return withSource / without;
        }

        private static float BestiaryP4Lost(Health health, DamageReceiver receiver, CharacterMainControl source)
        {
            health.SetHealth(health.MaxHealth);
            float before = health.CurrentHealth;
            DamageInfo info = new DamageInfo(source);
            info.damageValue = BestiaryP4ProbeDamage;
            info.ignoreArmor = true;
            info.ignoreDifficulty = true;
            info.critRate = 0f;
            info.damagePoint = receiver.transform.position;
            receiver.Hurt(info);
            float lost = before - health.CurrentHealth;
            health.SetHealth(health.MaxHealth);
            return lost;
        }

        private static bool BestiaryP4Near(float value, float expected)
        {
            return Math.Abs(value - expected) <= BestiaryP4RatioTolerance;
        }

        private static string BestiaryP4F(float value)
        {
            return value.ToString("F3", CultureInfo.InvariantCulture);
        }

        /// <summary>p4_banner_reclaim：回基地核同一面旗只发一次，再按原件数收回。</summary>
        private IEnumerator BestiaryP4Reclaim(F3AutotestStepRecord record, string familyId)
        {
            string label = "p4_banner_reclaim:" + familyId, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryP4Own();
            int typeId = BestiaryItemIds.Banner(familyId);
            if (!IsBaseScene() || _bestiaryP4Baseline < 0 || !string.Equals(_bestiaryP4Family, familyId, StringComparison.Ordinal) || typeId == 0)
            {
                AutotestFail(record, label, "base_or_prime_unavailable", null, false);
                yield break;
            }
            float until = Time.realtimeSinceStartup + BestiaryP4IssueWaitSeconds;
            while (!BestiaryLedger.Data.BannersIssued.Contains(familyId) && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
            yield return WaitAutotestReal(BestiaryP4OnceWaitSeconds);
            string where;
            int now = CountOwnedItems(typeId, out where), removed = 0;
            bool issuedOnce = BestiaryLedger.Data.BannersIssued.Contains(familyId) && now == _bestiaryP4Baseline + 1
                && BestiaryBanners.DevIssued == _bestiaryP4IssuedBefore + 1 && BestiaryBanners.DevLastIssued == familyId;
            // 没到门槛就不该发旗：分清是前面 light 没把这只打倒（2026-12-01 实机 P4_LIGHT 刷不出金冠鸭，击杀停在门槛减一），还是发旗本身出错。
            int kills = BestiaryLedger.Kills(familyId), threshold = BestiaryBanners.ThresholdOf(familyId);
            string issuedWhy = kills < threshold ? "banner_threshold_not_reached" : "banner_not_delivered_exactly_once";
            record.Assertions.Add(AutotestBool(label + ":issued", issuedOnce, issuedWhy, "owned=" + now + "(" + where + "),kills=" + kills + "/" + threshold
                + ",lit=" + BestiaryBanners.IsLit(familyId) + ",issued_flag=" + BestiaryLedger.Data.BannersIssued.Contains(familyId)
                + ",issued_count=" + _bestiaryP4IssuedBefore + "->" + BestiaryBanners.DevIssued + ",last=" + BestiaryBanners.DevLastIssued));
            if (now > _bestiaryP4Baseline) removed = RemoveOwnedItems(_autotest != null ? _autotest.Snapshot : null, typeId, now - _bestiaryP4Baseline);
            string after;
            int left = CountOwnedItems(typeId, out after);
            string metrics = "baseline=" + _bestiaryP4Baseline + ",before=" + now + "(" + where + "),removed=" + removed + ",after=" + left + "(" + after + ")";
            record.Assertions.Add(AutotestBool(label, left == _bestiaryP4Baseline, left > _bestiaryP4Baseline ? "banner_not_reclaimed" : "banner_count_below_baseline", metrics));
        }
    }
}
#endif
