// ============================================================================
// CodexView_Bestiary.cs - 鸭皇图鉴「Boss / 百兽志」页签里的百兽志一页（P1，2026-12-01）
// ============================================================================
// CodexView 的同名 partial 续篇（计划 6.5、13.6）：
//   - 页头右侧两颗分段「Boss / 百兽志」，「全部 / 待收集」筛选在两个页签下各记各的（CodexView_Grid.SetMissingFilter 转过来）。
//   - 数据只有两处来源：家族、群系、招式、习性来自 Bestiary.json（BestiaryData.Catalog），击杀、岚染、已见掉落来自
//     存档 BossRush_Bestiary_v1（BestiaryLedger.Data）。不另写一份家族表；破法、时段说法在 CodexBestiaryText。
//   - **只读**：这里不写存档（不调 Store / Record / Mark / 落盘），BestiaryLedgerGuard 钉着。
//   - 没打倒过的家族照鸭皇图鉴的口径（A-19）：卡片只留剪影与名字；详情只写出没，其余一律「—」。
//   - 立绘缺图**硬失败**（计划 13.4）：CodexPortraitCache.GetBestiaryPortrait 不给替身，这里只画一个空框；
//     不拿官方图标、首字圆底或别的家族的图冒充。缺几张记在 _bestiaryMissingPortraits（F3 读数）。
//   - 刷新时机与鸭皇图鉴一样：打开、切页签、切筛选、切语言、存档引用换新时整页重建；Update 只做一次引用比较。
//   - 详情弹层与鸭皇图鉴共用一个 _detailCanvasRoot（同名画布 CodexDetailCanvas、同一个 ModalConfirm 层），
//     收起、ESC、关面板都走原来的 HideDetail。
//   - 小动物栏（P9，计划 6.9）：家族卡片后面接着画 19 种小动物（含冠菌蚓），版式同家族卡片；见过（存档 seenCritters，
//     走近过）或打倒过才显示详情，没见过的只留剪影与名字。不发旗帜、不盖「已诛」，不进「已记录 x / 家族数」；
//     「待收集」算上没见过的小动物。缺立绘同样只画空框，另记 _bestiaryMissingCritterPortraits，不混进家族的读数。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    public partial class CodexView
    {
        #region 百兽志布局常量与状态

        private const float BestiaryTabWidth = 88f;
        private const float BestiaryTabGap = 6f;
        /// <summary>详情里一行：标签列窄、值列占满（破法一句要放得下）；单行框高 28 ≥ 15×1.45+4。</summary>
        private const float BestiaryLabelWidth = 64f;
        private const float BestiaryRowHeight = 28f;
        private const float BestiaryRowStep = 34f;
        private const float BestiaryStormPortraitSize = 88f;

        private bool _bestiaryTab;
        private bool _bestiaryOnlyMissing;
        private BestiarySaveData _renderedLedger;
        private Button _tabBossButton;
        private Button _tabBestiaryButton;
        private int _bestiaryMissingPortraits;
        private readonly List<BestiaryFamily> _bestiaryEntries = new List<BestiaryFamily>();
        /// <summary>小动物栏（P9）：家族卡片后面接着画，单独计数，不混进家族的读数。</summary>
        private readonly List<BestiaryCritter> _bestiaryCritterEntries = new List<BestiaryCritter>();
        private int _bestiaryMissingCritterPortraits;

        #endregion

        #region 页签

        /// <summary>页头右侧、关闭按钮左边的两颗分段。CreateHeader 里调一次。</summary>
        private void CreateBestiaryTabs(Transform header)
        {
            float right = PanelSidePadding + CloseButtonSize + 12f;
            _tabBestiaryButton = CreateNavigationButton("TabBestiary", header, new Vector2(1f, 0.5f),
                new Vector2(-(right + BestiaryTabWidth * 0.5f), 0f), new Vector2(BestiaryTabWidth, FilterSegmentHeight), ShowBestiaryTab);
            _tabBossButton = CreateNavigationButton("TabBoss", header, new Vector2(1f, 0.5f),
                new Vector2(-(right + BestiaryTabWidth * 1.5f + BestiaryTabGap), 0f), new Vector2(BestiaryTabWidth, FilterSegmentHeight), ShowBossTab);
            // 标题让出页签的位置，长标题不压到分段上
            if (_titleText != null)
                _titleText.rectTransform.offsetMax = new Vector2(-(right + BestiaryTabWidth * 2f + BestiaryTabGap + 8f), 0f);
            StyleBestiaryTabs();
        }

        private void StyleBestiaryTabs()
        {
            SetButtonLabel(_tabBossButton, "Boss");
            SetButtonLabel(_tabBestiaryButton, L10n.T("百兽志", "Bestiary"));
            IntegrationUIFeedback.StyleSegment(_tabBossButton, !_bestiaryTab);
            IntegrationUIFeedback.StyleSegment(_tabBestiaryButton, _bestiaryTab);
        }

        private void ShowBossTab() { SetBestiaryTab(false); }

        private void ShowBestiaryTab() { SetBestiaryTab(true); }

        private void SetBestiaryTab(bool bestiary)
        {
            bool changed = _bestiaryTab != bestiary;
            _bestiaryTab = bestiary;
            if (changed) BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxPaperTurn);
            RefreshAll();
            if (changed && _scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
        }

        /// <summary>百兽志页签下的「全部 / 待收集」（CodexView_Grid.SetMissingFilter 转过来）。</summary>
        private void SetBestiaryMissingFilter(bool onlyMissing)
        {
            bool changed = _bestiaryOnlyMissing != onlyMissing;
            _bestiaryOnlyMissing = onlyMissing;
            RefreshAll();
            if (changed && _scrollRect != null) _scrollRect.verticalNormalizedPosition = 1f;
        }

        /// <summary>Update 用：百兽志页签开着且存档换了新引用。一次引用比较，不扫描。</summary>
        private bool BestiaryTabStale()
        {
            return _bestiaryTab && !ReferenceEquals(_renderedLedger, BestiaryLedger.Data);
        }

        /// <summary>RefreshAll 里调：总是重贴页签文字；百兽志页签开着时画百兽志并返回 true（调用方不再画 Boss 网格）。</summary>
        private bool RefreshBestiaryTab()
        {
            StyleBestiaryTabs();
            if (!_bestiaryTab) return false;
            BestiarySaveData ledger = BestiaryLedger.Data;
            _renderedLedger = ledger;
            UpdateBestiaryProgress(ledger);
            PopulateBestiaryGrid(ledger);
            return true;
        }

        #endregion

        #region 进度行

        private void UpdateBestiaryProgress(BestiarySaveData ledger)
        {
            List<BestiaryFamily> families = OrderedBestiaryFamilies();
            int total = families.Count, recorded = 0;
            foreach (BestiaryFamily family in families)
                if (BestiaryLedgerRules.Kills(ledger, family.Id) > 0) recorded++;

            if (_progressText != null)
                _progressText.text = L10n.T("已记录 ", "Recorded ") + recorded.ToString() + " / " + total.ToString();
            if (_progressFill != null)
            {
                float ratio = total > 0 ? Mathf.Clamp01((float)recorded / total) : 0f;
                _progressFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                _progressFill.color = ratio >= 1f && total > 0 ? BossRushUIColors.Success : BossRushUIColors.Accent;
            }
            // 鸭皇图鉴的里程碑刻度只属于 Boss 页：这里拆掉，不画百兽志没有的里程碑。
            if (_progressTrack != null)
            {
                for (int i = _progressTrack.childCount - 1; i >= 0; i--)
                {
                    Transform child = _progressTrack.GetChild(i);
                    if (child != null && child.name != null && child.name.StartsWith("Tick_", StringComparison.Ordinal)) Destroy(child.gameObject);
                }
            }
            if (_statusText != null)
            {
                _statusText.text = BestiaryLedger.HasWriteBarrier || BestiaryLedger.IsStoreFaulted
                    ? L10n.T("记录暂不可保存，请重载后查看；原存档受保护。",
                        "Recording unavailable. Reload to check; your saved data is protected.")
                    : L10n.T("只记亲手打倒的 · 岚染另记一笔", "Only your own kills count · storm-touched noted apart");
            }
            SetButtonLabel(_filterAllButton, L10n.T("全部", "All"));
            int unseenCritters = 0;
            foreach (BestiaryCritter critter in OrderedBestiaryCritters())
                if (!BestiaryCritterSeen(ledger, critter)) unseenCritters++;
            SetButtonLabel(_filterMissingButton, string.Format(L10n.T("待收集 · {0}", "Missing · {0}"), Mathf.Max(0, total - recorded) + unseenCritters));
            IntegrationUIFeedback.StyleSegment(_filterAllButton, !_bestiaryOnlyMissing);
            IntegrationUIFeedback.StyleSegment(_filterMissingButton, _bestiaryOnlyMissing);
        }

        #endregion

        #region 网格

        /// <summary>按群系顺序（Bestiary.json 的 order）排家族，群系内照数据表顺序；不在群系表里的排最后。</summary>
        private static List<BestiaryFamily> OrderedBestiaryFamilies()
        {
            var result = new List<BestiaryFamily>();
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null) return result;
            var placed = new HashSet<BestiaryFamily>();
            foreach (BestiaryBiome biome in SortedBestiaryBiomes(catalog))
                foreach (BestiaryFamily family in catalog.Families)
                    if (string.Equals(family.Biome, biome.Id, StringComparison.Ordinal) && placed.Add(family)) result.Add(family);
            foreach (BestiaryFamily family in catalog.Families)
                if (placed.Add(family)) result.Add(family);
            return result;
        }

        /// <summary>群系按 order 排（稳定插入排序：order 相同保持数据表顺序）；家族与小动物共用。</summary>
        private static List<BestiaryBiome> SortedBestiaryBiomes(BestiaryCatalogData catalog)
        {
            var biomes = new List<BestiaryBiome>(catalog.Biomes);
            for (int i = 1; i < biomes.Count; i++)
            {
                BestiaryBiome b = biomes[i];
                int j = i - 1;
                while (j >= 0 && biomes[j].Order > b.Order) { biomes[j + 1] = biomes[j]; j--; }
                biomes[j + 1] = b;
            }
            return biomes;
        }

        private static BestiaryBiome FindBestiaryBiome(string biomeId)
        {
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null) return null;
            foreach (BestiaryBiome biome in catalog.Biomes)
                if (string.Equals(biome.Id, biomeId, StringComparison.Ordinal)) return biome;
            return null;
        }

        private static string BestiaryBiomeName(string biomeId, bool zh)
        {
            BestiaryBiome biome = FindBestiaryBiome(biomeId);
            if (biome == null && string.Equals(biomeId, BestiaryCatalog.SharedBiome, StringComparison.Ordinal)) return CodexBestiaryText.SharedBiomeName(zh);
            return biome == null ? (biomeId ?? "—") : CodexBestiaryText.Pick(zh, biome.NameCN, biome.NameEN);
        }

        private static string BestiaryFamilyName(BestiaryFamily family, bool zh)
        {
            if (family == null) return "?";
            string name = CodexBestiaryText.Pick(zh, family.NameCN, family.NameEN);
            return string.IsNullOrEmpty(name) ? family.Id : name;
        }

        private void PopulateBestiaryGrid(BestiarySaveData ledger)
        {
            if (_contentContainer == null) return;
            ClearCards();
            _bestiaryMissingPortraits = 0;
            _bestiaryEntries.Clear();
            foreach (BestiaryFamily family in OrderedBestiaryFamilies())
            {
                if (_bestiaryOnlyMissing && BestiaryLedgerRules.Kills(ledger, family.Id) > 0) continue;
                _bestiaryEntries.Add(family);
            }
            _bestiaryMissingCritterPortraits = 0;
            _bestiaryCritterEntries.Clear();
            foreach (BestiaryCritter critter in OrderedBestiaryCritters())
            {
                if (_bestiaryOnlyMissing && BestiaryCritterSeen(ledger, critter)) continue;
                _bestiaryCritterEntries.Add(critter);
            }
            if (_bestiaryEntries.Count == 0 && _bestiaryCritterEntries.Count == 0)
            {
                CreateBestiaryEmptyHint();
                return;
            }
            for (int i = 0; i < _bestiaryEntries.Count; i++)
            {
                BestiaryFamily family = _bestiaryEntries[i];
                try
                {
                    GameObject card = CreateBestiaryCard(family, ledger, _contentContainer);
                    if (card != null) _cards.Add(card);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 百兽志卡片创建失败 " + family.Id + ": " + e.Message);
                }
            }
            for (int i = 0; i < _bestiaryCritterEntries.Count; i++)
            {
                BestiaryCritter critter = _bestiaryCritterEntries[i];
                try
                {
                    GameObject card = CreateBestiaryCritterCard(critter, ledger, _contentContainer);
                    if (card != null) _cards.Add(card);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 小动物卡片创建失败 " + critter.Id + ": " + e.Message);
                }
            }
            Canvas.ForceUpdateCanvases();
        }

        private void CreateBestiaryEmptyHint()
        {
            GameObject hintRoot = ZombieModeUIHelper.CreateRect("EmptyHint", _contentContainer, new Vector2(0.5f, 0.5f),
                new Vector2(CodexTuning.CardWidth * 2f, CodexTuning.CardHeight * 0.5f));
            TextMeshProUGUI text = ZombieModeUIHelper.CreateTMPText(hintRoot,
                _bestiaryOnlyMissing ? L10n.T("百兽志已记全。", "Every beast recorded.")
                    : L10n.T("百兽志暂不可用，请稍后重新打开。", "Bestiary unavailable. Please reopen later."),
                BodyFontSize, TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            text.raycastTarget = false;
            _cards.Add(hintRoot);
        }

        /// <summary>一张家族卡片。没打倒过的只留剪影与名字（同鸭皇图鉴 A-19）。</summary>
        private GameObject CreateBestiaryCard(BestiaryFamily family, BestiarySaveData ledger, Transform parent)
        {
            bool zh = L10n.IsChinese;
            int kills = BestiaryLedgerRules.Kills(ledger, family.Id);
            int storm = BestiaryLedgerRules.StormKills(ledger, family.Id);
            bool locked = kills <= 0;

            GameObject card = ZombieModeUIHelper.CreateRect("Beast_" + family.Id, parent, new Vector2(0.5f, 0.5f),
                new Vector2(CodexTuning.CardWidth, CodexTuning.CardHeight));
            Image background = card.AddComponent<Image>();
            background.color = locked ? BossRushUIColors.Surface : BossRushUIColors.SurfaceRaised;
            BossRushUI.ApplyFramedPanelSkin(background, 10, BossRushUISkinPart.Card);
            Button button = card.AddComponent<Button>();
            button.targetGraphic = background;
            ZombieModeUIHelper.ApplyButtonColors(button, background.color,
                Color.Lerp(background.color, BossRushUIColors.Accent, 0.22f), BossRushUIColors.Disabled);
            BestiaryFamily captured = family;
            button.onClick.AddListener(delegate { ShowBestiaryDetail(captured); });

            CreateBestiaryPortrait(card.transform, family.Id, false, locked, new Vector2(0f, -6f), CardPortraitSize);

            TextMeshProUGUI nameText = ZombieModeUIHelper.CreateText("Name", card.transform, BestiaryFamilyName(family, zh), NameFontSize,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -(CardPortraitSize + 27f)), new Vector2(-12f, 36f),
                TextAlignmentOptions.Center, locked ? BossRushUIColors.TextSecondary : BossRushUIColors.TextPrimary);
            nameText.fontStyle = locked ? FontStyles.Normal : FontStyles.Bold;
            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = NoteFontSize;
            nameText.fontSizeMax = NameFontSize;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            nameText.raycastTarget = false;

            if (locked) return card;

            TextMeshProUGUI killsText = ZombieModeUIHelper.CreateText("BeastKills", card.transform,
                L10n.T("击杀 ", "Kills ") + CodexBestiaryText.KillLine(kills, storm, zh), BodyFontSize,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -183f), new Vector2(-8f, CardTextHeight),
                TextAlignmentOptions.Center, BossRushUIColors.Accent);
            killsText.enableAutoSizing = true;
            killsText.fontSizeMin = NoteFontSize;
            killsText.fontSizeMax = BodyFontSize;
            killsText.overflowMode = TextOverflowModes.Ellipsis;
            killsText.raycastTarget = false;

            TextMeshProUGUI biomeText = ZombieModeUIHelper.CreateText("BeastBiome", card.transform, BestiaryBiomeName(family.Biome, zh), BodyFontSize,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -210f), new Vector2(-8f, CardTextHeight),
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            biomeText.enableAutoSizing = true;
            biomeText.fontSizeMin = NoteFontSize;
            biomeText.fontSizeMax = BodyFontSize;
            biomeText.overflowMode = TextOverflowModes.Ellipsis;
            biomeText.raycastTarget = false;

            RectTransform seal = BossRushInkWidgets.CreateSealBadge(card.transform, L10n.T("已诛", "SLAIN"), 36f,
                BossRushInkColors.Cinnabar, Vector2.zero, -10f, false);
            if (seal != null)
            {
                seal.anchorMin = seal.anchorMax = new Vector2(1f, 1f);
                seal.anchoredPosition = new Vector2(-24f, -24f);
            }
            return card;
        }

        /// <summary>
        /// 立绘块：有图画图（没打倒过的压成剪影）；缺图只画一个空框，不画任何替身（计划 13.4 硬失败）。
        /// </summary>
        private void CreateBestiaryPortrait(Transform parent, string familyId, bool storm, bool locked, Vector2 anchoredPosition, float size)
        {
            GameObject holder = ZombieModeUIHelper.CreateRect("Portrait", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                anchoredPosition, new Vector2(size, size), new Vector2(0.5f, 1f));
            Sprite portrait = CodexPortraitCache.GetBestiaryPortrait(familyId, storm);
            if (portrait != null)
            {
                Image image = holder.AddComponent<Image>();
                image.sprite = portrait;
                image.preserveAspect = true;
                image.raycastTarget = false;
                ApplyLockedTint(image, locked);
                return;
            }
            _bestiaryMissingPortraits++;
            Image frame = holder.AddComponent<Image>();
            frame.color = BossRushUIColors.Surface;
            BossRushUI.ApplyPanelSkin(frame, 8, BossRushUISkinPart.Card);
            BossRushUI.ApplyPanelStroke(frame, 8, BossRushUISkinPart.Card, BossRushUIColors.Stroke);
            frame.raycastTarget = false;
        }

        #endregion

        #region 详情

        /// <summary>一个家族一页：出没、习性、招式与破法、猎物、已见过的掉落、击杀。没打倒过的只写出没。</summary>
        private void ShowBestiaryDetail(BestiaryFamily family)
        {
            if (family == null) return;
            try
            {
                HideDetail();
                bool zh = L10n.IsChinese;
                BestiarySaveData ledger = BestiaryLedger.Data;
                int kills = BestiaryLedgerRules.Kills(ledger, family.Id);
                int storm = BestiaryLedgerRules.StormKills(ledger, family.Id);
                bool locked = kills <= 0;

                Canvas canvas = BossRushUI.CreateCanvasRoot("CodexDetailCanvas", BossRushUILayers.ModalConfirm, true);
                canvas.transform.SetParent(transform, false);
                _detailCanvasRoot = canvas.gameObject;

                Image backdrop = BossRushUI.CreateBackdrop(canvas.transform);
                Button backdropButton = backdrop.gameObject.AddComponent<Button>();
                backdropButton.transition = Selectable.Transition.None;
                backdropButton.onClick.AddListener(HideDetail);

                GameObject surface = ZombieModeUIHelper.CreateRect("DetailPanel", canvas.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(DetailPanelWidth, DetailPanelHeight), new Vector2(0.5f, 0.5f));
                Image surfaceImage = surface.AddComponent<Image>();
                surfaceImage.color = BossRushUIColors.Surface;
                BossRushUI.ApplyFramedPanelSkin(surfaceImage, 14, BossRushUISkinPart.Panel);
                Button surfaceButton = surface.AddComponent<Button>();
                surfaceButton.transition = Selectable.Transition.None;
                RectTransform surfaceRect = surface.GetComponent<RectTransform>();
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxPaperTurn);

                CreateBestiaryPortrait(surface.transform, family.Id, false, locked, new Vector2(0f, -24f), DetailPortraitSize);
                if (storm > 0) CreateBestiaryStormPortrait(surface.transform, family.Id, zh);

                BossRushInkWidgets.CreateSealBadge(surface.transform, locked ? L10n.T("未逢", "UNSEEN") : L10n.T("已诛", "SLAIN"), 64f,
                    locked ? BossRushInkParchmentColors.Bronze : BossRushInkColors.Cinnabar,
                    new Vector2(DetailPanelWidth * 0.5f - 62f, DetailPanelHeight * 0.5f - 62f), -9f, !locked, surfaceRect, 0.08f,
                    locked ? (Color?)BossRushInkParchmentColors.Paper : null);

                TextMeshProUGUI title = ZombieModeUIHelper.CreateText("DetailName", surface.transform, BestiaryFamilyName(family, zh), TitleFontSize,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -(DetailPortraitSize + 56f)), new Vector2(-24f, 44f),
                    TextAlignmentOptions.Center, BossRushUIColors.TextPrimary);
                title.fontStyle = FontStyles.Bold;
                title.enableAutoSizing = true;
                title.fontSizeMin = NameFontSize;
                title.fontSizeMax = TitleFontSize;
                title.overflowMode = TextOverflowModes.Ellipsis;

                RectTransform brush = BossRushInkSkin.CreateBrushStroke(surface.transform, "DetailDivider", new Vector2(DetailPanelWidth - 84f, 6f),
                    new Vector2(0f, -(DetailPortraitSize + 92f)), locked ? BossRushUIColors.Stroke : BossRushInkColors.Gold);
                if (brush != null) brush.anchorMin = brush.anchorMax = new Vector2(0.5f, 1f);

                BestiaryAbility ability = BestiaryAbilityRules.Find(family.Ability);
                float top = DetailPortraitSize + 116f;
                CreateBestiaryRow(surface.transform, top, "Haunt", L10n.T("出没", "Found"),
                    CodexBestiaryText.Haunt(family, BestiaryBiomeName(family.Biome, zh), zh));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep, "Habits", L10n.T("习性", "Habits"),
                    locked ? "—" : CodexBestiaryText.Habits(family, zh));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep * 2f, "Move", L10n.T("招式", "Move"),
                    locked || ability == null ? "—" : CodexBestiaryText.Pick(zh, ability.NameCN, ability.NameEN));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep * 3f, "Counter", L10n.T("破法", "Counter"),
                    locked ? "—" : (CodexBestiaryText.Counter(family.Ability, zh) ?? "—"));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep * 4f, "Prey", L10n.T("猎物", "Preys on"),
                    locked ? "—" : BestiaryPreyLine(family, zh));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep * 5f, "Drops", L10n.T("掉落", "Drops"),
                    locked ? "—" : BestiaryDropLine(ledger, family.Id, zh));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep * 6f, "Kills", L10n.T("击杀", "Kills"),
                    locked ? "—" : CodexBestiaryText.KillLine(kills, storm, zh));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep * 7f, "Banner", L10n.T("旗帜", "Banner"), BestiaryBanners.ProgressLine(family.Id, kills, zh));

                Button closeButton = ZombieModeUIHelper.CreateButton("DetailClose", surface.transform, L10n.T("关闭", "Close"),
                    new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(140f, 38f), BossRushUIColors.SurfaceRaised, BodyFontSize,
                    new Vector2(140f, 38f), HideDetail, true);
                BossRushUIKit.StyleSecondaryButton(closeButton);

                BossRushUI.PlayOpenAnimation(surface);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 百兽志详情创建失败: " + e.Message);
                HideDetail();
            }
        }

        /// <summary>打倒过岚染的：左上角再放一张小的岚染立绘（缺图同样只画空框）。</summary>
        private void CreateBestiaryStormPortrait(Transform surface, string familyId, bool zh)
        {
            GameObject corner = ZombieModeUIHelper.CreateRect("StormCorner", surface, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f + BestiaryStormPortraitSize * 0.5f, -24f), new Vector2(BestiaryStormPortraitSize, BestiaryStormPortraitSize + 26f),
                new Vector2(0.5f, 1f));
            CreateBestiaryPortrait(corner.transform, familyId, true, false, Vector2.zero, BestiaryStormPortraitSize);
            TextMeshProUGUI caption = ZombieModeUIHelper.CreateText("StormCaption", corner.transform, CodexBestiaryText.Pick(zh, "岚染", "Storm"),
                NoteFontSize, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 12f), new Vector2(0f, 24f),
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            caption.raycastTarget = false;
        }

        /// <summary>
        /// 详情里一行：窄标签列 + 左对齐的值列，值放不下先缩到注脚字号，再不行省略号。
        /// 轴心在中心：标签占 [24, 24+宽]；值列占 [宽+32, 面板宽-24]（中心右移 (宽+8)/2，总宽少 宽+56）。
        /// </summary>
        private void CreateBestiaryRow(Transform parent, float topOffset, string id, string label, string value)
        {
            TextMeshProUGUI labelText = ZombieModeUIHelper.CreateText("BeastRow_" + id, parent, label, BodyFontSize,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f + BestiaryLabelWidth * 0.5f, -topOffset),
                new Vector2(BestiaryLabelWidth, BestiaryRowHeight), TextAlignmentOptions.Left, BossRushUIColors.TextSecondary);
            labelText.raycastTarget = false;

            TextMeshProUGUI valueText = ZombieModeUIHelper.CreateText("BeastValue_" + id, parent, value, BodyFontSize,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2((BestiaryLabelWidth + 8f) * 0.5f, -topOffset),
                new Vector2(-(BestiaryLabelWidth + 56f), BestiaryRowHeight), TextAlignmentOptions.Left, BossRushUIColors.TextPrimary);
            valueText.enableAutoSizing = true;
            valueText.fontSizeMin = NoteFontSize;
            valueText.fontSizeMax = BodyFontSize;
            valueText.enableWordWrapping = false;
            valueText.overflowMode = TextOverflowModes.Ellipsis;
            valueText.raycastTarget = false;
        }

        private static string BestiaryPreyLine(BestiaryFamily family, bool zh)
        {
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null || family.Prey.Count == 0) return "—";
            var names = new List<string>();
            foreach (string id in family.Prey)
            {
                BestiaryFamily prey = catalog.Family(id);
                if (prey != null) names.Add(BestiaryFamilyName(prey, zh));
            }
            return names.Count == 0 ? "—" : string.Join(CodexBestiaryText.Pick(zh, "、", ", "), names.ToArray());
        }

        /// <summary>已见过的掉落：物品名用官方元数据（玩家当前语言），读不到的跳过。</summary>
        private static string BestiaryDropLine(BestiarySaveData ledger, string familyId, bool zh)
        {
            List<int> seen;
            if (ledger == null || !ledger.SeenDrops.TryGetValue(familyId, out seen) || seen == null || seen.Count == 0)
                return CodexBestiaryText.Pick(zh, "还没见过", "None seen yet");
            var names = new List<string>();
            foreach (int typeId in seen)
            {
                try
                {
                    string name = ItemAssetsCollection.GetMetaData(typeId).DisplayName;
                    if (!string.IsNullOrEmpty(name)) names.Add(name);
                }
                catch (Exception)
                {
                    // 物品没注册（换版本删了）：跳过，不显示编号
                }
            }
            return names.Count == 0 ? CodexBestiaryText.Pick(zh, "还没见过", "None seen yet")
                : string.Join(CodexBestiaryText.Pick(zh, "、", ", "), names.ToArray());
        }

        #endregion

        #region 小动物栏（P9）

        /// <summary>小动物按群系顺序排，群系内照数据表顺序；不在群系表里的排最后（同家族）。</summary>
        private static List<BestiaryCritter> OrderedBestiaryCritters()
        {
            var result = new List<BestiaryCritter>();
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null) return result;
            var placed = new HashSet<BestiaryCritter>();
            foreach (BestiaryBiome biome in SortedBestiaryBiomes(catalog))
                foreach (BestiaryCritter critter in catalog.Critters)
                    if (string.Equals(critter.Biome, biome.Id, StringComparison.Ordinal) && placed.Add(critter)) result.Add(critter);
            foreach (BestiaryCritter critter in catalog.Critters)
                if (placed.Add(critter)) result.Add(critter);
            return result;
        }

        /// <summary>见过：走近过（存档 seenCritters）或打倒过。只读。</summary>
        private static bool BestiaryCritterSeen(BestiarySaveData ledger, BestiaryCritter critter)
        {
            return ledger != null && critter != null
                && (ledger.SeenCritters.Contains(critter.Id) || BestiaryLedgerRules.Kills(ledger, critter.Id) > 0);
        }

        private static string BestiaryCritterName(BestiaryCritter critter, bool zh)
        {
            if (critter == null) return "?";
            string name = CodexBestiaryText.Pick(zh, critter.NameCN, critter.NameEN);
            return string.IsNullOrEmpty(name) ? critter.Id : name;
        }

        /// <summary>小动物立绘：同家族立绘（缺图硬失败只画空框），缺几张另记，不混进家族的 _bestiaryMissingPortraits。</summary>
        private void CreateBestiaryCritterPortrait(Transform parent, string critterId, bool locked, Vector2 anchoredPosition, float size)
        {
            int familiesMissing = _bestiaryMissingPortraits;
            CreateBestiaryPortrait(parent, critterId, false, locked, anchoredPosition, size);
            if (_bestiaryMissingPortraits == familiesMissing) return;
            _bestiaryMissingPortraits = familiesMissing;
            _bestiaryMissingCritterPortraits++;
        }

        /// <summary>一张小动物卡片：版式同家族卡片；没见过的只留剪影与名字。不发旗帜、不盖「已诛」。</summary>
        private GameObject CreateBestiaryCritterCard(BestiaryCritter critter, BestiarySaveData ledger, Transform parent)
        {
            bool zh = L10n.IsChinese;
            int kills = BestiaryLedgerRules.Kills(ledger, critter.Id);
            bool locked = !BestiaryCritterSeen(ledger, critter);

            GameObject card = ZombieModeUIHelper.CreateRect("Critter_" + critter.Id, parent, new Vector2(0.5f, 0.5f),
                new Vector2(CodexTuning.CardWidth, CodexTuning.CardHeight));
            Image background = card.AddComponent<Image>();
            background.color = locked ? BossRushUIColors.Surface : BossRushUIColors.SurfaceRaised;
            BossRushUI.ApplyFramedPanelSkin(background, 10, BossRushUISkinPart.Card);
            Button button = card.AddComponent<Button>();
            button.targetGraphic = background;
            ZombieModeUIHelper.ApplyButtonColors(button, background.color,
                Color.Lerp(background.color, BossRushUIColors.Accent, 0.22f), BossRushUIColors.Disabled);
            BestiaryCritter captured = critter;
            button.onClick.AddListener(delegate { ShowBestiaryCritterDetail(captured); });

            CreateBestiaryCritterPortrait(card.transform, critter.Id, locked, new Vector2(0f, -6f), CardPortraitSize);

            TextMeshProUGUI nameText = ZombieModeUIHelper.CreateText("Name", card.transform, BestiaryCritterName(critter, zh), NameFontSize,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -(CardPortraitSize + 27f)), new Vector2(-12f, 36f),
                TextAlignmentOptions.Center, locked ? BossRushUIColors.TextSecondary : BossRushUIColors.TextPrimary);
            nameText.fontStyle = locked ? FontStyles.Normal : FontStyles.Bold;
            nameText.enableAutoSizing = true;
            nameText.fontSizeMin = NoteFontSize;
            nameText.fontSizeMax = NameFontSize;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            nameText.raycastTarget = false;

            if (locked) return card;

            TextMeshProUGUI seenText = ZombieModeUIHelper.CreateText("CritterSeen", card.transform,
                kills > 0 ? L10n.T("击杀 ", "Kills ") + kills.ToString() : L10n.T("见过", "Seen"), BodyFontSize,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -183f), new Vector2(-8f, CardTextHeight),
                TextAlignmentOptions.Center, BossRushUIColors.Accent);
            seenText.enableAutoSizing = true;
            seenText.fontSizeMin = NoteFontSize;
            seenText.fontSizeMax = BodyFontSize;
            seenText.overflowMode = TextOverflowModes.Ellipsis;
            seenText.raycastTarget = false;

            TextMeshProUGUI biomeText = ZombieModeUIHelper.CreateText("CritterBiome", card.transform,
                L10n.T("小动物 · ", "Critter · ") + BestiaryBiomeName(critter.Biome, zh), BodyFontSize,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -210f), new Vector2(-8f, CardTextHeight),
                TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
            biomeText.enableAutoSizing = true;
            biomeText.fontSizeMin = NoteFontSize;
            biomeText.fontSizeMax = BodyFontSize;
            biomeText.overflowMode = TextOverflowModes.Ellipsis;
            biomeText.raycastTarget = false;
            return card;
        }

        /// <summary>一种小动物一页：出没、习性、掉落、击杀。没见过的只写出没；没有招式、破法、猎物和旗帜。</summary>
        private void ShowBestiaryCritterDetail(BestiaryCritter critter)
        {
            if (critter == null) return;
            try
            {
                HideDetail();
                bool zh = L10n.IsChinese;
                BestiarySaveData ledger = BestiaryLedger.Data;
                int kills = BestiaryLedgerRules.Kills(ledger, critter.Id);
                bool locked = !BestiaryCritterSeen(ledger, critter);

                Canvas canvas = BossRushUI.CreateCanvasRoot("CodexDetailCanvas", BossRushUILayers.ModalConfirm, true);
                canvas.transform.SetParent(transform, false);
                _detailCanvasRoot = canvas.gameObject;

                Image backdrop = BossRushUI.CreateBackdrop(canvas.transform);
                Button backdropButton = backdrop.gameObject.AddComponent<Button>();
                backdropButton.transition = Selectable.Transition.None;
                backdropButton.onClick.AddListener(HideDetail);

                GameObject surface = ZombieModeUIHelper.CreateRect("DetailPanel", canvas.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(DetailPanelWidth, DetailPanelHeight), new Vector2(0.5f, 0.5f));
                Image surfaceImage = surface.AddComponent<Image>();
                surfaceImage.color = BossRushUIColors.Surface;
                BossRushUI.ApplyFramedPanelSkin(surfaceImage, 14, BossRushUISkinPart.Panel);
                Button surfaceButton = surface.AddComponent<Button>();
                surfaceButton.transition = Selectable.Transition.None;
                RectTransform surfaceRect = surface.GetComponent<RectTransform>();
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxPaperTurn);

                CreateBestiaryCritterPortrait(surface.transform, critter.Id, locked, new Vector2(0f, -24f), DetailPortraitSize);

                BossRushInkWidgets.CreateSealBadge(surface.transform, locked ? L10n.T("未逢", "UNSEEN") : L10n.T("见过", "SEEN"), 64f,
                    BossRushInkParchmentColors.Bronze,
                    new Vector2(DetailPanelWidth * 0.5f - 62f, DetailPanelHeight * 0.5f - 62f), -9f, !locked, surfaceRect, 0.08f,
                    locked ? (Color?)BossRushInkParchmentColors.Paper : null);

                TextMeshProUGUI title = ZombieModeUIHelper.CreateText("DetailName", surface.transform, BestiaryCritterName(critter, zh), TitleFontSize,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -(DetailPortraitSize + 56f)), new Vector2(-24f, 44f),
                    TextAlignmentOptions.Center, BossRushUIColors.TextPrimary);
                title.fontStyle = FontStyles.Bold;
                title.enableAutoSizing = true;
                title.fontSizeMin = NameFontSize;
                title.fontSizeMax = TitleFontSize;
                title.overflowMode = TextOverflowModes.Ellipsis;

                RectTransform brush = BossRushInkSkin.CreateBrushStroke(surface.transform, "DetailDivider", new Vector2(DetailPanelWidth - 84f, 6f),
                    new Vector2(0f, -(DetailPortraitSize + 92f)), locked ? BossRushUIColors.Stroke : BossRushInkColors.Gold);
                if (brush != null) brush.anchorMin = brush.anchorMax = new Vector2(0.5f, 1f);

                float top = DetailPortraitSize + 116f;
                CreateBestiaryRow(surface.transform, top, "Haunt", L10n.T("出没", "Found"),
                    CodexBestiaryText.CritterHaunt(critter, BestiaryBiomeName(critter.Biome, zh), zh));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep, "Habits", L10n.T("习性", "Habits"),
                    locked ? "—" : CodexBestiaryText.CritterHabits(critter, zh));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep * 2f, "Drops", L10n.T("掉落", "Drops"),
                    kills <= 0 ? "—" : BestiaryCritterDropLine(critter, zh));
                CreateBestiaryRow(surface.transform, top + BestiaryRowStep * 3f, "Kills", L10n.T("击杀", "Kills"),
                    kills <= 0 ? "—" : kills.ToString());

                Button closeButton = ZombieModeUIHelper.CreateButton("DetailClose", surface.transform, L10n.T("关闭", "Close"),
                    new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(140f, 38f), BossRushUIColors.SurfaceRaised, BodyFontSize,
                    new Vector2(140f, 38f), HideDetail, true);
                BossRushUIKit.StyleSecondaryButton(closeButton);

                BossRushUI.PlayOpenAnimation(surface);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 小动物详情创建失败: " + e.Message);
                HideDetail();
            }
        }

        /// <summary>打倒过才写：冠菌蚓不掉东西；其余掉生肉，金色的另掉金毛团（BestiaryDrops.OnCritterDown）。物品名用官方元数据。</summary>
        private static string BestiaryCritterDropLine(BestiaryCritter critter, bool zh)
        {
            if (critter.Egg) return CodexBestiaryText.Pick(zh, "什么也不掉", "Nothing");
            string meat = BestiaryItemDisplayName(BestiaryItemIds.RawMeat);
            string fluff = BestiaryItemDisplayName(BestiaryItemIds.GoldenFluff);
            if (meat == null) return "—";
            return fluff == null ? meat : meat + CodexBestiaryText.Pick(zh, "（金色的另掉" + fluff + "）", " (golden ones also drop " + fluff + ")");
        }

        private static string BestiaryItemDisplayName(int typeId)
        {
            try
            {
                string name = ItemAssetsCollection.GetMetaData(typeId).DisplayName;
                return string.IsNullOrEmpty(name) ? null : name;
            }
            catch (Exception)
            {
                // 物品没注册：不显示编号
                return null;
            }
        }

        #endregion

