using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    // 场景树和角色一起由本趟场景销毁。所有路径只在幕布内解析一次。
    internal sealed class MoonwatchStates
    {
        private readonly MoonwatchNavigation nav;
        private readonly Dictionary<string, MoonwatchStateTable.Choice> active =
            new Dictionary<string, MoonwatchStateTable.Choice>();
        private readonly Dictionary<string, GameObject> nodes = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, Transform> movers = new Dictionary<string, Transform>();

        internal MoonwatchStates(Transform world, MoonwatchNavigation navigation)
        {
            nav = navigation;
            nav.PrepareStates();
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
                foreach (var pair in nav.States.Movers)
                    if (pair.Value.GetString("group", "") == group.Id &&
                        pair.Value.GetArray("poses").Exists(v => v.GetString("id", "") == target.Id))
                        Pose(pair.Key, target.Id);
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
            var previous = active[group];
            var next = nav.States.Groups[group].Find(id);
            if (previous == next) return;
            // 先提交导航，失败时状态节点仍然是旧的。写块失败必须按原样重放已经写过的部分。
            nav.Select(previous, next);
            try { nav.Apply(false, peak, wet, closed); }
            catch
            {
                nav.Select(next, previous);
                nav.Apply(false, peak, wet, closed);
                throw;
            }
            nodes[previous.Path].SetActive(false);
            nodes[next.Path].SetActive(true);
            Physics.SyncTransforms();
            active[group] = next;
        }

        internal bool HasMotion(string id)
        {
            return Mover(id) && nav.States.Movers[id].GetArray("poses").Count >= 2;
        }

        private static Vector3 Vector(BossRushJsonValue row, string name)
        {
            var v = row.GetArray(name);
            if (v.Count != 3) throw new FormatException("姿态 " + name);
            return new Vector3(v[0].AsFloat(0), v[1].AsFloat(0), v[2].AsFloat(0));
        }

        // 作者原始欧拉角为 Three.js XYZ 弧度。北向翻转 Z，绕 X 和 Y 的角度需反号。
        private static Quaternion Rotation(BossRushJsonValue row)
        {
            var v = Vector(row, "rotation") * Mathf.Rad2Deg;
            return Quaternion.AngleAxis(-v.x, Vector3.right) * Quaternion.AngleAxis(-v.y, Vector3.up)
                * Quaternion.AngleAxis(v.z, Vector3.forward);
        }

        internal void Pose(string id, string pose)
        {
            var data = nav.States.Movers[id].GetArray("poses").Find(p => p.GetString("id", "") == pose);
            if (data == null) throw new FormatException(id + "/" + pose);
            movers[id].SetPositionAndRotation(Vector(data, "position"), Rotation(data));
        }

        internal void Move(string id, float progress)
        {
            var poses = nav.States.Movers[id].GetArray("poses");
            float index = Mathf.Clamp01(progress) * (poses.Count - 1);
            int i = Mathf.Min(poses.Count - 2, Mathf.FloorToInt(index));
            var a = poses[i];
            var b = poses[i+1];
            movers[id].SetPositionAndRotation(
                Vector3.Lerp(Vector(a,"position"), Vector(b,"position"), index-i),
                Quaternion.Slerp(Rotation(a), Rotation(b), index-i));
        }
    }
}
