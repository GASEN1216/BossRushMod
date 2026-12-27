// ============================================================================
// StormStoryNoteBridge.cs - 《岚潮风录》4 篇官方 NoteIndex 镜像（键前缀 BossRushStorm_）
// ============================================================================
// 权威事实源是 StormSurgeState.FlippedNow 与 StormEnvoyHost.Beaten()；
// 遇写屏障或存档故障时不修改官方镜像，绝不以官方 NoteIndex 反向覆盖 Mod 事实。
// 遵循 AGENTS.md §4.6：静态事件订阅幂等、命名方法、销毁时成对退订。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.NoteIndexs;
using Saves;

namespace BossRush
{
    internal static class StormStoryNoteBridge
    {
        internal const string NoteKeyPrefix = "BossRushStorm_";
        internal const int NoteCount = 4;
        private const string LogPrefix = "[StormStoryNote] ";
        private static readonly string[] Ids = { "Surge", "FirstEnvoy", "ThreeWinds", "Stormlord" };
        private static bool syncPending = true, subscribed, warned;

        internal static string Key(int index) { return NoteKeyPrefix + Ids[index]; }

        private static bool UnlockedByMod(int index)
        {
            if (index == 0) return StormSurgeState.FlippedNow;
            int beaten = StormEnvoyHost.Beaten();
            int envoyMask = beaten & StormEnvoyRules.AllBeaten;
            if (index == 1) return envoyMask != 0;
            if (index == 2) return envoyMask == StormEnvoyRules.AllBeaten;
            return (beaten & StormEnvoyRules.LordBeaten) != 0;
        }

        private static bool LedgerSafe()
        {
            return !BestiaryLedger.HasWriteBarrier && !BestiaryLedger.IsStoreFaulted && !BestiaryLedger.SurgeHasWriteBarrier;
        }

        internal static void EnsureRuntime()
        {
            if (subscribed) return;
            SavesSystem.OnSetFile += RequestSync;
            SavesSystem.OnSaveDeleted += RequestSync;
            subscribed = true;
        }

        internal static void RequestSync() { syncPending = true; }

        internal static void Tick()
        {
            if (!syncPending || !LedgerSafe()) return;
            EnsureRegistered();
        }

        internal static bool EnsureRegistered()
        {
            try
            {
                if (!LedgerSafe()) { RequestSync(); return false; }
                NoteIndex index = NoteIndex.Instance;
                if (index == null || index.Notes == null) return false;
                List<Note> notes = index.Notes;
                for (int i = 0; i < NoteCount; i++)
                {
                    string key = Key(i);
                    Note note = null;
                    for (int n = 0; n < notes.Count; n++)
                        if (notes[n] != null && string.Equals(notes[n].key, key, StringComparison.Ordinal)) { note = notes[n]; break; }
                    if (note == null)
                    {
                        note = new Note { key = key, image = null, hide = false };
                        notes.Add(note);
                    }
                    bool ours = UnlockedByMod(i);
                    bool theirs = NoteIndex.GetNoteUnlocked(key);
                    NoteIndex.SetNoteDynamic(note);
                    if (ours && !theirs) NoteIndex.SetNoteUnlocked(key);
                    else if (!ours && theirs) Relock(index, key);
                }
                syncPending = false;
                warned = false;
                return true;
            }
            catch (Exception e)
            {
                syncPending = true;
                if (!warned) ModBehaviour.DevLog(LogPrefix + "[WARNING] 风录注册失败: " + e.Message);
                warned = true;
                return false;
            }
        }

        private static void Relock(NoteIndex index, string key)
        {
            HashSet<string> unlocked = index.UnlockedNotes;
            if (unlocked == null || !unlocked.Remove(key)) return;
            Action<string> changed = NoteIndex.onNoteStatusChanged;
            if (changed != null) changed(key);
        }

        internal static void ResetStaticCaches()
        {
            if (subscribed)
            {
                SavesSystem.OnSetFile -= RequestSync;
                SavesSystem.OnSaveDeleted -= RequestSync;
                subscribed = false;
            }
            syncPending = true;
            warned = false;
        }
    }
}
