using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Pool;

namespace BossRush
{
    // 原版坐标重载从池中取出一个空 Transform，写入位置后直接把参数传给 FMOD。
    // 不触碰随人物或武器移动的 GameObject 重载。万间租约内省去这个无引用的空壳，三维坐标仍按原版传给 FMOD。
    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(Duckov.AudioManager),"MPost",new Type[]{typeof(string),typeof(Vector3)})]
    internal static class MyriadPointSound
    {
        internal static MyriadSession Owner;

        private static void Place(ObjectPool<GameObject> pool, Vector3 position)
        {
            if (!ReferenceEquals(Owner, null)) return;
            pool.Get().transform.position = position;
        }

        // 只认已核对的取用序列。其它版本或模组改变了这里的栈、分支或方法时照旧执行。
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> input)
        {
            var code = new List<CodeInstruction>(input);
            var getter = code.Count > 5 ? code[0].operand as MethodInfo : null;
            bool match = getter != null && getter.DeclaringType == typeof(Duckov.AudioManager) &&
                getter.IsStatic && getter.Name == "get_SoundSourcePool" && getter.ReturnType == typeof(ObjectPool<GameObject>) &&
                code[0].opcode == OpCodes.Call &&
                code[1].Calls(AccessTools.Method(typeof(ObjectPool<GameObject>), "Get", Type.EmptyTypes)) &&
                code[2].Calls(AccessTools.PropertyGetter(typeof(GameObject), "transform")) &&
                code[3].opcode == OpCodes.Ldarg_2 &&
                code[4].Calls(AccessTools.PropertySetter(typeof(Transform), "position")) &&
                code[5].opcode == OpCodes.Ldarg_1;
            for (int i = 1; match && i <= 4; i++)
                match = code[i].labels.Count == 0 && code[i].blocks.Count == 0;
            if (!match)
            {
                Debug.LogWarning("[Myriad] Unrecognized point sound pool, preserving original audio path");
                return code;
            }
            code.RemoveRange(1, 4);
            code.Insert(1, new CodeInstruction(OpCodes.Ldarg_2));
            code.Insert(2, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(MyriadPointSound), nameof(Place))));
            return code;
        }
    }
}
