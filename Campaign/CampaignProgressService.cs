// ============================================================================
// CampaignProgressService.cs - 鸭王征程状态机核心
// ============================================================================
// 唯一负责：章节状态推导、契约接取/放弃/交付、奖励发放、token 授予、解锁链推进。
// 存档只经 CampaignPersistence 入队，物理落盘只经 CampaignSaveCoordinator。
//
// 【状态推导而非状态存储】
//   存档里只存每章的 state 整数。「哪一章可接」是**推导**出来的：
//   前一章 Completed 则本章 Available。这样调整章节表（加章、改顺序）不需要迁移存档，
//   也不会出现「存了 Available 但前置其实没过」的自相矛盾状态。
//
// 【同时只能有一个进行中的契约】
//   六章分别指向不同模式，同时接两个会让局内 HUD 与目标采集互相打架。
//   TryAcceptContract 在已有进行中契约时直接拒绝。
//
// 【交付是补偿式事务】
//   发钱 → 用独立副本把 Completed/token/线索一次入队 → 发布运行时 token。
//   入队失败会原路撤回本次奖金；token 只在入队成功后发布且自身幂等，避免
//   「钱发了但状态仍待交付」造成重复领奖，也避免写失败时后山先行解锁。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Economy;

namespace BossRush
{
    /// <summary>战役进度服务。全静态：一次会话内只有一份进度状态。</summary>
    internal static class CampaignProgressService
    {
        #region 状态

        private static bool _initialized;

        /// <summary>本会话内「目标已达成、等交付」的章节缓存；权威状态同时落盘。</summary>
        private static string _readyToDeliverChapterId;
        // 目标终点可能只发生一次；入队失败后由本服务保留事实，不能随局内追踪一起清掉。
        private static string _pendingObjectiveChapterId;
        private static float _objectiveRetrySeconds;

        /// <summary>
        /// 「奖金已发但状态没写成功、且退款也失败」的章节。
        ///
        /// 那种情形下章节仍是 ReadyToDeliver，玩家可以再交付一次——奖金就发了两遍。
        /// 这个闩让重试只补写状态、跳过发钱。会话级：跨重启会丢，但触发它本身就要求
        /// 「写盘失败 **且** 退款失败」两个低概率事件同时发生，不值得为它加存档字段。
        /// </summary>
        private static string _cashPaidPendingChapterId;

        /// <summary>引导奖金的同一种闩：钱已发、交付事实没写上且退款也失败时，重试只补写事实。</summary>
        private static string _cashPaidPendingGuideId;

        #endregion

        #region 初始化

        /// <summary>
        /// 幂等初始化：读存档、把已授予 token 发布给跨系统契约。
        /// 必须在后山查询解锁状态之前完成，否则后山会看到 fail-closed 的空答案。
        /// </summary>
        internal static void EnsureInitialized()
        {
            if (_initialized) return;

            try
            {
                CampaignSaveData data = CampaignPersistence.Current;
                if (data == null) return;
                CampaignPersistence.PublishTokensToUnlockContract(data);
                _initialized = true;
            }
            catch (Exception e)
            {
                LogFailure("initialize", e);
            }
        }

        /// <summary>换槽 / 删档：丢弃会话态，下次访问重新从新槽推导。</summary>
        internal static void NotifySlotChanged()
        {
            _initialized = false;
            _readyToDeliverChapterId = null;
            _pendingObjectiveChapterId = null;
            _objectiveRetrySeconds = 0f;
            // 闩是按章节记的，换槽后章节含义变了，留着会让新槽第一次交付白拿不到钱
            _cashPaidPendingChapterId = null;
            _cashPaidPendingGuideId = null;
            try
            {
                CampaignObjectiveTracker.ResetSession();
                ModBehaviour.Instance?.CleanupCampaignFinalBoss(true);
                CampaignDialoguePlayer.InvalidatePlayback();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 换槽复位失败: " + e.Message);
            }
        }

        #endregion

        #region 状态查询

