// ============================================================================
// BestiaryItemCatalogTraits.cs - 9 把群系武器的特性（纯判据，夹具整份编译；PC3）
// ============================================================================
// 一把一个特性，下标就是群系下标（零号区 0 … 天空岛 8）；岚染版在原特性上加一档电：打中按几率给官方「触电」（麻痹减速）。
// 运行时在 BestiaryWeaponTraits（Integration/Bestiary/），只认主角手里开的枪、挥的近战（伤害里的 fromWeaponItemID 落在武器段）。
//
// 数值口径（名册 2.3 的持续秒伤 + 计划 3.6 的经济标尺）：
//   单体持续秒伤 = 名册秒伤 ×（注射枪再乘 1 + 标记增伤）。连锁与落点溅射只打「别的」敌人，不进单体秒伤。
//   本体（翻面前）单体秒伤不超过 132；岚染版不超过 190（风暴区那把 190，在祝融档）。夹具 TraitTests 逐把核。
//   流血、点燃、触电是官方状态：掉血 / 减速数值在官方状态预制体里，离线读不到，不进上限，由全自动验收实机读回。
// Boss 吃不吃控制（官方 CharacterMainControl.AddBuff 按 buffResist 拦状态；拉近 / 定身 / 击退是本包加的，自己定）：
//   Boss 指官方 isBoss、地图版 Boss（BestiaryMapBossLoot.Owns）与巢穴主（家族 slot = lair，身体由 BestiaryLairs 每帧推着走）。
//   拉近、钉住、击退：Boss 不吃；减速：Boss 吃一半；流血 / 点燃 / 触电：交给官方抗性。
// ============================================================================

using System;

namespace BossRush
{
    internal static partial class BestiaryItemCatalog
    {
        #region 纯判据

        internal const int TraitBleed = 0, TraitPin = 1, TraitIgnite = 2, TraitPierce = 3, TraitPull = 4,
            TraitMark = 5, TraitFrost = 6, TraitChain = 7, TraitBurst = 8;
        internal const int TraitCount = 9;
        internal static readonly string[] TraitIds = { "bleed", "pin", "ignite", "pierce", "pull", "mark", "frost", "chain", "burst" };

        /// <summary>锈钉霰弹枪：每颗弹丸的流血几率（官方按颗判，6 颗至少一颗出血约 74%）。</summary>
        internal const float BleedChancePerPellet = 0.2f;
        /// <summary>钉枪：每发叠一层减速，叠满（0.4）钉住 0.8 秒；钉过的目标 4 秒内不再钉；2 秒没再中就散。</summary>
        internal const float PinSlowPerHit = 0.08f, PinSlowCap = 0.4f, PinSlowSeconds = 2f, PinRootSeconds = 0.8f, PinCooldownSeconds = 4f;
        /// <summary>信号枪：每发点燃几率（官方「点燃」：持续掉血、护甲降低）。</summary>
        internal const float IgniteChance = 0.5f;
        /// <summary>草叉：穿刺 = 额外穿甲（官方护甲减伤 2 / (护甲 − 穿甲 + 2)）。</summary>
        internal const float PitchforkArmorPiercing = 2f;
        /// <summary>鱼叉枪：把目标往主角拉近至多 3 米，拉到离主角 1.8 米就停；拉速 12 米 / 秒（约 0.25 秒）。</summary>
        internal const float PullMeters = 3f, PullStopMeters = 1.8f, PullSpeed = 12f;
        /// <summary>注射枪：打中留标记 5 秒，主角对被标记的目标伤害 +8%。</summary>
        internal const float MarkBonus = 0.08f, MarkSeconds = 5f;
        /// <summary>冰霜狙：子弹减速 35%，2.5 秒。</summary>
        internal const float FrostSlow = 0.35f, FrostSlowSeconds = 2.5f;
        /// <summary>电弧手枪：打中后跳到 5 米内最近的 2 个别的敌人，每跳 40% 这一下的伤害（电系）。</summary>
        internal const int ChainJumps = 2;
        internal const float ChainRadius = 5f, ChainFraction = 0.4f;
        /// <summary>浮石投掷器：打中处炸开，2.5 米内别的敌人吃 50% 这一下的伤害。</summary>
        internal const float BurstRadius = 2.5f, BurstFraction = 0.5f;
        /// <summary>岚染一档电：打中给官方「触电」的几率；同一个目标 1 秒内最多一次。</summary>
        internal const float StormShockChance = 0.25f, StormShockCooldown = 1f;
        /// <summary>Boss 吃减速的倍率。</summary>
        internal const float BossSlowFactor = 0.5f;
        /// <summary>单体持续秒伤上限：本体 132（翻面前），岚染 190。</summary>
        internal const float PreFlipDpsCap = 132f, StormDpsCap = 190f;

