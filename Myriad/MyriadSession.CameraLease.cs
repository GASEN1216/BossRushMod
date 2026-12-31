using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed partial class MyriadSession
    {
        private readonly CameraBlurLease cameraBlur = new CameraBlurLease();

        // 原版主镜头的 TranslucentImageSource 私建 blurredScreen。OnDestroy
        // 只 Release 显存，旧的 RenderTexture 对象仍留在 Unity 的原生对象表。
        private sealed class CameraBlurLease
        {
            private Camera camera;
            private Component owner;
            private FieldInfo field;
            private RenderTexture screen;
            private string scene;

            private static bool IsCameraScreen(RenderTexture value)
            {
                // CreateNewBlurredScreen 使用 new RenderTexture，临时池的 TempBuffer 不符合此签名。
                return value && value.GetInstanceID() < 0 && value.hideFlags == HideFlags.None &&
                    value.name == "Main Camera Translucent Image Source" &&
                    value.depth == 0 && value.antiAliasing == 1 && !value.useMipMap;
            }

            private bool OtherSource()
            {
                foreach (var candidate in Resources.FindObjectsOfTypeAll(field.DeclaringType))
                    if (candidate && !ReferenceEquals(candidate, owner) &&
                        (field.GetValue(candidate) as RenderTexture) == screen) return true;
                return false;
            }

            private bool StillUsed()
            {
                if (OtherSource() || RenderTexture.active == screen) return true;
                foreach (var other in Resources.FindObjectsOfTypeAll<Camera>())
                    if (other && other.targetTexture == screen) return true;
                foreach (var image in Resources.FindObjectsOfTypeAll<RawImage>())
                    if (image && image.texture == screen) return true;

                // 包括未激活的 UI 和共享材质。只在旧场景已卸载、已有明确候选时检查。
                var keys = new List<int>(16);
                foreach (var material in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (!material || !material.shader) continue;
                    keys.Clear();
                    material.GetTexturePropertyNameIDs(keys);
                    foreach (int key in keys)
                        if (material.GetTexture(key) == screen) return true;
                }
                return false;
            }

            internal void Capture(bool raid)
            {
                try
                {
                    var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
                    if (!cam || cam.name != "Main Camera") return;
                    var origin = cam.gameObject.scene;
                    if (raid ? !MyriadRaidScene.IsScene(origin) : !SceneRuntimeGate.IsBaseHubSceneName(origin.name)) return;
                    foreach (var component in cam.GetComponents<Component>())
                    {
                        if (!component) continue;
                        var type = component.GetType();
                        if (type.FullName != "LeTai.Asset.TranslucentImage.TranslucentImageSource" ||
                            type.Assembly.GetName().Name != "LeTai.TranslucentImage") continue;
                        var member = type.GetField("blurredScreen", BindingFlags.DeclaredOnly |
                            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        if (member == null || member.FieldType != typeof(RenderTexture)) return;
                        var value = member.GetValue(component) as RenderTexture;
                        if (!IsCameraScreen(value)) return;
                        camera = cam;
                        scene = origin.name;
                        owner = component;
                        field = member;
                        screen = value;
                        if (OtherSource()) Clear();
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Clear();
                    Debug.LogWarning("[Myriad] camera blur capture skipped " + ex.Message);
                }
            }

            internal void Release()
            {
                try
                {
                    if (!screen) return;
                    // 不触碰现役相机、换过所有者的贴图、仍有图形资源或仍在使用的目标。
                    bool retired = !camera && !owner && IsCameraScreen(screen) &&
                        ReferenceEquals(field.GetValue(owner), screen) && !screen.IsCreated() && !StillUsed();
                    Debug.Log("[Myriad] CAMERA_BLUR scene=" + scene + " id=" + screen.GetInstanceID() + " retired=" + retired);
                    if (retired) UnityEngine.Object.Destroy(screen);
                }
                catch (Exception ex) { Debug.LogWarning("[Myriad] camera blur release skipped " + ex.Message); }
                finally { Clear(); }
            }

            private void Clear()
            {
                screen = null;
                owner = null;
                camera = null;
                field = null;
                scene = null;
            }
        }
    }
}