using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal struct SceneRuntimeContext { internal Scene Scene; }
    internal class Module
    {
        public virtual void OnSceneLoaded(SceneRuntimeContext context) {}
        public virtual void OnUpdate(float delta, float realDelta) {}
    }

    // Keep the real route gate, retry timer, attachment loop and cleanup. Stub the island session and UI.
    // 联机版的天空岛模块每帧先推一下联机运行时；这份夹具不验联机，给空替身。
    sealed class SkyIslandCoopRuntime { public void Tick() { } }
    partial class SkyBoatProbe : Module
    {
        private SkyIslandCoopRuntime coop = null;
        private readonly ModBehaviour owner;
        private readonly Prelude prelude = new Prelude();
        private int attempts, cachedSceneHandle;
        private bool cachedBaseHub, announcePending, bundleWarned, returnLightingPending;
        private float nextAttempt, returnLightingFollowUpAt;
        private List<InteractableBase> boatGroup;
        private SkyIslandDepartureInteractable departure;
        private static class Time { internal static float unscaledTime; }
        private static class Debug { public static void Log(string s) {} public static void LogWarning(string s) {} }
        private static string DescribeLighting() { return ""; }
        private static class SceneLoader { public static bool IsSceneLoading; }
        private static class LevelManager { public static bool LevelInitializing, LevelInited=true; }
        private static class L10n { public static string T(string a, string b) { return b; } }
        private class Prelude { public bool RouteUnlocked; public void Tick() {} public void Schedule() {} }
        private class SkyIslandSession { public bool IsClosed; }
        private static class SkyIslandNoteBridge { public static void Tick() {} public static void RequestSync() {} }
        private static class SkyIslandRaidLease
        {
            public const string BundleRelativePath = "island";
            public static bool IsBundleDeployed() { return true; }
            public static string MissingBundle() { return null; }
        }
        private class SkyIslandDepartureInteractable : InteractableBase
        {
            public void Bind(ModBehaviour mod, Prelude intro) {}
        }
        private static class NPCInteractionGroupHelper
        {
            internal static bool FailOnce;
            public static List<InteractableBase> PrepareGroupedInteractionOwner(InteractableBase b, string tag) { return b.Entries; }
            public static T AddSubInteractable<T>(Transform parent,string label,List<InteractableBase> group,Action<T> bind)
                where T : InteractableBase, new()
            {
                if (FailOnce) { FailOnce=false; return null; }
                var item = new GameObject(label).AddComponent<T>();
                item.transform.SetParent(parent);
                bind(item);
                group.Add(item);
                return item;
            }
        }
        public SkyBoatProbe(ModBehaviour mod) { owner=mod; Time.unscaledTime=0; OnRouteOpened(); }
        public void Tick(bool unlocked=true) { prelude.RouteUnlocked=unlocked; Time.unscaledTime++; OnUpdate(1,1); }
        public void Rearm(bool failOnce=false) { NPCInteractionGroupHelper.FailOnce=failOnce; ScheduleEntry(); }
        public bool Attached(InteractableBase boat) { return departure!=null && boat.Entries.Contains(departure); }
    }

    internal sealed partial class UIAndSignsRuntimeModule
    {
        private static InteractableBase Boat(Scene scene)
        {
            var boat = new GameObject("Interact") {scene=scene}.AddComponent<InteractableBase>();
            boat.transform.parent = new GameObject("Prfb_BoatBetweenBaseAndFarm").transform;
            return boat;
        }

        internal void ProbeBothEntries()
        {
            owner.Runtime=this;
            var sky=new SkyBoatProbe(owner);
            int scans=0;
            var world=new List<InteractableBase>();
            UnityEngine.Object.BoatQuery=()=>{ scans++; return world.ToArray(); };
            sky.Tick(false);
            Program.Check(scans==0, "locked route does not request candidates");
            var retry=FindInteractionTargets(10);
            for (int i=0; i<12; i++) { retry.MoveNext(); sky.Tick(); }
            Program.Check(scans<=1 && ModBehaviour.Critical==0 && owner.Messages==0,
                "absent pier shares the empty result with sky, scans="+scans);

            var pier=new Scene {name="Base_SceneV2_Sub_01",handle=2};
            SceneManager.Loaded.Add(pier);
            var first=Boat(pier);
            world.Add(first);
            sky.Rearm(true);
            int prior=scans;
            sky.Tick();
            Program.Check(!sky.Attached(first) && owner.Messages==0,"failed attachment still waits to announce");
            retry=FindInteractionTargets(10);
            while (retry.MoveNext()) {}
            sky.Tick();
            Program.Check(scans==prior+1 && first.Entries.OfType<BossRushInteractable>().Count()==1
                && sky.Attached(first) && first.Entries.Count==2 && owner.Messages==1,
                "late-loaded mod, retry and both options share one lookup: scans="+(scans-prior));

            var firstOptions=first.Entries.ToArray();
            UnityEngine.Object.Destroy(first.gameObject);
            Program.Check(first==null && firstOptions.All(item=>item==null), "unloading destroys the pier and both options");
            SceneManager.Loaded.Remove(pier);
            world.Clear();
            pier.handle=3;
            SceneManager.Loaded.Add(pier);
            OnSceneLoaded(new SceneRuntimeContext { Scene=pier });
            var second=Boat(pier);
            world.Add(second);
            sky.Rearm();
            prior=scans;
            retry=FindInteractionTargets(10);
            while (retry.MoveNext()) {}
            sky.Tick();
            Program.Check(scans==prior+1 && second.Entries.Count==2
                && sky.Attached(second) && owner.Messages==1, "reloaded pier replaces previous scene; no repeat announcement");
            sky.Tick(false);
            Program.Check(second.Entries.Single() is BossRushInteractable, "clearing the route leaves the base option intact");
            UnityEngine.Object.Destroy(second.gameObject);
            SceneManager.Loaded.Remove(pier);
        }
    }
}
