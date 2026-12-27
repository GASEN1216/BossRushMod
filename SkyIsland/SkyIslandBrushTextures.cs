using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 贴地圈与预警地块的笔触：一笔扫成的圈（粗细有变、枯笔带丝、外沿一线淡墨）和晕开的一块地（边上积色、中间透）。
    /// 只管样子：圈的中线、半径和判定都不动，中线一带始终是满的，远看也断不了。图里只有灰度，颜色照旧走顶点色。
    /// 贴图由调用方各持有一张、各自销毁（<see cref="SkyIslandGroundRing"/>、<see cref="SkyIslandImpactFx"/>）。
    /// </summary>
    internal static class SkyIslandBrushTextures
    {
        private const float Tau = Mathf.PI * 2f;

        /// <summary>一圈里的粗细，乘在带宽上；首尾相接，看不出从哪起笔。</summary>
        internal static AnimationCurve Stroke()
        {
            return new AnimationCurve(new Keyframe(0f, 1.30f), new Keyframe(0.12f, 1.60f), new Keyframe(0.30f, 1.25f), new Keyframe(0.47f, 1.70f),
                new Keyframe(0.62f, 1.35f), new Keyframe(0.78f, 1.05f), new Keyframe(0.90f, 1.12f), new Keyframe(1f, 1.30f));
        }

        /// <summary>圈带：横向绕圈一周（首尾同值），纵向跨带宽。</summary>
        internal static Texture2D Band()
        {
            const int width = 512, height = 32;
            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float angle = x * Tau / (width - 1);
                float cx = Mathf.Cos(angle), cy = Mathf.Sin(angle);
                float outer = Reach(cx, cy, 3f), inner = Reach(cx, cy, 61f);
                float dry = Rise(Mathf.PerlinNoise(cx * 1.1f + 3f, cy * 1.1f + 8f), 0.42f, 0.67f);
                for (int y = 0; y < height; y++)
                {
                    float v = y / (float)(height - 1), side = v * 2f - 1f, off = Mathf.Abs(side);
                    float reach = side < 0f ? inner : outer;
                    float core = 1f - Rise(off / reach, 0.70f, 1f);
                    // 枯笔：顺着笔走的细丝，只在两侧、只在干的那一段明显
                    float hair = Rise(Mathf.PerlinNoise(v * 16f + cx * 1.6f + 9f, v * 5f + cy * 1.6f + 5f), 0.46f, 0.62f);
                    core *= 1f - 0.85f * hair * Mathf.Clamp01((off - 0.10f) / 0.30f) * (0.35f + 0.65f * dry);
                    float ink = (1f - Rise(off, reach * 0.72f, 1f)) * 0.62f * (1f - core);
                    float alpha = core + ink;
                    pixels[y * width + x] = Gray(alpha > 0.001f ? (core + ink * 0.10f) / alpha : 1f, alpha);
                }
            }
            return Make("SkyIslandBrush_Band", width, height, pixels);
        }

        /// <summary>地块：外沿略有起伏、边上积色，里面有晕染的深浅；半径一半以内也看得见，读得出「这一整片」。</summary>
        internal static Texture2D Wash()
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f) { pixels[y * size + x] = Gray(1f, 0f); continue; }
                    float cx = r > 0.0001f ? dx / r : 1f, cy = r > 0.0001f ? dy / r : 0f;
                    float edge = 0.955f + Wave(cx, cy, 2.6f, 30f) * 0.030f + Wave(cx, cy, 12f, 70f) * 0.014f;
                    float body = 1f - Rise(r, edge - 0.05f, edge);
                    float grain = Mathf.PerlinNoise(dx * 4f + 11f, dy * 4f + 13f) * 0.6f + Mathf.PerlinNoise(dx * 13f + 31f, dy * 13f + 37f) * 0.4f;
                    float sweep = Mathf.PerlinNoise(dx * 1.3f + dy * 5f + 60f, dy * 1.3f - dx * 5f + 80f);
                    float tone = 0.50f + 0.10f * r + 0.42f * Rise(r, edge - 0.22f, edge - 0.05f) + (grain - 0.5f) * 0.6f + (sweep - 0.5f) * 0.5f;
                    pixels[y * size + x] = Gray(1f, body * Mathf.Clamp01(tone));
                }
            return Make("SkyIslandBrush_Wash", size, size, pixels);
        }

        private static float Reach(float cx, float cy, float seed)
        {
            return Mathf.Clamp(0.62f + Wave(cx, cy, 2.3f, seed) * 0.12f + Wave(cx, cy, 9f, seed + 14f) * 0.10f, 0.36f, 0.90f);
        }

        /// <summary>绕圈取噪声：在圆上取点，首尾必然相接。返回 −1…1。</summary>
        private static float Wave(float cx, float cy, float frequency, float seed)
        {
            return Mathf.PerlinNoise(cx * frequency + seed + 20f, cy * frequency + seed + 40f) * 2f - 1f;
        }

        private static float Rise(float value, float from, float to)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static Color32 Gray(float tone, float alpha)
        {
            // 图按 sRGB 读，深浅是按线性算的
            byte g = (byte)Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(tone)) * 255f);
            return new Color32(g, g, g, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
        }

        private static Texture2D Make(string name, int width, int height, Color32[] pixels)
        {
            // 带多级缩小：脚环这类小圈一屏只占十来个像素，不缩小笔丝会闪
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
