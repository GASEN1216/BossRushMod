// ============================================================================
// CollectibleSlotFrameArt.cs - 收集品格子边框的程序化贴图（零新增美术资源）
// ============================================================================
// 全部在第一次用到时烘焙一次、静态缓存，ResetStaticCaches 时销毁（由 CollectibleSlotFrame.ResetStaticCaches 调用）。
// 2026-12-09 玩家反馈金框「有点土」，owner 选 A「细金线」：斜面画框、角花、徽记、星点、扫光整套删掉，只剩
//   - 细线：贴着官方格子自己的圆角描边画一条细线（9 宫格，运行时乘档次线色），把官方那条灰描边换成金线；
//   - 内细线：8 档的第二道细线，和细线同心、往里 4 单位；
//   - 底部透色：格子下半部淡淡透出档次色，像光从下面透上来（普通拉伸，按官方格子的圆角烘焙）；
//   - 外辉（7、8 档常亮的淡光，也给出货光环用）、光点（8 档绕线走的那道光、出货闪光）。
// 离线原型 docs/guides/ui-fx-kit/slot_frame_proto.py 与这里一一对应，改一边就同步另一边。
// 细线按 2 倍像素烘焙（每单位 2 像素），高分屏不糊；柔光类 1 倍就够。
// 贴图按 sRGB 存（Texture2D 默认），游戏是 Linear 色彩空间，混合在线性光里做，原型也按这个模型预览。
// 光点没有复用 BossRushProceduralSprites.GetCircleSprite：那张图归新武器的清理链管，它被销毁时这里的图元会变成白方块。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal static class CollectibleSlotFrameArt
    {
        // 单位都是官方物品格所在画布的 UI 单位：官方格子边长 112 单位，1080p 下画布缩放 0.75，显示为 84 像素
        // （2026-12-09 实机读 ItemDisplay 的 rect 与 lossyScale，圆角对着截图量）。
        /// <summary>官方物品格的圆角半径（1080p 截图量得约 12 像素 = 16 单位）。细线与透色都按它画，才贴得住官方格子。</summary>
        internal const float CornerRadius = 16f;
        /// <summary>细线中线离外沿多深：8 档绕线走的光沿这条线走。</summary>
        internal const float LineDepth = 1f;
        /// <summary>细线宽度：盖住官方 Frame 那条约 1 像素的灰描边，1080p 下约 1.5 像素。</summary>
        internal const float LineWidth = 2f;
        /// <summary>8 档内细线的中线深度与宽度。</summary>
        internal const float InnerLineDepth = 5.5f;
        internal const float InnerLineWidth = 1.3f;
        /// <summary>外辉贴图里格子外沿离贴图边的距离；外辉图元要比格子每边多出这么多才对得齐。</summary>
        internal const float OuterGlowExtent = 16f;
        /// <summary>外辉从格子外沿往外多远淡完：贴边一圈，不铺成一团光晕（出货光环放大 1.5 倍后自然变宽）。</summary>
        internal const float OuterGlowReach = 8f;

        private const float HiRes = 2f;
        private const float BasePixelsPerUnit = 100f;
        /// <summary>底部透色的指数：越大越集中在底边。</summary>
        private const float TintFalloff = 2.2f;

        private static Sprite cachedLine, cachedInnerLine, cachedTint, cachedOuterGlow, cachedDot;
        private static readonly List<UnityEngine.Object> ownedObjects = new List<UnityEngine.Object>();

        internal static Sprite Line { get { return cachedLine != null ? cachedLine : (cachedLine = BakeLine("BossRushCollectibleLine", LineDepth, LineWidth)); } }
        internal static Sprite InnerLine { get { return cachedInnerLine != null ? cachedInnerLine : (cachedInnerLine = BakeLine("BossRushCollectibleInnerLine", InnerLineDepth, InnerLineWidth)); } }
        internal static Sprite Tint { get { return cachedTint != null ? cachedTint : (cachedTint = BakeTint()); } }
        internal static Sprite OuterGlow { get { return cachedOuterGlow != null ? cachedOuterGlow : (cachedOuterGlow = BakeOuterGlow()); } }
        internal static Sprite Dot { get { return cachedDot != null ? cachedDot : (cachedDot = BakeDot()); } }

        internal static void ResetStaticCaches()
        {
            for (int i = 0; i < ownedObjects.Count; i++)
            {
                try { if (ownedObjects[i] != null) UnityEngine.Object.Destroy(ownedObjects[i]); }
                catch (Exception) { /* 销毁失败不得拖崩宿主清理链 */ }
            }
            ownedObjects.Clear();
            cachedLine = cachedInnerLine = cachedTint = cachedOuterGlow = cachedDot = null;
        }

        // ---------------- 烘焙 ----------------

        /// <summary>圆角细线（9 宫格、中心透明）：离外沿 depth 处画一条宽 width 的线，圆角半径随深度同心收小。九宫格边界 18 单位，盖得住 16 单位的圆角。</summary>
        private static Sprite BakeLine(string name, float depth, float width)
        {
            const int size = 80;
            float half = size / (2f * HiRes);
            return Bake(name, size, size, BasePixelsPerUnit * HiRes, new Vector4(36f, 36f, 36f, 36f), delegate(float x, float y)
            {
                float d = -RoundedRectSdf(x / HiRes - half, y / HiRes - half, half, half, CornerRadius);
                float alpha = Mathf.Clamp01((width * 0.5f - Mathf.Abs(d - depth)) * HiRes + 0.5f);
                return new Color(1f, 1f, 1f, alpha);
            });
        }

        /// <summary>底部透色：圆角矩形里自上而下渐浓，顶上透明、底边最浓；按官方格子 112 单位见方烘，拉伸到别的尺寸时圆角跟着略变。</summary>
        private static Sprite BakeTint()
        {
            const int size = 112;
            float half = size * 0.5f;
            return Bake("BossRushCollectibleTint", size, size, BasePixelsPerUnit, Vector4.zero, delegate(float x, float y)
            {
                float inside = Mathf.Clamp01(-RoundedRectSdf(x - half, y - half, half, half, CornerRadius) - 0.5f);
                float fromTop = 1f - y / size;   // Texture2D 的 y 从底边起
                return new Color(1f, 1f, 1f, inside * Mathf.Pow(fromTop, TintFalloff));
            });
        }

        private static Sprite BakeOuterGlow()
        {
            const int size = 80;
            float half = size * 0.5f;
            float cellHalf = half - OuterGlowExtent;
            // 九宫格边界 = 外辉 16 + 格子圆角 16 + 2，圆角整段落在角块里。
            return Bake("BossRushCollectibleOuterGlow", size, size, BasePixelsPerUnit, new Vector4(34f, 34f, 34f, 34f), delegate(float x, float y)
            {
                float outside = RoundedRectSdf(x - half, y - half, cellHalf, cellHalf, CornerRadius);
                // 只往外发光：格子里面全透明，免得在图标底下再垫一层。
                float alpha = outside >= 0f ? Mathf.Pow(1f - Mathf.Clamp01(outside / OuterGlowReach), 1.6f) : 0f;
                return new Color(1f, 1f, 1f, alpha);
            });
        }

        private static Sprite BakeDot()
        {
            const int size = 32;
            float half = size * 0.5f;
            return Bake("BossRushCollectibleDot", size, size, BasePixelsPerUnit, Vector4.zero, delegate(float x, float y)
            {
                float dx = x - half, dy = y - half;
                float t = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / half);
                return new Color(1f, 1f, 1f, t * t * (3f - 2f * t));
            });
        }

        private static Sprite Bake(string name, int width, int height, float pixelsPerUnit, Vector4 border, Func<float, float, Color> shade)
        {
            Texture2D texture = null;
            try
            {
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.name = name;
                texture.hideFlags = HideFlags.DontSave;
                texture.filterMode = FilterMode.Bilinear;
                texture.wrapMode = TextureWrapMode.Clamp;
                Color[] pixels = new Color[width * height];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++) pixels[y * width + x] = shade(x + 0.5f, y + 0.5f);
                }
                texture.SetPixels(pixels);
                texture.Apply(false, true);
                // 先建 Sprite 再登记：Sprite.Create 抛异常时贴图不进缓存，由 catch 销毁。
                Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0,
                    SpriteMeshType.FullRect, border);
                sprite.name = name;
                sprite.hideFlags = HideFlags.DontSave;
                ownedObjects.Add(texture);
                ownedObjects.Add(sprite);
                return sprite;
            }
            catch (Exception e)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 边框贴图烘焙失败 " + name + ": " + e.Message);
                return null;
            }
        }

        // ---------------- 形状 ----------------

        /// <summary>圆角矩形的有符号距离：外为正、内为负（中心在原点，hx/hy 为半宽半高）。</summary>
        private static float RoundedRectSdf(float px, float py, float hx, float hy, float radius)
        {
            float qx = Mathf.Abs(px) - (hx - radius), qy = Mathf.Abs(py) - (hy - radius);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }
    }
}
