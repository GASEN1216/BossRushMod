using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 官方出发地图（MapSelectionView）末尾的一张 Mod 图（owner 2026-12-18）：
    /// 进列表就显示、先锁着；玩家在那张图里找到传送路牌钉上记号才开放；每趟按 <see cref="Fee"/> 收入场费。
    /// </summary>
    internal sealed class ModMapTravelDestination
    {
        /// <summary>场景 ID，同时是险境档位的 mapId（官方确认区的险境命令条照常挂上）。</summary>
        internal string Id;
        /// <summary>这张图在哪个创意工坊资源包里（拆分版里包没生效就不列这条；PackEntryGateGuard 要求每条都写）。</summary>
        internal string Pack;
        internal string NameCN, NameEN;
        /// <summary>每趟入场费。走官方 Cost：先扣账户余额，不够再扣身上现金。</summary>
        internal long Fee;
        /// <summary>Assets/preview 下的条目预览图。</summary>
        internal string Preview;
        /// <summary>出击场景里的世界根节点名。</summary>
        internal string WorldRoot;
        /// <summary>路牌立在哪个场景节点旁边：按顺序试，第一个四周落得下、走得到的。都不行就立在出生点旁。
        /// 望月川先试内陆的门机、配电（摆渡钟在河边，旁边的导航面铺进了洪峰河床）。</summary>
        internal string[] Anchors;
        /// <summary>这张图里路牌不能立的地方（可空）。末班编组站：列车行车包络外再留 1.5 米，免得车厢擦着路牌开过去。</summary>
        internal Func<Vector3, bool> Forbidden;

        internal string Name { get { return L10n.T(NameCN, NameEN); } }
    }

    internal static class ModMapTravelCatalog
    {
        // 入场费按图的档位（百兽志 tier：末班编组站 2，潮闸镇、望月川 3，天空岛 5）× 1000。
        // 原路线（剪票、竹筏、大巴、船）照旧免费；快速出发省的是跑腿，收一笔不痛不痒、又不至于白给的钱。
        // 列表顺序是 owner 2026-12-18 定的：潮闸镇、末班编组站、天空岛、望月川。
        // 路牌锚点（owner 2026-12-18：「不要遮挡其他建筑物，要放在符合逻辑的地方」，隔离副本逐个截图挑的）：
        // 立在镇上的空场、车站站台、集市广场、游客中心前坪这类本来就该有指路牌的地方，不堵门口、不站路中间、不压撤离圈。
        // 潮闸镇广场 → 公路检查站 → 码头；末班东台露天坪 → 西台 → 修理棚；天空岛风铃集；望月川游客中心大巴前坪 → 配电 → 摆渡。
        internal static readonly ModMapTravelDestination[] All =
        {
            new ModMapTravelDestination
            {
                Id = TidegateRaidScene.SceneId, Pack = BossRushPackIds.Tidegate, NameCN = "潮闸镇", NameEN = "Tidegate", Fee = 3000L,
                Preview = "tidegate-preview.png", WorldRoot = TidegateRaidScene.WorldRootName,
                Anchors = new[] { "Markers/POI/POI_广场", "Markers/POI/POI_公路检查站", "Markers/POI/POI_码头" }
            },
            new ModMapTravelDestination
            {
                Id = LastShiftRaidScene.SceneId, Pack = BossRushPackIds.LastShift, NameCN = "末班编组站", NameEN = "Last Shift Yard", Fee = 2000L,
                Preview = "lastshift-preview.png", WorldRoot = LastShiftRaidScene.WorldRootName,
                Anchors = new[] { "Markers/POI/POI_poi_platformE", "Markers/POI/POI_poi_platformW", "Markers/POI/POI_poi_repair" },
                Forbidden = NearLastShiftTrack
            },
            new ModMapTravelDestination
            {
                Id = SkyIslandSceneReferenceBridge.SceneId, Pack = BossRushPackIds.SkyIsland, NameCN = "天空岛", NameEN = "Sky Islands", Fee = 5000L,
                Preview = "skyisland-preview.png", WorldRoot = "SkyIslandWorld",
                Anchors = new[] { "POI_B", "POI_C", "POI_D" }
            },
            new ModMapTravelDestination
            {
                Id = MoonwatchRaidScene.SceneId, Pack = BossRushPackIds.Moonwatch, NameCN = "望月川", NameEN = "Moonwatch Vale", Fee = 3000L,
                Preview = "moonwatch-preview.png", WorldRoot = MoonwatchRaidScene.WorldRootName,
                Anchors = new[] { "Markers/Exits/bus", "Markers/Interact/power", "Markers/Exits/ferry" }
            },
            new ModMapTravelDestination
            {
                Id = MyriadRaidScene.SceneId, Pack = BossRushPackIds.Myriad, NameCN = "万间", NameEN = "The Myriad", Fee = 3000L,
                Preview = "myriad-preview.png", WorldRoot = MyriadRaidScene.World,
                // 檐门跟屋子移动，由房间装配后交给 BindSignpost。
                Anchors = new[] { "TravelAnchor" }
            },
        };

        // 场景坐标 z 与时刻表原型 z 反号（同 LastShiftTrains）；两条股道各自的包络左右再放 1.5 米。
        private static bool NearLastShiftTrack(Vector3 p)
        {
            foreach (char line in new[] { 'W', 'E' })
                for (int side = -1; side <= 1; side++)
                    if (LastShiftTimetable.InEnvelope(p.x + side * 1.5, -p.z, line)) return true;
            return false;
        }

        internal static ModMapTravelDestination Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Id, id, StringComparison.Ordinal)) return All[i];
            return null;
        }

        /// <summary>这一版里有没有这张图（望月川受 <see cref="MoonwatchRaidScene.Enabled"/> 开关；拆分版里所在包没生效就没有）。</summary>
        internal static bool Offered(ModMapTravelDestination d)
        {
            if (d == null || !BossRushPacks.IsOn(d.Pack)) return false;
            if (string.Equals(d.Id, MoonwatchRaidScene.SceneId, StringComparison.Ordinal)) return MoonwatchRaidScene.Enabled;
            if (string.Equals(d.Id, MyriadRaidScene.SceneId, StringComparison.Ordinal)) return MyriadRaidScene.Enabled;
            return true;
        }
    }
}
