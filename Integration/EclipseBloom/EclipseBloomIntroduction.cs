using System;
using Duckov.MiniMaps;
using Duckov.Quests;
using Saves;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>Jeff 官方任务页的花冠引导。Mod 分槽事实为权威，死亡即撤销本次接取。</summary>
    [BossRushPack(BossRushPackIds.Arena)]
    internal sealed class EclipseBloomIntroduction : BossRushRuntimeModuleBase, IOfficialQuestClient
    {
        internal const int QuestId = 590215;
        private const string NameKey = "BossRush_EclipseBloom_Introduction_Name";
        private const string DescriptionKey = "BossRush_EclipseBloom_Introduction_Description";
        private const string ObjectiveKey = "BossRush_EclipseBloom_Introduction_Objective";
        private static EclipseBloomIntroduction current;
        private ModBehaviour owner;
        private OfficialQuestProjection projection;
        private EclipseBloomIntroductionPersistence persistence;
        private EclipseBloomIntroductionData data;
        private Health playerHealth;
        private QuestGiver jeff;
        private SimplePointOfInterest marker;
        private int openedSlot = -1;
        private bool abandonPending, committing, deliveryActive;
        private string coopAttempt;
        internal static string CoopAttempt { get { return current != null ? current.GetCoopAttempt() : null; } }
        private float nextJeffAttempt, nextMarkerAttempt;

        public override string ModuleName { get { return "EclipseBloomIntroduction"; } }
        /// <summary>接了引导、还没击败：这趟 37 号的花冠是任务目标，必须出现。</summary>
        internal static bool EncounterIsQuestObjective
        {
            get
            {
                return current != null && current.EnsureData() && !current.abandonPending
                    && current.data.Accepted && !current.data.Defeated && !current.data.Completed;
            }
        }

        internal static bool CanSpawnEncounter
        {
            get
            {
                return current != null && current.EnsureData() && current.persistence.Writable && !current.abandonPending
                    && (current.data.Completed || (current.data.Accepted && !current.data.Defeated));
            }
        }

        public override void OnAwake(ModBehaviour host)
        {
            owner = host;
            current = this;
            persistence = new EclipseBloomIntroductionPersistence(OnSlotChanged, BeforeCollectSaveData, CanFlushFacts);
            projection = host != null && host.OfficialQuestRuntime != null ? host.OfficialQuestRuntime.Projection : null;
            InjectLocalizations();
            if (projection != null) projection.Register(BuildBinding());
            else Debug.LogWarning("[EclipseBloomIntroduction] 官方任务核心尚未准备，花冠引导未注册");
            RefreshPlayerDeathSubscription();
        }

        internal static void InjectLocalizations()
        {
            LocalizationHelper.InjectLocalization(NameKey, L10n.T("雪原上的蚀日", "An Eclipse in the Snow"));
            LocalizationHelper.InjectLocalization(DescriptionKey, L10n.T(
                "37 号实验区雪地里冒出一株邪门花冠。走一趟常规出击去地图圈出的地方，把它放倒再回来给我个准信。折下来的残日盾片你自己留着。要是折在半道，这张单子我就先划掉，缓过气再来找我重开。",
                "An eerie bloom has sprouted out in the snows of Experimental Area 37. Head there on a regular run, put the Eclipse Bloom down, and bring me word back at base. Keep whatever shard breaks off it. If you drop on the way, I'll cross the job off until you come back ready to pick it up again."));
            LocalizationHelper.InjectLocalization(ObjectiveKey, L10n.T("蚀日花冠出没区域", "Eclipse Bloom area"));
        }

        private OfficialQuestBinding BuildBinding()
        {
            return new OfficialQuestBinding
            {
                QuestId = QuestId, GiverId = (int)QuestGiverID.Jeff,
                ObjectName = "BossRush_EclipseBloom_Introduction_OfficialQuest",
                NameKey = NameKey, DescriptionKey = DescriptionKey, Client = this,
                CanOffer = CanOffer, CanDeliver = CanDeliver,
                IsAccepted = () => data != null && data.Accepted && !abandonPending,
                IsDelivered = () => data != null && data.Completed,
                RewardPaid = () => data != null && data.Completed,
                StateStamp = () => data == null ? 0 : (data.Accepted && !abandonPending ? 1 : 0)
                    | (data.Defeated && !abandonPending ? 2 : 0) | (data.Completed ? 4 : 0),
                Accept = Accept, Deliver = Deliver, BeginDelivery = BeginDelivery, EndDelivery = EndDelivery,
                DeliverBlocked = () => L10n.T("先走一趟常规出击，把 37 号实验区那株蚀日花冠放倒再来找我。",
                    "Take a regular run first and put down that Eclipse Bloom in Experimental Area 37, then come back to me."),
                Tasks = new[] { new OfficialQuestTaskBinding
                {
                    TaskId = 1, Done = () => data != null && (data.Completed || data.Defeated) && !abandonPending,
                    Description = () => data != null && (data.Completed || data.Defeated) && !abandonPending
                        ? L10n.T("回基地向杰夫报个信；残日盾片留着自己用。", "Bring word back to Jeff at base. Keep the Residual Sun Shield Shard.")
                        : L10n.T("常规出击去 37 号实验区，放倒蚀日花冠。", "Take a regular run into Experimental Area 37 and bring down the Eclipse Bloom."),
                    ExtraHint = () => L10n.T("常规出击进 37 号区，地图上才有标圈。半道折了单子会撤掉，回基地找我再接。",
                        "The marked circle only shows on your map on a regular run into Experimental Area 37. Drop on the run and the job resets - come talk to me at base.")
                } }
            };
        }

        private static bool InBase()
        {
            LevelManager level = LevelManager.Instance;
            return level != null && level.IsBaseLevel && !SceneLoader.IsSceneLoading && LevelManager.AfterInit
                && EclipseBloomEncounterPlacement.IsLoaded(level.gameObject.scene);
        }
        private static bool PlayerAlive()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            return player != null && player.Health != null && !player.Health.IsDead;
        }
        private bool CanOffer()
        {
            return EnsureData() && persistence.Writable && !abandonPending && !data.Accepted && !data.Completed
                && InBase() && PlayerAlive();
        }
        private bool CanDeliver()
        {
            return EnsureData() && persistence.Writable && !abandonPending && data.Accepted && data.Defeated
                && !data.Completed && InBase() && PlayerAlive();
        }
        private bool Accept(out string message)
        {
            message = L10n.T("这张单子暂时记不上，缓口气再来。", "Can't write this one down right now. Check back shortly.");
            if (!CanOffer() || !Commit(new EclipseBloomIntroductionData { Accepted = true })) return false;
            message = L10n.T("常规出击去 37 号实验区，看看地图上的圈，注意脚下的雪。", "Take a regular run out to Experimental Area 37 and watch the marked circle on your map.");
            return true;
        }
        private bool Deliver(out string message)
        {
            message = L10n.T("还不到报账的时候。", "Not ready to wrap up yet.");
            if (!CanDeliver() || !Commit(new EclipseBloomIntroductionData { Completed = true })) return false;
            message = L10n.T("行，这事有准信了。那一片的雪气散不了，往后你再去 37 号区，多半还得碰上它。", "Good, that settles it. The chill out there won't clear anytime soon - you'll likely cross paths with it again in Area 37.");
            return true;
        }
        private bool BeginDelivery(Func<bool> collectAssets, out string message)
        {
            message = L10n.T("这会儿账本还没合上，待会儿再报给我。", "Books are tied up right now. Report back in a moment.");
            if (deliveryActive || !CanDeliver()) return false;
            // 本任务无现金、奖品或提交物；只锁住自己的事实采集，不额外保存玩家战利品。
            deliveryActive = true;
            message = null;
            return true;
        }
        private void EndDelivery(bool committed)
        {
            deliveryActive = false;
            if (persistence != null) persistence.RequestFlush();
        }
        private bool Commit(EclipseBloomIntroductionData value)
        {
            if (persistence == null || committing) return false;
            bool stored;
            committing = true;
            try { stored = persistence.Store(value, !deliveryActive); }
            finally { committing = false; }
            if (!stored) return false;
            data = value;
            if (projection != null) projection.NotifyProgressChanged(this);
            RefreshMapMarker();
            return true;
        }
        internal static void NotifyDefeated()
        {
            Scene target;
            if (!PlayerAlive() || !EclipseBloomEncounterPlacement.TryGetExplorationScene(out target)
                || EclipseBloomRuntimeModule.Current == null || EclipseBloomRuntimeModule.Current.OtherModeActive()) return;
            ApplyCoopDefeat(null);
        }

        private string GetCoopAttempt()
        {
            if (!EncounterIsQuestObjective) return null;
            if (coopAttempt == null) coopAttempt = Guid.NewGuid().ToString("N");
            return coopAttempt;
        }

        internal static bool ApplyCoopDefeat(string attempt)
        {
            EclipseBloomIntroduction value = current;
            if (value == null || !value.EnsureData()) return false;
            if (attempt != null && attempt != value.GetCoopAttempt()) return true;
            if (value.abandonPending || !value.data.Accepted || value.data.Defeated || value.data.Completed) return true;
            if (!value.Commit(new EclipseBloomIntroductionData { Accepted = true, Defeated = true })) return false;
            if (value.owner != null)
                value.owner.ShowMessage(L10n.T("蚀日花冠已击败，回基地向杰夫报告。残日盾片不用交走。",
                    "The Eclipse Bloom is defeated. Report to Jeff at base; keep the Residual Sun Shield Shard."));
            return true;
        }

        private bool EnsureData()
        {
            if (persistence == null || !LevelManager.AfterInit) return false;
            int slot;
            try { slot = SavesSystem.CurrentSlot; }
            catch (Exception) { return false; }
            if (slot < 0) return false;
            if (data == null || openedSlot != slot)
            {
                EclipseBloomIntroductionData loaded = persistence.Load();
                data = loaded;
                openedSlot = slot;
            }
            return data != null && !persistence.HasWriteBarrier;
        }
        private void OnSlotChanged()
        {
            data = null;
            openedSlot = -1;
            coopAttempt = null;
            abandonPending = false;
            deliveryActive = false;
            jeff = null;
            nextJeffAttempt = 0f;
            RemoveMapMarker();
        }
        private bool HasCurrentData()
        {
            if (data == null || openedSlot < 0) return false;
            try { return openedSlot == SavesSystem.CurrentSlot; }
            catch (Exception) { return false; }
        }
        private void RefreshPlayerDeathSubscription(bool noLevelManager = false)
        {
            CharacterMainControl player = noLevelManager ? null : CharacterMainControl.Main;
            Health next = player == null ? null : player.Health;
            if (playerHealth == next) return;
            // 死亡切图可能先换主角，再到模块回调；换订阅前消费旧主角的死亡事实。
            if (playerHealth != null && playerHealth.IsDead && HasCurrentData()) AbandonOnDeath();
            if (playerHealth != null) playerHealth.OnDeadEvent.RemoveListener(OnPlayerDied);
            playerHealth = next;
            if (playerHealth != null) playerHealth.OnDeadEvent.AddListener(OnPlayerDied);
        }
        private void OnPlayerDied(DamageInfo info)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null && player.Health == playerHealth && HasCurrentData()) AbandonOnDeath();
        }
        private void AbandonOnDeath()
        {
            // 已打开的本槽事实在切图/写屏障期间仍可撤销内存投影，不依赖 AfterInit 再次为真。
            if ((!HasCurrentData() && !EnsureData()) || data.Completed || (!data.Accepted && !abandonPending)) return;
            bool first = !abandonPending;
            abandonPending = true;
            coopAttempt = null;
            // 先关闭内存中的遭遇和官方 accepted 投影，写失败仍保留重试义务。
            if (Commit(new EclipseBloomIntroductionData())) abandonPending = false;
            if (projection != null) projection.NotifyProgressChanged(this);
            RemoveMapMarker();
            if (first && owner != null) owner.ShowMessage(L10n.T("本次花冠任务已自动放弃。回基地找杰夫可重新接取。",
                "The bloom quest was abandoned. Speak to Jeff at base to accept it again."));
        }
        private bool BeforeCollectSaveData()
        {
            if (deliveryActive) return false;
            if (abandonPending || (playerHealth != null && playerHealth.IsDead)) AbandonOnDeath();
            return !abandonPending;
        }
        private bool CanFlushFacts() { return !deliveryActive && !abandonPending; }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            RefreshPlayerDeathSubscription(context.NoLevelManager);
            if (marker != null && !EclipseBloomEncounterPlacement.IsLoaded(marker.gameObject.scene)) RemoveMapMarker();
            if (context.NoLevelManager || !InBase()) jeff = null;
        }
        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            RefreshPlayerDeathSubscription();
            if (abandonPending || (playerHealth != null && playerHealth.IsDead)) AbandonOnDeath();
            if (persistence != null && !deliveryActive) persistence.Tick();
            if (!EnsureData()) return;
            if (InBase() && jeff == null && Time.unscaledTime >= nextJeffAttempt)
            {
                nextJeffAttempt = Time.unscaledTime + 1f;
                if (OfficialQuestGiverLocator.TryFind(QuestGiverID.Jeff, out jeff) && projection != null) projection.PrepareGiver(jeff);
            }
            RefreshMapMarker();
        }

        private void RefreshMapMarker()
        {
            Scene target;
            bool visible = data != null && data.Accepted && !data.Defeated && !data.Completed && !abandonPending
                && PlayerAlive() && !SceneLoader.IsSceneLoading && EclipseBloomRuntimeModule.Current != null
                && !EclipseBloomRuntimeModule.Current.OtherModeActive()
                && EclipseBloomEncounterPlacement.TryGetExplorationScene(out target);
            if (!visible) { RemoveMapMarker(); return; }
            if (!EclipseBloomEncounterPlacement.TryGetExplorationScene(out target)) return;
            if (marker != null && marker.gameObject.scene.handle == target.handle) return;
            RemoveMapMarker();
            if (Time.unscaledTime < nextMarkerAttempt) return;
            nextMarkerAttempt = Time.unscaledTime + 2f;
            try
            {
                marker = SimplePointOfInterest.Create(EclipseBloomEncounterPlacement.ObjectiveAnchor,
                    MapPointSceneResolver.Resolve(EclipseBloomEncounterPlacement.SceneName), ObjectiveKey, null, false);
                if (marker == null) return;
                EclipseBloomEncounterPlacement.BindToScene(marker.gameObject, target);
                marker.Color = BossRushHudColors.WarningText;
                marker.ScaleFactor = 1.35f;
                marker.IsArea = true;
                marker.AreaRadius = 22f;
            }
            catch (Exception e)
            {
                RemoveMapMarker();
                ModBehaviour.DevLog("[EclipseBloomIntroduction] 地图目标圈创建失败，将重试: " + e.Message);
            }
        }
        private void RemoveMapMarker()
        {
            if (marker != null) UnityEngine.Object.Destroy(marker.gameObject);
            marker = null;
        }
        string IOfficialQuestClient.LogTag { get { return "[EclipseBloomIntroduction]"; } }
        bool IOfficialQuestClient.Ready { get { return EnsureData() || (abandonPending && HasCurrentData()); } }
        int IOfficialQuestClient.Slot { get { return openedSlot; } }
        void IOfficialQuestClient.BeginTick()
        {
            RefreshPlayerDeathSubscription();
            if (abandonPending || (playerHealth != null && playerHealth.IsDead)) AbandonOnDeath();
        }
        void IOfficialQuestClient.EndTick(bool dirty) { if (dirty) OfficialQuestGiverLocator.RefreshMarker(jeff); }
        void IOfficialQuestClient.RefreshMarkers() { OfficialQuestGiverLocator.RefreshMarker(jeff); }
        public override void OnDestroy()
        {
            if (playerHealth != null && playerHealth.IsDead) AbandonOnDeath();
            if (playerHealth != null) playerHealth.OnDeadEvent.RemoveListener(OnPlayerDied);
            playerHealth = null;
            if (projection != null) projection.UnregisterClient(this);
            RemoveMapMarker();
            if (persistence != null) persistence.Dispose();
            persistence = null;
            projection = null;
            data = null;
            jeff = null;
            owner = null;
            if (current == this) current = null;
        }
    }
}
