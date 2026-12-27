// ============================================================================
// PhantomWitchBoss.cs - 幽灵女巫Boss主控制器
// ============================================================================
// 模块说明：
//   管理幽灵女巫Boss的生成、属性设置和生命周期
//   作为ModBehaviour的partial class实现
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using ItemStatsSystem.Items;

namespace BossRush
{
    public enum PhantomWitchDeathPresentation
    {
        Standard = 0,
        CampaignFinal = 1
    }

    /// <summary>
    /// 幽灵女巫Boss运行时模块。
    /// </summary>
    [BossRushAlwaysOn("原创 Boss 也在挑战模式、征程与遗种巢里出场，装备与武器行为跟着物品走")]
    internal sealed partial class PhantomWitchRuntimeModule : BossRushRuntimeModuleBase
    {
        // ========== 幽灵女巫Boss实例引用 ==========

        /// <summary>
        /// 所有活跃的幽灵女巫Boss实例及其能力控制器
        /// </summary>
        private Dictionary<CharacterMainControl, PhantomWitchAbilityController> phantomWitchInstances
            = new Dictionary<CharacterMainControl, PhantomWitchAbilityController>();
        private readonly Dictionary<CharacterMainControl, PhantomWitchDeathPresentation>
            phantomWitchDeathPresentations =
                new Dictionary<CharacterMainControl, PhantomWitchDeathPresentation>();

        /// <summary>
        /// 幽灵女巫是否已注册到预设列表
        /// </summary>
        #pragma warning disable CS0414
        private static bool phantomWitchRegistered = false;
        #pragma warning restore CS0414

        // ========== 性能优化：预设缓存 ==========

        /// <summary>
        /// 缓存的幽灵女巫基础预设
        /// </summary>
        private static CharacterRandomPreset cachedPhantomWitchBasePreset = null;

        /// <summary>
        /// 清理幽灵女巫相关的所有静态缓存（场景切换时调用）
        /// </summary>
        public static void ClearPhantomWitchStaticCache()
        {
            PhantomWitchRuntimeModule.ResetPhantomWitchRuntimeModuleStaticCaches();
            PhantomWitchAssetManager.ForceCleanup();
            PhantomWitchCurseRealmVisual.ClearCache();
            PhantomWitchAbilityController.ClearStaticCache();
        }

        private static void ResetPhantomWitchRuntimeModuleStaticCaches()
        {
            cachedPhantomWitchBasePreset = null;
            phantomWitchRegistered = false;
        }

        /// <summary>
        /// 释放Boss实例资源（Boss销毁时调用）
        /// </summary>
        public static void ReleasePhantomWitchInstance()
        {
            PhantomWitchAssetManager.ClearCache();

            if (!PhantomWitchAssetManager.HasActiveReferences)
            {
                PhantomWitchAbilityController.ClearStaticCache();
            }
        }

        internal void CleanupPhantomWitchTrackedStateOnArenaExit()
        {
            HashSet<CharacterMainControl> trackedCharacters = new HashSet<CharacterMainControl>();
            foreach (var kv in phantomWitchInstances)
            {
                if (kv.Key != null) trackedCharacters.Add(kv.Key);
            }
            CopyArenaTrackedBossCharactersTo(trackedCharacters);

            HashSet<CharacterMainControl> destroyed = new HashSet<CharacterMainControl>();
            foreach (CharacterMainControl character in trackedCharacters)
            {
                bool releasedByController = false;
                BossRushAudioManager.Instance?.StopBossBGM(BossBgmKeys.PhantomWitch, character);

                PhantomWitchAbilityController abilities;
                if (phantomWitchInstances.TryGetValue(character, out abilities) && abilities != null)
                {
                    try
                    {
                        abilities.OnBossDeath();
                        releasedByController = true;
                    }
                    catch (Exception e)
                    {
                        DevLog("[PhantomWitch] [WARNING] 离开竞技场时清理能力控制器失败: " + e.Message);
                    }
                }

                ClearArenaCurrentBoss(character);

                CleanupTrackedPhantomWitchCharacter(character, destroyed, releasedByController);
            }

            phantomWitchInstances.Clear();
            phantomWitchDeathPresentations.Clear();
        }

