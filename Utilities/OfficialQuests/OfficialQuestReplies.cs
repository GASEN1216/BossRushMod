// ============================================================================
// OfficialQuestReplies.cs - 委托接下、交掉之后，对方当面回的那句话
// ============================================================================
// 各客户端的 Accept / Deliver 成功时把回话放进 out message。核心原先只拿 message 报失败原因，
// 八个客户端写好的回话一句也没出现过（2026-12-31）。
//
// 【什么时候说】官方任务页和完成面板开着时不说：对话要接管输入，会和它们抢。玩家关掉任务页，
//   眼前这位再用官方对话框开口。一次开页办了几件，按先后接着说；同一条接了当场就交掉的，只说交付那句。
// 【说不成就算了】回话只是表现，不参与接取、交付和发奖。任务挂在委托板、渡口工台上时没有人可说话；
//   走远、倒下、切图，或者挨了打，都不再说。说到一半挨打立刻收起，把手还给玩家。Esc 跳过剩下的。
// 【谁在说】用他身上现成的对话角色，和平时聊天同一个名字、同一张立绘。身上没有的（杰夫、小明、老吴，
//   还没聊过天的居民）在任务入口那个子物体上补一个，名字取官方任务页的同一个键，不碰 NPC 的根节点。
//   说话时照平时聊天站住、转过来，说完再站一会儿。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.Quests;
using UnityEngine;

namespace BossRush
{
    /// <summary>唯一 owner 是 <see cref="OfficialQuestRuntimeModule"/>：它接线、逐帧 Tick、切图与销毁时 Clear。</summary>
    internal sealed class OfficialQuestReplies
    {
        private const float MaxDistance = 6f;
        private const float StayAfter = 6f;
        /// <summary>一屏大约多少个汉字，西文字母按 0.45 个算。单独一句就超出的整句照放，不在句子中间断开。</summary>
        private const float PageWidth = 28f;
        private const string LineKey = "BossRush_QuestReply";

        private struct Reply
        {
            internal int QuestId;
            internal string Line;
        }

        private readonly List<Reply> waiting = new List<Reply>();
        private DuckovDialogueActor speaker;
        private CancellationTokenSource speaking;
        private float lastHealth;

        /// <summary>核心在接取 / 交付成功那一刻调，这时官方任务页还开着。没有任务页（读档重建、演练）就没有人可说话。</summary>
        internal void Add(int questId, string line, bool delivered)
        {
            QuestGiver giver = NPCInteractionGroupHelper.QuestGiverInView();
            DuckovDialogueActor actor = giver == null ? null : SpeakerOf(giver);
            if (actor == null || string.IsNullOrEmpty(line)) return;
            if (speaker != actor)
            {
                waiting.Clear();
                speaker = actor;
            }
            if (waiting.Count == 0 && speaking == null) lastHealth = float.MinValue;
            if (delivered) waiting.RemoveAll(reply => reply.QuestId == questId);
            waiting.Add(new Reply { QuestId = questId, Line = line });
        }

        /// <summary>没有回话要说时只有一次判断。</summary>
        internal void Tick()
        {
            if (waiting.Count == 0 && speaking == null) return;
            if (!FaceToFace())
            {
                Clear();
                return;
            }
            if (speaking != null || BossRushUI.IsOfficialHudHidden() || BossRushUI.IsGamePaused() || DialogueManager.IsDialogueActive) return;
            Speak().Forget();
        }

        internal void Clear()
        {
            waiting.Clear();
            if (speaking != null) speaking.Cancel();
        }

        /// <summary>人还在跟前、双方都好好的，而且从上一帧到现在没掉过血。</summary>
        private bool FaceToFace()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (speaker == null || !speaker.isActiveAndEnabled || SceneLoader.IsSceneLoading
                || player == null || player.Health == null || player.Health.IsDead) return false;
            float health = player.Health.CurrentHealth;
            bool hurt = health < lastHealth - 0.01f;
            lastHealth = health;
            return !hurt && (player.transform.position - speaker.transform.position).sqrMagnitude <= MaxDistance * MaxDistance;
        }

