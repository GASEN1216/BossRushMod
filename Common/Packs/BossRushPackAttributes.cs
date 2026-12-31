// ============================================================================
// BossRushPackAttributes.cs - 工坊拆分包的包 id 常量与两个类型标签
// ============================================================================
// 内容包目录里的运行时模块与 Harmony 补丁类都带其中一个标签（PackManifestGuard 守卫）。
// 本文件零依赖：只编带标签的源码时（多数夹具）只要这一份，不必带上 BossRushPacks.cs。
// 判定与寻址见 BossRushPacks.cs。
// ============================================================================

using System;

namespace BossRush
{
    internal static class BossRushPackIds
    {
        internal const string Core = "core";
        internal const string Arena = "arena";
        internal const string Challenge = "challenge";
        internal const string Zombie = "zombie";
        internal const string Campaign = "campaign";
        internal const string Companions = "companions";
        internal const string DailyReport = "daily-report";
        internal const string WishFountain = "wish-fountain";
        internal const string PetNest = "pet-nest";
        internal const string Collectibles = "collectibles";
        internal const string FieldAdventures = "field-adventures";
        internal const string DeathWraith = "death-wraith";
        internal const string RaidTiers = "raid-tiers";
        internal const string Bestiary = "bestiary";
        internal const string SkyIsland = "sky-island";
        internal const string Tidegate = "tidegate";
        internal const string LastShift = "last-shift";
        internal const string Moonwatch = "moonwatch";
        internal const string Myriad = "myriad-rooms";
    }

    /// <summary>未生效包的模块不回调、补丁类不安装。只能写所在模块在 modules.json 里的包。</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    internal sealed class BossRushPackAttribute : Attribute
    {
        internal readonly string PackId;
        internal BossRushPackAttribute(string packId) { PackId = packId; }
    }

    /// <summary>放在内容包目录里、但任何布局都要运行的类型（物品行为、多包共用的框架），写明理由。</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    internal sealed class BossRushAlwaysOnAttribute : Attribute
    {
        internal readonly string Reason;
        internal BossRushAlwaysOnAttribute(string reason) { Reason = reason; }
    }
}
