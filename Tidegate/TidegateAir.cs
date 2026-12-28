using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 潮闸镇的水汽：贴着水面走的薄雾、拍在海堤和码头沿上的浪花、开闸后闸口翻的水沫、人和船蹚出来的涟漪。
    /// 粒子颜色每次发射时按当时的天光取，不自己发光，夜里就是暗的。只在玩家附近发，走远了自然停。
    /// </summary>
    internal sealed class TidegateAir : IDisposable
    {
        private const int MaxRipples = 12;
        private const float RippleLife = 1.8f, SprayRange = 25f, OutflowRange = 34f;
        private static readonly int RippleCountId = Shader.PropertyToID("_TidegateRippleCount"), RipplesId = Shader.PropertyToID("_TidegateRipples");

        /// <summary>会被浪拍的沿（Unity 坐标，两端 x、z）：海堤、码头岸壁、栈桥头、挖沙船、灯塔岬南岸。</summary>
        private static readonly Vector4[] Shores =
        {
            new Vector4(34f, -26.4f, 44f, -26.4f), new Vector4(48f, -26.6f, 57f, -26.6f), new Vector4(68f, -26.6f, 72f, -26.6f),
            new Vector4(-88f, -40.6f, -62f, -40.6f), new Vector4(-45f, -40.6f, -43f, -40.6f), new Vector4(-37f, -40.6f, -29f, -40.6f),
            new Vector4(-60.4f, -61f, -60.4f, -66f), new Vector4(-60f, -66.8f, -46f, -66.8f), new Vector4(30f, -64.6f, 42f, -64.6f),
            new Vector4(62f, -64.6f, 66.5f, -64.4f), new Vector4(74f, -64.6f, 80f, -64.8f), new Vector4(82f, -64.4f, 88f, -63.4f),
        };

        private readonly TidegateWorld world;
        private readonly TidegateTide tide;
        private readonly TidegateEnemies enemies;
        private readonly CharacterMainControl player;
        private readonly Vector4[] ripples = new Vector4[MaxRipples];
        private readonly List<CharacterMainControl> waders = new List<CharacterMainControl>();
        private readonly GameObject root;
        private readonly ParticleSystem mist, splash, drops, spume;
        private float nextMist, nextSpray, nextStep, nextIdle, nextWaders, outflow, outflowDebt, outflowWidth = 3.4f;
        private Vector3 outflowAt, outflowTo;
        private int uploaded = -1;
        private bool disposed;

        internal TidegateAir(TidegateWorld world, TidegateTide tide, TidegateEnemies enemies, CharacterMainControl player)
        {
            this.world = world;
            this.tide = tide;
            this.enemies = enemies;
            this.player = player;
            root = new GameObject("TidegateAir");
            root.transform.SetParent(world.Root.transform, false);
            Material puff = Painted(BestiaryFxTex.MistPuff, BossRushParticleShape.Wisp), burst = Painted(BestiaryFxTex.WaterSplash, BossRushParticleShape.Wisp);
            mist = Emitter("Mist", puff, 14, 0f, 0.28f, 0.72f, new Keyframe(0f, 0.8f), new Keyframe(1f, 1.25f));
            splash = Emitter("Splash", burst, 40, 0f, 0.12f, 0.35f, new Keyframe(0f, 0.45f), new Keyframe(0.35f, 1f), new Keyframe(1f, 1.18f));
            drops = Emitter("Drops", BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft), 160, 1.25f, 0.05f, 0.6f, new Keyframe(0f, 1f), new Keyframe(1f, 0.55f));
            spume = Emitter("Spume", puff, 60, 0f, 0.14f, 0.35f, new Keyframe(0f, 0.55f), new Keyframe(1f, 1.5f));
            // 水花贴图的底边是水面，支点放在底边，长大时往上窜而不是往水下长。
            if (splash != null) splash.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0f, 0.36f, 0f);
            if (drops != null)
            {
                ParticleSystemRenderer r = drops.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.045f;
                r.lengthScale = 1f;
            }
        }

        /// <summary>画师的手绘图优先；那一包没装时退回程序画的烟缕。</summary>
        private static Material Painted(BestiaryFxTex tex, BossRushParticleShape spare)
        {
            Material painted = BestiaryFxAtlas.Available(tex) ? BestiaryFxAtlas.MaterialOf(tex, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft) : null;
            return painted != null ? painted : BossRushFxKit.GetShapeMaterial(spare, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
        }

        private ParticleSystem Emitter(string name, Material material, int max, float gravity, float fadeIn, float hold, params Keyframe[] size)
        {
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, root.transform, Vector3.zero, material, max, true);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.gravityModifier = gravity;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0.85f, hold), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
            colour.enabled = true;
            colour.color = new ParticleSystem.MinMaxGradient(gradient);
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(size));
            ps.Play();
            return ps;
        }

        internal void Tick(Vector3 position, float dt)
        {
            if (disposed) return;
            TickMist(position);
            TickSpray(position);
            TickOutflow(position, dt);
            TickWaders(position);
            TickRipples(dt);
        }

        // ---------------- 雾、浪花、闸口水沫 ----------------
        /// <summary>薄雾只在水面和露出来的滩涂上，一大片一大片慢慢挪；晴天正午最淡，早晚和雨天浓一些。</summary>
        private void TickMist(Vector3 position)
        {
            if (mist == null || Time.time < nextMist) return;
            nextMist = Time.time + UnityEngine.Random.Range(0.9f, 1.5f);
            Vector2 away = UnityEngine.Random.insideUnitCircle * 19f;
            Vector3 at = new Vector3(position.x + away.x, 0f, position.z + away.y);
            float bed = world.BedAt(at), water = tide.WaterLevelAt(at);
            if (bed > 0.45f) return; // 街上和院子里不起雾
            at.y = Mathf.Max(bed, water) + UnityEngine.Random.Range(0.5f, 1.1f);
            Color light = tide.Daylight;
            light.a = Mathf.Lerp(0.055f, 0.105f, Mathf.Clamp01(tide.NightFactor * 0.7f + (tide.Phase == TidegateTidePhase.Low ? 0.25f : 0f)));
            Emit(mist, at, new Vector3(-0.26f, 0.012f, 0.34f) * UnityEngine.Random.Range(0.7f, 1.3f), UnityEngine.Random.Range(6.5f, 10.5f), UnityEngine.Random.Range(9f, 13f), light, UnityEngine.Random.Range(-6f, 6f));
        }

        private void TickSpray(Vector3 position)
        {
            if (Time.time < nextSpray) return;
            nextSpray = Time.time + UnityEngine.Random.Range(0.55f, 1.25f);
            Vector4 shore = Shores[UnityEngine.Random.Range(0, Shores.Length)];
            // 随机挑一段沿，再挑离玩家近的那一截；这一段太远就等下一次。
            float t = Nearest(shore, position) + UnityEngine.Random.Range(-1f, 1f) * 9f / Mathf.Max(1f, new Vector2(shore.z - shore.x, shore.w - shore.y).magnitude);
            t = Mathf.Clamp01(t);
            Vector3 at = new Vector3(Mathf.Lerp(shore.x, shore.z, t), 0f, Mathf.Lerp(shore.y, shore.w, t));
            float dx = at.x - position.x, dz = at.z - position.z;
            if (dx * dx + dz * dz > SprayRange * SprayRange) return;
            float depth = tide.Level - world.BedAt(at);
            if (depth < 0.55f) return; // 潮位够不着这道沿
            at.y = tide.Level;
            float strength = UnityEngine.Random.Range(0.45f, 1f) * Mathf.Clamp01(depth / 1.3f);
            Surf(at, strength);
        }

        /// <summary>一道浪拍上去：两三朵错开的水花、一把往上抛的水珠、落下来的一团水沫。</summary>
        internal void Surf(Vector3 at, float strength)
        {
            Color light = tide.Daylight;
            int crowns = strength > 0.7f ? 3 : 2;
            for (int i = 0; i < crowns; i++)
            {
                light.a = UnityEngine.Random.Range(0.5f, 0.75f);
                Vector3 p = at + new Vector3(UnityEngine.Random.Range(-0.8f, 0.8f), -0.05f, UnityEngine.Random.Range(-0.15f, 0.15f));
                Emit(splash, p, new Vector3(0f, 0.15f, 0f), UnityEngine.Random.Range(0.9f, 1.5f) * (0.55f + 0.6f * strength), UnityEngine.Random.Range(0.42f, 0.62f), light, 0f);
            }
            Spatter(at, Mathf.RoundToInt(8f + 14f * strength), 1.6f + 1.9f * strength, 0.9f);
            light.a = 0.16f + 0.14f * strength;
            Emit(spume, at + Vector3.up * 0.25f, new Vector3(-0.2f, 0.35f, 0.25f), 1.1f + 1.1f * strength, UnityEngine.Random.Range(0.9f, 1.4f), light, UnityEngine.Random.Range(-20f, 20f));
            Ripple(at + new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), 0f, -0.5f), 0.5f + 0.4f * strength);
        }

        private void Spatter(Vector3 at, int count, float speed, float spread)
        {
            Color light = tide.Daylight;
            for (int i = 0; i < count; i++)
            {
                Vector2 side = UnityEngine.Random.insideUnitCircle;
                light.a = UnityEngine.Random.Range(0.45f, 0.9f);
                Emit(drops, at + new Vector3(side.x * spread * 0.6f, 0.04f, side.y * 0.15f), new Vector3(side.x * spread, speed * UnityEngine.Random.Range(0.45f, 1f), side.y * spread * 0.7f),
                    UnityEngine.Random.Range(0.035f, 0.085f), UnityEngine.Random.Range(0.45f, 0.85f), light, 0f);
            }
        }

        /// <summary>大闸在放水：闸口翻多大的沫、多宽一股由机关那边按水头和潮位给。</summary>
        internal void SetOutflow(Vector3 at, Vector3 toward, float strength, float halfWidth)
        {
            outflowAt = at;
            outflowWidth = halfWidth;
            outflowTo = toward;
            outflow = strength;
        }

        private void TickOutflow(Vector3 position, float dt)
        {
            float dx = outflowAt.x - position.x, dz = outflowAt.z - position.z;
            if (outflow < 0.05f || dx * dx + dz * dz > OutflowRange * OutflowRange) { outflowDebt = 0f; return; }
            outflowDebt += dt * (3f + 9f * outflow);
            Color light = tide.Daylight;
            while (outflowDebt >= 1f)
            {
                outflowDebt -= 1f;
                Vector3 at = outflowAt + new Vector3(UnityEngine.Random.Range(-outflowWidth, outflowWidth), 0.12f, 0f) + outflowTo * UnityEngine.Random.Range(0f, 2.6f);
                light.a = UnityEngine.Random.Range(0.12f, 0.26f) * (0.4f + 0.6f * outflow);
                Emit(spume, at, outflowTo * UnityEngine.Random.Range(1.2f, 2.4f) * outflow + Vector3.up * 0.4f, UnityEngine.Random.Range(0.9f, 1.8f), UnityEngine.Random.Range(0.8f, 1.5f), light, UnityEngine.Random.Range(-40f, 40f));
                if (UnityEngine.Random.value < 0.45f * outflow) Spatter(at, 3, 1.9f * outflow + 0.5f, 0.7f);
            }
        }

        private static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color colour, float spin)
        {
            if (ps == null) return;
            var p = new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = colour };
            if (spin != 0f) { p.rotation = UnityEngine.Random.Range(0f, 360f); p.angularVelocity = spin; }
            ps.Emit(p, 1);
        }

        private static float Nearest(Vector4 line, Vector3 p)
        {
            Vector2 a = new Vector2(line.x, line.y), d = new Vector2(line.z, line.w) - a;
            return Mathf.Clamp01(Vector2.Dot(new Vector2(p.x, p.z) - a, d) / Mathf.Max(0.01f, d.sqrMagnitude));
        }

        // ---------------- 涉水 ----------------
        private void TickWaders(Vector3 position)
        {
            float level = tide.WaterLevelAt(position), depth = level - position.y;
            if (depth > 0.03f && player != null && player.gameObject.activeInHierarchy)
            {
                Vector3 going = player.Velocity;
                going.y = 0f;
                bool moving = going.sqrMagnitude > 0.35f;
                if (moving && Time.time >= nextStep)
                {
                    nextStep = Time.time + 0.3f;
                    Vector3 at = new Vector3(position.x, level, position.z);
                    Ripple(at, player.Swimming ? 0.95f : 0.8f);
                    if (depth < 0.7f) Spatter(at + going.normalized * 0.15f, 4, 1.25f, 0.55f);
                    else if (player.Swimming) Spatter(at + going.normalized * 0.3f, 2, 0.8f, 0.4f);
                }
                else if (!moving && Time.time >= nextIdle) { nextIdle = Time.time + 1.4f; Ripple(new Vector3(position.x, level, position.z), 0.3f); }
            }
            if (enemies == null || Time.time < nextWaders) return;
            nextWaders = Time.time + 0.42f;
            waders.Clear();
            enemies.CollectNearby(position, 20f, waders);
            foreach (CharacterMainControl one in waders)
            {
                Vector3 at = one.transform.position;
                float surface = tide.WaterLevelAt(at);
                if (surface - at.y < 0.03f || one.Velocity.sqrMagnitude < 0.35f) continue;
                at.y = surface;
                Ripple(at, 0.7f);
                Spatter(at, 2, 1.1f, 0.5f);
            }
            waders.Clear();
        }

        /// <summary>水面上添一圈涟漪；满了就顶掉最老的那一圈。</summary>
        internal void Ripple(Vector3 at, float strength)
        {
            int slot = 0;
            for (int i = 0; i < MaxRipples; i++)
            {
                if (ripples[i].w <= 0f) { slot = i; break; }
                if (ripples[i].z > ripples[slot].z) slot = i;
            }
            ripples[slot] = new Vector4(at.x, at.z, 0f, strength);
        }

        private void TickRipples(float dt)
        {
            int count = 0;
            for (int i = 0; i < MaxRipples; i++)
            {
                Vector4 ring = ripples[i];
                if (ring.w <= 0f) continue;
                ring.z += dt;
                ripples[i] = Vector4.zero;
                if (ring.z < RippleLife) ripples[count++] = ring; // 往前挤紧，着色器只看前 count 个
            }
            if (count == 0 && uploaded == 0) return;
            uploaded = count;
            Shader.SetGlobalVectorArray(RipplesId, ripples);
            Shader.SetGlobalFloat(RippleCountId, count);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Shader.SetGlobalFloat(RippleCountId, 0f);
            if (root != null) UnityEngine.Object.Destroy(root);
        }
    }
}
