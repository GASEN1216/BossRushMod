// ============================================================================
// NPCShopSystem.cs - 通用NPC商店系统
// ============================================================================
// 模块说明：
//   通用的NPC商店系统，支持任意实现 INPCShopConfig 的NPC。
//   管理商店创建、商品配置、折扣应用等功能。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Duckov.Economy;
using Duckov.Economy.UI;
using Duckov.UI;
using Duckov.Utilities;
using ItemStatsSystem;
using BossRush.Utils;
using TMPro;

namespace BossRush
{
    internal sealed class NPCShopPaymentStrategy
    {
        internal static readonly NPCShopPaymentStrategy Cash = new NPCShopPaymentStrategy(0, null, null, null);

        private readonly Func<int, bool> canAfford;
        private readonly Func<int, bool> trySpend;
        private readonly Action<int> refund;

        private NPCShopPaymentStrategy(int price, Func<int, bool> canAfford, Func<int, bool> trySpend, Action<int> refund)
        {
            Price = price;
            this.canAfford = canAfford;
            this.trySpend = trySpend;
            this.refund = refund;
        }

        internal static NPCShopPaymentStrategy Requisition(
            int price, Func<int, bool> canAfford, Func<int, bool> trySpend, Action<int> refund)
        {
            if (canAfford == null || trySpend == null)
                throw new ArgumentNullException(canAfford == null ? "canAfford" : "trySpend");
            if (price <= 0) throw new ArgumentOutOfRangeException(nameof(price));
            if (refund == null) throw new ArgumentNullException(nameof(refund));
            return new NPCShopPaymentStrategy(price, canAfford, trySpend, refund);
        }

        internal void Refund(int price) { refund(price); }
        internal int Price { get; }
        internal bool UsesRequisition { get { return canAfford != null; } }
        internal bool CanAfford(int price) { return canAfford != null && canAfford(price); }
        internal bool TrySpend(int price) { return trySpend != null && trySpend(price); }
    }

    /// <summary>
    /// 通用NPC商店系统
    /// </summary>
    public static partial class NPCShopSystem
    {
        // ============================================================================
        // 私有字段
        // ============================================================================

        // 当前活动的商店
        private static string currentNpcId = null;
        private static GameObject shopObject = null;
        private static StockShop currentShop = null;
        private static Transform currentNpcTransform = null;
        private static INPCController currentController = null;
        private static bool isServiceActive = false;
        private static NPCShopPaymentStrategy currentPaymentStrategy = NPCShopPaymentStrategy.Cash;

        // 反射缓存
        private static FieldInfo textSellField = null;
        private static FieldInfo priceTextField = null;
        private static FieldInfo interactionButtonField = null;
        private static FieldInfo interactionTextField = null;
        private static bool reflectionInitialized = false;
        private static string originalTextSell = null;
        private static readonly Dictionary<int, int> temporaryRequisitionPrices = new Dictionary<int, int>();
        // 本次开店的库存记录（含当前等级没上架、但存档里已有的商品）；null 表示本店不记库存（战地支援令商店）。
        private static Dictionary<int, NPCShopStockSlot> currentStockSlots = null;

        // 常量
        private const float BUBBLE_Y_OFFSET = 1.2f;
        private const float BUBBLE_DURATION = 3f;
        // 关闭后 Unity 对象可能在帧末才销毁。弱键让旧引用继续拒绝交易，且不常驻持有商店。
        private static readonly ConditionalWeakTable<StockShop, object> requisitionShops = new ConditionalWeakTable<StockShop, object>();
        private static RequisitionPurchase pendingPurchase;
        // 官方 StockShop.merchantID 默认是 "Albert"（基地官方商人），不改的话商店开着时触发存档，
        // 会把 NPC 商品的库存写进 StockShop_Albert。换成 Mod 自己的命名空间。
        private const string MerchantIdPrefix = "BossRushNpc_";
        // 压住官方 RefreshIfNeeded：库存由 NPCShopStockLedger 按游戏日管理，官方按真实时间补满会把它冲掉。
        private static readonly long OfficialRefreshSuppressedTicks = TimeSpan.FromDays(3650).Ticks;

        // ============================================================================
        // 公共属性
        // ============================================================================

        /// <summary>
        /// 检查服务是否激活
        /// </summary>
        public static bool IsServiceActive => isServiceActive;

        /// <summary>
        /// 当前活动的NPC ID
        /// </summary>
        public static string CurrentNpcId => currentNpcId;