        /// <summary>
        /// 该章当前状态。推导规则：
        /// 存档里的 Completed / ReadyToDeliver / ContractActive 均为权威状态；
        /// 会话缓存只负责加速待交付查询，否则看前置章是否已完成。
        /// </summary>
        internal static CampaignChapterState GetState(string chapterId)
        {
            try
            {
                EnsureInitialized();
                CampaignChapterDef def = CampaignContentCatalog.GetChapter(chapterId);
                if (def == null) return CampaignChapterState.Locked;

                int stored = ReadStoredState(chapterId);
                if (stored == (int)CampaignChapterState.Completed) return CampaignChapterState.Completed;
                if (stored == (int)CampaignChapterState.ReadyToDeliver)
                {
                    _readyToDeliverChapterId = chapterId;
                    return CampaignChapterState.ReadyToDeliver;
                }

                if (string.Equals(_readyToDeliverChapterId, chapterId, StringComparison.Ordinal))
                {
                    return CampaignChapterState.ReadyToDeliver;
                }

                if (stored == (int)CampaignChapterState.ContractActive) return CampaignChapterState.ContractActive;

                return IsUnlockedByPrerequisite(def)
                    ? CampaignChapterState.Available
                    : CampaignChapterState.Locked;
            }
            catch (Exception e)
            {
                LogFailure("get_state", e);
                return CampaignChapterState.Locked;
            }
        }

        /// <summary>当前进行中（或待交付）的章节 ID；没有则返回 null。</summary>
        internal static string GetActiveChapterId()
        {
            try
            {
                EnsureInitialized();
                CampaignSaveData data = CampaignPersistence.Current;
                if (!string.IsNullOrEmpty(_readyToDeliverChapterId)) return _readyToDeliverChapterId;
                if (data == null || data.chapters == null) return null;
                for (int i = 0; i < data.chapters.Length; i++)
                {
                    CampaignChapterRecord record = data.chapters[i];
                    // 拆分版：玩法包没生效的章节不算「进行中」（它不登记、玩家看不到也交不了），免得挡住别的章；
                    // 存档里的状态原样留着，装回包后接着做
                    if (record == null || !ChapterPackOn(record.chapterId)) continue;
                    if (record.state == (int)CampaignChapterState.ReadyToDeliver)
                    {
                        _readyToDeliverChapterId = record.chapterId;
                        return record.chapterId;
                    }
                    if (record.state == (int)CampaignChapterState.ContractActive) return record.chapterId;
                }
                return null;
            }
            catch (Exception e)
            {
                LogFailure("get_active", e);
                return null;
            }
        }

        /// <summary>当前进行中契约指向的章节定义；没有则返回 null。</summary>
        internal static CampaignChapterDef GetActiveChapterDef()
        {
            string id = GetActiveChapterId();
            if (string.IsNullOrEmpty(id)) return null;
            return CampaignContentCatalog.GetChapter(id);
        }

