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
        private bool callingFerry;
        private readonly List<string> craneParts = new List<string>();

        private void BindMachinery()
        {
            sounds = new MoonwatchSounds(root.transform);
            if (states == null) return;
            bell = root.transform.Find("Markers/Interact/ferry_bell");
            if (bell && states.HasMotion("ferry") && states.Current("ferry") == "far")
            {
                states.Move("ferry", 0);
                MoonwatchDevices.Bind(root, "Interact/ferry_bell", 0, () => MoonwatchDevices.Bell,
                    () => IsReady && CanStartFerry && !FerryReady && !callingFerry, CallFerry);
            }
            crane = root.transform.Find("Markers/POI/gantry");
            foreach (string id in new[] { "gantry", "bridge", "traveller", "hoist", "hook", "box" })
                if (states.HasMotion(id)) craneParts.Add(id);
            if (crane && craneParts.Count != 0 && states.Current("gantry") != null)
                MoonwatchDevices.Bind(root, "POI/gantry", 5,
                    () => winch.Seconds > 0 ? MoonwatchDevices.Resume : MoonwatchDevices.Crane,
                    () => IsReady && !winch.Landed && !winch.Running && FloodPhase != "peak" && FloodPhase != "warning",
                    winch.Start);
        }

        private static void Noise(Transform from, float radius)
        {
            AIMainBrain.MakeSound(new AISound { pos = from.position, radius = radius, fromTeam = Teams.player,
                soundType = SoundTypes.unknowNoise, fromCharacter = null, fromObject = null });
        }

        private void CallFerry()
        {
            callingFerry = true;
            sounds.Play("ferry_call", bell);
            Noise(bell, 30);
            Status(MoonwatchDevices.Called, false);
        }

        private void WinchSignal(int second)
        {
            sounds.Play("crane_chain", crane);
            sounds.Play("crane_bell", crane);
            if (second == 5) Recall(crane.position, 6);
            Noise(crane, 40);
        }

        private void TickMachinery(float dt)
        {
            if (states == null || dt <= 0) return;
            if (callingFerry && FloodPhase != "peak")
            {
                ferrySeconds += dt;
                states.Move("ferry", ferrySeconds / 15);
                if (ferrySeconds >= 15)
                {
                    states.Switch("ferry", "near", false, Wet, closedDoors);
                    callingFerry = false;
                    FerryReady = true;
                }
            }
            if (!winch.Running) return;
            winch.Advance(dt, (player.transform.position - crane.position).sqrMagnitude <= 100, WinchSignal);
            foreach (string part in craneParts) states.Move(part, winch.Seconds / 40);
            if (winch.Landed)
            {
                states.Switch("gantry", "landed", FloodPhase == "peak", Wet, closedDoors);
                sounds.Play("box_rise", crane);
            }
        }
    }
}
