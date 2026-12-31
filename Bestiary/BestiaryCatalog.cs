// ============================================================================
// BestiaryCatalog.cs - 鸭科夫百兽志的群系与家族表（纯数据，不引用 Unity）
// ============================================================================
// AGENTS.md §4.8 第 3 层：数据在 Assets/Data/Bestiary.json，经 JsonDataRegistry 读取、BossRushJsonValue 解析；
// 读不到或解析失败时退回 BuiltIn() 硬编码兜底。两份必须一致，执行回归 BestiaryRules 逐字段比对（Describe 的规范文本）。
// 本文件只放数据形状与解析，不碰 UnityEngine：回归夹具直接编译它。读取与日志在 BestiaryData.cs。
// 2026-11-30 改成泰拉瑞亚式环带刷怪（owner 拍板）：官方刷怪根一律不碰，群系只写环带规则 ambient，家族写具名官方底模 bases。
// 同日铺到六张官方图：每图普通 3 种 + 夜行、天气、稀有、精英（带手下）各 1 种；家族另写天气、稀有概率、经验倍率、习性与猎物。
// 兜底 BuiltIn() 在 BestiaryCatalogBuiltIn.cs，按数据表逐条生成。
// 2026-12-01 P7（计划 6.7）接入三张 Mod 图：潮闸镇、末班编组站和官方图走同一套环带规则；天空岛只认固定出没点 haunts（ValidateHaunts 单列一条）。
// 2026-12-19 owner 拍板改固定栖息地：群系另写 habitat（一趟几处窝、每窝几只）与候选窝址 habitatSites（天空岛用出没点），
//   环带补刷取消，ambient 的环只留给事件、拟态与风痕取点；掉落预算写 999（每只都掉箱）。ValidateHabitats 单列一条。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BossRush
{
    /// <summary>
    /// 家族槽位：每个群系 3 种普通、夜行、天气、稀有、精英与巢穴主（巢穴主是招牌怪物）。
    /// Event 是世界事件专属（赤月夜家族、斥候无人机，P8）：环带挑家族永远不挑它，只由事件点名刷（Bestiary/Events/）。
    /// Mimic 是拟态（P11，每群系一只）：环带也不挑它，每趟开图掷一次、点名刷在一个摆出来的箱子上；和事件家族不同，它有岚染变种。
    /// </summary>
    internal enum BestiarySlot { Common, Night, Weather, Rare, Elite, Lair, Event, Mimic }

    /// <summary>出没时段：官方 TimeOfDayController.AtNight 为真算夜里（22:00 到次日 6:00：反编译源里的 19 / 5 只是字段初值，
    /// 官方预制体的序列化值是 22 和 6，见 SkyIslandNight 的注释）。三张 Mod 图判夜走 SkyIslandNight（计划 6.7）。</summary>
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

    /// <summary>
    /// 自制身体的运动原型（计划第 7 节「招牌怪物」，身体在 Bestiary/Body/）；None 表示用官方模型。
    /// 巢穴主用前五种（官方 AI 停用）；事件家族（赤月夜弹跳团、斥候悬浮）也可以写 body，官方 AI 照常，身体只画外形。
    /// Swarm（群飞）是一团小飞物：养蜂鸭放出来的蜂群由特效库按它画（BestiaryFxSwarm）；走法是群飞的家族（岚雀群 / 星屑萤群，PC2）
    /// 也可以写 swarm 身体，由 BestiaryBody 的 Swarm 原型画（同一套绕转），官方 AI 照常。
    /// </summary>
    internal enum BestiaryBodyKind { None = 0, Bounce, Segmented, Float, Burrow, Stack, Swarm }

    /// <summary>
    /// 巢穴点位（计划 6.2）：官方子场景 ID + 坐标，坐标离线取自 Assets/SpawnPoints 的开阔刷点，写死。
    /// 三张 Mod 图（计划 6.7）的 Scene 写场景包里那张场景的名字（TidegateRaid / LastShiftYardRaid / SkyIslandRaid），坐标离线取自各图导航网格。
    /// </summary>
    internal sealed class BestiaryLairSite
    {
        internal string Id, Scene;
        internal float X, Y, Z, Radius;
    }

    /// <summary>
    /// 天空岛的固定出没点（计划 6.7）：浮岛之间不连通，环带取点大多落在空处，野生家族按岛写固定点、走近才刷（照巢穴的做法），不走环带。
    /// 坐标离线取自 ArtSource/SkyIsland 的导航网格（从出生点走得到的那一片、离岸边与居民留余地），写死；Island 是 layout.json 的岛 id。
    /// </summary>
    internal sealed class BestiaryHauntSite
    {
        internal string Id, Island;
        internal float X, Y, Z;
    }

    /// <summary>
    /// 栖息地候选窝址（2026-12-19 owner 拍板改固定栖息地，取代环带补刷）：官方图离线取自 Assets/SpawnPoints 的全图可走点，
    /// 两张 Mod 图取自作者工程的布局格子（露天、可走、周围开阔），写死；生成脚本 docs/design/bestiary/habitat_sites.py。
    /// 开图时从候选里挑这一趟的几处窝（BestiaryHabitatRules.Plan）。天空岛、望月川不写，用固定出没点当候选。
    /// </summary>
    internal sealed class BestiaryHabitatSite
    {
        internal string Id, Scene;
        internal float X, Y, Z;
    }

    internal sealed class BestiaryBiome
    {
        internal string Id, Scene, NameCN, NameEN;
        internal int Order, Tier;
        internal bool Official;

        // ---- 群系的刷怪规则（数据表 ambient；没有 ambient 时全为 0，表示这个群系还没接入） ----
        /// <summary>事件、拟态、巢穴与代刷的同时存活上限（百兽志自己的只数）；栖息地的窝另算（只数在开图时就定了），只受性能上限挡。</summary>
        internal int AliveCap;
        /// <summary>玩家 BestiaryRules.NearbyRadius 内的敌对角色（官方 + 百兽志）达到这个数，窝里的先不出来。</summary>
        internal int NearbyHostileCap;
        /// <summary>每趟前几只照官方掉尸体箱，之后刷出的不掉箱。2026-12-19 owner 拍板每只都掉箱：数据表写 999（等于不限）。</summary>
        internal int LootBudget;
        /// <summary>进图后先等几秒，窝里的才出来（让官方开局那一波先出完、性能上限先记满）。</summary>
        internal float FirstDelay;
        /// <summary>事件、拟态、风痕在玩家周围取刷点的环（米）；外圈也是走近窝多远窝里的出来。</summary>
        internal float RingMin, RingMax;
        /// <summary>没交手（满血）的跑出这么远、持续 RecallHoldSeconds 就收回。</summary>
        internal float RecallDistance;
        /// <summary>岚潮后（世界阶段 1，按开图快照）同时存活上限加几只、掉落预算换成几只（计划 6.1、名册与经济表 3.5；StormSurgeRules.AliveCapOf / LootBudgetOf）。</summary>
        internal int SurgeAliveBonus, SurgeLootBudget;

        // ---- 栖息地（数据表 habitat 与 habitatSites；2026-12-19 起取代环带补刷） ----
        /// <summary>一趟安几处窝、每窝几只（精英窝是领队加它自己的手下、稀有窝只有它一只）、成员散在窝中心几米内。</summary>
        internal int HabitatCount, HabitatSizeMin, HabitatSizeMax;
        internal float HabitatRadius;
        /// <summary>候选窝址；用固定出没点的群系（天空岛、望月川）不写，出没点就是候选。</summary>
        internal readonly List<BestiaryHabitatSite> HabitatSites = new List<BestiaryHabitatSite>();

        internal bool Wired { get { return AliveCap > 0; } }

        /// <summary>这张图的巢穴（1–2 处，巢穴主是本群系 slot 为 lair 的那个家族）。</summary>
        internal readonly List<BestiaryLairSite> Lairs = new List<BestiaryLairSite>();

        /// <summary>固定出没点（只有天空岛写，见 BestiaryCatalog.HauntOnlyBiome）：有的话这张图不走环带，刷点只认这些点，环的内外圈当走近触发带。</summary>
        internal readonly List<BestiaryHauntSite> Haunts = new List<BestiaryHauntSite>();

        internal bool UsesHaunts { get { return Haunts.Count > 0; } }
    }

    internal sealed class BestiaryOutfitPiece
    {
        internal string Slot;
        internal int TypeId;
    }

    /// <summary>
    /// 捏脸模型家族的官方部件、羽色与五官比例；挂点从实际角色继承。部件写 -1、颜色和比例不写表示沿用官方原样
    /// （丧尸与幽灵只换羽色）；鸭形家族必须写全（<see cref="Complete"/>）。
    /// </summary>
    internal sealed class BestiaryFaceLook
    {
        internal readonly int Hair, Eye, Brow, Bill, Feather, Accent, Beak;
        internal readonly float Head, BillScale, EyeScale;

        internal BestiaryFaceLook(int hair, int eye, int brow, int bill, int feather, int accent, int beak,
            float head, float billScale, float eyeScale)
        {
            Hair = hair;
            Eye = eye;
            Brow = brow;
            Bill = bill;
            Feather = feather;
            Accent = accent;
            Beak = beak;
            Head = head;
            BillScale = billScale;
            EyeScale = eyeScale;
        }

        /// <summary>没写返回 -1（沿用原样），写了但不是 6 位十六进制返回 -2（不合法）。</summary>
        internal static int ReadRgb(BossRushJsonValue face, string key)
        {
            string hex = face.GetString(key, null);
            if (hex == null) return -1;
            return ParseRgb(hex);
        }

        internal static int ParseRgb(string hex)
        {
            int rgb;
            return hex != null && hex.Length == 6 && int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb) ? rgb : -2;
        }

        internal static BestiaryFaceLook Read(BossRushJsonValue face)
        {
            return new BestiaryFaceLook(face.GetInt("hair", -1), face.GetInt("eye", -1), face.GetInt("brow", -1),
                face.GetInt("bill", -1), ReadRgb(face, "feather"), ReadRgb(face, "accent"), ReadRgb(face, "beak"),
                face.GetFloat("head", float.NaN), face.GetFloat("billScale", float.NaN), face.GetFloat("eyeScale", float.NaN));
        }

        internal static bool Keep(float value) { return float.IsNaN(value); }

        /// <summary>羽色必写；其余要么沿用（-1 / NaN），要么在范围内。</summary>
        internal bool Valid
        {
            get
            {
                return Feather >= 0 && Hair >= -1 && Eye >= -1 && Brow >= -1 && Bill >= -1 && Accent >= -1 && Beak >= -1
                    && (Keep(Head) || Head >= -.4f && Head <= .4f) && (Keep(BillScale) || BillScale >= .5f && BillScale <= 2f)
                    && (Keep(EyeScale) || EyeScale >= .5f && EyeScale <= 2f);
            }
        }

        /// <summary>部件、颜色、比例全写了（鸭形家族的要求）。</summary>
        internal bool Complete
        {
            get
            {
                return Valid && Hair >= 0 && Eye >= 0 && Brow >= 0 && Bill >= 0 && Accent >= 0 && Beak >= 0
                    && !Keep(Head) && !Keep(BillScale) && !Keep(EyeScale);
            }
        }

        internal void Describe(StringBuilder sb, CultureInfo culture)
        {
            sb.Append("|face ").Append(Hair).Append('/').Append(Eye).Append('/').Append(Brow).Append('/').Append(Bill)
                .Append('/').Append(Feather).Append('/').Append(Accent).Append('/').Append(Beak)
                .Append('/').Append(Head.ToString("R", culture)).Append('/').Append(BillScale.ToString("R", culture))
                .Append('/').Append(EyeScale.ToString("R", culture));
        }
    }

    /// <summary>
    /// 官方熊、狼的毛皮调色板：贴图 8 列 × 2 行色块，这里给前 4 列（两行同色），其余列（嘴、牙、眼）沿用官方原色。
    /// 熊的主毛在第 2 列，狼在第 3 列（按网格三角面积量过，见 BestiaryAppearance）。
    /// </summary>
    internal sealed class BestiaryFurLook
    {
        internal const int Cells = 4;
        internal readonly int[] Colors;

        internal BestiaryFurLook(params int[] colors) { Colors = colors; }

        internal static BestiaryFurLook Read(BossRushJsonValue fur)
        {
            var colors = new List<int>();
            foreach (BossRushJsonValue v in fur.GetArray("colors"))
                colors.Add(BestiaryFaceLook.ParseRgb(v != null ? v.AsString(null) : null));
            return new BestiaryFurLook(colors.ToArray());
        }

        internal bool Valid
        {
            get
            {
                if (Colors == null || Colors.Length != Cells) return false;
                foreach (int c in Colors) if (c < 0) return false;
                return true;
            }
        }

        internal void Describe(StringBuilder sb)
        {
            sb.Append("|fur");
            foreach (int c in Colors) sb.Append(' ').Append(c);
        }
    }

    internal sealed class BestiaryFamily
    {
        internal string Id, Biome, Team, NameCN, NameEN;
        internal BestiaryFaceLook Face;
        internal BestiaryFurLook Fur;
        /// <summary>机器蛛机身的 _Tint（RGB；-1 不换）。</summary>
        internal int Tint = -1;
        internal BestiarySlot Slot;
        internal BestiaryWhen When;
        /// <summary>同一群系内按权重抽家族（本趟还没刷过的家族优先，见 BestiaryRules.PreferUnseen）。</summary>
        internal int Weight;
        internal float Health, Damage, Speed, Sight, GunDistance, Scale;
        /// <summary>官方底模（官方 preset 资源名）；每刷一只按散列挑一个，保留官方武器的多样性。</summary>
        internal readonly List<string> Bases = new List<string>();
        internal readonly List<BestiaryOutfitPiece> Outfit = new List<BestiaryOutfitPiece>();
        /// <summary>手里固定拿的官方武器 TypeID（白名单见 BestiaryWeaponRules）；0 = 保留官方预设的随机武器。</summary>
        internal int Weapon;
        /// <summary>招牌件：只挂模型到官方插槽（BestiaryCatalogProps.cs、运行时 BestiaryProps），0–3 件。</summary>
        internal readonly List<BestiaryPropLook> Props = new List<BestiaryPropLook>();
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
        /// <summary>走法 id（BestiaryMechanicRules.Gaits）；数据表不写按步兵。</summary>
        internal string Gait = BestiaryMechanicRules.DefaultGait;
        /// <summary>被动词条 id（BestiaryMechanicRules.Affixes），0–MaxAffixes 条、不重复。</summary>
        internal readonly List<string> Affixes = new List<string>();
        /// <summary>巢穴主的运动原型（只给 lair，必填）。</summary>
        internal BestiaryBodyKind Body;

        // null 是全天池。第二池的两份候选在每次选取时检查当下天气和昼夜。
        internal bool? LateVisitor;
        internal BestiaryFamily Visit(float rareFactor, float eliteFactor, bool? late = null)
        {
            // 名称、出处、旗帜与掉落身份沿用原家族。只改本趟权重与阵营。
            var copy = (BestiaryFamily)MemberwiseClone();
            copy.Team = "wolf";
            copy.LateVisitor = late;
            if (Slot == BestiarySlot.Rare) copy.Chance *= rareFactor;
            if (Slot == BestiarySlot.Elite) copy.Weight = Math.Max(1, (int)Math.Round(Weight * eliteFactor));
            return copy;
        }

        internal string NameKey { get { return BestiaryCatalog.NameKeyPrefix + Id; } }

        internal bool Has(BestiaryTrait trait) { return (Traits & trait) != 0; }

        /// <summary>
        /// 这一趟换一条招式的副本（风痕按群系借招，PC2：BestiaryRaid 构造时换进本趟家族表）。其余字段同一份，列表共用（只读）；
        /// 数据表与图鉴仍读原件。
        /// </summary>
        internal BestiaryFamily WithAbility(string ability)
        {
            var copy = (BestiaryFamily)MemberwiseClone();
            copy.Ability = ability;
            return copy;
        }
    }

    /// <summary>岚潮后挑家族时先按天气掷是不是岚染（计划 6.1 Q1；数据表 stormVariant，StormSurgeRules.StormChance 读）。</summary>
    internal sealed class BestiaryStormRatios
    {
        internal float Clear, Wet, Storm;
    }

    internal sealed class BestiaryCatalogData
    {
        internal int SchemaVersion;
        internal readonly BestiaryStormRatios StormRatios = new BestiaryStormRatios();
        internal readonly List<BestiaryBiome> Biomes = new List<BestiaryBiome>();
        internal readonly List<BestiaryFamily> Families = new List<BestiaryFamily>();
        /// <summary>小动物（P9，单列在 critters 数组里，不是家族；见 Bestiary/Critters/BestiaryCritterCatalog.cs）。</summary>
        internal readonly List<BestiaryCritter> Critters = new List<BestiaryCritter>();

        // 访客图只在本次会话内挂接。不可追加到按序号排物品的 Biomes 列表。
        private readonly Dictionary<string,BossRushJsonValue> visitorMaps =
            new Dictionary<string,BossRushJsonValue>(StringComparer.Ordinal);

        internal BossRushJsonValue VisitorConfig
        {
            get { return VisitorFor("BossRush_Moonwatch"); }
            set { if(value!=null) AddVisitor(value); }
        }

        internal BossRushJsonValue VisitorFor(string scene)
        {
            BossRushJsonValue config;
            return scene!=null && visitorMaps.TryGetValue(scene,out config)?config:null;
        }

        internal bool AddVisitor(BossRushJsonValue config)
        {
            var scene=config?.GetString("scene","");
            var id=config?.GetString("id",scene=="BossRush_Moonwatch"?"Moonwatch":"");
            if(string.IsNullOrEmpty(scene) || string.IsNullOrEmpty(id) || visitorMaps.ContainsKey(scene))return false;
            foreach(var previous in visitorMaps.Values)if(previous.GetString("id","Moonwatch")==id)return false;
            visitorMaps.Add(scene,config);
            return true;
        }
        internal BestiaryBiome Visiting { get; set; }
        internal readonly List<BestiaryFamily> Visitors = new List<BestiaryFamily>();

        internal BestiaryBiome BiomeForScene(string sceneId)
        {
            if (Visiting != null && Visiting.Scene == sceneId) return Visiting;
            if (string.IsNullOrEmpty(sceneId)) return null;
            for (int i = 0; i < Biomes.Count; i++)
                if (string.Equals(Biomes[i].Scene, sceneId, StringComparison.Ordinal)) return Biomes[i];
            return null;
        }

        internal void FamiliesOf(string biomeId, List<BestiaryFamily> result)
        {
            result.Clear();
            if (Visiting != null && Visiting.Id == biomeId) { result.AddRange(Visitors); return; }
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
        /// <summary>全图共用的事件家族写的 biome（斥候无人机 all_scout_drone）；只许事件槽位。</summary>
        internal const string SharedBiome = "all";
        /// <summary>群飞走法的 id（BestiaryMechanicRules.Gaits）：这种走法的家族可以写 swarm 身体（PC2）。</summary>
        internal const string SwarmGait = "swarm";
        /// <summary>同时存活上限的硬顶：数据表写得再大也不超过它（性能上限之外再兜一层）。</summary>
        internal const int MaxAliveCap = 12;
        /// <summary>精英最多带几个手下；精英加满编手下不能超过群系的同时存活上限。</summary>
        internal const int MaxPack = 3;
        /// <summary>经验倍率上限（稀有 3 倍、精英 2 倍是现行值）。</summary>
        internal const float MaxExp = 5f;
        /// <summary>每张图的巢穴处数上限（计划 6.2：1–2 处）与巢穴半径范围（米）。</summary>
        internal const int MaxLairsPerBiome = 2;
        internal const float MinLairRadius = 10f, MaxLairRadius = 30f;
        /// <summary>岚潮后同时存活最多加几只（名册与经济表 3.5：各图 +2、风暴区 +3）。</summary>
        internal const int MaxSurgeAliveBonus = 3;
        /// <summary>栖息地：一趟至多几处窝、每窝至多几只、成员散布半径范围（米）、候选窝址至多几处。</summary>
        internal const int MaxHabitats = 6, MaxNestSize = 6, MaxHabitatSites = 32;
        internal const float MinHabitatRadius = 3f, MaxHabitatRadius = 15f;
        /// <summary>
        /// 只认固定出没点、不走环带的群系（计划 6.7）：天空岛只有 4 个家族、没有精英，浮岛之间不连通；
        /// 结构校验给它单列这一条规则（ValidateHaunts），不整体放宽别的群系。
        /// </summary>
        internal const string HauntOnlyBiome = "SkyIsland";
        internal const int MaxHauntsPerBiome = 32;

        // ---------------- 解析 ----------------

        internal static BestiaryCatalogData LoadOrFallback(string json, out string error)
        {
            BestiaryCatalogData data;
            if (json == null) error = "文件缺失";
            else if (TryParse(json, out data, out error)) return data;
            return BuiltIn();
        }

        internal static bool TryParse(string json, out BestiaryCatalogData data, out string error)
        {
            data = null;
            BossRushJsonValue root;
            if (!BossRushJsonParser.TryParse(json, out root, out error)) return false;
            try
            {
                int version;
                if (!root.TryGetInt("schemaVersion", out version)) { error = "schemaVersion 不是整数"; return false; }
                var result = new BestiaryCatalogData { SchemaVersion = version };
                List<BossRushJsonValue> visits;
                if (!root.TryGetArray("visitorMap", out visits)) result.VisitorConfig = root.GetObject("visitorMap");
                else foreach (var config in visits)
                    if (!result.AddVisitor(config)) { error = "visitorMap 缺少或重复场景或标识"; return false; }
                if (result.SchemaVersion != SchemaVersion) { error = "schemaVersion=" + result.SchemaVersion; return false; }
                List<BossRushJsonValue> biomes, families, critters;
                if (!root.TryGetArray("biomes", out biomes) || biomes.Count == 0) { error = "biomes 必须是非空数组"; return false; }
                if (!root.TryGetArray("families", out families) || families.Count == 0) { error = "families 必须是非空数组"; return false; }
                if (!root.TryGetArray("critters", out critters) || critters.Count == 0) { error = "critters 必须是非空数组"; return false; }
                BossRushJsonValue storm = root.GetObject("stormVariant");
                if (storm == null) { error = "stormVariant"; return false; }
                result.StormRatios.Clear = storm.GetFloat("clear", -1f);
                result.StormRatios.Wet = storm.GetFloat("wet", -1f);
                result.StormRatios.Storm = storm.GetFloat("storm", -1f);
                foreach (BossRushJsonValue b in biomes)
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
                        biome.FirstDelay = ambient.GetFloat("firstDelay", -1f);
                        biome.RingMin = ambient.GetFloat("ringMin", 0f);
                        biome.RingMax = ambient.GetFloat("ringMax", 0f);
                        biome.RecallDistance = ambient.GetFloat("recallDistance", 0f);
                        biome.SurgeAliveBonus = ambient.GetInt("surgeAliveBonus", -1);
                        biome.SurgeLootBudget = ambient.GetInt("surgeLootBudget", -1);
                        if (biome.AliveCap <= 0) { error = "ambient.aliveCap: " + biome.Id; return false; }
                    }
                    foreach (BossRushJsonValue l in b.GetArray("lairs"))
                        biome.Lairs.Add(new BestiaryLairSite
                        {
                            Id = l.GetString("id", null), Scene = l.GetString("scene", null),
                            X = l.GetFloat("x", float.NaN), Y = l.GetFloat("y", float.NaN), Z = l.GetFloat("z", float.NaN), Radius = l.GetFloat("radius", 0f),
                        });
                    foreach (BossRushJsonValue h in b.GetArray("haunts"))
                        biome.Haunts.Add(new BestiaryHauntSite
                        {
                            Id = h.GetString("id", null), Island = h.GetString("island", null),
                            X = h.GetFloat("x", float.NaN), Y = h.GetFloat("y", float.NaN), Z = h.GetFloat("z", float.NaN),
                        });
                    BossRushJsonValue habitat = b.GetObject("habitat");
                    if (habitat != null)
                    {
                        biome.HabitatCount = habitat.GetInt("count", 0);
                        biome.HabitatSizeMin = habitat.GetInt("sizeMin", 0);
                        biome.HabitatSizeMax = habitat.GetInt("sizeMax", 0);
                        biome.HabitatRadius = habitat.GetFloat("radius", 0f);
                    }
                    foreach (BossRushJsonValue s in b.GetArray("habitatSites"))
                        biome.HabitatSites.Add(new BestiaryHabitatSite
                        {
                            Id = s.GetString("id", null), Scene = s.GetString("scene", null),
                            X = s.GetFloat("x", float.NaN), Y = s.GetFloat("y", float.NaN), Z = s.GetFloat("z", float.NaN),
                        });
                    result.Biomes.Add(biome);
                }
                foreach (BossRushJsonValue f in families)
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
                    BossRushJsonValue face = f.GetObject("face");
                    if (face == null && f.Properties.Exists(p => p.Name == "face"))
                    {
                        error = "face 必须是对象: " + family.Id;
                        return false;
                    }
                    family.Face = face == null ? BuiltInFace(family.Id) : BestiaryFaceLook.Read(face);
                    BossRushJsonValue fur = f.GetObject("fur");
                    if (fur == null && f.Properties.Exists(p => p.Name == "fur"))
                    {
                        error = "fur 必须是对象: " + family.Id;
                        return false;
                    }
                    family.Fur = fur == null ? BuiltInFur(family.Id) : BestiaryFurLook.Read(fur);
                    family.Tint = f.Properties.Exists(p => p.Name == "tint") ? BestiaryFaceLook.ParseRgb(f.GetString("tint", null)) : BuiltInTint(family.Id);
                    foreach (BossRushJsonValue v in f.GetArray("bases")) family.Bases.Add(v != null ? v.AsString(null) : null);
                    family.Weapon = f.Properties.Exists(p => p.Name == "weapon") ? f.GetInt("weapon", -1) : BuiltInWeapon(family.Id);
                    List<BestiaryPropLook> props = ReadProps(f, family.Id, out error);
                    if (error != null) return false;
                    if (props == null) props = BuiltInProps(family.Id);
                    if (props != null) family.Props.AddRange(props);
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
                    family.Gait = f.GetString("gait", BestiaryMechanicRules.DefaultGait);
                    foreach (BossRushJsonValue v in f.GetArray("affixes")) family.Affixes.Add(v != null ? v.AsString(null) : null);
                    if (!TryParseBody(f.GetString("body", "none"), out family.Body)) { error = "body: " + family.Id; return false; }
                    result.Families.Add(family);
                }
                if (!TryParseCritters(critters, result, out error)) return false;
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
                case "event": slot = BestiarySlot.Event; return true;
                case "mimic": slot = BestiarySlot.Mimic; return true;
                default: slot = BestiarySlot.Common; return false;
            }
        }

        private static bool TryParseBody(string text, out BestiaryBodyKind body)
        {
            switch (text)
            {
                case "none": body = BestiaryBodyKind.None; return true;
                case "bounce": body = BestiaryBodyKind.Bounce; return true;
                case "segmented": body = BestiaryBodyKind.Segmented; return true;
                case "float": body = BestiaryBodyKind.Float; return true;
                case "burrow": body = BestiaryBodyKind.Burrow; return true;
                case "stack": body = BestiaryBodyKind.Stack; return true;
                case "swarm": body = BestiaryBodyKind.Swarm; return true;
                default: body = BestiaryBodyKind.None; return false;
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
                // 三张 Mod 图（计划 6.7）：潮闸镇、末班编组站和官方图走同一套环带规则；天空岛只认固定出没点（ValidateHaunts 单列），
                // 环的内外圈当走近触发带、收回距离照用，所以这几条范围对它一样成立。
                if (b.AliveCap > MaxAliveCap || b.NearbyHostileCap <= 0) return "biome 存活上限或附近敌对上限不合法: " + b.Id;
                if (b.FirstDelay < 0f || b.LootBudget < 0) return "biome 首次延迟或掉落预算不合法: " + b.Id;
                // 刷怪环：不近于官方刷怪根的 25 m；收回距离在环外、且不超过官方 100 m 距离休眠（百兽志怪不会在官方本该休眠的地方还醒着）。
                if (b.RingMin < BestiaryRules.OfficialMinSpawnDistance || b.RingMax <= b.RingMin
                    || b.RecallDistance <= b.RingMax || b.RecallDistance > BestiaryRules.SleepDistance)
                    return "biome 刷怪环或收回距离不合法: " + b.Id;
                // 岚潮后：只加 0–3 只（加完仍由 StormSurgeRules.AliveCapOf 夹在硬顶 12 以内）；掉落预算只增不减
                // （计划 6.1：都在 BestiaryCeiling 之下，不放宽性能上限）。
                if (b.SurgeAliveBonus < 0 || b.SurgeAliveBonus > MaxSurgeAliveBonus) return "biome 岚潮后同时存活加成不合法: " + b.Id;
                if (b.SurgeLootBudget < b.LootBudget) return "biome 岚潮后掉落预算不能少于翻转前: " + b.Id;
            }
            BestiaryStormRatios r = data.StormRatios;
            if (!(r.Clear >= StormSurgeRules.ClearMin && r.Clear <= StormSurgeRules.ClearMax) || !(r.Wet >= StormSurgeRules.WetMin && r.Wet <= StormSurgeRules.WetMax)
                || r.Storm != 1f || r.Clear > r.Wet)
                return "stormVariant 岚染比例超出范围（晴约三成、雨雪约五成、暴风全是）";
            var familyIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryFamily f in data.Families)
            {
                if (string.IsNullOrEmpty(f.Id) || !familyIds.Add(f.Id)) return "family id 缺失或重复: " + f.Id;
                // 全图共用的事件家族（斥候无人机）写 biome "all"：只许事件槽位，每张接入的图都会把它加进本趟家族表（BestiaryRaidEvents）。
                bool shared = string.Equals(f.Biome, SharedBiome, StringComparison.Ordinal);
                if (shared ? f.Slot != BestiarySlot.Event : !biomeIds.Contains(f.Biome ?? string.Empty)) return "family 的群系不存在: " + f.Id;
                if (string.IsNullOrEmpty(f.NameCN) || string.IsNullOrEmpty(f.NameEN)) return "family 缺名字: " + f.Id;
                if (f.Bases.Count == 0 || string.IsNullOrEmpty(f.Team)) return "family 缺底模或阵营: " + f.Id;
                var bases = new HashSet<string>(StringComparer.Ordinal);
                foreach (string name in f.Bases)
                    if (string.IsNullOrEmpty(name) || !bases.Add(name)) return "family 底模缺名字或重复: " + f.Id;
                string lookError = ValidateLook(f);
                if (lookError != null) return lookError;
                string propError = ValidateProps(f);
                if (propError != null) return propError;
                string weaponError = BestiaryWeaponRules.Validate(f);
                if (weaponError != null) return weaponError;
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
            string mechanics = ValidateMechanics(data);
            if (mechanics != null) return mechanics;
            string lairs = ValidateLairs(data);
            if (lairs != null) return lairs;
            string haunts = ValidateHaunts(data);
            if (haunts != null) return haunts;
            string habitats = ValidateHabitats(data);
            if (habitats != null) return habitats;
            string critters = ValidateCritters(data);
            if (critters != null) return critters;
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
            // 巢穴主：身体自制（五种运动原型之一）；其它槽位只有事件家族能写 body（官方 AI 照常，身体只画外形）；群飞身体不给巢穴主。
            // 走法是群飞的家族（PC2）也能写群飞身体；群飞身体只给群飞走法（事件家族除外）。
            bool swarmBody = f.Body == BestiaryBodyKind.Swarm && string.Equals(f.Gait, SwarmGait, StringComparison.Ordinal);
            if (f.Slot == BestiarySlot.Lair ? f.Body == BestiaryBodyKind.None || f.Body == BestiaryBodyKind.Swarm
                : f.Body != BestiaryBodyKind.None && f.Slot != BestiarySlot.Event && !swarmBody)
                return "body 只给巢穴主与事件家族（群飞走法的家族可写 swarm），巢穴主必须写 body: " + f.Id;
            // 拟态（P11）：走法必须是 mimic，反过来 mimic 走法也只给拟态；不挑时段（装成箱子一直在）。
            if ((f.Slot == BestiarySlot.Mimic) != string.Equals(f.Gait, "mimic", StringComparison.Ordinal)) return "拟态槽位与 mimic 走法必须一起写: " + f.Id;
            if (f.Slot == BestiarySlot.Mimic && f.When != BestiaryWhen.Any) return "拟态 when 必须是 any: " + f.Id;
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
            bool leads = f.Slot == BestiarySlot.Elite || f.Slot == BestiarySlot.Lair;
            if (leads != (f.PackFamily != null)) return "pack 只给精英与巢穴主，两者必须带 pack: " + f.Id;
            if (f.PackFamily != null)
            {
                BestiaryFamily follower = data.Family(f.PackFamily);
                if (follower == null || follower.Slot != BestiarySlot.Common
                    || !string.Equals(follower.Biome, f.Biome, StringComparison.Ordinal) || !string.Equals(follower.Team, f.Team, StringComparison.Ordinal))
                    return "pack.family 必须是同群系、同阵营的普通家族: " + f.Id;
                if (f.PackMin < 1 || f.PackMax < f.PackMin || f.PackMax > MaxPack) return "pack 只数不合法: " + f.Id;
                BestiaryBiome biome = null;
                foreach (BestiaryBiome b in data.Biomes) if (string.Equals(b.Id, f.Biome, StringComparison.Ordinal)) biome = b;
                if (biome != null && biome.Wired && f.PackMax + 1 > biome.AliveCap) return "精英 / 巢穴主加满编手下超过群系同时存活上限: " + f.Id;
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

        /// <summary>
        /// 巢穴（计划 6.2）：每个群系至多一个巢穴主；有巢穴点位的群系必须有巢穴主；点位 1–2 处、id 全表唯一、写了子场景与坐标、半径在范围里。
        /// 巢穴主的身体自制、官方 AI 停用，招式只能用不靠官方移动的几类（不冲撞、不伏击、不闪现、不号令、不照明、不狂暴）。
        /// </summary>
        private static string ValidateLairs(BestiaryCatalogData data)
        {
            var siteIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryBiome b in data.Biomes)
            {
                int bosses = 0;
                foreach (BestiaryFamily f in data.Families)
                    if (f.Slot == BestiarySlot.Lair && string.Equals(f.Biome, b.Id, StringComparison.Ordinal)) bosses++;
                if (bosses > 1) return "一个群系至多一个巢穴主: " + b.Id;
                if (b.Lairs.Count > MaxLairsPerBiome) return "巢穴每图至多 " + MaxLairsPerBiome + " 处: " + b.Id;
                if (b.Lairs.Count > 0 && bosses == 0) return "有巢穴点位却没有巢穴主: " + b.Id;
                foreach (BestiaryLairSite s in b.Lairs)
                {
                    if (string.IsNullOrEmpty(s.Id) || !siteIds.Add(s.Id)) return "巢穴 id 缺失或重复: " + b.Id + " → " + s.Id;
                    if (string.IsNullOrEmpty(s.Scene)) return "巢穴缺子场景: " + s.Id;
                    if (float.IsNaN(s.X) || float.IsNaN(s.Y) || float.IsNaN(s.Z)) return "巢穴缺坐标: " + s.Id;
                    if (s.Radius < MinLairRadius || s.Radius > MaxLairRadius) return "巢穴半径不合法: " + s.Id;
                }
            }
            foreach (BestiaryFamily f in data.Families)
            {
                if (f.Slot != BestiarySlot.Lair) continue;
                BestiaryAbility a = BestiaryAbilityRules.Find(f.Ability);
                if (a == null) continue;
                switch (a.Kind)
                {
                    case BestiaryAbilityKind.Rush:
                    case BestiaryAbilityKind.Ambush:
                    case BestiaryAbilityKind.Blink:
                    case BestiaryAbilityKind.Command:
                    case BestiaryAbilityKind.Flare:
                    case BestiaryAbilityKind.Frenzy:
                        return "巢穴主的身体自制，招式不能靠官方移动或号令: " + f.Id + " → " + a.Id;
                }
            }
            return null;
        }

        /// <summary>
        /// 固定出没点（计划 6.7，天空岛单列的一条规则）：只有 HauntOnlyBiome 能写；它不是官方图，接入时必须写（它不走环带，没有点就一只也刷不出）；
        /// 至多 MaxHauntsPerBiome 处，id 全表唯一（也不和巢穴点同名），写了岛与坐标。别的群系（含潮闸镇、末班编组站）一处都不许写。
        /// </summary>
        private static string ValidateHaunts(BestiaryCatalogData data)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryBiome b in data.Biomes)
                foreach (BestiaryLairSite s in b.Lairs)
                    if (!string.IsNullOrEmpty(s.Id)) ids.Add(s.Id);
            foreach (BestiaryBiome b in data.Biomes)
            {
                if (!string.Equals(b.Id, HauntOnlyBiome, StringComparison.Ordinal))
                {
                    if (b.Haunts.Count > 0) return "固定出没点只给天空岛，别的图走环带: " + b.Id;
                    continue;
                }
                if (b.Official) return "只认固定出没点的群系不能是官方图: " + b.Id;
                if (b.Wired && b.Haunts.Count == 0) return "天空岛不走环带，接入时必须写固定出没点: " + b.Id;
                if (b.Haunts.Count > MaxHauntsPerBiome) return "固定出没点每图至多 " + MaxHauntsPerBiome + " 处: " + b.Id;
                foreach (BestiaryHauntSite h in b.Haunts)
                {
                    if (string.IsNullOrEmpty(h.Id) || !ids.Add(h.Id)) return "出没点 id 缺失或重复: " + b.Id + " → " + h.Id;
                    if (string.IsNullOrEmpty(h.Island)) return "出没点缺岛: " + h.Id;
                    if (float.IsNaN(h.X) || float.IsNaN(h.Y) || float.IsNaN(h.Z)) return "出没点缺坐标: " + h.Id;
                }
            }
            return null;
        }

        /// <summary>
        /// 栖息地（2026-12-19）：接入的群系一趟 1–MaxHabitats 处窝、每窝 1–MaxNestSize 只、散布半径在范围里；
        /// 候选窝址不少于一趟的窝数（用出没点的天空岛数出没点，且不另写候选），id 全表唯一（也不和巢穴、出没点同名），写了子场景与坐标。
        /// 没接入的群系一处都不许写。
        /// </summary>
        private static string ValidateHabitats(BestiaryCatalogData data)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryBiome b in data.Biomes)
            {
                foreach (BestiaryLairSite s in b.Lairs) if (!string.IsNullOrEmpty(s.Id)) ids.Add(s.Id);
                foreach (BestiaryHauntSite h in b.Haunts) if (!string.IsNullOrEmpty(h.Id)) ids.Add(h.Id);
            }
            foreach (BestiaryBiome b in data.Biomes)
            {
                if (!b.Wired)
                {
                    if (b.HabitatCount != 0 || b.HabitatSites.Count > 0) return "没接入的群系不能写栖息地: " + b.Id;
                    continue;
                }
                if (b.HabitatCount < 1 || b.HabitatCount > MaxHabitats) return "栖息地窝数不合法: " + b.Id;
                if (b.HabitatSizeMin < 1 || b.HabitatSizeMax < b.HabitatSizeMin || b.HabitatSizeMax > MaxNestSize) return "每窝只数不合法: " + b.Id;
                if (!(b.HabitatRadius >= MinHabitatRadius && b.HabitatRadius <= MaxHabitatRadius)) return "窝的散布半径不合法: " + b.Id;
                if (b.UsesHaunts && b.HabitatSites.Count > 0) return "用固定出没点当窝址的群系不另写候选窝址: " + b.Id;
                if (b.HabitatSites.Count > MaxHabitatSites) return "候选窝址每图至多 " + MaxHabitatSites + " 处: " + b.Id;
                int candidates = b.UsesHaunts ? b.Haunts.Count : b.HabitatSites.Count;
                if (candidates < b.HabitatCount) return "候选窝址比一趟的窝数少: " + b.Id;
                foreach (BestiaryHabitatSite s in b.HabitatSites)
                {
                    if (string.IsNullOrEmpty(s.Id) || !ids.Add(s.Id)) return "窝址 id 缺失或重复: " + b.Id + " → " + s.Id;
                    if (string.IsNullOrEmpty(s.Scene)) return "窝址缺子场景: " + s.Id;
                    if (float.IsNaN(s.X) || float.IsNaN(s.Y) || float.IsNaN(s.Z)) return "窝址缺坐标: " + s.Id;
                }
            }
            return null;
        }

        /// <summary>机制库两张表自身合法；每个家族的走法、词条都在表里，词条不重复、不超过 MaxAffixes 条。</summary>
        private static string ValidateMechanics(BestiaryCatalogData data)
        {
            string table = BestiaryMechanicRules.ValidateTables();
            if (table != null) return table;
            foreach (BestiaryFamily f in data.Families)
            {
                if (BestiaryMechanicRules.FindGait(f.Gait) == null) return "gait 不在走法表里: " + f.Id + " → " + f.Gait;
                if (f.Affixes.Count > BestiaryMechanicRules.MaxAffixes) return "affixes 最多 " + BestiaryMechanicRules.MaxAffixes + " 条: " + f.Id;
                for (int i = 0; i < f.Affixes.Count; i++)
                {
                    if (BestiaryMechanicRules.FindAffix(f.Affixes[i]) == null) return "affixes 不在词条表里: " + f.Id + " → " + f.Affixes[i];
                    for (int j = 0; j < i; j++)
                        if (string.Equals(f.Affixes[i], f.Affixes[j], StringComparison.Ordinal)) return "affixes 重复: " + f.Id;
                }
            }
            return null;
        }

        // ---------------- 规范文本（回归比对 JSON 与兜底） ----------------

        // 外形字段只认对应的官方模型：捏脸要 CustomFaceInstance（拾荒者、USEC、丧尸、幽灵），毛皮要熊或狼的调色板，换色要机器蛛。
        internal static bool DuckBase(string name)
        {
            return name.StartsWith("EnemyPreset_Scav", StringComparison.Ordinal) || name.StartsWith("EnemyPreset_USEC", StringComparison.Ordinal);
        }

        internal static bool FaceBase(string name)
        {
            return DuckBase(name) || name.StartsWith("EnemyPreset_Zombie", StringComparison.Ordinal) || name == "EnemyPreset_Animal_Ghost";
        }

        internal static bool BearBase(string name) { return name.StartsWith("EnemyPreset_Animal_Bear", StringComparison.Ordinal); }
        internal static bool WolfBase(string name) { return name.StartsWith("EnemyPreset_Animal_Wolf", StringComparison.Ordinal); }
        internal static bool SpiderBase(string name) { return name.StartsWith("EnemyPreset_Spider", StringComparison.Ordinal); }

        private static string ValidateLook(BestiaryFamily f)
        {
            if (f.Face != null)
            {
                if (!f.Face.Valid) return "family 捏脸参数不合法: " + f.Id;
                foreach (string name in f.Bases)
                {
                    if (!FaceBase(name)) return "family 捏脸需要捏脸模型底模: " + f.Id;
                    if (DuckBase(name) && !f.Face.Complete) return "family 鸭形家族的捏脸必须写全: " + f.Id;
                }
            }
            if (f.Fur != null)
            {
                if (!f.Fur.Valid) return "family 毛皮参数不合法: " + f.Id;
                if (!f.Bases.TrueForAll(BearBase) && !f.Bases.TrueForAll(WolfBase)) return "family 毛皮需要同为熊或同为狼的底模: " + f.Id;
            }
            if (f.Tint < -1) return "family 换色不合法: " + f.Id;
            if (f.Tint >= 0 && !f.Bases.TrueForAll(SpiderBase)) return "family 换色需要机器蛛底模: " + f.Id;
            return null;
        }

        internal static string Describe(BestiaryCatalogData d)
        {
            var sb = new StringBuilder();
            CultureInfo c = CultureInfo.InvariantCulture;
            sb.Append("schema=").Append(d.SchemaVersion).Append('\n');
            sb.Append("stormVariant ").Append(d.StormRatios.Clear.ToString("R", c)).Append('|').Append(d.StormRatios.Wet.ToString("R", c))
                .Append('|').Append(d.StormRatios.Storm.ToString("R", c)).Append('\n');
            foreach (BestiaryBiome b in d.Biomes)
            {
                sb.Append("biome ").Append(b.Id).Append('|').Append(b.Scene).Append('|').Append(b.Order).Append('|').Append(b.Tier)
                    .Append('|').Append(b.Official).Append('|').Append(b.NameCN).Append('|').Append(b.NameEN);
                if (b.Wired)
                    sb.Append("|ambient ").Append(b.AliveCap).Append('|').Append(b.NearbyHostileCap)
                        .Append('|').Append(b.FirstDelay.ToString("R", c))
                        .Append('|').Append(b.RingMin.ToString("R", c)).Append('|').Append(b.RingMax.ToString("R", c))
                        .Append('|').Append(b.RecallDistance.ToString("R", c)).Append('|').Append(b.LootBudget)
                        .Append("|surge +").Append(b.SurgeAliveBonus).Append('|').Append(b.SurgeLootBudget)
                        .Append("|habitat ").Append(b.HabitatCount).Append('|').Append(b.HabitatSizeMin).Append('|').Append(b.HabitatSizeMax)
                        .Append('|').Append(b.HabitatRadius.ToString("R", c));
                foreach (BestiaryLairSite s in b.Lairs)
                    sb.Append("|lair ").Append(s.Id).Append('@').Append(s.Scene).Append(':').Append(s.X.ToString("R", c)).Append(',')
                        .Append(s.Y.ToString("R", c)).Append(',').Append(s.Z.ToString("R", c)).Append(" r").Append(s.Radius.ToString("R", c));
                foreach (BestiaryHauntSite h in b.Haunts)
                    sb.Append("|haunt ").Append(h.Id).Append('@').Append(h.Island).Append(':').Append(h.X.ToString("R", c)).Append(',')
                        .Append(h.Y.ToString("R", c)).Append(',').Append(h.Z.ToString("R", c));
                foreach (BestiaryHabitatSite s in b.HabitatSites)
                    sb.Append("|nest ").Append(s.Id).Append('@').Append(s.Scene).Append(':').Append(s.X.ToString("R", c)).Append(',')
                        .Append(s.Y.ToString("R", c)).Append(',').Append(s.Z.ToString("R", c));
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
                if (f.Face != null) f.Face.Describe(sb, c);
                if (f.Fur != null) f.Fur.Describe(sb);
                if (f.Tint >= 0) sb.Append("|tint ").Append(f.Tint);
                if (f.Weapon != 0) sb.Append("|weapon ").Append(f.Weapon);
                foreach (BestiaryPropLook p in f.Props) p.Describe(sb, c);
                foreach (BestiaryOutfitPiece p in f.Outfit) sb.Append('|').Append(p.Slot).Append('=').Append(p.TypeId);
                sb.Append("|weather ").Append(f.Weather).Append('|').Append(f.Indoor ? "indoor" : "outdoor")
                    .Append("|chance ").Append(f.Chance.ToString("R", c)).Append("|exp ").Append(f.Exp.ToString("R", c))
                    .Append("|traits ").Append(f.Traits).Append("|prey ").Append(string.Join(",", f.Prey.ToArray()))
                    .Append("|pack ").Append(f.PackFamily).Append(':').Append(f.PackMin).Append('-').Append(f.PackMax)
                    .Append("|ability ").Append(f.Ability).Append("|gait ").Append(f.Gait)
                    .Append("|affixes ").Append(string.Join(",", f.Affixes.ToArray())).Append("|body ").Append(f.Body);
                sb.Append('\n');
            }
            DescribeCritters(d, sb, c);
            return sb.ToString();
        }
    }
}