        /// <summary>该线索是否已解锁。</summary>
        internal static bool IsClueUnlocked(string clueId)
        {
            try
            {
                if (string.IsNullOrEmpty(clueId)) return false;
                EnsureInitialized();
                CampaignSaveData data = CampaignPersistence.Current;
                if (data == null || data.unlockedClues == null) return false;
                for (int i = 0; i < data.unlockedClues.Length; i++)
                {
                    if (string.Equals(data.unlockedClues[i], clueId, StringComparison.Ordinal)) return true;
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool ChapterPackOn(string chapterId)
        {
            CampaignChapterDef def = CampaignContentCatalog.GetChapter(chapterId);
            return def == null || BossRushPacks.IsOn(CampaignContentCatalog.PackOfMode(def.Mode));
        }

        private static bool IsUnlockedByPrerequisite(CampaignChapterDef def)
        {
            if (def == null) return false;
            if (def.Order <= CampaignTuning.FirstChapter) return true;

            CampaignChapterDef previous = CampaignContentCatalog.GetChapterByOrder(def.Order - 1);
            if (previous == null) return false;
            if (ReadStoredState(previous.ChapterId) == (int)CampaignChapterState.Completed) return true;
            // 拆分版：前一章的玩法包没生效时跳过它（不发奖、不给设施 token），它自己的前一章过了就算过；
            // 装回包后那一章照常可接、可补做
            return !BossRushPacks.IsOn(CampaignContentCatalog.PackOfMode(previous.Mode)) && IsUnlockedByPrerequisite(previous);
        }

        private static int ReadStoredState(string chapterId)
        {
            try
            {
                CampaignSaveData data = CampaignPersistence.Current;
                if (data == null || data.chapters == null) return (int)CampaignChapterState.Locked;
                for (int i = 0; i < data.chapters.Length; i++)
                {
                    CampaignChapterRecord record = data.chapters[i];
                    if (record == null) continue;
                    if (string.Equals(record.chapterId, chapterId, StringComparison.Ordinal)) return record.state;
                }
                return (int)CampaignChapterState.Locked;
            }
            catch (Exception)
            {
                return (int)CampaignChapterState.Locked;
            }
        }

        #endregion

        #region 契约操作

        /// <summary>
        /// 接取契约。已有进行中契约、章节未解锁或已完成时拒绝并返回 false。
        /// </summary>
        internal static bool TryAcceptContract(string chapterId)
        {
            try
            {
                EnsureInitialized();
                if (GetState(chapterId) != CampaignChapterState.Available) return false;

                // 同时只能有一个：两个契约并行会让局内 HUD 与目标采集互相打架
                if (!string.IsNullOrEmpty(GetActiveChapterId())) return false;

                if (!WriteState(chapterId, CampaignChapterState.ContractActive)) return false;

                CampaignObjectiveTracker.InvalidateContractIdentity();
                CampaignObjectiveTracker.ResetSession();
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "已接取契约: " + chapterId);
                return true;
            }
            catch (Exception e)
            {
                LogFailure("accept", e);
                return false;
            }
        }

        /// <summary>放弃当前契约。章节回到可接取状态，无惩罚。</summary>
        internal static bool TryAbandonContract()
        {
            try
            {
                EnsureInitialized();
                string active = GetActiveChapterId();
                if (string.IsNullOrEmpty(active)) return false;
                if (GetState(active) != CampaignChapterState.ContractActive
                    || !string.IsNullOrEmpty(_pendingObjectiveChapterId)) return false;

                if (!WriteState(active, CampaignChapterState.Available)) return false;
                _readyToDeliverChapterId = null;

                CampaignObjectiveTracker.InvalidateContractIdentity();
                CampaignObjectiveTracker.ResetSession();
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "已放弃契约: " + active);
                return true;
            }
            catch (Exception e)
            {
                LogFailure("abandon", e);
                return false;
            }
        }

        /// <summary>
        /// 局内目标全部达成。把 ReadyToDeliver 落盘，但仍须回基地在杰夫的任务页主动交付；
        /// 这样重启不丢进度，也不会跳过剧情对话。
        /// </summary>
        internal static bool NotifyObjectivesSatisfied(string chapterId)
        {
            try
            {
                if (string.IsNullOrEmpty(chapterId)) return false;
                if (!string.Equals(GetActiveChapterId(), chapterId, StringComparison.Ordinal)) return false;
                // 已经是 ReadyToDeliver：本章早已上报成功，返回 true 让追踪器锁存，避免重复上报。
                if (string.Equals(_readyToDeliverChapterId, chapterId, StringComparison.Ordinal)) return true;

                bool firstAttempt = _pendingObjectiveChapterId == null;
                _pendingObjectiveChapterId = chapterId;
                if (!WriteState(chapterId, CampaignChapterState.ReadyToDeliver))
                {
                    // 写盘失败必须让调用方知道，否则 _notified 会锁死本局后续所有目标事件：
                    // 玩家打完了、章节没推进、还没有任何提示。
                    if (firstAttempt)
                    {
                        ModBehaviour.DevLog(CampaignTuning.LogPrefix
                            + "[ERROR] 契约目标达成写入失败，本局将继续重试: " + chapterId);
                        Duckov.UI.NotificationText.Push(L10n.T(
                            "契约进度还没存上，稍后会自动再试。",
                            "Couldn't save contract progress yet. It'll keep retrying."));
                    }
                    return false;
                }
                _pendingObjectiveChapterId = null;
                _readyToDeliverChapterId = chapterId;
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "契约目标已全部达成: " + chapterId);

                CampaignChapterDef def = CampaignContentCatalog.GetChapter(chapterId);
                string title = def != null ? L10n.T(def.TitleCN, def.TitleEN) : chapterId;
                ModBehaviour.Instance?.ShowMessage(
                    L10n.T("契约目标已完成：", "Contract objectives complete: ") + title
                    + L10n.T("　回基地找杰夫交付", "  Go see Jeff at base to hand it in"));
                return true;
            }
            catch (Exception e)
            {
                LogFailure("objectives_satisfied", e);
                return false;
            }
        }

