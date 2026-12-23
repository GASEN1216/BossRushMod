// ============================================================================
// KingSignatureFx.cs - 焚天龙皇的两套演出：龙息横扫（必杀）与彩虹环收尾
// ============================================================================
// 龙息横扫：起 = 面前一大片地面压上墨，边上两道笔触是火能到的尽头；一道暗红的光顺着将要扫的方向一遍遍走。
//           承 = 满地余烬往他嘴边吸，喉头越来越亮；最后一拍全收。
//           落 = 火从嘴里喷出来，一边喷一边扫，火头飞多快判定就走多快；扫过的地面继续烧。
//           余 = 烟往上翻，焦痕慢慢淡下去。
// 彩虹环收尾：星星收回身边的最后 0.8 秒亮一圈，圈收拢，光从里往外炸开。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class KingFlameSweepFx : BossSignatureStage
    {
        private const float FanHalf = BossSignatureRules.BreathHalfArc + BossSignatureRules.BreathJetHalf;
        private CharacterMainControl boss;
        private Transform head;
        private BossFxFan shade, glow;
        private SpriteRenderer throat, throatHalo;
        private LineRenderer left, right, rim;
        private ParticleSystem embers, flames, licks, rimFire, smokes, sparks;
        private Light lamp;
        private Vector3 facing = Vector3.forward;
        private float side = 1f, emberDebt, jetDebt, lickDebt, rimDebt, firedAt = -1f;

        internal static KingFlameSweepFx Begin(CharacterMainControl boss, MonoBehaviour owner, float sweepSide)
        {
            if (boss == null) return null;
            KingFlameSweepFx fx = null;
            try
            {
                fx = Open<KingFlameSweepFx>("KingFlameSweep", boss.transform.position, owner, boss);
                fx.Build(boss, sweepSide);
                return fx;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 龙息演出: " + e.Message);
                if (fx != null) Destroy(fx.gameObject);
                return null;
            }
        }

        private void Build(CharacterMainControl source, float sweepSide)
        {
            boss = source;
            side = sweepSide;
            head = source.characterModel != null ? source.characterModel.HelmatSocket : null;
            float reach = BossSignatureRules.BreathReach;
            shade = new BossFxFan(transform, "Shade", reach * 1.06f, FanHalf + 5f, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0f, 0);
            glow = new BossFxFan(transform, "Glow", reach, FanHalf, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.02f, 2, BestiaryFxTex.GroundFogRing);
            left = BossSignatureFx.Line(transform, "Left", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.1f, 3);
            right = BossSignatureFx.Line(transform, "Right", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.1f, 3);
            rim = BossSignatureFx.Line(transform, "Rim", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.1f, 3);
            embers = BossSignatureFx.Streaks(transform, "Embers", 240, BossSignatureFx.Ember, 0.05f);
            sparks = BossSignatureFx.Streaks(transform, "Sparks", 140, BossSignatureFx.Gold, 0.04f);
            if (sparks != null) { ParticleSystem.MainModule main = sparks.main; main.gravityModifier = 0.6f; }
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            throatHalo = BossSignatureFx.Board(transform, "ThroatHalo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            throat = BossSignatureFx.Board(transform, "Throat", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            lamp = BossSignatureFx.Lamp(transform, Vector3.up * 1.4f, BossSignatureFx.Ember, 9f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, source.transform.position);
        }

        /// <summary>嘴在哪：头盔挂点往前一点。</summary>
        internal Vector3 Mouth()
        {
            Vector3 at = head != null ? head.position : (boss != null ? boss.transform.position + Vector3.up * 1.4f : transform.position + Vector3.up * 1.4f);
            return at + facing * 0.45f - Vector3.up * 0.12f;
        }

        internal void Aim(Vector3 at, Vector3 forward)
        {
            if (this == null || Landed) return;
            facing = forward;
            transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
        }

        internal void Fire()
        {
            if (this == null || Landed) return;
            Landed = true;
            firedAt = Age;
            Vector3 at = transform.position;
            BossRushFxKit.PlayBurst(Mouth(), BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 3.2f, 0.16f));
            DragonKingFxShared.Shake(at, 0.8f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, at);
            BossSignatureFx.WeaponSound(ZhurongRuntime.IgniteSound, at);
            BossSignatureFx.WeaponSound(ZhurongRuntime.TailSound, at);
        }

        protected override void Tick(float dt)
        {
            if (flames == null)
            {
                flames = BossSignatureFx.Flames(transform, "Flames", 560, 1.25f, 2.6f);
                licks = BossSignatureFx.Flames(transform, "Licks", 420, 1.05f, 1.4f);
                rimFire = BossSignatureFx.Flames(transform, "RimFire", 180, 1.3f, 1.25f);
                smokes = BossSignatureFx.Smokes(transform, "Smokes", 90, 2.2f, 0.45f);
                if (flames == null) BossSignatureFx.Warm();
            }
            if (!Landed) Inhale(dt);
            else Exhale(Age - firedAt, dt);
        }

        private void Inhale(float dt)
        {
            float k = Mathf.Clamp01(Age / BossSignatureRules.BreathWindup), open = BossSignatureFx.Smooth(Age / 0.3f);
            float hush = 1f - BossSignatureFx.Smooth((Age - (BossSignatureRules.BreathWindup - 0.14f)) / 0.12f);
            shade.Paint(BossSignatureFx.Ink, 0.78f * open, 1f, 0f);
            // 将要扫过去的方向：一道光顺着走，走得越来越急
            float run = Mathf.Repeat(Age * Mathf.Lerp(1f, 1.9f, k), 1f);
            glow.Paint(BossSignatureFx.Coal, open * Mathf.Lerp(0.2f, 0.5f, k) * (0.3f + 0.7f * hush), Mathf.Min(0.995f, run * 1.15f), 0.22f, side);
            Edges(open * Mathf.Lerp(0.3f, 0.65f, k));
            RimFire(dt, k, hush);
            Throat(Mathf.Lerp(0.25f, 1.15f, k * k) * (0.15f + 0.85f * hush), 1f);
            if (lamp != null) { lamp.transform.position = Mouth(); lamp.intensity = Mathf.Lerp(0.6f, 6f, k * k) * (0.2f + 0.8f * hush); }
            if (hush < 0.6f) return;
            emberDebt += dt * Mathf.Lerp(60f, 240f, k);
            Vector3 mouth = Mouth();
            while (emberDebt >= 1f)
            {
                emberDebt -= 1f;
                float life = Mathf.Min(Mathf.Max(0.18f, BossSignatureRules.BreathWindup - 0.12f - Age), UnityEngine.Random.Range(0.4f, 0.75f));
                Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(-FanHalf, FanHalf), 0f) * facing;
                Vector3 start = transform.position + dir * UnityEngine.Random.Range(2.5f, 9.5f) + Vector3.up * UnityEngine.Random.Range(0.1f, 0.5f);
                BossSignatureFx.Put(embers, start, (mouth - start) / life, UnityEngine.Random.Range(0.07f, 0.18f), life);
            }
        }

        /// <summary>扇面的外沿和两条边上一溜小火：火烧得到的地方就到这里。</summary>
        private void RimFire(float dt, float k, float hush)
        {
            rimDebt = Mathf.Min(20f, rimDebt + dt * Mathf.Lerp(150f, 330f, k) * hush);
            float reach = BossSignatureRules.BreathReach;
            while (rimDebt >= 1f)
            {
                rimDebt -= 1f;
                float pick = UnityEngine.Random.value;
                float angle = pick < 0.6f ? UnityEngine.Random.Range(-FanHalf, FanHalf) : pick < 0.8f ? -FanHalf : FanHalf;
                float d = pick < 0.6f ? reach + UnityEngine.Random.Range(-0.2f, 0.1f) : reach * Mathf.Sqrt(UnityEngine.Random.Range(0.06f, 1f));
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * facing;
                BossSignatureFx.Billow(rimFire, transform.position + dir * d + Vector3.up * 0.16f, Vector3.up * UnityEngine.Random.Range(0.6f, 1.6f) * (0.6f + 0.7f * k),
                    UnityEngine.Random.Range(0.38f, 0.7f) * (0.75f + 0.5f * k), UnityEngine.Random.Range(0.32f, 0.5f));
            }
        }

        private void Exhale(float t, float dt)
        {
            float reach = BossSignatureRules.BreathReach, speed = BossSignatureRules.BreathSpeed;
            bool blowing = t <= BossSignatureRules.BreathSweep;
            float angle = BossSignatureRules.BreathAngle(t, side);
            Vector3 mouth = Mouth(), aim = Quaternion.Euler(0f, angle, 0f) * facing;
            if (blowing)
            {
                jetDebt += dt * 680f;
                while (jetDebt >= 1f)
                {
                    jetDebt -= 1f;
                    // 同一帧里喷出来的几口按各自的时刻补位置，喷流才是连着的一股
                    float back = UnityEngine.Random.value * dt;
                    Vector3 dir = Quaternion.Euler(UnityEngine.Random.Range(-1f, 5f), BossSignatureRules.BreathAngle(t - back, side) - angle + UnityEngine.Random.Range(-1f, 1f) * BossSignatureRules.BreathJetHalf * 0.75f, 0f) * aim;
                    float v = speed * UnityEngine.Random.Range(1f, 1.3f), size = UnityEngine.Random.Range(0.55f, 1.15f);
                    // 有阻力：按要飞到哪儿反推寿命，火头正好死在扇面边上，不冲出去骗人
                    float far = reach * UnityEngine.Random.Range(0.72f, 0.98f) - 0.5f;
                    BossSignatureFx.Billow(flames, mouth + dir * (v * back), dir * v, size, -Mathf.Log(1f - far * BossSignatureFx.FireDrag / v) / BossSignatureFx.FireDrag);
                    if (UnityEngine.Random.value < 0.22f)
                        BossSignatureFx.Put(sparks, mouth, Quaternion.Euler(UnityEngine.Random.Range(-14f, 4f), UnityEngine.Random.Range(-10f, 10f), 0f) * aim * UnityEngine.Random.Range(14f, 34f), UnityEngine.Random.Range(0.06f, 0.13f), UnityEngine.Random.Range(0.35f, 0.8f));
                }
            }
            // 扫过的地面接着烧：落点跟着火头走，不会比火先到
            if (t <= BossSignatureRules.BreathTotal)
            {
                lickDebt += dt * 620f;
                while (lickDebt >= 1f)
                {
                    lickDebt -= 1f;
                    float d = Mathf.Sqrt(UnityEngine.Random.Range(3f, reach * reach * 0.94f)), left = t - d / speed;
                    if (left < 0f || left > BossSignatureRules.BreathSweep) continue;
                    Vector3 dir = Quaternion.Euler(0f, BossSignatureRules.BreathAngle(left, side) + UnityEngine.Random.Range(-1f, 1f) * BossSignatureRules.BreathJetHalf, 0f) * facing;
                    Vector3 at = transform.position + dir * d;
                    BossSignatureFx.Billow(licks, at + Vector3.up * UnityEngine.Random.Range(0.2f, 0.6f), dir * 0.7f + Vector3.up * UnityEngine.Random.Range(0.5f, 2f),
                        UnityEngine.Random.Range(0.9f, 1.9f) * Mathf.Lerp(0.75f, 1f, d / reach), UnityEngine.Random.Range(0.45f, 1.25f));
                    if (UnityEngine.Random.value < 0.16f)
                        BossSignatureFx.Billow(smokes, at + Vector3.up * 0.8f, dir * 0.8f + Vector3.up * UnityEngine.Random.Range(0.9f, 1.8f), UnityEngine.Random.Range(1.5f, 2.6f), UnityEngine.Random.Range(1.3f, 2.2f));
                }
            }
            float fade = BossSignatureFx.Smooth((t - BossSignatureRules.BreathTotal - 0.2f) / 1.9f);
            shade.Paint(BossSignatureFx.Ink, 0.78f * (1f - fade), 1f, 0f);
            float done = Mathf.Clamp01((angle * side + FanHalf) / (FanHalf * 2f));
            // 火底下的地面是烧红的余温，不抢火的亮
            glow.Paint(BossSignatureFx.Coal, 0.5f * (1f - BossSignatureFx.Smooth((t - 0.9f) / 1.7f)), blowing ? done : 1f, 0.75f, side);
            Edges(0.65f * (1f - BossSignatureFx.Smooth(t / 0.12f)));
            Throat(blowing ? 1.5f : 0f, blowing ? 0.85f + 0.15f * Mathf.Sin(t * 70f) : 0f);
            if (lamp != null)
            {
                lamp.range = 16f;
                lamp.transform.position = mouth + aim * Mathf.Min(5f, t * speed * 0.5f);
                lamp.intensity = blowing ? 8.5f + Mathf.Sin(t * 55f) : 8.5f * Mathf.Pow(1f - Mathf.Clamp01((t - BossSignatureRules.BreathSweep) / 1f), 2f);
            }
            if (t > 3.2f) End(0.5f);
        }

        private void Throat(float size, float level)
        {
            Quaternion view = BossSignatureFx.ViewRotation();
            Vector3 at = Mouth() - view * Vector3.forward * 0.3f;
            if (throat != null) throat.transform.position = at;
            if (throatHalo != null) throatHalo.transform.position = at;
            BossSignatureFx.Face(throat, view, 0.55f * size, 0.55f * size, BossSignatureFx.GoldWhite, level * Mathf.Clamp01(size * 2f));
            BossSignatureFx.Face(throatHalo, view, 2.6f * size, 2.6f * size, BossSignatureFx.Ember, 0.7f * level * Mathf.Clamp01(size * 2f));
        }

        private void Edges(float level)
        {
            float reach = BossSignatureRules.BreathReach;
            Vector3 at = transform.position + Vector3.up * (ArenaTrialsFx.GroundLift + 0.03f);
            for (int i = 0; i < 2; i++)
            {
                LineRenderer line = i == 0 ? left : right;
                if (line == null) continue;
                Vector3 dir = Quaternion.Euler(0f, i == 0 ? -FanHalf : FanHalf, 0f) * facing;
                line.positionCount = 2;
                line.SetPosition(0, at + dir * 0.9f);
                line.SetPosition(1, at + dir * reach);
                line.startColor = BossSignatureFx.A(BossSignatureFx.Cinnabar, 0f);
                line.endColor = BossSignatureFx.A(BossSignatureFx.Ember, level * 0.7f);
            }
            if (rim == null) return;
            const int n = 40;
            rim.positionCount = n;
            for (int i = 0; i < n; i++)
                rim.SetPosition(i, at + Quaternion.Euler(0f, Mathf.Lerp(-FanHalf, FanHalf, i / (n - 1f)), 0f) * facing * reach);
            ArenaTrialsFx.Tint(rim, BossSignatureFx.Ember, level * 0.6f);
        }

        protected override void OnEnding()
        {
            shade.Paint(Color.clear, 0f, 1f, 0f);
            glow.Paint(Color.clear, 0f, 1f, 0f);
        }

        private void OnDestroy()
        {
            if (shade != null) shade.Release();
            if (glow != null) glow.Release();
        }
    }

    /// <summary>彩虹环收尾：圈从外收到身边，光从里往外炸开。</summary>
    internal sealed class RainbowBurstFx : BossSignatureStage
    {
        /// <summary>虹彩各色；几层叠在一起发白，散开的边上才看得出颜色。</summary>
        private static readonly Color[] Hues =
        {
            new Color(1f, 0.32f, 0.2f, 1f), new Color(1f, 0.66f, 0.16f, 1f), new Color(0.45f, 0.92f, 0.3f, 1f),
            new Color(0.2f, 0.78f, 1f, 1f), new Color(0.42f, 0.46f, 1f, 1f), new Color(0.95f, 0.34f, 0.92f, 1f),
        };

        private Transform body;
        private const int Waves = 3;
        private readonly SpriteRenderer[] waves = new SpriteRenderer[Waves];
        private SpriteRenderer wash, ring, rim, soft;
        private LineRenderer edge;
        private float ringRadius, waveRadius, rimRadius, shardDebt;
        private ParticleSystem shards;
        private Light lamp;
        private float landedAt = -1f;

        internal static RainbowBurstFx Begin(CharacterMainControl boss, MonoBehaviour owner)
        {
            if (boss == null) return null;
            RainbowBurstFx fx = null;
            try
            {
                fx = Open<RainbowBurstFx>("RainbowBurst", boss.transform.position, owner, boss);
                fx.Build(boss.transform);
                return fx;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 彩虹收尾演出: " + e.Message);
                if (fx != null) Destroy(fx.gameObject);
                return null;
            }
        }

        private void Build(Transform source)
        {
            body = source;
            SafetySeconds = 4f;
            float r = BossSignatureRules.RainbowBurstRadius;
            wash = BossSignatureFx.Wash(transform, r * 1.4f);
            rim = BossSignatureFx.Flat(transform, "Rim", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, r, 0.005f, out rimRadius);
            ring = BossSignatureFx.Flat(transform, "Ring", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, r, 0.02f, out ringRadius);
            // 三道同心的笔触错开一点、各带一色：叠在一起是白的，散开的边上才露出虹彩
            for (int i = 0; i < Waves; i++)
            {
                waves[i] = BossSignatureFx.Flat(transform, "Wave", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 0.3f, 0.05f + 0.01f * i, out waveRadius);
                if (waves[i] != null) ArenaTrialsFx.Spin(waves[i], i * 120f);
            }
            soft = ArenaTrialsFx.FlatSoft(transform, "Soft", BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            ArenaTrialsFx.SetRadius(soft, r, ArenaTrialsFx.SoftRadius);
            edge = BossSignatureFx.Line(transform, "Edge", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.09f, 4);
            if (edge != null) edge.colorGradient = Rainbow(0.45f);
            shards = BossSignatureFx.Streaks(transform, "Shards", 190, Color.white, 0.06f);
            lamp = BossSignatureFx.Lamp(transform, Vector3.up * 1.4f, BossSignatureFx.GoldWhite, 9f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, source.position);
        }

        internal void Land()
        {
            if (this == null || Landed) return;
            Landed = true;
            landedAt = Age;
            Vector3 at = transform.position + Vector3.up;
            if (shards != null)
                for (int i = 0; i < 110; i++)
                    Shard(at, Quaternion.Euler(UnityEngine.Random.Range(-24f, 6f), UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * UnityEngine.Random.Range(9f, 24f),
                        UnityEngine.Random.Range(0.08f, 0.2f), UnityEngine.Random.Range(0.2f, 0.42f));
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 4.2f, 0.18f));
            DragonKingFxShared.Shake(at, 0.5f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, at);
        }

        private void Shard(Vector3 at, Vector3 velocity, float size, float life)
        {
            if (shards == null) return;
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            p.position = at;
            p.velocity = velocity;
            p.startSize = size;
            p.startLifetime = life;
            p.startColor = Hues[UnityEngine.Random.Range(0, Hues.Length)];
            shards.Emit(p, 1);
        }

        private static Gradient Rainbow(float alpha)
        {
            GradientColorKey[] keys = new GradientColorKey[Hues.Length + 1];
            for (int i = 0; i < keys.Length; i++) keys[i] = new GradientColorKey(Hues[i % Hues.Length], i / (float)Hues.Length);
            Gradient gradient = new Gradient();
            gradient.SetKeys(keys, new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, 1f) });
            return gradient;
        }

        protected override void Tick(float dt)
        {
            float r = BossSignatureRules.RainbowBurstRadius;
            Color hue = Hues[(int)(Age * 7f) % Hues.Length];
            if (!Landed)
            {
                if (body != null) transform.position = body.position;
                float k = Mathf.Clamp01(Age / BossSignatureRules.RainbowBurstWarn), open = BossSignatureFx.Smooth(Age / 0.15f);
                ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.65f * open);
                ArenaTrialsFx.Tint(rim, BossSignatureFx.Ink, 0.8f * open);
                BossSignatureFx.Circle(edge, transform.position, r, 64, 0.02f);
                ArenaTrialsFx.SetRadius(ring, Mathf.Lerp(r, 1.1f, BossSignatureFx.EaseIn(k)), ringRadius);
                ArenaTrialsFx.Tint(ring, hue, open * (0.2f + 0.3f * k));
                ArenaTrialsFx.Spin(ring, dt * 160f);
                ArenaTrialsFx.Tint(soft, hue, 0.1f * k);
                if (lamp != null) lamp.intensity = 4f * k * k;
                // 圈上的光粒往身边收，收完那一刻炸开
                shardDebt += dt * 120f;
                while (shardDebt >= 1f)
                {
                    shardDebt -= 1f;
                    Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                    float life = Mathf.Max(0.12f, Mathf.Min(0.42f, BossSignatureRules.RainbowBurstWarn - Age));
                    Shard(transform.position + dir * r + Vector3.up * 0.2f, (-dir * (r - 0.5f) + Vector3.up * 0.7f) / life, UnityEngine.Random.Range(0.08f, 0.17f), life);
                }
                return;
            }
            float t = Age - landedAt;
            ArenaTrialsFx.Tint(ring, Color.clear, 0f);
            if (edge != null) edge.widthMultiplier = 0.09f * (1f - BossSignatureFx.Smooth(t / 0.12f));
            for (int i = 0; i < Waves; i++)
            {
                ArenaTrialsFx.SetRadius(waves[i], Mathf.Lerp(0.5f, r * (0.86f + 0.09f * i), BossSignatureFx.EaseOut((t - 0.015f * i) / 0.24f)), waveRadius);
                ArenaTrialsFx.Tint(waves[i], Hues[i * 2], 0.7f * (1f - BossSignatureFx.Smooth((t - 0.1f) / 0.4f)));
                ArenaTrialsFx.Spin(waves[i], dt * (90f - 60f * i));
            }
            ArenaTrialsFx.Tint(soft, BossSignatureFx.GoldWhite, 0.32f * (1f - BossSignatureFx.Smooth(t / 0.35f)));
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.65f * (1f - BossSignatureFx.Smooth(t / 0.9f)));
            ArenaTrialsFx.Tint(rim, BossSignatureFx.Ink, 0.8f * (1f - BossSignatureFx.Smooth((t - 0.3f) / 0.7f)));
            if (lamp != null) lamp.intensity = 7f * Mathf.Pow(1f - Mathf.Clamp01(t / 0.6f), 2f);
            if (t > 1f) End(0.3f);
        }
    }
}
