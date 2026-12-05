// ============================================================================
// BeastHollowWarp.cs - 被卷进去：把眼前的画面拧成漩涡吸进中心，到了地方再原样拧开
// ============================================================================
// 拍一帧镜头画面铺满屏幕，用一张细网格改采样坐标来扭，纯 UI 网格，不带着色器。画面被吸完后是一片黑，搭景就藏在这段黑里。
// 用不受暂停影响的时间；期间由会话占住输入。
// ============================================================================

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class BeastHollowWarp : IDisposable
    {
        private const float InSeconds = 1.9f, OutSeconds = 1.5f;
        private readonly Canvas canvas;
        private readonly BeastHollowWarpGraphic swirl;
        private RenderTexture frame;

        internal BeastHollowWarp()
        {
            canvas = BossRushUI.CreateCanvasRoot("BossRush_HollowWarp", BossRushUILayers.Cutscene, false);
            UnityEngine.Object.DontDestroyOnLoad(canvas.gameObject);
            Fill(new GameObject("Black").AddComponent<Image>()).color = Color.black;
            swirl = (BeastHollowWarpGraphic)Fill(new GameObject("Swirl").AddComponent<BeastHollowWarpGraphic>());
            canvas.gameObject.SetActive(false);
        }

        private Graphic Fill(Graphic graphic)
        {
            graphic.raycastTarget = false;
            graphic.rectTransform.SetParent(canvas.transform, false);
            graphic.rectTransform.anchorMin = Vector2.zero;
            graphic.rectTransform.anchorMax = Vector2.one;
            graphic.rectTransform.offsetMin = graphic.rectTransform.offsetMax = Vector2.zero;
            return graphic;
        }

        /// <summary>卷进去，停在全黑。</summary>
        internal IEnumerator In()
        {
            Capture();
            canvas.gameObject.SetActive(true);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / InSeconds)
            {
                swirl.Set(t * t * (3f - 2f * t));
                yield return null;
            }
            swirl.Set(1f);
        }

        /// <summary>从全黑拧开成现在镜头里的画面。</summary>
        internal IEnumerator Out()
        {
            Capture();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / OutSeconds)
            {
                float k = 1f - t;
                swirl.Set(k * k * k);
                yield return null;
            }
            canvas.gameObject.SetActive(false);
        }

        private void Capture()
        {
            Camera camera = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : Camera.main;
            if (frame == null) frame = new RenderTexture(Screen.width, Screen.height, 24) { name = "BossRush_HollowWarp" };
            swirl.Frame = frame;
            if (camera == null) return;
            RenderTexture before = camera.targetTexture;
            camera.targetTexture = frame;
            try { camera.Render(); }
            finally { camera.targetTexture = before; }
        }

        public void Dispose()
        {
            if (canvas != null) UnityEngine.Object.Destroy(canvas.gameObject);
            if (frame != null)
            {
                frame.Release();
                UnityEngine.Object.Destroy(frame);
            }
            frame = null;
        }
    }

    internal sealed class BeastHollowWarpGraphic : MaskableGraphic
    {
        private const int Columns = 72, Rows = 40;
        private float amount;
        internal Texture Frame;

        public override Texture mainTexture { get { return Frame != null ? Frame : s_WhiteTexture; } }

        internal void Set(float value)
        {
            amount = value;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float aspect = rect.height > 0f ? rect.width / rect.height : 1.78f, far = 0.5f * Mathf.Sqrt(aspect * aspect + 1f);
            // 越靠中心拧得越狠；后半段整张画面往里缩，缩出去的地方是黑的。
            float turn = amount * amount * 9f, pull = 1f + Mathf.Pow(amount, 2.6f) * 11f, dim = 1f - Mathf.Pow(amount, 5f);
            for (int j = 0; j <= Rows; j++)
                for (int i = 0; i <= Columns; i++)
                {
                    float u = i / (float)Columns, v = j / (float)Rows;
                    float x = (u - 0.5f) * aspect, y = v - 0.5f, near = 1f - Mathf.Sqrt(x * x + y * y) / far;
                    float a = turn * near * near, scale = Mathf.Lerp(1f, pull, 1f - near * 0.55f);
                    float sx = (x * Mathf.Cos(a) - y * Mathf.Sin(a)) * scale / aspect, sy = (x * Mathf.Sin(a) + y * Mathf.Cos(a)) * scale;
                    float edge = Mathf.Max(Mathf.Abs(sx), Mathf.Abs(sy));
                    float light = dim * Mathf.Clamp01((0.5f - edge) / 0.04f + (amount <= 0f ? 1f : 0f));
                    // 吸到深处时泛一层冷光。
                    Color tint = Color.Lerp(Color.white, new Color(0.62f, 0.86f, 1f), amount * near);
                    vh.AddVert(new Vector3(rect.x + rect.width * u, rect.y + rect.height * v), new Color(tint.r * light, tint.g * light, tint.b * light, 1f),
                        new Vector2(sx + 0.5f, sy + 0.5f));
                }
            for (int j = 0; j < Rows; j++)
                for (int i = 0; i < Columns; i++)
                {
                    int a = j * (Columns + 1) + i, b = a + Columns + 1;
                    vh.AddTriangle(a, b, b + 1);
                    vh.AddTriangle(a, b + 1, a + 1);
                }
        }
    }
}
