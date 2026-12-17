using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Toss
        {
            internal Transform Prop;
            internal Vector3 Start, End;
            internal float Delay, Duration, Age;
            internal bool Flying;
        }

        private readonly List<Toss> thrown = new List<Toss>();
        private string movingShutter;
        private bool raising;
        private float shutterAge;
        private MoonwatchDeviceInteractable liftControl;
        private Vector3 liftBase, liftDeparture;
        private bool liftAscending, liftArrived, liftMovementEnabled;
        private float domeStart = -1, splashTime = -1, snapTime = -1, rockTime = -1, shatterTime = -1;
        private Transform windingRack;
        private Quaternion moonRest;
        private bool moonCaptured, domeClosing;

        private void ThrowProp(Post post, string name, float delay, float duration, Vector3 at)
        {
            var hand = post.Actor.RightHandSocket;
            if (!hand) return;
            var item = MoonwatchModels.Copy(name, hand);
            if (!item) return;
            thrown.Add(new Toss { Prop = item.transform, End = at, Delay = delay, Duration = duration });
        }

        private void TickThrownProps(float dt)
        {
            for (int i = thrown.Count - 1; i >= 0; --i)
            {
                var item = thrown[i];
                item.Age += dt;
                if (!item.Prop || item.Age >= item.Delay + item.Duration)
                {
                    if (item.Prop) Destroy(item.Prop.gameObject);
                    thrown.RemoveAt(i);
                    continue;
                }
                if (item.Age < item.Delay) continue;
                if (!item.Flying)
                {
                    item.Start = item.Prop.position;
                    item.Prop.SetParent(root.transform, true);
                    item.Flying = true;
                }
                float t = (item.Age - item.Delay) / item.Duration;
                item.Prop.position = Vector3.Lerp(item.Start, item.End, t) + Vector3.up * (5 * t * (1 - t));
                item.Prop.Rotate(Vector3.right, 360 * dt);
            }
        }

        private float Reel(string actor, string motion, string bone, float time)
        {
            var clip = show.Clip(actor, motion);
            var rig = clip ? show.Rig(actor) : null;
            if (rig == null) return 0;
            rig.Sample(clip, Mathf.Repeat(time, clip.length) / clip.length);
            var shaft = rig.Bone(bone);
            if (!shaft) return 0;
            var euler = shaft.localEulerAngles;
            return Mathf.Repeat((euler.x + euler.y + euler.z) / 360, 1);
        }

        private float Oscillation(string actor, string motion, string bone, float time)
        {
            var clip = show.Clip(actor, motion);
            var rig = clip ? show.Rig(actor) : null;
            if (rig == null) return 0;
            var joint = rig.Bone(bone);
            if (!joint) return 0;
            rig.Sample(clip, 0);
            float origin = joint.position.x;
            rig.Sample(clip, Mathf.Repeat(time, clip.length) / clip.length);
            return Mathf.Clamp(joint.position.x - origin, -.2f, .2f);
        }

        private void SwayMoon(string motion, float time)
        {
            if (!moonCaptured) { moonRest = moon.localRotation; moonCaptured = true; }
            var clip = show.Clip("prop_moon", motion);
            var rig = clip ? show.Rig("prop_moon") : null;
            if (rig == null) return;
            var body = rig.Bone("moon_body");
            if (!body) return;
            rig.Sample(clip, 0);
            var rest = body.rotation;
            rig.Sample(clip, Mathf.Repeat(time, clip.length) / clip.length);
            var turn = body.rotation * Quaternion.Inverse(rest);
            moon.localRotation = (motion == "roll_wobble" ? moon.localRotation : moonRest) * turn;
        }

        private float SampleJaw(float fraction)
        {
            // 设计每两秒一次，FBX 一轮 2.4 秒，归一到半周期闭合点。
            var clip = show.Clip("jaw_crusher", "run_loop");
            var rig = clip ? show.Rig("jaw_crusher") : null;
            if (rig == null) return fraction;
            var bone = rig.Bone("crusher_jaw");
            if (!bone) return fraction;
            rig.Sample(clip, 0);
            var open = bone.rotation;
            rig.Sample(clip, .5f);
            float span = Quaternion.Angle(open, bone.rotation);
            rig.Sample(clip, .5f * fraction);
            return span > .1f ? Mathf.Clamp01(Quaternion.Angle(open, bone.rotation) / span) : fraction;
        }

        private void StartShutter(int hall, bool up)
        {
            movingShutter = "shutter_" + hall;
            states.StartMotion("outer.shutter", movingShutter);
            raising = up;
            shutterAge = 0;
        }

        private void SetLiftPose(float height, float fold)
        {
            states.Move("lift", height);
            states.Blend("lift_gate", "closed", "folded", fold);
            // 井门姿态已包含北移量，只叠加轿厢相对 G 层的行程。
            states.Mover("lift_gate").position += states.Mover("lift").position - liftBase;
        }

        private void ParkElevator(string layer)
        {
            if (states == null) return;
            if (layer == "G") SetLiftPose(0, 1);
            else if (layer == "main") SetLiftPose(1, 0);
        }

        private void BoardElevator(MoonwatchDeviceInteractable control, bool ascending)
        {
            extraction.CancelLift();
            crankHandle = Powered ? null : control.transform;
            if (states == null) return;
            liftControl = control;
            liftDeparture = player.transform.position;
            liftAscending = ascending;
            liftArrived = false;
            liftMovementEnabled = player.movementControl.MovementEnabled;
            try
            {
                // CharacterMainControl 直接调用 UpdateMovement，需用官方开关暂停重力与胶囊。
                player.movementControl.MovementEnabled = false;
                // 坝顶和 G 层分属两个坐标系。井道在 G 的场景分区，乘员随轿厢一起走。
                bool crossing = region != "G";
                ParkElevator(region);
                world.ShowRegion("G");
                region = "G";
                if (crossing) Dip();
                FollowElevator();
                ApplyRegionLighting(player.transform.position);
            }
            catch
            {
                ReleaseElevator();
                throw;
            }
        }

        private void FollowElevator()
        {
            Vector3 car = states.Mover("lift").position;
            // 底板上表面高出楼层地坪 15 cm，脚底再留 5 cm，与其他换层落点一致。
            car.y += world.Exits["lift"].position.y + .20f - liftBase.y;
            // 移动中的每帧只更新乘员位置。到站与取消时才发出正式换层通知。
            player.movementControl.ForceSetPosition(car);
        }

        private void TickElevator()
        {
            if (ReferenceEquals(liftControl, null)) return;
            if (!liftControl || !liftControl.Interacting) { ReleaseElevator(); return; }
            if (!CanLift) { liftControl.StopInteract(); return; }
            // 对齐官方交互进度。只在 G 层开关门，通电时 0.5 秒折门、1.5 秒行程。
            var progress = liftControl.GetProgress();
            if (!progress.inProgress || progress.total <= 0) return;
            float gateTime = Mathf.Min(1f, progress.total * .25f);
            float travel = progress.total - gateTime;
            float t = Mathf.Clamp01((progress.current - (liftAscending ? gateTime : 0)) / travel);
            float gate = Mathf.Clamp01((progress.current - (liftAscending ? 0 : travel)) / gateTime);
            if (gate > 0 && gate < 1)
                gate = show.Travel("freight_lift", liftAscending ? "gate_close" : "gate_open", "lift_gate_post_04", gate);
            SetLiftPose(Mathf.SmoothStep(0, 1, liftAscending ? t : 1 - t), liftAscending ? 1 - gate : gate);
            FollowElevator();
        }

        private void ReleaseElevator()
        {
            if (crankHandle) ReleaseCrank();
            crankHandle = null;
            if (ReferenceEquals(liftControl, null)) return;
            liftControl = null;
            try
            {
                // 只有目的地落脚和切层都成功才算到站。取消、丢摇把、落点失效都退回原处。
                if (liftArrived || !IsReady) return;
                string aboard = region;
                region = liftAscending ? "G" : "main";
                if (aboard != region) Dip();
                ParkElevator(region);
                world.ShowRegion(region);
                player.SetPosition(liftDeparture);
                ApplyRegionLighting(liftDeparture);
                map?.Tick(liftDeparture);
            }
            finally
            {
                if (player && player.movementControl) player.movementControl.MovementEnabled = liftMovementEnabled;
            }
        }

        private GameObject splinters, frays, gravel;
        private Vector3 shatterOrigin, snapOrigin, rockOrigin;

        private void Fragments(GameObject dust, Vector3 from, string id, string motion, string bone, ref float age, float dt)
        {
            if (age < 0) return;
            var clip = show.Clip(id, motion);
            var rig = clip ? show.Rig(id) : null;
            var node = rig?.Bone(bone);
            if (!dust || !node) { age = -1; return; }
            // 已切到断裂后的实体，碎屑发射点跟交付动画里的碎块走。
            rig.Sample(clip, 0);
            var start = node.position;
            age += dt;
            rig.Sample(clip, age / clip.length);
            dust.transform.position = from + node.position - start;
            if (age >= clip.length) age = -1;
        }

        private void TickFractures(float dt)
        {
            Fragments(splinters, shatterOrigin, "tea_table", "shatter", "table_board_01", ref shatterTime, dt);
            Fragments(frays, snapOrigin, "rope_bridge", "snap", "bridge_plank_20", ref snapTime, dt);
            Fragments(gravel, rockOrigin, "quarry_step", "collapse", "quarry_chunk_02", ref rockTime, dt);
        }

        private void TickPropMotions(float dt)
        {
            // 先让官方交互累加时间，再在 OnUpdate 中推进轿厢。这里仅回收意外中断的交互。
            if (!ReferenceEquals(liftControl, null))
            {
                if (!liftControl || !liftControl.Interacting) ReleaseElevator();
                else if (!CanLift) liftControl.StopInteract();
            }
            if (movingShutter != null)
            {
                shutterAge += dt;
                float t = Mathf.Clamp01(shutterAge / (raising ? 4 : 1));
                float value = show.Travel("shutter", raising ? "raise" : "drop", "shutter_slat_01", t);
                states.Move(movingShutter, raising ? value : 1 - value);
                if (t >= 1)
                {
                    string target = raising ? shutterBase : "drop" + shut;
                    states.Switch("outer.shutter", target, FloodPhase == "peak", Wet, closedDoors);
                    states.EndMotion("outer.shutter", movingShutter);
                    movingShutter = null;
                }
            }
            if (flipStart > 0 && elapsed >= flipStart)
            {
                float t = (elapsed - flipStart) / .6f;
                states.StartMotion("outer.table", "table");
                if (t < 1) states.Move("table", show.Travel("tea_table", "flip", "table_flip", t));
                else { flipStart = 0; TurnTable(); }
            }
            if (domeStart >= 0)
            {
                float t = Mathf.Clamp01((elapsed - domeStart) / 3);
                var dome = states.Mover("dome");
                var rotation = dome.rotation;
                float progress = domeClosing ? 1 - show.Travel("dome", "slit_close", "dome_slit_L", t)
                    : show.Travel("dome", "slit_open", "dome_slit_L", t);
                states.Move("dome_slit", progress);
                var slit = states.Mover("dome_slit");
                slit.SetPositionAndRotation(dome.position + rotation * (slit.position - dome.position),
                    rotation * slit.rotation);
                if (t >= 1) domeStart = -1;
            }
            if (splashTime >= 0)
            {
                splashTime += dt;
                SwayMoon("break_water", Mathf.Min(splashTime, 2.499f));
                if (splashTime >= 2.5f)
                {
                    states.EndMotion("moon_drop", "moon");
                    splashTime = -1;
                }
            }
            if (windingRack)
                windingRack.localRotation = Quaternion.AngleAxis(360 * Reel("rolling_shelf", "crank", "shelf_crank", elapsed), Vector3.forward);
            TickFractures(dt);
        }
    }
}
