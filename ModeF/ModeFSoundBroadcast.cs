using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    // 保留每一次官方广播和调用顺序。一次同步广播内 Time.time 是相同的帧时间。
    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(AIMainBrain), nameof(AIMainBrain.MakeSound), new Type[] { typeof(AISound) })]
    internal static class ModeFSoundBroadcast
    {
        private struct Clock
        {
            internal bool Active;
            internal bool Read;
            internal float Value;
        }

        [ThreadStatic]
        private static Clock clock;

        private static void Dispatch(Action<AISound> listeners, AISound sound)
        {
            var host = ModBehaviour.Instance;
            bool share = sound.soundType == SoundTypes.combatSound && host != null && host.IsModeFActive;
            if (!share && !clock.Active)
            {
                listeners(sound);
                return;
            }

            // 订阅者可能同步触发另一声枪响或手雷落地。异常也必须还原外层作用域。
            Clock previous = clock;
            clock = new Clock { Active = share };
            try { listeners(sound); }
            finally { clock = previous; }
        }

        internal static float ReadTime()
        {
            if (!clock.Active) return Time.time;
            if (!clock.Read)
            {
                clock.Value = Time.time;
                clock.Read = true;
            }
            return clock.Value;
        }

        internal static Vector3 Direction(ref Vector3 delta, float distance)
        {
            if (!clock.Active) return delta.normalized;
            // 与本机 Vector3.Normalize 的阈值和除法一致。不能将很小的非零方向强行单位化。
            return distance > 1e-5f ? delta / distance : Vector3.zero;
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var spawned = AccessTools.Field(typeof(AIMainBrain), nameof(AIMainBrain.OnSoundSpawned));
            var invoke = AccessTools.Method(typeof(Action<AISound>), "Invoke");
            int entry = code.FindIndex(c => c.opcode == OpCodes.Ldsfld && Equals(c.operand, spawned));
            int call = code.FindIndex(c => c.opcode == OpCodes.Callvirt && Equals(c.operand, invoke));
            if (entry < 0 || call <= entry || code[call - 1].opcode != OpCodes.Ldarg_0 ||
                code.FindLastIndex(c => Equals(c.operand, invoke)) != call)
            {
                ModBehaviour.CriticalLog("[ModeF] 未匹配 AI 声音广播，保留原版调用。");
                return code;
            }
            code[call].opcode = OpCodes.Call;
            code[call].operand = AccessTools.Method(typeof(ModeFSoundBroadcast), nameof(Dispatch));
            return code;
        }
    }

    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(AICharacterController), "OnSound", new Type[] { typeof(AISound) })]
    internal static class ModeFSoundListener
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = new List<CodeInstruction>(instructions);
            var distance = AccessTools.Method(typeof(Vector3), nameof(Vector3.Distance), new[] { typeof(Vector3), typeof(Vector3) });
            var time = AccessTools.PropertyGetter(typeof(Time), nameof(Time.time));
            var normalized = AccessTools.PropertyGetter(typeof(Vector3), nameof(Vector3.normalized));
            int measure = code.FindIndex(c => c.opcode == OpCodes.Call && Equals(c.operand, distance));
            int stamp = code.FindIndex(c => c.opcode == OpCodes.Call && Equals(c.operand, time));
            int unit = code.FindIndex(c => c.opcode == OpCodes.Call && Equals(c.operand, normalized));
            // 只匹配同一对水平坐标的 Distance(a,b) 和 (b-a).normalized。
            if (measure < 2 || stamp <= measure || unit < stamp + 6 ||
                code[measure - 2].opcode != OpCodes.Ldloc_1 || code[measure - 1].opcode != OpCodes.Ldloc_0 ||
                code[unit - 5].opcode != OpCodes.Ldloc_0 || code[unit - 4].opcode != OpCodes.Ldloc_1 ||
                !code[unit - 3].Calls(AccessTools.Method(typeof(Vector3), "op_Subtraction")) ||
                !code[unit - 2].IsStloc() || (code[unit - 1].opcode != OpCodes.Ldloca_S && code[unit - 1].opcode != OpCodes.Ldloca) ||
                code[unit].labels.Count != 0 || code[unit].blocks.Count != 0)
            {
                ModBehaviour.CriticalLog("[ModeF] 未匹配 AI 听声距离与方向，保留原版计算。");
                return code;
            }

            // 留下官方距离和严格小于判断。仅在已经听见时用本次的距离计算方向。
            var length = generator.DeclareLocal(typeof(float));
            code[stamp].operand = AccessTools.Method(typeof(ModeFSoundBroadcast), nameof(ModeFSoundBroadcast.ReadTime));
            code[unit].operand = AccessTools.Method(typeof(ModeFSoundBroadcast), nameof(ModeFSoundBroadcast.Direction));
            code.Insert(unit, new CodeInstruction(OpCodes.Ldloc, length));
            code.Insert(measure + 1, new CodeInstruction(OpCodes.Dup));
            code.Insert(measure + 2, new CodeInstruction(OpCodes.Stloc, length));
            return code;
        }
    }
}
