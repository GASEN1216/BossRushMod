// ============================================================================
// BestiaryLedger.cs - 百兽志两个存档键的门面：读写、击杀采集、落盘（P1）
// ============================================================================
// 存档：BossRush_Bestiary_v1（图鉴统计）与 BossRush_StormSurge_v1（世界阶段），各一个 BossRushSlotJsonStore（槽位烙印、
//   写屏障、回读核对、未知 schema 只读不覆盖都由共享实现保证）和一个 BossRushSaveCoordinatorEngine（只在基地物理落盘，
//   宿主销毁绕闸兜底）。编解码在 BestiarySaveCodec，记账规则在 BestiaryLedgerRules，这里只管「复制 → 改 → Store → 请求落盘」。
// 击杀：CollectKill 由 BestiaryRuntimeModule 的命名 handler 转进来（复用鸭皇图鉴那一个全局死亡订阅：订阅在
//   Utilities/PlayerLifecycleRuntimeHooks.cs，CodexKillCollector.OnGlobalDead 第一句转发；百兽志自己不订任何事件）。口径（2026-12-09 放宽）：主角或伙伴打倒的算；主角或伙伴
//   打中过的（习性层记 BestiaryMember.PlayerTouched），最后被怪、被环境补刀也算；从头到尾没碰过的、Mode H、基地、遗种巢随从都不算。被收回的成员直接销毁、不经死亡事件，天然不算。同一个角色实例只记一次。
//   联机时由房主按人分账（CoopBestiaryKills：打倒的和打中过的各记一只，队友的送到各自的存档，不占他们自己的「第一次打倒」）。
//   岚染 / 岚化由 BestiaryMember.Storm 标记（P6 刷岚染变种时置位），合计进 Kills、另记 StormKills。
// 生命周期（§4.6）：BestiaryRuntimeModule.OnAwake → EnsureSubscribed；每秒 Tick 重试被推迟的落盘；OnDestroy →
//   ShutdownOnHostDestroy（先落盘、再退订、再清缓存）。
// 战斗中不写盘：Store 只入队，回基地补写。全程 no-throw。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using Saves;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryLedger
    {
        /// <summary>去重集合的软上限（同鸭皇图鉴）：死过的角色不会再死，满了整表清空是安全的。</summary>
        private const int MaxCountedInstances = 512;

        private static readonly BossRushSlotJsonStore<BestiarySaveData> store =
            new BossRushSlotJsonStore<BestiarySaveData>(new BossRushSlotJsonStoreSpec<BestiarySaveData>
            {
                StorageKey = BestiarySaveData.StorageKey,
                SchemaVersion = BestiarySaveData.SchemaVersion,
                LogPrefix = BestiaryData.LogPrefix,
                DisplayName = "百兽志",
                Encode = BestiarySaveCodec.Encode,
                ReadSchemaVersion = BestiarySaveCodec.ReadSchemaVersion,
                Decode = BestiarySaveCodec.Decode,
                CreateDefault = BestiarySaveCodec.CreateDefault,
                BeforeStore = null,
                NotifySlotChanged = OnLedgerSlotChanged,
                BeforeCollectSaveData = BeforeCollectLedger,
                AfterPendingWriteFlushed = () => engine.NotifyPendingWriteFlushed(),
            });

        private static readonly BossRushSlotJsonStore<StormSurgeSaveData> surgeStore =
            new BossRushSlotJsonStore<StormSurgeSaveData>(new BossRushSlotJsonStoreSpec<StormSurgeSaveData>
            {
                StorageKey = StormSurgeSaveData.StorageKey,
                SchemaVersion = StormSurgeSaveData.SchemaVersion,
                LogPrefix = BestiaryData.LogPrefix,
                DisplayName = "岚潮世界阶段",
                Encode = BestiarySaveCodec.EncodeSurge,
                ReadSchemaVersion = BestiarySaveCodec.ReadSchemaVersion,
                Decode = BestiarySaveCodec.DecodeSurge,
                CreateDefault = BestiarySaveCodec.CreateDefaultSurge,
                BeforeStore = null,
                NotifySlotChanged = OnSurgeSlotChanged,
                BeforeCollectSaveData = null,
                AfterPendingWriteFlushed = () => surgeEngine.NotifyPendingWriteFlushed(),
            });

        private static readonly BossRushSaveCoordinatorEngine engine = new BossRushSaveCoordinatorEngine(new LedgerSource(), true);
        private static readonly BossRushSaveCoordinatorEngine surgeEngine = new BossRushSaveCoordinatorEngine(new SurgeSource(), true);

        private static Func<bool> bannerAssetCollector;
        private static bool issuingBanner;
        private static BossRushSaveCacheCheckpoint failedBannerWrite;

        private static readonly object countedLock = new object();
        /// <summary>已经记过的角色实例（CharacterMainControl.GetInstanceID）。存 int，不把销毁的角色钉在内存里。</summary>
        private static readonly HashSet<int> countedInstances = new HashSet<int>();

        #region 生命周期

        /// <summary>幂等订阅两个键的官方存档事件。BestiaryRuntimeModule.OnAwake 调。</summary>
        internal static void EnsureSubscribed()
        {
            store.EnsureSubscribed();
            surgeStore.EnsureSubscribed();
        }

        /// <summary>每秒一次：重试被推迟的落盘。没有推迟时 O(1) 早返（引擎保证）。</summary>
        internal static void Tick()
        {
            if (!issuingBanner && RestoreFailedBannerWrite()) engine.Tick();
            surgeEngine.Tick();
        }

        /// <summary>宿主销毁：先绕闸落盘一次，再退订、清缓存（顺序是硬约束，反过来会丢最后一批）。</summary>
        internal static void ShutdownOnHostDestroy()
        {
            try { if (!issuingBanner && RestoreFailedBannerWrite()) engine.TryFlushOnHostDestroy(); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "百兽志统计关停落盘失败: " + e.Message); }
            try { surgeEngine.TryFlushOnHostDestroy(); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "世界阶段关停落盘失败: " + e.Message); }
            ResetStaticCaches();
        }

        /// <summary>静态缓存重置（Mod 卸载 / 宿主重建）：引擎复位、两个键退订并清缓存与故障标记、去重集清空。</summary>
        internal static void ResetStaticCaches()
        {
            bannerAssetCollector = null;
            issuingBanner = false;
            failedBannerWrite = null;
            engine.Reset();
            surgeEngine.Reset();
            store.ResetAll();
            surgeStore.ResetAll();
            lock (countedLock) countedInstances.Clear();
        }

        /// <summary>切档 / 删档 / 槽位漂移：旧槽欠的落盘不拿新槽补，去重集也换。</summary>
        private static void OnLedgerSlotChanged()
        {
            bannerAssetCollector = null;
            issuingBanner = false;
            failedBannerWrite = null;
            engine.NotifySlotChanged();
            lock (countedLock) countedInstances.Clear();
        }

        private static void OnSurgeSlotChanged()
        {
            surgeEngine.NotifySlotChanged();
        }

        #endregion

        #region 只读

        /// <summary>当前槽位的百兽志统计（缓存引用，只读，别原地改）。每次写入都换新引用，面板靠引用比较刷新。</summary>
        internal static BestiarySaveData Data { get { return store.Current; } }

        /// <summary>当前槽位的世界阶段（缓存引用，只读）。</summary>
        internal static StormSurgeSaveData Surge { get { return surgeStore.Current; } }

        /// <summary>岚潮翻转那天的日报期号；没翻转或当时读不到期号为 -1（日报头条与 NPC 见闻读，BestiaryNews）。</summary>
        internal static int SurgeFlipDay
        {
            get
            {
                StormSurgeSaveData s = surgeStore.Current;
                return s != null && s.WorldStage >= 1 ? s.FlipDay : -1;
            }
        }

        /// <summary>0 = 原样，1 = 岚潮外溢。</summary>
        internal static int WorldStage
        {
            get
            {
                StormSurgeSaveData s = surgeStore.Current;
                return s != null ? s.WorldStage : 0;
            }
        }

        /// <summary>读到了不认识的或坏的百兽志统计：只读不写。</summary>
        internal static bool HasWriteBarrier { get { return store.HasWriteBarrier; } }
        internal static bool IsStoreFaulted { get { return store.IsStoreFaulted; } }
        internal static bool SurgeHasWriteBarrier { get { return surgeStore.HasWriteBarrier; } }
        internal static string LastError { get { return store.LastError ?? engine.LastError; } }

        internal static int Kills(string familyId) { return BestiaryLedgerRules.Kills(store.Current, familyId); }
        internal static int StormKills(string familyId) { return BestiaryLedgerRules.StormKills(store.Current, familyId); }

        /// <summary>打倒过没有（本体与岚染 / 岚化各算各的「第一次」）。</summary>
        internal static bool KilledFirst(string familyId, bool storm)
        {
            BestiarySaveData d = store.Current;
            return d != null && familyId != null && d.FirstKills.Contains(BestiaryLedgerRules.FirstKillKey(familyId, storm));
        }

        /// <summary>官方游戏日；读不到为 -1。地图版 Boss「一天一次」的专属掉落按它算。</summary>
        internal static int CurrentDay()
        {
            try { return GameClock.Instance != null ? (int)GameClock.Day : -1; }
            catch (Exception) { return -1; }
        }

        /// <summary>
        /// 日报期号（日报自己数的天，睡觉跳过的时间不算，和官方 GameClock 的天数对不上）；读不到为 -1。
        /// 巢穴主 / 稀有的当天小计与岚潮翻转日用它记，日报读「昨天」才和它的期号是同一天。
        /// </summary>
        internal static int ReportDay()
        {
            try
            {
                DailyReportData d = DailyReportService.Data;
                return d != null && d.DayIndex >= 1 ? d.DayIndex : -1;
            }
            catch (Exception) { return -1; }
        }

        #endregion

        #region 击杀采集

        /// <summary>
        /// 由 BestiaryRuntimeModule.OnGlobalDead 转进来。过滤序越便宜越靠前，组件查找压到后面；
        /// 失败一律静默（不拖垮官方死亡派发链）。
        /// </summary>
        internal static void CollectKill(Health target, DamageInfo info)
        {
            try
            {
                if (target == null || target.IsMainCharacterHealth) return;
                // Mode H 先排：ERROR 互换期间官方会把来源改写成主角（同鸭皇图鉴）。
                if (ModBehaviour.IsModeHRunInProgressSafe()) return;
                CharacterMainControl killer = info.fromCharacter;
                CharacterMainControl victim = target.TryGetCharacter();
                if (victim == null) return;
                BestiaryMember member = victim.GetComponent<BestiaryMember>();
                // 口径（2026-12-09）：主角或伙伴打倒的算；主角或伙伴打中过的（习性层记的 PlayerTouched），最后被怪、被环境补刀也算。
                bool byPlayerSide = killer != null && (killer.IsMainCharacter || PetNestCompanionAgent.IsCompanionHealth(killer.Health));
                bool touched = member != null && member.PlayerTouched;
                // 联机房主：队友打倒的也过这一关（一击打倒时 PlayerTouched 还没立，冠军之影又没有 BestiaryMember）；记给谁由下面的 Settle 分。
                if (!touched && CoopBestiaryKills.ByTeammate(killer)) touched = true;
                if (!byPlayerSide && !touched) return;
                // 钓出来的冠军之影（P9）不是家族，按同一套过滤记目录外 Boss 击杀；它没有 BestiaryMember（touched 恒假），只认凶手是主角或伙伴。
                string bossId = member == null ? BestiaryMapChampion.KillIdOf(victim) : null;
                if (bossId == null && (member == null || string.IsNullOrEmpty(member.FamilyId))) return;
                if (PetNestCompanionAgent.IsCompanionHealth(target)) return;
                if (!Team.IsEnemy(byPlayerSide ? killer.Team : Teams.player, victim.Team)) return;
                if (IsBaseLevel()) return;

                int victimId = victim.GetInstanceID();
                lock (countedLock)
                {
                    if (countedInstances.Count >= MaxCountedInstances) countedInstances.Clear();
                    if (!countedInstances.Add(victimId)) return;
                }
                if (bossId != null) { if (CoopBestiaryKills.Settle(null, killer, bossId, false)) RecordKill(bossId, false, BestiarySlot.Common); return; }
                BestiaryFamily family = BestiaryData.Catalog != null ? BestiaryData.Catalog.Family(member.FamilyId) : null;
                // 巢穴主裂出来的小块不算又打倒一只巢穴主。
                if (family != null && family.Slot == BestiarySlot.Lair && BestiaryEcology.IsBrood(member)) return;
                // 联机：打倒它的和打中过它的各记一只，队友的由房主送过去；Settle 为假表示本机这一只不记（单机恒为真）。
                if (!CoopBestiaryKills.Settle(member, killer, member.FamilyId, member.Storm)) return;
                RecordKill(member.FamilyId, member.Storm, family != null ? family.Slot : BestiarySlot.Common);
            }
            catch (Exception)
            {
                // 死亡派发链上静默
            }
        }

        /// <summary>
        /// 记一只。读不动或写屏障时什么都不做（宁可这一局不记，也不覆盖读不动的档）。
        /// first 为 false（联机队友收房主分来的）时不写「第一次打倒」，自己那次必掉蓝图还留着。
        /// </summary>
        internal static bool RecordKill(string familyId, bool storm, BestiarySlot slot, bool first = true)
        {
            BestiarySaveData next = BeginEdit();
            if (next == null || !BestiaryLedgerRules.RecordKill(next, familyId, storm, slot, ReportDay(), first)) return false;
            bool lit = !KilledFirst(familyId, storm); // 提交前读旧档：这一下是不是让图鉴条目第一次点亮
            // 不写「第一次打倒」的那条路改看击杀数，不然每一只都会响一声。
            if (!first && lit) lit = (storm ? StormKills(familyId) : Kills(familyId) - StormKills(familyId)) == 0;
            if (!Commit(next)) return false;
            if (lit) BestiaryHitFeel.PlayUi(); // 6.14「页签点亮」：一声磬，不震不停
            return true;
        }

        private static bool IsBaseLevel()
        {
            try { return LevelManager.Instance != null && LevelManager.Instance.IsBaseLevel; }
            catch (Exception) { return false; }
        }

        #endregion

        #region 给别的包的写入口（掉落、配方、旗帜、巢穴、岚潮）

        /// <summary>记下一次真实生成的家族掉落（页签「已见过的掉落」），同一次死亡最多提交一次。</summary>
        internal static bool RecordSeenDrops(string familyId, List<int> typeIds)
        {
            BestiarySaveData d = store.Current;
            if (d == null || !BestiarySaveCodec.ValidKey(familyId) || typeIds == null) return false;
            List<int> seen;
            d.SeenDrops.TryGetValue(familyId, out seen);
            BestiarySaveData next = null;
            bool changed = false;
            for (int i = 0; i < typeIds.Count; i++)
            {
                int typeId = typeIds[i];
                if (typeId <= 0 || (seen != null && seen.Contains(typeId))) continue;
                if (next == null) next = BeginEdit();
                if (next == null) return false;
                changed |= BestiaryLedgerRules.RecordSeenDrop(next, familyId, typeId);
            }
            return changed && Commit(next);
        }

        /// <summary>捡到过这种百兽志材料（配方解锁按它）。</summary>
        internal static bool MarkMaterialSeen(int typeId)
        {
            BestiarySaveData d = store.Current;
            if (d == null || d.SeenMaterials.Contains(typeId)) return false;
            BestiarySaveData next = BeginEdit();
            return next != null && BestiaryLedgerRules.AddId(next.SeenMaterials, typeId) && Commit(next);
        }

        /// <summary>在工作台录入过这张蓝图。</summary>
        internal static bool MarkBlueprintRecorded(int typeId)
        {
            BestiarySaveData d = store.Current;
            if (d == null || d.RecordedBlueprints.Contains(typeId)) return false;
            BestiarySaveData next = BeginEdit();
            return next != null && BestiaryLedgerRules.AddId(next.RecordedBlueprints, typeId) && Commit(next);
        }

        internal static bool CanIssueBanner()
        {
            return IsBaseLevel() && !issuingBanner && RestoreFailedBannerWrite()
                && store.Current != null && !store.HasWriteBarrier && !store.IsStoreFaulted
                && !store.HasPendingWrite && !engine.HasDeferredFlush && OfficialQuestItems.CanCollectAssets(false);
        }

        /// <summary>基地中投递一面旗，并在同一次物理保存中写入资产与已领取标记。</summary>
        internal static bool TryIssueBanner(string familyId, Item item, out bool stored)
        {
            stored = false;
            if (item == null || !CanIssueBanner()) return false;
            int slot = SavesSystem.CurrentSlot;
            BestiarySaveData before = store.Current;
            BestiarySaveData next = BeginEdit();
            if (next == null || !BestiaryLedgerRules.AddKey(next.BannersIssued, familyId)) return false;

            BossRushSaveCacheCheckpoint checkpoint;
            try { checkpoint = new BossRushSaveCacheCheckpoint(BestiarySaveData.StorageKey, BestiaryData.LogPrefix); }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "旗帜保存准备失败: " + e.Message);
                return false;
            }

            OfficialQuestRewardReservation delivery = null;
            bool saved = false;
            issuingBanner = true;
            try
            {
                bannerAssetCollector = OfficialQuestItems.AssetCollector(false);
                string error;
                if (!OfficialQuestItems.TryGive(new List<Item> { item }, false, out delivery, out error)) return false;
                if (SavesSystem.CurrentSlot != slot || !ReferenceEquals(before, store.Current) || !issuingBanner) return false;
                stored = item == null || !ItemUtilities.IsInPlayerCharacter(item);
                if (!store.Store(next) || !engine.RequestFlush(out error, true)) return false;
                delivery.Commit();
                saved = true;
                return true;
            }
            finally
            {
                try { if (delivery != null) delivery.Dispose(); }
                finally
                {
                    bannerAssetCollector = null;
                    if (!saved && issuingBanner && SavesSystem.CurrentSlot == slot)
                    {
                        engine.Reset();
                        failedBannerWrite = checkpoint;
                        RestoreFailedBannerWrite();
                        store.ResetAll();
                        store.EnsureSubscribed();
                    }
                    issuingBanner = false;
                }
            }
        }

        private static bool BeforeCollectLedger()
        {
            return !issuingBanner && RestoreFailedBannerWrite();
        }

        private static bool RestoreFailedBannerWrite()
        {
            if (failedBannerWrite == null) return true;
            if (!failedBannerWrite.Restore()) return false;
            failedBannerWrite = null;
            return true;
        }

        /// <summary>发现了这个巢穴点（巢穴点 id，如 gz_lair_scrapyard）。</summary>
        internal static bool MarkLairDiscovered(string lairFamilyId)
        {
            BestiarySaveData d = store.Current;
            if (d == null || lairFamilyId == null || d.DiscoveredLairs.Contains(lairFamilyId)) return false;
            BestiarySaveData next = BeginEdit();
            return next != null && BestiaryLedgerRules.AddKey(next.DiscoveredLairs, lairFamilyId) && Commit(next);
        }

        /// <summary>见过这种小动物（P9，图鉴「小动物」栏）。已记过、读不动或写屏障返回 false。</summary>
        internal static bool MarkCritterSeen(string critterId)
        {
            BestiarySaveData d = store.Current;
            if (d == null || critterId == null || d.SeenCritters.Contains(critterId)) return false;
            BestiarySaveData next = BeginEdit();
            return next != null && BestiaryLedgerRules.AddKey(next.SeenCritters, critterId) && Commit(next);
        }

        /// <summary>在地图里打倒过龙裔遗族（焚天龙皇的前置）。</summary>
        internal static bool MarkDescendantSlain()
        {
            BestiarySaveData d = store.Current;
            if (d == null || d.DescendantSlainInMap) return false;
            BestiarySaveData next = BeginEdit();
            if (next == null) return false;
            next.DescendantSlainInMap = true;
            return Commit(next);
        }

        /// <summary>这只地图版 Boss 今天发过专属掉落没有（稳定 Boss id）。</summary>
        internal static bool MapBossRewardedToday(string bossId)
        {
            return BestiaryLedgerRules.MapBossRewardedOn(store.Current, bossId, CurrentDay());
        }

        /// <summary>写屏障或读不到游戏日时，只发补偿品。当天发过与账本不可用都不再掷专属物。</summary>
        internal static bool CanAwardMapBossReward(string bossId, int day, BestiarySaveData source)
        {
            BestiarySaveData d = store.Current;
            return ReferenceEquals(d, source) && !issuingBanner && failedBannerWrite == null && !store.HasWriteBarrier && !store.IsStoreFaulted
                && BestiaryLedgerRules.CanRecordMapBossReward(d, bossId, day);
        }

        /// <summary>记下今天成功发了专属掉落（掷了没出不调）。</summary>
        internal static bool RecordMapBossReward(string bossId, int day, BestiarySaveData source)
        {
            BestiarySaveData next = CanAwardMapBossReward(bossId, day, source) ? BeginEdit() : null;
            return next != null && BestiaryLedgerRules.RecordMapBossReward(next, bossId, day) && Commit(next);
        }

        /// <summary>巢穴信物用过、待生效 / 生效后清掉。</summary>
        internal static bool SetLairTokenPending(bool pending)
        {
            BestiarySaveData d = store.Current;
            if (d == null || d.LairTokenPending == pending) return false;
            BestiarySaveData next = BeginEdit();
            if (next == null) return false;
            next.LairTokenPending = pending;
            return Commit(next);
        }

        /// <summary>世界阶段 0 → 1（岚潮外溢）。已经翻过、读不动或写屏障返回 false。没有写回 0 的入口。</summary>
        internal static bool TryFlipWorldStage(string mainSceneId)
        {
            StormSurgeSaveData current = surgeStore.Current;
            if (current == null || current.WorldStage != 0 || surgeStore.HasWriteBarrier || surgeStore.IsStoreFaulted) return false;
            StormSurgeSaveData next = BestiarySaveCodec.CloneSurge(current);
            if (!BestiaryLedgerRules.FlipWorldStage(next, ReportDay(), mainSceneId)) return false;
            if (!surgeStore.Store(next)) return false;
            string error;
            surgeEngine.RequestFlush(out error);
            return true;
        }

        #endregion

        #region 复制 → 改 → Store

        /// <summary>可写时返回当前统计的深拷贝；写屏障、故障或读不动时返回 null。</summary>
        private static BestiarySaveData BeginEdit()
        {
            BestiarySaveData current = store.Current;
            if (current == null || issuingBanner || failedBannerWrite != null || store.HasWriteBarrier || store.IsStoreFaulted) return null;
            return BestiarySaveCodec.Clone(current);
        }

        /// <summary>入队并请求落盘（非基地推迟到回基地，由 Tick 重试）。</summary>
        private static bool Commit(BestiarySaveData next)
        {
            if (!store.Store(next)) return false;
            string error;
            engine.RequestFlush(out error);
            return true;
        }

        #endregion

        #region 引擎数据源

        private sealed class LedgerSource : IBossRushSaveBatchSource
        {
            public string LogPrefix { get { return BestiaryData.LogPrefix; } }
            public bool HasPendingWrite { get { return store.HasPendingWrite; } }
            public bool IsStoreFaulted { get { return store.IsStoreFaulted; } }
            public bool HasSnapshotObligation { get { return bannerAssetCollector != null; } }
            public string LastError { get { return store.LastError; } }
            public bool CollectSnapshot(out string error)
            {
                error = null;
                if (bannerAssetCollector == null || bannerAssetCollector()) return true;
                error = "bestiary_banner_assets_unavailable";
                return false;
            }
            public bool FlushPending() { return store.FlushPending(); }
            public void OnPhysicalSaveSucceeded() { }
        }

        private sealed class SurgeSource : IBossRushSaveBatchSource
        {
            public string LogPrefix { get { return BestiaryData.LogPrefix; } }
            public bool HasPendingWrite { get { return surgeStore.HasPendingWrite; } }
            public bool IsStoreFaulted { get { return surgeStore.IsStoreFaulted; } }
            public bool HasSnapshotObligation { get { return false; } }
            public string LastError { get { return surgeStore.LastError; } }
            public bool CollectSnapshot(out string error) { error = null; return true; }
            public bool FlushPending() { return surgeStore.FlushPending(); }
            public void OnPhysicalSaveSucceeded() { }
        }

        #endregion

