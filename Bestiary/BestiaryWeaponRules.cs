// ============================================================================
// BestiaryWeaponRules.cs - 百兽志家族手里那把武器：白名单与数据表校验（纯规则，回归夹具直接编译）
// ============================================================================
// owner 2026-12-02：「名字是弹弓啥的武器也应该是弹弓才对」。官方预设的武器是随机池，理货鸭的「撬棍豁口」拿的是随机刀，
// 狙击组长拿的是普通步枪。数据表的 weapon 字段（可选，0 = 保留官方随机池）让家族手里固定拿名字说的那一把，
// 官方角色创建后，经公开武器槽换装并核对同口径弹药；模型或弹药不可用时保留原武器。
//
// 编号与原始名称查自 escapefromduckov.net 物品表（2026-12-02；同表 格力克 254、SV98 782、棒球棍 1074 与仓库已核编号一致）。
// 运行时再按 DisplayNameRaw 核一次，对不上就保留官方原武器（可失败的装饰）。
// 掉落口径：手里这把照官方尸体箱掉（官方只在主角死亡时才过滤 DontDropOnDeadInSlot，敌人身上的近战照样进箱），
// 和原来随机的那把同一个口径，所以只挑价位相当的件：近战 175–1062，猎枪 1703，狙击组长（精英）的 Mosin 7993
// 对官方 AK-103 6049；带钉棒球棍 3669 太贵不收。敌人版雪球枪 1462 带 DestroyOnLootBox，不进尸体箱。
// Mod 自己的武器（Mod = true）：群系武器草叉、信号枪、鱼叉枪、注射枪有蓝图经济，弹弓 500448 另有偶尔掉落
// （BestiaryDropRules.SlingshotChance）。敌人手里那一把创建后挂官方 DestroyOnLootBox（EnemyOutfitKit.EquipFixedWeapon），
// 尸体箱见到它直接销毁，绕不开工作台；模型没从 bestiary_gear 载入时不换（保留官方原武器，不拿克隆源的官方模型顶替）。
// 近战只配给全部底模都是 EnemyPreset_Scav_Melee 的家族（官方近战 AI）；枪只配给鸭形且不含近战底模的家族。
// 只收 prefab 上真带 ItemSetting_MeleeWeapon / ItemSetting_Gun 的件（2026-12-02 离线读 resources.assets）：
// 木棍 365 虽然在 Wiki 上标着近战，prefab 只有 StatCollection，拿在 AI 手里挥不出来，不收。
// ============================================================================

using System;

namespace BossRush
{
    internal struct BestiaryWeaponSpec
    {
        internal int TypeId;
        /// <summary>官方 DisplayNameRaw，运行时对照 prefab 核对。</summary>
        internal string OfficialKey;
        internal bool Melee;
        /// <summary>枪的兜底弹药：官方 AddBullet 没给到能装的弹时补这一种（近战为 0）。</summary>
        internal int Ammo;
        /// <summary>Mod 自己的武器：OfficialKey 是 Mod 本地化键；敌人那一把死后销毁，模型没载入不换。</summary>
        internal bool Mod;
    }

    internal static class BestiaryWeaponRules
    {
        internal const string MeleeBase = "EnemyPreset_Scav_Melee";

        // Mod 群系武器：群系下标同 BestiaryItemIds.BiomePrefixes（ls 2、fm 3、tg 4、jl 5）。克隆源与口径见 BestiaryItems.WeaponCloneSource：
        // 信号枪、注射枪克隆格力克 254（SMG → 595 S-普通弹），鱼叉枪克隆 SV98 782（SNP → 622 普通狙击弹），草叉克隆棒球棍 1074（近战）。
        internal static readonly int FlareGun = BestiaryItemIds.Gear(2, BestiaryItemIds.GearWeapon, false);
        internal static readonly int Pitchfork = BestiaryItemIds.Gear(3, BestiaryItemIds.GearWeapon, false);
        internal static readonly int HarpoonGun = BestiaryItemIds.Gear(4, BestiaryItemIds.GearWeapon, false);
        internal static readonly int InjectorGun = BestiaryItemIds.Gear(5, BestiaryItemIds.GearWeapon, false);
        /// <summary>弹弓：克隆官方劣质弓 357（ARR 口径，兜底 648 木矢）。</summary>
        internal const int Slingshot = BossRushItemIds.Slingshot;
        internal const string SlingshotKey = "BossRush_Bestiary_Slingshot";

        internal static readonly int[] Known = { 47, 98, 101, 343, 1074, 1510, 250, 781, 1462, FlareGun, Pitchfork, HarpoonGun, InjectorGun, Slingshot };

        internal static bool TryGet(int typeId, out BestiaryWeaponSpec spec)
        {
            spec = new BestiaryWeaponSpec { TypeId = typeId };
            if (typeId > 0 && (typeId == FlareGun || typeId == Pitchfork || typeId == HarpoonGun || typeId == InjectorGun))
            {
                spec.OfficialKey = BestiaryItemIds.NameKey(typeId);
                spec.Mod = true;
                spec.Melee = typeId == Pitchfork;
                spec.Ammo = typeId == HarpoonGun ? 622 : typeId == Pitchfork ? 0 : 595;
                return true;
            }
            if (typeId == Slingshot)
            {
                spec.OfficialKey = SlingshotKey;
                spec.Mod = true;
                spec.Ammo = 648;
                return true;
            }
            switch (typeId)
            {
                case 47: spec.OfficialKey = "Item_Wrench02"; spec.Melee = true; return true;       // 汽车扳手
                case 98: spec.OfficialKey = "Item_Shovel"; spec.Melee = true; return true;         // 铲子
                case 101: spec.OfficialKey = "Item_Wrench03"; spec.Melee = true; return true;      // 撬棍
                case 343: spec.OfficialKey = "Item_FishingRod"; spec.Melee = true; return true;    // 破旧鱼竿
                case 1074: spec.OfficialKey = "Item_bat"; spec.Melee = true; return true;          // 棒球棍
                case 1510: spec.OfficialKey = "Item_ElecStick"; spec.Melee = true; return true;    // 电棍
                case 250: spec.OfficialKey = "Item_Shot_MP155_Lv_2"; spec.Ammo = 631; return true; // MP-155 / 普通霰弹
                case 781: spec.OfficialKey = "Item_Sniper_Mosin_Normal"; spec.Ammo = 622; return true; // Mosin-Nagant / 普通狙击弹
                case 1462: spec.OfficialKey = "Item_EGun_SnowGun_Ice"; spec.Ammo = 1351; return true;  // 敌人版雪球枪 / 雪球（口径 Snow；1304 雪球子弹的口径是 Candy，装不进）
                default: return false;
            }
        }

        /// <summary>数据表校验：0 不检查；其余必须在白名单里，且底模和武器种类对得上。返回错误信息，合法返回 null。</summary>
        internal static string Validate(BestiaryFamily f)
        {
            if (f.Weapon == 0) return null;
            BestiaryWeaponSpec spec;
            if (f.Weapon < 0 || !TryGet(f.Weapon, out spec)) return "family 武器不在白名单: " + f.Id;
            foreach (string name in f.Bases)
            {
                if (spec.Melee && !string.Equals(name, MeleeBase, StringComparison.Ordinal)) return "family 近战武器需要全部是近战底模: " + f.Id;
                if (!spec.Melee && (!BestiaryCatalog.DuckBase(name) || string.Equals(name, MeleeBase, StringComparison.Ordinal)))
                    return "family 枪需要鸭形非近战底模: " + f.Id;
            }
            return null;
        }
    }
}
