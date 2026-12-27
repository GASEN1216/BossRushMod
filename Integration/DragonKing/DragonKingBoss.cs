// ============================================================================
// DragonKingBoss.cs - 龙王Boss主控制器
// ============================================================================
// 模块说明：
//   管理龙王Boss的生成、属性设置和生命周期
//   作为ModBehaviour的partial class实现
//   基于泰拉瑞亚光之女皇的AI框架设计
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using Pathfinding;

namespace BossRush
{
    /// <summary>
    /// 龙王Boss运行时模块。
    /// </summary>
    [BossRushAlwaysOn("原创 Boss 也在挑战模式、征程与遗种巢里出场，装备与武器行为跟着物品走")]
    internal sealed partial class DragonKingRuntimeModule : BossRushRuntimeModuleBase
    {
        // ========== 龙王Boss实例引用（多实例支持） ==========
        
        /// <summary>
        /// 所有活跃的龙王Boss实例及其能力控制器（支持多Boss模式）
        /// </summary>
        private Dictionary<CharacterMainControl, DragonKingAbilityController> dragonKingInstances 
            = new Dictionary<CharacterMainControl, DragonKingAbilityController>();
        
        /// <summary>
        /// 龙王掉落事件委托映射（每个实例独立的委托，用于正确取消订阅）
        /// </summary>
        private Dictionary<CharacterMainControl, Action<DamageInfo>> dragonKingLootEventHandlers
            = new Dictionary<CharacterMainControl, Action<DamageInfo>>();

        /// <summary>
        /// 龙王死亡事件委托映射（每个实例独立的委托，用于正确 RemoveListener）
        /// </summary>
        private Dictionary<CharacterMainControl, UnityEngine.Events.UnityAction<DamageInfo>> dragonKingDeathEventHandlers
            = new Dictionary<CharacterMainControl, UnityEngine.Events.UnityAction<DamageInfo>>();

        /// <summary>联机房主：死在竞技场场次里的龙王，击杀成就由竞技场的个人回执记给每个人（含房主自己），死亡回调不再另记一次。</summary>
        private readonly HashSet<CharacterMainControl> receiptCountedKings = new HashSet<CharacterMainControl>();

        /// <summary>
        /// 龙王是否已注册到预设列表 - 用于防止重复注册
        /// </summary>
        #pragma warning disable CS0414
        private static bool dragonKingRegistered = false;
        #pragma warning restore CS0414
        
        // ========== 龙王套装效果状态（多实例支持） ==========
        
        /// <summary>
        /// 龙王Boss套装效果是否已注册（全局静态事件只需注册一次）
        /// </summary>
        private bool dragonKingSetBonusRegistered = false;
        
        /// <summary>
        /// 所有活跃龙王的Health引用集合（用于OnHurt回调中快速判断是否为龙王）
        /// </summary>
        private HashSet<Health> activeDragonKingHealths = new HashSet<Health>();
        
        // ========== 性能优化：预设缓存 ==========
        
        /// <summary>
        /// 缓存的龙王基础预设（复用???预设）
        /// </summary>
        private static CharacterRandomPreset cachedDragonKingBasePreset = null;
        
        /// <summary>
        /// 是否已搜索过龙王基础预设
        /// </summary>
        private static bool dragonKingBasePresetSearched = false;

        /// <summary>
        /// 清理龙王相关的所有静态缓存（场景切换时调用）
        /// </summary>
        public static void ClearDragonKingStaticCache()
        {
            DragonKingRuntimeModule.ResetDragonKingRuntimeModuleStaticCaches();
            DragonKingLavaZone.ResetStaticCaches();

            // 强制清理资源管理器缓存（场景切换时使用）
            DragonKingAssetManager.ForceCleanup();

            // 清理能力控制器缓存
            DragonKingAbilityController.ClearStaticCache();

            // 清理龙枪场景级缓存（命中追踪、弹幕引用），保留事件订阅
            DragonKingBossGunRuntime.ClearSceneCaches();

            // 重置BGM播放状态
            BossRushAudioManager.Instance?.ResetDragonKingBGMState();
        }

        private static void ResetDragonKingRuntimeModuleStaticCaches()
        {
            cachedDragonKingBasePreset = null;
            dragonKingBasePresetSearched = false;
        }

        /// <summary>
        /// 释放Boss实例资源（Boss销毁时调用）
        /// </summary>
        public static void ReleaseDragonKingInstance()
        {
            // 使用引用计数清理
            DragonKingAssetManager.ClearCache();

            // 只有最后一只龙皇退场后才清理共享缓存，避免影响仍在场上的其它实例
            if (!DragonKingAssetManager.HasActiveReferences)
            {
                DragonKingAbilityController.ClearStaticCache();
            }
        }

