using System;
using BossRush.Utils;
using UnityEngine;

namespace BossRush
{
    // 布廊不占用第 49 个格子。红结随织房，蓝结只认第三脚落针时的格，
    // 金线按房号追踪从格中路过的那一户。所有状态随本趟的 World 销毁。
    internal sealed partial class MyriadWorld
    {
        private MyriadLoom loom;
        private int loomSteps, loomCell = -1, loomEcho = -1;
        private bool inLoom, loomChinese;
        private Transform loomHall, loomSpindle, loomRing;
        private Vector3 loomCutOffset;
        private MyriadTalk loomPedal, loomRed, loomBlue, loomBack, loomAhead, loomCut;
        private enum LoomGate { Red, Blue, Back, Ahead, Cut }
        private int LoomHome { get { return Gallery.RoomAt(loomCell); } }
        private bool ReadAhead { get { return InkMark("loom")=='旦' || InkMark("loom")=='早'; } }
        private int BlueTarget
        {
            get { return InkMark("loom")=='旧' && inkOld>=0 ? inkOld : LoomHome; }
        }

        // 只读下一声自然鼓已选定的方案。改字不会重抽鼓谱，也不向玩家传递真假门资料。
        internal string ReadInkCurtain()
        {
            if (!inLoom || !ReadAhead || InkBusy || loomCell<0 || galleryClock.Due<=0)
                return L10n.T("要等下一声鼓排好，才能看清。","Wait until the next beat is set.");
            var future=Gallery.Copy();
            future.Apply(galleryClock.Beats[0]);
            int id=future.RoomAt(loomCell);
            if (InkMark("loom")=='早') return BorrowInkSun(id,true);
            if (id==MyriadGrid.LowDoor) return L10n.T("下声鼓后，蓝帘会缝死。","After the next beat the curtain will be sewn shut.");
            int picture=MyriadMapPlan.Picture(id,ulong.MaxValue,false,NextRoomFaces(),mapData!=null && mapData.VaultExposed);
            return L10n.T("按眼下鼓谱，下声鼓后是","Next beat, as planned · ")+
                MyriadLines.Text(MyriadMapPlan.GalleryNameKey(picture));
        }

        private void WeaveStep()
        {
            ++loomSteps;
            if (loomSteps < 3)
            {
                LabelPedal();
                return;
            }
            // 踩下即记原址。梭子还在走时，下一鼓就可能把织房挪走。
            loomCell = Gallery.CellOf(MyriadLoom.Weaver);
            loomPedal.gameObject.SetActive(false);
        }

        private void LabelPedal()
        {
            loomChinese = L10n.IsChinese;
            loomPedal.Rename("LoomPedal", loomSteps == 1 ?
                L10n.T("再踩两下，织出第 49 间", "Two more steps to weave Room 49") :
                L10n.T("最后一脚，记住此处", "One last step to bind this spot"));
        }

        private void OpenLoom()
        {
            var home = Hall(MyriadLoom.Weaver);
            loomHall = MyriadHouse.Child(Root, "ClothPassage");
            loomHall.position = new Vector3(0, 324, 0);
            loomHall.gameObject.SetActive(false);
            DressLoom(loomHall);
            loomSpindle = LoomMark(home.Visual, true);
            loomSpindle.position = LoomFoot(home, new Vector2(-5, -.65f));
            loomRing = LoomMark(home.Visual, false);
            loomRed = LoomDoor(loomSpindle, LoomGate.Red, Vector3.zero);
            loomBlue = LoomDoor(loomRing, LoomGate.Blue, Vector3.zero);
            loomBack = LoomDoor(loomHall, LoomGate.Back, new Vector3(0, 0, -5.3f));
            loomAhead = LoomDoor(loomHall, LoomGate.Ahead, new Vector3(0, 0, 5.3f));
            loomCut = LoomDoor(loomHall, LoomGate.Cut, new Vector3(2.35f, 0, 0));
            RethreadLoom();
            LabelLoom();
            Duckov.UI.NotificationText.Push(L10n.T("第 49 间织好了。红结跟屋走，蓝结留在原地。",
                "Room 49 is woven. The red knot travels with the loom. The blue knot stays here."));
        }