        /// <summary>武器的特性下标（等于群系下标）；不是武器返回 -1。</summary>
        internal static int TraitOf(int typeId)
        {
            return GearSlotOf(typeId) == BestiaryItemIds.GearWeapon ? BiomeOf(typeId) : -1;
        }

        /// <summary>单体持续秒伤：岚染注射枪已计入标记，普通版另乘标记增伤（连锁、溅射只打别的敌人，不算）。</summary>
        internal static float EffectiveSingleTargetDps(int typeId)
        {
            int dps = WeaponSustainedDpsOf(typeId);
            return TraitOf(typeId) == TraitMark && !IsStormGear(typeId) ? dps * (1f + MarkBonus) : dps;
        }

        internal static float DpsCapOf(int typeId)
        {
            return IsStormGear(typeId) ? StormDpsCap : PreFlipDpsCap;
        }

        /// <summary>控制类（拉近、钉住、击退）Boss 一律不吃。</summary>
        internal static bool TakesControl(bool boss)
        {
            return !boss;
        }

        /// <summary>减速按 Boss 打折。</summary>
        internal static float ScaledSlow(float amount, bool boss)
        {
            return boss ? amount * BossSlowFactor : amount;
        }

        /// <summary>钉枪叠一层后的减速（上次叠层已过期就从 0 起叠），夹在 [0, PinSlowCap]。</summary>
        internal static float PinStack(float stack, float stackUntil, float now)
        {
            float start = now < stackUntil ? stack : 0f;
            return Math.Min(PinSlowCap, start + PinSlowPerHit);
        }

        /// <summary>叠满、不在冷却、不是 Boss 才钉。</summary>
        internal static bool PinTriggers(float stack, bool boss, float pinCooldownUntil, float now)
        {
            return !boss && stack >= PinSlowCap - 1e-4f && now >= pinCooldownUntil;
        }

        /// <summary>鱼叉要拉多远：离主角 distance 米，拉到 PullStopMeters 为止，最多 PullMeters；已在那以内返回 0。</summary>
        internal static float PullTravel(float distance)
        {
            if (!(distance > PullStopMeters)) return 0f;
            return Math.Min(PullMeters, distance - PullStopMeters);
        }

        /// <summary>主角对被标记的目标的伤害。</summary>
        internal static float MarkedDamage(float damage, bool marked)
        {
            return marked ? damage * (1f + MarkBonus) : damage;
        }

        /// <summary>连锁第 n 跳（0 起）的伤害；超出跳数返回 0。</summary>
        internal static float ChainDamage(float hitDamage, int jump)
        {
            return jump >= 0 && jump < ChainJumps && hitDamage > 0f ? hitDamage * ChainFraction : 0f;
        }

        /// <summary>落点溅射给别的敌人的伤害。</summary>
        internal static float BurstDamage(float hitDamage)
        {
            return hitDamage > 0f ? hitDamage * BurstFraction : 0f;
        }

        /// <summary>岚染触电：几率内（roll 在 [0, 1)）且这个目标上一次触电已过冷却。</summary>
        internal static bool StormShocks(float roll, float lastShockAt, float now)
        {
            return roll < StormShockChance && now - lastShockAt >= StormShockCooldown;
        }

        #endregion
    }
}
