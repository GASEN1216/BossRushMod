using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    // TraceTarget 仍按原周期请求。跨帧只保留尚在队列中的相同请求，不复用已经算出的路径。
    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(AI_PathControl), nameof(AI_PathControl.MoveToPos), new Type[] { typeof(Vector3) })]
    internal static class ModeFPathRequests
    {
        // 与本项目已有的在途寻路保护一致。计时从真正入队开始，不能被重复请求续期。
        private const float MaxQueueAge = 2.5f;

        // 委托绑定到控制器，不能跨控制器复用。弱键使控制器及其回调可以随角色一起回收。
        private sealed class Request
        {
            internal OnPathDelegate Callback;
            internal CharacterMainControl Boss;
            internal Seeker Seeker;
            internal ABPath Path;
            internal ushort PathId;
            internal int Session, Frame, Mask, Tags;
            internal int[] Penalties;
            internal float QueuedAt;
            internal AstarPath World;
            internal OnPathDelegate PathCallback;
            internal NNConstraint Constraint;
            internal ABPath BeingReplaced;
        }

        private static readonly ConditionalWeakTable<AI_PathControl, Request> requests =
            new ConditionalWeakTable<AI_PathControl, Request>();

        private static bool IsRegistered(ModBehaviour host, CharacterMainControl boss)
        {
            return host != null && host.IsModeFActive && boss != null &&
                   host.ModeFRuntime.modeFActiveBossSet.Contains(boss);
        }

        [HarmonyPrefix]
        private static bool Prefix(AI_PathControl __instance, Vector3 __0)
        {
            if (!__instance.WaitingForPathResult || __instance.path != null || __instance.ReachedEndOfPath)
                return true;

            Request request;
            if (!requests.TryGetValue(__instance, out request))
                return true;

            request.BeingReplaced = null;
            ModBehaviour host = ModBehaviour.Instance;
            Seeker seeker = __instance.seeker;
            if (!ReferenceEquals(request.Boss, __instance.controller) || !IsRegistered(host, request.Boss) ||
                request.Session != host.CurrentModeFSessionToken || seeker == null || !ReferenceEquals(request.Seeker, seeker))
                return true;

            // Seeker 也可能被其它行为直接使用。对象池能重用同一条 Path，必须同时核对编号。
            ABPath path = request.Path;
            if (path == null || !ReferenceEquals(seeker.GetCurrentPath(), path) || path.pathID != request.PathId ||
                path.error || request.Mask != seeker.graphMask.value || request.Tags != seeker.traversableTags ||
                !ReferenceEquals(request.Penalties, seeker.tagPenalties))
                return true;

            PathState state = path.PipelineState;
            bool sameFrame = request.Frame == Time.frameCount;
            OnPathDelegate callback = path.callback;
            if (!CanReuseDispatch(state, sameFrame, seeker.preProcessPath, path.immediateCallback,
                    callback, request.PathCallback) ||
                path.GetType() != typeof(ABPath) || !ReferenceEquals(callback.Target, seeker))
                return true;

            if (!path.originalEndPoint.Equals(__0) || !path.originalStartPoint.Equals(__instance.transform.position))
            {
                // 坐标变化始终交给原版取消和重发。这里只记下尚未动工的候选，等新请求成功后再确认。
                try
                {
                    if (state == PathState.PathQueue && CanKeepRequest(request, seeker, path, state))
                        request.BeingReplaced = path;
                }
                catch { } // 无法确认身份，仍按原坐标重新派发。
                return true;
            }

            return !CanKeepRequest(request, seeker, path, state);
        }

        // 同帧也可能插入预处理或改写回调，不能仅凭两次请求的坐标相同就吞掉第二次派发。
        internal static bool CanReuseDispatch(PathState state, bool sameFrame, OnPathDelegate preProcess,
            OnPathDelegate immediate, OnPathDelegate current, OnPathDelegate expected)
        {
            return (state == PathState.PathQueue || (sameFrame && state == PathState.Processing)) &&
                   preProcess == null && immediate == null && current != null && ReferenceEquals(current, expected);
        }

        private static bool CanKeepRequest(Request request, Seeker seeker, ABPath path, PathState state)
        {
            // 取消只给旧任务标错，并不会从 A* 队列摘掉它。相同任务保留原位，避免一直排到队尾。
            float age = Time.unscaledTime - request.QueuedAt;
            if (!(age >= 0f && age < MaxQueueAge) || request.World == null ||
                !ReferenceEquals(request.World, AstarPath.active) || request.World.isScanning)
                return false;

            // 自定义代价或终点策略可能随时间变化，让原版重新派发。
            if (seeker.traversalProvider != null || path.traversalProvider != null ||
                path.calculatePartial || path.endingCondition != null)
                return false;

            // 官方 ABPath 初始化用 PathNNConstraint.Walkable。只接受这一组默认寻点条件。
            NNConstraint constraint = path.nnConstraint;
            if (constraint == null || !ReferenceEquals(constraint, request.Constraint) ||
                constraint.GetType() != typeof(PathNNConstraint) || !constraint.constrainArea ||
                !constraint.constrainWalkability || !constraint.walkable || !constraint.constrainTags || !constraint.constrainDistance)
                return false;

            // ABPath.Prepare 会设置 area、修正起终点，只有尚未出队时才能核对这三项。
            if (state == PathState.PathQueue && (constraint.area != -1 ||
                !path.startPoint.Equals(path.originalStartPoint) || !path.endPoint.Equals(path.originalEndPoint)))
                return false;

            // 最后再读一次状态，避免复用检查期间已出队或完成的任务。
            return path.enabledTags == request.Tags && constraint.graphMask.value == request.Mask &&
                   ReferenceEquals(path.tagPenalties, request.Penalties) &&
                   path.heuristic == request.World.heuristic && path.heuristicScale == request.World.heuristicScale &&
                   path.CompleteState == PathCompleteState.NotCalculated && path.PipelineState == state;
        }

        private static Path StartPath(Seeker seeker, Vector3 origin, Vector3 target, AI_PathControl control)
        {
            ModBehaviour host = ModBehaviour.Instance;
            if (!IsRegistered(host, control.controller))
                return seeker.StartPath(origin, target, new OnPathDelegate(control.OnPathComplete));

            Request request;
            if (!requests.TryGetValue(control, out request))
            {
                request = new Request { Callback = control.OnPathComplete };
                requests.Add(control, request);
            }

            ABPath old = control.WaitingForPathResult ? request.BeingReplaced : null;
            request.BeingReplaced = null;
            request.Path = null;
            request.World = seeker.preProcessPath == null && seeker.traversalProvider == null ? AstarPath.active : null;
            Path path = seeker.StartPath(origin, target, request.Callback);
            if (old != null && path != null && !path.error && !ReferenceEquals(old, path) && ReferenceEquals(seeker.GetCurrentPath(), path))
                ModeFCancelledPathPatch.Mark(old, request.PathId, request.Constraint, request.PathCallback);
            request.Boss = control.controller;
            request.Session = host.CurrentModeFSessionToken;
            request.Frame = Time.frameCount;
            request.Seeker = seeker;
            request.Mask = seeker.graphMask.value;
            request.Tags = seeker.traversableTags;
            request.Penalties = seeker.tagPenalties;
            request.Path = path as ABPath;
            request.QueuedAt = Time.unscaledTime;
            request.PathCallback = path?.callback;
            request.Constraint = path?.nnConstraint;
            if (request.Path != null) request.PathId = path.pathID;
            return path;
        }

        // 只替换原版 new OnPathDelegate(this.OnPathComplete) 和紧随其后的 StartPath。
        // 保留原版的清路、取消、坐标读取和等待标志。在签名变化时让原版继续处理。
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            MethodInfo callback = AccessTools.Method(typeof(AI_PathControl), nameof(AI_PathControl.OnPathComplete), new[] { typeof(Path) });
            MethodInfo start = AccessTools.Method(typeof(Seeker), nameof(Seeker.StartPath),
                new[] { typeof(Vector3), typeof(Vector3), typeof(OnPathDelegate) });
            for (int i = 1; i + 2 < code.Count; i++)
            {
                if (code[i - 1].opcode != OpCodes.Ldarg_0 || code[i].opcode != OpCodes.Ldftn || !Equals(code[i].operand, callback) ||
                    code[i + 1].opcode != OpCodes.Newobj || (code[i + 1].operand as ConstructorInfo)?.DeclaringType != typeof(OnPathDelegate) ||
                    code[i + 2].opcode != OpCodes.Callvirt || !Equals(code[i + 2].operand, start) ||
                    code[i + 1].labels.Count != 0 || code[i + 2].labels.Count != 0 ||
                    code[i].blocks.Count != 0 || code[i + 1].blocks.Count != 0 || code[i + 2].blocks.Count != 0)
                    continue;

                code[i].opcode = OpCodes.Call;
                code[i].operand = AccessTools.Method(typeof(ModeFPathRequests), nameof(StartPath));
                code.RemoveRange(i + 1, 2);
                return code;
            }
            ModBehaviour.CriticalLog("[ModeF] 未匹配 AI_PathControl 的 StartPath 调用，保留原版寻路。");
            return code;
        }
    }

    // A* 取消只标错，出队时仍先执行 Prepare（查找起终点、加入临时节点），之后才检查错误。
    // 仅略过已确认替换的旧 ABPath 的准备。保留 PrepareBase、队列、清理、回调和池释放。
    [BossRushPack(BossRushPackIds.Challenge)]
    [HarmonyPatch(typeof(ABPath), "Prepare", new Type[] { })]
    internal static class ModeFCancelledPathPatch
    {
        private sealed class Marker
        {
            internal ushort Id;
            internal readonly WeakReference<OnPathDelegate> Callback = new WeakReference<OnPathDelegate>(null);
            internal volatile NNConstraint Constraint;
        }

        private static readonly ConditionalWeakTable<ABPath, Marker> cancelled =
            new ConditionalWeakTable<ABPath, Marker>();

        internal static void Mark(ABPath path, ushort id, NNConstraint constraint, OnPathDelegate callback)
        {
            try
            {
                if (!path.error || path.PipelineState != PathState.PathQueue || path.pathID != id ||
                    !ReferenceEquals(path.nnConstraint, constraint) || !ReferenceEquals(path.callback, callback))
                    return;

                Marker marker;
                if (!cancelled.TryGetValue(path, out marker))
                {
                    marker = new Marker();
                    cancelled.Add(path, marker);
                }
                marker.Id = id;
                marker.Callback.SetTarget(callback);
                // Path.Reset 每次新建约束。最后发布它，避免对象池重用和 16 位 pathID 回卷误伤新任务。
                marker.Constraint = constraint;
            }
            catch { } // 标记失败时保留官方 Prepare。
        }

        [HarmonyPrefix]
        private static bool Prefix(ABPath __instance)
        {
            // 可能在 A* 工作线程中运行。只读托管字段，不访问 Unity 对象及模式登记表。
            try
            {
                if (!__instance.error || __instance.PipelineState != PathState.Processing ||
                    __instance.nnConstraint == null || __instance.immediateCallback != null || __instance.traversalProvider != null ||
                    AstarPath.OnPathPreSearch != null || AstarPath.OnPathPostSearch != null)
                    return true;

                Marker marker;
                OnPathDelegate callback;
                return !cancelled.TryGetValue(__instance, out marker) ||
                       !ReferenceEquals(marker.Constraint, __instance.nnConstraint) || marker.Id != __instance.pathID ||
                       !marker.Callback.TryGetTarget(out callback) || !ReferenceEquals(callback, __instance.callback);
            }
            catch { return true; }
        }
    }
}
