using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private readonly MoonwatchWinch winch = new MoonwatchWinch();
        private MoonwatchSounds sounds;
        private Transform bell, crane;
        private float ferrySeconds;
        private bool callingFerry, monitored;
        private readonly List<string> craneParts = new List<string>();

        private void BindMachinery()
        {
            sounds = new MoonwatchSounds(root.transform);
            MoonwatchDevices.Bind(root,"Interact/monitor",2,
                () => L10n.T("接通坝区监控屏","Switch on surveillance monitors"),
                () => IsReady && Powered && !monitored && region == "main", SnapshotGuards);
            if (states == null) return;
            bell = root.transform.Find("Markers/Interact/ferry_bell");
            if (bell && states.HasMotion("ferry") && states.Current("ferry") == "far")
            {
                states.Move("ferry", 0);
                MoonwatchDevices.Bind(root, "Interact/ferry_bell", 0, () => MoonwatchDevices.Bell,
                    () => IsReady && CanStartFerry && !FerryReady && !callingFerry, CallFerry);
            }
            crane = root.transform.Find("Markers/POI/gantry");
            foreach (string id in new[] { "gantry_bridge", "gantry_traveller", "gantry_hoist", "gantry_hook", "gantry_box" })
                if (states.HasMotion(id)) craneParts.Add(id);
            if (crane && craneParts.Count != 0 && states.Current("salvage") != null)
                MoonwatchDevices.Bind(root, "POI/gantry", 5,
                    () => winch.Seconds > 0 ? MoonwatchDevices.Resume : MoonwatchDevices.Crane,
                    () => IsReady && !winch.Landed && !winch.Running && lowering <= 0 && region == "main", StartWinch);
        }

        private void StartWinch()
        {
            if (rolling || FloodPhase == "warning")
            {
                Status(L10n.T("水面正乱，绞盘这会儿下不去钩。",
                    "The water's surging — can't steady the hook right now."), false);
                return;
            }
            CancelRepair("gantry");
            winch.Start();
            states.StartMotion("salvage", "gantry_box");
            show?.Loop("crane_box", 1, states.Mover("gantry_box"));
        }

        private void SnapshotGuards()
        {
            if (map == null || monitored || !Powered || !IsReady) return;
            var locations = new List<Vector3>();
            foreach (var post in posts)
            {
                if (post.Region != "main" || post.Dead || post.Role == MoonwatchCombatTuning.Role.TaskForce ||
                    post.March != null && post.March.Id.StartsWith("herd_", StringComparison.Ordinal)) continue;
                if (post.Alive) locations.Add(post.Actor.transform.position);
                else if (!post.Issued) locations.Add(post.Home);
            }
            map.Monitor(locations);
            monitored = true;
        }

        private static void Noise(Transform from, float radius)
        {
            AIMainBrain.MakeSound(new AISound { pos = from.position, radius = radius, fromTeam = Teams.player,
                soundType = SoundTypes.unknowNoise, fromCharacter = null, fromObject = null });
        }

        private void CallFerry()
        {
            states.StartMotion("ferry", "ferry");
            callingFerry = true;
            sounds.Play("ferry_call", bell);
            Noise(bell, 30);
            Status(MoonwatchDevices.Called, false);
        }

        private void WinchSignal(int second)
        {
            sounds.Play("crane_chain", crane);
            sounds.Play("crane_bell", crane);
            if (second == 15 && states.Mover("gantry_box")) show?.Cue("crane_box", 2, states.Mover("gantry_box").position);
            if (second == 15 || second == 30) Recall(crane.position, rng.Next(2, 4), false, second == 15 ? -1 : 1);
            Noise(crane, 40);
        }

        private static readonly string[] gateParts = { "spillway_1", "spillway_2", "spillway_3" };
        private static readonly string[] gateBones = { "spillway_gate_01", "spillway_gate_02", "spillway_gate_03" };
        private float gateAge = -1, lowering, loweringStart;
        private bool gateOpen;
        private Vector3 stoppedHook;
        private float gantryPosition;

        private void AnimateGates(float dt)
        {
            if (gateAge < 0) return;
            gateAge += dt;
            float duration = gateOpen ? 8 : 10;
            for (int i = 0; i < gateParts.Length; ++i)
            {
                float fraction = show.Travel("spillway_gates", gateOpen ? "open" : "close",
                    gateBones[i], Mathf.Clamp01(gateAge / duration));
                states.Move(gateParts[i], gateOpen ? fraction : 1 - fraction);
            }
            if (gateAge >= duration) gateAge = -1;
        }

        private void LowerGantry()
        {
            loweringStart = gantryPosition;
            lowering = loweringStart * 36;
            winch.Lower();
        }

        private void PositionGantry(float progress, bool lifting = false)
        {
            // 吊钩先升，最后随小车横移。不同父子件分别走作者导出的世界姿态。
            // 40 秒的起吊动画在提离水面和横移之间有停顿，沿三段实景姿态分别取样。
            if (lifting)
            {
                float lift = show.Travel("gantry_crane", "box_rise", "gantry_hook", progress);
                float shift = show.Travel("gantry_crane", "box_rise", "gantry_trolley", progress);
                progress = Mathf.Clamp01((lift + shift) * .5f);
            }
            gantryPosition = progress;
            foreach (var part in craneParts)
            {
                states.Move(part, progress);
                if (part == "gantry_hoist" && lifting)
                {
                    var drum = states.Mover(part);
                    drum.rotation *= Quaternion.AngleAxis(360 * Reel("gantry_crane", "winch_loop",
                        "gantry_drum", elapsed), Vector3.right);
                }
            }
        }

        private void TickMachinery(float dt)
        {
            if (states == null || dt <= 0) return;
            AnimateGates(dt);
            if (lowering > 0)
            {
                lowering = Mathf.Max(0, lowering - dt);
                PositionGantry(lowering / 36);
                if (lowering <= 0) states.EndMotion("salvage", "gantry_box");
            }
            TickPropMotions(dt);
            if (!winch.Running && winch.Seconds > 0 && !winch.Landed && lowering <= 0)
            {
                var hook = states.Mover("gantry_hook");
                if (hook)
                {
                    hook.position = stoppedHook + Vector3.right *
                        Oscillation("gantry_crane", "stall_sway", "gantry_hook", elapsed);
                }
            }
            if (callingFerry && FloodPhase != "peak")
            {
                ferrySeconds += dt;
                states.Move("ferry", ferrySeconds / 15);
                if (ferrySeconds >= 15)
                {
                    states.Switch("ferry", "near", false, Wet, closedDoors);
                    states.EndMotion("ferry", "ferry");
                    callingFerry = false;
                    FerryReady = true;
                }
            }
            if (!winch.Running) return;
            winch.Advance(dt, (player.transform.position - crane.position).sqrMagnitude <= 100, WinchSignal);
            PositionGantry(winch.Seconds / 40, true);
            if (!winch.Running)
            {
                stoppedHook = states.Mover("gantry_hook").position;
                show?.Stop("crane_box", 1, states.Mover("gantry_box"));
                if (winch.Seconds <= 0) states.EndMotion("salvage", "gantry_box");
            }
            if (!winch.Running && !winch.Landed && winch.Seconds > 0)
                AskCrew("gantry", crane.position);
            if (winch.Landed)
            {
                sounds.Play("box_land", states.Mover("gantry_box"));
                states.Switch("salvage", "landed", FloodPhase == "peak", Wet, closedDoors);
                states.EndMotion("salvage", "gantry_box");
                show?.Cue("crane_box", 3, crane.position);
                sounds.Play("box_rise", crane);
            }
        }
    }
}
