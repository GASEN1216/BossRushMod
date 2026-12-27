using System;
using System.Collections.Generic;
using BossRush;

// 机制库 A 档纯判据（Bestiary/Mechanics/BestiaryMechanicJudge.cs，2026-12-01 P5）的回归：每条判据测边界与反例。
// Check 在 Program.cs，Near 在 AbilityTests.cs。按 id 分发、Frame 转向、官方修饰挂摘与代刷在 Bestiary/Mechanics/ 的 partial 里，
//   由 BestiaryEcologyGuard G 组与 BestiarySpawnBudgetGuard 第 13 条钉结构、实机 F3 百兽志全自动 BEST_AUTO_P5_* 验收。
internal static partial class Program
{
    private static void MechanicJudgeTests()
    {
        MechanicIdsAndDeferred();
        MechanicConstants();
        MechanicGaitJudges();
        MechanicOrbitWaypoint();
        MechanicHearing();
        MechanicFlank();
        MechanicAffixJudges();
        MechanicPlayerEffects();
        MechanicHeadshot();
        MechanicP11();
    }

    private static BestiaryGait Gait(string id) { return BestiaryMechanicRules.FindGait(id); }
    private static BestiaryAffix Affix(string id) { return BestiaryMechanicRules.FindAffix(id); }

    // ---------------- 编号、分发与没做的 ----------------

    private static void MechanicIdsAndDeferred()
    {
        Check(BestiaryMechanicJudge.ValidateMechanicAbilities() == null, "机制招式与参数表自洽: " + BestiaryMechanicJudge.ValidateMechanicAbilities());
        Check(BestiaryMechanicJudge.Ids.Length == (int)BestiaryMechanic.Thief + 1 && BestiaryMechanicJudge.Ids[0] == "", "Ids 与枚举同序、下标 0 空着（P11 末尾加拟态、骑乘、偷东西）");
        var seen = new HashSet<string>();
        for (int i = 1; i < BestiaryMechanicJudge.Ids.Length; i++)
        {
            string id = BestiaryMechanicJudge.Ids[i];
            Check(seen.Add(id), "机制 id 不重复: " + id);
            Check(BestiaryMechanicJudge.Parse(id) == (BestiaryMechanic)i && BestiaryMechanicJudge.IdOf((BestiaryMechanic)i) == id, "按 id 来回转一致: " + id);
            Check(BestiaryMechanicJudge.Implemented(id), "有运行时: " + id);
        }
        Check(BestiaryMechanicJudge.IdOf(BestiaryMechanic.None) == null && BestiaryMechanicJudge.IdOf((BestiaryMechanic)99) == null, "越界编号没有 id");
        Check(BestiaryMechanicJudge.Parse(null) == BestiaryMechanic.None && BestiaryMechanicJudge.Parse("") == BestiaryMechanic.None, "空 id 是 None");
        Check(BestiaryMechanicJudge.Parse("Charge") == BestiaryMechanic.None && BestiaryMechanicJudge.Parse("charge ") == BestiaryMechanic.None,
            "反例：大小写或带空格的 id 不认（与数据表一样按原样比）");
        Check(BestiaryMechanicJudge.Parse("infantry") == BestiaryMechanic.None && !BestiaryMechanicJudge.Implemented("infantry"), "步兵是官方行为，不进分发");
        // P11 起没做的一条都没有：Deferred 空着；骑乘、拟态、偷东西三条有运行时、仍在表里；B 档走法这一版也没有运行时（不在 A 档名单里，不算漏）。
        Check(BestiaryMechanicJudge.Deferred.Length == 0, "P11 做完后 Deferred 是空表");
        foreach (string id in new[] { "mount", "mimic", "thief" })
        {
            Check(Array.IndexOf(BestiaryMechanicJudge.Deferred, id) < 0 && BestiaryMechanicJudge.Implemented(id), "P11 补做的有运行时、不在 Deferred: " + id);
            Check(Gait(id) != null || Affix(id) != null, "补做的仍在表里: " + id);
        }
        Check(BestiaryMechanicJudge.Parse("mimic") == BestiaryMechanic.Mimic && BestiaryMechanicJudge.Parse("mount") == BestiaryMechanic.Mount
              && BestiaryMechanicJudge.Parse("thief") == BestiaryMechanic.Thief, "三条补做的编号排在末尾");
        foreach (BestiaryGait g in BestiaryMechanicRules.Gaits)
        {
            if (g.Tier == BestiaryGaitTier.A)
                Check(BestiaryMechanicJudge.Implemented(g.Id) != (Array.IndexOf(BestiaryMechanicJudge.Deferred, g.Id) >= 0), "A 档走法要么有运行时、要么写进 Deferred（只占一边）: " + g.Id);
            else
                Check(!BestiaryMechanicJudge.Implemented(g.Id), "B 档 / 官方走法这一版没有运行时: " + g.Id);
        }
        foreach (BestiaryAffix a in BestiaryMechanicRules.Affixes)
            Check(BestiaryMechanicJudge.Implemented(a.Id) != (Array.IndexOf(BestiaryMechanicJudge.Deferred, a.Id) >= 0), "词条要么有运行时、要么写进 Deferred: " + a.Id);
        // 拟态家族（P11）：每群系一只、走法都是 mimic、槽位都是 Mimic；反过来 mimic 走法只给拟态。挂骑乘 / 偷东西的仍是这三个家族。
        var mimics = new List<string>();
        var users = new List<string>();
        foreach (BestiaryFamily f in BestiaryCatalog.BuiltIn().Families)
        {
            Check((f.Slot == BestiarySlot.Mimic) == (f.Gait == "mimic"), "拟态槽位与 mimic 走法一起写: " + f.Id);
            if (f.Slot == BestiarySlot.Mimic) mimics.Add(f.Id);
            if (f.Gait == "mount") users.Add(f.Id + ":mount");
            foreach (string a in f.Affixes)
                if (a == "thief") users.Add(f.Id + ":thief");
        }
        Check(mimics.Count == 9, "拟态 9 只（名册 1.3）: " + mimics.Count);
        foreach (string pre in new[] { "gz", "wh", "ls", "fm", "tg", "jl", "ta", "sz", "si" })
            Check(mimics.Contains(pre + "_mimic"), "每群系一只拟态: " + pre);
        users.Sort(StringComparer.Ordinal);
        Check(string.Join(",", users.ToArray()) == "fm_grain_thief:thief,fm_rancher:mount,ls_escort_runner:thief",
            "骑乘与偷东西照名册只挂在这三个家族上: " + string.Join(",", users.ToArray()));
    }

