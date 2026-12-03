// ============================================================================
// BossLethalHealthProtectionPatch.cs - custom Boss lethal-health guard patch
// ============================================================================
// 作用：
//   - 修复龙裔遗族“复活”、焚天龙皇“孩儿护我”和逆鳞图腾都依赖 OnHurt
//     触发窗口，但原版 Health.Hurt() 会先进入死亡分支、最后才触发 OnHurt 的时序问题。
//   - 在 Health.Hurt() 内部写入致死 CurrentHealth 之前，针对仍有保命机制的目标
//     先把血量钳回到触发阈值，让后续 OnHurt / OnHurtEvent 还能正常启动保命逻辑。
// ============================================================================

using System;
using HarmonyLib;

namespace BossRush
{
    [HarmonyPatch(typeof(Health), nameof(Health.Hurt))]
    internal static class BossRushHealthHurtContextPatch
    {
        // hurtDepth 所有权改为逐调用 Harmony __state：
        // 只有本次 Prefix 实际执行了 hurtDepth++ 时，Finalizer 才递减。
        private static int hurtDepth;

        // 限频告警：Mode G staging 查询异常时最多每 5 秒打一条，OnHurt 热路径零分配
        private static float _lastStagingQueryFaultLogTime = -1000f;
        private const float StagingQueryFaultLogIntervalSeconds = 5f;

        internal static bool IsInsideHurt
        {
            get { return hurtDepth > 0; }
        }

        [HarmonyPrefix]
        private static bool Prefix(Health __instance, ref bool __result, ref bool __state)
        {
            __state = false;
            if (TidegateHazards.IsResolving(__instance) && !TidegateHazards.TryEnterImpact())
            {
                __result = false;
                return false;
            }

            // Mode G staging 屏障（加法分支）：先读静态 active bool 快速早返，
            // 未激活时零分配；命中已登记 clone/exact 身份时返回 false 并由 Felix 侧记 blocked-hit。
            // 静态 active false/查询异常/非 staging 时继续现有 ReverseScale/深度逻辑。
            if (IsModeGStagingBarrierArmed())
            {
                bool stagingBlocked = false;
                try
                {
                    stagingBlocked = ModeGRuntimeGates.IsModeGStagingHealthBlocked(__instance);
                }
                catch (Exception stagingQueryEx)
                {
                    stagingBlocked = false;
                    LogStagingQueryFaultLimited(stagingQueryEx);
                }

                if (stagingBlocked)
                {
                    __result = false;
                    return false;
                }
            }

            if (!TidegateHazards.IsResolving(__instance) && ReverseScaleAbilityManager.IsPostTriggerInvincible(__instance))
            {
                __result = false;
                return false;
            }

            hurtDepth++;
            __state = true;
            return true;
        }

        // 丧尸模式的致死前减伤 Transpiler 在独立类 ZombieModeHealthHurtDamagePatch：
        // 它遇到未知 IL 会拒绝安装，放在这里会连带本类的 Prefix / Finalizer 一起装不上，
        // 让 Mode G 屏障、逆鳞无敌和各 Boss 的致死钳制在所有模式同时失效。

        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception, bool __state)
        {
            // 只有本次调用实际 hurtDepth++ 过（Prefix 走到 __state = true）才递减
            if (__state && hurtDepth > 0)
            {
                hurtDepth--;
            }

            if (__exception != null) LogHurtFaultLimited(__exception);
            return __exception;
        }

        // Hurt 链路异常的原始栈（2026-09-29 Mode H 实机：DamageAction / ZoneDamage 触发的 NRE 只显示到
        // Health.Hurt_PatchN——带 Finalizer 的补丁方法会重抛，栈被截在补丁方法这一层，看不出是
        // 官方 Hurt 体、哪个监听器还是哪个 Mod 的补丁抛的）。异常照旧原样返回，这里只留证据；
        // 只在出异常时进来，5 秒节流，热路径零成本。
        private static float _lastHurtFaultLogTime = -1000f;

        private static void LogHurtFaultLimited(Exception exception)
        {
            try
            {
                float now = UnityEngine.Time.realtimeSinceStartup;
                if (now - _lastHurtFaultLogTime < 5f) return;
                _lastHurtFaultLogTime = now;
                UnityEngine.Debug.LogWarning("[BossRush] Health.Hurt 链路异常（原始栈，异常照常抛出）: " + exception);
            }
            catch
            {
                // 诊断日志失败不得影响宿主伤害流程
            }
        }

