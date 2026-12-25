using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 岛上运行时摆的小件（2026-12-24）：观感包预制体里带着一个不激活的 <c>SkySurface/Kit</c>，一件一个子物体
    /// （造形 tools/sky_island_surface/kit.py，打包 ArtSource/SkyIsland/surface）。按名字克隆，网格和材质随包，不扫场景、不拿基本体拼。
    /// 件都没有碰撞体。架子和清单在 <see cref="SkyIslandSurface"/> 装配时核对过，缺件当场报错返航，这里取不到就是程序写错了名字。
    /// </summary>
    internal sealed class SkyIslandKit
    {
        internal const string Shelf = "Kit";
        /// <summary>架上该有的全部件，与 tools/sky_island_surface/kit.py 出的一致（tests/SkyIslandSurfaceGuard.py 核对）。</summary>
        internal static readonly string[] Pieces =
        {
            "pigeon", "chart_legs", "chart_board", "grass", "driftwood", "moss", "ore", "crystal", "bridge_board", "bridge_posts",
            "point_board", "point_posts", "narrow_board", "narrow_post", "memorial_post", "memorial_board", "gate_7", "gate_8", "gate_9", "homing",
            "hearth", "windlamp", "pylon", "pylon_ring", "stake", "ghost", "flow", "loot_supply", "loot_voyage", "loot_starworks"
        };
        private readonly Transform shelf;

        internal SkyIslandKit(Transform worldRoot)
        {
            shelf = worldRoot == null ? null : worldRoot.Find(SkyIslandSurface.RootName + "/" + Shelf);
            if (shelf == null) throw new InvalidOperationException("天空岛观感包里没有小件架，请重新安装 Mod");
        }

        /// <summary>装配时逐件核对：缺一件、或哪件没有网格材质，都当场报错返航。</summary>
        internal static void Check(Transform surface)
        {
            Transform shelf = surface.Find(Shelf);
            if (shelf == null || shelf.gameObject.activeSelf) throw new InvalidOperationException("天空岛观感包里没有小件架，或架子没关着");
            foreach (string name in Pieces)
            {
                Transform model = shelf.Find(name);
                MeshRenderer[] pieces = model == null ? null : model.GetComponentsInChildren<MeshRenderer>(true);
                bool whole = pieces != null && pieces.Length > 0;
                for (int i = 0; whole && i < pieces.Length; i++)
                    whole = pieces[i].sharedMaterial != null && pieces[i].GetComponent<MeshFilter>().sharedMesh != null;
                if (!whole) throw new InvalidOperationException("天空岛观感包里小件不全：" + name);
            }
        }

        /// <summary>取样板件的材质（倒影 ghost、流动的光 flow）：共享的，调用方不改不毁，颜色走属性块或顶点色。</summary>
        internal Material Paint(string name)
        {
            Transform model = shelf.Find(name);
            MeshRenderer piece = model == null ? null : model.GetComponentInChildren<MeshRenderer>(true);
            if (piece == null || piece.sharedMaterial == null) throw new InvalidOperationException("天空岛观感包里没有材质 " + name);
            return piece.sharedMaterial;
        }

        /// <summary>克隆一件挂到 <paramref name="parent"/> 下；朝向给世界角，草木和牌面都要正对镜头，不跟着宿主转。</summary>
        internal GameObject Take(string name, Transform parent, Vector3 localPosition, Quaternion worldRotation, int layer = 0)
        {
            Transform model = shelf.Find(name);
            if (model == null) throw new InvalidOperationException("天空岛观感包里没有小件 " + name);
            GameObject copy = UnityEngine.Object.Instantiate(model.gameObject, parent, false);
            copy.name = name;
            copy.transform.localPosition = localPosition;
            copy.transform.rotation = worldRotation;
            copy.layer = layer;
            foreach (Transform piece in copy.transform) piece.gameObject.layer = layer;
            return copy;
        }

        /// <summary>固定俯视镜头的水平朝向：图架、牌子按它摆。</summary>
        internal static Quaternion Facing()
        {
            Camera camera = GameCamera.Instance == null ? null : GameCamera.Instance.renderCamera;
            return camera == null ? Quaternion.identity : Quaternion.Euler(0f, camera.transform.eulerAngles.y, 0f);
        }
    }

    /// <summary>
    /// 天空岛上本来只有触发盒（外加一盏光、一块贴地光斑或一行走近才浮现的字）的交互体，补一件看得见的实体物件
    /// （owner 2026-10-17「地图上只要有交互的地方，都要有看得见的实体物件，不能是空交互」）：
    /// 信鸽、航路图架、五种采集物（青穗草丛 / 搁浅的浮木 / 云苔 / 残铜矿脉 / 风晶簇）。见闻点 `Search_*` 的木牌在
    /// <see cref="SkyIslandGates"/>，与这里同一套小件。
    ///
    /// 没有碰撞体、不在交互层，挂在交互体自己下面，随它一起建、飞走、淡出、销毁；摆在交互体正中，
    /// 所以「看到的那件东西」就是「按 F 的那一处」。占地半径登记在 `tools/sky_island_runtime_placements.py`
    /// （kind `interact_prop`），压路 / 穿模 / 互相重叠由场景净空审计与 `tests/SkyIslandPointPropsPropertyTest.py` 复核。
    /// </summary>
    internal static class SkyIslandPointProps
    {
        /// <summary>挂在交互体下面的物件根节点名（F3 与守卫按它找）。</summary>
        internal const string RootName = "PointProp";

        private static Transform NewRoot(GameObject host)
        {
            Transform existing = host.transform.Find(RootName);
            if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);
            Transform root = new GameObject(RootName).transform;
            root.SetParent(host.transform, false);
            return root;
        }

        /// <summary>按 id 散列的朝向：同一处每趟一样，相邻两处不一样。</summary>
        private static Quaternion Turn(string key)
        {
            return Quaternion.Euler(0f, SkyIslandLootTables.StableHash(key) % 360, 0f);
        }

        /// <summary>信鸽：一只蹲在地上的白鸽，背上绑着一卷信。随交互体一起飞走（<see cref="SkyIslandStoryInteractable.FlyAway"/>）。</summary>
        internal static void Pigeon(GameObject pigeon, string letterId, SkyIslandKit kit)
        {
            if (pigeon == null || kit == null) return;
            kit.Take("pigeon", NewRoot(pigeon), Vector3.zero, Turn(letterId));
        }

        /// <summary>航路图：木架上钉着一张画了航线的海图，图面朝固定俯视镜头。</summary>
        internal static void ChartStand(GameObject guide, SkyIslandKit kit)
        {
            if (guide == null || kit == null) return;
            Transform root = NewRoot(guide);
            Quaternion facing = SkyIslandKit.Facing();
            kit.Take("chart_legs", root, Vector3.zero, facing);
            // 图板像斜面桌一样搁在三条腿顶上：中心高与后仰角和 kit.py 的 CHART_AT / CHART_LEAN 同一组数，腿顶正好收在板背后。
            kit.Take("chart_board", root, Vector3.up * 1.02f, facing * Quaternion.Euler(42f, 0f, 0f));
        }

        /// <summary>采集点：按种类摆一小件实物。采走那一刻由调用方连同交互体一起摘掉（<see cref="Remove"/>）。</summary>
        internal static void Gather(GameObject node, string nodeId, SkyIslandGatherKind kind, SkyIslandKit kit)
        {
            if (node == null || kit == null) return;
            Transform root = NewRoot(node);
            switch (kind)
            {
                // 草和苔是正对镜头的叶片，不转向；木、石、晶簇按 id 转。
                case SkyIslandGatherKind.Grass: kit.Take("grass", root, Vector3.zero, Quaternion.identity); break;
                case SkyIslandGatherKind.Driftwood: kit.Take("driftwood", root, Vector3.zero, Turn(nodeId)); break;
                case SkyIslandGatherKind.Moss: kit.Take("moss", root, Vector3.zero, Quaternion.identity); break;
                case SkyIslandGatherKind.Ore: kit.Take("ore", root, Vector3.zero, Turn(nodeId)); break;
                case SkyIslandGatherKind.Crystal: kit.Take("crystal", root, Vector3.zero, Turn(nodeId)); break;
            }
        }

        /// <summary>采走了：物件当帧拿掉（光斑与光照旧淡出）。</summary>
        internal static void Remove(GameObject host)
        {
            if (host == null) return;
            Transform prop = host.transform.Find(RootName);
            if (prop != null) UnityEngine.Object.Destroy(prop.gameObject);
        }
    }
}
