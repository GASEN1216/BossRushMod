#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestBenchSegments.cs - 百兽志测试台：成套项、日报与见闻、全部连测（只在 Dev 构建里存在）
// ============================================================================
// owner 2026-12-01：「有需要人工的地方你就自动跳转场景并自动弄出效果，我只需看和打完成 / 不完成就行了是吗？
// 然后也有全部可以提供我单独测试的按钮对吧？」——「两样都加」。
// 与 BestiaryTestBenchCases.cs 是同一个 partial 类。
// - 成套项：家族页测不到的（物品、消耗品、旗帜、武器与两件套、习性、图钉、世界事件、小动物与钓鱼、岚潮与日报、地图 Boss、
//   拟态与偷东西、百兽志页签、三张 Mod 图、特效）借百兽志全自动跑：F3GameplayValidationRunner.TryStartBestiaryBench
//   只跑这一段选中的步骤，自己回基地、进图、弄出效果、快照与还原，截图步骤停下在「等你看」提示里等 owner 判。
//   一组一页，每组有整组的、也有拆到单件 / 单项的按钮；步骤 id 都在 Assets/Data/BestiaryAutotest.json 里
//   （BestiaryTestGuideGuard 6d 逐个核对）。开跑要专用测试档、从基地出发（不在基地先回基地）。
// - 日报与见闻：只改内存（BestiaryNews.DevFlippedToday / DevForceLine，关测试台还原），在基地开日报看头条，NPC 的见闻逐句列出来看口吻。
// - 全部连测：先开无敌，再按群系逐张图去（去这张图），到了把这张图每个家族逐项测完、清场；第一张图另测全图共用的家族、
//   小动物与世界事件；最后跑一轮全部成套项，再看日报与见闻。要看的停下等判，跳过只跳一项，「停止」整串停下。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.Weathers;
using UnityEngine;

namespace BossRush
{
    internal static partial class BestiaryTestBenchCases
    {
        /// <summary>成套项最长等多久（一轮全部成套项含人看，留足）。</summary>
        private const float SegmentTimeoutSeconds = 6f * 3600f;

        private sealed class SegmentDef
        {
            internal readonly string Id, Cn, En;
            internal readonly string[] Picks;

            internal SegmentDef(string id, string cn, string en, params string[] picks)
            {
                Id = id;
                Cn = cn;
                En = en;
                Picks = picks;
            }
        }

        private sealed class SegmentGroup
        {
            internal readonly string Cn, En;
            internal readonly SegmentDef[] Items;
            /// <summary>这一组另带日报与见闻的测试项（不借全自动）。</summary>
            internal readonly bool News;

            internal SegmentGroup(string cn, string en, bool news, params SegmentDef[] items)
            {
                Cn = cn;
                En = en;
                News = news;
                Items = items;
            }
        }

        private static SegmentDef S(string id, string cn, string en, params string[] picks)
        {
            return new SegmentDef(id, cn, en, picks);
        }

