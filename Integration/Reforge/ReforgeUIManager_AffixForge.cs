// ============================================================================
// ReforgeUIManager_AffixForge.cs - 锻造 UI 的「词缀锻造」模式（ReforgeUIManager 的 partial 续）
// ============================================================================
// 模块职责：
//   重铸与词缀锻造共用官方 ItemDecomposeView 这一套被劫持的界面。本文件只放
//   「词缀模式与重铸模式的差异」，重铸模式的语义一行不改：
//     - 背包/仓库过滤谓词换成 AffixForgeSystem.CanAffixForge
//     - 隐藏金钱滑块 / 正负极性倾向滑块 / 冷淬液计数（词缀费用固定、不做加权）
//     - 主按钮文字改「随机词缀 · 价钱」
//     - 右侧插一块词缀面板：≤3 行，图标 56px + 名称 + 一句话描述 + 操作列（已锁定标签 / 锁定 / 解锁，解锁先确认）
//     - probabilityText 复用成「费用 / 熔石 / 提示」三行文本
//
// 为什么模式枚举与状态字段声明在这个新文件里：
//   ForgeUIMode 与 currentForgeMode 放在新 partial 文件，共享文件（ReforgeUIManager.cs /
//   _ComparisonAndState.cs / _RuntimeAndCleanup.cs）只需要各插一行分流调用，
//   零字段新增、零语义改写。分流点清单见交付说明。
//
// 硬约束（AGENTS 4.14 UI 共享库）：
//   1. 本面板寄生在官方 View 的 Canvas 下，**不新建 Canvas**，因此不涉及 sortingOrder；
//      将来若需要独立 Canvas 必须用 BossRushUILayers 常量，禁止魔法数字。
//   2. 颜色一律取 BossRushHudColors，底图一律 BossRushUI.ApplyPanelSkin。
//   3. 文本一律 ZombieModeUIHelper.CreateTMPText（内部已 GetGameFont），新文本用 TMP；
//      严禁 Resources.GetBuiltinResource<Font>("Arial.ttf")（渲染不了中文）。
//   4. 按钮回调必须是命名方法且不捕获 Item —— 三个槽各配一个薄包装方法，
//      内部现取 selectedItem，避免闭包持有已销毁的物品引用。
//   5. 两模式共用同一条关闭路径（ReforgeUIMonitor → Cleanup），
//      CleanupAffixForgeUI 必须把模式复位成 Reforge，这是互踩的最后一道防线。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ItemStatsSystem;

namespace BossRush
{
    /// <summary>锻造 UI 的两种模式。现有调用一律 Reforge，语义零变化。</summary>
    internal enum ForgeUIMode
    {
        Reforge = 0,
        AffixForge = 1
    }

    public static partial class ReforgeUIManager
    {
        // ============================================================================
        // 常量（避免魔法数字）
        // ============================================================================
        private const string AFFIX_PANEL_NAME = "AffixForgePanel";
        private const int AFFIX_PANEL_WIDTH = 540;
        private const int AFFIX_PANEL_PADDING = 8;
        private const int AFFIX_PANEL_SPACING = 6;
        private const int AFFIX_PANEL_CORNER_RADIUS = 8;
        private const int AFFIX_ICON_SIZE = 56;
        private const int AFFIX_ROW_HEIGHT = 100;
        private const int AFFIX_STONE_ROW_HEIGHT = 44;
        private const int AFFIX_STONE_ICON_SIZE = 36;
        private const int AFFIX_NAME_FONT_SIZE = 26;
        // 游戏中文字体行高约为字号的 1.45 倍，再加 TMP 上下 margin；框高低于它时 TMP 会把整行名字清空。
        private const int AFFIX_NAME_MIN_HEIGHT = (int)(AFFIX_NAME_FONT_SIZE * 1.5f) + 4;
        private const int AFFIX_DESC_FONT_SIZE = 20;
        private const int AFFIX_STONE_FONT_SIZE = 22;
        private const int AFFIX_LOCK_BUTTON_WIDTH = 84;
        private const int AFFIX_LOCK_BUTTON_HEIGHT = 38;
        private const int AFFIX_LOCK_FONT_SIZE = 18;
        // 「已锁定」标签：16 号单行，框高 ≥ 16×1.45+4 = 27.2（TMP Ellipsis 首行放不下会整串清空）。
        private const int AFFIX_LOCKED_TAG_FONT_SIZE = 16;
        private const int AFFIX_LOCKED_TAG_HEIGHT = 28;

        // 槽操作列（2026-09-24 UI 共识对照审查 A-04…A-06）：
        //   已锁 = 不可点的「已锁定」标签（WarningText 字，不铺实心底）+ 小号「解锁」（红描边红字，点了先确认：锁定花的熔石不退）；
        //   未锁且还能锁 = 次级「锁定 ×N」；最后一个可重铸的槽不挂「锁定」，描述行写原因（与 LockSlot 同一判据）。
        // 按钮外观见 _Feel.cs 的 ApplyAffixLockButtonLook。

