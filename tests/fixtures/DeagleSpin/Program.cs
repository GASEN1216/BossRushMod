using UnityEngine;
using System;
using System.Collections.Generic;
using BossRush;
using ItemStatsSystem;
using ItemStatsSystem.Stats;

namespace BossRush
{
    internal static class L10n { internal static string T(string cn, string en) { return cn; } }
    internal static class LocalizationHelper { internal static void InjectLocalization(string key, string value) { } }
    internal static class DonorItems
    {
        internal static string WithTagCN(string s) { return s; }
        internal static string WithTagEN(string s) { return s; }
    }
}

internal static class Program
{
    private static int failed, passed;

    private static void Check(bool ok, string what)
    {
        if (ok) { passed++; return; }
        failed++;
        Console.WriteLine("FAIL " + what);
    }

    private static bool Near(double a, double b, double e) { return Math.Abs(a - b) <= e; }

    /// <summary>官方沙漠之鹰（785）的原始面板，离线读自官方资源。</summary>
    private static readonly Dictionary<string, float> Deagle = new Dictionary<string, float>
    {
        { "Damage", 28.5f }, { "CritDamageFactor", 1.6f }, { "ReloadTime", 3f }, { "BulletDistance", 25.2f },
        { "DmgOverDistance", 0.5f }, { "ScatterFactor", 16.6f }, { "ArmorPiercing", 0f }, { "Capacity", 7f },
    };

    private static float Value(string key, params Modifier[] others)
    {
        Stat stat = new Stat(key, Deagle[key], false);
        for (int i = 0; i < others.Length; i++) stat.AddModifier(others[i]);
        foreach (ModifierDescription d in DeagleSpinConfig.BuildModifiers())
            if (d.Key == key) stat.AddModifier(d.CreateModifier("module"));
        return stat.Value;
    }

    private static void Numbers()
    {
        float damage = Value("Damage"), crit = Value("CritDamageFactor");
        Check(Near(damage, 40, 1e-3), "身体伤害 40，实际 " + damage);
        Check(Near(damage * crit, 152, 0.05), "无甲爆头 152，实际 " + damage * crit);
        Check(damage * crit >= 100, "捐赠者要求：无甲爆头至少 100");
        Check(Near(Value("ReloadTime"), 1.2, 1e-3), "换弹 1.2 秒，实际 " + Value("ReloadTime"));
        Check(Near(Value("BulletDistance"), 33.2, 1e-3), "射程 33.2 米");
        Check(Near(Value("DmgOverDistance"), 1, 1e-3), "超距离伤害系数 1");
        Check(Near(Value("ScatterFactor"), 16.6 * 0.4, 1e-3), "腰射散布减六成");
        Check(Near(Value("ArmorPiercing"), 1, 1e-3), "穿甲 +1");
        foreach (ModifierDescription d in DeagleSpinConfig.BuildModifiers())
            Check(Deagle.ContainsKey(d.Key), "修正写在了没见过的属性上 " + d.Key);

        // 弹匣恒为 1：先后顺序、扩容弹匣、重铸的加法与乘法怎么叠都一样
        ModifierType[] types = { ModifierType.Add, ModifierType.PercentageAdd, ModifierType.PercentageMultiply };
        float[] values = { -5f, -0.9f, -0.5f, 0.5f, 1f, 4f, 23f, 100f };
        foreach (ModifierType a in types)
            foreach (float x in values)
                foreach (ModifierType b in types)
                    foreach (float y in values)
                    {
                        float c = Value("Capacity", new Modifier(a, x, "mag"), new Modifier(b, y, "reforge"));
                        if (c != 1f) { Check(false, "弹匣应恒为 1：" + a + " " + x + " + " + b + " " + y + " = " + c); return; }
                    }
        Check(Value("Capacity") == 1f, "弹匣恒为 1");

        // 换弹：快速弹匣与重铸再叠，也不会到 0
        float fast = Value("ReloadTime", new Modifier(ModifierType.PercentageAdd, -0.5f, "mag"), new Modifier(ModifierType.PercentageAdd, -0.3f, "reforge"));
        Check(fast > 0.2f && fast < 1.2f, "快速弹匣加重铸后换弹仍大于 0，实际 " + fast);
    }

