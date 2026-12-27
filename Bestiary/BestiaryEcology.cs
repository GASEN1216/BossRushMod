// ============================================================================
// BestiaryEcology.cs - 一趟出击里百兽志成员的习性：逃跑、血少就跑、呼救、捕猎、拾尸、带队与溃散
// ============================================================================
// 归 BestiaryRaid 所有：刷出时 OnSpawned 登记、收回前 Forget 注销、每秒 Tick 一次、每帧 Frame、出击关闭时 Dispose。判据与常量在 BestiaryEcologyRules.cs。
// 各家族的专属招式是同一个类的另一半 partial（BestiaryEcologyAbilities.cs），这里的登记 / 注销 / 倒下 / 每秒 / 挨打 / 关闭各调它一行。
// 只改百兽志成员自己的官方 AI 字段（AiOf 取的都是登记过的成员），官方角色只读位置与阵营；开火、近战、寻路、丢目标全归官方行为树。
// 官方事实（对照 鸭科夫源码/TeamSoda.Duckov.Core）：
//   - AICharacterController 的 searchedEnemy（DamageReceiver）、patrolPosition、sightDistance、forceTracePlayerDistance、hearingAbility、
//     noticed、leader（CharacterMainControl）、leaderAI（AICharacterController）、group、lastDamageInfo 都是公开字段。
//   - 官方 Update：group 有领队时每帧用 group 覆盖 leaderAI / leader（百兽志是官方 CreateCharacterAsync 传 group=null 造的，不会被冲掉）；
//     leader 不为空且没目标时 patrolPosition = leader 的位置；有 leaderAI 时与它双向共享 searchedEnemy；
//     forceTracePlayerDistance > 0.5 且玩家在这个距离内就强制把玩家设成目标；目标与自己同阵营时清掉。
//   - 官方行为树会反复 MoveToPos、SetRun，只写一次不持久；持久的是 patrolPosition、searchedEnemy 与感知字段，所以逃跑期间每秒重压一次。
//   - 挨打：官方 Health 有实例事件 OnHurtEvent / OnDeadEvent（UnityEvent<DamageInfo>），官方 AI 自己在 Init 时就订阅了 OnHurtEvent
//     （所以轮到这里时 lastDamageInfo 已写好）。致死那一下顺序是 OnDeadEvent → Health.OnDead → SetActive(false) → OnHurtEvent。
//     这里订阅成员自己的实例事件（BestiaryMember.Subscribe），挨打当场反应；订阅不上的退回每秒比较血量、读 lastDamageInfo。
//   - 倒下后官方 DeadDestroyDelay = 0.5 秒就销毁：尸体位置在 OnDeadEvent 当场记；事件漏了时用每秒记下的最后位置。
// 性能（§4.12）：一趟最多十来个成员。Tick 对每个成员做常数次距离平方比较；捕猎与呼救各扫一遍成员、拾尸扫一遍尸体缓冲（容量 16），
//   都是 O(成员数 × (成员数 + 16))、上限一百来次比较；稳态不分配（列表与尸体数组在构造时建好，不建集合、不用 LINQ、不建委托）。
//   逃跑开始才做 A* 最近点与连通判断（最多 FleeTries 个方向）。不做任何场景查找。
// 宿主防崩（§4.7）：每个成员的处理与事件转发各自 try/catch，只记一次 Dev 日志，每秒热路径不刷日志。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryEcology : IDisposable
    {
        private readonly IList<BestiaryFamily> families;
        private readonly int seed;
        /// <summary>群系档位（招式伤害乘 BestiaryAbilityRules.TierFactor）。</summary>
        private readonly int tier;
        /// <summary>家族下标 → 它的专属招式（数据表 ability）；本趟有没有命中附带家族（有才订阅玩家挨打）。</summary>
        private readonly BestiaryAbility[] abilityOf;
        private readonly bool watchPlayerHits;
        /// <summary>家族下标 → 它的猎物家族下标（只收这一趟参与的家族）。</summary>
        private readonly int[][] preyOf;
        private readonly List<BestiaryMember> members = new List<BestiaryMember>(BestiaryCatalog.MaxAliveCap + 4);
        private readonly BestiaryCorpses corpses = new BestiaryCorpses();
        /// <summary>上一次 Tick 的玩家：挨打事件里拿不到攻击者时退回它。</summary>
        private CharacterMainControl player;
        private int salt;
        private int fleeStarts, rareFlees, routs, scavenges, hunts, calls;
        /// <summary>世界事件让成员盯上主角的次数（猎杀队、兽潮；F3 读数）。</summary>
        private int engaged;
        internal int Engaged { get { return engaged; } }
        private bool disposed, warned;

        /// <param name="families">与 BestiaryRaid 的家族下标一致。</param>
        /// <param name="tier">群系档位（BestiaryBiome.Tier）。</param>
        internal BestiaryEcology(IList<BestiaryFamily> families, int seed, int tier)
        {
            this.families = families;
            this.seed = seed;
            this.tier = tier;
            abilityOf = AbilitiesOf(families, out watchPlayerHits);
            if (MechanicsOpen(families)) watchPlayerHits = true;
            preyOf = new int[families.Count][];
            for (int i = 0; i < families.Count; i++)
            {
                List<string> ids = families[i].Prey;
                int found = 0;
                for (int j = 0; j < families.Count; j++) if (j != i && ids.Contains(families[j].Id)) found++;
                int[] prey = new int[found];
                found = 0;
                for (int j = 0; j < families.Count; j++) if (j != i && ids.Contains(families[j].Id)) prey[found++] = j;
                preyOf[i] = prey;
            }
        }

        // ---------------- 登记与注销 ----------------

        /// <summary>Adopt 之后调；leader 不为空表示这是精英带的手下：设官方 leader / leaderAI 让它跟着走。重复调用不重复登记。</summary>
        internal void OnSpawned(BestiaryMember member, int familyIndex, BestiaryMember leader)
        {
            if (disposed || member == null || familyIndex < 0 || familyIndex >= families.Count || member.Ecology == this) return;
            try
            {
                CharacterMainControl c = member.Character;
                AICharacterController ai = AiOf(member);
                if (c == null || ai == null) return;
                member.Ecology = this;
                member.FamilyIndex = familyIndex;
                member.Mode = BestiaryEcoMode.Normal;
                member.Home = ai.patrolPosition;
                member.LastSeen = c.transform.position;
                member.LastHealth = c.Health != null ? c.Health.CurrentHealth : 0f;
                members.Add(member);
                if (leader != null && leader != member && leader.Ecology == this && !leader.Down && leader.Alive) Link(member, leader);
                if (!member.Subscribe())
                    ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 习性：订阅不到挨打事件，退回每秒比较血量 " + families[familyIndex].Id);
                AbilitySpawned(member, Time.time);
                MechanicSpawned(member, Time.time);
            }
            catch (Exception e) { WarnOnce("登记", e); }
        }

        /// <summary>raid 收回（直接销毁、不算死亡）之前调：不记尸体，还原改过的字段、清掉登记；跟着它的手下安静脱队（不算溃散）。</summary>
        internal void Forget(BestiaryMember member)
        {
            if (disposed || ReferenceEquals(member, null)) return;
            int index = IndexOf(member);
            if (index < 0) return;
            members.RemoveAt(index);
            try
            {
                AbilityRelease(member, false);
                MechanicRelease(member);
                if (member.Alive) RestoreMember(member);
                ReleaseCorpse(member);
                DropCarried(member, member.LastSeen, false);
                for (int i = 0; i < members.Count; i++)
                {
                    BestiaryMember f = members[i];
                    if (!ReferenceEquals(f.Leader, member)) continue;
                    if (f.LeaderLinked && f.Alive) Unlink(f, true);
                    f.Leader = null;
                }
            }
            catch (Exception e) { WarnOnce("注销", e); }
            member.Unsubscribe();
            member.Ecology = null;
        }

        /// <summary>raid 发现一个官方角色倒下 / 被销毁时调（位置是它最后见到的位置）。百兽志自己的成员倒下由这里自己发现、自己记。</summary>
        internal void OnCorpse(Vector3 position, float now)
        {
            if (disposed) return;
            corpses.Add(position.x, position.y, position.z, now);
        }

        // ---------------- 每秒一次 ----------------

        /// <summary>raid.Tick 每秒调一次（玩家在可玩出击里时）。O(成员数 × (成员数 + 尸体数))，稳态不分配。</summary>
        internal void Tick(CharacterMainControl player, float now)
        {
            if (disposed) return;
            this.player = player;
            ExpireBrood(now);
            WatchPlayer(player);
            bool hasPlayer = player != null;
            Vector3 at = hasPlayer ? player.transform.position : Vector3.zero;
            for (int i = members.Count - 1; i >= 0; i--)
            {
                BestiaryMember m = members[i];
                try
                {
                    if (m == null || m.Down || !m.Alive) { Sweep(i, m, now); continue; }
                    TickMember(m, hasPlayer, at, now);
                }
                catch (Exception e) { WarnOnce("每秒处理", e); }
            }
            try { TickScenes(hasPlayer, at, now); }
            catch (Exception e) { WarnOnce("入镜", e); }
        }

        /// <summary>倒下或被销毁的成员出列：事件漏了的按最后见到的位置记尸体、让手下溃散；再退订。</summary>
        private void Sweep(int index, BestiaryMember m, float now)
        {
            members.RemoveAt(index);
            if (!m.Down) MemberDown(m, m.LastSeen, null, now);
            MechanicRelease(m);
            m.Unsubscribe();
            m.Ecology = null;
        }

        private void TickMember(BestiaryMember m, bool hasPlayer, Vector3 at, float now)
        {
            CharacterMainControl c = m.Character;
            AICharacterController ai = AiOf(m);
            if (ai == null) return;
            Vector3 pos = c.transform.position;
            m.LastSeen = pos;
            // 领队没了（事件漏了时兜底；正常由领队的 OnDeadEvent 当场溃散）。
            if (!ReferenceEquals(m.Leader, null) && (m.Leader.Down || !m.Leader.Alive)) Rout(m, null, now);
            // 订阅不到挨打事件时：比较上一秒的血量。
            float hp = c.Health.CurrentHealth;
            if (!m.Subscribed && hp < m.LastHealth - 0.01f)
            {
                DamageInfo last = ai.lastDamageInfo;
                ReactToHurt(m, last.fromCharacter, last.isFromBuffOrEffect, now);
            }
            m.LastHealth = hp;
            // 所在子场景被官方隐藏（玩家不在那里）时官方 AI 不跑：只走计时（到点照样还原），不发寻路、不起新习性。
            bool active = c.gameObject.activeInHierarchy;
            if (active && HoldLairFollower(m, ai, pos)) return;
            if (IsUnhatchedEgg(m) && (!active || TickEgg(m, ai, pos, now))) return;
            // 专属招式在计时之前放（逃跑中的也照放）；返回 true 表示伏击潜伏中：计时照走，不起逃跑 / 捕猎 / 拾尸。
            bool dormant = active && TickAbility(m, ai, pos, hasPlayer, at, now);
            // 岚染词条（P6，Bestiary/StormSurge/BestiaryEcologyStormAffix.cs）：叠在家族招式之后，自带冷却。
            if (active && !dormant && m.Storm) StormAffixTick(m, ai, pos, hasPlayer, at, now);
            // 机制库（走法、被动词条、闻声、包抄）在招式之后。
            if (active && !dormant) TickMechanic(m, ai, pos, hasPlayer, at, now);
            if (m.Mode == BestiaryEcoMode.Flee)
            {
                if (!BestiaryEcologyRules.Over(m.ModeUntil, now)) { if (active) HoldFlee(m, ai, pos, now); return; }
                EndFlee(m, pos);
            }
            else if (m.Mode == BestiaryEcoMode.Scavenge)
            {
                if (ai.searchedEnemy != null || BestiaryEcologyRules.Over(m.ModeUntil, now)) EndScavenge(m);
                else if (active) TryScoop(m, pos);
            }
            if (!active || dormant) return;
            BestiaryFamily family = families[m.FamilyIndex];
            // 蜂蜡烛 / 驱兽烟（PC1，Bestiary/Consumables/BestiaryEcologyWards.cs）：在圈里就背着跑一段，这一秒不起别的习性。
            if (WardRepel(m, family, pos, now)) return;
            bool spotted = hasPlayer && BestiaryEcologyRules.Spotted((pos - at).sqrMagnitude);
            BestiaryFleeCause cause = BestiaryEcologyRules.FleeCause(family.Traits, m.Mode == BestiaryEcoMode.Flee, spotted, false,
                LowHealth(c.Health), m.SkittishUsed);
            if (cause != BestiaryFleeCause.None)
            {
                StartFlee(m, cause, cause == BestiaryFleeCause.Spotted ? player : ai.lastDamageInfo.fromCharacter, now);
                return;
            }
            if (ShiftOver(m, family, ai, pos, hasPlayer, at, now)) return;
            if (family.Has(BestiaryTrait.Hunter))
            {
                BoltPrey(m, ai, pos, now);
                TryHunt(m, ai, pos, now);
            }
            if (family.Has(BestiaryTrait.Scavenger)) TryScavenge(m, ai, pos, now);
        }

        // ---------------- 挨打与倒下（成员自己的官方实例事件，经 BestiaryMember 转发） ----------------

        internal void OnMemberHurt(BestiaryMember m, DamageInfo info)
        {
            if (disposed || m.Ecology != this || m.Down) return;
            try
            {
                if (!m.Alive) return;
                ReactToHurt(m, info.fromCharacter, info.isFromBuffOrEffect, Time.time);
                AbilityStruck(m, info, Time.time);
                if (m.StormStruck != null) m.StormStruck(info);
                // 自制身体（巢穴主）不是官方模型，官方受击闪对它不起作用：按「玩家打中普通怪」那一档自己闪、自己抖（6.14）。
                if (m.Body != null && (info.toDamageReceiver != null || !info.isFromBuffOrEffect)) // 灼烧那几跳不闪也不抖
                    BestiaryHitFeel.Play(BestiaryHitScene.PlayerHitsMinion, BestiaryHitTier.Light, info.damagePoint, -info.damageNormal,
                        BestiaryHitMaterial.Flesh, info.fromCharacter, m.Character, m.Body);
                else if (info.fromCharacter != null && info.fromCharacter != player && !info.isFromBuffOrEffect)
                    BestiaryHitFeel.Play(BestiaryHitScene.MonsterVsMonster, BestiaryHitTier.Light, info.damagePoint, -info.damageNormal,
                        BestiaryHitMaterial.Flesh, info.fromCharacter, m.Character, null);
                MechanicStruck(m, info, Time.time);
                Health h = m.Character.Health;
                if (h != null) m.LastHealth = h.CurrentHealth;
            }
            catch (Exception e) { WarnOnce("挨打", e); }
        }

        internal void OnMemberDead(BestiaryMember m, DamageInfo info)
        {
            if (disposed || m.Ecology != this || m.Down) return;
            try
            {
                Vector3 at = m.Character != null ? m.Character.transform.position : m.LastSeen;
                NotePlayerSideDown(m, info.fromCharacter, Time.time);
                MechanicKilled(m, info);
                MemberDown(m, at, info.fromCharacter, Time.time);
#if BOSSRUSH_DEV
                m.DevDeathObserved = true;
#endif
                KillFeel(m, info, at);
            }
            catch (Exception e) { WarnOnce("倒下", e); }
        }

        // ---------------- 玩家侧读数（RAID_CLOSE 一行，正式构建也写；按实机击杀秒数调岚潮系数用） ----------------

        private int playerSideDowns, playerHits;
        private float killSecondsTotal, playerDamageTaken;

        /// <summary>
        /// 主角或伙伴打倒的、或打中过后被别的打倒的，记一只，并记从第一下到倒下的秒数。
        /// 首击秒杀按 0 秒计入：官方先发死亡事件、后发这一下的受伤事件，这时 PlayerTouched 还没立起来。
        /// </summary>
        private void NotePlayerSideDown(BestiaryMember m, CharacterMainControl killer, float now)
        {
            if (!m.PlayerTouched && !ZombieModeDamageRuntime.IsPlayerSideAttack(killer)) return;
            playerSideDowns++;
            if (m.PlayerTouched) killSecondsTotal += Mathf.Max(0f, now - m.FirstPlayerHitAt);
        }

        /// <summary>主角挨百兽志成员直接打中一下（OnPlayerHurt 转来；buff 跳伤那边已滤掉）。</summary>
        private void NotePlayerHit(DamageInfo info)
        {
            playerHits++;
            if (info.finalDamage > 0f) playerDamageTaken += info.finalDamage;
        }

        /// <summary>
        /// 接在 BestiaryRaid.Summary 后面。hitsWatched=0 表示这一趟没有要听玩家挨打的家族，挨打两项不准。
        /// 后三项是生态演出（2026-12-09）：换班撤离、猎物被追近撒腿、拾荒叼走材料各几次。
        /// </summary>
        internal string PlayerSideSummary()
        {
            return " playerSideDowns=" + playerSideDowns + " avgKillSeconds=" + (playerSideDowns > 0 ? (killSecondsTotal / playerSideDowns).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) : "-")
                + " playerHits=" + playerHits + " playerDamage=" + Mathf.RoundToInt(playerDamageTaken) + " hitsWatched=" + (watchPlayerHits ? 1 : 0)
                + " shifts=" + shifts + " bolts=" + bolts + " scoops=" + scoops;
        }

        /// <summary>
        /// 主角打倒这只的那一下（6.14）：精英、稀有、拟态按「打倒精英与稀有」中档（命中粒子 + 局部顿帧 + 声音）；
        /// 其余爆头击杀按「爆头击杀」（一声 + 受击闪）。巢穴主在 BestiaryLairs 走重档，事件怪（红月成群、斥候、风痕）只认爆头，
        /// 免得一群一起倒时顿帧连成一片。同一判据与掉落共用 IsHeadshotKill。
        /// </summary>
        private void KillFeel(BestiaryMember m, DamageInfo info, Vector3 at)
        {
            // 顿帧与受击闪是本机镜头上的事：房主倒下后「玩家」是队友的代理角色，他打倒的不在房主屏幕上演。
            if (player == null || info.fromCharacter != player || !player.IsMainCharacter) return;
            BestiarySlot slot = families[m.FamilyIndex].Slot;
            if (slot == BestiarySlot.Lair) return;
            Vector3 dir = -info.damageNormal;
            if (slot == BestiarySlot.Elite || slot == BestiarySlot.Rare || slot == BestiarySlot.Mimic)
                BestiaryHitFeel.Play(BestiaryHitScene.KillEliteRare, BestiaryHitTier.Medium, at + Vector3.up, dir, BestiaryHitMaterial.Flesh,
                    player, m.Character, m.Body);
            else if (IsHeadshotKill(info, player))
                BestiaryHitFeel.Play(BestiaryHitScene.HeadshotKill, BestiaryHitTier.Medium, info.damagePoint, dir, BestiaryHitMaterial.Flesh,
                    player, m.Character, m.Body);
        }

        /// <summary>挨了一下：Caller 第一次挨打喊人；在逃的重压目标（Flee 家族挨打再延长）；没在逃的看 Flee / Skittish 要不要逃。</summary>
        private void ReactToHurt(BestiaryMember m, CharacterMainControl attacker, bool fromEffect, float now)
        {
            // 受击事件和未订阅时的每秒血量检查都要记录首次命中，供击杀记账和换班判断。
            if (!m.PlayerTouched && ZombieModeDamageRuntime.IsPlayerSideAttack(attacker))
            {
                m.PlayerTouched = true;
                m.FirstPlayerHitAt = now;
            }
            CoopBestiaryKills.Touch(m, attacker);   // 联机房主另记是谁打的（每位都记，不只第一下）；单机一次判断就返回
            if (IsUnhatchedEgg(m)) return;
            BestiaryFamily family = families[m.FamilyIndex];
            bool real = !fromEffect;
            AbilityHurt(m, attacker, real, now);
            if (m.Storm) StormAffixHurt(m, real, now);
            if (real && family.Has(BestiaryTrait.Caller) && !m.Called)
            {
                m.Called = true;
                Call(m, attacker);
            }
            if (m.Mode == BestiaryEcoMode.Flee)
            {
                AICharacterController ai = AiOf(m);
                if (ai != null) { ai.searchedEnemy = null; ai.noticed = false; }
                if (real && family.Has(BestiaryTrait.Flee))
                {
                    float until = now + BestiaryEcologyRules.FleeSeconds;
                    if (until > m.ModeUntil) m.ModeUntil = until;
                }
                return;
            }
            BestiaryFleeCause cause = BestiaryEcologyRules.FleeCause(family.Traits, false, false, real, LowHealth(m.Character.Health), m.SkittishUsed);
            if (cause != BestiaryFleeCause.None) StartFlee(m, cause, attacker, now);
        }

        /// <summary>成员倒下：当场记尸体、退还认领、跟着它的手下溃散。只在这里置 Down。</summary>
        private void MemberDown(BestiaryMember m, Vector3 at, CharacterMainControl killer, float now)
        {
            m.Down = true;
            corpses.Add(at.x, at.y, at.z, now);
#if BOSSRUSH_DEV
            F3GameplayValidationRunner.BestiaryObserveTrialCorpse(m, at);
#endif
            ReleaseCorpse(m);
            DropCarried(m, at, true);
            AbilityDown(m, at, now);
            if (m.Storm) StormAffixDown(m, at, now);
            MechanicDown(m, at, now);
            // 挂在它身上的持续特效（招牌特效等）当帧收尾；走法 / 词条那几份 MechanicDown 已收过，这里再调一次是空操作。
            BestiaryFxShared.Release(m.Character != null ? m.Character.transform : null);
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember f = members[i];
                if (!ReferenceEquals(f, m) && ReferenceEquals(f.Leader, m)) Rout(f, killer, now);
            }
        }

        // ---------------- 逃跑 ----------------

        private void StartFlee(BestiaryMember m, BestiaryFleeCause cause, CharacterMainControl threat, float now)
        {
            AICharacterController ai = AiOf(m);
            if (ai == null || cause == BestiaryFleeCause.None) return;
            bool fresh = m.Mode != BestiaryEcoMode.Flee;
            if (m.Mode == BestiaryEcoMode.Scavenge) EndScavenge(m);
            if (cause == BestiaryFleeCause.LowHealth) m.SkittishUsed = true;
            // 手下逃跑时暂时脱队：官方 Update 会从 leaderAI 抄目标、把巡逻点拉回领队身边。
            if (m.LeaderLinked) Unlink(m, false);
            float until = now + BestiaryEcologyRules.FleeSecondsFor(cause);
            if (fresh || until > m.ModeUntil) m.ModeUntil = until;
            m.Mode = BestiaryEcoMode.Flee;
            m.FleeCause = cause;
            SuppressPerception(m, ai);
            ai.searchedEnemy = null;
            ai.noticed = false;
            if (!fresh) return;
            // 被蜂蜡烛赶开（PC1）：没有威胁角色，背着调用方先写进 ThreatPosition 的蜡烛跑。
            bool fromSpot = cause == BestiaryFleeCause.Ward && threat == null;
            if (threat == null && !fromSpot) threat = player;
            m.Threat = threat;
            Vector3 pos = m.Character.transform.position;
            if (!fromSpot) m.ThreatPosition = threat != null ? threat.transform.position : pos;
            PickDestination(m, pos);
            ai.patrolPosition = m.Destination;
            if (m.Character.gameObject.activeInHierarchy) ai.MoveToPos(m.Destination);
            m.Character.SetRunInput(true);
#if BOSSRUSH_DEV
            if (cause == BestiaryFleeCause.Spotted && F3GameplayValidationRunner.BestiaryActingInView(m.Character)) m.DevFledOnSight = true;
#endif
            fleeStarts++;
            if (families[m.FamilyIndex].Slot == BestiarySlot.Rare) rareFlees++;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "习性：" + families[m.FamilyIndex].Id + " 开始逃（" + cause + "）");
        }

        /// <summary>逃跑中每秒一次：重压目标与奔跑、巡逻点钉在目的地；到了目的地还要跑就从当前位置再挑一段；停着就再发一次寻路。</summary>
        private void HoldFlee(BestiaryMember m, AICharacterController ai, Vector3 pos, float now)
        {
            ai.searchedEnemy = null;
            ai.noticed = false;
            m.Character.SetRunInput(true);
            if (BestiaryEcologyRules.ShouldRepick((pos - m.Destination).sqrMagnitude, m.ModeUntil, now))
            {
                PickDestination(m, pos);
                ai.MoveToPos(m.Destination);
            }
            else if (!ai.WaitingForPathResult() && !ai.IsMoving()) ai.MoveToPos(m.Destination);
            ai.patrolPosition = m.Destination;
        }

        private void EndFlee(BestiaryMember m, Vector3 pos)
        {
            m.Mode = BestiaryEcoMode.Normal;
            m.FleeCause = BestiaryFleeCause.None;
            m.Threat = null;
            AICharacterController ai = AiOf(m);
            if (ai != null)
            {
                RestorePerception(m, ai);
                ai.patrolPosition = pos;
            }
            m.Character.SetRunInput(false);
            // 跑完领队还活着就归队（溃散的不归队）。
            if (!ReferenceEquals(m.Leader, null))
            {
                if (!m.Routed && !m.Leader.Down && m.Leader.Alive) Link(m, m.Leader);
                else m.Leader = null;
            }
        }

        /// <summary>背离威胁挑一段目的地：按 BestiaryEcologyRules.FleeDirection 的候选方向轮换，第一个吸得上可走面、与自己连通的就用；都不通用第一个方向的原始点。</summary>
        private void PickDestination(BestiaryMember m, Vector3 pos)
        {
            Vector3 from = m.Threat != null ? m.Threat.transform.position : m.ThreatPosition;
            m.ThreatPosition = from;
            float ax = pos.x - from.x, az = pos.z - from.z;
            salt++;
            Vector3 first = pos;
            for (int k = 0; k < BestiaryEcologyRules.FleeTries; k++)
            {
                float dx, dz;
                BestiaryEcologyRules.FleeDirection(ax, az, seed, salt, k, out dx, out dz);
                Vector3 raw = new Vector3(pos.x + dx * BestiaryEcologyRules.FleeDistance, pos.y, pos.z + dz * BestiaryEcologyRules.FleeDistance);
                if (k == 0) first = raw;
                Vector3 resolved;
                if (SpawnPositionHelper.TryResolveReachableFrom(raw, pos, BestiaryEcologyRules.FleeSnap, 0f, out resolved))
                {
                    m.Destination = resolved;
                    return;
                }
            }
            m.Destination = first;
        }

        /// <summary>逃跑期间的感知：第一次压低前保存原值（已保存的不覆盖），写成 1.5 m 视距、不强制追玩家、听不见。</summary>
        private static void SuppressPerception(BestiaryMember m, AICharacterController ai)
        {
            if (!m.PerceptionSaved)
            {
                m.SavedSight = ai.sightDistance;
                m.SavedForceTrace = ai.forceTracePlayerDistance;
                m.SavedHearing = ai.hearingAbility;
                m.PerceptionSaved = true;
            }
            ai.sightDistance = BestiaryEcologyRules.FleeSight;
            ai.forceTracePlayerDistance = BestiaryEcologyRules.FleeForceTrace;
            ai.hearingAbility = BestiaryEcologyRules.FleeHearing;
        }

        /// <summary>把逃跑前保存的感知原样写回（没保存过就不动）。逃跑结束与出击关闭都走这里。</summary>
        private static void RestorePerception(BestiaryMember m, AICharacterController ai)
        {
            if (!m.PerceptionSaved) return;
            ai.sightDistance = m.SavedSight;
            ai.forceTracePlayerDistance = m.SavedForceTrace;
            ai.hearingAbility = m.SavedHearing;
            m.PerceptionSaved = false;
        }

        // ---------------- 带队与溃散 ----------------

        private static void Link(BestiaryMember m, BestiaryMember leader)
        {
            AICharacterController ai = AiOf(m);
            AICharacterController lead = AiOf(leader);
            if (ai == null || lead == null) return;
            if (!m.LeaderSaved)
            {
                m.SavedLeader = ai.leader;
                m.SavedLeaderAI = ai.leaderAI;
                m.LeaderSaved = true;
            }
            ai.leader = leader.Character;
            ai.leaderAI = lead;
            m.Leader = leader;
            m.LeaderLinked = true;
        }

        private bool HoldLairFollower(BestiaryMember m, AICharacterController ai, Vector3 pos)
        {
            BestiaryMember guard = m.LairLeader;
            if (guard == null)
            {
                if (m.LairReturning && m.Mode != BestiaryEcoMode.Flee)
                {
                    RestorePerception(m, ai);
                    m.Character.SetRunInput(false);
                }
                m.LairReturning = false;
                return false;
            }
            Vector3 offset = pos - guard.LairCenter;
            offset.y = 0f;
            float radius = m.LairReturning ? guard.LairRadius - BestiaryLairRules.HomeArrive : guard.LairRadius;
            if (offset.sqrMagnitude > radius * radius)
            {
                bool start = !m.LairReturning;
                m.LairReturning = true;
                if (m.LeaderLinked) Unlink(m, false);
                SuppressPerception(m, ai);
                ai.searchedEnemy = null;
                ai.noticed = false;
                ai.patrolPosition = guard.LairCenter;
                m.Character.SetRunInput(true);
                if (start || (!ai.WaitingForPathResult() && !ai.IsMoving())) ai.MoveToPos(guard.LairCenter);
                return true;
            }
            if (m.LairReturning)
            {
                m.LairReturning = false;
                if (m.Mode != BestiaryEcoMode.Flee)
                {
                    RestorePerception(m, ai);
                    m.Character.SetRunInput(false);
                    Link(m, guard);
                }
            }
            CharacterMainControl target = guard.LairTarget;
            if (BestiaryLairs.CanTarget(guard, target, true)) Engage(m, target);
            else if (ai.searchedEnemy != null && ai.searchedEnemy.health != null
                && !BestiaryLairs.CanTarget(guard, ai.searchedEnemy.health.TryGetCharacter(), false))
            {
                ai.searchedEnemy = null;
                ai.noticed = false;
            }
            return false;
        }

        /// <summary>摘掉习性层设的官方 leader / leaderAI，写回设之前的原值；patrolHere 时巡逻点改成当前位置（不再被拉回领队身边）。</summary>
        private static void Unlink(BestiaryMember m, bool patrolHere)
        {
            m.LeaderLinked = false;
            AICharacterController ai = AiOf(m);
            if (ai == null) return;
            ai.leader = m.SavedLeader;
            ai.leaderAI = m.SavedLeaderAI;
            if (patrolHere) ai.patrolPosition = m.Character.transform.position;
        }

        /// <summary>领队倒下：手下清掉官方 leader 字段、逃 RoutSeconds 秒，每个手下只算一次溃散。</summary>
        private void Rout(BestiaryMember f, CharacterMainControl killer, float now)
        {
            bool due = BestiaryEcologyRules.RoutDue(!ReferenceEquals(f.Leader, null), false, f.Routed);
#if BOSSRUSH_DEV
            BestiaryMember routedLeader = f.Leader;
#endif
            if (f.LeaderLinked && f.Alive) Unlink(f, false);
            f.LeaderLinked = false;
            f.Leader = null;
            if (!due || f.Down || !f.Alive) return;
            f.Routed = true;
#if BOSSRUSH_DEV
            if (!ReferenceEquals(routedLeader, null) && F3GameplayValidationRunner.BestiaryActingInView(f.Character)) routedLeader.DevRoutedFollower = true;
#endif
            routs++;
            StartFlee(f, BestiaryFleeCause.Rout, killer, now);
        }

        // ---------------- 呼救 / 捕猎 / 拾尸 ----------------

        /// <summary>喊人：附近的百兽志同伴把目标设成打它的人（拿不到就退回玩家）。</summary>
        private void Call(BestiaryMember caller, CharacterMainControl attacker)
        {
            CharacterMainControl source = attacker;
            if (source == null || source == caller.Character || source.mainDamageReceiver == null) source = player;
            if (source == null || source.mainDamageReceiver == null) return;
            DamageReceiver target = source.mainDamageReceiver;
            Vector3 at = caller.Character.transform.position;
            int answered = 0;
#if BOSSRUSH_DEV
            bool sawAnswer = false;
#endif
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (ReferenceEquals(o, caller) || o == null || o.Down || !o.Alive) continue;
                CharacterMainControl oc = o.Character;
                if (!BestiaryEcologyRules.Answers(true, oc.gameObject.activeInHierarchy, o.Mode, families[o.FamilyIndex].Has(BestiaryTrait.Flee),
                        oc.Team == source.Team, oc == source, (oc.transform.position - at).sqrMagnitude))
                    continue;
                AICharacterController ai = AiOf(o);
                if (ai == null) continue;
                ai.searchedEnemy = target;
                ai.SetNoticedToTarget(target);
                answered++;
#if BOSSRUSH_DEV
                if (!sawAnswer && F3GameplayValidationRunner.BestiaryActingInView(oc)) sawAnswer = true;
#endif
            }
