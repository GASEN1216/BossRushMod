using System;
using System.Globalization;
using System.Linq;
using BossRush;
using UnityEngine;
using S = Saves.SavesSystem;
using State = BossRush.MyriadPersistence;

internal static class Program
{
    private const string Key = "BossRush_Myriad_Story_v1";
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception(why);
    }

    private static void Main()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        Check(State.StorageKey == Key, "wrong key");
        Barrier();
        Assembly();
        Journey();
        Notes();
        InkBook();
        Departures();
        Isolation();
        Pending();
        Reward();
        Plans();
        Branches();
        HomeVisits();
        MissedSlotNotice();
        Check(S.SubscriberCount == 0, "leaked subscriptions");
        Console.WriteLine("PASS MyriadPersistence memory-only");
    }

    private static void MissedSlotNotice()
    {
        bool wasBase = LevelManager.Instance.IsBaseLevel;
        try
        {
            StaleAction(711, true, p => p.SetReducedMotion(true), d => d.ReducedMotion, "map preference");
            StaleAction(713, true, p => p.MarkPaper(1), d => d.PaperMet == 1, "paper encounter");
            StaleAction(715, false, p => p.Writable && p.SetSurprise(true, false), d => d.Banished, "press seam");
            StaleAction(717, false, p => p.MarkAllHeard(), d => d.AllHeard, "curtain call");
        }
        finally { LevelManager.Instance.IsBaseLevel = wasBase; }
        Console.WriteLine("DRIFT PASS stale raid and home actions refused, fresh actions accepted");
    }

    private static void InkBook()
    {
        bool wasBase = LevelManager.Instance.IsBaseLevel;
        try
        {
            S.Switch(751);
            S.Cache[Key] = "{\"schema\":1,\"visits\":2,\"lights\":127,\"book\":3}";
            LevelManager.Instance.IsBaseLevel = false;
            using (var p = new State())
            {
                var d = p.Load();
                Check(d.Book == 3 && d.Ink == 0 && !d.InkQuestions && !d.CanAskRooms, "ink old save defaults");
                int eye = MyriadInkIndex.Bit("eye",'日'), screen = MyriadInkIndex.Bit("shadow",'日');
                int hall = MyriadInkIndex.Bit("loom",'日'), tenant = MyriadInkIndex.Bit("tenant",'尸');
                Check(eye == 4 && screen == 1 << 17 && hall == 1 << 24 && tenant == 1 << 28 &&
                    MyriadInkIndex.Bit("loom",'目') == 0, "ink stable same-letter identities");
                Check(p.Enter(MyriadPattern.Plain) && !p.Stage(ink: 1 << 30) && p.Stage(ink: eye | tenant) &&
                    p.RecordDeath(null) && p.Load().Ink == 0, "lost rubbings survived death");
                int five = eye | screen | hall | tenant | MyriadInkIndex.Bit("flame",'火') |
                    MyriadInkIndex.Bit("flame",'灭') | MyriadInkIndex.ReturnPage;
                Check(p.Enter(MyriadPattern.Rush) && p.Stage(ink: five) && p.Stage(ink: eye) &&
                    p.PinSignpost() && p.Load().Ink == 0 && p.Extract(), "ink staged before extraction");
                d = p.Load();
                Check(d.Ink == five && d.InkGroups == 5 && !d.CanAskRooms, "extra pages counted as new groups");
                Check(p.Enter(MyriadPattern.Reverse) && p.Stage(ink: MyriadInkIndex.Bit("bird",'乌')) &&
                    p.Extract() && p.Load().InkGroups == 6 && !p.Load().CanAskRooms, "seven windows unlocked questions");
                Check(p.Enter(MyriadPattern.Silent) && p.Stage(lights:128) && p.Extract() && p.Load().CanAskRooms &&
                    !p.SetInkQuestions(true), "ink switch outside base");
                LevelManager.Instance.IsBaseLevel = true;
                Check(!p.Load().InkQuestions && p.SetInkQuestions(true), "ink mode did not require opt-in");
                S.Collect();
                d = State.Decode((string)S.Cache[Key]);
                Check(d.InkQuestions && d.InkGroups == 6 && (d.Ink & five) == five && d.Book == 3, "ink round trip");
                Check(p.SetInkQuestions(false) && p.Load().Ink == d.Ink && !p.Load().InkQuestions, "ink erase lost pages");
                LevelManager.Instance.IsBaseLevel = false;
                Check(p.Enter(MyriadPattern.Rush) && p.Stage(ink: MyriadInkIndex.All), "ink switch setup");
                S.Switch(752);
                Check(p.Enter(MyriadPattern.Rush) && p.Extract() && p.Load().Ink == 0, "ink crossed slots");
            }
        }
        finally { LevelManager.Instance.IsBaseLevel = wasBase; }
    }

    private static void StaleAction(int slot, bool inRaid, Func<State,bool> act, Func<MyriadStoryData,bool> applied, string name)
    {
        // 两槽都满足剧情条件。漏发切档通知后，第一位读取者正好是上一槽尚未结束的回调。
        const string story = "{\"schema\":1,\"visits\":8,\"clues\":15,\"rested\":true,\"ending\":1,\"endingMask\":7,\"postRestVisits\":2}";
        S.Switch(slot);
        S.Cache[Key] = story;
        LevelManager.Instance.IsBaseLevel = !inRaid;
        int changed = 0;
        using (var p = new State(() => changed++))
        {
            Check(p.Load().HuangAtBase && (!inRaid || p.Enter(MyriadPattern.Plain)), name + " source setup");
            S.Switch(slot + 1, false);
            S.Cache[Key] = story;
            int writes = S.Writes, saves = S.Saves;
            Check(!act(p) && changed == 1, name + " crossed a missed slot notice");
            p.Tick();
            S.Collect();
            Check(!applied(p.Load()) && (string)S.Cache[Key] == story && writes == S.Writes && saves == S.Saves &&
                !S.Written.ContainsKey(slot + 1), name + " queued a stale write");
            Check((!inRaid || p.Enter(MyriadPattern.Rush)) && act(p), name + " fresh action rejected");
            S.Collect();
            Check(applied(State.Decode((string)S.Cache[Key])), name + " fresh action missing");
            S.Switch(slot);
            Check(!applied(p.Load()), name + " leaked back to source");
        }
    }

    private static bool ReturnHome(State p)
    {
        if (!p.Extract()) return false;
        var visit = p.PendingHomeVisit;
        p.Leaving();
        bool previous = LevelManager.Instance.IsBaseLevel;
        LevelManager.Instance.IsBaseLevel = true;
        try { p.ConfirmHome(visit); }
        finally { LevelManager.Instance.IsBaseLevel = previous; }
        return true;
    }

    private static void HomeVisits()
    {
        const string signed = "{\"schema\":1,\"visits\":3,\"clues\":15,\"rested\":true}";
        S.Switch(181);
        S.Cache[Key] = signed;
        LevelManager.Instance.IsBaseLevel = false;
        State.HomeVisit interrupted;
        using (var p = new State())
        {
            Check(p.Enter(MyriadPattern.Plain) && p.Extract(2, 8), "depart after A");
            interrupted = p.PendingHomeVisit;
            // 官方 NotifyEvacuated 先采集并写盘，之后的基地加载可能一次都没能完成。
            S.Collect();
            S.SaveFile(true);
            var saved = State.Decode((string)S.Written[181][Key]);
            Check(interrupted != null && saved.PostRestVisits == 0 && saved.HomePrints == 1 &&
                (saved.Lights & 2) != 0 && saved.Book == 8, "evacuation saved a visit before arrival");
            p.Leaving();
            p.ConfirmHome(interrupted);
            LevelManager.Instance.IsBaseLevel = true;
            Time.Next();
            p.Tick();
            Check(p.Load().PostRestVisits == 0, "unrelated base tick redeemed an interrupted visit");
        }
        Check(State.Decode((string)S.Written[181][Key]).PostRestVisits == 0, "shutdown counted an interrupted visit");
        using (var p = new State())
        {
            LevelManager.Instance.IsBaseLevel = false;
            Check(p.Load().PostRestVisits == 0 && p.Enter(MyriadPattern.Rush) && p.Extract(), "retry after interruption");
            var visit = p.PendingHomeVisit;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                p.Leaving();
                S.Collect();
                S.SaveFile(true);
            }
            LevelManager.Instance.IsBaseLevel = true;
            p.ConfirmHome(interrupted);
            Check(p.Load().PostRestVisits == 0, "late completion stole another trip");
            Time.Next();
            S.FaultDisk = true;
            p.ConfirmHome(visit);
            p.ConfirmHome(visit);
            S.FaultDisk = false;
            Check(p.Load().PostRestVisits == 1 && State.Decode((string)S.Written[181][Key]).PostRestVisits == 0,
                "arrival retry counted twice or lost the pending write");
            Time.Next();
            p.Tick();
            Check(State.Decode((string)S.Written[181][Key]).PostRestVisits == 1 && !p.Load().HuangAtBase,
                "arrival failed to persist after disk recovery");

            LevelManager.Instance.IsBaseLevel = false;
            Check(p.Enter(MyriadPattern.Silent) && p.Extract(), "second home visit");
            visit = p.PendingHomeVisit;
            S.CorruptNextWrite = true;
            S.Collect();
            Check(!p.Writable, "readback failure not observed");
            LevelManager.Instance.IsBaseLevel = true;
            p.ConfirmHome(visit);
            Time.Next();
            p.Tick();
            p.ConfirmHome(visit);
            Check(State.Decode((string)S.Written[181][Key]).PostRestVisits == 2 && p.Load().HuangAtBase,
                "repaired save lost arrival or duplicated Huang visit");

            foreach (bool notify in new[] { true, false })
            {
                LevelManager.Instance.IsBaseLevel = false;
                Check(p.Enter(MyriadPattern.Plain) && p.Extract(), "departure before slot change");
                visit = p.PendingHomeVisit;
                S.Switch(notify ? 182 : 183, notify);
                S.Cache[Key] = signed;
                LevelManager.Instance.IsBaseLevel = true;
                p.ConfirmHome(visit);
                Time.Next();
                p.Tick();
                Check(p.Load().PostRestVisits == 0 && !S.Written.ContainsKey(S.CurrentSlot), "arrival crossed slots");
            }
        }
        Console.WriteLine("HOME PASS pre-load save, interruption, retry, duplicate, disk and cache recovery, slot isolation");
    }

    private static void Branches()
    {
        // B 和 C 也可以是第一次结局。解锁与撤离点灯分开，重选不抹掉点亮的窗。
        foreach (bool throughSeam in new[] { true, false })
        {
            S.Switch(throughSeam ? 175 : 176);
            using (var first = new State())
            {
                const int Window = 1 << 21;
                Check(first.Enter(MyriadPattern.Plain) && first.Stage(3) && first.Extract() &&
                    first.Enter(MyriadPattern.Plain) && first.Stage(12,7) && first.TakeChalk() && first.Extract() &&
                    first.Enter(MyriadPattern.Rush), "bring clues before first ending");
                Check(throughSeam ? first.Pledge(true) && first.WinWhole() :
                    first.RecordLoopHit() && first.RecordLoopHit() && first.RecordLoopHit() && first.Carve() && first.TakeOver(),
                    "first alternative ending");
                Check((first.Load().Lights & Window) == 0 && first.RecordDeath(null) &&
                    (first.Load().Lights & Window) == 0 && first.Rebranch() && first.Enter(MyriadPattern.Plain) &&
                    first.Extract() && (first.Load().Lights & Window) != 0 && !first.Load().Rested, "ending window after retry");
                Check(first.Enter(MyriadPattern.Plain) && (throughSeam ?
                    first.RecordLoopHit() && first.RecordLoopHit() && first.RecordLoopHit() && first.Carve() && first.TakeOver()
                    : first.Pledge(false) && first.WinWhole()) && first.Extract() && first.Load().HuangAtBase,
                    "other ending first");
                Check(first.Rebranch() && first.Enter(MyriadPattern.Plain) && first.HangPlaque() && ReturnHome(first) &&
                    first.Load().EndingMask == 7 && first.Load().PostRestVisits == 0 && !first.Load().HuangAtBase,
                    "A last, no early curtain call");
                if (throughSeam) Check(first.MarkAllHeard() && !first.Load().HuangAtBase, "stage stole home visit");
                Check(first.Enter(MyriadPattern.Plain) && ReturnHome(first) && !first.Load().HuangAtBase &&
                    first.Load().PostRestVisits == 1 && first.Enter(MyriadPattern.Plain) && ReturnHome(first) &&
                    first.Load().PostRestVisits == 2 && first.Load().HuangAtBase && first.Load().AllHeard == throughSeam &&
                    first.Load().EndingMask == 7 && first.Rebranch(), "A last, delayed Huang");
            }
        }
        S.Switch(171);
        using (var p = new State())
        {
            var preview = p.Load().ForVisit();
            Check(preview.Visits == 1 && !preview.Arrived && p.Load().Visits == 0, "preview changed save");
            Check(p.Enter(MyriadPattern.Plain) && !p.Load().SecondChapter && p.Stage(clues:3) &&
                p.RecordDeath(null) && !p.Load().ForVisit().SecondChapter, "lost clues unlocked second act");
            Check(p.Enter(MyriadPattern.Plain) && p.Stage(clues:3) && !p.Load().SecondChapter && p.Extract(), "early chapter");
            Check(p.Load().ForVisit().SecondChapter && p.Enter(MyriadPattern.Plain) && p.Stage(12,7) &&
                !p.HangPlaque() && p.TakeChalk() && !p.Pledge(true) && p.RecordDeath(null) && !p.Load().Chalk, "lost papers");
            Check(p.Enter(MyriadPattern.Reverse) && p.Stage(12,7) && p.TakeChalk() && p.Extract(), "bring chalk home");
            Check(p.Enter(MyriadPattern.Plain) && p.HangPlaque() && p.ShownEndings(p.Load()) == 0 && !p.Rebranch(), "A early note");
            p.RevealEnding(1);
            Check(p.ShownEndings(p.Load()) == 1 && p.SetSurprise(true,false) && !p.Load().AskedSurprise &&
                ReturnHome(p) && p.Load().PostRestVisits == 0, "A initial stage");
            Check(p.Enter(MyriadPattern.Plain) && p.RecordLoopHit() && p.RecordDeath(null) &&
                p.Load().PostRestVisits == 0, "death counted");
            Check(p.Enter(MyriadPattern.Plain) && p.RecordLoopHit() && ReturnHome(p) && !p.Extract() &&
                p.Load().PostRestVisits == 1, "duplicate return");
            Check(p.Enter(MyriadPattern.Plain) && ReturnHome(p) && p.Load().PostRestVisits == 2 &&
                p.Rebranch() && !p.Rebranch() && p.Load().PostRestVisits == 0 && !p.Load().Haunted, "rebranch A");
            Check(p.Load().Banished && p.Load().SignedBefore && !p.Load().AskedSurprise &&
                p.SetSurprise(false) && !p.Load().Banished && !p.Load().AskedSurprise && p.SetSurprise(true),
                "rebranch reset opt-out or consumed reveal");
            Check(p.Enter(MyriadPattern.Rush) && !p.Carve() && !p.TakeOver() && p.Pledge(false) &&
                !p.HangPlaque() && !p.Pledge(true) && p.RecordDeath(null), "B pledge");
            Check(p.Enter(MyriadPattern.Rush) && p.Load().Mercy && p.WinWhole() && !p.WinWhole() &&
                p.Extract() && p.Load().Banished && p.MarkMirrorSeen() && !p.MarkMirrorSeen() && !p.MarkAllHeard(), "B retry");
            Check(p.Rebranch() && p.Enter(MyriadPattern.Silent) && p.RecordLoopHit() && p.Carve() &&
                !p.Pledge(false) && p.RecordDeath(null), "C initial");
            Check(p.Enter(MyriadPattern.Silent) && p.Load().Carved && p.TakeOver() && !p.RecordLoopHit() &&
                p.Extract() && p.MarkAllHeard() && !p.MarkAllHeard(), "C retry");
            Check(p.Rebranch() && p.Enter(MyriadPattern.Rush) && p.Pledge(true) && p.WinWhole() &&
                p.Extract() && !p.Load().Haunted && p.Load().LandlordPass && p.Load().SignedBefore && p.Load().Ending == 2 &&
                p.Load().EndingMask == 7 && p.SetReducedMotion(true), "replay after all three");
            S.Switch(172);
            Check(!p.Load().ReducedMotion && !p.Load().LandlordPass, "slot leak");
            S.Switch(173);
            S.Cache[Key] = "{\"schema\":1,\"visits\":3,\"clues\":15,\"rested\":true}";
            Check(p.Load().Ending == 1 && p.Load().EndingMask == 1 && p.Load().PostRestVisits == 0 &&
                p.ShownEndings(p.Load()) == 1 && !p.Load().HuangAtBase && p.Load().Haunted, "old A lost");
            S.Switch(177);
            S.Cache[Key] = "{\"schema\":1,\"visits\":7,\"clues\":15,\"rested\":true,\"banished\":true,\"askedSurprise\":true}";
            Check(p.Load().Banished && p.Load().AskedSurprise && !p.Load().HuangAtBase && p.Load().PostRestVisits == 0 &&
                p.ShownEndings(p.Load()) == 1 && p.Enter(MyriadPattern.Plain) && ReturnHome(p) && !p.Load().HuangAtBase &&
                p.Load().Banished && p.Load().AskedSurprise && p.Load().PostRestVisits == 1, "legacy A opt-out");
            S.Switch(175);
            S.Cache[Key] = "{\"schema\":1,\"visits\":3,\"clues\":15,\"rested\":true,\"ending\":1,\"endingMask\":1}";
            Check(p.Load().PostRestVisits == 0, "fresh A skipped its two quiet trips");
            S.Switch(174);
            S.Cache[Key] = "{\"schema\":1,\"visits\":2147483647,\"clues\":15,\"rested\":true,\"postRestVisits\":2147483647,\"fakeLoopHits\":2147483647}";
            Check(p.Enter(MyriadPattern.Plain) && p.RecordLoopHit() && ReturnHome(p) &&
                p.Load().PostRestVisits == int.MaxValue && p.Load().FakeLoopHits == int.MaxValue, "counters wrapped");
            S.Switch(178);
            S.Cache[Key] = "{\"schema\":1,\"visits\":3,\"clues\":3}";
            Check(p.Load().PaperMet == 0 && !p.MarkPaper(0) && !p.MarkPaper(3) && p.MarkPaper(1) && !p.MarkPaper(1) &&
                p.MarkPaper(2) && !p.MarkPaper(1) && p.Load().PaperMet == 2 &&
                State.Decode(State.Encode(p.Load())).PaperMet == 2, "paper double steps");
            foreach (string field in new[] { "\"postRestVisits\":1", "\"fakeLoopHits\":-1", "\"paperMet\":3", "\"paperMet\":-1", "\"endingMask\":8",
                "\"ending\":2", "\"mercy\":false,\"mercy\":false", "\"allHeard\":true", "\"reducedMotion\":1" })
                Check(State.Decode("{\"schema\":1," + field + "}") == null, "accepted invalid story " + field);
        }
    }

    private static void Assembly()
    {
        S.Switch(108);
        using (var p = new State())
        {
            int before = S.Writes;
            bool threw = false;
            try
            {
                p.Enter(MyriadPattern.Rush, () =>
                {
                    Check(p.Stage(lights: 1 << 22, book: 4), "installation can stage lights");
                    Check(!p.PinSignpost() && !p.Extract() && !p.Enter(MyriadPattern.Plain), "assembly is not an active raid");
                    var old = p.Load();
                    Check(!old.Arrived && old.Visits == 0 && old.LastBeat == null, "record written before rides");
                    throw new InvalidOperationException("missing sunveil");
                });
            }
            catch (InvalidOperationException ex) when (ex.Message == "missing sunveil") { threw = true; }
            S.Collect();
            Check(threw && S.Writes == before && !S.Cache.ContainsKey(Key) && !p.Load().Arrived &&
                !p.Stage(lights: 1) && !p.Extract(), "failed installation consumed first visit");
            Check(!p.Enter(MyriadPattern.Rush, () => S.Switch(109, false)), "slot drift accepted");
            Check(!p.Load().Arrived && !S.Cache.ContainsKey(Key), "wrote wrong slot");
            S.Switch(108);
            Check(!p.Enter(MyriadPattern.Plain, () => p.Leaving()), "cancelled entry accepted");
            Check(p.Enter(MyriadPattern.Reverse, () => Check(p.Stage(lights: 64), "initial pair")) &&
                p.Extract(), "retry after missing bundle");
            var now = p.Load();
            Check(now.Arrived && now.Visits == 1 && now.LastBeat == MyriadPattern.Reverse &&
                  now.Lights == 64 && now.Book == 0, "initial pair lost or failed lights leaked");
            S.Collect();
            Check(S.Cache.ContainsKey(Key), "successful visit absent from save collection");
            Check(!p.Enter(MyriadPattern.Silent, () => S.Switch(109)), "second entry ignored notified slot change");
            S.Switch(108);
            var saved = p.Load();
            Check(saved.Arrived && saved.Visits == 1 && saved.LastBeat == MyriadPattern.Reverse &&
                  saved.Lights == 64, "failed return changed story or beat");
        }
        Console.WriteLine("ASSEMBLY PASS failed install, reentry, cancellation, slot drift, retry, pair lights and first visit");
    }

    private static void Notes()
    {
        S.Switch(92);
        using (var p = new State())
        {
            Check(p.Enter(MyriadPattern.Plain) && !p.Stage(heard:-1) && !p.Stage(masters:32), "notes bounds");
            Check(p.Stage(heard:7, masters:15, book:127) && p.RecordDeath(null), "lost pages");
            Check(p.Load().Heard == 0 && p.Load().Masters == 0, "lost notes leaked");
            Check(p.Enter(MyriadPattern.Rush) && p.Stage(heard:7, masters:15, book:127) && p.Extract(), "first notes");
            Check(p.Load().Heard == 7 && p.Load().Lights == 0, "early lights");
            Check(p.Enter(MyriadPattern.Reverse) && p.Stage(heard:56, masters:16, book:16256) && p.Extract(), "more notes");
            Check(p.Load().Heard == 63 && p.Load().Masters == 31 && p.Load().Lights == ((1 << 19) | (1 << 23)), "cross-raid lights");
            S.Switch(93);
            Check(p.Load().Heard == 0 && p.Load().Masters == 0 && p.Load().Lights == 0, "notes crossed slots");
        }
    }

    private static void Barrier()
    {
        using (var p = new State())
        {
            p.Tick();
            Check(S.Reads == 0 && S.Writes == 0, "dormant IO");
            Check(p.Writable && p.Load().Visits == 0 && !p.Load().LastBeat.HasValue, "empty slot");
            S.Switch(2);
            S.Cache[Key] = "{\"schema\":1,\"visits\":3,\"pity\":[4,2]}";
            var old = p.Load();
            Check(p.Writable && old.Arrived && old.Visits == 3 && old.Deaths == 0 && !old.Banished && !old.AskedSurprise && !old.Haunted && old.HomePrints == 0 && old.Pity.Length == 12 && old.Pity[1] == 2 &&
                old.Pity[11] == 0 && old.Services == 0 && old.Lights == 0, "early v1");
            old.Pity[0] = 0;
            Check(p.Load().Pity[0] == 4, "mutable snapshot");
            int count = 0;
            foreach (string bad in new[]{
                "", "{", "null", "[]", "{}", "{\"schema\":0}", "{\"schema\":2,\"visits\":2}",
                "{\"schema\":1,\"schema\":1}", "{\"schema\":1,\"unrecognized\":1}",
                "{\"schema\":1,\"arrived\":false,\"visits\":10}", "{\"schema\":1,\"visits\":-1}",
                "{\"schema\":1,\"visits\":2147483648}", "{\"schema\":1,\"visits\":1.5}",
                "{\"schema\":1,\"signpost\":1}", "{\"schema\":1,\"clues\":16}", "{\"schema\":1,\"hidden\":8}",
                "{\"schema\":1,\"rested\":true}", "{\"schema\":1,\"banished\":true}", "{\"schema\":1,\"askedSurprise\":true}",
                "{\"schema\":1,\"visits\":2,\"deaths\":3}", "{\"schema\":1,\"visits\":2,\"deaths\":-1}", "{\"schema\":1,\"visits\":1,\"deaths\":true}",
                "{\"schema\":1,\"visits\":1,\"clues\":15,\"rested\":true,\"banished\":1}", "{\"schema\":1,\"visits\":1,\"clues\":15,\"rested\":true,\"askedSurprise\":1}",
                "{\"schema\":1,\"seams\":-1}", "{\"schema\":1,\"lights\":16777216}",
                "{\"schema\":1,\"book\":16384}", "{\"schema\":1,\"bookPaid\":1}", "{\"schema\":1,\"services\":1024}",
                "{\"schema\":1,\"heard\":64}", "{\"schema\":1,\"masters\":32}",
                "{\"schema\":1,\"ink\":-1}", "{\"schema\":1,\"ink\":1073741824}",
                "{\"schema\":1,\"inkQuestions\":1}", "{\"schema\":1,\"inkQuestions\":true}",
                "{\"schema\":1,\"plans\":-1}", "{\"schema\":1,\"plans\":32}", "{\"schema\":1,\"plans\":true}",
                "{\"schema\":1,\"visits\":15,\"homePrints\":13}", "{\"schema\":1,\"homePrints\":1}",
                "{\"schema\":1,\"visits\":1,\"homePrints\":-1}", "{\"schema\":1,\"homePrints\":true}",
                "{\"schema\":1,\"pity\":[1,2,8]}", "{\"schema\":1,\"pity\":[true]}", "{\"schema\":1,\"pity\":[0,0,0,0,0,0,0,0,0,0,0,0,0]}",
                "{\"schema\":1,\"lastBeat\":4}", "{\"schema\":1,\"lastBeat\":-2}",
                "{\"schema\":1,\"corpse\":{}}", "{\"schema\":1,\"corpse\":{\"deck\":3,\"room\":16,\"x\":0,\"y\":0,\"z\":0}}",
                "{\"schema\":1,\"corpse\":{\"deck\":1,\"room\":7,\"x\":1e100,\"y\":0,\"z\":0}}"
            })
            {
                S.Switch(3);
                S.Cache[Key] = bad;
                Check(!p.Enter(MyriadPattern.Plain) && !p.Writable && !p.Load().Arrived && p.Load().Visits == 0, "bad barrier " + bad);
                S.Collect();
                Check((string)S.Cache[Key] == bad && S.Writes == 0, "overwrote unreadable save");
                count++;
            }
            S.Switch(4);
            S.Cache[Key] = "{\"schema\":1}";
            S.FaultRead = true;
            Check(!p.Writable, "read failure");
            S.FaultRead = false;
            S.Switch(5);
            S.FaultClassify = true;
            Check(!p.Writable, "classification failure");
            S.FaultClassify = false;
            S.Switch(6);
            S.Cache[Key] = "{\"schema\":1,\"visits\":2147483647}";
            Check(p.Enter(MyriadPattern.Rush) && p.Load().Visits == int.MaxValue, "visit overflow");
            S.Delete();
            Check(p.Writable && !p.Load().Arrived, "deleted");
            Console.WriteLine($"BARRIER PASS empty, early schema 1, {count} malformed / foreign / invalid, 2 IO failures, saturation");
        }
    }

    private static void Journey()
    {
        S.Switch(10);
        using (var p = new State())
        {
            Check(!p.Stage(1) && !p.Extract() && !p.PinSignpost(), "pre-ready");
            Check(p.Enter(MyriadPattern.Plain) && !p.Enter(MyriadPattern.Rush), "duplicate entry");
            Check(p.Load().LastBeat == MyriadPattern.Plain && p.Load().Visits == 1, "arrival");
            Check(!p.Stage(16) && !p.Stage(0,8) && !p.Stage(0,0,-1) && !p.Stage(0,0,0,16384), "stage bounds");
            Check(p.Stage(15,7,16777215,16383) && !p.HangPlaque(), "same-run clue shortcut");
            Check(p.PinSignpost() && p.JoinSeam(3) && !p.JoinSeam(4) && p.SetService(9,true), "immediate");
            for (int i = 0; i < 10; i++) Check(p.RecordDrop(1,false), "miss");
            Check(p.RecordDrop(12,false) && !p.RecordDrop(13,false), "pity limits");
            S.Collect();
            var inRaid = State.Decode((string)S.Cache[Key]);
            Check(inRaid.Seams == 8 && inRaid.Clues == 0 && inRaid.Hidden == 0 && inRaid.Lights == 0 && inRaid.Book == 0, "unextracted leaked");
            Check(p.RecordDeath(new MyriadCorpse(1,47,3.125f,-.75f,1)) && !p.Extract(), "dead stamped");
            S.Collect();
            string raw = (string)S.Cache[Key];
            Console.WriteLine("DEATH " + raw);
            Check(State.Decode(raw).Corpse.Value.X == 3.125f && State.Decode(raw).Corpse.Value.Room == 47, "anchor");
            Check(S.Cache.Count == 1 && !raw.Contains("quest") && !raw.Contains("board"), "unrelated keys");
            Check(S.Saves == 0, "disk outside base");
        }
        Check(S.Written[10].ContainsKey(Key), "destroy flush");
        using (var p = new State())
        {
            var data = p.Load();
            Check(data.Signpost && data.Services == 512 && data.Pity[0] == 7 && data.Pity[11] == 1 &&
                data.Book == 0 && data.Corpse.Value.Deck == 1, "reload");
            Check(p.Enter(MyriadPattern.Rush) && p.Recovered() && p.RecordDrop(1,true), "recovered");
            Check(p.Stage(3,2,255,31) && p.Stage(12,5,0,1) && p.Extract() && !p.Extract(), "extract once");
            Check(!p.SetSurprise(true), "surprise before rested");
            Check(p.Enter(MyriadPattern.Reverse) && p.HangPlaque() && !p.HangPlaque(), "hang");
            Check(p.Load().Haunted && !p.Load().Banished && !p.Load().AskedSurprise, "haunted after hang");
            Check(p.SetSurprise(true, false) && p.Load().Banished && !p.Load().AskedSurprise && !p.Load().Haunted, "silent suppress surprise");
            Check(p.SetSurprise(true) && p.Load().Banished && p.Load().AskedSurprise && !p.Load().Haunted, "banish surprise");
            Check(p.SetSurprise(false) && !p.Load().Banished && p.Load().AskedSurprise && p.Load().Haunted, "reopen surprise");
            Check(p.Stage(lights:16777215,book:16383) && p.Extract(), "all stars");
            data = p.Load();
            Check(data.Visits == 3 && data.Deaths == 1 && data.HomePrints == 2 && data.Clues == 15 && data.Hidden == 7 && data.LightCount == 24 &&
                data.Stamps == 14 && data.Payable == 3 && data.Rested && data.Haunted && !data.Corpse.HasValue && data.Pity[0] == 0, "roundtrip");
            Check(p.Enter(MyriadPattern.Silent) && p.RecordDeath(new MyriadCorpse(1,1,float.NaN,0,0)) &&
                !p.Load().Corpse.HasValue, "unsafe anchor fallback");
            S.Collect();
            string raw = (string)S.Cache[Key];
            Check(State.Encode(State.Decode(raw)) == raw, "non-canonical roundtrip");
            Console.WriteLine("EXTRACT " + raw);
        }
        Console.WriteLine("JOURNEY PASS death, recovery, visited x4, 4 clues, 3 hidden, 24 windows, 14 stamps, 12 counters");
    }

    private static void Departures()
    {
        S.Switch(60);
        LevelManager.Instance.IsBaseLevel = false;
        using (var p = new State())
        {
            Check(p.Enter(MyriadPattern.Plain) && p.Stage(lights: 64, book: 4), "enter");
            Check(!p.Extract(3, 128) && !p.Extract(64, 128) && !p.Extract(1, 16384), "invalid departure");
            // 模拟校验上一笔写入失败，出口 A 没提交。恢复后仍可从另一个出口走。
            S.CorruptNextWrite = true;
            S.Collect();
            Check(!p.Writable && !p.Extract(8, 128), "exit accepted during write barrier");
            Time.Next();
            p.Tick();
            Check(p.Writable && p.Extract(32, 256) && !p.Extract(8, 128), "exit switch");
            S.Collect();
            var data = State.Decode((string)S.Cache[Key]);
            Check(data.HomePrints == 1 && data.Lights == (64|32) && data.Book == (4|256), "rejected exit mixed with committed one");
            for (int i = 0; i < 5; i++)
                Check(p.Enter(MyriadPattern.Silent) && p.Extract(1 << i, i == 3 ? 128 : 0), "complete route " + i);
            Check(p.Load().Lights == 127 && p.Load().Book == (4|128|256) && p.Load().HomePrints == 6, "six routes");
            Check(p.Enter(MyriadPattern.Plain), "cancelled trip");
            p.Leaving();
            Check(p.Load().HomePrints == 6 && !p.Extract(), "cancel added a print");
            for (int i = 0; i < 8; i++)
                Check(p.Enter(MyriadPattern.Rush) && p.Extract(), "return " + i);
            S.Collect();
            Check(State.Decode((string)S.Cache[Key]).HomePrints == 12, "door print limit");
            S.Switch(61);
            Check(p.Load().HomePrints == 0, "prints crossed saves");
            Console.WriteLine("DOOR PASS success, duplicate, barrier, cancellation, 14 returns, limit 12, slot switch");
        }
        Console.WriteLine("DEPARTURES PASS six routes, failed previous write, retry different exit, no duplicate stamp");
    }

    private static void Isolation()
    {
        int changed = 0;
        S.Switch(20);
        var p = new State(() => changed++);
        Check(p.Enter(MyriadPattern.Silent) && p.Stage(1,2,4,8), "initial run");
        S.Switch(21);
        Check(!p.Extract() && !p.Load().Arrived && changed == 1, "slot change");
        Check(p.Enter(MyriadPattern.Plain) && p.Stage(1), "fresh run");
        S.Switch(22,false);
        Check(!p.Extract() && !p.Load().Arrived && changed == 2, "lost callback");
        S.Collect();
        Check(!S.Cache.ContainsKey(Key), "pending drift");
        Check(p.Enter(MyriadPattern.Rush) && p.Stage(4) && p.Extract(), "accepted");
        S.Collect();
        Check(State.Decode((string)S.Cache[Key]).Clues == 4, "accepted cache");
        S.Switch(23,false);
        LevelManager.Instance.IsBaseLevel = true;
        int saves = S.Saves;
        Time.Next();
        p.Tick();
        Check(!S.Cache.ContainsKey(Key) && S.Saves == saves && changed == 3, "old physical debt");
        S.Switch(22);
        Check(p.Load().Clues == 4 && p.Load().LastBeat == MyriadPattern.Rush, "lost original");
        S.Delete();
        Check(!p.Load().Arrived && !p.Extract(), "same-slot delete");
        p.Dispose();
        p.Dispose();
        Check(!p.Writable && !p.Enter(MyriadPattern.Plain) && S.SubscriberCount == 0, "post-dispose");
        Console.WriteLine("ISOLATION PASS notified, lost callback, pending, physical debt, deletion and shutdown");
    }

    private static void Pending()
    {
        S.Switch(30);
        LevelManager.Instance.IsBaseLevel = false;
        using (var p = new State())
        {
            Check(p.Enter(MyriadPattern.Plain) && p.PinSignpost(), "pending");
            int saves = S.Saves;
            for (int n = 0; n < 750; n++) { Time.Next(); p.Tick(); }
            Check(S.Saves == saves && !S.Cache.ContainsKey(Key), "raid flush");
            LevelManager.Instance.IsBaseLevel = true;
            S.Saving(true);
            p.Tick();
            Check(!S.Cache.ContainsKey(Key), "saved while busy");
            S.Saving(false);
            S.FaultDisk = true;
            Time.Next();
            p.Tick();
            Check(!S.IsSaving && S.Saves == saves && S.Cache.ContainsKey(Key), "stuck saving latch");
            S.FaultDisk = false;
            Time.Next();
            p.Tick();
            Check(S.Saves == saves + 1 && State.Decode((string)S.Written[30][Key]).Signpost, "retry lost");
            string prior = (string)S.Cache[Key];
            S.CorruptNextWrite = true;
            Check(p.JoinSeam(0) && !p.Writable && (string)S.Cache[Key] == prior, "bad readback rollback");
            Time.Next();
            p.Tick();
            Check(p.Writable && S.SubscriberCount == 3 && State.Decode((string)S.Written[30][Key]).Seams == 1, "failed repair");
        }
        Console.WriteLine("PENDING PASS outside base x750, save busy, file failure, throttle, cache rollback, retry");
    }

    private static void Plans()
    {
        S.Switch(50);
        LevelManager.Instance.IsBaseLevel = true;
        S.Cache[Key] = "{\"schema\":1,\"services\":7}";
        using (var p = new State())
        {
            Check(!p.IsPlanRecorded(0) && !p.TryRecordPlan(-1) && !p.TryRecordPlan(5), "bounds and legacy plans");
            Check(p.TryRecordPlan(4) && !p.TryRecordPlan(4) && p.IsPlanRecorded(4) && !p.IsPlanRecorded(0), "independent bits");
            S.Switch(51, false);
            Check(!p.IsPlanRecorded(4) && p.TryRecordPlan(0) && p.Load().Plans == 1, "silent slot switch");
            S.Switch(50);
            Check(!p.IsPlanRecorded(0) && p.IsPlanRecorded(4), "slot 50 changed");
            var original = (string)S.Cache[Key];
            S.Cache["MainCharacterHealth"] = 13f;
            S.Saving(true);
            Check(!p.TryRecordPlan(1), "concurrent save");
            S.Saving(false);
            OfficialQuestItems.FailCollection = true;
            Check(!p.TryRecordPlan(1) && (string)S.Cache[Key] == original &&
                  (float)S.Cache["MainCharacterHealth"] == 13f, "plan asset collection failed");
            OfficialQuestItems.FailCollection = false;
            S.CorruptNextWrite = true;
            Check(!p.TryRecordPlan(1) && !p.IsPlanRecorded(1) && (string)S.Cache[Key] == original &&
                  (float)S.Cache["MainCharacterHealth"] == 13f, "plan readback corrupt");
            Time.Next();
            p.Tick();
            Check(p.Writable && p.Load().Plans == 16, "ghost plan after retry");
            for (int i = 0; i < 4; i++) Check(p.TryRecordPlan(i), "record " + i);
            Check(p.Load().Plans == 31 && p.Load().Services == 7 && p.Load().Visits == 0, "plans trampled story");
        }
        Check(State.Decode((string)S.Written[50][Key]).Plans == 31, "plan storage");
        using (var p = new State())
        {
            Check(p.IsPlanRecorded(4) && p.IsPlanRecorded(1), "reload");
            S.Delete();
            Check(!p.IsPlanRecorded(4) && !p.IsPlanRecorded(1), "delete");
        }
        Console.WriteLine("PLANS PASS all five, bounds, duplicate, switch, busy, failed assets, bad cache, retry, reload, delete");
    }

    private static void Reward()
    {
        S.Switch(40);
        LevelManager.Instance.IsBaseLevel = false;
        using (var p = new State())
        {
            Check(p.Enter(MyriadPattern.Reverse) && p.Stage(book:31) && !p.PublishBookReward(1) && p.Extract(), "unstamped reward");
            S.Collect();
            var original = (string)S.Cache[Key];
            S.Cache["MainCharacterHealth"] = 41f;
            OfficialQuestItems.FailCollection = true;
            Check(!p.PublishBookReward(1) && p.Load().BookPaid == 0 && !S.Cache.ContainsKey("PlayerStorage_Buffer") &&
                !S.Cache.ContainsKey("Item/MainCharacterItemData") && (float)S.Cache["MainCharacterHealth"] == 41 && (string)S.Cache[Key] == original, "partial transaction");
            OfficialQuestItems.FailCollection = false;
            S.CorruptNextWrite = true;
            Check(!p.PublishBookReward(1) && p.Load().BookPaid == 0 && (string)S.Cache[Key] == original &&
                !S.Cache.ContainsKey("PlayerStorage_Buffer") && !S.Cache.ContainsKey("Item/MainCharacterItemData"), "paid despite failure");
            Time.Next();
            p.Tick();
            Check(p.Writable && !p.PublishBookReward(2) && p.PublishBookReward(1) && !p.PublishBookReward(1), "tier sequence");
            Check(State.Decode((string)S.Cache[Key]).BookPaid == 1 && (float)S.Cache["MainCharacterHealth"] == 41 &&
                !S.Cache.ContainsKey("Item/MainCharacterItemData") && S.Cache.ContainsKey("PlayerStorage_Buffer"), "inbox only");
            Check(!p.PublishBookReward(2), "early tier 2");
            Check(p.Enter(MyriadPattern.Silent) && p.Stage(book:1023) && p.Extract() && p.PublishBookReward(2), "tier 2");
            Check(p.Enter(MyriadPattern.Plain) && p.Stage(book:16383) && p.Extract() && p.PublishBookReward(3), "tier 3");
            Check(!p.PublishBookReward(4), "tier 4");
        }
        Check(State.Decode((string)S.Written[40][Key]).BookPaid == 3, "reward durable");
        Console.WriteLine("REWARD PASS 5/10/14, re-entry, inbox only, partial buffer rollback, failed readback rollback, once-only");
    }
}
