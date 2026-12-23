// ============================================================================
// StormHeadGale.cs - 岚化官方首领的三道风刃：收风、亮金光、劈三下，一道比一道宽
// ============================================================================
// owner 是 StormSurgeField（定下这一趟的岚化首领时挂上）。平时还是官方 AI 端枪打，每隔一阵停手收风 0.95 秒：
//   胸口或背后亮一处金光（断招规矩同巢穴主：站到那一面打满 StormBossRules.BreakDamage 就断，倒地三秒、掉岚晶），没断就朝你劈三道风刃。
// 停手、放手都走 BossAIController（和别的停手共用计数）；只对主角用，看不见它、隔着墙、没盯上你时不放。
// ============================================================================

using System;
using System.Collections;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormHeadGale : MonoBehaviour
    {
        private static readonly StormInk Ink = new StormInk(new Color(0.92f, 0.66f, 0.32f), BossSignatureFx.GoldWhite, new Color(0.38f, 0.34f, 0.3f), BestiaryFxTex.MistPuff, BestiaryFxStyle.Dust);
        private const int BreakCrystals = 4;

        private CharacterMainControl head;
        private AICharacterController ai;
        private BossAIController control;
        private IEnumerator routine;
        private StormWeakSpot spot;
        private StormBossSite site;
        private Gale gale;
        private readonly float[] dealt = new float[3];
        private float scale, nextAt, checkAt, downUntil;
        private bool wantSide, listening;

        /// <summary>读数（实机验收读回）：放过几轮、断过几次。</summary>
        internal int Casts, Breaks;

        internal static StormHeadGale Attach(CharacterMainControl head, float strength)
        {
            if (head == null || head.Health == null) return null;
            StormHeadGale g = head.gameObject.AddComponent<StormHeadGale>();
            g.head = head;
            g.scale = StormBossRules.DamageScale(strength);
            g.ai = head.GetComponentInChildren<AICharacterController>();
            g.control = new BossAIController(head, "StormHead");
            g.nextAt = Time.time + StormBossRules.GaleEvery * 0.4f;
            if (head.Health.OnHurtEvent != null)
            {
                head.Health.OnHurtEvent.AddListener(g.Struck);
                g.listening = true;
            }
            return g;
        }

        private void Update()
        {
            float dt = Time.deltaTime, now = Time.time;
            if (dt <= 0f) return;
            if (head == null || head.Health == null || head.Health.IsDead) { Destroy(this); return; }
            if (downUntil > 0f)
            {
                if (now < downUntil) return;
                downUntil = 0f;
                control.Resume();
                nextAt = now + StormBossRules.GaleEvery;
                return;
            }
            if (routine != null)
            {
                bool more = false;
                try { more = routine.MoveNext(); }
                catch (Exception e) { ModBehaviour.DevLog("[StormBoss] [WARNING] 岚化首领出招出错: " + e); }
                if (!more) Finish(now);
                return;
            }
            if (now < nextAt || now < checkAt) return;
            checkAt = now + 0.3f;
            if (!Ready()) return;
            Casts++;
            routine = Cast();
        }

        private bool Ready()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (!BossSignatureStrike.IsPlayer(player) || ai == null || !ReferenceEquals(ai.searchedEnemy, player.mainDamageReceiver)) return false;
            Vector3 to = player.transform.position - head.transform.position;
            return Mathf.Abs(to.y) < 3f && StormBossActor.Flat(to).magnitude <= StormBossRules.GaleUseRange && BossSignatureStrike.InView(head)
                && !BossSignatureStrike.Blocked(head.transform.position + Vector3.up * 1.2f, player.transform.position + Vector3.up * 1.2f, false);
        }

        private Vector3 Aim()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 d = player != null ? StormBossActor.Flat(player.transform.position - head.transform.position) : head.CurrentAimDirection;
            return d.sqrMagnitude > 0.01f ? d.normalized : head.transform.forward;
        }

        /// <summary>风刃朝它脸对着的方向劈：转得不快，贴近了绕得到它侧面。</summary>
        private Vector3 Track(Vector3 dir)
        {
            return Vector3.RotateTowards(dir, Aim(), StormBossRules.HeadTurn * Mathf.Deg2Rad * Time.deltaTime, 0f).normalized;
        }

        private void Turn(Vector3 dir)
        {
            if (head.movementControl != null) head.movementControl.ForceTurnTo(dir);
        }

        private IEnumerator Cast()
        {
            control.Pause();
            wantSide = !wantSide;
            site = wantSide ? StormBossSite.Side : StormBossSite.Front;
            spot = StormWeakSpot.Begin(head, null, this, site, dealt[(int)site] / StormBossRules.BreakDamage);
            gale = Gale.Open(head, this, scale);
            Vector3 dir = Aim();
            for (float t = 0f; t < StormBossRules.GaleWindup; t += Time.deltaTime)
            {
                if (t < StormBossRules.GaleWindup * 0.78f) dir = Track(dir);
                Turn(dir);
                gale.Gather(dir, t / StormBossRules.GaleWindup);
                yield return null;
            }
            for (int i = 0; i < StormBossRules.GaleHalf.Length; i++)
            {
                gale.Cut(i, dir);
                float gap = StormBossRules.GaleGaps[i];
                for (float t = 0f; t < gap; t += Time.deltaTime)
                {
                    // 下一道出手前 0.12 秒锁死
                    if (t < gap - 0.12f) dir = Track(dir);
                    Turn(dir);
                    gale.Gather(dir, i + 1 < StormBossRules.GaleHalf.Length ? 0.55f + 0.45f * t / gap : 0f);
                    yield return null;
                }
            }
            for (float t = 0f; t < StormBossRules.MoveRest; t += Time.deltaTime) yield return null;
        }

        private void Finish(float now)
        {
            routine = null;
            if (spot != null) spot.End(0.25f);
            spot = null;
            if (gale != null) gale.Hush();
            gale = null;
            nextAt = now + StormBossRules.GaleEvery;
            if (downUntil <= 0f) control.Resume();
        }

        private void Struck(DamageInfo info)
        {
            if (routine == null || spot == null) return;
            CharacterMainControl from = info.fromCharacter;
            if (from == null || !(info.finalDamage > 0f) || !ZombieModeDamageRuntime.IsPlayerSideAttack(from)) return;
            Vector3 facing = head.CurrentAimDirection, to = from.transform.position - head.transform.position;
            if (StormBossRules.SiteOf(facing.x, facing.z, to.x, to.z) != site) return;
            int i = (int)site;
            dealt[i] += BossKillPace.Raw(head.Health, info);
            spot.Feed(dealt[i] / StormBossRules.BreakDamage);
            if (dealt[i] < StormBossRules.BreakDamage || head.Health.IsDead) return;
            dealt[i] = 0f;
            Breaks++;
            spot.Shatter();
            spot = null;
            downUntil = Time.time + StormBossRules.BreakSeconds;
            Finish(Time.time);
            Vector3 at = head.transform.position;
            StormFx.Thud(at, 2.4f, Ink.Main, 0.5f);
            BestiaryHitFeel.Play(BestiaryHitScene.BreakInterrupt, BestiaryHitTier.Heavy, at + Vector3.up, -to, BestiaryHitMaterial.Metal, from, head, null);
            BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, BreakCrystals, at + StormBossActor.Flat(to).normalized * 1.2f);
        }

        private void OnDestroy()
        {
            if (listening && head != null && head.Health != null && head.Health.OnHurtEvent != null) head.Health.OnHurtEvent.RemoveListener(Struck);
            listening = false;
            if (spot != null) spot.End(0.1f);
            if (gale != null) gale.Hush();
            routine = null;
            if (control != null && control.IsPaused && head != null) control.Resume();
        }

