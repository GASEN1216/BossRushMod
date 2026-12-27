// ============================================================================
// BestiaryItemFacts.cs - 物品包读写本存档百兽志事实的接口（存档本体在 P1 的 BestiaryLedger）
// ============================================================================
// 物品包要的事实都在 BestiarySaveData（键 BossRush_Bestiary_v1）：
//   SeenMaterials（见过的材料 / 生肉，解锁普通配方）、RecordedBlueprints（录入的蓝图，解锁装备与岚染版配方）、FirstKills（第一次打倒，蓝图必掉）。
// 世界阶段在 StormSurgeSaveData（键 BossRush_StormSurge_v1），只读，并且只经 StormSurgeState 的开图快照读（P6）。
// 读走 BestiaryLedger 的只读缓存（别原地改），写一律走 BestiaryLedger 的写入口（复制 → 改 → Store → 请求落盘）；
//   这里不持有任何状态。读不动、写屏障或坏档时 Available 为 false：配方不进表、蓝图登记不上（玩家看到「这会儿登记不上」），
//   掉落按「翻转前、不是第一次打倒」算。
// 不写官方存档键 Crafting/UnlockedFormulaIDs（计划 6.4）。
// ============================================================================

namespace BossRush
{
    internal static class BestiaryItemFacts
    {
        /// <summary>本槽的百兽志统计读得到、也写得回（没有写屏障、没坏）。</summary>
        internal static bool Available
        {
            get { return BestiaryLedger.Data != null && !BestiaryLedger.HasWriteBarrier && !BestiaryLedger.IsStoreFaulted; }
        }

        /// <summary>这一趟按岚潮后算没有：读开图快照（StormSurgeState 是世界阶段的唯一读点；击杀那一趟只有演出，下一趟起生效）。</summary>
        internal static bool AfterFlip { get { return StormSurgeState.AfterFlip; } }

        internal static bool IsSeen(int typeId)
        {
            BestiarySaveData d = BestiaryLedger.Data;
            return d != null && d.SeenMaterials.Contains(typeId);
        }

        /// <summary>记「见过」；新记上返回 true（调用方据此刷新配方表）。写不回时什么都不记。</summary>
        internal static bool MarkSeen(int typeId)
        {
            return BestiaryLedger.MarkMaterialSeen(typeId);
        }

        internal static bool IsBlueprintRecorded(int blueprintTypeId)
        {
            BestiarySaveData d = BestiaryLedger.Data;
            return d != null && d.RecordedBlueprints.Contains(blueprintTypeId);
        }

        /// <summary>录入蓝图并写回本槽；已录入返回 true；写不回返回 false（蓝图不收走）。</summary>
        internal static bool TryRecordBlueprint(int blueprintTypeId)
        {
            if (IsBlueprintRecorded(blueprintTypeId)) return true;
            return BestiaryLedger.MarkBlueprintRecorded(blueprintTypeId);
        }

        /// <summary>
        /// 本槽打倒过这个家族没有（岚化巢穴主的 id 带 _storm，与本体各记各的；与 BestiaryLedgerRules.FirstKillKey 同一写法）。
        /// 联机房主另算上「这个房间里队友打倒过、没进房主账」的（CoopBestiaryKills.TeamDowned）：掉落是全队共享的，第一次打倒只掉一回。
        /// </summary>
        internal static bool HasKilled(string familyId)
        {
            BestiarySaveData d = BestiaryLedger.Data;
            return d != null && !string.IsNullOrEmpty(familyId) && (d.FirstKills.Contains(familyId) || CoopBestiaryKills.TeamDowned(familyId));
        }
    }
}
