using System;
using Saves;

namespace BossRush
{
    internal sealed partial class MoonwatchZones : IBossRushSaveBatchSource, IDisposable
    {
        internal sealed class Data
        {
            internal int Goals, Notes, Stamps, Debt, Findings, Pieces, MarketTalk;
            /// <summary>供过的土地庙、听到的闲话、点亮的夜游灯（2026-12-22 加，旧档没有就是 0）。</summary>
            internal int Shrines, Gossip, TourLamps;
            internal bool Market, FreeMailUsed;
            internal Data Copy() { return (Data)MemberwiseClone(); }
        }

        private readonly BossRushSlotJsonStore<Data> store;
        private readonly BossRushSaveCoordinatorEngine saves;
        private const string Key = "BossRush_Moonwatch_Zones_v1";
        private BossRushSaveCacheCheckpoint restore;
        private Data before;
        private int restoreSlot;
        private float retry;
        private bool pending = true, warned, publishing;

        internal MoonwatchZones()
        {
            saves = new BossRushSaveCoordinatorEngine(this, true);
            store = new BossRushSlotJsonStore<Data>(new BossRushSlotJsonStoreSpec<Data>
            {
                StorageKey = Key,
                LogPrefix = LogPrefix, DisplayName = "望月川", SchemaVersion = 1,
                ReadSchemaVersion = raw => BossRushJsonParser.ParseOrNull(raw)?.GetInt("schemaVersion", -1) ?? -1,
                CreateDefault = () => new Data(),
                Decode = Decode,
                Encode = d => new BossRushJsonWriter().BeginObject().Int("schemaVersion", 1)
                    .Int("findings", d.Findings).Int("pieces", d.Pieces)
                    .Int("goals", d.Goals).Int("notes", d.Notes).Int("stamps", d.Stamps).Int("debt", d.Debt)
                    .Int("marketTalk", d.MarketTalk).Int("shrines", d.Shrines).Int("gossip", d.Gossip).Int("tourLamps", d.TourLamps).Bool("market", d.Market).Bool("freeMailUsed", d.FreeMailUsed).EndObject().ToString(),
                NotifySlotChanged = () => { pending = true; warned = false; saves.NotifySlotChanged(); },
                BeforeCollectSaveData = () => !publishing && restore == null,
                AfterPendingWriteFlushed = saves.NotifyPendingWriteFlushed
            });
            store.EnsureSubscribed();
        }

        private static Data Decode(string raw)
        {
            var r = BossRushJsonParser.ParseOrNull(raw);
            var d = new Data();
            if (r == null || r.GetInt("schemaVersion", -1) != 1 ||
                !r.TryGetInt("findings", out d.Findings) || (d.Findings & ~0xfffff) != 0 ||
                !r.TryGetInt("pieces", out d.Pieces) || (d.Pieces & ~0x3fff) != 0 ||
                !r.TryGetInt("goals", out d.Goals) || (d.Goals & ~((1 << MoonwatchContracts.Count) - 1)) != 0 ||
                !r.TryGetInt("stamps", out d.Stamps) || (d.Stamps & ~31) != 0 ||
                !r.TryGetInt("notes", out d.Notes) || (d.Notes & ~63) != 0 ||
                !r.TryGetInt("debt", out d.Debt) || d.Debt < 0 || d.Debt > 6000 ||
                (r.GetProperty("marketTalk") != null && !r.TryGetInt("marketTalk", out d.MarketTalk)) ||
                (d.MarketTalk & ~3) != 0 ||
                !Later(r, "shrines", 63, out d.Shrines) || !Later(r, "gossip", 7, out d.Gossip) || !Later(r, "tourLamps", 31, out d.TourLamps) ||
                !r.TryGetBool("market", out d.Market) || !r.TryGetBool("freeMailUsed", out d.FreeMailUsed)) return null;
            if (d.Notes != MoonwatchRules.Notebook(d.Findings)) return null;
            return d;
        }

        // 后来加的位段：旧档没有这一项算 0，有就要合法。
        private static bool Later(BossRushJsonValue r, string name, int mask, out int value)
        {
            value = 0;
            return r.GetProperty(name) == null || r.TryGetInt(name, out value) && (value & ~mask) == 0;
        }

