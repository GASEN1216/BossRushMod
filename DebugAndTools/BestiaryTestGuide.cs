#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestGuide.cs - F3 百兽志验收引导：右上一条提示，逐项告诉 owner 做什么、预期什么，实时判定并记下结果（只在 Dev 构建）
// ============================================================================
// 2026-11-30 owner：「F3 的百兽志区就一个按钮，点了后右上角屏幕提示现在要做什么，预期出现什么，并且实时显示记录成功 / 失败，
// 然后支持手动下一个测试」。同日刷怪改成泰拉瑞亚式环带刷怪，剧本换成 11 项，对应 GameplayCoverage.json 的 M_BESTIARY_01–06；
// 同日铺开到六张官方图，再加 07a–07h（零号区的夜行 / 天气 / 稀有 / 精英槽位与带队、溃散、拾尸、捕猎、呼救，M_BESTIARY_07）
// 与 08（别的官方图，owner 看名字与模样，M_BESTIARY_08）；同日给每个家族加了专属招式，再加 07i（零号区见到三种招式），共 21 项。
//
// - 每 0.5 秒取一次观测（Observe，只读百兽志出击状态、官方关卡与语言），交给纯判据 BestiaryGuideJudges.Judge；
//   怎么落到记录上（防抖、失败盖通过、手动优先）也是纯函数 Settle / AutoMark，执行回归 BestiaryRules 覆盖。
// - 要亲眼看的项判成「等你确认」，owner 按 = 记通过、- 记不通过；任何一项都能手动改记。
// - 不自动翻页：] 下一项、[ 上一项、\ 结束。热键都在主键区：owner 的键盘没有小键盘和 PgUp / PgDn（2026-11-30），
//   官方默认键盘绑定与 Mod 其它热键都不占这五个键。热键门控与录制模式共用 DevStepOverlay。
// - 开着时把下一趟起的掉落预算临时设成 2（只改内存，04 项要看到第 3 只起不掉箱），结束时还原；不刷怪、不改阵营、不读写存档。
// - 每换一项按 BestiaryGuideJudges.ScenarioFor 设 BestiaryRuntimeModule.DevScenario（夜里 / 雨雪天户外 / 稀有必在 / 精英先刷，
//   立即生效，只改百兽志自己挑家族时看的时段、天气与槽位，不碰官方时间与天气），结束时还原成开引导前的值。
// - 每次记录写一行 Player.log（[Bestiary] GUIDE <用例> PASS|FAIL auto|manual 理由），结束时写汇总与本趟状态（F3_STATUS）。
// - 「百兽志全自动验收」（F3GameplayValidationAutotestBestiary.cs）也开这同一个引导：经 AutoJump 跳项、AutoVerdict 读结论，
//   判定照旧在这里，全自动只替 owner 走路、开枪、切图。
// - 提示条跟随官方 HUD 显隐与暂停（常驻 HUD 守卫登记）；录制模式开着时让位：不显示、不吃热键。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using Duckov.Scenes;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryTestGuide : MonoBehaviour
    {
        private const float PollSeconds = 0.5f;
        private const float PanelWidth = 340f;
        private const float PanelTop = 150f;
        private const string GroundZeroBiome = BestiaryGuideJudges.GroundZeroBiome;

        private sealed class StepInfo
        {
            internal BestiaryGuideStep Step;
            internal string Id, TitleCn, TitleEn, DoCn, DoEn, ExpectCn, ExpectEn;
        }

        private static readonly StepInfo[] Steps =
        {
            S(BestiaryGuideStep.FirstSpawn, "01a", "刷出第一只", "First spawn",
                "从基地正常出击零号区（不经 BossRush 地图选择），按 M 找兽窝图钉走过去；一直不出时看「这一秒」那行写的原因",
                "Start a normal Ground Zero raid from the base (not through the BossRush map selection), press M and head for a beast den pin; if nothing comes out read the reason on the This second line",
                "地图上有 3 处兽窝图钉；走到离窝 60 m 内，窝里的家族怪一只只出来，出生时离你 25 m 以上；一处窝都没有判不通过；Player.log 有 RAID_OPEN biome=GroundZero 与 HABITATS",
                "The map shows 3 beast den pins; within 60 m of one, its family enemies come out one by one, at least 25 m from you; no den at all is a fail; Player.log shows RAID_OPEN biome=GroundZero and HABITATS"),
            S(BestiaryGuideStep.FamiliesMet, "01b", "三个家族都遇到", "Meet all three families",
                "四处走走", "Walk around",
                "拾荒雏鸭、草狼崽、弹弓顽童都刷出来，都与玩家敌对", "Scavenger Ducklings, Grass Wolf Pups and Slingshot Brats all spawn, all hostile"),
            S(BestiaryGuideStep.LooksRight, "01c", "模样与血条名字", "Looks and health bar names",
                "走近看各家族怪的模样和血条", "Get close and look at each family and its health bar",
                "雏鸭体型偏小，狼崽比普通狼小一圈，顽童戴护目镜；血条是家族名，不是 *BossRush_Bestiary_…*；没有鸭形家族名配狼模型",
                "Ducklings are small, pups a size below normal wolves, brats wear goggles; health bars show family names, not *BossRush_Bestiary_…*; no duck family name on a wolf model"),
            S(BestiaryGuideStep.KillOne, "01d", "打倒一只", "Take one down",
                "打倒任意一只家族怪", "Take down any family enemy",
                "能正常打死；本趟最先倒下的 2 只家族怪留下尸体箱（没有箱子就按 - 键改记不通过）",
                "It dies normally; the first 2 family enemies to die this raid leave a loot box (no box: press - to mark fail)"),
            S(BestiaryGuideStep.EnglishNames, "01e", "英文名字", "English names",
                "到设置里把语言切成英文，再看一眼血条；看完可以切回中文", "Switch the language to English in Settings and look at a health bar; switch back afterwards",
                "家族名都换成英文", "Family names turn into English"),
            S(BestiaryGuideStep.PerfCap, "02", "性能上限", "Performance cap",
                "正常打一会儿，留意提示条的读数", "Play on for a while and watch the readings on the strip",
                "醒着的官方加百兽志不超过原版本趟最挤的地方同时醒着的数；走进原版营地时百兽志先退；兽窝以外（事件、手下）的百兽志同时最多 6 只",
                "Awake official plus Bestiary never exceed what vanilla keeps awake at its most crowded spot this raid; the Bestiary steps back in vanilla camps; at most 6 Bestiary enemies from outside the dens (events, followers) at once"),
            S(BestiaryGuideStep.Recall, "03", "跑远了收回", "Recalled when far away",
                "别打家族怪，跑到离它们 80 m 外，等 10 秒", "Leave the family enemies alone, run 80 m away from them and wait 10 s",
                "没交过手的家族怪悄悄消失（读数「收回」加一），不掉东西；交过手的留着",
                "Unfought family enemies quietly vanish (the recalled reading goes up) and drop nothing; fought ones stay"),
            S(BestiaryGuideStep.LootBudget, "04", "掉落预算", "Loot budget",
                "继续打，观察本趟第 3 只倒下的家族怪", "Keep fighting and watch the third family enemy to die this raid",
                "引导开着时预算是 2：第 3 次有效死亡起，材料落地且没有尸体箱（有就按 - 键改记不通过）",
                "With the guide on the budget is 2: from the third eligible death, materials land on the ground and there is no loot box (one does: press - to mark fail)"),
            S(BestiaryGuideStep.ArenaSkips, "05a", "竞技场里不刷", "No spawns in the arena",
                "回基地，用 BossRush 地图选择进零号区竞技场，开打后等几秒", "Go back and enter the Ground Zero arena through the BossRush map selection, wait a few seconds after it starts",
                "竞技场里只有 BossRush 自己的敌人，一只家族怪都不刷，Boss 池里没有家族名字的 Boss",
                "Only BossRush's own enemies in the arena, no family enemy at all; no Boss carries a family name"),
            S(BestiaryGuideStep.ResumesAfterArena, "05b", "回到正常出击又开始刷", "Spawning resumes after the arena",
                "打完回基地，再正常出击零号区", "Finish, go back, then start a normal Ground Zero raid",
                "百兽志重新开始刷", "The Bestiary starts spawning again"),
            S(BestiaryGuideStep.OfficialKept, "06", "原版角色与商店", "Official characters and shop",
                "在零号区寻找原版拾荒者、蘑菇、狼和神秘商人，打开商店查看库存",
                "Find the official scavenger, mushroom, wolf and mystery merchant in Ground Zero, then open the shop",
                "四类均有实物，商人保持友善，商店可打开且有可售商品",
                "All four appear, the merchant stays friendly, and the shop opens with available goods"),
            S(BestiaryGuideStep.NightFamily, "07a", "夜行家族", "Night family",
                "在零号区四处走走。这一项让百兽志当成夜里挑家族（游戏里的时间不变）",
                "Walk around Ground Zero. For this step the Bestiary picks families as if it were night (the game clock stays as it is)",
                "刷出提灯鸭（只在夜里出的家族），血条是它的名字",
                "Lantern Ducks (the night-only family) spawn, with their name on the health bar"),
            S(BestiaryGuideStep.WeatherFamily, "07b", "天气家族", "Weather family",
                "到户外走走。这一项让百兽志当成雨雪天、你在户外来挑家族（游戏里的天气不变）",
                "Walk around outdoors. For this step the Bestiary picks families as if it were rain or snow and you were outdoors (the game weather stays as it is)",
                "刷出泥塘鸭（只在雨雪天户外出的家族）",
                "Puddle Ducks (the rain-and-snow family, outdoors only) spawn"),
            S(BestiaryGuideStep.RareRunsAway, "07c", "稀有家族见人就逃", "Rare family runs away",
                "四处走走，金羽鸭出现后朝它走近。这一项让稀有家族必在、先刷它",
                "Walk around; once the Golden-Feather Duck shows up, walk toward it. For this step the rare family is always present and spawns first",
                "一趟最多一只金羽鸭；你走近时它转身跑开",
                "At most one Golden-Feather Duck per raid; it turns and runs when you close in"),
            S(BestiaryGuideStep.EliteLeadsPack, "07d", "精英带队", "Elite with a pack",
                "四处走走，等雏鸭领班出现。这一项让百兽志先刷精英",
                "Walk around until a Duckling Foreman shows up. For this step the Bestiary spawns elites first",
                "雏鸭领班带着 2–3 只拾荒雏鸭一起出现，手下跟着领班走",
                "A Duckling Foreman arrives with 2–3 Scavenger Ducklings, and they follow the Foreman around"),
            S(BestiaryGuideStep.PackRouts, "07e", "领队倒下手下溃散", "Pack breaks when the leader falls",
                "先打倒雏鸭领班，他的手下留着别打",
                "Take down the Duckling Foreman first and leave his followers alone",
                "领班倒下后，手下四散逃开",
                "Once the Foreman falls, his followers scatter"),
            S(BestiaryGuideStep.Scavenging, "07f", "拾尸", "Scavenging",
                "打倒一只敌人，在尸体旁边等一会儿",
                "Take down an enemy and wait near the body for a while",
                "拾荒雏鸭凑到新尸体那里翻一翻",
                "Scavenger Ducklings come over and pick at the fresh body"),
            S(BestiaryGuideStep.Hunting, "07g", "捕猎", "Hunting",
                "四处走走，等草狼崽和拾荒雏鸭（或金羽鸭）同时在附近",
                "Walk around until Grass Wolf Pups and Scavenger Ducklings (or the Golden-Feather Duck) are near each other",
                "草狼崽去追拾荒雏鸭或金羽鸭",
                "Grass Wolf Pups go after the Scavenger Ducklings or the Golden-Feather Duck"),
            S(BestiaryGuideStep.CallsForHelp, "07h", "呼救", "Calling for help",
                "等提灯鸭出现，打它一下，别一下打死。这一项让百兽志当成夜里挑家族",
                "Wait for a Lantern Duck and hit it once without killing it. For this step the Bestiary picks families as if it were night",
                "挨打的提灯鸭喊附近的同伴，同伴朝你围过来",
                "The Lantern Duck calls nearby allies, and they close in on you"),
            S(BestiaryGuideStep.FamilyAbilities, "07i", "家族招式", "Family moves",
                "四处走走，和草狼崽、弹弓顽童、扎堆的拾荒雏鸭各交一次手",
                "Walk around and fight Grass Wolf Pups, Slingshot Brats and a bunch of Scavenger Ducklings",
                "草狼崽先压低身子再猛扑过来；被弹弓打中后一阵走不快；三只以上的雏鸭凑在一起时跑得更快、打得更疼",
                "A Grass Wolf Pup crouches, then lunges; a slingshot hit slows you for a moment; three or more ducklings together move faster and hit harder"),
            S(BestiaryGuideStep.OtherBiomes, "08", "别的官方图", "Other official maps",
                "回基地，正常出击零号区以外的官方图（仓库区、农场镇、J-Lab、37 号实验区、风暴区任选一张），走近看几只家族怪的血条和模样，再按 = / - 键",
                "Go back and start a normal raid on an official map other than Ground Zero (Warehouse, Farm Town, J-Lab, Test Area 37 or Storm Zone), get close to a few family enemies and look at their health bars and looks, then press = / -",
                "刷的是这张图自己的家族，血条是家族名；不合格：血条显示 *BossRush_Bestiary_…*、出现零号区的家族名、鸭形家族名配狼模型",
                "The families are this map's own, with family names on the health bars; fail if a bar shows *BossRush_Bestiary_…*, a Ground Zero family name shows up, or a duck family name sits on a wolf model"),
            S(BestiaryGuideStep.MapPins, "21", "地图图钉", "Map pins",
                "等精英领队或稀有家族刷出，按 M 看它的图钉，跟着它走几步再看，打倒它后再看一次，然后按 = / - 键",
                "Wait for an elite leader or a rare family to show up, press M to see its pin, follow it a few steps and look again, defeat it and look once more, then press = / -",
                "领队暖灰、稀有鎏金，写家族名并跟着走；手下不挂；倒下立刻消失。不合格：没有图钉、停在原地、手下也挂、倒下后还在",
                "Leaders show a warm grey pin, rare families a gold one, labelled with the family name and following it; followers have none; the pin vanishes on death. Fail if there is no pin, it stays put, a follower has one, or it remains after death"),
            S(BestiaryGuideStep.Lairs, "22", "巢穴与巢穴主", "Lairs and lair bosses",
                "正常出击风暴区，按 M 看巢穴图钉；走到巢穴 25–75 m 处等巢穴主出现，打它、跑出巢穴看它回巢，再打倒它，最后再看地图，然后按 = / - 键",
                "Start a normal raid on Storm Zone and press M to see the lair pin; stop 25–75 m from the lair until its boss appears, hit it, run out of the lair to see it go home, defeat it, look at the map again, then press = / -",
                "开图就有朱砂巢穴图钉；巢穴主是非鸭形身体、按自己的方式动，挨打闪白抖一下，不追出巢穴；倒下有重击反馈、身体散架、手下四散、图钉变淡。不合格：没有图钉、鸭子外形或看不见、追出很远、图钉不变",
                "A cinnabar lair pin is on the map from the start; the boss has a non-duck body with its own motion, flashes and shakes when hit, and stays in its lair; its death lands with a heavy hit, the body falls apart, the pack scatters and the pin fades. Fail if there is no pin, it looks like a duck or is invisible, it chases far out, or the pin does not change"),
            S(BestiaryGuideStep.OfficialTradeAndQuest, "90", "成交与任务回读", "Trade and quest persistence",
                "在专用测试档接零号区拾荒者击杀任务，记下进度；在神秘商店买一件商品，杀一名原版任务目标，回基地核对",
                "On the dedicated slot, note an active Ground Zero scavenger quest's progress, buy an item from the mystery shop, kill an official quest target and return to base",
                "实收商品、扣款和任务增量均正确，回基地仍保留；按 = 或 - 记录",
                "Verify delivery, debit and quest progress at the base, then press = or -"),
        };

        private static readonly string PassHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.SuccessText);
        private static readonly string FailHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.DangerText);
        private static readonly string WaitHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.WarningText);
        private static readonly string DimHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.TextSecondary);

        private ModBehaviour host;
        private GameObject overlayRoot;
        private Canvas canvas;
        private TextMeshProUGUI overlayText;
        private readonly BestiaryGuideMark[] marks = new BestiaryGuideMark[Steps.Length];
        private readonly bool[] manual = new bool[Steps.Length];
        private readonly List<BestiaryFamily> nameFamilies = new List<BestiaryFamily>();
        private readonly HashSet<string> otherBiomes = new HashSet<string>(StringComparer.Ordinal);
        private readonly StringBuilder sb = new StringBuilder(1024);
        private int index;
        private int previousLootBudget;
        private BestiaryDevScenario previousScenario;
        private BestiaryGuideSnapshot observed;
        private float pollTimer;
        private BestiaryGuideVerdict live;
        private BestiaryGuideState pendingState;
        private int pendingPolls;
        private int arenaLevel;
        internal readonly BestiaryRecallTrial RecallTrial = new BestiaryRecallTrial();
        internal bool AutotestOwnsGuide;
        private int hideThroughCaptureFrame = -1;

        internal void HideForAutotestCapture()
        {
            if (!AutotestOwnsGuide || canvas == null) return;
            hideThroughCaptureFrame = Time.frameCount + 1;
            canvas.enabled = false;
        }

        private string autoStepId, autoStepTitle, damageReading;
        internal void SetAutoStep(string id, string title)
        {
            autoStepId = id;
            autoStepTitle = title;
            damageReadingUntil = 0f;
            Refresh(null);
        }
        private float damageReadingUntil;
        internal void ShowDamage(string family, float before, float after)
        {
            damageReading = family + "   HP " + before.ToString("0.#") + " → " + after.ToString("0.#");
            damageReadingUntil = Time.realtimeSinceStartup + 2f;
            Refresh(null);
        }
        private int lastLevelId;
        private float levelSince;

        private static StepInfo S(BestiaryGuideStep step, string id, string titleCn, string titleEn, string doCn, string doEn,
            string expectCn, string expectEn)
        {
            return new StepInfo { Step = step, Id = id, TitleCn = titleCn, TitleEn = titleEn, DoCn = doCn, DoEn = doEn,
                ExpectCn = expectCn, ExpectEn = expectEn };
        }

        // ---------------- 开关 ----------------

        internal static BestiaryTestGuide Find(ModBehaviour owner)
        {
            return owner != null ? owner.GetComponent<BestiaryTestGuide>() : null;
        }

        internal static BestiaryTestGuide Begin(ModBehaviour owner)
        {
            if (owner == null) return null;
            BestiaryTestGuide guide = Find(owner);
            if (guide != null) return guide;
            // 两条提示条在同一位置：开引导先停掉录制模式。
            PromoRecordingDirector.End(owner);
            guide = owner.gameObject.AddComponent<BestiaryTestGuide>();
            guide.host = owner;
            guide.previousLootBudget = BestiaryRuntimeModule.DevLootBudget;
            BestiaryRuntimeModule.DevLootBudget = BestiaryGuideJudges.GuideLootBudget;
            guide.previousScenario = BestiaryRuntimeModule.DevScenario;
            try { BestiaryData.Catalog.FamiliesOf(GroundZeroBiome, guide.nameFamilies); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "GUIDE 读家族表失败: " + e.Message); }
            guide.overlayText = DevStepOverlay.Create("BossRush_BestiaryTestGuideOverlay", PanelWidth, PanelTop, out guide.overlayRoot, out guide.canvas);
            Debug.Log(BestiaryData.LogPrefix + "GUIDE_START steps=" + Steps.Length + " lootBudget=" + BestiaryGuideJudges.GuideLootBudget
                + " lootBudgetWas=" + guide.previousLootBudget + " scenarioWas=" + guide.previousScenario);
            guide.StartStep(0);
            return guide;
        }

        internal static string End(ModBehaviour owner)
        {
            BestiaryTestGuide guide = Find(owner);
            if (guide == null) return null;
            string summary = guide.SummaryText();
            Destroy(guide);
            return summary;
        }

        // ---------------- 百兽志全自动验收（F3GameplayValidationAutotestBestiary.cs）用：跳项与读结论 ----------------

        /// <summary>跳到编号为 <paramref name="id"/> 的那一项（与按 ] / [ 翻页同一条 StartStep：换引导场景、清掉上一项的判定）。没有这一项返回假。</summary>
        internal bool AutoJump(string id)
        {
            for (int i = 0; i < Steps.Length; i++)
            {
                if (!string.Equals(Steps[i].Id, id, StringComparison.Ordinal)) continue;
                StartStep(i);
                return true;
            }
            return false;
        }

        /// <summary>只读：当前这一项已记下的结果、这一刻的判定与中文理由、用例编号。</summary>
        internal BestiaryGuideState AutoVerdict(out BestiaryGuideMark mark, out string caseId, out string reason)
        {
            mark = marks[index];
            caseId = CaseId(index);
            reason = live.ReasonCn ?? string.Empty;
            return live.State;
        }

        // ---------------- 每帧 ----------------

        private void Update()
        {
            if (host == null || overlayRoot == null) { Destroy(this); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused() && PromoRecordingDirector.Find(host) == null
                && (!AutotestOwnsGuide || Time.frameCount > hideThroughCaptureFrame);
            canvas.enabled = visible;
            if (visible && !AutotestOwnsGuide) HandleKeys();
            pollTimer -= Time.unscaledDeltaTime;
            if (pollTimer > 0f) return;
            pollTimer = PollSeconds;
            Poll();
        }

        private void HandleKeys()
        {
            if (!DevStepOverlay.HotkeysAllowed()) return;
            if (DevStepOverlay.Pressed(KeyCode.RightBracket)) { if (index + 1 < Steps.Length) StartStep(index + 1); }
            else if (DevStepOverlay.Pressed(KeyCode.LeftBracket)) { if (index > 0) StartStep(index - 1); }
            else if (DevStepOverlay.Pressed(KeyCode.Equals)) MarkByHand(BestiaryGuideMark.Pass);
            else if (DevStepOverlay.Pressed(KeyCode.Minus)) MarkByHand(BestiaryGuideMark.Fail);
            else if (DevStepOverlay.Pressed(KeyCode.Backslash)) Destroy(this);
        }

        private void StartStep(int next)
        {
            index = next;
            RecallTrial.Reset();
            if (AutotestOwnsGuide || Steps[next].Step == BestiaryGuideStep.Recall)
            {
                marks[next] = BestiaryGuideMark.Untested;
                manual[next] = false;
            }
            // 新一项还没取过数：先清掉上一项的判定，免得同一帧里按 = / - 记成上一项的理由。
            live = new BestiaryGuideVerdict { State = BestiaryGuideState.Waiting, ReasonCn = string.Empty, ReasonEn = string.Empty };
            pendingState = BestiaryGuideState.Waiting;
            pendingPolls = 0;
            pollTimer = 0f;
            BestiaryRuntimeModule.DevScenario = BestiaryGuideJudges.ScenarioFor(Steps[next].Step);
            Debug.Log(BestiaryData.LogPrefix + "GUIDE_STEP " + CaseId(index) + " scenario=" + BestiaryRuntimeModule.DevScenario);
        }

        private void Poll()
        {
            BestiaryRaid raid;
            BestiaryGuideSnapshot snapshot = Observe(out raid);
            observed = snapshot;
            if (snapshot.ModeActive && snapshot.OnGroundZero && snapshot.LevelId != 0) arenaLevel = snapshot.LevelId;
            live = BestiaryGuideJudges.Judge(Steps[index].Step, snapshot, arenaLevel);
            if (BestiaryGuideJudges.Settle(ref pendingState, ref pendingPolls, live.State)) LatchAuto(live);
            Refresh(raid);
        }

        // ---------------- 取数（只读） ----------------

        private BestiaryGuideSnapshot Observe(out BestiaryRaid raid)
        {
            var s = new BestiaryGuideSnapshot();
            raid = null;
            LevelManager level = LevelManager.Instance;
            s.LevelId = level != null ? level.GetInstanceID() : 0;
            if (s.LevelId != lastLevelId)
            {
                lastLevelId = s.LevelId;
                levelSince = Time.time;
            }
            s.SecondsInLevel = Time.time - levelSince;
            if (level != null)
            {
                try
                {
                    BestiaryBiome biome = BestiaryData.Catalog.BiomeForScene(MultiSceneCore.MainSceneID);
                    s.OnGroundZero = biome != null && string.Equals(biome.Id, GroundZeroBiome, StringComparison.Ordinal);
                }
                catch (Exception) { s.OnGroundZero = false; }
                CharacterMainControl player;
                Scene scene;
                s.InNormalRaid = FieldAdventureSupport.TryGetRaid(host, out player, out scene);
                s.ModeActive = CollectiblesRuntimeModule.OtherModeActive(host) || BossRushMapSelectionHelper.HasPendingEntryFlow;
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                BestiaryRaid current = module != null ? module.Raid : null;
                if (current != null && current.Level == level)
                {
                    raid = current;
                    current.DevObserve(ref s);
                    if (Steps[index].Step == BestiaryGuideStep.Recall)
                        s.DistanceRecallConfirmed = RecallTrial.Confirmed(current, AutotestOwnsGuide);
                }
            }
            // 08：零号区以外刷出过百兽志的官方群系，按群系 id 去重累计（引导开着期间）。
            if (BestiaryGuideJudges.OtherBiomeSpawned(s)) otherBiomes.Add(s.BiomeId);
            s.OtherBiomesSeen = otherBiomes.Count;
            s.Chinese = L10n.IsChinese;
            foreach (BestiaryFamily family in nameFamilies)
            {
                s.NamesTotal++;
                if (string.Equals(LocalizationHelper.GetLocalizedText(family.NameKey), L10n.T(family.NameCN, family.NameEN), StringComparison.Ordinal))
                    s.NamesMatch++;
            }
            return s;
        }

        // ---------------- 记录 ----------------

        private void LatchAuto(BestiaryGuideVerdict verdict)
        {
            BestiaryGuideMark mark = BestiaryGuideJudges.AutoMark(marks[index], manual[index], verdict.State);
            if (mark == marks[index]) return;
            marks[index] = mark;
            Log(index, mark, false, L10n.T(verdict.ReasonCn, verdict.ReasonEn));
        }

        private void MarkByHand(BestiaryGuideMark mark)
        {
            marks[index] = mark;
            manual[index] = true;
            Log(index, mark, true, L10n.T(live.ReasonCn, live.ReasonEn));
            Refresh(null);
        }

        private static void Log(int step, BestiaryGuideMark mark, bool byHand, string reason)
        {
            Debug.Log(BestiaryData.LogPrefix + "GUIDE " + CaseId(step) + " " + (mark == BestiaryGuideMark.Pass ? "PASS" : "FAIL") + " "
                + (byHand ? "manual" : "auto") + " " + reason);
        }

        private static string CaseId(int step)
        {
            return "M_BESTIARY_" + Steps[step].Id;
        }

        // ---------------- 提示条 ----------------

        private void Refresh(BestiaryRaid raid)
        {
            if (overlayText == null) return;
            StepInfo step = Steps[index];
            sb.Length = 0;
            sb.Append("<b>").Append(L10n.T("百兽志验收 ", "Bestiary check ")).Append(index + 1).Append('/').Append(Steps.Length)
                .Append("　").Append(CaseId(index)).Append("</b>\n");
            if (AutotestOwnsGuide && !string.IsNullOrEmpty(autoStepId))
                sb.Append("<b>").Append(L10n.T("自动 ", "Auto ")).Append(L10n.T(autoStepTitle, autoStepId)).Append("</b>\n");
            else sb.Append("<b>").Append(L10n.T(step.TitleCn, step.TitleEn)).Append("</b>\n");
            if (AutotestOwnsGuide && Time.realtimeSinceStartup < damageReadingUntil)
                sb.Append(L10n.T("主角命中 ", "Player hit ")).Append(damageReading).Append('\n');
            else sb.Append(L10n.T("做：", "Do: ")).Append(L10n.T(step.DoCn, step.DoEn)).Append('\n');
            sb.Append(L10n.T("预期：", "Expect: ")).Append(L10n.T(step.ExpectCn, step.ExpectEn)).Append('\n');
            sb.Append(L10n.T("现在：", "Now: ")).Append("<color=").Append(StateHex(live.State)).Append('>').Append(StateLabel(live.State))
                .Append("</color> ").Append(L10n.T(live.ReasonCn, live.ReasonEn)).Append('\n');
            BestiaryGuideMark mark = marks[index];
            sb.Append(L10n.T("本项记录：", "Recorded: ")).Append("<color=").Append(MarkHex(mark)).Append('>').Append(MarkLabel(mark))
                .Append("</color>");
            if (mark != BestiaryGuideMark.Untested) sb.Append(manual[index] ? L10n.T("（手动）", " (by hand)") : L10n.T("（自动）", " (auto)"));
            sb.Append('\n');
            if (raid == null)
            {
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                BestiaryRaid current = module != null ? module.Raid : null;
                if (current != null && current.Level == LevelManager.Instance) raid = current;
            }
            if (raid != null) AppendReadings(raid);
            sb.Append(L10n.T("全部：", "All: "));
            for (int i = 0; i < Steps.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append("<color=").Append(MarkHex(marks[i])).Append('>');
                if (i == index) sb.Append('[');
                sb.Append(i + 1).Append(MarkGlyph(marks[i]));
                if (i == index) sb.Append(']');
                sb.Append("</color>");
            }
            sb.Append("\n<color=").Append(DimHex).Append('>')
                .Append(L10n.T("] 下一项　[ 上一项　= 记通过　- 记不通过　\\ 结束",
                    "] next  [ previous  = pass  - fail  \\ finish"))
                .Append("</color>");
            overlayText.text = sb.ToString();
        }

        private void AppendReadings(BestiaryRaid raid)
        {
            // 读数用最近一次 Poll 的快照（最多晚 0.5 秒），不另取一次数。
            BestiaryGuideSnapshot s = observed;
            sb.Append("<color=").Append(DimHex).Append('>');
            sb.Append(L10n.T("读数：百兽志 ", "Readings: Bestiary ")).Append(s.Alive).Append('/').Append(s.AliveCap)
                .Append(L10n.T(" · 兽窝 ", " · dens ")).Append(s.Dens).Append(L10n.T("（窝里出来的 ", " (out ")).Append(s.HabitatAlive)
                .Append(L10n.T("，最近 ", ", nearest ")).Append(s.NearestDen < 0f ? "-" : s.NearestDen.ToString("0") + " m").Append(')')
                .Append(L10n.T(" · 醒着 ", " · awake ")).Append(s.OfficialActive).Append('+').Append(s.Active).Append('/').Append(s.OfficialCeiling)
                .Append(L10n.T("（官方+百兽志/原版本趟最挤处）", " (official+Bestiary/vanilla's most crowded spot)")).Append('\n');
            sb.Append(L10n.T("刷出 ", "Spawned ")).Append(s.Spawned)
                .Append(L10n.T(" · 掉落预算 ", " · loot ")).Append(s.LootUsed).Append('/').Append(s.LootBudget)
                .Append(L10n.T(" · 倒下 ", " · down ")).Append(s.Dead)
                .Append(L10n.T("（掉箱 ", " (box ")).Append(s.LootDown).Append(L10n.T(" / 不掉箱 ", " / no box ")).Append(s.NoLootDown).Append(')')
                .Append(L10n.T(" · 收回 ", " · recalled ")).Append(s.Recalled)
                .Append(L10n.T(" · 超出 ", " · over ")).Append(s.OverTicks).Append(L10n.T(" 秒", " s"))
                .Append(L10n.T(" · 刷点 ", " · points ")).Append(s.Points)
                .Append(L10n.T("（环上取的 ", " (sampled ")).Append(s.SampledPoints).Append(')')
                .Append(L10n.T(" · 走不到 ", " · unreachable ")).Append(s.Unreachable).Append('\n');
            BestiaryGuideVerdict blocked = BestiaryGuideJudges.Blocked(s);
            sb.Append(L10n.T("这一秒：", "This second: ")).Append(L10n.T(blocked.ReasonCn, blocked.ReasonEn)).Append('\n');
            sb.Append(L10n.T("场景 ", "Scene ")).Append(ScenarioLabel(s.Scenario))
                .Append(L10n.T(" · 按", " · picking as ")).Append(s.AtNight ? L10n.T("夜里", "night") : L10n.T("白天", "day"))
                .Append(s.Indoor ? L10n.T("、室内", ", indoors") : L10n.T("、户外", ", outdoors"))
                .Append(L10n.T("、", ", ")).Append(WeatherLabel(s.Weather))
                .Append(L10n.T(" · 稀有", " · rare ")).Append(s.RareHere ? L10n.T("在", "here") : L10n.T("不在", "absent")).Append('\n');
            sb.Append(L10n.T("夜行 ", "Night ")).Append(s.NightSpawned)
                .Append(L10n.T(" · 天气 ", " · weather ")).Append(s.WeatherSpawned)
                .Append(L10n.T(" · 稀有 ", " · rare ")).Append(s.RareSpawned)
                .Append(L10n.T(" · 精英 ", " · elite ")).Append(s.EliteSpawned)
                .Append(L10n.T("（手下 ", " (followers ")).Append(s.FollowersSpawned)
                .Append(L10n.T("，跟着走 ", ", following ")).Append(s.PackFollowing).Append(L10n.T("）", ")")).Append('\n');
            sb.Append(L10n.T("逃跑 ", "Fled ")).Append(s.FleeStarts)
                .Append(L10n.T("（稀有 ", " (rare ")).Append(s.RareFlees).Append(L10n.T("）", ")"))
                .Append(L10n.T(" · 溃散 ", " · routs ")).Append(s.Routs)
                .Append(L10n.T(" · 拾尸 ", " · scavenged ")).Append(s.Scavenges)
                .Append(L10n.T(" · 捕猎 ", " · hunts ")).Append(s.Hunts)
                .Append(L10n.T(" · 呼救 ", " · calls ")).Append(s.Calls)
                .Append(L10n.T(" · 别的图 ", " · other maps ")).Append(s.OtherBiomesSeen).Append('\n');
            sb.Append(L10n.T("招式 ", "Moves ")).Append(s.AbilityKinds).Append(L10n.T(" 种 · ", " kinds · ")).Append(s.AbilityUses)
                .Append(L10n.T(" 次", " uses")).Append('\n');
            IList<BestiaryFamily> families = raid.DevFamilies;
            for (int i = 0; i < families.Count; i++)
            {
                int alive, dead;
                raid.DevCountFamily(i, out alive, out dead);
                sb.Append(L10n.T(families[i].NameCN, families[i].NameEN)).Append(L10n.T(" 存活 ", " alive ")).Append(alive)
                    .Append(L10n.T(" / 倒下 ", " / down ")).Append(dead).Append('\n');
            }
            sb.Append("</color>");
        }

        private static string ScenarioLabel(BestiaryDevScenario scenario)
        {
            switch (scenario)
            {
                case BestiaryDevScenario.Night: return L10n.T("夜里", "night");
                case BestiaryDevScenario.Weather: return L10n.T("雨雪天户外", "rain or snow, outdoors");
                case BestiaryDevScenario.Rare: return L10n.T("稀有必在", "rare always present");
                case BestiaryDevScenario.Elite: return L10n.T("精英先刷", "elites first");
                default: return L10n.T("照实际", "as is");
            }
        }

        private static string WeatherLabel(BestiaryWeather weather)
        {
            switch (weather)
            {
                case BestiaryWeather.Clear: return L10n.T("晴", "clear");
                case BestiaryWeather.Wet: return L10n.T("雨雪", "rain or snow");
                case BestiaryWeather.Storm: return L10n.T("暴风", "storm");
                default: return L10n.T("天气不限", "any weather");
            }
        }

        private static string StateLabel(BestiaryGuideState state)
        {
            switch (state)
            {
                case BestiaryGuideState.Pass: return L10n.T("通过", "Pass");
                case BestiaryGuideState.Fail: return L10n.T("不通过", "Fail");
                case BestiaryGuideState.Manual: return L10n.T("等你确认", "Your call");
                default: return L10n.T("等待", "Waiting");
            }
        }

        private static string StateHex(BestiaryGuideState state)
        {
            switch (state)
            {
                case BestiaryGuideState.Pass: return PassHex;
                case BestiaryGuideState.Fail: return FailHex;
                default: return WaitHex;
            }
        }

        private static string MarkLabel(BestiaryGuideMark mark)
        {
            switch (mark)
            {
                case BestiaryGuideMark.Pass: return L10n.T("通过", "Pass");
                case BestiaryGuideMark.Fail: return L10n.T("不通过", "Fail");
                default: return L10n.T("还没记", "Not yet");
            }
        }

        private static string MarkHex(BestiaryGuideMark mark)
        {
            switch (mark)
            {
                case BestiaryGuideMark.Pass: return PassHex;
                case BestiaryGuideMark.Fail: return FailHex;
                default: return DimHex;
            }
        }

        private static char MarkGlyph(BestiaryGuideMark mark)
        {
            switch (mark)
            {
                case BestiaryGuideMark.Pass: return '√';
                case BestiaryGuideMark.Fail: return '×';
                default: return '·';
            }
        }

        // ---------------- 结束 ----------------

        private string SummaryText()
        {
            int pass = 0, fail = 0, untested = 0;
            foreach (BestiaryGuideMark mark in marks)
            {
                if (mark == BestiaryGuideMark.Pass) pass++;
                else if (mark == BestiaryGuideMark.Fail) fail++;
                else untested++;
            }
            var text = new StringBuilder();
            text.Append(L10n.T("百兽志验收：通过 ", "Bestiary check: pass ")).Append(pass)
                .Append(L10n.T("，不通过 ", ", fail ")).Append(fail)
                .Append(L10n.T("，没记 ", ", not marked ")).Append(untested);
            for (int i = 0; i < Steps.Length; i++)
                text.Append('\n').Append(CaseId(i)).Append(' ').Append(L10n.T(Steps[i].TitleCn, Steps[i].TitleEn)).Append(' ')
                    .Append(MarkLabel(marks[i])).Append(marks[i] != BestiaryGuideMark.Untested && manual[i] ? L10n.T("（手动）", " (by hand)") : string.Empty);
            return text.ToString();
        }

        private void OnDestroy()
        {
            BestiaryRuntimeModule.DevLootBudget = previousLootBudget;
            BestiaryRuntimeModule.DevScenario = previousScenario;
            if (overlayRoot != null) Destroy(overlayRoot);
            int pass = 0, fail = 0, untested = 0;
            foreach (BestiaryGuideMark mark in marks)
            {
                if (mark == BestiaryGuideMark.Pass) pass++;
                else if (mark == BestiaryGuideMark.Fail) fail++;
                else untested++;
            }
            Debug.Log(BestiaryData.LogPrefix + "GUIDE_SUMMARY pass=" + pass + " fail=" + fail + " untested=" + untested + "\n" + SummaryText());
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module != null) Debug.Log(BestiaryData.LogPrefix + "F3_STATUS\n" + module.DevDescribe());
        }
    }
}
#endif
