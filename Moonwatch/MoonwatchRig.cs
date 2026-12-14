using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    // FBX 与实景的原点、行程不一致。只用骨骼求沿路径的进度，位置、碰撞与导航仍由作者场景负责。
    internal sealed class MoonwatchRig : IDisposable
    {
        private readonly GameObject rig;
        private readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        private readonly Dictionary<AnimationClip, Dictionary<string, Stroke>> cache =
            new Dictionary<AnimationClip, Dictionary<string, Stroke>>();
        private AnimationClip sampled;
        private float sampledAt;
        private struct Stroke { internal Vector3 Origin, Axis; internal Quaternion Start; internal float Angle; }

        internal MoonwatchRig(GameObject source, Transform root)
        {
            rig = Object.Instantiate(source, root, false);
            rig.SetActive(false);
            foreach (var bone in rig.GetComponentsInChildren<Transform>(true)) bones[bone.name] = bone;
            foreach (var animator in rig.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        }

        internal void Sample(AnimationClip clip, float progress)
        {
            if (sampled == clip && sampledAt == progress) return;
            clip.SampleAnimation(rig, clip.length * Mathf.Clamp01(progress));
            sampled = clip;
            sampledAt = progress;
        }

        internal Transform Bone(string name)
        {
            Transform bone;
            return bones.TryGetValue(name, out bone) ? bone : null;
        }

        internal float Travel(AnimationClip clip, string bone, float fraction)
        {
            var node = Bone(bone);
            if (!node) return Mathf.Clamp01(fraction);
            fraction = Mathf.Clamp01(fraction);
            Dictionary<string, Stroke> recorded;
            if (!cache.TryGetValue(clip, out recorded))
                cache.Add(clip, recorded = new Dictionary<string, Stroke>());
            Stroke stroke;
            if (!recorded.TryGetValue(bone, out stroke))
            {
                Sample(clip, 0);
                stroke.Origin = node.position;
                stroke.Start = node.rotation;
                Sample(clip, 1);
                Vector3 d = node.position - stroke.Origin;
                stroke.Axis = d.sqrMagnitude > .00001f ? d / d.sqrMagnitude : Vector3.zero;
                stroke.Angle = Quaternion.Angle(node.rotation, stroke.Start);
                recorded.Add(bone, stroke);
            }
            Sample(clip, fraction);
            if (fraction == 0 || fraction == 1) return fraction;
            if (stroke.Axis != Vector3.zero)
                return Mathf.Clamp01(Vector3.Dot(node.position - stroke.Origin, stroke.Axis));
            if (stroke.Angle > .1f)
                return Mathf.Clamp01(Quaternion.Angle(node.rotation, stroke.Start) / stroke.Angle);
            return Mathf.Clamp01(fraction);
        }

        public void Dispose()
        {
            if (rig) Object.Destroy(rig);
            bones.Clear();
            cache.Clear();
        }
    }

    // 短时随手道具，结束时连同自己的 URP 材质一起回收。不会生成第二套场景实物。
    internal sealed class MoonwatchProp : MonoBehaviour
    {
        private AnimationClip clip;
        private Vector3 target;
        private bool rope;
        private Transform loop, anchor;
        private Vector3 axis;
        private float reach;
        private readonly List<Texture2D> colors = new List<Texture2D>();
        private float duration, age;
        private readonly List<Material> materials = new List<Material>();

        internal void Play(AnimationClip motion, Vector3 end, float seconds, bool stretch)
        {
            clip = motion;
            target = end;
            duration = seconds;
            rope = stretch;
            if (rope && motion.name != "spin")
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "lasso_loop") loop = t;
                    if (t.name == "lasso_root") anchor = t;
                }
                // 投掷、提起和回拽的 FBX 伸长轴不同。只在挂上时量一次完全伸直的姿态。
                if (anchor && loop)
                {
                    for (int i = 0; i <= 8; ++i)
                    {
                        motion.SampleAnimation(gameObject, motion.length * i / 8);
                        Vector3 delta = loop.position - anchor.position;
                        if (delta.sqrMagnitude <= reach * reach) continue;
                        axis = transform.InverseTransformVector(delta).normalized;
                        reach = delta.magnitude;
                    }
                    motion.SampleAnimation(gameObject, 0);
                }
            }
            foreach (var animator in GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            var template = CollectibleShowcaseModels.MaterialTemplate();
            if (!template || !template.shader || !template.shader.isSupported) { Destroy(gameObject); return; }
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is SkinnedMeshRenderer) ((SkinnedMeshRenderer)renderer).updateWhenOffscreen = true;
                var source = renderer.sharedMaterials;
                for (int i = 0; i < source.Length; i++)
                {
                    var old = source[i];
                    if (!old) continue;
                    var material = new Material(template);
                    // FBX 材质使用纯色，不能继承官方奖杯贴图。
                    Texture texture = old.mainTexture;
                    if (!texture)
                    {
                        // SodaLit 部分变体没有可写颜色属性，直接采样 FBX 提供的纯色。
                        var swatch = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                        swatch.SetPixel(0, 0, old.color);
                        swatch.Apply(false, true);
                        colors.Add(swatch);
                        texture = swatch;
                    }
                    material.mainTexture = texture;
                    if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
                    if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                    if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
                    if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
                    materials.Add(material);
                    source[i] = material;
                }
                renderer.sharedMaterials = source;
            }
        }

        private void LateUpdate()
        {
            if (!clip || age >= duration) { Destroy(gameObject); return; }
            clip.SampleAnimation(gameObject, age % clip.length);
            if (rope && anchor && loop && reach > .1f)
            {
                Vector3 direction = target - transform.position;
                if (direction.sqrMagnitude > .01f)
                {
                    float scale = direction.magnitude / reach;
                    Vector3 stretch = Vector3.one;
                    if (Mathf.Abs(axis.y) > .7f) stretch.y = scale;
                    else if (Mathf.Abs(axis.x) > .7f) stretch.x = scale;
                    else stretch.z = scale;
                    transform.localScale = stretch;
                    Vector3 source = transform.TransformVector(axis);
                    transform.rotation = Quaternion.FromToRotation(source, direction) * transform.rotation;
                }
            }
            age += Time.deltaTime;
        }

        private void OnDisable()
        {
            if (clip) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            foreach (var item in materials) if (item) Destroy(item);
            materials.Clear();
            foreach (var item in colors) if (item) Destroy(item);
            colors.Clear();
        }
    }
}
