// ============================================================================
// StormLordFx.cs - 岚君几招共用的演出：断招的金光、顺着地走的一笔、绷断的鸢线、摔在地上那一下，以及一招的底子
// ============================================================================
// 口径同 BossSignatureFx：墨在下、光在上，慢而沉，一次只演一件事。金光只表示「打这里」，朱砂光只表示「快躲」。
// ============================================================================

using System;
using System.Collections;
using UnityEngine;

namespace BossRush
{
    /// <summary>岚君的一招。时间线（Run）和画法（Draw）分开，规矩同 StormBossMove。</summary>
    internal abstract class StormLordMove : StormMoveShow
    {
        protected StormLord L;

        private float handoff = float.PositiveInfinity;
        /// <summary>接在后面的那一招；它起手以后，这一招就只剩地上和天上的那一半。</summary>
        internal StormLordMove Next;
        internal IEnumerator Rest;
        /// <summary>身子还归这一招管吗。</summary>
        protected bool Mine { get { return Next == null; } }
        /// <summary>用不着身子了：下一招可以起手。</summary>
        internal bool Free { get { return Age >= handoff; } }
        internal void Link(float at) { handoff = at; }

        /// <summary>打得断吗：不亮金光的那几招不行。</summary>
        internal virtual bool Breakable { get { return true; } }

        internal IEnumerator Begin(StormLord lord)
        {
            L = lord;
            Open(lord.PlayerAt, lord, lord.Boss);
            return Run();
        }

        protected abstract IEnumerator Run();

        /// <summary>主角再过 lead 秒会走到哪（地面上）。</summary>
        protected Vector3 Aim(float lead) { return L.Floor(L.PlayerAt + L.PlayerVelocity * lead); }

        /// <summary>主角顺着从 from 起、朝 dir 的线走了几米、偏右几米。</summary>
        protected void Where(Vector3 from, Vector3 dir, out float along, out float across)
        {
            StormLordRules.Project(L.PlayerAt.x, L.PlayerAt.z, from.x, from.z, dir.x, dir.z, out along, out across);
        }

        /// <summary>背后有大件或者实墙，从 dir 吹来的风就吹不着。</summary>
        protected bool Sheltered(Vector3 dir)
        {
            Vector3 chest = L.PlayerAt + Vector3.up * 1.1f;
            return L.Arena.Sheltered(L.PlayerAt, dir) || L.Wall(chest, -dir, 5f);
        }

        protected float PlayerFrom(Vector3 at) { return StormBossActor.Flat(L.PlayerAt - at).magnitude; }

        // ---------------- 几招共用的飞法 ----------------

        private StormLordPath way;
        private Vector3 post, wayFocus;
        private float wayBegun, waySeconds, wayPace;

        /// <summary>一段路分几成走完：从 pace（起步的速度乘总时长）接着飞，到头正好停住。</summary>
        protected static float Glide(float total, float k, float pace)
        {
            k = Mathf.Clamp01(k);
            return total * k * k * (3f - 2f * k) + Mathf.Min(pace, total * 2f) * k * (1f - k) * (1f - k);
        }

        /// <summary>从画面上方横着兜进来，seconds 秒后停在你面前：离你 ahead 米、比你高 high 米。</summary>
        protected void Come(float ahead, float high, float seconds)
        {
            Vector3 p = wayFocus = L.Focus;
            float s = Vector3.Dot(L.Body.Joint - p, L.Side) >= 0f ? 1f : -1f, rise = Mathf.Clamp(L.Floor(p + L.Up * ahead).y - p.y, 0f, 3f);
            post = L.Up * ahead + Vector3.up * (high + rise);
            way = L.Route(p + post + L.Up * 2f + L.Side * (s * 8f) + Vector3.up * 1.8f, p + post);
            wayBegun = Time.time;
            waySeconds = seconds;
            wayPace = L.Speed * seconds;
        }

        /// <summary>每帧调：在路上就接着飞，到了就停在那（nudge 是这会儿往哪偏）。到了返回真。</summary>
        protected bool Stay(Vector3 nudge, float ease = 0.2f)
        {
            float k = (Time.time - wayBegun) / waySeconds;
            if (k >= 1f) { L.Hover(L.Focus + post + nudge, ease); return true; }
            L.Fly(way, Glide(way.Total, k, wayPace), L.Focus - wayFocus);
            return false;
        }

