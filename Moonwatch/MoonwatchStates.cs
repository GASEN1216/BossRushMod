using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    // 场景树和角色一起由本趟场景销毁。所有路径只在幕布内解析一次。
    internal sealed class MoonwatchStates
    {
        private readonly MoonwatchNavigation nav;
        internal int Revision { get; private set; }
        private readonly Dictionary<string, MoonwatchStateTable.Choice> active =
            new Dictionary<string, MoonwatchStateTable.Choice>();
        private readonly Dictionary<string, GameObject> nodes = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, Transform> movers = new Dictionary<string, Transform>();

        internal MoonwatchStates(Transform world, MoonwatchNavigation navigation)
        {
            nav = navigation;
            foreach (var group in nav.States.Groups.Values)
                foreach (var state in group.Choices)
                {
                    var t = world.Find(state.Path);
                    if (!t) throw new InvalidOperationException(state.Path);
                    nodes.Add(state.Path, t.gameObject);
                }
            foreach (string id in nav.States.Movers.Keys)
            {
                Transform t = world.Find("Movers/" + id);
                if (!t) throw new InvalidOperationException("Movers/" + id);
                movers.Add(id, t);
            }
        }

        internal void Start(System.Random rng, Func<string, string> pinned)
        {
            foreach (var group in nav.States.Groups.Values)
            {
                string id = pinned(group.Id);
                var target = id == null ? group.Roll(rng.NextDouble()) : group.Find(id);
                foreach (var option in group.Choices) nodes[option.Path].SetActive(option == target);
                active.Add(group.Id, target);
                nav.Select(null, target);
            }
            ++Revision;
            // 作者姿态为世界坐标，父件先于子件就位，避免父件二次带动子件。
            foreach (string id in nav.States.MotionOrder)
            {
                var mover = nav.States.Movers[id];
                string group = mover.GetString("group", "");
                string state = Current(group);
                if (state != null && mover.GetArray("poses").Exists(v => v.GetString("id", "") == state))
                    Pose(id, state);
            }
            Physics.SyncTransforms();
        }

        internal string Current(string group)
        {
            MoonwatchStateTable.Choice state;
            return active.TryGetValue(group, out state) ? state.Id : null;
        }

        internal Transform Mover(string id)
        {
            Transform result;
            return movers.TryGetValue(id, out result) ? result : null;
        }

        internal void Switch(string group, string id, bool peak, bool wet, HashSet<string> closed)
        {
            SwitchTogether(group, id, null, null, peak, wet, closed);
        }

        internal void SwitchTogether(string group, string id, string linked, string linkedId,
            bool peak, bool wet, HashSet<string> closed)
        {
            var previous = active[group];
            var next = nav.States.Groups[group].Find(id);
            var oldLink = linked == null ? null : active[linked];
            var newLink = linked == null ? null : nav.States.Groups[linked].Find(linkedId);
            if (previous == next && oldLink == newLink) return;
            // 洪峰和渗水一起筛选，共块只提交一次。导航写入失败先回放上一组合，实体仍保留原态。
            nav.Select(previous, next);
            if (linked != null) nav.Select(oldLink, newLink);
            try { nav.Apply(false, peak, wet, closed); }
            catch
            {
                nav.Select(next, previous);
                if (linked != null) nav.Select(newLink, oldLink);
                nav.Apply(false, peak, wet, closed);
                throw;
            }
            Show(previous, next);
            if (linked != null) Show(oldLink, newLink);
            Physics.SyncTransforms();
        }

        private void Show(MoonwatchStateTable.Choice previous, MoonwatchStateTable.Choice next)
        {
            if (previous == next) return;
            nodes[previous.Path].SetActive(false);
            nodes[next.Path].SetActive(true);
            active[next.GroupId] = next;
            ++Revision;
        }

        // 有替身的物件在稳态只用作者的 States 子树。过渡中只移动 Movers 的形体。
        // 月亮撞墙后 landed 还承担破墙、残骸，保持该支启用直到入水动画结束。
        internal void StartMotion(string group, string id)
        {
            var item = movers[id].gameObject;
            if (item.activeSelf) return;
            nodes[active[group].Path].SetActive(false);
            item.SetActive(true);
        }

        internal void EndMotion(string group, string id)
        {
            movers[id].gameObject.SetActive(false);
            nodes[active[group].Path].SetActive(true);
        }

        internal void Blend(string id, string from, string to, float progress)
        {
            var poses = nav.States.Movers[id].GetArray("poses");
            var a = poses.Find(p => p.GetString("id", "") == from);
            var b = poses.Find(p => p.GetString("id", "") == to);
            var position = Vector3.Lerp(Vector(a, "position"), Vector(b, "position"), progress);
            var rotation = Rotation(Vector3.Lerp(Vector(a, "rotation"), Vector(b, "rotation"), progress));
            movers[id].SetPositionAndRotation(position, rotation);
            if (a.GetArray("scale").Count != 0 || b.GetArray("scale").Count != 0)
            {
                var start = a.GetArray("scale").Count == 3 ? Vector(a, "scale") : Vector3.one;
                var end = b.GetArray("scale").Count == 3 ? Vector(b, "scale") : Vector3.one;
                movers[id].localScale = Vector3.Lerp(start, end, progress);
            }
        }

        internal bool HasMotion(string id)
        {
            return Mover(id) && nav.States.Movers[id].GetArray("poses").Count >= 2;
        }

        private static Vector3 Vector(BossRushJsonValue row, string name)
        {
            var v = name == null ? row.Items : row.GetArray(name);
            if (v.Count != 3) throw new FormatException("姿态 " + name);
            return new Vector3(v[0].AsFloat(0), v[1].AsFloat(0), v[2].AsFloat(0));
        }

        // 作者原始欧拉角为 Three.js XYZ 弧度。北向翻转 Z，绕 X 和 Y 的角度需反号。
        private static Quaternion Rotation(BossRushJsonValue row)
        {
            return Rotation(Vector(row, "rotation"));
        }

        private static Quaternion Rotation(Vector3 radians)
        {
            var v = radians * Mathf.Rad2Deg;
            return Quaternion.AngleAxis(-v.x, Vector3.right) * Quaternion.AngleAxis(-v.y, Vector3.up)
                * Quaternion.AngleAxis(v.z, Vector3.forward);
        }

        private BossRushJsonValue FindPose(string id, string pose)
        {
            var data = nav.States.Movers[id].GetArray("poses").Find(p => p.GetString("id", "") == pose);
            if (data == null) throw new FormatException(id + "/" + pose);
            return data;
        }

        internal Vector3 PosePosition(string id, string pose)
        {
            return Vector(FindPose(id, pose), "position");
        }

        internal void Pose(string id, string pose)
        {
            var data = FindPose(id, pose);
            movers[id].SetPositionAndRotation(Vector(data, "position"), Rotation(data));
        }

        internal void Move(string id, float progress)
        {
            var poses = nav.States.Movers[id].GetArray("poses");
            float index = Mathf.Clamp01(progress) * (poses.Count - 1);
            int i = Mathf.Min(poses.Count - 2, Mathf.FloorToInt(index));
            var a = poses[i];
            var b = poses[i+1];
            Vector3 position = Vector3.Lerp(Vector(a, "position"), Vector(b, "position"), index - i);
            var route = nav.States.Movers[id].GetArray("route");
            if (route.Count >= 2)
            {
                float t = Mathf.Clamp01(progress) * (route.Count - 1);
                int j = Mathf.Min(route.Count - 2, Mathf.FloorToInt(t));
                position = Vector3.Lerp(Vector(route[j], null), Vector(route[j + 1], null), t - j);
            }
            // 月亮沿路滚过多圈。四元数最短弧会吃掉作者指定的整圈。
            var rotation = Rotation(Vector3.Lerp(Vector(a, "rotation"), Vector(b, "rotation"), index - i));
            movers[id].SetPositionAndRotation(position, rotation);
        }
    }
}
