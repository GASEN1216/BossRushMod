using System;
using System.Linq;
using BossRush;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Program
{
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static FlightTotemRuntimeModule Create(out ModBehaviour host)
    {
        host = new ModBehaviour();
        var module = new FlightTotemRuntimeModule();
        module.OnAwake(host);
        return module;
    }

    private static void Ordered(params string[] events)
    {
        int previous = -1;
        foreach (string entry in events)
        {
            int index = TestTrace.Events.IndexOf(entry);
            Assert(index > previous, "Missing or out-of-order event: " + entry);
            previous = index;
        }
    }

    private static void CheckConfigured(Item item)
    {
        Assert(item.Variables.GetString(FlightConfig.VAR_MAX_UPWARD_SPEED) == "10", "Upward speed changed");
        Assert(item.Variables.GetString(FlightConfig.VAR_ACCELERATION_TIME) == "0.3s", "Acceleration time changed");
        Assert(item.Variables.GetString(FlightConfig.VAR_STARTUP_STAMINA) == "5", "Startup stamina changed");
        Assert(item.Variables.GetString(FlightConfig.VAR_FLIGHT_STAMINA_DRAIN) == "50/s", "Flight drain changed");
        Assert(item.Variables.Displays.Count(entry => entry.Value) == 5, "The Dash action and four effective flight stats are shown");
        item.Variables.Values["RF_old"] = "preserve";
        item.Variables.Values[FlightConfig.VAR_DESCENT_SPEED] = "-2";
        item.Variables.Displays[FlightConfig.VAR_DESCENT_SPEED] = true;
        FlightTotemRuntimeModule.ConfigureFlightTotemEquipment(item);
        Assert(!item.Variables.Displays[FlightConfig.VAR_DESCENT_SPEED] && item.Variables.GetString("RF_old") == "preserve",
            "Refresh hides old glide data without rewriting reforge history");
    }

    private static void TestRestoreBeforeEquip()
    {
        TestTrace.Reset();
        ModBehaviour host;
        var owner = Create(out host);
        var other = new Item(42);
        var saved = new Item(FlightConfig.TotemTypeIdBase);
        saved.Variables.Set(FlightConfig.VAR_MAX_UPWARD_SPEED, "7.5");
        saved.Variables.Set(FlightConfig.VAR_ABILITY_KEY, "腾云");
        saved.Variables.Set("RF_old", "keep");
        ItemStatsSystem.Data.ItemTreeData.Load(other);
        ItemStatsSystem.Data.ItemTreeData.Load(saved);
        Assert(other.Variables.Values.Count == 0 && saved.Variables.GetString("RF_old") == "keep",
            "Loading must preserve other items and reforge history");
        CheckConfigured(saved);
        string abilityKey = saved.Variables.GetString(FlightConfig.VAR_ABILITY_KEY);
        L10n.English = true;
        FlightTotemRuntimeModule.InjectFlightTotemStatLocalizations();
        Assert(LocalizationHelper.Values[abilityKey] == "Soar", "Loaded values must localize even after a language switch");
        owner.OnDestroy();
        saved.Variables.Set(FlightConfig.VAR_MAX_UPWARD_SPEED, "7.5");
        ItemStatsSystem.Data.ItemTreeData.Load(saved);
        Assert(saved.Variables.GetString(FlightConfig.VAR_MAX_UPWARD_SPEED) == "7.5", "A destroyed owner must stop observing loads");
    }

    private static void TestInitializationOwnershipAndReuse()
    {
        TestTrace.Reset();
        var itemA = new Item(FlightConfig.TotemTypeIdBase);
        ItemAssetsCollection.Responses.Enqueue(() => itemA);
        ModBehaviour hostA;
        var ownerA = Create(out hostA);
        ownerA.InitializeFlightTotemSystem();
        Ordered("ability.ensure", "effect.ensure", "bundle:flight_totem", "item:500010",
            "display:" + FlightConfig.VAR_GLIDING_STAMINA_DRAIN, "localize:BossRush_FlightTotem");
        CheckConfigured(itemA);
        Assert(LocalizationHelper.Values["BossRush_FlightTotem"] == FlightConfig.Instance.DisplayNameCN,
            "First initialization must inject the current language");
        Assert(LocalizationHelper.Values["Item_500010_Desc"] == FlightConfig.Instance.DescriptionCN,
            "The item ID description key must remain available");

        L10n.English = true;
        ownerA.InitializeFlightTotemSystem();
        Assert(EquipmentFactory.LoadCalls == 1 && ItemAssetsCollection.InstantiateCalls == 1,
            "One owner must not repeat bundle loading or item creation");
        Assert(LocalizationHelper.Values["BossRush_FlightTotem"] == FlightConfig.Instance.DisplayNameEN,
            "Repeated initialization must still refresh localization in the current language");

        EquipmentFactory.LoadResult = 0;
        var itemB = new Item(FlightConfig.TotemTypeIdBase);
        ItemAssetsCollection.Responses.Enqueue(() => itemB);
        ModBehaviour hostB;
        var ownerB = Create(out hostB);
        ownerB.InitializeFlightTotemSystem();
        Assert(EquipmentFactory.LoadCalls == 2 && ItemAssetsCollection.InstantiateCalls == 2,
            "A second owner must initialize independently even when its bundle was automatically loaded");
        CheckConfigured(itemB);
        Assert(!ReferenceEquals(itemA, itemB), "Owner-specific loaded instances must remain separate");
        ownerA.OnDestroy();
        ownerB.InitializeFlightTotemSystem();
        Assert(EquipmentFactory.LoadCalls == 2, "Destroying another owner must not reset this owner's initialization");
    }

    private static void TestFailureLatch()
    {
        TestTrace.Reset();
        EquipmentFactory.FailLoad = true;
        ModBehaviour host;
        var owner = Create(out host);
        owner.InitializeFlightTotemSystem();
        Assert(EquipmentFactory.LoadCalls == 1 && ItemAssetsCollection.InstantiateCalls == 0,
            "A failed bundle load must stop item creation");
        Assert(LocalizationHelper.Values.ContainsKey("BossRush_FlightTotem"),
            "Factory failure must retain the following localization phase");
        EquipmentFactory.FailLoad = false;
        owner.InitializeFlightTotemSystem();
        Assert(EquipmentFactory.LoadCalls == 1, "The original initialization latch must remain set after failure");

        ItemAssetsCollection.Responses.Enqueue(() => { throw new InvalidOperationException("missing prefab"); });
        var second = Create(out host);
        second.InitializeFlightTotemSystem();
        Assert(EquipmentFactory.LoadCalls == 2 && ItemAssetsCollection.InstantiateCalls == 1,
            "An item failure must be isolated to its owner");
        second.InitializeFlightTotemSystem();
        Assert(ItemAssetsCollection.InstantiateCalls == 1, "Item failure must keep the original non-retry behavior");

        ItemAssetsCollection.Responses.Enqueue(() => null);
        var third = Create(out host);
        third.InitializeFlightTotemSystem();
        Assert(!TestTrace.Events.Any(entry => entry.StartsWith("set:")),
            "Missing item results must not be configured");
    }

    private static void TestSceneWaitAndCleanup()
    {
        TestTrace.Reset();
        ItemAssetsCollection.Responses.Enqueue(() => new Item(FlightConfig.TotemTypeIdBase));
        ModBehaviour host;
        var owner = Create(out host);
        owner.InitializeFlightTotemSystem();
        TestTrace.Events.Clear();
        owner.SetupFlightTotemForScene(new Scene("Gameplay"));
        Ordered("ability.scene", "coroutine.start");
        Assert(host.Coroutines.Count == 1, "Gameplay scene setup must schedule exactly one equipment check");
        var routine = host.Coroutines[0];
        Assert(routine.MoveNext() && ((WaitForSeconds)routine.Current).Seconds == 0.5f,
            "Shared helper must wait its original half second");
        Assert(!TestTrace.Events.Contains("equipment.check"), "Equipment check ran before the helper wait");
        Assert(routine.MoveNext() && ReferenceEquals(routine.Current, ModBehaviour.FlightTotemSharedWait05sForRuntime),
            "Module must preserve the second shared half-second wait object");
        Assert(!TestTrace.Events.Contains("equipment.check"), "Equipment check ran before the module wait");
        Assert(!routine.MoveNext() && TestTrace.Events.Count(entry => entry == "equipment.check") == 1,
            "Equipment must be checked once after both original waits");

        TestTrace.Events.Clear();
        owner.SetupFlightTotemForScene(new Scene("Menu"));
        Assert(TestTrace.Events.SequenceEqual(new[] { "ability.scene" }) && host.Coroutines.Count == 1,
            "A non-gameplay scene must rebind without adding a delayed check");

        var effect = FlightTotemEffectManager.Instance;
        TestTrace.Events.Clear();
        owner.CleanupFlightTotemSystem();
        Ordered("ability.cleanup", "destroy:FlightTotemEffectManager");
        Assert(effect == null && FlightAbilityManager.Instance == null,
            "Cleanup must destroy both managers, including the effect component");
        owner.InitializeFlightTotemSystem();
        Assert(EquipmentFactory.LoadCalls == 1,
            "Existing system cleanup must not reset the item initialization latch");
        owner.OnDestroy();
    }

    public static int Main()
    {
        TestRestoreBeforeEquip();
        TestInitializationOwnershipAndReuse();
        TestFailureLatch();
        TestSceneWaitAndCleanup();
        Console.WriteLine("FlightTotemRuntimeModule PASS: ownership, initialization, reuse, failure, localization, waits, cleanup");
        return 0;
    }
}