        /// <summary>只重试已达成事实的入队；物理写盘仍完全归共享协调器。</summary>
        internal static void RetryPendingObjectives(float deltaTime)
        {
            if (_pendingObjectiveChapterId == null) return;
            _objectiveRetrySeconds += deltaTime;
            if (_objectiveRetrySeconds < 1f) return;
            _objectiveRetrySeconds = 0f;
            // 读取当前槽先触发共享 store 的漂移检测，不能把旧槽事实补到新槽。
            CampaignSaveData data = CampaignPersistence.Current;
            if (data == null || _pendingObjectiveChapterId == null
                || CampaignPersistence.HasWriteBarrier || CampaignPersistence.IsStoreFaulted) return;
            NotifyObjectivesSatisfied(_pendingObjectiveChapterId);
        }

        /// <summary>
        /// 交付契约：发钱 → 完成状态/token/线索同 payload 入队 → 发布运行时 token。
        /// 只有 ReadyToDeliver 状态可交付。
        /// </summary>
        internal static bool TryDeliver(string chapterId)
        {
            try
            {
                EnsureInitialized();
                if (GetState(chapterId) != CampaignChapterState.ReadyToDeliver) return false;

                CampaignChapterDef def = CampaignContentCatalog.GetChapter(chapterId);
                if (def == null) return false;

                // 先发钱：失败就整体中止，让玩家可以重试交付，而不是白丢奖励。
                // 但若上一次交付已经发过钱、只是状态没写成功且退款也失败（闩已置位），
                // 这次重试只补写状态，绝不再发第二遍。
                bool cashAlreadyPaid = string.Equals(
                    _cashPaidPendingChapterId, chapterId, StringComparison.Ordinal);
                if (def.RewardCash > 0 && !cashAlreadyPaid)
                {
                    if (!CampaignSaveCoordinator.TryPrepareCashReward()) return false;
                    // 通知里抛异常时钱已到账，也要上闩挡住第二次发放（BossRushMoneyTransfer 文件头）。
                    bool paid = BossRushMoneyTransfer.TryAdd(def.RewardCash, "Campaign");
                    if (!paid)
                    {
                        ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 奖金发放失败，交付中止: " + chapterId);
                        return false;
                    }
                    // 钱已经进玩家口袋：从这一刻起到状态写成功（或退款成功）之间，
                    // 任何重试都必须跳过发钱。
                    _cashPaidPendingChapterId = chapterId;
                }

                // 先把完成状态、token 与线索写进独立副本并入队。旧实现忽略这里的失败，
                // 会让章节保持 ReadyToDeliver，玩家下一次交付再次领到现金。
                if (!WriteStateAndRewards(chapterId, CampaignChapterState.Completed, def))
                {
                    bool refunded = def.RewardCash <= 0;
                    if (def.RewardCash > 0)
                    {
                        refunded = BossRushMoneyTransfer.TryDebit(def.RewardCash, true, true, "Campaign");
                    }
                    // 退款成功 = 玩家手里没有这笔钱了，下次交付要正常重新发；
                    // 退款失败 = 钱还在玩家手里，闩必须留着挡住第二次发放。
                    if (refunded) _cashPaidPendingChapterId = null;
                    ModBehaviour.DevLog(CampaignTuning.LogPrefix
                        + "[ERROR] 交付状态写入失败，奖金回滚=" + refunded + ": " + chapterId);
                    Duckov.UI.NotificationText.Push(refunded
                        ? L10n.T("这一行没记上账，奖金先收回了，等会儿再来交。",
                            "The ledger didn't take it, so the money was held back. Hand it in again in a bit.")
                        : L10n.T("这一行没记上账，但奖金已经到你手上了，别再交第二次。",
                            "The ledger didn't record it, but the money's already yours. Don't hand it in twice."));
                    return false;
                }

                // 数据已进入同一份战役 payload 后再发布运行时解锁事件；重复发布本身幂等。
                if (!string.IsNullOrEmpty(def.FacilityToken))
                {
                    CampaignFacilityUnlocks.TryGrant(def.FacilityToken);
                }

                _readyToDeliverChapterId = null;
                // 状态已落盘，这笔奖金正式结清，闩不再需要
                _cashPaidPendingChapterId = null;

                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "契约已交付: " + chapterId
                    + " 奖金=" + def.RewardCash);
                return true;
            }
            catch (Exception e)
            {
                LogFailure("deliver", e);
                return false;
            }
        }

