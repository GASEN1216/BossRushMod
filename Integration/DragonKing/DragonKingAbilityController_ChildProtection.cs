using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using Duckov.Utilities;
using Duckov.UI.DialogueBubbles;
using BossRush.Common.Effects;

namespace BossRush
{
    public partial class DragonKingAbilityController
    {
        /// <summary>
        /// 切换悬浮方向（在某些攻击后随机切换）
        /// </summary>
        public void RandomizeHoverSide()
        {
            hoverSide = UnityEngine.Random.value > 0.5f ? 1 : -1;
        }

        // ========== 孩儿护我系统方法 ==========
        private int childSpawnGeneration;
        private bool linkedDeathPending;
        // 普通联动死亡的官方来源为空。仅委托按本次护卫的最后一击认领，跨加载重试时仍保留。
        internal DamageInfo? DescendantKillingBlow { get; private set; }
        private float nextLinkedDeathAttempt;
        // 护子兜底（TickChildProtectionWatchdog）：阶段开始时刻、发弹循环最近一拍、下次检查时刻。
        private float childProtectionStartedAt;
        private float childProtectionBoltBeat;
        private float nextChildProtectionWatch;
        /// <summary>开始护子后这么久还没有活着的龙裔，就按召唤失败收尾（等 1 秒 + 飞升最多 3 秒 + 0.5 秒 + 召唤最多等 10 秒，再留余量）。</summary>
        private const float ChildProtectionNoChildSeconds = 20f;
        /// <summary>飞升最长秒数：被外力压着升不到目标高度时到点就停，不让护子序列卡在半空。</summary>
        private const float ChildProtectionFlyMaxSeconds = 3f;
        internal ManagedBossSpawnContext ModeGChildSpawnContext;
        private ManagedBossRuntimeHandle managedChildHandle;
        private bool managedChildCommitted;

        private void ReleaseChild(CharacterMainControl child)
        {
            if (child == null) return;
            if (managedChildHandle != null && managedChildHandle.Character == child)
            {
                ManagedBossRuntimeHandle handle = managedChildHandle;
                managedChildHandle = null;
                if (managedChildCommitted)
                {
                    managedChildCommitted = false;
                    ModeGChildSpawnContext?.OnAuxiliaryReleased?.Invoke(handle.Character, ManagedBossRole.PhaseProxy);
                }
                handle.CleanupOnce(ManagedBossCleanupReason.OwnerInvalid);
            }
            else if (ModBehaviour.Instance != null)
            {
                ModBehaviour.Instance.CleanupCancelledDragonDescendant(child);
            }
        }

        /// <summary>
        /// 孩儿护我序列协程
        /// </summary>
        private IEnumerator ChildProtectionSequence()
        {
            ModBehaviour.DevLog("[DragonKing] 触发孩儿护我机制");

            isInChildProtection = true;
            childProtectionStartedAt = Time.time;
            childProtectionBoltBeat = Time.time;
            nextChildProtectionWatch = Time.time + 1f;

            // 1. 锁血并设置无敌
            if (bossHealth != null)
            {
                bossHealth.SetHealth(DragonKingConfig.ChildProtectionHealthThreshold);
                bossHealth.SetInvincible(true);
            }

            // 2. 【关键】立即禁用角色组件，彻底阻止所有行为（参考二阶段转换）
            if (bossCharacter != null)
            {
                bossCharacter.enabled = false;

                // 清除手持物品
                if (bossCharacter.CurrentHoldItemAgent != null)
                {
                    bossCharacter.ChangeHoldItem(null);
                }
            }

            // 3. 停止所有攻击和射击
            // 停止自定义射击循环
            StopCustomShooting();

            // 停止当前攻击协程
            if (currentAttackCoroutine != null)
            {
                StopCoroutine(currentAttackCoroutine);
                currentAttackCoroutine = null;
            }

            // 停止攻击循环
            if (attackLoopCoroutine != null)
            {
                StopCoroutine(attackLoopCoroutine);
                attackLoopCoroutine = null;
            }

            // 停止太阳舞弹幕（如果正在进行）
            isSunDanceActive = false;
            if (sunDanceBarrageCoroutine != null)
            {
                StopCoroutine(sunDanceBarrageCoroutine);
                sunDanceBarrageCoroutine = null;
            }

            // 清理当前攻击的特效
            CleanupAllEffects();
            if (BossRushCoop.IsHost) CoopShowClear(bossCharacter);

            // 4. 暂停AI（禁用AI控制器、路径控制、行为树）
            StopBossMovementAndShooting();

            // 5. 禁用碰撞检测器
            if (collisionDetector != null)
            {
                collisionDetector.enabled = false;
            }

            // 6. 停止角色移动输入（双重保险）
            if (bossCharacter != null)
            {
                bossCharacter.SetMoveInput(Vector2.zero);
                bossCharacter.SetRunInput(false);
                bossCharacter.Trigger(false, false, false);
            }

            // 7. 显示龙王对话气泡
            ShowDragonKingDialogue();

            yield return wait1s;

            // 8. 飞升到指定高度
            yield return StartCoroutine(FlyToHeight(DragonKingConfig.ChildProtectionFlyHeight));

            // 8.5 【关键】飞升完成后，从底层禁用移动系统
            // 使用原版Movement.MovementEnabled属性，从根源阻断所有移动
            if (bossCharacter != null)
            {
                // 禁用Movement组件（阻断UpdateMovement中的所有移动逻辑）
                if (bossCharacter.movementControl != null)
                {
                    bossCharacter.movementControl.MovementEnabled = false;
                }

                // 禁用Seeker组件（阻止A*寻路异步回调设置新路径）
                var seeker = bossCharacter.GetComponentInChildren<Pathfinding.Seeker>();
                if (seeker != null)
                {
                    seeker.CancelCurrentPathRequest();
                    seeker.enabled = false;
                }
            }

            yield return wait05s;

            // 9. 召唤龙裔遗族
            yield return StartCoroutine(SpawnDescendantForProtection());

            // 10. 等待龙裔遗族死亡（由OnDescendantDeath回调处理）
            // 协程在此结束，后续由回调处理
            ModBehaviour.DevLog("[DragonKing] 孩儿护我序列完成，等待龙裔遗族死亡");
        }

