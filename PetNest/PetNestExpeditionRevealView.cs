// ============================================================================
// PetNestExpeditionRevealView.cs - 外出归来的翻牌演出
// ============================================================================
// 借官方 DeathLottery 的翻牌节奏语言，自建实现（只借 UI 语言，不碰它的抽卡逻辑）。
//
// 硬约束（tests/PetNestRevealIdempotencyGuard.py 守卫）：
//   - **只回放已 settled 的结果**：本文件不得出现任何 roll 符号与写档符号；
//   - 唯一允许的服务层写调用是 MarkRevealed——那是"翻完牌把记录移出待翻列表"，
//     不是结算；
//   - 演出中断不影响结果：结果与 settled 标记在结算时就已落档，
//     下次回基地会重新弹出未翻的牌。
//
// 2026-09-23 审美审查 UA-11 / UA-13：真的有一张牌——背面是目的地与档位色条，
// 翻面是 localScale.x 1→0 换面再 0→1（SmoothStep、暂停感知，不用随机数）；
// 正面是崽的立绘 + 装饰名 + 结果色条；
// 战利品是物品图标 + 名字；翻完最后一张**不自动收**，「跳过」变「关闭」，等玩家自己点（与孵化揭晓同口径）。
//
// 2026-09-24 UI 共识对照审查 A-40（CR-2026-09-24-002）：播放中点「跳过」或按 ESC 不再直接关窗——
// 旧版把剩下的记录标成已翻就收工，带回什么一张都没显示。现在跳到**一屏结果汇总**（每只一行：
// 装饰名 · 结果 · 目的地 · 现金 / 战利品件数），再由「关闭」收起；一次翻两张以上的，翻完最后一张也收成这一屏。
//
// 2026-12-03 外出不再有死亡与负伤：每一张都是平安归来。旧版没翻完的「没回来」记录写成走散了，崽可以在图鉴页接回家。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>远征结算翻牌演出。逐张翻，纯回放。</summary>
    internal sealed class PetNestExpeditionRevealView : MonoBehaviour
    {
        #region 节奏（时长草案）

        private const float CardEnterSeconds = 0.3f;
        private const float CardFlipSeconds = 0.55f;
        private const float CardHoldSeconds = 1.4f;

        /// <summary>翻牌卡上最多点名的战利品件数，多出来的并成「+N」。</summary>
        private const int MaxLootNamesShown = 3;

        #endregion

        #region 版式

        private static readonly Vector2 SurfaceSize = new Vector2(820f, 520f);
        private static readonly Vector2 CardSize = new Vector2(380f, 200f);
        private const float CardCenterY = 80f;
        private const float PortraitSize = 128f;
        private const float LootIconSize = 48f;
        private const float LootTileWidth = 140f;
        /// <summary>翻到一半时纵向微缩：横向压扁的同时上下也收一点，看起来像牌在转，而不是被捏扁。</summary>
        private const float FlipMinHeightScale = 0.94f;

        #endregion

        private static PetNestExpeditionRevealView _instance;

        private Canvas _canvas;
        private ZombieModeUIHelper.ModalInputLease _modalLease;
        private PetNestCancelKey _cancelKey;
        private TextMeshProUGUI _titleText;
        private GameObject _card;
        private Image _cardStroke;
        private GameObject _backFace;
        private GameObject _frontFace;
        private TextMeshProUGUI _backTitle;
        private TextMeshProUGUI _backTier;
        private Image _backBar;
        private TextMeshProUGUI _detailText;
        private GameObject _lootRow;
        private Button _skipButton;
        private TextMeshProUGUI _skipLabel;
        private TextMeshProUGUI _summaryText;
        private List<PetNestExpeditionRecord> _pending;
        private bool _finished;

        /// <summary>演出是否在播（ESC 优先级判定用）。</summary>
        internal static bool IsOpen
        {
            get { return _instance != null; }
        }

        /// <summary>
        /// 把所有已结算未翻牌的远征逐张翻出来。没有待翻记录时直接返回。
        /// </summary>
        internal static void PlayPending()
        {
            try
            {
                // 正翻着就不重来：基地维护每 5 秒会再叫一次
                if (IsOpen) return;
                List<PetNestExpeditionRecord> pending = PetNestExpeditionService.GetPendingReveals();
                if (pending == null || pending.Count == 0) return;

                Stop();
                GameObject host = new GameObject("BossRush_PetNestExpeditionReveal");
                UnityEngine.Object.DontDestroyOnLoad(host);
                _instance = host.AddComponent<PetNestExpeditionRevealView>();
                _instance._pending = pending;
                _instance.Build();
                _instance.StartCoroutine(_instance.PlayRoutine());
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 远征翻牌启动失败: " + e.Message);
                Stop();
            }
        }

        /// <summary>中断并销毁演出。幂等；未翻的牌下次回基地会重新弹。</summary>
        internal static void Stop()
        {
            try
            {
                if (_instance == null) return;
                _instance.ReleaseLease();
                if (_instance._cancelKey != null) _instance._cancelKey.Detach();
                if (_instance.gameObject != null)
                {
                    UnityEngine.Object.Destroy(_instance.gameObject);
                }
            }
            catch (Exception)
            {
                // 销毁失败只丢引用
            }
            finally
            {
                _instance = null;
            }
        }

        /// <summary>玩家点「关闭 / 跳过」或按 ESC 收场：画布淡出 0.12 秒（UA-21）。切图等被动路径走 Stop()。</summary>
        private void CloseByPlayer()
        {
            if (_instance != this) return;
            ReleaseLease();
            if (_cancelKey != null) _cancelKey.Detach();
            _instance = null;
            StopAllCoroutines();
            PetNestUI.FadeOutAndDestroy(gameObject, _canvas);
        }

        private void OnDestroy()
        {
            ReleaseLease();
            if (_instance == this) _instance = null;
        }

        private void ReleaseLease()
        {
            try
            {
                if (_modalLease != null)
                {
                    _modalLease.Release();
                    _modalLease = null;
                }
            }
            catch (Exception)
            {
                // 释放失败也要丢引用，避免二次 Release
            }
        }

        private void Build()
        {
            _canvas = BossRushUI.CreateCanvasRoot(
                "BossRush_PetNestExpeditionRevealCanvas", BossRushUILayers.PetNestModal, true);
            _canvas.transform.SetParent(transform, false);

            BossRushUI.CreateBackdrop(_canvas.transform);

            GameObject surface = ZombieModeUIHelper.CreateRect(
                "Surface", _canvas.transform, new Vector2(0.5f, 0.5f), SurfaceSize);
            Image image = surface.AddComponent<Image>();
            image.color = BossRushUIColors.Surface;
            BossRushUI.ApplyFramedPanelSkin(image, 14, BossRushUISkinPart.Panel);

            _titleText = BossRushInkWidgets.CreateHeaderTitle(
                surface.transform,
                "Title",
                L10n.T("回家了", "Back home"),
                new Vector2(0f, 212f),
                new Vector2(760f, 46f),
                30f,
                TextAlignmentOptions.Center,
                true);

            BuildCard(surface.transform);

            _detailText = ZombieModeUIHelper.CreateText(
                "Detail", surface.transform, string.Empty, 18f,
                new Vector2(0f, -54f), new Vector2(760f, 60f),
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            BossRushUI.ApplyGameFont(_detailText);

            // 结果汇总（A-40）：标题与底部按钮之间整块，平时收着，跳过或翻完多张时才出现。
            _summaryText = ZombieModeUIHelper.CreateText(
                "Summary", surface.transform, string.Empty, 18f,
                new Vector2(0f, -4f), new Vector2(740f, 360f),
                TextAlignmentOptions.Top, BossRushUIColors.TextPrimary);
            _summaryText.lineSpacing = 12f;
            BossRushUI.ApplyGameFont(_summaryText);
            _summaryText.gameObject.SetActive(false);

            _lootRow = ZombieModeUIHelper.CreateRect(
                "LootRow", surface.transform, new Vector2(0.5f, 0.5f), new Vector2(760f, LootIconSize + 28f));
            _lootRow.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -130f);
            HorizontalLayoutGroup lootLayout = _lootRow.AddComponent<HorizontalLayoutGroup>();
            lootLayout.childAlignment = TextAnchor.MiddleCenter;
            lootLayout.spacing = 16f;
            lootLayout.childControlWidth = false;
            lootLayout.childControlHeight = false;
            lootLayout.childForceExpandWidth = false;
            lootLayout.childForceExpandHeight = false;

            // 跳过：一次派 6 只崽就是 13.5 秒全屏遮罩，没有跳过键是不可接受的。跳过 = 跳到结果汇总（A-40）。
            // 翻完最后一张之后它变成「关闭」（主操作 AccentFill），等玩家看完自己收（UA-13）。
            _skipButton = ZombieModeUIHelper.CreateButton(
                "Skip", surface.transform, L10n.T("跳过", "Skip"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -SurfaceSize.y * 0.5f + 42f), new Vector2(170f, 44f),
                BossRushUIColors.SurfaceRaised, 18f, new Vector2(160f, 40f),
                delegate { OnSkipOrClose(); }, true);
            if (_skipButton != null)
            {
                BossRushUIKit.StyleSecondaryButton(_skipButton);
                _skipLabel = _skipButton.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            // 接管输入：遮罩盖住画面却不拦输入的话，玩家会在看不见的情况下
            // 摸到交互点、打开面板、走进战斗
            _modalLease = ZombieModeUIHelper.ClaimModalInput(_canvas.gameObject, "PetNestExpeditionReveal");
            // ESC / 手柄取消 = 与按钮同一个入口（播放中跳到汇总、汇总 / 翻完后关闭）
            _cancelKey = PetNestCancelKey.Attach(_canvas.gameObject, OnSkipOrClose, null);

            BossRushUI.PlayOpenAnimation(surface);
        }

        /// <summary>牌：背面（目的地 + 档位色条）与正面（立绘 + 名字 + 结果色条）两层，翻面时互换显隐。</summary>
        private void BuildCard(Transform parent)
        {
            _card = BossRushUI.CreateCard(
                "FlipCard", parent, new Vector2(0f, CardCenterY), CardSize,
                BossRushUIColors.SurfaceRaised, BossRushUIColors.Accent, false);
            Transform stroke = _card.transform.Find("Stroke");
            _cardStroke = stroke != null ? stroke.GetComponent<Image>() : null;

            _backFace = ZombieModeUIHelper.CreateRect(
                "Back", _card.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            _backTitle = ZombieModeUIHelper.CreateText(
                "BackTitle", _backFace.transform, string.Empty, 26f,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 22f), new Vector2(-32f, 40f),
                TextAlignmentOptions.Center, BossRushUIColors.TextPrimary);
            _backTitle.fontStyle = FontStyles.Bold;
            BossRushUI.ApplyGameFont(_backTitle);
            _backTier = ZombieModeUIHelper.CreateText(
                "BackTier", _backFace.transform, string.Empty, 18f,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -20f), new Vector2(-32f, 30f),
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            BossRushUI.ApplyGameFont(_backTier);
            _backBar = CreateBar(_backFace.transform, "BackBar");

            _frontFace = ZombieModeUIHelper.CreateRect(
                "Front", _card.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            _frontFace.SetActive(false);
        }

        /// <summary>牌底边的一笔水墨色带（档位 / 结果色）。</summary>
        private static Image CreateBar(Transform parent, string name)
        {
            GameObject bar = ZombieModeUIHelper.CreateRect(
                name, parent, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 14f), new Vector2(-36f, 6f), new Vector2(0.5f, 0.5f));
            Image image = bar.AddComponent<Image>();
            image.sprite = BossRushInkSkin.GetBrushSprite();
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// 播放中 = 跳过：停掉翻牌，把还没翻的记录一次性标记为已翻，然后**跳到一屏结果汇总**（A-40），不关窗。
        /// 结果早已落档，跳过只是不看动画。汇总 / 翻完之后 = 关闭。
        /// </summary>
        private void OnSkipOrClose()
        {
            if (!_finished)
            {
                SkipToSummary();
                return;
            }
            CloseByPlayer();
        }

        private void SkipToSummary()
        {
            // 翻牌协程连同它 yield 出去的翻面 / 等待一起停（本组件上只有这一个协程）。
            StopAllCoroutines();
            try
            {
                if (_pending != null)
                {
                    for (int i = 0; i < _pending.Count; i++)
                    {
                        if (_pending[i] == null) continue;
                        string reason;
                        PetNestExpeditionService.MarkRevealed(_pending[i], out reason);
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 跳过翻牌失败: " + e.Message);
            }
            ShowSummary();
        }

        /// <summary>收起翻牌，一屏列出这次全部结果；按钮变「关闭」，等玩家看完自己收。</summary>
        private void ShowSummary()
        {
            if (_card != null) _card.SetActive(false);
            ClearLoot();
            SetText(_detailText, string.Empty);
            if (_summaryText != null)
            {
                _summaryText.text = BuildSummary(_pending);
                Transform surface = _summaryText.transform.parent;
                if (surface != null && surface.Find("ExpeditionSummaryScroll") == null)
                {
                    InkScrollShell shell = BossRushInkWidgets.CreateScrollShell(
                        surface, "ExpeditionSummaryScroll", new Vector2(0f, -6f), new Vector2(736f, 330f), false, false);
                    if (shell != null)
                    {
                        _summaryText.rectTransform.SetParent(shell.Writ, false);
                        _summaryText.rectTransform.anchorMin = _summaryText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                        _summaryText.rectTransform.anchoredPosition = new Vector2(0f, -6f);
                        _summaryText.rectTransform.sizeDelta = new Vector2(676f, 290f);
                        BossRushInkWidgets.CreateSealBadge(
                            shell.Writ,
                            L10n.T("归家", "HOME"),
                            68f,
                            BossRushInkColors.Cinnabar,
                            new Vector2(286f, -104f),
                            -9f,
                            true,
                            shell.Root,
                            0.42f);
                        BossRushInkWidgets.PlayScrollUnroll(shell, 0.04f, 0.40f);
                    }
                }
                _summaryText.gameObject.SetActive(true);
            }
            Finish();
        }

        /// <summary>演出收尾：「跳过」变「关闭」，这一屏唯一的主操作（AccentFill）。</summary>
        private void Finish()
        {
            _finished = true;
            if (_skipLabel != null) _skipLabel.text = L10n.T("关闭", "Close");
            if (_skipButton != null) ZombieModeUIHelper.SetButtonBaseColor(_skipButton, BossRushUIColors.AccentFill);
        }

        /// <summary>
        /// 结果汇总：每只一行「装饰名  结果（结果色）  目的地 · 现金 · 战利品件数（次级色）」。
        /// 颜色走 token 转好的 hex；文案与翻牌正面同源（BuildCardTitle / DescribeOutcome / OutcomeColor）。
        /// </summary>
        private static string BuildSummary(List<PetNestExpeditionRecord> records)
        {
            string secondary = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.TextSecondary) + ">";
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            for (int i = 0; records != null && i < records.Count; i++)
            {
                PetNestExpeditionRecord record = records[i];
                if (record == null) continue;
                if (text.Length > 0) text.Append('\n');
                text.Append(BuildCardTitle(record)).Append("  <color=#")
                    .Append(ColorUtility.ToHtmlStringRGB(OutcomeColor(record))).Append('>')
                    .Append(DescribeOutcome(record)).Append("</color>  ")
                    .Append(secondary).Append(PetNestLocalization.DescribeDestination(record.destinationId));
                if (record.outcomeCash > 0L) text.Append(" · ").Append(L10n.T("现金", "Cash")).Append(" +").Append(record.outcomeCash);
                int loot = record.outcomeLootTypeIds != null ? record.outcomeLootTypeIds.Count : 0;
                if (loot > 0) text.Append(" · ").Append(L10n.T("战利品", "Loot")).Append(" ×").Append(loot);
                text.Append("</color>");
            }
            return text.ToString();
        }

        private IEnumerator PlayRoutine()
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                PetNestExpeditionRecord record = _pending[i];
                if (record == null) continue;

                // 背面：目的地 + 档位色条
                ShowBack(record);
                SetText(_detailText, string.Empty);
                ClearLoot();
                yield return WaitForPresentation(CardEnterSeconds);

                // 翻面：宽度收到 0 → 换成正面 → 再展开
                yield return Flip(record);

                SetText(_detailText, BuildCardDetail(record));
                BuildLoot(record);
                PlayOutcomeSound(record);
                yield return WaitForPresentation(CardHoldSeconds);

                // 翻完这张才把它移出待翻列表；中途退出的话下次回基地会重新弹
                string reason;
                PetNestExpeditionService.MarkRevealed(record, out reason);
            }

            // 最后一张**不自动收**（UA-13）。「跳过」变「关闭」，等玩家自己点。
            // 一次翻了两张以上：收成一屏汇总再等关闭（A-40），前面几张的结果不会只闪 1.4 秒就没了。
            if (CountRecords(_pending) > 1) ShowSummary();
            else Finish();
        }

        private static int CountRecords(List<PetNestExpeditionRecord> records)
        {
            int count = 0;
            for (int i = 0; records != null && i < records.Count; i++) if (records[i] != null) count++;
            return count;
        }

        /// <summary>与孵化演出同样使用暂停感知的表现时间，暂停不能消耗待翻卡片。</summary>
        private static IEnumerator WaitForPresentation(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                yield return null;
                if (!BossRushUI.IsGamePaused()) elapsed += Time.unscaledDeltaTime;
            }
        }

        /// <summary>翻牌：前半程宽度 1→0，换成正面，后半程 0→1。SmoothStep、unscaled、暂停时不推进。</summary>
        private IEnumerator Flip(PetNestExpeditionRecord record)
        {
            float half = CardFlipSeconds * 0.5f;
            float elapsed = 0f;
            while (elapsed < half)
            {
                yield return null;
                if (!BossRushUI.IsGamePaused()) elapsed += Time.unscaledDeltaTime;
                SetCardWidthScale(1f - BossRushUI.SmoothStep(elapsed / half));
            }
            ShowFront(record);
            elapsed = 0f;
            while (elapsed < half)
            {
                yield return null;
                if (!BossRushUI.IsGamePaused()) elapsed += Time.unscaledDeltaTime;
                SetCardWidthScale(BossRushUI.SmoothStep(elapsed / half));
            }
            SetCardWidthScale(1f);
        }

        private void SetCardWidthScale(float x)
        {
            if (_card == null) return;
            float width = Mathf.Clamp01(x);
            _card.transform.localScale = new Vector3(width, Mathf.Lerp(FlipMinHeightScale, 1f, width), 1f);
        }

        /// <summary>
        /// 按结果配官方音效（审查 A-6）：带回了东西 = 卖出到账音，别的 = 弹出音。
        /// 事件不存在或音频未就绪时静默跳过。
        /// </summary>
        private static void PlayOutcomeSound(PetNestExpeditionRecord record)
        {
            if (record == null) return;
            bool loot = record.outcomeCash > 0 || (record.outcomeLootTypeIds != null && record.outcomeLootTypeIds.Count > 0);
            IntegrationUIFeedback.PlaySound(loot ? IntegrationUIFeedback.SoundSell : IntegrationUIFeedback.SoundPop);
        }

        private void ShowBack(PetNestExpeditionRecord record)
        {
            if (_card == null) return;
            _backFace.SetActive(true);
            _frontFace.SetActive(false);
            if (_cardStroke != null) _cardStroke.color = BossRushUIColors.Stroke;
            Color tier = TierColor(record.riskTier);
            SetText(_backTitle, PetNestLocalization.DescribeDestination(record.destinationId));
            SetText(_backTier, PetNestLocalization.DescribeTrip(record.riskTier));
            if (_backTier != null) _backTier.color = tier;
            if (_backBar != null) _backBar.color = tier;
            SetCardWidthScale(1f);
        }

        /// <summary>正面：崽的立绘（取不到就不画）+ 装饰名 + 结果字与结果色条。</summary>
        private void ShowFront(PetNestExpeditionRecord record)
        {
            _backFace.SetActive(false);
            for (int i = _frontFace.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_frontFace.transform.GetChild(i).gameObject);
            }
            _frontFace.SetActive(true);

            Color outcome = OutcomeColor(record);
            float textLeft = 24f;
            Sprite portrait = PetNestUIPages.ResolveLineagePortrait(record.petLineageKey);
            if (portrait != null)
            {
                PetNestUI.CreateIconFrame(_frontFace.transform, "Portrait", portrait,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 6f),
                    PortraitSize, record.petShiny ? BossRushUIColors.RarityLegendary : BossRushUIColors.Stroke, false);
                textLeft = 20f + PortraitSize + 16f;
            }

            float textWidth = CardSize.x - textLeft - 20f;
            // 名字写在结果印下缘以下（印章占卡片右上约 56 见方、斜 9°）：整行都能用，长名字不缩略也不压印
            TextMeshProUGUI name = ZombieModeUIHelper.CreateText(
                "FrontName", _frontFace.transform, BuildCardTitle(record), 24f,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(textLeft + textWidth * 0.5f, 13f), new Vector2(textWidth, 40f),
                TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            name.fontStyle = FontStyles.Bold;
            name.enableWordWrapping = false;
            name.enableAutoSizing = true;
            name.fontSizeMin = 16f;
            name.fontSizeMax = 24f;
            name.overflowMode = TextOverflowModes.Ellipsis;
            BossRushUI.ApplyGameFont(name);

            TextMeshProUGUI result = ZombieModeUIHelper.CreateText(
                "FrontOutcome", _frontFace.transform, DescribeOutcome(record), 20f,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(textLeft + textWidth * 0.5f, -24f), new Vector2(textWidth, 32f),
                TextAlignmentOptions.Left, outcome);
            BossRushUI.ApplyGameFont(result);

            Image bar = CreateBar(_frontFace.transform, "OutcomeBar");
            bar.color = outcome;
            string frontSealText = record.outcomeDead ? L10n.T("走散", "ASTRAY") : L10n.T("归巢", "HOME");
            Color frontSealColor = record.outcomeDead ? BossRushInkParchmentColors.Bronze : BossRushInkColors.Cinnabar;
            RectTransform cardRect = _card != null ? _card.GetComponent<RectTransform>() : null;
            BossRushInkWidgets.CreateSealBadge(
                _frontFace.transform, frontSealText, 56f, frontSealColor,
                new Vector2(CardSize.x * 0.5f - 38f, CardSize.y * 0.5f - 36f), -9f,
                true, cardRect, 0.04f);
            if (_card != null && _card.transform.parent != null)
            {
                BossRushInkSkin.SpawnRing(_card.transform.parent, new Vector2(0f, CardCenterY), 150f, outcome, 0.55f, 2.25f, 0.45f);
            }
            if (_cardStroke != null) _cardStroke.color = BossRushUIColors.Stroke;
        }

        private static Color TierColor(int riskTier)
        {
            return riskTier == (int)PetNestTripTier.Long ? BossRushUIColors.RarityLegendary : BossRushUIColors.Accent;
        }

        private static Color OutcomeColor(PetNestExpeditionRecord record)
        {
            return record.outcomeDead ? BossRushUIColors.WarningText : BossRushUIColors.SuccessText;
        }

        private static string BuildCardTitle(PetNestExpeditionRecord record)
        {
            // 装饰名：旧版走散的崽已经不在巢里，颜色取记录里固化的那份
            return PetNestExpeditionService.DescribeDecoratedPetName(record);
        }

        /// <summary>
        /// 结果字；颜色由正面的结果字控件承担，这里只给文案。
        /// </summary>
        private static string DescribeOutcome(PetNestExpeditionRecord record)
        {
            if (record.outcomeDead) return L10n.T("路上走散了，去图鉴里接它回家", "Got lost on the way. Bring it home from Bloodlines");
            return L10n.T("平安归来", "Returned safely");
        }

        private static string BuildCardDetail(PetNestExpeditionRecord record)
        {
            string text = PetNestLocalization.DescribeDestination(record.destinationId)
                + " · " + PetNestLocalization.DescribeTrip(record.riskTier);

            if (record.outcomeCash > 0L)
            {
                text += "\n" + L10n.T("现金", "Cash") + " +" + record.outcomeCash;
            }
            return text;
        }

        private void ClearLoot()
        {
            if (_lootRow == null) return;
            for (int i = _lootRow.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_lootRow.transform.GetChild(i).gameObject);
            }
        }

        /// <summary>
        /// 战利品：最多 MaxLootNamesShown 格「物品图标 + 名字 ×N」，其余并成「+N」（UA-10 / UA-13）。
        /// 图标取不到的格只写名字；名字也查不到（资源未就绪）时整行回落成「战利品 ×件数」，绝不空着。
        /// </summary>
        private void BuildLoot(PetNestExpeditionRecord record)
        {
            ClearLoot();
            if (_lootRow == null || record.outcomeLootTypeIds == null || record.outcomeLootTypeIds.Count == 0) return;

            int shown = 0;
            int hidden = 0;
            for (int i = 0; i < record.outcomeLootTypeIds.Count; i++)
            {
                if (shown >= MaxLootNamesShown)
                {
                    hidden++;
                    continue;
                }
                int typeId = record.outcomeLootTypeIds[i];
                int count = i < record.outcomeLootCounts.Count ? record.outcomeLootCounts[i] : 1;
                string name = ResolveItemName(typeId);
                if (string.IsNullOrEmpty(name)) continue;
                CreateLootTile(typeId, count > 1 ? name + " ×" + count : name);
                shown++;
            }

            if (shown == 0)
            {
                CreateLootCaption(L10n.T("战利品", "Loot") + " ×" + record.outcomeLootTypeIds.Count);
                return;
            }
            if (hidden > 0) CreateLootCaption("+" + hidden);
        }

        private void CreateLootTile(int typeId, string caption)
        {
            GameObject tile = ZombieModeUIHelper.CreateRect(
                "LootTile", _lootRow.transform, new Vector2(0.5f, 0.5f), new Vector2(LootTileWidth, LootIconSize + 28f));
            Sprite icon = PetNestUIPages.ResolveItemIcon(typeId);
            if (icon != null)
            {
                PetNestUI.CreateIconFrame(tile.transform, "Icon", icon,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero,
                    LootIconSize, BossRushUIColors.Stroke, false);
            }
            TextMeshProUGUI label = ZombieModeUIHelper.CreateText(
                "Caption", tile.transform, caption, 14f,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 13f), new Vector2(0f, 26f),
                TextAlignmentOptions.Center, BossRushUIColors.TextPrimary);
            BossRushUI.ApplyGameFont(label);
        }

        private void CreateLootCaption(string text)
        {
            TextMeshProUGUI label = ZombieModeUIHelper.CreateText(
                "LootMore", _lootRow.transform, text, 16f,
                Vector2.zero, new Vector2(120f, LootIconSize + 28f),
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            BossRushUI.ApplyGameFont(label);
        }

        /// <summary>单件战利品的显示名。查不到返回 null 由调用方回落。</summary>
        private static string ResolveItemName(int typeId)
        {
            if (typeId == RelicEggConfig.TYPE_ID) return RelicEggConfig.GetDisplayName();
            try
            {
                ItemStatsSystem.Item prefab = ItemStatsSystem.ItemAssetsCollection.GetPrefab(typeId);
                string name = prefab != null ? prefab.DisplayName : null;
                return string.IsNullOrEmpty(name) ? null : name;
            }
            catch (Exception)
            {
                // 物品表未就绪：交由调用方回落成件数
                return null;
            }
        }

        private static void SetText(TextMeshProUGUI target, string value)
        {
            if (target != null) target.text = value;
        }

        /// <summary>静态缓存重置（Mod 卸载 / 宿主重建）。</summary>
        internal static void ResetStaticCaches()
        {
            Stop();
        }
    }
}
