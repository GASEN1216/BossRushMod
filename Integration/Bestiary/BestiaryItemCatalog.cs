// ============================================================================
// BestiaryItemCatalog.cs - 百兽志 225 件物品的类别、价值、品质、堆叠与装备数值（纯规则）
// ============================================================================
// 唯一事实源：名册 docs/design/bestiary/名册与经济表-2026-11-30.md 第 2 节（逐件）与 3.1（价值、品质）、2.3（装备数值）。
// TypeID 只经 BestiaryItemIds 的常量与函数算出，本文件不写 500xxx 字面量。中英名、说明、图标名在 BestiaryItemCatalogText.cs。
// 「纯判据」区段只用基础类型，夹具 tests/fixtures/BestiaryItems 逐字编译它，按名册逐行核数。
//
// 名册没写、这里定下的（交付说明里列出，owner 可改）：
//   - 品质：头甲武器 1–2 档 3、3–4 档 4、5 档 5（名册写「3–5」）；岚染版 6（名册 3.1）。
//     诱饵 3、驱兽烟 2、巢穴信物 4、绝缘贴 2、兽潮号角 4；旗帜 4；蓝图 5、岚化蓝图 6；生肉 1、烤肉 2、金毛团 5、冠菌蚓 4。
//   - 堆叠：材料 30、巢穴核 10、消耗品 10、诱饵类 5、生肉烤肉 10、金毛团 10；装备、蓝图、旗帜、冠菌蚓 1。
//   - 重量（kg）：材料 0.1、巢穴核 0.3、消耗品 0.2、头 0.8、甲 3、武器 2.5、蓝图 0.05、旗帜 0.3、肉 0.3、金毛团与冠菌蚓 0.05。
//   - 蓝图和冠菌蚓「不能卖」走官方 NotSellable 标签；蓝图价值照祝融蓝图记 1000（只影响显示）。
// ============================================================================

namespace BossRush
{
    /// <summary>百兽志物品的大类（按 TypeID 段）。</summary>
    internal enum BestiaryItemKind
    {
        None = 0,
        Material,
        StormMaterial,
        StormCrystal,
        Consumable,
        Gear,
        Blueprint,
        Banner,
        Critter,
    }

    internal static partial class BestiaryItemCatalog
    {
        #region 纯判据

        /// <summary>群系档位（名册 2.1 的括号，与 Assets/Data/Bestiary.json 的 tier 一致），下标是群系下标。</summary>
        internal static readonly int[] BiomeTier = { 1, 2, 2, 3, 3, 4, 4, 5, 5 };

        // 名册 3.1：各档价值（下标 = 档 - 1）
        private static readonly int[] CommonValue = { 120, 180, 260, 380, 520 };
        private static readonly int[] SeasonalValue = { 240, 360, 520, 760, 1040 };
        private static readonly int[] RareValue = { 960, 1440, 2080, 3040, 4160 };
        private static readonly int[] LairCoreValue = { 2400, 3600, 5200, 7600, 10400 };
        private static readonly int[] StormMaterialValue = { 480, 720, 1040, 1520, 2080 };
        private static readonly int[] BiomeConsumableValue = { 300, 400, 500, 650, 800 };
        private static readonly int[] ArmorPieceValue = { 6000, 9000, 13000, 19000, 26000 };
        private static readonly int[] WeaponValue = { 9000, 13500, 19500, 28500, 39000 };
        // 名册 2.3：头甲护甲等级、武器含换弹持续秒伤、武器满耐久（本体 / 岚染版）
        private static readonly int[] ArmorLevelByTier = { 2, 3, 4, 5, 6 };
        internal const int StormArmorLevel = 7;
        private static readonly int[] WeaponDpsByTier = { 70, 90, 105, 120, 130 };
        private static readonly int[] StormWeaponDpsByTier = { 100, 130, 150, 175, 190 };
        private static readonly int[] WeaponDurabilityByTier = { 100, 100, 150, 220, 300 };
        private static readonly int[] StormWeaponDurabilityByTier = { 175, 260, 375, 550, 750 };
        /// <summary>岚染版装备价值是本体的 2.5 倍（名册 3.1）。</summary>
        internal const float StormValueFactor = 2.5f;