        private MyriadTalk LoomDoor(Transform owner, LoomGate gate, Vector3 local)
        {
            string id = "Loom" + gate;
            var door = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                owner, id, local + Vector3.up * .76f, marker =>
                {
                    marker.Bind(id, GateWords(gate), () => CanLiftCloth(marker, gate), () => LiftCloth(marker, gate));
                    var sphere = marker.GetComponent<SphereCollider>();
                    sphere.radius = 1.54f;
                    sphere.isTrigger = true;
                });
            if (!door) throw new InvalidOperationException(id);
            return door;
        }

        private void RethreadLoom()
        {
            if (loom.Tie(Gallery, loomCell))
            {
                Duckov.UI.NotificationText.Push(L10n.T("绕了一整圈，梭子却多绕了一匝。下次剪金线，布廊还能留着。",
                    "One full circuit left a spare loop. Your next cut will spare the passage."));
            }
            int id = LoomHome;
            bool distinct = id != MyriadLoom.Weaver && id != MyriadGrid.LowDoor;
            loomRing.gameObject.SetActive(false);
            if (distinct)
            {
                var room = Hall(id);
                loomRing.SetParent(room.Visual, false);
                loomRing.position = LoomFoot(room, new Vector2(3.6f, -4.2f));
                loomRing.gameObject.SetActive(true);
            }
            // 换面只发生在落锁时。留相对坐标，房间跨边时不用每帧再找一次走点。
            if (loomEcho >= 0)
            {
                var echo = Hall(loomEcho);
                loomCutOffset = LoomFoot(echo, new Vector2(-3.4f, -3.4f)) - echo.Position;
            }
            loomFray.gameObject.SetActive(loomEcho >= 0);
            loomCut.gameObject.SetActive(loomEcho >= 0);
            if (inLoom)
            {
                LabelLoom();
                sounds.Play("H07", loomAhead.transform);
            }
        }

        private string LoomName(int id)
        {
            ulong backs = id >= 24 && id < 30 && Hall(id).Key != Hall(id).Front ? 1UL << id : 0;
            int picture = MyriadMapPlan.Picture(id, mapped[(int)MyriadDeck.Gallery], studied,
                backs, mapData != null && mapData.VaultExposed);
            return MyriadLines.Text(MyriadMapPlan.GalleryNameKey(picture));
        }

        private string GateWords(LoomGate gate)
        {
            switch (gate)
            {
                case LoomGate.Red: return L10n.T("掀红帘，进第 49 间", "Red knot · Enter Room 49");
                case LoomGate.Blue: return L10n.T("掀蓝帘，进第 49 间", "Blue knot · Enter Room 49");
                case LoomGate.Back: return L10n.T("红帘 · 回织房", "Red curtain · Weaving Room");
                case LoomGate.Ahead:
                    if (ReadAhead) return InkMark("loom")=='早' ?
                        L10n.T("早 · 先掀下一间的暗格","Early · Lift the next cache") :
                        L10n.T("旦 · 看下一声鼓","Dawn · Peek one beat ahead");
                    if (BlueTarget == MyriadGrid.LowDoor) return L10n.T("蓝帘缝死了", "Blue curtain sewn shut");
                    return (InkMark("loom")=='旧' ? L10n.T("旧 · 上一间 ","Old · ") :
                        L10n.T("蓝帘 · ", "Blue curtain · ")) + LoomName(BlueTarget);
                default:
                    return (loom.Spare ? L10n.T("剪备用线 · ", "Use spare loop · ") :
                        L10n.T("剪金线，拆掉布廊 · ", "Cut and lose passage · ")) + LoomName(loomEcho);
            }
        }

