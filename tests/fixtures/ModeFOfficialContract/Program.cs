using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Duckov.UI;
using Duckov.UI.BarDisplays;
using HarmonyLib;
using OnPathDelegate = Pathfinding.OnPathDelegate;
using PathState = Pathfinding.PathState;

namespace BossRush
{
    // 只提供编译和记录未命中所需的宿主接口。测试不运行 Unity 的原生方法。
    internal class ModBehaviour
    {
        internal static ModBehaviour Instance => null;
        internal bool IsModeFActive => false;
        internal int CurrentModeFSessionToken => 0;
        internal ModBehaviour ModeFRuntime => this;
        internal HashSet<CharacterMainControl> modeFActiveBossSet => null;
        internal static int Warnings;
        internal static void CriticalLog(string message) { Warnings++; }
    }

    internal static class Program
    {
        private static void Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                string file = name == "0Harmony" ? args[1] : Path.Combine(args[0], name + ".dll");
                return File.Exists(file) ? Assembly.LoadFrom(file) : null;
            };
            try { CheckBindings(); }
            catch (Exception error)
            {
                // Mono and .NET Framework can fail to render a Unity frame during exception formatting.
                for (Exception e = error; e != null; e = e.InnerException)
                {
                    Console.Error.WriteLine(e.GetType().FullName);
                    try { Console.Error.WriteLine(e.Message); } catch { }
                }
                Environment.ExitCode = 1;
            }
        }

        private static void CheckBindings()
        {
            Type hp = typeof(BarDisplayController_HP);
            if (AccessTools.Method(hp, "OnHealthChange", new[] { typeof(Health) }) == null ||
                AccessTools.Field(hp, "bar")?.FieldType != typeof(BarDisplay))
                throw new Exception("HP 的血量事件或 bar 绑定发生变化");

            CheckPathDispatch();
            CheckRewrite(typeof(ModeFPathRequests),
                AccessTools.Method(typeof(AI_PathControl), "MoveToPos", new[] { typeof(UnityEngine.Vector3) }), "StartPath");
            var prepare = AccessTools.DeclaredMethod(typeof(Pathfinding.ABPath), "Prepare", Type.EmptyTypes);
            if (prepare == null || prepare.ReturnType != typeof(void) || prepare.IsStatic ||
                AccessTools.Method(typeof(ModeFCancelledPathPatch), "Prefix", new[] { typeof(Pathfinding.ABPath) }) == null)
                throw new Exception("ABPath.Prepare 或取消路径前缀的签名发生变化");
            CheckRewrite(typeof(ModeFPathFollow),
                AccessTools.Method(typeof(AI_PathControl), nameof(AI_PathControl.Update), Type.EmptyTypes), "Enabled", "Direction");
            CheckRewrite(typeof(ModeFSearch),
                AccessTools.Method(typeof(AIMainBrain), "DoSearch", new[] { typeof(AIMainBrain.SearchTaskContext) }), "Enabled");
            CheckRewrite(typeof(ModeFSoundBroadcast),
                AccessTools.Method(typeof(AIMainBrain), nameof(AIMainBrain.MakeSound), new[] { typeof(AISound) }), "Dispatch");
            CheckRewrite(typeof(ModeFSoundListener),
                AccessTools.Method(typeof(AICharacterController), "OnSound", new[] { typeof(AISound) }), "ReadTime", "Direction");
            CheckRewrite(typeof(ModeFProjectileHitsPatch),
                AccessTools.Method(typeof(Projectile), "UpdateMoveAndCheck", Type.EmptyTypes), "CastOrigin", "StoreHits");
            CheckRewrite(typeof(ModeFProjectileHistoryPatch),
                AccessTools.Method(typeof(Projectile), "Init", Type.EmptyTypes), "GetHistory");
            CheckRewrite(typeof(ModeFFollowFillPatch),
                AccessTools.Method(typeof(HealthBar), "Refresh", Type.EmptyTypes), "TryReuse", "Remember");
            CheckRewrite(typeof(ModeFHpFillPatch),
                AccessTools.Method(typeof(BarDisplay), "SetValue", new[] { typeof(float), typeof(float), typeof(string), typeof(float) }), "TryReuse", "Remember");
        }

        private static void CheckPathDispatch()
        {
            // 使用官方委托和状态枚举，不构造 Unity 组件或启动 A* 工作线程。
            OnPathDelegate callback = _ => { };
            OnPathDelegate listener = _ => { };
            foreach (var state in new[] { PathState.PathQueue, PathState.Processing })
            {
                if (!ModeFPathRequests.CanReuseDispatch(state, true, null, null, callback, callback) ||
                    ModeFPathRequests.CanReuseDispatch(state, true, listener, null, callback, callback) ||
                    ModeFPathRequests.CanReuseDispatch(state, true, null, listener, callback, callback) ||
                    ModeFPathRequests.CanReuseDispatch(state, true, null, null, listener, callback) ||
                    ModeFPathRequests.CanReuseDispatch(state, true, null, null, callback + listener, callback) ||
                    ModeFPathRequests.CanReuseDispatch(state, true, null, null, null, callback))
                    throw new Exception("同帧寻路未正确保留原回调或放行自定义回调 " + state);
            }
            if (!ModeFPathRequests.CanReuseDispatch(PathState.PathQueue, false, null, null, callback, callback) ||
                ModeFPathRequests.CanReuseDispatch(PathState.Processing, false, null, null, callback, callback) ||
                ModeFPathRequests.CanReuseDispatch(PathState.PathQueue, false, listener, null, callback, callback))
                throw new Exception("跨帧寻路复用越过了队列或回调边界");
            Console.WriteLine("PASS path dispatch callbacks and queue boundaries");
        }

        private static void CheckRewrite(Type patch, MethodInfo target, params string[] expected)
        {
            if (target == null) throw new MissingMethodException(patch.Name);
            MethodInfo rewrite = AccessTools.Method(patch, "Transpiler");
            ILGenerator generator;
            var original = PatchProcessor.GetOriginalInstructions(target, out generator);
            var changed = ((IEnumerable<CodeInstruction>)rewrite.Invoke(null,
                rewrite.GetParameters().Length == 1 ? new object[] { original } : new object[] { original, generator })).ToList();
            var calls = changed.Select(c => c.operand as MethodInfo)
                .Where(m => m != null && m.DeclaringType.Assembly == patch.Assembly).Select(m => m.Name).ToList();
            if (ModBehaviour.Warnings != 0 || !calls.SequenceEqual(expected))
                throw new Exception("未命中官方调用 " + target);
            if (patch == typeof(ModeFSearch))
            {
                if (changed.Count(c => c.operand is MethodInfo m && m.DeclaringType == typeof(UnityEngine.Physics) &&
                    m.Name == "OverlapSphereNonAlloc") != 1 ||
                    !changed.Any(c => c.operand is MethodInfo m && m.DeclaringType == typeof(UnityEngine.Vector3) &&
                        m.Name == "Angle") ||
                    !changed.Any(c => c.operand is MethodInfo m && m.DeclaringType == typeof(AIMainBrain) &&
                        m.Name == "CheckObsticle"))
                    throw new Exception("搜索的物理查询、视角或遮挡判定缺失");
            }
            if (patch == typeof(ModeFSoundBroadcast))
            {
                int notify = changed.FindIndex(c => c.operand is MethodInfo m && m.Name == "Dispatch");
                int player = changed.FindIndex(c => c.operand is MethodInfo m && m.DeclaringType == typeof(AIMainBrain) &&
                    m.Name == "FilterPlayerHearSound");
                if (notify < 0 || player <= notify)
                    throw new Exception("玩家听声过滤或广播顺序发生变化");
            }
            if (patch == typeof(ModeFSoundListener))
            {
                int measure = changed.FindIndex(c => c.operand is MethodInfo m && m.DeclaringType == typeof(UnityEngine.Vector3) &&
                    m.Name == "Distance");
                int heard = changed.FindIndex(c => c.operand is MethodInfo m && m.Name == "ReadTime");
                if (measure < 0 || heard <= measure || !changed.Skip(measure).Take(heard - measure)
                    .Any(c => c.opcode == OpCodes.Bge_Un || c.opcode == OpCodes.Bge_Un_S))
                    throw new Exception("原始听距判断缺失");
            }
            if (patch == typeof(ModeFProjectileHitsPatch))
            {
                if (changed.Count(c => c.operand is MethodInfo m && m.DeclaringType == typeof(UnityEngine.Physics) &&
                    m.Name == "SphereCastAll") != 1 ||
                    !changed.Any(c => c.operand is MethodInfo m && m.Name == "Sort" &&
                        m.DeclaringType == typeof(List<UnityEngine.RaycastHit>)))
                    throw new Exception("官方完整碰撞查询或排序缺失");
            }
            if (expected.Contains("TryReuse"))
            {
                // HUD 的 max <= min 分支跳到动画段入口，不能越过复用判断。
                int reuse = changed.FindIndex(c => (c.operand as MethodInfo)?.Name == "TryReuse");
                int kill = changed.FindIndex(c => (c.operand as MethodInfo)?.Name == "DOKill");
                if (kill <= reuse || changed.Skip(reuse).Take(kill - reuse + 1).Any(c => c.labels.Count != 0))
                    throw new Exception("存在绕过复用判断的分支 " + target);
            }
            Console.WriteLine("PASS " + target.DeclaringType + "." + target.Name + " -> " + string.Join(", ", calls));
        }
    }
}
