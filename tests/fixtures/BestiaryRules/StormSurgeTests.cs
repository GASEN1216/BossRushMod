using System;
using System.Collections.Generic;
using System.IO;
using BossRush;

// P6 岚潮：翻转判据（三种击杀与同一帧）、岚染比例与数值、官方杂兵门槛公式、官方 Boss、单次扣扳机保险、岚染词条、上限与预算、风痕。
// 全部调生产里的 Bestiary/StormSurge/StormSurgeRules.cs（纯函数），不另写一份算法。
internal static partial class Program
{
    private static void StormSurgeTests()
    {
        StormFlipJudge();
        StormRatios();
        StormNumbers();
        StormGruntFormula();
        StormBossAndInsurance();
        StormAffixes();
        StormCapsAndWindscar();
    }

    private const string Boss = StormSurgeRules.FlipBossNameKey, Zone = StormSurgeRules.FlipMainScene;

    /// <summary>
    /// 按官方 Health.Hurt 的派发顺序模拟一下伤害：致命一击先发死亡（前缀里判翻转），之后才发受伤事件（记「打伤过」）。
    /// 返回致命那一下的判据；非致命只记账、返回 null。
    /// </summary>
    private static StormFlipVerdict? Hit(StormHurtMemory memory, int id, bool playerSide, bool lethal, bool playerAlive = true)
    {
        StormFlipVerdict? verdict = null;
        if (lethal) verdict = StormSurgeRules.JudgeFlip(0, Boss, Zone, playerAlive, playerAlive, playerSide, memory.HurtBefore(id));
        memory.Record(id, playerSide);
        return verdict;
    }

    private static void StormFlipJudge()
    {
        var m = new StormHurtMemory();
        // 1. 主角一枪打死：记录里还没有这一下，靠 dmgInfo 本身。
        Check(Hit(m, 1, true, true) == StormFlipVerdict.Flip, "主角一枪打死口口口口 → 翻");
        // 2. 随从一枪打死（IsPlayerSideAttack 对遗种巢随从为真）。
        m.Clear();
        Check(Hit(m, 2, true, true) == StormFlipVerdict.Flip, "随从一枪打死 → 翻");
        // 3. 主角打伤过，之后被别的怪抢走最后一击。
        m.Clear();
        Check(Hit(m, 3, true, false) == null, "主角打伤（不致命）只记账");
        Check(Hit(m, 3, false, false) == null, "怪打它（不致命）不记");
        Check(Hit(m, 3, false, true) == StormFlipVerdict.Flip, "主角打伤过、怪抢了最后一击 → 翻");
        // 4. 只有怪打过它。
        m.Clear();
        Hit(m, 4, false, false);
        Check(Hit(m, 4, false, true) == StormFlipVerdict.NotPlayerSide, "只有怪打过、怪打死 → 不翻");
        // 5. 离开地图清空：上一张图的「打伤过」不带过来。
        Hit(m, 5, true, false);
        m.Clear();
        Check(m.Count == 0 && Hit(m, 5, false, true) == StormFlipVerdict.NotPlayerSide, "清空后不再认上一趟的打伤");
        // 6. 同一帧：前缀跑的那一刻主角已经倒下的不算；主角后倒（前缀时还活着）的算。
        m.Clear();
        Check(Hit(m, 6, true, true, false) == StormFlipVerdict.PlayerDown, "同一帧主角先倒 → 不翻");
        m.Clear();
        Check(Hit(m, 7, true, true, true) == StormFlipVerdict.Flip, "同一帧口口口口先倒、主角随后倒 → 翻（判的时候主角还活着）");
        // 7. 认哪只、在哪、什么时候。
        Check(StormSurgeRules.JudgeFlip(0, "Cname_IslandBoss", Zone, true, true, true, false) == StormFlipVerdict.NotStormBoss, "Island 那只口口口口不算");
        Check(StormSurgeRules.JudgeFlip(0, Boss, StormSurgeRules.RiftMainScene, true, true, true, false) == StormFlipVerdict.WrongMap, "裂谷挂着同一个 preset，排除");
        Check(StormSurgeRules.JudgeFlip(0, Boss, "Level_StormZone_B0", true, true, true, false) == StormFlipVerdict.WrongMap, "按主场景认，不按子场景");
        Check(StormSurgeRules.JudgeFlip(0, Boss, Zone, true, false, true, false) == StormFlipVerdict.NotNormalRaid, "模式占图 / 不是正常出击 → 不翻");
        Check(StormSurgeRules.JudgeFlip(1, Boss, Zone, true, true, true, true) == StormFlipVerdict.AlreadyFlipped, "已经是 1 不再翻");
        Check(StormSurgeRules.JudgeFlip(0, null, Zone, true, true, true, true) == StormFlipVerdict.NotStormBoss, "没有名字键 → 不翻");
    }

