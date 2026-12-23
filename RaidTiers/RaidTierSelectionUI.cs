// ============================================================================
// RaidTierSelectionUI.cs - 正常出击地图的险境印章角标与选图暗墨命令条
// ============================================================================
// 入口规则：
//   - 官方选图 MapSelectionView：仅当不是 BossRush / 丧尸借用选图时生效。
//     各条目右上角显示「险境 N」水墨印标（0 档不打扰，XII 冒炼狱余烬）。
//     点中地图后，在官方「即将前往」横幅正上方展示「0–XII 十三级直选命令条 + 展卷详览入口」，
//     按深底浅字 Token（BossRushHudColors）渲染，不遮横幅、地图名与「出发！」「取消」。
//   - 自研三图（天空岛、潮闸镇、末班编组站）及「展卷详览」按钮统一唤起
//     RaidTierWritModal.cs 中的「险境令 · Peril Writ」双栏水墨模态框。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.UI;
using Duckov.UI.Animations;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BossRush
{
    internal static class RaidTierSelectionUI
    {
        private sealed class EntryBadgeRef
        {
            internal GameObject Root;
            internal Image Background;
            internal Image SealBg;
            internal TextMeshProUGUI SealGlyph;
            internal TextMeshProUGUI Label;
            internal RaidTierHellfireUiFx Hellfire;
        }

        private sealed class RungButtonRef
        {
            internal int Tier;
            internal Button Button;
            internal Image Background;
            internal TextMeshProUGUI Label;
            internal Image ClearedUnderline;
        }

        private static readonly FieldInfo ConfirmGroupField =
            AccessTools.Field(typeof(MapSelectionView), "confirmIndicatorFadeGroup");

        // 尺寸都是画布单位。官方 GameplayUICanvas 参考分辨率 2560×1440、按宽缩放，1080p 下 1 单位 = 0.75 像素，
        // 16:10 只是画布更高（1600）。官方确认区（2026-12-16 隔离副本实测）以中心为原点：绿色横幅上下各 167，
        // 辉光到约 ±199；「出发！」挂在横幅下沿，到约 -245；「取消」在横幅左上角外侧（x 约 -1250 ~ -1000）。
        // 命令条放在横幅正上方：先定险境，再看「即将前往」，最后点「出发！」，三者互不遮挡。
        private const float ConfirmPanelWidth = 1040f;
        private const float ConfirmPanelHeight = 256f;
        private const float ConfirmPanelBottomY = 240f;
        private const float ConfirmPanelTopMargin = 24f;
        private const float ConfirmPanelMinScale = 0.6f;
        private const float BadgeWidth = 176f;
        private const float BadgeHeight = 38f;

        private static readonly Dictionary<MapSelectionEntry, EntryBadgeRef> entryBadges =
            new Dictionary<MapSelectionEntry, EntryBadgeRef>();

        private static GameObject confirmStepperRoot;
        private static Image confirmPanelBg;
        private static Image confirmTopStroke;
        private static Image confirmSealBg;
        private static TextMeshProUGUI confirmSealGlyph;
        private static TextMeshProUGUI confirmTierLabel;
        private static TextMeshProUGUI confirmBestLabel;
        private static Button confirmWritBtn;
        private static Button confirmPrevBtn;
        private static Button confirmNextBtn;
        private static readonly RungButtonRef[] confirmRungs = new RungButtonRef[RaidTierConfig.MaxTier + 1];
        private static TextMeshProUGUI confirmRiskLabel;
        private static TextMeshProUGUI confirmBountyLabel;
        private static TextMeshProUGUI confirmEdictLabel;
        private static RaidTierHellfireUiFx confirmHellfire;

        private static string activeConfirmMapId;
        private static MapSelectionEntry activeConfirmEntry;
        private static float nextBellSfxTime = -10f;

        internal static void ShowModal(string mapId, string title, Action onConfirm)
        {
            RaidTierModalDialog.Show(mapId, title, onConfirm);
        }

        internal static void ResetStaticCaches()
        {
            RaidTierModalDialog.Close();
            CleanupOfficialSelectionUi();
        }

        internal static bool IsNormalRaidMapSelection()
        {
            if (BossRushMapSelectionHelper.IsBossRushSelectionActive()) return false;
            if (ZombieModeMapSelectionHelper.IsZombieSelectionActive()) return false;
            return true;
        }

        internal static void OnMapSelectionOpen(MapSelectionView view)
        {
            if (view == null) return;
            if (!IsNormalRaidMapSelection())
            {
                CleanupOfficialSelectionUi();
                return;
            }

            try
            {
                MapSelectionEntry[] entries = view.GetComponentsInChildren<MapSelectionEntry>(true);
                for (int i = 0; i < entries.Length; i++)
                {
                    MapSelectionEntry entry = entries[i];
                    if (entry == null || entry.gameObject == null) continue;
                    if (entry.GetComponent<BossRushMapEntryClickHandler>() != null ||
                        entry.GetComponent<ZombieModeMapEntryClickHandler>() != null)
                    {
                        continue;
                    }
                    if (!RaidTierConfig.IsSupportedMapId(entry.SceneID)) continue;
                    RefreshEntryBadge(entry);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 地图角标挂载失败: " + e.Message);
            }
        }

        internal static void OnMapEntryClicked(MapSelectionView view, MapSelectionEntry entry)
        {
            if (view == null || entry == null) return;
            if (!IsNormalRaidMapSelection())
            {
                HideConfirmStepper();
                return;
            }
            if (entry.GetComponent<BossRushMapEntryClickHandler>() != null ||
                entry.GetComponent<ZombieModeMapEntryClickHandler>() != null ||
                !RaidTierConfig.IsSupportedMapId(entry.SceneID))
            {
                HideConfirmStepper();
                return;
            }

            try
            {
                FadeGroup confirmGroup = ConfirmGroupField != null
                    ? ConfirmGroupField.GetValue(view) as FadeGroup
                    : null;
                if (confirmGroup == null) return;

                activeConfirmMapId = entry.SceneID;
                activeConfirmEntry = entry;
                EnsureConfirmStepper(confirmGroup.transform);
                FitConfirmStepper(confirmGroup.transform as RectTransform);
                RefreshConfirmStepper();
                if (confirmStepperRoot != null) confirmStepperRoot.SetActive(true);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 确认区险境命令条挂载失败: " + e.Message);
            }
        }

        internal static void OnMapSelectionClose()
        {
            RaidTierModalDialog.Close();
            CleanupOfficialSelectionUi();
        }

        private static void RefreshEntryBadge(MapSelectionEntry entry)
        {
            string mapId = entry.SceneID;
            int tier = RaidTierPersistenceService.GetSelectedTier(mapId);

            EntryBadgeRef badge;
            if (!entryBadges.TryGetValue(entry, out badge) || badge == null || badge.Root == null)
            {
                GameObject tag = new GameObject("RaidTier_Badge", typeof(RectTransform), typeof(Image));
                tag.transform.SetParent(entry.transform, false);
                RectTransform rt = tag.GetComponent<RectTransform>();
                // 条目 500×160：官方地图名在左上（英文「Farm Town (South)」右沿到约 309），
                // 右下是「需要：」花费（J-Lab 的钱加钥匙卡宽到约 308，左下也放不宽）。
                // 印标留在右上角，宽 176 正好不压最长的英文地图名。
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-8f, -8f);
                rt.sizeDelta = new Vector2(BadgeWidth, BadgeHeight);

                Image bg = tag.GetComponent<Image>();
                bg.sprite = BossRushInkSkin.GetSurfaceSprite();
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 2.4f;
                bg.raycastTarget = false;
                BossRushInkSkin.AddInkFrame(bg, BossRushHudColors.Accent, 2.4f);

                // 印章 26、字 20（1080p 约 15 像素）。最长的「险境 Ⅻ · 炼狱」缩到约 18，
                // 英文「Tier Ⅻ · Inferno」缩到约 14.5，下限 12 留余量，不出省略号。
                RectTransform sealRect = BossRushInkWidgets.CreateSealBadge(
                    tag.transform, "象", 26f, BossRushHudColors.AccentFill, new Vector2(-BadgeWidth * 0.5f + 19f, 0f), -6f, false);
                Image sealBg = sealRect != null ? sealRect.GetComponent<Image>() : null;
                TextMeshProUGUI sealGlyph = sealRect != null ? sealRect.GetComponentInChildren<TextMeshProUGUI>(true) : null;

                TextMeshProUGUI label = ZombieModeUIHelper.CreateText(
                    "Text", tag.transform, string.Empty, 20f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(BadgeWidth - 40f, 34f),
                    TextAlignmentOptions.Center, BossRushHudColors.TextPrimary);
                label.margin = new Vector4(2f, 2f, 2f, 2f);
                label.fontStyle = FontStyles.Bold;
                label.enableWordWrapping = false;
                label.enableAutoSizing = true;
                label.fontSizeMin = 12f;
                label.fontSizeMax = 20f;
                label.overflowMode = TextOverflowModes.Ellipsis;
                BossRushUI.ApplyGameFont(label);

                badge = new EntryBadgeRef
                {
                    Root = tag,
                    Background = bg,
                    SealBg = sealBg,
                    SealGlyph = sealGlyph,
                    Label = label,
                    Hellfire = RaidTierHellfireUiFx.Ensure(tag.transform, BadgeWidth, BadgeHeight)
                };
                entryBadges[entry] = badge;
            }

            if (tier <= 0)
            {
                if (badge.Hellfire != null) badge.Hellfire.SetActive(false);
                badge.Root.SetActive(false);
                return;
            }

            bool tier12 = tier >= RaidTierConfig.MaxTier;
            bool highPeril = tier >= 10;
            badge.Root.SetActive(true);
            badge.Label.text = RaidTierConfig.FormatTierBadge(tier);
            badge.Label.color = tier12
                ? BossRushHudColors.DangerText
                : (highPeril ? BossRushHudColors.WarningText : BossRushHudColors.TextPrimary);
            badge.Background.color = tier12
                ? new Color(0.24f, 0.055f, 0.048f, 0.94f)
                : BossRushHudColors.Surface;
            BossRushInkSkin.SetFrameColor(badge.Background, highPeril ? BossRushHudColors.Danger : BossRushHudColors.Accent);

            if (badge.SealGlyph != null) badge.SealGlyph.text = RaidTierConfig.EdictSealGlyph(tier);
            if (badge.SealBg != null)
            {
                badge.SealBg.color = highPeril ? BossRushHudColors.AccentFill : BossRushHudColors.Warning;
            }
            if (badge.Hellfire != null) badge.Hellfire.SetActive(tier12);
        }

        private static void EnsureConfirmStepper(Transform parent)
        {
            if (confirmStepperRoot != null)
            {
                if (confirmStepperRoot.transform.parent != parent)
                {
                    confirmStepperRoot.transform.SetParent(parent, false);
                }
                return;
            }

            const float width = ConfirmPanelWidth;
            const float height = ConfirmPanelHeight;
            const float halfW = width * 0.5f;
            const float halfH = height * 0.5f;
            // 行中心（画布单位，面板中心为原点）：标题行、档位行、分隔线、风险收益行、律令行。
            const float row1Y = halfH - 39f;
            const float row2Y = halfH - 103f;
            const float dividerY = halfH - 142f;
            const float row3Y = halfH - 174f;
            const float row4Y = halfH - 220f;

            confirmStepperRoot = new GameObject("RaidTier_ConfirmStepper", typeof(RectTransform), typeof(Image));
            confirmStepperRoot.transform.SetParent(parent, false);
            RectTransform rt = confirmStepperRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, ConfirmPanelBottomY + halfH);
            rt.sizeDelta = new Vector2(width, height);

            confirmPanelBg = confirmStepperRoot.GetComponent<Image>();
            confirmPanelBg.sprite = BossRushInkSkin.GetSurfaceSprite();
            confirmPanelBg.type = Image.Type.Sliced;
            confirmPanelBg.pixelsPerUnitMultiplier = 1.6f;
            confirmPanelBg.color = BossRushHudColors.Surface;

            GameObject fiberObj = ZombieModeUIHelper.CreateRect(
                "Fiber", confirmStepperRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform fiberRt = fiberObj.GetComponent<RectTransform>();
            fiberRt.offsetMin = new Vector2(6f, 6f);
            fiberRt.offsetMax = new Vector2(-6f, -6f);
            Image fiberImg = fiberObj.AddComponent<Image>();
            fiberImg.sprite = BossRushInkSkin.GetFiberSprite();
            fiberImg.type = Image.Type.Tiled;
            fiberImg.color = new Color(1f, 0.96f, 0.88f, 0.045f);
            fiberImg.raycastTarget = false;

            BossRushInkSkin.AddInkFrame(confirmPanelBg, BossRushHudColors.Stroke, 1.6f);
            confirmHellfire = RaidTierHellfireUiFx.Ensure(confirmStepperRoot.transform, width, height);

            confirmTopStroke = BossRushInkSkin.CreateBrushStroke(
                confirmStepperRoot.transform, "TopAccent", new Vector2(width - 40f, 4f), new Vector2(0f, halfH - 6f), BossRushHudColors.Accent)
                .GetComponent<Image>();

            // Row 1: 印记 + 标题 + 破境记录 + 展卷详览按钮
            // 字号按 1080p 约 0.75 倍换算：标题 30（22 像素）、小字 22（16 像素）；单行框高 ≥ 字号×1.45+4。
            RectTransform sealRect = BossRushInkWidgets.CreateSealBadge(
                confirmStepperRoot.transform, "安", 40f, BossRushHudColors.AccentFill, new Vector2(-halfW + 40f, row1Y), -6f, false);
            if (sealRect != null)
            {
                confirmSealBg = sealRect.GetComponent<Image>();
                confirmSealGlyph = sealRect.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            confirmTierLabel = ZombieModeUIHelper.CreateText(
                "StepTitle", confirmStepperRoot.transform, string.Empty, 30f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-halfW + 322f, row1Y), new Vector2(500f, 50f),
                TextAlignmentOptions.MidlineLeft, BossRushHudColors.TextPrimary);
            confirmTierLabel.fontStyle = FontStyles.Bold;
            confirmTierLabel.enableWordWrapping = false;
            confirmTierLabel.enableAutoSizing = true;
            confirmTierLabel.fontSizeMin = 22f;
            confirmTierLabel.fontSizeMax = 30f;
            confirmTierLabel.overflowMode = TextOverflowModes.Ellipsis;
            BossRushUI.ApplyGameFont(confirmTierLabel);

            confirmBestLabel = ZombieModeUIHelper.CreateText(
                "StepBest", confirmStepperRoot.transform, string.Empty, 22f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(halfW - 276f, row1Y), new Vector2(180f, 38f),
                TextAlignmentOptions.MidlineRight, BossRushHudColors.TextSecondary);
            confirmBestLabel.enableWordWrapping = false;
            confirmBestLabel.fontSizeMin = 16f;
            BossRushUI.ApplyGameFont(confirmBestLabel);

            confirmWritBtn = CreateDarkHudButton(
                "OpenWritBtn", confirmStepperRoot.transform, L10n.T("展卷详览", "Full Writ"),
                new Vector2(halfW - 96f, row1Y), new Vector2(152f, 46f),
                BossRushHudColors.ButtonSurface, BossRushHudColors.Accent, BossRushHudColors.TextPrimary, 22f,
                OpenFullWritModal);

            // Row 2: 0..XII 十三级直选轨，档位 60×50、箭头 50×50（原 34×30 / 32×30，命中区只增不减）
            confirmPrevBtn = CreateDarkHudButton(
                "StepPrev", confirmStepperRoot.transform, "←",
                new Vector2(-halfW + 45f, row2Y), new Vector2(50f, 50f),
                BossRushHudColors.SurfaceRaised, BossRushHudColors.Stroke, BossRushHudColors.TextPrimary, 26f,
                delegate { StepConfirmTier(-1); });

            const float rungWidth = 60f;
            const float rungHeight = 50f;
            const float rungGap = 7f;
            float firstCenter = -6f * (rungWidth + rungGap);
            for (int i = 0; i <= RaidTierConfig.MaxTier; i++)
            {
                int tierIndex = i;
                float x = firstCenter + i * (rungWidth + rungGap);
                Button btn = CreateDarkHudButton(
                    "Rung_" + i, confirmStepperRoot.transform, RaidTierConfig.Roman(i),
                    new Vector2(x, row2Y), new Vector2(rungWidth, rungHeight),
                    BossRushHudColors.SurfaceRaised, BossRushHudColors.Stroke, BossRushHudColors.TextSecondary, 24f,
                    delegate { SetConfirmTier(tierIndex); });

                GameObject dotObj = ZombieModeUIHelper.CreateRect(
                    "ClearedLine", btn.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(30f, 3.5f), new Vector2(0.5f, 0.5f));
                dotObj.AddComponent<LayoutElement>().ignoreLayout = true;
                Image dotImg = dotObj.AddComponent<Image>();
                dotImg.sprite = BossRushUI.GetSolidSprite();
                dotImg.color = BossRushHudColors.Accent;
                dotImg.raycastTarget = false;

                confirmRungs[i] = new RungButtonRef
                {
                    Tier = i,
                    Button = btn,
                    Background = btn.targetGraphic as Image,
                    Label = btn.GetComponentInChildren<TextMeshProUGUI>(true),
                    ClearedUnderline = dotImg
                };
            }

            confirmNextBtn = CreateDarkHudButton(
                "StepNext", confirmStepperRoot.transform, "→",
                new Vector2(halfW - 45f, row2Y), new Vector2(50f, 50f),
                BossRushHudColors.SurfaceRaised, BossRushHudColors.Stroke, BossRushHudColors.TextPrimary, 26f,
                delegate { StepConfirmTier(1); });

            // 中部淡线分隔
            BossRushInkSkin.CreateBrushStroke(
                confirmStepperRoot.transform, "MidDivider", new Vector2(width - 40f, 3f), new Vector2(0f, dividerY), BossRushHudColors.Divider);

            // Row 3: 风险 vs 收益左右对照
            confirmRiskLabel = ZombieModeUIHelper.CreateText(
                "StepRisk", confirmStepperRoot.transform, string.Empty, 23f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-halfW + 265f, row3Y), new Vector2(490f, 40f),
                TextAlignmentOptions.MidlineLeft, BossRushHudColors.WarningText);
            confirmRiskLabel.enableWordWrapping = false;
            confirmRiskLabel.enableAutoSizing = true;
            confirmRiskLabel.fontSizeMin = 18f;
            confirmRiskLabel.fontSizeMax = 23f;
            BossRushUI.ApplyGameFont(confirmRiskLabel);

            confirmBountyLabel = ZombieModeUIHelper.CreateText(
                "StepBounty", confirmStepperRoot.transform, string.Empty, 23f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(halfW - 265f, row3Y), new Vector2(490f, 40f),
                TextAlignmentOptions.MidlineRight, BossRushHudColors.SuccessText);
            confirmBountyLabel.enableWordWrapping = false;
            confirmBountyLabel.enableAutoSizing = true;
            confirmBountyLabel.fontSizeMin = 18f;
            confirmBountyLabel.fontSizeMax = 23f;
            BossRushUI.ApplyGameFont(confirmBountyLabel);

            // Row 4: 当前最高一条律令说明（最长一条中文约 32 字，单行放得下）
            confirmEdictLabel = ZombieModeUIHelper.CreateText(
                "StepEdict", confirmStepperRoot.transform, string.Empty, 22f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, row4Y), new Vector2(width - 40f, 40f),
                TextAlignmentOptions.Center, BossRushHudColors.TextPrimary);
            confirmEdictLabel.enableWordWrapping = false;
            confirmEdictLabel.fontSizeMin = 17f;
            BossRushUI.ApplyGameFont(confirmEdictLabel);
        }

        /// <summary>
        /// 命令条下沿贴在横幅辉光上方。超宽屏（画布矮于约 1040）上方放不下时整体等比缩小，
        /// 最低 0.6 倍，仍不压横幅。
        /// </summary>
        private static void FitConfirmStepper(RectTransform parent)
        {
            if (confirmStepperRoot == null) return;
            RectTransform rt = confirmStepperRoot.GetComponent<RectTransform>();
            float scale = 1f;
            if (parent != null)
            {
                float room = parent.rect.height * 0.5f - ConfirmPanelTopMargin - ConfirmPanelBottomY;
                if (room < ConfirmPanelHeight)
                {
                    scale = Mathf.Clamp(room / ConfirmPanelHeight, ConfirmPanelMinScale, 1f);
                }
            }
            rt.localScale = new Vector3(scale, scale, 1f);
            rt.anchoredPosition = new Vector2(0f, ConfirmPanelBottomY + ConfirmPanelHeight * scale * 0.5f);
        }

        private static Button CreateDarkHudButton(
            string name,
            Transform parent,
            string text,
            Vector2 position,
            Vector2 size,
            Color baseColor,
            Color frameColor,
            Color textColor,
            float fontSize,
            UnityAction onClick)
        {
            Button btn = ZombieModeUIHelper.CreateButton(
                name, parent, text,
                new Vector2(0.5f, 0.5f), position, size,
                baseColor, fontSize, new Vector2(size.x - 6f, size.y - 4f),
                onClick, true);
            Image bg = btn.targetGraphic as Image;
            if (bg != null)
            {
                bg.sprite = BossRushInkSkin.GetPaperSprite();
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 2.4f;
                BossRushInkSkin.AddInkFrame(bg, frameColor, 2.4f);
            }
            ZombieModeUIHelper.SetButtonBaseColor(btn, baseColor);
            TextMeshProUGUI label = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = textColor;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Ellipsis;
                BossRushUI.ApplyGameFont(label);
            }
            return btn;
        }

        private static void OpenFullWritModal()
        {
            if (string.IsNullOrEmpty(activeConfirmMapId)) return;
            string mapTitle = RaidTierConfig.GetMapDisplayName(activeConfirmMapId);
            RaidTierModalDialog.Show(activeConfirmMapId, mapTitle, null, true, RefreshAfterModalApplied);
        }

        private static void RefreshAfterModalApplied()
        {
            RefreshConfirmStepper();
            if (activeConfirmEntry != null) RefreshEntryBadge(activeConfirmEntry);
        }

        private static void StepConfirmTier(int delta)
        {
            if (string.IsNullOrEmpty(activeConfirmMapId)) return;
            int current = RaidTierPersistenceService.GetSelectedTier(activeConfirmMapId);
            SetConfirmTier(current + delta);
        }

        private static void SetConfirmTier(int rawTier)
        {
            if (string.IsNullOrEmpty(activeConfirmMapId)) return;
            int next = RaidTierConfig.ClampTier(rawTier);
            int current = RaidTierPersistenceService.GetSelectedTier(activeConfirmMapId);
            if (next == current) return;

            RaidTierPersistenceService.SetSelectedTier(activeConfirmMapId, next);
            if (next >= RaidTierConfig.MaxTier)
            {
                if (Time.unscaledTime >= nextBellSfxTime)
                {
                    nextBellSfxTime = Time.unscaledTime + 2.5f;
                    BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxTempleBell);
                }
            }
            else if (next == 0)
            {
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxBrushSweep);
            }
            else
            {
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxChimeStone);
            }

            RefreshConfirmStepper();
            if (activeConfirmEntry != null) RefreshEntryBadge(activeConfirmEntry);
        }

        private static void RefreshConfirmStepper()
        {
            if (string.IsNullOrEmpty(activeConfirmMapId) || confirmStepperRoot == null) return;
            int tier = RaidTierPersistenceService.GetSelectedTier(activeConfirmMapId);
            int highest = RaidTierPersistenceService.GetHighestTier(activeConfirmMapId);
            bool tier12 = tier >= RaidTierConfig.MaxTier;
            bool highPeril = tier >= 10;

            if (confirmPanelBg != null)
            {
                confirmPanelBg.color = tier12
                    ? new Color(0.17f, 0.055f, 0.050f, 0.95f)
                    : BossRushHudColors.Surface;
                BossRushInkSkin.SetFrameColor(confirmPanelBg, highPeril ? BossRushHudColors.Danger : BossRushHudColors.Stroke);
            }
            if (confirmTopStroke != null)
            {
                confirmTopStroke.color = highPeril ? BossRushHudColors.Danger : BossRushHudColors.Accent;
            }
            if (confirmSealGlyph != null) confirmSealGlyph.text = RaidTierConfig.EdictSealGlyph(tier);
            if (confirmSealBg != null)
            {
                confirmSealBg.color = tier <= 0
                    ? BossRushHudColors.SurfaceSelected
                    : (highPeril ? BossRushHudColors.AccentFill : BossRushHudColors.Warning);
            }

            if (confirmTierLabel != null)
            {
                confirmTierLabel.text = tier <= 0
                    ? L10n.T("无险境 (0) · 常规出击", "No Peril (0) · Standard Raid")
                    : (RaidTierConfig.FormatShortStepTitle(tier) + " · " + RaidTierConfig.EdictShortName(tier));
                confirmTierLabel.color = tier <= 0
                    ? BossRushHudColors.TextPrimary
                    : (tier12 ? BossRushHudColors.DangerText : BossRushHudColors.Accent);
            }

            if (confirmBestLabel != null)
            {
                confirmBestLabel.text = highest > 0
                    ? string.Format(L10n.T("最高破境: {0}", "Cleared: {0}"), RaidTierConfig.Roman(highest))
                    : L10n.T("未破境", "Unclear");
            }

            for (int i = 0; i < confirmRungs.Length; i++)
            {
                RungButtonRef rung = confirmRungs[i];
                if (rung == null || rung.Button == null) continue;
                bool isSelected = i == tier;
                bool isCarried = i > 0 && i < tier;
                bool isCleared = i > 0 && i <= highest;
                bool isApex = i >= RaidTierConfig.MaxTier;

                Color bgCol;
                Color frameCol;
                Color labelCol;
                if (isSelected)
                {
                    bgCol = BossRushHudColors.AccentFill;
                    frameCol = isApex ? BossRushHudColors.Danger : BossRushHudColors.Accent;
                    labelCol = BossRushHudColors.TextPrimary;
                }
                else if (isCarried)
                {
                    bgCol = BossRushHudColors.SurfaceSelected;
                    frameCol = new Color(BossRushHudColors.Accent.r, BossRushHudColors.Accent.g, BossRushHudColors.Accent.b, 0.55f);
                    labelCol = BossRushHudColors.Accent;
                }
                else
                {
                    bgCol = BossRushHudColors.SurfaceRaised;
                    frameCol = BossRushHudColors.Stroke;
                    labelCol = BossRushHudColors.TextSecondary;
                }

                ZombieModeUIHelper.SetButtonBaseColor(rung.Button, bgCol);
                if (rung.Background != null) BossRushInkSkin.SetFrameColor(rung.Background, frameCol);
                if (rung.Label != null)
                {
                    rung.Label.color = labelCol;
                    rung.Label.fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
                }
                if (rung.ClearedUnderline != null)
                {
                    rung.ClearedUnderline.enabled = isCleared;
                    rung.ClearedUnderline.color = isSelected ? BossRushHudColors.TextPrimary : BossRushHudColors.Accent;
                }
            }

            if (confirmRiskLabel != null)
            {
                if (tier <= 0)
                {
                    confirmRiskLabel.text = L10n.T("敌人倍率：小兵×1 · 首领×1 · 敌伤+0%", "Enemy: Grunt×1 · Boss×1 · Dmg+0%");
                    confirmRiskLabel.color = BossRushHudColors.TextSecondary;
                }
                else
                {
                    confirmRiskLabel.text = string.Format(
                        L10n.T("小兵×{0:0.#} · 首领×{1:0.#} · 敌伤+{2}%", "Grunts×{0:0.#} · Boss×{1:0.#} · Dmg+{2}%"),
                        RaidTierConfig.GruntHealthMultiplier(tier),
                        RaidTierConfig.BossHealthMultiplier(tier),
                        Mathf.RoundToInt((RaidTierConfig.EnemyDamageMultiplier(tier) - 1f) * 100f));
                    confirmRiskLabel.color = highPeril ? BossRushHudColors.DangerText : BossRushHudColors.WarningText;
                }
            }

            if (confirmBountyLabel != null)
            {
                int floor = RaidTierConfig.QualityFloorBonus(tier);
                string qPart = floor > 0
                    ? string.Format(L10n.T(" · 品质+{0}", " · Min Q+{0}"), floor)
                    : string.Empty;
                confirmBountyLabel.text = string.Format(
                    L10n.T("额外掉率+{0}%{1}", "Bonus Loot+{0}%{1}"),
                    Mathf.RoundToInt(RaidTierConfig.LootBonusRate(tier) * 100f),
                    qPart);
                confirmBountyLabel.color = tier > 0 ? BossRushHudColors.SuccessText : BossRushHudColors.TextSecondary;
            }

            if (confirmEdictLabel != null)
            {
                confirmEdictLabel.text = RaidTierConfig.EdictHeadline(tier);
                confirmEdictLabel.color = tier12 ? BossRushHudColors.DangerText : BossRushHudColors.TextPrimary;
            }

            if (confirmPrevBtn != null) confirmPrevBtn.interactable = tier > 0;
            if (confirmNextBtn != null) confirmNextBtn.interactable = tier < RaidTierConfig.MaxTier;
            if (confirmHellfire != null) confirmHellfire.SetActive(tier12);
        }

        private static void HideConfirmStepper()
        {
            activeConfirmMapId = null;
            activeConfirmEntry = null;
            if (confirmStepperRoot != null) confirmStepperRoot.SetActive(false);
        }

        private static void CleanupOfficialSelectionUi()
        {
            HideConfirmStepper();
            if (confirmStepperRoot != null)
            {
                UnityEngine.Object.Destroy(confirmStepperRoot);
                confirmStepperRoot = null;
            }
            confirmPanelBg = null;
            confirmTopStroke = null;
            confirmSealBg = null;
            confirmSealGlyph = null;
            confirmTierLabel = null;
            confirmBestLabel = null;
            confirmWritBtn = null;
            confirmPrevBtn = null;
            confirmNextBtn = null;
            for (int i = 0; i < confirmRungs.Length; i++) confirmRungs[i] = null;
            confirmRiskLabel = null;
            confirmBountyLabel = null;
            confirmEdictLabel = null;
            confirmHellfire = null;

            foreach (KeyValuePair<MapSelectionEntry, EntryBadgeRef> pair in entryBadges)
            {
                if (pair.Value != null && pair.Value.Root != null)
                {
                    UnityEngine.Object.Destroy(pair.Value.Root);
                }
            }
            entryBadges.Clear();
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "OnOpen")]
    [BossRushPack(BossRushPackIds.RaidTiers)]
    internal static class RaidTierMapSelectionOpenPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(MapSelectionView __instance)
        {
            RaidTierSelectionUI.OnMapSelectionOpen(__instance);
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "NotifyEntryClicked", new Type[] { typeof(MapSelectionEntry), typeof(PointerEventData) })]
    [BossRushPack(BossRushPackIds.RaidTiers)]
    internal static class RaidTierMapSelectionClickPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(MapSelectionView __instance, MapSelectionEntry mapSelectionEntry)
        {
            RaidTierSelectionUI.OnMapEntryClicked(__instance, mapSelectionEntry);
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "OnClose")]
    [BossRushPack(BossRushPackIds.RaidTiers)]
    internal static class RaidTierMapSelectionClosePatch
    {
        [HarmonyPostfix]
        internal static void Postfix()
        {
            RaidTierSelectionUI.OnMapSelectionClose();
        }
    }
}
