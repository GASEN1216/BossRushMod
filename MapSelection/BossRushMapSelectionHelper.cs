// ============================================================================
// BossRushMapSelectionHelper.cs - 地图选择 UI 集成
// ============================================================================
// 模块说明：
//   管理 BossRush 与官方 MapSelectionView 的集成，包括：
//   - 创建 BossRush 传送费用（Cost）
//   - 打开带有 BossRush 条目的地图选择 UI
//   - 动态注入 BossRush 目的地条目
//   
// 主要功能：
//   - CreateBossRushCost: 创建 1 张船票的费用配置
//   - ShowBossRushMapSelection: 打开地图选择 UI
//   - InjectBossRushEntry: 注入 BossRush 目的地条目
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Duckov.Economy;
using Duckov.UI;
using Duckov.Scenes;
using TMPro;

namespace BossRush
{
    /// <summary>
    /// 切图前冻结的显式入场意图类别（设计提案 §17.1）。
    /// 原先只有一个 Mode G 布尔，这里收敛为命名枚举；
    /// 既有 Mode G 布尔 overload 与查询保留为兼容 wrapper。
    /// </summary>
    public enum BossRushPendingEntryKind
    {
        /// <summary>无显式意图（旧模式按既有顺序自动判定）。</summary>
        None = 0,
        /// <summary>宿命回响显式意图。</summary>
        ModeG = 1,
        /// <summary>百战留痕：黑市鸭王杯显式意图。</summary>
        ModeH = 2
    }

    /// <summary>
    /// BossRush 地图选择 UI 辅助类
    /// 注：地图配置已统一到 BossRushMapConfig，此类仅负责 UI 交互
    /// </summary>
    public static partial class BossRushMapSelectionHelper
    {
        private enum BossRushEntryFlowSource
        {
            None,
            MapSelectionUi,
            DirectTeleport
        }

        // BossRush 竞技场场景 ID（保留兼容性，从配置系统获取第一个地图）
        public static string BossRushSceneID
        {
            get
            {
                BossRushMapConfig[] configs = ModBehaviour.GetAllMapConfigs();
                if (configs != null && configs.Length > 0)
                {
                    return configs[0].sceneID;
                }
                return "Level_DemoChallenge_Main";
            }
        }
        
        // BossRush 落点编号（使用默认起点）
        public const int BossRushBeaconIndex = 0;
        
        /// <summary>
        /// 获取当前待处理地图的目标子场景名称（使用统一配置系统）
        /// </summary>
        public static string GetPendingTargetSubSceneName()
        {
            BossRushMapConfig[] configs = ModBehaviour.GetAllMapConfigs();
            if (pendingMapEntryIndex >= 0 && configs != null && pendingMapEntryIndex < configs.Length)
            {
                // 返回运行时场景名（子场景名）
                return configs[pendingMapEntryIndex].sceneName;
            }
            return null;
        }
        
        /// <summary>
        /// 获取当前待处理地图的主场景名称（用于判断是否需要保持传送标记）
        /// </summary>
        public static string GetPendingMainSceneName()
        {
            BossRushMapConfig[] configs = ModBehaviour.GetAllMapConfigs();
            if (pendingMapEntryIndex >= 0 && configs != null && pendingMapEntryIndex < configs.Length)
            {
                return configs[pendingMapEntryIndex].sceneID;
            }
            return null;
        }
        
        /// <summary>入场只由选中的目标消费，不能被同批加载的另一个竞技场抢先接管。</summary>
        internal static bool IsPendingTargetScene(string sceneName)
        {
            string target = GetPendingTargetSubSceneName();
            return !string.IsNullOrEmpty(target)
                && string.Equals(sceneName, target, StringComparison.Ordinal);
        }

