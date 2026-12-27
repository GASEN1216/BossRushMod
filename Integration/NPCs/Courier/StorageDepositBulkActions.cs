// ============================================================================
// StorageDepositBulkActions.cs - 全部取出丢弃与清理
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Duckov.Economy;
using Duckov.Economy.UI;
using Duckov.UI;
using ItemStatsSystem;
using ItemStatsSystem.Data;
using Cysharp.Threading.Tasks;
using BossRush.Utils;

namespace BossRush
{
    public static partial class StorageDepositService
    {
        private static void CreateRetrieveAllButton(StockShopView shopView)
        {
            try
            {
                if (refreshCountDownField == null) return;

                // 获取原有的 refreshCountDown 文本组件
                originalRefreshCountDown = refreshCountDownField.GetValue(shopView) as TMPro.TextMeshProUGUI;
                if (originalRefreshCountDown == null)
                {
                    ModBehaviour.DevLog("[StorageDepositService] [WARNING] 未找到 refreshCountDown 组件");
                    return;
                }

                // 【关键】隐藏原版的 refreshCountDown 组件
                // 原版 StockShopView.FixedUpdate() 会不断调用 RefreshCountDown() 更新倒计时
                // 我们需要隐藏它，创建新的文本组件来显示我们的内容
                originalRefreshCountDown.gameObject.SetActive(false);
                ModBehaviour.DevLog("[StorageDepositService] 已隐藏原版 refreshCountDown 组件");

                // 隐藏"下次刷新"标签（通常是父对象中的兄弟节点）
                Transform parent = originalRefreshCountDown.transform.parent;
                if (parent != null)
                {
                    // 遍历父对象的所有子对象，隐藏包含"刷新"文字的标签
                    foreach (Transform child in parent)
                    {
                        if (child == originalRefreshCountDown.transform) continue;

                        var textComp = child.GetComponent<TMPro.TextMeshProUGUI>();
                        if (textComp != null)
                        {
                            string text = textComp.text;
                            if (text != null && (text.Contains("刷新") || text.Contains("Refresh")))
                            {
                                // 保存被隐藏的标签引用（用于恢复）
                                hiddenRefreshLabel = child.gameObject;
                                child.gameObject.SetActive(false);
                                ModBehaviour.DevLog("[StorageDepositService] 已隐藏'下次刷新'标签: " + text);
                                break;
                            }
                        }
                    }

                    // 创建新的文本组件（克隆原版的样式）
                    GameObject newTextObj = UnityEngine.Object.Instantiate(originalRefreshCountDown.gameObject, parent);
                    newTextObj.name = "DepositOperationButtons";
                    newTextObj.SetActive(true);

                    retrieveAllText = newTextObj.GetComponent<TMPro.TextMeshProUGUI>();
                    if (retrieveAllText != null)
                    {
                        retrieveAllText.richText = true;
                        retrieveAllText.raycastTarget = true;

                        // 添加链接点击处理器（用于处理 TMP 的 <link> 标签点击）
                        var linkHandler = newTextObj.GetComponent<DepositLinkClickHandler>();
                        if (linkHandler == null)
                        {
                            linkHandler = newTextObj.AddComponent<DepositLinkClickHandler>();
                        }

                        // 保存新创建的对象引用（用于清理）
                        retrieveAllButtonObj = newTextObj;

                        // 更新按钮显示
                        UpdateRetrieveAllButton();

                        ModBehaviour.DevLog("[StorageDepositService] 已创建操作按钮区域");
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 创建按钮失败: " + e.Message + "\n" + e.StackTrace);
            }
        }

        /// <summary>
        /// 更新操作按钮显示
        /// 格式：全部取出 ￥xxx | 全部丢弃（有物品时）
        /// 格式：空（无物品时）
        /// </summary>
        private static void UpdateRetrieveAllButton()
        {
            if (retrieveAllText == null) return;

            try
            {
                int itemCount = DepositDataManager.GetItemCount();

                if (itemCount == 0)
                {
                    // 没有物品时显示"空"
                    string emptyText = LocalizationHelper.GetLocalizedText("BossRush_StorageService_Empty");
                    if (string.IsNullOrEmpty(emptyText) || emptyText.StartsWith("BossRush_"))
                    {
                        emptyText = L10n.T("空", "Empty");
                    }
                    retrieveAllText.text = emptyText;
                    retrieveAllText.color = BossRushHudColors.TextSecondary;
                }
                else
                {
                    // 计算总费用
                    int totalFee = CalculateTotalRetrieveFee();
                    bool canAfford = CanAffordRetrieveFee(totalFee);

                    // 获取本地化文本
                    string retrieveAllLabel = LocalizationHelper.GetLocalizedText("BossRush_StorageDeposit_RetrieveAll");
                    if (string.IsNullOrEmpty(retrieveAllLabel) || retrieveAllLabel.StartsWith("BossRush_"))
                    {
                        retrieveAllLabel = L10n.T("全部取出", "Retrieve All");
                    }
                    string discardAllLabel = LocalizationHelper.GetLocalizedText("BossRush_StorageDeposit_DiscardAll");
                    if (string.IsNullOrEmpty(discardAllLabel) || discardAllLabel.StartsWith("BossRush_"))
                    {
                        discardAllLabel = L10n.T("全部丢弃", "Discard All");
                    }

                    // 构建显示文本：<link=retrieve>全部取出 ￥xxx</link> | <link=discard>全部丢弃</link>
                    // 颜色走 token（审美审查 UA-29）：取出 = SuccessText，丢弃 = DangerText，钱不够时取出变灰、价钱标 DangerText
                    // （照商店口径照挂、写明价钱）。鼠标悬停的那条链接提亮，见 SetHoveredDepositLink。
                    bool retrieveHovered = hoveredDepositLink == "retrieve";
                    bool discardHovered = hoveredDepositLink == "discard";
                    string retrieveColor = canAfford
                        ? (retrieveHovered ? DepositSuccessHoverHex : DepositSuccessHex)
                        : (retrieveHovered ? DepositTextHex : DepositMutedHex);
                    string feeText = FormatRetrieveFeeText(totalFee, true);
                    if (!canAfford)
                    {
                        feeText = "<color=" + DepositDangerHex + ">" + feeText + "</color>";
                    }
                    string discardColor = discardHovered ? DepositDangerHoverHex : DepositDangerHex;

                    string displayText = string.Format(
                        "<link=retrieve><color={0}><u>{1} {2}</u></color></link><color={5}>   |   </color><link=discard><color={3}><u>{4}</u></color></link>",
                        retrieveColor,
                        retrieveAllLabel,
                        feeText,
                        discardColor,
                        discardAllLabel,
                        DepositMutedHex
                    );

                    retrieveAllText.text = displayText;
                    retrieveAllText.color = BossRushHudColors.TextPrimary;  // 基础颜色，实际颜色由富文本控制

                    ModBehaviour.DevLog("[StorageDepositService] 更新操作按钮: 总费用=" + totalFee + ", 物品数=" + itemCount + ", 可支付=" + canAfford);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 更新操作按钮失败: " + e.Message);
            }
        }

        /// <summary>
        /// 更新"全部丢弃"按钮显示（已合并到 UpdateRetrieveAllButton）
        /// </summary>
        private static void UpdateDiscardAllButton()
        {
            // 已合并到 UpdateRetrieveAllButton，此方法保留为空以兼容现有调用
        }

        /// <summary>
        /// 链接悬停态（DepositLinkClickHandler 调用）。只在悬停对象变化时重排一次文字、播一次官方悬停音，
        /// 指针在同一条链接上移动不做任何事。
        /// </summary>
        internal static void SetHoveredDepositLink(string linkId)
        {
            if (string.IsNullOrEmpty(linkId))
            {
                linkId = null;
            }
            if (string.Equals(hoveredDepositLink, linkId, StringComparison.Ordinal))
            {
                return;
            }

            hoveredDepositLink = linkId;
            if (!isServiceActive || retrieveAllText == null)
            {
                return;
            }
            if (linkId != null)
            {
                BossRushUISound.PlayHover();
            }
            UpdateRetrieveAllButton();
        }

        /// <summary>
        /// "全部丢弃"按钮点击事件。
        /// 丢弃不可恢复，必须先过确认框（2026-09-23 审美审查 UA-29：旧写法点一下下划线文字就清空全部寄存物）。
        /// </summary>
        private static void OnDiscardAllClicked()
        {
            if (!isServiceActive || IsTransactionBusy || !DepositDataManager.CanWrite) return;

            int itemCount = DepositDataManager.GetItemCount();
            if (itemCount == 0)
            {
                ModBehaviour.DevLog("[StorageDepositService] 没有物品可丢弃");
                return;
            }

            if (discardConfirmPending)
            {
                return;
            }

            ConfirmDiscardAllAsync(itemCount).Forget();
        }

        /// <summary>
        /// 在商店界面上弹确认框（不关商店），确认后重新校验服务与写入状态再丢弃。
        /// 确认期间商店可能被关、服务可能换了一轮：会话代号不一致就什么都不做。
        /// </summary>
        private static async UniTaskVoid ConfirmDiscardAllAsync(int itemCount)
        {
            discardConfirmPending = true;
            int session = depositSessionGeneration;
            try
            {
                string countText = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.DangerText) + ">" + itemCount + "</color>";
                // 标题写成问句（A-38），正文只写后果，不重复问一遍
                OriginalConfirmDialogueResult result = await OriginalConfirmDialogueAdapter.ExecuteOverActiveView(
                    L10n.T("丢弃全部寄存物？", "Discard all stored items?"),
                    L10n.T("一共 " + countText + " 件，丢弃后无法找回。",
                        countText + " items in total. They cannot be recovered."),
                    L10n.T("全部丢弃", "Discard All"),
                    L10n.T("取消", "Cancel"),
                    true);

                if (!result.Completed)
                {
                    if (!string.IsNullOrEmpty(result.FailureMessage))
                    {
                        NotificationText.Push(result.FailureMessage);
                    }
                    return;
                }

                if (!result.Confirmed)
                {
                    ModBehaviour.DevLog("[StorageDepositService] 玩家取消了全部丢弃");
                    return;
                }

                if (session != depositSessionGeneration || !isServiceActive || IsTransactionBusy || !DepositDataManager.CanWrite)
                {
                    ModBehaviour.DevLog("[StorageDepositService] 确认期间寄存服务已变化，放弃全部丢弃");
                    return;
                }

                if (DepositDataManager.GetItemCount() == 0)
                {
                    return;
                }

                DiscardAllItems();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 全部丢弃确认失败: " + e.Message);
            }
            finally
            {
                discardConfirmPending = false;
            }
        }

        /// <summary>
        /// 公共方法：全部丢弃（供 DepositLinkClickHandler 调用）
        /// </summary>
        public static void OnDiscardAllClickedPublic()
        {
            OnDiscardAllClicked();
        }

        /// <summary>
        /// 丢弃所有寄存物品（不恢复物品，直接删除数据）
        /// </summary>
        private static void DiscardAllItems()
        {
            try
            {
                int itemCount = DepositDataManager.GetItemCount();
                ModBehaviour.DevLog("[StorageDepositService] 开始全部丢弃，共 " + itemCount + " 件物品");

                // 清空寄存数据
                DepositDataManager.ClearAll();

                // 清空物品实例缓存
                foreach (var kvp in depositItemInstances)
                {
                    if (kvp.Value != null && kvp.Value.gameObject != null)
                    {
                        UnityEngine.Object.Destroy(kvp.Value.gameObject);
                    }
                }
                depositItemInstances.Clear();

                // 刷新商店
                RefreshShopEntries();

                // 【关键】隐藏所有缓存的 UI 条目
                // 原版 StockShopView 使用 PrefabPool 缓存 UI 条目，丢弃后这些条目仍然存在
                // 需要手动隐藏它们，而不是依赖 RefreshShopUI（它会错误地激活这些条目）
                HideAllCachedUIEntries();

                // 更新按钮显示
                UpdateRetrieveAllButton();
                UpdateDiscardAllButton();

                // 显示通知
                string notification = LocalizationHelper.GetLocalizedText("BossRush_StorageDeposit_Discarded");
                if (string.IsNullOrEmpty(notification) || notification.StartsWith("BossRush_"))
                {
                    notification = L10n.T("全扔了", "All gone");
                }
                NotificationText.Push(notification);

                ModBehaviour.DevLog("[StorageDepositService] 全部丢弃完成，共 " + itemCount + " 件物品");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [ERROR] 全部丢弃失败: " + e.Message + "\n" + e.StackTrace);
            }
        }

        /// <summary>
        /// 隐藏所有缓存的 UI 条目（解决 PrefabPool 缓存问题）
        /// </summary>
        private static void HideAllCachedUIEntries()
        {
            try
            {
                var shopView = StockShopView.Instance;
                if (shopView == null) return;

                InitializeReflection();
                if (entryTemplateField == null) return;

                var entryTemplate = entryTemplateField.GetValue(shopView) as StockShopItemEntry;
                if (entryTemplate == null) return;

                Transform entriesParent = entryTemplate.transform.parent;
                if (entriesParent == null) return;

                int hiddenCount = 0;
                foreach (Transform child in entriesParent)
                {
                    // 跳过模板对象
                    if (child == entryTemplate.transform) continue;

                    // 隐藏所有非模板条目
                    if (child.gameObject.activeSelf)
                    {
                        child.gameObject.SetActive(false);
                        hiddenCount++;
                    }
                }

                ModBehaviour.DevLog("[StorageDepositService] 已隐藏 " + hiddenCount + " 个缓存的 UI 条目");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 隐藏缓存 UI 条目失败: " + e.Message);
            }
        }

        /// <summary>
        /// 隐藏无效的 UI 条目（超出当前寄存物品数量的条目）
        /// 用于购买物品后隐藏已购买的条目，而不是让它变灰
        /// 关键改进：使用 Entry 数量计数，支持同类型物品独立显示
        /// 原理：depositShop.entries 中每个物品都是独立的 Entry，即使 TypeID 相同
        /// </summary>
        private static void HideInvalidUIEntries()
        {
            try
            {
                var shopView = StockShopView.Instance;
                if (shopView == null) return;

                InitializeReflection();
                if (entryTemplateField == null) return;

                var entryTemplate = entryTemplateField.GetValue(shopView) as StockShopItemEntry;
                if (entryTemplate == null) return;

                Transform entriesParent = entryTemplate.transform.parent;
                if (entriesParent == null) return;

                // 当前有效的 Entry 数量（每个寄存物品对应一个 Entry）
                int validEntryCount = depositShop != null ? depositShop.entries.Count : 0;

                ModBehaviour.DevLog("[StorageDepositService] HideInvalidUIEntries: 有效 Entry 数量=" + validEntryCount);

                int hiddenCount = 0;
                int keptCount = 0;

                foreach (Transform child in entriesParent)
                {
                    // 跳过模板对象
                    if (child == entryTemplate.transform) continue;

                    var uiEntry = child.GetComponent<StockShopItemEntry>();
                    if (uiEntry == null) continue;

                    var stockEntry = uiEntry.Target;

                    // 检查这个 UI 条目的 Entry 是否在当前有效集合中
                    bool isValid = IsCurrentDepositEntry(stockEntry);

                    if (!isValid && child.gameObject.activeSelf)
                    {
                        // Entry 不在有效集合中，隐藏它
                        child.gameObject.SetActive(false);
                        hiddenCount++;
                        int typeID = stockEntry != null ? stockEntry.ItemTypeID : -1;
                        ModBehaviour.DevLog("[StorageDepositService] 隐藏无效条目: TypeID=" + typeID);
                    }
                    else if (isValid)
                    {
                        keptCount++;
                    }
                }

                ModBehaviour.DevLog("[StorageDepositService] HideInvalidUIEntries: 隐藏=" + hiddenCount + ", 保留=" + keptCount);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 隐藏无效 UI 条目失败: " + e.Message);
            }
        }

        /// <summary>
        /// 计算所有寄存物品的总取回费用
        /// </summary>
        private static int CalculateTotalRetrieveFee()
        {
            int totalFee = 0;
            var items = DepositDataManager.GetAllItems();

            foreach (var item in items)
            {
                if (item != null)
                {
                    totalFee += item.GetCurrentFee();
                }
            }

            return totalFee;
        }

        /// <summary>
        /// 检查玩家是否能支付全部取回费用。
        /// 与实际扣费保持同一口径：同时计算账户余额与身上现金。
        /// </summary>
        private static bool CanAffordRetrieveFee(int totalFee)
        {
            if (totalFee <= 0)
            {
                return true;
            }

            try
            {
                if (courierNPCTransform != null &&
                    ModBehaviour.Instance != null &&
                    ModBehaviour.Instance.IsZombieModeTemporaryRealNpc(courierNPCTransform))
                {
                    return ModBehaviour.Instance.CanAffordZombieModePurificationPointsForRealNpc(courierNPCTransform, totalFee);
                }

                return new Cost(totalFee).Enough;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 检查取回费用失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// "全部取出"按钮点击事件
        /// </summary>
        private static void OnRetrieveAllClicked()
        {
            if (!isServiceActive) return;
            if (IsTransactionBusy || !DepositDataManager.CanWrite)
            {
                ModBehaviour.DevLog("[StorageDepositService] 全部取出正在进行中，忽略重复点击");
                return;
            }

            int itemCount = DepositDataManager.GetItemCount();
            if (itemCount == 0)
            {
                ModBehaviour.DevLog("[StorageDepositService] 没有物品可取出");
                return;
            }

            int totalFee = CalculateTotalRetrieveFee();
            if (!CanAffordRetrieveFee(totalFee))
            {
                string msg = IsZombieModeTemporaryCourierRequisitionService()
                    ? GetTemporaryCourierRequisitionInsufficientText()
                    : LocalizationHelper.GetLocalizedText("BossRush_StorageService_InsufficientFunds");
                NotificationText.Push(msg);
                ModBehaviour.DevLog("[StorageDepositService] 全部取出余额不足，已跳过物品恢复");
                return;
            }

            // 执行全部取出
            RetrieveAllItemsAsync(totalFee).Forget();
        }

        /// <summary>
        /// 公共方法：全部取出（供 DepositLinkClickHandler 调用）
        /// </summary>
        public static void OnRetrieveAllClickedPublic()
        {
            OnRetrieveAllClicked();
        }

        /// <summary>
        /// 异步取出所有物品
        /// </summary>
        private static async UniTaskVoid RetrieveAllItemsAsync(int totalFee)
        {
            DepositTransaction transaction = TryBeginTransaction();
            if (transaction == null) return;
            isRetrieveAllInProgress = true;
            List<RetrieveAllDepositItem> restoredItems = null;
            int paidFee = 0;
            int deliveredFee = 0;
            try
            {
                var depositedItems = DepositDataManager.GetAllItems();
                var failedRestoreIndices = new List<int>();
                restoredItems = await TryRestoreAllDepositItemsForRetrieveAll(depositedItems, failedRestoreIndices, transaction);
                if (!IsCurrentTransaction(transaction) || restoredItems.Count == 0) return;
                int payableFee = CalculateRetrieveAllRestoredFee(restoredItems);
                if (!TryPayRetrieveFee(payableFee, "ZombieModeTempCourierDepositRetrieveAll", transaction))
                {
                    NotificationText.Push(transaction.Requisition ? GetTemporaryCourierRequisitionInsufficientText()
                        : LocalizationHelper.GetLocalizedText("BossRush_StorageService_InsufficientFunds"));
                    return;
                }
                paidFee = payableFee;
                var batch = new List<DepositedItemData>(restoredItems.Count);
                var byRecord = new Dictionary<DepositedItemData, RetrieveAllDepositItem>();
                foreach (var restored in restoredItems)
                {
                    batch.Add(restored.DepositData);
                    byRecord.Add(restored.DepositData, restored);
                }
                if (!IsCurrentTransaction(transaction)) return;
                bool committed = DepositDataManager.TryWithdraw(batch, row =>
                {
                    if (!IsCurrentTransaction(transaction)) return false;
                    var restored = byRecord[row];
                    if (restored.RestoredItem == null || !TryDeliverRetrievedItem(restored.RestoredItem)) return false;
                    restored.RestoredItem = null;
                    deliveredFee += Mathf.Max(0, restored.Fee);
                    return true;
                });
                if (!committed || !DepositDataManager.CanWrite)
                {
                    NotificationText.Push(L10n.T("寄存保存失败，请重新打开寄存。", "Storage save failed. Please reopen storage."));
                    return;
                }
                if (IsCurrentTransaction(transaction))
                {
                    foreach (Item display in depositItemInstances.Values) CleanupSingleRetrievedItem(display);
                    depositItemInstances.Clear();
                    RefreshShopEntries();
                    RefreshShopUI();
                    UpdateRetrieveAllButton();
                    NotificationText.Push(failedRestoreIndices.Count > 0 || deliveredFee < paidFee
                        ? L10n.T("部分物品取出失败，失败物品已保留。", "Some items could not be retrieved and were kept in storage.")
                        : LocalizationHelper.GetLocalizedText("BossRush_StorageService_Retrieved"));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] 全部取出失败，未交付记录保留: " + e.Message);
            }
            finally
            {
                // 征用令按一次取回结算，有收费物品交付后不按原现金估值返钱。
                int refundFee = transaction.Requisition && deliveredFee > 0 ? 0 : paidFee - deliveredFee;
                RefundRetrieveFee(refundFee, refundFee > 0, transaction);
                CleanupRestoredRetrieveAllItems(restoredItems);
                if (ReferenceEquals(transactionOwner, transaction))
                {
                    isRetrieveAllInProgress = false;
                    EndTransaction(transaction);
                }
            }
        }

        private static async UniTask<List<RetrieveAllDepositItem>> TryRestoreAllDepositItemsForRetrieveAll(
            List<DepositedItemData> depositedItems,
            List<int> failedRestoreIndices, DepositTransaction transaction)
        {
            List<RetrieveAllDepositItem> restoredItems = new List<RetrieveAllDepositItem>();
            if (depositedItems == null)
            {
                return restoredItems;
            }

            for (int i = depositedItems.Count - 1; i >= 0; i--)
            {
                if (!IsCurrentTransaction(transaction)) break;
                DepositedItemData depositedItem = depositedItems[i];
                if (depositedItem == null || depositedItem.itemData == null)
                {
                    failedRestoreIndices.Add(i);
                    continue;
                }

                Item restoredItem = null;
                try
                {
                    restoredItem = await ItemTreeData.InstantiateAsync(depositedItem.itemData);
                    if (!IsCurrentTransaction(transaction))
                    {
                        CleanupSingleRetrievedItem(restoredItem);
                        break;
                    }
                    if (restoredItem == null)
                    {
                        failedRestoreIndices.Add(i);
                        ModBehaviour.DevLog("[StorageDepositService] [WARNING] 取出物品恢复为空: index=" + i);
                        continue;
                    }

                    CustomItemRuntimeStateHelper.RestoreRuntimeState(restoredItem, "StorageDeposit.RetrieveAll");
                    RetrieveAllDepositItem restored = new RetrieveAllDepositItem();
                    restored.DepositIndex = i;
                    restored.DepositData = depositedItem;
                    restored.RestoredItem = restoredItem;
                    restored.Fee = depositedItem.GetCurrentFee();
                    restoredItems.Add(restored);
                }
                catch (Exception e)
                {
                    CleanupSingleRetrievedItem(restoredItem);
                    failedRestoreIndices.Add(i);
                    ModBehaviour.DevLog("[StorageDepositService] [WARNING] 取出物品失败: index=" + i + ", error=" + e.Message);
                }
            }

            return restoredItems;
        }

        private static int CalculateRetrieveAllRestoredFee(List<RetrieveAllDepositItem> restoredItems)
        {
            int total = 0;
            if (restoredItems == null)
            {
                return total;
            }

            for (int i = 0; i < restoredItems.Count; i++)
            {
                RetrieveAllDepositItem restored = restoredItems[i];
                if (restored != null)
                {
                    total += Mathf.Max(0, restored.Fee);
                }
            }

            return total;
        }

        private static bool TryPayRetrieveFee(int totalFee, string reason, DepositTransaction transaction = null)
        {
            if (totalFee <= 0)
            {
                return true;
            }

            Transform npc = transaction != null ? transaction.Npc : courierNPCTransform;
            bool requisition = transaction != null ? transaction.Requisition : IsZombieModeTemporaryCourierRequisitionService();
            if (requisition && ModBehaviour.Instance != null)
            {
                return ModBehaviour.Instance.TrySpendZombieModePurificationPointsForRealNpc(
                    npc,
                    totalFee,
                    reason);
            }

            Cost cost = new Cost(totalFee);
            if (!cost.Enough)
            {
                return false;
            }

            cost.Pay();
            return true;
        }

        private static void RefundRetrieveFee(int totalFee, bool shouldRefund, DepositTransaction transaction = null)
        {
            if (!shouldRefund || totalFee <= 0)
            {
                return;
            }

            try
            {
                if (transaction != null && transaction.Slot != Saves.SavesSystem.CurrentSlot) return;
                Transform npc = transaction != null ? transaction.Npc : courierNPCTransform;
                bool requisition = transaction != null ? transaction.Requisition : IsZombieModeTemporaryCourierRequisitionService();
                if (requisition && ModBehaviour.Instance != null)
                {
                    ModBehaviour.Instance.RefundZombieModePurificationPointsForRealNpc(npc, totalFee, true);
                    return;
                }

                EconomyManager.Add(totalFee);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 全部取出退款失败: " + e.Message);
            }
        }

        private static void CleanupRestoredRetrieveAllItems(List<RetrieveAllDepositItem> restoredItems)
        {
            if (restoredItems == null)
            {
                return;
            }

            for (int i = 0; i < restoredItems.Count; i++)
            {
                RetrieveAllDepositItem restored = restoredItems[i];
                if (restored == null || restored.RestoredItem == null)
                {
                    continue;
                }

                try
                {
                    restored.RestoredItem.DestroyTree();
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[StorageDepositService] [WARNING] 清理未发放取出物品失败: " + e.Message);
                    try
                    {
                        if (restored.RestoredItem.gameObject != null)
                        {
                            UnityEngine.Object.Destroy(restored.RestoredItem.gameObject);
                        }
                    }
                    catch (Exception destroyEx)
                    {
                        ModBehaviour.DevLog("[StorageDepositService] [WARNING] 销毁未发放取出物品失败: " + destroyEx.Message);
                    }
                }

                restored.RestoredItem = null;
            }
        }

        /// <summary>
        /// 清理"全部取出"和"全部丢弃"按钮（恢复原有组件状态）
        /// </summary>
        private static void CleanupRetrieveAllButton()
        {
            // 销毁"全部取出"按钮
            if (retrieveAllButtonObj != null)
            {
                UnityEngine.Object.Destroy(retrieveAllButtonObj);
                retrieveAllButtonObj = null;
            }

            // 销毁"全部丢弃"按钮
            if (discardAllButtonObj != null)
            {
                UnityEngine.Object.Destroy(discardAllButtonObj);
                discardAllButtonObj = null;
            }

            // 恢复被隐藏的"下次刷新"标签
            if (hiddenRefreshLabel != null)
            {
                hiddenRefreshLabel.SetActive(true);
                ModBehaviour.DevLog("[StorageDepositService] 已恢复'下次刷新'标签");
                hiddenRefreshLabel = null;
            }

            // 恢复原有的 refreshCountDown 组件
            if (originalRefreshCountDown != null)
            {
                originalRefreshCountDown.gameObject.SetActive(true);
                originalRefreshCountDown = null;
            }

            retrieveAllButton = null;
            retrieveAllText = null;
            discardAllButton = null;
            discardAllText = null;

            if (quickDepositButtonObj != null)
            {
                UnityEngine.Object.Destroy(quickDepositButtonObj);
                quickDepositButtonObj = null;
            }

            quickDepositButton = null;
            quickDepositButtonText = null;
        }

        /// <summary>
        /// 更新详情面板的价格显示
        /// 寄存时显示 0（免费），取回时显示正确的寄存费
        /// 【修复】不再硬编码为 "0"，而是根据当前选中的条目显示正确的取回费用
        /// </summary>
        private static void UpdatePriceDisplay()
        {
            try
            {
                var shopView = StockShopView.Instance;
                if (shopView == null || priceTextField == null) return;

                var priceText = priceTextField.GetValue(shopView) as TMPro.TextMeshProUGUI;
                if (priceText == null) return;

                // 获取当前选中条目对应的正确寄存费
                int fee = 0;
                var selectedEntry = shopView.GetSelection();
                if (selectedEntry != null && selectedEntry.Target != null)
                {
                    int depositIndex;
                    if (entryIndexMapping.TryGetValue(selectedEntry.Target, out depositIndex))
                    {
                        var depositedItems = DepositDataManager.GetAllItems();
                        if (depositIndex >= 0 && depositIndex < depositedItems.Count)
                        {
                            fee = depositedItems[depositIndex].GetCurrentFee();
                        }
                    }
                }

                priceText.text = FormatRetrieveFeeText(fee);
            }
            catch (Exception e)
            {
                NPCExceptionHandler.LogAndIgnore(e, "StorageDepositService.UpdatePriceDisplay");
            }
        }

        private static string FormatRetrieveFeeText(int fee, bool showCashSymbol = false)
        {
            if (IsZombieModeTemporaryCourierRequisitionService())
            {
                return L10n.T("战地支援令 ", "Field Requisitions ") + ZombieModeTuning.RequisitionFeeForService(fee);
            }

            return (showCashSymbol ? L10n.T("￥", "$") : string.Empty) + fee.ToString("N0");
        }

        private static bool IsZombieModeTemporaryCourierRequisitionService()
        {
            return courierNPCTransform != null &&
                   ModBehaviour.Instance != null &&
                   ModBehaviour.Instance.IsZombieModeTemporaryRealNpc(courierNPCTransform);
        }

        private static string GetTemporaryCourierRequisitionInsufficientText()
        {
            return L10n.T("战地支援令不足。", "Not enough Field Requisitions.");
        }

        private static IEnumerator UpdateSingleRetrieveUiNextFrame()
        {
            yield return null;
            UpdateSingleRetrieveUi();
        }

        private static void UpdateSingleRetrieveUiDeferred()
        {
            if (!IsZombieModeTemporaryCourierRequisitionService() || ModBehaviour.Instance == null)
            {
                return;
            }

            ModBehaviour.Instance.StartCoroutine(UpdateSingleRetrieveUiNextFrame());
        }

        private static void UpdateSingleRetrieveUi()
        {
            if (!IsZombieModeTemporaryCourierRequisitionService())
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

                int fee = 0;
                var selectedEntry = shopView.GetSelection();
                if (selectedEntry != null && selectedEntry.Target != null)
                {
                    int depositIndex;
                    if (entryIndexMapping.TryGetValue(selectedEntry.Target, out depositIndex))
                    {
                        var depositedItems = DepositDataManager.GetAllItems();
                        if (depositIndex >= 0 && depositIndex < depositedItems.Count)
                        {
                            fee = depositedItems[depositIndex].GetCurrentFee();
                        }
                    }
                }

                bool canAfford = fee <= 0 || ModBehaviour.Instance.CanAffordZombieModePurificationPointsForRealNpc(courierNPCTransform, fee);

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
                        interactionText.text = canAfford
                            ? L10n.T("取回（战地支援令）", "Retrieve (Field Requisition)")
                            : L10n.T("战地支援令不足", "Not enough Field Requisitions");
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 更新单件取回战地支援令 UI 失败: " + e.Message);
            }
        }

        /// <summary>
        /// 恢复原始 UI 文字
        /// </summary>
        private static void RestoreShopUIText()
        {
            try
            {
                var shopView = StockShopView.Instance;
                if (shopView != null && textSellField != null && originalTextSell != null)
                {
                    textSellField.SetValue(shopView, originalTextSell);
                    ModBehaviour.DevLog("[StorageDepositService] 已恢复售出按钮文字");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 恢复 UI 文字失败: " + e.Message);
            }

            originalTextSell = null;
        }

        // ============================================================================
        // 私有方法 - 清理和告别
        // ============================================================================

        /// <summary>
        /// 显示告别气泡
        /// </summary>
        private static void ShowGoodbyeBubble(Transform npcTransform)
        {
            if (npcTransform == null) return;

            try
            {
                string farewell = LocalizationHelper.GetLocalizedText("BossRush_StorageDeposit_Farewell");

                UniTaskExtensions.Forget(
                    Duckov.UI.DialogueBubbles.DialogueBubblesManager.Show(
                        farewell, npcTransform, BUBBLE_Y_OFFSET, false, false, -1f, GOODBYE_BUBBLE_DURATION)
                );

                ModBehaviour.DevLog("[StorageDepositService] 显示告别气泡: " + farewell);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 显示告别气泡失败: " + e.Message);
            }
        }

        /// <summary>
        /// 清理资源
        /// </summary>
        private static void Cleanup()
        {
            depositSessionGeneration++;
            transactionOwner = null;
            isServiceActive = false;
            // 清理"全部取出"按钮
            CleanupRetrieveAllButton();

            if (playerInventory != null)
            {
                playerInventory.onContentChanged -= OnPlayerInventoryContentChanged;
                playerInventory = null;
            }

            // 销毁缓存的物品实例
            foreach (var kvp in depositItemInstances)
            {
                if (kvp.Value != null && kvp.Value.gameObject != null)
                {
                    UnityEngine.Object.Destroy(kvp.Value.gameObject);
                }
            }
            depositItemInstances.Clear();

            // 销毁商店对象
            if (shopObject != null)
            {
                UnityEngine.Object.Destroy(shopObject);
                shopObject = null;
            }

            depositShop = null;
            courierNPCTransform = null;
            courierController = null;
            courierMovement = null;
            entryIndexMapping.Clear();
            pendingDepositItem = null;
            isQuickDepositInProgress = false;
            isRetrieveAllInProgress = false;
            hoveredDepositLink = null;

            ModBehaviour.DevLog("[StorageDepositService] 资源清理完成");
        }

        /// <summary>
        /// 播放鸭子叫声（使用反射调用原版 AudioManager）
        /// </summary>
        private static void PlayQuackSound()
        {
            try
            {
                // 获取玩家角色
                CharacterMainControl player = CharacterMainControl.Main;
                if (player != null && BossRushOfficialAudio.HasPost)
                {
                    // 经 BossRushOfficialAudio 调官方 AudioManager.Post（避免 FMOD 程序集依赖）
                    object instance;
                    Exception error;
                    if (!BossRushOfficialAudio.TryPost("Char/Voice/PlayerQuak", player.gameObject, out instance, out error)) throw error;
                    ModBehaviour.DevLog("[StorageDepositService] 播放鸭子叫声");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StorageDepositService] [WARNING] 播放叫声失败: " + e.Message);
            }
        }
    }
}
