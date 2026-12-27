#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP3.cs - 百兽志全自动验收的物品段（P3：材料、消耗品、装备、蓝图、旗帜、小动物物品）
// ============================================================================
// 步骤在 Assets/Data/BestiaryAutotest.json 的 p3_items 阶段（BEST_AUTO_P3_*，清单 M_BESTIARY_31–36）；这里只放动作实现，
// 名单与分派各加一行在 F3GameplayValidationAutotestBestiary.cs（tests/BestiaryAutotestTableGuard.py 核三方一致）。
//   p3_items[:names]  每类抽一件：注册得上、实例化出来号对、名字键对、当前语言的名字和说明与目录一致（不是原始键、不带星号）、
//                     品质与价值照名册、挂 Special；只读（实例化看完就销毁，不进背包）。
//   p3_give           各类物品逐件从官方接口进背包，堆叠件在同一帧归还，最后的单件旗帜交给 p3_reclaim。
//   p3_reclaim        归还这轮剩余的测试件，记录已验收的交付数。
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
        private AutotestRun _bestiaryP3Run;
        private BestiaryPackLoan _bestiaryP3Loan;
        private int _bestiaryP3Delivered;

        private void BestiaryP3Own()
        {
            if (ReferenceEquals(_bestiaryP3Run, _autotest)) return;
            _bestiaryP3Run = _autotest;
            _bestiaryP3Delivered = 0;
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
            BestiaryItemIds.Blueprint(0, false), BestiaryItemIds.RawMeat, BestiaryItemIds.BannerFirst,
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

        /// <summary>p3_give：走官方接口逐件入包，按实例归还后再次使用同一个格子。</summary>
        private void BestiaryP3Give(F3AutotestStepRecord record)
        {
            const string label = "p3_give";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP3Own();
            var failed = new List<string>();
            var player = CharacterMainControl.Main;
            Inventory pack = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (pack == null) { AutotestFail(record, label, "no_player_pack", null, true); return; }
            _bestiaryP3Delivered = 0;
            string previous = BestiaryP3ReturnLoan();
            if (previous != null) { AutotestFail(record, label, "previous:" + previous, null, true); return; }
            foreach (int id in BestiaryP3GiveIds)
            {
                if (!BossRushDynamicItemRegistry.EnsureRegistered(id)) { failed.Add(id + ":not_registered"); continue; }
                Item item = ItemAssetsCollection.InstantiateSync(id);
                if (item == null) { failed.Add(id + ":instantiate_failed"); continue; }
                _bestiaryP3Loan = new BestiaryPackLoan(player, pack, item);
                bool keepForReclaim = false;
                string restore = null;
                try
                {
                    string problem = _bestiaryP3Loan.Deliver(id, true);
                    if (problem == null)
                    {
                        _bestiaryP3Delivered++;
                        keepForReclaim = id == BestiaryP3GiveIds[BestiaryP3GiveIds.Length - 1] && !item.Stackable;
                    }
                    else failed.Add(id + ":" + problem);
                }
                finally
                {
                    // 官方整理会按 TypeID 合并并销毁堆叠实例。把测试件留到下一帧会丢失归属凭据。
                    if (!keepForReclaim) restore = BestiaryP3ReturnLoan();
                }
                if (restore != null) { failed.Add(id + ":return:" + restore); break; }
            }
            string metrics = "given=" + _bestiaryP3Delivered + "/" + BestiaryP3GiveIds.Length;
            if (failed.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "give_failed:" + string.Join(";", failed.ToArray()), metrics));
        }

        private string BestiaryP3ReturnLoan()
        {
            if (_bestiaryP3Loan == null) return null;
            string problem = _bestiaryP3Loan.Return();
            if (problem == null) _bestiaryP3Loan = null;
            return problem;
        }

        /// <summary>p3_reclaim：回收本段借用品实例，避免销毁玩家已有的同类装备。</summary>
        private void BestiaryP3Reclaim(F3AutotestStepRecord record)
        {
            const string label = "p3_reclaim";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryP3Own();
            string problem = BestiaryP3ReturnLoan();
            string metrics = "given=" + _bestiaryP3Delivered + "/" + BestiaryP3GiveIds.Length;
            record.Assertions.Add(AutotestBool(label, problem == null && _bestiaryP3Delivered == BestiaryP3GiveIds.Length,
                problem ?? "give_incomplete", metrics));
        }

        private static HashSet<int> BestiaryNearbyDropBaseline()
        {
            var ids = new HashSet<int>();
            foreach (InteractablePickup pickup in UnityEngine.Object.FindObjectsOfType<InteractablePickup>())
                if (pickup != null) ids.Add(pickup.GetInstanceID());
            foreach (InteractableLootbox box in UnityEngine.Object.FindObjectsOfType<InteractableLootbox>())
                if (box != null) ids.Add(box.GetInstanceID());
            return ids;
        }

        private static string BestiaryReadMemberDrops(F3AutotestStepRecord record, HashSet<int> before, Vector3 at, float radius, bool expectedBox,
            List<BestiaryDrop> observed, List<string> described)
        {
            InteractableLootbox box = NewAutotestLootboxNear(before, at, 2f);
            string contents;
            int ground = 0;
            foreach (InteractablePickup pickup in UnityEngine.Object.FindObjectsOfType<InteractablePickup>())
            {
                if (pickup == null || before.Contains(pickup.GetInstanceID()) || (pickup.transform.position - at).sqrMagnitude > radius * radius) continue;
                Item item = pickup.ItemAgent != null ? pickup.ItemAgent.Item : null;
                if (item == null || !BestiaryItemIds.Contains(item.TypeID)) continue;
                int units = Math.Max(1, item.StackCount);
                observed.Add(new BestiaryDrop(item.TypeID, units));
                described.Add(BestiaryItemIds.Key(item.TypeID) + "x" + units + "@ground");
                ground += units;
            }
            if (box != null)
            {
                Dictionary<int, int> counts = CountAutotestLootbox(box, record, out contents);
                foreach (KeyValuePair<int, int> pair in counts)
                {
                    if (!BestiaryItemIds.Contains(pair.Key)) continue;
                    observed.Add(new BestiaryDrop(pair.Key, pair.Value));
                    described.Add(BestiaryItemIds.Key(pair.Key) + "x" + pair.Value + "@box");
                }
            }
            if (expectedBox != (box != null)) return expectedBox ? "corpse_box_missing" : "unexpected_corpse_box";
            return expectedBox && ground > 0 ? "planned_box_drops_on_ground" : null;
        }

        /// <summary>p3_drop：打倒最近的一只这个家族的怪，核新尸体箱或落地点的百兽志物品与分流。</summary>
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
            yield return BestiaryFrameActor(record, target.Character, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            Vector3 at = target.Character.transform.position;
            HashSet<int> before = BestiaryNearbyDropBaseline();
            if (target.Character != null && _shelteredSubjects.Remove(target.Character.Health))
                target.Character.Health.SetInvincible(false);
            if (!HurtAutotestToDeath(target.Character, player))
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "kill_failed", "family=" + familyId));
                yield break;
            }
            bool expectedBox = target.LootDeath.WithBox;
            yield return WaitAutotestReal(BestiaryP3DropSettleSeconds);
            var observed = new List<BestiaryDrop>();
            var described = new List<string>();
            string routeProblem = BestiaryReadMemberDrops(record, before, at, BestiaryP3DropRadius, expectedBox, observed, described);
            string problem = routeProblem ?? BestiaryDropRules.CheckObserved(context, observed);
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

        /// <summary>p3_recipes：读官方表的配方、实物成本和工作台会看到的解锁列表。只读。</summary>
        private void BestiaryP3Recipes(F3AutotestStepRecord record)
        {
            const string label = "p3_recipes";
            List<CraftingRecipe> all = CraftingRecipeRegistry.All;
            // 祝融 1 + 百兽志 + NPC 委托 + 转枪模组 1
            if (all.Count != 1 + BestiaryRecipeRules.TotalRecipes + NpcQuestCatalog.Blueprints.Length + 1 || all[0].Id != ZhurongBlueprint.FormulaId)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "registry_shape", "count=" + all.Count + ",first=" + (all.Count > 0 ? all[0].Id : "none")));
                return;
            }
            if (!BestiaryItemFacts.Available)
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "bestiary_save_unavailable", "registry=" + all.Count));
                return;
            }
            int expectedIn = 0, actualIn = 0, expectedUnlocked = 0;
            var wrong = new List<string>();
            var unlocked = new HashSet<string>(CraftingManager.UnlockedFormulaIDs, StringComparer.Ordinal);
            foreach (BestiaryRecipeSpec spec in BestiaryRecipeRules.Specs)
            {
                bool want = BossRushDynamicItemRegistry.HasRegisteredPrefabWithoutEnsuring(spec.ResultTypeId)
                    && (!spec.NeedsGearModel || BestiaryItems.IsGearModelReady(spec.ResultTypeId));
                CraftingFormula formula;
                bool have = CraftingFormulaCollection.TryGetFormula(spec.Id, out formula);
                if (want) expectedIn++;
                if (have) actualIn++;
                bool shouldUnlock = want && (spec.UnlockBlueprint != 0
                    ? BestiaryItemFacts.IsBlueprintRecorded(spec.UnlockBlueprint)
                    : BestiaryRecipeRules.UnlockedBySeen(spec, BestiaryItemFacts.IsSeen));
                if (shouldUnlock) expectedUnlocked++;
                if (want != have || (have && !BestiaryFormulaMatches(spec, formula)) || unlocked.Contains(spec.Id) != shouldUnlock)
                    wrong.Add(spec.Id);
            }
            string metrics = "registry=" + all.Count + ",expected_in_table=" + expectedIn + ",in_table=" + actualIn
                + ",expected_bestiary_unlocked=" + expectedUnlocked;
            if (wrong.Count == 0) record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            else record.Assertions.Add(AutotestAssertion(label, "FAIL", "recipe_table_mismatch:" + string.Join(",", wrong.GetRange(0, Math.Min(5, wrong.Count)).ToArray()), metrics));
        }

        private static bool BestiaryFormulaMatches(BestiaryRecipeSpec spec, CraftingFormula formula)
        {
            if (formula.result.id != spec.ResultTypeId || formula.result.amount != spec.ResultAmount || formula.cost.money != 0L
                || formula.tags == null || Array.IndexOf(formula.tags, BestiaryRecipes.WorkbenchTag) < 0 || formula.cost.items == null
                || formula.cost.items.Length != spec.CostIds.Length) return false;
            for (int i = 0; i < spec.CostIds.Length; i++)
                if (formula.cost.items[i].id != spec.CostIds[i] || formula.cost.items[i].amount != spec.CostCounts[i]) return false;
            return true;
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
