using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.Economy;
using Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityEngine
{
    class Object
    {
        private bool destroyed;
        public static implicit operator bool(Object obj) => obj != null;
        public static void Destroy(Object obj)
        {
            if (obj == null) return;
            obj.destroyed = true;
            if (obj is GameObject go) Destroy(go.Component);
        }
        public static bool operator ==(Object a, Object b)
        {
            if (ReferenceEquals(a, null)) return ReferenceEquals(b, null) || b.destroyed;
            if (ReferenceEquals(b, null)) return a.destroyed;
            return ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => base.GetHashCode();
    }
    class GameObject : Object { public Object Component; public void SetActive(bool value) {} }
    struct Vector3 { public float x => 0; public float z => 0; public static Vector3 zero => default(Vector3); }
    class Transform { public Vector3 position => Vector3.zero; }
    static class Debug { public static void Log(object m) {} public static void LogWarning(object m) {} }
    static class Time { public static float unscaledTime; public static int frameCount; }
    class WaitForSecondsRealtime { public WaitForSecondsRealtime(float seconds) {} }
    namespace SceneManagement
    {
        struct Scene { public int handle; public string name => handle == 2 ? "raid" : "base"; }
        static class SceneManager
        {
            public static int handle;
            public static Scene GetActiveScene() => new Scene { handle = handle };
        }
    }
}
namespace Duckov.Economy
{
    // 依次模拟账户通知、剩余现金扣减、付款通知。可在任一步中断。
    public struct Cost
    {
        public long money;
        public int[] items;
        public Cost(long fee) { money = fee; items = Array.Empty<int>(); }
        public bool IsFree => money == 0;
        public bool Enough => EconomyManager.Money + EconomyManager.Cash >= money;
        public bool Pay() => EconomyManager.Pay(this, true, true);
    }
    public class EconomyManager
    {
        public static EconomyManager Instance;
        public long account, cash;
        public static long Money => Instance?.account ?? 0;
        public static long Cash => Instance.cash;
        public Action BeforeDebit, Changed, Paid;
        public bool RejectRefund;
        public int Attempts;
        public static bool Add(long amount)
        {
            if (Instance == null || Instance.RejectRefund) return false;
            Instance.account += amount;
            Instance.Changed?.Invoke();
            return true;
        }
        public static bool Pay(Cost cost, bool account, bool cash)
        {
            Instance.Attempts++;
            Instance.BeforeDebit?.Invoke();
            if (!cost.Enough) return false;
            long first = Math.Min(Money, cost.money);
            Instance.account -= first;
            Instance.Changed?.Invoke();
            Instance.cash -= cost.money - first;
            Instance.Paid?.Invoke();
            return true;
        }
    }
}

namespace BossRush
{
    class SceneLoader { public static bool IsSceneLoading; }
    class LevelManager
    {
        public static bool AfterInit = true;
        public static LevelManager Instance = new LevelManager();
        public bool IsBaseLevel => SceneManager.handle != 2;
        public bool IsRaidMap => !IsBaseLevel;
        public static bool LevelInitializing => false;
        public static bool LevelInited => true;
    }
    class LevelConfig : UnityEngine.Object { public static LevelConfig Instance = new LevelConfig(); public object timeOfDayConfig = new object(); }
    class RaidUtilities { public static RaidUtilities CurrentRaid = new RaidUtilities(); public bool ended => true; }
    class CharacterMainControl : UnityEngine.Object
    {
        public static CharacterMainControl Main = new CharacterMainControl();
        public Transform transform = new Transform();
        public Health Health = new Health();
    }
    class Health : UnityEngine.Object { public bool IsDead => false; }
    class GameCamera : UnityEngine.Object { public static GameCamera Instance = new GameCamera(); public UnityEngine.Object renderCamera = new UnityEngine.Object(); }
    class AstarPath { public static AstarPath active => null; public bool isScanning => false; }
    static class FieldAdventureSupport
    {
        public static bool TryGetModRaid(ModBehaviour m, out CharacterMainControl p, out Scene s, out string id)
        { p = null; s = default(Scene); id = null; return false; }
    }
    class ModMapTravelSignpost
    {
        public GameObject gameObject => null;
        public static void ResetStaticCaches() {}
        public static ModMapTravelSignpost Place(object o, object d, Scene s, Vector3 v, bool b) => null;
    }
    abstract class BossRushRuntimeModuleBase
    {
        public abstract string ModuleName { get; }
        public abstract void OnAwake(ModBehaviour owner);
        public abstract void OnDestroy();
        public abstract void OnUpdate(float a, float b);
    }
    class ModeHRuntime { public bool HasActiveRun => false; }
    // 只替换官方的 Mod 枚举和根目录定位。版本检查、勾选和依赖解析均走真实 BossRushPacks。
    internal static partial class BossRushPacks
    {
        internal static BossRushInstalledMod Installed;
        static partial void ScanInstalledMods(System.Collections.Generic.List<BossRushInstalledMod> into)
        {
            if (Installed != null) into.Add(Installed);
        }
    }
    partial class ModBehaviour : UnityEngine.Object
    {
        public static string Root;
        public static string GetModPath() => Root;
        public GameObject Active;
        public string Message;
        public void StartCoroutine(IEnumerator e) {}
        public T GetComponent<T>() where T : class => Active == null ? null : Active.Component as T;
        public void ShowMessage(string m) { Message = m; }
        public static void DevLog(string m) {}
        public bool IsActive => false;
        public bool modeDActive => false;
        public bool modeEActive => false;
        public bool modeFActive => false;
        public bool modeGActive => false;
        public bool IsZombieModeActive => false;
        public bool IsZombieModeStartupInProgress() => false;
        public bool campaignFinalBossActive => false;
        public ModeHRuntime ModeHRuntime => null;
    }
    static class L10n { public static string T(string cn, string en) => en; }
    // 只替换分槽读写。记录内容和重钉时的去重由生产 ModMapTravelData 决定。
    class ModMapTravelPersistence
    {
        public static ModMapTravelPersistence Current { get; private set; }
        public readonly Dictionary<int, ModMapTravelData> Slots = new Dictionary<int, ModMapTravelData>();
        private readonly Action slotChanged;
        public int StoreAttempts, ReadOnlySlot = -1;
        public bool Writable { get; private set; } = true;
        public bool SavePending { get; set; }

        public ModMapTravelPersistence(Action changed) { slotChanged = changed; Current = this; }
        public void Dispose() { Current = null; }
        public void Tick() {}
        public void Reload(int slot)
        {
            SavesSystem.CurrentSlot = slot;
            SavePending = false;
            Writable = true;
            slotChanged();
        }
        public ModMapTravelData Load()
        {
            // 与共享存储一致，读到不可用的旧记录后才建立写屏障。
            int slot = SavesSystem.CurrentSlot;
            Writable = slot != ReadOnlySlot;
            ModMapTravelData data;
            return Writable && Slots.TryGetValue(slot, out data) ? data : new ModMapTravelData();
        }
        public bool Store(ModMapTravelData data)
        {
            StoreAttempts++;
            if (!Writable) return false;
            Slots[SavesSystem.CurrentSlot] = data;
            return true;
        }
    }
    class LastShiftRaidScene { public const string SceneId = "lastshift", WorldRootName = ""; public static bool IsBundleDeployed() => true; }
    class TidegateRaidScene { public const string SceneId = "tidegate", WorldRootName = ""; public static bool IsBundleDeployed() => true; }
    class MoonwatchRaidScene
    {
        public const string SceneId = "moonwatch", WorldRootName = "";
        public const bool Enabled = true;
        public static bool IsBundleDeployed() => true;
        public static bool HasWorldAssets() => true;
    }
    class SkyIslandSceneReferenceBridge { public const string SceneId = "sky"; }
    class SkyIslandPreludeFlow
    {
        public static bool TryPrepareActiveDeparture(out string reason) { reason = null; return true; }
        public static bool CanUseRoute(out string reason) { reason = null; return true; }
    }
    static class SkyIslandRaidLease { public static bool IsBundleDeployed() => true; }
    static class MoonwatchEntry { public static bool Unlocked = true; }
    static class ModeGRuntimeGates { public static bool IsModeGEntryBlocked => false; }
    static class SkyIslandStorySaveRecovery { public static bool IsPending() => false; }
    static class F3GameplayValidationRunner { public static bool IsRunning => false; public static bool AllowsLockedSkyIslandEntry => false; }
    static class SceneRuntimeGate { public static bool IsBaseHubSceneName(string name) => name == "base"; }
    class LastShiftTimetable { public static bool InEnvelope(double x, double z, char line) => false; }
    class ArenaPrototypeSession : UnityEngine.Object {}
    class Session : UnityEngine.Object
    {
        public static Action<string, bool> Report;
        public static void Attach(ModBehaviour host, Session session, Action<string, bool> report)
        {
            if (ModMapTravelRuntimeModule.IsDepartureBusy(host)) throw new Exception("handoff still blocked");
            host.Active = new GameObject { Component = session };
            Report = report;
        }
    }
    partial class LastShiftSession : Session
    {
        public static void Enter(ModBehaviour owner, Action<string, bool> report, bool requireRaid)
        { Attach(owner, new LastShiftSession(), report); }
    }
    partial class SkyIslandSession : Session
    {
        public static void Enter(ModBehaviour owner, Action<string, bool> report) { Attach(owner, new SkyIslandSession(), report); }
        static string ActiveModeLabel(string mode) => mode;
        static bool SurfaceReady(out string reason) { reason = null; return true; }
    }
    partial class TidegateSession : Session {}
    partial class MoonwatchSession : Session {}
    partial class MyriadSession : Session {}
    static class MyriadRaidScene
    {
        public const string SceneId = "myriad", World = "MyriadWorld";
        public static bool Enabled = true, Assets = true;
        public static bool HasAssets() => Assets;
    }
    class MyriadPersistence
    {
        public bool Writable = true, Signpost = true;
        public int PinAttempts;
        public MyriadPersistence Load() => this;
        public bool PinSignpost() { PinAttempts++; if (!Writable) return false; Signpost=true; return true; }
    }
    static class MyriadRuntimeModule
    {
        public static Transform SignpostAnchor = new Transform();
        public static MyriadPersistence Persistence = new MyriadPersistence();
    }
    class MapSelectionView
    {
        public bool isActiveAndEnabled = true;
        public bool Load, Go, Cancel;
        public void Close() { isActiveAndEnabled = false; }
    }
    class MapSelectionEntry { public Cost Cost; }
    class Button { public GameObject gameObject => null; }
    class ColorPunch { public void Punch() {} }
    class FadeGroup { public bool IsShowingInProgress => false; public void Hide() {} public void Show() {} }
    class TextMeshProUGUI { public string text; public Color color; }
    struct Color { public static Color white => new Color(); }
    class CostDisplay { public void Setup(Cost c, int n) {} public GameObject gameObject => null; }
    class BossRushOfficialAudio { public static void Post(string x) {} }
    internal static partial class ModMapTravelSelection
    {
        static int clickGeneration = 1;
        static bool confirming;
        static ref bool ViewLoading(MapSelectionView v) => ref v.Load;
        static ref bool ViewConfirmClicked(MapSelectionView v) => ref v.Go;
        static ref bool ViewCancelClicked(MapSelectionView v) => ref v.Cancel;
        static Button ViewConfirm(MapSelectionView v) => null;
        static Button ViewCancel(MapSelectionView v) => null;
        static FadeGroup ViewConfirmGroup(MapSelectionView v) => null;
        static TextMeshProUGUI ViewDestination(MapSelectionView v) => null;
        static CostDisplay ViewCost(MapSelectionView v) => null;
        static ColorPunch ViewPunch(MapSelectionView v) => null;
        public static void ResetStaticCaches() {}
    }
}
