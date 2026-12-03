// ============================================================================
// PetNestUILayout.cs - 孵化 / 图鉴的网格画法
// ============================================================================
// 与 PetNestUI.cs 是同一个 partial 类，拆开为行数预算。只在已建好的内容区里摆东西，不创建 canvas、不碰 sortingOrder。
// 一格 = 立绘 + 名字 + 两行字（或一条进度）；能点的整格可点。伙伴页不走这里（PetNestUIPartnerPage.cs）。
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
        #region 网格

        // 5 列 × 248 + 4 × 12 = 1288，正好是滚动内容的内宽。
        private const int GridColumns = 5;
        private static readonly Vector2 GridCellSize = new Vector2(248f, 198f);
        private const float GridSpacing = 12f;
        private const float GridPortraitSize = 96f;

        /// <summary>进度条的槽：一层浅灰，空的就是空的（淡金槽在线性混合下看着像已经满了）。</summary>
        internal static readonly Color BarTrack = new Color(0.690f, 0.640f, 0.560f, 0.10f);

        /// <summary>一个分区：区头 + 一排格子。</summary>
        private void SpawnSection(PetNestSection section)
        {
            if (section == null || section.Items.Count == 0) return;
            SpawnSectionHeader(_contentRoot, section.Title, ContentWidth);
            SpawnGrid(section.Items);
        }

        private void SpawnGrid(List<PetNestCardData> cards)
        {
            if (cards == null || cards.Count == 0) return;
            int rows = (cards.Count + GridColumns - 1) / GridColumns;
            GameObject grid = ZombieModeUIHelper.CreateRect(
                "Grid", _contentRoot, new Vector2(0.5f, 0.5f),
                new Vector2(GridColumns * GridCellSize.x + (GridColumns - 1) * GridSpacing, GridCellSize.y));
            GridLayoutGroup layout = grid.AddComponent<GridLayoutGroup>();
            layout.cellSize = GridCellSize;
            layout.spacing = new Vector2(GridSpacing, GridSpacing);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = GridColumns;
            layout.childAlignment = TextAnchor.UpperLeft;
            SetLayoutHeight(grid, rows * GridCellSize.y + Mathf.Max(0, rows - 1) * GridSpacing);
            _spawned.Add(grid);

            for (int i = 0; i < cards.Count; i++)
            {
                GameObject cell = SpawnGridCell(grid.transform, cards[i]);
                if (cell != null) _entranceTargets.Add(cell);
            }
        }

        private GameObject SpawnGridCell(Transform parent, PetNestCardData data)
        {
            if (data == null) return null;
            bool locked = data.IconLocked;

            GameObject cell = ZombieModeUIHelper.CreateRect("Cell_" + data.Key, parent, new Vector2(0.5f, 0.5f), GridCellSize);
            Image background = cell.AddComponent<Image>();
            background.color = locked ? BossRushUIColors.Surface : BossRushUIColors.SurfaceRaised;
            background.raycastTarget = data.OnCardClick != null;
            BossRushUI.ApplyPanelSkin(background, 10, BossRushUISkinPart.Card);
            if (data.OnCardClick != null) MakeCardClickable(cell, data.OnCardClick);
            // 孵出过异色的血脉描一圈金边；不挂流光（标题是白字血脉名，复核第 12 项）
            BossRushUI.ApplyPanelStroke(background, 10, BossRushUISkinPart.Card,
                data.Shiny ? BossRushUIColors.RarityLegendary : BossRushUIColors.Stroke);

            bool hasIcon = data.Icon != null;
            float top = 18f;
            if (hasIcon)
            {
                CreateIconFrame(cell.transform, "Portrait", data.Icon,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f),
                    GridPortraitSize, data.Shiny ? BossRushUIColors.RarityLegendary : BossRushUIColors.Stroke,
                    locked);
                top = 10f + GridPortraitSize + 6f;
            }

            float width = GridCellSize.x - 16f;
            TextMeshProUGUI name = TextAt(cell.transform, "Name", data.Title, 18f, 8f, top - 1f, width, 31f,
                TextAlignmentOptions.Center, locked ? BossRushUIColors.TextSecondary : BossRushUIColors.TextPrimary, !locked);
            name.fontSizeMin = 14f;
            if (data.Progress >= 0f)
            {
                Image fill = CreateProgressBar(cell.transform, 28f, top + 37f, GridCellSize.x - 56f, data.Progress);
                TextMeshProUGUI number = TextAt(cell.transform, "Progress", data.ProgressText, 15f, 8f, top + 50f, width, 26f,
                    TextAlignmentOptions.Center, BossRushUIColors.TextSecondary);
                RegisterProgressBar(fill, number, data);
                return cell;
            }
            TextAt(cell.transform, "Stats", data.Subtitle, 15f, 8f, top + 29f, width, 26f,
                TextAlignmentOptions.Center, locked ? BossRushUIColors.TextSecondary : BossRushUIColors.Accent);
            if (!string.IsNullOrEmpty(data.Body))
            {
                // 没有立绘的格子（成就）把剩下的高度都留给这段字
                TextMeshProUGUI body = TextAt(cell.transform, "Body", data.Body, hasIcon ? 14f : 16f, 8f, top + (hasIcon ? 52f : 64f),
                    width, hasIcon ? 25f : 92f, hasIcon ? TextAlignmentOptions.Center : TextAlignmentOptions.Top, BossRushUIColors.TextSecondary);
                body.lineSpacing = 8f;
            }
            return cell;
        }

        /// <summary>进度条：浅灰槽 + 金笔触（Filled 必须配 sprite，否则 fillAmount 失效——同好感度条的坑）。</summary>
        private static Image CreateProgressBar(Transform parent, float x, float y, float width, float progress)
        {
            RectTransform track = Region(parent, "Track", x, y, width, 10f);
            Image trackImage = track.gameObject.AddComponent<Image>();
            trackImage.sprite = BossRushInkSkin.GetBrushSprite();
            trackImage.color = BarTrack;
            trackImage.raycastTarget = false;
            GameObject fillObject = ZombieModeUIHelper.CreateRect("Fill", track, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            Image fill = fillObject.AddComponent<Image>();
            fill.sprite = BossRushInkSkin.GetBrushSprite();
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = Mathf.Clamp01(progress);
            fill.color = BossRushUIColors.Accent;
            fill.raycastTarget = false;
            return fill;
        }

        /// <summary>
        /// 卡片本身可点：走共享按钮入口（UA-16），悬停向 Accent 微微提亮、按下压暗，带官方 hover / click 音效与按下回弹。
        /// 卡上的按钮在更上层，点按钮不会触发卡片。
        /// </summary>
        private static void MakeCardClickable(GameObject card, Action onClick)
        {
            Image surface = card.GetComponent<Image>();
            Button cardButton = card.AddComponent<Button>();
            cardButton.targetGraphic = surface;
            Navigation navigation = cardButton.navigation;
            navigation.mode = Navigation.Mode.None;
            cardButton.navigation = navigation;
            Color rest = BossRushUIColors.SurfaceRaised;
            ZombieModeUIHelper.ApplyButtonColors(cardButton, rest,
                Color.Lerp(rest, BossRushUIColors.Accent, 0.14f), rest);
            cardButton.onClick.AddListener(new UnityEngine.Events.UnityAction(onClick));
        }

        private static bool TryParseHexColor(string hex, out Color color)
        {
            color = Color.white;
            int r, g, b;
            if (!PetNestChroma.TryParseHex(hex, out r, out g, out b)) return false;
            color = new Color(r / 255f, g / 255f, b / 255f, 1f);
            return true;
        }

        #endregion

        #region 滚动位置

        /// <summary>同一页重绘前记下内容区滚到哪儿。</summary>
        private float[] CaptureScroll()
        {
            Transform[] roots = { _contentRoot };
            float[] positions = new float[roots.Length];
            for (int i = 0; i < roots.Length; i++)
            {
                RectTransform rect = roots[i] as RectTransform;
                positions[i] = rect != null ? rect.anchoredPosition.y : 0f;
            }
            return positions;
        }

        /// <summary>
        /// 同页重绘（孵化、凝蛋后）留在原来看的位置，按新内容高度夹住；切页（positions 为 null）回到顶部。
        /// </summary>
        private void RestoreScroll(float[] positions)
        {
            Transform[] roots = { _contentRoot };
            for (int i = 0; i < roots.Length; i++)
            {
                RectTransform rect = roots[i] as RectTransform;
                if (rect == null || rect.parent == null) continue;
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                if (positions == null)
                {
                    ScrollRect scroll = rect.parent.GetComponent<ScrollRect>();
                    if (scroll != null) scroll.verticalNormalizedPosition = 1f;
                    continue;
                }
                RectTransform viewport = rect.parent as RectTransform;
                float maxScroll = Mathf.Max(0f, rect.rect.height - (viewport != null ? viewport.rect.height : 0f));
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, Mathf.Clamp(positions[i], 0f, maxScroll));
            }
        }

        #endregion
    }
}