        private void CleanupTrackedPhantomWitchCharacter(
            CharacterMainControl character,
            HashSet<CharacterMainControl> cleanedCharacters,
            bool assetReferenceAlreadyReleased)
        {
            BossCleanupHelpers.CleanupTrackedBossCharacter(
                character,
                cleanedCharacters,
                PhantomWitchConfig.BossNameKey,
                "PhantomWitch_Preset",
                "[PhantomWitch]",
                ClearBossRandomLootTracking,
                FinalizeBossRushLootboxPathTracking,
                assetReferenceAlreadyReleased ? null : (Action)ReleasePhantomWitchInstance);
        }

        // ========== 生成方法 ==========

        /// <summary>
        /// 生成幽灵女巫Boss
        /// </summary>
        /// <param name="extraModelScale">
        /// 额外体型倍率（战役「冠军之影」用 1.15）。必须走这个参数、不要在生成完成后
        /// 再改 localScale：localScale 会缩放碰撞体，而属性/AI 初始化会缓存碰撞器半径，
        /// 事后缩放会让命中判定与模型口径不一致。
        /// </param>
        /// <param name="isNonWaveSpawn">
        /// 本次生成不属于当前波次（随机事件乱入等），true 时跳过波次身份登记。
        /// 形态照龙裔的 isChildProtectionSummon。
        /// </param>
        public async UniTask<CharacterMainControl> SpawnPhantomWitch(
            Vector3 position,
            bool notifyBossRushOnFailure = true,
            bool deferActivationUntilNextFrame = false,
            PhantomWitchDeathPresentation deathPresentation = PhantomWitchDeathPresentation.Standard,
            float extraModelScale = 1f,
            bool isNonWaveSpawn = false,
            Func<bool> isActiveCheck = null)
        {
            CharacterMainControl character = null;
            PhantomWitchAbilityController abilities = null;
            bool assetReferenceAdded = false;
            var worldLease = new CoopBossCreationLease();
            // 百兽志地图遭遇（P10）发的地图版请求：第一个 await 之前同步取走；拿到时归属绑子场景、不进竞技场掉落登记（BestiaryMapBossSpawn）。
            BestiaryMapBossSpawn mapSpawn = BestiaryMapBossSpawn.Take(MapBossIds.PhantomWitch);
            int sceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            Func<bool> isCurrent = () => worldLease.IsValid() && owner != null && ModBehaviour.Instance == owner &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle == sceneHandle &&
                (isActiveCheck == null || isActiveCheck());
            isCurrent = BestiaryMapBossSpawn.CurrentCheck(mapSpawn, isCurrent, isActiveCheck);

            try
            {
                if (!isCurrent()) return null;
                DevLog($"[PhantomWitch] 开始生成幽灵女巫Boss at {position}");

                // 查找基础敌人预设
                CharacterRandomPreset basePreset = FindPhantomWitchBasePreset();

                if (basePreset == null)
                {
                    DevLog("[PhantomWitch] [ERROR] 未找到基础敌人预设");
                    if (notifyBossRushOnFailure && isCurrent())
                    {
                        NotifyPhantomWitchSpawnFailed();
                    }
                    return null;
                }

                DevLog($"[PhantomWitch] 使用预设: {basePreset.name}");

                // 生成角色
                Vector3 dir = Vector3.forward;
                int relatedScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex;
                relatedScene = BestiaryMapBossSpawn.RelatedScene(mapSpawn, relatedScene);
                character = await basePreset.CreateCharacterAsync(position, dir, relatedScene, null, false);
                if (!isCurrent()) throw new OperationCanceledException();

                if (character == null)
                {
                    DevLog("[PhantomWitch] [ERROR] 生成角色失败");
                    if (notifyBossRushOnFailure && isCurrent())
                    {
                        NotifyPhantomWitchSpawnFailed();
                    }
                    return null;
                }

                // 自定义 Boss 的后续配装/能力初始化都在这里完成，先让出一帧把生成尖峰摊平。
                await UniTask.Yield();
                if (!isCurrent()) throw new OperationCanceledException();

                character.gameObject.name = "BossRush_PhantomWitch";

                // 非本波生成（随机事件乱入）不登记波次身份：写进去会顶掉本波真 Boss，
                // 导致真 Boss 死亡不推波，且乱入者销毁后卡波自检会误判为「无存活 Boss」。
                if (!isNonWaveSpawn)
                {
                    // 设置为当前Boss
                    RegisterArenaWaveBoss(character);
                }
                else
                {
                    DevLog("[PhantomWitch] 非本波生成：跳过波次追踪系统注册");
                }

                // 创建独立预设副本
                if (character.characterPreset != null)
                {
                    CharacterRandomPreset customPreset = UnityEngine.Object.Instantiate(character.characterPreset);
                    // 清理以此实例名兜底；第三方改写 nameKey 后仍能释放自己的副本。
                    customPreset.name = "PhantomWitch_Preset";
                    customPreset.showName = true;
                    customPreset.showHealthBar = true;
                    customPreset.nameKey = PhantomWitchConfig.BossNameKey;

                    // 对齐龙裔/龙皇：把 characterIconType 改成 boss，
                    // 否则名字左侧没有 Boss 标识，看起来和普通幽灵一样。
                    if (BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType != null)
                    {
                        try
                        {
                            BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType.SetValue(
                                customPreset,
                                CharacterIconTypes.boss);
                        }
                        catch (Exception iconEx)
                        {
                            DevLog("[PhantomWitch] [WARNING] 设置 characterIconType=boss 失败: " + iconEx.Message);
                        }
                    }

                    character.characterPreset = customPreset;

                    DevLog($"[PhantomWitch] 已创建独立预设副本, nameKey={customPreset.nameKey}");
                }

                // 设置Health组件
                if (character.Health != null)
                {
                    character.Health.showHealthBar = true;
                }

                // 敌对性安全网：理由同 ModBehaviour 标准生成路径。基础预设 Cname_Ghost
                // 若为 Teams.middle（海岛更新后部分预设如此），Team.IsEnemy(player, middle)==false
                // 会让玩家打不掉 Boss、Boss 也打不到玩家（女巫自身的伤害在
                // PhantomWitchAbilityController_MovementAndDamage 与 PhantomWitchScytheAction
                // 里同样由 Team.IsEnemy 把关），战役第 6 章将没有完成路径。
                // RegisterPhantomWitchPreset 里声明的 team 只是 EnemyPresetInfo 元数据，
                // 从不施加到生成出的角色上，所以必须在这里显式兜底。
                // 放在随从生成之前：随从会复制 Boss 的 team。
                try
                {
                    if (!Team.IsEnemy(Teams.player, character.Team))
                    {
                        DevLog("[PhantomWitch] 检测到非敌对 Boss (team=" + character.Team
                            + ")，强制设为 Teams.wolf");
                        character.SetTeam(Teams.wolf);
                    }
                }
                catch (Exception teamEx)
                {
                    DevLog("[PhantomWitch] [WARNING] 强制 Boss 阵营失败: " + teamEx.Message);
                }

                // BossRush 里把幽灵女巫整体放大 1 倍（= 2 倍视觉尺寸），
                // 凸显 Boss 体型。放到属性/AI 初始化之前，避免碰撞器半径被缓存。
                try
                {
                    float modelScale = PhantomWitchConfig.BossModelScale
                        * (extraModelScale > 0f ? extraModelScale : 1f);
                    character.transform.localScale = Vector3.one * modelScale;
                }
                catch (Exception scaleEx)
                {
                    DevLog("[PhantomWitch] [WARNING] 放大 Boss 模型失败: " + scaleEx.Message);
                }

                // 设置Boss属性
                SetupPhantomWitchAttributes(character);

                // 全局倍率乘上去之前记下近战 Stat 基线，自制技能按「当前 / 基线」同步放大（决战倍率同理）
                float skillDamageStatBaseline = BossSkillDamageRules.ReadMeleeDamageStatBase(character);

                // 应用全局Boss数值倍率；地图版不乘全局倍率，改由百兽志绑子场景、打标记、按岚潮加强
                if (mapSpawn != null) mapSpawn.Adopt(character); else ApplyBossStatMultiplier(character);

                // 在第一次可能分配共享Buff/FX前登记引用，异常时由catch统一释放。
                PhantomWitchAssetManager.AddReference();
                assetReferenceAdded = true;

                // 装备幽灵女巫近战武器（优先正式镰刀，占位回退断界戟）
                EquipPhantomWitchWeapon(character);

                // 武器实例化和配置包含多次资源访问，低端机上分帧能明显减少出场顿挫。
                await UniTask.Yield();
                if (!isCurrent()) throw new OperationCanceledException();

                // 添加能力控制器（放在独立 GO 上，避免 character.Hide/Show
                // 内部 SetActive(false) 静默杀死所有协程导致技能卡死）
                GameObject controllerGO = new GameObject("PhantomWitch_AbilityController");
                abilities = controllerGO.AddComponent<PhantomWitchAbilityController>();
                abilities.Initialize(character, position);
                abilities.SetSkillDamageStatBaseline(skillDamageStatBaseline);
                phantomWitchInstances[character] = abilities;
                phantomWitchDeathPresentations[character] = deathPresentation;

                if (deferActivationUntilNextFrame)
                {
                    await UniTask.Yield();
                if (!isCurrent()) throw new OperationCanceledException();
                }

                // 激活角色
                character.gameObject.SetActive(true);
                BossRushCoopFxRuntimeModule.TrackBoss(character, "phantom-witch");
                // 解除官方距离休眠：理由同 DragonDescendantBoss。
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(character);

                // 请求显示血条
                if (character.Health != null)
                {
                    character.Health.RequestHealthBar();
                }

                // 设置AI仇恨
                SetupAIAggro(character);

                // 位置兜底
                StartCoroutine(DelayedBossPositionValidation(character, 0.5f));
                RegisterEnemyRecoveryAnchor(character, position);

                // 订阅死亡事件
                if (character.Health != null)
                {
                    CharacterMainControl capturedChar = character;
                    character.Health.OnDeadEvent.AddListener((dmgInfo) => OnPhantomWitchDeath(capturedChar, dmgInfo));
                }

                // 出场特效（纯代码生成，CreateEffect 内部已自动销毁）
                PhantomWitchAssetManager.CreateEffect(position, PhantomWitchConfig.EffectDefaultDuration);

                // 记录Boss生成信息
                try
                {
                    int originalLootCount = 3;
                    if (character.CharacterItem != null && character.CharacterItem.Inventory != null)
                    {
                        originalLootCount = 3;
                    }

                    // 地图版的专属掉落走死亡前缀的统一结算（BestiaryMapBossLoot），不挂竞技场奖励箱追踪
                    if (mapSpawn == null) RegisterBossRandomLootTracking(character, originalLootCount, 0f);
                }
                catch (Exception recordEx)
                {
                    DevLog($"[PhantomWitch] [WARNING] 记录Boss生成信息失败: {recordEx.Message}");
                }

                DevLog("[PhantomWitch] 幽灵女巫Boss生成完成");
                ShowMessage(L10n.T(PhantomWitchConfig.SpawnMessageCN, PhantomWitchConfig.SpawnMessageEN));
                if (!ModeHRuntimeGates.IsModeHRunOwnerActive)
                {
                    BossSignatureTell.Say(character, L10n.T("寒雾起处，别回头。", "Mist rises. Don't look back."));
                }

                // 专属 BGM：曲目表无条目或素材缺失时静默无操作
                if (mapSpawn == null) BossRushAudioManager.Instance?.PlayBossBGM(BossBgmKeys.PhantomWitch, character);

                return character;
            }
            catch (Exception e)
            {
                DevLog($"[PhantomWitch] [ERROR] 生成Boss失败: {e.Message}\n{e.StackTrace}");
                if (assetReferenceAdded)
                {
                    if (abilities != null)
                    {
                        abilities.ReleaseAssetReferenceIfNeeded();
                    }
                    else
                    {
                        ReleasePhantomWitchInstance();
                    }
                }
                if (abilities != null) abilities.OnBossDeath();
                CleanupFailedPhantomWitchSpawn(character);
                if (notifyBossRushOnFailure && isCurrent())
                {
                    NotifyPhantomWitchSpawnFailed();
                }
                return null;
            }
        }

