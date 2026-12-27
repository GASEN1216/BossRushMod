// ============================================================================
// StormLordMovesA.cs - 岚君的甩件与双爪
// ============================================================================
// 甩件：绕着小圈飞，尾巴垂到地上卷起一件大东西，抡圆了甩过来。东西落下就留在场上，是下一招悬雨的掩体。断了就松尾巴。
// 双爪：飞到面前一只爪子拍下来按住不放，顿半拍第二只拍下来，两只一起往回拽，地面犁出两道沟，沿途的掩体全碎。
//   先按住的那只亮金光，亮到开始拽为止。
// ============================================================================

using System.Collections;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormLordThrow : StormLordMove
    {
        private const int Root0 = StormLordSpine.Nodes - 11;
        private StormLordDebris wreck;
        private StormLordMark mark;
        private ParticleSystem drip, dust;
        private TrailRenderer wake;
        private Vector3 target, released, scoop;
        private Quaternion spin;
        private float yaw;
        private bool held, locked;

        protected override float Safety { get { return 14f; } }

        protected override void Build()
        {
            mark = new StormLordMark(Root, StormLord.Ink);
            drip = StormFx.Sparks(Root, BossSignatureFx.MoonWhite, 160, 1.6f, 0.05f);
            dust = StormFx.Dust(Root, StormLord.Ink, 50, 0.55f, 1.9f);
            wake = StormLordTrail.Open(Root, Vector3.zero, 2.6f, 0.34f, StormLordLook.Wind(1.6f, 1.4f));
        }

        /// <summary>尾巴这一刻该在哪：扫到地面、带着东西抡到最高、顿一下、甩出去。</summary>
        private Vector3 TailAt(float t)
        {
            StormLordSpine spine = L.Body.Spine;
            Vector3 hip = spine.At[Root0], to = StormBossActor.Flat(L.PlayerAt - hip);
            to = to.sqrMagnitude > 0.1f ? to.normalized : -L.Up;
            if (t < StormLordRules.ThrowDip)
            {
                scoop = L.Floor(hip - to * 3.5f) + Vector3.up * 0.7f;
                return Vector3.Lerp(spine.Loose, scoop, BossSignatureFx.Smooth(t / StormLordRules.ThrowDip));
            }
            // 绕着胯骨抡一个大圈：从身下兜起来、甩过头顶、朝人抽出去。尾巴一直是展开的
            Vector3 top = Vector3.up * 9.4f - to * 5f, whip = to * 10f + Vector3.up * 3.2f;
            float up = (t - StormLordRules.ThrowDip) / (StormLordRules.ThrowSwing - StormLordRules.ThrowDip);
            if (up < 0.68f) return hip + Vector3.Slerp(scoop - hip, top, BossSignatureFx.Smooth(up / 0.62f));
            return hip + Vector3.Slerp(top, whip, BossSignatureFx.Smooth((up - 0.68f) / 0.32f));
        }

        private void Circle() { Orbit(L.Focus + L.Up * 8.2f, 5.4f, 6.2f, 10.5f); }

        protected override IEnumerator Run()
        {
            yaw = StormFx.Rnd(0f, 180f);
            wreck = L.Arena.Lift();
            wreck.Go.SetActive(false);
            StormLordSpine spine = L.Body.Spine;
            while (Age < StormLordRules.ThrowSwing)
            {
                float t = Age;
                Circle();
                spine.Tail(TailAt(t));
                Vector3 tip = spine.TailTip;
                if (!held && t >= StormLordRules.ThrowDip)
                {
                    held = true;
                    wreck.Go.SetActive(true);
                    StormFx.Ring(dust, L.Floor(tip), 0.8f, 14, 3f, 1.6f, 1.8f, 0.9f);
                    StormFx.Thud(L.Floor(tip), 3.4f, StormLord.Ink.Main, 0.4f, null);
                    L.Sound.Play(StormCue.Haul, tip);
                }
                if (held)
                {
                    spin = Quaternion.Euler(20f * Mathf.Sin(t * 5f), yaw + (t - StormLordRules.ThrowDip) * 90f, 24f * Mathf.Sin(t * 3.7f));
                    wreck.Carry(tip - spin * Vector3.up * (wreck.Size.y * 0.5f), spin);
                    Drag(tip, t > StormLordRules.ThrowSwing - 0.45f);
                    for (int i = 0; i < 2; i++) BossSignatureFx.Put(drip, tip + UnityEngine.Random.insideUnitSphere * wreck.Reach, Vector3.down * StormFx.Rnd(0.5f, 3f), StormFx.Rnd(0.05f, 0.11f), 0.8f);
                }
                if (t < StormLordRules.ThrowLock) target = L.Arena.Apart(Aim(0.5f));
                else if (!locked) { locked = true; L.Sound.Tell(StormCue.TellCrush, target, StormLordRules.ThrowSwing - StormLordRules.ThrowLock + StormLordRules.ThrowFlight); }
                yield return null;
            }
            released = spine.TailTip;
            for (float t = 0f; t < StormLordRules.ThrowFlight; t += L.Dt)
            {
                float k = t / StormLordRules.ThrowFlight;
                Vector3 at = Vector3.Lerp(released, target, k);
                at.y = target.y + StormLordRules.ThrowHeight(k, released.y - target.y);
                Quaternion turn = Quaternion.Slerp(spin * Quaternion.Euler(0f, 260f * k, 170f * (1f - k)), Quaternion.Euler(0f, yaw, 0f), BossSignatureFx.EaseIn(k));
                wreck.Carry(at, turn);
                Drag(at + Vector3.up * (wreck.Size.y * 0.5f), true);
                for (int i = 0; i < 2; i++) BossSignatureFx.Put(drip, at + UnityEngine.Random.insideUnitSphere * wreck.Reach, Vector3.up * StormFx.Rnd(0f, 2f), StormFx.Rnd(0.05f, 0.11f), 0.7f);
                Circle();
                if (Mine && k < 0.5f) spine.Tail(TailAt(StormLordRules.ThrowSwing));
                yield return null;
            }
            Land();
            Drag(target, false);
            StormLordBurst.Slam(L, target, StormLordRules.ThrowRadius * 1.25f, 1.25f, StormCue.Wreck);
            if (PlayerFrom(target) <= StormLordRules.ThrowRadius + StormBossRules.Body * 0.5f) L.Hit(StormLordRules.Damage, target);
            // 砸实了再顺着势头滑开一截，停在人旁边当掩体，不把人扣在底下
            Vector3 away = StormBossActor.Flat(target - L.PlayerAt);
            bool clear = away.magnitude > wreck.Reach + 1.2f;
            if (away.sqrMagnitude < 0.25f) away = StormBossActor.Flat(target - released);
            Vector3 rest = clear ? target : Clear(target, away.normalized, wreck.Reach + 1.9f);
            if (rest != target) away = StormBossActor.Flat(rest - target);
            while (Since < StormLordRules.ThrowSkid)
            {
                float k = Since / StormLordRules.ThrowSkid, rock = Mathf.Sin(k * Mathf.PI) * (rest == target ? 0f : 1f);
                Vector3 at = Vector3.Lerp(target, rest, BossSignatureFx.EaseOut(k)) + Vector3.up * (0.3f * rock);
                wreck.Carry(at, Quaternion.AngleAxis(13f * rock, Vector3.Cross(Vector3.up, away.normalized)) * Quaternion.Euler(0f, yaw + 24f * BossSignatureFx.EaseOut(k), 0f));
                if (rock > 0.2f) BossSignatureFx.Put(dust, at + StormFx.AnyDir() * wreck.Reach * 0.6f, Vector3.up * 0.6f - away.normalized, StormFx.Rnd(0.8f, 1.5f), 0.7f);
                yield return null;
            }
            wreck.Settle(rest, yaw + 24f);
            L.Arena.Add(wreck);
            wreck = null;
            while (Since < 0.55f) yield return null;
        }

        /// <summary>往 dir 滑 far 米；那边有墙就往旁边偏，四面都堵着才停在最空的那边。</summary>
        private Vector3 Clear(Vector3 from, Vector3 dir, float far)
        {
            Vector3 best = dir;
            float room = -1f;
            for (int i = 0; i < 8 && room < far; i++)
            {
                Vector3 way = Quaternion.Euler(0f, ((i + 1) / 2) * 45f * ((i & 1) == 0 ? 1f : -1f), 0f) * dir;
                float free = Mathf.Min(far, Mathf.Max(0f, L.Room(from + Vector3.up * 1.2f, way, far + wreck.Reach) - wreck.Reach));
                if (free > room) { room = free; best = way; }
            }
            return L.Arena.Apart(from + best * room);
        }

        /// <summary>抡起来以后，大件后面拖着一条风。</summary>
        private void Drag(Vector3 at, bool on)
        {
            if (wake == null) return;
            wake.transform.position = at;
            if (on && !wake.emitting) wake.Clear();
            wake.emitting = on;
        }

        protected override void Dropped()
        {
            if (wreck == null) return;
            // 断了：尾巴一松，东西掉下去
            StormLordDebris gone = wreck;
            wreck = null;
            if (gone.Go != null && gone.Go.activeSelf)
            {
                Rigidbody body = gone.Go.AddComponent<Rigidbody>();
                body.velocity = Vector3.up * 2f + L.Up * 4f;
                body.angularVelocity = UnityEngine.Random.insideUnitSphere * 3f;
            }
            L.Arena.Discard(gone, 2f);
        }

        protected override void Draw(float dt)
        {
            if (Landed)
            {
                mark.Hide();
                if (Since > 1.4f) Close(0.3f);
                return;
            }
            float k = Mathf.Clamp01((Age - 0.55f) / (StormLordRules.ThrowSwing + StormLordRules.ThrowFlight - 0.55f));
            if (k > 0f) mark.Show(target, StormLordRules.ThrowRadius, k, Mathf.Clamp01(k * 4f));
        }
    }

    internal sealed class StormLordClaw : StormLordMove
    {
        private readonly StormLordMark[] marks = new StormLordMark[2];
        private readonly StormLordTrace[] furrows = new StormLordTrace[2];
        private readonly Vector3[] at = new Vector3[2];
        private readonly StormLordWall[] spray = new StormLordWall[4];
        private readonly TrailRenderer[] rakes = new TrailRenderer[2];
        private readonly float[] slamAt = { -1f, -1f };
        private ParticleSystem dust, chips;
        private Vector3 pull, aside;
        private float yaw, pullAt = -1f, front;
        private int first;
        private bool raked, split;

        protected override float Safety { get { return 14f; } }
        protected override bool Rolling { get { return pullAt >= 0f && !raked; } }

        protected override void Build()
        {
            for (int i = 0; i < 2; i++)
            {
                marks[i] = new StormLordMark(Root, StormLord.Ink);
                furrows[i] = new StormLordTrace(Root, StormLord.Ink);
                rakes[i] = StormLordTrail.Open(Root, Vector3.zero, 2.8f, 0.22f, StormLordLook.Blade(2f), 10);
            }
            StormLordLook flung = StormLordLook.Dust(2.4f, 0.1f);
            flung.Scroll = new Vector4(0.1f, -1.2f, 0.2f, -1.8f);
            for (int i = 0; i < spray.Length; i++) spray[i] = new StormLordWall(Root, flung, 4);
            dust = StormFx.Dust(Root, StormLord.Ink, 90, 0.55f, 1.8f);
            chips = StormFx.Sparks(Root, BossSignatureFx.Ember, 160, 1.2f, 0.05f);
        }

        /// <summary>爪子举在半空跟着人，最后那一下直着拍下来。</summary>
        private void Raise(int side, float t, float land)
        {
            float k = Mathf.Clamp01(t / land), drop = Mathf.Clamp01((t - (land - 0.13f)) / 0.13f);
            Vector3 high = at[side] + Vector3.up * Mathf.Lerp(3.5f, 6.6f, BossSignatureFx.EaseOut(k * 1.4f)) + pull * 2.4f;
            if (rakes[side] != null)
            {
                // 拍下来那一下带着风
                rakes[side].transform.position = Vector3.Lerp(high, at[side], drop * drop) + Vector3.up;
                if (drop > 0f && !rakes[side].emitting) { rakes[side].Clear(); rakes[side].emitting = true; }
            }
            L.Paw(side, Vector3.Lerp(high, at[side], drop * drop), yaw, Mathf.Lerp(-46f, 0f, drop), drop > 0f ? 0f : 0.09f);
        }

        private void Slam(int side)
        {
            slamAt[side] = Age;
            L.Body.ClawPlanted[side] = true;
            if (rakes[side] != null) rakes[side].emitting = false;
            StormLordBurst.Slam(L, at[side], StormLordRules.ClawRadius * 1.2f, 1f, StormCue.Stomp);
            Vector3 center = at[side];
            L.Arena.ShatterRound(center, 1.4f);
            if (PlayerFrom(center) <= StormLordRules.ClawRadius + StormBossRules.Body * 0.5f) L.Hit(StormLordRules.Damage, center);
        }

        protected override IEnumerator Run()
        {
            pull = L.Up;
            aside = L.Side;
            yaw = Quaternion.LookRotation(-pull).eulerAngles.y;
            first = Vector3.Dot(L.PlayerAt - L.Body.Joint, aside) < 0f ? 0 : 1;   // 它朝着你：右爪在画面左边
            int second = 1 - first;
            at[first] = Aim(0f);
            Come(7.6f, 4.2f, 0.95f);
            L.Roar(0.5f);
            while (Age < StormLordRules.ClawFirst)
            {
                if (Age < StormLordRules.ClawFirst - StormLordRules.ClawLock) at[first] = Aim(0.3f);
                Raise(first, Age, StormLordRules.ClawFirst);
                Stay(Vector3.up * 0.6f);
                L.Look(at[first] + Vector3.up, 0.15f);
                yield return null;
            }
            Slam(first);
            L.GlowPaw = first;
            at[second] = Beside(second);
            float gap = StormLordRules.ClawSecond - StormLordRules.ClawFirst;
            while (Age < StormLordRules.ClawSecond)
            {
                L.Paw(first, at[first], yaw, 0f, 0f);
                if (Age < StormLordRules.ClawSecond - StormLordRules.ClawLock) at[second] = Beside(second);
                Raise(second, Age - StormLordRules.ClawFirst, gap);
                Lean(0f);
                yield return null;
            }
            Slam(second);
            for (int side = 0; side < 2; side++) furrows[side].Lay(L, at[side] - pull * 0.6f, pull, StormLordRules.ClawPullLong + 1f);
            while (Age < StormLordRules.ClawPull)
            {
                float dig = Mathf.Sin((Age - StormLordRules.ClawSecond) * 38f) * 0.05f;   // 使劲之前先咬住，抖两下
                for (int side = 0; side < 2; side++) L.Paw(side, at[side] + aside * dig, yaw, 4f, 0f);
                Lean(0f);
                yield return null;
            }
            L.GlowPaw = -1;
            pullAt = Age;
            L.Sound.Play(StormCue.Drag, at[first]);
            DragonKingFxShared.Shake(L.PlayerAt + pull * 3f, 0.8f);
            bool hit = false;
            float was = 0f;
            for (float t = 0f; t < StormLordRules.ClawDrag;)
            {
                t += L.Dt;
                front = Mathf.Clamp01(t / StormLordRules.ClawDrag);
                float now = StormLordRules.ClawFront(t), before = was;
                for (int side = 0; side < 2; side++)
                {
                    float along, across;
                    Where(at[side], pull, out along, out across);
                    if (!hit && StormLordRules.ClawHits(along, across, before, now)) hit = L.Hit(StormLordRules.Damage, at[side] + pull * (before - 2f));
                    Vector3 from = at[side], paw = L.Floor(from + pull * now);
                    L.Arena.ShatterAlong(from, pull, before, now, StormLordRules.ClawHalf);
                    L.Paw(side, paw, yaw, 10f, 0f);
                    for (int i = 0; i < 3; i++)
                        BossSignatureFx.Put(chips, paw + aside * StormFx.Rnd(-1.5f, 1.5f) + Vector3.up * 0.2f, aside * StormFx.Rnd(-3f, 3f) + pull * StormFx.Rnd(2f, 8f) + Vector3.up * StormFx.Rnd(2f, 6f), StormFx.Rnd(0.05f, 0.12f), 0.6f);
                    StormFx.Lay(dust, paw + aside * StormFx.Rnd(-1.4f, 1.4f) - pull * 0.4f + Vector3.up * 0.3f, aside * StormFx.Rnd(-1f, 1f) + pull * 1.5f + Vector3.up * 0.8f, StormFx.Rnd(1.2f, 2f), 0.9f);
                }
                was = now;
                Lean(4f * front);
                yield return null;
            }
            for (int side = 0; side < 2; side++) L.Body.ClawPlanted[side] = false;
            raked = true;
            Land();
            for (float t = 0f; t < 0.25f; t += L.Dt) { Lean(4f); yield return null; }
        }

        /// <summary>第二只落在第一只旁边：两条胳膊不交叉，也不叠在同一处。</summary>
        private Vector3 Beside(int side)
        {
            Vector3 p = Aim(0.35f);
            float d = Vector3.Dot(p - at[first], aside), s = side == 0 ? -1f : 1f;
            if (Mathf.Abs(d) < StormLordRules.ClawSpacing) p = L.Floor(p + aside * (s * StormLordRules.ClawSpacing - d));
            return p;
        }

        /// <summary>按住地面时整个头压过来；往回拽的时候身子跟着往后撤。</summary>
        private void Lean(float back)
        {
            Vector3 mid = StormBossActor.Flat((at[0] + at[1]) * 0.5f - L.Focus);
            Stay(aside * (Vector3.Dot(mid, aside) * 0.5f) + pull * (back - 1f) - Vector3.up * (0.9f - back * 0.3f), 0.16f);
            L.Look(L.PlayerAt + Vector3.up, 0.12f);
        }

        protected override void Dropped()
        {
            L.GlowPaw = -1;
            for (int side = 0; side < 2; side++) L.Body.ClawPlanted[side] = false;
        }

        protected override void Draw(float dt)
        {
            for (int side = 0; side < 2; side++)
            {
                if (slamAt[side] >= 0f) marks[side].Hide();
                else
                {
                    float land = side == first ? StormLordRules.ClawFirst : StormLordRules.ClawSecond, from = side == first ? 0f : StormLordRules.ClawFirst;
                    float k = Mathf.Clamp01((Age - from) / (land - from));
                    if (Age > from) marks[side].Show(at[side], StormLordRules.ClawRadius, k, Mathf.Clamp01(k * 5f));
                }
                if (slamAt[1 - first] >= 0f && pullAt < 0f)
                {
                    // 两只都按下了：往回拽的两条道先透出来
                    float k = Mathf.Clamp01((Age - StormLordRules.ClawSecond) / StormLordRules.ClawHold);
                    furrows[side].Show(1f, StormLordRules.ClawHalf, 0.75f * k, 0.8f * k, 0.95f * k, dt, k);
                }
                else if (pullAt >= 0f && !raked) furrows[side].Show(1f, StormLordRules.ClawHalf, 0.9f, 0.75f, 0.7f * (1f - front), dt);
                else if (raked) furrows[side].Fade(dt * 0.4f, split ? 0f : 2.6f);
                Spray(side);
            }
            split = raked;
            if (Landed && Since > 5f) Close(0.3f);
        }

        /// <summary>爪子犁过去，土往两边翻起来。</summary>
        private void Spray(int side)
        {
            float level = pullAt < 0f ? 0f : raked ? 1f - BossSignatureFx.Smooth(Since / 0.55f) : 1f;
            Vector3 from = at[side], to = L.Body.ClawAt[side];
            if (raked) to = L.Floor(from + pull * StormLordRules.ClawPullLong);
            for (int e = 0; e < 2; e++)
            {
                StormLordWall wall = spray[side * 2 + e];
                if (level <= 0f || StormBossActor.Flat(to - from).sqrMagnitude < 0.3f) { wall.Off(); continue; }
                Vector3 out_ = aside * (e == 0 ? StormLordRules.ClawHalf : -StormLordRules.ClawHalf);
                wall.Show(from + out_ * 0.7f, to + out_ * 0.7f, 1.9f, out_ * (raked ? 1.1f : 0.7f), level);
            }
        }
    }
}
