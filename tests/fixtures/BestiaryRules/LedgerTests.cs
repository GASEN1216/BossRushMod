using System;
using System.Collections.Generic;
using System.Linq;
using BossRush;

// P1 存档与页签：两个存档键的编解码、旧档默认值、未知 / 坏档只读、记账规则、世界阶段只进不退、页签文案覆盖。
// 全部直接编生产文件 Bestiary/Save/BestiarySaveCodec.cs、BestiaryLedgerRules.cs、BestiarySaveData.cs 与
// Integration/Codex/CodexBestiaryText.cs；每条拒收都配一条刚好通过的边界（反向样本）。
internal static partial class Program
{
    private static void LedgerTests()
    {
        LedgerRoundTrip();
        LedgerCanonicalBytes();
        LedgerOldSaveDefaults();
        LedgerUnknownSchemaReadOnly();
        LedgerCorruptPayloadsRejected();
        LedgerEncodeRefusesInvalid();
        LedgerKillRules();
        LedgerDayTally();
        LedgerSideRecords();
        LedgerCaps();
        SurgeCodecAndMonotonic();
        LedgerRandomRoundTrip();
        BestiaryTabText();
    }

    // ---------------- 样本 ----------------

    private static BestiarySaveData SampleLedger()
    {
        var d = BestiarySaveCodec.CreateDefault();
        d.Kills["gz_grass_pup"] = 12;
        d.Kills["sz_rod_duck"] = 3;
        d.StormKills["sz_rod_duck"] = 1;
        d.FirstKills.Add("gz_grass_pup");
        d.FirstKills.Add("sz_rod_duck");
        d.FirstKills.Add("sz_rod_duck_storm");
        d.SeenDrops["gz_grass_pup"] = new List<int> { 500300, 1001 };
        d.BannersIssued.Add("gz_grass_pup");
        d.DiscoveredLairs.Add("gz_lair");
        d.SeenMaterials.Add(500301);
        d.SeenMaterials.Add(500233);
        d.RecordedBlueprints.Add(500400);
        d.TallyDay = 7; d.TallyLair = 1; d.TallyRare = 2;
        d.PrevDay = 6; d.PrevLair = 0; d.PrevRare = 1;
        d.DescendantSlainInMap = true;
        d.MapBossRewardDay["dragon_descendant"] = 7;
        d.LairTokenPending = true;
        d.SeenCritters.Add("gz_critter_hare");
        d.SeenCritters.Add("fm_critter_crownworm");
        return d;
    }

    private static bool SameLedger(BestiarySaveData a, BestiarySaveData b)
    {
        if (a == null || b == null) return false;
        return SameMap(a.Kills, b.Kills) && SameMap(a.StormKills, b.StormKills) && SameMap(a.MapBossRewardDay, b.MapBossRewardDay)
            && a.FirstKills.SetEquals(b.FirstKills) && a.BannersIssued.SetEquals(b.BannersIssued) && a.DiscoveredLairs.SetEquals(b.DiscoveredLairs)
            && a.SeenMaterials.SetEquals(b.SeenMaterials) && a.RecordedBlueprints.SetEquals(b.RecordedBlueprints)
            && a.SeenCritters.SetEquals(b.SeenCritters)
            && a.SeenDrops.Count == b.SeenDrops.Count
            && a.SeenDrops.All(p => b.SeenDrops.ContainsKey(p.Key) && new HashSet<int>(p.Value).SetEquals(b.SeenDrops[p.Key]) && p.Value.Count == b.SeenDrops[p.Key].Count)
            && a.TallyDay == b.TallyDay && a.TallyLair == b.TallyLair && a.TallyRare == b.TallyRare
            && a.PrevDay == b.PrevDay && a.PrevLair == b.PrevLair && a.PrevRare == b.PrevRare
            && a.DescendantSlainInMap == b.DescendantSlainInMap && a.LairTokenPending == b.LairTokenPending;
    }

    private static bool SameMap(Dictionary<string, int> a, Dictionary<string, int> b)
    {
        return a.Count == b.Count && a.All(p => b.ContainsKey(p.Key) && b[p.Key] == p.Value);
    }

    private static bool IsDefaultLedger(BestiarySaveData d)
    {
        return d != null && SameLedger(d, BestiarySaveCodec.CreateDefault()) && d.TallyDay == -1 && d.PrevDay == -1;
    }

    // ---------------- 编解码 ----------------