        // ============================================================================
        // 公共方法
        // ============================================================================

        /// <summary>
        /// 检查指定NPC的商店是否已解锁
        /// </summary>
        public static bool IsShopUnlocked(string npcId)
        {
            var config = AffinityManager.GetNPCConfig(npcId);
            var shopConfig = config as INPCShopConfig;

            if (shopConfig == null || !shopConfig.ShopEnabled)
            {
                return false;
            }

            int level = AffinityManager.GetLevel(npcId);
            return level >= shopConfig.ShopUnlockLevel;
        }

        /// <summary>
        /// 打开指定NPC的商店
        /// </summary>
        public static void OpenShop(string npcId, Transform npcTransform, INPCController controller = null)
        {
            OpenShop(npcId, npcTransform, controller, NPCShopPaymentStrategy.Cash);
        }

        internal static void OpenShop(string npcId, Transform npcTransform, INPCController controller,
            NPCShopPaymentStrategy paymentStrategy)
        {
            if (isServiceActive)
            {
                ModBehaviour.DevLog("[NPCShop] 商店已在运行中，忽略重复调用");
                return;
            }

            if (!IsShopUnlocked(npcId))
            {
                ModBehaviour.DevLog("[NPCShop] 商店未解锁: " + npcId);
                return;
            }

            if (paymentStrategy != null && paymentStrategy.UsesRequisition && !HasRequisitionPatches())
            {
                NotificationText.Push(L10n.T("战地支援令商店暂不可用。", "Field Requisition shop unavailable."));
                return;
            }

            // 检查 StockShopView 是否存在于当前场景
            // StockShopView 是场景中预配置的 UI 预制体，某些场景可能没有
            var shopView = StockShopView.Instance;
            if (shopView == null)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 当前场景没有 StockShopView，无法打开商店UI");

                // 显示提示气泡
                if (npcTransform != null)
                {
                    string hint = string.Equals(npcId, "sky_bellkeeper", StringComparison.Ordinal)
                        ? L10n.T("（他摇了摇头，把小匣合上。）", "(He shakes his head and closes the box.)")
                        : L10n.T("这里不方便做生意...", "Not a good place for business...");
                    try
                    {
                        Cysharp.Threading.Tasks.UniTaskExtensions.Forget(
                            Duckov.UI.DialogueBubbles.DialogueBubblesManager.Show(
                                hint,
                                npcTransform,
                                BUBBLE_Y_OFFSET,
                                false,
                                false,
                                -1f,
                                BUBBLE_DURATION
                            )
                        );
                    }
                    catch (Exception e)
                    {
                        NPCExceptionHandler.LogAndIgnore(e, "NPCShopSystem.OpenShop.ShowHintBubble");
                    }
                }
                return;
            }

            ModBehaviour.DevLog("[NPCShop] 开始打开商店: " + npcId);

            // 初始化反射缓存
            InitializeReflection();

            // 保存状态
            currentNpcId = npcId;
            currentNpcTransform = npcTransform;
            currentController = controller;
            currentPaymentStrategy = paymentStrategy ?? NPCShopPaymentStrategy.Cash;

            // 让NPC进入对话状态
            if (currentController != null)
            {
                currentController.StartDialogue();
            }

            // 创建商店
            CreateShop(npcId);

            // 注册事件
            RegisterEvents();

