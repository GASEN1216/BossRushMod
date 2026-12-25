using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 潮闸镇世界根的索引与装配：标记点、碰撞分层、着色器校验、地面高度与泻湖遮罩查询。
    /// 层级由作者工程 `TidegateBuilder.BuildWorldPrefab` 生成：`Visual/VIS_*`、`Collision/COL_*`、`Markers/*`、`Navigation`。
    /// </summary>
    internal sealed class TidegateWorld : IDisposable
    {
        private static readonly string[] WorldShaders = { "BossRush/Tidegate/Environment", "BossRush/Tidegate/Terrain", "BossRush/Tidegate/Water", "BossRush/Tidegate/Beam", "BossRush/Tidegate/Spill" };
        /// <summary>可玩区：逻辑网格 180 × 140 m、以原点为中心（布局 `grid` 的 W / H / OX / OZ）。边界墙与越界兜底都按它。</summary>
        internal static readonly Rect PlayArea = Rect.MinMaxRect(-90f, -70f, 90f, 70f);
        /// <summary>出了可玩区这么远才算掉出地图、拉回落脚点（边界墙挡着，正常走不到）。</summary>
        private const float OutOfBoundsMargin = 8f;
        /// <summary>补的边界墙从 y = -12 到 +6：外海最深处与高潮游泳时的身位都在里面。</summary>
        private const float BoundaryBottom = -12f, BoundaryTop = 6f;
        private const float GroundProbeAbove = 0.25f, GroundProbeBelow = 9f;
        internal readonly GameObject Root;
        internal readonly Transform PlayerSpawn;
        internal readonly Dictionary<string, Transform> Exits = new Dictionary<string, Transform>(StringComparer.Ordinal);
        internal readonly List<Transform> LootMarkers = new List<Transform>();
        internal readonly List<Transform> SpawnMarkers = new List<Transform>();
        internal readonly List<Transform> Valves = new List<Transform>();
        internal readonly List<Transform> Pois = new List<Transform>();
        internal readonly Dictionary<string, List<Vector3>> Waypoints = new Dictionary<string, List<Vector3>>(StringComparer.Ordinal);
        internal readonly Transform Lighthouse;
        internal readonly Renderer Water;
        internal readonly RaidIndoorRoofs IndoorRoofs;
        private Texture2D heightTexture;
        private Vector4 heightRect;
        private bool heightReadable;
        private float[] lagoonMask, bed;
        private int maskWidth, maskHeight;
        private readonly List<Collider> groundColliders = new List<Collider>();

        internal TidegateWorld(GameObject root)
        {
            Root = root;
            Transform markers = root.transform.Find("Markers");
            if (markers == null) throw new InvalidOperationException("潮闸镇缺少 Markers 节点");
            PlayerSpawn = markers.Find("PlayerSpawn");
            if (PlayerSpawn == null) throw new InvalidOperationException("潮闸镇缺少出生点");
            Collect(markers.Find("Exits"), delegate (Transform t)
            {
                string id = t.name.StartsWith("Exit_", StringComparison.Ordinal) ? t.name.Substring(5) : t.name;
                Exits[id] = t;
            });
            Collect(markers.Find("Loot"), LootMarkers.Add);
            Collect(markers.Find("Spawns"), SpawnMarkers.Add);
            Collect(markers.Find("POI"), Pois.Add);
            Transform interact = markers.Find("Interact");
            if (interact != null)
            {
                foreach (Transform child in interact)
                {
                    if (child.name.StartsWith("GP_valve_", StringComparison.Ordinal)) Valves.Add(child);
                    else if (child.name == "Lighthouse") Lighthouse = child;
                }
                Valves.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            }
            Collect(markers.Find("Waypoints"), delegate (Transform t)
            {
                // WP_<组>_<序号>
                string name = t.name;
                int last = name.LastIndexOf('_');
                if (!name.StartsWith("WP_", StringComparison.Ordinal) || last <= 3) return;
                string group = name.Substring(3, last - 3);
                List<Vector3> list;
                if (!Waypoints.TryGetValue(group, out list)) Waypoints[group] = list = new List<Vector3>();
                list.Add(t.position);
            });
            if (!Exits.ContainsKey("road")) throw new InvalidOperationException("潮闸镇缺少常驻撤离点（公路检查站）");
            if (LootMarkers.Count == 0 || SpawnMarkers.Count == 0) throw new InvalidOperationException("潮闸镇搜刮点或刷怪点缺失");
            SpawnMarkers.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            LootMarkers.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            Transform water = root.transform.Find("Visual/VIS_Water");
            Water = water == null ? null : water.GetComponent<Renderer>();
            BindHeightTexture();
            IndoorRoofs = new RaidIndoorRoofs(root, false);
        }

        private static void Collect(Transform group, Action<Transform> add)
        {
            if (group == null) return;
            foreach (Transform child in group) add(child);
        }

        /// <summary>
        /// 渲染器与碰撞体分层（口径同 `SkyIslandRendering.Apply`）：可见网格进地面层，`COL_Ground*` 地面层，
        /// `COL_Wall*` / `COL_Prop*` 墙层。三套自研着色器必须被当前显卡支持且带 `UniversalGBuffer`，否则直接失败——
        /// owner 定过不做着色器降级（资源不对就硬失败，部署前判包）。
        /// </summary>
        internal void ApplyLayers()
        {
            int groundLayer = FirstLayer(GameplayDataSettings.Layers.groundLayerMask.value);
            int wallLayer = FirstLayer(GameplayDataSettings.Layers.wallLayerMask.value);
            if (groundLayer < 0 || wallLayer < 0) throw new InvalidOperationException("游戏碰撞层未就绪");
            var checkedShaders = new HashSet<Shader>();
            foreach (Renderer renderer in Root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer || renderer is LineRenderer) continue;
                renderer.gameObject.layer = groundLayer;
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null) throw new InvalidOperationException("模型缺少材质：" + renderer.name);
                    Shader shader = material.shader;
                    if (shader == null || !checkedShaders.Add(shader)) continue;
                    if (Array.IndexOf(WorldShaders, shader.name) < 0)
                        throw new InvalidOperationException("潮闸镇材质使用了未登记的着色器 " + shader.name + "：" + material.name);
                    if (!shader.isSupported)
                        throw new InvalidOperationException("当前显卡不支持潮闸镇着色器 " + shader.name + "，请更新 Mod 资源包");
                }
            }
            TidegateBuildingCollision.RestoreMissingParts(Root.transform);
            groundColliders.Clear();
            int walls = 0;
            foreach (Collider collider in Root.GetComponentsInChildren<Collider>(true))
            {
                string name = collider.name;
                if (name.StartsWith("COL_Ground", StringComparison.Ordinal))
                {
                    collider.gameObject.layer = groundLayer;
                    if (collider.enabled && !collider.isTrigger && LocallyActive(collider.gameObject.transform))
                        groundColliders.Add(collider);
                }
                else if (name.StartsWith("COL_Wall", StringComparison.Ordinal) || name.StartsWith("COL_Prop", StringComparison.Ordinal))
                { collider.gameObject.layer = wallLayer; walls++; }
            }
            if (groundColliders.Count == 0 || walls == 0) throw new InvalidOperationException("潮闸镇地面或墙体碰撞体缺失");
            AddBoundary(wallLayer);
            Physics.SyncTransforms();
            int halfCover = RaidHalfCover.Register(Root.transform.Find("Collision"), wallLayer, TryGroundAt, IsHalfCover);
            Debug.Log(TidegateRaidScene.LogTag + " LAYERS_READY ground=" + groundColliders.Count + " walls=" + walls + " halfCover=" + halfCover + " shaders=" + checkedShaders.Count);
        }

        // 照模型拟合的碰撞是一块块小凸体：半人高、顶上又没压着东西的，出包时名字里带 Low（tools/build_tidegate_solids.py）。
        private static bool IsHalfCover(Collider collider)
        {
            if (collider.name.IndexOf("_Fit_", StringComparison.Ordinal) >= 0) return collider.name.StartsWith("COL_Prop_Fit_Low_", StringComparison.Ordinal);
            return !(collider is MeshCollider);
        }

        private bool LocallyActive(Transform node)
        {
            // 预装配时根可能整体停用，停用的子树仍不能作为地面。
            for (; node != Root.transform; node = node.parent)
                if (!node.gameObject.activeSelf) return false;
            return true;
        }

        /// <summary>
        /// 沿可玩区四边补一圈墙层碰撞（CR-2026-11-05-019）：导出数据里海侧那堵边界墙顶面只有 0.307 m，比高潮水位 0.45 m 还低，
        /// 官方游泳把脚底压在水面下约 0.5 m（`CharacterMainControl.UpdateSwim`），高潮时可能当台阶跨出去、游进外海。
        /// 运行时补，不重打场景包；墙在原边界墙外侧贴着放，不改可走区域。
        /// </summary>
        private void AddBoundary(int wallLayer)
        {
            Transform collision = Root.transform.Find("Collision");
            Transform parent = collision != null ? collision : Root.transform;
            if (parent.Find("COL_Wall_Boundary") != null) return;
            var holder = new GameObject("COL_Wall_Boundary");
            holder.transform.SetParent(parent, false);
            holder.layer = wallLayer;
            float height = BoundaryTop - BoundaryBottom, centerY = (BoundaryTop + BoundaryBottom) * 0.5f;
            Rect a = PlayArea;
            AddWall(holder, "North", new Vector3(a.center.x, centerY, a.yMax + 0.5f), new Vector3(a.width + 2f, height, 1f), wallLayer);
            AddWall(holder, "South", new Vector3(a.center.x, centerY, a.yMin - 0.5f), new Vector3(a.width + 2f, height, 1f), wallLayer);
            AddWall(holder, "East", new Vector3(a.xMax + 0.5f, centerY, a.center.y), new Vector3(1f, height, a.height + 2f), wallLayer);
            AddWall(holder, "West", new Vector3(a.xMin - 0.5f, centerY, a.center.y), new Vector3(1f, height, a.height + 2f), wallLayer);
        }

        private static void AddWall(GameObject holder, string side, Vector3 center, Vector3 size, int layer)
        {
            var wall = new GameObject("COL_Wall_Boundary" + side);
            wall.layer = layer;
            wall.transform.SetParent(holder.transform, false);
            wall.transform.position = center;
            wall.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>这一点是不是已经掉出了地图（可玩区外再 8 m）。</summary>
        internal static bool OutsidePlayArea(Vector3 position)
        {
            return position.x < PlayArea.xMin - OutOfBoundsMargin || position.x > PlayArea.xMax + OutOfBoundsMargin
                || position.z < PlayArea.yMin - OutOfBoundsMargin || position.z > PlayArea.yMax + OutOfBoundsMargin;
        }

        internal void VerifyGround()
        {
            VerifyGround(PlayerSpawn);
            foreach (Transform exit in Exits.Values) VerifyGround(exit);
        }

        private void VerifyGround(Transform marker)
        {
            float y;
            if (!TryGroundAt(marker.position, out y)) throw new InvalidOperationException("点位脚下未命中自建地面：" + marker.name);
        }

        /// <summary>按脚点高度探测本图地面，允许一步的高差，并保留桥面下的水床。</summary>
        internal bool TryGroundAt(Vector3 position, out float y)
        {
            y = position.y;
            float distance = float.PositiveInfinity;
            var ray = new Ray(position + Vector3.up * GroundProbeAbove, Vector3.down);
            foreach (Collider collider in groundColliders)
            {
                RaycastHit hit;
                if (collider == null || !collider.Raycast(ray, out hit, GroundProbeAbove + GroundProbeBelow) || hit.normal.y <= 0f) continue;
                float next = Mathf.Abs(hit.point.y - position.y);
                if (next > distance || (next == distance && hit.point.y >= y)) continue;
                distance = next;
                y = hit.point.y;
            }
            return distance < float.PositiveInfinity;
        }

        /// <summary>
        /// 水面着色器用的高度图（R 地面高、G 泻湖遮罩），由构建器写成可读的 RGHalf 资产。读得到就用它判「这一点归泻湖还是外海」；
        /// 读不到时按外海算（泻湖里的点会被当成外海水位，只影响泻湖放水前那几分钟的判定）。
        /// </summary>
        private void BindHeightTexture()
        {
            if (Water == null || Water.sharedMaterial == null) return;
            Material material = Water.sharedMaterial;
            heightTexture = material.HasProperty("_HeightTex") ? material.GetTexture("_HeightTex") as Texture2D : null;
            heightRect = material.HasProperty("_HeightRect") ? material.GetVector("_HeightRect") : Vector4.zero;
            heightReadable = heightTexture != null && heightTexture.isReadable && heightRect.z > 0f && heightRect.w > 0f;
            if (heightReadable)
            {
                // 一次批量取回；空间水体细分与每帧的水域判定都用这份遮罩，不反复跨 Unity 的原生取样入口。
                maskWidth = heightTexture.width; maskHeight = heightTexture.height;
                Color[] pixels = heightTexture.GetPixels();
                lagoonMask = new float[pixels.Length];
                bed = new float[pixels.Length];
                for (int i = 0; i < pixels.Length; i++) { lagoonMask[i] = pixels[i].g; bed[i] = pixels[i].r; }
            }
            if (!heightReadable) Debug.LogWarning(TidegateRaidScene.LogTag + " 水面高度图不可读，泻湖判定按外海处理");
        }

        /// <summary>这一点是否属于泻湖（大闸内侧）。</summary>
        internal bool InLagoon(Vector3 position)
        {
            if (!heightReadable) return false;
            float u = (position.x - heightRect.x) / heightRect.z, v = (position.z - heightRect.y) / heightRect.w;
            if (u < 0f || v < 0f || u > 1f || v > 1f) return false;
            return TidegateWaterRegions.Sample(lagoonMask, maskWidth, maskHeight, u, v) > 0.5f;
        }

        /// <summary>这一点的地形高（水底、泥滩、街面；不含栈桥和建筑）。读不到高度图或出了图按深海算。</summary>
        internal float BedAt(Vector3 position)
        {
            if (!heightReadable) return BoundaryBottom;
            float u = (position.x - heightRect.x) / heightRect.z, v = (position.z - heightRect.y) / heightRect.w;
            return u < 0f || v < 0f || u > 1f || v > 1f ? BoundaryBottom : TidegateWaterRegions.Sample(bed, maskWidth, maskHeight, u, v);
        }

        /// <summary>按真实遮罩生成互不重叠的海 / 湖水域；读不到遮罩时保留整片外海兜底。</summary>
        internal List<TidegateWaterRegion> CreateWaterRegions(out int samples)
        {
            if (heightReadable)
                return TidegateWaterRegions.Build(lagoonMask, maskWidth, maskHeight, heightRect.x, heightRect.y, heightRect.z, heightRect.w, out samples);
            samples = 0;
            return new List<TidegateWaterRegion> { new TidegateWaterRegion(-170f, -170f, 170f, 150f, false) };
        }

        /// <summary>离这一点最近的地标与水平距离；没有地标时返回 null。HUD 地名的到访半径与滞回在会话里判。</summary>
        internal Transform NearestPoi(Vector3 position, out float distance)
        {
            Transform best = null;
            float bestSqr = float.MaxValue;
            foreach (Transform poi in Pois)
            {
                Vector3 offset = poi.position - position;
                offset.y = 0f;
                float d = offset.sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = poi; }
            }
            distance = best == null ? float.MaxValue : Mathf.Sqrt(bestSqr);
            return best;
        }

        private static int FirstLayer(int mask)
        {
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) return i;
            return -1;
        }

        public void Dispose()
        {
            IndoorRoofs.Dispose();
            groundColliders.Clear();
            heightTexture = null;
            lagoonMask = bed = null;
            heightReadable = false;
        }
    }

}
