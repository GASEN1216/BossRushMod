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

        public override Texture mainTexture
        {
            get
            {
                Texture texture = Art;
                return texture != null ? texture : s_WhiteTexture;
            }
        }

        private static Texture Art
        {
            get
            {
                if (art != null) return art;
                Sprite sprite = ModSprites.GetUnpacked(ArtPath);
                art = sprite != null ? sprite.texture : null;
                return art;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width < 8f || r.height < 8f) return;

            bool painted = Art != null;
            Vector2 artSize = painted ? new Vector2(art.width, art.height) : new Vector2(1440f, 1120f);
            float scale = Mathf.Max(MinArtScale, Mathf.Max((r.width + 24f) / (artSize.x - 24f), (r.height + 24f) / (artSize.y - 24f)));
            // 左右居中、顶边对齐：标题后面总是天空，近处的大岛落在下半页。
            Vector2 uvScale = new Vector2(1f / (artSize.x * scale), 1f / (artSize.y * scale));
            Vector2 uvOrigin = new Vector2(0.5f - r.center.x * uvScale.x, 1f - 14f / artSize.y - r.yMax * uvScale.y);
            Vector2 white = new Vector2(4f / artSize.x, 4f / artSize.y);

            int nx = Mathf.Clamp(Mathf.CeilToInt(r.width / Step), 4, 400);
            int ny = Mathf.Clamp(Mathf.CeilToInt(r.height / Step), 4, 300);
            int count = (nx + ny) * 2;

            // 一圈投影（三环）：比纸低 7，四周收净。
            Ring(vh, r, nx, ny, -6f, 7f, new Color(0f, 0f, 0f, 0.50f), white);
            Ring(vh, r, nx, ny, 5f, 7f, new Color(0f, 0f, 0f, 0.26f), white);
            Ring(vh, r, nx, ny, 20f, 7f, new Color(0f, 0f, 0f, 0f), white);
            Strip(vh, 0, count, count);
            Strip(vh, count, count * 2, count);

            // 纸身：撕口到内框一圈，内框里一整块。
            int body = vh.currentVertCount;
            AddBodyRing(vh, r, nx, ny, 0f, painted, uvOrigin, uvScale, EdgeTint);
            AddBodyRing(vh, r, nx, ny, -InnerInset, painted, uvOrigin, uvScale, Color.white);
            Strip(vh, body, body + count, count);
            float insetX = Mathf.Min(InnerInset, r.width * 0.45f);
            float insetY = Mathf.Min(InnerInset, r.height * 0.45f);
            int quad = vh.currentVertCount;
            AddBody(vh, new Vector2(r.xMin + insetX, r.yMin + insetY), r, painted, uvOrigin, uvScale, Color.white);
            AddBody(vh, new Vector2(r.xMin + insetX, r.yMax - insetY), r, painted, uvOrigin, uvScale, Color.white);
            AddBody(vh, new Vector2(r.xMax - insetX, r.yMax - insetY), r, painted, uvOrigin, uvScale, Color.white);
            AddBody(vh, new Vector2(r.xMax - insetX, r.yMin + insetY), r, painted, uvOrigin, uvScale, Color.white);
            vh.AddTriangle(quad, quad + 1, quad + 2);
            vh.AddTriangle(quad, quad + 2, quad + 3);

            // 撕开的白茬：外沿抗锯齿，往里淡进纸面。
            int rim = vh.currentVertCount;
            Ring(vh, r, nx, ny, 0.9f, 0f, Fade(RimWhite, 0f), white);
            Ring(vh, r, nx, ny, -0.4f, 0f, RimWhite, white);
            Ring(vh, r, nx, ny, -1.8f, 0f, Fade(RimWhite, 0.80f), white);
            Ring(vh, r, nx, ny, -5.5f, 0f, Fade(RimWhite, 0f), white);
            for (int i = 0; i < 3; i++) Strip(vh, rim + count * i, rim + count * (i + 1), count);
        }

        private void Ring(VertexHelper vh, Rect r, int nx, int ny, float outward, float drop, Color tint, Vector2 uv)
        {
            int total = (nx + ny) * 2;
            for (int i = 0; i < total; i++)
            {
                Vector2 p = Boundary(r, nx, ny, i, outward);
                vh.AddVert(new Vector3(p.x, p.y - drop), tint * color, uv);
            }
        }

        private void AddBodyRing(VertexHelper vh, Rect r, int nx, int ny, float outward, bool painted, Vector2 uvOrigin, Vector2 uvScale, Color tint)
        {
            int total = (nx + ny) * 2;
            for (int i = 0; i < total; i++)
            {
                Vector2 p = outward < 0f ? InnerFrame(r, nx, ny, i) : Boundary(r, nx, ny, i, outward);
                AddBody(vh, p, r, painted, uvOrigin, uvScale, tint);
            }
        }

        private void AddBody(VertexHelper vh, Vector2 p, Rect r, bool painted, Vector2 uvOrigin, Vector2 uvScale, Color tint)
        {
            if (!painted) tint *= Color.Lerp(CloudBottom, SkyTop, Mathf.InverseLerp(r.center.y, r.yMax, p.y));
            vh.AddVert(p, tint * color, new Vector2(uvOrigin.x + p.x * uvScale.x, uvOrigin.y + p.y * uvScale.y));
        }

        /// <summary>第 i 个撕口点，再沿外法线推 outward。点序：上边左→右、右边上→下、下边右→左、左边下→上。</summary>
        private static Vector2 Boundary(Rect r, int nx, int ny, int i, float outward)
        {
            Vector2 normal;
            Vector2 p = OnRect(r, nx, ny, i, out normal);
            float along = normal.y != 0f ? p.x : p.y;
            float side = normal.x * 3.1f + normal.y * 7.7f;
            float depth = Overhang + outward
                + 7f * (Noise(along * 0.011f, side) - 0.5f)
                + 4.5f * (Noise(along * 0.061f, side + 19f) - 0.5f)
                + 2.4f * (Noise(along * 0.23f, side + 43f) - 0.5f);
            return p + normal * depth;
        }

        private static Vector2 InnerFrame(Rect r, int nx, int ny, int i)
        {
            Vector2 normal;
            Vector2 p = OnRect(r, nx, ny, i, out normal);
            float insetX = Mathf.Min(InnerInset, r.width * 0.45f);
            float insetY = Mathf.Min(InnerInset, r.height * 0.45f);
            return new Vector2(Mathf.Clamp(p.x, r.xMin + insetX, r.xMax - insetX), Mathf.Clamp(p.y, r.yMin + insetY, r.yMax - insetY));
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

        private static void Strip(VertexHelper vh, int a, int b, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                vh.AddTriangle(a + i, b + i, b + next);
                vh.AddTriangle(a + i, b + next, a + next);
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
            art = null;   // 贴图归 ModSprites
        }
    }
}
