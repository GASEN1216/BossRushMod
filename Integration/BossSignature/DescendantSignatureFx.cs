// ============================================================================
// DescendantSignatureFx.cs - 龙裔遗族的两套演出：归烬（必杀）与冲刺
// ============================================================================
// 归烬：起 = 眼光与钟（BossSignatureTell），地面被墨压暗；承 = 满地余烬贴着地被吸回他身上，九道裂纹从圈外往脚下烧，
//       一圈收紧的笔环读「还剩多久」；最后 0.14 秒火星全收、灯一暗；落 = 一道火浪从脚下推到圈边，画面的前沿就是判定的前沿；
//       余 = 裂纹里的余温慢慢凉下去，灰片飘两三秒，地上留一片焦痕。
// 冲刺：起 = 地上刷出一道墨，两侧细线是真实判定宽度，锁定那一下线条一亮；承 = 残影留在原地，身后拖火和灰；
//       落 = 刹住时尘往前翻，第三下多一圈冲击。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class AshReturnFx : BossSignatureStage
    {
        private const int Cracks = 9, EmberMax = 260, FlameMax = 460;
        private readonly BossFxCrack[] cracks = new BossFxCrack[Cracks];
        private Transform body;
        private SpriteRenderer wash, brush, rim, wave, scorch;
        private float brushRadius, rimRadius, waveRadius, scorchRadius;
        private LineRenderer edge, edgeInk;
        private ParticleSystem embers, flames, rimFire, smokes, ash, dust, sparks;
        private Light lamp;
        private float emberDebt, rimDebt, before;
        private float landedAt = -1f;

        internal static AshReturnFx Begin(CharacterMainControl boss, MonoBehaviour owner)
        {
            if (boss == null) return null;
            AshReturnFx fx = null;
            try
            {
                fx = Open<AshReturnFx>("AshReturn", boss.transform.position, owner, boss);
                fx.Build(boss.transform);
                return fx;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 归烬演出: " + e.Message);
                if (fx != null) Destroy(fx.gameObject);
                return null;
            }
        }

        private void Build(Transform boss)
        {
            body = boss;
            float r = BossSignatureRules.AshRadius;
            wash = BossSignatureFx.Wash(transform, r * 1.35f);
            brush = BossSignatureFx.Flat(transform, "Brush", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, r, 0.03f, out brushRadius);
            // 圈边是一笔画出来的焦痕，火浪前沿也是同一支笔：不用机器画的正圆当主角
            rim = BossSignatureFx.Flat(transform, "Rim", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, r, 0.005f, out rimRadius);
            wave = BossSignatureFx.Flat(transform, "Wave", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, r, 0.05f, out waveRadius);
            edgeInk = BossSignatureFx.Line(transform, "EdgeInk", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.7f, 1);
            edge = BossSignatureFx.Line(transform, "Edge", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.1f, 4);
            BossSignatureFx.Circle(edgeInk, transform.position, r, 80, 0.01f);
            BossSignatureFx.Circle(edge, transform.position, r, 80, 0.02f);

            float turn = UnityEngine.Random.Range(0f, 360f);
            Vector3 ground = transform.position + Vector3.up * (ArenaTrialsFx.GroundLift + 0.015f);
            for (int i = 0; i < Cracks; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, turn + i * 360f / Cracks + UnityEngine.Random.Range(-11f, 11f), 0f) * Vector3.forward;
                float from = r * UnityEngine.Random.Range(0.78f, 1.04f), to = UnityEngine.Random.Range(0.35f, 0.8f);
                cracks[i] = new BossFxCrack(transform, ground + dir * from, ground + dir * to, 0.7f, UnityEngine.Random.Range(0.16f, 0.26f), 19);
                cracks[i].Reveal(0f);
            }

            embers = BossSignatureFx.Streaks(transform, "Embers", EmberMax, BossSignatureFx.Ember, 0.05f);
            ash = BossSignatureFx.Hand(transform, "Ash", BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 70,
                BossSignatureFx.A(BossSignatureFx.Smoke, 0.8f), 0.12f, 0.75f, 70f);
            if (ash != null) BossSignatureFx.Flutter(ash, 0.5f, 0.35f);
            dust = StormFx.Puffs(transform, "Dust", new Color(0.27f, 0.2f, 0.16f), 0.62f, 1.5f, 30, 0);
            sparks = BossSignatureFx.Streaks(transform, "Sparks", 90, BossSignatureFx.Gold, 0.045f);
            if (sparks != null) { ParticleSystem.MainModule main = sparks.main; main.gravityModifier = 0.9f; }
            lamp = BossSignatureFx.Lamp(transform, Vector3.up * 1.3f, BossSignatureFx.Ember, 11f);
        }

        /// <summary>火浪出手。</summary>
        internal void Land()
        {
            if (Landed || this == null) return;
            Landed = true;
            landedAt = Age;
            before = 0f;
            Vector3 at = transform.position;
            scorch = BossSignatureFx.Flat(transform, "Scorch", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                BossSignatureRules.AshRadius * 0.95f, 0.004f, out scorchRadius);
            for (int i = 0; i < 46; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                BossSignatureFx.Put(sparks, at + Vector3.up * 0.8f, dir * UnityEngine.Random.Range(6f, 17f) + Vector3.up * UnityEngine.Random.Range(3f, 9f),
                    UnityEngine.Random.Range(0.05f, 0.11f), UnityEngine.Random.Range(0.5f, 1.1f));
            }
            // 脚下先冲起一柱火，再往四面压出去
            for (int i = 0; i < 26; i++)
                BossSignatureFx.Billow(flames, at + UnityEngine.Random.insideUnitSphere * 0.6f + Vector3.up * 0.6f, Vector3.up * UnityEngine.Random.Range(3f, 13f) + UnityEngine.Random.insideUnitSphere * 1.6f,
                    UnityEngine.Random.Range(1.2f, 2.4f), UnityEngine.Random.Range(0.35f, 0.7f));
            BossRushFxKit.PlayBurst(at + Vector3.up * 1f, BossRushFxKit.Glint(BossSignatureFx.Gold, 5.5f, 0.2f));
            DragonKingFxShared.Shake(at, 0.9f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, at);
            BossSignatureFx.Sound(BossRushInkSkin.SfxEmberFlare, at);
            if (lamp != null) { lamp.range = 17f; lamp.intensity = 7.5f; }
        }

        protected override void Tick(float dt)
        {
            if (flames == null) flames = BossSignatureFx.Flames(transform, "Flames", FlameMax, 1.15f, 1.7f);
            if (rimFire == null) rimFire = BossSignatureFx.Flames(transform, "RimFire", 260, 1.3f, 1.25f);
            if (smokes == null) smokes = BossSignatureFx.Smokes(transform, "Smokes", 60, 2.1f, 0.42f);
            if (flames == null || smokes == null) BossSignatureFx.Warm();
            if (!Landed) Gather(dt);
            else Aftermath(Age - landedAt, dt);
        }

        private void Gather(float dt)
        {
            if (body != null) transform.position = body.position;
            float k = Mathf.Clamp01(Age / BossSignatureRules.AshWindup), open = BossSignatureFx.Smooth(Age / 0.25f);
            // 落地前最后一拍：火星全收、灯一暗，像憋住一口气
            float hush = 1f - BossSignatureFx.Smooth((Age - (BossSignatureRules.AshWindup - 0.14f)) / 0.12f);
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.62f * open);
            ArenaTrialsFx.Tint(edgeInk, BossSignatureFx.Ink, 0.55f * open);
            ArenaTrialsFx.Tint(rim, BossSignatureFx.Ink, 0.85f * open);
            ArenaTrialsFx.Spin(rim, dt * 5f);
            ArenaTrialsFx.Tint(edge, BossSignatureFx.Cinnabar, open * Mathf.Lerp(0.3f, 0.6f, k));
            RimFire(dt, k, hush);
            ArenaTrialsFx.SetRadius(brush, Mathf.Lerp(BossSignatureRules.AshRadius, 0.9f, BossSignatureFx.EaseIn(k)), brushRadius);
            ArenaTrialsFx.Tint(brush, BossSignatureFx.Cinnabar, open * (0.2f + 0.4f * k) * hush);
            ArenaTrialsFx.Spin(brush, -dt * 80f);
            for (int i = 0; i < Cracks; i++)
            {
                float c = Mathf.Clamp01((k - 0.03f * i) / 0.8f);
                cracks[i].Reveal(BossSignatureFx.Smooth(c));
                cracks[i].Show(0.6f * open, Color.Lerp(BossSignatureFx.Cinnabar, BossSignatureFx.Ember, k * k * k), Mathf.Lerp(0.1f, 0.7f, k * k) * (0.45f + 0.55f * hush), Mathf.Lerp(0.5f, 1f, k));
            }
            if (lamp != null) lamp.intensity = Mathf.Lerp(0.4f, 4.6f, k * k) * hush;

            if (hush > 0.6f)
            {
                emberDebt += dt * Mathf.Lerp(90f, 260f, k);
                Vector3 center = transform.position;
                while (emberDebt >= 1f)
                {
                    emberDebt -= 1f;
                    // 每颗算准了刚好在落地前收进他胸口；起点贴着地，稍微偏一点就有旋进去的弧
                    float left = Mathf.Max(0.16f, BossSignatureRules.AshWindup - 0.12f - Age);
                    float life = Mathf.Min(left, UnityEngine.Random.Range(0.45f, 0.8f));
                    Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                    Vector3 from = center + dir * UnityEngine.Random.Range(2.5f, 9f) + Vector3.up * UnityEngine.Random.Range(0.1f, 0.35f);
                    Vector3 to = center + Vector3.up * 1.15f + Quaternion.Euler(0f, 90f, 0f) * dir * 0.35f;
                    BossSignatureFx.Put(embers, from, (to - from) / life, UnityEngine.Random.Range(0.08f, 0.2f), life);
                }
            }
        }

        /// <summary>圈边一圈贴地的小火：火烧到哪里就是哪里，越憋越旺，出手前一拍全矮下去。</summary>
        private void RimFire(float dt, float k, float hush)
        {
            rimDebt = Mathf.Min(24f, rimDebt + dt * Mathf.Lerp(210f, 440f, k) * hush);
            float r = BossSignatureRules.AshRadius;
            while (rimDebt >= 1f)
            {
                rimDebt -= 1f;
                Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                BossSignatureFx.Billow(rimFire, transform.position + dir * (r + UnityEngine.Random.Range(-0.18f, 0.1f)) + Vector3.up * 0.18f,
                    Vector3.up * UnityEngine.Random.Range(0.6f, 1.7f) * (0.6f + 0.7f * k) - dir * 0.4f, UnityEngine.Random.Range(0.4f, 0.75f) * (0.75f + 0.5f * k), UnityEngine.Random.Range(0.32f, 0.5f));
            }
        }

        private void Aftermath(float t, float dt)
        {
            float r = BossSignatureRules.AshRadius, front = BossSignatureRules.AshFront(t);
            Vector3 center = transform.position;
            if (t <= BossSignatureRules.AshFrontSeconds + 0.05f && front > before)
            {
                // 火浪走到哪补到哪：前沿立起一人多高的火墙往外压，墙后留一层贴地的余火
                int n = Mathf.Min(110, Mathf.CeilToInt((front * front - before * before) * Mathf.PI * 2.3f));
                for (int i = 0; i < n; i++)
                {
                    float d = Mathf.Sqrt(Mathf.Lerp(before * before, front * front, UnityEngine.Random.value));
                    Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                    bool wall = i % 3 != 0;
                    BossSignatureFx.Billow(flames, center + dir * d + Vector3.up * UnityEngine.Random.Range(0.2f, wall ? 1.5f : 0.5f),
                        dir * UnityEngine.Random.Range(4f, 8f) * (1f - 0.55f * d / r) + Vector3.up * (wall ? UnityEngine.Random.Range(1.5f, 4.5f) : 0.5f),
                        UnityEngine.Random.Range(1.3f, 2.5f), wall ? UnityEngine.Random.Range(0.38f, 0.62f) : UnityEngine.Random.Range(0.7f, 1.15f));
                    if (i % 6 == 0)
                        BossSignatureFx.Billow(smokes, center + dir * d + Vector3.up * 0.5f, dir * 1.6f + Vector3.up * UnityEngine.Random.Range(0.7f, 1.5f),
                            UnityEngine.Random.Range(1.3f, 2.1f), UnityEngine.Random.Range(1.2f, 2f));
                    if (i % 4 == 0)
                        BossSignatureFx.Put(ash, center + dir * d + Vector3.up * UnityEngine.Random.Range(1f, 3.4f),
                            dir * 0.8f + Vector3.up * UnityEngine.Random.Range(0.1f, 1.1f), UnityEngine.Random.Range(0.16f, 0.38f), UnityEngine.Random.Range(2.2f, 3.6f));
                }
                if (before < r * 0.93f && front >= r * 0.93f)
                    for (int i = 0; i < 18; i++)
                    {
                        Vector3 dir = Quaternion.Euler(0f, i * 20f + UnityEngine.Random.Range(-8f, 8f), 0f) * Vector3.forward;
                        BossSignatureFx.Put(dust, center + dir * r + Vector3.up * 0.55f, dir * UnityEngine.Random.Range(1f, 2.4f) + Vector3.up * 0.25f,
                            UnityEngine.Random.Range(1.6f, 2.6f), UnityEngine.Random.Range(0.8f, 1.3f));
                    }
                before = front;
            }
            float cool = BossSignatureFx.Smooth(t / 2.4f);
            ArenaTrialsFx.SetRadius(wave, Mathf.Max(0.3f, front), waveRadius);
            ArenaTrialsFx.Spin(wave, dt * 260f);
            ArenaTrialsFx.Tint(wave, Color.Lerp(BossSignatureFx.GoldWhite, BossSignatureFx.Ember, t / 0.45f), 0.4f * (1f - BossSignatureFx.Smooth((t - 0.16f) / 0.3f)));
            ArenaTrialsFx.Tint(edge, BossSignatureFx.Ember, 0.6f * (1f - BossSignatureFx.Smooth(t / 0.07f)));
            ArenaTrialsFx.Tint(rim, BossSignatureFx.Ink, 0.85f * (1f - BossSignatureFx.Smooth((t - 1.4f) / 1.5f)));
            ArenaTrialsFx.Tint(edgeInk, BossSignatureFx.Ink, 0.55f * (1f - BossSignatureFx.Smooth(t / 0.15f)));
            ArenaTrialsFx.Tint(brush, BossSignatureFx.Ember, 0f);
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, Mathf.Lerp(0.62f, 0f, BossSignatureFx.Smooth((t - 0.5f) / 2f)));
            ArenaTrialsFx.Tint(scorch, BossSignatureFx.Ink, 0.5f * BossSignatureFx.Smooth(t / 0.25f) * (1f - BossSignatureFx.Smooth((t - 1.6f) / 1.6f)));
            Color heat = t < 0.35f ? Color.Lerp(BossSignatureFx.Gold, BossSignatureFx.Ember, t / 0.35f) : Color.Lerp(BossSignatureFx.Ember, BossSignatureFx.Cinnabar, cool);
            for (int i = 0; i < Cracks; i++)
                cracks[i].Show(0.6f * (1f - BossSignatureFx.Smooth((t - 1.7f) / 1.5f)), heat, (1f - cool) * (0.85f + 0.15f * Mathf.Sin(t * 9f + i)), Mathf.Lerp(1.7f, 0.6f, BossSignatureFx.EaseOut(t / 0.9f)));
            if (lamp != null) lamp.intensity = 7.5f * Mathf.Pow(1f - Mathf.Clamp01(t / 1.1f), 2f);
            if (t > 3.3f) End(0.6f);
        }
    }

    /// <summary>一次冲刺（或三连冲）的演出。Warn 起手，Lock 锁方向，Go 冲出去，Stop 刹住。</summary>
    internal sealed class DescendantDashFx : BossSignatureStage
    {
        private CharacterMainControl boss;
        private SpriteRenderer stroke, heat;
        private LineRenderer left, right, seam;
        private ParticleSystem flames, ash, dust, sparks;
        private Light lamp;
        private Vector3 from, dir;
        private float length, warnAge, warnSeconds, runDebt;
        private Vector3 last;
        private bool warning, locked, running, heavy;
        private float glow;

        internal static DescendantDashFx Begin(CharacterMainControl boss, MonoBehaviour owner)
        {
            if (boss == null) return null;
            DescendantDashFx fx = null;
            try
            {
                fx = Open<DescendantDashFx>("DescendantDash", boss.transform.position, owner, boss);
                fx.Build(boss);
                return fx;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 冲刺演出: " + e.Message);
                if (fx != null) Destroy(fx.gameObject);
                return null;
            }
        }

        private void Build(CharacterMainControl target)
        {
            boss = target;
            float visible;
            stroke = BossSignatureFx.Flat(transform, "Stroke", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0f, out visible);
            // 墨打底，同一笔触再叠一层烧红的：越憋越亮，不靠三条直线说话
            heat = BossSignatureFx.Flat(transform, "Heat", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 1f, 0.01f, out visible);
            left = BossSignatureFx.Line(transform, "Left", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.08f, 3);
            right = BossSignatureFx.Line(transform, "Right", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.08f, 3);
            seam = BossSignatureFx.Line(transform, "Seam", BossRushFxBlend.Additive, BossRushFxKit.GainHot, 0.22f, 4);
            ash = BossSignatureFx.Hand(transform, "Ash", BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 40,
                BossSignatureFx.A(BossSignatureFx.Smoke, 0.75f), 0.1f, 0.7f, 80f);
            if (ash != null) BossSignatureFx.Flutter(ash, 0.4f, 0.4f);
            dust = StormFx.Puffs(transform, "Dust", new Color(0.3f, 0.23f, 0.18f), 0.62f, 1.7f, 36, 0);
            sparks = BossSignatureFx.Streaks(transform, "Sparks", 80, BossSignatureFx.Ember, 0.05f);
            if (sparks != null) { ParticleSystem.MainModule main = sparks.main; main.gravityModifier = 0.7f; }
            lamp = BossSignatureFx.Lamp(transform, Vector3.up, BossSignatureFx.Ember, 7f);
        }

        internal void Warn(Vector3 origin, Vector3 direction, float distance, float seconds, bool last)
        {
            if (this == null) return;
            from = origin; dir = direction; length = distance; warnSeconds = Mathf.Max(0.1f, seconds); warnAge = 0f;
            warning = true; locked = false; running = false; heavy = last;
        }

        internal void Aim(Vector3 origin, Vector3 direction, float distance)
        {
            if (this == null || locked) return;
            from = origin; dir = direction; length = distance;
        }

        /// <summary>方向锁死的那一下：线条一亮，不再跟着人转。</summary>
        internal void Lock() { if (this != null && !locked) { locked = true; glow = 1f; } }

        internal void Go()
        {
            if (this == null) return;
            warning = false; running = true;
            last = boss.transform.position;
            BossFxGhost.Leave(boss, BossSignatureFx.Ember, heavy ? 0.5f : 0.36f, transform);
            for (int i = 0; i < 6; i++)
                BossSignatureFx.Put(dust, last + Vector3.up * 0.4f, Quaternion.Euler(0f, UnityEngine.Random.Range(-50f, 50f), 0f) * -dir * UnityEngine.Random.Range(1.5f, 3.4f) + Vector3.up * 0.3f,
                    UnityEngine.Random.Range(0.9f, 1.5f), UnityEngine.Random.Range(0.5f, 0.9f));
        }

        internal void Stop()
        {
            if (this == null || !running) return;
            running = false;
            Vector3 at = boss != null ? boss.transform.position : last;
            int n = heavy ? 11 : 6;
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Quaternion.Euler(0f, UnityEngine.Random.Range(-46f, 46f), 0f) * dir;
                BossSignatureFx.Put(dust, at + d * 0.6f + Vector3.up * 0.45f, d * UnityEngine.Random.Range(2.4f, 5.5f) + Vector3.up * 0.35f, UnityEngine.Random.Range(1f, 1.9f), UnityEngine.Random.Range(0.6f, 1f));
                BossSignatureFx.Put(sparks, at + Vector3.up * 0.3f, d * UnityEngine.Random.Range(4f, 10f) + Vector3.up * UnityEngine.Random.Range(1.5f, 4.5f), UnityEngine.Random.Range(0.05f, 0.1f), UnityEngine.Random.Range(0.3f, 0.7f));
            }
            if (!heavy) return;
            BossFxBrushWave.Launch(at, 3.4f, BossSignatureFx.Cinnabar, 0.75f);
            DragonKingFxShared.Shake(at, 0.45f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, at);
        }

        /// <summary>整套冲完了。</summary>
        internal void Done() { if (this != null) { Landed = true; End(0.9f); } }

        protected override void Tick(float dt)
        {
            if (flames == null) { flames = BossSignatureFx.Flames(transform, "Flames", 190, 1.6f, 1.5f); if (flames == null) BossSignatureFx.Warm(); }
            glow = Mathf.MoveTowards(glow, 0f, dt / 0.22f);
            float ink = 0f, line = 0f, drawn = 1f, hot = 0f;
            if (warning)
            {
                warnAge += dt;
                float k = Mathf.Clamp01(warnAge / warnSeconds);
                drawn = BossSignatureFx.EaseOut(k / 0.7f);
                ink = 0.62f * BossSignatureFx.Smooth(k / 0.3f);
                line = Mathf.Lerp(0.2f, 0.5f, k) + glow;
                hot = Mathf.Lerp(0.05f, 0.55f, k * k) + glow * 0.4f;
                if (locked && lamp != null) lamp.intensity = 2.2f * k;
                if (UnityEngine.Random.value < dt * 40f)
                    BossSignatureFx.Put(sparks, from + UnityEngine.Random.insideUnitSphere * 0.5f + Vector3.up * 0.3f, -dir * 1.4f + Vector3.up * UnityEngine.Random.Range(1f, 3f), 0.07f, 0.5f);
            }
            else if (running && boss != null)
            {
                Vector3 now = boss.transform.position;
                ink = 0.62f;
                hot = 0.5f;
                runDebt += (now - last).magnitude;
                while (runDebt > 0.15f)
                {
                    runDebt -= 0.15f;
                    Vector3 p = Vector3.Lerp(now, last, UnityEngine.Random.value) + UnityEngine.Random.insideUnitSphere * 0.4f;
                    p.y = now.y + UnityEngine.Random.Range(0.25f, 1.1f);
                    BossSignatureFx.Billow(flames, p, -dir * UnityEngine.Random.Range(0.5f, 2.5f) + Vector3.up * UnityEngine.Random.Range(0.4f, 1.5f), UnityEngine.Random.Range(0.8f, 1.6f), UnityEngine.Random.Range(0.3f, 0.6f));
                    if (UnityEngine.Random.value < 0.4f) BossSignatureFx.Put(sparks, p, -dir * UnityEngine.Random.Range(1f, 5f) + UnityEngine.Random.insideUnitSphere * 2f, 0.07f, 0.45f);
                    if (UnityEngine.Random.value < 0.2f)
                        BossSignatureFx.Put(ash, p + Vector3.up * 0.4f, -dir * 0.6f + Vector3.up * 0.4f, UnityEngine.Random.Range(0.14f, 0.28f), UnityEngine.Random.Range(1.2f, 2f));
                }
                last = now;
                if (lamp != null) { lamp.transform.position = now + Vector3.up; lamp.intensity = 4f; }
            }
            else if (lamp != null) lamp.intensity = Mathf.MoveTowards(lamp.intensity, 0f, dt * 9f);

            float y = from.y + ArenaTrialsFx.GroundLift;
            Vector3 side = new Vector3(dir.z, 0f, -dir.x) * BossSignatureRules.DashHitRadius;
            Vector3 a = new Vector3(from.x, y, from.z), b = a + dir * (length * drawn);
            Set(left, a + side, b + side, Mathf.Clamp01(line) * 0.4f);
            Set(right, a - side, b - side, Mathf.Clamp01(line) * 0.4f);
            Set(seam, a, b, Mathf.Clamp01(line * 0.55f + glow));
            Brush(stroke, a - Vector3.up * 0.01f, length * drawn, BossSignatureFx.Ink, Mathf.Min(0.85f, ink * 1.3f), dt);
            Brush(heat, a, length * drawn, Color.Lerp(BossSignatureFx.Cinnabar, BossSignatureFx.Ember, heat != null ? heat.color.a * 1.6f - 0.3f : 0f), hot * 0.8f, dt);
        }

        /// <summary>干笔贴图：笔画高约占整张的两成，拉到真实判定宽度；亮得快、褪得慢。</summary>
        private void Brush(SpriteRenderer r, Vector3 start, float run, Color color, float level, float dt)
        {
            if (r == null) return;
            Vector3 size = r.sprite.bounds.size;
            r.transform.position = start + dir * (run * 0.5f);
            r.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.down, dir));
            r.transform.localScale = new Vector3(run * 1.16f / Mathf.Max(0.01f, size.x), BossSignatureRules.DashHitRadius * 2f / Mathf.Max(0.01f, size.y * 0.21f), 1f);
            float shown = r.color.a;
            r.color = BossSignatureFx.A(color, Mathf.MoveTowards(shown, level, dt * (level > shown ? 6f : 1.6f)));
        }

        private static void Set(LineRenderer line, Vector3 a, Vector3 b, float level)
        {
            if (line == null) return;
            if (line.positionCount != 2) line.positionCount = 2;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            line.startColor = BossSignatureFx.A(BossSignatureFx.Cinnabar, 0f);
            line.endColor = BossSignatureFx.A(BossSignatureFx.Ember, level);
        }
    }

    /// <summary>残影：把角色此刻的样子烤成一层淡光留在原地，很快散掉。</summary>
    internal sealed class BossFxGhost : MonoBehaviour
    {
        private const int PartLimit = 24;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private readonly List<Mesh> baked = new List<Mesh>(8);
        private readonly List<MeshRenderer> parts = new List<MeshRenderer>(PartLimit);
        private MaterialPropertyBlock block;
        private Color color;
        private float seconds, age;

        internal static void Leave(CharacterMainControl source, Color tint, float life, Transform near)
        {
            if (source == null || source.characterModel == null) return;
            GameObject go = null;
            try
            {
                Material material = BossRushFxKit.GetMaterial(BossRushFxBlend.Additive, Texture2D.whiteTexture, 1f);
                if (material == null) return;
                go = new GameObject("BossRush_Ghost");
                go.transform.position = source.transform.position;
                BossFxGhost ghost = go.AddComponent<BossFxGhost>();
                ghost.block = new MaterialPropertyBlock();
                ghost.color = tint;
                ghost.seconds = Mathf.Max(0.05f, life);
                foreach (SkinnedMeshRenderer skin in source.characterModel.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    if (ghost.parts.Count >= PartLimit) break;
                    if (!BossSignatureFx.IsBody(skin) || skin.sharedMesh == null) continue;
                    Mesh mesh = new Mesh();
                    ghost.baked.Add(mesh);
                    skin.BakeMesh(mesh, true);
                    ghost.Add(skin.transform, mesh, Vector3.one, material);
                }
                foreach (MeshRenderer part in source.characterModel.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (ghost.parts.Count >= PartLimit) break;
                    MeshFilter filter = BossSignatureFx.IsBody(part) ? part.GetComponent<MeshFilter>() : null;
                    if (filter == null || filter.sharedMesh == null) continue;
                    ghost.Add(part.transform, filter.sharedMesh, part.transform.lossyScale, material);
                }
                if (ghost.parts.Count == 0) Destroy(go);
                else ghost.Paint(1f);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 残影: " + e.Message);
                if (go != null) Destroy(go);
            }
        }

        private void Add(Transform from, Mesh mesh, Vector3 scale, Material material)
        {
            GameObject part = new GameObject("GhostPart");
            part.transform.SetParent(transform, false);
            part.transform.SetPositionAndRotation(from.position, from.rotation);
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = part.AddComponent<MeshRenderer>();
            Material[] all = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < all.Length; i++) all[i] = material;
            renderer.sharedMaterials = all;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            parts.Add(renderer);
        }

        private void Paint(float level)
        {
            float k = 0.16f * level * level;
            block.SetVector(BaseColorId, new Vector4(color.r * k, color.g * k, color.b * k, 1f));
            for (int i = 0; i < parts.Count; i++) if (parts[i] != null) parts[i].SetPropertyBlock(block);
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= seconds) { Destroy(gameObject); return; }
            Paint(1f - age / seconds);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < baked.Count; i++) if (baked[i] != null) Destroy(baked[i]);
        }
    }
}
