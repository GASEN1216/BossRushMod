// ============================================================================
// BestiaryMechanicJudge.cs - 机制库 A 档的纯判据与机制招式（不引用 Unity，回归夹具 BestiaryRules 直接执行）
// ============================================================================
// 表（走法、被动词条的参数）在 Bestiary/BestiaryMechanicRules.cs；这里是按 id 分发时要用的判断，以及机制借用招式管线时的招式定义。
// 运行时在 Bestiary/Mechanics/BestiaryEcologyMechanics*.cs（BestiaryEcology 的 partial），所有「该不该」都走这里的函数，
//   夹具 MechanicTests 逐条测边界与反例。
// 机制借招式管线（StartStrike / CreateArea / StartRush / Blink / HitOne）：落招先预警、伤害经 BestiaryAbilityRules.DamageFor、
//   按受害者生命上限的比例，永远打不出一击必杀（与招式表同一套公平性）。这些招式不在招式表 Catalog 里，不进数据表。
// P11（2026-12-01）补做 P5 留下的三条：拟态（9 只拟态家族，现形判据与封箱胶带）、骑乘（农场主骑牧狼，坐骑倒下骑手落地步战）、
//   偷东西（失物状态机：小偷倒下 / 被收回落地，撤离、切图、阵亡送回，每件只结算一次）；吸附遮视野的遮挡比例也在这里。
//   运行时在 BestiaryEcologyMechanics*.cs 与 BestiaryMimics / BestiaryMounts / BestiaryLostItems / BestiaryFxLatchVeil。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>机制编号：全自动验收与 F3 读数按它计数。顺序与 BestiaryMechanicJudge.Ids 一致。</summary>
    internal enum BestiaryMechanic
    {
        None = 0,
        Charge, Leap, CasterBlink, Orbit, Tether, Turret, BlindHearing,
        Split, Explode, DeathField, HalfMorph, NightMorph, Shell, Egg, Heal, Summon, Latch, BoneCrack, Mud, ArmorGnaw,
        Hear, Flank, Headshot,
        Mimic, Mount, Thief,
    }

    /// <summary>分裂、下蛋、召唤、骑乘的坐骑要 raid 代刷的一只（经同一个 Spawn、同一个性能上限）。</summary>
    internal enum BestiaryBroodKind { None = 0, Split, Egg, Summon, Mount }

    /// <summary>一件失物现在在哪（P11 偷东西）：在小偷身上、掉在地上、已捡回、已送回。后两种是结局，只进一次。</summary>
    internal enum BestiaryLostState { None = 0, Held, Ground, Recovered, Returned }

    /// <summary>失物可能碰到的事：小偷倒下、小偷被收回、玩家捡起、撤离、切图、主角阵亡、再调一次送回。</summary>
    internal enum BestiaryLostEvent { ThiefDown = 0, ThiefRecalled, PickedUp, Evacuated, SceneChange, PlayerDead, ReturnCall }

    /// <summary>这件事要做什么：不动、落地（并标图）、送回背包、记成已捡回（摘图钉）。</summary>
    internal enum BestiaryLostAction { None = 0, Drop, SendBack, Settle }

    internal static class BestiaryMechanicJudge
    {
        /// <summary>与 BestiaryMechanic 同序（下标 0 是 None）。走法、词条的 id 与 BestiaryMechanicRules 一致；hear / flank / headshot 是感知与生态。</summary>
        internal static readonly string[] Ids =
        {
            "", "charge", "leap", "caster_blink", "orbit", "tether", "turret", "blind_hearing",
            "split", "explode", "death_field", "half_morph", "night_morph", "shell", "egg", "heal", "summon", "latch", "bone_crack", "mud", "armor_gnaw",
            "hear", "flank", "headshot",
            "mimic", "mount", "thief",
        };

        /// <summary>没做的 A 档机制（数据表照样能挂，运行时按步兵 / 没有词条处理）。P11 起三条都做了，留空表给以后。</summary>
        internal static readonly string[] Deferred = new string[0];

        /// <summary>闻声而来：多远的枪声听得见（米）、枪声多久以内算新的（秒）、往那边去转多久（秒）。</summary>
        internal const float HeedRadius = 60f, HeedFresh = 4f, HeedSeconds = 12f;
        /// <summary>包抄：绕到目标身后多远、左右错开多远、最多绕多久、到包抄点多近算到了。身后 7 m 加错开 3 m 约 7.6 m，正好落在冲锋起跑的 6–25 m 里（绕到了就冲）。</summary>
        internal const float FlankBehind = 7f, FlankSide = 3f, FlankSeconds = 4f, FlankReach = 2.5f;
        /// <summary>包抄只看离目标这么近以内交上手的同家族成员。</summary>
        internal const float FlankRadius = 30f;
        /// <summary>绕圈每次往侧面转多少度；两次改路之间至少隔几秒（官方行为树约 0.15 秒重发一次寻路，不跟它抢）。</summary>
        internal const float OrbitStep = 25f, MoveGap = 0.6f;
        /// <summary>自爆：贴身多近起爆，起爆一次后多久才能再起爆。</summary>
        internal const float FuseRadius = 2f, FuseCooldown = 6f;
        /// <summary>下蛋：蛋的体型与生命（相对本体）。</summary>
        internal const float EggScale = 0.35f, EggHealth = 0.15f;
        /// <summary>召唤 / 下蛋的幼体离本体多远刷（米）。</summary>
        internal const float BroodSpread = 2f;
        /// <summary>代刷队列的长度（满了就丢掉，不阻塞）。</summary>
        internal const int BroodQueue = 8;
        /// <summary>施法瞬移闪出去的距离（米，走法表 RangeMin 到 RangeMax 的中间）。</summary>
        internal const float BlinkRadius = 15f;
        /// <summary>定身（拴桩、炮台、施法瞬移、蛋）：移速压到 1 − Root。</summary>
        internal const float Root = 0.9f;
        /// <summary>缩壳：攻击者在它朝向左右这么多度以内算正面（打不进），以外算侧面 / 背后（打断）。</summary>
        internal const float ShellFront = 70f;

        // ---------------- P11 拟态、骑乘、偷东西、吸附遮视野 ----------------
        /// <summary>拟态：每趟开图掷一次（计划 6.9 起始值总表 30%，一趟最多 1 只），开图后多少秒内某一刻摆出来。</summary>
        internal const float MimicChance = 0.3f, MimicDelayMin = 20f, MimicDelayMax = 90f;
        internal const int MimicPerRaid = 1;
        /// <summary>封箱胶带：离玩家多远以内的拟态能被逼出来（米）、定住几秒（名册 2.2「现形并定住 5 秒」）。</summary>
        internal const float TapeRange = 6f, TapeRootSeconds = 5f;
        /// <summary>骑乘：骑手骑着时只吃这一份伤害（先打坐骑）；骑在坐骑头顶多高；卡住判据：这么多秒里挪不到这么远算卡住。</summary>
        internal const float MountGuard = 0.25f, MountHeight = 0.85f, MountStuckSeconds = 4f, MountStuckMeters = 1f;
        /// <summary>骑手离坐骑超过这么远（米，水平）就算绑不住了，当场落地步战（坐骑被官方推开、掉下台阶）。</summary>
        internal const float MountSlip = 2.5f;
        /// <summary>偷东西：小偷身上一次只揣一件，偷完就逃；价值上限 = 群系档位 × 2000（名册 3.2，表在 BestiaryMechanicRules.ThiefCap）。
        /// 被偷的那一下之后多少秒内不再下手（词条表 Cooldown 之外再保底，防同一帧连摸）。</summary>
        internal const float StealGrace = 1f;
        /// <summary>吸附遮视野：遮挡比例取词条表的 Chance（0.35），夹在这个范围里（不会整屏黑掉）。</summary>
        internal const float VeilMin = 0.1f, VeilMax = 0.5f;

        // 机制借招式管线用的招式（参数从走法 / 词条表取，表改了这里跟着变）。
        internal static readonly BestiaryAbility ChargeRush = BuildCharge(BestiaryMechanicRules.FindGait("charge"));
        internal static readonly BestiaryAbility LeapSlam = BuildLeap(BestiaryMechanicRules.FindGait("leap"));
        internal static readonly BestiaryAbility GaitBlink = new BestiaryAbility
        {
            Id = "mech_blink", NameCN = "施法瞬移", NameEN = "Caster Blink", Kind = BestiaryAbilityKind.Blink, Trigger = BestiaryAbilityTrigger.Near,
            Style = BestiaryFxStyle.Ink, Radius = BlinkRadius, Blink = BestiaryBlinkMode.Away,
        };
        /// <summary>漂浮培养舱从脚底下冒出来那一下（和它喷的培养液同一种毒）。</summary>
        internal static readonly BestiaryAbility VatSurge = new BestiaryAbility
        {
            Id = "vat_surge", NameCN = "破地而出", NameEN = "Vat Surge", Kind = BestiaryAbilityKind.Strike, Trigger = BestiaryAbilityTrigger.Near,
            Style = BestiaryFxStyle.Acid, Center = BestiaryStrikeCenter.Target, Range = 15f, Cooldown = 16f, Warn = 1.3f, Radius = 2.8f, Damage = 0.11f,
            Element = BestiaryAbilityElement.Poison, Buff = BestiaryAbilityBuff.Poison, BuffChance = 0.4f,
        };
        internal static readonly BestiaryAbility ExplodeStrike = BuildExplode(BestiaryMechanicRules.FindAffix("explode"));
        internal static readonly BestiaryAbility FireField = BuildField(BestiaryMechanicRules.FindAffix("death_field"), BestiaryAbilityElement.Fire, BestiaryFxStyle.Fire, "mech_field_fire");
        internal static readonly BestiaryAbility PoisonField = BuildField(BestiaryMechanicRules.FindAffix("death_field"), BestiaryAbilityElement.Poison, BestiaryFxStyle.Acid, "mech_field_poison");
        internal static readonly BestiaryAbility ElectricField = BuildField(BestiaryMechanicRules.FindAffix("death_field"), BestiaryAbilityElement.Electric, BestiaryFxStyle.Lightning, "mech_field_electric");
        internal static readonly BestiaryAbility LatchBite = BuildLatch(BestiaryMechanicRules.FindAffix("latch"));
        /// <summary>拟态装成箱子时的潜伏（借招式层的伏击：压感知、定住、模型沉到地下）；玩家走近到走法表 RangeMax（3 m）以内就现形。</summary>
        internal static readonly BestiaryAbility MimicLurk = BuildMimicLurk(BestiaryMechanicRules.FindGait("mimic"));
        /// <summary>拟态现形那一扑（借扑击管线：蓄力很短、冲出去贴身咬一口）。</summary>
        internal static readonly BestiaryAbility MimicPounce = new BestiaryAbility
        {
            Id = "mech_mimic_pounce", NameCN = "现形扑咬", NameEN = "Lunge Out", Kind = BestiaryAbilityKind.Rush, Trigger = BestiaryAbilityTrigger.Near,
            Style = BestiaryFxStyle.Dust, Range = 8f, Cooldown = 6f, Warn = 0.4f, Speed = 0.9f, BoostSeconds = 1.2f, Damage = 0.08f, Root = true,
        };

        private static BestiaryAbility BuildMimicLurk(BestiaryGait g)
        {
            return new BestiaryAbility
            {
                Id = "mech_mimic_lurk", NameCN = g.NameCN, NameEN = g.NameEN, Kind = BestiaryAbilityKind.Ambush, Trigger = BestiaryAbilityTrigger.Passive,
                Style = BestiaryFxStyle.Dust, Range = g.RangeMax,
            };
        }

        private static BestiaryAbility BuildCharge(BestiaryGait g)
        {
            // 蓄力 Warn 秒（越跑越快的起步），冲 BoostSeconds 秒；加速是走法表的倍率减 1（ApplyBoost 收的是增量）。
            return new BestiaryAbility
            {
                Id = "mech_charge", NameCN = g.NameCN, NameEN = g.NameEN, Kind = BestiaryAbilityKind.Rush, Trigger = BestiaryAbilityTrigger.Near,
                Style = BestiaryFxStyle.Dust, Range = g.RangeMax, Cooldown = g.Cooldown, Warn = g.Warn, Speed = g.Speed - 1f, BoostSeconds = 2.5f, Damage = 0.1f,
            };
        }

        private static BestiaryAbility BuildLeap(BestiaryGait g)
        {
            return new BestiaryAbility
            {
                Id = "mech_leap", NameCN = g.NameCN, NameEN = g.NameEN, Kind = BestiaryAbilityKind.Strike, Trigger = BestiaryAbilityTrigger.Near,
                Style = BestiaryFxStyle.Slam, Center = BestiaryStrikeCenter.Target, Range = g.RangeMax, Cooldown = g.Cooldown, Warn = g.Warn,
                Radius = 1.8f, Damage = 0.08f,
            };
        }

        private static BestiaryAbility BuildExplode(BestiaryAffix a)
        {
            return new BestiaryAbility
            {
                Id = "mech_explode", NameCN = a.NameCN, NameEN = a.NameEN, Kind = BestiaryAbilityKind.Strike, Trigger = BestiaryAbilityTrigger.Death,
                Style = BestiaryFxStyle.Spark, Center = BestiaryStrikeCenter.Self, Radius = a.Radius, Warn = a.Warn, Damage = a.Damage,
                Element = BestiaryAbilityElement.Electric,
            };
        }

        private static BestiaryAbility BuildField(BestiaryAffix a, BestiaryAbilityElement element, BestiaryFxStyle style, string id)
        {
            return new BestiaryAbility
            {
                Id = id, NameCN = a.NameCN, NameEN = a.NameEN, Kind = BestiaryAbilityKind.Field, Trigger = BestiaryAbilityTrigger.FirstHurt,
                Style = style, Center = BestiaryStrikeCenter.Self, Radius = a.Radius, Duration = a.Duration, Tick = a.Tick, Damage = a.Damage, Element = element,
            };
        }

        private static BestiaryAbility BuildLatch(BestiaryAffix a)
        {
            return new BestiaryAbility
            {
                Id = "mech_latch", NameCN = a.NameCN, NameEN = a.NameEN, Kind = BestiaryAbilityKind.Field, Trigger = BestiaryAbilityTrigger.Hurt,
                Style = BestiaryFxStyle.Aurora, Center = BestiaryStrikeCenter.Self, Radius = 0.6f, Duration = a.Duration, Tick = a.Tick, Damage = a.Damage,
                Cooldown = a.Duration,
            };
        }

        #region 纯判据

        internal static string IdOf(BestiaryMechanic m)
        {
            int i = (int)m;
            return i > 0 && i < Ids.Length ? Ids[i] : null;
        }

        internal static BestiaryMechanic Parse(string id)
        {
            if (string.IsNullOrEmpty(id)) return BestiaryMechanic.None;
            for (int i = 1; i < Ids.Length; i++)
                if (string.Equals(Ids[i], id, StringComparison.Ordinal)) return (BestiaryMechanic)i;
            return BestiaryMechanic.None;
        }

        /// <summary>这条走法 / 词条这一版有没有运行时（没做的按步兵 / 没有词条）。</summary>
        internal static bool Implemented(string id)
        {
            return Parse(id) != BestiaryMechanic.None;
        }

        /// <summary>走法要不要进 Frame 的 10 Hz 转向（绕圈、拴桩、炮台、冲锋的冲刺段）。</summary>
        internal static bool Steers(string gait)
        {
            return gait == "orbit" || gait == "tether" || gait == "turret" || gait == "charge";
        }

        /// <summary>定在原地的走法（拴桩、炮台、施法瞬移站桩放招）；逃跑中不定。</summary>
        internal static bool Rooted(string gait, bool fleeing)
        {
            return !fleeing && (gait == "tether" || gait == "turret" || gait == "caster_blink");
        }

        /// <summary>冲锋 / 高跳起手：有目标、距离在 [RangeMin, RangeMax]、冷却过了、手上没有别的扑击 / 跳。</summary>
        internal static bool GaitStrikeReady(BestiaryGait g, bool hasTarget, float d2, float readyAt, float now, bool busy)
        {
            if (g == null || !hasTarget || busy || now < readyAt) return false;
            return d2 >= g.RangeMin * g.RangeMin && d2 <= g.RangeMax * g.RangeMax;
        }

        /// <summary>施法瞬移：放够 Count 次招、冷却过了、有目标。</summary>
        internal static bool BlinkDue(BestiaryGait g, int casts, bool hasTarget, float readyAt, float now)
        {
            return g != null && hasTarget && g.Count > 0 && casts >= g.Count && now >= readyAt;
        }

        /// <summary>
        /// 绕圈的下一个点：离目标近于 RangeMin 就沿连线退到中间半径；远于 RangeMax 不管（官方 AI 自己追）；在带里往侧面转 OrbitStep 度。
        /// 返回 0 不改路、1 后退、2 绕圈。sign 定绕的方向（每只固定）。
        /// </summary>
        internal static int OrbitWaypoint(BestiaryGait g, float px, float pz, float tx, float tz, int sign, out float wx, out float wz)
        {
            wx = px;
            wz = pz;
            float dx = px - tx, dz = pz - tz;
            float d2 = dx * dx + dz * dz;
            if (g == null || d2 > g.RangeMax * g.RangeMax) return 0;
            float mid = (g.RangeMin + g.RangeMax) * 0.5f;
            float d = (float)Math.Sqrt(d2);
            float ux, uz;
            if (d < 1e-3f) { ux = 1f; uz = 0f; }
            else { ux = dx / d; uz = dz / d; }
            if (d2 < g.RangeMin * g.RangeMin)
            {
                wx = tx + ux * mid;
                wz = tz + uz * mid;
                return 1;
            }
            double rad = OrbitStep * (sign >= 0 ? 1 : -1) * Math.PI / 180.0;
            float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
            wx = tx + (ux * c - uz * s) * mid;
            wz = tz + (ux * s + uz * c) * mid;
            return 2;
        }

        /// <summary>拴桩：目标离桩（出生点）在半径里才打。</summary>
        internal static bool TetherHolds(BestiaryGait g, float homeToTargetD2)
        {
            return g != null && homeToTargetD2 <= g.RangeMax * g.RangeMax;
        }

        /// <summary>炮台：目标在射程里、在出生朝向的扇面里才打；绕到背后就打不到。</summary>
        internal static bool TurretCovers(BestiaryGait g, float facingX, float facingZ, float toX, float toZ)
        {
            if (g == null || toX * toX + toZ * toZ > g.RangeMax * g.RangeMax) return false;
            return BestiaryAbilityRules.InFront(facingX, facingZ, toX, toZ, g.Angle);
        }

        /// <summary>盲听改克隆的视距：取走法表的短视距与原值里小的那个。</summary>
        internal static float BlindSight(BestiaryGait g, float sight)
        {
            return g != null && g.Sight > 0f && g.Sight < sight ? g.Sight : sight;
        }

        /// <summary>盲听改克隆的听力倍率。</summary>
        internal static float BlindHearing(BestiaryGait g, float hearing)
        {
            return g != null && g.Hearing > 0f ? hearing * g.Hearing : hearing;
        }

        /// <summary>官方 AICharacterController.OnSound 的听见判据（水平距离 &lt; 半径 × 听力倍率）；验收按它算走路 / 跑步该不该被听见。</summary>
        internal static bool Heard(float horizontalDistance, float radius, float hearing)
        {
            return horizontalDistance < radius * hearing;
        }

        /// <summary>闻声而来：拾荒类、照常状态、没目标、不跟着活着的领队、枪声够新、不太远。</summary>
        internal static bool Heeds(bool scavenger, BestiaryEcoMode mode, bool hasTarget, bool following, float d2, float age)
        {
            if (!scavenger || mode != BestiaryEcoMode.Normal || hasTarget || following) return false;
            return age >= 0f && age <= HeedFresh && d2 <= HeedRadius * HeedRadius;
        }

        /// <summary>包抄只给狼群：会捕猎、走法是冲锋的家族。</summary>
        internal static bool Flanks(string gait, bool hunter)
        {
            return hunter && gait == "charge";
        }

        /// <summary>第 index 只包抄的（0 起）：目标身后 FlankBehind 米，左右交替错开 FlankSide 米。facing 是目标的水平朝向（单位向量）。</summary>
        internal static void FlankPoint(float tx, float tz, float fx, float fz, int index, out float x, out float z)
        {
            float side = FlankSide * ((index / 2) + 1) * (index % 2 == 0 ? 1f : -1f);
            x = tx - fx * FlankBehind - fz * side;
            z = tz - fz * FlankBehind + fx * side;
        }

        /// <summary>分裂几只：[CountMin, CountMax] 里按种子散列取。</summary>
        internal static int SplitCount(BestiaryAffix a, int seed, int salt)
        {
            if (a == null || a.CountMax <= 0) return 0;
            int span = a.CountMax - a.CountMin + 1;
            if (span <= 1) return a.CountMin;
            uint h = unchecked((uint)(seed * 73856093) ^ (uint)(salt * 19349663));
            h ^= h >> 13;
            h = unchecked(h * 0x5bd1e995);
            h ^= h >> 15;
            return a.CountMin + (int)(h % (uint)span);
        }

        /// <summary>半血变身：没变过、生命不高于阈值。</summary>
        internal static bool MorphDue(BestiaryAffix a, float hp, float max, bool morphed)
        {
            return a != null && !morphed && max > 0f && hp > 0f && hp <= max * a.Threshold;
        }

        /// <summary>缩壳：上一下离现在超过 Threshold 秒就重新数；连着挨够 CountMin 下、冷却过了就缩。返回这一下之后连着挨了几下。</summary>
        internal static int ShellHits(BestiaryAffix a, int hits, float lastHitAt, float now)
        {
            if (a == null) return 0;
            return now - lastHitAt <= a.Threshold ? hits + 1 : 1;
        }

        internal static bool ShellTrips(BestiaryAffix a, int hits, float readyAt, float now, bool up)
        {
            return a != null && !up && hits >= a.CountMin && now >= readyAt;
        }

        /// <summary>缩壳中：正面打不进（0），侧面背后照打并打断（1）。没缩着是 1。</summary>
        internal static float ShellScale(bool up, bool front)
        {
            return up && front ? 0f : 1f;
        }

        /// <summary>下蛋：交上手、场上的蛋没到上限、冷却过了。</summary>
        internal static bool EggDue(BestiaryAffix a, bool engaged, int eggsAlive, float readyAt, float now)
        {
            return a != null && engaged && eggsAlive < a.CountMax && now >= readyAt;
        }

        /// <summary>治疗：这一跳回多少（不超过缺的血）；满血、死了的不回。</summary>
        internal static float HealAmount(BestiaryAffix a, float hp, float max)
        {
            if (a == null || !(max > 0f) || !(hp > 0f) || hp >= max) return 0f;
            float amount = max * a.Damage;
            return amount < max - hp ? amount : max - hp;
        }

        /// <summary>召唤：交上手、叫出来的没到 CountMax 只、冷却过了。</summary>
        internal static bool SummonDue(BestiaryAffix a, bool engaged, int summonedAlive, float readyAt, float now)
        {
            return a != null && engaged && summonedAlive < a.CountMax && now >= readyAt;
        }

        /// <summary>按概率判一次（吸附、骨折）：roll ∈ [0,1)。</summary>
        internal static bool Rolls(BestiaryAffix a, float roll)
        {
            return a != null && roll < a.Chance;
        }

        /// <summary>吸附还挂着：没到点、没在翻滚（翻滚甩掉）。</summary>
        internal static bool LatchHolds(float until, float now, bool dashing)
        {
            return !dashing && now < until;
        }

        /// <summary>
        /// 糊泥：让负重档升一档要把负重上限压多少（官方 UpdateWeightState：出击图里 ≤0.25 轻、≤0.75 正常、≤1 很重、&gt;1 超重）。
        /// 返回 PercentageAdd 的比例（负数，最多压 MudMaxCut）；已经超重或读不到上限返回 0。
        /// </summary>
        internal static float MudWeightPercent(float totalWeight, float maxWeight)
        {
            if (!(maxWeight > 0f) || totalWeight < 0f) return 0f;
            float r = totalWeight / maxWeight;
            float next = r <= 0.25f ? 0.25f : r <= 0.75f ? 0.75f : r <= 1f ? 1f : -1f;
            if (next < 0f) return 0f;
            float factor = r / next * 0.95f;
            float percent = factor - 1f;
            if (percent < -MudMaxCut) percent = -MudMaxCut;
            return percent > 0f ? 0f : percent;
        }

        /// <summary>糊泥最多把负重上限压掉多少（空包时升不上去也不再压）。</summary>
        internal const float MudMaxCut = 0.8f;

        /// <summary>啃耐久：这一口啃掉多少（满耐久的比例，不啃到负）。</summary>
        internal static float GnawAmount(BestiaryAffix a, float maxDurability, float durability)
        {
            if (a == null || !(maxDurability > 0f) || !(durability > 0f)) return 0f;
            float bite = maxDurability * a.Damage;
            return bite < durability ? bite : durability;
        }

        /// <summary>爆头击杀：主角亲手、不是状态 / 效果伤害、这一下是暴击（官方枪械只有爆头算暴击）。</summary>
        internal static bool HeadshotKill(int crit, bool fromPlayer, bool fromEffect)
        {
            return fromPlayer && !fromEffect && crit > 0;
        }

        /// <summary>击杀方式：本来掉几份材料，爆头击杀多掉 1 份（本来不掉材料的不加）。BestiaryDropRules.Roll 按这里算份数。</summary>
        internal static int MaterialShares(int baseShares, bool headshot)
        {
            if (baseShares <= 0) return 0;
            return headshot ? baseShares + 1 : baseShares;
        }

        /// <summary>代刷的一只能不能刷：分裂出来的、蛋、召唤出来的都不再分裂 / 下蛋 / 召唤（不连锁）。</summary>
        internal static bool MayBreed(BestiaryBroodKind self)
        {
            return self == BestiaryBroodKind.None;
        }

        /// <summary>分裂能不能再来一代：只有巢穴主裂出来的第一代能再裂一次（两代到头），其余代刷的照旧不连锁。</summary>
        internal static bool SplitsAgain(BestiaryBroodKind self, int generation)
        {
            return self == BestiaryBroodKind.Split && generation == 1;
        }

        // ---------------- P11 拟态 ----------------

        /// <summary>这一趟有没有拟态：开图时按种子掷一次（同一趟结果固定），chance ≤ 0 恒否、≥ 1 恒是。</summary>
        internal static bool MimicRolled(int seed, float chance)
        {
            if (chance <= 0f) return false;
            if (chance >= 1f) return true;
            return Unit(seed, 0x4D494D) < chance;
        }

        /// <summary>掷中的这一趟，开图后第几秒摆出来（[MimicDelayMin, MimicDelayMax]，按种子散列）。</summary>
        internal static float MimicDelay(int seed)
        {
            return MimicDelayMin + (MimicDelayMax - MimicDelayMin) * Unit(seed, 0x424F58);
        }

        /// <summary>还装着箱子的拟态该不该现形：玩家（水平）走近到走法表 RangeMax 以内。去开箱子必然先走进这个距离，所以「去开它」也走这一条。</summary>
        internal static bool MimicReveals(BestiaryGait mimic, bool disguised, float d2)
        {
            return mimic != null && disguised && d2 <= mimic.RangeMax * mimic.RangeMax;
        }

        /// <summary>封箱胶带能不能用：附近（TapeRange 内）有一只还活着的拟态（装着的或刚现形的都算）。没有就不能用、不扣数量。</summary>
        internal static bool TapeApplies(bool mimicAlive, float d2)
        {
            return mimicAlive && d2 <= TapeRange * TapeRange;
        }

        // ---------------- P11 骑乘 ----------------

        /// <summary>骑手挨打时的伤害倍率：骑着吃 MountGuard（先打坐骑），落地照打。</summary>
        internal static float MountScale(bool mounted)
        {
            return mounted ? MountGuard : 1f;
        }

        /// <summary>骑手要不要落地：坐骑没了 / 倒下，或两只被官方推开超过 MountSlip（绑不住）。</summary>
        internal static bool Dismounts(bool steedAlive, float riderToSteedD2)
        {
            return !steedAlive || riderToSteedD2 > MountSlip * MountSlip;
        }

        /// <summary>绑在一起的一对卡没卡住（全自动验收）：MountStuckSeconds 秒里坐骑挪了不到 MountStuckMeters 米，而目标还没贴身。</summary>
        internal static bool MountStuck(float movedD2, float seconds, float targetD2)
        {
            if (seconds < MountStuckSeconds) return false;
            if (targetD2 <= BestiaryAbilityRules.ContactRadius * BestiaryAbilityRules.ContactRadius * 4f) return false;
            return movedD2 < MountStuckMeters * MountStuckMeters;
        }

        // ---------------- P11 偷东西 ----------------

        /// <summary>这件东西能不能被摸走：不是装备、不是任务要的、不是粘手的（官方 Sticky，丢不掉的）、价值不超过上限。</summary>
        internal static bool CanSteal(int value, int cap, bool equipment, bool questItem, bool sticky)
        {
            return !equipment && !questItem && !sticky && value >= 0 && value <= cap;
        }

        /// <summary>该不该下手：身上还没揣东西、冷却过了、目标是主角、贴到词条半径以内。</summary>
        internal static bool StealDue(BestiaryAffix thief, bool holding, bool targetIsPlayer, float d2, float readyAt, float now)
        {
            return thief != null && !holding && targetIsPlayer && now >= readyAt && d2 <= thief.Radius * thief.Radius;
        }

        /// <summary>从 count 件能偷的里挑第几件（按种子散列，夹具可复现）。count ≤ 0 返回 -1。</summary>
        internal static int PickSteal(int count, int seed, int salt)
        {
            if (count <= 0) return -1;
            return (int)(Unit(seed, salt) * count) % count;
        }

        /// <summary>
        /// 失物状态机（计划 13.9）：每件失物只有两种结局——捡回（Recovered）或送回（Returned），各只进一次，没有第三种。
        /// 在小偷身上：小偷倒下 / 被收回 → 落地（Drop，标图）；撤离 / 切图 / 阵亡 / 送回 → 送回背包（SendBack）。
        /// 在地上：玩家捡起 → 捡回（Settle，摘图钉）；撤离 / 切图 / 阵亡 / 送回 → 送回（SendBack）。
        /// 已结算的再碰到什么都不动（送回调两次只有一份）。
        /// </summary>
        internal static BestiaryLostAction LostStep(BestiaryLostState state, BestiaryLostEvent e, out BestiaryLostState next)
        {
            next = state;
            bool home = e == BestiaryLostEvent.Evacuated || e == BestiaryLostEvent.SceneChange || e == BestiaryLostEvent.PlayerDead || e == BestiaryLostEvent.ReturnCall;
            switch (state)
            {
                case BestiaryLostState.Held:
                    if (home) { next = BestiaryLostState.Returned; return BestiaryLostAction.SendBack; }
                    if (e == BestiaryLostEvent.ThiefDown || e == BestiaryLostEvent.ThiefRecalled) { next = BestiaryLostState.Ground; return BestiaryLostAction.Drop; }
                    return BestiaryLostAction.None;
                case BestiaryLostState.Ground:
                    if (home) { next = BestiaryLostState.Returned; return BestiaryLostAction.SendBack; }
                    if (e == BestiaryLostEvent.PickedUp) { next = BestiaryLostState.Recovered; return BestiaryLostAction.Settle; }
                    return BestiaryLostAction.None;
                default:
                    return BestiaryLostAction.None;
            }
        }

        /// <summary>结局（捡回或送回）：之后再也不动。</summary>
        internal static bool LostSettled(BestiaryLostState state)
        {
            return state == BestiaryLostState.Recovered || state == BestiaryLostState.Returned;
        }

        // ---------------- P11 吸附遮视野 ----------------

        /// <summary>吸附时屏幕被遮住的比例：词条表的 Chance，夹在 [VeilMin, VeilMax]；没有吸附词条为 0。</summary>
        internal static float VeilFraction(BestiaryAffix latch)
        {
            if (latch == null) return 0f;
            float f = latch.Chance;
            return f < VeilMin ? VeilMin : (f > VeilMax ? VeilMax : f);
        }

        /// <summary>[0,1) 的散列（不引用 Unity，与 SplitCount 同一种混合）。</summary>
        private static float Unit(int seed, int salt)
        {
            uint h = unchecked((uint)(seed * 73856093) ^ (uint)(salt * 19349663));
            h ^= h >> 13;
            h = unchecked(h * 0x5bd1e995);
            h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }

        /// <summary>机制招式与参数表自洽（夹具调；返回 null 表示通过）。</summary>
        internal static string ValidateMechanicAbilities()
        {
            BestiaryAbility[] checkedAbilities = { ChargeRush, LeapSlam, ExplodeStrike, VatSurge, FireField, PoisonField, ElectricField, LatchBite, MimicLurk, MimicPounce };
            for (int i = 0; i < checkedAbilities.Length; i++)
            {
                string invalid = BestiaryAbilityRules.Validate(checkedAbilities[i]);
                if (invalid != null) return invalid;
            }
            if (GaitBlink.Radius < BestiaryMechanicRules.FindGait("caster_blink").RangeMin || GaitBlink.Radius > BestiaryMechanicRules.FindGait("caster_blink").RangeMax)
                return "施法瞬移闪出去的距离不在走法表的范围里";
            if (Ids.Length != (int)BestiaryMechanic.Thief + 1) return "Ids 与 BestiaryMechanic 不同序";
            for (int i = 1; i < Ids.Length; i++)
            {
                BestiaryMechanic m = (BestiaryMechanic)i;
                bool gait = m <= BestiaryMechanic.BlindHearing || m == BestiaryMechanic.Mimic || m == BestiaryMechanic.Mount;
                bool affix = (m >= BestiaryMechanic.Split && m <= BestiaryMechanic.ArmorGnaw) || m == BestiaryMechanic.Thief;
                if (gait && BestiaryMechanicRules.FindGait(Ids[i]) == null) return "机制编号里的走法不在走法表里: " + Ids[i];
                if (affix && BestiaryMechanicRules.FindAffix(Ids[i]) == null) return "机制编号里的词条不在词条表里: " + Ids[i];
            }
            // A 档走法与全部词条要么有运行时、要么在 Deferred 里写明（不许悄悄漏掉）。
            for (int i = 0; i < BestiaryMechanicRules.Gaits.Length; i++)
            {
                BestiaryGait g = BestiaryMechanicRules.Gaits[i];
                if (g.Tier == BestiaryGaitTier.A && !Implemented(g.Id) && Array.IndexOf(Deferred, g.Id) < 0) return "A 档走法没有运行时也没写进 Deferred: " + g.Id;
            }
            for (int i = 0; i < BestiaryMechanicRules.Affixes.Length; i++)
            {
                BestiaryAffix a = BestiaryMechanicRules.Affixes[i];
                if (!Implemented(a.Id) && Array.IndexOf(Deferred, a.Id) < 0) return "词条没有运行时也没写进 Deferred: " + a.Id;
            }
            return null;
        }

        #endregion
    }
}