    private static void LedgerRoundTrip()
    {
        BestiarySaveData sample = SampleLedger();
        string json = BestiarySaveCodec.Encode(sample);
        Check(json != null, "样本能编码");
        Check(BestiarySaveCodec.ReadSchemaVersion(json) == BestiarySaveData.SchemaVersion, "编码带 schemaVersion=1");
        BestiarySaveData back = BestiarySaveCodec.Decode(json);
        Check(SameLedger(sample, back), "编码 → 解码 逐字段一致");
        Check(BestiarySaveCodec.Encode(back) == json, "解码后再编码字节一致（共享存档层按整串回读核对）");
        // 每个字段常量都真的写进了 JSON（新加字段忘了编码会在这里红）
        foreach (string field in new[]
        {
            BestiarySaveData.FieldKills, BestiarySaveData.FieldStormKills, BestiarySaveData.FieldFirstKills, BestiarySaveData.FieldSeenDrops,
            BestiarySaveData.FieldBanners, BestiarySaveData.FieldLairs, BestiarySaveData.FieldMaterials, BestiarySaveData.FieldBlueprints,
            BestiarySaveData.FieldTallyDay, BestiarySaveData.FieldTallyLair, BestiarySaveData.FieldTallyRare, BestiarySaveData.FieldPrevDay,
            BestiarySaveData.FieldPrevLair, BestiarySaveData.FieldPrevRare, BestiarySaveData.FieldDescendantSlain,
            BestiarySaveData.FieldMapBossRewardDay, BestiarySaveData.FieldLairTokenPending, BestiarySaveData.FieldSeenCritters,
        })
            Check(json.Contains("\"" + field + "\":"), "字段写进了 JSON: " + field);
        // Clone 是深拷贝：改副本不动原件
        BestiarySaveData clone = BestiarySaveCodec.Clone(sample);
        Check(SameLedger(sample, clone) && !ReferenceEquals(clone, sample), "Clone 逐字段一致且是新引用");
        clone.Kills["gz_grass_pup"] = 99;
        clone.SeenDrops["gz_grass_pup"].Add(7);
        clone.FirstKills.Add("x");
        Check(sample.Kills["gz_grass_pup"] == 12 && sample.SeenDrops["gz_grass_pup"].Count == 2 && !sample.FirstKills.Contains("x"), "改副本不动原件");
        Check(BestiarySaveCodec.Encode(BestiarySaveCodec.CreateDefault()) != null, "默认值能编码");
    }

    private static void LedgerCanonicalBytes()
    {
        var a = BestiarySaveCodec.CreateDefault();
        var b = BestiarySaveCodec.CreateDefault();
        string[] keys = { "zz", "aa", "mm", "Ab", "ab" };
        for (int i = 0; i < keys.Length; i++) { a.Kills[keys[i]] = i + 1; a.FirstKills.Add(keys[i]); }
        for (int i = keys.Length - 1; i >= 0; i--) { b.Kills[keys[i]] = i + 1; b.FirstKills.Add(keys[i]); }
        a.SeenDrops["k"] = new List<int> { 3, 1, 2 };
        b.SeenDrops["k"] = new List<int> { 2, 3, 1 };
        foreach (int id in new[] { 9, 4, 7 }) a.SeenMaterials.Add(id);
        foreach (int id in new[] { 7, 9, 4 }) b.SeenMaterials.Add(id);
        Check(BestiarySaveCodec.Encode(a) == BestiarySaveCodec.Encode(b), "插入顺序不同，编码字节相同（键按序数排序）");
        Check(BestiarySaveCodec.Encode(a).Contains("\"Ab\":5,\"aa\":2,\"ab\":5") || BestiarySaveCodec.Encode(a).IndexOf("\"Ab\"", StringComparison.Ordinal) < BestiarySaveCodec.Encode(a).IndexOf("\"aa\"", StringComparison.Ordinal),
            "序数排序：大写在前");
    }

    private static void LedgerOldSaveDefaults()
    {
        BestiarySaveData empty = BestiarySaveCodec.Decode("{\"schemaVersion\":1}");
        Check(IsDefaultLedger(empty), "只有 schemaVersion 的档按默认值读（全空、游戏日 -1）");
        BestiarySaveData partial = BestiarySaveCodec.Decode("{\"schemaVersion\":1,\"kills\":{\"gz_grass_pup\":4},\"firstKills\":[\"gz_grass_pup\"]}");
        Check(partial != null && partial.Kills["gz_grass_pup"] == 4 && partial.FirstKills.Contains("gz_grass_pup"), "旧档有的字段照读");
        Check(partial.TallyDay == -1 && partial.PrevDay == -1 && partial.StormKills.Count == 0 && !partial.LairTokenPending
            && partial.MapBossRewardDay.Count == 0 && !partial.DescendantSlainInMap, "旧档没有的字段（后加的三项）取默认值");
        BestiarySaveData extra = BestiarySaveCodec.Decode("{\"schemaVersion\":1,\"futureField\":{\"x\":[1,2]},\"kills\":{}}");
        Check(IsDefaultLedger(extra), "不认识的字段忽略，不判坏档");
        Check(BestiarySaveCodec.Decode("{\"schemaVersion\":1,\"kills\":{},\"stormKills\":{},\"firstKills\":[],\"seenDrops\":{}}") != null, "空对象空数组照读");
        // 空存档值（Load 出空串）不是合法档
        Check(BestiarySaveCodec.Decode("") == null && BestiarySaveCodec.Decode(null) == null, "空串与 null 解不出");
    }

