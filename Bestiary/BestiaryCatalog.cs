// ============================================================================
// BestiaryCatalog.cs - 鸭科夫百兽志的群系与家族表（纯数据，不引用 Unity）
// ============================================================================
// AGENTS.md §4.8 第 3 层：数据在 Assets/Data/Bestiary.json，经 JsonDataRegistry 读取、BossRushJsonValue 解析；
// 读不到或解析失败时退回 BuiltIn() 硬编码兜底。两份必须一致，执行回归 BestiaryRules 逐字段比对（Describe 的规范文本）。
// 本文件只放数据形状与解析，不碰 UnityEngine：回归夹具直接编译它。读取与日志在 BestiaryData.cs。
// 2026-11-30 改成泰拉瑞亚式环带刷怪（owner 拍板）：官方刷怪根一律不碰，群系只写环带规则 ambient，家族写具名官方底模 bases。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BossRush
{
    /// <summary>家族槽位：每个群系 3 种普通、夜行、天气、稀有、精英与巢穴主（巢穴主是招牌怪物）。</summary>
    internal enum BestiarySlot { Common, Night, Weather, Rare, Elite, Lair }

    /// <summary>出没时段：官方 TimeOfDayController.AtNight 为真算夜里（19:00 到次日 5:00）。</summary>
    internal enum BestiaryWhen { Any, Day, Night }

    internal sealed class BestiaryBiome
    {
        internal string Id, Scene, NameCN, NameEN;
        internal int Order, Tier;
        internal bool Official;

        // ---- 环带刷怪规则（数据表 ambient；没有 ambient 时全为 0，表示这个群系还没接入） ----
        /// <summary>同时存活上限（百兽志自己的只数）。</summary>
        internal int AliveCap;
        /// <summary>玩家 BestiaryRules.NearbyRadius 内的敌对角色（官方 + 百兽志）达到这个数就不刷。</summary>
        internal int NearbyHostileCap;
        /// <summary>每趟前几只照官方掉尸体箱，之后刷出的不掉箱。</summary>
        internal int LootBudget;
        /// <summary>两只之间至少隔几秒；进图后先等几秒（让官方开局那一波先出完、性能上限先记满）。</summary>
        internal float SpawnInterval, FirstDelay;
        /// <summary>刷怪环（米）。</summary>
        internal float RingMin, RingMax;
        /// <summary>没交手（满血）的跑出这么远、持续 RecallHoldSeconds 就收回。</summary>
        internal float RecallDistance;

        internal bool Wired { get { return AliveCap > 0; } }
    }

    internal sealed class BestiaryOutfitPiece
    {
        internal string Slot;
        internal int TypeId;
    }

    internal sealed class BestiaryFamily
    {
        internal string Id, Biome, Team, NameCN, NameEN;
        internal BestiarySlot Slot;
        internal BestiaryWhen When;
        /// <summary>同一群系内按权重抽家族（本趟还没刷过的家族优先，见 BestiaryRules.PreferUnseen）。</summary>
        internal int Weight;
        internal float Health, Damage, Speed, Sight, GunDistance, Scale;
        /// <summary>官方底模（官方 preset 资源名）；每刷一只按散列挑一个，保留官方武器的多样性。</summary>
        internal readonly List<string> Bases = new List<string>();
        internal readonly List<BestiaryOutfitPiece> Outfit = new List<BestiaryOutfitPiece>();

        internal string NameKey { get { return BestiaryCatalog.NameKeyPrefix + Id; } }
    }

    internal sealed class BestiaryCatalogData
    {
        internal int SchemaVersion;
        internal readonly List<BestiaryBiome> Biomes = new List<BestiaryBiome>();
        internal readonly List<BestiaryFamily> Families = new List<BestiaryFamily>();

        internal BestiaryBiome BiomeForScene(string sceneId)
        {
            if (string.IsNullOrEmpty(sceneId)) return null;
            for (int i = 0; i < Biomes.Count; i++)
                if (string.Equals(Biomes[i].Scene, sceneId, StringComparison.Ordinal)) return Biomes[i];
            return null;
        }

        internal void FamiliesOf(string biomeId, List<BestiaryFamily> result)
        {
            result.Clear();
            for (int i = 0; i < Families.Count; i++)
                if (string.Equals(Families[i].Biome, biomeId, StringComparison.Ordinal)) result.Add(Families[i]);
        }

        internal BestiaryFamily Family(string id)
        {
            for (int i = 0; i < Families.Count; i++)
                if (string.Equals(Families[i].Id, id, StringComparison.Ordinal)) return Families[i];
            return null;
        }
    }

    internal static class BestiaryCatalog
    {
        internal const string DataFile = "Bestiary.json";
        internal const int SchemaVersion = 1;
        /// <summary>家族的官方 nameKey 前缀：血条名与官方击杀计数 Count/Kills/{nameKey} 都用它。</summary>
        internal const string NameKeyPrefix = "BossRush_Bestiary_";
        /// <summary>同时存活上限的硬顶：数据表写得再大也不超过它（性能上限之外再兜一层）。</summary>
        internal const int MaxAliveCap = 12;

        // ---------------- 解析 ----------------

        internal static bool TryParse(string json, out BestiaryCatalogData data, out string error)
        {
            data = null;
            BossRushJsonValue root;
            if (!BossRushJsonParser.TryParse(json, out root, out error)) return false;
            try
            {
                var result = new BestiaryCatalogData { SchemaVersion = root.GetInt("schemaVersion", 0) };
                if (result.SchemaVersion != SchemaVersion) { error = "schemaVersion=" + result.SchemaVersion; return false; }
                foreach (BossRushJsonValue b in root.GetArray("biomes"))
                {
                    var biome = new BestiaryBiome
                    {
                        Id = b.GetString("id", null), Scene = b.GetString("scene", null),
                        Order = b.GetInt("order", 0), Tier = b.GetInt("tier", 0), Official = b.GetBool("official", false),
                        NameCN = b.GetString("cn", null), NameEN = b.GetString("en", null),
                    };
                    BossRushJsonValue ambient = b.GetObject("ambient");
                    if (ambient != null)
                    {
                        biome.AliveCap = ambient.GetInt("aliveCap", 0);
                        biome.NearbyHostileCap = ambient.GetInt("nearbyHostileCap", 0);
                        biome.LootBudget = ambient.GetInt("lootBudget", -1);
                        biome.SpawnInterval = ambient.GetFloat("spawnInterval", 0f);
                        biome.FirstDelay = ambient.GetFloat("firstDelay", -1f);
                        biome.RingMin = ambient.GetFloat("ringMin", 0f);
                        biome.RingMax = ambient.GetFloat("ringMax", 0f);
                        biome.RecallDistance = ambient.GetFloat("recallDistance", 0f);
                        if (biome.AliveCap <= 0) { error = "ambient.aliveCap: " + biome.Id; return false; }
                    }
                    result.Biomes.Add(biome);
                }
                foreach (BossRushJsonValue f in root.GetArray("families"))
                {
                    BestiarySlot slot;
                    BestiaryWhen when;
                    if (!TryParseSlot(f.GetString("slot", null), out slot)) { error = "slot: " + f.GetString("id", "?"); return false; }
                    if (!TryParseWhen(f.GetString("when", "any"), out when)) { error = "when: " + f.GetString("id", "?"); return false; }
                    var family = new BestiaryFamily
                    {
                        Id = f.GetString("id", null), Biome = f.GetString("biome", null), Slot = slot, When = when,
                        Team = f.GetString("team", null), Weight = f.GetInt("weight", 0),
                        NameCN = f.GetString("cn", null), NameEN = f.GetString("en", null),
                        Health = f.GetFloat("health", 1f), Damage = f.GetFloat("damage", 1f), Speed = f.GetFloat("speed", 1f),
                        Sight = f.GetFloat("sight", 1f), GunDistance = f.GetFloat("gunDistance", 1f), Scale = f.GetFloat("scale", 1f),
                    };
                    foreach (BossRushJsonValue v in f.GetArray("bases")) family.Bases.Add(v != null ? v.AsString(null) : null);
                    BossRushJsonValue outfit = f.GetObject("outfit");
                    if (outfit != null && outfit.Properties != null)
                        foreach (BossRushJsonProperty p in outfit.Properties)
                            family.Outfit.Add(new BestiaryOutfitPiece { Slot = p.Name, TypeId = p.Value != null ? p.Value.AsInt(-1) : -1 });
                    result.Families.Add(family);
                }
                string invalid = Validate(result);
                if (invalid != null) { error = invalid; return false; }
                data = result;
                error = null;
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        private static bool TryParseSlot(string text, out BestiarySlot slot)
        {
            switch (text)
            {
                case "common": slot = BestiarySlot.Common; return true;
                case "night": slot = BestiarySlot.Night; return true;
                case "weather": slot = BestiarySlot.Weather; return true;
                case "rare": slot = BestiarySlot.Rare; return true;
                case "elite": slot = BestiarySlot.Elite; return true;
                case "lair": slot = BestiarySlot.Lair; return true;
                default: slot = BestiarySlot.Common; return false;
            }
        }

        private static bool TryParseWhen(string text, out BestiaryWhen when)
        {
            switch (text)
            {
                case "any": when = BestiaryWhen.Any; return true;
                case "day": when = BestiaryWhen.Day; return true;
                case "night": when = BestiaryWhen.Night; return true;
                default: when = BestiaryWhen.Any; return false;
            }
        }

        /// <summary>结构校验：id 唯一、群系存在、名字双语齐全、数值为正、环带规则在安全范围里。返回 null 表示通过。</summary>
        internal static string Validate(BestiaryCatalogData data)
        {
            var biomeIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryBiome b in data.Biomes)
            {
                if (string.IsNullOrEmpty(b.Id) || !biomeIds.Add(b.Id)) return "biome id 缺失或重复: " + b.Id;
                if (string.IsNullOrEmpty(b.Scene) || string.IsNullOrEmpty(b.NameCN) || string.IsNullOrEmpty(b.NameEN)) return "biome 缺场景或名字: " + b.Id;
                if (!b.Wired) continue;
                if (!b.Official) return "Mod 图走各自的刷怪器，环带刷怪先只接官方图: " + b.Id;
                if (b.AliveCap > MaxAliveCap || b.NearbyHostileCap <= 0) return "biome 存活上限或附近敌对上限不合法: " + b.Id;
                if (b.SpawnInterval < 1f || b.FirstDelay < 0f || b.LootBudget < 0) return "biome 刷怪间隔、首次延迟或掉落预算不合法: " + b.Id;
                // 刷怪环：不近于官方刷怪根的 25 m；收回距离在环外、且不超过官方 100 m 距离休眠（百兽志怪不会在官方本该休眠的地方还醒着）。
                if (b.RingMin < BestiaryRules.OfficialMinSpawnDistance || b.RingMax <= b.RingMin
                    || b.RecallDistance <= b.RingMax || b.RecallDistance > BestiaryRules.SleepDistance)
                    return "biome 刷怪环或收回距离不合法: " + b.Id;
            }
            var familyIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryFamily f in data.Families)
            {
                if (string.IsNullOrEmpty(f.Id) || !familyIds.Add(f.Id)) return "family id 缺失或重复: " + f.Id;
                if (!biomeIds.Contains(f.Biome ?? string.Empty)) return "family 的群系不存在: " + f.Id;
                if (string.IsNullOrEmpty(f.NameCN) || string.IsNullOrEmpty(f.NameEN)) return "family 缺名字: " + f.Id;
                if (f.Bases.Count == 0 || string.IsNullOrEmpty(f.Team)) return "family 缺底模或阵营: " + f.Id;
                var bases = new HashSet<string>(StringComparer.Ordinal);
                foreach (string name in f.Bases)
                    if (string.IsNullOrEmpty(name) || !bases.Add(name)) return "family 底模缺名字或重复: " + f.Id;
                if (f.Weight <= 0) return "family 权重不合法: " + f.Id;
                if (f.Health <= 0f || f.Damage <= 0f || f.Speed <= 0f || f.Sight <= 0f || f.GunDistance <= 0f || f.Scale <= 0f) return "family 倍率必须为正: " + f.Id;
                foreach (BestiaryOutfitPiece piece in f.Outfit)
                    if (string.IsNullOrEmpty(piece.Slot) || piece.TypeId < 0) return "family 装扮不合法: " + f.Id;
            }
            return null;
        }

        // ---------------- 兜底（与 Assets/Data/Bestiary.json 逐字段一致） ----------------

        internal static BestiaryCatalogData BuiltIn()
        {
            var d = new BestiaryCatalogData { SchemaVersion = SchemaVersion };
            BestiaryBiome groundZero = Biome("GroundZero", "Level_GroundZero_Main", 1, 1, true, "零号区 · 荒草坡", "Ground Zero · Grass Slope");
            groundZero.AliveCap = 6;
            groundZero.NearbyHostileCap = 10;
            groundZero.SpawnInterval = 5f;
            groundZero.FirstDelay = 8f;
            groundZero.RingMin = 35f;
            groundZero.RingMax = 60f;
            groundZero.RecallDistance = 80f;
            groundZero.LootBudget = 12;
            d.Biomes.Add(groundZero);
            d.Biomes.Add(Biome("Warehouse", "Level_HiddenWarehouse_Main", 2, 2, true, "仓库区 · 货架迷城", "Warehouse · Shelf Maze"));
            d.Biomes.Add(Biome("LastShift", "LastShiftYard", 3, 2, false, "末班编组站 · 铁轨尽头", "Last Shift Yard · End of the Line"));
            d.Biomes.Add(Biome("Farm", "Level_Farm_Main", 4, 3, true, "农场镇 · 麦浪坡", "Farm Town · Wheat Hills"));
            d.Biomes.Add(Biome("Tidegate", "BossRush_Tidegate", 5, 3, false, "潮闸镇 · 潮间带", "Tidegate · Tideflats"));
            d.Biomes.Add(Biome("JLab", "Level_JLab_Main", 6, 4, true, "J-Lab · 废弃实验层", "J-Lab · Abandoned Wards"));
            d.Biomes.Add(Biome("TestArea37", "Level_SnowMilitaryBase_Main", 7, 4, true, "37 号实验区 · 雪原基地", "Test Area 37 · Snowfield Base"));
            d.Biomes.Add(Biome("StormZone", "Level_StormZone_Main", 8, 5, true, "风暴区 · 雷暴荒原", "Storm Zone · Thunder Wastes"));
            d.Biomes.Add(Biome("SkyIsland", "BossRush_SkyIsland", 9, 5, false, "天空岛 · 晴岚群岛", "Sky Islands · Clearwind Isles"));

            BestiaryFamily duckling = Family("gz_scav_duckling", "GroundZero", "scav", 5,
                "拾荒雏鸭", "Scavenger Duckling", 0.6f, 0.7f, 1.1f, 0.9f, 1f, 0.82f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low", "EnemyPreset_Scav_low_ak74", "EnemyPreset_Scav_Melee");
            Piece(duckling, "Helmat", 59); Piece(duckling, "Armor", 0); Piece(duckling, "FaceMask", 0);
            d.Families.Add(duckling);
            d.Families.Add(Family("gz_grass_pup", "GroundZero", "wolf", 3,
                "草狼崽", "Grass Wolf Pup", 0.7f, 0.75f, 1f, 1f, 1f, 0.78f,
                "EnemyPreset_Animal_Wolf"));
            BestiaryFamily brat = Family("gz_slingshot_brat", "GroundZero", "scav", 3,
                "弹弓顽童", "Slingshot Brat", 0.75f, 0.85f, 1f, 1.25f, 1.15f, 0.88f,
                "EnemyPreset_Scav", "EnemyPreset_Scav_low", "EnemyPreset_Scav_low_ak74");
            Piece(brat, "Helmat", 104); Piece(brat, "Armor", 0); Piece(brat, "FaceMask", 27);
            d.Families.Add(brat);
            return d;
        }

        private static BestiaryBiome Biome(string id, string scene, int order, int tier, bool official, string cn, string en)
        {
            return new BestiaryBiome { Id = id, Scene = scene, Order = order, Tier = tier, Official = official, NameCN = cn, NameEN = en };
        }

        private static BestiaryFamily Family(string id, string biome, string team, int weight,
            string cn, string en, float health, float damage, float speed, float sight, float gunDistance, float scale, params string[] bases)
        {
            var family = new BestiaryFamily { Id = id, Biome = biome, Slot = BestiarySlot.Common, When = BestiaryWhen.Any, Team = team,
                Weight = weight, NameCN = cn, NameEN = en, Health = health, Damage = damage, Speed = speed,
                Sight = sight, GunDistance = gunDistance, Scale = scale };
            family.Bases.AddRange(bases);
            return family;
        }

        private static void Piece(BestiaryFamily family, string slot, int typeId)
        {
            family.Outfit.Add(new BestiaryOutfitPiece { Slot = slot, TypeId = typeId });
        }

        // ---------------- 规范文本（回归比对 JSON 与兜底） ----------------

        internal static string Describe(BestiaryCatalogData d)
        {
            var sb = new StringBuilder();
            CultureInfo c = CultureInfo.InvariantCulture;
            sb.Append("schema=").Append(d.SchemaVersion).Append('\n');
            foreach (BestiaryBiome b in d.Biomes)
            {
                sb.Append("biome ").Append(b.Id).Append('|').Append(b.Scene).Append('|').Append(b.Order).Append('|').Append(b.Tier)
                    .Append('|').Append(b.Official).Append('|').Append(b.NameCN).Append('|').Append(b.NameEN);
                if (b.Wired)
                    sb.Append("|ambient ").Append(b.AliveCap).Append('|').Append(b.NearbyHostileCap)
                        .Append('|').Append(b.SpawnInterval.ToString("R", c)).Append('|').Append(b.FirstDelay.ToString("R", c))
                        .Append('|').Append(b.RingMin.ToString("R", c)).Append('|').Append(b.RingMax.ToString("R", c))
                        .Append('|').Append(b.RecallDistance.ToString("R", c)).Append('|').Append(b.LootBudget);
                sb.Append('\n');
            }
            foreach (BestiaryFamily f in d.Families)
            {
                sb.Append("family ").Append(f.Id).Append('|').Append(f.Biome).Append('|').Append(f.Slot).Append('|').Append(f.When)
                    .Append('|').Append(f.Team).Append('|').Append(f.Weight)
                    .Append('|').Append(f.NameCN).Append('|').Append(f.NameEN)
                    .Append('|').Append(f.Health.ToString("R", c)).Append('|').Append(f.Damage.ToString("R", c))
                    .Append('|').Append(f.Speed.ToString("R", c)).Append('|').Append(f.Sight.ToString("R", c))
                    .Append('|').Append(f.GunDistance.ToString("R", c)).Append('|').Append(f.Scale.ToString("R", c))
                    .Append("|bases ").Append(string.Join(",", f.Bases.ToArray()));
                foreach (BestiaryOutfitPiece p in f.Outfit) sb.Append('|').Append(p.Slot).Append('=').Append(p.TypeId);
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
