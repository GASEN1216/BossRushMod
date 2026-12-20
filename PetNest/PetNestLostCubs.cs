// ============================================================================
// PetNestLostCubs.cs - 把旧版远征里没能回来的崽接回家
// ============================================================================
// 2026-12-03 起崽不会死。此前在远征里没回来的崽留在 museum.memorials，玩家在图鉴页点一下
// 就把它们接回巢里：名字、血脉、异色与颜色原样还给它，性格与天赋按孵化重新抽、等级从 1 起
// （旧记录没存这些）。巢满就先接一部分，剩下的留着。只在玩家点了才动存档，不自动迁移。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>没能回来的崽：数量与「接回家」事务。</summary>
    internal static class PetNestLostCubs
    {
        /// <summary>还有几只等着接回家（血脉已经不在的认不出来，不算）。</summary>
        internal static int Count
        {
            get
            {
                int count = 0;
                try
                {
                    List<PetNestMemorialEntry> lost = PetNestPersistenceAccess.Museum.memorials;
                    for (int i = 0; i < lost.Count; i++)
                    {
                        if (IsKnown(lost[i])) count++;
                    }
                }
                catch (Exception) { return 0; }
                return count;
            }
        }

        /// <summary>认得出血脉的才接：Boss 池里关掉的 Boss 的崽也是玩家自己的，照样接回。</summary>
        private static bool IsKnown(PetNestMemorialEntry entry)
        {
            PetNestLineageInfo lineage;
            return entry != null && !string.IsNullOrEmpty(entry.lineageKey)
                && PetNestLineageCatalog.TryGet(entry.lineageKey, out lineage);
        }

        /// <summary>
        /// 尽量多接（受巢容量限制），一次事务提交。returned = 实际接回几只；
        /// 一只都没接成时返回 false 并给原因。
        /// </summary>
        internal static bool TryBringHome(out int returned, out string failureReasonId)
        {
            returned = 0;
            failureReasonId = null;
            if (PetNestService.IsFull)
            {
                failureReasonId = "nest_full";
                return false;
            }
            try
            {
                if (!PetNestPersistenceAccess.BeginTransaction(out failureReasonId)) return false;
                PetNestNestData nest = PetNestService.Nest;
                List<PetNestMemorialEntry> lost = PetNestPersistenceAccess.Museum.memorials;
                int capacity = PetNestService.GetEffectiveNestCapacity();
                for (int i = lost.Count - 1; i >= 0 && nest.pets.Count < capacity; i--)
                {
                    PetNestPetRecord pet = Restore(lost[i]);
                    if (pet == null) continue;
                    nest.nameSerial++;
                    nest.pets.Add(pet);
                    lost.RemoveAt(i);
                    returned++;
                }
                if (returned == 0)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = "lineage_unknown";
                    return false;
                }
                if (PetNestService.Commit(out failureReasonId)) return true;
            }
            catch (Exception e)
            {
                failureReasonId = "bring_home_failed:" + e.GetType().Name;
                ModBehaviour.DevLog("[PetNest] 接崽回家失败: " + e.Message);
            }
            PetNestPersistenceAccess.AbortTransaction();
            returned = 0;
            return false;
        }

        private static PetNestPetRecord Restore(PetNestMemorialEntry entry)
        {
            if (!IsKnown(entry)) return null;
            PetNestPetRecord pet = PetNestHatchService.RollNewPet(entry.lineageKey);
            if (pet == null) return null;
            pet.shiny = entry.shiny;
            pet.chromaA = entry.chromaA;
            pet.chromaB = entry.chromaB;
            pet.careerCount = entry.careerCount;
            // 旧记录里存的是显示名：和血脉名一样就说明没起过名字，留空才能跟着语言走
            PetNestLineageInfo lineage;
            bool unnamed = string.IsNullOrEmpty(entry.displayName)
                || (PetNestLineageCatalog.TryGet(entry.lineageKey, out lineage) && lineage != null
                    && string.Equals(lineage.DisplayName, entry.displayName, StringComparison.Ordinal));
            pet.displayName = unnamed ? null : entry.displayName;
            pet.Normalize();
            return pet;
        }
    }
}