        internal void CleanupTrackedDragonKingsOnArenaExit()
        {
            // 取两个跟踪字典键的并集：通常两者等同，但拆分防御一致性破损。
            HashSet<CharacterMainControl> trackedCharacters = new HashSet<CharacterMainControl>();
            foreach (var kv in dragonKingInstances)
            {
                if (kv.Key != null) trackedCharacters.Add(kv.Key);
            }
            foreach (var kv in dragonKingLootEventHandlers)
            {
                if (kv.Key != null) trackedCharacters.Add(kv.Key);
            }
            foreach (var kv in dragonKingDeathEventHandlers)
            {
                if (kv.Key != null) trackedCharacters.Add(kv.Key);
            }

            HashSet<CharacterMainControl> destroyed = new HashSet<CharacterMainControl>();
            foreach (CharacterMainControl character in trackedCharacters)
            {
                DragonKingAbilityController abilities;
                if (dragonKingInstances.TryGetValue(character, out abilities) && abilities != null)
                {
                    try
                    {
                        abilities.OnBossDeath();
                    }
                    catch (Exception e)
                    {
                        DevLog("[DragonKing] [WARNING] 离开竞技场时清理能力控制器失败: " + e.Message);
                    }
                }

                Action<DamageInfo> lootHandler;
                if (dragonKingLootEventHandlers.TryGetValue(character, out lootHandler) && lootHandler != null)
                {
                    try
                    {
                        character.BeforeCharacterSpawnLootOnDead -= lootHandler;
                    }
                    catch (Exception e)
                    {
                        DevLog("[DragonKing] [WARNING] 离开竞技场时注销掉落事件失败: " + e.Message);
                    }
                }

                // 与上面的 TryTrack 并联成对（幂等）
                try { PetNestDropService.ClearTracking(character); }
                catch (Exception petNestEx)
                {
                    DevLog("[DragonKing] [WARNING] 离开竞技场时清理遗种巢追踪失败: " + petNestEx.Message);
                }

                try { AffixForgeStoneDropService.ClearTracking(character); }
                catch (Exception affixStoneEx)
                {
                    DevLog("[DragonKing] [WARNING] 离开竞技场时清理词缀熔石追踪失败: " + affixStoneEx.Message);
                }

                UnityEngine.Events.UnityAction<DamageInfo> deathHandler;
                if (dragonKingDeathEventHandlers.TryGetValue(character, out deathHandler) &&
                    deathHandler != null &&
                    character.Health != null)
                {
                    try
                    {
                        character.Health.OnDeadEvent.RemoveListener(deathHandler);
                    }
                    catch (Exception e)
                    {
                        DevLog("[DragonKing] [WARNING] 离开竞技场时注销死亡事件失败: " + e.Message);
                    }
                }

                ClearArenaCurrentBoss(character);

                RemoveArenaBossLootRecord(character);

                CleanupTrackedDragonKingCharacter(character, destroyed);
            }

            dragonKingInstances.Clear();
            dragonKingLootEventHandlers.Clear();
            dragonKingDeathEventHandlers.Clear();
            receiptCountedKings.Clear();
        }

        internal void CleanupCancelledDragonKing(CharacterMainControl character, bool releaseAssetReference = true)
        {
            if (character == null) return;
            DragonKingAbilityController controller;
            bool acquired = dragonKingInstances.TryGetValue(character, out controller) && controller != null;
            if (controller != null) controller.OnBossDeath();
            Action<DamageInfo> lootHandler;
            if (dragonKingLootEventHandlers.TryGetValue(character, out lootHandler))
                character.BeforeCharacterSpawnLootOnDead -= lootHandler;
            UnityEngine.Events.UnityAction<DamageInfo> deathHandler;
            if (character.Health != null && dragonKingDeathEventHandlers.TryGetValue(character, out deathHandler))
                character.Health.OnDeadEvent.RemoveListener(deathHandler);
            dragonKingInstances.Remove(character);
            dragonKingLootEventHandlers.Remove(character);
            dragonKingDeathEventHandlers.Remove(character);
            receiptCountedKings.Remove(character);
            UnregisterDragonKingSetBonus(character);
            UnregisterEnemyRecovery(character);
            ClearBossRandomLootTracking(character);
            FinalizeBossRushLootboxPathTracking(character);
            PetNestDropService.ClearTracking(character);
            AffixForgeStoneDropService.ClearTracking(character);
            ClearArenaCurrentBoss(character);
            RemoveArenaWaveBoss(character);
            BossCleanupHelpers.DestroyRuntimePreset(character, DragonKingConfig.BossNameKey, "DragonKing_Preset", "[DragonKing]");
            UnityEngine.Object.Destroy(character.gameObject);
            if (acquired && releaseAssetReference) ReleaseDragonKingInstance();
            if (dragonKingInstances.Count == 0) BossRushAudioManager.Instance?.ResetDragonKingBGMState();
        }

        private void CleanupTrackedDragonKingCharacter(
            CharacterMainControl character,
            HashSet<CharacterMainControl> cleanedCharacters)
        {
            BossCleanupHelpers.CleanupTrackedBossCharacter(
                character,
                cleanedCharacters,
                DragonKingConfig.BossNameKey,
                "DragonKing_Preset",
                "[DragonKing]",
                null,
                null,
                ReleaseDragonKingInstance);
        }
        
