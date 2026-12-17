// ============================================================================
// ReforgeUIManager_AutoReforge.cs - 出 Max / Min 后停手 + 一直重铸到出 Max
// ============================================================================
// 每次重铸都会把没固定的属性全部重抽，连点时多点一下就把刚出的 Max 冲掉了（2026-12-04 owner）。
//   - 目标：默认任意一条，点一行属性就只盯它。幅度拉满时几乎每次都会带出某条 Max，不选目标就洗不到想要的那条。
//     要的是变好的那头（后坐力是 Min）；倾向偏向减益时反过来。
//   - 停手：抽到目标后两颗按钮停用 EXTREME_HOLD_SECONDS 秒，主按钮写出是哪条。
//   - 连洗：按当前两根滑条逐次走 OnReforgeButtonClick（扣费、退款只有那一份），
//     出目标、固定目标、付不起、换物品、关界面或再点一下就停。
// ============================================================================

using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    public sealed partial class ReforgeUIManager
    {
        /// <summary>出极值后停手多久：够看见并松手，又不至于等得烦。</summary>
        private const float EXTREME_HOLD_SECONDS = 1f;
        /// <summary>连洗间隔：每次的结果都来得及看一眼。</summary>
        private const float AUTO_REFORGE_INTERVAL = 0.25f;
        private const float AutoButtonHeight = 46f;

        /// <summary>只盯这一条；null 表示任意一条。</summary>
        private ReforgePropertyRow extremeTarget;
        private float extremeHoldUntil;
        private string extremeHoldLabel;

        private RectTransform holdFill;
        private Button autoReforgeButton;
        private TextMeshProUGUI autoReforgeLabel;
        /// <summary>当前这件付得起，也有可改的属性。</summary>
        private bool reforgeReady;
        /// <summary>正在连洗的物品；null 表示没在连洗。</summary>
        private Item autoReforgeItem;
        private float nextAutoReforgeAt;
        private int autoReforgeCount;
        private long autoReforgeSpent;

        private void BuildAutoReforgeButton()
        {
            autoReforgeButton = CreateActionButton("Auto", panel, string.Empty, ActionLeft,
                panelHeight - Padding - MainButtonHeight - 10f - AutoButtonHeight, ActionWidth, AutoButtonHeight,
                BossRushUIColors.ButtonSurface, BodyFontSize, OnAutoReforgeButtonClick);
            BossRushUIKit.StyleSecondaryButton(autoReforgeButton);
            autoReforgeLabel = autoReforgeButton.GetComponentInChildren<TextMeshProUGUI>(true);

            Image fill = ZombieModeUIHelper.CreateRect("Hold", mainButton.transform, Vector2.zero, new Vector2(0f, 1f),
                Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f)).AddComponent<Image>();
            fill.color = BossRushUIColors.AccentFill;
            fill.raycastTarget = false;
            fill.transform.SetAsFirstSibling();
            holdFill = fill.rectTransform;
            holdFill.offsetMin = new Vector2(3f, 3f);   // 让开按钮的毛边
            holdFill.offsetMax = new Vector2(0f, -3f);
            fill.gameObject.SetActive(false);
        }

        private void RefreshReforgeButtons(bool executable, bool affordable, int totalCost)
        {
            reforgeReady = executable && affordable;
            if (extremeTarget != null && extremeTarget.IsLocked)
            {
                StopAutoReforge();
                extremeTarget = null;
            }

            bool running = autoReforgeItem != null;
            stageEmbers.SetBurning(running);
            bool held = extremeHoldUntil > 0f;
            mainButton.gameObject.SetActive(executable);
            mainButton.interactable = reforgeReady && !held && !running;
            holdFill.gameObject.SetActive(held);
            mainButtonLabel.text = held ? extremeHoldLabel
                : string.Format(IsPaidWithRequisition() ? L10n.T("重铸 · {0} 战地支援令", "Reforge · {0} Field Requisition") : L10n.T("重铸 · {0}", "Reforge · {0}"),
                    FormatAmount(totalCost));

            autoReforgeButton.gameObject.SetActive(executable);
            autoReforgeButton.interactable = running || (reforgeReady && !held);
            autoReforgeLabel.text = running
                ? string.Format(L10n.T("停下 · 已洗 {0} 次 · {1}", "Stop · {0} done · {1}"), autoReforgeCount, FormatAmount(autoReforgeSpent))
                : string.Format(L10n.T("一直洗到{0}", "Reforge until {0}"),
                    extremeTarget == null ? L10n.T("出 Max", "Max") : DescribeExtreme(extremeTarget));
        }

        /// <summary>一次重铸成功后调用：连洗记账，出了目标就停手。</summary>
        private void OnReforgeSettled(int totalCost)
        {
            if (autoReforgeItem != null)
            {
                autoReforgeCount++;
                autoReforgeSpent += totalCost;
            }

            string extreme = DescribeExtremes();
            if (extreme == null)
            {
                return;
            }
            extremeHoldLabel = extreme;
            extremeHoldUntil = Time.unscaledTime + EXTREME_HOLD_SECONDS;
            sealPending = true;   // 等锤子落下再盖印
            StopAutoReforge();
            for (int i = 0; i < propertyRows.Count; i++)
            {
                if (IsExtreme(propertyRows[i]))
                {
                    PlaySweep(propertyRows[i].Button.transform, BossRushUIColors.RarityLegendary, SwingSeconds);
                }
            }
        }

        /// <summary>这条能洗、正盯着，而且已经到了想要的那头。</summary>
        private bool IsExtreme(ReforgePropertyRow row)
        {
            if (row.IsLocked || (extremeTarget != null && !ReferenceEquals(row, extremeTarget)))
            {
                return false;
            }
            return GetWantedDirection(row.PropertyKey) > 0
                ? ReforgeSystem.IsValueAtUpperBound(row.PropertyKey, row.FactoryValue, row.ReadValue())
                : ReforgeSystem.IsValueAtLowerBound(row.PropertyKey, row.FactoryValue, row.ReadValue());
        }

        /// <summary>想要数值往哪头走：1 往上（Max），-1 往下（Min）。</summary>
        private int GetWantedDirection(string key)
        {
            int best = ReforgeSystem.GetBeneficialValueDirection(key);
            return currentTendencyChance < 0.5f ? -best : best;
        }

        private string DescribeExtreme(ReforgePropertyRow row)
        {
            return row.DisplayName + (GetWantedDirection(row.PropertyKey) > 0 ? " Max" : " Min");
        }

        /// <summary>现在抽到的目标，如「暴击率 Max」「暴击率 Max 等 2 条」；没有返回 null。</summary>
        private string DescribeExtremes()
        {
            string first = null;
            int count = 0;
            for (int i = 0; i < propertyRows.Count; i++)
            {
                ReforgePropertyRow row = propertyRows[i];
                if (!IsExtreme(row))
                {
                    continue;
                }
                count++;
                if (first == null)
                {
                    first = DescribeExtreme(row);
                }
            }
            return count > 1 ? string.Format(L10n.T("{0} 等 {1} 条", "{0}, {1} in total"), first, count) : first;
        }

        /// <summary>点一行属性：只盯它；再点一下回到任意一条。</summary>
        private void ToggleExtremeTarget(ReforgePropertyRow row)
        {
            if (autoReforgeItem != null)
            {
                return;   // 连洗时按钮写的是次数和花费，换了目标也看不见
            }
            extremeTarget = ReferenceEquals(row, extremeTarget) ? null : row;
            RefreshReforgeCosts();
            RefreshPropertyRows();
        }

        private void OnAutoReforgeButtonClick()
        {
            if (autoReforgeItem != null)
            {
                StopAutoReforge();
            }
            else if (reforgeReady)
            {
                autoReforgeItem = selectedItem;
                autoReforgeCount = 0;
                autoReforgeSpent = 0L;
                nextAutoReforgeAt = 0f;
            }
            RefreshReforgeCosts();
        }

        private void StopAutoReforge()
        {
            if (autoReforgeItem != null && autoReforgeCount > 0)
            {
                reforgeNotice = string.Format(L10n.T("洗了 {0} 次，共花 {1}", "Reforged {0} times for {1}"),
                    autoReforgeCount, FormatAmount(autoReforgeSpent));
            }
            autoReforgeItem = null;
        }

        private void TickReforgeRun()
        {
            float now = Time.unscaledTime;
            if (extremeHoldUntil > 0f)
            {
                // 主按钮从左往右回满，满了就能再点
                holdFill.anchorMax = new Vector2(Mathf.Clamp01(1f - (extremeHoldUntil - now) / EXTREME_HOLD_SECONDS), 1f);
                if (now >= extremeHoldUntil)
                {
                    extremeHoldUntil = 0f;
                    RefreshReforgeCosts();
                }
            }

            if (ReferenceEquals(autoReforgeItem, null) || now < nextAutoReforgeAt || BossRushUI.IsGamePaused())
            {
                return;
            }
            nextAutoReforgeAt = now + AUTO_REFORGE_INTERVAL;

            int before = autoReforgeCount;
            if (reforgeReady && ReferenceEquals(selectedItem, autoReforgeItem))
            {
                OnReforgeButtonClick();
            }
            // 没洗成（付不起、全固定了、物品没了）就停，别空转
            if (autoReforgeCount == before)
            {
                StopAutoReforge();
                RefreshReforgeCosts();
            }
        }

        /// <summary>换物品时调用：解除停手，目标回到任意一条。</summary>
        private void ResetExtremeWatch()
        {
            extremeHoldUntil = 0f;
            extremeTarget = null;
        }
    }
}