    private static void StormRatios()
    {
        BestiaryCatalogData parsed;
        string error;
        Check(BestiaryCatalog.TryParse(File.ReadAllText(DataPath()), out parsed, out error), "数据表能解析: " + error);
        BestiaryStormRatios r = parsed.StormRatios;
        Check(Math.Abs(r.Clear - 0.3f) < 1e-6 && Math.Abs(r.Wet - 0.5f) < 1e-6 && r.Storm == 1f, "岚染比例：晴三成、雨雪五成、暴风全是");
        Check(StormSurgeRules.StormChance(BestiaryRules.WeatherOf(0), r) == r.Clear && StormSurgeRules.StormChance(BestiaryRules.WeatherOf(1), r) == r.Clear,
            "晴、多云按晴");
        Check(StormSurgeRules.StormChance(BestiaryRules.WeatherOf(2), r) == r.Wet && StormSurgeRules.StormChance(BestiaryRules.WeatherOf(22), r) == r.Wet,
            "雨、雪按雨雪");
        Check(StormSurgeRules.StormChance(BestiaryRules.WeatherOf(3), r) == 1f && StormSurgeRules.StormChance(BestiaryRules.WeatherOf(4), r) == 1f,
            "两档暴风全是岚染（风暴区强制暴风 II）");
        Check(StormSurgeRules.StormChance(BestiaryWeather.Any, r) == r.Clear, "读不到天气按晴");
        // 范围钉：越界的数据表过不了结构校验。
        BestiaryCatalogData bad = BestiaryCatalog.BuiltIn();
        bad.StormRatios.Clear = 0.6f;
        Check(BestiaryCatalog.Validate(bad) != null, "晴天比例越界 → 校验拒绝");
        bad = BestiaryCatalog.BuiltIn();
        bad.StormRatios.Storm = 0.9f;
        Check(BestiaryCatalog.Validate(bad) != null, "暴风不是全岚染 → 校验拒绝");
        // 掷：翻转前恒否；巢穴主全部岚化；手下跟领队；代刷不另掷。
        Check(!StormSurgeRules.IsStorm(false, BestiarySlot.Common, false, false, false, 1f, 0f), "翻转前不出岚染");
        Check(!StormSurgeRules.IsStorm(false, BestiarySlot.Lair, false, false, false, 1f, 0f), "翻转前巢穴主不岚化");
        Check(StormSurgeRules.IsStorm(true, BestiarySlot.Lair, false, false, false, 0f, 0.99f), "翻转后巢穴主全部岚化");
        Check(StormSurgeRules.IsStorm(true, BestiarySlot.Common, false, true, true, 0f, 0.99f), "岚染精英的手下跟着是岚染");
        Check(!StormSurgeRules.IsStorm(true, BestiarySlot.Common, false, true, false, 1f, 0f), "本体精英的手下是本体");
        Check(!StormSurgeRules.IsStorm(true, BestiarySlot.Common, true, false, false, 1f, 0f), "代刷出来的不另掷");
        Check(!StormSurgeRules.IsStorm(true, BestiarySlot.Event, false, false, false, 1f, 0f)
            && StormSurgeRules.IsStorm(true, BestiarySlot.Common, false, false, false, 1f, 0f), "赤月夜家族、斥候无人机（Event 槽位）暴风天也不出岚染，同样条件的普通家族出");
        Check(StormSurgeRules.IsStorm(true, BestiarySlot.Common, false, false, false, 0.3f, 0.29f)
            && !StormSurgeRules.IsStorm(true, BestiarySlot.Common, false, false, false, 0.3f, 0.3f), "按概率掷");
        int hits = 0;
        for (int i = 0; i < 20000; i++) if (StormSurgeRules.Roll(12345, i) < r.Clear) hits++;
        Check(Math.Abs(hits / 20000f - r.Clear) < 0.02f, "掷点分布接近三成: " + hits);
    }

