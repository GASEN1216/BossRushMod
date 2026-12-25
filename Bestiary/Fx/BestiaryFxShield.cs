// ============================================================================
// BestiaryFxShield.cs - 百兽志特效库：护盾（限时全向护盾与正面减伤的受击闪光）
// ============================================================================
// 2026-12-01 F 包搬库时原样拆出，行为不变。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 收容队长的电磁护盾：胸口高度一层朝镜头的细环薄壳（几层细环错开淡入淡出、缓缓外扩，读成「一层在流动的能量」），
    /// 壳面上爬着短电弧，脚下一圈淡淡的符印。Hit() 在受击点一闪、薄壳荡一圈（至多每 0.12 秒一次）；
    /// Break() 碎开：薄壳当帧消失，碎片与电弧炸开、一圈冲击、一声碎钟；Cancel() 静静淡出。不带灯。
    /// </summary>
    internal sealed class BestiaryFxShield : MonoBehaviour
    {
        private const float HitInterval = 0.12f;
        private const float ShellHeight = 0.95f;

        private ParticleSystem shell;
        private ParticleSystem arcs;
        private SpriteRenderer footing;
        private BestiaryFxStyle style;
        private Color glow;
        private float radius;
        private float shellSize;
        private float age;
        private float lastHit = -1f;
        private float seed;
        private bool done;

        internal static BestiaryFxShield Create(Vector3 at, float radius, BestiaryFxStyle style)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("BossRush_BestiaryShield");
                root.transform.position = at;
                BestiaryFxShield shield = root.AddComponent<BestiaryFxShield>();
                shield.Build(radius, style);
                return shield;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("护盾创建", e);
                if (root != null) Destroy(root);
                return null;
            }
        }

        private void Build(float r, BestiaryFxStyle s)
        {
            style = s;
            radius = Mathf.Clamp(r, 0.4f, 4f);
            shellSize = radius / BestiaryAbilityFx.RingRadius;
            glow = BestiaryAbilityFx.Glow(s);
            seed = UnityEngine.Random.value * 50f;
            Transform t = transform;
            footing = ArenaTrialsFx.FlatShape(t, "Footing", BossRushParticleShape.RuneInner, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            ArenaTrialsFx.SetRadius(footing, radius * 0.95f, ArenaTrialsFx.RuneInnerRadius);

            BestiaryFxEmitSpec spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Ring, BossRushFxBlend.Additive, BossRushFxKit.GainBright,
                BestiaryAbilityFx.A(BestiaryFxShared.PaperRice, 0.18f), BestiaryAbilityFx.A(glow, 0.16f));
            spec.FadeIn = 0.35f; spec.Area = 0.02f; spec.Height = ShellHeight; spec.Rate = 2.6f; spec.SizeMin = shellSize * 0.98f; spec.SizeMax = shellSize;
            spec.Life = 1.3f; spec.GrowFrom = 0.96f; spec.GrowTo = 1.05f;
            shell = BestiaryAbilityFx.Emitter(t, "Shell", spec);
            if (shell != null) shell.Emit(2);

            spec = BestiaryAbilityFx.Spec(BossRushParticleShape.Bolt, BossRushFxBlend.Additive, BossRushFxKit.GainHot,
                new Color(1f, 1f, 1f, 0.95f), BestiaryAbilityFx.A(glow, 0.8f));
            spec.Height = ShellHeight; spec.Rate = 2f + radius * 3f; spec.SizeMin = 0.32f; spec.SizeMax = 0.58f; spec.Life = 0.12f; spec.GrowTo = 0.8f;
            spec.Tex = BestiaryFxTex.ArcLong;
            arcs = BestiaryAbilityFx.Emitter(t, "Arcs", spec);
            if (arcs != null)
            {
                // 电弧在薄壳球面上出生（不是地面圆面）
                ParticleSystem.ShapeModule shape = arcs.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = radius * 0.92f;
                shape.radiusThickness = 0f;
                shape.rotation = Vector3.zero;
            }
        }

        /// <summary>每帧跟随角色（脚下位置）。</summary>
        internal void Follow(Vector3 at)
        {
            if (done || this == null) return;
            try { transform.position = at; }
            catch (Exception e) { BestiaryAbilityFx.Warn("护盾跟随", e); }
        }

        /// <summary>护盾挡下一发：受击点一颗小亮芯 + 几道电火星，薄壳荡开一圈（至多每 0.12 秒一次，连射不会堆满屏）。</summary>
        internal void Hit(Vector3 at)
        {
            if (done || this == null) return;
            try
            {
                if (lastHit >= 0f && age - lastHit < HitInterval) return;
                lastHit = age;
                BestiaryAbilityFx.Play(at, BossRushFxKit.Glint(glow, 0.6f, 0.14f));
                BossRushFxBurst sparks = BestiaryAbilityFx.Bits(BestiaryFxStyle.Spark, 5);
                sparks.Main = BestiaryAbilityFx.A(glow, 0.9f);
                sparks.SpeedMin = 2f;
                sparks.SpeedMax = 4f;
                BestiaryAbilityFx.Play(at, sparks);
                BestiaryAbilityFx.Play(transform.position + Vector3.up * ShellHeight,
                    BestiaryAbilityFx.Wave(BestiaryAbilityFx.A(glow, 0.6f), shellSize, 1.12f, 0.3f, false));
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("护盾受击", e);
            }
        }

        /// <summary>护盾结束：碎开退场（放电伤害由调用方另调 Impact）。</summary>
        internal void Break()
        {
            if (done || this == null) return;
            try
            {
                Vector3 feet = transform.position;
                Vector3 center = feet + Vector3.up * ShellHeight;
                if (shell != null) shell.Clear(true);
                End(0.3f);
                BestiaryAbilityFx.Play(center, BestiaryAbilityFx.Wave(BestiaryAbilityFx.A(glow, 0.85f), shellSize, 1.6f, 0.4f, false));
                // 碎片沿用玻璃碎屑的预设（细长菱形、会转、有重量），只换成护盾的颜色、从壳面向外炸
                BossRushFxBurst shards = BestiaryAbilityFx.Bits(BestiaryFxStyle.Glass, 16);
                shards.Main = BestiaryAbilityFx.A(glow, 0.9f);
                shards.End = BestiaryAbilityFx.A(glow, 0f);
                shards.SpeedMin = 3f;
                shards.SpeedMax = 6f;
                shards.ShapeRadius = radius * 0.8f;
                shards.ShellOnly = true;
                BestiaryAbilityFx.Play(center, shards);
                BossRushFxBurst bolts = BestiaryAbilityFx.Bits(BestiaryFxStyle.Spark, 10);
                bolts.Main = BestiaryAbilityFx.A(glow, 0.9f);
                bolts.SpeedMin = 5f;
                bolts.SpeedMax = 9f;
                bolts.ShapeRadius = radius * 0.8f;
                BestiaryAbilityFx.Play(center, bolts);
                BestiaryAbilityFx.Play(center, BossRushFxKit.Glint(glow, 1.6f, 0.22f));
                BestiaryAbilityFx.Play(feet + Vector3.up * ArenaTrialsFx.GroundLift,
                    BestiaryAbilityFx.Wave(BestiaryAbilityFx.A(glow, 0.75f), radius * 0.85f, 2.2f, 0.5f, true));
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxBellShatter, feet);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("护盾破碎", e);
            }
        }

        /// <summary>静默退场：薄壳不再生新层，现有几层与符印 0.5 秒内淡尽。</summary>
        internal void Cancel()
        {
            if (done || this == null) return;
            try { End(0.5f); }
            catch (Exception e) { BestiaryAbilityFx.Warn("护盾收回", e); }
        }

        private void End(float seconds)
        {
            if (done) return;
            done = true;
            enabled = false;
            ArenaTrialsFx.Retire(gameObject, seconds);
        }

        private void Update()
        {
            if (done) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            try
            {
                age += dt;
                float appear = BossRushUI.SmoothStep(Mathf.Clamp01(age / 0.4f));
                ArenaTrialsFx.Tint(footing, glow, 0.2f * appear * (0.85f + 0.15f * Mathf.Sin(age * 2.3f + seed)));
                ArenaTrialsFx.Spin(footing, 14f * dt);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("护盾", e);
                End(0.3f);
            }
        }
    }
}
