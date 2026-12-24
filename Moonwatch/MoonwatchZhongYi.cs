using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.MiniMaps;
using Duckov.UI.DialogueBubbles;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed class MoonwatchZhongYi
    {
        internal const string BlueprintId = "moonwatch_zhongyi";
        internal const string NameKey = "BossRush_Actor_moonwatch_zhongyi_Name";
        private const string DialogueKey = "BossRush_Moonwatch_ZhongYi";
        private static readonly Vector3 Facing = new Vector3(-1, 0, .6f);
        private const float CalloutRadius = 6;
        private static MoonwatchStory Story { get { return MoonwatchRuntimeModule.Story; } }
        private static readonly Vector3 ActorOffset = new Vector3(0f, 1.5f, 0f);
        private int generation;
        private bool spawning;
        private MoonwatchShow performance;
        private float retryAt;
        private CharacterMainControl owned;
        private GameObject ownedObject;
        private DuckovDialogueActor actor;
        private Conversation conversation;
        internal bool IsPresent { get { return owned != null && actor != null && owned.gameObject.activeInHierarchy; } }
        internal bool IsTalking { get { return conversation != null; } }

        internal void Spawn(GameObject entry)
        {
            if (!ReferenceEquals(ownedObject, null) && (ownedObject == null || !ownedObject.activeInHierarchy)) Despawn();
            if (spawning || IsPresent || Time.unscaledTime < retryAt) return;
            if (owned != null || conversation != null) Despawn();
            spawning = true;
            SpawnAsync(entry, ++generation).Forget();
        }

        private async UniTaskVoid SpawnAsync(GameObject entry, int request)
        {
            try
            {
                CharacterMainControl npc = await DuckNpcSpawner.SpawnAsync(BlueprintId, entry.transform.Find("Bus_Model/ZhongYi").position, entry.transform.rotation * Facing,
                    npcToAdopt => AdoptNpc(entry, request, npcToAdopt));
                if (request != generation || entry == null || !entry.activeInHierarchy || !entry.scene.isLoaded) return;
                if (npc == null || owned != npc) throw new InvalidOperationException("角色生成返回空或已失效");
                try { MoonwatchModels.DressConductor(npc); }
                catch (Exception e) { ModBehaviour.DevLog("[Moonwatch] 钟姨挂件 " + e.Message); }
                actor = DialogueActorFactory.Create(ownedObject, BlueprintId, NameKey, ActorOffset);
                if (actor == null) throw new InvalidOperationException("官方对话角色创建失败");
                Debug.Log(MoonwatchRaidScene.LogTag + " ZHONGYI_READY handle=" + entry.scene.handle
                    + " raid=" + RaidUtilities.CurrentRaid.ID + " at=" + npc.transform.position);
            }
            catch (Exception e)
            {
                if (request == generation)
                {
                    ReleaseOwnedNpc();
                    retryAt = Time.unscaledTime + 30f;
                    Debug.LogWarning(MoonwatchRaidScene.LogTag + " 钟姨没能生成，30 秒后再试：" + e.Message);
                }
            }
            finally
            {
                if (request == generation) spawning = false;
            }
        }

        private bool AdoptNpc(GameObject entry, int request, CharacterMainControl npc)
        {
            if (request != generation || entry == null || !entry.activeInHierarchy || !entry.scene.isLoaded) return false;
            // 配装还会异步等待。先归入口，卸载时也能清掉这只尚未配完装备的鸭。
            GameObject npcObject = npc.gameObject;
            npc.transform.SetParent(entry.transform, true);
            owned = npc;
            ownedObject = npcObject;
            return true;
        }

        internal void Despawn()
        {
            generation++;
            spawning = false;
            retryAt = 0f;
            Conversation closing = conversation;
            conversation = null;
            if (closing != null) closing.Cancel();
            ReleaseOwnedNpc();
        }

        private void ReleaseOwnedNpc()
        {
            performance?.Dispose();
            performance = null;
            GameObject npcObject = ownedObject;
            CharacterMainControl npc = owned;
            ownedObject = null;
            owned = null;
            actor = null;
            if (ReferenceEquals(npcObject, null)) return;
            try
            {
                DialogueActorFactory.Remove(npcObject);
                if (npcObject != null) npcObject.SetActive(false);
                DuckNpcSpawner.Despawn(npc);
            }
            catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " 钟姨回收失败：" + e.Message); }
        }

        internal void Tick(CharacterMainControl player)
        {
            if (conversation != null && !conversation.IsCurrent) conversation.Cancel();
            var data = Story.Current;
            // 官方 GetInteractableList 只按激活状态筛选子项。
            if (IsPresent && owned.transform.parent)
            {
                var anchor = owned.transform.parent.Find("Bus_Model/ZhongYi/Operate");
                if (anchor)
                {
                    SetOption(anchor.Find("Bell2"), Story.CanReward(false));
                    SetOption(anchor.Find("Bell3"), Story.CanReward(true));
                }
            }
            if (!IsPresent || IsTalking || !player || data.Greeted || !Story.Writable) return;
            if ((player.transform.position - owned.transform.position).sqrMagnitude > CalloutRadius * CalloutRadius) return;
            DialogueBubblesManager.Show(MoonwatchText.Line("ZY-02"), owned.transform, 3f, false, false, -1f, 1.2f).Forget();
            Story.Greet();
        }

        private static void SetOption(Transform item, bool show)
        {
            if (item && item.gameObject.activeSelf != show) item.gameObject.SetActive(show);
        }

        internal void AddTalk(Transform root, MoonwatchBusInteractable entry)
        {
            var anchor = root.Find("Bus_Model/ZhongYi");
            if (!anchor) throw new InvalidOperationException("ZhongYi");
            var talk = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MoonwatchDeviceInteractable>(
                anchor, "Operate", Vector3.up * .7f, x =>
                {
                    x.Bind("ZY-011", 0, () => MoonwatchText.Line("ZY-011"),
                        () => IsPresent && !IsTalking && entry.CanTalk(), () => Talk(entry, 0));
                    var sensor = x.GetComponent<SphereCollider>();
                    sensor.radius = 1f;
                    sensor.isTrigger = true;
                    NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(x, MoonwatchRaidScene.LogTag);
                });
            if (!talk) throw new InvalidOperationException("ZhongYi 交互");
            var group = NPCInteractionGroupHelper.GetOrCreateGroupList(talk, MoonwatchRaidScene.LogTag);
            for (int i = 1; i <= 3; i++)
            {
                int action = i;
                string key = i == 1 ? "ZY-010" : i == 2 ? "ZY-012" : "ZY-15";
                NPCInteractionGroupHelper.AddSubInteractable<MoonwatchDeviceInteractable>(talk.transform,
                    "Bell" + i, group, sub => sub.Bind(key, 0, () => MoonwatchText.Line(key),
                    () => IsPresent && !IsTalking && entry.CanTalk() && (action == 1 || Story.CanReward(action == 3)),
                    () => Talk(entry, action)));
            }
        }

        internal void Talk(MoonwatchBusInteractable entry, int action)
        {
            if (!IsPresent || IsTalking || !entry.CanTalk()) return;
            if (Dialogues.DialogueUI.instance == null)
            {
                Debug.LogWarning(MoonwatchRaidScene.LogTag + " 钟姨对话不可用：官方 DialogueUI 未就绪");
                return;
            }
            if (Dialogues.DialogueUI.Active || DialogueManager.IsDialogueActive) return;
            var request = new Conversation(actor, entry, CharacterMainControl.Main);
            conversation = request;
            TalkAsync(request, action).Forget();
        }

        private async UniTaskVoid TalkAsync(Conversation request, int action)
        {
            try
            {
                request.Attach();
                if (action == 1)
                {
                    var trip = MoonwatchRuntimeModule.Visits.Preview();
                    string key = trip == MoonwatchEvent.Moon ? "ZY-05" : trip == MoonwatchEvent.Flood ? "ZY-04" : "ZY-03";
                    var speak = new List<string[]> { MoonwatchText.Pair(key) };
                    if (MoonwatchRuntimeModule.Zones?.MarketDue() == true)
                        speak.Add(new[] { "老街今天难得开大集，戏台都搭好了，顺路下去转转。", "Old Street's holding a rare market fair today — the opera stage is up. Drop by if you pass." });
                    if (MoonwatchNews.Late) speak.Add(MoonwatchText.Pair("ZY-06"));
                    // 只打听路况，上车统一在站牌按 F（owner 2026-12-16：钟姨和站牌不要都能去望月川）。
                    await request.Show(speak.ToArray(), "_Board");
                }
                else if (action == 2 || action == 3)
                {
                    if (!request.IsCurrent || !Story.Reward(request.Player, action == 3)) return;
                    if (performance == null) performance = new MoonwatchShow(owned.transform);
                    performance.Act(owned, "npc_bell", action == 2 ? "hold_film" : "ring_bell");
                    var message = MoonwatchText.Pair(action == 2 ? "ZY-12" : "ZY-16");
                    var cn = message[0].Split('\n');
                    var en = message[1].Split('\n');
                    var lines = new List<string[]>();
                    for (int i = 0; i < cn.Length; i++) lines.Add(new[] { cn[i], en[i] });
                    await request.Show(lines.ToArray(), "_Give" + action);
                }
                else
                {
                    var data = Story.Current;
                    var street = MoonwatchRuntimeModule.Zones;
                    if (street != null && street.FairNews(2))
                    {
                        if (await request.Show(new[] { new[] { "老街那出戏，我在坝顶都听见了。唱到散场，竟没一个人走。", "I could hear the Old Street opera from the dam. Nobody left until the last note." } }, "_Fair"))
                            street.HeardFair(2);
                        return;
                    }
                    int last = Story.ArrivalLine;
                    int stormBeaten = StormEnvoyHost.Beaten();
                    if (last == 0 && (stormBeaten & StormEnvoyRules.LordBeaten) != 0 && UnityEngine.Random.value < .45f)
                    {
                        await request.Show(new[] { new[] { "坝顶乌云散开了，昨晚水面上照着的，可算不是山腰那盏灯喽。", "The storm clouds broke over the dam. Last night's moon on the water wasn't East Hill's lamp at last." } }, "_StormClear");
                        return;
                    }
                    if (last == 0 && (stormBeaten & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten && UnityEngine.Random.value < .45f)
                    {
                        await request.Show(new[] { new[] { "大坝水面立起一根直通云里的风柱，进谷的客人都压低了嗓子，你多留神。", "A wind column stands straight from the dam water into the clouds. Even the bus riders keep their voices down—watch yourself." } }, "_StormGate");
                        return;
                    }
                    bool readMoon = ((MoonwatchRuntimeModule.Zones?.Current.Notes ?? 0) & 32) != 0;
                    bool readLog = (data.Pages & 16) != 0;
                    int line = last > 0 ? last : data.Delivered ?
                        (readMoon && UnityEngine.Random.value < .4f ? 19 :
                        readLog && UnityEngine.Random.value < .5f ? 18 : UnityEngine.Random.Range(13, 15)) :
                        (readMoon && UnityEngine.Random.value < .4f ? 19 : (data.Pages & 7) != 0 ? 11 : UnityEngine.Random.Range(9, 11));
                    if (last == 0 && line != 19 && line != 18 && MoonwatchRuntimeModule.Visits.Duty == 4095 && UnityEngine.Random.value < .45f) line = 17;
                    if (await request.Show(new[] { MoonwatchText.Pair("ZY-" + line.ToString("00")) }, "_Chat" + line))
                        Story.ArrivalLine = 0;
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { Debug.LogWarning(MoonwatchRaidScene.LogTag + " 钟姨对话失败：" + e.Message); }
            finally
            {
                if (ReferenceEquals(conversation, request)) conversation = null;
                request.Dispose();
            }
        }

        private sealed class Conversation : IDisposable
        {
            private readonly DuckovDialogueActor actor;
            private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
            private bool subscribed;
            internal readonly MoonwatchBusInteractable Entry;
            internal readonly CharacterMainControl Player;

            internal Conversation(DuckovDialogueActor speaker, MoonwatchBusInteractable entry, CharacterMainControl player)
            {
                actor = speaker;
                Entry = entry;
                Player = player;
            }

            internal bool IsCurrent
            {
                get
                {
                    return actor != null && actor.isActiveAndEnabled && Entry != null && Entry.CanTalk()
                        && Player != null && Player == CharacterMainControl.Main;
                }
            }

            internal void Attach()
            {
                if (subscribed) return;
                UIInputManager.OnCancelEarly += OnCancel;
                subscribed = true;
            }

            internal async UniTask<bool> Show(string[][] lines, string key)
            {
                if (!IsCurrent || cancellation.IsCancellationRequested) return false;
                int failures = DialogueManager.SequenceFailureSerial;
                await DialogueManager.ShowDialogueSequenceBilingual(actor, lines, DialogueKey + key, cancellation.Token);
                return IsCurrent && !cancellation.IsCancellationRequested && failures == DialogueManager.SequenceFailureSerial;
            }

            private void OnCancel(UIInputEventData data)
            {
                if (data == null || data.Used || !IsCurrent || !DialogueManager.IsDialogueActiveFor(actor)) return;
                data.Use();
                cancellation.Cancel();
            }

            internal void Cancel()
            {
                Detach();
                cancellation.Cancel();
            }

            private void Detach()
            {
                if (!subscribed) return;
                UIInputManager.OnCancelEarly -= OnCancel;
                subscribed = false;
            }

            public void Dispose()
            {
                Detach();
                cancellation.Dispose();
            }
        }

    }
}
