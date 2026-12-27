// ============================================================================
// ModeHFriendlyFireReceiverPatch.cs - 鸭王杯群战同队伤害屏障的拦截点（2026-09-29）
// ============================================================================
// owner 实测：鸭王杯群战里一个队的 Boss 会伤害自己的队友。
// 官方子弹本来就不打同队（Projectile 对 context.team 与受击者同队直接跳过）；漏网的是爆炸
// （ExplosionManager 在 canHurtSelf 时按 Teams.all 谁都炸）、近战挥砍的范围判定与部分 Boss 技能。
// 这三条都经 DamageReceiver.Hurt(DamageInfo) 进入受伤流程，在这里能同时看到攻击者与受击者。
//
// 为什么不挂在 Health.Hurt 上：那条链只允许 BossRushHealthHurtContextPatch 一个准入补丁，
// 签名是冻结字面量（ReverseScale / Mode G / 遗种巢守卫都盯着），不能加 DamageInfo 参数。
// Mode H 目录不允许新增 Harmony 补丁（ModeHStandInGuard），跨模块的受伤拦截点放在 Patches/Combat。
//
// 契约：先读 ModeHFriendlyFireBarrier.IsArmed 静态 bool 快速早返（非鸭王杯群战零开销）；
// 2026-10-24 起同一前缀还挂 ReceiverDamageScaling（自定义 Boss 部位减伤），参数改为 ref 才能改写伤害；
// 2026-12-01 起百兽志旗帜加成、岚潮 Boss 技能保险、群系武器特性（PC3）也挂在这里，各自一次 bool / 计数早返；
// 只拦「攻击者与受击者同队、都不是玩家、不是自伤」；判定 no-throw，异常一律放行。
// ============================================================================

using HarmonyLib;

namespace BossRush
{
    [HarmonyPatch(typeof(DamageReceiver), nameof(DamageReceiver.Hurt), new System.Type[] { typeof(DamageInfo) })]
    internal static class ModeHFriendlyFireReceiverPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(DamageReceiver __instance, ref DamageInfo damageInfo, ref bool __result)
        {
            // 同一拦截点上的第二个消费者：自定义 Boss 部位减伤（花瓣护核、铁皮箱体），未登记时一次计数早返。
            if (ReceiverDamageScaling.IsArmed) ReceiverDamageScaling.Apply(__instance, ref damageInfo);
            // 第三个消费者：百兽志旗帜加成（Bestiary/Banner），一面都没点亮时一次 bool 早返。
            if (BestiaryBanners.IsArmed) BestiaryBanners.Apply(__instance, ref damageInfo);
            // 第四个消费者：百兽志岚潮后 Boss 技能伤害 ×2 套单次保险（Bestiary/BossEncounters），没有登记 Boss 时一次计数早返。
            if (StormSurgeMapBuff.IsArmed) StormSurgeMapBuff.Apply(__instance, ref damageInfo);
            // 第五个消费者：按这一下的武器来源、当前标记与套装受击效果判断。
            if (BestiaryWeaponTraits.ShouldApply(damageInfo.fromWeaponItemID)) BestiaryWeaponTraits.Apply(__instance, ref damageInfo);
            if (!ModeHFriendlyFireBarrier.IsArmed) return true;
            Health health = null;
            try { health = __instance != null ? __instance.health : null; }
            catch { return true; }
            if (!ModeHFriendlyFireBarrier.ShouldBlock(health, damageInfo.fromCharacter)) return true;
            __result = false;
            return false;
        }
    }

    /// <summary>
    /// 联机房主：爆炸炸到队友的代理时，原生（High）转发给他本人并跳过原方法，上面那条前缀跟着不跑，岚潮技能倍率就丢了。
    /// 抢在转发之前补乘一次。只管爆炸：近身、弹体等命中在各自结算点先乘过，这里再乘就成了两遍。
    /// </summary>
    [HarmonyPatch(typeof(DamageReceiver), nameof(DamageReceiver.Hurt), new System.Type[] { typeof(DamageInfo) })]
    internal static class CoopTeammateStormSkillExplosionPatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(DamageReceiver __instance, ref DamageInfo damageInfo)
        {
            if (!StormSurgeMapBuff.IsArmed || !damageInfo.isExplosion || !BossRushCoop.IsHost) return;
            Health health = __instance != null ? __instance.health : null;
            if (health != null && CoopCombat.IsTeammate(health.TryGetCharacter())) StormSurgeMapBuff.Apply(__instance, ref damageInfo);
        }
    }
}
