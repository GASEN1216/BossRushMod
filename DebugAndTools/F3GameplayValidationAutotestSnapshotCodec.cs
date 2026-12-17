#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestSnapshotCodec.cs - 全自动实机验收的快照编解码（Dev 构建）
// ============================================================================
// 2026-12-17 联机版同步单机 2.8.1：F3GameplayValidationAutotestJudges.cs 合并后超出 1200 行预算，
// 把「快照编码」一区原样搬到同一 partial 的这个文件，行为逐字不变。纪律同判据文件：整份 #if BOSSRUSH_DEV、
// 不许引用 Unity（tests/fixtures/F3AutotestJudges 整份编译执行，往返不变形由 snapshot codec 一节核对）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BossRush
{
    internal static partial class F3AutotestJudges
    {
        #region 快照编码（崩溃恢复靠它往返不变形）

        internal const int SnapshotVersion = 2;

        internal static string EncodeSnapshot(F3AutotestSnapshotRecord snapshot)
        {
            var w = new BossRushJsonWriter();
            w.BeginObject().Int("version", SnapshotVersion).Str("runId", snapshot.RunId).Int("slot", snapshot.Slot).Bool("rawExists", snapshot.RawExists)
                .Str("raw", snapshot.Raw).Long("money", snapshot.Money).Str("language", snapshot.Language)
                .Bool("forceNight", snapshot.ForceNight).Num("timeScale", snapshot.TimeScale)
                .Bool("bufferCountsIncluded", snapshot.BufferCountsIncluded)
                .Bool("itemReceiptsIncluded", snapshot.ItemReceiptsIncluded).Str("asset", snapshot.Asset);
            if (snapshot.HasBestiary)
                w.Bool("hasBestiary", true).Str("bestiaryLedger", snapshot.BestiaryLedgerRaw ?? string.Empty)
                    .Str("bestiarySurge", snapshot.BestiarySurgeRaw ?? string.Empty);
            if (snapshot.BestiaryBaitLimit > 0) w.Int("bestiaryBaitLimit", snapshot.BestiaryBaitLimit);
            w.BeginArray("officialUnlocked");
            foreach (string key in snapshot.OfficialUnlocked) w.ItemStr(key);
            w.EndArray().BeginArray("items");
            foreach (KeyValuePair<int, int> pair in snapshot.Items)
                w.BeginObject().Int("typeId", pair.Key).Int("count", pair.Value).EndObject();
            w.EndArray().BeginArray("originals");
            foreach (F3AutotestItemReceipt item in snapshot.Originals)
                w.BeginObject().Str("token", item.Token).Str("source", item.Source).Int("position", item.Position)
                    .Bool("active", item.Active).Str("tree", item.TreeJson).Str("priorMarker", item.PriorMarkerJson).EndObject();
            return w.EndArray().EndObject().ToString();
        }

        /// <summary>版本不对、JSON 读不动时返回 null：调用方不拿它还原，也不拿当前状态覆盖它。</summary>
        internal static F3AutotestSnapshotRecord DecodeSnapshot(string json)
        {
            BossRushJsonValue root = BossRushJsonParser.ParseOrNull(json);
            int version;
            if (root == null || !root.TryGetInt("version", out version) || (version != 1 && version != SnapshotVersion)) return null;
            var snapshot = new F3AutotestSnapshotRecord
            {
                RunId = root.GetString("runId", string.Empty),
                Slot = root.GetInt("slot", -1),
                RawExists = root.GetBool("rawExists", false),
                Money = root.GetLong("money", 0L),
                Language = root.GetString("language", string.Empty),
                ForceNight = root.GetBool("forceNight", false),
                TimeScale = root.GetFloat("timeScale", 1f),
                BufferCountsIncluded = root.GetBool("bufferCountsIncluded", false),
                ItemReceiptsIncluded = version >= 2 && root.GetBool("itemReceiptsIncluded", false),
                Asset = root.GetString("asset", string.Empty),
                HasBestiary = root.GetBool("hasBestiary", false),
            };
            string raw;
            if (root.GetProperty("bestiaryBaitLimit") != null
                && (!snapshot.HasBestiary || string.IsNullOrEmpty(snapshot.RunId)
                    || !root.TryGetInt("bestiaryBaitLimit", out snapshot.BestiaryBaitLimit)
                    || snapshot.BestiaryBaitLimit < 0)) return null;
            snapshot.Raw = root.TryGetString("raw", out raw) ? raw : null;
            if (snapshot.HasBestiary)
            {
                if (!root.TryGetString("bestiaryLedger", out snapshot.BestiaryLedgerRaw)
                    || !root.TryGetString("bestiarySurge", out snapshot.BestiarySurgeRaw)) return null;
            }
            List<string> keys;
            if (root.TryGetStringList("officialUnlocked", out keys)) snapshot.OfficialUnlocked.AddRange(keys);
            List<BossRushJsonValue> items;
            if (root.TryGetArray("items", out items))
            {
                foreach (BossRushJsonValue item in items)
                {
                    int typeId, count;
                    if (item != null && item.TryGetInt("typeId", out typeId) && item.TryGetInt("count", out count)) snapshot.Items[typeId] = count;
                }
            }
            List<BossRushJsonValue> originals;
            if (snapshot.ItemReceiptsIncluded)
            {
                if (!root.TryGetArray("originals", out originals)) return null;
                var tokens = new HashSet<string>(StringComparer.Ordinal);
                foreach (BossRushJsonValue item in originals)
                {
                    if (item == null) return null;
                    var receipt = new F3AutotestItemReceipt { Token = item.GetString("token", null), Source = item.GetString("source", null),
                        Position = item.GetInt("position", -1), Active = item.GetBool("active", true), TreeJson = item.GetString("tree", null),
                        PriorMarkerJson = item.GetString("priorMarker", null) };
                    if (string.IsNullOrEmpty(receipt.Token) || !tokens.Add(receipt.Token) || receipt.Position < 0 || string.IsNullOrEmpty(receipt.TreeJson)
                        || (receipt.Source != "pack" && receipt.Source != "storage" && receipt.Source != "buffer")) return null;
                    snapshot.Originals.Add(receipt);
                }
            }
            return snapshot;
        }

        /// <summary>快照里的剧情：原文存在就按生产编解码读（读不动返回 null，不拿它还原）；原文不存在是新档，按默认值。</summary>
        internal static SkyIslandStoryData SnapshotStory(F3AutotestSnapshotRecord snapshot)
        {
            if (snapshot == null) return null;
            return snapshot.RawExists ? SkyIslandStoryCodec.Decode(snapshot.Raw) : SkyIslandStoryRules.CreateDefault();
        }

        #endregion
    }
}
#endif
