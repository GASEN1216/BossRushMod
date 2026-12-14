using System;
using System.Collections.Generic;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private Transform valve, modelGate, beamControl, coach;
        private float ashUntil, modelUntil, departure, sweepStart, nextSignal = 45;
        private bool ashSpent, modelSpent, aimingLow, dazzled, stationWarned, coachStopped;
        private float towerBlind;
        private GameObject beacon;
        private readonly HashSet<Post> blinded = new HashSet<Post>();
        private readonly MoonwatchGear.Adjustment quietWalk = new MoonwatchGear.Adjustment();
        private readonly MoonwatchGear.Adjustment quietRun = new MoonwatchGear.Adjustment();

        private static bool NightShift()
        {
            double hours = SkyIslandLighting.ClockHours();
            return hours >= 19 || hours < 5;
        }

        private void BindValleyDevices()
        {
            valve = root.transform.Find("Markers/Interact/fanghui");
            modelGate = root.transform.Find("Markers/Interact/shapan");
            beamControl = root.transform.Find("Markers/Interact/jiguang");
            if (valve) MoonwatchDevices.Bind(valve, 4, () => L10n.T("放灰", "Dump Ash"),
                () => IsReady && region == "main" && !ashSpent, DumpAsh);
            if (modelGate && states != null && states.HasMotion("model_gate"))
                MoonwatchDevices.Bind(modelGate, 3, () => L10n.T("沙盘放水", "Release Water on the Scale Model"),
                    () => IsReady && region == "main" && !modelSpent, StartTour);
            if (beamControl && states != null && states.HasMotion("dome"))
                MoonwatchDevices.Bind(beamControl, 3, () => L10n.T("拨激光", "Redirect the Laser"),
                    () => IsReady && region == "main" && NightShift() && !aimingLow, RedirectLaser);
            coach = root.transform.Find("Markers/Spawn/boss/dabasiji");
            if (Bus && coach && states != null && states.HasMotion("bus"))
                MoonwatchDevices.Bind(coach, 2, () => L10n.T("把司机拽下车", "Pull the Driver Out"),
                    () => IsReady && Bus && region == "main" && !coachStopped && chiefs["dabasiji"].Alive,
                    StopCoach);
            BindMuseum();
            WatchScenery();
        }

        private void ValleyNoise(Vector3 at)
        {
            foreach (var p in posts)
                if (p.Napping && p.Alive && (p.Actor.transform.position - at).sqrMagnitude <= 625) Rouse(p);
            if ((at - new Vector3(350, 14, 44)).sqrMagnitude <= 400) AlertGate();
            if (!coach || !Bus || coachStopped || firstJourney || departure > 0 ||
                states == null || !states.HasMotion("bus") || chiefs["dabasiji"].Dead ||
                (coach.position - at).sqrMagnitude > 1600) return;
            departure = elapsed + 60;
            sounds.Play("coach_start", coach);
            sounds.Play("coach_horn", coach);
            sounds.Play("coach_idle_loop", coach, true);
            show?.Cue("coach_start", 1, coach.position);
            show?.Loop("coach_start", 2, coach);
        }

        private void StopCoach()
        {
            departure = 0;
            coachStopped = true;
            sounds.Stop("coach_idle_loop");
            show?.Stop("coach_start", 2, coach);
        }

        private void DriveAway()
        {
            if (departure <= 0) return;
            Post driver = chiefs["dabasiji"];
            if (driver.Dead && Bus) { StopCoach(); return; }
            if (elapsed < departure) return;
            if (Bus)
            {
                states.StartMotion("outer.bus", "bus");
                Bus = false;
                sounds.Play("coach_leave", coach);
                map?.Invalidate();
                if (driver.Alive)
                {
                    driver.Unbind();
                    driver.Dead = true;
                    driver.Actor.gameObject.SetActive(false);
                    Destroy(driver.Actor.gameObject);
                }
            }
            float t = (elapsed - departure) / 4;
            states.Move("bus", t);
            if (t < 1) return;
            states.Switch("outer.bus", "bus_off", FloodPhase == "peak", Wet, closedDoors);
            states.EndMotion("outer.bus", "bus");
            StopCoach();
        }

        private void DumpAsh()
        {
            if (ashSpent) return;
            ashSpent = true;
            ashUntil = elapsed + 60;
            sounds.Play("silo_valve", valve);
            sounds.Play("ash_fall", valve);
            sounds.Play("ash_wind_loop", valve, true);
            show?.Cue("silo_ash", 1, valve.position);
            SpreadAsh();
            SkyIslandImpactFx.Shake(valve.position, SkyIslandImpactFx.BossShake);
            Noise(valve, 95);
            Rally(Role.Ash, valve.position, 3, 45);
        }

        private void StartTour()
        {
            if (modelSpent) return;
            modelSpent = true;
            modelUntil = elapsed + 40;
            sounds.Play("model_intro", modelGate);
            sounds.Play("model_gate", modelGate);
            sounds.Play("model_tour", modelGate);
            sounds.Play("model_water_loop", modelGate, true);
            Transform gate = states.Mover("model_gate");
            show?.Cue("sandbox_release", 1, gate.position);
            show?.Loop("sandbox_release", 2, gate);
            Noise(modelGate, 70);
            Rally(Role.Museum, modelGate.position, 10, 40);
        }

        private void TickTour()
        {
            if (modelUntil <= 0) return;
            float age = elapsed - modelUntil + 40;
            if (age <= 4.5f) states.Move("model_gate", age / 4);
            if (age < 40) return;
            modelUntil = 0;
            sounds.Stop("model_water_loop");
            show?.Stop("sandbox_release", 2, states.Mover("model_gate"));
            quietWalk.Remove();
            quietRun.Remove();
        }

        private void RedirectLaser()
        {
            if (aimingLow || !NightShift()) return;
            aimingLow = true;
            sweepStart = elapsed + 1.5f;
            sounds.Play("dome", beamControl);
            show?.Stop("moon_laser", 1, beamControl);
            show?.Cue("moon_laser", 2, beamControl.position);
            beacon = null;
            Rally(Role.Observatory, beamControl.position, 6, 40);
        }

        private void AlertGate()
        {
            if (stationWarned) return;
            stationWarned = true;
            var gate = root.transform.Find("Markers/Spawn/guard/field-142");
            if (!gate) return;
            sounds.Play("station_alarm", gate);
            Rally(Role.Observatory, gate.position, rng.Next(3,5), 40);
        }

        private void TickStation()
        {
            if (!beamControl) return;
            bool inside = region == "main" && MoonwatchMap.InStation(player.transform.position);
            if (inside && flareUntil > elapsed && (player.transform.position - flareAt).sqrMagnitude <= 100)
                foreach (var p in posts)
                    if (p.Role == Role.Observatory && p.Alive && !p.Sleeping && p.AI && Sees(p, player.transform.position))
                        p.AI.SetNoticedToTarget(player.mainDamageReceiver);
            Post signal;
            if (inside && chiefs.TryGetValue("xinhao", out signal) && !signal.Dead && elapsed >= nextSignal)
            {
                nextSignal = elapsed + 45;
                if (signal.Alive) show?.Act(signal.Actor, "boss_xinhaoyuan", "radio_report");
                sounds.Play("station_radio", root.transform.Find("Markers/Spawn/boss/xinhao"));
                Status(L10n.T("【测月站广播】雷达截获移动目标，各卫队立即合围！",
                    "[Lunar Survey Station PA] Moving target on radar — all squads, close in!"), false);
                Rally(Role.Observatory, player.transform.position, 3, 20);
            }
            Post watch;
            if (chiefs.TryGetValue("tashao", out watch) && watch.Alive && watch.AI && elapsed >= towerBlind &&
                region == "main" && MoonwatchFieldRules.GateRoad(player.transform.position.x, player.transform.position.z) &&
                watch.AI.searchedEnemy == player.mainDamageReceiver)
                AlertGate();
            if (states == null || !states.HasMotion("dome")) return;
            Post director;
            if (domeOpen && chiefs.TryGetValue("wangshu", out director) && director.Dead)
            {
                domeClosing = true;
                domeStart = elapsed;
                domeOpen = false;
                nextTurn = 0;
            }
            if (!aimingLow)
            {
                if (!NightShift())
                {
                    if (beacon) { show?.Stop("moon_laser", 1, beamControl); beacon = null; }
                    return;
                }
                if (!beacon)
                {
                    beacon = show?.Loop("moon_laser", 1, beamControl);
                    if (beacon && moon) beacon.transform.rotation = Quaternion.LookRotation(moon.position - beamControl.position);
                }
                return;
            }
            if (elapsed < sweepStart || dazzled) return;
            if (!beacon)
            {
                beacon = show?.Loop("moon_laser", 3, beamControl);
                sounds.Play("laser", beamControl);
            }
            float t = Mathf.Clamp01((elapsed - sweepStart) / 6);
            Vector3 target = Vector3.Lerp(beamControl.position, new Vector3(350,14,44), t);
            if (beacon) beacon.transform.position = target;
            foreach (var p in posts)
            {
                if (!p.Alive || p.Sleeping || p.Region != "main" || (p.Actor.transform.position - target).sqrMagnitude > 16 ||
                    !blinded.Add(p)) continue;
                MoonwatchRuntimeModule.Gear?.Tools.Hold(p.Actor, 3, true);
                show?.Cue("moon_laser", 4, p.Actor.transform.position, 3);
            }
            if (t < 1) return;
            dazzled = true;
            if (watch != null && watch.Alive)
            {
                towerBlind = elapsed + 20;
                watch.AI.searchedEnemy = null;
                MoonwatchRuntimeModule.Gear?.Tools.Hold(watch.Actor, 20, true);
                sounds.Play("laser_flash", watch.Actor.transform);
            }
            SkyIslandImpactFx.Shake(target, .25f);
        }

        private float valleyCheck;
        private void TickValley()
        {
            if (elapsed < valleyCheck) return;
            valleyCheck = elapsed + .2f;
            TickDistrictSound();
            DriveAway();
            TickStation();
            TickTour();
            bool mute = modelUntil > elapsed && region == "main" && (player.transform.position - modelGate.position).sqrMagnitude < 12544;
            mute |= broadcastUntil > elapsed && region == "air_raid" || mixing && AtMixer(player.transform.position);
            quietWalk.Apply(player.CharacterItem, "WalkSoundRange", -1, mute);
            quietRun.Apply(player.CharacterItem, "RunSoundRange", -1, mute);
            if (ashUntil > 0 && elapsed >= ashUntil)
            {
                ashUntil = 0;
                sounds.Stop("ash_wind_loop");
                sounds.Play("ash_settle", valve);
                SettleAsh();
                show?.Cue("silo_ash", 3, valve.position);
                tracks.Clear();
            }
            TickTracks();
            TickMuseum();
            TickChiefs();
        }

        private void EndValley()
        {
            quietWalk.Remove();
            quietRun.Remove();
            ClearDistrict();
            if (beacon) Destroy(beacon);
            chiefs.Clear();
        }
    }
}
