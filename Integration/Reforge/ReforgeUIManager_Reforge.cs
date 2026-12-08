// ============================================================================
// ReforgeUIManager_Reforge.cs - 重铸页
// ============================================================================
// 右边一行一条属性：标尺中间是出厂值，两头是 Min 和 Max。点这一行就只盯它（_AutoReforge.cs），
// 行尾的小按钮用冷淬液固定、用回火液解除，点两下生效。锻台下面两根滑条调幅度和倾向，价钱写在按钮上。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using Duckov.Economy;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    public sealed partial class ReforgeUIManager
    {
        private const float RowHeight = 50f;
        private const float RowStep = RowHeight + 5f;
        private const float LockWidth = 72f;
        private const float GaugeInset = 12f;
        private const float GaugeWidth = DetailWidth - ScrollGutter - LockWidth - 18f - GaugeInset;
        /// <summary>固定、解除的第二下要在这么久之内点。</summary>
        private const float PropertyLockConfirmSeconds = 2f;
        /// <summary>重铸结果按 0.01 舍入，阈值取半格，一格变化（含小数值的 Max）才不会被吞。</summary>
        private const float DIFF_THRESHOLD = 0.005f;
        private const int TendencySteps = 40;

        private readonly List<ReforgePropertyRow> propertyRows = new List<ReforgePropertyRow>();
        private RectTransform propertyContent;
        private GameObject reforgeControls;
        private TextMeshProUGUI quenchText;
        private TextMeshProUGUI temperText;
        private TextMeshProUGUI magnitudeText;
        private TextMeshProUGUI tendencyText;
        private RectTransform tendencyFill;
        private Slider moneySlider;
        private int currentMoney;
        /// <summary>幅度滑条拉到几成，换装备时照旧。</summary>
        private float magnitudeShare;
        private float currentTendencyChance = 0.5f;
        private bool isReforging;
        /// <summary>重铸没成的原因，或连洗的结果；付得起时写在按钮上方。</summary>
        private string reforgeNotice;
        private ReforgePropertyRow pendingLockRow;
        private float pendingLockUntil;

        private void BuildReforgePage()
        {
            CreateTray(detail.transform, "PropertyTray", DetailTrayLeft, DetailTrayWidth);
            CreateLabel("Hint", detail.transform, NoteFontSize, DetailLeft + GaugeInset, BodyTop + 10f, 250f, 32f,
                TextAlignmentOptions.Left, BossRushUIColors.TextSecondary).text = L10n.T("点一条属性，就只盯它", "Click a stat to aim for it");
            quenchText = CreateMaterialCount(ColdQuenchFluidConfig.TYPE_ID, DetailLeft + DetailWidth - ScrollGutter - 148f);
            temperText = CreateMaterialCount(TemperingSolventConfig.TYPE_ID, DetailLeft + DetailWidth - ScrollGutter - 72f);
            float top = BodyTop + 50f;
            propertyContent = CreateScroll(detail.transform, "Properties", DetailLeft, top, DetailWidth, panelHeight - top - Padding - TrayPadding);

            reforgeControls = CreateBox("Controls", panel, ActionLeft, StageBottom, ActionWidth, ReforgeControlsHeight);
            Transform controls = reforgeControls.transform;
            CreateLabel("MagnitudeLabel", controls, BodyFontSize, 0f, 4f, ActionWidth * 0.5f, 32f,
                TextAlignmentOptions.Left, BossRushUIColors.TextSecondary).text = L10n.T("重铸幅度", "Magnitude");
            magnitudeText = CreateLabel("Magnitude", controls, 26f, ActionWidth * 0.5f, 0f, ActionWidth * 0.5f, 42f,
                TextAlignmentOptions.Right, BossRushUIColors.TextPrimary);
            magnitudeText.fontStyle = FontStyles.Bold;
            moneySlider = BossRushUISlider.Create("MoneySlider", controls, new Vector2(0f, 1f),
                new Vector2(ActionWidth * 0.5f, -58f), ActionWidth, 0, 1, 0, OnMoneySliderChanged);

            CreateLabel("TendencyLabel", controls, BodyFontSize, 0f, 76f, ActionWidth * 0.3f, 32f,
                TextAlignmentOptions.Left, BossRushUIColors.TextSecondary).text = L10n.T("倾向", "Leaning");
            tendencyText = CreateLabel("Tendency", controls, BodyFontSize, ActionWidth * 0.3f, 76f, ActionWidth * 0.7f, 32f,
                TextAlignmentOptions.Right, BossRushUIColors.TextPrimary);
            tendencyText.enableWordWrapping = false;
            Slider tendency = BossRushUISlider.Create("TendencySlider", controls, new Vector2(0f, 1f),
                new Vector2(ActionWidth * 0.5f, -126f), ActionWidth, -TendencySteps, TendencySteps,
                Mathf.RoundToInt((currentTendencyChance - 0.5f) / 0.4f * TendencySteps), OnTendencySliderChanged);
            // 两头各是增益和减益，填充从中间往外画
            tendencyFill = tendency.fillRect;
            tendency.fillRect = null;
            Image middle = CreateBox("Middle", tendency.transform, ActionWidth * 0.5f - 1f, 4f, 2f, 16f).AddComponent<Image>();
            middle.color = BossRushUIColors.TextSecondary;
            middle.raycastTarget = false;
            middle.transform.SetSiblingIndex(1);

            BuildAutoReforgeButton();
        }

        /// <summary>材料图标加持有数。</summary>
        private TextMeshProUGUI CreateMaterialCount(int typeId, float x)
        {
            CreateItemIcon(detail.transform, typeId, x, BodyTop + 10f, 32f);
            return CreateLabel("MaterialCount", detail.transform, BodyFontSize, x + 36f, BodyTop + 10f, 36f, 32f,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
        }

        private void ShowReforgeItem()
        {
            CancelPropertyLockPending();
            ResetExtremeWatch();
            reforgeNotice = string.Empty;
            statusText.text = string.Empty;
            for (int i = 0; i < propertyRows.Count; i++)
            {
                Destroy(propertyRows[i].Button.gameObject);
            }
            propertyRows.Clear();
            reforgeControls.SetActive(selectedItem != null);

            if (selectedItem != null)
            {
                CustomItemRuntimeStateHelper.RestoreRuntimeState(selectedItem);
                ReforgeDataPersistence.CleanupUnsupportedReforgeData(selectedItem);
                CollectPropertyRows(selectedItem);

                // 幅度拉满是固定倍数的物品价值，不随品质浮动
                int baseCost = ReforgeSystem.GetDiscountedCost(selectedItem);
                float share = magnitudeShare;
                moneySlider.minValue = 0f;
                moneySlider.maxValue = Mathf.Max(baseCost, ReforgeSystem.GetFullMagnitudeCost(ReforgeSystem.GetItemValue(selectedItem)));
                moneySlider.minValue = baseCost;
                moneySlider.value = Mathf.Lerp(baseCost, moneySlider.maxValue, share);
                currentMoney = Mathf.RoundToInt(moneySlider.value);
                magnitudeShare = share;
            }
            propertyContent.sizeDelta = new Vector2(propertyContent.sizeDelta.x, propertyRows.Count * RowStep);
            propertyContent.anchoredPosition = Vector2.zero;
            RefreshPropertyRows();
            RefreshReforgeCosts();
        }

        // ---------------- 属性行 ----------------

        private void CollectPropertyRows(Item item)
        {
            Item prefab = ReforgeSystem.GetItemPrefab(item);
            if (item.Modifiers != null)
            {
                foreach (ModifierDescription mod in item.Modifiers)
                {
                    if (ReforgeSystem.IsModifierEligibleForReforge(item, prefab, mod))
                    {
                        AddPropertyRow(prefab, PropertyType.Modifier, mod.Key, mod.DisplayName, mod);
                    }
                }
            }
            if (item.Stats != null)
            {
                foreach (Stat stat in item.Stats)
                {
                    if (ReforgeSystem.IsStatEligibleForReforge(stat))
                    {
                        AddPropertyRow(prefab, PropertyType.Stat, stat.Key, stat.DisplayName, stat);
                    }
                }
            }
            if (item.Variables != null)
            {
                foreach (CustomData variable in item.Variables)
                {
                    if (ReforgeSystem.IsVariableEligibleForReforge(variable))
                    {
                        AddPropertyRow(prefab, PropertyType.Variable, variable.Key, variable.DisplayName, variable);
                    }
                }
            }
        }

        private void AddPropertyRow(Item prefab, PropertyType type, string key, string displayName, object source)
        {
            ReforgePropertyRow row = new ReforgePropertyRow
            {
                TargetItem = selectedItem,
                PropertyKey = key,
                PropType = type,
                Source = source,
                DisplayName = displayName
            };
            row.FactoryValue = ReforgeSystem.GetPrefabPropertyValue(prefab, key, type, row.ReadValue());

            float width = DetailWidth - ScrollGutter;
            GameObject root = CreateBox("Property", propertyContent, 0f, propertyRows.Count * RowStep, width, RowHeight);
            Image background = root.AddComponent<Image>();
            BossRushUI.ApplyPanelSkin(background, 6, BossRushUISkinPart.Card);
            row.Button = root.AddComponent<Button>();
            row.Button.targetGraphic = background;
            row.Button.onClick.AddListener(delegate { ToggleExtremeTarget(row); });
            StyleGhostButton(row.Button);

            const float textHeight = 34f;
            float nameWidth = GaugeWidth * 0.46f;
            float valueWidth = GaugeWidth * 0.2f;
            float lockLeft = width - LockWidth - 2f;
            row.NameText = CreateLabel("Name", root.transform, BodyFontSize, GaugeInset, 3f, nameWidth, textHeight,
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            row.NameText.text = displayName;
            row.ValueText = CreateLabel("Value", root.transform, BodyFontSize, GaugeInset + nameWidth, 3f, valueWidth, textHeight,
                TextAlignmentOptions.Right, BossRushUIColors.TextPrimary);
            row.ValueText.enableWordWrapping = false;
            row.ChangeText = CreateLabel("Change", root.transform, NoteFontSize, GaugeInset + nameWidth + valueWidth + 8f, 3f,
                GaugeWidth - nameWidth - valueWidth - 8f, textHeight, TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            row.ChangeText.enableWordWrapping = false;
            row.TargetMark = BossRushInkSkin.CreateVerticalBrushStroke(root.transform, "Target", new Vector2(8f, RowHeight - 8f),
                new Vector2(5f - width * 0.5f, 0f), BossRushUIColors.AccentFill).gameObject;
            BuildGauge(row, root.transform);
            row.LockButton = CreateActionButton("Lock", root.transform, string.Empty, lockLeft, 9f, LockWidth, RowHeight - 18f,
                BossRushUIColors.ButtonSurface, NoteFontSize, delegate { OnPropertyLockClick(row); });
            StyleGhostButton(row.LockButton);
            row.LockLabel = row.LockButton.GetComponentInChildren<TextMeshProUGUI>(true);
            row.LockedTag = CreateLabel("Locked", root.transform, NoteFontSize, lockLeft, 0f, LockWidth, RowHeight,
                TextAlignmentOptions.Center, BossRushUIColors.WarningText);
            row.LockedTag.text = L10n.T("已固定", "Locked");
            propertyRows.Add(row);
        }

        private void BuildGauge(ReforgePropertyRow row, Transform parent)
        {
            float top = RowHeight - 12f;
            Image track = CreateBox("Track", parent, GaugeInset, top + 3f, GaugeWidth, 2f).AddComponent<Image>();
            track.color = BossRushUIColors.Divider;
            track.raycastTarget = false;
            Image factory = CreateBox("Factory", parent, GaugeInset + GaugeWidth * 0.5f - 1f, top, 2f, 8f).AddComponent<Image>();
            factory.color = BossRushUIColors.TextSecondary;
            factory.raycastTarget = false;
            row.Gauge = CreateBox("Gauge", parent, GaugeInset + GaugeWidth * 0.5f, top, 0f, 8f).AddComponent<Image>();
            row.Gauge.sprite = BossRushInkSkin.GetBrushSprite();
            row.Gauge.type = Image.Type.Sliced;
            row.Gauge.pixelsPerUnitMultiplier = 8f;
            row.Gauge.raycastTarget = false;
        }

        /// <summary>标尺每帧追上目标，重铸一次就滑到新的位置。</summary>
        private void TickGauges(float follow)
        {
            for (int i = 0; i < propertyRows.Count; i++)
            {
                ReforgePropertyRow row = propertyRows[i];
                if (Mathf.Approximately(row.GaugeShown, row.GaugeTarget))
                {
                    continue;
                }
                row.GaugeShown = Mathf.Abs(row.GaugeTarget - row.GaugeShown) < 0.004f
                    ? row.GaugeTarget : Mathf.Lerp(row.GaugeShown, row.GaugeTarget, follow);
                RectTransform rect = row.Gauge.rectTransform;
                rect.pivot = new Vector2(row.GaugeShown < 0f ? 1f : 0f, 1f);
                rect.sizeDelta = new Vector2(Mathf.Abs(row.GaugeShown) * GaugeWidth * 0.5f, rect.sizeDelta.y);
            }
        }

        /// <summary>按物品现在的数值和固定状态重写每一行。</summary>
        private void RefreshPropertyRows()
        {
            int quench = ItemFactory.GetItemCountInInventory(ColdQuenchFluidConfig.TYPE_ID);
            int temper = ItemFactory.GetItemCountInInventory(TemperingSolventConfig.TYPE_ID);
            quenchText.text = quench.ToString();
            temperText.text = temper.ToString();

            for (int i = 0; i < propertyRows.Count; i++)
            {
                ReforgePropertyRow row = propertyRows[i];
                float value = row.ReadValue();
                float diff = value - row.FactoryValue;
                string text = row.ReadText();
                row.ValueText.text = text;
                // 显示成百分比的属性，变化也写百分比
                bool percent = text.IndexOf('%') >= 0;
                row.ChangeText.text = Mathf.Abs(diff) < DIFF_THRESHOLD ? string.Empty
                    : Paint((diff > 0f ? "↑" : "↓") + (Mathf.Abs(diff) * (percent ? 100f : 1f)).ToString("0.##", CultureInfo.InvariantCulture) + (percent ? "%" : string.Empty),
                        ReforgeSystem.IsBeneficialChange(row.PropertyKey, diff) ? BossRushUIColors.SuccessText : BossRushUIColors.DangerText)
                        + GetReforgeBoundLabelMarkup(row.PropertyKey, row.FactoryValue, value, diff);

                float min;
                float max;
                ReforgeSystem.GetPropertyValueBounds(row.PropertyKey, row.FactoryValue, out min, out max);
                float range = diff > 0f ? max - row.FactoryValue : row.FactoryValue - min;
                row.GaugeTarget = range > 0f ? Mathf.Clamp(diff / range, -1f, 1f) : 0f;
                bool better = ReforgeSystem.IsBeneficialChange(row.PropertyKey, diff);
                row.Gauge.color = !better ? BossRushUIColors.Danger
                    : Mathf.Abs(row.GaugeTarget) > 0.999f ? BossRushUIColors.RarityLegendary : BossRushUIColors.Success;
                RefreshPropertyLock(row, quench, temper);
            }
        }

        private void RefreshPropertyLock(ReforgePropertyRow row, int quench, int temper)
        {
            bool locked = row.IsLocked;
            bool canChange = (locked ? temper : quench) > 0;
            row.LockButton.gameObject.SetActive(canChange);
            bool pending = ReferenceEquals(row, pendingLockRow);
            row.LockLabel.text = pending ? L10n.T("再点一次", "Again") : locked ? L10n.T("解除", "Unlock") : L10n.T("固定", "Lock");
            row.LockLabel.color = pending ? BossRushUIColors.DangerText : locked ? BossRushUIColors.WarningText : BossRushUIColors.TextSecondary;
            row.LockedTag.gameObject.SetActive(locked && !canChange);

            bool target = ReferenceEquals(row, extremeTarget);
            row.Button.interactable = !locked;   // 固定的属性不会再变，没什么可盯的
            row.TargetMark.SetActive(target);
            row.NameText.fontStyle = row.ValueText.fontStyle = target ? FontStyles.Bold : FontStyles.Normal;
            row.NameText.color = locked ? BossRushUIColors.WarningText : BossRushUIColors.TextPrimary;
        }

        /// <summary>数值已经到头时的 Max / Min 标签：好的那头用金色。</summary>
        private static string GetReforgeBoundLabelMarkup(string key, float prefabValue, float currentValue, float diff)
        {
            bool upper = diff > 0f;
            bool atBound = upper
                ? ReforgeSystem.IsValueAtUpperBound(key, prefabValue, currentValue)
                : ReforgeSystem.IsValueAtLowerBound(key, prefabValue, currentValue);
            if (!atBound)
            {
                return string.Empty;
            }
            bool best = ReforgeSystem.GetBeneficialValueDirection(key) > 0 == upper;
            return " " + Paint(upper ? "Max" : "Min", best ? BossRushUIColors.RarityLegendary : BossRushUIColors.TextSecondary);
        }

        // ---------------- 固定与解除 ----------------

        private void OnPropertyLockClick(ReforgePropertyRow row)
        {
            // 第一下只进入待确认，不扣材料
            if (!ReferenceEquals(pendingLockRow, row))
            {
                pendingLockRow = row;
                pendingLockUntil = Time.unscaledTime + PropertyLockConfirmSeconds;
                RefreshPropertyRows();
                return;
            }

            CancelPropertyLockPending();
            bool locking = !row.IsLocked;
            try
            {
                if (row.TryChangeLockWithMaterial(locking, locking ? ColdQuenchFluidConfig.TYPE_ID : TemperingSolventConfig.TYPE_ID))
                {
                    PlayTemper(locking);
                    PlaySweep(row.Button.transform, locking ? QuenchBlue : StageHeat, 0f);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ReforgeUI] 固定属性时通知异常: " + e.Message);   // 材料与锁标记已由事务保持一致，照常刷新
            }
            // 先算费用：固定掉的可能正是连洗盯着的那条，也可能是最后一条能洗的
            RefreshReforgeCosts();
            RefreshPropertyRows();
        }

        private void CancelPropertyLockPending()
        {
            pendingLockRow = null;
        }

        private void TickPropertyLockPending()
        {
            if (pendingLockRow != null && Time.unscaledTime >= pendingLockUntil)
            {
                CancelPropertyLockPending();
                RefreshPropertyRows();
            }
        }

        // ---------------- 费用与重铸 ----------------

        private void OnMoneySliderChanged(float value)
        {
            currentMoney = Mathf.RoundToInt(value);
            magnitudeShare = Mathf.InverseLerp(moneySlider.minValue, moneySlider.maxValue, value);
            RefreshReforgeCosts();
        }

        private void OnTendencySliderChanged(float value)
        {
            currentTendencyChance = 0.5f + value / TendencySteps * 0.4f;
            RefreshReforgeCosts();
        }

        /// <summary>倾向拉到头加收半倍物品价值，居中不加钱。</summary>
        private int GetTendencyCost()
        {
            float percentage = Mathf.Abs(currentTendencyChance - 0.5f) / 0.4f;
            return Mathf.RoundToInt(ReforgeSystem.GetItemValue(selectedItem) * 0.5f * Math.Min(1f, percentage));
        }

        /// <summary>按当前滑条重算幅度、价钱和按钮。</summary>
        private void RefreshReforgeCosts()
        {
            RefreshMoney();
            if (selectedItem == null)
            {
                autoReforgeButton.gameObject.SetActive(false);
                return;
            }

            float magnitude = ReforgeSystem.FinalProbability(Mathf.Clamp(selectedItem.Quality, 1, 8),
                ReforgeSystem.GetItemValue(selectedItem), currentMoney);
            magnitudeText.text = FormatPercent(magnitude);
            stageRingTarget = magnitude;
            magnitudeText.color = magnitude > 0.999f ? BossRushUIColors.RarityLegendary : BossRushUIColors.TextPrimary;

            bool leansUp = currentTendencyChance > 0.5f;
            string tendencyFormat = IsPaidWithRequisition()
                ? (leansUp ? L10n.T("增益 {0}", "{0} benefit") : L10n.T("减益 {0}", "{0} penalty"))
                : (leansUp ? L10n.T("增益 {0} · 另加 {1}", "{0} benefit · +{1}") : L10n.T("减益 {0} · 另加 {1}", "{0} penalty · +{1}"));
            tendencyText.text = Mathf.Abs(currentTendencyChance - 0.5f) < 0.001f
                ? L10n.T("增益减益各半", "Benefit / penalty 50/50")
                : string.Format(tendencyFormat, FormatPercent(leansUp ? currentTendencyChance : 1f - currentTendencyChance),
                    FormatAmount(GetTendencyCost()));

            float lean = (currentTendencyChance - 0.5f) / 0.8f;
            tendencyFill.anchorMin = new Vector2(0.5f + Mathf.Min(0f, lean), 0f);
            tendencyFill.anchorMax = new Vector2(0.5f + Mathf.Max(0f, lean), 1f);
            tendencyFill.GetComponent<Image>().color = leansUp ? BossRushUIColors.Success : BossRushUIColors.Danger;

            int totalCost = GetReforgePrice();
            long shortfall = totalCost - GetPlayerMoney();
            bool executable = ReforgeSystem.CanExecuteReforge(selectedItem);
            statusText.text = !executable ? L10n.T("能重铸的属性都固定了", "Every reforgeable stat is locked")
                : shortfall > 0L ? string.Format(L10n.T("还差 {0}", "{0} short"), FormatAmount(shortfall))
                : Paint(string.IsNullOrEmpty(reforgeNotice) ? DescribePity() : reforgeNotice, BossRushUIColors.TextSecondary);
            RefreshReforgeButtons(executable, shortfall <= 0L, totalCost);
        }

        /// <summary>盯着一条时写它攒了多少保底；保底只给好的那头，要坏的就不写。</summary>
        private string DescribePity()
        {
            if (extremeTarget == null || currentTendencyChance < 0.5f)
            {
                return string.Empty;
            }
            float progress = ReforgeSystem.GetPityProgress(selectedItem, ReforgeSystem.GetPityKey(extremeTarget.PropertyKey, extremeTarget.PropType));
            return string.Format(L10n.T("{0}的保底攒到 {1}%", "{0} guarantee at {1}%"), extremeTarget.DisplayName, Mathf.FloorToInt(progress));
        }

        private int GetReforgePrice()
        {
            return IsPaidWithRequisition()
                ? ZombieModeTuning.FieldRequisitionCostPerService
                : currentMoney + GetTendencyCost();
        }

        private void OnReforgeButtonClick()
        {
            if (selectedItem == null) return;
            if (isReforging || !ReforgeSystem.CanExecuteReforge(selectedItem)) return;

            int totalCost = GetReforgePrice();
            if (totalCost < 0) return;

            BossRushAudioManager.Instance.PlayReforgeSFX();

            isReforging = true;
            reforgeNotice = string.Empty;

            bool paidWithRequisition = false;
            bool paidWithGold = false;
            long goldDebited = 0L;
            bool reforgeCompleted = false;

            try
            {
                if (totalCost > 0)
                {
                    bool paid;
                    if (IsPaidWithRequisition())
                    {
                        paid = ModBehaviour.Instance.TrySpendZombieModePurificationPointsForRealNpc(
                            currentController,
                            totalCost,
                            "ZombieModeTempGoblinReforge");
                        paidWithRequisition = paid;
                    }
                    else
                    {
                        Cost cost = new Cost((long)totalCost);
                        long beforePayment = EconomyManager.Money + EconomyManager.Cash;
                        try { paid = EconomyManager.Pay(cost, true, true); }
                        finally
                        {
                            // 官方先扣款再通知；通知抛错也必须退回已经扣走的部分。
                            goldDebited = Math.Max(0L, beforePayment - EconomyManager.Money - EconomyManager.Cash);
                            paidWithGold = goldDebited > 0L;
                        }
                    }

                    if (!paid) return;
                }

                ReforgeResult result = ReforgeSystem.Reforge(selectedItem, currentMoney, "player", currentTendencyChance);
                reforgeCompleted = result.Success || result.HasAppliedChanges;
                if (!result.Success)
                {
                    reforgeNotice = result.ErrorMessage ?? L10n.T("重铸失败", "Reforge failed.");
                    return;
                }

                RefreshPropertyRows();
                PlayStrike();
                OnReforgeSettled(totalCost);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ReforgeUI] [ERROR] 重铸失败: " + e.Message);
            }
            finally
            {
                try
                {
                    if (!reforgeCompleted)
                    {
                        if (paidWithRequisition && ModBehaviour.Instance != null)
                            ModBehaviour.Instance.RefundZombieModePurificationPointsForRealNpc(currentController, totalCost, true);
                        if (paidWithGold) EconomyManager.Add(goldDebited);
                    }
                }
                catch (Exception e) { ModBehaviour.DevLog("[ReforgeUI] 退款通知异常: " + e.Message); }
                finally
                {
                    isReforging = false;
                    try { RefreshReforgeCosts(); }
                    catch (Exception e) { ModBehaviour.DevLog("[ReforgeUI] 重铸后刷新失败: " + e.Message); }
                }
            }
        }
    }
}
