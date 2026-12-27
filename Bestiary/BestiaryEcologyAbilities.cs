// ============================================================================
// BestiaryEcologyAbilities.cs - 习性层的另一半：60 个家族各自的专属招式怎么放、怎么结算、怎么还原
// ============================================================================
// 招式表与纯判据在 BestiaryAbilityRules.cs，表现在特效库 Bestiary/Fx/；这里是 BestiaryEcology 的 partial，
//   打到人怎么结算、减速与加成、正面减伤 / 护盾、关闭与小工具在 BestiaryEcologyAbilityEffects.cs（同一 partial，按行数预算拆开）；
//   和逃跑 / 拾尸 / 捕猎共用登记的 members、AiOf、感知的先存后写（SuppressPerception / RestorePerception）。
// 接线（BestiaryEcology.cs 里各一行）：OnSpawned → AbilitySpawned；Forget → AbilityRelease；MemberDown → AbilityDown；
//   TickMember 在逃跑 / 拾尸计时之前 → TickAbility（伏击潜伏中返回 true，不起逃跑 / 捕猎 / 拾尸）；ReactToHurt → AbilityHurt；
//   OnMemberHurt → AbilityStruck（成员打成员时的命中附带）；Tick → WatchPlayer；Dispose 一开始 → AbilityDispose。
//   BestiaryRaid 每帧调 Frame（预警进度、抛物飞行、区域结算、冲撞贴身、护盾、现身动画、减速与加成到期）。
// 只改百兽志成员自己的官方东西：AI 字段一律经 AiOf(成员) 取的 ai 写；移速 / 伤害加成挂在成员自己的 CharacterItem 上（官方运行时修饰，
//   不进存档）；伏击时把成员自己的官方模型根（characterModel）沉到地下、现身时升回 Vector3.zero（官方只在换模型时写它）。
// 打到谁：玩家（Tick 交来的那个）与登记的成员，按官方 Team.IsEnemy 判敌我；不碰官方角色名单。玩家的减速挂在玩家 CharacterItem 上，
//   同一个人只取最强的一份（MergeSlow）、到点摘掉，出击关闭时全部摘掉（Dispose），不会带回基地。
// 正面减伤 / 护盾经 ReceiverDamageScaling（DamageReceiver.Hurt 前缀，倍率只许 [0,1]）登记成员自己的 mainDamageReceiver，
//   倒下、注销、关闭与 BestiaryMember.OnDestroy 都撤销。命中附带订阅玩家官方 Health 的实例事件 OnHurtEvent：
//   只有本趟有命中附带家族才订阅，换人时先退订旧的，关闭时退订；转发整体 try/catch（官方广播不逐订阅者隔离）。
// 性能（§4.12）：只有离玩家 ActiveRadius 内、醒着的成员每秒判一次；预警、抛物、区域、减速都在构造时建好的定长池子里，
//   Frame 在池子全空、没有成员在冲撞 / 现身 / 护盾 / 加成时只做四次整数判断就返回；区域结算按各自间隔扫玩家与成员（十来个）。
//   不做场景查找、不用反射；放招时才建表现对象（BestiaryAbilityFx 各自退场销毁）。
// 宿主防崩（§4.7）：每个池子条目、每个成员的处理各自 try/catch，只记一次 Dev 日志。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace BossRush
{
    /// <summary>一次预警中的落招 / 一枚飞行中的抛物（池化）。</summary>
    internal sealed class BestiaryAbilityCast
    {
        internal bool Live, FromDeath, IsLob, Resolving, TravelBreach;
        internal BestiaryAbility A;
        internal BestiaryMember Owner;
        internal CharacterMainControl Source, Target;
        internal Teams Team;
        internal float Start, End;
        internal BestiaryMight Might;
        internal Vector3 From, To;
        internal BestiaryFxTelegraph Telegraph;
        internal BestiaryFxLob Lob;
    }

    /// <summary>一块持续区域：落地的火油 / 胶带 / 酸液、跟着成员走的光环、伏击痕迹、谷粒诱饵、照明弹（池化）。Shown 见 ShowArea：联机队友看不见的不伤队友。</summary>
    internal sealed class BestiaryAbilityArea
    {
        internal bool Live, Effects, Shown;
        internal BestiaryAbility A;
        internal BestiaryMember Follow;
        internal CharacterMainControl Source, LairVictim;
        internal Teams Team;
        internal float Radius, Until, NextTick;
        internal BestiaryMight Might;
        internal Vector3 Center;
        internal BestiaryFxField Fx;
    }

    /// <summary>一个被减速的人（玩家或成员）：挂着的比例、截止时刻与官方修饰记录（池化，记录列表复用）。</summary>
    internal sealed class BestiarySlowed
    {
        internal CharacterMainControl Who;
        internal float Amount, Until;
        internal readonly List<BossRushStatModifierRecord> Records = new List<BossRushStatModifierRecord>(2);
    }

    internal sealed partial class BestiaryEcology
    {
        private const string StatWalk = "WalkSpeed", StatRun = "RunSpeed", StatGun = "GunDamageMultiplier", StatMelee = "MeleeDamageMultiplier";
        private const string ModifierContext = "Bestiary ability";
        /// <summary>伏击时官方模型根沉到地下多深、现身时几秒升回原位。</summary>
        private const float SinkDepth = 3f, RiseSeconds = 0.45f;
        /// <summary>落点与区域只打这个高度差以内的人（不隔层打）。</summary>
        private const float VerticalReach = 2.5f;
        /// <summary>伏击痕迹与谷粒诱饵的表现半径。</summary>
        private const float TelltaleRadius = 1.2f;

        private readonly BestiaryAbilityCast[] casts = NewPool<BestiaryAbilityCast>(BestiaryAbilityRules.MaxCasts);
        private readonly BestiaryAbilityArea[] areas = NewPool<BestiaryAbilityArea>(BestiaryAbilityRules.MaxFields);
        private readonly BestiarySlowed[] slows = NewPool<BestiarySlowed>(BestiaryAbilityRules.MaxSlows);
        private readonly int[] abilityUses = new int[(int)BestiaryAbilityKind.Spill + 1];
        private int liveCasts, liveAreas, liveSlows, abilitySalt;
        /// <summary>有成员在冲撞、现身、开护盾或挂着加成：Frame 要扫成员（扫完没有了就清掉）。</summary>
        private bool frameMembers;
        private Health watchedHealth;
        private CharacterMainControl watchedPlayer;
        private UnityAction<DamageInfo> playerHurtHandler;

        /// <summary>出击每秒交来（官方时段，Dev 场景可覆盖）：入夜狂暴用。</summary>
        internal bool AtNight;

        private static T[] NewPool<T>(int size) where T : new()
        {
            var pool = new T[size];
            for (int i = 0; i < size; i++) pool[i] = new T();
            return pool;
        }

        /// <summary>构造时调：每个家族下标对应的招式（数据表的 ability），以及本趟有没有命中附带家族（决定要不要订阅玩家挨打）。</summary>
        private static BestiaryAbility[] AbilitiesOf(IList<BestiaryFamily> families, out bool anyOnHit)
        {
            var result = new BestiaryAbility[families.Count];
            anyOnHit = false;
            for (int i = 0; i < families.Count; i++)
            {
                BestiaryAbility a = BestiaryAbilityRules.Find(families[i].Ability);
                result[i] = a;
                if (a != null && a.Kind == BestiaryAbilityKind.OnHit) anyOnHit = true;
            }
            return result;
        }

        // ---------------- 登记 / 注销 / 倒下 ----------------

        private void AbilitySpawned(BestiaryMember m, float now)
        {
            m.Team = m.Character.Team;
            if (IsUnhatchedEgg(m)) return;
            // 巢穴主裂出来的小块只会扑咬，不会它的招。
            BestiaryAbility a = m.Mech != null && m.Mech.Generation > 0 ? null : abilityOf[m.FamilyIndex];
            m.Ability = a;
            if (a == null) return;
            m.AbilityReadyAt = now + BestiaryAbilityRules.FirstReadySeconds;
            if (a.Kind == BestiaryAbilityKind.Guard) RegisterGuard(m);
            else if (a.Kind == BestiaryAbilityKind.Ambush && (m.Mech == null || m.Mech.Brood != BestiaryBroodKind.Egg)) StartAmbush(m, a, now);
        }

        /// <summary>注销或倒下：取消它正在预警的落招、收掉跟着它的区域、升回模型、摘掉加成、撤销减伤登记、收护盾。抛出去的抛物照样落地。</summary>
        private void AbilityRelease(BestiaryMember m, bool dying)
        {
            for (int i = 0; i < casts.Length; i++)
            {
                BestiaryAbilityCast c = casts[i];
                if (c.Live && !c.IsLob && !c.FromDeath && ReferenceEquals(c.Owner, m)) CancelCast(c);
            }
            DropAura(m, 0.5f);
            Unsink(m);
            m.Dormant = false;
            m.RushPhase = 0;
            m.RushTarget = null;
            m.VanishUntil = 0f;
            m.VanishTarget = null;
            EndBoost(m);
            UnregisterGuard(m);
            BestiaryFxShield shield = m.ShieldFx;
            m.ShieldFx = null;
            m.ShieldUntil = 0f;
            if (shield != null)
            {
                if (dying) shield.Break();
                else shield.Cancel();
            }
        }

        /// <summary>倒下：蜂群这类光环在原地再留一会儿；亡语落招在尸体处预警后爆发。</summary>
        private void AbilityDown(BestiaryMember m, Vector3 at, float now)
        {
            BestiaryAbility a = m.Ability;
            BestiaryAbilityArea aura = m.Aura;
            if (a != null && a.Linger > 0f && aura != null && aura.Live && ReferenceEquals(aura.Follow, m))
            {
                aura.Follow = null;
                aura.Center = at;
                aura.Until = now + a.Linger;
                m.Aura = null;
            }
            AbilityRelease(m, true);
            if (a != null && a.Kind == BestiaryAbilityKind.Strike && a.Trigger == BestiaryAbilityTrigger.Death && StartStrike(m, a, at, a.Warn, now, true, null))
                Used(m, a);
        }

        // ---------------- 每秒一次（TickMember 调，成员醒着时） ----------------

        /// <summary>返回 true 表示成员在伏击潜伏中：只按住不动，这一秒不起逃跑 / 捕猎 / 拾尸。</summary>
        private bool TickAbility(BestiaryMember m, AICharacterController ai, Vector3 pos, bool hasPlayer, Vector3 at, float now)
        {
            BestiaryAbility a = m.Ability;
            if (a == null) return false;
            if (m.Dormant)
            {
                HoldAmbush(m, ai);
                if (hasPlayer && Team.IsEnemy(m.Team, player.Team) && HorizontalD2(pos, at) < a.Range * a.Range) Emerge(m, a, null, now);
                return m.Dormant;
            }
            bool near = hasPlayer && HorizontalD2(pos, at) <= BestiaryAbilityRules.ActiveRadius * BestiaryAbilityRules.ActiveRadius;
            if (a.Kind == BestiaryAbilityKind.Aura && a.Trigger == BestiaryAbilityTrigger.Passive)
            {
                if (near) EnsureAura(m, a, now);
                else DropAura(m, 0.6f);
                return false;
            }
            if (!near) return false;
            switch (a.Kind)
            {
                case BestiaryAbilityKind.OnHit:
                case BestiaryAbilityKind.Guard:
                case BestiaryAbilityKind.Ambush:
                case BestiaryAbilityKind.Aura:
                case BestiaryAbilityKind.Spill:
                    return false;
            }
            if (a.Trigger == BestiaryAbilityTrigger.FirstHurt || a.Trigger == BestiaryAbilityTrigger.Hurt || a.Trigger == BestiaryAbilityTrigger.Death)
                return false;
            bool engaged;
            CharacterMainControl target = TargetOf(m, ai, out engaged);
            var s = new BestiaryTriggerInput
            {
                HasTarget = target != null,
                Engaged = engaged,
                // 巢穴主贴到脸上也照样出招：隔开一段才放的规矩只管普通家族，不然贴着它打就不还手。
                TargetDistance2 = target == null ? float.MaxValue : Mathf.Max(HorizontalD2(pos, target.transform.position),
                    m.LairRadius > 0f ? BestiaryAbilityRules.MinCastRange * BestiaryAbilityRules.MinCastRange : 0f),
                Fleeing = m.Mode == BestiaryEcoMode.Flee,
                Night = AtNight,
                Crowd = a.Trigger == BestiaryAbilityTrigger.Crowd ? CountCrowd(m, pos) : 0,
            };
            if (a.Kind == BestiaryAbilityKind.Frenzy && a.Trigger != BestiaryAbilityTrigger.Near)
            {
                HoldFrenzy(m, a, BestiaryAbilityRules.Triggered(a, s), pos, now);
                return false;
            }
            if (!BestiaryAbilityRules.Ready(m.AbilityReadyAt, now) || m.RushPhase != 0 || m.ShieldUntil > 0f || m.VanishUntil > 0f) return false;
            if (!BestiaryAbilityRules.Triggered(a, s)) return false;
            if (TryCast(m, ai, a, target, pos, now))
            {
                m.AbilityReadyAt = now + a.Cooldown;
                Used(m, a);
            }
            return false;
        }

        /// <summary>按类别放出去；放不出去（池子满、没有手下、找不到闪现落点）返回 false，不进冷却。</summary>
        private bool TryCast(BestiaryMember m, AICharacterController ai, BestiaryAbility a, CharacterMainControl target, Vector3 pos, float now)
        {
            Vector3 tp = target.transform.position;
            switch (a.Kind)
            {
                case BestiaryAbilityKind.Strike: return CastStrike(m, a, target, pos, tp, now);
                case BestiaryAbilityKind.Field: return StartStrike(m, a, tp, a.Warn, now, false, target);
                case BestiaryAbilityKind.Lob:
                case BestiaryAbilityKind.Flare: return CastLob(m, a, target, pos, tp, now);
                case BestiaryAbilityKind.Rush: return StartRush(m, a, target, pos, tp, now);
                case BestiaryAbilityKind.Frenzy:
                    ApplyBoost(m, a.Speed, a.Power, now + a.BoostSeconds);
                    BestiaryAbilityFx.FrenzyFlare(pos, a.Style);
                    return true;
                case BestiaryAbilityKind.Command: return Command(m, a, target, pos, now);
                case BestiaryAbilityKind.Blink: return BlinkOrVanish(m, ai, a, target, pos, now);
                case BestiaryAbilityKind.Alarm: return Alarm(m, a, target, pos, now);
                case BestiaryAbilityKind.Shield: return StartShield(m, a, pos, now);
            }
            return false;
        }

        // ---------------- 挨打（ReactToHurt 一开始调） ----------------

        private void AbilityHurt(BestiaryMember m, CharacterMainControl attacker, bool real, float now)
        {
            BestiaryAbility a = m.Ability;
            if (a == null) return;
            if (m.Dormant) Emerge(m, a, attacker, now);
            if (!real) return;
            bool first = !m.FirstHurtUsed;
            m.FirstHurtUsed = true;
            // 和每秒判的招式走同一个纯判据（回归夹具测的就是它）：firstHurt 只认第一次，hurt 每次都认、另受冷却限制。
            var s = new BestiaryTriggerInput { FirstHurt = first, HurtNow = true };
            if (!BestiaryAbilityRules.Triggered(a, s)) return;
            if (a.Trigger == BestiaryAbilityTrigger.Hurt && !BestiaryAbilityRules.Ready(m.AbilityReadyAt, now)) return;
            CharacterMainControl c = m.Character;
            if (!c.gameObject.activeInHierarchy) return;
            Vector3 pos = c.transform.position;
            bool done = false;
            switch (a.Kind)
            {
                case BestiaryAbilityKind.Field:
                    done = CreateArea(a, m.Team, c, MightOf(m), pos, a.Radius, null, now + a.Duration, false, now) != null;
                    break;
                case BestiaryAbilityKind.Aura:
                    done = EnsureAura(m, a, now);
                    break;
                case BestiaryAbilityKind.Spill:
                    done = Spill(m, a, pos, now);
                    break;
                case BestiaryAbilityKind.Shield:
                    done = m.ShieldUntil <= 0f && StartShield(m, a, pos, now);
                    break;
                case BestiaryAbilityKind.Blink:
                {
                    AICharacterController ai = AiOf(m);
                    CharacterMainControl from = attacker != null ? attacker : player;
                    done = ai != null && from != null && m.VanishUntil <= 0f && BlinkOrVanish(m, ai, a, from, pos, now);
                    break;
                }
            }
            if (!done) return;
            m.AbilityReadyAt = now + a.Cooldown;
            Used(m, a);
        }

        // ---------------- 命中附带 ----------------

        /// <summary>OnMemberHurt 调：打它的是有命中附带的成员时，在它身上附带减速 / 状态。</summary>
        private void AbilityStruck(BestiaryMember victim, DamageInfo info, float now)
        {
            if (info.isFromBuffOrEffect || info.fromCharacter == null || victim.Down) return;
            BestiaryMember attacker = MemberOf(info.fromCharacter);
            if (attacker != null && !ReferenceEquals(attacker, victim)) ApplyOnHit(attacker, victim.Character, now);
        }

        /// <summary>Tick 调：本趟有命中附带家族时订阅玩家官方 Health 的挨打事件；换了人先退订旧的。幂等。</summary>
        private void WatchPlayer(CharacterMainControl p)
        {
            if (!watchPlayerHits) return;
            Health h = p != null ? p.Health : null;
            if (ReferenceEquals(h, watchedHealth)) return;
            UnwatchPlayer();
            if (h == null || h.OnHurtEvent == null) return;
            if (playerHurtHandler == null) playerHurtHandler = OnPlayerHurt;
            h.OnHurtEvent.AddListener(playerHurtHandler);
            watchedHealth = h;
            watchedPlayer = p;
        }

        private void UnwatchPlayer()
        {
            Health h = watchedHealth;
            watchedHealth = null;
            watchedPlayer = null;
            if (h == null) return;
            try
            {
                if (h.OnHurtEvent != null) h.OnHurtEvent.RemoveListener(playerHurtHandler);
            }
            catch (Exception) { /* 宿主防崩：官方对象半销毁时退订失败不影响任何东西 */ }
        }

        private void OnPlayerHurt(DamageInfo info)
        {
            try
            {
                if (disposed || info.isFromBuffOrEffect || info.fromCharacter == null || watchedPlayer == null) return;
                BestiaryMember attacker = MemberOf(info.fromCharacter);
                if (attacker != null) ApplyOnHit(attacker, watchedPlayer, Time.time);
                if (attacker != null) MechanicPlayerHit(attacker, watchedPlayer, Time.time);
                if (attacker != null) NotePlayerHit(info);
            }
            catch (Exception e) { WarnOnce("命中附带", e); }
        }

        private void ApplyOnHit(BestiaryMember attacker, CharacterMainControl victim, float now)
        {
            BestiaryAbility a = attacker.Ability;
            if (a == null || a.Kind != BestiaryAbilityKind.OnHit || attacker.Down || now < attacker.OnHitReadyAt || victim == null) return;
            Health h = victim.Health;
            if (h == null || h.IsDead) return;
            attacker.OnHitReadyAt = now + a.Cooldown;
            if (a.Buff != BestiaryAbilityBuff.None && UnityEngine.Random.value < a.BuffChance) AddBuff(victim, a.Buff, attacker.Character);
            if (a.Slow > 0f) ApplySlow(victim, a.Slow, now + a.SlowSeconds, now);
            BestiaryAbilityFx.HitPuff(victim.transform.position + Vector3.up, a.Style);
            Used(attacker, a);
        }

        // ---------------- 落招与抛物 ----------------

        private bool CastStrike(BestiaryMember m, BestiaryAbility a, CharacterMainControl target, Vector3 pos, Vector3 tp, float now)
        {
            Vector3 center;
            if (a.Id == BestiaryLairRules.MudBreachAbility && m.LairRadius > 0f && m.Body is BestiaryBody) return Surge(m, a, target, pos, tp, now);
            if (a.Center == BestiaryStrikeCenter.Target) center = tp;
            else if (a.Center == BestiaryStrikeCenter.Self) center = pos;
            else center = pos + FlatDirection(pos, tp, m.Character) * (a.Radius * 0.9f);
            abilitySalt++;
            int made = 0;
            CharacterMainControl link = target;
            bool chain = a.Id == BestiaryLairRules.ChainLightningAbility;
            for (int k = 0; k < a.Count; k++)
            {
                float dx, dz;
                BestiaryAbilityRules.StaggerOffset(seed, abilitySalt, k, out dx, out dz);
                float warn = a.Warn + k * BestiaryAbilityRules.StaggerSeconds;
                // 连锁闪电：第一下劈盯着的人，之后一个接一个跳到附近别的敌人身上；没人可跳了就在原地乱劈。
                CharacterMainControl next = chain && k > 0 && link != null ? NextInChain(m, target, link) : null;
                if (chain && k > 0) link = next;
                if (next != null)
                {
                    center = next.transform.position;
                    dx = dz = 0f;
                }
                // 引雷桩（PC1）：落雷这一道落在桩 8 米内就改劈桩（BestiaryWards.BoltPoint；不是落雷或没有桩时原样返回）。
                if (StartStrike(m, a, BestiaryWards.BoltPoint(a, new Vector3(center.x + dx, center.y, center.z + dz), warn), warn, now, false, next != null ? next : target)) made++;
            }
            if (made == 0) return false;
            if (a.Root) ApplyBoost(m, -BestiaryAbilityRules.RootSlow, 0f, now + a.Warn);
            return true;
        }

        /// <summary>开始一次预警（落招、落在目标脚下的区域、护盾结束放电、亡语）：地面符环从中心长满，到点在锁定的落点结算。</summary>
        private bool StartStrike(BestiaryMember m, BestiaryAbility a, Vector3 center, float warn, float now, bool fromDeath,
            CharacterMainControl target, bool travelBreach = false)
        {
            BestiaryAbilityCast c = AllocCast();
            if (c == null) return false;
            c.FromDeath = fromDeath;
            c.IsLob = false;
            c.TravelBreach = travelBreach;
            c.A = a;
            c.Owner = m;
            c.Source = fromDeath || m.Character == null ? null : m.Character;
            c.Target = target;
            c.Team = m.Team;
            c.Might = MightOf(m);
            c.Start = now;
            c.End = now + Mathf.Max(0.05f, warn);
            c.To = center;
            c.Telegraph = BestiaryFxTelegraph.Create(center, BestiaryAbilityRules.CastRadius(a), a.Style);
            ShowTelegraph(center, BestiaryAbilityRules.CastRadius(a), a.Style, c.End - now);
            if (travelBreach && m.Body is BestiaryBody body) body.BeginBreach(center);
            return true;
        }

        private bool CastLob(BestiaryMember m, BestiaryAbility a, CharacterMainControl target, Vector3 pos, Vector3 tp, float now)
        {
            BestiaryBody body = m.Body as BestiaryBody;
            // 培养舱：隔一阵不喷了，沉进地里从脚底下冒出来。
            if (a.Id == BestiaryLairRules.VatSprayAbility && body != null && m.LairRadius > 0f && now >= m.SurgeReadyAt
                && Surge(m, BestiaryMechanicJudge.VatSurge, target, pos, tp, now))
            {
                m.SurgeReadyAt = now + BestiaryLairRules.SurgeEvery;
                return true;
            }
            Vector3 from = pos + Vector3.up * 1.3f;
            bool throwsStone = a.Id == BestiaryLairRules.PumiceTossAbility;
            if (throwsStone && (body == null || !body.TryPumiceOrigin(out from))) return false;
            float flight = BestiaryAbilityRules.LobFlight(Mathf.Sqrt(HorizontalD2(pos, tp)), a.Velocity);
            Vector3 v = target.Velocity;
            float lx, lz;
            BestiaryAbilityRules.LeadPoint(tp.x, tp.z, v.x, v.z, flight, out lx, out lz);
            BestiaryAbilityCast c = AllocCast();
            if (c == null) return false;
            c.FromDeath = false;
            c.IsLob = true;
            c.A = a;
            c.Owner = m;
            c.Source = m.Character;
            c.Target = target;
            c.Team = m.Team;
            c.Might = MightOf(m);
            c.Start = now;
            c.End = now + flight;
            c.From = from;
            c.To = new Vector3(lx, tp.y, lz);
            c.Lob = BestiaryFxLob.Create(c.From, a.Style, throwsStone ? body : null, a.Id);
            if (throwsStone && c.Lob == null) { CancelCast(c); return false; }
            c.Telegraph = BestiaryFxTelegraph.Create(c.To, a.Radius, a.Style);
            ShowTelegraph(c.To, a.Radius, a.Style, flight);
            if (body != null) body.Strike(now);   // 大型怪抛物：出手那一下整个身子甩出去
            return true;
        }

        private BestiaryAbilityCast AllocCast()
        {
            for (int i = 0; i < casts.Length; i++)
            {
                if (casts[i].Live) continue;
                casts[i].Live = true;
                liveCasts++;
                return casts[i];
            }
            return null;
        }

        private void CancelCast(BestiaryAbilityCast c)
        {
            if (!c.Live || c.Resolving) return;
            try
            {
                if (c.Telegraph != null) c.Telegraph.Cancel();
                if (c.Lob != null) c.Lob.Cancel();
                if (c.TravelBreach && c.Owner != null && c.Owner.Body is BestiaryBody body) body.EndBreach(false);
            }
            finally { ReleaseCast(c); }
        }

        private void ReleaseCast(BestiaryAbilityCast c)
        {
            c.Live = false;
            liveCasts--;
            c.Telegraph = null;
            c.Lob = null;
            c.TravelBreach = false;
            c.Owner = null;
            c.Source = null;
            c.Target = null;
            c.A = null;
        }

        /// <summary>预警到点 / 抛物落地：落招在锁定的落点结算；区域与抛物（区域型）在落点放一块区域；照明弹叫附近同阵营的同伴。</summary>
        private void ResolveCast(BestiaryAbilityCast c, float now)
        {
            BestiaryAbility a = c.A;
            if (c.TravelBreach && (c.Owner == null || !(c.Owner.Body is BestiaryBody body) || !body.EndBreach(true)))
            {
                if (c.Telegraph != null) c.Telegraph.Cancel();
                return;
            }
            if (c.Lob != null) c.Lob.Land();
            CharacterMainControl lairVictim = !c.FromDeath && c.Owner != null && (c.Owner.LairRadius > 0f || c.Owner.LairLeader != null) ? c.Target : null;
            if (a.Kind == BestiaryAbilityKind.Flare)
            {
                if (c.Telegraph != null) c.Telegraph.Cancel();
                CreateArea(a, c.Team, null, default(BestiaryMight), c.To, a.Radius, null, now + a.Duration, false, now);
                if (c.Target != null) Rally(c.Owner, c.Team, c.To, BestiaryAbilityRules.FlareRally, c.Target);
            }
            else if (a.Kind == BestiaryAbilityKind.Field || a.Kind == BestiaryAbilityKind.Command || (a.Kind == BestiaryAbilityKind.Lob && a.Then == BestiaryLobThen.Field))
            {
                // 号令附带的区域（开闸放水）也走这里：半径是 Area，不是叫手下的 Radius。
                if (c.Telegraph != null) c.Telegraph.Cancel();
                BestiaryAbilityArea field = CreateArea(a, c.Team, c.Source, c.Might, c.To, BestiaryAbilityRules.CastRadius(a),
                    null, now + a.Duration, false, now);
                if (field != null) field.LairVictim = lairVictim;
                BigBodyStrike(c, false, now);
            }
            else
            {
                if (c.Telegraph != null) c.Telegraph.Fire();
                else BestiaryFxTelegraph.Landed(c.To, a.Radius, (int)a.Style);
                BigBodyStrike(c, true, now);   // 先放落地冲击，命中主角的重招震屏在 0.15 秒内与它合并
                HitArea(a, c.Team, c.Source, c.Might, c.To, a.Radius, true, now, lairVictim);
                if (ReferenceEquals(a, BestiaryMechanicJudge.ExplodeStrike)) // 6.14「自爆」炸开那一瞬
                    BestiaryHitFeel.Play(BestiaryHitScene.SplitExplodeDeath, BestiaryHitTier.Medium, c.To + Vector3.up * 0.5f, Vector3.up,
                        BestiaryHitMaterial.Flesh, null, null, null);
            }
        }

        /// <summary>
        /// 大型怪（自制身体：巢穴主、红月史莱姆等）的招到点（owner 2026-12-02「出招要有力量感」）：落招这一下身体从蓄力姿态甩出去
        /// （抛物在出手时已甩过）；landing 时在落点补落地冲击（巢穴主重档留裂痕，其余中档）。亡语与没有自制身体的不演。
        /// </summary>
        private void BigBodyStrike(BestiaryAbilityCast c, bool landing, float now)
        {
            if (c.FromDeath) return;
            BestiaryMember m = c.Owner;
            BestiaryBody body = m != null ? m.Body as BestiaryBody : null;
            if (body == null) return;
            if (!c.IsLob) body.Strike(now);
            if (landing) BestiaryHitFeel.PlayLanding(c.To, c.A.Radius, c.A.Style, families[m.FamilyIndex].Slot == BestiarySlot.Lair, now);
        }

        // ---------------- 区域与光环 ----------------

        /// <summary>
        /// 放一块区域；follow 不为空时跟着那个成员走（光环 / 伏击痕迹）。effects 为 false 的只有表现（伏击痕迹、谷粒诱饵、照明弹）。
        /// 池子满了返回 null。
        /// </summary>
        private BestiaryAbilityArea CreateArea(BestiaryAbility a, Teams team, CharacterMainControl source, BestiaryMight might, Vector3 center, float radius,
            BestiaryMember follow, float until, bool quiet, float now)
        {
            BestiaryAbilityArea s = null;
            for (int i = 0; i < areas.Length; i++)
            {
                if (areas[i].Live) continue;
                s = areas[i];
                break;
            }
            if (s == null) return null;
            liveAreas++;
            s.Live = true;
            s.A = a;
            s.Team = team;
            s.Source = source;
            s.Might = might;
            s.Center = center;
            s.Radius = radius;
            s.Follow = follow;
            s.Until = until;
            s.NextTick = now + 0.1f;
            s.Effects = !quiet && (a.Damage > 0f || a.Slow > 0f || a.Buff != BestiaryAbilityBuff.None || a.Pull != 0f)
                && a.Kind != BestiaryAbilityKind.Flare && a.Kind != BestiaryAbilityKind.Spill;
            s.Fx = BestiaryFxField.Create(center, radius, a.Style);
            if (quiet && s.Fx != null) s.Fx.SetStrength(BestiaryAbilityRules.AmbushTelltale);
            s.Shown = ShowArea(center, radius, a.Style, follow, quiet, until - now);
            return s;
        }

        private void RetireArea(BestiaryAbilityArea s, float fade)
        {
            if (!s.Live) return;
            s.Live = false;
            liveAreas--;
            BestiaryFxField fx = s.Fx;
            s.Fx = null;
            s.Follow = null;
            s.Source = null;
            s.LairVictim = null;
            s.A = null;
            if (fx != null) fx.Retire(fade);
        }

        /// <summary>光环：已经开着就不再开。一直开的光环由每秒判断在 ActiveRadius 内开、出了收；挨打才开的开到 Duration（0 表示到倒下）。</summary>
        private bool EnsureAura(BestiaryMember m, BestiaryAbility a, float now)
        {
            BestiaryAbilityArea s = m.Aura;
            if (s != null && s.Live && ReferenceEquals(s.Follow, m)) return true;
            float until = a.Trigger == BestiaryAbilityTrigger.Passive || !(a.Duration > 0f) ? float.MaxValue : now + a.Duration;
            CharacterMainControl c = m.Character;
            m.Aura = CreateArea(a, m.Team, c, MightOf(m), c.transform.position, a.Radius, m, until, false, now);
            return m.Aura != null;
        }

        private void DropAura(BestiaryMember m, float fade)
        {
            BestiaryAbilityArea s = m.Aura;
            m.Aura = null;
            if (s != null && s.Live && ReferenceEquals(s.Follow, m)) RetireArea(s, fade);
        }

        /// <summary>撒粮：地上一片谷粒（诱饵，不伤人），尸体缓冲里记一处让拾荒的同伴过来；自己趁机加速。</summary>
        private bool Spill(BestiaryMember m, BestiaryAbility a, Vector3 pos, float now)
        {
            BestiaryAbilityFx.Spill(pos);
            CreateArea(a, m.Team, null, default(BestiaryMight), pos, a.Radius, null, now + a.Duration, false, now);
            corpses.Add(pos.x, pos.y, pos.z, now);
            ApplyBoost(m, a.Speed, 0f, now + a.BoostSeconds);
            return true;
        }

        // ---------------- 扑击 / 狂暴 / 号令 / 警报 / 闪现 / 护盾 ----------------

        private bool StartRush(BestiaryMember m, BestiaryAbility a, CharacterMainControl target, Vector3 pos, Vector3 tp, float now)
        {
            m.RushPhase = 1;
            m.RushPhaseUntil = now + a.Warn;
            m.RushTarget = target;
            m.RushHit = false;
            m.RushAbility = a;
            if (a.Root) ApplyBoost(m, -BestiaryAbilityRules.RootSlow, 0f, now + a.Warn);
            BestiaryAbilityFx.RushDust(pos, FlatDirection(pos, tp, m.Character), a.Style);
            frameMembers = true;
            return true;
        }

        /// <summary>成群 / 入夜的狂暴：条件成立就续 FrenzyRefresh 秒（不盖掉别的加成，比如扑击、号令、蓄力）；刚成立时身上一下。</summary>
        private void HoldFrenzy(BestiaryMember m, BestiaryAbility a, bool on, Vector3 pos, float now)
        {
            if (!on)
            {
                m.Frenzied = false;
                return;
            }
            bool fresh = !m.Frenzied;
            m.Frenzied = true;
            if (!m.Boosted || SameBoost(m, a.Speed, a.Power)) ApplyBoost(m, a.Speed, a.Power, now + BestiaryAbilityRules.FrenzyRefresh);
            if (!fresh) return;
            BestiaryAbilityFx.FrenzyFlare(pos, a.Style);
            Used(m, a);
        }

        private int CountCrowd(BestiaryMember m, Vector3 pos)
        {
            float r2 = BestiaryAbilityRules.CrowdRadius * BestiaryAbilityRules.CrowdRadius;
            int n = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (ReferenceEquals(o, m) || o == null || o.Down || o.FamilyIndex != m.FamilyIndex || !o.Alive) continue;
                if ((o.Character.transform.position - pos).sqrMagnitude <= r2) n++;
            }
            return n;
        }

        /// <summary>号令：半径内跟着它的手下都盯上它的目标、往那里去，并加移速 / 伤害；一个手下都没有就不放。</summary>
        private bool Command(BestiaryMember m, BestiaryAbility a, CharacterMainControl target, Vector3 pos, float now)
        {
            DamageReceiver r = target.mainDamageReceiver;
            if (r == null) return false;
            float r2 = a.Radius * a.Radius;
            Vector3 tp = target.transform.position;
            int n = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (o == null || !ReferenceEquals(o.Leader, m) || o.Down || !o.Alive || o.Dormant || o.Mode == BestiaryEcoMode.Flee) continue;
                CharacterMainControl oc = o.Character;
                if (!oc.gameObject.activeInHierarchy || (oc.transform.position - pos).sqrMagnitude > r2) continue;
                AICharacterController ai = AiOf(o);
                if (ai == null) continue;
                ai.searchedEnemy = r;
                ai.SetNoticedToTarget(r);
                ai.MoveToPos(tp);
                ApplyBoost(o, a.Speed, a.Power, now + a.BoostSeconds);
                n++;
            }
            if (n == 0) return false;
            BestiaryAbilityFx.Whistle(pos, a.Radius, a.Style);
            // 开闸（2026-12-02）：号令的同时在目标脚下预警放一块区域；放不出（池子满）不影响号令本身。
            if (a.Area > 0f) StartStrike(m, a, tp, a.Warn, now, false, target);
            return true;
        }

        /// <summary>警报：照到 / 吼到目标，叫呼救半径内同阵营的同伴都盯上它；带减速的在自己周围 Radius 内减速。</summary>
        private bool Alarm(BestiaryMember m, BestiaryAbility a, CharacterMainControl target, Vector3 pos, float now)
        {
            if (a.Style == BestiaryFxStyle.Flare) BestiaryAbilityFx.Beam(pos + Vector3.up * 1.4f, target.transform.position + Vector3.up, a.Style);
            else BestiaryAbilityFx.Whistle(pos, a.Radius > 0f ? a.Radius : BestiaryEcologyRules.CallRadius, a.Style);
            if (a.Slow > 0f) HitArea(a, m.Team, m.Character, MightOf(m), pos, a.Radius, false, now);
            Rally(m, m.Team, pos, BestiaryEcologyRules.CallRadius, target, a, now);
            return true;
        }

        /// <summary>
        /// 叫 radius 内与 team 同阵营、醒着、不在逃、不是 Flee 家族、没在潜伏的同伴把目标设成 target。
        /// boost 带移速 / 伤害加成时（举旗报位），叫到的同伴一起加 BoostSeconds 秒。
        /// </summary>
        private int Rally(BestiaryMember source, Teams team, Vector3 at, float radius, CharacterMainControl target, BestiaryAbility boost = null, float now = 0f)
        {
            DamageReceiver r = target.mainDamageReceiver;
            if (r == null) return 0;
            float r2 = radius * radius;
            int n = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (ReferenceEquals(o, source) || o == null || o.Down || !o.Alive || o.Dormant || o.Mode == BestiaryEcoMode.Flee) continue;
                if (families[o.FamilyIndex].Has(BestiaryTrait.Flee)) continue;
                CharacterMainControl oc = o.Character;
                if (oc.Team != team || !oc.gameObject.activeInHierarchy || !Team.IsEnemy(oc.Team, target.Team)) continue;
                if ((oc.transform.position - at).sqrMagnitude > r2) continue;
                AICharacterController ai = AiOf(o);
                if (ai == null) continue;
                ai.searchedEnemy = r;
                ai.SetNoticedToTarget(r);
                if (boost != null && (boost.Speed > 0f || boost.Power > 0f)) ApplyBoost(o, boost.Speed, boost.Power, now + boost.BoostSeconds);
                n++;
            }
            return n;
        }

        /// <summary>闪现：Away 背离目标 Radius 米（按逃跑的候选方向轮换，落点吸到可走面并与自己连通）；Behind 落到目标身后 Radius 米（与目标连通）。</summary>
        private bool Blink(BestiaryMember m, AICharacterController ai, BestiaryAbility a, CharacterMainControl target, Vector3 pos)
        {
            Vector3 tp = target.transform.position;
            Vector3 to = pos;
            bool ok = false;
            if (a.Blink == BestiaryBlinkMode.Behind)
            {
                Vector3 aim = target.CurrentAimDirection;
                float bx, bz;
                BestiaryAbilityRules.BehindPoint(tp.x, tp.z, aim.x, aim.z, pos.x, pos.z, a.Radius, out bx, out bz);
                ok = SpawnPositionHelper.TryResolveReachableFrom(new Vector3(bx, tp.y, bz), tp, BestiaryAbilityRules.BlinkSnap, 0f, out to);
            }
            else
            {
                float ax = pos.x - tp.x, az = pos.z - tp.z;
                abilitySalt++;
                for (int k = 0; k < BestiaryEcologyRules.FleeTries && !ok; k++)
                {
                    float dx, dz;
                    BestiaryEcologyRules.FleeDirection(ax, az, seed, abilitySalt, k, out dx, out dz);
                    Vector3 raw = new Vector3(pos.x + dx * a.Radius, pos.y, pos.z + dz * a.Radius);
                    ok = SpawnPositionHelper.TryResolveReachableFrom(raw, pos, BestiaryAbilityRules.BlinkSnap, 0f, out to);
                }
            }
            if (!ok) return false;
#if BOSSRUSH_DEV
            ParticleSystem departure = BestiaryAbilityFx.BlinkWithDeparture(pos, to, a.Style);
            F3GameplayValidationRunner.BestiaryObserveBlink(m, departure);
#else
            BestiaryAbilityFx.Blink(pos, to, a.Style);
#endif
            m.Character.SetPosition(to);
            ai.StopMove();
            if (m.Mode == BestiaryEcoMode.Flee)
            {
                PickDestination(m, to);
                ai.patrolPosition = m.Destination;
                ai.MoveToPos(m.Destination);
            }
            return true;
        }

        /// <summary>
        /// 家族招式的闪现（2026-12-02）：Vanish 为 0 当场闪；否则先隐身——模型沉下去（同伏击）、定住、清掉目标（隐身时不开火），
        /// Vanish 秒后由 FrameVanish 按 Blink 去处在目标当时的位置附近现身。走法借用的闪身（施法闪身）不走这里。
        /// </summary>
        private bool BlinkOrVanish(BestiaryMember m, AICharacterController ai, BestiaryAbility a, CharacterMainControl target, Vector3 pos, float now)
        {
            CharacterMainControl c = m.Character;
            if (!(a.Vanish > 0f) || c.characterModel == null) return Blink(m, ai, a, target, pos);
            m.VanishUntil = now + a.Vanish;
            m.VanishTarget = target;
            Transform model = c.characterModel.transform;
            model.localPosition = new Vector3(0f, -SinkDepth, 0f);
            m.SunkModel = model;
            m.Rising = false;
            ai.searchedEnemy = null;
            ai.noticed = false;
            ai.StopMove();
            ApplyBoost(m, -BestiaryAbilityRules.RootSlow, 0f, m.VanishUntil);
            BestiaryAbilityFx.Emerge(pos, a.Style);
            frameMembers = true;
            return true;
        }

        /// <summary>隐身中每帧：清目标、模型按在地下（官方换模型时会写回原位）；到点按 Blink 去处现身（找不到去处就原地），模型升回，不是逃跑型的盯上目标。</summary>
        private void FrameVanish(BestiaryMember m, float now)
        {
            AICharacterController ai = AiOf(m);
            if (now < m.VanishUntil)
            {
                if (ai != null)
                {
                    ai.searchedEnemy = null;
                    ai.noticed = false;
                }
                Transform model = m.SunkModel;
                if (model != null) model.localPosition = new Vector3(0f, -SinkDepth, 0f);
                return;
            }
            CharacterMainControl target = m.VanishTarget;
            m.VanishUntil = 0f;
            m.VanishTarget = null;
            EndBoost(m);
            BestiaryAbility a = m.Ability;
            bool alive = target != null && target.Health != null && !target.Health.IsDead;
            if (ai != null && a != null && alive) Blink(m, ai, a, target, m.Character.transform.position);
            if (!ReferenceEquals(m.SunkModel, null))
            {
                m.Rising = true;
                m.RiseStart = now;
            }
            if (ai != null && alive && target.mainDamageReceiver != null && !families[m.FamilyIndex].Has(BestiaryTrait.Flee) && Team.IsEnemy(m.Team, target.Team))
            {
                ai.searchedEnemy = target.mainDamageReceiver;
                ai.SetNoticedToTarget(target.mainDamageReceiver);
            }
        }

        /// <summary>护盾：Duration 秒全向减伤，结束时在自己脚下预警放电（有伤害时）。</summary>
        private bool StartShield(BestiaryMember m, BestiaryAbility a, Vector3 pos, float now)
        {
            m.ShieldUntil = now + a.Duration;
            RegisterGuard(m);
            m.ShieldFx = BestiaryFxShield.Create(pos, 1.1f, a.Style);
            frameMembers = true;
            return true;
        }

        // ---------------- 伏击 ----------------

        /// <summary>刷出就潜伏：感知先存后压（同逃跑）、清目标、定住，官方模型根沉到地下，地上只留一圈很淡的痕迹。</summary>
        private void StartAmbush(BestiaryMember m, BestiaryAbility a, float now)
        {
            AICharacterController ai = AiOf(m);
            CharacterMainControl c = m.Character;
            if (ai == null) return;
            m.Dormant = true;
            SuppressPerception(m, ai);
            ai.searchedEnemy = null;
            ai.noticed = false;
            ApplyBoost(m, -BestiaryAbilityRules.RootSlow, 0f, float.MaxValue);
            if (c.characterModel != null)
            {
                Transform model = c.characterModel.transform;
                model.localPosition = new Vector3(0f, -SinkDepth, 0f);
                m.SunkModel = model;
            }
            m.Aura = CreateArea(a, m.Team, null, default(BestiaryMight), c.transform.position, TelltaleRadius, m, float.MaxValue, true, now);
        }

        /// <summary>潜伏中每秒：清目标、巡逻点钉回出生处、在走就停下、模型保持在地下（官方换模型时会写回原位）。</summary>
        private void HoldAmbush(BestiaryMember m, AICharacterController ai)
        {
            ai.searchedEnemy = null;
            ai.noticed = false;
            ai.patrolPosition = m.Home;
            if (ai.IsMoving()) ai.StopMove();
            Transform model = m.SunkModel;
            if (model != null) model.localPosition = new Vector3(0f, -SinkDepth, 0f);
        }

        /// <summary>现身：还原感知、摘掉定身、模型升回原位、收掉痕迹；不是逃跑型的盯上打它的人（或玩家），有加速的加速一会儿。</summary>
        private void Emerge(BestiaryMember m, BestiaryAbility a, CharacterMainControl attacker, float now)
        {
            m.Dormant = false;
            AICharacterController ai = AiOf(m);
            if (ai != null) RestorePerception(m, ai);
            EndBoost(m);
            DropAura(m, 0.4f);
            CharacterMainControl c = m.Character;
            if (!ReferenceEquals(m.SunkModel, null))
            {
                m.Rising = true;
                m.RiseStart = now;
                frameMembers = true;
            }
            BestiaryAbilityFx.Emerge(c.transform.position, a.Style);
            if (ai != null && !families[m.FamilyIndex].Has(BestiaryTrait.Flee))
            {
                CharacterMainControl target = attacker != null && Team.IsEnemy(m.Team, attacker.Team) ? attacker : player;
                if (target != null && target.mainDamageReceiver != null && Team.IsEnemy(m.Team, target.Team))
                {
                    ai.searchedEnemy = target.mainDamageReceiver;
                    ai.SetNoticedToTarget(target.mainDamageReceiver);
                }
            }
            if (a.Speed > 0f) ApplyBoost(m, a.Speed, 0f, now + a.BoostSeconds);
            m.AbilityReadyAt = now + 1f;
            Used(m, a);
        }

        /// <summary>模型根升回官方原位（Vector3.zero，官方 SetCharacterModel 写的就是它）。</summary>
        private static void Unsink(BestiaryMember m)
        {
            Transform model = m.SunkModel;
            m.SunkModel = null;
            m.Rising = false;
            if (model != null) model.localPosition = Vector3.zero;
        }

        // ---------------- 每帧（BestiaryRaid.Frame 调） ----------------

        internal void Frame(float now)
        {
            if (disposed) return;
            if (liveCasts > 0) FrameCasts(now);
            if (liveAreas > 0) FrameAreas(now);
            if (liveSlows > 0) liveSlows = FrameSlows(now);
            if (frameMembers) frameMembers = FrameMembers(now);
            if (mechFrame) mechFrame = FrameMechanics(now);
        }

        private void FrameCasts(float now)
        {
            for (int i = 0; i < casts.Length; i++)
            {
                BestiaryAbilityCast c = casts[i];
                if (!c.Live) continue;
                try
                {
                    BestiaryMember owner = c.Owner;
                    // 还在预警的落招跟着施法者：施法者倒下或被收回就作罢（打断它就躲过这一招）。抛物与亡语照常落。
                    if (!c.IsLob && !c.FromDeath && (owner == null || owner.Ecology != this || owner.Down || !owner.Alive)) { CancelCast(c); continue; }
                    float span = c.End - c.Start;
                    float p = span > 0f ? Mathf.Clamp01((now - c.Start) / span) : 1f;
                    if (c.IsLob && c.Lob != null)
                    {
                        float x, y, z;
                        BestiaryAbilityRules.LobPoint(c.From.x, c.From.y, c.From.z, c.To.x, c.To.y, c.To.z, p, out x, out y, out z);
                        c.Lob.SetPosition(new Vector3(x, y, z));
                    }
                    if (c.Telegraph != null) c.Telegraph.SetProgress(p);
                    if (!c.IsLob && !c.FromDeath && !c.TravelBreach)
                    {
                        BestiaryBody body = owner.Body as BestiaryBody;   // 大型怪蓄力：随预警慢慢攒劲（姿态在 BestiaryBodyGaits.AttackPose）
                        if (body != null) body.Windup(p, now);
                    }
                    if (now < c.End) continue;
                    // Health.Hurt 同步触发亡语；当前条目到回调返回后才可复用。
                    c.Resolving = true;
                    try { ResolveCast(c, now); }
                    finally { c.Resolving = false; }
                    ReleaseCast(c);
                }
                catch (Exception e)
                {
                    WarnOnce("落招", e);
                    CancelCast(c);
                }
            }
        }

        private void FrameAreas(float now)
        {
            for (int i = 0; i < areas.Length; i++)
            {
                BestiaryAbilityArea s = areas[i];
                if (!s.Live) continue;
                try
                {
                    BestiaryMember f = s.Follow;
                    if (f != null)
                    {
                        if (f.Ecology != this || f.Down || !f.Alive || !f.Character.gameObject.activeInHierarchy)
                        {
                            if (ReferenceEquals(f.Aura, s)) f.Aura = null;
                            RetireArea(s, 0.6f);
                            continue;
                        }
                        s.Center = f.Character.transform.position;
                        if (s.Fx != null) s.Fx.SetPosition(s.Center);
                    }
                    if (now >= s.Until) { RetireArea(s, 0.8f); continue; }
                    if (s.Effects && now >= s.NextTick)
                    {
                        s.NextTick = now + s.A.Tick;
                        if (HitArea(s.A, s.Team, s.Source, s.Might, s.Center, s.Radius, false, now, s.LairVictim, s.Shown) > 0 && s.Fx != null) s.Fx.Pulse();
                    }
                }
                catch (Exception e)
                {
                    WarnOnce("区域", e);
                    RetireArea(s, 0.3f);
                }
            }
        }

        private int FrameSlows(float now)
        {
            int live = 0;
            for (int i = 0; i < slows.Length; i++)
            {
                BestiarySlowed s = slows[i];
                if (ReferenceEquals(s.Who, null)) continue;
                if (s.Who == null || now >= s.Until) { ClearSlow(s); continue; }
                live++;
            }
            return live;
        }

        /// <summary>扫成员：现身升起、扑击两段、护盾跟随与到点、加成到期。返回还有没有成员要扫。</summary>
        private bool FrameMembers(float now)
        {
            bool busy = false;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                if (m == null || m.Down) continue;
                try
                {
                    if (m.VanishUntil > 0f) FrameVanish(m, now);
                    if (m.Rising) Rise(m, now);
                    if (m.RushPhase != 0) FrameRush(m, now);
                    if (m.ShieldUntil > 0f) FrameShield(m, now);
                    if (m.Boosted && now >= m.BoostUntil) EndBoost(m);
                    // 伏击潜伏的定身挂到现身为止（截止 MaxValue）：不为它每帧扫成员，现身时 Emerge 摘掉。
                    if (m.VanishUntil > 0f || m.Rising || m.RushPhase != 0 || m.ShieldUntil > 0f || (m.Boosted && m.BoostUntil < float.MaxValue)) busy = true;
                }
                catch (Exception e) { WarnOnce("每帧成员", e); }
            }
            return busy;
        }

        private static void Rise(BestiaryMember m, float now)
        {
            Transform model = m.SunkModel;
            float t = (now - m.RiseStart) / RiseSeconds;
            if (model == null || t >= 1f)
            {
                Unsink(m);
                return;
            }
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            model.localPosition = new Vector3(0f, -SinkDepth * (1f - eased), 0f);
        }

        /// <summary>扑击：蓄力到点后加速冲向目标（发一次寻路、盯上它）；冲刺期间贴身就撞一下（一次）；到点收手。</summary>
        private void FrameRush(BestiaryMember m, float now)
        {
            // 冲锋走法借扑击管线时这一次的招式不是家族招式（StartRush 记下的 RushAbility）。
            BestiaryAbility a = m.RushAbility != null ? m.RushAbility : m.Ability;
            CharacterMainControl target = m.RushTarget;
            if (a == null || target == null || !m.Alive || target.Health == null || target.Health.IsDead)
            {
                m.RushPhase = 0;
                m.RushTarget = null;
                return;
            }
            Vector3 pos = m.Character.transform.position;
            Vector3 tp = target.transform.position;
            if (m.RushPhase == 1)
            {
                if (now < m.RushPhaseUntil) return;
                m.RushPhase = 2;
                m.RushPhaseUntil = now + a.BoostSeconds;
                ApplyBoost(m, a.Speed, 0f, m.RushPhaseUntil);
                AICharacterController ai = AiOf(m);
                if (ai != null && target.mainDamageReceiver != null)
                {
                    ai.searchedEnemy = target.mainDamageReceiver;
                    ai.SetNoticedToTarget(target.mainDamageReceiver);
                    ai.MoveToPos(tp);
                }
                m.Character.SetRunInput(true);
                return;
            }
            if (!m.RushHit && HorizontalD2(pos, tp) <= BestiaryAbilityRules.ContactRadius * BestiaryAbilityRules.ContactRadius
                && Mathf.Abs(pos.y - tp.y) <= VerticalReach && Team.IsEnemy(m.Team, target.Team))
            {
                m.RushHit = true;
                if (HitOne(a, target, ReferenceEquals(target, player), m.Character, MightOf(m), pos, true, now))
                    BestiaryAbilityFx.HitPuff(tp + Vector3.up, a.Style);
            }
            if (now >= m.RushPhaseUntil)
            {
                m.RushPhase = 0;
                m.RushTarget = null;
            }
        }

        private void FrameShield(BestiaryMember m, float now)
        {
            Vector3 pos = m.Character.transform.position;
            if (now < m.ShieldUntil)
            {
                if (m.ShieldFx != null) m.ShieldFx.Follow(pos);
                return;
            }
            m.ShieldUntil = 0f;
            UnregisterGuard(m);
            BestiaryFxShield fx = m.ShieldFx;
            m.ShieldFx = null;
            if (fx != null) fx.Break();
            BestiaryAbility a = m.Ability;
            if (a != null && a.Damage > 0f) StartStrike(m, a, pos, a.Warn, now, false, null);
        }

