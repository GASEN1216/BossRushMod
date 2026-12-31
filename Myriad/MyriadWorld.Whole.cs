using System;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;
using Post = BossRush.MyriadRoster.Post;

namespace BossRush
{
    internal sealed partial class MyriadRoster
    {
        // 退役不算击杀。取消岗位和掉落监听后，掌鼓人可直接转任同伴。
        internal CharacterMainControl StandDownTower(Post p)
        {
            var actor = p.Actor;
            if (p.Issued && !p.Away && !p.Dead && Active > 0) --Active;
            p.Unhook();
            if (p.AI) known.Remove(p.AI);
            p.Actor = null;
            p.AI = null;
            p.Dead = true;
            p.Issued = p.Away = p.Tracking = false;
            if (actor) actor.gameObject.SetActive(false);
            return actor;
        }
    }

    internal sealed partial class MyriadWorld
    {
        private bool mercyPending, mercyAsked, mercyTalking, alliedThisRun, towerRetired;
        private float mercyAt;
        private Health keeperWatch;
        private DuckovDialogueActor mercySpeaker;
        private CancellationTokenSource mercyLife;
        private CharacterMainControl reserveKeeper;
        private int retiredForEnding;

        internal bool KeeperAllied { get { return alliedThisRun || Story.Mercy; } }
        internal bool WholeUnmasked { get; private set; }
        internal bool WholeEncounterBusy
        {
            get { return mercyPending || mercyTalking || (WholeUnmasked && !wholeFinished); }
        }

        private void WatchKeeper(Health health)
        {
            if (keeperWatch) keeperWatch.OnHealthChange.RemoveListener(ProtectWarning);
            keeperWatch = health;
            if (keeperWatch) keeperWatch.OnHealthChange.AddListener(ProtectWarning);
        }

        // 原版 Health.Hurt 在更新 CurrentHealth 后立即检查死亡，OnHurtEvent 此时已太晚。
        // 只在有资格听劝的首次半血关口接住致命一发及同帧后续弹片。
        private void ProtectWarning(Health hp)
        {
            if (disposed || !hp || hp != keeperWatch || keeper == null || !keeper.Actor ||
                Current != MyriadDeck.Tower || keeper.Actor.Health != hp || hp.IsDead || mercyAsked ||
                towerRetired || KeeperAllied || !CanOfferKeeperMercy || hp.MaxHealth <= 0f ||
                hp.CurrentHealth > hp.MaxHealth*.5f || mercyPending) return;
            mercyPending = true;
            mercyAt = Time.time+1.3f;
            towerLocked = true;
            hp.SetInvincible(true);
            hp.SetHealth(hp.MaxHealth*.5f);
        }

        private bool MaySpeakToKeeper(Duel d)
        {
            // 屋下的两只鼓照常走。选项跨过下层挪排时，已在鼓楼交出的答案仍然有效。
            return !disposed && Session && Session.Ready && d == keeper && d != null &&
                ActivePost(d.Post) && Current == MyriadDeck.Tower && !Traveling && !TowerMoving &&
                !TokenBusy && !HoldingKeeper && CanOfferKeeperMercy;
        }

        private void StopOffering()
        {
            if (!mercyPending) return;
            mercyPending = false;
            if (keeperWatch) keeperWatch.SetInvincible(false);
            towerLocked = TowerMoving || panelHouse != null;
            if (keeper != null && keeper.Actor)
            {
                keeper.Duty.Lock(false);
                keeper.Cool = Time.time+2.2f;
            }
        }

        private void CancelMercy(UIInputEventData input)
        {
            if (input == null || input.Used || !mercySpeaker || !DialogueManager.IsDialogueActiveFor(mercySpeaker)) return;
            input.Use();
            mercyLife?.Cancel();
        }

