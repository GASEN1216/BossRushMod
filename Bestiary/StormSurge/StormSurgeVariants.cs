// ============================================================================
// StormSurgeVariants.cs - 岚染变种与岚潮后的百兽志本体（BestiaryRaid.Spawn 的三行转发进来，P6）
// ============================================================================
// 计划 6.1「翻转后的百兽志」：
//   掷不掷岚染  Roll：翻转前恒否；按官方天气取数据表 stormVariant 的概率（晴约三成、雨雪约五成、暴风全是）；巢穴主翻转后全部岚化；
//               精英的手下跟着领队；分裂 / 蛋 / 召唤代刷出来的不另掷。
//   造之前      TuneClone（在克隆上，官方创建之前）：岚染生命按槽位绝对值（900 / 990 / 720 / 1800，乘生命系数），枪与近战伤害倍率 2.2，
//               经验按「抬到这个生命的杂兵」算；岚化巢穴主生命 = BestiaryLairRules.HealthOf(档位, 岚化, 生命系数)。
//   造之后      OnCreated（Adopt 之后）：标 BestiaryMember.Storm、抽 1 条岚染词条（和家族招式合得上的）；岚染按这只实际拿的枪和子弹
//               套单次扣扳机保险（只压加上去的部分）；岚潮后的本体（不是岚染、不是巢穴主、不是代刷的）照官方杂兵门槛公式写进
//               这只角色自己的属性，精英领队再 ×2。岚染（巢穴主以外）挂上贴身的暖灰雾与鎏金细弧（特效库 BestiaryFxStormTaint，PC2；
//               岚化巢穴主的外观归巢穴包）。
// 偏差（交付说明里写明）：计划要岚染克隆的弹药品质固定 2 档，但官方 bulletQualityDistribution 是私有字段，Bestiary/ 禁止反射
//   （BestiarySpawnBudgetGuard）；这里不改弹药，保险按这只身上和枪里最狠的子弹算，仍保证一次扣扳机过 6 级甲不超过 20。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class StormSurgeVariants
    {
#if BOSSRUSH_DEV
        /// <summary>F3：-1 照规则掷；0 一律本体；1 一律岚染（只在内存，验收结束由 F3 还原）。翻转前仍恒否。</summary>
        internal static int DevForceStorm = -1;
#endif

        /// <summary>这一只是不是岚染（BestiaryRaid.Spawn 第一步调）。</summary>
        internal static bool Roll(BestiaryStormRatios ratios, BestiaryFamily family, BestiaryMember leader, bool brood, int seed, int salt)
        {
            if (family == null) return false;
            bool afterFlip = StormSurgeState.AfterFlip;
            float chance = StormSurgeRules.StormChance(CurrentWeather(), ratios);
#if BOSSRUSH_DEV
            if (DevForceStorm >= 0 && afterFlip && !brood && leader == null && family.Slot != BestiarySlot.Lair && family.Slot != BestiarySlot.Event) return DevForceStorm >= 1;
#endif
            return StormSurgeRules.IsStorm(afterFlip, family.Slot, brood, leader != null, leader != null && leader.Storm, chance,
                StormSurgeRules.Roll(seed, salt));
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
        internal static void TuneClone(CharacterRandomPreset clone, BestiaryFamily family, bool storm, int tier)
        {
            if (clone != null && family != null && string.Equals(family.Id, StormSurgeRules.WindscarId, StringComparison.Ordinal))
            {
                clone.health = StormSurgeRules.WindscarHealthOf(StormSurgeTuning.LifeFactor);
                return;
            }
            if (!storm || clone == null || family == null) return;
            float factor = StormSurgeTuning.LifeFactor;
            if (family.Slot == BestiarySlot.Lair)
            {
                clone.health = BestiaryLairRules.HealthOf(tier, true, factor);
                return;
            }
            float native = clone.health;
            float health = StormSurgeRules.StormHealth(family.Slot, factor);
            clone.exp = Mathf.RoundToInt(clone.exp * StormSurgeRules.StormExpFactor(health, native, factor));
            clone.health = health;
            clone.damageMultiplier = StormSurgeRules.StormDamage;
            clone.setMeleeDamageMultiplier = true;
            clone.meleeDamageMultiplier = StormSurgeRules.StormDamage;
        }

        /// <summary>官方创建、Adopt 之后：标岚染、抽词条、套保险、挂贴身特效；岚潮后的本体照杂兵公式。</summary>
        internal static void OnCreated(CharacterMainControl created, BestiaryMember member, BestiaryFamily family, CharacterRandomPreset source,
            bool storm, bool leaderless, bool brood, int seed, int salt)
        {
            if (created == null || member == null || family == null) return;
            member.Storm = storm;
            if (storm)
            {
                member.StormAffix = StormSurgeRules.PickAffix(BestiaryAbilityRules.Find(family.Ability), seed, salt);
                if (family.Slot == BestiarySlot.Lair) return;
                float original = source != null ? source.damageMultiplier : 1f;
                float insured = StormSurgeRules.InsuredMultiplier(original, StormSurgeRules.StormDamage, StormSurgeBuff.PullPerMultiplier(created));
                if (insured < StormSurgeRules.StormDamage)
                    StormSurgeBuff.ScaleStat(created.CharacterItem, StormSurgeBuff.StatGun.GetHashCode(), insured / StormSurgeRules.StormDamage);
                CharacterMainControl main = CharacterMainControl.Main;
                member.StormFx = BestiaryFxStormTaint.Attach(created.transform, main != null ? main.transform : null);
                return;
            }
            // 风痕的生命是绝对值（TuneClone），不再套杂兵门槛公式。
            if (!StormSurgeState.AfterFlip || brood || family.Slot == BestiarySlot.Lair
                || string.Equals(family.Id, StormSurgeRules.WindscarId, StringComparison.Ordinal)) return;
            StormSurgeBuff.TryBuffGrunt(created, family.Slot == BestiarySlot.Elite && leaderless ? StormSurgeRules.NativeEliteFactor : 1f);
        }
    }
}
