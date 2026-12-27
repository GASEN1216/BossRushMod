// ============================================================================
// BossRushPaperSheet.cs - 面板的天空岛纸底：一张撕边纸，上面铺着淡淡的岛和云海
// ============================================================================
// 模块说明：
//   2026-12-03 owner：金边嫌土，换成天空岛的亮调子，背景自然铺满、不为图留空，也不动界面布局。
//   面板（Panel 档）在共享库套描边时顺带挂上这一层（BossRushInkTheme.TryApplyFrame / BossRushInkSkin.ApplyInkPanel），
//   调用方一行不改。卡片、按钮的纸面是九宫格贴图（BossRushInkSkin.GetPaperSprite），不走这里。
//
//   【为什么用网格而不是贴图】撕边要沿着整条边起伏。九宫格会把中段拉长，大面板的边变成长条波浪、小弹窗又挤成锯齿；
//   网格按画布单位取样，多大的面板撕口都一样细。投影、白边、底画合成一次绘制，尺寸不变就不重建。
//   底画按「铺满、不变形」取景，小弹窗只取顶上的天空和远岛，不会把整幅岛缩成一团。
//   缺图时退成同色系的天空到云海渐变，界面照常可用。
// ============================================================================

using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    [RequireComponent(typeof(CanvasRenderer))]   // 这版 UGUI 的 Graphic 不自带，缺了就什么都画不出来
    internal sealed class BossRushPaperSheet : MaskableGraphic
    {
        internal const string LayerName = "PaperSheet";
        private const string ArtPath = "Assets/ui/SkyIsland/skyisland_paper.png";

        /// <summary>撕口取样间隔（画布单位）。</summary>
        private const float Step = 6f;
        /// <summary>纸往外多铺的平均宽度：盖住底下那块 Image 的边。</summary>
        private const float Overhang = 5f;
        /// <summary>底画一个像素至少画成多大（画布单位）：再小就只取局部，不把整幅画缩进小弹窗。</summary>
        private const float MinArtScale = 0.72f;
        private const float InnerInset = 24f;
        private const int VerticesPerPoint = 9;   // 投影 3、纸身 2、白茬 4

        private static readonly Color RimWhite = new Color(0.995f, 0.975f, 0.925f, 1f);
        private static readonly Color EdgeTint = new Color(0.930f, 0.885f, 0.815f, 1f);
        private static readonly Color SkyTop = new Color(0.820f, 0.860f, 0.840f, 1f);
        private static readonly Color CloudBottom = new Color(0.950f, 0.895f, 0.800f, 1f);

        private static Texture art;

        /// <summary>
        /// 给一块面板铺上纸底。面板自己的底色是深色时不铺：压在战斗画面上的 HUD 仍是深底浅字。幂等。
        /// 返回 true 表示这块面板已经是纸底，调用方不用再画墨笔外框。
        /// </summary>
        internal static bool Attach(Image surface)
        {
            if (surface == null || surface.color.a < 0.3f || BossRushUI.RelativeLuminance(surface.color) < BossRushUI.LightBackgroundLuminance) return false;
            Transform host = surface.transform;
            if (host.Find(LayerName) != null) return true;
            GameObject layer = new GameObject(LayerName, typeof(RectTransform));
            layer.transform.SetParent(host, false);
            layer.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform rect = layer.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            layer.AddComponent<BossRushPaperSheet>().raycastTarget = false;
            layer.transform.SetSiblingIndex(0);
            return true;
        }

        // 首次绘制直接使用现有渐变。读图完成后只重绘当前启用的纸面，不打断选卡或触发布局。
        private static event System.Action ArtReady;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (art != null) return;
            ArtReady += RefreshArt;
            ModSprites.RequestPaperTexture(ArtPath, ApplyArt);
        }

        protected override void OnDisable()
        {
            ArtReady -= RefreshArt;
            base.OnDisable();
        }

        private static void ApplyArt(Texture2D loaded)
        {
            art = loaded;
            System.Action refresh = ArtReady;
            ArtReady = null;
            refresh?.Invoke();
        }

        private void RefreshArt()
        {
            if (this == null || !isActiveAndEnabled) return;
            SetVerticesDirty();
            SetMaterialDirty();
        }

        public override Texture mainTexture => art != null ? art : s_WhiteTexture;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width < 8f || r.height < 8f) return;

            bool painted = art != null;
            Vector2 artSize = painted ? new Vector2(art.width, art.height) : new Vector2(1440f, 1120f);
            float scale = Mathf.Max(MinArtScale, Mathf.Max((r.width + 24f) / (artSize.x - 24f), (r.height + 24f) / (artSize.y - 24f)));
            // 左右居中、顶边对齐：标题后面总是天空，近处的大岛落在下半页。
            Vector2 uvScale = new Vector2(1f / (artSize.x * scale), 1f / (artSize.y * scale));
            Vector2 uvOrigin = new Vector2(0.5f - r.center.x * uvScale.x, 1f - 14f / artSize.y - r.yMax * uvScale.y);
            Vector2 white = new Vector2(4f / artSize.x, 4f / artSize.y);

            int nx = Mathf.Clamp(Mathf.CeilToInt(r.width / Step), 4, 400);
            int ny = Mathf.Clamp(Mathf.CeilToInt(r.height / Step), 4, 300);
            int count = (nx + ny) * 2;

            // 同一采样点的各层共用法线和三项噪声。按点写入，仍按投影、纸身、白茬的顺序绘制。
            float insetX = Mathf.Min(InnerInset, r.width * 0.45f);
            float insetY = Mathf.Min(InnerInset, r.height * 0.45f);
            Color32 shadowStart = new Color(0f, 0f, 0f, 0.50f) * color;
            Color32 shadowMid = new Color(0f, 0f, 0f, 0.26f) * color;
            Color32 shadowEnd = new Color(0f, 0f, 0f, 0f);
            Color32 rimFade = Fade(RimWhite, 0f) * color;
            Color32 rimFull = RimWhite * color;
            Color32 rimSoft = Fade(RimWhite, 0.80f) * color;
            for (int i = 0; i < count; i++)
            {
                Vector2 normal;
                Vector2 p = OnRect(r, nx, ny, i, out normal);
                float along = normal.y != 0f ? p.x : p.y;
                float side = normal.x * 3.1f + normal.y * 7.7f;
                float broad = 7f * (Noise(along * 0.011f, side) - 0.5f);
                float fine = 4.5f * (Noise(along * 0.061f, side + 19f) - 0.5f);
                float grain = 2.4f * (Noise(along * 0.23f, side + 43f) - 0.5f);
                Vector2 Edge(float offset) => p + normal * (Overhang + offset + broad + fine + grain);
                Vector2 drop = new Vector2(0f, 7f);
                vh.AddVert(Edge(-6f) - drop, shadowStart, white);
                vh.AddVert(Edge(5f) - drop, shadowMid, white);
                vh.AddVert(Edge(20f) - drop, shadowEnd, white);
                Vector2 inner = new Vector2(Mathf.Clamp(p.x, r.xMin + insetX, r.xMax - insetX),
                                            Mathf.Clamp(p.y, r.yMin + insetY, r.yMax - insetY));
                AddBody(vh, Edge(0f), r, painted, uvOrigin, uvScale, EdgeTint);
                AddBody(vh, inner, r, painted, uvOrigin, uvScale, Color.white);
                vh.AddVert(Edge(0.9f), rimFade, white);
                vh.AddVert(Edge(-0.4f), rimFull, white);
                vh.AddVert(Edge(-1.8f), rimSoft, white);
                vh.AddVert(Edge(-5.5f), rimFade, white);
            }
            Strip(vh, 0, count);
            Strip(vh, 1, count);
            Strip(vh, 3, count);
            int quad = vh.currentVertCount;
            AddBody(vh, new Vector2(r.xMin + insetX, r.yMin + insetY), r, painted, uvOrigin, uvScale, Color.white);
            AddBody(vh, new Vector2(r.xMin + insetX, r.yMax - insetY), r, painted, uvOrigin, uvScale, Color.white);
            AddBody(vh, new Vector2(r.xMax - insetX, r.yMax - insetY), r, painted, uvOrigin, uvScale, Color.white);
            AddBody(vh, new Vector2(r.xMax - insetX, r.yMin + insetY), r, painted, uvOrigin, uvScale, Color.white);
            vh.AddTriangle(quad, quad + 1, quad + 2);
            vh.AddTriangle(quad, quad + 2, quad + 3);

            for (int i = 5; i < 8; i++) Strip(vh, i, count);
        }

        private void AddBody(VertexHelper vh, Vector2 p, Rect r, bool painted, Vector2 uvOrigin, Vector2 uvScale, Color tint)
        {
            if (!painted) tint *= Color.Lerp(CloudBottom, SkyTop, Mathf.InverseLerp(r.center.y, r.yMax, p.y));
            vh.AddVert(p, tint * color, new Vector2(uvOrigin.x + p.x * uvScale.x, uvOrigin.y + p.y * uvScale.y));
        }

        private static Vector2 OnRect(Rect r, int nx, int ny, int i, out Vector2 normal)
        {
            if (i < nx)
            {
                normal = i == 0 ? new Vector2(-0.7f, 0.7f) : Vector2.up;
                return new Vector2(Mathf.Lerp(r.xMin, r.xMax, i / (float)nx), r.yMax);
            }
            i -= nx;
            if (i < ny)
            {
                normal = i == 0 ? new Vector2(0.7f, 0.7f) : Vector2.right;
                return new Vector2(r.xMax, Mathf.Lerp(r.yMax, r.yMin, i / (float)ny));
            }
            i -= ny;
            if (i < nx)
            {
                normal = i == 0 ? new Vector2(0.7f, -0.7f) : Vector2.down;
                return new Vector2(Mathf.Lerp(r.xMax, r.xMin, i / (float)nx), r.yMin);
            }
            i -= nx;
            normal = i == 0 ? new Vector2(-0.7f, -0.7f) : Vector2.left;
            return new Vector2(r.xMin, Mathf.Lerp(r.yMin, r.yMax, i / (float)ny));
        }

        private static void Strip(VertexHelper vh, int layer, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int a = i * VerticesPerPoint + layer;
                int next = i + 1 < count ? a + VerticesPerPoint : layer;
                vh.AddTriangle(a, a + 1, next + 1);
                vh.AddTriangle(a, next + 1, next);
            }
        }

        private static Color Fade(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, alpha);
        }

        private static float Noise(float x, float y)
        {
            return Mathf.PerlinNoise(x + 137.3f, y + 61.7f);
        }

        internal static void ResetStaticCaches()
        {
            ArtReady = null;
            art = null;   // 贴图归 ModSprites
        }
    }
}