        private async UniTaskVoid HearWarning(Duel d)
        {
            if (mercyTalking || !MaySpeakToKeeper(d)) return;
            mercyTalking = true;
            var span = mercyLife = new CancellationTokenSource();
            var original = d.Actor.gameObject;
            bool accepted = false;
            int choice = -1;
            try
            {
                int serial = DialogueManager.SequenceFailureSerial;
                string key = d.Post.Slot.NameKey;
                Sign(key,"B01.name");
                mercySpeaker = DialogueActorFactory.Create(original, "Myriad_KeeperMercy", key, Vector3.up*1.55f);
                if (!mercySpeaker) return;
                UIInputManager.OnCancelEarly += CancelMercy;
                // 中断警告不能直接解锁收手选项。未结盟时仍可带空白牌下井拒签。
                var warning = MyriadLines.Pair("M4B.mercy_2");
                await DialogueManager.ShowDialogueSequenceBilingual(mercySpeaker,
                    new[] { MyriadLines.Pair("M4B.mercy_1"), warning }, key+"_Warning", span.Token);
                if (span.IsCancellationRequested || !MaySpeakToKeeper(d) || serial != DialogueManager.SequenceFailureSerial) return;
                int pick = await MyriadChoiceFit.ShowPrompt(mercySpeaker, warning,
                    new[] { MyriadLines.Pair("M4B.mercy_c0"), MyriadLines.Pair("M4B.mercy_c1") }, 0, key+"_Choose", span.Token);
                if (span.IsCancellationRequested || !MaySpeakToKeeper(d) || serial != DialogueManager.SequenceFailureSerial ||
                    (pick != 0 && pick != 1)) return;
                choice = pick;
                if (pick != 0) return;
                // 有牌时必须成功交牌，不能在扣牌失败后改走无牌分支。
                bool carrying = MyriadItemRuntime.Count(BossRushItemIds.MyriadKuangPlaque) > 0;
                accepted = carrying ? HangPlaque(CommitKeeperMercy) : CommitKeeperMercy();
                if (accepted) await DialogueManager.ShowDialogueSequenceBilingual(mercySpeaker,
                    new[] { MyriadLines.Pair(carrying ? "M4B.mercy_yes" : "M4B.mercy_noplate") }, key+"_Bye", span.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!disposed) Debug.LogWarning("[Myriad] keeper offer " + e); }
            finally
            {
                UIInputManager.OnCancelEarly -= CancelMercy;
                if (original && mercySpeaker) DialogueActorFactory.Remove(original);
                mercySpeaker = null;
                mercyLife = null;
                mercyTalking = false;
                span.Dispose();
                if (!disposed)
                {
                    // 问过这一回就不再拦。没谈成便接着打，仍可带着牌子去井底撬缝。
                    mercyAsked = true;
                    StopOffering();
                    if (accepted)
                    {
                        alliedThisRun = true;
                        WaveOff(d);
                        RetireTower(true);
                    }
                    Debug.Log("[Myriad] K04_OFFER choice="+choice+" allied="+accepted);
                }
            }
        }

        // 他拆下一块鼓架当门推开，人从碎木里走掉，不当着面凭空没了。
        private void WaveOff(Duel d)
        {
            if (d == null || !d.Actor || Current != MyriadDeck.Tower) return;
            var at = d.Actor.transform.position;
            var room = Find(MyriadDeck.Tower, at);
            sounds.Play("P11", at);
            if (room == null) return;
            fx.Play(MyriadFx.Joint, room.Root, at + Vector3.up*.95f, Vector3.up, .86f);
            fx.Play(MyriadFx.Crash, room.Root, at + Vector3.up*.05f, Vector3.up, .7f);
        }

