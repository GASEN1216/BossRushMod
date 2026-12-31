using System;

// 只保留官方克隆会读写的字段。天空岛遭遇表若被误调，直接失败。
internal sealed class CharacterRandomPreset
{
    public string name, nameKey;
    public bool setMeleeDamageMultiplier, setActiveByPlayerDistance = true, isBoss = true, dropBoxOnDead;
    public float forceTracePlayerDistance = 10f, health, damageMultiplier, meleeDamageMultiplier, moveSpeedFactor,
        bulletSpeedMultiplier, gunDistanceMultiplier, gunScatterMultiplier, gunCritRateGain, nightVisionAbility,
        aiCombatFactor, sightDistance, hearingAbility, reactionTime, shootDelay, nightReactionTimeFactor;
    public CharacterRandomPreset Clone() { return (CharacterRandomPreset)MemberwiseClone(); }
}

namespace BossRush
{
    internal sealed class SkyIslandBossProfile { public string VanillaPresetId { get; set; } }
    internal static class SkyIslandBossRules
    {
        public static SkyIslandBossProfile Find(string encounterId, int index)
        {
            throw new InvalidOperationException("Myriad must not look up a Sky Island encounter.");
        }
    }
}

namespace BossRush
{
    // BestiaryAbilityRules 编译名册校验的唯一外部常量，万间只调用 Geared。
    internal static class BestiaryEcologyRules { internal const float SpotRadius = 14f; }
}
