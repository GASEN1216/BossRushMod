using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 头目招式立在场上的实物和流动的光（2026-12-24）：供能桩、根桩、供能线、松着的绊索。造形与材质取自天空岛观感包的小件架
    /// （<see cref="SkyIslandKit"/>）。这里只管样子：能不能打、打空没有、什么时候收，都归各自的招式控制器。
    /// </summary>
    internal static class SkyIslandBossRigs
    {
        private const int BowPoints = 12;
        private static readonly Vector3[] bow = new Vector3[BowPoints];

        /// <summary>供能桩：石座铜脚托着一块风晶，外面两道斜着慢转的铜圈，从地里顶出来。<paramref name="root"/> 的原点在风晶上。</summary>
        internal static void Pylon(Transform root, float coreHeight, SkyIslandKit kit)
        {
            Transform body = Body(root, coreHeight);
            kit.Take("pylon", body, Vector3.zero, Quaternion.identity);
            SkyIslandPlanted planted = root.gameObject.AddComponent<SkyIslandPlanted>();
            planted.Bind(body, 1.6f, 0.4f);
            planted.Turn(kit.Take("pylon_ring", body, Vector3.up * (coreHeight + 0.02f), Quaternion.identity).transform, new Vector3(24f, 0f, 12f), 38f);
            planted.Turn(kit.Take("pylon_ring", body, Vector3.up * (coreHeight + 0.02f), Quaternion.identity).transform, new Vector3(-62f, 30f, 20f), -26f);
        }

        /// <summary>根桩：一截钉进土里的老根，绊索就系在它身上。<paramref name="root"/> 的原点在桩身中段。</summary>
        internal static void Stake(Transform root, float coreHeight, SkyIslandKit kit)
        {
            Transform body = Body(root, coreHeight);
            // 桩上带着叶子，叶片正对镜头：不转向
            kit.Take("stake", body, Vector3.zero, Quaternion.identity);
            root.gameObject.AddComponent<SkyIslandPlanted>().Bind(body, 1.4f, 0.3f);
        }

        /// <summary>把一条线换成流动的光：<paramref name="width"/> 是整条光带的宽，几股细丝在里面扭，从第 0 点流向最后一点。</summary>
        internal static void Flow(LineRenderer line, SkyIslandKit kit, float width)
        {
            line.sharedMaterial = kit.Paint("flow");
            line.textureMode = LineTextureMode.Tile;
            line.widthMultiplier = width;
        }

        /// <summary>两点之间拉一条弧：<paramref name="rise"/> 为正往上拱（供能线），为负往下坠（松着的绳），0 是绷直。</summary>
        internal static void Bow(LineRenderer line, Vector3 from, Vector3 to, float rise)
        {
            for (int i = 0; i < BowPoints; i++)
            {
                float t = i / (BowPoints - 1f);
                bow[i] = Vector3.Lerp(from, to, t) + Vector3.up * (rise * 4f * t * (1f - t));
            }
            if (line.positionCount != BowPoints) line.positionCount = BowPoints;
            line.SetPositions(bow);
        }

        /// <summary>两头淡出，<paramref name="share"/> 是每头占的比例；要配多点的线用，两点线中间没有顶点可以上色。</summary>
        internal static void SoftEnds(LineRenderer line, Color color, float share)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, share), new GradientAlphaKey(color.a, 1f - share), new GradientAlphaKey(0f, 1f) });
            line.colorGradient = gradient;
        }

        private static Transform Body(Transform root, float coreHeight)
        {
            Transform body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localPosition = Vector3.down * coreHeight;
            return body;
        }
    }

    /// <summary>从地里顶出来的一件：先快后慢地升到位，升的时候脚边扬一圈土；带的铜圈歪着身子慢慢转。随宿主停用、销毁。</summary>
    internal sealed class SkyIslandPlanted : MonoBehaviour
    {
        private struct Loop
        {
            internal Transform Ring;
            internal Quaternion Tilt;
            internal float Speed;
        }

        private readonly List<Loop> loops = new List<Loop>();
        private Transform body;
        private Vector3 home;
        private float depth, seconds, age;
        private bool dusted;

        internal void Bind(Transform moving, float from, float duration)
        {
            body = moving;
            home = moving.localPosition;
            depth = from;
            seconds = Mathf.Max(0.05f, duration);
            body.localPosition = home + Vector3.down * depth;
        }

        /// <summary>一道歪着的圈，绕竖轴每秒转 <paramref name="speed"/> 度：圈自己是圆的，转的是它歪向哪边。</summary>
        internal void Turn(Transform ring, Vector3 tilt, float speed)
        {
            loops.Add(new Loop { Ring = ring, Tilt = Quaternion.Euler(tilt), Speed = speed });
            ring.localRotation = Quaternion.Euler(tilt);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(age / seconds);
            if (body != null) body.localPosition = home + Vector3.down * (depth * (1f - BossRushUI.EaseOut(k)));
            if (!dusted)
            {
                dusted = true;
                SkyIslandImpactFx.Puff(transform.parent, transform.TransformPoint(home), 0.45f, 8);
            }
            for (int i = 0; i < loops.Count; i++)
                if (loops[i].Ring != null) loops[i].Ring.localRotation = Quaternion.Euler(0f, age * loops[i].Speed, 0f) * loops[i].Tilt;
            // 没有要转的圈：升到位就不再占每帧
            if (k >= 1f && loops.Count == 0) enabled = false;
        }
    }

    /// <summary>
    /// 噬风收拢风眼的样子：蓄力那一秒多里，圈外的尘雾打着旋往里收，贴地几道飞白的弧越转越快、越收越紧。
    /// 只是表现，判定和预警圈都不归它管；挂在地图根上，由招式控制器在结算、倒下、销毁时收掉。
    /// </summary>
    internal sealed class SkyIslandStormEye : MonoBehaviour
    {
        private const int ArcCount = 4, ArcPoints = 20;
        private const float ArcSweep = 112f, FadeSeconds = 0.18f;
        /// <summary>笔触只占飞白贴图高度的约五分之一，带宽按它放大。</summary>
        private const float BandPerStroke = 4.6f;
        private static readonly Vector3[] path = new Vector3[ArcPoints];

        private readonly LineRenderer[] arcs = new LineRenderer[ArcCount];
        private ParticleSystem mist;
        private Color tint;
        private float radius, seconds, age, letAt = -1f;

        internal static SkyIslandStormEye Begin(Transform root, Vector3 at, float radius, float seconds, Color tint)
        {
            GameObject go = new GameObject("SkyIslandStormEye");
            if (root != null) go.transform.SetParent(root, false);
            go.transform.position = at;
            SkyIslandStormEye eye = go.AddComponent<SkyIslandStormEye>();
            eye.radius = radius;
            eye.seconds = Mathf.Max(0.1f, seconds);
            // 弧是被风卷起来的尘，掺着招式的颜色
            eye.tint = Color.Lerp(tint, SkyIslandGrain.Lit(new Color(0.46f, 0.44f, 0.42f, 1f), 1f), 0.45f);
            Material stroke = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, BossRushFxKit.GainBright);
            for (int i = 0; stroke != null && i < ArcCount; i++) eye.arcs[i] = eye.NewArc(stroke);
            eye.mist = eye.NewMist();
            eye.Step(0f, 0f);
            return eye;
        }

        /// <summary>风眼合上了：尘雾不再往里补，弧在 0.18 s 内散掉，然后自毁。</summary>
        internal void Let()
        {
            if (letAt >= 0f) return;
            letAt = 0f;
            if (mist != null) mist.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (letAt >= 0f) letAt += Time.deltaTime;
            float fade = letAt < 0f ? BossRushUI.SmoothStep(age / 0.25f) : 1f - BossRushUI.SmoothStep(letAt / FadeSeconds);
            Step(Mathf.Clamp01(age / seconds), fade);
            if (letAt >= FadeSeconds + 0.9f) Destroy(gameObject);
        }

        private void Step(float k, float fade)
        {
            for (int i = 0; i < ArcCount; i++)
            {
                if (arcs[i] == null) continue;
                float lane = i / (float)ArcCount;
                // 越收越快：转过的角度按时间的平方走
                float head = (lane * 360f + (k * 0.7f + k * k * 1.5f) * 360f) * Mathf.Deg2Rad;
                float r = radius * Mathf.Lerp(1.22f - lane * 0.30f, 0.62f - lane * 0.28f, k * k);
                for (int p = 0; p < ArcPoints; p++)
                {
                    float back = p / (ArcPoints - 1f);
                    float angle = head - back * ArcSweep * Mathf.Deg2Rad;
                    // 弧尾往外张开一点，看得出是往里卷
                    float reach = r * (1f + back * back * 0.16f);
                    // 弧那件绕 X 转了 90° 躺平：局部的 xy 是地面，-z 是往上
                    path[p] = new Vector3(Mathf.Cos(angle) * reach, Mathf.Sin(angle) * reach, -SkyIslandGroundRing.GroundLift - 0.02f * i);
                }
                LineRenderer arc = arcs[i];
                arc.SetPositions(path);
                arc.widthMultiplier = BandPerStroke * Mathf.Lerp(0.34f, 0.62f, k) * (1f - lane * 0.35f);
                arc.startColor = new Color(tint.r, tint.g, tint.b, 0.72f * fade);
                arc.endColor = new Color(tint.r, tint.g, tint.b, 0.10f * fade);
            }
        }

        private LineRenderer NewArc(Material material)
        {
            GameObject go = new GameObject("Arc");
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = false;
            line.positionCount = ArcPoints;
            line.numCapVertices = 0;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = SkyIslandGroundRing.SortingOrder - 2;
            line.sharedMaterial = material;
            return line;
        }

        private ParticleSystem NewMist()
        {
            ParticleSystem ps = BossRushFxKit.CreateEmitter("Mist", transform, Vector3.up * 0.35f,
                BestiaryFxAtlas.MaterialOf(BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainBright), 90, false);
            if (ps == null) return null;
            const float travel = 0.95f;
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(travel * 0.8f, travel * 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.0f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = SkyIslandGrain.Lit(new Color(0.40f, 0.38f, 0.35f, 1f), 1f);
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 46f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius * 1.15f;
            shape.radiusThickness = 0.12f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystem.VelocityOverLifetimeModule spin = ps.velocityOverLifetime;
            spin.enabled = true;
            spin.space = ParticleSystemSimulationSpace.Local;
            spin.x = spin.z = new ParticleSystem.MinMaxCurve(0f);
            spin.y = new ParticleSystem.MinMaxCurve(0.35f);
            spin.orbitalX = spin.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            spin.orbitalY = new ParticleSystem.MinMaxCurve(-2.2f);
            spin.radial = new ParticleSystem.MinMaxCurve(-radius * 0.95f / travel);
            ParticleSystem.SizeOverLifetimeModule shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.45f));
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.30f, 0.3f), new GradientAlphaKey(0.24f, 0.75f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule haze = ps.colorOverLifetime;
            haze.enabled = true;
            haze.color = gradient;
            ps.GetComponent<ParticleSystemRenderer>().sortingOrder = SkyIslandGroundRing.SortingOrder - 3;
            ps.Play();
            return ps;
        }
    }
}