        // ========== 生成方法 ==========
        
        /// <summary>
        /// 生成龙王Boss
        /// </summary>
        /// <param name="isNonWaveSpawn">
        /// 本次生成不属于当前波次（随机事件乱入等），true 时跳过波次身份登记。
        /// 形态照龙裔的 isChildProtectionSummon。
        /// </param>
        public async UniTask<CharacterMainControl> SpawnDragonKing(
            Vector3 position,
            bool notifyBossRushOnFailure = true,
            bool deferActivationUntilNextFrame = false,
            bool isNonWaveSpawn = false,
            Func<bool> isActiveCheck = null)
        {
            CharacterMainControl character = null;
            bool completed = false;
            bool assetReferenceAdded = false;
            var worldLease = new CoopBossCreationLease();
            // 百兽志地图遭遇（P10）发的地图版请求：第一个 await 之前同步取走；拿到时归属绑子场景、不进竞技场掉落登记（BestiaryMapBossSpawn）。
            BestiaryMapBossSpawn mapSpawn = BestiaryMapBossSpawn.Take(MapBossIds.DragonKing);
            int sceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            Func<bool> isCurrent = () => worldLease.IsValid() && owner != null && ModBehaviour.Instance == owner &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle == sceneHandle &&
                (isActiveCheck == null || isActiveCheck());
            isCurrent = BestiaryMapBossSpawn.CurrentCheck(mapSpawn, isCurrent, isActiveCheck);
            try
            {
                if (!isCurrent()) return null;
                DevLog($"[DragonKing] 开始生成龙王Boss at {position}");
                
                // 查找基础敌人预设（复用???预设）
                CharacterRandomPreset basePreset = FindDragonKingBasePreset();
                
                if (basePreset == null)
                {
                    DevLog("[DragonKing] [ERROR] 未找到基础敌人预设");
                    if (notifyBossRushOnFailure && isCurrent())
                    {
                        NotifyBossSpawnFailed();
                    }
                    return null;
                }
                
                DevLog($"[DragonKing] 使用预设: {basePreset.name}");
                
                // 生成角色
                Vector3 dir = Vector3.forward;
                int relatedScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
                relatedScene = BestiaryMapBossSpawn.RelatedScene(mapSpawn, relatedScene);
                if (!isCurrent()) return null;
                character = await basePreset.CreateCharacterAsync(position, dir, relatedScene, null, false);
                if (!isCurrent()) return null;
                
                if (character == null)
                {
                    DevLog("[DragonKing] [ERROR] 生成角色失败");
                    if (notifyBossRushOnFailure && isCurrent())
                    {
                        NotifyBossSpawnFailed();
                    }
                    return null;
                }
                
                dragonKingInstances[character] = null; // 先占位，后面赋值控制器
                character.gameObject.name = "BossRush_DragonKing";
                
                // 非本波生成（随机事件乱入）不登记波次身份：写进去会顶掉本波真 Boss，
                // 导致真 Boss 死亡不推波，且乱入者销毁后卡波自检会误判为「无存活 Boss」。
                if (!isNonWaveSpawn)
                {
                    // 设置为当前Boss
                    RegisterArenaWaveBoss(character);
                }
                else
                {
                    DevLog("[DragonKing] 非本波生成：跳过波次追踪系统注册");
                }
                
                // 创建独立预设副本
                if (character.characterPreset != null)
                {
                    CharacterRandomPreset customPreset = UnityEngine.Object.Instantiate(character.characterPreset);
                    customPreset.name = "DragonKing_Preset";
                    customPreset.showName = true;
                    customPreset.showHealthBar = true;
                    customPreset.nameKey = DragonKingConfig.BossNameKey;
                    character.characterPreset = customPreset;
                    
                    DevLog($"[DragonKing] 已创建独立预设副本, nameKey={customPreset.nameKey}");
                }
                
                // 设置Health组件
                if (character.Health != null)
                {
                    character.Health.showHealthBar = true;
                }
                
                // 敌对性安全网（根 AGENTS §4.5，形态照 PhantomWitchBoss）：基础预设的 team 若被官方
                // 改成中立，Team.IsEnemy(player, team)==false 会让玩家打不掉龙王、波次卡死。
                // 豁免：遗种巢随从（玩家方，防御性不变式）；Mode E/F 有独立阵营体系，
                // 由 OnModeEEnemySpawned / Mode F 补位回调在生成后自行 SetTeam，这里不抢先改。
                // 放在激活之前：激活后 AI 立即按当前 team 选目标。
                try
                {
                    if (PetNestCompanionAgent.IsCompanionCharacter(character))
                    {
                        DevLog("[DragonKing] 敌对性安全网豁免遗种巢随从");
                    }
                    else if (owner != null && (owner.IsModeEActive || owner.IsModeFActive))
                    {
                        DevLog("[DragonKing] Mode E/F 阵营由模式生成回调设置，跳过敌对性安全网");
                    }
                    else if (!Team.IsEnemy(Teams.player, character.Team))
                    {
                        DevLog("[DragonKing] 检测到非敌对 Boss (team=" + character.Team
                            + ")，强制设为 Teams.wolf");
                        character.SetTeam(Teams.wolf);
                    }
                }
                catch (Exception teamEx)
                {
                    DevLog("[DragonKing] [WARNING] 强制 Boss 阵营失败: " + teamEx.Message);
                }

                // 设置Boss属性
                SetupDragonKingAttributes(character);
                
                // 应用全局Boss数值倍率；地图版不乘全局倍率，改由百兽志绑子场景、打标记、按岚潮加强
                if (mapSpawn != null) mapSpawn.Adopt(character); else ApplyBossStatMultiplier(character);
                
                // 装备龙王套装
                await EquipDragonKing(character);
                if (!isCurrent()) return null;
                
                // 禁用原有AI组件，龙王Boss完全由DragonKingAbilityController控制
                DisableDragonKingOriginalAI(character);
                
                // 添加能力控制器
                var abilities = character.gameObject.AddComponent<DragonKingAbilityController>();
                dragonKingInstances[character] = abilities;
                int referenceCountBefore = DragonKingAssetManager.ActiveReferenceCount;
                try { abilities.Initialize(character); }
                finally { assetReferenceAdded = DragonKingAssetManager.ActiveReferenceCount > referenceCountBefore; }

                if (deferActivationUntilNextFrame)
                {
                    await UniTask.Yield();
                    if (!isCurrent()) return null;
                }

                // 激活角色
                character.gameObject.SetActive(true);
                BossRushCoopFxRuntimeModule.TrackBoss(character, "dragon-king");
                // 解除官方距离休眠：理由同 DragonDescendantBoss。
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(character);

                // 请求显示血条
                if (character.Health != null)
                {
                    character.Health.RequestHealthBar();
                }
                
                // 设置AI仇恨
                SetupAIAggro(character);

                // 自定义龙 Boss 也补上和普通 Boss 一样的位置兜底，避免被位移后卡进地下或掉出有效区域。
                StartCoroutine(DelayedBossPositionValidation(character, 0.5f));
                RegisterEnemyRecoveryAnchor(character, position);
                
                // 订阅死亡事件（使用闭包捕获当前character引用，支持多实例）
                if (character.Health != null)
                {
                    // 使用局部变量捕获，确保每个龙皇的死亡回调指向正确的实例
                    CharacterMainControl capturedChar = character;
                    UnityEngine.Events.UnityAction<DamageInfo> deathHandler =
                        (dmgInfo) => OnDragonKingDeath(capturedChar, dmgInfo);
                    dragonKingDeathEventHandlers[character] = deathHandler;
                    character.Health.OnDeadEvent.AddListener(deathHandler);
                }
                
                // 注册龙王套装效果（火焰伤害免疫并转化为治疗）
                RegisterDragonKingSetBonus(character);
                
                // 记录Boss生成信息；地图版不进竞技场掉落登记，专属掉落走死亡前缀的统一结算（BestiaryMapBossLoot）
                if (mapSpawn == null)
                try
                {
                    RecordArenaBossLoot(character, Time.time, 5); // 龙王掉落更多

                    // 龙王绕过 RegisterBossRandomLootTracking，所以那里的
                    // MarkBossRushLootboxPathTracking 也没跑过——`ShouldDeferExtraBossDropToModPath`
                    // 于是对龙王恒假，额外掉落（遗种蛋 / 词缀熔石 / 寒霜长矛）会照旧写进
                    // characterItem，而下面这条 handler 走的正是会把 dropBoxOnDead 关掉的
                    // OnBossBeforeSpawnLoot，写进去的东西全部作废。这里补登记一次。
                    MarkBossRushLootboxPathTracking(character);
                    
                    // 使用命名委托替代Lambda，以便后续可以正确取消订阅（避免内存泄漏）
                    // 每个龙皇实例独立的掉落事件处理器
                    CharacterMainControl capturedCharForLoot = character;
                    Action<DamageInfo> lootHandler = (dmgInfo) => {
                        DevLog("[DragonKing] BeforeCharacterSpawnLootOnDead 事件触发");
                        // 下一句会结算这一波，最后一波会把 IsActive 关掉，所以先记下
                        if (BossRushCoop.IsHost && owner != null && owner.IsActive) receiptCountedKings.Add(capturedCharForLoot);
                        OnBossBeforeSpawnLoot(capturedCharForLoot, dmgInfo);
                    };
                    dragonKingLootEventHandlers[character] = lootHandler;

                    // 龙王走的是这条手动掉落订阅，不经 RegisterBossRandomLootTracking，
                    // 因此遗种巢的掉落追踪从来没挂上——焚天龙皇血脉不掉蛋也不记遗魂。
                    // 这里并联一次；PetNestDropService 内部幂等，且开关关闭时自身早返。
                    try { PetNestDropService.TryTrack(owner, character); }
                    catch (Exception petNestEx)
                    {
                        DevLog("[DragonKing] 遗种巢掉落追踪挂接失败: " + petNestEx.Message);
                    }

                    // 词缀熔石同理：AffixForgeStoneDropService.TryTrack 全仓库只在
                    // RegisterBossRandomLootTracking 里被调用，龙王绕过那条路径，于是熔石
                    // 判定从来没挂上——三个自定义 Boss 里只有龙王不掉熔石。
                    // 与上面的遗种巢并联同一时点；服务内部幂等，开关关闭时自身早返。
                    try { AffixForgeStoneDropService.TryTrack(owner, character); }
                    catch (Exception affixStoneEx)
                    {
                        DevLog("[DragonKing] 词缀熔石掉落追踪挂接失败: " + affixStoneEx.Message);
                    }

                    // 无间炼狱同步消费 pending，先登记两项额外掉落，再订阅主消费者。
                    character.BeforeCharacterSpawnLootOnDead += lootHandler;
                    DevLog("[DragonKing] 已订阅掉落事件，bossSpawnTimes.Count=" + ArenaBossLootRecordCount);
                }
                catch (Exception recordEx)
                {
                    DevLog($"[DragonKing] [WARNING] 记录Boss生成信息失败: {recordEx.Message}");
                }
                
                DevLog("[DragonKing] 龙王Boss生成完成");
                ShowMessage(L10n.DragonKingAppeared);
                if (!ModeHRuntimeGates.IsModeHRunOwnerActive)
                {
                    BossSignatureTell.Say(character, L10n.T("哪来的尘埃，敢挡本皇？", "What dust dares bar my sky?"));
                }

                // 播放龙王BGM
                if (mapSpawn == null) BossRushAudioManager.Instance.PlayDragonKingBGM();
                
                completed = true;
                return character;
            }
            catch (Exception e)
            {
                DevLog($"[DragonKing] [ERROR] 生成Boss失败: {e.Message}\n{e.StackTrace}");
                if (notifyBossRushOnFailure && isCurrent())
                {
                    NotifyBossSpawnFailed();
                }
                return null;
            }
            finally
            {
                if (!completed && character != null) CleanupCancelledDragonKing(character, assetReferenceAdded);
            }
        }
        