    private static void LedgerUnknownSchemaReadOnly()
    {
        // 共享存档层：ReadSchemaVersion != SchemaVersion 进写屏障、只读不覆盖。这里核两侧的判据都按这个分得开。
        Check(BestiarySaveCodec.ReadSchemaVersion("{\"schemaVersion\":1}") == 1, "版本 1 读出 1（边界：可写）");
        Check(BestiarySaveCodec.ReadSchemaVersion("{\"schemaVersion\":2,\"kills\":{}}") == 2, "更高版本原样读出，交给写屏障");
        Check(BestiarySaveCodec.ReadSchemaVersion("{\"schemaVersion\":0}") == 0, "更低版本原样读出，交给写屏障");
        Check(BestiarySaveCodec.ReadSchemaVersion("{\"kills\":{}}") == -1, "没有 schemaVersion 读成 -1");
        Check(BestiarySaveCodec.ReadSchemaVersion("{\"schemaVersion\":\"1\"}") == -1, "schemaVersion 是字符串读成 -1");
        Check(BestiarySaveCodec.ReadSchemaVersion("not json") == -1 && BestiarySaveCodec.ReadSchemaVersion("[1]") == -1
            && BestiarySaveCodec.ReadSchemaVersion("") == -1, "坏 JSON / 不是对象读成 -1");
        Check(BestiarySaveCodec.ReadSchemaVersion("{\"schemaVersion\":99999999999}") == -1, "超出 int 的版本读成 -1");
        // 模拟共享存档层的读取决定：版本不对或解不出 → 写屏障（不覆盖）；可写的那一份必须原样读回。
        Check(LoadDecision("{\"schemaVersion\":2,\"kills\":{\"a\":1}}") == "barrier", "未知 schema 只读");
        Check(LoadDecision("{\"schemaVersion\":1,\"kills\":{\"a\":-1}}") == "barrier", "坏数据只读");
        Check(LoadDecision("{\"schemaVersion\":1,\"kills\":{\"a\":1}}") == "ok", "合法档可写（反向样本）");
        Check(LoadDecision(null) == "default", "没有这个键：新档默认值");
        Check(SurgeLoadDecision("{\"schemaVersion\":3,\"worldStage\":1}") == "barrier", "世界阶段未知 schema 只读");
        Check(SurgeLoadDecision("{\"schemaVersion\":1,\"worldStage\":1,\"flipDay\":4,\"flipScene\":\"Level_StormZone_Main\"}") == "ok", "世界阶段合法档可写");
    }

    /// <summary>BossRushSlotJsonStore.LoadOrInitCore 的读取分支（键不存在 → 默认；版本不等 → 屏障；解不出 → 屏障）。</summary>
    private static string LoadDecision(string raw)
    {
        if (raw == null) return "default";
        if (BestiarySaveCodec.ReadSchemaVersion(raw) != BestiarySaveData.SchemaVersion) return "barrier";
        return BestiarySaveCodec.Decode(raw) == null ? "barrier" : "ok";
    }

    private static string SurgeLoadDecision(string raw)
    {
        if (raw == null) return "default";
        if (BestiarySaveCodec.ReadSchemaVersion(raw) != StormSurgeSaveData.SchemaVersion) return "barrier";
        return BestiarySaveCodec.DecodeSurge(raw) == null ? "barrier" : "ok";
    }