#if BOSSRUSH_DEV
        #region F3 全自动验收（Dev 构建，只读：只切页签、开详情，不写存档）

        /// <summary>切到百兽志页签（筛选回「全部」），打开这个家族的详情。面板要先开着。</summary>
        internal bool DevShowBestiary(string familyId, out string reason)
        {
            reason = null;
            if (!_isOpen) { reason = "codex_not_open"; return false; }
            BestiaryFamily family = BestiaryData.Catalog != null ? BestiaryData.Catalog.Family(familyId) : null;
            if (family == null) { reason = "family_not_in_catalog"; return false; }
            _bestiaryOnlyMissing = false;
            if (!_bestiaryTab) SetBestiaryTab(true); else RefreshAll();
            ShowBestiaryDetail(family);
            if (!IsDetailOpen) { reason = "detail_not_open"; return false; }
            return true;
        }

        /// <summary>页签读数：开着没有、在哪个页签、画了几张卡、几张没打倒过、几张缺立绘、详情开着没有。</summary>
        internal string DevBestiaryState(out bool tabShown, out int cards, out int expected, out int missingPortraits)
        {
            tabShown = _isOpen && _bestiaryTab;
            cards = DevCountBuiltBestiaryCards("Beast_");
            expected = OrderedBestiaryFamilies().Count;
            missingPortraits = _bestiaryMissingPortraits;
            int locked = 0;
            BestiarySaveData ledger = _renderedLedger;
            foreach (BestiaryFamily family in _bestiaryEntries)
                if (BestiaryLedgerRules.Kills(ledger, family.Id) <= 0) locked++;
            return "open=" + _isOpen + ",tab=" + (_bestiaryTab ? "bestiary" : "boss") + ",cards=" + cards + ",families=" + expected
                + ",locked=" + locked + ",missing_portraits=" + missingPortraits + ",detail=" + IsDetailOpen
                + ",only_missing=" + _bestiaryOnlyMissing;
        }

        /// <summary>P9：切到百兽志页签（筛选回「全部」），打开这种小动物的详情。面板要先开着。</summary>
        internal bool DevShowBestiaryCritter(string critterId, out string reason)
        {
            reason = null;
            if (!_isOpen) { reason = "codex_not_open"; return false; }
            BestiaryCritter critter = BestiaryData.Catalog != null ? BestiaryCatalog.CritterOf(BestiaryData.Catalog, critterId) : null;
            if (critter == null) { reason = "critter_not_in_catalog"; return false; }
            _bestiaryOnlyMissing = false;
            if (!_bestiaryTab) SetBestiaryTab(true); else RefreshAll();
            ShowBestiaryCritterDetail(critter);
            if (!IsDetailOpen) { reason = "detail_not_open"; return false; }
            return true;
        }

        private int DevCountBuiltBestiaryCards(string prefix)
        {
            if (!_bestiaryTab) return 0;
            int count = 0;
            foreach (GameObject card in _cards)
                if (card != null && card.transform.parent == _contentContainer && card.activeSelf
                    && card.name.StartsWith(prefix, System.StringComparison.Ordinal)) count++;
            return count;
        }

        /// <summary>P9 小动物栏读数：画了几张、数据表里几种、几张没见过、几张缺立绘。</summary>
        internal string DevBestiaryCritterState(out int cards, out int expected, out int missingPortraits)
        {
            cards = DevCountBuiltBestiaryCards("Critter_");
            expected = OrderedBestiaryCritters().Count;
            missingPortraits = _bestiaryMissingCritterPortraits;
            int locked = 0;
            foreach (BestiaryCritter critter in _bestiaryCritterEntries)
                if (!BestiaryCritterSeen(_renderedLedger, critter)) locked++;
            return "critter_cards=" + cards + ",critters=" + expected + ",critter_locked=" + locked
                + ",critter_missing_portraits=" + missingPortraits + ",only_missing=" + _bestiaryOnlyMissing;
        }

        #endregion
#endif
    }
}
