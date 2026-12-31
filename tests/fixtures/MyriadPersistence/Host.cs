using System;
using System.Collections.Generic;
using Saves;

namespace UnityEngine
{
    internal static class Time
    {
        internal static int frameCount;
        internal static float unscaledTime;
        internal static void Next() { frameCount++; unscaledTime += 1.1f; }
    }
    internal static class Debug { internal static void LogWarning(string message) { Console.WriteLine(message); } }
}

internal sealed class LevelManager
{
    internal static readonly LevelManager Instance = new LevelManager();
    internal bool IsBaseLevel;
}

namespace ItemStatsSystem.Data
{
    internal sealed class ItemTreeData { }
    internal sealed class InventoryData { }
}

internal sealed class ES3Settings
{
    internal ES3Settings(string path, ES3.Location where) { }
}

internal static class ES3
{
    internal enum Location { Cache }
    internal static void DeleteKey(string key, ES3Settings settings) { SavesSystem.Cache.Remove(key); }
}

namespace BossRush
{
    internal static class ModBehaviour { internal static void DevLog(string text) { Console.WriteLine(text); } }
    internal static class OfficialQuestItems
    {
        internal static bool FailCollection;
        internal static bool CanCollectAssets(bool inbox) { return !SavesSystem.IsSaving; }
        internal static Func<bool> AssetCollector(bool inbox)
        {
            int slot = SavesSystem.CurrentSlot;
            return () =>
            {
                if (slot != SavesSystem.CurrentSlot) return false;
                if (inbox) SavesSystem.Save("PlayerStorage_Buffer", new List<ItemStatsSystem.Data.ItemTreeData> { new ItemStatsSystem.Data.ItemTreeData() });
                else
                {
                    SavesSystem.Save("MainCharacterHealth",17f);
                    SavesSystem.Save("Item/MainCharacterItemData",new ItemStatsSystem.Data.ItemTreeData());
                }
                SavesSystem.Collect(); // 有意重入官方采集消息
                return !FailCollection;
            };
        }
    }
}

namespace Saves
{
    internal static class SavesSystem
    {
        internal static event Action OnCollectSaveData, OnSetFile, OnSaveDeleted;
        private static readonly Dictionary<int,Dictionary<string,object>> slots = new Dictionary<int,Dictionary<string,object>>();
        internal static readonly Dictionary<int,Dictionary<string,object>> Written = new Dictionary<int,Dictionary<string,object>>();
        private static bool saving;
        internal static bool IsSaving { get { return saving; } }
        internal static int CurrentSlot = 1;
        internal static string CurrentFilePath { get { return "memory"; } }
        internal static int Reads, Writes, Saves;
        internal static bool FaultRead, FaultClassify, FaultDisk, CorruptNextWrite;
        internal static int SubscriberCount
        {
            get { return (OnCollectSaveData?.GetInvocationList().Length ?? 0) +
                (OnSetFile?.GetInvocationList().Length ?? 0) + (OnSaveDeleted?.GetInvocationList().Length ?? 0); }
        }

        internal static Dictionary<string,object> Cache
        {
            get
            {
                if (!slots.ContainsKey(CurrentSlot)) slots[CurrentSlot] = new Dictionary<string,object>();
                return slots[CurrentSlot];
            }
        }

        internal static void Saving(bool active) { saving = active; }
        internal static void Switch(int slot, bool notify = true)
        {
            CurrentSlot = slot;
            if (notify) OnSetFile?.Invoke();
        }
        internal static void Delete()
        {
            Cache.Clear();
            Written.Remove(CurrentSlot);
            OnSaveDeleted?.Invoke();
        }
        internal static void Collect() { OnCollectSaveData?.Invoke(); }
        internal static bool KeyExisits(string key)
        {
            Reads++;
            if (FaultClassify) throw new Exception("classify");
            return Cache.ContainsKey(key);
        }
        internal static T Load<T>(string key)
        {
            Reads++;
            if (FaultRead) throw new Exception("read");
            return (T)Cache[key];
        }
        internal static void Save<T>(string key, T value)
        {
            Writes++;
            if (CorruptNextWrite && key == BossRush.MyriadPersistence.StorageKey)
            {
                CorruptNextWrite = false;
                Cache[key] = "bad readback";
                return;
            }
            Cache[key] = value;
        }
        internal static void SaveFile(bool writeSaveTime)
        {
            saving = true;
            if (FaultDisk) throw new Exception("disk failure");
            Saves++;
            Written[CurrentSlot] = new Dictionary<string,object>(Cache);
            saving = false;
        }
    }
}