        /// <summary>
        /// 显示龙王对话气泡
        /// </summary>
        private void ShowDragonKingDialogue()
        {
            try
            {
                Transform bossRoot = BossTransform;
                if (bossRoot == null) return;

                string dialogue = L10n.T(
                    DragonKingConfig.ChildProtectionDialogueCN,
                    DragonKingConfig.ChildProtectionDialogueEN
                );

                // 使用DialogueBubblesManager显示气泡
                Duckov.UI.DialogueBubbles.DialogueBubblesManager.Show(
                    dialogue,
                    bossRoot,
                    DragonKingConfig.DialogueBubbleYOffset,
                    false,
                    false,
                    -1f,
                    DragonKingConfig.DialogueDuration
                );

                ModBehaviour.DevLog("[DragonKing] 显示对话气泡: " + dialogue);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] [WARNING] 显示对话气泡失败: {e.Message}");
            }
        }

        /// <summary>
        /// 飞升到指定高度（复用腾云驾雾机制）
        /// </summary>
        private IEnumerator FlyToHeight(float targetHeight)
        {
            Transform bossRoot = BossTransform;
            if (bossRoot == null) yield break;

            // 记录起飞前的位置（用于死亡时掉落物生成）
            preFlyPosition = bossRoot.position;
            ModBehaviour.DevLog($"[DragonKing] 记录起飞前位置: {preFlyPosition}");

            ModBehaviour.DevLog($"[DragonKing] 开始飞升到 {targetHeight} 米高度");

            // 创建飞行平台（防止下落）
            CreateFlightPlatform();

            // 创建云雾特效
            CreateFlightCloudEffect();

            float startY = bossRoot.position.y;
            float targetY = startY + targetHeight;
            lockedMinY = startY;

            // 使用加速度机制上升
            float currentUpwardSpeed = 0f;
            float maxUpwardSpeed = DragonKingConfig.ChildProtectionFlySpeed;
            float accelerationTime = 0.3f;
            float upwardAcceleration = maxUpwardSpeed / accelerationTime;
            float flyDeadline = Time.time + ChildProtectionFlyMaxSeconds;

            while (bossCharacter != null && bossRoot != null)
            {
                float currentY = bossRoot.position.y;

                // 到达目标高度；或升了 3 秒还没到（被外力往下压），就停在当前高度，接着召唤
                if (currentY >= targetY || Time.time >= flyDeadline)
                {
                    lockedMinY = Mathf.Min(targetY, Mathf.Max(lockedMinY, currentY));
                    break;
                }

                // 加速度机制
                currentUpwardSpeed = Mathf.Min(
                    currentUpwardSpeed + upwardAcceleration * Time.deltaTime,
                    maxUpwardSpeed
                );

                // 直接修改位置实现上升（简化实现）
                Vector3 pos = bossRoot.position;
                pos.y += currentUpwardSpeed * Time.deltaTime;
                bossRoot.position = pos;

                // 更新锁定高度
                if (pos.y > lockedMinY)
                {
                    lockedMinY = pos.y;
                }

                // 更新飞行平台位置
                UpdateFlightPlatformPosition();

                yield return null;
            }

            float? currentHeight = bossCharacter != null && bossRoot != null ? bossRoot.position.y : (float?)null;
            ModBehaviour.DevLog($"[DragonKing] 飞升完成，当前高度: {currentHeight}");
        }

