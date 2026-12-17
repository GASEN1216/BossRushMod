// ============================================================================
// ZombieModeHordeSnake.cs - 尸蛇：大块头当头，十几只丧尸一节接一节踩着蛇头走过的路蜿蜒；绕到主角侧后收圈、勒紧、松开再来
// ============================================================================
// 真身路线：每一节都是真丧尸，能单独打死、照常结算。打死圈上任意一节就开出缺口：
//   蛇在那一节断开，后半截够 4 节就由最前面那只当头另成一条（ZombieModeHordeRules.SplitSnake），不够就散成普通丧尸；
//   蛇头后面不足 4 节也散。打死蛇头整条散。所有链都散了算击溃。
// 运动（定稿 §4.3）：6 m/s 左右摆着走，先绕到主角侧后；离主角 8 米内开始缠：半径 4 秒内从 7 米收到 2 米（缓入缓出），
//   勒紧后 3 秒里主角还在圈内就每秒掉最大生命 25%、减速 40%；松开后蛇头往外甩出 2 秒（方向挑走得通的），再来一轮。
//   蛇头冲咬：前摇 0.6 秒，2.2 米内最大生命 40%，3.5 秒一次。
// 各节的站位：蛇头每走 0.25 米记一个点，第 i 节站在沿这串点往回 (i+1)×2 米处。
// 巨型（owner 2026-12-08，占屏八成）：每一节外面裹一圈烘焙尸体（粗约 2.7 米，蛇头 3.6 米、蛇头的大块头 ×2.3），
//   缠绕从 10 米收到 4.6 米，整条约 30 米。每节一个横卧的受击面（打中就转给那一节的真丧尸，照常结算）和一根 Default 层挡体
//  （人钻不过去，打死那一节挡体随之没了，缺口才真是缺口）；蛇自己的成员互相忽略挡体。
// 受击面与里面那只同吃一下只算一次（2026-12-09 复审 008）：子弹按颗当场去重，近战与横扫压到下一次 Tick 再定（ZombieModeHordeShellLedger）。
// 勒紧判定：主角四周各节的方位角最大缺口不超过 75° 才算圈住（之前只量离圈心多远，圈还没合拢、蛇身拖在一边也会勒）。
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
            internal bool PounceSent;
            internal float Wiggle;
            /// <summary>这次退开的方向（进退开时挑一次，零向量 = 还没挑）。</summary>
            internal Vector3 RecoilDir;
        }

        /// <summary>一节的巨型外观：锚点跟着真丧尸走，下面挂尸堆、受击面、挡体。</summary>
        private sealed class SegmentBody
        {
            internal Transform Anchor;
            internal ZombieModeHordeMass Mass;
            internal ZombieModeHordeHitShell Hit;
            internal Collider Blocker;
            internal float Radius;
            internal Vector3 Dir;
        }

        private const float TrailStep = 0.25f;
        private readonly List<Chain> chains = new List<Chain>();
        private readonly Dictionary<int, SegmentBody> bodies = new Dictionary<int, SegmentBody>();
        private float[] angleScratch = new float[32];
        private GameObject root;
        private int initialCount;

        /// <summary>外壳挨的、还没定转不转的一下（近战、横扫）。</summary>
        private struct HeldShellHit
        {
            internal ZombieModeHordeMember Member;
            internal DamageInfo Info;
        }

        private readonly ZombieModeHordeShellLedger<HeldShellHit> shellHits = new ZombieModeHordeShellLedger<HeldShellHit>();
        private System.Action<HeldShellHit> applyHeld;
        /// <summary>正在把外壳的伤害转给里面那只：这一下经全局受击回调回来时不算「直接打中」。</summary>
        private bool forwarding;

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
            Runtime.Host.HordePromoteBrute(chain.Head.Character, chain.Head.Marker, ZombieModeHordeTuning.SnakeHeadScale);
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

            root = new GameObject("ZombieMode_HordeSnake");
            Runtime.Track(root);
            Dress(chain.Head, true, 0, -toPlayer);
            for (int i = 0; i < chain.Segments.Count; i++) Dress(chain.Segments[i], false, i + 1, -toPlayer);
            // 挡体只挡外人：蛇自己的每一节都忽略全部挡体。
            foreach (SegmentBody b in bodies.Values)
            {
                if (b.Blocker == null) continue;
                for (int i = 0; i < Members.Count; i++) ZombieModeHordeBlocker.Ignore(b.Blocker, Members[i].Character);
            }
            UpdateBodies(chain, 1f);
        }

        private static float SegmentRadius(bool head) { return head ? ZombieModeHordeTuning.SnakeHeadRadius : ZombieModeHordeTuning.SnakeBodyRadius; }

        private static float SegmentLength(bool head) { return head ? 2.8f : ZombieModeHordeTuning.SnakeSpacing * 1.2f; }

        /// <summary>蛇头一堆、每节一堆，按集结时的规模预备。</summary>
        protected override int PlannedMasses { get { return Planned; } }

        /// <summary>第 0 堆是蛇头，其余是各节。</summary>
        protected override List<ZombieModeHordeBody> MassBodies(int index, System.Random rng)
        {
            bool head = index == 0;
            List<ZombieModeHordeBody> list = new List<ZombieModeHordeBody>();
            ZombieModeHordeShapes.Tube(list, head ? ZombieModeHordeTuning.SnakeHeadBodies : ZombieModeHordeTuning.SnakeBodiesPerSegment,
                SegmentRadius(head), SegmentLength(head), head ? 1.7f : 1.35f, head ? 2.2f : 1.75f, rng);
            return list;
        }

        /// <summary>给一节裹上尸堆（第 massIndex 堆）、受击面和挡体。</summary>
        private void Dress(ZombieModeHordeMember m, bool head, int massIndex, Vector3 dir)
        {
            if (m == null || bodies.ContainsKey(m.InstanceId)) return;
            SegmentBody b = new SegmentBody();
            b.Radius = SegmentRadius(head);
            float length = SegmentLength(head);
            b.Dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            GameObject anchor = new GameObject(head ? "Head" : "Segment");
            anchor.transform.SetParent(root.transform, false);
            b.Anchor = anchor.transform;
            b.Mass = TakeMass(massIndex, b.Anchor, "Mass");
            ZombieModeHordeMember captured = m;
            SegmentBody shell = b;
            b.Hit = ZombieModeHordeHitShell.Capsule(b.Anchor, "Hit", b.Radius + 0.15f, length, Vector3.zero, 2,
                (d, info) => Forward(captured, info, shell.Hit != null ? shell.Hit.Root : null));
            b.Blocker = ZombieModeHordeBlocker.Capsule(b.Anchor, "Blocker", b.Radius * 0.72f, length * 0.9f, Vector3.zero, 2);
            bodies[m.InstanceId] = b;
        }

        /// <summary>
        /// 打在一节的尸堆上：转给里面那只真丧尸（经它自己的受击口，照常算护甲、击杀）。爆炸本来就范围打到它，不再转。
        /// 外壳把里面那只整个包住，一下伤害常常两个都碰得到，去重规则见 <see cref="ZombieModeHordeShellLedger{T}"/>：
        /// 子弹按颗当场定；近战一刀、Mod 武器的横扫先压着，这一刀扫完（下一次 Tick）再定。
        /// </summary>
        private void Forward(ZombieModeHordeMember m, DamageInfo info, GameObject shell)
        {
            if (info.isExplosion || m == null || !m.Alive) return;
            CharacterMainControl c = m.Character;
            if (c == null || c.mainDamageReceiver == null) return;
            List<GameObject> bullet = BulletOnShell(shell, info.fromCharacter);
            if (bullet != null)
            {
                if (ZombieModeHordeShellLedger<GameObject>.ForwardBulletHit(bullet, c.mainDamageReceiver.gameObject)) Apply(m, info);
                return;
            }
            shellHits.Hold(m.InstanceId, info.fromCharacter, info.fromWeaponItemID, Time.frameCount, new HeldShellHit { Member = m, Info = info });
        }

        private void Apply(ZombieModeHordeMember m, DamageInfo info)
        {
            if (m == null || !m.Alive) return;
            CharacterMainControl c = m.Character;
            if (c == null || c.mainDamageReceiver == null) return;
            DamageInfo forwarded = info;
            forwarded.crit = 0;
            forwarded.damagePoint = m.Position + Vector3.up;
            forwarding = true;
            try { c.mainDamageReceiver.Hurt(forwarded); }
            finally { forwarding = false; }
        }

        private void ApplyHeld(HeldShellHit hit)
        {
            Apply(hit.Member, hit.Info);
        }

        /// <summary>直接打在某一节真丧尸身上的一下（丧尸模式的全局受击回调转来；外壳转过去的那下不算）。</summary>
        internal override void NoteMemberHurt(CharacterMainControl victim, DamageInfo info)
        {
            if (forwarding || victim == null || bodies.Count == 0) return;
            int id = victim.GetInstanceID();
            if (!bodies.ContainsKey(id)) return;
            shellHits.NoteDirect(id, info.fromCharacter, info.fromWeaponItemID, Time.frameCount);
        }

        /// <summary>
        /// 正在打这层外壳的那颗子弹的已打中列表：官方子弹先把碰撞体记进 damagedObjects 再结算，
        /// 所以最后一个是这层外壳、又是同一人打的就是它（子弹都挂在 LevelManager.BulletPool 下）。不是子弹打的返回 null。
        /// </summary>
        private static List<GameObject> BulletOnShell(GameObject shell, CharacterMainControl from)
        {
            if (shell == null) return null;
            BulletPool pool = LevelManager.Instance != null ? LevelManager.Instance.BulletPool : null;
            if (pool == null) return null;
            Transform t = pool.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform child = t.GetChild(i);
                if (child == null || !child.gameObject.activeSelf) continue;
                Projectile bullet = child.GetComponent<Projectile>();
                List<GameObject> hits = bullet != null ? bullet.damagedObjects : null;
                if (hits == null || hits.Count == 0 || hits[hits.Count - 1] != shell) continue;
                if (bullet.context.fromCharacter != from) continue;
                return hits;
            }
            return null;
        }

        /// <summary>锚点跟着各节走：蛇头顺着路径前进的方向，其余各节朝前一节。</summary>
        private void UpdateBodies(Chain chain, float follow)
        {
            ZombieModeHordeMember ahead = null;
            for (int i = -1; i < chain.Segments.Count; i++)
            {
                ZombieModeHordeMember m = i < 0 ? chain.Head : chain.Segments[i];
                SegmentBody b;
                if (m == null || !bodies.TryGetValue(m.InstanceId, out b) || b.Anchor == null) { ahead = m; continue; }
                Vector3 dir;
                if (ahead != null) dir = Flat(ahead.Position - m.Position);
                else dir = chain.Trail.Count > 2 ? Flat(chain.Trail[0] - chain.Trail[2]) : b.Dir;
                if (dir.sqrMagnitude > 0.01f) b.Dir = Vector3.Slerp(b.Dir, dir.normalized, follow).normalized;
                b.Anchor.position = m.Position + Vector3.up * (b.Radius * 0.85f);
                if (b.Dir.sqrMagnitude > 0.01f) b.Anchor.rotation = Quaternion.LookRotation(b.Dir, Vector3.up);
                ahead = m;
            }
        }

        /// <summary>一节没了（被打死、散了）：外观拆掉，死的那一节炸一团尸块。</summary>
        private void DropBody(ZombieModeHordeMember m, bool burst)
        {
            SegmentBody b;
            if (m == null || !bodies.TryGetValue(m.InstanceId, out b)) return;
            bodies.Remove(m.InstanceId);
            Vector3 at = b.Anchor != null ? b.Anchor.position : m.Position;
            if (burst)
            {
                ZombieModeHordeFx.Burst(at, b.Radius * 1.6f);
                ZombieModeHordeFx.Debris("chunk_flesh", at, 10, b.Radius, 6f);
            }
            else
            {
                ZombieModeHordeFx.Scattered(at, b.Radius * 1.5f);
            }
            if (b.Mass != null) b.Mass.Destroy();
            if (b.Hit != null) b.Hit.Dispose();
            ZombieModeHordeBlocker.Destroy(b.Blocker);
            if (b.Anchor != null) Object.Destroy(b.Anchor.gameObject);
        }

        private void DropAllBodies()
        {
            List<SegmentBody> all = new List<SegmentBody>(bodies.Values);
            bodies.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                SegmentBody b = all[i];
                if (b.Mass != null) b.Mass.Destroy();
                if (b.Hit != null) b.Hit.Dispose();
                ZombieModeHordeBlocker.Destroy(b.Blocker);
                if (b.Anchor != null) Object.Destroy(b.Anchor.gameObject);
            }
            if (root != null) Object.Destroy(root);
            root = null;
        }

        protected override void TickActive(float dt, float now)
        {
            // 上一刀已经扫完：压着的外壳伤害这时定转不转。
            if (applyHeld == null) applyHeld = ApplyHeld;
            shellHits.Flush(applyHeld);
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
                if (!Active) return; // 致死命中已清空所有链。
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
                        Runtime.HitPlayer(head.Character, h, ZombieModeHordeTuning.BiteFraction, 2.5f, 0f, 0f, BestiaryHitTier.Heavy,
                            ZombieModeHordeTuning.HeavyArmorPiercing);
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
            UpdateBodies(chain, Mathf.Clamp01(dt * 8f));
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
                    Vector3 face = PlayerForward();
                    Vector3 side = Vector3.Cross(Vector3.up, face) * chain.Side;
                    Vector3 flank = p - face * 7f + side * 7f;
                    Vector3 dir = Flat(flank - h);
                    if (dir.sqrMagnitude < 0.01f) dir = Flat(p - h);
                    dir = Quaternion.Euler(0f, Mathf.Sin(chain.Wiggle * 4f) * 28f, 0f) * dir.normalized;
                    head.DriveTo(h + dir * 3f, speed, dt, dir);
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
                        chain.PounceSent = false;
                        ZombieModeHordeFx.Shake(BestiaryHitTier.Medium, chain.CoilCenter, Vector3.down);
                    }
                    if (chain.Mode == Mode.Hold)
                    {
                        // 猎手扑击与勒紧用同一个「真圈住了」：合拢时主角已从缺口跑出去就不扑，这一圈里被圈住时再扑（每圈一次）。
                        bool enclosed = (!chain.PounceSent || now >= chain.NextSqueeze) && Enclosed(chain, p, radius);
                        if (enclosed && !chain.PounceSent)
                        {
                            chain.PounceSent = true;
                            Runtime.OnCoilClosed(this, chain.CoilCenter, radius);
                        }
                        if (enclosed && now >= chain.NextSqueeze)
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

        /// <summary>主角真被这条蛇圈住了：离主角不远的各节（含蛇头）绕他一周，最大缺口不超过 75°。</summary>
        private bool Enclosed(Chain chain, Vector3 p, float radius)
        {
            int count = chain.Segments.Count + 1;
            if (angleScratch.Length < count) angleScratch = new float[count * 2];
            float near = radius + ZombieModeHordeTuning.SnakeBodyRadius + 1.5f;
            int n = 0;
            for (int i = -1; i < chain.Segments.Count; i++)
            {
                ZombieModeHordeMember m = i < 0 ? chain.Head : chain.Segments[i];
                if (m == null || !m.Alive) continue;
                Vector3 d = Flat(m.Position - p);
                if (d.magnitude > near) continue;
                angleScratch[n++] = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
            }
            return ZombieModeHordeRules.Encloses(angleScratch, n, ZombieModeHordeTuning.SqueezeMaxGapDegrees);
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
                if (!SpawnPositionHelper.TryResolveReachableFrom(h + dir * 9f, h, 1.5f, 0f, out end)) continue;
                if (FlatDistance(end, h) < 6f || !ZombieModeHordeRuntime.ClearLine(h, end)) continue;
                return dir;
            }
            return Quaternion.Euler(0f, 50f * side, 0f) * away;
        }

        private static Vector3 PlayerForward()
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
            DropBody(m, false);
            Members.Remove(m);
            Runtime.Release(m, stun);
        }

        private void ForgetMember(ZombieModeHordeMember m)
        {
            DropBody(m, true);
            Members.Remove(m);
            Runtime.Forget(m);
        }

        protected override void OnEnd(ZombieModeHordeEndReason reason, float now)
        {
            shellHits.Clear();
            chains.Clear();
            DropAllBodies();
        }

        protected override void OnAbort()
        {
            shellHits.Clear();
            chains.Clear();
            DropAllBodies();
        }
    }
}