    private static void StormNumbers()
    {
        Check(StormSurgeTuning.LifeFactor == 1f, "现行生命系数 1.0");
        Check(StormSurgeRules.StormHealth(BestiarySlot.Common, 1f) == 900f, "岚染普通 900");
        Check(Math.Abs(StormSurgeRules.StormHealth(BestiarySlot.Night, 1f) - 990f) < 0.01f
            && Math.Abs(StormSurgeRules.StormHealth(BestiarySlot.Weather, 1f) - 990f) < 0.01f, "夜行、天气 990");
        Check(Math.Abs(StormSurgeRules.StormHealth(BestiarySlot.Rare, 1f) - 720f) < 0.01f, "稀有 720");
        Check(StormSurgeRules.StormHealth(BestiarySlot.Elite, 1f) == 1800f, "精英 1800");
        Check(Math.Abs(StormSurgeRules.StormHealth(BestiarySlot.Common, 1.2f) - 1080f) < 0.01f, "生命系数只乘最后的生命");
        Check(StormSurgeRules.StormHealth(BestiarySlot.Common, 0f) == 900f, "系数非法按 1");
        Check(StormSurgeRules.StormDamage == 2.2f, "岚染伤害倍率 2.2（风暴区基准 1.1 的两倍）");
        // 经验：零号区拾荒雏鸭（拾荒者 45 × 0.6 = 27）抬到 900：900 ÷ 2 ÷ 27 × 0.73 ≈ 12.2；不随生命系数变。
        float e = StormSurgeRules.StormExpFactor(900f, 27f, 1f);
        Check(Math.Abs(e - 900f / 54f * 0.73f) < 1e-3f, "岚染经验系数: " + e);
        Check(Math.Abs(StormSurgeRules.StormExpFactor(1080f, 27f, 1.2f) - e) < 1e-3f, "经验不跟着生命系数变");
        Check(StormSurgeRules.StormExpFactor(900f, 2000f, 1f) == 1f, "经验不低于原值");
        Check(Math.Abs(BestiaryLairRules.HealthOf(5, true, 1f) - 12000f) < 0.01f, "风暴区巢穴主岚化 4000 × 3 = 12000");
        Check(Math.Abs(BestiaryLairRules.HealthOf(5, true, 1.5f) - 18000f) < 0.01f, "岚化跟着生命系数");
        Check(BestiaryLairRules.HealthOf(5, false, 1.5f) == 4000f, "翻转前的巢穴主不乘系数");
    }