        /// <summary>
        /// 创建飞行平台（防止下落）
        /// [修复] 改为Trigger模式，不产生物理碰撞，避免其他Boss被抬升
        /// 龙皇的悬浮由LateUpdate中的Y坐标锁定逻辑保证
        /// </summary>
        private void CreateFlightPlatform()
        {
            if (flightPlatform != null) return;

            flightPlatform = new GameObject("DragonKing_FlightPlatform");
            flightPlatform.hideFlags = HideFlags.HideInHierarchy;

            // [修复] 不再添加碰撞器，改用代码直接锁定Y坐标
            // 这样其他Boss不会被飞行平台抬升

            UpdateFlightPlatformPosition();

            ModBehaviour.DevLog("[DragonKing] 创建飞行平台（无物理碰撞模式）");
        }

        /// <summary>
        /// 更新飞行平台位置
        /// </summary>
        private void UpdateFlightPlatformPosition()
        {
            Transform bossRoot = BossTransform;
            if (flightPlatform == null || bossRoot == null) return;

            Vector3 bossPos = bossRoot.position;
            flightPlatform.transform.position = new Vector3(bossPos.x, bossPos.y - 0.06f, bossPos.z);
        }

        /// <summary>
        /// 销毁飞行平台
        /// </summary>
        private void DestroyFlightPlatform()
        {
            if (flightPlatform != null)
            {
                Destroy(flightPlatform);
                flightPlatform = null;
                ModBehaviour.DevLog("[DragonKing] 销毁飞行平台");
            }
        }

        /// <summary>
        /// LateUpdate - 在孩儿护我阶段持续锁定龙皇Y坐标
        /// [修复] 替代物理飞行平台，确保只有龙皇被锁定在高空，其他Boss不受影响
        /// </summary>
        private void LateUpdate()
        {
            if (linkedDeathPending)
            {
                if (ModeGChildSpawnContext != null && !ModBehaviour.IsManagedOwnerValid(ModeGChildSpawnContext))
                {
                    linkedDeathPending = false;
                    return;
                }
                if (Time.time >= nextLinkedDeathAttempt) CompletePendingLinkedDeath();
                return;
            }
            if (isInChildProtection && Time.time >= nextChildProtectionWatch)
            {
                nextChildProtectionWatch = Time.time + 1f;
                TickChildProtectionWatchdog();
                if (!isInChildProtection) return;
            }
            // 只在孩儿护我阶段且有有效锁定高度时执行
            if (!isInChildProtection || lockedMinY <= float.MinValue + 1f) return;
            Transform bossRoot = BossTransform;
            if (bossRoot == null) return;

            // 锁定龙皇Y坐标，防止下落
            Vector3 pos = bossRoot.position;
            if (pos.y < lockedMinY - 0.01f)
            {
                pos.y = lockedMinY;
                bossRoot.position = pos;
            }
        }

        /// <summary>
        /// 护子阶段兜底（每秒一次）：护子序列或发弹循环被别的路径截断（StopAllCoroutines、召唤回调丢失、龙裔被别的系统回收）时，
        /// 龙皇会一直悬着无敌、身边没有儿子，玩家只能退出（2026-12-11 玩家反馈「不叫儿子出来、自己还无敌」）。
        /// 龙裔活着但发弹循环停了就重启循环（循环里自带「龙裔没了就联动死亡」）；龙裔没了或一直没叫出来，就按召唤失败联动死亡。
        /// </summary>
        private void TickChildProtectionWatchdog()
        {
            if (bossHealth == null || bossHealth.IsDead || linkedDeathPending) return;
            bool childAlive = spawnedDescendant != null && spawnedDescendant.Health != null && !spawnedDescendant.Health.IsDead;
            if (childAlive)
            {
                float stale = DragonKingConfig.ChildProtectionBoltInterval + 2f;
                if (Time.time - childProtectionBoltBeat <= stale) return;
                if (childProtectionBoltCoroutine != null) StopCoroutine(childProtectionBoltCoroutine);
                childProtectionBoltBeat = Time.time;
                childProtectionBoltCoroutine = StartCoroutine(ChildProtectionBoltLoop());
                Debug.LogWarning("[DragonKing] 护子发弹循环已中断，重新接上");
                return;
            }
            if (spawnedDescendant == null && Time.time - childProtectionStartedAt < ChildProtectionNoChildSeconds) return;
            Debug.LogWarning("[DragonKing] 护子阶段没有活着的龙裔，按召唤失败收尾");
            childSpawnGeneration++;
            TriggerLinkedDeath();
        }

