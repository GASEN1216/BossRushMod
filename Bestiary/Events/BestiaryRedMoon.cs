// ============================================================================
// BestiaryRedMoon.cs - 赤月夜与世界事件给别的包读的只读口子（P8；P9 读 Active / FamilyFor）
// ============================================================================
// 状态只由 BestiaryRaidEvents.cs（BestiaryRaid 的 partial）在这一趟开始、结束赤月夜时写；关出击与模块销毁时清。
// Active：这一刻赤月夜在不在（只存这一趟的内存，不写存档）。
// FamilyFor(biomeId)：这个群系的赤月夜家族 id（数据表里写死的，名册 1.4），没有返回 null。
//   第一次调用时按 BestiaryData.Catalog 建一张群系 → 家族的小表（一次分配），之后 O(1)、不分配。
// DropBiome：这一趟所在群系的物品群系下标（BestiaryItemIds.BiomePrefixes），没开出击为 -1；
//   斥候无人机全图共用一种（all_ 前缀没有群系），掉本地材料时按它取（BestiaryDrops.ContextFor）。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    internal static class BestiaryRedMoon
    {
        private static bool active;
        private static Dictionary<string, string> familyByBiome;

        /// <summary>这一刻赤月夜在不在（O(1)，不分配）。</summary>
        internal static bool Active { get { return active; } }

        /// <summary>这一趟所在群系的物品群系下标；没开出击为 -1。</summary>
        internal static int DropBiome { get; private set; } = -1;

        /// <summary>这个群系的赤月夜家族 id；没有返回 null（首次调用建表，之后 O(1)、不分配）。</summary>
        internal static string FamilyFor(string biomeId)
        {
            if (string.IsNullOrEmpty(biomeId)) return null;
            if (familyByBiome == null) familyByBiome = Build();
            string id;
            return familyByBiome.TryGetValue(biomeId, out id) ? id : null;
        }

        private static Dictionary<string, string> Build()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                BestiaryCatalogData catalog = BestiaryData.Catalog;
                foreach (BestiaryBiome b in catalog.Biomes)
                {
                    string id = BestiaryEventRules.RedMoonFamilyOf(catalog, b.Id);
                    if (id != null) map[b.Id] = id;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 赤月夜家族表建立失败: " + e.Message);
            }
            return map;
        }

        /// <summary>只由 BestiaryRaid（BestiaryRaidEvents.cs）在赤月夜开始 / 结束时调。</summary>
        internal static void SetActive(bool on) { active = on; }

        /// <summary>只由 BestiaryRaid 在开 / 关出击时调。</summary>
        internal static void SetDropBiome(int biome) { DropBiome = biome; }

        /// <summary>模块销毁（BestiaryRuntimeModule.OnDestroy）：清状态与家族表。</summary>
        internal static void ResetStaticCaches()
        {
            active = false;
            DropBiome = -1;
            familyByBiome = null;
        }
    }
}
