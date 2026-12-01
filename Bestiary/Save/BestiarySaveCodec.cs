// ============================================================================
// BestiarySaveCodec.cs - 百兽志两个存档键的编解码（P1；纯函数、不引用 Unity，夹具 BestiaryRules 直接编它）
// ============================================================================
// 形态照 Integration/Codex/CodexCodec.cs：
//   - 写侧用共享写出器 BossRushJsonWriter，读侧用共享解析器 BossRushJsonParser，不另起第二套解析（§4.8）。
//   - 字段名就是 BestiarySaveData / StormSurgeSaveData 的 Field* 常量；字典与集合按序数排序写出，
//     同一份数据写出的字节恒定（共享存档层写完按整串回读核对）。
//   - 缺字段取 CreateDefault 的默认值：旧档、别的包还没写过的字段都按默认值读（SCHEMA+ 只加字段，schemaVersion 保持 1）。
//   - 字段在但类型不对、数值越界、键重复或超上限：整份返回 null，由 BossRushSlotJsonStore 进写屏障，只读不覆盖。
//     不认识的字段忽略。schemaVersion 读不到返回 -1，不是 1 的一律走写屏障（共享实现保证）。
//   - Encode 先过同一份 Validate：数据本身不合法（负数、超上限、空键）就不写，免得写出一份下次读不回来的档。
//   - CreateDefault 是默认值的唯一出处；Clone 给「复制 → 改 → Store」用，保证缓存引用换新（图鉴面板靠引用比较刷新）。
//   - 全程 no-throw。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>百兽志存档编解码。纯函数，无状态，全程 no-throw。</summary>
    internal static class BestiarySaveCodec
    {
        internal const string FieldSchemaVersion = "schemaVersion";

        /// <summary>家族 / Boss / 巢穴这类字符串键的上限（名册 89 面旗帜加小动物，留足余量）。</summary>
        internal const int MaxKeys = 1024;
        /// <summary>物品编号集合的上限。</summary>
        internal const int MaxIds = 4096;
        /// <summary>每个家族记下的「见过的掉落」上限。</summary>
        internal const int MaxDropsPerFamily = 64;
        /// <summary>单个键的长度上限。</summary>
        internal const int MaxKeyLength = 64;

        #region 默认值与复制

        /// <summary>新档默认值。默认值只在这里（与字段初值）给一处：全空、游戏日 -1。</summary>
        internal static BestiarySaveData CreateDefault()
        {
            return new BestiarySaveData();
        }

        /// <summary>世界阶段新档默认值：阶段 0、没翻转。</summary>
        internal static StormSurgeSaveData CreateDefaultSurge()
        {
            return new StormSurgeSaveData();
        }

        /// <summary>深拷贝。写入走「复制 → 改 → Store」，缓存里的旧引用不被原地改。</summary>
        internal static BestiarySaveData Clone(BestiarySaveData source)
        {
            BestiarySaveData copy = new BestiarySaveData();
            if (source == null) return copy;
            foreach (KeyValuePair<string, int> pair in source.Kills) copy.Kills[pair.Key] = pair.Value;
            foreach (KeyValuePair<string, int> pair in source.StormKills) copy.StormKills[pair.Key] = pair.Value;
            copy.FirstKills.UnionWith(source.FirstKills);
            foreach (KeyValuePair<string, List<int>> pair in source.SeenDrops)
                copy.SeenDrops[pair.Key] = pair.Value != null ? new List<int>(pair.Value) : new List<int>();
            copy.BannersIssued.UnionWith(source.BannersIssued);
            copy.DiscoveredLairs.UnionWith(source.DiscoveredLairs);
            copy.SeenCritters.UnionWith(source.SeenCritters);
            copy.SeenMaterials.UnionWith(source.SeenMaterials);
            copy.RecordedBlueprints.UnionWith(source.RecordedBlueprints);
            copy.TallyDay = source.TallyDay;
            copy.TallyLair = source.TallyLair;
            copy.TallyRare = source.TallyRare;
            copy.PrevDay = source.PrevDay;
            copy.PrevLair = source.PrevLair;
            copy.PrevRare = source.PrevRare;
            copy.DescendantSlainInMap = source.DescendantSlainInMap;
            foreach (KeyValuePair<string, int> pair in source.MapBossRewardDay) copy.MapBossRewardDay[pair.Key] = pair.Value;
            copy.LairTokenPending = source.LairTokenPending;
            return copy;
        }

        internal static StormSurgeSaveData CloneSurge(StormSurgeSaveData source)
        {
            StormSurgeSaveData copy = new StormSurgeSaveData();
            if (source == null) return copy;
            copy.WorldStage = source.WorldStage;
            copy.FlipDay = source.FlipDay;
            copy.FlipScene = source.FlipScene;
            return copy;
        }

        #endregion

        #region 校验（编码与解码共用）

        /// <summary>键合法：非空、不超长。</summary>
        internal static bool ValidKey(string key)
        {
            return !string.IsNullOrEmpty(key) && key.Length <= MaxKeyLength;
        }

        /// <summary>数据是否能原样写出、下次原样读回。不合法返回原因，合法返回 null。</summary>
        internal static string Validate(BestiarySaveData d)
        {
            if (d == null) return "null";
            string error = ValidateCounts(d.Kills, BestiarySaveData.FieldKills, 0)
                ?? ValidateCounts(d.StormKills, BestiarySaveData.FieldStormKills, 0)
                ?? ValidateCounts(d.MapBossRewardDay, BestiarySaveData.FieldMapBossRewardDay, 0)
                ?? ValidateKeys(d.FirstKills, BestiarySaveData.FieldFirstKills)
                ?? ValidateKeys(d.BannersIssued, BestiarySaveData.FieldBanners)
                ?? ValidateKeys(d.DiscoveredLairs, BestiarySaveData.FieldLairs)
                ?? ValidateKeys(d.SeenCritters, BestiarySaveData.FieldSeenCritters)
                ?? ValidateIds(d.SeenMaterials, BestiarySaveData.FieldMaterials)
                ?? ValidateIds(d.RecordedBlueprints, BestiarySaveData.FieldBlueprints);
            if (error != null) return error;
            if (d.SeenDrops.Count > MaxKeys) return BestiarySaveData.FieldSeenDrops + ":too_many";
            foreach (KeyValuePair<string, List<int>> pair in d.SeenDrops)
            {
                if (!ValidKey(pair.Key)) return BestiarySaveData.FieldSeenDrops + ":bad_key";
                List<int> drops = pair.Value;
                if (drops == null || drops.Count > MaxDropsPerFamily) return BestiarySaveData.FieldSeenDrops + ":bad_list";
                var seen = new HashSet<int>();
                for (int i = 0; i < drops.Count; i++)
                    if (drops[i] <= 0 || !seen.Add(drops[i])) return BestiarySaveData.FieldSeenDrops + ":bad_id";
            }
            if (d.TallyDay < -1 || d.PrevDay < -1) return "day_out_of_range";
            if (d.TallyLair < 0 || d.TallyRare < 0 || d.PrevLair < 0 || d.PrevRare < 0) return "tally_negative";
            return null;
        }

        internal static string Validate(StormSurgeSaveData s)
        {
            if (s == null) return "null";
            if (s.WorldStage != 0 && s.WorldStage != 1) return StormSurgeSaveData.FieldStage + ":out_of_range";
            if (s.FlipDay < -1) return StormSurgeSaveData.FieldFlipDay + ":out_of_range";
            // 阶段 0 就是没翻转过：带着翻转日或翻转场景说明档被改过。
            if (s.WorldStage == 0 && (s.FlipDay != -1 || s.FlipScene != null)) return "stage0_with_flip";
            if (s.FlipScene != null && (s.FlipScene.Length == 0 || s.FlipScene.Length > MaxKeyLength * 2)) return StormSurgeSaveData.FieldFlipScene + ":bad";
            return null;
        }

        private static string ValidateCounts(Dictionary<string, int> map, string field, int min)
        {
            if (map.Count > MaxKeys) return field + ":too_many";
            foreach (KeyValuePair<string, int> pair in map)
            {
                if (!ValidKey(pair.Key)) return field + ":bad_key";
                if (pair.Value < min) return field + ":negative";
            }
            return null;
        }

        private static string ValidateKeys(HashSet<string> set, string field)
        {
            if (set.Count > MaxKeys) return field + ":too_many";
            foreach (string key in set)
                if (!ValidKey(key)) return field + ":bad_key";
            return null;
        }

        private static string ValidateIds(HashSet<int> set, string field)
        {
            if (set.Count > MaxIds) return field + ":too_many";
            foreach (int id in set)
                if (id <= 0) return field + ":bad_id";
            return null;
        }

        #endregion

        #region 编码

        /// <summary>把百兽志统计编成 JSON。数据不合法或失败返回 null（共享存档层判 null 拒写，不进故障态）。</summary>
        internal static string Encode(BestiarySaveData d)
        {
            if (Validate(d) != null) return null;
            try
            {
                var w = new BossRushJsonWriter();
                w.BeginObject();
                w.Int(FieldSchemaVersion, BestiarySaveData.SchemaVersion);
                WriteCounts(w, BestiarySaveData.FieldKills, d.Kills);
                WriteCounts(w, BestiarySaveData.FieldStormKills, d.StormKills);
                WriteKeys(w, BestiarySaveData.FieldFirstKills, d.FirstKills);
                w.BeginObject(BestiarySaveData.FieldSeenDrops);
                foreach (string key in SortedKeys(d.SeenDrops.Keys))
                {
                    List<int> drops = new List<int>(d.SeenDrops[key]);
                    drops.Sort();
                    w.BeginArray(key);
                    for (int i = 0; i < drops.Count; i++) w.ItemInt(drops[i]);
                    w.EndArray();
                }
                w.EndObject();
                WriteKeys(w, BestiarySaveData.FieldBanners, d.BannersIssued);
                WriteKeys(w, BestiarySaveData.FieldLairs, d.DiscoveredLairs);
                WriteKeys(w, BestiarySaveData.FieldSeenCritters, d.SeenCritters);
                WriteIds(w, BestiarySaveData.FieldMaterials, d.SeenMaterials);
                WriteIds(w, BestiarySaveData.FieldBlueprints, d.RecordedBlueprints);
                w.Int(BestiarySaveData.FieldTallyDay, d.TallyDay);
                w.Int(BestiarySaveData.FieldTallyLair, d.TallyLair);
                w.Int(BestiarySaveData.FieldTallyRare, d.TallyRare);
                w.Int(BestiarySaveData.FieldPrevDay, d.PrevDay);
                w.Int(BestiarySaveData.FieldPrevLair, d.PrevLair);
                w.Int(BestiarySaveData.FieldPrevRare, d.PrevRare);
                w.Bool(BestiarySaveData.FieldDescendantSlain, d.DescendantSlainInMap);
                WriteCounts(w, BestiarySaveData.FieldMapBossRewardDay, d.MapBossRewardDay);
                w.Bool(BestiarySaveData.FieldLairTokenPending, d.LairTokenPending);
                w.EndObject();
                return w.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>把世界阶段编成 JSON。不合法或失败返回 null。</summary>
        internal static string EncodeSurge(StormSurgeSaveData s)
        {
            if (Validate(s) != null) return null;
            try
            {
                var w = new BossRushJsonWriter();
                w.BeginObject();
                w.Int(FieldSchemaVersion, StormSurgeSaveData.SchemaVersion);
                w.Int(StormSurgeSaveData.FieldStage, s.WorldStage);
                w.Int(StormSurgeSaveData.FieldFlipDay, s.FlipDay);
                w.Str(StormSurgeSaveData.FieldFlipScene, s.FlipScene);
                w.EndObject();
                return w.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static List<string> SortedKeys(IEnumerable<string> keys)
        {
            var list = new List<string>(keys);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private static void WriteCounts(BossRushJsonWriter w, string field, Dictionary<string, int> map)
        {
            w.BeginObject(field);
            foreach (string key in SortedKeys(map.Keys)) w.Int(key, map[key]);
            w.EndObject();
        }

        private static void WriteKeys(BossRushJsonWriter w, string field, HashSet<string> set)
        {
            w.BeginArray(field);
            foreach (string key in SortedKeys(set)) w.ItemStr(key);
            w.EndArray();
        }

        private static void WriteIds(BossRushJsonWriter w, string field, HashSet<int> set)
        {
            var list = new List<int>(set);
            list.Sort();
            w.BeginArray(field);
            for (int i = 0; i < list.Count; i++) w.ItemInt(list[i]);
            w.EndArray();
        }

        #endregion

        #region 解码

        /// <summary>读取 payload 的 schemaVersion。缺字段或读不动返回 -1（走写屏障，绝不覆盖）。两个键共用。</summary>
        internal static int ReadSchemaVersion(string json)
        {
            if (string.IsNullOrEmpty(json)) return -1;
            try
            {
                BossRushJsonValue root = BossRushJsonParser.ParseOrNull(json);
                int version;
                return root != null && root.Kind == BossRushJsonKind.Object && root.TryGetInt(FieldSchemaVersion, out version) ? version : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        /// <summary>解码百兽志统计。失败返回 null（持久层 fail-closed 走写屏障）。调用方先用 ReadSchemaVersion 校验版本。</summary>
        internal static BestiarySaveData Decode(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                BossRushJsonValue root = BossRushJsonParser.ParseOrNull(json);
                if (root == null || root.Kind != BossRushJsonKind.Object) return null;
                BestiarySaveData d = CreateDefault();
                if (!ReadCounts(root, BestiarySaveData.FieldKills, d.Kills)
                    || !ReadCounts(root, BestiarySaveData.FieldStormKills, d.StormKills)
                    || !ReadKeys(root, BestiarySaveData.FieldFirstKills, d.FirstKills)
                    || !ReadDrops(root, BestiarySaveData.FieldSeenDrops, d.SeenDrops)
                    || !ReadKeys(root, BestiarySaveData.FieldBanners, d.BannersIssued)
                    || !ReadKeys(root, BestiarySaveData.FieldLairs, d.DiscoveredLairs)
                    || !ReadKeys(root, BestiarySaveData.FieldSeenCritters, d.SeenCritters)
                    || !ReadIds(root, BestiarySaveData.FieldMaterials, d.SeenMaterials)
                    || !ReadIds(root, BestiarySaveData.FieldBlueprints, d.RecordedBlueprints)
                    || !ReadInt(root, BestiarySaveData.FieldTallyDay, ref d.TallyDay)
                    || !ReadInt(root, BestiarySaveData.FieldTallyLair, ref d.TallyLair)
                    || !ReadInt(root, BestiarySaveData.FieldTallyRare, ref d.TallyRare)
                    || !ReadInt(root, BestiarySaveData.FieldPrevDay, ref d.PrevDay)
                    || !ReadInt(root, BestiarySaveData.FieldPrevLair, ref d.PrevLair)
                    || !ReadInt(root, BestiarySaveData.FieldPrevRare, ref d.PrevRare)
                    || !ReadBool(root, BestiarySaveData.FieldDescendantSlain, ref d.DescendantSlainInMap)
                    || !ReadCounts(root, BestiarySaveData.FieldMapBossRewardDay, d.MapBossRewardDay)
                    || !ReadBool(root, BestiarySaveData.FieldLairTokenPending, ref d.LairTokenPending))
                    return null;
                return Validate(d) == null ? d : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>解码世界阶段。失败返回 null。</summary>
        internal static StormSurgeSaveData DecodeSurge(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                BossRushJsonValue root = BossRushJsonParser.ParseOrNull(json);
                if (root == null || root.Kind != BossRushJsonKind.Object) return null;
                StormSurgeSaveData s = CreateDefaultSurge();
                if (!ReadInt(root, StormSurgeSaveData.FieldStage, ref s.WorldStage)
                    || !ReadInt(root, StormSurgeSaveData.FieldFlipDay, ref s.FlipDay))
                    return null;
                BossRushJsonValue scene = Field(root, StormSurgeSaveData.FieldFlipScene);
                if (scene != null)
                {
                    if (scene.Kind == BossRushJsonKind.String) s.FlipScene = scene.StringValue;
                    else if (scene.Kind != BossRushJsonKind.Null) return null;
                }
                return Validate(s) == null ? s : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// 按名取字段节点，缺字段返回 null。语义同 BossRushJsonValue 的按名查找（第一个同名属性）；
        /// 百兽志目录不出现和反射同名的调用（BestiaryEcologyGuard C 项），所以在这里直接走 Properties。
        /// </summary>
        private static BossRushJsonValue Field(BossRushJsonValue root, string name)
        {
            List<BossRushJsonProperty> props = root != null && root.Kind == BossRushJsonKind.Object ? root.Properties : null;
            if (props == null || name == null) return null;
            for (int i = 0; i < props.Count; i++)
            {
                BossRushJsonProperty prop = props[i];
                if (prop != null && string.Equals(prop.Name, name, StringComparison.Ordinal)) return prop.Value;
            }
            return null;
        }

        /// <summary>整数字段：没有就保留默认值；有但不是整数或越界就判坏档。</summary>
        private static bool ReadInt(BossRushJsonValue root, string field, ref int value)
        {
            if (Field(root, field) == null) return true;
            int read;
            if (!root.TryGetInt(field, out read)) return false;
            value = read;
            return true;
        }

        private static bool ReadBool(BossRushJsonValue root, string field, ref bool value)
        {
            if (Field(root, field) == null) return true;
            bool read;
            if (!root.TryGetBool(field, out read)) return false;
            value = read;
            return true;
        }

        private static bool ReadInt(BossRushJsonValue node, out int value)
        {
            value = 0;
            if (node == null || node.Kind != BossRushJsonKind.Integer) return false;
            if (node.IntegerValue > int.MaxValue || node.IntegerValue < int.MinValue) return false;
            value = (int)node.IntegerValue;
            return true;
        }

        /// <summary>{"键": 整数} 对象：键不合法或重复、值不是整数都判坏档（值的下限由 Validate 统一核）。</summary>
        private static bool ReadCounts(BossRushJsonValue root, string field, Dictionary<string, int> into)
        {
            BossRushJsonValue node = Field(root, field);
            if (node == null) return true;
            if (node.Kind != BossRushJsonKind.Object) return false;
            if (node.Properties == null) return true;
            if (node.Properties.Count > MaxKeys) return false;
            for (int i = 0; i < node.Properties.Count; i++)
            {
                BossRushJsonProperty p = node.Properties[i];
                int value;
                if (p == null || !ValidKey(p.Name) || into.ContainsKey(p.Name) || !ReadInt(p.Value, out value)) return false;
                into[p.Name] = value;
            }
            return true;
        }

        /// <summary>字符串数组：元素不是字符串、不合法或重复都判坏档。</summary>
        private static bool ReadKeys(BossRushJsonValue root, string field, HashSet<string> into)
        {
            BossRushJsonValue node = Field(root, field);
            if (node == null) return true;
            if (node.Kind != BossRushJsonKind.Array) return false;
            if (node.Items == null) return true;
            if (node.Items.Count > MaxKeys) return false;
            for (int i = 0; i < node.Items.Count; i++)
            {
                BossRushJsonValue item = node.Items[i];
                if (item == null || item.Kind != BossRushJsonKind.String || !ValidKey(item.StringValue) || !into.Add(item.StringValue)) return false;
            }
            return true;
        }

        /// <summary>整数数组：元素不是正整数或重复都判坏档。</summary>
        private static bool ReadIds(BossRushJsonValue root, string field, HashSet<int> into)
        {
            BossRushJsonValue node = Field(root, field);
            if (node == null) return true;
            if (node.Kind != BossRushJsonKind.Array) return false;
            if (node.Items == null) return true;
            if (node.Items.Count > MaxIds) return false;
            for (int i = 0; i < node.Items.Count; i++)
            {
                int id;
                if (!ReadInt(node.Items[i], out id) || id <= 0 || !into.Add(id)) return false;
            }
            return true;
        }

        private static bool ReadDrops(BossRushJsonValue root, string field, Dictionary<string, List<int>> into)
        {
            BossRushJsonValue node = Field(root, field);
            if (node == null) return true;
            if (node.Kind != BossRushJsonKind.Object) return false;
            if (node.Properties == null) return true;
            if (node.Properties.Count > MaxKeys) return false;
            for (int i = 0; i < node.Properties.Count; i++)
            {
                BossRushJsonProperty p = node.Properties[i];
                if (p == null || !ValidKey(p.Name) || into.ContainsKey(p.Name) || p.Value == null || p.Value.Kind != BossRushJsonKind.Array) return false;
                List<BossRushJsonValue> items = p.Value.Items ?? new List<BossRushJsonValue>();
                if (items.Count > MaxDropsPerFamily) return false;
                var drops = new List<int>(items.Count);
                for (int j = 0; j < items.Count; j++)
                {
                    int id;
                    if (!ReadInt(items[j], out id) || id <= 0 || drops.Contains(id)) return false;
                    drops.Add(id);
                }
                into[p.Name] = drops;
            }
            return true;
        }

        #endregion
    }
}
