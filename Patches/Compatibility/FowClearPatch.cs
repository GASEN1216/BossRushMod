using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using FOW;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    // InitFOWRT 第一次清屏时没有材质，也没有顶点。GL.Clear 本身无需 Begin / End。
    [HarmonyPatch(typeof(FogOfWarWorld), "InitFOWRT", new Type[] { })]
    internal static class FowClearPatch
    {
        [HarmonyTranspiler]
        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var begin = AccessTools.Method(typeof(GL), nameof(GL.Begin), new[] { typeof(int) });
            var clear = AccessTools.Method(typeof(GL), nameof(GL.Clear), new[] { typeof(bool), typeof(bool), typeof(Color) });
            var end = AccessTools.Method(typeof(GL), nameof(GL.End), Type.EmptyTypes);
            // 只认原版的两个开关和 RGBA 构造。别的补丁插入绘制或改变流程时原样返回。
            for (int i = 1; i + 12 < code.Count; i++)
            {
                if (code[i - 1].opcode != OpCodes.Ldc_I4_4 || !code[i].Calls(begin)
                    || code[i + 1].opcode != OpCodes.Ldc_I4_1 || code[i + 2].opcode != OpCodes.Ldc_I4_1
                    || code[i + 3].opcode != OpCodes.Ldc_R4 || code[i + 4].opcode != OpCodes.Ldc_R4
                    || code[i + 5].opcode != OpCodes.Ldc_R4 || code[i + 6].opcode != OpCodes.Ldc_R4
                    || code[i + 7].opcode != OpCodes.Ldarg_0 || code[i + 8].opcode != OpCodes.Ldfld
                    || code[i + 9].opcode != OpCodes.Sub || code[i + 10].opcode != OpCodes.Newobj
                    || !code[i + 11].Calls(clear) || !code[i + 12].Calls(end)) continue;

                // 消耗原来的绘制模式参数，保留所有跳转标签、清屏颜色与渲染目标切换。
                code[i].opcode = OpCodes.Pop;
                code[i].operand = null;
                code[i + 12].opcode = OpCodes.Nop;
                code[i + 12].operand = null;
                return code;
            }

            ModBehaviour.DevLog("[BossRush] InitFOWRT 清屏形式已变化，跳过空绘制兼容补丁");
            return code;
        }
    }
}
