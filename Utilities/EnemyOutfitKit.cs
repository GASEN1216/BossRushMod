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
//   - 2026-12-02 百兽化外观：对照表加背包 36–38 与毛帽 1312、头巾 1635、草帽 1636，槽名照官方 "Backpack"；
//     穿上的背包同帽子一样进尸体箱（官方只在主角死亡时过滤 DontDropOnDeadInSlot）。
// 2026-11-30 百兽志实机：官方 Slot.Plug / Unplug 本身就触发 onSlotContentChanged，装备外观建一次；原来插完再手动
// ForceInvokeSlotContentChangedEvent，同一件装备会再建一个外观代理换掉第一个。角色还在官方距离休眠里（没激活过）时，
// 第一个代理销毁时不走 OnDestroy、不退订，死亡掉箱时官方报「release的对象与调用者不一致」并打整段堆栈
// （拾荒雏鸭 7 次击杀 7 次）。所以插拔只交给官方事件，不再手动刷新。
//
// 2026-12-02 百兽志「名字说拿什么就拿什么」：固定武器使用官方武器槽。
// 备弹与防掉落在交付实例前验证，缺模型或弹药时保留原装。
// ============================================================================

using System;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    internal static class EnemyOutfitKit
    {
        /// <summary>
        /// 捏脸用的眉毛放大倍数（潮闸镇、末班编组站、望月川头目、百兽志共用）。官方眉毛部件只有眼睛宽的六成，拾荒者脸的眉缩放是 1，
        /// 在俯视镜头下几乎看不见（2026-12-24 离线拼脸核过）；1 号浓眉、2 号平板重眉本来就宽，少放一些。
        /// </summary>
        internal static float BrowScale(int brow)
        {
            return brow == 1 ? 2f : brow == 2 ? 1.15f : 2.2f;
        }

        /// <summary>
        /// 给角色的某个装备槽换上一件官方装备；typeId 为 0 时清空。失败抛 InvalidOperationException，旧件保持原样。
        /// <paramref name="noDrop"/>：只借来穿，挂官方 DestroyOnLootBox，不进尸体箱（同固定武器的口径）；
        /// 陈列、联动件（<see cref="DisplayOnly"/>）不管传什么都按这一条。
        /// </summary>
        internal static void Equip(CharacterMainControl character, string slotName, int typeId, bool noDrop = false)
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
                if (noDrop || DisplayOnly(typeId))
                {
                    Tag destroy = GameplayDataSettings.Tags.DestroyOnLootBox;
                    if (destroy == null) throw new InvalidOperationException("缺少尸体箱销毁标签");
                    piece.Tags.Add(destroy);
                }
                Item previous;
                if (!slot.Plug(piece, out previous)) throw new InvalidOperationException("岗位装备未插入 " + slotName);
                piece = null;
                if (previous != null) previous.DestroyTree();
            }
            finally { if (piece != null) piece.DestroyTree(); }
        }

        /// <summary>只替换已知主武器/近战槽。先准备实例、备弹和掉落标签，成功插入后才收走旧件。</summary>
        internal static void EquipFixedWeapon(CharacterMainControl character, string slotName, int typeId, string key,
            int ammoTypeId, bool noDrop, bool clearHitBuff)
        {
            Item body = character.CharacterItem;
            Slot slot = body != null ? SkyIslandBossForge.FindSlot(body, slotName) : null;
            if (slot == null) throw new InvalidOperationException("缺少固定武器槽 " + slotName);
            Item old = slot.Content;
            bool reuse = old != null && old.TypeID == typeId;
            Item weapon = reuse ? old : ItemAssetsCollection.InstantiateSync(typeId);
            Item held = character.CurrentHoldItemAgent != null ? character.CurrentHoldItemAgent.Item : null;
            bool committed = false;
            try
            {
                if (weapon == null || weapon.TypeID != typeId || weapon.DisplayNameRaw != key || (!reuse && !slot.CanPlug(weapon)))
                    throw new InvalidOperationException("武器不可用 " + typeId);
                if (noDrop)
                {
                    Tag destroy = GameplayDataSettings.Tags.DestroyOnLootBox;
                    if (destroy == null) throw new InvalidOperationException("缺少尸体箱销毁标签");
                    weapon.Tags.Add(destroy);
                }
                if (!reuse && old != null && old.UseDurability && old.MaxDurability > 0f && weapon.UseDurability)
                {
                    weapon.DurabilityLoss = old.DurabilityLoss;
                    weapon.Durability = weapon.MaxDurability * (old.Durability / old.MaxDurability);
                }
                if (!reuse && character.characterPreset != null) weapon.FromInfoKey = character.characterPreset.nameKey;
                ItemSetting_Gun gun = null;
                if (ammoTypeId > 0)
                {
                    gun = weapon.GetComponent<ItemSetting_Gun>();
                    if (gun == null) throw new InvalidOperationException("不是枪 " + typeId);
                    if (clearHitBuff) gun.buff = null;
                }
                if (!reuse)
                {
                    Item previous;
                    if (!slot.Plug(weapon, out previous) || character.agentHolder.ChangeHoldItem(weapon) == null)
                        throw new InvalidOperationException("无法装备固定武器 " + typeId);
                }
                Item oldReserve = null;
                if (gun != null)
                {
                    if (!reuse && old != null && character.characterPreset != null)
                        oldReserve = DisplacedReserve(body, old, gun, character.characterPreset.nameKey);
                    EnsureAmmo(body, gun, ammoTypeId, weapon.FromInfoKey);
                }
                committed = true;
                try
                {
                    if (oldReserve != null) { oldReserve.Detach(); oldReserve.DestroyTree(); }
                }
                finally { if (!reuse && old != null) old.DestroyTree(); }
            }
            finally
            {
                if (!committed && !reuse && weapon != null)
                {
                    // Plug 会在更新槽后发事件；回调抛错时也按实际所有权撤销。
                    if (slot.Content == weapon) slot.Unplug();
                    if (slot.Content == null && old != null)
                    {
                        Item displaced;
                        slot.Plug(old, out displaced);
                    }
                    if (held != (character.CurrentHoldItemAgent != null ? character.CurrentHoldItemAgent.Item : null))
                        character.agentHolder.ChangeHoldItem(held);
                    if (slot.Content != weapon) weapon.DestroyTree();
                }
            }
        }

        // 当前九种底模的普通生成条目不出子弹。官方 AddBullet 最后为原主枪生成一叠、标记 preset.nameKey。
        // 只在换枪和补弹成功后收走这份旧备弹；仍可使用、不同来源或来源有歧义的弹均保留。
        private static Item DisplacedReserve(Item body, Item displaced, ItemSetting_Gun next, string source)
        {
            ItemSetting_Gun previous = displaced.GetComponent<ItemSetting_Gun>();
            if (previous == null || body.Inventory == null || string.IsNullOrEmpty(source)) return null;
            Slot secondary = SkyIslandBossForge.FindSlot(body, "SecondaryWeapon");
            Item sidearm = secondary != null ? secondary.Content : null;
            ItemSetting_Gun other = sidearm != null ? sidearm.GetComponent<ItemSetting_Gun>() : null;
            Item candidate = null;
            foreach (Item ammo in body.Inventory)
            {
                if (ammo == null || !ammo.GetBool("IsBullet", false) || ammo.FromInfoKey != source
                    || !previous.IsValidBullet(ammo) || next.IsValidBullet(ammo) || (other != null && other.IsValidBullet(ammo))) continue;
                if (candidate != null) return null;
                candidate = ammo;
            }
            return candidate;
        }

        private static void EnsureAmmo(Item body, ItemSetting_Gun gun, int ammoTypeId, string source)
        {
            Item loaded = gun.GetCurrentLoadedBullet();
            if (loaded != null && gun.IsValidBullet(loaded)) return;
            if (body.Inventory == null) throw new InvalidOperationException("没有备弹背包");
            foreach (Item item in body.Inventory)
                if (item != null && item.GetBool("IsBullet", false) && gun.IsValidBullet(item)) return;
            Item ammo = ItemAssetsCollection.GetPrefab(ammoTypeId);
            if (ammo == null || ammo.TypeID != ammoTypeId || !gun.IsValidBullet(ammo))
                throw new InvalidOperationException("兜底弹药不匹配 " + ammoTypeId);
            SkyIslandEnemyArmory.TopUpReserve(body, gun, ammoTypeId, source);
            foreach (Item item in body.Inventory)
                if (item != null && item.TypeID == ammoTypeId && gun.IsValidBullet(item)) return;
            throw new InvalidOperationException("没有收到备弹 " + ammoTypeId);
        }

        /// <summary>
        /// 鸭舌帽 1136、圆框眼镜 1251、黑色三级甲 1367、黑猫头盔 1368 是特殊品质的陈列 / 联动件：敌人可以借来穿，
        /// 但不许成为一条稳定的掉落来路，所以 Equip 一律给它们挂尸体箱销毁标签（2026-12-24）。
        /// </summary>
        internal static bool DisplayOnly(int typeId)
        {
            return typeId == 1136 || typeId == 1251 || typeId == 1367 || typeId == 1368;
        }

        // ID / 原始名称对照本机官方 resources.assets 的 ItemAssetsCollection 核过（潮闸镇 2026-11 首次核对，末班编组站沿用）。
        // 只收普通 1–4 级件：穿在身上的就是尸体可搜到的装备，外形差异不靠额外奖励。
        internal static string OfficialKey(int typeId)
        {
            switch (typeId)
            {
                case 2: return "Item_ArmorLV3";
                case 26: return "Item_GasMask_01";
                case 27: return "Item_Goggle";
                case 32: return "Item_ArmorLV1";
                case 33: return "Item_ArmorLV2";
                case 34: return "Item_ArmorLV4";
                case 36: return "Item_BackpackLV1";
                case 37: return "Item_BackpackLV2";
                case 38: return "Item_BackpackLV3";
                case 41: return "Item_HelmatLV1";
                case 42: return "Item_HelmatLV2";
                case 43: return "Item_HelmatLV3";
                case 44: return "Item_HelmatLV4";
                case 59: return "Item_Pot";
                case 104: return "Item_Hat";
                case 138: return "Item_HeadLantern";
                case 679: return "Item_HeadsetLV1";
                case 741: return "Item_Glass";
                case 744: return "Item_SunGlass";
                case 1079: return "Item_Armor_ElecLandProtect";
                case 1136: return "Item_Helmat_PeakedCap";
                case 1139: return "Item_ArmorLV3_2";
                case 1142: return "Item_ArmorLV3_3";
                case 1143: return "Item_HelmatLV1_2";
                case 1144: return "Item_HelmatLV2_2";
                case 1145: return "Item_HelmatLV3_2";
                case 1146: return "Item_HelmatLV3_UN";
                case 1251: return "Item_FackMask_Football_Glass";
                case 1307: return "Item_ArmorLV1_Snow";
                case 1312: return "Item_HelmatLV1_Snow";
                case 1313: return "Item_HelmatLV2_Snow";
                case 1314: return "Item_HelmatLV3_Snow";
                case 1367: return "Item_ArmorLV3";
                case 1368: return "Item_HelmatLV2_Black";
                case 1635: return "Item_Helmat_Island_Headscarf";
                case 1636: return "Item_Helmat_Island_Straw";
                default: throw new InvalidOperationException("未登记的岗位装备 " + typeId);
            }
        }
    }
}
