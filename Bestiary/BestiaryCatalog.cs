// ============================================================================
// BestiaryCatalog.cs - 鸭科夫百兽志的群系与家族表（纯数据，不引用 Unity）
// ============================================================================
// AGENTS.md §4.8 第 3 层：数据在 Assets/Data/Bestiary.json，经 JsonDataRegistry 读取、BossRushJsonValue 解析；
// 读不到或解析失败时退回 BuiltIn() 硬编码兜底。两份必须一致，执行回归 BestiaryRules 逐字段比对（Describe 的规范文本）。
// 本文件只放数据形状与解析，不碰 UnityEngine：回归夹具直接编译它。读取与日志在 BestiaryData.cs。
// 2026-11-30 改成泰拉瑞亚式环带刷怪（owner 拍板）：官方刷怪根一律不碰，群系只写环带规则 ambient，家族写具名官方底模 bases。
// 同日铺到六张官方图：每图普通 3 种 + 夜行、天气、稀有、精英（带手下）各 1 种；家族另写天气、稀有概率、经验倍率、习性与猎物。
// 兜底 BuiltIn() 在 BestiaryCatalogBuiltIn.cs，按数据表逐条生成。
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

    /// <summary>天气条件：读官方 WeatherManager.GetWeather()（含强制天气）。冬天下雪代替下雨，雨雪都算 Wet；换算见 BestiaryRules.WeatherOf。</summary>
    internal enum BestiaryWeather { Any, Clear, Wet, Storm }

    /// <summary>习性（可组合）：BestiaryEcology 只改官方 AI 的巡逻点、目标与感知，开火、近战、寻路仍是官方行为树。</summary>
    [Flags]
    internal enum BestiaryTrait
    {
        None = 0,
        /// <summary>见人就逃：玩家靠近或挨打就往远处跑，跑的时候不还手。</summary>
        Flee = 1,
        /// <summary>血少就跑：生命掉到一定比例跑一次，跑完回来接着打。</summary>
        Skittish = 2,
        /// <summary>拾尸：去附近新倒下的尸体那里转一圈。</summary>
        Scavenger = 4,
        /// <summary>捕猎：手上没目标时找附近 prey 里的家族下手。</summary>
        Hunter = 8,
        /// <summary>呼救：第一次挨打时叫附近的百兽志同伴一起打打它的人。</summary>
        Caller = 16,
    }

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
        /// <summary>天气条件（天气家族必填，稀有家族可选）；Any 表示不看天气。</summary>
        internal BestiaryWeather Weather;
        /// <summary>写了天气的家族默认只在户外刷；为真时室内也刷（J-Lab 暴风天的漏电变异体）。</summary>
        internal bool Indoor;
        /// <summary>稀有家族这一趟在不在这张图的概率 (0, 1]；其它槽位为 0。一趟最多一只稀有（BestiaryRules.RarePerRaid）。</summary>
        internal float Chance;
        /// <summary>经验倍率，乘在按生命倍率折算过的官方经验上。</summary>
        internal float Exp = 1f;
        internal BestiaryTrait Traits;
        /// <summary>捕猎对象：同群系、阵营不同的家族 id（hunter 必填）。</summary>
        internal readonly List<string> Prey = new List<string>();
        /// <summary>精英带的手下：同群系、同阵营的普通家族，PackMin–PackMax 只（精英必填）。</summary>
        internal string PackFamily;
        internal int PackMin, PackMax;
        /// <summary>专属招式 id（BestiaryAbilityRules.Catalog）：每个家族一条、互不重复（必填）。</summary>
        internal string Ability;

        internal string NameKey { get { return BestiaryCatalog.NameKeyPrefix + Id; } }

        internal bool Has(BestiaryTrait trait) { return (Traits & trait) != 0; }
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

    internal static partial class BestiaryCatalog
    {
        internal const string DataFile = "Bestiary.json";
        internal const int SchemaVersion = 1;
        /// <summary>家族的官方 nameKey 前缀：血条名与官方击杀计数 Count/Kills/{nameKey} 都用它。</summary>
        internal const string NameKeyPrefix = "BossRush_Bestiary_";
        /// <summary>同时存活上限的硬顶：数据表写得再大也不超过它（性能上限之外再兜一层）。</summary>
        internal const int MaxAliveCap = 12;
        /// <summary>精英最多带几个手下；精英加满编手下不能超过群系的同时存活上限。</summary>
        internal const int MaxPack = 3;
        /// <summary>经验倍率上限（稀有 3 倍、精英 2 倍是现行值）。</summary>
        internal const float MaxExp = 5f;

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
                    if (!TryParseWeather(f.GetString("weather", "any"), out family.Weather)) { error = "weather: " + family.Id; return false; }
                    family.Indoor = f.GetBool("indoor", false);
                    family.Chance = f.GetFloat("chance", 0f);
                    family.Exp = f.GetFloat("exp", 1f);
                    foreach (BossRushJsonValue v in f.GetArray("traits"))
                    {
                        BestiaryTrait trait;
                        if (!TryParseTrait(v != null ? v.AsString(null) : null, out trait) || family.Has(trait)) { error = "traits 未知或重复: " + family.Id; return false; }
                        family.Traits |= trait;
                    }
                    foreach (BossRushJsonValue v in f.GetArray("prey")) family.Prey.Add(v != null ? v.AsString(null) : null);
                    BossRushJsonValue pack = f.GetObject("pack");
                    if (pack != null)
                    {
                        family.PackFamily = pack.GetString("family", null);
                        family.PackMin = pack.GetInt("min", 0);
                        family.PackMax = pack.GetInt("max", 0);
                        if (string.IsNullOrEmpty(family.PackFamily)) { error = "pack.family: " + family.Id; return false; }
                    }
                    family.Ability = f.GetString("ability", null);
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

        private static bool TryParseWeather(string text, out BestiaryWeather weather)
        {
            switch (text)
            {
                case "any": weather = BestiaryWeather.Any; return true;
                case "clear": weather = BestiaryWeather.Clear; return true;
                case "wet": weather = BestiaryWeather.Wet; return true;
                case "storm": weather = BestiaryWeather.Storm; return true;
                default: weather = BestiaryWeather.Any; return false;
            }
        }

        private static bool TryParseTrait(string text, out BestiaryTrait trait)
        {
            switch (text)
            {
                case "flee": trait = BestiaryTrait.Flee; return true;
                case "skittish": trait = BestiaryTrait.Skittish; return true;
                case "scavenger": trait = BestiaryTrait.Scavenger; return true;
                case "hunter": trait = BestiaryTrait.Hunter; return true;
                case "caller": trait = BestiaryTrait.Caller; return true;
                default: trait = BestiaryTrait.None; return false;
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
            foreach (BestiaryFamily f in data.Families)
            {
                string invalid = ValidateSlotAndTraits(data, f);
                if (invalid != null) return invalid;
            }
            string abilities = ValidateAbilities(data);
            if (abilities != null) return abilities;
            // 普通槽位是一切的底：接入的群系至少要有一种普通家族，夜里、坏天气里没有对应家族时也有东西刷。
            foreach (BestiaryBiome b in data.Biomes)
            {
                if (!b.Wired) continue;
                bool hasCommon = false;
                foreach (BestiaryFamily f in data.Families)
                    if (f.Slot == BestiarySlot.Common && string.Equals(f.Biome, b.Id, StringComparison.Ordinal)) { hasCommon = true; break; }
                if (!hasCommon) return "接入的群系没有普通家族: " + b.Id;
            }
            return null;
        }

        /// <summary>槽位、天气、稀有、经验、习性、猎物与手下的交叉校验。</summary>
        private static string ValidateSlotAndTraits(BestiaryCatalogData data, BestiaryFamily f)
        {
            if (f.Slot == BestiarySlot.Lair) return "巢穴主（招牌怪物）还没接入: " + f.Id;
            if (f.Slot == BestiarySlot.Night && f.When != BestiaryWhen.Night) return "夜行家族 when 必须是 night: " + f.Id;
            if (f.Slot == BestiarySlot.Weather && f.Weather == BestiaryWeather.Any) return "天气家族必须写 weather: " + f.Id;
            if (f.Weather != BestiaryWeather.Any && f.Slot != BestiarySlot.Weather && f.Slot != BestiarySlot.Rare) return "只有天气与稀有家族能写 weather: " + f.Id;
            if (f.Indoor && f.Weather == BestiaryWeather.Any) return "indoor 只对写了 weather 的家族有意义: " + f.Id;
            if ((f.Slot == BestiarySlot.Rare) != (f.Chance > 0f) || f.Chance > 1f) return "chance 只给稀有家族，范围 (0, 1]: " + f.Id;
            if (f.Exp <= 0f || f.Exp > MaxExp) return "exp 倍率不合法: " + f.Id;
            // 逃跑型整段不还手，和挨打才跑、主动捕猎、喊人互相矛盾。
            if (f.Has(BestiaryTrait.Flee) && f.Has(BestiaryTrait.Skittish | BestiaryTrait.Hunter | BestiaryTrait.Caller))
                return "flee 不和 skittish / hunter / caller 同用: " + f.Id;
            if (f.Has(BestiaryTrait.Hunter) != (f.Prey.Count > 0)) return "hunter 与 prey 必须一起写: " + f.Id;
            var prey = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in f.Prey)
            {
                BestiaryFamily target = data.Family(id);
                // 阵营必须不同：官方伤害按阵营判敌我，同阵营的打不疼。
                if (target == null || target == f || !prey.Add(id)
                    || !string.Equals(target.Biome, f.Biome, StringComparison.Ordinal) || string.Equals(target.Team, f.Team, StringComparison.Ordinal))
                    return "prey 必须是同群系、阵营不同的其它家族且不重复: " + f.Id + " → " + id;
            }
            if ((f.Slot == BestiarySlot.Elite) != (f.PackFamily != null)) return "pack 只给精英，精英必须带 pack: " + f.Id;
            if (f.PackFamily != null)
            {
                BestiaryFamily follower = data.Family(f.PackFamily);
                if (follower == null || follower.Slot != BestiarySlot.Common
                    || !string.Equals(follower.Biome, f.Biome, StringComparison.Ordinal) || !string.Equals(follower.Team, f.Team, StringComparison.Ordinal))
                    return "pack.family 必须是同群系、同阵营的普通家族: " + f.Id;
                if (f.PackMin < 1 || f.PackMax < f.PackMin || f.PackMax > MaxPack) return "pack 只数不合法: " + f.Id;
                BestiaryBiome biome = null;
                foreach (BestiaryBiome b in data.Biomes) if (string.Equals(b.Id, f.Biome, StringComparison.Ordinal)) biome = b;
                if (biome != null && biome.Wired && f.PackMax + 1 > biome.AliveCap) return "精英加满编手下超过群系同时存活上限: " + f.Id;
            }
            else if (f.PackMin != 0 || f.PackMax != 0) return "没有 pack.family 却写了只数: " + f.Id;
            return null;
        }

        /// <summary>招式表自身合法；每个家族都指一条存在的招式、互不重复；号令与照明弹只给精英，伏击不给精英（领队藏起来手下就没人跟）。</summary>
        private static string ValidateAbilities(BestiaryCatalogData data)
        {
            string table = BestiaryAbilityRules.ValidateCatalog();
            if (table != null) return table;
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryFamily f in data.Families)
            {
                BestiaryAbility a = BestiaryAbilityRules.Find(f.Ability);
                if (a == null) return "ability 缺失或不在招式表里: " + f.Id + " → " + f.Ability;
                if (!used.Add(a.Id)) return "ability 一家一条、不能两个家族共用: " + f.Id + " → " + a.Id;
                if (BestiaryAbilityRules.EliteOnly(a.Kind) && f.Slot != BestiarySlot.Elite) return "号令 / 照明弹只给精英: " + f.Id;
                if (a.Kind == BestiaryAbilityKind.Ambush && f.Slot == BestiarySlot.Elite) return "精英不伏击: " + f.Id;
            }
            return null;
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
                sb.Append("|weather ").Append(f.Weather).Append('|').Append(f.Indoor ? "indoor" : "outdoor")
                    .Append("|chance ").Append(f.Chance.ToString("R", c)).Append("|exp ").Append(f.Exp.ToString("R", c))
                    .Append("|traits ").Append(f.Traits).Append("|prey ").Append(string.Join(",", f.Prey.ToArray()))
                    .Append("|pack ").Append(f.PackFamily).Append(':').Append(f.PackMin).Append('-').Append(f.PackMax)
                    .Append("|ability ").Append(f.Ability);
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
