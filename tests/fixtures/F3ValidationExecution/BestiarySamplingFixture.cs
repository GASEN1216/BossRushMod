using System;
using System.Collections;
using System.Collections.Generic;

namespace Sampling
{
    // 两个真实采样协程共用可推进的宿主时钟。发刊与官方出怪均由用例输入。
    internal sealed partial class Runner
    {
        internal sealed class CharacterRandomPreset { internal string name = "EnemyPreset_Mushroom", nameKey = "Cname_Mushroom"; }
        internal sealed class BestiaryMember { }
        internal sealed class Health { internal bool IsDead; }
        private enum Weather { Sunny, Cloudy, Rainy, Snow }
        private struct Scene { internal int handle; }
        private static class SceneManager
        {
            internal static int Handle = 14;
            internal static Scene GetActiveScene() { return new Scene { handle = Handle }; }
        }
        private sealed class WeatherManager
        {
            internal static WeatherManager Instance = new WeatherManager();
            internal bool ForceWeather;
            internal Weather ForceWeatherValue = Weather.Snow;
            internal int Changes;
            internal static void SetForceWeather(bool force, Weather value)
            { Instance.Changes++; Instance.ForceWeather = force; Instance.ForceWeatherValue = value; }
        }
        private sealed class TimeOfDayController
        {
            internal static TimeOfDayController Instance = new TimeOfDayController();
            internal Weather Forecast = Weather.Cloudy, CurrentWeather = Weather.Cloudy;
            internal void Update()
            { CurrentWeather = WeatherManager.Instance.ForceWeather ? WeatherManager.Instance.ForceWeatherValue : Forecast; }
        }
        internal sealed class CharacterMainControl
        {
            internal CharacterRandomPreset characterPreset = new CharacterRandomPreset();
            internal Health Health = new Health();
            internal object Member;
            internal T GetComponent<T>() where T : class { return Member as T; }
            internal int GetInstanceID() { return 37; }
        }
        private sealed class AutotestRun
        {
            internal bool Active = true, SnapshotPersisted = true, IncludeBestiarySnapshot = true, StepFailed;
            internal string OfficialMushroomReceipt;
        }
        private sealed class F3AutotestStepRecord
        {
            internal string Id = "sample";
            internal readonly List<string> Notes = new List<string>(), Assertions = new List<string>();
        }
        private sealed class DailyReportData { internal int DayIndex; }
        private static class DailyReportService
        {
            internal static DailyReportData Data;
            internal static double CarrySeconds;
            internal static int RemainingMinutes = 1;
            internal static int GetRemainingPlayMinutes() { return RemainingMinutes; }
        }
        private static class BestiaryData
        {
            private static readonly CharacterRandomPreset Mushroom = new CharacterRandomPreset();
            internal static CharacterRandomPreset OfficialPreset(string name) { return name == Mushroom.name ? Mushroom : null; }
        }
        private sealed class BestiaryTestGuide
        {
            internal static BestiaryTestGuide Find(object host) { return null; }
            internal void SetAutoStep(string id, string title) { }
        }
        private static class L10n { internal static string T(string cn, string en) { return en; } }
        private static class Time { internal static float realtimeSinceStartup; }
        private static Runner _instance;
        private readonly object _host = new object();
        private AutotestRun _autotest = new AutotestRun();
        private bool cancelled;
        private int visits, returns;
        private Action tick;
        private bool ShouldAbort() { return cancelled; }
        private static bool AutotestWriteAllowed(out string gate) { gate = null; return !_instance.cancelled; }
        private void WriteRaw(string line) { }
        private object WaitAutotestReal(float seconds) { return null; }
        private IEnumerator BestiaryEnterMap(F3AutotestStepRecord record, string biome, bool arena) { visits++; yield break; }
        private IEnumerator BestiaryReturnBase(F3AutotestStepRecord record) { returns++; yield break; }
        private string AutotestAssertion(string name, string result, string reason, string metrics)
        { return result + " " + reason + " " + metrics; }
        private void AutotestFail(F3AutotestStepRecord record, string label, string reason, string metrics, bool stop)
        { _autotest.StepFailed = stop; record.Assertions.Add("FAIL " + reason); }
        private void Run(IEnumerator routine, int stopAfter = 1810)
        {
            using (var stack = new BossRush.ValidationCoroutineStack(routine))
            {
                while (stack.MoveNext())
                {
                    Time.realtimeSinceStartup++;
                    TimeOfDayController.Instance.Update();
                    if (tick != null) tick();
                    if (Time.realtimeSinceStartup > stopAfter) throw new Exception("sampling coroutine did not stop");
                }
            }
        }

