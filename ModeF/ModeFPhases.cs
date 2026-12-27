using System;
using System.Collections.Generic;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using Duckov.UI;
using Duckov.Utilities;

namespace BossRush
{
    internal sealed partial class ModeFRuntimeModule
    {
        #region Mode F 阶段常量

        private const float MODEF_PREPARATION_DURATION = 180f;
        private const float MODEF_BOUNTY_DURATION = 180f;
        private const float MODEF_HUNTSTORM_DURATION = 180f;

        private const float MODEF_BLEED_RATE_PREPARATION = 0.01f;
        private const float MODEF_BLEED_RATE_BOUNTY = 0.015f;
        private const float MODEF_BLEED_RATE_HUNTSTORM = 0.02f;
        private const float MODEF_BLEED_RATE_EXTRACTION = 0.03f;

        private const float MODEF_HEAL_NORMAL_KILL = 0.30f;
        private const float MODEF_HEAL_BOUNTY_KILL = 0.45f;
        private const float MODEF_HEAL_BOUNTY_PER_EXTRA_MARK = 0.05f;
        private const float MODEF_HEAL_BOUNTY_MAX = 0.60f;
        // 成长奖励与成长上限必须同为入场最大生命的比例，否则本局击杀量根本无法填满上限、命火永远充不满。
        private const float MODEF_MAX_HP_GROWTH_RATIO_NORMAL = 0.04f;
        private const float MODEF_MAX_HP_GROWTH_CAP_RATIO = 0.50f;
        // 命火过载的常量、状态与流程见 ModeF/ModeFBloodfire.cs。
        private const float MODEF_HUNTSTORM_UNMARKED_SPEED_BONUS = 0.5f;
        private const float MODEF_EXTRACTION_ALL_SPEED_BONUS = 0.5f;
        private const float MODEF_FORCED_TRACE_DISTANCE = 500f;
        private const float MODEF_BOSS_RETARGET_INTERVAL = 1.5f;
        private const float MODEF_BOSS_INTEGRITY_CHECK_INTERVAL = 1f;

        /// <summary>Mode F 最大生命成长 Modifier 引用（用于清理）</summary>
        private Modifier modeFMaxHealthModifier = null;
        /// <summary>
        /// 每只 Boss 的移速 Modifier 记录。一只 Boss 会挂两条（WalkSpeed + RunSpeed），
        /// 所以存 record 列表而不是单个 Modifier：官方角色没有 "MoveSpeed" 这个 stat
        /// （那是 Animator 参数名，AGENTS §14），必须分别挂到两个真实 stat 上。
        /// </summary>
        private readonly Dictionary<CharacterMainControl, List<BossRushStatModifierRecord>>
            modeFBossMoveSpeedModifiers
            = new Dictionary<CharacterMainControl, List<BossRushStatModifierRecord>>();
        private readonly Dictionary<CharacterMainControl, float> modeFBossAppliedSpeedBonuses
            = new Dictionary<CharacterMainControl, float>();
        private readonly Dictionary<CharacterMainControl, CharacterMainControl> modeFBossForcedTargets
            = new Dictionary<CharacterMainControl, CharacterMainControl>();
        private readonly Dictionary<CharacterMainControl, AICharacterController> modeFBossAiControllers
            = new Dictionary<CharacterMainControl, AICharacterController>();
        private float modeFBossRetargetTimer = 0f;
        private float modeFBossIntegrityTimer = 0f;
        // 普通退出仍等待 0.25 秒；等待期间的实体由模块保留，宿主销毁时兜底回收。
        private readonly Dictionary<GameObject, Coroutine> modeFDeferredExitBossObjects = new Dictionary<GameObject, Coroutine>();
        /// <summary>防止 ApplyModeFBleedDamage 致死 + TickModeF 帧首检测 重复触发 OnModeFPlayerDeath</summary>
        private bool modeFPlayerDeathHandled = false;

        #endregion

        #region Mode F 状态机

        /// <summary>
        /// 初始化并启动 Mode F 状态机
        /// </summary>
        private void StartModeFRun()
        {
            try
            {
                // 上一局若在 ExitModeF 中途抛出，残留的成长 Modifier 只能靠这里摘除：
                // 一旦丢掉引用就再也没有第二条路径可以撤销它。
                CleanupModeFPlayerMaxHealthGrowth();
                modeFState.CurrentPhase = ModeFPhase.None;
                modeFState.PhaseElapsed = 0f;
                modeFState.TempMaxHealthGrowth = 0f;
                modeFState.BloodfireCharge = 0f;
                modeFState.BloodfireOverloadActive = false;
                modeFState.BloodfireOverloadRemaining = 0f;
                modeFState.PlayerKillCount = 0;
                modeFState.PlayerBountyMarks = 0;
                modeFPendingUtilityRewardCounts.Clear();
                ResetModeFUiCaches();
                MarkModeFPlayerNameTagDirty();
                modeFBossRetargetTimer = 0f;
                modeFBossIntegrityTimer = 0f;
                modeFHiddenBossId = 0;
                modeFPlayerDeathHandled = false;
                modeFPendingRespawnCount = 0;
                modeFRespawnInFlightCount = 0;
                modeFHandledBossDeathIds.Clear();
                ResetModeFPlayerBountyKillLatch();
                modeFBossDeathHandlers.Clear();
                modeFBossLootHandlers.Clear();
                modeFBossForcedTargets.Clear();
                modeFBossAppliedSpeedBonuses.Clear();
                modeFBossAiControllers.Clear();
                ClearModeFBloodfireOverloadModifiers();
                modeFHasActiveFortificationHighlight = false;
                modeFOldestFadedHighlight = 0f;
                MarkModeFBountyLeaderDirty();
                EnsureModeFPlayerNameTag();

                EnterModeFPhase(ModeFPhase.Preparation);
                ModBehaviour.DevLog("[ModeF] 状态机已启动，进入准备阶段");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] StartModeFRun 失败: " + e.Message);
            }
        }