#if BOSSRUSH_DEV
            if (sawAnswer && attacker != null && attacker == player && source == attacker && F3GameplayValidationRunner.BestiaryActingInView(caller.Character)) caller.DevCalledToPlayer = true;
#endif
            calls++;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "习性：" + families[caller.FamilyIndex].Id + " 呼救，" + answered + " 个同伴来帮");
        }

        /// <summary>
        /// 世界事件（P8 猎杀队、兽潮）：让这只登记过的成员盯上 target（同呼救的写法，只改它自己的官方 AI）。
        /// 逃跑中的不改（见人就逃的家族照逃）；拿不到受击体就不改。每秒由 BestiaryRaid 的事件记账调。
        /// </summary>
        internal void Engage(BestiaryMember m, CharacterMainControl target)
        {
            if (disposed || m == null || m.Down || !m.Alive || m.Mode == BestiaryEcoMode.Flee || target == null) return;
            DamageReceiver receiver = target.mainDamageReceiver;
            if (receiver == null) return;
            AICharacterController ai = AiOf(m);
            if (ai == null || ai.searchedEnemy == receiver) return;
            ai.searchedEnemy = receiver;
            ai.SetNoticedToTarget(receiver);
            engaged++;
        }

        /// <summary>只读（P8 赤月夜破门）：这只登记过的成员这一刻在追人（官方 AI 有目标、没在逃）。</summary>
        internal bool Chasing(BestiaryMember m)
        {
            if (disposed || m == null || m.Down || !m.Alive || m.Mode == BestiaryEcoMode.Flee) return false;
            AICharacterController ai = AiOf(m);
            return ai != null && ai.searchedEnemy != null;
        }

        /// <summary>只读（联机的兽潮、猎杀队）：这只已经盯着某个活着的玩家（不一定是房主）。</summary>
        internal bool ChasingAnyPlayer(BestiaryMember m)
        {
            if (!Chasing(m)) return false;
            Health health = AiOf(m).searchedEnemy.health;
            return health != null && !health.IsDead && BossRushCoop.IsPlayer(health.TryGetCharacter());
        }

        /// <summary>捕猎：没目标、冷却过了，找捕猎半径内最近的、活着、醒着、阵营不同的猎物家族成员。</summary>
        private void TryHunt(BestiaryMember m, AICharacterController ai, Vector3 pos, float now)
        {
#if BOSSRUSH_DEV
            F3GameplayValidationRunner.BestiaryStageIdleHunter(m, ai);
#endif
            if (!BestiaryEcologyRules.CanHunt(ai.searchedEnemy != null, m.Mode, m.HuntReadyAt, now)) return;
            int[] prey = preyOf[m.FamilyIndex];
            if (prey.Length == 0) return;
            Teams own = m.Character.Team;
            BestiaryMember best = null;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (ReferenceEquals(o, m) || o == null || o.Down || !IsPrey(prey, o.FamilyIndex) || !o.Alive) continue;
                CharacterMainControl oc = o.Character;
                if (!oc.gameObject.activeInHierarchy || oc.Team == own) continue;
                float d2 = (oc.transform.position - pos).sqrMagnitude;
                if (!BestiaryEcologyRules.InHuntRange(d2) || d2 >= bestD2) continue;
                best = o;
                bestD2 = d2;
            }
            if (ReferenceEquals(best, null)) return;