        /// <summary>
        /// 查找龙王基础预设（复用???预设）
        /// </summary>
        internal CharacterRandomPreset FindDragonKingBasePreset()
        {
            // 使用缓存
            if (cachedDragonKingBasePreset != null) return cachedDragonKingBasePreset;
            if (dragonKingBasePresetSearched) return null;
            
            dragonKingBasePresetSearched = true;
            
            // 复用龙裔遗族的预设查找逻辑
            cachedDragonKingBasePreset = FindQuestionMarkPreset();
            if (cachedDragonKingBasePreset == null)
            {
                cachedDragonKingBasePreset = FindFallbackPreset();
            }
            
            return cachedDragonKingBasePreset;
        }
        
        /// <summary>
        /// 查找龙王预设信息
        /// </summary>
        private EnemyPresetInfo FindDragonKingPresetInfo()
        {
            return FindArenaEnemyPreset(DragonKingConfig.BossNameKey);
        }
        
        /// <summary>
        /// 设置龙王Boss属性
        /// </summary>
        private void SetupDragonKingAttributes(CharacterMainControl character)
        {
            try
            {
                if (character == null || character.CharacterItem == null) return;
                
                var item = character.CharacterItem;
                
                // 设置血量
                var healthStat = item.GetStat("MaxHealth");
                if (healthStat != null)
                {
                    healthStat.BaseValue = DragonKingConfig.BaseHealth;
                }
                
                // 恢复满血
                if (character.Health != null)
                {
                    character.Health.SetHealth(DragonKingConfig.BaseHealth);
                }
                
                // 设置伤害倍率
                var gunDmgStat = item.GetStat("GunDamageMultiplier");
                if (gunDmgStat != null)
                {
                    gunDmgStat.BaseValue = DragonKingConfig.DamageMultiplier;
                }
                
                var meleeDmgStat = item.GetStat("MeleeDamageMultiplier");
                if (meleeDmgStat != null)
                {
                    meleeDmgStat.BaseValue = DragonKingConfig.DamageMultiplier;
                }
                
                DevLog($"[DragonKing] Boss属性设置完成: HP={DragonKingConfig.BaseHealth}, DmgMult={DragonKingConfig.DamageMultiplier}");
            }
            catch (Exception e)
            {
                DevLog($"[DragonKing] [WARNING] 设置Boss属性失败: {e.Message}");
            }
        }
        