        /// <summary>
        /// 每帧 Tick Mode F 状态机
        /// </summary>
        internal void TickModeF(float deltaTime)
        {
            if (!modeFActive || !modeFState.IsActive) return;

            try
            {
                // 检查玩家是否死亡
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null || player.Health == null || player.Health.IsDead)
                {
                    OnModeFPlayerDeath();
                    return;
                }

                // 推进阶段计时
                modeFState.PhaseElapsed += deltaTime;

                TickModeFBloodfireOverload(deltaTime);

                // 持续掉血
                ApplyModeFBleedDamage(player, deltaTime);
                UpdateModeFPlayerNameTag();
                if (Time.frameCount % 120 == 0)
                {
                    UpdateModeFPendingUtilityRewards();
                }

                RefreshModeFBountyLeaderIfDirty();
                UpdateModeFBountyRadarUI();
                // 阶段 / 剩余时间 / 命火常驻状态卡（取代旧的每 15 秒一条状态横幅，审美审查 UB-06）
                ModeFStatusHud.Tick(modeFState, MODEF_BLOODFIRE_MAX_CHARGE);
                UpdateModeFFortificationHighlights();
                UpdateFortPlacementMode();
                UpdateModeFRepairSelection();

                if (modeFState.CurrentPhase != ModeFPhase.Preparation)
                {
                    modeFBossRetargetTimer += deltaTime;
                    if (modeFBossRetargetTimer >= MODEF_BOSS_RETARGET_INTERVAL)
                    {
                        modeFBossRetargetTimer = 0f;
                        RefreshModeFBossTargets();
                    }
                }

                // 检查阶段切换
                CheckModeFPhaseTransition();
                RefreshModeFBountyLeaderIfDirty();

                modeFBossIntegrityTimer += deltaTime;
                if (modeFBossIntegrityTimer >= MODEF_BOSS_INTEGRITY_CHECK_INTERVAL)
                {
                    modeFBossIntegrityTimer = 0f;
                    // Mode F Boss 自检是兜底逻辑，不需要每帧扫描全部 Boss。
                    ModeFBossIntegrityCheck();
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] TickModeF 失败: " + e.Message);
            }
        }

        /// <summary>
        /// 进入指定阶段
        /// </summary>
        private void EnterModeFPhase(ModeFPhase phase)
        {
            try
            {
                modeFState.CurrentPhase = phase;
                modeFState.PhaseElapsed = 0f;

                // 阶段横幅配色走 token（审美审查 UB-06 / UB-25）：模式名 DangerText，阶段名 WarningText，
                // 撤离阶段 SuccessText；旧版是纯红纯黄纯绿加竖线。
                switch (phase)
                {
                    case ModeFPhase.Preparation:
                        modeFState.PhaseDuration = MODEF_PREPARATION_DURATION;
                        owner.ShowBigBanner(L10n.T(
                            ModBehaviour.RichDangerTag + "血猎追击</color> · " + ModBehaviour.RichWarningTag + "准备阶段</color> 开始！持续 180 秒",
                            ModBehaviour.RichDangerTag + "Blood Hunt</color> · " + ModBehaviour.RichWarningTag + "Preparation Phase</color> started! 180 seconds"
                        ));
                        ModBehaviour.DevLog("[ModeF] 进入准备阶段 (180s, 1%/s)");
                        break;

                    case ModeFPhase.Bounty:
                        modeFState.PhaseDuration = MODEF_BOUNTY_DURATION;
                        GenerateBountyList();
                        TryFulfillModeFPendingRespawns();
                        owner.ShowBigBanner(L10n.T(
                            ModBehaviour.RichDangerTag + "血猎追击</color> · " + ModBehaviour.RichWarningTag + "悬赏阶段</color> 开始！悬赏名单已生成",
                            ModBehaviour.RichDangerTag + "Blood Hunt</color> · " + ModBehaviour.RichWarningTag + "Bounty Phase</color> started! Bounty list generated"
                        ));
                        ModBehaviour.DevLog("[ModeF] 进入悬赏阶段 (180s, 1.5%/s)");
                        break;

                    case ModeFPhase.HuntStorm:
                        modeFState.PhaseDuration = MODEF_HUNTSTORM_DURATION;
                        owner.ShowBigBanner(L10n.T(
                            ModBehaviour.RichDangerTag + "血猎追击</color> · " + ModBehaviour.RichDangerTag + "猎潮阶段</color> 开始！Boss 全面追杀！",
                            ModBehaviour.RichDangerTag + "Blood Hunt</color> · " + ModBehaviour.RichDangerTag + "Hunt Storm</color> started! All bosses hunting you!"
                        ));
                        ModBehaviour.DevLog("[ModeF] 进入猎潮阶段 (180s, 2%/s)");
                        break;

                    case ModeFPhase.Extraction:
                        modeFState.PhaseDuration = float.MaxValue;
                        SpawnFinalExtractionPoint();
                        owner.ShowBigBanner(L10n.T(
                            ModBehaviour.RichDangerTag + "血猎追击</color> · " + ModBehaviour.RichSuccessTag + "撤离阶段</color> 开始！撤离点已生成，速速撤离！",
                            ModBehaviour.RichDangerTag + "Blood Hunt</color> · " + ModBehaviour.RichSuccessTag + "Extraction Phase</color> started! Extraction point spawned, evacuate now!"
                        ));
                        ModBehaviour.DevLog("[ModeF] 进入撤离阶段 (无限, 3%/s)");
                        break;
                }

                ApplyModeFPhasePressure();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] EnterModeFPhase 失败: " + e.Message);
            }
        }

        /// <summary>
        /// 检查是否需要切换阶段
        /// </summary>
        private void CheckModeFPhaseTransition()
        {
            if (modeFState.PhaseElapsed < modeFState.PhaseDuration) return;

            switch (modeFState.CurrentPhase)
            {
                case ModeFPhase.Preparation:
                    EnterModeFPhase(ModeFPhase.Bounty);
                    break;
                case ModeFPhase.Bounty:
                    EnterModeFPhase(ModeFPhase.HuntStorm);
                    break;
                case ModeFPhase.HuntStorm:
                    EnterModeFPhase(ModeFPhase.Extraction);
                    break;
                // Extraction 无限持续
            }
        }

        /// <summary>当前 Mode F 阶段，供 F3 验收断言阶段推进是否真的发生。</summary>
        internal ModeFPhase ModeFCurrentPhaseForValidation
        {
            get { return modeFState != null ? modeFState.CurrentPhase : ModeFPhase.None; }
        }

        /// <summary>
        /// Dev 验收专用：把当前阶段的计时推到时长上限，然后走既有 CheckModeFPhaseTransition。
        /// 真实阶段机（EnterModeFPhase 的 banner / GenerateBountyList / SpawnFinalExtractionPoint
        /// / ApplyModeFPhasePressure）因此完整执行——这里只是把「等 180 秒」换成「时间到了」，
        /// 不另写一条跳转路径，否则测的就不是玩家那条链了。
        /// </summary>
        internal bool DebugAdvanceModeFPhaseForValidation(out string reason)
        {
            reason = null;
            if (!ModBehaviour.DevModeEnabled) { reason = "dev_mode_disabled"; return false; }
            if (!modeFActive || modeFState == null || !modeFState.IsActive)
            {
                reason = "mode_f_not_active";
                return false;
            }
            if (modeFState.CurrentPhase == ModeFPhase.Extraction)
            {
                reason = "already_final_phase";
                return false;
            }

            ModeFPhase before = modeFState.CurrentPhase;
            try
            {
                modeFState.PhaseElapsed = modeFState.PhaseDuration;
                CheckModeFPhaseTransition();
            }
            catch (Exception e)
            {
                reason = e.GetType().Name + ":" + e.Message;
                return false;
            }

            if (modeFState.CurrentPhase == before)
            {
                reason = "phase_did_not_advance_from_" + before;
                return false;
            }
            ModBehaviour.DevLog("[ModeF] [Validation] 阶段推进: " + before + " -> " + modeFState.CurrentPhase);
            return true;
        }

        /// <summary>
        /// 应用持续掉血
        /// </summary>
        private void ApplyModeFBleedDamage(CharacterMainControl player, float deltaTime)
        {
            try
            {
                float rate = GetModeFBleedRate();
                if (rate <= 0f) return;

                // 变异词条：流血速率倍率
                if (MutatorManager.IsActive && MutatorManager.BleedRateMultiplier != 1.0f)
                {
                    rate *= MutatorManager.BleedRateMultiplier;
                }

                if (modeFState.BloodfireOverloadActive)
                {
                    rate *= MODEF_BLOODFIRE_BLEED_MULTIPLIER;
                }

                Health health = player.Health;
                if (health == null || health.IsDead) return;

                if (modeFState.InitialMaxHealthSnapshot <= 0.01f && health.MaxHealth > 0.01f)
                {
                    modeFState.InitialMaxHealthSnapshot = health.MaxHealth;
                    ModBehaviour.DevLog("[ModeF] [WARNING] 初始最大生命快照缺失，已回填为当前最大生命: " + modeFState.InitialMaxHealthSnapshot);
                }

                float damage = rate * modeFState.InitialMaxHealthSnapshot * deltaTime;
                if (damage <= 0f) return;

                // Mode F 的持续掉血属于模式规则，不应再被护甲/元素减伤抵消。
                float nextHealth = health.CurrentHealth - damage;
                if (nextHealth > 0f)
                {
                    ModeFBleedAnimation.SetHealth(health, nextHealth);
                    return;
                }

                health.CurrentHealth = Mathf.Max(health.CurrentHealth, 1f);

                DamageInfo lethalDamage = new DamageInfo(player);
                lethalDamage.damageValue = Mathf.Max(Mathf.Max(modeFState.InitialMaxHealthSnapshot, health.MaxHealth), 100f);
                lethalDamage.damageType = DamageTypes.realDamage;
                lethalDamage.ignoreArmor = true;
                lethalDamage.ignoreDifficulty = true;
                lethalDamage.damagePoint = player.transform.position + Vector3.up;
                lethalDamage.damageNormal = Vector3.up;
                lethalDamage.AddElementFactor(ElementTypes.physics, 1f);
                lethalDamage.AddElementFactor(ElementTypes.fire, 1f);
                lethalDamage.AddElementFactor(ElementTypes.poison, 1f);
                lethalDamage.AddElementFactor(ElementTypes.electricity, 1f);
                lethalDamage.AddElementFactor(ElementTypes.space, 1f);
                lethalDamage.AddElementFactor(ElementTypes.ghost, 1f);
                lethalDamage.AddElementFactor(ElementTypes.ice, 1f);
                health.Hurt(lethalDamage);

                if (!health.IsDead)
                {
                    // 某些兜底死亡路径不会触发 Health.OnDead，这里手动补记亡魂数据。
                    owner.RecordManualDeathWraithData_DeathWraith(
                        player,
                        lethalDamage,
                        "ModeFBleedFallback");
                    health.CurrentHealth = 0f;
                }

                OnModeFPlayerDeath();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] ApplyModeFBleedDamage 失败: " + e.Message);
                // 致死路径异常时仍需确保死亡处理被触发，否则玩家卡在 1HP 不死不活
                try { OnModeFPlayerDeath(); } catch { }
            }
        }

        /// <summary>
        /// 获取当前阶段的掉血率
        /// </summary>
        private float GetModeFBleedRate()
        {
            switch (modeFState.CurrentPhase)
            {
                case ModeFPhase.Preparation: return MODEF_BLEED_RATE_PREPARATION;
                case ModeFPhase.Bounty: return MODEF_BLEED_RATE_BOUNTY;
                case ModeFPhase.HuntStorm: return MODEF_BLEED_RATE_HUNTSTORM;
                case ModeFPhase.Extraction: return MODEF_BLEED_RATE_EXTRACTION;
                default: return 0f;
            }
        }

        /// <summary>
        /// 击杀 Boss 后的回血和最大生命成长
        /// </summary>
        private (float healAmount, float maxHealthGain, float bloodfireGain, bool overloadStarted, float overloadExtension)
            ApplyModeFKillReward(bool isBountyBoss, int victimMarks)
        {
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null || player.Health == null || player.Health.IsDead)
                {
                    return (0f, 0f, 0f, false, 0f);
                }

                Health health = player.Health;
                int resolvedVictimMarks = Mathf.Max(0, victimMarks);
                float initialMaxHealth = modeFState.InitialMaxHealthSnapshot;
                if (initialMaxHealth <= 0.01f)
                {
                    initialMaxHealth = health.MaxHealth;
                    modeFState.InitialMaxHealthSnapshot = initialMaxHealth;
                }

                // 回血始终按入场生命计算，避免随本局最大生命成长继续放大。
                float healPercent;
                if (isBountyBoss)
                {
                    int extraMarks = Mathf.Max(0, resolvedVictimMarks - 1);
                    healPercent = Mathf.Min(
                        MODEF_HEAL_BOUNTY_MAX,
                        MODEF_HEAL_BOUNTY_KILL + extraMarks * MODEF_HEAL_BOUNTY_PER_EXTRA_MARK);
                }
                else
                {
                    healPercent = MODEF_HEAL_NORMAL_KILL;
                }
                float healAmount = initialMaxHealth * healPercent;
                float beforeHeal = health.CurrentHealth;
                health.CurrentHealth = Mathf.Min(beforeHeal + healAmount, health.MaxHealth);
                // 气泡只报实际回复。下方提高上限时补的生命另列。
                healAmount = Mathf.Max(0f, health.CurrentHealth - beforeHeal);
                ModBehaviour.DevLog("[ModeF] 击杀回血: " + healAmount.ToString("F1") + " (bounty=" + isBountyBoss + ")");

                float growthUnit = initialMaxHealth * MODEF_MAX_HP_GROWTH_RATIO_NORMAL;
                float growthReward = isBountyBoss ? growthUnit * Mathf.Max(1, resolvedVictimMarks) : growthUnit;
                float growthCap = Mathf.Max(1f, initialMaxHealth * MODEF_MAX_HP_GROWTH_CAP_RATIO);
                float previousGrowth = Mathf.Clamp(modeFState.TempMaxHealthGrowth, 0f, growthCap);
                float appliedGrowth = Mathf.Min(growthReward, Mathf.Max(0f, growthCap - previousGrowth));
                float overflowGrowth = Mathf.Max(0f, growthReward - appliedGrowth);
                float actualMaxHealthGain = 0f;

                if (appliedGrowth > 0.001f)
                {
                    try
                    {
                        Item characterItem = player.CharacterItem;
                        Stat maxHealthStat = characterItem != null ? BossStatScaling.GetGrowthStat(characterItem, "MaxHealth") : null;
                        if (maxHealthStat == null)
                        {
                            throw new InvalidOperationException("玩家 MaxHealth Stat 不可用");
                        }

                        float oldMaxHealth = health.MaxHealth;
                        if (modeFMaxHealthModifier != null)
                        {
                            try { modeFMaxHealthModifier.RemoveFromTarget(); } catch { }
                        }

                        modeFState.TempMaxHealthGrowth = previousGrowth + appliedGrowth;
                        modeFMaxHealthModifier = new Modifier(ModifierType.Add, modeFState.TempMaxHealthGrowth, owner);
                        maxHealthStat.AddModifier(modeFMaxHealthModifier);

                        float raisedMaxHealth = health.MaxHealth;
                        actualMaxHealthGain = Mathf.Max(0f, raisedMaxHealth - oldMaxHealth);
                        health.CurrentHealth = Mathf.Min(health.CurrentHealth + actualMaxHealthGain, raisedMaxHealth);
                        ModBehaviour.DevLog("[ModeF] 最大生命成长: +" + actualMaxHealthGain.ToString("F1")
                            + " (bounty=" + isBountyBoss
                            + ", victimMarks=" + resolvedVictimMarks
                            + ", 总计+" + modeFState.TempMaxHealthGrowth.ToString("F1")
                            + ", 上限+" + growthCap.ToString("F1") + ")");
                    }
                    catch (Exception e)
                    {
                        ModBehaviour.DevLog("[ModeF] [WARNING] 最大生命成长 Modifier 失败: " + e.Message);
                        // 状态必须与实际生效的 Modifier 保持一致，否则后续击杀会按虚高的成长量
                        // 计算上限余量，提前判定到顶。
                        modeFState.TempMaxHealthGrowth = previousGrowth;
                        modeFMaxHealthModifier = null;
                        appliedGrowth = 0f;
                        overflowGrowth = 0f;
                    }
                }

                bool overloadStarted;
                float overloadExtension;
                float bloodfireGain = ApplyModeFBloodfireKillReward(
                    player,
                    overflowGrowth,
                    growthCap,
                    isBountyBoss,
                    out overloadStarted,
                    out overloadExtension);

                return (healAmount, actualMaxHealthGain, bloodfireGain, overloadStarted, overloadExtension);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] ApplyModeFKillReward 失败: " + e.Message);
                return (0f, 0f, 0f, false, 0f);
            }
        }

        /// <summary>
        /// 玩家死亡处理
        /// </summary>
        private void OnModeFPlayerDeath()
        {
            if (modeFPlayerDeathHandled) return;
            modeFPlayerDeathHandled = true;

            bool exitAttempted = false;
            try
            {
                ModBehaviour.DevLog("[ModeF] 玩家死亡，Mode F 失败");

                owner.ShowBigBanner(L10n.T(
                    ModBehaviour.RichDangerTag + "血猎追击失败！</color> 你倒在了血猎场上...",
                    ModBehaviour.RichDangerTag + "Blood Hunt Failed!</color> You fell on the hunting grounds..."
                ));

                // 印记清零、不发奖励
                modeFState.PlayerBountyMarks = 0;
                MarkModeFPlayerNameTagDirty();
                modeFState.TempMaxHealthGrowth = 0f;

                ExitModeF();
                exitAttempted = true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] OnModeFPlayerDeath 失败: " + e.Message);
            }
            finally
            {
                if (!exitAttempted && modeFActive)
                {
                    try { ExitModeF(); } catch (Exception exitEx) { ModBehaviour.DevLog("[ModeF] [ERROR] OnModeFPlayerDeath 强制退出失败: " + exitEx.Message); }
                }
            }
        }

        private void CleanupModeFPlayerMaxHealthGrowth()
        {
            Modifier growthModifier = modeFMaxHealthModifier;
            modeFMaxHealthModifier = null;
            // 只有本局确实授予过成长时才钳制，避免把官方超量治疗、其他 Mod 或装备 Buff 造成的
            // 超额生命一并压掉——那些不是 Mode F 的账。
            bool hadGrowth = growthModifier != null || modeFState.TempMaxHealthGrowth > 0.001f;
            modeFState.TempMaxHealthGrowth = 0f;

            if (growthModifier != null)
            {
                try
                {
                    // Modifier 在场景切换清理期间仍保留最初绑定的 Stat 目标。
                    growthModifier.RemoveFromTarget();
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ModeF] [WARNING] 最大生命成长 Modifier 清理失败: " + e.Message);
                }
            }

            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                Health health = player != null ? player.Health : null;
                if (health == null || !hadGrowth)
                {
                    return;
                }

                float restoredMaxHealth = health.MaxHealth;
                if (restoredMaxHealth > 0f && health.CurrentHealth > restoredMaxHealth)
                {
                    float previousHealth = health.CurrentHealth;
                    health.SetHealth(restoredMaxHealth);
                    ModBehaviour.DevLog("[ModeF] 退出时钳制超额生命: "
                        + previousHealth.ToString("F1") + " -> " + health.CurrentHealth.ToString("F1")
                        + " / " + restoredMaxHealth.ToString("F1"));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] 退出时生命钳制失败: " + e.Message);
            }
        }

        /// <summary>
        /// 退出 Mode F，清理所有临时状态
        /// </summary>
        internal void ExitModeF(bool showEndMessage = true)
        {
            try
            {
                if (!modeFActive && !modeFCleanupPending) return;

                // 取消只退还已消费但未落地的工事物品，不是新增奖励。
                CancelFortPlacement();
                if (!modeFRuntimeDestroyed)
                {
                    // 正常退出保持待领奖励发放；宿主销毁只回收运行态。
                    FlushModeFPendingUtilityRewards(true);
                }
                else
                {
                    modeFPendingUtilityRewardCounts.Clear();
                    modeFPendingUtilityRewardTypeScratch.Clear();
                }

                ModBehaviour.DevLog("[ModeF] 退出 Mode F 模式");

                modeFActive = false;
                modeFState.IsActive = false;
                InvalidateModeFSession();

                // 清理变异词条（覆盖正常通关 / 玩家死亡 / 手动退出）
                owner.ClearModeDMutators("ModeF");

                EndModeFBloodfireOverload(false);

                // 撤销本局最大生命成长后，当前生命也必须回落到恢复后的真实上限。
                CleanupModeFPlayerMaxHealthGrowth();
                modeFBossRetargetTimer = 0f;
                modeFBossIntegrityTimer = 0f;
                modeFPlayerDeathHandled = false;
                modeFPendingRespawnCount = 0;
                modeFRespawnInFlightCount = 0;
                modeFHandledBossDeathIds.Clear();
                ResetModeFPlayerBountyKillLatch();
                CleanupModeFPlayerNameTag();
                CleanupModeFBountyRadarUI();
                ModeFStatusHud.Dispose();
                CleanupModeFExtractionMapMarker();
                ResetModeFUiCaches();
                ClearModeFBossMoveSpeedModifiers();
                modeFState.ExtractionResolved = true;

                try
                {
                    if (modeFState.ActiveExtractionArea != null)
                    {
                        EvacuationCountdownUI.Release(modeFState.ActiveExtractionArea);
                    }
                }
                catch { }

                try
                {
                    if (modeFState.ActiveExtractionArea != null && modeFState.ActiveExtractionArea.gameObject != null)
                    {
                        UnityEngine.Object.Destroy(modeFState.ActiveExtractionArea.gameObject);
                    }
                }
                catch { }

                RestoreOriginalExtractionPoints();

                // 清理所有存活 Boss
                RunScopedRegistry.ForEachReverse(
                    modeFState.ActiveBosses,
                    boss =>
                    {
                        Teams? bossTeam = null;
                        if (!(boss == null))
                        {
                            try { bossTeam = boss.Team; } catch { }
                        }

                        CleanupModeFBossRuntimeState(boss, bossTeam);
                        RetireModeFActiveBossAtExit(boss);
                    },
                    (e, boss) => ModBehaviour.DevLog("[ModeF] [WARNING] Cleanup active boss failed: " + e.Message));

                // H2: 清理 Boss 成长 Modifier 缓存
                modeFBossModifiers.Clear();
                modeFBossDeathHandlers.Clear();
                modeFBossLootHandlers.Clear();
                modeFBossForcedTargets.Clear();
                modeFBossAppliedSpeedBonuses.Clear();
                modeFBossAiControllers.Clear();
                modeFBountyLeaderDirty = false;
                modeFBountyLeaderPreferred = null;
                modeFHasActiveFortificationHighlight = false;
                modeFOldestFadedHighlight = 0f;
                ResetModeESharedRuntimeAfterModeF();

                // 清理工事
                CleanupAllModeFortifications();

                // 清理商人和快递员
                merchantRuntime.CleanupModeEMerchant();
                owner.DestroyCourierNPC();

                // 清理龙息Buff处理器
                DragonBreathBuffHandler.Cleanup();

                // 重置状态
                modeFState.Reset();
                modeFActiveBossSet.Clear();
                ClearModeFBossRegenCache();
                owner.ClearModeDEnemyRecoveryState();
                ClearAllModeFBossPlunderLootState();
                modeFCleanupPending = false;


                if (showEndMessage)
                {
                    owner.ShowMessage(L10n.T(
                        "血猎追击模式已结束！",
                        "Blood Hunt ended!"
                    ));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] ExitModeF 失败: " + e.Message);
            }
        }

        private void RetireModeFActiveBossAtExit(CharacterMainControl boss)
        {
            if (object.ReferenceEquals(boss, null))
            {
                return;
            }

            try
            {
                AICharacterController ai = null;
                try { ai = GetModeFBossAIController(boss); } catch { }
                if (ai != null)
                {
                    try { ai.searchedEnemy = null; } catch { }
                    try { ai.noticed = false; } catch { }
                    try { ai.forceTracePlayerDistance = 0f; } catch { }
                    try { ai.enabled = false; } catch { }
                }

                try { boss.SetRunInput(false); } catch { }
                try { boss.dropBoxOnDead = false; } catch { }

                GameObject bossObject = null;
                try { bossObject = boss.gameObject; } catch { }
                if (bossObject == null)
                {
                    return;
                }

                try
                {
                    if (bossObject.activeSelf)
                    {
                        bossObject.SetActive(false);
                    }
                }
                catch { }

                if (modeFRuntimeDestroyed)
                {
                    // 宿主已进入销毁，不能依赖它再推进 0.25 秒后的协程。
                    UnityEngine.Object.Destroy(bossObject);
                }
                else
                {
                    modeFDeferredExitBossObjects[bossObject] = null;
                    modeFDeferredExitBossObjects[bossObject] = owner.StartCoroutine(DestroyModeFExitBossDeferred(bossObject));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] RetireModeFActiveBossAtExit failed: " + e.Message);
            }
        }

        private System.Collections.IEnumerator DestroyModeFExitBossDeferred(GameObject bossObject)
        {
            if (bossObject == null)
            {
                modeFDeferredExitBossObjects.Remove(bossObject);
                yield break;
            }

            yield return new WaitForSeconds(0.25f);

            if (bossObject != null)
            {
                UnityEngine.Object.Destroy(bossObject);
            }
            modeFDeferredExitBossObjects.Remove(bossObject);
        }

        private void CleanupModeFDeferredExitBossObjects()
        {
            foreach (KeyValuePair<GameObject, Coroutine> pending in modeFDeferredExitBossObjects)
            {
                try
                {
                    if (owner != null && pending.Value != null) owner.StopCoroutine(pending.Value);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ModeF] [WARNING] 销毁时停止退出延迟协程失败: " + e.Message);
                }
                try
                {
                    GameObject bossObject = pending.Key;
                    if (bossObject != null) UnityEngine.Object.Destroy(bossObject);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[ModeF] [WARNING] 清理退出延迟实体失败: " + e.Message);
                }
            }
            modeFDeferredExitBossObjects.Clear();
        }

        /// <summary>
        /// 获取阶段中文名
        /// </summary>
        internal static string GetModeFPhaseName(ModeFPhase phase)
        {
            switch (phase)
            {
                case ModeFPhase.Preparation: return L10n.T("准备阶段", "Preparation");
                case ModeFPhase.Bounty: return L10n.T("悬赏阶段", "Bounty");
                case ModeFPhase.HuntStorm: return L10n.T("猎潮阶段", "Hunt Storm");
                case ModeFPhase.Extraction: return L10n.T("撤离阶段", "Extraction");
                default: return "";
            }
        }

        // 同一次施压中，常规阵营的成员排除相同的友军，悬赏排序也相同。
        // 只共享这一批的结果。补位和脱困时单独施压，始终按当时的印记重新判断。
        private readonly Dictionary<Teams, CharacterMainControl> modeFBountyTargetsByTeam
            = new Dictionary<Teams, CharacterMainControl>();

        private void ApplyModeFPhasePressure()
        {
            var targets = modeFState.CurrentPhase == ModeFPhase.Bounty ? modeFBountyTargetsByTeam : null;
            // 同步派发期间共用主角引用与词条状态，单个目标的存活和阵营仍实时判断。
            CharacterMainControl player = CharacterMainControl.Main;
            bool bloodhound = targets != null && MutatorManager.HasActiveMutator("enemy_bloodhound");
            try
            {
                for (int i = 0; i < modeFState.ActiveBosses.Count; i++)
                {
                    ApplyModeFPressure(modeFState.ActiveBosses[i], targets, player, bloodhound);
                }
            }
            finally
            {
                if (targets != null) targets.Clear();
            }
        }

        private void RefreshModeFBossTargets()
        {
            ApplyModeFPhasePressure();
        }

        private AICharacterController GetModeFBossAIController(CharacterMainControl boss)
        {
            if (boss == null)
            {
                return null;
            }

            AICharacterController ai = null;
            if (modeFBossAiControllers.TryGetValue(boss, out ai) && ai != null)
            {
                return ai;
            }

            ai = boss.GetComponentInChildren<AICharacterController>(true);
            if (ai != null)
            {
                modeFBossAiControllers[boss] = ai;
            }
            else
            {
                modeFBossAiControllers.Remove(boss);
            }

            return ai;
        }

        private bool TryApplyModeFBossTarget(CharacterMainControl boss, AICharacterController ai,
            CharacterMainControl target, bool targetIsPlayer)
        {
            if (boss == null || ai == null || target == null || target.mainDamageReceiver == null)
            {
                return false;
            }

            // 官方 AI.Update 每帧会按这个距离把 searchedEnemy 改回玩家。
            // 追悬赏 Boss 时必须解除强追，否则下一轮又会取消并重建同一条路径。
            ai.forceTracePlayerDistance = targetIsPlayer
                ? Mathf.Max(ai.forceTracePlayerDistance, MODEF_FORCED_TRACE_DISTANCE)
                : 0f;
            ai.traceTargetChance = 1f;
            ai.noticed = true;
            boss.SetRunInput(true);

            CharacterMainControl lastTarget = null;
            bool sameTarget = modeFBossForcedTargets.TryGetValue(boss, out lastTarget) &&
                              lastTarget == target &&
                              ai.searchedEnemy == target.mainDamageReceiver;
            if (sameTarget)
            {
                return true;
            }

            ai.searchedEnemy = target.mainDamageReceiver;
            try { ai.SetTarget(target.mainDamageReceiver.transform); } catch { }
            try { ai.SetNoticedToTarget(target.mainDamageReceiver); } catch { }
            try { ai.MoveToPos(target.transform.position); } catch { }
            modeFBossForcedTargets[boss] = target;
            return true;
        }

        internal void ApplyModeFPressureToBoss(CharacterMainControl boss)
        {
            bool bloodhound = modeFState.CurrentPhase == ModeFPhase.Bounty && MutatorManager.HasActiveMutator("enemy_bloodhound");
            ApplyModeFPressure(boss, null, CharacterMainControl.Main, bloodhound);
        }

        private void ApplyModeFPressure(CharacterMainControl boss, Dictionary<Teams, CharacterMainControl> targets,
            CharacterMainControl player, bool bloodhound)
        {
            try
            {
                if (boss == null || boss.CharacterItem == null)
                {
                    return;
                }

                float speedBonus = 0f;
                bool forcePlayerTarget = modeFState.CurrentPhase == ModeFPhase.HuntStorm ||
                                         modeFState.CurrentPhase == ModeFPhase.Extraction;
                if (forcePlayerTarget)
                {
                    int marks;
                    modeFState.BountyMarksByCharacterId.TryGetValue(boss.GetInstanceID(), out marks);
                    if (modeFState.CurrentPhase == ModeFPhase.Extraction)
                        speedBonus += MODEF_EXTRACTION_ALL_SPEED_BONUS;
                    if (marks <= 0)
                        speedBonus += MODEF_HUNTSTORM_UNMARKED_SPEED_BONUS;
                }

                ApplyModeFBossMoveSpeedModifier(boss, speedBonus);

                CharacterMainControl preferredTarget = GetModeFPreferredTargetForBoss(boss, targets, player, bloodhound);
                if (preferredTarget != null && preferredTarget.mainDamageReceiver != null)
                {
                    AICharacterController preferredAi = GetModeFBossAIController(boss);
                    if (preferredAi != null && TryApplyModeFBossTarget(boss, preferredAi, preferredTarget, preferredTarget == player))
                    {
                        return;
                    }
                }

                if (!forcePlayerTarget)
                {
                    modeFBossForcedTargets.Remove(boss);
                    return;
                }

                if (player == null || player.mainDamageReceiver == null)
                {
                    return;
                }

                AICharacterController ai = GetModeFBossAIController(boss);
                if (ai == null)
                {
                    return;
                }

                TryApplyModeFBossTarget(boss, ai, player, targetIsPlayer: true);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] ApplyModeFPressureToBoss 失败: " + e.Message);
            }
        }

        private CharacterMainControl GetModeFPreferredTargetForBoss(
            CharacterMainControl boss, Dictionary<Teams, CharacterMainControl> targets,
            CharacterMainControl player, bool bloodhound)
        {
            if (boss == null)
            {
                return null;
            }

            switch (modeFState.CurrentPhase)
            {
                case ModeFPhase.Bounty:
                    // 嗜血猎犬自出生起就强追玩家，不能在每轮悬赏时改派它追另一名 Boss。
                    if (bloodhound) return player;
                    Teams faction = boss.Team;
                    if (targets == null || !IsValidModeFCombatFaction(faction))
                    {
                        return FindModeFBountyPriorityTarget(boss, player);
                    }
                    CharacterMainControl target;
                    if (!targets.TryGetValue(faction, out target))
                    {
                        target = FindModeFBountyPriorityTarget(boss, player);
                        targets[faction] = target;
                    }
                    return target;
                case ModeFPhase.HuntStorm:
                case ModeFPhase.Extraction:
                    if (IsModeFValidCombatTarget(boss, player, isPlayer: true))
                    {
                        return player;
                    }
                    return FindModeFBountyPriorityTarget(boss, player);
                default:
                    return null;
            }
        }

        private CharacterMainControl FindModeFBountyPriorityTarget(CharacterMainControl boss, CharacterMainControl player)
        {
            int playerMarks = modeFState.PlayerBountyMarks;

            if (!modeFBountyLeaderDirty)
            {
                CharacterMainControl currentLeader = modeFState.CurrentBountyLeader;
                int currentLeaderMarks = modeFState.CurrentBountyLeaderMarks;

                if (currentLeader != null &&
                    currentLeaderMarks > 0 &&
                    currentLeaderMarks >= playerMarks &&
                    IsModeFValidCombatTarget(boss, currentLeader, currentLeader == player))
                {
                    return currentLeader;
                }

                // 玩家登顶时榜首引用为空，榜首印记数仍是玩家的印记数（包括同分保榜）。
                if (playerMarks > 0 && (playerMarks > currentLeaderMarks ||
                    (currentLeader == null && playerMarks == currentLeaderMarks)) &&
                    IsModeFValidCombatTarget(boss, player, isPlayer: true))
                {
                    return player;
                }
            }

            CharacterMainControl bestTarget = null;
            int bestMarks = 0;

            if (playerMarks > 0 && IsModeFValidCombatTarget(boss, player, isPlayer: true))
            {
                bestTarget = player;
                bestMarks = playerMarks;
            }

            for (int i = 0; i < modeFState.ActiveBosses.Count; i++)
            {
                CharacterMainControl candidate = modeFState.ActiveBosses[i];
                // 低于当前最高分的候选不可能入选。同分时只有现任榜首可以取代已选目标。
                int candidateMarks;
                if (candidate == null ||
                    !modeFState.BountyMarksByCharacterId.TryGetValue(candidate.GetInstanceID(), out candidateMarks) ||
                    candidateMarks <= 0 || candidateMarks < bestMarks ||
                    (candidateMarks == bestMarks && candidate != modeFState.CurrentBountyLeader))
                    continue;

                if (!IsModeFValidCombatTarget(boss, candidate, candidate == player)) continue;
                bestTarget = candidate;
                bestMarks = candidateMarks;
            }

            return bestTarget;
        }

        private bool IsModeFValidCombatTarget(CharacterMainControl boss, CharacterMainControl candidate, bool isPlayer)
        {
            if (boss == null || candidate == null || candidate == boss)
            {
                return false;
            }

            // 阵营是普通字段。同阵营的非主角可以先排除，避免读取整队的 Unity 对象。
            if (!isPlayer && candidate.Team == boss.Team && candidate.Team != Teams.all)
                return false;

            Health health = candidate.Health;
            return candidate.gameObject != null && health != null && !health.IsDead && candidate.mainDamageReceiver != null;
        }

        private void ApplyModeFBossMoveSpeedModifier(CharacterMainControl boss, float speedBonus)
        {
            // 悬赏期间每次击杀都会重新派发。没有加速、也没有待撤销的记录时，略过整次修饰符检查。
            if (speedBonus == 0f && modeFBossMoveSpeedModifiers.Count == 0 && modeFBossAppliedSpeedBonuses.Count == 0)
                return;

            try
            {
                if (object.ReferenceEquals(boss, null))
                {
                    return;
                }

                if (boss == null || boss.CharacterItem == null)
                {
                    if (speedBonus <= 0f)
                    {
                        modeFBossMoveSpeedModifiers.Remove(boss);
                        modeFBossAppliedSpeedBonuses.Remove(boss);
                    }
                    return;
                }

                float appliedBonus = 0f;
                if (modeFBossAppliedSpeedBonuses.TryGetValue(boss, out appliedBonus) &&
                    Mathf.Abs(appliedBonus - speedBonus) < 0.001f)
                {
                    return;
                }

                // 先摘旧的，再按新数值挂。RemoveAll 会顺带清空列表，可直接复用。
                List<BossRushStatModifierRecord> records;
                if (!modeFBossMoveSpeedModifiers.TryGetValue(boss, out records) || records == null)
                {
                    if (speedBonus <= 0f) return;
                    records = new List<BossRushStatModifierRecord>();
                    modeFBossMoveSpeedModifiers[boss] = records;
                }
                RuntimeStatModifierTracker.RemoveAll(records, "ModeF BossMoveSpeed");

                if (speedBonus <= 0f)
                {
                    modeFBossMoveSpeedModifiers.Remove(boss);
                    modeFBossAppliedSpeedBonuses.Remove(boss);
                    return;
                }

                // 官方移动只读 WalkSpeed / RunSpeed / Moveability 三个 stat。
                // 这里两条都挂：Boss 追击时走 RunSpeed，巡逻时走 WalkSpeed，
                // 只挂一条会让加速在另一半时间里看不出来。
                bool walkAdded = RuntimeStatModifierTracker.TryAdd(
                    boss, ZombieModeStatNames.WalkSpeed, speedBonus, owner, records,
                    "ModeF BossMoveSpeed");
                bool runAdded = RuntimeStatModifierTracker.TryAdd(
                    boss, ZombieModeStatNames.RunSpeed, speedBonus, owner, records,
                    "ModeF BossMoveSpeed");

                if (!walkAdded && !runAdded)
                {
                    // 两个 stat 都取不到就别登记，免得 AppliedSpeedBonuses 谎报已生效
                    modeFBossMoveSpeedModifiers.Remove(boss);
                    modeFBossAppliedSpeedBonuses.Remove(boss);
                    return;
                }

                modeFBossAppliedSpeedBonuses[boss] = speedBonus;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] ApplyModeFBossMoveSpeedModifier 失败: " + e.Message);
            }
        }

        private void ClearModeFBossMoveSpeedModifiers()
        {
            foreach (var kvp in modeFBossMoveSpeedModifiers)
            {
                // RemoveAll 内部逐条 try/catch 并容忍已销毁的 Stat，
                // 且记录的是 Stat 引用而不是 stat 名，Boss 已销毁时也不会误摘别人的。
                RuntimeStatModifierTracker.RemoveAll(kvp.Value, "ModeF BossMoveSpeed");
            }

            modeFBossMoveSpeedModifiers.Clear();
            modeFBossAppliedSpeedBonuses.Clear();
            modeFBossForcedTargets.Clear();
            modeFBossAiControllers.Clear();
        }

        #endregion
    }
}