    private static void LedgerCorruptPayloadsRejected()
    {
        string head = "{\"schemaVersion\":1,";
        // 每对：坏样本必须解不出；紧挨着的好样本必须解得出（边界）
        var pairs = new[]
        {
            new[] { "\"kills\":{\"a\":-1}}", "\"kills\":{\"a\":0}}" },
            new[] { "\"kills\":{\"a\":\"3\"}}", "\"kills\":{\"a\":3}}" },
            new[] { "\"kills\":{\"a\":1.5}}", "\"kills\":{\"a\":1}}" },
            new[] { "\"kills\":{\"a\":2147483648}}", "\"kills\":{\"a\":2147483647}}" },
            new[] { "\"kills\":{\"a\":1,\"a\":2}}", "\"kills\":{\"a\":1,\"b\":2}}" },
            new[] { "\"kills\":{\"\":1}}", "\"kills\":{\"x\":1}}" },
            new[] { "\"kills\":{\"" + new string('k', BestiarySaveCodec.MaxKeyLength + 1) + "\":1}}", "\"kills\":{\"" + new string('k', BestiarySaveCodec.MaxKeyLength) + "\":1}}" },
            new[] { "\"kills\":[1]}", "\"kills\":{}}" },
            new[] { "\"stormKills\":{\"a\":-2}}", "\"stormKills\":{\"a\":2}}" },
            new[] { "\"firstKills\":[\"a\",\"a\"]}", "\"firstKills\":[\"a\",\"b\"]}" },
            new[] { "\"firstKills\":[1]}", "\"firstKills\":[\"1\"]}" },
            new[] { "\"firstKills\":[\"\"]}", "\"firstKills\":[\"a\"]}" },
            new[] { "\"firstKills\":{}}", "\"firstKills\":[]}" },
            new[] { "\"seenDrops\":{\"a\":[1,1]}}", "\"seenDrops\":{\"a\":[1,2]}}" },
            new[] { "\"seenDrops\":{\"a\":[0]}}", "\"seenDrops\":{\"a\":[1]}}" },
            new[] { "\"seenDrops\":{\"a\":5}}", "\"seenDrops\":{\"a\":[5]}}" },
            new[] { "\"seenDrops\":{\"a\":[" + string.Join(",", Enumerable.Range(1, BestiarySaveCodec.MaxDropsPerFamily + 1)) + "]}}",
                    "\"seenDrops\":{\"a\":[" + string.Join(",", Enumerable.Range(1, BestiarySaveCodec.MaxDropsPerFamily)) + "]}}" },
            new[] { "\"seenMaterials\":[-3]}", "\"seenMaterials\":[3]}" },
            new[] { "\"seenMaterials\":[3,3]}", "\"seenMaterials\":[3,4]}" },
            new[] { "\"recordedBlueprints\":[\"500400\"]}", "\"recordedBlueprints\":[500400]}" },
            new[] { "\"bannersIssued\":[null]}", "\"bannersIssued\":[\"a\"]}" },
            new[] { "\"discoveredLairs\":[\"a\",\"a\"]}", "\"discoveredLairs\":[\"a\"]}" },
            new[] { "\"tallyDay\":-2}", "\"tallyDay\":-1}" },
            new[] { "\"prevDay\":-2}", "\"prevDay\":0}" },
            new[] { "\"tallyLair\":-1}", "\"tallyLair\":0}" },
            new[] { "\"prevRare\":-1}", "\"prevRare\":0}" },
            new[] { "\"tallyDay\":\"3\"}", "\"tallyDay\":3}" },
            new[] { "\"descendantSlainInMap\":1}", "\"descendantSlainInMap\":true}" },
            new[] { "\"lairTokenPending\":\"true\"}", "\"lairTokenPending\":false}" },
            new[] { "\"mapBossRewardDay\":{\"b\":-1}}", "\"mapBossRewardDay\":{\"b\":0}}" },
        };
        foreach (string[] pair in pairs)
        {
            Check(BestiarySaveCodec.Decode(head + pair[0]) == null, "坏档解不出: " + pair[0].Substring(0, Math.Min(60, pair[0].Length)));
            Check(BestiarySaveCodec.Decode(head + pair[1]) != null, "边界照读: " + pair[1].Substring(0, Math.Min(60, pair[1].Length)));
        }
        string tooMany = "{\"schemaVersion\":1,\"kills\":{" + string.Join(",", Enumerable.Range(0, BestiarySaveCodec.MaxKeys + 1).Select(i => "\"k" + i + "\":1")) + "}}";
        string atCap = "{\"schemaVersion\":1,\"kills\":{" + string.Join(",", Enumerable.Range(0, BestiarySaveCodec.MaxKeys).Select(i => "\"k" + i + "\":1")) + "}}";
        Check(BestiarySaveCodec.Decode(tooMany) == null && BestiarySaveCodec.Decode(atCap) != null, "键数超上限解不出、正好上限照读");
        Check(BestiarySaveCodec.Decode("{\"schemaVersion\":1,\"kills\":{\"a\":1}") == null, "截断的 JSON 解不出");
        Check(BestiarySaveCodec.Decode("[]") == null && BestiarySaveCodec.Decode("\"x\"") == null, "不是对象解不出");
    }

    private static void LedgerEncodeRefusesInvalid()
    {
        // 编码前过同一份校验：写出去的档下次一定读得回来
        var bad = BestiarySaveCodec.CreateDefault();
        bad.Kills["a"] = -1;
        Check(BestiarySaveCodec.Encode(bad) == null, "负击杀数拒写");
        bad.Kills["a"] = 0;
        Check(BestiarySaveCodec.Encode(bad) != null, "0 照写（边界）");
        bad.SeenDrops["a"] = new List<int> { 4, 4 };
        Check(BestiarySaveCodec.Encode(bad) == null, "掉落重复拒写");
        bad.SeenDrops["a"] = null;
        Check(BestiarySaveCodec.Encode(bad) == null, "掉落表为 null 拒写");
        bad.SeenDrops.Clear();
        bad.FirstKills.Add("");
        Check(BestiarySaveCodec.Encode(bad) == null, "空键拒写");
        bad.FirstKills.Clear();
        bad.TallyDay = -5;
        Check(BestiarySaveCodec.Encode(bad) == null, "游戏日越界拒写");
        bad.TallyDay = -1;
        bad.RecordedBlueprints.Add(0);
        Check(BestiarySaveCodec.Encode(bad) == null, "物品编号 0 拒写");
        Check(BestiarySaveCodec.Encode(null) == null, "null 拒写");
    }

    // ---------------- 记账 ----------------

