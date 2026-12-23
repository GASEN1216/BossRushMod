#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestBenchCases.cs - 百兽志测试台的页面与测试项（只在 Dev 构建里存在）
// ============================================================================
// 首页：通用、小动物、九个群系与全图共用。群系页：这一群系的家族；本图的每家另带一条「刷一只」，可整页依次刷。
// 家族页：刷一只、拉到跟前、看模样、招式（放出来 + 看样子）、走法、每条词条、打倒。
// 全部只走现成的生产 / Dev 入口，判据读现成的计数：
// - 刷怪只经 BestiaryRaid.DevSpawnFamily（照挡存活与性能上限），判这一家本趟刷出的只数（DevCountFamily）涨没涨。
// - 招式经 BestiaryRaid.DevCastAbility（不看仇恨、距离、冷却，冲着主角放一次），判这一类招式的计数（DevAbilityUses）、
//   光环开着没有、正面减伤挡过没有。倒下才放的由这里打倒它；正面减伤由这里让它转过来、从正面打一下。
// - 走法与词条经 BestiaryRaid.DevTriggerMechanic（与全自动 bestiary_trigger 同一个入口、同样的配套：分裂 / 自爆 / 亡语打倒、
//   缩壳连打四下、闻声先放一声枪响、爆头用爆头打倒、骨折核到后从主角身上摘掉），判机制计数（DevMechanicUses）。
// - 世界事件、岚潮、天气、小动物、地图 Boss 走各自现成的 Dev 入口；改过的开关登记 bench.AddRestore，关面板时还原。
// 不在本图的家族不跨群系刷：群系页、家族页给一个「去这张图」；巢穴主另有「传送到巢穴附近」；包抄先凑队再测。
//   这三样在 BestiaryTestBenchTravel.cs（同一个 partial 类）。
// 外观陈列（首页「全部」、群系页「这一群系」）只看样子：经 BestiaryShowcase.Show 摆假人（停 AI、无敌、不掉箱、不进这一趟的计数），
//   不走 DevSpawnFamily，所以能跨群系一次摆齐；这里不造角色，只调它、读它的进度。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.Weathers;
using Pathfinding;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal static partial class BestiaryTestBenchCases
    {
        private const float SpawnMeters = 28f, PullMeters = 7f, SpawnRetrySeconds = 2f;
        private const int CritterBatch = 3, FlankPack = 3;
        private const string SharedBiome = "all", WarehouseBiome = "Warehouse", TidegateBiome = "Tidegate", SkyIslandBiome = "SkyIsland",
            LastShiftBiome = "LastShift";

        // ---------------- 首页 ----------------

        internal static BenchPage Home(BestiaryTestBench bench)
        {
            var page = new BenchPage
            {
                TitleCn = "百兽志测试台",
                TitleEn = "Bestiary test bench",
                InfoCn = "按群系找到怪，点进去逐项测。√ 自动判通过，× 不通过（下面一行是原因），［看］的项放完停下等你按通过 / 不通过。只用测试档。",
                InfoEn = "Find a family by biome and test it item by item. √ auto pass, × fail (reason below); [look] items stop for your Pass / Fail. Test saves only.",
                Reload = () => Home(bench),
            };
            page.Links.Add(Link("通用：物品、无敌、世界事件、岚潮、天气、地图 Boss", "General: items, god mode, world events, storm surge, weather, map boss",
                () => General(bench)));
            page.Links.Add(Link("小动物", "Critters", Critters));
            string here = HereBiome();
            foreach (BestiaryBiome biome in Biomes())
            {
                BestiaryBiome b = biome;
                int count = FamiliesOf(b.Id).Count;
                bool isHere = string.Equals(b.Id, here, StringComparison.Ordinal);
                page.Links.Add(Link((isHere ? "★ " : string.Empty) + b.NameCN + (isHere ? "（本图）" : string.Empty) + " · " + count + " 种",
                    (isHere ? "★ " : string.Empty) + b.NameEN + (isHere ? " (this map)" : string.Empty) + " · " + count,
                    () => Biome(bench, b.Id, b.NameCN, b.NameEN)));
            }
            page.Links.Add(Link("全图共用 · " + FamiliesOf(SharedBiome).Count + " 种", "Shared by every map · " + FamiliesOf(SharedBiome).Count,
                () => Biome(bench, SharedBiome, "全图共用", "Shared by every map")));
            // 家族页测不到的（物品、消耗品、武器、习性、世界事件、钓鱼、岚潮、日报见闻、地图 Boss…）与全部连测：BestiaryTestBenchSegments.cs。
            page.Links.Add(Link("成套测：物品、消耗品、武器与套装、习性、世界事件、钓鱼、岚潮、日报见闻、地图 Boss、拟态、特效",
                "Suites: items, consumables, weapons and sets, habits, events, fishing, surge, news, map bosses, mimics, effects", () => SegmentsHome(bench)));
            page.Cases.Add(ShowcaseCase(bench, "all", AllFamilies(), "全部百兽志敌人", "every Bestiary enemy"));
            page.Cases.Add(ShowcaseClearCase());
            page.Cases.Add(PerformCase(false));
            page.Cases.Add(PerformCase(true));
            page.Cases.Add(ParadeCase(bench, "all", AllFamilies(), "全部百兽志敌人", "every Bestiary enemy"));
            page.Cases.Add(MarathonCase(bench));
            return page;
        }

        // ---------------- 外观陈列（BestiaryShowcase.cs） ----------------

        /// <summary>按群系顺序列全部家族（九张图在前，全图共用在后），陈列时每个群系另起一排。</summary>
        private static List<BestiaryFamily> AllFamilies()
        {
            var all = new List<BestiaryFamily>();
            foreach (BestiaryBiome b in Biomes()) all.AddRange(FamiliesOf(b.Id));
            all.AddRange(FamiliesOf(SharedBiome));
            return all;
        }

        /// <summary>
        /// 外观陈列：只看样子的假人按可走空地排成方阵（停 AI、无敌、不掉箱、不进这一趟的计数），不在本图的群系也能摆。
        /// 自动判「摆出来了」，再停下等人逐只看样子；关面板时收起。
        /// </summary>
        private static BenchCase ShowcaseCase(BestiaryTestBench bench, string id, List<BestiaryFamily> families, string whatCn, string whatEn)
        {
            return new BenchCase
            {
                Id = "showcase." + id,
                LabelCn = "外观陈列：" + whatCn + "（" + families.Count + " 种，按空地排开）",
                LabelEn = "Showcase: " + whatEn + " (" + families.Count + ", laid out on open ground)",
                Judge = BenchJudge.Eyes,
                TimeoutSeconds = 30f + families.Count,
                EyesCn = "逐只看：头上名字、模样、配色与挂件对，同群系的彼此认得出，不穿模、不悬空、不陷地（站着不动、打不死）",
                EyesEn = "One by one: name, model, colours and props right, families of a biome tell apart, no clipping, floating or sinking (they stand still and cannot die)",
                Start = run =>
                {
                    string why = BestiaryShowcase.Show(families);
                    if (why != null) return why;
                    bench.AddRestore(BestiaryShowcase.Clear);
                    run.State = BestiaryShowcase.Current;
                    return null;
                },
                Probe = run =>
                {
                    BestiaryShowcase s = BestiaryShowcase.Current;
                    if (s == null || !ReferenceEquals(s, run.State)) return BenchProbe.Fail("陈列被收起了");
                    if (!s.Done) return BenchProbe.Pending("正在摆 " + s.Attempted + "/" + s.Requested);
                    bench.Note("SHOWCASE " + s.Summary());
                    return s.Placed > 0 && s.Placed == s.Requested && s.Failures.Count == 0 ? BenchProbe.Pass(s.Summary()) : BenchProbe.Fail(s.Summary());
                },
            };
        }

        /// <summary>
        /// 逐个拍照：一只一只摆到当前镜头正前方、截屏、收走（BestiaryShowcase.Parade）。用哪种视角拍由玩家先调好镜头；
        /// 截图那一帧藏起测试台。自动判「拍完了」，图与 index.tsv 在 BossRushTestReports/bestiary-photos-&lt;时间&gt;/。
        /// </summary>
        private static BenchCase ParadeCase(BestiaryTestBench bench, string id, List<BestiaryFamily> families, string whatCn, string whatEn)
        {
            return new BenchCase
            {
                Id = "parade." + id,
                LabelCn = "逐个拍照：" + whatCn + "（" + families.Count + " 种，摆到镜头前截屏）",
                LabelEn = "Photo each: " + whatEn + " (" + families.Count + ", one at a time in front of the camera)",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 30f + families.Count * 4f,
                Start = run =>
                {
                    string why = BestiaryShowcase.Parade(families, bench.HideForShot);
                    if (why != null) return why;
                    bench.AddRestore(BestiaryShowcase.Clear);
                    run.State = BestiaryShowcase.Current;
                    return null;
                },
                Probe = run =>
                {
                    BestiaryShowcase s = BestiaryShowcase.Current;
                    if (s == null || !ReferenceEquals(s, run.State)) return BenchProbe.Fail("拍照被停了");
                    if (!s.Done) return BenchProbe.Pending("正在拍 " + s.Attempted + "/" + s.Requested);
                    bench.Note("PARADE " + s.Summary());
                    string summary = s.Summary();
                    bool complete = s.Photos > 0 && s.Photos == s.Requested && s.Failures.Count == 0;
                    BestiaryShowcase.Clear();
                    return complete ? BenchProbe.Pass(summary) : BenchProbe.Fail(summary);
                },
                Cancel = BestiaryShowcase.Clear,
            };
        }

        /// <summary>陈列出招（BestiaryShowcase.Perform）：摆好的假人放一次自己的招，全部一起或逐个排队；只演不打，演完等人看力量感。</summary>
        private static BenchCase PerformCase(bool queue)
        {
            return new BenchCase
            {
                Id = queue ? "showcase.perform_queue" : "showcase.perform_all",
                LabelCn = queue ? "陈列出招：逐个排队（先摆陈列，一只演完下一只）" : "陈列出招：全部一起（先摆陈列）",
                LabelEn = queue ? "Showcase attacks: one by one (lay out first)" : "Showcase attacks: all at once (lay out first)",
                Judge = BenchJudge.Eyes,
                TimeoutSeconds = queue ? 900f : 30f,
                EyesCn = "大型怪蓄力慢起渐快并抖、出手一甩、收势不回弹，落地有冲击环、闷响和震屏（巢穴主留裂痕）；其余按家族核对命中、号令、警报、护盾、伏击等招式表现。只演不打",
                EyesEn = "Big bodies wind up slow-then-fast with a shiver, snap the strike, settle without bounce; landing ring, thud and shake (cracks for lair hosts). Check each family’s own hit, command, alarm, shield or ambush effect. No damage",
                Start = run => BestiaryShowcase.Perform(queue),
                Probe = run =>
                {
                    BestiaryShowcase s = BestiaryShowcase.Current;
                    if (s == null) return BenchProbe.Fail("陈列被收起了");
                    if (s.Performing) return BenchProbe.Pending("出招 " + s.Performed + "/" + s.PerformTotal + (s.PerformingName != null ? "：" + s.PerformingName : string.Empty));
                    return s.PerformErrors == 0 && s.Performed == s.PerformTotal ? BenchProbe.Pass(s.PerformSummary()) : BenchProbe.Fail(s.PerformSummary());
                },
                Cancel = BestiaryShowcase.StopPerform,
            };
        }

        private static BenchCase ShowcaseClearCase()
        {
            return new BenchCase
            {
                Id = "showcase.clear",
                LabelCn = "收起陈列",
                LabelEn = "Clear the showcase",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 3f,
                Start = run => { BestiaryShowcase.Clear(); return null; },
                Probe = run => BestiaryShowcase.Current == null ? BenchProbe.Pass("收起了") : BenchProbe.Pending("等收起"),
            };
        }

        /// <summary>面板上方一行读数。</summary>
        internal static string StatusLine()
        {
            BestiaryRaid raid = Raid();
            if (raid == null)
                return L10n.T("不在百兽志开着的出击里：进正常出击后才能刷怪、放招（外观陈列在基地也能用）。", "Not in a raid with the Bestiary open: enter a normal raid to spawn and cast (the showcase works at the base too).");
            var s = new BestiaryGuideSnapshot();
            raid.DevObserve(ref s);
            return L10n.T("本图 ", "Map ") + L10n.T(raid.Biome.NameCN, raid.Biome.NameEN)
                + L10n.T("　存活 ", "  alive ") + s.Alive + "/" + s.AliveCap
                + L10n.T("　刷出 ", "  spawned ") + s.Spawned
                + L10n.T("　倒下 ", "  down ") + s.Dead
                + (s.Frozen ? L10n.T("　（模式占图，已停刷）", "  (a mode took the map)") : string.Empty);
        }

        // ---------------- 群系与家族 ----------------

        private static BenchPage Biome(BestiaryTestBench bench, string biomeId, string nameCn, string nameEn)
        {
            bool here = Spawnable(biomeId);
            BestiaryBiome travel = here ? null : Travelable(biomeId);
            List<BestiaryFamily> families = FamiliesOf(biomeId);
            var page = new BenchPage
            {
                TitleCn = nameCn,
                TitleEn = nameEn,
                InfoCn = here ? "点名字进去逐项测；下面每家一条「刷一只」，可整页依次刷。"
                    : travel != null ? "不在本图。点下面「去「" + nameCn + "」」直接过去，到了这页换成能测的按钮。"
                    : "不在百兽志开着的出击里：逐项测要进任意正常出击；下面的外观陈列在这里就能摆。",
                InfoEn = here ? "Open a family to test it; below, one \"spawn\" per family, or run them all."
                    : travel != null ? "Not this map. Use \"Go to " + nameEn + "\" below; this page turns into test buttons when you arrive."
                    : "Not in a raid with the Bestiary open: enter any normal raid to test; the showcase below works here.",
                Reload = () => Biome(bench, biomeId, nameCn, nameEn),
            };
            foreach (BestiaryFamily family in families)
            {
                BestiaryFamily f = family;
                page.Links.Add(Link(SlotCn(f.Slot) + " · " + f.NameCN, SlotEn(f.Slot) + " · " + f.NameEN, () => Family(bench, f)));
            }
            if (travel != null) page.Cases.Add(TravelCase(bench, travel));
            // 外观陈列不占这一趟的家族表，基地和任意出击里都能摆。
            if (families.Count > 0)
            {
                page.Cases.Add(ShowcaseCase(bench, biomeId, families, nameCn, nameEn));
                page.Cases.Add(PerformCase(false));
                page.Cases.Add(PerformCase(true));
                page.Cases.Add(ParadeCase(bench, biomeId, families, nameCn, nameEn));
            }
            if (here)
                foreach (BestiaryFamily family in families) page.Cases.Add(SpawnCase(family));
            return page;
        }

        private static BenchPage Family(BestiaryTestBench bench, BestiaryFamily f)
        {
            bool here = Spawnable(f.Biome);
            BestiaryBiome travel = here ? null : Travelable(f.Biome);
            BestiaryAbility a = BestiaryAbilityRules.Find(f.Ability);
            var page = new BenchPage
            {
                TitleCn = SlotCn(f.Slot) + " · " + f.NameCN,
                TitleEn = SlotEn(f.Slot) + " · " + f.NameEN,
                InfoCn = Info(f, a, true) + (here ? string.Empty : travel != null ? "\n不在本图：点下面「去」直接过去，到了换成能测的按钮。" : "\n进任意正常出击后再测。"),
                InfoEn = Info(f, a, false) + (here ? string.Empty : travel != null ? "\nNot this map: use \"Go\" below; test buttons appear on arrival." : "\nEnter any normal raid first."),
                Reload = () => Family(bench, f),
            };
            if (!here)
            {
                if (travel != null) page.Cases.Add(TravelCase(bench, travel));
                return page;
            }
            page.Cases.Add(SpawnCase(f));
            page.Cases.Add(PullCase(f));
            page.Cases.Add(LookCase(f));
            if (a != null)
            {
                page.Cases.Add(CastCase(f, a, false));
                page.Cases.Add(CastCase(f, a, true));
            }
            BestiaryGait gait = BestiaryMechanicRules.FindGait(f.Gait);
            BestiaryMechanic gaitMech = BestiaryMechanicJudge.Parse(f.Gait);
            if (gaitMech == BestiaryMechanic.Mimic || f.Slot == BestiarySlot.Mimic) page.Cases.Add(MimicCase());
            if (gaitMech != BestiaryMechanic.None && gait != null) AddMechanic(page, f, gaitMech, "走法", "Gait", gait.NameCN, gait.NameEN);
            if (gait != null && f.Gait != BestiaryMechanicRules.DefaultGait) page.Cases.Add(GaitLookCase(f, gait));
            foreach (string id in f.Affixes)
            {
                BestiaryMechanic mech = BestiaryMechanicJudge.Parse(id);
                BestiaryAffix affix = BestiaryMechanicRules.FindAffix(id);
                if (mech == BestiaryMechanic.None || affix == null) continue;
                AddMechanic(page, f, mech, "词条", "Affix", affix.NameCN, affix.NameEN);
            }
            if (f.Slot == BestiarySlot.Lair) page.Cases.Add(LairCase(f));
            page.Cases.Add(KillCase(f));
            return page;
        }

        /// <summary>包抄要前排同伴，单独凑队（自动判 + 看样子）；其余机制一条当场触发。</summary>
        private static void AddMechanic(BenchPage page, BestiaryFamily f, BestiaryMechanic mech, string kindCn, string kindEn, string nameCn, string nameEn)
        {
            if (mech == BestiaryMechanic.Flank)
            {
                page.Cases.Add(FlankCase(f, kindCn, kindEn, nameCn, nameEn, false));
                page.Cases.Add(FlankCase(f, kindCn, kindEn, nameCn, nameEn, true));
                return;
            }
            page.Cases.Add(MechanicCase(f, mech, kindCn, kindEn, nameCn, nameEn));
        }

        private static string Info(BestiaryFamily f, BestiaryAbility a, bool zh)
        {
            BestiaryGait gait = BestiaryMechanicRules.FindGait(f.Gait);
            string ability = a == null ? (zh ? "没有专属招式" : "no signature move")
                : (zh ? "招式「" + a.NameCN + "」（" + KindCn(a.Kind) + "，" + TriggerCn(a.Trigger) + "）"
                      : "Move \"" + a.NameEN + "\" (" + a.Kind + ", " + a.Trigger + ")");
            string gaitText = gait == null ? f.Gait : (zh ? gait.NameCN : gait.NameEN);
            return (zh ? "走法 " : "Gait ") + gaitText + (zh ? "　习性 " : "  Habits ") + CodexBestiaryText.Habits(f, zh) + "\n" + ability + "\n"
                + (zh ? "生命 ×" : "Health ×") + f.Health.ToString("0.##") + (zh ? "　伤害 ×" : "  Damage ×") + f.Damage.ToString("0.##")
                + (zh ? "　体型 ×" : "  Size ×") + f.Scale.ToString("0.##") + "　id " + f.Id;
        }

        // ---------------- 家族测试项 ----------------

        private static BenchCase SpawnCase(BestiaryFamily f)
        {
            return new BenchCase
            {
                Id = f.Id + ".spawn",
                LabelCn = "刷一只 " + f.NameCN,
                LabelEn = "Spawn one " + f.NameEN,
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 25f,
                Start = run =>
                {
                    BestiaryRaid raid;
                    int index;
                    string why = Locate(f, out raid, out index);
                    if (why != null) return why;
                    var s = new SpawnState();
                    run.State = s;
                    run.Base0 = Born(raid, index);
                    return TrySpawn(raid, f, s);
                },
                Probe = run =>
                {
                    BestiaryRaid raid;
                    int index;
                    string why = Locate(f, out raid, out index);
                    if (why != null) return BenchProbe.Fail(why);
                    int born = Born(raid, index);
                    if (born > run.Base0) return BenchProbe.Pass("刷出（这一家本趟 " + run.Base0 + " → " + born + "）");
                    var s = (SpawnState)run.State;
                    string again = RetrySpawn(raid, f, s);
                    return again != null ? BenchProbe.Fail(again) : BenchProbe.Pending(s.Waiting);
                },
            };
        }

        private static BenchCase PullCase(BestiaryFamily f)
        {
            return WithMember(f, "pull", "拉一只到我跟前（" + PullMeters.ToString("0") + " 米）", "Pull one in front of me", BenchJudge.Auto, 25f,
                (raid, r, player) => PullNear(r.Member, player),
                (raid, r) =>
                {
                    float d = Distance(r.Member);
                    return d <= PullMeters + 4f ? BenchProbe.Pass("在 " + d.ToString("0.0") + " 米") : BenchProbe.Pending("离主角 " + d.ToString("0.0") + " 米");
                }, null, null);
        }

        private static BenchCase LookCase(BestiaryFamily f)
        {
            BestiaryGait gait = BestiaryMechanicRules.FindGait(f.Gait);
            string gaitCn = gait != null && f.Gait != BestiaryMechanicRules.DefaultGait ? "走起来像「" + gait.NameCN + "」、" : string.Empty;
            string gaitEn = gait != null && f.Gait != BestiaryMechanicRules.DefaultGait ? "moves like \"" + gait.NameEN + "\", " : string.Empty;
            return WithMember(f, "look", "看模样、名字与血条", "Check looks, name and health bar", BenchJudge.Eyes, 25f,
                (raid, r, player) => PullNear(r.Member, player),
                (raid, r) => BenchProbe.Pass("拉到跟前了"),
                "「" + f.NameCN + "」：头上名字与血条对，模样与配色对，" + gaitCn + "不穿模、不悬空、不陷地",
                "\"" + f.NameEN + "\": name and health bar right, model and colours right, " + gaitEn + "no clipping, floating or sinking");
        }

        /// <summary>招式：不看仇恨冲着主角放一次。eyes 为假时自动判计数；为真时放出来以后停下等人看样子。</summary>
        private static BenchCase CastCase(BestiaryFamily f, BestiaryAbility a, bool eyes)
        {
            return WithMember(f, eyes ? "cast_look" : "cast",
                eyes ? "看招式「" + a.NameCN + "」的样子" : "放招式「" + a.NameCN + "」（不看仇恨）",
                eyes ? "Look at move \"" + a.NameEN + "\"" : "Cast \"" + a.NameEN + "\" (ignores aggro)",
                eyes ? BenchJudge.Eyes : BenchJudge.Auto, 15f,
                (raid, r, player) =>
                {
                    // 风痕的招式按本趟群系换过（LocalizeWindscar），按这一只身上实际挂的招式数。
                    r.Kind = r.Member.Ability != null ? r.Member.Ability.Kind : a.Kind;
                    r.Base = r.Member.DevAbilityUses(r.Kind);
                    r.GuardBase = r.Member.GuardFlashAt;
                    string why = raid.DevCastAbility(r.Member, player);
                    if (why == "needs_kill") return Kill(r.Member, player) ? null : "倒下才放的招式：打不倒它";
                    if (why == "needs_front_hit") return FrontHit(r.Member, player);
                    return why == null ? null : "没放出来：" + why;
                },
                (raid, r) =>
                {
                    int uses = r.Member.DevAbilityUses(r.Kind);
                    if (uses > r.Base) return BenchProbe.Pass("放出来了（" + KindCn(r.Kind) + "计数 " + r.Base + " → " + uses + "）");
                    BestiaryMember m = r.Member;
                    if (m != null && r.Kind == BestiaryAbilityKind.Aura && m.Aura != null && m.Aura.Live) return BenchProbe.Pass("光环开着");
                    if (m != null && r.Kind == BestiaryAbilityKind.Guard && m.GuardFlashAt > r.GuardBase) return BenchProbe.Pass("正面挡下了");
                    return BenchProbe.Pending("等招式放出来（" + KindCn(r.Kind) + "计数还是 " + uses + "）");
                },
                "「" + a.NameCN + "」：预警、特效与打击感对，伤到人的范围和预警圈一致，放完不留残影",
                "\"" + a.NameEN + "\": warning, effects and impact right, damage area matches the warning, nothing left behind");
        }

        private static BenchCase GaitLookCase(BestiaryFamily f, BestiaryGait gait)
        {
            return WithMember(f, "gait_look", "看走法「" + gait.NameCN + "」", "Look at gait \"" + gait.NameEN + "\"", BenchJudge.Eyes, 25f,
                (raid, r, player) => PullNear(r.Member, player),
                (raid, r) => BenchProbe.Pass("拉到跟前了"),
                "「" + f.NameCN + "」朝你过来时走法像「" + gait.NameCN + "」，动作连贯、不抽搐、不卡地形",
                "\"" + f.NameEN + "\" approaches like \"" + gait.NameEN + "\": smooth, no twitching, not stuck");
        }

        private static BenchCase MechanicCase(BestiaryFamily f, BestiaryMechanic mech, string kindCn, string kindEn, string nameCn, string nameEn)
        {
            bool thief = mech == BestiaryMechanic.Thief;
            return WithMember(f, "mech_" + BestiaryMechanicJudge.IdOf(mech),
                kindCn + "「" + nameCn + "」（当场触发" + (thief ? "，会真从背包摸走一件" : string.Empty) + "）",
                kindEn + " \"" + nameEn + "\" (trigger now" + (thief ? ", really takes an item from your bag" : string.Empty) + ")",
                BenchJudge.Auto, mech == BestiaryMechanic.Mount ? 30f : 15f,
                (raid, r, player) =>
                {
                    r.Base = r.Member.DevMechanicUses(mech);
                    BestiaryMember m = r.Member;
                    string why;
                    switch (mech)
                    {
                        case BestiaryMechanic.Headshot:
                            return HeadshotKill(m, player);
                        case BestiaryMechanic.Hear:
                        {
                            Vector3 at = m.Character.transform.position + Vector3.right * 8f;
                            AIMainBrain.MakeSound(new AISound { pos = at, radius = 30f, fromTeam = player.Team, soundType = SoundTypes.combatSound, fromCharacter = player });
                            why = raid.DevTriggerMechanic(mech, m, player);
                            return why == null ? null : "没触发：" + why;
                        }
                        case BestiaryMechanic.Heal:
                            why = WoundAlly(m);
                            if (why != null) return why;
                            break;
                    }
                    why = raid.DevTriggerMechanic(mech, m, player);
                    if (why != null) return "没触发：" + why;
                    // 盲听没有「发起」：计数在登记时就记了，触发入口核的是视距确实压短了；返回 null 就是核过了。
                    if (mech == BestiaryMechanic.BlindHearing) r.Base = -1;
                    if (mech == BestiaryMechanic.Split || mech == BestiaryMechanic.Explode || mech == BestiaryMechanic.DeathField)
                        return Kill(m, player) ? null : "要打倒它才生效：打不倒";
                    if (mech == BestiaryMechanic.Shell) return SmallHits(m, player, 4);
                    return null;
                },
                (raid, r) =>
                {
                    if (r.Base < 0) return BenchProbe.Pass("视距压短了，靠听");
                    if (mech == BestiaryMechanic.Mount && r.Member.Mech != null && r.Member.Mech.Mounted)
                        return BenchProbe.Pass("这一只已骑上坐骑");
                    int uses = r.Member.DevMechanicUses(mech);
                    if (uses <= r.Base) return BenchProbe.Pending("等它生效（计数还是 " + uses + "）");
                    if (mech == BestiaryMechanic.BoneCrack) ClearBoneCrack();
                    return BenchProbe.Pass("生效了（计数 " + r.Base + " → " + uses + "）");
                }, null, null);
        }

        private static BenchCase KillCase(BestiaryFamily f)
        {
            return WithMember(f, "kill", "打倒一只（看计数与掉落）", "Knock one down", BenchJudge.Auto, 25f,
                (raid, r, player) => Kill(r.Member, player) ? null : "打不倒它",
                (raid, r) =>
                {
                    if (!r.Member.DevDeathObserved) return BenchProbe.Pending("等这一只的官方倒下事件");
                    if (!r.Member.DevDropEligible) return BenchProbe.Pass("目标已倒下；代刷幼体没有掉落");
                    if (!r.Member.DevDropRolled) return BenchProbe.Fail("掉落结算未执行");
                    int expected = r.Member.DevExpectedDropStacks;
                    int dropped = r.Member.DevDroppedStacks;
                    if (expected != dropped) return BenchProbe.Fail("可拾取物 " + dropped + "/" + expected + " 叠");
                    return BenchProbe.Pass(expected == 0 ? "目标已倒下；本次没有掷到掉落" : "目标已倒下；已生成 " + dropped + " 叠可拾取物");
                }, null, null);
        }

        private static BenchCase MimicCase()
        {
            return new BenchCase
            {
                Id = "event.mimic",
                LabelCn = "触发拟态（本图的拟态家族）",
                LabelEn = "Trigger the mimic (this map's mimic family)",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 20f,
                Start = run =>
                {
                    BestiaryRaid raid = Raid();
                    if (raid == null) return NotInRaid;
                    run.Base0 = raid.DevMimicSpawned;
                    string why = raid.DevForceMimic();
                    return why == null ? null : "没触发：" + why;
                },
                Probe = run =>
                {
                    BestiaryRaid raid = Raid();
                    if (raid == null) return BenchProbe.Fail(NotInRaid);
                    int now = raid.DevMimicSpawned;
                    return now > run.Base0 ? BenchProbe.Pass("拟态刷出（" + run.Base0 + " → " + now + "）") : BenchProbe.Pending("等拟态刷出");
                },
            };
        }

        // ---------------- 通用 ----------------

        private static BenchPage General(BestiaryTestBench bench)
        {
            var page = new BenchPage
            {
                TitleCn = "通用",
                TitleEn = "General",
                InfoCn = "发东西会进存档，只用测试档。无敌、天气、岚潮阶段、赤月夜是临时开关，关面板时还原。",
                InfoEn = "Items go into the save: test saves only. God mode, weather, surge phase and red moon are temporary and restored when the bench closes.",
            };
            page.Cases.Add(GodCase(bench, true));
            page.Cases.Add(GodCase(bench, false));
            page.Cases.Add(GiveCase("give.gear", "给我全部百兽志装备（54 件，进存档）", "Give all Bestiary gear (54, saved)", BestiaryDebugControls.GiveGear));
            page.Cases.Add(GiveCase("give.supplies", "给我材料、消耗品、蓝图与小动物物品（进存档）", "Give materials, consumables, blueprints, critter items (saved)",
                BestiaryDebugControls.GiveSupplies));
            page.Cases.Add(ClearCase());
            page.Cases.Add(RedMoonCase(bench, true));
            page.Cases.Add(RedMoonCase(bench, false));
            page.Cases.Add(EventCase("event.scout", "叫一架斥候无人机", "Call a scout drone", raid => raid.DevForceScout(),
                "斥候无人机飞来、照到你后附近的同伴盯上你", "The scout drone arrives and, once it spots you, nearby enemies turn on you"));
            page.Cases.Add(EventCase("event.horde", "叫兽潮", "Call a horde", raid => raid.DevForceHorde(),
                "兽潮进度条出现，一波一波地来，打完收尾", "The horde bar appears, waves come and it wraps up"));
            page.Cases.Add(MimicCase());
            page.Cases.Add(EventCase("event.windscar", "刷风痕（不看天气与岚潮）", "Spawn the windscar (ignores weather and surge)",
                raid => { string result = raid.TrySpawnWindscar(); return result == "spawning" ? null : result; },
                "风痕按本图群系换色，地图上有跟着它走的图钉", "The windscar takes this biome's tint and a pin follows it on the map"));
            page.Cases.Add(PhaseCase(bench, 1));
            page.Cases.Add(PhaseCase(bench, -1));
            page.Cases.Add(new BenchCase
            {
                Id = "surge.present",
                LabelCn = "演一次岚潮（天色与横幅）",
                LabelEn = "Play the storm surge show",
                Judge = BenchJudge.Eyes,
                EyesCn = "天色转暗、水墨横幅出来又收起，不改场景光",
                EyesEn = "The sky darkens, the ink banner comes and goes, scene lighting unchanged",
                Start = run =>
                {
                    BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                    if (module == null || module.Surge == null) return "百兽志模块没开";
                    module.Surge.DevPresentNow();
                    return null;
                },
            });
            page.Cases.Add(WeatherCase(bench, Weather.Sunny, "晴", "Sunny"));
            page.Cases.Add(WeatherCase(bench, Weather.Rainy, "雨", "Rainy"));
            page.Cases.Add(WeatherCase(bench, Weather.Stormy_I, "暴风 I", "Storm I"));
            page.Cases.Add(WeatherCase(bench, Weather.Stormy_II, "暴风 II", "Storm II"));
            page.Cases.Add(new BenchCase
            {
                Id = "boss.map",
                LabelCn = "刷本图的地图 Boss（30 米）",
                LabelEn = "Spawn this map's boss (30 m)",
                Judge = BenchJudge.Eyes,
                EyesCn = "Boss 出现、名字与血条对、图钉在",
                EyesEn = "The boss appears with the right name, health bar and pin",
                Start = run =>
                {
                    BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                    if (module == null || module.Encounters == null) return "百兽志模块没开";
                    string error;
                    return module.Encounters.DevSpawnNear(30f, true, out error) ? null : "没刷出来：" + error;
                },
            });
            return page;
        }

        private static BenchCase GodCase(BestiaryTestBench bench, bool on)
        {
            return new BenchCase
            {
                Id = on ? "player.god_on" : "player.god_off",
                LabelCn = on ? "主角无敌：开" : "主角无敌：关",
                LabelEn = on ? "God mode on" : "God mode off",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 3f,
                Start = run =>
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (player == null || player.Health == null) return "没有主角";
                    Health health = player.Health;
                    bool was = health.Invincible;
                    bench.AddRestore(() => { if (health != null) health.SetInvincible(was); });
                    health.SetInvincible(on);
                    return null;
                },
                Probe = run =>
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (player == null || player.Health == null) return BenchProbe.Fail("没有主角");
                    return player.Health.Invincible == on ? BenchProbe.Pass(on ? "无敌开着" : "无敌关了") : BenchProbe.Pending("等状态生效");
                },
            };
        }

        private static bool phaseRestoreAdded;

        private static BenchCase GiveCase(string id, string cn, string en, Func<string> give)
        {
            return new BenchCase
            {
                Id = id,
                LabelCn = cn,
                LabelEn = en,
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 3f,
                Start = run =>
                {
                    run.State = give();
                    return BestiaryDebugControls.LastGiveMissing == 0 ? null : (string)run.State;
                },
                Probe = run => BenchProbe.Pass((string)run.State),
            };
        }

        private static BenchCase ClearCase()
        {
            return new BenchCase
            {
                Id = "raid.clear",
                LabelCn = "打倒场上全部百兽志怪（清场再测）",
                LabelEn = "Knock down every Bestiary enemy here",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 6f,
                Start = run =>
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (Raid() == null) return NotInRaid;
                    if (player == null) return "没有主角";
                    int downed = 0;
                    foreach (BestiaryMember m in UnityEngine.Object.FindObjectsOfType<BestiaryMember>())
                        if (m != null && m.Alive && !m.Down && m.Character != null && Kill(m, player)) downed++;
                    run.Base0 = downed;
                    return null;
                },
                Probe = run =>
                {
                    if (Raid() == null) return BenchProbe.Fail(NotInRaid);
                    int left = 0;
                    foreach (BestiaryMember m in UnityEngine.Object.FindObjectsOfType<BestiaryMember>())
                        if (m != null && m.Alive && !m.Down) left++;
                    return left == 0 ? BenchProbe.Pass("打倒 " + run.Base0 + " 只，场上没有了") : BenchProbe.Pending("还剩 " + left + " 只");
                },
            };
        }

        private static BenchCase RedMoonCase(BestiaryTestBench bench, bool on)
        {
            return new BenchCase
            {
                Id = on ? "event.red_moon_on" : "event.red_moon_off",
                LabelCn = on ? "赤月夜：开" : "赤月夜：关",
                LabelEn = on ? "Red moon on" : "Red moon off",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 5f,
                Start = run =>
                {
                    BestiaryRaid raid = Raid();
                    if (raid == null) return NotInRaid;
                    bool started;
                    string why = raid.DevSetOwnedRedMoon(bench, on, out started);
                    run.State = raid;
                    if (started)
                        bench.AddRestore(() => { bool ignored; raid.DevSetOwnedRedMoon(bench, false, out ignored); });
                    return why == null ? null : why == "red_moon_not_owned" ? "当前赤月夜归原出击，测试台不会结束它" : "没切过去：" + why;
                },
                Probe = run =>
                {
                    BestiaryRaid raid = Raid();
                    if (raid == null) return BenchProbe.Fail(NotInRaid);
                    if (!ReferenceEquals(raid, run.State)) return BenchProbe.Fail("出击已切换");
                    return raid.DevRedMoonActive == on ? BenchProbe.Pass(on ? "赤月夜开着" : "赤月夜关了") : BenchProbe.Pending("等它切过去");
                },
            };
        }

        /// <summary>只能当场发起、结果要人看的世界事件：发起成功后停下等人判。</summary>
        private static BenchCase EventCase(string id, string cn, string en, Func<BestiaryRaid, string> start, string eyesCn, string eyesEn)
        {
            return new BenchCase
            {
                Id = id,
                LabelCn = cn,
                LabelEn = en,
                Judge = BenchJudge.Eyes,
                EyesCn = eyesCn,
                EyesEn = eyesEn,
                Start = run =>
                {
                    BestiaryRaid raid = Raid();
                    if (raid == null) return NotInRaid;
                    string why = start(raid);
                    return why == null ? null : "没发起：" + why;
                },
            };
        }

        private static BenchCase PhaseCase(BestiaryTestBench bench, int phase)
        {
            return new BenchCase
            {
                Id = phase >= 1 ? "surge.phase_after" : "surge.phase_clear",
                LabelCn = phase >= 1 ? "岚潮：按翻转后算（只改内存，下一趟出击起全部生效）" : "岚潮：撤销阶段覆盖",
                LabelEn = phase >= 1 ? "Surge: treat as after the flip (memory only)" : "Surge: clear the phase override",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 3f,
                Start = run =>
                {
                    if (!phaseRestoreAdded)
                    {
                        phaseRestoreAdded = true;
                        int was = StormSurgeState.DevPhase;
                        bench.AddRestore(() => { phaseRestoreAdded = false; StormSurgeState.DevForcePhase(was); });
                    }
                    StormSurgeState.DevForcePhase(phase);
                    return null;
                },
                Probe = run => StormSurgeState.DevPhase == (phase >= 1 ? 1 : -1)
                    ? BenchProbe.Pass(phase >= 1 ? "按翻转后算" : "覆盖已撤销，按存档算（现在" + (StormSurgeState.AfterFlip ? "翻转后" : "翻转前") + "）")
                    : BenchProbe.Pending("等它切过去"),
            };
        }

        private static BenchCase WeatherCase(BestiaryTestBench bench, Weather weather, string cn, string en)
        {
            return new BenchCase
            {
                Id = "weather." + weather,
                LabelCn = "天气：" + cn,
                LabelEn = "Weather: " + en,
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 6f,
                Start = run =>
                {
                    WeatherManager manager = WeatherManager.Instance;
                    LevelManager level = LevelManager.Instance;
                    if (manager == null || level == null || level.IsBaseLevel) return "不在出击图里（基地没有天气）";
                    bool force = manager.ForceWeather;
                    Weather value = manager.ForceWeatherValue;
                    bench.AddRestore(() =>
                    {
                        if (manager == null) return;
                        manager.ForceWeather = force;
                        manager.ForceWeatherValue = value;
                    });
                    WeatherManager.SetForceWeather(true, weather);
                    return null;
                },
                Probe = run =>
                {
                    TimeOfDayController time = TimeOfDayController.Instance;
                    if (time == null) return BenchProbe.Fail("没有官方时间控制器");
                    return (int)time.CurrentWeather == (int)weather ? BenchProbe.Pass("现在是" + cn) : BenchProbe.Pending("现在是 " + time.CurrentWeather);
                },
            };
        }

        // ---------------- 小动物 ----------------

        private static BenchPage Critters()
        {
            var page = new BenchPage
            {
                TitleCn = "小动物",
                TitleEn = "Critters",
                InfoCn = "每种在身边放 " + CritterBatch + " 只（不占本趟名额，任何出击图都能放）。",
                InfoEn = "Puts " + CritterBatch + " of a kind around you (outside this raid's quota, any raid map).",
            };
            foreach (BestiaryCritter critter in BestiaryData.Catalog.Critters)
            {
                BestiaryCritter c = critter;
                page.Cases.Add(CritterCase("critter." + c.Id, "放 " + CritterBatch + " 只 " + c.NameCN, "Put " + CritterBatch + " " + c.NameEN, c.Id, false));
            }
            page.Cases.Add(CritterCase("critter.golden", "放一只金色的（随机种类）", "Put a golden one (random kind)", null, true));
            return page;
        }

        private static BenchCase CritterCase(string id, string cn, string en, string kindId, bool golden)
        {
            return new BenchCase
            {
                Id = id,
                LabelCn = cn,
                LabelEn = en,
                Judge = golden ? BenchJudge.Eyes : BenchJudge.Auto,
                TimeoutSeconds = 3f,
                EyesCn = "身边有一只金色的小动物，靠近会跑，打倒有金色掉落",
                EyesEn = "A golden critter nearby: runs when approached, drops gold when knocked down",
                Start = run =>
                {
                    BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                    if (module == null || module.Critters == null) return "百兽志模块没开";
                    int made = module.Critters.DevSpawnNear(golden ? 1 : CritterBatch, 4f, 10f, golden, kindId);
                    run.Base0 = made;
                    return made > 0 ? null : "一只也没放出来（不在出击里、附近没有地面，或场上小动物满了）";
                },
                Probe = run => BenchProbe.Pass("放出 " + run.Base0 + " 只"),
            };
        }

        // ---------------- 共用：要一只活的 ----------------

        private sealed class SpawnState
        {
            internal string LastResult, Waiting = "已发起，等它造出来";
            internal float LastAt;
        }

        private sealed class MemberRun
        {
            internal readonly SpawnState Spawn = new SpawnState();
            internal bool Requested, Acted;
            internal BestiaryMember Member;
            internal int Base, Index;
            internal float GuardBase;
            internal BestiaryAbilityKind Kind;
        }

        private delegate string MemberAct(BestiaryRaid raid, MemberRun r, CharacterMainControl player);
        private delegate BenchProbe MemberVerdict(BestiaryRaid raid, MemberRun r);

        /// <summary>要一只活的这一家：场上有就挑最近的，没有就刷一只（照挡上限）等它出来，然后做 act，再按 verdict 判。</summary>
        private static BenchCase WithMember(BestiaryFamily f, string suffix, string cn, string en, BenchJudge judge, float timeout,
            MemberAct act, MemberVerdict verdict, string eyesCn, string eyesEn)
        {
            return new BenchCase
            {
                Id = f.Id + "." + suffix,
                LabelCn = cn,
                LabelEn = en,
                Judge = judge,
                TimeoutSeconds = timeout,
                EyesCn = eyesCn,
                EyesEn = eyesEn,
                Start = run =>
                {
                    BestiaryRaid raid;
                    int index;
                    string why = Locate(f, out raid, out index);
                    if (why != null) return why;
                    run.State = new MemberRun { Index = index };
                    return null;
                },
                Probe = run =>
                {
                    BestiaryRaid raid;
                    int index;
                    string why = Locate(f, out raid, out index);
                    if (why != null) return BenchProbe.Fail(why);
                    var r = (MemberRun)run.State;
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (player == null) return BenchProbe.Fail("没有主角");
                    if (!r.Acted)
                    {
                        BestiaryMember m = Nearest(f.Id);
                        if (m == null)
                        {
                            string spawn = r.Requested ? RetrySpawn(raid, f, r.Spawn) : TrySpawn(raid, f, r.Spawn);
                            r.Requested = true;
                            return spawn != null ? BenchProbe.Fail(spawn) : BenchProbe.Pending("场上没有这一家：" + r.Spawn.Waiting);
                        }
                        r.Member = m;
                        string failed;
                        try { failed = act(raid, r, player); }
                        catch (Exception e) { failed = "抛错：" + e.GetType().Name + " " + e.Message; }
                        if (failed != null) return BenchProbe.Fail(failed);
                        r.Acted = true;
                    }
                    return verdict(raid, r);
                },
            };
        }

        private static string TrySpawn(BestiaryRaid raid, BestiaryFamily f, SpawnState s)
        {
            string why = raid.DevSpawnFamily(f.Id, SpawnMeters);
            s.LastAt = Time.time;
            s.LastResult = why;
            if (why == null) { s.Waiting = "已发起，等它造出来"; return null; }
            if (why == "blocked_InFlight") { s.Waiting = "上一只还在造，等一下再刷"; return null; }
            return "刷不出来：" + why;
        }

        private static string RetrySpawn(BestiaryRaid raid, BestiaryFamily f, SpawnState s)
        {
            if (s.LastResult == "blocked_InFlight" && Time.time - s.LastAt >= SpawnRetrySeconds) return TrySpawn(raid, f, s);
            return null;
        }

        private static string Locate(BestiaryFamily f, out BestiaryRaid raid, out int index)
        {
            raid = Raid();
            index = -1;
            if (raid == null) return NotInRaid;
            IList<BestiaryFamily> families = raid.DevFamilies;
            for (int i = 0; i < families.Count; i++)
                if (string.Equals(families[i].Id, f.Id, StringComparison.Ordinal)) { index = i; return null; }
            return "这一趟出击的家族表里没有它（不在本图，或底模没找到）";
        }

        private static int Born(BestiaryRaid raid, int index)
        {
            int alive, dead;
            raid.DevCountFamily(index, out alive, out dead);
            return alive + dead;
        }

        private static BestiaryMember Nearest(string familyId)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryMember best = null;
            float bestD = float.MaxValue;
            foreach (BestiaryMember m in UnityEngine.Object.FindObjectsOfType<BestiaryMember>())
            {
                if (m == null || !m.Alive || m.Down || m.Character == null || !string.Equals(m.FamilyId, familyId, StringComparison.Ordinal)) continue;
                float d = player != null ? (m.Character.transform.position - player.transform.position).sqrMagnitude : 0f;
                if (d < bestD) { bestD = d; best = m; }
            }
            return best;
        }

        /// <summary>这一家活着的，按离主角由近到远。</summary>
        private static List<BestiaryMember> Members(string familyId)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            var list = new List<BestiaryMember>();
            foreach (BestiaryMember m in UnityEngine.Object.FindObjectsOfType<BestiaryMember>())
                if (m != null && m.Alive && !m.Down && m.Character != null && string.Equals(m.FamilyId, familyId, StringComparison.Ordinal)) list.Add(m);
            if (player != null)
            {
                Vector3 at = player.transform.position;
                list.Sort((a, b) => (a.Character.transform.position - at).sqrMagnitude.CompareTo((b.Character.transform.position - at).sqrMagnitude));
            }
            return list;
        }

        private static float Distance(BestiaryMember m)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (m == null || m.Character == null || player == null) return float.MaxValue;
            return Vector3.Distance(m.Character.transform.position, player.transform.position);
        }

        /// <summary>拉到主角正前方 PullMeters 米（落在走得到的地面上；找不到就落在那一点）。</summary>
        private static string PullNear(BestiaryMember m, CharacterMainControl player)
        {
            if (m == null || m.Character == null) return "它没了";
            Vector3 at = player.transform.position, forward = player.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            Vector3 target = at + forward * PullMeters, landed;
            if (!SpawnPositionHelper.TryResolveReachableFrom(target, at, 1.5f, 0f, out landed)) landed = target;
            m.Character.SetPosition(landed);
            return null;
        }

        /// <summary>以主角为来源走官方 Health.Hurt 打倒：死亡事件、计数、掉落照常结算（同全自动的打倒）。</summary>
        private static bool Kill(BestiaryMember m, CharacterMainControl player)
        {
            CharacterMainControl c = m != null ? m.Character : null;
            if (c == null || c.Health == null) return false;
            try
            {
                DamageInfo damage = new DamageInfo(player);
                damage.damageValue = c.Health.MaxHealth * 20f;
                damage.damageType = DamageTypes.realDamage;
                damage.toDamageReceiver = c.mainDamageReceiver;
                damage.damagePoint = c.transform.position;
                c.Health.SetInvincible(false);
                c.Health.Hurt(damage);
                return c.Health.IsDead;
            }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "BENCH 打倒失败: " + e.Message);
                return false;
            }
        }

        private static string HeadshotKill(BestiaryMember m, CharacterMainControl player)
        {
            Health health = m.Character.Health;
            if (health == null || health.IsDead) return "它已经倒了";
            try
            {
                DamageInfo damage = new DamageInfo(player);
                damage.damageValue = health.CurrentHealth + health.MaxHealth;
                damage.damageType = DamageTypes.realDamage;
                damage.critRate = 1f;
                damage.toDamageReceiver = m.Character.mainDamageReceiver;
                damage.damagePoint = m.Character.transform.position + Vector3.up * 1.4f;
                health.Hurt(damage);
            }
            catch (Exception e) { return "打的时候抛错：" + e.GetType().Name; }
            return health.IsDead ? null : "没打倒";
        }

        private static string SmallHits(BestiaryMember m, CharacterMainControl player, int count)
        {
            Health health = m.Character.Health;
            for (int k = 0; k < count && health != null && !health.IsDead; k++)
            {
                try
                {
                    DamageInfo damage = new DamageInfo(player);
                    damage.damageValue = Mathf.Max(1f, health.MaxHealth * 0.02f);
                    damage.ignoreArmor = true;
                    damage.toDamageReceiver = m.Character.mainDamageReceiver;
                    damage.damagePoint = m.Character.transform.position + Vector3.up;
                    health.Hurt(damage);
                }
                catch (Exception e) { return "打的时候抛错：" + e.GetType().Name; }
            }
            return health == null ? "它没有生命组件" : null;
        }

        /// <summary>正面减伤：让它转过来对着主角，再从主角这边经伤害接收器打一下小伤（减伤只挂在接收器上）。</summary>
        private static string FrontHit(BestiaryMember m, CharacterMainControl player)
        {
            CharacterMainControl c = m.Character;
            if (c == null || c.mainDamageReceiver == null || c.Health == null) return "它没有伤害接收器";
            Vector3 toPlayer = player.transform.position - c.transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 1e-4f && c.characterModel != null) c.characterModel.transform.rotation = Quaternion.LookRotation(toPlayer.normalized);
            try
            {
                DamageInfo damage = new DamageInfo(player);
                damage.damageValue = Mathf.Max(1f, c.Health.MaxHealth * 0.05f);
                damage.ignoreArmor = true;
                damage.toDamageReceiver = c.mainDamageReceiver;
                damage.damagePoint = c.transform.position + Vector3.up;
                c.mainDamageReceiver.Hurt(damage);
            }
            catch (Exception e) { return "打的时候抛错：" + e.GetType().Name; }
            return null;
        }

        /// <summary>
        /// 治疗要身边有受伤的同伴：挑离它最近的同阵营百兽志怪（哪一家都行），拉到它身边 2 米，经官方 Health.SetHealth 压到七成
        /// （不走挨打，不惊动被治的那只的挨打招式）。
        /// </summary>
        private static string WoundAlly(BestiaryMember healer)
        {
            Vector3 at = healer.Character.transform.position;
            BestiaryMember ally = null;
            float best = float.MaxValue;
            foreach (BestiaryMember o in UnityEngine.Object.FindObjectsOfType<BestiaryMember>())
            {
                if (o == null || ReferenceEquals(o, healer) || !o.Alive || o.Down || o.Character == null || o.Team != healer.Team) continue;
                float d = (o.Character.transform.position - at).sqrMagnitude;
                if (d < best) { best = d; ally = o; }
            }
            if (ally == null) return "身边没有同伴可治：先在群系页再刷一只（同阵营哪一家都行）";
            Health h = ally.Character.Health;
            if (h == null) return "同伴没有生命组件";
            Vector3 target = at + Vector3.right * 2f, landed;
            if (!SpawnPositionHelper.TryResolveReachableFrom(target, at, 1.5f, 0f, out landed)) landed = target;
            ally.Character.SetPosition(landed);
            h.SetHealth(Mathf.Max(1f, h.MaxHealth * 0.7f));
            return null;
        }

        /// <summary>骨折挂的是官方 BoneCrackBuff（真实状态）：核到生效后当场摘掉，主角不带着骨折继续测。</summary>
        private static void ClearBoneCrack()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            Duckov.Buffs.Buff crack = Duckov.Utilities.GameplayDataSettings.Buffs.BoneCrackBuff;
            if (player != null && crack != null && player.HasBuff(crack.ID)) player.RemoveBuff(crack.ID, false);
        }

        // ---------------- 数据 ----------------

        private const string NotInRaid = "不在百兽志开着的出击里";

        private static BestiaryRaid Raid()
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module != null ? module.Raid : null;
        }

        private static string HereBiome()
        {
            BestiaryRaid raid = Raid();
            return raid != null ? raid.Biome.Id : null;
        }

        private static bool Spawnable(string biomeId)
        {
            BestiaryRaid raid = Raid();
            return raid != null && (biomeId == SharedBiome || string.Equals(raid.Biome.Id, biomeId, StringComparison.Ordinal));
        }

        private static List<BestiaryBiome> Biomes()
        {
            var list = new List<BestiaryBiome>(BestiaryData.Catalog.Biomes);
            list.Sort((a, b) => a.Order.CompareTo(b.Order));
            return list;
        }

        private static List<BestiaryFamily> FamiliesOf(string biomeId)
        {
            var list = new List<BestiaryFamily>();
            BestiaryData.Catalog.FamiliesOf(biomeId, list);
            return list;
        }

        private static BenchLink Link(string cn, string en, Func<BenchPage> open)
        {
            return new BenchLink { LabelCn = cn, LabelEn = en, Open = open };
        }

        private static string SlotCn(BestiarySlot slot)
        {
            switch (slot)
            {
                case BestiarySlot.Common: return "普通";
                case BestiarySlot.Night: return "夜行";
                case BestiarySlot.Weather: return "天气";
                case BestiarySlot.Rare: return "稀有";
                case BestiarySlot.Elite: return "精英";
                case BestiarySlot.Lair: return "巢穴主";
                case BestiarySlot.Event: return "事件";
                case BestiarySlot.Mimic: return "拟态";
            }
            return slot.ToString();
        }

        private static string SlotEn(BestiarySlot slot)
        {
            return slot.ToString();
        }

        private static string KindCn(BestiaryAbilityKind kind)
        {
            switch (kind)
            {
                case BestiaryAbilityKind.OnHit: return "命中附带";
                case BestiaryAbilityKind.Strike: return "落招";
                case BestiaryAbilityKind.Lob: return "抛物";
                case BestiaryAbilityKind.Field: return "区域";
                case BestiaryAbilityKind.Aura: return "光环";
                case BestiaryAbilityKind.Rush: return "扑击";
                case BestiaryAbilityKind.Frenzy: return "狂暴";
                case BestiaryAbilityKind.Guard: return "正面减伤";
                case BestiaryAbilityKind.Shield: return "护盾";
                case BestiaryAbilityKind.Command: return "号令";
                case BestiaryAbilityKind.Flare: return "照明弹";
                case BestiaryAbilityKind.Ambush: return "伏击";
                case BestiaryAbilityKind.Blink: return "闪现";
                case BestiaryAbilityKind.Alarm: return "警报";
                case BestiaryAbilityKind.Spill: return "撒粮";
            }
            return kind.ToString();
        }

        private static string TriggerCn(BestiaryAbilityTrigger trigger)
        {
            switch (trigger)
            {
                case BestiaryAbilityTrigger.Passive: return "一直生效";
                case BestiaryAbilityTrigger.Near: return "盯上且在射程里";
                case BestiaryAbilityTrigger.Spotted: return "看见目标";
                case BestiaryAbilityTrigger.FirstHurt: return "第一次挨打";
                case BestiaryAbilityTrigger.Hurt: return "每次挨打";
                case BestiaryAbilityTrigger.Death: return "倒下时";
                case BestiaryAbilityTrigger.Night: return "入夜";
                case BestiaryAbilityTrigger.Crowd: return "成群";
            }
            return trigger.ToString();
        }
    }
}
#endif
