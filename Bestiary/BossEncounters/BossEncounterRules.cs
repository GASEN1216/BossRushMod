// ============================================================================
// BossEncounterRules.cs - 本 Mod Boss 的地图遭遇（计划 6.11「放进地图」）：一张共用的遭遇表 + 纯判据
// ============================================================================
// 蚀日花冠原有的那一套（37 号雪原开阔地：场景归属、圈心加黄金角螺旋候选点、三圈净空检查、每趟一掷）收成一张表，
//   三只新进地图的 Boss（龙裔遗族、焚天龙皇、幽灵女巫）和花冠共用：表里每行是场景名、圈心（首选 + 备选）、螺旋点数与半径、
//   三圈净空门槛、靠近距离带、在家概率、出没条件。花冠那一行逐字照抄原常量（夹具 BestiaryRules 的 BossEncounterTests 逐点核对）。
// 本文件不引用 UnityEngine：夹具 BestiaryRules 与 EclipseBloomRuntime 都直接编译它。
// 出没条件读百兽志已有的判断，不另写：岚潮后读 StormSurgeState.AfterFlip（开图快照），夜里读本趟 BestiaryRaid 的时段
//   （官方 TimeOfDayController.AtNight），龙皇的前置读 BestiaryLedger 里「在地图里打倒过龙裔遗族」。龙皇不挂天气条件：
//   风暴区官方强制暴风（6.7），挂晴天会让它永远不出。
// 圈心是离线量出来的空地中心（计划 6.11「离线核实」，probe_open_space_outdoor.py）；地面高度没量（地面是 Terrain），
//   新的三行标了 ProbeGround：运行时从圈心上方往下打到地面再取候选点；花冠那行照旧用写死的高度。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>
    /// 稳定 Boss id：写进 BossRush_Bestiary_v1 的「上次发专属掉落的游戏日」（P1 门面 BestiaryLedger.RecordMapBossReward），
    /// 也是加强表、遭遇表、图钉与全自动验收认人的键。不用显示名或 preset 名，改名不影响存档。
    /// </summary>
    internal static class MapBossIds
    {
        internal const string EclipseBloom = "eclipse_bloom";
        internal const string DragonDescendant = "dragon_descendant";
        internal const string DragonKing = "dragon_king";
        internal const string PhantomWitch = "phantom_witch";
        /// <summary>钓出来的冠军之影（P9 接：生成时 BestiaryMapBossLoot.MarkMapVersion 用这个 id）。</summary>
        internal const string SandstormChampion = "sandstorm_champion";
        /// <summary>天空岛噬风（含回响）。</summary>
        internal const string SkyIslandStorm = "sky_island_storm";
        /// <summary>天空岛的头目、岛主与具名对手。</summary>
        internal const string SkyIslandHead = "sky_island_head";
        internal const string TidegateHead = "tidegate_head";
        internal const string LastShiftChief = "lastshift_chief";
        internal const string MoonwatchCaptain = "moonwatch_captain";
        internal const string MoonwatchBaitouweng = "moonwatch_baitouweng";
        internal const string MoonwatchLasso = "moonwatch_lasso";
        internal const string MoonwatchZuodihu = "moonwatch_zuodihu";
        internal const string MoonwatchJinlaba = "moonwatch_jinlaba";
        internal const string MoonwatchWangshu = "moonwatch_wangshu";
        internal const string MoonwatchTailer = "moonwatch_tailer";
        internal const string MoonwatchBlaster = "moonwatch_blaster";
        internal const string MoonwatchSawyer = "moonwatch_sawyer";
        internal const string MoonwatchWhistler = "moonwatch_whistler";
        internal const string MoonwatchRoofcat = "moonwatch_roofcat";
        internal const string MoonwatchPawnbroker = "moonwatch_pawnbroker";
        internal const string MoonwatchWirer = "moonwatch_wirer";
        internal const string MoonwatchBusdriver = "moonwatch_busdriver";
        internal const string MoonwatchTowerscope = "moonwatch_towerscope";
        internal const string MoonwatchSignalman = "moonwatch_signalman";
        internal const string DeathWraith = "death_wraith";
    }

    /// <summary>一圈净空检查：在 Radius 上均匀取 Samples 个点，能走到、高差不超过 HeightTolerance、中间没墙的点数要够 Required（放宽后 RelaxedRequired）。</summary>
    internal struct BossEncounterRing
    {
        internal float Radius;
        internal int Samples, Required, RelaxedRequired;
        internal float HeightTolerance;

        internal BossEncounterRing(float radius, int samples, int required, int relaxedRequired, float heightTolerance)
        {
            Radius = radius;
            Samples = samples;
            Required = required;
            RelaxedRequired = relaxedRequired;
            HeightTolerance = heightTolerance;
        }

        internal int RequiredFor(bool relaxed) { return relaxed ? RelaxedRequired : Required; }
    }

    /// <summary>遭遇表的一行。</summary>
    internal sealed class BossEncounterSite
    {
        internal string BossId;
        /// <summary>Boss 刷在哪个子场景（角色绑到它，卸载时一起销毁）；MainSceneName 是这张图的主场景（MultiSceneCore.MainSceneID）。</summary>
        internal string SceneName, MainSceneName;
        /// <summary>圈心，每三个数一组 (x, y, z)：第一组是首选，后面是备选（首选一整轮放宽后仍没有合格点、且玩家在范围里时才换下一个）。</summary>
        internal float[] Anchors;
        internal int SpiralCount;
        internal float SpiralRadius;
        internal BossEncounterRing[] Rings;
        /// <summary>候选点离玩家的水平距离带（米）：近于 Min 不刷在脸上，远于 Max 不刷。</summary>
        internal float ApproachMin, ApproachMax;
        /// <summary>每趟在家的概率（开图掷一次）。</summary>
        internal float Chance;
        internal bool AfterFlipOnly, NightOnly, NeedsDescendant;
        /// <summary>子场景要在 BossRush 地图表里登记过（花冠原有的门；新三行的子场景不在表里，不要求）。</summary>
        internal bool RequiresMapConfig;
        /// <summary>圈心高度没量：运行时从上方往下打到地面。</summary>
        internal bool ProbeGround;

        internal int AnchorCount { get { return Anchors == null ? 0 : Anchors.Length / 3; } }
    }

    /// <summary>共用遭遇表（计划 6.11 的表照抄成常量）。</summary>
    internal static class BossEncounterTable
    {
        internal const string EclipseBloomScene = "Level_SnowMilitaryBase";
        internal const string EclipseBloomMainScene = "Level_SnowMilitaryBase_Main";

        /// <summary>
        /// 蚀日花冠：37 号雪原开阔地，原 EclipseBloomEncounterPlacement 的常量逐字搬来（圈心、24 点、18 m、三圈门槛、6–70 m）。
        /// 在家概率是交完杰夫任务之后的 30%（任务期间必出由花冠模块自己管）；没有出没条件。
        /// </summary>
        internal static readonly BossEncounterSite EclipseBloom = new BossEncounterSite
        {
            BossId = MapBossIds.EclipseBloom,
            SceneName = EclipseBloomScene,
            MainSceneName = EclipseBloomMainScene,
            Anchors = new[] { 481.5f, 0.04f, 549.5f },
            SpiralCount = 24,
            SpiralRadius = 18f,
            Rings = new[]
            {
                new BossEncounterRing(3.8f, 12, 12, 10, 0.7f),
                new BossEncounterRing(8f, 16, 12, 9, 0.9f),
                new BossEncounterRing(EclipseBloomTuning.OuterRadius, 16, 8, 5, 1.5f),
            },
            ApproachMin = 6f,
            ApproachMax = 70f,
            Chance = EclipseBloomTuning.RepeatEncounterChance,
            RequiresMapConfig = true,
        };

        /// <summary>龙裔遗族：零号区洞口外。洞口 DoorToCave 在 (322.7, 0, 198.3)，圈心在它西边的草坡 (260, 240)，备选南边 (356, 124)。
        /// 2026-12-22 按实机可走区重取：旧的两处在空气墙外、山体里，玩家到不了。岚潮后。</summary>
        internal static readonly BossEncounterSite DragonDescendant = new BossEncounterSite
        {
            BossId = MapBossIds.DragonDescendant,
            SceneName = "Level_GroundZero_1",
            MainSceneName = "Level_GroundZero_Main",
            Anchors = new[] { 260f, 0f, 240f, 356f, 0f, 124f },
            SpiralCount = 24,
            SpiralRadius = 10f,
            Rings = new[]
            {
                new BossEncounterRing(3f, 12, 11, 9, 0.8f),
                new BossEncounterRing(7f, 16, 12, 9, 1f),
                new BossEncounterRing(12f, 16, 8, 5, 1.5f),
            },
            ApproachMin = 20f,
            ApproachMax = 70f,
            Chance = 0.3f,
            AfterFlipOnly = true,
            ProbeGround = true,
        };

        /// <summary>焚天龙皇：风暴区地表开阔地 (640, 564)，备选 (460, 416)、(532, 412)（2026-12-22 按实机可走区重取，旧的三处都在可玩区外）。岚潮后、本存档在地图里打倒过龙裔遗族之后；不挂天气。</summary>
        internal static readonly BossEncounterSite DragonKing = new BossEncounterSite
        {
            BossId = MapBossIds.DragonKing,
            SceneName = "Level_StormZone_1",
            MainSceneName = "Level_StormZone_Main",
            Anchors = new[] { 640f, 0f, 564f, 460f, 0f, 416f, 532f, 0f, 412f },
            SpiralCount = 24,
            SpiralRadius = 18f,
            Rings = new[]
            {
                new BossEncounterRing(4f, 12, 11, 9, 0.8f),
                new BossEncounterRing(9f, 16, 12, 9, 1.2f),
                new BossEncounterRing(16f, 16, 8, 5, 2f),
            },
            ApproachMin = 25f,
            ApproachMax = 75f,
            Chance = 0.3f,
            AfterFlipOnly = true,
            NeedsDescendant = true,
            ProbeGround = true,
        };

        /// <summary>幽灵女巫：农场镇西边麦田 (273, 723)，备选东边开阔地 (840, 680)（2026-12-22 按实机可走区重取，旧的 (245, 687) 在可玩区外）。岚潮后、只在夜里（官方 22:00–6:00）。</summary>
        internal static readonly BossEncounterSite PhantomWitch = new BossEncounterSite
        {
            BossId = MapBossIds.PhantomWitch,
            SceneName = "Level_Farm_01",
            MainSceneName = "Level_Farm_Main",
            Anchors = new[] { 273f, 0f, 723f, 840f, 0f, 680f },
            SpiralCount = 24,
            SpiralRadius = 14f,
            Rings = new[]
            {
                new BossEncounterRing(3f, 12, 11, 9, 0.8f),
                new BossEncounterRing(8f, 16, 12, 9, 1.2f),
                new BossEncounterRing(14f, 16, 8, 5, 1.8f),
            },
            ApproachMin = 20f,
            ApproachMax = 70f,
            Chance = 0.3f,
            AfterFlipOnly = true,
            NightOnly = true,
            ProbeGround = true,
        };

        /// <summary>由百兽志遭遇运行时驱动的三行（花冠由它自己的模块驱动，只共用表与放置）。</summary>
        internal static readonly BossEncounterSite[] MapBosses = { DragonDescendant, DragonKing, PhantomWitch };

        /// <summary>全部四行（夹具与守卫遍历）。</summary>
        internal static readonly BossEncounterSite[] All = { EclipseBloom, DragonDescendant, DragonKing, PhantomWitch };

        internal static BossEncounterSite Find(string bossId)
        {
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].BossId, bossId, StringComparison.Ordinal)) return All[i];
            return null;
        }
    }

    internal static class BossEncounterRules
    {
        /// <summary>黄金角（弧度）：螺旋相邻两点错开这么多，24 个点铺满圆盘不扎堆（花冠原值）。</summary>
        internal const float GoldenAngle = 2.39996323f;
        /// <summary>重试间隔（真实时间秒）：一帧最多验一个候选，一轮结束退避久一点（花冠原值）。</summary>
        internal const float CandidateRetrySeconds = 0.2f, RoundRetrySeconds = 2f, SpawnFailRetrySeconds = 2f;

        /// <summary>第 index 个候选点相对圈心的水平偏移：第 0 个是圈心，其余按黄金角螺旋铺到 SpiralRadius（花冠原算法）。</summary>
        internal static void CandidateOffset(BossEncounterSite site, int index, out float dx, out float dz)
        {
            dx = 0f;
            dz = 0f;
            if (site == null || index <= 0 || site.SpiralCount < 2) return;
            float radius = site.SpiralRadius * (float)Math.Sqrt(index / (float)(site.SpiralCount - 1));
            float angle = index * GoldenAngle;
            dx = (float)Math.Sin(angle) * radius;
            dz = (float)Math.Cos(angle) * radius;
        }

        /// <summary>第 anchor 个圈心（越界取首选）。</summary>
        internal static void AnchorOf(BossEncounterSite site, int anchor, out float x, out float y, out float z)
        {
            int count = site != null ? site.AnchorCount : 0;
            if (count == 0) { x = y = z = 0f; return; }
            if (anchor < 0 || anchor >= count) anchor = 0;
            x = site.Anchors[anchor * 3];
            y = site.Anchors[anchor * 3 + 1];
            z = site.Anchors[anchor * 3 + 2];
        }

        /// <summary>候选点离玩家的水平距离平方在不在靠近带里（花冠原判据：&gt; Max² 或 &lt; Min² 都不行）。</summary>
        internal static bool InApproachBand(BossEncounterSite site, float sqrDistance)
        {
            return site != null && !(sqrDistance > site.ApproachMax * site.ApproachMax) && !(sqrDistance < site.ApproachMin * site.ApproachMin);
        }

        /// <summary>净空门槛：剩下的样本全过也够不上就提前判失败（省掉无意义的寻路查询；花冠原判据）。</summary>
        internal static bool RingStillPossible(int passed, int remaining, int required) { return passed + remaining >= required; }

        /// <summary>开图掷一次：roll &lt; 在家概率（花冠原判据 EncounterRoll() &lt; RepeatEncounterChance）。</summary>
        internal static bool RollHome(BossEncounterSite site, float roll)
        {
            return site != null && roll < site.Chance;
        }

        /// <summary>出没条件：岚潮后、夜里、在地图里打倒过龙裔遗族（按行要求的那几样）。</summary>
        internal static bool ConditionsMet(BossEncounterSite site, bool afterFlip, bool atNight, bool descendantSlain)
        {
            if (site == null) return false;
            if (site.AfterFlipOnly && !afterFlip) return false;
            if (site.NightOnly && !atNight) return false;
            if (site.NeedsDescendant && !descendantSlain) return false;
            return true;
        }

        /// <summary>
        /// 这一趟它在不在：开图掷中在家，且此刻出没条件都满足（女巫是开图掷中、入夜才来）。Dev 的「强制在家」只跳过掷骰与
        /// 时段 / 前置两样条件，仍要求岚潮后（验收先用 bestiary_phase:1 切内存读点）。一趟最多一只由调用方的名额管。
        /// </summary>
        internal static bool Present(BossEncounterSite site, bool rolledHome, bool afterFlip, bool atNight, bool descendantSlain, bool devForceHome)
        {
            if (site == null) return false;
            if (devForceHome) return !site.AfterFlipOnly || afterFlip;
            return rolledHome && ConditionsMet(site, afterFlip, atNight, descendantSlain);
        }

        /// <summary>
        /// 一整轮候选都没过：有备选圈心、这一轮已经放宽过、而且这一轮里有候选落在玩家的靠近带里（玩家确实在旁边、是地形不行）
        /// 才换下一个圈心；否则只是放宽（花冠只有一个圈心，永远只放宽，和原来一样）。
        /// </summary>
        internal static bool ShouldRotateAnchor(BossEncounterSite site, bool relaxed, int inBandThisRound)
        {
            return site != null && site.AnchorCount > 1 && relaxed && inBandThisRound > 0;
        }
    }
}
