// ============================================================================
// BestiaryFxAtlas.cs - 百兽志特效库：画师手绘的 20 张特效贴图（计划 6.13「特效用的贴图单独出一套手绘图集」）
// ============================================================================
// 贴图不另打 bestiary_fx 包：登记在 tools/production_icon_manifest.json（Assets/ui/BestiaryFx/bestiary_fx_<名>.png，512 / BC7），
//   跟物品图标同一个 production_icons 压缩包，经唯一取图入口 ModSprites.Get 借出精灵，粒子材质用精灵自己那张贴图
//   （BossRushFxKit.GetMaterial，材质按贴图与亮度档共享缓存）。每张图在包里独占一张贴图（UnityPy 核过：512×512、rect 占满）。
// 用法：
//   一次性爆发：BestiaryFxAtlas.Use(ref burst, BestiaryFxTex.Ember) 之后照常 BestiaryFxEmitters.Play；
//   常驻发射器：BestiaryFxEmitSpec.Tex = BestiaryFxTex.MistWisp（Emitter 里取材质与序列帧）。
// 取不到图（包没准备好或清单漏登记）就硬失败：这一下不画（Use 把 Count 置 0、Material 返回 null），每张图只记一次 [ERROR]，
//   不退回程序贴图凑合（owner 否决降级）；报过错的图本局不再反复去取（免得每次爆发都走一遍路径与文件探测）。
// 贴图与精灵归 ProductionIconCache / ModSprites，这里只借用，不 Destroy；本类的静态状态是借来的贴图引用与「哪张已经报过错」，
//   在 BestiaryRuntimeModule.OnDestroy 经 ResetStaticCaches 清掉（贴图被宿主销毁后 Unity 判空为真，会自动重取）。
// 名字与清单逐条对应由 BestiaryFxManifestGuard 核（每个枚举值在 production_icon_manifest.json 里有一行）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>画师手绘的特效贴图（顺序与 <see cref="BestiaryFxAtlas"/> 的名字表一一对应；None 表示不用图集）。</summary>
    internal enum BestiaryFxTex
    {
        None = 0,
        /// <summary>分叉电弧（金白细弧）。</summary>
        ArcFork,
        /// <summary>长电弧。</summary>
        ArcLong,
        /// <summary>电火花碎点。</summary>
        ArcSpark,
        /// <summary>灰烬，2×2 序列帧。</summary>
        Ash2x2,
        /// <summary>弧形飞白笔触（扫击、刀光）。</summary>
        BrushArc,
        /// <summary>干笔飞白长笔触。</summary>
        BrushDryStroke,
        /// <summary>笔刷画的圆环（预警圈、冲击环）。</summary>
        BrushRing,
        /// <summary>尘团。</summary>
        DustCloud,
        /// <summary>余烬亮点。</summary>
        Ember,
        /// <summary>余烬拖尾。</summary>
        EmberStreak,
        /// <summary>贴地雾环。</summary>
        GroundFogRing,
        /// <summary>墨团。</summary>
        InkBlot,
        /// <summary>墨点，2×2 序列帧。</summary>
        InkDrops2x2,
        /// <summary>泼溅的墨。</summary>
        InkSplatter,
        /// <summary>一团雾。</summary>
        MistPuff,
        /// <summary>一缕雾。</summary>
        MistWisp,
        /// <summary>泥点飞溅。</summary>
        MudSplash,
        /// <summary>分段符环。</summary>
        RuneRingSegments,
        /// <summary>带刻度的符环。</summary>
        RuneRingTicks,
        /// <summary>水花。</summary>
        WaterSplash,
    }

    internal static class BestiaryFxAtlas
    {
        /// <summary>贴图所在目录（Mod 根下的相对路径，与 production_icon_manifest.json 的 source 同名）。</summary>
        internal const string Folder = "Assets/ui/BestiaryFx/";

        // 与 BestiaryFxTex 同序（下标 0 是 None）。
        private static readonly string[] names =
        {
            null,
            "arc_fork", "arc_long", "arc_spark", "ash_2x2", "brush_arc", "brush_dry_stroke", "brush_ring", "dust_cloud",
            "ember", "ember_streak", "ground_fog_ring", "ink_blot", "ink_drops_2x2", "ink_splatter", "mist_puff", "mist_wisp",
            "mud_splash", "rune_ring_segments", "rune_ring_ticks", "water_splash",
        };

        private static readonly bool[] reported = new bool[names.Length];
        private static readonly Sprite[] sprites = new Sprite[names.Length];
        private static int preparedImpactLayers;

        // 首次冲击会同步生成四张程序贴图和加载一张手绘图。仅在百兽志出击期间分帧准备共享材质。
        internal static void PrepareNextImpactLayer()
        {
            if (preparedImpactLayers >= 5) return;
            try
            {
                switch (preparedImpactLayers++)
                {
                    case 0: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Ring, BossRushFxBlend.Additive, BossRushFxKit.GainBright); break;
                    case 1: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot); break;
                    case 2: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 3: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Star, BossRushFxBlend.Additive, BossRushFxKit.GainHot); break;
                    case 4: MaterialOf(BestiaryFxTex.Ash2x2, BossRushFxBlend.Additive, BossRushFxKit.GainHot); break;
                }
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("准备冲击材质", e);
            }
        }

        /// <summary>图集里的张数（不含 None）。</summary>
        internal static int Count { get { return names.Length - 1; } }

        /// <summary>这张图在 Mod 根下的相对路径；None 或越界返回 null。</summary>
        internal static string PathOf(BestiaryFxTex tex)
        {
            int i = (int)tex;
            return i > 0 && i < names.Length ? Folder + "bestiary_fx_" + names[i] + ".png" : null;
        }

        /// <summary>序列帧边长：2×2 的图返回 2，其余 1。</summary>
        internal static int TilesOf(BestiaryFxTex tex)
        {
            return tex == BestiaryFxTex.Ash2x2 || tex == BestiaryFxTex.InkDrops2x2 ? 2 : 1;
        }

        /// <summary>借出这张图的精灵；取不到返回 null 并记一次 [ERROR]。</summary>
        internal static Sprite SpriteOf(BestiaryFxTex tex)
        {
            string path = PathOf(tex);
            if (path == null) return null;
            int i = (int)tex;
            if (sprites[i] != null && sprites[i].texture != null) return sprites[i];
            if (reported[i]) return null;
            Sprite sprite = null;
            try { sprite = ModSprites.Get(path); }
            catch (Exception e) { ModBehaviour.DevLog("[Bestiary] 取特效贴图异常 " + path + ": " + e.Message); }
            if (sprite == null || sprite.texture == null)
            {
                ReportMissing(tex, path);
                return null;
            }
            sprites[i] = sprite;
            return sprite;
        }

        /// <summary>借出这张图的贴图；取不到返回 null 并记一次 [ERROR]。</summary>
        internal static Texture TextureOf(BestiaryFxTex tex)
        {
            Sprite sprite = SpriteOf(tex);
            return sprite != null ? sprite.texture : null;
        }

        /// <summary>
        /// 贴地的手绘精灵（预警符环、区域边），摆法与 ArenaTrialsFx.FlatShape 相同；取不到图返回 null（这一层不画，不退回程序形状）。
        /// spriteRadius 是这张精灵在本地单位下的可见外半径，交给 ArenaTrialsFx.SetRadius，让画出来的外圈正好落在真实半径上。
        /// </summary>
        internal static SpriteRenderer Flat(Transform parent, string name, BestiaryFxTex tex, BossRushFxBlend blend, float gain, out float spriteRadius)
        {
            spriteRadius = ArenaTrialsFx.SoftRadius;
            Sprite sprite = SpriteOf(tex);
            if (sprite == null) return null;
            spriteRadius = sprite.bounds.extents.x * VisibleRadius(tex);
            return ArenaTrialsFx.FlatSprite(parent, name, sprite, blend, gain);
        }

        /// <summary>
        /// 圆环类手绘图的可见外半径占半幅的比例（PIL 量画师原图 alpha&gt;0.08 的像素离中心距离的 99 分位：
        /// 刻度符环 0.86、分段符环 0.80、笔刷环 0.84、贴地雾环 0.88）；别的图按占满算。
        /// </summary>
        internal static float VisibleRadius(BestiaryFxTex tex)
        {
            switch (tex)
            {
                case BestiaryFxTex.RuneRingTicks: return 0.86f;
                case BestiaryFxTex.RuneRingSegments: return 0.8f;
                case BestiaryFxTex.BrushRing: return 0.84f;
                case BestiaryFxTex.GroundFogRing: return 0.88f;
                default: return 1f;
            }
        }

        /// <summary>这张图的粒子材质（共享，调用方不改不毁）；取不到返回 null。</summary>
        internal static Material MaterialOf(BestiaryFxTex tex, BossRushFxBlend blend, float gain)
        {
            Texture texture = TextureOf(tex);
            return texture != null ? BossRushFxKit.GetMaterial(blend, texture, gain) : null;
        }

        /// <summary>一次性爆发改用这张图；取不到时把 Count 置 0（这一下不画）。</summary>
        internal static void Use(ref BossRushFxBurst burst, BestiaryFxTex tex)
        {
            Texture texture = TextureOf(tex);
            burst.Texture = texture;
            burst.Tiles = TilesOf(tex);
            if (texture == null) burst.Count = 0;
        }

        /// <summary>F3 / 守卫读数：这张图现在取得到吗（只探测，不解码、不报错）。</summary>
        internal static bool Available(BestiaryFxTex tex)
        {
            string path = PathOf(tex);
            try { return path != null && ModSprites.Exists(path); }
            catch (Exception) { return false; }
        }

        private static void ReportMissing(BestiaryFxTex tex, string path)
        {
            int i = (int)tex;
            if (i <= 0 || i >= reported.Length || reported[i]) return;
            reported[i] = true;
            Debug.LogError("[BossRush] [ERROR] 百兽志特效贴图缺失，这个特效不画: " + path);
        }

        internal static void ResetStaticCaches()
        {
            preparedImpactLayers = 0;
            Array.Clear(reported, 0, reported.Length);
            Array.Clear(sprites, 0, sprites.Length);
        }
    }
}
