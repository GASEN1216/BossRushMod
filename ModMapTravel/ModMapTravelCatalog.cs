using System;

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

        internal string Name { get { return L10n.T(NameCN, NameEN); } }
    }

    internal static class ModMapTravelCatalog
    {
        // 入场费按图的档位（百兽志 tier：末班编组站 2，潮闸镇、望月川 3，天空岛 5）× 1000。
        // 原路线（剪票、竹筏、大巴、船）照旧免费；快速出发省的是跑腿，收一笔不痛不痒、又不至于白给的钱。
        internal static readonly ModMapTravelDestination[] All =
        {
            new ModMapTravelDestination
            {
                Id = LastShiftRaidScene.SceneId, NameCN = "末班编组站", NameEN = "Last Shift Yard", Fee = 2000L,
                Preview = "lastshift-preview.png", WorldRoot = LastShiftRaidScene.WorldRootName,
                Anchors = new[] { "Markers/POI/POI_poi_platformW", "Markers/POI/POI_poi_switchThroat", "Markers/POI/POI_poi_repair" }
            },
            new ModMapTravelDestination
            {
                Id = TidegateRaidScene.SceneId, NameCN = "潮闸镇", NameEN = "Tidegate", Fee = 3000L,
                Preview = "tidegate-preview.png", WorldRoot = TidegateRaidScene.WorldRootName,
                Anchors = new[] { "Markers/POI/POI_第三水厂", "Markers/Interact/GP_valve_1", "Markers/POI/POI_储蓄所" }
            },
            new ModMapTravelDestination
            {
                Id = MoonwatchRaidScene.SceneId, NameCN = "望月川", NameEN = "Moonwatch Valley", Fee = 3000L,
                Preview = "moonwatch-preview.png", WorldRoot = MoonwatchRaidScene.WorldRootName,
                Anchors = new[] { "Markers/POI/gantry", "Markers/Interact/power", "Markers/Interact/ferry_bell" }
            },
            new ModMapTravelDestination
            {
                Id = SkyIslandSceneReferenceBridge.SceneId, NameCN = "天空岛", NameEN = "Sky Islands", Fee = 5000L,
                Preview = "skyisland-preview.png", WorldRoot = "SkyIslandWorld",
                Anchors = new[] { "POI_B", "POI_C", "POI_D" }
            },
        };

        internal static ModMapTravelDestination Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Id, id, StringComparison.Ordinal)) return All[i];
            return null;
        }

        /// <summary>这一版里有没有这张图（望月川受 <see cref="MoonwatchRaidScene.Enabled"/> 开关）。</summary>
        internal static bool Offered(ModMapTravelDestination d)
        {
            if (d == null) return false;
            if (string.Equals(d.Id, MoonwatchRaidScene.SceneId, StringComparison.Ordinal)) return MoonwatchRaidScene.Enabled;
            return true;
        }
    }
}
