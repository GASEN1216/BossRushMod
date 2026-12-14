using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Resident
        {
            internal int Number;
            internal Transform Site;
            internal CharacterMainControl Duck;
            internal DuckovDialogueActor Actor;
            internal bool Loading;
            internal float Retry;
            internal int Chain { get { return NpcQuestCatalog.FirstMoonwatchChain + Number; } }
            internal string Label { get { return L10n.T(NpcQuestCatalog.NpcNameZh(Chain), NpcQuestCatalog.NpcNameEn(Chain)); } }
            internal string Key { get { return "Character_" + NpcQuestCatalog.GiverIds[Chain]; } }
            internal string Id { get { return "moonwatch_" + MoonwatchContracts.Residents[Number]; } }
            internal readonly List<GameObject> Options = new List<GameObject>();
            internal readonly List<Func<bool>> Checks = new List<Func<bool>>();

            internal void Release()
            {
                Options.Clear();
                Checks.Clear();
                Actor = null;
                var old = Duck;
                Duck = null;
                if (!old) return;
                DialogueActorFactory.Remove(old.gameObject);
                old.gameObject.SetActive(false);
                DuckNpcSpawner.Despawn(old);
            }
        }

        private readonly List<Resident> villagers = new List<Resident>();
        private readonly CancellationTokenSource village = new CancellationTokenSource();
        private static MoonwatchZones Zones { get { return MoonwatchRuntimeModule.Zones; } }
        private float nextVillage;
        private bool chatting, vetFree;
        private CancellationTokenSource speaking;
        private DuckovDialogueActor speaker;

        private void CancelSpeech(UIInputEventData input)
        {
            if (input == null || input.Used || !speaker || !DialogueManager.IsDialogueActiveFor(speaker)) return;
            input.Use();
            speaking?.Cancel();
        }

        private void BindResidents()
        {
            for (int i = 0; i < MoonwatchContracts.Residents.Length; i++)
            {
                var site = root.transform.Find("Markers/Spawn/npc/" + MoonwatchContracts.Residents[i]);
                if (!site) throw new InvalidOperationException(MoonwatchContracts.Residents[i]);
                villagers.Add(new Resident { Number = i, Site = site });
            }
            PrepareMarket();
            BindErrands();
            BindFindings();
        }

        internal void MarkResidents(Action<string, Vector3, string> mark)
        {
            foreach (var v in villagers)
                if (v.Site) mark(v.Id, v.Site.position, v.Label);
            if (peddler) mark("mw_cart", peddler.position, ServiceName(12));
            MarkErrands(mark);
        }

        private void TickResidents(float dt)
        {
            if (dt <= 0 || (nextVillage -= dt) > 0 || region != "main") return;
            nextVillage = .25f;
            RefreshOptions();
            bool started = false;
            foreach (var v in villagers)
            {
                if (!v.Site || (v.Site.position - player.transform.position).sqrMagnitude > 42 * 42) continue;
                if (!v.Duck && !v.Loading && !started && v.Retry <= elapsed)
                {
                    started = true;
                    SpawnResident(v, village.Token).Forget();
                }
                if (!v.Actor) continue;
                for (int i = 0; i < v.Options.Count; i++)
                {
                    bool show = v.Checks[i]();
                    var option = v.Options[i];
                    if (option && option.activeSelf != show) option.SetActive(show);
                }
            }
        }

        private async UniTaskVoid SpawnResident(Resident v, CancellationToken lifetime)
        {
            v.Loading = true;
            try
            {
                var npc = await DuckNpcSpawner.SpawnAsync(v.Id, v.Site.position, v.Site.forward, duck =>
                {
                    if (lifetime.IsCancellationRequested || !IsReady || !v.Site) return false;
                    duck.transform.SetParent(v.Site, true);
                    v.Duck = duck;
                    return true;
                });
                if (lifetime.IsCancellationRequested) return;
                if (!npc || v.Duck != npc) throw new InvalidOperationException(v.Id);
                v.Actor = DialogueActorFactory.Create(npc.gameObject, v.Id, v.Key, Vector3.up * 1.5f);
                if (!v.Actor) throw new InvalidOperationException(v.Key);
                BindResident(v);
            }
            catch (Exception e)
            {
                if (!lifetime.IsCancellationRequested)
                {
                    v.Release();
                    v.Retry = elapsed + 25;
                    Debug.LogWarning("[Moonwatch] " + v.Id + " " + e.Message);
                }
            }
            finally { v.Loading = false; }
        }

        private bool CanSpeak(Resident v)
        {
            return IsReady && v.Actor && !chatting && region == "main" && (v.Number != 2 || vetFree);
        }

        private void BindResident(Resident v)
        {
            var target = v.Duck.transform;
            if (v.Number == 2 && !vetFree)
            {
                MoonwatchDevices.Bind(v.Site, 2f, () => L10n.T("打开笼门", "Open the cage"),
                    () => IsReady && !vetFree && v.Actor, () => vetFree = true);
            }
            var talk = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MoonwatchDeviceInteractable>(
                target, "ResidentTalk", Vector3.up * .9f, x =>
                {
                    x.Bind(v.Id, 0f, () => v.Label, () => CanSpeak(v), () => Speak(v).Forget());
                    var sphere = x.GetComponent<SphereCollider>();
                    if (sphere) sphere.radius = 1.45f;
                    NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(x, MoonwatchRaidScene.LogTag);
                });
            if (!talk) throw new InvalidOperationException(v.Id);
            var group = NPCInteractionGroupHelper.GetOrCreateGroupList(talk, MoonwatchRaidScene.LogTag);
            if (group == null) throw new InvalidOperationException(v.Id);
            NpcQuestRuntimeModule.RegisterGiverHost(v.Chain, talk, group);
            OfferErrands(v, talk, group);
            OfferServices(v, talk, group);
        }

        private void Choice(Resident v, MoonwatchDeviceInteractable talk, List<InteractableBase> group,
            string key, Func<string> title, Func<bool> show, Action act)
        {
            var option = NPCInteractionGroupHelper.AddSubInteractable<MoonwatchDeviceInteractable>(talk.transform,
                key, group, x => x.Bind(v.Id + "_" + key, 0f, title, () => CanSpeak(v) && show(), act));
            if (!option) throw new InvalidOperationException(v.Id + "/" + key);
            v.Options.Add(option.gameObject);
            v.Checks.Add(show);
            option.gameObject.SetActive(show());
        }

        private string[] VillageLine(int n)
        {
            switch (n)
            {
                case 0: return new[] { "别问。摸不摸？", "Don’t ask. Want to try your luck?" };
                case 1: return new[] { "这窑当年一口气烧了四十一天，没熄过。", "This kiln once burned for forty-one days straight." };
                case 2: return new[] { "先别管我，三号栏那只腿上有伤。", "Never mind me. The one in pen three hurt its leg." };
                case 3: return new[] { "哎呀这个成色……算了算了，牌子上写了就收。", "Look at the state of it… Oh, fine. If it’s on the board, I’ll take it." };
                case 4: return new[] { "多少发？换哪种？……行行行，零头给你抹了。", "How many? Which kind? …Fine, I’ll round it down." };
                case 5: return Zones.Current.Debt > 0 && !onCredit ? new[] { "上回的账，还没结呢。", "You still have a tab here." } :
                    new[] { "拿去。下回来记得还。我这把年纪，记性可比你好。", "Here. Pay me back next time. At my age I still remember better than you." };
                case 6: return new[] { "贴好邮票！地址写清楚！不写清楚我也能送到。", "Stick the stamp on! Write the address clearly! I’ll get it there either way." };
                case 7:
                    if (states?.Current("outer.bridge") == "bridge_broken")
                        return new[] { "听说今儿吊桥那头的绳子断了。", "Word is the rope snapped at the far end of the bridge." };
                    if (states?.Current("outer.gate") == "gate_shut")
                        return new[] { "东头测月站正门今天关着。", "The main gate of the survey station is shut today." };
                    return Bus ? new[] { "今儿游客中心的大巴还在。", "The coach is still at the visitor center today." } :
                        new[] { "游客中心那辆大巴，早开走喽。", "The visitor center coach has already left." };
                case 8: return new[] { "来都来了，盖个章嘛！集齐了有礼物。", "You’re here already, get a stamp! There’s a gift for the whole set." };
                case 9: return new[] { "各位游客，请看坝顶——那轮月亮，从来不落。", "Everyone, look up at the crest. That moon never sets." };
                case 10: return new[] { "不是二十年，是十九年零十一个月。", "Nineteen years and eleven months. A month short of twenty." };
                default: return new[] { "谁布的线？乱七八糟。", "Who wired this mess?" };
            }
        }

        private async UniTaskVoid Speak(Resident v)
        {
            if (!CanSpeak(v) || Dialogues.DialogueUI.instance == null || Dialogues.DialogueUI.Active || DialogueManager.IsDialogueActive) return;
            chatting = true;
            speaker = v.Actor;
            var line = CancellationTokenSource.CreateLinkedTokenSource(village.Token);
            speaking = line;
            UIInputManager.OnCancelEarly += CancelSpeech;
            try
            {
                await DialogueManager.ShowDialogueSequenceBilingual(v.Actor, new[] { VillageLine(v.Number) },
                    "BossRush_" + v.Id + "_Chat", line.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] " + v.Id + " " + e.Message); }
            finally
            {
                UIInputManager.OnCancelEarly -= CancelSpeech;
                line.Dispose();
                speaking = null;
                speaker = null;
                chatting = false;
            }
        }

        private void ReleaseResidents()
        {
            UIInputManager.OnCancelEarly -= CancelSpeech;
            village.Cancel();
            foreach (var v in villagers) Safe(v.Id, v.Release);
            villagers.Clear();
            village.Dispose();
        }
    }
}
