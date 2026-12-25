using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 信号工长「红灯点名」的表现（判定与时序全在 <see cref="LastShiftEnemies"/>，这里只画）。
    /// 照住时缺了光柱就没有预警，所以光柱建不起来就报不可用，那一招不出；其余几层缺了照画。
    /// </summary>
    internal sealed class LastShiftLeaderFx : IDisposable
    {
        private readonly Transform root;
        private LastShiftSignalStage stage;
        private bool broken, disposed;

        internal LastShiftLeaderFx(Transform worldRoot) { root = worldRoot; }

        /// <summary>进图读条时调：在地底下建一套、照一下、点一下就收，头一回被他照住不卡。没预热成不影响刷怪。</summary>
        internal static void Preload(Transform worldRoot)
        {
            try
            {
                using (var fx = new LastShiftLeaderFx(worldRoot))
                {
                    Vector3 nowhere = Vector3.down * 500f;
                    fx.Beam(nowhere, nowhere + Vector3.forward, 1f);
                    fx.Mark(nowhere, 1f);
                }
            }
            catch (Exception e) { ModBehaviour.DevLog(LastShiftRaidScene.LogTag + " 红灯点名没预热成：" + e.Message); }
        }

        internal bool Available
        {
            get
            {
                if (disposed || broken || root == null) return false;
                if (stage != null) return true;
                try { stage = LastShiftSignalStage.Create(root); return true; }
                catch (Exception e)
                {
                    broken = true;
                    Debug.LogWarning(LastShiftRaidScene.LogTag + " 信号工长红光不可用（不出这一招）：" + e.Message);
                    return false;
                }
            }
        }

        /// <summary>照着的时候逐帧调：灯口、玩家胸口、蓄力 0–1。</summary>
        internal void Beam(Vector3 from, Vector3 to, float charge) { if (Available) stage.Aim(from, to, charge); }

        internal void HideBeam() { if (stage != null) stage.Drop(); }

        /// <summary>点上名以后逐帧调：玩家脚下、还剩几成（1→0）。</summary>
        internal void Mark(Vector3 feet, float remaining) { if (Available) stage.Follow(feet, remaining); }

        internal void HideMark() { if (stage != null) stage.Forget(); }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (stage != null) stage.Retire();
            stage = null;
        }
    }

    /// <summary>
    /// 红光那一套的舞台：
    /// - 照住：灯口一团光晕带一道横光，散成一束光柱，柱里飘着浮尘；人脚下一块红光斑套一圈刻度，随蓄力慢慢收紧；
    /// - 点上名：一圈笔触从脚下推开，此后跟着一圈朱砂分段环，慢慢转，快到头时淡掉。
    /// 照断了不是一刀切：光柱往灯口收，四分之一秒灭尽。没人逐帧喂它就自己收；全灭了整件停用，<see cref="LateUpdate"/> 不跑（根 AGENTS.md §4.12）。
    /// </summary>
    internal sealed class LastShiftSignalStage : MonoBehaviour
    {
        private static readonly Color Red = new Color(1f, .17f, .09f, 1f), Hot = new Color(1f, .70f, .52f, 1f);
        /// <summary>调用方断了喂多久算不照了（挂起、睡着）。</summary>
        private const float Stale = .3f;
        private const float ChestHeight = 1.1f, SpotWide = 1.75f, SpotTight = .95f, TicksWide = 2.35f, TicksTight = 1.2f, MarkRadius = 1.25f, WaveSeconds = .75f, WaveReach = 4.2f;
        private LineRenderer core, shaft;
        private SpriteRenderer flare, streak, wash, spot, ticks, runes, wave;
        private ParticleSystem dust;
        private float ticksRadius, runesRadius, waveRadius;
        private Vector3 lamp, chest, feet;
        private float charge, remaining, beam, mark, stamp, aimedAt, followedAt, debt;
        private bool aiming, following, retired;

        internal static LastShiftSignalStage Create(Transform root)
        {
            var go = new GameObject("LastShiftSignalFx");
            go.transform.SetParent(root, false);
            var made = go.AddComponent<LastShiftSignalStage>();
            try { made.Build(); }
            catch
            {
                Destroy(go);
                throw;
            }
            go.SetActive(false);
            return made;
        }

        private void Build()
        {
            shaft = Ray("Shaft", BossRushFxKit.GainSoft, 4);
            core = Ray("Core", BossRushFxKit.GainHot, 5);
            if (shaft == null || core == null) throw new InvalidOperationException("共享特效材质不可用");
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            flare = BossSignatureFx.Board(transform, "Flare", soft, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            streak = BossSignatureFx.Board(transform, "Streak", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            wash = BossSignatureFx.Wash(transform, 2.1f);
            spot = ArenaTrialsFx.FlatSoft(transform, "Spot", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            ticks = BossSignatureFx.Flat(transform, "Ticks", BestiaryFxTex.RuneRingTicks, BossRushFxBlend.Additive, BossRushFxKit.GainBright, TicksWide, .012f, out ticksRadius);
            runes = BossSignatureFx.Flat(transform, "Runes", BestiaryFxTex.RuneRingSegments, BossRushFxBlend.Additive, BossRushFxKit.GainBright, MarkRadius, .014f, out runesRadius);
            wave = BossSignatureFx.Flat(transform, "Wave", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, MarkRadius, .016f, out waveRadius);
            Order(spot, 1);
            Order(ticks, 2);
            Order(runes, 2);
            Order(wave, 3);
            Material mote = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            dust = mote != null ? BossRushFxKit.CreateEmitter("Dust", transform, Vector3.zero, mote, 48, true) : null;
            if (dust == null) return;
            BossSignatureFx.Tint(dust, Hot, Red, BossSignatureFx.A(Red, 0f), .3f);
            BossSignatureFx.Flutter(dust, .25f, .4f);
        }

        private LineRenderer Ray(string title, float gain, int order)
        {
            LineRenderer line = BossSignatureFx.Line(transform, title, BossRushFxBlend.Additive, gain, 1f, order);
            if (line == null) return null;
            line.alignment = LineAlignment.View;
            line.positionCount = 2;
            return line;
        }

        private static void Order(SpriteRenderer r, int order) { if (r != null) r.sortingOrder = order; }

        // ---------------- LastShiftLeaderFx 调 ----------------

        internal void Aim(Vector3 from, Vector3 to, float k)
        {
            lamp = from;
            chest = to;
            charge = Mathf.Clamp01(k);
            aimedAt = Time.time;
            aiming = true;
            Wake();
        }

        internal void Drop() { aiming = false; }

        internal void Follow(Vector3 at, float left)
        {
            if (!following) stamp = 0f;
            feet = at;
            remaining = Mathf.Clamp01(left);
            followedAt = Time.time;
            following = true;
            Wake();
        }

        internal void Forget() { following = false; }

        internal void Retire()
        {
            aiming = following = false;
            retired = true;
            if (!gameObject.activeSelf) Destroy(gameObject);
        }

        private void Wake()
        {
            if (gameObject.activeSelf) return;
            gameObject.SetActive(true);
            if (dust != null) dust.Play(true);
        }

        // ---------------- 逐帧 ----------------

        private void LateUpdate()
        {
            float dt = Time.deltaTime, now = Time.time;
            if (now - aimedAt > Stale) aiming = false;
            if (now - followedAt > Stale) following = false;
            beam = Mathf.MoveTowards(beam, aiming ? 1f : 0f, dt / (aiming ? .2f : .25f));
            mark = Mathf.MoveTowards(mark, following ? 1f : 0f, dt / (following ? .2f : .45f));
            DrawBeam(now, dt);
            DrawMark(now, dt);
            if (beam > 0f || mark > 0f || aiming || following) return;
            if (retired) Destroy(gameObject);
            else gameObject.SetActive(false);
        }

        private void DrawBeam(float now, float dt)
        {
            bool on = beam > 0f;
            core.enabled = shaft.enabled = on;
            float level = BossSignatureFx.Smooth(beam), full = charge * charge, breath = .93f + .07f * Mathf.Sin(now * 5.2f);
            if (on)
            {
                Vector3 tip = Vector3.Lerp(lamp, chest, BossSignatureFx.EaseOut(beam));
                // 光柱多伸出去一截再淡完：末端不留一道齐边。
                Vector3 past = tip + (chest - lamp).normalized * 1.4f;
                core.SetPosition(0, lamp);
                core.SetPosition(1, tip);
                core.startWidth = Mathf.Lerp(.05f, .13f, full);
                core.endWidth = core.startWidth * .6f;
                core.startColor = BossSignatureFx.A(Color.Lerp(Red, Hot, full), level * breath * Mathf.Lerp(.30f, 1f, full));
                core.endColor = BossSignatureFx.A(Red, level * breath * Mathf.Lerp(.12f, .75f, full));
                shaft.SetPosition(0, lamp);
                shaft.SetPosition(1, past);
                shaft.startWidth = .22f;
                shaft.endWidth = Mathf.Lerp(2.3f, 1.5f, charge);
                shaft.startColor = BossSignatureFx.A(Red, level * breath * Mathf.Lerp(.30f, .62f, charge));
                shaft.endColor = BossSignatureFx.A(Red, 0f);
                Drift(dt);
            }
            Quaternion view = BossSignatureFx.ViewRotation();
            float size = Mathf.Lerp(.55f, 1.15f, charge) * breath;
            Lens(flare, view, size, size, Red, level * Mathf.Lerp(.45f, .85f, charge));
            Lens(streak, view, size * 2.4f, .07f + .05f * charge, Hot, level * Mathf.Lerp(.2f, .9f, full));

            Vector3 ground = chest + Vector3.down * ChestHeight;
            float close = BossSignatureFx.Smooth(charge);
            Lay(spot, ground, .01f);
            ArenaTrialsFx.SetRadius(spot, Mathf.Lerp(SpotWide, SpotTight, close), ArenaTrialsFx.SoftRadius);
            ArenaTrialsFx.Tint(spot, Red, level * Mathf.Lerp(.16f, .55f, charge));
            Lay(ticks, ground, .012f);
            ArenaTrialsFx.SetRadius(ticks, Mathf.Lerp(TicksWide, TicksTight, close), ticksRadius);
            ArenaTrialsFx.Spin(ticks, Mathf.Lerp(16f, 58f, charge) * dt);
            ArenaTrialsFx.Tint(ticks, BossSignatureFx.Cinnabar, level * Mathf.Lerp(.15f, .9f, charge));
        }

        private void DrawMark(float now, float dt)
        {
            float level = BossSignatureFx.Smooth(mark) * BossSignatureFx.Smooth(remaining / .3f), breath = .86f + .14f * Mathf.Sin(now * 2.8f);
            Lay(runes, feet, .014f);
            ArenaTrialsFx.Spin(runes, -20f * dt);
            ArenaTrialsFx.Tint(runes, BossSignatureFx.Cinnabar, level * breath * .85f);
            // 照住的那块地和跟着的那圈共用一层淡墨，谁在就垫在谁脚下。
            float ink = Mathf.Max(BossSignatureFx.Smooth(beam) * Mathf.Lerp(.15f, .45f, charge), level * .45f);
            Lay(wash, mark > 0f ? feet : chest + Vector3.down * ChestHeight, 0f);
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, ink);
            if (following) stamp += dt;
            float k = Mathf.Clamp01(stamp / WaveSeconds);
            Lay(wave, feet, .016f);
            ArenaTrialsFx.SetRadius(wave, Mathf.Lerp(MarkRadius, WaveReach, BossSignatureFx.EaseOut(k)), waveRadius);
            ArenaTrialsFx.Tint(wave, Red, following ? .9f * (1f - k) * (1f - k) : 0f);
        }

        /// <summary>柱子里的浮尘：离灯口越远散得越开。</summary>
        private void Drift(float dt)
        {
            if (dust == null) return;
            for (debt += dt * Mathf.Lerp(10f, 20f, charge); debt >= 1f; debt -= 1f)
            {
                float u = UnityEngine.Random.Range(.08f, 1f);
                Vector3 at = Vector3.Lerp(lamp, chest, u) + UnityEngine.Random.insideUnitSphere * (.08f + .55f * u);
                BossSignatureFx.Put(dust, at, Vector3.up * UnityEngine.Random.Range(.02f, .14f), UnityEngine.Random.Range(.03f, .075f), UnityEngine.Random.Range(.9f, 1.6f));
            }
        }

        private void Lens(SpriteRenderer r, Quaternion view, float width, float tall, Color color, float alpha)
        {
            if (r == null) return;
            r.transform.position = lamp;
            BossSignatureFx.Face(r, view, width, tall, color, alpha);
        }

        private static void Lay(SpriteRenderer r, Vector3 at, float lift)
        {
            if (r != null) r.transform.position = at + Vector3.up * (ArenaTrialsFx.GroundLift + lift);
        }
    }
}