        internal Data Current
        {
            get { return restore != null && restoreSlot == SavesSystem.CurrentSlot ? before : store.Current; }
        }

        private bool Recover()
        {
            if (restore == null) return true;
            if (SavesSystem.IsSaving || !restore.Restore()) return false;
            restore = null;
            before = null;
            pending = true;
            return true;
        }
        internal bool Completed(int i) { return i >= 0 && i < MoonwatchContracts.Count && (Current.Goals & (1 << i)) != 0; }

        internal bool Change(Action<Data> change)
        {
            if (publishing || SavesSystem.IsSaving || !Recover()) return false;
            int slot = SavesSystem.CurrentSlot;
            Data old = Current;
            if (slot < 0 || store.HasWriteBarrier || store.IsStoreFaulted) return false;
            Data d = old.Copy();
            change(d);
            if (slot != SavesSystem.CurrentSlot) return false;
            BossRushSaveCacheCheckpoint snapshot;
            try { snapshot = new BossRushSaveCacheCheckpoint(Key, LogPrefix, false); }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + e.Message); return false; }
            publishing = true;
            try
            {
                if (!store.Store(d)) return false;
                // 直到缓存回读成功，交互方都还握着原件的预留。失败必须丢弃未发布的 pending。
                if (!store.FlushPending() || slot != SavesSystem.CurrentSlot)
                {
                    restoreSlot = slot;
                    before = old;
                    restore = snapshot;
                    store.ResetAll();
                    store.EnsureSubscribed();
                    Recover();
                    return false;
                }
            }
            finally { publishing = false; }
            pending = true;
            string error;
            saves.RequestFlush(out error);
            try { NpcQuestRuntimeModule.ProgressChanged(); }
            catch (Exception e) { UnityEngine.Debug.LogWarning(LogPrefix + e.Message); }
            return true;
        }

        internal bool FairNews(int bit)
        {
            return Current.Market && (Current.MarketTalk & bit) == 0;
        }

        internal void HeardFair(int bit)
        {
            if ((bit == 1 || bit == 2) && FairNews(bit)) Change(d => d.MarketTalk |= bit);
        }

        internal bool MarketDue()
        {
            if (restore != null || Current.Market || store.HasWriteBarrier || store.IsStoreFaulted) return false;
            int n = 0;
            for (int i = 0; i < MoonwatchContracts.Count; i++)
                if (NpcQuestRuntimeModule.Finished(MoonwatchContracts.Start + i)) n++;
            return n >= 12;
        }

        internal bool TryOpenMarket()
        {
            return !Current.Market && Change(d => d.Market = true);
        }

        internal void Tick()
        {
            if (publishing) return;
            if (restore != null)
            {
                if (UnityEngine.Time.unscaledTime < retry) return;
                retry = UnityEngine.Time.unscaledTime + 1;
                if (!Recover()) return;
            }
            saves.Tick();
            if (!pending || !MoonwatchRaidScene.Enabled || !LevelManager.AfterInit) return;
            try
            {
                var d = Current;
                if (store.HasWriteBarrier || store.IsStoreFaulted || !MoonwatchStory.Mirror(MoonwatchFindings.Keys, d.Notes)) return;
                pending = warned = false;
            }
            catch (Exception e)
            {
                if (!warned) UnityEngine.Debug.LogWarning(LogPrefix + "NoteIndex " + e.Message);
                warned = true;
            }
        }
        public string LogPrefix { get { return "[Moonwatch] "; } }
        public string LastError { get { return store.LastError; } }
        public bool HasPendingWrite { get { return store.HasPendingWrite; } }
        public bool IsStoreFaulted { get { return store.IsStoreFaulted; } }
        public bool HasSnapshotObligation { get { return false; } }
        public bool CollectSnapshot(out string error) { error = null; return true; }
        public bool FlushPending() { return store.FlushPending(); }
        public void OnPhysicalSaveSucceeded() { }
        public void Dispose()
        {
            if (Recover()) saves.TryFlushOnHostDestroy();
            store.ShutdownSubscription();
            store.ResetAll();
            saves.Reset();
        }
    }
}
