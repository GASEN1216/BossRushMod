// ============================================================================
// PetNestDownedHandler.cs - 随从被打趴之后歇一会儿
// ============================================================================
// 「崽不会死」的落地：
//   致死钳制链第四消费者把随从的血钳到 1，然后**登记一次待处理**；真正的状态切换
//   发生在下一个宿主 tick，而不是 Hurt 内部——在 Health.Hurt 的调用栈里改 AI、改场景状态
//   是宿主崩溃的经典配方。
//
// 2026-12-03 起不再退场、不留战痕、不写存档：
//   1) 立刻上短无敌（避免钳血后同帧被连击真的打死）；
//   2) 下一 tick 交给 PetNestCompanionAgent.BeginRest：不出手、不掉血、跟在主人身边，
//      歇满 PetNestTuning.CompanionRestSeconds 秒恢复生命继续打。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>随从被打趴的处理器。钳制命中登记，宿主 tick 执行。</summary>
    internal static class PetNestDownedHandler
    {
        #region 待处理登记

        private static readonly object _lock = new object();
        private static bool _downedPending;

        /// <summary>短无敌的持有目标与到期时间（兜底解除见 ReleaseStaleInvincibility）。</summary>
        private static Health _invincibleHealth;
        private static float _invincibleUntilUnscaled;
        private static int _downedCount;

        /// <summary>是否有待处理的「被打趴」。</summary>
        internal static bool HasPendingDowned { get { return _downedPending; } }

        /// <summary>本次会话累计被打趴次数（诊断用）。</summary>
        internal static int DownedCount { get { return _downedCount; } }

        /// <summary>
        /// 致死钳制命中回调。**只登记，不动场景状态**：这里仍在 Health.Hurt 的调用栈里。
        /// 唯一的同步副作用是上短无敌，因为它必须在同一帧生效才能挡住连击。
        /// </summary>
        internal static void NotifyLethalClamped(Health health)
        {
            if (PetNestCoopRuntimeModule.TryNotifyDowned(health)) return;
            try
            {
                lock (_lock)
                {
                    if (_downedPending) return;
                    _downedPending = true;
                }

                if (health != null)
                {
                    // 正常路径下一 tick 就交给「歇着」接管；这里另记一个到期时间做兜底——
                    // 万一 Tick 没跑（模块被关掉、宿主异常），不能把一只永久无敌的随从留在场上。
                    health.SetInvincible(true);
                    _invincibleHealth = health;
                    _invincibleUntilUnscaled = Time.unscaledTime + PetNestTuning.DownedInvincibleSeconds;
                }
            }
            catch (Exception)
            {
                // 绝不打断宿主受伤流程
            }
        }

        #endregion

        #region 受伤订阅（官方 Health.OnHurt 静态事件）

        private static bool _hurtSubscribed;

        /// <summary>当前是否订阅着 OnHurt。</summary>
        internal static bool IsHurtSubscribed { get { return _hurtSubscribed; } }

        /// <summary>
        /// 幂等订阅官方 Health.OnHurt 静态事件（AGENTS.md 4.6：私有 bool 防重复订阅）。
        /// 跟随档靠它判断「主人开打了没有」。
        ///
        /// 只在**随从在场期间**订阅：OnHurt 是全场热路径，常驻订阅等于给每一次伤害
        /// 加一个委托调用。随从离场立刻退订，不带崽时零开销。
        /// </summary>
        internal static void EnsureHurtSubscribed()
        {
            if (_hurtSubscribed) return;
            try
            {
                Health.OnHurt += HandleAnyHurt;
                _hurtSubscribed = true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] [WARNING] 订阅 Health.OnHurt 失败，跟随档不会出手: " + e.Message);
            }
        }

        /// <summary>幂等退订。随从离场、切图、宿主销毁都要调。</summary>
        internal static void ShutdownHurtSubscription()
        {
            if (!_hurtSubscribed) return;
            _hurtSubscribed = false;
            try
            {
                Health.OnHurt -= HandleAnyHurt;
            }
            catch (Exception)
            {
                // 退订失败也要把标记清掉，避免重复订阅越滚越多
            }
        }

        /// <summary>全场受伤回调：只转给交战判定，非跟随档第一行就早返。</summary>
        private static void HandleAnyHurt(Health health, DamageInfo damageInfo)
        {
            try
            {
                if (health == null) return;
                PetNestCareService.NotifyHurt(health, damageInfo);
            }
            catch (Exception)
            {
                // 交战判定失败绝不打断宿主受伤流程
            }
        }

        #endregion

        #region 宿主 tick 执行

        /// <summary>宿主 tick：把被打趴的崽切到「歇着」。无待办时 O(1) 早返。</summary>
        internal static void Tick()
        {
            if (!_downedPending)
            {
                ReleaseStaleInvincibility();
                return;
            }
            lock (_lock)
            {
                if (!_downedPending) return;
                _downedPending = false;
            }

            _downedCount++;
            try
            {
                // 短无敌先还回去，随从组件只认自己加的那份无敌；同一帧里接上，中间没有空档
                Health hurt = _invincibleHealth;
                ReleaseInvincibility();
                PetNestCompanionAgent agent = PetNestCompanionRuntime.CompanionAgent;
                if (agent != null) agent.BeginRest();
                // 在家里被你误伤：拍拍土就好，不留在 1 血
                else if (hurt != null) hurt.SetHealth(hurt.MaxHealth);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 随从切到歇着失败: " + e.Message);
            }
        }

        /// <summary>
        /// 兜底解除超时的短无敌。正常路径下一 tick 就已经交出去，
        /// 它只防「Tick 停摆导致随从永久无敌」这一种极端情况。无待办时 O(1) 早返。
        /// </summary>
        private static void ReleaseStaleInvincibility()
        {
            if (_invincibleHealth == null) return;
            if (Time.unscaledTime < _invincibleUntilUnscaled) return;
            ReleaseInvincibility();
        }

        private static void ReleaseInvincibility()
        {
            Health health = _invincibleHealth;
            _invincibleHealth = null;
            _invincibleUntilUnscaled = 0f;
            if (health == null) return;
            try { health.SetInvincible(false); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 解除短无敌失败: " + e.Message);
            }
        }

        #endregion

        #region 清理

        /// <summary>角色离场时作废旧的待处理事件，避免下一帧套用到新随从；累计诊断次数保留。</summary>
        internal static void CancelPendingDowned()
        {
            lock (_lock)
            {
                _downedPending = false;
            }
            ReleaseInvincibility();
        }

        /// <summary>静态缓存重置（Mod 卸载 / 宿主重建）。</summary>
        internal static void ResetStaticCaches()
        {
            ShutdownHurtSubscription();
            CancelPendingDowned();
            _downedCount = 0;
        }

        #endregion
    }
}
