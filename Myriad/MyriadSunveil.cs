using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossRush
{
    /// <summary>穿井光雾。随当前游戏镜头，镜头换层时仍保持相同的屏幕坐标与时间。</summary>
    internal sealed class MyriadSunveil : IDisposable
    {
        internal const string BundlePath = "Assets/arenas/myriad_sunveil";
        private static readonly int Opacity = Shader.PropertyToID("_Mask");
        private static readonly int Passage = Shader.PropertyToID("_Passage");
        private static readonly int Focus = Shader.PropertyToID("_Focus");
        private static readonly int Ratio = Shader.PropertyToID("_Ratio");
        private AssetBundle bundle;
        private Material veil;
        private Transform screen;
        private float start;
        private bool visible;

        internal MyriadSunveil() : this(BossRushPacks.AssetPath(BundlePath)) { }

        internal MyriadSunveil(string file)
        {
            try
            {
                bundle = ResourceBundleLoader.LoadFromFile(file);
                if (!bundle) throw new InvalidOperationException("Myriad sunveil bundle missing");
                var source = bundle.LoadAsset<Material>("Assets/Myriad/Sunveil.mat");
                if (!source || !source.shader || !source.shader.isSupported || source.shader.name != "BossRush/Myriad/Sunveil" ||
                    !source.GetTexture("_Flow") || !source.HasProperty(Opacity) || !source.HasProperty(Passage) || !source.HasProperty(Ratio))
                    throw new InvalidOperationException("Myriad sunveil shader or density");
                veil = new Material(source);
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                screen = go.transform;
                go.SetActive(false);
                go.name = "MyriadSunveil";
                var collider = go.GetComponent<Collider>();
                collider.enabled = false;
                Object.Destroy(collider);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = veil;
                // 透明物按排序层与顺序分组，光看队列值会漏掉 order 56–58 的抽板墨线。
                // 只遮世界物体，HUD 仍由原画布绘制。
                renderer.sortingOrder = short.MaxValue;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.allowOcclusionWhenDynamic = false;
            }
            catch { Dispose(); throw; }
        }

        internal void Show(Camera camera, float amount, float seconds)
        {
            if (amount <= 0f || !camera)
            {
                if (visible && screen) screen.gameObject.SetActive(false);
                visible = false;
                return;
            }
            if (!screen || !veil) throw new InvalidOperationException("Sunveil lost before shaft transition");
            if (!visible) start = seconds;
            if (screen.parent != camera.transform)
            {
                screen.SetParent(camera.transform, false);
                screen.localRotation = Quaternion.identity;
            }
            float near = camera.nearClipPlane + .28f;
            float h = 2f * (camera.orthographic ? camera.orthographicSize : Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) * near);
            screen.localPosition = Vector3.forward * near;
            screen.localScale = new Vector3(h * camera.aspect * 1.08f, h * 1.08f, 1f);
            veil.SetFloat(Opacity, Mathf.Clamp01(amount));
            veil.SetFloat(Passage, seconds - start);
            veil.SetFloat(Ratio, camera.aspect);
            var actor = CharacterMainControl.Main;
            var center = actor ? camera.WorldToViewportPoint(actor.transform.position + Vector3.up * .71f) : Vector3.one * .5f;
            veil.SetVector(Focus, new Vector4(center.x, center.y, 0f, 0f));
            if (!visible) screen.gameObject.SetActive(true);
            visible = true;
        }

        public void Dispose()
        {
            if (screen)
            {
                screen.gameObject.SetActive(false);
                Object.Destroy(screen.gameObject);
            }
            if (veil) Object.Destroy(veil);
            if (bundle) bundle.Unload(true);
            screen = null;
            veil = null;
            bundle = null;
            visible = false;
        }
    }
}
