// ============================================================================
// StormChampionBurial.cs - 冠军之影的必杀「流沙葬」（只有岚潮后钓出来的那只会；征程终章那只不变）
// ============================================================================
// 他化成沙沉下去，你脚下八米的沙往一处陷成漏斗，越陷越快、脚下越来越沉；沙忽然停住，底下亮起两只眼，随后整个人破沙而出。
//   往外跑，跑出当中那一圈；跑不出去就掐准翻滚。
// 由 SandstormChampionController.Fight 在两招之间问 Due、放 Cast；规矩（半血后、进画面、隔 12 秒、站 1.5 秒）同别的必杀。
// 沉在沙里时无敌（贴身伤害也跟着停）；中途收场由控制器的 StopBattle 恢复。
// ============================================================================

using System;
using System.Collections;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormChampionBurial
    {
        private static readonly StormInk Ink = new StormInk(new Color(0.9f, 0.66f, 0.36f), BossSignatureFx.GoldWhite, new Color(0.5f, 0.39f, 0.26f), BestiaryFxTex.MistPuff, BestiaryFxStyle.Dust);

        private readonly SandstormChampionController owner;
        private readonly CharacterMainControl boss;
        private readonly SandstormChampionBody body;
        private float readyAt = -1f;

        /// <summary>读数（实机验收读回）。</summary>
        internal int Casts;

        private StormChampionBurial(SandstormChampionController owner, CharacterMainControl boss, SandstormChampionBody body)
        {
            this.owner = owner;
            this.boss = boss;
            this.body = body;
        }

        /// <summary>地图版、岚潮后才有；征程那只返回 null。联机房间里也没有（BossSignatureStrike.Available）：漏斗只围着本机主角。</summary>
        internal static StormChampionBurial For(SandstormChampionController owner, CharacterMainControl boss, SandstormChampionBody body, bool mapVersion)
        {
            if (!BossSignatureStrike.Available) return null;
            return mapVersion && StormSurgeState.AfterFlip ? new StormChampionBurial(owner, boss, body) : null;
        }

        internal bool Due(float ratio)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || boss == null || !BossSignatureStrike.Available) return false;
            bool open = ratio <= StormBossRules.UltimateLife;
            if (open && readyAt < 0f) readyAt = Time.time + BossSignatureRules.UltimateFirstDelay;
            return BossSignatureRules.UltimateReady(open, BossSignatureStrike.InView(boss),
                StormBossActor.Flat(player.transform.position - boss.transform.position).magnitude <= StormBossRules.FunnelUseRange, Time.time, readyAt);
        }

        internal IEnumerator Cast()
        {
            Casts++;
            readyAt = Time.time + StormBossRules.FunnelSink + StormBossRules.FunnelHush + BossSignatureRules.UltimateInterval;
            Vector3 center = StormBossActor.Ground(CharacterMainControl.Main.transform.position);
            float total = StormBossRules.FunnelSink + StormBossRules.FunnelHush;
            Funnel funnel = Funnel.Open(center, owner, boss);
            BossSignatureTell.Begin(boss, owner, 0.45f);
            BossSignatureTell.Say(boss, L10n.T("沙底见吧。", "See you beneath the sand."));
            SandstormChampionAssetManager.PlaySandBurst(boss.transform.position, 1.6f, 14, SandstormChampionConfig.WarningColor);
            if (body != null) body.SetVisibility(0f);
            boss.Health.SetInvincible(true);
            for (float t = 0f; t < total && owner.IsFighting; t += Time.deltaTime)
            {
                CharacterMainControl player = CharacterMainControl.Main;
                Vector3 to = StormBossActor.Flat(center - player.transform.position);
                float k = Mathf.Clamp01(t / StormBossRules.FunnelSink), d = to.magnitude;
                if (t < StormBossRules.FunnelSink && d < StormBossRules.FunnelRadius && d > 0.5f)
                {
                    // 往里陷，还带一点打转；越陷越沉
                    float pull = StormBossRules.FunnelPull * Mathf.Lerp(0.35f, 1f, k);
                    BossSignatureStrike.Drag(player, to / d * pull + StormFx.Side(to / d) * (pull * 0.35f), Mathf.Lerp(1f, 0.62f, k));
                }
                yield return null;
            }
            if (!owner.IsFighting) { if (funnel != null) funnel.End(0.2f); yield break; }
            boss.SetPosition(center + Vector3.up * SpawnPositionHelper.DefaultLiftOffset);
            boss.Health.SetInvincible(false);
            if (body != null) { body.SetVisibility(1f); body.Flare(1f); }
            if (funnel != null) funnel.Burst();
            owner.HoldContact(BossSignatureRules.UltimateRest); // 必杀那一下就是全部，贴着不再另扣
            bool hit = false;
            for (float t = 0f; t < BossSignatureRules.UltimateRest && owner.IsFighting; t += Time.deltaTime)
            {
                if (!hit && t < 0.18f && StormBossActor.Flat(CharacterMainControl.Main.transform.position - center).magnitude <= StormBossRules.FunnelBurst + StormBossRules.Body * 0.4f
                    && BossSignatureStrike.Ultimate(boss, BossSignatureRules.PunishShare, center))
                {
                    hit = true;
                    Vector3 feet = CharacterMainControl.Main.transform.position;
                    BossSignatureFx.Hit(feet + Vector3.up, Ink.Hot);
                    BestiaryHitFeel.Play(BestiaryHitScene.HeavyHitsPlayer, BestiaryHitTier.Heavy, feet, feet - center, BestiaryHitMaterial.Flesh, boss, CharacterMainControl.Main, null);
                }
                yield return null;
            }
        }

        // ======================== 漏斗 ========================

        private sealed class Funnel : BossSignatureStage
        {
            private const int Arms = 6, Points = 26;
            private readonly LineRenderer[] arms = new LineRenderer[Arms], grooves = new LineRenderer[Arms];
            private readonly SpriteRenderer[] rings = new SpriteRenderer[3];
            private readonly BossFxCrack[] cracks = new BossFxCrack[8];
            private float ringRadius, holeRadius, spin, debt, bornBurst = -1f;
            private SpriteRenderer wash, hole, eyeL, eyeR, eyeGlow;
            private StormArc rim, danger;
            private ParticleSystem flow, grit, dust, column, shade;
            private Light lamp;
            private Vector3 center;

            internal static Funnel Open(Vector3 center, MonoBehaviour owner, CharacterMainControl boss)
            {
                try
                {
                    Funnel f = Open<Funnel>("StormChampionFunnel", center, owner, boss);
                    f.Build(center);
                    return f;
                }
                catch (Exception e) { ModBehaviour.DevLog("[StormBoss] [WARNING] 流沙葬演出: " + e.Message); return null; }
            }

            private void Build(Vector3 at)
            {
                center = at;
                SafetySeconds = 10f;
                float r = StormBossRules.FunnelRadius;
                wash = BossSignatureFx.Wash(transform, r * 1.25f);
                for (int i = 0; i < rings.Length; i++) rings[i] = BossSignatureFx.Flat(transform, "Ring", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.006f + i * 0.004f, out ringRadius);
                hole = BossSignatureFx.Flat(transform, "Hole", BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.03f, out holeRadius);
                for (int i = 0; i < Arms; i++)
                {
                    grooves[i] = BossSignatureFx.Line(transform, "Groove", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.8f, 2);
                    arms[i] = BossSignatureFx.Line(transform, "Arm", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 0.16f, 3);
                    Taper(grooves[i]);
                    Taper(arms[i]);
                }
                rim = new StormArc(transform, 0.7f, 0.1f, 84);
                danger = new StormArc(transform, 0.45f, 0.14f, 64);
                flow = BossSignatureFx.Hand(transform, "Flow", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 260, BossSignatureFx.A(Ink.Dust, 0.6f), 0.12f, 1.5f, 30f);
                dust = StormFx.Dust(transform, Ink, 220, 0.8f, 2.1f);
                shade = StormFx.Puffs(transform, "Shade", Color.Lerp(BossSignatureFx.Ink, Ink.Dust, 0.6f), 0.95f, 1.6f, 60, 6);
                column = StormFx.Puffs(transform, "Column", Color.Lerp(Ink.Dust, Ink.Main, 0.7f), 0.95f, 1.5f, 160, 7);
                Fall(shade, 1.5f);
                Fall(column, 1.5f);
                grit = StormFx.Sparks(transform, Ink.Main, 360, 1.3f, 0.05f);
                Sprite soft = BossRushFxKit.GetSoftCircleSprite();
                eyeGlow = BossSignatureFx.Board(transform, "EyeGlow", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
                eyeL = BossSignatureFx.Board(transform, "EyeL", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
                eyeR = BossSignatureFx.Board(transform, "EyeR", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
                lamp = BossSignatureFx.Lamp(transform, Vector3.up * 1.2f, SandstormChampionConfig.EyeColor, 12f);
            }

            private static void Fall(ParticleSystem ps, float gravity)
            {
                if (ps == null) return;
                ParticleSystem.MainModule main = ps.main;
                main.gravityModifier = gravity;
            }

            private static void Taper(LineRenderer line)
            {
                if (line != null) line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.3f, 1f), new Keyframe(0.8f, 0.6f), new Keyframe(1f, 0.12f));
            }

            internal void Burst()
            {
                Landed = true;
                bornBurst = Age;
                for (int i = 0; i < cracks.Length; i++)
                {
                    float a = i * 45f + StormFx.Rnd(-14f, 14f);
                    Vector3 up = Vector3.up * (ArenaTrialsFx.GroundLift + 0.03f);
                    cracks[i] = new BossFxCrack(transform, center + StormFx.Dir(a) * StormFx.Rnd(3.8f, 6f) + up, center + StormFx.Dir(a) * 0.5f + up, 0.8f, 0.1f, 10);
                    cracks[i].Reveal(1f);
                }
                // 一根沙柱：中间直着冲上去，外圈往四面翻，暗的在里、亮的在外
                for (int i = 0; i < 110; i++)
                {
                    Vector3 d = StormFx.AnyDir();
                    float lean = Mathf.Pow(UnityEngine.Random.value, 1.6f);
                    BossSignatureFx.Billow(i % 4 == 0 ? shade : column, center + d * StormFx.Rnd(0f, 1.3f) + Vector3.up * StormFx.Rnd(0.3f, 1.4f), d * (0.6f + lean * 7f) + Vector3.up * StormFx.Rnd(5f, 15f) * (1f - 0.6f * lean),
                        StormFx.Rnd(1.3f, 3f), StormFx.Rnd(0.7f, 1.35f));
                }
                StormFx.Ring(column, center, 1.4f, 30, 7f, 2.4f, 2.2f, 0.9f);
                StormFx.Ring(dust, center, 1.6f, 26, 8f, 0.6f, 2.4f, 1.1f);
                StormFx.Ring(grit, center, 0.6f, 110, 6f, 11f, 0.1f, 1.1f, 0.5f);
                BossRushFxKit.PlayBurst(center + Vector3.up * 1.4f, BossRushFxKit.Glint(Ink.Hot, 6f, 0.2f));
                StormFx.Thud(center, StormBossRules.FunnelBurst * 1.35f, Ink.Hot, 1f);
                BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, center);
            }

            protected override void Tick(float dt)
            {
                float r = StormBossRules.FunnelRadius;
                if (bornBurst >= 0f) { After(Age - bornBurst, dt); return; }
                float k = Mathf.Clamp01(Age / StormBossRules.FunnelSink), open = BossSignatureFx.Smooth(Age / 0.4f), hush = Mathf.Clamp01((Age - StormBossRules.FunnelSink) / StormBossRules.FunnelHush);
                bool still = hush > 0f;
                if (!still) spin += dt * Mathf.Lerp(40f, 260f, k * k);
                ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.6f * open);
                for (int i = 0; i < rings.Length; i++)
                {
                    // 三圈沙纹从外往里一圈圈陷下去
                    float u = Mathf.Repeat(i / 3f + spin / 420f, 1f);
                    ArenaTrialsFx.SetRadius(rings[i], Mathf.Lerp(r, 1.2f, u), ringRadius);
                    ArenaTrialsFx.Spin(rings[i], dt * (still ? 0f : 60f + 160f * u));
                    ArenaTrialsFx.Tint(rings[i], Color.Lerp(Ink.Dust, Ink.Main, 0.3f), 0.6f * open * Mathf.Sin(u * Mathf.PI));
                }
                ArenaTrialsFx.SetRadius(hole, Mathf.Lerp(0.6f, StormBossRules.FunnelBurst * 1.02f, BossSignatureFx.Smooth(k)) * (1f - 0.12f * hush), holeRadius);
                ArenaTrialsFx.Spin(hole, still ? 0f : dt * 70f);
                ArenaTrialsFx.Tint(hole, BossSignatureFx.Ink, 0.9f * open);
                for (int i = 0; i < Arms; i++)
                {
                    Spiral(grooves[i], i, r, 0f);
                    Spiral(arms[i], i, r, 9f);
                    ArenaTrialsFx.Tint(grooves[i], BossSignatureFx.Ink, 0.62f * open);
                    ArenaTrialsFx.Tint(arms[i], Ink.Main, open * Mathf.Lerp(0.16f, 0.5f, k) * (1f - 0.7f * hush));
                }
                rim.Place(center, r, 0f, 360f);
                rim.Tint(Ink.Main, 0.45f * open, 0.22f * open);
                danger.Place(center, StormBossRules.FunnelBurst, 0f, 360f);
                danger.Tint(Color.Lerp(Ink.Main, BossSignatureFx.Cinnabar, k), 0.4f * open, open * Mathf.Lerp(0.15f, 0.9f, k * k));
                Eyes(BossSignatureFx.Smooth((Age - StormBossRules.FunnelSink + 0.3f) / 0.3f), 0f);
                if (still) return;
                debt = Mathf.Min(24f, debt + dt * Mathf.Lerp(70f, 230f, k));
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 d = StormFx.AnyDir();
                    float from = StormFx.Rnd(2.5f, r), life = StormFx.Rnd(0.45f, 0.85f);
                    Vector3 at = center + d * from + Vector3.up * 0.25f, pull = -d * (from * 0.75f / life) + StormFx.Side(d) * StormFx.Rnd(2.5f, 6f);
                    if (UnityEngine.Random.value < 0.42f) StormFx.Lay(flow, at, pull, StormFx.Rnd(0.9f, 1.9f), life);
                    else BossSignatureFx.Put(grit, at, pull + Vector3.up * StormFx.Rnd(0.3f, 1.6f), StormFx.Rnd(0.04f, 0.09f), life);
                }
            }

            /// <summary>一条往里卷的沙沟（对数螺线）。</summary>
            private void Spiral(LineRenderer line, int arm, float r, float lag)
            {
                if (line == null) return;
                if (line.positionCount != Points) line.positionCount = Points;
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (Points - 1f), d = Mathf.Lerp(r * 0.98f, 0.5f, Mathf.Pow(u, 0.8f));
                    Vector3 p = center + StormFx.Dir(arm * 360f / Arms + spin + lag + u * 215f) * d;
                    p.y = center.y + ArenaTrialsFx.GroundLift + 0.02f;
                    line.SetPosition(i, p);
                }
            }

            private void Eyes(float level, float rise)
            {
                Quaternion view = BossSignatureFx.ViewRotation();
                Vector3 at = center + Vector3.up * (0.35f + rise), side = view * Vector3.right * 0.34f;
                if (eyeGlow != null) eyeGlow.transform.position = at;
                if (eyeL != null) eyeL.transform.position = at - side;
                if (eyeR != null) eyeR.transform.position = at + side;
                BossSignatureFx.Face(eyeGlow, view, 2.6f, 1.6f, SandstormChampionConfig.EyeColor, 0.55f * level);
                BossSignatureFx.Face(eyeL, view * Quaternion.Euler(0f, 0f, -16f), 0.5f, 0.15f, BossSignatureFx.GoldWhite, level);
                BossSignatureFx.Face(eyeR, view * Quaternion.Euler(0f, 0f, 16f), 0.5f, 0.15f, BossSignatureFx.GoldWhite, level);
                if (lamp != null) lamp.intensity = 2.6f * level;
            }

            private void After(float t, float dt)
            {
                float cool = BossSignatureFx.Smooth(t / 1.3f), dry = BossSignatureFx.Smooth((t - 0.9f) / 1.5f);
                Eyes(0f, 0f);
                for (int i = 0; i < rings.Length; i++) ArenaTrialsFx.Tint(rings[i], Ink.Dust, 0.4f * (1f - BossSignatureFx.Smooth(t / 0.5f)));
                for (int i = 0; i < Arms; i++)
                {
                    ArenaTrialsFx.Tint(grooves[i], BossSignatureFx.Ink, 0.62f * (1f - dry));
                    ArenaTrialsFx.Tint(arms[i], Ink.Main, 0f);
                }
                ArenaTrialsFx.Tint(hole, BossSignatureFx.Ink, 0.9f * (1f - dry));
                ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.6f * (1f - dry));
                rim.Tint(Ink.Main, 0f, 0f);
                danger.Tint(Ink.Hot, 0f, 1f - BossSignatureFx.Smooth(t / 0.2f));
                for (int i = 0; i < cracks.Length; i++)
                    if (cracks[i] != null) cracks[i].Show(0.75f * (1f - dry), Color.Lerp(Ink.Hot, Ink.Main, cool), 0.9f * (1f - cool), 1f + 1.2f * (1f - BossSignatureFx.Smooth(t / 0.3f)));
                if (lamp != null) lamp.intensity = 8f * Mathf.Pow(1f - Mathf.Clamp01(t / 0.8f), 2f);
                if (t > 2.6f) End(0.4f);
            }
        }
    }
}