        /// <summary>
        /// 装备龙王Boss
        /// </summary>
        private async UniTask EquipDragonKing(CharacterMainControl character)
        {
            try
            {
                if (character == null) return;
                
                DevLog("[DragonKing] 开始为龙王装备套装...");
                
                // 装备龙王之冕
                Item helmItem = FindItemByTypeId(DragonKingConfig.DRAGON_KING_HELM_TYPE_ID);
                if (helmItem == null)
                {
                    helmItem = FindItemByName(DragonKingConfig.DRAGON_KING_HELM_NAME);
                }
                
                if (helmItem != null)
                {
                    EquipArmorItem(character, helmItem, "Helmat".GetHashCode());
                }
                else
                {
                    DevLog("[DragonKing] [WARNING] 未找到龙王之冕装备");
                }
                
                // 装备龙王鳞铠
                Item armorItem = FindItemByTypeId(DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID);
                if (armorItem == null)
                {
                    armorItem = FindItemByName(DragonKingConfig.DRAGON_KING_ARMOR_NAME);
                }
                
                if (armorItem != null)
                {
                    EquipArmorItem(character, armorItem, "Armor".GetHashCode());
                }
                else
                {
                    DevLog("[DragonKing] [WARNING] 未找到龙王鳞铠装备");
                }
                
                // 刷新装备模型显示
                RefreshEquipmentModels(character);
                
                // 加载最高级子弹（如果有武器的话）
                await LoadHighestTierAmmo(character);
                
                DevLog("[DragonKing] 龙王装备完成");
            }
            catch (Exception e)
            {
                DevLog($"[DragonKing] [WARNING] 装备失败: {e.Message}");
            }
        }
        
