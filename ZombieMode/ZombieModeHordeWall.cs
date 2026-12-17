// ============================================================================
// ZombieModeHordeWall.cs - 尸墙：前排举盾平推，后排跟着；盾挡正面子弹，爆炸三倍伤盾，破一块后排从缺口涌出
// ============================================================================
// 真身路线：举盾者与后排都是真丧尸（受击、死亡结算、掉落照旧），由这里每帧摆位（ZombieModeHordeMember.DriveTo）。
// 盾：丧尸 Boss 低模部件里的木板（ZombieModeBossGear「ward_plank」）挂在举盾者胸前，随角色显隐（CharacterSubVisuals）；
//   受击面是盾前一块 DamageReceiver 层的板（ZombieModeHordeHitShell.Box），正面打来的子弹先打在盾上，侧面与背后没有盾。
//   盾的耐久 = 举盾者最大生命 × 1.6；爆炸对盾 ×3。盾碎了举盾者放回成普通丧尸，缺口两侧最近的两只后排一拥而出。
// 运动：墙心以 2.2 m/s 朝主角平推，正面始终朝主角、每秒最多转 35°；举盾者追不上站位（卡墙角）时墙心停下等。
// 盾击：主角贴到盾前 1.4 米内，最大生命 30% + 击退 4 米（全墙共用 1.6 秒冷却）。
// 盾卫 Boss 召来的墙：盾卫被接管在墙后 2.5 米处跟着走，墙不破就吃不到正面伤害（子弹被盾挡下）。
// 巨型（owner 2026-12-08，占屏八成）：举盾者 ×1.8、间距 2.1 米、木板 ×2.9，每个盾后一垛 4.6 米高的烘焙尸浪（ZombieModeHordeMass），
//   整面墙 8 人约 17 米、腐化大时 10 人约 21 米宽。每块盾带一块 Default 层挡体（人从盾缝钻不过去，子弹照样打盾），墙自己的人忽略它。
//   破一块盾，那一垛尸浪在尘浪里塌掉。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeWall : ZombieModeHordeFormation
    {
        private sealed class Shield
        {
            internal ZombieModeHordeMember Bearer;
            internal GameObject Root;
            internal ZombieModeHordeHitShell Shell;
            internal float Max;
            internal float Left;
            internal bool Broken;
            /// <summary>从什么时候开始离站位太远（-1 表示跟得上）。</summary>
            internal float StuckSince = -1f;
            internal Transform Anchor;
            internal ZombieModeHordeMass Heap;
            internal Collider Blocker;
        }

        private readonly List<Shield> shields = new List<Shield>();
        private readonly List<ZombieModeHordeMember> followers = new List<ZombieModeHordeMember>();
        private ZombieModeHordeMember guard;
        private GameObject root;
        private Vector3 forward = Vector3.forward;
        private float shieldTotal;
        private float nextBash;
        private int bearerSlots;

        internal ZombieModeHordeWall(ZombieModeHordeRuntime runtime, Vector3 center, int planned, ZombieModeBossInstance boss)
            : base(runtime, ZombieModeHordeKind.Wall, center, planned, boss)
        {
        }

        internal override float Health01
        {
            get
            {
                if (shieldTotal <= 0f) return 0f;
                float left = 0f;
                for (int i = 0; i < shields.Count; i++) if (!shields[i].Broken) left += Mathf.Max(0f, shields[i].Left);
                return Mathf.Clamp01(left / shieldTotal);
            }
        }

        protected override float FormedRadius { get { return 4f; } }

        /// <summary>每个举盾者身后一垛：按集结时的规模预备（成型时到得少就拆掉多的）。</summary>
        protected override int PlannedMasses
        {
            get { return Mathf.Min(Planned, ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Wall, Runtime.Host.HordeCorruption)); }
        }

        protected override List<ZombieModeHordeBody> MassBodies(int index, System.Random rng)
        {
            List<ZombieModeHordeBody> bodies = new List<ZombieModeHordeBody>();
            ZombieModeHordeShapes.Heap(bodies, ZombieModeHordeTuning.WallHeapBodies, ZombieModeHordeTuning.WallSpacing * 1.3f,
                ZombieModeHordeTuning.WallHeapDepth, ZombieModeHordeTuning.WallHeapHeight, rng);
            return bodies;
        }

        protected override void OnFormed(float now)
        {
            CharacterMainControl player;
            Vector3 p;
            TryPlayer(out player, out p);
            forward = Flat(p - Center);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            // 离主角最近的一排举盾，其余跟在后面。
            root = new GameObject("ZombieMode_HordeWall");
            Runtime.Track(root);
            Members.Sort((a, b) => Vector3.Dot(b.Position - Center, forward).CompareTo(Vector3.Dot(a.Position - Center, forward)));
            int wanted = Mathf.Min(Members.Count, ZombieModeHordeRules.MemberCount(ZombieModeHordeKind.Wall, Runtime.Host.HordeCorruption));
            bearerSlots = Mathf.Max(1, wanted);
            for (int i = 0; i < Members.Count; i++)
            {
                ZombieModeHordeMember m = Members[i];
                if (i < wanted) RaiseShield(m, i);
                else followers.Add(m);
            }

            if (Boss != null && Boss.Kind == ZombieModeBossKind.Shielder && Boss.Character != null && Boss.Marker != null)
            {
                guard = Runtime.Claim(Boss.Character, Boss.Marker);
            }
            // 盾缝的挡体只挡外人：墙上的人（举盾的、后排、护盾统御）全部忽略。
            for (int i = 0; i < shields.Count; i++)
            {
                Collider blocker = shields[i].Blocker;
                if (blocker == null) continue;
                for (int k = 0; k < Members.Count; k++) ZombieModeHordeBlocker.Ignore(blocker, Members[k].Character);
                if (guard != null) ZombieModeHordeBlocker.Ignore(blocker, guard.Character);
            }
            FollowHeaps();
        }

        /// <summary>每垛尸浪跟着它的举盾者走，朝向跟整面墙。</summary>
        private void FollowHeaps()
        {
            Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);
            for (int i = 0; i < shields.Count; i++)
            {
                Shield s = shields[i];
                if (s.Broken || s.Anchor == null || !s.Bearer.Alive) continue;
                s.Anchor.position = s.Bearer.Position;
                s.Anchor.rotation = facing;
            }
        }

        private void RaiseShield(ZombieModeHordeMember bearer, int index)
        {
            Shield shield = new Shield { Bearer = bearer };
            bearer.Slot = index;
            float health = bearer.Character != null && bearer.Character.Health != null ? bearer.Character.Health.MaxHealth : 100f;
            shield.Max = Mathf.Max(30f, health * ZombieModeHordeTuning.WallShieldHealthPerBearerFraction);
            shield.Left = shield.Max;
            shieldTotal += shield.Max;
            try
            {
                Runtime.Host.HordeScaleModel(bearer.Character, bearer.Marker, ZombieModeHordeTuning.WallBearerScale);
                shield.Root = new GameObject("ZombieMode_HordeShield");
                shield.Root.transform.SetParent(bearer.Character.transform, false);
                shield.Root.transform.localPosition = new Vector3(0f, 0f, 1.05f);
                shield.Root.transform.localRotation = Quaternion.identity;
                try
                {
                    GameObject plank = ZombieModeBossGear.Copy("ward_plank", shield.Root.transform);
                    plank.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                    plank.transform.localRotation = Quaternion.Euler(-6f, 0f, 0f);
                    plank.transform.localScale = Vector3.one * 2.9f;
                    ZombieModeBossGear.Bind(plank, bearer.Character);
                }
                catch (System.Exception e)
                {
                    // 模型借不到：盾照样挡（受击面在），只是看不见木板。
                    ModBehaviour.DevLog("[ZombieMode] 尸墙木板模型失败: " + e.Message);
                }
                Shield captured = shield;
                shield.Shell = ZombieModeHordeHitShell.Box(shield.Root.transform, "Hit", new Vector3(2.2f, 3.4f, 0.5f), new Vector3(0f, 1.7f, 0.1f),
                    (damage, info) => HurtShield(captured, damage, info));
                shield.Blocker = ZombieModeHordeBlocker.Box(shield.Root.transform, "Blocker", new Vector3(2f, 3f, 0.5f), new Vector3(0f, 1.5f, -0.2f));
                GameObject anchor = new GameObject("Heap");
                anchor.transform.SetParent(root.transform, false);
                shield.Anchor = anchor.transform;
                shield.Heap = TakeMass(index, shield.Anchor, "Mass");
                if (shield.Shell != null)
                {
                    // 别让盾挡住举盾者自己和身后的队友。
                    Collider own = bearer.Character.GetComponent<Collider>();
                    Collider hit = shield.Shell.Root.GetComponent<Collider>();
                    if (own != null && hit != null) Physics.IgnoreCollision(own, hit, true);
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸墙举盾失败: " + e.Message);
            }
            shields.Add(shield);
        }

        private void HurtShield(Shield shield, float damage, DamageInfo info)
        {
            if (shield.Broken || !Active) return;
            float dealt = info.isExplosion ? damage * ZombieModeHordeTuning.WallExplosionMultiplier : damage;
            shield.Left -= dealt;
            if (shield.Left <= 0f) BreakShield(shield, true);
        }

        private void BreakShield(Shield shield, bool byPlayer)
        {
            if (shield.Broken) return;
            shield.Broken = true;
            shield.Left = 0f;
            Vector3 at = shield.Root != null ? shield.Root.transform.position : shield.Bearer.Position;
            if (shield.Shell != null) shield.Shell.Dispose();
            shield.Shell = null;
            if (shield.Root != null) Object.Destroy(shield.Root);
            shield.Root = null;
            shield.Blocker = null;
            DropHeap(shield);
            ZombieModeHordeFx.ShieldBroken(at + Vector3.up * 1.6f);
            if (!byPlayer) return;
            // 举盾者变普通丧尸，缺口两侧最近的两只后排一拥而出。
            if (shield.Bearer.Alive)
            {
                Members.Remove(shield.Bearer);
                Runtime.Release(shield.Bearer, 0f);
            }
            ReleaseFollowersNear(at, 2);
        }

        /// <summary>那一垛尸浪塌掉：尘浪 + 尸块，网格拆掉。</summary>
        private static void DropHeap(Shield shield)
        {
            if (shield.Anchor != null)
            {
                Vector3 at = shield.Anchor.position - shield.Anchor.forward * (ZombieModeHordeTuning.WallHeapDepth * 0.5f);
                ZombieModeHordeFx.Collapse(at, ZombieModeHordeTuning.WallSpacing * 1.2f);
                ZombieModeHordeFx.Debris("chunk_flesh", at + Vector3.up * 1.5f, 8, ZombieModeHordeTuning.WallSpacing, 5f);
            }
            if (shield.Heap != null) shield.Heap.Destroy();
            shield.Heap = null;
            if (shield.Anchor != null) Object.Destroy(shield.Anchor.gameObject);
            shield.Anchor = null;
        }

        private void ReleaseFollowersNear(Vector3 at, int count)
        {
            for (int n = 0; n < count && followers.Count > 0; n++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int i = 0; i < followers.Count; i++)
                {
                    float d = FlatDistance(followers[i].Position, at);
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0) return;
                ZombieModeHordeMember m = followers[best];
                followers.RemoveAt(best);
                Members.Remove(m);
                Runtime.Release(m, 0f);
            }
        }

        protected override void TickActive(float dt, float now)
        {
            if (now - FormedAt >= ZombieModeHordeTuning.WallLifetimeSeconds)
            {
                End(ZombieModeHordeEndReason.TimedOut, now);
                return;
            }
            CharacterMainControl player;
            Vector3 p;
            bool hasPlayer = TryPlayer(out player, out p);

            // 死了的举盾者：盾跟着掉，缺口照样涌人。
            int standing = 0;
            for (int i = 0; i < shields.Count; i++)
            {
                Shield s = shields[i];
                if (s.Broken) continue;
                if (!s.Bearer.Alive)
                {
                    Vector3 gap = s.Root != null ? s.Root.transform.position : BearerSlot(s.Bearer.Slot, Vector3.Cross(Vector3.up, forward));
                    Members.Remove(s.Bearer);
                    Runtime.Forget(s.Bearer);
                    BreakShield(s, false);
                    ReleaseFollowersNear(gap, 2);
                    continue;
                }
                standing++;
            }
            for (int i = followers.Count - 1; i >= 0; i--)
            {
                if (followers[i].Alive) continue;
                Members.Remove(followers[i]);
                Runtime.Forget(followers[i]);
                followers.RemoveAt(i);
            }
            if (standing == 0)
            {
                End(ZombieModeHordeEndReason.Defeated, now);
                return;
            }

            if (hasPlayer) forward = TurnToward(forward, p - Center, ZombieModeHordeTuning.WallTurnDegreesPerSecond, dt);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float toPlayer = hasPlayer ? FlatDistance(Center, p) : 0f;
            // 墙已经顶到主角面前：举盾者被主角本体和围着主角的丧尸挤住是常态，不算掉队、也不算推不动
            //（实测零号区主角不还手，每贴一次脸掉一两块盾，14 秒从 8 块掉到 3 块，墙自己就散了）。
            bool engaged = hasPlayer && toPlayer <= WallStopDistance + WallEngageSlack;

            // 单个举盾者被沙袋、屋角、树挡住太久：它的盾落地、人放回去自己绕路追，墙用剩下的人接着推
            //（实测零号区 8 米宽的墙一蹭障碍就整面散掉，推不到主角面前）。全部掉光才算推不动，不给奖。
            // 刚成型的头 2 秒在列队，离站位远是正常的：计时照算，到 2 秒后才让人掉队。
            bool lining = now - FormedAt < StragglerGraceSeconds;
            bool dropped = false;
            for (int i = 0; i < shields.Count; i++)
            {
                Shield s = shields[i];
                if (s.Broken) continue;
                if (engaged || FlatDistance(s.Bearer.Position, BearerSlot(s.Bearer.Slot, right)) <= StragglerLag)
                {
                    s.StuckSince = -1f;
                    continue;
                }
                if (s.StuckSince < 0f) { s.StuckSince = now; continue; }
                if (lining || now - s.StuckSince < StragglerSeconds) continue;
                Members.Remove(s.Bearer);
                BreakShield(s, false);
                Runtime.Release(s.Bearer, 0f);
                dropped = true;
            }
            if (dropped && standing > 0)
            {
                standing = 0;
                for (int i = 0; i < shields.Count; i++) if (!shields[i].Broken) standing++;
                if (standing == 0)
                {
                    End(ZombieModeHordeEndReason.TimedOut, now);
                    return;
                }
            }

            // 举盾者跟不上（卡墙角、绕柱子）时墙心不往前走，免得把队形拉散。
            float lag = 0f;
            int counted = 0;
            for (int i = 0; i < shields.Count; i++)
            {
                Shield s = shields[i];
                if (s.Broken) continue;
                lag += FlatDistance(s.Bearer.Position, BearerSlot(s.Bearer.Slot, right));
                counted++;
            }
            lag = counted > 0 ? lag / counted : 0f;
            // 推到盾面贴脸为止（盾在举盾者前 0.6 米左右），盾击距离要够得着这个停点。
            if (lag < 1.5f && toPlayer > WallStopDistance) Center += forward * ZombieModeHordeTuning.WallSpeed * dt;
            // 举盾者被矮掩体之类挡死、墙推不动太久：墙散开，各自绕路追（不给奖）。
            // 掉队先于整面墙散开：列队宽限内不起算，之后卡住的人会先掉队、lag 随之回落。贴脸时不算推不动。
            if (lag < 1.5f || lining || engaged) stalledSince = -1f;
            else if (stalledSince < 0f) stalledSince = now;
            else if (now - stalledSince >= WallStallSeconds)
            {
                End(ZombieModeHordeEndReason.TimedOut, now);
                return;
            }
            if (hasPlayer) Center.y = p.y;

            for (int i = 0; i < shields.Count; i++)
            {
                Shield s = shields[i];
                if (s.Broken) continue;
                Vector3 slot = BearerSlot(s.Bearer.Slot, right);
                float speed = Mathf.Clamp(FlatDistance(s.Bearer.Position, slot) * 3f, ZombieModeHordeTuning.WallSpeed, s.Bearer.RunSpeed);
                s.Bearer.DriveTo(slot, speed, dt, forward);
            }
            for (int k = 0; k < followers.Count; k++)
            {
                ZombieModeHordeMember m = followers[k];
                int row = k / 6;
                int col = k % 6;
                Vector3 slot = Center - forward * (ZombieModeHordeTuning.WallHeapDepth + 1f + row * 1.2f) + right * ((col - 2.5f) * 1.6f);
                float speed = Mathf.Clamp(FlatDistance(m.Position, slot) * 3f, ZombieModeHordeTuning.WallSpeed, m.RunSpeed);
                m.DriveTo(slot, speed, dt, forward);
            }
            if (guard != null)
            {
                if (guard.Alive)
                {
                    Vector3 slot = Center - forward * (ZombieModeHordeTuning.WallHeapDepth + 1.5f);
                    guard.DriveTo(slot, Mathf.Clamp(FlatDistance(guard.Position, slot) * 3f, ZombieModeHordeTuning.WallSpeed, guard.RunSpeed), dt, forward);
                }
                else
                {
                    Runtime.Forget(guard);
                    guard = null;
                }
            }

            FollowHeaps();
            if (hasPlayer && now >= nextBash) TryBash(p, now);
        }

        private Vector3 BearerSlot(int index, Vector3 right)
        {
            float offset = (index - (bearerSlots - 1) * 0.5f) * ZombieModeHordeTuning.WallSpacing;
            return Center + right * offset;
        }

        /// <summary>墙心离主角多近就不再往前推。</summary>
        private const float WallStopDistance = 2.4f;

        /// <summary>墙心离主角不超过 停点 + 这么远就算贴脸：举盾者被挤住不算掉队、墙不算推不动。</summary>
        private const float WallEngageSlack = 2.4f;

        /// <summary>推不动多久就散开。</summary>
        private const float WallStallSeconds = 2.5f;

        /// <summary>单个举盾者离站位超过这么远、持续这么久就掉队（要早于整面墙的 WallStallSeconds）。</summary>
        private const float StragglerLag = 1.5f;
        private const float StragglerSeconds = 1.5f;
        private const float StragglerGraceSeconds = 2f;
        private float stalledSince = -1f;

        private void TryBash(Vector3 p, float now)
        {
            for (int i = 0; i < shields.Count; i++)
            {
                Shield s = shields[i];
                if (s.Broken || s.Root == null) continue;
                Vector3 front = s.Root.transform.position;
                Vector3 d = Flat(p - front);
                if (d.magnitude > ZombieModeHordeTuning.WallBashReach) continue;
                if (Vector3.Dot(d, forward) < -0.3f) continue;
                nextBash = now + ZombieModeHordeTuning.WallBashCooldownSeconds;
                Runtime.HitPlayer(s.Bearer.Character, s.Bearer.Position, ZombieModeHordeTuning.WallBashFraction,
                    ZombieModeHordeTuning.WallBashKnockMeters, 0f, 0f, BestiaryHitTier.Heavy);
                return;
            }
        }

        protected override void OnEnd(ZombieModeHordeEndReason reason, float now)
        {
            // 收尾：盾全部散成碎木，人放回去接着追（基类放回 Members）。
            for (int i = 0; i < shields.Count; i++) BreakShield(shields[i], false);
            followers.Clear();
            if (guard != null)
            {
                Runtime.Release(guard, 0f);
                guard = null;
            }
            if (root != null) Object.Destroy(root);
            root = null;
        }

        protected override void OnAbort()
        {
            for (int i = 0; i < shields.Count; i++)
            {
                Shield s = shields[i];
                s.Broken = true;
                if (s.Shell != null) s.Shell.Dispose();
                if (s.Root != null) Object.Destroy(s.Root);
                if (s.Heap != null) s.Heap.Destroy();
                s.Heap = null;
            }
            shields.Clear();
            if (root != null) Object.Destroy(root);
            root = null;
            followers.Clear();
            if (guard != null)
            {
                Runtime.Release(guard, 0f);
                guard = null;
            }
        }
    }
}
