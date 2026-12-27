// ============================================================================
// BestiaryEcologyMechanicEffects.cs - 机制库 A 档的另一半：每帧与 10 Hz 转向、挨打时缩壳、打到玩家时的词条
// ============================================================================
// 与 BestiaryEcologyMechanics.cs（登记、每秒决定、代刷队列、闻声）同属 BestiaryEcology 的 partial；约定见那份文件头。
// 每帧（Frame → FrameMechanics，mechFrame 为假时一次布尔判断就返回）：
//   - 高跳的模型弧线（只改成员自己官方模型根的 localPosition，落地写回 Vector3.zero，同伏击的 Unsink）；
//   - 缩壳的护罩跟随与到点收起；玩家身上的吸附每跳结算、翻滚甩掉；糊泥到点摘掉；
//   - 转向按 BestiaryMechanicRules.GaitHz（10 Hz）节流，只给离玩家 GaitRadius（50 m）内、醒着、没在逃的成员：
//     绕圈改路（两次至少隔 MoveGap 秒、等寻路结果时不发）、拴桩 / 炮台目标出了半径 / 扇面就放手、包抄压住包抄点、没孵的蛋不认目标。
// 挨打（OnMemberHurt → MechanicStruck）：缩壳数连着挨了几下；缩着时减伤倍率经 GuardMultiplier → ShellMultiplier
//   （ReceiverDamageScaling 同一个登记，不另登记）：正面 0、侧面 / 背后照打并打断。
// 打到玩家（招式层的玩家挨打订阅 → MechanicPlayerHit）：吸附、骨折（官方 BoneCrackBuff）、糊泥（负重上限的官方运行时修饰）、啃耐久（护甲 / 头盔的官方耐久）。
// 6.14 打击感：只调特效库的一次性入口（HitPuff / Puff / Splash）与护罩（Hit / Break / Cancel），不震屏、不改时间；档位见交付说明。
// P11（2026-12-01）：每帧再管三件——还装着箱子的拟态（走近就现形，FrameMimics）、骑着的骑手（跟着坐骑走、坐骑没了落地，FrameMounts）、
//   吸附时主角脸上的那片墨（ShowVeil / CloseVeil，特效库 BestiaryFxLatchVeil）；骑着时骑手的减伤倍率乘进 ShellMultiplier。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryEcology
    {
        private static readonly BestiaryGait LeapGait = BestiaryMechanicRules.FindGait("leap");
        private int shellsUp;
        private bool steering;

        // ---------------- 每帧 ----------------

        /// <summary>返回下一帧还要不要进来：在跳的、缩着壳的、玩家身上挂着吸附 / 糊泥的、50 m 内有要转向的成员。</summary>
        private bool FrameMechanics(float now)
        {
            if (leaping > 0) leaping = FrameLeaps(now);
            if (shellsUp > 0) shellsUp = FrameShells(now);
            if (!ReferenceEquals(latchBy, null)) FrameLatch(now);
            if (!ReferenceEquals(mudOn, null) && (mudOn == null || now >= mudUntil)) ClearMud();
            if (disguised > 0) disguised = FrameMimics(now);
            if (riding > 0) riding = FrameMounts();
            if (now >= steerAt)
            {
                steerAt = now + 1f / BestiaryMechanicRules.GaitHz;
                steering = Steer(now);
            }
            return leaping > 0 || shellsUp > 0 || steering || !ReferenceEquals(latchBy, null) || !ReferenceEquals(mudOn, null) || disguised > 0 || riding > 0;
        }

        /// <summary>还装着箱子的拟态：主角走近到 MimicReveals 就现身；已经现身（挨打时招式层叫醒的）就现形扑人。返回还装着的只数。</summary>
        private int FrameMimics(float now)
        {
            CharacterMainControl p = player;
            Vector3 at = p != null ? p.transform.position : Vector3.zero;
            int n = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                BestiaryMechanicState st = m != null && !m.Down ? m.Mech : null;
                if (st == null || !st.Disguised) continue;
                try
                {
                    if (!m.Alive) continue;
                    if (m.Dormant && p != null && Team.IsEnemy(m.Team, p.Team)
                        && BestiaryMechanicJudge.MimicReveals(st.Gait, true, HorizontalD2(m.Character.transform.position, at)))
                        Emerge(m, BestiaryMechanicJudge.MimicLurk, null, now);
                    if (!m.Dormant) Reveal(m, st, now, true);
                    else n++;
                }
                catch (Exception e)
                {
                    WarnOnce("拟态", e);
                    st.Disguised = false;
                }
            }
            return n;
        }

        /// <summary>骑着的骑手：坐骑倒下 / 不在了 / 被推开就落地，否则根跟到坐骑身上。返回还骑着的只数。</summary>
        private int FrameMounts()
        {
            int n = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                BestiaryMechanicState st = m != null ? m.Mech : null;
                if (st == null || !st.Mounted) continue;
                try
                {
                    BestiaryMember steed = st.Steed;
                    bool steedOk = !ReferenceEquals(steed, null) && steed.Ecology == this && !steed.Down && steed.Alive;
                    if (m.Down || !m.Alive || !steedOk
                        || BestiaryMechanicJudge.Dismounts(true, HorizontalD2(m.Character.transform.position, steed.Character.transform.position)))
                    {
                        Dismount(m, st, !m.Down && m.Alive);
                        continue;
                    }
                    BestiaryMounts.Ride(m.Character, steed.Character);
                    n++;
                }
                catch (Exception e)
                {
                    WarnOnce("骑乘", e);
                    Dismount(m, st, false);
                }
            }
            return n;
        }

        /// <summary>骑手落地：解开互指、模型根回原位、放到坐骑侧边、打开移动（倒下的只解开）；felt 为真时扬一下尘、中档打击感。幂等。</summary>
        private void Dismount(BestiaryMember m, BestiaryMechanicState st, bool felt)
        {
            if (!st.Mounted) return;
            st.Mounted = false;
            BestiaryMember steed = st.Steed;
            st.Steed = null;
            if (!ReferenceEquals(steed, null) && steed.Mech != null && ReferenceEquals(steed.Mech.Rider, m)) steed.Mech.Rider = null;
            CharacterMainControl c = m.Character;
            if (c == null || m.Down || !m.Alive) return;
            CharacterMainControl sc = !ReferenceEquals(steed, null) ? steed.Character : null;
            Vector3 at = sc != null ? sc.transform.position : c.transform.position;
            BestiaryMounts.Alight(c, at);
            if (!felt) return;
            BestiaryAbilityFx.GaitMount(at, false);
            BestiaryHitFeel.Play(BestiaryHitScene.SignatureMoves, BestiaryHitTier.Medium, c.transform.position + Vector3.up, c.transform.position - at,
                BestiaryHitMaterial.Flesh, null, c, null);
        }

        /// <summary>吸附咬住主角：糊一片墨（挡 VeilFraction 那么宽，从哪一侧进来按种子散列）。同一时间一份。</summary>
        private void ShowVeil(BestiaryAffix latch)
        {
            CloseVeil();
            // 墨糊的是本机屏幕：房主倒下后「玩家」是队友的代理角色，咬住他不糊房主的屏。
            if (player == null || !player.IsMainCharacter) return;
            latchVeil = BestiaryFxLatchVeil.Show(BestiaryMechanicJudge.VeilFraction(latch), ((seed ^ ++mechSalt) & 1) == 0);
        }

        /// <summary>撤掉那片墨（翻滚甩掉、到点、咬它的没了、关闭）：当场销毁。幂等。</summary>
        private void CloseVeil()
        {
            BestiaryFxLatchVeil veil = latchVeil;
            latchVeil = null;
            if (veil != null) veil.Close();
        }

        /// <summary>高跳：模型根画一道抛物线（顶点 LeapGait.Height），到点或人没了就落地。返回还在跳的只数。</summary>
        private int FrameLeaps(float now)
        {
            int live = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                BestiaryMechanicState st = m != null ? m.Mech : null;
                if (st == null || !st.Leaping) continue;
                try
                {
                    float span = st.LeapEnd - st.LeapStart;
                    if (m.Down || !m.Alive || m.Character.characterModel == null || !ReferenceEquals(m.SunkModel, null) || now >= st.LeapEnd || !(span > 0f))
                    {
                        if (now >= st.LeapEnd && !m.Down && m.Alive) PlayMemberLeapFx(m, st, true);
                        Land(m, st);
                        continue;
                    }
                    float t = (now - st.LeapStart) / span;
                    Transform model = m.Character.characterModel.transform;
                    model.localPosition = new Vector3(0f, 4f * LeapGait.Height * t * (1f - t), 0f);
                    live++;
                }
                catch (Exception e)
                {
                    WarnOnce("高跳", e);
                    st.Leaping = false;
                }
            }
            return live;
        }

        private static void PlayMemberLeapFx(BestiaryMember member, BestiaryMechanicState state, bool landing)
        {
#if BOSSRUSH_DEV
            bool emitted = BestiaryAbilityFx.GaitLeap(member.Character.transform.position, BestiaryMechanicJudge.LeapSlam.Radius, landing);
            if (landing) member.DevLeapFx.Land(state.DevLeapSequence, emitted);
            else state.DevLeapSequence = member.DevLeapFx.Begin(emitted);
#else
            BestiaryAbilityFx.GaitLeap(member.Character.transform.position, BestiaryMechanicJudge.LeapSlam.Radius, landing);
#endif
        }

        /// <summary>落地：模型根写回官方原位（Vector3.zero）；伏击沉着的不动（归招式层）。幂等。</summary>
        private static void Land(BestiaryMember m, BestiaryMechanicState st)
        {
            st.Leaping = false;
            CharacterMainControl c = m.Character;
            if (c == null || c.characterModel == null || !ReferenceEquals(m.SunkModel, null)) return;
            Transform model = c.characterModel.transform;
            model.localPosition = Vector3.zero;
        }

        /// <summary>缩壳：护罩跟着走，到点收起。返回还缩着的只数。</summary>
        private int FrameShells(float now)
        {
            int up = 0;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                BestiaryMechanicState st = m != null ? m.Mech : null;
                if (st == null || !(st.ShellUntil > 0f)) continue;
                try
                {
                    if (m.Down || !m.Alive || now >= st.ShellUntil)
                    {
                        EndShell(st, false);
                        continue;
                    }
                    if (st.ShellFx != null) st.ShellFx.Follow(m.Character.transform.position);
                    up++;
                }
                catch (Exception e)
                {
                    WarnOnce("缩壳", e);
                    EndShell(st, false);
                }
            }
            return up;
        }

        /// <summary>收壳：清截止、护罩碎掉（打断 / 倒下）或淡出（到点 / 注销）。幂等。</summary>
        private static void EndShell(BestiaryMechanicState st, bool broken)
        {
            st.ShellUntil = 0f;
            BestiaryFxShield fx = st.ShellFx;
            st.ShellFx = null;
            if (fx == null) return;
            if (st.Owner != null && st.Owner.Character != null) BestiaryFxShellGlow.End(st.Owner.Character.transform, broken);
            if (broken) fx.Break();
            else fx.Cancel();
        }

        /// <summary>吸附：每 Tick 秒咬一口（经招式的 HitOne，按生命上限比例）；到点、咬它的倒下 / 被收回、玩家翻滚就松开。</summary>
        private void FrameLatch(float now)
        {
            BestiaryMember by = latchBy;
            CharacterMainControl v = latchOn;
            try
            {
                bool alive = v != null && v.Health != null && !v.Health.IsDead && by.Ecology == this && !by.Down && by.Alive;
                if (!alive || !BestiaryMechanicJudge.LatchHolds(latchUntil, now, v.Dashing))
                {
                    if (alive) BestiaryAbilityFx.Puff(v.transform.position, BestiaryFxStyle.Aurora);
                    latchBy = null;
                    latchOn = null;
                    CloseVeil();
                    return;
                }
                if (now < latchNext) return;
                latchNext = now + BestiaryMechanicJudge.LatchBite.Tick;
                if (HitOne(BestiaryMechanicJudge.LatchBite, v, ReferenceEquals(v, player), by.Character, MightOf(by),
                        by.Character.transform.position, false, now))
                    BestiaryAbilityFx.HitPuff(v.transform.position + Vector3.up, BestiaryFxStyle.Aurora);
            }
            catch (Exception e)
            {
                WarnOnce("吸附", e);
                latchBy = null;
                latchOn = null;
                CloseVeil();
            }
        }

        // ---------------- 10 Hz 转向 ----------------

        /// <summary>扫一遍要转向的成员（只看 50 m 内、醒着、在当前子场景里的）。返回这一轮有没有要转向的。</summary>
        private bool Steer(float now)
        {
            CharacterMainControl p = player;
            if (p == null) return false;
            Vector3 at = p.transform.position;
            float r2 = BestiaryMechanicRules.GaitRadius * BestiaryMechanicRules.GaitRadius;
            bool any = false;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                BestiaryMechanicState st = m != null && !m.Down ? m.Mech : null;
                if (st == null) continue;
                bool egg = st.Brood == BestiaryBroodKind.Egg && !st.Hatched;
                if (!egg && !st.Flanking && (st.Gait == null || !BestiaryMechanicJudge.Steers(st.Gait.Id))) continue;
                try
                {
                    if (!m.Alive || m.Dormant) continue;
                    CharacterMainControl c = m.Character;
                    if (!c.gameObject.activeInHierarchy) continue;
                    Vector3 pos = c.transform.position;
                    if (HorizontalD2(pos, at) > r2) continue;
                    AICharacterController ai = AiOf(m);
                    if (ai == null) continue;
                    any = true;
                    SteerMember(m, st, ai, pos, egg, now);
                }
                catch (Exception e) { WarnOnce("转向", e); }
            }
            return any;
        }

        private void SteerMember(BestiaryMember m, BestiaryMechanicState st, AICharacterController ai, Vector3 pos, bool egg, float now)
        {
            if (egg)
            {
                HoldEgg(ai);
                return;
            }
            if (m.Mode == BestiaryEcoMode.Flee)
            {
                st.Flanking = false;
                st.FlankTarget = null;
                return;
            }
            if (st.Flanking)
            {
                HoldFlank(m, st, ai, pos, now);
                return;
            }
            if (m.RushPhase != 0 || st.Leaping || st.Gait == null) return;
            bool engaged;
            CharacterMainControl target = TargetOf(m, ai, out engaged);
            if (!engaged) return;
            BestiaryGait g = st.Gait;
            Vector3 tp = target.transform.position;
            switch (g.Id)
            {
                case "orbit":
                {
                    float wx, wz;
                    int kind = BestiaryMechanicJudge.OrbitWaypoint(g, pos.x, pos.z, tp.x, tp.z, st.Sign, out wx, out wz);
                    if (kind == 0 || now < st.MoveAt || ai.WaitingForPathResult()) return;
                    st.MoveAt = now + BestiaryMechanicJudge.MoveGap;
                    ai.MoveToPos(new Vector3(wx, pos.y, wz));
                    BestiaryAbilityFx.GaitOrbit(pos, new Vector3(wx, pos.y, wz));
                    RecordMechanicUse(m, BestiaryMechanic.Orbit);
                    return;
                }
                case "tether":
                    if (BestiaryMechanicJudge.TetherHolds(g, HorizontalD2(m.Home, tp))) return;
                    Disengage(m, ai);
                    RecordMechanicUse(m, BestiaryMechanic.Tether);
                    return;
                case "turret":
                    if (BestiaryMechanicJudge.TurretCovers(g, st.Facing.x, st.Facing.z, tp.x - pos.x, tp.z - pos.z)) return;
                    Disengage(m, ai);
                    RecordMechanicUse(m, BestiaryMechanic.Turret);
                    return;
            }
        }

        /// <summary>拴桩 / 炮台：目标出了半径 / 扇面就放手，巡逻点钉回出生处（离开半径或绕到背后就安全）。</summary>
        private static void Disengage(BestiaryMember m, AICharacterController ai)
        {
            ai.searchedEnemy = null;
            ai.noticed = false;
            ai.patrolPosition = m.Home;
        }

        /// <summary>包抄中：压住包抄点；到了、到点或目标没了就松手，盯回原目标（冲锋马上可以起跑）。</summary>
        private void HoldFlank(BestiaryMember m, BestiaryMechanicState st, AICharacterController ai, Vector3 pos, float now)
        {
            DamageReceiver r = st.FlankTarget;
            bool targetOk = r != null && r.health != null && !r.health.IsDead;
            float reach = BestiaryMechanicJudge.FlankReach;
            if (!targetOk || now >= st.FlankUntil || HorizontalD2(pos, st.FlankPoint) <= reach * reach)
            {
                st.Flanking = false;
                st.FlankTarget = null;
                ai.patrolPosition = m.Home;
                if (!targetOk) return;
                ai.searchedEnemy = r;
                ai.SetNoticedToTarget(r);
                st.GaitReadyAt = 0f;
                return;
            }
            ai.searchedEnemy = null;
            ai.noticed = false;
            ai.patrolPosition = st.FlankPoint;
            if (now < st.MoveAt || ai.WaitingForPathResult()) return;
            st.MoveAt = now + BestiaryMechanicJudge.MoveGap;
            ai.MoveToPos(st.FlankPoint);
        }

        // ---------------- 挨打：缩壳 ----------------

        /// <summary>OnMemberHurt 调：缩壳数连着挨了几下（效果伤害不算），够数就缩。</summary>
        private void MechanicStruck(BestiaryMember m, DamageInfo info, float now)
        {
            BestiaryMechanicState st = m.Mech;
            if (st == null || st.Shell == null || info.isFromBuffOrEffect || st.ShellUntil > now) return;
            st.ShellHits = BestiaryMechanicJudge.ShellHits(st.Shell, st.ShellHits, st.ShellLastHit, now);
            st.ShellLastHit = now;
            if (BestiaryMechanicJudge.ShellTrips(st.Shell, st.ShellHits, st.ShellReadyAt, now, false)) StartShell(m, st, now);
        }

        /// <summary>缩起来：Duration 秒正面打不进、原地不动，护罩罩住；冷却从收壳算起。</summary>
        private void StartShell(BestiaryMember m, BestiaryMechanicState st, float now)
        {
            BestiaryAffix a = st.Shell;
            st.ShellHits = 0;
            st.ShellUntil = now + a.Duration;
            st.ShellReadyAt = st.ShellUntil + a.Cooldown;
            RegisterGuard(m);
            if (st.ShellFx == null) st.ShellFx = BestiaryFxShield.Create(m.Character.transform.position, 1.1f, BestiaryFxStyle.Glass);
            BestiaryFxShellGlow.Attach(m.Character.transform, a.Duration);
            ApplyBoost(m, -BestiaryAbilityRules.RootSlow, 0f, st.ShellUntil);
            shellsUp++;
            mechFrame = true;
            RecordMechanicUse(m, BestiaryMechanic.Shell);
        }

        /// <summary>
        /// GuardMultiplier 调（DamageReceiver.Hurt 前缀里）：缩着时正面 0（护罩闪一下）；侧面 / 背后照打并打断（护罩碎、解开定身）。
        /// 骑着的骑手再乘 MountGuard（先打坐骑）。都没有是 1。
        /// </summary>
        private float ShellMultiplier(BestiaryMember m, DamageInfo info, float now)
        {
            BestiaryMechanicState st = m.Mech;
            if (st == null) return 1f;
            float mount = BestiaryMechanicJudge.MountScale(st.Mounted);
            if (st.Shell == null || !(st.ShellUntil > now)) return mount;
            CharacterMainControl c = m.Character;
            if (c == null) return mount;
            Vector3 pos = c.transform.position;
            Vector3 from = info.fromCharacter != null ? info.fromCharacter.transform.position : info.damagePoint;
            Vector3 forward = FacingOf(c);
            bool front = BestiaryAbilityRules.InFront(forward.x, forward.z, from.x - pos.x, from.z - pos.z, BestiaryMechanicJudge.ShellFront);
            float scale = BestiaryMechanicJudge.ShellScale(true, front);
            if (scale < 1f)
            {
                if (now >= m.GuardFlashAt)
                {
                    m.GuardFlashAt = now + BestiaryAbilityRules.GuardFlashGap;
                    if (st.ShellFx != null) st.ShellFx.Hit(info.damagePoint);
                }
                return scale * mount;
            }
            EndShell(st, true);
            BestiaryHitFeel.Play(BestiaryHitScene.BreakInterrupt, BestiaryHitTier.Medium, info.damagePoint, pos - from, BestiaryHitMaterial.Metal,
                info.fromCharacter, c, m.Body); // 6.14「打断缩壳」：碎壳、顿帧、硬直
            if (m.Boosted && m.BoostSpeed < 0f) EndBoost(m);
            return scale * mount;
        }

        // ---------------- 打到玩家 ----------------

        /// <summary>招式层的玩家挨打订阅调（不是效果伤害、打人的是登记成员）：这只身上有的命中词条各判一次。</summary>
        private void MechanicPlayerHit(BestiaryMember attacker, CharacterMainControl victim, float now)
        {
            BestiaryMechanicState st = attacker.Mech;
            if (st == null || attacker.Down || victim == null) return;
            ApplyHitAffixes(attacker, st, victim, now, false);
        }

        /// <param name="forced">只有 Dev 全自动验收触发时为真：概率词条当场必中。</param>
        private void ApplyHitAffixes(BestiaryMember m, BestiaryMechanicState st, CharacterMainControl victim, float now, bool forced)
        {
            Health h = victim.Health;
            if (h == null || h.IsDead) return;
            Vector3 at = victim.transform.position;
            if (st.Latch != null && ReferenceEquals(latchBy, null) && !BestiaryWards.Immune(victim, BestiaryWard.Latch)
                && (forced || BestiaryMechanicJudge.Rolls(st.Latch, UnityEngine.Random.value)))
            {
                latchBy = m;
                latchOn = victim;
                latchUntil = now + st.Latch.Duration;
                latchNext = now + st.Latch.Tick;
                mechFrame = true;
                RecordMechanicUse(m, BestiaryMechanic.Latch);
                BestiaryAbilityFx.HitPuff(at + Vector3.up, BestiaryFxStyle.Aurora);
                if (ReferenceEquals(victim, player)) ShowVeil(st.Latch);
            }
            if (st.BoneCrack != null && (forced || BestiaryMechanicJudge.Rolls(st.BoneCrack, UnityEngine.Random.value)))
            {
                Duckov.Buffs.Buff crack = Duckov.Utilities.GameplayDataSettings.Buffs.BoneCrackBuff;
                if (crack != null)
                {
                    victim.AddBuff(crack, m.Character, 0);
                    RecordMechanicUse(m, BestiaryMechanic.BoneCrack);
                    BestiaryAbilityFx.AffixBoneCrack(at + Vector3.up * 0.6f);
                }
            }
            if (st.Mud != null) ApplyMud(m, victim, st.Mud, now);
            if (st.Gnaw != null && now >= st.GnawReadyAt) Gnaw(m, st, victim, now);
        }

        /// <summary>糊泥：把负重上限压到「再重一档」（MudWeightPercent），Duration 秒；同一个人再挨就只续时长。超重了不再压。</summary>
        private void ApplyMud(BestiaryMember m, CharacterMainControl victim, BestiaryAffix a, float now)
        {
            if (BestiaryWards.Immune(victim, BestiaryWard.Mud)) return;
            if (ReferenceEquals(mudOn, victim) && mudRecords.Count > 0)
            {
                mudUntil = now + a.Duration;
                return;
            }
            ClearMud();
            if (victim.CharacterItem == null) return;
            float percent = BestiaryMechanicJudge.MudWeightPercent(victim.CharacterItem.TotalWeight, victim.MaxWeight);
            if (!(percent < 0f) || !RuntimeStatModifierTracker.TryAdd(victim, StatMaxWeight, percent, this, mudRecords, ModifierContext)) return;
            mudOn = victim;
            mudUntil = now + a.Duration;
            mechFrame = true;
            RecordMechanicUse(m, BestiaryMechanic.Mud);
            BestiaryAbilityFx.AffixMud(victim.transform.position);
        }

        /// <summary>摘掉糊泥（到点、换人、关闭）。幂等。</summary>
        private void ClearMud()
        {
            RuntimeStatModifierTracker.RemoveAll(mudRecords, ModifierContext);
            mudOn = null;
            mudUntil = 0f;
        }

        /// <summary>啃耐久：护甲与头盔各啃掉满耐久的 Damage 比例（官方耐久，能修）；冷却 Cooldown 秒。</summary>
        private void Gnaw(BestiaryMember m, BestiaryMechanicState st, CharacterMainControl victim, float now)
        {
            st.GnawReadyAt = now + st.Gnaw.Cooldown;
            bool armor = GnawSlot(victim.ArmorSlot(), st.Gnaw);
            bool helmet = GnawSlot(victim.HelmatSlot(), st.Gnaw);
            if (!armor && !helmet) return;
            RecordMechanicUse(m, BestiaryMechanic.ArmorGnaw);
            BestiaryAbilityFx.AffixArmorGnaw(victim.transform.position + Vector3.up * 1.2f);
        }

        private static bool GnawSlot(ItemStatsSystem.Items.Slot slot, BestiaryAffix a)
        {
            ItemStatsSystem.Item item = slot != null ? slot.Content : null;
            if (item == null) return false;
            float bite = BestiaryMechanicJudge.GnawAmount(a, item.MaxDurability, item.Durability);
            if (!(bite > 0f)) return false;
            item.Durability = item.Durability - bite;
            return true;
        }
    }
}
