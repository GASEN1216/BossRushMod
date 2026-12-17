using System;
using System.IO;
using BossRush.Utils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal static class MoonwatchEntry
    {
        internal const string BundleRelativePath = "Assets/arenas/moonwatch_entry";
        internal const string PrefabPath = "Assets/Moonwatch/Entry/MoonwatchEntry.prefab";
        private const string EntryShader = "BossRush/Moonwatch/Environment";

        internal static bool Unlocked
        {
            get
            {
                return Duckvo.Beacons.BeaconManager.GetBeaconUnlocked("Level_Farm_Main", 1)
                    && Duckvo.Beacons.BeaconManager.GetBeaconUnlocked("Level_Farm_Main", 0);
            }
        }

        internal static bool CanPlace(Scene scene)
        {
            if (!Unlocked) return false;
            foreach (var g in scene.GetRootGameObjects())
            {
                var old = g.name == "Main" ? g.transform.Find("Area_2") : g.transform.Find("Main/Area_2");
                if (old != null && old.gameObject.activeInHierarchy) return false;
            }
            return true;
        }

        internal static bool IsBundleDeployed()
        {
            return File.Exists(Path.Combine(ModBehaviour.GetModPath(), BundleRelativePath));
        }

        internal static GameObject Create(Scene scene, ModBehaviour owner, Action<RaidOfficialLighting> prepareLighting)
        {
            GameObject root = new GameObject("BossRush_MoonwatchBus");
            try
            {
                root.SetActive(false);
                SceneManager.MoveGameObjectToScene(root, scene);
                RaycastHit ground;
                // 2026-12-16 owner：原先在基地大厅 (6,-62)，会被玩家自建的建筑挡住；挪到「13」号门里的车库，车尾朝东停在升降台和考古坑之间。
                if (!Physics.Raycast(new Vector3(24f, 2.6f, -65f), Vector3.down, out ground, 3f,
                    Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask.value, QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException("基地站牌脚下未找到活动地坪");
                root.transform.SetPositionAndRotation(ground.point, Quaternion.Euler(0f, 270f, 0f));
                var lease = root.AddComponent<MoonwatchEntryBundleLease>();
                GameObject prefab = lease.Load(Path.Combine(ModBehaviour.GetModPath(), BundleRelativePath));
                GameObject model = UnityEngine.Object.Instantiate(prefab, root.transform, false);
                model.name = "Bus_Model";
                CheckShaders(model);
                foreach (var c in model.GetComponentsInChildren<MeshCollider>(true))
                    c.gameObject.layer = MoonwatchWorld.WallLayer;
                var post = model.transform.Find("Interact");
                if (post == null) throw new InvalidOperationException("站牌缺少交互挂点");
                MoonwatchBusInteractable entry = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MoonwatchBusInteractable>(
                    root.transform, "MoonwatchBusEntry", post.localPosition, x =>
                    {
                        x.Bind(owner, prepareLighting);
                        SphereCollider sensor = x.GetComponent<SphereCollider>();
                        if (sensor != null) { sensor.radius = 1.65f; sensor.isTrigger = true; }
                    });
                if (entry == null) throw new InvalidOperationException("班车交互点创建失败");
                root.SetActive(true);
                Debug.Log(MoonwatchRaidScene.LogTag + " ENTRY_READY scene=" + scene.name + " position=" + root.transform.position);
                return root;
            }
            catch
            {
                root.SetActive(false);
                Release(root);
                UnityEngine.Object.Destroy(root);
                throw;
            }
        }

        /// <summary>先停用、再卸包、再销毁：从没激活过的根节点不会收到 OnDestroy，所以显式释放。</summary>
        internal static void Release(GameObject root)
        {
            if (root == null) return;
            MoonwatchEntryBundleLease lease = root.GetComponent<MoonwatchEntryBundleLease>();
            if (lease != null) lease.Release();
        }

        /// <summary>口径同 `MoonwatchWorld.ApplyLayers`：只认环境着色器，且当前显卡能用（包里变体被 URP 剥光时 isSupported 为 false）。</summary>
        private static void CheckShaders(GameObject model)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("班车模型没有渲染器");
            foreach (Renderer renderer in renderers)
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null) throw new InvalidOperationException("班车模型缺少材质：" + renderer.name);
                    Shader shader = material.shader;
                    if (shader == null || shader.name != EntryShader)
                        throw new InvalidOperationException("班车材质使用了未登记的着色器 " + (shader == null ? "null" : shader.name) + "：" + material.name);
                    if (!shader.isSupported)
                        throw new InvalidOperationException("当前显卡不支持班车着色器 " + shader.name + "，请更新 Mod 资源包");
                }
            }
        }
    }

    internal sealed class MoonwatchEntryBundleLease : MonoBehaviour
    {
        private AssetBundle bundle;

        internal GameObject Load(string path)
        {
            if (!File.Exists(path)) throw new InvalidOperationException("缺少班车模型包 " + path);
            bundle = ResourceBundleLoader.LoadFromFile(path);
            if (bundle == null) throw new InvalidOperationException("班车模型包读不出来 " + path);
            GameObject prefab = bundle.LoadAsset<GameObject>(MoonwatchEntry.PrefabPath);
            if (prefab == null) throw new InvalidOperationException("班车模型包里没有 " + MoonwatchEntry.PrefabPath);
            return prefab;
        }

        internal void Release()
        {
            if (bundle != null) bundle.Unload(true);
            bundle = null;
        }

        private void OnDestroy() { Release(); }
    }
}