        /// <summary>
        /// 创建飞升云雾特效
        /// </summary>
        private void CreateFlightCloudEffect()
        {
            Transform bossRoot = BossTransform;
            if (flightCloudEffect != null || bossRoot == null) return;

            try
            {
                flightCloudEffect = RingParticleEffect.Create<FlightCloudEffect>(
                    bossRoot,
                    bossRoot.position
                );
                ModBehaviour.DevLog("[DragonKing] 创建飞升云雾特效");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] [WARNING] 创建云雾特效失败: {e.Message}");
            }
        }

        /// <summary>
        /// 销毁飞升云雾特效
        /// </summary>
        private void DestroyFlightCloudEffect()
        {
            if (flightCloudEffect != null)
            {
                flightCloudEffect.StopEffect();
                flightCloudEffect = null;
                ModBehaviour.DevLog("[DragonKing] 销毁飞升云雾特效");
            }
        }

        /// <summary>
        /// 召唤龙裔遗族保护龙王
        /// </summary>
        private IEnumerator SpawnDescendantForProtection()
        {
            ModBehaviour.DevLog("[DragonKing] 开始召唤龙裔遗族");

            // 获取随机刷怪点
            Vector3 spawnPosition = GetRandomSpawnPoint();

            int generation = ++childSpawnGeneration;
            bool requestActive = true;
            bool spawnCompleted = false;
            CharacterMainControl spawnResult = null;
            Func<bool> isCurrent = () => requestActive && this != null && generation == childSpawnGeneration &&
                HasCombatAuthority && bossCharacter != null && bossHealth != null && !bossHealth.IsDead && isInChildProtection &&
                ModBehaviour.IsManagedOwnerValid(ModeGChildSpawnContext);
            try
            {
                SpawnDescendantAsync(spawnPosition, isCurrent, result =>
                {
                    if (!isCurrent())
                    {
                        ReleaseChild(result);
                        return;
                    }
                    spawnResult = result;
                    spawnCompleted = true;
                });
                float waitTime = 0f;
                while (!spawnCompleted && waitTime < 10f && isCurrent())
                {
                    waitTime += Time.deltaTime;
                    yield return null;
                }
                if (!isCurrent())
                {
                    // 召唤请求作废但龙皇还挂在半空、护盾还开着（例如宿命回响托管上下文失效）：
                    // 以前直接退出，龙皇就永远悬着无敌——玩家看到的「龙皇不见了 / 飞走了」。按召唤失败同样收尾。
                    requestActive = false;
                    if (this != null && generation == childSpawnGeneration && isInChildProtection
                        && bossHealth != null && !bossHealth.IsDead) TriggerLinkedDeath();
                    yield break;
                }
                spawnedDescendant = spawnResult;
            }
            finally
            {
                requestActive = false;
                if (spawnResult != null && spawnedDescendant != spawnResult) ReleaseChild(spawnResult);
            }

            if (spawnedDescendant == null)
            {
                ModBehaviour.DevLog("[DragonKing] [WARNING] 龙裔遗族生成失败，龙王直接死亡");
                TriggerLinkedDeath();
                yield break;
            }

            // 降低龙裔遗族属性（50%）
            ApplyDescendantStatReduction(spawnedDescendant);

            // 显示龙裔遗族对话气泡
            ShowDescendantDialogue();

            // 订阅龙裔遗族死亡事件
            if (spawnedDescendant.Health != null)
            {
                spawnedDescendant.Health.OnDeadEvent.AddListener(OnDescendantDeath);
                ModBehaviour.DevLog("[DragonKing] 已订阅龙裔遗族死亡事件");
            }

            // 启动孩儿护我阶段的棱彩弹发射协程
            childProtectionBoltCoroutine = StartCoroutine(ChildProtectionBoltLoop());
        }

        /// <summary>
        /// 降低召唤的龙裔遗族属性（第三阶段专用）
        /// </summary>
        private void ApplyDescendantStatReduction(CharacterMainControl descendant)
        {
            try
            {
                if (descendant == null || descendant.CharacterItem == null) return;

                float multiplier = DragonKingConfig.ChildProtectionDescendantStatMultiplier;
                var item = descendant.CharacterItem;

                // 降低血量
                var healthStat = item.GetStat("MaxHealth");
                if (healthStat != null)
                {
                    float newHealth = healthStat.BaseValue * multiplier;
                    healthStat.BaseValue = newHealth;

                    // 同步设置当前血量
                    if (descendant.Health != null)
                    {
                        descendant.Health.SetHealth(descendant.Health.MaxHealth);
                    }

                    ModBehaviour.DevLog($"[DragonKing] 龙裔遗族血量降低至: {newHealth}");
                }

                // 降低伤害倍率
                var gunDmgStat = item.GetStat("GunDamageMultiplier");
                if (gunDmgStat != null)
                {
                    gunDmgStat.BaseValue *= multiplier;
                    ModBehaviour.DevLog($"[DragonKing] 龙裔遗族枪械伤害倍率降低至: {gunDmgStat.BaseValue}");
                }

                var meleeDmgStat = item.GetStat("MeleeDamageMultiplier");
                if (meleeDmgStat != null)
                {
                    meleeDmgStat.BaseValue *= multiplier;
                    ModBehaviour.DevLog($"[DragonKing] 龙裔遗族近战伤害倍率降低至: {meleeDmgStat.BaseValue}");
                }

                ModBehaviour.DevLog($"[DragonKing] 龙裔遗族属性已降低 {(1 - multiplier) * 100}%");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] [WARNING] 降低龙裔遗族属性失败: {e.Message}");
            }
        }

        /// <summary>
        /// 孩儿护我阶段棱彩弹发射循环
        /// </summary>
        private IEnumerator ChildProtectionBoltLoop()
        {
            ModBehaviour.DevLog("[DragonKing] 开始孩儿护我阶段棱彩弹发射循环");

            WaitForSeconds waitInterval = Mathf.Approximately(DragonKingConfig.ChildProtectionBoltInterval, 3f)
                ? wait3s
                : new WaitForSeconds(DragonKingConfig.ChildProtectionBoltInterval);

            bool previouslyUnreachable = false;
            while (isInChildProtection && bossCharacter != null && bossHealth != null && !bossHealth.IsDead)
            {
                childProtectionBoltBeat = Time.time;
                yield return waitInterval;
                childProtectionBoltBeat = Time.time;

                // 再次检查状态（等待期间可能已结束）
                if (!isInChildProtection || bossCharacter == null || bossHealth == null || bossHealth.IsDead) break;

                // 龙裔被别的系统回收、或死亡事件没送到时，龙皇会一直悬空无敌；顺着发弹节拍补一次联动死亡。
                if (spawnedDescendant == null || spawnedDescendant.Health == null || spawnedDescendant.Health.IsDead)
                {
                    TriggerLinkedDeath();
                    break;
                }

                try { RecoverExpeditionDescendant(ref previouslyUnreachable); }
                catch (Exception e) { ModBehaviour.DevLog("[DragonKing] 护卫龙裔位置恢复失败: " + e.Message); }
                // 发射单个棱彩弹
                FireChildProtectionBolt();
            }

            ModBehaviour.DevLog("[DragonKing] 孩儿护我阶段棱彩弹发射循环结束");
        }

        /// <summary>
        /// 发射孩儿护我阶段的棱彩弹
        /// </summary>
        private void FireChildProtectionBolt()
        {
            try
            {
                Transform bossRoot = BossTransform;
                if (bossRoot == null) return;

                // 获取玩家位置
                Vector3 playerPos;
                if (!TryGetPlayerAimPosition(out playerPos, true)) return;

                Vector3 bossPos = bossRoot.position + Vector3.up * DragonKingConfig.BossChestHeightOffset;
                Vector3 direction = (playerPos - bossPos).normalized;

                // 创建棱彩弹
                GameObject bolt = DragonKingAssetManager.AcquireSharedEffect(
                    DragonKingConfig.PrismaticBoltPrefab,
                    bossPos,
                    Quaternion.LookRotation(direction)
                );

                if (bolt != null)
                {
                    // 设置缩放
                    bolt.transform.localScale = Vector3.one * DragonKingConfig.PrismaticBoltScale;

                    // 启动追踪协程（使用统一的追踪弹幕方法）
                    RegisterTrackingProjectile(bolt, DragonKingConfig.PrismaticBoltLifetime);
                    if (BossRushCoop.IsHost) CoopShowBolt(bossCharacter, playerCharacter, IsFactionTargetMode(), bossPos, direction);

                    // 播放音效
                    ModBehaviour.Instance?.PlaySoundEffect(DragonKingConfig.Sound_BoltSpawn);

                    ModBehaviour.DevLog("[DragonKing] 孩儿护我阶段发射棱彩弹");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] [WARNING] 孩儿护我阶段发射棱彩弹失败: {e.Message}");
            }
        }

        /// <summary>
        /// 获取随机刷怪点
        /// </summary>
        private Vector3 GetRandomSpawnPoint()
        {
            try
            {
                // 出征令与托管对决都在龙皇近处召唤。其它遭遇保留原有场景刷点策略。
                Vector3[] spawnPoints = ArenaExpeditionState.Current != null || IsFactionTargetMode() || ModeGChildSpawnContext != null
                    ? null : ModBehaviour.Instance?.GetCurrentSceneSpawnPoints();
                if (spawnPoints != null && spawnPoints.Length > 0)
                {
                    int index = UnityEngine.Random.Range(0, spawnPoints.Length);
                    return spawnPoints[index];
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] [WARNING] 获取刷怪点失败: {e.Message}");
            }

            // 后备方案：龙皇起飞点附近。以前固定取世界 +Z 5 米且不做任何落地校验，
            // 鸭王杯黑市这类窄场地里经常正好落进墙体（2026-11-24 玩家反馈「龙皇召唤儿子卡墙里」）。
            Transform bossRoot = BossTransform;
            if (bossRoot != null)
            {
                Vector3 ground = lockedMinY != float.MinValue
                    ? preFlyPosition
                    : bossRoot.position + Vector3.down * DragonKingConfig.ChildProtectionFlyHeight;
                // 龙皇可能在冲刺/位移过程中起飞。出征令玩家也在场内，可用其导航区校验起飞点。
                CharacterMainControl player = CharacterMainControl.Main;
                if (ModeGChildSpawnContext == null && ArenaExpeditionState.Current != null && player != null)
                {
                    Vector3 anchor = player.transform.position;
                    Vector3 reachable;
                    if (SpawnPositionHelper.IsReachableAnchor(anchor) &&
                        !SpawnPositionHelper.TryResolveReachableFrom(ground, anchor, DescendantSpawnSnapRadius,
                            DescendantSpawnLiftOffset, out reachable))
                        ground = anchor;
                }
                return ResolveDescendantSpawnNear(ground);
            }

            return Vector3.zero;
        }

        // 召唤物不占波次席位，标准波次的定时位置巡检不会扫到它。只在本龙皇的发弹节拍检查。
        private void RecoverExpeditionDescendant(ref bool previouslyUnreachable)
        {
            if (ModeGChildSpawnContext != null || ArenaExpeditionState.Current == null) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                previouslyUnreachable = false;
                return;
            }

            if (!spawnedDescendant.gameObject.activeInHierarchy &&
                !SpawnedEnemyActivationHelper.TryRestoreInactiveEnemy(spawnedDescendant)) return;

            Vector3 reachable;
            Vector3 anchor = player.transform.position;
            if (!SpawnPositionHelper.IsReachableAnchor(anchor) ||
                SpawnPositionHelper.TryResolveReachableFrom(spawnedDescendant.transform.position, anchor,
                    DescendantSpawnSnapRadius, DescendantSpawnLiftOffset, out reachable))
            {
                previouslyUnreachable = false;
                return;
            }

            // 连续两次不可达才纠位，给正常位移、击退和导航更新留一个节拍。
            if (!previouslyUnreachable)
            {
                previouslyUnreachable = true;
                return;
            }
            Vector3 destination = GetRandomSpawnPoint();
            if (SpawnPositionHelper.TryResolveReachableFrom(destination, anchor,
                    DescendantSpawnSnapRadius, DescendantSpawnLiftOffset, out reachable))
            {
                spawnedDescendant.SetPosition(reachable);
                previouslyUnreachable = false;
                ModBehaviour.DevLog("[DragonKing] 已将失去可达路径的护卫龙裔移回战场");
            }
        }

        private static readonly float[] DescendantSpawnRadii = { 5f, 3.5f, 2.2f };
        private const float DescendantSpawnSnapRadius = 1.5f;
        private const float DescendantSpawnMaxHeightDelta = 1.5f;
        private const float DescendantSpawnLiftOffset = 0.05f;

        /// <summary>
        /// 龙裔落点：以龙皇起飞点为圆心，8 个方向由远到近找一个导航面上、与起飞点连通、同一层、
        /// 中间没有墙的位置；都找不到就落在起飞点本身（龙皇刚站在那里，必然在场内）。
        /// 连通性以起飞点为锚而不是玩家：鸭王杯里玩家可能在看台，和擂台不在一块导航区。
        /// 不读实例状态，所以是静态的，F3 验收（DRAGON_DESCENDANT_SPAWN_PLACEMENT）在竞技场里直接调它。
        /// </summary>
        internal static Vector3 ResolveDescendantSpawnNear(Vector3 ground)
        {
            int wallMask = 0;
            try
            {
                wallMask = GameplayDataSettings.Layers.wallLayerMask.value;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] [WARNING] 读取墙体层失败，龙裔落点只做可达性检查: {e.Message}");
            }

            Vector3 lift = Vector3.up * 0.8f;
            int startDirection = UnityEngine.Random.Range(0, 8);
            for (int r = 0; r < DescendantSpawnRadii.Length; r++)
            {
                for (int i = 0; i < 8; i++)
                {
                    float angle = (startDirection + i) * 45f * Mathf.Deg2Rad;
                    Vector3 candidate = ground + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * DescendantSpawnRadii[r];
                    if (wallMask != 0 && Physics.Linecast(ground + lift, candidate + lift, wallMask, QueryTriggerInteraction.Ignore))
                    {
                        continue;
                    }

                    Vector3 resolved;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(candidate, ground, DescendantSpawnSnapRadius,
                            DescendantSpawnLiftOffset, out resolved))
                    {
                        continue;
                    }

                    // 吸附可能把点挪到墙另一侧或别的楼层，落定后再查一次。
                    if (Mathf.Abs(resolved.y - ground.y) > DescendantSpawnMaxHeightDelta ||
                        (wallMask != 0 && Physics.Linecast(ground + lift, resolved + lift, wallMask, QueryTriggerInteraction.Ignore)))
                    {
                        continue;
                    }

                    return resolved;
                }
            }

            Vector3 snapped;
            if (SpawnPositionHelper.TryResolveReachableFrom(ground, ground, DescendantSpawnSnapRadius, DescendantSpawnLiftOffset, out snapped))
            {
                return snapped;
            }

            ModBehaviour.DevLog("[DragonKing] [WARNING] 龙裔附近找不到可用落点，落在龙皇起飞点");
            return ground;
        }

        /// <summary>
        /// 异步生成龙裔遗族（辅助方法，用于协程中调用异步方法）
        /// 孩儿护我阶段召唤的龙裔不加入波次追踪系统
        /// </summary>
        private async void SpawnDescendantAsync(Vector3 position, Func<bool> isCurrent, System.Action<CharacterMainControl> callback)
        {
            ManagedBossPrepareResult prepared = null;
            bool transferred = false;
            ModBehaviour host = ModBehaviour.Instance;
            try
            {
                CharacterMainControl result = null;
                if (host != null && isCurrent())
                {
                    if (ModeGChildSpawnContext != null)
                    {
                        ManagedBossSpawnContext ctx = ManagedBossSpawnContext.CreateModeGPrimary(
                            DragonDescendantConfig.BOSS_NAME_KEY, isCurrent);
                        ctx.Role = ManagedBossRole.PhaseProxy;
                        // 子代跟父 owner 走：鸭王杯的龙王召唤龙裔也走 Mode H 托管口径（没有 Mode G run 状态）
                        ctx.Owner = ModeGChildSpawnContext.Owner;
                        ctx.PreserveLinkedKillAttribution = ModeGChildSpawnContext.PreserveLinkedKillAttribution;
                        prepared = await host.PrepareManagedDragonDescendantAsync(position, ctx);
                        if (!isCurrent() || prepared == null || prepared.Handle == null) return;
                        var commit = ModeGChildSpawnContext.TryCommitAuxiliaryBeforeActivation;
                        if (commit == null || !commit(prepared.Character, ManagedBossRole.PhaseProxy)) return;
                        managedChildHandle = prepared.Handle;
                        managedChildCommitted = true;
                        if (!prepared.Handle.ActivateOnce())
                        {
                            ReleaseChild(prepared.Character);
                            return;
                        }
                        result = prepared.Character;
                        transferred = true;
                    }
                    else
                    {
                        result = await host.SpawnDragonDescendant(position, isChildProtectionSummon: true,
                            notifyBossRushOnFailure: false, isActiveCheck: isCurrent);
                    }
                }
                callback?.Invoke(result);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] [WARNING] 异步生成龙裔遗族失败: {e.Message}");
                callback?.Invoke(null);
            }
            finally
            {
                if (!transferred && prepared != null && prepared.Handle != null)
                    prepared.Handle.CleanupOnce(ManagedBossCleanupReason.SpawnRejected);
            }
        }

        /// <summary>
        /// 显示龙裔遗族对话气泡
        /// </summary>
        private void ShowDescendantDialogue()
        {
            try
            {
                if (spawnedDescendant == null) return;

                string dialogue = L10n.T(
                    DragonKingConfig.DescendantDialogueCN,
                    DragonKingConfig.DescendantDialogueEN
                );

                // 使用DialogueBubblesManager显示气泡
                Duckov.UI.DialogueBubbles.DialogueBubblesManager.Show(
                    dialogue,
                    spawnedDescendant.transform,
                    DragonDescendantConfig.DialogueBubbleYOffset,
                    false,
                    false,
                    -1f,
                    DragonKingConfig.DialogueDuration
                );

                ModBehaviour.DevLog("[DragonKing] 龙裔遗族显示对话气泡: " + dialogue);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog($"[DragonKing] [WARNING] 龙裔遗族显示对话气泡失败: {e.Message}");
            }
        }

        /// <summary>
        /// 龙裔遗族死亡回调
        /// </summary>
        private void OnDescendantDeath(DamageInfo damageInfo)
        {
            if (!isInChildProtection) return;
            DescendantKillingBlow = damageInfo;
            ModBehaviour.DevLog("[DragonKing] 龙裔遗族死亡，触发龙王联动死亡");
            TriggerLinkedDeath();
        }

        /// <summary>
        /// 触发联动死亡
        /// </summary>
        private void TriggerLinkedDeath()
        {
            Transform bossRoot = BossTransform;
            if (!isInChildProtection || bossRoot == null || bossHealth == null || bossHealth.IsDead) return;

            ModBehaviour.DevLog("[DragonKing] 执行联动死亡");

            // 先认领本次结算。官方 Health.Hurt 在加载中直接返回，留下的请求由 LateUpdate 重试。
            isInChildProtection = false;
            linkedDeathPending = true;

            // 清理飞行平台
            DestroyFlightPlatform();

            // 将龙王传送回起飞前的位置（确保掉落物生成在地面）
            if (lockedMinY != float.MinValue)
            {
                bossRoot.position = preFlyPosition;
                ModBehaviour.DevLog($"[DragonKing] 已将龙王传送回起飞前位置: {preFlyPosition}");
            }

            CompletePendingLinkedDeath();
        }

        private void CompletePendingLinkedDeath()
        {
            if (bossHealth == null || bossHealth.IsDead)
            {
                linkedDeathPending = false;
                return;
            }
            nextLinkedDeathAttempt = Time.time + 0.5f;
            var core = Duckov.Scenes.MultiSceneCore.Instance;
            if (core != null && core.IsLoading) return;

            bossHealth.SetInvincible(false);
            bossHealth.SetHealth(0f);

            // 创建伤害信息触发死亡事件
            // Mode G 下孩儿护我联动死亡的击杀来源归因给玩家（规格 §20 第 18 条）；
            // Legacy 路径 ModeGPreserveLinkedKillAttribution 默认 false，来源为 null 保持原行为。
            CharacterMainControl attributionSource =
                ModeGPreserveLinkedKillAttribution ? playerCharacter : null;
            DamageInfo deathDamage = new DamageInfo(attributionSource);
            deathDamage.damageValue = 1f;
            bossHealth.Hurt(deathDamage);
            // 托管对决有独立的淘汰/冻结结算，交给它一次即可。
            if (ModeGChildSpawnContext != null || bossHealth == null || bossHealth.IsDead) linkedDeathPending = false;
        }

        /// <summary>
        /// 清理孩儿护我状态
        /// </summary>
        private void CleanupChildProtection()
        {
            linkedDeathPending = false;
            DescendantKillingBlow = null;
            childSpawnGeneration++;
            // 取消龙裔遗族死亡事件订阅
            if (spawnedDescendant != null && spawnedDescendant.Health != null)
            {
                spawnedDescendant.Health.OnDeadEvent.RemoveListener(OnDescendantDeath);
            }
            ReleaseChild(spawnedDescendant);
            spawnedDescendant = null;

            // 停止孩儿护我协程
            if (childProtectionCoroutine != null)
            {
                StopCoroutine(childProtectionCoroutine);
                childProtectionCoroutine = null;
            }

            // 停止孩儿护我阶段棱彩弹发射协程
            if (childProtectionBoltCoroutine != null)
            {
                StopCoroutine(childProtectionBoltCoroutine);
                childProtectionBoltCoroutine = null;
            }

            // 销毁飞行平台
            DestroyFlightPlatform();

            // 销毁云雾特效
            DestroyFlightCloudEffect();

            // 恢复移动系统（清理时恢复，确保不影响其他逻辑）
            if (bossCharacter != null)
            {
                if (bossCharacter.movementControl != null)
                {
                    bossCharacter.movementControl.MovementEnabled = true;
                }

                var seeker = bossCharacter.GetComponentInChildren<Pathfinding.Seeker>();
                if (seeker != null)
                {
                    seeker.enabled = true;
                }
            }

            // 重置状态
            childProtectionTriggered = false;
            isInChildProtection = false;
            lockedMinY = float.MinValue;
            preFlyPosition = Vector3.zero;

            ModBehaviour.DevLog("[DragonKing] 孩儿护我状态已清理");
        }
    }
}
