// ============================================================================
// EnemyOutfitKit.cs - Mod 刷出的敌人换穿官方装备的唯一入口
// ============================================================================
// 潮闸镇（TidegateEnemyIdentity）、末班编组站（LastShiftEnemyIdentity）和百兽志（BestiaryActors）都在官方异步创建完成后
// 给敌人换帽子、护甲、面罩。2026-11-29 之前前两处各抄一份同样的 Equip 与官方名称表，百兽志再来就是第三份，
// 所以把这一段原样提到这里（AGENTS.md §4.9：跨模块才提到 Utilities）。行为逐字不变：
//   - 只认登记过的官方件（TypeID → 官方 DisplayNameRaw 对照本机 ItemAssetsCollection 核过）；未登记或名字对不上就抛错，
//     调用方 catch 后保留官方原装备。
//   - Plug 成功才销毁旧件；失败时新件当场销毁，不会塞进背包变成额外掉落。
//   - 穿上的件按 65% 耐久，尸体里搜到的就是这件。
//   - typeId == 0 表示清空这个槽（去掉随机面罩 / 耳机）。
// 2026-11-30 百兽志实机：官方 Slot.Plug / Unplug 本身就触发 onSlotContentChanged，装备外观建一次；原来插完再手动
// ForceInvokeSlotContentChangedEvent，同一件装备会再建一个外观代理换掉第一个。角色还在官方距离休眠里（没激活过）时，
// 第一个代理销毁时不走 OnDestroy、不退订，死亡掉箱时官方报「release的对象与调用者不一致」并打整段堆栈
// （拾荒雏鸭 7 次击杀 7 次）。所以插拔只交给官方事件，不再手动刷新。
// ============================================================================

using System;
using ItemStatsSystem;
using ItemStatsSystem.Items;

namespace BossRush
{
    internal static class EnemyOutfitKit
    {
        /// <summary>给角色的某个装备槽换上一件官方装备；typeId 为 0 时清空。失败抛 InvalidOperationException，旧件保持原样。</summary>
        internal static void Equip(CharacterMainControl character, string slotName, int typeId)
        {
            Slot slot = SkyIslandBossForge.FindSlot(character.CharacterItem, slotName);
            if (slot == null) throw new InvalidOperationException("缺少装备槽 " + slotName);
            if (typeId == 0)
            {
                Item previous = slot.Content;
                if (previous != null) { previous.Detach(); previous.DestroyTree(); }
                return;
            }
            Item prefab = ItemAssetsCollection.GetPrefab(typeId);
            if (prefab == null || prefab.DisplayNameRaw != OfficialKey(typeId))
                throw new InvalidOperationException("官方岗位装备不可用 " + typeId);
            Item piece = null;
            try
            {
                piece = ItemAssetsCollection.InstantiateSync(typeId);
                if (piece == null || !slot.CanPlug(piece)) throw new InvalidOperationException("岗位装备不适配 " + slotName);
                if (piece.UseDurability) piece.Durability = piece.MaxDurability * .65f;
                Item previous;
                if (!slot.Plug(piece, out previous)) throw new InvalidOperationException("岗位装备未插入 " + slotName);
                piece = null;
                if (previous != null) previous.DestroyTree();
            }
            finally { if (piece != null) piece.DestroyTree(); }
        }

        // ID / 原始名称对照本机官方 resources.assets 的 ItemAssetsCollection 核过（潮闸镇 2026-11 首次核对，末班编组站沿用）。
        // 只收普通 1–4 级件：穿在身上的就是尸体可搜到的装备，外形差异不靠额外奖励。
        private static string OfficialKey(int typeId)
        {
            switch (typeId)
            {
                case 2: return "Item_ArmorLV3";
                case 26: return "Item_GasMask_01";
                case 27: return "Item_Goggle";
                case 32: return "Item_ArmorLV1";
                case 33: return "Item_ArmorLV2";
                case 34: return "Item_ArmorLV4";
                case 42: return "Item_HelmatLV2";
                case 43: return "Item_HelmatLV3";
                case 44: return "Item_HelmatLV4";
                case 59: return "Item_Pot";
                case 104: return "Item_Hat";
                case 138: return "Item_HeadLantern";
                case 679: return "Item_HeadsetLV1";
                case 741: return "Item_Glass";
                case 744: return "Item_SunGlass";
                case 1142: return "Item_ArmorLV3_3";
                case 1143: return "Item_HelmatLV1_2";
                case 1144: return "Item_HelmatLV2_2";
                case 1145: return "Item_HelmatLV3_2";
                case 1146: return "Item_HelmatLV3_UN";
                default: throw new InvalidOperationException("未登记的岗位装备 " + typeId);
            }
        }
    }
}
