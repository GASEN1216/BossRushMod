using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BossRush;

internal static partial class Program
{
    // 家族招牌件（外观方案第二步）：数据表与内置兜底一致，旧表缺字段时按家族 ID 恢复，写坏要报错。
    private static void FamilyProps()
    {
        Check(BestiaryGuideJudges.PropsMatch(2, 2, 0, 0), "all declared meshes visible and registered");
        Check(!BestiaryGuideJudges.PropsMatch(2, 1, 0, 0), "missing/unregistered prop");
        Check(!BestiaryGuideJudges.PropsMatch(2, 2, 1, 0), "official model still visible");
        Check(!BestiaryGuideJudges.PropsMatch(2, 2, 0, 1), "missing real equipment");
        Check(BestiaryGuideJudges.PackEvidenceError(true, false, false) == null, "in-raid pack has no depot evidence");
        Check(BestiaryGuideJudges.PackEvidenceError(false, false, true) == "storage_no_baseline", "refuse missing baseline");
        Check(BestiaryGuideJudges.PackEvidenceError(false, true, false) == "storage_unreadable", "refuse missing final depot");
        Check(BestiaryGuideJudges.PackEvidenceError(false, true, true) == null, "both snapshots available");
        Check(BestiaryGuideJudges.PackMatches(3, 2, 0, 7, 8), "one piece transferred");
        Check(!BestiaryGuideJudges.PackMatches(3, 3, 0, 7, 8), "duplicated piece");
        Check(!BestiaryGuideJudges.PackMatches(3, 2, 0, 7, 7), "missing piece");
        var doc = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(DataPath())).AsObject();
        var families = doc["families"].AsArray();
        BestiaryCatalogData catalog;
        string error;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out catalog, out error), "招牌件表解析 " + error);
        var users = new Dictionary<string, int>();
        var tripo = new HashSet<string>();
        int owners = 0, pieces = 0;
        foreach (var entry in families)
        {
            string id = entry["id"].GetValue<string>();
            BestiaryFamily family = catalog.Family(id);
            List<BestiaryPropLook> builtIn = BestiaryCatalog.BuiltInProps(id);
            Check((entry["props"] != null) == (builtIn != null), "数据表写了招牌件 " + id);
            Check(Describe(family.Props) == Describe(builtIn ?? new List<BestiaryPropLook>()), "招牌件兜底同表 " + id);
            var mine = new HashSet<string>();
            foreach (BestiaryPropLook p in family.Props)
            {
                Check(p.Valid, "招牌件参数合法 " + id + " " + p.Model);
                string key = BestiaryPropLook.SourceName(p.Source) + ":" + p.Model;
                Check(mine.Add(key), "同一家族不挂两件同样的 " + id + " " + key);
                int n;
                users[key] = users.TryGetValue(key, out n) ? n + 1 : 1;
                if (p.Source == BestiaryPropSource.Tripo) tripo.Add(p.Model);
                pieces++;
            }
            if (family.Props.Count > 0) owners++;
            entry.AsObject().Remove("props");
        }
        // 第二步（2026-12-02）：新挂的来自群系装备、收集品、官方物品，极光鸭、雷鸟鸭、暴风猎犬挂特效库的招牌特效；
        // 同日 Tripo 第五批 33 件：官方没有 3D 模型的物品（灯、电线、对讲机等）换成新做的，七个群系的拟态外壳，对照立绘补做 9 件。
        Check(owners == 63 && pieces == 92 && tripo.Count == 63, "63 个家族挂 92 件，Tripo 模型第四批 30 个 + 第五批 33 个 " + owners + "/" + pieces + "/" + tripo.Count);
        foreach (string biome in new[] { "gz", "wh", "ls", "fm", "tg", "jl", "ta", "sz", "si" })
        {
            BestiaryFamily mimic = catalog.Family(biome + "_mimic");
            Check(mimic != null && mimic.Props.Count == 1 && mimic.Props[0].Source == BestiaryPropSource.Tripo, "九个群系的拟态都有现形外壳 " + biome);
        }
        // 头、背插槽的新做件顶替官方帽 / 背包的外观（运行时停用同插槽官方模型），官方件仍在槽里：护甲与尸体箱不变。
        Check(catalog.Family("gz_duckling_foreman").Outfit.Exists(o => o.Slot == "Helmat" && o.TypeId == 42)
            && catalog.Family("ls_rain_drifter").Outfit.Exists(o => o.Slot == "Helmat" && o.TypeId == 59)
            && catalog.Family("gz_duckling_foreman").Props.Exists(p => p.Source == BestiaryPropSource.Tripo && p.At == BestiaryPropSocket.Head)
            && catalog.Family("ls_rain_drifter").Props.Exists(p => p.Source == BestiaryPropSource.Tripo && p.At == BestiaryPropSocket.Head)
            && catalog.Family("gz_scav_duckling").Props.Exists(p => p.Source == BestiaryPropSource.Tripo && p.At == BestiaryPropSocket.Back),
            "安全帽、报纸帽、大帆布包顶替官方件的外观，官方件留在槽里");
        Check(!catalog.Families.Exists(f => f.Props.Exists(p => p.Source == BestiaryPropSource.Item && p.Model == "1646"))
            && !catalog.Families.Exists(f => f.Props.Exists(p => p.Source == BestiaryPropSource.Body)), "拾贝鸭换新做的扇贝、信鸽鸭换白鸽（不再借官方贝壳与云雀）");
        Check(catalog.Family("ta_aurora_duck").Props.Exists(p => p.Source == BestiaryPropSource.Fx && p.Model == "aurora_veil")
            && catalog.Family("sz_thunderbird_duck").Props.Exists(p => p.Source == BestiaryPropSource.Fx && p.Model == "thunder_cloud")
            && catalog.Family("sz_storm_hound").Props.Exists(p => p.Source == BestiaryPropSource.Fx && p.Model == "spine_sparks"), "三家挂招牌特效");
        // 一件模型最多两家共用（马灯、鱼篓、盘点夹板），群系装备每件只给一家。
        foreach (var kv in users)
            Check(kv.Value <= (kv.Key.StartsWith("gear:", StringComparison.Ordinal) ? 1 : 2), "招牌件模型最多两家共用 " + kv.Key + " ×" + kv.Value);
        Check(catalog.Family("gz_puddle_duck").Outfit.Exists(o => o.Slot == "Helmat" && o.TypeId == 0)
            && catalog.Family("tg_pearl_diver").Outfit.Exists(o => o.Slot == "FaceMask" && o.TypeId == 0),
            "泥塘鸭摘官方帽戴荷叶帽、采珠鸭摘官方面罩戴潮闸头盔（装饰件不留在槽里被藏着掉落）");
        Check(catalog.Family("fm_beekeeper").Outfit.TrueForAll(o => o.TypeId == 0), "养蜂鸭摘掉牛仔帽和防毒面具，换纱网帽");
        // 2026-12-02 官方装备位一批：背包走官方槽 Backpack。2026-12-24 鸭舌帽 1136（陈列品，Special / ShowCase）给理货鸭和信号鸭戴：
        // EnemyOutfitKit.DisplayOnly 给它挂尸体箱销毁标签（守卫 BestiaryEquipmentShowcaseGuard 钉），只借来戴、不成为掉落来路。
        Check(catalog.Family("gz_scav_duckling").Outfit.Exists(o => o.Slot == "Backpack" && o.TypeId == 37)
            && catalog.Family("si_fog_wanderer").Outfit.Exists(o => o.Slot == "Backpack" && o.TypeId == 38)
            && catalog.Family("si_dove_courier").Outfit.Exists(o => o.Slot == "Backpack" && o.TypeId == 36), "三家背上官方背包");
        Check(catalog.Family("gz_slingshot_brat").Outfit.Exists(o => o.Slot == "Helmat" && o.TypeId == 1635)
            && catalog.Family("fm_paddy_duck").Outfit.Exists(o => o.Slot == "Helmat" && o.TypeId == 1636)
            && catalog.Family("ls_switchman").Outfit.Exists(o => o.Slot == "Helmat" && o.TypeId == 1312)
            && catalog.Families.FindAll(f => f.Outfit.Exists(o => o.TypeId == 1136)).ConvertAll(f => f.Id + ":" + f.Outfit.Find(o => o.TypeId == 1136).Slot)
                .TrueForAll(k => k == "wh_tally_duck:Helmat" || k == "ls_signalman:Helmat")
            && catalog.Families.FindAll(f => f.Outfit.Exists(o => o.TypeId == 1136)).Count == 2, "头巾、草帽、毛帽换掉牛仔帽，鸭舌帽只给理货鸭和信号鸭");
        Check(!catalog.Families.Exists(f => f.Outfit.Exists(o => o.TypeId == 1251 || o.TypeId == 1367 || o.TypeId == 1368)), "别的陈列件不进家族装备表");
        // 2026-12-24 招牌件按头身实测重新套合身：套躯干的衣服顶替官方护甲外观，拟态的箱子把整只狼罩住。
        foreach (string id in new[] { "wh_box_ambusher", "fm_rancher", "ta_frostbitten_scav", "ta_snowball_duck", "ls_rain_drifter", "ta_frozen_corpse", "tg_drowned" })
            Check(catalog.Family(id).Props.Exists(p => p.IsClothing), "套在躯干外的衣服顶替官方护甲外观 " + id);
        foreach (string biome in new[] { "gz", "wh", "ls", "fm", "tg", "jl", "ta", "sz", "si" })
            Check(catalog.Family(biome + "_mimic").Props.TrueForAll(p => p.IsClothing && p.Size * p.FitZ >= 1.2f), "拟态的箱子罩得住整只狼 " + biome);
        Check(!catalog.Families.Exists(f => f.Props.Exists(p => p.IsClothing && f.Props.Exists(q => q.Source == BestiaryPropSource.Gear && q.At == BestiaryPropSocket.Chest))),
            "同一家族不同时穿衣服件和群系护甲");
        BestiaryCatalogData legacy;
        Check(BestiaryCatalog.TryParse(doc.ToJsonString(), out legacy, out error)
            && BestiaryCatalog.Describe(legacy) == BestiaryCatalog.Describe(catalog), "旧版表按家族恢复招牌件");

        var bad = new[]
        {
            "[{\"model\": \"x\", \"at\": \"tail\", \"size\": 0.5}]",
            "[{\"model\": \"x\", \"at\": \"head\", \"size\": 0}]",
            "[{\"model\": \"X-1\", \"at\": \"head\", \"size\": 0.5}]",
            "[{\"model\": \"x\", \"at\": \"head\", \"pos\": [0, 3, 0], \"size\": 0.5}]",
            "[{\"model\": \"x\", \"at\": \"head\", \"rot\": [0, 0], \"size\": 0.5}]",
            "[{\"model\": \"a\", \"at\": \"head\", \"size\": 0.5}, {\"model\": \"b\", \"at\": \"face\", \"size\": 0.5},"
                + " {\"model\": \"c\", \"at\": \"chest\", \"size\": 0.5}, {\"model\": \"d\", \"at\": \"back\", \"size\": 0.5}]",
            "{\"model\": \"x\", \"at\": \"head\", \"size\": 0.5}",
            "[{\"src\": \"lamp\", \"model\": \"x\", \"at\": \"head\", \"size\": 0.5}]",
            "[{\"src\": \"item\", \"model\": \"97\", \"at\": \"chest\", \"size\": 0.5}]",
            "[{\"src\": \"item\", \"model\": \"flashlight\", \"at\": \"chest\", \"size\": 0.5}]",
            "[{\"src\": \"gear\", \"model\": \"500285\", \"at\": \"chest\", \"size\": 1}]",
            "[{\"src\": \"gear\", \"model\": \"500310\", \"at\": \"head\", \"size\": 1}]",
            "[{\"src\": \"fx\", \"model\": \"rain_cloud\", \"at\": \"head\", \"size\": 1}]",
            "[{\"src\": \"fx\", \"model\": \"thunder_cloud\", \"at\": \"head\", \"rot\": [0, 90, 0], \"size\": 1}]",
            "[{\"src\": \"fx\", \"model\": \"thunder_cloud\", \"at\": \"head\", \"size\": 0.1}]",
            "[{\"model\": \"x\", \"at\": \"chest\", \"size\": 0.5, \"fit\": [1, 1]}]",
            "[{\"model\": \"x\", \"at\": \"chest\", \"size\": 0.5, \"fit\": [1, 0.1, 1]}]",
            "[{\"model\": \"x\", \"at\": \"chest\", \"size\": 0.5, \"fit\": [1, 1, 3.5]}]",
            "[{\"src\": \"gear\", \"model\": \"500284\", \"at\": \"chest\", \"size\": 1, \"fit\": [1, 1, 1.2]}]",
        };
        foreach (string text in bad)
        {
            var broken = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(DataPath())).AsObject();
            Entry(broken["families"].AsArray(), "fm_grain_thief")["props"] = System.Text.Json.Nodes.JsonNode.Parse(text);
            Check(!BestiaryCatalog.TryParse(broken.ToJsonString(), out legacy, out error), "招牌件写坏必须报错 " + text);
        }
        var empty = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(DataPath())).AsObject();
        Entry(empty["families"].AsArray(), "fm_grain_thief")["props"] = new System.Text.Json.Nodes.JsonArray();
        Check(BestiaryCatalog.TryParse(empty.ToJsonString(), out legacy, out error) && legacy.Family("fm_grain_thief").Props.Count == 0,
            "写空数组 = 不挂（不回退兜底）");
    }

    private static string Describe(List<BestiaryPropLook> props)
    {
        var sb = new StringBuilder();
        foreach (BestiaryPropLook p in props) p.Describe(sb, System.Globalization.CultureInfo.InvariantCulture);
        return sb.ToString();
    }
}
