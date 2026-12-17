// ============================================================================
// BestiaryRecipes.cs - 百兽志 101 条工作台配方（名册 3.3、2.2、2.6）与解锁、蓝图登记、见过材料
// ============================================================================
// 配方表与解锁判据在 BestiaryRecipeRules.cs（纯数据，夹具逐条核）。都在工作台做、不要钱；
//   工作台标签用官方武器研发页的 WorkBenchAdvanced（与祝融同一页）。
// 解锁（全部是 Mod 事实，见 BestiaryItemFacts）：
//   普通配方：第一次捡到它要的任一种百兽志材料（或生肉）时解锁——主角背包 Inventory.onContentChanged 幂等记「见过」（先例 CourierService_Buttons）；
//   装备三条：录入本群系巢穴蓝图；岚染版三条：录入本群系岚化蓝图。一张蓝图解锁的三条共用这张蓝图的一个录入状态。
// 进官方表：每秒一次（BestiaryRuntimeModule.Tick）把可进的追加进去，全部进了以后只剩一次整数比较；
//   产物必须已注册；装备还要求 bestiary_gear 的模型。蓝图的三条配方都可用后才收原件。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Economy;
using Duckov.UI;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryRecipes
    {
        internal const string WorkbenchTag = ZhurongFormula.WorkbenchTag;
        internal const string LogPrefix = "[BestiaryRecipes] ";


        // ---------------- 运行时：注册表条目 ----------------

        private static readonly Func<int, bool> SeenFact = BestiaryItemFacts.IsSeen;
        private static int injectedCount;
        private static Inventory boundInventory;

        /// <summary>注册表里的百兽志条目（CraftingRecipeRegistry.EnsureBuiltIns 调一次）。</summary>
        internal static List<CraftingRecipe> Entries()
        {
            List<BestiaryRecipeSpec> all = BestiaryRecipeRules.Specs;
            var entries = new List<CraftingRecipe>(all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                BestiaryRecipeSpec spec = all[i];
                var entry = new CraftingRecipe
                {
                    Id = spec.Id,
                    LogPrefix = LogPrefix,
                    Build = delegate { return Build(spec); },
                    UnlockFailedWarning = "这条配方只能靠捡到材料或录入蓝图解锁: " + spec.Id,
                    ListMissingWarning = "官方配方表字段 list 不在了，百兽志配方未登记",
                    ResultTypeId = spec.ResultTypeId,
                    IsAvailable = delegate
                    {
                        return BestiaryItemFacts.Available
                            && (!spec.NeedsGearModel || BestiaryItems.IsGearModelReady(spec.ResultTypeId))
                            && BossRushDynamicItemRegistry.EnsureRegistered(spec.ResultTypeId);
                    },
                };
                if (spec.UnlockBlueprint != 0)
                {
                    int blueprint = spec.UnlockBlueprint;
                    entry.IsUnlocked = delegate { return BestiaryItemFacts.IsBlueprintRecorded(blueprint); };
                    // 一张蓝图三条配方：只把登记事务挂在头那一条（注册表按蓝图 TypeID 取第一条）。
                    if (BestiaryItemCatalog.GearSlotOf(spec.ResultTypeId) == BestiaryItemIds.GearHead)
                    {
                        entry.BlueprintTypeId = blueprint;
                        entry.TryRegisterBlueprint = TryRegisterBlueprint;
                    }
                }
                else
                {
                    entry.IsUnlocked = delegate { return BestiaryRecipeRules.UnlockedBySeen(spec, SeenFact); };
                }
                entries.Add(entry);
            }
            return entries;
        }

        private static CraftingFormula Build(BestiaryRecipeSpec spec)
        {
            var items = new Cost.ItemEntry[spec.CostIds.Length];
            for (int i = 0; i < items.Length; i++) items[i] = new Cost.ItemEntry { id = spec.CostIds[i], amount = spec.CostCounts[i] };
            CraftingFormula formula = new CraftingFormula();
            formula.id = spec.Id;
            formula.result = new CraftingFormula.ItemEntry { id = spec.ResultTypeId, amount = spec.ResultAmount };
            formula.tags = new[] { WorkbenchTag };
            formula.cost = new Cost { money = 0L, items = items };
            formula.unlockByDefault = false;
            formula.lockInDemo = false;
            formula.requirePerk = string.Empty;
            formula.hideInIndex = false;
            return formula;
        }

        /// <summary>
        /// 每秒一次（BestiaryRuntimeModule.Tick）：绑定主角背包的「见过」监听，把可进官方表的配方追加进去。
        /// 全部追加完以后只剩一次整数比较与一次引用比较。
        /// </summary>
        internal static void Tick()
        {
            BindPlayerInventory();
            if (injectedCount >= BestiaryRecipeRules.TotalRecipes) return;
            InjectAvailable();
        }

        internal static void InjectAvailable()
        {
            List<CraftingRecipe> all = CraftingRecipeRegistry.All;
            int count = 0;
            for (int i = 0; i < all.Count; i++)
            {
                CraftingRecipe r = all[i];
                if (r.LogPrefix != LogPrefix) continue;
                CraftingRecipeRegistry.EnsureInjected(r.Id);
                if (CraftingRecipeRegistry.IsInjected(r.Id)) count++;
            }
            injectedCount = count;
        }

        // ---------------- 见过材料 ----------------

        private static void BindPlayerInventory()
        {
            Inventory current = null;
            try
            {
                CharacterMainControl main = CharacterMainControl.Main;
                if (main != null && main.CharacterItem != null) current = main.CharacterItem.Inventory;
            }
            catch (Exception)
            {
                current = null;
            }
            if (ReferenceEquals(current, boundInventory)) return;
            UnbindPlayerInventory();
            if (current == null) return;
            current.onContentChanged += OnPlayerInventoryChanged;
            boundInventory = current;
            // 绑定时把背包里已有的补记一遍（读档进来、别处塞进来的）。
            try
            {
                for (int i = 0; i < current.Capacity; i++) NoteSeen(current.GetItemAt(i));
            }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "补记背包失败: " + e.Message); }
        }

        private static void UnbindPlayerInventory()
        {
            Inventory old = boundInventory;
            boundInventory = null;
            if (old == null) return;
            try { old.onContentChanged -= OnPlayerInventoryChanged; }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "退订背包失败: " + e.Message); }
        }

        private static void OnPlayerInventoryChanged(Inventory inventory, int index)
        {
            try { NoteSeen(inventory != null ? inventory.GetItemAt(index) : null); }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "记见过失败: " + e.Message); }
        }

        private static void NoteSeen(Item item)
        {
            if (item == null) return;
            int typeId = item.TypeID;
            if (!BestiaryRecipeRules.CountsAsSeen(typeId) || BestiaryItemFacts.IsSeen(typeId)) return;
            BestiaryItemFacts.MarkSeen(typeId);
        }

        // ---------------- 蓝图登记 ----------------

        /// <summary>
        /// 工作台「配方录入」交上百兽志蓝图：先把录入写进本槽（写不进就不收蓝图、返回 false），再收走蓝图、补进三条配方。
        /// 先写事实后收物：最坏是蓝图没收走（玩家多留一张不会再掉的蓝图），不会出现蓝图没了配方却没解锁。
        /// </summary>
        private static bool TryRegisterBlueprint(FormulasRegisterView view, Slot submitSlot, Item blueprint)
        {
            if (view == null || submitSlot == null || blueprint == null || submitSlot.Content != blueprint) return false;
            int typeId = blueprint.TypeID;
            if (BestiaryItemCatalog.KindOf(typeId) != BestiaryItemKind.Blueprint) return false;
            if (!BlueprintRecipesReady(typeId) || !BestiaryItemFacts.TryRecordBlueprint(typeId)) return false;
            try
            {
                submitSlot.Unplug();
                if (!blueprint.IsBeingDestroyed && submitSlot.Content != blueprint) SkyIslandInventoryTransaction.DestroyUnowned(blueprint);
            }
            catch (Exception e) { Debug.LogWarning(LogPrefix + "蓝图已录入，收走原件失败: " + e.Message); }
            injectedCount = 0;
            InjectAvailable();
            BestiaryHitFeel.PlayUi(); // 蓝图录入那一下（6.14「页签点亮、旗帜落印、蓝图录入」）
            return true;
        }

        private static bool BlueprintRecipesReady(int blueprintTypeId)
        {
            int biome = BestiaryItemCatalog.BiomeOf(blueprintTypeId);
            bool storm = BestiaryItemCatalog.IsStormBlueprint(blueprintTypeId);
            for (int slot = BestiaryItemIds.GearHead; slot <= BestiaryItemIds.GearWeapon; slot++)
            {
                int gearTypeId = BestiaryItemIds.Gear(biome, slot, storm);
                string id = BestiaryRecipeRules.RecipeId(gearTypeId, -1);
                CraftingRecipe entry = CraftingRecipeRegistry.Find(id);
                if (entry == null || !entry.IsAvailable()) return false;
                CraftingRecipeRegistry.EnsureInjected(id);
                CraftingFormula formula;
                if (!CraftingFormulaCollection.TryGetFormula(id, out formula) || formula.result.id != gearTypeId) return false;
            }
            return true;
        }

        internal static void ResetStaticCaches()
        {
            UnbindPlayerInventory();
            CraftingRecipeRegistry.ResetStaticCaches();
            injectedCount = 0;
        }
    }
}
