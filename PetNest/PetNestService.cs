// ============================================================================
// PetNestService.cs - 遗种巢领域服务（实施计划 步骤 3）
// ============================================================================
// 职责：巢 CRUD / 出战席位 / 遗魂账本。是所有玩法层写巢状态的唯一入口。
//
// 纪律：
//   - 所有写操作走「深拷贝候选包 -> Store 入队 -> 成功后交换内存」，禁止
//     玩法层直接碰 PetNestPersistence；
//   - 单席契约：出战席位至多一个 petId，设置新席位自动清旧席位；
//   - 远征锁定：state==OnExpedition 的崽不可出战、不可移除（结算才解锁）；
//   - 容量：超容不入巢，返回 false 由调用方给提示（不静默丢弃玩家的蛋）；
//   - 全程 no-throw；异常时返回失败而不是抛给玩法层。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>遗种巢领域服务。无实例，状态在 PetNestPersistence 的 store 里。</summary>
    internal static class PetNestService
    {
        /// <summary>房主裁决的宠物战功只提交给本机拥有的同一只崽；不接受远端覆盖巢/背包记录。</summary>
        internal static bool ApplyCoopOutcome(string petId, int experience, bool downed, string place, string killer)
        {
            if (!BossRushCoop.IsClient || experience < 0 || experience > PetNestTuning.PetExpCompanionKillRunCap) return false;
            string error;
            if (!BeginCandidate(out error)) return false;
            try
            {
                PetNestPetRecord pet = TryGetPet(petId);
                if (pet == null) { PetNestPersistenceAccess.AbortTransaction(); return false; }
                PetNestProgressionService.AddExp(pet, experience);
                if (downed && pet.state != (int)PetNestPetState.Downed)
                {
                    PetNestDownedHandler.AppendScar(pet, place, killer);
                    pet.state = (int)PetNestPetState.Downed;
                }
                return StageCommit();
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNestCoop] 主人结算失败: " + e.Message);
                return false;
            }
        }

        #region 巢访问

        /// <summary>当前巢数据（首次访问触发加载）。永不为 null。</summary>
        internal static PetNestNestData Nest
        {
            get
            {
                try
                {
                    PetNestNestData data = PetNestPersistence.Nest.Current;
                    return data ?? PetNestCodec.CreateDefaultNest();
                }
                catch (Exception)
                {
                    return PetNestCodec.CreateDefaultNest();
                }
            }
        }

        /// <summary>巢里的崽（只读遍历；调用方不得修改返回的列表）。</summary>
        internal static List<PetNestPetRecord> Pets
        {
            get { return Nest.pets; }
        }

        /// <summary>巢容量（里程碑派生，见 <see cref="GetEffectiveNestCapacity"/>）。</summary>
        internal static int Capacity { get { return GetEffectiveNestCapacity(); } }

        /// <summary>
        /// 有效巢容量 = 基础 12 + 图鉴解锁血脉数每达一个里程碑 +4，封顶 24。
        ///
        /// 纯派生值，不写档：容量完全由图鉴解锁数决定，存档里的 capacity 字段只作
        /// 老档下限兼容（曾经手动扩过的档不会因此缩容）。
        /// 只在孵化/入巢/开面板这类低频时刻被读，UnlockedLineageCount 是一次线性扫描，
        /// 血脉量级只有几十条，无每帧成本。
        /// </summary>
        internal static int GetEffectiveNestCapacity()
        {
            int capacity = PetNestTuning.DefaultNestCapacity;
            try
            {
                int unlocked = PetNestMuseumStats.UnlockedLineageCount;
                int[] milestones = PetNestTuning.NestCapacityMilestoneLineageCounts;
                for (int i = 0; i < milestones.Length; i++)
                {
                    if (unlocked >= milestones[i]) capacity += PetNestTuning.NestCapacityMilestoneStep;
                }

                int stored = Nest.capacity;
                if (stored > capacity) capacity = stored;
            }
            catch (Exception)
            {
                // 图鉴不可读：退回基础容量，不因统计故障锁死玩家的巢
            }
            return capacity > PetNestTuning.MaxNestCapacity ? PetNestTuning.MaxNestCapacity : capacity;
        }

        /// <summary>当前崽数量。</summary>
        internal static int PetCount
        {
            get
            {
                List<PetNestPetRecord> pets = Nest.pets;
                return pets != null ? pets.Count : 0;
            }
        }

        /// <summary>巢是否已满。</summary>
        internal static bool IsFull { get { return PetCount >= Capacity; } }

        /// <summary>
        /// 存档是否处于只读保护（写屏障）。
        ///
        /// 进屏障时内存 bundle 被换成默认空包、写入被封锁，磁盘数据保持不动。
        /// UI 必须能把这个状态与「真的一只崽都没有」区分开——否则读档失败会被
        /// 呈现成「崽全丢了」，而存档其实完好。分层要求 UI 只经 Service 取值。
        /// </summary>
        internal static bool IsSaveReadOnly
        {
            get
            {
                try
                {
                    return PetNestPersistence.Bundle != null
                        && PetNestPersistence.Bundle.HasWriteBarrier;
                }
                catch (Exception)
                {
                    // 判不出来就当作正常：宁可少提示一句，也不要误报「存档坏了」
                    return false;
                }
            }
        }

        /// <summary>按 id 查崽。查不到返回 null。</summary>
        internal static PetNestPetRecord TryGetPet(string petId)
        {
            if (string.IsNullOrEmpty(petId)) return null;
            List<PetNestPetRecord> pets = Nest.pets;
            if (pets == null) return null;
            for (int i = 0; i < pets.Count; i++)
            {
                PetNestPetRecord p = pets[i];
                if (p != null && string.Equals(p.id, petId, StringComparison.Ordinal)) return p;
            }
            return null;
        }

        #endregion

        #region 巢 CRUD

        /// <summary>
        /// 孵化的唯一候选提交：扣遗魂（实体蛋传 0）、入巢与博物馆统计一起保存。
        /// 实体蛋路径先摘蛋，使用 requestFlush=false，随后连同原容器统一落盘。
        /// </summary>
        internal static bool TryCommitHatch(PetNestPetRecord pet, int soulCost,
            out string failureReasonId, bool requestFlush = true)
        {
            failureReasonId = null;
            if (pet == null || string.IsNullOrEmpty(pet.id) || string.IsNullOrEmpty(pet.lineageKey)
                || soulCost < 0)
            {
                failureReasonId = "pet_invalid";
                return false;
            }

            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                PetNestNestData nest = Nest;
                if (nest.pets == null) nest.pets = new List<PetNestPetRecord>();
                // 用同一个派生容量，避免与 Capacity/IsFull 出现两套口径
                if (nest.pets.Count >= GetEffectiveNestCapacity())
                {
                    failureReasonId = "nest_full";
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }
                if (TryGetPet(pet.id) != null)
                {
                    failureReasonId = "pet_duplicate";
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }

                if (soulCost > 0)
                {
                    PetNestSoulLedgerEntry balance = null;
                    for (int i = 0; i < nest.soulLedger.Count; i++)
                    {
                        PetNestSoulLedgerEntry entry = nest.soulLedger[i];
                        if (entry != null && string.Equals(entry.lineageKey, pet.lineageKey, StringComparison.Ordinal))
                        { balance = entry; break; }
                    }
                    if (balance == null || balance.souls < soulCost)
                    {
                        failureReasonId = "souls_insufficient";
                        PetNestPersistenceAccess.AbortTransaction();
                        return false;
                    }
                    balance.souls -= soulCost;
                }

                pet.Normalize();
                nest.nameSerial++;
                nest.pets.Add(pet);
                // 保底计数与新崽同一个候选包提交：孵化失败回滚时计数也不会白涨。
                PetNestPity.Advance(nest, pet);
                if (!PetNestMuseumStats.TryStageHatch(pet))
                {
                    failureReasonId = "hatch_stats_failed";
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }
                return CommitCandidate(out failureReasonId, requestFlush);
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "add_pet_failed:" + e.GetType().Name;
                ModBehaviour.DevLog("[PetNest] 入巢失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 移除崽（远征真死 / 玩家放生）。远征锁定期间拒绝移除。
        /// </summary>
        internal static bool TryRemovePet(string petId, out string failureReasonId)
        {
            failureReasonId = null;
            PetNestPetRecord pet = TryGetPet(petId);
            if (pet == null)
            {
                failureReasonId = "pet_not_found";
                return false;
            }
            if (pet.state == (int)PetNestPetState.OnExpedition)
            {
                failureReasonId = "pet_locked_by_expedition";
                return false;
            }
            if (HasBackpackItems(pet))
            {
                failureReasonId = "backpack_not_empty";
                return false;
            }

            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                // 从候选包重新解析实体；候选包与权威内存是两份对象，取不到就直接撤销，
                // 不要靠外层 catch 把 NullReferenceException 兜成一条看不懂的失败码。
                pet = TryGetPet(petId);
                if (pet == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = "pet_not_found";
                    return false;
                }
                PetNestNestData nest = Nest;
                PetNestExpeditionService.FreezeAppearanceBeforeRemoval(pet);
                nest.pets.Remove(pet);
                bool clearedSeat = string.Equals(nest.deployedPetId, petId, StringComparison.Ordinal);
                if (clearedSeat)
                {
                    nest.deployedPetId = null;
                }
                bool ok = CommitCandidate(out failureReasonId);
                if (ok && clearedSeat) NotifyDeployedPetChanged();
                return ok;
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "remove_pet_failed:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>
        /// 放生一只崽：移出巢并返还一部分同血脉遗魂，不刻碑（放生不是阵亡）。
        ///
        /// 单事务实现而非「TryRemovePet + AddSouls」两段提交：那样在第一段成功、
        /// 第二段失败时会把崽和遗魂一起弄丢。这里在候选包内完成
        /// 所有改动，只有 Store 成功才交换权威内存。
        /// 远征锁定期间拒绝放生，与 TryRemovePet 同一原因码。
        /// </summary>
        internal static bool TryReleasePet(string petId, out string failureReasonId)
        {
            return TryReleasePets(new[] { petId }, out failureReasonId);
        }

        /// <summary>
        /// 批量放生（owner 2026-09-22：「批量放生，可以选中放生而不是要先出战再放生」）。
        /// 同一个候选包里逐只移出并返还遗魂：要么全部放生、要么一只都不动，
        /// 不会出现「放了一半、遗魂只退了一半」。任何一只在远征中或已不存在就整批拒绝。
        /// </summary>
        internal static bool TryReleasePets(IList<string> petIds, out string failureReasonId)
        {
            failureReasonId = null;
            List<string> targets = new List<string>();
            if (petIds != null)
            {
                for (int i = 0; i < petIds.Count; i++)
                {
                    string id = petIds[i];
                    if (!string.IsNullOrEmpty(id) && !targets.Contains(id)) targets.Add(id);
                }
            }
            if (targets.Count == 0)
            {
                failureReasonId = "pet_not_found";
                return false;
            }
            for (int i = 0; i < targets.Count; i++)
            {
                PetNestPetRecord pet = TryGetPet(targets[i]);
                if (pet == null)
                {
                    failureReasonId = "pet_not_found";
                    return false;
                }
                if (pet.state == (int)PetNestPetState.OnExpedition)
                {
                    failureReasonId = "pet_locked_by_expedition";
                    return false;
                }
                if (HasBackpackItems(pet))
                {
                    failureReasonId = "backpack_not_empty";
                    return false;
                }
                if (pet.favorite)
                {
                    failureReasonId = "pet_favorite";
                    return false;
                }
            }

            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                PetNestNestData nest = Nest;
                bool clearedSeat = false;
                for (int i = 0; i < targets.Count; i++)
                {
                    string petId = targets[i];
                    // 从候选包重新解析实体；候选包与权威内存是两份对象。
                    PetNestPetRecord pet = TryGetPet(petId);
                    if (pet == null)
                    {
                        PetNestPersistenceAccess.AbortTransaction();
                        failureReasonId = "pet_not_found";
                        return false;
                    }
                    string lineageKey = pet.lineageKey;

                    PetNestExpeditionService.FreezeAppearanceBeforeRemoval(pet);
                    nest.pets.Remove(pet);
                    if (string.Equals(nest.deployedPetId, petId, StringComparison.Ordinal))
                    {
                        nest.deployedPetId = null;
                        clearedSeat = true;
                    }
                    AddSouls(lineageKey, PetNestTuning.ReleaseSoulRefund, false);
                }

                bool ok = CommitCandidate(out failureReasonId);
                if (ok && clearedSeat) NotifyDeployedPetChanged();
                return ok;
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "release_pet_failed:" + e.GetType().Name;
                return false;
            }
        }

        internal static bool HasBackpackItems(PetNestPetRecord pet)
        {
            if (pet == null) return false;
            int liveCount;
            if (PetNestBackpack.TryGetLiveItemCount(pet.id, out liveCount)) return liveCount > 0;
            if (string.IsNullOrEmpty(pet.backpackJson)) return false;
            try { return PetNestBackpackSnapshot.Decode(pet.backpackJson).Items.Count > 0; }
            // 不完整的快照仍可能有物品，禁止通过放生 / 远征把原记录删掉。
            catch (Exception) { return true; }
        }

        /// <summary>官方容器快照写入该崽的候选记录，与其他巢状态共用 Bundle_v2 事务。</summary>
        internal static bool StoreBackpack(string petId, string json, out string error)
        {
            error = null;
            PetNestPetRecord pet = TryGetPet(petId);
            if (pet == null) { error = "pet_not_found"; return false; }
            if (string.Equals(pet.backpackJson, json, StringComparison.Ordinal)) return true;
            if (!BeginCandidate(out error)) return false;
            try
            {
                pet = TryGetPet(petId);
                if (pet == null) { error = "pet_not_found"; return false; }
                pet.backpackJson = json;
                // 即使实体快照暂时不能采集，也保留义务；不能把宠物新状态单独落盘。
                PetNestSaveCoordinator.MarkBackpackAssetsChanged();
                return CommitCandidate(out error, false);
            }
            finally { PetNestPersistenceAccess.AbortTransaction(); }
        }

        /// <summary>改名。空名表示恢复血脉默认名。</summary>
        internal static bool TryRenamePet(string petId, string displayName, out string failureReasonId)
        {
            failureReasonId = null;
            PetNestPetRecord pet = TryGetPet(petId);
            if (pet == null)
            {
                failureReasonId = "pet_not_found";
                return false;
            }
            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                pet = TryGetPet(petId);
                if (pet == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = "pet_not_found";
                    return false;
                }
                pet.displayName = string.IsNullOrEmpty(displayName) ? null : displayName.Trim();
                return CommitCandidate(out failureReasonId);
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "rename_pet_failed:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>崽的显示名：玩家起的名字优先，否则回落血脉名。</summary>
        internal static string GetPetDisplayName(PetNestPetRecord pet)
        {
            if (pet == null) return string.Empty;
            if (!string.IsNullOrEmpty(pet.displayName)) return pet.displayName;
            PetNestLineageInfo info;
            if (PetNestLineageCatalog.TryGet(pet.lineageKey, out info) && info != null
                && !string.IsNullOrEmpty(info.DisplayName))
            {
                return info.DisplayName;
            }
            return string.IsNullOrEmpty(pet.lineageKey) ? pet.id
                : PetNestLineageCatalog.ResolveCurrentDisplayName(pet.lineageKey, null);
        }

        /// <summary>
        /// 面板 / 演出用的**装饰名**：在 GetPetDisplayName 之上套炫彩渐变或异色金字
        /// （PetNestChroma.Decorate 是这套富文本的唯一出处）。
        /// 只给 TMP 富文本控件用；日志、存档、输入框一律用 GetPetDisplayName。
        /// </summary>
        internal static string GetDecoratedPetName(PetNestPetRecord pet)
        {
            string raw = GetPetDisplayName(pet);
            try
            {
                return PetNestChroma.Decorate(pet, raw, L10n.IsChinese);
            }
            catch (Exception)
            {
                // 装饰失败绝不能让名字整条消失
                return raw;
            }
        }

        /// <summary>生成一个新的崽 id（巢内唯一，随 nameSerial 递增）。</summary>
        internal static string AllocatePetId()
        {
            PetNestNestData nest = Nest;
            return "pet_" + (nest.nameSerial + 1).ToString() + "_" + DateTime.UtcNow.Ticks.ToString();
        }

        #endregion

        #region 出战席位（单席）

        /// <summary>当前出战席位的崽（无则 null）。</summary>
        internal static PetNestPetRecord DeployedPet
        {
            get { return TryGetPet(Nest.deployedPetId); }
        }

        /// <summary>是否有崽在出战席位上。</summary>
        internal static bool HasDeployedPet
        {
            get { return DeployedPet != null; }
        }

        /// <summary>
        /// 设置出战席位。单席契约：设置新席位自动把旧席位复位为 InNest。
        /// 远征锁定 / 本局已重伤退场的崽不可上席。
        /// </summary>
        internal static bool TrySetDeployedPet(string petId, out string failureReasonId)
        {
            failureReasonId = null;
            PetNestPetRecord pet = TryGetPet(petId);
            if (pet == null)
            {
                failureReasonId = "pet_not_found";
                return false;
            }
            if (pet.state == (int)PetNestPetState.OnExpedition)
            {
                failureReasonId = "pet_locked_by_expedition";
                return false;
            }
            if (pet.state == (int)PetNestPetState.Downed)
            {
                failureReasonId = "pet_downed";
                return false;
            }

            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                pet = TryGetPet(petId);
                if (pet == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = "pet_not_found";
                    return false;
                }
                PetNestNestData nest = Nest;
                PetNestPetRecord previous = TryGetPet(nest.deployedPetId);

                if (previous != null && previous != pet
                    && previous.state == (int)PetNestPetState.Deployed)
                {
                    previous.state = (int)PetNestPetState.InNest;
                }
                nest.deployedPetId = pet.id;
                pet.state = (int)PetNestPetState.Deployed;

                bool ok = CommitCandidate(out failureReasonId);
                if (ok) NotifyDeployedPetChanged();
                return ok;
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "set_deployed_failed:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>清空出战席位（不带崽进局）。</summary>
        internal static bool ClearDeployedPet(out string failureReasonId)
        {
            failureReasonId = null;
            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                PetNestNestData nest = Nest;
                PetNestPetRecord previous = TryGetPet(nest.deployedPetId);

                if (previous != null && previous.state == (int)PetNestPetState.Deployed)
                {
                    previous.state = (int)PetNestPetState.InNest;
                }
                nest.deployedPetId = null;

                bool ok = CommitCandidate(out failureReasonId);
                if (ok) NotifyDeployedPetChanged();
                return ok;
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "clear_deployed_failed:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>
        /// 出战席位变化后的表现层同步（owner 2026-09-20「点了不带他们出击后就要立马收回」）。
        /// 基地：立刻收回在场的崽并按新席位重铺；
        /// 局内：席位已经不是在场那只时立刻回收随从，不等切图。
        /// 全程 no-throw：表现层同步失败不得回滚已经提交的席位数据。
        /// </summary>
        internal static void NotifyDeployedPetChanged()
        {
            try
            {
                PetNestBaseIdleSpawner.NotifyDeployedPetChanged();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 席位变化同步闲逛崽失败: " + e.Message);
            }

            try
            {
                // 生成尚未完成时 ActiveCompanionPetId 为空，同样必须取消这次请求。
                PetNestCompanionRuntime.CleanupOnce();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 席位变化同步在场随从失败: " + e.Message);
            }
        }

        /// <summary>
        /// 回基地时把「本局重伤退场」复位为在巢待命。幂等。
        /// </summary>
        internal static void RestoreDownedPetsOnReturnToBase()
        {
            try
            {
                string transactionError;
                if (!BeginCandidate(out transactionError)) return;
                PetNestNestData nest = Nest;
                List<PetNestPetRecord> pets = nest.pets;
                if (pets == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return;
                }
                bool changed = false;
                for (int i = 0; i < pets.Count; i++)
                {
                    PetNestPetRecord p = pets[i];
                    if (p != null && p.state == (int)PetNestPetState.Downed)
                    {
                        p.state = string.Equals(p.id, nest.deployedPetId, StringComparison.Ordinal)
                            ? (int)PetNestPetState.Deployed
                            : (int)PetNestPetState.InNest;
                        changed = true;
                    }
                }
                if (changed)
                {
                    string ignored;
                    CommitCandidate(out ignored);
                }
                else PetNestPersistenceAccess.AbortTransaction();
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNest] 重伤状态复位失败: " + e.Message);
            }
        }

        #endregion

        #region 遗魂账本

        /// <summary>查该血脉已攒的遗魂数。</summary>
        internal static int GetSouls(string lineageKey)
        {
            if (string.IsNullOrEmpty(lineageKey)) return 0;
            List<PetNestSoulLedgerEntry> ledger = Nest.soulLedger;
            if (ledger == null) return 0;
            for (int i = 0; i < ledger.Count; i++)
            {
                PetNestSoulLedgerEntry e = ledger[i];
                if (e != null && string.Equals(e.lineageKey, lineageKey, StringComparison.Ordinal))
                {
                    return e.souls;
                }
            }
            return 0;
        }

        /// <summary>
        /// 记账遗魂。count &lt;= 0 直接返回。commit=false 时只改内存，
        /// 由调用方在批量记账后统一落档（避免每次击杀都写盘）。
        /// </summary>
        internal static void AddSouls(string lineageKey, int count, bool commit)
        {
            if (string.IsNullOrEmpty(lineageKey) || count <= 0) return;
            bool ownsTransaction = !PetNestPersistenceAccess.IsTransactionActive;
            try
            {
                string transactionError;
                if (ownsTransaction && !BeginCandidate(out transactionError)) return;
                PetNestNestData nest = Nest;
                if (nest.soulLedger == null) nest.soulLedger = new List<PetNestSoulLedgerEntry>();

                PetNestSoulLedgerEntry entry = null;
                for (int i = 0; i < nest.soulLedger.Count; i++)
                {
                    PetNestSoulLedgerEntry e = nest.soulLedger[i];
                    if (e != null && string.Equals(e.lineageKey, lineageKey, StringComparison.Ordinal))
                    {
                        entry = e;
                        break;
                    }
                }
                if (entry == null)
                {
                    entry = new PetNestSoulLedgerEntry();
                    entry.lineageKey = lineageKey;
                    nest.soulLedger.Add(entry);
                }

                long next = (long)entry.souls + count;
                entry.souls = next > int.MaxValue ? int.MaxValue : (int)next;

                if (ownsTransaction)
                {
                    CommitCandidate(out transactionError, commit);
                }
            }
            catch (Exception e)
            {
                if (ownsTransaction) PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNest] 遗魂记账失败: " + e.Message);
            }
        }

        /// <summary>扣减遗魂（凝蛋）。余额不足返回 false 且不扣。</summary>
        internal static bool TrySpendSouls(string lineageKey, int count, out string failureReasonId)
        {
            failureReasonId = null;
            if (string.IsNullOrEmpty(lineageKey) || count <= 0)
            {
                failureReasonId = "invalid_request";
                return false;
            }
            if (GetSouls(lineageKey) < count)
            {
                failureReasonId = "souls_insufficient";
                return false;
            }

            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                PetNestNestData nest = Nest;
                PetNestSoulLedgerEntry target = null;
                for (int i = 0; i < nest.soulLedger.Count; i++)
                {
                    PetNestSoulLedgerEntry e = nest.soulLedger[i];
                    if (e != null && string.Equals(e.lineageKey, lineageKey, StringComparison.Ordinal))
                    {
                        target = e;
                        e.souls -= count;
                        if (e.souls < 0) e.souls = 0;
                        break;
                    }
                }

                if (target == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = "souls_insufficient";
                    return false;
                }
                return CommitCandidate(out failureReasonId);
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "spend_souls_failed:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>
        /// 收藏 / 取消收藏（2026-10-17）。收藏的崽不能放生、不走亡命档；远征途中也能改，不影响在途结算。
        /// </summary>
        internal static bool TrySetFavorite(string petId, bool favorite, out string failureReasonId)
        {
            failureReasonId = null;
            PetNestPetRecord pet = TryGetPet(petId);
            if (pet == null)
            {
                failureReasonId = "pet_not_found";
                return false;
            }
            if (pet.favorite == favorite) return true;
            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                pet = TryGetPet(petId);
                if (pet == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = "pet_not_found";
                    return false;
                }
                pet.favorite = favorite;
                return CommitCandidate(out failureReasonId);
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "favorite_failed:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>
        /// 花同血脉遗魂治好一道战痕（2026-10-17）。治的是最早那道：移出 scars、并进
        /// mergedOldScarCount 记作「旧伤」——履历照旧计数，减益没了。不加存档字段。
        /// 远征途中的崽不在巢里，不能治。扣遗魂与移疤在同一候选包里，要么都成、要么都不动。
        /// </summary>
        internal static bool TryHealScar(string petId, out string failureReasonId)
        {
            failureReasonId = null;
            PetNestPetRecord pet = TryGetPet(petId);
            if (pet == null)
            {
                failureReasonId = "pet_not_found";
                return false;
            }
            if (pet.state == (int)PetNestPetState.OnExpedition)
            {
                failureReasonId = "pet_locked_by_expedition";
                return false;
            }
            if (pet.scars == null || pet.scars.Count == 0)
            {
                failureReasonId = "no_scars";
                return false;
            }
            if (GetSouls(pet.lineageKey) < PetNestTuning.ScarHealSoulCost)
            {
                failureReasonId = "souls_insufficient";
                return false;
            }

            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                // 从候选包重新解析实体；候选包与权威内存是两份对象。
                pet = TryGetPet(petId);
                PetNestSoulLedgerEntry ledger = null;
                List<PetNestSoulLedgerEntry> entries = Nest.soulLedger;
                for (int i = 0; pet != null && i < entries.Count; i++)
                {
                    if (entries[i] != null && string.Equals(entries[i].lineageKey, pet.lineageKey, StringComparison.Ordinal))
                    {
                        ledger = entries[i];
                        break;
                    }
                }
                if (pet == null || pet.scars == null || pet.scars.Count == 0
                    || ledger == null || ledger.souls < PetNestTuning.ScarHealSoulCost)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = pet == null ? "pet_not_found" : "souls_insufficient";
                    return false;
                }
                ledger.souls -= PetNestTuning.ScarHealSoulCost;
                pet.scars.RemoveAt(0);
                pet.mergedOldScarCount++;
                return CommitCandidate(out failureReasonId);
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "heal_scar_failed:" + e.GetType().Name;
                return false;
            }
        }

        /// <summary>献魂补满到下一级要花的同血脉遗魂；满级返回 0。</summary>
        internal static int SoulFeedCost(PetNestPetRecord pet)
        {
            if (pet == null || pet.level >= PetNestTuning.PetMaxLevel) return 0;
            int missing = Math.Max(1, PetNestTuning.PetExpPerLevel - pet.exp);
            return missing * PetNestTuning.SoulFeedSoulsPerExp;
        }

        /// <summary>今天的献魂日戳（GameClock.Day + 1）；游戏时钟不在（主菜单、读档中）返回 0。</summary>
        internal static long SoulFeedDayStamp()
        {
            return GameClock.Instance != null ? GameClock.Day + 1L : 0L;
        }

        /// <summary>这只崽今天是否已经献过魂（时钟不在时按「已献过」处理，宁可不给）。</summary>
        internal static bool SoulFedToday(PetNestPetRecord pet)
        {
            long today = SoulFeedDayStamp();
            return pet != null && (today <= 0L || pet.lastSoulFeedDay == today);
        }

        /// <summary>
        /// 献魂（2026-11-24 玩家许愿第 5 项）：花这只崽**自己血脉**的遗魂，一次补满到下一级（每点经验
        /// <see cref="PetNestTuning.SoulFeedSoulsPerExp"/> 遗魂）。每只崽每个游戏日只能献一次；满级、远征中不能献。
        /// 扣遗魂、加经验、记日戳在同一候选包里，要么都成、要么都不动。
        /// </summary>
        internal static bool TryFeedSouls(string petId, out string failureReasonId)
        {
            failureReasonId = null;
            PetNestPetRecord pet = TryGetPet(petId);
            if (pet == null)
            {
                failureReasonId = "pet_not_found";
                return false;
            }
            if (pet.state == (int)PetNestPetState.OnExpedition)
            {
                failureReasonId = "pet_locked_by_expedition";
                return false;
            }
            if (pet.level >= PetNestTuning.PetMaxLevel)
            {
                failureReasonId = "pet_max_level";
                return false;
            }
            long today = SoulFeedDayStamp();
            if (today <= 0L)
            {
                failureReasonId = "soul_feed_clock_missing";
                return false;
            }
            if (pet.lastSoulFeedDay == today)
            {
                failureReasonId = "soul_fed_today";
                return false;
            }
            if (GetSouls(pet.lineageKey) < SoulFeedCost(pet))
            {
                failureReasonId = "souls_insufficient";
                return false;
            }

            try
            {
                if (!BeginCandidate(out failureReasonId)) return false;
                // 从候选包重新解析实体；候选包与权威内存是两份对象。
                pet = TryGetPet(petId);
                PetNestSoulLedgerEntry ledger = null;
                List<PetNestSoulLedgerEntry> entries = Nest.soulLedger;
                for (int i = 0; pet != null && entries != null && i < entries.Count; i++)
                {
                    if (entries[i] != null && string.Equals(entries[i].lineageKey, pet.lineageKey, StringComparison.Ordinal))
                    {
                        ledger = entries[i];
                        break;
                    }
                }
                int cost = SoulFeedCost(pet);
                if (pet == null || cost <= 0 || pet.lastSoulFeedDay == today || ledger == null || ledger.souls < cost)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = pet == null ? "pet_not_found"
                        : (cost <= 0 ? "pet_max_level" : (pet.lastSoulFeedDay == today ? "soul_fed_today" : "souls_insufficient"));
                    return false;
                }
                ledger.souls -= cost;
                PetNestProgressionService.AddExp(pet, cost / PetNestTuning.SoulFeedSoulsPerExp);
                pet.lastSoulFeedDay = today;
                return CommitCandidate(out failureReasonId);
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "soul_feed_failed:" + e.GetType().Name;
                return false;
            }
        }

        #endregion

        #region 落档

        /// <summary>
        /// 只入队不落盘。高频写入（每次击杀记遗魂）用它：逐次 SaveFile 会拖帧，
        /// pending 会被官方 OnCollectSaveData 与切图/回基地的 flush 写下去。
        /// </summary>
        internal static bool StageCommit()
        {
            try
            {
                if (!PetNestPersistenceAccess.IsTransactionActive) return false;
                string error;
                return CommitCandidate(out error, false);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 巢状态入队失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 把当前巢状态入队并请求落盘。写屏障 / StoreFaulted 时返回 false，
        /// 调用方据此给玩家「本次改动未能保存」的提示，而不是假装成功。
        /// </summary>
        /// <remarks>
        /// **成败以 Store（入队）为准，不以 flush 为准。** pending 一旦入队，
        /// 官方 OnCollectSaveData 与后续任意一次 flush 都会把它写下去；此时若因为
        /// flush 报错就返回 false，调用方会回滚内存，而磁盘上仍会落到"已提交"的那份，
        /// 两边永久分叉（例如遗魂已扣但玩家看到"凝蛋失败"）。
        /// 因此 flush 一律 best-effort，不影响返回值。
        /// </remarks>
        internal static bool Commit(out string failureReasonId)
        {
            failureReasonId = null;
            try
            {
                if (!PetNestPersistenceAccess.IsTransactionActive)
                {
                    failureReasonId = "transaction_missing";
                    return false;
                }
                return CommitCandidate(out failureReasonId);
            }
            catch (Exception e)
            {
                failureReasonId = "commit_failed:" + e.GetType().Name;
                ModBehaviour.DevLog("[PetNest] 巢状态落档失败: " + e.Message);
                return false;
            }
        }

        private static bool BeginCandidate(out string failureReasonId)
        {
            return PetNestPersistenceAccess.BeginTransaction(out failureReasonId);
        }

        private static bool CommitCandidate(out string failureReasonId, bool requestFlush = true)
        {
            if (!PetNestPersistenceAccess.CommitTransaction(out failureReasonId)) return false;
            if (requestFlush) PetNestSaveCoordinator.RequestFlush();
            return true;
        }

        #endregion
    }

    /// <summary>
    /// 远征与博物馆两个 store 的服务层访问口。
    ///
    /// 与 PetNestService 同处服务层（同一文件，共享"只有服务层能碰 PetNestPersistence"
    /// 的分层规则，见 tests/PetNestRuntimeModuleGuard.py）：玩法层一律经这里读写，
    /// 不直接触碰持久化。
    /// </summary>
    internal static class PetNestPersistenceAccess
    {
        /// <summary>远征数据（首次访问触发加载）。永不为 null。</summary>
        internal static PetNestExpeditionData Expedition
        {
            get
            {
                try
                {
                    PetNestExpeditionData data = PetNestPersistence.Expedition.Current;
                    return data ?? PetNestCodec.CreateDefaultExpedition();
                }
                catch (Exception)
                {
                    return PetNestCodec.CreateDefaultExpedition();
                }
            }
        }

        /// <summary>博物馆数据（首次访问触发加载）。永不为 null。</summary>
        internal static PetNestMuseumData Museum
        {
            get
            {
                try
                {
                    PetNestMuseumData data = PetNestPersistence.Museum.Current;
                    return data ?? PetNestCodec.CreateDefaultMuseum();
                }
                catch (Exception)
                {
                    return PetNestCodec.CreateDefaultMuseum();
                }
            }
        }

        // StageExpedition() 已于 2026-09-03 删除：它零调用，而且是个陷阱。
        // PetNestBundlePartStore<T>.Store 在事务进行中会**静默返回 true**
        // （PetNestPersistence.cs:583），而远征的每一条写入路径都开事务
        // （PetNestExpeditionService 的 5 个写点，统一经 CommitBoth 提交）。
        // 任何未来调用方都会拿到 true 却什么都没落盘，且没有任何报错。
        // 姐妹方法 StageMuseum() 没有这个问题、因此被保留：博物馆统计是在事务**外**
        // 入队的（孵化统计除外，它随孵化候选包提交），这个不对称正是一个被接线、
        // 另一个从来没有的原因。远征要落盘就走事务，不要再引入第二条路径。

        /// <summary>权威 Bundle 当前是否可写。</summary>
        internal static bool CanStoreAll { get { return PetNestPersistence.CanStoreAll; } }

        internal static bool IsTransactionActive { get { return PetNestPersistence.IsTransactionActive; } }

        internal static bool BeginTransaction(out string error)
        {
            return PetNestPersistence.BeginTransaction(out error);
        }

        internal static bool CommitTransaction(out string error)
        {
            return PetNestPersistence.CommitTransaction(out error);
        }

        internal static void AbortTransaction()
        {
            PetNestPersistence.AbortTransaction();
        }

        /// <summary>Bundle 处于写屏障（用于区分屏障与故障两种失败原因）。</summary>
        internal static bool HasAnyWriteBarrier { get { return PetNestPersistence.HasAnyWriteBarrier; } }

        /// <summary>丢弃 Bundle 的 pending。</summary>
        internal static void DiscardAllPending() { PetNestPersistence.DiscardAllPending(); }

        /// <summary>丢弃 Bundle 与 v1 迁移源缓存，下次访问从当前槽重载。</summary>
        internal static void ResetCachesForSlotReload() { PetNestPersistence.ResetCachesForSlotReload(); }

        /// <summary>把博物馆数据入队（不落盘）。</summary>
        internal static bool StageMuseum()
        {
            try
            {
                PetNestMuseumData data = Museum;
                data.Normalize();
                return PetNestPersistence.Museum.Store(data);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 博物馆数据入队失败: " + e.Message);
                return false;
            }
        }
    }
}