    private static void LedgerKillRules()
    {
        var d = BestiarySaveCodec.CreateDefault();
        Check(BestiaryLedgerRules.RecordKill(d, "gz_grass_pup", false, BestiarySlot.Common, 3), "记一只本体");
        Check(d.Kills["gz_grass_pup"] == 1 && !d.StormKills.ContainsKey("gz_grass_pup"), "本体 +1，岚染不动");
        Check(d.FirstKills.Contains("gz_grass_pup") && !d.FirstKills.Contains("gz_grass_pup_storm"), "本体的「第一次打倒」");
        Check(BestiaryLedgerRules.RecordKill(d, "gz_grass_pup", true, BestiarySlot.Common, 3), "记一只岚染");
        Check(d.Kills["gz_grass_pup"] == 2 && d.StormKills["gz_grass_pup"] == 1, "岚染合计进本体、另记一笔");
        Check(d.FirstKills.Contains("gz_grass_pup_storm"), "岚染的「第一次打倒」另记");
        Check(BestiaryLedgerRules.Kills(d, "gz_grass_pup") == 2 && BestiaryLedgerRules.StormKills(d, "gz_grass_pup") == 1
            && BestiaryLedgerRules.Kills(d, "nope") == 0 && BestiaryLedgerRules.Kills(null, "x") == 0, "读数");
        Check(d.TallyLair == 0 && d.TallyRare == 0 && d.TallyDay == -1, "普通家族不进当天小计");
        Check(!BestiaryLedgerRules.RecordKill(d, "", false, BestiarySlot.Common, 3) && !BestiaryLedgerRules.RecordKill(d, null, false, BestiarySlot.Common, 3)
            && !BestiaryLedgerRules.RecordKill(null, "a", false, BestiarySlot.Common, 3), "空家族 / 空数据不记");
        string longest = new string('f', BestiarySaveCodec.MaxKeyLength - BestiaryLedgerRules.StormSuffix.Length);
        Check(BestiaryLedgerRules.RecordKill(d, longest, true, BestiarySlot.Common, 3), "加后缀后正好上限的家族 id 照记（边界）");
        Check(!BestiaryLedgerRules.RecordKill(d, longest + "x", true, BestiarySlot.Common, 3), "加后缀超长的岚染不记（否则写出读不回的档）");
        Check(BestiarySaveCodec.Encode(d) != null, "记过之后仍能编码");
        d.Kills["sat"] = int.MaxValue;
        Check(BestiaryLedgerRules.RecordKill(d, "sat", false, BestiarySlot.Common, 3) && d.Kills["sat"] == int.MaxValue, "到 int 上限不回绕成负数");
    }

    private static void LedgerDayTally()
    {
        var d = BestiarySaveCodec.CreateDefault();
        BestiaryLedgerRules.RecordKill(d, "lair", false, BestiarySlot.Lair, 5);
        BestiaryLedgerRules.RecordKill(d, "rare", false, BestiarySlot.Rare, 5);
        BestiaryLedgerRules.RecordKill(d, "rare", true, BestiarySlot.Rare, 5);
        Check(d.TallyDay == 5 && d.TallyLair == 1 && d.TallyRare == 2 && d.PrevDay == -1, "当天小计：巢穴主 1、稀有 2（岚染也算）");
        BestiaryLedgerRules.RecordKill(d, "elite", false, BestiarySlot.Elite, 5);
        Check(d.TallyLair == 1 && d.TallyRare == 2, "精英不进小计");
        BestiaryLedgerRules.RecordKill(d, "lair", false, BestiarySlot.Lair, -1);
        Check(d.TallyDay == 5 && d.TallyLair == 1, "读不到游戏日不动小计（击杀照记）");
        Check(d.Kills["lair"] == 2, "读不到游戏日击杀照记");
        int lair, rare;
        BestiaryLedgerRules.YesterdayTally(d, 6, out lair, out rare);
        Check(lair == 1 && rare == 2, "第二天还没打：昨天的小计挂在当天格子里，照读");
        BestiaryLedgerRules.RecordKill(d, "rare", false, BestiarySlot.Rare, 6);
        Check(d.TallyDay == 6 && d.TallyRare == 1 && d.TallyLair == 0 && d.PrevDay == 5 && d.PrevLair == 1 && d.PrevRare == 2, "跨一天：旧小计滚进 Prev");
        BestiaryLedgerRules.YesterdayTally(d, 6, out lair, out rare);
        Check(lair == 1 && rare == 2, "日报读昨天：从 Prev 读");
        BestiaryLedgerRules.YesterdayTally(d, 8, out lair, out rare);
        Check(lair == 0 && rare == 0, "隔了两天：昨天没有记录读 0");
        BestiaryLedgerRules.RecordKill(d, "lair", false, BestiarySlot.Lair, 9);
        Check(d.PrevDay == 6 && d.PrevRare == 1 && d.TallyDay == 9 && d.TallyLair == 1, "跳几天：Prev 是上一个有记录的日子");
        BestiaryLedgerRules.YesterdayTally(d, 9, out lair, out rare);
        Check(lair == 0 && rare == 0, "Prev 不是昨天时读 0");
        BestiaryLedgerRules.RecordKill(d, "rare", false, BestiarySlot.Rare, 2);
        Check(d.TallyDay == 2 && d.TallyRare == 1 && d.TallyLair == 0 && d.PrevDay == 6, "日子倒退（换档 / 读旧档）：只清当天，不动 Prev");
        BestiaryLedgerRules.YesterdayTally(d, 0, out lair, out rare);
        Check(lair == 0 && rare == 0, "第 0 天没有昨天");
        Check(BestiarySaveCodec.Encode(d) != null, "小计记过仍能编码");
    }

