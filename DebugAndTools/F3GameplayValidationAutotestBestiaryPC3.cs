#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryPC3.cs - 百兽志全自动验收里 PC3「9 把群系武器的特性、18 套两件套的条件效果、武器打击感」的用例（Dev 构建）
// ============================================================================
// 步骤在 Assets/Data/BestiaryAutotest.json 的 pc3_gz 阶段（BEST_AUTO_PC3_*，清单 M_BESTIARY_09–10），排在 p1_ledger 之前；
// 动词 / 断言由 F3GameplayValidationAutotestBestiary.cs 的分派转进来（tests/BestiaryAutotestTableGuard.py 核三方一致）。
//   动词
//     pc3_give                              逐件核 9 把本体武器与岚染电弧手枪经官方背包入口交付并收回。
//     pc3_weapon:<群系>:<base|storm>:<家族>  从背包借一件到手上（官方 ChangeHoldItem），断言 HeldTrait；把主角放到这个家族最近一只旁边，
//                                             以主角为来源、带这把的 TypeID 经官方 DamageReceiver.Hurt 打几下小伤害（走真受击前缀），
//                                             按特性读回：流血几率 / 钉住 / 点燃 / 穿甲 / 拉近 / 标记增伤 / 减速 / 连锁 / 溅射 / 岚染触电，
//                                             再一下打倒读击杀反馈；草叉另经官方 Attack() 真挥一次读挥砍反馈。连锁与溅射先把两只别的
//                                             家族怪挪到目标旁边。几率类（点燃、岚染触电）这一步里 DevForceRolls 判中，结束复位。
//     pc3_set:<群系>:<base|storm>[:<家族>]   实例化这一套头甲插进主角头盔 / 护甲槽（官方 Slot.Plug，走套装模块的真检测），
//                                             读回穿齐的套装、常驻属性修饰（只认 BestiaryGearSetEffects 挂的那几条）与这一套的条件效果：
//                                             零号区不奔跑、农场镇站定 2 秒、末班编组站挨打后、潮闸镇涉水、风暴区暴风天（官方 WeatherManager
//                                             临时强制暴风 I，结束换回）、仓库区近战击退（拿草叉打一下）、天空岛下落减速（从 3 米落下）；
//                                             然后插回原来的头甲、销毁测试件，断言修饰全部摘掉。换下来的原件这一步里 finally 一定插回。
//     pc3_feel[:<群系>]                      不带参数：9 把 × 开火 / 命中 / 击杀 27 次逐一经 BestiaryHitFeel.PlayWeapon 演一遍，核反馈计数；
//                                             带群系：只演这一把的三下（紧接着截图）
//     pc3_reclaim                           兜底收回本轮的确切借用品，核手上、头甲和临时设置已还原。
//   断言（只读）
//     pc3_clean                             没有在跑的减速 / 推动 / 标记、几率不再判中、手里不是测试武器、套装读数与身上头甲一致
// 写入纪律：五个动词第一句过 AutotestWriteAllowed（tests/F3AutotestOrchestratorGuard.py 的 MUST_GATE）。
// 只读文字报告：截图只有 BEST_AUTO_PC3_FEEL_SHOT 一张（枪口碎屑与命中粒子的画风，交 owner 看）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Duckov.Utilities;
using Duckov.Weathers;
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    // 正常切图与撤离都会先序列化主角树。先结束当前借用，避免写入测试件或漏写暂时卸下的原头甲。
    [HarmonyPatch(typeof(LevelManager), "SaveMainCharacter")]
    internal static class F3BestiaryLoanCharacterSavePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(LevelManager __instance)
        {
            return F3GameplayValidationRunner.RestoreBestiaryLoansBeforeCharacterSave(__instance);
        }
    }

    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>pc3_weapon 把主角放在目标多远处（米）：拉近要在 PullStopMeters 外，别的贴近一点。</summary>
        private const float BestiaryPC3NearMeters = 2.5f, BestiaryPC3PullMeters = 5f;
        /// <summary>连锁 / 溅射前把别的家族怪挪到目标身侧多远（米），落在两者的半径里。</summary>
        private const float BestiaryPC3NeighborMeters = 1.5f;
        /// <summary>模拟命中的伤害：小到打不死，大于 0 才走特性。</summary>
        private const float BestiaryPC3HitDamage = 1f;
        /// <summary>穿上 / 脱下后等套装模块挂好修饰（条件每 0.1 秒判一次）。</summary>
        private const float BestiaryPC3SetSettle = 0.4f;
        private const float BestiaryPC3Eps = 1e-3f;

        private BestiaryPackLoan _bestiaryPC3Loan;
        /// <summary>套装段换下来的原头甲与插上去的测试件（插回之前不为空；pc3_reclaim 兜底插回）。</summary>
        private Item _bestiaryPC3OrigHelmet, _bestiaryPC3OrigArmor, _bestiaryPC3TestHelmet, _bestiaryPC3TestArmor;
        private Slot _bestiaryPC3HelmetSlot, _bestiaryPC3ArmorSlot;
        private bool _bestiaryPC3GearSwapped;

        /// <summary>9 把本体武器 + 岚染电弧手枪（岚染那一档电只验一把：九把共用同一段代码）。</summary>
        private static int[] BestiaryPC3GiveIds()
        {
            var ids = new int[BestiaryItemIds.BiomeCount + 1];
            for (int b = 0; b < BestiaryItemIds.BiomeCount; b++) ids[b] = BestiaryItemIds.Gear(b, BestiaryItemIds.GearWeapon, false);
            ids[BestiaryItemIds.BiomeCount] = BestiaryItemIds.Gear(GearSetRegistry.StormZoneBiome, BestiaryItemIds.GearWeapon, true);
            return ids;
        }

        #region 动词（第一句过写入门）

        /// <summary>pc3_give：逐件验证官方入包和归还，后续每个用例只借自己要用的一件。</summary>
        private void BestiaryPC3Give(F3AutotestStepRecord record)
        {
            const string label = "pc3_give";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            int[] ids = BestiaryPC3GiveIds();
            var failed = new List<string>();
            int given = 0, extended = 0;
            CharacterMainControl main = CharacterMainControl.Main;
            foreach (int id in ids)
            {
                string reason = BestiaryPC3BorrowWeapon(main, id);
                if (reason == null)
                {
                    given++;
                    if (_bestiaryPC3Loan.Expanded) extended++;
                }
                else failed.Add(id + ":" + reason);
                string restore = BestiaryPC3ReturnWeapon();
                if (restore != null) { failed.Add(id + ":" + restore); break; }
            }
            string metrics = "given=" + given + "/" + ids.Length + ",temporary_pack_slots=" + extended;
            if (failed.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else AutotestFail(record, label, "give_failed:" + string.Join(";", failed.ToArray()), metrics, true);
        }

        /// <summary>pc3_weapon：拿到手上、对这个家族最近的一只打几下、按特性读回（见文件头）。</summary>
        private IEnumerator BestiaryPC3Weapon(F3AutotestStepRecord record, string prefix, string variant, string familyId)
        {
            string label = "pc3_weapon:" + prefix + ":" + variant, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            int biome = BestiaryItemIds.BiomeIndex(prefix);
            bool storm = variant == "storm";
            CharacterMainControl main = CharacterMainControl.Main;
            if (biome < 0 || main == null) { AutotestFail(record, label, biome < 0 ? "biome_unknown" : "no_player", null, true); yield break; }
            int typeId = BestiaryItemIds.Gear(biome, BestiaryItemIds.GearWeapon, storm);
            List<BestiaryMember> found = BestiaryMembers(familyId);
            BestiaryMember target = found.Count > 0 ? found[0] : null;
            if (target == null || target.Character == null) { AutotestFail(record, label, "no_member_of_family", "family=" + familyId, true); yield break; }
            CharacterMainControl victim = target.Character;
            int trait = BestiaryItemCatalog.TraitOf(typeId);
            var notes = new List<string>();
            try
            {
                string why = BestiaryPC3BorrowWeapon(main, typeId);
                if (why == null)
                {
                    notes.Add("temporary_pack_slot=" + _bestiaryPC3Loan.Expanded);
                    why = _bestiaryPC3Loan.Hold();
                }
                if (why == null) yield return WaitAutotestReal(0.3f);
                if (why == null && (_bestiaryPC3Loan == null || !_bestiaryPC3Loan.Held)) why = "loan_no_longer_held";
                if (why == null && BestiaryWeaponTraits.HeldTrait != trait) why = "held_trait=" + BestiaryWeaponTraits.HeldTrait;
                record.Assertions.Add(AutotestBool(label + ":held", why == null, why, "type=" + typeId + ",trait=" + BestiaryPC3TraitName(trait)));
                if (why != null) { _autotest.StepFailed = true; yield break; }

                float meters = trait == BestiaryItemCatalog.TraitPull ? BestiaryPC3PullMeters : BestiaryPC3NearMeters;
                Vector3 landed;
                if (!BestiaryTeleportNear(victim.transform.position, meters, out landed, out why)) { AutotestFail(record, label, "teleport:" + why, null, true); yield break; }
                yield return WaitAutotestReal(0.2f);
                bool needsNeighbors = trait == BestiaryItemCatalog.TraitChain || trait == BestiaryItemCatalog.TraitBurst;
                int neighbors = needsNeighbors ? BestiaryPC3GatherNeighbors(main, target) : 0;
                notes.Add("neighbors=" + neighbors);
                if (needsNeighbors && neighbors < 2) { AutotestFail(record, label, "trait_targets_missing", "neighbors=" + neighbors, true); yield break; }

                BestiaryPC3Counters before = BestiaryPC3Counters.Read(trait);
                float walkBefore = BestiaryPC3StatValue(victim, GearSetRegistry.StatWalk);
                BestiaryWeaponTraits.DevForceRolls = true;
                int hits = trait == BestiaryItemCatalog.TraitPin ? 5 : trait == BestiaryItemCatalog.TraitMark ? 2 : 1;
                float distBefore = 0f, distAfter = 0f;
                for (int n = 0; n < hits; n++)
                {
                    if (victim == null || victim.Health == null || victim.Health.IsDead) break;
                    // 拉近在打的那一刻量距离：先摆好位置再打（同一帧），下一帧 Frame 结算。
                    if (trait == BestiaryItemCatalog.TraitPull)
                    {
                        if (!BestiaryTeleportNear(victim.transform.position, BestiaryPC3PullMeters, out landed, out why))
                        {
                            AutotestFail(record, label, "pull_teleport:" + why, null, true);
                            yield break;
                        }
                        distBefore = BestiaryPC3Flat(main.transform.position, victim.transform.position);
                    }
                    string hitProblem = BestiaryPC3Hit(main, victim, typeId, false);
                    if (hitProblem != null) { AutotestFail(record, label, hitProblem, null, true); yield break; }
                    yield return null;
                    yield return null;
                }
                yield return WaitAutotestReal(trait == BestiaryItemCatalog.TraitPull ? 0.5f : 0.15f);
                if (victim != null) distAfter = BestiaryPC3Flat(main.transform.position, victim.transform.position);
                float walkAfter = BestiaryPC3StatValue(victim, GearSetRegistry.StatWalk);
                BestiaryPC3Counters after = BestiaryPC3Counters.Read(trait);
                notes.Add("walk=" + BestiaryPC3F(walkBefore) + "->" + BestiaryPC3F(walkAfter));
                if (trait == BestiaryItemCatalog.TraitPull) notes.Add("dist=" + BestiaryPC3F(distBefore) + "->" + BestiaryPC3F(distAfter));
                record.Assertions.Add(BestiaryPC3TraitAssert(label + ":trait", trait, before, after, walkBefore, walkAfter, notes));
                record.Assertions.Add(AutotestBool(label + ":hit_feel", after.HitFeels > before.HitFeels, "no_hit_feel",
                    "hit_feels=" + (after.HitFeels - before.HitFeels)));
                if (trait == BestiaryItemCatalog.TraitIgnite)
                {
                    var burn = GameplayDataSettings.Buffs.Burn;
                    bool burning = victim != null && burn != null && victim.HasBuff(burn.ID);
                    record.Assertions.Add(AutotestBool(label + ":burn", burning, "official_burn_missing", null));
                }
                if (storm)
                {
                    var electric = GameplayDataSettings.Buffs.Electric;
                    bool shocked = victim != null && electric != null && victim.HasBuff(electric.ID);
                    record.Assertions.Add(AutotestBool(label + ":storm_shock", after.Shocks > before.Shocks && shocked,
                        after.Shocks > before.Shocks ? "official_electric_missing" : "no_storm_shock", "shocks=" + (after.Shocks - before.Shocks)));
                }

                // 一下打倒：击杀反馈（打中后 0.6 秒内倒下算这把的击杀）。
                int killBefore = BestiaryWeaponTraits.KillFeels;
                string lethalProblem = BestiaryPC3Hit(main, victim, typeId, true);
                yield return WaitAutotestReal(0.3f);
                bool dead = victim == null || victim.Health == null || victim.Health.IsDead;
                record.Assertions.Add(AutotestBool(label + ":kill_feel", lethalProblem == null && dead && BestiaryWeaponTraits.KillFeels > killBefore,
                    lethalProblem ?? (dead ? "no_kill_feel" : "not_killed"), "kill_feels=" + (BestiaryWeaponTraits.KillFeels - killBefore)));

                // 草叉经官方 Attack() 验挥砍反馈，等击杀判定完成后再挥，免得这一挥抢了上面的目标。
                if (biome == BestiaryItemCatalog.MeleeWeaponBiome)
                {
                    int fireBefore = BestiaryWeaponTraits.FireFeels;
                    float deadline = Time.realtimeSinceStartup + 2f;
                    while (!ShouldAbort() && main != null && main.attackAction != null && !main.attackAction.IsReady()
                        && Time.realtimeSinceStartup < deadline) yield return null;
                    if (ShouldAbort()) yield break;
                    bool swung = false;
                    try { swung = main != null && main.Attack(); }
                    catch (Exception e) { notes.Add("attack_threw:" + e.GetType().Name); }
                    yield return WaitAutotestReal(0.4f);
                    int fired = BestiaryWeaponTraits.FireFeels - fireBefore;
                    record.Assertions.Add(AutotestBool(label + ":swing_feel", swung && fired > 0,
                        swung ? "swing_not_seen" : "attack_not_ready", "fire_feels=" + fired));
                }
                record.Notes.Add(label + ":" + string.Join(",", notes.ToArray()));
            }
            finally
            {
                BestiaryWeaponTraits.DevForceRolls = false;
                BestiaryPC3RecordWeaponReturn(record, label);
            }
        }

        /// <summary>pc3_set：穿上一套、读回常驻与条件效果、换回原来的头甲、断言摘干净（见文件头）。</summary>
        private IEnumerator BestiaryPC3Set(F3AutotestStepRecord record, string prefix, string variant, string familyId)
        {
            string label = "pc3_set:" + prefix + ":" + variant, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            int biome = BestiaryItemIds.BiomeIndex(prefix);
            bool storm = variant == "storm";
            CharacterMainControl main = CharacterMainControl.Main;
            if (biome < 0 || main == null || main.CharacterItem == null) { AutotestFail(record, label, biome < 0 ? "biome_unknown" : "no_player", null, true); yield break; }
            string restorePrevious = BestiaryPC3RestoreGear();
            if (restorePrevious != null) { AutotestFail(record, label, restorePrevious, null, true); yield break; }
            Slot helmSlot = main.HelmatSlot(), armorSlot = main.ArmorSlot();
            if (helmSlot == null || armorSlot == null) { AutotestFail(record, label, "no_gear_slots", null, true); yield break; }
            int set = biome + (storm ? BestiaryItemIds.BiomeCount : 0);
            Item origHelm = helmSlot.Content, origArmor = armorSlot.Content;
            int expectedAfter = GearSetRegistry.BestiarySetOf(origHelm != null ? origHelm.TypeID : 0, origArmor != null ? origArmor.TypeID : 0);
            var notes = new List<string>();
            int helmId = BestiaryItemIds.Gear(biome, BestiaryItemIds.GearHead, storm), armorId = BestiaryItemIds.Gear(biome, BestiaryItemIds.GearArmor, storm);
            if (!BossRushDynamicItemRegistry.EnsureRegistered(helmId) || !BossRushDynamicItemRegistry.EnsureRegistered(armorId))
            {
                AutotestFail(record, label, "gear_not_registered", "helmet=" + helmId + ",armor=" + armorId, true);
                yield break;
            }
            _bestiaryPC3HelmetSlot = helmSlot;
            _bestiaryPC3ArmorSlot = armorSlot;
            _bestiaryPC3OrigHelmet = origHelm;
            _bestiaryPC3OrigArmor = origArmor;
            _bestiaryPC3GearSwapped = true;
            bool restored = false;
            try
            {
                Item helm = _bestiaryPC3TestHelmet = ItemAssetsCollection.InstantiateSync(helmId);
                Item armor = _bestiaryPC3TestArmor = ItemAssetsCollection.InstantiateSync(armorId);
                if (helm == null || armor == null) { AutotestFail(record, label, "gear_instantiate_failed", null, true); yield break; }
                Item unplugged;
                if (!helmSlot.Plug(helm, out unplugged) || helmSlot.Content != helm) { AutotestFail(record, label, "helmet_slot_rejected", null, true); yield break; }
                if (!armorSlot.Plug(armor, out unplugged) || armorSlot.Content != armor) { AutotestFail(record, label, "armor_slot_rejected", null, true); yield break; }
                yield return WaitAutotestReal(BestiaryPC3SetSettle);

                string why = BestiaryPC3CheckWorn(main, set, notes);
                record.Assertions.Add(AutotestBool(label + ":worn", why == null, why, string.Join(",", notes.ToArray())));
                if (why != null) yield break;
                yield return BestiaryPC3SetCondition(record, label, main, set, familyId);
            }
            finally
            {
                string restore = BestiaryPC3RestoreGear();
                restored = restore == null;
                if (!restored) AutotestFail(record, label + ":restore", restore, null, true);
            }
            if (!restored) yield break;
            yield return WaitAutotestReal(BestiaryPC3SetSettle);
            string left = BestiaryPC3CheckRemoved(main, expectedAfter);
            record.Assertions.Add(AutotestBool(label + ":removed", left == null, left,
                "worn_after=" + BestiaryGearSetEffects.WornSet + ",expected=" + expectedAfter));
        }

        /// <summary>pc3_feel[:群系]：经 PlayWeapon 演开火 / 命中 / 击杀，核反馈计数（不带攻击者与受击者：不顿主角的帧）。</summary>
        private IEnumerator BestiaryPC3Feel(F3AutotestStepRecord record, string prefix)
        {
            string label = string.IsNullOrEmpty(prefix) ? "pc3_feel" : "pc3_feel:" + prefix, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl main = CharacterMainControl.Main;
            if (main == null) { AutotestFail(record, label, "no_player", null, true); yield break; }
            int only = string.IsNullOrEmpty(prefix) ? -1 : BestiaryItemIds.BiomeIndex(prefix);
            if (!string.IsNullOrEmpty(prefix) && only < 0) { AutotestFail(record, label, "biome_unknown", null, true); yield break; }
            Vector3 photoDirection = main.CurrentAimDirection, floor;
            if (record.Id == "BEST_AUTO_PC3_FEEL_SHOT" && !BestiaryTryFxStage(record, main, 3f, out photoDirection, out floor))
            { AutotestFail(record, label, "no_clear_fx_ground", prefix, true); yield break; }
            int startCount = BestiaryHitFeel.FeedbackCount, played = 0, observed = 0;
            string mismatch = null;
            for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
            {
                if (only >= 0 && b != only) continue;
                for (int occasion = BestiaryHitFeel.WeaponFire; occasion <= BestiaryHitFeel.WeaponKill; occasion++)
                {
                    Vector3 dir = record.Id == "BEST_AUTO_PC3_FEEL_SHOT" ? photoDirection : main.CurrentAimDirection;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 1e-4f) dir = main.transform.forward;
                    Vector3 at = main.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift + dir.normalized * (occasion == BestiaryHitFeel.WeaponFire ? 0.8f : 3f);
                    int before = BestiaryHitFeel.FeedbackCount;
                    BestiaryHitFeel.PlayWeapon(b, occasion, at, dir, null, null);
                    int delta = BestiaryHitFeel.FeedbackCount - before;
                    if (delta != 1 && mismatch == null)
                        mismatch = "biome=" + b + ",occasion=" + occasion + ",feedback=" + delta;
                    observed += delta;
                    played++;
                    yield return WaitAutotestReal(only >= 0 ? 0.1f : 0.15f);
                }
            }
            // 两次演出之间会让出游戏帧，场内角色也可能触发同一全局反馈计数。
            int between = BestiaryHitFeel.FeedbackCount - startCount - observed;
            int expected = (only >= 0 ? 1 : BestiaryItemIds.BiomeCount) * (BestiaryHitFeel.WeaponKill - BestiaryHitFeel.WeaponFire + 1);
            record.Assertions.Add(AutotestBool(label, mismatch == null && played == expected, mismatch ?? "played=" + played + "/" + expected,
                "played=" + played + ",feedback=" + observed + ",between_actions=" + between));
        }

        /// <summary>pc3_reclaim：兜底换回手上与头甲、几率复位，核本段借用品均已归还。</summary>
        private void BestiaryPC3Reclaim(F3AutotestStepRecord record)
        {
            const string label = "pc3_reclaim";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryWeaponTraits.DevForceRolls = false;
            bool gearWasSwapped = _bestiaryPC3GearSwapped, weaponWasLoaned = _bestiaryPC3Loan != null;
            string problem = BestiaryPC3ReturnWeapon();
            string gearProblem = BestiaryPC3RestoreGear();
            if (problem == null) problem = gearProblem;
            string metrics = "late_weapon_return=" + weaponWasLoaned + ",late_gear_restore=" + gearWasSwapped;
            record.Assertions.Add(AutotestBool(label, problem == null, problem, metrics));
        }

        #endregion

        #region 断言（只读）

        private F3AutotestAssertion EvaluateBestiaryPC3Assert(string label, string[] args)
        {
            switch (Arg(args, 0))
            {
                case "pc3_clean":
                {
                    CharacterMainControl main = CharacterMainControl.Main;
                    var problems = new List<string>();
                    if (BestiaryWeaponTraits.DevForceRolls) problems.Add("force_rolls_left_on");
                    if (BestiaryWeaponTraits.ActiveSlows != 0) problems.Add("slows=" + BestiaryWeaponTraits.ActiveSlows);
                    if (BestiaryWeaponTraits.ActiveShoves != 0) problems.Add("shoves=" + BestiaryWeaponTraits.ActiveShoves);
                    if (BestiaryWeaponTraits.ActiveMarks != 0) problems.Add("marks=" + BestiaryWeaponTraits.ActiveMarks);
                    if (_bestiaryPC3Loan != null) problems.Add("weapon_not_returned");
                    if (_bestiaryPC3GearSwapped) problems.Add("gear_not_restored");
                    int heldId = 0, helmId = 0, armorId = 0;
                    if (main != null)
                    {
                        DuckovItemAgent agent = main.CurrentHoldItemAgent;
                        heldId = agent != null && agent.Item != null ? agent.Item.TypeID : 0;
                        Item helm = main.GetHelmatItem(), armor = main.GetArmorItem();
                        helmId = helm != null ? helm.TypeID : 0;
                        armorId = armor != null ? armor.TypeID : 0;
                    }
                    if (BestiaryWeaponTraits.HeldTrait != BestiaryItemCatalog.TraitOf(heldId)) problems.Add("held_trait=" + BestiaryWeaponTraits.HeldTrait);
                    int worn = GearSetRegistry.BestiarySetOf(helmId, armorId);
                    if (BestiaryGearSetEffects.WornSet != worn) problems.Add("worn_set=" + BestiaryGearSetEffects.WornSet + "/" + worn);
                    if (worn < 0 && BestiaryGearSetEffects.WornConditions != 0) problems.Add("conditions=" + BestiaryGearSetEffects.WornConditions);
                    string metrics = "held=" + heldId + ",worn=" + worn + ",pins=" + BestiaryWeaponTraits.Pins + ",shocks=" + BestiaryWeaponTraits.StormShocks
                        + ",knocks=" + BestiaryGearSetEffects.Knocks + ",fall_clamps=" + BestiaryGearSetEffects.FallClamps;
                    return AutotestBool(label, problems.Count == 0, "pc3_not_clean:" + string.Join(";", problems.ToArray()), metrics);
                }
                default:
                    return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
            }
        }

        #endregion

        #region 武器：命中、读数、判定

        /// <summary>一次读数快照（差值判定）。</summary>
        private struct BestiaryPC3Counters
        {
            internal int Procs, Pins, Shocks, Chain, Burst, Marked, Pulls, HitFeels;

            internal static BestiaryPC3Counters Read(int trait)
            {
                return new BestiaryPC3Counters
                {
                    Procs = trait >= 0 && trait < BestiaryWeaponTraits.TraitProcs.Length ? BestiaryWeaponTraits.TraitProcs[trait] : 0,
                    Pins = BestiaryWeaponTraits.Pins, Shocks = BestiaryWeaponTraits.StormShocks, Chain = BestiaryWeaponTraits.ChainHits,
                    Burst = BestiaryWeaponTraits.BurstHits, Marked = BestiaryWeaponTraits.MarkedHits, Pulls = BestiaryWeaponTraits.Pulls,
                    HitFeels = BestiaryWeaponTraits.HitFeels,
                };
            }
        }

        private static F3AutotestAssertion BestiaryPC3TraitAssert(string label, int trait, BestiaryPC3Counters a, BestiaryPC3Counters b,
            float walkBefore, float walkAfter, List<string> notes)
        {
            int procs = b.Procs - a.Procs;
            notes.Add("procs=" + procs);
            string metrics = string.Join(",", notes.ToArray());
            switch (trait)
            {
                case BestiaryItemCatalog.TraitPin:
                    return AutotestBool(label, b.Pins > a.Pins && procs >= 5, b.Pins > a.Pins ? "pin_stacks_missing" : "not_pinned", metrics + ",pins=" + (b.Pins - a.Pins));
                case BestiaryItemCatalog.TraitPull:
                    return AutotestBool(label, b.Pulls > a.Pulls, "not_pulled", metrics + ",pulls=" + (b.Pulls - a.Pulls));
                case BestiaryItemCatalog.TraitMark:
                    return AutotestBool(label, b.Marked > a.Marked, "mark_bonus_not_applied", metrics + ",marked_hits=" + (b.Marked - a.Marked));
                case BestiaryItemCatalog.TraitFrost:
                {
                    // 普通家族怪的走路速度应接近 ×(1 − 0.35)。
                    bool slowed = procs > 0 && walkBefore > 0f
                        && Math.Abs(walkAfter - walkBefore * (1f - BestiaryItemCatalog.FrostSlow)) <= 0.05f;
                    return AutotestBool(label, slowed, procs > 0 ? "walk_speed_not_slowed" : "frost_not_applied", metrics);
                }
                case BestiaryItemCatalog.TraitChain:
                    return AutotestBool(label, b.Chain > a.Chain && procs > 0, "not_chained", metrics + ",chain_hits=" + (b.Chain - a.Chain));
                case BestiaryItemCatalog.TraitBurst:
                    return AutotestBool(label, procs > 0 && b.Burst > a.Burst, "burst_missed_neighbors", metrics + ",burst_hits=" + (b.Burst - a.Burst));
                default:
                    // 流血（改流血几率）、点燃（挂官方点燃，这一步几率判中）、穿甲（加穿甲）：受击前缀里就地改了这一下。
                    return AutotestBool(label, procs > 0, "trait_not_applied", metrics);
            }
        }

        /// <summary>以主角为来源、带这把的 TypeID，经官方 DamageReceiver.Hurt 打一下（走受击前缀）；lethal 时一下打倒。</summary>
        private string BestiaryPC3Hit(CharacterMainControl main, CharacterMainControl victim, int weaponId, bool lethal)
        {
            try
            {
                string gate;
                if (!AutotestWriteAllowed(out gate)) return gate;
                if (main == null || victim == null) return "hit_actor_missing";
                if (_bestiaryPC3Loan == null || !_bestiaryPC3Loan.Held) return "loan_no_longer_held";
                DamageReceiver receiver = victim.mainDamageReceiver;
                Health health = victim.Health;
                if (receiver == null || health == null) return "target_receiver_or_health_missing";
                if (health.IsDead) return "target_already_dead";
                if (lethal) health.SetInvincible(false);
                DamageInfo info = new DamageInfo(main);
                info.damageValue = lethal ? health.MaxHealth * 20f : BestiaryPC3HitDamage;
                info.damageType = lethal ? DamageTypes.realDamage : DamageTypes.normal;
                info.fromWeaponItemID = weaponId;
                info.damagePoint = victim.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift;
                Vector3 normal = victim.transform.position - main.transform.position;
                normal.y = 0f;
                info.damageNormal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.forward;
                info.toDamageReceiver = receiver;
                receiver.Hurt(info);
                return null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] PC3 模拟命中失败: " + e.Message);
                return "hit_threw:" + e.GetType().Name;
            }
        }

        /// <summary>连锁 / 溅射：把最多两只别的家族怪挪到目标身侧（溅射半径 2.5 米、连锁 5 米都够得着）。返回挪了几只。</summary>
        private static int BestiaryPC3GatherNeighbors(CharacterMainControl main, BestiaryMember target)
        {
            Vector3 at = target.Character.transform.position;
            Vector3 toward = at - main.transform.position;
            toward.y = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.forward);
            int moved = 0;
            foreach (BestiaryMember other in BestiaryMembers("any"))
            {
                if (moved >= 2) break;
                if (other == null || other == target || other.Character == null || other.Character.Health == null
                    || other.Character.Health.IsDead || !Team.IsEnemy(main.Team, other.Character.Team)) continue;
                try
                {
                    other.Character.SetPosition(at + side * (moved == 0 ? BestiaryPC3NeighborMeters : -BestiaryPC3NeighborMeters));
                    moved++;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[Validation] PC3 挪邻居失败: " + e.Message);
                }
            }
            if (moved > 0) Physics.SyncTransforms();
            return moved;
        }

        private string BestiaryPC3BorrowWeapon(CharacterMainControl main, int typeId)
        {
            if (_bestiaryPC3Loan != null) return "previous_weapon_loan_active";
            Inventory pack = main != null && main.CharacterItem != null ? main.CharacterItem.Inventory : null;
            if (pack == null) return "player_pack_missing";
            try
            {
                if (!BossRushDynamicItemRegistry.EnsureRegistered(typeId)) return "weapon_not_registered";
                Item item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null) return "weapon_instantiate_failed";
                _bestiaryPC3Loan = new BestiaryPackLoan(main, pack, item);
                return _bestiaryPC3Loan.Deliver(typeId);
            }
            catch (Exception e)
            {
                return "weapon_delivery_threw:" + e.GetType().Name;
            }
        }

        private string BestiaryPC3ReturnWeapon()
        {
            if (_bestiaryPC3Loan == null) return null;
            string problem = _bestiaryPC3Loan.Return();
            if (problem == null) _bestiaryPC3Loan = null;
            return problem;
        }

        private void BestiaryPC3RecordWeaponReturn(F3AutotestStepRecord record, string label)
        {
            string problem = BestiaryPC3ReturnWeapon();
            if (problem != null) AutotestFail(record, label + ":return", problem, null, true);
        }

        private bool RestoreBestiaryTestLoans(CharacterMainControl player = null)
        {
            bool restored = true;
            if (_bestiaryP3Loan != null && (player == null || _bestiaryP3Loan.BelongsTo(player)))
                restored &= RecordBestiaryLoanRestore(BestiaryP3ReturnLoan(), "p3_item_restore=true");
            if (_bestiaryP5HelmetSlot != null && (player == null || _bestiaryP5HelmetSlot.Master == player.CharacterItem))
                restored &= RecordBestiaryLoanRestore(BestiaryP5RestoreHelmet(), "p5_helmet_restore=true");
            if (_bestiaryPC3Loan != null && (player == null || _bestiaryPC3Loan.BelongsTo(player)))
                restored &= RecordBestiaryLoanRestore(BestiaryPC3ReturnWeapon(), "pc3_weapon_restore=true");
            if (_bestiaryPC3GearSwapped && (player == null || _bestiaryPC3HelmetSlot.Master == player.CharacterItem))
                restored &= RecordBestiaryLoanRestore(BestiaryPC3RestoreGear(), "pc3_gear_restore=true");
            return restored;
        }

        private bool RecordBestiaryLoanRestore(string problem, string metrics)
        {
            if (problem != null) Record("SUITE_EXECUTION", "FAIL", 0L, metrics, problem);
            return problem == null;
        }

        internal static bool RestoreBestiaryLoansBeforeCharacterSave(LevelManager level)
        {
            F3GameplayValidationRunner runner = _instance;
            if (runner == null || level == null) return true;
            CharacterMainControl player = level.MainCharacter;
            return player == null || player.CharacterItem == null || runner.RestoreBestiaryTestLoans(player);
        }

        /// <summary>只追踪本次实例与它的原持有者。满包时借一个格子，归还后恢复原容量。</summary>
        private sealed class BestiaryPackLoan
        {
            private readonly CharacterMainControl _player;
            private readonly Inventory _pack;
            private Item _loan;
            private Item _originalHold;
            private bool _changedHold;
            private Stat _capacityStat;
            private Modifier _capacityBonus;
            private int _originalLastIndex;

            internal BestiaryPackLoan(CharacterMainControl player, Inventory pack, Item item)
            {
                _player = player;
                _pack = pack;
                _loan = item;
            }

            internal bool Expanded { get { return _capacityBonus != null; } }
            internal bool Held { get { return _loan != null && CurrentHold() == _loan && _loan.InInventory == _pack; } }
            internal bool BelongsTo(CharacterMainControl player) { return player == _player; }

            internal string Deliver(int typeId, bool allowStackable = false)
            {
                string gate;
                if (!AutotestWriteAllowed(out gate)) return gate;
                if (_loan.TypeID != typeId || (!allowStackable && _loan.Stackable)) return "invalid_loan_instance";
                int empty = _pack.GetFirstEmptyPosition();
                if (empty < 0 || empty >= _pack.Capacity)
                {
                    _originalLastIndex = _pack.GetLastItemPosition();
                    _capacityStat = _player.CharacterItem.GetStat("InventoryCapacity");
                    if (_capacityStat == null) return "inventory_capacity_stat_missing";
                    int needed = (empty >= 0 ? empty : _pack.Content.Count) + 1;
                    // LateUpdate 会按角色属性校正实际格数。最后叠加的临时修饰只属于本次借用。
                    if (Mathf.RoundToInt(_capacityStat.Value) < needed)
                    {
                        _capacityBonus = new Modifier(ModifierType.Add, needed - _capacityStat.Value, true, int.MaxValue, this);
                        _capacityStat.AddModifier(_capacityBonus);
                    }
                    _pack.SetCapacity(Mathf.RoundToInt(_capacityStat.Value));
                }
                if (!ItemUtilities.SendToPlayerCharacterInventory(_loan, true) || _loan.InInventory != _pack)
                    return Expanded ? "expanded_player_pack_rejected" : "player_pack_rejected";
                return _loan.GetCharacterItem() == _player.CharacterItem ? null : "weapon_owner_mismatch";
            }

            private Item CurrentHold()
            {
                DuckovItemAgent agent = _player.CurrentHoldItemAgent;
                return agent != null ? agent.Item : null;
            }

            internal string Hold()
            {
                if (_loan == null || _player == null || _loan.GetCharacterItem() != _player.CharacterItem) return "weapon_owner_mismatch";
                try
                {
                    _originalHold = CurrentHold();
                    _changedHold = true;
                    if (!_player.ChangeHoldItem(_loan)) return "change_hold_refused";
                    return CurrentHold() == _loan ? null : "held_weapon_agent_missing";
                }
                catch (Exception e)
                {
                    return "change_hold_threw:" + e.GetType().Name;
                }
            }

            internal string Return()
            {
                string holdProblem = null;
                try
                {
                    if (_changedHold && _player != null)
                    {
                        Item held = CurrentHold();
                        if (held != _originalHold && (held == _loan || held == null))
                        {
                            // 中止时可能正在挥砍，角色入口会锁背包。官方持有器仍能撤下这个用例的武器。
                            if (!_player.ChangeHoldItem(_originalHold) && _player.agentHolder != null)
                                _player.agentHolder.ChangeHoldItem(_originalHold);
                            if (CurrentHold() != _originalHold) holdProblem = "original_hold_not_restored";
                        }
                    }
                }
                catch (Exception e)
                {
                    holdProblem = "original_hold_restore_threw:" + e.GetType().Name;
                }
                _changedHold = holdProblem != null;
                try
                {
                    if (_loan != null)
                    {
                        _loan.Detach();
                        if (_loan.ParentObject != null) return "loan_still_attached";
                        _loan.DestroyTree();
                        _loan = null;
                    }
                    if (Expanded)
                    {
                        int restored = Mathf.RoundToInt(_capacityStat.Value - _capacityBonus.Value);
                        if (_pack != null && !FitPackToRestoredCapacity(restored))
                            return "temporary_pack_slot_occupied";
                        _capacityStat.RemoveModifier(_capacityBonus);
                        _capacityBonus = null;
                        if (_pack != null) _pack.SetCapacity(Mathf.RoundToInt(_capacityStat.Value));
                    }
                    return holdProblem;
                }
                catch (Exception e)
                {
                    return "weapon_return_threw:" + e.GetType().Name;
                }
            }

            private bool FitPackToRestoredCapacity(int capacity)
            {
                int keepThrough = Math.Max(capacity - 1, _originalLastIndex);
                int last = _pack.GetLastItemPosition();
                if (last <= keepThrough) return true;
                List<Item> content = _pack.Content;
                int spaces = 0;
                for (int i = 0; i < capacity; i++)
                    if (content[i] == null) spaces++;
                for (int i = keepThrough + 1; i <= last; i++)
                    if (content[i] != null && --spaces < 0) return false;

                // 官方按 Content 的索引保存物品，容量变化后重建格子。同一背包内移位保留物品归属与手持代理。
                int next = 0;
                for (int i = keepThrough + 1; i <= last; i++)
                {
                    if (content[i] == null) continue;
                    while (content[next] != null) next++;
                    content[next++] = content[i];
                    content[i] = null;
                }
                int end = _pack.GetLastItemPosition() + 1;
                content.RemoveRange(end, content.Count - end);
                return true;
            }
        }

        private static string BestiaryPC3TraitName(int trait)
        {
            return trait >= 0 && trait < BestiaryItemCatalog.TraitIds.Length ? BestiaryItemCatalog.TraitIds[trait] : "none";
        }

        #endregion

        #region 套装：穿脱、修饰读回、条件

        /// <summary>插回原来的头甲（换下来的测试件销毁）；没换过直接返回。</summary>
        private string BestiaryPC3RestoreGear()
        {
            if (!_bestiaryPC3GearSwapped) return null;
            string helm = BestiaryPC3PutBack(_bestiaryPC3HelmetSlot, _bestiaryPC3OrigHelmet, _bestiaryPC3TestHelmet);
            string armor = BestiaryPC3PutBack(_bestiaryPC3ArmorSlot, _bestiaryPC3OrigArmor, _bestiaryPC3TestArmor);
            if (helm == null) _bestiaryPC3TestHelmet = null;
            if (armor == null) _bestiaryPC3TestArmor = null;
            if (helm != null || armor != null) return "gear_restore_failed:helmet=" + helm + ",armor=" + armor;
            _bestiaryPC3OrigHelmet = _bestiaryPC3OrigArmor = _bestiaryPC3TestHelmet = _bestiaryPC3TestArmor = null;
            _bestiaryPC3HelmetSlot = _bestiaryPC3ArmorSlot = null;
            _bestiaryPC3GearSwapped = false;
            return null;
        }

        private static string BestiaryPC3PutBack(Slot slot, Item orig, Item test)
        {
            try
            {
                if (slot == null) return "slot_missing";
                Item current = slot.Content;
                if (current != orig && current != null && current != test) return "slot_occupied_by_other_item";
                if (current != orig && orig != null)
                {
                    Item unplugged;
                    if (!slot.Plug(orig, out unplugged) || slot.Content != orig) return "original_slot_rejected";
                }
                if (test == null) return null;
                test.Detach();
                if (test.ParentObject != null) return "gear_loan_still_attached";
                test.DestroyTree();
                return slot.Content == orig ? null : "original_gear_not_restored";
            }
            catch (Exception e)
            {
                return "gear_restore_threw:" + e.GetType().Name;
            }
        }

        /// <summary>套装模块（BestiaryGearSetEffects）挂在主角某条属性上、某种类型的修饰之和；count = -1 表示没有这条属性。</summary>
        private static float BestiaryPC3SetMods(CharacterMainControl main, string key, ModifierType type, out int count)
        {
            count = -1;
            Item item = main != null ? main.CharacterItem : null;
            Stat stat = item != null ? item.GetStat(key) : null;
            if (stat == null || stat.Modifiers == null) return 0f;
            count = 0;
            float sum = 0f;
            foreach (Modifier m in stat.Modifiers)
            {
                if (m == null || !(m.Source is BestiaryGearSetEffects) || m.Type != type) continue;
                sum += m.Value;
                count++;
            }
            return sum;
        }

        private static int BestiaryPC3SetModCount(CharacterMainControl main, string key)
        {
            int a, p, x;
            BestiaryPC3SetMods(main, key, ModifierType.Add, out a);
            BestiaryPC3SetMods(main, key, ModifierType.PercentageAdd, out p);
            BestiaryPC3SetMods(main, key, ModifierType.PercentageMultiply, out x);
            return Math.Max(0, a) + Math.Max(0, p) + Math.Max(0, x);
        }

        /// <summary>穿齐后：套装下标、常驻修饰条数，以及每条属性上的加值 / 百分比之和都和注册表一致。</summary>
        private static string BestiaryPC3CheckWorn(CharacterMainControl main, int set, List<string> notes)
        {
            if (BestiaryGearSetEffects.WornSet != set) return "worn_set=" + BestiaryGearSetEffects.WornSet + "/" + set;
            int biome = GearSetRegistry.SetBiome(set);
            bool storm = set >= BestiaryItemIds.BiomeCount;
            var keys = new List<string>();
            int rows = 0;
            for (int i = 0; i < GearSetRegistry.SetStatBiome.Length; i++)
            {
                if (GearSetRegistry.SetStatBiome[i] != biome) continue;
                rows++;
                if (!keys.Contains(GearSetRegistry.SetStatKey[i])) keys.Add(GearSetRegistry.SetStatKey[i]);
            }
            if (storm)
            {
                rows++;
                if (!keys.Contains(GearSetRegistry.StormSetStatKey)) keys.Add(GearSetRegistry.StormSetStatKey);
            }
            notes.Add("stats=" + BestiaryGearSetEffects.WornStats + "/" + rows);
            if (BestiaryGearSetEffects.WornStats != rows) return "set_stats=" + BestiaryGearSetEffects.WornStats + "/" + rows;
            foreach (string key in keys)
            {
                float wantAdd = 0f, wantPct = 0f;
                for (int i = 0; i < GearSetRegistry.SetStatBiome.Length; i++)
                {
                    if (GearSetRegistry.SetStatBiome[i] != biome || GearSetRegistry.SetStatKey[i] != key) continue;
                    if (GearSetRegistry.SetStatPercent[i]) wantPct += GearSetRegistry.SetStatValue[i];
                    else wantAdd += GearSetRegistry.SetStatValue[i];
                }
                if (storm && key == GearSetRegistry.StormSetStatKey) wantAdd += GearSetRegistry.StormSetStatValue;
                int nAdd, nPct;
                float add = BestiaryPC3SetMods(main, key, ModifierType.Add, out nAdd);
                float pct = BestiaryPC3SetMods(main, key, ModifierType.PercentageAdd, out nPct);
                notes.Add(key + "=" + BestiaryPC3F(add) + "/" + BestiaryPC3F(pct) + "%");
                if (nAdd < 0) return "stat_missing:" + key;
                if (Math.Abs(add - wantAdd) > BestiaryPC3Eps || Math.Abs(pct - wantPct) > BestiaryPC3Eps)
                    return "set_modifier:" + key + "=" + BestiaryPC3F(add) + "/" + BestiaryPC3F(pct) + ",want=" + BestiaryPC3F(wantAdd) + "/" + BestiaryPC3F(wantPct);
            }
            return null;
        }

        /// <summary>换回之后：套装读数与身上头甲一致；原来不成套时，套装模块的修饰（常驻与条件）一条都不剩。</summary>
        private static string BestiaryPC3CheckRemoved(CharacterMainControl main, int expectedAfter)
        {
            if (main == null) return "no_player";
            if (BestiaryGearSetEffects.WornSet != expectedAfter) return "worn_set=" + BestiaryGearSetEffects.WornSet + "/" + expectedAfter;
            if (expectedAfter >= 0) return null;
            if (BestiaryGearSetEffects.WornStats != 0 || BestiaryGearSetEffects.WornConditions != 0)
                return "readouts_left:stats=" + BestiaryGearSetEffects.WornStats + ",conditions=" + BestiaryGearSetEffects.WornConditions;
            var keys = new List<string>(GearSetRegistry.SetStatKey);
            keys.Add(GearSetRegistry.StormSetStatKey);
            keys.Add(GearSetRegistry.StatVisible);
            keys.Add(GearSetRegistry.StatWalk);
            keys.Add(GearSetRegistry.StatRun);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var left = new List<string>();
            foreach (string key in keys)
            {
                if (!seen.Add(key)) continue;
                int n = BestiaryPC3SetModCount(main, key);
                if (n > 0) left.Add(key + "x" + n);
            }
            return left.Count == 0 ? null : "modifiers_left:" + string.Join(",", left.ToArray());
        }

        /// <summary>条件位开着时修饰和注册表一致（PercentageMultiply），关着时一条都没有。</summary>
        private static string BestiaryPC3CheckCondition(CharacterMainControl main, int cond, bool wantOn)
        {
            bool on = (BestiaryGearSetEffects.WornConditions & cond) != 0;
            if (on != wantOn) return "condition_" + cond + (wantOn ? "_off" : "_on");
            string a, b;
            float value;
            GearSetRegistry.ConditionStats(cond, out a, out b, out value);
            foreach (string key in new[] { a, b })
            {
                if (string.IsNullOrEmpty(key)) continue;
                int n;
                float sum = BestiaryPC3SetMods(main, key, ModifierType.PercentageMultiply, out n);
                if (n < 0) return "stat_missing:" + key;
                float want = wantOn ? value : 0f;
                if (Math.Abs(sum - want) > BestiaryPC3Eps) return "condition_modifier:" + key + "=" + BestiaryPC3F(sum) + ",want=" + BestiaryPC3F(want);
            }
            return null;
        }

        /// <summary>每一套自己的那条条件效果（常驻的已在 :worn 里核）。</summary>
        private IEnumerator BestiaryPC3SetCondition(F3AutotestStepRecord record, string label, CharacterMainControl main, int set, string familyId)
        {
            string cond = label + ":condition", why;
            switch (GearSetRegistry.SetBiome(set))
            {
                case GearSetRegistry.GroundZeroBiome:
                {
                    // 站着不动不奔跑：「蹲」（官方没有）按不奔跑算，被发现的距离 ×0.75。
                    bool running = main.movementControl != null && main.movementControl.Running;
                    why = running ? null : BestiaryPC3CheckCondition(main, GearSetRegistry.CondSneak, true);
                    record.Assertions.Add(running ? AutotestAssertion(cond, "SKIP", "player_running", null)
                        : AutotestBool(cond, why == null, why, "visible_mul=" + GearSetRegistry.SneakVisible));
                    break;
                }
                case GearSetRegistry.FarmBiome:
                {
                    why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondStill, false);
                    yield return WaitAutotestReal(GearSetRegistry.StillSeconds + 0.4f);
                    if (why == null) why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondStill, true);
                    record.Assertions.Add(AutotestBool(cond, why == null, why, "still_after=" + GearSetRegistry.StillSeconds + "s"));
                    break;
                }
                case GearSetRegistry.LastShiftBiome:
                {
                    Health health = main.Health;
                    if (health == null) { AutotestFail(record, cond, "no_health", null, true); yield break; }
                    bool invincible = health.Invincible;
                    string from = null;
                    try
                    {
                        // 两个观察窗里隔离杂兵的重复受击，否则会合法地刷新这 2.5 秒。仅指定的一击开放受伤。
                        health.SetInvincible(true);
                        float deadline = Time.realtimeSinceStartup + 8f;
                        while (BestiaryPC3CheckCondition(main, GearSetRegistry.CondHurtBoost, false) != null
                            && !ShouldAbort() && Time.realtimeSinceStartup < deadline) yield return null;
                        why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondHurtBoost, false);
                        string gate;
                        if (ShouldAbort() || !AutotestWriteAllowed(out gate)) yield break;
                        if (why == null)
                        {
                            health.SetInvincible(false);
                            bool hit = BestiaryPC3HurtMain(main, out from);
                            health.SetInvincible(true);
                            if (!hit) why = "controlled_hit_did_not_reduce_health";
                        }
                        yield return WaitAutotestReal(0.3f);
                        if (why == null) why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondHurtBoost, true);
                        float expires = Time.time + GearSetRegistry.HurtBoostSeconds + GearSetRegistry.ConditionPollSeconds;
                        deadline = Time.realtimeSinceStartup + 10f;
                        while (!ShouldAbort() && Time.time < expires && Time.realtimeSinceStartup < deadline) yield return null;
                        if (why == null) why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondHurtBoost, false);
                    }
                    finally { if (health != null) health.SetInvincible(invincible); }
                    record.Assertions.Add(AutotestBool(cond, why == null, why, "attacker=" + from + ",for=" + GearSetRegistry.HurtBoostSeconds + "s"));
                    break;
                }
                case GearSetRegistry.TidegateBiome:
                {
                    yield return BestiaryPC3Wade(record, cond, main);
                    break;
                }
                case GearSetRegistry.StormZoneBiome:
                    yield return BestiaryPC3StormWeather(record, cond, main);
                    break;
                case GearSetRegistry.WarehouseBiome:
                    yield return BestiaryPC3Knock(record, cond, main, familyId);
                    break;
                case GearSetRegistry.SkyBiome:
                    yield return BestiaryPC3Fall(record, cond, main);
                    break;
                default:
                    // J-Lab、37 号：只有常驻属性，已在 :worn 里核。
                    break;
            }
        }

        private IEnumerator BestiaryPC3Wade(F3AutotestStepRecord record, string label, CharacterMainControl main)
        {
            var session = TidegateSessionOrNull();
            var water = session == null ? null : session.DevWater;
            if (water == null) { AutotestFail(record, label, "tidegate_water_missing", null, true); yield break; }
            Vector3 origin = main.transform.position;
            int previous = water.DevSwimOverride, mask = LayerMask.GetMask("Water");
            float head = main.characterModel != null && main.characterModel.FaceMaskSocket != null
                ? main.characterModel.FaceMaskSocket.position.y - origin.y : 1f;
            bool initiallyWading = GearSetRegistry.Wading(main.BodyInWater, main.HeadInWater, main.Swimming);
            string initial = BestiaryPC3CheckCondition(main, GearSetRegistry.CondWade, initiallyWading);
            record.Assertions.Add(AutotestBool(label + ":baseline", initial == null, initial, "wading=" + initiallyWading));
            int tried = 0;
            try
            {
                // 复用潮闸镇演练的负重条件；水面、官方涉水标志和实际套装修饰均由生产逻辑计算。
                water.DevSwimOverride = 2;
                for (int ring = 1; ring <= 20 && !ShouldAbort(); ring++)
                {
                    string gate;
                    if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
                    for (int n = 0; n < 32; n++)
                    {
                        Vector3 raw = origin + Quaternion.AngleAxis(n * 11.25f + ring * 3f, Vector3.up) * Vector3.forward * (ring * 4f);
                        RaycastHit floor;
                        if (!Physics.Raycast(raw + Vector3.up * 16f, Vector3.down, out floor, 48f,
                            Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)
                            || floor.normal.y < 0.7f || !Physics.CheckSphere(floor.point + Vector3.up * 0.35f, 0.2f, mask, QueryTriggerInteraction.Collide)
                            || Physics.CheckSphere(floor.point + Vector3.up * head, 0.2f, mask, QueryTriggerInteraction.Collide)) continue;
                        if (!AutotestWriteAllowed(out gate) || ShouldAbort()) yield break;
                        main.SetPosition(floor.point + Vector3.up * 0.05f);
                        if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                        tried++;
                        yield return WaitAutotestReal(0.8f);
                        if (main != null && GearSetRegistry.Wading(main.BodyInWater, main.HeadInWater, main.Swimming))
                        {
                            string why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondWade, true);
                            record.Assertions.Add(AutotestBool(label + ":in_water", why == null, why, "ground=" + floor.point + ",tried=" + tried));
                            yield break;
                        }
                        if (tried >= 10) break;
                    }
                    if (tried >= 10) break;
                    yield return null;
                }
                if (!ShouldAbort()) AutotestFail(record, label, "no_verified_wading_spot", "tried=" + tried, false);
            }
            finally
            {
                water.DevSwimOverride = previous;
                if (main != null && ReferenceEquals(session, TidegateSessionOrNull()) && main == CharacterMainControl.Main)
                {
                    main.SetPosition(origin);
                    if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                }
            }
        }

        /// <summary>风暴区：官方 WeatherManager 临时强制暴风 I（不进存档，只存种子），读加速，换回原来的强制设定再读一次。</summary>
        private IEnumerator BestiaryPC3StormWeather(F3AutotestStepRecord record, string cond, CharacterMainControl main)
        {
            WeatherManager weather = WeatherManager.Instance;
            LevelManager level = LevelManager.Instance;
            if (weather == null || level == null || level.IsBaseLevel)
            {
                record.Assertions.Add(AutotestAssertion(cond, "SKIP", "no_weather_manager_or_in_base", null));
                yield break;
            }
            bool prevForce = weather.ForceWeather;
            Weather prevValue = weather.ForceWeatherValue;
            string why = null;
            try
            {
                WeatherManager.SetForceWeather(true, Weather.Stormy_I);
                yield return WaitAutotestReal(0.5f);
                why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondStormWeather, true);
            }
            finally
            {
                WeatherManager.SetForceWeather(prevForce, prevValue);
            }
            yield return WaitAutotestReal(0.5f);
            TimeOfDayController time = TimeOfDayController.Instance;
            bool natural = time != null && GearSetRegistry.StormWeather((int)time.CurrentWeather, level.IsBaseLevel);
            if (why == null) why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondStormWeather, natural);
            record.Assertions.Add(AutotestBool(cond, why == null, why, "forced=Stormy_I,restored_force=" + prevForce + ",natural_storm=" + natural));
        }

        /// <summary>仓库区：拿草叉（近战）以主角为来源打最近一只家族怪一下，读击退次数。</summary>
        private IEnumerator BestiaryPC3Knock(F3AutotestStepRecord record, string cond, CharacterMainControl main, string familyId)
        {
            int forkId = BestiaryItemIds.Gear(BestiaryItemCatalog.MeleeWeaponBiome, BestiaryItemIds.GearWeapon, false);
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, cond, gate, null, true); yield break; }
            List<BestiaryMember> found = BestiaryMembers(string.IsNullOrEmpty(familyId) ? "any" : familyId);
            BestiaryMember target = found.Count > 0 ? found[0] : null;
            if (target == null || target.Character == null)
            {
                AutotestFail(record, cond, "no_member_nearby", "family=" + familyId, true);
                yield break;
            }
            try
            {
                string why = BestiaryPC3BorrowWeapon(main, forkId);
                if (why == null) why = _bestiaryPC3Loan.Hold();
                if (why == null) yield return WaitAutotestReal(0.3f);
                if (why == null && !BestiaryGearSetEffects.KnockArmed) why = "knock_not_armed";
                int before = BestiaryGearSetEffects.Knocks;
                if (why == null) why = BestiaryPC3Hit(main, target.Character, forkId, false);
                if (why == null) yield return WaitAutotestReal(0.3f);
                if (why == null && BestiaryGearSetEffects.Knocks <= before) why = "not_knocked";
                record.Assertions.Add(AutotestBool(cond, why == null, why, "knocks=" + (BestiaryGearSetEffects.Knocks - before) + ",meters=" + GearSetRegistry.KnockMeters));
            }
            finally
            {
                BestiaryPC3RecordWeaponReturn(record, cond);
            }
        }

        /// <summary>天空岛：从 3 米落下（同 PC1 浮石粉的落法），读下落被压住的帧数与最大下落速度。</summary>
        private IEnumerator BestiaryPC3Fall(F3AutotestStepRecord record, string cond, CharacterMainControl main)
        {
            Vector3 origin = main.transform.position;
            int before = BestiaryGearSetEffects.FallClamps;
            var fall = new float[3];
            bool found = false;
            var layers = Duckov.Utilities.GameplayDataSettings.Layers;
            int solid = layers.wallLayerMask | layers.groundLayerMask | layers.halfObsticleLayer;
            for (int i = 0; i <= 8 && !ShouldAbort(); i++)
            {
                Vector3 raw = i == 0 ? origin : origin + Quaternion.Euler(0f, (i - 1) * 45f, 0f) * Vector3.forward * 5f;
                Vector3 ground;
                if (!SpawnPositionHelper.TryResolveReachableFrom(raw, origin, 2f, 0f, out ground)
                    || Physics.CheckCapsule(ground + Vector3.up * 0.55f, ground + Vector3.up * (BestiaryPC1DropMeters + 1.6f),
                        0.35f, solid, QueryTriggerInteraction.Ignore)) continue;
                string gate;
                if (!AutotestWriteAllowed(out gate) || main != CharacterMainControl.Main) yield break;
                found = true;
                main.SetPosition(ground);
                float settle = Time.realtimeSinceStartup + 2f;
                do { yield return null; } while (!ShouldAbort() && !main.IsOnGround && Time.realtimeSinceStartup < settle);
                if (ShouldAbort()) yield break;
                if (!main.IsOnGround) continue;
                fall = new float[3];
                before = BestiaryGearSetEffects.FallClamps;
                yield return BestiaryPC1Drop(main, ground, fall);
                // 真的走过一段垂直位移才算一次落体；发生了自由落体但没有限速必须保留失败。
                if (fall[2] >= 0.5f) break;
            }
            if (ShouldAbort()) yield break;
            if (!found || fall[2] < 0.5f)
            { AutotestFail(record, cond, found ? "no_downward_displacement" : "no_open_drop_column", "drop_m=" + fall[2], true); yield break; }
            int clamps = BestiaryGearSetEffects.FallClamps - before;
            string why = clamps <= 0 ? "fall_not_clamped" : fall[0] > BestiaryConsumableRules.PumiceFallSpeed + BestiaryPC1FallSlack ? "fall_not_slowed" : null;
            record.Assertions.Add(AutotestBool(cond, why == null, why, "clamps=" + clamps + ",max_fall=" + BestiaryPC3F(fall[0]) + ",air_frames=" + fall[1] + ",drop_m=" + BestiaryPC3F(fall[2])));
        }

        /// <summary>末班编组站：以最近一只家族怪（没有就随便一个别的角色）为来源，经主角的 DamageReceiver.Hurt 打 1 点（走受击前缀）。</summary>
        private static bool BestiaryPC3HurtMain(CharacterMainControl main, out string from)
        {
            from = null;
            try
            {
                CharacterMainControl source = null;
                List<BestiaryMember> members = BestiaryMembers("any");
                if (members.Count > 0) source = members[0].Character;
                if (source == null)
                {
                    foreach (CharacterMainControl c in UnityEngine.Object.FindObjectsOfType<CharacterMainControl>())
                    {
                        if (c == null || c == main || c.Health == null || c.Health.IsDead) continue;
                        source = c;
                        break;
                    }
                }
                DamageReceiver receiver = main.mainDamageReceiver;
                if (source == null || receiver == null) return false;
                DamageInfo info = new DamageInfo(source);
                info.damageValue = 1f;
                info.damagePoint = main.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift;
                info.damageNormal = Vector3.forward;
                info.toDamageReceiver = receiver;
                float before = main.Health.CurrentHealth;
                if (before <= 1f) return false;
                receiver.Hurt(info);
                from = source.name;
                return main.Health.CurrentHealth < before;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] PC3 主角挨打失败: " + e.Message);
                return false;
            }
        }

        #endregion

        private static float BestiaryPC3StatValue(CharacterMainControl c, string key)
        {
            try
            {
                Item item = c != null ? c.CharacterItem : null;
                Stat stat = item != null ? item.GetStat(key) : null;
                return stat != null ? stat.Value : float.NaN;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] PC3 读属性失败 " + key + ": " + e.Message);
                return float.NaN;
            }
        }

        private static float BestiaryPC3Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static string BestiaryPC3F(float v)
        {
            return v.ToString("F2", CultureInfo.InvariantCulture);
        }
    }
}
#endif
