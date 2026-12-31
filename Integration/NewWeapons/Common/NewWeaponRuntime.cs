// ============================================================================
// NewWeaponRuntime.cs - P0 五把新武器的运行时生命周期 owner
// ============================================================================
// 模块说明：
//   初始化、场景切换、装备加载后配置、宿主销毁清理，四段全在本文件。
//   宿主 ModBehaviour 只保留四个一行转发（NewWeaponBootstrap.cs）——AGENTS §4.15：
//   「新子系统的状态、异步任务和专属算法放在自己的 RuntimeModule、服务或对象里，
//     不新增承载这些职责的 partial class ModBehaviour；宿主只保留必要的生命周期分发」。
//   这样做的直接好处是 ModBehaviourPartialBudgetGuard 的行数预算回落，
//   以后新武器再扩，加的是本文件的行，不是宿主的行。
//
// 清理顺序是硬约束：
//   先退订全部静态事件（Health 伤害/死亡、手持变化、槽位变化），再清表现层与状态缓存。
//   顺序颠倒会出现「事件还挂着但缓存已空」的窗口。
// ============================================================================

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using ItemStatsSystem;

namespace BossRush
{
    /// <summary>P0 五把新武器的运行时 owner。全部方法幂等、自吞异常，不拖崩宿主。</summary>
    internal static class NewWeaponRuntime
    {
        /// <summary>等待主角就绪的轮询间隔。与宿主的 sharedWait05s 同步长，但不占宿主字段。</summary>
        private static readonly WaitForSeconds WaitHalfSecond = new WaitForSeconds(0.5f);

        /// <summary>等主角出现的最长时间（秒）。超时就放弃本次注册，下次进图再试。</summary>
        private const float PlayerWaitTimeoutSeconds = 15f;

        // 读档/快递恢复与锻造资格共用这份登记；物品工厂的 prefab 配置不能替代实例补配。
        internal static void RegisterRuntimeConfigs()
        {
            CustomItemRuntimeStateHelper.RegisterMeleeRuntimeConfiguredItem(
                NewWeaponIds.ViperDaggerTypeId,
                item => ViperDaggerWeaponConfig.TryConfigure(item, NewWeaponIds.ViperDaggerBaseName),
                "毒蛇匕首");
            CustomItemRuntimeStateHelper.RegisterMeleeRuntimeConfiguredItem(
                NewWeaponIds.FrostSpearTypeId,
                item => FrostSpearWeaponConfig.TryConfigure(item, NewWeaponIds.FrostSpearBaseName),
                "冰霜长矛");
            CustomItemRuntimeStateHelper.RegisterMeleeRuntimeConfiguredItem(
                NewWeaponIds.SummonStaffTypeId,
                item => SummonStaffWeaponConfig.TryConfigure(item, NewWeaponIds.SummonStaffBaseName),
                "召唤法杖");
            // 星阙没有模型：登记后手持补丁会给官方空代理补近战组件，再挂代码光棍
            CustomItemRuntimeStateHelper.RegisterMeleeRuntimeConfiguredItem(
                AstralStaffConfig.TypeId,
                item => AstralStaffWeaponConfig.TryConfigure(item),
                "星阙",
                null,
                AstralStaffWeaponConfig.PrepareRuntimeHoldAgentVisual);
            // 折月同样没有 bundle 模型：手持代理上挂烘好的剑
            CustomItemRuntimeStateHelper.RegisterMeleeRuntimeConfiguredItem(
                ZheyueConfig.TypeId,
                item => ZheyueWeaponConfig.TryConfigure(item),
                "折月",
                null,
                ZheyueHandVisual.Attach);
            // 岚使三把武器与望月：读档补配走同一份 Configure
            CustomItemRuntimeStateHelper.RegisterGunRuntimeConfiguredItem(BossRushItemIds.AnchorChainCannon, StormArmsConfig.Configure, "锚链炮");
            CustomItemRuntimeStateHelper.RegisterGunRuntimeConfiguredItem(BossRushItemIds.SpikeRepeater, StormArmsConfig.Configure, "道钉连弩");
            CustomItemRuntimeStateHelper.RegisterGunRuntimeConfiguredItem(BossRushItemIds.Moonwatcher, StormArmsConfig.Configure, "望月");
            CustomItemRuntimeStateHelper.RegisterMeleeRuntimeConfiguredItem(BossRushItemIds.Sailblade, StormArmsConfig.Configure, "帆刃");
            CustomItemRuntimeStateHelper.RegisterGunRuntimeConfiguredItem(BossRushItemIds.MyriadRoundAgain, MyriadEquipment.Configure, "绕梁");
            CustomItemRuntimeStateHelper.RegisterMeleeRuntimeConfiguredItem(BossRushItemIds.MyriadFinalBeat, MyriadEquipment.Configure, "定音槌");
            // 祝融喷火器：补配后按已装的弹重算每发股数（重铸只改别的属性，股数不在重铸池里）
            CustomItemRuntimeStateHelper.RegisterGunRuntimeConfiguredItem(
                ZhurongConfig.TypeId,
                item => ZhurongWeaponConfig.TryConfigure(item, ZhurongConfig.BaseName),
                "祝融喷火器",
                ZhurongWeaponConfig.RefreshAmmoProfileAfterRestore);
        }