        // ============================================================================
        // 状态
        // ============================================================================
        private static ForgeUIMode currentForgeMode = ForgeUIMode.Reforge;

        /// <summary>OpenAffixForgeUI 置位，被 OpenUI 首行的 EnsureDefaultForgeMode 消费。</summary>
        private static bool affixEntryPending;

        private static GameObject affixPanelRoot;
        private static GameObject affixStoneContainer;
        private static TextMeshProUGUI affixStoneCountText;
        private static readonly List<AffixRowWidgets> affixRows = new List<AffixRowWidgets>();
        private static bool affixForging;
        private static Coroutine affixSelectionRefreshCoroutine;

        // 被词缀模式隐藏的重铸控件，关闭时按自己的记录还原（Cleanup 会先把共享引用置 null）
        private static GameObject affixHiddenMoneySliderRoot;

        private sealed class AffixRowWidgets
        {
            public GameObject Root;
            public Image Icon;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI DescText;
            public LayoutElement RowLayout;
            public LayoutElement NameLayout;
            public LayoutElement DescriptionLayout;
            public Button LockButton;
            public TextMeshProUGUI LockButtonText;
            public TextMeshProUGUI LockedTag;
            public int SlotIndex;
        }

        // ============================================================================
        // 入口与模式切换
        // ============================================================================

        /// <summary>当前锻造模式。</summary>
        internal static ForgeUIMode CurrentForgeMode
        {
            get { return currentForgeMode; }
        }

        internal static void SetForgeMode(ForgeUIMode mode)
        {
            currentForgeMode = mode;
        }

        /// <summary>
        /// 以词缀模式打开锻造 UI。复用重铸那条 OpenUI 路径（含 ItemDecomposeView 的 null 守卫、
        /// 延迟改 UI 协程与 ReforgeUIMonitor），只是先把模式置成 AffixForge。
        /// </summary>
        public static void OpenAffixForgeUI(GoblinNPCController controller)
        {
            try
            {
                if (ModBehaviour.Instance == null || !ModBehaviour.Instance.IsAffixForgeConfiguredEnabled())
                {
                    ModBehaviour.DevLog("[AffixForgeUI] 开关未开启，忽略打开请求");
                    return;
                }

                affixEntryPending = true;
                currentForgeMode = ForgeUIMode.AffixForge;
                affixForging = false;

                OpenUI(controller);

                ModBehaviour.DevLog("[AffixForgeUI] UI 已打开（词缀锻造模式）");
            }
            catch (Exception e)
            {
                affixEntryPending = false;
                currentForgeMode = ForgeUIMode.Reforge;
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 打开词缀锻造 UI 失败: " + e.Message);
            }
        }

        /// <summary>
        /// 由 OpenUI 首行调用。只有本次打开确实来自 OpenAffixForgeUI 时才保持词缀模式，
        /// 其余一切入口（重铸子交互、丧尸模式临时哥布林）一律复位成重铸。
        /// </summary>
        internal static void EnsureDefaultForgeMode()
        {
            if (affixEntryPending)
            {
                affixEntryPending = false;
                currentForgeMode = ForgeUIMode.AffixForge;
                return;
            }

            currentForgeMode = ForgeUIMode.Reforge;
        }

        /// <summary>
        /// 背包/仓库格子的可选谓词。两模式共用一个入口，共享文件只需把
        /// ReforgeSystem.CanReforge(e) 换成本方法。
        /// </summary>
        internal static bool IsForgeSelectable(Item e)
        {
            if (e == null)
            {
                return true;
            }

            try
            {
                if (currentForgeMode == ForgeUIMode.AffixForge)
                {
                    return AffixForgeSystem.CanAffixForge(e);
                }

                return ReforgeSystem.CanReforge(e);
            }
            catch
            {
                return false;
            }
        }

        // ============================================================================
        // 六个分流点（共享文件各插一行 `if (AffixForge_HandleXxx()) return;`）
        // ============================================================================

        /// <summary>接管 ReapplyModifications。</summary>
        internal static bool AffixForge_HandleReapply()
        {
            if (currentForgeMode != ForgeUIMode.AffixForge)
            {
                return false;
            }

            try
            {
                ModifyInventoryFilter();
                ModifySlider();          // 先拿到 moneySlider 引用，随后整块隐藏
                HideReforgeOnlyWidgets();
                ApplyAffixButtonText();
                RefreshAffixPanel();
                UpdateAffixStoneCount();
                UpdateAffixProbabilityText();
                UpdateAffixButtonInteractable();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 重新应用修改失败: " + e.Message);
            }

            return true;
        }

        /// <summary>接管 BuildDelayedUIElements（共享文件里配 `yield break;`）。</summary>
        internal static bool AffixForge_HandleDelayedBuild()
        {
            if (currentForgeMode != ForgeUIMode.AffixForge)
            {
                return false;
            }

            try
            {
                BuildAffixPanel();
                HideReforgeOnlyWidgets();
                ApplyAffixButtonText();
                RefreshAffixPanel();
                UpdateAffixStoneCount();
                UpdateAffixProbabilityText();
                UpdateAffixButtonInteractable();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 延迟构建词缀面板失败: " + e.Message);
            }

            return true;
        }

