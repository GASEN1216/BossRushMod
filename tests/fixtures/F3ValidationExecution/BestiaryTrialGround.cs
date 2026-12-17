using System;
using System.Collections.Generic;

namespace TrialGround
{
    // 只提供离散地面、物理墙和正交投影，站位枚举与射线选择从 Dev 代码提取。
    internal partial class Stage
    {
        private readonly List<BestiaryPoint> haunts = null;
        private readonly Roster roster = new Roster();
        private static bool TryPlayerScene(out int scene) { scene = 5; return true; }
        private static bool SameScene(int scene, int target) { return scene == target; }

        internal static void CheckCases(Action<bool, string> check)
        {
            var stage = new Stage();
            Vector3 home = new Vector3(), stand = new Vector3(11, 0, 4), spawn = new Vector3(-22, 0, 11);
            SpawnPositionHelper.Floor = new[] { home, stand, spawn };
            stage.roster.Points.Add(new BestiaryPoint { Position = stand, Scene = 5 });
            BossRushMapRuntime.Points = new[] { spawn };
            FieldAdventureRoute.Walk = (from, to) => (from.Equals(home) && to.Equals(stand)) || (from.Equals(stand) && to.Equals(spawn));
            int count = 0;
            Action<Vector3, Vector3> receive = (a, b) =>
            {
                check(a.Equals(stand) && b.Equals(spawn), "trial retained both endpoints of a physically connected bending hallway");
                count++;
            };
            var find = stage.DevFindTrialStand(home, 30, true, () => true, receive);
            while (find.MoveNext()) { }
            check(count == 1, "pack found reachable authored spawn when every endpoint was too close to the starting position");
            FieldAdventureRoute.Walk = (from, to) => false;
            find = stage.DevFindTrialStand(home, 30, true, () => true, receive);
            while (find.MoveNext()) { }
            check(count == 1, "navigation candidates behind physical walls cannot be staged");
            bool current = true;
            find = stage.DevFindTrialStand(home, 30, true, () => current, receive);
            check(find.MoveNext(), "trial lookup yields before committing a result");
            current = false;
            while (find.MoveNext()) { }
            check(count == 1, "cancelled position lookup cannot move a later run");

            Vector3 tight = new Vector3(27, 0, 0);
            stage.roster.Points.Clear();
            BossRushMapRuntime.Points = SpawnPositionHelper.Floor = new[] { home, tight };
            FieldAdventureRoute.Walk = (from, to) => true;
            find = stage.DevFindTrialStand(home, 30, true, () => true, (a, b) => count++);
            while (find.MoveNext()) { }
            check(count == 1, "narrow room cannot qualify as a full-distance pack location");

            find = stage.DevFindTrialStand(home, 30, false, () => true, (a, b) => count++);
            while (find.MoveNext()) { }
            check(count == 2, "same room supports a regular spawn without companions");

            Vector3 bend = new Vector3(0, 0, 8), far = new Vector3(0, 0, 40);
            BossRushMapRuntime.Points = new[] { far };
            SpawnPositionHelper.Floor = new[] { home, bend, far };
            FieldAdventureRoute.Walk = (a, b) => (a.Equals(home) && b.Equals(bend)) || (a.Equals(bend) && b.Equals(far));
            bool reached = false;
            find = stage.DevFindTrialStand(home, 30, true, () => true, (a, b) => reached = a.Equals(bend) && b.Equals(far));
            while (find.MoveNext()) { }
            check(reached, "pack can use a connected hallway bend without an authored spawn marker at the bend");

            Camera camera = new Camera();
            Vector3 subject = new Vector3(7, 2, 10), cameraShift = new Vector3(3, 0, 0);
            Physics.WallX = 7;
            check(!BestiaryPointInShiftedView(camera, subject, cameraShift), "predicted ray hits the wall at the subject's orthographic pixel");
            Physics.ObstacleLayer = 2;
            check(!BestiaryPointInShiftedView(camera, subject, cameraShift), "overhead floor blocks the subject even when its health bar is visible");
            Physics.ObstacleLayer = 4;
            check(!BestiaryPointInShiftedView(camera, subject, cameraShift), "half-height cover blocks the camera ray");
            Physics.ObstacleLayer = 1;
            Physics.WallX = 4;
            check(BestiaryPointInShiftedView(camera, subject, cameraShift), "a wall left behind by camera translation does not obscure the subject");
        }
    }