        internal const int StormCrystalValue = 800;
        internal const int LureValue = 1500, RepellentSmokeValue = 600, LairTokenValue = 4000, InsulatingPatchValue = 500, BeastTideHornValue = 6000;
        internal const int BannerValue = 500;
        internal const int RawMeatValue = 60, RoastedMeatValue = 150, GoldenFluffValue = 8000;
        internal const int BlueprintValue = 1000;
        internal const int CrowncapWormValue = 0;
        /// <summary>官方生鲜回饥饿的量（烤肉名册 2.6 写 35；生肉「回得少」取 10）。</summary>
        internal const float RawMeatEnergy = 10f, RoastedMeatEnergy = 35f;

        internal static BestiaryItemKind KindOf(int typeId)
        {
            if (!BestiaryItemIds.Contains(typeId)) return BestiaryItemKind.None;
            if (typeId < BestiaryItemIds.StormMaterialFirst) return BestiaryItemKind.Material;
            if (typeId < BestiaryItemIds.StormCrystal) return BestiaryItemKind.StormMaterial;
            if (typeId == BestiaryItemIds.StormCrystal) return BestiaryItemKind.StormCrystal;
            if (typeId < BestiaryItemIds.EquipmentFirst) return BestiaryItemKind.Consumable;
            if (typeId < BestiaryItemIds.BlueprintFirst) return BestiaryItemKind.Gear;
            if (typeId < BestiaryItemIds.BannerFirst) return BestiaryItemKind.Blueprint;
            if (typeId < BestiaryItemIds.CritterFirst) return BestiaryItemKind.Banner;
            return BestiaryItemKind.Critter;
        }

        /// <summary>物品所属群系下标；岚晶、全图消耗品、全图旗帜、小动物物品返回 -1。</summary>
        internal static int BiomeOf(int typeId)
        {
            switch (KindOf(typeId))
            {
                case BestiaryItemKind.Material: return (typeId - BestiaryItemIds.MaterialFirst) / 4;
                case BestiaryItemKind.StormMaterial: return typeId - BestiaryItemIds.StormMaterialFirst;
                case BestiaryItemKind.Consumable:
                    int c = typeId - BestiaryItemIds.ConsumableFirst;
                    return c < BestiaryItemIds.BiomeCount ? c : -1;
                case BestiaryItemKind.Gear: return ((typeId - BestiaryItemIds.EquipmentFirst) % (BestiaryItemIds.BiomeCount * 3)) / 3;
                case BestiaryItemKind.Blueprint: return (typeId - BestiaryItemIds.BlueprintFirst) % BestiaryItemIds.BiomeCount;
                case BestiaryItemKind.Banner:
                    string key = BestiaryItemIds.Key(typeId);
                    return key == null || key.Length < 9 ? -1 : BestiaryItemIds.BiomeIndex(key.Substring(7, 2));
                default: return -1;
            }
        }

        internal static int TierOf(int typeId)
        {
            int biome = BiomeOf(typeId);
            return biome < 0 ? 0 : BiomeTier[biome];
        }

        /// <summary>群系材料的种类（MaterialCommon / Seasonal / Rare / LairCore）；不是群系材料返回 -1。</summary>
        internal static int MaterialKindOf(int typeId)
        {
            return KindOf(typeId) == BestiaryItemKind.Material ? (typeId - BestiaryItemIds.MaterialFirst) % 4 : -1;
        }

        /// <summary>装备槽（GearHead / GearArmor / GearWeapon）；不是装备返回 -1。</summary>
        internal static int GearSlotOf(int typeId)
        {
            return KindOf(typeId) == BestiaryItemKind.Gear ? (typeId - BestiaryItemIds.EquipmentFirst) % 3 : -1;
        }

