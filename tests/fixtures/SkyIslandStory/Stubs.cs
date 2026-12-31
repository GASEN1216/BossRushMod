using System;
using System.Collections.Generic;

namespace UnityEngine
{
    /// <summary>故障恢复节流用的时钟替身；测试显式推进，不依赖真实帧。</summary>
    public static class Time { public static float unscaledTime; public static float realtimeSinceStartup; }
    public static class Debug
    {
        public static int Warnings;
        public static void LogWarning(string value) { Warnings++; }
        /// <summary>记下最后一行普通日志：分段计时行（SKY_TIMING）要能被断言。</summary>
        public static string LastLog;
        public static void Log(string value) { LastLog = value; }
    }

    /// <summary>最小 Unity 对象模型：只为验证「待保存 owner 独立于 Mod 宿主」的销毁语义。</summary>
    public class Object
    {
        internal bool Destroyed;
        internal static readonly List<Object> Live = new List<Object>();
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.Destroyed, bn = ReferenceEquals(b, null) || b.Destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object value) { return ReferenceEquals(this, value); }
        public override int GetHashCode() { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this); }
        public static void DontDestroyOnLoad(Object value) { }
        public static void Destroy(Object value)
        {
            if (value == null || value.Destroyed) return;
            GameObject go = value as GameObject;
            if (go != null) foreach (Component part in go.Parts.ToArray()) Destroy(part);
            value.Destroyed = true;
            Live.Remove(value);
            MonoBehaviour behaviour = value as MonoBehaviour;
            if (!ReferenceEquals(behaviour, null)) behaviour.Raise("OnDestroy");
        }
        internal static int SceneScans;
        public static T[] FindObjectsOfType<T>(bool includeInactive) where T : Object
        {
            SceneScans++;
            var found = new List<T>();
            foreach (Object candidate in Live.ToArray()) { T typed = candidate as T; if (typed != null) found.Add(typed); }
            return found.ToArray();
        }
    }
    public class Component : Object { public GameObject gameObject; }
    public class MonoBehaviour : Component
    {
        internal void Raise(string method)
        {
            System.Reflection.MethodInfo target = GetType().GetMethod(method, System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (target != null) target.Invoke(this, null);
        }
        /// <summary>推进所有存活的 MonoBehaviour 一帧，等价于 Unity 调用各自的 Update。</summary>
        internal static void PumpAll()
        {
            foreach (Object candidate in Live.ToArray())
            {
                MonoBehaviour behaviour = candidate as MonoBehaviour;
                if (behaviour != null && !behaviour.Destroyed) behaviour.Raise("Update");
            }
        }
    }
    public class GameObject : Object
    {
        public string name;
        internal readonly List<Component> Parts = new List<Component>();
        public GameObject(string value) { name = value; Live.Add(this); }
        public T AddComponent<T>() where T : Component, new()
        { T part = new T { gameObject = this }; Parts.Add(part); Live.Add(part); return part; }
    }
}
namespace BossRush
{
    internal static class ModBehaviour
    {
        internal static void LogError(string value) { }
        internal static void DevLog(string value) { }
        internal static string GetModPath() { return Environment.CurrentDirectory; }
        internal static void CriticalLog(string key, string value) { }
    }
    internal static class AchievementTracker
    {
        internal static int TotalBossKills = 0, TotalClears = 0;
        internal static void Initialize() { }
        internal static void ForceSave() { }
        internal static void SaveStats() { }
    }
    internal static class BossRushEventBus { internal static void Publish(object data) { } }
    internal class BossRushAchievementUnlockedEvent { internal BossRushAchievementUnlockedEvent(object data) { } }
    internal static class MoonwatchRaidScene { internal static bool Enabled = true; }
    internal static class MyriadRaidScene { internal static bool Enabled = true; }
    internal static class CodexTuning
    {
        public const long MilestoneCashFirstEntry = 50000, MilestoneCashTen = 150000, MilestoneCashTwenty = 400000,
            MilestoneCashAll = 1000000, MilestoneCashFastKill = 200000;
        public const string AchievementFirstEntry = "c1", AchievementTen = "c2", AchievementTwenty = "c3",
            AchievementAll = "c4", AchievementFastKill = "c5";
    }
    internal static class BossRushSaveFileThrottle { internal static bool TryBeginSaveFile(bool bypass) { return true; } internal static void RunSaveFile(Action saveFile) { saveFile(); } }
    // 剧情文案走 L10n.T（英文玩家不该看到中文主线）。L10n 依赖官方 LocalizationManager，
    // 隔离进程里返回中文分支即可：断言只看状态位与接受/拒绝，不看文案本身。
    internal static class L10n { internal static bool IsChinese = true; internal static string T(string zh, string en) { return IsChinese ? zh : en; } }
}
namespace ItemStatsSystem
{
    internal sealed class Inventory { internal void Save(string key) { } }
    internal sealed class Item { internal Inventory Inventory = new Inventory(); internal int SaveCalls; internal void Save(string key) { SaveCalls++; } }
}
internal sealed class CharacterMainControl
{
    internal static CharacterMainControl Main = new CharacterMainControl();
    internal ItemStatsSystem.Item CharacterItem = new ItemStatsSystem.Item();
    internal Health Health = new Health();
}
internal sealed class Health { internal float CurrentHealth = 100f; }
namespace ItemStatsSystem.Data
{
    internal sealed class ItemTreeData { internal int RootTypeID; }
}
internal sealed class PlayerStorage
{
    internal static PlayerStorage Instance = new PlayerStorage();
    internal static ItemStatsSystem.Inventory Inventory = new ItemStatsSystem.Inventory();
    internal static List<ItemStatsSystem.Data.ItemTreeData> IncomingItemBuffer { get { return PlayerStorageBuffer.incomingItemBuffer; } }
    internal static bool Loading;
    internal bool HasInitialized() { return true; }
}
internal sealed partial class PlayerStorageBuffer
{
    internal static PlayerStorageBuffer Instance = new PlayerStorageBuffer();
    internal static readonly List<ItemStatsSystem.Data.ItemTreeData> incomingItemBuffer = new List<ItemStatsSystem.Data.ItemTreeData>();
}
internal sealed class LevelManager
{
    internal static LevelManager Instance = new LevelManager();
    internal bool IsBaseLevel = true;
    internal void SaveMainCharacter() { }
}
namespace Saves
{
    internal static class SavesSystem
    {
        internal static event Action OnCollectSaveData, OnSetFile, OnSaveDeleted;
        internal static int CurrentSlot;
        internal static bool IsSaving, FailPhysical, FailKeyWrite;
        internal static int PhysicalWrites;
        private static readonly Dictionary<int, Dictionary<string, object>> slots = new Dictionary<int, Dictionary<string, object>>();
        private static Dictionary<string, object> Data
        {
            get { if (!slots.ContainsKey(CurrentSlot)) slots[CurrentSlot] = new Dictionary<string, object>(); return slots[CurrentSlot]; }
        }
        internal static bool KeyExisits(string key) { return Data.ContainsKey(key); }
        internal static void Collect() { if (OnCollectSaveData != null) OnCollectSaveData(); }
        internal static T Load<T>(string key) { return (T)Data[key]; }
        internal static void Save<T>(string key, T value)
        {
            // 键写入异常是 CR-2026-09-08-003 的起点：它会让共享 store 进入单向 StoreFaulted。
            if (FailKeyWrite && key != "SaveTime") throw new InvalidOperationException("key write unavailable");
            Data[key] = value;
        }
        /// <summary>
        /// 按当前游戏 DLL 的真实语义建模（U4 替身偏差修正）：
        /// 官方签名是 <c>SaveFile(bool writeSaveTime = true)</c>，参数只决定是否写 SaveTime 键，
        /// **不触发** OnCollectSaveData；方法体 saving=true -> ES3.StoreCachedFile -> saving=false 没有
        /// try/finally，所以物理写异常之后 IsSaving 会一直停在 true。旧替身把参数当 collect，
        /// 并在失败后自动复位，掩盖了这条真实状态。
        /// </summary>
        internal static void SaveFile(bool writeSaveTime = true)
        {
            if (writeSaveTime) Data["SaveTime"] = DateTime.UtcNow.ToBinary().ToString();
            IsSaving = true;
            if (FailPhysical) throw new InvalidOperationException("disk unavailable");
            Durable[CurrentSlot] = new Dictionary<string, object>(Data);
            PhysicalWrites++;
            IsSaving = false;
        }
        /// <summary>模拟官方在异常之后重新走完一次完整保存，把卡住的 saving 状态放开。</summary>
        internal static void ClearStuckSaving() { IsSaving = false; }
        internal static void Switch(int slot) { CurrentSlot = slot; if (OnSetFile != null) OnSetFile(); }
        internal static void DeleteCurrent() { Data.Clear(); if (OnSaveDeleted != null) OnSaveDeleted(); }
        internal static readonly Dictionary<int, Dictionary<string, object>> Durable = new Dictionary<int, Dictionary<string, object>>();
        internal static readonly Dictionary<string, object> Global = new Dictionary<string, object>();
        internal static bool FailGlobal, FailGlobalAfterCache;
        internal static readonly Dictionary<string, object> DurableGlobal = new Dictionary<string, object>();
        internal static string FailGlobalKey;
        internal static T LoadGlobal<T>(string key, T fallback)
        {
            if (key == FailGlobalKey) throw new InvalidOperationException("global read unavailable");
            return Global.ContainsKey(key) ? (T)Global[key] : fallback;
        }
        internal static void SaveGlobal<T>(string key, T value)
        {
            if (FailGlobal) throw new InvalidOperationException("global unavailable");
            Global[key] = value;
            if (FailGlobalAfterCache) throw new InvalidOperationException("global physical write failed after cache update");
            DurableGlobal[key] = value;
        }
        internal static void CrashReload(int slot)
        {
            slots[slot] = Durable.ContainsKey(slot) ? new Dictionary<string, object>(Durable[slot]) : new Dictionary<string, object>();
            Switch(slot);
            Duckov.Economy.EconomyManager.Money = Data.ContainsKey("EconomyData") ? ((Duckov.Economy.EconomyManager.SaveData)Data["EconomyData"]).money : 100;
        }
        internal static int Subscribers { get { return (OnSetFile == null ? 0 : OnSetFile.GetInvocationList().Length); } }
    }
}

