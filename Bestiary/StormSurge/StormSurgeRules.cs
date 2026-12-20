// ============================================================================
// StormSurgeRules.cs - 岚潮外溢（P6）的纯判据：翻转、岚染比例与数值、官方杂兵 / 官方 Boss 加强、单次扣扳机保险、岚染词条、风痕
// ============================================================================
// 计划 6.1（Q1、Q2、Q25、Q27–Q33、Q41）。全部是纯函数，不碰 UnityEngine：回归 BestiaryRules 夹具直接编译本文件逐条核对。
// 运行时三处落点各自只调这里：
//   翻转      StormSurgeRuntime.OnCharacterDead（官方 CharacterMainControl.OnDead 前缀转进来）→ JudgeFlip → BestiaryLedger.TryFlipWorldStage
//   岚染      BestiaryRaid.Spawn → StormSurgeVariants.Tune / OnCreated（比例、生命、伤害、经验、保险、词条）
//   官方加强  StormSurgeBuff（新开的写入点：CharacterSpawnerRoot.AddCreatedCharacter 后置）→ GruntBuff；官方 Boss 由 P10 调 BossBuff
// 「岚潮生命系数」只有 StormSurgeTuning.LifeFactor 一个数，只乘最后得出的生命（五处：岚染各槽、杂兵公式最后的专家系数、巢穴主岚化 ×3、官方 Boss ×14、
//   6.11 本 Mod Boss 表），不改门槛与保底（改门槛会让 m 跳档）。翻转前的巢穴主不乘。
// 岚染词条池（雷爆遗骸 / 风刃 / 导电护壳 / 疾风步 / 招雷）是百兽志自己的招式表，不进共享变异系统（AGENTS.md §4.11）。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>岚潮整体只留的一个旋钮（计划 6.1「岚潮生命系数」）。不进 ModConfig：实机读击杀秒数后由开发者改这一个数。
    /// 玩家侧另有一个只管原版七张图官方敌人的旋钮（StormSurgeStrengthConfig，经 StormSurgeRules.Blend 收回加强）。</summary>
    internal static class StormSurgeTuning
    {
        /// <summary>现在的数对应参考玩家重铸到一半、专家模式的击杀秒数；整体偏离一成以上再按比例调。</summary>
        internal const float LifeFactor = 1f;
    }

    /// <summary>翻转判据的结论（夹具逐条钉）。</summary>
    internal enum StormFlipVerdict
    {
        Flip = 0,
        /// <summary>世界已经是 1（只写一次 0 → 1）。</summary>
        AlreadyFlipped,
        /// <summary>不是风暴区那只口口口口（名字键不是 Cname_StormBoss5）。</summary>
        NotStormBoss,
        /// <summary>主场景不是风暴区（裂谷 Level_StormPast_Main 也挂着同一个 preset，排除）。</summary>
        WrongMap,
        /// <summary>主角已经倒下（同一帧主角先倒、前缀跑时主角已死，不算）。</summary>
        PlayerDown,
        /// <summary>不是正常出击（FieldAdventureSupport.TryGetRaid 不成立：模式占图、加载中等）。</summary>
        NotNormalRaid,
        /// <summary>这一下不是主角或随从打的，之前也没被主角或随从打伤过。</summary>
        NotPlayerSide,
    }

    /// <summary>官方杂兵门槛公式的结果（计划 6.1 Q27）。</summary>
    internal struct StormGruntBuff
    {
        internal int M;
        internal bool Floored;
        /// <summary>最终生命（含专家系数与生命系数）；HealthFactor = 最终生命 ÷ 原生命。</summary>
        internal float Health, HealthFactor;
        /// <summary>乘在枪与近战两个伤害倍率上的系数（m ≤ 1 为 1，封顶 1.3）。</summary>
        internal float DamageFactor;
        /// <summary>经验系数（只按公式那一步，不跟着 ×2；不低于 1）。</summary>
        internal float ExpFactor;
    }

    /// <summary>官方 Boss 的加强结果（计划 6.1 Q31、Q33）。</summary>
    internal struct StormBossBuff
    {
        internal float Health;
        /// <summary>目标伤害倍率（原倍率 × 1.3，或高伤害 Boss × 1.15）；Insured 为 false 表示不套单次扣扳机保险。</summary>
        internal float DamageTarget;
        internal bool Insured;
        internal float ExpFactor;
    }

    /// <summary>一次扣扳机的输入（官方 ItemAgent_Gun 的同名属性；按角色倍率 1 算，结果对倍率线性）。</summary>
    internal struct StormTriggerPull
    {
        /// <summary>枪的 Damage（霰弹是整发的总和）。</summary>
        internal float GunDamage;
        /// <summary>子弹常量 damageMultiplier（没有子弹按 1）。</summary>
        internal float BulletDamageMultiplier;
        /// <summary>每发弹丸数 ShotCount、每次扣扳机的连发数 BurstCount。</summary>
        internal int ShotCount, BurstCount;
        /// <summary>暴击伤害系数（枪 CritDamageFactor + 子弹 CritDamageFactorGain）；按每发都暴击算。</summary>
        internal float CritDamageFactor;
        /// <summary>穿甲 = 枪的 ArmorPiercing + 子弹的 ArmorPiercingGain。</summary>
        internal float ArmorPiercing;
        /// <summary>每颗弹丸附带的爆炸伤害（ExplosionDamage × 枪的 ExplosionDamageMultiplier），不扣护甲（保守）。</summary>
        internal float ExplosionDamage;
    }

    internal static class StormSurgeRules
    {
        // ---------------- 翻转 ----------------

        /// <summary>风暴区那只口口口口的名字键（preset EnemyPreset_Boss_Storm_5_Space，生命 792）。Island 那只 Cname_IslandBoss 不是。</summary>
        internal const string FlipBossNameKey = "Cname_StormBoss5";
        /// <summary>翻转只认这个主场景（MultiSceneCore 所在场景，不是当前子场景）。</summary>
        internal const string FlipMainScene = "Level_StormZone_Main";
        /// <summary>裂谷：同一个 preset 也挂在它的 Level_StormPast_1，排除（官方没有入口指向它）。</summary>
        internal const string RiftMainScene = "Level_StormPast_Main";

        /// <summary>
        /// 倒下那一刻的翻转判据。官方致命一击先发死亡、后发受伤（Health.cs 的派发顺序），所以「打伤过」的记录里还没有这一下：
        /// 这一下来自主角或随从，或者之前的记录里有主角或随从，两条成立一条就算（一枪打死、随从一枪打死、被别的怪抢走最后一击都算）。
        /// 主角和它同一帧倒下：前缀跑的那一刻主角已经倒下的不算（playerAlive 为假），主角后倒的算。
        /// </summary>
        internal static StormFlipVerdict JudgeFlip(int worldStage, string nameKey, string mainScene, bool playerAlive, bool normalRaid,
            bool hitIsPlayerSide, bool hurtBefore)
        {
            if (worldStage >= 1) return StormFlipVerdict.AlreadyFlipped;
            if (!string.Equals(nameKey, FlipBossNameKey, StringComparison.Ordinal)) return StormFlipVerdict.NotStormBoss;
            if (!string.Equals(mainScene, FlipMainScene, StringComparison.Ordinal)) return StormFlipVerdict.WrongMap;
            if (!playerAlive) return StormFlipVerdict.PlayerDown;
            if (!normalRaid) return StormFlipVerdict.NotNormalRaid;
            if (!hitIsPlayerSide && !hurtBefore) return StormFlipVerdict.NotPlayerSide;
            return StormFlipVerdict.Flip;
        }

        // ---------------- 加强认哪些图 ----------------

        /// <summary>
        /// 官方杂兵与官方 Boss 的加强只在这七张图（按主场景认，11-30 离线扫官方关卡配置）：零号区、仓库区、农场镇、J-Lab、37 号、迷宫、风暴区。
        /// 挑战图、区域 Z、裂谷、囚禁之所、Level_Desert_Main 不加强。本 Mod 图的守备队与 Boss 按 6.11，不走这张单。
        /// </summary>
        internal static readonly string[] BuffMainScenes =
        {
            "Level_GroundZero_Main", "Level_HiddenWarehouse_Main", "Level_Farm_Main", "Level_JLab_Main",
            "Level_SnowMilitaryBase_Main", "Level_SnowMilitaryBase_ColdStorage_Main", "Level_StormZone_Main",
        };

        internal static bool IsBuffScene(string mainScene)
        {
            if (string.IsNullOrEmpty(mainScene)) return false;
            for (int i = 0; i < BuffMainScenes.Length; i++)
                if (string.Equals(BuffMainScenes[i], mainScene, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>写入点的总门：世界已翻转（按开图快照）、正常出击、主场景在白名单里。</summary>
        internal static bool ShouldBuff(bool afterFlip, bool normalRaid, string mainScene)
        {
            return afterFlip && normalRaid && IsBuffScene(mainScene);
        }

        // ---------------- 同时在场与掉落预算（数据表 ambient.surgeAliveBonus / surgeLootBudget） ----------------

        /// <summary>岚潮后各图同时在场 +2、风暴区 +3（名册与经济表 3.5），仍不超过 BestiaryCatalog.MaxAliveCap，也仍在 BestiaryCeiling 之下。</summary>
        internal static int AliveCapOf(BestiaryBiome biome, bool afterFlip)
        {
            if (biome == null) return 0;
            int cap = biome.AliveCap + (afterFlip ? Math.Max(0, biome.SurgeAliveBonus) : 0);
            return Math.Min(cap, BestiaryCatalog.MaxAliveCap);
        }

        /// <summary>岚潮后掉落预算 12 → 15、风暴区 18；没写 surgeLootBudget 的按翻转前。</summary>
        internal static int LootBudgetOf(BestiaryBiome biome, bool afterFlip)
        {
            if (biome == null) return 0;
            return afterFlip && biome.SurgeLootBudget >= biome.LootBudget ? biome.SurgeLootBudget : biome.LootBudget;
        }

        // ---------------- 岚染比例（数据表 stormVariant） ----------------

        /// <summary>数据表允许的范围（守卫 StormSurgeGuard 也照这三段核 JSON）：晴、多云约三成，雨雪约五成，暴风全是岚染。</summary>
        internal const float ClearMin = 0.2f, ClearMax = 0.4f, WetMin = 0.4f, WetMax = 0.6f;

        /// <summary>按官方天气取岚染的概率；读不到天气（Any）按晴。</summary>
        internal static float StormChance(BestiaryWeather weather, BestiaryStormRatios ratios)
        {
            if (ratios == null) return 0f;
            switch (weather)
            {
                case BestiaryWeather.Wet: return ratios.Wet;
                case BestiaryWeather.Storm: return ratios.Storm;
                default: return ratios.Clear;
            }
        }

        /// <summary>
        /// 这一只是不是岚染：翻转前恒否；巢穴主翻转后全部岚化；其余按天气概率掷（roll ∈ [0,1)）。
        /// 精英的手下跟着领队（调用方传 leaderStorm）；分裂、召唤、蛋孵出来的不另掷（调用方传 brood = true，恒否）。
        /// 世界事件专属家族（赤月夜九种团、斥候无人机，P8 的 Event 槽位）恒否：名册 1.4、计划 6.9「不出岚染变种」。
        /// </summary>
        internal static bool IsStorm(bool afterFlip, BestiarySlot slot, bool brood, bool hasLeader, bool leaderStorm, float chance, float roll)
        {
            if (!afterFlip || brood || slot == BestiarySlot.Event) return false;
            if (slot == BestiarySlot.Lair) return true;
            if (hasLeader) return leaderStorm;
            return roll < chance;
        }

        /// <summary>murmur 散列 → [0,1) 的掷点（与 BestiaryRules.Mix 同一来源，同一趟同一次尝试结果固定）。</summary>
        internal static float Roll(int seed, int salt)
        {
            return (BestiaryRules.Mix(seed, salt) & 0xFFFFFF) / 16777216f;
        }

        // ---------------- 岚染数值（Q28、Q29） ----------------

        /// <summary>岚染普通家族的生命（参考玩家重铸到一半：官方档约 3 秒、本 Mod 档约 2 秒一只）。</summary>
        internal const float StormCommonHealth = 900f;
        /// <summary>伤害倍率取风暴区基准的两倍（1.1 × 2），各槽位相同；只管枪和近战，专属招式仍按受害者生命上限比例算。</summary>
        internal const float StormDamage = 2.2f;
        /// <summary>岚染克隆的弹药品质固定成 2 档（普通弹，穿甲 +1）。</summary>
        internal const int StormBulletQuality = 2;
        /// <summary>经验：按「被抬到岚染生命的杂兵」算，生命涨的倍数（扣掉专家模式的 ×2 与生命系数）× 0.73，不低于原值。</summary>
        internal const float StormExpRate = 0.73f;

        /// <summary>各槽位相对倍率：夜行、天气 ×1.1（990），稀有 ×0.8（720，会逃），精英 ×2（1800）。巢穴主岚化走 BestiaryLairRules.HealthOf。</summary>
        internal static float StormSlotFactor(BestiarySlot slot)
        {
            switch (slot)
            {
                case BestiarySlot.Night:
                case BestiarySlot.Weather: return 1.1f;
                case BestiarySlot.Rare: return 0.8f;
                case BestiarySlot.Elite: return 2f;
                default: return 1f;
            }
        }

        /// <summary>岚染变种的生命（官方难度系数之前的数，乘生命系数）。精英的手下按普通家族（900）。</summary>
        internal static float StormHealth(BestiarySlot slot, float lifeFactor)
        {
            return StormCommonHealth * StormSlotFactor(slot) * Factor(lifeFactor);
        }

        /// <summary>岚染的经验系数：nativeHealth 是本体克隆（BestiaryActors.Tune 之后）的生命。</summary>
        internal static float StormExpFactor(float stormHealth, float nativeHealth, float lifeFactor)
        {
            if (!(nativeHealth > 0f) || !(stormHealth > 0f)) return 1f;
            float growth = stormHealth / Factor(lifeFactor) / (GruntExpert * nativeHealth);
            return Math.Max(1f, growth * StormExpRate);
        }

        // ---------------- 官方杂兵与百兽志本体（Q27） ----------------

        internal const float GruntThreshold = 250f, GruntFloor = 225f, GruntExpert = 2f;
        /// <summary>
        /// 原版七张图的官方杂兵不乘专家模式的 ×2，按泰拉经典模式（2026-12-20 owner 转玩家反馈「零号区绿皮鸭硬吃 20 发」后拍板）：
        /// 225–308 血，约是岚染普通家族 900 的三成，伤害与经验照旧。百兽志本体与 Mod 图守备队仍用 GruntExpert。
        /// </summary>
        internal const float OfficialGruntExpert = 1f;
        internal const float GruntHealthPerM = 1.1f, GruntDamagePerM = 0.9f, GruntDamageCap = 1.3f, GruntExpPerM = 0.8f, GruntFloorExpRate = 0.73f;
        /// <summary>百兽志本体的精英：公式算完再乘 2（和岚染精英对岚染普通同一比例）。</summary>
        internal const float NativeEliteFactor = 2f;

        /// <summary>
        /// 门槛公式：强度 = 生命 × 伤害倍率（近战怪用近战倍率，没设按 1），m = ⌊250 ÷ 强度⌋；m ≥ 1 时生命 ×1.1m；不足 225 的补到 225；
        /// 最后 × 专家系数（expert，默认 GruntExpert = 2；原版图官方杂兵传 OfficialGruntExpert = 1）× 生命系数。
        /// 伤害 = 0.9m 封顶 1.3，m ≤ 1 不变。经验 ×0.8m，被保底补上来的按「生命涨的倍数 × 0.73」，不低于原值；伤害与经验不看专家系数。护甲不动。
        /// </summary>
        internal static StormGruntBuff GruntBuff(float health, float strengthMultiplier, float lifeFactor, float expert = GruntExpert)
        {
            var r = new StormGruntBuff { HealthFactor = 1f, DamageFactor = 1f, ExpFactor = 1f, Health = health };
            if (!(health > 0f) || float.IsInfinity(health)) return r;
            double mul = strengthMultiplier > 0f ? strengthMultiplier : 1.0;
            double strength = health * mul;
            // 加一点余量：45 × 0.9 这类乘积在 float 下略大于真值，整除边界（如强度正好 50）不能掉到下一档。
            int m = (int)Math.Floor(GruntThreshold / strength + 1e-6);
            double h = m >= 1 ? health * GruntHealthPerM * m : health;
            bool floored = h < GruntFloor;
            if (floored) h = GruntFloor;
            r.M = m;
            r.Floored = floored;
            r.Health = (float)(h * (expert > 0f && !float.IsInfinity(expert) ? expert : GruntExpert) * Factor(lifeFactor));
            r.HealthFactor = r.Health / health;
            r.DamageFactor = m <= 1 ? 1f : Math.Min(GruntDamagePerM * m, GruntDamageCap);
            double exp = floored ? h / health * GruntFloorExpRate : (m >= 1 ? GruntExpPerM * m : 1.0);
            r.ExpFactor = (float)Math.Max(1.0, exp);
            return r;
        }

        /// <summary>
        /// 玩家旋钮「岚潮外溢：原版地图敌人加强」（0–1）：只按比例收回加强多出来的那部分。1 = 设计值，0 = 原样（倍率 1），
        /// 中间线性。旋钮超出 0–1 先夹回；倍率本身不合法时原样返回，由写入处的检查拦下。
        /// </summary>
        internal static float Blend(float factor, float strength)
        {
            if (!(factor > 0f) || float.IsInfinity(factor)) return factor;
            float s = strength >= 1f ? 1f : (strength > 0f ? strength : 0f);
            return 1f + (factor - 1f) * s;
        }

        // ---------------- 官方 Boss（Q31、Q33；P10 调） ----------------

        /// <summary>官方 Boss 生命倍数：2026-12-20 owner 拍板 ×30 → ×14，和天空岛、望月川头目同一个倍数（MapBossRules.ModHeadHealthFactor）。</summary>
        internal const float BossHealthFactor = 14f, BossDamageFactor = 1.3f, BossHeavyDamageFactor = 1.15f, BossHeavyThreshold = 2f, BossExpFactor = 2f;

        /// <summary>生命 ×14 × 生命系数；伤害 ×1.3（套保险）；原倍率不低于 2 的（暴走街机、路障）×1.15、不套保险；经验 ×2。自身掉落不动。</summary>
        internal static StormBossBuff BossBuff(float health, float originalDamage, float lifeFactor)
        {
            var r = new StormBossBuff { Health = health, DamageTarget = originalDamage, ExpFactor = BossExpFactor };
            if (!(health > 0f)) return r;
            r.Health = health * BossHealthFactor * Factor(lifeFactor);
            bool heavy = originalDamage >= BossHeavyThreshold;
            r.DamageTarget = originalDamage * (heavy ? BossHeavyDamageFactor : BossDamageFactor);
            r.Insured = !heavy;
            return r;
        }

        // ---------------- 单次扣扳机的保险（Q28，外部复审补口径） ----------------

        /// <summary>口径：官方默认难度、主角穿 6 级头和 6 级甲、满耐久；一次扣扳机过甲后不超过主角基础生命（40）的一半。</summary>
        internal const float PlayerArmor = 6f, PlayerBaseHealth = 40f, InsuranceShare = 0.5f;

        internal static float InsuranceCap { get { return PlayerBaseHealth * InsuranceShare; } }

        /// <summary>官方护甲公式：伤害 × 2 ÷ (护甲 − 穿甲 + 2)，护甲 − 穿甲 不低于 0。</summary>
        internal static float ArmorFactor(float armor, float armorPiercing)
        {
            if (!(armor > 0f)) return 1f;
            float left = armor - armorPiercing;
            if (left < 0f) left = 0f;
            return 2f / (left + 2f);
        }

        /// <summary>
        /// 角色倍率为 1 时，一次扣扳机打在 6 级头甲主角身上掉的血：连发的每一发 × 全部弹丸 × 暴击（按每发都暴击，保守）× 护甲，
        /// 再加每颗弹丸附带的爆炸。官方只把直接命中伤害除以弹丸数，每颗弹丸都保留爆炸全值。
        /// </summary>
        internal static float PullDamagePerMultiplier(StormTriggerPull p, float damageFactorToPlayer)
        {
            if (!(p.GunDamage > 0f)) return 0f;
            int shots = p.ShotCount < 1 ? 1 : p.ShotCount, burst = p.BurstCount < 1 ? 1 : p.BurstCount;
            float bullet = p.BulletDamageMultiplier > 0f ? p.BulletDamageMultiplier : 1f;
            float crit = p.CritDamageFactor > 1f ? p.CritDamageFactor : 1f;
            float toPlayer = damageFactorToPlayer > 0f ? damageFactorToPlayer : 1f;
            float pellet = p.GunDamage * bullet / shots;
            float hit = burst * shots * pellet * crit * ArmorFactor(PlayerArmor, p.ArmorPiercing);
            float boom = burst * shots * Math.Max(0f, p.ExplosionDamage);
            return (hit + boom) * toPlayer;
        }

        /// <summary>
        /// 保险只压加上去的那部分：结果 = max(原倍率, min(目标倍率, 刚好到线的倍率))。读不到枪（近战、空手）返回目标倍率。
        /// </summary>
        internal static float InsuredMultiplier(float original, float target, float pullPerMultiplier)
        {
            if (!(target > original)) return target;
            if (!(pullPerMultiplier > 0f)) return target;
            float cap = InsuranceCap / pullPerMultiplier;
            return Math.Max(original, Math.Min(target, cap));
        }

        // ---------------- 岚染词条（叠在家族招式上，抽 1 条；不进共享变异系统） ----------------

        internal static readonly BestiaryAbility[] Affixes =
        {
            new BestiaryAbility { Id = "storm_remains", NameCN = "雷爆遗骸", NameEN = "Thunder Remains", Kind = BestiaryAbilityKind.Strike,
                Trigger = BestiaryAbilityTrigger.Death, Style = BestiaryFxStyle.Gold, Center = BestiaryStrikeCenter.Self, Warn = 1.2f,
                Radius = 3f, Damage = 0.12f, Element = BestiaryAbilityElement.Electric, Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.4f },
            new BestiaryAbility { Id = "storm_wind_blade", NameCN = "风刃", NameEN = "Wind Blade", Kind = BestiaryAbilityKind.Strike,
                Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Wind, Center = BestiaryStrikeCenter.Ahead, Range = 7f,
                Cooldown = 9f, Warn = 0.8f, Radius = 3f, Damage = 0.1f, Slow = 0.25f, SlowSeconds = 1.5f, Root = true },
            // 导电护壳：挨打后身上罩一层跟着走的电场，贴身的人挨电。用跟随区域而不用家族的护盾状态（护盾的结束放电与减伤登记读家族招式）。
            new BestiaryAbility { Id = "storm_shell", NameCN = "导电护壳", NameEN = "Conductive Shell", Kind = BestiaryAbilityKind.Field,
                Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Gold, Center = BestiaryStrikeCenter.Self, Cooldown = 14f, Duration = 4f,
                Tick = 0.8f, Radius = 2.6f, Damage = 0.05f, Element = BestiaryAbilityElement.Electric, Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.3f },
            new BestiaryAbility { Id = "storm_gust_step", NameCN = "疾风步", NameEN = "Gust Step", Kind = BestiaryAbilityKind.Frenzy,
                Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Wind, Range = 12f, Cooldown = 12f, BoostSeconds = 3f, Speed = 0.35f },
            new BestiaryAbility { Id = "storm_call_thunder", NameCN = "招雷", NameEN = "Call Thunder", Kind = BestiaryAbilityKind.Strike,
                Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Gold, Center = BestiaryStrikeCenter.Target, Range = 13f,
                Cooldown = 10f, Warn = 1.1f, Radius = 2.4f, Damage = 0.1f, Element = BestiaryAbilityElement.Electric,
                Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.3f },
        };

        /// <summary>和家族招式共用状态的词条不叠：家族会加速（狂暴 / 扑击）的不抽疾风步（加速状态只有一份），家族有亡语落招的不抽雷爆遗骸。</summary>
        internal static bool AffixFits(BestiaryAbility affix, BestiaryAbility family)
        {
            if (affix == null) return false;
            if (family == null) return true;
            switch (affix.Kind)
            {
                case BestiaryAbilityKind.Frenzy: return family.Kind != BestiaryAbilityKind.Frenzy && family.Kind != BestiaryAbilityKind.Rush;
                case BestiaryAbilityKind.Strike:
                    return affix.Trigger != BestiaryAbilityTrigger.Death
                        || !(family.Kind == BestiaryAbilityKind.Strike && family.Trigger == BestiaryAbilityTrigger.Death);
                default: return true;
            }
        }

        /// <summary>从合得上的词条里等概率抽 1 条，返回 Affixes 的下标；一条都合不上返回 -1。</summary>
        internal static int PickAffix(BestiaryAbility family, int seed, int salt)
        {
            int fits = 0;
            for (int i = 0; i < Affixes.Length; i++) if (AffixFits(Affixes[i], family)) fits++;
            if (fits == 0) return -1;
            int pick = (int)(BestiaryRules.Mix(seed, salt) % (uint)fits);
            for (int i = 0; i < Affixes.Length; i++)
            {
                if (!AffixFits(Affixes[i], family)) continue;
                if (pick == 0) return i;
                pick--;
            }
            return -1;
        }

        internal static BestiaryAbility AffixAt(int index)
        {
            return index >= 0 && index < Affixes.Length ? Affixes[index] : null;
        }

        // ---------------- 风痕（Q1；名册与经济表 3.6） ----------------

        internal const string WindscarId = "all_windscar";
        /// <summary>和岚染精英一样（乘生命系数）；阵营 Teams.all（谁都打）；倒下掉 3 个岚晶（BestiaryDropSource.Windscar）。</summary>
        internal const float WindscarHealth = 1800f;
        /// <summary>每趟最多一只。</summary>
        internal const int WindscarPerRaid = 1;

        /// <summary>风痕出不出：岚潮后、暴风天（风暴区官方强制暴风，翻转后每趟都是）、这一趟还没出过。</summary>
        internal static bool WindscarDue(bool afterFlip, BestiaryWeather weather, int spawnedThisRaid)
        {
            return afterFlip && weather == BestiaryWeather.Storm && spawnedThisRaid < WindscarPerRaid;
        }

        internal static float WindscarHealthOf(float lifeFactor)
        {
            return WindscarHealth * Factor(lifeFactor);
        }

        /// <summary>风暴区（它的老家）用自己的招；别的图借本地家族的一招（PC2，交付说明 2 节有映射表）。</summary>
        internal const string WindscarOwnAbility = "windscar_gale";

        /// <summary>
        /// 风痕按群系换的招（计划 6.1「一个模型按群系换色、换招」）：都是招式表里已有的、本图普通 / 夜行 / 天气 / 稀有家族的远处招
        /// （抛物、落点、地面区域），不借号令、照明弹、伏击、亡语与挨打才放的招；风暴区和认不出的群系用自己的 windscar_gale。
        /// 同一趟里和被借的家族各用各的冷却（招式状态按成员记）。
        /// </summary>
        internal static string WindscarAbilityFor(string biome)
        {
            switch (biome)
            {
                case "GroundZero": return "gold_glare";      // 金羽鸭：金光晃眼
                case "Warehouse": return "tape_spit";        // 打包机器蛛：吐胶带
                case "LastShift": return "bottle_toss";      // 避雨流浪汉：扔酒瓶
                case "Farm": return "egg_toss";              // 金冠母鸭：回头丢蛋
                case "Tidegate": return "conch_toss";        // 拾贝鸭：甩海螺
                case "JLab": return "acid_spit";             // 喷吐实验体：酸液
                case "TestArea37": return "snowball";        // 雪球鸭：雪球
                case "SkyIsland": return "stardust_fall";    // 星屑萤群：星屑撒落
                default: return WindscarOwnAbility;          // 风暴区：裂风
            }
        }

        /// <summary>
        /// 风痕身体按群系换的色（乘在中性暖灰的贴图上，0..1）：都压在原版暖色调里，不用蓝紫、不用霓虹；风暴区不换（1,1,1）。
        /// </summary>
        internal static void WindscarTint(string biome, out float r, out float g, out float b)
        {
            switch (biome)
            {
                case "GroundZero": r = 0.96f; g = 0.88f; b = 0.68f; return;   // 草地的赭黄
                case "Warehouse": r = 0.92f; g = 0.76f; b = 0.60f; return;    // 铁锈与旧黄铜
                case "LastShift": r = 0.74f; g = 0.68f; b = 0.64f; return;    // 煤灰
                case "Farm": r = 1f; g = 0.86f; b = 0.58f; return;            // 麦色
                case "Tidegate": r = 0.80f; g = 0.86f; b = 0.82f; return;     // 潮水的灰绿
                case "JLab": r = 0.82f; g = 0.86f; b = 0.68f; return;         // 压暗的苔色
                case "TestArea37": r = 0.92f; g = 0.94f; b = 0.96f; return;   // 霜白
                case "SkyIsland": r = 1f; g = 0.95f; b = 0.86f; return;       // 云的米白
                default: r = 1f; g = 1f; b = 1f; return;                      // 风暴区：原色暖灰
            }
        }

        private static float Factor(float lifeFactor)
        {
            return lifeFactor > 0f && !float.IsInfinity(lifeFactor) ? lifeFactor : 1f;
        }
    }

    /// <summary>
    /// 这一趟「打伤过口口口口」的记忆（计划 6.1 Q25）：只记主角或随从打出的伤害，按角色实例 id；不写存档，离开地图清空。
    /// 纯 C#，夹具按官方派发顺序（致命一击先判、后记）模拟三种击杀。
    /// </summary>
    internal sealed class StormHurtMemory
    {
        private readonly System.Collections.Generic.HashSet<int> hurtByPlayerSide = new System.Collections.Generic.HashSet<int>();

        internal int Count { get { return hurtByPlayerSide.Count; } }

        internal void Record(int instanceId, bool playerSide)
        {
            if (playerSide) hurtByPlayerSide.Add(instanceId);
        }

        internal bool HurtBefore(int instanceId)
        {
            return hurtByPlayerSide.Contains(instanceId);
        }

        internal void Clear()
        {
            hurtByPlayerSide.Clear();
        }
    }
}