        internal static bool IsStormGear(int typeId)
        {
            return KindOf(typeId) == BestiaryItemKind.Gear
                && typeId - BestiaryItemIds.EquipmentFirst >= BestiaryItemIds.BiomeCount * 3;
        }

        internal static bool IsStormBlueprint(int typeId)
        {
            return KindOf(typeId) == BestiaryItemKind.Blueprint
                && typeId - BestiaryItemIds.BlueprintFirst >= BestiaryItemIds.BiomeCount;
        }

        internal static int QualityOf(int typeId)
        {
            int tier = TierOf(typeId);
            switch (KindOf(typeId))
            {
                case BestiaryItemKind.Material:
                    return 2 + MaterialKindOf(typeId); // 普通 2、季节 3、稀有 4、巢穴核 5
                case BestiaryItemKind.StormMaterial: return 4;
                case BestiaryItemKind.StormCrystal: return 4;
                case BestiaryItemKind.Consumable:
                    if (BiomeOf(typeId) >= 0) return 2;
                    if (typeId == BestiaryItemIds.Lure) return 3;
                    if (typeId == BestiaryItemIds.LairToken || typeId == BestiaryItemIds.BeastTideHorn) return 4;
                    return 2;
                case BestiaryItemKind.Gear: return IsStormGear(typeId) ? 6 : (tier <= 2 ? 3 : tier <= 4 ? 4 : 5);
                case BestiaryItemKind.Blueprint: return IsStormBlueprint(typeId) ? 6 : 5;
                case BestiaryItemKind.Banner: return 4;
                case BestiaryItemKind.Critter:
                    if (typeId == BestiaryItemIds.RawMeat) return 1;
                    if (typeId == BestiaryItemIds.RoastedMeat) return 2;
                    if (typeId == BestiaryItemIds.GoldenFluff) return 5;
                    return 4;
                default: return 0;
            }
        }

        internal static int ValueOf(int typeId)
        {
            int t = TierOf(typeId) - 1;
            switch (KindOf(typeId))
            {
                case BestiaryItemKind.Material:
                    switch (MaterialKindOf(typeId))
                    {
                        case BestiaryItemIds.MaterialCommon: return CommonValue[t];
                        case BestiaryItemIds.MaterialSeasonal: return SeasonalValue[t];
                        case BestiaryItemIds.MaterialRare: return RareValue[t];
                        default: return LairCoreValue[t];
                    }
                case BestiaryItemKind.StormMaterial: return StormMaterialValue[t];
                case BestiaryItemKind.StormCrystal: return StormCrystalValue;
                case BestiaryItemKind.Consumable:
                    if (t >= 0) return BiomeConsumableValue[t];
                    if (typeId == BestiaryItemIds.Lure) return LureValue;
                    if (typeId == BestiaryItemIds.RepellentSmoke) return RepellentSmokeValue;
                    if (typeId == BestiaryItemIds.LairToken) return LairTokenValue;
                    if (typeId == BestiaryItemIds.InsulatingPatch) return InsulatingPatchValue;
                    return BeastTideHornValue;
                case BestiaryItemKind.Gear:
                    int baseValue = GearSlotOf(typeId) == BestiaryItemIds.GearWeapon ? WeaponValue[t] : ArmorPieceValue[t];
                    return IsStormGear(typeId) ? (int)(baseValue * StormValueFactor) : baseValue;
                case BestiaryItemKind.Blueprint: return BlueprintValue;
                case BestiaryItemKind.Banner: return BannerValue;
                case BestiaryItemKind.Critter:
                    if (typeId == BestiaryItemIds.RawMeat) return RawMeatValue;
                    if (typeId == BestiaryItemIds.RoastedMeat) return RoastedMeatValue;
                    if (typeId == BestiaryItemIds.GoldenFluff) return GoldenFluffValue;
                    return CrowncapWormValue;
                default: return 0;
            }
        }

