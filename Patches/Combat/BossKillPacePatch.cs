// ============================================================================
// BossKillPacePatch.cs - 自定义 Boss 按预定击杀时长减伤的入口
// ============================================================================
// 插在官方 Health.Hurt 里：暴击、护甲都乘完，元素循环（弹数字、累加 finalDamage）还没开始的那一处。
// 放在 finalDamage 之后也能减，但那时数字已经弹出去了，玩家看到的会比真掉的大。
// 进度表结算的命中跳过官方逐元素最低 1 点；不动 DamageInfo、准入、返回值。官方 IL 对不上就拒绝安装。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace BossRush
{
    [HarmonyPatch(typeof(Health), nameof(Health.Hurt))]
    internal static class BossKillPacePatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            return Inject(instructions, generator);
        }

        internal static IEnumerable<CodeInstruction> Inject(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var codes = new List<CodeInstruction>(instructions);
            int elementCall, minimum;
            string failure;
            if (!SetBonusDamageObservation.TryFindObservationPoint(codes, out elementCall, out _, out minimum, out failure))
                throw new InvalidOperationException("[BossKillPace] Health.Hurt IL 不匹配: " + failure);

            // 元素那一行是「伤害 × 占比 × 抗性」，第一个读出来的局部变量就是乘完暴击与护甲的伤害。
            CodeInstruction load = codes[elementCall + 2];
            int damageLocal = SetBonusDamageObservation.LocalIndex(load, false);
            FieldInfo factors = AccessTools.Field(typeof(DamageInfo), nameof(DamageInfo.elementFactors));
            int at = -1;
            CodeInstruction store = null;
            for (int i = 1; i < elementCall && at < 0; i++)
            {
                if (SetBonusDamageObservation.LocalIndex(codes[i], true) == damageLocal) store = codes[i];
                if (codes[i].opcode == OpCodes.Ldfld && Equals(codes[i].operand, factors)) at = i - 1;
            }
            if (at < 1 || store == null || !LoadsDamageInfo(codes[at]))
                throw new InvalidOperationException("[BossKillPace] 找不到护甲之后、元素循环之前的位置");

            LocalBuilder paced = generator.DeclareLocal(typeof(bool));
            Label afterMinimum = generator.DefineLabel();
            codes[minimum + 2].labels.Add(afterMinimum);
            var checkPaced = new CodeInstruction(OpCodes.Ldloc, paced);
            checkPaced.labels.AddRange(codes[minimum].labels);
            checkPaced.blocks.AddRange(codes[minimum].blocks);
            codes[minimum].labels.Clear();
            codes[minimum].blocks.Clear();
            // 保留相邻的最低伤害赋值指令，让元素套装观察补丁在任一安装顺序下仍能识别。
            codes.InsertRange(minimum, new[] { checkPaced, new CodeInstruction(OpCodes.Brtrue, afterMinimum) });

            var injected = new List<CodeInstruction>
            {
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldarga_S, (byte)1),
                new CodeInstruction(load.opcode, load.operand),
                new CodeInstruction(OpCodes.Ldloca, paced),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(BossKillPace), nameof(BossKillPace.Shape))),
                new CodeInstruction(store.opcode, store.operand)
            };
            // 不吃护甲的伤害是跳到这里来的，标签要跟着挪到前面，不然它们会绕过去。
            injected[0].labels.AddRange(codes[at].labels);
            injected[0].blocks.AddRange(codes[at].blocks);
            codes[at].labels.Clear();
            codes[at].blocks.Clear();
            codes.InsertRange(at, injected);
            return codes;
        }

        private static bool LoadsDamageInfo(CodeInstruction code)
        {
            if (code.opcode == OpCodes.Ldarg_1) return true;
            return (code.opcode == OpCodes.Ldarga_S || code.opcode == OpCodes.Ldarga || code.opcode == OpCodes.Ldarg_S || code.opcode == OpCodes.Ldarg)
                && Convert.ToInt32(code.operand) == 1;
        }
    }
}
