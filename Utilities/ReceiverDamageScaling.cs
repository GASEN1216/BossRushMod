using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>
    /// 受击体减伤登记：蚀日花冠「花瓣护核」与贪吃宝箱怪「铁皮箱体」，以及百兽志家族的「货箱挡身」正面减伤 /
    /// 「电磁盾」护盾（Bestiary/BestiaryEcologyAbilityEffects，成员自己的受击体）把各自的受击体登记进来，
    /// 由 Patches/Combat/ModeHFriendlyFireReceiverPatch（DamageReceiver.Hurt 前缀）在伤害进入官方 Health /
    /// HealthSimpleBase 之前按倍率缩小。没有登记时只读一次 Count 早返；倍率只允许 [0,1]，不会放大伤害。
    /// 登记由持有受击体的战斗 owner 在停战 / 销毁时撤销；切场景时整表清空。
    /// </summary>
    internal static class ReceiverDamageScaling
    {
        private struct ScalingRule
        {
            internal Func<DamageInfo, float> Multiplier;
            internal bool ProtectsHealth;
        }

        private static readonly Dictionary<DamageReceiver, ScalingRule> scalers =
            new Dictionary<DamageReceiver, ScalingRule>();

        internal static bool IsArmed { get { return scalers.Count > 0; } }

        internal static void Register(DamageReceiver receiver, Func<DamageInfo, float> multiplier, bool protectsHealth = false)
        {
            if (receiver == null || multiplier == null) return;
            scalers[receiver] = new ScalingRule { Multiplier = multiplier, ProtectsHealth = protectsHealth };
        }

        internal static void Unregister(DamageReceiver receiver)
        {
            if (!ReferenceEquals(receiver, null)) scalers.Remove(receiver);
        }

        internal static void Apply(DamageReceiver receiver, ref DamageInfo info)
        {
            if (scalers.Count == 0 || ReferenceEquals(receiver, null) || !(info.damageValue > 0f)) return;
            ScalingRule rule;
            if (scalers.TryGetValue(receiver, out rule)) Scale(rule.Multiplier, ref info);
        }

        private static void Scale(Func<DamageInfo, float> multiplier, ref DamageInfo info)
        {
            try
            {
                float scale = multiplier(info);
                if (scale >= 0f && scale < 1f) info.damageValue *= scale;
            }
            catch (Exception e) { ModBehaviour.DevLog("[ReceiverDamageScaling] 倍率计算失败，按原伤害处理: " + e.Message); }
        }

        // 主动命中直接扣血时，仍按核心受击体的保护计算。只取一次，避免同一条血量重复缩放。
        internal static void ApplyTo(Health health, ref DamageInfo info)
        {
            if (scalers.Count == 0 || health == null || !(info.damageValue > 0f)) return;
            foreach (var entry in scalers)
            {
                // 货箱、铁皮等局部护甲只保护对应部位，不应扩大到整条生命值。
                if (!entry.Value.ProtectsHealth) continue;
                DamageReceiver receiver = entry.Key;
                if (receiver == null || receiver.useSimpleHealth || receiver.health != health) continue;
                Scale(entry.Value.Multiplier, ref info);
                return;
            }
        }

        internal static void ResetStaticCaches()
        {
            scalers.Clear();
        }
    }
}