        /// <summary>
        /// 接管 OnItemSelectionChanged 的后半段。
        /// 词缀模式下【不创建】属性锁定交互（PropertyEntryInteractable 是重铸专用），
        /// 也不做预制体属性对比。
        /// </summary>
        internal static bool AffixForge_HandleSelectionChanged()
        {
            if (currentForgeMode != ForgeUIMode.AffixForge)
            {
                return false;
            }

            try
            {
                ScheduleAffixSelectionRefresh();
                bool forgeable = selectedItem != null && AffixForgeSystem.CanAffixForge(selectedItem);

                if (targetNameDisplay != null)
                {
                    targetNameDisplay.text = selectedItem != null ? selectedItem.DisplayName : "-";
                }

                if (noItemSelectedIndicator != null)
                {
                    noItemSelectedIndicator.SetActive(selectedItem == null);
                }

                if (reforgeButton != null)
                {
                    reforgeButton.gameObject.SetActive(forgeable);
                }

                FixCannotForgeIndicator(forgeable);
                FixNoItemSelectedIndicator();
                HideReforgeOnlyWidgets();
                ApplyAffixButtonText();
                RefreshAffixPanel();
                UpdateAffixStoneCount();
                UpdateAffixProbabilityText();
                UpdateAffixButtonInteractable();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 选择变化处理失败: " + e.Message);
            }

            return true;
        }

        // 官方选物回调可能在我们的回调之后执行 Setup，按分解配方再次隐藏按钮。
        // 合并到下一帧刷新，既不依赖事件订阅顺序，也不在 Update 中反复扫描 UI。
        private static void ScheduleAffixSelectionRefresh()
        {
            StopAffixSelectionRefresh();
            if (ModBehaviour.Instance != null)
            {
                affixSelectionRefreshCoroutine = ModBehaviour.Instance.StartCoroutine(RefreshAffixSelectionAfterOfficialUI());
            }
        }

        private static void StopAffixSelectionRefresh()
        {
            if (affixSelectionRefreshCoroutine != null && ModBehaviour.Instance != null)
            {
                ModBehaviour.Instance.StopCoroutine(affixSelectionRefreshCoroutine);
            }
            affixSelectionRefreshCoroutine = null;
        }

        private static System.Collections.IEnumerator RefreshAffixSelectionAfterOfficialUI()
        {
            yield return null;
            affixSelectionRefreshCoroutine = null;
            if (!isReforgeMode || currentForgeMode != ForgeUIMode.AffixForge || decomposeView == null || !decomposeView.open)
            {
                yield break;
            }

            // 只消费当前选择；快速连点、取消选择不能把旧物品的状态写回新面板。
            selectedItem = Duckov.UI.ItemUIUtilities.SelectedItem;

            // 词缀行也必须在这一帧重刷：官方 Setup 在我们的选物回调**之后**才跑完，
            // 此前这里只修按钮，于是玩家看到的是「按钮对了、词缀名整列空着」
            // （owner 2026-09-20 实测「装备的词缀名不见了」）。
            // BuildAffixPanel 幂等：面板已在就只是 SetActive(true)，不重建行控件。
            BuildAffixPanel();
            HideReforgeOnlyWidgets();
            RefreshAffixPanel();
            UpdateAffixStoneCount();
            UpdateAffixProbabilityText();

            if (targetNameDisplay != null)
            {
                targetNameDisplay.text = selectedItem != null ? selectedItem.DisplayName : "-";
            }

            AffixForge_HandleButtonState();
        }

        /// <summary>接管 ResetButtonState 与 UpdateReforgeButtonInteractable。</summary>
        internal static bool AffixForge_HandleButtonState()
        {
            if (currentForgeMode != ForgeUIMode.AffixForge)
            {
                return false;
            }

            try
            {
                bool forgeable = selectedItem != null && AffixForgeSystem.CanAffixForge(selectedItem);

                if (reforgeButton != null)
                {
                    reforgeButton.gameObject.SetActive(forgeable);
                }

                ApplyAffixButtonText();
                FixCannotForgeIndicator(forgeable);
                FixNoItemSelectedIndicator();
                if (noItemSelectedIndicator != null)
                {
                    noItemSelectedIndicator.SetActive(selectedItem == null);
                }

                if (resultDisplayObj != null)
                {
                    resultDisplayObj.SetActive(false);
                }

                if (probabilityText != null)
                {
                    probabilityText.gameObject.SetActive(true);
                }

                HideReforgeOnlyWidgets();
                UpdateAffixProbabilityText();
                UpdateAffixButtonInteractable();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 按钮状态处理失败: " + e.Message);
            }

            return true;
        }

        /// <summary>接管 UpdateProbabilityDisplay。</summary>
        internal static bool AffixForge_HandleProbabilityDisplay()
        {
            if (currentForgeMode != ForgeUIMode.AffixForge)
            {
                return false;
            }

            try
            {
                UpdateAffixProbabilityText();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 更新费用显示失败: " + e.Message);
            }

            return true;
        }

