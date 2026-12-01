// ============================================================================
// BestiaryDrops.cs - 百兽志掉落落地（判据在 BestiaryDropRules，本文件只把结果造成物品丢到地上）
// ============================================================================
// 接线：Bestiary/BestiaryEcology.cs 的 OnMemberDead 一行调用 OnMemberDown（成员自己的官方 OnDeadEvent，不另订死亡事件）。
//   其它来路（小动物、官方杂兵、风痕、兽潮奖励、巢穴主）由各自的包调 Grant(context, position)。
// 落地方式照 Integration/BackMountain/BackMountainSeedDrops.cs：ItemAssetsCollection.InstantiateSync + Item.Drop，堆叠件一次造一叠。
// 跟尸体箱的关系：官方在 OnDeadEvent 之前已经建好尸体箱（CharacterMainControl.OnDead），材料丢在尸体位置旁的地上；
//   名册 3.2「跟箱子一起掉」要放进箱子，得在 BeforeCharacterSpawnLootOnDead 里塞进角色库存，那是成员订阅的事（交付说明列出）。
// 第一次打倒：按 BestiaryItemFacts.HasKilled 判，必须在 P1 记击杀之前调（OnMemberDead 早于全局死亡转发，满足）。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryDrops
    {
        private static readonly List<BestiaryDrop> Buffer = new List<BestiaryDrop>(8);
        private static readonly Func<float> UnityRoll = delegate { return UnityEngine.Random.value; };

        /// <summary>
        /// 百兽志成员倒下（BestiaryEcology.OnMemberDead 调）。分裂、召唤、蛋里孵出来的由调用方挡掉（BestiaryEcology.IsBrood）；
        /// 爆头由调用方按机制库的同一条判据给（BestiaryEcology.IsHeadshotKill：主角亲手、非效果伤害、暴击），掉落与爆头计数口径一致。
        /// </summary>
        internal static void OnMemberDown(BestiaryFamily family, Vector3 at, bool headshot, bool storm, BestiaryMember member)
        {
            if (family == null) return;
            try
            {
                BestiaryDropContext c = ContextFor(family.Id, (int)family.Slot, headshot, storm);
                Grant(c, at, family.Id, member);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryItems.LogPrefix + "掉落失败 " + family.Id + ": " + e.Message);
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

        /// <summary>掷一次并把结果丢在 at 处；返回丢下的件数（一叠算一件）。</summary>
        internal static int Grant(BestiaryDropContext c, Vector3 at, string familyId = null, BestiaryMember member = null)
        {
            Buffer.Clear();
            BestiaryDropRules.Roll(c, UnityRoll, Buffer);
            int dropped = 0;
#if BOSSRUSH_DEV
            if (!ReferenceEquals(member, null))
            {
                member.DevExpectedDropStacks = 0;
                foreach (BestiaryDrop entry in Buffer)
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
            for (int i = 0; i < Buffer.Count; i++)
            {
                int typeId = Buffer[i].TypeId;
                int n = DropStack(typeId, Buffer[i].Count, at);
                dropped += n;
#if BOSSRUSH_DEV
                if (!ReferenceEquals(member, null)) member.DevDroppedStacks = dropped;
#endif
                if (n <= 0) continue;
                if (familyId != null)
                {
                    if (seen == null) seen = new List<int>(Buffer.Count);
                    seen.Add(typeId);
                }
                if (typeId == BestiaryItemIds.StormCrystal) crystal = true;
                if (typeId >= BestiaryItemIds.BlueprintFirst && typeId < BestiaryItemIds.BannerFirst) blueprints++;
            }
            Buffer.Clear();
            if (seen != null) BestiaryLedger.RecordSeenDrops(familyId, seen);
            for (int i = 0; i < blueprints; i++) BestiaryAbilityFx.BlueprintWisp(at);
            // 岚晶落地的光（PC2，特效库 BestiaryAbilityFx.StormCrystalGlow）：一次掉落演一次，不按叠数重复。
            if (crystal) BestiaryAbilityFx.StormCrystalGlow(at);
            return dropped;
        }

        /// <summary>造一叠（超过堆叠上限就分几叠）丢到地上。没注册上的 TypeID 不丢。</summary>
        internal static int DropStack(int typeId, int count, Vector3 at)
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
                    if (item.Drop(at + Vector3.up * 0.1f, true, UnityEngine.Random.insideUnitSphere.normalized, UnityEngine.Random.Range(30f, 60f)) == null)
                        throw new InvalidOperationException("掉落物没有可拾取对象");
                    item = null;
                    dropped++;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(BestiaryItems.LogPrefix + "丢出物品失败 " + typeId + ": " + e.Message);
                    if (item != null)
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