        // ====================================================================
        // 初始化
        // ====================================================================

        /// <summary>
        /// 初始化新武器系统（由 ModBehaviour.InitializeNewWeaponSystems 转发）。
        /// </summary>
        internal static void Initialize()
        {
            try
            {
                // 0. 先挂手持/佩戴状态缓存：四个运行时的门控判据都读它，必须最先就绪
                NewWeaponEquipState.Subscribe();

                // 1. 订阅毒蛇匕首运行时事件
                ViperDaggerRuntime.Subscribe();

                // 2. 创建召唤法杖能力管理器
                if (SummonStaffManager.Instance == null)
                {
                    GameObject mgrObj = new GameObject("SummonStaffManager");
                    UnityEngine.Object.DontDestroyOnLoad(mgrObj);
                    mgrObj.AddComponent<SummonStaffManager>();
                    ModBehaviour.DevLog("[NewWeapons] 召唤法杖能力管理器已创建");
                }

                // 3. 订阅能量盾运行时事件
                EnergyShieldRuntime.Subscribe();

                // 4. 订阅雷电戒指运行时事件
                ThunderRingRuntime.Subscribe();
                EmptyMagazineMineRuntime.Subscribe();
                RollCallLedgerRuntime.Subscribe();
                ReloadMetronomeRuntime.Subscribe();
                PassTheBombRuntime.Subscribe();
                ResidualSunShieldRuntime.Subscribe();
                SilenceBellRuntime.Subscribe();
                ZhurongRuntime.Subscribe();

                // 5. 订阅冰霜长矛命中表现（减速仍由 ItemSetting_MeleeWeapon 的官方 Cold buff 提供，
                //    这里只负责在命中处点一圈霜环）
                FrostSpearRuntime.Subscribe();

                // 6. 星阙运行时（棍势豆 / 蓄势 / 重击）。没拿在手上时每帧 O(1) 早返
                AstralStaffController.EnsureCreated();
                ZheyueController.EnsureCreated();
                StormArmsController.EnsureCreated();

                ModBehaviour.DevLog("[NewWeapons] 系统初始化完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NewWeapons] 系统初始化失败: " + e.Message);
            }
        }

        // ====================================================================
        // 场景管理
        // ====================================================================

        /// <summary>
        /// 场景加载后设置新武器系统（由 ModBehaviour.SetupNewWeaponsForScene 转发）。
        /// </summary>
        internal static void SetupForScene(ModBehaviour owner, Scene scene)
        {
            try
            {
                // 装备状态缓存置脏：过图后官方会重建主角与 CharacterItem
                NewWeaponEquipState.MarkDirty();

                // 通知召唤法杖管理器场景已切换
                SummonStaffManager staffMgr = SummonStaffManager.Instance;
                if (staffMgr != null)
                {
                    staffMgr.OnSceneChanged();
                }

                // 延迟注册召唤法杖能力到玩家角色
                bool gameplay = ModBehaviour.IsGameplaySceneName(scene.name);
                if (owner != null && gameplay)
                {
                    owner.StartCoroutine(DelayedSetupSummonStaffAbility());
                }

                // 重置毒蛇匕首的叠毒状态（场景切换时敌人已不存在）
                ViperDaggerRuntime.ResetStaticCaches();

                // 重置能量盾状态
                EnergyShieldRuntime.ResetStaticCaches();

                // 重置雷电戒指状态
                ThunderRingRuntime.ResetStaticCaches();
                EmptyMagazineMineRuntime.ResetStaticCaches();
                // 无关卡的幕布只解绑旧装备。此时每次刷新装备都会经 Main 全场搜索。
                if (gameplay || SceneRuntimeGate.HasLevelManagerThrottled(scene.name))
                {
                    RollCallLedgerRuntime.SetupForScene();
                    PassTheBombRuntime.SetupForScene();
                    ResidualSunShieldRuntime.SetupForScene();
                    SilenceBellRuntime.SetupForScene();
                    ZhurongRuntime.SetupForScene();
                }
                else
                {
                    RollCallLedgerRuntime.ResetStaticCaches();
                    PassTheBombRuntime.ResetStaticCaches();
                    ResidualSunShieldRuntime.ResetStaticCaches();
                    SilenceBellRuntime.ResetStaticCaches();
                    ZhurongRuntime.SetupForScene(refresh: false);
                }
                ReloadMetronomeRuntime.ResetStaticCaches();

                // 重置冰霜长矛的命中特效去重表（键是上一张图敌人的 InstanceID，留着没意义）
                FrostSpearRuntime.ResetStaticCaches();

                // 星阙：过图后主角重建，豆数与蓄势清零
                AstralStaffController astral = AstralStaffController.Instance;
                if (astral != null) astral.OnSceneChanged();
                if (ZheyueController.Instance != null) ZheyueController.Instance.OnSceneChanged();
                if (StormArmsController.Instance != null) StormArmsController.Instance.OnSceneChanged();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NewWeapons] 场景设置失败: " + e.Message);
            }
        }