        /// <summary>接管 OnReforgeButtonClick。</summary>
        internal static bool AffixForge_HandleButtonClick()
        {
            if (currentForgeMode != ForgeUIMode.AffixForge)
            {
                return false;
            }

            try
            {
                if (affixForging || selectedItem == null)
                {
                    return true;
                }

                affixForging = true;
                AffixForgeResult result = null;
                try
                {
                    result = AffixForgeSystem.RollUnlockedSlots(selectedItem);
                }
                finally
                {
                    affixForging = false;
                }

                if (result != null && result.Success && BossRushAudioManager.Instance != null)
                {
                    BossRushAudioManager.Instance.PlayReforgeSFX();
                }

                RefreshAffixPanel();
                UpdateAffixStoneCount();
                ShowAffixResultMessage(result);
                UpdateAffixButtonInteractable();

                // UD-29：新词缀行依次淡入、描边短暂换成稀有度色，抽到稀有播 UI/level_up
                if (result != null && result.Success)
                {
                    PlayAffixRollReveal();
                }

                // 上面四个刷新的都是 Mod 自建面板；官方物品详情面板没人动，
                // 新词缀行要玩家重新点一次物品才出现。复用重铸成功后的同一条刷新链
                // （RefreshItemDetailsDisplay 内部走缓存好的 ItemDetailsDisplay.Setup 反射）。
                if (result != null && result.Success)
                {
                    RefreshItemDetailsDisplay();
                }
            }
            catch (Exception e)
            {
                affixForging = false;
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 执行词缀锻造失败: " + e.Message);
            }

            return true;
        }

        // ============================================================================
        // 清理
        // ============================================================================