        internal static int MaxStackOf(int typeId)
        {
            switch (KindOf(typeId))
            {
                case BestiaryItemKind.Material:
                    return MaterialKindOf(typeId) == BestiaryItemIds.MaterialLairCore ? 10 : 30;
                case BestiaryItemKind.StormMaterial:
                case BestiaryItemKind.StormCrystal: return 30;
                case BestiaryItemKind.Consumable: return BiomeOf(typeId) >= 0 ? 10 : 5;
                case BestiaryItemKind.Critter: return typeId == BestiaryItemIds.CrowncapWorm ? 1 : 10;
                default: return 1;
            }
        }

        internal static float WeightOf(int typeId)
        {
            switch (KindOf(typeId))
            {
                case BestiaryItemKind.Material:
                    return MaterialKindOf(typeId) == BestiaryItemIds.MaterialLairCore ? 0.3f : 0.1f;
                case BestiaryItemKind.StormMaterial:
                case BestiaryItemKind.StormCrystal: return 0.1f;
                case BestiaryItemKind.Consumable: return 0.2f;
                case BestiaryItemKind.Gear:
                    int slot = GearSlotOf(typeId);
                    return slot == BestiaryItemIds.GearHead ? 0.8f : slot == BestiaryItemIds.GearArmor ? 3f : 2.5f;
                case BestiaryItemKind.Blueprint: return 0.05f;
                case BestiaryItemKind.Banner: return 0.3f;
                case BestiaryItemKind.Critter:
                    return typeId == BestiaryItemIds.RawMeat || typeId == BestiaryItemIds.RoastedMeat ? 0.3f : 0.05f;
                default: return 0f;
            }
        }

        /// <summary>名册 3.1「蓝图和冠菌蚓不能卖」。</summary>
        internal static bool IsNotSellable(int typeId)
        {
            return KindOf(typeId) == BestiaryItemKind.Blueprint || typeId == BestiaryItemIds.CrowncapWorm;
        }

        /// <summary>头、甲的护甲等级；不是头甲返回 0。</summary>
        internal static int ArmorLevelOf(int typeId)
        {
            int slot = GearSlotOf(typeId);
            if (slot != BestiaryItemIds.GearHead && slot != BestiaryItemIds.GearArmor) return 0;
            return IsStormGear(typeId) ? StormArmorLevel : ArmorLevelByTier[TierOf(typeId) - 1];
        }

        /// <summary>装备满耐久：武器照名册 2.3；头甲取同档同版本的武器列（名册没单列，交付说明里列出）。</summary>
        internal static float MaxDurabilityOf(int typeId)
        {
            if (KindOf(typeId) != BestiaryItemKind.Gear) return 0f;
            int t = TierOf(typeId) - 1;
            return IsStormGear(typeId) ? StormWeaponDurabilityByTier[t] : WeaponDurabilityByTier[t];
        }

        /// <summary>武器含换弹的持续秒伤目标；不是武器返回 0。</summary>
        internal static int WeaponSustainedDpsOf(int typeId)
        {
            if (GearSlotOf(typeId) != BestiaryItemIds.GearWeapon) return 0;
            int t = TierOf(typeId) - 1;
            return IsStormGear(typeId) ? StormWeaponDpsByTier[t] : WeaponDpsByTier[t];
        }

        /// <summary>
        /// 每发伤害：让「一匣打完 + 换弹」的平均秒伤等于目标。sustained = d × shots × capacity ÷ (capacity ÷ rate + reload)。
        /// 参数非法返回 0。
        /// </summary>
        internal static float DamagePerShotFor(float sustainedDps, float shotsPerSecond, int capacity, float reloadSeconds, int projectilesPerShot)
        {
            if (sustainedDps <= 0f || shotsPerSecond <= 0f || capacity <= 0 || reloadSeconds < 0f || projectilesPerShot <= 0) return 0f;
            float cycle = capacity / shotsPerSecond + reloadSeconds;
            return sustainedDps * cycle / (capacity * (float)projectilesPerShot);
        }