            // 打开商店UI
            if (currentShop != null)
            {
                try
                {
                    currentShop.ShowUI();
                    isServiceActive = true;

                    // 修改UI文字
                    ModifyShopUIText();
                    RegisterShopSelectionEvent();
                    UpdateTemporaryShopCurrencyUiDeferred();

                    // 显示购物对话
                    ShowShoppingDialogue(npcId);

                    ModBehaviour.DevLog("[NPCShop] 商店已打开: " + npcId);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCShop] [ERROR] 打开商店失败: " + e.Message);
                    UnregisterEvents();
                    Cleanup();
                }
            }
        }

        /// <summary>
        /// 关闭当前商店
        /// </summary>
        public static void CloseShop()
        {
            if (!isServiceActive) return;

            ModBehaviour.DevLog("[NPCShop] 关闭商店: " + currentNpcId);

            isServiceActive = false;

            // 取消注册事件
            UnregisterEvents();

            // 恢复UI文字
            RestoreShopUIText();

            // 保存引用
            var savedController = currentController;

            // 停止对话状态，显示告别对话
            if (savedController != null)
            {
                savedController.EndDialogueWithStay(10f, true);  // 商店关闭时显示告别对话
            }

            // 清理资源
            Cleanup();

            ModBehaviour.DevLog("[NPCShop] 商店已关闭");
        }

        public static void CloseShopIfOwnedBy(Transform npcTransform)
        {
            if (!isServiceActive || !IsCurrentShopOwnedBy(npcTransform))
            {
                return;
            }

            CloseShop();
        }

        internal static bool IsActiveOwnedBy(Transform npcTransform)
        {
            return isServiceActive && IsCurrentShopOwnedBy(npcTransform);
        }

        public static void ResetStaticCaches()
        {
            isServiceActive = false;
            UnregisterEvents();
            RestoreShopUIText();
            Cleanup();

            textSellField = null;
            priceTextField = null;
            interactionButtonField = null;
            interactionTextField = null;
            reflectionInitialized = false;
            originalTextSell = null;
        }

        private static bool IsCurrentShopOwnedBy(Transform npcTransform)
        {
            if (npcTransform == null || currentNpcTransform == null)
            {
                return false;
            }

            return ReferenceEquals(currentNpcTransform, npcTransform) ||
                   currentNpcTransform.IsChildOf(npcTransform) ||
                   npcTransform.IsChildOf(currentNpcTransform);
        }

        /// <summary>
        /// 获取指定NPC的当前折扣率
        /// </summary>
        public static float GetDiscount(string npcId)
        {
            var config = AffinityManager.GetNPCConfig(npcId);
            var shopConfig = config as INPCShopConfig;

            if (shopConfig == null)
            {
                return AffinityManager.GetDiscount(npcId);
            }

            int level = AffinityManager.GetLevel(npcId);
            return shopConfig.GetDiscountForLevel(level);
        }

        /// <summary>
        /// 获取指定NPC的卖出加成率
        /// 返回实际的 sellFactor（原版0.5，有折扣时更高）
        /// </summary>
        public static float GetSellFactor(string npcId)
        {
            float discount = GetDiscount(npcId);
            // 卖出加成 = 基础0.5 + 折扣的一半
            return 0.5f + (discount / 2f);
        }

        // ============================================================================
        // 私有方法 - 初始化
        // ============================================================================

        private static void InitializeReflection()
        {
            if (reflectionInitialized) return;

            try
            {
                BindingFlags privateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
                textSellField = typeof(StockShopView).GetField("textSell", privateInstance);
                priceTextField = typeof(StockShopView).GetField("priceText", privateInstance);
                interactionButtonField = typeof(StockShopView).GetField("interactionButton", privateInstance);
                interactionTextField = typeof(StockShopView).GetField("interactionText", privateInstance);
                reflectionInitialized = true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 反射初始化失败: " + e.Message);
            }
        }

        private static void CreateShop(string npcId)
        {
            // 清理旧商店
            if (shopObject != null)
            {
                UnityEngine.Object.Destroy(shopObject);
            }

            temporaryRequisitionPrices.Clear();

            // 创建商店对象
            shopObject = new GameObject("NPCShop_" + npcId);
            currentShop = shopObject.AddComponent<StockShop>();
            if (IsRequisitionShop()) requisitionShops.Add(currentShop, new object());

            // 设置 accountAvaliable = true，允许使用银行账户付款（而不仅仅是现金物品）
            try
            {
                var fAccount = BossRushEagerReflectionCache.StockShop_AccountAvaliable;
                if (fAccount != null)
                {
                    fAccount.SetValue(currentShop, true);
                    ModBehaviour.DevLog("[NPCShop] 已设置 accountAvaliable = true，允许使用银行账户付款");
                }
            }
            catch (System.Exception ex)
            {
                ModBehaviour.DevLog("[NPCShop] [ERROR] 设置 accountAvaliable 失败: " + ex.Message);
            }

            ConfigureShopIdentity(npcId);
            DetachOfficialShopSaveHooks(currentShop);

            // 配置商品
            ConfigureShopEntries(npcId);

            // 配置卖出加成（好感度折扣也影响卖出价格）
            ConfigureSellBonus(npcId);

            if (currentStockSlots != null)
            {
                SuppressOfficialRestock();
                PersistShopStock();
            }

            // 关键：手动缓存物品实例到 itemInstances 字典
            // 游戏原生商店在 Start() 中异步调用 CacheItemInstances()
            // 但我们是动态创建的商店，需要在 ShowUI() 之前手动填充
            CacheItemInstancesManually(npcId);

            ModBehaviour.DevLog("[NPCShop] 商店创建成功: " + npcId);
        }

        /// <summary>
        /// 配置卖出加成 - 好感度折扣也影响卖出价格
        /// 原版 sellFactor = 0.5（卖出获得50%价值）
        /// 有折扣时：sellFactor = 0.5 + discount/2（折扣的一半作为卖出加成）
        /// 例如：20%折扣 → sellFactor = 0.6（卖出获得60%价值）
        /// </summary>
        private static void ConfigureSellBonus(string npcId)
        {
            if (currentShop == null) return;

            var config = AffinityManager.GetNPCConfig(npcId);
            var shopConfig = config as INPCShopConfig;

            if (shopConfig == null) return;

            if (IsRequisitionShop())
            {
                currentShop.sellFactor = 0f;
                ModBehaviour.DevLog("[NPCShop] 临时战地支援令商店已禁用现金出售: sellFactor=0");
                return;
            }

            int level = AffinityManager.GetLevel(npcId);
            float discount = shopConfig.GetDiscountForLevel(level);

            // 计算卖出加成：基础0.5 + 折扣的一半
            // 这样20%折扣 = 卖出获得60%价值（比原版50%多10%）
            float sellBonus = discount / 2f;
            float newSellFactor = 0.5f + sellBonus;

            // 通过反射设置 sellFactor（公共字段）
            currentShop.sellFactor = newSellFactor;

            if (discount > 0)
            {
                ModBehaviour.DevLog("[NPCShop] 卖出加成已配置: 折扣=" + (discount * 100) + "%, sellFactor=" + newSellFactor);
            }
        }

        /// <summary>
        /// 手动缓存物品实例（解决动态创建商店的空引用问题）
        /// </summary>
        private static readonly HashSet<Item> ownedDisplayItems = new HashSet<Item>();

        private static void CacheItemInstancesManually(string npcId)
        {
            if (currentShop == null || currentShop.entries == null)
            {
                ModBehaviour.DevLog("[NPCShop] CacheItemInstances: 商店或条目为空");
                return;
            }

            try
            {
                var fItems = BossRushEagerReflectionCache.StockShop_ItemInstances;
                if (fItems == null)
                {
                    ModBehaviour.DevLog("[NPCShop] [ERROR] BossRushEagerReflectionCache.StockShop_ItemInstances 为空");
                    return;
                }

                var dict = fItems.GetValue(currentShop) as Dictionary<int, Item>;
                if (dict == null)
                {
                    dict = new Dictionary<int, Item>();
                    fItems.SetValue(currentShop, dict);
                }

                foreach (var entry in currentShop.entries)
                {
                    if (entry == null) continue;

                    int typeId = entry.ItemTypeID;
                    if (dict.ContainsKey(typeId)) continue;

                    try
                    {
                        Item item = ItemAssetsCollection.InstantiateSync(typeId);
                        if (item != null)
                        {
                            ownedDisplayItems.Add(item);
                            dict[typeId] = item;
                            if (IsRequisitionShop())
                            {
                                temporaryRequisitionPrices[typeId] = currentPaymentStrategy.Price;
                            }

                            ModBehaviour.DevLog("[NPCShop] 缓存物品实例: TypeID=" + typeId);
                        }
                        else
                        {
                            ModBehaviour.DevLog("[NPCShop] [WARNING] 无法创建物品实例: TypeID=" + typeId);
                        }
                    }
                    catch (Exception e)
                    {
                        ModBehaviour.DevLog("[NPCShop] [ERROR] 创建物品实例失败: TypeID=" + typeId + ", " + e.Message);
                    }
                }

                ModBehaviour.DevLog("[NPCShop] 物品实例缓存完成，共 " + dict.Count + " 个");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [ERROR] CacheItemInstances 失败: " + e.Message);
            }
        }

        private static void ConfigureShopEntries(string npcId)
        {
            if (currentShop == null) return;

            currentShop.entries.Clear();

            var config = AffinityManager.GetNPCConfig(npcId);
            var shopConfig = config as INPCShopConfig;

            if (shopConfig == null)
            {
                ModBehaviour.DevLog("[NPCShop] NPC未实现商店配置接口: " + npcId);
                return;
            }

            int level = AffinityManager.GetLevel(npcId);
            float discount = shopConfig.GetDiscountForLevel(level);

            ModBehaviour.DevLog("[NPCShop] 配置商品，等级: " + level + ", 折扣: " + (discount * 100) + "%");

            List<ShopItemEntry> items = shopConfig.GetShopItems();
            if (items == null || items.Count == 0)
            {
                ModBehaviour.DevLog("[NPCShop] 商店暂无商品");
                return;
            }

            // 现金商店的库存跟着好感存档按游戏日补货；战地支援令商店（丧尸模式局内）照旧每次开店满库存，不和基地共用库存。
            currentStockSlots = IsRequisitionShop()
                ? null
                : NPCShopStockLedger.Parse(AffinityManager.GetShopStockTokens(npcId));
            int currentDay = NPCGiftSystem.GetCurrentGameDay();
            bool playerMarried = IsPlayerMarriedForShop();

            foreach (var item in items)
            {
                if (level < item.RequiredLevel)
                {
                    continue;
                }
                // 拆分版：货架上来路所在包未生效的物品不上架
                if (!BossRushPacks.IsItemOn(item.TypeID)) continue;

                try
                {
                    StockShopDatabase.ItemEntry itemEntry = new StockShopDatabase.ItemEntry();
                    itemEntry.typeID = item.TypeID;
                    itemEntry.maxStock = item.MaxStock;
                    float adjustedPriceFactor = item.BasePriceFactor * (1.0f - discount);
                    itemEntry.priceFactor = adjustedPriceFactor;
                    itemEntry.forceUnlock = true;
                    itemEntry.lockInDemo = false;
                    itemEntry.possibility = item.Possibility;

                    if (IsRequisitionShop())
                    {
                        itemEntry.priceFactor = 0f;
                    }

                    StockShop.Entry wrapped = new StockShop.Entry(itemEntry);
                    if (currentStockSlots != null)
                    {
                        NPCShopStockSlot record;
                        bool hasRecord = currentStockSlots.TryGetValue(item.TypeID, out record);
                        int restockDays = NPCShopStockLedger.EffectiveRestockDays(item.RestockDays, item.RestockOnlyWhenSingle, playerMarried);
                        NPCShopStockSlot slot = NPCShopStockLedger.Resolve(hasRecord, record, item.TypeID,
                            item.MaxStock, restockDays, item.Possibility, currentDay, RollStockPossibility);
                        currentStockSlots[item.TypeID] = slot;
                        wrapped.CurrentStock = slot.Remaining;
                        // 与官方 SetupSaveData 一致：卖完的必出商品留着显示「售罄」，随机商品没掷中或卖完就不显示。
                        wrapped.Show = slot.Shown && (slot.Remaining > 0 || item.Possibility >= 1f);
                    }
                    else
                    {
                        wrapped.CurrentStock = item.MaxStock;
                        wrapped.Show = true;
                    }

                    currentShop.entries.Add(wrapped);

                    ModBehaviour.DevLog("[NPCShop] 添加商品 TypeID: " + item.TypeID);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCShop] [ERROR] 添加商品失败: " + e.Message);
                }
            }
        }

        // ============================================================================
        // 私有方法 - 事件处理
        // ============================================================================

        private static void RegisterEvents()
        {
            StockShop.OnItemPurchased += OnItemPurchased;
            ManagedUIElement.onClose += OnManagedUIElementClose;
        }

        private static void UnregisterEvents()
        {
            StockShop.OnItemPurchased -= OnItemPurchased;
            ManagedUIElement.onClose -= OnManagedUIElementClose;
            UnregisterShopSelectionEvent();
        }

        private static void OnManagedUIElementClose(ManagedUIElement element)
        {
            if (!isServiceActive) return;

            if (element is StockShopView)
            {
                ModBehaviour.DevLog("[NPCShop] 检测到商店UI关闭");
                CloseShop();
            }
        }

        private static void RegisterShopSelectionEvent()
        {
            try
            {
                var shopView = StockShopView.Instance;
                if (shopView == null)
                {
                    return;
                }

                shopView.onSelectionChanged = (Action)Delegate.Combine(shopView.onSelectionChanged, new Action(OnShopSelectionChanged));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 注册商店选择事件失败: " + e.Message);
            }
        }

        private static void UnregisterShopSelectionEvent()
        {
            try
            {
                var shopView = StockShopView.Instance;
                if (shopView == null)
                {
                    return;
                }

                shopView.onSelectionChanged = (Action)Delegate.Remove(shopView.onSelectionChanged, new Action(OnShopSelectionChanged));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 取消注册商店选择事件失败: " + e.Message);
            }
        }

        private static void OnShopSelectionChanged()
        {
            if (!isServiceActive)
            {
                return;
            }

            UpdateTemporaryShopCurrencyUiDeferred();
        }

        // ============================================================================
        // 私有方法 - UI修改
        // ============================================================================

        private static void ModifyShopUIText()
        {
            try
            {
                var shopView = StockShopView.Instance;
                if (shopView == null) return;

                if (textSellField != null)
                {
                    string currentText = textSellField.GetValue(shopView) as string;
                    if (originalTextSell == null)
                    {
                        originalTextSell = currentText;
                    }

                    textSellField.SetValue(
                        shopView,
                        IsRequisitionShop()
                            ? L10n.T("购买（战地支援令）", "Buy (Field Requisition)")
                            : L10n.T("购买", "Buy"));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 修改UI文字失败: " + e.Message);
            }
        }

        private static void RestoreShopUIText()
        {
            try
            {
                var shopView = StockShopView.Instance;
                if (shopView == null) return;

                if (textSellField != null && originalTextSell != null)
                {
                    textSellField.SetValue(shopView, originalTextSell);
                }

                originalTextSell = null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 恢复UI文字失败: " + e.Message);
            }
        }

        // ============================================================================
        // 私有方法 - 对话
        // ============================================================================

        private static void ShowShoppingDialogue(string npcId)
        {
            if (currentNpcTransform == null) return;

            try
            {
                string dialogue = NPCDialogueSystem.GetDialogue(npcId, DialogueCategory.Shopping);

                Cysharp.Threading.Tasks.UniTaskExtensions.Forget(
                    Duckov.UI.DialogueBubbles.DialogueBubblesManager.Show(
                        dialogue,
                        currentNpcTransform,
                        BUBBLE_Y_OFFSET,
                        false,
                        false,
                        -1f,
                        BUBBLE_DURATION
                    )
                );
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 显示对话失败: " + e.Message);
            }
        }

        // ============================================================================
        // 私有方法 - 库存存档
        // ============================================================================

        private static float RollStockPossibility()
        {
            return UnityEngine.Random.value;
        }

        /// <summary>
        /// 把当前商店各商品的剩余库存写回好感存档（延迟保存，随官方存档落盘）。
        /// 购买回调与关店清理各调一次：官方扣库存与回调的先后不影响结果，关店时总会按最终库存再写一遍。
        /// </summary>
        private static void PersistShopStock()
        {
            if (currentStockSlots == null || currentShop == null || currentShop.entries == null
                || string.IsNullOrEmpty(currentNpcId))
            {
                return;
            }

            try
            {
                foreach (var entry in currentShop.entries)
                {
                    if (entry == null) continue;
                    NPCShopStockSlot slot;
                    if (!currentStockSlots.TryGetValue(entry.ItemTypeID, out slot)) continue;
                    slot.Remaining = Math.Max(0, entry.CurrentStock);
                    currentStockSlots[entry.ItemTypeID] = slot;
                }

                AffinityManager.SetShopStockTokens(currentNpcId, NPCShopStockLedger.Serialize(currentStockSlots));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 写回商店库存失败: " + e.Message);
            }
        }

        // ============================================================================
        // 私有方法 - 清理
        // ============================================================================

        private static void Cleanup()
        {
            // owner 回收与打开失败也会到这里；先退订，避免官方 Close 回调重入。
            isServiceActive = false;
            UnregisterEvents();
            PersistShopStock();
            try
            {
                var shopView = StockShopView.Instance;
                if (currentShop != null && shopView != null && shopView.Target == currentShop && shopView.open)
                {
                    shopView.Close();
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] 关闭所属商店界面失败: " + e.Message);
            }
            foreach (Item item in ownedDisplayItems)
            {
                if (item == null || item.InInventory != null || item.PluggedIntoSlot != null) continue;
                try { item.DestroyTree(); }
                catch (Exception e) { ModBehaviour.DevLog("[NPCShop] 清理展示物品失败: " + e.Message); }
            }
            ownedDisplayItems.Clear();
            if (shopObject != null)
            {
                UnityEngine.Object.Destroy(shopObject);
                shopObject = null;
                currentShop = null;
            }

            currentNpcId = null;
            currentNpcTransform = null;
            currentController = null;
            currentPaymentStrategy = NPCShopPaymentStrategy.Cash;
            pendingPurchase = null;
            temporaryRequisitionPrices.Clear();
            currentStockSlots = null;
        }

        private static bool IsRequisitionShop()
        {
            return currentPaymentStrategy != null && currentPaymentStrategy.UsesRequisition;
        }

        private static bool TryGetRequisitionPriceForType(int typeId, out int price)
        {
            return temporaryRequisitionPrices.TryGetValue(typeId, out price) && price > 0;
        }

        private static bool CanPurchaseTemporaryRequisitionShopSelection(StockShop.Entry entry, out int price, out bool priceAvailable)
        {
            price = 0;
            priceAvailable = false;
            if (entry == null)
            {
                return false;
            }

            priceAvailable = TryGetRequisitionPriceForType(entry.ItemTypeID, out price);
            if (!priceAvailable)
            {
                return false;
            }

            return pendingPurchase == null && entry.CurrentStock > 0 && currentPaymentStrategy.CanAfford(price);
        }

        private static IEnumerator UpdateTemporaryShopCurrencyUiNextFrame()
        {
            yield return null;
            UpdateTemporaryShopCurrencyUi();
        }

        private static void UpdateTemporaryShopCurrencyUiDeferred()
        {
            if (!IsRequisitionShop() || ModBehaviour.Instance == null)
            {
                return;
            }

            ModBehaviour.Instance.StartCoroutine(UpdateTemporaryShopCurrencyUiNextFrame());
        }

        private static void UpdateTemporaryShopCurrencyUi()
        {
            if (!IsRequisitionShop())
            {
                return;
            }

            try
            {
                var shopView = StockShopView.Instance;
                if (shopView == null)
                {
                    return;
                }

                int price = 0;
                var selected = shopView.GetSelection();
                bool hasSelectedShopEntry = selected != null &&
                                            selected.Target != null &&
                                            currentShop != null &&
                                            currentShop.entries != null &&
                                            currentShop.entries.Contains(selected.Target);

                if (!hasSelectedShopEntry)
                {
                    string disabledText = selected != null && selected.Target != null
                        ? L10n.T("不可出售", "Selling disabled")
                        : L10n.T("选择商品", "Select item");

                    if (priceTextField != null)
                    {
                        var priceText = priceTextField.GetValue(shopView) as TextMeshProUGUI;
                        if (priceText != null)
                        {
                            priceText.text = disabledText;
                            // 「不可出售」是拒绝，用危险字色；「选择商品」只是提示，用次级字（UD-44：不再写死 (1,0.4,0.4)）。
                            priceText.color = selected != null && selected.Target != null
                                ? BossRushHudColors.DangerText
                                : BossRushHudColors.TextSecondary;
                        }
                    }

                    if (interactionButtonField != null)
                    {
                        var interactionButton = interactionButtonField.GetValue(shopView) as Button;
                        if (interactionButton != null)
                        {
                            interactionButton.interactable = false;
                        }
                    }

                    if (interactionTextField != null)
                    {
                        var interactionText = interactionTextField.GetValue(shopView) as TextMeshProUGUI;
                        if (interactionText != null)
                        {
                            interactionText.text = disabledText;
                        }
                    }

                    return;
                }

                bool priceAvailable;
                bool canAfford = CanPurchaseTemporaryRequisitionShopSelection(selected.Target, out price, out priceAvailable);

                if (priceTextField != null)
                {
                    var priceText = priceTextField.GetValue(shopView) as TextMeshProUGUI;
                    if (priceText != null)
                    {
                        // UD-44：英文玩家不再看到中文「战地支援令」；字色走 token。
                        priceText.text = priceAvailable
                            ? L10n.T("战地支援令 ", "Field Requisitions ") + price.ToString("N0")
                            : L10n.T("价格不可用", "Price unavailable");
                        priceText.color = canAfford ? BossRushHudColors.TextPrimary : BossRushHudColors.DangerText;
                    }
                }

                if (interactionButtonField != null)
                {
                    var interactionButton = interactionButtonField.GetValue(shopView) as Button;
                    if (interactionButton != null)
                    {
                        interactionButton.interactable = canAfford;
                    }
                }

                if (interactionTextField != null)
                {
                    var interactionText = interactionTextField.GetValue(shopView) as TextMeshProUGUI;
                    if (interactionText != null)
                    {
                        interactionText.text = !priceAvailable
                            ? L10n.T("价格不可用", "Price unavailable")
                            : canAfford
                            ? L10n.T("购买（战地支援令）", "Buy (Field Requisition)")
                            : L10n.T("战地支援令不足", "Not enough Field Requisitions");
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] [WARNING] 更新战地支援令商店 UI 失败: " + e.Message);
            }
        }

        private static void OnItemPurchased(StockShop shop, Item purchasedItem)
        {
            if (isServiceActive && shop == currentShop && purchasedItem != null && !IsRequisitionShop())
                PersistShopStock();
        }

        private static bool HasRequisitionPatches()
        {
            try
            {
                var buy = HarmonyLib.Harmony.GetPatchInfo(typeof(StockShop).GetMethod("Buy", new[] { typeof(int), typeof(int) }));
                var sell = HarmonyLib.Harmony.GetPatchInfo(HarmonyLib.AccessTools.DeclaredMethod(typeof(StockShop), "Sell", new[] { typeof(Item) }));
                return buy != null && sell != null
                    && System.Linq.Enumerable.Any(buy.Prefixes, p => p.PatchMethod.DeclaringType == typeof(StorageDepositBuyPatch))
                    && System.Linq.Enumerable.Any(buy.Postfixes, p => p.PatchMethod.DeclaringType == typeof(StorageDepositBuyPatch))
                    && System.Linq.Enumerable.Any(sell.Prefixes, p => p.PatchMethod.DeclaringType == typeof(StorageDepositSellPatch));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] 校验支援令交易拦截失败: " + e.Message);
                return false;
            }
        }

        internal static bool OwnsRequisitionShop(StockShop shop)
        {
            object marker;
            return !ReferenceEquals(shop, null) && requisitionShops.TryGetValue(shop, out marker);
        }

        // 同一商店内，鼠标与快捷交互均经过 StockShop.Buy。官方会先合并到背包旧堆，再发购买事件。
        // 在它进入之前预扣，保留官方发货、库存、收据与事件。回调只观察现金商店。
        internal sealed class RequisitionPurchase
        {
            internal NPCShopPaymentStrategy Payment;
            internal StockShop.Entry Entry;
            internal int PreviousStock;
            internal int Price;

            internal async UniTask<bool> Finish(UniTask<bool> purchase)
            {
                bool success = false;
                try
                {
                    success = await purchase;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCShop] 支援令购买异常: " + e.Message);
                }
                // 官方扣库存后通知观察者；此时观察者抛错也已交付，不得退令。
                success = success || Entry.CurrentStock < PreviousStock;
                try
                {
                    if (!success) Payment.Refund(Price);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCShop] 支援令退款异常: " + e.Message);
                }
                finally
                {
                    if (ReferenceEquals(pendingPurchase, this))
                    {
                        pendingPurchase = null;
                        UpdateTemporaryShopCurrencyUiDeferred();
                    }
                }
                return success;
            }
        }

        internal static RequisitionPurchase BeginRequisitionPurchase(StockShop shop, int typeId, int amount)
        {
            if (!isServiceActive || shop == null || !ReferenceEquals(currentShop, shop) || !IsRequisitionShop()
                || amount != 1 || pendingPurchase != null || shop.Busy || shop.entries == null) return null;
            var entry = shop.entries.Find(e => e != null && e.ItemTypeID == typeId);
            if (entry == null || !entry.Show || entry.CurrentStock <= 0) return null;
            int price;
            if (!TryGetRequisitionPriceForType(typeId, out price))
            {
                NotificationText.Push(L10n.T("价格不可用，请重新打开商店。", "Price unavailable. Please reopen the shop."));
                return null;
            }
            var purchase = new RequisitionPurchase
            {
                Payment = currentPaymentStrategy, Price = price, Entry = entry, PreviousStock = entry.CurrentStock
            };
            pendingPurchase = purchase;
            bool paid = false;
            try
            {
                paid = currentPaymentStrategy.TrySpend(price);
                if (paid) return purchase;
                NotificationText.Push(L10n.T("战地支援令不足。", "Not enough Field Requisitions."));
                return null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCShop] 支援令扣款异常: " + e.Message);
                return null;
            }
            finally
            {
                if (!paid && ReferenceEquals(pendingPurchase, purchase))
                {
                    pendingPurchase = null;
                    UpdateTemporaryShopCurrencyUiDeferred();
                }
            }
        }

        internal static void RejectTemporaryRequisitionShopSell()
        {
            NotificationText.Push(L10n.T(
                "叮当这趟只收战地支援令，暂不收货。",
                "Dingdang only takes Field Requisitions out here - no buybacks."));
        }
    }
}