        /// <summary>
        /// 延迟设置召唤法杖能力：等主角出现再绑定，最长等 15 秒。
        /// </summary>
        private static IEnumerator DelayedSetupSummonStaffAbility()
        {
            float waitTime = 0f;
            while (CharacterMainControl.Main == null && waitTime < PlayerWaitTimeoutSeconds)
            {
                yield return WaitHalfSecond;
                waitTime += 0.5f;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                ModBehaviour.DevLog("[NewWeapons] 当前场景无玩家角色，跳过召唤法杖能力注册");
                yield break;
            }

            SummonStaffManager mgr = SummonStaffManager.Instance;
            if (mgr == null)
            {
                ModBehaviour.DevLog("[NewWeapons] 召唤法杖管理器不存在");
                yield break;
            }

            if (!mgr.IsAbilityEnabled)
            {
                mgr.RegisterAbility(player);
                ModBehaviour.DevLog("[NewWeapons] 召唤法杖能力已注册到玩家");
            }
            else if (mgr.TargetCharacter != player)
            {
                mgr.RebindToCharacter(player);
                ModBehaviour.DevLog("[NewWeapons] 召唤法杖能力已重新绑定到新玩家实例");
            }
        }

        // ====================================================================
        // 装备加载后配置
        // ====================================================================

        /// <summary>
        /// 在 LoadEquipmentContent 之后补一次配置（由 ModBehaviour.ConfigureNewWeaponsAfterLoad 转发）。
        /// 正常路径已由 ItemFactory 配置器覆盖（NewWeaponItemConfigurators），这里是兜底。
        /// </summary>
        internal static void ConfigureAfterLoad()
        {
            TryConfigureLoaded(NewWeaponIds.ViperDaggerTypeId, NewWeaponIds.ViperDaggerBaseName,
                ViperDaggerWeaponConfig.TryConfigure);
            TryConfigureLoaded(NewWeaponIds.SummonStaffTypeId, NewWeaponIds.SummonStaffBaseName,
                SummonStaffWeaponConfig.TryConfigure);
            TryConfigureLoaded(NewWeaponIds.EnergyShieldTypeId, NewWeaponIds.EnergyShieldBaseName,
                EnergyShieldWeaponConfig.TryConfigure);
            TryConfigureLoaded(NewWeaponIds.FrostSpearTypeId, NewWeaponIds.FrostSpearBaseName,
                FrostSpearWeaponConfig.TryConfigure);
            TryConfigureLoaded(NewWeaponIds.ThunderRingTypeId, NewWeaponIds.ThunderRingBaseName,
                ThunderRingWeaponConfig.TryConfigure);
            TryConfigureLoaded(BossRushItemIds.EmptyMagazineMine, EmptyMagazineMineConfig.BaseName,
                EmptyMagazineMineWeaponConfig.TryConfigure);
            TryConfigureLoaded(BossRushItemIds.RollCallLedger, RollCallLedgerConfig.BaseName,
                RollCallLedgerWeaponConfig.TryConfigure);
            TryConfigureLoaded(BossRushItemIds.ReloadMetronome, ReloadMetronomeConfig.BaseName,
                ReloadMetronomeWeaponConfig.TryConfigure);
            TryConfigureLoaded(BossRushItemIds.PassTheBomb, PassTheBombConfig.BaseName,
                PassTheBombWeaponConfig.TryConfigure);
            TryConfigureLoaded(BossRushItemIds.ResidualSunShield, ResidualSunShieldConfig.BaseName,
                ResidualSunShieldWeaponConfig.TryConfigure);
            TryConfigureLoaded(BossRushItemIds.SilenceBell, SilenceBellConfig.BaseName,
                SilenceBellWeaponConfig.TryConfigure);
            TryConfigureLoaded(ZhurongConfig.TypeId, ZhurongConfig.BaseName,
                ZhurongWeaponConfig.TryConfigure);
        }

