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
        private bool raising, liftOperated, ascending;
        private float shutterAge, elevatorAge, elevatorDuration, liftDoor;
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

        private void WindElevator(bool on, bool fromPlant, float duration)
        {
            liftOperated = on;
            if (!on) return;
            ascending = fromPlant;
            elevatorDuration = Mathf.Max(2.01f, duration);
            elevatorAge = 0;
        }

        private void TickElevator(float dt)
        {
            if (!liftOperated && elevatorAge == 0) return;
            if (liftOperated) elevatorAge = Mathf.Min(elevatorDuration, elevatorAge + dt);
            else if (elevatorAge >= elevatorDuration - .25f) elevatorAge = elevatorDuration;
            else elevatorAge = Mathf.Max(0, elevatorAge - dt);
            float fraction = Mathf.Clamp01((elevatorAge - 1) / (elevatorDuration - 2));
            float height = ascending ? fraction : 1 - fraction;
            if (height > .99f) liftDoor = 0;
            else if (ascending) liftDoor = 1 - show.Travel("freight_lift", "gate_close", "lift_gate_post_04",
                Mathf.Clamp01(elevatorAge));
            else liftDoor = show.Travel("freight_lift", "gate_open", "lift_gate_post_04",
                Mathf.Clamp01(elevatorAge - elevatorDuration + 1));
            states.Move("lift", height);
            states.Move("lift_gate", liftDoor);
            // 门的两个世界姿态都以 G 层为基准，门的水平行程之外还要补轿厢的高差。
            var gate = states.Mover("lift_gate");
            gate.position += Vector3.up * (states.Mover("lift").position.y - 3.805f);
            if (!liftOperated && elevatorAge >= elevatorDuration) elevatorAge = 0;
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
            TickElevator(dt);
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