        private void LabelLoom()
        {
            loomChinese = L10n.IsChinese;
            loomRed.Rename("LoomRed", GateWords(LoomGate.Red));
            loomBlue.Rename("LoomBlue", GateWords(LoomGate.Blue));
            loomBack.Rename("LoomBack", GateWords(LoomGate.Back));
            loomAhead.Rename("LoomAhead", GateWords(LoomGate.Ahead));
            if (loomEcho >= 0) loomCut.Rename("LoomCut", GateWords(LoomGate.Cut));
        }

        // 用当前朝上的那一面选室内走点，避开桥头和天井。落脚前另验一次地板和净空。
        private static Vector3 LoomFoot(MyriadHouse home, Vector2 desired)
        {
            int best = 0;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < home.Walk.Length; ++i)
            {
                var p = home.Walk[i];
                float d = (p - desired).sqrMagnitude;
                if (d >= distance || Mathf.Abs(p.x) > 8f || Mathf.Abs(p.y) > 8f) continue;
                distance = d;
                best = i;
            }
            var point = home.Walk[best];
            return home.Position + new Vector3(point.x, home.Surface[best] + .045f, point.y);
        }

        private int LoomRoom(LoomGate gate)
        {
            return gate == LoomGate.Cut ? loomEcho : gate == LoomGate.Ahead ? BlueTarget : MyriadLoom.Weaver;
        }

        private Vector3 LoomDestination(LoomGate gate)
        {
            int id = LoomRoom(gate);
            if (id == MyriadLoom.Weaver || id == MyriadGrid.LowDoor || id < 0) return loomSpindle.position;
            if (gate == LoomGate.Ahead) return id==LoomHome ? loomRing.position : LoomFoot(Hall(id),new Vector2(3.6f,-4.2f));
            return Hall(id).Position + loomCutOffset;
        }

        // 离场前用该帘子真实落点准备相邻房间，跨环换边也不把玩家送到缺地板的那一圈。
        private Vector3 LoomFocus(Vector3 player)
        {
            if (loomEcho >= 0 && (player - loomCut.transform.position).sqrMagnitude <= UseClothRangeSq)
                return LoomDestination(LoomGate.Cut);
            return LoomDestination(player.z > loomHall.position.z ? LoomGate.Ahead : LoomGate.Back);
        }

        private const float UseClothRangeSq = 2.4f * 2.4f;
        private bool CanLiftCloth(MyriadTalk marker, LoomGate gate)
        {
            var who = CharacterMainControl.Main;
            if (loomCell < 0 || !CanUseSite() || !Session || !Session.Ready || Current != MyriadDeck.Gallery ||
                !who || !who.Health || who.Health.IsDead || !marker || !marker.isActiveAndEnabled ||
                InCloset != inLoom || BranchCinematic || Traveling || TokenBusy || shifting || !Navigation.Ready ||
                jarModel || seated || departed != 0 || (who.transform.position - marker.transform.position).sqrMagnitude > UseClothRangeSq)
                return false;
            if (gate == LoomGate.Red || gate == LoomGate.Blue)
                return !inLoom && (gate == LoomGate.Red || LoomHome != MyriadGrid.LowDoor && LoomHome != MyriadLoom.Weaver);
            return inLoom && (gate != LoomGate.Cut || loomEcho >= 0) &&
                (gate == LoomGate.Ahead && (ReadAhead || BlueTarget == MyriadGrid.LowDoor) || LandingLinked(LoomDestination(gate)));
        }

        private void LiftCloth(MyriadTalk marker, LoomGate gate)
        {
            if (!CanLiftCloth(marker, gate)) return;
            var who = CharacterMainControl.Main;
            if (!inLoom)
            {
                LeaveCountdown();
                sounds.Play("R18", marker.transform.position);
                loomHall.gameObject.SetActive(true);
                InCloset = inLoom = true;
                lastWalk = null;
                Tenants.ChangedFloor();
                who.SetPosition(loomHall.position + new Vector3(0, .06f, gate == LoomGate.Red ? -3.4f : 3.4f));
                LabelLoom();
                bool bothLoom = !ReadAhead && BlueTarget==MyriadLoom.Weaver;
                if (InkReady && !bothLoom)
                    Duckov.UI.NotificationText.Push(L10n.T("M 改字 · 蓝帘上添一竖回旧屋，添一横看下声鼓。",
                        "M · Strokes. Add a post for the old room or a bar to preview the next beat."));
                if (bothLoom)
                    Duckov.UI.NotificationText.Push(L10n.T("两头都是织房。出去挪一排，看看哪户会搬进来。",
                        "Both ends lead to the loom. Step outside and shift its row to get a new neighbor."));
                return;
            }
            if (gate==LoomGate.Ahead && ReadAhead)
            {
                Duckov.UI.NotificationText.Push(ReadInkCurtain());
                return;
            }
            int target = LoomRoom(gate);
            if (target == MyriadGrid.LowDoor)
            {
                Duckov.UI.NotificationText.Push(L10n.T("帘后那道门太矮，得走正门。", "The Low Door only opens from the gallery."));
                return;
            }
            var point = LoomDestination(gate);
            if (!TryLoomFloor(Hall(target), point, out var landing))
            {
                Duckov.UI.NotificationText.Push(L10n.T("脚下还没接好，等一等再掀帘。", "The floor is still settling. Try again shortly."));
                return;
            }
            lastWalk = null;
            who.SetPosition(landing);
            InCloset = inLoom = false;
            Tenants.ChangedFloor();
            loomHall.gameObject.SetActive(false);
            sounds.Play(gate == LoomGate.Cut ? "H07" : "R18", landing);
            if (gate != LoomGate.Cut) return;
            loomEcho = -1;
            loomFray.gameObject.SetActive(false);
            loomCut.gameObject.SetActive(false);
            if (loom.SpendSpare())
            {
                Duckov.UI.NotificationText.Push(L10n.T("备用线断了，红蓝两结还在。", "The spare loop broke. Both knots held."));
                return;
            }
            loomCell = -1;
            loomSpindle.gameObject.SetActive(false);
            loomRing.gameObject.SetActive(false);
            Duckov.UI.NotificationText.Push(L10n.T("布廊拆成了一地线头。", "The passage unraveled into loose thread."));
        }

        private bool TryLoomFloor(MyriadHouse room, Vector3 preferred, out Vector3 landing)
        {
            if (TrySupport(preferred, 2f, out landing) && Find(Current, landing) == room && LandingLinked(landing))
                return true;
            // 拾取物、换面和临时机关可能占住原落点，宁可留在帘前也不扣掉金线。
            for (int i = 0; i < room.Walk.Length; ++i)
            {
                var p = room.Walk[i];
                if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) > 7.5f) continue;
                var at = room.Position + new Vector3(p.x, room.Surface[i], p.y);
                if ((at - preferred).sqrMagnitude > 25f || !LandingLinked(at)) continue;
                if (TrySupport(at, 1f, out landing) && Find(Current, landing) == room) return true;
            }
            return false;
        }

        private void TickLoom(CharacterMainControl who)
        {
            if (loomSteps < 3)
            {
                if (loomChinese != L10n.IsChinese) LabelPedal();
                return;
            }
            if (!loomHall && weaving == 0 && !shifting) OpenLoom();
            if (loomCell < 0 || !loomHall) return;
            if (loomChinese != L10n.IsChinese) LabelLoom();
            if (!inLoom || !who || !who.Health || who.Health.IsDead) return;
            var p = who.transform.position - loomHall.position;
            if (p.y < -1.5f || Mathf.Abs(p.x) > 4f || Mathf.Abs(p.z) > 7f)
                who.SetPosition(loomHall.position + new Vector3(0, .06f, -3.4f));
        }
    }
}