        internal void CleanupFailedPhantomWitchSpawn(CharacterMainControl character)
        {
            if (character == null)
            {
                return;
            }

            phantomWitchInstances.Remove(character);
            phantomWitchDeathPresentations.Remove(character);
            BossRushAudioManager.Instance?.StopBossBGM(BossBgmKeys.PhantomWitch, character);
            ClearBossRandomLootTracking(character);
            FinalizeBossRushLootboxPathTracking(character);
            BossCleanupHelpers.DestroyRuntimePreset(
                character,
                PhantomWitchConfig.BossNameKey,
                "PhantomWitch_Preset",
                "[PhantomWitch]");

            RemoveArenaWaveBoss(character);

            ClearArenaCurrentBoss(character);

            try
            {
                if (character.gameObject != null)
                {
                    UnityEngine.Object.Destroy(character.gameObject);
                }
            }
            catch (Exception cleanupEx)
            {
                DevLog("[PhantomWitch] [WARNING] 回滚失败的Boss实例时异常: " + cleanupEx.Message);
            }
        }

        /// <summary>
        /// 设置幽灵女巫Boss属性
        /// </summary>
        private void SetupPhantomWitchAttributes(CharacterMainControl character)
        {
            if (character == null || character.CharacterItem == null)
            {
                return;
            }

            try
            {
                // 设置血量
                Stat maxHealthStat = character.CharacterItem.GetStat("MaxHealth");
                if (maxHealthStat != null)
                {
                    maxHealthStat.BaseValue = PhantomWitchConfig.BaseHealth;
                }

                if (character.Health != null)
                {
                    character.Health.SetHealth(PhantomWitchConfig.BaseHealth);
                    character.Health.showHealthBar = true;
                }

                DevLog("[PhantomWitch] Boss属性设置完成");
            }
            catch (Exception e)
            {
                DevLog($"[PhantomWitch] [WARNING] 设置Boss属性失败: {e.Message}");
            }
        }

