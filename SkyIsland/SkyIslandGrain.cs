using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 落点上的颗粒：扬尘、泥点、碎片、火花（2026-12-24）。四个世界空间的共享发射器，第一次用到才建，逐颗给位置和速度：
    /// 发出去的留在原地飘，不跟着发射器走。尘、泥、碎片都不发光，颜色 = 反照率 × 眼下这张图照在地上的光：
    /// 夜里的灰是暗蓝的，不会像灯一样亮。贴图是百兽志那套手绘特效图（<see cref="BestiaryFxAtlas"/>，核心资源）。
    /// </summary>
    internal static class SkyIslandGrain
    {
        private const int DustCap = 160, DropCap = 96, ShardCap = 96, SparkCap = 128;
        /// <summary>尘和泥的材质亮度档：顶点色只有 0–1，太阳底下的浅尘要更亮，差的那一倍由材质补。</summary>
        private const float LitGain = 2f;
        /// <summary>再黑的图也看得见一点轮廓。</summary>
        private const float DarkFloor = 0.10f;
        /// <summary>晴天平地大约收到这么多光；调用方按晴天给的颜色折算用。</summary>
        private const float DaylightReference = 2f;

        // 线性反照率：干土面的浮尘、翻起来的湿土。
        private static readonly Color DustAlbedo = new Color(0.42f, 0.36f, 0.28f, 1f);
        private static readonly Color SoilAlbedo = new Color(0.115f, 0.085f, 0.058f, 1f);

        /// <summary>扬尘的阻力，以及刚出手、长到头各是出手个头的几倍。</summary>
        private const float DustDrag = 3.2f, DustBorn = 0.55f, DustGrown = 2.1f;
        /// <summary>一米大的烟团，看得见的下沿比中心低多少米：半幅 0.5 × 镜头俯 55° 的 cos × 贴图看得见的八成五。</summary>
        private const float DustSkirt = 0.244f;

        private static ParticleSystem dust, drops, shards, sparks;

        /// <summary>
        /// 一圈扬尘：四颗里三颗贴着地往外滚、越滚越大越淡，一颗在当中往上翻。<paramref name="scale"/> 是个头，小动静用 0.6。
        /// </summary>
        internal static void Dust(Transform root, Vector3 at, float radius, int count, float scale)
        {
            if (count <= 0) return;
            if (dust == null) dust = NewDust(root);
            if (dust == null) return;
            Color rim = Lit(DustAlbedo, 0.44f), heart = Lit(DustAlbedo, 0.30f);
            count = Mathf.Min(count, 48);
            float turn = UnityEngine.Random.value;
            Wake(dust);
            for (int i = 0; i < count; i++)
            {
                bool heaped = i % 4 == 3;
                float angle = (i + turn + UnityEngine.Random.Range(-0.35f, 0.35f)) / count * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                float size = UnityEngine.Random.Range(0.7f, 1.25f) * scale * (heaped ? 1.35f : 1f);
                // 贴片朝着镜头立着，长大以后下沿会插进地里，被地面切出一条平边：出手就垫到刚好离地，再边长边浮
                float rise = heaped ? UnityEngine.Random.Range(0.8f, 1.6f) * scale : UnityEngine.Random.Range(0.1f, 0.5f) * scale;
                p.position = at + outward * (radius * (heaped ? UnityEngine.Random.Range(0.05f, 0.5f) : UnityEngine.Random.Range(0.78f, 1f)))
                    + Vector3.up * (DustSkirt * DustBorn * size);
                p.velocity = outward * (heaped ? UnityEngine.Random.Range(0.2f, 0.8f) : UnityEngine.Random.Range(1.6f, 3.4f) * scale)
                    + Vector3.up * Mathf.Max(rise, DustSkirt * (DustGrown - DustBorn) * size * DustDrag);
                p.startSize = size;
                p.startLifetime = UnityEngine.Random.Range(0.9f, 1.5f) * Mathf.Lerp(0.75f, 1f, scale) * (heaped ? 1.2f : 1f);
                p.rotation = UnityEngine.Random.Range(0f, 360f);
                p.angularVelocity = UnityEngine.Random.Range(-25f, 25f);
                p.startColor = heaped ? heart : rim;
                dust.Emit(p, 1);
            }
        }

        /// <summary>翻起来的湿土：几粒泥点抛起来又落回去。</summary>
        internal static void Soil(Transform root, Vector3 at, float radius, int count)
        {
            EmitDrops(root, at, radius, Lit(SoilAlbedo, 1f), count, 1f);
        }

        /// <summary>指定颜色的泥点（穗镰的泥地）：<paramref name="color"/> 是晴天看见的颜色，跟着眼下的光变暗。</summary>
        internal static void Drops(Transform root, Vector3 at, Color color, int count)
        {
            EmitDrops(root, at, 0.18f, Seen(color), count, 0.8f);
        }

        /// <summary>崩开的碎片（桩、面罩、倒影）：带棱角、转着飞出去，<paramref name="color"/> 是晴天看见的颜色。</summary>
        internal static void Shards(Transform root, Vector3 at, Color color, int count)
        {
            if (count <= 0) return;
            if (shards == null)
            {
                shards = NewEmitter(root, "SkyIslandShards",
                    BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Shard, BossRushFxBlend.Alpha, LitGain), ShardCap);
                if (shards == null) return;
                Weight(shards, 2.2f, 0.4f);
                Fade(shards, 0f, 0.75f);
            }
            Color seen = Seen(color);
            Wake(shards);
            for (int i = 0; i < Mathf.Min(count, 32); i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.8f + 0.25f;
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = at + way * 0.15f;
                p.velocity = way * UnityEngine.Random.Range(2.2f, 5.2f);
                p.startSize = UnityEngine.Random.Range(0.10f, 0.26f);
                p.startLifetime = UnityEngine.Random.Range(0.6f, 1.0f);
                p.rotation = UnityEngine.Random.Range(0f, 360f);
                p.angularVelocity = UnityEngine.Random.Range(-420f, 420f);
                Color c = seen * UnityEngine.Random.Range(0.72f, 1.1f);
                c.a = 1f;
                p.startColor = c;
                shards.Emit(p, 1);
            }
        }

        /// <summary>火花：热亮的细丝，先快后慢、往下坠。</summary>
        internal static void Sparks(Transform root, Vector3 at, Color color, int count)
        {
            if (count <= 0) return;
            if (sparks == null)
            {
                sparks = NewEmitter(root, "SkyIslandSparks",
                    BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot), SparkCap);
                if (sparks == null) return;
                Weight(sparks, 1.2f, 3f);
                Fade(sparks, 0f, 0.35f);
                ParticleSystemRenderer renderer = sparks.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 1.2f;
                renderer.velocityScale = 0.045f;
            }
            Wake(sparks);
            for (int i = 0; i < Mathf.Min(count, 32); i++)
            {
                Vector3 way = UnityEngine.Random.onUnitSphere;
                way.y = way.y * 0.6f + 0.45f;
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = at + way * 0.06f;
                p.velocity = way * UnityEngine.Random.Range(4f, 9f);
                p.startSize = UnityEngine.Random.Range(0.05f, 0.12f);
                p.startLifetime = UnityEngine.Random.Range(0.25f, 0.55f);
                p.startColor = Color.Lerp(color, Color.white, UnityEngine.Random.Range(0.05f, 0.55f));
                sparks.Emit(p, 1);
            }
        }

        /// <summary>按线性反照率算出眼下该给的顶点色（配 <see cref="LitGain"/> 那一档材质）。</summary>
        internal static Color Lit(Color albedo, float alpha)
        {
            Color light = GroundLight();
            Color c = new Color(albedo.r * light.r / LitGain, albedo.g * light.g / LitGain, albedo.b * light.b / LitGain, 1f).gamma;
            c.a = alpha;
            return c;
        }

        /// <summary>按「晴天看见的颜色」折算到眼下的光。</summary>
        internal static Color Seen(Color daylightColor)
        {
            Color linear = daylightColor.linear;
            return Lit(new Color(linear.r / DaylightReference, linear.g / DaylightReference, linear.b / DaylightReference, 1f), daylightColor.a);
        }

        /// <summary>这张图此刻照在平地上的光（线性）：太阳按高度角折减，加上天光。岛上、别的 Mod 地图、官方图同一条算法。</summary>
        internal static Color GroundLight()
        {
            Color sky = (RenderSettings.ambientMode == AmbientMode.Trilight ? RenderSettings.ambientSkyColor : RenderSettings.ambientLight).linear;
            Color total = sky * 1.45f;
            Light sun = RenderSettings.sun;
            if (sun != null && sun.isActiveAndEnabled) total += sun.color.linear * (sun.intensity * Mathf.Max(0f, -sun.transform.forward.y));
            return new Color(Mathf.Max(total.r, DarkFloor), Mathf.Max(total.g, DarkFloor), Mathf.Max(total.b, DarkFloor), 1f);
        }

        private static void EmitDrops(Transform root, Vector3 at, float radius, Color color, int count, float scale)
        {
            if (count <= 0) return;
            if (drops == null)
            {
                drops = NewEmitter(root, "SkyIslandDrops", BestiaryFxAtlas.MaterialOf(BestiaryFxTex.InkDrops2x2, BossRushFxBlend.Alpha, LitGain), DropCap);
                if (drops == null) return;
                BossRushFxKit.ApplyTileSheet(drops, BestiaryFxAtlas.TilesOf(BestiaryFxTex.InkDrops2x2));
                Weight(drops, 1.9f, 0.3f);
                Fade(drops, 0f, 0.7f);
            }
            Wake(drops);
            for (int i = 0; i < Mathf.Min(count, 32); i++)
            {
                float angle = UnityEngine.Random.value * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = at + outward * (radius * Mathf.Sqrt(UnityEngine.Random.value)) + Vector3.up * 0.08f;
                p.velocity = (outward * UnityEngine.Random.Range(0.6f, 2.2f) + Vector3.up * UnityEngine.Random.Range(2.2f, 4.2f)) * scale;
                p.startSize = UnityEngine.Random.Range(0.16f, 0.34f) * scale;
                p.startLifetime = UnityEngine.Random.Range(0.45f, 0.75f);
                p.rotation = UnityEngine.Random.Range(0f, 360f);
                p.angularVelocity = UnityEngine.Random.Range(-160f, 160f);
                p.startColor = color;
                drops.Emit(p, 1);
            }
        }

        private static ParticleSystem NewDust(Transform root)
        {
            ParticleSystem ps = NewEmitter(root, "SkyIslandDust", BestiaryFxAtlas.MaterialOf(BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, LitGain), DustCap);
            if (ps == null) return null;
            Weight(ps, -0.012f, DustDrag);
            Fade(ps, 0.10f, 0.35f);
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            // 先快后慢地长大：刚扬起来那一下最有劲
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, DustBorn, 0f, 3.2f), new Keyframe(1f, DustGrown, 0.35f, 0f)));
            // 排在预警圈下面：尘再厚也盖不住下一圈在哪
            ps.GetComponent<ParticleSystemRenderer>().sortingOrder = SkyIslandGroundRing.SortingOrder - 3;
            return ps;
        }

        /// <summary>坠力与阻力：阻力让颗粒先快后慢。</summary>
        private static void Weight(ParticleSystem ps, float gravity, float drag)
        {
            ParticleSystem.MainModule main = ps.main;
            main.gravityModifier = gravity;
            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = drag > 0f;
            limit.limit = 1000f;
            limit.dampen = 0f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
        }

        /// <summary>一生里的不透明度：<paramref name="rise"/> 之前淡入，<paramref name="hold"/> 之后淡出。</summary>
        private static void Fade(ParticleSystem ps, float rise, float hold)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(rise > 0f ? 0f : 1f, 0f), new GradientAlphaKey(1f, Mathf.Max(0.001f, rise)), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = gradient;
        }

        private static ParticleSystem NewEmitter(Transform root, string name, Material material, int cap)
        {
            if (material == null) return null;
            GameObject holder = new GameObject(name);
            if (root != null) holder.transform.SetParent(root, false);
            ParticleSystem ps = BossRushFxKit.CreateEmitter("Grain", holder.transform, Vector3.zero, material, cap, true);
            if (ps == null) { UnityEngine.Object.Destroy(holder); return null; }
            // 只由 Emit 逐颗放：发射与形状模块都关掉，位置和速度全由调用方给
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            return ps;
        }

        /// <summary>地图根停用再启用后发射器会停在非播放态，发之前补一次 Play。</summary>
        private static void Wake(ParticleSystem ps)
        {
            if (!ps.isPlaying) ps.Play();
        }

        /// <summary>由 <see cref="SkyIslandImpactFx.ResetStaticCaches"/> 收。</summary>
        internal static void ResetStaticCaches()
        {
            foreach (ParticleSystem ps in new[] { dust, drops, shards, sparks })
                if (ps != null) UnityEngine.Object.Destroy(ps.transform.parent.gameObject);
            dust = drops = shards = sparks = null;
        }
    }

    /// <summary>
    /// 贴在地上的一块画：扫开的雾环、砸出来的湿土印。两点直线把带宽拉成直径，就是一块平铺在地面上的方图
    /// （同 <see cref="SkyIslandImpactFx.CreateDisc"/>）。从一个半径长到另一个半径、慢慢淡掉，然后自毁；不参与判定。
    /// </summary>
    internal sealed class SkyIslandGroundTrace : MonoBehaviour
    {
        private LineRenderer line;
        private Color color;
        private float from, to, seconds, hold, age;

        /// <param name="hold">先停多久（占总时长的比例）再开始淡。</param>
        internal static void Spawn(Transform root, Vector3 at, BestiaryFxTex tex, float from, float to, Color color, float seconds, float hold, int order)
        {
            // 与 SkyIslandGrain 同一档材质：颜色由 Lit 折算过
            Material material = BestiaryFxAtlas.MaterialOf(tex, BossRushFxBlend.Alpha, 2f);
            if (material == null) return;
            GameObject go = new GameObject("SkyIslandGroundTrace");
            if (root != null) go.transform.SetParent(root, false);
            go.transform.localPosition = SkyIslandImpactFx.GroundLocal(root, at) - Vector3.up * 0.03f;
            // 绕 X 转 90° 躺平，再在平面里随便转一个方向：同一张图不会每次一个样
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = false;
            line.positionCount = 2;
            line.numCapVertices = 0;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingOrder = SkyIslandGroundRing.SortingOrder + order;
            line.sharedMaterial = material;
            SkyIslandGroundTrace trace = go.AddComponent<SkyIslandGroundTrace>();
            trace.line = line;
            trace.color = color;
            trace.from = from;
            trace.to = to;
            trace.seconds = Mathf.Max(0.05f, seconds);
            trace.hold = Mathf.Clamp(hold, 0f, 0.95f);
            trace.Step(0f);
        }

        private void Update()
        {
            age += Time.deltaTime;
            float k = age / seconds;
            if (k >= 1f) { Destroy(gameObject); return; }
            Step(k);
        }

        private void Step(float k)
        {
            float radius = Mathf.Lerp(from, to, BossRushUI.EaseOut(k));
            line.SetPosition(0, new Vector3(-radius, 0f, 0f));
            line.SetPosition(1, new Vector3(radius, 0f, 0f));
            line.widthMultiplier = radius * 2f;
            Color c = color;
            c.a *= 1f - BossRushUI.SmoothStep(Mathf.Clamp01((k - hold) / (1f - hold)));
            line.startColor = c;
            line.endColor = c;
        }
    }
}
