using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BossRush;

/// <summary>
/// 1b. 百兽志全自动的步骤表：真实 Assets/Data/BestiaryAutotest.json 按百兽志口径（F3GameplayValidationRunner.BestiaryAutotestProfile，
/// run.py 从 DebugAndTools/F3GameplayValidationAutotestBestiary.cs 逐字抽出那一段名单与口径）解析、校验，外加逐条红样本。
/// 游戏里读表走的是同一个 ValidateTable：这里绿，开跑时才不会被「步骤表不合格」挡在门外。
/// </summary>
internal static partial class Program
{
    private static string bestiaryJson;

    private static F3AutotestTable FreshBestiaryTable()
    {
        var errors = new List<string>();
        F3AutotestTable table = F3AutotestJudges.ParseTable(bestiaryJson, errors);
        if (table == null || errors.Count > 0) throw new InvalidOperationException("bestiary step table no longer parses: " + Dump(errors));
        return table;
    }

    private static List<string> ValidateBestiary(F3AutotestTable table, F3AutotestProfile profile, ICollection<string> checklist)
    {
        var errors = new List<string>();
        F3AutotestJudges.ValidateTable(table, profile, null, checklist, null, errors);
        return errors;
    }

    /// <summary>GameplayCoverage.json 里百兽志 feature 的人工清单项（M_BESTIARY_NN）。</summary>
    private static HashSet<string> BestiaryManualIds()
    {
        var known = new HashSet<string>(StringComparer.Ordinal);
        BossRushJsonValue coverage = BossRushJsonParser.ParseOrNull(File.ReadAllText(RepoPath("Assets/Data/GameplayCoverage.json")));
        List<BossRushJsonValue> features;
        if (coverage != null && coverage.TryGetArray("features", out features))
        {
            foreach (BossRushJsonValue feature in features)
            {
                List<BossRushJsonValue> manual;
                if (!feature.TryGetArray("manual", out manual)) continue;
                foreach (BossRushJsonValue row in manual)
                {
                    string id;
                    if (row.TryGetString("id", out id) && id.StartsWith("M_BESTIARY_", StringComparison.Ordinal)) known.Add(id);
                }
            }
        }
        return known;
    }

