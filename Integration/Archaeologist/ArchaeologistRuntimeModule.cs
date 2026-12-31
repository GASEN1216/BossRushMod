// ============================================================================
// ArchaeologistRuntimeModule.cs - 考古学家的唯一 owner：基地常驻、嘀咕、开场、任务与百兽厅的入口
// ============================================================================
// 只在基地里存在。每秒看四次该不该在场；人不在基地、读档、切图时整个撤掉。进百兽厅算还在基地，人跟着走。
// 身上三个交互：聊天（主）、任务（官方 QuestGiver，编号 5910）、百兽厅（他提过以后才有，厅里不显示）。
// 对话在 ArchaeologistTalk，任务在 ArchaeologistQuests。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.Quests;
using Duckov.Quests.UI;
using Duckov.UI;
using Duckov.UI.DialogueBubbles;
using HarmonyLib;
using Saves;
using UnityEngine;

namespace BossRush
{
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal sealed class ArchaeologistRuntimeModule : BossRushRuntimeModuleBase
    {
        internal const string BlueprintId = "bestiary_archaeologist";
        internal const string LogTag = "[Archaeologist]";

        private const string QuestVerbKey = "BossRush_Archaeologist_Quests";
        /// <summary>同其他捏脸 NPC 的 8 m。原先 14 m 会逛到钟姨大巴（离家 11.7 m）旁边，抢走官方最近交互体的焦点。</summary>
        private const float WanderRadius = 8f;
        private const float MutterWithin = 13f;
        private const float GreetWithin = 3.4f;

        /// <summary>基地大厅中间，离杰夫十来米。</summary>
        private static readonly Vector3 Home = new Vector3(-5f, 0f, -66f);
        private static readonly FieldInfo GiverIdField = AccessTools.Field(typeof(QuestGiver), "questGiverID");

        internal static ArchaeologistRuntimeModule Current { get; private set; }

        private ArchaeologistPersistence persistence;
        private ArchaeologistData data;
        private ArchaeologistQuests quests;
        private ArchaeologistTalk talk;
        private CharacterMainControl npc;
        private DuckNpcMovement movement;
        private InteractableBase talkOwner;
        private ArchaeologistHallInteractable hallOption;
        private List<InteractableBase> group;
        private QuestGiver giver;
        private int openedSlot = -1, spawnTicket, lastMutter = -1, lastChat = -1;
        internal int LastTracksDay = -1, LastTracksSlot = -1, LastFalseMoonSlot = -1;
        internal int LastMyriadSlot = -1, LastSurveySlot = -1;
        private bool spawning, approaching;
        private float tick, retryAt, readySince = -1f, nextMutter, approachUntil;

        public override string ModuleName { get { return "Archaeologist"; } }
        internal CharacterMainControl Npc { get { return npc; } }
        internal QuestGiver Giver { get { return giver; } }
        internal ArchaeologistData Data { get { return EnsureData() ? data : null; } }
        internal bool Writable { get { return EnsureData() && persistence.Writable; } }
        internal int Slot { get { return openedSlot; } }
        internal ArchaeologistPersistence Persistence { get { return persistence; } }

        /// <summary>他在图鉴里先写好的几种：没打过也看得到样子。</summary>
        internal static bool IsNoted(string familyId)
        {
            return Current != null && Current.Data != null && Current.Data.Met
                && (familyId == "gz_scav_duckling" || familyId == "gz_grass_pup" || familyId == "gz_slingshot_brat");
        }

        internal int NextChatLine()
        {
            int line = UnityEngine.Random.Range(0, ArchaeologistText.ChatCount);
            if (line == lastChat) line = (line + 1) % ArchaeologistText.ChatCount;
            lastChat = line;
            return line;
        }

        internal void NotifyQuests() { if (quests != null) quests.Changed(); }

        // ---------------- 生命周期 ----------------

        public override void OnAwake(ModBehaviour host)
        {
            Current = this;
            persistence = new ArchaeologistPersistence(OnSlotChanged);
            quests = new ArchaeologistQuests(this, host != null && host.OfficialQuestRuntime != null ? host.OfficialQuestRuntime.Projection : null);
            InjectLocalization();
        }

        internal static void InjectLocalization()
        {
            LocalizationHelper.InjectLocalization(ArchaeologistText.NameKey, ArchaeologistText.Name);
            LocalizationHelper.InjectLocalization("Character_" + ArchaeologistQuests.GiverId, ArchaeologistText.Name); // 官方任务页按这个键写给予者名字
            LocalizationHelper.InjectLocalization(QuestVerbKey, ArchaeologistText.QuestVerb);
            LocalizationHelper.InjectLocalization(ArchaeologistTalkInteractable.NameKey, ArchaeologistText.TalkVerb);
            LocalizationHelper.InjectLocalization(ArchaeologistHallInteractable.NameKey, ArchaeologistText.HollowPlace);
            ArchaeologistQuests.InjectLocalization();
        }

        private bool EnsureData()
        {
            if (persistence == null || !LevelManager.AfterInit) return false;
            int slot;
            try { slot = SavesSystem.CurrentSlot; }
            catch (Exception) { return false; }
            if (slot < 0) return false;
            if (data == null || openedSlot != slot) { data = persistence.Load(); openedSlot = slot; }
            return data != null && !persistence.HasWriteBarrier;
        }

        internal bool Commit(Action<ArchaeologistData> change)
        {
            if (!Writable) return false;
            ArchaeologistData next = data.Clone();
            change(next);
            if (!persistence.Store(next)) return false;
            data = next;
            return true;
        }

        private void OnSlotChanged()
        {
            data = null;
            openedSlot = -1;
            LastTracksDay = -1;
            LastTracksSlot = -1;
            LastFalseMoonSlot = -1;
            LastMyriadSlot = LastSurveySlot = -1;
            readySince = -1f;
            if (quests != null) quests.OnSlotChanged();
            Despawn();
        }

        internal static bool InBase()
        {
            LevelManager level = LevelManager.Instance;
            return level != null && level.IsBaseLevel && !SceneLoader.IsSceneLoading && LevelManager.AfterInit;
        }

        internal static bool PlayerFree()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            return player != null && player.Health != null && !player.Health.IsDead && InputManager.InputActived
                && View.ActiveView == null && !DialogueManager.IsDialogueActive && !BossRushConfirmDialog.IsOpen;
        }