    // ---------------- 常量（钉数值） ----------------

    private static void MechanicConstants()
    {
        Check(BestiaryMechanicRules.GaitRadius == 50f && BestiaryMechanicRules.GaitHz == 10f, "转向只管 50 m 内、10 Hz");
        Check(BestiaryMechanicJudge.HeedRadius == 60f && BestiaryMechanicJudge.HeedFresh == 4f && BestiaryMechanicJudge.HeedSeconds == 12f,
            "闻声：60 m 内、4 秒内的枪声、往那边去 12 秒");
        Check(BestiaryMechanicJudge.FlankBehind == 7f && BestiaryMechanicJudge.FlankSide == 3f && BestiaryMechanicJudge.FlankSeconds == 4f
            && BestiaryMechanicJudge.FlankReach == 2.5f && BestiaryMechanicJudge.FlankRadius == 30f, "包抄：身后 7 m、错开 3 m、最多 4 秒、到点 2.5 m、只看 30 m 内");
        Check(BestiaryMechanicJudge.OrbitStep == 25f && BestiaryMechanicJudge.MoveGap == 0.6f, "绕圈每次转 25 度、两次改路至少隔 0.6 秒");
        Check(BestiaryMechanicJudge.FuseRadius == 2f && BestiaryMechanicJudge.FuseCooldown == 6f, "贴身 2 m 起爆、起爆后 6 秒才能再起爆");
        Check(BestiaryMechanicJudge.FuseRadius < Affix("explode").Radius, "起爆距离小于爆炸半径：起爆那一下贴着的人躲得出去要靠预警，不是靠距离");
        Check(BestiaryMechanicJudge.EggScale == 0.35f && BestiaryMechanicJudge.EggHealth == 0.15f && BestiaryMechanicJudge.BroodSpread == 2f
            && BestiaryMechanicJudge.BroodQueue == 8, "蛋 0.35 体型、0.15 生命，幼体刷在 2 m 内，代刷队列 8 项");
        Check(BestiaryMechanicJudge.BlinkRadius == 15f && BestiaryMechanicJudge.Root == 0.9f && BestiaryMechanicJudge.ShellFront == 70f
            && BestiaryMechanicJudge.MudMaxCut == 0.8f, "闪 15 m、定身压掉 90% 移速、缩壳正面左右 70 度、糊泥最多压 80%");
        Check(BestiaryMechanicJudge.ShellFront < 90f, "缩壳的正面窄于半圈：绕到侧面就打得进");
        BestiaryGait blink = Gait("caster_blink");
        Check(BestiaryMechanicJudge.BlinkRadius >= blink.RangeMin && BestiaryMechanicJudge.BlinkRadius <= blink.RangeMax, "闪出去的距离在走法表的范围里");
        // 包抄点离目标约 7.6 m，正好在冲锋起跑的 6–25 m 里（绕到了就冲）；反例：身后 5 m 时只有 5.8 m，冲不起来。
        BestiaryGait charge = Gait("charge");
        float flank2 = BestiaryMechanicJudge.FlankBehind * BestiaryMechanicJudge.FlankBehind + BestiaryMechanicJudge.FlankSide * BestiaryMechanicJudge.FlankSide;
        Check(BestiaryMechanicJudge.GaitStrikeReady(charge, true, flank2, 0f, 0f, false), "绕到包抄点就能起跑冲锋");
        Check(!BestiaryMechanicJudge.GaitStrikeReady(charge, true, 5f * 5f + 3f * 3f, 0f, 0f, false), "反例：身后 5 m 的包抄点离目标不到 6 m，冲锋起不了跑");
        // 机制借用的招式：参数从表里来、过招式表同一套公平性校验。
        Check(BestiaryMechanicJudge.ChargeRush.Kind == BestiaryAbilityKind.Rush && Near(BestiaryMechanicJudge.ChargeRush.Speed, charge.Speed - 1f)
            && BestiaryMechanicJudge.ChargeRush.Range == charge.RangeMax && BestiaryMechanicJudge.ChargeRush.Warn == charge.Warn, "冲锋借扑击：加速是走法倍率减 1、射程与蓄力取走法表");
        Check(BestiaryMechanicJudge.LeapSlam.Center == BestiaryStrikeCenter.Target && BestiaryMechanicJudge.LeapSlam.Warn >= BestiaryAbilityRules.MinTelegraphTarget,
            "高跳落在目标脚下、预警不短于落在玩家脚下的下限");
        Check(BestiaryMechanicJudge.ExplodeStrike.Trigger == BestiaryAbilityTrigger.Death && BestiaryMechanicJudge.ExplodeStrike.Warn >= BestiaryAbilityRules.MinTelegraphSelf,
            "自爆是倒下 / 贴身才放、预警不短于自己脚下的下限");
        foreach (BestiaryAbility a in new[] { BestiaryMechanicJudge.ChargeRush, BestiaryMechanicJudge.LeapSlam, BestiaryMechanicJudge.ExplodeStrike,
                     BestiaryMechanicJudge.FireField, BestiaryMechanicJudge.PoisonField, BestiaryMechanicJudge.ElectricField, BestiaryMechanicJudge.LatchBite })
            Check(a.Damage > 0f && a.Damage <= BestiaryAbilityRules.MaxDamage && BestiaryAbilityRules.Validate(a) == null, "机制招式伤害有上限、过校验: " + a.Id);
        Check(BestiaryMechanicJudge.FireField.Element == BestiaryAbilityElement.Fire && BestiaryMechanicJudge.PoisonField.Element == BestiaryAbilityElement.Poison
            && BestiaryMechanicJudge.ElectricField.Element == BestiaryAbilityElement.Electric, "亡语留场三种元素各一份");
    }

    // ---------------- 走法 ----------------

