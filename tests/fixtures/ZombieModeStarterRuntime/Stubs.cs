using System;
using System.Collections.Generic;
using UnityEngine;
using ItemStatsSystem;

internal static class Probe
{
    internal static readonly List<string> Trace=new List<string>();
    internal static readonly Queue<bool> Grants=new Queue<bool>();
    internal static bool Enough=true,ThrowEconomy,Ammo=true;
    internal static int ResourceScans, StarLookups;
    internal static float RuntimeNow;
    internal static bool ThrowSurgeNotification;
    internal static bool PayoutAvailable=true,ThrowAfterPayout,ThrowPayoutNotification;
    internal static long Money;
}
namespace UnityEngine
{
    public class Object
    {
        internal bool Destroyed;
        public static bool operator ==(Object a,Object b) { bool an=ReferenceEquals(a,null)||a.Destroyed,bn=ReferenceEquals(b,null)||b.Destroyed; return an||bn?an==bn:ReferenceEquals(a,b); }
        public static bool operator !=(Object a,Object b) { return !(a==b); }
        public override bool Equals(object other) { return ReferenceEquals(this,other); }
        public override int GetHashCode() { return base.GetHashCode(); }
        public static void Destroy(Object value) { if(value==null)return; var go=value as GameObject; if(go!=null) foreach(var c in go.Components)c.Destroyed=true; value.Destroyed=true; }
    }
    public class Component:Object { public GameObject gameObject; public Transform transform { get { return gameObject.transform; } } }
    public struct Scene { public bool IsValid() { return false; } }
    public class GameObject:Object
    {
        public string name; public Transform transform; public Scene scene;
        internal readonly List<Component> Components=new List<Component>();
        public GameObject(string name) { this.name=name;transform=new Transform { gameObject=this };Components.Add(transform); }
        public T AddComponent<T>() where T:Component,new() { var value=new T { gameObject=this };Components.Add(value);return value; }
        public T GetComponent<T>() where T:Component { foreach(var c in Components) if(c is T)return (T)c;return null; }
    }
    public class Transform:Component { public Vector3 localScale,position; }
    public struct Vector3 { public float x,y,z; public Vector3(float x,float y,float z) { this.x=x;this.y=y;this.z=z; } public static Vector3 zero { get { return new Vector3(); } } public static Vector3 up { get { return new Vector3(0,1,0); } } public static Vector3 operator +(Vector3 a,Vector3 b) { return new Vector3(a.x+b.x,a.y+b.y,a.z+b.z); } public static Vector3 operator *(Vector3 a,float n) { return new Vector3(a.x*n,a.y*n,a.z*n); } }
    public static class Mathf
    {
        public static int Max(int a,int b) { return Math.Max(a,b); }
        public static int RoundToInt(float value) { return (int)Math.Round(value); }
        public static float Clamp(float value,float min,float max) { return Math.Clamp(value,min,max); }
    }
    public static class Debug { public static void LogWarning(string text) { Probe.Trace.Add("warning"); } }
    public static class Resources { public static T[] FindObjectsOfTypeAll<T>() { Probe.ResourceScans++; return new T[0]; } }
}
namespace ItemStatsSystem { public sealed class Item { public string Caliber="9mm"; } }
namespace Duckov.Utilities
{
    public static class ItemAssetsCollection { public static Item InstantiateSync(int id) { Probe.Trace.Add("instantiate-gun"); return new Item(); } }
    public static class ItemUtilities { public static void SendToPlayer(Item item,bool first,bool second) { Probe.Trace.Add("send-gun"); } }
}
namespace Duckov.Economy
{
    public struct Cost { public long money; }
    public static class EconomyManager
    {
        public static long Money { get { return Probe.Money; } }
        public static bool Add(long amount) { Probe.Trace.Add("payout:"+amount); if(Probe.ThrowEconomy)throw new InvalidOperationException("before payout"); if(!Probe.PayoutAvailable)return false;Probe.Money+=amount;if(Probe.ThrowAfterPayout)throw new InvalidOperationException("OnMoneyChanged");return true; }
        public static bool IsEnough(Cost cost,bool storage,bool cash) { Probe.Trace.Add("cash-preview:"+cost.money); if(Probe.ThrowEconomy)throw new InvalidOperationException();return Probe.Enough; }
    }
}
namespace BossRush
{
    internal static class ZombieModeMetaService
    {
        internal static bool Engineer=true, Demolitionist=true;
        internal static bool IsEngineerUnlocked() { return Engineer; }
        internal static bool IsDemolitionistUnlocked() { return Demolitionist; }
    }
    public enum ZombieModeStarterLoadout { None,Melee,Gunner,Engineer,Demolitionist }
    public enum ZombieModeLifecyclePhase { None,SelectingMap,WaitingStarterChoice,Active }
    public enum ZombieModeCombatPhase { None,InitialPreparation,ExtractionOpportunity,SuccessExit }
    public enum ZombieModeFailureReason { StarterLoadoutFailed,SuccessfulExtraction }
    public enum ZombieModeRunOnlyObjectKind { ExtractionPoint }
    public sealed class ZombieModeRunState
    {
        public int RunId=1,PurificationPoints,RemainingInvestedPoints,EarnedPurificationPoints,LastSpendFromInvestedPoints; public long PendingCashInvestment,InvestedCashRemainder; public string StarterAmmoCaliber;
        public ZombieModeStarterLoadout StarterLoadout; public ZombieModeLifecyclePhase LifecyclePhase=ZombieModeLifecyclePhase.WaitingStarterChoice; public ZombieModeCombatPhase CombatPhase;
        public int CorruptionSurgeCharge,CorruptionSurgeThreshold,CorruptionSurgeOvercharges,BonusSurgePicksPending,FieldRequisitionCharges;
        public float CorruptionLevel;
        public readonly List<ZombiePurificationStar> PendingPurificationStars=new List<ZombiePurificationStar>();
        public bool ExtractionSuccessHandled,ExtractionChanneling,BeaconChanneling,ActiveSafeZoneActive;
        public Vector3 ActiveSafeZoneCenter; public CountDownArea ActiveExtractionArea;
    }
    public sealed class ZombiePurificationStar
    {
        internal int PendingIndex = -1;
        public bool Settled;
        public int PointsValue;
        public GameObject Visual;
        public override bool Equals(object other) { Probe.StarLookups++; return ReferenceEquals(this,other); }
        public override int GetHashCode() { return base.GetHashCode(); }
    }
    internal static class ZombieModeCombatVfx
    {
        internal static void SpawnSurgeOverchargeBurst(int runId, Vector3 pos) { Probe.Trace.Add("burst"); }
    }
    public sealed class SoulCube:Component { }
    public sealed class SoulCollector:Component { public SoulCube cubePfb; }
    public sealed class ZombieModeVisualScaleRecord { public Transform Target; public Vector3 OriginalScale; }
    public sealed class ZombieModeEnemyRuntimeMarker:Component
    {
        public readonly List<ZombieModeVisualScaleRecord> VisualScaleRecords=new List<ZombieModeVisualScaleRecord>();
        public GameObject VisualFootMarker; public bool VisualFootMarkerFallbackApplied;
    }
    public static class ZombieModeFootMarkerPool { public static void Release(GameObject marker) { Probe.Trace.Add("release:"+marker.name); } }
    public static class ZombieModePickupAbsorbFx { public static void Play(GameObject value) { Probe.Trace.Add("absorb:"+value.name); } }
    public static partial class ZombieModeTuning { public const int StarterMaxQuality=5,StarterGunnerExtraAmmoCount=2000,CashToPurificationRatio=100; public const float ExtractionCountdownSeconds=15,ExtractionAreaTriggerRadius=3; }
    public static class PortableSafeZoneDeviceConfig { public static void EnsureRuntimeFallbackRegistrationShell() { } }
    public static class BossRushItemIds { public const int PortableSafeZoneDevice = 500058; }
    public static class BarbedWirePackConfig { public const int TYPE_ID = 500060; }
    public static class FoldableCoverPackConfig { public const int TYPE_ID = 500059; }
    public static class L10n { public static string T(string key) { return key=="BossRush_ZombieMode_Notify_SurgeOvercharge" ? "surge:{0}/{1}" : key; } public static string T(string chinese,string english) { return english; } }
    internal enum ZombieModeInkBannerTone { Info, Alert, Horde }
    internal static class ZombieModeInkBanner { internal static void Show(string text, ZombieModeInkBannerTone tone) { Probe.Trace.Add("banner"); } }
    internal enum BossRushCurtainTheme { None, Zombie }
    internal static class BossRushCurtainRuntimeModule { internal static void NoteLeaving(BossRushCurtainTheme theme, bool fallen) { Probe.Trace.Add("curtain"); } }
    public sealed class ModBehaviour
    {
        public static void DevLog(string text) { }
        public void ShowBigBanner(string text) { Probe.Trace.Add("banner"); }
        public void PreCacheMapSpawnerPositions() { Probe.Trace.Add("precache"); }
        public void ResetZombieModeOriginalSpawnerStateForRuntimeModule() { Probe.Trace.Add("reset-spawners"); }
        public void DisableZombieModeOriginalSpawnersForRuntimeModule() { Probe.Trace.Add("disable-spawners"); }
        public ZombieModeRunState State;
        public void NotifyCampaignZombieExtracted() { Probe.Trace.Add("campaign"); }
        public void CleanupZombieModeForRuntimeModule(ZombieModeFailureReason reason)
        {
            Probe.Trace.Add("cleanup");
            UnityEngine.Object.Destroy(State.ActiveExtractionArea.gameObject);
            State.ActiveExtractionArea=null;State.RunId++;State.PurificationPoints=0;State.ExtractionSuccessHandled=false;
        }
    }
    internal sealed partial class ZombieModeRuntimeModule
    {
        // 此夹具走单机选装；真实联机钱包/合同由 ZombieCoopFlow 执行。
        internal void RememberCoopZombieWallet() { throw new InvalidOperationException("Offline starter fixture must not mutate co-op wallets; real wallet behavior is executed by ZombieCoopFlow"); }
        private bool coopZombieStarterChosen;
        private int coopZombieDeclinedRun;
        private void CommitCoopZombieStarterIfConfirmed(int runId) { throw new InvalidOperationException("Offline starter fixture must not commit a co-op admission; real commit is executed by ZombieCoopFlow"); }
        private void SendCoopZombieCommand(string action, int value = 0, string text = null, bool flag = false) { throw new InvalidOperationException("Offline fixture"); }
        private void DeliverCoopZombiePoints(int amount, int surge = 0) { throw new InvalidOperationException("Offline fixture"); }
        private readonly ModBehaviour owner; private readonly ZombieModeRunState runState;
        internal ZombieModeRuntimeModule(ModBehaviour owner,ZombieModeRunState state) { this.owner=owner;runState=state;owner.State=state; }
        private bool IsZombieModeRunValid(int runId) { return runState.RunId==runId; }
        private bool TryGiveRandomItemByTags(string[] tags,int quality,int maximum) { Probe.Trace.Add("grant:"+tags[0]); return Probe.Grants.Count==0 || Probe.Grants.Dequeue(); }
        private int TryGiveRandomItemByTagsTimes(string[] tags,int quality,int maximum,int count) { Probe.Trace.Add("grant-many:"+tags[0]+":"+count); return count; }
        private int FindRandomItemTypeByTags(string[] tags,int quality,int maximum) { Probe.Trace.Add("select-gun"); return 4; }
        private string TryReadZombieModeItemCaliber(Item item) { Probe.Trace.Add("caliber"); return item.Caliber; }
        private bool TryGiveZombieModeStarterAmmo(string caliber,int count) { Probe.Trace.Add("ammo:"+caliber+":"+count); return Probe.Ammo; }
        private void FailZombieModeBeforeActive(ZombieModeFailureReason reason) { Probe.Trace.Add("fail"); }
        private void FinalizeZombieModeEntryResources() { Probe.Trace.Add("finalize"); }
        private void UnlockZombieModeContainersForActiveRun(int runId) { Probe.Trace.Add("unlock:"+runState.LifecyclePhase); }
        private void BeginZombieModePreparation(int runId,bool initial,bool second) { Probe.Trace.Add("prepare:"+runState.CombatPhase); }
        private void DisableZombieModeOriginalExtractionPoints(int runId) { Probe.Trace.Add("disable-extraction"); }
        private void DisableZombieModeOriginalCharacters() { Probe.Trace.Add("disable-characters"); }
        private void RestoreZombieModeOriginalCharacters() { Probe.Trace.Add("restore-characters"); }
        private void RestoreZombieModeOriginalExtractionPoints() { Probe.Trace.Add("restore-extraction"); }
        internal bool CompleteExtraction(int runId) { return CompleteZombieModeExtractionSuccess(runId); }
        private void TryReleaseZombieModeExtractionCountdownUi() { Probe.Trace.Add("release-ui"); }
        private void ShowZombieModeExtractionOpportunityUi(int runId) { Probe.Trace.Add("retry-ui"); }
        private void TryNotifyZombieModeExtraction() { Probe.Trace.Add("notify-extraction"); }
        private void TryNotifyZombieModeExtractionFromFactory(Vector3 position) { Probe.Trace.Add("notify-extraction"); }
        private void TryLoadBaseSceneAfterZombieModeExtraction() { Probe.Trace.Add("load-base"); }
        private bool TryGiveZombieModeItemToPlayerOrDrop(int id) { return true; }
        private bool TryGiveZombieModeOfficialGrenades(int count, bool showPopup) { return true; }
        private void ApplyZombieModeMetaRunStartBonuses(int runId) { }
        private void ApplyInitialCorruptionPactForRunStart(int runId) { }
        internal void TrackStar(ZombiePurificationStar star) { TrackZombieModePurificationStar(star); }
        private float GetZombieModeRuntimeNow() { return Probe.RuntimeNow; }
        private void TrySpawnZombieModeEliteLootbox(int runId,Vector3 at) { Probe.Trace.Add("box"); }
        private float GetZombieModeCorruptionMultiplier() { return 1f; }
        private void SettleZombieModeRunMedals(bool extracted) { }
        private void RegisterZombieModeRunOnlyObject(int runId,ZombieModeRunOnlyObjectKind kind,GameObject go,UnityEngine.Object target,Action cleanup) { Probe.Trace.Add("register-extraction"); }
    }
}