        /// <summary>
        /// 由 Cleanup() 调用。注意 Cleanup 在调用本方法之前已经把 moneySlider /
        /// probabilityText 等共享引用置 null，所以还原被隐藏的控件只能靠本文件自己的记录。
        /// </summary>
        internal static void CleanupAffixForgeUI()
        {
            StopAffixSelectionRefresh();
            try
            {
                if (affixPanelRoot != null)
                {
                    affixPanelRoot.SetActive(false);
                }

                if (affixStoneContainer != null)
                {
                    affixStoneContainer.SetActive(false);
                }

                // 金钱滑块是官方控件，重铸模式还要用，必须还原
                if (affixHiddenMoneySliderRoot != null)
                {
                    affixHiddenMoneySliderRoot.SetActive(true);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [WARNING] 清理词缀 UI 异常: " + e.Message);
            }

            affixPanelRoot = null;
            affixStoneContainer = null;
            affixStoneCountText = null;
            affixHiddenMoneySliderRoot = null;
            affixRows.Clear();
            affixForging = false;
            affixEntryPending = false;

            // 模式复位：两模式互踩的最后一道防线
            currentForgeMode = ForgeUIMode.Reforge;
        }

        /// <summary>由 ResetStaticCaches() 末尾调用。</summary>
        internal static void ResetAffixForgeStaticCaches()
        {
            CleanupAffixForgeUI();
        }

        // ============================================================================
        // 面板刷新
        // ============================================================================

        private static void RefreshAffixPanel()
        {
            if (affixPanelRoot == null)
            {
                return;
            }

            bool forgeable = selectedItem != null && AffixForgeSystem.CanAffixForge(selectedItem);
            int capacity = forgeable ? AffixForgeSystem.GetSlotCount(selectedItem) : 0;

            for (int i = 0; i < affixRows.Count; i++)
            {
                AffixRowWidgets row = affixRows[i];
                if (row == null || row.Root == null)
                {
                    continue;
                }

                bool visible = row.SlotIndex <= capacity;
                row.Root.SetActive(visible);
                if (!visible)
                {
                    continue;
                }

                AffixSlotView view = default(AffixSlotView);
                bool hasSlot = AffixItemData.TryReadSlot(selectedItem, row.SlotIndex, out view);
                RefreshAffixRow(row, hasSlot, view);
                // 先按最窄文本列测量；长诅咒说明和英文不再被固定两行高度裁掉。
                float textWidth = AFFIX_PANEL_WIDTH - AFFIX_PANEL_PADDING * 2 - 8
                    - AFFIX_ICON_SIZE - AFFIX_LOCK_BUTTON_WIDTH - AFFIX_PANEL_SPACING * 2;
                float descriptionHeight = BossRushUI.MeasureTextHeight(row.DescText, textWidth,
                    AFFIX_DESC_FONT_SIZE * 2 + 8);
                row.DescriptionLayout.minHeight = row.DescriptionLayout.preferredHeight = descriptionHeight;
                // 名字行按实测行高给框：TMP 的 Ellipsis 在首行都放不下时整串清空，
                // 旧的「字号 + 6」比中文行高矮，名字因此整行消失（2026-09-22 实测）。
                float nameHeight = MeasureAffixNameHeight(row.NameText);
                row.NameLayout.minHeight = row.NameLayout.preferredHeight = nameHeight;
                row.RowLayout.minHeight = row.RowLayout.preferredHeight = Mathf.Max(AFFIX_ROW_HEIGHT,
                    descriptionHeight + nameHeight + 8);
            }
        }

        /// <summary>单行词缀名需要的框高（含 TMP margin），至少一行中文行高。</summary>
        private static float MeasureAffixNameHeight(TextMeshProUGUI nameText)
        {
            float minimum = AFFIX_NAME_MIN_HEIGHT;
            if (nameText == null || string.IsNullOrEmpty(nameText.text))
            {
                return minimum;
            }

            float measured = Mathf.Ceil(nameText.GetPreferredValues(
                nameText.text, float.PositiveInfinity, float.PositiveInfinity).y) + 2f;
            return Mathf.Max(minimum, measured);
        }

        private static void RefreshAffixRow(AffixRowWidgets row, bool hasSlot, AffixSlotView view)
        {
            if (!hasSlot || view.IsEmpty)
            {
                SetRowIcon(row, null);
                if (row.NameText != null)
                {
                    row.NameText.text = L10n.T("空词缀槽", "Empty Affix Slot");
                    row.NameText.color = BossRushHudColors.TextSecondary;
                }

                if (row.DescText != null)
                {
                    row.DescText.text = L10n.T("使用「随机词缀」为该槽注入一条词缀。", "Use Reroll Affixes to fill this slot.");
                    row.DescText.color = BossRushHudColors.TextSecondary;
                }

                SetSlotActions(row, false, false, false);
                return;
            }

            AffixDefinition definition = AffixDefinitions.Find(view.AffixId);
            if (definition == null)
            {
                // 未知 id fail-open：KV 原样保留，只是 UI 显示为未知
                SetRowIcon(row, null);
                if (row.NameText != null)
                {
                    row.NameText.text = L10n.T("未知词缀", "Unknown Affix");
                    row.NameText.color = BossRushHudColors.TextSecondary;
                }

                if (row.DescText != null)
                {
                    row.DescText.text = L10n.T("该词缀来自其它版本，暂不生效。", "This affix comes from another version and is inactive.");
                    row.DescText.color = BossRushHudColors.TextSecondary;
                }

                // 未知词缀不给解锁（解锁后下一次随机会把它抹掉），只标出锁定状态
                SetSlotActions(row, view.Locked, false, false);
                return;
            }

            SetRowIcon(row, TryLoadAffixIconSprite(definition));

            if (row.NameText != null)
            {
                row.NameText.text = AffixDefinitions.GetDisplayName(view.AffixId, view.Tier);
                row.NameText.color = GetRarityColor(definition.Rarity);
            }

            // 挂不挂「锁定」与 LockSlot 的拒绝同一判据（A-05）；熔石不够照挂，点了在费用区写还差多少。
            bool canLock = !view.Locked && AffixForgeSystem.LeavesUnlockedSlotAfterLock(selectedItem);
            if (row.DescText != null)
            {
                string description = AffixDefinitions.GetDisplayDescription(view.AffixId, view.Tier);
                if (!view.Locked && !canLock && AffixForgeSystem.GetSlotCount(selectedItem) > 1)
                {
                    description += "\n<color=" + IntegrationUIFeedback.WarningHex + ">"
                        + L10n.T("至少保留一个可重铸的槽，这一槽不能再锁", "One slot must stay rerollable, so this one can't be locked")
                        + "</color>";
                }
                row.DescText.text = description;
                row.DescText.color = BossRushHudColors.TextSecondary;
            }

            SetSlotActions(row, view.Locked, view.Locked, canLock);
        }

        /// <summary>
        /// 图标取不到时整格隐藏，文字左移（UD-30：不再顶一个「◇」字符占位）。
        /// 图标格是 LayoutGroup 子项，停用后布局自动把文字列挪过去。
        /// </summary>
        private static void SetRowIcon(AffixRowWidgets row, Sprite sprite)
        {
            if (row.Icon != null)
            {
                row.Icon.sprite = sprite;
                row.Icon.enabled = sprite != null;
                if (row.Icon.gameObject.activeSelf != (sprite != null))
                {
                    row.Icon.gameObject.SetActive(sprite != null);
                }
            }
        }

        /// <summary>
        /// 槽操作列（A-04 / A-05 / A-06）：
        ///   - <paramref name="locked"/>：显示不可点的「已锁定」标签（旧版把「已锁定」做成按钮，一点就免费解锁、熔石不退）；
        ///   - <paramref name="canUnlock"/>：挂一颗小号「解锁」，红描边红字，点了先弹确认；
        ///   - <paramref name="canLock"/>：挂次级「锁定 ×N」（N = 熔石）。
        /// 两颗按钮互斥，共用同一个 Button（回调按当前锁定状态分流）；都不满足时按钮隐藏，不挂灰按钮。
        /// </summary>
        private static void SetSlotActions(AffixRowWidgets row, bool locked, bool canUnlock, bool canLock)
        {
            if (row.LockedTag != null)
            {
                row.LockedTag.gameObject.SetActive(locked);
            }

            if (row.LockButton == null)
            {
                return;
            }

            bool showButton = canUnlock || canLock;
            row.LockButton.gameObject.SetActive(showButton);
            row.LockButton.interactable = showButton;
            if (!showButton)
            {
                return;
            }

            ApplyAffixLockButtonLook(row.LockButton, canUnlock);

            if (row.LockButtonText == null)
            {
                return;
            }

            row.LockButtonText.text = canUnlock
                ? L10n.T("解锁", "Unlock")
                : string.Format(L10n.T("锁定 ×{0}", "Lock ×{0}"), AffixForgeSystem.GetLockStoneCost());
        }

        private static Color GetRarityColor(AffixRarity rarity)
        {
            if (rarity == AffixRarity.Rare)
            {
                return BossRushHudColors.RarityRare;
            }

            if (rarity == AffixRarity.Curse)
            {
                return BossRushHudColors.RarityEpic;
            }

            return BossRushHudColors.RarityUncommon;
        }

        private static Sprite TryLoadAffixIconSprite(AffixDefinition definition)
        {
            try
            {
                string relativePath = AffixDefinitions.GetIconRelativePath(definition);
                if (string.IsNullOrEmpty(relativePath))
                {
                    return null;
                }

                return ModSprites.Get(relativePath);
            }
            catch
            {
                return null;
            }
        }

        private static Sprite TryLoadAffixForgeStoneSprite()
        {
            try
            {
                return ModItemIcons.ForType(BossRushItemIds.AffixForgeStone);
            }
            catch
            {
                return null;
            }
        }

        // ============================================================================
        // 熔石计数 / 费用文本 / 按钮
        // ============================================================================

        private static void UpdateAffixStoneCount()
        {
            if (affixStoneCountText == null)
            {
                return;
            }

            try
            {
                int owned = AffixForgeSystem.GetOwnedStoneCount();
                affixStoneCountText.text = string.Format(L10n.T("词缀熔石 x{0}", "Affix Forge Stone x{0}"), owned);
                // UD-28：Danger 是按钮底色 token，写在深色面板上只有约 2.2:1；直接写在面板上的提示用 DangerText。
                affixStoneCountText.color = owned > 0 ? BossRushHudColors.TextPrimary : BossRushHudColors.DangerText;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [WARNING] 更新熔石计数失败: " + e.Message);
            }
        }

        /// <summary>复用重铸的 probabilityText，改成"费用 / 熔石 / 提示"三行。</summary>
        private static void UpdateAffixProbabilityText()
        {
            if (probabilityText == null)
            {
                return;
            }

            if (selectedItem == null)
            {
                // 不合格的装备在格子里就点不动，玩家看不到下面那条「无法附加词缀」的提示，
                // 只会觉得「为什么大部分东西都弄不了」（2026-09-19 实测第 7 条）。
                // 所以把能锻造的范围写在没选中时就能看到的位置。
                probabilityText.text = L10n.T(
                    "请选择要锻造的装备\n可锻造：枪械、近战武器、护甲、头盔、面罩\n背包、耳机、图腾不吃词缀",
                    "Select equipment to forge\nEligible: guns, melee weapons, armor, helmets, face masks\n"
                    + "Backpacks, headsets and totems cannot carry affixes");
                probabilityText.color = BossRushHudColors.TextSecondary;
                return;
            }

            if (!AffixForgeSystem.CanAffixForge(selectedItem))
            {
                probabilityText.text = L10n.T(
                    "该装备无法附加词缀：只有枪械、近战武器、护甲、头盔、面罩可以",
                    "This equipment cannot carry affixes: only guns, melee weapons, armor, helmets and face masks can");
                probabilityText.color = BossRushHudColors.DangerText;
                return;
            }

            int moneyCost = AffixForgeSystem.GetMoneyCost(selectedItem);
            int stoneCost = AffixForgeSystem.GetStoneCost(selectedItem);
            int ownedStones = AffixForgeSystem.GetOwnedStoneCount();
            long playerMoney = GetPlayerMoney();

            // UD-23 同口径：两行主信息（费用、熔石）正文色，不够的那一行才染 DangerText 并写「还差 X」；说明行 16 号 TextSecondary。
            string costLine = L10n.T("费用", "Cost") + "  " + FormatReforgeAmount(moneyCost);
            if (playerMoney < moneyCost)
            {
                costLine = "<color=" + IntegrationUIFeedback.DangerHex + ">" + costLine + "    "
                    + string.Format(L10n.T("还差 {0}", "{0} short"), FormatReforgeAmount(moneyCost - playerMoney)) + "</color>";
            }

            string stoneLine = string.Format(L10n.T("消耗熔石 {0}（持有 {1}）", "Forge stones {0} (have {1})"), stoneCost, ownedStones);
            if (ownedStones < stoneCost)
            {
                stoneLine = "<color=" + IntegrationUIFeedback.DangerHex + ">" + stoneLine + "    "
                    + string.Format(L10n.T("还差 {0}", "{0} short"), stoneCost - ownedStones) + "</color>";
            }

            probabilityText.text =
                "<size=" + COST_TOTAL_SIZE + ">" + costLine + "</size>\n"
                + "<size=" + COST_TOTAL_SIZE + ">" + stoneLine + "</size>\n"
                + "<size=" + COST_DETAIL_SIZE + "><color=" + IntegrationUIFeedback.SecondaryHex + ">"
                + L10n.T("每个未锁槽 1 熔石；费用含词缀稀有度附加。", "1 stone per unlocked slot; affix rarity adds to the cost.")
                + "</color></size>";
            probabilityText.color = BossRushHudColors.TextPrimary;
        }

        private static void ApplyAffixButtonText()
        {
            if (reforgeButton == null)
            {
                return;
            }

            // 付费按钮写价钱（A-07）：「随机词缀 · 12,345」；熔石消耗与「还差」写在紧挨着的费用区。
            string label = L10n.T("随机词缀", "Reroll Affixes");
            if (selectedItem != null && AffixForgeSystem.CanAffixForge(selectedItem))
            {
                label = string.Format(L10n.T("随机词缀 · {0}", "Reroll Affixes · {0}"),
                    FormatReforgeAmount(AffixForgeSystem.GetMoneyCost(selectedItem)));
            }
            TextMeshProUGUI[] texts = reforgeButton.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                // 按键提示（InputIndicator）里的「F」也是文字，只写按钮自己的那一段。
                if (texts[i] != null && texts[i].transform.parent == reforgeButton.transform)
                {
                    texts[i].text = label;
                }
            }
        }

