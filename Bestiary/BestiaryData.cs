// ============================================================================
// BestiaryData.cs - 百兽志数据表的读取入口与官方底模查找（Unity 侧）
// ============================================================================
// - 数据表：Assets/Data/Bestiary.json 经 JsonDataRegistry 读取（全仓唯一入口），失败退回 BestiaryCatalog.BuiltIn()。
// - 官方底模：按 preset 名到 GameplayDataSettings.CharacterRandomPresetData 的官方总表里找（静态列表，不扫场景），
//   每个名字只找一次；找不到记一条严重日志（正式构建也有），那个家族这一趟不参与。
//   2026-11-29 离线核过：普通狼 EnemyPreset_Animal_Wolf 与四种普通拾荒者都在总表的 156 条里。
// - 2026-11-30 改成环带刷怪后不再碰官方刷怪根，也不读任务：官方私有字段一个都不解析。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;

namespace BossRush
{
    internal static class BestiaryData
    {
        internal const string LogPrefix = "[Bestiary] ";

        private static BestiaryCatalogData catalog;
        private static readonly Dictionary<string, CharacterRandomPreset> officialPresets = new Dictionary<string, CharacterRandomPreset>(StringComparer.Ordinal);
        private static HashSet<string> familyBases;

        /// <summary>数据表读不到、改用兜底时为真（F3 状态里写出来）。</summary>
        internal static bool UsingFallback { get; private set; }

        internal static BestiaryCatalogData Catalog
        {
            get
            {
                if (catalog == null) catalog = Load();
                return catalog;
            }
        }

        /// <summary>按名字键（BossRush_Bestiary_&lt;家族&gt;）找家族；不是百兽志的键或目录没读到返回 null。遗种巢血脉与鸭王杯名单共用。</summary>
        internal static BestiaryFamily FamilyOfNameKey(string nameKey)
        {
            if (string.IsNullOrEmpty(nameKey) || !nameKey.StartsWith(BestiaryCatalog.NameKeyPrefix, StringComparison.Ordinal)) return null;
            BestiaryCatalogData data = Catalog;
            return data != null ? data.Family(nameKey.Substring(BestiaryCatalog.NameKeyPrefix.Length)) : null;
        }

        private static BestiaryCatalogData Load()
        {
            string json;
            string error;
            if (!JsonDataRegistry.TryReadDataFile(BestiaryCatalog.DataFile, out json)) json = null;
            BestiaryCatalogData data = BestiaryCatalog.LoadOrFallback(json, out error);
            UsingFallback = error != null;
            if (UsingFallback) ModBehaviour.CriticalLog("bestiary-data", LogPrefix + "[ERROR] 数据表读取失败，改用内置兜底：" + error);
            return data;
        }

        /// <summary>官方总表里按名字找 preset；找不到返回 null（每个名字只查一次，结果缓存到 ResetStaticCaches）。</summary>
        internal static CharacterRandomPreset OfficialPreset(string presetName)
        {
            if (string.IsNullOrEmpty(presetName)) return null;
            CharacterRandomPreset found;
            if (officialPresets.TryGetValue(presetName, out found)) return found;
            found = null;
            try
            {
                var data = GameplayDataSettings.CharacterRandomPresetData;
                if (data != null && data.presets != null)
                    foreach (CharacterRandomPreset preset in data.presets)
                        if (preset != null && string.Equals(preset.name, presetName, StringComparison.Ordinal)) { found = preset; break; }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "[WARNING] 官方 preset 总表读取失败: " + e.Message);
            }
            officialPresets[presetName] = found;
            if (found == null)
                ModBehaviour.CriticalLog("bestiary-base-" + presetName, LogPrefix + "[ERROR] 官方 preset 总表里没有底模 " + presetName + "，用它的家族不刷");
            return found;
        }

        /// <summary>这个官方 preset 是不是数据表里某个家族的底模（官方普通敌人）：BestiaryRoster 只收这种刷怪器的点位。</summary>
        internal static bool IsFamilyBase(string presetName)
        {
            if (string.IsNullOrEmpty(presetName)) return false;
            if (familyBases == null)
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (BestiaryFamily family in Catalog.Families)
                    foreach (string name in family.Bases) names.Add(name);
                familyBases = names;
            }
            return familyBases.Contains(presetName);
        }

        internal static void ResetStaticCaches()
        {
            catalog = null;
            familyBases = null;
            UsingFallback = false;
            officialPresets.Clear();
        }
    }
}