        /// <summary>
        /// 一次性引导交付：与章节同一套补偿式发钱——先发钱（现金快照就绪才发），再写交付事实；
        /// 事实没写上就退款，退款也失败时闩住，重试只补写事实不再发钱。奖金为 0 时只写事实。
        /// </summary>
        internal static bool TryDeliverGuide(string guideId, int rewardCash)
        {
            try
            {
                if (CampaignGuideTable.Find(guideId) == null || CampaignPersistence.IsGuideCompleted(guideId)
                    || !CampaignPersistence.IsGuideExperienced(guideId)) return false;
                bool cashAlreadyPaid = string.Equals(_cashPaidPendingGuideId, guideId, StringComparison.Ordinal);
                if (rewardCash > 0 && !cashAlreadyPaid)
                {
                    if (!CampaignSaveCoordinator.TryPrepareCashReward()) return false;
                    bool paid = BossRushMoneyTransfer.TryAdd(rewardCash, "Campaign");
                    if (!paid) return false;
                    _cashPaidPendingGuideId = guideId;
                }
                if (!CampaignPersistence.TryAdvanceGuide(guideId, 3))
                {
                    bool refunded = rewardCash <= 0 || cashAlreadyPaid;
                    if (rewardCash > 0 && !cashAlreadyPaid)
                    {
                        refunded = BossRushMoneyTransfer.TryDebit(rewardCash, true, true, "Campaign");
                    }
                    if (refunded && !cashAlreadyPaid) _cashPaidPendingGuideId = null;
                    return false;
                }
                _cashPaidPendingGuideId = null;
                return true;
            }
            catch (Exception e)
            {
                LogFailure("guide_deliver", e);
                return false;
            }
        }

        #endregion

        #region 存档写入

        private static bool WriteState(string chapterId, CampaignChapterState state)
        {
            return WriteStateAndRewards(chapterId, state, null);
        }

