using System;
using System.Collections.Generic;
using System.IO;
using BossRush;

// ---- 隔离替身 ----------------------------------------------------------------
// 生产代码只用到这三处外部依赖，全部给最小替身，其余一律链接真源文件。
namespace UnityEngine
{
    /// <summary>只用到 Range(int, int)。取固定下标，让「抽一句」在回归里是确定的。</summary>
    internal static class Random
    {
        internal static int Pick;
        internal static int Range(int min, int max) { return min + (Pick % System.Math.Max(1, max - min)); }
    }
}

namespace BossRush
{
    // 只提供配置器需要的身份/数据容器与全局等级上限，不模拟关系存档或商店界面。
    internal sealed class DuckNpcBlueprint
    {
        internal string id;
        internal PermanentDuckNpcData permanent;
    }

    internal static class MoonwatchRaidScene { internal static bool Enabled; }
    internal static class TidegateZhabo { internal const string BlueprintId = "tidegate_zhabo"; }
    internal static class NpcQuestRuntimeModule
    {
        internal static int Completed;
        internal static bool Finished(int id) { return Completed == id; }
    }

    internal static class AffinityManager
    {
        internal const int UNIFIED_MAX_POINTS = 10000;
        internal const int UNIFIED_MAX_LEVEL = 10;
    }

    /// <summary>语言可切：本回归的核心断言之一就是「切语言之后台词跟着变」。</summary>
    internal static class L10n
    {
        internal static bool Chinese = true;
        internal static bool IsChinese { get { return Chinese; } }
        internal static string T(string cn, string en)
        {
            if (cn == null && en == null) return "";
            if (cn == null) return en;
            if (en == null) return cn;
            return Chinese ? cn : en;
        }
    }

    /// <summary>解析告警只记条数，断言里核对「坏数据确实被跳过并报了」。</summary>
    internal static class ModBehaviour
    {
        internal static readonly List<string> Logs = new List<string>();
        internal static void DevLog(string message) { Logs.Add(message); }
    }
}

/// <summary>
/// 永久捏脸 NPC 台词的中英对照（CR-2026-09-12-016 / R-6）隔离执行回归。
///
/// 结构守卫只能证明「代码里有这几个 token」，证明不了**解析真的把两种形态都读出来了**。
/// 而这一层恰恰是最容易静默坏掉的地方：写错档位判据会让整组台词丢失，
/// 既不编译报错、也不抛异常，只表现为「这个 NPC 突然不说话了」。
///
/// 这里链接真的 `PermanentDuckNpcData` 与 `BossRushJsonValue`，只替身 L10n / DevLog / Random，
/// 覆盖：
///   1. 老写法（裸中文字符串）行为一个字不变——duck_npc_xiaoman 这类蓝图不能被改坏；
///   2. 新写法（{cn, en}）在中英两种语言下各取对的那一半；
///   3. 两种形态**混在同一个数组里**也要都读出来；
///   4. 单档写成 [{cn, en}] 时不得被误判成档位数组而整组丢失（IsTierObject 的那条判据）；
///   5. 好感度分档、婚后台词、气泡三条路径都吃这套对照；
///   6. 缺 en 时回落中文，而不是显示空串；
///   7. 语言在**取用时**解析：切语言之后同一份数据读出另一种语言；
///   8. 真实 `Assets/Data/DuckNpcs.json` 里全部天空岛居民均为永久身份，关系台词都有非空英文。
/// </summary>
internal static class Program
{
    private static int checks;

    private static void Check(bool value, string description)
    {
        checks++;
        if (!value) throw new Exception("FAIL " + description);
    }

    private static PermanentDuckNpcData Parse(string permanentJson)
    {
        string json = "{ \"permanent\": " + permanentJson + " }";
        BossRushJsonValue root;
        string error;
        if (!BossRushJsonParser.TryParse(json, out root, out error))
            throw new Exception("fixture json did not parse: " + error);
        PermanentDuckNpcData data = PermanentDuckNpcData.Parse(root, "fixture");
        if (data == null) throw new Exception("fixture permanent block did not parse");
        return data;
    }

