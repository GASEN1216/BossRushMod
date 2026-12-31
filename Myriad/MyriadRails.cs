using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private sealed class Rail
        {
            internal Transform Frame;
            internal MyriadHoistAction Site;
            internal bool Visible;
            internal void Show(bool value)
            {
                if (Visible == value) return;
                Frame.gameObject.SetActive(value);
                Site.gameObject.SetActive(value);
                Visible = value;
            }
        }

        // 平常不设路障。红灯时只从有门、有桥、落定后仍能回屋的这一侧上车。
        private readonly Rail[,] rails = new Rail[96,4];
        private readonly List<Rail> raised = new List<Rail>(24);
        private Rail heldRail;
        private CharacterMainControl passenger;
        private bool railMobile;
        private float nextRailScan, boarded, leavingRail;
        private Vector3 railStart;
        internal Vector3 HandRailPoint
        {
            get { return heldRail == null ? Vector3.zero : heldRail.Frame.TransformPoint(2.28f,.692f,10.431f); }
        }

        private Rhythm RailClock { get { return Current == MyriadDeck.Well ? wellClock : galleryClock; } }
        private static int RailIndex(MyriadHouse h) { return h.Id + (h.Deck == MyriadDeck.Well ? 48 : 0); }
        private bool AlongRail(MyriadHouse h, int side)
        {
            var preview = RailClock.Preview;
            int bit = 1 << side;
            return preview != null && h.Deck == Current && (h.Doors & bit) != 0 &&
                ActiveGrid.CellOf(h.Id) != preview.CellOf(h.Id) && preview.LinkedRoom(h.Id,bit) >= 0;
        }

        private bool CanBoard(MyriadHoistAction site)
        {
            // 另一层已敲第一槌时暂不上车，否则双方都要等对方先走。
            if ((RailClock==galleryClock?wellClock:galleryClock).Played ||
                !AlongRail(site.Room,site.Number) || InCloset || pausedUntil > Time.time ||
                RailClock.Due - Time.time < .65f) return false;
            var rail = rails[RailIndex(site.Room),site.Number];
            if (rail == null || !rail.Visible) return false;
            // 交互仍量到原门洞中线，不能套用宽桥适配后的车板局部坐标。
            Vector3 at = Quaternion.Inverse(rail.Frame.localRotation) *
                site.Room.Visual.InverseTransformPoint(CharacterMainControl.Main.transform.position);
            return Mathf.Abs(at.x) < 1.18f && Mathf.Abs(at.y) < .5f && at.z >= 9.15f && at.z <= 12.86f;
        }

        private void BoardRail(MyriadHoistAction site)
        {
            var me = CharacterMainControl.Main;
            if (!me || !me.movementControl || !me.Health || me.Health.IsDead || !CanBoard(site)) return;
            heldRail = rails[RailIndex(site.Room),site.Number];
            passenger = me;
            railStart = heldRail.Frame.InverseTransformPoint(me.transform.position);
            railMobile = me.movementControl.enabled;
            me.movementControl.enabled = false;
            LevelManager.Instance.InputManager.SetMoveInput(Vector2.zero);
            boarded = Time.time;
            leavingRail = -1;
            Pose(me,MyriadPose.Jump,.46f);
            sounds.Play("V01",me.transform);
        }

        private void ReleaseRail()
        {
            if (passenger && passenger.movementControl) passenger.movementControl.enabled = railMobile;
            passenger = null;
            heldRail = null;
            nextRailScan = 0;
        }

        // 先越过门槛再侧跳。抱住的屋由 BeginSlide 选作相对运动原点，不加免伤，不扣令。
        private void CarryOnRail()
        {
            var bar = heldRail.Frame;
            if (!passenger || !passenger.Health || passenger.Health.IsDead || passenger != CharacterMainControl.Main ||
                !bar || heldRail.Site.Room.Deck != Current) { ReleaseRail(); return; }
            Vector3 foothold = new Vector3(2.28f,.095f,10.203f);
            Vector3 at = foothold;
            float t = Time.time - boarded;
            if (leavingRail < 0 && !shifting && (RailClock.Preview == null || pausedUntil > Time.time))
            {
                leavingRail = Time.time;
                Pose(passenger,MyriadPose.Jump,.36f);
            }
            if (leavingRail >= 0)
            {
                float u = Mathf.Clamp01((Time.time-leavingRail)/.54f);
                float center = bar.InverseTransformPoint(heldRail.Site.Room.Visual.position).x;
                at.x = Mathf.Lerp(at.x,center,Mathf.SmoothStep(0,1,u/.52f));
                at.z = Mathf.Lerp(at.z,8.37f-RailStandoff,Mathf.SmoothStep(0,1,(u-.39f)/.61f));
                at.y = Mathf.Lerp(at.y,.04f,u) + .37f*4*u*(1-u);
                passenger.SetPosition(bar.TransformPoint(at));
                if (u >= 1)
                {
                    Pose(passenger,MyriadPose.Landing,.38f);
                    sounds.Play("V03",passenger.transform);
                    ReleaseRail();
                }
                return;
            }
            if (t < .48f)
            {
                float u = Mathf.Clamp01(t/.48f);
                at.z = Mathf.Lerp(railStart.z,at.z,Mathf.SmoothStep(0,1,u/.62f));
                at.x = Mathf.Lerp(railStart.x,at.x,Mathf.SmoothStep(0,1,(u-.31f)/.69f));
                at.y = Mathf.Lerp(railStart.y,at.y,u) + .59f*4*u*(1-u);
            }
            else Pose(passenger,MyriadPose.Grip,Mathf.Max(.25f,shifting ?
                MyriadRules.ShiftSeconds + began - Time.time : RailClock.Due + MyriadRules.ShiftSeconds - Time.time));
            var target = bar.TransformPoint(at);
            if ((passenger.transform.position-target).sqrMagnitude > .000001f) passenger.SetPosition(target);
            passenger.SetAimPoint(HandRailPoint);
        }

        private void TickRails(Vector3 viewer)
        {
            if (heldRail != null) CarryOnRail();
            bool show = !shifting && !Traveling && (Current == MyriadDeck.Gallery || Current == MyriadDeck.Well) &&
                RailClock.Preview != null && pausedUntil <= Time.time;
            if (!show && raised.Count == 0 || show && Time.time < nextRailScan) return;
            nextRailScan = show ? Time.time + .14f : 0;
            for (int i = raised.Count-1; i >= 0; --i)
            {
                var r = raised[i];
                if (r == heldRail || show && (r.Site.transform.position-viewer).sqrMagnitude < 26*26 &&
                    AlongRail(r.Site.Room,r.Site.Number)) continue;
                r.Show(false);
                raised.RemoveAt(i);
            }
            if (!show) return;
            for (int id = 0; id < 48; ++id)
            {
                var h = ById[(int)Current,id];
                if ((h.Position-viewer).sqrMagnitude > 34*34) continue;
                for (int side = 0; side < 4; ++side)
                {
                    if (!AlongRail(h,side)) continue;
                    var point = Quaternion.Euler(0,90*side,0)*new Vector3(.18f,.58f,11.02f);
                    if ((h.Position+point-viewer).sqrMagnitude > 23*23) continue;
                    int index = RailIndex(h);
                    var r = rails[index,side];
                    if (r == null)
                    {
                        r = rails[index,side] = new Rail { Frame = MakeRail(h,side),
                            Site = AddRide(h,"rail",point,1.97f,side) };
                    }
                    if (r.Visible) continue;
                    r.Show(true);
                    raised.Add(r);
                }
            }
        }
    }
}
