// ============================================================================
// HarmonyBindingSelfCheck.cs - Harmony 绑定启动期自检
// ============================================================================
// 背景：
//   Mod 与官方游戏之间没有稳定 API 边界，全部靠 [HarmonyPatch] 的字符串方法名
//   动态绑定。官方更新改掉任一目标方法后，该补丁会静默不生效——功能无声死亡，
//   日志无痕（见 docs/architecture/Harmony补丁契约稳定性.md 的 F1/F4/F5 失败模式）。
//
//   Patches/ItemStatsSystem/ItemAssetsCollectionDynamicRegistrationPatch.cs 的
//   EnsureCriticalPatchesApplied 已经给出了正确范式：声明规格 → 校验实际挂载 →
//   汇总 verified/total。但它只覆盖 8 个动态物品方法。
//
// 本模块把该范式推广到全部补丁类：启动期只读校验每个 [HarmonyPatch] 类的目标
// 方法是否真的挂上了本 Mod 的补丁，失败清单经 CriticalLog 上报（不受
// BOSSRUSH_DEV 门控，玩家端可见）。
//
// 约束：
//   - 纯只读校验，不 apply、不补装、不改变任何补丁行为。
//   - 全程 try/catch 包裹，自检自身异常绝不影响启动流程。
//   - 只在启动期跑一次。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace BossRush
{
    internal static class HarmonyBindingSelfCheck
    {
        private static bool hasRun = false;
        private static bool snapshotCompleted;
        private static int snapshotVerified, snapshotTotal, snapshotSkipped;
        private static string snapshotFailure;

        /// <summary>
        /// 启动期自检：校验所有 [HarmonyPatch] 类的目标方法是否已实际挂载本 Mod 补丁。
        /// 只读，不改变补丁状态；异常不外抛。
        /// </summary>
        internal static void RunStartupSelfCheck(Harmony harmony)
        {
            if (harmony == null || hasRun)
            {
                return;
            }

            hasRun = true;

            try
            {
                int verified = 0;
                int total = 0;
                int skipped = 0;
                var failures = new List<string>();

                foreach (var type in AccessTools.GetTypesFromAssembly(typeof(ModBehaviour).Assembly))
                {
                    // 未生效工坊包的补丁类本来就没装（ApplyHarmonyPatchesPerClass 跳过），不算失配。
                    if (type == null || !BossRushPacks.IsTypeEnabled(type))
                    {
                        continue;
                    }

                    object[] attributes;
                    try
                    {
                        attributes = type.GetCustomAttributes(typeof(HarmonyPatch), true);
                    }
                    catch
                    {
                        continue;
                    }

                    if (attributes == null || attributes.Length == 0)
                    {
                        continue;
                    }

                    // TargetMethod/TargetMethods 动态选目标的补丁类无法静态解析，跳过（不计入分母）
                    if (HasDynamicTargetSelector(type))
                    {
                        skipped++;
                        continue;
                    }

                    MethodBase original;
                    string label;
                    if (!TryResolveTarget(type, attributes, out original, out label))
                    {
                        skipped++;
                        continue;
                    }

                    total++;

                    if (original == null)
                    {
                        failures.Add(label + " (官方目标方法不存在)");
                        continue;
                    }

                    if (IsPatchClassApplied(type, original, harmony.Id))
                    {
                        verified++;
                    }
                    else
                    {
                        failures.Add(label + " (补丁未生效)");
                    }
                }

                snapshotCompleted = true;
                snapshotVerified = verified;
                snapshotTotal = total;
                snapshotSkipped = skipped;
                snapshotFailure = failures.Count > 0 ? string.Join(" | ", failures.ToArray()) : null;
                if (failures.Count > 0)
                {
                    ModBehaviour.CriticalLog("harmony-binding-self-check",
                        "[BossRush][HarmonySelfCheck] [ERROR] 补丁绑定校验 " + verified + "/" + total
                        + " 通过，失败 " + failures.Count + " 个（官方更新后极可能是目标方法已改名/改签名）: "
                        + string.Join(" | ", failures.ToArray()));
                }
                else
                {
                    ModBehaviour.DevLog("[BossRush][HarmonySelfCheck] 补丁绑定校验通过: "
                        + verified + "/" + total + "，动态选目标跳过 " + skipped + " 个");
                }
            }
            catch (Exception e)
            {
                snapshotFailure = e.ToString();
                // 自检自身失败不能影响启动，但要有声
                ModBehaviour.CriticalLog("harmony-binding-self-check-crash",
                    "[BossRush][HarmonySelfCheck] [WARNING] 补丁绑定自检执行异常: "
                    + (e != null ? e.Message : "unknown"));
            }
        }

        internal static void ResetStaticCaches()
        {
            hasRun = false;
            snapshotCompleted = false;
            snapshotVerified = snapshotTotal = snapshotSkipped = 0;
            snapshotFailure = null;
        }

        /// <summary>把早于 F3 启动的绑定自检结论带入本轮报告；只读，不补装或重跑补丁。</summary>
        internal static bool ValidateStartupSnapshot(out string metrics, out string reason)
        {
            metrics = "verified=" + snapshotVerified + ",total=" + snapshotTotal
                + ",dynamic_skipped=" + snapshotSkipped;
            reason = !snapshotCompleted ? "startup_self_check_not_completed:" + snapshotFailure : snapshotFailure;
            return snapshotCompleted && snapshotTotal > 0 && snapshotVerified == snapshotTotal && reason == null;
        }

        /// <summary>补丁类是否用 TargetMethod/TargetMethods 动态选目标</summary>
        private static bool HasDynamicTargetSelector(Type type)
        {
            try
            {
                BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                return type.GetMethod("TargetMethod", flags) != null
                    || type.GetMethod("TargetMethods", flags) != null;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>从 [HarmonyPatch] 属性解析目标方法；无法静态解析时返回 false</summary>
        private static bool TryResolveTarget(Type type, object[] attributes, out MethodBase original, out string label)
        {
            original = null;
            label = type != null ? type.FullName : "<unknown>";

            try
            {
                var infos = new List<HarmonyMethod>();
                for (int i = 0; i < attributes.Length; i++)
                {
                    HarmonyPatch attribute = attributes[i] as HarmonyPatch;
                    if (attribute != null && attribute.info != null)
                    {
                        infos.Add(attribute.info);
                    }
                }

                if (infos.Count == 0)
                {
                    return false;
                }

                HarmonyMethod merged = HarmonyMethod.Merge(infos);
                if (merged == null || merged.declaringType == null)
                {
                    return false;
                }

                Type declaringType = merged.declaringType;
                string methodName = merged.methodName;
                Type[] argumentTypes = merged.argumentTypes;
                MethodType methodType = merged.methodType.HasValue ? merged.methodType.Value : MethodType.Normal;

                label = declaringType.Name + "." + (string.IsNullOrEmpty(methodName) ? methodType.ToString() : methodName)
                    + " <- " + type.FullName;

                switch (methodType)
                {
                    case MethodType.Normal:
                        if (string.IsNullOrEmpty(methodName))
                        {
                            return false;
                        }
                        original = AccessTools.Method(declaringType, methodName, argumentTypes);
                        return true;

                    case MethodType.Getter:
                        if (string.IsNullOrEmpty(methodName))
                        {
                            return false;
                        }
                        original = AccessTools.PropertyGetter(declaringType, methodName);
                        return true;

                    case MethodType.Setter:
                        if (string.IsNullOrEmpty(methodName))
                        {
                            return false;
                        }
                        original = AccessTools.PropertySetter(declaringType, methodName);
                        return true;

                    case MethodType.Constructor:
                        original = AccessTools.Constructor(declaringType, argumentTypes);
                        return true;

                    default:
                        // StaticConstructor / Enumerator 等形态不做静态校验
                        return false;
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>逐个核对当前类的补丁方法，不能用同目标上另一个类的 owner 命中代替。</summary>
        private static bool IsPatchClassApplied(Type patchType, MethodBase original, string owner)
        {
            try
            {
                HarmonyLib.Patches patchInfo = Harmony.GetPatchInfo(original);
                if (patchInfo == null)
                {
                    return false;
                }

                int expected = 0;
                MethodInfo[] methods = patchType.GetMethods(BindingFlags.Static | BindingFlags.Public
                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (IsPatchMethod(method, "Prefix", typeof(HarmonyPrefix)))
                    {
                        expected++;
                        if (!ContainsPatch(patchInfo.Prefixes, owner, method)) return false;
                    }
                    if (IsPatchMethod(method, "Postfix", typeof(HarmonyPostfix)))
                    {
                        expected++;
                        if (!ContainsPatch(patchInfo.Postfixes, owner, method)) return false;
                    }
                    if (IsPatchMethod(method, "Transpiler", typeof(HarmonyTranspiler)))
                    {
                        expected++;
                        if (!ContainsPatch(patchInfo.Transpilers, owner, method)) return false;
                    }
                    if (IsPatchMethod(method, "Finalizer", typeof(HarmonyFinalizer)))
                    {
                        expected++;
                        if (!ContainsPatch(patchInfo.Finalizers, owner, method)) return false;
                    }
                }

                return expected > 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsPatchMethod(MethodInfo method, string conventionalName, Type attributeType)
        {
            return method.Name == conventionalName || method.IsDefined(attributeType, false);
        }

        private static bool ContainsPatch(IList<Patch> patches, string owner, MethodInfo expectedMethod)
        {
            if (patches == null)
            {
                return false;
            }

            for (int i = 0; i < patches.Count; i++)
            {
                if (patches[i] != null && patches[i].owner == owner
                    && patches[i].PatchMethod == expectedMethod)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