#if BOSSRUSH_DEV
        internal void DevCast() { nextAt = checkAt = 0f; if (routine == null) { Casts++; routine = Cast(); } }
#endif

        // ======================== 风 ========================

        /// <summary>收风和三道风刃：每道是一笔弧形飞白，走得很快，身后拖着沙。</summary>
        private sealed class Gale : BossSignatureStage
        {
            private sealed class Blade
            {
                internal StormCrescent Edge;
                internal Vector3 From, Dir, At;
                internal float Front = -1f, Half, Reach, Dead = -1f;
                internal bool Hit;
            }

            private readonly Blade[] blades = new Blade[StormBossRules.GaleHalf.Length];
            private CharacterMainControl boss;
            private StormStroke lane;
            private ParticleSystem wind, dust, grit;
            private float scale, gather, debt;
            private Vector3 aim;
            private bool hushed;

            internal static Gale Open(CharacterMainControl head, StormHeadGale owner, float scale)
            {
                Gale g = Open<Gale>("StormHeadGale", head.transform.position, owner, head);
                g.boss = head;
                g.scale = scale;
                g.SafetySeconds = 9f;
                g.lane = new StormStroke(g.transform, Ink);
                for (int i = 0; i < g.blades.Length; i++)
                    g.blades[i] = new Blade { Edge = new StormCrescent(g.transform, Ink), Half = StormBossRules.GaleHalf[i] };
                g.wind = BossSignatureFx.Hand(g.transform, "Wind", BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 90, BossSignatureFx.A(Color.Lerp(Ink.Dust, Ink.Main, 0.35f), 0.6f), 0.15f, 1.4f, 40f);
                g.dust = StormFx.Dust(g.transform, Ink, 110);
                g.grit = StormFx.Sparks(g.transform, Ink.Main, 160, 0.4f, 0.05f);
                return g;
            }

            /// <summary>收风：k 是攒到几成；0 表示不收了。</summary>
            internal void Gather(Vector3 dir, float k) { aim = dir; gather = Mathf.Clamp01(k); }

            /// <summary>第 i 道出手。</summary>
            internal void Cut(int i, Vector3 dir)
            {
                Blade b = blades[i];
                b.From = boss.transform.position;
                b.Dir = dir;
                b.Front = 0.9f;
                RaycastHit wall;
                b.Reach = Physics.Raycast(b.From + Vector3.up, dir, out wall, StormBossRules.GaleReach, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)
                    ? Mathf.Max(1.2f, wall.distance) : StormBossRules.GaleReach;
                StormFx.Throw(dust, b.From + Vector3.up * 0.4f, dir, 40f, 7, 2f, 6f, 0.1f, 0.6f, 0.9f, 1.6f, 0.5f, 0.8f);
                BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, b.From);
                DragonKingFxShared.Shake(b.From, 0.2f + 0.12f * i);
            }

            internal void Hush() { hushed = true; gather = 0f; Landed = true; }

            protected override void Tick(float dt)
            {
                bool any = false;
                for (int i = 0; i < blades.Length; i++) any |= Fly(blades[i], dt);
                if (boss != null && gather > 0f)
                {
                    Vector3 at = boss.transform.position + Vector3.up * 1.1f + aim * 0.5f;
                    lane.Show(boss.transform.position, aim, StormBossRules.GaleReach * BossSignatureFx.EaseOut(gather), StormBossRules.GaleHalf[StormBossRules.GaleHalf.Length - 1], 0.4f * gather, 0.14f * gather * gather, 0.12f + 0.4f * gather, dt);
                    debt += dt * Mathf.Lerp(30f, 95f, gather);
                    while (debt >= 1f)
                    {
                        debt -= 1f;
                        Vector3 d = StormFx.AnyDir(), from = at + d * StormFx.Rnd(1.6f, 3.6f) + Vector3.up * StormFx.Rnd(-0.8f, 0.4f);
                        float life = StormFx.Rnd(0.28f, 0.5f);
                        Vector3 pull = (at - from) / life + StormFx.Side(d) * 2.4f;
                        if (UnityEngine.Random.value < 0.45f) BossSignatureFx.Put(wind, from, pull, StormFx.Rnd(0.6f, 1.2f), life);
                        else BossSignatureFx.Put(grit, from, pull, StormFx.Rnd(0.04f, 0.08f), life);
                    }
                }
                else lane.Fade(dt * 1.6f);
                if (hushed && !any) End(0.5f);
            }

            private bool Fly(Blade b, float dt)
            {
                if (b.Front < 0f) return false;
                if (b.Dead >= 0f)
                {
                    b.Dead += dt;
                    b.Edge.Show(b.At + b.Dir * (b.Dead * 3f), b.Dir, b.Half, 1f - BossSignatureFx.Smooth(b.Dead / 0.35f));
                    return b.Dead < 0.35f;
                }
                float before = b.Front;
                b.Front = Mathf.Min(b.Reach, before + StormBossRules.GaleSpeed * dt);
                CharacterMainControl player = CharacterMainControl.Main;
                if (!b.Hit && boss != null && player != null)
                {
                    Vector3 p = player.transform.position - b.From;
                    if (Mathf.Abs(p.y) < 2f && StormBossRules.SweepHits(before, b.Front, Vector3.Dot(StormBossActor.Flat(p), b.Dir), Vector3.Dot(p, StormFx.Side(b.Dir)), b.Half, StormBossRules.GaleThick)
                        && BossSignatureStrike.Heavy(boss, StormBossRules.Damage, scale, b.From))
                    {
                        b.Hit = true;
                        BossSignatureFx.Hit(player.transform.position + Vector3.up, Ink.Hot);
                        BestiaryHitFeel.Play(BestiaryHitScene.HeavyHitsPlayer, BestiaryHitTier.Heavy, player.transform.position, b.Dir, BestiaryHitMaterial.Flesh, boss, player, null);
                    }
                }
                Vector3 at = b.From + b.Dir * b.Front;
                b.At = at + Vector3.up * 0.55f;
                b.Edge.Show(b.At, b.Dir, b.Half, Mathf.Clamp01(b.Front / 1.6f));
                int n = Mathf.Clamp(Mathf.CeilToInt((b.Front - before) * b.Half * 3f), 1, 8);
                for (int i = 0; i < n; i++)
                {
                    Vector3 on = at + StormFx.Side(b.Dir) * StormFx.Rnd(-b.Half, b.Half) - b.Dir * StormFx.Rnd(0.2f, 1f) + Vector3.up * 0.3f;
                    if (i % 2 == 0) StormFx.Lay(dust, on, b.Dir * StormFx.Rnd(1f, 4f) + Vector3.up * 0.4f, StormFx.Rnd(0.8f, 1.5f), StormFx.Rnd(0.45f, 0.8f));
                    else BossSignatureFx.Put(grit, on, b.Dir * StormFx.Rnd(4f, 9f) + Vector3.up * StormFx.Rnd(0.5f, 2f), 0.06f, 0.5f);
                }
                if (b.Front >= b.Reach) b.Dead = 0f;
                return true;
            }
        }
    }
}