        private static void TryConfigureLoaded(int typeId, string baseName, Func<Item, string, bool> configure)
        {
            try
            {
                Item item = ItemFactory.GetLoadedItem(typeId);
                if (item == null) return;
                configure(item, baseName);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NewWeapons] 配置新武器失败 (TypeID=" + typeId + "): " + e.Message);
            }
        }

        // ====================================================================
        // 清理
        // ====================================================================

        /// <summary>
        /// 宿主销毁清理（由 ModBehaviour.CleanupNewWeaponSystemsOnDestroy 转发）。
        /// 方法名里的 OnDestroy 是 StaticCacheLifecycleGuard 识别「清理路径」的判据，不要改名。
        /// </summary>
        internal static void CleanupOnDestroy()
        {
            try
            {
                // 1) 先退订全部静态事件
                NewWeaponEquipState.Unsubscribe();
                ViperDaggerRuntime.Unsubscribe();
                EnergyShieldRuntime.Unsubscribe();
                ThunderRingRuntime.Unsubscribe();
                EmptyMagazineMineRuntime.Unsubscribe();
                RollCallLedgerRuntime.Unsubscribe();
                ReloadMetronomeRuntime.Unsubscribe();
                PassTheBombRuntime.Unsubscribe();
                ResidualSunShieldRuntime.Unsubscribe();
                SilenceBellRuntime.Unsubscribe();
                ZhurongRuntime.Unsubscribe();
                ReloadMetronomeAssets.ResetStaticCaches();
                FrostSpearRuntime.Unsubscribe();
                AstralStaffController.DestroyInstance();
                ZheyueController.DestroyInstance();
                StormArmsController.DestroyInstance();

                // 2) 清理召唤法杖（先收场上的灵魂战士，再销毁管理器）
                SummonStaffAction.CleanupAllSummonedAllies();
                SummonStaffManager.CleanupStatic();

                // 3) 重置运行时与配置静态缓存
                NewWeaponEquipState.ResetStaticCaches();
                ViperDaggerRuntime.ResetStaticCaches();
                EnergyShieldRuntime.ResetStaticCaches();
                ThunderRingRuntime.ResetStaticCaches();
                FrostSpearRuntime.ResetStaticCaches();
                // 表现层：销毁电弧池、清空拖尾对象池、释放程序化精灵
                PassTheBombRuntime.ResetStaticCaches();
                ResidualSunShieldRuntime.ResetStaticCaches();
                ResidualSunShieldModel.ResetStaticCaches();
                SilenceBellRuntime.ResetStaticCaches();
                ZhurongRuntime.ResetStaticCaches();
                ZhurongPatches.ResetStaticCaches();
                ZhurongCombat.ResetStaticCaches();
                ZhurongWeaponConfig.ResetStaticCaches();
                ZhurongFlameProjectile.ResetStaticCaches();
                ZhurongFlameTextures.ResetStaticCaches();
                PassTheBombFx.ResetStaticCaches();
                NewWeaponFx.ResetStaticCaches();
                NewWeaponMeleeFx.ResetStaticCaches();
                // Boss 额外掉落的 pending 表
                NewWeaponBossDropHandler.ResetStaticCaches();
                ViperDaggerWeaponConfig.ResetStaticCaches();
                SummonStaffWeaponConfig.ResetStaticCaches();
                EnergyShieldWeaponConfig.ResetStaticCaches();
                FrostSpearWeaponConfig.ResetStaticCaches();
                ThunderRingWeaponConfig.ResetStaticCaches();
                AstralStaffController.ResetStaticCaches();
                AstralStaffWeaponConfig.ResetStaticCaches();
                ZheyueController.ResetStaticCaches();
                ZheyueCombat.ResetStaticCaches();
                ZheyueSound.ResetStaticCaches();
                ZheyueTextures.ResetStaticCaches();
                StormArmsController.ResetStaticCaches();
                AstralStaffAttackPatch.ResetStaticCaches();
                AstralStaffSound.ResetStaticCaches();
                AstralStaffFx.ResetScopedRoot();

                ModBehaviour.DevLog("[NewWeapons] 系统清理完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NewWeapons] 系统清理失败: " + e.Message);
            }
        }
    }
}
