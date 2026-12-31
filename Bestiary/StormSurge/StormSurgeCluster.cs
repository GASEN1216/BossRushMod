// ============================================================================
// StormSurgeCluster.cs - 岚眼里的一簇岚晶：看得见、挡得住人的实物，按住敲碎（掉什么由 StormSurgeField.OnStruck 给）
// ============================================================================
// 模型 Assets/Bestiary/Bodies/deploy_storm_cluster/part_00.brcm（tools/storm_cluster_mesh.py 生成，随百兽志身体一起部署）；
//   碰撞就用这份网格（AcquireColliderFile 保留 CPU 顶点），挡人也挡子弹，不拿触发区冒充实物。
// 缺模型硬失败：不长、记一次 [ERROR]、不换别的模型。身边一团暖灰雾借岚染贴身那一套（BestiaryFxStormTaint）。
// 敲碎：交互体与碰撞当帧摘掉，晶体在 0.35 秒里矮下去再销毁。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormSurgeCluster : MonoBehaviour
    {
        internal const string ModelId = "deploy_storm_cluster";
        internal const string ModelFile = "Assets/Bestiary/Bodies/" + ModelId + "/part_00.brcm";
        internal const float StrikeSeconds = 2.5f;
        private const float SinkSeconds = 0.35f, TriggerSize = 3.2f;

        private Action<StormSurgeCluster> struck;
        private Transform body;
        private Collider solid, reach;
        private BestiaryFxClusterGlow glow;
        private StormSurgeClusterHandle handle;
        private float sinkAt = -1f;

        /// <summary>还立着（没敲碎）。</summary>
        internal bool Standing { get { return sinkAt < 0f; } }

        internal static StormSurgeCluster Create(Vector3 position, float yaw, Action<StormSurgeCluster> onStruck)
        {
            GameObject root = null;
            try
            {
                root = new GameObject("BossRush_StormCluster");
                root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                // 绑在瓦面上。跟着实际房屋换边，玩家换到底层时同屋面一起收起。
                var roof = MyriadWorld.Visit;
                MyriadHouse tile = null;
                if (roof != null)
                {
                    tile = roof.Find(MyriadDeck.Eaves, position);
                    if (tile == null || !MyriadWorld.OnRoof) { Destroy(root); return null; }
                    root.transform.SetParent(tile.Visual, true);
                }
                GameObject template = BestiaryBodyAssets.AcquireColliderFile(ModelFile);
                GameObject copy;
                try
                {
                    copy = Instantiate(template, root.transform, false);
                    copy.AddComponent<BestiaryPropLease>();
                }
                catch { BestiaryBodyAssets.Release(); throw; }
                // 单块模型：模板底下只有 part_00 一块，看得见的网格就是碰撞。
                Transform part = copy.transform.GetChild(0);
                // 万间的敌人沿路径追到最后几米仍会做胶囊扫掠，实体要进入本层的墙体掩码。
                if (tile != null) part.gameObject.layer = 6;
                MeshCollider solid = part.gameObject.AddComponent<MeshCollider>();
                solid.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;

                GameObject handle = new GameObject("Strike");
                handle.transform.SetParent(root.transform, false);
                handle.layer = LayerMask.NameToLayer("Interactable");
                BoxCollider trigger = handle.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.center = Vector3.up;
                trigger.size = new Vector3(TriggerSize, 2f, TriggerSize);

                StormSurgeCluster cluster = root.AddComponent<StormSurgeCluster>();
                cluster.struck = onStruck;
                cluster.body = copy.transform;
                cluster.solid = solid;
                cluster.reach = trigger;
                cluster.handle = handle.AddComponent<StormSurgeClusterHandle>();
                cluster.handle.Bind(cluster);
                if (tile != null && !roof.BindCrystal(tile, cluster))
                {
                    root.SetActive(false);
                    Destroy(root);
                    return null;
                }
                cluster.glow = BestiaryFxClusterGlow.Attach(root.transform);
                CharacterMainControl main = CharacterMainControl.Main;
                BestiaryFxStormTaint.Attach(root.transform, main != null ? main.transform : null);
                return cluster;
            }
            catch (Exception e)
            {
                if (root != null) Destroy(root);
                ModBehaviour.CriticalLog("bestiary-storm-cluster", BestiaryData.LogPrefix + "[ERROR] 岚晶簇长不出来（" + ModelFile + "，本趟不长）: " + e.Message);
                return null;
            }
        }

        internal void Strike()
        {
            if (!Standing) return;
            sinkAt = Time.time;
            if (solid != null) solid.enabled = false;
            if (reach != null) reach.enabled = false;
            if (handle != null) Destroy(handle);
            if (glow != null) glow.FadeOut(SinkSeconds);
            if (struck != null) struck(this);
        }

        private void Update()
        {
            if (sinkAt < 0f) return;
            float left = 1f - (Time.time - sinkAt) / SinkSeconds;
            if (left <= 0f || body == null) { Destroy(gameObject); return; }
            body.localScale = new Vector3(0.7f + 0.3f * left, left * left, 0.7f + 0.3f * left);
        }
    }

    /// <summary>岚晶簇的交互体：按住敲，读条走完碎。</summary>
    public sealed class StormSurgeClusterHandle : BossRushBuildingInteractableBase
    {
        private StormSurgeCluster cluster;

        protected override string InteractNameKey { get { return BestiaryLocalization.InteractStormCluster; } }
        protected override string LogPrefix { get { return "[Bestiary] [岚潮] "; } }
        protected override string InteractionGroupLabel { get { return "[StormCluster]"; } }
        protected override float InteractMarkerHeight { get { return 1.5f; } }
        protected override bool IsBuildingInteractable() { return cluster != null && cluster.Standing; }

        internal void Bind(StormSurgeCluster owner)
        {
            cluster = owner;
            // 读条时长是官方 InteractableBase 的私有字段，写完从公开的 InteractTime 读回核对（同 SkyIslandGatherPoint）。
            ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", StormSurgeCluster.StrikeSeconds);
            if (Mathf.Abs(InteractTime - StormSurgeCluster.StrikeSeconds) > 0.01f)
                Debug.LogWarning("[Bestiary] [岚潮] 敲晶簇的读条时长没有写进官方字段（可能已改名），会变成一按就碎");
        }

        protected override void OnInteractCompleted()
        {
            if (cluster != null) cluster.Strike();
        }
    }
}
