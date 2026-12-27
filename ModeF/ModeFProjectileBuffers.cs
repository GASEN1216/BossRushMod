using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    // 官方每颗弹、每帧仍做完整 SphereCastAll，随后用原比较器排序、判伤。
    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(Projectile), "UpdateMoveAndCheck", new Type[] { })]
    internal static class ModeFProjectileHitsPatch
    {
        private static List<RaycastHit> StoreHits(RaycastHit[] hits, List<RaycastHit> previous, out bool reuseLookup)
        {
            ModBehaviour host = ModBehaviour.Instance;
            reuseLookup = host != null && host.IsModeFActive;
            if (previous == null || !reuseLookup) return hits.ToList();

            // hits 是 Projectile 的私有字段，不能用全局列表，命中回调中可能生成另一颗弹丸。
            previous.Clear();
            if (hits.Length != 0) previous.AddRange(hits);
            return previous;
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = new List<CodeInstruction>(instructions);
            FieldInfo hits = AccessTools.Field(typeof(Projectile), "hits");
            if (hits != null && hits.FieldType == typeof(List<RaycastHit>))
            {
                for (int i = 1; i + 1 < code.Count; i++)
                {
                    if (code[i - 1].opcode != OpCodes.Call || !(code[i - 1].operand is MethodInfo cast) ||
                        cast.DeclaringType != typeof(Physics) || cast.Name != nameof(Physics.SphereCastAll) ||
                        cast.ReturnType != typeof(RaycastHit[]) ||
                        code[i].opcode != OpCodes.Call || !(code[i].operand is MethodInfo convert) ||
                        convert.DeclaringType != typeof(Enumerable) || convert.Name != nameof(Enumerable.ToList) ||
                        convert.ReturnType != hits.FieldType || code[i].labels.Count != 0 || code[i].blocks.Count != 0 ||
                        code[i + 1].opcode != OpCodes.Stfld || !Equals(code[i + 1].operand, hits))
                        continue;

                    LocalBuilder reuseLookup = generator.DeclareLocal(typeof(bool));
                    code[i].operand = AccessTools.Method(typeof(ModeFProjectileHitsPatch), nameof(StoreHits));
                    code.Insert(i, new CodeInstruction(OpCodes.Ldloca, reuseLookup));
                    code.Insert(i, new CodeInstruction(OpCodes.Ldfld, hits));
                    code.Insert(i, new CodeInstruction(OpCodes.Ldarg_0));
                    if (!TryOptimizeOrigin(code))
                        ModBehaviour.CriticalLog("[ModeF] 未匹配弹丸检测起点，保留原版计算。");
                    if (!TryReuseHitLookups(code, hits, generator, reuseLookup))
                        ModBehaviour.CriticalLog("[ModeF] 未匹配单次命中的碰撞体读取，保留原版查询。");
                    return code;
                }
            }
            ModBehaviour.CriticalLog("[ModeF] 未匹配 Projectile 碰撞结果列表，保留原版分配。");
            return code;
        }

        private static Vector3 CastOrigin(Projectile projectile, bool firstFrame)
        {
            // 官方枪弹首帧会覆盖默认起点，直接使用枪口传入的检测坐标。
            if (firstFrame && projectile.context.firstFrameCheck)
            {
                var host = ModBehaviour.Instance;
                if (host != null && host.IsModeFActive) return projectile.context.firstFrameCheckStartPoint;
            }

            var transform = projectile.transform;
            return transform.position - transform.forward * 0.1f;
        }

        private static bool TryOptimizeOrigin(List<CodeInstruction> code)
        {
            var transform = AccessTools.PropertyGetter(typeof(Component), nameof(Component.transform));
            var firstFrame = AccessTools.Field(typeof(Projectile), "firstFrame");
            var forward = AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.forward));
            int i = code.FindIndex(c => c.Calls(forward)) - 5;
            // 匹配默认起点以及紧跟的首帧判断。只替换纯坐标计算，保留原版判断和覆盖逻辑。
            if (i < 0 || i + 19 >= code.Count || code[i].opcode != OpCodes.Ldarg_0 ||
                !code[i + 1].Calls(transform) || !code[i + 2].Calls(AccessTools.PropertyGetter(typeof(Transform), nameof(Transform.position))) ||
                code[i + 3].opcode != OpCodes.Ldarg_0 || !code[i + 4].Calls(transform) ||
                code[i + 6].opcode != OpCodes.Ldc_R4 || !Equals(code[i + 6].operand, 0.1f) ||
                !code[i + 7].Calls(AccessTools.Method(typeof(Vector3), "op_Multiply", new[] { typeof(Vector3), typeof(float) })) ||
                !code[i + 8].Calls(AccessTools.Method(typeof(Vector3), "op_Subtraction")) ||
                !code[i + 9].IsStloc() || code[i + 10].opcode != OpCodes.Ldarg_0 || !code[i + 11].LoadsField(firstFrame) ||
                !code[i + 15].LoadsField(AccessTools.Field(typeof(ProjectileContext), nameof(ProjectileContext.firstFrameCheck))) ||
                !code[i + 19].LoadsField(AccessTools.Field(typeof(ProjectileContext), nameof(ProjectileContext.firstFrameCheckStartPoint))))
                return false;

            for (int j = i + 1; j <= i + 8; j++)
                if (code[j].labels.Count != 0 || code[j].blocks.Count != 0) return false;
            code.RemoveRange(i + 1, 8);
            code.InsertRange(i + 1, new[] {
                new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, firstFrame),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ModeFProjectileHitsPatch), nameof(CastOrigin)))
            });
            return true;
        }

        // RaycastHit.collider 每次都按实例 ID 查 Unity 对象。只在 Contains 到取受击组件之间复用，
        // 每次循环都从当前碰撞重新取值，不跨 Hurt、反弹或下一次命中。
        private static bool TryReuseHitLookups(List<CodeInstruction> code, FieldInfo hits, ILGenerator il, LocalBuilder reuse)
        {
            MethodInfo collider = AccessTools.PropertyGetter(typeof(RaycastHit), nameof(RaycastHit.collider));
            MethodInfo gameObject = AccessTools.PropertyGetter(typeof(Component), nameof(Component.gameObject));
            MethodInfo layer = AccessTools.PropertyGetter(typeof(GameObject), nameof(GameObject.layer));
            MethodInfo contains = AccessTools.Method(typeof(List<GameObject>), nameof(List<GameObject>.Contains));
            int first = code.FindIndex(c => c.Calls(contains)) - 2;
            // 下标相对第一次 get_collider。只接受官方连续五次读取同一 hits[i] 的指令形状。
            // 两次读层、记入命中历史、取得受击组件。若中途插入别的逻辑，此优化整体跳过。
            int[] reads = { first, first + 14, first + 29, first + 42, first + 57 };
            if (first < 6 || first + 58 >= code.Count ||
                code[first - 6].opcode != OpCodes.Ldarg_0 || !code[first - 5].LoadsField(hits) ||
                !code[first - 4].IsLdloc() || !code[first - 3].Calls(AccessTools.PropertyGetter(hits.FieldType, "Item")) ||
                !code[first - 2].IsStloc() || !code[first].Calls(collider) ||
                !code[reads[1] + 2].Calls(layer) || !code[reads[3] + 2].Calls(layer) ||
                !code[reads[2] + 2].Calls(AccessTools.Method(typeof(List<GameObject>), nameof(List<GameObject>.Add))) ||
                !(code[reads[4] + 1].operand is MethodInfo get) || get.Name != nameof(Component.GetComponent) ||
                get.ReturnType != typeof(DamageReceiver))
                return false;

            for (int n = 0; n < reads.Length; n++)
            {
                if (n < 4 && !code[reads[n] + 1].Calls(gameObject)) return false;
                for (int k = -6; k <= 0; k++)
                {
                    CodeInstruction c = code[reads[n] + k];
                    if (c.labels.Count != 0 || c.blocks.Count != 0 ||
                        c.opcode != code[first + k].opcode || !Equals(c.operand, code[first + k].operand))
                        return false;
                }
            }

            var currentCollider = il.DeclareLocal(typeof(Collider));
            var currentObject = il.DeclareLocal(typeof(GameObject));
            for (int n = reads.Length - 1; n > 0; n--)
            {
                int start = reads[n] - 6;
                bool useCollider = n == 4;
                Label original = il.DefineLabel(), done = il.DefineLabel();
                code[start].labels.Add(original);
                code[reads[n] + (useCollider ? 1 : 2)].labels.Add(done);
                code.InsertRange(start, new[] {
                    new CodeInstruction(OpCodes.Ldloc, reuse), new CodeInstruction(OpCodes.Brfalse_S, original),
                    new CodeInstruction(OpCodes.Ldloc, useCollider ? currentCollider : currentObject),
                    new CodeInstruction(OpCodes.Br_S, done)
                });
            }
            code.InsertRange(first + 2, new[] { new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, currentObject) });
            code.InsertRange(first + 1, new[] { new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, currentCollider) });
            return true;
        }
    }

    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(Projectile), nameof(Projectile.Init), new Type[] { })]
    internal static class ModeFProjectileHistoryPatch
    {
        // damagedObjects 是公开字段，只复用本补丁为这颗弹创建的列表，外部替换的列表不能被清空。
        private sealed class HitHistory : List<GameObject>
        {
            internal readonly Projectile Owner;
            internal HitHistory(Projectile owner) { Owner = owner; }
        }

        private static List<GameObject> GetHistory(Projectile projectile)
        {
            ModBehaviour host = ModBehaviour.Instance;
            if (host == null || !host.IsModeFActive) return new List<GameObject>();
            var history = projectile.damagedObjects as HitHistory;
            if (history != null && ReferenceEquals(history.Owner, projectile)) return history;
            return new HitHistory(projectile);
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            FieldInfo history = AccessTools.Field(typeof(Projectile), nameof(Projectile.damagedObjects));
            for (int i = 1; i + 4 < code.Count; i++)
            {
                // 仅替换 new List<GameObject>()。字段赋值后必须仍有原版 Clear，防止池化后继承上次命中记录。
                if (code[i - 1].opcode != OpCodes.Ldarg_0 || code[i].opcode != OpCodes.Newobj ||
                    !(code[i].operand is ConstructorInfo ctor) || ctor.DeclaringType != typeof(List<GameObject>) ||
                    ctor.GetParameters().Length != 0 || code[i].blocks.Count != 0 || code[i].labels.Count != 0 ||
                    code[i + 1].opcode != OpCodes.Stfld || !Equals(code[i + 1].operand, history) ||
                    code[i + 2].opcode != OpCodes.Ldarg_0 || code[i + 3].opcode != OpCodes.Ldfld ||
                    !Equals(code[i + 3].operand, history) || code[i + 4].opcode != OpCodes.Callvirt ||
                    !Equals(code[i + 4].operand, AccessTools.Method(typeof(List<GameObject>), nameof(List<GameObject>.Clear))))
                    continue;

                code[i].opcode = OpCodes.Ldarg_0;
                code[i].operand = null;
                code.Insert(i + 1, new CodeInstruction(OpCodes.Call,
                    AccessTools.Method(typeof(ModeFProjectileHistoryPatch), nameof(GetHistory))));
                return code;
            }
            ModBehaviour.CriticalLog("[ModeF] 未匹配 Projectile 命中记录初始化，保留原版分配。");
            return code;
        }
    }
}
