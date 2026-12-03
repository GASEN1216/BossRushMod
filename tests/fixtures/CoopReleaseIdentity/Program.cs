using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Duckov.Modding;
using FixtureHost;
using HarmonyLib;
using UnityEngine;
using GameMod = Duckov.Modding.ModBehaviour;

internal static class Program
{
    private const string Owner = "BossRushCoop.StandaloneActivation";
    private static int checks;
    private static string root;
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); checks++; Console.WriteLine("PASS " + message); }
    private static ModInfo Info(string folder, string name = "BossRushCoop")
    {
        return new ModInfo { path = Path.Combine(root, folder), name = name, displayName = "co-op fixture",
            description = "fixture description", version = "1.0.0", tags = "Gameplay", dllFound = true, publishedFileId = 123456 };
    }
    private static ModManager Manager()
    {
        var manager = new GameObject("manager").AddComponent<ModManager>();
        ModManager.Instance = manager; return manager;
    }
    private static Assembly Core()
    { return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BossRush"); }
    private static Assembly Wrapper()
    { return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "BossRushCoop"); }
    private static GameMod CoreComponent(GameMod wrapper)
    { return wrapper.gameObject.GetComponents().OfType<GameMod>().Single(c => c.GetType().FullName == "BossRush.ModBehaviour"); }
    private static int GateCount()
    {
        Patches patches = Harmony.GetPatchInfo(typeof(ModManager).GetMethod("ActivateMod"));
        return patches == null ? 0 : patches.Prefixes.Count(p => p.owner == Owner);
    }
    private static void NoHostSubscriptions()
    { Check(ModManager.SubscriberCount == 0, "entry does not retain official global event subscriptions"); }
    private static void NoStaticUnityOwner()
    {
        foreach (Type type in Wrapper().GetTypes())
            foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object value = field.GetValue(null);
                Check(!(value is UnityEngine.Object), "static entry field has no Unity owner: " + type.Name + "." + field.Name);
                Delegate callback = value as Delegate;
                if (callback != null) Check(!(callback.Target is UnityEngine.Object), "static delegate has no Unity owner");
            }
    }
    private static void Refused(ModManager manager, ModInfo info, bool originalMustNotRun)
    {
        int calls = State.OriginalActivateCalls, awake = State.CoreAwake, setup = State.CoreSetup;
        Check(manager.ActivateMod(info) == null, "mutually exclusive edition activation is refused: " + info.name);
        Check(State.CoreAwake == awake && State.CoreSetup == setup, "refusal does not initialize another core");
        if (originalMustNotRun) Check(State.OriginalActivateCalls == calls, "real Harmony prefix skips the loader before Assembly.LoadFrom");
    }
    private static void FailedEntryWasDestroyed()
    {
        var hosts = GameObject.Created.Where(g => g.name == "BossRushCoop").ToArray();
        Check(hosts.Length == 1 && hosts[0] == null, "failed official Setup destroys its wrapper GameObject");
        Check(hosts[0].GetComponents().All(c => c == null), "GameObject destruction cascades to every attached component");
    }
    private static void UnrelatedModStillWorks(ModManager manager)
    {
        int calls = State.OriginalActivateCalls;
        Check(manager.ActivateMod(Info("other", "Other")) != null, "unrelated official mod still activates");
        Check(State.OriginalActivateCalls == calls + 1, "narrow gate preserves unrelated loader calls");
    }
    private static void ColdStart(string scenario)
    {
        ModManager manager = Manager(); ModInfo info = Info("valid");
        Check(Core() == null, "cold process begins with no core dependency bound");
        GameMod entry = manager.ActivateMod(info);
        Check(entry != null && entry.GetType().FullName == "BossRushCoop.ModBehaviour", "official package name resolves the standalone entry");
        Check(!Wrapper().GetReferencedAssemblies().Any(a => a.Name == "BossRush"), "wrapper binary has no static BossRush AssemblyRef");
        Check(State.CoreAwake == 1 && State.CoreSetup == 1, "actual dynamically loaded core receives exactly one Awake and Setup");
        Check(Core().GetName().Name == "BossRush", "core assembly identity remains BossRush");
        Check(string.Equals(Path.GetFullPath(Core().Location), Path.Combine(info.path, "BossRush.dll"), StringComparison.OrdinalIgnoreCase), "core was loaded from its own package path");
        Check(ReferenceEquals(State.CoreMaster, manager), "official manager is forwarded to the real core type");
        Check(State.CoreInfo.path == info.path && State.CoreInfo.name == "BossRushCoop" && State.CoreInfo.version == "1.0.0"
            && State.CoreInfo.description == info.description && State.CoreInfo.publishedFileId == info.publishedFileId, "core receives the full original official ModInfo without changing resource path or entry name");
        GameMod core = CoreComponent(entry);
        Check(ReferenceEquals(core.gameObject, entry.gameObject), "wrapper and actual core component share the official lifetime owner");
        Check(GateCount() == 1, "one real Harmony prefix is installed");
        Refused(manager, Info("foreign", "BossRush"), true);
        Refused(manager, Info("valid"), true);
        Refused(manager, Info("valid", "bossrushcoop"), true);
        int awake = State.CoreAwake;
        try { entry.Setup(manager, info); throw new Exception("duplicate Setup unexpectedly succeeded"); }
        catch (InvalidOperationException) { Check(State.CoreAwake == awake, "duplicate official Setup cannot initialize the core twice"); }
        NoHostSubscriptions();
        if (scenario == "deactivate-throws") State.ThrowAt = "deactivate";
        if (scenario == "direct-destroy") UnityEngine.Object.Destroy(entry.gameObject);
        else manager.DeactivateMod(info);
        Check(entry == null && core == null && State.CoreDestroy == 1, "normal lifetime teardown destroys the actual core exactly once");
        Check(State.CoreDeactivate == 1, "OnBeforeDeactivate and OnDestroy notify the core only once, including an exception");
        Check(typeof(GameMod).IsAssignableFrom(core.GetType()) && core.GetType().GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) != null,
            "the attached runtime type retains the core private Unity message");
        FieldInfo coreField = entry.GetType().GetField("core", BindingFlags.NonPublic | BindingFlags.Instance);
        Check(coreField != null && ReferenceEquals(coreField.GetValue(entry), null), "wrapper drops its core reference after destruction");
        Check(GateCount() == 1, "core-loaded shutdown intentionally retains the process-level activation gate");
        Refused(manager, Info("foreign", "BossRush"), true);
        Refused(manager, info, true);
        Check(State.Logs.Any(x => x.Contains("Restart the game")), "denied hot switching tells the user to restart");
        UnrelatedModStillWorks(manager); NoHostSubscriptions(); NoStaticUnityOwner();
    }
    private static void LegacyFirst(bool instantiate)
    {
        ModManager manager = Manager();
        if (instantiate) Check(manager.ActivateMod(Info("foreign", "BossRush")) != null, "legacy official entry is active before co-op loading");
        else Assembly.LoadFrom(Path.Combine(root, "foreign", "BossRush.dll"));
        int awake = State.CoreAwake, setup = State.CoreSetup;
        Refused(manager, Info("valid"), false);
        Check(State.CoreAwake == awake && State.CoreSetup == setup, "active or dependency-only legacy binding is rejected before AddComponent");
        Check(Core().Location == Path.Combine(root, "foreign", "BossRush.dll"), "outside-package bound core is never silently reused");
        FailedEntryWasDestroyed();
        Check(GateCount() == 0, "entry rejection before installing a gate leaves no unrelated patch behind");
        UnrelatedModStillWorks(manager); NoHostSubscriptions(); NoStaticUnityOwner();
    }
    private static void LateOutsideBinding()
    {
        ModManager manager = Manager();
        // Load only the entry before observing real CLR dependency loading during Harmony installation.
        Assembly.LoadFrom(Path.Combine(root, "valid", "BossRushCoop.dll"));
        Check(Core() == null, "late-binding scenario starts without a core identity");
        bool injected = false;
        AssemblyLoadEventHandler handler = (sender, args) =>
        {
            if (injected || args.LoadedAssembly.GetName().Name == "BossRush") return;
            injected = true;
            Assembly.LoadFrom(Path.Combine(root, "foreign", "BossRush.dll"));
        };
        AppDomain.CurrentDomain.AssemblyLoad += handler;
        GameMod result;
        try { result = manager.ActivateMod(Info("valid")); }
        finally { AppDomain.CurrentDomain.AssemblyLoad -= handler; }
        Check(injected && Core() != null, "a real dependency load binds an outside core after startup checks");
        Check(result == null && State.CoreAwake == 0 && State.CoreSetup == 0, "CLR LoadFrom unification cannot start the outside core");
        Check(State.Logs.Any(s => s.Contains("outside its own package")), "the actual returned Assembly.Location is independently checked");
        FailedEntryWasDestroyed();
        Check(GateCount() == 1, "outside core binding retains the process guard after rejecting its Location");
        Refused(manager, Info("valid"), true); NoHostSubscriptions(); NoStaticUnityOwner();
    }
    private static void LoadFailure(string scenario)
    {
        ModManager manager = Manager();
        string package = scenario == "missing-core" ? "missing" : scenario == "wrong-identity" ? "wrongidentity"
            : scenario == "bad-type" ? "badtype" : "valid";
        if (scenario == "awake-throws") State.ThrowAt = "awake";
        if (scenario == "setup-throws") State.ThrowAt = "setup";
        Check(manager.ActivateMod(Info(package)) == null, "invalid or faulting core cannot complete official activation");
        FailedEntryWasDestroyed(); NoHostSubscriptions();
        Check(manager.GetActiveModBehaviour(Info(package)) == null, "failed entry is not registered as an active mod");
        if (scenario == "missing-core" || scenario == "wrong-identity")
        {
            Check(Core() == null && State.CoreAwake == 0 && State.CoreSetup == 0, "pre-core failure never constructs a core");
            Check(GateCount() == 0, "failure with no BossRush assembly removes the real Harmony gate");
            Check(manager.ActivateMod(Info("valid")) != null && State.CoreSetup == 1, "a valid package can recover after a pre-core failure in the same process");
        }
        else
        {
            Check(Core() != null && GateCount() == 1, "post-load failure preserves the non-unloadable assembly gate");
            Check(State.CoreAwake <= 1 && State.CoreSetup <= 1, "exception cleanup cannot initialize a second core");
            if (scenario != "bad-type") Check(State.CoreDestroy == 1, "partially initialized core is destroyed after Awake or Setup failure");
            if (scenario == "setup-throws") Check(State.CoreDeactivate == 1, "Setup failure still notifies the created core before destruction");
            Refused(manager, Info("foreign", "BossRush"), true); Refused(manager, Info("valid"), true);
        }
        UnrelatedModStillWorks(manager); NoHostSubscriptions(); NoStaticUnityOwner();
    }
    public static int Main(string[] args)
    {
        try
        {
            string scenario = args[0]; root = Path.GetFullPath(args[1]);
            if (scenario == "cold" || scenario == "direct-destroy" || scenario == "deactivate-throws") ColdStart(scenario);
            else if (scenario == "legacy-first" || scenario == "dependency-bound") LegacyFirst(scenario == "legacy-first");
            else if (scenario == "late-outside-binding") LateOutsideBinding();
            else LoadFailure(scenario);
            Console.WriteLine("CoopReleaseIdentity " + scenario + ": " + checks + " checks PASS"); return 0;
        }
        catch (Exception error) { Console.WriteLine(error); return 1; }
    }
}
