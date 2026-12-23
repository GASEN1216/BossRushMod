using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    // 近战原版按碰撞体的 Transform 取朝向和伤害点。只给登记过的球（长虫的节、岚君全身）改用实际球心，
    // 球和头继续共用同一个 GameObject / DamageReceiver，枪弹和爆炸仍按原版去重。
    [HarmonyPatch(typeof(ItemAgent_MeleeWeapon), "CheckCollidersInRange", new Type[] { typeof(bool) })]
    internal static class MeleeColliderContactPatch
    {
        internal static bool RewritesContacts { get; private set; }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator, MethodBase __originalMethod)
        {
            RewritesContacts = false;
            var codes = new List<CodeInstruction>(instructions);
            MethodInfo getTransform = AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform));
            MethodInfo getPosition = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position));
            MethodInfo contactPosition = AccessTools.Method(typeof(BestiaryLairAct), nameof(BestiaryLairAct.MeleeContactPosition));
            MethodInfo acceptContact = AccessTools.Method(typeof(BestiaryLairAct), nameof(BestiaryLairAct.AcceptMeleeContact));
            IList<LocalVariableInfo> locals = __originalMethod.GetMethodBody().LocalVariables;
            LocalVariableInfo collider = locals.FirstOrDefault(local => local.LocalType == typeof(Collider));
            LocalVariableInfo receiver = locals.FirstOrDefault(local => local.LocalType == typeof(DamageReceiver));

            var contacts = new List<int>(2);
            if (collider != null)
            {
                for (int i = 1; i + 1 < codes.Count; i++)
                {
                    if (LoadsLocal(codes[i - 1], collider.LocalIndex) && codes[i].Calls(getTransform)
                        && codes[i + 1].Calls(getPosition) && codes[i + 1].labels.Count == 0)
                        contacts.Add(i);
                }
            }

            // Angle(...) < 90 与贴身距离的成功分支都汇合到计数前；复用闪避分支跳到下一个碰撞体。
            MethodInfo angle = AccessTools.Method(typeof(Vector3), nameof(Vector3.Angle), new[] { typeof(Vector3), typeof(Vector3) });
            MethodInfo dashing = AccessTools.PropertyGetter(typeof(CharacterMainControl), nameof(CharacterMainControl.Dashing));
            int angleAt = codes.FindIndex(code => code.Calls(angle));
            int dashingAt = codes.FindIndex(code => code.Calls(dashing));
            int acceptedAt = angleAt >= 0 && angleAt + 2 < codes.Count
                && codes[angleAt + 1].opcode == OpCodes.Ldc_R4 && Equals(codes[angleAt + 1].operand, 90f)
                && IsBranch(codes[angleAt + 2], OpCodes.Blt, OpCodes.Blt_S)
                && codes[angleAt + 2].operand is Label acceptedLabel
                    ? codes.FindIndex(code => code.labels.Contains(acceptedLabel)) : -1;
            int nextAt = dashingAt >= 0 && dashingAt + 1 < codes.Count
                && IsBranch(codes[dashingAt + 1], OpCodes.Brtrue, OpCodes.Brtrue_S)
                && codes[dashingAt + 1].operand is Label nextLabel
                    ? codes.FindIndex(code => code.labels.Contains(nextLabel)) : -1;
            if (contacts.Count != 2 || receiver == null || acceptedAt <= contacts[0] || acceptedAt >= contacts[1]
                || nextAt <= contacts[1] || codes[acceptedAt].blocks.Count != 0)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "长虫近战球心补丁未匹配官方判定，保持原版");
                return codes;
            }

            foreach (int i in contacts)
            {
                codes[i].opcode = OpCodes.Call;
                codes[i].operand = contactPosition;
                codes[i + 1].opcode = OpCodes.Nop;
                codes[i + 1].operand = null;
            }

            // 本次挥砍的去重集合随调用结束清除；预判距离时不分配。每个成功命中的受击体只结算一次伤害、状态和特效。
            LocalBuilder hitWorms = generator.DeclareLocal(typeof(HashSet<DamageReceiver>));
            CodeInstruction beginContact = CodeInstruction.LoadLocal(receiver.LocalIndex);
            beginContact.labels.AddRange(codes[acceptedAt].labels);
            codes[acceptedAt].labels.Clear();
            codes.InsertRange(acceptedAt, new[]
            {
                beginContact,
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Ldloca, hitWorms),
                new CodeInstruction(OpCodes.Call, acceptContact),
                new CodeInstruction(OpCodes.Brfalse, codes[dashingAt + 1].operand)
            });
            RewritesContacts = true;
            return codes;
        }

        private static bool IsBranch(CodeInstruction instruction, OpCode full, OpCode shortForm)
        {
            return instruction.opcode == full || instruction.opcode == shortForm;
        }

        private static bool LoadsLocal(CodeInstruction instruction, int index)
        {
            OpCode opcode = instruction.opcode;
            if (opcode == OpCodes.Ldloc_0) return index == 0;
            if (opcode == OpCodes.Ldloc_1) return index == 1;
            if (opcode == OpCodes.Ldloc_2) return index == 2;
            if (opcode == OpCodes.Ldloc_3) return index == 3;
            return (opcode == OpCodes.Ldloc || opcode == OpCodes.Ldloc_S)
                && instruction.operand is LocalBuilder local && local.LocalIndex == index;
        }
    }
}