        public override void OnSceneLoaded(SceneRuntimeContext context) { readySince = -1f; }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            persistence.Tick();
            if (talk != null) talk.Tick();
            tick -= unscaledDeltaTime;
            if (tick > 0f) return;
            tick = 0.25f;

            if (!InBase() || !EnsureData() || CharacterMainControl.Main == null)
            {
                readySince = -1f;
                if (npc != null || spawning) Despawn();
                return;
            }
            float now = Time.unscaledTime;
            if (readySince < 0f) readySince = now;
            if (npc == null)
            {
                if (!spawning && now >= retryAt && now - readySince > 1.5f) Spawn();
                return;
            }
            AttachGiver();
            ShowHallOption();
            // 回到基地那句话先说完，再轮到他自言自语。
            if (BeastHollowSession.Current != null) nextMutter = Mathf.Max(nextMutter, now + 12f);
            if (BeastHollowSession.Current != null || talk != null) return;
            if (!data.Met) Approach(now);
            else Mutter(now);
        }

        // ---------------- 来上班、下班 ----------------

        private void Spawn()
        {
            spawning = true;
            Vector3 at;
            if (data.Met || !NearPlayer(out at)) at = OnGraph(Home); // 头一回见面就在玩家旁边
            Vector3 facing = CharacterMainControl.Main.transform.position - at;
            facing.y = 0f;
            SpawnAsync(at, facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.back, ++spawnTicket).Forget();
        }

        private async UniTaskVoid SpawnAsync(Vector3 at, Vector3 facing, int ticket)
        {
            try
            {
                CharacterMainControl made = await DuckNpcSpawner.SpawnAsync(BlueprintId, at, facing, x => ticket == spawnTicket && InBase());
                if (ticket != spawnTicket || made == null)
                {
                    if (made != null) DuckNpcSpawner.Despawn(made);
                    else if (ticket == spawnTicket) retryAt = Time.unscaledTime + 30f;
                    return;
                }
                npc = made;
                movement = npc.gameObject.AddComponent<DuckNpcMovement>();
                movement.Bind(npc, OnGraph(Home), WanderRadius);
                movement.TurnAtCorners = true;
                DialogueActorFactory.CreateBilingual(npc.gameObject, BlueprintId, "考古学家", "Archaeologist", new Vector3(0f, 1.6f, 0f));
                NPCNameTagHelper.RegisterOriginalHealthBarName(npc.transform, ArchaeologistText.Name, 2.2f, LogTag);
                AttachTalk();
                nextMutter = Time.unscaledTime + 12f;
                Debug.Log(LogTag + " READY at=" + npc.transform.position);
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogTag + " 没能来上班，30 秒后再试：" + e.Message);
                if (ticket == spawnTicket) { retryAt = Time.unscaledTime + 30f; Despawn(); }
            }
            finally { if (ticket == spawnTicket) spawning = false; }
        }

        private void AttachTalk()
        {
            GameObject child = new GameObject("ArchaeologistTalk");
            child.SetActive(false);
            child.transform.SetParent(npc.transform, false);
            CapsuleCollider capsule = child.AddComponent<CapsuleCollider>();
            capsule.height = 2f;
            capsule.radius = 0.6f;
            capsule.center = Vector3.up;
            foreach (Collider other in npc.GetComponentsInChildren<Collider>(true))
                if (other != capsule) Physics.IgnoreCollision(capsule, other, true);
            talkOwner = child.AddComponent<ArchaeologistTalkInteractable>();
            group = NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(talkOwner, LogTag);
            hallOption = NPCInteractionGroupHelper.AddSubInteractable<ArchaeologistHallInteractable>(child.transform, "ArchaeologistHall", group);
            if (hallOption != null) hallOption.gameObject.SetActive(false);
            child.SetActive(true);
        }

        /// <summary>官方交互组只列激活着的组员：他提过底下那一层、人在基地上面时才亮出来。</summary>
        private void ShowHallOption()
        {
            if (hallOption == null) return;
            bool show = data != null && data.HollowKnown && BeastHollowSession.Current == null;
            if (hallOption.gameObject.activeSelf != show) hallOption.gameObject.SetActive(show);
        }

        /// <summary>官方任务页比人晚就绪时，下一拍再挂。</summary>
        private void AttachGiver()
        {
            if (giver != null || talkOwner == null || GiverIdField == null || QuestGiverView.Instance == null) return;
            LocalizationHelper.InjectLocalization(QuestVerbKey, ArchaeologistText.QuestVerb);
            giver = NPCInteractionGroupHelper.AddSubInteractable<QuestGiver>(talkOwner.transform, "ArchaeologistQuests", group, component =>
            {
                GiverIdField.SetValue(component, (QuestGiverID)ArchaeologistQuests.GiverId);
                component.spawnPOI = false;
                component.overrideInteractName = true;
                component._overrideInteractNameKey = QuestVerbKey;
                component.finishWhenTimeOut = false;
            });
            if (giver != null) quests.Prepare(giver);
            // 任务比「百兽厅」挂得晚，挪到它后面，选项顺序才是 聊天、任务、百兽厅。
            if (giver != null && hallOption != null && group.Remove(hallOption)) group.Add(hallOption);
        }

        private void Despawn()
        {
            spawnTicket++;
            spawning = false;
            approaching = false;
            if (talk != null) { talk.Cancel(); talk = null; }
            if (BeastHollowSession.Current != null) BeastHollowSession.Current.Close("archaeologist_left");
            CharacterMainControl old = npc;
            npc = null;
            movement = null;
            talkOwner = null;
            hallOption = null;
            group = null;
            giver = null;
            if (old == null) return;
            try
            {
                DialogueActorFactory.Remove(old.gameObject);
                old.gameObject.SetActive(false);
                DuckNpcSpawner.Despawn(old);
            }
            catch (Exception e) { Debug.LogWarning(LogTag + " 回收失败：" + e.Message); }
        }

        private static Vector3 OnGraph(Vector3 wish)
        {
            if (AstarPath.active == null) return wish;
            Pathfinding.NNInfo near = AstarPath.active.GetNearest(wish, Pathfinding.NNConstraint.Walkable);
            return near.node != null ? near.position : wish;
        }

        /// <summary>主角身边五六米、走得到、看得见的一处。</summary>
        private static bool NearPlayer(out Vector3 at)
        {
            at = Home;
            if (AstarPath.active == null) return false;
            Vector3 me = CharacterMainControl.Main.transform.position;
            Pathfinding.GraphNode mine = AstarPath.active.GetNearest(me, Pathfinding.NNConstraint.Walkable).node;
            if (mine == null) return false;
            int wall = Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask.value;
            for (float radius = 6f; radius >= 2.5f; radius -= 1.2f)
                for (int i = 0; i < 12; i++)
                {
                    Vector3 wish = me + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * radius;
                    Pathfinding.NNInfo near = AstarPath.active.GetNearest(wish, Pathfinding.NNConstraint.Walkable);
                    if (near.node == null || near.node.Area != mine.Area || (near.position - wish).sqrMagnitude > 0.6f) continue;
                    if (Physics.Linecast(me + Vector3.up, near.position + Vector3.up, wall, QueryTriggerInteraction.Ignore)) continue;
                    at = near.position;
                    return true;
                }
            return false;
        }

        // ---------------- 在基地里 ----------------

        /// <summary>头一回见面：小跑过来，走到跟前就开口。</summary>
        private void Approach(float now)
        {
            if (now - readySince < 3f || !PlayerFree()) return;
            CharacterMainControl player = CharacterMainControl.Main;
            float distance = Vector3.Distance(player.transform.position, npc.transform.position);
            if (distance <= GreetWithin)
            {
                approaching = false;
                movement.DisablePlayerFollow();
                StartTalk(true);
                return;
            }
            if (!approaching)
            {
                approaching = true;
                approachUntil = now + 9f;
                movement.FollowStop = 2.2f;
                movement.EnablePlayerFollow(player.transform);
            }
            else if (now > approachUntil)
            {
                approaching = false;
                Vector3 at;
                if (distance > 9f && NearPlayer(out at)) npc.SetPosition(at + Vector3.up * 0.05f);
            }
        }

        private void Mutter(float now)
        {
            if (now < nextMutter) return;
            nextMutter = now + UnityEngine.Random.Range(22f, 45f);
            if (!PlayerFree() || Vector3.Distance(CharacterMainControl.Main.transform.position, npc.transform.position) > MutterWithin) return;
            int line = UnityEngine.Random.Range(0, ArchaeologistText.MutterCount);
            if (line == lastMutter) line = (line + 1) % ArchaeologistText.MutterCount;
            lastMutter = line;
            movement.PauseFor(3.5f);
            Say(ArchaeologistText.Mutter(line), 3f);
        }

        internal void Say(string text, float seconds)
        {
            if (npc == null) return;
            try { DialogueBubblesManager.Show(text, npc.transform, -1f, false, false, -1f, seconds).Forget(); }
            catch (Exception e) { ModBehaviour.DevLog(LogTag + " 气泡没出来：" + e.Message); }
        }

        internal bool CanTalk { get { return npc != null && talk == null && data != null && InBase(); } }

        internal bool CanOfferHollow { get { return CanTalk && data.HollowKnown && BeastHollowSession.Current == null && !BossRushConfirmDialog.IsOpen; } }

        /// <summary>问下不下去：头一回聊天说完，或者按他身上的「百兽厅」。</summary>
        internal void OfferHollow()
        {
            if (npc == null || data == null || BeastHollowSession.Current != null || !PlayerFree()) return;
            if (movement != null) movement.PauseFor(6f);
            npc.SetAimPoint(CharacterMainControl.Main.transform.position);
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = ArchaeologistText.HollowTitle, Body = ArchaeologistText.HollowBody,
                ConfirmLabel = ArchaeologistText.HollowConfirm, CancelLabel = ArchaeologistText.HollowCancel,
                Danger = false, Anchor = npc.gameObject, OnConfirm = Descend
            });
        }

        private void Descend()
        {
            if (npc == null || data == null || BeastHollowSession.Current != null) return;
            // 站进厅里才记这一次；缺了东西没搭成，他得说没去成。
            BeastHollowSession.Enter(npc, data.Visits > 0, new HollowVisit(
                () => Commit(d => d.Visits++),
                () => Say(ArchaeologistText.HollowReturned, 3f),
                () => Say(ArchaeologistText.HollowMissed, 4f)));
        }

        internal void StartTalk(bool introduction)
        {
            if (!CanTalk || DialogueManager.IsDialogueActive) return;
            DuckovDialogueActor actor = DialogueActorFactory.Get(npc.gameObject);
            if (actor == null) return;
            if (movement != null) movement.HoldForDialogue();
            npc.SetAimPoint(CharacterMainControl.Main.transform.position);
            talk = new ArchaeologistTalk(this, actor);
            talk.Run(introduction, () =>
            {
                talk = null;
                if (movement != null) movement.ReleaseFromDialogue(2f);
            });
        }

        public override void OnDestroy()
        {
            Despawn();
            if (quests != null) quests.Dispose();
            if (persistence != null) persistence.Dispose();
            quests = null;
            persistence = null;
            data = null;
            if (Current == this) Current = null;
        }
    }

    public sealed class ArchaeologistTalkInteractable : BossRushBuildingInteractableBase
    {
        internal const string NameKey = "BossRush_Archaeologist_Talk";

        protected override string InteractNameKey
        {
            get
            {
                LocalizationHelper.InjectLocalization(NameKey, ArchaeologistText.TalkVerb);
                return NameKey;
            }
        }

        protected override string LogPrefix { get { return ArchaeologistRuntimeModule.LogTag + " "; } }
        protected override string InteractionGroupLabel { get { return ArchaeologistRuntimeModule.LogTag; } }

        protected override bool IsBuildingInteractable()
        {
            ArchaeologistRuntimeModule module = ArchaeologistRuntimeModule.Current;
            return module != null && module.CanTalk;
        }

        protected override void OnInteractCompleted()
        {
            ArchaeologistRuntimeModule module = ArchaeologistRuntimeModule.Current;
            if (module != null) module.StartTalk(module.Data != null && !module.Data.Met);
        }
    }

    /// <summary>考古学家身上第三个选项：直接问下不下百兽厅。</summary>
    public sealed class ArchaeologistHallInteractable : BossRushBuildingInteractableBase
    {
        internal const string NameKey = "BossRush_Archaeologist_Hall";

        protected override string InteractNameKey
        {
            get
            {
                LocalizationHelper.InjectLocalization(NameKey, ArchaeologistText.HollowPlace);
                return NameKey;
            }
        }

        protected override string LogPrefix { get { return ArchaeologistRuntimeModule.LogTag + " "; } }

        protected override bool IsBuildingInteractable()
        {
            ArchaeologistRuntimeModule module = ArchaeologistRuntimeModule.Current;
            return module != null && module.CanOfferHollow;
        }

        protected override void OnInteractCompleted()
        {
            ArchaeologistRuntimeModule module = ArchaeologistRuntimeModule.Current;
            if (module != null) module.OfferHollow();
        }
    }
}
