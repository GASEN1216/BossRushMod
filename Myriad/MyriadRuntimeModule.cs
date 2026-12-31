using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    [BossRushPack(BossRushPackIds.Myriad)]
    internal sealed class MyriadRuntimeModule : BossRushRuntimeModuleBase
    {
        internal static MyriadPersistence Persistence { get; private set; }
        internal static Transform SignpostAnchor { get; private set; }

        // 檐门屋提供局部锚点。未装配完成或正在拆除时没有路牌落点。
        internal static void BindSignpost(Transform anchor) { SignpostAnchor = anchor; }

        private ModBehaviour owner;
        private MyriadEntry entry;
        private readonly MyriadNotes notes = new MyriadNotes();
        private MyriadPattern? next;
        private float nextCheck;
        private readonly System.Random random = new System.Random();

        public override string ModuleName { get { return "Myriad"; } }

        public override void OnAwake(ModBehaviour host)
        {
            if (owner) return;
            owner = host;
            Persistence = new MyriadPersistence(OnSlotChanged);
            ModRaidSceneBridge.Register(MyriadRaidScene.Identity);
            ModMapTravelRuntimeModule.RegisterDeparture(MyriadRaidScene.SceneId, Depart);
            SceneLoader.onStartedLoadingScene += Loading;
        }

        private MyriadPattern NextBeat()
        {
            var story = Persistence.Load();
            if (!next.HasValue || next.Value == story.LastBeat) next = MyriadRules.NextPattern(random, story.LastBeat);
            return next.Value;
        }

        private void Depart(System.Action<string,bool> report)
        {
            string reason;
            if (!MyriadSession.CanTravel(owner, out reason)) { report(reason, true); return; }
            MyriadSession.EnterPaid(owner, NextBeat(), report);
        }

        private void DropEntry()
        {
            entry?.Dispose();
            entry = null;
        }

        private void OnSlotChanged()
        {
            next = null;
            notes.Reset();
            BindSignpost(null);
            DropEntry();
            Persistence?.Leaving();
            if (owner) owner.GetComponent<MyriadSession>()?.Cancel();
        }

        private void Loading(SceneLoadingContext context)
        {
            notes.Reset();
            BindSignpost(null);
            DropEntry();
            Persistence?.Leaving();
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            Persistence?.Tick();
            entry?.TickModel();
            if (!owner || Time.unscaledTime < nextCheck || SceneLoader.IsSceneLoading
                || !LevelManager.LevelInited || LevelManager.LevelInitializing) return;
            nextCheck = Time.unscaledTime + .8f;
            notes.Mirror(Persistence);
            var target = SceneManager.GetSceneByName("Base_SceneV2");
            if (!target.isLoaded || !SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name))
            {
                DropEntry();
                return;
            }
            if (entry != null && entry.Alive) return;
            DropEntry();
            if (owner.GetComponent<MyriadSession>() || !MyriadRaidScene.HasAssets() || !Persistence.Writable) return;
            try
            {
                entry = new MyriadEntry(target, owner, NextBeat());
            }
            catch (System.Exception ex)
            {
                DropEntry();
                ModBehaviour.CriticalLog("myriad-door", "[Myriad] entry failed " + ex);
                nextCheck = Time.unscaledTime + 30f;
            }
        }

        public override void OnDestroy()
        {
            SceneLoader.onStartedLoadingScene -= Loading;
            ModMapTravelRuntimeModule.UnregisterDeparture(MyriadRaidScene.SceneId);
            BindSignpost(null);
            ModRaidSceneBridge.Unregister(MyriadRaidScene.Identity);
            if (owner) owner.GetComponent<MyriadSession>()?.Cancel();
            DropEntry();
            Persistence?.Dispose();
            Persistence = null;
            owner = null;
        }
    }
}
