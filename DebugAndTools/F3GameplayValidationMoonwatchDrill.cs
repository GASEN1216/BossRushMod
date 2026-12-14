#if BOSSRUSH_DEV
using System;
using System.IO;
using Saves;
using UnityEngine;
using ItemStatsSystem;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        internal static void MoonwatchPanel(ModBehaviour host, Transform parent, Font font, Action<string,bool> tell)
        {
            Transform row = null;
            for (int i = 0; i < 16; ++i)
            {
                int button = i;
                if ((button & 1) == 0) row = F3DebugUiKit.CreateRow(parent).transform;
                F3DebugUiKit.CreateActionButton(row, font, MoonwatchSession.DevLabel(i),
                    i == 0 || i == 5 ? BossRushHudColors.Warning : BossRushHudColors.SurfaceRaised,
                    () => {
                        try
                        {
                            if (button == 10) { MoonwatchReset.Confirm(host, parent.gameObject, tell); return; }
                            string message;
                            bool ok = MoonwatchAction(host, button, out message);
                            tell(message, !ok);
                        }
                        catch (Exception e) { tell(e.Message, true); }
                    });
            }
        }

        internal static bool MoonwatchAction(ModBehaviour host, int button, out string message)
        {
            EnsureAttached(host);
            message = L10n.T("请先标记专用测试档，等切图与保存结束", "Mark a test save and wait for loading and saving to finish");
            if (!ModBehaviour.DevModeEnabled || !host || !_instance || _instance._running || !IsDedicatedCurrentSlot() ||
                SavesSystem.IsSaving || SceneLoader.IsSceneLoading || !LevelManager.AfterInit || !CharacterMainControl.Main ||
                !CharacterMainControl.Main.Health || CharacterMainControl.Main.Health.IsDead) return false;
            if (button >= 1 && button <= 4)
            {
                if (!CanRunManualProgression(host, out message)) return false;
                message = MoonwatchSession.DevSet(button);
                return true;
            }
            var game = host.GetComponent<MoonwatchSession>();
            message = L10n.T("请进望月川，等地图加载完", "Enter Moonwatch Vale and wait for the map to load");
            if (!game || game.IsClosed || !game.IsReady) return false;
            if (Dialogues.DialogueUI.Active || ZombieModeUIHelper.ModalInputLeaseCount != 0)
            {
                message = L10n.T("请先结束对话或关掉弹窗", "Finish the dialogue or close the popup first");
                return false;
            }
            if (button != 0) return game.DevManual(button, out message);
            return _instance.MoonwatchSuite(game, out message);
        }

        // 同步走完，不让一帧游戏更新插到临时切换和恢复中间。不打开容器，不实际撤离。
        private bool MoonwatchSuite(MoonwatchSession game, out string message)
        {
            var previous = _coverage;
            _running = true;
            try
            {
                _coverage = null;
                _failedIds.Clear();
                _skippedIds.Clear();
                _passed = _failed = _skipped = _warnings = 0;
                _reportWriteFailed = false;
                _runId = "moonwatch_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
                _lastReportPath = _reportPath = Path.Combine(Application.persistentDataPath, "BossRushTestReports",
                    "BossRushValidation_" + _runId + ".log");
                Directory.CreateDirectory(Path.GetDirectoryName(_reportPath));
                WriteRaw("Moonwatch | runId=" + _runId + " | read_only=false | drill=true | save=false");
                RunSyncCase("MW_DRILL_EXITS", game.DevExits);
                RunSyncCase("MW_DRILL_ASSEMBLY", game.DevAssembly);
                RunSyncCase("MW_DRILL_FILM", game.DevFilm);
                RunSyncCase("MW_DRILL_W", game.DevWest);
                RunSyncCase("MW_DRILL_SW", game.DevSouthWest);
                RunSyncCase("MW_DRILL_S", game.DevSouth);
                RunSyncCase("MW_DRILL_SE", game.DevSouthEast);
                RunSyncCase("MW_DRILL_E", game.DevEast);
                RunSyncCase("MW_DRILL_STATES", game.DevStates);
                RunSyncCase("MW_DRILL_PRESSURE", game.DevPressure);
                RunSyncCase("MW_DRILL_TRAFFIC", game.DevTraffic);
                RunSyncCase("MW_DRILL_TIMINGS", game.DevClocks);
                bool ok = _failed == 0 && _skipped == 0 && !_reportWriteFailed;
                _status = "Moonwatch " + (ok ? "PASS" : "INCOMPLETE") + " | pass=" + _passed + " fail=" + _failed;
                WriteRaw("SUMMARY | " + _status);
                message = _status + " " + _reportPath;
                return ok && !_reportWriteFailed;
            }
            finally
            {
                _coverage = previous;
                _running = false;
            }
        }
    }

    internal sealed partial class MoonwatchSession
    {
        // 选项跟着测试槽，一趟消费一次，不改变存档权威状态。
        private static int devSlot = -1, devEvent = -1, devBoss, devFamily = -1;
        private static readonly string[] DevSources =
            { "GroundZero", "Warehouse", "LastShift", "Farm", "Tidegate", "JLab", "TestArea37", "StormZone", "SkyIsland" };
        private bool? devCaptain;
        private string devBiome;

        internal static string DevLabel(int i)
        {
            switch (i)
            {
                case 0: return L10n.T("望月川演练（地图内）", "Moonwatch drill (in map)");
                case 1: return L10n.T("望月川下趟事件", "Next Vale event");
                case 2: return L10n.T("下趟卫队长在场或缺席", "Next captain attendance");
                case 3: return L10n.T("下趟来访群系", "Next visiting biome");
                case 4: return L10n.T("清除望月川测试设置", "Clear Vale test settings");
                case 5: return L10n.T("生成片盒（测试档背包）", "Give film can (test inventory)");
                case 6: return L10n.T("立即送电", "Restore power");
                case 7: return L10n.T("提闸放水", "Open spillway");
                case 8: return L10n.T("选下一组现场状态", "Next state group");
                case 9: return L10n.T("本组切换到下一状态", "Cycle selected state");
                case 10: return L10n.T("清空本图进度（专用测试档）", "Reset Vale progress (test save)");
                case 11: return L10n.T("选下一个头目", "Select next boss");
                case 12: return L10n.T("到头目附近并刷出", "Visit and spawn boss");
                case 13: return L10n.T("传送到下一个区", "Travel to next district");
                case 14: return L10n.T("启动门机", "Start gantry");
                default: return L10n.T("剪缆放月亮", "Release prop moon");
            }
        }

        internal static string DevSet(int i)
        {
            if (devSlot != SavesSystem.CurrentSlot || i == 4)
            {
                devEvent = devFamily = -1;
                devBoss = 0;
                devSlot = SavesSystem.CurrentSlot;
            }
            switch (i)
            {
                case 1: devEvent = (devEvent + 1) % 4; return ((MoonwatchEvent)devEvent).ToString();
                case 2: devBoss = devBoss == 1 ? 2 : 1; return devBoss == 1 ? L10n.T("在场", "Present") : L10n.T("缺席", "Absent");
                case 3: devFamily = (devFamily + 1) % DevSources.Length; return DevSources[devFamily];
                default: return L10n.T("测试设置已清除", "Test settings cleared");
            }
        }

        private void TakeDevOptions()
        {
            if (devSlot != SavesSystem.CurrentSlot || !F3GameplayValidationRunner.IsDedicatedCurrentSlot()) return;
            if (devEvent >= 0) Event = (MoonwatchEvent)devEvent;
            if (devBoss != 0) devCaptain = devBoss == 1;
            if (devFamily >= 0) devBiome = DevSources[devFamily];
            DevSet(4);
        }

        private int devGroup = -1, devZone, devSelected;
        private bool DevTravel(int i, bool spawn, out string message)
        {
            var identity = MoonwatchCombatTuning.Bosses[i];
            Post post = posts.Find(p => p.Id == identity.Marker);
            message = L10n.T("请先回到目标所在的地图", "Return to the target's map first");
            if (post == null || post.Region != region) return false;
            message = L10n.T("请等移动或角色生成结束再试", "Wait for travel or spawning to finish and try again");
            if (riding || hoistBlock || post.Busy || spawning > 0) return false;
            message = L10n.T("这趟头目已经离场", "This boss has already left the raid");
            if (spawn && (post.Dead || post.Issued && !post.Alive)) return false;
            // 切区以原岗位为准。头目被击倒或追离原区后，仍能验收当地场景，不额外刷人。
            bool follow = spawn && post.Alive;
            Vector3 center = follow ? post.Actor.transform.position : post.Home;
            string layer = post.Region == "main" ? (follow ? post.Surface : "main") : post.Region;
            message = L10n.T("目标附近没有安全落点", "No safe landing nearby");
            for (int j = 0; j < 16; j++)
            {
                var offset = Quaternion.Euler(0, j * 137.5f, 0) * Vector3.forward * (4 + j % 4);
                Vector3 target;
                if (!TryLanding(layer, center + offset, out target)) continue;
                if (Physics.CheckCapsule(target + Vector3.up * .4f, target + Vector3.up * 1.2f, .3f,
                    1 << MoonwatchWorld.WallLayer, QueryTriggerInteraction.Ignore)) continue;
                player.SetPosition(target);
                if (region == "main") surface = layer;
                if (spawn && !post.Issued) CreateGuard(post);
                message = identity.Name;
                return true;
            }
            return false;
        }

        internal bool DevManual(int button, out string message)
        {
            message = L10n.T("当前状态下不可用", "Unavailable in the current state");
            if (button == 11)
            {
                devSelected = (devSelected + 1) % MoonwatchCombatTuning.Bosses.Length;
                message = MoonwatchCombatTuning.Bosses[devSelected].Name;
                return true;
            }
            if (button == 12) return DevTravel(devSelected, true, out message);
            if (button == 13)
            {
                int next = devZone % 5 + 1;
                if (!DevTravel(next, false, out message)) return false;
                devZone = next;
                return true;
            }
            if (button == 14)
            {
                if (!crane || craneParts.Count != 5 || region != "main" || rolling || winch.Landed ||
                    FloodPhase == "warning") return false;
                StartWinch();
            }
            else if (button == 15)
            {
                if (!moon || MoonLanded || rolling || winch.Running || region != "main" ||
                    FloodPhase == "warning") return false;
                CutMoon();
            }
            else if (button == 5)
            {
                var item = ItemAssetsCollection.InstantiateSync(BossRushItemIds.MoonwatchSealedFilmCanister);
                if (!item) return false;
                ItemUtilities.SendToPlayer(item);
            }
            else if (button == 6) PowerOn();
            else if (button == 7)
            {
                if (!Powered || FloodPhase != "base" || winch.Running || rolling) return false;
                StartFlood(true);
            }
            else if ((button == 8 || button == 9) && states != null)
            {
                var list = new System.Collections.Generic.List<MoonwatchStateTable.Group>(navigation.States.Groups.Values);
                if (button == 8 || devGroup < 0) devGroup = (devGroup + 1) % list.Count;
                var group = list[devGroup];
                if (button == 9)
                {
                    string next = group.Choices[(group.Choices.IndexOf(group.Find(states.Current(group.Id))) + 1) % group.Choices.Count].Id;
                    DevSwitch(group.Id, next);
                }
                message = group.Id + " / " + states.Current(group.Id);
                return true;
            }
            else return false;
            message = DevLabel(button);
            return true;
        }

        internal bool DevExits(out string metrics, out string reason)
        {
            bool before = Powered;
            bool elevator;
            try { Powered = true; elevator = CanLift; }
            finally { Powered = before; }
            bool paired = elevator && Powered == before && extraction.Available("east_tunnel") && extraction.Available("bus") == Bus &&
                extraction.Available("cement_gate") == Truck && extraction.Available("lift") == (Region == "G" && CanLift);
            foreach (string origin in new[] { "W1","W2","W3","S1","S2","E1","E2","E3" })
            {
                int mask = (MoonwatchExitRules.Paired(origin, "station_back") ? 1 : 0) |
                    (MoonwatchExitRules.Paired(origin, "south_mouth") ? 2 : 0) | (MoonwatchExitRules.Paired(origin, "forest_road") ? 4 : 0);
                paired &= mask == (origin[0] == 'W' ? 3 : origin == "S1" ? 1 : 4);
            }
            return MoonwatchDrillJudges.Exits(world.Exits.Count,
                root.transform.Find("Markers/StartPoints/PlayerSpawn").childCount, paired, out metrics, out reason);
        }

        internal bool DevAssembly(out string metrics, out string reason)
        {
            metrics = "event=" + Event + " unit=" + InspectionUnit + " captain=" + captainPresent + " links=" + navigation.Hops.Count;
            bool valid = (captain != null) == captainPresent && visitorMap != null && visitorMap.UsesHaunts &&
                navigation.Hops.Count > 0 && world != null && extraction != null && map != null;
            foreach (int id in new[] {1138,1147,1482,1511,1366})
            {
                var item = ItemAssetsCollection.GetPrefab(id);
                metrics += " Q" + id + "=" + (item ? item.Quality : -1);
                valid &= item && item.TypeID == id;
            }
            reason = valid ? "" : "assembly";
            return valid;
        }

        internal bool DevFilm(out string metrics, out string reason)
        {
            int found = 0;
            foreach (var box in cabinets)
                if (box.Shot > 0 && box.Shot <= 4 && box.Marker && box.Required > 0) found |= 1 << (box.Shot - 1);
            metrics = "cameras=" + found + " clues=" + clues.Count;
            bool ok = found == 15 && clues.Count == 4 &&
                ItemAssetsCollection.GetPrefab(BossRushItemIds.MoonwatchSealedFilmCanister) &&
                ItemAssetsCollection.GetPrefab(BossRushItemIds.MoonwatchMasterNegativeReel);
            reason = ok ? "" : "film_binding";
            return ok;
        }

        private bool DevZone(string a, string b, string c, MoonwatchCombatTuning.Role role, bool bound,
            out string metrics, out string reason)
        {
            return MoonwatchDrillJudges.Zone((chiefs.ContainsKey(a) ? 1 : 0) + (chiefs.ContainsKey(b) ? 1 : 0) +
                (chiefs.ContainsKey(c) ? 1 : 0), posts.FindAll(p => p.Role == role).Count, bound, out metrics, out reason);
        }
        internal bool DevWest(out string m, out string r)
        { return DevZone("baitouweng","genjiao","baopo",MoonwatchCombatTuning.Role.Ash, valve, out m, out r); }
        internal bool DevSouthWest(out string m, out string r)
        { return DevZone("taosuo","jugong","shaozi",MoonwatchCombatTuning.Role.Poacher, penSwitch && Array.TrueForAll(pens, p => p != null), out m, out r); }
        internal bool DevSouth(out string m, out string r)
        { return DevZone("zuodihu","feimao","chaofeng",MoonwatchCombatTuning.Role.Warden, arch, out m, out r); }
        internal bool DevSouthEast(out string m, out string r)
        { return DevZone("jinlaba","buxian","dabasiji",MoonwatchCombatTuning.Role.Museum, modelGate, out m, out r); }
        internal bool DevEast(out string m, out string r)
        { return DevZone("wangshu","tashao","xinhao",MoonwatchCombatTuning.Role.Observatory, beamControl, out m, out r); }

        private void DevSwitch(string group, string next)
        {
            bool peak = group == "flood" ? next == "peak" : FloodPhase == "peak";
            bool wet = group == "outer.culvert" ? next == "culvert_wet" : Wet;
            var doors = new System.Collections.Generic.HashSet<string>(closedDoors);
            if (group == "armory") { if (next == "closed") doors.Add(group); else doors.Remove(group); }
            states.Switch(group, next, peak, wet, doors);
            if (group == "maint") InspectionUnit = next;
            if (group == "flood") FloodPhase = next;
            if (group == "outer.bus") Bus = next == "bus_on";
            if (group == "outer.truck") Truck = next == "truck_on";
            if (group == "outer.culvert") Wet = wet;
            if (group == "armory") { closedDoors.Clear(); closedDoors.UnionWith(doors); }
        }

        // 只验水位组合与 A* 回放，不触发撤离、实际演出、物资或值班簿。
        internal bool DevPressure(out string metrics, out string reason)
        {
            string phase = FloodPhase, seep = states?.Current("seep"), flood = states?.Current("flood");
            int main = 0, peak = 0, dry = 0, high = 0, back = 0, cave = 0;
            int before = navigation.Count("main"), below = navigation.Count("tunnel");
            try
            {
                for (int i = 0; i < 3; ++i)
                {
                    bool crest = i == 1;
                    if (states != null)
                        states.SwitchTogether("flood", crest ? "peak" : "base", "seep", crest ? "high" : "dry",
                            crest, Wet, closedDoors);
                    else navigation.Apply(false, crest, Wet, closedDoors);
                    int a = navigation.Count("main"), b = navigation.Count("tunnel");
                    if (i == 0) { main = a; dry = b; }
                    else if (i == 1) { peak = a; high = b; }
                    else { back = a; cave = b; }
                }
            }
            finally
            {
                if (states != null) states.SwitchTogether("flood", flood, "seep", seep, phase == "peak", Wet, closedDoors);
                else navigation.Apply(false, phase == "peak", Wet, closedDoors);
            }
            bool ok = MoonwatchDrillJudges.Pressure(main, peak, dry, high, back, cave, out metrics, out reason);
            if (navigation.Count("main") != before || navigation.Count("tunnel") != below ||
                states?.Current("flood") != flood || states?.Current("seep") != seep)
            { reason = "restore_water"; return false; }
            return ok;
        }

        internal bool DevTraffic(out string metrics, out string reason)
        {
            int requests = 0, planned = 0, found = 0;
            var cursor = new MoonwatchWaypoint();
            Action<int> ask = i => requests++;
            cursor.Tick(0, 4, 1, 0, ask);
            cursor.Tick(.1f, 3, 1, 0, ask);
            cursor.Tick(1.5f, 3, 1, 0, ask);
            bool throttle = requests == 2 && cursor.Index == 0 && cursor.Tick(2, .9f, 1, 0, ask) && cursor.Index == 1;
            string missing = "";
            foreach (var pair in routes)
                for (int i = 0; i < pair.Value.Points.Length; i++)
                {
                    planned++;
                    try { RoutePoint(pair.Value.Points[i]); found++; }
                    catch (InvalidOperationException) { if (missing.Length == 0) missing = pair.Key + "/" + i; }
                }
            bool ok = MoonwatchDrillJudges.Routes(routes.Count, planned, found, throttle, out metrics, out reason);
            metrics += " firstMissing=" + missing;
            return ok;
        }

        internal bool DevClocks(out string metrics, out string reason)
        {
            var counts = new int[4];
            for (int i = 0; i < 100; ++i) counts[(int)MoonwatchRules.Roll(false, i)]++;
            var hoist = new MoonwatchWinch();
            int bells = 0;
            Action<int> alarm = second => { if (second == 5 * (bells + 1)) bells++; };
            hoist.Start();
            hoist.Advance(17, true, alarm);
            hoist.Advance(2, false, alarm);
            bool paused = !hoist.Running && hoist.Seconds == 17;
            hoist.Start();
            hoist.Advance(23, true, alarm);
            var tank = new MoonwatchReservoir();
            tank.Stream(6, true);
            tank.Stream(3, false);
            bool empty = tank.Remaining == 0;
            tank.Stream(1, false);
            return MoonwatchDrillJudges.Clocks(counts[0], counts[1], counts[2], counts[3], bells, paused,
                hoist.Landed, empty && tank.Remaining > 0, out metrics, out reason);
        }

        internal bool DevStates(out string metrics, out string reason)
        {
            metrics = "";
            reason = "missing_states";
            if (states == null) return false;
            int tested = 0;
            foreach (var group in navigation.States.Groups.Values)
            {
                var before = states.Current(group.Id);
                string phase = FloodPhase;
                try
                {
                    foreach (var option in group.Choices)
                    {
                        DevSwitch(group.Id, option.Id);
                        if (states.Current(group.Id) != option.Id || !root.transform.Find(option.Path).gameObject.activeSelf)
                        { reason = option.Path; return false; }
                        tested++;
                    }
                }
                finally
                {
                    DevSwitch(group.Id, before);
                    FloodPhase = phase;
                }
                if (states.Current(group.Id) != before) { reason = group.Id; return false; }
            }
            metrics = "groups=" + navigation.States.Groups.Count + " tested=" + tested;
            reason = tested > 0 ? "" : "empty_state_table";
            return tested > 0;
        }
    }
}
#endif
