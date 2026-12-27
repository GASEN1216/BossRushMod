// ============================================================================
// BestiaryMapBossLoot.cs - 地图版 Boss 专属掉落的统一结算与每日上限（计划 6.11，名册与经济表 3.4）
// ============================================================================
// 唯一入口：官方 CharacterMainControl.OnDead 前缀（Patches/Combat/CharacterOnDeadPatch.cs）第一句一行 OnCharacterDead。
//   前缀在官方建尸体箱（CreateFromItem 把角色物品的槽位与背包整份搬进箱子）之前跑，所以这里改角色物品就是改尸体箱。
//   没有活着的地图版 Boss 时一次计数早返；不另订死亡事件。
// 结算（判据都在 MapBossRules，夹具 BestiaryRules 逐条钉）：
//   1. 剥掉身上的专属物（龙裔的龙头 / 龙甲 / 龙息、龙皇的整张专属表、女巫的镰刀与占位断界戟、冠军之影的星阙）：
//      地图版不走竞技场的奖励箱，身上穿的这些会被官方尸体箱整份搬走，等于每次必掉、绕过每日上限。
//   2. 今天发过或不能存进账本就只给补偿；其余按 BossRush 原表掷一件（龙裔 / 龙皇必出一件，女巫 50%，冠军之影星阙）。
//   3. 掷出来的放进尸体箱（放不进落在尸体旁）；确认交付后记当天已发，记不上则收回那件并给补偿。
//   4. 这一次没出专属物就给 3 个岚晶（落在尸体旁）；蚀日花冠掉落照旧，岚潮后另加 3 个岚晶。
//   5. 龙裔遗族：记「在地图里打倒过龙裔遗族」（龙皇进风暴区的前置）。
// 让路：女巫的额外掉落 handler 看到地图版就返回（PhantomWitchScytheBossDropHandler.TryHandlePhantomWitchDeath 一行）；
//   龙皇的竞技场掉落登记、龙裔的竞技场掉落追踪在地图版里不挂（各自生成方法里 mapSpawn == null 才走）。
// P9（钓出来的冠军之影）怎么接：生成完成后调 MarkMapVersion(boss, MapBossIds.SandstormChampion)，
//   并在冠军控制器 OnBeforeSpawnLoot 开头加一行 `if (BestiaryMapBossLoot.Owns(_boss)) { Destroy(_reward.gameObject); _reward = null; return; }`：
//   星阙由这里按每日上限给，控制器备好的那件作废。没调 MarkMapVersion 的冠军之影（竞技场、各模式）照旧必掉。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryMapBossLoot
    {
        private static readonly List<Item> strip = new List<Item>(8);
        private static bool warned;

        /// <summary>
        /// P9 入口：把这只标成地图版（冠军之影用 MapBossIds.SandstormChampion）。之后它倒下时专属掉落走统一结算与每日上限，
        /// 岚潮后正常出击里按加强表加强。返回标记（失败为 null）。
        /// </summary>
        internal static BestiaryMapBossMark MarkMapVersion(CharacterMainControl boss, string bossId)
        {
            try { return BestiaryMapBoss.Adopt(boss, bossId, false, true); }
            catch (Exception e) { WarnOnce("标记地图版失败", e); return null; }
        }

        /// <summary>这只的专属掉落归统一结算（别的掉落 handler 看到就让路）。</summary>
        internal static bool Owns(CharacterMainControl character)
        {
            return BestiaryMapBoss.Any && BestiaryMapBoss.MarkOf(character) != null;
        }

        /// <summary>官方 OnDead 前缀第一句。没有地图版 Boss 时一次计数早返；同一只只结算一次。</summary>
        internal static void OnCharacterDead(CharacterMainControl character)
        {
            if (!BestiaryMapBoss.Any || character == null) return;
            try
            {
                BestiaryMapBossMark mark = BestiaryMapBoss.MarkOf(character);
                if (mark == null || mark.Settled) return;
                mark.Settled = true;
                Settle(character, mark, StormSurgeState.AfterFlip);
            }
            catch (Exception e) { WarnOnce("地图版 Boss 结算出错", e); }
        }

        private static void Settle(CharacterMainControl character, BestiaryMapBossMark mark, bool afterFlip)
        {
            string id = mark.BossId;
            mark.Stripped = StripExclusives(character, id);
            if (mark.Child) { Remember(mark); return; }
            if (string.Equals(id, MapBossIds.DragonDescendant, StringComparison.Ordinal))
            {
                BestiaryLedger.MarkDescendantSlain();
                CoopPersonalProgressRuntimeModule.DescendantSlain(); // 联机房主：在线队友各记自己的档；单机直接返回
            }
            MapBossLootOutcome outcome = MapBossLootOutcome.None;
            bool delivered = false;
            int typeId = 0;
            if (MapBossRules.HasExclusiveTable(id))
            {
                int day = BestiaryLedger.CurrentDay();
                BestiarySaveData source = BestiaryLedger.Data;
                bool canAward = BestiaryLedger.CanAwardMapBossReward(id, day, source);
                if (canAward && MapBossRules.ExclusiveDrops(id, PhantomWitchScytheBossDropHandler.SharedExtraDropChance, UnityEngine.Random.value))
                    typeId = RollExclusive(id);
                outcome = MapBossRules.Settle(id, !canAward, typeId);
                if (outcome == MapBossLootOutcome.Exclusive) delivered = Deliver(character, typeId, id, day, source);
            }
            int crystals = MapBossRules.CrystalsFor(id, outcome, delivered, afterFlip);
            if (crystals > 0) BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, crystals, character.transform.position + Vector3.up * 0.3f);
            mark.Outcome = outcome;
            mark.ExclusiveTypeId = typeId;
            mark.Delivered = delivered;
            mark.Crystals = crystals;
            Remember(mark);
            Debug.Log(BestiaryData.LogPrefix + "MAP_BOSS_SETTLE id=" + id + " outcome=" + outcome + " item=" + typeId
                + " delivered=" + delivered + " crystals=" + crystals + " stripped=" + mark.Stripped);
        }

        // ---------------- 专属表 ----------------

        /// <summary>按 BossRush 里那张表掷一件（龙裔、龙皇与竞技场同一个抽签函数）。</summary>
        private static int RollExclusive(string id)
        {
            string ignored;
            if (id == MapBossIds.DragonDescendant) return WavesArenaRuntimeModule.RollDragonDescendantLootTypeId(UnityEngine.Random.value, out ignored);
            if (id == MapBossIds.DragonKing) return WavesArenaRuntimeModule.RollDragonKingLootTypeId(UnityEngine.Random.value, out ignored);
            if (id == MapBossIds.PhantomWitch) return PhantomWitchScytheIds.WeaponTypeId;
            if (id == MapBossIds.SandstormChampion) return BossRushItemIds.AstralStaff;
            return 0;
        }

        /// <summary>这件是不是这只 Boss 的专属物（结算前从身上剥掉）。</summary>
        internal static bool IsExclusive(string id, int typeId)
        {
            if (typeId <= 0) return false;
            if (id == MapBossIds.DragonDescendant)
                return typeId == DragonDescendantConfig.DRAGON_HELM_TYPE_ID || typeId == DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID
                    || typeId == DragonDescendantConfig.DRAGON_BREATH_TYPE_ID;
            if (id == MapBossIds.DragonKing)
                return typeId == DragonKingConfig.DRAGON_KING_LOOT_TYPE_ID || typeId == DragonKingConfig.DRAGON_KING_HELM_TYPE_ID
                    || typeId == DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID || typeId == DragonKingConfig.FEN_HUANG_HALBERD_TYPE_ID
                    || typeId == DragonKingBossGunConfig.WeaponTypeId || typeId == DragonKingConfig.REVERSE_SCALE_TYPE_ID;
            if (id == MapBossIds.PhantomWitch)
                return typeId == PhantomWitchConfig.ReservedScytheTypeId || typeId == PhantomWitchConfig.PlaceholderScytheTypeId;
            if (id == MapBossIds.SandstormChampion) return typeId == BossRushItemIds.AstralStaff;
            return false;
        }

        /// <summary>剥掉槽位与背包里的专属物（官方尸体箱建箱前）。返回剥掉几件。</summary>
        private static int StripExclusives(CharacterMainControl character, string id)
        {
            Item root = character.CharacterItem;
            if (root == null) return 0;
            strip.Clear();
            if (root.Slots != null)
                foreach (Slot slot in root.Slots)
                {
                    Item content = slot != null ? slot.Content : null;
                    if (content != null && IsExclusive(id, content.TypeID)) strip.Add(content);
                }
            if (root.Inventory != null)
                foreach (Item item in root.Inventory)
                    if (item != null && IsExclusive(id, item.TypeID)) strip.Add(item);
            int count = strip.Count;
            for (int i = 0; i < strip.Count; i++)
            {
                try { strip[i].Detach(); strip[i].DestroyTree(); }
                catch (Exception e) { WarnOnce("剥专属物出错", e); }
            }
            strip.Clear();
            return count;
        }

        /// <summary>造一件满耐久的专属物放进尸体箱（背包满了扩一格；还放不进、或这只不出尸体箱时落在尸体旁）。</summary>
        private static bool Deliver(CharacterMainControl character, int typeId, string bossId, int day, BestiarySaveData source)
        {
            Item reward = null;
            try
            {
                BossRushDynamicItemRegistry.EnsureRegistered(typeId);
                if (ItemAssetsCollection.GetPrefab(typeId) == null) return false;
                reward = ItemAssetsCollection.InstantiateSync(typeId);
                if (reward == null) return false;
                if (reward.MaxDurability > 0f) { reward.Durability = reward.MaxDurability; reward.DurabilityLoss = 0f; }
                if (typeId == DragonDescendantConfig.DRAGON_BREATH_TYPE_ID) DragonBreathWeaponConfig.ConfigureWeapon(reward);
                else if (typeId == BossRushItemIds.AstralStaff && !AstralStaffWeaponConfig.TryConfigure(reward)) return false;
                Inventory inventory = character.CharacterItem != null ? character.CharacterItem.Inventory : null;
                bool placed = false;
                if (inventory != null && character.dropBoxOnDead)
                {
                    int contentCount = inventory.Content != null ? inventory.Content.Count : 0;
                    if (contentCount + 1 > inventory.Capacity) inventory.SetCapacity(contentCount + 1);
                    // 保持原件独立，记账失败时可以按这个实例精确撤回。
                    placed = inventory.AddItem(reward) && reward.InInventory == inventory;
                }
                if (!placed) placed = reward.Drop(character.transform.position + Vector3.up * 0.2f, true, Vector3.forward, 30f) != null;
                if (!placed || !BestiaryLedger.RecordMapBossReward(bossId, day, source)) return false;
                reward = null;
                return true;
            }
            catch (Exception e)
            {
                WarnOnce("专属物放不进尸体箱", e);
                return false;
            }
            finally
            {
                if (reward != null)
                {
                    try { reward.Detach(); }
                    catch (Exception e) { WarnOnce("撤回专属物出错", e); }
                    try { reward.DestroyTree(); }
                    catch (Exception e) { WarnOnce("回收没放出去的专属物出错", e); }
                }
            }
        }

        private static void WarnOnce(string what, Exception e)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning(BestiaryData.LogPrefix + "[地图 Boss] " + what + (e != null ? "：" + e.Message : string.Empty));
        }

        internal static void ResetStaticCaches()
        {
            strip.Clear();
            warned = false;
#if BOSSRUSH_DEV
            DevSettled.Clear();
#endif
        }

        private static void Remember(BestiaryMapBossMark mark)
        {
#if BOSSRUSH_DEV
            if (DevSettled.Count >= 16) DevSettled.RemoveAt(0);
            DevSettled.Add(new DevSettlement
            {
                BossId = mark.BossId, Child = mark.Child, Outcome = mark.Outcome, TypeId = mark.ExclusiveTypeId,
                Delivered = mark.Delivered, Crystals = mark.Crystals, Stripped = mark.Stripped,
            });
#endif
        }

#if BOSSRUSH_DEV
        /// <summary>最近几次结算（F3 读数：第一次给专属、当天第二次常规加岚晶、竞技场登记里没有它）。</summary>
        internal struct DevSettlement
        {
            internal string BossId;
            internal bool Child, Delivered;
            internal MapBossLootOutcome Outcome;
            internal int TypeId, Crystals, Stripped;
        }

        internal static readonly List<DevSettlement> DevSettled = new List<DevSettlement>(16);
#endif
    }
}