        private float orbit;

        /// <summary>绕着 center 转圈，顺着它本来飞的那边转。</summary>
        protected void Orbit(Vector3 center, float radius, float high, float limit)
        {
            Vector3 d = StormBossActor.Flat(L.Body.Joint - center);
            d = d.sqrMagnitude > 0.04f ? d.normalized : L.Up;
            if (orbit == 0f) orbit = Vector3.Dot(StormFx.Side(d), L.Heading) >= 0f ? 1f : -1f;
            L.Steer(center + Quaternion.Euler(0f, 48f * orbit, 0f) * d * radius + Vector3.up * high, limit, 210f);
        }

        /// <summary>从它这会儿那边朝你冲过来的方向；它要是正好在镜头这一侧，就改成横着来，不从镜头后面钻出来。</summary>
        protected Vector3 Inward()
        {
            Vector3 d = StormBossActor.Flat(L.PlayerAt - L.Body.Joint);
            d = d.sqrMagnitude > 0.5f ? d.normalized : -L.Up;
            if (Vector3.Dot(d, L.Up) > 0.2f) d = (L.Side * (Vector3.Dot(d, L.Side) >= 0f ? 1f : -1f) - L.Up * 0.3f).normalized;
            return d;
        }
    }

    /// <summary>
    /// 岚君身上的金光：亮背脊时从尾巴往头一节节亮过去，亮额头时亮在那只眼上，双爪时亮在按住地面的那只爪子上。
    /// 攒得越满越白，打满就整片碎开。
    /// </summary>
    internal sealed class StormLordSpot : BossSignatureStage
    {
        private const int Ridge = 18;
        private StormLord lord;
        internal StormLordPart Part { get; private set; }
        private SpriteRenderer[] halo, core;
        private SpriteRenderer star, streak;
        private StormArc arc;
        private ParticleSystem motes;
        private Light lamp;
        private float filled, pulse, debt, lit;

        internal static StormLordSpot Begin(StormLord lord, StormLordPart part, float filled)
        {
            try
            {
                StormLordSpot spot = Open<StormLordSpot>("StormLordSpot", lord.Body.HeadAt, lord, lord.Boss);
                spot.Build(lord, part, filled);
                return spot;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StormLord] [WARNING] 断招金光: " + e.Message);
                return null;
            }
        }

