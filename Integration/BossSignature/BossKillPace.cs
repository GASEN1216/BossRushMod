// ============================================================================
// BossKillPace.cs - 自定义 Boss 的预定击杀时长：挂在 Boss 身上的进度表
// ============================================================================
// 数值与算法在 BossKillPaceRules。入口是 Patches/Combat/BossKillPacePatch：官方 Health.Hurt 算完暴击与护甲、
// 还没弹伤害数字的时候，所以跳出来的数字就是真掉的血。
//
// 谁有表：
//   1. 自动：身份是 Boss、名字是本 Mod 的（BossRush_ 开头，或已登记的老 Boss 键），玩家第一下打中时认出来挂上。以后新加的 Boss 不用登记。
//   2. 手动 Enroll：官方名字被岚化的首领、不带 Boss 身份的巢穴主、丧尸 Boss、望月川合龙班，和单独定了秒数的（岚君）。
// 官方 Boss、别的 Mod 的 Boss、小怪、玩家自己都没有表。只减玩家和遗种巢伙伴打出来的，Boss 互打照旧。
// 处决、撞车、砸月亮这类 realDamage 不减；龙焰灼烧也写着 realDamage，但它是持续伤害，照减（Scripted）。断招攒伤害用 Raw：按减伤前的算，配满的人断得动。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BossKillPace : MonoBehaviour
    {
        /// <summary>伤害再高，最快也要打几秒。</summary>
        internal float Seconds
        {
            get
            {
                if (seconds > 0f) return seconds;
                // 险境等倍率可能在登记后才生效，每次用当前生命上限。
                float maxHealth = health != null ? health.MaxHealth : 0f;
                return stormLair.HasValue ? BossKillPaceRules.LairSecondsFor(maxHealth, stormLair.Value)
                    : BossKillPaceRules.SecondsFor(maxHealth, strength);
            }
        }
        /// <summary>不归这里管的 Boss（官方的、别的 Mod 的）也挂一个空的，免得每一发子弹都重认一遍。</summary>
        internal bool Exempt { get; private set; }
        // 暂时岚化不得重置已有首领的时钟，也不得在离开风眼后多留一个限速器。
        internal static System.Action SaveEnrollment(CharacterMainControl boss)
        {
            BossKillPace original = Of(boss);
            bool wasExempt = original == null || original.Exempt;
            float scale = original != null ? original.strength : 1f;
            float limit = original != null ? original.seconds : 0f;
            bool? lair = original != null ? original.stormLair : null;
            return () =>
            {
                if (boss == null) return;
                BossKillPace current = boss.GetComponent<BossKillPace>();
                if (current == null || (original != null && current != original)) return;
                current.Exempt = wasExempt;
                current.strength = scale;
                current.seconds = limit;
                current.stormLair = lair;
            };
        }

        private BossKillClock clock;
        private Health health;
        private float seconds, strength = 1f, raw;
        // null 为非巢穴主。巢穴主在生成时定型，分裂体不登记。
        private bool? stormLair;

        internal float Dealt { get { return clock.Dealt; } }
        internal float Elapsed { get { return clock.Elapsed; } }

        /// <summary>给这只 Boss 定时长：strength 是强度系数，时长跟着生命上限走；seconds 填了就写死秒数。重复调用不清进度。</summary>
        internal static void Enroll(CharacterMainControl boss, float strength = 1f, float seconds = 0f, bool? stormLair = null)
        {
            if (boss == null) return;
            BossKillPace pace = boss.GetComponent<BossKillPace>();
            if (pace == null) pace = boss.gameObject.AddComponent<BossKillPace>();
            pace.Exempt = false;
            pace.health = boss.Health;
            pace.strength = strength;
            pace.seconds = seconds;
            pace.stormLair = stormLair;
        }

        /// <summary>官方算完暴击与护甲后的伤害（还没乘元素抗性）进来，减完出去。出错就照原样。</summary>
        internal static float Shape(Health health, ref DamageInfo info, float damage, out bool paced)
        {
            paced = false;
            try
            {
                // 官方在派发 OnHurt 之前先判死。过滤后的同一组分量供进度表与官方扣血使用。
                // 纯火保留零系数，空列表会被官方自动补成物理伤害。
                if (damage > 0f && ModBehaviour.IsFireProtectedDragon(health)) RemoveDragonFire(ref info);
                if (!(damage > 0f) || Scripted(info) || health == null || health.IsMainCharacterHealth
                    || !ZombieModeDamageRuntime.IsPlayerSideAttack(info.fromCharacter)) return damage;
                BossKillPace pace = Of(health.TryGetCharacter());
                if (pace == null || pace.Exempt) return damage;
                float weight = Weight(health, info.elementFactors);
                // 原版雨天火倍率再减 0.15，基础免火的幽灵因此会被断界戟打出超过上限的血。
                // 只截住玩家对本 Mod 首领造成的负总伤害。保留正和混合元素的折算、原生治疗和脚本伤害。
                if (weight < 0f)
                {
                    pace.raw = 0f;
                    return 0f;
                }
                pace.raw = damage * weight;
                if (!(pace.raw > 0f)) return damage;
                float life = health.CurrentHealth, maxHealth = health.MaxHealth, seconds = pace.Seconds;
                float shaped = pace.clock.Take(pace.raw, life, maxHealth, seconds, Time.time) / weight;
                // 只对记进进度的命中跳过官方逐元素最低 1 点，免得实扣多过记账。
                paced = maxHealth > 0f && seconds > 0f && !float.IsInfinity(maxHealth) && !float.IsInfinity(pace.raw) && !float.IsNaN(life);
                return shaped;
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("boss-kill-pace", "[BossKillPace] [WARNING] 这一下没减伤: " + e.Message);
                return damage;
            }
        }

        // DamageInfo 按值传递，元素列表却可能被同一发攻击的其他目标复用。
        private static void RemoveDragonFire(ref DamageInfo info)
        {
            List<ElementFactor> factors = info.elementFactors;
            if (factors == null) return;
            List<ElementFactor> filtered = null;
            for (int i = 0; i < factors.Count; i++)
            {
                if (factors[i].elementType != ElementTypes.fire || !(factors[i].factor > 0f)) continue;
                if (filtered == null) filtered = new List<ElementFactor>(factors);
                filtered[i] = new ElementFactor(ElementTypes.fire, 0f);
            }
            if (filtered != null) info.elementFactors = filtered;
        }

        /// <summary>兼容未经过元素过滤的受伤事件，记录延迟治疗最多可退的进度。</summary>
        internal static float FireRefundLimit(Health health, DamageInfo info)
        {
            if (health == null || !(info.finalDamage > 0f) || Scripted(info)
                || !ZombieModeDamageRuntime.IsPlayerSideAttack(info.fromCharacter)) return 0f;
            BossKillPace pace = health.GetComponentInParent<BossKillPace>();
            return pace == null || pace.Exempt ? 0f : Math.Min(info.finalDamage,
                pace.clock.RefundLimit(health.CurrentHealth, health.MaxHealth));
        }

        /// <summary>只在延迟治疗实际到账时退进度，没加上的血不算。</summary>
        internal static void RefundFire(Health health, float before, float limit)
        {
            if (health == null || !(limit > 0f) || !(health.CurrentHealth > before)) return;
            BossKillPace pace = health.GetComponentInParent<BossKillPace>();
            if (pace != null && !pace.Exempt)
                pace.clock.Refund(health.CurrentHealth - before, limit, health.MaxHealth);
        }

        /// <summary>脚本扣的血（处决、清场、撞车、砸月亮）不减。灼烧也可能是真实伤害：龙息那条每层每跳扣最大生命的 0.3%，漏过去半分钟就能烧死任何 Boss。</summary>
        private static bool Scripted(DamageInfo info)
        {
            return info.damageType == DamageTypes.realDamage && !info.isFromBuffOrEffect;
        }

        /// <summary>刚挨的这一下减伤前是多少。断招、碎部位按这个攒，不然时长定得越久越断不动。</summary>
        internal static float Raw(Health health, DamageInfo info)
        {
            BossKillPace pace = health != null && !Scripted(info) ? health.GetComponentInParent<BossKillPace>() : null;
            return pace != null && !pace.Exempt && pace.raw > info.finalDamage ? pace.raw : info.finalDamage;
        }

        /// <summary>招式里另外多扣的血（额头多疼一半）也走同一张表：damage 是减伤前的，返回实际该扣的。</summary>
        internal static float Extra(Health health, float damage)
        {
            BossKillPace pace = health != null ? health.GetComponentInParent<BossKillPace>() : null;
            return pace == null || pace.Exempt || !(damage > 0f) ? damage
                : pace.clock.Take(damage, health.CurrentHealth, health.MaxHealth, pace.Seconds, Time.time);
        }

        private static BossKillPace Of(CharacterMainControl c)
        {
            if (c == null) return null;
            BossKillPace pace = c.GetComponent<BossKillPace>();
            if (pace != null) return pace;
            string key = c.characterPreset != null ? c.characterPreset.nameKey : null;
            bool ours = !string.IsNullOrEmpty(key) && CodexBossCatalog.IsCustomBossKey(key);
            if (!ours && !c.isBossCharacter) return null;
            pace = c.gameObject.AddComponent<BossKillPace>();
            pace.Exempt = !ours && !OwnName(key);
            pace.health = c.Health;
            if (key == DragonKingConfig.BossNameKey) pace.strength = BossKillPaceRules.FinalBoss;
            return pace;
        }

        /// <summary>名字是不是本 Mod 起的。官方 Boss 和别的 Mod 刷的 Boss 都不碰。</summary>
        private static bool OwnName(string key)
        {
            return !string.IsNullOrEmpty(key) && key.StartsWith("BossRush_", StringComparison.Ordinal);
        }

        /// <summary>各元素占比乘抗性加起来，和官方那一段循环同一个算法。空的按物理算，官方也是这么补的。</summary>
        private static float Weight(Health health, List<ElementFactor> factors)
        {
            if (factors == null || factors.Count == 0) return health.ElementFactor(ElementTypes.physics);
            float sum = 0f;
            for (int i = 0; i < factors.Count; i++) sum += factors[i].factor * health.ElementFactor(factors[i].elementType);
            return sum;
        }
    }
}