    private static void MechanicGaitJudges()
    {
        foreach (string id in new[] { "orbit", "tether", "turret", "charge" }) Check(BestiaryMechanicJudge.Steers(id), "进 10 Hz 转向: " + id);
        foreach (string id in new[] { "leap", "caster_blink", "blind_hearing", "infantry", "mimic", "mount", null }) Check(!BestiaryMechanicJudge.Steers(id), "反例：不进转向: " + id);
        foreach (string id in new[] { "tether", "turret", "caster_blink" })
        {
            Check(BestiaryMechanicJudge.Rooted(id, false), "定在原地: " + id);
            Check(!BestiaryMechanicJudge.Rooted(id, true), "反例：逃跑时不定身: " + id);
        }
        Check(!BestiaryMechanicJudge.Rooted("charge", false) && !BestiaryMechanicJudge.Rooted("orbit", false), "反例：冲锋、绕圈不定身");

        BestiaryGait charge = Gait("charge");
        Check(BestiaryMechanicJudge.GaitStrikeReady(charge, true, 36f, 5f, 5f, false), "起跑距离下限 6 m 含边界、冷却到点含边界");
        Check(!BestiaryMechanicJudge.GaitStrikeReady(charge, true, 35.9f, 0f, 5f, false), "反例：近于 6 m 不冲");
        Check(BestiaryMechanicJudge.GaitStrikeReady(charge, true, 625f, 0f, 5f, false) && !BestiaryMechanicJudge.GaitStrikeReady(charge, true, 625.1f, 0f, 5f, false),
            "上限 25 m 含边界，远一点就不冲");
        Check(!BestiaryMechanicJudge.GaitStrikeReady(charge, false, 100f, 0f, 5f, false), "反例：没目标不冲");
        Check(!BestiaryMechanicJudge.GaitStrikeReady(charge, true, 100f, 0f, 5f, true), "反例：手上有扑击 / 跳 / 护盾不冲");
        Check(!BestiaryMechanicJudge.GaitStrikeReady(charge, true, 100f, 5.01f, 5f, false), "反例：冷却没到不冲");
        Check(!BestiaryMechanicJudge.GaitStrikeReady(null, true, 100f, 0f, 5f, false), "反例：没有走法不冲");
        BestiaryGait leap = Gait("leap");
        Check(BestiaryMechanicJudge.GaitStrikeReady(leap, true, 16f, 0f, 0f, false) && !BestiaryMechanicJudge.GaitStrikeReady(leap, true, 15.9f, 0f, 0f, false)
            && BestiaryMechanicJudge.GaitStrikeReady(leap, true, 144f, 0f, 0f, false) && !BestiaryMechanicJudge.GaitStrikeReady(leap, true, 144.1f, 0f, 0f, false),
            "高跳 4–12 m 起跳，含两头边界");
        Check(leap.Height > 0f && leap.Warn > 0f, "高跳有高度、有落点预警");

        BestiaryGait blink = Gait("caster_blink");
        Check(BestiaryMechanicJudge.BlinkDue(blink, 3, true, 4f, 4f), "放够 3 次、冷却到点就闪");
        Check(!BestiaryMechanicJudge.BlinkDue(blink, 2, true, 0f, 4f), "反例：才放 2 次不闪");
        Check(!BestiaryMechanicJudge.BlinkDue(blink, 3, false, 0f, 4f), "反例：没目标不闪");
        Check(!BestiaryMechanicJudge.BlinkDue(blink, 3, true, 4.01f, 4f), "反例：冷却没到不闪");
        Check(!BestiaryMechanicJudge.BlinkDue(new BestiaryGait { Id = "x", Count = 0 }, 9, true, 0f, 4f) && !BestiaryMechanicJudge.BlinkDue(null, 9, true, 0f, 4f),
            "反例：次数写 0 的走法、没有走法都不闪");

        BestiaryGait tether = Gait("tether");
        Check(BestiaryMechanicJudge.TetherHolds(tether, 100f) && !BestiaryMechanicJudge.TetherHolds(tether, 100.1f), "拴桩半径 10 m 含边界，出了半径就安全");
        Check(!BestiaryMechanicJudge.TetherHolds(null, 0f), "反例：没有走法不算拴着");

        BestiaryGait turret = Gait("turret");
        Check(BestiaryMechanicJudge.TurretCovers(turret, 0f, 1f, 0f, 10f), "炮台正前方 10 m 打得到");
        Check(BestiaryMechanicJudge.TurretCovers(turret, 0f, 1f, 0f, 30f) && !BestiaryMechanicJudge.TurretCovers(turret, 0f, 1f, 0f, 30.1f), "射程 30 m 含边界");
        Check(BestiaryMechanicJudge.TurretCovers(turret, 0f, 1f, Dir(59f).Item1 * 10f, Dir(59f).Item2 * 10f), "扇面半角 60 度以内打得到");
        Check(!BestiaryMechanicJudge.TurretCovers(turret, 0f, 1f, Dir(61f).Item1 * 10f, Dir(61f).Item2 * 10f), "反例：偏出 60 度打不到");
        Check(!BestiaryMechanicJudge.TurretCovers(turret, 0f, 1f, 0f, -5f), "反例：绕到背后打不到");
        Check(!BestiaryMechanicJudge.TurretCovers(null, 0f, 1f, 0f, 5f), "反例：没有走法打不到");

        BestiaryGait blind = Gait("blind_hearing"), infantry = Gait("infantry");
        Check(BestiaryMechanicJudge.BlindSight(blind, 40f) == blind.Sight && blind.Sight == 6f, "盲听把视距压到 6 m");
        Check(BestiaryMechanicJudge.BlindSight(blind, 4f) == 4f, "反例：原来就更近的不往远调");
        Check(BestiaryMechanicJudge.BlindSight(infantry, 40f) == 40f && BestiaryMechanicJudge.BlindSight(null, 40f) == 40f, "反例：别的走法不改视距");
        Check(Near(BestiaryMechanicJudge.BlindHearing(blind, 1.5f), 3f) && BestiaryMechanicJudge.BlindHearing(infantry, 1.5f) == 1.5f, "盲听听力翻倍，别的走法不改");
        // 官方 OnSound：水平距离严格小于 半径 × 听力 才听见。
        Check(BestiaryMechanicJudge.Heard(9.99f, 5f, 2f) && !BestiaryMechanicJudge.Heard(10f, 5f, 2f), "听见判据严格小于（边界上听不见）");
    }

    private static Tuple<float, float> Dir(float degreesFromForward)
    {
        double rad = degreesFromForward * Math.PI / 180.0;
        return Tuple.Create((float)Math.Sin(rad), (float)Math.Cos(rad));
    }

