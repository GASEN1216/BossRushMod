// ============================================================================
// RaidTierHellfireVfx.cs - 顶档（Ⅻ 炼狱）地图角标、命令条与选档框的暗红墨晕 + 缓升余烬
// ============================================================================
// 设计要求：顶档时冒地狱火（暗红炭晕 + 低频热浪 + 缓升余烬，慢而沉、不弹跳）。
// 低档与游戏暂停时零开销早返；完全复用共享发光 / 墨晕 Sprite。
// ============================================================================

using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class RaidTierHellfireUiFx : MonoBehaviour
    {
        private const int EmberCount = 12;

        private Image sootBlot;
        private Image heatGlow;
        private readonly Image[] embers = new Image[EmberCount];
        private readonly float[] phases = new float[EmberCount];
        private readonly float[] speeds = new float[EmberCount];
        private readonly float[] xOffsets = new float[EmberCount];
        private bool running;
        private float width = 120f;
        private float height = 44f;

        internal static RaidTierHellfireUiFx Ensure(Transform parent, float w, float h)
        {
            if (parent == null) return null;
            RaidTierHellfireUiFx existing = parent.GetComponentInChildren<RaidTierHellfireUiFx>(true);
            if (existing != null)
            {
                existing.width = Mathf.Max(40f, w);
                existing.height = Mathf.Max(20f, h);
                return existing;
            }

            GameObject go = new GameObject("RaidTier_HellfireFx", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.transform.SetAsFirstSibling();

            RaidTierHellfireUiFx fx = go.AddComponent<RaidTierHellfireUiFx>();
            fx.width = Mathf.Max(40f, w);
            fx.height = Mathf.Max(20f, h);
            fx.BuildVisuals();
            fx.SetActive(false);
            return fx;
        }

        private void BuildVisuals()
        {
            Sprite glowSprite = BossRushInkSkin.GetGlowSprite();
            Sprite blotSprite = BossRushInkSkin.GetBlotSprite();

            GameObject blotGo = new GameObject("SootBlot", typeof(RectTransform), typeof(Image));
            blotGo.transform.SetParent(transform, false);
            RectTransform blotRt = blotGo.GetComponent<RectTransform>();
            blotRt.anchorMin = new Vector2(0f, 0f);
            blotRt.anchorMax = new Vector2(1f, 0.45f);
            blotRt.offsetMin = new Vector2(-10f, -6f);
            blotRt.offsetMax = new Vector2(10f, 8f);
            sootBlot = blotGo.GetComponent<Image>();
            sootBlot.sprite = blotSprite;
            sootBlot.color = new Color(0.28f, 0.035f, 0.030f, 0.24f);
            sootBlot.raycastTarget = false;

            GameObject heatGo = new GameObject("HeatGlow", typeof(RectTransform), typeof(Image));
            heatGo.transform.SetParent(transform, false);
            RectTransform heatRt = heatGo.GetComponent<RectTransform>();
            heatRt.anchorMin = new Vector2(0f, 0f);
            heatRt.anchorMax = new Vector2(1f, 0.56f);
            heatRt.offsetMin = new Vector2(-6f, -4f);
            heatRt.offsetMax = new Vector2(6f, 6f);
            heatGlow = heatGo.GetComponent<Image>();
            heatGlow.sprite = glowSprite;
            heatGlow.color = new Color(0.54f, 0.09f, 0.06f, 0.34f);
            heatGlow.raycastTarget = false;

            for (int i = 0; i < EmberCount; i++)
            {
                GameObject eGo = new GameObject("Ember_" + i, typeof(RectTransform), typeof(Image));
                eGo.transform.SetParent(transform, false);
                RectTransform ert = eGo.GetComponent<RectTransform>();
                ert.anchorMin = new Vector2(0.5f, 0f);
                ert.anchorMax = new Vector2(0.5f, 0f);
                float sz = 3.5f + (i % 4) * 1.4f;
                ert.sizeDelta = new Vector2(sz, sz);
                Image img = eGo.GetComponent<Image>();
                img.sprite = glowSprite;
                img.color = i % 2 == 0
                    ? new Color(1f, 0.56f, 0.22f, 0.65f)
                    : new Color(0.76f, 0.14f, 0.09f, 0.58f);
                img.raycastTarget = false;

                embers[i] = img;
                phases[i] = (i + 0.31f) / EmberCount;
                speeds[i] = 0.20f + (i % 4) * 0.045f;
                xOffsets[i] = (i % 2 == 0 ? 1f : -1f) * (0.08f + ((i * 0.095f) % 0.38f));
            }
        }

        internal void SetActive(bool active)
        {
            running = active;
            if (gameObject != null && gameObject.activeSelf != active)
            {
                gameObject.SetActive(active);
            }
            enabled = active;
        }

        private void Update()
        {
            if (!running) return;
            if (BossRushUI.IsGamePaused()) return;

            float t = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (sootBlot != null)
            {
                float sootAlpha = 0.22f + 0.07f * Mathf.Sin(t * 0.85f);
                sootBlot.color = new Color(0.28f, 0.035f, 0.030f, Mathf.Clamp(sootAlpha, 0.14f, 0.32f));
            }

            if (heatGlow != null)
            {
                float wave = 0.27f + 0.12f * Mathf.Sin(t * 1.35f) + 0.05f * Mathf.Cos(t * 2.1f);
                heatGlow.color = new Color(0.54f, 0.09f, 0.06f, Mathf.Clamp(wave, 0.14f, 0.44f));
            }

            for (int i = 0; i < EmberCount; i++)
            {
                Image img = embers[i];
                if (img == null) continue;
                phases[i] += dt * speeds[i];
                if (phases[i] >= 1f) phases[i] -= Mathf.Floor(phases[i]);

                float p = phases[i];
                float y = p * (height * 0.92f + 12f);
                float drift = Mathf.Sin(t * 0.85f + i * 1.55f) * 6.5f;
                float x = xOffsets[i] * width + drift;
                img.rectTransform.anchoredPosition = new Vector2(x, y);

                float scale = 0.75f + 0.4f * Mathf.Sin(p * Mathf.PI);
                img.rectTransform.localScale = new Vector3(scale, scale, 1f);

                float alpha = p < 0.22f ? (p / 0.22f) : (1f - (p - 0.22f) / 0.78f);
                bool warmAmber = (i % 2 == 0) && p < 0.55f;
                img.color = warmAmber
                    ? new Color(1f, 0.56f, 0.22f, Mathf.Clamp01(alpha * 0.72f))
                    : new Color(0.76f, 0.14f, 0.09f, Mathf.Clamp01(alpha * 0.60f));
            }
        }
    }
}