    private static void Motion()
    {
        const int N = 20000;
        float previous = DeagleSpinMotion.Angle(0f), previousSink = DeagleSpinMotion.Sink(0f), previousTurn = 0;
        Vector3 previousReach = DeagleSpinMotion.Reach(0f);
        float maxStep = 0f, minAngle = 0f, maxAngle = 0f;
        Check(previous == 0f, "起手角度 0");
        for (int i = 1; i <= N; i++)
        {
            float u = i / (float)N;
            float a = DeagleSpinMotion.Angle(u), sink = DeagleSpinMotion.Sink(u), trail = DeagleSpinMotion.TrailAngle(u);
            Vector3 reach = DeagleSpinMotion.Reach(u);
            int turn = DeagleSpinMotion.TurnIndex(u);
            maxStep = Math.Max(maxStep, Math.Abs(a - previous));
            minAngle = Math.Min(minAngle, a); maxAngle = Math.Max(maxAngle, a);
            bool forward = u > DeagleSpinMotion.RaiseEnd && u <= DeagleSpinMotion.ForwardEnd, reverse = u > DeagleSpinMotion.ReverseStart && u <= DeagleSpinMotion.CatchAt;
            if (forward && a < previous - 1e-2f) { Check(false, "往前翻的途中倒转 u=" + u); return; }
            if (reverse && a > previous + 1e-2f) { Check(false, "往回转的途中又往前 u=" + u); return; }
            if ((reach - previousReach).magnitude > 1e-4f || Math.Abs(sink - previousSink) > 1e-4f) { Check(false, "送出或下沉跳变 u=" + u); return; }
            if (Math.Abs(a - trail) > DeagleSpinMotion.TrailMaxDegrees + 1e-2f) { Check(false, "弧光拖过长 u=" + u); return; }
            if (forward && trail > a + 1e-3f || reverse && trail < a - 1e-3f) { Check(false, "弧光跑到枪口前面 u=" + u); return; }
            float strength = DeagleSpinMotion.ArcStrength(u);
            if (strength < 0f || strength > 1f) { Check(false, "弧光浓淡越界 u=" + u); return; }
            if (turn < previousTurn) { Check(false, "挥动声倒退 u=" + u); return; }
            previous = a; previousSink = sink; previousReach = reach; previousTurn = turn;
        }
        // 1.2 秒 × 20000 步：每步 0.06 毫秒；最快处也不该一步跳过 0.3 度
        Check(maxStep < 0.3f, "角度连续，最大一步 " + maxStep);
        Check(Near(DeagleSpinMotion.Angle(1f), 0, 1e-3) && Near(DeagleSpinMotion.Sink(1f), 0, 1e-5), "结尾正好回到握枪姿势，实际 " + DeagleSpinMotion.Angle(1f));
        Check(DeagleSpinMotion.Reach(0f).magnitude < 1e-5f && DeagleSpinMotion.Reach(1f).magnitude < 1e-5f && DeagleSpinMotion.Reach(0.5f).magnitude > 0.05f
            && DeagleSpinMotion.Reach(0.5f).magnitude < 0.09f, "转的时候枪往外送几厘米，首尾回到手里");
        Check(Near(minAngle, -DeagleSpinMotion.RaiseDegrees, 0.1) && Near(maxAngle, DeagleSpinMotion.HangDegrees + DeagleSpinMotion.SwingDegrees, 0.1), "起手上扬与往前翻的幅度");
        Check(Near(DeagleSpinMotion.Angle(DeagleSpinMotion.ForwardEnd), 450, 0.01) && Near(DeagleSpinMotion.Angle(DeagleSpinMotion.ReverseStart), 450, 0.01), "往前翻一圈又四分之一，枪口朝下悬住再往回转");
        Check(DeagleSpinMotion.ArcStrength(0f) == 0f && DeagleSpinMotion.ArcStrength(DeagleSpinMotion.ReverseStart) < 1e-4f && DeagleSpinMotion.ArcStrength(DeagleSpinMotion.CatchAt) < 1e-4f, "悬住和接住时弧光已收掉");
        Check(previousTurn == 2, "往前、往回各响一次");
        foreach (float u in new[] { -1f, 2f }) Check(!float.IsNaN(DeagleSpinMotion.Angle(u)) && !float.IsNaN(DeagleSpinMotion.Reach(u).x), "越界进度不出 NaN");
    }

    private static void Quest()
    {
        const string merchant = "MerchantName_Myst";
        Check(DeagleSpinQuest.CountsAsKill(merchant, 785, true, "Level_Farm_01"), "农场镇沙鹰爆头算数");
        Check(DeagleSpinQuest.CountsAsKill(merchant, 785, true, "Level_Farm_Main"), "农场镇主场景算数");
        Check(!DeagleSpinQuest.CountsAsKill(merchant, 785, false, "Level_Farm_01"), "打身体不算");
        Check(!DeagleSpinQuest.CountsAsKill(merchant, 254, true, "Level_Farm_01"), "别的枪不算");
        Check(!DeagleSpinQuest.CountsAsKill(merchant, 785, true, "Level_GroundZero_1"), "别的图不算");
        Check(!DeagleSpinQuest.CountsAsKill("Cname_Boss_Red", 785, true, "Level_Farm_01"), "别人不算");
        Check(!DeagleSpinQuest.CountsAsKill(null, 785, true, null), "空值不算");
        Check(DeagleSpinFormula.PartsTypeId == 367 && DeagleSpinFormula.MidPartsTypeId == 662 && DeagleSpinFormula.AdvancedPartsTypeId == 663
            && DeagleSpinFormula.PartsCount == 3, "三种武器零件各 3 个");
    }

    private static void Save()
    {
        foreach (bool[] s in new[] { new[] { false, false, false }, new[] { true, false, false }, new[] { true, true, false }, new[] { false, false, true } })
        {
            string raw = DeagleSpinPersistence.Encode(DeagleSpinQuestData.Of(s[0], s[1], s[2]));
            DeagleSpinQuestData back = DeagleSpinPersistence.Decode(raw);
            Check(back != null && back.Accepted == s[0] && back.Killed == s[1] && back.Completed == s[2] && DeagleSpinPersistence.ReadSchemaVersion(raw) == 1, "往返 " + raw);
        }
        foreach (string bad in new[] { null, "", "{", "{}", "{\"schemaVersion\":2,\"accepted\":true,\"killed\":false,\"completed\":false}",
            "{\"schemaVersion\":1,\"accepted\":true,\"killed\":false}", "{\"schemaVersion\":1,\"accepted\":false,\"killed\":true,\"completed\":false}",
            "{\"schemaVersion\":1,\"accepted\":true,\"killed\":false,\"completed\":true}", "{\"schemaVersion\":1,\"accepted\":false,\"killed\":true,\"completed\":true}" })
            Check(DeagleSpinPersistence.Decode(bad) == null, "坏档整份拒收 " + bad);
    }

    private static int Main()
    {
        Numbers(); Motion(); Quest(); Save();
        Console.WriteLine((failed == 0 ? "PASS" : "FAIL") + " DeagleSpin: " + passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
