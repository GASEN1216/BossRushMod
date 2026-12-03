// ============================================================================
// MutatorManager.cs - 每局变异词条核心管理器
// ============================================================================
// 模块说明：
//   负责词条的随机抽取、应用、清理。
//   提供全局静态修改器供掉落/流血系统读取。
//   提供 ApplyToEnemy 供敌人生成后调用。
//   提供 Boss 回血协程。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Stats;

namespace BossRush
{
    /// <summary>
    /// 变异词条核心管理器（静态单例模式）
    /// </summary>
    public static partial class MutatorManager
    {
        // ═══════════════════════════════════════════
        // 当前局状态
        // ═══════════════════════════════════════════

        /// <summary>当前局生效的词条列表</summary>
        private static readonly List<MutatorDefinition> _activeMutators = new List<MutatorDefinition>();

        /// <summary>
        /// 本局由出征令战帖指定的词条（2026-11-25）：先上、不占随机条数、不看「启用变异词条」开关，
        /// 词条角标上标「战帖」。退局随 RemoveAll 一起清。
        /// </summary>
        private static readonly HashSet<MutatorDefinition> _forcedMutators = new HashSet<MutatorDefinition>();

        /// <summary>当前局的运行时上下文</summary>
        private static MutatorContext _currentContext;

        /// <summary>词条系统是否处于激活状态</summary>
        public static bool IsActive { get; private set; }

        // ═══════════════════════════════════════════
        // 全局修改器（供外部系统读取）
        // ═══════════════════════════════════════════

        /// <summary>流血速率倍率（默认1.0）</summary>
        public static float BleedRateMultiplier { get; set; } = 1.0f;

        /// <summary>Boss 回血是否启用</summary>
        public static bool BossRegenEnabled { get; set; }

        // Boss 回血计时器
        private static float _bossRegenTimer;
        private const float BossRegenInterval = 10f;
        private const float BossRegenPercent = 0.05f;

        // 是否已订阅 Health.OnDead 死亡事件（防止重复订阅 / 跨局泄漏）
        private static bool _enemyKilledSubscribed;

        // 死亡回调重入守卫：防止"殉爆"等效果同帧连环触发死亡 → 无限递归 / 卡顿 / 秒杀玩家
        private static bool _dispatchingEnemyKilled;

        // ═══════════════════════════════════════════
        // 核心方法
        // ═══════════════════════════════════════════

