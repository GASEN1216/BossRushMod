// ============================================================================
// ZombieModeCombatVfx.cs - 丧尸模式世界与战斗表现特效（零玩法耦合）
// ============================================================================
// 模块说明：
//   1. 波次水墨书法横幅（挂载在 HUD 画布内，复用官方隐藏与暂停门控，配战鼓/庙钟）。
//   2. 精英/首领死亡与异变过载地面冲击波环（硬上限 <= 12 并发，零阴影、零碰撞）。
//   3. 7 系羁绊受击微星火（硬上限 <= 16 并发，同系 0.08 s 节流，共享 Quad Mesh）。
//   4. 波次目标双层发光冲天光柱与脉冲扩散地面环。
// ============================================================================

using System;
using System.Collections.Generic;
using BossRush.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal static class ZombieModeCombatVfx
    {
        private const int MaxShockwaves = 12;
        private const int MaxLineageSparks = 16;
        private const float SparkCooldownSeconds = 0.08f;

        private static Transform hudOverlayParent;
        private static GameObject activeBannerRoot;
        private static Mesh sparkQuadMesh;
        private static readonly List<GameObject> activeShockwaves = new List<GameObject>(MaxShockwaves);
        private static readonly List<GameObject> activeSparks = new List<GameObject>(MaxLineageSparks);
        private static readonly float[] lastSparkByLineage = new float[8];

        internal static void RegisterHudHost(Transform hudRoot)
        {
            hudOverlayParent = hudRoot;
        }

        internal static void UnregisterHudHost(Transform hudRoot)
        {
            if (hudOverlayParent == hudRoot)
            {
                hudOverlayParent = null;
                if (activeBannerRoot != null)
                {
                    Object.Destroy(activeBannerRoot);
                    activeBannerRoot = null;
                }
            }
        }

        internal static void ShowWaveCalligraphyBanner(
            bool bossWave,
            bool milestoneWave,
            string title,
            string subtitle)
        {
            if (hudOverlayParent == null || string.IsNullOrEmpty(title))
            {
                return;
            }

            try
            {
                if (activeBannerRoot != null)
                {
                    Object.Destroy(activeBannerRoot);
                    activeBannerRoot = null;
                }

                GameObject root = ZombieModeUIHelper.CreateRect(
                    "ZombieMode_CalligraphyWaveBanner",
                    hudOverlayParent,
                    new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f),
                    new Vector2(0f, -150f),
                    new Vector2(780f, 128f),
                    new Vector2(0.5f, 0.5f));
                root.transform.SetAsLastSibling();
                activeBannerRoot = root;

                CanvasGroup group = root.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.blocksRaycasts = false;
                group.interactable = false;

                // 墨笔横卷底衬
                GameObject underlayGo = ZombieModeUIHelper.CreateRect(
                    "InkUnderlay",
                    root.transform,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(740f, 96f));
                Image underlay = underlayGo.AddComponent<Image>();
                underlay.sprite = BossRushInkSkin.GetBrushSprite();
                underlay.type = Image.Type.Sliced;
                underlay.pixelsPerUnitMultiplier = 0.72f;
                Color baseTint = bossWave
                    ? new Color(0.18f, 0.03f, 0.03f, 0.90f)
                    : (milestoneWave ? new Color(0.16f, 0.11f, 0.04f, 0.88f) : new Color(0.02f, 0.018f, 0.015f, 0.86f));
                underlay.color = baseTint;
                underlay.raycastTarget = false;

                Color accentColor = bossWave
                    ? BossRushInkColors.Cinnabar
                    : BossRushInkColors.Gold;

                // 主标题（宣纸米白 / 首领微朱金）
                TextMeshProUGUI titleTmp = ZombieModeUIHelper.CreateText(
                    "BannerTitle",
                    root.transform,
                    title,
                    34f,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 16f),
                    new Vector2(680f, 54f),
                    TextAlignmentOptions.Center,
                    BossRushInkColors.Paper);
                titleTmp.fontStyle = FontStyles.Bold;
                titleTmp.characterSpacing = BossRushInkWidgets.IsMostlyLatin(title) ? 4f : 18f;
                titleTmp.enableAutoSizing = true;
                titleTmp.fontSizeMin = 22f;
                titleTmp.fontSizeMax = 34f;
                BossRushUI.ApplyGameFont(titleTmp);
                BossRushUIKit.ApplyWorldTextOutline(titleTmp);

                // 金砂横画（随横幅展出从左向右写开）
                float strokeWidth = Mathf.Clamp(titleTmp.GetPreferredValues(title).x + 64f, 220f, 540f);
                RectTransform stroke = BossRushInkSkin.CreateBrushStroke(
                    root.transform,
                    "BannerStroke",
                    new Vector2(strokeWidth, 8f),
                    new Vector2(0f, -14f),
                    accentColor);
                BossRushInkSkin.PlayBrushWrite(stroke, 0.08f, 0.38f);

                // 两侧雕刻方印
                string sealGlyph = L10n.T(bossWave
                    ? "BossRush_ZombieMode_Banner_SealBoss"
                    : (milestoneWave ? "BossRush_ZombieMode_Banner_SealMilestone" : "BossRush_ZombieMode_Banner_SealWave"));
                RectTransform seal = BossRushInkWidgets.CreateSealBadge(
                    root.transform,
                    sealGlyph,
                    44f,
                    bossWave ? BossRushInkColors.Cinnabar : BossRushInkParchmentColors.Bronze,
                    new Vector2(-strokeWidth * 0.5f - 36f, 14f),
                    -7f,
                    false);
                if (seal != null)
                {
                    BossRushInkSkin.StampSeal(seal, null, 0.14f, false);
                }

                if (!string.IsNullOrEmpty(subtitle))
                {
                    TextMeshProUGUI subTmp = ZombieModeUIHelper.CreateText(
                        "BannerSubtitle",
                        root.transform,
                        subtitle,
                        15f,
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0.5f, 0.5f),
                        new Vector2(0f, -34f),
                        new Vector2(680f, 26f),
                        TextAlignmentOptions.Center,
                        BossRushInkColors.Gold);
                    subTmp.enableAutoSizing = true;
                    subTmp.fontSizeMin = 12f;
                    subTmp.fontSizeMax = 15f;
                    BossRushUI.ApplyGameFont(subTmp);
                    BossRushUIKit.ApplyWorldTextOutline(subTmp);
                }

                ZombieModeWaveBannerFx fx = root.AddComponent<ZombieModeWaveBannerFx>();
                fx.Initialize(group, root.GetComponent<RectTransform>());
                BossRushInkSkin.PlaySfx(bossWave || milestoneWave ? BossRushInkSkin.SfxTempleBell : BossRushInkSkin.SfxWarDrum);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] ShowWaveCalligraphyBanner failed: " + e.Message);
            }
        }

        internal static void SpawnDeathShockwave(
            int runId,
            Vector3 position,
            bool isBoss,
            Color tintColor)
        {
            try
            {
                while (activeShockwaves.Count >= MaxShockwaves)
                {
                    GameObject oldest = activeShockwaves[0];
                    activeShockwaves.RemoveAt(0);
                    if (oldest != null)
                    {
                        Object.Destroy(oldest);
                    }
                }

                PruneDeadEntries(activeShockwaves);

                GameObject root = new GameObject(isBoss ? "ZombieMode_BossShockwave" : "ZombieMode_EliteShockwave");
                root.transform.position = position + Vector3.up * 0.07f;

                Material mat = ZombieModeZoneVisuals.GetDiskMaterial();
                if (mat == null)
                {
                    Object.Destroy(root);
                    return;
                }

                GameObject ringGo = new GameObject("OuterRing");
                ringGo.transform.SetParent(root.transform, false);
                ringGo.AddComponent<MeshFilter>().sharedMesh = ZombieModeZoneVisuals.GetDiskMesh();
                MeshRenderer ringRenderer = ringGo.AddComponent<MeshRenderer>();
                ringRenderer.sharedMaterial = mat;
                ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ringRenderer.receiveShadows = false;
                ZombieModeZoneVisuals.SetColor(ringRenderer, tintColor);

                LineRenderer pillar = null;
                if (isBoss)
                {
                    Material beamMat = ZombieModeZoneVisuals.GetRingMaterial();
                    if (beamMat != null)
                    {
                        GameObject pillarGo = new GameObject("SoulPillar");
                        pillarGo.transform.SetParent(root.transform, false);
                        pillar = pillarGo.AddComponent<LineRenderer>();
                        pillar.useWorldSpace = false;
                        pillar.positionCount = 2;
                        pillar.widthMultiplier = 0.85f;
                        pillar.sharedMaterial = beamMat;
                        pillar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        pillar.receiveShadows = false;
                        pillar.startColor = tintColor;
                        pillar.endColor = new Color(tintColor.r, tintColor.g, tintColor.b, 0f);
                        pillar.SetPosition(0, Vector3.zero);
                        pillar.SetPosition(1, Vector3.up * 16f);
                    }

                    BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxEmberFlare);
                }

                ZombieModeShockwaveFx fx = root.AddComponent<ZombieModeShockwaveFx>();
                fx.Initialize(
                    runId,
                    ringGo.transform,
                    ringRenderer,
                    pillar,
                    tintColor,
                    isBoss ? 1.4f : 0.8f,
                    isBoss ? 11.5f : 5.4f,
                    isBoss ? 0.62f : 0.40f);
                activeShockwaves.Add(root);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] SpawnDeathShockwave failed: " + e.Message);
            }
        }

        internal static void SpawnSurgeOverchargeBurst(int runId, Vector3 playerPosition)
        {
            SpawnDeathShockwave(runId, playerPosition, true, BossRushInkColors.Gold);
            BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxSoulRise);
        }

        internal static void TrySpawnLineageHitSpark(int runId, Vector3 position, ZombieModeOptionRuntimeState options)
        {
            if (options == null || options.SynergyCounts == null)
            {
                return;
            }

            ZombieModeSynergyLineage dominant = ZombieModeSynergyLineage.None;
            int bestCount = 0;
            for (int i = 1; i < options.SynergyCounts.Length; i++)
            {
                int c = options.SynergyCounts[i];
                if (c > bestCount)
                {
                    bestCount = c;
                    dominant = (ZombieModeSynergyLineage)i;
                }
            }

            if (dominant == ZombieModeSynergyLineage.None || bestCount <= 0)
            {
                return;
            }

            int idx = (int)dominant;
            float now = Time.unscaledTime;
            if (idx > 0 && idx < lastSparkByLineage.Length && now - lastSparkByLineage[idx] < SparkCooldownSeconds)
            {
                return;
            }

            if (idx > 0 && idx < lastSparkByLineage.Length)
            {
                lastSparkByLineage[idx] = now;
            }

            try
            {
                PruneDeadEntries(activeSparks);
                Material mat = BossRushFxMaterials.Get(BossRushFxBlend.Additive);
                if (mat == null)
                {
                    return;
                }

                GameObject go = AcquireLineageSpark(mat);
                if (go == null)
                {
                    return;
                }

                go.transform.position = position + Vector3.up * 0.75f;
                go.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                MeshRenderer renderer = go.GetComponent<MeshRenderer>();
                ZombieModeLineageSparkFx fx = go.GetComponent<ZombieModeLineageSparkFx>();
                if (renderer == null || fx == null)
                {
                    return;
                }

                Color color = ZombieModeSynergyCatalog.GetLineageBadgeColor(dominant);
                color.a = bestCount >= ZombieModeSynergyCatalog.Tier2Threshold ? 0.92f : 0.72f;
                ZombieModeZoneVisuals.SetColor(renderer, color);
                fx.Initialize(runId, renderer, color, bestCount >= ZombieModeSynergyCatalog.Tier2Threshold ? 1.35f : 0.95f);
                go.SetActive(true);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] TrySpawnLineageHitSpark failed: " + e.Message);
            }
        }

        // 命中火花最多 16 个循环复用：放完的火花只停用不销毁，持续开火时不再反复新建对象。
        private static GameObject AcquireLineageSpark(Material mat)
        {
            for (int i = 0; i < activeSparks.Count; i++)
            {
                GameObject pooled = activeSparks[i];
                if (pooled != null && !pooled.activeSelf)
                {
                    activeSparks.RemoveAt(i);
                    activeSparks.Add(pooled);
                    return pooled;
                }
            }

            if (activeSparks.Count >= MaxLineageSparks)
            {
                GameObject oldest = activeSparks[0];
                activeSparks.RemoveAt(0);
                activeSparks.Add(oldest);
                return oldest;
            }

            GameObject go = new GameObject("ZombieMode_LineageSpark");
            go.SetActive(false);
            go.AddComponent<MeshFilter>().sharedMesh = GetSparkQuadMesh();
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.AddComponent<ZombieModeLineageSparkFx>();
            activeSparks.Add(go);
            return go;
        }

        private static Mesh GetSparkQuadMesh()
        {
            if (sparkQuadMesh != null)
            {
                return sparkQuadMesh;
            }

            Mesh mesh = new Mesh();
            mesh.name = "ZombieMode_HitSparkQuad";
            mesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0f, -0.5f, -0.5f), new Vector3(0f, 0.5f, -0.5f),
                new Vector3(0f, 0.5f, 0.5f), new Vector3(0f, -0.5f, 0.5f)
            };
            mesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            Color32 white = new Color32(255, 255, 255, 255);
            mesh.colors32 = new Color32[] { white, white, white, white, white, white, white, white };
            mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            mesh.RecalculateBounds();
            mesh.hideFlags = HideFlags.HideAndDontSave;
            sparkQuadMesh = mesh;
            return sparkQuadMesh;
        }

        private static void PruneDeadEntries(List<GameObject> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null)
                {
                    list.RemoveAt(i);
                }
            }
        }

        internal static void ResetStaticCaches()
        {
            hudOverlayParent = null;
            if (activeBannerRoot != null)
            {
                Object.Destroy(activeBannerRoot);
                activeBannerRoot = null;
            }

            for (int i = activeShockwaves.Count - 1; i >= 0; i--)
            {
                if (activeShockwaves[i] != null) Object.Destroy(activeShockwaves[i]);
            }
            activeShockwaves.Clear();

            for (int i = activeSparks.Count - 1; i >= 0; i--)
            {
                if (activeSparks[i] != null) Object.Destroy(activeSparks[i]);
            }
            activeSparks.Clear();

            if (sparkQuadMesh != null)
            {
                Object.Destroy(sparkQuadMesh);
                sparkQuadMesh = null;
            }
            Array.Clear(lastSparkByLineage, 0, lastSparkByLineage.Length);
        }
    }

    internal sealed class ZombieModeWaveBannerFx : MonoBehaviour
    {
        private const float FadeInSeconds = 0.28f;
        private const float HoldSeconds = 1.90f;
        private const float FadeOutSeconds = 0.46f;

        private CanvasGroup group;
        private RectTransform rect;
        private float elapsed;

        internal void Initialize(CanvasGroup canvasGroup, RectTransform targetRect)
        {
            group = canvasGroup;
            rect = targetRect;
            elapsed = 0f;
            if (rect != null)
            {
                rect.anchoredPosition = new Vector2(0f, -126f);
            }
        }

        private void Update()
        {
            if (BossRushUI.IsGamePaused())
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            elapsed += dt;
            if (elapsed <= FadeInSeconds)
            {
                float t = BossRushUI.EaseOut(elapsed / FadeInSeconds);
                if (group != null) group.alpha = t;
                if (rect != null) rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-126f, -150f, t));
                return;
            }

            if (elapsed <= FadeInSeconds + HoldSeconds)
            {
                if (group != null) group.alpha = 1f;
                return;
            }

            float outT = (elapsed - FadeInSeconds - HoldSeconds) / FadeOutSeconds;
            if (outT >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            if (group != null)
            {
                group.alpha = 1f - BossRushUI.SmoothStep(outT);
            }
            if (rect != null)
            {
                rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-150f, -162f, outT));
            }
        }
    }

    internal sealed class ZombieModeShockwaveFx : MonoBehaviour
    {
        private int runId;
        private Transform ringTransform;
        private MeshRenderer ringRenderer;
        private LineRenderer pillarRenderer;
        private Color baseColor;
        private float startDiameter;
        private float endDiameter;
        private float duration;
        private float elapsed;

        internal void Initialize(
            int targetRunId,
            Transform ring,
            MeshRenderer renderer,
            LineRenderer pillar,
            Color tint,
            float fromDiameter,
            float toDiameter,
            float lifeSeconds)
        {
            runId = targetRunId;
            ringTransform = ring;
            ringRenderer = renderer;
            pillarRenderer = pillar;
            baseColor = tint;
            startDiameter = fromDiameter;
            endDiameter = toDiameter;
            duration = Mathf.Max(0.15f, lifeSeconds);
            elapsed = 0f;
            ApplyFrame(0f);
        }

        private void Update()
        {
            if (BossRushUI.IsGamePaused())
            {
                return;
            }

            if (ZombieModeRuntimeModule.ActiveRunIdForVfx != runId)
            {
                Destroy(gameObject);
                return;
            }

            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = elapsed / duration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            ApplyFrame(t);
        }

        private void ApplyFrame(float t)
        {
            float eased = BossRushUI.EaseOut(t);
            float diameter = Mathf.Lerp(startDiameter, endDiameter, eased);
            if (ringTransform != null)
            {
                ringTransform.localScale = new Vector3(diameter, 1f, diameter);
            }

            float alpha = baseColor.a * (1f - BossRushUI.SmoothStep(t));
            if (ringRenderer != null)
            {
                ZombieModeZoneVisuals.SetColor(ringRenderer, new Color(baseColor.r, baseColor.g, baseColor.b, alpha));
            }

            if (pillarRenderer != null)
            {
                pillarRenderer.widthMultiplier = Mathf.Lerp(1.05f, 0.15f, eased);
                pillarRenderer.startColor = new Color(baseColor.r, baseColor.g, baseColor.b, alpha * 0.9f);
                pillarRenderer.endColor = new Color(baseColor.r, baseColor.g, baseColor.b, 0f);
            }
        }
    }

    internal sealed class ZombieModeLineageSparkFx : MonoBehaviour
    {
        private const float Duration = 0.20f;

        private int runId;
        private MeshRenderer rendererRef;
        private Color baseColor;
        private float maxScale;
        private float elapsed;

        internal void Initialize(int targetRunId, MeshRenderer targetRenderer, Color tint, float scale)
        {
            runId = targetRunId;
            rendererRef = targetRenderer;
            baseColor = tint;
            maxScale = scale;
            elapsed = 0f;
            transform.localScale = new Vector3(0.28f, 0.28f, 0.28f);
        }

        private void Update()
        {
            if (BossRushUI.IsGamePaused())
            {
                return;
            }

            if (ZombieModeRuntimeModule.ActiveRunIdForVfx != runId)
            {
                gameObject.SetActive(false);
                return;
            }

            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = elapsed / Duration;
            if (t >= 1f)
            {
                gameObject.SetActive(false);
                return;
            }

            float eased = BossRushUI.EaseOut(t);
            float s = Mathf.Lerp(0.28f, maxScale, eased);
            transform.localScale = new Vector3(s, s, s);

            Camera cam = Camera.main;
            if (cam != null)
            {
                transform.LookAt(cam.transform);
            }

            if (rendererRef != null)
            {
                float alpha = baseColor.a * (1f - BossRushUI.SmoothStep(t));
                ZombieModeZoneVisuals.SetColor(rendererRef, new Color(baseColor.r, baseColor.g, baseColor.b, alpha));
            }
        }
    }

    /// <summary>波次空间目标冲天双层光柱与地面脉冲环。</summary>
    internal sealed class ZombieModeObjectiveBeaconPulse : MonoBehaviour
    {
        private LineRenderer coreBeam;
        private LineRenderer haloBeam;
        private LineRenderer pulseRing;
        private Color baseColor;
        private float baseRadius;
        private float phase;

        internal void Initialize(LineRenderer core, LineRenderer halo, LineRenderer pulse, Color color, float radius)
        {
            coreBeam = core;
            haloBeam = halo;
            pulseRing = pulse;
            baseColor = color;
            baseRadius = Mathf.Max(1f, radius);
            phase = 0f;
        }

        private void Update()
        {
            if (BossRushUI.IsGamePaused())
            {
                return;
            }

            phase += Time.unscaledDeltaTime * 0.72f;
            if (phase >= 1f)
            {
                phase -= Mathf.Floor(phase);
            }

            float breathe = 0.78f + 0.22f * Mathf.Sin(phase * Mathf.PI * 2f);
            if (coreBeam != null)
            {
                coreBeam.widthMultiplier = 0.26f * breathe;
                coreBeam.startColor = baseColor;
                coreBeam.endColor = new Color(baseColor.r, baseColor.g, baseColor.b, 0.04f);
            }

            if (haloBeam != null)
            {
                haloBeam.widthMultiplier = 0.92f + 0.18f * breathe;
                haloBeam.startColor = new Color(baseColor.r, baseColor.g, baseColor.b, 0.34f * breathe);
                haloBeam.endColor = new Color(baseColor.r, baseColor.g, baseColor.b, 0f);
            }

            if (pulseRing != null)
            {
                float eased = BossRushUI.EaseOut(phase);
                float scale = Mathf.Lerp(0.32f, 1.05f, eased);
                pulseRing.transform.localScale = new Vector3(scale, 1f, scale);
                Color ringC = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - eased));
                pulseRing.startColor = ringC;
                pulseRing.endColor = ringC;
            }
        }
    }
}
