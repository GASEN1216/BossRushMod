// ============================================================================
// ZombieModeHordeRuntime.cs - 尸团与组合技的总调度（定稿 docs/design/zombie-mode/尸团与组合技设计_2026-12-08.md）
// ============================================================================
// 归 ZombieModeRuntimeModule 所有（ZombieModeRuntimeModule_Horde 建、每帧 Tick、局结束 Reset），不挂 ModBehaviour。
// 管这几件事：
//   - 排期：这一波来不来尸团、来几团、出哪种（ZombieModeHordeRules）；同一时刻最多一团；开波墨书收完以后才来（一次只演一件事）。
//   - Boss 召集：Boss 波里 Boss 血量掉到 60% / 30% 各召一次招牌尸团。
//   - 接管登记：被接管的丧尸记 instance id，恢复监控与叠罗汉拨离对它们早返；放回时清登记。
//   - 摔倒：从尸团里摔出来、被扔下来的丧尸原地躺一会儿再放回官方 AI。
//   - 吐回：尸球 / 尸山剥落、炸散、塌层时在落点刷真丧尸（照常计歼敌与掉落）。
//   - 打主角：伤害经本模式「只打主角」的路（护甲照常减），击退与击倒在这里推。
//   - 场景物件：尸团的表现根全部登记成本局临时物，Reset 时一并拆。
// 没有尸团时每帧只做几次比较（§4.12）；组合技每 0.5 秒扫一次场（ZombieModeHordeCombos）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeRuntime
    {
        private struct Stunned
        {
            internal ZombieModeHordeMember Member;
            internal float Until;
        }

        private struct Splitter
        {
            internal ZombieModeHordeMember Member;
            internal Vector3 LastPosition;
        }

        internal readonly ZombieModeRuntimeModule Host;
        private readonly HashSet<int> controlled = new HashSet<int>();
        private readonly List<Stunned> stunned = new List<Stunned>();
        private readonly List<Splitter> splitters = new List<Splitter>();
        private readonly List<GameObject> tracked = new List<GameObject>();
        private readonly List<ZombieModeEnemyRuntimeMarker> scratch = new List<ZombieModeEnemyRuntimeMarker>();
        private readonly List<PullCandidate> pullCandidates = new List<PullCandidate>();

        private struct PullCandidate : IComparable<PullCandidate>
        {
            internal float DistanceSqr;
            internal int Index;

            public int CompareTo(PullCandidate other)
            {
                int order = DistanceSqr.CompareTo(other.DistanceSqr);
                return order != 0 ? order : Index.CompareTo(other.Index);
            }
        }
        // 地形树坐标（按 x 排序）：官方的树是 Terrain 的树实例，没有单独的碰撞体和渲染器，只能从地形数据里读。
        private float[] treeX;
        private float[] treeZ;
        private int treeKey;
        private readonly List<ZombieModeBossInstance> pendingSummons = new List<ZombieModeBossInstance>();
        private int summonsThisWave;
        private float nextSummonAt;
        private readonly Dictionary<int, int> bossSummonBits = new Dictionary<int, int>();
        internal readonly ZombieModeHordeCombos Combos;

        private ZombieModeHordeFormation active;
        private readonly ZombieModeStormHorde storm = new ZombieModeStormHorde();
        private int runId;
        private int wave = -1;
        private int eventsLeft;
        private int eventIndex;
        private int attempts;
        private bool openerWave;
        private ZombieModeHordeKind failedKind;
        private float nextEventAt;
        private float nextBossCheck;
        private float nextSplitterCheck;
        private ZombieModeHordeKind lastKind = ZombieModeHordeKind.None;
        private Vector3 knockVelocity;
        private float knockUntil;
        private float now;

        internal ZombieModeHordeRuntime(ZombieModeRuntimeModule host)
        {
            Host = host;
            Combos = new ZombieModeHordeCombos(this);
        }

        internal float Now { get { return now; } }
        internal ZombieModeHordeFormation Active { get { return active; } }

        /// <summary>
        /// 有一团正在集结或成型：本波不结算（尸团是这一波的一部分，不能打到一半被波次结算化墨散掉）。
        /// 第 3 波的初见尸球还没登场（开场延时没到、或正在找地方）也压着：抢空投开箱快、守满 2.5 秒就达标，不能把初见跳过去；
        /// 连找 <see cref="ZombieModeHordeTuning.OpenerHoldAttempts"/> 次都摆不下就放行。
        /// </summary>
        internal bool HoldsWave
        {
            get
            {
                if (active != null && (active.Phase == ZombieModeHordePhase.Gathering || active.Phase == ZombieModeHordePhase.Active)) return true;
                return OpenerPending;
            }
        }

        private bool OpenerPending
        {
            get { return openerWave && active == null && eventsLeft > 0 && attempts < ZombieModeHordeTuning.OpenerHoldAttempts && wave == Host.HordeWave; }
        }

        /// <summary>某只丧尸挨了一下：交给手上的尸团（没有尸团时 O(1) 返回）。</summary>
        internal void NoteMemberHurt(CharacterMainControl victim, DamageInfo info)
        {
            if (active != null && active.Active) active.NoteMemberHurt(victim, info);
        }

        /// <summary>本波目标已达成、在等初见尸球：开场延时没到就提前（只往前挪，不推后），不让玩家干等十几秒。</summary>
        internal void HurryOpener()
        {
            if (!OpenerPending || attempts > 0) return;
            float soon = now + ZombieModeHordeTuning.OpenerHurrySeconds;
            if (nextEventAt > soon) nextEventAt = soon;
        }

        /// <summary>手上还有没收尾的东西（尸团、接管、摔倒、击退）：离开战斗阶段时要 EndWave。</summary>
        internal bool Busy
        {
            get { return active != null || controlled.Count > 0 || stunned.Count > 0 || knockUntil > 0f || Combos.Busy; }
        }

        internal bool IsControlled(CharacterMainControl character)
        {
            return controlled.Count > 0 && controlled.Contains(character.GetInstanceID());
        }

        internal bool IsControlled(int instanceId)
        {
            return controlled.Count > 0 && controlled.Contains(instanceId);
        }

        // ------------------------------------------------------------------
        // 每帧
        // ------------------------------------------------------------------

        internal void Tick(float dt, float time)
        {
            now = time;
            int run = Host.HordeRunId;
            if (run != runId)
            {
                Reset();
                runId = run;
            }
            int currentWave = Host.HordeWave;
            if (currentWave != wave) BeginWave(currentWave);

            if (knockUntil > 0f) TickKnock();
            if (stunned.Count > 0) TickStunned();

            if (active != null)
            {
                active.Tick(dt, now);
                if (active == null) return; // 伤害回调结束本局，Reset 已清理尸团与组合技。
                if (active.Phase == ZombieModeHordePhase.Ended) active = null;
                else storm.Follow(active.Center);
            }
            else if (pendingSummons.Count > 0 && now >= nextSummonAt)
            {
                ZombieModeBossInstance boss = pendingSummons[0];
                pendingSummons.RemoveAt(0);
                // Boss 已经死了就不召（多 Boss 波里排着队的召集，不让死人隔 20 秒再叫一团）；每波最多 3 团、两团至少隔 20 秒。
                CharacterMainControl bc = boss != null ? boss.Character : null;
                bool alive = bc != null && bc.Health != null && bc.Health.CurrentHealth > 0f;
                if (alive && summonsThisWave < ZombieModeHordeTuning.BossSummonsPerWave)
                {
                    // 招牌形态摆不下（巨坦的尸山要大片平地）就把另外三种挨个试一遍，不白丢这次召集。
                    ZombieModeHordeKind signature = ZombieModeHordeRules.SignatureOf(boss.Kind);
                    bool started = TryStart(signature, boss);
                    int roll = UnityEngine.Random.Range(0, 3000);
                    for (int step = 0; !started && step < 3; step++) started = TryStart(ZombieModeHordeRules.FallbackKind(signature, roll + step), boss);
                    if (started)
                    {
                        summonsThisWave++;
                        nextSummonAt = now + ZombieModeHordeTuning.BossSummonGapSeconds;
                    }
                    else
                    {
                        // 四种都摆不下（主角被挤进洼地、林子边）：放回队尾过一会儿再找，不白丢这次召集；Boss 死了或换波时自然作废。
                        pendingSummons.Add(boss);
                        nextSummonAt = now + ZombieModeHordeTuning.PlaceRetrySeconds;
                    }
                }
            }
            else if (eventsLeft > 0 && now >= nextEventAt)
            {
                TickSchedule();
            }

            if (now >= nextBossCheck) TickBossSummons();
            if (splitters.Count > 0 && now >= nextSplitterCheck) TickSplitters();
            Combos.Tick(dt, now);
        }

        private void BeginWave(int currentWave)
        {
            wave = currentWave;
            storm.Begin(currentWave);
            float corruption = Host.HordeCorruption;
            eventsLeft = ZombieModeHordeRules.EventsForWave(currentWave, corruption);
            attempts = 0;
            openerWave = ZombieModeHordeRules.IsOpenerWave(currentWave);
            nextEventAt = now + UnityEngine.Random.Range(ZombieModeHordeTuning.EventDelayMinSeconds, ZombieModeHordeTuning.EventDelayMaxSeconds);
            pendingSummons.Clear();
            bossSummonBits.Clear();
            summonsThisWave = 0;
            nextSummonAt = 0f;
            Combos.OnWave(currentWave);
        }

        private void TickSchedule()
        {
            int roll = UnityEngine.Random.Range(0, 3000);
            // 上一次的形态摆不下就换一种再找（第四团固定尸山，林子边上常摆不下，不能卡在它身上整局没有尸团）。
            ZombieModeHordeKind kind = attempts > 0
                ? ZombieModeHordeRules.FallbackKind(failedKind, roll)
                : openerWave ? ZombieModeHordeTuning.OpenerKind : ZombieModeHordeRules.KindForEvent(eventIndex, lastKind, roll);
            bool started = TryStart(kind, null);
            if (!started && attempts >= 3)
            {
                // 找了三次还不行：之后每次四种都试一遍，只要有一种摆得下就来，不在随机抽签上干等。
                for (int step = 1; !started && step < 3; step++)
                {
                    kind = ZombieModeHordeRules.FallbackKind(failedKind, roll + step);
                    started = TryStart(kind, null);
                }
                if (!started)
                {
                    kind = failedKind;
                    started = TryStart(kind, null);
                }
            }
            if (started)
            {
                eventsLeft--;
                // 第 3 波的初见不占登场顺序：第 7 波起照旧尸墙、尸蛇、尸球、尸山。
                if (!openerWave) eventIndex++;
                lastKind = kind;
                attempts = 0;
                return;
            }
            // 找不到地方：先隔 3 秒换一种再找，三次以后每 5 秒把四种都找一遍，直到这一波结束。
            // 不整波放弃：主角被尸群挤进洼地、林子边时，挪出来尸团照样来。
            failedKind = kind;
            attempts++;
            nextEventAt = now + (attempts < 3 ? 3f : ZombieModeHordeTuning.PlaceRetrySeconds);
        }

        /// <summary>Boss 血量掉到 60% / 30% 各召一次；手上有尸团就排队，散了再来。</summary>
        private void TickBossSummons()
        {
            nextBossCheck = now + 0.25f;
            List<ZombieModeBossInstance> bosses = Host.HordeBosses;
            if (bosses == null || bosses.Count == 0) return;
            for (int i = 0; i < bosses.Count; i++)
            {
                ZombieModeBossInstance boss = bosses[i];
                CharacterMainControl c = boss != null ? boss.Character : null;
                if (c == null || c.Health == null || c.Health.MaxHealth <= 0f || c.Health.CurrentHealth <= 0f) continue;
                float ratio = c.Health.CurrentHealth / c.Health.MaxHealth;
                int key = c.GetInstanceID();
                int bits;
                bossSummonBits.TryGetValue(key, out bits);
                int before = bits;
                if (ratio <= ZombieModeHordeTuning.BossSummonFirstRatio && (bits & 1) == 0) { bits |= 1; pendingSummons.Add(boss); }
                if (ratio <= ZombieModeHordeTuning.BossSummonSecondRatio && (bits & 2) == 0) { bits |= 2; pendingSummons.Add(boss); }
                if (bits != before) bossSummonBits[key] = bits;
            }
        }

        // ------------------------------------------------------------------
        // 开一团
        // ------------------------------------------------------------------

        /// <summary>选集结点、建形态、就近抽一半、外围刷一半。找不到地方返回 false。</summary>
        internal bool TryStart(ZombieModeHordeKind kind, ZombieModeBossInstance boss)
        {
            if (active != null || kind == ZombieModeHordeKind.None || !Host.HordeCombatLive) return false;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return false;
            Vector3 anchor = player.transform.position;
            Vector3 center;
            if (!TryFindGatherPoint(kind, anchor, out center)) return false;

            float corruption = Host.HordeCorruption;
            int planned = ZombieModeHordeRules.MemberCount(kind, corruption);
            if (kind == ZombieModeHordeKind.Wall) planned += ZombieModeHordeTuning.WallFollowers;
            if (kind == ZombieModeHordeKind.Snake) planned += 1;
            ZombieModeHordeFormation formation = Create(kind, center, planned, boss);
            if (formation == null) return false;
            formation.Begin(now);
            active = formation;

            int wantPull = Mathf.RoundToInt(formation.Planned * ZombieModeHordeTuning.PulledFraction);
            PullNearby(formation, wantPull);
            int toSpawn = formation.Planned - formation.MemberCount;
            Vector3 away = Flat(center - anchor);
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            away.Normalize();
            for (int i = 0; i < toSpawn; i++)
            {
                // 从集结点背向主角的那半圈涌出来。
                Vector3 at = center;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    float yaw = UnityEngine.Random.Range(-100f, 100f);
                    Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * away;
                    at = center + dir * UnityEngine.Random.Range(6f, 9f);
                    if (ClearLine(at, center)) break;
                }
                SpawnMemberAsync(formation, at).Forget();
            }
            ZombieModeHordeFx.Drum(center);
            ModBehaviour.DevLog("[ZombieMode] 尸团集结: " + kind + " 计划 " + formation.Planned + " 抽调 " + formation.MemberCount + " 新刷 " + toSpawn + (boss != null ? " Boss=" + boss.Kind : ""));
            return true;
        }

        private ZombieModeHordeFormation Create(ZombieModeHordeKind kind, Vector3 center, int planned, ZombieModeBossInstance boss)
        {
            switch (kind)
            {
                case ZombieModeHordeKind.Wall: return new ZombieModeHordeWall(this, center, planned, boss);
                case ZombieModeHordeKind.Snake: return new ZombieModeHordeSnake(this, center, planned, boss);
                case ZombieModeHordeKind.Ball: return new ZombieModeHordeBall(this, center, planned, boss);
                case ZombieModeHordeKind.Mountain: return new ZombieModeHordeMountain(this, center, planned, boss);
                default: return null;
            }
        }

        /// <summary>就近抽普通丧尸（精英、特殊、Boss、猎杀目标、大块头、已接管的不抽）。</summary>
        private void PullNearby(ZombieModeHordeFormation formation, int want)
        {
            if (want <= 0) return;
            Host.CollectHordeCandidates(scratch);
            float radius2 = ZombieModeHordeTuning.GatherPullRadius * ZombieModeHordeTuning.GatherPullRadius;
            // 同一次集结只排一次距离，等距按登记顺序。按需检查接管资格和视线，避免每抽一只就再扫全场。
            pullCandidates.Clear();
            for (int i = 0; i < scratch.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker marker = scratch[i];
                if (marker == null) continue;
                float distanceSqr = Flat(marker.transform.position - formation.Center).sqrMagnitude;
                if (distanceSqr < radius2)
                    pullCandidates.Add(new PullCandidate { DistanceSqr = distanceSqr, Index = i });
            }
            pullCandidates.Sort();
            for (int i = 0; i < pullCandidates.Count && want > 0; i++)
            {
                ZombieModeEnemyRuntimeMarker chosen = scratch[pullCandidates[i].Index];
                if (!Pullable(chosen) || !ClearLine(chosen.transform.position, formation.Center)) continue;
                want--; // 与原抽调一致：接管失败的名额留给外围补刷。
                ZombieModeHordeMember member = Claim(chosen.Owner != null ? chosen.Owner : chosen.GetComponent<CharacterMainControl>(), chosen);
                if (member != null) formation.Adopt(member);
            }
            pullCandidates.Clear();
            scratch.Clear();
        }

        internal bool Pullable(ZombieModeEnemyRuntimeMarker m)
        {
            if (m == null || m.RunId != runId || m.IsBoss || m.DeathSettled || m.RemovedFromRuntime) return false;
            if (m.EnemyKind != ZombieModeEnemyKind.Normal || m.SpecialKind != ZombieModeSpecialKind.None) return false;
            // 当过举盾者、蛇头、大块头的身子已经放大过，再抽会叠着放大（复审 2026-12-10-012）。
            if (m.HordeEnlarged) return false;
            CharacterMainControl c = m.Owner != null ? m.Owner : m.GetComponent<CharacterMainControl>();
            if (c == null || !c.gameObject.activeInHierarchy || c.Health == null || c.Health.CurrentHealth <= 0f) return false;
            int id = c.GetInstanceID();
            if (IsControlled(id) || Combos.IsBrute(id)) return false;
            return !Host.HordeIsObjectiveElite(m);
        }

        private async UniTask SpawnMemberAsync(ZombieModeHordeFormation formation, Vector3 at)
        {
            formation.PendingSpawns++;
            CharacterMainControl zombie = null;
            try { zombie = await Host.HordeSpawnZombieAsync(at); }
            catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团补员刷怪失败: " + e.Message); }
            formation.PendingSpawns--;
            // 刷晚了（已成型 / 已散）就当一只普通丧尸，照样是额外压力。
            if (zombie == null || formation != active || !formation.Gathering || runId != Host.HordeRunId) return;
            ZombieModeEnemyRuntimeMarker marker;
            if (!Host.HordeTryGetMarker(zombie, out marker)) return;
            ZombieModeHordeMember member = Claim(zombie, marker);
            if (member != null) formation.Adopt(member);
        }

        // ------------------------------------------------------------------
        // 集结点
        // ------------------------------------------------------------------

        private bool TryFindGatherPoint(ZombieModeHordeKind kind, Vector3 anchor, out Vector3 center)
        {
            // 先找屏幕里看得见的（一屏约 28×20 米，上下方向 10 米就快出屏了），一圈都不行再放宽。
            return TryFindGatherPoint(kind, anchor, true, out center) || TryFindGatherPoint(kind, anchor, false, out center);
        }

        private bool TryFindGatherPoint(ZombieModeHordeKind kind, Vector3 anchor, bool onScreen, out Vector3 center)
        {
            center = Vector3.zero;
            Camera cam = onScreen ? Camera.main : null;
            if (onScreen && cam == null) return false;
            // 官方判下水用的 Water 层（实测尸山集结在浅塘里，底层泡进水，只看得见一圈脑袋）。
            int water = LayerMask.GetMask("Water");
            float start = UnityEngine.Random.value * 360f;
            for (int i = 0; i < 12; i++)
            {
                float yaw = start + i * 30f;
                float distance = UnityEngine.Random.Range(ZombieModeHordeTuning.GatherDistanceMin, ZombieModeHordeTuning.GatherDistanceMax);
                Vector3 raw = anchor + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * distance;
                Vector3 resolved;
                if (!SpawnPositionHelper.TryResolveReachableFrom(raw, anchor, 2f, 0f, out resolved)) continue;
                if (Mathf.Abs(resolved.y - anchor.y) > 2.5f) continue;
                if (Host.HordeInsideSafeZone(resolved)) continue;
                float room = kind == ZombieModeHordeKind.Mountain ? ZombieModeHordeTuning.MountainFlatRadius
                    : kind == ZombieModeHordeKind.Ball ? 4f : 2f;
                // 树冠会把集结的那一小团挡住：核心一圈不能有树。巨型成型后的身子盖过树冠是允许的（零号区大片无树的空地太少）。
                if (NearTree(resolved, ZombieModeHordeTuning.GatherTreeClearance)) continue;
                if (water != 0 && Physics.CheckSphere(resolved + Vector3.up * 0.3f, room * 0.6f, water, QueryTriggerInteraction.Collide)) continue;
                if (cam != null)
                {
                    Vector3 vp = cam.WorldToViewportPoint(resolved + Vector3.up * 0.5f);
                    if (vp.z <= 0f || vp.x < 0.12f || vp.x > 0.88f || vp.y < 0.15f || vp.y > 0.85f) continue;
                }
                if (!IsOpen(resolved, anchor, room)) continue;
                if (kind == ZombieModeHordeKind.Wall && !WallLaneClear(resolved, anchor, WallHalfWidth)) continue;
                center = resolved;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 尸墙一字排开要查的半宽：腐化大时的人数 × 间距的一半的七成，再留半米。
        /// 巨型以后整排约 21 米，全宽都查几乎找不到地方；两头偏出去的举盾者赶不上会被丢下（盾碎、不给奖）。
        /// </summary>
        private static float WallHalfWidth
        {
            get
            {
                int bearers = Mathf.RoundToInt(ZombieModeHordeTuning.WallBearers * ZombieModeHordeTuning.LargeScale);
                return (bearers - 1) * ZombieModeHordeTuning.WallSpacing * 0.5f * 0.7f + 0.5f;
            }
        }

        /// <summary>
        /// 尸墙要横着站得下、一路推到主角面前：两头都踩得到、和墙心同高，墙心到两头、两头到主角之间都不隔墙、矮墙和树
        ///（实测零号区出生点的尸墙一次集结在两排集装箱之间的缝里、一次集结在林子里，8 个举盾者有 3～5 个卡住掉队）。
        /// </summary>
        private bool WallLaneClear(Vector3 center, Vector3 anchor, float halfWidth)
        {
            Vector3 toward = Flat(anchor - center);
            if (toward.sqrMagnitude < 0.01f) return false;
            Vector3 right = Vector3.Cross(Vector3.up, toward.normalized);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 end;
                if (!SpawnPositionHelper.TryResolveReachableFrom(center + right * (halfWidth * side), anchor, 1f, 0f, out end)) return false;
                if (Mathf.Abs(end.y - center.y) > 0.8f) return false;
                if (!ClearLine(center, end) || !ClearLine(end, anchor)) return false;
                // 推进线上每 2 米看一眼有没有树（树干不在挡路的图层里，只能查树表）。
                // 主角跟前 3 米不查：墙停在主角前 2.4 米，几条线又都汇到主角脚下，主角身边一棵树就会把所有方向判死。
                float length = Flat(anchor - end).magnitude;
                for (float d = 0f; d < length - 3f; d += 2f)
                {
                    if (NearTree(Vector3.Lerp(end, anchor, d / length), 1.2f)) return false;
                }
            }
            return true;
        }

        /// <summary>p 周围 radius 米内有没有地形树。树表每张图第一次用到时读一次（约一万棵，按 x 排序后二分）。</summary>
        private bool NearTree(Vector3 p, float radius)
        {
            EnsureTrees();
            if (treeX == null || treeX.Length == 0) return false;
            int lo = 0;
            int hi = treeX.Length;
            float left = p.x - radius;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (treeX[mid] < left) lo = mid + 1; else hi = mid;
            }
            float r2 = radius * radius;
            for (int i = lo; i < treeX.Length && treeX[i] <= p.x + radius; i++)
            {
                float dx = treeX[i] - p.x;
                float dz = treeZ[i] - p.z;
                if (dx * dx + dz * dz <= r2) return true;
            }
            return false;
        }

        /// <summary>
        /// 正式编译不引用 UnityEngine.TerrainModule，地形经反射读（Terrain.activeTerrains → terrainData.size / treeInstances[].position）。
        /// 读不到就当没有树。
        /// </summary>
        private void EnsureTrees()
        {
            Array terrains = null;
            Type terrainType = null;
            try
            {
                terrainType = Type.GetType("UnityEngine.Terrain, UnityEngine.TerrainModule");
                PropertyInfo active = terrainType != null ? terrainType.GetProperty("activeTerrains", BindingFlags.Public | BindingFlags.Static) : null;
                terrains = active != null ? active.GetValue(null, null) as Array : null;
            }
            catch { terrains = null; }
            int key = terrains != null ? terrains.Length : -1;
            if (terrains != null)
            {
                foreach (object t in terrains)
                {
                    UnityEngine.Object o = t as UnityEngine.Object;
                    if (o != null) key = key * 31 + o.GetInstanceID();
                }
            }
            if (treeX != null && key == treeKey) return;
            treeKey = key;
            List<Vector2> trees = new List<Vector2>();
            if (terrains != null)
            {
                foreach (object t in terrains)
                {
                    try { ReadTerrainTrees(terrainType, t, trees); }
                    catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 读地形树失败: " + e.Message); }
                }
            }
            trees.Sort((a, b) => a.x.CompareTo(b.x));
            treeX = new float[trees.Count];
            treeZ = new float[trees.Count];
            for (int i = 0; i < trees.Count; i++)
            {
                treeX[i] = trees[i].x;
                treeZ[i] = trees[i].y;
            }
        }

        private static void ReadTerrainTrees(Type terrainType, object terrain, List<Vector2> into)
        {
            Component component = terrain as Component;
            if (component == null) return;
            object data = terrainType.GetProperty("terrainData", BindingFlags.Public | BindingFlags.Instance).GetValue(terrain, null);
            if (data == null) return;
            Type dataType = data.GetType();
            Vector3 size = (Vector3)dataType.GetProperty("size", BindingFlags.Public | BindingFlags.Instance).GetValue(data, null);
            Array instances = dataType.GetProperty("treeInstances", BindingFlags.Public | BindingFlags.Instance).GetValue(data, null) as Array;
            if (instances == null || instances.Length == 0) return;
            FieldInfo position = instances.GetType().GetElementType().GetField("position", BindingFlags.Public | BindingFlags.Instance);
            if (position == null) return;
            Vector3 origin = component.transform.position;
            foreach (object instance in instances)
            {
                Vector3 p = (Vector3)position.GetValue(instance);
                into.Add(new Vector2(origin.x + p.x * size.x, origin.z + p.z * size.z));
            }
        }

        /// <summary>半径 radius 内八个方向都可达、高差不到 0.8 米、中间没有墙，也没有挡脚的矮墙。</summary>
        internal static bool IsOpen(Vector3 center, Vector3 anchor, float radius)
        {
            int wall = WallMask;
            int low = PathMask;
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                Vector3 q;
                if (!SpawnPositionHelper.TryResolveReachableFrom(center + dir * radius, anchor, 1.5f, 0f, out q)) return false;
                if (Mathf.Abs(q.y - center.y) > 0.8f) return false;
                if (wall != 0 && Physics.Linecast(center + Vector3.up * 0.8f, q + Vector3.up * 0.8f, wall, QueryTriggerInteraction.Ignore)) return false;
                if (low != 0 && Physics.Linecast(center + Vector3.up * 0.5f, q + Vector3.up * 0.5f, low, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        internal static int WallMask
        {
            get
            {
                try { return Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask.value; }
                catch { return 0; }
            }
        }

        /// <summary>两点之间（离地 0.6 米）没有墙、矮墙挡着。取不到图层时按通。</summary>
        internal static bool ClearLine(Vector3 from, Vector3 to)
        {
            int mask = PathMask;
            if (mask == 0) return true;
            return !Physics.Linecast(from + Vector3.up * 0.6f, to + Vector3.up * 0.6f, mask, QueryTriggerInteraction.Ignore);
        }

        internal static int PathMask
        {
            get
            {
                try
                {
                    // 官方矮掩体的挡脚碰撞是 Default 层的 AirWall（子弹从上面过，人过不去），一并算上。
                    var layers = Duckov.Utilities.GameplayDataSettings.Layers;
                    return layers.wallLayerMask.value | layers.halfObsticleLayer.value | DefaultLayerBit;
                }
                catch { return 0; }
            }
        }

        private const int DefaultLayerBit = 1;

        internal static int GroundMask
        {
            get
            {
                try { return Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask.value; }
                catch { return 0; }
            }
        }

        // ------------------------------------------------------------------
        // 接管、放回、摔倒
        // ------------------------------------------------------------------

        /// <summary>接管一只（停官方 AI 并登记）。接管不了返回 null。</summary>
        internal ZombieModeHordeMember Claim(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker)
        {
            if (character == null || marker == null) return null;
            int id = character.GetInstanceID();
            if (controlled.Contains(id)) return null;
            ZombieModeHordeMember member = new ZombieModeHordeMember(character, marker);
            if (!member.Suspend()) return null;
            controlled.Add(id);
            return member;
        }

        /// <summary>放回官方 AI；stunSeconds &gt; 0 时先原地躺这么久（仍算接管，不被拨离）。</summary>
        internal void Release(ZombieModeHordeMember member, float stunSeconds)
        {
            if (member == null) return;
            if (stunSeconds > 0f && member.Alive)
            {
                member.Hold(Vector3.zero);
                member.Flying = false;
                stunned.Add(new Stunned { Member = member, Until = now + stunSeconds });
                return;
            }
            member.Resume();
            controlled.Remove(member.InstanceId);
        }

        /// <summary>成员没了（被打死、被清走）：只清登记。</summary>
        internal void Forget(ZombieModeHordeMember member)
        {
            if (member == null) return;
            member.Resume();
            controlled.Remove(member.InstanceId);
        }

        private void TickStunned()
        {
            for (int i = stunned.Count - 1; i >= 0; i--)
            {
                Stunned s = stunned[i];
                if (s.Member.Alive && now < s.Until)
                {
                    s.Member.Hold(Vector3.zero);
                    continue;
                }
                stunned.RemoveAt(i);
                s.Member.Resume();
                controlled.Remove(s.Member.InstanceId);
            }
        }

        // ------------------------------------------------------------------
        // 吐回真丧尸
        // ------------------------------------------------------------------

        /// <summary>在 at 刷一只真丧尸：掉四成血、躺 stunSeconds 再追；splitter 为真时它死后再裂一小只（分裂者的尸球）。</summary>
        internal void SpawnEjected(Vector3 at, float stunSeconds, bool splitter)
        {
            if (!Host.HordeCombatLive) return;
            SpawnEjectedAsync(at, stunSeconds, splitter).Forget();
        }

        private async UniTask SpawnEjectedAsync(Vector3 at, float stunSeconds, bool splitter)
        {
            CharacterMainControl zombie = null;
            int run = runId;
            try { zombie = await Host.HordeSpawnZombieAsync(at); }
            catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团吐回刷怪失败: " + e.Message); }
            if (zombie == null || run != runId || run != Host.HordeRunId) return;
            ZombieModeEnemyRuntimeMarker marker;
            if (!Host.HordeTryGetMarker(zombie, out marker)) return;
            ZombieModeHordeMember member = Claim(zombie, marker);
            if (member == null) return;
            member.Bruise(ZombieModeHordeTuning.EjectedHealthLoss);
            if (splitter) splitters.Add(new Splitter { Member = member, LastPosition = member.Position });
            Release(member, stunSeconds);
        }

        private void TickSplitters()
        {
            nextSplitterCheck = now + 0.25f;
            for (int i = splitters.Count - 1; i >= 0; i--)
            {
                Splitter s = splitters[i];
                if (s.Member.Alive)
                {
                    s.LastPosition = s.Member.Position;
                    splitters[i] = s;
                    continue;
                }
                splitters.RemoveAt(i);
                if (s.Member.Marker != null && s.Member.Marker.DeathSettled)
                {
                    try { Host.HordeSplitSpawn(s.LastPosition); }
                    catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸球分裂失败: " + e.Message); }
                }
            }
        }

        // ------------------------------------------------------------------
        // 打主角
        // ------------------------------------------------------------------

        /// <summary>
        /// 打中主角一下：最大生命 fraction（护甲照常减）；knockMeters &gt; 0 时朝 from→主角 方向击飞；
        /// downSeconds &gt; 0 时按 slowPercent 减速（击倒 / 压倒）。tier 决定震屏与声音的档。
        /// </summary>
        internal void HitPlayer(CharacterMainControl source, Vector3 from, float fraction, float knockMeters, float downSeconds, float slowPercent, BestiaryHitTier tier, float armorPiercing = 0f)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.CurrentHealth <= 0f) return;
            Vector3 at = player.transform.position;
            Vector3 dir = Flat(at - from);
            if (dir.sqrMagnitude < 0.01f) dir = player.transform.forward;
            float damage = ZombieModeHordeRules.PlayerDamage(player.Health.MaxHealth, fraction);
            if (!Host.HordeDamagePlayer(source, at, 1f, damage, armorPiercing)) return;
            ModBehaviour.DevLog("[ZombieMode] 尸团打中主角: " + fraction.ToString("P0") + " 击退 " + knockMeters + " 倒地 " + downSeconds + " " + tier + (active != null ? " 形态 " + active.Kind + "/" + active.Phase : ""));
            if (active != null && active.Active) knockMeters = storm.Knock(knockMeters);
            if (knockMeters > 0f) KnockPlayer(dir, knockMeters);
            if (downSeconds > 0f) Host.HordeSlowPlayer(slowPercent, downSeconds);
            try
            {
                BestiaryHitScene scene = tier == BestiaryHitTier.Light ? BestiaryHitScene.MinionHitsPlayer : BestiaryHitScene.HeavyHitsPlayer;
                // victim 不传主角：击退由这里推（官方那下只有 0.8 米），不叠两份推力。
                BestiaryHitFeel.Play(scene, tier, at + Vector3.up, dir, BestiaryHitMaterial.Flesh, source, null, null);
            }
            catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团打击感失败: " + e.Message); }
        }

        /// <summary>把主角朝 dir 推出 meters 米（0.25 秒内，经官方 SetForceMoveVelocity，墙会挡）。</summary>
        internal void KnockPlayer(Vector3 dir, float meters)
        {
            dir = Flat(dir);
            if (dir.sqrMagnitude < 0.01f || meters <= 0f) return;
            const float Seconds = 0.25f;
            knockVelocity = dir.normalized * (meters / Seconds);
            knockUntil = now + Seconds;
        }

        private void TickKnock()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || now >= knockUntil)
            {
                knockUntil = 0f;
                return;
            }
            try { player.SetForceMoveVelocity(knockVelocity); }
            catch { knockUntil = 0f; }
        }

        // ------------------------------------------------------------------
        // 形态回报
        // ------------------------------------------------------------------

        internal void OnFormed(ZombieModeHordeFormation formation)
        {
            ZombieModeInkBanner.Show(storm.Title(L10n.T(formation.NameKey)), ZombieModeInkBannerTone.Horde);
        }

        internal void OnEnded(ZombieModeHordeFormation formation, ZombieModeHordePhase was, ZombieModeHordeEndReason reason, float time)
        {
            if (reason == ZombieModeHordeEndReason.Interrupted)
            {
                Host.HordeReward(false, formation.Center);
                ZombieModeInkBanner.Show(L10n.T("BossRush_ZombieMode_Horde_Scattered"), ZombieModeInkBannerTone.Alert);
            }
            else if (reason == ZombieModeHordeEndReason.Defeated || reason == ZombieModeHordeEndReason.Crashed)
            {
                Host.HordeReward(true, formation.Center);
                ZombieModeInkBanner.Show(L10n.T("BossRush_ZombieMode_Horde_Defeated"), ZombieModeInkBannerTone.Alert);
            }
            storm.EndFormation(Host, reason, formation.Center);
            if (eventsLeft > 0) nextEventAt = Mathf.Max(nextEventAt, time + ZombieModeHordeTuning.SecondEventGapSeconds);
            ModBehaviour.DevLog("[ZombieMode] 尸团结束: " + formation.Kind + " " + was + " → " + reason);
        }

        /// <summary>巨坦砸地：落在尸山脚下就让它在冲击落下时塌一层。</summary>
        internal void OnBossShockwave(Vector3 origin, float radius, float at)
        {
            ZombieModeHordeMountain mountain = active as ZombieModeHordeMountain;
            if (mountain != null && mountain.Active) mountain.QueueQuake(origin, radius, at);
        }

        /// <summary>尸蛇圈住主角：猎手 Boss 从圈外扑进来（每次缠绕一回）。</summary>
        internal void OnCoilClosed(ZombieModeHordeFormation formation, Vector3 coilCenter, float coilRadius)
        {
            ZombieModeBossInstance boss = formation != null ? formation.Boss : null;
            if (boss == null || boss.Kind != ZombieModeBossKind.Hunter) return;
            Host.HordeHunterPounce(boss, coilCenter, coilRadius);
        }

        // ------------------------------------------------------------------
        // 场景物件与清理
        // ------------------------------------------------------------------

        /// <summary>尸团的表现根：本局临时物登记一份，Reset 时自己也拆一遍（重复销毁无副作用）。</summary>
        internal void Track(GameObject go)
        {
            if (go == null) return;
            tracked.Add(go);
            try { Host.HordeRegister(go); }
            catch (Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团临时物登记失败: " + e.Message); }
            if (tracked.Count > 64) tracked.RemoveAll(g => g == null);
        }

        /// <summary>这一波结束（离开战斗阶段）：尸团化墨散去，不给奖、不吐丧尸；接管的全部放回。</summary>
        internal void EndWave()
        {
            if (active != null)
            {
                active.End(ZombieModeHordeEndReason.WaveEnded, now);
                active = null;
            }
            pendingSummons.Clear();
            Combos.ReleaseAll();
            for (int i = stunned.Count - 1; i >= 0; i--) stunned[i].Member.Resume();
            stunned.Clear();
            controlled.Clear();
            knockUntil = 0f;
        }

        /// <summary>整局清理：不吐、不奖、表现全拆，接管的全部放回，排期归零。</summary>
        internal void Reset()
        {
            storm.Reset();
            if (active != null) active.Abort();
            active = null;
            Combos.Reset();
            for (int i = stunned.Count - 1; i >= 0; i--) stunned[i].Member.Resume();
            stunned.Clear();
            splitters.Clear();
            controlled.Clear();
            pendingSummons.Clear();
            bossSummonBits.Clear();
            for (int i = 0; i < tracked.Count; i++)
            {
                if (tracked[i] != null) UnityEngine.Object.Destroy(tracked[i]);
            }
            tracked.Clear();
            scratch.Clear();
            pullCandidates.Clear();
            treeX = null;
            treeZ = null;
            wave = -1;
            eventsLeft = 0;
            eventIndex = 0;
            attempts = 0;
            openerWave = false;
            lastKind = ZombieModeHordeKind.None;
            knockUntil = 0f;
        }

        // ------------------------------------------------------------------
        // HUD
        // ------------------------------------------------------------------

        internal string HudText()
        {
            ZombieModeHordeFormation f = active;
            if (f == null || f.Phase == ZombieModeHordePhase.Ended) return string.Empty;
            string name = storm.Title(L10n.T(f.NameKey));
            if (f.Gathering)
            {
                // 集结时给出打断进度：还差几只就能打散。
                return string.Format(L10n.T("BossRush_ZombieMode_Horde_HudGathering"), name)
                    + "  " + string.Format(L10n.T("BossRush_ZombieMode_Horde_HudInterrupt"), Mathf.Min(f.GatherDeaths, f.InterruptTarget), f.InterruptTarget);
            }
            int cells = Mathf.Clamp(Mathf.CeilToInt(f.Health01 * 10f), 0, 10);
            return name + "  " + new string('■', cells) + new string('□', 10 - cells);
        }

        // ------------------------------------------------------------------
        // Dev：F3 演练直接点一团 / 一招
        // ------------------------------------------------------------------

        /// <summary>Dev 演练：立刻在主角附近集结指定尸团（无视排期；手上有尸团时先散掉旧的）。</summary>
        internal bool DevForce(ZombieModeHordeKind kind)
        {
            if (active != null)
            {
                active.End(ZombieModeHordeEndReason.Aborted, now);
                active = null;
            }
            return TryStart(kind, null);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