        private bool AwaitKeeper(Duel d)
        {
            if (!mercyPending) return false;
            // 已经发生的移排先落回格点。撤掉余下攻击和掀板，避免在选项前后补打一记。
            if (plunge) { FallThrough(); return true; }
            if (TowerMoving) return true;
            if (!mercyTalking)
            {
                d.Cancel(this);
                d.Duty.Lock(true);
                ClearCrossLamps();
                ClearGuest();
                ClosePanels();
                CancelSwing();
                towerLocked = true;
                foreach (var hand in drumHands)
                {
                    if (hand == null || !ActivePost(hand.Post)) continue;
                    hand.Release();
                    hand.Duty.Take(true);
                    hand.Duty.Stop();
                }
                if (!CanOfferKeeperMercy) { StopOffering(); return false; }
                if (Time.time >= mercyAt && !DialogueManager.IsDialogueActive && !Dialogues.DialogueUI.Active &&
                    !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused()) HearWarning(d).Forget();
            }
            return true;
        }

        private void RetireTower(bool join)
        {
            if (towerRetired || Enemies == null) return;
            StopOffering();
            WatchKeeper(null);
            towerRetired = true;
            retiredForEnding = Story.Ending;
            deadDrum = true;
            foe = false;
            StopTower();
            foreach (var p in Enemies.Posts)
            {
                if (p.Slot.Deck != MyriadDeck.Tower) continue;
                Duel d;
                if (duels.TryGetValue(p.Slot.Id,out d))
                {
                    if (d.Music) sounds.Boss(Theme(p.Slot.Chief),p.Actor,false);
                    d.Cancel(this);
                    d.Duty.Lock(false);
                    d.Duty.Stop();
                    duties.Remove(d.Duty);
                    duels.Remove(p.Slot.Id);
                }
                bool keep = join && p.Slot.Chief == MyriadChief.Drum && p.Alive;
                var actor = Enemies.StandDownTower(p);
                if (!actor) continue;
                if (keep)
                {
                    actor.SetTeam(Teams.player);
                    actor.Health.SetInvincible(true);
                    actor.Health.showHealthBar = false;
                    reserveKeeper = actor;
                }
                else Object.Destroy(actor.gameObject);
            }
            Array.Clear(drumHands,0,drumHands.Length);
        }

        private void ReconcileTower()
        {
            if (!towerRetired)
            {
                // 收手后他还有一句话要说，说完再走。
                if (mercyTalking) return;
                if (Story.Ending==2 || Story.Ending==4 || KeeperAllied)
                    RetireTower(Story.Ending==0 && KeeperAllied);
                return;
            }
            if (Story.Ending!=0) { retiredForEnding=Story.Ending; return; }
            if (retiredForEnding==0 || Story.Mercy) return;
            // 黄先生交付新门牌后恢复岗位，不补发上一轮的击杀、悬赏或保底。
            ResetWhole();
            towerRetired=mercyAsked=deadDrum=drumHalf=alliedThisRun=false;
            retiredForEnding=phase=0;
            announced &= ~(1<<(int)MyriadChief.Drum);
            drumRules = new MyriadDrummerRules();
            Array.Clear(sticks,0,sticks.Length);
            foreach (var p in Enemies.Posts)
                if (p.Slot.Deck==MyriadDeck.Tower) { p.Dead=false; p.Retry=0; }
        }

        internal bool StartWholeHunt()
        {
            if (disposed || !Session || !Session.Ready || !shotOwner || !shotOwner.Health || shotOwner.Health.IsDead ||
                Story.Ending!=0 || WholeUnmasked || Enemies==null || paper==null || Current!=MyriadDeck.Well ||
                shifting || Traveling || InCloset || mercyTalking || mercyPending) return false;
            RetireTower(true);
            alliedThisRun=true;
            WholeUnmasked=true;
            paper.Reveal(true);
            sounds.Play("P14",shotOwner.transform.position);
            Narrate("M4B.betray");
            Debug.Log("[Myriad] K04_SEAM keeper="+(reserveKeeper ? "joined" : "summon"));
            return true;
        }

        private void StopWhole()
        {
            UIInputManager.OnCancelEarly -= CancelMercy;
            mercyLife?.Cancel();
            StopOffering();
            WatchKeeper(null);
            ResetWhole();
        }
    }
}
