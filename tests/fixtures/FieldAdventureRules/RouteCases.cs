using System;
using System.Collections.Generic;
using BossRush;
using Pathfinding;
using UnityEngine;

internal static partial class Program
{
    private static void RouteEndpointCases()
    {
        AstarPath.active = new AstarPath();
        var from = new Vector3(2, 0, 0);
        var to = new Vector3(20, 0, 0);
        var triangle = new TriangleMeshNode { Project = point => point };
        var path = new ABPath();
        ABPath.Next = path;
        path.path.Add(triangle);
        path.vectorPath.Add(new Vector3(45, 0, 0));
        Check(FieldAdventureRoute.IsWalkable(from, to), "同一大三角面的端点按投影到达");
        Check(Physics.LastDistance == 18f && path.Claims == 0, "同一节点也要扫完整路线并释放路径");
        path.vectorPath.Clear();
        path.vectorPath.Add(new Vector3(45, 0, 0));
        Physics.Blocked = true;
        Check(!FieldAdventureRoute.IsWalkable(from, to), "同一三角面中间的实体墙仍挡住玩家");
        Physics.Blocked = false;
        path.vectorPath.Clear();
        path.vectorPath.Add(new Vector3(45, 0, 0));
        Physics.DoorAcross = true;
        Check(!FieldAdventureRoute.IsWalkable(from, to), "关着的门默认算挡路");
        path.vectorPath.Clear();
        path.vectorPath.Add(new Vector3(45, 0, 0));
        Check(FieldAdventureRoute.IsWalkable(from, to, true), "throughDoors 时关着的门放行");
        path.vectorPath.Clear();
        path.vectorPath.Add(new Vector3(45, 0, 0));
        Physics.Blocked = true;
        Check(!FieldAdventureRoute.IsWalkable(from, to, true), "throughDoors 也不放过墙");
        Physics.Blocked = Physics.DoorAcross = false;

        path.path.Add(new TriangleMeshNode { Project = point => point });
        path.vectorPath.Clear();
        path.vectorPath.Add(new Vector3(5, 0, 3));
        path.vectorPath.Add(new Vector3(15, 0, 3));
        Check(FieldAdventureRoute.IsWalkable(from, to) && path.vectorPath.Count == 4
            && path.vectorPath[1].z == 3 && path.vectorPath[2].z == 3, "跨面路线保留原有的转弯和扫墙分段");
        path.path[1] = new TriangleMeshNode { Project = point => new Vector3(13, 0, 0) };
        Check(!FieldAdventureRoute.IsWalkable(from, to), "虽报完整，实际只走到断路近侧时拒绝");
        path.path[1] = new TriangleMeshNode { Project = point => new Vector3(point.x, 3, point.z) };
        Check(!FieldAdventureRoute.IsWalkable(from, to), "目标上下层落差超限时拒绝");
        path.CompleteState = PathCompleteState.Partial;
        Check(!FieldAdventureRoute.IsWalkable(from, to) && path.Claims == 0, "部分路径拒绝并释放");
    }
}

namespace UnityEngine
{
    public partial struct Vector3
    {
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public float magnitude { get { return (float)Math.Sqrt(sqrMagnitude); } }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return a + b * -1f; }
        public static Vector3 operator /(Vector3 a, float n) { return a * (1f / n); }
        public static float Distance(Vector3 a, Vector3 b) { return (a - b).magnitude; }
    }

    public static partial class Mathf
    {
        public static float Abs(float n) { return Math.Abs(n); }
        public static float Max(float a, float b) { return Math.Max(a, b); }
        public static float Clamp(float n, float min, float max) { return Math.Max(min, Math.Min(n, max)); }
    }

    public enum QueryTriggerInteraction { Ignore }
    public static class LayerMask { public static int GetMask(string name) { return name == "Door" ? 4 : 0; } }
    public static class Physics
    {
        /// <summary>Blocked：路上有墙（任何层都撞）；DoorAcross：路上只有一扇关着的门（只有扫门层才撞）。</summary>
        public static bool Blocked, DoorAcross;
        public static float LastDistance;
        public static bool CapsuleCast(Vector3 a, Vector3 b, float radius, Vector3 direction,
            float distance, int mask, QueryTriggerInteraction mode)
        {
            LastDistance = distance;
            return Blocked || (DoorAcross && (mask & LayerMask.GetMask("Door")) != 0);
        }
    }
}

namespace Pathfinding
{
    internal class AstarPath
    {
        internal static AstarPath active;
        internal bool isScanning;
        internal static void StartPath(ABPath path) { }
    }
    internal class GraphNode { internal virtual Vector3 ClosestPointOnNode(Vector3 p) { return p; } }
    internal sealed class TriangleMeshNode : GraphNode
    {
        internal Func<Vector3, Vector3> Project;
        internal override Vector3 ClosestPointOnNode(Vector3 p) { return Project(p); }
    }
    internal enum PathCompleteState { Complete, Partial }
    internal sealed class ABPath
    {
        internal static ABPath Next;
        internal readonly List<GraphNode> path = new List<GraphNode>();
        internal readonly List<Vector3> vectorPath = new List<Vector3>();
        internal PathCompleteState CompleteState;
        internal bool error;
        internal int Claims;
        internal static ABPath Construct(Vector3 a, Vector3 b, object callback) { return Next; }
        internal void Claim(object owner) { Claims++; }
        internal void Release(object owner) { Claims--; }
        internal void BlockUntilCalculated() { }
    }
}
namespace UnityEngine.AI
{
    internal enum NavMeshPathStatus { PathComplete }
    internal sealed class NavMeshPath { internal NavMeshPathStatus status; internal Vector3[] corners; }
    internal static class NavMesh
    {
        internal const int AllAreas = -1;
        internal static bool CalculatePath(Vector3 a, Vector3 b, int mask, NavMeshPath path) { return false; }
    }
}
namespace Duckov.Utilities
{
    internal static class GameplayDataSettings
    {
        internal static class Layers { internal const int wallLayerMask = 1 | 4, groundLayerMask = 2; }
    }
}
namespace ECM2
{
    public sealed class CharacterMovement : UnityEngine.Component { public float height, stepOffset; public int collisionLayers; }
}