    private static void BestiaryTableCases()
    {
        Check(F3AutotestJudges.BestiaryInFrame(0.08f, 0.9f, 3f, 0.1f, 100f), "nearby subject inside frame margins");
        Check(!F3AutotestJudges.BestiaryInFrame(0.5f, 0.5f, -2f, 0.1f, 100f), "behind camera");
        Check(!F3AutotestJudges.BestiaryInFrame(0.93f, 0.5f, 3f, 0.1f, 100f), "horizontal edge");
        Check(!F3AutotestJudges.BestiaryInFrame(0.5f, 0.09f, 3f, 0.1f, 100f), "vertical edge");
        Check(!F3AutotestJudges.BestiaryInFrame(float.NaN, 0.5f, 3f, 0.1f, 100f), "invalid projection");
        float visibleSince = -1f, seconds;
        Check(!F3AutotestJudges.BestiaryContinuousView(true, 1f, ref visibleSince, out seconds), "first visible frame is not a continuous view");
        Check(!F3AutotestJudges.BestiaryContinuousView(true, 1.76f, ref visibleSince, out seconds), "0.76 seconds is shorter than the visibility window");
        Check(!F3AutotestJudges.BestiaryContinuousView(false, 1.80f, ref visibleSince, out seconds) && seconds == 0f, "one occluded frame discards the window");
        Check(!F3AutotestJudges.BestiaryContinuousView(true, 1.81f, ref visibleSince, out seconds) && seconds == 0f, "visibility intervals cannot be combined across occlusion");
        Check(F3AutotestJudges.BestiaryContinuousView(true, 2.62f, ref visibleSince, out seconds), "0.81 continuous seconds passes");
        F3AutotestProfile profile = F3GameplayValidationRunner.BestiaryAutotestProfile;
        // 名单与口径写在同一个文件里、按书写顺序初始化：顺序一乱，口径里的名单就是 null，游戏里读表当场 NullReference。
        Check(profile != null && profile.Whens != null && profile.Verbs != null && profile.Asserting != null && profile.Asserts != null,
            "bestiary profile lists are initialized before the profile");
        if (profile == null || profile.Verbs == null) return;
        Check(profile.Name == "bestiary" && profile.Title == "百兽志" && profile.TableFile == "BestiaryAutotest.json"
              && profile.StepPrefix == "BEST_AUTO_" && profile.ChecklistPrefix == "M_BESTIARY_" && !profile.RequireStory,
            "bestiary profile fields");
        Check(F3AutotestJudges.Sky.StepPrefix == "SKY_AUTO_" && F3AutotestJudges.Sky.RequireStory && F3AutotestJudges.Sky.ChecklistPrefix == null,
            "sky profile keeps the legacy rules");
        Check(F3AutotestJudges.IsAutotestStepId("BEST_AUTO_GZ_ENTER") && F3AutotestJudges.IsAutotestStepId("SKY_AUTO_REAL_DOCK_PANEL")
              && !F3AutotestJudges.IsAutotestStepId("BEST_GZ_ENTER") && !F3AutotestJudges.IsAutotestStepId("M_BESTIARY_01"),
            "IsAutotestStepId recognizes both prefixes only");
        Check(profile.IsChecklist("M_BESTIARY_01") && profile.IsChecklist("M_BESTIARY_08")
              && !profile.IsChecklist("M_BESTIARY_1") && !profile.IsChecklist("M_BESTIARY_00") && !profile.IsChecklist("M_BESTIARY_0a")
              && !profile.IsChecklist("2.15.37") && !profile.IsChecklist(null),
            "bestiary checklist ids are M_BESTIARY_NN with NN >= 01");

        bestiaryJson = File.ReadAllText(RepoPath("Assets/Data/BestiaryAutotest.json"));
        var parseErrors = new List<string>();
        F3AutotestTable table = F3AutotestJudges.ParseTable(bestiaryJson, parseErrors);
        Check(table != null && parseErrors.Count == 0, "bestiary step table parses: " + Dump(parseErrors));
        if (table == null) return;
        Check(table.Steps.Count == Regex.Matches(bestiaryJson, "\"stage\"\\s*:").Count && table.Steps.Count > 20,
            "every bestiary step row parsed (" + table.Steps.Count + ")");
        // 各包往覆盖表追加自己的清单行（P1 起 M_BESTIARY_11 以后），这里不钉总数：逐行解析 + 至少 T 的 8 行，
        // 与人工清单一一对应在下面用 manual.Count 核。
        Check(table.Coverage.Count == Regex.Matches(bestiaryJson, "\"checklist\"\\s*:\\s*\"").Count && table.Coverage.Count >= 8,
            "every bestiary coverage row parsed (" + table.Coverage.Count + ")");

        List<string> asInGame = ValidateBestiary(table, profile, null);
        Check(asInGame.Count == 0, "bestiary table validates the way the game loads it: " + Dump(asInGame));
        HashSet<string> manual = BestiaryManualIds();
        bool core = true;
        for (int i = 1; i <= 8; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 9; i <= 10; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 11; i <= 12; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 13; i <= 20; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 31; i <= 35; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 36; i <= 40; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 41; i <= 44; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 45; i <= 50; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 51; i <= 59; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 60; i <= 60; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 61; i <= 69; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 70; i <= 70; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 71; i <= 79; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        for (int i = 91; i <= 98; i++) core &= manual.Contains("M_BESTIARY_" + i.ToString("00"));
        core &= manual.Contains("M_BESTIARY_99");
        core &= manual.Contains("M_BESTIARY_80");
        Check(core && manual.Count >= 98 && manual.Contains("M_BESTIARY_21") && manual.Contains("M_BESTIARY_22"),
            "GameplayCoverage.json lists M_BESTIARY_01-08, the PC3 weapon / set rows 09 / 10, the ledger rows 11 / 12, the P11 mimic rows 13-20, the P2 rows 21 / 22, the item rows 31-35, the PC2 rows 36-40, the banner rows 41-44, the consumable rows 45-50, the mechanics rows 51-59, the FX-B1 effects row 60, the storm surge rows 61-69, the FX-B2 effects row 70, the Mod-map rows 71-79, the FX-A row 80, the critter / fishing rows 91-98 and the Z news row 99 (" + manual.Count + ")");
        Check(table.Coverage.Count == manual.Count, "one bestiary coverage row per registered manual row (" + table.Coverage.Count + " / " + manual.Count + ")");
        List<string> withKnown = ValidateBestiary(table, profile, manual);
        Check(withKnown.Count == 0, "bestiary table validates against the registered manual ids: " + Dump(withKnown));

        // 红样本：口径搞错、步骤 id 前缀、清单编号、天空岛的动词与断言、少了判定。
        List<string> errors = ValidateBestiary(table, F3AutotestJudges.Sky, null);
        Check(errors.Contains("no_story_stage") && AnyStartsWith(errors, "step_id_invalid_or_duplicate:BEST_AUTO_"),
            "bestiary table under the sky profile is rejected: " + Dump(errors));

        F3AutotestTable t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_GZ_HUNT").Id = "SKY_AUTO_GZ_HUNT";
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_id_invalid_or_duplicate:SKY_AUTO_GZ_HUNT"), "sky step id in the bestiary table is rejected: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_GZ_PERF").Checklist[0] = "2.15.37";
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_checklist_id_malformed:BEST_AUTO_GZ_PERF=2.15.37"), "sky checklist id is malformed here: " + Dump(errors));

        t = FreshBestiaryTable();
        const string unregistered = "M_BESTIARY_90";
        var reducedChecklist = new HashSet<string>(manual);
        Check(reducedChecklist.Remove(unregistered), "red sample removes an otherwise registered id");
        F3AutotestJudges.FindStep(t, "BEST_AUTO_GZ_PERF").Checklist[0] = unregistered;
        errors = ValidateBestiary(t, profile, reducedChecklist);
        Check(errors.Contains("step_checklist_id_unknown:BEST_AUTO_GZ_PERF=" + unregistered), "unregistered bestiary id is unknown: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_GZ_RECALL").Actions.Add("teleport:0:0:0");
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_action_unknown:BEST_AUTO_GZ_RECALL=teleport:0:0:0"), "sky verb is unknown here: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_GZ_OFFICIALS").Actions.Add("assert:flag:x");
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_assert_unknown:BEST_AUTO_GZ_OFFICIALS=assert:flag:x"), "sky assert is unknown here: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_GZ_HUNT").Actions.RemoveAll(a => a.StartsWith("guide_verdict", StringComparison.Ordinal));
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_without_assert_or_shot:BEST_AUTO_GZ_HUNT"), "guide_verdict is what counts as the judgement: " + Dump(errors));

        t = FreshBestiaryTable();
        string dropped = t.Coverage[t.Coverage.Count - 1].Checklist;
        t.Coverage.RemoveAt(t.Coverage.Count - 1);
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:" + dropped), "a missing bestiary coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_59");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_59") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_P5_GZ_LEAVE=M_BESTIARY_59"),
            "a missing mechanics coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_60");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_60") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_FXB1_GAIT_CHARGE=M_BESTIARY_60"),
            "a missing FX-B1 effects coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_P5_FLANK").Actions.Add("assert:mech_gt:flank:1");
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_assert_unknown:BEST_AUTO_P5_FLANK=assert:mech_gt:flank:1"), "unknown mechanics assert is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_33");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_33") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_P3_DROP_RARE=M_BESTIARY_33"),
            "a missing item coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_11");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_11") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_P1_LEDGER_KILL=M_BESTIARY_11"),
            "a missing ledger coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_41");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_41") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_P4_LIGHT=M_BESTIARY_41"),
            "a missing banner coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_73");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_73") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_P7_TG_LAIR=M_BESTIARY_73"),
            "a missing Mod-map coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_P7_SI_FIRST").Actions[0] = "first_spawns:120:haunt";
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_action_unknown:BEST_AUTO_P7_SI_FIRST=first_spawns:120:haunt"), "an unknown Mod-map verb is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_96");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_96") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_P9_FISH_BUSY=M_BESTIARY_96"),
            "a missing critter / fishing coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_47");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_47") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_PC1_SALVE=M_BESTIARY_47"),
            "a missing consumable coverage row is caught: " + Dump(errors));

        // P11 拟态与补做机制：覆盖行、专属动词与断言都按口径核。
        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_18");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_18") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_P11_THIEF_DEAD=M_BESTIARY_18"),
            "a missing P11 coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_P11_TAPE_BOX").Actions[0] = "p11_tapes:box";
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_action_unknown:BEST_AUTO_P11_TAPE_BOX=p11_tapes:box"), "an unknown P11 verb is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_P11_THIEF_DOWN").Actions.Add("assert:p11_losts:ground:1");
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_assert_unknown:BEST_AUTO_P11_THIEF_DOWN=assert:p11_losts:ground:1"), "an unknown P11 assert is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_37");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_37") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_PC2_GZ_WINDSCAR_DOWN=M_BESTIARY_37"),
            "a missing PC2 windscar coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_PC2_SURGE").Actions[0] = "pc2_surge_presents:8";
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_action_unknown:BEST_AUTO_PC2_SURGE=pc2_surge_presents:8"), "an unknown PC2 verb is caught: " + Dump(errors));

        // FX-B2 特效：覆盖行、专属动词与断言都按口径核。
        t = FreshBestiaryTable();
        t.Coverage.RemoveAll(row => row.Checklist == "M_BESTIARY_70");
        errors = ValidateBestiary(t, profile, manual);
        Check(errors.Contains("coverage_row_missing:M_BESTIARY_70") && errors.Contains("step_checklist_not_in_coverage:BEST_AUTO_FXB2_LAIR_FM=M_BESTIARY_70"),
            "a missing FX-B2 coverage row is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_FXB2_BANNER").Actions[0] = "fxb2_banner_shows";
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_action_unknown:BEST_AUTO_FXB2_BANNER=fxb2_banner_shows"), "an unknown FX-B2 verb is caught: " + Dump(errors));

        t = FreshBestiaryTable();
        F3AutotestJudges.FindStep(t, "BEST_AUTO_FXB2_LEAVE").Actions.Add("assert:fxb2_cleaned");
        errors = ValidateBestiary(t, profile, null);
        Check(errors.Contains("step_assert_unknown:BEST_AUTO_FXB2_LEAVE=assert:fxb2_cleaned"), "an unknown FX-B2 assert is caught: " + Dump(errors));
    }
}