    private static void StormGruntFormula()
    {
        // 计划 6.1 表（官方底模，门槛 250、保底 225、再 ×2）：生命 × 倍率 → 最终生命、伤害乘数、经验（表里经验截到两位小数）。
        // ×2 这一档现在给百兽志本体与 Mod 图守备队；原版七图的官方杂兵 2026-12-20 改经典模式（OfficialGruntExpert = 1），生命是表里的一半。
        var rows = new[]
        {
            new { Name = "低配拾荒者", H = 35f, Mul = 0.82f, M = 8, Final = 616f, Dmg = 1.3f, Exp = 6.4f },
            new { Name = "拾荒者", H = 45f, Mul = 0.9f, M = 6, Final = 594f, Dmg = 1.3f, Exp = 4.8f },
            new { Name = "狼（近战 1.0）", H = 40f, Mul = 1f, M = 6, Final = 528f, Dmg = 1.3f, Exp = 4.8f },
            new { Name = "暴走拾荒者（近战 1.0）", H = 60f, Mul = 1f, M = 4, Final = 528f, Dmg = 1.3f, Exp = 3.2f },
            new { Name = "农场镇拾荒者", H = 55f, Mul = 1.1f, M = 4, Final = 484f, Dmg = 1.3f, Exp = 3.2f },
            new { Name = "丧尸（近战没设，按 1.0）", H = 70f, Mul = 1f, M = 3, Final = 462f, Dmg = 1.3f, Exp = 2.4f },
            new { Name = "机械蜘蛛", H = 75f, Mul = 1.2f, M = 2, Final = 450f, Dmg = 1.3f, Exp = 2.18f },
            new { Name = "风暴区雇佣兵", H = 94f, Mul = 1.1f, M = 2, Final = 450f, Dmg = 1.3f, Exp = 1.74f },
            new { Name = "37 号雇佣兵", H = 110f, Mul = 1.3f, M = 1, Final = 450f, Dmg = 1f, Exp = 1.49f },
            new { Name = "风暴区冰狼（近战 1.5）", H = 107f, Mul = 1.5f, M = 1, Final = 450f, Dmg = 1f, Exp = 1.53f },
        };
        foreach (var r in rows)
        {
            StormGruntBuff b = StormSurgeRules.GruntBuff(r.H, r.Mul, 1f);
            Check(b.M == r.M, r.Name + " m=" + b.M);
            Check(Math.Abs(b.Health - r.Final) < 0.5f, r.Name + " 最终生命 " + b.Health);
            Check(Math.Abs(b.HealthFactor * r.H - b.Health) < 0.01f, r.Name + " 生命系数自洽");
            Check(Math.Abs(b.DamageFactor - r.Dmg) < 1e-4f, r.Name + " 伤害乘数 " + b.DamageFactor);
            Check(b.ExpFactor >= r.Exp - 1e-4f && b.ExpFactor < r.Exp + 0.011f, r.Name + " 经验 " + b.ExpFactor);
            Check(b.Health >= 450f && b.Health <= 616f, r.Name + " 落在 450–616");
            StormGruntBuff o = StormSurgeRules.GruntBuff(r.H, r.Mul, 1f, StormSurgeRules.OfficialGruntExpert);
            Check(o.M == b.M && Math.Abs(o.Health - r.Final * 0.5f) < 0.5f && Math.Abs(o.HealthFactor * r.H - o.Health) < 0.01f,
                r.Name + " 原版图官方杂兵是一半（经典模式）: " + o.Health);
            Check(o.DamageFactor == b.DamageFactor && o.ExpFactor == b.ExpFactor, r.Name + " 原版图官方杂兵伤害与经验不跟专家系数");
            Check(o.Health >= 225f && o.Health <= 308f, r.Name + " 原版图官方杂兵落在 225–308");
        }
        Check(StormSurgeRules.OfficialGruntExpert == 1f && StormSurgeRules.GruntExpert == 2f, "原版图官方杂兵 ×1、百兽志本体与守备队 ×2");
        Check(StormSurgeRules.GruntBuff(45f, 0.9f, 1f, 0f).Health == StormSurgeRules.GruntBuff(45f, 0.9f, 1f).Health, "专家系数不合法按 ×2");
        // 生命系数只乘最后的生命：m、保底、伤害、经验都不动。
        StormGruntBuff a = StormSurgeRules.GruntBuff(45f, 0.9f, 1f), c = StormSurgeRules.GruntBuff(45f, 0.9f, 1.5f);
        Check(a.M == c.M && a.DamageFactor == c.DamageFactor && a.ExpFactor == c.ExpFactor && Math.Abs(c.Health - a.Health * 1.5f) < 0.01f,
            "生命系数不让 m 跳档");
        // 强度够门槛的（m = 0）：伤害、经验不变；生命仍按保底 225 再 ×2。
        StormGruntBuff strong = StormSurgeRules.GruntBuff(300f, 1f, 1f);
        Check(strong.M == 0 && strong.DamageFactor == 1f && strong.ExpFactor == 1f && strong.Health == 600f, "强度够门槛的只 ×2");
        StormGruntBuff edge = StormSurgeRules.GruntBuff(50f, 1f, 1f);
        Check(edge.M == 5, "整除边界不掉档（强度 50 → m = 5）");
        Check(StormSurgeRules.GruntBuff(0f, 1f, 1f).HealthFactor == 1f, "生命为 0 不改");
        Check(Math.Abs(StormSurgeRules.GruntBuff(45f, 0.9f, 1f).Health * StormSurgeRules.NativeEliteFactor - 1188f) < 0.5f, "本体精英公式算完再 ×2");
        // 玩家旋钮「岚潮外溢：原版地图敌人加强」（2026-12-20）：只收回多出来的部分，100% 照旧、0 回到原版、中间线性，超出 0–1 夹回。
        StormGruntBuff gz = StormSurgeRules.GruntBuff(35f, 0.82f, 1f, StormSurgeRules.OfficialGruntExpert);
        Check(StormSurgeRules.Blend(gz.HealthFactor, 1f) == gz.HealthFactor && Math.Abs(gz.Health - 308f) < 0.5f, "旋钮 100%：零号区拾荒者照旧 308");
        Check(StormSurgeRules.Blend(gz.HealthFactor, 0f) == 1f && StormSurgeRules.Blend(gz.DamageFactor, 0f) == 1f && StormSurgeRules.Blend(gz.ExpFactor, 0f) == 1f,
            "旋钮 0：生命、伤害、经验都回到原版");
        Check(Math.Abs(35f * StormSurgeRules.Blend(gz.HealthFactor, 0.5f) - 171.5f) < 0.5f, "旋钮 50%：35 → 308 的一半，约 172");
        Check(StormSurgeRules.Blend(1.3f, 2f) == 1.3f && StormSurgeRules.Blend(1.3f, -1f) == 1f && StormSurgeRules.Blend(1.3f, float.NaN) == 1f, "旋钮超出 0–1 夹回");
        Check(StormSurgeRules.Blend(0f, 0f) == 0f, "倍率不合法原样返回，由写入处拦下");
        StormBossBuff warden = StormSurgeRules.BossBuff(135f, 1f, 1f);
        Check(Math.Abs(135f * StormSurgeRules.Blend(warden.Health / 135f, 0.25f) - 573.75f) < 0.5f, "区域首领 ×14 在 25% 时是 ×4.25");
    }