// 只模拟官方图鉴的列表/字典/解锁状态，持久化仍由链接的生产 StoryService/Codec 负责。
namespace Duckov.NoteIndexs
{
    internal sealed class Note { internal string key; internal object image; internal bool hide; }
    internal sealed class NoteIndex
    {
        internal static NoteIndex Instance;
        internal readonly List<Note> Notes = new List<Note>();
        private readonly HashSet<string> unlocked = new HashSet<string>();
        internal HashSet<string> UnlockedNotes { get { return unlocked; } }
        internal static System.Action<string> onNoteStatusChanged;
        internal static bool SetNoteDynamic(Note note) { return true; }
        internal static bool GetNoteUnlocked(string key) { return Instance != null && Instance.unlocked.Contains(key); }
        internal static void SetNoteUnlocked(string key) { Instance.unlocked.Add(key); }
    }
}
namespace BossRush
{
    internal static class LocalizationHelper
    {
        internal static void InjectLocalizations(Dictionary<string, string> entries) { }
        internal static void InjectLocalization(string key, string value) { }
    }
}

namespace Duckov.Economy
{
    internal sealed class Cost { internal long Value; internal Cost(long value) { Value = value; } }
    internal sealed class EconomyManager
    {
        internal static EconomyManager Instance = new EconomyManager();
        internal static long Money = 100;
        internal static long Cash;
        internal static bool RejectAdd, ThrowAfterAdd;
        // 官方 Add 先改余额、再同步派发 OnMoneyChanged；别的订阅者（收益倍率 Mod 等）可能在通知里再改一次钱。
        internal static Action AfterAdd;
        internal static bool Add(long amount)
        {
            if (Instance == null || RejectAdd) return false;
            Money += amount;
            if (AfterAdd != null) AfterAdd();
            if (ThrowAfterAdd) throw new InvalidOperationException("observer failed");
            return true;
        }
        internal static bool Pay(Cost cost, bool a, bool b) { if (Instance == null || Money < cost.Value) return false; Money -= cost.Value; return true; }
        internal struct SaveData { internal long money; }
        internal object GenerateSaveData() { return new SaveData { money = Money }; }
    }
}
