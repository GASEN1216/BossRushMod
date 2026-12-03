// ============================================================================
// CampaignHud.cs - 局内契约目标追踪条
// ============================================================================
// 在屏幕右上角显示当前契约的章节名与逐条目标进度。
// 由 CampaignRuntimeModule.OnUpdate 每帧驱动；未武装契约时隐藏并早返。
//
// UI 硬约束（AGENTS 4.14 + tests/BossRushUISharedLibraryGuard.py），照 RandomEventHud：
//   - Canvas 一律 BossRushUI.CreateCanvasRoot(..., interactive:false)：
//     内部已配好 CanvasScaler 并关掉 GraphicRaycaster，本文件不得自己 AddComponent。
//   - sortingOrder 复用 BossRushUILayers.HudOverlay 常量，禁止魔法数字。
//   - 颜色只用 BossRushHudColors token；文本一律 TMP + 共享字体解析器。
//   - 全部 Graphic 的 raycastTarget 置 false：HUD 必须让点击穿透。
//
// 【性能】Tick 是每帧路径：只在文本真的变化时才写 TMP.text，
// 其余帧只有一次字符串构建前的短路比较。未武装时第一行就早返，零成本。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>局内契约目标 HUD。非交互，点击必须穿透。</summary>
    internal static class CampaignHud
    {
        #region 状态

        private static Canvas _canvas;
        private static GameObject _panel;
        private static TextMeshProUGUI _titleText;
        private static TextMeshProUGUI _bodyText;

        /// <summary>
        /// 上一次写进 TMP 时对应的章节 ID；null 表示下一帧必须重建。
        /// 与下面两个数组一起构成**零分配脏检查**：只有内容真的变了才拼字符串。
        /// </summary>
        private static string _shownChapterId;
        private static bool _shownChinese;

        /// <summary>上一次写进 TMP 时各目标的计数。容器复用，比对不分配。</summary>
        private static readonly List<int> _shownCurrent = new List<int>();

        /// <summary>上一次写进 TMP 时各目标的失败位。</summary>
        private static readonly List<bool> _shownFailed = new List<bool>();

        private static bool _buildFailed;

        /// <summary>下一次重新量官方右上角提示栈下沿的时刻（unscaled）。</summary>
        private static float _nextAnchorCheck;

        /// <summary>正文拼装缓冲。复用同一个 builder，避免每帧新建。</summary>
        private static readonly StringBuilder _builder = new StringBuilder(160);

        // 行着色（审美审查 UA-24）：完成 / 失败 / 进行中不再只靠行首符号区分。token 预先转成十六进制，不每帧拼。
        private static readonly string DoneHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.SuccessText);
        private static readonly string FailedHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.DangerText);
        private static readonly string CountHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.TextPrimary);

        /// <summary>进度推进时面板上叠的一层 Accent 闪光（0.35→0，0.6 秒）。只在推进那一刻播，常态关着、零开销。</summary>
        private static Image _flash;
        private static float _flashElapsed = -1f;
        private const float FlashSeconds = 0.6f;
        private const float FlashPeakAlpha = 0.35f;

        #endregion

        #region 每帧驱动

        /// <summary>由运行时模块 OnUpdate 调用。未武装契约时隐藏并早返。</summary>
        internal static void Tick()
        {
            try
            {
                if (!CampaignObjectiveTracker.IsArmed)
                {
                    HideImmediate();
                    return;
                }

                CampaignChapterDef def = CampaignProgressService.GetActiveChapterDef();
                if (def == null)
                {
                    HideImmediate();
                    return;
                }

                EnsureBuilt();
                if (_panel == null) return;

                if (!_panel.activeSelf)
                {
                    _panel.SetActive(true);
                    // 从隐藏到显示：淡入 + 微放大，不再一帧切出来（UA-24）。轴心在右上角，放大从角上长出来。
                    BossRushUI.PlayOpenAnimation(_panel);
                }

                // 跟随官方 HUD 显隐：背包、地图与对话画在 sortingOrder 100 的官方画布上，本 HUD 在
                // HudOverlay（1200），不让位就会压在它们上面（口径同 SkyIslandHud，判定共用 BossRushUI）。
                // 只开关画布、不走 HideImmediate：后者会作废进度快照，关掉背包那一帧还要重拼一次正文。
                bool visible = !BossRushUI.IsOfficialHudHidden();
                // 暂停菜单开着时也收起（常驻 HUD 同一口径，2026-09-14）：暂停菜单不是 View，不让官方 HUD 隐藏。
                if (BossRushUI.IsGamePaused()) visible = false;
                if (_canvas != null && _canvas.enabled != visible) _canvas.enabled = visible;

                // 进度闪光：暂停与让位期间不推进（unscaled 时间，自己过暂停门）。
                if (_flashElapsed >= 0f && visible) StepFlash(Time.unscaledDeltaTime);

                // 顶边排在官方右上角「操作说明」提示栈下面：它展开后会一路长到屏幕中部，写死的 y=-110 会被盖住。
                // 0.25 秒量一次，位置真的变了才写。
                if (visible && Time.unscaledTime >= _nextAnchorCheck)
                {
                    _nextAnchorCheck = Time.unscaledTime + 0.25f;
                    RectTransform rect = _panel.transform as RectTransform;
                    float top = BossRushUI.GetTopRightHudTop(_canvas);
                    if (rect != null && Mathf.Abs(rect.anchoredPosition.y + top) >= 0.5f)
                        rect.anchoredPosition = new Vector2(-24f, -top);
                }

                // 脏检查放在**构建之前**：拼字符串本身就是分配，
                // 先拼再比等于每帧都付了代价（本文件早先的写法正是如此）。
                // 这里只比整数与 bool，零分配。
                if (!HasProgressChanged(def)) return;

                // 某条目标计数变大（含刚达成）才闪一下；换章、换语言、首次显示都不算。
                if (HasProgressAdvanced(def)) StartFlash();
                CaptureProgressSnapshot(def);

                string title = L10n.T("契约 · " + def.TitleCN, "Contract · " + def.TitleEN);
                if (_titleText != null) _titleText.text = title;

                string body = BuildBody();
                if (_bodyText != null)
                {
                    _bodyText.text = body;
                    float height = BossRushUI.MeasureTextHeight(_bodyText, 356f, 36f);
                    ((RectTransform)_panel.transform).SetSizeWithCurrentAnchors(
                        RectTransform.Axis.Vertical, 52f + height + 14f);
                }
            }
            catch (Exception)
            {
                // 每帧路径：不抛也不打日志
            }
        }

        /// <summary>
        /// 显示内容是否需要重建。只读整数与 bool，不分配。
        /// </summary>
        private static bool HasProgressChanged(CampaignChapterDef def)
        {
            if (!string.Equals(_shownChapterId, def.ChapterId, StringComparison.Ordinal)) return true;
            if (_shownChinese != L10n.IsChinese) return true;

            IList<CampaignObjectiveProgress> progress = CampaignObjectiveTracker.Progress;
            if (_shownCurrent.Count != progress.Count) return true;

            for (int i = 0; i < progress.Count; i++)
            {
                CampaignObjectiveProgress item = progress[i];
                int current = item != null ? item.Current : 0;
                bool failed = item != null && item.Failed;
                if (_shownCurrent[i] != current) return true;
                if (_shownFailed[i] != failed) return true;
            }
            return false;
        }

        /// <summary>
        /// 与上一次显示相比，同一章、同一语言下是否有某条目标的计数变大。只读整数，不分配。
        /// </summary>
        private static bool HasProgressAdvanced(CampaignChapterDef def)
        {
            if (!string.Equals(_shownChapterId, def.ChapterId, StringComparison.Ordinal)) return false;
            if (_shownChinese != L10n.IsChinese) return false;

            IList<CampaignObjectiveProgress> progress = CampaignObjectiveTracker.Progress;
            if (_shownCurrent.Count != progress.Count) return false;

            for (int i = 0; i < progress.Count; i++)
            {
                CampaignObjectiveProgress item = progress[i];
                if (item != null && !item.Failed && item.Current > _shownCurrent[i]) return true;
            }
            return false;
        }

        private static void StartFlash()
        {
            if (_flash == null) return;
            _flashElapsed = 0f;
            _flash.enabled = true;
            StepFlash(0f);
            if (_panel != null && BossRushInkTheme.Active)
            {
                BossRushInkSkin.SpawnRing(_panel.transform, Vector2.zero, 110f, BossRushInkColors.Gold, 0.5f, 1.9f, 0.45f);
            }
        }

        /// <summary>闪光推进：SmoothStep 从峰值落到 0，播完关掉 Image。</summary>
        private static void StepFlash(float delta)
        {
            if (_flash == null)
            {
                _flashElapsed = -1f;
                return;
            }

            _flashElapsed += delta;
            float t = Mathf.Clamp01(_flashElapsed / FlashSeconds);
            Color c = _flash.color;
            c.a = FlashPeakAlpha * (1f - BossRushUI.SmoothStep(t));
            _flash.color = c;
            if (t >= 1f)
            {
                _flash.enabled = false;
                _flashElapsed = -1f;
            }
        }

        /// <summary>记下这次显示对应的进度快照。</summary>
        private static void CaptureProgressSnapshot(CampaignChapterDef def)
        {
            _shownChapterId = def.ChapterId;
            _shownChinese = L10n.IsChinese;
            _shownCurrent.Clear();
            _shownFailed.Clear();

            IList<CampaignObjectiveProgress> progress = CampaignObjectiveTracker.Progress;
            for (int i = 0; i < progress.Count; i++)
            {
                CampaignObjectiveProgress item = progress[i];
                _shownCurrent.Add(item != null ? item.Current : 0);
                _shownFailed.Add(item != null && item.Failed);
            }
        }

        /// <summary>逐条目标的一行进度文本。</summary>
        private static string BuildBody()
        {
            _builder.Length = 0;

            IList<CampaignObjectiveProgress> progress = CampaignObjectiveTracker.Progress;
            for (int i = 0; i < progress.Count; i++)
            {
                CampaignObjectiveProgress item = progress[i];
                if (item == null || item.Def == null) continue;

                if (_builder.Length > 0) _builder.Append('\n');

                // 完成整行 SuccessText、失败整行 DangerText；进行中保持正文的 TextSecondary，计数用 TextPrimary 提出来。
                if (item.Failed) _builder.Append("<color=").Append(FailedHex).Append(">× ");
                else if (item.IsSatisfied) _builder.Append("<color=").Append(DoneHex).Append(">√ ");
                else _builder.Append("· ");

                _builder.Append(L10n.T(item.Def.DescCN, item.Def.DescEN));

                if (item.Failed)
                {
                    _builder.Append(L10n.T("（本局已失败）", " (failed)"));
                }
                else if (item.Def.Threshold > 1)
                {
                    _builder.Append("  ");
                    if (!item.IsSatisfied) _builder.Append("<color=").Append(CountHex).Append('>');
                    _builder.Append(item.Current).Append('/').Append(item.Def.Threshold);
                    if (!item.IsSatisfied) _builder.Append("</color>");
                }

                if (item.Failed || item.IsSatisfied) _builder.Append("</color>");
            }

            return _builder.ToString();
        }

        #endregion

        #region 构建

        private static void EnsureBuilt()
        {
            if (_panel != null || _buildFailed) return;

            try
            {
                _canvas = BossRushUI.CreateCanvasRoot(
                    "BossRushCampaignHudCanvas", BossRushUILayers.HudOverlay, false);
                UnityEngine.Object.DontDestroyOnLoad(_canvas.gameObject);

                // 右上角贴边，避开左上角的随机事件徽章与波次提示
                _panel = ZombieModeUIHelper.CreateRect(
                    "CampaignHud", _canvas.transform,
                    new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-24f, -110f), new Vector2(380f, 100f),
                    new Vector2(1f, 1f));

                Image background = _panel.AddComponent<Image>();
                background.color = BossRushHudColors.Surface;
                background.raycastTarget = false;
                BossRushUI.ApplyFramedPanelSkin(background, 10, BossRushUISkinPart.Card);

                // 进度闪光层：与卡片同形（Card 档、同半径），排在文字下面，常态关着。
                GameObject flashObj = ZombieModeUIHelper.CreateRect(
                    "ProgressFlash", _panel.transform, Vector2.zero, Vector2.one,
                    Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
                _flash = flashObj.AddComponent<Image>();
                _flash.color = new Color(BossRushHudColors.Accent.r, BossRushHudColors.Accent.g, BossRushHudColors.Accent.b, 0f);
                _flash.raycastTarget = false;
                BossRushUI.ApplyPanelSkin(_flash, 10, BossRushUISkinPart.Card);
                _flash.enabled = false;

                // 字号梯度（UA-24）：标题 17 粗体、正文 15（常驻 HUD 正文 15–18）；旧写法 15 / 13，层级几乎看不出。
                _titleText = ZombieModeUIHelper.CreateText(
                    "Title", _panel.transform, string.Empty, 17f,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -24f), new Vector2(-24f, 40f),
                    TextAlignmentOptions.Left, BossRushHudColors.Accent);
                _titleText.fontStyle = FontStyles.Bold;
                _titleText.raycastTarget = false;
                BossRushUI.ApplyGameFont(_titleText);
                RectTransform titleBrush = BossRushInkSkin.CreateBrushStroke(
                    _panel.transform, "TitleBrush", new Vector2(160f, 4f),
                    new Vector2(12f, -38f), BossRushInkColors.Gold);
                if (titleBrush != null)
                {
                    titleBrush.anchorMin = titleBrush.anchorMax = new Vector2(0f, 1f);
                    titleBrush.pivot = new Vector2(0f, 0.5f);
                }

                _bodyText = ZombieModeUIHelper.CreateText(
                    "Body", _panel.transform, string.Empty, 15f,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -52f), new Vector2(-24f, 36f),
                    TextAlignmentOptions.TopLeft, BossRushHudColors.TextSecondary);
                _bodyText.richText = true;
                _bodyText.rectTransform.pivot = new Vector2(0.5f, 1f);
                _bodyText.raycastTarget = false;
                BossRushUI.ApplyGameFont(_bodyText);
            }
            catch (Exception e)
            {
                // 构建失败只记一次，之后不再重试——每帧重试会刷爆日志
                _buildFailed = true;
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] HUD 构建失败: " + e.Message);
                HideImmediate();
            }
        }

        #endregion

        #region 隐藏与清理

        private static void HideImmediate()
        {
            try
            {
                if (_panel != null && _panel.activeSelf) _panel.SetActive(false);
                if (_flash != null) _flash.enabled = false;
                _flashElapsed = -1f;
                // 快照作废：下次显示时无条件重建一次，
                // 顺带覆盖「隐藏期间换了语言」这种不体现在计数上的变化
                _shownChapterId = null;
                _shownCurrent.Clear();
                _shownFailed.Clear();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 隐藏目标 HUD 失败: " + e.Message);
            }
        }

        /// <summary>宿主销毁时的静态缓存复位。</summary>
        internal static void ResetStaticCaches()
        {
            try
            {
                if (_canvas != null)
                {
                    UnityEngine.Object.Destroy(_canvas.gameObject);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 销毁 HUD 画布失败: " + e.Message);
            }

            _canvas = null;
            _panel = null;
            _titleText = null;
            _bodyText = null;
            _flash = null;
            _flashElapsed = -1f;
            _shownChapterId = null;
            _shownCurrent.Clear();
            _shownFailed.Clear();
            _buildFailed = false;
            _nextAnchorCheck = 0f;
        }

        #endregion
    }
}