    private static void StormBossAndInsurance()
    {
        StormBossBuff k = StormSurgeRules.BossBuff(792f, 1f, 1f);
        Check(Math.Abs(k.Health - 11088f) < 0.5f && Math.Abs(k.DamageTarget - 1.3f) < 1e-5f && k.Insured && k.ExpFactor == 2f, "口口口口 792 → 11088（×14）、×1.3 套保险、经验 ×2");
        Check(Math.Abs(StormSurgeRules.BossBuff(135f, 1f, 1f).Health - 1890f) < 0.5f, "典狱长 135 → 1890");
        Check(Math.Abs(StormSurgeRules.BossBuff(800f, 1f, 1f).Health - 11200f) < 0.5f, "艾力克斯 800 → 11200");
        Check(StormSurgeRules.BossHealthFactor == MapBossRules.ModHeadHealthFactor, "官方 Boss 与天空岛、望月川头目同一个倍数 ×14");
        StormBossBuff arcade = StormSurgeRules.BossBuff(300f, 12f, 1f);
        Check(!arcade.Insured && Math.Abs(arcade.DamageTarget - 13.8f) < 1e-4f, "暴走街机（×12）×1.15、不套保险");
        StormBossBuff barricade = StormSurgeRules.BossBuff(300f, 3f, 1f);
        Check(!barricade.Insured && Math.Abs(barricade.DamageTarget - 3.45f) < 1e-4f, "路障（×3）×1.15、不套保险");
        Check(Math.Abs(StormSurgeRules.BossBuff(792f, 1f, 0.5f).Health - 5544f) < 0.5f, "官方 Boss ×14 跟着生命系数");

        // 护甲公式：伤害 × 2 ÷ (护甲 − 穿甲 + 2)。
        Check(Math.Abs(StormSurgeRules.ArmorFactor(6f, 0f) - 0.25f) < 1e-6f, "6 级甲对穿甲 0 吃 25%");
        Check(Math.Abs(StormSurgeRules.ArmorFactor(6f, 3f) - 0.4f) < 1e-6f, "穿甲 3 吃 40%");
        Check(StormSurgeRules.ArmorFactor(6f, 9f) == 1f, "穿甲超过护甲全吃");
        // 霰弹：整发 55、8 颗弹丸、单发、暴击 1.5、穿甲 1+2：一次扣扳机（角色倍率 1）= 55 × 1.5 × 0.4 = 33。
        var shotgun = new StormTriggerPull { GunDamage = 55f, BulletDamageMultiplier = 1f, ShotCount = 8, BurstCount = 1, CritDamageFactor = 1.5f, ArmorPiercing = 3f };
        float pull = StormSurgeRules.PullDamagePerMultiplier(shotgun, 1f);
        Check(Math.Abs(pull - 33f) < 1e-3f, "霰弹一次扣扳机算全部弹丸与暴击: " + pull);
        float insured = StormSurgeRules.InsuredMultiplier(0.5f, 2.2f, pull);
        Check(insured >= 0.5f && insured < 2.2f && Math.Abs(pull * insured - StormSurgeRules.InsuranceCap) < 1e-3f, "岚染霰弹被压到一次扣扳机刚好 20: " + insured);
        Check(StormSurgeRules.InsuredMultiplier(1f, 2.2f, pull) == 1f, "原版倍率 1 时一发已过线：压回原版、不再往下压");
        // 点射三发 + 子弹爆炸都算进这一下。
        var burst = new StormTriggerPull { GunDamage = 16f, ShotCount = 1, BurstCount = 3, CritDamageFactor = 1f, ArmorPiercing = 0f, ExplosionDamage = 2f };
        Check(Math.Abs(StormSurgeRules.PullDamagePerMultiplier(burst, 1f) - (3 * 16f * 0.25f + 3 * 2f)) < 1e-3f, "点射与爆炸都算进一次扣扳机");
        burst.ShotCount = 4;
        Check(Math.Abs(StormSurgeRules.PullDamagePerMultiplier(burst, 1f) - (3 * 16f * 0.25f + 3 * 4 * 2f)) < 1e-3f,
            "官方每颗弹丸保留爆炸全值，只有直接命中伤害分给弹丸");
        // 只压加上去的部分：原倍率本来就过线的不往下压。
        Check(StormSurgeRules.InsuredMultiplier(1.5f, 2.2f, 20f) == 1.5f, "压完不低于原版倍率");
        Check(StormSurgeRules.InsuredMultiplier(1f, 2.2f, 1f) == 2.2f, "没过线不压");
        Check(StormSurgeRules.InsuredMultiplier(1f, 2.2f, 0f) == 2.2f, "读不到枪（近战）不套");
        Check(StormSurgeRules.InsuranceCap == 20f, "线是主角基础生命 40 的一半");
        // 计划 6.1 的反例：AK-47 普通弹（16，穿甲 +1）× 2.2 = 35.2，过 6 级甲约 10，不压。
        var ak = new StormTriggerPull { GunDamage = 16f, ShotCount = 1, BurstCount = 1, CritDamageFactor = 1f, ArmorPiercing = 1f };
        Check(StormSurgeRules.InsuredMultiplier(0.9f, 2.2f, StormSurgeRules.PullDamagePerMultiplier(ak, 1f)) == 2.2f, "AK 普通弹不被压");
    }