        /// <summary>
        /// 为幽灵女巫装备近战武器
        /// </summary>
        private void EquipPhantomWitchWeapon(CharacterMainControl character)
        {
            if (character == null || character.CharacterItem == null)
            {
                return;
            }

            try
            {
                Item weaponItem = CreatePhantomWitchWeaponInstance();
                if (weaponItem == null)
                {
                    DevLog("[PhantomWitch] [WARNING] 未能创建镰刀武器实例，保留基础预设当前武器");
                    return;
                }

                PreparePhantomWitchWeaponItem(weaponItem);

                RemoveWeaponFromSlot(character.PrimWeaponSlot(), "[PhantomWitch] 主武器");
                RemoveWeaponFromSlot(character.MeleeWeaponSlot(), "[PhantomWitch] 近战武器");

                Inventory inventory = character.CharacterItem.Inventory;
                if (inventory != null)
                {
                    inventory.AddItem(weaponItem);
                }

                bool equipped = false;
                Item pluggedOut = null;
                Slot primarySlot = character.PrimWeaponSlot();
                Slot meleeSlot = character.MeleeWeaponSlot();
                if (meleeSlot != null)
                {
                    meleeSlot.Plug(weaponItem, out pluggedOut);
                    equipped = meleeSlot.Content == weaponItem;
                }

                if (!equipped)
                {
                    try
                    {
                        equipped = character.CharacterItem.TryPlug(weaponItem, true, null, 0);
                    }
                    catch
                    {
                    }
                }

                if (pluggedOut != null && pluggedOut != weaponItem)
                {
                    UnityEngine.Object.Destroy(pluggedOut.gameObject);
                }

                if (equipped)
                {
                    if (primarySlot != null && primarySlot.Content != null && primarySlot.Content != weaponItem)
                    {
                        RemoveWeaponFromSlot(primarySlot, "[PhantomWitch] 主武器");
                    }

                    character.ChangeHoldItem(weaponItem);
                    RefreshEquipmentModels(character);
                    DevLog("[PhantomWitch] 已装备近战武器: " + weaponItem.name + " (TypeID=" + weaponItem.TypeID + ")");
                }
                else
                {
                    DevLog("[PhantomWitch] [WARNING] 镰刀武器实例创建成功但未能装备到角色槽位");
                }
            }
            catch (Exception e)
            {
                DevLog("[PhantomWitch] [WARNING] 装备近战武器失败: " + e.Message);
            }
        }