        internal static void Verify(Action<bool, string> check)
        {
            var runner = _instance = new Runner();
            var record = new F3AutotestStepRecord();
            var npc = new CharacterMainControl { characterPreset = BestiaryData.OfficialPreset("EnemyPreset_Mushroom") };
            npc.Health.IsDead = true;
            ObserveBestiaryOfficialMushroom(npc, 1);
            npc.Health.IsDead = false;
            npc.Member = new BestiaryMember();
            ObserveBestiaryOfficialMushroom(npc, 2);
            npc.Member = null;
            runner._autotest.SnapshotPersisted = false;
            ObserveBestiaryOfficialMushroom(npc, 3);
            check(runner._autotest.OfficialMushroomReceipt == null, "dead, adopted or pre-snapshot residents cannot supply a receipt");
            runner._autotest.SnapshotPersisted = true;
            npc.characterPreset = new CharacterRandomPreset();
            ObserveBestiaryOfficialMushroom(npc, 3);
            check(runner._autotest.OfficialMushroomReceipt == null, "another preset with the same name and key cannot impersonate the official mushroom");
            npc.characterPreset = BestiaryData.OfficialPreset("EnemyPreset_Mushroom");
            runner.tick = () =>
            {
                if (runner.visits == 2 && TimeOfDayController.Instance.CurrentWeather == Weather.Rainy)
                    ObserveBestiaryOfficialMushroom(npc, 4);
            };
            runner.Run(runner.BestiaryOfficialMushroomTrial(record));
            check(runner.visits == 2 && runner.returns == 2 && record.Assertions[0].Contains("scene_index=4,instance=37")
                && record.Assertions[0].Contains("weather_source=controlled_weather,weather=Rainy")
                && record.Notes.Exists(n => n.Contains("before=Cloudy,force=False,value=Snow"))
                && !WeatherManager.Instance.ForceWeather && WeatherManager.Instance.ForceWeatherValue == Weather.Snow
                && TimeOfDayController.Instance.CurrentWeather == Weather.Cloudy,
                "a cloudy Ground Zero visit supplies a real callback in the rainy interval and restores the host weather");
            runner.Run(runner.BestiaryOfficialMushroomTrial(record));
            check(runner.visits == 2, "an existing receipt needs no extra trip");
            runner = _instance = new Runner();
            record = new F3AutotestStepRecord();
            runner.Run(runner.BestiaryOfficialMushroomTrial(record));
            check(runner.visits == 2 && runner.returns == 2 && record.Assertions[0].StartsWith("SKIP not_observed_on_this_run"),
                "a fresh run cannot inherit a previous natural sample");

            VerifyMushroomWeatherExits(npc, check);
            Time.realtimeSinceStartup = 0;
            DailyReportService.Data = new DailyReportData { DayIndex = 84 };
            runner.tick = () => { DailyReportService.CarrySeconds++; if (Time.realtimeSinceStartup == 40) DailyReportService.Data.DayIndex++; };
            runner.Run(runner.BestiaryWaitForPublishedIssue(record, 85));
            check(Time.realtimeSinceStartup == 40 && DailyReportService.Data.DayIndex == 85, "wait for the live issue, including a delay beyond the stall window");
            runner.tick = null;
            runner.Run(runner.BestiaryWaitForPublishedIssue(record, 86));
            check(record.Notes.Exists(s => s.Contains("publication_clock_stalled")) && DailyReportService.Data.DayIndex == 85,
                "a stopped clock never manufactures publication");
            runner.tick = () => runner.cancelled = true;
            runner.Run(runner.BestiaryWaitForPublishedIssue(record, 86));
            check(record.Notes.Exists(s => s.Contains("publication_wait=cancelled")), "cancelling the wait releases the runner");
            runner.cancelled = false;
            Time.realtimeSinceStartup = 0;
            runner.tick = () => DailyReportService.CarrySeconds++;
            runner.Run(runner.BestiaryWaitForPublishedIssue(record, 86));
            check(record.Notes.Exists(s => s.Contains("publication_wait_expired")) && Time.realtimeSinceStartup == 1800,
                "a moving clock without publication stops within the declared wait");

            record = new F3AutotestStepRecord();
            Time.realtimeSinceStartup = 0;
            DailyReportService.RemainingMinutes = 34;
            runner.tick = () => {
                DailyReportService.CarrySeconds++;
                DailyReportService.RemainingMinutes = Math.Max(0, 34 - (int)Time.realtimeSinceStartup / 60);
                if (Time.realtimeSinceStartup == 2040) DailyReportService.Data.DayIndex++;
            };
            runner.Run(runner.BestiaryWaitForPublishedIssue(record, 86), 2050);
            check(DailyReportService.Data.DayIndex == 86 && Time.realtimeSinceStartup == 2040
                && record.Notes.Exists(s => s.Contains("natural_rollover")), "a 34-minute edition waits for actual publication");
            record = new F3AutotestStepRecord();
            Time.realtimeSinceStartup = 0;
            DailyReportService.RemainingMinutes = int.MaxValue;
            runner.tick = () => DailyReportService.CarrySeconds++;
            runner.Run(runner.BestiaryWaitForPublishedIssue(record, 87), 3070);
            check(Time.realtimeSinceStartup == 3000 && record.Notes.Exists(s => s.Contains("publication_wait_expired")),
                "a very slow clock leaves time for returning to base and checking the headline");
            DailyReportService.RemainingMinutes = 1;
        }