    private static void LedgerSideRecords()
    {
        var d = BestiarySaveCodec.CreateDefault();
        Check(BestiaryLedgerRules.RecordSeenDrop(d, "a", 500300) && !BestiaryLedgerRules.RecordSeenDrop(d, "a", 500300), "已见掉落：同一件只记一次");
        Check(!BestiaryLedgerRules.RecordSeenDrop(d, "a", 0) && !BestiaryLedgerRules.RecordSeenDrop(d, "", 5), "编号 0、空家族不记");
        Check(BestiaryLedgerRules.AddKey(d.BannersIssued, "a") && !BestiaryLedgerRules.AddKey(d.BannersIssued, "a"), "旗帜每面只记一次");
        Check(BestiaryLedgerRules.AddId(d.SeenMaterials, 5) && !BestiaryLedgerRules.AddId(d.SeenMaterials, 5) && !BestiaryLedgerRules.AddId(d.SeenMaterials, -5), "材料只记一次、负编号不记");
        Check(!BestiaryLedgerRules.MapBossRewardedOn(d, "boss", 4), "没发过");
        Check(BestiaryLedgerRules.RecordMapBossReward(d, "boss", 4) && BestiaryLedgerRules.MapBossRewardedOn(d, "boss", 4), "今天发过");
        Check(!BestiaryLedgerRules.RecordMapBossReward(d, "boss", 4), "同一天第二次不记");
        Check(!BestiaryLedgerRules.MapBossRewardedOn(d, "boss", 5) && BestiaryLedgerRules.RecordMapBossReward(d, "boss", 5), "第二天恢复");
        Check(!BestiaryLedgerRules.RecordMapBossReward(d, "boss2", -1) && !BestiaryLedgerRules.MapBossRewardedOn(d, "boss", -1), "读不到游戏日不记也不拦");
        BestiarySaveData back = BestiarySaveCodec.Decode(BestiarySaveCodec.Encode(d));
        Check(SameLedger(d, back), "这些记录往返一致");
    }

    private static void LedgerCaps()
    {
        var d = BestiarySaveCodec.CreateDefault();
        for (int i = 0; i < BestiarySaveCodec.MaxKeys; i++) d.Kills["k" + i] = 1;
        Check(!BestiaryLedgerRules.RecordKill(d, "new", false, BestiarySlot.Common, 1), "家族数到上限：新家族不记");
        Check(BestiaryLedgerRules.RecordKill(d, "k0", false, BestiarySlot.Common, 1) && d.Kills["k0"] == 2, "已有家族照记（边界）");
        Check(BestiarySaveCodec.Encode(d) != null, "到上限仍能编码（记账不会写出读不回的档）");
        var drops = BestiarySaveCodec.CreateDefault();
        for (int i = 1; i <= BestiarySaveCodec.MaxDropsPerFamily; i++) Check(BestiaryLedgerRules.RecordSeenDrop(drops, "f", i), "掉落未满照记");
        Check(!BestiaryLedgerRules.RecordSeenDrop(drops, "f", 9999), "每个家族的掉落到上限不再记");
        Check(BestiarySaveCodec.Encode(drops) != null, "掉落满了仍能编码");
    }

    // ---------------- 世界阶段 ----------------

    private static void SurgeCodecAndMonotonic()
    {
        StormSurgeSaveData fresh = BestiarySaveCodec.CreateDefaultSurge();
        Check(fresh.WorldStage == 0 && fresh.FlipDay == -1 && fresh.FlipScene == null, "新档：阶段 0、没翻转");
        string json = BestiarySaveCodec.EncodeSurge(fresh);
        Check(json != null && json.Contains("\"flipScene\":null"), "阶段 0 能编码，翻转场景写 null");
        StormSurgeSaveData back = BestiarySaveCodec.DecodeSurge(json);
        Check(back != null && back.WorldStage == 0 && back.FlipDay == -1 && back.FlipScene == null, "阶段 0 往返");
        Check(BestiaryLedgerRules.FlipWorldStage(fresh, 4, "Level_StormZone_Main"), "0 → 1");
        Check(fresh.WorldStage == 1 && fresh.FlipDay == 4 && fresh.FlipScene == "Level_StormZone_Main", "记下翻转日与场景");
        Check(!BestiaryLedgerRules.FlipWorldStage(fresh, 9, "Other"), "已经是 1 不再翻");
        Check(fresh.FlipDay == 4 && fresh.FlipScene == "Level_StormZone_Main", "再翻不改翻转日与场景");
        string flipped = BestiarySaveCodec.EncodeSurge(fresh);
        StormSurgeSaveData flippedBack = BestiarySaveCodec.DecodeSurge(flipped);
        Check(flippedBack.WorldStage == 1 && flippedBack.FlipDay == 4 && flippedBack.FlipScene == "Level_StormZone_Main"
            && BestiarySaveCodec.EncodeSurge(flippedBack) == flipped, "阶段 1 往返字节一致");
        var noDay = BestiarySaveCodec.CreateDefaultSurge();
        Check(BestiaryLedgerRules.FlipWorldStage(noDay, -1, "S") && noDay.FlipDay == -1 && BestiarySaveCodec.EncodeSurge(noDay) != null, "读不到游戏日也能翻（翻转日 -1）");
        Check(!BestiaryLedgerRules.FlipWorldStage(BestiarySaveCodec.CreateDefaultSurge(), 1, "") && !BestiaryLedgerRules.FlipWorldStage(null, 1, "S"), "没有场景不翻");
        // 反向样本
        string head = "{\"schemaVersion\":1,";
        var pairs = new[]
        {
            new[] { "\"worldStage\":2}", "\"worldStage\":1}" },
            new[] { "\"worldStage\":-1}", "\"worldStage\":0}" },
            new[] { "\"worldStage\":0,\"flipDay\":3}", "\"worldStage\":1,\"flipDay\":3}" },
            new[] { "\"worldStage\":0,\"flipScene\":\"S\"}", "\"worldStage\":0,\"flipScene\":null}" },
            new[] { "\"worldStage\":1,\"flipScene\":5}", "\"worldStage\":1,\"flipScene\":\"5\"}" },
            new[] { "\"worldStage\":1,\"flipScene\":\"\"}", "\"worldStage\":1,\"flipScene\":\"S\"}" },
            new[] { "\"worldStage\":1,\"flipDay\":-2}", "\"worldStage\":1,\"flipDay\":-1}" },
            new[] { "\"worldStage\":true}", "\"worldStage\":1}" },
        };
        foreach (string[] pair in pairs)
        {
            Check(BestiarySaveCodec.DecodeSurge(head + pair[0]) == null, "世界阶段坏档解不出: " + pair[0]);
            Check(BestiarySaveCodec.DecodeSurge(head + pair[1]) != null, "世界阶段边界照读: " + pair[1]);
        }
        Check(BestiarySaveCodec.DecodeSurge("{\"schemaVersion\":1}").WorldStage == 0, "旧档没有这个键的字段：阶段 0");
        var badStage = BestiarySaveCodec.CreateDefaultSurge();
        badStage.WorldStage = 2;
        Check(BestiarySaveCodec.EncodeSurge(badStage) == null, "阶段 2 拒写");
        // 性质：任意顺序地翻转、编码、解码，阶段从不由 1 回到 0
        var rng = new Random(20261201);
        for (int trial = 0; trial < 200; trial++)
        {
            StormSurgeSaveData s = BestiarySaveCodec.CreateDefaultSurge();
            bool seenOne = false;
            for (int step = 0; step < 40; step++)
            {
                switch (rng.Next(4))
                {
                    case 0: BestiaryLedgerRules.FlipWorldStage(s, rng.Next(-1, 50), rng.Next(3) == 0 ? "" : "S" + rng.Next(5)); break;
                    case 1: s = BestiarySaveCodec.DecodeSurge(BestiarySaveCodec.EncodeSurge(s)); break;
                    case 2: s = BestiarySaveCodec.CloneSurge(s); break;
                    default: break;
                }
                Check(s != null, "世界阶段任一步都还能往返");
                if (s.WorldStage == 1) seenOne = true;
                Check(!(seenOne && s.WorldStage == 0), "世界阶段一旦到 1 不回 0");
            }
        }
    }