#if BOSSRUSH_DEV
        #region F3 全自动验收（Dev 构建；两个写入口第一句过写入门，只在专用测试档上）

        // 整轮验收保存两个键的原文，区分不存在与已存在，保留未知的附加字段。
        internal static bool DevCaptureAutotestRaw(out string ledger, out string surge, out string error)
        {
            ledger = null;
            surge = null;
            if (!F3GameplayValidationRunner.AutotestWriteAllowed(out error)) return false;
            if (DevEncodeCurrent() == null || DevEncodeSurge() == null || store.HasWriteBarrier || surgeStore.HasWriteBarrier
                || store.IsStoreFaulted || surgeStore.IsStoreFaulted)
            {
                error = "bestiary_save_unreadable";
                return false;
            }
            if (!DevAutotestLedgerFlush(out error) || !DevAutotestSurgeFlush(out error)) return false;
            ledger = ReadAutotestRaw(BestiarySaveData.StorageKey);
            surge = ReadAutotestRaw(StormSurgeSaveData.StorageKey);
            return true;
        }

        internal static bool DevRestoreAutotestRaw(string ledger, string surge, out string error)
        {
            if (!F3GameplayValidationRunner.AutotestWriteAllowed(out error)) return false;
            if (!IsBaseLevel() || SavesSystem.IsSaving) { error = "bestiary_restore_requires_idle_base"; return false; }
            if ((!string.IsNullOrEmpty(ledger) && BestiarySaveCodec.Decode(ledger) == null)
                || (!string.IsNullOrEmpty(surge) && BestiarySaveCodec.DecodeSurge(surge) == null))
            {
                error = "bestiary_snapshot_unreadable";
                return false;
            }

            try
            {
                // 扔掉验收产生的延迟写入，避免恢复后旧 pending 再次覆盖快照。
                engine.Reset();
                surgeEngine.Reset();
                store.ResetForSlotChange();
                surgeStore.ResetForSlotChange();
                bool ledgerOk = RestoreAutotestRaw(BestiarySaveData.StorageKey, ledger);
                bool surgeOk = RestoreAutotestRaw(StormSurgeSaveData.StorageKey, surge);
                if (ledgerOk && surgeOk) { error = "bestiary_ledger_and_surge_readback_ok"; return true; }
                error = "bestiary_restore_readback:ledger=" + ledgerOk + ",surge=" + surgeOk;
                return false;
            }
            catch (Exception e)
            {
                error = "bestiary_restore_threw:" + e.GetType().Name;
                return false;
            }
        }

        private static bool IsBestiaryAutotestKey(string key)
        {
            return key == BestiarySaveData.StorageKey || key == StormSurgeSaveData.StorageKey;
        }

        private static string ReadAutotestRaw(string key)
        {
            if (!IsBestiaryAutotestKey(key)) throw new ArgumentException("unexpected_bestiary_snapshot_key", nameof(key));
            return SavesSystem.KeyExisits(key) ? SavesSystem.Load<string>(key) : null;
        }

        private static bool RestoreAutotestRaw(string key, string raw)
        {
            string reason;
            if (!F3GameplayValidationRunner.AutotestWriteAllowed(out reason) || !IsBestiaryAutotestKey(key)) return false;
            if (string.IsNullOrEmpty(raw))
            {
                // 专用测试档的这个 Mod 键在快照时不存在。只清官方内存缓存中的这一个键。
                if (SavesSystem.KeyExisits(key))
                    ES3.DeleteKey(key, new ES3Settings(SavesSystem.CurrentFilePath, ES3.Location.Cache));
                return !SavesSystem.KeyExisits(key);
            }
            if (!string.Equals(ReadAutotestRaw(key), raw, StringComparison.Ordinal)) SavesSystem.Save<string>(key, raw);
            return string.Equals(ReadAutotestRaw(key), raw, StringComparison.Ordinal);
        }

        /// <summary>当前统计的规范编码（快照用）。读不动返回 null。</summary>
        internal static string DevEncodeCurrent()
        {
            BestiarySaveData d = store.Current;
            return d == null ? null : BestiarySaveCodec.Encode(d);
        }

        /// <summary>把待写的统计写进官方存档缓存（SavesSystem.Save，回读核对由共享实现做），不物理落盘（物理落盘仍归引擎、回基地才做）。</summary>
        internal static bool DevAutotestLedgerFlush(out string error)
        {
            if (!F3GameplayValidationRunner.AutotestWriteAllowed(out error)) return false;
            if (!store.HasPendingWrite) return true;
            if (store.FlushPending()) return true;
            error = store.LastError ?? "flush_failed";
            return false;
        }

        /// <summary>从官方存档缓存读回这个键的原文；没有这个键返回 null。</summary>
        internal static string DevReadSavedRaw()
        {
            try { return SavesSystem.KeyExisits(BestiarySaveData.StorageKey) ? SavesSystem.Load<string>(BestiarySaveData.StorageKey) : null; }
            catch (Exception) { return null; }
        }

        /// <summary>按快照原文整份换回（快照为 null 表示开跑前没有这个键，换回默认值）。走 Store，过写屏障。</summary>
        internal static bool DevAutotestLedgerRestore(string snapshotJson, out string error)
        {
            if (!F3GameplayValidationRunner.AutotestWriteAllowed(out error)) return false;
            BestiarySaveData restored = snapshotJson == null ? BestiarySaveCodec.CreateDefault() : BestiarySaveCodec.Decode(snapshotJson);
            if (restored == null) { error = "snapshot_not_decodable"; return false; }
            if (store.HasWriteBarrier || store.IsStoreFaulted) { error = "ledger_write_barrier"; return false; }
            if (!store.Store(restored)) { error = store.LastError ?? "store_refused"; return false; }
            engine.RequestFlush(out error);
            error = null;
            return true;
        }

        /// <summary>世界阶段的规范编码（P6 岚潮验收的快照）。读不动返回 null。</summary>
        internal static string DevEncodeSurge()
        {
            StormSurgeSaveData s = surgeStore.Current;
            return s == null ? null : BestiarySaveCodec.EncodeSurge(s);
        }

        /// <summary>从官方存档缓存读回世界阶段键的原文；没有这个键返回 null。</summary>
        internal static string DevReadSurgeSavedRaw()
        {
            try { return SavesSystem.KeyExisits(StormSurgeSaveData.StorageKey) ? SavesSystem.Load<string>(StormSurgeSaveData.StorageKey) : null; }
            catch (Exception) { return null; }
        }

        /// <summary>把待写的世界阶段写进官方存档缓存（回读核对由共享实现做），不物理落盘（物理落盘仍归引擎、回基地才做）。</summary>
        internal static bool DevAutotestSurgeFlush(out string error)
        {
            if (!F3GameplayValidationRunner.AutotestWriteAllowed(out error)) return false;
            if (!surgeStore.HasPendingWrite) return true;
            if (surgeStore.FlushPending()) return true;
            error = surgeStore.LastError ?? "flush_failed";
            return false;
        }

        /// <summary>
        /// 岚潮验收收尾（计划 13.9「岚潮 0 → 1 在测试档上写一次、读回，再按快照还原」）：按开跑前的快照原文整份换回世界阶段。
        /// 这是世界阶段在 Dev 构建里唯一能回到快照的入口：第一句过写入门（专用测试档、这一轮正在跑），只认快照原文或默认值，走 Store、过写屏障。
        /// StormSurgeIrreversibleGuard 钉它只在 #if BOSSRUSH_DEV 里、只有这一处；check_dll_identifiers 钉正式构建里没有这个名字。
        /// </summary>
        internal static bool DevAutotestSurgeRestore(string snapshotJson, out string error)
        {
            if (!F3GameplayValidationRunner.AutotestWriteAllowed(out error)) return false;
            StormSurgeSaveData restored = snapshotJson == null ? BestiarySaveCodec.CreateDefaultSurge() : BestiarySaveCodec.DecodeSurge(snapshotJson);
            if (restored == null) { error = "snapshot_not_decodable"; return false; }
            if (surgeStore.HasWriteBarrier || surgeStore.IsStoreFaulted) { error = "surge_write_barrier"; return false; }
            if (!surgeStore.Store(restored)) { error = surgeStore.LastError ?? "store_refused"; return false; }
            surgeEngine.RequestFlush(out error);
            error = null;
            return true;
        }

        /// <summary>F3 读数：两键的屏障、故障、待写与推迟落盘。</summary>
        internal static string DevDescribe()
        {
            BestiarySaveData d = store.Current;
            StormSurgeSaveData s = surgeStore.Current;
            int families = d != null ? d.Kills.Count : 0, total = 0;
            if (d != null) foreach (KeyValuePair<string, int> pair in d.Kills) total += pair.Value;
            return "ledger families=" + families + " kills=" + total + " barrier=" + store.HasWriteBarrier + " faulted=" + store.IsStoreFaulted
                + " pending=" + store.HasPendingWrite + " deferred=" + engine.HasDeferredFlush + " error=" + (LastError ?? "none")
                + " | surge stage=" + (s != null ? s.WorldStage : -1) + " barrier=" + surgeStore.HasWriteBarrier;
        }

        #endregion
#endif
    }
}
