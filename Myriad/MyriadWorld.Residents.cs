using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private sealed class Lodger
        {
            internal int Id;
            internal string Prefix, Key;
            internal CharacterMainControl Duck;
            internal MyriadHouse Room;
            internal Vector3 Offset;
            internal DuckovDialogueActor Actor;
            internal MyriadTalk Menu;
            internal bool Loading, Greeted;
            internal float Retry;
            internal int Chain { get { return NpcQuestCatalog.FirstMyriadChain + Id; } }
            internal string Tag { get { return MyriadContracts.Residents[Id]; } }
            internal string Title { get { return MyriadLines.Text(Prefix + "name"); } }
            internal bool Friend { get { return Id == 9; } }
            internal void Clear()
            {
                var body = Duck;
                Actor = null;
                Menu = null;
                Duck = null;
                if (!body) return;
                DialogueActorFactory.Remove(body.gameObject);
                if (Friend) return;
                body.gameObject.SetActive(false);
                DuckNpcSpawner.Despawn(body);
            }
        }

        private readonly Lodger[] lodgers = new Lodger[10];
        private readonly CancellationTokenSource innLife = new CancellationTokenSource();
        private CancellationTokenSource staying;
        private DuckovDialogueActor speakingWith;
        private MyriadTalk surpriseOption;
        private bool serving, lastSurpriseChinese;
        private float nextGuest;

        private void InstallLodgers()
        {
            int[] rooms = { 11, 11, 0, 6, 13, 0, 10, 9, 15, 8 };
            Vector3[] at = { new Vector3(-4.21f,0,2.46f),new Vector3(3.61f,0,-2.6f),
                new Vector3(-1.03f,0,2.13f),new Vector3(2.34f,0,4.15f),new Vector3(-1.7f,0,3.68f),
                new Vector3(3.45f,0,-3.45f),new Vector3(-3.68f,0,1.48f),new Vector3(2.23f,0,3.53f),
                new Vector3(-3.44f,0,3.68f), Vector3.zero };
            for (int i = 0; i < lodgers.Length; ++i)
            {
                var room = i == 5 ? ById[(int)MyriadDeck.Eaves, 0] : Hall(rooms[i]);
                var v = lodgers[i] = new Lodger { Id = i, Prefix = "R" + (i + 1).ToString("D2") + ".", Room = room };
                v.Offset = NearFree(room, at[i]) - room.Position;
                v.Key = "Character_" + NpcQuestCatalog.GiverIds[v.Chain];
                Sign(v.Key, v.Prefix + "name");
            }
            ChaiArrived += ChaiInTown;
            if (Chai) ChaiInTown(Chai);
        }

        private void ChaiInTown(CharacterMainControl actor)
        {
            if (disposed || !actor) return;
            var v = lodgers[9];
            if (v.Duck == actor) return;
            v.Clear();
            v.Duck = actor;
            BindLodger(v);
        }

        private void TickLodgers()
        {
            TickServices();
            bool lang = L10n.IsChinese;
            if (surpriseOption && lastSurpriseChinese != lang)
            {
                lastSurpriseChinese = lang;
                surpriseOption.Rename(Story.Banished ? "SURPRISE.on" : "SURPRISE.off", SurpriseLabel());
            }
            // 住客随屋根搬运。切层时楼板碰撞会暂时关闭，不能让 ECM2 在旧世界坐标继续模拟重力。
            for (int i = 0; i < 9; ++i)
            {
                var v = lodgers[i];
                if (v == null || !v.Duck || v.Friend || !v.Room.Root) continue;
                if ((v.Duck.transform.localPosition - v.Offset).sqrMagnitude > .0001f)
                    v.Duck.transform.localPosition = v.Offset;
            }
            if (Time.time < nextGuest || !Session || !Session.Ready || shifting || InCloset) return;
            nextGuest = Time.time + .22f;
            var at = CharacterMainControl.Main.transform.position;
            foreach (var v in lodgers)
            {
                if (v.Menu) v.Menu.RefreshOptions();
                if (v.Friend || v.Loading || v.Retry > Time.time || v.Duck || Current != v.Room.Deck ||
                    (v.Room.Position - at).sqrMagnitude > 42 * 42) continue;
                SpawnLodger(v).Forget();
                break;
            }
        }

        // DuckNpcSpawner 在为蓝图穿衣之前就把角色交给当前战局，使用实例身份隔离本图新建的住客。
        internal bool DressingLodger(CharacterMainControl body)
        {
            if (disposed || !body) return false;
            foreach (var v in lodgers)
                if (v != null && v.Loading && !v.Friend && v.Duck == body) return true;
            return false;
        }

        private async UniTaskVoid SpawnLodger(Lodger v)
        {
            v.Loading = true;
            try
            {
                var npc = await DuckNpcSpawner.SpawnAsync(v.Tag, v.Room.Position + v.Offset, -v.Offset.normalized, body =>
                {
                    if (disposed || !v.Room.Root || v.Duck) return false;
                    Anchor(v, body);
                    v.Duck = body;
                    return true;
                });
                if (disposed) return;
                if (!npc || v.Duck != npc) throw new InvalidOperationException(v.Tag);
                BindLodger(v);
            }
            catch (Exception e)
            {
                if (!disposed)
                {
                    v.Clear();
                    v.Retry = Time.time + 12;
                    Debug.LogWarning("[Myriad] tenant " + v.Tag + " " + e.Message);
                }
            }
            finally { v.Loading = false; }
        }

        private static void Anchor(Lodger v, CharacterMainControl body)
        {
            if (!body || v.Friend) return;
            if (body.movementControl)
            {
                body.movementControl.MovementEnabled = false;
                body.movementControl.enabled = false;
            }
            var movement = body.GetComponent<ECM2.CharacterMovement>();
            if (movement) movement.enabled = false;
            var rigid = body.GetComponent<Rigidbody>();
            if (rigid)
            {
                rigid.useGravity = false;
                rigid.isKinematic = true;
                rigid.interpolation = RigidbodyInterpolation.None;
            }
            body.transform.SetParent(v.Room.Root, true);
            body.SetPosition(v.Room.Position + v.Offset);
            body.transform.localPosition = v.Offset;
        }

        private bool Available(Lodger v)
        {
            return !disposed && !WholeUnmasked && !TellingEnding && Session && Session.Ready && v.Actor && v.Duck && !InCloset && !Traveling && !FloorMoving &&
                !TokenBusy && (v.Friend ? !chaiWaiting && !northWing : Current == v.Room.Deck) &&
                (v.Duck.transform.position - CharacterMainControl.Main.transform.position).sqrMagnitude <= 6.25f;
        }

        private void BindLodger(Lodger v)
        {
            v.Actor = DialogueActorFactory.Create(v.Duck.gameObject, v.Tag, v.Key, Vector3.up * 1.52f);
            if (!v.Actor) throw new InvalidOperationException(v.Tag);
            var talk = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                v.Duck.transform, "MyriadTalk", Vector3.up * .82f, marker =>
                {
                    marker.BindLine(v.Tag, v.Prefix + "name", () => Available(v) && !serving, () => Talk(v, -1).Forget());
                    var hit = marker.GetComponent<SphereCollider>();
                    hit.radius = 1.55f;
                    hit.isTrigger = true;
                    NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(marker, "[Myriad]");
                });
            if (!talk) throw new InvalidOperationException(v.Tag);
            var group = NPCInteractionGroupHelper.GetOrCreateGroupList(talk, "[Myriad]");
            if (group == null) throw new InvalidOperationException(v.Tag);
            NpcQuestRuntimeModule.RegisterGiverHost(v.Chain, talk, group);
            BindRoutes(v, talk, group);
            if (v.Id == 8) BindGuide(v, talk, group);
            if (v.Id == 6)
            {
                lastSurpriseChinese = L10n.IsChinese;
                surpriseOption = NPCInteractionGroupHelper.AddSubInteractable<MyriadTalk>(
                    talk.transform, "MyriadSurpriseToggle", group, x => x.Bind(
                        Story.Banished ? "SURPRISE.on" : "SURPRISE.off",
                        SurpriseLabel(), () => !serving && Available(v) && Story.SignedBefore,
                        () => ToggleStageSurprise(v).Forget()));
                surpriseOption.ShowWhen(() => Story.SignedBefore);
            }
            if (!v.Friend) OfferLodger(v, talk, group, v.Id, v.Prefix + "menu");
            if (v.Id == 0)
            {
                OfferLodger(v, talk, group, 10, "UI.token");
                OfferLodger(v, talk, group, 11, "BOOK.open");
            }
            v.Menu = talk;
            talk.BindOptions(group);
        }

        private string SurpriseLabel()
        {
            return MyriadLines.Text(Story.Banished ? "M1.toggle_on" : "M1.toggle_off");
        }

        private async UniTaskVoid ToggleStageSurprise(Lodger v)
        {
            if (serving || !Available(v) || !Story.SignedBefore || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active) return;
            var save = MyriadRuntimeModule.Persistence;
            if (save == null || !save.Writable) return;
            bool banish = !Story.Banished;
            bool early = Story.Rested && (Story.PostRestVisits < 2 || !Story.AskedSurprise);
            if (!save.SetSurprise(banish, !early)) return;
            Story.Banished = banish;
            if (banish) DisposeNight();
            else InitNight();
            if (!early && Story.Rested) Story.AskedSurprise = true;
            surpriseOption?.Rename(banish ? "SURPRISE.on" : "SURPRISE.off", SurpriseLabel());
            // 重选后只回显开关。门缝、床尾的台词与当前 A 线的基地异象同步。
            if (!Story.Rested)
            {
                Duckov.UI.NotificationText.Push(MyriadLines.Text(banish ? "M1.stage_off" : "M1.stage_on"));
                return;
            }
            serving = true;
            var span = CancellationTokenSource.CreateLinkedTokenSource(innLife.Token);
            staying = span;
            speakingWith = v.Actor;
            UIInputManager.OnCancelEarly += CancelStay;
            try
            {
                string[] reply = MyriadLines.Pair(early && banish ? "M1.huang_late_early" : banish ? "M1.huang_off" : "M1.huang_on");
                await DialogueManager.ShowDialogueSequenceBilingual(v.Actor, new[] { reply }, v.Key + "_Surprise", span.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!disposed) Debug.LogWarning("[Myriad] surprise " + e); }
            finally
            {
                UIInputManager.OnCancelEarly -= CancelStay;
                serving = false;
                staying = null;
                speakingWith = null;
                span.Dispose();
            }
        }

        private void OfferLodger(Lodger v, MyriadTalk talk, List<InteractableBase> group, int service, string label)
        {
            string name = v.Tag + "_" + service;
            var action = NPCInteractionGroupHelper.AddSubInteractable<MyriadTalk>(
                talk.transform, name, group, x => x.BindLine(name, label,
                    () => !serving && Available(v) && (service != 0 || CanCheckOut), () => Talk(v, service).Forget()));
            if (!action) throw new InvalidOperationException(name);
            if (service == 0) action.ShowWhen(() => CanCheckOut);
        }

        private void CancelStay(UIInputEventData input)
        {
            if (input == null || input.Used || !speakingWith || !DialogueManager.IsDialogueActiveFor(speakingWith)) return;
            input.Use();
            staying?.Cancel();
        }

        private static void AfterSigning(List<string[]> opening, Lodger v, MyriadStoryData state)
        {
            if (!state.Rested || state.Ending != 1) return;
            // 第一段讲楼里刚发生的事。第二段才谈回家后的异象，跟基地的实际阶段走。
            opening.Add(MyriadLines.Pair(v.Prefix + "after1"));
            int stage = MyriadNews.HauntStage(state);
            if (stage == 0) return;
            switch (v.Id)
            {
                // 老炉、陈三味、老漏、阿柴要等床边和门旁真能出现另一个你。
                case 2: case 3: case 7: case 9:
                    if (stage < 2) return;
                    break;
                // 小砚、黄先生、小雀等到基地能找到黄先生，灯婆只在他来之前暗示。
                case 4: case 6: case 8:
                    if (stage < 3) return;
                    break;
                case 5:
                    if (stage >= 3) return;
                    break;
            }
            opening.Add(MyriadLines.Pair(v.Prefix + "after2"));
        }

        private async UniTaskVoid Talk(Lodger v, int service)
        {
            if (serving || !Available(v) || (service == 0 && !CanCheckOut) || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active) return;
            serving = true;
            var span = CancellationTokenSource.CreateLinkedTokenSource(innLife.Token);
            staying = span;
            speakingWith = v.Actor;
            UIInputManager.OnCancelEarly += CancelStay;
            try
            {
                if (service == 11) { await Ledger(v, span.Token); return; }
                int rev = hallBeats;
                int serial = DialogueManager.SequenceFailureSerial;
                if (service == 12 || service == 13)
                {
                    await ChoosePlate(v, service == 13, span.Token, serial);
                    return;
                }
                var opening = new List<string[]>();
                if (service == -1)
                {
                    string hello = v.Greeted ? "idle" : "hello";
                    if (v.Friend && !v.Greeted)
                    {
                        // 先点搭把手或合屋解救，第一次交谈也不能再隔着牢门喊人。
                        if (chaiReleased) hello = "idle";
                        else if (chaiUnlocked) hello = "free";
                        else if (NpcQuestRuntimeModule.Finished(590410)) hello = "know";
                    }
                    // 关在笼子里的先喊救命，楼归了谁等出来再说。
                    bool caged = v.Friend && !chaiUnlocked && !chaiReleased;
                    if (Story.Ending == 4 && !caged)
                    {
                        opening.Add(MyriadLines.Pair(v.Prefix + "landlord"));
                        if (v.Id == 6) opening.Add(MyriadLines.Pair("M4C.huang_show"));
                    }
                    else if (Story.Ending == 2 && !caged) opening.Add(MyriadLines.Pair(v.Prefix + "whole"));
                    else opening.Add(MyriadLines.Pair(v.Prefix + hello));
                    // 翻账本是对住客说的。楼归了你，或是楼里都撕破了脸，就不提这笔旧账。
                    if (v.Id == 0 && Story.Ending < 2 && (Story.Deaths > 0 || Story.Visits > 1))
                        opening.Add(Fill(MyriadLines.Pair(Story.Deaths > 0 ? "R01.count" : "R01.never"), Story.Visits, Story.Deaths));
                    if (v.Friend && !v.Greeted && !chaiUnlocked && !chaiReleased)
                        opening.Add(MyriadLines.Pair("R10.ask"));
                    AfterSigning(opening, v, Story);
                }
                else if (service == 10)
                {
                    var stock = MyriadLines.Pair(InnTokens > 0 ? "UI.stock" : "UI.empty");
                    opening.Add(Fill(stock, InnTokens));
                }
                else if (service == 6)
                    opening.Add(MyriadLines.Pair("R07." + (Loot.Prize == MyriadPrize.Sun ? "sun" :
                        Loot.Prize == MyriadPrize.Gear ? "gear" : "court")));
                else opening.Add(MyriadLines.Pair(v.Prefix + "ask"));
                await DialogueManager.ShowDialogueSequenceBilingual(v.Actor, opening.ToArray(), v.Key + "_Welcome", span.Token);
                if (span.IsCancellationRequested || !Available(v) || serial != DialogueManager.SequenceFailureSerial) return;
                if (service == -1) { v.Greeted = true; return; }
                if (service == 6 || service == 10 && InnTokens == 0) return;
                var deal = await ServiceChoice(v, service, span.Token);
                if (span.IsCancellationRequested || !Available(v) || serial != DialogueManager.SequenceFailureSerial) return;
                if (deal == null)
                {
                    if (service != 10)
                        await DialogueManager.ShowDialogueSequenceBilingual(v.Actor,
                            new[] { MyriadLines.Pair(v.Prefix + "fail") }, v.Key + "_No", span.Token);
                    return;
                }
                if (deal.Commit == null) return;
                var options = new[] { deal.Bill(), MyriadLines.Pair("UI.cancel") };
                int pick = await MyriadChoiceFit.Show(v.Actor, options, 0, v.Key + "_Yes", span.Token);
                if (pick != 0 || !Available(v) || span.IsCancellationRequested ||
                    serial != DialogueManager.SequenceFailureSerial) return;
                string[] answer;
                bool departForDuty = false;
                // 只有挑屋子、挑排的几桩要按原来的格局算。退房、买鼓令和补甲不受挪排影响。
                if (hallBeats != rev && (service == 1 || service == 4 || service == 5 || service == 7))
                    answer = MyriadLines.Pair("UI.changed");
                else if (!deal.Buy())
                {
                    long cash = Duckov.Economy.EconomyManager.Money + Duckov.Economy.EconomyManager.Cash;
                    answer = cash < deal.Fee ? Fill(MyriadLines.Pair("UI.short"), deal.Fee - cash) :
                        MyriadLines.Pair(service == 10 ? DrumBlock() ?? "UI.full" : v.Prefix + "fail");
                }
                else
                {
                    departForDuty = service == 1;
                    answer = deal.Response ?? MyriadLines.Pair(service == 10 ? "UI.done" : v.Prefix + "ok");
                }
                try
                {
                    if (Available(v)) await DialogueManager.ShowDialogueSequenceBilingual(v.Actor, new[] { answer }, v.Key + "_End", span.Token);
                }
                finally
                {
                    // 守门在成交时即生效。福来说完 R02.ok 再动身，跳过对白也不丢已付款的差事。
                    if (departForDuty && !disposed && WatchingDoor)
                    {
                        v.Room = Hall(guarded);
                        RelocateLodger(v, new Vector3(1.91f, 0, -8.01f));
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!disposed) Debug.LogWarning("[Myriad] resident " + v.Tag + " " + e); }
            finally
            {
                UIInputManager.OnCancelEarly -= CancelStay;
                serving = false;
                staying = null;
                speakingWith = null;
                span.Dispose();
            }
        }

        private static string[] Fill(string[] pair, params object[] args)
        {
            return new[] { string.Format(pair[0], args), string.Format(pair[1], args) };
        }

        private void DisposeLodgers()
        {
            ChaiArrived -= ChaiInTown;
            UIInputManager.OnCancelEarly -= CancelStay;
            innLife.Cancel();
            innLife.Dispose();
            foreach (var v in lodgers) v?.Clear();
            surpriseOption = null;
            ClearServices();
        }
    }

    public sealed class MyriadTalk : BossRushBuildingInteractableBase
    {
        private Func<bool> available;
        private Action action;
        private string key, label, line;
        private bool chinese;
        private Func<bool> unlocked;
        private List<InteractableBase> options;
        private int menuChanged = -1;

        // 官方分组只按 activeInHierarchy 列举成员。可见条件与执行时的距离、忙碌检查分开。
        internal void ShowWhen(Func<bool> condition)
        {
            unlocked = condition;
            gameObject.SetActive(condition());
        }

        internal void BindOptions(List<InteractableBase> group)
        {
            options = group;
            RefreshOptions();
        }

        internal void RefreshOptions()
        {
            if (options == null) return;
            bool changed = false;
            bool lang = L10n.IsChinese;
            foreach (var entry in options)
            {
                var child = entry as MyriadTalk;
                if (!child || child == this) continue;
                if (child.line != null && child.chinese != lang) child.RenameLine(child.label,child.line);
                if (child.unlocked == null) continue;
                bool show = child.unlocked();
                if (child.gameObject.activeSelf == show) continue;
                child.gameObject.SetActive(show);
                changed = true;
            }
            if (changed) RefreshMenuTarget();
        }

        internal void RefreshMenuTarget()
        {
            var who = CharacterMainControl.Main;
            if (!who || !who.interactAction || who.interactAction.MasterInteractableAround != this) return;
            // HUD 要先观察到原目标离开，下一次选中才会重新枚举菜单并归零索引。
            menuChanged = Time.frameCount + 1;
            who.RefreshInteractTarget();
        }

        protected override string InteractNameKey { get { return key; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        internal void Bind(string name, string title, Func<bool> can, Action act)
        {
            Rename(name, title);
            available = can;
            action = act;
        }
        internal void BindLine(string name, string words, Func<bool> can, Action act)
        {
            RenameLine(name, words);
            available = can;
            action = act;
        }
        internal void RenameLine(string name, string words)
        {
            Rename(name, MyriadLines.Text(words));
            label = name;
            line = words;
            chinese = L10n.IsChinese;
        }
        internal void Rename(string name, string title)
        {
            bool refresh = key != null;
            line = null;
            key = "BossRush_Myriad_" + name;
            LocalizationHelper.InjectLocalization(key, title);
            ApplyInteractName("talk");
            // 进出水缸时主交互体没变，官方不会重新取文字。只刷新当前绑定的那一行。
            if (!refresh) return;
            var hud = LevelManager.Instance ? LevelManager.Instance.GetComponentInChildren<InteractHUD>(true) : null;
            if (!hud) hud = UnityEngine.Object.FindObjectOfType<InteractHUD>();
            if (!hud) return;
            foreach (var row in hud.GetComponentsInChildren<InteractSelectionHUD>(true))
                if (row.InteractTarget == this && row.text) row.text.text = GetInteractName();
        }
        protected override bool IsBuildingInteractable()
        {
            if (line != null && chinese != L10n.IsChinese) RenameLine(label, line);
            return Time.frameCount > menuChanged && available != null && available();
        }
        protected override void OnInteractCompleted() { if (IsBuildingInteractable()) action?.Invoke(); }
    }
}