        private static void UpdateAffixButtonInteractable()
        {
            if (reforgeButton == null)
            {
                return;
            }

            // 锁 / 解锁 / 抽完之后费用会变（未锁槽数、稀有度附加），价钱跟着按钮状态一起刷新。
            ApplyAffixButtonText();
            reforgeButton.interactable = CanAffordAffixRoll();
        }

        private static bool CanAffordAffixRoll()
        {
            try
            {
                if (selectedItem == null || !AffixForgeSystem.CanAffixForge(selectedItem))
                {
                    return false;
                }

                if (AffixForgeSystem.GetOwnedStoneCount() < AffixForgeSystem.GetStoneCost(selectedItem))
                {
                    return false;
                }

                if (GetPlayerMoney() < AffixForgeSystem.GetMoneyCost(selectedItem))
                {
                    return false;
                }

                return HasUnlockedAffixSlot(selectedItem);
            }
            catch
            {
                return false;
            }
        }

        private static bool HasUnlockedAffixSlot(Item item)
        {
            int capacity = AffixForgeSystem.GetSlotCount(item);
            for (int slotIndex = 1; slotIndex <= capacity; slotIndex++)
            {
                AffixSlotView view = default(AffixSlotView);
                if (!AffixItemData.TryReadSlot(item, slotIndex, out view))
                {
                    return true;   // 尚未初始化的槽视为可锻造
                }

                if (!view.Locked)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ShowAffixResultMessage(AffixForgeResult result)
        {
            if (probabilityText == null)
            {
                return;
            }

            if (result == null)
            {
                UpdateAffixProbabilityText();
                return;
            }

            if (!result.Success)
            {
                string message = string.IsNullOrEmpty(result.ErrorMessage)
                    ? L10n.T("锻造失败", "Forge failed")
                    : result.ErrorMessage;
                probabilityText.text = "<color=" + IntegrationUIFeedback.DangerHex + ">" + message + "</color>";
                probabilityText.color = BossRushHudColors.TextPrimary;
                return;
            }

            UpdateAffixProbabilityText();
        }

        // ============================================================================
        // 隐藏重铸专属控件
        // ============================================================================

        /// <summary>
        /// 词缀模式下不需要的重铸控件全部隐藏。
        /// 金钱滑块的根节点记进 affixHiddenMoneySliderRoot，关闭时按记录还原。
        /// </summary>
        private static void HideReforgeOnlyWidgets()
        {
            try
            {
                if (tendencySliderRoot != null && tendencySliderRoot.activeSelf)
                {
                    tendencySliderRoot.SetActive(false);
                }

                if (moneySlider != null && moneySlider.transform.parent != null)
                {
                    GameObject moneyRoot = moneySlider.transform.parent.gameObject;
                    affixHiddenMoneySliderRoot = moneyRoot;
                    if (moneyRoot.activeSelf)
                    {
                        moneyRoot.SetActive(false);
                    }
                }

                if (coldQuenchFluidContainer != null && coldQuenchFluidContainer.activeSelf)
                {
                    coldQuenchFluidContainer.SetActive(false);
                }

                if (resultDisplayObj != null && resultDisplayObj.activeSelf)
                {
                    resultDisplayObj.SetActive(false);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [WARNING] 隐藏重铸控件失败: " + e.Message);
            }
        }

        private static void FixCannotForgeIndicator(bool forgeable)
        {
            try
            {
                System.Reflection.FieldInfo cannotField = CannotDecomposeField;
                if (cannotField == null || decomposeView == null)
                {
                    return;
                }

                GameObject indicator = cannotField.GetValue(decomposeView) as GameObject;
                if (indicator == null)
                {
                    return;
                }

                indicator.SetActive(selectedItem != null && !forgeable);

                TextMeshProUGUI[] texts = indicator.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] != null)
                    {
                        texts[i].text = L10n.T("该装备无法附加词缀", "This equipment cannot carry affixes");
                    }
                }
            }
            catch { }
        }

