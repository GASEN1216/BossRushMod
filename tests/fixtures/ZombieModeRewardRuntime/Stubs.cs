using System;
using System.Collections.Generic;
using UnityEngine;

internal static class Probe
{
    internal static readonly List<string> Trace = new List<string>();
    internal static void Close(string service, Transform target)
    {
        if (target == null || target.gameObject == null) throw new InvalidOperationException("Service closed after NPC destruction");
        Trace.Add(service + ":" + target.gameObject.name);
    }
}

namespace UnityEngine
{
    public class Object
    {
        internal bool Destroyed;
        public int GetInstanceID() { return GetHashCode(); }
        public static bool operator ==(Object a, Object b)
        {
            bool an = ReferenceEquals(a, null) || a.Destroyed, bn = ReferenceEquals(b, null) || b.Destroyed;
            return an || bn ? an == bn : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) { return !(a == b); }
        public override bool Equals(object value) { return ReferenceEquals(this, value); }
        public override int GetHashCode() { return base.GetHashCode(); }
        public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation) where T : Object
        {
            Probe.Trace.Add("instantiate:" + ((GameObject)(Object)original).name);
            return (T)(Object)new GameObject(((GameObject)(Object)original).name);
        }
        public static void Destroy(Object value)
        {
            if (value == null) return;
            var go = value as GameObject;
            if (go != null)
            {
                Probe.Trace.Add("destroy:" + go.name);
                foreach (var component in go.Components) component.Destroyed = true;
            }
            value.Destroyed = true;
        }
    }
    public class Component : Object { public GameObject gameObject; public Transform transform { get { return gameObject.transform; } } }
    public sealed class Transform : Component { }
    public sealed class GameObject : Object
    {
        public string name;
        public Transform transform;
        internal readonly List<Component> Components = new List<Component>();
        public GameObject(string value) { name=value; transform=AddComponent<Transform>(); }
        public T GetComponent<T>() where T : Component { foreach (var c in Components) if (c is T && c != null) return (T)c; return null; }
        public T AddComponent<T>() where T : Component, new() { var c=new T {gameObject=this}; Components.Add(c); return c; }
        public T[] GetComponentsInChildren<T>(bool inactive) where T : Component { return new[] {GetComponent<T>()}; }
        public void SetActive(bool value) { Probe.Trace.Add("active:"+name+":"+value); }
    }
    public struct Vector3 { }
    public struct Quaternion { public static Quaternion identity { get { return new Quaternion(); } } }
    public static class LayerMask { public static int NameToLayer(string name) { return 0; } }
    internal static class Random
    {
        private static readonly System.Random Generator = new System.Random(283);
        internal static int Range(int min, int max) { return Generator.Next(min, max); }
    }
    internal static class Debug
    {
        internal static void LogWarning(string text) { Probe.Trace.Add("warn:" + text); }
        internal static void Assert(bool ok, string text) { if (!ok) throw new InvalidOperationException(text); }
    }
    public static class Mathf
    {
        public static int Min(int a,int b) { return Math.Min(a,b); }
        public static float Clamp(float value,float min,float max) { return Math.Clamp(value,min,max); }
        public static int Clamp(int value,int min,int max) { return Math.Clamp(value,min,max); }
        public static int Max(int a,int b) { return Math.Max(a,b); }
        public static float Max(float a,float b) { return Math.Max(a,b); }
        public static float Abs(float value) { return Math.Abs(value); }
        public static int RoundToInt(float value) { return (int)Math.Round(value); }
        public static int FloorToInt(float value) { return (int)Math.Floor(value); }
    }
}
namespace UnityEngine.Events { public delegate void UnityAction<T>(T value); }
public sealed class DuckovItemAgent { public ItemStatsSystem.Item Item; }
public sealed class ItemSetting_Gun { }
public sealed class Health : UnityEngine.Object
{
    public readonly HealthEvent OnHealthChange = new HealthEvent();
}
public sealed class HealthEvent
{
    private readonly List<UnityEngine.Events.UnityAction<Health>> listeners = new List<UnityEngine.Events.UnityAction<Health>>();
    public int Count { get { return listeners.Count; } }
    public void AddListener(UnityEngine.Events.UnityAction<Health> action) { listeners.Add(action); }
    public void RemoveListener(UnityEngine.Events.UnityAction<Health> action) { listeners.Remove(action); Probe.Trace.Add("health-remove"); }
}
public sealed class CharacterMainControl : UnityEngine.Object
{
    public static CharacterMainControl Main;
    public Health Health = new Health();
    public DuckovItemAgent CurrentHoldItemAgent;
    public void Hold(ItemStatsSystem.Item item)
    {
        CurrentHoldItemAgent = item == null ? null : new DuckovItemAgent { Item = item };
        if (OnHoldAgentChanged != null) OnHoldAgentChanged(CurrentHoldItemAgent);
    }
    public event Action<DuckovItemAgent> OnHoldAgentChanged;
    public int HoldSubscribers { get { return OnHoldAgentChanged == null ? 0 : OnHoldAgentChanged.GetInvocationList().Length; } }
}
public sealed class CourierNPCController : Component
{
    public void SetStationary(bool value) { Probe.Trace.Add("controller-stationary"); }
    public void StartTalking(bool value) { Probe.Trace.Add("talking:"+value); }
}
public sealed class CourierMovement : Component { public void SetStationary(bool value) { Probe.Trace.Add("movement-stationary"); } }
public static class NPCCommonUtils
{
    public static void FixShaders(GameObject npc,string context) { Probe.Trace.Add("shader"); }
    public static void SetLayerRecursively(GameObject npc,int layer) { Probe.Trace.Add("layer"); }
}
public static class NPCShopSystem { public static void CloseShopIfOwnedBy(Transform t) { Probe.Close("shop",t); } }
public static class ReforgeUIManager { public static void CloseUIIfOwnedBy(Transform t) { Probe.Close("reforge",t); } }
public static class CourierService { public static void CloseServiceIfOwnedBy(Transform t) { Probe.Close("courier",t); } }
public static class StorageDepositService { public static void CloseServiceIfOwnedBy(Transform t) { Probe.Close("storage",t); } }
public static class CourierPaidLootSweepService { public static void CloseServiceIfOwnedBy(Transform t) { Probe.Close("sweep",t); } }

