using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(AIMainBrain), "DoSearch", new Type[] { typeof(AIMainBrain.SearchTaskContext) })]
    internal static class ModeFSearch
    {
        private static bool Enabled()
        {
            var host = ModBehaviour.Instance;
            return host != null && host.IsModeFActive;
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = new List<CodeInstruction>(instructions);
            var distance = AccessTools.Method(typeof(Vector3), nameof(Vector3.Distance), new[] { typeof(Vector3), typeof(Vector3) });
            int measure = code.FindIndex(c => c.Calls(distance));
            int entry = code.FindIndex(c => c.opcode == OpCodes.Ret) + 1;
            if (entry <= 0 || entry >= measure - 13 || code[entry].opcode != OpCodes.Ldc_R4 ||
                code[entry].labels.Count == 0 || code[entry].blocks.Count != 0 || !Matches(code, measure))
            {
                ModBehaviour.CriticalLog("[ModeF] 未匹配 AI 搜索位置与方向，保留原版计算。");
                return code;
            }

            // 空搜索直接返回。非空搜索只读一次模式；第一个通过高度判定的候选才需要搜索方向。
            var active = generator.DeclareLocal(typeof(bool));
            var hasDirection = generator.DeclareLocal(typeof(bool));
            var direction = generator.DeclareLocal(typeof(Vector3));
            var position = generator.DeclareLocal(typeof(Vector3));
            var enable = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ModeFSearch), nameof(Enabled)));
            enable.MoveLabelsFrom(code[entry]);
            Label original = generator.DefineLabel(), cached = generator.DefineLabel(), done = generator.DefineLabel();
            var loadDirection = new CodeInstruction(OpCodes.Ldloc, direction);
            loadDirection.labels.Add(cached);
            code[measure - 3].labels.Add(original);
            code[measure + 8].labels.Add(done);

            // 进入时栈顶是 searchCenter。沿用原版 Distance、距离局部量及方向归一化指令。
            // 离开时栈顶是方向和候选位置，后续 Angle、筛选、拾取和射线检查全部继续走原版。
            code.InsertRange(measure - 3, new[] {
                new CodeInstruction(OpCodes.Ldloc, active), new CodeInstruction(OpCodes.Brfalse, original),
                new CodeInstruction(OpCodes.Ldloc, position), code[measure].Clone(), code[measure + 1].Clone(),
                new CodeInstruction(OpCodes.Ldloc, hasDirection), new CodeInstruction(OpCodes.Brtrue, cached),
                code[measure + 2].Clone(), code[measure + 3].Clone(), code[measure + 4].Clone(),
                new CodeInstruction(OpCodes.Stloc, direction), new CodeInstruction(OpCodes.Ldc_I4_1),
                new CodeInstruction(OpCodes.Stloc, hasDirection), loadDirection,
                new CodeInstruction(OpCodes.Ldloc, position), new CodeInstruction(OpCodes.Br, done)
            });
            // 每个候选都重新读取高度判定的位置，不跨候选、回调或物理查询缓存。
            code.InsertRange(measure - 10, new[] { new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, position) });
            code.InsertRange(entry, new[] {
                enable, new CodeInstruction(OpCodes.Stloc, active),
                new CodeInstruction(OpCodes.Ldc_I4_0), new CodeInstruction(OpCodes.Stloc, hasDirection)
            });
            return code;
        }

        private static bool Matches(List<CodeInstruction> code, int m)
        {
            if (m < 13 || m + 10 >= code.Count) return false;
            var transform = AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform));
            var position = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position));
            var center = AccessTools.Field(typeof(AIMainBrain.SearchTaskContext), nameof(AIMainBrain.SearchTaskContext.searchCenter));
            var direction = AccessTools.Field(typeof(AIMainBrain.SearchTaskContext), nameof(AIMainBrain.SearchTaskContext.searchDirection));
            // 三处必须是同一个 collider 局部变量，且读取之间只有已知的纯计算。
            for (int i = m - 13; i <= m + 7; i++)
                if (code[i].labels.Count != 0 || code[i].blocks.Count != 0) return false;
            foreach (int i in new[] { m - 13, m - 3, m + 5 })
                if (code[i].opcode != OpCodes.Ldloc_S || !Equals(code[i].operand, code[m - 13].operand) ||
                    !code[i + 1].Calls(transform) || !code[i + 2].Calls(position)) return false;
            return code[m - 10].LoadsField(AccessTools.Field(typeof(Vector3), nameof(Vector3.y))) &&
                   code[m - 9].opcode == OpCodes.Sub && code[m - 8].Calls(AccessTools.Method(typeof(Mathf), nameof(Mathf.Abs), new[] { typeof(float) })) &&
                   code[m - 7].opcode == OpCodes.Ldc_R4 && code[m - 6].opcode == OpCodes.Bgt &&
                   code[m - 5].opcode == OpCodes.Ldarg_1 && code[m - 4].LoadsField(center) && code[m + 1].IsStloc() &&
                   code[m + 2].opcode == OpCodes.Ldarga_S && code[m + 3].LoadsField(direction, true) &&
                   code[m + 4].Calls(AccessTools.PropertyGetter(typeof(Vector3), nameof(Vector3.normalized))) &&
                   code[m + 8].opcode == OpCodes.Ldarg_1 && code[m + 9].LoadsField(center) &&
                   code[m + 10].Calls(AccessTools.Method(typeof(Vector3), "op_Subtraction"));
        }
    }
}
