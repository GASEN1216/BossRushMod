// ============================================================================
// BestiaryDrops.cs - 百兽志掉落实物交付（判据在 BestiaryDropRules）
// ============================================================================
// 接线：CharacterOnDeadPatch 先转给本趟 BestiaryRaid，按死亡顺序决定箱子配额，再一次掷掉落。
// 有箱就把本次战利品加进角色库存，由官方 CreateFromItem 搬入箱内；超额在尸体位置落地。
// 其它来路（小动物、官方杂兵、兽潮奖励）走 Grant；分裂、召唤、蛋里孵出的不结算成员掉落。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryDrops
    {
        private static readonly Func<float> UnityRoll = delegate { return UnityEngine.Random.value; };

        internal static void OnCharacterDead(CharacterMainControl character, DamageInfo info)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || module.Raid == null) return;
            try { module.Raid.SettleMemberLoot(character, info); }
            catch (Exception e) { ModBehaviour.DevLog(BestiaryItems.LogPrefix + "死亡结算失败：" + e.Message); }
        }

        internal static void OnMemberDown(BestiaryFamily family, CharacterMainControl character, DamageInfo info, BestiaryMember member)
        {
            bool headshot = BestiaryEcology.IsHeadshotKill(info, CharacterMainControl.Main);
            BestiaryDropContext context = ContextFor(family.Id, (int)family.Slot, headshot, member.Storm);
            if (info.fromCharacter != null)
            {
                Vector3 facing = character.CurrentAimDirection, to = info.fromCharacter.transform.position - character.transform.position;
                context.FavoredGear = 1 << StormBossRules.GearSlotOf(StormBossRules.SiteOf(facing.x, facing.z, to.x, to.z));   // 只有岚化巢穴主用得上
            }
            Vector3 at = character.transform.position;
            Inventory inventory = character.dropBoxOnDead && character.CharacterItem != null ? character.CharacterItem.Inventory : null;
            Grant(context, at, family.Id, member, inventory);
            PetNestBeasts.RollEgg(BestiaryRuntimeModule.Current.Host, family, at);
            // 角色手持的敌人版弹弓不会进箱，独立的概率奖励照常落地。
            if (BestiaryDropRules.DropsSlingshot(family.Id, UnityRoll()) && DropStack(BestiarySlingshot.TypeId, 1, at) > 0)
            {
                DropOfficial(BestiaryDropRules.WoodArrowTypeId, BestiaryDropRules.SlingshotArrows, at);
                BestiaryLedger.RecordSeenDrops(family.Id, new List<int> { BestiarySlingshot.TypeId });
            }
        }

        /// <summary>
        /// 按家族 id 与槽位填好掉落上下文（蓝图事实、第一次打倒、岚潮都从 BestiaryItemFacts 读）。storm 是这只成员的 BestiaryMember.Storm
        /// （P6：调用方给，不再按 id 后缀猜）：岚染变种按 StormVariant 掉；岚化巢穴主走 StormLair，「第一次打倒」看 &lt;家族&gt;_storm
        /// （BestiaryLedgerRules.FirstKillKey，和统计记账同一个键）。
        /// </summary>
        internal static BestiaryDropContext ContextFor(string familyId, int slot, bool headshot, bool storm = false)
        {
            BestiaryDropContext c = new BestiaryDropContext();
            string killKey = familyId != null ? BestiaryLedgerRules.FirstKillKey(familyId, storm) : null;
            c.Source = BestiaryDropRules.SourceOf(slot, killKey);
            c.Biome = BestiaryDropRules.BiomeOfFamily(familyId);
            // 斥候无人机全图共用一种（all_ 前缀没有群系）：本地稀有材料按这一趟所在的群系掉（P8，BestiaryRedMoon.DropBiome）。
            if (c.Biome < 0 && c.Source == BestiaryDropSource.ScoutDrone) c.Biome = BestiaryRedMoon.DropBiome;
            c.StormVariant = storm && c.Source != BestiaryDropSource.StormLair;
            c.AfterFlip = BestiaryItemFacts.AfterFlip;
            c.Headshot = headshot;
            c.FirstKill = !BestiaryItemFacts.HasKilled(killKey);
            c.FirstStormLairKill = c.Source == BestiaryDropSource.StormLair && c.FirstKill;
            if (c.Biome >= 0)
            {
                c.LairBlueprintRecorded = BestiaryItemFacts.IsBlueprintRecorded(BestiaryItemIds.Blueprint(c.Biome, false));
                c.StormBlueprintRecorded = BestiaryItemFacts.IsBlueprintRecorded(BestiaryItemIds.Blueprint(c.Biome, true));
            }
            return c;
        }

        /// <summary>小动物倒下（小动物所在的包调这一行）：生肉 1 块，金色的另掉金毛团 1 个（名册 2.6）。返回丢下的件数。</summary>
        internal static int OnCritterDown(Vector3 at, bool golden)
        {
            BestiaryDropContext c = new BestiaryDropContext();
            c.Source = BestiaryDropSource.Critter;
            c.Biome = -1;
            c.Golden = golden;
            return Grant(c, at);
        }

        /// <summary>掷一次，交付原本的结果。返回实际交付的堆数。</summary>
        internal static int Grant(BestiaryDropContext c, Vector3 at, string familyId = null, BestiaryMember member = null, Inventory inventory = null)
        {
            var drops = new List<BestiaryDrop>(8);
            BestiaryDropRules.Roll(c, UnityRoll, drops);
            BestiaryDropRules.Add(drops, BestiaryDropRules.FinishGear(c, UnityRoll()), 1);
            int dropped = 0;
#if BOSSRUSH_DEV
            if (!ReferenceEquals(member, null))
            {
                member.DevExpectedDropStacks = 0;
                foreach (BestiaryDrop entry in drops)
                {
                    int max = Math.Max(1, BestiaryItemCatalog.MaxStackOf(entry.TypeId));
                    member.DevExpectedDropStacks += (entry.Count + max - 1) / max;
                }
                member.DevDropRolled = true;
            }
#endif
            bool crystal = false;
            int blueprints = 0;
            List<int> seen = null;
            for (int i = 0; i < drops.Count; i++)
            {
                int typeId = drops[i].TypeId;
                int n = DropStack(typeId, drops[i].Count, at, inventory);
                dropped += n;
#if BOSSRUSH_DEV
                if (!ReferenceEquals(member, null)) member.DevDroppedStacks = dropped;
#endif
                if (n <= 0) continue;
                if (familyId != null)
                {
                    if (seen == null) seen = new List<int>(drops.Count);
                    seen.Add(typeId);
                }
                if (typeId == BestiaryItemIds.StormCrystal) crystal = true;
                if (typeId >= BestiaryItemIds.BlueprintFirst && typeId < BestiaryItemIds.BannerFirst) blueprints++;
            }
            if (seen != null) BestiaryLedger.RecordSeenDrops(familyId, seen);
            for (int i = 0; i < blueprints; i++) BestiaryAbilityFx.BlueprintWisp(at);
            // 岚晶落地的光（PC2，特效库 BestiaryAbilityFx.StormCrystalGlow）：一次掉落演一次，不按叠数重复。
            if (crystal) BestiaryAbilityFx.StormCrystalGlow(at);
            return dropped;
        }

        /// <summary>官方物品造一叠丢到地上（弹弓附带的木矢）。失败只写日志。</summary>
        private static void DropOfficial(int typeId, int count, Vector3 at)
        {
            Item item = null;
            try
            {
                item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null) return;
                item.StackCount = Math.Max(1, Math.Min(count, item.MaxStackCount));
                if (item.Drop(at + Vector3.up * 0.1f, true, UnityEngine.Random.insideUnitSphere.normalized, UnityEngine.Random.Range(30f, 60f)) == null)
                    throw new InvalidOperationException("掉落物没有可拾取对象");
                item = null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryItems.LogPrefix + "丢出官方物品失败 " + typeId + ": " + e.Message);
                if (item != null)
                {
                    try { item.DestroyTree(); }
                    catch (Exception)
                    {
                        // 造出来却没丢出去的那件销毁失败：留给官方随场景回收
                    }
                }
            }
        }

        /// <summary>按堆叠上限交付到尸体库存或地上。没注册上的 TypeID 不丢。</summary>
        internal static int DropStack(int typeId, int count, Vector3 at, Inventory inventory = null)
        {
            int dropped = 0;
            int max = Math.Max(1, BestiaryItemCatalog.MaxStackOf(typeId));
            while (count > 0)
            {
                int n = Math.Min(count, max);
                count -= n;
                Item item = null;
                try
                {
                    if (!BossRushDynamicItemRegistry.EnsureRegistered(typeId)) return dropped;
                    item = ItemAssetsCollection.InstantiateSync(typeId);
                    if (item == null) return dropped;
                    if (n > 1) item.StackCount = n;
                    if (inventory != null)
                    {
                        // 额外奖励可能继承克隆源的销毁标签。只摘新建的这一叠，敌人手持武器的标签仍由换装管理。
                        var deny = GameplayDataSettings.Tags.DestroyOnLootBox;
                        if (deny != null && item.Tags.Contains(deny)) item.Tags.Remove(deny);
                        if (InteractableLootboxInventoryHelper.TryAddExtraItem(inventory, item, keepUnownedOnFailure: true))
                        {
                            item = null;
                            dropped++;
                            continue;
                        }
                    }
                    // 官方拒收或容量通知异常且尚未入袋：只把这一叠原件交到地上，既不重掷也不再造物品。
                    if (item == null || item.ParentObject != null)
                        throw new InvalidOperationException("无法核对尸体库存拒收后的物品归属");
                    if (item.Drop(at + Vector3.up * 0.1f, true, UnityEngine.Random.insideUnitSphere.normalized, UnityEngine.Random.Range(30f, 60f)) == null)
                        throw new InvalidOperationException("掉落物没有可拾取对象");
                    // 落在地上的材料记进本趟失物账的地上环，拾荒家族翻尸体时会叼走（2026-12-09；自身不抛）。
                    BestiaryLostItems.NoteDropped(item);
                    item = null;
                    dropped++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning(BestiaryItems.LogPrefix + "交付掉落失败 " + typeId + " × " + n + "：" + e.Message);
                    if (item != null && item.ParentObject == null)
                    {
                        try { item.DestroyTree(); }
                        catch (Exception)
                        {
                            // 造出来却没丢出去的那件销毁失败：留给官方随场景回收
                        }
                    }
                    return dropped;
                }
            }
            return dropped;
        }
    }
}