        private static void FixNoItemSelectedIndicator()
        {
            if (noItemSelectedIndicator == null)
            {
                return;
            }

            try
            {
                TextMeshProUGUI[] texts = noItemSelectedIndicator.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] != null)
                    {
                        texts[i].text = L10n.T("请选择要锻造的装备", "Select equipment to forge");
                    }
                }
            }
            catch { }
        }

        // ============================================================================
        // 锁定按钮回调（三个薄包装 → 一个命名处理器，全程不捕获 Item）
        // ============================================================================

        private static UnityEngine.Events.UnityAction GetLockButtonHandler(int slotIndex)
        {
            if (slotIndex == 1)
            {
                return OnAffixLockButton1Clicked;
            }

            if (slotIndex == 2)
            {
                return OnAffixLockButton2Clicked;
            }

            return OnAffixLockButton3Clicked;
        }

        private static void OnAffixLockButton1Clicked()
        {
            OnAffixLockButtonClicked(1);
        }

        private static void OnAffixLockButton2Clicked()
        {
            OnAffixLockButtonClicked(2);
        }

        private static void OnAffixLockButton3Clicked()
        {
            OnAffixLockButtonClicked(3);
        }

        private static void OnAffixLockButtonClicked(int slotIndex)
        {
            try
            {
                if (currentForgeMode != ForgeUIMode.AffixForge || selectedItem == null)
                {
                    return;
                }

                AffixSlotView view = default(AffixSlotView);
                if (!AffixItemData.TryReadSlot(selectedItem, slotIndex, out view) || view.IsEmpty)
                {
                    return;
                }

                // 解锁不直接执行（A-04）：锁定时花的熔石不退、再锁要重新付，先弹确认写清后果。
                if (view.Locked)
                {
                    RequestAffixUnlock(slotIndex, view);
                    return;
                }

                AffixForgeResult result = AffixForgeSystem.LockSlot(selectedItem, slotIndex);

                // 锁上是一次花熔石的确认：播官方 UI/confirm
                if (result != null && result.Success)
                {
                    IntegrationUIFeedback.PlaySound(IntegrationUIFeedback.SoundConfirm);
                }

                AfterAffixSlotAction(result);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 词缀锁定操作失败: " + e.Message);
            }
        }

        /// <summary>
        /// 解锁确认（UI 共识第 2 节 E 型确认弹窗）。回调只捕获槽位号与物品实例号（不捕获 Item，硬约束 4），
        /// 确认时现取 selectedItem 并核对仍是同一件，防止弹窗期间换了物品。锻造面板关掉时弹窗随 Anchor 自动按取消收场。
        /// </summary>
        private static void RequestAffixUnlock(int slotIndex, AffixSlotView view)
        {
            int itemInstanceId = selectedItem != null ? selectedItem.GetInstanceID() : 0;
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = L10n.T("解锁这条词缀？", "Unlock this affix?"),
                Target = AffixDefinitions.GetDisplayName(view.AffixId, view.Tier),
                Body = L10n.T("解锁后，下次「随机词缀」会把它一起重抽。",
                    "Once unlocked, the next Reroll Affixes rerolls it too."),
                Warning = string.Format(L10n.T("锁定时花的 {0} 颗词缀熔石不退，想再锁要重新付。",
                    "The {0} Affix Forge Stone(s) spent on the lock are not refunded; locking again costs more."),
                    AffixForgeSystem.GetLockStoneCost()),
                ConfirmLabel = L10n.T("解锁（不退熔石）", "Unlock (no refund)"),
                CancelLabel = L10n.T("留着锁", "Keep locked"),
                Danger = true,
                OnConfirm = delegate { ConfirmAffixUnlock(slotIndex, itemInstanceId); },
                Anchor = affixPanelRoot
            });
        }

        private static void ConfirmAffixUnlock(int slotIndex, int itemInstanceId)
        {
            try
            {
                if (currentForgeMode != ForgeUIMode.AffixForge || selectedItem == null
                    || selectedItem.GetInstanceID() != itemInstanceId)
                {
                    return;
                }

                AfterAffixSlotAction(AffixForgeSystem.UnlockSlot(selectedItem, slotIndex));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[AffixForgeUI] [ERROR] 词缀解锁失败: " + e.Message);
            }
        }

        /// <summary>锁定 / 解锁之后的统一刷新：槽位、熔石计数、结果提示（失败原因写在费用区）、主按钮。</summary>
        private static void AfterAffixSlotAction(AffixForgeResult result)
        {
            RefreshAffixPanel();
            UpdateAffixStoneCount();
            ShowAffixResultMessage(result);
            UpdateAffixButtonInteractable();
        }
    }
}
