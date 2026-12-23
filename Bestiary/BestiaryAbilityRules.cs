// ============================================================================
// BestiaryAbilityRules.cs - 百兽志 60 个家族（六张官方图各 7 个、三张 Mod 图 18 个）与 9 只拟态（P11）各自的专属招式：招式表、纯判据与校验（不引用 Unity，回归夹具 BestiaryRules 直接执行）
// ============================================================================
// owner 2026-11-30：「要像泰拉瑞亚那种生态，有各种各样自己独立的机制或者攻击方式，不是改个名换个样子的怪」。
// 每个家族在数据表里用 ability 指一条招式（一家一条、不重复）；招式参数是玩法强耦合常量（§4.8 第 2 层），放在这里的 Catalog。
// 执行在 BestiaryEcologyAbilities.cs（习性层的另一半 partial），表现在特效库 Bestiary/Fx/（入口 BestiaryAbilityFx.cs）。开火、近战、寻路仍归官方行为树，
//   招式只在官方 AI 之上加东西：预警后落雷 / 震地 / 火焰扫、抛物落地成区域、身上的光环、扑击冲撞、狂暴、正面减伤、护盾、
//   精英号令手下、照明弹标记、伏击潜伏、闪现、警报、撒谷粒诱饵、命中附带减速 / 流血 / 电 / 毒。
// 公平性（招式表校验与守卫钉住）：
//   - 落在目标点上的伤害一律先有预警（地面符环从中心长满），落点锁定、走开就躲得过；抛物的飞行时间就是预警。
//   - 打玩家是固定伤害、吃护甲（DamageToPlayer）：按这张图该有的护甲和生命反推，穿到位的人挨打次数照比例表，穿得更好更肉，光着更疼；
//     打别的怪按对方生命上限的比例（DamageFor），再按 FoeShare 折半。单招比例上限 MaxDamage，真实数据里光着身子也没有一下倒的。
//   - 翻滚无敌帧躲得过落点伤害与冲撞（dodgeable）；减速同一个人只取最强的一份、按时长续，不叠加。
// 范围：只有离玩家 ActiveRadius 以内、醒着的成员放招；招式只读写百兽志成员自己的官方字段，打到的人按阵营判敌我（官方 Team.IsEnemy）。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>招式类别：决定执行方式。</summary>
    internal enum BestiaryAbilityKind
    {
        None = 0,
        /// <summary>命中附带：官方武器打中人时附加减速 / 流血 / 电 / 毒。</summary>
        OnHit,
        /// <summary>预警后在一点爆发：落雷、震地、火焰扫、亡语电爆、金光一闪。</summary>
        Strike,
        /// <summary>抛物飞行物，落地爆发或变成区域。</summary>
        Lob,
        /// <summary>在自己或目标脚下放一块持续区域。</summary>
        Field,
        /// <summary>跟着自己走的光环。</summary>
        Aura,
        /// <summary>蓄力一下再加速扑向目标，贴身时撞一下。</summary>
        Rush,
        /// <summary>狂暴：成群、入夜或贴脸时加移速与伤害。</summary>
        Frenzy,
        /// <summary>正面减伤（举着货箱）。</summary>
        Guard,
        /// <summary>限时全向护盾，结束时放电。</summary>
        Shield,
        /// <summary>精英号令：手下一起扑向目标并加速 / 加伤。</summary>
        Command,
        /// <summary>照明弹：打到玩家脚下，附近同阵营的同伴都盯上玩家。</summary>
        Flare,
        /// <summary>伏击：刷出后藏起来不动，玩家走近或挨打才现身。</summary>
        Ambush,
        /// <summary>闪现：躲开威胁，或绕到目标身后。</summary>
        Blink,
        /// <summary>警报：照到 / 吼到玩家，附近同伴都来；可附带减速。</summary>
        Alarm,
        /// <summary>挨打撒一地谷粒：拾荒的同伴被引过去，自己趁机加速。</summary>
        Spill,
    }

    /// <summary>什么时候放。</summary>
    internal enum BestiaryAbilityTrigger
    {
        /// <summary>一直生效（光环、正面减伤、命中附带、伏击）。</summary>
        Passive = 0,
        /// <summary>官方 AI 正盯着目标、目标在 Range 内（需要隔开距离的招式另有 MinCastRange）。</summary>
        Near,
        /// <summary>目标在 Range 内，且官方 AI 盯着它或自己正在逃（逃跑型家族边跑边放）。</summary>
        Spotted,
        /// <summary>第一次挨打（非流血 / 效果伤害）。</summary>
        FirstHurt,
        /// <summary>每次挨打（受冷却限制）。</summary>
        Hurt,
        /// <summary>倒下时。</summary>
        Death,
        /// <summary>入夜期间持续。</summary>
        Night,
        /// <summary>CrowdRadius 内同家族同伴不少于 Crowd 只时持续。</summary>
        Crowd,
    }

    /// <summary>落点：目标脚下（锁定）、自己脚下、自己正前方。</summary>
    internal enum BestiaryStrikeCenter { Target = 0, Self, Ahead }

    internal enum BestiaryAbilityElement { Physics = 0, Fire, Poison, Electric }

    /// <summary>附带的官方状态（GameplayDataSettings.Buffs）。</summary>
    internal enum BestiaryAbilityBuff { None = 0, Burn, Poison, Electric, Bleed }

    /// <summary>表现风格（BestiaryAbilityFx 按它选颜色与粒子）。</summary>
    internal enum BestiaryFxStyle { Dust, Fire, Frost, Acid, Tape, Bees, Mud, Spark, Water, Glass, Gold, Aurora, Lightning, Slam, Wind, Flare, Grain, Ink }

    /// <summary>抛物落地之后：爆发一下，或变成持续区域。</summary>
    internal enum BestiaryLobThen { Strike = 0, Field }

    /// <summary>闪现去哪：背离威胁，或目标身后。</summary>
    internal enum BestiaryBlinkMode { Away = 0, Behind }

    internal sealed class BestiaryAbility
    {
        internal string Id, NameCN, NameEN;
        internal BestiaryAbilityKind Kind;
        internal BestiaryAbilityTrigger Trigger;
        internal BestiaryFxStyle Style;
        /// <summary>两次之间至少隔几秒（命中附带：同一个攻击者两次附带之间）。</summary>
        internal float Cooldown;
        /// <summary>触发距离（米）：Near / Spotted 的目标距离、伏击现身距离。</summary>
        internal float Range;
        /// <summary>作用半径（米）：落点、区域、光环、号令、警报减速；闪现时是闪出去的距离。</summary>
        internal float Radius;
        /// <summary>预警 / 蓄力秒数。</summary>
        internal float Warn;
        /// <summary>区域 / 光环 / 护盾持续秒数（光环 0 表示一直到倒下）。</summary>
        internal float Duration;
        /// <summary>区域与光环多久结算一次。</summary>
        internal float Tick;
        /// <summary>伤害：穿到位的人掉生命上限的几成（乘群系档位；打玩家换算成固定伤害见 DamageToPlayer，打怪见 DamageFor）。</summary>
        internal float Damage;
        internal BestiaryAbilityElement Element;
        internal BestiaryAbilityBuff Buff;
        internal float BuffChance;
        /// <summary>减速比例与秒数（区域里每次结算续一次）。</summary>
        internal float Slow, SlowSeconds;
        /// <summary>给自己（或号令时给手下）加的移速 / 伤害比例与秒数。</summary>
        internal float Speed, Power, BoostSeconds;
        /// <summary>减伤倍率（0..1，越小越硬）与正面半角（度）。</summary>
        internal float Guard, GuardHalfAngle;
        /// <summary>抛物水平速度（米 / 秒）。</summary>
        internal float Velocity;
        /// <summary>光环在主人倒下后在原地再留几秒（蜂群散开）。</summary>
        internal float Linger;
        internal BestiaryStrikeCenter Center;
        internal BestiaryLobThen Then;
        internal BestiaryBlinkMode Blink;
        /// <summary>狂暴（成群）至少几只同伴；落雷一次落几道（目标点周围错开）。</summary>
        internal int Crowd, Count = 1;
        /// <summary>蓄力 / 预警期间定住（移速压到 1 − RootSlow）。</summary>
        internal bool Root;
        /// <summary>
        /// 打中玩家时拽一下（米，2026-12-02）：正数往施放者那边拽（停在 PullStop 米外），负数往外推。
        /// 走官方强制移动，期间玩家按键不起作用，所以只许短促的一下（PullSeconds 在 [MinPullSeconds, MaxPullSeconds]）。
        /// </summary>
        internal float Pull, PullSeconds;
        /// <summary>闪现前先隐身几秒（模型沉下、不动不开火），到点再按 Blink 去处现身（2026-12-02）。0 = 当场闪。</summary>
        internal float Vanish;
        /// <summary>号令附带的区域半径（米）：号令成功后在目标脚下预警 Warn 秒放一块区域，效果取本招的伤害 / 减速（2026-12-02）。0 = 不放。</summary>
        internal float Area;
    }

    /// <summary>判断 Triggered 要的这一刻的状态（由 BestiaryEcologyAbilities 每秒填）。</summary>
    internal struct BestiaryTriggerInput
    {
        /// <summary>有一个敌对目标（官方 AI 盯着的，或者范围内的玩家）。</summary>
        internal bool HasTarget;
        /// <summary>官方 AI 正盯着这个目标。</summary>
        internal bool Engaged;
        internal float TargetDistance2;
        internal bool Fleeing;
        internal bool FirstHurt, HurtNow;
        internal bool Night;
        internal int Crowd;
    }

    /// <summary>出手的人有多疼：家族伤害倍率，加上按岚潮后的装备算的成数（0 = 按这张图该有的装备，1 = 6 级甲、47 血）。招式结算时人可能已经倒了，所以随招式一起带走。</summary>
    internal struct BestiaryMight
    {
        internal readonly float Family, Storm;
        internal BestiaryMight(float family, float storm) { Family = family; Storm = storm; }
    }

    internal static class BestiaryAbilityRules
    {
        // ---------------- 范围与节奏 ----------------
        /// <summary>离玩家这么远以内（米，水平）的成员才放招。</summary>
        internal const float ActiveRadius = 50f;
        /// <summary>刷出 / 现身之后至少等几秒才放第一招。</summary>
        internal const float FirstReadySeconds = 2f;
        /// <summary>扑击、抛物、目标点落招至少隔开这么远（贴脸时官方近战 / 开火自己处理）。</summary>
        internal const float MinCastRange = 3f;
        internal const float CrowdRadius = 8f;
        /// <summary>状态型狂暴（成群 / 入夜）每秒续这么久，条件一断最多再撑这么久。</summary>
        internal const float FrenzyRefresh = 1.6f;
        /// <summary>冲撞贴身判定（米，水平）。</summary>
        internal const float ContactRadius = 1.6f;
        /// <summary>打百兽志成员与官方角色时按这个比例折算（招式主要是给玩家的压力，误伤别的怪不该秒杀）。</summary>
        internal const float FoeShare = 0.5f;
        /// <summary>单招伤害比例上限（乘档位之前）。</summary>
        internal const float MaxDamage = 0.2f;
        internal const float MaxSlow = 0.6f;
        internal const float MaxSpeed = 1.2f;
        internal const float MaxPower = 0.5f;
        /// <summary>落在目标点上的伤害至少预警这么久；落在自己脚下 / 正前方的至少这么久；扑击蓄力至少这么久。</summary>
        internal const float MinTelegraphTarget = 0.8f, MinTelegraphSelf = 0.6f, MinRushWindup = 0.4f;
        /// <summary>蓄力定住时移速压掉的比例。</summary>
        internal const float RootSlow = 0.9f;
        /// <summary>抛物：弧顶高度、飞行时间范围、提前量（目标速度 × 飞行时间 × 比例，最多几米）。</summary>
        internal const float LobHeight = 2.2f, LobMinFlight = 0.55f, LobMaxFlight = 1.3f, LeadShare = 0.5f, LeadMax = 4f;
        /// <summary>伏击潜伏时地上痕迹的强度（0..1）。</summary>
        internal const float AmbushTelltale = 0.25f;
        /// <summary>照明弹落地后叫多远以内的同阵营同伴。</summary>
        internal const float FlareRally = 35f;
        /// <summary>一次落几道雷时，相邻两道隔几秒、离目标点多远。</summary>
        internal const float StaggerSeconds = 0.35f, StaggerRadius = 2.5f;
        /// <summary>闪现落点吸附可走面的半径；身后闪现时离目标多远由招式的 Radius 给。</summary>
        internal const float BlinkSnap = 3f;
        /// <summary>同时在场的预警 / 飞行物、区域、被减速的人各最多几个（池子在构造时建好）。</summary>
        internal const int MaxCasts = 12, MaxFields = 12, MaxSlows = 16;
        /// <summary>正面减伤 / 护盾挡下一发时，两次闪光之间至少隔几秒。</summary>
        internal const float GuardFlashGap = 0.25f;
        /// <summary>拽 / 推：一下最多几米、拽到离施放者几米就停、一下持续多久（官方强制移动期间玩家按键无效，所以要短）。</summary>
        internal const float MaxPull = 4f, PullStop = 1.8f, MinPullSeconds = 0.1f, MaxPullSeconds = 0.4f;
        /// <summary>光环拽人时，两次之间玩家至少有这么多倍的时间能自己走（Tick ≥ PullSeconds × 它）。</summary>
        internal const float AuraPullFreeRatio = 4f;
        /// <summary>闪现前隐身最长几秒。</summary>
        internal const float MaxVanish = 4f;

        // ---------------- 招式表 ----------------
        internal static readonly BestiaryAbility[] Catalog = BuildCatalog();

        private static BestiaryAbility[] BuildCatalog()
        {
            return new[]
            {
                // ---- 零号区（档位 1）----
                new BestiaryAbility { Id = "duckling_mob", NameCN = "一窝蜂", NameEN = "Mob Rush", Kind = BestiaryAbilityKind.Frenzy,
                    Trigger = BestiaryAbilityTrigger.Crowd, Style = BestiaryFxStyle.Dust, Crowd = 2, Speed = 0.2f, Power = 0.15f },
                new BestiaryAbility { Id = "pup_pounce", NameCN = "扑咬", NameEN = "Pounce", Kind = BestiaryAbilityKind.Rush,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Dust, Range = 9f, Cooldown = 8f, Warn = 0.45f,
                    Speed = 0.8f, BoostSeconds = 1.4f, Damage = 0.06f, Buff = BestiaryAbilityBuff.Bleed, BuffChance = 0.2f, Root = true },
                new BestiaryAbility { Id = "sling_sting", NameCN = "弹弓打腿", NameEN = "Shin Shot", Kind = BestiaryAbilityKind.OnHit,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Dust, Cooldown = 1f, Slow = 0.35f, SlowSeconds = 2.5f },
                new BestiaryAbility { Id = "lantern_smash", NameCN = "摔灯泼油", NameEN = "Lantern Spill", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.FirstHurt, Style = BestiaryFxStyle.Fire, Center = BestiaryStrikeCenter.Self,
                    Radius = 2.4f, Duration = 6f, Tick = 0.5f, Damage = 0.025f, Element = BestiaryAbilityElement.Fire,
                    Buff = BestiaryAbilityBuff.Burn, BuffChance = 0.2f },
                new BestiaryAbility { Id = "puddle_ambush", NameCN = "水塘伏击", NameEN = "Puddle Ambush", Kind = BestiaryAbilityKind.Ambush,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Water, Range = 7f, Speed = 0.3f, BoostSeconds = 4f },
                new BestiaryAbility { Id = "gold_glare", NameCN = "金光晃眼", NameEN = "Golden Glare", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Gold, Center = BestiaryStrikeCenter.Self,
                    Range = 9f, Cooldown = 12f, Warn = 0.35f, Radius = 6f, Slow = 0.3f, SlowSeconds = 2f },
                new BestiaryAbility { Id = "foreman_whistle", NameCN = "工头哨子", NameEN = "Foreman's Whistle", Kind = BestiaryAbilityKind.Command,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Gold, Range = 20f, Cooldown = 14f, Radius = 25f,
                    Speed = 0.5f, Power = 0.2f, BoostSeconds = 3f },

                // ---- 仓库区（档位 2）----
                new BestiaryAbility { Id = "crowbar_gash", NameCN = "撬棍豁口", NameEN = "Crowbar Gash", Kind = BestiaryAbilityKind.OnHit,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Dust, Cooldown = 1.5f,
                    Buff = BestiaryAbilityBuff.Bleed, BuffChance = 0.35f },
                new BestiaryAbility { Id = "tape_spit", NameCN = "吐胶带", NameEN = "Tape Spit", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Tape, Then = BestiaryLobThen.Field, Range = 14f,
                    Cooldown = 7f, Velocity = 12f, Radius = 2.2f, Duration = 5f, Tick = 0.25f, Slow = 0.45f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "crate_shield", NameCN = "货箱挡身", NameEN = "Crate Shield", Kind = BestiaryAbilityKind.Guard,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Dust, Guard = 0.4f, GuardHalfAngle = 70f },
                new BestiaryAbility { Id = "flashlight_sweep", NameCN = "手电一照", NameEN = "Flashlight Sweep", Kind = BestiaryAbilityKind.Alarm,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Flare, Range = 16f, Cooldown = 20f },
                new BestiaryAbility { Id = "leak_arc", NameCN = "漏电", NameEN = "Live Leak", Kind = BestiaryAbilityKind.Aura,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Spark, Radius = 2.6f, Tick = 0.5f, Damage = 0.02f,
                    Element = BestiaryAbilityElement.Electric, Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.12f },
                new BestiaryAbility { Id = "box_ambush", NameCN = "箱底偷袭", NameEN = "Under the Box", Kind = BestiaryAbilityKind.Ambush,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Dust, Range = 5f },
                // 卸货：喊一声，一箱货砸在你头顶（2026-12-04，原先和雏鸭领班一样只会吹哨）。
                new BestiaryAbility { Id = "chief_whistle", NameCN = "当头卸货", NameEN = "Drop Shipment", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Slam, Range = 18f, Cooldown = 9f, Warn = 1.3f,
                    Radius = 3f, Damage = 0.1f, Slow = 0.35f, SlowSeconds = 2f },

                // ---- 农场镇（档位 3）----
                new BestiaryAbility { Id = "hive_burst", NameCN = "蜂箱炸窝", NameEN = "Hive Burst", Kind = BestiaryAbilityKind.Aura,
                    Trigger = BestiaryAbilityTrigger.FirstHurt, Style = BestiaryFxStyle.Bees, Radius = 3.2f, Tick = 0.5f, Damage = 0.02f,
                    Element = BestiaryAbilityElement.Poison, Buff = BestiaryAbilityBuff.Poison, BuffChance = 0.15f, Linger = 8f },
                new BestiaryAbility { Id = "grain_spill", NameCN = "撒粮", NameEN = "Grain Spill", Kind = BestiaryAbilityKind.Spill,
                    Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Grain, Cooldown = 6f, Radius = 1.8f, Duration = 12f,
                    Speed = 0.4f, BoostSeconds = 3f },
                new BestiaryAbility { Id = "night_howl", NameCN = "夜嚎", NameEN = "Night Howl", Kind = BestiaryAbilityKind.Frenzy,
                    Trigger = BestiaryAbilityTrigger.Night, Style = BestiaryFxStyle.Ink, Speed = 0.25f, Power = 0.25f },
                new BestiaryAbility { Id = "pitchfork_lunge", NameCN = "草叉突刺", NameEN = "Pitchfork Lunge", Kind = BestiaryAbilityKind.Rush,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Dust, Range = 6f, Cooldown = 9f, Warn = 0.5f,
                    Speed = 0.9f, BoostSeconds = 0.9f, Damage = 0.08f, Buff = BestiaryAbilityBuff.Bleed, BuffChance = 0.5f, Root = true },
                new BestiaryAbility { Id = "mud_wade", NameCN = "甩一身泥", NameEN = "Mud Wake", Kind = BestiaryAbilityKind.Aura,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Mud, Radius = 3f, Tick = 0.25f,
                    Slow = 0.35f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "egg_toss", NameCN = "回头丢蛋", NameEN = "Egg Toss", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Gold, Then = BestiaryLobThen.Field, Range = 12f,
                    Cooldown = 5f, Velocity = 10f, Radius = 1.8f, Duration = 4f, Tick = 0.25f, Slow = 0.4f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "rancher_whistle", NameCN = "唤狼哨", NameEN = "Wolf Whistle", Kind = BestiaryAbilityKind.Command,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Gold, Range = 22f, Cooldown = 12f, Radius = 30f,
                    Speed = 0.7f, Power = 0.1f, BoostSeconds = 2.5f },

                // ---- J-Lab（档位 4）----
                new BestiaryAbility { Id = "mutant_lunge", NameCN = "感染扑击", NameEN = "Infected Lunge", Kind = BestiaryAbilityKind.Rush,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Acid, Range = 8f, Cooldown = 7f, Warn = 0.45f,
                    Speed = 0.7f, BoostSeconds = 1.2f, Damage = 0.07f, Element = BestiaryAbilityElement.Poison,
                    Buff = BestiaryAbilityBuff.Poison, BuffChance = 0.3f, Root = true },
                new BestiaryAbility { Id = "acid_spit", NameCN = "酸液", NameEN = "Acid Spit", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Acid, Then = BestiaryLobThen.Field, Range = 15f,
                    Cooldown = 6f, Velocity = 11f, Radius = 2.2f, Duration = 5f, Tick = 0.5f, Damage = 0.02f,
                    Element = BestiaryAbilityElement.Poison, Buff = BestiaryAbilityBuff.Poison, BuffChance = 0.2f },
                new BestiaryAbility { Id = "flame_sweep", NameCN = "清扫火舌", NameEN = "Purge Sweep", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Fire, Center = BestiaryStrikeCenter.Ahead, Range = 6f,
                    Cooldown = 8f, Warn = 0.8f, Radius = 3f, Damage = 0.08f, Element = BestiaryAbilityElement.Fire,
                    Buff = BestiaryAbilityBuff.Burn, BuffChance = 0.6f, Root = true },
                new BestiaryAbility { Id = "night_screech", NameCN = "夜啸", NameEN = "Night Screech", Kind = BestiaryAbilityKind.Alarm,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Ink, Range = 14f, Cooldown = 18f, Radius = 8f,
                    Slow = 0.2f, SlowSeconds = 2f },
                new BestiaryAbility { Id = "static_burst", NameCN = "临终放电", NameEN = "Dying Discharge", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Death, Style = BestiaryFxStyle.Spark, Center = BestiaryStrikeCenter.Self, Warn = 1.5f,
                    Radius = 3.2f, Damage = 0.14f, Element = BestiaryAbilityElement.Electric, Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.5f },
                new BestiaryAbility { Id = "jar_ambush", NameCN = "破罐扑出", NameEN = "Specimen Jar", Kind = BestiaryAbilityKind.Ambush,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Glass, Range = 6f },
                new BestiaryAbility { Id = "stun_shield", NameCN = "电磁盾", NameEN = "Stun Shield", Kind = BestiaryAbilityKind.Shield,
                    Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Spark, Cooldown = 14f, Duration = 4f, Guard = 0.35f,
                    Warn = 0.6f, Radius = 3f, Damage = 0.1f, Element = BestiaryAbilityElement.Electric, Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.4f },

                // ---- 37 号实验区（档位 4）----
                new BestiaryAbility { Id = "frost_round", NameCN = "冻弹", NameEN = "Frost Round", Kind = BestiaryAbilityKind.OnHit,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Frost, Cooldown = 1.5f, Slow = 0.4f, SlowSeconds = 3f },
                new BestiaryAbility { Id = "bear_charge", NameCN = "熊冲", NameEN = "Bear Charge", Kind = BestiaryAbilityKind.Rush,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Slam, Range = 12f, Cooldown = 10f, Warn = 0.7f,
                    Speed = 1f, BoostSeconds = 1.6f, Damage = 0.12f, Slow = 0.3f, SlowSeconds = 1.5f, Root = true },
                new BestiaryAbility { Id = "ice_trap", NameCN = "脚下结冰", NameEN = "Black Ice", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Frost, Center = BestiaryStrikeCenter.Self, Cooldown = 10f,
                    Radius = 2.2f, Duration = 6f, Tick = 0.25f, Slow = 0.45f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "frost_aura", NameCN = "寒气", NameEN = "Grave Chill", Kind = BestiaryAbilityKind.Aura,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Frost, Radius = 2.6f, Tick = 0.25f,
                    Slow = 0.3f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "snowball", NameCN = "雪球", NameEN = "Snowball", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Frost, Then = BestiaryLobThen.Strike, Range = 16f,
                    Cooldown = 4f, Velocity = 14f, Radius = 1.4f, Damage = 0.04f, Slow = 0.4f, SlowSeconds = 2f },
                new BestiaryAbility { Id = "aurora_blink", NameCN = "极光一闪", NameEN = "Aurora Step", Kind = BestiaryAbilityKind.Blink,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Aurora, Blink = BestiaryBlinkMode.Away, Range = 10f,
                    Cooldown = 6f, Radius = 12f },
                new BestiaryAbility { Id = "flare_mark", NameCN = "照明弹", NameEN = "Flare Mark", Kind = BestiaryAbilityKind.Flare,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Flare, Range = 30f, Cooldown = 25f, Velocity = 12f,
                    Radius = 3f, Duration = 8f },

                // ---- 风暴区（档位 5）----
                new BestiaryAbility { Id = "rod_lightning", NameCN = "引雷", NameEN = "Lightning Rod", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Lightning, Center = BestiaryStrikeCenter.Target, Range = 11f,
                    Cooldown = 6f, Warn = 1.1f, Radius = 2.4f, Damage = 0.12f, Element = BestiaryAbilityElement.Electric,
                    Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.4f },
                new BestiaryAbility { Id = "arc_round", NameCN = "电弧弹", NameEN = "Arc Round", Kind = BestiaryAbilityKind.OnHit,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Spark, Cooldown = 1f,
                    Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.35f },
                new BestiaryAbility { Id = "storm_pounce", NameCN = "雷扑", NameEN = "Storm Pounce", Kind = BestiaryAbilityKind.Rush,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Spark, Range = 10f, Cooldown = 8f, Warn = 0.4f,
                    Speed = 0.9f, BoostSeconds = 1.2f, Damage = 0.07f, Element = BestiaryAbilityElement.Electric,
                    Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.4f, Root = true },
                new BestiaryAbility { Id = "ghost_blink", NameCN = "闪到背后", NameEN = "Behind You", Kind = BestiaryAbilityKind.Blink,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Ink, Blink = BestiaryBlinkMode.Behind, Range = 12f,
                    Cooldown = 10f, Radius = 2.5f },
                new BestiaryAbility { Id = "eye_gust", NameCN = "风眼", NameEN = "Eye of the Gale", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Wind, Center = BestiaryStrikeCenter.Target, Range = 12f,
                    Cooldown = 9f, Warn = 0.9f, Radius = 3f, Duration = 4f, Tick = 0.5f, Damage = 0.02f, Slow = 0.35f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "thunder_call", NameCN = "唤雷", NameEN = "Thunder Call", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Lightning, Center = BestiaryStrikeCenter.Target, Range = 14f,
                    Cooldown = 7f, Warn = 1f, Radius = 2.6f, Damage = 0.1f, Element = BestiaryAbilityElement.Electric,
                    Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.3f, Count = 3 },
                new BestiaryAbility { Id = "warden_slam", NameCN = "震地", NameEN = "Ground Slam", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Slam, Center = BestiaryStrikeCenter.Self, Range = 5f,
                    Cooldown = 9f, Warn = 0.9f, Radius = 3.4f, Damage = 0.12f, Slow = 0.35f, SlowSeconds = 2f, Root = true },

                // ---- 末班编组站（Mod 图，档位 2）----
                // 扳手：一下砸得迈不开腿，但只有一小会儿（弹弓打腿是轻轻地、久久地拖着）。
                new BestiaryAbility { Id = "wrench_knee", NameCN = "扳手砸腿", NameEN = "Wrench to the Knee", Kind = BestiaryAbilityKind.OnHit,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Slam, Cooldown = 4f, Slow = 0.55f, SlowSeconds = 0.9f },
                // 举旗：叫来的同伴还一起加速冲过来（2026-12-02，和夜班保安的手电区分开）。
                new BestiaryAbility { Id = "flag_signal", NameCN = "举旗报位", NameEN = "Flag Signal", Kind = BestiaryAbilityKind.Alarm,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Flare, Range = 16f, Cooldown = 20f, Speed = 0.3f,
                    BoostSeconds = 4f },
                new BestiaryAbility { Id = "boxcar_ambush", NameCN = "车皮里扑出", NameEN = "Boxcar Ambush", Kind = BestiaryAbilityKind.Ambush,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Dust, Range = 6f, Speed = 0.3f, BoostSeconds = 3f },
                // 灯灭：先黑下去不见人 1.2 秒，再在你当时的身后亮出来（2026-12-02，和雷光幽灵的当场闪区分开）。
                new BestiaryAbility { Id = "lamp_out_blink", NameCN = "灯灭一闪", NameEN = "Lights Out", Kind = BestiaryAbilityKind.Blink,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Ink, Blink = BestiaryBlinkMode.Behind, Range = 12f,
                    Cooldown = 11f, Radius = 2.5f, Vanish = 1.2f },
                new BestiaryAbility { Id = "bottle_toss", NameCN = "扔酒瓶", NameEN = "Bottle Toss", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Glass, Then = BestiaryLobThen.Strike, Range = 14f, Cooldown = 5f,
                    Velocity = 12f, Radius = 1.6f, Damage = 0.05f, Buff = BestiaryAbilityBuff.Bleed, BuffChance = 0.2f },
                // 道钉：踩上去扎脚流血，不减速（冻伤拾荒者的冰才是走不动）。
                new BestiaryAbility { Id = "spike_scatter", NameCN = "撒道钉", NameEN = "Spike Scatter", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Dust, Center = BestiaryStrikeCenter.Self, Cooldown = 8f,
                    Radius = 2.4f, Duration = 6f, Tick = 0.6f, Damage = 0.015f, Buff = BestiaryAbilityBuff.Bleed, BuffChance = 0.2f },
                // 信号弹连着打三发，落地就烧（2026-12-04，原先和狙击组长的照明弹一模一样）。
                new BestiaryAbility { Id = "signal_flare", NameCN = "信号弹连射", NameEN = "Flare Volley", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Flare, Range = 22f, Cooldown = 12f, Warn = 1.1f,
                    Radius = 2.2f, Count = 3, Damage = 0.06f, Element = BestiaryAbilityElement.Fire, Buff = BestiaryAbilityBuff.Burn,
                    BuffChance = 0.25f },

                // ---- 潮闸镇（Mod 图，档位 3）----
                new BestiaryAbility { Id = "conch_toss", NameCN = "甩海螺", NameEN = "Conch Toss", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Water, Then = BestiaryLobThen.Strike, Range = 15f, Cooldown = 5f,
                    Velocity = 13f, Radius = 1.5f, Damage = 0.05f, Slow = 0.3f, SlowSeconds = 1.5f },
                // 捞钩：往你脚下甩钩子，钩中把人拽到跟前、可能流血（2026-12-02 名副其实：原先只是打中流血）。
                //   落点先预警、走开或翻滚躲得开；用落招不用抛物，同图普通家族的招式类别不撞（拾贝鸭是抛物）。
                new BestiaryAbility { Id = "drag_hook", NameCN = "捞钩", NameEN = "Drag Hook", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Water, Center = BestiaryStrikeCenter.Target, Range = 10f,
                    Cooldown = 9f, Warn = 0.9f, Radius = 1.4f, Damage = 0.04f, Buff = BestiaryAbilityBuff.Bleed, BuffChance = 0.4f,
                    Pull = 3.5f, PullSeconds = 0.3f },
                new BestiaryAbility { Id = "surf_pounce", NameCN = "扑浪", NameEN = "Surf Pounce", Kind = BestiaryAbilityKind.Rush,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Water, Range = 9f, Cooldown = 8f, Warn = 0.45f, Speed = 0.8f,
                    BoostSeconds = 1.4f, Damage = 0.07f, Slow = 0.3f, SlowSeconds = 1.5f, Root = true, Pull = -2.5f, PullSeconds = 0.25f },
                // 渔灯：灯光里每隔一会儿被往灯下扯一把（2026-12-02，原先是和冻尸一样的减速光环）。
                new BestiaryAbility { Id = "fishlamp_aura", NameCN = "渔灯", NameEN = "Fishing Lamp", Kind = BestiaryAbilityKind.Aura,
                    Trigger = BestiaryAbilityTrigger.Passive, Style = BestiaryFxStyle.Gold, Radius = 4.5f, Tick = 1.5f, Pull = 1.2f,
                    PullSeconds = 0.2f },
                // 臭水：站进去会中毒，不减速（和结冰、道钉分开）。
                new BestiaryAbility { Id = "drown_pool", NameCN = "一滩臭水", NameEN = "Foul Pool", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Water, Center = BestiaryStrikeCenter.Self, Cooldown = 12f,
                    Radius = 2.8f, Duration = 7f, Tick = 0.7f, Damage = 0.012f, Element = BestiaryAbilityElement.Poison,
                    Buff = BestiaryAbilityBuff.Poison, BuffChance = 0.2f },
                // 潜水：潜下去 3 秒不见人，再从远处冒出来（2026-12-02，原先和极光鸭的闪走一模一样）。
                new BestiaryAbility { Id = "pearl_dive", NameCN = "潜水", NameEN = "Pearl Dive", Kind = BestiaryAbilityKind.Blink,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Water, Blink = BestiaryBlinkMode.Away, Range = 10f,
                    Cooldown = 8f, Radius = 12f, Vanish = 3f },
                // 开闸：号令手下的同时在你脚下放水，积水里走不快（2026-12-02，原先只有号令）。
                new BestiaryAbility { Id = "sluice_call", NameCN = "开闸号令", NameEN = "Open the Sluice", Kind = BestiaryAbilityKind.Command,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Water, Range = 20f, Cooldown = 15f, Radius = 25f, Speed = 0.4f,
                    Power = 0.25f, BoostSeconds = 3.5f, Area = 3.5f, Warn = 1f, Duration = 6f, Tick = 0.25f, Slow = 0.4f, SlowSeconds = 0.6f },

                // ---- 天空岛（Mod 图，档位 5）----
                new BestiaryAbility { Id = "flock_dive", NameCN = "成群俯冲", NameEN = "Flock Dive", Kind = BestiaryAbilityKind.Rush,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Wind, Range = 10f, Cooldown = 7f, Warn = 0.4f, Speed = 0.9f,
                    BoostSeconds = 1.2f, Damage = 0.05f, Root = true },
                new BestiaryAbility { Id = "stardust_fall", NameCN = "星屑撒落", NameEN = "Stardust Fall", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Gold, Center = BestiaryStrikeCenter.Target, Range = 12f,
                    Cooldown = 9f, Warn = 0.9f, Radius = 2.6f, Duration = 4f, Tick = 0.5f, Damage = 0.02f, Slow = 0.25f, SlowSeconds = 0.6f },
                // 雾里走：挨一下就散进雾里，再从打它的人身后走出来（2026-12-04，原先和极光鸭一样见人就闪开）。
                new BestiaryAbility { Id = "fog_blink", NameCN = "雾里走", NameEN = "Walk the Fog", Kind = BestiaryAbilityKind.Blink,
                    Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Wind, Blink = BestiaryBlinkMode.Behind, Range = 14f,
                    Cooldown = 7f, Radius = 3f, Vanish = 0.9f },
                new BestiaryAbility { Id = "dove_alarm", NameCN = "放鸽报信", NameEN = "Dove Alarm", Kind = BestiaryAbilityKind.Alarm,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Wind, Range = 18f, Cooldown = 20f },

                // ---- 巢穴主（招牌怪物，计划 6.2；身体自制、官方 AI 停用，只用不靠官方移动的几类：砸地、抛物、区域）----
                new BestiaryAbility { Id = "rust_slam", NameCN = "锈泥砸地", NameEN = "Rust Slam", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Mud, Center = BestiaryStrikeCenter.Self, Range = 7f,
                    Cooldown = 7f, Warn = 0.9f, Radius = 3.6f, Damage = 0.1f, Slow = 0.3f, SlowSeconds = 1.5f, Root = true },
                new BestiaryAbility { Id = "crate_sweep", NameCN = "货堆横扫", NameEN = "Crate Sweep", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Slam, Center = BestiaryStrikeCenter.Ahead, Range = 7f,
                    Cooldown = 8f, Warn = 0.9f, Radius = 3.4f, Damage = 0.11f, Root = true },
                new BestiaryAbility { Id = "coal_toss", NameCN = "抛煤块", NameEN = "Coal Toss", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Fire, Then = BestiaryLobThen.Strike, Range = 16f,
                    Cooldown = 5f, Velocity = 12f, Radius = 1.8f, Damage = 0.07f, Element = BestiaryAbilityElement.Fire,
                    Buff = BestiaryAbilityBuff.Burn, BuffChance = 0.3f },
                new BestiaryAbility { Id = "straw_blaze", NameCN = "燃麦秆", NameEN = "Burning Straw", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Fire, Center = BestiaryStrikeCenter.Self, Cooldown = 10f,
                    Radius = 3f, Duration = 6f, Tick = 0.5f, Damage = 0.025f, Element = BestiaryAbilityElement.Fire,
                    Buff = BestiaryAbilityBuff.Burn, BuffChance = 0.25f },
                new BestiaryAbility { Id = "mud_burst", NameCN = "滩涂突袭", NameEN = "Mudflat Burst", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Mud, Center = BestiaryStrikeCenter.Target, Range = 12f,
                    Cooldown = 8f, Warn = 1.1f, Radius = 2.6f, Damage = 0.11f, Slow = 0.35f, SlowSeconds = 1.5f },
                new BestiaryAbility { Id = "vat_spray", NameCN = "培养液", NameEN = "Vat Spray", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Acid, Then = BestiaryLobThen.Field, Range = 15f,
                    Cooldown = 7f, Velocity = 11f, Radius = 2.4f, Duration = 5f, Tick = 0.5f, Damage = 0.02f,
                    Element = BestiaryAbilityElement.Poison, Buff = BestiaryAbilityBuff.Poison, BuffChance = 0.3f },
                new BestiaryAbility { Id = "ice_breach", NameCN = "破冰而出", NameEN = "Ice Breach", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Frost, Center = BestiaryStrikeCenter.Target, Range = 12f,
                    Cooldown = 8f, Warn = 1.1f, Radius = 2.6f, Damage = 0.12f, Slow = 0.4f, SlowSeconds = 2f },
                new BestiaryAbility { Id = "chain_lightning", NameCN = "连锁闪电", NameEN = "Chain Lightning", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Lightning, Center = BestiaryStrikeCenter.Target, Range = 13f,
                    Cooldown = 6f, Warn = 1f, Radius = 2.2f, Damage = 0.11f, Element = BestiaryAbilityElement.Electric,
                    Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.4f, Count = 3 },
                new BestiaryAbility { Id = "pumice_toss", NameCN = "抛浮石", NameEN = "Pumice Toss", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Slam, Then = BestiaryLobThen.Strike, Range = 18f,
                    Cooldown = 5f, Velocity = 13f, Radius = 2f, Damage = 0.09f },

                // ---- 世界事件专属（P8）：赤月夜九种团落地震一下（弹跳走法的 RangeMax 2.5 m、Warn 1.2 秒），斥候无人机见人闪一下报信 ----
                new BestiaryAbility { Id = "bloodmud_slam", NameCN = "血泥砸地", NameEN = "Blood Mud Slam", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Mud, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.04f, Buff = BestiaryAbilityBuff.Bleed, BuffChance = 0.3f, Root = true },
                new BestiaryAbility { Id = "rustwater_slam", NameCN = "锈水溅落", NameEN = "Rust Water Splash", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Water, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.035f, Element = BestiaryAbilityElement.Poison, Buff = BestiaryAbilityBuff.Poison, BuffChance = 0.25f, Root = true },
                new BestiaryAbility { Id = "coalslurry_slam", NameCN = "煤浆压地", NameEN = "Coal Slurry Press", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Dust, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.04f, Slow = 0.3f, SlowSeconds = 1f, Root = true },
                new BestiaryAbility { Id = "wheatmash_slam", NameCN = "麦浆糊地", NameEN = "Wheat Mash Smear", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Grain, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.035f, Slow = 0.35f, SlowSeconds = 1.2f, Root = true },
                new BestiaryAbility { Id = "tidefoam_slam", NameCN = "潮沫拍岸", NameEN = "Tide Foam Slap", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Water, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.04f, Slow = 0.3f, SlowSeconds = 1f, Root = true },
                new BestiaryAbility { Id = "gel_slam", NameCN = "胶质黏地", NameEN = "Gel Glue", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Acid, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.035f, Element = BestiaryAbilityElement.Poison, Buff = BestiaryAbilityBuff.Poison, BuffChance = 0.3f, Root = true },
                new BestiaryAbility { Id = "frostslush_slam", NameCN = "冻浆碎地", NameEN = "Frost Slush Crack", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Frost, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.04f, Slow = 0.45f, SlowSeconds = 1.2f, Root = true },
                new BestiaryAbility { Id = "thunderslush_slam", NameCN = "雷浆炸地", NameEN = "Thunder Slush Burst", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Lightning, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.04f, Element = BestiaryAbilityElement.Electric, Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.3f, Root = true },
                new BestiaryAbility { Id = "cloudfluff_slam", NameCN = "云絮扑落", NameEN = "Cloud Fluff Drop", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Wind, Center = BestiaryStrikeCenter.Self, Range = 2.5f,
                    Cooldown = 3.5f, Warn = 1.2f, Radius = 2.5f, Damage = 0.03f, Slow = 0.25f, SlowSeconds = 1f, Root = true },
                new BestiaryAbility { Id = "scout_flash", NameCN = "警报闪", NameEN = "Alarm Flash", Kind = BestiaryAbilityKind.Alarm,
                    Trigger = BestiaryAbilityTrigger.Spotted, Style = BestiaryFxStyle.Flare, Range = 20f, Cooldown = 15f },

                // ---- 拟态（P11，每群系一只；现形那一扑借 BestiaryMechanicJudge.MimicPounce，这里是本群系的那一招）----
                new BestiaryAbility { Id = "splinter_spray", NameCN = "木刺迸射", NameEN = "Splinter Spray", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Dust, Center = BestiaryStrikeCenter.Self, Range = 4f,
                    Cooldown = 7f, Warn = 0.7f, Radius = 2.6f, Damage = 0.06f, Buff = BestiaryAbilityBuff.Bleed, BuffChance = 0.3f, Root = true },
                new BestiaryAbility { Id = "carton_crush", NameCN = "纸箱压顶", NameEN = "Carton Crush", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Slam, Center = BestiaryStrikeCenter.Target, Range = 10f,
                    Cooldown = 8f, Warn = 0.9f, Radius = 2f, Damage = 0.08f },
                new BestiaryAbility { Id = "strap_lash", NameCN = "行李带抽", NameEN = "Strap Lash", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Tape, Center = BestiaryStrikeCenter.Ahead, Range = 5f,
                    Cooldown = 6f, Warn = 0.6f, Radius = 2.2f, Damage = 0.06f, Slow = 0.35f, SlowSeconds = 1.5f, Root = true },
                new BestiaryAbility { Id = "chaff_burst", NameCN = "谷壳扑面", NameEN = "Chaff Burst", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Grain, Center = BestiaryStrikeCenter.Self, Range = 5f,
                    Cooldown = 10f, Radius = 2.6f, Duration = 4f, Tick = 0.5f, Slow = 0.3f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "brine_slosh", NameCN = "泼鱼水", NameEN = "Brine Slosh", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Water, Then = BestiaryLobThen.Field, Range = 12f, Cooldown = 8f,
                    Velocity = 11f, Radius = 2.2f, Duration = 4f, Tick = 0.5f, Slow = 0.35f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "spark_short", NameCN = "器材短路", NameEN = "Short Circuit", Kind = BestiaryAbilityKind.Aura,
                    Trigger = BestiaryAbilityTrigger.FirstHurt, Style = BestiaryFxStyle.Spark, Radius = 2.4f, Tick = 0.5f, Damage = 0.015f,
                    Element = BestiaryAbilityElement.Electric, Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.2f },
                new BestiaryAbility { Id = "frost_seal", NameCN = "冷柜寒气", NameEN = "Cold Seal", Kind = BestiaryAbilityKind.Field,
                    Trigger = BestiaryAbilityTrigger.Hurt, Style = BestiaryFxStyle.Frost, Center = BestiaryStrikeCenter.Self, Cooldown = 10f,
                    Radius = 2.6f, Duration = 5f, Tick = 0.5f, Slow = 0.4f, SlowSeconds = 0.6f },
                new BestiaryAbility { Id = "breaker_arc", NameCN = "跳闸电弧", NameEN = "Breaker Arc", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Lightning, Center = BestiaryStrikeCenter.Target, Range = 12f,
                    Cooldown = 7f, Warn = 1f, Radius = 2.2f, Damage = 0.1f, Element = BestiaryAbilityElement.Electric,
                    Buff = BestiaryAbilityBuff.Electric, BuffChance = 0.35f },
                new BestiaryAbility { Id = "cloud_puff", NameCN = "云絮迷眼", NameEN = "Cloud Puff", Kind = BestiaryAbilityKind.Lob,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Wind, Then = BestiaryLobThen.Strike, Range = 14f, Cooldown = 6f,
                    Velocity = 12f, Radius = 1.8f, Damage = 0.06f, Slow = 0.3f, SlowSeconds = 1.5f },

                // ---- 风痕（全图共用，PC2）：风暴区用这一条；别的图按群系借本地家族的招（StormSurgeRules.WindscarAbilityFor） ----
                new BestiaryAbility { Id = "windscar_gale", NameCN = "裂风", NameEN = "Rending Gale", Kind = BestiaryAbilityKind.Strike,
                    Trigger = BestiaryAbilityTrigger.Near, Style = BestiaryFxStyle.Wind, Center = BestiaryStrikeCenter.Target, Range = 12f,
                    Cooldown = 7f, Warn = 1f, Radius = 2.6f, Damage = 0.08f, Slow = 0.3f, SlowSeconds = 1.2f },
            };
        }

        /// <summary>按 id 找招式；没有返回 null。只在读数据表与建习性层时调（一趟一次），60 条顺序找，不另建静态缓存。</summary>
        internal static BestiaryAbility Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Catalog.Length; i++)
            {
                BestiaryAbility a = Catalog[i];
                if (a != null && string.Equals(a.Id, id, StringComparison.Ordinal)) return a;
            }
            return null;
        }

        /// <summary>只有精英能用的类别（号令要有手下、照明弹叫的是手下）。</summary>
        internal static bool EliteOnly(BestiaryAbilityKind kind)
        {
            return kind == BestiaryAbilityKind.Command || kind == BestiaryAbilityKind.Flare;
        }

        // ---------------- 伤害 ----------------

        /// <summary>群系档位 1–6 → 0.8–1.3。</summary>
        internal static float TierFactor(int tier)
        {
            if (tier < 1) tier = 1;
            if (tier > 6) tier = 6;
            return 0.8f + 0.1f * (tier - 1);
        }

        /// <summary>一招打在受害者身上多少：生命上限 × 比例 × 档位 × 家族伤害倍率（打玩家以外的再 × FoeShare），至少 1。比例为 0 的招式不打伤害。</summary>
        internal static float DamageFor(BestiaryAbility a, float victimMaxHealth, int tier, float familyDamage, bool victimIsPlayer)
        {
            if (a == null || !(a.Damage > 0f) || !(victimMaxHealth > 0f)) return 0f;
            float share = Math.Min(a.Damage, MaxDamage) * TierFactor(tier) * Clamp(familyDamage, 0.5f, 1.5f);
            if (!victimIsPlayer) share *= FoeShare;
            return Math.Max(1f, victimMaxHealth * share);
        }

        /// <summary>各档地图该有的护甲：和同档群系头甲一个数（名册 2.3，2–6 级）。</summary>
        internal static float GearArmor(int tier) { return 1f + Clamp(tier, 1f, 5f); }

        /// <summary>打到那一档时主角大概有多少生命：40 起步，最高一档 47。</summary>
        internal static float GearHealth(int tier) { return 40f + 1.75f * (Clamp(tier, 1f, 5f) - 1f); }

        /// <summary>
        /// 「穿到位的人掉几成」换成固定伤害，之后走官方护甲公式（伤害 × 2 ÷ (护甲 + 2)）。
        /// storm 是按岚潮后的装备算的成数：岚染的敌人不看在哪张图，一律按最高一档的护甲和生命。
        /// </summary>
        internal static float Geared(float share, int tier, float storm)
        {
            storm = Clamp(storm, 0f, 1f);
            float armor = GearArmor(tier), health = GearHealth(tier);
            armor += (GearArmor(5) - armor) * storm;
            health += (GearHealth(5) - health) * storm;
            return share * health * (armor + 2f) * 0.5f;
        }

        /// <summary>一招打在玩家身上的固定伤害（还没过护甲）。比例为 0 的招式不打伤害。</summary>
        internal static float DamageToPlayer(BestiaryAbility a, int tier, BestiaryMight might)
        {
            return Geared(DamageFor(a, 1000f, tier, might.Family, true) / 1000f, tier, might.Storm);
        }

        // ---------------- 几何 ----------------

        /// <summary>水平方向 to（从自己指向打它的人）在 forward 的 halfAngle 度以内算正面。forward 或 to 为零向量时不算。</summary>
        internal static bool InFront(float forwardX, float forwardZ, float toX, float toZ, float halfAngleDegrees)
        {
            float f2 = forwardX * forwardX + forwardZ * forwardZ;
            float t2 = toX * toX + toZ * toZ;
            if (f2 < 1e-6f || t2 < 1e-6f) return false;
            float cos = (forwardX * toX + forwardZ * toZ) / (float)Math.Sqrt(f2 * t2);
            return cos >= (float)Math.Cos(halfAngleDegrees * Math.PI / 180.0) - 1e-5f;
        }

        /// <summary>正面减伤 / 护盾的受伤倍率：护盾开着全向生效；否则 Guard 类在正面生效；都不成立为 1。</summary>
        internal static float GuardScale(BestiaryAbility a, bool front, bool shieldUp)
        {
            if (a == null || !(a.Guard > 0f) || a.Guard >= 1f) return 1f;
            if (a.Kind == BestiaryAbilityKind.Shield) return shieldUp ? a.Guard : 1f;
            if (a.Kind == BestiaryAbilityKind.Guard) return front ? a.Guard : 1f;
            return 1f;
        }

        /// <summary>抛物飞行时间：水平距离 / 速度，夹在 [LobMinFlight, LobMaxFlight]。</summary>
        internal static float LobFlight(float distance, float velocity)
        {
            if (!(velocity > 0f)) return LobMaxFlight;
            return Clamp(distance / velocity, LobMinFlight, LobMaxFlight);
        }

        /// <summary>抛物弧线上 t（0..1）处的位置：水平线性插值，高度在两端的线性插值上加 4·h·t·(1−t)。</summary>
        internal static void LobPoint(float ax, float ay, float az, float bx, float by, float bz, float t, out float x, out float y, out float z)
        {
            t = Clamp(t, 0f, 1f);
            x = ax + (bx - ax) * t;
            z = az + (bz - az) * t;
            y = ay + (by - ay) * t + 4f * LobHeight * t * (1f - t);
        }

        /// <summary>提前量落点：目标位置 + 水平速度 × 飞行时间 × LeadShare，偏移不超过 LeadMax 米。</summary>
        internal static void LeadPoint(float tx, float tz, float vx, float vz, float flight, out float x, out float z)
        {
            float dx = vx * flight * LeadShare, dz = vz * flight * LeadShare;
            float d2 = dx * dx + dz * dz;
            if (d2 > LeadMax * LeadMax)
            {
                float k = LeadMax / (float)Math.Sqrt(d2);
                dx *= k;
                dz *= k;
            }
            x = tx + dx;
            z = tz + dz;
        }

        /// <summary>目标身后 distance 米：背对它的瞄准方向；瞄准方向读不到时取「从自己指向目标」的方向（落在目标另一侧）。</summary>
        internal static void BehindPoint(float targetX, float targetZ, float aimX, float aimZ, float fromX, float fromZ, float distance, out float x, out float z)
        {
            float a2 = aimX * aimX + aimZ * aimZ;
            float dx, dz;
            if (a2 > 1e-6f)
            {
                float k = 1f / (float)Math.Sqrt(a2);
                dx = -aimX * k;
                dz = -aimZ * k;
            }
            else
            {
                dx = targetX - fromX;
                dz = targetZ - fromZ;
                float d2 = dx * dx + dz * dz;
                if (d2 < 1e-6f) { dx = 0f; dz = -1f; }
                else
                {
                    float k = 1f / (float)Math.Sqrt(d2);
                    dx *= k;
                    dz *= k;
                }
            }
            x = targetX + dx * distance;
            z = targetZ + dz * distance;
        }

        /// <summary>一次落几道时第 k 道相对目标点的偏移：第 0 道正中，之后绕目标点按散列角度、StaggerRadius 米。</summary>
        internal static void StaggerOffset(int seed, int salt, int k, out float dx, out float dz)
        {
            if (k <= 0) { dx = 0f; dz = 0f; return; }
            uint h = unchecked((uint)(seed * 73856093) ^ (uint)(salt * 19349663) ^ (uint)(k * 83492791));
            h ^= h >> 13;
            h = unchecked(h * 0x5bd1e995u);
            h ^= h >> 15;
            double angle = (h % 3600u) / 3600.0 * 2.0 * Math.PI;
            dx = (float)Math.Cos(angle) * StaggerRadius;
            dz = (float)Math.Sin(angle) * StaggerRadius;
        }

        // ---------------- 减速 ----------------

        /// <summary>
        /// 同一个人的减速合并：amount 是现在挂着的比例（没挂为 0）、until 是它的截止时刻。
        /// 还没过期时取更强的比例、截止时刻取更晚的；已过期（还没来得及摘）就换成新的。比例夹在 [0, MaxSlow]。
        /// 返回 true 表示比例变了（要摘掉旧的官方修饰、按新比例重挂）；只续时长时返回 false。
        /// </summary>
        internal static bool MergeSlow(float amount, float until, float now, float addAmount, float addUntil, out float mergedAmount, out float mergedUntil)
        {
            addAmount = Clamp(addAmount, 0f, MaxSlow);
            if (until <= now || !(amount > 0f))
            {
                mergedAmount = addAmount;
                mergedUntil = addUntil;
                return !(Math.Abs(addAmount - amount) < 1e-5f);
            }
            mergedAmount = Math.Max(amount, addAmount);
            mergedUntil = Math.Max(until, addUntil);
            return !(Math.Abs(mergedAmount - amount) < 1e-5f);
        }

        // ---------------- 触发 ----------------

        internal static bool Ready(float readyAt, float now) { return now >= readyAt; }

        /// <summary>这一类招式放出去时要不要与目标隔开 MinCastRange（扑击、抛物、落在目标点上的）。</summary>
        internal static bool NeedsGap(BestiaryAbility a)
        {
            if (a == null) return false;
            if (a.Kind == BestiaryAbilityKind.Rush || a.Kind == BestiaryAbilityKind.Lob) return true;
            return (a.Kind == BestiaryAbilityKind.Strike || a.Kind == BestiaryAbilityKind.Field) && a.Center == BestiaryStrikeCenter.Target;
        }

        /// <summary>
        /// 每秒判一次的触发条件（冷却另由 Ready 判）。Passive 一律 false（被动类别不走这里）；Death 由倒下处理，这里 false；
        /// FirstHurt / Hurt 只在挨打那一下由挨打处理传 true。
        /// </summary>
        internal static bool Triggered(BestiaryAbility a, BestiaryTriggerInput s)
        {
            if (a == null) return false;
            switch (a.Trigger)
            {
                case BestiaryAbilityTrigger.Near:
                case BestiaryAbilityTrigger.Spotted:
                {
                    if (!s.HasTarget) return false;
                    if (a.Trigger == BestiaryAbilityTrigger.Near ? !s.Engaged : !(s.Engaged || s.Fleeing)) return false;
                    if (s.TargetDistance2 > a.Range * a.Range) return false;
                    return !NeedsGap(a) || s.TargetDistance2 >= MinCastRange * MinCastRange;
                }
                case BestiaryAbilityTrigger.FirstHurt: return s.FirstHurt;
                case BestiaryAbilityTrigger.Hurt: return s.HurtNow;
                case BestiaryAbilityTrigger.Night: return s.Night;
                case BestiaryAbilityTrigger.Crowd: return a.Crowd > 0 && s.Crowd >= a.Crowd;
                default: return false;
            }
        }

        // ---------------- 校验 ----------------

        /// <summary>招式表自身的校验：数值范围、各类别必填项、预警下限。合法返回 null。</summary>
        internal static string Validate(BestiaryAbility a)
        {
            if (a == null || string.IsNullOrEmpty(a.Id)) return "招式缺 id";
            string id = a.Id;
            if (string.IsNullOrEmpty(a.NameCN) || string.IsNullOrEmpty(a.NameEN)) return "招式缺名字: " + id;
            if (a.Kind == BestiaryAbilityKind.None) return "招式没有类别: " + id;
            if (a.Cooldown < 0f || a.Range < 0f || a.Radius < 0f || a.Warn < 0f || a.Duration < 0f || a.Tick < 0f || a.SlowSeconds < 0f
                || a.BoostSeconds < 0f || a.Velocity < 0f || a.Linger < 0f || a.Crowd < 0 || a.Count < 1)
                return "招式数值不能为负: " + id;
            if (a.Damage < 0f || a.Damage > MaxDamage) return "伤害比例超出 [0, " + MaxDamage + "]: " + id;
            if (a.Slow < 0f || a.Slow > MaxSlow) return "减速超出 [0, " + MaxSlow + "]: " + id;
            if (a.Speed < 0f || a.Speed > MaxSpeed || a.Power < 0f || a.Power > MaxPower) return "加速 / 加伤超出范围: " + id;
            if (a.BuffChance < 0f || a.BuffChance > 1f || (a.Buff == BestiaryAbilityBuff.None) != !(a.BuffChance > 0f)) return "附带状态与概率要一起写: " + id;
            if ((a.Slow > 0f) != (a.SlowSeconds > 0f)) return "减速比例与秒数要一起写: " + id;
            if ((a.Speed > 0f || a.Power > 0f) != (a.BoostSeconds > 0f) && a.Kind != BestiaryAbilityKind.Frenzy) return "加速 / 加伤与秒数要一起写: " + id;
            if (a.Count > 1 && !(a.Kind == BestiaryAbilityKind.Strike && a.Center == BestiaryStrikeCenter.Target)) return "多道只给落在目标点的落招: " + id;
            if (a.Guard != 0f && a.Kind != BestiaryAbilityKind.Guard && a.Kind != BestiaryAbilityKind.Shield) return "只有正面减伤与护盾写 guard: " + id;
            if (a.Linger > 0f && a.Kind != BestiaryAbilityKind.Aura) return "只有光环写 linger: " + id;
            if (a.Root && a.Kind != BestiaryAbilityKind.Rush && a.Kind != BestiaryAbilityKind.Strike) return "只有扑击与落招能蓄力定住: " + id;
            if (a.Pull != 0f)
            {
                if (a.Kind != BestiaryAbilityKind.Lob && a.Kind != BestiaryAbilityKind.Strike && a.Kind != BestiaryAbilityKind.Rush && a.Kind != BestiaryAbilityKind.Aura)
                    return "只有抛物、落招、扑击与光环能拽人: " + id;
                if (Math.Abs(a.Pull) > MaxPull || a.PullSeconds < MinPullSeconds || a.PullSeconds > MaxPullSeconds) return "拽人距离或时长超出范围: " + id;
                if (a.Kind == BestiaryAbilityKind.Aura && a.Tick < a.PullSeconds * AuraPullFreeRatio) return "光环拽人太密，玩家走不出去: " + id;
            }
            else if (a.PullSeconds != 0f) return "拽人时长与距离要一起写: " + id;
            if (a.Vanish != 0f && (a.Kind != BestiaryAbilityKind.Blink || a.Vanish < 0f || a.Vanish > MaxVanish)) return "只有闪现能先隐身，且不超过上限: " + id;
            if (a.Area != 0f && a.Kind != BestiaryAbilityKind.Command) return "只有号令写附带区域: " + id;
            bool hits = a.Damage > 0f || a.Slow > 0f || a.Buff != BestiaryAbilityBuff.None || a.Pull != 0f;
            switch (a.Kind)
            {
                case BestiaryAbilityKind.OnHit:
                    if (a.Trigger != BestiaryAbilityTrigger.Passive || !(a.Cooldown > 0f) || a.Damage > 0f || !(a.Slow > 0f || a.Buff != BestiaryAbilityBuff.None))
                        return "命中附带：被动、要有间隔、只附带减速或状态: " + id;
                    break;
                case BestiaryAbilityKind.Strike:
                    if (a.Trigger != BestiaryAbilityTrigger.Near && a.Trigger != BestiaryAbilityTrigger.Spotted && a.Trigger != BestiaryAbilityTrigger.Death)
                        return "落招只在 near / spotted / death 触发: " + id;
                    if (!(a.Radius > 0f) || !hits) return "落招要有半径与效果: " + id;
                    if (a.Trigger != BestiaryAbilityTrigger.Death && !(a.Cooldown > 0f)) return "落招要有冷却: " + id;
                    if (a.Trigger != BestiaryAbilityTrigger.Death && !(a.Range > 0f)) return "落招要有触发距离: " + id;
                    if (a.Damage > 0f && a.Warn < (a.Center == BestiaryStrikeCenter.Target ? MinTelegraphTarget : MinTelegraphSelf)) return "带伤害的落招预警太短: " + id;
                    break;
                case BestiaryAbilityKind.Lob:
                    if (a.Trigger != BestiaryAbilityTrigger.Near && a.Trigger != BestiaryAbilityTrigger.Spotted) return "抛物只在 near / spotted 触发: " + id;
                    if (!(a.Velocity > 0f) || !(a.Radius > 0f) || !(a.Cooldown > 0f) || !(a.Range > MinCastRange) || !hits) return "抛物要有速度、半径、冷却、距离与效果: " + id;
                    if (a.Then == BestiaryLobThen.Field && (!(a.Duration > 0f) || !(a.Tick > 0f))) return "抛物落地成区域要有时长与结算间隔: " + id;
                    if (a.Then == BestiaryLobThen.Strike && (a.Duration > 0f || a.Tick > 0f)) return "抛物落地爆发不写时长: " + id;
                    break;
                case BestiaryAbilityKind.Field:
                    if (a.Trigger != BestiaryAbilityTrigger.FirstHurt && a.Trigger != BestiaryAbilityTrigger.Hurt && a.Trigger != BestiaryAbilityTrigger.Near)
                        return "区域只在 firstHurt / hurt / near 触发: " + id;
                    if (!(a.Radius > 0f) || !(a.Duration > 0f) || !(a.Tick > 0f) || !hits) return "区域要有半径、时长、结算间隔与效果: " + id;
                    if (a.Center == BestiaryStrikeCenter.Ahead) return "区域只放在自己或目标脚下: " + id;
                    if (a.Center == BestiaryStrikeCenter.Target && (a.Trigger != BestiaryAbilityTrigger.Near || a.Warn < MinTelegraphTarget || !(a.Range > MinCastRange)))
                        return "落在目标脚下的区域要 near 触发、预警够长: " + id;
                    if (a.Trigger != BestiaryAbilityTrigger.FirstHurt && !(a.Cooldown > a.Duration * 0.5f)) return "可重复的区域冷却太短: " + id;
                    break;
                case BestiaryAbilityKind.Aura:
                    if (a.Trigger != BestiaryAbilityTrigger.Passive && a.Trigger != BestiaryAbilityTrigger.FirstHurt) return "光环只能一直开或挨打才开: " + id;
                    if (!(a.Radius > 0f) || !(a.Tick > 0f) || !hits) return "光环要有半径、结算间隔与效果: " + id;
                    break;
                case BestiaryAbilityKind.Rush:
                    if (a.Trigger != BestiaryAbilityTrigger.Near || !(a.Range > MinCastRange) || !(a.Cooldown > a.BoostSeconds)) return "扑击要 near 触发、距离与冷却够: " + id;
                    if (!(a.Speed > 0f) || !(a.BoostSeconds > 0f) || !(a.Damage > 0f) || a.Warn < MinRushWindup) return "扑击要有加速、时长、撞击伤害与蓄力: " + id;
                    break;
                case BestiaryAbilityKind.Frenzy:
                    if (a.Trigger != BestiaryAbilityTrigger.Crowd && a.Trigger != BestiaryAbilityTrigger.Night && a.Trigger != BestiaryAbilityTrigger.Near)
                        return "狂暴只在成群 / 入夜 / 贴近时: " + id;
                    if (!(a.Speed > 0f || a.Power > 0f) || hits) return "狂暴只加移速或伤害: " + id;
                    if ((a.Trigger == BestiaryAbilityTrigger.Crowd) != (a.Crowd > 0)) return "成群狂暴要写只数: " + id;
                    if (a.Trigger == BestiaryAbilityTrigger.Near ? !(a.BoostSeconds > 0f && a.Cooldown > 0f) : a.BoostSeconds > 0f)
                        return "贴近狂暴要有时长与冷却，状态型的不写时长: " + id;
                    break;
                case BestiaryAbilityKind.Guard:
                    if (a.Trigger != BestiaryAbilityTrigger.Passive || !(a.Guard > 0f && a.Guard < 1f) || !(a.GuardHalfAngle > 0f && a.GuardHalfAngle <= 90f) || hits)
                        return "正面减伤：被动、倍率 (0,1)、半角 (0,90]: " + id;
                    break;
                case BestiaryAbilityKind.Shield:
                    if (a.Trigger != BestiaryAbilityTrigger.Hurt && a.Trigger != BestiaryAbilityTrigger.Spotted) return "护盾只在挨打 / 见人时开: " + id;
                    if (!(a.Guard > 0f && a.Guard < 1f) || !(a.Duration > 0f) || !(a.Cooldown > a.Duration)) return "护盾要有倍率、时长，冷却长于时长: " + id;
                    if (hits && (!(a.Radius > 0f) || a.Warn < MinTelegraphSelf)) return "护盾结束放电要有半径与预警: " + id;
                    break;
                case BestiaryAbilityKind.Command:
                    if (a.Trigger != BestiaryAbilityTrigger.Spotted || !(a.Radius > 0f) || !(a.Range > 0f) || !(a.BoostSeconds > 0f)
                        || !(a.Speed > 0f || a.Power > 0f) || !(a.Cooldown > a.BoostSeconds) || (hits != (a.Area > 0f)))
                        return "号令：见人触发、半径、时长、加成、冷却长于时长；带效果的必须附带区域: " + id;
                    if (a.Area > 0f && (!(a.Duration > 0f) || !(a.Tick > 0f) || a.Warn < MinTelegraphTarget || !(a.Cooldown > a.Duration * 0.5f)))
                        return "号令附带区域要有时长、结算间隔、够长的预警，冷却不能太短: " + id;
                    break;
                case BestiaryAbilityKind.Flare:
                    if (a.Trigger != BestiaryAbilityTrigger.Spotted || !(a.Velocity > 0f) || !(a.Duration > 0f) || !(a.Radius > 0f)
                        || !(a.Range > MinCastRange) || !(a.Cooldown > a.Duration) || hits)
                        return "照明弹：见人触发、速度、时长、半径、冷却长于时长、不带伤害: " + id;
                    break;
                case BestiaryAbilityKind.Ambush:
                    if (a.Trigger != BestiaryAbilityTrigger.Passive || !(a.Range > 0f) || a.Range >= BestiaryEcologyRules.SpotRadius || hits)
                        return "伏击：被动、现身距离 (0, 见人距离)、不带伤害: " + id;
                    break;
                case BestiaryAbilityKind.Blink:
                    if (a.Trigger != BestiaryAbilityTrigger.Spotted && a.Trigger != BestiaryAbilityTrigger.Near && a.Trigger != BestiaryAbilityTrigger.Hurt)
                        return "闪现只在 spotted / near / hurt 触发: " + id;
                    if (!(a.Radius > 0f) || !(a.Cooldown > 0f) || hits) return "闪现要有距离与冷却、不带伤害: " + id;
                    if (a.Blink == BestiaryBlinkMode.Behind && (a.Trigger == BestiaryAbilityTrigger.Spotted || a.Radius > MinCastRange)) return "绕背只在 near / hurt 触发、落在目标身边: " + id;
                    break;
                case BestiaryAbilityKind.Alarm:
                    if (a.Trigger != BestiaryAbilityTrigger.Spotted || !(a.Cooldown > 0f) || !(a.Range > 0f) || a.Damage > 0f || a.Buff != BestiaryAbilityBuff.None)
                        return "警报：见人触发、冷却、距离，只能附带减速: " + id;
                    if ((a.Slow > 0f) != (a.Radius > 0f)) return "警报的减速要有半径: " + id;
                    break;
                case BestiaryAbilityKind.Spill:
                    if (a.Trigger != BestiaryAbilityTrigger.Hurt || !(a.Cooldown > 0f) || !(a.Duration > 0f) || !(a.Radius > 0f) || hits)
                        return "撒粮：挨打触发、冷却、诱饵时长与半径、不带伤害: " + id;
                    break;
            }
            return null;
        }

        /// <summary>拽 / 推这一下走多远：pull 为正时往施放者拽、离它 distance 米，拽到 PullStop 为止（已在那以内返回 0）；为负时往外推 −pull 米。</summary>
        internal static float PullTravel(float pull, float distance)
        {
            if (pull < 0f) return Math.Min(-pull, MaxPull);
            if (!(pull > 0f) || !(distance > PullStop)) return 0f;
            return Math.Min(Math.Min(pull, MaxPull), distance - PullStop);
        }

        /// <summary>这一招预警 / 区域的半径：号令附带的区域用 Area（Radius 是叫手下的范围），其余用 Radius。</summary>
        internal static float CastRadius(BestiaryAbility a)
        {
            return a.Kind == BestiaryAbilityKind.Command ? a.Area : a.Radius;
        }

        /// <summary>整张招式表：每条合法、id 不重复。合法返回 null。</summary>
        internal static string ValidateCatalog()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryAbility a in Catalog)
            {
                string invalid = Validate(a);
                if (invalid != null) return invalid;
                if (!ids.Add(a.Id)) return "招式 id 重复: " + a.Id;
            }
            return null;
        }

        private static float Clamp(float v, float lo, float hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
