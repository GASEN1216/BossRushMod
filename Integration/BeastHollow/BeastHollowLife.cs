// ============================================================================
// BeastHollowLife.cs - 地底百兽厅里会动的东西：纸月亮、风车、浮石、篝火、浮尘、鼻息，骨架随认识的百兽亮起来
// ============================================================================
// 每认识一种，脊椎两侧多亮一盏灯，头骨也更暖一点；全部认识，它睁眼，会眨。位置与动法来自 BeastHollow.json。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal sealed class BeastHollowLife
    {
        private sealed class Mover
        {
            internal Transform Transform;
            internal Vector3 Axis;
            internal string How;
            internal float Amp, Speed, Phase;
        }

        private readonly BeastHollowScenery scenery;
        private readonly List<Mover> movers = new List<Mover>();
        private readonly List<Transform> fires = new List<Transform>();
        private readonly List<ParticleSystem> puffs = new List<ParticleSystem>();
        private readonly Mesh[] lids = new Mesh[4];
        private MeshFilter eyes;
        private Renderer eggRenderer;
        private readonly MaterialPropertyBlock eggBlock = new MaterialPropertyBlock();
        private bool awake;
        private float open, nextPuff, nextMood;
        private readonly ArenaLightLook want = new ArenaLightLook();
        private readonly ArenaLightLook look = new ArenaLightLook();
        private readonly float progress;
        private ParticleSystem gemGlow;
        private ParticleSystem.Particle[] halos;
        private float nextPulse;

        internal BeastHollowLife(BeastHollowScenery scenery, int known, int total)
        {
            this.scenery = scenery;
            progress = total > 0 ? (float)known / total : 0f;
            HollowMood.Sample(scenery.PlayerSpawn, look);
            Movers();
            Eyes();
            Lights();
            Motes();
            Breath();
            Gems(known);
            awake = total > 0 && known >= total;
            float warm = total > 0 ? (float)known / total : 0f;
            Material skull = scenery.Material("Skull");
            if (skull != null) skull.SetColor("_EmissionColor", Color.white * (0.1f + 0.5f * warm));
        }

        // ---------------- 搭起来 ----------------

        private void Movers()
        {
            Mesh whole;
            Texture2D texture;
            scenery.Read("Moving", true, out whole, out texture, BeastHollowScenery.ChunkDir, true);
            var source = new BeastHollowScenery.SliceSource(whole);
            Material material = scenery.Lit("Moving", texture, scenery.Layout.GetString("movingGlow", null));
            if (scenery.Layout.GetBool("movingDetail", false)) scenery.Dress(material, "Moving");
            foreach (BossRushJsonValue row in scenery.Layout.GetArray("moving"))
            {
                float[] at = BeastHollowScenery.Numbers(row.GetProperty("at")), axis = BeastHollowScenery.Numbers(row.GetProperty("axis"));
                GameObject go = scenery.Piece("Moving", scenery.Root.transform, scenery.Cut(source, row.GetInt("from", 0), row.GetInt("to", 0)), material);
                go.transform.localPosition = BeastHollowScenery.Point(at);
                if (row.GetString("how", "") == "egg") eggRenderer = go.GetComponent<MeshRenderer>();
                movers.Add(new Mover
                {
                    Transform = go.transform, Axis = BeastHollowScenery.Point(axis), How = row.GetString("how", "sway"),
                    Amp = row.GetFloat("amp", 0f), Speed = row.GetFloat("speed", 1f), Phase = movers.Count * 1.7f
                });
            }
        }

        private void Eyes()
        {
            Mesh whole;
            Texture2D texture;
            scenery.Read("Eyes", true, out whole, out texture);
            var source = new BeastHollowScenery.SliceSource(whole);
            List<BossRushJsonValue> cut = scenery.Layout.GetArray("eyes");
            for (int i = 0; i < lids.Length; i++) lids[i] = scenery.Cut(source, cut[i].AsInt(0), cut[i + 1].AsInt(0));
            eyes = scenery.Piece("Eyes", scenery.Root.transform, lids[0], scenery.Lit("Eyes", texture, null)).GetComponent<MeshFilter>();
        }

        /// <summary>光柱、极光、车灯、培养舱和火苗，一张小图管颜色和浓淡。</summary>
        private void Lights()
        {
            Mesh whole;
            Texture2D texture;
            scenery.Read("Light", true, out whole, out texture);
            var source = new BeastHollowScenery.SliceSource(whole);
            Material template = BossRushFxMaterials.Get(BossRushFxBlend.Additive);
            if (template == null) return;
            Material material = scenery.Own(new Material(template));
            material.mainTexture = texture;
            material.SetTexture("_BaseMap", texture);
            foreach (BossRushJsonValue row in scenery.Layout.GetArray("lights"))
            {
                GameObject go = scenery.Piece("Light", scenery.Root.transform, scenery.Cut(source, row.GetInt("from", 0), row.GetInt("to", 0)), material);
                go.transform.localPosition = BeastHollowScenery.Point(BeastHollowScenery.Numbers(row.GetProperty("at")));
                MeshRenderer renderer = go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (row.GetBool("fire", false)) fires.Add(go.transform);
            }
        }

        private void Motes()
        {
            foreach (BossRushJsonValue row in scenery.Layout.GetArray("motes"))
            {
                float[] v = BeastHollowScenery.Numbers(row);
                bool streak = v[14] > 0f, glow = v[15] > 0f;
                Material material = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, glow ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha, 1f);
                ParticleSystem ps = BossRushFxKit.CreateEmitter("Motes", scenery.Root.transform, BeastHollowScenery.Point(v), material, Mathf.CeilToInt(v[13] * 1.3f), false);
                if (ps == null) continue;
                float life = streak ? 1f : Mathf.Clamp(v[4] / Mathf.Max(0.05f, Mathf.Abs(v[7])), 3f, 7f);
                ParticleSystem.MainModule main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(v[12] * 2.6f, v[12] * 4.6f);
                main.startColor = new Color(v[9], v[10], v[11], glow ? 0.8f : 0.6f);
                main.prewarm = true;
                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = BeastHollowScenery.Point(v, 3);
                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = v[13] / life;
                ParticleSystem.VelocityOverLifetimeModule drift = ps.velocityOverLifetime;
                drift.enabled = true;
                drift.x = v[6];
                drift.y = v[7];
                drift.z = v[8];
                ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
                fade.enabled = true;
                fade.color = BossRushFxKit.FadeGradient(Color.white, Color.white, Color.white, 0.2f);
                if (streak)
                {
                    ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.lengthScale = 3f;
                    renderer.velocityScale = 0.05f;
                }
                ps.Play();
            }
        }

        /// <summary>睡着的它，每七秒从鼻孔吹出两口灰。</summary>
        private void Breath()
        {
            Material material = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, 1f);
            foreach (BossRushJsonValue row in scenery.Layout.GetArray("nostrils"))
            {
                ParticleSystem ps = BossRushFxKit.CreateEmitter("Breath", scenery.Root.transform, BeastHollowScenery.Point(BeastHollowScenery.Numbers(row)), material, 40, false);
                if (ps == null) continue;
                float side = ps.transform.localPosition.x < 0f ? -1f : 1f;
                ParticleSystem.MainModule main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.7f, 2.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1f);
                main.startColor = new Color(0.84f, 0.72f, 0.54f, 0.3f);
                ParticleSystem.VelocityOverLifetimeModule drift = ps.velocityOverLifetime;
                drift.enabled = true;
                drift.x = new ParticleSystem.MinMaxCurve(side * 0.1f, side * 0.7f);
                drift.y = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
                drift.z = new ParticleSystem.MinMaxCurve(-2.7f, -1.9f);
                ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2.2f));
                ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
                fade.enabled = true;
                fade.color = BossRushFxKit.FadeGradient(Color.white, Color.white, Color.white, 0.2f);
                puffs.Add(ps);
            }
        }

        /// <summary>脊椎两侧的记认灯：认识几种亮几盏。亮的、灭的各合成一份网格。</summary>
        private void Gems(int known)
        {
            List<BossRushJsonValue> rows = scenery.Layout.GetArray("gems");
            int lit = Mathf.Min(known, rows.Count);
            GemRow("Gems_lit", rows, 0, lit, new Color(0.86f, 0.44f, 0.14f), new Color(5.6f, 1.9f, 0.42f), 0.35f);
            GemRow("Gems_dark", rows, lit, rows.Count, new Color(0.74f, 0.58f, 0.41f), new Color(0.34f, 0.18f, 0.07f), 0f);
            if (lit == 0) return;
            Material halo = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, 1f);
            gemGlow = BossRushFxKit.CreateEmitter("GemHalos", scenery.Root.transform, Vector3.zero, halo, lit, false);
            if (gemGlow == null) return;
            halos = new ParticleSystem.Particle[lit];
            for (int i = 0; i < lit; i++)
            {
                // 晕光在晶体的近侧，深度测试仍会被前景骨面遮住。
                Vector3 towardCamera = new Vector3(-0.177f, 0.819f, -0.546f);
                halos[i].position = BeastHollowScenery.Point(BeastHollowScenery.Numbers(rows[i])) + towardCamera * 0.38f;
                halos[i].startLifetime = halos[i].remainingLifetime = 60f;
            }
            gemGlow.Play();
            PulseGems(Time.time);
        }

        private void PulseGems(float now)
        {
            if (gemGlow == null || now < nextPulse) return;
            nextPulse = now + 0.1f;
            for (int i = 0; i < halos.Length; i++)
            {
                float pulse = 0.8f + 0.2f * Mathf.Sin(now * 2f + i);
                halos[i].startSize = 1.85f * pulse;
                halos[i].startColor = new Color(1f, 0.68f, 0.27f, pulse);
            }
            gemGlow.SetParticles(halos, halos.Length);
        }

        /// <summary>六棱的琥珀，尖上透、腰上沉。每个切面深浅不一；灭着的芯子里留一点余温，看得出是石头，不是一个洞。</summary>
        private void GemRow(string name, List<BossRushJsonValue> rows, int from, int to, Color color, Color glow, float floor)
        {
            if (to <= from) return;
            const int sides = 6, tones = 16;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var uv = new List<Vector2>();
            for (int i = from; i < to; i++)
            {
                float[] v = BeastHollowScenery.Numbers(rows[i]);
                Vector3 c = BeastHollowScenery.Point(v), x = BeastHollowScenery.Point(v, 3), y = BeastHollowScenery.Point(v, 6), z = BeastHollowScenery.Point(v, 9);
                var upper = new Vector3[sides];
                var lower = new Vector3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float turn = (k + 0.13f * (i * 7 % 5)) * Mathf.PI * 2f / sides, wide = 0.17f + 0.025f * ((i + k * 3) % 3);
                    Vector3 way = x * (Mathf.Cos(turn) * wide) + z * (Mathf.Sin(turn) * wide);
                    upper[k] = c + way * 0.86f + y * 0.13f;
                    lower[k] = c + way - y * 0.09f;
                }
                for (int k = 0; k < sides; k++)
                {
                    int next = (k + 1) % sides;
                    float tone = ((i * 5 + k * 7) % tones + 0.5f) / tones;
                    Facet(vertices, triangles, uv, tone, c, c + y * 0.4f, upper[k], upper[next], 1f, 0.42f, 0.42f);
                    tone = ((i * 5 + k * 7 + 9) % tones + 0.5f) / tones;
                    Facet(vertices, triangles, uv, tone, c, upper[k], lower[k], lower[next], 0.42f, 0.12f, 0.12f);
                    Facet(vertices, triangles, uv, tone, c, upper[k], lower[next], upper[next], 0.42f, 0.12f, 0.42f);
                    Facet(vertices, triangles, uv, tone, c, c - y * 0.34f, lower[k], lower[next], 0.5f, 0.12f, 0.12f);
                }
            }
            Mesh mesh = scenery.Own(new Mesh { name = name });
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Texture2D skin = scenery.Own(new Texture2D(tones, tones, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp });
            Texture2D core = scenery.Own(new Texture2D(tones, tones, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp });
            for (int row = 0; row < tones; row++)
            {
                float tone = Mathf.Lerp(0.72f, 1.08f, (row * 11 % tones) / (tones - 1f));
                for (int k = 0; k < tones; k++)
                {
                    float clear = k / (tones - 1f), inner = Mathf.Lerp(floor, 1f, clear * clear) * tone;
                    Color body = color * (Mathf.Lerp(0.62f, 1.18f, clear) * tone);
                    skin.SetPixel(k, row, new Color(body.r, body.g, body.b, 1f));
                    core.SetPixel(k, row, new Color(inner, inner, inner, 1f));
                }
            }
            skin.Apply();
            core.Apply();
            Material material = scenery.Lit(name, skin, null);
            material.SetFloat("_Smoothness", 0.62f);
            material.SetTexture("_EmissionMap", core);
            material.SetColor("_EmissionColor", glow);
            scenery.Piece(name, scenery.Root.transform, mesh, material);
        }

        private static void Facet(List<Vector3> vertices, List<int> triangles, List<Vector2> uv, float tone, Vector3 centre, Vector3 a, Vector3 b, Vector3 c, float ua, float ub, float uc)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c - centre * 3f) < 0f) { Vector3 t = b; b = c; c = t; float u = ub; ub = uc; uc = u; }
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            uv.Add(new Vector2(ua, tone)); uv.Add(new Vector2(ub, tone)); uv.Add(new Vector2(uc, tone));
            triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
        }

        // ---------------- 每帧 ----------------

        internal void Tick(Vector3 player, float now, float dt)
        {
            foreach (Mover m in movers)
            {
                float angle;
                if (m.How == "spin" || m.How == "orbit") angle = now * m.Speed % 360f;
                else if (m.How == "egg")
                {
                    // 那颗大蛋隔一会儿拱一下。
                    float t = (now + 0.6f) % 6.7f;
                    float tap = Mathf.Sin(t * 15f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.66f)));
                    float distance = Vector3.Distance(player, m.Transform.position);
                    float near = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.75f, 8.5f, distance));
                    angle = tap * (0.020f + near * 0.077f) * Mathf.Rad2Deg;
                    if (eggRenderer != null)
                    {
                        float warmth = progress * 0.78f + Mathf.Abs(tap) * (0.08f + near * 0.27f);
                        eggBlock.SetColor("_EmissionColor", Color.white * (0.5f + 3.2f * warmth) * (0.65f + 0.35f * Mathf.Sin(now * 2.2f)));
                        eggRenderer.SetPropertyBlock(eggBlock);
                    }
                }
                else angle = Mathf.Sin(now * m.Speed + m.Phase) * m.Amp;
                m.Transform.localRotation = Quaternion.AngleAxis(angle, m.Axis);
            }
            for (int i = 0; i < fires.Count; i++)
            {
                float k = 1f + 0.18f * Mathf.Sin(now * 9f + i * 2f) + 0.1f * Mathf.Sin(now * 17f + i), thin = 1f / Mathf.Sqrt(k);
                fires[i].localScale = new Vector3(thin, k, thin);
            }
            if (now >= nextPuff)
            {
                nextPuff = now + 7f;
                foreach (ParticleSystem ps in puffs) ps.Emit(14);
            }
            if (awake) Blink(now, dt);
            PulseGems(now);
            scenery.LightGrove(scenery.Local(player), now);
            Mood(player, now, dt);
        }

        private void Blink(float now, float dt)
        {
            float beat = now % 5.3f, want = beat < 0.16f ? 0f : 3f;
            open = Mathf.MoveTowards(open, want, dt * (want > open ? 5f : 24f));
            Mesh lid = lids[Mathf.RoundToInt(open)];
            if (eyes.sharedMesh != lid) eyes.sharedMesh = lid;
        }

        private void Mood(Vector3 player, float now, float dt)
        {
            if (now >= nextMood)
            {
                nextMood = now + 0.25f;
                HollowMood.Sample(scenery.Local(player), want);
            }
            HollowMood.Mix(look, want, 1f - Mathf.Exp(-dt * 1.6f));
            scenery.Lighting.Look(look);
        }
    }
}
