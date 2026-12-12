// ============================================================================
// ZombieModeHudController.cs - 丧尸模式 HUD 控制器
// ============================================================================
// 模块说明：
//   管理丧尸模式运行期间的抬头显示（HUD），包括：
//   - 高腐化暗红呼吸边缘暗角（Corruption >= 50% 激活，raycastTarget = false）
//   - 主面板（水墨描边，叠在游戏画面上）：波次/腐化压迫/污染/支援令与涌动进度/击杀目标/Boss距离
//     + 3 条细轨进度条（腐化度 / 异变涌动 / 击杀进度）
//   - 安全区面板 + 右上 7 系羁绊紧凑印章条（按住 Tab 展开完整羁绊详情）
//   - 屏外目标方向罗盘（3D 波次目标或撤离点离开视口时在屏边指示方位与米数）
//   - 阶段面板：当前阶段/信标/撤离提示
//
// 性能说明：
//   文本刷新按 0.1s 间隔节流在 ZombieModeRuntimeModule_Hud，避免每帧字符串拼接。
// ============================================================================

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    public sealed class ZombieModeHudController : MonoBehaviour
    {
        private const int MaxSynergySeals = 7;

        public int RunId;
        private Canvas canvas;
        private RectTransform canvasRect;
        private TextMeshProUGUI mainText;
        private TextMeshProUGUI safeZoneText;
        private TextMeshProUGUI synergyText;
        private TextMeshProUGUI stageText;
        private ModBehaviour owner;

        private Image topBrushImage;
        private ZombieModeHudBar corruptionBar;
        private ZombieModeHudBar surgeBar;
        private ZombieModeHudBar killBar;
        private ZombieModeHudBar stageBar;
        private TextMeshProUGUI gainText;
        private CanvasGroup gainGroup;

        // ── 高腐化边缘暗角（>= 50% 时显现）──
        private CanvasGroup vignetteGroup;

        // ── 右上 7 系紧凑印章条（新羁绊成型时短暂展开详表；完整七系在战地终端「羁绊」页）──
        private GameObject synergyStripRoot;
        private readonly GameObject[] sealSlots = new GameObject[MaxSynergySeals];
        private readonly Image[] sealBgs = new Image[MaxSynergySeals];
        private readonly TextMeshProUGUI[] sealGlyphs = new TextMeshProUGUI[MaxSynergySeals];
        private readonly TextMeshProUGUI[] sealCounts = new TextMeshProUGUI[MaxSynergySeals];
        private readonly List<ZombieModeSynergyHudEntry> synergyScratch = new List<ZombieModeSynergyHudEntry>(8);
        private float nextSynergyStripCheck;
        private bool hasSynergyContent;
        private bool logicalSynergyVisible;
        private float synergyFlashUntil;

        // ── 屏外目标罗盘 ──
        private GameObject compassRoot;
        private RectTransform compassRect;
        private RectTransform compassArrowRect;
        private Image compassBadgeBg;
        private TextMeshProUGUI compassText;
        private int lastCompassMeters = -1;
        private string lastCompassLabel;

        internal bool HasMainText { get { return mainText != null; } }
        internal bool HasSafeZoneText { get { return safeZoneText != null; } }
        internal bool HasSynergyText { get { return synergyText != null; } }
        internal bool HasStageText { get { return stageText != null; } }
        internal bool HasGainText { get { return gainText != null; } }
        internal bool HasGainGroup { get { return gainGroup != null; } }

        public void Initialize(int runId)
        {
            RunId = runId;
            owner = ModBehaviour.Instance;
            Build();
        }

        private void Build()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = BossRushUILayers.ZombieHud;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            ZombieModeUIHelper.ConfigureCanvasScaler(scaler);
            gameObject.AddComponent<GraphicRaycaster>();
            canvasRect = transform as RectTransform;

            BuildCorruptionVignette();

            mainText = CreatePanel(
                "MainPanel",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -294f),
                new Vector2(424f, 206f),
                15.5f,
                TextAlignmentOptions.TopLeft,
                BossRushHudColors.TextSecondary);
            mainText.rectTransform.offsetMin = new Vector2(16f, 44f);
            mainText.rectTransform.offsetMax = new Vector2(-12f, -10f);
            Transform mainPanel = mainText.transform.parent;
            RectTransform mainBrush = BossRushInkSkin.CreateBrushStroke(
                mainPanel, "TopBrush", new Vector2(172f, 4f),
                new Vector2(-110f, -3f), BossRushInkColors.Gold);
            if (mainBrush != null)
            {
                mainBrush.anchorMin = mainBrush.anchorMax = new Vector2(0.5f, 1f);
                topBrushImage = mainBrush.GetComponent<Image>();
            }

            corruptionBar = new ZombieModeHudBar(mainPanel, "CorruptionBar", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 30f), new Vector2(-32f, 4f));
            surgeBar = new ZombieModeHudBar(mainPanel, "SurgeBar", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 19f), new Vector2(-32f, 4f));
            killBar = new ZombieModeHudBar(mainPanel, "KillBar", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 8f), new Vector2(-32f, 4f));

            GameObject gainObject = ZombieModeUIHelper.CreateRect("PurificationGain", mainPanel, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -8f), new Vector2(180f, 28f), new Vector2(1f, 1f));
            gainGroup = gainObject.AddComponent<CanvasGroup>();
            gainGroup.alpha = 0f;
            gainGroup.blocksRaycasts = false;
            gainText = ZombieModeUIHelper.CreateTMPText(gainObject, string.Empty, 15.5f, TextAlignmentOptions.TopRight, BossRushHudColors.SuccessText);
            gainText.enableAutoSizing = false;
            gainText.overflowMode = TextOverflowModes.Overflow;
            gainText.fontStyle = FontStyles.Bold;
            BossRushUIKit.ApplyWorldTextOutline(gainText);

            safeZoneText = CreatePanel(
                "SafeZonePanel",
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-408f, -24f),
                new Vector2(300f, 76f),
                17f,
                TextAlignmentOptions.TopRight,
                BossRushHudColors.SuccessText);
            safeZoneText.rectTransform.offsetMin = new Vector2(10f, 8f);
            safeZoneText.rectTransform.offsetMax = new Vector2(-12f, -8f);

            BuildSynergySealStrip();

            synergyText = CreatePanel(
                "SynergyPanel",
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-408f, -156f),
                new Vector2(300f, 44f),
                13.5f,
                TextAlignmentOptions.TopRight,
                BossRushHudColors.TextPrimary);
            synergyText.rectTransform.offsetMin = new Vector2(10f, 8f);
            synergyText.rectTransform.offsetMax = new Vector2(-12f, -8f);
            SetSynergyPanelVisible(false);

            stageText = CreatePanel(
                "StagePanel",
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 156f),
                new Vector2(560f, 42f),
                18f,
                TextAlignmentOptions.Center,
                BossRushHudColors.TextPrimary);
            stageBar = new ZombieModeHudBar(stageText.transform.parent, "StageBar", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 4f), new Vector2(-28f, 4f));

            BuildObjectiveCompass();

            ZombieModeCombatVfx.RegisterHudHost(transform);
        }

        private void BuildCorruptionVignette()
        {
            GameObject vigObj = ZombieModeUIHelper.CreateRect("CorruptionVignette", transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            vigObj.transform.SetAsFirstSibling();
            vignetteGroup = vigObj.AddComponent<CanvasGroup>();
            vignetteGroup.alpha = 0f;
            vignetteGroup.interactable = false;
            vignetteGroup.blocksRaycasts = false;

            Color tint = new Color(0.76f, 0.12f, 0.15f, 0.85f);
            Sprite glow = BossRushInkSkin.GetGlowSprite();

            CreateVignetteEdge(vigObj.transform, "Top", new Vector2(0f, 0.86f), new Vector2(1f, 1f), glow, tint);
            CreateVignetteEdge(vigObj.transform, "Bottom", new Vector2(0f, 0f), new Vector2(1f, 0.14f), glow, tint);
            CreateVignetteEdge(vigObj.transform, "Left", new Vector2(0f, 0f), new Vector2(0.11f, 1f), glow, tint);
            CreateVignetteEdge(vigObj.transform, "Right", new Vector2(0.89f, 0f), new Vector2(1f, 1f), glow, tint);
        }

        private static void CreateVignetteEdge(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Sprite sprite, Color color)
        {
            GameObject edge = new GameObject(name, typeof(RectTransform));
            edge.transform.SetParent(parent, false);
            RectTransform rt = edge.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = edge.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
        }

        private void BuildSynergySealStrip()
        {
            synergyStripRoot = ZombieModeUIHelper.CreateRect("SynergySealStrip", transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-408f, -112f), new Vector2(300f, 38f), new Vector2(1f, 1f));
            synergyStripRoot.SetActive(false);

            for (int i = 0; i < MaxSynergySeals; i++)
            {
                float x = -12f - (MaxSynergySeals - 1 - i) * 38f;
                GameObject slot = ZombieModeUIHelper.CreateRect("Seal_" + i, synergyStripRoot.transform,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(x, 0f), new Vector2(32f, 32f), new Vector2(1f, 0.5f));
                Image bg = slot.AddComponent<Image>();
                bg.sprite = BossRushInkSkin.GetSealSprite();
                bg.raycastTarget = false;

                TextMeshProUGUI glyph = ZombieModeUIHelper.CreateText("Glyph", slot.transform, string.Empty, 14f,
                    Vector2.zero, new Vector2(32f, 32f), TextAlignmentOptions.Center, BossRushInkColors.Paper);
                glyph.fontStyle = FontStyles.Bold;
                glyph.enableAutoSizing = false;
                BossRushUIKit.ApplyWorldTextOutline(glyph);

                GameObject cntObj = ZombieModeUIHelper.CreateRect("Count", slot.transform,
                    new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(4f, -3f), new Vector2(28f, 14f), new Vector2(1f, 0f));
                TextMeshProUGUI cnt = ZombieModeUIHelper.CreateTMPText(cntObj, string.Empty, 10.5f, TextAlignmentOptions.BottomRight, BossRushInkColors.Gold);
                cnt.fontStyle = FontStyles.Bold;
                cnt.enableAutoSizing = false;
                BossRushUIKit.ApplyWorldTextOutline(cnt);

                slot.SetActive(false);
                sealSlots[i] = slot;
                sealBgs[i] = bg;
                sealGlyphs[i] = glyph;
                sealCounts[i] = cnt;
            }
        }

        private void BuildObjectiveCompass()
        {
            compassRoot = ZombieModeUIHelper.CreateRect("ObjectiveCompass", transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(148f, 44f), new Vector2(0.5f, 0.5f));
            compassRect = compassRoot.GetComponent<RectTransform>();
            compassBadgeBg = compassRoot.AddComponent<Image>();
            // 罗盘压在战斗画面上：HUD 深底浅字（不是宣纸卡）；墨笔边保留，按目标类别换色（SetFrameColor）。
            compassBadgeBg.color = BossRushHudColors.Surface;
            BossRushUI.ApplyPanelSkin(compassBadgeBg, 6, BossRushUISkinPart.Card);
            BossRushInkSkin.AddInkFrame(compassBadgeBg, BossRushHudColors.Stroke, 1.6f);
            compassBadgeBg.raycastTarget = false;

            GameObject arrowObj = ZombieModeUIHelper.CreateRect("Arrow", compassRoot.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 24f), new Vector2(22f, 22f), new Vector2(0.5f, 0.5f));
            compassArrowRect = arrowObj.GetComponent<RectTransform>();
            TextMeshProUGUI arrowTxt = ZombieModeUIHelper.CreateTMPText(arrowObj, "▲", 14f, TextAlignmentOptions.Center, BossRushInkColors.Gold);
            arrowTxt.enableAutoSizing = false;
            BossRushUIKit.ApplyWorldTextOutline(arrowTxt);

            compassText = ZombieModeUIHelper.CreateText("Label", compassRoot.transform, string.Empty, 12f,
                Vector2.zero, new Vector2(140f, 36f), TextAlignmentOptions.Center, BossRushHudColors.TextPrimary);
            compassText.enableAutoSizing = true;
            compassText.fontSizeMin = 10f;
            compassText.fontSizeMax = 12f;
            compassText.fontStyle = FontStyles.Bold;
            BossRushUIKit.ApplyWorldTextOutline(compassText);

            compassRoot.SetActive(false);
        }

        private static void FitPanelHeight(TextMeshProUGUI text, float minimum, float padding)
        {
            RectTransform panel = text != null ? text.transform.parent as RectTransform : null;
            if (panel == null)
            {
                return;
            }
            float height = Mathf.Max(minimum, Mathf.Ceil(text.preferredHeight) + padding);
            if (!Mathf.Approximately(panel.sizeDelta.y, height))
            {
                panel.sizeDelta = new Vector2(panel.sizeDelta.x, height);
            }
        }

        private TextMeshProUGUI CreatePanel(
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 position,
            Vector2 size,
            float fontSize,
            TextAlignmentOptions alignment,
            Color color)
        {
            GameObject obj = ZombieModeUIHelper.CreateRect(
                name,
                transform,
                anchorMin,
                anchorMax,
                position,
                size,
                pivot);
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            bool stagePanel = name == "StagePanel";
            Image panelBackground = obj.AddComponent<Image>();
            Color panelColor = BossRushHudColors.Surface;
            panelColor.a = stagePanel ? 0.44f : 0.62f;
            panelBackground.color = panelColor;
            BossRushUI.ApplyPanelSkin(panelBackground, 8, BossRushUISkinPart.Card);
            // 与险境角标等常驻 HUD 同一套：深底 + HUD 描边。
            BossRushUI.ApplyPanelStroke(panelBackground, 8, BossRushUISkinPart.Card, BossRushHudColors.Stroke);
            panelBackground.raycastTarget = false;

            GameObject textObject = ZombieModeUIHelper.CreateRect(
                "Text",
                obj.transform,
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero,
                new Vector2(0.5f, 0.5f));
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.offsetMin = stagePanel ? new Vector2(8f, 4f) : new Vector2(2f, 4f);
            textRect.offsetMax = stagePanel ? new Vector2(-8f, -4f) : new Vector2(-2f, -8f);
            TextMeshProUGUI tmp = ZombieModeUIHelper.CreateTMPText(textObject, string.Empty, fontSize, alignment, color);
            tmp.lineSpacing = stagePanel ? 0f : 2f;
            tmp.enableAutoSizing = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            BossRushUIKit.ApplyWorldTextOutline(tmp);
            return tmp;
        }

        private void Update()
        {
            ModBehaviour inst = GetRuntimeOwner();
            if (inst == null)
            {
                return;
            }

            bool hidden = inst.IsZombieModeGamePaused() || BossRushUI.IsOfficialHudHidden() || BossRushUI.IsGamePaused() || global::SceneLoader.IsSceneLoading;
            SetPauseMenuHidden(hidden);
            if (hidden)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;
            inst.TickZombieModeHudForRuntimeModule(this, dt);
            TickCorruptionVisuals(dt);
            TickSynergyStrip();
            TickObjectiveCompass();
        }

        private void TickCorruptionVisuals(float dt)
        {
            float corruption = ZombieModeRuntimeModule.GetUiCorruptionLevel(RunId);
            int tier = ZombieModeRuntimeModule.GetZombieModeCorruptionTier(corruption);
            Color tierColor = ZombieModeRuntimeModule.GetCorruptionTierColor(tier);
            if (topBrushImage != null && topBrushImage.color != tierColor)
            {
                topBrushImage.color = Color.Lerp(topBrushImage.color, tierColor, Mathf.Clamp01(dt * 8f));
            }

            if (corruptionBar != null)
            {
                corruptionBar.SetTarget(true, Mathf.Clamp01(corruption / 100f), tierColor);
                corruptionBar.Tick(dt);
            }

            if (surgeBar != null)
            {
                int current;
                int threshold;
                int bonusPicks;
                ZombieModeRuntimeModule.GetUiSurgeProgress(RunId, out current, out threshold, out bonusPicks);
                float fill = threshold > 0 ? Mathf.Clamp01((float)current / threshold) : 0f;
                Color surgeColor = bonusPicks > 0 ? BossRushHudColors.Accent : BossRushHudColors.SuccessText;
                surgeBar.SetTarget(true, fill, surgeColor);
                surgeBar.Tick(dt);
            }

            if (vignetteGroup != null)
            {
                if (corruption < 50f)
                {
                    if (vignetteGroup.alpha > 0.001f)
                    {
                        vignetteGroup.alpha = Mathf.MoveTowards(vignetteGroup.alpha, 0f, dt * 1.5f);
                    }
                }
                else
                {
                    float severity = Mathf.Clamp01((corruption - 50f) / 50f);
                    float pulse = 0.78f + 0.22f * Mathf.Sin(Time.unscaledTime * 2.2f);
                    vignetteGroup.alpha = severity * 0.56f * pulse;
                }
            }
        }

        private void TickSynergyStrip()
        {
            float now = Time.unscaledTime;
            if (now >= nextSynergyStripCheck)
            {
                nextSynergyStripCheck = now + 0.25f;
                ZombieModeRuntimeModule.GetUiActiveSynergySnapshot(RunId, synergyScratch);
                int count = Mathf.Min(MaxSynergySeals, synergyScratch.Count);
                if (synergyStripRoot != null && synergyStripRoot.activeSelf != (count > 0))
                {
                    synergyStripRoot.SetActive(count > 0);
                }

                for (int i = 0; i < MaxSynergySeals; i++)
                {
                    GameObject slot = sealSlots[i];
                    if (slot == null) continue;
                    bool active = i < count;
                    if (slot.activeSelf != active)
                    {
                        slot.SetActive(active);
                    }
                    if (!active) continue;

                    ZombieModeSynergyHudEntry e = synergyScratch[i];
                    sealGlyphs[i].text = e.ShortSeal ?? string.Empty;
                    sealCounts[i].text = e.Count + "/4";
                    if (e.Count >= ZombieModeSynergyCatalog.Tier2Threshold)
                    {
                        sealBgs[i].color = new Color(BossRushInkColors.Cinnabar.r, BossRushInkColors.Cinnabar.g, BossRushInkColors.Cinnabar.b, 0.92f);
                        sealCounts[i].color = BossRushInkColors.CinnabarText;
                    }
                    else if (e.Count >= ZombieModeSynergyCatalog.Tier1Threshold)
                    {
                        sealBgs[i].color = new Color(BossRushInkColors.Gold.r * 0.45f, BossRushInkColors.Gold.g * 0.35f, 0.10f, 0.90f);
                        sealCounts[i].color = BossRushInkColors.Gold;
                    }
                    else
                    {
                        sealBgs[i].color = new Color(0.18f, 0.16f, 0.17f, 0.76f);
                        sealCounts[i].color = BossRushInkColors.PaperDim;
                    }
                }
            }

            if (synergyText != null && logicalSynergyVisible && hasSynergyContent)
            {
                SetPanelVisible(synergyText, now < synergyFlashUntil);
            }
        }

        private void TickObjectiveCompass()
        {
            if (compassRoot == null || canvasRect == null)
            {
                return;
            }

            Vector3 worldPos;
            string label;
            Color color;
            if (!ZombieModeRuntimeModule.TryGetUiSpatialObjectiveTarget(RunId, out worldPos, out label, out color))
            {
                if (compassRoot.activeSelf) compassRoot.SetActive(false);
                return;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                if (compassRoot.activeSelf) compassRoot.SetActive(false);
                return;
            }

            Vector3 vp = cam.WorldToViewportPoint(worldPos);
            bool behind = vp.z < 0f;
            if (!behind && vp.x >= 0.06f && vp.x <= 0.94f && vp.y >= 0.08f && vp.y <= 0.92f)
            {
                if (compassRoot.activeSelf) compassRoot.SetActive(false);
                return;
            }

            if (behind)
            {
                vp.x = 1f - vp.x;
                vp.y = 1f - vp.y;
            }

            Vector2 canvasSize = canvasRect.sizeDelta;
            if (canvasSize.x <= 1f || canvasSize.y <= 1f)
            {
                canvasSize = new Vector2(1920f, 1080f);
            }

            Vector2 rawPos = new Vector2((vp.x - 0.5f) * canvasSize.x, (vp.y - 0.5f) * canvasSize.y);
            if (Mathf.Approximately(rawPos.sqrMagnitude, 0f))
            {
                rawPos = Vector2.up;
            }

            Vector2 dir = rawPos.normalized;
            float halfW = canvasSize.x * 0.5f - 84f;
            float halfH = canvasSize.y * 0.5f - 84f;
            float scaleX = Mathf.Abs(dir.x) > 0.001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float scaleY = Mathf.Abs(dir.y) > 0.001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            float clampedScale = Mathf.Min(scaleX, scaleY);
            compassRect.anchoredPosition = dir * clampedScale;

            if (compassArrowRect != null)
            {
                float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                compassArrowRect.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
                compassArrowRect.anchoredPosition = dir * 24f;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 origin = player != null ? player.transform.position : cam.transform.position;
            int meters = Mathf.RoundToInt(Vector3.Distance(origin, worldPos));
            if (meters != lastCompassMeters || !string.Equals(label, lastCompassLabel, System.StringComparison.Ordinal))
            {
                lastCompassMeters = meters;
                lastCompassLabel = label;
                compassText.text = string.Format("{0}  {1}m", label, meters);
            }

            BossRushInkSkin.SetFrameColor(compassRoot.transform, color);
            if (!compassRoot.activeSelf) compassRoot.SetActive(true);
        }

        private void OnDestroy()
        {
            ZombieModeCombatVfx.UnregisterHudHost(transform);
            ModBehaviour inst = GetRuntimeOwner();
            if (inst != null)
            {
                inst.CleanupZombieModeHudForRuntimeModule(this);
            }
        }

        internal void SetMainText(string value, bool fitPanel)
        {
            if (mainText != null)
            {
                mainText.text = value ?? string.Empty;
                if (fitPanel)
                {
                    FitPanelHeight(mainText, 124f, 54f);
                }
            }
        }

        internal void SetSafeZoneText(string value, bool fitPanel)
        {
            if (safeZoneText != null)
            {
                safeZoneText.text = value ?? string.Empty;
                if (fitPanel)
                {
                    FitPanelHeight(safeZoneText, 44f, 18f);
                }
            }
        }

        internal void SetSafeZonePanelVisible(bool visible)
        {
            SetPanelVisible(safeZoneText, visible);
        }

        internal void SetSynergyText(string value, bool fitPanel)
        {
            if (synergyText != null)
            {
                synergyText.text = value ?? string.Empty;
                hasSynergyContent = !string.IsNullOrEmpty(value);
                if (hasSynergyContent)
                {
                    synergyFlashUntil = Time.unscaledTime + 4.5f;
                }
                if (fitPanel)
                {
                    FitPanelHeight(synergyText, 40f, 16f);
                }
            }
        }

        internal void SetSynergyPanelVisible(bool visible)
        {
            logicalSynergyVisible = visible;
            bool expand = visible && hasSynergyContent && Time.unscaledTime < synergyFlashUntil;
            SetPanelVisible(synergyText, expand);
        }

        internal void SetSafeZoneColor(Color value)
        {
            if (safeZoneText != null)
            {
                safeZoneText.color = value;
            }
        }

        internal void SetStageText(string value)
        {
            if (stageText != null)
            {
                stageText.text = value ?? string.Empty;
            }
        }

        internal void SetPurificationGainText(string value)
        {
            if (gainText != null)
            {
                gainText.text = value ?? string.Empty;
            }
        }

        internal void SetPurificationGainAlpha(float alpha)
        {
            if (gainGroup != null)
            {
                gainGroup.alpha = alpha;
            }
        }

        internal void TickBars(int kills, int killTarget, float beaconFill, float preparationTimer, float preparationTotal, float deltaTime)
        {
            if (killBar != null)
            {
                bool showKills = killTarget > 0;
                killBar.SetTarget(showKills, showKills ? (float)kills / killTarget : 0f, BossRushHudColors.Accent);
                killBar.Tick(deltaTime);
            }

            if (stageBar == null)
            {
                return;
            }

            if (beaconFill >= 0f)
            {
                stageBar.SetTarget(true, beaconFill, BossRushHudColors.Accent);
            }
            else if (preparationTimer > 0f && preparationTotal > 0f)
            {
                bool closing = preparationTimer <= ZombieModeTuning.SafeZoneFlashStartSeconds;
                stageBar.SetTarget(true, preparationTimer / preparationTotal, closing ? BossRushHudColors.WarningText : BossRushHudColors.Accent);
            }
            else
            {
                stageBar.SetTarget(false, 0f, BossRushHudColors.Accent);
            }
            stageBar.Tick(deltaTime);
        }

        private static void SetPanelVisible(TextMeshProUGUI target, bool visible)
        {
            if (target != null && target.transform.parent != null && target.transform.parent.gameObject.activeSelf != visible)
            {
                target.transform.parent.gameObject.SetActive(visible);
            }
        }

        private ModBehaviour GetRuntimeOwner()
        {
            ModBehaviour inst = owner;
            if (inst == null)
            {
                inst = ModBehaviour.Instance;
                owner = inst;
            }
            return inst;
        }

        private void SetPauseMenuHidden(bool hidden)
        {
            ModBehaviour inst = GetRuntimeOwner();
            if (inst == null || !inst.SetZombieModeHudVisibilityForRuntimeModule(this, hidden))
            {
                return;
            }
            if (canvas != null)
            {
                canvas.enabled = !hidden;
            }
        }
    }
}
