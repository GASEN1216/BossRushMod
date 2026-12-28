// ============================================================================
// ReforgeUIManager_Stage.cs - 锻台：选中的装备放大摆在墨环里
// ============================================================================
// 墨环画到哪儿就是重铸幅度。落一锤：锤子砸下、装备烧红再慢慢凉、迸火星；出 Max / Min 等锤子落定再盖朱印。
// 固定属性是淬火（发蓝冒汽），解除是回火（重新烧热）。都静下来以后每帧只做一次判断。
// ============================================================================

using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    public sealed partial class ReforgeUIManager
    {
        private const float ReforgeControlsHeight = 142f;
        /// <summary>官方「大锤子」，只借图标。</summary>
        private const int HammerTypeId = 95;
        /// <summary>锤子砸到装备要多久；再停一下、抬走。</summary>
        private const float SwingSeconds = 0.08f;
        private const float SwingEnd = 0.30f;

        private static readonly Color StageHeat = new Color(0.930f, 0.380f, 0.120f, 1f);
        private static readonly Color HeatWhite = new Color(1.000f, 0.850f, 0.420f, 1f);
        private static readonly Color HeatDeep = new Color(0.620f, 0.100f, 0.050f, 1f);
        private static readonly Color QuenchBlue = new Color(0.260f, 0.560f, 0.820f, 1f);

        private RectTransform stage;
        private Vector2 stageRest;
        private TextMeshProUGUI itemNameText;
        private RectTransform stageItem;
        private CanvasGroup stageItemGroup;
        private Image stageIcon;
        private Image stageShadow;
        private Image stageOverlay;
        private Image stageGlow;
        private Image stageHammer;
        private ForgeRingGraphic stageRing;
        private ForgeSparkGraphic stageSparks;
        private BossRushInkEmberField stageEmbers;
        private BossRushInkEmberField stageSteam;
        private RectTransform stageSeal;

        private float stageRingTarget;
        private float stageHeat;
        private bool stageCold;
        private float stageKick;
        private float stageDrop;
        /// <summary>这一锤砸了多久；小于 0 是没在砸。</summary>
        private float strikeClock = -1f;
        private bool sealPending;
        private bool stageResting;

        /// <summary>锻台的下沿，滑条或熔石数从这里往下排。</summary>
        private float StageBottom
        {
            get
            {
                return panelHeight - Padding - MainButtonHeight - StatusHeight - 10f
                    - (affixMode || quenchMode ? LineHeight : AutoButtonHeight + 10f + ReforgeControlsHeight);
            }
        }

        private void BuildStage()
        {
            const float nameHeight = 46f;
            itemNameText = CreateLabel("ItemName", panel, 26f, ActionLeft, BodyTop, ActionWidth, nameHeight,
                TextAlignmentOptions.Center, BossRushUIColors.TextPrimary);
            itemNameText.fontStyle = FontStyles.Bold;
            itemNameText.enableWordWrapping = false;

            float top = BodyTop + nameHeight + 14f;
            float size = Mathf.Min(ActionWidth, StageBottom - 8f - top);
            stage = CreateBox("Stage", panel, ActionLeft + (ActionWidth - size) * 0.5f, (top + StageBottom - 8f - size) * 0.5f, size, size).GetComponent<RectTransform>();
            stageRest = stage.anchoredPosition;

            Color paper = BossRushUIColors.SurfaceSelected;
            CreateStageLayer("Paper", stage, BossRushInkSkin.GetBlotSprite(), 1.12f, new Color(paper.r, paper.g, paper.b, 0.85f));
            stageRing = CreateStageGraphic<ForgeRingGraphic>("Ring");
            stageGlow = CreateStageLayer("Glow", stage, BossRushInkSkin.GetGlowSprite(), 1.05f, Color.clear);

            stageItem = ZombieModeUIHelper.CreateRect("Item", stage, new Vector2(0.5f, 0.5f), stage.sizeDelta).GetComponent<RectTransform>();
            stageItemGroup = stageItem.gameObject.AddComponent<CanvasGroup>();
            Color ink = BossRushUIColors.TextPrimary;
            stageShadow = CreateStageLayer("Shadow", stageItem, null, 0.66f, new Color(ink.r, ink.g, ink.b, 0.22f));
            stageShadow.preserveAspect = true;
            stageShadow.rectTransform.anchoredPosition = new Vector2(9f, -13f);
            stageIcon = CreateStageLayer("Icon", stageItem, null, 0.66f, BossRushUIHero.ArtTint);
            stageIcon.preserveAspect = true;
            stageIcon.gameObject.AddComponent<Mask>();   // 烧红和淬蓝只染装备本身
            stageOverlay = CreateStageLayer("Heat", stageIcon.transform, BossRushInkSkin.GetGlowSprite(), 1.05f, Color.clear);

            stageEmbers = BossRushInkWidgets.AttachEmberField(stage, StageHeat, BossRushUIColors.RarityLegendary, false, 14, 0.09f);
            stageSteam = BossRushInkWidgets.AttachEmberField(stageItem, QuenchBlue, BossRushUIColors.TextSecondary, false, 14, 0.09f);
            BuildHammer(size);
            stageSparks = CreateStageGraphic<ForgeSparkGraphic>("Sparks");   // 火星溅在锤子前面
            stageResting = false;
        }

        private Image CreateStageLayer(string name, Transform parent, Sprite sprite, float scale, Color color)
        {
            Image image = ZombieModeUIHelper.CreateRect(name, parent, new Vector2(0.5f, 0.5f), stage.sizeDelta * scale).AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private T CreateStageGraphic<T>(string name) where T : Graphic
        {
            T graphic = ZombieModeUIHelper.CreateRect(name, stage, new Vector2(0.5f, 0.5f), stage.sizeDelta).AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        /// <summary>锤子从右边抡过来：图标左右翻转，绕柄尾转。</summary>
        private void BuildHammer(float size)
        {
            Item prefab = ItemAssetsCollection.GetPrefab(HammerTypeId);
            stageHammer = CreateStageLayer("Hammer", stage, prefab != null ? prefab.Icon : null, 0.52f, BossRushUIHero.ArtTint);
            stageHammer.preserveAspect = true;
            RectTransform rect = stageHammer.rectTransform;
            rect.pivot = new Vector2(0.30f, 0.20f);
            rect.localScale = new Vector3(-1f, 1f, 1f);
            rect.anchoredPosition = new Vector2(size * 0.34f, size * 0.03f);
            stageHammer.gameObject.SetActive(false);
        }

        private void ShowOnStage(Item item)
        {
            ClearStageSeal();
            sealPending = false;
            strikeClock = -1f;
            stageHammer.gameObject.SetActive(false);
            stageHeat = 0f;
            stageKick = 0f;
            stageDrop = 1f;
            stageResting = false;
            stage.gameObject.SetActive(item != null);
            itemNameText.text = item != null ? item.DisplayName : string.Empty;
            BossRushInkWidgets.AddLeftOrAlignedStroke(itemNameText,
                item != null ? CollectionBookView.RarityColor(item.Quality) : BossRushUIColors.Accent);
            if (item != null)
            {
                stageIcon.sprite = stageShadow.sprite = GetItemIcon(item);
            }
        }

        private void TickStage()
        {
            if (BossRushUI.IsGamePaused())
            {
                return;
            }
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float follow = 1f - Mathf.Exp(-9f * delta);
            stageRing.Follow(stageRingTarget, stageSeal != null ? 1f : 0f, follow);
            TickGauges(follow);
            TickHammer(delta);

            bool running = autoReforgeItem != null;
            stageHeat = Mathf.Max(stageHeat * Mathf.Exp(-2.4f * delta), running ? 0.35f : 0f);
            stageKick *= Mathf.Exp(-13f * delta);
            stageDrop *= Mathf.Exp(-9f * delta);
            bool resting = stageHeat < 0.01f && stageKick < 0.01f && stageDrop < 0.01f;
            if (resting && stageResting)
            {
                return;
            }
            stageResting = resting;
            if (resting)
            {
                stageHeat = stageKick = stageDrop = 0f;
            }

            Color tint = stageCold ? QuenchBlue
                : stageHeat > 0.5f ? Color.Lerp(StageHeat, HeatWhite, stageHeat * 2f - 1f) : Color.Lerp(HeatDeep, StageHeat, stageHeat * 2f);
            tint.a = Mathf.Clamp01(stageHeat * 1.25f) * 0.8f;
            stageOverlay.color = tint;
            Color glow = stageCold ? QuenchBlue : StageHeat;
            glow.a = 0.6f * stageHeat;
            stageGlow.color = glow;

            stage.anchoredPosition = stageRest + new Vector2(0f, -5f * stageKick);
            stageItem.anchoredPosition = new Vector2(-4f * stageKick, 24f * stageDrop - 7f * stageKick);
            stageItem.localScale = Vector3.one * (1f + 0.05f * stageDrop - 0.07f * stageKick);
            stageItemGroup.alpha = 1f - stageDrop;
        }

        // ---------------- 落锤 ----------------

        private void PlayStrike()
        {
            if (strikeClock >= 0f && strikeClock < SwingSeconds)
            {
                LandStrike();   // 点得比锤子快：上一锤先算落下
            }
            ClearStageSeal();
            sealPending = false;
            strikeClock = 0f;
            stageHammer.gameObject.SetActive(stageHammer.sprite != null);
            PoseHammer();
        }

        private void TickHammer(float delta)
        {
            if (strikeClock < 0f)
            {
                return;
            }
            bool landed = strikeClock >= SwingSeconds;
            strikeClock += delta;
            if (!landed && strikeClock >= SwingSeconds)
            {
                LandStrike();
            }
            if (strikeClock >= SwingEnd)
            {
                strikeClock = -1f;
                stageHammer.gameObject.SetActive(false);
                if (sealPending)
                {
                    sealPending = false;
                    StampStageSeal();
                }
                return;
            }
            PoseHammer();
        }

        private void PoseHammer()
        {
            const float raised = -30f;
            const float struck = 46f;
            float angle;
            float alpha = 1f;
            if (strikeClock < SwingSeconds)
            {
                float t = strikeClock / SwingSeconds;
                angle = Mathf.Lerp(raised, struck, t * t);
                alpha = Mathf.Clamp01(0.35f + t);
            }
            else
            {
                float t = Mathf.Clamp01((strikeClock - SwingSeconds - 0.04f) / (SwingEnd - SwingSeconds - 0.04f));
                angle = Mathf.Lerp(struck, struck - 34f, BossRushUI.SmoothStep(t));
                alpha = 1f - t * t;
            }
            stageHammer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            stageHammer.color = new Color(1f, 1f, 1f, alpha);
        }

        private void LandStrike()
        {
            bool running = autoReforgeItem != null;
            stageCold = false;
            stageHeat = 1f;
            stageKick = running ? 0.6f : 1f;
            Vector2 hit = new Vector2(stage.sizeDelta.x * 0.03f, stage.sizeDelta.y * 0.06f);
            stageSparks.Burst(hit, running ? 18 : 46, stage.sizeDelta.x * 2f, StageHeat, HeatDeep);
            if (!running)
            {
                BossRushInkSkin.SpawnRing(stage, hit, stage.sizeDelta.x * 0.34f, StageHeat, 0.5f, 2.1f, 0.42f);
            }
        }

        /// <summary>固定属性是淬火，解除是回火。</summary>
        private void PlayTemper(bool quench)
        {
            stageCold = quench;
            stageHeat = 0.9f;
            stageResting = false;
            if (quench)
            {
                stageSteam.SpawnBurst(12);
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxSoulRise);
            }
            else
            {
                stageEmbers.SpawnBurst(10);
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxEmberFlare);
            }
        }

        // ---------------- 朱印 ----------------

        private void StampStageSeal()
        {
            stageSeal = BossRushInkWidgets.CreateSealBadge(stage, L10n.T("极", "TOP"), 84f, BossRushUIColors.Accent,
                stage.sizeDelta * 0.33f, -8f, true, null);
            Vector2 at = stage.sizeDelta * 0.33f;
            BossRushInkMotion.For(stageSeal.gameObject).Add(0.17f, 0.12f, false, t => { }, () =>
            {
                stageKick = Mathf.Max(stageKick, 0.7f);
                stageSparks.Burst(at, 26, stage.sizeDelta.x * 1.2f, BossRushUIColors.RarityLegendary, BossRushUIColors.Accent);
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxChimeStone);
            });
        }

        private void ClearStageSeal()
        {
            if (stageSeal != null)
            {
                Destroy(stageSeal.gameObject);
                stageSeal = null;
            }
        }

        /// <summary>一笔颜色从左扫到右再淡掉，垫在字下面。</summary>
        private static void PlaySweep(Transform parent, Color color, float delay)
        {
            RectTransform host = (RectTransform)parent;
            float width = host.sizeDelta.x;
            Image sweep = CreateBox("Sweep", parent, 0f, 3f, 0f, host.sizeDelta.y - 6f).AddComponent<Image>();
            sweep.sprite = BossRushInkSkin.GetBrushSprite();
            sweep.raycastTarget = false;
            sweep.color = Color.clear;
            sweep.transform.SetAsFirstSibling();
            RectTransform rect = sweep.rectTransform;
            BossRushInkMotion.For(sweep.gameObject).Add(delay, 0.75f, false, t =>
            {
                rect.sizeDelta = new Vector2(width * Mathf.Clamp01(t * 2.2f), rect.sizeDelta.y);
                sweep.color = new Color(color.r, color.g, color.b, 0.42f * Mathf.Clamp01((1f - t) * 1.8f));
            }, () => Destroy(sweep.gameObject));
        }
    }
}