        /// <summary>
        /// 其他 Mod 用 bundle 附加加载资源时，不应当作 BossRush 离场。
        /// 只在入场/竞技场期间过滤非活动、非内置、没有关卡 owner 的附加场景；
        /// 菜单、基地、明确目标和含 LevelManager/MultiSceneCore 的真正关卡照常分发。
        /// 不缓存第三方 Scene，不扫描全局对象；只有候选资源 scene 才检查自己的根节点。
        /// </summary>
        internal static bool ShouldIgnoreAuxiliarySceneLoad(
            UnityEngine.SceneManagement.Scene scene,
            UnityEngine.SceneManagement.LoadSceneMode mode, bool hasArenaEntryOrRun)
        {
#if BOSSRUSH_DEV
            // 仅限本次借用的资源场景，在宿主重置装备与本局状态之前拦截。
            if (mode == UnityEngine.SceneManagement.LoadSceneMode.Additive && SceneRuntimeGate.IsModResourceScene(scene))
                return true;
#endif
            if (!hasArenaEntryOrRun || mode != UnityEngine.SceneManagement.LoadSceneMode.Additive
                || !scene.IsValid() || scene.buildIndex >= 0
                || scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()
                || SceneRuntimeGate.IsBaseHubSceneName(scene.name) || !SceneRuntimeGate.IsGameplaySceneName(scene.name)
                || BossRushMapSelectionHelper.IsPendingTargetScene(scene.name)
                || string.Equals(scene.name, BossRushMapSelectionHelper.GetPendingMainSceneName(), StringComparison.Ordinal))
                return false;

            try
            {
                var registeredScenes = SceneInfoCollection.Entries;
                if (registeredScenes == null) return false;
                foreach (var info in registeredScenes)
                {
                    if (info != null && info.SceneReference != null
                        && string.Equals(info.SceneReference.Name, scene.name, StringComparison.Ordinal))
                        return false;
                }
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.GetComponentInChildren<LevelManager>(true) != null
                        || root.GetComponentInChildren<MultiSceneCore>(true) != null)
                        return false;
                }
                return true;
            }
            catch { return false; }
        }

        // 当前选中的地图条目索引（用于传送后处理）
        private static int pendingMapEntryIndex = -1;
        private static bool pendingInitialSpawn;

        internal static void CaptureInitialSpawnSelection(int index)
        {
            pendingInitialSpawn = false;
            var configs = ModBehaviour.GetAllMapConfigs();
            var mod = ModBehaviour.Instance;
            if (pendingEntryFlowSource == BossRushEntryFlowSource.MapSelectionUi
                && configs != null && index >= 0 && index < configs.Length && mod != null && HasEnoughTickets())
                pendingInitialSpawn = mod.UsesBossRushInitialSpawn(configs[index]);
        }

        internal static void ConfirmInitialSpawnSelection(bool confirmed)
        {
            CaptureInitialSpawnSelection(confirmed ? pendingMapEntryIndex : -1);
        }

        internal static BossRushMapConfig TakeInitialSpawnSelection()
        {
            bool requested = pendingInitialSpawn;
            pendingInitialSpawn = false;
            var configs = ModBehaviour.GetAllMapConfigs();
            return requested && configs != null && pendingMapEntryIndex >= 0
                && pendingMapEntryIndex < configs.Length ? configs[pendingMapEntryIndex] : null;
        }

        internal static void CancelUnstartedMapSelection()
        {
            // 联机房主已开出的出发投票不随关地图撤销；投票结束后由 WatchMapSelectionViewClose 补做这里的清理。
            if (BossRushCoopMapPaymentCompatibility.OnMapClosed()) return;
            if (SceneLoader.IsSceneLoading || pendingPrepaidTicketForCurrentEntry
                || pendingEntryFlowSource != BossRushEntryFlowSource.MapSelectionUi) return;
            ClearPendingMapEntry();
            ClearPendingEntryFlowState();
            SetBossRushArenaPlanned(false);
        }

        // 地图选择 UI 流程与“船票已被 UI 扣除”的跨场景状态
        private static BossRushEntryFlowSource pendingEntryFlowSource = BossRushEntryFlowSource.None;
        private static bool pendingPrepaidTicketForCurrentEntry = false;
        private static BossRushPendingEntryKind pendingEntryKind = BossRushPendingEntryKind.None;

        // Mode H 切图前冻结的目标场景对与单调递增 generation（设计提案 §17.1）。
        // 只有同时匹配 sceneName/sceneID 的 scene callback 能消费本次 intent；
        // Loading、Menu、主场景过渡和 additive scene 只能忽略，不得再次递增或启动 H。
        private static string pendingModeHTargetSceneName = null;
        private static string pendingModeHTargetSceneId = null;
        private static int pendingModeHSceneGeneration = 0;
        private static int modeHSceneGenerationCounter = 0;
        // Cost 是值类型，但官方 LoadTask 保留同一个 items 数组；只认选中条目这笔付款。
        private static Cost.ItemEntry[] pendingModeHCostItems;
        private static int pendingModeHSlot = -1;
        
        // 是否已初始化 - 保留用于未来扩展
        #pragma warning disable CS0414
        private static bool initialized = false;
        #pragma warning restore CS0414
        
        // 动态创建的 BossRush 条目 GameObject 列表
        private static List<GameObject> bossRushEntryObjects = new List<GameObject>();
        
        // 保留兼容性的单个条目引用
        private static GameObject bossRushEntryObject = null;
        
        /// <summary>
        /// 获取 BossRush 船票的 TypeID
        /// </summary>
        public static int GetBossRushTicketTypeId()
        {
            // 船票注册状态由 Integration 模块持有，读取当前实际注册的 ID。
            try
            {
                int typeId = IntegrationRuntimeModule.BossRushTicketTypeId;
                return typeId > 0 ? typeId : BossRushItemIds.BossRushTicket;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] GetBossRushTicketTypeId 失败: " + e.Message);
            }
            return BossRushItemIds.BossRushTicket;
        }
        
        /// <summary>
        /// 创建 BossRush 传送费用（1 张船票）
        /// </summary>
        public static Cost CreateBossRushCost()
        {
            int ticketTypeId = GetBossRushTicketTypeId();
            
            // 创建 Cost 结构体：0 金钱 + 1 张船票
            // 使用 C# 5 兼容的语法
            Cost cost = new Cost();
            cost.money = 0L;
            cost.items = new Cost.ItemEntry[1];
            cost.items[0].id = ticketTypeId;
            cost.items[0].amount = 1L;
            
            return cost;
        }
        
        /// <summary>
        /// 检查玩家是否有足够的船票
        /// </summary>
        public static bool HasEnoughTickets()
        {
            Cost cost = CreateBossRushCost();
            return cost.Enough;
        }

        /// <summary>
        /// 标记本次 BossRush 启动来自地图选择 UI。
        /// 仅在实际进入目标地图后，才会把船票视为“已由 UI 预扣”。
        /// </summary>
        public static void MarkEntryFlowFromMapSelectionUi()
        {
            MarkEntryFlowFromMapSelectionUi(false);
        }

        public static void MarkEntryFlowFromMapSelectionUi(bool modeGEntryIntent)
        {
            MarkEntryFlowFromMapSelectionUi(modeGEntryIntent
                ? BossRushPendingEntryKind.ModeG
                : BossRushPendingEntryKind.None);
        }

        /// <summary>标记本次启动来自地图选择 UI，并冻结显式入场意图类别。</summary>
        public static void MarkEntryFlowFromMapSelectionUi(BossRushPendingEntryKind kind)
        {
            FreezeEntryAssetLease();
            pendingInitialSpawn = false;
            pendingEntryFlowSource = BossRushEntryFlowSource.MapSelectionUi;
            pendingPrepaidTicketForCurrentEntry = false;
            pendingEntryKind = kind;
            pendingModeHCostItems = null;
        }

        /// <summary>
        /// 标记本次 BossRush 启动来自直接传送路径（不走地图选择扣票）。
        /// </summary>
        public static void MarkEntryFlowFromDirectTeleport()
        {
            MarkEntryFlowFromDirectTeleport(false);
        }

        public static void MarkEntryFlowFromDirectTeleport(bool modeGEntryIntent)
        {
            MarkEntryFlowFromDirectTeleport(modeGEntryIntent
                ? BossRushPendingEntryKind.ModeG
                : BossRushPendingEntryKind.None);
        }

        /// <summary>标记本次启动来自直接传送路径，并冻结显式入场意图类别。</summary>
        public static void MarkEntryFlowFromDirectTeleport(BossRushPendingEntryKind kind)
        {
            FreezeEntryAssetLease();
            pendingInitialSpawn = false;
            pendingEntryFlowSource = BossRushEntryFlowSource.DirectTeleport;
            pendingPrepaidTicketForCurrentEntry = false;
            pendingEntryKind = kind;
        }

        /// <summary>
        /// 目标 BossRush 场景已开始加载。
        /// 旧模式沿用地图 UI 预扣判定；Mode H 只消费已登记的实际付款回执。
        /// </summary>
        public static void MarkTargetSceneLoadStarted()
        {
            if (!IsPendingEntryAssetCurrent()) return;
            if (pendingEntryKind == BossRushPendingEntryKind.ModeH || BossRushCoop.IsConnected) return;
            pendingPrepaidTicketForCurrentEntry =
                pendingEntryFlowSource == BossRushEntryFlowSource.MapSelectionUi;
        }

        internal static bool HasCoopOwnedMapTarget(string sceneId, int? beaconIndex = null)
        {
            foreach (GameObject obj in bossRushEntryObjects)
            {
                if (obj == null || !obj.activeInHierarchy) continue;
                var entry = obj.GetComponent<MapSelectionEntry>();
                if (entry != null && entry.SceneID == sceneId && (!beaconIndex.HasValue || entry.BeaconIndex == beaconIndex.Value)
                    && obj.GetComponent<BossRushMapEntryClickHandler>() != null) return true;
            }
            return false;
        }

        internal static void CaptureModeHPayment(Cost cost)
        {
            if (pendingEntryKind != BossRushPendingEntryKind.ModeH || pendingPrepaidTicketForCurrentEntry
                || pendingModeHSceneGeneration <= 0 || pendingModeHSlot != Saves.SavesSystem.CurrentSlot) return;
            pendingModeHCostItems = cost.items;
        }

        /// <summary>
        /// 官方地图界面的付款回执（EconomyManager.OnCostPaid）。鸭王杯在这一刻就登记「已付票」：
        /// 官方加载器拒绝加载时不会有任何目标场景回调，晚到目标场景才登记会让这张票无据可退。
        /// 只认地图界面流程中、鸭王杯意图下、恰好一张船票且不收钱的那笔付款。
        /// </summary>
        internal static void NotePaidCost(Cost cost)
        {
            if (BossRushCoop.IsConnected && !BossRushCoopMapPaymentCompatibility.PublishingReceipt) return;
            if (pendingEntryKind != BossRushPendingEntryKind.ModeH
                || pendingEntryFlowSource != BossRushEntryFlowSource.MapSelectionUi
                || pendingPrepaidTicketForCurrentEntry) return;
            if (pendingModeHSceneGeneration <= 0 || pendingModeHSlot != Saves.SavesSystem.CurrentSlot
                || pendingModeHCostItems == null || !ReferenceEquals(cost.items, pendingModeHCostItems)) return;
            if (cost.money != 0L || cost.items == null || cost.items.Length != 1) return;
            if (cost.items[0].id != GetBossRushTicketTypeId() || cost.items[0].amount != 1L) return;
            pendingPrepaidTicketForCurrentEntry = true;
        }

        /// <summary>
        /// 规划中的入场落到了意外场景：鸭王杯先按真实结果退票并告诉玩家，再清状态；其余模式维持原样。
        /// </summary>
        internal static void ClearPendingEntryFlowStateAfterUnexpectedScene(ModBehaviour owner)
        {
            if (pendingEntryKind == BossRushPendingEntryKind.ModeH)
            {
                ModeHEntry.AbortAndRefund(owner, "unexpected_scene", false, outcome =>
                {
                    if (owner != null && outcome != ModeHRefundOutcome.NotPaid)
                        owner.ShowMessage(L10n.T(ModeHConfig.LocalizationKeyPrefix + (outcome == ModeHRefundOutcome.Refunded
                            ? "Unavailable_TicketRefunded" : "Unavailable_TicketRefundOwed")));
                });
            }
            ClearPendingEntryFlowState();
        }

        /// <summary>
        /// 当前这次 BossRush 入场，船票是否已在地图选择 UI 中预扣。
        /// </summary>
        public static bool HasPendingPrepaidTicket()
        {
            return IsPendingEntryAssetCurrent() && pendingPrepaidTicketForCurrentEntry && (pendingEntryKind != BossRushPendingEntryKind.ModeH
                || pendingModeHSlot == Saves.SavesSystem.CurrentSlot);
        }

        /// <summary>
        /// 有一次 BossRush 入场流程（地图选择 UI 或直接传送）还没走完：每条入场与设置路径结束时都会 ClearPendingEntryFlowState。
        /// 只读，给需要在关卡初始化那一刻就判断「这是不是 BossRush 入场」的系统用（百兽志：自定义落点进图时竞技场标志要等设置协程才立起来）。
        /// </summary>
        internal static bool HasPendingEntryFlow
        {
            get { return pendingEntryFlowSource != BossRushEntryFlowSource.None; }
        }

        public static bool HasPendingModeGEntryIntent()
        {
            return IsPendingEntryAssetCurrent() && pendingEntryKind == BossRushPendingEntryKind.ModeG;
        }

        /// <summary>当前冻结的显式入场意图类别。</summary>
        public static BossRushPendingEntryKind GetPendingEntryKind()
        {
            return pendingEntryKind;
        }

        /// <summary>是否存在显式 Mode H 入场意图。</summary>
        public static bool HasPendingModeHEntryIntent()
        {
            return pendingEntryKind == BossRushPendingEntryKind.ModeH;
        }

        /// <summary>
        /// 冻结一次 Mode H 入场意图：类别 + 目标 sceneName/sceneID + 单调递增 generation。
        /// generation 每次创建 intent 只递增一次；返回本次 generation。
        /// </summary>
        public static int FreezeModeHEntryIntent(string targetSceneName, string targetSceneId)
        {
            FreezeEntryAssetLease();
            pendingEntryKind = BossRushPendingEntryKind.ModeH;
            pendingModeHTargetSceneName = targetSceneName;
            pendingModeHTargetSceneId = targetSceneId;
            pendingModeHSlot = Saves.SavesSystem.CurrentSlot;
            pendingModeHCostItems = null;
            pendingPrepaidTicketForCurrentEntry = false;
            modeHSceneGenerationCounter++;
            pendingModeHSceneGeneration = modeHSceneGenerationCounter;
            return pendingModeHSceneGeneration;
        }

        /// <summary>
        /// 场景回调侧消费判定：只有同时匹配目标 sceneName/sceneID 的场景才算命中；
        /// 其余场景一律忽略，不得再次递增 generation 或启动 Mode H。
        /// </summary>
        public static bool TryMatchModeHSceneIntent(
            string sceneName, string sceneId, out int sceneGeneration)
        {
            sceneGeneration = 0;
            if (pendingEntryKind != BossRushPendingEntryKind.ModeH) return false;
            if (pendingModeHSlot != Saves.SavesSystem.CurrentSlot) return false;
            if (string.IsNullOrEmpty(pendingModeHTargetSceneName)) return false;
            if (!string.Equals(sceneName, pendingModeHTargetSceneName, StringComparison.Ordinal))
            {
                return false;
            }
            if (!string.IsNullOrEmpty(pendingModeHTargetSceneId)
                && !string.IsNullOrEmpty(sceneId)
                && !string.Equals(sceneId, pendingModeHTargetSceneId, StringComparison.Ordinal))
            {
                return false;
            }
            sceneGeneration = pendingModeHSceneGeneration;
            return true;
        }

        /// <summary>当前冻结的 Mode H 目标场景名（诊断与审计用）。</summary>
        public static string GetPendingModeHTargetSceneName()
        {
            return pendingModeHTargetSceneName;
        }

        /// <summary>当前冻结的 Mode H scene generation。</summary>
        public static int GetPendingModeHSceneGeneration()
        {
            return pendingModeHSceneGeneration;
        }

        /// <summary>
        /// 取走本次入场预扣的船票标记：有就清掉并返回 true。只动这一个标记，入场失败要退票时用，同一张票不会退两次。
        /// </summary>
        internal static bool TakePendingPrepaidTicket()
        {
            if (!HasPendingPrepaidTicket()) return false;
            pendingPrepaidTicketForCurrentEntry = false;
            return true;
        }

        /// <summary>
        /// 清理当前 BossRush 入场的预扣票状态，避免串到下一次。
        /// </summary>
        public static void ClearPendingEntryFlowState()
        {
            DeferWrongAssetPrepaidTicket();
            bool wasModeH = pendingEntryKind == BossRushPendingEntryKind.ModeH;
            pendingInitialSpawn = false;
            pendingEntryFlowSource = BossRushEntryFlowSource.None;
            pendingPrepaidTicketForCurrentEntry = false;
            pendingEntryKind = BossRushPendingEntryKind.None;
            pendingModeHTargetSceneName = null;
            pendingModeHTargetSceneId = null;
            pendingModeHSceneGeneration = 0;
            pendingModeHCostItems = null;
            pendingModeHSlot = -1;
            if (wasModeH)
            {
                ClearPendingMapEntry();
                SetBossRushArenaPlanned(false);
            }
        }
        
        /// <summary>
        /// 打开带有 BossRush 条目的地图选择 UI
        /// </summary>
        public static void ShowBossRushMapSelection()
        {
            ShowBossRushMapSelection(false);
        }

        public static void ShowBossRushMapSelection(bool modeGEntryIntent)
        {
            ShowBossRushMapSelection(modeGEntryIntent
                ? BossRushPendingEntryKind.ModeG
                : BossRushPendingEntryKind.None);
        }

        /// <summary>
        /// 打开地图选择 UI 并冻结显式入场意图类别。
        /// Mode H 复用同一张 BossRush 船票的预扣、取消与退款语义（设计提案 §17.1）。
        /// </summary>
        public static void ShowBossRushMapSelection(BossRushPendingEntryKind kind)
        {
            if (!BossRushCoopMapPaymentCompatibility.CanOpenMapSelection())
            {
                BossRushCoopMapPaymentCompatibility.ExplainBlockedOpen();
                return;
            }
            try
            {
                MarkEntryFlowFromMapSelectionUi(kind);

                // 设置 BossRush 传送标记，确保场景加载后触发 BossRush 设置逻辑
                SetBossRushArenaPlanned(true);
                
                // 获取 MapSelectionView 实例
                MapSelectionView mapView = MapSelectionView.Instance;
                if (mapView == null)
                {
                    ModBehaviour.DevLog("[BossRush] MapSelectionView.Instance 为 null，无法打开地图选择 UI");
                    // 回退到直接传送
                    FallbackToDirectTeleport();
                    return;
                }
                
                // 注入 BossRush 条目
                bool injected = InjectBossRushEntry(mapView);
                if (!injected)
                {
                    ModBehaviour.DevLog("[BossRush] 无法注入 BossRush 条目，回退到直接传送");
                    FallbackToDirectTeleport();
                    return;
                }
                
                // 打开地图选择 UI
                mapView.Open(null);
                
                // Open() 后验证条目状态
                ModBehaviour.DevLog("[BossRush] Open() 后验证条目状态:");
                MapSelectionEntry[] entriesAfterOpen = mapView.GetComponentsInChildren<MapSelectionEntry>(true);
                foreach (MapSelectionEntry e in entriesAfterOpen)
                {
                    bool isActive = e.gameObject.activeInHierarchy;
                    bool selfActive = e.gameObject.activeSelf;
                    ModBehaviour.DevLog("[BossRush] 条目: " + e.gameObject.name + ", sceneID=" + e.SceneID + ", activeInHierarchy=" + isActive + ", activeSelf=" + selfActive);
                }
                
                // 启动协程监控 UI 关闭，以便恢复隐藏的条目
                ModBehaviour mod = ModBehaviour.Instance;
                if (mod != null)
                {
                    mod.StartCoroutine(WatchMapSelectionViewClose(mapView));
                    
                    // 关键：延迟几帧后再次设置显示名称，防止被 UI 系统的 Refresh() 覆盖
                    mod.StartCoroutine(DelayedRefreshDisplayNames());
                }
                
                ModBehaviour.DevLog("[BossRush] 已打开 MapSelectionView，等待玩家选择");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] ShowBossRushMapSelection 失败: " + e.Message);
                FallbackToDirectTeleport();
            }
        }
        
        /// <summary>
        /// 监控 MapSelectionView 关闭，关闭后恢复隐藏的条目
        /// 不再覆盖名称，让它显示场景原本的地名
        /// </summary>
        private static System.Collections.IEnumerator WatchMapSelectionViewClose(MapSelectionView mapView)
        {
            // 等待 UI 关闭（检测 gameObject 是否激活）
            while (mapView != null && mapView.gameObject.activeInHierarchy)
            {
                yield return null;
            }

            // 联机房主关了地图、全员准备投票还在：条目留到投票结束（出发前付款要核对选中的条目），
            // 之后再恢复条目，并补做关地图时让过的取消清理（已出发则那边自己早返）。
            bool heldVote = false;
            while (BossRushCoopMapPaymentCompatibility.HoldsMapVote())
            {
                heldVote = true;
                yield return null;
            }

            // UI 已关闭，恢复隐藏的条目
            RestoreHiddenEntries();
            if (heldVote) CancelUnstartedMapSelection();
            ModBehaviour.DevLog("[BossRush] MapSelectionView 已关闭，已恢复隐藏的条目");
        }
        
        /// <summary>
        /// 延迟后刷新所有 BossRush 条目的显示名称（防止被 UI 系统的 Refresh() 覆盖）。
        /// 三连刷实现已抽到 MapSelectionEntryInjectionHelper.DelayedRefreshDisplayNames。
        /// </summary>
        private static System.Collections.IEnumerator DelayedRefreshDisplayNames()
        {
            return MapSelectionEntryInjectionHelper.DelayedRefreshDisplayNames(
                () => RefreshAllEntryDisplayNames("延迟刷新"));
        }
        
        /// <summary>
        /// 刷新所有 BossRush 条目的显示名称
        /// </summary>
        private static void RefreshAllEntryDisplayNames(string debugTag)
        {
            // 获取地图配置
            BossRushMapConfig[] mapConfigs = ModBehaviour.GetAllMapConfigs();
            if (mapConfigs == null || bossRushEntryObjects == null)
            {
                return;
            }
            
            // 刷新所有条目的显示名称
            for (int i = 0; i < bossRushEntryObjects.Count && i < mapConfigs.Length; i++)
            {
                GameObject entryObj = bossRushEntryObjects[i];
                if (entryObj == null) continue;

                BossRushMapEntryClickHandler clickHandler =
                    entryObj.GetComponent<BossRushMapEntryClickHandler>();
                int configIndex = clickHandler != null ? clickHandler.entryIndex : i;
                if (configIndex < 0 || configIndex >= mapConfigs.Length) continue;
                BossRushMapConfig mapConfig = mapConfigs[configIndex];
                string displayName = GetBossRushEntryDisplayName(mapConfig);
                MapSelectionEntryInjectionHelper.SetEntryDisplayNameDirect(entryObj, displayName);
                ModBehaviour.DevLog("[BossRush] 延迟刷新显示名称(" + debugTag + "): "
                    + displayName + " (index=" + configIndex + ")");
            }
        }

        
        // 存储被隐藏的原有条目，以便恢复
        private static List<GameObject> hiddenEntries = new List<GameObject>();
        
        /// <summary>
        /// 获取待处理的自定义传送位置（场景加载后使用，使用统一配置系统）
        /// </summary>
        public static Vector3? GetPendingCustomPosition()
        {
            BossRushMapConfig[] configs = ModBehaviour.GetAllMapConfigs();
            if (pendingMapEntryIndex >= 0 && configs != null && pendingMapEntryIndex < configs.Length)
            {
                return configs[pendingMapEntryIndex].customSpawnPos;
            }
            return null;
        }
        
        /// <summary>
        /// 清除待处理的地图条目索引
        /// </summary>
        public static void ClearPendingMapEntry()
        {
            pendingInitialSpawn = false;
            pendingMapEntryIndex = -1;
        }
        
        /// <summary>
        /// 注入 BossRush 目的地条目到 MapSelectionView（支持多个地图）
        /// 自适应原版 UI 的列容器结构，按 sceneID 匹配模板
        /// </summary>
        private static bool InjectBossRushEntry(MapSelectionView mapView)
        {
            try
            {
                BossRushMapConfig[] allMapConfigs = ModBehaviour.GetAllMapConfigs();
                BossRushMapConfig[] mapConfigs = BuildSelectableMapConfigs(allMapConfigs);
                if (mapConfigs == null || mapConfigs.Length == 0)
                {
                    ModBehaviour.DevLog("[BossRush] 没有可用的地图配置");
                    return false;
                }

                MapSelectionEntryInjectionHelper.RestoreHiddenEntries(hiddenEntries);
                MapSelectionEntryInjectionHelper.DestroyCreatedEntries(bossRushEntryObjects);
                bossRushEntryObject = null;

                MapSelectionEntryInjectionHelper.TemplateContext context;
                int createdCount = MapSelectionEntryInjectionHelper.InjectEntries(
                    mapView,
                    "BossRush_MapSelectionEntry_",
                    bossRushEntryObjects,
                    hiddenEntries,
                    mapConfigs,
                    ConfigureBossRushEntryWithMapConfig,
                    GetBossRushEntryDisplayName,
                    SetupBossRushCostDisplay,
                    OnBossRushEntryCreated,
                    out context);

                bossRushEntryObject = bossRushEntryObjects.Count > 0 ? bossRushEntryObjects[0] : null;

                if (context != null)
                {
                    ModBehaviour.DevLog("[BossRush] 发现 " + context.ColumnOrder.Count + " 个列容器，共 " + context.TemplateCandidates.Count + " 个原版条目");
                    for (int i = 0; i < context.ColumnOrder.Count; i++)
                    {
                        Transform column = context.ColumnOrder[i];
                        List<MapSelectionEntry> entries = context.ColumnGroups.ContainsKey(column)
                            ? context.ColumnGroups[column]
                            : null;
                        ModBehaviour.DevLog("[BossRush] 列容器[" + i + "]: " + column.name + ", 条目数: " + (entries != null ? entries.Count : 0));
                    }
                }

                ModBehaviour.DevLog("[BossRush] 成功注入 " + createdCount + " 个 BossRush 条目，已隐藏 " + hiddenEntries.Count + " 个原有条目");
                return createdCount > 0;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] InjectBossRushEntry 失败: " + e.Message + "\n" + e.StackTrace);
                return false;
            }
        }
        
        /// <summary>
        /// 配置 BossRush 条目的字段（使用统一的 BossRushMapConfig 配置）
        /// </summary>
        private static void ConfigureBossRushEntryWithMapConfig(MapSelectionEntry entry, BossRushMapConfig mapConfig, int entryIndex)
        {
            try
            {
                MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "sceneID", mapConfig.sceneID);
                MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "beaconIndex", mapConfig.beaconIndex);
                Cost bossRushCost = CreateBossRushCost();
                MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "cost", bossRushCost);
                
                MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "conditions", null);
                
                BossRushMapEntryClickHandler clickHandler = entry.gameObject.GetComponent<BossRushMapEntryClickHandler>();
                if (clickHandler == null)
                {
                    clickHandler = entry.gameObject.AddComponent<BossRushMapEntryClickHandler>();
                }
                clickHandler.entryIndex = FindMapConfigIndex(mapConfig);
                
                ModBehaviour.DevLog("[BossRush] 已配置 BossRush 条目: sceneID=" + mapConfig.sceneID
                    + ", beaconIndex=" + mapConfig.beaconIndex + ", entryIndex=" + clickHandler.entryIndex);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] ConfigureBossRushEntryWithMapConfig 失败: " + e.Message);
            }
        }

        private static string GetBossRushEntryDisplayName(BossRushMapConfig mapConfig)
        {
            if (mapConfig == null)
            {
                return L10n.T("未知地图", "Unknown Map");
            }

            if (!string.IsNullOrEmpty(mapConfig.displayName))
            {
                return mapConfig.displayName;
            }

            SceneInfoEntry sceneInfo = SceneInfoCollection.GetSceneInfo(mapConfig.sceneID);
            return sceneInfo != null ? sceneInfo.DisplayName : L10n.T("未知地图", "Unknown Map");
        }

        private static void SetupBossRushCostDisplay(GameObject entryObject)
        {
            if (entryObject == null)
            {
                return;
            }

            CostDisplay costDisplay = entryObject.GetComponentInChildren<CostDisplay>(true);
            if (costDisplay == null)
            {
                return;
            }

            Cost bossRushCost = CreateBossRushCost();
            MapSelectionEntryInjectionHelper.ClearCostDisplayItems(costDisplay);
            costDisplay.Setup(bossRushCost, 1);
            costDisplay.gameObject.SetActive(true);
            ModBehaviour.DevLog("[BossRush] 已刷新 CostDisplay，显示 BossRush 船票");
        }

        private static void OnBossRushEntryCreated(
            MapSelectionEntry uiEntry,
            GameObject entryObject,
            BossRushMapConfig mapConfig,
            int entryIndex,
            MapSelectionEntry template,
            Transform targetParent)
        {
            if (uiEntry == null || entryObject == null || mapConfig == null)
            {
                return;
            }

            string displayName = GetBossRushEntryDisplayName(mapConfig);
            // 鸭王杯与 BossRush 用同一份地图条目与预览图（2026-09-29 owner：鸭王杯的预览图要和 BossRush 相同），
            // 不再按入口种类分叉。
            if (!string.IsNullOrEmpty(mapConfig.previewImageName))
            {
                UpdateEntryThumbnailWithImage(uiEntry, mapConfig.previewImageName);
            }

            string templateName = template != null && template.gameObject != null ? template.gameObject.name : "null";
            string parentName = targetParent != null ? targetParent.name : "null";
            ModBehaviour.DevLog("[BossRush] 创建地图条目: " + displayName + " (sceneID=" + mapConfig.sceneID + ", 模板=" + templateName + ", 容器=" + parentName + ")");
        }

        /// <summary>
        /// 设置待处理的地图条目索引（由点击处理器调用）
        /// </summary>
        public static void SetPendingMapEntryIndex(int index)
        {
            pendingMapEntryIndex = index;
            if (pendingEntryKind == BossRushPendingEntryKind.ModeH)
            {
                BossRushMapConfig[] configs = ModBehaviour.GetAllMapConfigs();
                if (configs != null && index >= 0 && index < configs.Length)
                {
                    ModeHSupportedMap selectedMap;
                    if (ModeHMapSupportRegistry.TryGetMap(configs[index].sceneName, out selectedMap)
                        && selectedMap != null)
                    {
                        // 只重绑本次 intent 的目标场景，不递增 generation；一次入场只创建一个 owner。
                        pendingModeHTargetSceneName = selectedMap.SceneName;
                        pendingModeHTargetSceneId = selectedMap.SceneId;
                    }
                }
            }
            ModBehaviour.DevLog("[BossRush] 设置待处理地图条目索引: " + index);
        }

        private static BossRushMapConfig[] BuildSelectableMapConfigs(BossRushMapConfig[] allConfigs)
        {
            if (allConfigs == null || pendingEntryKind != BossRushPendingEntryKind.ModeH)
            {
                return allConfigs;
            }

            List<BossRushMapConfig> supported = new List<BossRushMapConfig>();
            for (int i = 0; i < allConfigs.Length; i++)
            {
                BossRushMapConfig config = allConfigs[i];
                if (config != null && ModeHMapSupportRegistry.IsSupportedPair(config.sceneName, config.sceneID))
                {
                    supported.Add(config);
                }
            }
            return supported.ToArray();
        }

        private static int FindMapConfigIndex(BossRushMapConfig target)
        {
            BossRushMapConfig[] configs = ModBehaviour.GetAllMapConfigs();
            if (configs == null || target == null) return -1;
            for (int i = 0; i < configs.Length; i++)
            {
                BossRushMapConfig candidate = configs[i];
                if (object.ReferenceEquals(candidate, target)
                    || (candidate != null
                        && string.Equals(candidate.sceneName, target.sceneName, StringComparison.Ordinal)
                        && string.Equals(candidate.sceneID, target.sceneID, StringComparison.Ordinal)))
                {
                    return i;
                }
            }
            return -1;
        }
        
        /// <summary>
        /// 更新条目缩略图（使用指定的图片文件名）
        /// 内部可见，便于 ZombieMode 复用同一份预览图加载逻辑。
        /// </summary>
        internal static void UpdateEntryThumbnailWithImage(MapSelectionEntry entry, string imageName)
        {
            try
            {
                Sprite sprite = LoadCustomBackgroundSpriteByName(imageName);
                if (sprite == null) return;
                
                // 查找条目 GameObject 内部的所有 Image 组件
                Image[] images = entry.GetComponentsInChildren<Image>(true);
                
                foreach (Image img in images)
                {
                    // 只更新 sprite 名称以 "Map_" 开头的 Image（这些是地图预览图）
                    if (img.sprite != null && img.sprite.name.StartsWith("Map_"))
                    {
                        img.sprite = sprite;
                        img.SetAllDirty();
                    }
                }
                
                // 设置 fullScreenImage 字段
                FieldInfo imageField = typeof(MapSelectionEntry).GetField("fullScreenImage", BindingFlags.NonPublic | BindingFlags.Instance);
                if (imageField != null)
                {
                    imageField.SetValue(entry, sprite);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] UpdateEntryThumbnailWithImage 失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 根据文件名加载自定义背景图片（走缓存，避免每次打开菜单重读盘 + 新建纹理）
        /// </summary>
        private static Sprite LoadCustomBackgroundSpriteByName(string imageName)
        {
            return MapThumbnailCache.GetOrLoad(imageName);
        }
        
        /// <summary>
        /// 设置 BossRush 传送标记
        /// </summary>
        internal static bool IsBossRushSelectionActive()
        {
            return WavesArenaRuntimeModule.ArenaPlanned
                || pendingEntryKind != BossRushPendingEntryKind.None
                || bossRushEntryObjects.Count > 0;
        }

        private static void SetBossRushArenaPlanned(bool planned)
        {
            try
            {
                FieldInfo field = typeof(WavesArenaRuntimeModule).GetField("bossRushArenaPlanned",
                    BindingFlags.NonPublic | BindingFlags.Static);
                if (field != null)
                {
                    field.SetValue(null, planned);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] SetBossRushArenaPlanned 失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 回退到直接传送（当 MapSelectionView 不可用时）
        /// </summary>
        private static void FallbackToDirectTeleport()
        {
            try
            {
                ModBehaviour mod = ModBehaviour.Instance;
                // 鸭王杯只能经地图界面付票进入；直接传送既不扣票、又会把意图改写成普通挑战。
                // 界面打不开时留在基地，让玩家重试，不发不扣任何票。
                if (pendingEntryKind == BossRushPendingEntryKind.ModeH)
                {
                    ModeHEntry.CancelPendingEntry();
                    if (mod != null)
                        mod.ShowMessage(L10n.T(ModeHConfig.LocalizationKeyPrefix + "Abort_MapSelectionUnavailable"));
                    return;
                }
                MarkEntryFlowFromDirectTeleport(pendingEntryKind);

                if (mod != null)
                {
                    mod.StartBossRush(null);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] FallbackToDirectTeleport 失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 恢复被隐藏的原有条目，并销毁动态创建的 BossRush 条目
        /// </summary>
        public static void RestoreHiddenEntries()
        {
            try
            {
                // 恢复被隐藏的原有条目
                foreach (GameObject entry in hiddenEntries)
                {
                    if (entry != null)
                    {
                        entry.SetActive(true);
                    }
                }
                hiddenEntries.Clear();
                
                // 销毁动态创建的 BossRush 条目，防止残留在 MapSelectionView 中
                foreach (GameObject obj in bossRushEntryObjects)
                {
                    if (obj != null)
                    {
                        UnityEngine.Object.Destroy(obj);
                    }
                }
                bossRushEntryObjects.Clear();
                bossRushEntryObject = null;
                
                ModBehaviour.DevLog("[BossRush] 已恢复所有隐藏的条目并清理 BossRush 条目");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] RestoreHiddenEntries 失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 清理动态创建的条目并恢复原有条目
        /// </summary>
        public static void Cleanup()
        {
            pendingInitialSpawn = false;
            try
            {
                // 恢复被隐藏的原有条目
                RestoreHiddenEntries();
                
                // 销毁动态创建的 BossRush 条目
                foreach (GameObject obj in bossRushEntryObjects)
                {
                    if (obj != null)
                    {
                        UnityEngine.Object.Destroy(obj);
                    }
                }
                bossRushEntryObjects.Clear();
                bossRushEntryObject = null;
                
                // 清除待处理的地图索引
                pendingMapEntryIndex = -1;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] Cleanup 失败: " + e.Message);
            }
        }
    }
    
    // 官方 NotifyEntryClicked 会立即启动异步加载；不能依赖另一个 IPointerClickHandler
    // 恰好先执行。只观察自有条目，不替换官方确认、扣票或其他 Mod 的加载逻辑。
    [HarmonyPatch(typeof(MapSelectionView), "NotifyEntryClicked", new Type[] { typeof(MapSelectionEntry), typeof(PointerEventData) })]
    internal static class BossRushMapEntrySelectionPatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        internal static bool BeforeNotify(MapSelectionEntry mapSelectionEntry)
        {
            if (!BossRushCoopMapPaymentCompatibility.AllowEntryClick(mapSelectionEntry)) return false;
            RecordSelection(mapSelectionEntry);
            return true;
        }

        internal static void RecordSelection(MapSelectionEntry mapSelectionEntry)
        {
            try
            {
                BossRushCoopMapPaymentCompatibility.RejectSelected(mapSelectionEntry);
                if (!BossRushCoopMapPaymentCompatibility.CanRecordSelection()) return;
                BossRushMapSelectionHelper.CaptureInitialSpawnSelection(-1);
                if (mapSelectionEntry == null || !mapSelectionEntry.ConditionsSatisfied
                    || !mapSelectionEntry.Cost.Enough) return;
                var marker = mapSelectionEntry.GetComponent<BossRushMapEntryClickHandler>();
                if (marker != null && marker.entryIndex >= 0)
                {
                    BossRushMapSelectionHelper.SetPendingMapEntryIndex(marker.entryIndex);
                    BossRushMapSelectionHelper.CaptureModeHPayment(mapSelectionEntry.Cost);
                    BossRushCoopMapPaymentCompatibility.CaptureSelected(mapSelectionEntry, marker.entryIndex);
                }
                else
                    BossRushMapSelectionHelper.CancelUnstartedMapSelection();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] 记录入场地图失败: " + e.Message);
            }
        }
    }

    // The installed COOP also intercepts the entry itself before NotifyEntryClicked.
    // Capture at both actual native entry points; duplicate observations are harmless.
    [HarmonyPatch(typeof(MapSelectionEntry), "OnPointerClick", new Type[] { typeof(PointerEventData) })]
    internal static class BossRushMapEntryPointerSelectionPatch
    {
        [HarmonyPrefix, HarmonyPriority(Priority.First)]
        internal static bool BeforePointer(MapSelectionEntry __instance)
        {
            if (!BossRushCoopMapPaymentCompatibility.AllowEntryClick(__instance)) return false;
            BossRushMapEntrySelectionPatch.RecordSelection(__instance);
            return true;
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "OnClose")]
    internal static class BossRushMapSelectionClosePatch
    {
        [HarmonyPostfix]
        internal static void OnClosed()
        {
            BossRushMapSelectionHelper.CancelUnstartedMapSelection();
        }
    }

    /// <summary>
    /// BossRush 地图条目点击处理器
    /// 用于在玩家点击地图条目时记录选中的地图索引
    /// </summary>
    public class BossRushMapEntryClickHandler : MonoBehaviour, IPointerClickHandler
    {
        public int entryIndex = -1;
        
        public void OnPointerClick(PointerEventData eventData)
        {
            // 保留点击回退；与官方入口前缀共用费用/条件门，重复记录是幂等的。
            BossRushMapEntrySelectionPatch.RecordSelection(GetComponent<MapSelectionEntry>());
        }
    }
}
