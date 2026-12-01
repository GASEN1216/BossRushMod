#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP3.cs - 百兽志全自动验收的物品段（P3：材料、消耗品、装备、蓝图、旗帜、小动物物品）
// ============================================================================
// 步骤在 Assets/Data/BestiaryAutotest.json 的 p3_items 阶段（BEST_AUTO_P3_*，清单 M_BESTIARY_31–36）；这里只放动作实现，
// 名单与分派各加一行在 F3GameplayValidationAutotestBestiary.cs（tests/BestiaryAutotestTableGuard.py 核三方一致）。
//   p3_items[:names]  每类抽一件：注册得上、实例化出来号对、名字键对、当前语言的名字和说明与目录一致（不是原始键、不带星号）、
//                     品质与价值照名册、挂 Special；只读（实例化看完就销毁，不进背包）。
//   p3_give           每类一件进主角背包（走共用的 GiveAutotestItems，过写入门）；发之前按件记下背包、仓库、缓冲区里的件数。
//   p3_reclaim        按 p3_give 记下的件数收回多出来的（先缓冲区、再背包、再仓库），断言每件回到基准。
//                     共用收尾 ReclaimAutotestItems 只管天空岛物品，百兽志物品要本段自己收。
//   p3_drop:<家族>    打倒最近的一只这个家族的怪（以主角为伤害来源走官方 Health.Hurt），等一秒半，
//                     收集倒下处 8 米内新出现的百兽志物品，按 BestiaryDropRules.CheckObserved 核种类与件数在名册范围里。
//   p3_recipes        注册表 102 条、祝融第一条；存档事实已绑（P1）时核每条百兽志配方按「要不要模型」进了官方配方表，没绑记 SKIP。
//   p3_gear_models    bestiary_gear 里 27 件本体装备的模型都载入了，54 件（含岚染版）的 prefab 都绑上了它（没有就硬失败，不拿官方模型顶替）。
// 写入纪律：会写的 p3_give、p3_reclaim、p3_drop 第一句过 AutotestWriteAllowed（tests/F3AutotestOrchestratorGuard.py 的 MUST_GATE）。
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
        /// <summary>p3_give 属于哪一轮（每轮新建 AutotestRun；不是这一轮的基准一律作废）。</summary>
        private AutotestRun _bestiaryP3Run;
        /// <summary>p3_give 发之前每件的件数（背包、仓库、缓冲区合计）；p3_reclaim 按它收回。</summary>
        private readonly Dictionary<int, int> _bestiaryP3GiveBaseline = new Dictionary<int, int>();

        private void BestiaryP3Own()
        {
            if (ReferenceEquals(_bestiaryP3Run, _autotest)) return;
            _bestiaryP3Run = _autotest;
            _bestiaryP3GiveBaseline.Clear();
        }

        /// <summary>p3_drop 收集掉落的半径（米）：官方 Item.Drop 带随机抛掷，落点离倒下处几米。</summary>
        private const float BestiaryP3DropRadius = 8f;
        /// <summary>p3_drop 打倒后等多久再收集（秒，真实时间）。</summary>
        private const float BestiaryP3DropSettleSeconds = 1.5f;

        /// <summary>每类抽一件（材料四种、岚染材料、岚晶、群系消耗品、跨群系消耗品、头甲武器与近战、岚染版、两种蓝图、旗帜、小动物四件）。</summary>
        private static int[] BestiaryP3SampleIds()
        {
            return new[]
            {
                BestiaryItemIds.Material(0, BestiaryItemIds.MaterialCommon), BestiaryItemIds.Material(0, BestiaryItemIds.MaterialSeasonal),
                BestiaryItemIds.Material(0, BestiaryItemIds.MaterialRare), BestiaryItemIds.Material(0, BestiaryItemIds.MaterialLairCore),
                BestiaryItemIds.StormMaterial(0), BestiaryItemIds.StormCrystal,
                BestiaryItemIds.SeedBait, BestiaryItemIds.Lure, BestiaryItemIds.InsulatingPatch,
                BestiaryItemIds.Gear(0, BestiaryItemIds.GearHead, false), BestiaryItemIds.Gear(0, BestiaryItemIds.GearArmor, false),
                BestiaryItemIds.Gear(0, BestiaryItemIds.GearWeapon, false), BestiaryItemIds.Gear(BestiaryItemCatalog.MeleeWeaponBiome, BestiaryItemIds.GearWeapon, false),
                BestiaryItemIds.Gear(0, BestiaryItemIds.GearHead, true), BestiaryItemIds.Gear(7, BestiaryItemIds.GearWeapon, true),
                BestiaryItemIds.Blueprint(0, false), BestiaryItemIds.Blueprint(0, true),
                BestiaryItemIds.BannerFirst,
                BestiaryItemIds.RawMeat, BestiaryItemIds.RoastedMeat, BestiaryItemIds.GoldenFluff, BestiaryItemIds.CrowncapWorm,
            };
        }

        /// <summary>每类各一件发进背包（材料、岚晶、消耗品、头、武器、蓝图、旗帜、生肉）。</summary>
        private static readonly int[] BestiaryP3GiveIds =
        {
            BestiaryItemIds.Material(0, BestiaryItemIds.MaterialCommon), BestiaryItemIds.StormCrystal, BestiaryItemIds.SeedBait,
            BestiaryItemIds.Gear(0, BestiaryItemIds.GearHead, false), BestiaryItemIds.Gear(0, BestiaryItemIds.GearWeapon, false),
            BestiaryItemIds.Blueprint(0, false), BestiaryItemIds.BannerFirst, BestiaryItemIds.RawMeat,
        };

        /// <summary>p3_items：注册、实例化、名字与说明、品质、价值、Special 标签。只读。</summary>
        private void BestiaryP3Items(F3AutotestStepRecord record, string mode)
        {
            string label = string.IsNullOrEmpty(mode) ? "p3_items" : "p3_items:" + mode;
            bool chinese = L10n.IsChinese;
            int field = chinese ? 0 : 1;
            var problems = new List<string>();
            int checkedCount = 0;
            foreach (int id in BestiaryP3SampleIds())
            {
                string problem = BestiaryP3CheckItem(id, field, mode == "names");
                checkedCount++;
                if (problem != null) problems.Add(id + ":" + problem);
            }
            string metrics = "checked=" + checkedCount + ",lang=" + (chinese ? "zh" : "en") + ",problems=" + problems.Count;
            if (problems.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "bestiary_item_wrong:" + string.Join(";", problems.GetRange(0, Math.Min(6, problems.Count)).ToArray()), metrics));
        }

        private static string BestiaryP3CheckItem(int typeId, int field, bool namesOnly)
        {
            Item item = null;
            try
            {
                if (!BossRushDynamicItemRegistry.EnsureRegistered(typeId)) return "not_registered";
                item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null) return "instantiate_failed";
                if (item.TypeID != typeId) return "type_id=" + item.TypeID;
                if (item.DisplayNameRaw != BestiaryItemIds.NameKey(typeId)) return "name_key=" + item.DisplayNameRaw;
                string shown = item.DisplayName, expected = BestiaryItemCatalog.Text(typeId, field);
                if (string.IsNullOrEmpty(shown) || shown.IndexOf('*') >= 0 || shown.StartsWith("BossRush_", StringComparison.Ordinal)) return "raw_name=" + shown;
                if (shown != expected) return "name=" + shown + "!=" + expected;
                string desc = item.Description, expectedDesc = BestiaryItemCatalog.Text(typeId, field + 2);
                if (string.IsNullOrEmpty(desc) || desc.IndexOf('*') >= 0 || desc != expectedDesc) return "description_not_localized";
                if (namesOnly) return null;
                if (item.Quality != BestiaryItemCatalog.QualityOf(typeId)) return "quality=" + item.Quality;
                if (item.Value != BestiaryItemCatalog.ValueOf(typeId)) return "value=" + item.Value;
                if (item.Tags == null || !item.Tags.Contains("Special")) return "no_special_tag";
                if (BestiaryItemCatalog.IsNotSellable(typeId) && !item.Tags.Contains("NotSellable")) return "sellable";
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
                    catch (Exception)
                    {
                        // 看完就丢的那件销毁失败：不在背包里，留给场景回收
                    }
                }
            }
        }

        /// <summary>p3_give：每类一件进主角背包；发之前记下件数，p3_reclaim 按它收回。</summary>
        private void BestiaryP3Give(F3AutotestStepRecord record)
        {
            const string label = "p3_give";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP3Own();
            var failed = new List<string>();
            foreach (int id in BestiaryP3GiveIds)
            {
                string reason, where;
                if (!BossRushDynamicItemRegistry.EnsureRegistered(id)) { failed.Add(id + ":not_registered"); continue; }
                // 同一轮重复 give 只记第一次的基准，收回时连同前几次一起收。
                if (!_bestiaryP3GiveBaseline.ContainsKey(id)) _bestiaryP3GiveBaseline[id] = CountOwnedItems(id, out where);
                if (!GiveAutotestItems(id, 1, out reason)) failed.Add(id + ":" + reason);
            }
            string metrics = "given=" + (BestiaryP3GiveIds.Length - failed.Count) + "/" + BestiaryP3GiveIds.Length;
            if (failed.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "give_failed:" + string.Join(";", failed.ToArray()), metrics));
        }

        /// <summary>p3_reclaim：按 p3_give 记下的件数收回本段发出的物品，断言每件回到基准。</summary>
        private void BestiaryP3Reclaim(F3AutotestStepRecord record)
        {
            const string label = "p3_reclaim";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP3Own();
            if (_bestiaryP3GiveBaseline.Count == 0) { AutotestFail(record, label, "not_given", null, false); return; }
            var parts = new List<string>();
            var wrong = new List<string>();
            foreach (KeyValuePair<int, int> kv in _bestiaryP3GiveBaseline)
            {
                string where, after;
                int now = CountOwnedItems(kv.Key, out where), removed = 0;
                if (now > kv.Value) removed = RemoveOwnedItems(kv.Key, now - kv.Value);
                int left = CountOwnedItems(kv.Key, out after);
                parts.Add(kv.Key + ":" + kv.Value + "->" + now + ",removed=" + removed + ",after=" + left);
                if (left != kv.Value) wrong.Add(kv.Key + (left > kv.Value ? ":not_reclaimed" : ":below_baseline") + "(" + after + ")");
            }
            _bestiaryP3GiveBaseline.Clear();
            string metrics = string.Join(";", parts.ToArray());
            record.Assertions.Add(AutotestBool(label, wrong.Count == 0, "reclaim_mismatch:" + string.Join(";", wrong.ToArray()), metrics));
        }

        /// <summary>p3_drop：打倒最近的一只这个家族的怪，核倒下处新出现的百兽志物品在名册范围里。</summary>
        private IEnumerator BestiaryP3Drop(F3AutotestStepRecord record, string familyId)
        {
            const string label = "p3_drop";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            BestiaryFamily family = null;
            for (int i = 0; raid != null && i < raid.DevFamilies.Count; i++)
                if (string.Equals(raid.DevFamilies[i].Id, familyId, StringComparison.Ordinal)) family = raid.DevFamilies[i];
            List<BestiaryMember> found = BestiaryMembers(familyId);
            BestiaryMember target = found.Count > 0 ? found[0] : null;
            if (player == null || raid == null || family == null || target == null)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", raid == null ? "bestiary_raid_not_open" : family == null ? "family_not_in_raid" : "no_member_of_family",
                    "family=" + familyId));
                yield break;
            }
            // 上下文在打倒之前取（第一次打倒、蓝图录入都是倒下那一刻的事实）。
            BestiaryDropContext context = BestiaryDrops.ContextFor(family.Id, (int)family.Slot, false, target.Storm);
            Vector3 at = target.Character.transform.position;
            var before = new HashSet<int>();
            foreach (InteractablePickup pickup in UnityEngine.Object.FindObjectsOfType<InteractablePickup>())
                if (pickup != null) before.Add(pickup.GetInstanceID());
            if (!HurtAutotestToDeath(target.Character, player))
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "kill_failed", "family=" + familyId));
                yield break;
            }
            yield return WaitAutotestReal(BestiaryP3DropSettleSeconds);
            var observed = new List<BestiaryDrop>();
            var described = new List<string>();
            foreach (InteractablePickup pickup in UnityEngine.Object.FindObjectsOfType<InteractablePickup>())
            {
                if (pickup == null || before.Contains(pickup.GetInstanceID())) continue;
                if ((pickup.transform.position - at).sqrMagnitude > BestiaryP3DropRadius * BestiaryP3DropRadius) continue;
                Item item = pickup.ItemAgent != null ? pickup.ItemAgent.Item : null;
                if (item == null || !BestiaryItemIds.Contains(item.TypeID)) continue;
                observed.Add(new BestiaryDrop(item.TypeID, Math.Max(1, item.StackCount)));
                described.Add(BestiaryItemIds.Key(item.TypeID) + "x" + Math.Max(1, item.StackCount));
            }
            string problem = BestiaryDropRules.CheckObserved(context, observed);
            List<int> seen;
            BestiaryLedger.Data.SeenDrops.TryGetValue(familyId, out seen);
            foreach (BestiaryDrop drop in observed)
            {
                if (seen != null && seen.Contains(drop.TypeId)) continue;
                if (problem == null) problem = "missing_from_codex:" + drop.TypeId;
                break;
            }
            string metrics = "family=" + familyId + ",source=" + context.Source + ",biome=" + context.Biome + ",after_flip=" + context.AfterFlip
                + ",observed=" + (described.Count == 0 ? "none" : string.Join("+", described.ToArray()))
                + ",at=" + at.x.ToString("F1", CultureInfo.InvariantCulture) + "/" + at.z.ToString("F1", CultureInfo.InvariantCulture);
            record.Notes.Add("killed=" + familyId);
            if (problem == null) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else if (ShouldAbort()) record.Assertions.Add(AutotestAssertion(label, "SKIP", DescribeAbortReason(), metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "drop_out_of_range:" + problem, metrics));
        }

        /// <summary>p3_recipes：注册表结构；存档事实已绑时核每条百兽志配方是否按「要不要模型」进了官方配方表。只读。</summary>
        private void BestiaryP3Recipes(F3AutotestStepRecord record)
        {
            const string label = "p3_recipes";
            List<CraftingRecipe> all = CraftingRecipeRegistry.All;
            if (all.Count != 1 + BestiaryRecipeRules.TotalRecipes || all[0].Id != ZhurongBlueprint.FormulaId)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "registry_shape", "count=" + all.Count + ",first=" + (all.Count > 0 ? all[0].Id : "none")));
                return;
            }
            if (!BestiaryItemFacts.Available)
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "bestiary_save_unavailable", "registry=" + all.Count));
                return;
            }
            int expectedIn = 0, actualIn = 0;
            var wrong = new List<string>();
            foreach (BestiaryRecipeSpec spec in BestiaryRecipeRules.Specs)
            {
                bool want = !spec.NeedsGearModel || BestiaryItems.IsGearModelReady(spec.ResultTypeId);
                CraftingFormula formula;
                bool have = CraftingFormulaCollection.TryGetFormula(spec.Id, out formula);
                if (want) expectedIn++;
                if (have) actualIn++;
                if (want != have || (have && formula.result.id != spec.ResultTypeId)) wrong.Add(spec.Id);
            }
            string metrics = "registry=" + all.Count + ",expected_in_table=" + expectedIn + ",in_table=" + actualIn;
            if (wrong.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "recipe_table_mismatch:" + string.Join(",", wrong.GetRange(0, Math.Min(5, wrong.Count)).ToArray()), metrics));
        }

        /// <summary>
        /// p3_gear_models：27 件本体装备的模型都在 bestiary_gear 里载入了，54 件（含岚染版，复用本体模型）注册后的 prefab 都绑上了它，
        /// 没有一件还挂着克隆源的官方模型。只注册 prefab，不动玩家物品。
        /// </summary>
        private void BestiaryP3GearModels(F3AutotestStepRecord record)
        {
            const string label = "p3_gear_models";
            var missing = new List<string>();
            var unbound = new List<string>();
            int bound = 0;
            for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
                for (int slot = BestiaryItemIds.GearHead; slot <= BestiaryItemIds.GearWeapon; slot++)
                    for (int storm = 0; storm < 2; storm++)
                    {
                        int id = BestiaryItemIds.Gear(b, slot, storm == 1);
                        Item prefab = BossRushDynamicItemRegistry.EnsureRegistered(id) ? ItemAssetsCollection.GetPrefab(id) : null;
                        if (storm == 0 && !BestiaryItems.IsGearModelReady(id)) missing.Add(BestiaryItems.ModelBaseName(id));
                        if (BestiaryItems.IsGearModelBound(prefab, id)) bound++;
                        else unbound.Add(id.ToString());
                    }
            int total = BestiaryItemIds.BiomeCount * 3;
            string metrics = "bundle=" + BestiaryItems.GearBundleName + ",ready=" + (total - missing.Count) + "/" + total
                + ",bound=" + bound + "/" + (total * 2);
            if (missing.Count == 0 && unbound.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else if (missing.Count > 0) record.Assertions.Add(AutotestAssertion(label, "FAIL", "gear_models_missing:" + string.Join(",", missing.GetRange(0, Math.Min(5, missing.Count)).ToArray()), metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "gear_models_unbound:" + string.Join(",", unbound.GetRange(0, Math.Min(5, unbound.Count)).ToArray()), metrics));
        }
    }
}
#endif
