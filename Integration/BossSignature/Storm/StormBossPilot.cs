// ============================================================================
// StormBossPilot.cs - 岚化巢穴主的出招调度：选招、开必杀、断招倒地、掉件
// ============================================================================
// owner 是 BestiaryLairs（造好岚化巢穴主时建，每帧 Drive，倒下 / 收回时 End）。返回真的那一帧由这里说往哪走、朝哪。
// 旧招（习性层的家族招式、岚染词条）照放，填在两招之间；这边放招时把它们的冷却往后推，不会叠在一起。
// 半血开必杀：进画面、够得着、隔 12 秒；放完站 1.5 秒。必杀打不断，只能躲。
// 断招：普通招从起手到收势身上亮一处金光，站到那一面打，三处各攒各的、攒着不清；打满就断、倒地 3 秒。
//   断下来掉岚晶和本地岚染材料，每处巢有上限。岚染装备只在打死后掉一件（BestiaryDrops）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>一处巢穴断招掉过几回东西。巢穴主跑远会收回、走近再刷，记在它身上的话来回跑就能一直刷。</summary>
    internal sealed class StormBreakTally { internal int Paid; }

    internal sealed class StormBossPilot
    {
        internal struct Entry
        {
            internal readonly Func<StormBossMove> Make;
            /// <summary>主角在多近以内才放；必杀从起手到落地几秒（眼光亮多久）。</summary>
            internal readonly float Reach, Warn;
            internal Entry(Func<StormBossMove> make, float reach, float warn = 0f) { Make = make; Reach = reach; Warn = warn; }
        }

        internal readonly StormBossActor Actor;
        private readonly string familyId;
        private readonly int biome;
        private readonly Entry[] moves;
        private readonly Entry ultimate;
        private readonly bool burns;
        private readonly BossMoveBag bag;
        private readonly float[] dealt = new float[3];
        private readonly StormBreakTally tally;
        private int broken;
        private bool phaseOpen, warmed;
        private IEnumerator routine;
        private StormBossMove current;
        private bool ultimateRunning;
        private int pending = -1;
        private float moveAt, ultimateAt, restUntil, downUntil, engagedAt = -1f;
        private StormBossSite site;
        private StormWeakSpot spot;
        private BossSignatureTell tell;

        /// <summary>读数（实机验收读回）：各招放过几次、必杀几次、断过几次。</summary>
        internal readonly int[] Uses;
        internal int Ultimates, Breaks;

        internal bool Busy { get { return routine != null; } }
        /// <summary>正放招、喘气或倒地：这时别的本事（雷云打散）先等等。</summary>
        internal bool Holding(float now) { return routine != null || now < restUntil; }

        private StormBossPilot(string familyId, StormBossActor actor, Entry[] moves, Entry ultimate, bool burns, StormBreakTally tally)
        {
            this.tally = tally ?? new StormBreakTally();
            this.familyId = familyId;
            this.moves = moves;
            this.ultimate = ultimate;
            this.burns = burns;
            Actor = actor;
            biome = BestiaryDropRules.BiomeOfFamily(familyId);
            Uses = new int[moves.Length];
            int[] all = new int[moves.Length];
            for (int i = 0; i < all.Length; i++) all[i] = i;
            bag = new BossMoveBag(all);
        }

        /// <summary>这只岚化巢穴主的新招；不认识的家族返回 null。tally 归巢穴管，跑远了重刷的那只接着算。</summary>
        internal static StormBossPilot For(string familyId, BestiaryMember member, BestiaryBody body, Vector3 center, float radius, StormBreakTally tally)
        {
            Entry[] moves;
            Entry ultimate;
            bool burns;
            // 联机房间里岚化巢穴主只用旧招（BossSignatureStrike.Available）：新招的演出与判定只认本机主角。
            if (!BossSignatureStrike.Available) return null;
            if (!StormLairMoves.Of(familyId, out moves, out ultimate, out burns)) return null;
            var actor = new StormBossActor(member, body, StormInk.Of(familyId), center, radius);
            actor.DamageScale = StormBossRules.DamageScale(StormSurgeBuff.Strength());
            var pilot = new StormBossPilot(familyId, actor, moves, ultimate, burns, tally);
            member.StormStruck = pilot.Struck;
            return pilot;
        }

        // ---------------- 每帧 ----------------

        /// <summary>engaged：正追着主角（新招只对玩家用）；free：身体这会儿没在做别的（没出旧招、没钻地、没散开）。返回真 = 这一帧归这里管。</summary>
        internal bool Drive(bool engaged, bool free, float now, float dt)
        {
            Actor.Step(now, dt);
            if (now < downUntil) { Down(now); return true; }
            if (routine != null)
            {
                Hush(now);
                bool more;
                try { more = routine.MoveNext(); }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[StormBoss] [WARNING] " + familyId + " 出招出错: " + e);
                    more = false;
                    current.Stop();
                }
                if (more)
                {
                    if (!ultimateRunning) Actor.Steer(StormBossRules.TurnRate(Actor.Velocity.magnitude));
                    return true;
                }
                Finish(now);
                return true;
            }
            if (now < restUntil)
            {
                // 喘气时金光还亮着，转身照样慢：招短的那几只也绕得到背后
                Hush(now);
                Actor.Face(Actor.ToPlayer);
                Actor.Steer(spot != null ? StormBossRules.LitTurn : StormBossRules.RestTurn);
                return true;
            }
            if (spot != null) { spot.End(0.3f); spot = null; }
            if (!engaged || !BossSignatureStrike.Available) { engagedAt = -1f; return false; }
            if (engagedAt < 0f)
            {
                engagedAt = now;
                moveAt = Mathf.Max(moveAt, now + StormBossRules.FirstMove);
            }
            if (burns && !warmed) warmed = BossSignatureFx.Warm();
            Health h = Actor.Boss.Health;
            if (!phaseOpen && h != null && h.MaxHealth > 0f && h.CurrentHealth <= h.MaxHealth * StormBossRules.UltimateLife)
            {
                phaseOpen = true;
                ultimateAt = now + BossSignatureRules.UltimateFirstDelay;
            }
            if (!free) return false;
            float distance = Actor.Distance;
            if (BossSignatureRules.UltimateReady(phaseOpen, BossSignatureStrike.InView(Actor.Boss), distance <= ultimate.Reach, now, ultimateAt))
            {
                ultimateRunning = true;
                Ultimates++;
                Start(ultimate);
                return true;
            }
            if (now < moveAt) return false;
            if (pending < 0) pending = bag.Next(UnityEngine.Random.value);
            if (pending < 0 || distance > moves[pending].Reach) return false;
            Uses[pending]++;
            Entry entry = moves[pending];
            pending = -1;
            ultimateRunning = false;
            Start(entry);
            return true;
        }

        private void Start(Entry entry)
        {
            Hush(Actor.Now);
            Actor.Hold();
            current = entry.Make();
            if (ultimateRunning) tell = BossSignatureTell.Begin(Actor.Boss, Actor.Member, entry.Warn);
            else
            {
                site = StormBossRules.NextSite(broken, UnityEngine.Random.value);
                spot = StormWeakSpot.Begin(Actor.Boss, Actor.Body, Actor.Member, site, dealt[(int)site] / StormBossRules.BreakDamage);
            }
            routine = current.Begin(Actor);
            try { routine.MoveNext(); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StormBoss] [WARNING] " + familyId + " 起手出错: " + e);
                current.Stop();
                Finish(Actor.Now);
            }
        }

        private void Finish(float now)
        {
            routine = null;
            current = null;
            restUntil = now + (ultimateRunning ? BossSignatureRules.UltimateRest : StormBossRules.MoveRest);
            moveAt = restUntil + StormBossRules.MoveGap;
            if (ultimateRunning) ultimateAt = now + BossSignatureRules.UltimateInterval;
            ultimateRunning = false;
        }

        /// <summary>压住旧招：放新招、站着喘气、倒地时家族招式和岚染词条都等着。</summary>
        private void Hush(float now)
        {
            BestiaryMember m = Actor.Member;
            float until = now + 1f;
            if (m.AbilityReadyAt < until) m.AbilityReadyAt = until;
            if (m.StormAffixReadyAt < until) m.StormAffixReadyAt = until;
            if (m.SurgeReadyAt < until + 1f) m.SurgeReadyAt = until + 1f;
        }

        // ---------------- 断招 ----------------

        /// <summary>挨了一下（BestiaryEcology.OnMemberHurt 转来）：站在亮的那一面打的才算。</summary>
        private void Struck(DamageInfo info)
        {
            if (ultimateRunning || spot == null || Actor.Now < downUntil) return;
            CharacterMainControl from = info.fromCharacter;
            if (from == null || !(info.finalDamage > 0f) || !ZombieModeDamageRuntime.IsPlayerSideAttack(from)) return;
            Vector3 facing = Actor.Boss.CurrentAimDirection, to = from.transform.position - Actor.At;
            if (StormBossRules.SiteOf(facing.x, facing.z, to.x, to.z) != site) return;
            int i = (int)site;
            dealt[i] += BossKillPace.Raw(Actor.Boss.Health, info) * (StormBossRules.Counters(familyId, info.fromWeaponItemID) ? StormBossRules.CounterFactor : 1f);
            spot.Feed(dealt[i] / StormBossRules.BreakDamage);
            if (dealt[i] >= StormBossRules.BreakDamage) Break(info);
        }

        private void Break(DamageInfo info)
        {
            int i = (int)site;
            dealt[i] = 0f;
            Breaks++;
            Vector3 at = Actor.At, from = info.fromCharacter.transform.position;
            spot.Shatter();
            spot = null;
            if (current != null) current.Stop();
            Finish(Actor.Now);
            downUntil = Actor.Now + StormBossRules.BreakSeconds;
            restUntil = downUntil;
            moveAt = downUntil + 1.2f;
            if (phaseOpen && ultimateAt < downUntil + 2f) ultimateAt = downUntil + 2f;
            BestiaryHitFeel.Play(BestiaryHitScene.BreakInterrupt, BestiaryHitTier.Heavy, at + Vector3.up, at - from, BestiaryHitMaterial.Metal, info.fromCharacter, Actor.Boss, Actor.Body);
            Reward(at + (from - at).normalized * 1.4f);
            broken |= 1 << i;
        }

        /// <summary>断一招掉岚晶和本地岚染材料，这处巢掉满 BreakRewards 回就不再掉。</summary>
        private void Reward(Vector3 at)
        {
            if (tally.Paid >= StormBossRules.BreakRewards) return;
            tally.Paid++;
            at.y = Actor.At.y;
            BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, 3, at);
            int material = BestiaryItemIds.StormMaterial(biome);
            if (material > 0) BestiaryDrops.DropStack(material, 1, at);
        }

        /// <summary>倒地的三秒：垮下去、喘、最后半秒撑起来。</summary>
        private void Down(float now)
        {
            Hush(now);
            float t = StormBossRules.BreakSeconds - (downUntil - now), rise = BossSignatureFx.Smooth((t - (StormBossRules.BreakSeconds - 0.5f)) / 0.5f);
            float fall = BossSignatureFx.EaseIn(t / 0.22f) * (1f - rise), sway = Mathf.Sin(t * 4.2f) * 2.2f * fall;
            BestiaryBodyPose pose = BestiaryBodyPose.Rest;
            pose.Pitch = 16f * fall;
            pose.Roll = 7f * fall + sway;
            pose.Offset = Vector3.down * (0.12f * fall);
            pose.Stretch = new Vector3(1f + 0.09f * fall, 1f - 0.18f * fall, 1f + 0.09f * fall);
            Actor.Pose(pose);
        }

        // ---------------- 收尾 ----------------

        /// <summary>倒下、收回、出图：没落地的演出收掉。幂等。</summary>
        internal void End()
        {
            if (Actor.Member != null) Actor.Member.StormStruck = null;
            if (current != null) current.Stop();
            if (spot != null) spot.End(0.2f);
            if (tell != null) tell.End(0.1f);
            routine = null;
            current = null;
            spot = null;
            tell = null;
        }

#if BOSSRUSH_DEV
        /// <summary>实机逐招验收：点名放一招（index 等于普通招数时放必杀）。正忙着就先收掉。</summary>
        internal void DevCast(int index)
        {
            if (current != null) current.Stop();
            if (spot != null) spot.End(0.1f);
            routine = null;
            spot = null;
            downUntil = restUntil = 0f;
            ultimateRunning = index >= moves.Length;
            if (ultimateRunning) Ultimates++; else Uses[index]++;
            Start(ultimateRunning ? ultimate : moves[index]);
        }

        internal string DevDescribe()
        {
            return familyId + " uses=" + string.Join("/", Array.ConvertAll(Uses, u => u.ToString())) + " ult=" + Ultimates + " breaks=" + Breaks
                + " dealt=" + string.Join("/", Array.ConvertAll(dealt, d => d.ToString("0"))) + " busy=" + Busy + " open=" + phaseOpen;
        }
#endif
    }
}
