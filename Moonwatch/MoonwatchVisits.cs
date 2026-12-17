using System;
using Duckov.Weathers;

namespace BossRush
{
    internal sealed partial class MoonwatchVisits : IBossRushSaveBatchSource, IDisposable
    {
        private sealed class State
        {
            internal int Count, Notes, Duty, Misses;
            internal bool Delivered, Gauge;
            internal State Copy() { return (State)MemberwiseClone(); }
        }
        private readonly BossRushSlotJsonStore<State> store;
        private readonly BossRushSaveCoordinatorEngine saves;

        internal MoonwatchVisits()
        {
            saves = new BossRushSaveCoordinatorEngine(this, true);
            store = new BossRushSlotJsonStore<State>(new BossRushSlotJsonStoreSpec<State>
            {
                StorageKey = "BossRush_Moonwatch_Visits_v1",
                LogPrefix = LogPrefix, DisplayName = "望月川", SchemaVersion = 1,
                ReadSchemaVersion = raw => BossRushJsonParser.ParseOrNull(raw)?.GetInt("schemaVersion", -1) ?? -1,
                CreateDefault = () => new State(),
                Decode = Decode,
                Encode = data => new BossRushJsonWriter().BeginObject().Int("schemaVersion", 1)
                    .Int("count", data.Count).Int("notes", data.Notes).Int("duty", data.Duty)
                    .Int("misses", data.Misses).Bool("gauge", data.Gauge).Bool("delivered", data.Delivered).EndObject().ToString(),
                NotifySlotChanged = SlotChanged,
                AfterPendingWriteFlushed = saves.NotifyPendingWriteFlushed
            });
            store.EnsureSubscribed();
        }

        private static State Decode(string raw)
        {
            var root = BossRushJsonParser.ParseOrNull(raw);
            int count;
            if (root == null || root.GetInt("schemaVersion", -1) != 1 || !root.TryGetInt("count", out count) || count < 0)
                return null;
            int notes = 0, duty = 0, misses = 0;
            bool delivered = false, gauge = false;
            if ((root.GetProperty("notes") != null && !root.TryGetInt("notes", out notes)) || (notes & ~31) != 0 ||
                (root.GetProperty("misses") != null && !root.TryGetInt("misses", out misses)) || (misses & ~0x3ffff) != 0 ||
                (root.GetProperty("duty") != null && !root.TryGetInt("duty", out duty)) || (duty & ~4095) != 0 ||
                (root.GetProperty("gauge") != null && !root.TryGetBool("gauge", out gauge)) ||
                (root.GetProperty("delivered") != null && !root.TryGetBool("delivered", out delivered))) return null;
            return new State { Count = count, Notes = notes, Duty = duty, Misses = misses, Delivered = delivered, Gauge = gauge };
        }

        // 六名头目各三位。物品进入尸体后才清该头目的连空次数。
        internal bool Award(int index, int roll, Func<bool> deliver)
        {
            if (index < 0 || index >= 6) return false;
            State next = store.Current.Copy();
            int shift = index * 3;
            int old = next.Misses >> shift & 7;
            bool got = (old == 7 || roll < 10) && deliver();
            int value = got ? 0 : Math.Min(7, old + 1);
            next.Misses = (next.Misses & ~(7 << shift)) | value << shift;
            string error;
            if (store.Store(next)) saves.RequestFlush(out error);
            return got;
        }

        private MoonwatchEvent? forecast;
        internal MoonwatchEvent Preview()
        {
            if (!forecast.HasValue)
            {
                var weather = WeatherManager.GetWeather();
                bool rain = weather == Weather.Rainy || weather == Weather.Stormy_I || weather == Weather.Stormy_II;
                forecast = rain ? MoonwatchRules.Rain(First, UnityEngine.Random.Range(0, 1900)) :
                    MoonwatchRules.Roll(First, UnityEngine.Random.Range(0, 100));
            }
            return forecast.Value;
        }

        private void SlotChanged()
        {
            forecast = null;
            saves.NotifySlotChanged();
        }

        internal bool First { get { return store.Current.Count == 0; } }
        internal void Arrived()
        {
            forecast = null;
            State next = store.Current.Copy();
            next.Count = checked(next.Count + 1);
            if (store.Store(next))
            {
                string error;
                saves.RequestFlush(out error);
            }
        }
        internal bool Delivered { get { return MoonwatchRuntimeModule.Story?.Current.Delivered == true; } }
        internal int Notes { get { return store.Current.Notes; } }
        internal int Duty { get { return store.Current.Duty; } }
        internal bool Gauge { get { return store.Current.Gauge; } }
        internal bool RecordJourney(int notes, int duty, bool gauge)
        {
            State next = store.Current.Copy();
            next.Notes |= notes & 31;
            next.Duty |= duty & 4095;
            next.Gauge |= gauge;
            if (next.Notes == Notes && next.Duty == Duty && next.Gauge == Gauge) return true;
            if (!store.Store(next)) return false;
            if (next.Duty == 4095) MoonwatchHonors.Award("attendance");
            MoonwatchRuntimeModule.Story?.RefreshNotes();
            string error;
            saves.RequestFlush(out error);
            return true;
        }

        internal void Tick() { saves.Tick(); }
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
            saves.TryFlushOnHostDestroy();
            store.ShutdownSubscription();
            store.ResetAll();
            saves.Reset();
        }
    }
}
