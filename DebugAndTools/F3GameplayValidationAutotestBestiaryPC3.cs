#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryPC3.cs - 百兽志全自动验收里 PC3「9 把群系武器的特性、18 套两件套的条件效果、武器打击感」的用例（Dev 构建）
// ============================================================================
// 步骤在 Assets/Data/BestiaryAutotest.json 的 pc3_gz 阶段（BEST_AUTO_PC3_*，清单 M_BESTIARY_09–10），排在 p1_ledger 之前；
// 动词 / 断言由 F3GameplayValidationAutotestBestiary.cs 的分派转进来（tests/BestiaryAutotestTableGuard.py 核三方一致）。
//   动词
//     pc3_give                              9 把本体武器 + 岚染电弧手枪各一件进主角背包（走共用的 GiveAutotestItems）；发之前按件记下件数
//     pc3_weapon:<群系>:<base|storm>:<家族>  从背包拿这把到手上（官方 ChangeHoldItem），断言 HeldTrait；把主角放到这个家族最近一只旁边，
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
//     pc3_reclaim                           手上与头甲没换回的兜底换回、DevForceRolls 复位，按 pc3_give 记下的件数收回多出来的
//   断言（只读）
//     pc3_clean                             没有在跑的减速 / 推动 / 标记、几率不再判中、手里不是测试武器、套装读数与身上头甲一致
// 写入纪律：五个动词第一句过 AutotestWriteAllowed（tests/F3AutotestOrchestratorGuard.py 的 MUST_GATE）。
// 只读文字报告：截图只有 BEST_AUTO_PC3_FEEL_SHOT 一张（枪口碎屑与命中粒子的画风，交 owner 看）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Duckov.Weathers;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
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

        private AutotestRun _bestiaryPC3Run;
        /// <summary>pc3_give 发之前每件的件数（背包、仓库、缓冲区合计）；pc3_reclaim 按它收回。</summary>
        private readonly Dictionary<int, int> _bestiaryPC3GiveBaseline = new Dictionary<int, int>();
        /// <summary>换手前拿着的物件（没换手时 _bestiaryPC3HoldSaved 为 false）。</summary>
        private Item _bestiaryPC3OrigHold;
        private bool _bestiaryPC3HoldSaved;
        /// <summary>套装段换下来的原头甲与插上去的测试件（插回之前不为空；pc3_reclaim 兜底插回）。</summary>
        private Item _bestiaryPC3OrigHelmet, _bestiaryPC3OrigArmor, _bestiaryPC3TestHelmet, _bestiaryPC3TestArmor;
        private bool _bestiaryPC3GearSwapped;

        private void BestiaryPC3Own()
        {
            if (ReferenceEquals(_bestiaryPC3Run, _autotest)) return;
            _bestiaryPC3Run = _autotest;
            _bestiaryPC3GiveBaseline.Clear();
            _bestiaryPC3OrigHold = null;
            _bestiaryPC3HoldSaved = false;
            _bestiaryPC3OrigHelmet = _bestiaryPC3OrigArmor = _bestiaryPC3TestHelmet = _bestiaryPC3TestArmor = null;
            _bestiaryPC3GearSwapped = false;
        }

        /// <summary>9 把本体武器 + 岚染电弧手枪（岚染那一档电只验一把：九把共用同一段代码）。</summary>
        private static int[] BestiaryPC3GiveIds()
        {
            var ids = new int[BestiaryItemIds.BiomeCount + 1];
            for (int b = 0; b < BestiaryItemIds.BiomeCount; b++) ids[b] = BestiaryItemIds.Gear(b, BestiaryItemIds.GearWeapon, false);
            ids[BestiaryItemIds.BiomeCount] = BestiaryItemIds.Gear(GearSetRegistry.StormZoneBiome, BestiaryItemIds.GearWeapon, true);
            return ids;
        }

        #region 动词（第一句过写入门）

        /// <summary>pc3_give：武器各一件进背包；发之前记下件数。</summary>
        private void BestiaryPC3Give(F3AutotestStepRecord record)
        {
            const string label = "pc3_give";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryPC3Own();
            int[] ids = BestiaryPC3GiveIds();
            var failed = new List<string>();
            foreach (int id in ids)
            {
                string reason, where;
                if (!BossRushDynamicItemRegistry.EnsureRegistered(id)) { failed.Add(id + ":not_registered"); continue; }
                if (!_bestiaryPC3GiveBaseline.ContainsKey(id)) _bestiaryPC3GiveBaseline[id] = CountOwnedItems(id, out where);
                if (!GiveAutotestItems(id, 1, out reason)) failed.Add(id + ":" + reason);
            }
            string metrics = "given=" + (ids.Length - failed.Count) + "/" + ids.Length;
            if (failed.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else AutotestFail(record, label, "give_failed:" + string.Join(";", failed.ToArray()), metrics, true);
        }

        /// <summary>pc3_weapon：拿到手上、对这个家族最近的一只打几下、按特性读回（见文件头）。</summary>
        private IEnumerator BestiaryPC3Weapon(F3AutotestStepRecord record, string prefix, string variant, string familyId)
        {
            string label = "pc3_weapon:" + prefix + ":" + variant, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryPC3Own();
            int biome = BestiaryItemIds.BiomeIndex(prefix);
            bool storm = variant == "storm";
            CharacterMainControl main = CharacterMainControl.Main;
            if (biome < 0 || main == null) { AutotestFail(record, label, biome < 0 ? "biome_unknown" : "no_player", null, true); yield break; }
            int typeId = BestiaryItemIds.Gear(biome, BestiaryItemIds.GearWeapon, storm);
            Item weapon = BestiaryPC3FindInPack(main, typeId);
            if (weapon == null) { AutotestFail(record, label, "weapon_not_in_pack:" + typeId, null, true); yield break; }
            List<BestiaryMember> found = BestiaryMembers(familyId);
            BestiaryMember target = found.Count > 0 ? found[0] : null;
            if (target == null || target.Character == null) { AutotestFail(record, label, "no_member_of_family", "family=" + familyId, true); yield break; }
            CharacterMainControl victim = target.Character;
            int trait = BestiaryItemCatalog.TraitOf(typeId);
            var notes = new List<string>();
            try
            {
                string why = BestiaryPC3Hold(main, weapon);
                if (why == null) yield return WaitAutotestReal(0.3f);
                if (why == null && BestiaryWeaponTraits.HeldTrait != trait) why = "held_trait=" + BestiaryWeaponTraits.HeldTrait;
                record.Assertions.Add(AutotestBool(label + ":held", why == null, why, "type=" + typeId + ",trait=" + BestiaryPC3TraitName(trait)));
                if (why != null) { _autotest.StepFailed = true; yield break; }

                float meters = trait == BestiaryItemCatalog.TraitPull ? BestiaryPC3PullMeters : BestiaryPC3NearMeters;
                Vector3 landed;
                if (!BestiaryTeleportNear(victim.transform.position, meters, out landed, out why)) { AutotestFail(record, label, "teleport:" + why, null, true); yield break; }
                int neighbors = 0;
                if (trait == BestiaryItemCatalog.TraitChain || trait == BestiaryItemCatalog.TraitBurst) neighbors = BestiaryPC3GatherNeighbors(main, target);
                notes.Add("neighbors=" + neighbors);
                yield return WaitAutotestReal(0.2f);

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
                        BestiaryTeleportNear(victim.transform.position, BestiaryPC3PullMeters, out landed, out why);
                        distBefore = BestiaryPC3Flat(main.transform.position, victim.transform.position);
                    }
                    if (!BestiaryPC3Hit(main, victim, typeId, false)) { AutotestFail(record, label, "hit_threw", null, true); yield break; }
                    yield return null;
                    yield return null;
                }
                yield return WaitAutotestReal(trait == BestiaryItemCatalog.TraitPull ? 0.5f : 0.15f);
                if (victim != null) distAfter = BestiaryPC3Flat(main.transform.position, victim.transform.position);
                float walkAfter = BestiaryPC3StatValue(victim, GearSetRegistry.StatWalk);
                BestiaryPC3Counters after = BestiaryPC3Counters.Read(trait);
                notes.Add("walk=" + BestiaryPC3F(walkBefore) + "->" + BestiaryPC3F(walkAfter));
                if (trait == BestiaryItemCatalog.TraitPull) notes.Add("dist=" + BestiaryPC3F(distBefore) + "->" + BestiaryPC3F(distAfter));
                record.Assertions.Add(BestiaryPC3TraitAssert(label + ":trait", trait, before, after, walkBefore, walkAfter, neighbors, notes));
                record.Assertions.Add(AutotestBool(label + ":hit_feel", after.HitFeels > before.HitFeels, "no_hit_feel",
                    "hit_feels=" + (after.HitFeels - before.HitFeels)));
                if (storm)
                    record.Assertions.Add(AutotestBool(label + ":storm_shock", after.Shocks > before.Shocks, "no_storm_shock",
                        "shocks=" + (after.Shocks - before.Shocks)));

                // 草叉：官方 Attack() 真挥一下，读挥砍的上升沿反馈（枪的开火反馈要真扣弹匣，全自动不装弹，交 pc3_feel 与人工）。
                if (biome == BestiaryItemCatalog.MeleeWeaponBiome)
                {
                    int fireBefore = BestiaryWeaponTraits.FireFeels;
                    bool swung = false;
                    try { swung = main.Attack(); }
                    catch (Exception e) { notes.Add("attack_threw:" + e.GetType().Name); }
                    yield return WaitAutotestReal(0.4f);
                    int fired = BestiaryWeaponTraits.FireFeels - fireBefore;
                    record.Assertions.Add(swung
                        ? AutotestBool(label + ":swing_feel", fired > 0, "swing_not_seen", "fire_feels=" + fired)
                        : AutotestAssertion(label + ":swing_feel", "SKIP", "attack_not_ready", null));
                }

                // 一下打倒：击杀反馈（打中后 0.6 秒内倒下算这把的击杀）。
                int killBefore = BestiaryWeaponTraits.KillFeels;
                if (victim != null && victim.Health != null && !victim.Health.IsDead) BestiaryPC3Hit(main, victim, typeId, true);
                yield return WaitAutotestReal(0.3f);
                bool dead = victim == null || victim.Health == null || victim.Health.IsDead;
                record.Assertions.Add(AutotestBool(label + ":kill_feel", dead && BestiaryWeaponTraits.KillFeels > killBefore,
                    dead ? "no_kill_feel" : "not_killed", "kill_feels=" + (BestiaryWeaponTraits.KillFeels - killBefore)));
                record.Notes.Add(label + ":" + string.Join(",", notes.ToArray()));
            }
            finally
            {
                BestiaryWeaponTraits.DevForceRolls = false;
                BestiaryPC3RestoreHold();
            }
        }

        /// <summary>pc3_set：穿上一套、读回常驻与条件效果、换回原来的头甲、断言摘干净（见文件头）。</summary>
        private IEnumerator BestiaryPC3Set(F3AutotestStepRecord record, string prefix, string variant, string familyId)
        {
            string label = "pc3_set:" + prefix + ":" + variant, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryPC3Own();
            int biome = BestiaryItemIds.BiomeIndex(prefix);
            bool storm = variant == "storm";
            CharacterMainControl main = CharacterMainControl.Main;
            if (biome < 0 || main == null || main.CharacterItem == null) { AutotestFail(record, label, biome < 0 ? "biome_unknown" : "no_player", null, true); yield break; }
            if (_bestiaryPC3GearSwapped) BestiaryPC3RestoreGear();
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
            try
            {
                Item helm = ItemAssetsCollection.InstantiateSync(helmId);
                Item armor = ItemAssetsCollection.InstantiateSync(armorId);
                _bestiaryPC3OrigHelmet = origHelm;
                _bestiaryPC3OrigArmor = origArmor;
                _bestiaryPC3TestHelmet = helm;
                _bestiaryPC3TestArmor = armor;
                _bestiaryPC3GearSwapped = true;
                if (helm == null || armor == null) { AutotestFail(record, label, "gear_instantiate_failed", null, true); yield break; }
                Item unplugged;
                if (!helmSlot.Plug(helm, out unplugged)) { AutotestFail(record, label, "helmet_slot_rejected", null, true); yield break; }
                if (!armorSlot.Plug(armor, out unplugged)) { AutotestFail(record, label, "armor_slot_rejected", null, true); yield break; }
                yield return WaitAutotestReal(BestiaryPC3SetSettle);

                string why = BestiaryPC3CheckWorn(main, set, notes);
                record.Assertions.Add(AutotestBool(label + ":worn", why == null, why, string.Join(",", notes.ToArray())));
                if (why != null) yield break;
                yield return BestiaryPC3SetCondition(record, label, main, set, familyId);
            }
            finally
            {
                BestiaryPC3RestoreGear();
            }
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
            int before = BestiaryHitFeel.FeedbackCount, played = 0;
            for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
            {
                if (only >= 0 && b != only) continue;
                for (int occasion = BestiaryHitFeel.WeaponFire; occasion <= BestiaryHitFeel.WeaponKill; occasion++)
                {
                    Vector3 dir = main.CurrentAimDirection;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 1e-4f) dir = main.transform.forward;
                    Vector3 at = main.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift + dir.normalized * (occasion == BestiaryHitFeel.WeaponFire ? 0.8f : 3f);
                    BestiaryHitFeel.PlayWeapon(b, occasion, at, dir, null, null);
                    played++;
                    yield return WaitAutotestReal(only >= 0 ? 0.1f : 0.15f);
                }
            }
            int delta = BestiaryHitFeel.FeedbackCount - before;
            record.Assertions.Add(AutotestBool(label, delta == played, "feedback_count=" + delta + "/" + played, "played=" + played));
        }

        /// <summary>pc3_reclaim：兜底换回手上与头甲、几率复位，按 pc3_give 记下的件数收回。</summary>
        private void BestiaryPC3Reclaim(F3AutotestStepRecord record)
        {
            const string label = "pc3_reclaim";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryPC3Own();
            BestiaryWeaponTraits.DevForceRolls = false;
            bool gearWasSwapped = _bestiaryPC3GearSwapped, holdWasSaved = _bestiaryPC3HoldSaved;
            BestiaryPC3RestoreHold();
            BestiaryPC3RestoreGear();
            if (_bestiaryPC3GiveBaseline.Count == 0) { AutotestFail(record, label, "not_given", null, false); return; }
            var parts = new List<string>();
            var wrong = new List<string>();
            foreach (KeyValuePair<int, int> kv in _bestiaryPC3GiveBaseline)
            {
                string where, after;
                int now = CountOwnedItems(kv.Key, out where), removed = 0;
                if (now > kv.Value) removed = RemoveOwnedItems(kv.Key, now - kv.Value);
                int leftCount = CountOwnedItems(kv.Key, out after);
                parts.Add(kv.Key + ":" + kv.Value + "->" + now + ",removed=" + removed + ",after=" + leftCount);
                if (leftCount != kv.Value) wrong.Add(kv.Key + (leftCount > kv.Value ? ":not_reclaimed" : ":below_baseline") + "(" + after + ")");
            }
            _bestiaryPC3GiveBaseline.Clear();
            string metrics = "late_hold_restore=" + holdWasSaved + ",late_gear_restore=" + gearWasSwapped + ";" + string.Join(";", parts.ToArray());
            record.Assertions.Add(AutotestBool(label, wrong.Count == 0, "reclaim_mismatch:" + string.Join(";", wrong.ToArray()), metrics));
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
                    if (_bestiaryPC3HoldSaved) problems.Add("hold_not_restored");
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
            float walkBefore, float walkAfter, int neighbors, List<string> notes)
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
                    // 只在走路速度读得到时比比例：被减速后应接近 ×(1 − 0.35)（Boss 减半；目标是普通家族怪）。
                    bool slowed = procs > 0 && (float.IsNaN(walkBefore) || float.IsNaN(walkAfter) || walkBefore <= 0f
                        || walkAfter <= walkBefore * (1f - BestiaryItemCatalog.FrostSlow) + 0.05f);
                    return AutotestBool(label, slowed, procs > 0 ? "walk_speed_not_slowed" : "frost_not_applied", metrics);
                }
                case BestiaryItemCatalog.TraitChain:
                    if (neighbors == 0) return AutotestAssertion(label, "SKIP", "no_neighbor_to_chain", metrics);
                    return AutotestBool(label, b.Chain > a.Chain && procs > 0, "not_chained", metrics + ",chain_hits=" + (b.Chain - a.Chain));
                case BestiaryItemCatalog.TraitBurst:
                    if (neighbors == 0) return AutotestBool(label, procs > 0, "burst_not_triggered", metrics + ",no_neighbor");
                    return AutotestBool(label, procs > 0 && b.Burst > a.Burst, "burst_missed_neighbors", metrics + ",burst_hits=" + (b.Burst - a.Burst));
                default:
                    // 流血（改流血几率）、点燃（挂官方点燃，这一步几率判中）、穿甲（加穿甲）：受击前缀里就地改了这一下。
                    return AutotestBool(label, procs > 0, "trait_not_applied", metrics);
            }
        }

        /// <summary>以主角为来源、带这把的 TypeID，经官方 DamageReceiver.Hurt 打一下（走受击前缀）；lethal 时一下打倒。</summary>
        private static bool BestiaryPC3Hit(CharacterMainControl main, CharacterMainControl victim, int weaponId, bool lethal)
        {
            try
            {
                DamageReceiver receiver = victim.mainDamageReceiver;
                Health health = victim.Health;
                if (receiver == null || health == null) return false;
                if (lethal) health.SetInvincible(false);
                DamageInfo info = new DamageInfo(main);
                info.damageValue = lethal ? health.MaxHealth * 20f : BestiaryPC3HitDamage;
                info.ignoreArmor = lethal;
                info.fromWeaponItemID = weaponId;
                info.damagePoint = victim.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift;
                Vector3 normal = victim.transform.position - main.transform.position;
                normal.y = 0f;
                info.damageNormal = normal.sqrMagnitude > 1e-4f ? normal.normalized : Vector3.forward;
                info.toDamageReceiver = receiver;
                receiver.Hurt(info);
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] PC3 模拟命中失败: " + e.Message);
                return false;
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
                if (other == null || other == target || other.Character == null) continue;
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
            return moved;
        }

        /// <summary>背包（含容器，最多 4 层）里找这个 TypeID 的一件。</summary>
        private static Item BestiaryPC3FindInPack(CharacterMainControl main, int typeId)
        {
            Item root = main != null ? main.CharacterItem : null;
            return root != null ? BestiaryPC3FindIn(root.Inventory, typeId, 0) : null;
        }

        private static Item BestiaryPC3FindIn(Inventory inventory, int typeId, int depth)
        {
            if (inventory == null || inventory.Content == null || depth > 4) return null;
            foreach (Item item in inventory.Content)
            {
                if (item == null) continue;
                if (item.TypeID == typeId) return item;
                Item inner = BestiaryPC3FindIn(item.Inventory, typeId, depth + 1);
                if (inner != null) return inner;
            }
            return null;
        }

        /// <summary>换到手上；第一次换手时记下原来拿着的（换回用）。返回 null 表示拿上了。</summary>
        private string BestiaryPC3Hold(CharacterMainControl main, Item item)
        {
            try
            {
                if (!_bestiaryPC3HoldSaved)
                {
                    DuckovItemAgent agent = main.CurrentHoldItemAgent;
                    _bestiaryPC3OrigHold = agent != null ? agent.Item : null;
                    _bestiaryPC3HoldSaved = true;
                }
                if (main.ChangeHoldItem(item)) return null;
                DuckovItemAgent now = main.CurrentHoldItemAgent;
                return now != null && now.Item == item ? null : "change_hold_refused";
            }
            catch (Exception e)
            {
                return "change_hold_threw:" + e.GetType().Name;
            }
        }

        private void BestiaryPC3RestoreHold()
        {
            if (!_bestiaryPC3HoldSaved) return;
            CharacterMainControl main = CharacterMainControl.Main;
            try
            {
                if (main != null)
                {
                    Item orig = _bestiaryPC3OrigHold;
                    DuckovItemAgent agent = main.CurrentHoldItemAgent;
                    Item current = agent != null ? agent.Item : null;
                    if (current != orig) main.ChangeHoldItem(orig);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] PC3 换回手上物件失败: " + e.Message);
            }
            _bestiaryPC3OrigHold = null;
            _bestiaryPC3HoldSaved = false;
        }

        private static string BestiaryPC3TraitName(int trait)
        {
            return trait >= 0 && trait < BestiaryItemCatalog.TraitIds.Length ? BestiaryItemCatalog.TraitIds[trait] : "none";
        }

        #endregion

        #region 套装：穿脱、修饰读回、条件

        /// <summary>插回原来的头甲（换下来的测试件销毁）；没换过直接返回。</summary>
        private void BestiaryPC3RestoreGear()
        {
            if (!_bestiaryPC3GearSwapped) return;
            CharacterMainControl main = CharacterMainControl.Main;
            try
            {
                if (main != null)
                {
                    BestiaryPC3PutBack(main.HelmatSlot(), _bestiaryPC3OrigHelmet, _bestiaryPC3TestHelmet);
                    BestiaryPC3PutBack(main.ArmorSlot(), _bestiaryPC3OrigArmor, _bestiaryPC3TestArmor);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] PC3 插回原头甲失败: " + e.Message);
            }
            BestiaryPC3Discard(_bestiaryPC3TestHelmet);
            BestiaryPC3Discard(_bestiaryPC3TestArmor);
            _bestiaryPC3OrigHelmet = _bestiaryPC3OrigArmor = _bestiaryPC3TestHelmet = _bestiaryPC3TestArmor = null;
            _bestiaryPC3GearSwapped = false;
        }

        private static void BestiaryPC3PutBack(Slot slot, Item orig, Item test)
        {
            if (slot == null) return;
            if (orig != null)
            {
                if (slot.Content == orig) return;
                Item unplugged;
                if (!slot.Plug(orig, out unplugged)) ModBehaviour.DevLog("[Validation] PC3 原件插不回槽位 " + slot.Key);
                return;
            }
            if (slot.Content != null && slot.Content == test) slot.Unplug();
        }

        private static void BestiaryPC3Discard(Item test)
        {
            if (test == null) return;
            try
            {
                if (test.PluggedIntoSlot == null) test.DestroyTree();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] PC3 测试件销毁失败: " + e.Message);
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
                    why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondHurtBoost, false);
                    string from;
                    if (why == null && !BestiaryPC3HurtMain(main, out from))
                    {
                        record.Assertions.Add(AutotestAssertion(cond, "SKIP", "no_attacker_nearby", null));
                        break;
                    }
                    yield return WaitAutotestReal(0.3f);
                    if (why == null) why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondHurtBoost, true);
                    yield return WaitAutotestReal(GearSetRegistry.HurtBoostSeconds + 0.3f);
                    if (why == null) why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondHurtBoost, false);
                    record.Assertions.Add(AutotestBool(cond, why == null, why, "boost=" + GearSetRegistry.HurtBoostSpeed + ",for=" + GearSetRegistry.HurtBoostSeconds + "s"));
                    break;
                }
                case GearSetRegistry.TidegateBiome:
                {
                    bool wading = GearSetRegistry.Wading(main.BodyInWater, main.HeadInWater, main.Swimming);
                    why = BestiaryPC3CheckCondition(main, GearSetRegistry.CondWade, wading);
                    record.Assertions.Add(AutotestBool(cond + ":consistent", why == null, why, "wading=" + wading));
                    if (!wading) record.Assertions.Add(AutotestAssertion(cond + ":in_water", "SKIP", "no_water_at_test_spot", "compensation=" + BestiaryPC3F(GearSetRegistry.WadeCompensation())));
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
            Item fork = BestiaryPC3FindInPack(main, forkId);
            List<BestiaryMember> found = BestiaryMembers(string.IsNullOrEmpty(familyId) ? "any" : familyId);
            BestiaryMember target = found.Count > 0 ? found[0] : null;
            if (fork == null || target == null || target.Character == null)
            {
                record.Assertions.Add(AutotestAssertion(cond, "SKIP", fork == null ? "pitchfork_not_in_pack" : "no_member_nearby", null));
                yield break;
            }
            try
            {
                string why = BestiaryPC3Hold(main, fork);
                if (why == null) yield return WaitAutotestReal(0.3f);
                if (why == null && !BestiaryGearSetEffects.KnockArmed) why = "knock_not_armed";
                int before = BestiaryGearSetEffects.Knocks;
                if (why == null && !BestiaryPC3Hit(main, target.Character, forkId, false)) why = "hit_threw";
                if (why == null) yield return WaitAutotestReal(0.3f);
                if (why == null && BestiaryGearSetEffects.Knocks <= before) why = "not_knocked";
                record.Assertions.Add(AutotestBool(cond, why == null, why, "knocks=" + (BestiaryGearSetEffects.Knocks - before) + ",meters=" + GearSetRegistry.KnockMeters));
            }
            finally
            {
                BestiaryPC3RestoreHold();
            }
        }

        /// <summary>天空岛：从 3 米落下（同 PC1 浮石粉的落法），读下落被压住的帧数与最大下落速度。</summary>
        private IEnumerator BestiaryPC3Fall(F3AutotestStepRecord record, string cond, CharacterMainControl main)
        {
            Vector3 origin = main.transform.position;
            if (Physics.Raycast(origin + Vector3.up * 2.2f, Vector3.up, BestiaryPC1DropMeters, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                record.Assertions.Add(AutotestAssertion(cond, "SKIP", "roof_overhead", null));
                yield break;
            }
            int before = BestiaryGearSetEffects.FallClamps;
            var fall = new float[2];
            yield return BestiaryPC1Drop(main, origin, fall);
            int clamps = BestiaryGearSetEffects.FallClamps - before;
            string why = clamps <= 0 ? "fall_not_clamped" : fall[0] > BestiaryConsumableRules.PumiceFallSpeed + BestiaryPC1FallSlack ? "fall_not_slowed" : null;
            record.Assertions.Add(AutotestBool(cond, why == null, why, "clamps=" + clamps + ",max_fall=" + BestiaryPC3F(fall[0]) + ",air_frames=" + fall[1]));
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
                receiver.Hurt(info);
                from = source.name;
                return true;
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