#if BOSSRUSH_DEV
        /// <summary>
        /// F3 百兽志测试台：不看仇恨、距离、冷却与触发条件，让这只冲着主角把专属招式放一次（只改这一趟的内存）。
        /// 主动招式走与每秒判定同一个 TryCast；挨打才放的清掉「第一次挨打」与冷却后走与挨打同一个 AbilityHurt；
        /// 伏击（没潜着就先潜下去）当场现身；光环当场挂上；命中附带当场按打中主角结算一次。
        /// 倒下才放的返回 needs_kill、正面减伤返回 needs_front_hit，由调用方打倒它或从正面打它一下。
        /// 返回 null 表示放出去了（计数照常经 Used 涨），否则是原因。
        /// </summary>
        internal string DevCastAbility(BestiaryMember m, CharacterMainControl p)
        {
            if (disposed) return "ecology_closed";
            if (m == null || m.Ecology != this || m.Down || !m.Alive) return "member_not_registered";
            if (p == null || p.mainDamageReceiver == null) return "no_player";
            BestiaryAbility a = m.Ability;
            if (a == null) return "family_has_no_ability";
            AICharacterController ai = AiOf(m);
            if (ai == null) return "no_ai";
            float now = Time.time;
            player = p;
            if (a.Trigger == BestiaryAbilityTrigger.Death) return "needs_kill";
            if (a.Kind == BestiaryAbilityKind.Ambush)
            {
                if (!m.Dormant) StartAmbush(m, a, now);
                Emerge(m, a, p, now);
                return null;
            }
            if (m.Dormant) Emerge(m, a, p, now);
            if (Team.IsEnemy(m.Team, p.Team))
            {
                ai.searchedEnemy = p.mainDamageReceiver;
                ai.SetNoticedToTarget(p.mainDamageReceiver);
            }
            if (a.Kind == BestiaryAbilityKind.Guard) return "needs_front_hit";
            if (a.Trigger == BestiaryAbilityTrigger.FirstHurt || a.Trigger == BestiaryAbilityTrigger.Hurt)
            {
                int before = m.DevAbilityUses(a.Kind);
                m.FirstHurtUsed = false;
                m.AbilityReadyAt = 0f;
                AbilityHurt(m, p, true, now);
                return m.DevAbilityUses(a.Kind) > before ? null : "hurt_cast_refused";
            }
            switch (a.Kind)
            {
                case BestiaryAbilityKind.Aura:
                    return EnsureAura(m, a, now) ? null : "aura_refused";
                case BestiaryAbilityKind.OnHit:
                    m.OnHitReadyAt = 0f;
                    int hits = m.DevAbilityUses(a.Kind);
                    ApplyOnHit(m, p, now);
                    return m.DevAbilityUses(a.Kind) > hits ? null : "on_hit_refused";
                case BestiaryAbilityKind.Spill:
                    if (!Spill(m, a, m.Character.transform.position, now)) return "spill_refused";
                    m.AbilityReadyAt = now + a.Cooldown;
                    Used(m, a);
                    return null;
            }
            if (m.RushPhase != 0 || m.ShieldUntil > 0f) return "busy";
            if (!TryCast(m, ai, a, p, m.Character.transform.position, now)) return "cast_refused";
            m.AbilityReadyAt = now + a.Cooldown;
            Used(m, a);
            return null;
        }

        /// <summary>
        /// 全自动验收 / 测试台：伏击型已经现过身的，按刷出时同一个 StartAmbush 再潜下去（不现身、不计数），
        /// 之后主角走进招式半径由每秒的 TickAbility 照常现身。展示刷点可能就落在伏击半径里，第一秒镜头还没对上就扑出来了。
        /// 返回 null 表示潜下去了，否则是原因。
        /// </summary>
        internal string DevRearmAmbush(BestiaryMember m)
        {
            if (disposed) return "ecology_closed";
            if (m == null || m.Ecology != this || m.Down || !m.Alive) return "member_not_registered";
            BestiaryAbility a = m.Ability;
            if (a == null || a.Kind != BestiaryAbilityKind.Ambush) return "not_ambush";
            if (m.Dormant) return null;
            if (m.Mech != null && m.Mech.Brood == BestiaryBroodKind.Egg) return "unhatched_egg";
            if (AiOf(m) == null) return "no_ai";
            StartAmbush(m, a, Time.time);
            return m.Dormant ? null : "ambush_not_started";
        }
#endif
    }
}