        /// <summary>
        /// 写章节状态（并在交付时补写 token 与线索），入队后请求落盘。
        /// 落盘本身受基地场景闸约束，战斗中只入队、回基地补写。
        /// </summary>
        private static bool WriteStateAndRewards(
            string chapterId, CampaignChapterState state, CampaignChapterDef deliveredDef)
        {
            try
            {
                CampaignSaveData current = CampaignPersistence.Current;
                if (current == null) return false;
                CampaignSaveData data = CloneSaveData(current);

                List<CampaignChapterRecord> records = new List<CampaignChapterRecord>();
                bool found = false;
                if (data.chapters != null)
                {
                    for (int i = 0; i < data.chapters.Length; i++)
                    {
                        CampaignChapterRecord record = data.chapters[i];
                        if (record == null) continue;
                        if (string.Equals(record.chapterId, chapterId, StringComparison.Ordinal))
                        {
                            record.state = (int)state;
                            found = true;
                        }
                        records.Add(record);
                    }
                }
                if (!found)
                {
                    CampaignChapterRecord added = new CampaignChapterRecord();
                    added.chapterId = chapterId;
                    added.state = (int)state;
                    records.Add(added);
                }
                data.chapters = records.ToArray();

                if (deliveredDef != null)
                {
                    if (!string.IsNullOrEmpty(deliveredDef.FacilityToken))
                    {
                        data.grantedTokens = AppendUnique(data.grantedTokens, deliveredDef.FacilityToken);
                    }
                    if (!string.IsNullOrEmpty(deliveredDef.ClueId))
                    {
                        data.unlockedClues = AppendUnique(data.unlockedClues, deliveredDef.ClueId);
                    }
                }

                if (!CampaignPersistence.Store(data)) return false;
                CampaignSaveCoordinator.RequestFlush();
                return true;
            }
            catch (Exception e)
            {
                LogFailure("write_state", e);
                return false;
            }
        }

        internal static CampaignSaveData CloneSaveData(CampaignSaveData source)
        {
            CampaignSaveData copy = new CampaignSaveData();
            copy.schemaVersion = source.schemaVersion;
            copy.lastUpdatedTicks = source.lastUpdatedTicks;

            CampaignChapterRecord[] chapters = source.chapters ?? new CampaignChapterRecord[0];
            copy.chapters = new CampaignChapterRecord[chapters.Length];
            for (int i = 0; i < chapters.Length; i++)
            {
                CampaignChapterRecord record = chapters[i];
                if (record == null) continue;
                CampaignChapterRecord cloned = new CampaignChapterRecord();
                cloned.chapterId = record.chapterId;
                cloned.state = record.state;
                copy.chapters[i] = cloned;
            }
            copy.grantedTokens = source.grantedTokens != null
                ? (string[])source.grantedTokens.Clone() : new string[0];
            copy.unlockedClues = source.unlockedClues != null
                ? (string[])source.unlockedClues.Clone() : new string[0];
            // 一次性新内容引导与章节状态共用同一份 CampaignSaveData；章节推进复制快照时
            // 必须保留引导标记，否则玩家完成引导后交付章节会把它们静默抹掉。
            copy.completedGuides = source.completedGuides != null
                ? (string[])source.completedGuides.Clone() : new string[0];
            copy.acceptedGuides = source.acceptedGuides != null
                ? (string[])source.acceptedGuides.Clone() : new string[0];
            copy.experiencedGuides = source.experiencedGuides != null
                ? (string[])source.experiencedGuides.Clone() : new string[0];
            return copy;
        }

        private static string[] AppendUnique(string[] source, string value)
        {
            List<string> list = new List<string>();
            if (source != null)
            {
                for (int i = 0; i < source.Length; i++)
                {
                    if (string.IsNullOrEmpty(source[i])) continue;
                    if (string.Equals(source[i], value, StringComparison.Ordinal)) return source;
                    list.Add(source[i]);
                }
            }
            list.Add(value);
            return list.ToArray();
        }

        #endregion

        #region 诊断与清理

        private static void LogFailure(string stage, Exception e)
        {
            try
            {
                ModBehaviour.DevLog(CampaignTuning.LogPrefix + "[WARNING] 进度服务 "
                    + stage + " 异常: " + e.Message);
            }
            catch (Exception)
            {
                // 日志函数自身：这里再记日志会无限递归
            }
        }

        internal static void ResetStaticCaches()
        {
            _initialized = false;
            _readyToDeliverChapterId = null;
            _cashPaidPendingChapterId = null;
            _cashPaidPendingGuideId = null;
            _pendingObjectiveChapterId = null;
            _objectiveRetrySeconds = 0f;
        }

        #endregion
    }
}
