using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 只抄可见骨架、网格、材质，不实例化角色、血条、枪械、掉落或 AI。
    // 掌鼓人倒地时留下一具与本趟装备一致的骨架。镜中的人保留玩家骨架引用。
    internal sealed class MyriadEcho : IDisposable
    {
        internal const float Asleep = 8f;
        private readonly Transform anchor, shape;
        private readonly Dictionary<Transform, Transform> bones = new Dictionary<Transform, Transform>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> materials = new List<Material>();
        private Transform head, left, right;
        private Quaternion nod, stepL, stepR;
        private readonly bool glass;

        private MyriadEcho(Transform owner, bool mirror)
        {
            glass = mirror;
            anchor = MyriadHouse.Child(owner, mirror ? "Glass" : "Kuang");
            Visible(false);
            shape = MyriadHouse.Child(anchor, "Pose");
        }

        internal static MyriadEcho Capture(CharacterMainControl who, Transform owner, bool mirror)
        {
            if (!who || !who.characterModel || !owner) return null;
            var image = new MyriadEcho(owner, mirror);
            try
            {
                if (image.Copy(who.characterModel)) return image;
                // 一件都没抄到就不演这一段，别拿空影子顶上，更不能让整趟出击跟着报错。
                image.Dispose();
                return null;
            }
            catch
            {
                image.Dispose();
                throw;
            }
        }

        private Transform Bone(Transform source)
        {
            if (!source) return null;
            Transform result;
            if (bones.TryGetValue(source, out result)) return result;
            var parent = Bone(source.parent);
            if (!parent) return null;
            result = MyriadHouse.Child(parent, source.name);
            result.localPosition = source.localPosition;
            result.localRotation = source.localRotation;
            result.localScale = source.localScale;
            bones.Add(source, result);
            return result;
        }

        private bool Copy(CharacterModel model)
        {
            int count = 0;
            bool unseen = MyriadView.Unseen(model);
            var origin = model.transform;
            shape.localScale = origin.lossyScale;
            bones.Add(origin, shape);
            var block = new MaterialPropertyBlock();
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(unseen))
            {
                if (!renderer || !renderer.enabled && !unseen || !MyriadView.Worn(origin, renderer.transform) ||
                    (!glass && (model.RightHandSocket && renderer.transform.IsChildOf(model.RightHandSocket) ||
                    model.LefthandSocket && renderer.transform.IsChildOf(model.LefthandSocket)))) continue;
                if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) continue;
                var src = renderer as SkinnedMeshRenderer;
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = src ? src.sharedMesh : filter ? filter.sharedMesh : null;
                if (!mesh) continue;
                var part = MyriadHouse.Child(Bone(renderer.transform), "Surface").gameObject;
                Renderer surface;
                if (!glass && (mesh.hideFlags != HideFlags.None || mesh.name.EndsWith("(Clone)", StringComparison.Ordinal)))
                {
                    mesh = Object.Instantiate(mesh);
                    meshes.Add(mesh);
                }
                if (src)
                {
                    var skin = part.AddComponent<SkinnedMeshRenderer>();
                    var nodes = src.bones;
                    for (int i = 0; i < nodes.Length; i++) nodes[i] = Bone(nodes[i]);
                    skin.sharedMesh = mesh;
                    skin.bones = nodes;
                    skin.rootBone = Bone(src.rootBone);
                    skin.localBounds = src.localBounds;
                    for (int j = 0; j < mesh.blendShapeCount; ++j) skin.SetBlendShapeWeight(j, src.GetBlendShapeWeight(j));
                    surface = skin;
                }
                else
                {
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    surface = part.AddComponent<MeshRenderer>();
                }
                var slots = renderer.sharedMaterials;
                if (!glass)
                    for (int i = 0; i < slots.Length; ++i)
                        if (slots[i])
                        {
                            slots[i] = new Material(slots[i]);
                            materials.Add(slots[i]);
                        }
                surface.sharedMaterials = slots;
                renderer.GetPropertyBlock(block);
                surface.SetPropertyBlock(block);
                surface.shadowCastingMode = glass ? ShadowCastingMode.Off :
                    unseen && renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly ? ShadowCastingMode.On : renderer.shadowCastingMode;
                ++count;
            }
            if (count == 0) return false;
            if (glass) return true;
            foreach (var pair in bones)
            {
                var name = pair.Key.name.ToLowerInvariant();
                if (name == "head" || name.EndsWith("_head", StringComparison.Ordinal)) head = pair.Value;
                if (!name.Contains("thigh") && !name.Contains("leg") && !name.Contains("foot")) continue;
                if (origin.InverseTransformPoint(pair.Key.position).x < 0)
                {
                    if (!left || left.IsChildOf(pair.Value)) left = pair.Value;
                }
                else if (!right || right.IsChildOf(pair.Value)) right = pair.Value;
            }
            if (!head && model.HelmatSocket) head = Bone(model.HelmatSocket.parent);
            if (head) nod = head.localRotation;
            if (left) stepL = left.localRotation;
            if (right) stepR = right.localRotation;
            bones.Clear();
            return true;
        }

        internal void Visible(bool state)
        {
            if (anchor && anchor.gameObject.activeSelf != state) anchor.gameObject.SetActive(state);
        }

        internal void Place(Vector3 worldPosition, Quaternion worldRotation)
        {
            if (!anchor) return;
            anchor.position = worldPosition;
            anchor.rotation = worldRotation;
            Visible(true);
        }

        internal void Tilt(float degrees)
        {
            if (head) head.localRotation = nod * Quaternion.Euler(0, 0, degrees);
            else if (shape) shape.localRotation = Quaternion.Euler(0, 0, degrees * .25f);
        }

        internal void WatchEast()
        {
            if (!anchor) return;
            anchor.localPosition = new Vector3(3.16f, .047f, 4);
            anchor.localRotation = Quaternion.Euler(18, 90, 0);
            if (head) head.localRotation = nod * Quaternion.Euler(-18, 0, 0);
            if (left) left.localRotation = stepL * Quaternion.Euler(-26, 0, 0);
            Visible(true);
        }

        internal void Blacken(Material ink)
        {
            foreach (var r in shape.GetComponentsInChildren<Renderer>(true))
            {
                var slots = r.sharedMaterials;
                for (int j = 0; j < slots.Length; ++j) slots[j] = ink;
                r.sharedMaterials = slots;
                r.SetPropertyBlock(null);
            }
        }

        internal void BehindCurtain(Vector3 point, Quaternion facing)
        {
            if (!anchor) return;
            float center = point.x < 0 ? -4f : 4f;
            anchor.localPosition = new Vector3(center+Mathf.Clamp(point.x-center,-1.36f,1.36f), 1.04f, 5.57f);
            anchor.localScale = new Vector3(.98f, 1.12f, .024f);
            shape.localRotation = facing;
            Follow();
            Visible(true);
        }

        internal void PoseAt(Vector3 point, Quaternion facing)
        {
            if (!anchor) return;
            Place(point,facing);
            Follow();
        }

        private void Follow()
        {
            foreach (var pair in bones)
                if (pair.Key && pair.Value && pair.Value != shape)
                {
                    pair.Value.localRotation = pair.Key.localRotation;
                    pair.Value.localPosition = pair.Key.localPosition;
                }
        }

        // 照影与盯背使用同一块可见的镜面。走到镜背，或离镜太远，就没有可转身背对的镜中人。
        internal static bool TryMirror(Vector3 point, out Vector3 corner)
        {
            corner = new Vector3(point.x < 0 ? -6 : 6, 0, point.z < 0 ? -6 : 6);
            var delta = point - corner;
            return Vector3.Dot(-corner.normalized, delta) >= .2f && delta.sqrMagnitude <= 49f;
        }

        internal void Look(Vector3 point, Vector3 corner, Quaternion facing, bool still)
        {
            if (!anchor) return;
            if (!still || !anchor.gameObject.activeSelf)
            {
                var toward = -corner.normalized;
                var along = Vector3.Cross(Vector3.up, toward);
                float off = Mathf.Clamp(Vector3.Dot(along, point - corner) * .07f, -.16f, .16f);
                anchor.localPosition = corner + toward * .085f + along * off + Vector3.up * .65f;
                anchor.localRotation = Quaternion.LookRotation(toward);
                anchor.localScale = new Vector3(.66f, .8f, -.028f);
                Follow();
            }
            shape.localRotation = Quaternion.Inverse(anchor.localRotation) * facing;
            Visible(true);
        }

        // 床板长边沿北，枕头在 (-5,-1.55)。脚到铺面时先收膝，再向北侧身倒向枕头。
        private static float Phase(float t, float start, float end)
        {
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));
        }

        private float entryX, passAt;

        internal void Rest(float time)
        {
            if (!anchor) return;
            if (time <= 0)
            {
                // 门内外都能挂匾。只在开场量一次门框坐标，留出半边给观看者及其背包。
                var who = CharacterMainControl.Main;
                var stand = who ? anchor.parent.InverseTransformPoint(who.transform.position) : Vector3.back * 8.15f;
                entryX = stand.x < -.18f ? 1.41f : -1.41f;
                passAt = Mathf.InverseLerp(-9.54f, -2.16f, Mathf.Clamp(stand.z + 1.32f, -7.84f, -4.8f));
            }
            Visible(true);
            float walk = Phase(time, 1.35f, 5.82f), sit = Phase(time, 5.6f, 6.67f), sleep = Phase(time, 7.12f, Asleep);
            float bow = Phase(time, .76f, 1.51f) - Phase(time, 2.14f, 2.92f);
            // 过肩以后才转弯。顺曲线切向迈步，再背向床沿坐下。
            float arc = Mathf.InverseLerp(passAt, 1, walk);
            float slope = (-3.42f - entryX) * 6 * arc * (1 - arc) / (7.38f * (1 - passAt));
            float angle = Mathf.Lerp(Mathf.Atan(slope) * Mathf.Rad2Deg, 90, Phase(time, 5.07f, 5.98f));
            var at = new Vector3(Mathf.SmoothStep(entryX, -3.42f, arc), .03f, -9.54f + 7.38f * walk);
            float step = Mathf.Sin(walk * Mathf.PI * 18);
            at.y += .079f * Mathf.Abs(step);
            // 东侧屏北端 z=-2.904，床头靠柱 z=-1.22。在两者之间先抬脚、侧坐，
            // 完全进到屏内再往床尾挪，躺下的头枕点仍与衣架和枕套对齐。
            at.y = Mathf.Lerp(at.y, .57f, Phase(time, 5.48f, 6.24f));
            at.x = Mathf.Lerp(at.x, -4.76f, sit);
            at.z = Mathf.Lerp(at.z, -3.14f, Phase(time, 6.46f, 7.19f));
            at = Vector3.Lerp(at, new Vector3(-4.93f, 1.063f, -3.14f), sleep);
            anchor.localPosition = at;
            anchor.localRotation = Quaternion.Euler(20 * bow, angle, step * 4)
                * Quaternion.AngleAxis(88 * sleep, Vector3.forward);
            if (head) head.localRotation = nod * Quaternion.Euler(23 * bow + 18 * sleep, -13 * sit, 8 * sleep);
            float knee = -64 * sit * (1 - sleep);
            if (left) left.localRotation = stepL * Quaternion.Euler(step * 24 + knee, 0, 0);
            if (right) right.localRotation = stepR * Quaternion.Euler(-step * 24 + knee, 0, 0);
        }

        public void Dispose()
        {
            if (anchor) Object.Destroy(anchor.gameObject);
            foreach (var mesh in meshes) if (mesh) Object.Destroy(mesh);
            foreach (var material in materials) if (material) Object.Destroy(material);
            bones.Clear();
            meshes.Clear();
            materials.Clear();
        }
    }
}