    // ---- 1 / 2 / 6：老写法不变、新写法双语、缺 en 回落 ----
    private static void LegacyAndPairedLines()
    {
        PermanentDuckNpcData data = Parse(@"{
            ""dialogues"": {
                ""greeting"": [""只有中文的一句""],
                ""farewell"": [{ ""cn"": ""路上当心"", ""en"": ""Mind the road"" }],
                ""idle"": [{ ""cn"": ""缺英文的一句"" }]
            }
        }");

        L10n.Chinese = true;
        Check(data.GetDialogue("greeting", 0) == "只有中文的一句", "老写法（裸字符串）在中文下原样读出");
        Check(data.GetDialogue("farewell", 0) == "路上当心", "对照写法在中文下取 cn");
        Check(data.GetDialogue("idle", 0) == "缺英文的一句", "缺 en 时中文照常");

        L10n.Chinese = false;
        Check(data.GetDialogue("greeting", 0) == "只有中文的一句",
              "老写法在英文下回落中文——老蓝图行为一个字不变，绝不能读成空串");
        Check(data.GetDialogue("farewell", 0) == "Mind the road", "对照写法在英文下取 en");
        Check(data.GetDialogue("idle", 0) == "缺英文的一句", "缺 en 时英文回落中文，而不是空串");
        L10n.Chinese = true;
    }

