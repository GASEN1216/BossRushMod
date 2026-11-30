#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestGuide.cs - F3 百兽志验收引导：右上一条提示，逐项告诉 owner 做什么、预期什么，实时判定并记下结果（只在 Dev 构建）
// ============================================================================
// 2026-11-30 owner：「F3 的百兽志区就一个按钮，点了后右上角屏幕提示现在要做什么，预期出现什么，并且实时显示记录成功 / 失败，
// 然后支持手动下一个测试」。同日刷怪改成泰拉瑞亚式环带刷怪，剧本换成 11 项，对应 GameplayCoverage.json 的 M_BESTIARY_01–06。
//
// - 每 0.5 秒取一次观测（Observe，只读百兽志出击状态、官方关卡与语言），交给纯判据 BestiaryGuideJudges.Judge；
//   怎么落到记录上（防抖、失败盖通过、手动优先）也是纯函数 Settle / AutoMark，执行回归 BestiaryRules 覆盖。
// - 要亲眼看的项判成「等你确认」，owner 按 = 记通过、- 记不通过；任何一项都能手动改记。
// - 不自动翻页：] 下一项、[ 上一项、\ 结束。热键都在主键区：owner 的键盘没有小键盘和 PgUp / PgDn（2026-11-30），
//   官方默认键盘绑定与 Mod 其它热键都不占这五个键。热键门控与录制模式共用 DevStepOverlay。
// - 开着时把下一趟起的掉落预算临时设成 2（只改内存，04 项要看到第 3 只起不掉箱），结束时还原；不刷怪、不改阵营、不读写存档。
// - 每次记录写一行 Player.log（[Bestiary] GUIDE <用例> PASS|FAIL auto|manual 理由），结束时写汇总与本趟状态（F3_STATUS）。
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
        private const string GroundZeroBiome = "GroundZero";

        private sealed class StepInfo
        {
            internal BestiaryGuideStep Step;
            internal string Id, TitleCn, TitleEn, DoCn, DoEn, ExpectCn, ExpectEn;
        }

        private static readonly StepInfo[] Steps =
        {
            S(BestiaryGuideStep.FirstSpawn, "01a", "刷出第一只", "First spawn",
                "从基地正常出击零号区（不经 BossRush 地图选择），四处走走；一直不刷时看「这一秒」那行写的原因",
                "Start a normal Ground Zero raid from the base (not through the BossRush map selection) and walk around; if nothing spawns read the reason on the This second line",
                "进图十来秒后，屏幕外走来一只家族怪，出生时离你 35–60 m；进图 60 秒还没刷出就判不通过；Player.log 有 RAID_OPEN biome=GroundZero",
                "About ten seconds in, a family enemy walks in from off screen, spawned 35–60 m away; nothing within 60 s is a fail; Player.log shows RAID_OPEN biome=GroundZero"),
            S(BestiaryGuideStep.FamiliesMet, "01b", "三个家族都遇到", "Meet all three families",
                "四处走走", "Walk around",
                "拾荒雏鸭、草狼崽、弹弓顽童都刷出来，都与玩家敌对", "Scav Ducklings, Grass Wolf Pups and Slingshot Brats all spawn, all hostile"),
            S(BestiaryGuideStep.LooksRight, "01c", "模样与血条名字", "Looks and health bar names",
                "走近看各家族怪的模样和血条", "Get close and look at each family and its health bar",
                "雏鸭体型偏小，狼崽比普通狼小一圈，顽童戴护目镜；血条是家族名，不是 *BossRush_Bestiary_…*；没有鸭形家族名配狼模型",
                "Ducklings are small, pups a size below normal wolves, brats wear goggles; health bars show family names, not *BossRush_Bestiary_…*; no duck family name on a wolf model"),
            S(BestiaryGuideStep.KillOne, "01d", "打倒一只", "Take one down",
                "打倒任意一只家族怪", "Take down any family enemy",
                "能正常打死；本趟前 2 只刷出的倒下处留下尸体箱（没有箱子就按 - 键改记不通过）",
                "It dies normally; the first 2 spawned this raid leave a loot box (no box: press - to mark fail)"),
            S(BestiaryGuideStep.EnglishNames, "01e", "英文名字", "English names",
                "到设置里把语言切成英文，再看一眼血条；看完可以切回中文", "Switch the language to English in Settings and look at a health bar; switch back afterwards",
                "家族名都换成英文", "Family names turn into English"),
            S(BestiaryGuideStep.PerfCap, "02", "性能上限", "Performance cap",
                "正常打一会儿，留意提示条的读数", "Play on for a while and watch the readings on the strip",
                "醒着的官方加百兽志不超过原版本趟最挤的地方同时醒着的数；走进原版营地时百兽志先退；百兽志同时最多 6 只",
                "Awake official plus Bestiary never exceed what vanilla keeps awake at its most crowded spot this raid; the Bestiary steps back in vanilla camps; at most 6 Bestiary enemies at once"),
            S(BestiaryGuideStep.Recall, "03", "跑远了收回", "Recalled when far away",
                "别打家族怪，跑到离它们 80 m 外，等 10 秒", "Leave the family enemies alone, run 80 m away from them and wait 10 s",
                "没交过手的家族怪悄悄消失（读数「收回」加一），不掉东西；交过手的留着",
                "Unfought family enemies quietly vanish (the recalled reading goes up) and drop nothing; fought ones stay"),
            S(BestiaryGuideStep.LootBudget, "04", "掉落预算", "Loot budget",
                "继续打，等本趟第 3 只以后刷出的家族怪，打倒一只", "Keep fighting until family enemies past the first 2 of this raid appear, then take one down",
                "引导开着时预算是 2：第 3 只起刷出的倒下后没有尸体箱（有就按 - 键改记不通过）",
                "With the guide on the budget is 2: from the 3rd spawn on, a fallen one leaves no loot box (one does: press - to mark fail)"),
            S(BestiaryGuideStep.ArenaSkips, "05a", "竞技场里不刷", "No spawns in the arena",
                "回基地，用 BossRush 地图选择进零号区竞技场，开打后等几秒", "Go back and enter the Ground Zero arena through the BossRush map selection, wait a few seconds after it starts",
                "竞技场里只有 BossRush 自己的敌人，一只家族怪都不刷，Boss 池里没有家族名字的 Boss",
                "Only BossRush's own enemies in the arena, no family enemy at all; no Boss carries a family name"),
            S(BestiaryGuideStep.ResumesAfterArena, "05b", "回到正常出击又开始刷", "Spawning resumes after the arena",
                "打完回基地，再正常出击零号区", "Finish, go back, then start a normal Ground Zero raid",
                "百兽志重新开始刷", "The Bestiary starts spawning again"),
            S(BestiaryGuideStep.OfficialKept, "06", "原版敌人与任务照常", "Official enemies and quests as usual",
                "去神秘商人、蘑菇和原版拾荒者出现的地方看一眼；接一个零号区击杀拾荒者的官方任务，杀几个原版拾荒者，回基地看进度",
                "Look where the mystery merchant, mushrooms and official scavengers appear; take an official Ground Zero quest to kill scavengers, kill a few, then check the progress at the base",
                "商人照常在、能交易、不敌对；蘑菇、原版拾荒者照原版出现，一个不少；任务进度随击杀照涨",
                "The merchant is there, trades and stays friendly; mushrooms and official scavengers appear as usual, none missing; quest progress goes up with each kill"),
        };

        private static readonly string PassHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.SuccessText);
        private static readonly string FailHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.DangerText);
        private static readonly string WaitHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.WarningText);
        private static readonly string DimHex = "#" + ColorUtility.ToHtmlStringRGB(BossRushUIColors.TextSecondary);

        private ModBehaviour host;
        private GameObject overlayRoot;
        private Canvas canvas;
        private TextMeshProUGUI overlayText;
        private readonly BestiaryGuideMark[] marks = new BestiaryGuideMark[Steps.Length];
        private readonly bool[] manual = new bool[Steps.Length];
        private readonly List<BestiaryFamily> nameFamilies = new List<BestiaryFamily>();
        private readonly StringBuilder sb = new StringBuilder(1024);
        private int index;
        private int previousLootBudget;
        private float pollTimer;
        private BestiaryGuideVerdict live;
        private BestiaryGuideState pendingState;
        private int pendingPolls;
        private int arenaLevel;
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
            try { BestiaryData.Catalog.FamiliesOf(GroundZeroBiome, guide.nameFamilies); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "GUIDE 读家族表失败: " + e.Message); }
            guide.overlayText = DevStepOverlay.Create("BossRush_BestiaryTestGuideOverlay", PanelWidth, PanelTop, out guide.overlayRoot, out guide.canvas);
            Debug.Log(BestiaryData.LogPrefix + "GUIDE_START steps=" + Steps.Length + " lootBudget=" + BestiaryGuideJudges.GuideLootBudget
                + " lootBudgetWas=" + guide.previousLootBudget);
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

        // ---------------- 每帧 ----------------

        private void Update()
        {
            if (host == null || overlayRoot == null) { Destroy(this); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused() && PromoRecordingDirector.Find(host) == null;
            canvas.enabled = visible;
            if (visible) HandleKeys();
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
            // 新一项还没取过数：先清掉上一项的判定，免得同一帧里按 = / - 记成上一项的理由。
            live = new BestiaryGuideVerdict { State = BestiaryGuideState.Waiting, ReasonCn = string.Empty, ReasonEn = string.Empty };
            pendingState = BestiaryGuideState.Waiting;
            pendingPolls = 0;
            pollTimer = 0f;
            Debug.Log(BestiaryData.LogPrefix + "GUIDE_STEP " + CaseId(index));
        }

        private void Poll()
        {
            BestiaryRaid raid;
            BestiaryGuideSnapshot snapshot = Observe(out raid);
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
                }
            }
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
            sb.Append("<b>").Append(L10n.T(step.TitleCn, step.TitleEn)).Append("</b>\n");
            sb.Append(L10n.T("做：", "Do: ")).Append(L10n.T(step.DoCn, step.DoEn)).Append('\n');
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
            var s = new BestiaryGuideSnapshot();
            raid.DevObserve(ref s);
            sb.Append("<color=").Append(DimHex).Append('>');
            sb.Append(L10n.T("读数：百兽志 ", "Readings: Bestiary ")).Append(s.Alive).Append('/').Append(s.AliveCap)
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
