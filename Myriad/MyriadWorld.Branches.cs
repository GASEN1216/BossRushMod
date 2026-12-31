using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private Transform lowScreen, brokenChalk;
        private bool chalkVisible, arranged, walkedFromOutside, takingOver, retired;
        private float takeoverAt;
        private Vector3 approach;
        // 井底那道缝在哪几间，撬开之后几时听见头顶的门响。
        private ulong seamRooms;
        private float upstairsAt;
        private bool TellingEnding { get { return restAt > 0 && !noted || takingOver; } }
        internal bool BranchCinematic { get { return TellingEnding || WholeEncounterBusy; } }

        private void AdoptEnding(int bit)
        {
            Story.Ending = bit;
            SetScreen();
            Story.EndingMask |= bit;
            Story.Rested = bit == 1;
            Story.Carved = Story.Mercy = Story.Burnt = awardPlaque = false;
            // 三条路走到头都算有了自己的一间。
            MyriadHonors.Award("room_for_everyone");
        }

        private static void RevealNote(int bit, string title)
        {
            MyriadRuntimeModule.Persistence?.RevealEnding(bit);
            Duckov.UI.NotificationText.Push(string.Format(MyriadLines.Text("S.kept"), MyriadLines.Text(title)));
        }

        private void InstallBranches()
        {
            lowScreen = MechanismMesh(LowHome.Visual, "low_screen");
            SetScreen();
            if (!Story.SecondChapter)
            {
                AddStorySite(LowHome, "S.bed", new Vector3(-3.45f,.82f,-3f),
                    () => !Narrating, marker => Narrate("M1.lowdoor_shut"));
                return;
            }
            MechanismMesh(LowHome.Visual, "low_clothes");
            MechanismMesh(LowHome.Visual, "low_slips");
            if (Story.Ending != 0) return;
            var mirror = ById[1,30];
            if (!Story.Chalk)
            {
                brokenChalk = MechanismMesh(mirror.Visual, "low_chalk");
                brokenChalk.gameObject.SetActive(false);
                AddStorySite(mirror, "M4B.chalk_act", new Vector3(-5.74f, .54f, -6.15f),
                    () => chalkVisible && !Story.Chalk, TakeChalk);
            }
            if (!Story.BranchOpen) return;
            foreach (var room in Rooms)
            {
                if (room == null || room.Front != "well10") continue;
                seamRooms |= 1UL << room.Id;
                AddStorySite(room, "M4B.pry_act", new Vector3(1.94f, .73f, -1.24f),
                    () => CanPry, marker => PrySeam(room, marker).Forget());
            }
        }

        private void AddStorySite(MyriadHouse room, string label, Vector3 offset, Func<bool> ready, Action<MyriadTalk> act)
        {
            var point = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                room.Root, "Story_" + label, offset, marker =>
                {
                    marker.BindLine(label, label,
                        () => !BranchCinematic && reading == null && ready() && AtPage(room, marker), () => act(marker));
                    var trigger = marker.GetComponent<SphereCollider>();
                    trigger.radius = 1.56f;
                    trigger.isTrigger = true;
                });
            if (!point) throw new InvalidOperationException(label);
            if (label == "M4B.chalk_act") chalkPoint = point;
        }

        private MyriadTalk chalkPoint;
        private void DropChalk(MyriadHouse room, Vector3 corner)
        {
            if (!brokenChalk || !chalkPoint || Story.Chalk || chalkVisible || Story.Ending != 0) return;
            // 哪一面镜子先盯住玩家，粉笔就从那一角的镜脚滑出。每趟仅一截。
            var floor = NearFree(room, corner * .945f) - room.Position;
            brokenChalk.localPosition = new Vector3(floor.x, .028f, floor.z);
            chalkPoint.transform.localPosition = brokenChalk.localPosition + Vector3.up * .5f;
            brokenChalk.gameObject.SetActive(true);
            chalkVisible = true;
        }

        private void TakeChalk(MyriadTalk point)
        {
            if (MyriadRuntimeModule.Persistence?.TakeChalk() != true) return;
            Story.Chalk = true;
            chalkVisible = false;
            brokenChalk.gameObject.SetActive(false);
            sounds.Play("P13", point.transform);
            Narrate("M4B.chalk_got");
        }

        internal bool CanOfferKeeperMercy
        {
            get { return Story.Blank && Story.Hidden == 7 && Story.Chalk && !WholeUnmasked; }
        }

        internal bool CommitKeeperMercy()
        {
            if (!CanOfferKeeperMercy || MyriadRuntimeModule.Persistence?.Pledge(false) != true) return false;
            Story.Mercy = true;
            awardPlaque = false;
            return true;
        }

        private bool CanPry
        {
            get
            {
                return Story.BranchOpen && !WholeUnmasked && (Story.Burnt || Story.Mercy ||
                    CanOfferKeeperMercy && MyriadItemRuntime.Count(BossRushItemIds.MyriadKuangPlaque) > 0);
            }
        }

        private async UniTaskVoid PrySeam(MyriadHouse room, MyriadTalk marker)
        {
            if (!CanPry || !AtPage(room,marker) || reading != null || DialogueManager.IsDialogueActive ||
                Dialogues.DialogueUI.Active) return;
            var span = new CancellationTokenSource();
            reading = span;
            UIInputManager.OnCancelEarly += ClosePage;
            try
            {
                // 名牌写眼前的东西，不写按键上的动作。
                const string key = "BossRush_Myriad_L.gear";
                Sign(key, "L.gear");
                int serial = DialogueManager.SequenceFailureSerial;
                paperReader = DialogueActorFactory.Create(marker.gameObject, key, key, Vector3.up);
                if (!paperReader) return;
                var warning = MyriadLines.Pair("M4B.pry_warn");
                await DialogueManager.ShowDialogueSequenceBilingual(paperReader,
                    new[] { warning }, key, span.Token);
                if (!CanPry || !AtPage(room, marker) || span.IsCancellationRequested ||
                    serial != DialogueManager.SequenceFailureSerial) return;
                int yes = await MyriadChoiceFit.ShowPrompt(paperReader, warning,
                    new[] { MyriadLines.Pair("M4B.pry_act"), MyriadLines.Pair("UI.cancel") }, 0, key + "_Pry", span.Token);
                if (yes != 0 || !CanPry || !AtPage(room,marker) || span.IsCancellationRequested ||
                    serial != DialogueManager.SequenceFailureSerial) return;
                // 廊间还在挪排就等它落锁，免得牌已经交了、缝却没撬开。
                while (shifting && !span.IsCancellationRequested) await UniTask.Yield();
                if (!CanPry || !AtPage(room, marker) || span.IsCancellationRequested) return;
                // 也可拿空白牌直接下井拒签。选择与收手共用盟约，死后保留，不重复扣牌。
                if (Story.Blank && !HangPlaque(CommitKeeperMercy)) return;
                if (StartWholeHunt()) upstairsAt = Time.time + 3.1f;
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!disposed) Debug.LogWarning("[Myriad] Pry " + ex); }
            finally
            {
                UIInputManager.OnCancelEarly -= ClosePage;
                paperReader = null;
                reading = null;
                span.Dispose();
            }
        }

        internal bool CommitWholeVictory()
        {
            if (!WholeUnmasked || MyriadRuntimeModule.Persistence?.WinWhole() != true) return false;
            AdoptEnding(2);
            return true;
        }

        private bool PlateReady(bool carve)
        {
            if (!Story.Blank || WholeUnmasked || BranchCinematic || !CanUseSite()) return false;
            if (carve ? Story.FakeLoopHits < 3 || !NpcQuestRuntimeModule.Finished(590411) ||
                !NpcQuestRuntimeModule.Finished(590410) : !CanOfferKeeperMercy) return false;
            return MyriadItemRuntime.Count(BossRushItemIds.MyriadKuangPlaque) > 0;
        }

        private void BindRoutes(Lodger v, MyriadTalk talk, List<InteractableBase> group)
        {
            if (!Story.BranchOpen || v.Id != 2 && v.Id != 4) return;
            if (v.Id == 2) PlateOption(v, talk, group, false);
            PlateOption(v, talk, group, true);
        }

        private void PlateOption(Lodger v, MyriadTalk talk, List<InteractableBase> group, bool carve)
        {
            string label = carve ? "M4C.carve_act" : "M4B.burn_act";
            var action = NPCInteractionGroupHelper.AddSubInteractable<MyriadTalk>(talk.transform, label, group,
                x => x.BindLine(label, label, () => !serving && Available(v) && PlateReady(carve),
                () => Talk(v, carve ? 13 : 12).Forget()));
            if (!action) throw new InvalidOperationException(label);
            action.ShowWhen(() => PlateReady(carve));
        }

        private async UniTask ChoosePlate(Lodger v, bool carve, CancellationToken cancel, int serial)
        {
            if (!PlateReady(carve)) return;
            var warning = carve ? MyriadLines.Pair("M4C.carve_warn") : null;
            if (carve) await DialogueManager.ShowDialogueSequenceBilingual(v.Actor,
                new[] { warning }, v.Key + "_Carve", cancel);
            if (!Available(v) || cancel.IsCancellationRequested || serial != DialogueManager.SequenceFailureSerial) return;
            int choice = await MyriadChoiceFit.ShowPrompt(v.Actor, warning,
                new[] { MyriadLines.Pair(carve ? "M4C.carve_act" : "M4B.burn_act"), MyriadLines.Pair("UI.cancel") },
                0, v.Key + "_Plate", cancel);
            if (choice != 0 || !Available(v) || cancel.IsCancellationRequested ||
                serial != DialogueManager.SequenceFailureSerial || !PlateReady(carve)) return;
            var save = MyriadRuntimeModule.Persistence;
            if (save == null || !HangPlaque(() => carve ? save.Carve() : save.Pledge(true))) return;
            Story.Carved = carve;
            Story.Burnt = !carve;
            awardPlaque = false;
            sounds.Play(carve ? "P14" : "H16", v.Duck.transform);
            string reply = carve ? (v.Id == 4 ? "M4C.carve_yan" : "M4C.carve_lu") : "M4B.burn_reply";
            await DialogueManager.ShowDialogueSequenceBilingual(v.Actor, new[] { MyriadLines.Pair(reply) },
                v.Key + "_PlateDone", cancel);
        }

        // 按剧情 §5.2 与进度表 2026-12-29 的裁定：只在刻名后用鼓令挪到位才给入门资格。
        private void ReadRow(bool manual)
        {
            if (!Story.Carved || takingOver || !MyriadMapPlan.DeedRow(Gallery))
            {
                arranged = false;
                return;
            }
            if (arranged || !manual || planCount != 1 || !MyriadMapPlan.MovedDeedRoom(Gallery, plan[0].Inverse)) return;
            arranged = true;
            sounds.Play("P14", LowHome.Root);
            Narrate("M4C.row_set");
        }

        internal void CancelDoorApproach() { walkedFromOutside = false; }

        private int approachSide;
        private Vector3 retirementFoot;
        private bool deedRead;
        private float quitAt;
        // 字幕念完才往下走。换了语言、读得慢也不会丢半句。上限只防字幕被别的界面一直盖住。
        private bool SaidBy(float elapsed, float soonest, float stalled)
        {
            // 只计算本幕中连续读不到字幕的时间。正常排队或朗读再长也不拿来抵扣。
            return elapsed >= soonest && (!Narrating ||
                Mathf.Min(elapsed, Time.time - narration.LastReadAt) >= stalled);
        }

        private void TickBranches()
        {
            if (takingOver)
            {
                float elapsed = Time.time - takeoverAt;
                // 排齐提示还在读，或字幕曾被界面遮住时，让自然鼓也等到末句收完。
                if (pausedUntil < Time.time + .5f) MapPauseUntil(Time.time + 1f);
                // 新牌子钉上去，门灯先猛亮一下再稳住。
                if (doorLight) doorLight.intensity = Mathf.Lerp(3.4f, 1.58f, Mathf.SmoothStep(0, 1, elapsed / 2.6f));
                if (elapsed >= 2.5f && !deedRead)
                {
                    deedRead = true;
                    Narrate("M4C.takeover_2");
                }
                // N16 的五秒静默由动作时钟决定。双语字幕在自己的队列里读完。
                if (!retired && elapsed >= 5f)
                {
                    retired = true;
                    quitAt = elapsed;
                    sounds.StorySilence(false);
                    BeginKeeperRetirement();
                    if (keeperDown) Narrate("M4C.keeper_gone");
                    else Narrate("M4C.keeper_quit");
                    Debug.Log("[Myriad] C_RETIRE elapsed=" + elapsed);
                }
                // 退场后至少停三秒。只有字幕连续九秒无法推进才解开，英文长句和排队时间不占这个上限。
                else if (retired && SaidBy(elapsed - quitAt, 3f, 9f))
                {
                    takingOver = false;
                    RevealNote(4, "N16.title");
                }
                return;
            }
            if (upstairsAt > 0 && Time.time >= upstairsAt)
            {
                upstairsAt = 0;
                if (WholeUnmasked && whole == null && Current != MyriadDeck.Gallery)
                {
                    sounds.Play("P11", CharacterMainControl.Main.transform);
                    Narrate("M4B.go_up");
                }
            }
            if (!arranged || !Story.Carved) return;
            var actor = CharacterMainControl.Main;
            if (!actor || !actor.Health || actor.Health.IsDead || Current != MyriadDeck.Gallery ||
                FloorMoving || Traveling || InCloset || TokenBusy || DialogueManager.IsDialogueActive ||
                Dialogues.DialogueUI.Active || serving || reading != null || !CanUseSite())
            {
                walkedFromOutside = false;
                return;
            }
            Vector3 here = actor.transform.position - LowHome.Position;
            float edge = Mathf.Max(Mathf.Abs(here.x), Mathf.Abs(here.z));
            // 先站上门槛外的走道，再连续走进屋，挪屋推入、换层落入和传送都不触发。
            if (Mathf.Abs(here.y) > 1.8f || edge > 14f || (approach - here).sqrMagnitude > 9f)
                walkedFromOutside = false;
            approach = here;
            int side = Mathf.Abs(here.x) > Mathf.Abs(here.z)
                ? (here.x < 0 ? MyriadGrid.West : MyriadGrid.East)
                : (here.z < 0 ? MyriadGrid.South : MyriadGrid.North);
            bool onBridge = (LowHome.Doors & side) != 0 && Mathf.Min(Mathf.Abs(here.x), Mathf.Abs(here.z)) < LowHome.LaneHalf + .07f;
            if (edge > 10.05f && edge <= 14f && Mathf.Abs(here.y) < 1.25f)
            {
                walkedFromOutside = onBridge;
                approachSide = side;
            }
            if (side != approachSide || !onBridge) walkedFromOutside = false;
            if (!walkedFromOutside || edge > 9.35f || Mathf.Abs(here.y) > 1.25f) return;
            if (MyriadRuntimeModule.Persistence?.TakeOver() != true) return;
            AdoptEnding(4);
            arranged = false;
            retirementFoot = actor.transform.position - LowHome.Position;
            takingOver = true;
            takeoverAt = Time.time;
            RecognizeLandlord();
            ShowPlaque();
            MapPauseUntil(Mathf.Max(pausedUntil, takeoverAt + 19f));
            // 换东家这几句话里，屋里的敌人先停手。
            BeginDoorQuiet();
            sounds.StorySilence(true);
            fx.Play(MyriadFx.Joint, LowHome.Root, LowHome.Position + Doorpost + new Vector3(0f, .16f, -.13f), Vector3.back, .62f);
            Narrate("M4C.takeover_1");
            Debug.Log("[Myriad] C_DEED door=" + Gallery.CellOf(MyriadGrid.LowDoor) +
                " inn=" + Gallery.CellOf(11) + " smith=" + Gallery.CellOf(0));
        }

        private Vector3 screenAt;
        private void SetScreen()
        {
            screenAt = Vector3.forward * (Story.Ending != 0 ? -1.33f : Story.SecondChapter ? -.07f : 0f);
            if (lowScreen) lowScreen.localPosition = screenAt;
        }

        private void ShakeScreen(float time)
        {
            if (!lowScreen || Story.ReducedMotion) return;
            float strength = time >= .64f ? 0f : Mathf.Sin(time * 55f) * Mathf.Exp(-time * 6f);
            lowScreen.localPosition = screenAt + Vector3.right * (.042f * strength);
        }
    }
}
