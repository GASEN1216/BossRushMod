using System;
using System.Reflection;
using BossRush;
using Saves;
using UnityEngine;

internal static class Program
{
    private static int checks;
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
    private static void Set(object target, string key, object value) { target.GetType().GetField(key, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value); }
    private static T Get<T>(object target, string key) { return (T)target.GetType().GetField(key, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target); }
    private static DangerousPrototypeCommission Setup(out DangerousPrototypeCommissionInteractable option)
    {
        SavesSystem.CurrentSlot = 2;
        LevelManager.AfterInit = true;
        LevelManager.Instance = new LevelManager { IsBaseLevel = true };
        CharacterMainControl.Main = new CharacterMainControl { Health = new Health() };
        SceneLoader.IsSceneLoading = false;
        ModBehaviour.Errors.Clear();
        DialogueManager.Requests.Clear();
        DangerousPrototypeCommissionPersistence.WrittenSlots.Clear();
        var module = new DangerousPrototypeCommission();
        module.OnAwake(new ModBehaviour());
        Attach(module, out option);
        Check(module.CanAccept, "eligible base player can start commission");
        return module;
    }
    private static void Attach(DangerousPrototypeCommission module, out DangerousPrototypeCommissionInteractable option)
    {
        var host = new GoblinInteractable();
        option = new DangerousPrototypeCommissionInteractable { Owner = module };
        host.Group.Add(option);
        Set(module, "host", host); Set(module, "option", option); Set(module, "nextScan", float.MaxValue);
    }
    private static void Complete(int index) { DialogueManager.Requests[index].Completion.SetResult(true); }
    private static void LateCase(string name, Action<DangerousPrototypeCommission, DangerousPrototypeCommissionInteractable> invalidate, bool mustCancel)
    {
        DangerousPrototypeCommissionInteractable option;
        var module = Setup(out option);
        module.Accept(option);
        Check(DialogueManager.Requests.Count == 1, name + ": dialogue suspended");
        invalidate(module, option);
        if (mustCancel) Check(DialogueManager.Requests[0].Token.IsCancellationRequested, name + ": cancelled promptly");
        Complete(0);
        Check(DangerousPrototypeCommissionPersistence.WrittenSlots.Count == 0, name + ": late callback cannot write any slot");
        module.OnDestroy();
        Check(SceneLoader.Subscribers == 0, name + ": loading subscription released");
        Check(ModBehaviour.Errors.Count == 0, name + ": no swallowed runtime exception");
    }
    private static void Tick(DangerousPrototypeCommission module) { Time.unscaledTime += 1.01f; module.OnUpdate(0f, 0f); }
    /// <summary>叮当靠报到进来：不在场时怎么跑都不扫场景；来了、换了、走了都能正确挂上与重挂。</summary>
    private static void HostRegistration()
    {
        SavesSystem.CurrentSlot = 2;
        LevelManager.AfterInit = true;
        LevelManager.Instance = new LevelManager { IsBaseLevel = true };
        CharacterMainControl.Main = new CharacterMainControl { Health = new Health() };
        SceneLoader.IsSceneLoading = false;
        ModBehaviour.Errors.Clear();
        DangerousPrototypeCommission.RegisterHost(new GoblinInteractable());
        var module = new DangerousPrototypeCommission();
        module.OnAwake(new ModBehaviour());
        Check(module.CanAccept, "registration case starts eligible");
        for (int i = 0; i < 120; i++) Tick(module);
        Check(UnityEngine.Object.SceneScans == 0, "absent Dingdang never triggers a scene scan");
        Check(Get<object>(module, "option") == null, "no option without a registered host");
        var hidden = new GoblinInteractable(); hidden.gameObject.activeInHierarchy = false;
        var first = new GoblinInteractable(); var second = new GoblinInteractable();
        DangerousPrototypeCommission.RegisterHost(null);
        DangerousPrototypeCommission.RegisterHost(hidden);
        AffinityManager.Level = 9;
        DangerousPrototypeCommission.RegisterHost(first); DangerousPrototypeCommission.RegisterHost(first);
        Tick(module);
        Check(first.Group.Count == 0, "registered host below the affinity gate gets no option");
        AffinityManager.Level = 10;
        Tick(module); Tick(module);
        Check(hidden.Group.Count == 0 && first.Group.Count == 1, "late eligibility attaches once to the active registered host");
        DangerousPrototypeCommission.RegisterHost(second);
        Tick(module);
        Check(second.Group.Count == 0, "a second host does not steal a live option");
        UnityEngine.Object.Destroy(first); UnityEngine.Object.Destroy(first.gameObject);
        Tick(module);
        Check(second.Group.Count == 1, "destroyed host falls back to another registered one");
        module.OnSceneLoaded(new SceneRuntimeContext());
        Check(second.Group.Count == 0, "scene change removes the option");
        Tick(module);
        Check(second.Group.Count == 1, "surviving host is re-attached after a scene change without re-registering");
        module.OnDestroy();
        Check(second.Group.Count == 0 && UnityEngine.Object.SceneScans == 0, "shutdown detaches and no path ever scanned the scene");
        Check(ModBehaviour.Errors.Count == 0, "registration path raised no swallowed exception");
    }
    private static void RaidRegistration()
    {
        var commission = new DangerousPrototypeCommission();
        commission.OnAwake(new ModBehaviour());
        var raid = new DangerousPrototypeRuntimeModule();
        MyriadWorld.Visit = new MyriadWorld { AdventureReady = false };
        for (int i = 0; i < 17; ++i) raid.Poll(1);
        Check(raid.GroundAttempts == 0, "moving floors cannot consume the bench placement budget");
        MyriadWorld.Visit.AdventureReady = true;
        raid.Poll(1);
        Check(raid.GroundAttempts == 1, "the bench can spawn after the floor settles");
        MyriadWorld.Visit = null;
        for (int i = 0; i < 24; i++) raid.Poll(1);
        Check(raid.GroundAttempts == 15, "missing host does not extend the bench placement budget");
        var first = new GoblinInteractable();
        first.gameObject.scene.handle = 1;
        first.gameObject.activeInHierarchy = false;
        var other = new GoblinInteractable();
        other.gameObject.scene.handle = 2;
        DangerousPrototypeCommission.RegisterHost(first);
        DangerousPrototypeCommission.RegisterHost(other);
        raid.Poll(1);
        Check(first.Group.Count == 0 && other.Group.Count == 0, "skip inactive and different-scene raid hosts");
        first.gameObject.activeInHierarchy = true;
        raid.Poll(1);
        Check(first.Group.Count == 1, "late raid host gets option after placement retries ended");
        var option = (DangerousPrototypeInteractable)first.Group[0];
        raid.Poll(1);
        Check(first.Group.Count == 1 && first.Group[0] == option && option.Runtime == raid, "later polls preserve the same entry");
        var token = raid.BeginDialogue();
        raid.Leave();
        Check(token.IsCancellationRequested && !raid.DialogueOpen, "scene exit cancels the old test dialogue");
        Check(option == null && first.Group.Count == 0, "scene exit detaches and destroys the old raid option");
        UnityEngine.Object.Destroy(first.gameObject);
        raid.Poll(2);
        Check(other.Group.Count == 1, "new area picks its registered host");
        raid.Leave();
        commission.OnDestroy();
        raid.Poll(2);
        Check(other.Group.Count == 0 && UnityEngine.Object.SceneScans == 0, "no stale host or scene scan after shutdown");
        Check(ModBehaviour.Errors.Count == 0, "raid registration raised no swallowed exception");
    }
    private static void Main()
    {
        HostRegistration();
        RaidRegistration();
        DangerousPrototypeCommissionInteractable option;
        var module = Setup(out option);
        module.Accept(new DangerousPrototypeCommissionInteractable { Owner = module });
        Check(DialogueManager.Requests.Count == 0, "foreign interactable cannot open commission");
        module.Accept(option); module.Accept(option);
        Check(DialogueManager.Requests.Count == 1, "double interaction cannot launch duplicate dialogues");
        Complete(0);
        Check(DangerousPrototypeCommissionPersistence.WrittenSlots.Count == 1
            && DangerousPrototypeCommissionPersistence.WrittenSlots[0] == 2, "normal completion writes original slot exactly once");
        Check(option == null, "completed commission destroys its interaction component with its object");
        module.OnDestroy();
        LateCase("slot event", (m, o) => { SavesSystem.CurrentSlot = 3; Get<DangerousPrototypeCommissionPersistence>(m, "persistence").ChangeSlot(); }, true);
        LateCase("silent slot drift", (m, o) => SavesSystem.CurrentSlot = 3, false);
        LateCase("scene event", (m, o) => m.OnSceneLoaded(new SceneRuntimeContext()), true);
        // The real root skips module ticks during loading; cancellation must use the event.
        LateCase("loading event without module tick", (m, o) => SceneLoader.StartLoading(), true);
        LateCase("death", (m, o) => { CharacterMainControl.Main.Health.IsDead = true; m.OnUpdate(0f, 0f); }, true);
        LateCase("new player", (m, o) => CharacterMainControl.Main = new CharacterMainControl { Health = new Health() }, false);
        LateCase("new level", (m, o) => LevelManager.Instance = new LevelManager { IsBaseLevel = true }, false);
        LateCase("NPC destroyed", (m, o) => UnityEngine.Object.Destroy(Get<GoblinInteractable>(m, "host").gameObject), false);
        LateCase("option destroyed", (m, o) => UnityEngine.Object.Destroy(o.gameObject), false);
        LateCase("shutdown", (m, o) => m.OnDestroy(), true);
        module = Setup(out option); module.Accept(option);
        GoblinNPCController oldController = Get<GoblinInteractable>(module, "host").Controller;
        Get<DangerousPrototypeCommissionPersistence>(module, "persistence").ChangeSlot();
        Check(oldController.Ends == 1, "cancellation releases NPC dialogue immediately even if backend hangs");
        Attach(module, out option); module.Accept(option);
        GoblinNPCController newController = Get<GoblinInteractable>(module, "host").Controller;
        Check(DialogueManager.Requests.Count == 2, "fresh interaction can restart after cancelled session");
        Complete(0);
        Check(!module.CanAccept && DangerousPrototypeCommissionPersistence.WrittenSlots.Count == 0, "stale finally cannot clear new dialogue owner");
        Check(newController.Ends == 0 && oldController.Ends == 1, "stale finally cannot end new NPC dialogue or repeat old cleanup");
        Complete(1);
        Check(DangerousPrototypeCommissionPersistence.WrittenSlots.Count == 1, "only the new dialogue commits");
        Check(newController.Ends == 1, "new dialogue releases its NPC exactly once");
        module.OnDestroy();
        Console.WriteLine("PrototypeCommissionLifecycle: PASS " + checks);
    }
}