    internal struct Vector3
    {
        internal float x, y, z;
        internal Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        internal static Vector3 forward { get { return new Vector3(0, 0, 1); } }
        internal float sqrMagnitude { get { return x * x + y * y + z * z; } }
        internal static float Distance(Vector3 a, Vector3 b) { return (float)Math.Sqrt((a - b).sqrMagnitude); }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator *(Vector3 a, float k) { return new Vector3(a.x * k, a.y * k, a.z * k); }
    }
    internal struct Quaternion
    {
        private double yaw;
        internal static Quaternion Euler(float x, float y, float z) { return new Quaternion { yaw = y * Math.PI / 180 }; }
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            return new Vector3((float)(v.x * Math.Cos(q.yaw) + v.z * Math.Sin(q.yaw)), v.y,
                (float)(v.z * Math.Cos(q.yaw) - v.x * Math.Sin(q.yaw)));
        }
    }
    internal static class Mathf
    {
        internal static float Max(float a, float b) { return Math.Max(a, b); }
        internal static float Abs(float a) { return Math.Abs(a); }
    }
    internal sealed class BestiaryPoint { internal Vector3 Position; internal int Scene; }
    internal sealed class Roster { internal readonly List<BestiaryPoint> Points = new List<BestiaryPoint>(); }
    internal static class BestiaryRules { internal const float OfficialMinSpawnDistance = 25, FollowerRadiusMax = 5; }
    internal static class BossRushMapRuntime
    {
        internal static Vector3[] Points;
        internal static Vector3[] GetSpawnPointsForScene(string name) { return name == "lab" ? Points : null; }
    }
    internal static class SpawnPositionHelper
    {
        internal static Vector3[] Floor;
        internal static bool TryResolveReachableFrom(Vector3 raw, Vector3 from, float radius, float lift, out Vector3 landed)
        {
            landed = raw;
            return Array.Exists(Floor, point => point.Equals(raw));
        }
    }
    internal static class FieldAdventureRoute
    {
        internal static Func<Vector3, Vector3, bool> Walk;
        internal static bool IsWalkable(Vector3 a, Vector3 b) { return Walk(a, b); }
    }
    internal struct Scene { internal string name; }
    internal static class Duckov
    {
        internal static class Scenes { internal static class MultiSceneCore { internal static Scene? ActiveSubScene = new Scene { name = "lab" }; } }
        internal static class Utilities { internal static class GameplayDataSettings { internal static class Layers { internal const int wallLayerMask = 1, groundLayerMask = 2, halfObsticleLayer = 4; } } }
    }
    internal struct Ray { internal Vector3 origin; }
    internal sealed class Camera
    {
        internal const float Depth = 20;
        internal float nearClipPlane = 1, farClipPlane = Depth;
        internal Vector3 WorldToViewportPoint(Vector3 v) { return new Vector3(v.x / 20 + 0.5f, v.y / 20 + 0.5f, v.z); }
        internal Ray ViewportPointToRay(Vector3 v) { return new Ray { origin = new Vector3((v.x - 0.5f) * 20, (v.y - 0.5f) * 20, 1) }; }
    }
    internal static class F3AutotestJudges
    {
        internal static bool BestiaryInFrame(float x, float y, float z, float near, float far)
        { return x > 0 && x < 1 && y > 0 && y < 1 && z >= near && z <= far; }
    }
    internal enum QueryTriggerInteraction { Ignore }
    internal static class Physics
    {
        internal static float WallX;
        internal static int ObstacleLayer = 1;
        internal static bool Raycast(Ray ray, float distance, int layers, QueryTriggerInteraction triggers)
        { return (layers & ObstacleLayer) != 0 && Math.Abs(ray.origin.x - WallX) < 0.001f && distance >= 2; }
    }
}