    private static void StormAffixes()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (BestiaryAbility a in StormSurgeRules.Affixes)
        {
            Check(BestiaryAbilityRules.Validate(a) == null, "岚染词条过招式校验: " + a.Id + " " + BestiaryAbilityRules.Validate(a));
            Check(ids.Add(a.Id) && BestiaryAbilityRules.Find(a.Id) == null, "词条 id 唯一、不进家族招式表: " + a.Id);
            Check(a.Style != BestiaryFxStyle.Aurora && a.Style != BestiaryFxStyle.Spark, "外观是暖灰雾气加鎏金，不用冷色: " + a.Id);
        }
        Check(StormSurgeRules.Affixes.Length == 5, "词条池五条：雷爆遗骸、风刃、导电护壳、疾风步、招雷");
        BestiaryAbility frenzy = new BestiaryAbility { Id = "x", Kind = BestiaryAbilityKind.Frenzy };
        BestiaryAbility rush = new BestiaryAbility { Id = "y", Kind = BestiaryAbilityKind.Rush };
        BestiaryAbility deathStrike = new BestiaryAbility { Id = "z", Kind = BestiaryAbilityKind.Strike, Trigger = BestiaryAbilityTrigger.Death };
        var seen = new HashSet<int>();
        for (int i = 0; i < 400; i++)
        {
            int pick = StormSurgeRules.PickAffix(null, 99, i);
            Check(pick >= 0 && pick < StormSurgeRules.Affixes.Length, "没有家族招式时随便抽");
            seen.Add(pick);
            BestiaryAbility f = StormSurgeRules.AffixAt(StormSurgeRules.PickAffix(frenzy, 99, i));
            Check(f != null && f.Kind != BestiaryAbilityKind.Frenzy, "家族会狂暴的不抽疾风步");
            BestiaryAbility r = StormSurgeRules.AffixAt(StormSurgeRules.PickAffix(rush, 99, i));
            Check(r != null && r.Kind != BestiaryAbilityKind.Frenzy, "家族会扑击的不抽疾风步");
            BestiaryAbility d = StormSurgeRules.AffixAt(StormSurgeRules.PickAffix(deathStrike, 99, i));
            Check(d != null && d.Trigger != BestiaryAbilityTrigger.Death, "家族有亡语的不抽雷爆遗骸");
        }
        Check(seen.Count == StormSurgeRules.Affixes.Length, "五条都抽得到");
        Check(StormSurgeRules.AffixAt(-1) == null && StormSurgeRules.AffixAt(99) == null, "越界下标没有词条");
    }

    private static void StormCapsAndWindscar()
    {
        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        foreach (BestiaryBiome b in data.Biomes)
        {
            if (!b.Wired) continue;
            int before = StormSurgeRules.AliveCapOf(b, false), after = StormSurgeRules.AliveCapOf(b, true);
            Check(before == BestiaryRules.AliveCapOf(b), "翻转前同时在场照旧: " + b.Id);
            Check(after == before + (b.Id == "StormZone" ? 3 : 2) && after <= BestiaryCatalog.MaxAliveCap, "岚潮后各图 +2、风暴区 +3，不超过 12: " + b.Id);
            Check(StormSurgeRules.LootBudgetOf(b, false) == 999 && StormSurgeRules.LootBudgetOf(b, true) == 999,
                "每只都掉箱：掉落预算岚潮前后都是 999（2026-12-19）: " + b.Id);
        }
        BestiaryCatalogData bad = BestiaryCatalog.BuiltIn();
        bad.BiomeForScene("Level_StormZone_Main").SurgeAliveBonus = 5;
        Check(BestiaryCatalog.Validate(bad) != null, "岚潮加成超过硬顶 → 校验拒绝");
        bad = BestiaryCatalog.BuiltIn();
        bad.BiomeForScene("Level_GroundZero_Main").SurgeLootBudget = 998;
        Check(BestiaryCatalog.Validate(bad) != null, "岚潮后掉落预算比翻转前少 → 校验拒绝");

        // 加强认哪些图：七张白名单，挑战图、区域 Z、裂谷、囚禁之所、没上线的图都不加强。
        Check(StormSurgeRules.BuffMainScenes.Length == 7, "白名单七张");
        foreach (string s in new[] { "Level_GroundZero_Main", "Level_HiddenWarehouse_Main", "Level_Farm_Main", "Level_JLab_Main",
            "Level_SnowMilitaryBase_Main", "Level_SnowMilitaryBase_ColdStorage_Main", "Level_StormZone_Main" })
            Check(StormSurgeRules.IsBuffScene(s), "加强: " + s);
        foreach (string s in new[] { StormSurgeRules.RiftMainScene, "Level_Desert_Main", "Level_DemoChallenge_Main", "Level_SurivalChallenge", "Base_SceneV2", null, "" })
            Check(!StormSurgeRules.IsBuffScene(s), "不加强: " + s);
        Check(StormSurgeRules.ShouldBuff(true, true, "Level_Farm_Main") && !StormSurgeRules.ShouldBuff(false, true, "Level_Farm_Main")
            && !StormSurgeRules.ShouldBuff(true, false, "Level_Farm_Main"), "加强只在岚潮后、正常出击");

        Check(StormSurgeRules.WindscarDue(true, BestiaryWeather.Storm, 0), "岚潮后暴风天出风痕");
        Check(!StormSurgeRules.WindscarDue(false, BestiaryWeather.Storm, 0) && !StormSurgeRules.WindscarDue(true, BestiaryWeather.Wet, 0)
            && !StormSurgeRules.WindscarDue(true, BestiaryWeather.Storm, 1), "翻转前、不是暴风、这趟出过都不出");
        Check(StormSurgeRules.WindscarHealthOf(1f) == 1800f && StormSurgeRules.WindscarHealthOf(1.5f) == 2700f, "风痕 1800，跟着生命系数");

        // PC2：风痕按群系借招、换色。风暴区与没接的群系用自己的裂风；别的图借本群系一个家族的招（不是巢穴主、不是赤月夜家族）。
        Check(StormSurgeRules.WindscarAbilityFor("StormZone") == StormSurgeRules.WindscarOwnAbility
              && StormSurgeRules.WindscarAbilityFor("Nowhere") == StormSurgeRules.WindscarOwnAbility
              && StormSurgeRules.WindscarAbilityFor(null) == StormSurgeRules.WindscarOwnAbility, "风暴区与没接的群系用裂风");
        Check(BestiaryAbilityRules.Find(StormSurgeRules.WindscarOwnAbility) != null, "裂风在招式表里");
        var lent = new HashSet<string>();
        float tr, tg, tb;
        foreach (BestiaryBiome biome in data.Biomes)
        {
            if (!biome.Wired) continue;
            string ability = StormSurgeRules.WindscarAbilityFor(biome.Id);
            Check(BestiaryAbilityRules.Find(ability) != null, "风痕借的招在招式表里: " + biome.Id + " " + ability);
            StormSurgeRules.WindscarTint(biome.Id, out tr, out tg, out tb);
            Check(tr > 0f && tr <= 1f && tg > 0f && tg <= 1f && tb > 0f && tb <= 1f, "风痕的换色在 0..1: " + biome.Id);
            if (biome.Id == "StormZone") continue;
            Check(ability != StormSurgeRules.WindscarOwnAbility && lent.Add(ability), "别的图各借一招、不重样: " + biome.Id);
            BestiaryFamily owner = data.Families.Find(f => f.Ability == ability);
            Check(owner != null && owner.Biome == biome.Id && owner.Slot != BestiarySlot.Lair && owner.Slot != BestiarySlot.Event,
                "借的是本群系普通家族的招（不是巢穴主、不是事件家族）: " + biome.Id + " " + ability);
        }
        StormSurgeRules.WindscarTint("Nowhere", out tr, out tg, out tb);
        Check(tr == 1f && tg == 1f && tb == 1f, "没接的群系不换色");
        BestiaryFamily ws = data.Family(StormSurgeRules.WindscarId);
        BestiaryFamily copy = ws != null ? ws.WithAbility("gold_glare") : null;
        Check(copy != null && !ReferenceEquals(copy, ws) && copy.Ability == "gold_glare" && ws.Ability == StormSurgeRules.WindscarOwnAbility
              && copy.Id == ws.Id && copy.Body == ws.Body, "换招是副本，原件不动");
    }
}