#if BOSSRUSH_DEV
            // 镜头尚未同时对准指定猎手和猎物时，保留这一次自然索敌机会。
            if (!F3GameplayValidationRunner.BestiaryHuntViewReady(m, best)) return;
#endif
            DamageReceiver target = best.Character.mainDamageReceiver;
            if (target == null) return;
            ai.searchedEnemy = target;
            ai.SetNoticedToTarget(target);
            m.HuntReadyAt = now + BestiaryEcologyRules.HuntCooldown;
#if BOSSRUSH_DEV
            if (F3GameplayValidationRunner.BestiaryActingInView(m.Character) && F3GameplayValidationRunner.BestiaryActingInView(best.Character)) m.DevHunted = true;
#endif
            hunts++;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "习性：" + families[m.FamilyIndex].Id + " 捕猎 " + families[best.FamilyIndex].Id);
        }

        // ---------------- 换班、追近撒腿、拾荒叼材料（2026-12-09） ----------------

        /// <summary>raid 每秒写进来：挑家族用的天气（含 Dev 场景覆盖），换班判据读它；AtNight 同一处写。</summary>
        internal BestiaryWeather Weather;
        private int shifts, bolts, scoops;
        private bool shiftNoticed;

        /// <summary>
        /// 换班：夜行 / 雨雪天槽位的家族，时段或天气过了（BestiaryEcologyRules.OffShift），照常活动、没交手、不跟着领队、
        /// 没被主角方打过的，背着主角撤一段（Shift）；到点还不在班就再撤一段，跑远了走现成的远离收回。
        /// 主角 30 米内第一次有成员撤，出一句见闻（每趟一次）。
        /// </summary>
        private bool ShiftOver(BestiaryMember m, BestiaryFamily family, AICharacterController ai, Vector3 pos, bool hasPlayer, Vector3 at, float now)
        {
            if (family.Slot != BestiarySlot.Night && family.Slot != BestiarySlot.Weather) return false;
            if (m.Mode != BestiaryEcoMode.Normal || ai.searchedEnemy != null || m.PlayerTouched || m.LeaderLinked) return false;
#if BOSSRUSH_DEV
            if (m.DevNoShift) return false;
#endif
            if (!BestiaryEcologyRules.OffShift(family.When, family.Weather, AtNight, Weather)) return false;
            StartFlee(m, BestiaryFleeCause.Shift, player, now);
            shifts++;
            if (!shiftNoticed && hasPlayer && (pos - at).sqrMagnitude <= BestiaryEcologyRules.ShiftNoticeRadius * BestiaryEcologyRules.ShiftNoticeRadius)
            {
                shiftNoticed = true;
                string key = BestiaryRules.ActiveNow(family.When, AtNight) ? BestiaryLocalization.NoticeShiftWeather
                    : AtNight ? BestiaryLocalization.NoticeShiftDusk : BestiaryLocalization.NoticeShiftDawn;
                try { Duckov.UI.NotificationText.Push(LocalizationHelper.GetLocalizedText(key)); }
                catch (Exception) { /* 宿主防崩：提示条不在时不提示 */ }
            }
            return true;
        }

        /// <summary>
        /// 猎手追的是百兽志成员、它的猎物，追到 HuntBolt 以内，猎物才撒腿（先看见追、再看见跑）。
        /// 猎物已经在逃、或者正追着主角方的，不跑。
        /// </summary>
        private void BoltPrey(BestiaryMember m, AICharacterController ai, Vector3 pos, float now)
        {
            DamageReceiver target = ai.searchedEnemy;
            if (target == null || target.health == null || m.Mode != BestiaryEcoMode.Normal) return;
            CharacterMainControl chased = target.health.TryGetCharacter();
            if (chased == null) return;
            BestiaryMember prey = MemberOf(chased);
            if (ReferenceEquals(prey, null) || prey.Down || !prey.Alive || prey.Ecology != this || prey.Mode == BestiaryEcoMode.Flee) return;
            if (!IsPrey(preyOf[m.FamilyIndex], prey.FamilyIndex)) return;
            CharacterMainControl pc = prey.Character;
            if (!pc.gameObject.activeInHierarchy || !BestiaryEcologyRules.HuntBolts((pc.transform.position - pos).sqrMagnitude)) return;
            AICharacterController preyAi = AiOf(prey);
            DamageReceiver busy = preyAi != null ? preyAi.searchedEnemy : null;
            if (busy != null && busy.health != null && ZombieModeDamageRuntime.IsPlayerSideAttack(busy.health.TryGetCharacter())) return;
            StartFlee(prey, BestiaryFleeCause.Chased, m.Character, now);
            bolts++;
        }

        /// <summary>拾荒走到认领的尸体跟前（ScoopReach 以内）：叼走附近地上的一叠百兽志材料（失物账 Scoop）。还叼着上一叠的不叼。</summary>
        private void TryScoop(BestiaryMember m, Vector3 pos)
        {
            // 闻声调查借用拾荒计时，不认领尸体。保留调查目标与计时，不能用 -1 查位置。
            if (m.CorpseSlot < 0) return;
            // 环形缓冲写满一圈后，原来的格子可能已指向另一具尸体，不能沿用旧认领。
            if (corpses.SerialAt(m.CorpseSlot) != m.CorpseSerial)
            {
                EndScavenge(m);
                return;
            }
            if (Lost == null) return;
            if (m.CarrySlot >= 0)
            {
                if (Lost.Carrying(m.CarrySlot, m.Character)) return;
                m.CarrySlot = -1;
            }
            float x, y, z;
            corpses.PositionAt(m.CorpseSlot, out x, out y, out z);
            Vector3 corpse = new Vector3(x, y, z);
            if ((pos - corpse).sqrMagnitude > BestiaryEcologyRules.ScoopReach * BestiaryEcologyRules.ScoopReach) return;
            int slot = Lost.Scoop(m.Character, corpse, BestiaryEcologyRules.ScoopRadius);
            if (slot < 0) return;
            m.CarrySlot = slot;
            scoops++;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "习性：" + families[m.FamilyIndex].Id + " 叼走地上的材料");
        }

        /// <summary>拾荒成员倒下（落在 at）或被收回（落回原处）：放下叼着的那叠。幂等。</summary>
        private void DropCarried(BestiaryMember m, Vector3 at, bool killed)
        {
            if (m.CarrySlot < 0) return;
            int slot = m.CarrySlot;
            m.CarrySlot = -1;
            if (Lost != null) Lost.CarrierGone(slot, m.Character, at, killed);
        }

        private static bool IsPrey(int[] prey, int familyIndex)
        {
            for (int i = 0; i < prey.Length; i++) if (prey[i] == familyIndex) return true;
            return false;
        }

        /// <summary>拾尸：照常状态、没交手、不是跟着活着领队的手下，认领最近的新尸体，巡逻点设到那里转一会儿。</summary>
        private void TryScavenge(BestiaryMember m, AICharacterController ai, Vector3 pos, float now)
        {
            bool following = m.LeaderLinked && !ReferenceEquals(m.Leader, null) && !m.Leader.Down && m.Leader.Alive;
#if BOSSRUSH_DEV
            F3GameplayValidationRunner.BestiaryStageIdleScavenger(m, ai);
#endif
            if (!BestiaryEcologyRules.CanScavenge(ai.searchedEnemy != null, m.Mode, following)) return;
            int slot = corpses.Find(pos.x, pos.y, pos.z, now, BestiaryEcologyRules.ScavengeRadius, m.LastCorpseSerial);
            if (slot < 0) return;
#if BOSSRUSH_DEV
            float seenX, seenY, seenZ;
            corpses.PositionAt(slot, out seenX, out seenY, out seenZ);
            if (!F3GameplayValidationRunner.BestiaryScavengeViewReady(m, new Vector3(seenX, seenY, seenZ))) return;
#endif
            GoScavenge(m, ai, slot, 0f, now);
        }

        /// <summary>认领这具尸体走过去，转 ScavengeSeconds 秒；travel 是远道来的另给的路上时间。</summary>
        private bool GoScavenge(BestiaryMember m, AICharacterController ai, int slot, float travel, float now)
        {
            int serial = corpses.SerialAt(slot);
            if (!corpses.Claim(slot, serial)) return false;
            m.CorpseSlot = slot;
            m.CorpseSerial = serial;
            m.LastCorpseSerial = serial;
            float x, y, z;
            corpses.PositionAt(slot, out x, out y, out z);
            Vector3 corpse = new Vector3(x, y, z);
            m.Mode = BestiaryEcoMode.Scavenge;
            m.ModeUntil = now + BestiaryEcologyRules.ScavengeSeconds + travel;
            ai.patrolPosition = corpse;
            ai.MoveToPos(corpse);
#if BOSSRUSH_DEV
            if (F3GameplayValidationRunner.BestiaryActingInView(m.Character)) m.DevScavenged = true;
#endif
            scavenges++;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "习性：" + families[m.FamilyIndex].Id + " 去拾尸");
            return true;
        }

        /// <summary>拾尸结束（到点或交上手）：退还认领、巡逻点回出生处。</summary>
        private void EndScavenge(BestiaryMember m)
        {
            m.Mode = BestiaryEcoMode.Normal;
            ReleaseCorpse(m);
            AICharacterController ai = AiOf(m);
            if (ai != null) ai.patrolPosition = m.Home;
        }

        private void ReleaseCorpse(BestiaryMember m)
        {
            if (m.CorpseSlot < 0) return;
            corpses.Release(m.CorpseSlot, m.CorpseSerial);
            m.CorpseSlot = -1;
        }

        // ---------------- 还原与关闭 ----------------

        /// <summary>活着的成员：把习性层改过的官方 AI 字段全部还原（感知、巡逻点、奔跑、领队），回到照常状态。</summary>
        private void RestoreMember(BestiaryMember m)
        {
            AICharacterController ai = AiOf(m);
            if (ai == null) return;
            Vector3 pos = m.Character.transform.position;
            RestorePerception(m, ai);
            if (m.Mode == BestiaryEcoMode.Flee)
            {
                ai.patrolPosition = pos;
                m.Character.SetRunInput(false);
            }
            else if (m.Mode == BestiaryEcoMode.Scavenge)
            {
                ReleaseCorpse(m);
                ai.patrolPosition = m.Home;
            }
            if (m.LeaderLinked) Unlink(m, true);
            if (m.LairReturning)
            {
                ai.patrolPosition = pos;
                m.Character.SetRunInput(false);
                m.LairReturning = false;
            }
            m.Mode = BestiaryEcoMode.Normal;
            m.Threat = null;
            m.Leader = null;
        }

        /// <summary>出击关闭：活着的成员还原改过的 AI 字段，全部退订、清空登记与尸体。场上的角色不销毁（BestiaryRaid.Dispose 的 B9）。</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            AbilityDispose();
            MechanicsDispose();
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                try
                {
                    if (m != null && !m.Down && m.Alive) RestoreMember(m);
                }
                catch (Exception e) { WarnOnce("关闭还原", e); }
                m.Unsubscribe();
                m.Ecology = null;
            }
            members.Clear();
            corpses.Clear();
            player = null;
        }

        // ---------------- 小工具 ----------------

        /// <summary>登记过的百兽志成员自己的官方 AI。习性层对官方 AI 的一切读写都经它取，不碰别的角色。</summary>
        private static AICharacterController AiOf(BestiaryMember m)
        {
            if (m == null) return null;
            CharacterMainControl c = m.Character;
            return c != null ? c.aiCharacterController : null;
        }

        private static bool LowHealth(Health h)
        {
            return h != null && BestiaryEcologyRules.LowHealth(h.CurrentHealth, h.MaxHealth);
        }

        private int IndexOf(BestiaryMember member)
        {
            for (int i = 0; i < members.Count; i++) if (ReferenceEquals(members[i], member)) return i;
            return -1;
        }

        private void WarnOnce(string where, Exception e)
        {
            if (warned) return;
            warned = true;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 习性" + where + "失败：" + e.Message);
        }

#if BOSSRUSH_DEV
        /// <summary>只读：填快照里的带队与习性计数。</summary>
        internal void DevObserve(ref BestiaryGuideSnapshot s)
        {
            int following = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                if (m == null || m.Down) continue;
                BestiaryMember leader = m.Leader;
                bool leaderAlive = !ReferenceEquals(leader, null) && !leader.Down && leader.Alive;
                if (BestiaryEcologyRules.Following(m.Alive, m.LeaderLinked, leaderAlive)) following++;
            }
            s.PackFollowing = following;
            s.FleeStarts = fleeStarts;
            s.RareFlees = rareFlees;
            s.Routs = routs;
            s.Scavenges = scavenges;
            s.Hunts = hunts;
            s.Calls = calls;
            int abilityUsesTotal;
            s.AbilityKinds = DevAbilityKinds(out abilityUsesTotal);
            s.AbilityUses = abilityUsesTotal;
        }
#endif
    }
}