    private static void MechanicOrbitWaypoint()
    {
        BestiaryGait orbit = Gait("orbit");
        float wx, wz;
        Check(BestiaryMechanicJudge.OrbitWaypoint(orbit, 20f, 0f, 0f, 0f, 1, out wx, out wz) == 0 && wx == 20f && wz == 0f, "远于 18 m 不改路（官方 AI 自己追）");
        Check(BestiaryMechanicJudge.OrbitWaypoint(orbit, 18.01f, 0f, 0f, 0f, 1, out wx, out wz) == 0, "反例：18 m 外一点点也不改路");
        Check(BestiaryMechanicJudge.OrbitWaypoint(orbit, 10f, 0f, 0f, 0f, 1, out wx, out wz) == 1 && Near(wx, 15f) && Near(wz, 0f), "近于 12 m 沿连线退到 15 m");
        Check(BestiaryMechanicJudge.OrbitWaypoint(orbit, 0f, 0f, 0f, 0f, 1, out wx, out wz) == 1 && Near(wx, 15f) && Near(wz, 0f), "站在目标脚下时朝固定方向退开，不除以零");
        Check(BestiaryMechanicJudge.OrbitWaypoint(orbit, 12f, 0f, 0f, 0f, 1, out wx, out wz) == 2, "12 m 边界上算在带里（绕，不退）");
        Check(BestiaryMechanicJudge.OrbitWaypoint(orbit, 18f, 0f, 0f, 0f, 1, out wx, out wz) == 2, "18 m 边界上算在带里");
        int mode = BestiaryMechanicJudge.OrbitWaypoint(orbit, 15f, 0f, 0f, 0f, 1, out wx, out wz);
        double rad = 25.0 * Math.PI / 180.0;
        Check(mode == 2 && Near(wx, (float)(15.0 * Math.Cos(rad))) && Near(wz, (float)(15.0 * Math.Sin(rad))), "在带里往侧面转 25 度、半径取 15 m");
        BestiaryMechanicJudge.OrbitWaypoint(orbit, 15f, 0f, 0f, 0f, -1, out wx, out wz);
        Check(Near(wz, -(float)(15.0 * Math.Sin(rad))), "反向的那只往另一边绕");
        // 换个目标位置：结果跟着平移（判据只看相对位置）。
        BestiaryMechanicJudge.OrbitWaypoint(orbit, 115f, 50f, 100f, 50f, 1, out wx, out wz);
        Check(Near(wx, 100f + (float)(15.0 * Math.Cos(rad))) && Near(wz, 50f + (float)(15.0 * Math.Sin(rad))), "绕的是目标，不是原点");
        Check(BestiaryMechanicJudge.OrbitWaypoint(null, 15f, 0f, 0f, 0f, 1, out wx, out wz) == 0, "反例：没有走法不改路");
    }

    // ---------------- 闻声与包抄 ----------------

