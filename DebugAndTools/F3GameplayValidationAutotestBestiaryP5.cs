#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP5.cs - 百兽志全自动验收：机制库 A 档（P5）的动作与断言（Dev 构建专用）
// ============================================================================
// 口径、会话与通用动作在 F3GameplayValidationAutotestBestiary.cs；那边的名单与分派各加了一行转到这里。
// 动作 bestiary_trigger:<机制 id>[:<家族>]：在已刷出的这个家族里挑一只（包抄、治疗挑离主角最远的，其余挑最近的），
//   经 BestiaryRaid.DevTriggerMechanic 把这条机制当场发起一次（只改这一趟的内存）；
//   分裂 / 自爆 / 亡语留场挂上后以主角为来源打倒它，缩壳挂上后连打四下小伤，闻声先经官方 AIMainBrain.MakeSound 在它旁边放一声枪响，
//   击杀方式以主角为来源打一下必暴击（官方 Health.Hurt 按 critRate 定 crit）的致死伤害；
//   骨折核到官方 BoneCrackBuff 挂在主角身上后当场摘掉（测试角色不带着骨折回基地），糊泥与吸附到点自己摘、关出击时兜底摘。
// 断言 mech_ge:<机制 id>:<次数>：这一趟这条机制生效过的次数（习性层的计数，只读）。
// 断言 mech_clean：机制库没有残留——池子里没有主人已注销的状态、玩家身上没挂着吸附 / 糊泥；出击关了以后另要求枪声已退订
//   （读最后见过的那一趟，习性层对象关了还在）。
// 会写状态的入口第一句过 AutotestWriteAllowed（专用测试档门，F3AutotestOrchestratorGuard 的 MUST_GATE）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>机制库验收最后见过的出击：出图后 mech_clean 读它的残留（习性层对象关了还在）。</summary>
        private BestiaryRaid _bestiaryP5Raid;

        private static bool BestiaryP5Observed(BestiaryMember member, BestiaryMechanic mechanism, int before)
        {
            if (member.DevMechanicUses(mechanism) > before) return true;
            // 盲听没有主动发起事件，DevTrigger 已核本实例视距。骑上后再试仍读同一只的骑乘状态。
            return mechanism == BestiaryMechanic.BlindHearing
                || (mechanism == BestiaryMechanic.Mount && member.Mech != null && member.Mech.Mounted);
        }

        private IEnumerator BestiaryTriggerMechanic(F3AutotestStepRecord record, string id, string selector)
        {
            string label = "action:bestiary_trigger:" + id, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            _bestiaryP5Raid = raid;
            BestiaryMechanic mechanic = BestiaryMechanicJudge.Parse(id);
            if (mechanic == BestiaryMechanic.None) { AutotestFail(record, label, "unknown_mechanic", id, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            List<BestiaryMember> found = BestiaryMembers(string.IsNullOrEmpty(selector) ? "any" : selector);
            if (player == null || found.Count == 0)
            {
                AutotestFail(record, label, player == null ? "no_player" : "no_member_of_" + selector, null, true);
                yield break;
            }
            // 包抄要「后面那只」、治疗要「没挨打的那只」：挑离主角最远的（最近的那只正面咬 / 是 hurt 打过的那只）。
            BestiaryMember m = mechanic == BestiaryMechanic.Flank || mechanic == BestiaryMechanic.Heal ? found[found.Count - 1] : found[0];
            int before = m.DevMechanicUses(mechanic);
            string why;
            bool killed = false;
            switch (mechanic)
            {
                case BestiaryMechanic.Headshot:
                    why = BestiaryHeadshotKill(m, player);
                    killed = why == null;
                    break;
                case BestiaryMechanic.Hear:
                {
                    Vector3 at = m.Character.transform.position + Vector3.right * 8f;
                    AIMainBrain.MakeSound(new AISound { pos = at, radius = 30f, fromTeam = player.Team, soundType = SoundTypes.combatSound, fromCharacter = player });
                    why = raid.DevTriggerMechanic(mechanic, m, player);
                    break;
                }
                default:
                    why = raid.DevTriggerMechanic(mechanic, m, player);
                    if (why != null) break;
                    if (mechanic == BestiaryMechanic.Split || mechanic == BestiaryMechanic.Explode || mechanic == BestiaryMechanic.DeathField)
                    {
                        killed = HurtAutotestToDeath(m.Character, player);
                        if (!killed) why = "kill_failed";
                    }
                    else if (mechanic == BestiaryMechanic.Shell) why = BestiaryShellHits(m, player);
                    else if (mechanic == BestiaryMechanic.BoneCrack) why = BestiaryClearBoneCrack(record, player);
                    break;
            }
            if (killed) _autotest.LastKilled++;
            string metrics = "member=" + m.FamilyId + ",mechanic=" + id + ",uses_before=" + before;
            record.Notes.Add("trigger:" + metrics);
            if (why != null) { AutotestFail(record, label, why, metrics, true); yield break; }
            float until = Time.realtimeSinceStartup + (mechanic == BestiaryMechanic.Mount ? 15f : 3f);
            while (!BestiaryP5Observed(m, mechanic, before) && !ShouldAbort() && Time.realtimeSinceStartup < until) yield return null;
            bool observed = BestiaryP5Observed(m, mechanic, before);
            if (!observed && !ShouldAbort())
                AutotestFail(record, label, "target_mechanic_not_seen", metrics + ",uses_after=" + m.DevMechanicUses(mechanic), true);
            else if (observed)
                record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics + ",uses_after=" + m.DevMechanicUses(mechanic)));
            yield return WaitAutotestReal(0.6f);
        }

        /// <summary>以主角为来源打一下致死伤害、暴击率拉满（官方 Health.Hurt 按 critRate 定 crit，与枪械爆头同一个字段）。</summary>
        private static string BestiaryHeadshotKill(BestiaryMember m, CharacterMainControl player)
        {
            Health health = m.Character.Health;
            if (health == null || health.IsDead) return "member_dead";
            try
            {
                DamageInfo damage = new DamageInfo(player);
                damage.damageValue = health.CurrentHealth + health.MaxHealth;
                damage.ignoreArmor = true;
                damage.critRate = 1f;
                damage.toDamageReceiver = m.Character.mainDamageReceiver;
                damage.damagePoint = m.Character.transform.position + Vector3.up * 1.4f;
                health.Hurt(damage);
            }
            catch (Exception e) { return "hurt_threw:" + e.GetType().Name; }
            return health.IsDead ? null : "not_dead";
        }

        /// <summary>缩壳：以主角为来源连打四下小伤（每下生命上限的 2%），连着挨够数就该缩。</summary>
        private static string BestiaryShellHits(BestiaryMember m, CharacterMainControl player)
        {
            Health health = m.Character.Health;
            for (int k = 0; k < 4 && health != null && !health.IsDead; k++)
            {
                try
                {
                    DamageInfo damage = new DamageInfo(player);
                    damage.damageValue = Mathf.Max(1f, health.MaxHealth * 0.02f);
                    damage.ignoreArmor = true;
                    damage.toDamageReceiver = m.Character.mainDamageReceiver;
                    damage.damagePoint = m.Character.transform.position + Vector3.up;
                    health.Hurt(damage);
                }
                catch (Exception e) { return "hurt_threw:" + e.GetType().Name; }
            }
            return health == null ? "no_health" : null;
        }

        /// <summary>
        /// 骨折挂的是官方 BoneCrackBuff（真实状态）：核到挂上了就当场摘掉，测试角色不带着骨折回基地。
        /// 计数由 mech_ge 核；这里只核官方状态确实在主角身上。
        /// </summary>
        private static string BestiaryClearBoneCrack(F3AutotestStepRecord record, CharacterMainControl player)
        {
            Duckov.Buffs.Buff crack = Duckov.Utilities.GameplayDataSettings.Buffs.BoneCrackBuff;
            if (crack == null) return "no_bone_crack_buff";
            bool had = player.HasBuff(crack.ID);
            if (had) player.RemoveBuff(crack.ID, false);
            record.Notes.Add("bone_crack_buff=" + (had ? "present,removed" : "missing"));
            return had ? null : "bone_crack_buff_missing";
        }

        /// <summary>mech_ge / mech_clean（只读）。</summary>
        private F3AutotestAssertion EvaluateBestiaryP5Assert(string label, string[] args)
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid != null) _bestiaryP5Raid = raid;
            switch (Arg(args, 0))
            {
                case "mech_ge":
                {
                    if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
                    string id = Arg(args, 1);
                    BestiaryMechanic mechanic = BestiaryMechanicJudge.Parse(id);
                    if (mechanic == BestiaryMechanic.None) return AutotestAssertion(label, "FAIL", "unknown_mechanic", id);
                    int uses = raid.DevMechanicUses(mechanic), want = ArgInt(args, 2, 1);
                    return AutotestBool(label, uses >= want, "mechanic_not_seen", "mechanic=" + id + ",uses=" + uses + ",want=" + want);
                }
                case "mech_clean":
                {
                    BestiaryRaid seen = raid != null ? raid : _bestiaryP5Raid;
                    if (seen == null) return AutotestAssertion(label, "FAIL", "no_bestiary_raid_seen", null);
                    int states;
                    bool effects, listening;
                    string metrics = seen.DevMechanicResidue(out states, out effects, out listening);
                    bool closed = !ReferenceEquals(raid, seen);
                    bool clean = states == 0 && !effects && (!closed || !listening);
                    return AutotestBool(label, clean, "mechanic_residue", metrics + ",raid_closed=" + closed);
                }
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }
    }
}
#endif