        /// <summary>
        /// 配置龙王AI - 保留原版AI的走路和开枪逻辑
        /// 技能释放时由DragonKingAbilityController控制收枪
        /// </summary>
        private void DisableDragonKingOriginalAI(CharacterMainControl character)
        {
            if (character == null) return;
            
            try
            {
                // 保留原版AI的走路和开枪逻辑
                // 只需要确保AI能正常工作
                
                var aiController = character.GetComponentInChildren<AICharacterController>();
                if (aiController != null)
                {
                    // 保持AI启用
                    aiController.enabled = true;
                    
                    // 设置AI仇恨玩家（Mode E 同阵营时不设置，避免友方龙王攻击玩家）
                    if (!IsModeEActive && !ModeHRuntimeGates.IsModeHRunOwnerActive)
                    {
                        CharacterMainControl mainPlayer = CharacterMainControl.Main;
                        if (mainPlayer != null && mainPlayer.mainDamageReceiver != null)
                        {
                            aiController.searchedEnemy = mainPlayer.mainDamageReceiver;
                        }
                    }
                    
                    DevLog("[DragonKing] 保留原版AI，走路和开枪由原版控制");
                }
                
                DevLog("[DragonKing] AI配置完成，技能释放时会收枪");
            }
            catch (Exception e)
            {
                DevLog($"[DragonKing] [WARNING] 配置AI时出错: {e.Message}");
            }
        }
        
        /// <summary>
        /// 龙王死亡回调（支持多实例，通过参数识别具体龙皇）
        /// </summary>
        private void OnDragonKingDeath(CharacterMainControl deadKing, DamageInfo damageInfo)
        {
            // fallback 可使用非 Boss 官方预设；不能等预设清理后再依赖 isBossCharacter 识别。
            CodexKillCollector.OnKnownBossDead(deadKing != null ? deadKing.Health : null,
                damageInfo, DragonKingConfig.BossNameKey);
            // 叮当 / 阿稳委托按护卫的实际击倒者记联动死亡。召唤失败没有击倒者，不能给主角记功。
            DragonKingAbilityController abilities;
            dragonKingInstances.TryGetValue(deadKing, out abilities);
            NpcQuestRuntimeModule.OnBossDead(deadKing.Health, abilities?.DescendantKillingBlow ?? damageInfo, NpcQuestBoss.DragonLord);
            DevLog("[DragonKing] 龙王被击败");
            ShowMessage(L10n.DragonKingDefeated);
            if (!ModeHRuntimeGates.IsModeHRunOwnerActive)
            {
                BossSignatureTell.Say(deadKing, L10n.T("云散了……火，不灭。", "Clouds part... embers stay."));
            }

            // 重置BGM播放状态
            BossRushAudioManager.Instance?.ResetDragonKingBGMState();

            // 取消注册该龙皇的套装效果
            UnregisterDragonKingSetBonus(deadKing);

            // 直接触发龙王击杀成就（作为保险措施，防止三阶段联动死亡时成就未触发）
            try
            {
                bool byReceipt = receiptCountedKings.Remove(deadKing) || (BossRushCoop.IsHost && owner != null && owner.IsActive);
                if (byReceipt)
                    DevLog("[DragonKing] 龙王击杀成就由竞技场个人回执计入，跳过直接检测");
                else if (CheckBossKillAchievementsOnce(deadKing, "DragonKing"))
                    DevLog("[DragonKing] 已触发龙王击杀成就检测");
                else
                    DevLog("[DragonKing] 龙王击杀成就已计入，跳过重复检测");
            }
            catch (System.Exception e)
            {
                DevLog("[DragonKing] 触发成就检测失败: " + e.Message);
            }

            // 清理该实例的能力控制器
            if (abilities != null)
            {
                abilities.OnBossDeath();
            }

            // 从实例字典中移除
            dragonKingInstances.Remove(deadKing);
            
            // 清理掉落事件委托引用
            Action<DamageInfo> lootHandler = null;
            if (deadKing != null && dragonKingLootEventHandlers.TryGetValue(deadKing, out lootHandler) && lootHandler != null)
            {
                try
                {
                    deadKing.BeforeCharacterSpawnLootOnDead -= lootHandler;
                }
                catch (Exception e)
                {
                    DevLog("[DragonKing] [WARNING] 注销掉落事件失败: " + e.Message);
                }
            }
            dragonKingLootEventHandlers.Remove(deadKing);

            // 与生成时的 TryTrack 并联成对（幂等；蛋/遗魂已在 BeforeSpawnLoot 阶段结算完）
            try { PetNestDropService.ClearTracking(deadKing); }
            catch (Exception petNestEx)
            {
                DevLog("[DragonKing] [WARNING] 清理遗种巢追踪失败: " + petNestEx.Message);
            }

            // 熔石同理：BeforeSpawnLoot 已经派发完，这里只做退订。
            try { AffixForgeStoneDropService.ClearTracking(deadKing); }
            catch (Exception affixStoneEx)
            {
                DevLog("[DragonKing] [WARNING] 清理词缀熔石追踪失败: " + affixStoneEx.Message);
            }

            // 清理死亡事件委托引用，避免多实例或异常退场后残留匿名监听。
            UnityEngine.Events.UnityAction<DamageInfo> deathHandler = null;
            if (deadKing != null &&
                deadKing.Health != null &&
                dragonKingDeathEventHandlers.TryGetValue(deadKing, out deathHandler) &&
                deathHandler != null)
            {
                try
                {
                    deadKing.Health.OnDeadEvent.RemoveListener(deathHandler);
                }
                catch (Exception e)
                {
                    DevLog("[DragonKing] [WARNING] 注销死亡事件失败: " + e.Message);
                }
            }
            dragonKingDeathEventHandlers.Remove(deadKing);

            BossCleanupHelpers.DestroyRuntimePreset(
                deadKing,
                DragonKingConfig.BossNameKey,
                "DragonKing_Preset",
                "[DragonKing]");

            // 释放Boss实例资源（使用引用计数）
            ReleaseDragonKingInstance();
        }