        /// <summary>
        /// 模式启动时调用：随机抽取并应用词条。
        /// 支持传入种子，便于需要确定性随机的模式复用。
        /// </summary>
        /// <param name="player">玩家角色引用</param>
        /// <param name="count">抽取词条数量（默认2）</param>
        /// <param name="seed">随机种子（null=随机）</param>
        /// <param name="modeTag">当前模式标签，用于过滤只在特定模式生效的词条</param>
        /// <summary>按 <see cref="MutatorDefinition.Weight"/> 选一个下标；权重全为 0 时退回均匀抽取。</summary>
        internal static int PickWeightedIndex(List<MutatorDefinition> pool, System.Random rng)
        {
            double total = 0d;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && pool[i].Weight > 0f) total += pool[i].Weight;
            }
            if (total <= 0d) return rng.Next(pool.Count);
            double roll = rng.NextDouble() * total;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] == null || !(pool[i].Weight > 0f)) continue;
                roll -= pool[i].Weight;
                if (roll < 0d) return i;
            }
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                if (pool[i] != null && pool[i].Weight > 0f) return i;
            }
            return rng.Next(pool.Count);
        }

        /// <param name="forcedIds">战帖指定的词条 ID（出征令）：先上，不占 <paramref name="count"/>，同互斥组退出随机候选。</param>
        public static void RollAndApply(CharacterMainControl player, int count = 2, int? seed = null, string modeTag = null,
            IList<string> forcedIds = null)
        {
            if (BossRushCoop.IsClient) return;
            // 先清理上一局残留（防御性）
            RemoveAll();

            if (player == null)
            {
                ModBehaviour.DevLog("[Mutator] RollAndApply: player 为 null，跳过");
                return;
            }

            var rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();

            // 从词条池随机抽取（不重复），并剔除当前模式无法实际生效的词条
            var pool = new List<MutatorDefinition>();
            for (int i = 0; i < MutatorPool.All.Length; i++)
            {
                MutatorDefinition definition = MutatorPool.All[i];
                if (definition == null) continue;
                if (!definition.AllowsMode(modeTag)) continue;
                pool.Add(definition);
            }

            // 战帖指定的词条先上：它们是玩家在出征令上选的难度，不占随机条数；同互斥组的退出随机候选，
            // 免得随机再抽到一条同类的叠上去（例如伤口难愈之外又抽到血之契约）。
            _activeMutators.Clear();
            _forcedMutators.Clear();
            for (int f = 0; forcedIds != null && f < forcedIds.Count; f++)
            {
                MutatorDefinition forced = FindDefinition(forcedIds[f]);
                if (forced == null || !forced.AllowsMode(modeTag) || _forcedMutators.Contains(forced)) continue;
                _activeMutators.Add(forced);
                _forcedMutators.Add(forced);
                pool.Remove(forced);
                if (!string.IsNullOrEmpty(forced.ExclusiveGroup))
                {
                    string forcedGroup = forced.ExclusiveGroup;
                    pool.RemoveAll(other => other != null && other.ExclusiveGroup == forcedGroup);
                }
            }

            if (pool.Count == 0 && _activeMutators.Count == 0)
            {
                ModBehaviour.DevLog("[Mutator] RollAndApply: 当前模式无可用词条，modeTag=" + (modeTag ?? "null"));
                return;
            }

            int actualCount = Mathf.Min(Mathf.Max(0, count), pool.Count);

            // 按权重不放回抽取；抽中一条后，同一互斥组的其余词条退出本局候选（例如巨灵兵与群鼠战术）
            for (int i = 0; i < actualCount && pool.Count > 0; i++)
            {
                int idx = PickWeightedIndex(pool, rng);
                MutatorDefinition picked = pool[idx];
                _activeMutators.Add(picked);
                pool.RemoveAt(idx);
                if (!string.IsNullOrEmpty(picked.ExclusiveGroup))
                {
                    string group = picked.ExclusiveGroup;
                    pool.RemoveAll(other => other != null && other.ExclusiveGroup == group);
                }
            }

            // 创建上下文
            _currentContext = new MutatorContext { Player = player };
            coopPlayerItem = player.CharacterItem;

            // 逐条应用
            for (int i = 0; i < _activeMutators.Count; i++)
            {
                try
                {
                    _activeMutators[i].OnApply?.Invoke(_currentContext);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[Mutator] 应用词条 " + _activeMutators[i].Id + " 失败: " + e.Message);
                }
            }

            IsActive = true;
            _bossRegenTimer = 0f;

            // 若有词条注册了"敌人被击杀"回调，统一订阅一次 Health.OnDead（退局时在 RemoveAll 退订）
            TrySubscribeEnemyKilled();

            ModBehaviour.DevLog("[Mutator] 已抽取并应用 " + _activeMutators.Count +
                      " 条变异词条，modeTag=" + (string.IsNullOrEmpty(modeTag) ? "Default" : modeTag));
        }

        /// <summary>
        /// 模式结束时调用：清理所有词条效果。
        /// 必须覆盖所有退出路径（正常通关、死亡、手动退出）。
        /// </summary>
        public static void RemoveAll()
        {
            if (!IsActive && _activeMutators.Count == 0)
            {
                return; // 没有需要清理的
            }

            // 0. 退订死亡事件（务必在最前，避免静态事件跨局泄漏）
            TryUnsubscribeEnemyKilled();
            _dispatchingEnemyKilled = false;

            // 1. 集中清理敌人身上的 Modifier（针对仍然存活的敌人）
            if (_currentContext != null)
            {
                for (int i = 0; i < _currentContext.EnemyAppliedModifiers.Count; i++)
                {
                    var pair = _currentContext.EnemyAppliedModifiers[i];
                    if (pair.stat == null || pair.modifier == null) continue;
                    try { pair.stat.RemoveModifier(pair.modifier); } catch  { /* best-effort fallback intentionally ignored */ }
                }
                _currentContext.EnemyAppliedModifiers.Clear();

                // 2. 集中清理玩家身上的 Modifier
                for (int i = 0; i < _currentContext.PlayerAppliedModifiers.Count; i++)
                {
                    var pair = _currentContext.PlayerAppliedModifiers[i];
                    if (pair.stat == null || pair.modifier == null) continue;
                    try { pair.stat.RemoveModifier(pair.modifier); } catch  { /* best-effort fallback intentionally ignored */ }
                }
                _currentContext.PlayerAppliedModifiers.Clear();
            }

            // 3. 调用每个词条自己的 OnRemove（重置静态变量等）
            for (int i = 0; i < _activeMutators.Count; i++)
            {
                try
                {
                    _activeMutators[i].OnRemove?.Invoke(_currentContext);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[Mutator] 清理词条 " + _activeMutators[i].Id + " 失败: " + e.Message);
                }
            }

            _activeMutators.Clear();
            _forcedMutators.Clear();
            _currentContext = null;
            coopPlayerItem = null;

            // 4. 强制重置所有全局修改器（双保险）
            BleedRateMultiplier = 1.0f;
            BossRegenEnabled = false;
            _bossRegenTimer = 0f;

            IsActive = false;

            ModBehaviour.DevLog("[Mutator] 所有变异词条已清理");
        }

        /// <summary>
        /// 给新生成的敌人应用所有已启用的 EnemyBuff 类词条效果。
        /// 接入点：在敌人 CharacterMainControl 创建并激活后调用。
        /// </summary>
        public static void ApplyToEnemy(CharacterMainControl enemy)
        {
            if (!BossRushCoop.HasWorldAuthority) return;
            if (!IsActive) return;
            if (enemy == null) return;
            if (_currentContext == null) return;
            if (_currentContext.EnemySpawnCallbacks.Count == 0) return;

            for (int i = 0; i < _currentContext.EnemySpawnCallbacks.Count; i++)
            {
                try
                {
                    _currentContext.EnemySpawnCallbacks[i]?.Invoke(enemy);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[Mutator] ApplyToEnemy 回调失败: " + e.Message);
                }
            }
            MutatorCoopRuntimeModule.TrackEnemy(enemy);
        }

        /// <summary>这条词条是不是本局战帖指定的（词条角标标「战帖」）。</summary>
        public static bool IsForcedMutator(MutatorDefinition definition)
        {
            return definition != null && _forcedMutators.Contains(definition);
        }

        private static MutatorDefinition FindDefinition(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < MutatorPool.All.Length; i++)
            {
                MutatorDefinition definition = MutatorPool.All[i];
                if (definition != null && string.Equals(definition.Id, id, StringComparison.Ordinal)) return definition;
            }
            return null;
        }

        /// <summary>
        /// 获取当前生效的词条列表（只读，供 UI 展示）
        /// </summary>
        public static IReadOnlyList<MutatorDefinition> GetActiveMutators()
        {
            return _activeMutators;
        }

        /// <summary>
        /// 查询指定词条当前是否生效。
        /// 供模式级后处理在不重新叠加数值 Modifier 的前提下，兼容保留特殊行为类词条。
        /// </summary>
        public static bool HasActiveMutator(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;

            for (int i = 0; i < _activeMutators.Count; i++)
            {
                MutatorDefinition active = _activeMutators[i];
                if (active == null) continue;
                if (string.Equals(active.Id, id, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        // ═══════════════════════════════════════════
        // 敌人死亡事件（嗜血 / 殉爆等死亡触发词条）
        // ═══════════════════════════════════════════

        /// <summary>
        /// 若当前上下文里有词条注册了 EnemyKilledCallbacks，则订阅一次 Health.OnDead 静态事件。
        /// 幂等：重复调用只订阅一次。
        /// </summary>
        private static void TrySubscribeEnemyKilled()
        {
            if (BossRushCoop.IsClient) return;
            if (_enemyKilledSubscribed) return;
            if (_currentContext == null) return;
            if (_currentContext.EnemyKilledCallbacks.Count == 0) return;

            Health.OnDead += OnAnyCharacterDead;
            _enemyKilledSubscribed = true;
        }

        /// <summary>
        /// 退订 Health.OnDead。务必在退局时调用，避免静态事件跨局泄漏（项目里已有同类泄漏前例）。
        /// 幂等：未订阅时安全空转。
        /// </summary>
        private static void TryUnsubscribeEnemyKilled()
        {
            if (!_enemyKilledSubscribed) return;
            Health.OnDead -= OnAnyCharacterDead;
            _enemyKilledSubscribed = false;
        }

        /// <summary>
        /// Health.OnDead 转发器：只处理"敌人被玩家击杀"，再分发给各死亡触发词条回调。
        /// </summary>
        private static void OnAnyCharacterDead(Health deadHealth, DamageInfo damageInfo)
        {
            try
            {
                if (MutatorCoopRuntimeModule.TryHandleEnemyKilled(deadHealth, damageInfo)) return;
                if (!IsActive || _currentContext == null) return;
                if (_currentContext.EnemyKilledCallbacks.Count == 0) return;
                if (deadHealth == null) return;
                if (damageInfo.isFromBuffOrEffect) return;

                // 重入守卫：若一次死亡分发过程中（如殉爆）又触发了新的死亡，
                // 不再递归分发，避免同帧连环爆炸把玩家瞬间炸死 / 深递归卡死。
                if (_dispatchingEnemyKilled) return;

                CharacterMainControl dead = deadHealth.TryGetCharacter();
                CharacterMainControl player = _currentContext.Player;
                if (player == null) return;

                // 跳过玩家自己的死亡
                if (dead != null && object.ReferenceEquals(dead, player)) return;

                // 仅统计玩家造成的击杀（与套装效果同款判定）
                if (damageInfo.fromCharacter == null) return;
                if (!object.ReferenceEquals(damageInfo.fromCharacter, player)) return;

                Vector3 pos = dead != null && dead.transform != null
                    ? dead.transform.position
                    : damageInfo.damagePoint;

                ModBehaviour owner = ModBehaviour.Instance;
                if (owner != null)
                    owner.StartCoroutine(DispatchEnemyKilledNextFrame(owner, _currentContext, dead, pos, LevelManager.Instance));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Mutator] OnAnyCharacterDead 异常: " + e.Message);
            }
        }

        private static IEnumerator DispatchEnemyKilledNextFrame(ModBehaviour owner, MutatorContext context,
            CharacterMainControl dead, Vector3 pos, LevelManager level)
        {
            yield return null;
            while (true)
            {
                if (owner == null || !IsActive || !ReferenceEquals(context, _currentContext)
                    || level == null || !ReferenceEquals(level, LevelManager.Instance)
                    || context.Player == null || !ReferenceEquals(context.Player, CharacterMainControl.Main)
                    || context.Player.Health == null || context.Player.Health.IsDead) yield break;
                if (!BossRushUI.IsGamePaused()) break;
                yield return null;
            }

            _dispatchingEnemyKilled = true;
            try
            {
                for (int i = 0; i < context.EnemyKilledCallbacks.Count; i++)
                {
                    // 回调可能终止本局（天降殉爆可伤玩家）；不能继续派发旧 context。
                    if (!IsActive || !ReferenceEquals(context, _currentContext)) break;
                    try
                    {
                        context.EnemyKilledCallbacks[i]?.Invoke(dead, pos);
                    }
                    catch (Exception e)
                    {
                        ModBehaviour.DevLog("[Mutator] EnemyKilled 回调失败: " + e.Message);
                    }
                }
            }
            finally
            {
                _dispatchingEnemyKilled = false;
            }
        }

        // ═══════════════════════════════════════════
        // Boss 回血 Tick
        // ═══════════════════════════════════════════

        /// <summary>
        /// 在 Update 中调用：处理 Boss 回血逻辑。
        /// 仅在 BossRegenEnabled 时生效，每 10 秒回复 5% 最大血量。
        /// </summary>
        /// <param name="deltaTime">Time.deltaTime</param>
        /// <param name="aliveBosses">当前存活的 Boss 列表（可为 null）</param>
        public static void TickBossRegen(float deltaTime, List<MonoBehaviour> aliveBosses)
        {
            if (!BossRushCoop.HasWorldAuthority) return;
            if (!BossRegenEnabled) return;
            if (aliveBosses == null || aliveBosses.Count == 0) return;

            _bossRegenTimer += deltaTime;
            if (_bossRegenTimer < BossRegenInterval) return;

            _bossRegenTimer -= BossRegenInterval;

            // 给所有存活 Boss 回血
            for (int i = 0; i < aliveBosses.Count; i++)
            {
                if (aliveBosses[i] == null) continue;
                try
                {
                    CharacterMainControl boss = aliveBosses[i] as CharacterMainControl;
                    if (boss == null || boss.Health == null) continue;
                    if (boss.Health.IsDead) continue;

                    float healAmount = boss.Health.MaxHealth * BossRegenPercent;
                    boss.Health.AddHealth(healAmount);
                }
                catch  { /* best-effort fallback intentionally ignored */ }
            }
        }
    }
}