        private void Build(StormLord owner, StormLordPart part, float share)
        {
            lord = owner;
            Part = part;
            filled = share;
            SafetySeconds = 30f;   // 连着的几招里一直亮着
            int n = part == StormLordPart.Ridge ? Ridge : 1;
            halo = new SpriteRenderer[n];
            core = new SpriteRenderer[n];
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            for (int i = 0; i < n; i++)
            {
                halo[i] = BossSignatureFx.Board(transform, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
                core[i] = BossSignatureFx.Board(transform, "Core", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            }
            star = BossSignatureFx.Board(transform, "Star", BossRushFxKit.GetShapeSprite(BossRushParticleShape.Star), BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            streak = BossSignatureFx.Board(transform, "Streak", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            if (part == StormLordPart.Claw) arc = new StormArc(transform, 0.8f, 0.2f, 48);
            motes = StormFx.Sparks(transform, BossSignatureFx.Gold, 60, -0.12f, 0.03f);
            lamp = BossSignatureFx.Lamp(transform, Vector3.zero, BossSignatureFx.Gold, 8f);
        }

        internal void Feed(float share)
        {
            if (this == null) return;
            filled = Mathf.Clamp01(share);
            pulse = 1f;
        }

        private Vector3 Spot()
        {
            if (Part == StormLordPart.Eye) return lord.Body.EyeAt;
            if (Part == StormLordPart.Claw) return lord.Body.ClawTop(Mathf.Max(0, lord.GlowPaw));
            return lord.Body.RidgePoint(0.72f, 1.25f);
        }

        internal void Shatter()
        {
            if (this == null) return;
            int n = Part == StormLordPart.Ridge ? 6 : 1;
            for (int i = 0; i < n; i++)
            {
                Vector3 at = n == 1 ? Spot() : lord.Body.RidgePoint(0.25f + i * 0.14f, 1.25f);
                BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(BossSignatureFx.GoldWhite, 4.6f, 0.24f));
                BossRushFxKit.PlayBurst(at, BossRushFxKit.Sparks(BossSignatureFx.Gold, 30));
            }
            lord.Sound.Play(StormCue.Break, Spot());
            DragonKingFxShared.Shake(lord.PlayerAt + Vector3.forward * 4f, 0.7f);
            Landed = true;
            End(0.25f);
        }

        protected override void Tick(float dt)
        {
            if (lord == null || lord.Body == null || !lord.Body.Alive) { End(0.1f); return; }
            pulse = Mathf.MoveTowards(pulse, 0f, dt * 5f);
            bool on = Part != StormLordPart.Claw || lord.GlowPaw >= 0;
            lit = Mathf.MoveTowards(lit, on ? 1f : 0f, dt * 4f);
            Quaternion view = BossSignatureFx.ViewRotation();
            Vector3 toward = view * Vector3.back * 0.6f, spot = Spot();
            Color hot = Color.Lerp(BossSignatureFx.Gold, BossSignatureFx.GoldWhite, filled);
            float breathe = 0.82f + 0.18f * Mathf.Sin(Age * 6.5f), level = lit * breathe;
            for (int i = 0; i < halo.Length; i++)
            {
                float here = 1f;
                Vector3 at = spot;
                if (Part == StormLordPart.Ridge)
                {
                    // 从尾巴往头一节节亮过去，亮过的留着余光
                    float k = i / (float)(Ridge - 1), front = Age / 0.85f;
                    here = Mathf.Clamp01((front - k) * 7f) * (0.45f + 0.55f * Mathf.Exp(-Mathf.Abs(front - k) * 3f) + 0.25f * Mathf.Sin(Age * 5f - i * 0.6f));
                    at = lord.Body.RidgePoint(k, 1.18f);
                }
                float size = (Part == StormLordPart.Ridge ? 1.5f : 2.4f) * (1f + 0.5f * pulse);
                BossSignatureFx.Face(halo[i], view, size, size, BossSignatureFx.Gold, 0.4f * level * here);
                if (halo[i] != null) halo[i].transform.position = at + toward;
                BossSignatureFx.Face(core[i], view, size * 0.24f, size * 0.24f, hot, level * here);
                if (core[i] != null) core[i].transform.position = at + toward;
            }
            float glint = Part == StormLordPart.Ridge ? 0f : level;
            BossSignatureFx.Face(star, view, 1.9f + pulse, 1.9f + pulse, hot, 0.8f * glint);
            BossSignatureFx.Face(streak, view, 4.4f * (0.7f + 0.3f * filled), 0.1f, hot, 0.85f * glint);
            if (star != null) star.transform.position = spot + toward;
            if (streak != null) streak.transform.position = spot + toward;
            if (lamp != null) { lamp.transform.position = spot + toward * 2f; lamp.intensity = (1.8f + 1.4f * filled + pulse) * level; }
            if (arc != null)
            {
                Vector3 feet = lord.Body.ClawAt[Mathf.Max(0, lord.GlowPaw)];
                arc.Place(lord.Floor(feet), 2.9f, Quaternion.LookRotation(-lord.Up).eulerAngles.y - 80f, 160f);
                arc.Tint(BossSignatureFx.Gold, 0.45f * lit, 0.8f * level);
            }
            debt += dt * 20f * lit;
            while (debt >= 1f)
            {
                debt -= 1f;
                Vector3 at = Part == StormLordPart.Ridge ? lord.Body.RidgePoint(StormFx.Rnd(0f, 1f), 1.2f) : spot;
                BossSignatureFx.Put(motes, at + UnityEngine.Random.insideUnitSphere * 0.7f, Vector3.up * StormFx.Rnd(0.5f, 1.6f), StormFx.Rnd(0.05f, 0.1f), StormFx.Rnd(0.4f, 0.8f));
            }
        }
    }

    /// <summary>整条龙摔在地上那一下，和它倒下时卷上天的那阵风。每次放一场，自己演完自己收。</summary>
    internal sealed class StormLordSplash
    {
        private readonly StormLord lord;

        internal StormLordSplash(StormLord lord) { this.lord = lord; }

        private StormBossStage Open(string name, Vector3 at)
        {
            StormBossStage stage = StormBossStage.Create(name, at, lord, lord.Boss, 7f);
            stage.Land();   // 血条那只倒下以后也把水落完
            return stage;
        }

        /// <summary>一圈风从 at 往外推：卷着灰和水沫，贴着地跑开。</summary>
        internal void Gust(Vector3 at, float radius)
        {
            try
            {
                StormBossStage stage = Open("StormLordGust", at);
                ParticleSystem mist = StormFx.Puffs(stage.transform, "Mist", new Color(0.6f, 0.68f, 0.72f), 0.5f, 2.1f, 70, 1);
                ParticleSystem drops = StormFx.Sparks(stage.transform, BossSignatureFx.MoonWhite, 160, 0.6f, 0.06f);
                StormLordBurst.Shock(lord, at + Vector3.up * 0.4f, Vector3.up, radius * 1.5f, 0.8f, 0.07f, 0.6f);
                StormFx.Ring(mist, at, radius * 0.2f, 24, radius * 0.8f, 0.7f, 2.3f, 1.2f);
                for (int i = 0; i < 70; i++)
                {
                    Vector3 d = StormFx.AnyDir();
                    BossSignatureFx.Put(drops, at + d * StormFx.Rnd(0.5f, radius * 0.4f) + Vector3.up * 0.3f, d * StormFx.Rnd(5f, 13f) + Vector3.up * StormFx.Rnd(0.5f, 4f), StormFx.Rnd(0.04f, 0.09f), StormFx.Rnd(0.4f, 0.9f));
                }
                float age = 0f;
                stage.Draw = dt => { age += dt; if (age > 1.8f) stage.End(0.3f); };
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 风: " + e.Message); }
        }

        /// <summary>
        /// 打赢那一刻：它盘旋着往上飞，脚下跟着卷起一根通天的风柱，越收越紧；seconds 秒后一道白光从天上贯下来，
        /// 风柱炸开，贴地推出去一大圈，水沫像雪一样慢慢落完。只是演出，不伤人。
        /// </summary>
        internal void Rise(Vector3 at, float seconds)
        {
            try
            {
                StormBossStage stage = StormBossStage.Create("StormLordRise", at, lord, lord.Boss, seconds + 6f);
                stage.Land();
                Transform root = stage.transform;
                var pillar = new StormLordVortex(root, lord.Up, 3, 1.4f, 1.9f, 5, StormLordLook.Wind(2f, 1.8f), 0.3f);
                var bolts = new[] { new StormLordBolt(root, 0.55f, 1.1f, 14), new StormLordBolt(root, 0.2f, 2.2f, 13) };
                ParticleSystem snow = StormFx.Sparks(root, BossSignatureFx.MoonWhite, 260, 0.1f, 0.02f);
                ParticleSystem mist = StormFx.Puffs(root, "RiseMist", new Color(0.6f, 0.68f, 0.72f), 0.4f, 2.4f, 40, 2);
                Light lamp = BossSignatureFx.Lamp(root, at + Vector3.up * 5f, new Color(0.75f, 0.9f, 1f), 26f);
                float age = 0f, debt = 0f;
                bool struck = false;
                stage.Draw = dt =>
                {
                    age += dt;
                    float k = Mathf.Clamp01(age / seconds), after = age - seconds, burst = BossSignatureFx.EaseOut(Mathf.Clamp01(after / 0.7f));
                    float level = BossSignatureFx.Smooth((age - 0.5f) / 1.6f) * (0.45f + 0.5f * k * k) * (1f - BossSignatureFx.Smooth(after / 0.75f));
                    pillar.Show(at, Mathf.Lerp(9f, 5.4f, BossSignatureFx.Smooth(k)) + 9f * burst, Mathf.Lerp(1.5f, 15f, k * k) * (1f - 0.55f * burst), level);
                    if (!struck)
                    {
                        // 地上的水沫被卷着往上走
                        for (debt += dt * 46f * k; debt >= 1f; debt -= 1f)
                        {
                            Vector3 d = StormFx.AnyDir(), p = at + d * StormFx.Rnd(4.5f, 8f) + Vector3.up * 0.2f;
                            BossSignatureFx.Put(snow, p, StormFx.Side(d) * -6f - d * 1.5f + Vector3.up * StormFx.Rnd(5f, 11f), StormFx.Rnd(0.05f, 0.1f), 1f);
                        }
                    }
                    if (!struck && after >= 0f)
                    {
                        struck = true;
                        DragonKingFxShared.Shake(lord.PlayerAt, 1.5f);
                        lord.Sound.Play(StormCue.Burst, at);
                        StormLordBurst.Shock(lord, at + Vector3.up * 0.4f, Vector3.up, 24f, 1.1f, 0.09f, 0.8f);
                        StormLordBurst.Shock(lord, at + Vector3.up * 7f, -(BossSignatureFx.ViewRotation() * Vector3.forward), 13f, 0.7f, 0.1f, 0.5f);
                        StormFx.Ring(mist, at, 2f, 26, 11f, 0.8f, 3f, 1.6f);
                        for (int i = 0; i < 150; i++)
                        {
                            Vector3 d = StormFx.AnyDir();
                            BossSignatureFx.Put(snow, at + d * StormFx.Rnd(0f, 11f) + Vector3.up * StormFx.Rnd(3f, 11f), d * StormFx.Rnd(0.2f, 1.6f) + Vector3.down * StormFx.Rnd(0.4f, 1.6f), StormFx.Rnd(0.08f, 0.2f), StormFx.Rnd(1.8f, 3.6f));
                        }
                    }
                    float flash = struck ? Mathf.Clamp01(1.25f - after / 0.42f) : 0f;
                    bolts[0].Show(at + Vector3.up * 30f, at, flash);
                    bolts[1].Show(at + Vector3.up * 30f, at, flash * 0.8f);
                    if (lamp != null) lamp.intensity = 1.6f * level + (struck ? 13f * Mathf.Exp(-after * 4.5f) : 0f);
                    if (after > 4f) stage.End(0.2f);
                };
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 升天: " + e.Message); }
        }

        /// <summary>牵着它的那根鸢线：先绷直、发亮，再从颈后断开，抽着弧往天上卷走。</summary>
        internal static void Thread(StormLord lord)
        {
            try
            {
                Vector3 far = lord.Body.Joint + lord.Up * 26f - lord.Side * 13f + Vector3.up * 22f;
                StormBossStage stage = StormBossStage.Create("StormLordThread", lord.Body.Joint, lord, lord.Boss, 5f);
                stage.Land();
                LineRenderer dark = BossSignatureFx.Line(stage.transform, "ThreadInk", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.2f, 7);
                LineRenderer gold = BossSignatureFx.Line(stage.transform, "Thread", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.07f, 8);
                const int n = 28;
                dark.positionCount = gold.positionCount = n;
                float age = 0f;
                bool cut = false;
                Vector3 neck = lord.Body.Joint;
                lord.Sound.Play(StormCue.Strain, neck);
                stage.Draw = dt =>
                {
                    age += dt;
                    if (age < 0.95f) neck = lord.Body.Spine.Point(1.6f) + Vector3.up;
                    else if (!cut)
                    {
                        cut = true;
                        lord.Sound.Play(StormCue.Snap, neck);
                        BossRushFxKit.PlayBurst(neck, BossRushFxKit.Sparks(BossSignatureFx.Gold, 34));
                        DragonKingFxShared.Shake(lord.PlayerAt + Vector3.forward * 4f, 0.6f);
                    }
                    float tense = Mathf.Clamp01(age / 0.95f), loose = Mathf.Clamp01((age - 0.95f) / 1.3f), gone = BossSignatureFx.EaseOut(loose);
                    for (int i = 0; i < n; i++)
                    {
                        float k = i / (float)(n - 1);
                        Vector3 p = Vector3.Lerp(neck, far, k);
                        p += Vector3.down * (3.2f * (1f - tense) * Mathf.Sin(k * Mathf.PI));
                        p += Vector3.right * (Mathf.Sin(age * 70f + k * 9f) * 0.07f * tense * (1f - loose) * Mathf.Sin(k * Mathf.PI));
                        // 断头那一端抽得最狠，越往天上越稳
                        float whip = (1f - k) * gone;
                        p = Vector3.Lerp(p, far, whip * 0.75f) + new Vector3(Mathf.Sin(age * 9f - k * 6f) * 3.4f, Mathf.Cos(age * 7f - k * 5f) * 2.2f, 0f) * (whip * (1f - 0.4f * loose));
                        dark.SetPosition(i, p);
                        gold.SetPosition(i, p);
                    }
                    float on = Mathf.Clamp01(age / 0.25f) * (1f - BossSignatureFx.Smooth((loose - 0.35f) / 0.65f));
                    ArenaTrialsFx.Tint(dark, BossSignatureFx.Ink, 0.7f * on);
                    ArenaTrialsFx.Tint(gold, Color.Lerp(BossSignatureFx.Gold, BossSignatureFx.GoldWhite, tense), Mathf.Lerp(0.35f, 1f, tense) * on);
                    if (loose >= 1f) stage.End(0.1f);
                };
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 鸢线: " + e.Message); }
        }

        /// <summary>整条龙摔在地上：一圈灰、放射的裂纹。</summary>
        internal void Crash(Vector3 at)
        {
            try
            {
                StormBossStage stage = Open("StormLordCrash", at);
                Transform root = stage.transform;
                ParticleSystem dust = StormFx.Puffs(root, "Dust", new Color(0.42f, 0.41f, 0.39f), 0.6f, 2f, 70, 1);
                ParticleSystem chips = StormFx.Sparks(root, BossSignatureFx.Ember, 90, 1.3f, 0.05f);
                SpriteRenderer wash = BossSignatureFx.Wash(root, 6.5f);
                var cracks = new BossFxCrack[9];
                for (int i = 0; i < cracks.Length; i++)
                {
                    Vector3 dir = StormFx.Dir(i * 40f + StormFx.Rnd(-12f, 12f));
                    float reach = StormFx.Rnd(3.4f, 6.2f) * (Mathf.Abs(dir.x) > 0.5f ? 1.25f : 0.75f);
                    cracks[i] = new BossFxCrack(root, at + dir * 0.6f, at + dir * reach, 0.5f, StormFx.Rnd(0.1f, 0.17f), 9);
                }
                StormLordBurst.Slam(lord, at, 5.5f, 2f);
                StormFx.Ring(dust, at, 1.6f, 22, 6.5f, 1.1f, 2.4f, 1.3f);
                StormFx.Ring(dust, at + Vector3.forward * 2.5f, 3.6f, 16, 4f, 1.8f, 2.8f, 1.6f);
                for (int i = 0; i < 46; i++) BossSignatureFx.Put(chips, at + StormFx.AnyDir() * StormFx.Rnd(0.4f, 2.4f), StormFx.AnyDir() * StormFx.Rnd(3f, 9f) + Vector3.up * StormFx.Rnd(3f, 9f), StormFx.Rnd(0.05f, 0.12f), StormFx.Rnd(0.5f, 1f));
                float age = 0f;
                stage.Draw = dt =>
                {
                    age += dt;
                    float gone = BossSignatureFx.Smooth((age - 3.4f) / 2.2f), warm = 1f - BossSignatureFx.Smooth(age / 1.8f);
                    for (int i = 0; i < cracks.Length; i++)
                    {
                        cracks[i].Reveal(BossSignatureFx.EaseOut(age / 0.18f));
                        cracks[i].Show(0.8f * (1f - gone), BossSignatureFx.Ember, 0.7f * warm, 1f);
                    }
                    ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.5f * (1f - gone) * BossSignatureFx.Smooth(age / 0.1f));
                    if (age > 5.8f) stage.End(0.3f);
                };
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 摔下来: " + e.Message); }
        }
    }
}