    // ---- 3：两种形态混在同一个数组里 ----
    private static void MixedForms()
    {
        PermanentDuckNpcData data = Parse(@"{
            ""dialogues"": {
                ""greeting"": [""裸中文"", { ""cn"": ""对照中文"", ""en"": ""Paired English"" }]
            }
        }");
        var seenCn = new HashSet<string>(StringComparer.Ordinal);
        var seenEn = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < 8; i++)
        {
            UnityEngine.Random.Pick = i;
            L10n.Chinese = true;
            seenCn.Add(data.GetDialogue("greeting", 0));
            L10n.Chinese = false;
            seenEn.Add(data.GetDialogue("greeting", 0));
        }
        L10n.Chinese = true;
        Check(seenCn.Count == 2 && seenCn.Contains("裸中文") && seenCn.Contains("对照中文"),
              "混排数组的两句在中文下都读得出来");
        Check(seenEn.Count == 2 && seenEn.Contains("裸中文") && seenEn.Contains("Paired English"),
              "混排数组在英文下：裸串回落中文、对照句取英文");
    }

    // ---- 4：单档写成 [{cn, en}] 不得被当成档位数组 ----
    private static void SingleTierOfPairedObjects()
    {
        // 这一条是 IsTierObject 的存在理由：只按 Kind 判断的话，这个数组的第一项是对象，
        // 会被当成 {minLevel, lines} 档位，逐项找不到 lines 于是**整组台词丢失**——
        // 不编译报错、不抛异常，只表现为这个 NPC 突然不说话了。
        PermanentDuckNpcData data = Parse(@"{
            ""dialogues"": {
                ""greeting"": [{ ""cn"": ""只有一档的对照句"", ""en"": ""A single paired line"" }]
            }
        }");
        Check(data.GetDialogue("greeting", 0) == "只有一档的对照句",
              "单档写成 [{cn, en}] 时整组不得丢失（档位判据必须看 lines 这个键）");
        L10n.Chinese = false;
        Check(data.GetDialogue("greeting", 0) == "A single paired line", "同上，英文侧");
        L10n.Chinese = true;
    }

    // ---- 5：分档 / 婚后 / 气泡三条路径 ----
    private static void TieredMarriedAndBubbles()
    {
        PermanentDuckNpcData data = Parse(@"{
            ""dialogues"": {
                ""greeting"": [
                    { ""minLevel"": 0, ""lines"": [{ ""cn"": ""初见"", ""en"": ""First meeting"" }] },
                    { ""minLevel"": 5, ""lines"": [{ ""cn"": ""熟络"", ""en"": ""Familiar"" }] }
                ]
            },
            ""marriedDialogues"": {
                ""dialogue_greeting_married"": [{ ""cn"": ""回来了"", ""en"": ""You are back"" }]
            },
            ""positiveBubbles"": [{ ""cn"": ""正合用"", ""en"": ""Just right"" }],
            ""negativeBubbles"": [""用不上""],
            ""normalBubbles"": [{ ""cn"": ""收下了"", ""en"": ""Taken"" }]
        }");

        L10n.Chinese = true;
        Check(data.GetDialogue("greeting", 0) == "初见", "分档：0 级取最低档");
        Check(data.GetDialogue("greeting", 7) == "熟络", "分档：7 级取 minLevel 5 那档");
        Check(data.GetMarriedDialogue("dialogue_greeting_married") == "回来了", "婚后台词读中文");
        Check(data.PositiveBubbles != null && data.PositiveBubbles.Length == 1
              && data.PositiveBubbles[0] == "正合用", "气泡读中文");
        Check(data.NegativeBubbles[0] == "用不上", "裸串气泡在中文下原样");

        L10n.Chinese = false;
        Check(data.GetDialogue("greeting", 0) == "First meeting", "分档在英文下取 en");
        Check(data.GetDialogue("greeting", 7) == "Familiar", "高一档同样取 en");
        Check(data.GetMarriedDialogue("dialogue_greeting_married") == "You are back", "婚后台词读英文");
        Check(data.PositiveBubbles[0] == "Just right", "气泡读英文");
        Check(data.NegativeBubbles[0] == "用不上", "裸串气泡在英文下回落中文");
        L10n.Chinese = true;
        Check(data.PositiveBubbles[0] == "正合用",
              "切回中文后气泡跟着变——按语言缓存必须失效重建，不能把文本钉死在旧语言上");
    }

    // ---- 7：坏数据被跳过并记了一行，而不是整组丢或抛异常 ----
    private static void MalformedLinesAreSkipped()
    {
        int before = ModBehaviour.Logs.Count;
        PermanentDuckNpcData data = Parse(@"{
            ""dialogues"": {
                ""greeting"": [{ ""en"": ""只有英文没有中文"" }, { ""cn"": ""好的一句"", ""en"": ""A good line"" }]
            }
        }");
        Check(data.GetDialogue("greeting", 0) == "好的一句", "缺 cn 的那一项被跳过，剩下的照常读出");
        Check(ModBehaviour.Logs.Count > before, "坏数据要记一行 DevLog，而不是静默吞掉");
    }

    // ---- 8：真实数据里全部六位天空岛居民确实译全了 ----
    private static void RealDataSkyIslanders()
    {
        string path = Path.Combine("Assets", "Data", "DuckNpcs.json");
        if (!File.Exists(path)) throw new Exception("找不到 " + path);
        BossRushJsonValue root;
        string error;
        if (!BossRushJsonParser.TryParse(File.ReadAllText(path), out root, out error))
            throw new Exception("DuckNpcs.json 解析失败: " + error);
        List<BossRushJsonValue> npcs;
        if (!root.TryGetArray("npcs", out npcs)) throw new Exception("DuckNpcs.json 没有 npcs 数组");

        int islanders = 0;
        foreach (BossRushJsonValue row in npcs)
        {
            string id;
            if (!row.TryGetString("id", out id) || !id.StartsWith("sky_", StringComparison.Ordinal)) continue;
            PermanentDuckNpcData data = PermanentDuckNpcData.Parse(row, id);
            bool permanent;
            Check(row.TryGetBool("isPermanent", out permanent) && permanent && data != null, id + " 必须解析成永久关系身份");
            islanders++;
            // 每一条玩家会读到的台词：中英两种语言下都必须非空，且**互不相同**
            // （相同就说明这一句其实没译，只是把中文抄了一遍）。
            foreach (string category in new[] { "greeting", "idle", "afterGift", "levelUp", "farewell",
                                                "alreadyGifted", "alreadyGiftedPositive",
                                                "alreadyGiftedNormal", "alreadyGiftedNegative" })
            {
                for (int level = 0; level <= 10; level += 5)
                {
                    L10n.Chinese = true;
                    string cn = data.GetDialogue(category, level);
                    L10n.Chinese = false;
                    string en = data.GetDialogue(category, level);
                    Check(!string.IsNullOrEmpty(cn), id + " 的 " + category + " 中文为空");
                    Check(!string.IsNullOrEmpty(en), id + " 的 " + category + " 英文为空");
                    Check(cn != en, id + " 的 " + category + " 中英同文（这一句没译）：" + cn);
                }
            }
            foreach (string key in new[] { "dialogue_greeting_married", "dialogue_idle_married",
                                           "dialogue_farewell_married", "dialogue_after_gift_married",
                                           "gift_positive_married", "gift_normal_married" })
            {
                L10n.Chinese = true;
                string cn = data.GetMarriedDialogue(key);
                L10n.Chinese = false;
                string en = data.GetMarriedDialogue(key);
                Check(!string.IsNullOrEmpty(cn), id + " 的婚后台词 " + key + " 中文为空");
                Check(!string.IsNullOrEmpty(en), id + " 的婚后台词 " + key + " 英文为空");
                Check(cn != en, id + " 的婚后台词 " + key + " 中英同文：" + cn);
            }
            L10n.Chinese = true;
            string[] bubblesCn = data.PositiveBubbles;
            L10n.Chinese = false;
            string[] bubblesEn = data.PositiveBubbles;
            Check(bubblesCn != null && bubblesEn != null && bubblesCn.Length == bubblesEn.Length,
                  id + " 的气泡中英条数不一致");
            for (int i = 0; i < bubblesCn.Length; i++)
                Check(bubblesCn[i] != bubblesEn[i], id + " 的气泡中英同文：" + bubblesCn[i]);
            L10n.Chinese = true;
        }
        Check(islanders == 6, "天空岛六位居民（含折翎与钟守）都要有 permanent 台词块，实得 " + islanders);
    }

    private static void OptionalShopParsing()
    {
        PermanentDuckNpcData old = Parse(@"{ ""displayNameCn"": ""旧居民"" }");
        var oldConfig = new PermanentDuckNpcAffinityConfig(new DuckNpcBlueprint { id = "old", permanent = old });
        Check(old.shop == null && !oldConfig.ShopEnabled && oldConfig.GetShopItems().Count == 0,
              "旧蓝图没有 shop 时不能意外开店");
        Check(oldConfig.UnlocksByLevel.Count == 0, "未开店的居民不增加解锁提示");

        var bad = Parse(@"{ ""shop"": { ""unlockLevel"": -1, ""items"": [{ ""typeId"": 123, ""maxStock"": 1 }] } }");
        Check(bad.shop == null, "错误商店等级不能降格开放");
        var empty = Parse(@"{ ""shop"": { ""unlockLevel"": 3, ""items"": [{ ""typeId"": 123, ""maxStock"": 0 }] } }");
        Check(empty.shop == null, "无有效库存的商店应关闭");

        var filtered = Parse(@"{ ""shop"": { ""unlockLevel"": 3, ""items"": [
            { ""typeId"": 123, ""maxStock"": 1 },
            { ""typeId"": 123, ""maxStock"": 2 },
            { ""typeId"": 124, ""maxStock"": 1, ""requiredLevel"": 2 },
            { ""typeId"": 125, ""maxStock"": 1, ""requiredLevel"": 11 }
        ] } }");
        Check(filtered.shop != null && filtered.shop.items.Count == 1,
              "重复商品和早于商店解锁或越界的商品等级被跳过");
        Check(filtered.shop.items[0].RequiredLevel == 3, "省略商品等级时继承商店等级");
    }

    private static void RealDataOptionalShops()
    {
        BossRushJsonValue root;
        string error;
        if (!BossRushJsonParser.TryParse(File.ReadAllText(Path.Combine("Assets", "Data", "DuckNpcs.json")), out root, out error))
            throw new Exception(error);
        List<BossRushJsonValue> rows;
        if (!root.TryGetArray("npcs", out rows)) throw new Exception("missing npcs");
        int shops = 0;
        foreach (var row in rows)
        {
            string id;
            if (!row.TryGetString("id", out id)) continue;
            var data = PermanentDuckNpcData.Parse(row, id);
            if (data == null) continue;
            var config = new PermanentDuckNpcAffinityConfig(new DuckNpcBlueprint { id = id, permanent = data });
            Check(config.NpcId == id, "商店继续使用原关系 ID: " + id);
            if (id == "sky_bellkeeper")
            {
                shops++;
                Check(config.ShopEnabled && config.ShopUnlockLevel == 5, "钟守旧物匣在好感 5 级解锁");
                var keepsakes = config.GetShopItems();
                // 2026-11-24：钟守的第二只匣子卖止语钟罩，与节拍器同为 5 级、各一件。
                Check(keepsakes.Count == 2 && keepsakes[0].TypeID == BossRushItemIds.ReloadMetronome
                      && keepsakes[0].TypeID != BossRushItemIds.RollCallLedger
                      && keepsakes[1].TypeID == BossRushItemIds.SilenceBell,
                      "钟守只提供节拍器与止语钟罩，不能与点名册共用 TypeID");
                Check(keepsakes[0].RequiredLevel == 5 && keepsakes[0].MaxStock == 1
                      && keepsakes[1].RequiredLevel == 5 && keepsakes[1].MaxStock == 1,
                      "节拍器与止语钟罩解锁等级和单件兑换保持一致");
                // 2026-11-28：两只匣子都收贝壳、按固定枚数结算，不读好感折扣；蓝图不再登记折扣档，免得升级横幅与好感页签写出兑现不了的折扣。
                Check(config.GetDiscountForLevel(5) == 0f && config.GetDiscountForLevel(10) == 0f
                      && (config.DiscountsByLevel == null || config.DiscountsByLevel.Count == 0),
                      "钟守的贝壳兑换不登记好感折扣");
                L10n.Chinese = true;
                Check(config.ShopName == "钟守的旧物匣" && config.UnlocksByLevel[5][0] == "钟守的旧物匣",
                      "钟守中文解锁名来自蓝图");
                L10n.Chinese = false;
                Check(config.ShopName == "Bell Keeper's Keepsakes" && config.UnlocksByLevel[5][0] == "Bell Keeper's Keepsakes",
                      "钟守商店与解锁提示随语言切换");
                keepsakes.Clear();
                Check(config.GetShopItems().Count == 2, "钟守库存副本不能修改蓝图");
                continue;
            }
            // 2026-11-05 潮闸镇闸伯：初见（好感 1 级）就卖防水袋（库存 2），4 级加鸭蹼脚掌（库存 1）；折扣照浮舟 3/6/10 级。
            if (id == "tidegate_zhabo")
            {
                shops++;
                Check(config.ShopEnabled && config.ShopUnlockLevel == 1, "闸伯的防水货在好感 1 级解锁");
                var goods = config.GetShopItems();
                Check(goods.Count == 2 && goods[0].TypeID == BossRushItemIds.TidegateDryBag
                      && goods[1].TypeID == BossRushItemIds.TidegateFlippers,
                      "未开放时闸伯只卖防水袋与鸭蹼脚掌");
                try
                {
                    NpcQuestRuntimeModule.Completed = 590265;
                    Check(config.GetShopItems().Count == 2, "已交任务的档切回正式时隐藏望月川货品");
                    MoonwatchRaidScene.Enabled = true;
                    NpcQuestRuntimeModule.Completed = 590264;
                    Check(config.GetShopItems().Count == 2, "未交第三单不可买望月川货品");
                    NpcQuestRuntimeModule.Completed = 590265;
                    var unlocked = config.GetShopItems();
                    Check(unlocked.Count == 4 && unlocked[2].TypeID == BossRushItemIds.MoonwatchPressureLance
                        && unlocked[3].TypeID == BossRushItemIds.MoonwatchFloodLifeVest
                        && unlocked[2].MaxStock == 1 && unlocked[3].MaxStock == 1, "第三单交付后两件各一份");
                    unlocked.Clear();
                    Check(config.GetShopItems().Count == 4 && data.shop.items.Count == 2, "库存是副本，蓝图不变");
                }
                finally
                {
                    MoonwatchRaidScene.Enabled = false;
                    NpcQuestRuntimeModule.Completed = 0;
                }
                Check(goods[0].RequiredLevel == 1 && goods[0].MaxStock == 2 && goods[0].RestockDays == 1
                      && goods[1].RequiredLevel == 4 && goods[1].MaxStock == 1,
                      "防水袋 1 级库存 2、鸭蹼脚掌 4 级库存 1，每个游戏日补货");
                Check(config.GetDiscountForLevel(2) == 0f && config.GetDiscountForLevel(3) == 0.10f
                      && config.GetDiscountForLevel(6) == 0.15f && config.GetDiscountForLevel(10) == 0.20f,
                      "闸伯的好感折扣按浮舟口径 3/6/10 级取档");
                L10n.Chinese = true;
                Check(config.ShopName == "闸伯的防水货" && config.UnlocksByLevel[1][0] == "闸伯的防水货",
                      "闸伯中文商店名来自蓝图");
                L10n.Chinese = false;
                Check(config.ShopName == "Old Zha's Waterproof Goods" && config.UnlocksByLevel[1][0] == "Old Zha's Waterproof Goods",
                      "闸伯商店名随语言切换");
                continue;
            }
            if (id != "sky_fuzhou")
            {
                Check(!config.ShopEnabled && config.GetShopItems().Count == 0, id + " 未配置商店不能取得点名册库存");
                continue;
            }
            shops++;
            Check(config.ShopEnabled && config.ShopUnlockLevel == 3, "浮舟的商店在好感 3 级解锁");
            var items = config.GetShopItems();
            Check(items.Count == 2 && items[0].TypeID == BossRushItemIds.RollCallLedger
                  && items[1].TypeID == BossRushItemIds.PassTheBomb
                  && items[0].TypeID != items[1].TypeID,
                  "浮舟同时出售独立 TypeID 的点名册与甩锅许可证");
            Check(items[0].RequiredLevel == 3 && items[0].MaxStock == 1,
                  "点名册好感 3 级解锁且每次商店库存 1");
            Check(items[0].BasePriceFactor == 1f && items[0].Possibility == 1f && items[0].RestockDays == 1,
                  "按 item.Value 原价确定供应，不随机缺货，每个游戏日补货");
            // 2026-10-17 P1-3：好感折扣来自蓝图 discountsByLevel（3/6/10 级 10%/15%/20%），解锁前与未配档位不打折。
            Check(config.GetDiscountForLevel(2) == 0f && config.GetDiscountForLevel(3) == 0.10f
                  && config.GetDiscountForLevel(5) == 0.10f && config.GetDiscountForLevel(6) == 0.15f
                  && config.GetDiscountForLevel(10) == 0.20f && config.DiscountsByLevel.Count == 3,
                  "浮舟的好感折扣按蓝图取当前等级的最高一档");
            Check(items[1].RequiredLevel == 3 && items[1].MaxStock == 1
                  && items[1].BasePriceFactor == 1f && items[1].Possibility == 1f,
                  "甩锅许可证好感 3 级解锁、库存 1 且确定按原价供应");
            items.Clear();
            Check(config.GetShopItems().Count == 2, "消费者不能通过清空列表破坏两件蓝图库存");
            L10n.Chinese = true;
            Check(config.ShopName == "浮舟的航前杂货" && config.UnlocksByLevel[3][0] == "浮舟的航前杂货",
                  "中文解锁条目只提供商店名，由好感 UI 统一添加解锁前缀");
            L10n.Chinese = false;
            Check(config.ShopName == "Fuzhou's Departure Supplies" && config.UnlocksByLevel[3][0] == "Fuzhou's Departure Supplies",
                  "切英文后商店名和解锁条目即时更新，条目不重复添加解锁前缀");
            Check(!string.IsNullOrEmpty(config.GetRelationshipDialogue("dialogue_greeting_married", 10)),
                  "开店后原婚后台词仍可用");
        }
        L10n.Chinese = true;
        // 2026-11-28：折翎的兵器架撤了（祝融喷火器改由小明的任务给），折翎回到不开店。
        Check(shops == 3, "真实蓝图保留浮舟两件图腾、钟守节拍器与闸伯防水货，其他居民不开店");
    }

    // ---- 2026-10-17 好感剧情 storyEvents（SCHEMA+）：坏条目逐条跳过、旧蓝图缺省为空 ----
    private static void StoryEventsParsing()
    {
        PermanentDuckNpcData old = Parse(@"{ ""displayNameCn"": ""旧居民"" }");
        Check(old.StoryEvents.Length == 0 && old.GetStoryEvent(3) == null, "旧蓝图没有 storyEvents 时为空，不影响聊天");

        int before = ModBehaviour.Logs.Count;
        PermanentDuckNpcData data = Parse(@"{ ""displayNameCn"": ""试"", ""storyEvents"": [
            { ""level"": 8, ""titleCn"": ""八"", ""titleEn"": ""Eight"", ""lines"": [{ ""cn"": ""八级"", ""en"": ""Eight"" }],
              ""rewardTypeId"": 500072, ""rewardCount"": 2 },
            { ""level"": 3, ""titleCn"": ""三"", ""titleEn"": ""Three"", ""lines"": [{ ""cn"": ""三级"", ""en"": ""Three"" }, ""裸中文""] },
            { ""level"": 3, ""lines"": [""重复的三级""] },
            { ""level"": 7, ""lines"": [""不是剧情等级""] },
            { ""level"": 5, ""lines"": [] },
            { ""level"": 10, ""lines"": [{ ""cn"": ""十级"", ""en"": ""Ten"" }], ""rewardTypeId"": 123, ""rewardCount"": 99 }
        ] }");
        Check(data.StoryEvents.Length == 3, "只留 3/8/10 三段：重复、非剧情等级、空台词都跳过");
        Check(data.StoryEvents[0].level == 3 && data.StoryEvents[1].level == 8 && data.StoryEvents[2].level == 10,
              "剧情按等级升序（待播剧情从低往高补）");
        Check(data.GetStoryEvent(3).lines.Length == 2 && data.GetStoryEvent(3).lines[1].Text == "裸中文",
              "剧情台词同样接受裸字符串与 {cn, en} 混排");
        Check(data.GetStoryEvent(8).rewardTypeId == 500072 && data.GetStoryEvent(8).rewardCount == 2, "合法奖励原样读出");
        Check(data.GetStoryEvent(10).rewardTypeId == 0 && data.GetStoryEvent(10).lines.Length == 1,
              "奖励数量越界只丢奖励、不丢剧情");
        Check(data.GetStoryEvent(5) == null, "没台词的那一级不算剧情，回落通用横幅");
        Check(ModBehaviour.Logs.Count >= before + 4, "坏剧情条目要记 DevLog");

        var config = new PermanentDuckNpcAffinityConfig(new DuckNpcBlueprint { id = "t", permanent = data });
        L10n.Chinese = true;
        Check(config.UnlocksByLevel.Count == 3 && config.UnlocksByLevel[3][0] == "三", "好感页按等级列剧情节点");
        Check(config.UnlocksByLevel[10][0] == "试的故事", "没写标题时退回「名字的故事」");
        L10n.Chinese = false;
        Check(config.UnlocksByLevel[8][0] == "Eight", "切英文后剧情节点名跟着换");
        L10n.Chinese = true;
    }

    // ---- 真实蓝图：七位永久捏脸 NPC 每人 3/5/8/10 四段，中英成对 ----
    private static void RealDataStoryEvents()
    {
        BossRushJsonValue root;
        string error;
        if (!BossRushJsonParser.TryParse(File.ReadAllText(Path.Combine("Assets", "Data", "DuckNpcs.json")), out root, out error))
            throw new Exception(error);
        List<BossRushJsonValue> rows;
        if (!root.TryGetArray("npcs", out rows)) throw new Exception("missing npcs");
        int withStories = 0;
        foreach (var row in rows)
        {
            string id;
            if (!row.TryGetString("id", out id)) continue;
            var data = PermanentDuckNpcData.Parse(row, id);
            if (data == null) continue;
            withStories++;
            Check(data.StoryEvents.Length == 4, id + " 要有 3/5/8/10 四段剧情，实得 " + data.StoryEvents.Length);
            var config = new PermanentDuckNpcAffinityConfig(new DuckNpcBlueprint { id = id, permanent = data });
            foreach (int level in new[] { 3, 5, 8, 10 })
            {
                var story = data.GetStoryEvent(level);
                Check(story != null && story.lines.Length >= 4, id + " Lv" + level + " 剧情至少 4 句");
                foreach (var line in story.lines)
                {
                    Check(!string.IsNullOrEmpty(line.cn) && !string.IsNullOrEmpty(line.en) && line.cn != line.en,
                          id + " Lv" + level + " 有一句没译：" + line.cn);
                    if (id == "sky_bellkeeper")
                        Check(line.cn.StartsWith("（") && line.cn.EndsWith("）") && line.en.StartsWith("(") && line.en.EndsWith(")"),
                              "钟守不开口：剧情每句都是括号里的动作或铜牌字：" + line.cn);
                }
                L10n.Chinese = true;
                string cnTitle = config.GetStoryTitle(story);
                Check(Array.IndexOf(config.UnlocksByLevel[level], cnTitle) >= 0, id + " Lv" + level + " 好感页要列出剧情节点");
                L10n.Chinese = false;
                Check(Array.IndexOf(config.UnlocksByLevel[level], config.GetStoryTitle(story)) >= 0
                      && config.GetStoryTitle(story) != cnTitle, id + " Lv" + level + " 剧情节点名要有英文");
                L10n.Chinese = true;
            }
            if (id == "sky_fuzhou")
                Check(config.UnlocksByLevel[3].Length == 2 && config.UnlocksByLevel[3][0] == "浮舟的航前杂货",
                      "同一级既开店又有剧情时两条都列，商店在前");
            if (id == "sky_qinghe")
                Check(data.GetStoryEvent(8).rewardTypeId == 500071 && data.GetStoryEvent(8).rewardCount == 1,
                      "晴禾 8 级剧情送一份归航便当");
            else if (id == "sky_miantai")
                Check(data.GetStoryEvent(8).rewardTypeId == 500072 && data.GetStoryEvent(8).rewardCount == 2,
                      "眠苔 8 级剧情送两盒星苔药膏");
            else
                foreach (var story in data.StoryEvents)
                    Check(story.rewardTypeId == 0, id + " 的剧情不带奖励（只有晴禾、眠苔 8 级送东西）");
        }
        Check(withStories == 8, "八位永久捏脸 NPC（含潮闸镇闸伯）都要接上剧情，实得 " + withStories);
    }

    private static int Main()
    {
        try
        {
            LegacyAndPairedLines();
            MixedForms();
            SingleTierOfPairedObjects();
            TieredMarriedAndBubbles();
            MalformedLinesAreSkipped();
            RealDataSkyIslanders();
            OptionalShopParsing();
            RealDataOptionalShops();
            StoryEventsParsing();
            RealDataStoryEvents();
        }
        catch (Exception e)
        {
            Console.WriteLine("PermanentDuckNpcDialogue: " + e.Message);
            return 1;
        }
        Console.WriteLine("PermanentDuckNpcDialogue: PASS (" + checks + " checks)");
        return 0;
    }
}
