// ============================================================================
// BestiaryCatalogProps.cs - 家族招牌件（外观方案第二步）：数据表字段 props 的类型、读法、校验与内置兜底
// ============================================================================
// 每件招牌件挂在官方 CharacterModel 的一个插槽下（头 HelmatSocket、脸 FaceMaskSocket、胸 ArmorSocket、背 BackpackSocket），
//   位置、旋转（欧拉角，度）都是插槽自己的局部空间；size 是插槽空间里的最长边（模型离线统一做成最长边 1 米，原点在底面中心，
//   正面 +Z、上 +Y，见 tools/bestiary_prop_mesh.py）。模型文件 Assets/Bestiary/Bodies/prop_<model>/part_00.brcm，运行时见 BestiaryProps。
// fit（2026-12-24，可省，缺省 1,1,1）：在 size 之外再按模型自己的左右 / 上下 / 前后各拉伸一次（先拉伸后旋转），给要套住身体的件用：
//   鸭身是前后比左右深的胶囊（头半宽 0.24、躯干前后 −0.30…+0.25），围巾、斗篷、马甲、纸箱照原比例放大会先撑到两边、前后还埋在身体里。
//   挂胸插槽又写了 fit 的新做件算穿在护甲外面的衣服，官方护甲的模型停用（IsClothing；护甲仍在槽里，数值与掉落不变）。
// 插槽朝向按底模不同（2026-12-02 离线探针读的官方预制体）：
//   鸭形 / 丧尸 / 机器蛛四个插槽都是「Y 上 Z 前」；大个子丧尸整只放大 1.55（插槽也是）。
//   狼：背插槽绕 X 转约 62°（局部 Z 朝下前方、Y 朝前）、缩放 1.18；胸插槽约 72°、1.01；头 0.77、脸 0.88 不转。
//   熊：背插槽约 88°、1.39；胸约 83°、2.29；头 1.82、脸 2.08 不转。
//   所以挂在狼、熊背上要「立着」的件写 rot.x = −62 / −88；不写就是按官方背包的挂法平铺在背上（件的上方朝头）。
// 只挂模型、不进装备槽：不影响掉落、数值、AI（招牌件是 Mod 的模型，进槽会随尸体箱掉出来）。
// 来源 src（2026-12-02，原版有的先用原版、Mod 已有的不重做；缺省 tripo）：
//   tripo 上面的 prop_<model>；body 百兽志小动物身体 Bodies/<model>；collectible 收集品陈列模型 Assets/Collectibles/Models/<model>.brcm；
//   item 官方物品（model 写 TypeID，只认 OfficialModel 白名单：离线核对只有这几件带展示模型或手持模型，煤油灯、对讲机等都没有 3D 模型）；
//   gear 百兽志群系装备的头 / 甲模型（model 写本体 TypeID，IsGearLook）。body / collectible / item 运行时按包围盒摆成「原点底面中心、最长边 = size」；
//   gear 照官方装备挂法放在插槽原点，size 只是缩放倍数，并关掉同插槽官方装备的模型（官方件仍在槽里，数值与掉落不变），见 BestiaryProps。
//   fx 招牌件本来就是一团光 / 云 / 电的三个家族（极光鸭、雷鸟鸭、暴风猎犬）：model 写特效键（IsFxLook），跟着插槽走，
//   pos 是插槽空间里的偏移，size 是整体缩放（0.25–3），不看 rot（要写 0）；特效本身在特效库 BestiaryFxSignature。
// 旧数据表缺 props 时按家族 id 走 BuiltInProps（同 face / fur / weapon）；写了就以数据表为准（写空数组 = 不挂）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BossRush
{
    internal enum BestiaryPropSocket { Head, Face, Chest, Back }

    /// <remarks>
    /// Moonwatch（望月川道具模型）与 Wear（官方帽、甲、眼镜只借外形，model 写 TypeID）只给地图守备的写死清单用，
    /// 数据表里写不出来（<see cref="BestiaryPropLook.TryParseSource"/> 不认）。
    /// </remarks>
    internal enum BestiaryPropSource { Tripo, Body, Collectible, Item, Gear, Fx, Moonwatch, Wear }

    internal sealed class BestiaryPropLook
    {
        internal const int MaxPerFamily = 3;
        internal const float MinSize = 0.05f, MaxSize = 3f, MaxOffset = 2f, MinFit = 0.3f, MaxFit = 3f;

        internal string Model;
        internal BestiaryPropSource Source;
        internal BestiaryPropSocket At;
        internal float PosX, PosY, PosZ, RotX, RotY, RotZ, Size;
        internal float FitX = 1f, FitY = 1f, FitZ = 1f;

        internal bool Fitted { get { return FitX != 1f || FitY != 1f || FitZ != 1f; } }

        /// <summary>套在躯干外面的新做件（马甲、围巾、斗篷、纸箱）：顶替官方护甲的外观。</summary>
        internal bool IsClothing { get { return Source == BestiaryPropSource.Tripo && At == BestiaryPropSocket.Chest && Fitted; } }

        internal static bool TryParseSocket(string text, out BestiaryPropSocket at)
        {
            switch (text)
            {
                case "head": at = BestiaryPropSocket.Head; return true;
                case "face": at = BestiaryPropSocket.Face; return true;
                case "chest": at = BestiaryPropSocket.Chest; return true;
                case "back": at = BestiaryPropSocket.Back; return true;
                default: at = BestiaryPropSocket.Head; return false;
            }
        }

        internal static bool TryParseSource(string text, out BestiaryPropSource source)
        {
            switch (text)
            {
                case null: case "tripo": source = BestiaryPropSource.Tripo; return true;
                case "body": source = BestiaryPropSource.Body; return true;
                case "collectible": source = BestiaryPropSource.Collectible; return true;
                case "item": source = BestiaryPropSource.Item; return true;
                case "gear": source = BestiaryPropSource.Gear; return true;
                case "fx": source = BestiaryPropSource.Fx; return true;
                default: source = BestiaryPropSource.Tripo; return false;
            }
        }

        internal static string SourceName(BestiaryPropSource source)
        {
            switch (source)
            {
                case BestiaryPropSource.Body: return "body";
                case BestiaryPropSource.Collectible: return "collectible";
                case BestiaryPropSource.Item: return "item";
                case BestiaryPropSource.Gear: return "gear";
                case BestiaryPropSource.Fx: return "fx";
                case BestiaryPropSource.Moonwatch: return "moonwatch";
                case BestiaryPropSource.Wear: return "wear";
                default: return "tripo";
            }
        }

        /// <summary>item / gear / wear 的 TypeID（model 只许是十进制数字）；别的来源或写得不对返回 0。</summary>
        internal int TypeId
        {
            get
            {
                int id;
                if (Source != BestiaryPropSource.Item && Source != BestiaryPropSource.Gear && Source != BestiaryPropSource.Wear) return 0;
                return int.TryParse(Model, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0 ? id : 0;
            }
        }

        internal static string OfficialModelKey(int typeId)
        {
            string key;
            bool handheld;
            int[] meshChildren;
            return OfficialModel(typeId, out key, out handheld, out meshChildren) ? key : null;
        }

        /// <summary>
        /// 能当招牌件的官方物品（2026-12-02 从 resources.assets 离线读出，运行时再对一次名字）：官方 DisplayNameRaw、用手持模型还是展示模型、
        /// 网格在模型根下第几个子物体。运行时只复制这几个网格与材质，不实例化官方预制体（不带它的脚本、灯和光晕球）。
        ///   贝壳 1646 展示模型 IG_Special_SeaShell：[1] Shell（[0] 是贴地点 GroundPoint）。
        ///   手电 25 手持模型 Agent_Handheld_FlashLight：[2] 筒身、[3] 灯头（[0] 是 SodaPointLight 光晕球、[1] 是聚光灯，不要）。
        ///   破旧鱼竿 343 手持模型 Agent_Handheld_FishingRod：[1] FishingRod_LV1（[0] 是出线点）。
        /// 方案表里的煤油灯 97、对讲机 64、电线 337、绳子 87、胶带 765、报纸 116、纸箱子 881、鸭蛋 84、羽毛 368、望远镜 99、
        /// 水壶 107、金属桶 93、蜂蜜 70 都没有 3D 模型（地上掉落显示的是图标）。
        /// </summary>
        internal static bool OfficialModel(int typeId, out string key, out bool handheld, out int[] meshChildren)
        {
            switch (typeId)
            {
                case 25: key = "Item_Flashlight"; handheld = true; meshChildren = new[] { 2, 3 }; return true;
                case 343: key = "Item_FishingRod"; handheld = true; meshChildren = new[] { 1 }; return true;
                case 1646: key = "Item_SeaShell"; handheld = false; meshChildren = new[] { 1 }; return true;
                default: key = null; handheld = false; meshChildren = null; return false;
            }
        }

        /// <summary>招牌特效的键（与特效库 BestiaryFxSignature.TryKind 同表）。</summary>
        internal static bool IsFxLook(string model)
        {
            switch (model)
            {
                case "aurora_veil": case "thunder_cloud": case "spine_sparks": return true;
                default: return false;
            }
        }

        /// <summary>百兽志群系装备里能当招牌件的：九个群系本体的头、甲（不含武器、不含岚染版）。</summary>
        internal static bool IsGearLook(int typeId)
        {
            for (int biome = 0; biome < BestiaryItemIds.BiomeCount; biome++)
                if (typeId == BestiaryItemIds.Gear(biome, BestiaryItemIds.GearHead, false)
                    || typeId == BestiaryItemIds.Gear(biome, BestiaryItemIds.GearArmor, false)) return true;
            return false;
        }

        internal static string SocketName(BestiaryPropSocket at)
        {
            switch (at)
            {
                case BestiaryPropSocket.Face: return "face";
                case BestiaryPropSocket.Chest: return "chest";
                case BestiaryPropSocket.Back: return "back";
                default: return "head";
            }
        }

        /// <summary>读一件；at / src 不认识返回 null（调用方报错）。pos / rot 缺省为 0，fit 缺省为 1，src 缺省 tripo。</summary>
        internal static BestiaryPropLook Read(BossRushJsonValue v)
        {
            BestiaryPropSocket at;
            BestiaryPropSource source;
            if (v == null || !TryParseSocket(v.GetString("at", null), out at) || !TryParseSource(v.GetString("src", null), out source)) return null;
            var look = new BestiaryPropLook { Model = v.GetString("model", null), Source = source, At = at, Size = v.GetFloat("size", 0f) };
            float[] pos = Triple(v.GetArray("pos"), 0f), rot = Triple(v.GetArray("rot"), 0f), fit = Triple(v.GetArray("fit"), 1f);
            if (pos == null || rot == null || fit == null) return null;
            look.PosX = pos[0]; look.PosY = pos[1]; look.PosZ = pos[2];
            look.RotX = rot[0]; look.RotY = rot[1]; look.RotZ = rot[2];
            look.FitX = fit[0]; look.FitY = fit[1]; look.FitZ = fit[2];
            return look;
        }

        private static float[] Triple(List<BossRushJsonValue> list, float missing)
        {
            if (list == null || list.Count == 0) return new[] { missing, missing, missing };
            if (list.Count != 3) return null;
            var r = new float[3];
            for (int i = 0; i < 3; i++)
            {
                if (list[i] == null) return null;
                r[i] = list[i].AsFloat(float.NaN);
            }
            return r;
        }

        internal bool Valid
        {
            get
            {
                if (string.IsNullOrEmpty(Model) || Model.Length > 48) return false;
                if (Source == BestiaryPropSource.Item && OfficialModelKey(TypeId) == null) return false;
                if (Source == BestiaryPropSource.Gear && !IsGearLook(TypeId)) return false;
                if (Source == BestiaryPropSource.Fx && (!IsFxLook(Model) || Size < 0.25f || RotX != 0f || RotY != 0f || RotZ != 0f)) return false;
                foreach (char ch in Model)
                    if (!(ch >= 'a' && ch <= 'z' || ch >= '0' && ch <= '9' || ch == '_')) return false;
                if (!(Size >= MinSize && Size <= MaxSize)) return false;
                foreach (float p in new[] { PosX, PosY, PosZ })
                    if (!(Math.Abs(p) <= MaxOffset)) return false;
                foreach (float r in new[] { RotX, RotY, RotZ })
                    if (!(Math.Abs(r) <= 360f)) return false;
                foreach (float s in new[] { FitX, FitY, FitZ })
                    if (!(s >= MinFit && s <= MaxFit)) return false;
                // 群系装备照官方挂法、特效没有网格：都不许拉伸。
                return !Fitted || (Source != BestiaryPropSource.Gear && Source != BestiaryPropSource.Fx);
            }
        }

        internal void Describe(StringBuilder sb, CultureInfo c)
        {
            sb.Append("|prop ");
            if (Source != BestiaryPropSource.Tripo) sb.Append(SourceName(Source)).Append(':');
            sb.Append(Model).Append('@').Append(SocketName(At))
                .Append(' ').Append(PosX.ToString("R", c)).Append(',').Append(PosY.ToString("R", c)).Append(',').Append(PosZ.ToString("R", c))
                .Append(' ').Append(RotX.ToString("R", c)).Append(',').Append(RotY.ToString("R", c)).Append(',').Append(RotZ.ToString("R", c))
                .Append(' ').Append(Size.ToString("R", c));
            if (Fitted) sb.Append(" fit ").Append(FitX.ToString("R", c)).Append(',').Append(FitY.ToString("R", c)).Append(',').Append(FitZ.ToString("R", c));
        }
    }

    internal static partial class BestiaryCatalog
    {
        /// <summary>读家族的 props：没写返回 null（调用方走兜底）；写了但格式不对时 error 非空。</summary>
        internal static List<BestiaryPropLook> ReadProps(BossRushJsonValue f, string familyId, out string error)
        {
            error = null;
            if (!f.Properties.Exists(p => p.Name == "props")) return null;
            BossRushJsonValue raw = f.Properties.Find(p => p.Name == "props").Value;
            if (raw == null || raw.Kind != BossRushJsonKind.Array) { error = "props 必须是数组: " + familyId; return null; }
            var props = new List<BestiaryPropLook>();
            foreach (BossRushJsonValue v in f.GetArray("props"))
            {
                BestiaryPropLook look = BestiaryPropLook.Read(v);
                if (look == null) { error = "props 的 at / pos / rot / fit 不合法: " + familyId; return null; }
                props.Add(look);
            }
            return props;
        }

        private static string ValidateProps(BestiaryFamily f)
        {
            if (f.Props.Count > BestiaryPropLook.MaxPerFamily) return "family 招牌件太多: " + f.Id;
            foreach (BestiaryPropLook p in f.Props)
                if (!p.Valid) return "family 招牌件参数不合法: " + f.Id;
            return null;
        }

        private static BestiaryPropLook Prop(string model, BestiaryPropSocket at, float px, float py, float pz, float rx, float ry, float rz, float size)
        {
            return From(BestiaryPropSource.Tripo, model, at, px, py, pz, rx, ry, rz, size);
        }

        private static BestiaryPropLook From(BestiaryPropSource source, string model, BestiaryPropSocket at,
            float px, float py, float pz, float rx, float ry, float rz, float size)
        {
            return new BestiaryPropLook { Model = model, Source = source, At = at, PosX = px, PosY = py, PosZ = pz, RotX = rx, RotY = ry, RotZ = rz, Size = size };
        }

        /// <summary>给一件加逐轴拉伸（文件头 fit）。</summary>
        private static BestiaryPropLook Fit(BestiaryPropLook look, float x, float y, float z)
        {
            look.FitX = x; look.FitY = y; look.FitZ = z;
            return look;
        }

        /// <summary>百兽志群系装备模型：biome 是群系前缀（同家族 ID 开头），头插槽取头、别的取甲；插槽原点、不转、原尺寸（同官方装备挂法）。</summary>
        private static BestiaryPropLook Gear(string biome, BestiaryPropSocket at)
        {
            int typeId = BestiaryItemIds.Gear(BestiaryItemIds.BiomeIndex(biome),
                at == BestiaryPropSocket.Head ? BestiaryItemIds.GearHead : BestiaryItemIds.GearArmor, false);
            return From(BestiaryPropSource.Gear, typeId.ToString(CultureInfo.InvariantCulture), at, 0f, 0f, 0f, 0f, 0f, 0f, 1f);
        }

        /// <summary>
        /// 内置兜底（与 Assets/Data/Bestiary.json 的 props 一致，夹具 BestiaryRules 逐字段比）。数值是插槽局部空间：
        /// 鸭形头插槽离头顶 0.22、头半宽 0.24（官方帽子半宽 0.28–0.39）；胸插槽在躯干中段，身体半宽 0.28、前胸 +0.28、后背 −0.27；背插槽贴背。
        /// 2026-12-24 照官方模型网格离线拼图逐件重量过一遍：早先的件多半比头身还小，整件埋在身体里只露一圈。
        /// 要戴住的帽子最长边 ≥ 0.6，要套住身体的衣服配 fit 把前后拉开，腰间的件挂胸插槽 y −0.3、x ±0.36。群系装备按群系前缀取（BestiaryItemIds.BiomePrefixes），数据表里写算出来的编号。
        /// </summary>
        internal static List<BestiaryPropLook> BuiltInProps(string id)
        {
            const BestiaryPropSocket Head = BestiaryPropSocket.Head, Face = BestiaryPropSocket.Face,
                Chest = BestiaryPropSocket.Chest, Back = BestiaryPropSocket.Back;
            const BestiaryPropSource Official = BestiaryPropSource.Item, Collectible = BestiaryPropSource.Collectible;
            switch (id)
            {
                // ---- 鸭形 ----
                case "wh_leaky_sparky": return One(Prop("leaky_sparky_tool_pouch", Chest, 0.34f, -0.3f, 0.02f, 0f, 90f, 0f, 0.34f),
                    Prop("sparky_cable_coil", Back, 0f, 0.06f, -0.08f, -80f, 0f, 0f, 0.6f));
                case "fm_beekeeper": return One(Prop("beekeeper_veil_hat", Head, 0f, -0.42f, 0f, 0f, 0f, 0f, 0.88f),
                    Prop("beekeeper_hive_box", Back, 0f, -0.27f, -0.36f, 0f, 180f, 0f, 0.6f),
                    Prop("beekeeper_honey_jar", Chest, -0.34f, -0.34f, 0.05f, 0f, 0f, 0f, 0.2f));
                case "fm_grain_thief": return One(Fit(Prop("grain_thief_sack", Back, 0f, -0.28f, -0.36f, -10f, 0f, 0f, 0.8f), 1f, 1f, 0.85f));
                case "fm_paddy_duck": return One(Prop("paddy_seedling_bundle", Back, 0.08f, -0.12f, -0.26f, 0f, 0f, -15f, 0.72f));
                case "fm_golden_hen": return One(Prop("golden_hen_brass_crest", Head, 0f, 0.13f, 0f, 0f, 0f, 0f, 0.46f),
                    Prop("golden_egg_clutch", Chest, 0f, -0.2f, 0.32f, 0f, 0f, 0f, 0.38f));
                case "fm_rancher": return One(Fit(Prop("rancher_leather_vest", Chest, 0f, -0.27f, 0f, 0f, 0f, 0f, 0.74f), 1f, 0.78f, 1.55f));
                case "jl_containment_captain": return One(Prop("containment_riot_shield", Back, 0f, -0.35f, -0.3f, 0f, 180f, 0f, 0.75f),
                    Gear("jl", Chest));
                case "ta_frostbitten_scav": return One(Fit(Prop("frostbitten_blanket", Chest, 0f, -0.3f, -0.02f, 0f, 0f, 0f, 0.74f), 1f, 0.85f, 1.4f),
                    Prop("frostbitten_kettle", Chest, 0.36f, -0.38f, 0.04f, 0f, 90f, 0f, 0.3f));
                case "ta_snowball_duck": return One(Fit(Prop("snowball_red_scarf", Chest, 0f, -0.3f, 0.02f, 0f, 0f, 0f, 0.76f), 1f, 0.95f, 1.36f));
                case "ls_escort_runner": return One(Fit(Prop("escort_tin_safe", Back, 0f, -0.25f, -0.31f, 0f, 180f, 0f, 0.62f), 1f, 1f, 0.85f),
                    From(Collectible, "ls_escort_armband", Chest, 0.27f, 0.02f, 0f, 0f, 90f, 0f, 0.18f));
                case "tg_shell_picker": return One(Prop("shell_picker_creel", Chest, -0.36f, -0.33f, 0.02f, 0f, -90f, 0f, 0.4f),
                    Fit(Prop("shell_picker_scallop", Back, 0f, -0.28f, -0.34f, 0f, 180f, 0f, 0.86f), 1f, 1f, 0.75f));
                case "tg_pearl_diver": return One(Prop("pearl_diver_net_bag", Chest, 0.36f, -0.33f, 0.04f, 0f, 90f, 0f, 0.38f),
                    Gear("tg", Head));
                case "tg_sluice_boss": return One(Prop("sluice_handwheel", Back, 0f, -0.28f, -0.27f, 0f, 180f, 0f, 0.85f));
                case "wh_porter": return One(Fit(Prop("porter_wooden_crate", Back, 0f, -0.3f, -0.42f, 0f, 180f, 0f, 0.8f), 1f, 1f, 0.75f));
                case "tg_corpse_hooker": return One(Fit(Prop("corpse_hooker_rain_hood", Head, 0f, -0.62f, -0.02f, 0f, 0f, 0f, 0.94f), 0.92f, 1f, 1.12f));
                // ---- 外观方案第二步：官方物品、群系装备、收集品，Tripo 模型两家共用（2026-12-02；第五批把借不到合适模型的几件换成新做的）----
                case "gz_puddle_duck": return One(Prop("puddle_lotus_leaf_hat", Head, 0f, -0.02f, 0f, 0f, 0f, 0f, 0.78f),
                    Gear("gz", Chest));
                case "gz_duckling_foreman": return One(Prop("foreman_hard_hat", Head, 0f, -0.02f, 0f, 0f, 0f, 0f, 0.64f),
                    From(Collectible, "gz_scout_whistle", Chest, 0.06f, -0.03f, 0.29f, 0f, 0f, 0f, 0.16f));
                case "wh_tally_duck": return One(From(Collectible, "wh_stock_clipboard", Chest, 0.1f, -0.2f, 0.31f, -12f, 0f, 0f, 0.34f));
                case "wh_night_guard": return One(From(Official, "25", Chest, 0.27f, -0.3f, 0.02f, 90f, 0f, 0f, 0.25f),
                    Prop("night_guard_radio", Chest, -0.13f, -0.02f, 0.3f, 0f, 0f, 0f, 0.22f));
                case "wh_box_ambusher": return One(Fit(Prop("ambusher_cardboard_box", Chest, 0f, -0.11f, 0f, 0f, 0f, 0f, 1.2f), 1f, 1.02f, 1.25f));
                case "wh_tally_chief": return One(Gear("wh", Chest),
                    From(Collectible, "wh_stock_clipboard", Chest, 0.1f, -0.2f, 0.36f, -12f, 0f, 0f, 0.34f));
                case "jl_specimen_duck": return One(From(Collectible, "jlab_control_jar", Chest, -0.36f, -0.33f, 0.03f, 0f, 0f, 0f, 0.36f));
                case "ta_snow_sentry": return One(Gear("ta", Head));
                case "ta_sniper_lead": return One(Gear("ta", Chest),
                    Prop("sniper_binoculars", Chest, 0f, 0f, 0.33f, 0f, 0f, 0f, 0.26f));
                case "sz_rod_duck": return One(Gear("sz", Head),
                    From(Collectible, "storm_lightning_rod", Head, -0.123f, 0.27f, -0.072f, 28f, 0f, -36f, 0.42f),
                    Prop("rod_duck_copper_reel", Back, 0f, -0.3f, -0.26f, 0f, 180f, 0f, 0.5f));
                case "sz_eye_duck": return One(Gear("sz", Chest));
                case "ls_signalman": return One(From(Collectible, "ls_signal_flags", Back, 0.1f, -0.15f, -0.27f, 0f, 0f, -10f, 0.72f),
                    Prop("railway_hand_lamp", Chest, 0.36f, -0.36f, 0.04f, 0f, 0f, 0f, 0.36f));
                case "ls_rain_drifter": return One(Fit(Prop("newspaper_hat", Head, 0f, -0.02f, 0f, 0f, 0f, 0f, 0.72f), 1f, 1f, 1.05f),
                    Fit(Prop("drifter_rag_poncho", Chest, 0f, -0.3f, -0.01f, 0f, 0f, 0f, 0.74f), 1.02f, 0.85f, 2.05f),
                    From(Collectible, "tide_bottle_message", Chest, 0.4f, -0.36f, 0.06f, 0f, 0f, -8f, 0.36f));
                case "ls_track_captain": return One(Gear("ls", Head),
                    Gear("ls", Chest),
                    From(Collectible, "ls_headlamp", Chest, 0.33f, -0.3f, 0.04f, 0f, 0f, 0f, 0.26f));
                case "tg_lamp_fisher": return One(From(Official, "343", Back, 0.05f, 0f, -0.3f, -110f, 0f, 20f, 1.1f),
                    Prop("shell_picker_creel", Chest, -0.36f, -0.33f, 0.02f, 0f, -90f, 0f, 0.4f),
                    Prop("fisher_pole_lantern", Chest, 0.36f, -0.36f, 0.04f, 0f, 0f, 0f, 0.4f));
                case "si_fog_wanderer": return One(Gear("si", Chest),
                    Prop("kerosene_lantern", Chest, 0.37f, -0.36f, 0.04f, 0f, 0f, 0f, 0.38f));
                case "si_dove_courier": return One(Prop("white_dove", Chest, 0.24f, 0.2f, 0f, 0f, 90f, 0f, 0.36f),
                    From(Collectible, "sky_pigeon_band", Chest, -0.27f, 0.04f, 0f, 0f, -90f, 0f, 0.14f));
                // ---- Tripo 第五批：官方没有模型的物品换成新做的件、对照立绘补做（2026-12-02）----
                case "gz_scav_duckling": return One(Fit(Prop("scav_canvas_pack", Back, 0f, -0.32f, -0.42f, 0f, 180f, 0f, 0.95f), 1f, 1f, 0.72f));
                case "gz_slingshot_brat": return One(Prop("slingshot_pebble_pouch", Chest, 0.31f, -0.36f, 0.04f, 0f, 0f, 0f, 0.24f));
                case "gz_lantern_duck": return One(Prop("kerosene_lantern", Chest, 0.37f, -0.36f, 0.04f, 0f, 0f, 0f, 0.38f),
                    Prop("lantern_duck_bedroll", Back, 0f, 0.08f, -0.27f, 0f, 0f, 0f, 0.6f));
                case "gz_golden_duck": return One(Prop("golden_feathers", Back, 0f, -0.12f, -0.07f, -22f, 0f, 0f, 0.66f));
                case "ls_platform_haunt": return One(Prop("platform_dead_lamp", Chest, 0.36f, -0.36f, 0.04f, 0f, 0f, 0f, 0.38f));
                case "ta_aurora_duck": return One(From(BestiaryPropSource.Fx, "aurora_veil", Back, 0f, 0.05f, -0.28f, 0f, 0f, 0f, 1f));
                case "sz_thunderbird_duck": return One(From(BestiaryPropSource.Fx, "thunder_cloud", Head, 0f, 0.45f, 0f, 0f, 0f, 0f, 1f));
                case "sz_storm_hound": return One(From(BestiaryPropSource.Fx, "spine_sparks", Back, 0f, 0f, 0f, 0f, 0f, 0f, 1f));
                // ---- 丧尸 ----
                case "jl_night_subject": return One(Fit(Prop("night_subject_blindfold", Head, 0f, -0.525f, 0.03f, 0f, 180f, 0f, 0.68f), 1f, 1f, 1.2f));
                case "tg_drowned": return One(Fit(Prop("drowned_fishing_net", Chest, 0f, 0.06f, 0f, 0f, 0f, 0f, 0.76f), 1f, 1f, 1.95f));
                case "sz_hulking_warden": return One(Prop("warden_door_chains", Back, 0f, -0.28f, -0.14f, 0f, 180f, 0f, 0.8f));
                case "ta_frozen_corpse": return One(Fit(Prop("frozen_corpse_ice_shell", Chest, 0f, -0.1f, -0.01f, 0f, 0f, 0f, 0.72f), 1f, 1f, 1.65f));
                case "jl_spitter": return One(Prop("spitter_acid_sac", Chest, 0f, -0.28f, 0.26f, 0f, 0f, 0f, 0.48f));
                case "jl_escaped_subject": return One(Prop("escaped_restraints", Chest, 0f, -0.06f, 0.27f, 0f, 0f, 0f, 0.56f));
                case "jl_static_mutant": return One(Prop("static_torn_cables", Back, 0f, -0.02f, -0.1f, -90f, 0f, 0f, 0.72f));
                // ---- 狼、熊（插槽转角与缩放见文件头） ----
                case "gz_grass_pup": return One(Prop("grass_pup_grass_stalk", Face, 0.12f, -0.29f, 0.23f, 0f, 0f, 40f, 0.52f));
                case "fm_herd_wolf": return One(Fit(Prop("herd_wolf_collar", Head, 0f, -0.355f, -0.09f, 35f, 0f, 0f, 0.76f), 1f, 1f, 0.86f),
                    From(Collectible, "farm_market_bell", Head, 0f, -0.66f, 0.27f, 0f, 0f, 0f, 0.22f));
                case "tg_tide_hound": return One(Fit(Prop("tide_hound_seaweed_barnacles", Back, 0f, -0.22f, -0.18f, 0f, 0f, 0f, 0.64f), 1f, 1.25f, 2.2f));
                case "ls_boxcar_bear": return One(Prop("boxcar_bear_cinder_tarp", Back, 0f, 0f, 0.3f, -88f, 0f, 0f, 1.08f));
                // 拟态：整只狼装进箱子里（狼身长约 1.25、高 0.27–1.1），从箱口探出嘴，四条腿在箱底下跑；各箱原模型比例不同，fit 拉成同一尺寸。
                case "gz_mimic": return One(Fit(Prop("gz_mimic_crate", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.78f, 0.88f, 1.37f));
                case "wh_mimic": return One(Fit(Prop("wh_mimic_cargo_box", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.89f, 0.88f, 1.36f));
                case "ls_mimic": return One(Fit(Prop("ls_mimic_suitcase", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.78f, 0.98f, 1.47f));
                case "fm_mimic": return One(Fit(Prop("fm_mimic_grain_chest", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.87f, 0.88f, 1.23f));
                case "tg_mimic": return One(Fit(Prop("tg_mimic_fish_crate", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.78f, 0.98f, 1.8f));
                case "jl_mimic": return One(Fit(Prop("jl_mimic_equipment_case", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.81f, 0.88f, 1.39f));
                case "ta_mimic": return One(Fit(Prop("ta_mimic_supply_crate", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.85f, 0.88f, 1.43f));
                case "sz_mimic": return One(Fit(Prop("sz_mimic_electric_box", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.9f, 0.88f, 1.32f));
                case "si_mimic": return One(Fit(Prop("si_mimic_cloud_box", Chest, 0f, -0.02f, 0.2f, -72f, 0f, 0f, 1f), 0.9f, 0.88f, 1.65f));
                // ---- 机器蛛 ----
                case "wh_packing_spider": return One(Prop("packing_spider_strapper", Head, 0f, 0.04f, 0f, 0f, 0f, 0f, 0.66f),
                    Prop("packing_tape_roll", Head, 0f, 0.5f, 0.02f, 0f, 90f, 0f, 0.3f));
                case "jl_sweeper_spider": return One(Prop("sweeper_spider_brush", Chest, 0f, -0.4f, 0f, 0f, 0f, 0f, 0.66f),
                    Prop("sweeper_fuel_tank", Head, 0f, 0.05f, -0.05f, 0f, 0f, 0f, 0.56f));
                case "sz_storm_spider": return One(Prop("storm_spider_coil_antennas", Head, 0f, 0.05f, -0.02f, 0f, 0f, 0f, 0.62f));
                default: return null;
            }
        }

        private static List<BestiaryPropLook> One(params BestiaryPropLook[] props)
        {
            return new List<BestiaryPropLook>(props);
        }
    }
}
