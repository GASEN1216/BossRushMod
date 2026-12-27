// ============================================================================
// BestiaryMechanicRules.cs - 百兽志机制库：走法与被动词条的静态表、参数与校验（不引用 Unity，回归夹具 BestiaryRules 直接执行）
// ============================================================================
// 计划 6.9：照泰拉「少量 AI 组合出很多怪」，每个家族 = 1 种走法 + 原有的专属招式 + 0–2 条被动词条。
// 写法与招式表 BestiaryAbilityRules 相同：静态表 + 按 id 分发 + Validate + 守卫；数据表（gait、affixes）只能引用这里有的 id。
// 档位：
//   - 走法 Tier.Official 是官方 AI 原样（步兵）；Tier.A 叠在官方角色上，只改百兽志成员自己的官方 AI 字段（习性层 BestiaryEcology），
//     不要新模型、不加 Harmony；Tier.B 要自制身体（招牌怪的五种运动原型，P2 的共享组件）。
//   - A 档冲锋、绕圈、炮台先各做一只（P5 第一步），站不住的改成招式或改走 B 档；分给谁以那次结果为准，改这里的同一次提交同步计划 13.1。
// 参数都是纸面起始值（11-30），实机按「几秒打死、躲不躲得开」调；字段在各条目的注释里说明含义，没用到的保持 0。
// 伤害和招式表一个口径（上限 BestiaryAbilityRules.MaxDamage）：打玩家是固定伤害、吃护甲，打怪按生命上限的比例。
// 分裂、下蛋、召唤刷出来的都走同一个性能上限（BestiaryCeiling），不掉材料、不算掉落预算（计划 7）。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    internal enum BestiaryGaitTier
    {
        /// <summary>官方 AI 原样（步兵）。</summary>
        Official = 0,
        /// <summary>叠在官方角色上，只改它自己的官方 AI 字段。</summary>
        A,
        /// <summary>自制身体（运动原型共享组件），官方角色只当受击壳。</summary>
        B,
    }

    /// <summary>走法：决定还没出手时「动起来的样子」。</summary>
    internal sealed class BestiaryGait
    {
        internal string Id, NameCN, NameEN;
        internal BestiaryGaitTier Tier;
        /// <summary>触发 / 作用距离下限与上限（米）：冲锋起跑距离、高跳起跳距离、绕圈半径、拴桩半径、炮台射程、拟态现形距离。</summary>
        internal float RangeMin, RangeMax;
        /// <summary>移速倍率上限（冲锋跑满时、群飞直冲时）。</summary>
        internal float Speed;
        /// <summary>加速到满的秒数（冲锋）；落点预警秒数（高跳、钻地冒头）；重聚秒数（穿墙）。</summary>
        internal float Warn;
        /// <summary>转向速度（度 / 秒，冲锋）；扇面半角（度，炮台）。</summary>
        internal float Angle;
        /// <summary>两次之间至少隔几秒（冲锋、高跳、闪现）。</summary>
        internal float Cooldown;
        /// <summary>计数：施法瞬移放几次招闪一次；群飞一团几只；弹跳几秒一跳（×10 存整数不好读，弹跳用 Warn）。</summary>
        internal int Count;
        /// <summary>高度（米，高跳）。</summary>
        internal float Height;
        /// <summary>官方 AI 感知改写（盲听）：视距（米）与听力倍率。</summary>
        internal float Sight, Hearing;
    }

    /// <summary>被动词条：死亡、受伤、半血、入夜时的变化（生死之间）。</summary>
    internal sealed class BestiaryAffix
    {
        internal string Id, NameCN, NameEN;
        /// <summary>计数下限与上限：分裂几只、召唤几只、蛋最多几颗。</summary>
        internal int CountMin, CountMax;
        /// <summary>比例：分裂出的小只的体型与生命、半血变身的生命阈值、偷东西碰你的距离不用它。</summary>
        internal float Scale, Threshold;
        /// <summary>作用半径（米）：自爆、亡语留场、治疗。</summary>
        internal float Radius;
        /// <summary>预警秒数（自爆）；孵化秒数（下蛋）。</summary>
        internal float Warn;
        /// <summary>持续秒数（亡语留场、缩壳无敌、吸附、糊泥）。</summary>
        internal float Duration;
        /// <summary>多久结算一次（亡语留场、治疗、吸附）。</summary>
        internal float Tick;
        /// <summary>伤害（受害者生命上限比例）；治疗时是每次回的同伴生命上限比例；啃耐久时是每口啃掉的满耐久比例。</summary>
        internal float Damage;
        /// <summary>概率（骨折）；吸附遮掉的视野比例。</summary>
        internal float Chance;
        /// <summary>冷却（召唤、下蛋、偷东西）。</summary>
        internal float Cooldown;
        /// <summary>移速 / 伤害加成（入夜变身）。</summary>
        internal float Speed, Power;
        /// <summary>变身后换成的走法（半血变身、入夜变身）；空表示不换走法。</summary>
        internal string MorphGait;
    }

    internal static class BestiaryMechanicRules
    {
        /// <summary>数据表不写 gait 时按步兵。</summary>
        internal const string DefaultGait = "infantry";
        /// <summary>每个家族最多几条被动词条（计划 6.9：0–2 条）。</summary>
        internal const int MaxAffixes = 2;
        /// <summary>A 档走法转向放 Frame，只处理离玩家这么远以内的成员，内部按 10 Hz 节流（计划 13.4）。</summary>
        internal const float GaitRadius = 50f;
        internal const float GaitHz = 10f;
        /// <summary>偷东西：每个群系档位能摸走的单件价值上限（下标 = 档位 1–5；名册 3.2「档位 × 2000」，P11 由 8000 / 12000 / 20000 改正）。</summary>
        internal static readonly int[] ThiefValueCap = { 0, 2000, 4000, 6000, 8000, 10000 };

        internal static readonly BestiaryGait[] Gaits =
        {
            new BestiaryGait { Id = "infantry", NameCN = "步兵", NameEN = "Infantry", Tier = BestiaryGaitTier.Official },
            // 直线越跑越快，撞墙或撞人才停，转向慢；绕柱子能躲。
            new BestiaryGait { Id = "charge", NameCN = "冲锋", NameEN = "Charge", Tier = BestiaryGaitTier.A,
                RangeMin = 6f, RangeMax = 25f, Speed = 1.8f, Warn = 1.5f, Angle = 90f, Cooldown = 6f },
            // 跳起落到你头上，落点先预警；在已有的扑击上加高度。
            new BestiaryGait { Id = "leap", NameCN = "高跳", NameEN = "Leap", Tier = BestiaryGaitTier.A,
                RangeMin = 4f, RangeMax = 12f, Warn = 0.8f, Height = 2.5f, Cooldown = 7f },
            // 站着放三次招就闪到另一处掩体后，不追人。
            new BestiaryGait { Id = "caster_blink", NameCN = "施法闪身", NameEN = "Caster Blink", Tier = BestiaryGaitTier.A,
                RangeMin = 10f, RangeMax = 20f, Count = 3, Cooldown = 4f },
            // 绕着你转圈，保持 12–18 m，你冲过去它就退。
            new BestiaryGait { Id = "orbit", NameCN = "绕圈", NameEN = "Orbit", Tier = BestiaryGaitTier.A,
                RangeMin = 12f, RangeMax = 18f },
            // 钉在原地不动，只打半径里的人；离开半径就安全。
            new BestiaryGait { Id = "tether", NameCN = "拴桩", NameEN = "Tethered", Tier = BestiaryGaitTier.A,
                RangeMax = 10f },
            // 不移动，只朝一个扇面扫射，绕到背后就打不到。
            new BestiaryGait { Id = "turret", NameCN = "炮台", NameEN = "Turret", Tier = BestiaryGaitTier.A,
                RangeMax = 30f, Angle = 60f },
            // 装成官方物资箱，走近或去开它时现形扑人。
            new BestiaryGait { Id = "mimic", NameCN = "伪箱", NameEN = "Mimic", Tier = BestiaryGaitTier.A,
                RangeMax = 3f },
            // 视距很短、听力很强；放慢脚步走能溜过去，开枪会把它引来。
            new BestiaryGait { Id = "blind_hearing", NameCN = "盲听", NameEN = "Blind Hunter", Tier = BestiaryGaitTier.A,
                Sight = 6f, Hearing = 2f },
            // 鸭子骑狼；先打坐骑，骑手掉下来步战。
            new BestiaryGait { Id = "mount", NameCN = "骑乘", NameEN = "Mounted", Tier = BestiaryGaitTier.A },
            // 一团小飞物直线冲，单只很脆。
            new BestiaryGait { Id = "swarm", NameCN = "群飞", NameEN = "Swarm", Tier = BestiaryGaitTier.B,
                Speed = 1.6f, Count = 6 },
            // 一跳一跳，落地震一下。
            new BestiaryGait { Id = "bounce", NameCN = "弹跳", NameEN = "Bounce", Tier = BestiaryGaitTier.B,
                RangeMax = 2.5f, Warn = 1.2f, Height = 1.5f },
            // 地下潜行露背鳍，冒头咬一口。
            new BestiaryGait { Id = "burrow", NameCN = "钻地", NameEN = "Burrow", Tier = BestiaryGaitTier.B,
                Warn = 0.8f, Cooldown = 5f },
            // 慢慢飘，穿墙；打散后过一会重聚。
            new BestiaryGait { Id = "phase", NameCN = "穿墙", NameEN = "Phasing", Tier = BestiaryGaitTier.B,
                Speed = 0.7f, Warn = 4f },
        };

        internal static readonly BestiaryAffix[] Affixes =
        {
            // 死后裂成 2–3 只小的；小的不再裂、不掉材料、不算预算。
            new BestiaryAffix { Id = "split", NameCN = "分裂", NameEN = "Splitting", CountMin = 2, CountMax = 3, Scale = 0.6f, Threshold = 0.3f },
            // 贴身或死时预警 1 秒再炸。
            new BestiaryAffix { Id = "explode", NameCN = "自爆", NameEN = "Volatile", Radius = 3f, Warn = 1f, Damage = 0.12f },
            // 死的地方留一块火、毒或电（元素跟这个家族专属招式的元素走）。
            new BestiaryAffix { Id = "death_field", NameCN = "死后不散", NameEN = "Lingering Death", Radius = 3f, Duration = 6f, Tick = 1f, Damage = 0.03f },
            // 半血时换走法（步兵变冲锋）。
            new BestiaryAffix { Id = "half_morph", NameCN = "残血发狂", NameEN = "Desperation", Threshold = 0.5f, MorphGait = "charge" },
            // 天一黑，同一只当场变成夜行形态。
            new BestiaryAffix { Id = "night_morph", NameCN = "入夜发狂", NameEN = "Night Frenzy", Speed = 0.2f, Power = 0.15f, MorphGait = "charge" },
            // 连续挨打就缩起来，2 秒无敌；从侧面或背后打能打断。
            new BestiaryAffix { Id = "shell", NameCN = "缩壳", NameEN = "Shell Up", CountMin = 3, Duration = 2f, Threshold = 2f, Cooldown = 6f },
            // 留下蛋，不打掉 10 秒后孵出幼体。
            new BestiaryAffix { Id = "egg", NameCN = "下蛋", NameEN = "Egg Layer", CountMax = 2, Warn = 10f, Cooldown = 15f },
            // 给周围同伴回血，要先打它。
            new BestiaryAffix { Id = "heal", NameCN = "治疗", NameEN = "Mender", Radius = 10f, Tick = 2f, Damage = 0.05f },
            // 叫出 2 只小的，本体一死就散。
            new BestiaryAffix { Id = "summon", NameCN = "召唤", NameEN = "Summoner", CountMin = 2, CountMax = 2, Cooldown = 30f },
            // 贴到你身上，遮一部分视野、持续掉血；翻滚甩掉。
            new BestiaryAffix { Id = "latch", NameCN = "吸附", NameEN = "Clinging", Duration = 6f, Tick = 1f, Damage = 0.01f, Chance = 0.35f },
            // 重击命中有概率骨折（官方 BoneCrackBuff）。
            new BestiaryAffix { Id = "bone_crack", NameCN = "骨折", NameEN = "Bonebreaker", Chance = 0.15f },
            // 被泥糊到，负重档临时升一档。
            new BestiaryAffix { Id = "mud", NameCN = "糊泥", NameEN = "Mudslinger", Duration = 6f },
            // 咬中时啃掉护甲耐久（能修）。
            new BestiaryAffix { Id = "armor_gnaw", NameCN = "啃护甲", NameEN = "Armor Gnawer", Damage = 0.03f, Cooldown = 1f },
            // 碰你一下，从背包摸走一件价值不超过本档上限的非装备、非任务物品就逃（计划 6.9、7）。
            new BestiaryAffix { Id = "thief", NameCN = "顺手牵羊", NameEN = "Pickpocket", Radius = 1.6f, Cooldown = 20f },
        };

        internal static BestiaryGait FindGait(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Gaits.Length; i++)
                if (string.Equals(Gaits[i].Id, id, StringComparison.Ordinal)) return Gaits[i];
            return null;
        }

        internal static BestiaryAffix FindAffix(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Affixes.Length; i++)
                if (string.Equals(Affixes[i].Id, id, StringComparison.Ordinal)) return Affixes[i];
            return null;
        }

        /// <summary>偷东西能摸走的单件价值上限；档位越界按最近的一档。</summary>
        internal static int ThiefCap(int tier)
        {
            if (tier < 1) tier = 1;
            if (tier >= ThiefValueCap.Length) tier = ThiefValueCap.Length - 1;
            return ThiefValueCap[tier];
        }

        internal static string Validate(BestiaryGait g)
        {
            if (g == null || string.IsNullOrEmpty(g.Id)) return "走法缺 id";
            if (string.IsNullOrEmpty(g.NameCN) || string.IsNullOrEmpty(g.NameEN)) return "走法缺名字: " + g.Id;
            if (g.RangeMin < 0f || g.RangeMax < g.RangeMin || g.Speed < 0f || g.Warn < 0f || g.Angle < 0f || g.Cooldown < 0f
                || g.Count < 0 || g.Height < 0f || g.Sight < 0f || g.Hearing < 0f)
                return "走法参数不能为负、上限不小于下限: " + g.Id;
            if (g.Tier == BestiaryGaitTier.Official && (g.RangeMax > 0f || g.Speed > 0f || g.Count > 0)) return "官方原样的走法不带参数: " + g.Id;
            if (g.Speed > 0f && g.Speed - 1f > BestiaryAbilityRules.MaxSpeed) return "走法移速倍率过高: " + g.Id;
            // 落到目标点上的都要先有预警（与招式表同一条公平性）。
            if (g.Height > 0f && g.Tier == BestiaryGaitTier.A && g.Warn < BestiaryAbilityRules.MinTelegraphTarget) return "高跳落点预警太短: " + g.Id;
            if (g.Angle > 180f) return "扇面半角超过 180 度: " + g.Id;
            return null;
        }

        internal static string Validate(BestiaryAffix a)
        {
            if (a == null || string.IsNullOrEmpty(a.Id)) return "词条缺 id";
            if (string.IsNullOrEmpty(a.NameCN) || string.IsNullOrEmpty(a.NameEN)) return "词条缺名字: " + a.Id;
            if (a.CountMin < 0 || (a.CountMax > 0 && a.CountMax < a.CountMin) || a.Scale < 0f || a.Threshold < 0f || a.Radius < 0f
                || a.Warn < 0f || a.Duration < 0f || a.Tick < 0f || a.Damage < 0f || a.Chance < 0f || a.Chance > 1f || a.Cooldown < 0f
                || a.Speed < 0f || a.Power < 0f)
                return "词条参数不能为负、上限不小于下限、概率不超过 1: " + a.Id;
            if (a.Damage > BestiaryAbilityRules.MaxDamage) return "词条伤害超过单招上限: " + a.Id;
            if (a.Speed > BestiaryAbilityRules.MaxSpeed || a.Power > BestiaryAbilityRules.MaxPower) return "词条加成超过招式表上限: " + a.Id;
            if (a.Duration > 0f && a.Tick > a.Duration) return "结算间隔长于持续时间: " + a.Id;
            if (a.MorphGait != null)
            {
                BestiaryGait g = FindGait(a.MorphGait);
                if (g == null || g.Tier != BestiaryGaitTier.A) return "变身只能换成 A 档走法: " + a.Id;
            }
            return null;
        }

        /// <summary>两张表各自合法、id 唯一。返回 null 表示通过。</summary>
        internal static string ValidateTables()
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryGait g in Gaits)
            {
                string invalid = Validate(g);
                if (invalid != null) return invalid;
                if (!ids.Add(g.Id)) return "走法 id 重复: " + g.Id;
            }
            if (FindGait(DefaultGait) == null || FindGait(DefaultGait).Tier != BestiaryGaitTier.Official) return "缺默认走法 " + DefaultGait;
            ids.Clear();
            foreach (BestiaryAffix a in Affixes)
            {
                string invalid = Validate(a);
                if (invalid != null) return invalid;
                if (!ids.Add(a.Id)) return "词条 id 重复: " + a.Id;
            }
            return null;
        }
    }
}
