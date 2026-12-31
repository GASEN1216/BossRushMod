using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Host = Saves.SavesSystem;

namespace Saves
{
    // 只模拟官方保存边界。缓存和已写盘快照分开，故障可让一次 Save 静默失效。
    internal static class SavesSystem
    {
        internal static int CurrentSlot;
        internal static bool IsSaving, DropNextWrite, UnexpectedKey;
        internal static int Writes, Readbacks, Files;
        internal static readonly Dictionary<int, string> Cache = new Dictionary<int, string>();
        internal static readonly Dictionary<int, string> Disk = new Dictionary<int, string>();
        internal static event Action OnSetFile, OnSaveDeleted, OnCollectSaveData;
        private static int awaitingReadback = -1;

        internal static int Listeners => (OnSetFile?.GetInvocationList().Length ?? 0)
            + (OnSaveDeleted?.GetInvocationList().Length ?? 0) + (OnCollectSaveData?.GetInvocationList().Length ?? 0);

        internal static void Switch(int slot)
        {
            CurrentSlot = slot;
            OnSetFile?.Invoke();
        }

        internal static void Collect() { OnCollectSaveData?.Invoke(); }

        internal static bool KeyExisits(string key)
        {
            UnexpectedKey |= key != "BossRush_ModMapTravel_v1";
            return Cache.ContainsKey(CurrentSlot);
        }

        internal static T Load<T>(string key)
        {
            UnexpectedKey |= key != "BossRush_ModMapTravel_v1";
            if (awaitingReadback == CurrentSlot) { Readbacks++; awaitingReadback = -1; }
            return (T)(object)Cache[CurrentSlot];
        }

        internal static void Save<T>(string key, T value)
        {
            UnexpectedKey |= key != "BossRush_ModMapTravel_v1";
            Writes++;
            awaitingReadback = CurrentSlot;
            if (DropNextWrite) { DropNextWrite = false; return; }
            Cache[CurrentSlot] = (string)(object)value;
        }

        internal static void SaveFile(bool writeSaveTime)
        {
            Files++;
            Disk[CurrentSlot] = Cache[CurrentSlot];
        }
    }
}

namespace BossRush.TravelStorage
{
    internal static class PersistenceChecks
    {
        private const string Old = "{\"schemaVersion\":1,\"unlocked\":[\"tidegate\"]}";
        private const string Newer = "{\"schemaVersion\":2,\"unlocked\":[\"sky\"]}";
        private const string Map = MoonwatchRaidScene.SceneId;
        private static int checks;

        private static void Check(bool ok, string detail)
        {
            if (!ok) throw new Exception("ModMapTravel persistence: " + detail);
            checks++;
        }

        private static void Tick(ModMapTravelPersistence store, bool atBase)
        {
            SceneManager.handle = atBase ? 1 : 2;
            Time.frameCount++;
            store.Tick();
        }

        private static void RepeatInRaid(ModMapTravelPersistence store)
        {
            Host.Cache[1] = Old;
            Host.Switch(1);
            Tick(store, false);
            Check(store.Store(store.Load().With(Map)) && store.SavePending, "first mark not queued");
            Check(Host.Writes == 1 && Host.Readbacks == 1 && Host.Files == 0, "first mark missed the cache boundary");
            Host.Cache[1] = Old; // 运行时仍认定已钉，第二次交互必须补回缓存里的记号。
            Check(store.Store(store.Load().With(Map)), "repeat mark rejected");
            var cached = ModMapTravelPersistence.Decode(Host.Cache[1]);
            Check(Host.Writes == 2 && Host.Readbacks == 2 && cached.Has(Map)
                && cached.Has("tidegate") && cached.Unlocked.Count == 2, "repeat mark did not repair the cache");
            Host.Collect();
            Tick(store, false);
            Check(Host.Files == 0 && Host.Writes == 2 && store.SavePending, "raid forced a file save or rewrote the key");
            Tick(store, true);
            Tick(store, true);
            Check(Host.Files == 1 && Host.Disk[1] == Host.Cache[1] && !store.SavePending, "base failed to drain once");
        }

