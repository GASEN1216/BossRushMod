// ============================================================================
// DonorItems.cs - 捐赠物品登记：献给谁、为什么，以及物品说明末尾那行暗红标签
// ============================================================================
// 做法照泰拉瑞亚灾厄 Mod 的 Dedicated content：
//   - 物品说明最后一行是暗红色的「— 捐赠物品 —」/「- Donor Item -」标签；
//   - 献给谁、为什么写在游戏内百科与在线 Wiki 的「捐赠物品」专页，不写金额；
//   - 捐赠物品和普通内容一样走正常获取途径，数值、外观、来路由作者定，不做专属、不锁付费。
//
// 新增一件：在 Entries 里加一行，再同步 WikiContent/{zh,en}/system__donor_items.md 与在线 Wiki 同名页
// （tests/DonorItemsGuard.py 交叉核对三处的物品与献给对象）。
// 标签色不用灾厄的 #8B0000：它压在鸭科夫深灰的说明框上几乎看不清，这里提亮成朱砂暗红。
// ============================================================================

namespace BossRush
{
    /// <summary>一件捐赠物品的登记信息。</summary>
    internal struct DonorItemEntry
    {
        public int TypeId;
        /// <summary>献给的人（捐赠者自己同意公开的称呼）。</summary>
        public string Donor;
        public string ReasonCN;
        public string ReasonEN;

        public DonorItemEntry(int typeId, string donor, string reasonCN, string reasonEN)
        {
            TypeId = typeId;
            Donor = donor;
            ReasonCN = reasonCN;
            ReasonEN = reasonEN;
        }
    }

    /// <summary>捐赠物品登记表与说明标签。</summary>
    internal static class DonorItems
    {
        /// <summary>标签色：朱砂暗红。</summary>
        internal const string TagColor = "#B84A3E";
        internal const string TagCN = "— 捐赠物品 —";
        internal const string TagEN = "- Donor Item -";

        internal static readonly DonorItemEntry[] Entries =
        {
            new DonorItemEntry(BossRushItemIds.ZhurongFlamethrower, "卢敖",
                "捐赠者提出的武器构想：一把吃两种能量弹、腰射与瞄准两种喷法的喷火器。",
                "A weapon idea from the donor: a flamethrower that takes both energy cells and sprays two ways, from the hip and aimed."),
            new DonorItemEntry(BossRushItemIds.DeagleSpinModule, "卢敖",
                "捐赠者提出的配件构想：弹匣只装一发的沙漠之鹰，换弹时枪在掌心转一圈。",
                "An attachment idea from the donor: a Desert Eagle that holds a single round and reloads by spinning once round the palm."),
        };

        /// <summary>这件物品是不是捐赠物品。</summary>
        internal static bool IsDonorItem(int typeId)
        {
            for (int i = 0; i < Entries.Length; i++)
            {
                if (Entries[i].TypeId == typeId) return true;
            }
            return false;
        }

        /// <summary>给说明正文追加暗红标签行（中文）。</summary>
        internal static string WithTagCN(string description)
        {
            return description + "\n<color=" + TagColor + ">" + TagCN + "</color>";
        }

        /// <summary>给说明正文追加暗红标签行（英文）。</summary>
        internal static string WithTagEN(string description)
        {
            return description + "\n<color=" + TagColor + ">" + TagEN + "</color>";
        }
    }
}