        /// <summary>
        /// Mode G staging 屏障静态开关快速早返（no-throw；异常视为未激活）。
        /// </summary>
        private static bool IsModeGStagingBarrierArmed()
        {
            try
            {
                return ModeGRuntimeGates.IsModeGStagingBarrierActive;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 限频打印 staging 查询异常（5 秒一条，避免 OnHurt 热路径日志风暴）。
        /// </summary>
        private static void LogStagingQueryFaultLimited(Exception ex)
        {
            try
            {
                float now = UnityEngine.Time.unscaledTime;
                if (now - _lastStagingQueryFaultLogTime >= StagingQueryFaultLogIntervalSeconds)
                {
                    _lastStagingQueryFaultLogTime = now;
                    ModBehaviour.DevLog("[ModeG] [WARNING] Hurt staging 查询异常，继续现有保护逻辑: " + ex.Message);
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(Health), "CurrentHealth", MethodType.Setter)]
    internal static class BossRushBossLethalHealthProtectionPatch
    {
        [HarmonyPrefix]
        private static void Prefix(Health __instance, ref float value)
        {
            // 只有已完成场景警告且实际命中的设施，在当前主角这一次官方 Hurt 内按致死处理。
            if (TidegateHazards.IsResolving(__instance) && BossRushHealthHurtContextPatch.IsInsideHurt)
            {
                value = 0f;
                return;
            }
            if (!BossRushHealthHurtContextPatch.IsInsideHurt ||
                __instance == null ||
                value > 0f)
            {
                return;
            }

            if (CoopAiPredictionHealthProtection.TryClamp(__instance, ref value)) return;

            if (TryClampReverseScale(__instance, ref value))
            {
                return;
            }

            if (TryClampDragonKing(__instance, ref value))
            {
                return;
            }

            if (TryClampDragonDescendant(__instance, ref value))
            {
                return;
            }

            TryClampPetNestCompanion(__instance, ref value);
        }

        private static bool TryClampReverseScale(Health health, ref float value)
        {
            if (!ReverseScaleAbilityManager.TryPrepareLethalProtectionDuringHurt(health))
            {
                return false;
            }

            value = ReverseScaleConfig.Instance.TriggerHealthThreshold;
            ModBehaviour.DevLog("[ReverseScale] 拦截致死伤害，保留逆鳞触发窗口");
            return true;
        }

        private static bool TryClampDragonKing(Health health, ref float value)
        {
            DragonKingAbilityController controller = health.GetComponent<DragonKingAbilityController>();
            if (controller == null)
            {
                controller = health.GetComponentInParent<DragonKingAbilityController>();
            }

            if (controller == null || !controller.ShouldClampLethalHealthDuringHurt())
            {
                return false;
            }

            value = DragonKingConfig.ChildProtectionHealthThreshold;
            ModBehaviour.DevLog("[DragonKing] 拦截致死伤害，保留孩儿护我触发窗口");
            return true;
        }

        private static bool TryClampDragonDescendant(Health health, ref float value)
        {
            DragonDescendantAbilityController controller = health.GetComponent<DragonDescendantAbilityController>();
            if (controller == null)
            {
                controller = health.GetComponentInParent<DragonDescendantAbilityController>();
            }

            if (controller == null || !controller.ShouldClampLethalHealthDuringHurt())
            {
                return false;
            }

            value = 1f;
            ModBehaviour.DevLog("[DragonDescendant] 拦截致死伤害，保留复活触发窗口");
            return true;
        }

        /// <summary>
        /// 致死钳制链第四消费者：遗种巢随从「重伤不死」（实施计划 步骤 0 / 步骤 7）。
        ///
        /// 契约：
        /// - 先读 PetNestCompanionAgent.IsCompanionArmed 静态 bool 快速早返，
        ///   未带崽时热路径零分配；
        /// - 本方法只负责钳血 + 登记退场：真正的退场、战痕落档与角色回收由
        ///   PetNestDownedHandler 在下一个宿主 tick 执行。在 Health.Hurt 的调用栈里
        ///   销毁角色、写存档、改场景状态是宿主崩溃的经典配方；
        /// - 身份查询异常一律返回 false（不钳），绝不打断宿主受伤流程。
        /// </summary>
        private static bool TryClampPetNestCompanion(Health health, ref float value)
        {
            if (!IsPetNestCompanionClampArmed())
            {
                return false;
            }

            if (!PetNestCompanionAgent.IsCompanionHealth(health))
            {
                return false;
            }

            value = 1f;
            PetNestCompanionAgent.NotifyLethalClamped(health);
            // 凶手由 PetNestDownedHandler 自己订阅官方 Health.OnHurt 静态事件记录：
            // 这里的 CurrentHealth setter 拿不到 DamageInfo，而给 Hurt 的 Prefix 加参数
            // 会动到既有 guard 断言的签名字面量（ReverseScale / ModeG 性能守卫都盯着它）。
            PetNestDownedHandler.NotifyLethalClamped(health);
            return true;
        }

        /// <summary>随从钳制静态开关快速早返（no-throw；异常视为未激活）。</summary>
        private static bool IsPetNestCompanionClampArmed()
        {
            try
            {
                return PetNestCompanionAgent.IsCompanionArmed;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