        private static void VerifyMushroomWeatherExits(CharacterMainControl npc, Action<bool, string> check)
        {
            var runner = _instance = new Runner();
            var record = new F3AutotestStepRecord();
            var weather = WeatherManager.Instance = new WeatherManager();
            var time = TimeOfDayController.Instance = new TimeOfDayController { CurrentWeather = Weather.Snow, Forecast = Weather.Snow };
            runner.tick = () => ObserveBestiaryOfficialMushroom(npc, 14);
            runner.Run(runner.BestiaryOfficialMushroomTrial(record));
            check(weather.Changes == 0 && record.Assertions[0].Contains("weather_source=natural_weather,weather=Snow")
                && runner.visits == 1 && runner.returns == 1, "natural snow needs no weather change");

            foreach (string exit in new[] { "cancel", "exception", "scene_change", "additive_scene_change", "dispose" })
            {
                runner = _instance = new Runner();
                record = new F3AutotestStepRecord();
                weather = WeatherManager.Instance = new WeatherManager { ForceWeather = true, ForceWeatherValue = Weather.Cloudy };
                time = TimeOfDayController.Instance = new TimeOfDayController();
                bool threw = false;
                try
                {
                    using (var stack = new BossRush.ValidationCoroutineStack(runner.BestiaryOfficialMushroomTrial(record)))
                    {
                        if (!stack.MoveNext()) throw new Exception("weather scope did not start");
                        time.Update();
                        check(time.CurrentWeather == Weather.Rainy, exit + " interrupts an active rain sample");
                        if (exit == "exception") throw new InvalidOperationException("host");
                        if (exit == "cancel") runner.cancelled = true;
                        if (exit == "scene_change")
                        {
                            WeatherManager.Instance = new WeatherManager { ForceWeatherValue = Weather.Sunny };
                            TimeOfDayController.Instance = new TimeOfDayController();
                        }
                        if (exit == "additive_scene_change") SceneManager.Handle++;
                        if (exit != "dispose") while (stack.MoveNext()) Time.realtimeSinceStartup++;
                    }
                }
                catch (InvalidOperationException) { threw = true; }
                check(weather.ForceWeather && weather.ForceWeatherValue == Weather.Cloudy && runner._autotest.OfficialMushroomReceipt == null,
                    exit + " restores the original forced mode and value without manufacturing evidence");
                if (exit == "additive_scene_change") check(record.Assertions.Exists(n => n.Contains("weather_scene_changed")),
                    "switching subscenes with the same manager exits the weather scope");
                if (exit == "scene_change")
                    check(!WeatherManager.Instance.ForceWeather && WeatherManager.Instance.ForceWeatherValue == Weather.Sunny,
                        "a new scene keeps its own manager settings");
                if (exit == "exception") check(threw, "the injected failure propagated");
            }
        }
    }
}
