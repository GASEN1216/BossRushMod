using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(AI_PathControl), nameof(AI_PathControl.Update), new Type[] { })]
    internal static class ModeFPathFollow
    {
        private static bool Enabled()
        {
            var host = ModBehaviour.Instance;
            return host != null && host.IsModeFActive;
        }

        private static Vector3 Direction(Vector3 waypoint, Vector3 position, float distance)
        {
            // 与 Vector3.Normalize 一样使用严格阈值和逐分量除法，极短的末段仍返回零。
            return distance > 1e-5f ? (waypoint - position) / distance : Vector3.zero;
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = new List<CodeInstruction>(instructions);
            var distance = AccessTools.Method(typeof(Vector3), nameof(Vector3.Distance), new[] { typeof(Vector3), typeof(Vector3) });
            var position = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position));
            var item = AccessTools.PropertyGetter(typeof(List<Vector3>), "Item");
            int measure = code.FindIndex(c => c.Calls(distance));
            int unit = code.FindIndex(c => c.Calls(AccessTools.PropertyGetter(typeof(Vector3), nameof(Vector3.normalized))));
            // 原版先 Distance(transform.position, vectorPath[currentWaypoint])，退出循环后按相反顺序相减。
            int start = unit - 12;
            if (measure < 9 || start <= measure + 1 || unit + 1 >= code.Count ||
                !code[measure - 7].Calls(position) || !code[measure - 1].Calls(item) ||
                code[measure + 1].opcode != OpCodes.Stloc_0 || code[unit + 1].opcode != OpCodes.Stloc_1 ||
                !code[unit - 3].Calls(AccessTools.Method(typeof(Vector3), "op_Subtraction")) ||
                !code[unit - 2].IsStloc() || (code[unit - 1].opcode != OpCodes.Ldloca_S && code[unit - 1].opcode != OpCodes.Ldloca) ||
                !SameInputs(code, measure, start, unit))
            {
                ModBehaviour.CriticalLog("[ModeF] 未匹配官方路点与方向计算，保留原版移动。");
                return code;
            }

            // 每次检查路点都覆盖两个局部量。即使本帧跨过多个路点，也只用最后选中的那一个。
            var origin = generator.DeclareLocal(typeof(Vector3));
            var target = generator.DeclareLocal(typeof(Vector3));
            Label original = generator.DefineLabel();
            Label done = generator.DefineLabel();
            var enabled = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ModeFPathFollow), nameof(Enabled)));
            enabled.MoveLabelsFrom(code[start]);
            code[start].labels.Add(original);
            code[unit + 1].labels.Add(done);
            code.InsertRange(start, new[] {
                enabled, new CodeInstruction(OpCodes.Brfalse, original),
                new CodeInstruction(OpCodes.Ldloc, target), new CodeInstruction(OpCodes.Ldloc, origin), new CodeInstruction(OpCodes.Ldloc_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ModeFPathFollow), nameof(Direction))),
                new CodeInstruction(OpCodes.Br, done)
            });
            code.InsertRange(measure, new[] { new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, target) });
            code.InsertRange(measure - 6, new[] { new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, origin) });
            return code;
        }

        private static bool SameInputs(List<CodeInstruction> code, int measure, int start, int unit)
        {
            for (int i = 0; i < 9; i++)
            {
                var first = code[measure - 9 + (i + 3) % 9];
                var second = code[start + i];
                if (first.opcode != second.opcode || !Equals(first.operand, second.operand)) return false;
            }
            for (int i = start + 1; i <= unit; i++)
                if (code[i].labels.Count != 0 || code[i].blocks.Count != 0) return false;
            return true;
        }
    }
}
