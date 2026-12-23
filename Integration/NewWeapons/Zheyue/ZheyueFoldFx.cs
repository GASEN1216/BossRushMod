// ============================================================================
// ZheyueFoldFx.cs - 折月的折痕：画出来、亮起来、烧白、收拢、碎开
// ============================================================================
// 一道折痕：地上一圈墨晕、朱砂笔触、烧过以后的月白笔触、一根金芯，外加一道从缝里漏出来的立光。
// 贴地的几层压在敌人的预警下面（sortingOrder 用负数）。金芯上有一点光顺着走，看得出龙会往哪头飞。
// 折痕归控制器画；这里只管长相。每个对象自己走完动画自己收，跟游戏时间走，顿帧时一起停住。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZheyueFoldFx : MonoBehaviour
    {
        private const float InkWidth = 1.05f, StrokeWidth = 0.66f, CoreWidth = 0.055f, VeilHeight = 0.42f, FadeSeconds = 0.4f;

        private enum Phase { Growing, Resting, Fading }

        private LineRenderer ink, stroke, silver, core, veil;
        private readonly Gradient run = new Gradient();
        private readonly GradientAlphaKey[] runAlpha = new GradientAlphaKey[5];
        private readonly GradientColorKey[] runColor = new GradientColorKey[2];
        private readonly List<Vector3> points = new List<Vector3>(12);
        private readonly List<Vector3> shown = new List<Vector3>(12);
        private Phase phase;
        private float age, level = 1f, flash, wakeAt = -1f, burn, burning, gather;
        private bool awake;
        private Vector3 gatherAt;

        /// <summary>起笔。地面高低跟着落脚点走。</summary>
        internal static ZheyueFoldFx Open(Transform stage, List<Vector3> path)
        {
            GameObject go = new GameObject("Zheyue_Fold");
            go.transform.SetParent(stage, false);
            ZheyueFoldFx fx = go.AddComponent<ZheyueFoldFx>();
            fx.ink = ArenaTrialsFx.GroundLine(go.transform, "Ink", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, InkWidth, -6);
            fx.stroke = Brush(go.transform, "Stroke", ZheyueTextures.Crease, BossRushFxBlend.Alpha, 1.15f, StrokeWidth, -5);
            fx.silver = Brush(go.transform, "Silver", ZheyueTextures.Silver, BossRushFxBlend.Alpha, 1.5f, StrokeWidth, -5);
            fx.veil = Brush(go.transform, "Veil", ZheyueTextures.Veil, BossRushFxBlend.Additive, 1.5f, VeilHeight, -2);
            fx.core = ArenaTrialsFx.GroundLine(go.transform, "Core", BossRushFxBlend.Additive, BossRushFxKit.GainBright, CoreWidth, -4);
            Taper(fx.ink, 0.55f, 0.2f);
            Taper(fx.core, 0.3f, 0.05f);
            fx.Take(path);
            fx.Reveal(0f);
            return fx;
        }

        /// <summary>一条笔触：长相全在贴图里，线本身等宽、不加圆头。</summary>
        private static LineRenderer Brush(Transform parent, string name, Texture2D texture, BossRushFxBlend blend, float gain, float width, int order)
        {
            LineRenderer line = ArenaTrialsFx.GroundLine(parent, name, blend, gain, width, order);
            Material material = line != null ? BossRushFxKit.GetMaterial(blend, texture, gain) : null;
            if (material == null) return line;
            line.sharedMaterial = material;
            line.numCapVertices = 0;
            return line;
        }

        private static void Taper(LineRenderer line, float head, float tail)
        {
            if (line != null) line.widthCurve = new AnimationCurve(new Keyframe(0f, head), new Keyframe(0.16f, 1f), new Keyframe(0.72f, 0.85f), new Keyframe(1f, tail));
        }

        private void Take(List<Vector3> path)
        {
            points.Clear();
            points.AddRange(path);
            // 立光的宽是往上长的：让线的法向横着，正对折痕的侧面
            Vector3 dir = points[points.Count - 1] - points[0];
            dir.y = 0f;
            if (veil != null && dir.sqrMagnitude > 1e-4f) veil.transform.rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, dir.normalized), Vector3.up);
        }

        /// <summary>画到几成。</summary>
        internal void Reveal(float k)
        {
            Trace(Mathf.Clamp01(k));
            Paint();
        }

        /// <summary>落定。number 是第几道：越往后收笔那一下越亮，第三道、第九道多一圈墨点。</summary>
        internal void Settle(List<Vector3> path, int number)
        {
            Take(path);
            phase = Phase.Resting;
            flash = 0.55f + 0.05f * number;
            Trace(1f);
            Paint();
            Vector3 end = points[points.Count - 1], dir = (end - points[0]).normalized;
            BossRushFxBurst spark = BossRushFxKit.Sparks(ZheyueConfig.Gold, number >= ZheyueRules.MaxFolds ? 16 : 7);
            spark.Direction = dir + Vector3.up * 0.35f;
            spark.Cone = 24f;
            spark.SizeMin *= 0.7f;
            spark.SizeMax *= 0.7f;
            BossRushFxKit.PlayBurst(end + Vector3.up * 0.2f, spark);
            if (number == ZheyueRules.MinFolds || number == ZheyueRules.MaxFolds) Drops(end, ZheyueConfig.Cinnabar, 5);
        }

        internal void Level(float value) { level = value; }

        /// <summary>收剑时按先后一道道亮起来。</summary>
        internal void Wake(float delay)
        {
            wakeAt = age + delay;
            level = 1f;
        }

        /// <summary>龙影从上面过去了：朱砂烧成月白。</summary>
        internal void Burn()
        {
            burning = 1f;
            flash = 1f;
            Vector3 mid = Along(0.5f), dir = (points[points.Count - 1] - points[0]).normalized;
            BossRushFxBurst ember = BossRushFxKit.Sparks(ZheyueConfig.MoonWarm, 9);
            ember.Direction = dir + Vector3.up * 0.8f;
            ember.Cone = 40f;
            ember.ShapeRadius = 0.6f;
            BossRushFxKit.PlayBurst(mid + Vector3.up * 0.15f, ember);
        }

        /// <summary>往中间收：线越收越细、越收越亮。</summary>
        internal void Gather(Vector3 at, float k)
        {
            gatherAt = at;
            gather = Mathf.Clamp01(k);
        }

        internal void Scatter()
        {
            if (phase == Phase.Fading) return;
            phase = Phase.Fading;
            age = 0f;
            Drops(Along(0.6f), burn > 0.5f ? ZheyueConfig.Moon : ZheyueConfig.Cinnabar, 3);
        }

        internal Vector3 Along(float k)
        {
            float whole = 0f;
            for (int i = 1; i < points.Count; i++) whole += Vector3.Distance(points[i - 1], points[i]);
            float left = whole * k;
            for (int i = 1; i < points.Count; i++)
            {
                float leg = Vector3.Distance(points[i - 1], points[i]);
                if (left <= leg && leg > 1e-4f) return Vector3.Lerp(points[i - 1], points[i], left / leg);
                left -= leg;
            }
            return points[points.Count - 1];
        }

        private void Trace(float k)
        {
            shown.Clear();
            shown.Add(points[0]);
            float whole = 0f;
            for (int i = 1; i < points.Count; i++) whole += Vector3.Distance(points[i - 1], points[i]);
            float left = whole * k;
            for (int i = 1; i < points.Count; i++)
            {
                float leg = Vector3.Distance(points[i - 1], points[i]);
                if (leg < 1e-4f) continue;
                shown.Add(left < leg ? Vector3.Lerp(points[i - 1], points[i], left / leg) : points[i]);
                if (left <= leg) break;
                left -= leg;
            }
            if (shown.Count < 2) shown.Add(shown[0]);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            age += dt;
            flash = Mathf.MoveTowards(flash, 0f, dt * 3.4f);
            burn = Mathf.MoveTowards(burn, burning, dt * 7f);
            if (!awake && wakeAt >= 0f && age >= wakeAt) { awake = true; flash = 1f; }
            if (phase == Phase.Fading && age >= FadeSeconds) { Destroy(gameObject); return; }
            Paint();
        }

        private void Paint()
        {
            float fade = phase == Phase.Fading ? 1f - Mathf.Clamp01(age / FadeSeconds) : 1f;
            float alpha = fade * level, pull = gather * gather, lit = Mathf.Max(burn, flash);
            float height = VeilHeight * (1f + 1.5f * flash + (awake ? 0.7f : 0f)) * (1f - 0.8f * pull);
            Put(ink, 0f, pull);
            Put(stroke, 0.006f, pull);
            Put(silver, 0.01f, pull);
            Put(core, 0.014f, pull);
            Put(veil, height * 0.5f, pull);
            float width = StrokeWidth * (1f + 0.18f * flash) * (1f - 0.8f * pull) * (0.7f + 0.3f * fade);
            if (ink != null) ink.widthMultiplier = InkWidth * (1f - 0.8f * pull);
            if (stroke != null) stroke.widthMultiplier = width;
            if (silver != null) silver.widthMultiplier = width * 0.9f;
            if (veil != null) veil.widthMultiplier = height;
            if (core != null) core.widthMultiplier = CoreWidth * (1f + 1.2f * flash + (awake ? 0.4f : 0f) + 0.5f * burn);
            ArenaTrialsFx.Tint(ink, ZheyueConfig.Ink, 0.58f * alpha);
            ArenaTrialsFx.Tint(stroke, Color.white, alpha * (1f - burn));
            ArenaTrialsFx.Tint(silver, Color.white, alpha * Mathf.Max(burn, flash * 0.6f));
            ArenaTrialsFx.Tint(veil, Color.Lerp(Color.Lerp(ZheyueConfig.Cinnabar, ZheyueConfig.Gold, 0.35f + (awake ? 0.4f : 0f)), ZheyueConfig.MoonWarm, lit),
                (0.34f + (awake ? 0.28f : 0f) + 0.5f * flash) * alpha);
            Flow(Color.Lerp(ZheyueConfig.Gold, ZheyueConfig.MoonWarm, lit), alpha);
        }

        /// <summary>金芯：整根淡淡地亮着，一点光从起笔走到收笔。</summary>
        private void Flow(Color color, float alpha)
        {
            if (core == null) return;
            float low = (0.24f + 0.6f * flash + (awake ? 0.3f : 0f)) * alpha, high = alpha;
            float at = Mathf.Repeat(age * (awake ? 1.9f : 0.75f), 1.3f) - 0.15f;
            runColor[0] = new GradientColorKey(color, 0f);
            runColor[1] = new GradientColorKey(color, 1f);
            runAlpha[0] = new GradientAlphaKey(low, 0f);
            runAlpha[1] = new GradientAlphaKey(low, Mathf.Clamp01(at - 0.13f));
            runAlpha[2] = new GradientAlphaKey(at > 0f && at < 1f ? Mathf.Max(low, high) : low, Mathf.Clamp01(at));
            runAlpha[3] = new GradientAlphaKey(low, Mathf.Clamp01(at + 0.05f));
            runAlpha[4] = new GradientAlphaKey(low, 1f);
            run.SetKeys(runColor, runAlpha);
            core.colorGradient = run;
        }

        private void Put(LineRenderer line, float lift, float pull)
        {
            if (line == null) return;
            if (line.positionCount != shown.Count) line.positionCount = shown.Count;
            for (int i = 0; i < shown.Count; i++)
            {
                Vector3 p = shown[i] + Vector3.up * (ArenaTrialsFx.GroundLift * 0.6f + lift);
                if (pull > 0f) p = Vector3.Lerp(p, gatherAt + Vector3.up * 0.9f + (p - gatherAt).normalized * 0.7f, pull);
                line.SetPosition(i, p);
            }
        }

        private static void Drops(Vector3 at, Color color, int count)
        {
            BossRushFxBurst drop = BossRushFxKit.Dust(color, count);
            BestiaryFxAtlas.Use(ref drop, BestiaryFxTex.InkDrops2x2);
            drop.Core = drop.Main = new Color(color.r, color.g, color.b, 0.9f);
            drop.End = new Color(color.r, color.g, color.b, 0f);
            drop.SizeMin = 0.14f;
            drop.SizeMax = 0.3f;
            drop.LifeMin = 0.25f;
            drop.LifeMax = 0.45f;
            drop.SpeedMin = 1.2f;
            drop.SpeedMax = 3f;
            drop.Gravity = 1.1f;
            drop.FlatOnGround = drop.Radial = false;
            drop.GrowTo = 0.8f;
            BossRushFxKit.PlayBurst(at + Vector3.up * 0.15f, drop);
        }

        /// <summary>碎：折痕收到一点，爆开，绷直的细线穿出屏幕，三色薄片落地。</summary>
        internal static void Shatter(Transform stage, Vector3 at, List<ZheyueFoldFx> folds)
        {
            GameObject go = new GameObject("Zheyue_Shatter");
            go.transform.SetParent(stage, false);
            ZheyueShatterFx fx = go.AddComponent<ZheyueShatterFx>();
            for (int i = 0; i < folds.Count; i++)
            {
                ZheyueFoldFx fold = folds[i];
                if (fold == null) continue;
                Vector3 dir = fold.points[fold.points.Count - 1] - fold.points[0];
                fx.Line(at, dir, i);
                Destroy(fold.gameObject);
            }
            fx.Burst(at);
        }
    }

    /// <summary>最后那一碎：九道刀光从中间往外抽开，绷住，断掉。一秒之内全部收干净。</summary>
    internal sealed class ZheyueShatterFx : MonoBehaviour
    {
        private const float Seconds = 0.95f, DrawSeconds = 0.06f, HoldSeconds = 0.1f, SnapSeconds = 0.2f, Stagger = 0.011f;

        private readonly List<LineRenderer> blades = new List<LineRenderer>(18);
        private readonly List<Vector3> dirs = new List<Vector3>(9), roots = new List<Vector3>(9);
        private SpriteRenderer stain, ring, rim;
        private float stainRadius, ringRadius, age;

        /// <summary>一道刀光两层：月白的芯，外面罩一层朱砂或鎏金。</summary>
        internal void Line(Vector3 at, Vector3 dir, int index)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Quaternion.Euler(0f, index * 40f, 0f) * Vector3.forward;
            dirs.Add(dir.normalized);
            // 各自偏开一点，九道交成一张网，不是一颗星
            Vector3 side = Vector3.Cross(Vector3.up, dir.normalized);
            roots.Add(at + Vector3.up * (0.75f + 0.09f * index) + side * (((index * 7) % 9 - 4) * 0.26f));
            blades.Add(Stroke("Halo", BossRushFxKit.GainBright, 7));
            blades.Add(Stroke("Blade", BossRushFxKit.GainHot, 8));
        }

        private LineRenderer Stroke(string name, float gain, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = BossRushFxKit.GetMaterial(BossRushFxBlend.Additive, ZheyueTextures.Blade, gain);
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.positionCount = 2;
            line.sortingOrder = order;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        internal void Burst(Vector3 at)
        {
            Vector3 body = at + Vector3.up * 0.9f;
            float r;
            stain = BestiaryFxAtlas.Flat(transform, "Stain", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, out r);
            if (stain != null) { stainRadius = r; stain.transform.position = at + Vector3.up * 0.05f; stain.sortingOrder = -7; }
            ring = BestiaryFxAtlas.Flat(transform, "Ring", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainSoft, out r);
            if (ring != null) { ringRadius = r; ring.transform.position = at + Vector3.up * 0.11f; ring.sortingOrder = -3; }
            rim = ArenaTrialsFx.FlatShape(transform, "Rim", BossRushParticleShape.Ring, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            if (rim != null) { rim.transform.position = at + Vector3.up * 0.13f; rim.sortingOrder = -2; }
            Flakes(body, ZheyueConfig.Gold, 30, 1.15f);
            Flakes(body, ZheyueConfig.MoonWarm, 26, 1f);
            Flakes(body, ZheyueConfig.Cinnabar, 24, 1.35f);
            BossRushFxBurst spark = BossRushFxKit.Sparks(ZheyueConfig.Gold, 40);
            spark.SpeedMin *= 1.3f;
            spark.SpeedMax *= 1.8f;
            BossRushFxKit.PlayBurst(body, spark);
            BossRushFxKit.PlayBurst(body, BossRushFxKit.Glint(ZheyueConfig.MoonWarm, 6.4f, 0.18f));
            ArenaTrialsFx.Flash(body, ZheyueConfig.MoonWarm, 4.2f, 14f, 0.32f);
            LateUpdate();
        }

        /// <summary>碎瓷一样的薄片：迸开、打转、落下，一秒内收完。</summary>
        private static void Flakes(Vector3 at, Color color, int count, float scale)
        {
            BossRushFxBurst flake = BossRushFxKit.Sparks(color, count);
            flake.Texture = BossRushParticleTextures.Get(BossRushParticleShape.Shard);
            flake.Tiles = 0;
            flake.Stretch = 0f;
            flake.Trail = 0f;
            flake.Core = ZheyueConfig.MoonWarm;
            flake.Main = color;
            flake.End = new Color(color.r, color.g, color.b, 0f);
            flake.SizeMin = 0.24f * scale;
            flake.SizeMax = 0.72f * scale;
            flake.SpeedMin = 3.5f;
            flake.SpeedMax = 14f;
            flake.LifeMin = 0.4f;
            flake.LifeMax = 0.85f;
            flake.Gravity = 1.7f;
            flake.Drag = 2.2f;
            flake.Spin = 540f;
            flake.ShapeRadius = 0.6f;
            BossRushFxKit.PlayBurst(at, flake);
        }

        private void LateUpdate()
        {
            age += Time.deltaTime;
            if (age >= Seconds) { Destroy(gameObject); return; }
            for (int i = 0; i < dirs.Count; i++)
            {
                float t = age - i * Stagger, draw = BossSignatureFx.EaseOut(Mathf.Clamp01(t / DrawSeconds));
                float snap = Mathf.Clamp01((t - DrawSeconds - HoldSeconds) / SnapSeconds);
                float half = Mathf.Lerp(1.2f, 8.5f + (i * 5) % 9 * 0.8f, draw) * (1f + 0.35f * snap);
                // 断的时候两层往两边错开，像把画面切开了一下
                Vector3 slip = Vector3.Cross(Vector3.up, dirs[i]) * (0.3f * snap * (i % 2 == 0 ? 1f : -1f));
                for (int k = 0; k < 2; k++)
                {
                    LineRenderer line = blades[i * 2 + k];
                    Vector3 root = roots[i] + (k == 0 ? slip : -slip);
                    line.SetPosition(0, root - dirs[i] * half);
                    line.SetPosition(1, root + dirs[i] * half);
                    line.widthMultiplier = (k == 0 ? 1.15f : 0.46f) * (1f - snap) * (t > 0f ? 1f : 0f);
                    ArenaTrialsFx.Tint(line, k == 1 ? ZheyueConfig.MoonWarm : i % 3 == 1 ? ZheyueConfig.Gold : ZheyueConfig.Cinnabar, (k == 1 ? 1f : 0.62f) * (1f - snap));
                }
            }
            float open = BossSignatureFx.EaseOut(age / 0.3f), gone = Mathf.Clamp01((age - 0.06f) / 0.3f);
            if (ring != null)
            {
                ArenaTrialsFx.SetRadius(ring, Mathf.Lerp(0.8f, ZheyueConfig.ShatterRadius, open), ringRadius);
                ArenaTrialsFx.Tint(ring, Color.Lerp(ZheyueConfig.MoonWarm, ZheyueConfig.Gold, open), 0.5f * (1f - gone));
            }
            if (rim != null)
            {
                ArenaTrialsFx.SetRadius(rim, Mathf.Lerp(0.5f, ZheyueConfig.ShatterRadius * 1.06f, open), ArenaTrialsFx.SoftRadius);
                ArenaTrialsFx.Tint(rim, ZheyueConfig.MoonWarm, 0.9f * (1f - gone));
            }
            if (stain != null)
            {
                ArenaTrialsFx.SetRadius(stain, Mathf.Lerp(1.4f, 3.4f, BossSignatureFx.EaseOut(age / 0.12f)), stainRadius);
                ArenaTrialsFx.Tint(stain, ZheyueConfig.Ink, 0.72f * (1f - Mathf.Clamp01((age - 0.45f) / 0.5f)));
            }
        }
    }
}