        /// <summary>
        /// 通知Boss生成失败（提取重复的Try-Catch块）
        /// </summary>
        private void NotifyBossSpawnFailed()
        {
            try
            {
                EnemyPresetInfo dragonKingPreset = FindDragonKingPresetInfo();
                OnBossSpawnFailed(dragonKingPreset);
            }
            catch (Exception e)
            {
                DevLog($"[DragonKing] [WARNING] NotifyBossSpawnFailed异常: {e.Message}");
            }
        }

        /// <summary>
        /// 检查是否是龙王预设
        /// </summary>
        internal bool IsDragonKingPreset(EnemyPresetInfo preset)
        {
            return ModBossPresetLookup.Matches(preset, DragonKingConfig.BossNameKey);
        }
        
        /// <summary>
        /// 注册龙王Boss到敌人预设列表
        /// </summary>
        internal void RegisterDragonKingPreset()
        {
            if (!HasArenaEnemyPresetCatalog) return;
            
            // 检查是否已存在
            if (FindArenaEnemyPreset(DragonKingConfig.BossNameKey) != null)
            {
                dragonKingRegistered = true;
                return;
            }
            
            // 添加龙王预设
            var dragonKingPreset = new EnemyPresetInfo
            {
                name = DragonKingConfig.BossNameKey,
                displayName = L10n.T(DragonKingConfig.BossNameCN, DragonKingConfig.BossNameEN),
                team = (int)Teams.wolf, // 狼群阵营（Mode E 阵营体系统一）
                baseHealth = DragonKingConfig.BaseHealth,
                baseDamage = 50f,
                healthMultiplier = 1f,
                damageMultiplier = DragonKingConfig.DamageMultiplier,
                expReward = 500
            };
            
            AddArenaEnemyPreset(dragonKingPreset);
            dragonKingRegistered = true;
            
            DevLog("[DragonKing] 龙王Boss已注册到敌人预设列表");
        }
        
        // ========== 龙王套装效果（火焰免疫 + 火焰转治疗）==========
        
