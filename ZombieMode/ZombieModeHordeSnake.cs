// ============================================================================
// ZombieModeHordeSnake.cs - 尸蛇：大块头当头，十几只丧尸一节接一节踩着蛇头走过的路蜿蜒；绕到主角侧后收圈、勒紧、松开再来
// ============================================================================
// 真身路线：每一节都是真丧尸，能单独打死、照常结算。打死圈上任意一节就开出缺口：
//   蛇在那一节断开，后半截够 4 节就由最前面那只当头另成一条（ZombieModeHordeRules.SplitSnake），不够就散成普通丧尸；
//   蛇头后面不足 4 节也散。打死蛇头整条散。所有链都散了算击溃。
// 运动（定稿 §4.3）：6 m/s 左右摆着走，先绕到主角侧后；离主角 8 米内开始缠：半径 4 秒内从 7 米收到 2 米（缓入缓出），
//   勒紧后 3 秒里主角还在圈内就每秒掉最大生命 25%、减速 40%；松开后蛇头往外甩出 2 秒（方向挑走得通的），再来一轮。
//   蛇头冲咬：前摇 0.6 秒，2.2 米内最大生命 40%，3.5 秒一次。
// 各节的站位：蛇头每走 0.25 米记一个点，第 i 节站在沿这串点往回 (i+1)×0.95 米处。
// 猎手召来的蛇：每勒紧一次，猎手从圈外扑进来（ZombieModeHordeRuntime.OnCoilClosed）。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeSnake : ZombieModeHordeFormation
    {
        private enum Mode { Approach, Coil, Hold, Recoil }

        private sealed class Chain
        {
            internal ZombieModeHordeMember Head;
            internal readonly List<ZombieModeHordeMember> Segments = new List<ZombieModeHordeMember>();
            internal readonly List<Vector3> Trail = new List<Vector3>();
            internal Mode Mode;
            internal float ModeAt;
            internal Vector3 CoilCenter;
            internal float CoilAngle;
            internal float Spin = 1f;
            internal float Side = 1f;
            internal float BiteAt;
            internal float NextBite;
            internal float NextSqueeze;
            internal float Wiggle;
            /// <summary>这次退开的方向（进退开时挑一次，零向量 = 还没挑）。</summary>
            internal Vector3 RecoilDir;
        }

        private const float TrailStep = 0.25f;
        private readonly List<Chain> chains = new List<Chain>();
        private int initialCount;

        internal ZombieModeHordeSnake(ZombieModeHordeRuntime runtime, Vector3 center, int planned, ZombieModeBossInstance boss)
            : base(runtime, ZombieModeHordeKind.Snake, center, planned, boss)
        {
        }

        internal override float Health01
        {
            get
            {
                if (initialCount <= 0) return 0f;
                int alive = 0;
                for (int i = 0; i < chains.Count; i++) alive += 1 + chains[i].Segments.Count;
                return Mathf.Clamp01(alive / (float)initialCount);
            }
        }

        protected override float FormedRadius { get { return 3.5f; } }

        protected override void OnFormed(float now)
        {
            CharacterMainControl player;
            Vector3 p;
            TryPlayer(out player, out p);
            Vector3 toPlayer = Flat(p - Center);
            if (toPlayer.sqrMagnitude < 0.01f) toPlayer = Vector3.forward;
            toPlayer.Normalize();

            // 离主角最近的那只当头，长成大块头；其余按离蛇头由近到远排成节。
            int headIndex = 0;
            float best = float.MaxValue;
            for (int i = 0; i < Members.Count; i++)
            {
                float d = FlatDistance(Members[i].Position, p);
                if (d < best) { best = d; headIndex = i; }
            }
            Chain chain = new Chain();
            chain.Head = Members[headIndex];
            Runtime.Host.HordePromoteBrute(chain.Head.Character, chain.Head.Marker);
            Vector3 headAt = chain.Head.Position;
            List<ZombieModeHordeMember> rest = new List<ZombieModeHordeMember>(Members);
            rest.RemoveAt(headIndex);
            rest.Sort((a, b) => FlatDistance(a.Position, headAt).CompareTo(FlatDistance(b.Position, headAt)));
            chain.Segments.AddRange(rest);
            // 起始路径：从蛇头往背向主角的方向拉一条直线，各节先排成一列。
            float length = (chain.Segments.Count + 2) * ZombieModeHordeTuning.SnakeSpacing;
            for (float d = 0f; d <= length; d += TrailStep) chain.Trail.Add(headAt - toPlayer * d);
            chain.Mode = Mode.Approach;
            chain.ModeAt = now;
            chain.Side = Random.value < 0.5f ? -1f : 1f;
            chain.Spin = Random.value < 0.5f ? -1f : 1f;
            chain.NextBite = now + 1.5f;
            chains.Add(chain);
            initialCount = Members.Count;
        }

        protected override void TickActive(float dt, float now)
        {
            if (now - FormedAt >= ZombieModeHordeTuning.SnakeLifetimeSeconds)
            {
                End(ZombieModeHordeEndReason.TimedOut, now);
                return;
            }
            for (int c = chains.Count - 1; c >= 0; c--)
            {
                Chain chain = chains[c];
                if (!Prune(chain, now))
                {
                    chains.RemoveAt(c);
                    continue;
                }
                TickChain(chain, dt, now);
            }
            if (chains.Count == 0) End(ZombieModeHordeEndReason.Defeated, now);
        }

        // ---------------- 断蛇 ----------------

        /// <summary>处理这一帧死掉的节与蛇头；整条散了返回 false。</summary>
        private bool Prune(Chain chain, float now)
        {
            if (!chain.Head.Alive)
            {
                ForgetMember(chain.Head);
                for (int i = 0; i < chain.Segments.Count; i++) ReleaseMember(chain.Segments[i], 0f);
                chain.Segments.Clear();
                ZombieModeHordeFx.Scattered(chain.Trail.Count > 0 ? chain.Trail[0] : Center, 2.5f);
                return false;
            }
            for (int k = 0; k < chain.Segments.Count; k++)
            {
                if (chain.Segments[k].Alive) continue;
                int front, rear;
                bool tail = ZombieModeHordeRules.SplitSnake(chain.Segments.Count, k, out front, out rear);
                ZombieModeHordeMember dead = chain.Segments[k];
                ForgetMember(dead);
                List<ZombieModeHordeMember> rearMembers = chain.Segments.GetRange(k + 1, rear);
                chain.Segments.RemoveRange(k, chain.Segments.Count - k);
                if (tail)
                {
                    Chain split = new Chain();
                    split.Head = rearMembers[0];
                    rearMembers.RemoveAt(0);
                    split.Segments.AddRange(rearMembers);
                    split.Trail.AddRange(TrailFrom(chain, (k + 1) * ZombieModeHordeTuning.SnakeSpacing));
                    split.Mode = Mode.Recoil;
                    split.ModeAt = now;
                    split.Side = -chain.Side;
                    split.Spin = -chain.Spin;
                    split.NextBite = now + 2f;
                    chains.Add(split);
                }
                else
                {
                    for (int i = 0; i < rearMembers.Count; i++) ReleaseMember(rearMembers[i], 0f);
                }
                ZombieModeHordeFx.Hit(BestiaryHitTier.Medium, chain.Head.Position);
                k--;
            }
            if (!ZombieModeHordeRules.SnakeStillAlive(chain.Segments.Count))
            {
                ReleaseMember(chain.Head, 0f);
                for (int i = 0; i < chain.Segments.Count; i++) ReleaseMember(chain.Segments[i], 0f);
                chain.Segments.Clear();
                return false;
            }
            return true;
        }

        /// <summary>从 chain 的路径上 fromDistance 米处往后截出一段（给断下来的后半截当路）。</summary>
        private static List<Vector3> TrailFrom(Chain chain, float fromDistance)
        {
            List<Vector3> result = new List<Vector3>();
            float walked = 0f;
            Vector3 prev = chain.Head.Position;
            for (int i = 0; i < chain.Trail.Count; i++)
            {
                Vector3 point = chain.Trail[i];
                walked += FlatDistance(prev, point);
                prev = point;
                if (walked >= fromDistance) result.Add(point);
            }
            if (result.Count == 0) result.Add(prev);
            return result;
        }

        // ---------------- 每条链 ----------------

        private void TickChain(Chain chain, float dt, float now)
        {
            CharacterMainControl player;
            Vector3 p;
            bool hasPlayer = TryPlayer(out player, out p);
            ZombieModeHordeMember head = chain.Head;
            Vector3 h = head.Position;
            chain.Wiggle += dt;

            if (chain.BiteAt > 0f)
            {
                head.Hold(hasPlayer ? p - h : Vector3.zero);
                if (now >= chain.BiteAt)
                {
                    chain.BiteAt = 0f;
                    chain.NextBite = now + ZombieModeHordeTuning.BiteCooldownSeconds;
                    if (hasPlayer && FlatDistance(h, p) <= ZombieModeHordeTuning.BiteReach)
                    {
                        Runtime.HitPlayer(head.Character, h, ZombieModeHordeTuning.BiteFraction, 1.5f, 0f, 0f, BestiaryHitTier.Heavy);
                    }
                }
            }
            else if (hasPlayer && now >= chain.NextBite && FlatDistance(h, p) <= ZombieModeHordeTuning.BiteReach + 0.6f)
            {
                chain.BiteAt = now + ZombieModeHordeTuning.BiteWindupSeconds;
                ZombieModeHordeFx.Hit(BestiaryHitTier.Light, h);
                head.Hold(p - h);
            }
            else if (hasPlayer)
            {
                MoveHead(chain, p, dt, now);
            }
            else
            {
                head.Hold(Vector3.zero);
            }

            RecordTrail(chain);
            FollowTrail(chain, dt);
        }

        private void MoveHead(Chain chain, Vector3 p, float dt, float now)
        {
            ZombieModeHordeMember head = chain.Head;
            Vector3 h = head.Position;
            float speed = ZombieModeHordeTuning.SnakeSpeed;
            switch (chain.Mode)
            {
                case Mode.Approach:
                {
                    // 绕到主角侧后：主角朝向的后方偏一侧 4 米。
                    Vector3 face = PlayerForward(p);
                    Vector3 side = Vector3.Cross(Vector3.up, face) * chain.Side;
                    Vector3 flank = p - face * 4f + side * 4f;
                    Vector3 dir = Flat(flank - h);
                    if (dir.sqrMagnitude < 0.01f) dir = Flat(p - h);
                    dir = Quaternion.Euler(0f, Mathf.Sin(chain.Wiggle * 4f) * 28f, 0f) * dir.normalized;
                    head.DriveTo(h + dir * 2f, speed, dt, dir);
                    if (FlatDistance(h, p) <= ZombieModeHordeTuning.CoilStartDistance)
                    {
                        chain.Mode = Mode.Coil;
                        chain.ModeAt = now;
                        chain.CoilCenter = p;
                        Vector3 rel = Flat(h - p);
                        chain.CoilAngle = Mathf.Atan2(rel.z, rel.x);
                    }
                    break;
                }
                case Mode.Coil:
                case Mode.Hold:
                {
                    float coilSeconds = now - chain.ModeAt;
                    if (chain.Mode == Mode.Hold) coilSeconds = ZombieModeHordeTuning.CoilShrinkSeconds;
                    float radius = ZombieModeHordeRules.CoilRadius(coilSeconds);
                    // 圈心慢慢跟着主角（2.5 m/s），跑得快的主角在圈没合拢前还逃得掉。
                    chain.CoilCenter = Vector3.MoveTowards(chain.CoilCenter, p, 2.5f * dt);
                    chain.CoilAngle += chain.Spin * speed * 1.2f / Mathf.Max(1.5f, radius) * dt;
                    Vector3 target = chain.CoilCenter + new Vector3(Mathf.Cos(chain.CoilAngle), 0f, Mathf.Sin(chain.CoilAngle)) * radius;
                    Vector3 tangent = new Vector3(-Mathf.Sin(chain.CoilAngle), 0f, Mathf.Cos(chain.CoilAngle)) * chain.Spin;
                    head.DriveTo(target, speed * 1.4f, dt, tangent);
                    if (chain.Mode == Mode.Coil && now - chain.ModeAt >= ZombieModeHordeTuning.CoilShrinkSeconds)
                    {
                        chain.Mode = Mode.Hold;
                        chain.ModeAt = now;
                        chain.NextSqueeze = now;
                        ZombieModeHordeFx.Shake(BestiaryHitTier.Medium, chain.CoilCenter, Vector3.down);
                        Runtime.OnCoilClosed(this, chain.CoilCenter, radius);
                    }
                    if (chain.Mode == Mode.Hold)
                    {
                        if (now >= chain.NextSqueeze && FlatDistance(p, chain.CoilCenter) <= radius + 0.9f)
                        {
                            chain.NextSqueeze = now + 0.5f;
                            Runtime.HitPlayer(head.Character, chain.CoilCenter, ZombieModeHordeTuning.SqueezeFractionPerSecond * 0.5f,
                                0f, 0.6f, ZombieModeHordeTuning.SqueezeSlowPercent, BestiaryHitTier.Light);
                        }
                        if (now - chain.ModeAt >= ZombieModeHordeTuning.CoilHoldSeconds)
                        {
                            chain.Mode = Mode.Recoil;
                            chain.ModeAt = now;
                        }
                    }
                    break;
                }
                case Mode.Recoil:
                {
                    // 退开的方向进来时挑一次，挑走得通的（实测固定「背离主角偏 50°」时朝地图边墙退，顶着墙 2 秒原地不动，
                    // 第二圈只好从 3 米处硬拉到 7 米的圈上，蛇身被扯散）。
                    if (chain.RecoilDir.sqrMagnitude < 0.01f) chain.RecoilDir = PickRecoilDir(h, p, chain.Side);
                    head.DriveTo(h + chain.RecoilDir * 2f, speed, dt, chain.RecoilDir);
                    if (now - chain.ModeAt >= 2f)
                    {
                        chain.Mode = Mode.Approach;
                        chain.ModeAt = now;
                        chain.Side = -chain.Side;
                        chain.RecoilDir = Vector3.zero;
                    }
                    break;
                }
            }
        }

        private static readonly float[] RecoilYaws = { 50f, -50f, 100f, -100f, 0f, 150f, -150f };

        /// <summary>从「背离主角偏 50°」起依次试，取第一个 6 米内踩得到、中间不隔墙和矮墙的方向；都不行就按原方向。</summary>
        private static Vector3 PickRecoilDir(Vector3 h, Vector3 p, float side)
        {
            Vector3 away = Flat(h - p);
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            away.Normalize();
            for (int i = 0; i < RecoilYaws.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, RecoilYaws[i] * side, 0f) * away;
                Vector3 end;
                if (!SpawnPositionHelper.TryResolveReachableFrom(h + dir * 6f, h, 1.5f, 0f, out end)) continue;
                if (FlatDistance(end, h) < 4f || !ZombieModeHordeRuntime.ClearLine(h, end)) continue;
                return dir;
            }
            return Quaternion.Euler(0f, 50f * side, 0f) * away;
        }

        private static Vector3 PlayerForward(Vector3 p)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 f = player != null ? Flat(player.transform.forward) : Vector3.forward;
            return f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        }

        private static void RecordTrail(Chain chain)
        {
            Vector3 h = chain.Head.Position;
            if (chain.Trail.Count == 0 || FlatDistance(chain.Trail[0], h) >= TrailStep)
            {
                chain.Trail.Insert(0, h);
            }
            int keep = Mathf.CeilToInt((chain.Segments.Count + 3) * ZombieModeHordeTuning.SnakeSpacing / TrailStep) + 8;
            if (chain.Trail.Count > keep) chain.Trail.RemoveRange(keep, chain.Trail.Count - keep);
        }

        /// <summary>一趟走完路径，依次给出第 i 节在 (i+1)×间距处的站位。</summary>
        private static void FollowTrail(Chain chain, float dt)
        {
            float spacing = ZombieModeHordeTuning.SnakeSpacing;
            Vector3 prev = chain.Head.Position;
            float walked = 0f;
            int t = 0;
            Vector3 ahead = chain.Head.Position;
            for (int i = 0; i < chain.Segments.Count; i++)
            {
                float want = (i + 1) * spacing;
                Vector3 target = prev;
                while (t < chain.Trail.Count)
                {
                    Vector3 point = chain.Trail[t];
                    float step = FlatDistance(prev, point);
                    if (walked + step >= want)
                    {
                        float k = step > 1e-4f ? (want - walked) / step : 0f;
                        target = Vector3.Lerp(prev, point, k);
                        // 停在这一段中间：下一节从这里接着走。
                        walked = want;
                        prev = target;
                        break;
                    }
                    walked += step;
                    prev = point;
                    target = point;
                    t++;
                }
                ZombieModeHordeMember m = chain.Segments[i];
                float lag = FlatDistance(m.Position, target);
                float speed = Mathf.Clamp(lag * 4f, ZombieModeHordeTuning.SnakeSpeed * 0.5f, ZombieModeHordeTuning.SnakeSpeed * 1.6f);
                m.DriveTo(target, speed, dt, ahead - m.Position);
                ahead = m.Position;
            }
        }

        // ---------------- 名单同步 ----------------

        private void ReleaseMember(ZombieModeHordeMember m, float stun)
        {
            Members.Remove(m);
            Runtime.Release(m, stun);
        }

        private void ForgetMember(ZombieModeHordeMember m)
        {
            Members.Remove(m);
            Runtime.Forget(m);
        }

        protected override void OnEnd(ZombieModeHordeEndReason reason, float now)
        {
            chains.Clear();
        }

        protected override void OnAbort()
        {
            chains.Clear();
        }
    }
}