        /// <summary>DamagePerShotFor 的反算，夹具核往返用。</summary>
        internal static float SustainedDps(float damagePerShot, float shotsPerSecond, int capacity, float reloadSeconds, int projectilesPerShot)
        {
            if (shotsPerSecond <= 0f || capacity <= 0 || reloadSeconds < 0f) return 0f;
            return damagePerShot * projectilesPerShot * capacity / (capacity / shotsPerSecond + reloadSeconds);
        }

        // 武器手感参数（群系下标序；名册只定秒伤和特点，这几项本包定，交付说明列出）：射速（近战是每秒挥几下）、弹匣、换弹秒、每发弹丸。
        // 锈钉霰弹枪 / 钉枪 / 信号枪 / 草叉 / 鱼叉枪 / 注射枪 / 冰霜狙 / 电弧手枪 / 浮石投掷器
        internal static readonly float[] WeaponFireRate = { 1.2f, 8f, 1.5f, 1.5f, 1f, 4f, 0.8f, 5f, 1f };
        internal static readonly int[] WeaponCapacity = { 6, 30, 4, 0, 1, 12, 5, 15, 4 };
        internal static readonly float[] WeaponReload = { 3f, 2.5f, 2f, 0f, 1.5f, 2.2f, 3.5f, 2f, 3f };
        internal static readonly int[] WeaponProjectiles = { 6, 1, 1, 1, 1, 1, 1, 1, 1 };
        /// <summary>农场镇的草叉是近战（名册 2.3「穿刺近战」）。</summary>
        internal const int MeleeWeaponBiome = 3;

        internal static bool IsMeleeWeapon(int biome)
        {
            return biome == MeleeWeaponBiome;
        }

        /// <summary>武器每发伤害（近战是每下）：按名册持续秒伤与上面的手感参数反解。不是武器返回 0。</summary>
        internal static float WeaponDamageOf(int typeId)
        {
            int dps = WeaponSustainedDpsOf(typeId);
            if (dps <= 0) return 0f;
            int biome = BiomeOf(typeId);
            if (IsMeleeWeapon(biome)) return dps / WeaponFireRate[biome];
            return DamagePerShotFor(dps, WeaponFireRate[biome], WeaponCapacity[biome], WeaponReload[biome], WeaponProjectiles[biome]);
        }

        /// <summary>岚染版对应的本体（装备、蓝图）；不是岚染版返回 0。</summary>
        internal static int BaseOfStormVariant(int typeId)
        {
            if (IsStormGear(typeId)) return typeId - BestiaryItemIds.BiomeCount * 3;
            if (IsStormBlueprint(typeId)) return typeId - BestiaryItemIds.BiomeCount;
            return 0;
        }

        /// <summary>第 field 个文本（0 中文名、1 英文名、2 中文说明、3 英文说明）；不在段里返回 null。</summary>
        internal static string Text(int typeId, int field)
        {
            if (!BestiaryItemIds.Contains(typeId) || field < 0 || field > 3) return null;
            int index = (typeId - BestiaryItemIds.First) * 4 + field;
            return index < Texts.Length ? Texts[index] : null;
        }

        internal static string IconName(int typeId)
        {
            if (!BestiaryItemIds.Contains(typeId)) return null;
            int index = typeId - BestiaryItemIds.First;
            return index < IconNames.Length ? IconNames[index] : null;
        }

        /// <summary>表长与常量是否一致（夹具与 F3 状态读）。</summary>
        internal static string Validate()
        {
            if (Texts.Length != BestiaryItemIds.Count * 4) return "文本数 " + Texts.Length;
            if (IconNames.Length != BestiaryItemIds.Count) return "图标数 " + IconNames.Length;
            for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++)
            {
                if (KindOf(id) == BestiaryItemKind.None) return "没有类别 " + id;
                if (QualityOf(id) <= 0 || QualityOf(id) > 8) return "品质越界 " + id;
                if (MaxStackOf(id) <= 0) return "堆叠 " + id;
                for (int f = 0; f < 4; f++) if (string.IsNullOrEmpty(Text(id, f))) return "缺文本 " + id + "/" + f;
            }
            return null;
        }

        #endregion
    }
}
