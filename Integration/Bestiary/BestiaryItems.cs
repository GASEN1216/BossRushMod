// ============================================================================
// BestiaryItems.cs - 百兽志 225 件物品的注册、配置与图标名（P3 物品包）
// ============================================================================
// TypeID 500223 起（常量与函数在 BestiaryItemIds.cs；台账 AGENTS.md §4.3、docs/contracts.md §1）。本文件不写 500xxx 字面量。
// 数值（类别、价值、品质、堆叠、重量、护甲、耐久、秒伤）在 BestiaryItemCatalog.cs 的纯判据，中英名与说明、图标名在 BestiaryItemCatalogText.cs。
//
// 【注册】全部走 BossRushDynamicItemRegistry 的 FallbackLoader（BuildPlans 里的百兽志那一条）→ 本文件 EnsureRuntimeRegistration
//   → RuntimeItemFallback.Ensure 克隆、配置、BossRushDynamicItemRegistry.Publish（图标由 ModItemIcons 在 Publish 前按 IconNameOf 套上）。
//   ItemFactory 配置器（RegisterConfigurators，挂在 ItemContentRegistry）在官方按 TypeID 实例化（读档、尸体箱、仓库）时补一遍。
// 【克隆源】官方编号离线核对，不在运行时查找（来源：Assets/Data/ModeH/LoadoutKits.json 的官方 Wiki 编号，2026-09 已交叉核对）：
//   材料、消耗品、旗帜、金毛团、冠菌蚓 → RuntimeItemFallback.FindSmallItemSource（Mod 自己的小件）；
//   生肉、烤肉 → 同上，再挂官方 FoodDrink；蓝图 → 官方「蓝图：AK-47」286（照 ZhurongBlueprint）；
//   头 → 官方特警头盔 43；甲 → 官方三级防弹衣 2；武器 → 见 WeaponCloneSource（官方枪 / 棒球棍）。
// 【模型】27 件本体装备的模型在 Assets/Equipment/bestiary_gear（只有模型预制体 Bestiary<键>_<类型>_Model，没有 Item 预制体；
//   离线链 tools/bestiary_gear_import.py → 作者工程 BestiaryGearBundleBuilder，见 ModelBaseName）。包随百兽志注册计划在克隆前载入；
//   头 / 甲按 EquipmentModel 绑，枪强制换掉克隆源的官方 ItemGraphic，草叉建 Handheld。模型没加载时装备照样注册（读档不丢件、F3 能发），
//   但工作台配方不出（BestiaryRecipes 按 IsGearModelReady 门控），玩家拿不到没有模型的装备；不放占位图、不拿别的模型顶。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.ItemUsage;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    /// <summary>百兽志物品的注册与配置。获取途径与用途由 BestiaryDrops / BestiaryRecipes / 各包的运行时接线。</summary>
    internal static class BestiaryItems
    {
        internal const string LogPrefix = "[BestiaryItems] ";
        /// <summary>装备模型的 AssetBundle（放在 Assets/Equipment/，由百兽志注册计划载入）。</summary>
        internal const string GearBundleName = "bestiary_gear";

        // ---- 官方克隆源（离线核对，见文件头） ----
        internal const int OfficialBlueprintTypeId = ZhurongBlueprint.OfficialBlueprintTypeId; // 蓝图：AK-47
        internal const int OfficialHelmetTypeId = 43;     // 特警头盔
        internal const int OfficialArmorTypeId = 2;       // 三级防弹衣
        internal const int OfficialPistolTypeId = 254;    // 格洛克
        internal const int OfficialHandCannonTypeId = 785; // 沙漠之鹰
        internal const int OfficialRifleTypeId = 238;     // AK-103
        internal const int OfficialSniperTypeId = 782;    // SV98
        internal const int OfficialMeleeTypeId = 1074;    // 棒球棍

        /// <summary>各群系武器的克隆源（群系下标序），管注册、读档与开枪 / 挥砍组件；外观由 bestiary_gear 的模型换上（见 ConfigureGear）。</summary>
        private static readonly int[] WeaponCloneSource =
        {
            OfficialHandCannonTypeId, // 锈钉霰弹枪
            OfficialRifleTypeId,      // 钉枪
            OfficialPistolTypeId,     // 信号枪
            OfficialMeleeTypeId,      // 草叉
            OfficialSniperTypeId,     // 鱼叉枪
            OfficialPistolTypeId,     // 注射枪
            OfficialSniperTypeId,     // 冰霜狙
            OfficialPistolTypeId,     // 电弧手枪
            OfficialRifleTypeId,      // 浮石投掷器
        };

        private static bool configuratorsRegistered;

        internal static string Name(int typeId)
        {
            string cn = BestiaryItemCatalog.Text(typeId, 0);
            return cn == null ? string.Empty : L10n.T(cn, BestiaryItemCatalog.Text(typeId, 1));
        }

        /// <summary>本模块物品的图标名（声明在 BestiaryItemCatalogText），由 ModItemIcons 统一取用。</summary>
        internal static string IconNameOf(int typeId)
        {
            // 弹弓在百兽志号段外，图标名在 BestiarySlingshot 里
            if (typeId == BestiarySlingshot.TypeId) return BestiarySlingshot.IconName;
            return BestiaryItemCatalog.IconName(typeId);
        }

        /// <summary>
        /// 装备模型的基础名 Bestiary&lt;键&gt;_Helmet / _Armor / _Gun / _Melee（包里的预制体再加 _Model）：岚染版与本体共用一个模型
        /// （名册 2.3「模型复用，换材质和特效」）。类型后缀给 EquipmentFactory 按名字认类型、头盔校准表认头盔用。不是装备返回 null。
        /// </summary>
        internal static string ModelBaseName(int typeId)
        {
            if (BestiaryItemCatalog.KindOf(typeId) != BestiaryItemKind.Gear) return null;
            int baseId = BestiaryItemCatalog.IsStormGear(typeId) ? BestiaryItemCatalog.BaseOfStormVariant(typeId) : typeId;
            int slot = BestiaryItemCatalog.GearSlotOf(baseId);
            string suffix = slot == BestiaryItemIds.GearHead ? "_Helmet"
                : slot == BestiaryItemIds.GearArmor ? "_Armor"
                : IsMeleeGear(baseId) ? "_Melee" : "_Gun";
            return "Bestiary" + BestiaryItemIds.Key(baseId) + suffix;
        }

        private static bool IsMeleeGear(int typeId)
        {
            return BestiaryItemCatalog.IsMeleeWeapon(BestiaryItemCatalog.BiomeOf(typeId));
        }

        /// <summary>F3 用：已注册的 prefab 确实换上了 bestiary_gear 里的模型，而不是克隆源的官方模型。</summary>
        internal static bool IsGearModelBound(Item prefab, int typeId)
        {
            string baseName = ModelBaseName(typeId);
            ItemAgent model;
            if (prefab == null || baseName == null || !EquipmentFactory.TryGetLoadedModel(baseName, out model) || model == null) return false;
            int slot = BestiaryItemCatalog.GearSlotOf(typeId);
            if (slot == BestiaryItemIds.GearHead || slot == BestiaryItemIds.GearArmor) return EquipmentFactory.HasBoundEquipmentModel(prefab, model);
            return IsMeleeGear(typeId) ? EquipmentFactory.HasBoundMeleeModel(prefab, model) : EquipmentFactory.HasBoundGunModel(prefab, model);
        }

        /// <summary>这件装备的模型是否已从 bestiary_gear 载入。没载入时配方不出（硬失败，不顶替）。</summary>
        internal static bool IsGearModelReady(int typeId)
        {
            string baseName = ModelBaseName(typeId);
            if (baseName == null) return false;
            try
            {
                ItemAgent model;
                return EquipmentFactory.TryGetLoadedModel(baseName, out model) && model != null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "查模型失败 " + typeId + ": " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 敌人手里能不能换上这把 Mod 武器（群系武器或弹弓）：先经注册计划载包、克隆注册，再看模型确实载入了。
        /// 不行就保留官方原武器（不拿克隆源的官方模型顶替）。第一次调用会同步载 bestiary_gear（之后只查表）。
        /// </summary>
        internal static bool EnemyWeaponReady(int typeId)
        {
            try
            {
                if (!BossRushDynamicItemRegistry.EnsureRegistered(typeId)) return false;
                return typeId == BestiarySlingshot.TypeId ? BestiarySlingshot.IsModelReady() : IsGearModelReady(typeId);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "敌人武器准备失败 " + typeId + ": " + e.Message);
                return false;
            }
        }

        #region 注册与配置

        /// <summary>幂等注册全部 225 件的 ItemFactory 配置器（Integration/Items/ItemContentRegistry.cs 调用）。</summary>
        internal static void RegisterConfigurators()
        {
            if (configuratorsRegistered) return;
            configuratorsRegistered = true;
            for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++)
            {
                int typeId = id;
                ItemFactory.RegisterConfigurator(typeId, delegate(Item item) { Configure(typeId, item); });
            }
            // 弹弓 500448 在百兽志号段外（段已冻结），配置器与注册计划同样挂在百兽志这条线上。
            ItemFactory.RegisterConfigurator(BestiarySlingshot.TypeId, BestiarySlingshot.Configure);
            ModBehaviour.DevLog(LogPrefix + "物品配置器已注册 " + BestiaryItemIds.Count + " 件 + 弹弓");
        }

        /// <summary>供 BossRushDynamicItemRegistry 的 FallbackLoader 调用：克隆、配置、发布。</summary>
        internal static bool EnsureRuntimeRegistration(int typeId)
        {
            if (!BestiaryItemIds.Contains(typeId)) return false;
            return RuntimeItemFallback.Ensure(typeId, BestiaryItemIds.NameKey(typeId), LogPrefix,
                delegate { return FindSource(typeId); },
                delegate(Item clone) { PrepareClone(typeId, clone); Configure(typeId, clone); },
                delegate(Item existing) { Configure(typeId, existing); });
        }

        private static Item FindSource(int typeId)
        {
            int official = OfficialSourceOf(typeId);
            if (official <= 0) return RuntimeItemFallback.FindSmallItemSource();
            try { return ItemAssetsCollection.GetPrefab(official); }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "取官方克隆源失败 " + official + ": " + e.Message);
                return null;
            }
        }

        /// <summary>官方克隆源编号；用 Mod 小件克隆的返回 0。</summary>
        internal static int OfficialSourceOf(int typeId)
        {
            switch (BestiaryItemCatalog.KindOf(typeId))
            {
                case BestiaryItemKind.Blueprint: return OfficialBlueprintTypeId;
                case BestiaryItemKind.Gear:
                    int slot = BestiaryItemCatalog.GearSlotOf(typeId);
                    if (slot == BestiaryItemIds.GearHead) return OfficialHelmetTypeId;
                    if (slot == BestiaryItemIds.GearArmor) return OfficialArmorTypeId;
                    return WeaponCloneSource[BestiaryItemCatalog.BiomeOf(typeId)];
                default: return 0;
            }
        }

        /// <summary>只对新克隆做一次：头甲清掉官方那件的修饰与变量（否则带着官方的护甲、负重），其余清掉继承的使用行为。</summary>
        private static void PrepareClone(int typeId, Item clone)
        {
            BestiaryItemKind kind = BestiaryItemCatalog.KindOf(typeId);
            if (kind == BestiaryItemKind.Gear)
            {
                int slot = BestiaryItemCatalog.GearSlotOf(typeId);
                if (slot == BestiaryItemIds.GearWeapon) return;
                try { if (clone.Modifiers != null) clone.Modifiers.Clear(); }
                catch (Exception)
                {
                    // 清理失败时由 EnsureModifierOnItem 保证至少有本件自己的那一条
                }
                try { clone.Variables.Clear(); }
                catch (Exception)
                {
                    // 同上，耐久由 Configure 重写
                }
                return;
            }
            if (kind != BestiaryItemKind.Blueprint) ModeFItemConfigHelper.ClearInheritedUsage(clone);
        }

        /// <summary>prefab、已发布 prefab 与官方实例化出来的实例都走这里，重复调用结果一致。</summary>
        internal static void Configure(int typeId, Item item)
        {
            if (item == null || !BestiaryItemIds.Contains(typeId)) return;
            try
            {
                BestiaryItemKind kind = BestiaryItemCatalog.KindOf(typeId);
                int quality = BestiaryItemCatalog.QualityOf(typeId);
                item.DisplayNameRaw = BestiaryItemIds.NameKey(typeId);
                item.name = BestiaryItemCatalog.Text(typeId, 1);
                item.Value = BestiaryItemCatalog.ValueOf(typeId);
                item.Quality = quality;
                item.DisplayQuality = (DisplayQuality)quality;
                item.MaxStackCount = BestiaryItemCatalog.MaxStackOf(typeId);
                if (item.StackCount <= 0) item.StackCount = 1;
                ModeFItemConfigHelper.SetHiddenMember(item, "weight", BestiaryItemCatalog.WeightOf(typeId));
                EquipmentHelper.AddTagToItem(item, "Special");
                if (BestiaryItemCatalog.IsNotSellable(typeId)) EquipmentHelper.AddTagToItem(item, "NotSellable");
                // 冠菌蚓放得进鱼竿的鱼饵槽（计划 6.4：功能标签照挂）
                if (typeId == BestiaryItemIds.CrowncapWorm) EquipmentHelper.AddTagToItem(item, "Bait");

                switch (kind)
                {
                    case BestiaryItemKind.Gear:
                        ConfigureGear(typeId, item);
                        break;
                    case BestiaryItemKind.Blueprint:
                        ConfigureBlueprint(typeId, item);
                        break;
                    case BestiaryItemKind.Critter:
                        if (typeId == BestiaryItemIds.RawMeat || typeId == BestiaryItemIds.RoastedMeat) ConfigureFood(typeId, item);
                        else item.MaxDurability = 0f;
                        break;
                    default:
                        // 材料、消耗品、旗帜：没有耐久条。消耗品的使用行为由各自的机制包挂（交付说明列出）。
                        item.MaxDurability = 0f;
                        if (typeId == BestiaryItemIds.BeastTideHorn) BestiaryBeastTideHornUsage.Attach(item);
                        else if (typeId == BestiaryItemIds.SealingTape) BestiarySealingTapeUsage.Attach(item);
                        else if (BestiaryConsumableRules.KindOf(typeId) != BestiaryConsumable.None) BestiaryConsumableUsage.Attach(item);
                        break;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "配置物品失败 " + typeId + ": " + e.Message);
            }
        }

        private static void ConfigureGear(int typeId, Item item)
        {
            int slot = BestiaryItemCatalog.GearSlotOf(typeId);
            float durability = BestiaryItemCatalog.MaxDurabilityOf(typeId);
            // 先写上限再写当前值：Durability 的 setter 会钳到 MaxDurability。
            item.MaxDurability = durability;
            if (item.Durability <= 0f || item.Durability > durability) item.Durability = durability;
            item.MaxStackCount = 1;
            if (slot == BestiaryItemIds.GearHead)
            {
                EquipmentHelper.AddTagToItem(item, "Helmat");
                EquipmentHelper.EnsureModifierOnItem(item, "HeadArmor", ModifierType.Add, BestiaryItemCatalog.ArmorLevelOf(typeId), true);
                EquipmentFactory.TryBindLoadedEquipmentModel(item, ModelBaseName(typeId));
            }
            else if (slot == BestiaryItemIds.GearArmor)
            {
                EquipmentHelper.AddTagToItem(item, "Armor");
                EquipmentHelper.EnsureModifierOnItem(item, "BodyArmor", ModifierType.Add, BestiaryItemCatalog.ArmorLevelOf(typeId), true);
                EquipmentFactory.TryBindLoadedEquipmentModel(item, ModelBaseName(typeId));
            }
            else
            {
                ApplyWeaponStats(typeId, item);
                // 克隆源是官方枪 / 近战：枪强制换掉官方 ItemGraphic（手持与掉落都用它），草叉另建 Handheld 代理（照官方球棒挂右手）。
                string model = ModelBaseName(typeId);
                if (IsMeleeGear(typeId)) EquipmentFactory.TryBindLoadedMeleeModel(item, model, model);
                else EquipmentFactory.TryBindLoadedGunModel(item, model);
            }
            EquipmentHelper.AddRepairableTag(item);
        }

        /// <summary>按名册 2.3 的持续秒伤反解每发伤害，写进克隆枪 / 近战的现有属性（没有该属性就不加）。</summary>
        private static void ApplyWeaponStats(int typeId, Item item)
        {
            StatCollection stats = item.Stats;
            if (stats == null) return;
            int biome = BestiaryItemCatalog.BiomeOf(typeId);
            SetStat(stats, "Damage", BestiaryItemCatalog.WeaponDamageOf(typeId));
            EquipmentHelper.SetItemConstant(item, "RepairLossRatio", 0.2f);
            if (BestiaryItemCatalog.IsMeleeWeapon(biome))
            {
                SetStat(stats, "AttackSpeed", BestiaryItemCatalog.WeaponFireRate[biome]);
                return;
            }
            SetStat(stats, "ShootSpeed", BestiaryItemCatalog.WeaponFireRate[biome]);
            SetStat(stats, "Capacity", BestiaryItemCatalog.WeaponCapacity[biome]);
            SetStat(stats, "ReloadTime", BestiaryItemCatalog.WeaponReload[biome]);
            SetStat(stats, "ShotCount", BestiaryItemCatalog.WeaponProjectiles[biome]);
        }

        private static void SetStat(StatCollection stats, string key, float value)
        {
            Stat stat = stats.GetStat(key);
            if (stat != null) stat.BaseValue = value;
        }

        /// <summary>蓝图：克隆官方 286 带来的 ItemSetting_Formula 换成本张蓝图的登记号（BestiaryRecipes 按它认）。</summary>
        private static void ConfigureBlueprint(int typeId, Item item)
        {
            ItemSetting_Formula formula = item.GetComponent<ItemSetting_Formula>();
            if (formula != null) formula.formulaID = BestiaryRecipeRules.BlueprintFormulaId(typeId);
            else Debug.LogWarning(LogPrefix + "克隆源没有 ItemSetting_Formula，蓝图登记不了: " + typeId);
        }

        /// <summary>生肉、烤肉：官方 FoodDrink 回饥饿（名册 2.6），克隆源带过来的行为已在 PrepareClone 清掉。</summary>
        private static void ConfigureFood(int typeId, Item item)
        {
            item.MaxDurability = 0f;
            FoodDrink food = item.GetComponent<FoodDrink>();
            if (food == null) food = item.gameObject.AddComponent<FoodDrink>();
            food.energyValue = typeId == BestiaryItemIds.RoastedMeat ? BestiaryItemCatalog.RoastedMeatEnergy : BestiaryItemCatalog.RawMeatEnergy;
            food.waterValue = 0f;
            UsageUtilities usage = item.GetComponent<UsageUtilities>();
            if (usage == null) usage = item.gameObject.AddComponent<UsageUtilities>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            if (!usage.behaviors.Contains(food)) usage.behaviors.Add(food);
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, 1.5f);
        }

        #endregion

        #region 本地化与清理

        /// <summary>
        /// 225 件的名字与说明（官方描述固定查 DisplayNameRaw + "_Desc"）。由 BestiaryLocalization.Inject 调用，
        /// 那条链挂在 InjectLocalization_Extra_Integration，启动与切语言都会走；语言在注入那一刻解析。
        /// </summary>
        internal static void InjectLocalization()
        {
            var map = new Dictionary<string, string>(BestiaryItemIds.Count * 2, StringComparer.Ordinal);
            for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++)
            {
                string key = BestiaryItemIds.NameKey(id);
                string cnName = BestiaryItemCatalog.Text(id, 0);
                if (key == null || cnName == null) continue;
                map[key] = L10n.T(cnName, BestiaryItemCatalog.Text(id, 1));
                map[key + "_Desc"] = L10n.T(BestiaryItemCatalog.Text(id, 2), BestiaryItemCatalog.Text(id, 3));
            }
            LocalizationHelper.InjectLocalizations(map);
            BestiarySlingshot.InjectLocalization();
        }

        internal static void ResetStaticCaches()
        {
            configuratorsRegistered = false;
        }

        #endregion
    }
}