    // ---------------- 随机往返 ----------------

    private static void LedgerRandomRoundTrip()
    {
        var rng = new Random(1201);
        for (int trial = 0; trial < 300; trial++)
        {
            var d = BestiarySaveCodec.CreateDefault();
            int ops = rng.Next(0, 80);
            for (int i = 0; i < ops; i++)
            {
                string family = "f" + rng.Next(30);
                switch (rng.Next(7))
                {
                    case 0:
                    case 1: BestiaryLedgerRules.RecordKill(d, family, rng.Next(4) == 0, (BestiarySlot)rng.Next(6), rng.Next(-1, 20)); break;
                    case 2: BestiaryLedgerRules.RecordSeenDrop(d, family, rng.Next(1, 600000)); break;
                    case 3: BestiaryLedgerRules.AddKey(rng.Next(2) == 0 ? d.BannersIssued : d.DiscoveredLairs, family); break;
                    case 4: BestiaryLedgerRules.AddId(rng.Next(2) == 0 ? d.SeenMaterials : d.RecordedBlueprints, rng.Next(1, 600000)); break;
                    case 5: BestiaryLedgerRules.RecordMapBossReward(d, "b" + rng.Next(4), rng.Next(-1, 20)); break;
                    default: d.DescendantSlainInMap |= rng.Next(5) == 0; d.LairTokenPending = rng.Next(2) == 0; break;
                }
            }
            string json = BestiarySaveCodec.Encode(d);
            Check(json != null, "记账后的任意数据都能编码");
            BestiarySaveData back = BestiarySaveCodec.Decode(json);
            Check(SameLedger(d, back), "任意数据往返逐字段一致");
            Check(BestiarySaveCodec.Encode(back) == json, "任意数据往返字节一致");
            Check(LoadDecision(json) == "ok", "记账写出的档读档时可写");
        }
    }

    // ---------------- 页签文案 ----------------

