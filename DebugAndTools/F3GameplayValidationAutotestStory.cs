#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestStory.cs - 全自动实机验收：剧情快照、阶段推进、还原与记账（Dev 构建）
// ============================================================================
// 这一轮会写专用测试档的天空岛剧情与背包，所以四件事必须成对：
//   1. **快照在第一次写入之前取**：出发之前在基地读剧情存档原文、官方图鉴里已点亮的见闻、岛上物品件数、金钱、语言、强制夜里、时间流速，
//      写进存档键 BossRush_Validation_AutotestSnapshot_v1（崩溃后下次回基地据它恢复）并落一份 story_snapshot.json。
//   2. **阶段推进只走合法入口**：清空 / 还原走 SkyIslandStoryService.DevAutotestReplace（共享 store 的写屏障照常生效），
//      其余是 RecordEncounterCleared / TryApply / RecordNote——与玩家在岛上做同一件事时是同一条代码。
//   3. **还原在收尾阶段做、在 CompleteSession（RunSession 的 finally）里再兜一次**：岛上先经活的 store 还原，回基地后读回核对，
//      不一致再经一份临时门面还原并读回；读回一致才清掉快照键。
//   4. **记账**：发给测试用的岛上物品按件数差收回（只收多出来的、不补少了的）；金钱只记变化不改。
// 任何写入之前先过 AutotestWriteAllowed（Dev + 专用测试档 + 自动验收正在跑或正在做崩溃恢复）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Economy;
using Duckov.NoteIndexs;
using ItemStatsSystem;
using Saves;
using SodaCraft.Localizations;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        private const string AutotestSnapshotKey = "BossRush_Validation_AutotestSnapshot_v1";

        /// <summary>记账范围：天空岛全部物品（纪念品、材料、耗材、工具）。验收只会发、会触发发放的就是这些。</summary>
        private static readonly int[] AutotestLedgerTypeIds =
        {
            BossRushItemIds.SkyIslandHomecomingBadge, BossRushItemIds.SkyIslandWindeaterCore, BossRushItemIds.SkyIslandWindVaneCompass,
            BossRushItemIds.SkyIslandHomecomingBento, BossRushItemIds.SkyIslandStarmossSalve, BossRushItemIds.SkyIslandCloudmossFiber,
            BossRushItemIds.SkyIslandGreenearSheaf, BossRushItemIds.SkyIslandDriftwood, BossRushItemIds.SkyIslandBrassScrap,
            BossRushItemIds.SkyIslandWindcrystalShard, BossRushItemIds.SkyIslandStardust, BossRushItemIds.SkyIslandQinglanWindcrystal,
            BossRushItemIds.SkyIslandWindLantern, BossRushItemIds.SkyIslandWindwardIncense, BossRushItemIds.SkyIslandQinglanCharm,
            BossRushItemIds.SkyIslandCloudmossVeil, BossRushItemIds.SkyIslandGnatZapper, BossRushItemIds.SkyIslandSmokeFan,
        };

        private static IEnumerable<int> AutotestSnapshotItemIds(AutotestSnapshot snapshot)
        {
            foreach (int id in AutotestLedgerTypeIds) yield return id;
            if (snapshot.HasBestiary)
                for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++) yield return id;
        }

        private sealed class AutotestSnapshot
        {
            internal string RunId;
            internal int Slot;
            internal bool RawExists;
            internal string Raw;
            internal SkyIslandStoryData Data;
            internal readonly List<string> OfficialUnlocked = new List<string>();
            internal readonly Dictionary<int, int> Items = new Dictionary<int, int>();
            internal long Money;
            internal SystemLanguage Language;
            internal bool ForceNight;
            internal float TimeScale;
            internal bool BufferCountsIncluded;
            internal bool HasBestiary;
            internal int BestiaryBaitLimit;
            internal string BestiaryLedgerRaw, BestiarySurgeRaw;
        }

        /// <summary>崩溃恢复进行中：写入门在没有运行中验收时也放行（仍要求专用测试档）。</summary>
        private static bool _autotestRecovering;
        private int _autotestRecoveryCheckedSlot = int.MinValue;
        private float _autotestRecoveryRetryAt;

        #region 快照

        private bool TakeAutotestSnapshot(out string metrics, out string reason)
        {
            metrics = string.Empty;
            reason = null;
            if (_autotest == null) { reason = "autotest_not_running"; return false; }
            // 写入门要求快照已落盘；取快照这一次（写快照键）是唯一的例外。
            _autotest.Snapshotting = true;
            try { return TakeAutotestSnapshotCore(ref metrics, out reason); }
            finally { _autotest.Snapshotting = false; }
        }

        private bool TakeAutotestSnapshotCore(ref string metrics, out string reason)
        {
            if (!AutotestWriteAllowed(out reason)) return false;
            if (!IsBaseScene()) { reason = "not_in_base"; return false; }
            if (SkyIslandSessionOrNull() != null || SkyIslandStorySaveRecovery.IsPending()) { reason = "island_story_still_open"; return false; }
            if (SavesSystem.IsSaving) { reason = "saves_system_busy"; return false; }
            try
            {
                if (SavesSystem.KeyExisits(AutotestSnapshotKey) && !string.IsNullOrEmpty(SavesSystem.Load<string>(AutotestSnapshotKey)))
                {
                    // 上一轮没还原成的快照还在：先按它还原。绝不能拿当前状态（可能是上一轮推进到一半的阶段）覆盖它。
                    string recovered;
                    if (!TryRecoverAutotestSnapshot(out recovered)) { reason = "previous_snapshot_not_restored:" + recovered; return false; }
                    metrics = "previous_snapshot=" + recovered + ",";
                }
                var snapshot = new AutotestSnapshot { RunId = _runId, Slot = SavesSystem.CurrentSlot, BufferCountsIncluded = true };
                snapshot.RawExists = SavesSystem.KeyExisits(SkyIslandStoryRules.StorageKey);
                snapshot.Raw = snapshot.RawExists ? SavesSystem.Load<string>(SkyIslandStoryRules.StorageKey) : null;
                snapshot.Data = snapshot.RawExists ? SkyIslandStoryCodec.Decode(snapshot.Raw) : SkyIslandStoryRules.CreateDefault();
                if (snapshot.Data == null)
                {
                    // 读不动的记录经 store 只能进写屏障、写不回原样：这种档不拿来推进阶段。
                    reason = "story_record_unreadable_refuse_to_stage";
                    return false;
                }
                snapshot.HasBestiary = _autotest.IncludeBestiarySnapshot;
                if (snapshot.HasBestiary
                    && !BestiaryLedger.DevCaptureAutotestRaw(out snapshot.BestiaryLedgerRaw, out snapshot.BestiarySurgeRaw, out reason)) return false;
                snapshot.OfficialUnlocked.AddRange(CollectOfficialSkyNotes());
                foreach (int typeId in AutotestSnapshotItemIds(snapshot))
                {
                    string where;
                    snapshot.Items[typeId] = CountOwnedItems(typeId, out where);
                    if (where.IndexOf("error", StringComparison.Ordinal) >= 0 || where.IndexOf("n/a", StringComparison.Ordinal) >= 0)
                        throw new InvalidOperationException("snapshot_item_count_unavailable:" + where);
                }
                snapshot.Money = EconomyManager.Money;
                snapshot.Language = LocalizationManager.CurrentLanguage;
                snapshot.ForceNight = SkyIslandNight.DevForceNight;
                snapshot.TimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                string json = EncodeAutotestSnapshot(snapshot);
                SavesSystem.Save<string>(AutotestSnapshotKey, json);
                if (!string.Equals(SavesSystem.Load<string>(AutotestSnapshotKey), json, StringComparison.Ordinal))
                {
                    reason = "snapshot_key_readback_mismatch";
                    return false;
                }
                BossRushSaveFileThrottle.RunSaveFile(() => SavesSystem.SaveFile(false));
                _autotest.Snapshot = snapshot;
                _autotest.SnapshotPersisted = true;
                WriteAutotestTextFile("story_snapshot.json", json);
                metrics += "raw_exists=" + snapshot.RawExists + ",flags=" + snapshot.Data.flags
                    + ",notes=" + snapshot.Data.discoveredNotes.Length + ",cleared=" + snapshot.Data.clearedEncounters.Length
                    + ",regions=" + snapshot.Data.visitedRegions + ",official_unlocked=" + snapshot.OfficialUnlocked.Count
                    + ",money=" + snapshot.Money + ",language=" + snapshot.Language + ",force_night=" + snapshot.ForceNight
                    + ",time_scale=" + snapshot.TimeScale.ToString("F2") + ",key=" + AutotestSnapshotKey;
                return true;
            }
            catch (Exception e)
            {
                reason = "snapshot_failed:" + e.GetType().Name + ":" + e.Message;
                return false;
            }
        }

        // 编码本身是纯函数（F3AutotestJudges.EncodeSnapshot / DecodeSnapshot），崩溃恢复靠它往返不变形，由 tests/fixtures/F3AutotestJudges 钉住；
        // 这里只在 Unity 类型（SystemLanguage）与纯记录之间搬字段。
        private static string EncodeAutotestSnapshot(AutotestSnapshot snapshot)
        {
            var record = new F3AutotestSnapshotRecord
            {
                RunId = snapshot.RunId, Slot = snapshot.Slot, RawExists = snapshot.RawExists, Raw = snapshot.Raw, Money = snapshot.Money,
                Language = snapshot.Language.ToString(), ForceNight = snapshot.ForceNight, TimeScale = snapshot.TimeScale,
                BufferCountsIncluded = snapshot.BufferCountsIncluded,
                BestiaryBaitLimit = snapshot.BestiaryBaitLimit,
                HasBestiary = snapshot.HasBestiary, BestiaryLedgerRaw = snapshot.BestiaryLedgerRaw, BestiarySurgeRaw = snapshot.BestiarySurgeRaw
            };
            record.OfficialUnlocked.AddRange(snapshot.OfficialUnlocked);
            foreach (KeyValuePair<int, int> pair in snapshot.Items) record.Items[pair.Key] = pair.Value;
            return F3AutotestJudges.EncodeSnapshot(record);
        }

        private static AutotestSnapshot DecodeAutotestSnapshot(string json)
        {
            F3AutotestSnapshotRecord record = F3AutotestJudges.DecodeSnapshot(json);
            SkyIslandStoryData data = F3AutotestJudges.SnapshotStory(record);
            if (record == null || data == null) return null;
            var snapshot = new AutotestSnapshot
            {
                RunId = record.RunId, Slot = record.Slot, RawExists = record.RawExists, Raw = record.Raw, Data = data,
                Money = record.Money, ForceNight = record.ForceNight, TimeScale = record.TimeScale,
                BufferCountsIncluded = record.BufferCountsIncluded,
                BestiaryBaitLimit = record.BestiaryBaitLimit,
                HasBestiary = record.HasBestiary, BestiaryLedgerRaw = record.BestiaryLedgerRaw, BestiarySurgeRaw = record.BestiarySurgeRaw
            };
            try { snapshot.Language = (SystemLanguage)Enum.Parse(typeof(SystemLanguage), string.IsNullOrEmpty(record.Language) ? "Unknown" : record.Language, false); }
            catch (Exception) { snapshot.Language = LocalizationManager.CurrentLanguage; }
            snapshot.OfficialUnlocked.AddRange(record.OfficialUnlocked);
            foreach (KeyValuePair<int, int> pair in record.Items) snapshot.Items[pair.Key] = pair.Value;
            return snapshot;
        }

        private static List<string> CollectOfficialSkyNotes()
        {
            var keys = new List<string>();
            try
            {
                foreach (string key in NoteIndex.GetAllNotes(true))
                    if (key != null && key.StartsWith(SkyIslandNoteBridge.NoteKeyPrefix, StringComparison.Ordinal)) keys.Add(key);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 读官方图鉴失败: " + e.Message); }
            return keys;
        }

        #endregion

        #region 阶段推进

        /// <summary>
        /// 在活着的岛上会话上推进一个 story 阶段。每条动作走生产入口；「已经是这样了」（旗标已在、清场已记、手记已收）算通过。
        /// 推完立即落盘，再按纯规则算出来的期望核对「包含」关系并做一次编解码往返。
        /// </summary>
        private bool ApplyAutotestStage(F3AutotestStage stage, out string metrics, out string reason)
        {
            metrics = "stage=" + stage.Id;
            if (!AutotestWriteAllowed(out reason)) return false;
            SkyIslandSession session = SkyIslandSessionOrNull();
            SkyIslandStoryService story = session == null ? null : session.ValidationStory;
            if (story == null || !session.IsReady) { reason = "island_session_not_ready"; return false; }
            SkyIslandStoryData expected;
            if (!_autotest.StageExpectations.TryGetValue(stage.Id, out expected)) { reason = "stage_expectation_missing"; return false; }
            var applied = new List<string>();
            foreach (string text in stage.Apply)
            {
                F3AutotestStageOp op;
                string error;
                if (!F3AutotestJudges.TryParseStageOp(text, out op, out error)) { reason = error; return false; }
                bool ok;
                string message = null;
                switch (op.Kind)
                {
                    case F3AutotestOpKind.Reset:
                        ok = story.DevAutotestReplace(SkyIslandStoryRules.CreateDefault(), true, out message);
                        if (ok) _autotest.StoryResetDone = true;
                        break;
                    case F3AutotestOpKind.ClearEncounter:
                        ok = story.Current.EncounterCleared(op.Argument) || story.RecordEncounterCleared(op.Argument);
                        break;
                    case F3AutotestOpKind.StoryAction:
                        ok = story.TryApply(op.Action, out message);
                        if (!ok)
                        {
                            // TryApply 对「已经做过」与「前置不满足」都返回 false：CanApply 的 blocker 为 null 表示已经做过（或走了互斥分支），不是缺前置。
                            string blocker;
                            SkyIslandStoryRules.CanApply(story.Current, op.Action, out blocker);
                            ok = blocker == null;
                            if (ok) message = "already_applied";
                        }
                        break;
                    case F3AutotestOpKind.RecordNote:
                        ok = Array.IndexOf(story.Current.discoveredNotes, op.Argument) >= 0 || story.RecordNote(op.Argument, out message);
                        break;
                    case F3AutotestOpKind.LightLamp:
                        ok = SkyIslandLights.Lit(story.Current, op.Argument) || LightAutotestLamp(op.Argument, out message);
                        break;
                    default:
                        ok = false;
                        message = "op_kind_unknown";
                        break;
                }
                applied.Add(text + (ok ? "=ok" : "=rejected(" + message + ")"));
                if (!ok)
                {
                    metrics += ",ops=" + string.Join(";", applied.ToArray());
                    reason = "op_rejected:" + text + ":" + message;
                    return false;
                }
            }
            string flushError;
            bool flushed = story.DevAutotestFlush(out flushError);
            string stageMetrics, stageReason, codecReason;
            bool reached = F3AutotestJudges.JudgeStageData(story.Current, expected, out stageMetrics, out stageReason);
            bool codec = F3AutotestJudges.CodecRoundTrip(story.Current, out codecReason);
            metrics += ",ops=" + string.Join(";", applied.ToArray()) + "," + stageMetrics + ",flushed=" + flushed
                + (flushed ? string.Empty : "(" + flushError + ")") + ",codec_roundtrip=" + codec;
            reason = !reached ? stageReason : !codec ? codecReason : !flushed ? "flush_failed:" + flushError : null;
            if (reason == null) _autotest.StagesApplied.Add(stage.Id);
            return reason == null;
        }

        /// <summary>点一盏风晶灯：先把这盏灯的材料发进背包（记账，收尾按件数差收回），再走生产的 SkyIslandFieldcraft.LightLamp。</summary>
        private bool LightAutotestLamp(string lampId, out string message)
        {
            SkyIslandLight light = SkyIslandLights.Find(lampId);
            SkyIslandFieldcraft field = SkyIslandFieldcraft.Current;
            if (light == null || field == null) { message = light == null ? "lamp_unknown" : "fieldcraft_missing"; return false; }
            foreach (SkyIslandIngredient input in light.Inputs)
            {
                int missing = input.Count - ItemFactory.GetItemCountInInventory(input.TypeId);
                if (missing > 0 && !GiveAutotestItems(input.TypeId, missing, out message)) return false;
            }
            return field.LightLamp(light, out message);
        }

        /// <summary>发测试用物品进背包（背包满或实例化失败时如实返回），发出去的由收尾按件数差收回。</summary>
        private static bool GiveAutotestItems(int typeId, int count, out string reason)
        {
            if (!AutotestWriteAllowed(out reason)) return false;
            if (ItemAssetsCollection.GetPrefab(typeId) == null) { reason = "prefab_missing:" + typeId; return false; }
            int given = 0;
            for (int n = 0; n < count; n++)
            {
                Item item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item == null) break;
                if (!ItemUtilities.SendToPlayerCharacterInventory(item, false))
                {
                    UnityEngine.Object.Destroy(item.gameObject);
                    break;
                }
                given++;
            }
            reason = given == count ? null : "pack_full_or_instantiate_failed:" + typeId + "=" + given + "/" + count;
            return given == count;
        }

        #endregion

        #region 还原

        /// <summary>岛上：经活着的 store 整份写回快照并立即落盘、读回核对。之后会话若再写（到访、纪念品手记），回基地还会再核一次。</summary>
        private bool RestoreAutotestStoryOnIsland(out string detail)
        {
            AutotestSnapshot snapshot = _autotest == null ? null : _autotest.Snapshot;
            if (snapshot == null) { detail = "no_snapshot"; return false; }
            SkyIslandSession session = SkyIslandSessionOrNull();
            SkyIslandStoryService story = session == null ? null : session.ValidationStory;
            if (story == null) { detail = "no_live_story"; return false; }
            string error;
            if (!story.DevAutotestReplace(snapshot.Data, true, out error)) { detail = "live_replace_failed:" + error; return false; }
            return ReadbackAutotestStory(snapshot.Data, out detail);
        }

        /// <summary>基地：没有岛上会话时经一份临时门面（同一个 store / 协调器）写回快照、落盘并读回核对。</summary>
        private bool RestoreAutotestStoryAtBase(SkyIslandStoryData data, out string detail)
        {
            if (data == null) { detail = "no_snapshot"; return false; }
            if (SkyIslandSessionOrNull() != null) { detail = "island_session_still_attached"; return false; }
            if (SkyIslandStorySaveRecovery.IsPending()) { detail = "island_story_save_pending"; return false; }
            var service = new SkyIslandStoryService();
            try
            {
                service.DevAutotestOpen();
                string error;
                if (!service.DevAutotestReplace(data, true, out error)) { detail = "base_replace_failed:" + error; return false; }
                return ReadbackAutotestStory(data, out detail);
            }
            catch (Exception e)
            {
                detail = "base_restore_threw:" + e.GetType().Name + ":" + e.Message;
                return false;
            }
            finally
            {
                try { service.Close(); }
                catch (Exception e) { ModBehaviour.DevLog("[Validation] 临时剧情门面关闭失败: " + e.Message); }
            }
        }

        private static bool ReadbackAutotestStory(SkyIslandStoryData expected, out string detail)
        {
            try
            {
                SkyIslandStoryData actual = SavesSystem.KeyExisits(SkyIslandStoryRules.StorageKey)
                    ? SkyIslandStoryCodec.Decode(SavesSystem.Load<string>(SkyIslandStoryRules.StorageKey))
                    : SkyIslandStoryRules.CreateDefault();
                if (actual == null) { detail = "readback_unreadable"; return false; }
                string diff;
                if (!F3AutotestJudges.SameStory(expected, actual, out diff)) { detail = "readback_differs:" + diff; return false; }
                detail = "readback_equal(flags=" + actual.flags + ",notes=" + actual.discoveredNotes.Length
                    + ",cleared=" + actual.clearedEncounters.Length + ",regions=" + actual.visitedRegions + ")";
                return true;
            }
            catch (Exception e)
            {
                detail = "readback_failed:" + e.GetType().Name;
                return false;
            }
        }

        private bool ClearAutotestSnapshotKey()
        {
            string reason;
            if (!AutotestWriteAllowed(out reason)) { ModBehaviour.DevLog("[Validation] 快照键未清除: " + reason); return false; }
            if (SavesSystem.IsSaving) return false;
            string previous = null;
            try
            {
                previous = SavesSystem.Load<string>(AutotestSnapshotKey);
                SavesSystem.Save<string>(AutotestSnapshotKey, string.Empty);
                BossRushSaveFileThrottle.RunSaveFile(() => SavesSystem.SaveFile(false));
                return true;
            }
            catch (Exception e)
            {
                try { if (!string.IsNullOrEmpty(previous)) SavesSystem.Save<string>(AutotestSnapshotKey, previous); }
                catch (Exception restoreError) { ModBehaviour.DevLog("[Validation] 恢复待处理快照键失败: " + restoreError.Message); }
                ModBehaviour.DevLog("[Validation] 清除快照键失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 语言（SetLanguage 回原值）、强制夜里、临时无敌、临时压低的血量、时间流速。收尾阶段与 CompleteSession 的同步兜底都调它。
        /// 时间流速只在没有模态面板、没开暂停菜单时拨回：那两种情况下 0 是它们自己的暂停，不是验收留下的。
        /// </summary>
        private bool RestoreAutotestEnvironment(out string detail)
        {
            var parts = new List<string>();
            bool ok = true;
            AutotestSnapshot snapshot = _autotest == null ? null : _autotest.Snapshot;
            if (snapshot != null)
            {
                string language;
                ok &= RestoreAutotestLanguage(out language);
                parts.Add(language);
                try { SkyIslandNight.DevForceNight = snapshot.ForceNight; }
                catch (Exception e) { parts.Add("force_night_threw:" + e.GetType().Name); ok = false; }
                parts.Add("force_night=" + SkyIslandNight.DevForceNight + "/" + snapshot.ForceNight + ",night_volume_restored=" + RestoreAutotestNightVolume());
                ok &= SkyIslandNight.DevForceNight == snapshot.ForceNight;
            }
            int invincible = 0, healed = 0;
            if (_autotest != null)
            {
                foreach (KeyValuePair<Health, bool> pair in _autotest.InvincibleOriginal)
                {
                    try { if (pair.Key != null) { pair.Key.SetInvincible(pair.Value); invincible++; } }
                    catch (Exception e) { parts.Add("invincible_threw:" + e.GetType().Name); ok = false; }
                }
                _autotest.InvincibleOriginal.Clear();
                foreach (KeyValuePair<Health, float> pair in _autotest.HealthOriginal)
                {
                    try
                    {
                        if (pair.Key != null && !pair.Key.IsDead && pair.Key.CurrentHealth < pair.Value)
                        {
                            pair.Key.SetHealth(pair.Value);
                            healed++;
                        }
                    }
                    catch (Exception e) { parts.Add("health_threw:" + e.GetType().Name); ok = false; }
                }
                _autotest.HealthOriginal.Clear();
            }
            parts.Add("invincible_restored=" + invincible + ",health_restored=" + healed);
            try
            {
                float target = snapshot != null && snapshot.TimeScale > 0f ? snapshot.TimeScale : 1f;
                bool modal = ZombieModeUIHelper.ModalInputLeaseCount > 0 || BossRushUI.IsGamePaused();
                if (!modal && Mathf.Abs(Time.timeScale - target) > 0.001f) Time.timeScale = target;
                parts.Add("time_scale=" + Time.timeScale.ToString("F2") + (modal ? "(modal_or_pause_open)" : string.Empty));
                if (!modal) ok &= Mathf.Abs(Time.timeScale - target) <= 0.001f;
            }
            catch (Exception e) { parts.Add("time_scale_threw:" + e.GetType().Name); ok = false; }
            detail = string.Join(",", parts.ToArray());
            if (_autotest != null) _autotest.Info.EnvironmentRestore = ok ? "PASS" : "FAIL:" + detail;
            return ok;
        }

        private bool SwitchAutotestLanguage()
        {
            if (_autotest == null || _autotest.Snapshot == null) return false;
            try
            {
                SystemLanguage alternate = L10n.IsChinese ? SystemLanguage.English : SystemLanguage.ChineseSimplified;
                LocalizationManager.SetLanguage(alternate);
                _autotest.LanguageSwitched = true;
                _autotest.Info.AltLanguage = LocalizationManager.CurrentLanguage.ToString();
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] 切换复拍语言失败: " + e.Message);
                return false;
            }
        }

        private bool RestoreAutotestLanguage(out string detail)
        {
            SystemLanguage target = _autotest != null && _autotest.Snapshot != null ? _autotest.Snapshot.Language : LocalizationManager.CurrentLanguage;
            try
            {
                if (!SameAutotestLanguage(LocalizationManager.CurrentLanguage, target)) LocalizationManager.SetLanguage(target);
            }
            catch (Exception e)
            {
                detail = "set_language_threw:" + e.GetType().Name;
                return false;
            }
            bool ok = SameAutotestLanguage(LocalizationManager.CurrentLanguage, target);
            if (ok && _autotest != null) _autotest.LanguageSwitched = false;
            detail = "language=" + LocalizationManager.CurrentLanguage + "/" + target;
            return ok;
        }

        private static bool SameAutotestLanguage(SystemLanguage a, SystemLanguage b)
        {
            if (a == b) return true;
            bool chineseA = a == SystemLanguage.Chinese || a == SystemLanguage.ChineseSimplified || a == SystemLanguage.ChineseTraditional;
            bool chineseB = b == SystemLanguage.Chinese || b == SystemLanguage.ChineseSimplified || b == SystemLanguage.ChineseTraditional;
            return chineseA && chineseB;
        }

        private void SetAutotestInvincible(bool on)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            Health health = main == null ? null : main.Health;
            if (health == null || _autotest == null) return;
            if (!_autotest.InvincibleOriginal.ContainsKey(health)) _autotest.InvincibleOriginal.Add(health, health.Invincible);
            health.SetInvincible(on);
        }

        private void SetAutotestHealthFraction(float fraction)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            Health health = main == null ? null : main.Health;
            if (health == null || health.IsDead || _autotest == null) return;
            if (!_autotest.HealthOriginal.ContainsKey(health)) _autotest.HealthOriginal.Add(health, health.CurrentHealth);
            health.SetHealth(Mathf.Max(1f, health.MaxHealth * Mathf.Clamp01(fraction)));
        }

        /// <summary>
        /// 「强制夜里」只拨本 Mod 的钟点（<see cref="SkyIslandNight.DevForceNight"/>），官方 <c>TimeOfDayController</c> 仍按官方钟点挑后处理时段。
        /// 2026-10-01 起岛上白天 / 黎明换成户外后处理（<see cref="SkyIslandOutdoorDaylight"/>），官方白天跑「强制夜里」就成了星夜光照叠白天的浅蓝远景雾：
        /// 2026-10-16 第十轮云蚋那一步官方钟点约 9–12 点，整帧亮度是 09-22 的 4 倍（远处 0.007 → 0.13），云蚋对地面的韦伯对比从 0.36 掉到 0.17。
        /// 真夜里官方挑的是夜里时段（原样保留），所以这里只在岛上的克隆配置里，把每个天气条目非夜里时段的 Volume 临时换成该条目夜里那份；
        /// 官方每帧按时段 SetTargetProfile，约 2 秒混合到位。关掉或还原时逐条写回；克隆随离岛销毁，不碰基地配置、不拨官方时钟、不写存档。
        /// </summary>
        private string SyncAutotestNightVolume(bool night)
        {
            try
            {
                if (!night) return "restored=" + RestoreAutotestNightVolume();
                if (_autotestNightVolumeOriginals.Count > 0) return "kept";
                if (AutotestPhasesField == null) return "phases_field_missing";
                if (SkyIslandSessionOrNull() == null) return "not_on_island";
                TimeOfDayConfig config = LevelConfig.Instance == null ? null : LevelConfig.Instance.timeOfDayConfig;
                if (config == null) return "config_missing";
                int swapped = 0;
                foreach (TimeOfDayEntry entry in config.GetComponentsInChildren<TimeOfDayEntry>(true))
                {
                    var phases = AutotestPhasesField.GetValue(entry) as List<TimeOfDayPhase>;
                    if (phases == null) continue;
                    TimeOfDayPhase nightPhase = entry.GetPhase(TimePhaseTags.night);
                    if (nightPhase.timePhaseTag != TimePhaseTags.night || nightPhase.volumeProfile == null) continue;
                    _autotestNightVolumeOriginals[entry] = new List<TimeOfDayPhase>(phases);
                    for (int i = 0; i < phases.Count; i++)
                    {
                        TimeOfDayPhase phase = phases[i];
                        if (phase.timePhaseTag == TimePhaseTags.night || phase.volumeProfile == nightPhase.volumeProfile) continue;
                        phase.volumeProfile = nightPhase.volumeProfile;
                        phases[i] = phase;
                        swapped++;
                    }
                }
                return "swapped=" + swapped;
            }
            catch (Exception e) { return "error_" + e.GetType().Name; }
        }

        /// <summary>把强制夜里换掉的时段写回原样；离岛后克隆已销毁的条目跳过。返回写回了几个条目。</summary>
        private int RestoreAutotestNightVolume()
        {
            int restored = 0;
            foreach (KeyValuePair<TimeOfDayEntry, List<TimeOfDayPhase>> pair in _autotestNightVolumeOriginals)
            {
                try
                {
                    if (pair.Key == null || AutotestPhasesField == null) continue;
                    AutotestPhasesField.SetValue(pair.Key, new List<TimeOfDayPhase>(pair.Value));
                    restored++;
                }
                catch (Exception e) { ModBehaviour.DevLog("[Validation] 还原夜里后处理失败: " + e.Message); }
            }
            _autotestNightVolumeOriginals.Clear();
            return restored;
        }

        /// <summary>强制夜里换掉之前的时段原样（按条目）；跟着这个 runner 实例，验收结束随环境还原清空。</summary>
        private readonly Dictionary<TimeOfDayEntry, List<TimeOfDayPhase>> _autotestNightVolumeOriginals =
            new Dictionary<TimeOfDayEntry, List<TimeOfDayPhase>>();
        private static readonly FieldInfo AutotestPhasesField =
            typeof(TimeOfDayEntry).GetField("phases", BindingFlags.Instance | BindingFlags.NonPublic);

        #endregion

        #region 物品与金钱

        private static Dictionary<int, int> CountAutotestPack()
        {
            var counts = new Dictionary<int, int>();
            foreach (int typeId in AutotestLedgerTypeIds) counts[typeId] = ItemFactory.GetItemCountInInventory(typeId);
            return counts;
        }

        /// <summary>按快照件数（纪念品至多一件，见 <see cref="AutotestReclaimTarget"/>）收回多出来的岛上物品（先缓冲区、再背包含容器、再仓库）；少了的不补，只记下来。</summary>
        private static string ReclaimAutotestItems(AutotestSnapshot snapshot)
        {
            if (snapshot == null) return "no_snapshot";
            string gate;
            if (!AutotestWriteAllowed(out gate)) return "not_allowed:" + gate;
            var parts = new List<string>();
            foreach (int typeId in AutotestSnapshotItemIds(snapshot))
            {
                string where;
                int now = CountOwnedItems(typeId, out where);
                int before;
                if (!snapshot.Items.TryGetValue(typeId, out before)) continue;
                int target = AutotestReclaimTarget(typeId, before);
                if (now == target) continue;
                if (now < target)
                {
                    parts.Add(typeId + ":" + before + "->" + now + "(fewer_not_refilled)");
                    continue;
                }
                int removed = RemoveOwnedItems(typeId, now - target);
                parts.Add(typeId + ":" + before + "->" + now + (target < before ? ",trimmed_to=" + target : string.Empty) + ",reclaimed=" + removed);
            }
            return parts.Count == 0 ? "no_change" : string.Join(";", parts.ToArray());
        }

        private static bool TryReclaimAutotestItems(AutotestSnapshot snapshot, out string detail)
        {
            detail = "reclaim_not_started";
            string gate;
            if (snapshot == null || !AutotestWriteAllowed(out gate)) return false;
            try
            {
                if (snapshot.Slot != SavesSystem.CurrentSlot || SavesSystem.IsSaving ||
                    CharacterMainControl.Main == null || CharacterMainControl.Main.CharacterItem == null ||
                    PlayerStorage.Inventory == null || PlayerStorageBuffer.Instance == null) return false;
                // 三条收尾路径共用这一处。原装备或容量还未归位时，不能按 TypeID 收物、保存主角或清快照。
                if (_instance != null && !_instance.RestoreBestiaryTestLoans())
                { detail = "bestiary_loans_pending_recovery"; return false; }
                // 旧快照没有记录缓冲区基线，不能把原有待收取物误当成验收奖励删除。
                foreach (int typeId in AutotestSnapshotItemIds(snapshot))
                {
                    if (!snapshot.Items.ContainsKey(typeId))
                    {
                        if (snapshot.HasBestiary) { detail = "snapshot_item_baseline_missing:" + typeId; return false; }
                        continue;
                    }
                    int buffered = CountBufferedItems(typeId);
                    if (!snapshot.BufferCountsIncluded && buffered > 0)
                    { detail = "legacy_snapshot_buffer_baseline_missing:" + typeId; return false; }
                }
                if (!TryRestoreBestiaryP11Bait(snapshot, out detail)) return false;
                detail = ReclaimAutotestItems(snapshot);
                bool matches = true;
                foreach (int typeId in AutotestSnapshotItemIds(snapshot))
                {
                    string where;
                    int before;
                    if (!snapshot.Items.TryGetValue(typeId, out before)) continue;
                    int target = AutotestReclaimTarget(typeId, before);
                    int after = CountOwnedItems(typeId, out where);
                    detail += ";verified_" + typeId + "=" + after + "/" + target;
                    if (after > target || where.IndexOf("error", StringComparison.Ordinal) >= 0
                        || where.IndexOf("n/a", StringComparison.Ordinal) >= 0) matches = false;
                    // 消耗过的原有物品按既有约定不补发；只有可靠读数才能判断短缺并清恢复键。
                }
                if (!matches) return false;
                // 先采集收回后的完整容器；恢复键最后清，与资产同一次 SaveFile。
                CharacterMainControl.Main.CharacterItem.Save("MainCharacterItemData");
                PlayerStorage.Inventory.Save("PlayerStorage");
                PlayerStorageBuffer.SaveBuffer();
                return true;
            }
            catch (Exception e) { detail += ";asset_snapshot_failed:" + e.GetType().Name; return false; }
        }

        /// <summary>
        /// 收回的目标件数：一般按快照件数。纪念品（晴岚航徽、噬风之核）一份存档至多一件——专用测试档缓冲区里多出来的
        /// 是 4dd333ab 之前旧验收漏收的奖品（09-15…09-22 七轮），owner 2026-10-17 同意删掉，所以收回时一并压到一件。
        /// 只在过了 <see cref="AutotestWriteAllowed"/> 的专用测试档上跑，玩家档碰不到。
        /// </summary>
        private static int AutotestReclaimTarget(int typeId, int before)
        {
            bool keepsake = typeId == BossRushItemIds.SkyIslandHomecomingBadge || typeId == BossRushItemIds.SkyIslandWindeaterCore;
            return keepsake ? Math.Min(before, 1) : before;
        }

        private static int RemoveOwnedItems(int typeId, int count, int? storageUnits = null)
        {
            // 纪念品在岛上由官方寄入缓冲区，先收回追加的尾部记录，保留原有记录。
            // 已有仓库基线的用例可以限定从仓库收回的数量，保持原有仓库存量。
            int localUnits = count - (storageUnits ?? 0);
            int removed = RemoveFromBuffer(typeId, localUnits);
            try
            {
                CharacterMainControl main = CharacterMainControl.Main;
                if (removed < localUnits && main != null && main.CharacterItem != null)
                    removed += RemoveFromInventory(main.CharacterItem.Inventory, typeId, localUnits - removed, 0);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 收回背包物品失败: " + e.Message); }
            try
            {
                int fromStorage = storageUnits ?? count - removed;
                if (fromStorage > 0 && PlayerStorage.Inventory != null)
                    removed += RemoveFromInventory(PlayerStorage.Inventory, typeId, fromStorage, 0);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 收回仓库物品失败: " + e.Message); }
            return removed;
        }

        private static int RemoveFromBuffer(int typeId, int count)
        {
            int removed = 0;
            var buffer = PlayerStorageBuffer.Buffer;
            for (int i = buffer.Count - 1; i >= 0 && removed < count; i--)
            {
                var tree = buffer[i];
                if (tree == null || tree.RootData == null || tree.RootTypeID != typeId) continue;
                // 本套件寄入的是独立奖品；不拆带其它物品的树，无法回收时后面的复查保留恢复键。
                if (tree.entries.Count != 1) continue;
                var entry = tree.RootData;
                int units = Math.Max(1, entry.StackCount);
                int take = Math.Min(units, count - removed);
                if (take == units) buffer.RemoveAt(i);
                else
                {
                    var countValue = entry.variables.Find(value => value.Key == "Count");
                    if (countValue == null) continue;
                    countValue.SetInt(units - take);
                }
                removed += take;
            }
            return removed;
        }

        private static int RemoveFromInventory(Inventory inventory, int typeId, int count, int depth)
        {
            if (inventory == null || inventory.Content == null || count <= 0 || depth > 4) return 0;
            int removed = 0;
            var content = new List<Item>(inventory.Content);
            for (int i = content.Count - 1; i >= 0 && removed < count; i--)
            {
                Item item = content[i];
                if (item == null) continue;
                if (item.TypeID == typeId)
                {
                    int units = item.Stackable ? Math.Max(1, item.StackCount) : 1;
                    if (item.Stackable && units > count - removed)
                    {
                        item.StackCount -= count - removed;
                        removed = count;
                    }
                    else
                    {
                        inventory.RemoveItem(item);
                        UnityEngine.Object.Destroy(item.gameObject);
                        removed += units;
                    }
                }
                else if (item.Inventory != null && !ReferenceEquals(item.Inventory, inventory))
                    removed += RemoveFromInventory(item.Inventory, typeId, count - removed, depth + 1);
            }
            return removed;
        }

        /// <summary>金钱账面有没有变（没取快照时算没变）。</summary>
        private bool AutotestMoneyUnchanged()
        {
            AutotestSnapshot snapshot = _autotest == null ? null : _autotest.Snapshot;
            return snapshot == null || EconomyManager.Money == snapshot.Money;
        }

        private string AutotestMoneyLedger()
        {
            AutotestSnapshot snapshot = _autotest == null ? null : _autotest.Snapshot;
            long now = EconomyManager.Money;
            return snapshot == null ? "now=" + now : "before=" + snapshot.Money + ",after=" + now + ",delta=" + (now - snapshot.Money) + "(recorded_not_restored)";
        }

        #endregion

        #region 崩溃恢复

        /// <summary>官方重设存档后重新检查快照，恢复同一编号的备份也会发出这个通知。</summary>
        private void InvalidateAutotestRecoverySlot()
        {
            _autotestRecoveryCheckedSlot = int.MinValue;
            _autotestRecoveryRetryAt = 0f;
        }

        /// <summary>
        /// 回到基地、没有验收在跑时每份载入的存档只查一次：存档里还有没清的快照键，说明上一轮在还原之前中断（崩溃、强退、宿主销毁），
        /// 按它把剧情写回、收回多出来的岛上物品、复位语言与强制夜里。
        /// </summary>
        private void RecoverInterruptedAutotestIfNeeded()
        {
            int slot;
            try { slot = SavesSystem.CurrentSlot; }
            catch (Exception) { return; }
            if (slot == _autotestRecoveryCheckedSlot || Time.unscaledTime < _autotestRecoveryRetryAt) return;
            if (!IsBaseScene() || LevelManager.Instance == null || !LevelManager.AfterInit || SavesSystem.IsSaving) return;
            if (SkyIslandSessionOrNull() != null || SkyIslandStorySaveRecovery.IsPending()) return;
            _autotestRecoveryCheckedSlot = slot;
            string detail;
            bool ok = TryRecoverAutotestSnapshot(out detail);
            if (detail == "no_snapshot") return;
            if (!ok)
            {
                _autotestRecoveryCheckedSlot = int.MinValue;
                _autotestRecoveryRetryAt = Time.unscaledTime + 5f;
            }
            string nextStatus = ok ? "检测到上一轮全自动验收中断，已按快照还原测试档数据" : "上一轮全自动验收的快照还原失败：" + detail;
            if (!ok && _status != nextStatus)
                UnityEngine.Debug.Log("[BossRushValidation] AUTOTEST_RECOVERY | FAIL | " + detail);
            _status = nextStatus;
        }

        private static bool RestoreBestiaryAutotestSave(AutotestSnapshot snapshot, out string detail)
        {
            detail = "bestiary_not_in_snapshot";
            return snapshot == null || !snapshot.HasBestiary
                || BestiaryLedger.DevRestoreAutotestRaw(snapshot.BestiaryLedgerRaw, snapshot.BestiarySurgeRaw, out detail);
        }

        private bool TryRecoverAutotestSnapshot(out string detail)
        {
            detail = "no_snapshot";
            try
            {
                if (!SavesSystem.KeyExisits(AutotestSnapshotKey)) return true;
                string json = SavesSystem.Load<string>(AutotestSnapshotKey);
                if (string.IsNullOrEmpty(json)) return true;
                if (!IsDedicatedCurrentSlot()) { detail = "snapshot_on_non_dedicated_slot"; return false; }
                AutotestSnapshot snapshot = DecodeAutotestSnapshot(json);
                if (snapshot == null) { detail = "snapshot_unreadable"; return false; }
                if (snapshot.Slot != SavesSystem.CurrentSlot) { detail = "snapshot_slot_mismatch"; return false; }
                _autotestRecovering = true;
                try
                {
                    string restore;
                    if (!RestoreAutotestStoryAtBase(snapshot.Data, out restore)) { detail = "restore_failed:" + restore; return false; }
                    string items;
                    if (!TryReclaimAutotestItems(snapshot, out items)) { detail = "items_pending:" + items; return false; }
                    if (!SameAutotestLanguage(LocalizationManager.CurrentLanguage, snapshot.Language)) LocalizationManager.SetLanguage(snapshot.Language);
                    SkyIslandNight.DevForceNight = snapshot.ForceNight;
                    string bestiary;
                    if (!RestoreBestiaryAutotestSave(snapshot, out bestiary)) { detail = bestiary; return false; }
                    if (!ClearAutotestSnapshotKey()) { detail = "snapshot_clear_failed"; return false; }
                    detail = "recovered_run=" + snapshot.RunId + ",slot=" + snapshot.Slot + "," + restore + ",items=" + items + "," + bestiary;
                }
                finally { _autotestRecovering = false; }
            }
            catch (Exception e)
            {
                detail = "recovery_threw:" + e.GetType().Name + ":" + e.Message;
                return false;
            }
            // 空闲重查和开跑前恢复共用这条回执。快照已经核对并清除，同一次恢复只记录一次。
            UnityEngine.Debug.Log("[BossRushValidation] AUTOTEST_RECOVERY | PASS | " + detail);
            return true;
        }

        #endregion
    }
}
#endif