        private void PreparePhantomWitchWeaponItem(Item weaponItem)
        {
            if (weaponItem == null)
            {
                return;
            }

            try
            {
                if (weaponItem.TypeID == FenHuangHalberdIds.WeaponTypeId)
                {
                    FenHuangHalberdWeaponConfig.TryConfigure(weaponItem, "FenHuangHalberd");
                }
                else if (weaponItem.TypeID == PhantomWitchConfig.ReservedScytheTypeId)
                {
                    PhantomWitchScytheWeaponConfig.TryConfigure(weaponItem);
                }
            }
            catch (Exception e)
            {
                DevLog("[PhantomWitch] [WARNING] 准备镰刀物品失败: " + e.Message);
            }
        }

        private Item CreatePhantomWitchWeaponInstance()
        {
            Item reservedWeapon = TryInstantiateWeapon(PhantomWitchConfig.ReservedScytheTypeId);
            if (reservedWeapon != null)
            {
                DevLog("[PhantomWitch] 使用正式镰刀资源 TypeID=" + PhantomWitchConfig.ReservedScytheTypeId);
                return reservedWeapon;
            }

            Item placeholderWeapon = TryInstantiateWeapon(PhantomWitchConfig.PlaceholderScytheTypeId);
            if (placeholderWeapon != null)
            {
                DevLog("[PhantomWitch] 正式镰刀资源缺失，回退断界戟占位 TypeID=" + PhantomWitchConfig.PlaceholderScytheTypeId);
                return placeholderWeapon;
            }

            return null;
        }