    private static void BestiaryTabText()
    {
        string[] banned = { "代码", "回调", "字段", "Harmony", "F3", "值得一提", "旨在", "沉浸", "全面", "泰拉", "Terraria", "callback", "field" };
        Check(HasBannedWord("hit the field", "field") && HasBannedWord("回调一下", "回调") && !HasBannedWord("Snowfield Base", "field"), "禁用词判据本身（反向样本）");
        int abilities = 0;
        foreach (BestiaryAbility ability in BestiaryAbilityRules.Catalog)
        {
            abilities++;
            foreach (bool zh in new[] { true, false })
            {
                string line = CodexBestiaryText.Counter(ability.Id, zh);
                Check(!string.IsNullOrEmpty(line), "每个招式都有破法: " + ability.Id + (zh ? " 中" : " 英"));
                Check(line.IndexOf('\n') < 0, "破法是一行: " + ability.Id);
                Check(zh ? line.Length <= CodexBestiaryText.CounterMaxCN : line.Length <= CodexBestiaryText.CounterMaxEN,
                    "破法不超长: " + ability.Id + " " + line.Length);
                foreach (string word in banned)
                    Check(!HasBannedWord(line, word), "破法不含禁用词「" + word + "」: " + ability.Id);
                if (!zh) Check(line.All(c => c < 128), "英文破法只用 ASCII: " + ability.Id);
            }
        }
        // 60 条家族招式 + P2 的 9 条巢穴主招式 + P8 的 10 条事件家族招式 + P11 的 9 条拟态招式 + PC2 风痕的裂风；招式表增删时这里跟着改。
        Check(abilities == 89, "招式表 89 条都核到了: " + abilities);
        Check(CodexBestiaryText.Counter("no_such_move", true) == null && CodexBestiaryText.Counter(null, false) == null, "没有的招式返回 null（反向样本）");

        BestiaryCatalogData catalog = BestiaryCatalog.BuiltIn();
        foreach (BestiaryFamily family in catalog.Families)
        {
            BestiaryBiome biome = catalog.Biomes.FirstOrDefault(b => b.Id == family.Biome);
            Check(biome != null || family.Biome == BestiaryCatalog.SharedBiome, "家族的群系在表里，或是全图共用: " + family.Id);
            foreach (bool zh in new[] { true, false })
            {
                string place = biome != null ? (zh ? biome.NameCN : biome.NameEN) : CodexBestiaryText.SharedBiomeName(zh);
                string haunt = CodexBestiaryText.Haunt(family, place, zh);
                string habits = CodexBestiaryText.Habits(family, zh);
                Check(!string.IsNullOrEmpty(haunt) && haunt.IndexOf('\n') < 0, "出没一行: " + family.Id);
                Check(!string.IsNullOrEmpty(habits) && habits.IndexOf('\n') < 0, "习性一行: " + family.Id);
                Check(CodexBestiaryText.Counter(family.Ability, zh) != null, "家族的招式有破法: " + family.Id);
                foreach (string word in banned)
                    Check(!HasBannedWord(haunt, word) && !HasBannedWord(habits, word), "出没 / 习性不含禁用词「" + word + "」: " + family.Id);
            }
            if (family.When == BestiaryWhen.Night) Check(CodexBestiaryText.Haunt(family, "X", true).Contains("夜里"), "夜行写夜里: " + family.Id);
            if (family.Weather == BestiaryWeather.Storm) Check(CodexBestiaryText.Haunt(family, "X", true).Contains("暴风天"), "暴风家族写暴风天: " + family.Id);
            if (family.Has(BestiaryTrait.Flee)) Check(CodexBestiaryText.Habits(family, true).Contains("见人就跑"), "见人就逃的写出来: " + family.Id);
            if (family.Id.Contains("_redmoon_")) Check(CodexBestiaryText.Haunt(family, "X", true).Contains("赤月夜"), "赤月夜家族写赤月夜: " + family.Id);
        }
        BestiaryFamily plain = catalog.Families.First(f => f.Traits == BestiaryTrait.None && f.Affixes.Count == 0 && f.Gait == BestiaryMechanicRules.DefaultGait);
        Check(CodexBestiaryText.Habits(plain, true) == "见人就打" && CodexBestiaryText.Habits(plain, false) == "fights on sight", "什么习性都没有：见人就打");
        Check(CodexBestiaryText.FoodChain(new[] { "甲", "乙" }, new[] { "丙" }, true) == "吃：甲、乙　怕：丙"
            && CodexBestiaryText.FoodChain(new[] { "A" }, new[] { "B", "C" }, false) == "Eats A · Fears B, C", "食物链：吃谁、怕谁一行写完");
        Check(CodexBestiaryText.FoodChain(new string[0], new[] { "丙" }, true) == "怕：丙" && CodexBestiaryText.FoodChain(new[] { "甲" }, null, true) == "吃：甲"
            && CodexBestiaryText.FoodChain(null, new string[0], false) == "—", "食物链：只有一边写一边，都没有写「—」");
        Check(CodexBestiaryText.Habits(null, true) == "见人就打", "空家族不出错");
        Check(CodexBestiaryText.KillLine(12, 0, true) == "12" && CodexBestiaryText.KillLine(12, 3, true) == "12（岚染 3）"
            && CodexBestiaryText.KillLine(12, 3, false) == "12 (storm-touched 3)", "击杀一行：岚染单写");
    }

    /// <summary>中文禁用词按子串查；英文按整词查（群系名 Snowfield 里的 field 不算）。</summary>
    private static bool HasBannedWord(string text, string word)
    {
        if (string.IsNullOrEmpty(text)) return false;
        bool ascii = word.All(c => c < 128);
        int from = 0;
        while (true)
        {
            int at = text.IndexOf(word, from, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return false;
            if (!ascii) return true;
            bool leftOk = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
            int end = at + word.Length;
            bool rightOk = end >= text.Length || !char.IsLetterOrDigit(text[end]);
            if (leftOk && rightOk) return true;
            from = at + 1;
        }
    }
}
