// ============================================================================
// ZombieModeHordeBall.cs - 尸球：几十只丧尸抱成一团朝主角滚，手脚朝外乱蹬；撞墙炸散，打核心、剥外皮都能把它拆了
// ============================================================================
// 假体路线（定稿 §8）：整团要翻滚，真身做不到。成型时到场的丧尸悄悄收走（ZombieModeRuntimeModule.HordeAbsorb，不算击杀），
//   每只留一具外形复制品（ZombieModeHordeCorpse）钉在一个会转的球心上；受击是一颗大球形受击面（ZombieModeHordeHitShell）。
//   剥落 / 炸散时复制品沿抛物线甩出去，在落点刷真丧尸（掉四成血、躺 1.2 秒再追），被打死照常计歼敌与掉落。
// 巨型（owner 2026-12-08，占屏八成）：满员半径 6.5 米。里面是烘焙尸堆（ZombieModeHordeMass，约两百具），外面贴着会蹬腿、
//   会被剥落的复制品；剥一只整团按比例缩一圈，剥光时半径 2.6 米。成型时往背离主角的方向挪 2.5 米，给起步留距离。
// 运动（§4.1）：2.2 秒内加速到 6.8 m/s，每秒最多转 42°，急弯掉速，侧闪有效；越剥越小越快；前方地上一道墨痕标出去向。
//   前方撞上官方墙层：速度 > 5 m/s 就顿 0.4 秒后炸散（算玩家躲出来的，照击溃给奖）；慢的时候贴墙滑开。
//   安全区边缘只贴着滑开，不炸散（安全区不是墙，炸在门口反而把丧尸撒进来）。
// 碾压：碰到主角 = 最大生命 70%（护甲照常减、穿甲 3）+ 往球的侧前方击飞 8 米 + 击倒 0.6 秒，球顿一下、再顺惯性直冲 1.4 秒才掉头；1.2 秒内不重复碾。
// 核心：中间一只大的，每 4 秒露出 1.2 秒（外皮张开、余烬冒出来），露出时外壳不挨打、核心挨打 ×2.5；核心血打空整团炸散。
// 剥皮：外壳每吃到「每只的血 × 0.8」的伤害掉一只。
// 分裂者召来的球：吐出来的丧尸死时再裂一小只；腐化者召来的球：炸散时落点接连爆开。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeBall : ZombieModeHordeFormation
    {
        private GameObject root;
        private Transform spinner;
        private ZombieModeHordeMass mass;
        private float massGone;
        private float nextTelegraph;
        private readonly List<ZombieModeHordeCorpse> shell = new List<ZombieModeHordeCorpse>();
        private readonly List<ZombieModeHordeCorpse> flying = new List<ZombieModeHordeCorpse>();
        private ZombieModeHordeCorpse core;
        private ZombieModeHordeHitShell outerHit;
        private ZombieModeHordeHitShell coreHit;
        private int initial;
        private int shed;
        private float perMember;
        private float damageTaken;
        private float coreLeft;
        private float coreMax;
        private bool coreKilled;
        private float radius;
        private Vector3 heading;
        private float turnRate;
        private float stopUntil;
        private float carryUntil;
        private float crashAt;
        private float nextCrush;
        private float nextEmber;
        private float trackDistance;
        private bool open;
        private bool bursting;
        private ZombieModeHordeEndReason burstReason;
        private bool volatileBurst;
        private bool splitterBurst;

        internal ZombieModeHordeBall(ZombieModeHordeRuntime runtime, Vector3 center, int planned, ZombieModeBossInstance boss)
            : base(runtime, ZombieModeHordeKind.Ball, center, planned, boss)
        {
        }

        internal override float Health01
        {
            get
            {
                if (bursting || initial <= 0) return 0f;
                float skin = shell.Count / (float)initial;
                float heart = coreMax > 0f ? coreLeft / coreMax : 1f;
                return Mathf.Clamp01(Mathf.Min(skin, heart));
            }
        }

        protected override int PlannedMasses { get { return 1; } }

        protected override List<ZombieModeHordeBody> MassBodies(int index, System.Random rng)
        {
            List<ZombieModeHordeBody> bodies = new List<ZombieModeHordeBody>(ZombieModeHordeTuning.BallMassOuter + ZombieModeHordeTuning.BallMassInner);
            ZombieModeHordeShapes.Sphere(bodies, ZombieModeHordeTuning.BallMassOuter, ZombieModeHordeTuning.BallMassInner,
                ZombieModeHordeTuning.BallGiantRadius * 0.82f, rng);
            return bodies;
        }

        protected override void OnFormed(float now)
        {
            volatileBurst = Boss != null && Boss.Kind == ZombieModeBossKind.Corruptor;
            splitterBurst = Boss != null && Boss.Kind == ZombieModeBossKind.Splitter;
            BackOff(ZombieModeHordeTuning.BallFormBackoff);
            root = new GameObject("ZombieMode_HordeBall");
            root.transform.position = Center;
            Runtime.Track(root);
            spinner = new GameObject("Spin").transform;
            spinner.SetParent(root.transform, false);

            // 离集结点最近的那只当核心。
            Members.Sort((a, b) => FlatDistance(a.Position, Center).CompareTo(FlatDistance(b.Position, Center)));
            float healthSum = 0f;
            for (int i = 0; i < Members.Count; i++)
            {
                ZombieModeHordeMember m = Members[i];
                CharacterMainControl c = m.Character;
                healthSum += c != null && c.Health != null ? c.Health.MaxHealth : 100f;
                ZombieModeHordeCorpse corpse = ZombieModeHordeCorpse.CloneFrom(c, spinner);
                if (corpse != null)
                {
                    corpse.Elite = i == 0;
                    if (corpse.Elite) core = corpse;
                    else shell.Add(corpse);
                }
                Runtime.Host.HordeAbsorb(m.Marker);
                Runtime.Forget(m);
            }
            int count = Members.Count;
            Members.Clear();
            initial = Mathf.Max(1, shell.Count);
            float average = count > 0 ? healthSum / count : 100f;
            perMember = Mathf.Max(20f, average * ZombieModeHordeTuning.BallHealthPerMemberFraction);
            coreMax = perMember * initial * ZombieModeHordeTuning.BallCoreHealthFraction;
            coreLeft = coreMax;
            radius = ZombieModeHordeRules.BallRadius(shell.Count, initial);
            mass = TakeMass(0, spinner, "Mass");
            LaySlots();

            outerHit = ZombieModeHordeHitShell.Sphere(root.transform, "Hit", radius, new Vector3(0f, radius, 0f), (d, info) => damageTaken += d);
            coreHit = ZombieModeHordeHitShell.Sphere(root.transform, "Core", ZombieModeHordeTuning.BallCoreRadius, new Vector3(0f, radius, 0f), (d, info) =>
            {
                coreLeft -= d * ZombieModeHordeTuning.BallCoreDamageMultiplier;
                if (coreLeft <= 0f) coreKilled = true;
            });
            if (coreHit != null) coreHit.Enabled = false;

            CharacterMainControl player;
            Vector3 p;
            TryPlayer(out player, out p);
            heading = Flat(p - Center);
            if (heading.sqrMagnitude < 0.01f) heading = Vector3.forward;
            heading.Normalize();
        }

        /// <summary>外皮按葵花籽球面排开，脚朝里、手脚朝外乱蹬；核心在正中，大一号。</summary>
        private void LaySlots()
        {
            int n = shell.Count;
            for (int i = 0; i < n; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / n;
                float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float a = i * 2.39996f;
                Vector3 outward = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                ZombieModeHordeCorpse c = shell[i];
                c.Slot = outward * radius * 0.86f;
                Vector3 tangent = Vector3.Cross(outward, Mathf.Abs(outward.y) > 0.9f ? Vector3.right : Vector3.up);
                c.SlotRotation = Quaternion.LookRotation(tangent, outward);
                c.Root.localPosition = c.Slot;
                c.Root.localRotation = c.SlotRotation;
                c.Root.localScale = Vector3.one * ZombieModeHordeTuning.GiantCorpseScale;
            }
            if (core != null)
            {
                core.Slot = Vector3.zero;
                core.Root.localPosition = Vector3.zero;
                core.Root.localScale = Vector3.one * ZombieModeHordeTuning.GiantCorpseScale * 1.4f;
            }
            ApplyRadius();
        }

        /// <summary>按当前半径摆球心高度、缩尸堆。</summary>
        private void ApplyRadius()
        {
            if (spinner != null) spinner.localPosition = new Vector3(0f, radius, 0f);
            if (mass != null && mass.Transform != null) mass.Transform.localScale = Vector3.one * (radius / ZombieModeHordeTuning.BallGiantRadius) * (open ? 1.08f : 1f);
        }

        protected override void TickActive(float dt, float now)
        {
            TickFlying(now);
            if (bursting)
            {
                // 尸堆在炸散的尘浪里 0.35 秒缩没（几百具没法一具具甩，甩出去的是外皮那几十具）。
                if (mass != null)
                {
                    float k = Mathf.Clamp01((massGone - now) / 0.35f);
                    if (mass.Transform != null) mass.Transform.localScale = Vector3.one * (radius / ZombieModeHordeTuning.BallGiantRadius) * k;
                    if (k <= 0f)
                    {
                        mass.Destroy();
                        mass = null;
                    }
                }
                if (flying.Count == 0 && mass == null) End(burstReason, now);
                return;
            }
            if (coreKilled)
            {
                Burst(ZombieModeHordeEndReason.Defeated, now);
                return;
            }
            if (now - FormedAt >= ZombieModeHordeTuning.BallLifetimeSeconds)
            {
                Burst(ZombieModeHordeEndReason.TimedOut, now);
                return;
            }
            if (crashAt > 0f)
            {
                if (now >= crashAt) Burst(ZombieModeHordeEndReason.Crashed, now);
                return;
            }

            // 剥皮：外壳每吃满一份掉一只，剥光就散。
            int due = ZombieModeHordeRules.PeelsDue(damageTaken, perMember, initial);
            while (shed < due && shell.Count > 0) ShedOne(now);
            if (shell.Count == 0)
            {
                Burst(ZombieModeHordeEndReason.Defeated, now);
                return;
            }

            TickCore(now);
            if (now < stopUntil) return;
            CharacterMainControl player;
            Vector3 p;
            if (!TryPlayer(out player, out p)) return;
            Roll(p, dt, now);
            // 这一帧撞墙：已经顶在墙上停住，不再碾人（墙后的人更不该挨）。
            if (crashAt > 0f) return;
            TryCrush(p, now);
        }

        private void TickCore(float now)
        {
            bool shouldOpen = ZombieModeHordeRules.BallCoreOpen(now - FormedAt);
            if (shouldOpen != open)
            {
                open = shouldOpen;
                if (outerHit != null) outerHit.Enabled = !open;
                if (coreHit != null) coreHit.Enabled = open;
                for (int i = 0; i < shell.Count; i++) shell[i].Flail(open);
                if (core != null) core.Flail(open);
                ApplyRadius();
            }
            float spread = open ? 1.2f : 1f;
            for (int i = 0; i < shell.Count; i++)
            {
                ZombieModeHordeCorpse c = shell[i];
                c.Root.localPosition = Vector3.Lerp(c.Root.localPosition, c.Slot * spread, 0.2f);
            }
            if (open && now >= nextEmber && spinner != null)
            {
                nextEmber = now + 0.25f;
                ZombieModeHordeFx.Embers(spinner.position + Random.insideUnitSphere * radius * 0.5f);
            }
        }

        private void Roll(Vector3 p, float dt, float now)
        {
            Vector3 before = heading;
            // 刚碾过人收不住：先顺着惯性冲一段再掉头，侧闪的人才有时间爬起来跑开。
            if (now >= carryUntil) heading = TurnToward(heading, p - Center, ZombieModeHordeTuning.BallTurnDegreesPerSecond, dt);
            float turned = dt > 1e-4f ? Vector3.Angle(before, heading) / dt : 0f;
            turnRate = Mathf.Lerp(turnRate, turned, Mathf.Clamp01(dt * 4f));
            float speed = ZombieModeHordeRules.BallSpeed(now - FormedAt, turnRate) * ZombieModeHordeRules.BallSpeedScale(shell.Count, initial);
            float step = speed * dt;
            if (step <= 0f) return;

            // 探测球比整颗球小得多：巨球擦着房角、栅栏滚过去是好看的，只有正面撞上整堵墙才算撞墙。
            float probe = Mathf.Min(radius * 0.45f, ZombieModeHordeTuning.BallCrashProbeRadius);
            Vector3 origin = Center + Vector3.up * Mathf.Max(probe, 1.2f);
            int wall = ZombieModeHordeRuntime.WallMask;
            RaycastHit hit = default(RaycastHit);
            bool wallHit = wall != 0 && Physics.SphereCast(origin, probe, heading, out hit, step + radius * 0.5f, wall, QueryTriggerInteraction.Ignore);
            Vector3 next = Center + heading * step;
            bool safe = Runtime.Host.HordeInsideSafeZone(next + heading * radius * 0.5f);
            bool blocked = wallHit || safe;
            if (blocked)
            {
                if (wallHit && speed > ZombieModeHordeTuning.BallCrashSpeed)
                {
                    crashAt = now + ZombieModeHordeTuning.BallCrashHitStopSeconds;
                    ZombieModeHordeFx.Shake(BestiaryHitTier.Heavy, origin, heading);
                    ZombieModeHordeFx.Hit(BestiaryHitTier.Heavy, origin);
                    for (int i = 0; i < shell.Count; i++) shell[i].Freeze();
                    return;
                }
                // 慢的时候顺着墙滑开，并且真的沿墙滚出这一步
                //（实测只改朝向不挪位置时，每帧又被转回主角方向，顶在树干后面一动不动直到寿命耗尽）。
                Vector3 normal = wallHit ? hit.normal : -heading;
                Vector3 slide = Flat(Vector3.ProjectOnPlane(heading, Flat(normal)));
                if (slide.sqrMagnitude < 0.01f) slide = Vector3.Cross(Vector3.up, Flat(normal));
                if (slide.sqrMagnitude < 0.01f) slide = Vector3.Cross(Vector3.up, heading);
                heading = slide.normalized;
                next = Center + heading * step;
                bool slideBlocked = (wall != 0 && Physics.SphereCast(origin, probe, heading, out hit, step + radius * 0.5f, wall, QueryTriggerInteraction.Ignore))
                    || Runtime.Host.HordeInsideSafeZone(next + heading * radius * 0.5f);
                if (slideBlocked)
                {
                    // 墙角两边都走不通：掉头。
                    heading = -heading;
                    return;
                }
            }

            // 贴地：从上往下找地面，找不到就不往那边滚。
            int ground = ZombieModeHordeRuntime.GroundMask | wall;
            if (ground != 0)
            {
                RaycastHit floor;
                if (!Physics.Raycast(next + Vector3.up * 2.5f, Vector3.down, out floor, 6f, ground, QueryTriggerInteraction.Ignore))
                {
                    heading = -heading;
                    return;
                }
                next.y = floor.point.y;
            }
            Center = next;
            root.transform.position = Center;
            if (spinner != null)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, heading);
                spinner.Rotate(axis, step / Mathf.Max(0.5f, radius) * Mathf.Rad2Deg, Space.World);
            }
            trackDistance += step;
            if (trackDistance >= 0.9f)
            {
                trackDistance = 0f;
                ZombieModeHordeFx.Track(Center, heading, radius * 1.1f);
            }
            // 去向墨痕：球前沿往前 7 米一道，0.45 秒一笔，侧闪的人看得出它往哪边去。
            if (now >= nextTelegraph && speed > 1.5f)
            {
                nextTelegraph = now + 0.45f;
                Vector3 front = Center + heading * (radius + 0.5f);
                ZombieModeHordeFx.Streak(front, front + heading * 7f, ZombieModeHordeFx.Blood, 0.55f);
            }
        }

        private void TryCrush(Vector3 p, float now)
        {
            if (now < nextCrush) return;
            if (Mathf.Abs(p.y - Center.y) > 3f) return;
            if (FlatDistance(p, Center) > radius + 0.5f) return;
            // 球心与主角之间隔着墙：巨球半径大，墙后的人也在半径里，但墙挡住了，碾不着。
            int wall = ZombieModeHordeRuntime.WallMask;
            if (wall != 0 && Physics.Linecast(Center + Vector3.up * 1.2f, p + Vector3.up * 1.0f, wall, QueryTriggerInteraction.Ignore)) return;
            nextCrush = now + ZombieModeHordeTuning.BallCrushCooldownSeconds;
            stopUntil = now + BestiaryHitFeel.HitStopHeavy * 2f;
            carryUntil = stopUntil + ZombieModeHordeTuning.BallCrushCarrySeconds;
            // 往球的侧前方甩，球滚过去以后要掉头才能再来（每秒最多转 70°）。
            // 实测顺着滚动方向甩：主角落在球正前方 6 米，倒地 0.6 秒，冷却一过又被碾上，70% + 70% 满血也躲不掉。
            Vector3 side = Flat(p - Center);
            side -= heading * Vector3.Dot(side, heading);
            if (side.sqrMagnitude < 0.01f) side = Vector3.Cross(Vector3.up, heading);
            Vector3 fling = (side.normalized + heading * 0.35f).normalized;
            Runtime.HitPlayer(null, p - fling, ZombieModeHordeTuning.BallCrushFraction, ZombieModeHordeTuning.BallCrushKnockMeters, 0.6f, 90f, BestiaryHitTier.Heavy,
                ZombieModeHordeTuning.HeavyArmorPiercing);
            ZombieModeHordeFx.Crushed(p, heading);
        }

        // ---------------- 剥落与炸散 ----------------

        private void ShedOne(float now)
        {
            shed++;
            // 甩出离地最高的那一只（看着就是从球顶上崩下来的）。
            int pick = 0;
            float top = float.MinValue;
            for (int i = 0; i < shell.Count; i++)
            {
                float y = shell[i].Root.position.y;
                if (y > top) { top = y; pick = i; }
            }
            ZombieModeHordeCorpse c = shell[pick];
            shell.RemoveAt(pick);
            Launch(c, now, radius + 1f, radius + 4f, 0.7f, 0f);
            ZombieModeHordeFx.Hit(BestiaryHitTier.Light, c.Root.position);
            radius = ZombieModeHordeRules.BallRadius(shell.Count, initial);
            ApplyRadius();
            ResizeHit();
            for (int i = 0; i < shell.Count; i++) shell[i].Slot = shell[i].Slot.normalized * radius * 0.86f;
        }

        private void ResizeHit()
        {
            SetSphere(outerHit, radius);
            SetSphere(coreHit, ZombieModeHordeTuning.BallCoreRadius);
        }

        private void SetSphere(ZombieModeHordeHitShell hit, float r)
        {
            if (hit == null || hit.Root == null) return;
            SphereCollider sphere = hit.Root.GetComponent<SphereCollider>();
            if (sphere == null) return;
            sphere.radius = r;
            sphere.center = new Vector3(0f, radius, 0f);
        }

        /// <summary>甩出去一具：脱离球体、沿抛物线落到 inner..outer 米外，落地刷真丧尸。</summary>
        private void Launch(ZombieModeHordeCorpse c, float now, float inner, float outer, float seconds, float delay)
        {
            if (c == null || c.Root == null) return;
            Vector3 from = c.Root.position;
            c.Root.SetParent(root != null ? root.transform.parent : null, true);
            Vector3 dir = Flat(from - Center);
            if (dir.sqrMagnitude < 0.01f) dir = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
            Vector3 raw = Center + dir.normalized * Random.Range(inner, outer);
            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 anchor = player != null ? player.transform.position : Center;
            Vector3 resolved;
            Vector3 landing = SpawnPositionHelper.TryResolveReachableFrom(raw, anchor, 2.5f, 0f, out resolved) ? resolved : Center;
            c.Flight = new ZombieModeHordeArc(from, landing, 1.4f + radius * 0.3f, now + delay, seconds);
            c.Flail(true);
            flying.Add(c);
        }

        private void TickFlying(float now)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                ZombieModeHordeCorpse c = flying[i];
                if (c.Root == null)
                {
                    flying.RemoveAt(i);
                    continue;
                }
                if (now < c.Flight.Start) continue;
                c.Root.position = c.Flight.At(now);
                c.Root.rotation = Quaternion.LookRotation(c.Flight.Heading) * Quaternion.Euler(Mathf.Lerp(0f, 80f, c.Flight.Progress(now)), 0f, 0f);
                if (!c.Flight.Done(now)) continue;
                flying.RemoveAt(i);
                Vector3 at = c.Flight.To;
                c.Destroy();
                ZombieModeHordeFx.Impact(at, 1.2f);
                Runtime.SpawnEjected(at, 1.2f, splitterBurst);
                if (volatileBurst && bursting)
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    float max = player != null && player.Health != null ? player.Health.MaxHealth : 0f;
                    Runtime.Host.HordeDamagePlayer(null, at, ZombieModeHordeTuning.IgniteBlastRadius * 0.6f,
                        ZombieModeHordeRules.PlayerDamage(max, ZombieModeHordeTuning.IgniteFraction * 0.4f));
                    if (!Active) return; // 主角阵亡会同步清空飞行列表。
                    ZombieModeHordeFx.Burst(at, 1.6f);
                }
            }
        }

        private void Burst(ZombieModeHordeEndReason reason, float now)
        {
            if (bursting) return;
            bursting = true;
            burstReason = reason;
            Vector3 at = Center + Vector3.up * radius * 0.5f;
            ZombieModeHordeFx.Burst(Center, radius * 1.6f);
            ZombieModeHordeFx.Shake(BestiaryHitTier.Heavy, at, Vector3.down);
            if (outerHit != null) outerHit.Dispose();
            if (coreHit != null) coreHit.Dispose();
            outerHit = null;
            coreHit = null;
            // 腐化者的球：落点一个接一个爆（间隔约 0.3 秒）。
            float stagger = volatileBurst ? ZombieModeHordeTuning.IgniteChainDelaySeconds : 0.04f;
            for (int i = 0; i < shell.Count; i++) Launch(shell[i], now, radius * 0.5f, radius + 5f, 0.6f, i * stagger * (volatileBurst ? 1f : 0.5f));
            shell.Clear();
            if (core != null)
            {
                Launch(core, now, 1f, 3f, 0.5f, 0f);
                core = null;
            }
            massGone = now + 0.35f;
            ZombieModeHordeFx.Debris("chunk_flesh", at, 18, radius, 9f);
        }

        protected override void OnEnd(ZombieModeHordeEndReason reason, float now)
        {
            DestroyAll();
        }

        protected override void OnAbort()
        {
            DestroyAll();
        }

        private void DestroyAll()
        {
            if (outerHit != null) outerHit.Dispose();
            if (coreHit != null) coreHit.Dispose();
            outerHit = null;
            coreHit = null;
            for (int i = 0; i < flying.Count; i++) flying[i].Destroy();
            flying.Clear();
            for (int i = 0; i < shell.Count; i++) shell[i].Destroy();
            shell.Clear();
            if (core != null) core.Destroy();
            core = null;
            if (mass != null) mass.Destroy();
            mass = null;
            if (root != null) Object.Destroy(root);
            root = null;
        }
    }
}
