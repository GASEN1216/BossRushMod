// ============================================================================
// PetNestExpeditionService.cs - 外出（旧称天灾远征；类型名与存档字段沿用旧名）
// ============================================================================
// 玩家不在场的异步玩法：崽自己出门一趟，一定平安带着东西回来。
// 2026-12-03 owner 要求去掉死亡：没有死亡、负伤与失败，玩家只选出去多久，目的地按血脉自动挑。
//
// 硬约束（tests/PetNestExpeditionSettlementGuard.py 守卫）：
//   - **现实时间计时**：用 DateTime.UtcNow.Ticks，不用 GameClock。
//     GameClock 离线不推进（Update 里 Time.deltaTime*60），关掉游戏远征就冻住；
//     现实时间 ticks 是仓库既有先例（BossRush_WishReward_NextAvailableTicks）。
//   - **回拨钳制**：剩余时间一律 max(0, returnTicks - now)，系统时钟被往前调时
//     不会算出负数倒计时，往后调也只是提前到期（与官方冷却同口径，不做防作弊）。
//   - **旧记录按新规则结算**：已经在路上的旧记录不再看 deathRate/successRate，一样平安回来。
//   - **commit-before-reveal**：结算 = roll -> 结果与 settled 标记先落档 -> 翻牌只回放。
//     因此本文件不 import 任何 View 符号。
//   - 结算幂等：settled 的记录再调 Settle 直接返回，不重复 roll、不重复发奖。
//   - 派出期间崽锁定：state=OnExpedition，不可出战、不可移除。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Economy;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 一个远征目的地的静态定义。
    /// **不带元素字段**：目的地 -> 元素只有 PetNestLineageCatalog.GetDestinationElements
    /// 一份表（元素亲和判定读的就是它）。这里曾经并存一个从没有人读的 Element 字段，
    /// 是典型的第二真相来源，改一处漏一处。
    /// </summary>
    internal sealed class PetNestDestinationInfo
    {
        internal string Id;
    }

    /// <summary>天灾远征服务。数据层，无演出与 UI 依赖。</summary>
    internal static class PetNestExpeditionService
    {
        internal interface IValidationRewardBackend
        {
            bool IsReady { get; }
            bool TryGrantCash(long amount);
            bool TryGrantItem(int typeId, PetNestExpeditionRecord record);
        }

        private static IValidationRewardBackend _validationRewardBackend;

        internal static void SetValidationRewardBackend(IValidationRewardBackend backend)
        {
            if (!ModBehaviour.DevModeEnabled) return;
            _validationRewardBackend = backend;
            _nextRewardGrantAttemptTicks = 0L;
        }

        internal static void ResetValidationRewardBackend()
        {
            _validationRewardBackend = null;
            _nextRewardGrantAttemptTicks = 0L;
        }

        internal static bool DebugGrantRewards(PetNestExpeditionRecord record)
        {
            if (!ModBehaviour.DevModeEnabled) return false;
            bool assetDeliveryStarted = false;
            return GrantRewards(record, ref assetDeliveryStarted);
        }

        #region 目的地表

        /// <summary>三个天灾目的地。首版是纯结算模拟：不加载场景、不改天气。</summary>
        internal static readonly PetNestDestinationInfo[] Destinations =
        {
            new PetNestDestinationInfo { Id = PetNestTuning.DestinationStormSea },
            new PetNestDestinationInfo { Id = PetNestTuning.DestinationAcidRuins },
            new PetNestDestinationInfo { Id = PetNestTuning.DestinationFrozenWaste },
            new PetNestDestinationInfo { Id = PetNestTuning.DestinationMoonwatch },
            new PetNestDestinationInfo { Id = PetNestTuning.DestinationMyriad },
        };

        #endregion

        #region 档位口径（卡面与结算共用）

        /// <summary>这一档出去多久（小时，现实时间）。</summary>
        internal static double GetDurationHours(PetNestTripTier tier)
        {
            switch (tier)
            {
                case PetNestTripTier.Medium: return PetNestTuning.OutingHoursMedium;
                case PetNestTripTier.Long: return PetNestTuning.OutingHoursLong;
                default: return PetNestTuning.OutingHoursShort;
            }
        }

        /// <summary>这一档回来给多少经验。</summary>
        internal static int GetExpeditionExpReward(PetNestTripTier tier)
        {
            switch (tier)
            {
                case PetNestTripTier.Medium: return PetNestTuning.OutingExpMedium;
                case PetNestTripTier.Long: return PetNestTuning.OutingExpLong;
                default: return PetNestTuning.OutingExpShort;
            }
        }

        /// <summary>
        /// 这只崽出门去哪：优先挑接纳它血脉元素的目的地，没有就随便走走。
        /// 目的地→元素只认 PetNestLineageCatalog.GetDestinationElements 这一份表。
        /// </summary>
        internal static string PickDestination(PetNestPetRecord pet)
        {
            // 两处访客地点各占一签。关掉的地图不占签，三处天灾仍按血脉元素分配。
            const int disasters = 3;
            bool moonwatch = MoonwatchRaidScene.Enabled && BossRushPacks.IsOn(BossRushPackIds.Moonwatch);
            bool myriad = MyriadRaidScene.Enabled && BossRushPacks.IsOn(BossRushPackIds.Myriad);
            if (moonwatch || myriad)
            {
                int pick = UnityEngine.Random.Range(0, disasters + (moonwatch ? 1 : 0) + (myriad ? 1 : 0));
                if (pick >= disasters)
                    return moonwatch && pick == disasters ? PetNestTuning.DestinationMoonwatch : PetNestTuning.DestinationMyriad;
            }
            PetNestLineageInfo lineage;
            if (pet != null && PetNestLineageCatalog.TryGet(pet.lineageKey, out lineage) && lineage != null)
            {
                for (int i = 0; i < disasters; i++)
                {
                    if (PetNestLineageCatalog.DestinationAcceptsElement(Destinations[i].Id, lineage.Element))
                        return Destinations[i].Id;
                }
            }
            return Destinations[UnityEngine.Random.Range(0, disasters)].Id;
        }

        #endregion

        #region 出发

        /// <summary>进行中的远征列表（含已结算未翻牌）。</summary>
        internal static List<PetNestExpeditionRecord> Records
        {
            get
            {
                PetNestExpeditionData data = PetNestPersistenceAccess.Expedition;
                return data.records;
            }
        }

        /// <summary>
        /// 记录上的崽显示名。优先查活着的 PetRecord（改名会即时反映），
        /// 崽已离巢时回落出发时固化的名字，最后才回落内部 id。
        /// </summary>
        internal static string DescribePetName(PetNestExpeditionRecord record)
        {
            if (record == null) return string.Empty;
            PetNestPetRecord pet = PetNestService.TryGetPet(record.petId);
            if (pet != null) return PetNestService.GetPetDisplayName(pet);
            if (!string.IsNullOrEmpty(record.petDisplayName)) return record.petDisplayName;
            return record.petId;
        }

        /// <summary>
        /// 记录上的**装饰名**（炫彩渐变 / 异色金字）。远征列表与翻牌卡都用它。
        ///
        /// 崽还在巢里时走活体 PetRecord（改名、后续获得的颜色都即时反映）；
        /// 已经离巢时，走出发那一刻固化在记录里的 petShiny / petChromaA / petChromaB。
        /// 只给 TMP 富文本控件用；日志与存档一律用 DescribePetName。
        /// </summary>
        internal static string DescribeDecoratedPetName(PetNestExpeditionRecord record)
        {
            if (record == null) return string.Empty;
            string raw = DescribePetName(record);
            try
            {
                PetNestPetRecord pet = PetNestService.TryGetPet(record.petId);
                if (pet != null) return PetNestChroma.Decorate(pet, raw, L10n.IsChinese);
                return PetNestChroma.Decorate(
                    record.petShiny, record.petChromaA, record.petChromaB, raw, L10n.IsChinese);
            }
            catch (Exception)
            {
                // 装饰失败绝不能让名字整条消失
                return raw;
            }
        }

        /// <summary>
        /// 在移除原宠的候选事务中补齐旧记录颜色，只认同一 petId 且不覆盖已有快照。
        /// 只在放生/移除时扫描，避免每次遗魂入账克隆 Bundle 都遍历普通宠的空颜色。
        /// </summary>
        internal static void FreezeAppearanceBeforeRemoval(PetNestPetRecord pet)
        {
            if (pet == null || string.IsNullOrEmpty(pet.id)
                || !PetNestPersistenceAccess.IsTransactionActive) return;
            List<PetNestExpeditionRecord> records = Records;
            for (int i = 0; i < records.Count; i++)
            {
                PetNestExpeditionRecord record = records[i];
                if (record == null || !string.Equals(record.petId, pet.id, StringComparison.Ordinal)
                    || record.petShiny || !string.IsNullOrEmpty(record.petChromaA)
                    || !string.IsNullOrEmpty(record.petChromaB)) continue;
                record.petShiny = pet.shiny;
                record.petChromaA = pet.chromaA;
                record.petChromaB = pet.chromaB;
            }
        }


        /// <summary>页面与出发操作共用的宠状态判据：已经在外、背包里还有东西时不提供外出入口。</summary>
        internal static bool CanDepart(PetNestPetRecord pet, out string failureReasonId)
        {
            failureReasonId = null;
            if (pet == null) failureReasonId = "pet_not_found";
            else if (pet.state == (int)PetNestPetState.OnExpedition)
                failureReasonId = "pet_locked_by_expedition";
            else if (PetNestService.HasBackpackItems(pet))
                failureReasonId = "backpack_not_empty";
            return failureReasonId == null;
        }

        /// <summary>
        /// 让一只崽自己出门。成功后崽被锁定（state=OnExpedition），记录立刻落档。
        /// </summary>
        internal static bool TryDepart(
            string petId, PetNestTripTier tier,
            out PetNestExpeditionRecord record, out string failureReasonId)
        {
            record = null;
            failureReasonId = null;

            PetNestPetRecord pet = PetNestService.TryGetPet(petId);
            if (!CanDepart(pet, out failureReasonId)) return false;
            int usedSlots;
            int slotCap;
            if (!PetNestExpeditionSlots.HasFreeSlot(out usedSlots, out slotCap))
            {
                failureReasonId = "expedition_slots_full";
                return false;
            }

            try
            {
                if (!PetNestPersistenceAccess.BeginTransaction(out failureReasonId)) return false;
                // 从候选包重新解析实体，禁止继续修改调用方持有的权威缓存引用。
                pet = PetNestService.TryGetPet(petId);
                if (!CanDepart(pet, out failureReasonId))
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }
                if (!PetNestExpeditionSlots.HasFreeSlot(out usedSlots, out slotCap))
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = "expedition_slots_full";
                    return false;
                }
                PetNestExpeditionData data = PetNestPersistenceAccess.Expedition;
                data.idSerial++;

                long now = DateTime.UtcNow.Ticks;
                PetNestExpeditionRecord r = new PetNestExpeditionRecord();
                r.id = "exp_" + data.idSerial.ToString();
                r.petId = pet.id;
                r.petDisplayName = PetNestService.GetPetDisplayName(pet);
                r.petLineageKey = pet.lineageKey;
                // 颜色随出发固化：崽离巢后 PetRecord 会被移除，之后再也查不到
                r.petShiny = pet.shiny;
                r.petChromaA = pet.chromaA;
                r.petChromaB = pet.chromaB;
                r.destinationId = PickDestination(pet);
                r.riskTier = (int)tier;
                r.departTicks = now;
                r.returnTicks = now + (long)(GetDurationHours(tier) * TimeSpan.TicksPerHour);
                // 旧字段照写，旧版本读到也是「必定平安、必定有收获」
                r.deathRate = 0f;
                r.successRate = 1f;
                r.settled = false;
                r.revealed = false;
                r.outcomeLootTypeIds = new List<int>();
                r.outcomeLootCounts = new List<int>();
                r.Normalize();

                data.records.Add(r);

                // 崽锁定：不可出战、不可移除、不可陈列
                pet.state = (int)PetNestPetState.OnExpedition;
                pet.lockedByExpeditionId = r.id;
                bool clearedSeat = string.Equals(PetNestService.Nest.deployedPetId, pet.id, StringComparison.Ordinal);
                if (clearedSeat)
                {
                    PetNestService.Nest.deployedPetId = null;
                }

                PetNestMuseumStats.RecordExpedition(pet);
                if (!CommitBoth(out failureReasonId)) return false;
                if (clearedSeat) PetNestService.NotifyDeployedPetChanged();
                record = r;
                return true;
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "depart_failed:" + e.GetType().Name;
                ModBehaviour.DevLog("[PetNest] 远征出发失败: " + e.Message);
                return false;
            }
        }

        #endregion

        #region 倒计时

        /// <summary>系统时间自动校准会回跳几秒，差出 5 分钟才算拨过表。</summary>
        private const long ClockRollbackTicks = 5L * TimeSpan.TicksPerMinute;

        /// <summary>
        /// 剩余 ticks。**回拨钳制**：一律 max(0, returnTicks - now)。
        /// 出发时系统时间偏快、后来校准回来：现在比出发还早，就当它已经到家，别让它在外面多待几个小时。
        /// </summary>
        internal static long GetRemainingTicks(PetNestExpeditionRecord record)
        {
            if (record == null) return 0L;
            long now = DateTime.UtcNow.Ticks;
            if (record.departTicks - now > ClockRollbackTicks) return 0L;
            long remaining = record.returnTicks - now;
            return remaining > 0L ? remaining : 0L;
        }

        /// <summary>是否已到期可结算。</summary>
        internal static bool IsDue(PetNestExpeditionRecord record)
        {
            return record != null && !record.settled && GetRemainingTicks(record) <= 0L;
        }

        #endregion

        #region 结算（commit-before-reveal）

        /// <summary>
        /// 扫描并结算所有到期远征。返回本次新结算的条数。
        /// 幂等：settled 的记录直接跳过，不重复 roll、不重复发奖。
        /// </summary>
        internal static int SettleDueExpeditions()
        {
            int settled = 0;
            try
            {
                List<PetNestExpeditionRecord> records = Records;
                for (int i = 0; i < records.Count; i++)
                {
                    PetNestExpeditionRecord r = records[i];
                    if (!IsDue(r)) continue;
                    string reason;
                    if (TrySettle(r, out reason)) settled++;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 远征结算扫描失败: " + e.Message);
            }
            return settled;
        }

        /// <summary>
        /// 结算一次远征：roll -> **结果与 settled 标记先落档** -> 之后才允许翻牌回放。
        /// 幂等：已 settled 直接返回 true。
        /// </summary>
        internal static bool TrySettle(PetNestExpeditionRecord record, out string failureReasonId)
        {
            failureReasonId = null;
            if (record == null)
            {
                failureReasonId = "record_missing";
                return false;
            }
            if (record.settled) return true;
            if (!IsDue(record))
            {
                failureReasonId = "not_due";
                return false;
            }

            // **前置检查**：权威 Bundle 写不了就一步都不走。
            // roll 之后再发现写不下去，内存已经被改成"已结算"，回滚代价极大。
            if (!PetNestPersistenceAccess.CanStoreAll)
            {
                failureReasonId = PetNestPersistenceAccess.HasAnyWriteBarrier
                    ? "save_write_barrier"
                    : "save_store_faulted";
                return false;
            }

            try
            {
                string recordId = record.id;
                if (!PetNestPersistenceAccess.BeginTransaction(out failureReasonId)) return false;
                record = FindRecordById(recordId);
                if (record == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    failureReasonId = "record_missing";
                    return false;
                }
                // 进事务前刚被别处结过：收获已经定了，不重掷
                if (record.settled)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return true;
                }
                PetNestPetRecord pet = PetNestService.TryGetPet(record.petId);

                // —— 收获 ——（没有死亡、负伤与失败；已经在路上的旧记录也一样平安回来）
                record.outcomeDead = false;
                record.outcomeInjured = false;
                record.outcomeCash = RollCashReward((PetNestTripTier)record.riskTier);
                record.outcomeLootTypeIds = new List<int>();
                record.outcomeLootCounts = new List<int>();
                int trinket = RollLoot(record, pet);
                record.settled = true;

                // —— 崽回巢 ——
                if (pet != null)
                {
                    pet.lockedByExpeditionId = null;
                    // 自己出的门：生涯与外出各 +1，亲近只按 1 分算（PetNestMemories，2026-12-09）
                    PetNestMemories.CountSoloTrip(pet);
                    pet.lastHomeTicks = DateTime.UtcNow.Ticks;
                    PetNestMemories.Note(pet, PetNestMemories.Trip, record.destinationId + (trinket > 0 ? "," + trinket : string.Empty));
                    pet.state = (int)PetNestPetState.InNest;
                    // 图鉴的"最高等级"以履历推进点为采样时机
                    PetNestMuseumStats.RecordLevel(pet);
                    // AddExp 只改内存，落档并进下面的 CommitBoth，
                    // 不破坏这条链「结果与 settled 一次原子写入」的语义。
                    PetNestProgressionService.AddExp(pet, GetExpeditionExpReward((PetNestTripTier)record.riskTier));
                }

                // commit-before-reveal：结果与 settled 标记必须先落档，翻牌才只是回放
                if (!CommitBoth(out failureReasonId))
                {
                    return false;
                }

                // 发奖走独立的可恢复通道：落档成功而发奖失败（或中途崩溃）时，
                // rewardsGranted 仍为 false；基地 LevelManager 与经济/物品资源就绪后再补发。
                return true;
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "settle_failed:" + e.GetType().Name;
                ModBehaviour.DevLog("[PetNest] 远征结算失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 补发所有"已结算但未发奖"的远征奖励。幂等：全部发完才置 rewardsGranted 并落档。
        ///
        /// 独立于 TrySettle 的原因：落档成功而发奖失败（EconomyManager.Add 返回 false、
        /// 物品实例化失败、发奖途中崩溃）时，settled 已经是 true，TrySettle 再也不会
        /// 重入；只有第二个标记才能让补发既幂等又可恢复。
        ///
        /// **按条目记账**：现金走 cashGranted，战利品走 grantedLootUnits 游标，
        /// 补发只重做真正失败的那一格 —— 已到账的现金绝不会因为一件物品失败而重发。
        /// 尝试次数只用于诊断；暂时不可用的经济/资源不会把欠账标成已完成。
        /// </summary>
        private static long _nextRewardGrantAttemptTicks;

        internal static int TryGrantPendingRewards()
        {
            int granted = 0;
            PetNestSaveCoordinator.AssetSnapshotToken unusedSnapshot = null;
            bool assetDeliveryStarted = false;
            try
            {
                if (!IsRewardRuntimeReady() || !HasPendingRewardDebt) return 0;
                long now = DateTime.UtcNow.Ticks;
                if (now < _nextRewardGrantAttemptTicks) return 0;

                string transactionError;
                if (!PetNestPersistenceAccess.BeginTransaction(out transactionError)) return 0;
                // 只有真正要尝试到账的事务才建立基地资产义务；空维护、退避和拒绝事务
                // 都没有改变资产，不能把后续出击里的崽包绑定到不存在的基地仓库。
                string assetError;
                if (_validationRewardBackend == null
                    && !PetNestSaveCoordinator.RequireAssetSnapshot(out assetError, out unusedSnapshot))
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return 0;
                }
                _nextRewardGrantAttemptTicks = now + TimeSpan.TicksPerSecond * 5L;
                List<PetNestExpeditionRecord> records = Records;
                // progressed：现金记账 / 物品游标前进 / 整条发完，必须连同资产 durable 落盘。
                // 一直发不出（资源缺失、经济未就绪）时只有诊断计数在变：不能每 5 秒整档 SaveFile。
                bool progressed = false, attemptsChanged = false;
                for (int i = records.Count - 1; i >= 0; i--)
                {
                    PetNestExpeditionRecord r = records[i];
                    if (r == null || !r.settled || r.rewardsGranted) continue;

                    bool cashBefore = r.cashGranted;
                    int unitsBefore = r.grantedLootUnits;
                    bool complete = GrantRewards(r, ref assetDeliveryStarted);
                    if (r.cashGranted != cashBefore || r.grantedLootUnits != unitsBefore) progressed = true;
                    // 计数到上限封顶：之后无进展的重试不再改记录，也就不再写候选包
                    if (!complete && r.rewardGrantAttempts < PetNestTuning.MaxRewardGrantAttempts)
                    {
                        r.rewardGrantAttempts++;
                        attemptsChanged = true;
                        if (r.rewardGrantAttempts == PetNestTuning.MaxRewardGrantAttempts)
                            ModBehaviour.DevLog("[PetNest] [ERROR] 远征奖励连续 "
                                + r.rewardGrantAttempts + " 次未发全，欠账继续保留: " + r.id);
                    }
                    if (complete)
                    {
                        r.rewardsGranted = true;
                        granted++;
                        progressed = true;
                        if (r.revealed) records.RemoveAt(i);
                    }
                }
                string commitError;
                if (progressed)
                {
                    if (!CommitBoth(out commitError))
                        ModBehaviour.DevLog("[PetNest] [WARNING] 奖励游标未能提交: " + commitError);
                }
                else if (attemptsChanged)
                {
                    // 无到账：诊断计数只进内存候选包、不请求 SaveFile，随下次遗种巢落盘或官方存档写出
                    if (!PetNestPersistenceAccess.CommitTransaction(out commitError))
                        PetNestPersistenceAccess.AbortTransaction();
                }
                else
                {
                    PetNestPersistenceAccess.AbortTransaction();
                }
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNest] 远征奖励补发失败: " + e.Message);
            }
            finally
            {
                // 缺资源、身份或盖章失败发生在投递前，可撤销本次新建的空义务。
                // 一旦调用外部发钱/配送，即使抛错且游标未动，也可能已改资产，必须保留。
                if (!assetDeliveryStarted) PetNestSaveCoordinator.ReleaseUnusedAssetSnapshot(unusedSnapshot);
            }
            return granted;
        }

        private static bool IsRewardRuntimeReady()
        {
            IValidationRewardBackend validation = _validationRewardBackend;
            if (validation != null) return validation.IsReady;
            return LevelManager.Instance != null
                && LevelManager.AfterInit
                && CharacterMainControl.Main != null
                && EconomyManager.Instance != null
                && ItemAssetsCollection.Instance != null;
        }

        /// <summary>
        /// 孤儿远征锁自愈（回基地扫描）。
        ///
        /// 兼容历史 v1 三键时代可能留下的半截状态：崽是 OnExpedition，
        /// 但远征表没有匹配记录。v2 已改为单包原子提交，仍保留本自愈入口用于迁移。
        ///
        /// 只在确认无匹配时复位，绝不误解锁正在进行的合法远征：
        ///   - Bundle 有写屏障/故障时一步都不走 —— 那时 records 为空很可能只是
        ///     没读回来，误判会把在途远征全部解锁，而且改动也根本落不了盘；
        ///   - 匹配放宽到「id 命中」或「同一只崽的未结算记录」两条，宁可漏修不可误修；
        ///   - 非 OnExpedition 的崽只清残留的 lockedByExpeditionId，不动它的席位状态。
        /// </summary>
        internal static int ReconcileOrphanedExpeditionLocks()
        {
            int repaired = 0;
            try
            {
                if (!PetNestPersistenceAccess.CanStoreAll) return 0;

                string transactionError;
                if (!PetNestPersistenceAccess.BeginTransaction(out transactionError)) return 0;

                List<PetNestExpeditionRecord> records = Records;
                List<PetNestPetRecord> pets = PetNestService.Nest.pets;
                if (pets == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return 0;
                }

                for (int i = 0; i < pets.Count; i++)
                {
                    PetNestPetRecord pet = pets[i];
                    if (pet == null) continue;

                    bool claimsExpedition = pet.state == (int)PetNestPetState.OnExpedition
                        || !string.IsNullOrEmpty(pet.lockedByExpeditionId);
                    if (!claimsExpedition) continue;
                    if (HasMatchingExpedition(records, pet)) continue;

                    ModBehaviour.DevLog("[PetNest] [WARNING] 远征记录缺失，复位孤儿锁: pet="
                        + pet.id + ", state=" + pet.state
                        + ", lockedBy=" + (pet.lockedByExpeditionId ?? "<null>"));

                    if (pet.state == (int)PetNestPetState.OnExpedition)
                    {
                        pet.state = string.Equals(
                            pet.id, PetNestService.Nest.deployedPetId, StringComparison.Ordinal)
                            ? (int)PetNestPetState.Deployed
                            : (int)PetNestPetState.InNest;
                    }
                    pet.lockedByExpeditionId = null;
                    repaired++;
                }

                if (repaired > 0)
                {
                    string ignored;
                    CommitBoth(out ignored);
                }
                else PetNestPersistenceAccess.AbortTransaction();
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNest] 孤儿远征锁自愈失败: " + e.Message);
            }
            return repaired;
        }

        /// <summary>
        /// 远征表里是否还有这只崽对应的记录。匹配故意放宽（id 命中或同崽未结算记录），
        /// 漏修只是继续锁着，误修则会把在途远征凭空解锁。
        /// </summary>
        private static bool HasMatchingExpedition(
            List<PetNestExpeditionRecord> records, PetNestPetRecord pet)
        {
            if (records == null || pet == null) return false;
            for (int i = 0; i < records.Count; i++)
            {
                PetNestExpeditionRecord r = records[i];
                if (r == null) continue;
                if (!string.IsNullOrEmpty(pet.lockedByExpeditionId)
                    && string.Equals(r.id, pet.lockedByExpeditionId, StringComparison.Ordinal))
                {
                    return true;
                }
                if (!r.settled && string.Equals(r.petId, pet.id, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static PetNestExpeditionRecord FindRecordById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            List<PetNestExpeditionRecord> records = Records;
            for (int i = 0; i < records.Count; i++)
            {
                PetNestExpeditionRecord candidate = records[i];
                if (candidate != null && string.Equals(candidate.id, id, StringComparison.Ordinal))
                    return candidate;
            }
            return null;
        }

        /// <summary>
        /// 标记为已翻牌并移除记录。演出层放完动画后调，**不做任何 roll**。
        /// </summary>
        internal static bool MarkRevealed(PetNestExpeditionRecord record, out string failureReasonId)
        {
            failureReasonId = null;
            if (record == null)
            {
                failureReasonId = "record_missing";
                return false;
            }
            if (!record.settled)
            {
                failureReasonId = "not_settled";
                return false;
            }
            string recordId = record.id;
            if (!PetNestPersistenceAccess.BeginTransaction(out failureReasonId)) return false;
            PetNestExpeditionRecord candidate = FindRecordById(recordId);
            if (candidate == null)
            {
                PetNestPersistenceAccess.AbortTransaction();
                failureReasonId = "record_missing";
                return false;
            }
            candidate.revealed = true;
            // 翻牌展示与发奖债务解耦：有欠账时保留隐藏记录，补完后自动清除。
            if (candidate.rewardsGranted) Records.Remove(candidate);
            return CommitBoth(out failureReasonId);
        }

        /// <summary>已结算但还没翻牌的记录（回基地时弹翻牌用）。</summary>
        internal static List<PetNestExpeditionRecord> GetPendingReveals()
        {
            List<PetNestExpeditionRecord> pending = new List<PetNestExpeditionRecord>();
            List<PetNestExpeditionRecord> records = Records;
            for (int i = 0; i < records.Count; i++)
            {
                PetNestExpeditionRecord r = records[i];
                if (r != null && r.settled && !r.revealed) pending.Add(r);
            }
            return pending;
        }

        internal static bool HasPendingRewardDebt
        {
            get
            {
                List<PetNestExpeditionRecord> records = Records;
                for (int i = 0; i < records.Count; i++)
                {
                    PetNestExpeditionRecord r = records[i];
                    if (r != null && r.settled && !r.rewardsGranted) return true;
                }
                return false;
            }
        }

        #endregion

        #region 产出

        private static long RollCashReward(PetNestTripTier tier)
        {
            int min;
            int max;
            GetCashRange(tier, out min, out max);
            return UnityEngine.Random.Range(min, max + 1);
        }

        /// <summary>现金区间；外出卡面与结算共用一份。</summary>
        internal static void GetCashRange(PetNestTripTier tier, out int min, out int max)
        {
            switch (tier)
            {
                case PetNestTripTier.Medium: min = 1000; max = 2800; break;
                case PetNestTripTier.Long: min = 3500; max = 9000; break;
                default: min = 300; max = 800; break;
            }
        }

        /// <summary>
        /// 外出产出：同血脉遗魂 + 按档位的物品（长途另有小概率一枚遗种蛋）。
        ///
        /// 战利品候选来自 <see cref="BossRushQualityItemPool"/>——官方全表按品质随机、
        /// 过掉落黑名单、按品质缓存，与《鸭科夫日报》签到奖励**同一份实现同一份缓存**，
        /// 因此不猜物品 ID、不新增数据表。件数与品质在 PetNestTuning，置 0 即关掉这一档。
        ///
        /// 池暂时取不到候选（ItemAssetsCollection 未就绪）时**只跳过、不记欠账**：
        /// 记录里没有这一格，翻牌与补发都不会被一件抽不出来的奖励卡住。
        /// </summary>
        /// <summary>掷收获并写进记录；返回它叼回来的那件小东西（没有返回 0）。</summary>
        private static int RollLoot(PetNestExpeditionRecord record, PetNestPetRecord pet)
        {
            if (pet == null) return 0;

            PetNestTripTier tier = (PetNestTripTier)record.riskTier;
            PetNestService.AddSouls(pet.lineageKey, GetSoulReward(tier), false);

            // 它去过的地方叼回来的小东西（2026-12-09）：原版不值钱的小物件，跟着欠账游标照常补发
            int trinket = PickTrinket(record.destinationId);
            if (trinket > 0) AddLoot(record, trinket, 1);

            if (tier == PetNestTripTier.Long
                && UnityEngine.Random.value < PetNestTuning.OutingRelicEggChanceLong)
            {
                AddLoot(record, RelicEggConfig.TYPE_ID, 1);
            }

            int quality = GetLootQuality(tier);
            int count = GetLootCount(tier);
            if (quality <= 0 || count <= 0) return trinket;

            // 候选池按品质缓存，一次结算只查一次
            int[] candidates = BossRushQualityItemPool.GetCandidates(quality);
            if (candidates == null || candidates.Length <= 0)
            {
                ModBehaviour.DevLog("[PetNest] 远征战利品候选池为空（品质 "
                    + quality + "），本次只发现金与遗魂");
                return trinket;
            }
            for (int i = 0; i < count; i++)
            {
                AddLoot(record, candidates[UnityEngine.Random.Range(0, candidates.Length)], 1);
            }
            return trinket;
        }

        /// <summary>
        /// 目的地的小东西（编号与价值 2026-12-09 离线读 resources.assets 核过，单价 10–200）：
        /// 风暴海域 贝壳 1646 / 电线 337，酸雨废墟 胶带 765 / 绳子 87，极寒荒原 雪球 1351 / 虚化的羽毛 368。
        /// </summary>
        internal static int PickTrinket(string destinationId)
        {
            bool first = UnityEngine.Random.value < 0.5f;
            switch (destinationId)
            {
                case PetNestTuning.DestinationStormSea: return first ? 1646 : 337;
                case PetNestTuning.DestinationAcidRuins: return first ? 765 : 87;
                case PetNestTuning.DestinationFrozenWaste: return first ? 1351 : 368;
                case PetNestTuning.DestinationMyriad:
                    int keepsake = first ? BossRushItemIds.MyriadTassel : BossRushItemIds.MyriadWindowPaper;
                    return BossRushPacks.IsItemOn(keepsake) ? keepsake : 0;
                case PetNestTuning.DestinationMoonwatch:
                    // 仓库区的胶带卷、铜线和潮闸镇的潮苔各占三分之一。
                    // 拆分版：这些是百兽志材料，百兽志包没生效时不带（0 = 这趟没捡到小玩意）
                    int souvenir = UnityEngine.Random.Range(0, 3);
                    int material = souvenir < 2 ? BestiaryItemIds.Material(1, souvenir) : BestiaryItemIds.Material(4, 0);
                    return BossRushPacks.IsItemOn(material) ? material : 0;
                default: return 0;
            }
        }

        /// <summary>把一件战利品并进结果表；同一 typeId 合并计数，避免展开出一长串同名条目。</summary>
        private static void AddLoot(PetNestExpeditionRecord record, int typeId, int count)
        {
            if (record == null || typeId <= 0 || count <= 0) return;
            for (int i = 0; i < record.outcomeLootTypeIds.Count; i++)
            {
                if (record.outcomeLootTypeIds[i] != typeId) continue;
                if (i < record.outcomeLootCounts.Count)
                {
                    record.outcomeLootCounts[i] = record.outcomeLootCounts[i] + count;
                    return;
                }
            }
            record.outcomeLootTypeIds.Add(typeId);
            record.outcomeLootCounts.Add(count);
        }

        internal static int GetSoulReward(PetNestTripTier tier)
        {
            switch (tier)
            {
                case PetNestTripTier.Medium: return PetNestTuning.OutingSoulsMedium;
                case PetNestTripTier.Long: return PetNestTuning.OutingSoulsLong;
                default: return PetNestTuning.OutingSoulsShort;
            }
        }

        internal static int GetLootQuality(PetNestTripTier tier)
        {
            switch (tier)
            {
                case PetNestTripTier.Medium: return PetNestTuning.OutingLootQualityMedium;
                case PetNestTripTier.Long: return PetNestTuning.OutingLootQualityLong;
                default: return PetNestTuning.OutingLootQualityShort;
            }
        }

        internal static int GetLootCount(PetNestTripTier tier)
        {
            switch (tier)
            {
                case PetNestTripTier.Medium: return PetNestTuning.OutingLootCountMedium;
                case PetNestTripTier.Long: return PetNestTuning.OutingLootCountLong;
                default: return PetNestTuning.OutingLootCountShort;
            }
        }

        /// <summary>
        /// 发奖。**必须在结果落档之后调**：先持久化奖励债务，再调用官方经济/物品 API。
        /// 外部 API 与 Mod 存档无法组成原子事务，因此采用至少一次语义：极端崩溃窗口下
        /// 宁可重复一件，也绝不把尚未确认送达的奖励静默标记为已发。
        ///
        /// **按条目记账**：现金与战利品各有自己的账（cashGranted / grantedLootUnits），
        /// 每成功一格就立刻记账。返回 false 表示还有欠账，由 TryGrantPendingRewards
        /// 下次续发；正常重试不会重做已记账格子，只有“外部已送达、游标尚未落盘”这一
        /// 无法消除的崩溃窗口可能重复。
        /// 记账只改内存，落档由调用方在扫完一轮后统一 CommitBoth。
        /// </summary>
        private static bool GrantRewards(PetNestExpeditionRecord record, ref bool assetDeliveryStarted)
        {
            if (record == null) return true;
            bool complete = true;

            if (!record.cashGranted)
            {
                if (record.outcomeCash <= 0L)
                {
                    // 本来就没有现金产出：这一格没有欠账
                    record.cashGranted = true;
                }
                else
                {
                    bool ok = false;
                    try
                    {
                        // 官方 Add 在 Instance==null 时返回 false 而**不抛异常**，
                        // 丢弃返回值等于把"钱没发出去"当成发过了
                        IValidationRewardBackend validation = _validationRewardBackend;
                        assetDeliveryStarted = true;
                        ok = validation != null
                            ? validation.TryGrantCash(record.outcomeCash)
                            : EconomyManager.Money <= long.MaxValue - record.outcomeCash
                                && BossRushMoneyTransfer.TryAdd(record.outcomeCash, "PetNest");
                    }
                    catch (Exception e)
                    {
                        ModBehaviour.DevLog("[PetNest] 远征现金发放异常: " + e.Message);
                    }
                    if (ok) record.cashGranted = true;
                    else complete = false;
                }
            }

            try
            {
                int unit = 0;
                for (int i = 0; i < record.outcomeLootTypeIds.Count && complete; i++)
                {
                    int typeId = record.outcomeLootTypeIds[i];
                    int count = i < record.outcomeLootCounts.Count ? record.outcomeLootCounts[i] : 1;
                    for (int k = 0; k < count; k++)
                    {
                        // 游标之前的件数上一轮已经投出去了，绝不重投
                        if (unit < record.grantedLootUnits)
                        {
                            unit++;
                            continue;
                        }
                        IValidationRewardBackend validation = _validationRewardBackend;
                        bool itemGranted = validation != null
                            ? validation.TryGrantItem(typeId, record)
                            : GrantOneItem(typeId, record, ref assetDeliveryStarted);
                        if (!itemGranted)
                        {
                            complete = false;
                            break;
                        }
                        unit++;
                        record.grantedLootUnits = unit;
                    }
                }
            }
            catch (Exception e)
            {
                complete = false;
                ModBehaviour.DevLog("[PetNest] 远征战利品发放失败: " + e.Message);
            }

            return complete;
        }

        /// <summary>
        /// 投递一件战利品。只有成功送达才返回 true；身份缺失、实例化或盖章失败
        /// 都保留欠账，不能把缺少血脉的蛋伪装成已投递。
        /// </summary>
        private static bool GrantOneItem(int typeId, PetNestExpeditionRecord record, ref bool assetDeliveryStarted)
        {
            Item item = null;
            try
            {
                BossRushDynamicItemRegistry.EnsureRegistered(typeId);
                // 官方已知条目缺 prefab 时会生成非 null 的 FallbackItem 空壳；
                // 空壳不能消费持久奖励游标，资源恢复后必须还能补发真实物品。
                if (ItemAssetsCollection.GetPrefab(typeId) == null)
                {
                    ModBehaviour.DevLog("[PetNest] 远征战利品 prefab 未就绪，保留欠账: " + typeId);
                    return false;
                }
                item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null)
                {
                    // 可重试：注册表/资源可能只是这一刻还没就绪
                    ModBehaviour.DevLog("[PetNest] 远征战利品实例化失败，保留欠账待补发: " + typeId);
                    return false;
                }

                if (typeId == RelicEggConfig.TYPE_ID)
                {
                    string lineageKey = record.petLineageKey;
                    if (string.IsNullOrEmpty(lineageKey))
                    {
                        // 兼容尚未规范化的旧记录，只能回查原 petId；有快照时绝不覆盖。
                        PetNestPetRecord pet = PetNestService.TryGetPet(record.petId);
                        lineageKey = pet != null ? pet.lineageKey : null;
                        if (!string.IsNullOrEmpty(lineageKey)) record.petLineageKey = lineageKey;
                    }
                    if (string.IsNullOrEmpty(lineageKey) || !RelicEggConfig.TryStampLineage(item, lineageKey))
                    {
                        ModBehaviour.DevLog("[PetNest] 远征遗种蛋血脉缺失或盖章失败，保留欠账: " + record.id);
                        return false;
                    }
                }

                assetDeliveryStarted = true;
                ItemUtilities.SendToPlayer(item);
                item = null;
                return true;
            }
            catch (Exception e)
            {
                // 抛异常一律按"未送达"处理：宁可下次重发一件，也不当成已发把欠账抹掉
                ModBehaviour.DevLog("[PetNest] 远征物品发放失败: " + e.Message);
                return false;
            }
            finally
            {
                try
                {
                    if (item != null) item.DestroyTree();
                }
                catch (Exception)
                {
                    // 回收失败只丢引用
                }
            }
        }

        #endregion

        #region 落档

        /// <summary>
        /// 巢 / 远征 / 博物馆三分区的 v2 候选包原子提交。调用方必须先开启
        /// BeginTransaction，候选包一次编码、一次 Store，成功后才交换权威内存。
        /// </summary>
        private static bool CommitBoth(out string failureReasonId)
        {
            failureReasonId = null;

            // v2 单包：候选包一次编码、一次 Store，不再存在三个 key 的中途半成功。
            if (!PetNestPersistenceAccess.CanStoreAll)
            {
                failureReasonId = PetNestPersistenceAccess.HasAnyWriteBarrier
                    ? "save_write_barrier"
                    : "save_store_faulted";
                return false;
            }

            if (!PetNestPersistenceAccess.IsTransactionActive)
            {
                failureReasonId = "transaction_missing";
                return false;
            }

            if (!PetNestPersistenceAccess.CommitTransaction(out failureReasonId))
            {
                PetNestPersistenceAccess.AbortTransaction();
                if (string.IsNullOrEmpty(failureReasonId)) failureReasonId = "save_store_faulted";
                return false;
            }

            // best-effort：入队即视为已提交，落盘失败由协调器重试
            PetNestSaveCoordinator.RequestFlush();
            return true;
        }

        #endregion
    }
}
