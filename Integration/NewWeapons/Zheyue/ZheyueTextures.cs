// ============================================================================
// ZheyueTextures.cs - 折月的四张笔触：朱砂折痕、烧成的月白、缝里漏出来的光、碎开时的刀光
// ============================================================================
// 都是一条横幅：U 从起笔到收笔，V 横过笔锋。颜色和明暗写在贴图里（边上沉、中间亮），线只管调浓淡，
// 所以一道折痕看着有厚度，不是一块平涂。第一次拿起剑时算好，一共四万来个像素；Mod 卸载时销毁。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class ZheyueTextures
    {
        private const int Wide = 256, Tall = 48;

        private static Texture2D crease, silver, veil, blade;

        internal static Texture2D Crease { get { return crease != null ? crease : (crease = Bake("Crease", CreaseAt)); } }
        internal static Texture2D Silver { get { return silver != null ? silver : (silver = Bake("Silver", SilverAt)); } }
        internal static Texture2D Veil { get { return veil != null ? veil : (veil = Bake("Veil", VeilAt)); } }
        internal static Texture2D Blade { get { return blade != null ? blade : (blade = Bake("Blade", BladeAt)); } }

        internal static void Warm()
        {
            if (Crease == null || Silver == null || Veil == null || Blade == null) Debug.LogError("[BossRush] [ERROR] " + ZheyueConfig.LogPrefix + "折痕贴图没有生成");
        }

        private static Texture2D Bake(string name, Func<float, float, Color> at)
        {
            var pixels = new Color[Wide * Tall];
            for (int y = 0; y < Tall; y++)
                for (int x = 0; x < Wide; x++) pixels[y * Wide + x] = at((x + 0.5f) / Wide, (y + 0.5f) / Tall * 2f - 1f);
            var texture = new Texture2D(Wide, Tall, TextureFormat.RGBA32, true);
            texture.name = "BossRush_Zheyue_" + name;
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }

        // ---------------- 笔锋 ----------------

        /// <summary>这一处笔有多宽（0–1）：落笔一顿、腰上收、往后提起来。</summary>
        private static float Press(float u)
        {
            float open = Mathf.SmoothStep(0f, 1f, u / 0.07f), close = Mathf.Pow(Mathf.Clamp01((1f - u) / 0.42f), 0.62f);
            return open * close * (0.7f + 0.3f * Mathf.Cos((u - 0.12f) * 5.2f));
        }

        /// <summary>顺着笔走的毛丝，越到收笔越干。</summary>
        private static float Hair(float u, float v) { return Mathf.PerlinNoise(u * 5f + 11f, v * 9f + 40f) * 0.62f + Mathf.PerlinNoise(u * 17f + 3f, v * 21f + 7f) * 0.38f; }

        /// <summary>离笔心多远（0 心 1 边）和这一处还剩多少墨。</summary>
        private static float Body(float u, float v, out float depth)
        {
            float width = Mathf.Max(0.02f, Press(u) * 0.92f);
            float rough = (Mathf.PerlinNoise(u * 34f, v > 0f ? 5f : 25f) - 0.5f) * 0.24f;
            depth = Mathf.Abs(v) / width + rough;
            float ink = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1.02f, depth));
            float dry = Mathf.InverseLerp(0.52f, 1f, u);
            ink *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(dry * 0.62f - 0.12f, dry * 0.62f + 0.1f, Hair(u, v)));
            return Mathf.Clamp01(ink);
        }

        private static Color CreaseAt(float u, float v)
        {
            float depth, ink = Body(u, v, out depth), hair = Hair(u, v);
            // 边上是凝住的暗血色，往里是朱砂，正中烧着一线金
            Color c = Color.Lerp(ZheyueConfig.Cinnabar, new Color(0.17f, 0.012f, 0.016f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.95f, depth + (hair - 0.5f) * 0.7f)));
            c = Color.Lerp(c, new Color(1f, 0.5f, 0.17f), Mathf.Pow(Mathf.Clamp01(1f - depth / 0.42f), 1.6f) * (0.45f + 0.75f * hair));
            c.a = ink;
            return c;
        }

        private static Color SilverAt(float u, float v)
        {
            float depth, ink = Body(u, v, out depth), hair = Hair(u, v);
            Color c = Color.Lerp(ZheyueConfig.MoonWarm, new Color(0.2f, 0.33f, 0.4f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.9f, depth + (hair - 0.5f) * 0.6f)));
            c.a = ink * Mathf.Lerp(1f, 0.34f, Mathf.Clamp01(depth));
            return c;
        }

        /// <summary>从缝里往上漏的光：贴地最亮，一丝一丝地淡上去。</summary>
        private static Color VeilAt(float u, float v)
        {
            float up = (v + 1f) * 0.5f, tall = 0.35f + 0.65f * Mathf.PerlinNoise(u * 13f + 2f, 0.5f);
            float ray = 0.45f + 0.55f * Mathf.PerlinNoise(u * 46f, 9f + up * 0.7f);
            float ends = Mathf.SmoothStep(0f, 1f, u / 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - u) / 0.22f);
            float a = Mathf.Pow(Mathf.Clamp01(1f - up / tall), 2.1f) * ray * ends;
            return new Color(1f, 1f, 1f, a * Mathf.SmoothStep(0f, 1f, up / 0.05f));
        }

        /// <summary>一道刀光：中间宽、两头收成针尖，芯子最亮。</summary>
        private static Color BladeAt(float u, float v)
        {
            float along = Mathf.Abs(u * 2f - 1f), width = Mathf.Pow(1f - along, 0.85f);
            float d = Mathf.Abs(v) / Mathf.Max(0.015f, width);
            float core = Mathf.Pow(Mathf.Clamp01(1f - d / 0.34f), 0.7f), halo = Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f) * 0.42f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(core + halo) * Mathf.SmoothStep(0f, 1f, (1f - along) / 0.06f));
        }

        internal static void ResetStaticCaches()
        {
            Drop(ref crease);
            Drop(ref silver);
            Drop(ref veil);
            Drop(ref blade);
        }

        private static void Drop(ref Texture2D texture)
        {
            if (texture != null) UnityEngine.Object.Destroy(texture);
            texture = null;
        }
    }
}
