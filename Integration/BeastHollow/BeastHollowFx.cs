// ============================================================================
// BeastHollowFx.cs - 百兽厅里会流动的东西：水底的光网与涟漪、尾端漂着的云、雷暴区的落雷、头一回进每处时的墨字地名
// ============================================================================
// 地景贴图是烘死的，这里补上活的那一层。贴图和水面网格由 tools/beast_hall_fx.py 出，跟着地景一起打包。
//   水：16 帧首尾相接的光网，前后两帧叠着淡；只画你附近的水。踩进水里荡开涟漪，考古学家也一样。
//   云：两层朝不同方向漂，岚君从中间游过去；浮岛之间另有几缕薄的。
//   雷：只劈雷暴区的晶簇和枯树，不劈人；一次一道，隔五到十二秒。
//   地名：一趟里每处只出一回，前一句没演完就等着，走开了就不补。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal sealed class BeastHollowFx : IDisposable
    {
        /// <summary>水面各处轮流亮、轮流暗，光网才不是一张平铺的网。</summary>
        private struct Drift
        {
            internal float A, B;

            internal float Evaluate(float now) { return 0.62f + 0.24f * Mathf.Sin(now * 0.53f + A) + 0.22f * Mathf.Sin(now * 0.37f + B); }
        }

        private sealed class Pool
        {
            internal Vector3 Centre;
            internal float Rx, Rz, Cos, Sin;
            internal Color Tint;
            /// <summary>光网多亮：开阔的水最亮，小水洼淡，黏糊糊的没有。</summary>
            internal float Gain;
            internal GameObject Piece;
            internal Mesh Mesh;
            internal Vector2[] Cell, Uv;
            internal Color[] Shade;
            internal float[] Edge;
            internal Drift[] Swell;

            /// <summary>离水心几成远，1 是水边。</summary>
            internal float Reach(Vector3 p)
            {
                float x = p.x - Centre.x, z = Centre.z - p.z;
                return new Vector2((x * Cos - z * Sin) / Rx, (x * Sin + z * Cos) / Rz).magnitude;
            }
        }

        private sealed class Layer
        {
            internal Mesh Mesh;
            internal Vector2[] Base, Uv;
            internal Vector2 Drift;
        }

        /// <summary>两截线头之间时不时跳一下的电。</summary>
        private sealed class Arc
        {
            internal Vector3 From, To;
            internal float Amp, Every, Phase;
            internal LineRenderer Line;
        }

        private sealed class Walker
        {
            internal Transform Body;
            internal Vector3 Last;
        }

        private const int Frames = 4;
        private const float FramePad = 6f / 256f, FramesPerSecond = 3.4f, WaterWithin = 24f, SkyFrom = 32f;
        private readonly BeastHollowScenery scenery;
        private readonly BeastHollowExhibits exhibits;
        private readonly List<Pool> pools = new List<Pool>(), near = new List<Pool>();
        private readonly List<Layer> layers = new List<Layer>();
        private readonly List<Walker> walkers = new List<Walker>();
        private readonly List<Vector3> strikes = new List<Vector3>();
        private readonly List<Arc> arcs = new List<Arc>();
        private readonly GameObject sky;
        private ParticleSystem ripples, drops, glints;
        private LineRenderer bolt, halo;
        private GameObject flash;
        private float nextNear, nextDrip, nextGlint, nextStrike, struck = -9f;
        private Vector3 struckAt;
        private bool lit;
        private readonly bool[] announced = new bool[9];
        private int room = -1;
        private float since;

        internal BeastHollowFx(BeastHollowScenery scenery, BeastHollowExhibits exhibits, params CharacterMainControl[] visitors)
        {
            this.scenery = scenery;
            this.exhibits = exhibits;
            foreach (CharacterMainControl visitor in visitors) walkers.Add(new Walker { Body = visitor.transform, Last = visitor.transform.position });
            sky = new GameObject("CloudLayers");
            sky.transform.SetParent(scenery.Root.transform, false);
            Water();
            Clouds();
            Storm();
            foreach (HollowSpot spot in exhibits.Spots) if (spot.Known && spot.Family.Id == "si_stardust_swarm") Fireflies(spot.Local);
            nextStrike = Time.time + 6f;
        }

        // ---------------- 搭起来 ----------------

        private Material Sheet(string name, Texture2D texture, BossRushFxBlend blend)
        {
            Material template = BossRushFxMaterials.Get(blend);
            if (template == null) throw new InvalidOperationException("特效材质不可用");
            Material material = scenery.Own(new Material(template) { name = "BossRush_Hollow_" + name });
            material.mainTexture = texture;
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
            return material;
        }

        private static void Quiet(GameObject piece)
        {
            MeshRenderer renderer = piece.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Water()
        {
            Mesh whole;
            Texture2D texture;
            scenery.Read("Water", true, out whole, out texture);
            var source = new BeastHollowScenery.SliceSource(whole);
            Material material = Sheet("Water", texture, BossRushFxBlend.Additive);
            List<BossRushJsonValue> rows = scenery.Layout.GetArray("pools"), cut = scenery.Layout.GetArray("water");
            for (int i = 0; i < rows.Count; i++)
            {
                float[] v = BeastHollowScenery.Numbers(rows[i]);
                var pool = new Pool { Centre = BeastHollowScenery.Point(v), Rx = v[3], Rz = v[4], Cos = Mathf.Cos(v[5]), Sin = Mathf.Sin(v[5]), Tint = Color.Lerp(new Color(v[6], v[7], v[8]), Color.white, 0.45f), Gain = v[9] <= 0f ? 0f : Mathf.Lerp(0.16f, 0.46f, v[9] * 2f) };
                Mesh slice = scenery.Cut(source, cut[i].AsInt(0), cut[i + 1].AsInt(0));
                Vector3[] at = slice.vertices;
                Vector2[] cell = slice.uv;
                int[] index = slice.triangles;
                int n = at.Length;
                var twice = new Vector3[n * 2];
                var order = new int[index.Length * 2];
                pool.Edge = new float[n];
                pool.Swell = new Drift[n];
                pool.Cell = new Vector2[n];
                pool.Uv = new Vector2[n * 2];
                pool.Shade = new Color[n * 2];
                for (int k = 0; k < n; k++)
                {
                    twice[k] = twice[k + n] = at[k];
                    pool.Cell[k] = (Vector2.one * FramePad + cell[k] * (1f - FramePad * 2f)) / Frames;
                    pool.Swell[k] = new Drift { A = at[k].x * 1.1f + at[k].z * 0.7f, B = at[k].z * 1.7f - at[k].x * 0.9f };
                    pool.Edge[k] = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.88f, pool.Reach(at[k])));
                }
                for (int k = 0; k < index.Length; k++) { order[k] = index[k]; order[k + index.Length] = index[k] + n; }
                slice.Clear();
                slice.vertices = twice;
                slice.triangles = order;
                slice.RecalculateBounds();
                slice.MarkDynamic();
                pool.Mesh = slice;
                pool.Piece = scenery.Piece("Water", scenery.Root.transform, slice, material);
                Quiet(pool.Piece);
                pool.Piece.SetActive(false);
                pools.Add(pool);
            }
            ripples = Flat("Ripples", BossRushParticleShape.Ripple, 60, 1.5f, 1f, 4.6f);
            glints = Flat("Glints", BossRushParticleShape.Star, 40, 0.7f, 0.7f, 1.2f);
            Material dot = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, 1f);
            drops = BossRushFxKit.CreateEmitter("Drops", scenery.Root.transform, Vector3.zero, dot, 60, false);
            if (drops == null) return;
            ParticleSystem.MainModule main = drops.main;
            main.gravityModifier = 1f;
            main.startLifetime = 0.42f;
            drops.Play();
        }

        private ParticleSystem Flat(string name, BossRushParticleShape shape, int most, float life, float from, float to)
        {
            Material material = BossRushFxKit.GetShapeMaterial(shape, BossRushFxBlend.Additive, 1f);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, scenery.Root.transform, Vector3.zero, material, most, false);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = life;
            if (shape == BossRushParticleShape.Ripple) ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from, 0f, (to - from) * 2.2f), new Keyframe(1f, to, 0f, 0f)));
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = BossRushFxKit.FadeGradient(Color.white, new Color(1f, 1f, 1f, 0.6f), new Color(1f, 1f, 1f, 0f), 0.12f);
            ps.Play();
            return ps;
        }

        private void Clouds()
        {
            Mesh unused;
            Texture2D texture;
            scenery.Read("Cloud", false, out unused, out texture);
            texture.wrapMode = TextureWrapMode.Repeat;
            Material material = Sheet("Cloud", texture, BossRushFxBlend.Alpha);
            Sea(material, -10.5f, 25f, 0.7f, new Vector2(0.42f, 0.13f), 0);
            Sea(material, -5.9f, 33f, 0.34f, new Vector2(-0.62f, 0.21f), 1);

            Material wisp = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, 1f);
            ParticleSystem ps = BossRushFxKit.CreateEmitter("Wisps", sky.transform, new Vector3(0f, -1.8f, 67f), wisp, 26, false);
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = true;        // 走远会整组关掉，再打开得自己接着冒
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
            main.startSize = new ParticleSystem.MinMaxCurve(4f, 7.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.9f, 0.86f, 0.12f), new Color(0.8f, 0.9f, 1f, 0.17f));
            main.prewarm = true;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(48f, 2.4f, 25f);
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 1.6f;
            ParticleSystem.VelocityOverLifetimeModule drift = ps.velocityOverLifetime;
            drift.enabled = true;
            drift.x = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            drift.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.06f);
            drift.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.12f);
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = BossRushFxKit.FadeGradient(Color.white, Color.white, new Color(1f, 1f, 1f, 0f), 0.4f);
            ps.Play();
        }

        /// <summary>认识了的星屑萤群身边飘着光点，它们自己太小，白天的光底下看不出在亮。</summary>
        private void Fireflies(Vector3 at)
        {
            Material dot = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, 2.5f);       // 白天的草地很亮，淡了看不见
            ParticleSystem ps = BossRushFxKit.CreateEmitter("Fireflies", sky.transform, at + Vector3.up * 0.85f, dot, 22, false);
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = true;        // 走远会整组关掉，再打开得自己接着冒
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.46f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.32f, 0.9f), new Color(0.62f, 0.92f, 1f, 0.8f));
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.75f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 7f;
            ParticleSystem.NoiseModule stray = ps.noise;
            stray.enabled = true;
            stray.strength = 0.35f;
            stray.frequency = 0.6f;
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = BossRushFxKit.FadeGradient(Color.white, Color.white, new Color(1f, 1f, 1f, 0f), 0.35f);
            ps.Play();
        }

        /// <summary>铺在尾端深处的一层云。靠厅这边映着暖光，往外越来越冷；四边化开。</summary>
        private void Sea(Material material, float height, float tile, float thick, Vector2 drift, int order)
        {
            const int wide = 34, deep = 22;
            const float halfX = 33f, halfZ = 21f;
            var centre = new Vector3(0f, height, 67f);
            int n = (wide + 1) * (deep + 1);
            var at = new Vector3[n];
            var shade = new Color[n];
            var layer = new Layer { Base = new Vector2[n], Uv = new Vector2[n], Drift = drift / tile };
            for (int j = 0, k = 0; j <= deep; j++)
                for (int i = 0; i <= wide; i++, k++)
                {
                    float x = Mathf.Lerp(-halfX, halfX, i / (float)wide), z = Mathf.Lerp(-halfZ, halfZ, j / (float)deep);
                    at[k] = centre + new Vector3(x, 0f, z);
                    layer.Base[k] = new Vector2(x, z) / tile + Vector2.one * (0.37f * order);
                    float far = Mathf.InverseLerp(51f, 83f, at[k].z), edge = new Vector2(x / halfX, z / halfZ).magnitude;
                    shade[k] = Color.Lerp(new Color(0.86f, 0.72f, 0.64f), new Color(0.6f, 0.74f, 0.84f), far);
                    shade[k].a = thick * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, edge)));
                }
            var index = new int[wide * deep * 6];
            for (int j = 0, k = 0; j < deep; j++)
                for (int i = 0; i < wide; i++)
                {
                    int a = j * (wide + 1) + i, b = a + wide + 1;
                    index[k++] = a; index[k++] = b; index[k++] = a + 1;
                    index[k++] = a + 1; index[k++] = b; index[k++] = b + 1;
                }
            Mesh mesh = scenery.Own(new Mesh { name = "BossRush_HollowClouds" });
            mesh.MarkDynamic();
            mesh.vertices = at;
            mesh.colors = shade;
            mesh.uv = layer.Base;
            mesh.triangles = index;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            layer.Mesh = mesh;
            layers.Add(layer);
            GameObject piece = scenery.Piece("Cloud", sky.transform, mesh, material);
            Quiet(piece);
            piece.GetComponent<MeshRenderer>().sortingOrder = order;
        }

        private void Storm()
        {
            foreach (BossRushJsonValue row in scenery.Layout.GetArray("strikes")) strikes.Add(BeastHollowScenery.Point(BeastHollowScenery.Numbers(row)));
            foreach (BossRushJsonValue row in scenery.Layout.GetArray("arcs"))
            {
                float[] v = BeastHollowScenery.Numbers(row);
                var arc = new Arc { From = BeastHollowScenery.Point(v), To = new Vector3(v[3], v[4], v[5]), Amp = v[9], Every = v[10], Phase = arcs.Count * 0.83f };
                arc.Line = Bolt("Arc", 0.045f, Color.Lerp(new Color(v[6], v[7], v[8]), Color.white, 0.35f), BossRushFxKit.GainHot);
                if (arc.Line != null) arcs.Add(arc);
            }
            bolt = Bolt("Bolt", 0.13f, new Color(0.92f, 0.95f, 1f), BossRushFxKit.GainHot);
            halo = Bolt("BoltHalo", 0.85f, new Color(0.5f, 0.55f, 1f, 0.5f), BossRushFxKit.GainBright);
            if (strikes.Count > 0) flash = scenery.Lighting.AddLamp(scenery.Root.transform, scenery.World(strikes[0]), new Vector3(15f, 9f, 15f), Color.black);
        }

        private LineRenderer Bolt(string name, float width, Color color, float gain)
        {
            LineRenderer line = BossSignatureFx.Line(scenery.Root.transform, name, BossRushFxBlend.Additive, gain, width, 3);
            if (line == null) return null;
            line.alignment = LineAlignment.View;
            line.useWorldSpace = true;
            line.startColor = line.endColor = color;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.7f), new Keyframe(1f, 0.25f));
            line.enabled = false;
            return line;
        }

        // ---------------- 每帧 ----------------

        internal void Tick(Vector3 player, float now, float dt)
        {
            Vector3 local = scenery.Local(player);
            if (now >= nextNear)
            {
                nextNear = now + 0.25f;
                near.Clear();
                foreach (Pool pool in pools)
                {
                    float away = new Vector2(pool.Centre.x - local.x, pool.Centre.z - local.z).magnitude - Mathf.Max(pool.Rx, pool.Rz);
                    bool on = away < WaterWithin, lit = on && pool.Gain > 0f;
                    if (pool.Piece.activeSelf != lit) pool.Piece.SetActive(lit);
                    if (on) near.Add(pool);
                }
            }
            Flow(now);
            foreach (Walker walker in walkers) Wade(walker);
            Drip(now);
            bool up = local.z > SkyFrom;
            if (sky.activeSelf != up) sky.SetActive(up);
            if (up)
                foreach (Layer layer in layers)
                {
                    Vector2 shift = layer.Drift * now;
                    shift.x -= Mathf.Floor(shift.x);
                    shift.y -= Mathf.Floor(shift.y);
                    for (int i = 0; i < layer.Uv.Length; i++) layer.Uv[i] = layer.Base[i] + shift;
                    layer.Mesh.uv = layer.Uv;
                }
            foreach (Arc arc in arcs) Crackle(arc, local, now);
            Thunder(local, now);
        }

        private void Crackle(Arc arc, Vector3 local, float now)
        {
            float phase = (now + arc.Phase) % arc.Every;
            bool on = phase < 0.44f && (arc.From - local).sqrMagnitude < 26f * 26f;
            if (arc.Line.enabled != on) arc.Line.enabled = on;
            if (!on) return;
            const int joints = 12;
            arc.Line.widthMultiplier = 0.045f * Mathf.SmoothStep(0f, 1f, phase / 0.06f) * (1f - Mathf.SmoothStep(0f, 1f, (phase - 0.17f) / 0.27f));
            arc.Line.positionCount = joints;
            for (int i = 0; i < joints; i++)
            {
                float k = i / (joints - 1f), loose = Mathf.Sin(k * Mathf.PI) * arc.Amp * 2f;
                Vector3 p = Vector3.Lerp(arc.From, arc.To, k);
                p += new Vector3(Mathf.PerlinNoise(i * 1.7f, now * 9f) - 0.5f, Mathf.PerlinNoise(i * 1.7f + 40f, now * 9f) - 0.5f, Mathf.PerlinNoise(i * 1.7f + 80f, now * 9f) - 0.5f) * loose;
                arc.Line.SetPosition(i, scenery.World(p));
            }
        }

        private void Flow(float now)
        {
            float t = now * FramesPerSecond % (Frames * Frames);
            int a = (int)t, b = (a + 1) % (Frames * Frames);
            float mix = Mathf.SmoothStep(0f, 1f, t - a);
            Vector2 first = new Vector2(a % Frames, a / Frames) / Frames, second = new Vector2(b % Frames, b / Frames) / Frames;
            foreach (Pool pool in near)
            {
                int n = pool.Cell.Length;
                if (pool.Gain <= 0f) continue;
                Color one = pool.Tint, two = pool.Tint;
                for (int i = 0; i < n; i++)
                {
                    pool.Uv[i] = pool.Cell[i] + first;
                    pool.Uv[i + n] = pool.Cell[i] + second;
                    float level = pool.Edge[i] * pool.Gain * pool.Swell[i].Evaluate(now);
                    one.a = level * (1f - mix);
                    two.a = level * mix;
                    pool.Shade[i] = one;
                    pool.Shade[i + n] = two;
                }
                pool.Mesh.uv = pool.Uv;
                pool.Mesh.colors = pool.Shade;
            }
        }

        private Pool In(Vector3 local, float within)
        {
            foreach (Pool pool in near) if (Mathf.Abs(local.y - pool.Centre.y) < 0.8f && pool.Reach(local) < within) return pool;
            return null;
        }

        /// <summary>踩着水走：每半步荡开一圈，带起几滴。</summary>
        private void Wade(Walker walker)
        {
            if (walker.Body == null) return;
            Vector3 at = walker.Body.position, step = at - walker.Last;
            step.y = 0f;
            if (step.sqrMagnitude < 0.2f) return;
            walker.Last = at;
            if (step.sqrMagnitude > 9f) return;
            Vector3 local = scenery.Local(at);
            Pool pool = In(local, 0.86f);
            if (pool == null) return;
            Vector3 surface = new Vector3(local.x, Mathf.Max(local.y, pool.Centre.y) + 0.05f, local.z);
            Ring(surface, 0.62f, 0.75f);
            if (drops == null) return;
            for (int i = 0; i < 5; i++)
            {
                Vector2 way = UnityEngine.Random.insideUnitCircle;
                var drop = new ParticleSystem.EmitParams { position = surface + new Vector3(way.x, 0f, way.y) * 0.16f, velocity = new Vector3(way.x, UnityEngine.Random.Range(1.3f, 2.3f), way.y), startSize = UnityEngine.Random.Range(0.05f, 0.1f), startColor = new Color(0.8f, 0.95f, 1f, 0.7f) };
                drops.Emit(drop, 1);
            }
        }

        private void Ring(Vector3 at, float size, float strength)
        {
            if (ripples == null) return;
            ripples.Emit(new ParticleSystem.EmitParams { position = at, startSize = size, startColor = new Color(0.78f, 0.93f, 1f, strength) }, 1);
        }

        /// <summary>洞顶偶尔滴一滴；水面上时不时闪一下。</summary>
        private void Drip(float now)
        {
            if (near.Count == 0) return;
            if (now >= nextDrip)
            {
                nextDrip = now + UnityEngine.Random.Range(0.9f, 2.4f);
                Ring(Somewhere(0.6f), UnityEngine.Random.Range(0.3f, 0.5f), 0.5f);
            }
            if (now >= nextGlint && glints != null)
            {
                nextGlint = now + UnityEngine.Random.Range(0.12f, 0.4f);
                glints.Emit(new ParticleSystem.EmitParams { position = Somewhere(0.75f), startSize = UnityEngine.Random.Range(0.14f, 0.3f), startColor = new Color(0.92f, 0.98f, 1f, 0.8f) }, 1);
            }
        }

        private Vector3 Somewhere(float within)
        {
            Pool pool = near[UnityEngine.Random.Range(0, near.Count)];
            Vector2 p = UnityEngine.Random.insideUnitCircle * within;
            float u = p.x * pool.Rx, v = p.y * pool.Rz;
            return pool.Centre + new Vector3(u * pool.Cos + v * pool.Sin, 0.06f, u * pool.Sin - v * pool.Cos);
        }

        private void Thunder(Vector3 local, float now)
        {
            if (strikes.Count == 0 || bolt == null || halo == null) return;
            float age = now - struck;
            bool on = age < 0.34f;
            if (on)
            {
                // 亮两下：先一下最亮的，隔一眨眼再闪一下。
                float level = age < 0.09f ? 1f : age < 0.14f ? 0.25f : Mathf.Clamp01((0.34f - age) / 0.2f) * 0.8f;
                bolt.widthMultiplier = 0.13f * level;
                halo.widthMultiplier = 0.85f * level;
                ArenaPrototypeLighting.TintLamp(flash, new Color(1.5f, 1.6f, 2.6f) * level);
            }
            else if (lit) ArenaPrototypeLighting.TintLamp(flash, Color.black);
            if (lit != on) { lit = on; bolt.enabled = halo.enabled = on; }
            if (now < nextStrike) return;
            nextStrike = now + 1f;
            int pick = -1, seen = 0;
            for (int i = 0; i < strikes.Count; i++)
            {
                float away = new Vector2(strikes[i].x - local.x, strikes[i].z - local.z).magnitude;
                if (away < 2.5f || away > 14f || strikes[i] == struckAt) continue;
                if (UnityEngine.Random.Range(0, ++seen) == 0) pick = i;
            }
            if (pick < 0) return;
            nextStrike = now + UnityEngine.Random.Range(5f, 12f);
            struck = now;
            struckAt = strikes[pick];
            const int joints = 13;
            bolt.positionCount = halo.positionCount = joints;
            Vector3 lean = new Vector3(UnityEngine.Random.Range(-2.5f, 2.5f), 0f, UnityEngine.Random.Range(-1f, 2f));
            for (int i = 0; i < joints; i++)
            {
                float k = i / (joints - 1f);
                Vector3 p = struckAt + Vector3.up * (13f * k) + lean * k;
                if (i > 0) p += new Vector3(UnityEngine.Random.Range(-0.55f, 0.55f), 0f, UnityEngine.Random.Range(-0.3f, 0.3f));
                p = scenery.World(p);
                bolt.SetPosition(i, p);
                halo.SetPosition(i, p);
            }
            Vector3 at = scenery.World(struckAt);
            if (flash != null) flash.transform.position = at + Vector3.up * 1.2f;
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Sparks(new Color(0.62f, 0.7f, 1f), 16));
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(new Color(0.75f, 0.82f, 1f), 1.8f, 0.22f));
        }

        // ---------------- 地名 ----------------

        /// <summary>地名正挂着，或者站进了还没报过的一处。</summary>
        internal bool Naming(Vector3 player)
        {
            if (BestiaryFxInkBanner.Current != null) return true;
            int here = HollowMood.Room(scenery.Local(player));
            return here >= 0 && !announced[here];
        }

        /// <summary>站进一处半秒以后才报名字，只是路过边上不算；有人在说话就等他说完。</summary>
        internal void Announce(Vector3 player, float now, HollowVoice voice)
        {
            int here = HollowMood.Room(scenery.Local(player));
            if (here != room) { room = here; since = now; }
            if (here < 0 || announced[here] || now - since < 0.5f || BestiaryFxInkBanner.Current != null || !voice.Quiet(now)) return;
            announced[here] = true;
            string id = scenery.Layout.GetArray("bays")[here].AsString(null);
            BestiaryBiome biome = null;
            foreach (BestiaryBiome one in BestiaryData.Catalog.Biomes) if (one.Id == id) biome = one;
            if (biome == null) return;
            int known = 0, total = 0;
            foreach (HollowSpot spot in exhibits.Spots)
            {
                if (spot.Family.Biome != id) continue;
                total++;
                if (spot.Known) known++;
            }
            string name = BeastHollowMap.Short(biome);
            BestiaryFxInkBanner.Show(L10n.T(name + "　认得 " + known + " / " + total, name + "   " + known + " / " + total + " known"), 0.87f);
            voice.Speak(now, BestiaryFxInkBanner.TotalSeconds);
        }

        public void Dispose()
        {
            // 网格、材质、粒子都挂在厅里，跟着一起撤；还没演完的地名一起收掉。
            if (BestiaryFxInkBanner.Current != null) BestiaryFxInkBanner.ResetStaticCaches();
        }
    }
}
