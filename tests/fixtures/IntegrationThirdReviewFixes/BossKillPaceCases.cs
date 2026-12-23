using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BossRush;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    // 替身：只记录进来的伤害再打对折，插入点与跳转来自生产补丁；减多少由 BestiaryRules 的 BossKillPaceTests 跑。
    internal static class BossKillPace
    {
        internal static readonly List<float> Seen = new List<float>();
        internal static float Shape(Health health, ref DamageInfo info, float damage)
        {
            Seen.Add(damage);
            return damage * 0.5f;
        }
    }
}

/// <summary>按预定时长减伤插在官方 Hurt 里的位置：暴击与护甲之后、弹数字之前；和另外两个改写同装时各种顺序都对。</summary>
internal static class BossKillPaceCases
{
    private static int checks;
    private static void Check(bool value, string message) { if (!value) throw new Exception("FAIL BossKillPace: " + message); checks++; }
    private static void Near(float actual, float expected, string message) { Check(Math.Abs(actual - expected) < 0.01f, message + " got=" + actual + " expected=" + expected); }

    private static float Hit(DamageInfo info, float armor, out List<string> pops, out float seen)
    {
        LevelManager.Rule = new RuleData();
        LevelManager.Instance = new LevelManager();
        Health.OnDead = null;
        float final = -1f;
        Health.OnHurt = (h, hurt) => final = hurt.finalDamage;
        var owner = new CharacterMainControl { IsMainCharacter = false };
        var health = new GameObject().AddComponent<Health>();
        health.CurrentHealth = 100000f; health.Owner = owner; health.team = Teams.wolf; health.Hidden = false;
        health.BodyArmor = health.HeadArmor = armor;
        health.Resistance[ElementTypes.physics] = 0.8f;
        PopText.instance = new PopText();
        PopText.Shown.Clear();
        BossKillPace.Seen.Clear();
        health.Hurt(info);
        PopText.instance = null;
        pops = new List<string>(PopText.Shown);
        seen = BossKillPace.Seen.Count == 1 ? BossKillPace.Seen[0] : float.NaN;
        return final;
    }

    internal static void Run()
    {
        var orders = new[]
        {
            new[] { typeof(BossKillPacePatch) },
            new[] { typeof(BossKillPacePatch), typeof(SetBonusDamageObservation), typeof(ZombieModeHealthHurtDamagePatch) },
            new[] { typeof(ZombieModeHealthHurtDamagePatch), typeof(SetBonusDamageObservation), typeof(BossKillPacePatch) }
        };
        foreach (Type[] order in orders)
        {
            var harmony = new Harmony("bossrush.kill-pace-fixture");
            try
            {
                foreach (Type type in order) harmony.CreateClassProcessor(type).Patch();
                List<string> pops; float seen;
                var hit = new DamageInfo(null) { damageValue = 100f, critDamageFactor = 3f, critRate = 1f, armorPiercing = 0f };
                hit.AddElementFactor(ElementTypes.physics, 1f);
                float final = Hit(hit, 2f, out pops, out seen);
                Near(seen, 150f, "看到的是乘完暴击与护甲的伤害");
                Near(final, 60f, "减伤后照样乘元素抗性");
                Check(pops.Count == 1 && pops[0] == 60f.ToString("F1"), "跳出来的数字就是真掉的血：" + string.Join(",", pops.ToArray()));
                var raw = new DamageInfo(null) { damageValue = 100f, ignoreArmor = true };
                Near(Hit(raw, 6f, out pops, out seen), 40f, "不吃护甲的是跳过来的，也不能绕开；没写元素按物理");
                Near(seen, 100f, "不吃护甲时原样进来");
            }
            finally { harmony.UnpatchAll(harmony.Id); }
        }
        // 官方改了这一段就拒绝安装，不能装上却没减
        var il = PatchProcessor.GetOriginalInstructions(typeof(Health).GetMethod("Hurt"), (ILGenerator)null).ToList();
        var broken = il.Where(c => !(c.opcode == OpCodes.Ldfld && Equals(c.operand, AccessTools.Field(typeof(DamageInfo), "elementFactors")))).ToList();
        bool rejected = false;
        try { BossKillPacePatch.Inject(broken).ToList(); } catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "对不上的官方代码拒绝安装");
        Console.WriteLine("PASS BossKillPace: " + checks + " assertions, honest damage numbers, three transpiler orders");
    }
}
