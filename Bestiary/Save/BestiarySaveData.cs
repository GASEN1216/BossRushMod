// ============================================================================
// BestiarySaveData.cs - 百兽志两个存档键的字段表（P0 写下，codec 由 P1 写；计划第 7 节、13.1）
// ============================================================================
// 都是独立槽位 JSON（SCHEMA+）：BossRushSlotJsonStore + BossRushSaveCoordinatorEngine，schemaVersion = 1，未知 schema 只读不覆盖；
// 旧档没有这两个键时按下面的默认值（全空、世界阶段 0）。只有 P1 改 codec，别的包要加字段提给 P1，在这里补一行并写清默认值。
// JSON 字段名就是常量 Field* 的值；家族按家族 id、物品按 TypeID、Boss 按稳定 Boss id 存，不存显示名。
// 天数两种口径：巢穴主 / 稀有当天小计与岚潮翻转日用日报期号（BestiaryLedger.ReportDay，日报读「昨天」靠它对齐）；
// 地图版 Boss 专属掉落的「一天一次」用官方 GameClock 的天数（BestiaryLedger.CurrentDay）。-1 表示还没有过或读不到。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    /// <summary>BossRush_Bestiary_v1：图鉴统计与收集进度。</summary>
    internal sealed class BestiarySaveData
    {
        internal const string StorageKey = "BossRush_Bestiary_v1";
        internal const int SchemaVersion = 1;

        internal const string FieldKills = "kills";
        internal const string FieldStormKills = "stormKills";
        internal const string FieldFirstKills = "firstKills";
        internal const string FieldSeenDrops = "seenDrops";
        internal const string FieldBanners = "bannersIssued";
        internal const string FieldLairs = "discoveredLairs";
        internal const string FieldMaterials = "seenMaterials";
        internal const string FieldBlueprints = "recordedBlueprints";
        internal const string FieldTallyDay = "tallyDay";
        internal const string FieldTallyLair = "tallyLair";
        internal const string FieldTallyRare = "tallyRare";
        internal const string FieldPrevDay = "prevDay";
        internal const string FieldPrevLair = "prevLair";
        internal const string FieldPrevRare = "prevRare";
        internal const string FieldDescendantSlain = "descendantSlainInMap";
        internal const string FieldMapBossRewardDay = "mapBossRewardDay";
        internal const string FieldLairTokenPending = "lairTokenPending";
        internal const string FieldSeenCritters = "seenCritters";

        /// <summary>家族 id → 记上账的打倒只数（主角或伙伴打倒，或打中过后被补刀）（本体与岚染合计，旗帜门槛按它；计划 6.5 的击杀口径）。岚化巢穴主记在本体 id 下。</summary>
        internal readonly Dictionary<string, int> Kills = new Dictionary<string, int>();
        /// <summary>家族 id → 其中岚染 / 岚化的只数（页签分开显示用）。</summary>
        internal readonly Dictionary<string, int> StormKills = new Dictionary<string, int>();
        /// <summary>打倒过的家族 id；巢穴主的两个「第一次打倒」各记各的：本体记 id，岚化记 id + "_storm"（名册 2.4）。</summary>
        internal readonly HashSet<string> FirstKills = new HashSet<string>();
        /// <summary>家族 id → 见过它掉的物品 TypeID（页签「已见过的掉落」）。</summary>
        internal readonly Dictionary<string, List<int>> SeenDrops = new Dictionary<string, List<int>>();
        /// <summary>已经发过旗帜物品的家族 id（每面只发一次；点亮判定按 Kills 现算，不另存）。</summary>
        internal readonly HashSet<string> BannersIssued = new HashSet<string>();
        /// <summary>发现过的巢穴点 id（Bestiary.json 各群系 lairs 的 id，如 gz_lair_scrapyard；一个群系可有两处）：地图图钉用。</summary>
        internal readonly HashSet<string> DiscoveredLairs = new HashSet<string>();
        /// <summary>捡到过的百兽志材料 TypeID：配方在第一次捡到它要的任一种材料时解锁（名册 2.2）。</summary>
        internal readonly HashSet<int> SeenMaterials = new HashSet<int>();
        /// <summary>在工作台录入过的蓝图 TypeID（巢穴蓝图解锁本群系三条配方，岚化蓝图解锁三条岚染版配方）。不写官方配方存档键。</summary>
        internal readonly HashSet<int> RecordedBlueprints = new HashSet<int>();
        /// <summary>当天（日报期号）与当天的巢穴主 / 稀有小计；跨日时滚进 Prev*，日报头条读昨天那份（计划第 7 节「日报」）。</summary>
        internal int TallyDay = -1, TallyLair, TallyRare;
        internal int PrevDay = -1, PrevLair, PrevRare;
        /// <summary>在地图里打倒过龙裔遗族（焚天龙皇的前置，计划 6.11）。</summary>
        internal bool DescendantSlainInMap;
        /// <summary>稳定 Boss id → 上次成功发专属掉落的游戏日（四只地图版 Boss，含钓出来的冠军之影）；掷了没出不记（名册 3.4）。</summary>
        internal readonly Dictionary<string, int> MapBossRewardDay = new Dictionary<string, int>();
        /// <summary>巢穴信物用过、还没生效：下一趟正常出击的那张图，巢穴主必在家；生效后清掉（计划 6.2）。</summary>
        internal bool LairTokenPending;
        /// <summary>见过的小动物 id（P9，图鉴「小动物」栏；SCHEMA+，旧档没有这个字段时为空）。打倒的只数记在 Kills 里，与家族同一口径。</summary>
        internal readonly HashSet<string> SeenCritters = new HashSet<string>();
    }

    /// <summary>BossRush_StormSurge_v1：世界阶段。单独一个小键，StormSurgeIrreversibleGuard 只盯这一个 codec。</summary>
    internal sealed class StormSurgeSaveData
    {
        internal const string StorageKey = "BossRush_StormSurge_v1";
        internal const int SchemaVersion = 1;

        internal const string FieldStage = "worldStage";
        internal const string FieldFlipDay = "flipDay";
        internal const string FieldFlipScene = "flipScene";

        /// <summary>0 = 原样，1 = 岚潮外溢。只能从 0 写到 1，除 Dev 槽重置外没有写回 0 的路径（计划 6.1）。</summary>
        internal int WorldStage;
        /// <summary>翻转那天的日报期号（日报头条与 NPC 见闻读），没翻转或读不到期号时 -1。</summary>
        internal int FlipDay = -1;
        /// <summary>翻转发生的主场景 id（MultiSceneCore.MainSceneID），没翻转时 null。</summary>
        internal string FlipScene;
    }
}