    private static void MechanicHearing()
    {
        float r2 = BestiaryMechanicJudge.HeedRadius * BestiaryMechanicJudge.HeedRadius;
        Check(BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Normal, false, false, r2, BestiaryMechanicJudge.HeedFresh), "60 m、4 秒两个边界上都去");
        Check(BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Normal, false, false, 0f, 0f), "就在身边、刚响也去");
        Check(!BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Normal, false, false, r2 + 0.1f, 1f), "反例：远于 60 m 不去");
        Check(!BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Normal, false, false, 100f, BestiaryMechanicJudge.HeedFresh + 0.01f), "反例：枪声过了 4 秒不去");
        Check(!BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Normal, false, false, 100f, -0.1f), "反例：还没响（时间倒着）不去");
        Check(!BestiaryMechanicJudge.Heeds(false, BestiaryEcoMode.Normal, false, false, 100f, 1f), "反例：不是拾荒类不去");
        Check(!BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Flee, false, false, 100f, 1f) && !BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Scavenge, false, false, 100f, 1f),
            "反例：逃跑中、拾尸中不去");
        Check(!BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Normal, true, false, 100f, 1f), "反例：已经盯上人不去");
        Check(!BestiaryMechanicJudge.Heeds(true, BestiaryEcoMode.Normal, false, true, 100f, 1f), "反例：跟着活着的领队不去");
        Check(BestiaryMechanicJudge.HeedSeconds > BestiaryMechanicJudge.HeedFresh, "往那边去的时间长过枪声算新的时间");
    }

    private static void MechanicFlank()
    {
        Check(BestiaryMechanicJudge.Flanks("charge", true), "会捕猎的冲锋家族包抄（狼群）");
        Check(!BestiaryMechanicJudge.Flanks("charge", false) && !BestiaryMechanicJudge.Flanks("leap", true) && !BestiaryMechanicJudge.Flanks(null, true),
            "反例：不捕猎、不是冲锋都不包抄");
        float x, z;
        // 目标朝北（0,1）：第 0 只在身后 7 m 偏一侧 3 m，第 1 只另一侧，第 2、3 只错开 6 m。
        BestiaryMechanicJudge.FlankPoint(0f, 0f, 0f, 1f, 0, out x, out z);
        Check(Near(x, -3f) && Near(z, -7f), "第 0 只在身后 7 m、左右错开 3 m");
        BestiaryMechanicJudge.FlankPoint(0f, 0f, 0f, 1f, 1, out x, out z);
        Check(Near(x, 3f) && Near(z, -7f), "第 1 只错到另一侧");
        BestiaryMechanicJudge.FlankPoint(0f, 0f, 0f, 1f, 2, out x, out z);
        Check(Near(x, -6f) && Near(z, -7f), "第 2 只错开 6 m（不挤在一处）");
        BestiaryMechanicJudge.FlankPoint(0f, 0f, 0f, 1f, 3, out x, out z);
        Check(Near(x, 6f) && Near(z, -7f), "第 3 只另一侧 6 m");
        // 目标朝东（1,0），站在 (10,20)：包抄点在它西边。
        BestiaryMechanicJudge.FlankPoint(10f, 20f, 1f, 0f, 0, out x, out z);
        Check(Near(x, 3f) && Near(z, 23f), "包抄点跟着目标的朝向转、跟着目标的位置平移");
        Check((x - 10f) * 1f + (z - 20f) * 0f < 0f, "包抄点在目标身后（与朝向点积为负）");
    }

    // ---------------- 被动词条 ----------------

    private static void MechanicAffixJudges()
    {
        BestiaryAffix split = Affix("split");
        bool two = false, three = false;
        for (int seed = 0; seed < 200; seed++)
        {
            int n = BestiaryMechanicJudge.SplitCount(split, seed, 7);
            Check(n >= 2 && n <= 3, "分裂只数在 2–3: " + n);
            Check(n == BestiaryMechanicJudge.SplitCount(split, seed, 7), "同一个种子同一个结果（可复现）");
            two |= n == 2;
            three |= n == 3;
        }
        Check(two && three, "2 只、3 只都会出现");
        Check(BestiaryMechanicJudge.SplitCount(null, 1, 1) == 0 && BestiaryMechanicJudge.SplitCount(new BestiaryAffix { CountMax = 0 }, 1, 1) == 0, "反例：没有词条、上限 0 不分裂");
        Check(BestiaryMechanicJudge.SplitCount(new BestiaryAffix { CountMin = 2, CountMax = 2 }, 1, 1) == 2, "上下限相同就是那个数");

        BestiaryAffix morph = Affix("half_morph");
        Check(BestiaryMechanicJudge.MorphDue(morph, 50f, 100f, false), "半血边界上变身");
        Check(!BestiaryMechanicJudge.MorphDue(morph, 50.01f, 100f, false), "反例：多一点血不变");
        Check(!BestiaryMechanicJudge.MorphDue(morph, 30f, 100f, true), "反例：变过的不再变");
        Check(!BestiaryMechanicJudge.MorphDue(morph, 0f, 100f, false) && !BestiaryMechanicJudge.MorphDue(morph, 30f, 0f, false) && !BestiaryMechanicJudge.MorphDue(null, 30f, 100f, false),
            "反例：死了、读不到上限、没有词条不变");
        Check(Gait(morph.MorphGait) != null && Gait(Affix("night_morph").MorphGait) != null, "变身换成的走法在表里");

        BestiaryAffix shell = Affix("shell");
        Check(BestiaryMechanicJudge.ShellHits(shell, 2, 10f, 12f) == 3, "上一下在 2 秒内（含边界）接着数");
        Check(BestiaryMechanicJudge.ShellHits(shell, 2, 10f, 12.01f) == 1, "反例：隔了 2 秒以上重新数");
        Check(BestiaryMechanicJudge.ShellHits(null, 5, 10f, 10f) == 0, "反例：没有词条不数");
        Check(BestiaryMechanicJudge.ShellTrips(shell, 3, 5f, 5f, false), "连挨 3 下、冷却到点就缩");
        Check(!BestiaryMechanicJudge.ShellTrips(shell, 2, 0f, 5f, false), "反例：2 下不缩");
        Check(!BestiaryMechanicJudge.ShellTrips(shell, 3, 0f, 5f, true), "反例：缩着的不再缩");
        Check(!BestiaryMechanicJudge.ShellTrips(shell, 3, 5.01f, 5f, false) && !BestiaryMechanicJudge.ShellTrips(null, 9, 0f, 5f, false), "反例：冷却没到、没有词条不缩");
        Check(BestiaryMechanicJudge.ShellScale(true, true) == 0f, "缩着时正面打不进");
        Check(BestiaryMechanicJudge.ShellScale(true, false) == 1f && BestiaryMechanicJudge.ShellScale(false, true) == 1f && BestiaryMechanicJudge.ShellScale(false, false) == 1f,
            "反例：侧面背后照打、没缩着照打");

        BestiaryAffix egg = Affix("egg");
        Check(BestiaryMechanicJudge.EggDue(egg, true, 1, 3f, 3f), "交上手、场上 1 颗、冷却到点就下");
        Check(!BestiaryMechanicJudge.EggDue(egg, true, 2, 0f, 3f), "反例：场上已经 2 颗不下");
        Check(!BestiaryMechanicJudge.EggDue(egg, false, 0, 0f, 3f) && !BestiaryMechanicJudge.EggDue(egg, true, 0, 3.01f, 3f) && !BestiaryMechanicJudge.EggDue(null, true, 0, 0f, 3f),
            "反例：没交手、冷却没到、没有词条不下");

        BestiaryAffix heal = Affix("heal");
        Check(Near(BestiaryMechanicJudge.HealAmount(heal, 50f, 100f), 5f), "一跳回生命上限的 5%");
        Check(Near(BestiaryMechanicJudge.HealAmount(heal, 98f, 100f), 2f), "不超过缺的血");
        Check(BestiaryMechanicJudge.HealAmount(heal, 100f, 100f) == 0f && BestiaryMechanicJudge.HealAmount(heal, 0f, 100f) == 0f
            && BestiaryMechanicJudge.HealAmount(heal, 50f, 0f) == 0f && BestiaryMechanicJudge.HealAmount(null, 50f, 100f) == 0f, "反例：满血、死了、读不到上限、没有词条不回");

        BestiaryAffix summon = Affix("summon");
        Check(BestiaryMechanicJudge.SummonDue(summon, true, 1, 3f, 3f) && !BestiaryMechanicJudge.SummonDue(summon, true, 2, 0f, 3f), "叫出来的没到 2 只才叫");
        Check(!BestiaryMechanicJudge.SummonDue(summon, false, 0, 0f, 3f) && !BestiaryMechanicJudge.SummonDue(summon, true, 0, 3.01f, 3f), "反例：没交手、冷却没到不叫");

        BestiaryAffix latch = Affix("latch");
        Check(BestiaryMechanicJudge.Rolls(latch, 0.3499f) && !BestiaryMechanicJudge.Rolls(latch, 0.35f), "概率严格小于（35% 的边界不中）");
        Check(!BestiaryMechanicJudge.Rolls(null, 0f), "反例：没有词条不中");

        Check(BestiaryMechanicJudge.MayBreed(BestiaryBroodKind.None), "本体能分裂 / 下蛋 / 召唤");
        foreach (BestiaryBroodKind k in new[] { BestiaryBroodKind.Split, BestiaryBroodKind.Egg, BestiaryBroodKind.Summon })
            Check(!BestiaryMechanicJudge.MayBreed(k), "反例：代刷出来的不再连锁: " + k);
    }

    // ---------------- 打到玩家身上的 ----------------

    private static void MechanicPlayerEffects()
    {
        Check(BestiaryMechanicJudge.LatchHolds(10f, 9.99f, false), "吸附没到点就挂着");
        Check(!BestiaryMechanicJudge.LatchHolds(10f, 10f, false), "反例：到点就掉");
        Check(!BestiaryMechanicJudge.LatchHolds(10f, 5f, true), "反例：翻滚甩掉");

        // 糊泥：负重升一档（官方出击图 ≤0.25 轻、≤0.75 正常、≤1 很重、>1 超重），压完正好越过下一档的门槛。
        // 0.0526 以下（压 80% 也升不上去的近空包）单独测。
        float[] ratios = { 0.06f, 0.1f, 0.25f, 0.3f, 0.5f, 0.75f, 0.8f, 0.95f, 1f };
        foreach (float r in ratios)
        {
            float p = BestiaryMechanicJudge.MudWeightPercent(r * 100f, 100f);
            Check(p < 0f && p >= -BestiaryMechanicJudge.MudMaxCut, "糊泥压负重上限、不超过 80%: r=" + r);
            float after = r / (1f + p);
            Check(Tier(after) == Tier(r) + 1, "糊泥后负重正好升一档: r=" + r + " → " + after);
        }
        Check(BestiaryMechanicJudge.MudWeightPercent(101f, 100f) == 0f, "反例：已经超重不再压");
        Check(Near(BestiaryMechanicJudge.MudWeightPercent(0f, 100f), -BestiaryMechanicJudge.MudMaxCut), "空包最多压 80%（升不上去也不再压）");
        Check(Near(BestiaryMechanicJudge.MudWeightPercent(4f, 100f), -BestiaryMechanicJudge.MudMaxCut) && Tier(0.04f / (1f - BestiaryMechanicJudge.MudMaxCut)) == 0,
            "近空包压满 80% 仍是轻（上限封顶，不为升档把负重上限压没）");
        Check(BestiaryMechanicJudge.MudWeightPercent(10f, 0f) == 0f && BestiaryMechanicJudge.MudWeightPercent(-1f, 100f) == 0f, "反例：读不到上限、负重为负不压");

        BestiaryAffix gnaw = Affix("armor_gnaw");
        Check(Near(BestiaryMechanicJudge.GnawAmount(gnaw, 100f, 50f), 3f), "一口啃掉满耐久的 3%");
        Check(Near(BestiaryMechanicJudge.GnawAmount(gnaw, 100f, 2f), 2f), "不啃到负");
        Check(BestiaryMechanicJudge.GnawAmount(gnaw, 100f, 0f) == 0f && BestiaryMechanicJudge.GnawAmount(gnaw, 0f, 5f) == 0f && BestiaryMechanicJudge.GnawAmount(null, 100f, 50f) == 0f,
            "反例：耐久已空、没有耐久、没有词条不啃");
    }

    /// <summary>官方 CharacterMainControl.UpdateWeightState 在出击图里的档：0 轻、1 正常、2 很重、3 超重。</summary>
    private static int Tier(float ratio)
    {
        return ratio <= 0.25f ? 0 : ratio <= 0.75f ? 1 : ratio <= 1f ? 2 : 3;
    }

    // ---------------- 击杀方式 ----------------

    private static void MechanicHeadshot()
    {
        Check(BestiaryMechanicJudge.HeadshotKill(1, true, false), "主角亲手、不是效果伤害、这一下暴击算爆头击杀");
        Check(!BestiaryMechanicJudge.HeadshotKill(0, true, false) && !BestiaryMechanicJudge.HeadshotKill(-1, true, false), "反例：没暴击不算");
        Check(!BestiaryMechanicJudge.HeadshotKill(1, false, false), "反例：别人打死的不算");
        Check(!BestiaryMechanicJudge.HeadshotKill(1, true, true), "反例：燃烧 / 中毒等效果伤害补刀不算");
        Check(BestiaryMechanicJudge.MaterialShares(2, true) == 3 && BestiaryMechanicJudge.MaterialShares(2, false) == 2, "爆头击杀多掉 1 份材料");
        Check(BestiaryMechanicJudge.MaterialShares(0, true) == 0 && BestiaryMechanicJudge.MaterialShares(-1, true) == 0, "反例：本来不掉材料的不加");
    }

    // ---------------- P11 拟态、骑乘、偷东西、吸附遮视野（每条反例配一条刚好通过的边界） ----------------

    private static void MechanicP11()
    {
        // 拟态：开图掷一次，30%；同一趟结果固定；摆出时间在区间里。
        Check(!BestiaryMechanicJudge.MimicRolled(7, 0f) && BestiaryMechanicJudge.MimicRolled(7, 1f), "掷拟态：0 恒否、1 恒是");
        int hits = 0;
        for (int seed = 0; seed < 4000; seed++)
        {
            if (BestiaryMechanicJudge.MimicRolled(seed, BestiaryMechanicJudge.MimicChance)) hits++;
            float delay = BestiaryMechanicJudge.MimicDelay(seed);
            if (delay < BestiaryMechanicJudge.MimicDelayMin || delay > BestiaryMechanicJudge.MimicDelayMax) { Check(false, "摆出时间出界: " + delay); break; }
        }
        Check(hits > 4000 * 0.26f && hits < 4000 * 0.34f, "拟态约 30% 的趟次出现: " + hits);
        Check(BestiaryMechanicJudge.MimicRolled(123, 0.3f) == BestiaryMechanicJudge.MimicRolled(123, 0.3f), "同一种子结果固定");
        Check(BestiaryMechanicJudge.MimicPerRaid == 1, "一趟最多 1 只拟态");

        BestiaryGait mimic = Gait("mimic");
        float reveal = mimic.RangeMax * mimic.RangeMax;
        Check(BestiaryMechanicJudge.MimicReveals(mimic, true, reveal), "走到 RangeMax 现形（边界）");
        Check(!BestiaryMechanicJudge.MimicReveals(mimic, true, reveal + 0.01f), "反例：差一点不现形");
        Check(!BestiaryMechanicJudge.MimicReveals(mimic, false, 0f) && !BestiaryMechanicJudge.MimicReveals(null, true, 0f), "反例：已现形 / 没有走法表不再现形");
        Check(BestiaryMechanicJudge.MimicLurk.Kind == BestiaryAbilityKind.Ambush && Near(BestiaryMechanicJudge.MimicLurk.Range, mimic.RangeMax),
            "装箱借伏击管线，现形距离与走法表一致");
        Check(BestiaryMechanicJudge.MimicPounce.Kind == BestiaryAbilityKind.Rush && BestiaryMechanicJudge.MimicPounce.Root, "现形一扑借扑击管线");

        // 封箱胶带：6 米内有活拟态才能用。
        float tape = BestiaryMechanicJudge.TapeRange * BestiaryMechanicJudge.TapeRange;
        Check(BestiaryMechanicJudge.TapeApplies(true, tape), "胶带 6 米边界能用");
        Check(!BestiaryMechanicJudge.TapeApplies(true, tape + 0.01f), "反例：差一点够不着不能用（不扣数量）");
        Check(!BestiaryMechanicJudge.TapeApplies(false, 0f), "反例：附近没有活拟态（普通箱子）不能用");
        Check(Near(BestiaryMechanicJudge.TapeRootSeconds, 5f), "胶带定住 5 秒");

        // 骑乘：骑着挨打吃 MountGuard，坐骑没了或推开超过 MountSlip 就落地。
        Check(BestiaryMechanicJudge.MountScale(true) < 1f && BestiaryMechanicJudge.MountScale(false) == 1f, "骑着少吃伤害、落地照打");
        float slip = BestiaryMechanicJudge.MountSlip * BestiaryMechanicJudge.MountSlip;
        Check(!BestiaryMechanicJudge.Dismounts(true, slip), "坐骑活着、贴着（边界）不落地");
        Check(BestiaryMechanicJudge.Dismounts(true, slip + 0.01f), "反例：推开超过 MountSlip 就落地");
        Check(BestiaryMechanicJudge.Dismounts(false, 0f), "坐骑倒下就落地");
        float stuckMove = BestiaryMechanicJudge.MountStuckMeters * BestiaryMechanicJudge.MountStuckMeters;
        float close = BestiaryAbilityRules.ContactRadius * BestiaryAbilityRules.ContactRadius * 4f;
        Check(BestiaryMechanicJudge.MountStuck(stuckMove - 0.01f, BestiaryMechanicJudge.MountStuckSeconds, close + 0.01f), "4 秒挪不到 1 米、目标还远：卡住（边界）");
        Check(!BestiaryMechanicJudge.MountStuck(stuckMove - 0.01f, BestiaryMechanicJudge.MountStuckSeconds - 0.01f, 400f), "反例：没满 4 秒不判");
        Check(!BestiaryMechanicJudge.MountStuck(stuckMove, BestiaryMechanicJudge.MountStuckSeconds, 400f), "反例：挪满 1 米不算卡");
        Check(!BestiaryMechanicJudge.MountStuck(0f, 10f, close), "反例：已经贴身站着不算卡");

        // 偷东西：价值上限 = 档位 × 2000；装备、任务物品、粘手的不偷。
        for (int t = 1; t <= 5; t++) Check(BestiaryMechanicRules.ThiefCap(t) == t * 2000, "偷东西上限按名册 3.2 档位 × 2000: " + t);
        int cap = BestiaryMechanicRules.ThiefCap(1);
        Check(BestiaryMechanicJudge.CanSteal(cap, cap, false, false, false), "价值刚好到上限能偷（边界）");
        Check(!BestiaryMechanicJudge.CanSteal(cap + 1, cap, false, false, false), "反例：超上限 1 块不偷");
        Check(BestiaryMechanicJudge.CanSteal(0, cap, false, false, false), "不值钱的也能偷");
        Check(!BestiaryMechanicJudge.CanSteal(-1, cap, false, false, false), "反例：读不到价值不偷");
        Check(!BestiaryMechanicJudge.CanSteal(10, cap, true, false, false), "反例：装备不偷");
        Check(!BestiaryMechanicJudge.CanSteal(10, cap, false, true, false), "反例：任务物品不偷");
        Check(!BestiaryMechanicJudge.CanSteal(10, cap, false, false, true), "反例：粘手（丢不掉）的不偷");
        BestiaryAffix thief = Affix("thief");
        float reach = thief.Radius * thief.Radius;
        Check(BestiaryMechanicJudge.StealDue(thief, false, true, reach, 5f, 5f), "贴到半径、冷却刚好过就下手（边界）");
        Check(!BestiaryMechanicJudge.StealDue(thief, false, true, reach + 0.01f, 5f, 5f), "反例：差一点够不着");
        Check(!BestiaryMechanicJudge.StealDue(thief, false, true, reach, 5.01f, 5f), "反例：冷却没过");
        Check(!BestiaryMechanicJudge.StealDue(thief, true, true, 0f, 0f, 5f), "反例：身上已揣一件不再偷");
        Check(!BestiaryMechanicJudge.StealDue(thief, false, false, 0f, 0f, 5f), "反例：目标不是主角不偷");
        Check(!BestiaryMechanicJudge.StealDue(null, false, true, 0f, 0f, 5f), "反例：没有词条");
        Check(BestiaryMechanicJudge.PickSteal(0, 1, 2) == -1 && BestiaryMechanicJudge.PickSteal(1, 99, 2) == 0, "没东西可偷返回 -1，只有一件就是它");
        bool inRange = true;
        for (int seed = 0; seed < 500; seed++) { int k = BestiaryMechanicJudge.PickSteal(7, seed, 3); if (k < 0 || k >= 7) inRange = false; }
        Check(inRange, "挑的下标总在范围里");
        MechanicLostTable();

        // 吸附遮视野：遮住 Chance，夹在 [VeilMin, VeilMax]。
        BestiaryAffix latch = Affix("latch");
        Check(Near(BestiaryMechanicJudge.VeilFraction(latch), latch.Chance), "遮住吸附词条的 Chance");
        Check(BestiaryMechanicJudge.VeilFraction(null) == 0f, "反例：没有吸附不遮");
        Check(Near(BestiaryMechanicJudge.VeilFraction(new BestiaryAffix { Id = "x", Chance = 0.01f }), BestiaryMechanicJudge.VeilMin)
              && Near(BestiaryMechanicJudge.VeilFraction(new BestiaryAffix { Id = "x", Chance = 0.9f }), BestiaryMechanicJudge.VeilMax), "遮挡比例夹在上下限里");
        Check(Near(BestiaryMechanicJudge.VeilFraction(new BestiaryAffix { Id = "x", Chance = BestiaryMechanicJudge.VeilMax }), BestiaryMechanicJudge.VeilMax), "刚好到上限不夹（边界）");

        // 拟态不进环刷：再宽的条件都不挑它；同样条件下稀有能出（证明条件够宽）。
        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        var ctx = new BestiaryPickContext { Room = 10, SinceOpen = 9999f, RareAlways = true, Weather = BestiaryWeather.Clear };
        bool anyRare = false;
        foreach (BestiaryFamily f in data.Families)
        {
            if (f.Slot == BestiarySlot.Mimic) Check(!BestiaryRules.Eligible(f, ctx, true), "拟态不进环刷: " + f.Id);
            if (f.Slot == BestiarySlot.Rare && f.Weather == BestiaryWeather.Any && BestiaryRules.Eligible(f, ctx, true)) anyRare = true;
        }
        Check(anyRare, "同样条件下稀有家族能出（条件够宽）");
        Check(StormSurgeRules.IsStorm(true, BestiarySlot.Mimic, false, false, false, false, false, BestiaryWeather.Storm) && !StormSurgeRules.IsStorm(true, BestiarySlot.Event, false, false, false, false, false, BestiaryWeather.Storm),
            "拟态有岚染变种（事件家族才没有）");

        // 数据表：拟态槽位与 mimic 走法一起写、时段必须 any。
        string json = System.IO.File.ReadAllText(DataPath());
        RejectsEdit(json, "\"id\": \"gz_mimic\", \"biome\": \"GroundZero\", \"slot\": \"mimic\"", "\"id\": \"gz_mimic\", \"biome\": \"GroundZero\", \"slot\": \"common\"", "mimic 走法放在普通槽位");
        RejectsEdit(json, "\"ability\": \"splinter_spray\", \"gait\": \"mimic\"", "\"ability\": \"splinter_spray\", \"gait\": \"infantry\"", "拟态槽位不写 mimic 走法");
        RejectsEdit(json, "\"id\": \"gz_mimic\", \"biome\": \"GroundZero\", \"slot\": \"mimic\", \"when\": \"any\"",
            "\"id\": \"gz_mimic\", \"biome\": \"GroundZero\", \"slot\": \"mimic\", \"when\": \"night\"", "拟态只在夜里出");
    }

    /// <summary>失物状态机全表：每个状态 × 每个事件；外加三条连续场景（送回调两次、捡回后撤离、落地后阵亡）。</summary>
    private static void MechanicLostTable()
    {
        BestiaryLostState n;
        foreach (BestiaryLostEvent e in (BestiaryLostEvent[])Enum.GetValues(typeof(BestiaryLostEvent)))
        {
            bool home = e == BestiaryLostEvent.Evacuated || e == BestiaryLostEvent.SceneChange || e == BestiaryLostEvent.PlayerDead || e == BestiaryLostEvent.ReturnCall;
            BestiaryLostAction a = BestiaryMechanicJudge.LostStep(BestiaryLostState.Held, e, out n);
            if (home) Check(a == BestiaryLostAction.SendBack && n == BestiaryLostState.Returned, "小偷身上 + " + e + " → 送回背包");
            else if (e == BestiaryLostEvent.ThiefDown || e == BestiaryLostEvent.ThiefRecalled) Check(a == BestiaryLostAction.Drop && n == BestiaryLostState.Ground, "小偷身上 + " + e + " → 落地标图");
            else Check(a == BestiaryLostAction.None && n == BestiaryLostState.Held, "小偷身上 + " + e + " → 不动");

            a = BestiaryMechanicJudge.LostStep(BestiaryLostState.Ground, e, out n);
            if (home) Check(a == BestiaryLostAction.SendBack && n == BestiaryLostState.Returned, "地上 + " + e + " → 送回背包");
            else if (e == BestiaryLostEvent.PickedUp) Check(a == BestiaryLostAction.Settle && n == BestiaryLostState.Recovered, "地上 + 捡起 → 捡回");
            else Check(a == BestiaryLostAction.None && n == BestiaryLostState.Ground, "地上 + " + e + " → 不动");

            foreach (BestiaryLostState end in new[] { BestiaryLostState.Recovered, BestiaryLostState.Returned, BestiaryLostState.None })
            {
                a = BestiaryMechanicJudge.LostStep(end, e, out n);
                Check(a == BestiaryLostAction.None && n == end, "结局 / 空状态再碰到 " + e + " 也不动: " + end);
            }
        }
        Check(BestiaryMechanicJudge.LostSettled(BestiaryLostState.Recovered) && BestiaryMechanicJudge.LostSettled(BestiaryLostState.Returned)
              && !BestiaryMechanicJudge.LostSettled(BestiaryLostState.Held) && !BestiaryMechanicJudge.LostSettled(BestiaryLostState.Ground), "只有捡回、送回是结局");

        int sends = 0;
        BestiaryLostState s = BestiaryLostState.Held;
        foreach (BestiaryLostEvent e in new[] { BestiaryLostEvent.ReturnCall, BestiaryLostEvent.ReturnCall, BestiaryLostEvent.Evacuated, BestiaryLostEvent.PlayerDead })
            if (BestiaryMechanicJudge.LostStep(s, e, out s) == BestiaryLostAction.SendBack) sends++;
        Check(sends == 1 && s == BestiaryLostState.Returned, "送回连调多次只送一份");

        sends = 0;
        int drops = 0, settles = 0;
        s = BestiaryLostState.Held;
        foreach (BestiaryLostEvent e in new[] { BestiaryLostEvent.ThiefDown, BestiaryLostEvent.ThiefRecalled, BestiaryLostEvent.PickedUp, BestiaryLostEvent.Evacuated, BestiaryLostEvent.SceneChange })
        {
            BestiaryLostAction a = BestiaryMechanicJudge.LostStep(s, e, out s);
            if (a == BestiaryLostAction.SendBack) sends++;
            if (a == BestiaryLostAction.Drop) drops++;
            if (a == BestiaryLostAction.Settle) settles++;
        }
        Check(drops == 1 && settles == 1 && sends == 0 && s == BestiaryLostState.Recovered, "打死小偷捡回后再撤离不会多出一份");

        s = BestiaryLostState.Held;
        BestiaryMechanicJudge.LostStep(s, BestiaryLostEvent.ThiefRecalled, out s);
        Check(BestiaryMechanicJudge.LostStep(s, BestiaryLostEvent.PlayerDead, out s) == BestiaryLostAction.SendBack && s == BestiaryLostState.Returned,
            "小偷被收回、东西落地后阵亡：送回背包（在死亡箱之前）");
    }
}