namespace BossRush
{
    internal static class ZombieModeMetaService { internal static int GetFreeRefreshBonus() { return 0; } }
    internal static class ZombieModeTuning
    {
        internal const int FreeRefreshCapPerNode = 3;
        internal const float CorruptionRerollDelta = 10f, CorruptionRerollMaxAllowed = 95f;
        internal static readonly int[] PaidRefreshCosts = { 10 };
    }
    public sealed class ModBehaviour
    {
        private readonly ZombieModeRunState state;
        internal ModBehaviour(ZombieModeRunState state) { this.state = state; }
        public static void DevLog(string value) { }
        internal int GetZombieModeBossRewardSelectionCountForRewardRuntimeModule(int wave) { return 2; }
        internal float GetZombieModeBossRewardScaleForRewardRuntimeModule(int wave) { return 1f; }
        internal void BeginZombieModePreparationForRewardRuntimeModule(int runId, bool first, bool reserve)
        {
            state.CombatPhase = ZombieModeCombatPhase.Preparation;
        }
        internal void BeginZombieModeExtractionOpportunityForRewardRuntimeModule(int runId)
        {
            state.CombatPhase = ZombieModeCombatPhase.ExtractionOpportunity;
        }
    }
    internal sealed class BossRushStatModifierRecord
    {
        internal ItemStatsSystem.Item CharacterItem;
        internal ItemStatsSystem.Stat Stat;
        internal ItemStatsSystem.Stats.Modifier Modifier;
        internal string StatName;
    }
    internal static class RuntimeStatModifierTracker
    {
        internal static void RemoveAll(List<BossRushStatModifierRecord> list,string context)
        {
            Probe.Trace.Add(context);
            foreach (var record in list) if (record.Stat != null) record.Stat.RemoveModifier(record.Modifier);
            list.Clear();
        }
    }
    internal static class NotificationText { internal static void Push(string text) { Probe.Trace.Add("notify:"+text); } }
    internal static class L10n { internal static string T(string text) { return text; } }
    internal enum ZombieModeRunOnlyObjectKind { EventListener }
    internal sealed class ZombieModeTemporaryNpc
    {
        internal GameObject GameObject;
        internal string ServiceType;
        internal ZombieModeNpcServiceState ServiceState;
    }
    internal sealed class ZombieModeTemporaryRealNpcRecord { internal GameObject GameObject; internal bool SafeZoneBound; internal string NpcType; }
    internal sealed class ZombieModeNpcServiceState
    {
        internal bool SafeZoneBound, BossNodeStock;
        internal readonly List<int> MerchantStockRemaining = new List<int>();
        internal readonly List<int> NurseUsesRemaining = new List<int>();
    }
    internal sealed class ZombieModeOptionRuntimeState
    {
        internal bool MutatorBulletTimeEnabled, MutatorGuardianShieldEnabled, PlayerHealthListenerRegistered;
        internal int ProjectileTridentStacks, ProjectileShotgunSprayStacks, MeleeSweepRangeStacks, ProjectileArmorBreakStacks;
        internal int ProjectilePenetrationStacks, ProjectileBurnStacks, ProjectileColdStacks, ProjectilePoisonStacks;
        internal int ProjectileStasisStacks, ProjectileRicochetStacks, ProjectileForkStacks, ProjectileReturnStacks, ProjectileHelixStacks, ProjectileTrailStacks;
        internal int TriggerLifestealStacks, TriggerLifestealChancePercent, TriggerLifestealHealAmount;
        internal int TriggerCritBurstStacks, TriggerPurificationSiphonStacks, TriggerSecondWindStacks, TriggerDoomPulseStacks;
        internal int MutatorCritFocusStacks, MutatorQuickReloadStacks, MutatorDashBoostStacks;
        internal int BattlefieldAmmoRainStacks, BattlefieldPurgeAuraStacks, BattlefieldCurseTrapStacks, BattlefieldBlackHoleStacks, BattlefieldGravityDragStacks;
        internal int MeleeFlurryStacks, MeleeDashSlashStacks, MeleeCritMasteryStacks;
        internal int EngineerAutoTurretStacks, EngineerTurretOverclockStacks, EngineerFortressRepairStacks;
        internal int DemoMartyrBlastStacks, DemoChainDetonationStacks, DemoBlastRadiusStacks;
        internal readonly List<BossRushStatModifierRecord> GuardianShieldRecords = new List<BossRushStatModifierRecord>();
        internal readonly List<BossRushStatModifierRecord> ModifierRecords = new List<BossRushStatModifierRecord>();
        internal void Reset() { Probe.Trace.Add("options-reset"); PlayerHealthListenerRegistered=false; MutatorBulletTimeEnabled=false; MutatorGuardianShieldEnabled=false; ProjectileTridentStacks=0; ProjectileShotgunSprayStacks=0; MeleeSweepRangeStacks=0; ProjectileArmorBreakStacks=0; }
    }
    internal sealed class ZombieModeRunState
    {
        internal int RunId, CurrentWave, PurificationPoints, FieldRequisitionCharges, RemainingInvestedPoints, EarnedPurificationPoints, LastSpendFromInvestedPoints, GuaranteedMerchantPurchaseMinQuality;
        internal int PollutionFromContracts;
        internal readonly ZombieModeInsuranceState InsuranceState = new ZombieModeInsuranceState();
        internal long InvestedCashRemainder;
        internal bool GuaranteedMerchantPurchasePending;
        internal bool StarterFreePickPending;
        internal ZombieModeCombatPhase CombatPhase;
        internal ZombieModeRewardNode CurrentRewardNode;
        internal int FreeRefreshesRemainingCurrentNode, PaidRefreshIndexCurrentNode;
        internal int PendingMilestoneRewardWave, BonusSurgePicksPending, PendingFreeRefreshNextNode, RemainingBansThisRun, TotalPollution;
        internal bool HalfPriceNextPaidRefresh;
        internal float CorruptionLevel;
        internal ZombieModeStarterLoadout StarterLoadout;
        internal readonly HashSet<ZombieModeRewardType> BannedRewardTypes = new HashSet<ZombieModeRewardType>();
        internal readonly Dictionary<string,float> AttributeBonuses = new Dictionary<string,float>();
        internal int LifecyclePhase;
        internal readonly List<ZombieModeTemporaryNpc> TemporaryNpcs = new List<ZombieModeTemporaryNpc>();
        internal readonly List<ZombieModeTemporaryRealNpcRecord> TemporaryRealNpcs = new List<ZombieModeTemporaryRealNpcRecord>();
        internal readonly ZombieModeOptionRuntimeState OptionRuntime = new ZombieModeOptionRuntimeState();
    }
    internal static class ZombieModeNpcCatalog
    {
        internal sealed class MerchantStockEntry { internal int BasePrice, TypeId, GrantMinQuality, GrantMaxQuality; internal string GrantTag, DisplayKey; }
        internal sealed class NurseServiceEntry { internal int BasePrice; internal string ServiceKey; }
        internal static MerchantStockEntry[] NormalWaveStock, BossNodeStock;
        internal static NurseServiceEntry[] NurseServices;
    }
    internal sealed partial class ZombieModeRuntimeModule
    {
        private readonly ZombieModeRunState runState;
        internal readonly List<Action> Cleanups = new List<Action>();
        internal readonly Dictionary<GameObject,Action> ObjectCleanups = new Dictionary<GameObject,Action>();
        internal Func<int,bool> ItemGrant;
        internal Func<int,bool> NurseEffect;
        private readonly ModBehaviour owner;
        internal readonly List<string> DeliveredNpcRewards = new List<string>();
        internal bool RewardDeliveryFailed;
        private static ZombieModeRuntimeModule projectileSpreadOwner;
        internal ZombieModeRuntimeModule(ZombieModeRunState value) { runState=value; owner=new ModBehaviour(value); projectileSpreadOwner=this; }
        internal bool ThrowOnPresentation, RewardOpen;
        internal int OpenCount, EmptyScreens, CloseCount, AppliedRewards;
        private void ShowZombieModeRewardSelectionPresentationForRuntimeModule(int runId, bool restEditorExpanded)
        {
            OpenCount++;
            RewardOpen = true;
            if (GetZombieModeRewardOptions(runId).Count == 0) EmptyScreens++;
            if (ThrowOnPresentation) throw new InvalidOperationException("reward panel failed");
        }
        private void ClearZombieModeRewardShell() { RewardOpen = false; CloseCount++; }
        internal readonly List<ItemStatsSystem.Item> InsuranceCandidates = new List<ItemStatsSystem.Item>();
        private List<ItemStatsSystem.Item> CollectZombieModeInsuranceCandidates() { return InsuranceCandidates; }
        private bool ApplyZombieModeReward(ZombieModeRewardType reward)
        {
            if (RewardDeliveryFailed) return false;
            if (reward == ZombieModeRewardType.ContractInsurance) return ApplyZombieModeContractInsurance();
            switch (GetZombieModeRewardCategory(reward))
            {
                case ZombieModeRewardCategory.Trigger:
                case ZombieModeRewardCategory.Mutator:
                case ZombieModeRewardCategory.ProjectileMod:
                case ZombieModeRewardCategory.Battlefield:
                    return ApplyZombieModeOptionReward(reward);
                default: return true;
            }
        }
        private void RecordZombieModeRewardSynergyPick(ZombieModeRewardType reward) { AppliedRewards++; }
        private void AddZombieModeCorruption(float amount, string reason) { runState.CorruptionLevel += amount; }
        private string GetZombieModeRewardDisplayText(int id, ZombieModeRewardType reward) { return reward.ToString(); }
        private void ApplyZombieModeOptionTradeoff(ZombieModeRewardType reward) { }
        private void RebuildZombieModeOptionPersistentModifiers() { }
        private void StartZombieModeBattlefieldAreaRuntimeIfNeeded(int id) { }
        private void StartZombieModeBattlefieldGravityRuntimeIfNeeded(int id) { }
        private void StartZombieModeAmmoRainIfNeeded(int id) { }
        private void DeployZombieModeEngineerTurretNearPlayer(int id) { }
        private void SpawnZombieModeTemporaryNpc(int runId, string type, bool bossStock)
        {
            DeliveredNpcRewards.Add(runState.CombatPhase + ":" + type + ":" + bossStock);
        }
        private void SpawnZombieModeTemporaryRealNpc(int runId, string type)
        {
            DeliveredNpcRewards.Add(runState.CombatPhase + ":" + type);
        }
        internal bool TrySpendZombieModeFieldRequisitionCharge(string reason)
        {
            if (runState == null || runState.FieldRequisitionCharges <= 0) return false;
            runState.FieldRequisitionCharges--;
            return true;
        }
        internal void RefundZombieModeFieldRequisitionCharge(string reason)
        {
            if (runState != null) runState.FieldRequisitionCharges++;
        }
        private bool IsZombieModeRunValid(int id) { return id>0 && id==runState.RunId; }
        private bool IsZombieModeBossWave(int wave) { return wave%5==0; }
        private float GetZombieModeNpcServicePriceMultiplier() { return 1f; }
        private bool TryGiveZombieModeItemToPlayerOrDrop(int id) { return ItemGrant(id); }
        private bool ApplyZombieModeNurseServiceEffect(int id) { return NurseEffect(id); }
        private bool IsZombieModeMerchantBulletStock(ZombieModeNpcCatalog.MerchantStockEntry entry) { return false; }
        private bool TryGiveZombieModeMerchantAmmoForEquippedWeapon(ZombieModeNpcCatalog.MerchantStockEntry entry) { throw new InvalidOperationException("Unexpected ammo branch"); }
        internal int AvailableQuality;
        private int[] GetZombieModeMerchantModeECategoryPoolIds(ZombieModeNpcCatalog.MerchantStockEntry entry) { return new[] { AvailableQuality }; }
        private int PickZombieModeStrictQualityCandidate(int[] pool, int min, int max) { return min <= pool[0] && pool[0] <= max ? pool[0] : -1; }
        private string[] GetZombieModeMerchantGrantTagAliases(string tag) { return new[] { tag }; }
        private int FindRandomItemTypeByTags(string[] tags, int min, int max) { return -1; }
        private bool TryGiveRandomZombieModeMerchantItemFromModeEPool(ZombieModeNpcCatalog.MerchantStockEntry entry) { return TryGiveZombieModeItemToPlayerOrDrop(AvailableQuality); }
        private void RegisterZombieModeRunOnlyObject(int id,ZombieModeRunOnlyObjectKind kind,GameObject obj,UnityEngine.Object target,Action cleanup) { Cleanups.Add(cleanup); }
        private void RemoveZombieModeRunOnlyObjectRecord(GameObject target)
        {
            Probe.Trace.Add("remove-record:"+target.name);
            Action cleanup;
            if(ObjectCleanups.TryGetValue(target,out cleanup)) { cleanup(); ObjectCleanups.Remove(target); }
        }
        private void RebuildZombieModeMeleeWeaponModifiers() { }
        private void RestoreZombieModeMeleeWeaponModifiers() { }
        private void HandleZombieModePlayerHealthChangedForOptions(Health health) { }
        private void RemoveZombieModePhase2ContractRuntimeEffects() { Probe.Trace.Add("phase2-remove"); }
        internal void RegisterEffects() { EnsureZombieModeOptionPlayerHealthListener(); EnsureZombieModeProjectileSpreadListener(); }
        internal GameObject CreateCourier() { return CreateZombieModeTemporaryCourierNpc(new Vector3()); }
        internal void AddSpreadSnapshot(int id)
        {
            var snapshot=new ZombieModeProjectileSpreadSnapshot();
            snapshot.ModifierRecords.Add(new BossRushStatModifierRecord());
            zombieModeProjectileSpreadSnapshots.Add(id,snapshot);
        }
        internal int SnapshotCount { get { return zombieModeProjectileSpreadSnapshots.Count; } }
        internal void RebuildSpread() { RebuildZombieModeProjectileSpreadState(); }
        internal float GunTradeoff(ZombieModeRewardType reward) { return GetZombieModeOptionTradeoffGunDamagePenalty(reward); }
        internal float ReloadTradeoff(ZombieModeRewardType reward) { return GetZombieModeOptionTradeoffReloadSpeedPenalty(reward); }
    }
}

// This original fixture executes offline; slot/network semantics are tested in ZombieCoopFlow.
namespace BossRush { internal sealed partial class ZombieModeRuntimeModule { private bool IsCoopZombieLocalAssetCurrent() { return true; }
    // BossRushCoop 来自 CoopOfflineStubs（断开）；联网奖励命令必须走不到这里，走到即失败。
    private int coopZombieCompletedRewardWave = -1, coopZombieLocalRewardWave = -1;
    private bool coopZombiePersonalDeath;
    private object zombieModeRewardUiToken;
    private void SendCoopZombieCommand(string action, int value = 0, string text = null, bool flag = false, bool repeat = false) { throw new InvalidOperationException("Offline fixture"); }
} }
