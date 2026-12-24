// ============================================================================
// StormStoryData.cs - 岚潮终局接力主线的存档 DTO 与编解码（BossRush_StormStory_v1）
// ============================================================================
// 纯 C#、零 Unity 依赖。schemaVersion = 1，SCHEMA+：
//   accepted / done：低 7 位位掩码（对应 590350–590356）；(accepted & done) != 0 视作坏档。
//   seenMilestones：低 3 位（bit 0 = 首岚使、bit 1 = 三岚使、bit 2 = 岚君）。
//   firstEnvoyDay / allEnvoysDay / lordDay：触发当天的日报期号（-1 = 未发生或读不到）。
// 缺键按默认全 0 / -1 读取；未知版本、越界位掩码或矛盾态整份拒收并建写屏障。
// ============================================================================

namespace BossRush
{
    internal sealed class StormStoryData
    {
        internal const string StorageKey = "BossRush_StormStory_v1";
        internal const int SchemaVersion = 1;
        internal const int QuestCount = 7;
        internal const int AllQuestMask = (1 << QuestCount) - 1;
        internal const int MilestoneFirstEnvoy = 1 << 0;
        internal const int MilestoneAllEnvoys = 1 << 1;
        internal const int MilestoneStormLord = 1 << 2;
        internal const int AllMilestoneMask = (1 << 3) - 1;

        internal int Accepted;
        internal int Done;
        internal int SeenMilestones;
        internal int FirstEnvoyDay = -1;
        internal int AllEnvoysDay = -1;
        internal int LordDay = -1;

        internal StormStoryData Clone()
        {
            return (StormStoryData)MemberwiseClone();
        }

        internal bool IsAccepted(int index) { return index >= 0 && index < QuestCount && (Accepted & (1 << index)) != 0; }
        internal bool IsDone(int index) { return index >= 0 && index < QuestCount && (Done & (1 << index)) != 0; }
    }

    internal static class StormStoryCodec
    {
        internal static int ReadSchemaVersion(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int version;
            return root != null && root.TryGetInt("schemaVersion", out version) ? version : -1;
        }

        internal static StormStoryData Decode(string raw)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(raw);
            int schema;
            if (root == null || !root.TryGetInt("schemaVersion", out schema) || schema != StormStoryData.SchemaVersion)
                return null;

            var d = new StormStoryData();
            if (!TryReadMasked(root, "accepted", StormStoryData.AllQuestMask, out d.Accepted)) return null;
            if (!TryReadMasked(root, "done", StormStoryData.AllQuestMask, out d.Done)) return null;
            if (!TryReadMasked(root, "seenMilestones", StormStoryData.AllMilestoneMask, out d.SeenMilestones)) return null;
            if (!TryReadDay(root, "firstEnvoyDay", out d.FirstEnvoyDay)) return null;
            if (!TryReadDay(root, "allEnvoysDay", out d.AllEnvoysDay)) return null;
            if (!TryReadDay(root, "lordDay", out d.LordDay)) return null;

            if ((d.Accepted & d.Done) != 0) return null;
            return d;
        }

        internal static string Encode(StormStoryData d)
        {
            if (d == null) return null;
            return new BossRushJsonWriter().BeginObject()
                .Int("schemaVersion", StormStoryData.SchemaVersion)
                .Int("accepted", d.Accepted)
                .Int("done", d.Done)
                .Int("seenMilestones", d.SeenMilestones)
                .Int("firstEnvoyDay", d.FirstEnvoyDay)
                .Int("allEnvoysDay", d.AllEnvoysDay)
                .Int("lordDay", d.LordDay)
                .EndObject().ToString();
        }

        private static bool TryReadMasked(BossRushJsonValue root, string name, int mask, out int value)
        {
            value = 0;
            if (root.GetProperty(name) == null) return true;
            return root.TryGetInt(name, out value) && value >= 0 && (value & ~mask) == 0;
        }

        private static bool TryReadDay(BossRushJsonValue root, string name, out int value)
        {
            value = -1;
            if (root.GetProperty(name) == null) return true;
            return root.TryGetInt(name, out value) && value >= -1;
        }
    }
}
