// ============================================================================
// BestiaryConsumableRules.cs - 百兽志 12 种消耗品的使用判据与数值（PC1，名册 2.2；兽潮号角是 P8、封箱胶带是 P11）
// ============================================================================
// 纯函数，不引用 Unity 与游戏程序集：回归夹具 tests/fixtures/BestiaryRules 直接链接本文件逐条执行（每条拒收配一条刚好通过的边界）。
// 运行时在 BestiaryConsumables.cs（BestiaryConsumableRuntime，唯一 owner 是 BestiaryRuntimeModule），使用入口在 BestiaryConsumableUsage.cs。
//
// 用不用得了（Judge）：官方 UsageUtilities.IsUsable 先问 CanBeUsed，不能用就不读条；读完后经 BestiaryCheckedUsage 确认效果成功才扣件。
//   不能读条的原因写进物品说明的使用行（DisplaySettings 每次显示时现算），界面轮询时不推提示。
//   - 只有主角自己能用；巢穴信物以外都只在出击里（百兽志这一趟开着）用。
//   - 诱饵（计划 6.3）：本趟稀有已经刷出来了用不了；本趟已经用过一个也用不了（第二个不扣）；其余都扣——开图时已经掷中也照扣。
//   - 巢穴信物（计划 6.2）：存档读不动 / 写不进去时用不了（免得扣了却没记上）；已经有一枚待生效时用不了（不叠）。基地、出击里都能用，
//     下一趟出击开图时由 BestiaryLairMemory.ConsumeToken 生效并清掉（只在有巢穴主的图上用掉，没巢穴的图留到下一张）。
//   - 计时类（三件免疫、绝缘贴、浮石粉、驱兽烟）和只放一个的（蜂蜡烛、引雷桩、草籽饵）：还在生效时用不了，用完再用。
//   - 道钉夹：最多同时放 TrapMax 个没被踩的。
// 数值都照名册 2.2；名册没写的取值与理由写在常量旁边。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>PC1 管的 12 种消耗品（名册 2.2 的表序，去掉封箱胶带与兽潮号角）。</summary>
    internal enum BestiaryConsumable
    {
        None = 0, SeedBait, SpikeTrap, BeeswaxCandle, TideMossSalve, Neutralizer, HeatPatch,
        LightningStake, PumicePowder, Lure, RepellentSmoke, LairToken, InsulatingPatch,
    }

    /// <summary>三件免疫类挡掉的东西（潮苔膏：糊泥、吸附；中和剂：酸液与毒雾（毒）；暖炉贴：减速、寒气）。</summary>
    [Flags]
    internal enum BestiaryWard { None = 0, Mud = 1, Latch = 2, Poison = 4, Slow = 8, Cold = 16 }

    /// <summary>能不能用；不是 Use 的都不扣。</summary>
    /// <remarks>HostOnly 由运行时给（联机客机在出击里），Judge 不返回它。</remarks>
    internal enum BestiaryUseVerdict { Use = 0, NotMain, NotInRaid, AlreadyActive, RareAlreadyOut, NoRareHere, LedgerUnavailable, TokenPending, TrapsFull, HostOnly }

    /// <summary>判据要的读数（运行时现填，夹具直接造）。</summary>
    internal struct BestiaryUseState
    {
        internal bool IsMain, InRaid;
        /// <summary>这一件的效果还在（计时没到 / 放下的还在 / 诱饵本趟已用）。</summary>
        internal bool Active;
        /// <summary>道钉夹：放下了还没被踩的个数。</summary>
        internal int TrapsArmed;
        /// <summary>诱饵：本趟稀有已经刷出的只数、本趟参与的稀有家族数。</summary>
        internal int RareOut, RareFamilies;
        /// <summary>巢穴信物：存档能写、已有一枚待生效。</summary>
        internal bool LedgerWritable, TokenPending;
    }

    internal static class BestiaryConsumableRules
    {
        // ---------------- 名册 2.2 的数值 ----------------
        /// <summary>潮苔膏、中和剂、暖炉贴的免疫时长；绝缘贴、蜂蜡烛、驱兽烟的生效时长（秒）。</summary>
        internal const float WardSeconds = 60f;
        /// <summary>蜂蜡烛：夜行家族与幽灵不进的半径（米）。</summary>
        internal const float CandleRadius = 12f;
        /// <summary>引雷桩：生效 30 秒，8 米内的落雷都劈它。</summary>
        internal const float StakeSeconds = 30f, StakeRadius = 8f;
        /// <summary>浮石粉：10 秒内下落变慢。</summary>
        internal const float PumiceSeconds = 10f;
        /// <summary>诱饵：本趟稀有按这个概率判（与开图时的 35% 判同一个随机数，计划 6.3）。</summary>
        internal const float LureRareChance = 0.70f;
        /// <summary>道钉夹：踩到的定住 3 秒。</summary>
        internal const float TrapRootSeconds = 3f;
        /// <summary>草籽饵：30 米内的小动物聚过来。</summary>
        internal const float BaitRadius = 30f;
        /// <summary>绝缘贴：电伤乘这个数。</summary>
        internal const float InsulationScale = 0.5f;

        // ---------------- 名册没写、这里定的值（理由见交付说明） ----------------
        /// <summary>草籽饵持续 60 秒：与其余计时类一致；小动物闲逛速度约 1 米 / 秒，30 米外的一只也来得及走到。</summary>
        internal const float BaitSeconds = 60f;
        /// <summary>驱兽烟的半径（米）：与蜂蜡烛同 12 米，比稀有家族「见人就逃」的 14 米略小，野兽在这圈外绕着走。</summary>
        internal const float SmokeRadius = 12f;
        /// <summary>被蜡烛 / 烟赶开的一段逃跑时长（秒）：约跑出 15–20 米，跑完还在圈里就再赶一次（每秒判一次）。</summary>
        internal const float RepelFleeSeconds = 3f;
        /// <summary>道钉夹：最多同时放 3 个；踩到的判定半径与高差（米），与一只普通怪的脚底差不多大。</summary>
        internal const int TrapMax = 3;
        internal const float TrapRadius = 0.9f, TrapHeight = 1.2f;
        /// <summary>浮石粉：下落速度不超过这个（米 / 秒）；官方重力约 9.8，跳一下的初速约 5，所以只压下落、不压起跳。</summary>
        internal const float PumiceFallSpeed = 2.5f;
        /// <summary>浮石粉轻身（2026-12-09）：负重上限 +20%（官方 MaxWeight，PercentageAdd），一直到离开这张图；同一趟再用不叠。</summary>
        internal const float PumiceWeightPercent = 0.2f;
        /// <summary>官方雨天在出击图里给电的元素系数额外 +0.2（Health.ElementFactor，Health.cs:233–237）。</summary>
        internal const float OfficialRainElectricBonus = 0.2f;
        /// <summary>小动物围着饵站的那一圈（米）：按序号错开，免得叠成一只。</summary>
        internal const float BaitSpotMin = 1.2f, BaitSpotMax = 2.4f;

        /// <summary>物品编号 → 消耗品；不是 PC1 管的返回 None。</summary>
        internal static BestiaryConsumable KindOf(int typeId)
        {
            if (typeId == BestiaryItemIds.SeedBait) return BestiaryConsumable.SeedBait;
            if (typeId == BestiaryItemIds.SpikeTrap) return BestiaryConsumable.SpikeTrap;
            if (typeId == BestiaryItemIds.BeeswaxCandle) return BestiaryConsumable.BeeswaxCandle;
            if (typeId == BestiaryItemIds.TideMossSalve) return BestiaryConsumable.TideMossSalve;
            if (typeId == BestiaryItemIds.Neutralizer) return BestiaryConsumable.Neutralizer;
            if (typeId == BestiaryItemIds.HeatPatch) return BestiaryConsumable.HeatPatch;
            if (typeId == BestiaryItemIds.LightningStake) return BestiaryConsumable.LightningStake;
            if (typeId == BestiaryItemIds.PumicePowder) return BestiaryConsumable.PumicePowder;
            if (typeId == BestiaryItemIds.Lure) return BestiaryConsumable.Lure;
            if (typeId == BestiaryItemIds.RepellentSmoke) return BestiaryConsumable.RepellentSmoke;
            if (typeId == BestiaryItemIds.LairToken) return BestiaryConsumable.LairToken;
            if (typeId == BestiaryItemIds.InsulatingPatch) return BestiaryConsumable.InsulatingPatch;
            return BestiaryConsumable.None;
        }

        /// <summary>消耗品 → 物品编号（KindOf 的反向；None 返回 0）。</summary>
        internal static int TypeIdOf(BestiaryConsumable kind)
        {
            switch (kind)
            {
                case BestiaryConsumable.SeedBait: return BestiaryItemIds.SeedBait;
                case BestiaryConsumable.SpikeTrap: return BestiaryItemIds.SpikeTrap;
                case BestiaryConsumable.BeeswaxCandle: return BestiaryItemIds.BeeswaxCandle;
                case BestiaryConsumable.TideMossSalve: return BestiaryItemIds.TideMossSalve;
                case BestiaryConsumable.Neutralizer: return BestiaryItemIds.Neutralizer;
                case BestiaryConsumable.HeatPatch: return BestiaryItemIds.HeatPatch;
                case BestiaryConsumable.LightningStake: return BestiaryItemIds.LightningStake;
                case BestiaryConsumable.PumicePowder: return BestiaryItemIds.PumicePowder;
                case BestiaryConsumable.Lure: return BestiaryItemIds.Lure;
                case BestiaryConsumable.RepellentSmoke: return BestiaryItemIds.RepellentSmoke;
                case BestiaryConsumable.LairToken: return BestiaryItemIds.LairToken;
                case BestiaryConsumable.InsulatingPatch: return BestiaryItemIds.InsulatingPatch;
                default: return 0;
            }
        }

        /// <summary>巢穴信物以外都只在出击里用。</summary>
        internal static bool RaidOnly(BestiaryConsumable kind)
        {
            return kind != BestiaryConsumable.LairToken && kind != BestiaryConsumable.None;
        }

        /// <summary>计时类的时长（秒）；不计时的（道钉夹、诱饵、巢穴信物）返回 0。</summary>
        internal static float SecondsOf(BestiaryConsumable kind)
        {
            switch (kind)
            {
                case BestiaryConsumable.TideMossSalve:
                case BestiaryConsumable.Neutralizer:
                case BestiaryConsumable.HeatPatch:
                case BestiaryConsumable.InsulatingPatch:
                case BestiaryConsumable.BeeswaxCandle:
                case BestiaryConsumable.RepellentSmoke: return WardSeconds;
                case BestiaryConsumable.LightningStake: return StakeSeconds;
                case BestiaryConsumable.PumicePowder: return PumiceSeconds;
                case BestiaryConsumable.SeedBait: return BaitSeconds;
                default: return 0f;
            }
        }

        /// <summary>三件免疫类各挡什么；别的消耗品返回 None。</summary>
        internal static BestiaryWard WardsOf(BestiaryConsumable kind)
        {
            switch (kind)
            {
                case BestiaryConsumable.TideMossSalve: return BestiaryWard.Mud | BestiaryWard.Latch;
                case BestiaryConsumable.Neutralizer: return BestiaryWard.Poison;
                case BestiaryConsumable.HeatPatch: return BestiaryWard.Slow | BestiaryWard.Cold;
                default: return BestiaryWard.None;
            }
        }

        /// <summary>能不能用（见文件头）。判的顺序固定：主角 → 存档 / 出击 → 这一件自己的条件。</summary>
        internal static BestiaryUseVerdict Judge(BestiaryConsumable kind, BestiaryUseState s)
        {
            if (kind == BestiaryConsumable.None || !s.IsMain) return BestiaryUseVerdict.NotMain;
            if (kind == BestiaryConsumable.LairToken)
            {
                if (!s.LedgerWritable) return BestiaryUseVerdict.LedgerUnavailable;
                return s.TokenPending ? BestiaryUseVerdict.TokenPending : BestiaryUseVerdict.Use;
            }
            if (!s.InRaid) return BestiaryUseVerdict.NotInRaid;
            switch (kind)
            {
                case BestiaryConsumable.Lure:
                    if (s.RareFamilies <= 0) return BestiaryUseVerdict.NoRareHere;
                    if (s.RareOut >= BestiaryRules.RarePerRaid) return BestiaryUseVerdict.RareAlreadyOut;
                    return s.Active ? BestiaryUseVerdict.AlreadyActive : BestiaryUseVerdict.Use;
                case BestiaryConsumable.SpikeTrap:
                    return s.TrapsArmed >= TrapMax ? BestiaryUseVerdict.TrapsFull : BestiaryUseVerdict.Use;
                default:
                    return s.Active ? BestiaryUseVerdict.AlreadyActive : BestiaryUseVerdict.Use;
            }
        }

        // ---------------- 诱饵（计划 6.3：同一趟只用一个随机数） ----------------

        /// <summary>用了诱饵以后这个稀有家族按多少判：70%，家族本来就更高的不降。</summary>
        internal static float LureChance(float familyChance)
        {
            return Math.Max(familyChance, LureRareChance);
        }

        /// <summary>用了诱饵以后这个稀有家族在不在：与开图时同一个种子、同一个家族下标，只把门槛换成 LureChance。</summary>
        internal static bool LureRolls(int seed, int familyIndex, float familyChance)
        {
            return BestiaryRules.RareRolled(seed, familyIndex, LureChance(familyChance));
        }

        /// <summary>用诱饵后的结果：开图掷中的保持掷中（同一个数，70% 只会更宽），没中的按 70% 再看同一个数。</summary>
        internal static bool AfterLure(bool rolledAtOpen, int seed, int familyIndex, float familyChance)
        {
            return rolledAtOpen || LureRolls(seed, familyIndex, familyChance);
        }

        // ---------------- 计时 ----------------

        /// <summary>截止时刻还没到。</summary>
        internal static bool Active(float until, float now)
        {
            return now < until;
        }

        // ---------------- 引雷桩 ----------------

        /// <summary>落雷：落招（Strike）、落在目标脚下（Center = Target）、电属性。百兽志四招落雷、风暴区拟态的跳闸电弧（P11）与岚潮词条招雷都是这一种。</summary>
        internal static bool IsBolt(BestiaryAbility a)
        {
            return a != null && a.Kind == BestiaryAbilityKind.Strike && a.Center == BestiaryStrikeCenter.Target && a.Element == BestiaryAbilityElement.Electric;
        }

        /// <summary>落点离桩水平距离不超过 StakeRadius（含边界）就改劈桩。</summary>
        internal static bool StakeCatches(float stakeX, float stakeZ, float x, float z)
        {
            float dx = x - stakeX, dz = z - stakeZ;
            return dx * dx + dz * dz <= StakeRadius * StakeRadius;
        }

        // ---------------- 蜂蜡烛与驱兽烟：按数据表字段认，不按名字 ----------------

        /// <summary>官方动物底模的前缀（狼、熊、幽灵、冰狼……）：带这种底模的家族算野兽。</summary>
        internal const string BeastBasePrefix = "EnemyPreset_Animal_";
        /// <summary>幽灵：走法是「穿墙」（数据表 gait = phase）。</summary>
        internal const string GhostGait = "phase";

        /// <summary>蜂蜡烛赶得走：夜行（数据表 when = night）或幽灵（gait = phase）。巢穴主不算（Boss 不怕蜡烛）。</summary>
        internal static bool CandleRepels(BestiaryFamily f)
        {
            if (f == null || f.Slot == BestiarySlot.Lair) return false;
            return f.When == BestiaryWhen.Night || string.Equals(f.Gait, GhostGait, StringComparison.Ordinal);
        }

        /// <summary>
        /// 驱兽烟赶得走：底模里有官方动物底模的家族。巢穴主（Boss）与事件家族（赤月夜软泥这类只借狼的 AI、身体不是野兽）不算。
        /// </summary>
        internal static bool SmokeRepels(BestiaryFamily f)
        {
            if (f == null || f.Slot == BestiarySlot.Lair || f.Slot == BestiarySlot.Event) return false;
            for (int i = 0; i < f.Bases.Count; i++)
            {
                string b = f.Bases[i];
                if (b != null && b.StartsWith(BeastBasePrefix, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>水平距离严格小于半径就算进圈（正好在圈上的不赶）。</summary>
        internal static bool InsideRepel(float dx, float dz, float radius)
        {
            return dx * dx + dz * dz < radius * radius;
        }

        // ---------------- 道钉夹 ----------------

        /// <summary>脚踩上夹子：水平 TrapRadius 内（含边界）、高差不超过 TrapHeight。</summary>
        internal static bool TrapCatches(float dx, float dy, float dz)
        {
            return dx * dx + dz * dz <= TrapRadius * TrapRadius && Math.Abs(dy) <= TrapHeight;
        }

        /// <summary>夹得住谁：Boss（官方 isBoss、地图版 Boss、巢穴主）不触发，夹子留着等下一只；与主角同阵营的不触发。</summary>
        internal static bool TrapTriggers(bool hostile, bool boss, bool dead)
        {
            return hostile && !boss && !dead;
        }

        // ---------------- 浮石粉 ----------------

        /// <summary>空中且下落快过 PumiceFallSpeed 时压到它；起跳（向上）与落地不管。</summary>
        internal static bool ClampFall(bool onGround, float vy, out float clamped)
        {
            clamped = vy;
            if (onGround || vy >= -PumiceFallSpeed) return false;
            clamped = -PumiceFallSpeed;
            return true;
        }

#if BOSSRUSH_DEV
        internal static string DevPumiceProof(float peak, float airFrames, int clamps, float slack)
        {
            if (!(airFrames > 0f && peak > 0f)) return "no_treatment_fall_observed";
            if (clamps <= 0) return "pumice_clamp_not_observed";
            return peak > PumiceFallSpeed + slack ? "fall_not_slowed" : null;
        }
#endif

        // ---------------- 绝缘贴 ----------------

        /// <summary>
        /// 挂在 ElementFactor_Electricity 上的两条修饰：乘 −0.5（PercentageMultiply，官方在最后乘），出击图里下雨时再加 −0.2（Add，最先加），
        /// 让「官方雨天 +0.2」之后的总系数也正好减半：(S − 0.2) × 0.5 + 0.2 = 0.5 × (S + 0.2)。
        /// </summary>
        internal static void InsulationModifiers(bool rainyRaid, out float add, out float multiply)
        {
            add = rainyRaid ? -OfficialRainElectricBonus : 0f;
            multiply = InsulationScale - 1f;
        }

        /// <summary>照官方 Health.ElementFactor 的电那一支算总系数（stat 本值 S，没有别的百分比修饰时）。夹具用它核「正好减半」。</summary>
        internal static float ElectricFactor(float statBase, bool rainyRaid, bool insulated)
        {
            float add = 0f, multiply = 0f;
            if (insulated) InsulationModifiers(rainyRaid, out add, out multiply);
            float stat = (statBase + add) * Math.Max(0f, 1f + multiply);
            return rainyRaid ? stat + OfficialRainElectricBonus : stat;
        }

        // ---------------- 草籽饵 ----------------

        /// <summary>小动物离饵水平距离不超过 BaitRadius（含边界）就聚过来。</summary>
        internal static bool BaitGathers(float distSqr)
        {
            return distSqr <= BaitRadius * BaitRadius;
        }

        /// <summary>第 index 只围着饵站的位置偏移：金角错开方向、半径在 [BaitSpotMin, BaitSpotMax] 里轮换。</summary>
        internal static void BaitSpot(int index, out float dx, out float dz)
        {
            double angle = (index & 0xFFFF) * 2.399963229728653;
            float r = BaitSpotMin + (BaitSpotMax - BaitSpotMin) * ((index & 0xFFFF) % 4) / 3f;
            dx = (float)Math.Cos(angle) * r;
            dz = (float)Math.Sin(angle) * r;
        }
    }
}
