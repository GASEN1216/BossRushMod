// ============================================================================
// RaidTierHud.cs - 正常出击局内左上「险境 N」小角标与色调层（ScreenAmbience）
// ============================================================================
// 常驻 HUD（AGENTS §4.17）：每帧经 BossRushUI.IsOfficialHudHidden 与 BossRushUI.IsGamePaused 双门，
// 已在 tests/PersistentHudVisibilityGuard.py 登记；不接手输入（raycaster 关闭）。
// 角标仅写「险境 N」与当前天象/诅咒短名，不出说明字幕。
// ============================================================================

using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class RaidTierHud : MonoBehaviour
    {
        private const string RootName = "BossRush_RaidTierHud";
        private const string AmbienceName = "BossRush_RaidTierAmbience";
        private const float CardBaseY = -136f;
        private const float CardStackedY = -228f;

        private static RaidTierHud instance;
        private static int activeTier;
        private static string omenText = string.Empty;
        private static string curseText = string.Empty;
        private static ArenaExpeditionAmbience ambience = ArenaExpeditionAmbience.None;
        private static bool tier12Embers;
        /// <summary>鸭生无常血月期间压住险境自己的预兆色调，免得两层天色叠在一起。</summary>
        private static bool ambienceSuppressed;

        private Canvas canvas;
        private Canvas ambienceCanvas;
        private RectTransform cardRect;
        private float nextOverlapCheckTime;
        private bool stackedUnderRandomEvent;
        private TextMeshProUGUI titleLabel;
        private TextMeshProUGUI omenLabel;
        private TextMeshProUGUI curseLabel;
        private Image badgeBg;
        private Image tint;
        private Image vignette;
        private Image flash;
        private RaidTierHellfireUiFx hellfire;
        private float flashStrength;
        private float flashAge = 99f;

        internal static void Show(int tier, Scene raidScene)
        {
            if (tier <= 0)
            {
                Hide();
                return;
            }

            Hide();
            activeTier = RaidTierConfig.ClampTier(tier);
            tier12Embers = activeTier >= RaidTierConfig.MaxTier;
            try
            {
                Canvas root = BossRushUI.CreateCanvasRoot(RootName, BossRushUILayers.HudOverlay, false);
                instance = root.gameObject.AddComponent<RaidTierHud>();
                instance.canvas = root;
                if (root.gameObject.scene != raidScene) SceneManager.MoveGameObjectToScene(root.gameObject, raidScene);
                instance.Build(activeTier);
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] HUD 创建失败: " + e.Message);
                Hide();
            }
        }

        internal static void Hide()
        {
            RaidTierHud hud = instance;
            instance = null;
            activeTier = 0;
            tier12Embers = false;
            omenText = string.Empty;
            curseText = string.Empty;
            ambience = ArenaExpeditionAmbience.None;
            ambienceSuppressed = false;
            if (hud != null && hud.gameObject != null)
            {
                Destroy(hud.gameObject);
            }
        }

        internal static void SetTrialLines(string omen, string curse, bool unusedAnimate)
        {
            omenText = omen ?? string.Empty;
            curseText = curse ?? string.Empty;
            if (instance != null) instance.ApplyLines();
        }

        internal static void SetAmbience(ArenaExpeditionAmbience mode)
        {
            ambience = mode;
            if (instance != null) instance.ApplyAmbience();
        }

        internal static void SetAmbienceSuppressed(bool suppressed)
        {
            if (ambienceSuppressed == suppressed) return;
            ambienceSuppressed = suppressed;
            if (instance != null) instance.ApplyAmbience();
        }

        internal static void FlashAmbience(float strength)
        {
            if (instance == null || ambienceSuppressed) return;
            instance.flashStrength = Mathf.Clamp01(strength);
            instance.flashAge = 0f;
        }

        private void Build(int tier)
        {
            GameObject card = new GameObject("BadgeCard", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(canvas.transform, false);
            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(18f, CardBaseY);
            rt.sizeDelta = new Vector2(196f, 70f);
            cardRect = rt;

            badgeBg = card.GetComponent<Image>();
            badgeBg.color = tier12Embers
                ? new Color(0.24f, 0.06f, 0.06f, 0.86f)
                : new Color(0.08f, 0.10f, 0.13f, 0.80f);
            BossRushUI.ApplyPanelSkin(badgeBg, 6, BossRushUISkinPart.Card);
            BossRushUI.ApplyPanelStroke(badgeBg, 6, BossRushUISkinPart.Card,
                tier12Embers ? new Color(0.86f, 0.24f, 0.14f, 0.90f) : BossRushHudColors.Stroke);

            if (tier12Embers)
            {
                hellfire = RaidTierHellfireUiFx.Ensure(card.transform, 196f, 70f);
                if (hellfire != null) hellfire.SetActive(true);
            }

            titleLabel = CreateLabel(card.transform, "TierTitle", RaidTierConfig.FormatTierBadge(tier),
                16, new Vector2(10f, -6f), new Vector2(-10f, 22f),
                tier12Embers ? new Color(1f, 0.48f, 0.34f, 1f) : BossRushHudColors.Accent);
            titleLabel.fontStyle = FontStyles.Bold;

            omenLabel = CreateLabel(card.transform, "OmenLine", string.Empty,
                13, new Vector2(10f, -27f), new Vector2(-10f, 18f), BossRushHudColors.TextPrimary);
            curseLabel = CreateLabel(card.transform, "CurseLine", string.Empty,
                13, new Vector2(10f, -45f), new Vector2(-10f, 18f), BossRushHudColors.Warning);

            BuildAmbienceLayer();
            ApplyLines();
            ApplyAmbience();
        }

        private static TextMeshProUGUI CreateLabel(Transform parent, string name, string text, int size,
            Vector2 pos, Vector2 sizeDelta, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(sizeDelta.x * 2f, sizeDelta.y);
            TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
            BossRushUI.ApplyGameFont(label);
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private void BuildAmbienceLayer()
        {
            ambienceCanvas = BossRushUI.CreateCanvasRoot(AmbienceName, BossRushUILayers.ScreenAmbience, false);
            // 两个 Canvas 都保留为顶层，维持各自的排序与显隐。
            if (ambienceCanvas.gameObject.scene != gameObject.scene)
                SceneManager.MoveGameObjectToScene(ambienceCanvas.gameObject, gameObject.scene);
            tint = CreateOverlayImage(ambienceCanvas.transform, "Tint", null);
            vignette = CreateOverlayImage(ambienceCanvas.transform, "Vignette", BossRushInkSkin.GetGlowSprite());
            flash = CreateOverlayImage(ambienceCanvas.transform, "Flash", BossRushInkSkin.GetGlowSprite());
            flash.color = Color.clear;
        }

        private static Image CreateOverlayImage(Transform parent, string name, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = Color.clear;
            img.raycastTarget = false;
            return img;
        }

        private void ApplyLines()
        {
            if (omenLabel != null)
            {
                omenLabel.text = omenText;
                omenLabel.gameObject.SetActive(!string.IsNullOrEmpty(omenText));
            }
            if (curseLabel != null)
            {
                curseLabel.text = curseText;
                curseLabel.gameObject.SetActive(!string.IsNullOrEmpty(curseText));
            }
        }

        private void ApplyAmbience()
        {
            if (tint == null || vignette == null) return;
            Color tintColor = Color.clear;
            Color vigColor = Color.clear;

            switch (ambienceSuppressed ? ArenaExpeditionAmbience.None : ambience)
            {
                case ArenaExpeditionAmbience.Blizzard:
                    tintColor = new Color(0.55f, 0.72f, 0.88f, 0.08f);
                    vigColor = new Color(0.68f, 0.82f, 0.94f, 0.22f);
                    break;
                case ArenaExpeditionAmbience.Thunder:
                    tintColor = new Color(0.18f, 0.24f, 0.36f, 0.10f);
                    vigColor = new Color(0.08f, 0.12f, 0.20f, 0.25f);
                    break;
                case ArenaExpeditionAmbience.BloodMoon:
                    tintColor = new Color(0.45f, 0.06f, 0.08f, 0.11f);
                    vigColor = new Color(0.55f, 0.06f, 0.08f, 0.28f);
                    break;
                case ArenaExpeditionAmbience.EternalNight:
                    tintColor = new Color(0.04f, 0.05f, 0.09f, 0.14f);
                    vigColor = new Color(0.02f, 0.02f, 0.05f, 0.34f);
                    break;
                case ArenaExpeditionAmbience.Downpour:
                    tintColor = new Color(0.20f, 0.28f, 0.36f, 0.10f);
                    vigColor = new Color(0.12f, 0.18f, 0.24f, 0.24f);
                    break;
                default:
                    if (tier12Embers)
                    {
                        tintColor = new Color(0.42f, 0.07f, 0.05f, 0.10f);
                        vigColor = new Color(0.48f, 0.06f, 0.04f, 0.26f);
                    }
                    break;
            }

            if (tier12Embers && tintColor.a > 0f && ambience != ArenaExpeditionAmbience.BloodMoon)
            {
                tintColor = Color.Lerp(tintColor, new Color(0.50f, 0.08f, 0.05f, 0.14f), 0.45f);
            }

            tint.color = tintColor;
            vignette.color = vigColor;
        }

        private void Update()
        {
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused() && activeTier > 0;
            if (canvas != null) canvas.enabled = visible;
            if (ambienceCanvas != null) ambienceCanvas.enabled = visible;
            if (!visible) return;

            if (cardRect != null && Time.unscaledTime >= nextOverlapCheckTime)
            {
                nextOverlapCheckTime = Time.unscaledTime + 0.25f;
                bool stack = RandomEventHud.IsBadgeShown;
                if (stack != stackedUnderRandomEvent)
                {
                    stackedUnderRandomEvent = stack;
                    cardRect.anchoredPosition = new Vector2(18f, stack ? CardStackedY : CardBaseY);
                }
            }

            if (flash != null && flashAge < 1.2f)
            {
                flashAge += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(1f - flashAge / 1.2f) * 0.26f * flashStrength;
                flash.color = new Color(0.86f, 0.92f, 1f, a);
            }
        }

        private void OnDestroy()
        {
            if (ambienceCanvas != null && ambienceCanvas.gameObject != null)
            {
                Destroy(ambienceCanvas.gameObject);
            }
            if (ReferenceEquals(instance, this)) instance = null;
        }
    }
}
