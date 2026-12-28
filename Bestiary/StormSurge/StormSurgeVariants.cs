// ============================================================================
// StormSurgeVariants.cs - 岚染变种（BestiaryRaid.Spawn 的三行转发进来，P6；2026-12-22 改成看窝是不是岚眼）
// ============================================================================
//   是不是岚染  Roll：翻转前恒否；岚眼里的窝整窝是；巢穴主翻转后全部岚化；精英的手下跟着领队；不在窝里的（兽潮、诱饵引来的）
//               改由行动中的风眼临时赋予；分裂 / 蛋 / 召唤代刷出来的不另算。没岚染的本体照翻转前的数，不加强。
//   造之前      TuneClone（在克隆上，官方创建之前）：生命按槽位（500 / 550 / 400 / 1000，乘生命系数，不低于本体两倍），枪与近战伤害倍率 2.2，
//               经验按生命涨的倍数；岚化巢穴主生命 = BestiaryLairRules.HealthOf(档位, 岚化, 生命系数)。
//               玩家旋钮「岚潮强度」把多出来的部分按比例收回（StormSurgeRules.Toward / Blend）。
//   造之后      OnCreated（Adopt 之后）：标 BestiaryMember.Storm、抽 1 条岚染词条（和家族招式合得上的）；按这只实际拿的枪和子弹
//               套单次扣扳机保险（只压加上去的部分）；巢穴主以外挂上贴身的暖灰雾与鎏金细弧（特效库 BestiaryFxStormTaint，PC2；
//               岚化巢穴主的外观归巢穴包）。
// 配弹仍由官方按各底模生成，定制武器使用自己的兜底弹药。保险按实际武器和弹药估算。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class StormSurgeVariants
    {
#if BOSSRUSH_DEV
        /// <summary>F3：-1 照规则；0 一律本体；1 一律岚染（只在内存，验收结束由 F3 还原）。翻转前仍恒否。</summary>
        internal static int DevForceStorm = -1;
#endif

        /// <summary>这一只是不是岚染（BestiaryRaid.Spawn 第一步调）。nest：窝里出来的；eye：那处窝是岚眼。</summary>
        internal static bool Roll(BestiaryFamily family, BestiaryMember leader, bool brood, bool nest, bool eye)
        {
            if (family == null) return false;
            bool afterFlip = StormSurgeState.AfterFlip;
#if BOSSRUSH_DEV
            if (DevForceStorm >= 0 && afterFlip && !brood && leader == null && family.Slot != BestiarySlot.Lair && family.Slot != BestiarySlot.Event) return DevForceStorm >= 1;
#endif
            // 离窝的队伍由移动风眼逐只判定。临时沾染的领队不能把属性固化进下一只的预设。
            if (family.Slot != BestiarySlot.Lair && (leader == null ? !nest : leader.InPassingStorm)) return false;
            return StormSurgeRules.IsStorm(afterFlip, family.Slot, brood, leader != null, leader != null && leader.Storm, nest, eye, CurrentWeather());
        }

        /// <summary>BestiaryRuntimeModule.OnDestroy 调（静态缓存单 owner）。</summary>
        internal static void ResetStaticCaches()
        {
#if BOSSRUSH_DEV
            DevForceStorm = -1;
#endif
        }

        internal static BestiaryWeather CurrentWeather()
        {
            try { return BestiaryRules.WeatherOf((int)Duckov.Weathers.WeatherManager.GetWeather()); }
            catch (Exception) { return BestiaryWeather.Any; }
        }

        /// <summary>
        /// 官方创建之前，在克隆上调岚染数值（BestiaryActors.Tune 与巢穴主定数之后、机制库之前）。不是岚染什么都不做；
        /// 风痕（不出岚染）生命按绝对值写：StormSurgeRules.WindscarHealthOf(岚潮生命系数)，和岚染精英一样（PC2）。
        /// </summary>
        /// <returns>克隆调参时的岚潮强度，供异步创建完成后沿用。</returns>
        internal static float TuneClone(CharacterRandomPreset clone, BestiaryFamily family, bool storm, int tier)
        {
            if (clone != null && family != null && string.Equals(family.Id, StormSurgeRules.WindscarId, StringComparison.Ordinal))
            {
                clone.health = StormSurgeRules.WindscarHealthOf(StormSurgeTuning.LifeFactor);
                return 0f;
            }
            if (!storm || clone == null || family == null) return 0f;
            float factor = StormSurgeTuning.LifeFactor, strength = StormSurgeBuff.Strength();
            if (family.Slot == BestiarySlot.Lair)
            {
                clone.health = StormSurgeRules.Toward(BestiaryLairRules.HealthOf(tier, false, factor), BestiaryLairRules.HealthOf(tier, true, factor), strength);
                return strength;
            }
            float native = clone.health;
            float health = StormSurgeRules.StormHealth(family.Slot, native, factor);
            clone.exp = Mathf.RoundToInt(clone.exp * StormSurgeRules.Blend(StormSurgeRules.StormExpFactor(health, native, factor), strength));
            clone.health = StormSurgeRules.Toward(native, health, strength);
            float melee = clone.setMeleeDamageMultiplier ? clone.meleeDamageMultiplier : 1f;
            clone.damageMultiplier = StormSurgeRules.Toward(clone.damageMultiplier, StormSurgeRules.StormDamage, strength);
            clone.setMeleeDamageMultiplier = true;
            clone.meleeDamageMultiplier = StormSurgeRules.Toward(melee, StormSurgeRules.StormDamage, strength);
            return strength;
        }

        /// <summary>官方创建、Adopt 之后：标岚染、抽词条、套保险、挂贴身特效。不是岚染什么都不做。</summary>
        internal static void OnCreated(CharacterMainControl created, BestiaryMember member, BestiaryFamily family, CharacterRandomPreset source,
            CharacterRandomPreset clone, bool storm, int seed, int salt, float strength)
        {
            if (created == null || member == null || family == null) return;
            member.Storm = storm;
            if (!storm) return;
            member.StormMight = strength;
            member.StormAffix = StormSurgeRules.PickAffix(BestiaryAbilityRules.Find(family.Ability), seed, salt);
            if (family.Slot == BestiarySlot.Lair) return;
            float original = source != null ? source.damageMultiplier : 1f, target = clone != null ? clone.damageMultiplier : StormSurgeRules.StormDamage;
            float insured = StormSurgeRules.InsuredMultiplier(original, target, StormSurgeBuff.PullPerMultiplier(created));
            if (insured < target)
                StormSurgeBuff.ScaleStat(created.CharacterItem, StormSurgeBuff.StatGun.GetHashCode(), insured / target);
            CharacterMainControl main = CharacterMainControl.Main;
            member.StormFx = BestiaryFxStormTaint.Attach(created.transform, main != null ? main.transform : null);
        }
    }
}