        private static void RetryFailedReadback(ModMapTravelPersistence store)
        {
            Host.Cache[2] = Old;
            Host.Switch(2);
            Tick(store, false);
            var accepted = store.Load();
            int writes = Host.Writes, reads = Host.Readbacks;
            Host.DropNextWrite = true;
            Check(!store.Store(accepted.With(Map)) && Host.Readbacks == reads + 1, "mismatched readback reported success");
            Check(!accepted.Has(Map) && store.Writable, "failure mutated accepted data or disabled retry");
            // 旧档可读，另一个目的地只在刚重读的记录中。沿用失败前的快照会漏掉它。
            Host.Cache[2] = "{\"schemaVersion\":1,\"unlocked\":[\"tidegate\",\"sky\"]}";
            Check(store.Store(accepted.With(Map)) && Host.Writes == writes + 2 && Host.Readbacks == reads + 2,
                "retry did not write and verify again");
            var repaired = ModMapTravelPersistence.Decode(Host.Cache[2]);
            Check(repaired.Has(Map) && repaired.Has("tidegate") && repaired.Has("sky")
                && repaired.Unlocked.Count == 3 && Host.Listeners == 3, "retry lost an existing map or duplicated listeners");
            Tick(store, true);
            Check(Host.Disk[2] == Host.Cache[2], "repaired record did not reach disk");
        }

        private static void ProtectOtherSlots(ModMapTravelPersistence store)
        {
            Host.Cache[3] = Old;
            Host.Switch(3);
            Tick(store, false);
            var next = store.Load().With(Map);
            Host.DropNextWrite = true;
            Check(!store.Store(next), "expected failed write before version change");
            Host.Cache[3] = Newer;
            int writes = Host.Writes, files = Host.Files;
            Check(!store.Store(next) && !store.Writable, "retry overwrote an unknown version");
            Host.Collect();
            Tick(store, true);
            Check(Host.Cache[3] == Newer && Host.Writes == writes && Host.Files == files, "blocked data was saved");

            Host.Switch(4);
            Tick(store, false);
            Host.IsSaving = true;
            Check(store.Store(store.Load().With(Map)) && store.SavePending && Host.Writes == writes,
                "busy host did not defer");
            Host.Switch(3);
            Host.IsSaving = false;
            Host.Collect();
            Tick(store, true);
            Check(!store.SavePending && Host.Cache[3] == Newer && Host.Writes == writes && Host.Files == files,
                "old pending mark leaked into another slot");
            Check(!store.Load().Has(Map) && !store.Writable && !store.Store(next), "fresh load bypassed the version barrier");
        }

        private static void ResumeAfterSave(ModMapTravelPersistence store)
        {
            Host.Switch(5);
            Tick(store, false);
            int writes = Host.Writes, files = Host.Files;
            Host.IsSaving = true;
            Check(store.Store(store.Load().With(Map)) && store.SavePending && Host.Writes == writes,
                "busy save rejected a new mark or wrote early");
            Host.IsSaving = false;
            Host.Collect();
            Check(Host.Writes == writes + 1 && Host.Files == files && store.SavePending
                && ModMapTravelPersistence.Decode(Host.Cache[5]).Has(Map), "official collection lost deferred mark");
            Tick(store, true);
            Check(Host.Files == files + 1 && Host.Disk[5] == Host.Cache[5] && !store.SavePending,
                "base did not finish the deferred mark");
        }

        internal static void Run()
        {
            using (var store = new ModMapTravelPersistence(null))
            {
                RepeatInRaid(store);
                RetryFailedReadback(store);
                ProtectOtherSlots(store);
                ResumeAfterSave(store);
            }
            Check(Host.Listeners == 0 && !Host.UnexpectedKey, "leaked listeners or accessed a foreign key");
            Console.WriteLine("ModMapTravel persistence: PASS (" + checks + " assertions)");
        }
    }
}
