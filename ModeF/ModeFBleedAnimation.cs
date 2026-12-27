using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Duckov.UI;
using Duckov.UI.BarDisplays;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    // CurrentHealth 同步通知两个 UI。作用域只包住非致死流血的赋值，不改变扣血、事件或原版数值显示。
    internal static class ModeFBleedAnimation
    {
        private static Health bleeding;
        private static float expected;
        private static BarDisplay hpDisplay;

        internal static void SetHealth(Health health, float nextHealth)
        {
            Health previous = bleeding;
            float previousValue = expected;
            BarDisplay previousDisplay = hpDisplay;
            bleeding = health;
            expected = nextHealth;
            hpDisplay = null;
            try { health.CurrentHealth = nextHealth; }
            finally
            {
                bleeding = previous;
                expected = previousValue;
                hpDisplay = previousDisplay;
            }
        }

        internal static void IdentifyHpDisplay(Health health, BarDisplay display)
        {
            if (ReferenceEquals(bleeding, health)) hpDisplay = display;
        }

        private static bool IsBleedRefresh(object owner)
        {
            if (ReferenceEquals(bleeding, null) || bleeding.CurrentHealth != expected) return false;
            return owner is HealthBar bar ? ReferenceEquals(bar.target, bleeding) : ReferenceEquals(owner, hpDisplay);
        }

        // T 是官方 DOFillAmount 返回的具体类型。安装补丁时绑定强类型委托，无需引入新的动画库。
        private sealed class Fill<T> where T : class
        {
            private static readonly ConditionalWeakTable<Image, Fill<T>> slots = new ConditionalWeakTable<Image, Fill<T>>();
            private static readonly FieldInfo onKill = typeof(T).GetField("onKill");
            private static readonly Func<T, bool> playing = BindQuery("IsPlaying");
            private static readonly Func<T, bool> backwards = BindQuery("IsBackwards");
            private static readonly Func<T, float, float, bool, T> change =
                (Func<T, float, float, bool, T>)Delegate.CreateDelegate(typeof(Func<T, float, float, bool, T>),
                    typeof(T).GetMethod("ChangeEndValue", new[] { typeof(float), typeof(float), typeof(bool) }));

            private T tween;
            private readonly Delegate release;
            private Fill()
            {
                release = Delegate.CreateDelegate(onKill.FieldType, this, nameof(Release));
            }

            private static Func<T, bool> BindQuery(string name)
            {
                Type extensions = typeof(T).Assembly.GetType("DG.Tweening.TweenExtensions", true);
                return (Func<T, bool>)Delegate.CreateDelegate(typeof(Func<T, bool>), extensions.GetMethod(name));
            }

            private void Release() { tween = null; }

            // 普通受击、治疗、重新绑定及销毁都会走原版 DOKill。先清除引用，避免误用池化后的动画。
            internal static void Remember(T created, object owner, Image image)
            {
                if (ReferenceEquals(bleeding, null)) return;
                try
                {
                    if (!IsBleedRefresh(owner) || created == null || onKill.GetValue(created) != null) return;
                    Fill<T> slot;
                    if (!slots.TryGetValue(image, out slot))
                    {
                        slot = new Fill<T>();
                        slots.Add(image, slot);
                    }
                    onKill.SetValue(created, slot.release);
                    slot.tween = created;
                }
                catch { } // 绑定失败时保留刚创建的原版动画。
            }

            internal static bool TryReuse(object owner, Image image, float amount, float duration)
            {
                if (ReferenceEquals(bleeding, null)) return false;
                try
                {
                    Fill<T> slot;
                    if (!IsBleedRefresh(owner) || !(duration > 0f) || image == null ||
                        !slots.TryGetValue(image, out slot) || slot.tween == null ||
                        !playing(slot.tween) || backwards(slot.tween)) return false;

                    // 与官方 DOFillAmount 一样约束终点。以当前显示值重新开始，保留原缓动与时间源。
                    return change(slot.tween, Mathf.Clamp01(amount), duration, true) != null;
                }
                catch { return false; }
            }
        }

        // 两个官方函数的尾部都是 DOKill(image, false) + DOFillAmount(image, amount, duration)。
        // 仅在原版动画可以复用时跳过这段。其余路径原样执行，包括 HUD 的 SetEase。
        internal static IEnumerable<CodeInstruction> PatchFill(IEnumerable<CodeInstruction> instructions, ILGenerator generator, bool hud)
        {
            var code = new List<CodeInstruction>(instructions);
            try
            {
                int fill = code.FindIndex(c => c.opcode == OpCodes.Call && c.operand is MethodInfo m &&
                    m.DeclaringType.FullName == "DG.Tweening.DOTweenModuleUI" && m.Name == "DOFillAmount");
                int first = fill - 10;
                int pop = fill + (hud ? 3 : 1);
                if (first < 0 || pop + 1 >= code.Count ||
                    code[first].opcode != OpCodes.Ldarg_0 || code[first + 1].opcode != OpCodes.Ldfld ||
                    !(code[first + 1].operand is FieldInfo image) || image.FieldType != typeof(Image) ||
                    code[first + 2].opcode != OpCodes.Ldc_I4_0 || code[first + 3].opcode != OpCodes.Call ||
                    !(code[first + 3].operand is MethodInfo kill) || kill.Name != "DOKill" ||
                    kill.DeclaringType.FullName != "DG.Tweening.ShortcutExtensions" || code[first + 4].opcode != OpCodes.Pop ||
                    code[fill - 5].opcode != OpCodes.Ldarg_0 || code[fill - 4].opcode != OpCodes.Ldfld ||
                    !Equals(code[fill - 4].operand, image) || code[fill - 3].opcode != (hud ? OpCodes.Ldloc_1 : OpCodes.Ldloc_2) ||
                    code[fill - 2].opcode != OpCodes.Ldarg_0 || code[fill - 1].opcode != OpCodes.Ldfld ||
                    !(code[fill - 1].operand is FieldInfo duration) || duration.FieldType != typeof(float) ||
                    code[pop].opcode != OpCodes.Pop || code[pop + 1].opcode != OpCodes.Ret ||
                    (hud && (code[fill + 1].opcode != OpCodes.Ldc_I4_S || code[fill + 2].opcode != OpCodes.Call ||
                             !(code[fill + 2].operand is MethodInfo ease) || ease.Name != "SetEase")))
                    throw new InvalidOperationException("未识别官方血条动画调用");
                for (int i = first; i <= pop; i++)
                    if (code[i].blocks.Count != 0 || (i != first && code[i].labels.Count != 0))
                        throw new InvalidOperationException("血条动画调用包含额外的跳转");

                Type tween = ((MethodInfo)code[fill].operand).ReturnType;
                Type slot = typeof(Fill<>).MakeGenericType(tween);
                RuntimeHelpers.RunClassConstructor(slot.TypeHandle);
                MethodInfo remember = AccessTools.Method(slot, "Remember");
                MethodInfo reuse = AccessTools.Method(slot, "TryReuse");
                if (remember == null || reuse == null) throw new MissingMethodException(slot.Name);

                Label done = generator.DefineLabel();
                // HUD 计算占比时，分母非正的分支直接跳到 DOKill 段入口。两条分支都必须先判断能否复用。
                var entry = new CodeInstruction(OpCodes.Ldarg_0);
                entry.labels.AddRange(code[first].labels);
                code[first].labels.Clear();
                code[pop + 1].labels.Add(done);
                code.InsertRange(pop, new[] {
                    new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, image),
                    new CodeInstruction(OpCodes.Call, remember)
                });
                code.InsertRange(first, new[] {
                    entry, new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldfld, image),
                    new CodeInstruction(code[fill - 3].opcode), new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Ldfld, duration), new CodeInstruction(OpCodes.Call, reuse),
                    new CodeInstruction(OpCodes.Brtrue, done)
                });
            }
            catch (Exception ex)
            {
                ModBehaviour.CriticalLog("[ModeF] 保留原版血条动画，HUD=" + hud + " " + ex.Message);
            }
            return code;
        }
    }

    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(BarDisplayController_HP), "OnHealthChange", new Type[] { typeof(Health) })]
    internal static class ModeFIdentifyHpDisplayPatch
    {
        [HarmonyPrefix]
        private static void Prefix(Health __0, BarDisplay ___bar)
        {
            ModeFBleedAnimation.IdentifyHpDisplay(__0, ___bar);
        }
    }

    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(HealthBar), "Refresh", new Type[] { })]
    internal static class ModeFFollowFillPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            return ModeFBleedAnimation.PatchFill(instructions, generator, false);
        }
    }

    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(BarDisplay), nameof(BarDisplay.SetValue), new Type[] { typeof(float), typeof(float), typeof(string), typeof(float) })]
    internal static class ModeFHpFillPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            return ModeFBleedAnimation.PatchFill(instructions, generator, true);
        }
    }
}
