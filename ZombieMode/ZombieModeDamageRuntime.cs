using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    // 独立补丁类：InjectBeforeHealthLoss 在官方 IL 变化时抛出拒绝安装，逐类安装器只让本类失效，
    // 不牵连 BossRushHealthHurtContextPatch 的 Mode G 屏障、逆鳞无敌与 Boss 致死钳制。
    // 拆分版不随丧尸包开关：残日盾片与止语钟罩的护盾吸收也走这个注入点，丧尸部分在模式没开时直接返回。
    [HarmonyPatch(typeof(Health), nameof(Health.Hurt))]
    [BossRushAlwaysOn("残日盾片与止语钟罩的护盾吸收跟着物品走")]
    internal static class ZombieModeHealthHurtDamagePatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return ZombieModeDamageRuntime.InjectBeforeHealthLoss(instructions);
        }
    }

    // 注入点：官方完成护甲/暴击/元素计算后、生命上限钳制与死亡之前。
    // 不能在 OnHurt 里补血：致命一击先发 OnDead，marker 已注销，护盾根本没有机会吸收。
    internal static class ZombieModeDamageRuntime
    {
        internal static bool IsPlayerSideAttack(CharacterMainControl source)
        {
            return source != null && ((source.IsMainCharacter || BossRushCoop.IsPlayer(source)) || PetNestCompanionAgent.IsCompanionHealth(source.Health));
        }

        /// <summary>
        /// 只认玩家本人（含联机队友本人）的命中。精英的「刚硬」（远程 ×0.1）与「反制」（同类连击后减伤 60%）是逼玩家换武器的反制词条，
        /// 遗种巢的崽不会换武器：算进去的话它对这类精英几乎打不出伤害（玩家反馈「一滴血一滴血地掉」），
        /// 而且它的命中还会替玩家攒满「反制」计数，让精英转头去减玩家自己的伤害（2026-10-17）。
        /// 护盾吸收与护盾光环仍按 <see cref="IsPlayerSideAttack"/> 对崽生效，那是精英本身的防御，不是反制。
        /// </summary>
        internal static bool IsPlayerOwnHit(CharacterMainControl source)
        {
            return source != null && (source.IsMainCharacter || BossRushCoop.IsPlayer(source));
        }

        internal static void ReduceFinalDamage(Health health, ref DamageInfo info)
        {
            EclipseBloomAbilityController.ModifyCoopCoreDamage(health, ref info);
            ResidualSunShieldRuntime.ModifyFinalDamage(health, ref info);
            // 止语钟罩吃残日盾片挡剩下的那部分（两件可以同戴）；未佩戴时首行返回。
            SilenceBellRuntime.ModifyFinalDamage(health, ref info);
            // 百兽志的正面减伤、护盾与缩壳：队友的攻击不经受击体，在这里补算；没有登记时首行返回。
            BestiaryCoopGuard.ModifyFinalDamage(health, ref info);
            ModBehaviour owner = ModBehaviour.Instance;
            if (owner == null || !owner.IsZombieModeActive || health == null || health.IsDead
                || info.fromCharacter == null
                || !(info.finalDamage > 0f) || float.IsInfinity(info.finalDamage)) return;

            CharacterMainControl target = health.TryGetCharacter();
            ZombieModeEnemyRuntimeMarker marker;
            if (target == null || !owner.TryGetZombieModeKnownEnemyMarker(target, out marker)
                || marker == null || marker.RunId != owner.ZombieModeCurrentRunId
                || marker.DeathSettled || marker.RemovedFromRuntime) return;

            owner.ApplyZombieModeEnemyDefense(health, ref info, marker);
            if (IsPlayerSideAttack(info.fromCharacter))
            {
                float absorbed = 0f;
                if (marker.IsBoss)
                {
                    absorbed = owner.AbsorbZombieModeBossFinalDamage(target, marker, info.finalDamage);
                }
                else
                {
                    ZombieModeBossShieldRuntime shield = marker.AllyShield;
                    if (shield != null && shield.IsShieldActive()) absorbed = shield.AbsorbDamage(info.finalDamage);
                    absorbed += owner.ApplyZombieModeShielderAuraFinalDamageReduction(target,
                        Mathf.Max(0f, info.finalDamage - absorbed));
                }
                info.finalDamage = Mathf.Max(0f, info.finalDamage - absorbed);
            }
            // 官方 OnDead 按 characterPreset.nameKey 写击杀计数 / 击杀任务：致死前换回原 preset，
            // 血条上的 Boss 名只是显示副本，不能让官方存档多出自定义计数键。
            if (marker.IsBoss && info.finalDamage >= health.CurrentHealth)
                ZombieModeBossVisuals.RestoreOfficialPreset(marker);
        }

        internal static IEnumerable<CodeInstruction> InjectBeforeHealthLoss(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            FieldInfo finalDamage = AccessTools.Field(typeof(DamageInfo), nameof(DamageInfo.finalDamage));
            MethodInfo getHealth = AccessTools.PropertyGetter(typeof(Health), nameof(Health.CurrentHealth));
            MethodInfo setHealth = AccessTools.PropertySetter(typeof(Health), nameof(Health.CurrentHealth));
            int firstStore = -1;
            int stores = 0;
            int subtract = -1;
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Stfld && Equals(codes[i].operand, finalDamage))
                {
                    if (firstStore < 0) firstStore = i;
                    stores++;
                }
                if (i >= 4 && codes[i].Calls(setHealth) && codes[i - 1].opcode == OpCodes.Sub
                    && codes[i - 2].opcode == OpCodes.Ldfld && Equals(codes[i - 2].operand, finalDamage)
                    && codes[i - 4].Calls(getHealth)) subtract = i;
            }
            // 两次写入分别为元素累加值与过量伤害钳制。未知版本拒绝安装，交给逐类补丁诊断。
            if (stores != 2 || firstStore < 2 || subtract <= firstStore
                || (codes[firstStore - 2].opcode != OpCodes.Ldarga_S && codes[firstStore - 2].opcode != OpCodes.Ldarga)
                || Convert.ToInt32(codes[firstStore - 2].operand) != 1)
                throw new InvalidOperationException("[ZombieMode] Health.Hurt finalDamage / health-loss IL changed");

            codes.InsertRange(firstStore + 1, new[]
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarga_S, (byte)1),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ZombieModeDamageRuntime), nameof(ReduceFinalDamage)))
            });
            return codes;
        }
    }

    /// <summary>
    /// 联机房主：百兽志减伤对队友的攻击补算。房主本人的攻击在受击体前缀（ReceiverDamageScaling）里已经折过，
    /// 队友的由联机模组直调 Health.Hurt，到不了那里；BestiaryMember 在受击体层放过队友，所以每一下只折一次。
    /// </summary>
    internal static class BestiaryCoopGuard
    {
        internal static void ModifyFinalDamage(Health health, ref DamageInfo info)
        {
            if (!ReceiverDamageScaling.IsArmed || !BestiaryMember.TeammateDirectHit(info)) return;
            if (health == null || !(info.finalDamage > 0f)) return;
            try
            {
                CharacterMainControl target = health.TryGetCharacter();
                BestiaryMember member = target != null ? target.GetComponent<BestiaryMember>() : null;
                if (member == null) return;
                float scale = member.CoopGuardScale(info);
                if (scale >= 0f && scale < 1f) info.finalDamage *= scale;
            }
            catch (Exception e) { ModBehaviour.DevLog("[Bestiary] 队友攻击的减伤补算失败，按原伤害处理: " + e.Message); }
        }
    }
}
