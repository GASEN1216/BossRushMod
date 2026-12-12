// ============================================================================
// ZombieModeHordeFormation.cs - 四种尸团共用的一段：集结、打断、成型、散架
// ============================================================================
// 集结（定稿 §3）：集结点由 ZombieModeHordeRuntime 选好（玩家 10–13 米外、可达、不在安全区里），成员一半就近抽、一半在外围新刷；
//   丧尸被接管后以 6.5 m/s 涌向集结点，地上墨涡收拢、隔一会儿一团尘一下轻震；1.5 秒预警 + 3 秒成型。
//   成型期间打死规模的三分之一（ZombieModeHordeRules.InterruptKillTarget）就当场打散：成员摔倒 1 秒后起身各自追，给打断奖励。
//   到点后到场的不足 6 只不成团，人放回去各追各的（不给奖）。
// 成型后交给各形态（TickActive）；结束一律走 End：形态先收尾（吐回真丧尸、拆假体），剩下接管着的真身全部放回官方 AI。
// 尸堆在集结期预合成（复审 2026-12-10-013）：姿势库攒满或离成型只剩 1.5 秒时，按形态给的身体清单分好组，
//   之后每帧合到 2 毫秒为止；成型时 TakeMass 直接挂上，没合完的当场补完，形态没给清单的照旧当场合成。
// 时间都是本模式的运行时钟（暂停时整局不 Tick，尸团跟着停）。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal abstract class ZombieModeHordeFormation
    {
        protected readonly ZombieModeHordeRuntime Runtime;
        internal readonly ZombieModeHordeKind Kind;
        internal readonly int Planned;
        internal readonly ZombieModeBossInstance Boss;
        internal Vector3 Center;
        internal ZombieModeHordePhase Phase { get; private set; }
        internal ZombieModeHordeEndReason EndReason { get; private set; }
        internal int PendingSpawns;
        internal int GatherDeaths { get; private set; }
        internal readonly int InterruptTarget;

        /// <summary>接管着的真身。集结期全体在这里；成型后真身形态（蛇、墙）继续用，假体形态（球、山）把到场的收走、其余放回。</summary>
        protected readonly List<ZombieModeHordeMember> Members = new List<ZombieModeHordeMember>();
        protected float StartedAt;
        protected float FormedAt;
        private ZombieModeHordeVortex vortex;
        /// <summary>集结时从赶来的丧尸身上烘的姿势（巨型尸堆的料）；成型合成完就拆。</summary>
        protected readonly ZombieModeHordePalette Palette = new ZombieModeHordePalette();
        private int captureCursor;
        private float nextCapture;
        /// <summary>集结期预合成的尸堆（按形态的序号）；成型时 TakeMass 取走，剩下的连同挂架拆掉。</summary>
        private List<ZombieModeHordeMass> prebuilt;
        private GameObject prebuildHolder;
        private int prebuildCursor;
        private bool prebuildPlanned;

        protected ZombieModeHordeFormation(ZombieModeHordeRuntime runtime, ZombieModeHordeKind kind, Vector3 center, int planned, ZombieModeBossInstance boss)
        {
            Runtime = runtime;
            Kind = kind;
            Center = center;
            Planned = Mathf.Max(ZombieModeHordeTuning.MinimumMembers, planned);
            Boss = boss;
            InterruptTarget = ZombieModeHordeRules.InterruptKillTarget(Planned);
        }

        internal bool Gathering { get { return Phase == ZombieModeHordePhase.Gathering; } }
        internal bool Active { get { return Phase == ZombieModeHordePhase.Active; } }
        internal bool WantsMembers { get { return Gathering && Members.Count + PendingSpawns < Planned; } }
        internal int MemberCount { get { return Members.Count; } }

        /// <summary>HUD 血条：0..1（集结期不显示）。</summary>
        internal abstract float Health01 { get; }

        /// <summary>名牌的本地化键。</summary>
        internal string NameKey { get { return "BossRush_ZombieMode_Horde_Name_" + Kind; } }

        internal void Begin(float now)
        {
            StartedAt = now;
            Phase = ZombieModeHordePhase.Gathering;
            vortex = new ZombieModeHordeVortex(Center, ZombieModeHordeTuning.GatherArriveRadius * 1.6f);
            Runtime.Track(vortex.Root);
        }

        internal void Adopt(ZombieModeHordeMember member)
        {
            if (member == null || !Gathering) return;
            member.Slot = Members.Count;
            member.Arrived = false;
            Members.Add(member);
        }

        internal void Tick(float dt, float now)
        {
            if (Phase == ZombieModeHordePhase.Gathering) TickGathering(dt, now);
            else if (Phase == ZombieModeHordePhase.Active) TickActive(dt, now);
        }

        private void TickGathering(float dt, float now)
        {
            float total = ZombieModeHordeTuning.WarnSeconds + ZombieModeHordeTuning.GatherSeconds;
            float elapsed = now - StartedAt;
            if (vortex != null) vortex.Tick(elapsed / total, dt, now);

            int arrived = 0;
            for (int i = Members.Count - 1; i >= 0; i--)
            {
                ZombieModeHordeMember m = Members[i];
                if (!m.Alive)
                {
                    if (m.Marker != null && m.Marker.DeathSettled) GatherDeaths++;
                    Runtime.Forget(m);
                    Members.RemoveAt(i);
                    continue;
                }
                Vector3 slot = GatherSlot(i);
                Vector3 face = Center - m.Position;
                m.DriveTo(slot, Mathf.Max(ZombieModeHordeTuning.GatherSpeed, m.RunSpeed), dt, face);
                Vector3 d = m.Position - Center;
                d.y = 0f;
                m.Arrived = d.sqrMagnitude <= ZombieModeHordeTuning.GatherArriveRadius * ZombieModeHordeTuning.GatherArriveRadius;
                if (m.Arrived) { arrived++; continue; }
                // 顶住了（0.6 秒没往前挪 0.25 米）：不硬推，放回去自己追。
                float dist = d.magnitude;
                if (m.ProgressAt <= 0f)
                {
                    m.ProgressAt = now;
                    m.ProgressDistance = dist;
                }
                else if (now - m.ProgressAt >= 0.6f)
                {
                    if (m.ProgressDistance - dist < 0.25f)
                    {
                        Runtime.Release(m, 0f);
                        Members.RemoveAt(i);
                        continue;
                    }
                    m.ProgressAt = now;
                    m.ProgressDistance = dist;
                }
            }

            // 跑起来的姿势最像一团乱尸：集结半秒后开始烘，每 0.12 秒一只，轮着来；开始预合成后姿势库就定了，不再烘。
            if (!prebuildPlanned && !Palette.Full && Members.Count > 0 && elapsed >= 0.5f && now >= nextCapture)
            {
                nextCapture = now + 0.12f;
                captureCursor = (captureCursor + 1) % Members.Count;
                Palette.Capture(Members[captureCursor].Character);
            }
            // 姿势攒满（或离成型只剩 PrebuildLeadSeconds）就开始预合成尸堆，之后每帧合一点。
            if (!prebuildPlanned)
            {
                if (Members.Count > 0 && (Palette.Full || elapsed >= total - PrebuildLeadSeconds)) PlanPrebuild();
            }
            else if (prebuilt != null) StepPrebuild();

            if (GatherDeaths >= InterruptTarget)
            {
                ZombieModeHordeFx.Scattered(Center, ZombieModeHordeTuning.GatherArriveRadius * 1.5f);
                End(ZombieModeHordeEndReason.Interrupted, now);
                return;
            }
            if (elapsed < total) return;
            if (!ZombieModeHordeRules.EnoughToForm(arrived))
            {
                End(ZombieModeHordeEndReason.Aborted, now);
                return;
            }

            // 没赶到的不等：放回去接着追。
            for (int i = Members.Count - 1; i >= 0; i--)
            {
                if (Members[i].Arrived) continue;
                Runtime.Release(Members[i], 0f);
                Members.RemoveAt(i);
            }
            for (int i = 0; i < Members.Count; i++) Members[i].Slot = i;
            if (vortex != null) vortex.Retire(0.8f);
            vortex = null;
            Phase = ZombieModeHordePhase.Active;
            FormedAt = now;
            for (int i = 0; i < Members.Count && Palette.Count < 3; i++) Palette.Capture(Members[i].Character);
            OnFormed(now);
            // 巨型形态在 OnFormed 里把中心往后挪了（BackOff）：落定的尘浪要落在挪过之后的位置（复审 2026-12-10-014）。
            ZombieModeHordeFx.Formed(Center, FormedRadius);
            ReleasePrebuild();
            Palette.Dispose();
            Runtime.OnFormed(this);
        }

        // ---------------- 集结期预合成尸堆 ----------------

        /// <summary>离成型还剩这么久就开始预合成，不再等姿势库攒满。</summary>
        private const float PrebuildLeadSeconds = 1.5f;
        /// <summary>每帧预合成最多用这么久（至少合一组）。</summary>
        private const double PrebuildBudgetSeconds = 0.002;

        /// <summary>集结期预合成几堆；成型时用不完的拆掉，不够的当场合成。默认 0：不预合成。</summary>
        protected virtual int PlannedMasses { get { return 0; } }

        /// <summary>第 index 堆的身体清单（预合成与当场合成共用）。</summary>
        protected virtual List<ZombieModeHordeBody> MassBodies(int index, System.Random rng) { return null; }

        private void PlanPrebuild()
        {
            prebuildPlanned = true;
            for (int i = 0; i < Members.Count && Palette.Count < 3; i++) Palette.Capture(Members[i].Character);
            int count = PlannedMasses;
            if (Palette.Count == 0 || count <= 0) return;
            prebuildHolder = new GameObject("ZombieMode_HordePrebuild");
            prebuildHolder.SetActive(false);
            Runtime.Track(prebuildHolder);
            System.Random rng = new System.Random(Random.Range(1, int.MaxValue));
            prebuilt = new List<ZombieModeHordeMass>(count);
            for (int i = 0; i < count; i++) prebuilt.Add(ZombieModeHordeMass.Begin(prebuildHolder.transform, "Mass", Palette, MassBodies(i, rng)));
        }

        private void StepPrebuild()
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            long budget = (long)(System.Diagnostics.Stopwatch.Frequency * PrebuildBudgetSeconds);
            while (prebuildCursor < prebuilt.Count)
            {
                ZombieModeHordeMass mass = prebuilt[prebuildCursor];
                if (mass != null && !mass.Step(started, budget)) return;
                prebuildCursor++;
                if (System.Diagnostics.Stopwatch.GetTimestamp() - started >= budget) return;
            }
        }

        /// <summary>成型时取第 index 堆挂到 parent 下：预合成好的直接挂（没合完的当场补完），没有的当场合成。</summary>
        protected ZombieModeHordeMass TakeMass(int index, Transform parent, string name)
        {
            ZombieModeHordeMass mass = prebuilt != null && index >= 0 && index < prebuilt.Count ? prebuilt[index] : null;
            if (mass == null)
                return ZombieModeHordeMass.Build(parent, name, Palette, MassBodies(index, new System.Random(Random.Range(1, int.MaxValue))));
            prebuilt[index] = null;
            return mass.Finish() ? mass.Attach(parent, name) : null;
        }

        /// <summary>没被取走的预合成尸堆连同挂架一起拆（成型之后、散掉、整局清理）。</summary>
        private void ReleasePrebuild()
        {
            if (prebuilt != null)
            {
                for (int i = 0; i < prebuilt.Count; i++) if (prebuilt[i] != null) prebuilt[i].Destroy();
                prebuilt = null;
            }
            if (prebuildHolder != null) UnityEngine.Object.Destroy(prebuildHolder);
            prebuildHolder = null;
        }

        /// <summary>巨型形态成型时把中心往背离主角的方向挪 meters 米（落点要踩得到、中间不隔墙；不行就原地）。</summary>
        protected void BackOff(float meters)
        {
            CharacterMainControl player;
            Vector3 p;
            if (meters <= 0f || !TryPlayer(out player, out p)) return;
            Vector3 away = Flat(Center - p);
            if (away.sqrMagnitude < 0.01f) return;
            Vector3 resolved;
            if (!SpawnPositionHelper.TryResolveReachableFrom(Center + away.normalized * meters, Center, 2f, 0f, out resolved)) return;
            if (Mathf.Abs(resolved.y - Center.y) > 1.5f || !ZombieModeHordeRuntime.ClearLine(Center, resolved)) return;
            Center = resolved;
        }

        /// <summary>集结时第 i 只的站位：围着集结点的葵花籽盘，免得全挤到一个点上互相顶。</summary>
        private Vector3 GatherSlot(int i)
        {
            float r = 0.55f * Mathf.Sqrt(i + 0.5f);
            float a = i * 2.39996f;
            return Center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        }

        /// <summary>成型落定那一下的半径（骨头翻地、尘浪）。</summary>
        protected virtual float FormedRadius { get { return 3f; } }

        protected abstract void OnFormed(float now);

        protected abstract void TickActive(float dt, float now);

        /// <summary>形态自己的收尾（吐丧尸、拆假体、放回真身）。End 之后基类再把 Members 里剩下的全放回。</summary>
        protected abstract void OnEnd(ZombieModeHordeEndReason reason, float now);

        internal void End(ZombieModeHordeEndReason reason, float now)
        {
            if (Phase == ZombieModeHordePhase.Ended) return;
            ZombieModeHordePhase was = Phase;
            Phase = ZombieModeHordePhase.Ended;
            EndReason = reason;
            if (vortex != null) vortex.Retire(0.6f);
            vortex = null;
            if (was == ZombieModeHordePhase.Active)
            {
                try { OnEnd(reason, now); }
                catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团收尾失败: " + e.Message); }
            }
            float stun = reason == ZombieModeHordeEndReason.Interrupted ? 1f : 0f;
            for (int i = Members.Count - 1; i >= 0; i--) Runtime.Release(Members[i], stun);
            Members.Clear();
            ReleasePrebuild();
            Palette.Dispose();
            Runtime.OnEnded(this, was, reason, now);
        }

        /// <summary>整局清理：不吐丧尸、不给奖，假体直接拆。</summary>
        internal void Abort()
        {
            if (Phase == ZombieModeHordePhase.Ended) return;
            Phase = ZombieModeHordePhase.Ended;
            EndReason = ZombieModeHordeEndReason.Aborted;
            if (vortex != null) vortex.Retire(0.3f);
            vortex = null;
            try { OnAbort(); }
            catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团清理失败: " + e.Message); }
            for (int i = Members.Count - 1; i >= 0; i--) Runtime.Release(Members[i], 0f);
            Members.Clear();
            ReleasePrebuild();
            Palette.Dispose();
        }

        /// <summary>整局清理时形态拆自己的东西（默认无）。</summary>
        protected virtual void OnAbort() { }

        /// <summary>某只丧尸挨了一下（丧尸模式的全局受击回调转来）：尸蛇拿它给外壳转伤去重，其余形态不用。</summary>
        internal virtual void NoteMemberHurt(CharacterMainControl victim, DamageInfo info) { }

        // ---------------- 给形态用的小工具 ----------------

        protected static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        protected static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>主角位置（取不到时返回 false）。</summary>
        protected static bool TryPlayer(out CharacterMainControl player, out Vector3 position)
        {
            player = CharacterMainControl.Main;
            position = player != null ? player.transform.position : Vector3.zero;
            return player != null && player.Health != null && player.Health.CurrentHealth > 0f;
        }

        /// <summary>从 from 朝 dir 的水平方向转到 to，每秒最多转 degreesPerSecond 度。</summary>
        protected static Vector3 TurnToward(Vector3 from, Vector3 to, float degreesPerSecond, float dt)
        {
            from = Flat(from);
            to = Flat(to);
            if (to.sqrMagnitude < 1e-4f) return from.sqrMagnitude > 1e-4f ? from.normalized : Vector3.forward;
            if (from.sqrMagnitude < 1e-4f) return to.normalized;
            return Vector3.RotateTowards(from.normalized, to.normalized, degreesPerSecond * Mathf.Deg2Rad * dt, 0f).normalized;
        }
    }
}
