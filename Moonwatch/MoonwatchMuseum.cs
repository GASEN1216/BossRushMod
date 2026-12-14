using System;
using System.Collections.Generic;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Wire
        {
            internal int Hall;
            internal Transform From;
            internal float Length, Phase;
            internal bool Blink, Visible, Extra, Bright;
            internal GameObject Ray;
        }

        private readonly List<Wire> wires = new List<Wire>(6);
        private string shutterBase;
        private int shut, installed;
        private float reopen, blackout, setWireAt;
        private bool trippedWire, tookTreasure, paidOnce;
        private Vector3 lastVisit;

        private void BindMuseum()
        {
            if (states == null) return;
            shutterBase = states.Current("outer.shutter");
            if (shutterBase == null) return;
            for (int i = 1; i <= 3; i++)
            {
                string id = "shutter_" + i;
                Transform t = states.Mover(id);
                if (!t) continue;
                bool closed = shutterBase == "shutter" + i;
                // 检修状态的半落帘与支架已在 States/outer.shutter 下，完整的活动帘收在上方。
                states.Move(id, 1);
                if (closed) continue;
                int flip = rng.Next(2);
                for (int j = 0; j < 2; j++)
                    StretchWire(i, t.position.z + (j == 0 ? -1.4f : 1.4f), j == flip, false);
            }
        }

        private void StretchWire(int room, float z, bool blink, bool extra)
        {
            float span = room == 1 ? 6.2f : 8;
            var end = new GameObject("MuseumLine").transform;
            end.SetParent(root.transform, false);
            end.position = new Vector3(407 - span / 2, 9.92f, z);
            end.rotation = Quaternion.LookRotation(Vector3.right);
            wires.Add(new Wire { Hall = room, From = end, Length = span, Phase = (float)rng.NextDouble() * 3,
                Blink = blink, Extra = extra });
            if (extra) show?.Loop("jinlaba_infrared", 4, end);
        }

        private void DropShutter(Wire w)
        {
            if (shut != 0 || movingShutter != null || w == null) return;
            StartShutter(w.Hall, false);
            states.Switch("outer.shutter", "drop" + w.Hall, FloodPhase == "peak", Wet, closedDoors);
            shut = w.Hall;
            reopen = elapsed + 30;
            sounds.Play("tripwire", w.From);
            sounds.Play("shutter_down", w.From);
            show?.Cue("jinlaba_infrared", 3, player.transform.position);
            if (!trippedWire) Rally(Role.Museum, player.transform.position, rng.Next(2,4), 40);
            trippedWire = true;
        }

        private void TickMuseum()
        {
            if (shutterBase == null) return;
            Vector3 at = player.transform.position;
            if (shut > 0 && elapsed >= reopen)
            {
                StartShutter(shut, true);
                states.Switch("outer.shutter", shutterBase, FloodPhase == "peak", Wet, closedDoors);
                sounds.Play("shutter_up", states.Mover("shutter_" + shut));
                shut = 0;
            }
            bool inside = region == "main" && Mathf.Abs(at.x - 407) < 46 && Mathf.Abs(at.z + 243) < 59;
            bool bright = elapsed < blackout;
            foreach (var w in wires)
            {
                bool on = inside && (!w.Blink || (elapsed + w.Phase) % 3 < 1.5f);
                if (w.Visible != on || w.Bright != bright)
                {
                    if (w.Ray) show?.Stop("jinlaba_infrared", w.Bright ? 2 : 1, w.From);
                    w.Visible = on;
                    w.Bright = bright;
                    if (on)
                    {
                        w.Ray = show?.Loop("jinlaba_infrared", bright ? 2 : 1, w.From);
                        if (w.Ray) w.Ray.transform.localScale = new Vector3(1, 1, w.Length);
                    }
                }
                if (!on || !w.Ray || Mathf.Abs(at.y - w.From.position.y) > 1.2f || (at - lastVisit).sqrMagnitude > 100) continue;
                var old = lastVisit - w.From.position;
                var feet = at - w.From.position;
                if (MoonwatchFieldRules.Crossed(old.z, feet.z, old.x, feet.x, w.Length) ||
                    Mathf.Abs(feet.z) < .24f && feet.x >= 0 && feet.x <= w.Length) DropShutter(w);
            }
            lastVisit = at;
            if (!inside || installed >= 3 || wires.Count == 0) return;
            Post wirer;
            if (!chiefs.TryGetValue("buxian", out wirer) || !wirer.Alive || !wirer.AI.searchedEnemy) return;
            if (setWireAt == 0)
            {
                setWireAt = elapsed + 3;
                show?.Act(wirer.Actor, "boss_buxianshifu", "set_tripwire", 3);
                sounds.Play("wire_set", wirer.Actor.transform);
            }
            else if (elapsed >= setWireAt)
            {
                Wire guide = wires[(installed * 2) % wires.Count];
                StretchWire(guide.Hall, guide.From.position.z + (installed < 2 ? 6 : -6), false, true);
                installed++;
                setWireAt = 0;
            }
        }
    }
}
