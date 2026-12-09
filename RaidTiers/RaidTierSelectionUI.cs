// ============================================================================
// RaidTierSelectionUI.cs - 正常出击地图的险境印章角标与选图暗墨命令条
// ============================================================================
// 入口规则：
//   - 官方选图 MapSelectionView：仅当不是 BossRush / 丧尸借用选图时生效。
//     各条目右上角显示「险境 N」水墨印标（0 档不打扰，XII 冒炼狱余烬）。
//     点中地图后，在官方确认区下方展示「0–XII 十三级直选命令条 + 展卷详览入口」，
//     按深底浅字 Token（BossRushHudColors）渲染，不抢官方按钮焦点。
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
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-8f, -8f);
                rt.sizeDelta = new Vector2(130f, 30f);

                Image bg = tag.GetComponent<Image>();
                bg.sprite = BossRushInkSkin.GetSurfaceSprite();
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 2.4f;
                bg.raycastTarget = false;
                BossRushInkSkin.AddInkFrame(bg, BossRushHudColors.Accent, 2.4f);

                RectTransform sealRect = BossRushInkWidgets.CreateSealBadge(
                    tag.transform, "象", 21f, BossRushHudColors.AccentFill, new Vector2(-47f, 0f), -6f, false);
                Image sealBg = sealRect != null ? sealRect.GetComponent<Image>() : null;
                TextMeshProUGUI sealGlyph = sealRect != null ? sealRect.GetComponentInChildren<TextMeshProUGUI>(true) : null;

                TextMeshProUGUI label = ZombieModeUIHelper.CreateText(
                    "Text", tag.transform, string.Empty, 12.5f,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12f, 0f), new Vector2(96f, 24f),
                    TextAlignmentOptions.Center, BossRushHudColors.TextPrimary);
                label.fontStyle = FontStyles.Bold;
                label.enableWordWrapping = false;
                label.enableAutoSizing = true;
                label.fontSizeMin = 9.5f;
                label.fontSizeMax = 12.5f;
                label.overflowMode = TextOverflowModes.Ellipsis;
                BossRushUI.ApplyGameFont(label);

                badge = new EntryBadgeRef
                {
                    Root = tag,
                    Background = bg,
                    SealBg = sealBg,
                    SealGlyph = sealGlyph,
                    Label = label,
                    Hellfire = RaidTierHellfireUiFx.Ensure(tag.transform, 130f, 30f)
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

            const float width = 588f;
            const float height = 174f;

            confirmStepperRoot = new GameObject("RaidTier_ConfirmStepper", typeof(RectTransform), typeof(Image));
            confirmStepperRoot.transform.SetParent(parent, false);
            RectTransform rt = confirmStepperRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -152f);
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
                confirmStepperRoot.transform, "TopAccent", new Vector2(width - 40f, 4f), new Vector2(0f, 81f), BossRushHudColors.Accent)
                .GetComponent<Image>();

            // Row 1: 印记 + 标题 + 破境记录 + 展卷详览按钮 (y = +60)
            RectTransform sealRect = BossRushInkWidgets.CreateSealBadge(
                confirmStepperRoot.transform, "安", 26f, BossRushHudColors.AccentFill, new Vector2(-264f, 60f), -6f, false);
            if (sealRect != null)
            {
                confirmSealBg = sealRect.GetComponent<Image>();
                confirmSealGlyph = sealRect.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            confirmTierLabel = ZombieModeUIHelper.CreateText(
                "StepTitle", confirmStepperRoot.transform, string.Empty, 16,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-104f, 60f), new Vector2(280f, 28f),
                TextAlignmentOptions.MidlineLeft, BossRushHudColors.TextPrimary);
            confirmTierLabel.fontStyle = FontStyles.Bold;
            confirmTierLabel.enableWordWrapping = false;
            confirmTierLabel.enableAutoSizing = true;
            confirmTierLabel.fontSizeMin = 12.5f;
            confirmTierLabel.fontSizeMax = 16f;
            confirmTierLabel.overflowMode = TextOverflowModes.Ellipsis;
            BossRushUI.ApplyGameFont(confirmTierLabel);

            confirmBestLabel = ZombieModeUIHelper.CreateText(
                "StepBest", confirmStepperRoot.transform, string.Empty, 12,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(102f, 60f), new Vector2(124f, 24f),
                TextAlignmentOptions.MidlineRight, BossRushHudColors.TextSecondary);
            BossRushUI.ApplyGameFont(confirmBestLabel);

            confirmWritBtn = CreateDarkHudButton(
                "OpenWritBtn", confirmStepperRoot.transform, L10n.T("展卷详览", "Full Writ"),
                new Vector2(224f, 60f), new Vector2(104f, 28f),
                BossRushHudColors.ButtonSurface, BossRushHudColors.Accent, BossRushHudColors.TextPrimary, 12.5f,
                OpenFullWritModal);

            // Row 2: 0..XII 十三级直选轨 (y = +20)
            confirmPrevBtn = CreateDarkHudButton(
                "StepPrev", confirmStepperRoot.transform, "←",
                new Vector2(-262f, 20f), new Vector2(32f, 30f),
                BossRushHudColors.SurfaceRaised, BossRushHudColors.Stroke, BossRushHudColors.TextPrimary, 15f,
                delegate { StepConfirmTier(-1); });

            const float rungWidth = 34f;
            const float rungGap = 3f;
            float firstCenter = -6f * (rungWidth + rungGap);
            for (int i = 0; i <= RaidTierConfig.MaxTier; i++)
            {
                int tierIndex = i;
                float x = firstCenter + i * (rungWidth + rungGap);
                Button btn = CreateDarkHudButton(
                    "Rung_" + i, confirmStepperRoot.transform, RaidTierConfig.Roman(i),
                    new Vector2(x, 20f), new Vector2(rungWidth, 30f),
                    BossRushHudColors.SurfaceRaised, BossRushHudColors.Stroke, BossRushHudColors.TextSecondary, 12f,
                    delegate { SetConfirmTier(tierIndex); });

                GameObject dotObj = ZombieModeUIHelper.CreateRect(
                    "ClearedLine", btn.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(20f, 2.5f), new Vector2(0.5f, 0.5f));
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
                new Vector2(262f, 20f), new Vector2(32f, 30f),
                BossRushHudColors.SurfaceRaised, BossRushHudColors.Stroke, BossRushHudColors.TextPrimary, 15f,
                delegate { StepConfirmTier(1); });

            // 中部淡线分隔
            BossRushInkSkin.CreateBrushStroke(
                confirmStepperRoot.transform, "MidDivider", new Vector2(width - 40f, 3f), new Vector2(0f, -4f), BossRushHudColors.Divider);

            // Row 3: 风险 vs 收益左右对照 (y = -24)
            confirmRiskLabel = ZombieModeUIHelper.CreateText(
                "StepRisk", confirmStepperRoot.transform, string.Empty, 12.5f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-138f, -24f), new Vector2(272f, 24f),
                TextAlignmentOptions.MidlineLeft, BossRushHudColors.WarningText);
            confirmRiskLabel.enableWordWrapping = false;
            confirmRiskLabel.enableAutoSizing = true;
            confirmRiskLabel.fontSizeMin = 10f;
            confirmRiskLabel.fontSizeMax = 12.5f;
            BossRushUI.ApplyGameFont(confirmRiskLabel);

            confirmBountyLabel = ZombieModeUIHelper.CreateText(
                "StepBounty", confirmStepperRoot.transform, string.Empty, 12.5f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(138f, -24f), new Vector2(272f, 24f),
                TextAlignmentOptions.MidlineRight, BossRushHudColors.SuccessText);
            confirmBountyLabel.enableWordWrapping = false;
            confirmBountyLabel.enableAutoSizing = true;
            confirmBountyLabel.fontSizeMin = 10f;
            confirmBountyLabel.fontSizeMax = 12.5f;
            BossRushUI.ApplyGameFont(confirmBountyLabel);

            // Row 4: 当前最高一条律令说明 (y = -58)
            confirmEdictLabel = ZombieModeUIHelper.CreateText(
                "StepEdict", confirmStepperRoot.transform, string.Empty, 12f,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -58f), new Vector2(width - 40f, 34f),
                TextAlignmentOptions.Center, BossRushHudColors.TextPrimary);
            BossRushUI.ApplyGameFont(confirmEdictLabel);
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
    internal static class RaidTierMapSelectionOpenPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(MapSelectionView __instance)
        {
            RaidTierSelectionUI.OnMapSelectionOpen(__instance);
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "NotifyEntryClicked", new Type[] { typeof(MapSelectionEntry), typeof(PointerEventData) })]
    internal static class RaidTierMapSelectionClickPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(MapSelectionView __instance, MapSelectionEntry mapSelectionEntry)
        {
            RaidTierSelectionUI.OnMapEntryClicked(__instance, mapSelectionEntry);
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "OnClose")]
    internal static class RaidTierMapSelectionClosePatch
    {
        [HarmonyPostfix]
        internal static void Postfix()
        {
            RaidTierSelectionUI.OnMapSelectionClose();
        }
    }
}