        private async UniTaskVoid Speak()
        {
            var pages = new List<string[]>();
            for (int i = 0; i < waiting.Count; i++) AddPages(pages, waiting[i].Line);
            waiting.Clear();
            var session = new CancellationTokenSource();
            speaking = session;
            UIInputManager.OnCancelEarly += Skip;
            DuckovDialogueActor actor = speaker;
            Attend(actor, true);
            try
            {
                await DialogueManager.ShowDialogueSequenceBilingual(actor, pages.ToArray(), LineKey, session.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[OfficialQuest] [WARNING] 委托回话没说出来: " + e.Message);
            }
            finally
            {
                UIInputManager.OnCancelEarly -= Skip;
                speaking = null;
                session.Dispose();
                Attend(actor, false);
            }
        }

        /// <summary>开口前站住、转向玩家，说完再站一会儿。官方的人没有这层控制器，照旧。阿稳没接通用接口，放他自己的说话动作。</summary>
        private static void Attend(DuckovDialogueActor actor, bool begin)
        {
            if (actor == null) return;
            try
            {
                INPCController body = actor.GetComponentInParent<INPCController>();
                if (body != null)
                {
                    if (begin) body.StartDialogue();
                    else body.EndDialogueWithStay(StayAfter);
                    return;
                }
                CourierNPCController courier = actor.GetComponent<CourierNPCController>();
                if (courier == null) return;
                if (begin)
                {
                    courier.FacePlayer();
                    courier.StartTalking(false);
                }
                else courier.StopTalking();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[OfficialQuest] [WARNING] 说话的人没转过来: " + e.Message);
            }
        }

        private void Skip(UIInputEventData input)
        {
            if (input == null || input.Used || speaking == null || !DialogueManager.IsDialogueActiveFor(speaker)) return;
            input.Use();
            speaking.Cancel();
        }

        private static DuckovDialogueActor SpeakerOf(QuestGiver giver)
        {
            // 余响的任务挂在检票台上，人站在台子后头。
            if ((int)giver.ID == NpcQuestCatalog.GiverIds[NpcQuestCatalog.YuXiang])
                return DialogueActorFactory.GetById(LastShiftYuXiang.BlueprintId);
            DuckovDialogueActor actor = giver.GetComponentInParent<DuckovDialogueActor>();
            if (actor != null) return actor;
            INPCController resident = giver.GetComponentInParent<INPCController>();
            bool official = Enum.IsDefined(typeof(QuestGiverID), giver.ID);
            // 岛上三位缺席时，任务由委托板、渡口工台、钟庭装置代收：没有人在，就没有人回话。
            if (resident == null && !official) return null;
            string nameKey = "Character_" + giver.ID;
            string portraitAsset = official ? null : SkyIslandUiArt.PortraitAssetName(resident.NpcId);
            Sprite portrait = official ? CodexPortraitCache.GetPortrait(nameKey)
                : SkyIslandUiArt.HasArt(portraitAsset) ? SkyIslandUiArt.GetPortrait(resident.NpcId) : null;
            return DialogueActorFactory.Create(giver.gameObject, "quest_giver_" + (int)giver.ID, nameKey, null, portrait);
        }

        /// <summary>按句断开，再把短句拼成一屏。断句与天空岛居民对话同一份实现。</summary>
        internal static void AddPages(List<string[]> pages, string line)
        {
            string page = null;
            foreach (string[] sentence in SkyIslandResidentDialogue.Split(line))
            {
                string next = sentence[0];
                if (page == null) { page = next; continue; }
                string joined = page + (page[page.Length - 1] < 0x80 && next[0] < 0x80 ? " " : string.Empty) + next;
                if (Width(joined) <= PageWidth) { page = joined; continue; }
                pages.Add(new[] { page, page });
                page = next;
            }
            if (page != null) pages.Add(new[] { page, page });
        }

        private static float Width(string text)
        {
            float width = 0f;
            for (int i = 0; i < text.Length; i++) width += text[i] < 0x2E80 ? 0.45f : 1f;
            return width;
        }
    }
}