        /// <summary>
        /// 注册龙王Boss套装效果（火焰伤害免疫并转化为治疗）
        /// 支持多实例：每个龙皇的Health加入集合，全局事件只注册一次
        /// </summary>
        private void RegisterDragonKingSetBonus(CharacterMainControl kingInstance)
        {
            try
            {
                if (kingInstance != null && kingInstance.Health != null)
                {
                    // 将该龙皇的Health加入活跃集合
                    activeDragonKingHealths.Add(kingInstance.Health);
                    
                    // 全局静态事件只注册一次
                    if (!dragonKingSetBonusRegistered)
                    {
                        Health.OnHurt += owner.OnDragonKingBossHurt;
                        dragonKingSetBonusRegistered = true;
                    }
                    
                    DevLog("[DragonKing] 已注册龙王套装效果（火焰免疫），活跃龙皇数: " + activeDragonKingHealths.Count);
                }
                else
                {
                    DevLog("[DragonKing] [WARNING] 注册龙王套装效果失败：Boss实例或Health为空");
                }
            }
            catch (Exception e)
            {
                DevLog("[DragonKing] [ERROR] 注册龙王套装效果失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 取消注册指定龙王的套装效果
        /// 当所有龙皇都死亡后，才取消全局事件订阅
        /// </summary>
        private void UnregisterDragonKingSetBonus(CharacterMainControl kingInstance)
        {
            try
            {
                // 从活跃集合中移除该龙皇
                if (kingInstance != null && kingInstance.Health != null)
                {
                    activeDragonKingHealths.Remove(kingInstance.Health);
                }
                
                // 所有龙皇都死亡后，取消全局事件订阅
                if (activeDragonKingHealths.Count == 0 && dragonKingSetBonusRegistered)
                {
                    Health.OnHurt -= owner.OnDragonKingBossHurt;
                    dragonKingSetBonusRegistered = false;
                    DevLog("[DragonKing] 所有龙皇已死亡，已取消注册龙王套装效果");
                }
                else
                {
                    DevLog("[DragonKing] 取消一个龙皇套装效果，剩余活跃龙皇数: " + activeDragonKingHealths.Count);
                }
            }
            catch (Exception e)
            {
                DevLog("[DragonKing] [ERROR] 取消注册龙王套装效果失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 龙王Boss伤害事件回调 - 火焰伤害免疫并转化为治疗
        /// [性能优化] 使用缓存的Health引用进行快速身份验证
        /// </summary>
        internal void OnDragonKingBossHurt(Health health, DamageInfo damageInfo)
        {
            // [性能优化] 快速过滤：使用活跃龙皇Health集合判断
            if (activeDragonKingHealths.Count == 0 || !activeDragonKingHealths.Contains(health)) return;
            
            try
            {
                // 检查是否有火焰伤害（快速路径）
                if (damageInfo.elementFactors == null || damageInfo.elementFactors.Count == 0) return;
                
                // 使用 finalDamage 计算火焰伤害占比
                float totalFinalDamage = damageInfo.finalDamage;
                if (totalFinalDamage <= 0f) return;
                
                // 计算火焰伤害占比
                float fireFactor = 0f;
                float totalFactor = 0f;
                var factors = damageInfo.elementFactors;
                int count = factors.Count;
                for (int i = 0; i < count; i++)
                {
                    var ef = factors[i];
                    if (ef.factor > 0f)
                    {
                        totalFactor += ef.factor;
                        if (ef.elementType == ElementTypes.fire)
                        {
                            fireFactor += ef.factor;
                        }
                    }
                }
                
                // 没有火焰伤害则跳过
                if (fireFactor <= 0f || totalFactor <= 0f) return;
                
                // 计算火焰伤害在最终伤害中的占比，全部转化为治疗
                float fireRatio = fireFactor / totalFactor;
                float actualFireDamage = totalFinalDamage * fireRatio;
                float fireHealAmount = actualFireDamage; // 100% 转化为治疗
                
                // 将火焰伤害因子设为0（免疫火焰伤害）
                for (int i = 0; i < count; i++)
                {
                    var ef = factors[i];
                    if (ef.elementType == ElementTypes.fire && ef.factor > 0f)
                    {
                        factors[i] = new ElementFactor(ElementTypes.fire, 0f);
                    }
                }
                
                DevLog("[DragonKing] Boss火焰伤害吸收: " + actualFireDamage.ToString("F1") + " -> 治疗: " + fireHealAmount.ToString("F1"));
                
                // 延迟治疗（在伤害计算完成后）
                if (fireHealAmount > 0f)
                {
                    StartCoroutine(DelayedDragonKingBossHeal(health, fireHealAmount));
                }
            }
            catch (Exception e)
            {
                DevLog("[DragonKing] [ERROR] OnDragonKingBossHurt 出错: " + e.Message);
            }
        }
        
        /// <summary>
        /// 延迟治疗龙王Boss（在伤害计算完成后）
        /// </summary>
        private System.Collections.IEnumerator DelayedDragonKingBossHeal(Health health, float amount)
        {
            yield return null; // 等待一帧
            
            if (health != null && !health.IsDead)
            {
                health.AddHealth(amount);
                DevLog("[DragonKing] Boss火焰能量治疗: +" + amount.ToString("F1"));
                
                // 显示治疗数字（使用Health组件的transform获取位置，不依赖单实例引用）
                try
                {
                    if (health != null && health.gameObject != null)
                    {
                        FX.PopText.Pop("+" + amount.ToString("F0"), 
                            health.transform.position + Vector3.up * 2.5f, 
                            new Color(0.2f, 1f, 0.2f), 1.2f, null);
                    }
                }
                catch { }
            }
        }
    }
}