        // 段 id（小写，整段都跑）或步骤 id（BEST_AUTO_…）。出击段缺进图步骤时由全自动自动带上；基地段与统计换回总是带上。
        private static readonly SegmentGroup[] SegmentGroups =
        {
            new SegmentGroup("物品、消耗品与旗帜", "Items, consumables and banners", false,
                S("items", "物品：登记、英文名、发放与收回、三档掉落、配方、装备模型（零号区）", "Items: registry, English names, give / reclaim, drops, recipes, gear models", "p3_items"),
                S("consumables", "11 种消耗品与巢穴信物逐一用一次，下一趟核对（零号区）", "All 11 consumables and the lair token, checked next raid", "pc1_gz", "pc1_gz_next"),
                S("pc1.lure", "诱饵", "Lure", "BEST_AUTO_PC1_LURE", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.token", "巢穴信物（用掉、基地用不了、下一趟巢穴主在家）", "Lair token (use, refused at base, next raid)", "BEST_AUTO_PC1_TOKEN_USE", "BEST_AUTO_PC1_CLEAR", "pc1_gz_next"),
                S("pc1.insulate", "绝缘贴", "Insulating patch", "BEST_AUTO_PC1_INSULATE", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.salve", "潮苔膏", "Tidemoss salve", "BEST_AUTO_PC1_SALVE", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.neutralizer", "中和剂", "Neutralizer", "BEST_AUTO_PC1_NEUTRALIZER", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.heat", "暖炉贴", "Heat patch", "BEST_AUTO_PC1_HEAT", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.trap", "道钉夹（看夹住那一下）", "Spike trap (look at the snap)", "BEST_AUTO_PC1_TRAP", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.stake", "引雷桩（看桩）", "Lightning stake (look)", "BEST_AUTO_PC1_STAKE", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.pumice", "浮石粉", "Pumice dust", "BEST_AUTO_PC1_PUMICE", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.bait", "草籽饵（看围着饵的小动物）", "Seed bait (look at the critters)", "BEST_AUTO_PC1_BAIT", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.candle", "蜂蜡烛（看烛火与跑开的鸭）", "Beeswax candle (look)", "BEST_AUTO_PC1_CANDLE", "BEST_AUTO_PC1_CLEAR"),
                S("pc1.smoke", "驱兽烟（看跟着你的烟）", "Repellent smoke (look)", "BEST_AUTO_PC1_SMOKE", "BEST_AUTO_PC1_CLEAR"),
                S("banner", "旗帜：领取、点亮、图鉴那一行、两面加成、收回（零号区）", "Banners: gift, light, codex row, bonus, reclaim", "p4_banner")),
            new SegmentGroup("群系武器与两件套", "Biome weapons and two-piece sets", false,
                S("weapons", "10 把群系武器的特性 + 打击感（零号区）", "All 10 biome weapon traits + hit feel",
                    "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_GZ", "BEST_AUTO_PC3_WEAPON_WH", "BEST_AUTO_PC3_WEAPON_LS", "BEST_AUTO_PC3_WEAPON_FM",
                    "BEST_AUTO_PC3_WEAPON_TG", "BEST_AUTO_PC3_WEAPON_JL", "BEST_AUTO_PC3_WEAPON_TA", "BEST_AUTO_PC3_WEAPON_SZ", "BEST_AUTO_PC3_WEAPON_SI",
                    "BEST_AUTO_PC3_WEAPON_SZ_STORM", "BEST_AUTO_PC3_FEEL", "BEST_AUTO_PC3_FEEL_SHOT", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.gz", "锈钉霰弹枪：流血", "Ground Zero shotgun: bleed", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_GZ", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.wh", "钉枪：钉住", "Nail gun: pin", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_WH", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.ls", "信号枪：点燃", "Flare gun: ignite", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_LS", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.fm", "草叉：穿刺", "Pitchfork: pierce", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_FM", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.tg", "鱼叉枪：拉近", "Harpoon gun: pull", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_TG", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.jl", "注射枪：标记", "Syringe gun: mark", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_JL", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.ta", "冰霜狙：减速", "Frost sniper: slow", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_TA", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.sz", "电弧手枪：连锁", "Arc pistol: chain", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_SZ", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.si", "浮石投掷器：溅射", "Pumice launcher: splash", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_SI", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.sz_storm", "岚染电弧手枪：触电", "Storm-tainted arc pistol: shock", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_WEAPON_SZ_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("weapon.feel", "9 把的开火 / 命中 / 击杀打击感（看浮石投掷器的粒子）", "Fire / hit / kill feel of the 9 weapons (look)",
                    "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_FEEL", "BEST_AUTO_PC3_FEEL_SHOT", "BEST_AUTO_PC3_RECLAIM"),
                S("sets", "9 套两件套与岚染两件套的条件效果（零号区）", "All 9 two-piece sets and their storm versions",
                    "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_GZ", "BEST_AUTO_PC3_SET_GZ_STORM", "BEST_AUTO_PC3_SET_WH", "BEST_AUTO_PC3_SET_WH_STORM",
                    "BEST_AUTO_PC3_SET_LS", "BEST_AUTO_PC3_SET_LS_STORM", "BEST_AUTO_PC3_SET_FM", "BEST_AUTO_PC3_SET_FM_STORM", "BEST_AUTO_PC3_SET_TG",
                    "BEST_AUTO_PC3_SET_TG_STORM", "BEST_AUTO_PC3_SET_JL", "BEST_AUTO_PC3_SET_JL_STORM", "BEST_AUTO_PC3_SET_TA", "BEST_AUTO_PC3_SET_TA_STORM",
                    "BEST_AUTO_PC3_SET_SZ", "BEST_AUTO_PC3_SET_SZ_STORM", "BEST_AUTO_PC3_SET_SI", "BEST_AUTO_PC3_SET_SI_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.gz", "零号区两件套（含岚染）", "Ground Zero set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_GZ", "BEST_AUTO_PC3_SET_GZ_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.wh", "仓库区两件套（含岚染）", "Warehouse set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_WH", "BEST_AUTO_PC3_SET_WH_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.ls", "末班编组站两件套（含岚染）", "Last Shift set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_LS", "BEST_AUTO_PC3_SET_LS_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.fm", "农场镇两件套（含岚染）", "Farm Town set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_FM", "BEST_AUTO_PC3_SET_FM_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.tg", "潮闸镇两件套（含岚染）", "Tidegate set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_TG", "BEST_AUTO_PC3_SET_TG_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.jl", "J-Lab 两件套（含岚染）", "J-Lab set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_JL", "BEST_AUTO_PC3_SET_JL_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.ta", "37 号两件套（含岚染）", "Area 37 set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_TA", "BEST_AUTO_PC3_SET_TA_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.sz", "风暴区两件套（含岚染）", "Storm Zone set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_SZ", "BEST_AUTO_PC3_SET_SZ_STORM", "BEST_AUTO_PC3_RECLAIM"),
                S("set.si", "天空岛两件套（含岚染）", "Sky Island set (+ storm)", "BEST_AUTO_PC3_GIVE", "BEST_AUTO_PC3_SET_SI", "BEST_AUTO_PC3_SET_SI_STORM", "BEST_AUTO_PC3_RECLAIM")),
            new SegmentGroup("习性、图钉与基础", "Habits, pins and basics", false,
                S("habits", "槽位与习性：夜行、天气、稀有、精英带队、溃散、拾尸、捕猎、呼救、三种招式（零号区）", "Slots and habits (Ground Zero)", "gz_habits"),
                S("habit.night", "夜行家族", "Night families", "BEST_AUTO_GZ_NIGHT"),
                S("habit.weather", "天气家族（户外）", "Weather families", "BEST_AUTO_GZ_WEATHER"),
                S("habit.rare", "稀有家族见人就逃", "Rare families flee", "BEST_AUTO_GZ_RARE"),
                S("habit.elite", "精英带队", "Elite leads a pack", "BEST_AUTO_GZ_ELITE"),
                S("habit.rout", "领队倒下手下溃散", "Pack routs when the leader falls", "BEST_AUTO_GZ_ROUT"),
                S("habit.scavenge", "拾尸", "Scavenging corpses", "BEST_AUTO_GZ_SCAVENGE"),
                S("habit.hunt", "捕猎", "Hunting", "BEST_AUTO_GZ_HUNT"),
                S("habit.call", "呼救", "Calling for help", "BEST_AUTO_GZ_CALL"),
                S("habit.abilities", "三种家族招式（主角真的挨打）", "Three family moves (you really get hit)", "BEST_AUTO_GZ_ABILITIES"),
                S("pins", "地图图钉：精英、稀有、巢穴（零号区、风暴区）", "Map pins: elite, rare, lairs", "gz_pins", "BEST_AUTO_P2_SZ_LAIR_PINS"),
                S("basics", "刷怪、收回、模样、打倒、英文、性能、掉落预算（零号区）", "Spawning, recall, looks, kills, English, performance, loot budget", "gz_basics"),
                S("arena", "竞技场里不刷、出来恢复", "No spawns in the arena, resumes after", "gz_arena"),
                S("other", "别的官方图的模样（仓库区）", "Looks on another official map (Warehouse)", "other_biome")),
            new SegmentGroup("世界事件", "World events", false,
                S("redmoon", "赤月夜：开始、频率、换家族、分裂、破门、收场（零号区）", "Red moon: start, rate, families, split, doors, end", "p8_gz"),
                S("scout", "斥候无人机：飞出、逃脱、猎杀队、打下来（仓库区）", "Scout drone: out, escape, hunters, shot down", "p8_wh"),
                S("farm_events", "蜂群群飞、兽潮号角与收尾（农场镇）", "Bee swarm, horde horn and wrap-up (Farm Town)", "p8_farm"),
                S("redmoon_maps", "赤月夜家族：J-Lab、37 号、风暴区", "Red moon families: J-Lab, Area 37, Storm Zone", "p8_jlab", "p8_ta37", "p8_storm")),
            new SegmentGroup("小动物与钓鱼", "Critters and fishing", false,
                S("critters", "小动物：放、上限、逃跑、打倒、金色、图鉴（农场镇）", "Critters: spawn, cap, flee, down, golden, codex",
                    "BEST_AUTO_P9_CRITTERS", "BEST_AUTO_P9_CAP", "BEST_AUTO_P9_FLEE", "BEST_AUTO_P9_DOWN", "BEST_AUTO_P9_GOLDEN", "BEST_AUTO_P9_CODEX", "BEST_AUTO_P9_RESTORE"),
                S("crownworm", "冠菌蚓：现身、听声逃、捡起、打倒（农场镇）", "Crowncap worm: appear, flee, pick up, kill",
                    "BEST_AUTO_P9_WORM", "BEST_AUTO_P9_WORM_HEAR", "BEST_AUTO_P9_WORM_PICKUP", "BEST_AUTO_P9_WORM_KILL", "BEST_AUTO_P9_RESTORE"),
                S("fishing", "钓鱼彩蛋：普通、赤月、没通关 / 没翻转不出、收杆、冠军之影、狂暴与打倒（农场镇）", "Fishing easter egg: all cases and the champion",
                    "BEST_AUTO_P9_FISH_NORMAL", "BEST_AUTO_P9_FISH_REDMOON", "BEST_AUTO_P9_FISH_UNBEATEN", "BEST_AUTO_P9_FISH_UNFLIPPED", "BEST_AUTO_P9_FISH_CANCEL",
                    "BEST_AUTO_P9_FISH_CHAMPION", "BEST_AUTO_P9_FISH_BUSY", "BEST_AUTO_P9_CHAMPION_ENRAGE", "BEST_AUTO_P9_CHAMPION_KILL", "BEST_AUTO_P9_RESTORE"),
                S("p9", "以上全部（农场镇一趟）", "All of the above (one Farm Town raid)", "p9_farm")),
            new SegmentGroup("岚潮、日报与见闻、地图 Boss", "Storm surge, daily report, NPC lines, map bosses", true,
                S("surge", "岚潮：岚染、官方敌人加强、风痕、翻转横幅、日报头条事实（风暴区）", "Surge: taint, official buffs, windscar, flip banner, headline facts", "p6_surge"),
                S("windscar", "风痕借招换色、岚染贴身与特效、岚潮演出（零号区）", "Windscar borrowing and tint, taint FX, surge show", "pc2_gz"),
                S("sky_swarm", "天空岛岚雀群与星屑萤群（群飞身体）", "Sky Island swarms (flock bodies)", "pc2_sky"),
                S("garrison", "潮闸镇守备加强（岚潮后的沙首与守备队）", "Tidegate garrison buffs after the surge", "p10_tidegate"),
                S("dragon", "龙裔遗族进地图、加强、专属掉落每日上限（零号区）", "Dragon descendant: map boss, buffs, daily drop cap", "p10_gz", "BEST_AUTO_P10_RESTORE"),
                S("dragon_king", "焚天龙皇进地图（风暴区）", "Dragon king map boss (Storm Zone)", "p10_storm", "BEST_AUTO_P10_RESTORE"),
                S("witch", "幽灵女巫进地图（农场镇）", "Phantom witch map boss (Farm Town)", "p10_farm")),
            new SegmentGroup("拟态、偷东西、百兽志页签与 Mod 图", "Mimics, thieves, the Bestiary tab and Mod maps", false,
                S("p11_farm", "拟态、封箱胶带、骑乘、偷东西（农场镇一趟）", "Mimic, sealing tape, mount, thief (one Farm Town raid)", "p11_farm"),
                S("mimic_farm", "拟态：自然出现、走近现形、扑人、挨打", "Mimic: natural, reveal, pounce, hit",
                    "BEST_AUTO_P11_MIMIC_NATURAL_FM", "BEST_AUTO_P11_MIMIC_WALK_UP", "BEST_AUTO_P11_MIMIC_FM", "BEST_AUTO_P11_MIMIC_HIT"),
                S("tape", "封箱胶带：封箱子、封拟态", "Sealing tape: box and mimic", "BEST_AUTO_P11_TAPE_BOX", "BEST_AUTO_P11_TAPE_MIMIC"),
                S("mount", "骑乘：骑上、看着、摔下", "Mount: ride, watch, drop", "BEST_AUTO_P11_MOUNT", "BEST_AUTO_P11_MOUNT_WATCH", "BEST_AUTO_P11_MOUNT_DROP"),
                S("thief", "偷东西：放饵、偷走、打倒、拿回、死了", "Thief: bait, steal, down, recall, dead",
                    "BEST_AUTO_P11_THIEF_BAIT", "BEST_AUTO_P11_THIEF_STEAL", "BEST_AUTO_P11_THIEF_DOWN", "BEST_AUTO_P11_THIEF_RECALL", "BEST_AUTO_P11_THIEF_DEAD"),
                S("veil", "吸附遮视野：甩掉、打倒（J-Lab）", "Latch veil: dodge off, knock down (J-Lab)", "p11_jlab"),
                S("mimic_maps", "各图拟态（零号区、仓库区、末班编组站、37 号、风暴区、潮闸镇、天空岛）", "Mimics on every other map",
                    "p11_gz", "p11_wh", "p11_lastshift", "p11_ta37", "p11_storm", "p11_tidegate", "p11_skyisland"),
                S("ledger", "百兽志统计与图鉴页签（风暴区）", "Bestiary ledger and codex tab (Storm Zone)", "p1_ledger"),
                S("modmaps", "三张 Mod 图：守备登记、环带、巢穴", "Three Mod maps: garrison, ring, lair", "p7_tidegate", "p7_lastshift", "p7_skyisland"),
                S("p7.tidegate", "潮闸镇：守备登记、环带、巢穴", "Tidegate: garrison, ring, lair", "p7_tidegate"),
                S("p7.lastshift", "末班编组站：守备登记、环带、巢穴", "Last Shift: garrison, ring, lair", "p7_lastshift"),
                S("p7.skyisland", "天空岛：固定出没点、巢穴", "Sky Island: fixed points, lair", "p7_skyisland")),
            new SegmentGroup("特效", "Effects", false,
                S("fxb1", "走法与被动词条特效（零号区）", "Gait and passive affix effects (Ground Zero)", "fxb1_fx"),
                S("fxb2", "巢穴主、世界事件、Boss 登场、小动物与钓鱼、常驻特效与水墨横幅（农场镇）", "Lair, events, boss entrances, critters, fishing, ambient FX, ink banner", "fxb2_fx")),
        };

        // ---------------- 页面 ----------------

        private static BenchPage SegmentsHome(BestiaryTestBench bench)
        {
            var page = new BenchPage
            {
                TitleCn = "成套测（借全自动）",
                TitleEn = "Suites (via the auto check)",
                InfoCn = "家族页测不到的都在这里：点一下自己回基地、进图、弄出效果，截图那一步停下在左下问你通过 / 不通过（等的时间不算超时），"
                    + "跑完回基地还原（统计、岚潮、物品、钱）。要专用测试档；停下用面板顶上的「停止」，也会还原。",
                InfoEn = "Everything the family pages cannot reach: each button returns to base, enters maps and stages the effect itself, stopping at each shot for your Pass / Fail. "
                    + "Restores at base afterwards. Dedicated test save only; Stop also restores.",
                Reload = () => SegmentsHome(bench),
            };
            foreach (SegmentGroup group in SegmentGroups)
            {
                SegmentGroup g = group;
                page.Links.Add(Link(g.Cn + " · " + g.Items.Length + (g.News ? " + 3" : string.Empty), g.En, () => SegmentGroupPage(bench, g)));
            }
            page.Cases.Add(AllSegmentsCase(bench));
            return page;
        }

        private static BenchPage SegmentGroupPage(BestiaryTestBench bench, SegmentGroup group)
        {
            var page = new BenchPage
            {
                TitleCn = group.Cn,
                TitleEn = group.En,
                InfoCn = "每个按钮各跑一轮全自动（自己换图）；整组的在最前，后面是拆开的单件 / 单项。",
                InfoEn = "Each button is its own auto run (changes maps itself); the whole group first, single items after.",
                Reload = () => SegmentGroupPage(bench, group),
            };
            foreach (SegmentDef def in group.Items) page.Cases.Add(SegmentCase(bench, def.Id, def.Cn, def.En, def.Picks));
            if (group.News)
            {
                page.Cases.Add(HeadlineCase(bench));
                page.Cases.Add(NpcLinesCase(bench, true));
                page.Cases.Add(NpcLinesCase(bench, false));
            }
            return page;
        }

        /// <summary>全部成套项并成一轮全自动（家族页、机制库与每家的专属招式不在这里：全部连测里逐家测）。</summary>
        private static BenchCase AllSegmentsCase(BestiaryTestBench bench)
        {
            var picks = new List<string>();
            foreach (SegmentGroup group in SegmentGroups)
                foreach (SegmentDef def in group.Items)
                    foreach (string pick in def.Picks)
                        if (!picks.Contains(pick)) picks.Add(pick);
            return SegmentCase(bench, "all", "全部成套项一轮跑完（约一两个小时，要看的停下等你判）", "Every suite in one auto run (an hour or two)", picks);
        }

        // ---------------- 成套项 ----------------

        private sealed class SegmentState
        {
            internal BestiaryBenchSegment Segment;
            internal string Stage = "准备", Error;
            internal bool Started, Cancelled;
            internal int Relayed, Pass, Fail, Skip, Idle;
            internal readonly List<string> Failed = new List<string>();
        }

        /// <summary>
        /// 借全自动跑一段：不在基地先回基地，等场景与上一张 Mod 图的会话收拾完，再经 TryStartBestiaryBench 开跑（专用测试档、开跑门照旧）。
        /// 每 0.25 秒把全自动等人判的那一张交给提示、把跑完的步骤逐条记进日志；全自动收尾后按它的结论判。
        /// </summary>
        private static BenchCase SegmentCase(BestiaryTestBench bench, string id, string cn, string en, IList<string> picks)
        {
            SegmentState live = null;
            return new BenchCase
            {
                Id = "seg." + id,
                LabelCn = "成套 · " + cn,
                LabelEn = "Suite · " + en,
                Judge = BenchJudge.Auto,
                TimeoutSeconds = SegmentTimeoutSeconds,
                Start = run =>
                {
                    if (F3GameplayValidationRunner.HasActiveSession) return "全自动验收正在跑";
                    if (BestiaryTestGuide.Find(bench.Host) != null) return "先结束百兽志验收引导（F3 百兽志区）";
                    var s = new SegmentState { Segment = new BestiaryBenchSegment { Id = id, Bench = bench } };
                    s.Segment.Picks.AddRange(picks);
                    run.State = s;
                    live = s;
                    bench.Note("BENCH_SEGMENT " + id + " picks=" + string.Join(",", s.Segment.Picks.ToArray()));
                    bench.StartCoroutine(RunSegment(bench, s));
                    return null;
                },
                Probe = run => ProbeSegment(bench, (SegmentState)run.State),
                Cancel = () =>
                {
                    if (live == null) return;
                    live.Cancelled = true;
                    string why;
                    if (live.Started && !live.Segment.Ended) F3GameplayValidationRunner.TryCancel(out why);
                },
            };
        }

        private static IEnumerator RunSegment(BestiaryTestBench bench, SegmentState s)
        {
            var t = new TravelState();
            if (!InBase())
            {
                // 与「去这张图」同一条回基地：先把失物送回，再回基地（送不回就不走）。
                s.Stage = "回基地";
                ReturnToBase(bench, t).Forget();
                yield return WaitFor(bench, () => s.Cancelled || t.Error != null || t.Returned, 180f, t, "回基地超时");
                if (t.Error != null) { s.Error = t.Error; yield break; }
            }
            yield return WaitFor(bench, () => s.Cancelled || (InBase() && SceneReady() && NoJourney(bench.Host) && !F3GameplayValidationRunner.HasActiveSession), 180f, t,
                "回基地超时（或上一张 Mod 图的会话、上一轮验收还没收拾完）");
            if (t.Error != null) { s.Error = t.Error; yield break; }
            yield return new WaitForSecondsRealtime(1.5f);
            if (s.Cancelled) { s.Error = "停止了，没开跑"; yield break; }
            s.Stage = "开跑";
            // 日报与见闻的内存开关不带进全自动（岚潮那一段要核真实口径）；关测试台时还照登记的还原。
            BestiaryNews.DevForceLine = 0;
            BestiaryNews.DevFlippedToday = false;
            string why = null;
            bool started = false;
            try { started = F3GameplayValidationRunner.TryStartBestiaryBench(bench.Host, s.Segment, out why); }
            catch (Exception e) { why = "开跑抛错：" + e.GetType().Name + " " + e.Message; }
            if (!started) { s.Error = "全自动没开起来：" + (why ?? "?"); yield break; }
            s.Started = true;
        }

        private static BenchProbe ProbeSegment(BestiaryTestBench bench, SegmentState s)
        {
            BestiaryBenchSegment seg = s.Segment;
            bench.ShowExternalEyes(seg.Ended ? null : seg.Eyes);
            Relay(bench, s);
            if (s.Error != null) { bench.ShowExternalEyes(null); return BenchProbe.Fail(s.Error); }
            if (!s.Started) return BenchProbe.Pending(s.Stage);
            if (!seg.Ended)
            {
                if (F3GameplayValidationRunner.BenchRunning(seg)) { s.Idle = 0; return BenchProbe.Pending(Progress(seg)); }
                // 会话已经不在跑却没交结论（收尾抛错）：等 5 秒，按已记下的步骤判。
                if (++s.Idle < 20) return BenchProbe.Pending("等全自动收尾");
            }
            bench.ShowExternalEyes(null);
            Relay(bench, s);
            string summary = "通过 " + s.Pass + " 步、不通过 " + s.Fail + " 步、跳过 " + s.Skip + " 步（选了 " + seg.Expected + " 步）；全自动结论 "
                + (seg.Status ?? "没交") + (seg.Notes.Count > 0 ? "；" + string.Join("；", seg.Notes.ToArray()) : string.Empty)
                + "；报告 " + (seg.ResultDir ?? "-");
            if (seg.Ended && seg.Status == "PASS" && s.Fail == 0) return BenchProbe.Pass(summary);
            string failed = s.Failed.Count == 0 ? string.Empty
                : "；不通过：" + string.Join("、", s.Failed.GetRange(0, Math.Min(6, s.Failed.Count)).ToArray()) + (s.Failed.Count > 6 ? " 等" : string.Empty);
            return BenchProbe.Fail((s.Cancelled ? "停止了；" : string.Empty) + summary + failed);
        }

        /// <summary>跑完的步骤按顺序逐条记进测试台日志与 results.tsv（id 前缀 auto.）；最后一条还在跑的不记。</summary>
        private static void Relay(BestiaryTestBench bench, SegmentState s)
        {
            List<F3AutotestStepRecord> records = s.Segment.Records;
            if (records == null) return;
            while (s.Relayed < records.Count)
            {
                F3AutotestStepRecord r = records[s.Relayed];
                if (r == null || r.Result == null) break;
                s.Relayed++;
                bool eyes = false;
                foreach (F3AutotestAssertion a in r.Assertions)
                    if (a != null && a.Name == "eyes" && (a.Result == "PASS" || a.Result == "FAIL")) eyes = true;
                BenchMark mark;
                string reason;
                if (r.Result == "PASS") { s.Pass++; mark = BenchMark.Pass; reason = (eyes ? "人工判通过" : "自动判通过") + "（" + (r.DurationMs / 1000) + " 秒）"; }
                else if (r.Result == "FAIL") { s.Fail++; s.Failed.Add(r.Id); mark = BenchMark.Fail; reason = r.Reason ?? "不通过"; }
                else { s.Skip++; mark = BenchMark.Untested; reason = "跳过：" + (r.Reason ?? r.Result); }
                bench.RecordExternal("auto." + r.Id, r.Title ?? r.Id, mark, reason, eyes);
            }
        }

        private static string Progress(BestiaryBenchSegment seg)
        {
            List<F3AutotestStepRecord> records = seg.Records;
            if (records == null || records.Count == 0) return "基地：记基准与快照";
            F3AutotestStepRecord last = records[records.Count - 1];
            string title = last != null && last.Result == null ? last.Title : "下一步";
            return "第 " + records.Count + "/" + seg.Expected + " 步：" + title + (seg.Eyes != null ? "（等你看）" : string.Empty);
        }

        // ---------------- 日报与见闻 ----------------

        private static bool newsRestoreAdded;

        private static void NewsRestore(BestiaryTestBench bench)
        {
            if (newsRestoreAdded) return;
            newsRestoreAdded = true;
            bench.AddRestore(() => { newsRestoreAdded = false; BestiaryNews.DevFlippedToday = false; BestiaryNews.DevForceLine = 0; });
        }

        /// <summary>日报头条：只在内存里按「岚潮在这一期翻转」出稿，在基地开日报看头条（不碰日报与百兽志存档）。</summary>
        private static BenchCase HeadlineCase(BestiaryTestBench bench)
        {
            return new BenchCase
            {
                Id = "news.headline",
                LabelCn = "看日报头条（只在内存里按「岚潮这一期翻转」出稿；在基地开日报）",
                LabelEn = "Daily report headline as if the surge flipped this issue (memory only; opens the report at base)",
                Judge = BenchJudge.Eyes,
                EyesCn = "头条是岚潮稿：「风暴区的云漫出来了」或「天边那团云，不走了」，正文只写见闻、不讲机制；显示创刊号说明这个档还没出过第一期（换个档再看）",
                EyesEn = "The headline is a surge story (clouds spilling over / the cloud isn't leaving), plain news, no mechanics; a First Issue means this save has no report yet",
                Start = run =>
                {
                    if (!InBase()) return "在基地才有日报（先回基地）";
                    NewsRestore(bench);
                    BestiaryNews.DevFlippedToday = true;
                    DailyReportIssue issue = DailyReportContent.BuildCurrentIssue();
                    bench.Note("BENCH_NEWS headline=" + (issue != null ? issue.Headline + " | " + issue.HeadlineBody : "-"));
                    bench.Host.OpenDailyReportUI();
                    return null;
                },
            };
        }

        /// <summary>NPC 见闻：逐句列出每个人会说的（岚潮一句 / 传闻三句），之后问候必说这一类（只改内存）。</summary>
        private static BenchCase NpcLinesCase(BestiaryTestBench bench, bool surge)
        {
            return new BenchCase
            {
                Id = surge ? "news.npc_surge" : "news.npc_rumor",
                LabelCn = surge ? "看 NPC 的岚潮见闻（叮当、羽织、阿稳、钟守、其他人；之后问候必说这一句）"
                    : "看 NPC 的地图 Boss 传闻（叮当、阿稳、其他人各三句；之后问候必说一句）",
                LabelEn = surge ? "NPC surge lines (greetings then always include one)" : "NPC map boss rumors (greetings then always include one)",
                Judge = BenchJudge.Eyes,
                Start = run =>
                {
                    NewsRestore(bench);
                    BestiaryNews.DevForceLine = surge ? 1 : 2;
                    string[] ids = surge
                        ? new[] { GoblinAffinityConfig.NPC_ID, NurseAffinityConfig.NPC_ID, BestiaryNews.CourierNpcId, BestiaryNews.BellkeeperNpcId, "bestiary_bench_npc" }
                        : new[] { GoblinAffinityConfig.NPC_ID, BestiaryNews.CourierNpcId, "bestiary_bench_npc" };
                    string[] names = surge ? new[] { "叮当", "羽织", "阿稳", "钟守", "其他人" } : new[] { "叮当", "阿稳", "其他人" };
                    var text = new System.Text.StringBuilder(surge ? "口吻跟人设：叮当自称「叮当」，钟守只在铜牌上写字；只说见闻、不讲机制、不报数字。"
                        : "阿稳说亲眼见的，叮当用自称转述，其余人说「听跑腿的说」；第三句（风暴区）要先在地图里打倒过龙裔才会说。");
                    for (int i = 0; i < ids.Length; i++)
                    {
                        List<string> lines = BestiaryNews.DevLines(ids[i]);
                        for (int k = surge ? 0 : 1; k < (surge ? 1 : lines.Count); k++)
                        {
                            text.Append("\n· ").Append(names[i]).Append("：").Append(lines[k]);
                            bench.Note("BENCH_NPC_LINE " + ids[i] + " " + lines[k]);
                        }
                    }
                    text.Append(InBase() ? "\n现在去找他们说话，问候里会带这一类（关测试台还原）。" : "\n回基地找他们说话，问候里会带这一类（关测试台还原）。");
                    run.Case.EyesCn = text.ToString();
                    run.Case.EyesEn = text.ToString();
                    return null;
                },
            };
        }

        // ---------------- 全部连测 ----------------

        /// <summary>首页的「全部连测」：轮到它时展开成整串（先开无敌，逐张图去、逐家测，最后全部成套项与日报见闻）。</summary>
        private static BenchCase MarathonCase(BestiaryTestBench bench)
        {
            return new BenchCase
            {
                Id = "marathon",
                LabelCn = "全部连测：逐张图自己去、每家逐项测，再跑全部成套项（要看的停下等你判；只用测试档，耗时几个小时）",
                LabelEn = "Run everything: every map, every family, then every suite (stops for your judgement; test saves only; hours)",
                Judge = BenchJudge.Auto,
                Expand = () => MarathonCases(bench),
            };
        }

        private static List<BenchCase> MarathonCases(BestiaryTestBench bench)
        {
            var biomes = new List<BestiaryBiome>();
            string here = HereBiome();
            foreach (BestiaryBiome biome in Biomes())
            {
                if (Travelable(biome.Id) == null) continue;
                if (string.Equals(biome.Id, here, StringComparison.Ordinal)) biomes.Insert(0, biome);
                else biomes.Add(biome);
            }
            var list = new List<BenchCase>();
            // 全图共用的家族、小动物与世界事件放在第一张真正到了的图上测（第一张没去成就顺延到下一张）。
            var shared = new bool[1];
            foreach (BestiaryBiome biome in biomes)
            {
                BestiaryBiome b = biome;
                list.Add(TravelCase(bench, b));
                list.Add(new BenchCase { Id = "marathon." + b.Id, LabelCn = b.NameCN, LabelEn = b.NameEN, Expand = () => MarathonBiome(bench, b, shared) });
            }
            list.Add(AllSegmentsCase(bench));
            list.Add(HeadlineCase(bench));
            list.Add(NpcLinesCase(bench, true));
            list.Add(NpcLinesCase(bench, false));
            bench.Note("BENCH_MARATHON biomes=" + biomes.Count);
            return list;
        }

        /// <summary>到了这张图：开无敌、清场，每家逐项测完清场；第一张到了的图另测全图共用的家族、小动物与世界事件。没到就整张跳过。</summary>
        private static List<BenchCase> MarathonBiome(BestiaryTestBench bench, BestiaryBiome biome, bool[] shared)
        {
            var list = new List<BenchCase>();
            if (!IsIn(biome.Id))
            {
                bench.Note("BENCH_MARATHON 没到「" + biome.NameCN + "」，这张图跳过");
                return list;
            }
            bool first = !shared[0];
            shared[0] = true;
            list.Add(GodCase(bench, true));
            list.Add(ClearCase());
            var families = FamiliesOf(biome.Id);
            if (first) families.AddRange(FamiliesOf(SharedBiome));
            foreach (BestiaryFamily f in families)
            {
                list.AddRange(Family(bench, f).Cases);
                list.Add(ClearCase());
            }
            if (!first) return list;
            list.AddRange(Critters().Cases);
            list.Add(MimicCase());
            list.Add(RedMoonCase(bench, true));
            list.Add(RedMoonCase(bench, false));
            list.Add(EventCase("event.scout", "叫一架斥候无人机", "Call a scout drone", raid => raid.DevForceScout(),
                "斥候无人机飞来、照到你后附近的同伴盯上你", "The scout drone arrives and, once it spots you, nearby enemies turn on you"));
            list.Add(EventCase("event.windscar", "刷风痕（不看天气与岚潮）", "Spawn the windscar (ignores weather and surge)",
                raid => { string result = raid.TrySpawnWindscar(); return result == "spawning" ? null : result; },
                "风痕按本图群系换色，地图上有跟着它走的图钉", "The windscar takes this biome's tint and a pin follows it on the map"));
            list.Add(WeatherCase(bench, Weather.Rainy, "雨", "Rainy"));
            list.Add(WeatherCase(bench, Weather.Stormy_I, "暴风 I", "Storm I"));
            list.Add(WeatherCase(bench, Weather.Stormy_II, "暴风 II", "Storm II"));
            list.Add(WeatherCase(bench, Weather.Sunny, "晴", "Sunny"));
            // 兽潮放在这张图最后：一波一波地来，判完就去下一张图。
            list.Add(EventCase("event.horde", "叫兽潮", "Call a horde", raid => raid.DevForceHorde(),
                "兽潮进度条出现，一波一波地来，打完收尾", "The horde bar appears, waves come and it wraps up"));
            return list;
        }
    }
}
#endif