        private Item TryInstantiateWeapon(int typeId)
        {
            try
            {
                if (ItemAssetsCollection.GetPrefab(typeId) == null)
                {
                    return null;
                }

                return ItemAssetsCollection.InstantiateSync(typeId);
            }
            catch (Exception e)
            {
                DevLog("[PhantomWitch] [WARNING] 实例化武器失败, TypeID=" + typeId + ", error=" + e.Message);
                return null;
            }
        }

        private void RemoveWeaponFromSlot(Slot slot, string slotLabel)
        {
            if (slot == null || slot.Content == null)
            {
                return;
            }

            try
            {
                Item unpluggedItem = slot.Unplug();
                if (unpluggedItem != null)
                {
                    DevLog(slotLabel + " 已移除: " + unpluggedItem.name + " (TypeID=" + unpluggedItem.TypeID + ")");
                    UnityEngine.Object.Destroy(unpluggedItem.gameObject);
                }
            }
            catch (Exception e)
            {
                DevLog(slotLabel + " 移除失败: " + e.Message);
            }
        }

        /// <summary>
        /// 查找幽灵女巫基础预设（精确匹配 Cname_Ghost）
        /// </summary>
        internal CharacterRandomPreset FindPhantomWitchBasePreset()
        {
            if (cachedPhantomWitchBasePreset != null)
            {
                return cachedPhantomWitchBasePreset;
            }

            // 只缓存有效结果。首次请求可能早于资源载入，缺失不能封死本场后续召唤。
            try
            {
                var allPresets = Resources.FindObjectsOfTypeAll<CharacterRandomPreset>();

                // 第一优先：精确匹配 Cname_Ghost（原版幽灵敌人）
                foreach (var preset in allPresets)
                {
                    if (preset == null) continue;
                    if (preset.nameKey == PhantomWitchConfig.BasePresetNameKey)
                    {
                        cachedPhantomWitchBasePreset = preset;
                        DevLog($"[PhantomWitch] 找到 Cname_Ghost 预设: {preset.name}, health={preset.health}");
                        return cachedPhantomWitchBasePreset;
                    }
                }

                // 回退：尝试 Cname_Boss_Red
                foreach (var preset in allPresets)
                {
                    if (preset == null) continue;
                    if (preset.nameKey == PhantomWitchConfig.FallbackPresetNameKey)
                    {
                        cachedPhantomWitchBasePreset = preset;
                        DevLog($"[PhantomWitch] [WARNING] Cname_Ghost 不可用，回退到: {preset.name}");
                        return cachedPhantomWitchBasePreset;
                    }
                }

                DevLog("[PhantomWitch] [WARNING] 未找到任何可用预设");
                return null;
            }
            catch (Exception e)
            {
                DevLog($"[PhantomWitch] [ERROR] 查找基础预设失败: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// 幽灵女巫死亡回调
        /// </summary>
        private void OnPhantomWitchDeath(CharacterMainControl deadWitch, DamageInfo damageInfo)
        {
            DevLog("[PhantomWitch] 幽灵女巫被击败");
            PhantomWitchDeathPresentation presentation;
            if (!phantomWitchDeathPresentations.TryGetValue(deadWitch, out presentation))
                presentation = PhantomWitchDeathPresentation.Standard;

            // 官方先派发实例 OnDeadEvent，再派发 Health.OnDead；下面会清掉运行时 preset。
            // 趁 owner 的身份仍有效先结算图鉴，后续全局回调由实例去重挡住。
            CodexKillCollector.OnKnownBossDead(deadWitch != null ? deadWitch.Health : null, damageInfo,
                presentation == PhantomWitchDeathPresentation.CampaignFinal
                    ? "BossRush_Campaign_FinalBoss_Name" : PhantomWitchConfig.BossNameKey);
            // 羽织「打倒幽灵女巫」的委托进度（手上没有这类委托时立即返回）。
            NpcQuestRuntimeModule.OnBossDead(deadWitch != null ? deadWitch.Health : null, damageInfo, NpcQuestBoss.PhantomWitch);
            if (presentation == PhantomWitchDeathPresentation.Standard)
            {
                ShowMessage(L10n.T(PhantomWitchConfig.DefeatedMessageCN, PhantomWitchConfig.DefeatedMessageEN));
                if (!ModeHRuntimeGates.IsModeHRunOwnerActive)
                {
                    BossSignatureTell.Say(deadWitch, L10n.T("……终于能歇会儿了。", "...Finally, some rest."));
                }
            }

            // 只停自己起播的那首，别掐掉同波次其他 Boss 的曲子
            BossRushAudioManager.Instance?.StopBossBGM(BossBgmKeys.PhantomWitch, deadWitch);
            if (presentation == PhantomWitchDeathPresentation.Standard)
                BossRushAudioManager.Instance?.PlayStinger(BossBgmEvents.BossVictory);

            if (deadWitch != null)
            {
                try
                {
                    PhantomWitchAssetManager.CreateDeathEffect(deadWitch.transform.position);
                }
                catch (Exception e)
                {
                    DevLog("[PhantomWitch] [WARNING] 死亡特效创建失败: " + e.Message);
                }
            }

            // 清理能力控制器
            PhantomWitchAbilityController abilities = null;
            if (phantomWitchInstances.TryGetValue(deadWitch, out abilities) && abilities != null)
            {
                abilities.OnBossDeath();
            }

            // 从实例字典中移除
            phantomWitchInstances.Remove(deadWitch);
            phantomWitchDeathPresentations.Remove(deadWitch);
            ClearBossRandomLootTracking(deadWitch);
            // **不要**在这里 FinalizeBossRushLootboxPathTracking：它会把噬魂挽歌、遗种蛋、
            // 词缀熔石、寒霜长矛四家 defer 的掉落全部 CancelPending，而消费点在
            // AddBossSpecialLootToLootboxCoroutine 里、排在 `while (inv.Loading)
            // yield WaitForSeconds(0.1f)` 之后。本回调是死亡帧同步执行的（官方
            // CharacterMainControl.OnDead 派发 BeforeCharacterSpawnLootOnDead 启动协程后
            // 才轮到 Mod 注册的这个监听器），新建奖励箱的 Inventory 正在 Loading 时
            // 协程必然跨帧，取消先到 —— 女巫的特殊掉落在标准 BossRush 路径上必丢。
            // 该收尾由协程自己的 try/finally（LootAndRewardsSpecialLoot 的 finally）
            // 与其余七个 Finalize 调用点负责，这里重复调只会抢跑。

            BossCleanupHelpers.DestroyRuntimePreset(
                deadWitch,
                PhantomWitchConfig.BossNameKey,
                "PhantomWitch_Preset",
                "[PhantomWitch]");
        }

        /// <summary>
        /// 通知Boss生成失败
        /// </summary>
        private void NotifyPhantomWitchSpawnFailed()
        {
            try
            {
                EnemyPresetInfo witchPreset = FindPhantomWitchPresetInfo();
                OnBossSpawnFailed(witchPreset);
            }
            catch (Exception e)
            {
                DevLog($"[PhantomWitch] [WARNING] NotifyPhantomWitchSpawnFailed异常: {e.Message}");
            }
        }

        /// <summary>
        /// 查找幽灵女巫预设信息
        /// </summary>
        private EnemyPresetInfo FindPhantomWitchPresetInfo()
        {
            return FindArenaEnemyPreset(PhantomWitchConfig.BossNameKey);
        }

        /// <summary>
        /// 检查是否是幽灵女巫预设
        /// </summary>
        internal bool IsPhantomWitchPreset(EnemyPresetInfo preset)
        {
            return ModBossPresetLookup.Matches(preset, PhantomWitchConfig.BossNameKey);
        }

        /// <summary>
        /// 注册幽灵女巫Boss到敌人预设列表
        /// </summary>
        internal void RegisterPhantomWitchPreset()
        {
            if (!HasArenaEnemyPresetCatalog) return;

            // 目录会随宿主 / 预设池重建，静态标志不能代表当前目录已登记。
            if (FindArenaEnemyPreset(PhantomWitchConfig.BossNameKey) != null)
            {
                phantomWitchRegistered = true;
                return;
            }

            // 添加幽灵女巫预设
            var witchPreset = new EnemyPresetInfo
            {
                name = PhantomWitchConfig.BossNameKey,
                displayName = L10n.T(PhantomWitchConfig.BossNameCN, PhantomWitchConfig.BossNameEN),
                team = (int)Teams.scav,
                baseHealth = PhantomWitchConfig.BaseHealth,
                baseDamage = 30f,
                healthMultiplier = 1f,
                damageMultiplier = PhantomWitchConfig.DamageMultiplier,
                expReward = 400
            };

            AddArenaEnemyPreset(witchPreset);
            phantomWitchRegistered = true;

            DevLog("[PhantomWitch] 幽灵女巫Boss已注册到敌人预设列表");
        }
    }
}