// This original fixture executes offline; slot/network semantics are tested in ZombieCoopFlow.
namespace BossRush
{
    internal static partial class BossRushCoop { internal static bool HasBoundScene {get{return !IsConnected;}} }
    internal sealed class CoopZombiePersonal { public int Run, Amount; public string Kind; }
    internal sealed partial class ZombieModeRuntimeModule
    {
        private sealed class OfflineReturn { internal bool TryArm() { throw new System.InvalidOperationException("Unexpected online return in offline fixture"); } }
        private readonly OfflineReturn coopReturn = new OfflineReturn();
        private bool coopZombieExtractionPending;
        private readonly Dictionary<string, string> coopZombieParticipants = new Dictionary<string, string>();
        private readonly Dictionary<string, int> coopZombiePointsIssued = new Dictionary<string, int>();
        private CoopPersonalDelivery<CoopZombiePersonal> coopZombiePersonal;
        private bool CoopZombieAllInsideExtraction(CountDownArea area) { throw new InvalidOperationException("Offline fixture"); }
        private void RefreshCoopZombieExtractionEligibility(CountDownArea area) { throw new InvalidOperationException("Offline fixture"); }
        private bool IsCoopZombieExtractionRecipient(string player, string asset) { throw new InvalidOperationException("Offline fixture"); }

        private bool IsCoopZombieLocalAssetCurrent()
        {
            if (BossRushCoop.IsConnected) throw new InvalidOperationException("Offline starter fixture cannot claim a network asset");
            return true;
        }
    }
}
