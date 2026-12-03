// ============================================================================
// PetNestUIMotion.cs - 遗种巢主面板的局部刷新与动效接线（2026-10-17 UI 与交互对照审查）
// ============================================================================
// 与 PetNestUI.cs 是同一个 partial 类，拆开为行数预算（PetNestUI.cs 贴着 1200 行）。
// 只在 PetNestUI 已建好的 surface / canvas 里摆东西：**不创建 canvas、不碰 sortingOrder**。
//
// 同页点击不整页重来：伙伴页只重画变了的那一块（PetNestUIPartnerPage.cs），孵化 / 图鉴整页重建时
// 只有「刚被选中」的那一项描边淡入。页签是一行字，选中的下面压一笔鎏金；进度条从旧值走到新值；
// 成败都弹底部轻提示；官方翻页键（Q / E、手柄肩键）切页签；演出关掉时面板自动刷新一次。
// ============================================================================

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed partial class PetNestUI
    {
        #region 状态

        private static readonly PetNestUIPage[] PageOrder =
        {
            PetNestUIPage.Nest, PetNestUIPage.Hatch, PetNestUIPage.Museum,
        };

        private const float SelectFadeSeconds = 0.14f;
        private const float DetailFadeSeconds = 0.16f;
        private const float TabSlideSeconds = 0.18f;
        /// <summary>页签行的中心高度；标题墨笔字的英文小字压在它上面（UILayoutReadabilityGuard 复算间距）。</summary>
        private const float TabStripY = 292f;
        /// <summary>托住整排页签的淡金横笔；金笔指示条落在它上面一点。</summary>
        private const float TabRuleY = 268f;
        private const float TabStrokeWidth = 132f;
        private const float TabWriteSeconds = 0.30f;
        /// <summary>首开时等面板墨晕起来再写金笔。</summary>
        private const float TabFirstWriteDelay = 0.30f;
        private const float TabHoverWashAlpha = 0.12f;

        private PetNestSortMode _sortMode;

        // 进度条与它旁边的数字上一次的值（按 Key），新值不同就从旧值走过去
        private readonly Dictionary<string, float> _lastProgress = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _lastProgressNumber = new Dictionary<string, int>(StringComparer.Ordinal);

        private RectTransform _tabIndicator;
        /// <summary>指示条里那一笔金（左端固定，宽度从 0 写到满）。</summary>
        private RectTransform _tabStroke;
        /// <summary>金笔开始写的时刻（unscaled）；小于 0 = 没在写。</summary>
        private float _tabWriteStart = -1f;
        /// <summary>金笔上一次写在哪个页签下；-1 = 还没写过。</summary>
        private int _tabStrokePage = -1;
        private PetNestToast _toast;
        private bool _revealWasOpen;
        /// <summary>有崽刚到家：什么时候把它带回来的东西翻出来（unscaled）；0 = 没有。</summary>
        private float _showResultsAt;

        #endregion

        #region 接线（PetNestUI.Build / BuildTabs / RefreshHeader / Refresh / Update 各调一处）

        private void InitMotion(Transform surface)
        {
            _toast = PetNestToast.Create(surface, new Vector2(0f, -356f));
            PetNestPageKeys.Attach(_canvas.gameObject, StepPage, IsCoveredByChildWindow);
        }

        /// <summary>
        /// 页签下的金笔（审查 A-2；2026-11-25 水墨统一）：一道淡金横笔托住整排页签，选中页签下压一笔鎏金
        /// （Accent 强调色；AccentFill 留给每屏唯一的主操作填充，§4.14）。切页时滑过去，同时从左重写。
        /// </summary>
        private void BuildTabIndicator(Transform parent)
        {
            BossRushInkSkin.CreateInkDivider(parent, 1300f, new Vector2(0f, TabRuleY));
            GameObject holder = ZombieModeUIHelper.CreateRect("TabIndicator", parent, new Vector2(0.5f, 0.5f), new Vector2(TabStrokeWidth, 10f));
            _tabIndicator = holder.GetComponent<RectTransform>();
            _tabIndicator.anchoredPosition = new Vector2(TabX(PetNestUIPage.Nest), TabRuleY + 2f);
            _tabStroke = BossRushInkSkin.CreateBrushStroke(holder.transform, "TabStroke", new Vector2(TabStrokeWidth, 10f), Vector2.zero, BossRushUIColors.Accent);
            _tabStroke.pivot = new Vector2(0f, 0.5f);
            _tabStroke.anchoredPosition = new Vector2(-TabStrokeWidth * 0.5f, 0f);
            _tabStroke.sizeDelta = new Vector2(0f, 10f);
        }

        /// <summary>三个页签居中排开，间距 220。</summary>
        private static float TabX(PetNestUIPage page)
        {
            int index = Array.IndexOf(PageOrder, page);
            return -220f + Mathf.Max(0, index) * 220f;
        }

        /// <summary>
        /// 水墨页签：一行字，不铺底、不描边。选中 = 宣纸粗字（下面那笔金由 <see cref="MoveTabIndicator"/> 管），
        /// 未选中 = 淡字；悬停时字后洇出一小片淡金。底色走共享 ColorBlock 入口，不直接写 Image.color。
        /// </summary>
        private static void ApplyTabStyle(Button tab, bool selected)
        {
            if (tab == null) return;
            Color gold = BossRushUIColors.Accent;
            Color clear = new Color(gold.r, gold.g, gold.b, 0f);
            ZombieModeUIHelper.ApplyButtonColors(tab, clear, new Color(gold.r, gold.g, gold.b, TabHoverWashAlpha), clear);
            // 共享入口按按钮角色补的那道墨笔边：一行字的页签不要
            BossRushInkSkin.SetFrameColor(tab.targetGraphic, Color.clear);
            TextMeshProUGUI label = tab.GetComponentInChildren<TextMeshProUGUI>();
            if (label == null) return;
            label.color = selected ? BossRushUIColors.TextPrimary : BossRushUIColors.TextSecondary;
            label.fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
        }

        private void MoveTabIndicator()
        {
            if (_tabIndicator == null) return;
            bool visible = IsAtHome();
            _tabIndicator.gameObject.SetActive(visible);
            PetNestSlideX.Play(_tabIndicator, TabX(_page), TabSlideSeconds, !_hasRendered);
            int shown = visible ? (int)_page : -1;
            if (shown >= 0 && shown != _tabStrokePage)
            {
                // 换页：金笔边滑边从左重写，配一声翻纸；首开等面板墨晕起来再写。同页重绘不动。
                _tabWriteStart = Time.unscaledTime + (_hasRendered ? 0f : TabFirstWriteDelay);
                if (_tabStroke != null) _tabStroke.sizeDelta = new Vector2(0f, _tabStroke.sizeDelta.y);
                if (_hasRendered) BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxPaperTurn);
            }
            _tabStrokePage = shown;
        }

        /// <summary>每帧（TickMotion 里）：正在写的那笔金往右长，写满就停。</summary>
        private void TickTabStroke()
        {
            if (_tabStroke == null)
            {
                _tabWriteStart = -1f;
                return;
            }
            float t = (Time.unscaledTime - _tabWriteStart) / TabWriteSeconds;
            _tabStroke.sizeDelta = new Vector2(TabStrokeWidth * BossRushUI.EaseOut(Mathf.Clamp01(t)), _tabStroke.sizeDelta.y);
            if (t >= 1f) _tabWriteStart = -1f;
        }

        /// <summary>官方翻页键：在页签之间循环。出击中只有一页，不翻。</summary>
        private void StepPage(int delta)
        {
            if (!IsAtHome()) return;
            int index = Mathf.Max(0, Array.IndexOf(PageOrder, _page));
            SwitchPage(PageOrder[(index + delta + PageOrder.Length) % PageOrder.Length]);
        }

        /// <summary>每帧入口（PetNestUI.Update 第一行调）：页签金笔、演出关闭后刷新一次、刚到家的翻牌。</summary>
        private void TickMotion()
        {
            if (_tabWriteStart >= 0f) TickTabStroke();
            bool revealOpen = PetNestHatchRevealView.IsOpen || PetNestExpeditionRevealView.IsOpen;
            if (_revealWasOpen && !revealOpen)
            {
                _revealWasOpen = false;
                Refresh();
                return;
            }
            _revealWasOpen = revealOpen;
            if (_showResultsAt <= 0f || Time.unscaledTime < _showResultsAt || IsCoveredByChildWindow()) return;
            _showResultsAt = 0f;
            ShowExpeditionResults();
        }

        /// <summary>底部轻提示：成的绿边，没成的红边。</summary>
        private void ShowToast(string text, bool failed)
        {
            if (_toast != null) _toast.Show(text, failed);
        }

        /// <summary>伙伴页的一次操作：成了说一句，没成说为什么。</summary>
        private void ReportAction(bool ok, string failureReasonId, string successText)
        {
            if (!ok)
            {
                ShowToast(PetNestLocalization.DescribeFailure(failureReasonId), true);
                return;
            }
            if (successText == null) return;
            ShowToast(successText, false);
            IntegrationUIFeedback.PlaySound(IntegrationUIFeedback.SoundConfirm);
        }

        #endregion

        #region 进度条与数字（审查 A-3）

        /// <summary>
        /// 进度条建好后登记：有上一次的值就从旧值平滑走到新值（复用随从 HUD 的 PetNestHudBarSmoother），
        /// 数字从旧值滚到新值。
        /// </summary>
        private void RegisterProgressBar(Image fill, TMP_Text number, PetNestCardData data)
        {
            if (fill == null || data == null) return;
            float target = Mathf.Clamp01(data.Progress);
            PetNestHudBarSmoother smoother = null;
            if (!string.IsNullOrEmpty(data.Key))
            {
                float previous;
                if (_lastProgress.TryGetValue(data.Key, out previous) && !Mathf.Approximately(previous, target))
                {
                    fill.fillAmount = previous;
                    smoother = fill.gameObject.AddComponent<PetNestHudBarSmoother>();
                    smoother.SetTarget(target);
                }
                _lastProgress[data.Key] = target;

                int value;
                string rest;
                if (number != null && TrySplitLeadingNumber(data.ProgressText, out value, out rest))
                {
                    int old;
                    if (_lastProgressNumber.TryGetValue(data.Key, out old) && old != value)
                    {
                        string suffix = rest;
                        PetNestCountUp.Play(number, old, value, delegate (int v) { return v + suffix; }, 0.35f);
                    }
                    _lastProgressNumber[data.Key] = value;
                }
            }
        }

        /// <summary>「12 / 240」拆成 12 与「 / 240」。不是数字开头就不滚。</summary>
        private static bool TrySplitLeadingNumber(string text, out int value, out string rest)
        {
            value = 0;
            rest = null;
            if (string.IsNullOrEmpty(text)) return false;
            int end = 0;
            while (end < text.Length && char.IsDigit(text[end])) end++;
            if (end == 0 || end > 9) return false;
            value = int.Parse(text.Substring(0, end));
            rest = text.Substring(end);
            return true;
        }

        #endregion

        #region 回调（BuildPageContent 交给各页）

        /// <summary>排序（审查 B-1）：轮换四种排序。</summary>
        private void CycleSort()
        {
            _sortMode = (PetNestSortMode)(((int)_sortMode + 1) % 4);
            Refresh();
        }

        /// <summary>就地揭晓（审查 D-1）：演出层压在面板之上，翻完关掉时 TickMotion 自动刷新面板。</summary>
        private void ShowExpeditionResults()
        {
            try
            {
                PetNestExpeditionRevealView.PlayPending();
                _revealWasOpen = PetNestExpeditionRevealView.IsOpen;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 就地揭晓失败: " + e.Message);
            }
        }

        /// <summary>全部孵化（审查 C-2）：结果已经落档，这里只交给演出层一次揭晓。</summary>
        private void OnHatchedBatch(List<PetNestHatchResult> results)
        {
            if (results == null || results.Count == 0) return;
            if (results.Count == 1) PetNestHatchRevealView.Play(results[0]);
            else PetNestHatchRevealView.PlayBatch(results);
            _revealWasOpen = PetNestHatchRevealView.IsOpen;
        }

        #endregion
    }
}
