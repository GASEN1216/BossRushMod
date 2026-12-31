using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadSession
    {
        // TrueShadow.OnEnable 为每个图标私建 SpriteMesh，OnDestroy 只释放渲染器。
        // 两次切场都从旧 HUD 记下原持有者，不从返程后的无名网格反推来源。
        private sealed class HudIconShadows
        {
            private struct Owner
            {
                internal Transform Icon;
                internal Component Shadow;
            }

            private readonly Dictionary<Mesh, Owner> icons = new Dictionary<Mesh, Owner>(9);
            private FieldInfo spriteMesh;
            private string scene;

            private static bool IsPrivateMesh(Mesh mesh)
            {
                return mesh && mesh.GetInstanceID() < 0 && mesh.hideFlags == HideFlags.None &&
                    string.IsNullOrEmpty(mesh.name) && mesh.isReadable;
            }

            private void Record(Transform icon)
            {
                if (!icon || icon.gameObject.hideFlags != HideFlags.None) return;
                foreach (var holder in icon.GetComponents<Component>())
                {
                    if (!holder || holder.hideFlags != HideFlags.None) continue;
                    var type = holder.GetType();
                    if (type.FullName != "LeTai.TrueShadow.TrueShadow" ||
                        type.Assembly.GetName().Name != "LeTai.TrueShadow") continue;
                    if (spriteMesh == null)
                    {
                        spriteMesh = type.GetField("<SpriteMesh>k__BackingField",
                            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                        if (spriteMesh == null || spriteMesh.FieldType != typeof(Mesh))
                        {
                            spriteMesh = null;
                            return;
                        }
                    }
                    if (spriteMesh.DeclaringType != type) continue;
                    var mesh = spriteMesh.GetValue(holder) as Mesh;
                    if (IsPrivateMesh(mesh) && !icons.ContainsKey(mesh))
                        icons.Add(mesh, new Owner { Icon = icon, Shadow = holder });
                }
            }

            // 同时检查未启用的图标。只读原字段和 sharedMesh，不调用会创建副本的 mesh getter。
            private void Exclude(Mesh mesh)
            {
                if (mesh) icons.Remove(mesh);
            }

            private void ExcludeShared()
            {
                if (icons.Count == 0) return;
                foreach (var holder in Resources.FindObjectsOfTypeAll(spriteMesh.DeclaringType))
                {
                    if (!holder) continue;
                    var mesh = spriteMesh.GetValue(holder) as Mesh;
                    if (mesh && icons.TryGetValue(mesh, out var owner) && holder != owner.Shadow) icons.Remove(mesh);
                }
                foreach (var filter in Resources.FindObjectsOfTypeAll<MeshFilter>())
                    if (filter) Exclude(filter.sharedMesh);
                foreach (var skin in Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>())
                    if (skin) Exclude(skin.sharedMesh);
                foreach (var collider in Resources.FindObjectsOfTypeAll<MeshCollider>())
                    if (collider) Exclude(collider.sharedMesh);
                Mesh[] buffer = null;
                foreach (var particles in Resources.FindObjectsOfTypeAll<ParticleSystemRenderer>())
                {
                    if (!particles || particles.renderMode != ParticleSystemRenderMode.Mesh || particles.meshCount == 0) continue;
                    if (buffer == null || buffer.Length < particles.meshCount) buffer = new Mesh[particles.meshCount];
                    int count = particles.GetMeshes(buffer);
                    for (int i = 0; i < count; ++i) Exclude(buffer[i]);
                }
            }

            internal void Capture(bool raid)
            {
                try
                {
                    var level = LevelManager.Instance;
                    if (!level) return;
                    var origin = level.gameObject.scene;
                    if (raid ? !MyriadRaidScene.IsScene(origin) : !SceneRuntimeGate.IsBaseHubSceneName(origin.name)) return;
                    var hud = level.transform.Find("HUDCanvas");
                    if (!hud) return;
                    scene = origin.name;
                    for (int n = 3; n <= 8; ++n) Record(hud.Find("ItemShortCut/Button_" + n + "/ItemDisplay/Icon"));
                    Record(hud.Find("WeaponButtons/WeaponButton_1/DisplayParent/Icon"));
                    Record(hud.Find("WeaponButtons/WeaponButton_2/DisplayParent/Icon"));
                    Record(hud.Find("WeaponButtons/WeaponButton_Melee/DisplayParent/Icon"));
                    ExcludeShared();
                }
                catch (Exception ex)
                {
                    icons.Clear();
                    Debug.LogWarning("[Myriad] HUD shadow capture skipped " + ex.Message);
                }
            }

            internal void Release()
            {
                try
                {
                    int captured = icons.Count, released = 0;
                    ExcludeShared();
                    foreach (var entry in icons)
                    {
                        var mesh = entry.Key;
                        var owner = entry.Value;
                        // Unity 对象已销毁后，仅核对保留在托管实例上的原字段，不调用组件方法。
                        if (owner.Icon || owner.Shadow || !IsPrivateMesh(mesh) ||
                            !ReferenceEquals(spriteMesh.GetValue(owner.Shadow), mesh) ||
                            mesh.vertexCount != 4 || mesh.subMeshCount != 1 || mesh.GetIndexCount(0) != 6 ||
                            mesh.GetTopology(0) != MeshTopology.Triangles) continue;
                        UnityEngine.Object.Destroy(mesh);
                        released++;
                    }
                    Debug.Log("[Myriad] HUD_SHADOWS scene=" + scene + " captured=" + captured + " released=" + released);
                }
                catch (Exception ex) { Debug.LogWarning("[Myriad] HUD shadow release skipped " + ex.Message); }
                finally { icons.Clear(); }
            }
        }

        private readonly HudIconShadows hudShadows = new HudIconShadows();

        private void BeginHudShadows()
        {
            hudShadows.Capture(false);
            cameraBlur.Capture(false);
            LevelManager.OnAfterLevelInitialized += RaidHudReady;
        }

        private void RaidHudReady()
        {
            if (!MyriadRaidScene.IsActiveScene) return;
            LevelManager.OnAfterLevelInitialized -= RaidHudReady;
            hudShadows.Release();
            cameraBlur.Release();
            hudShadows.Capture(true);
            cameraBlur.Capture(true);
        }

        private void EndHudShadows()
        {
            LevelManager.OnAfterLevelInitialized -= RaidHudReady;
            hudShadows.Release();
            cameraBlur.Release();
        }
    }
}
