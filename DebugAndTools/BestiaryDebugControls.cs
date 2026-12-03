#if BOSSRUSH_DEV
// ============================================================================
// BestiaryDebugControls.cs - F3「NPC/剧情」页的百兽志区（只在 Dev 构建里存在）
// ============================================================================
// 给 owner 实机核对用，两个按钮（owner 2026-11-30：「百兽志一个全自动验收、一个需要人工的，总共两个按钮」，
// 不加进全流程验收，那个太久了）：
// - 「百兽志全自动验收」：F3GameplayValidationAutotestBestiary.cs，照 Assets/Data/BestiaryAutotest.json 自己出击、走位、打怪、切图，
//   结论由同一个引导判，结果写进 BossRushTestReports/<运行编号>/（manifest、summary、截图）。专用测试档、从基地开。
// - 「开始百兽志验收引导」（需要人工的那个）：
//   没开引导时：开始验收引导（BestiaryTestGuide），关掉 F3 菜单，右上提示条逐项告诉 owner 做什么、预期什么，实时记通过 / 不通过。
//   引导开着时：结束引导，把汇总显示在这里，同时写进 Player.log（GUIDE_SUMMARY 与本趟状态 F3_STATUS）。
//   全自动正在跑时不动它（引导是全自动开的）。
// 引导开着时下一趟起的掉落预算临时为 2（04 项要看到不掉箱的），百兽志挑家族按当前步骤的场景（07 项），结束都还原。不改官方时间与天气、不改存档。
// 验收之外另有一组测试工具（owner 2026-12-01：「F3 里的测试的地方要记得一键给我这些装备 / 一键刷这些敌怪啥的方便测试」），
// 不算验收、不写报告，见 BuildTestKit：
// - 给装备：54 件（本体 27 + 岚染 27）；给物资：材料 46 种各 20、消耗品 14 种与小动物物品 4 种各 5、蓝图 18 张各 1。
//   走官方 ItemUtilities.SendToPlayer（背包放不下的进仓库），会写进存档的背包与仓库，所以只用测试档。
// - 刷怪：只在正常出击里（百兽志这一趟开着），走 BestiaryRaid.DevSpawnFamily（照挡存活上限、性能上限、冻结与在途），主角正前方约 30 m。
//   「刷下一种」一次一种、按本趟家族表轮着来；「各刷一只」逐个刷、等上一只造出来再刷下一只，被上限挡住就停，结果弹在屏幕下方并写 Player.log。
// - 测试台（owner 2026-12-01：「左边专门弄个不挡视野的半透明控制 UI」）：开 / 关左侧的 BestiaryTestBench，按群系 → 家族逐项测招式、走法、词条，
//   自动判的自动判、要看的停下等人判，实时写日志；全自动验收在跑时不开。
// 宿主 ModBehaviour 的 partial 预算已满，同收集品区一样由 CampaignPetNestDebugControls.Build 末尾挂上。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.UI;
using ItemStatsSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal static class BestiaryDebugControls
    {
        private const float SpawnMeters = 30f;
        private const float SpawnWaitSeconds = 20f;
        private const int MaterialEach = 20, ConsumableEach = 5;
        private static int nextFamily;
        private static BestiaryTestSave spawnEachSave;

        internal static void Build(Transform parent, ModBehaviour host, Action close, Action<string, bool> report)
        {
            GameObject panel = new GameObject("BestiaryDebugControls", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            panel.GetComponent<Image>().color = BossRushHudColors.SurfaceRaised;
            BossRushUI.ApplyPanelSkin(panel.GetComponent<Image>(), 10);
            VerticalLayoutGroup layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 12, 12);
            layout.spacing = 8;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(panel.transform, L10n.T("鸭科夫百兽志", "Duckov Bestiary"), 24, 38);
            bool running = BestiaryTestGuide.Find(host) != null;
            Label(panel.transform,
                L10n.T("全自动：自己出击、走位、打怪、切图，结果写进测试报告目录。引导：右上提示条，] / [ 翻项，= / - 记通过 / 不通过，\\ 结束。只用测试档。",
                    "Auto check: raids, moves, fights and changes maps by itself, results go to the test report folder. Guide: a strip top right, ] / [ to move, = / - to mark pass / fail, \\ to finish. Test saves only."),
                18, 66);
            string startLabel = L10n.T("开始百兽志验收引导", "Start the Bestiary check guide");
            Button(panel.transform, L10n.T("百兽志全自动验收", "Bestiary auto check"), BossRushHudColors.Warning,
                () => F3GameplayValidationRunner.StartBestiaryAutotestFromPanel(host));
            TextMeshProUGUI caption = null;
            caption = Button(panel.transform, running ? L10n.T("结束验收引导并看汇总", "Finish the guide and show the summary") : startLabel,
                BossRushHudColors.AccentFill, () =>
            {
                if (F3GameplayValidationRunner.IsRunning)
                {
                    report(L10n.T("全自动验收正在跑，引导由它管", "The auto check is running and owns the guide"), true);
                    return;
                }
                if (BestiaryTestGuide.Find(host) != null)
                {
                    report(BestiaryTestGuide.End(host), false);
                    if (caption != null) caption.text = startLabel;
                    return;
                }
                if (BestiaryTestGuide.Begin(host) == null)
                {
                    report(L10n.T("验收引导没开起来", "The check guide failed to start"), true);
                    return;
                }
                close();
            });
            BuildTestKit(panel.transform, host, close, report);
        }

        /// <summary>测试工具：一键发装备 / 物资、一键刷本图家族、开关左侧测试台。不算验收（上面两个按钮才是）。</summary>
        private static void BuildTestKit(Transform parent, ModBehaviour host, Action close, Action<string, bool> report)
        {
            Label(parent, L10n.T("测试工具", "Test tools"), 20, 30);
            Label(parent,
                L10n.T("发的东西会进存档，只用测试档；背包放不下的进仓库。刷怪只在正常出击里，刷在正前方约 30 米，照挡存活与性能上限。",
                    "Items go into the save, so use a test save; what doesn't fit goes to storage. Spawning only works in a normal raid, about 30 m ahead, and still respects the alive and performance caps."),
                16, 48);
            Button(parent, L10n.T("给我全部百兽志装备（本体 + 岚染 54 件）", "Give me all Bestiary gear (54, base + storm)"), BossRushHudColors.AccentFill,
                () => GiveForTest(GiveGear, report));
            Button(parent, L10n.T("给我材料、消耗品与蓝图", "Give me materials, consumables and blueprints"), BossRushHudColors.AccentFill,
                () => GiveForTest(GiveSupplies, report));
            Button(parent, L10n.T("刷下一种家族", "Spawn the next family"), BossRushHudColors.Warning, () =>
            {
                string message;
                bool ok = SpawnNext(out message);
                report(message, !ok);
            });
            Button(parent, L10n.T("本图家族各刷一只", "Spawn one of each family on this map"), BossRushHudColors.Warning, () =>
            {
                string message;
                bool ok = StartSpawnEach(host, out message);
                report(message, !ok);
            });
            bool benchOpen = BestiaryTestBench.Find(host) != null;
            Button(parent, benchOpen ? L10n.T("关闭百兽志测试台", "Close the Bestiary test bench")
                    : L10n.T("打开百兽志测试台（左侧面板：按群系逐个怪测招式、走法、词条）", "Open the Bestiary test bench (left panel: test moves, gaits and affixes per family)"),
                BossRushHudColors.AccentFill, () =>
                {
                    if (BestiaryTestBench.Find(host) != null)
                    {
                        report(BestiaryTestBench.Close(host), false);
                        return;
                    }
                    string reason;
                    if (BestiaryTestBench.Open(host, out reason) == null)
                    {
                        report(reason, true);
                        return;
                    }
                    if (close != null) close();
                });
        }

        /// <summary>上一次发东西有几种没发齐（测试台据此判通过 / 不通过）。</summary>
        internal static int LastGiveMissing;

        private static void GiveForTest(Func<string> give, Action<string, bool> report)
        {
            string reason;
            if (!BestiaryTestSave.CanWrite(out reason)) { report(reason, true); return; }
            report(give(), false);
        }

        internal static string GiveGear()
        {
            var failed = new List<int>();
            int given = GiveRange(BestiaryItemIds.EquipmentFirst, BestiaryItemIds.EquipmentCount, 1, failed);
            return GiveSummary(L10n.T("装备", "gear"), given, BestiaryItemIds.EquipmentCount, failed);
        }

        internal static string GiveSupplies()
        {
            var failed = new List<int>();
            int given = GiveRange(BestiaryItemIds.MaterialFirst, BestiaryItemIds.MaterialCount, MaterialEach, failed)
                + GiveRange(BestiaryItemIds.ConsumableFirst, BestiaryItemIds.ConsumableCount, ConsumableEach, failed)
                + GiveRange(BestiaryItemIds.BlueprintFirst, BestiaryItemIds.BlueprintCount, 1, failed)
                + GiveRange(BestiaryItemIds.CritterFirst, BestiaryItemIds.CritterCount, ConsumableEach, failed);
            int kinds = BestiaryItemIds.MaterialCount + BestiaryItemIds.ConsumableCount + BestiaryItemIds.BlueprintCount + BestiaryItemIds.CritterCount;
            return GiveSummary(L10n.T("物资", "supplies"), given, kinds, failed);
        }

        /// <summary>连续号段每种发 each 件：先经动态注册表补注册（装备会顺带载 bestiary_gear），能堆叠的一次发一叠。返回发齐的种数。</summary>
        private static int GiveRange(int first, int kinds, int each, List<int> failed)
        {
            int given = 0;
            for (int id = first; id < first + kinds; id++)
            {
                int left = each;
                try
                {
                    if (!BossRushDynamicItemRegistry.EnsureRegistered(id)) { failed.Add(id); continue; }
                    while (left > 0)
                    {
                        Item item = ItemAssetsCollection.InstantiateSync(id);
                        if (item == null) break;
                        int n = item.Stackable ? Math.Min(left, Math.Max(1, item.MaxStackCount)) : 1;
                        if (n > 1) item.StackCount = n;
                        ItemUtilities.SendToPlayer(item);
                        left -= n;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Bestiary] F3 give " + id + " failed: " + e.Message);
                }
                if (left == 0) given++;
                else if (!failed.Contains(id)) failed.Add(id);
            }
            return given;
        }

        private static string GiveSummary(string what, int given, int kinds, List<int> failed)
        {
            LastGiveMissing = kinds - given;
            string text = L10n.T("已发", "Gave ") + what + " " + given + "/" + kinds + L10n.T(" 种", " kinds");
            if (failed.Count > 0) text += L10n.T("；没发出去的编号：", "; failed IDs: ") + string.Join(",", failed.ConvertAll(x => x.ToString()).ToArray());
            Debug.Log("[Bestiary] F3_GIVE " + text);
            return text;
        }

        private static BestiaryRaid OpenRaid(out string message)
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            message = raid == null || raid.DevFamilies == null || raid.DevFamilies.Count == 0
                ? L10n.T("百兽志这一趟没开：只在正常出击里能刷", "No Bestiary raid is open: spawning only works in a normal raid")
                : null;
            return message == null ? raid : null;
        }

        private static string FamilyName(BestiaryFamily family)
        {
            return L10n.T(family.NameCN, family.NameEN) + " (" + family.Id + ")";
        }

        /// <summary>刷下一种：按本趟家族表轮着来。被上限 / 在途挡住不换下一种（下次再点还是它），这一种刷不出来（没底模、找不到走得到的点）就试下一种。</summary>
        private static bool SpawnNext(out string message)
        {
            if (!BestiaryTestSave.CanWrite(out message)) return false;
            BestiaryRaid raid = OpenRaid(out message);
            if (raid == null) return false;
            IList<BestiaryFamily> families = raid.DevFamilies;
            var skipped = new List<string>();
            for (int tries = 0; tries < families.Count; tries++)
            {
                int index = ((nextFamily % families.Count) + families.Count) % families.Count;
                BestiaryFamily family = families[index];
                string why = raid.DevSpawnFamily(family.Id, SpawnMeters);
                if (why == null)
                {
                    nextFamily = index + 1;
                    message = L10n.T("已刷：", "Spawned: ") + FamilyName(family) + L10n.T("（", " (") + (index + 1) + "/" + families.Count + L10n.T("）", ")");
                    if (skipped.Count > 0) message += L10n.T("；跳过 ", "; skipped ") + string.Join("、", skipped.ToArray());
                    return true;
                }
                if (why.StartsWith("blocked_", StringComparison.Ordinal) || why == "raid_closed" || why == "no_player_scene")
                {
                    message = L10n.T("这次刷不了：", "Can't spawn now: ") + why + L10n.T("（下一种是 ", " (next is ") + FamilyName(family) + L10n.T("）", ")");
                    return false;
                }
                skipped.Add(FamilyName(family) + ":" + why);
                nextFamily = index + 1;
            }
            message = L10n.T("本图家族都刷不出来：", "No family here could be spawned: ") + string.Join("、", skipped.ToArray());
            return false;
        }

        private static bool StartSpawnEach(ModBehaviour host, out string message)
        {
            if (!BestiaryTestSave.CanWrite(out message)) return false;
            BestiaryRaid raid = OpenRaid(out message);
            if (raid == null) return false;
            if (spawnEachSave != null && spawnEachSave.IsCurrent)
            {
                message = L10n.T("上一轮还在刷", "The previous round is still spawning");
                return false;
            }
            var testSave = new BestiaryTestSave(host);
            spawnEachSave = testSave;
            try { host.StartCoroutine(SpawnEachRoutine(raid, testSave)); }
            catch
            {
                testSave.Dispose();
                spawnEachSave = null;
                message = L10n.T("未能启动逐种刷怪。", "Could not start spawning one of each family.");
                return false;
            }
            message = L10n.T("开始逐个刷本图 ", "Spawning one of each of the ") + raid.DevFamilies.Count
                + L10n.T(" 种家族，结果弹在屏幕下方", " families here; the result pops up at the bottom of the screen");
            return true;
        }

        /// <summary>各刷一只：逐个发起、等上一只真的造出来（存活 + 倒下数涨了）再刷下一只；被上限挡住就停，在途就等。</summary>
        private static IEnumerator SpawnEachRoutine(BestiaryRaid raid, BestiaryTestSave testSave)
        {
            var made = new List<string>();
            var skipped = new List<string>();
            string stop = null;
            try
            {
                IList<BestiaryFamily> families = raid.DevFamilies;
                for (int i = 0; i < families.Count && stop == null; i++)
                {
                    BestiaryFamily family = families[i];
                    int alive, dead;
                    raid.DevCountFamily(i, out alive, out dead);
                    int before = alive + dead;
                    float until = Time.realtimeSinceStartup + SpawnWaitSeconds;
                    string why;
                    do
                    {
                        string gate;
                        if (!testSave.IsCurrent || !BestiaryTestSave.CanWrite(out gate)) yield break;
                        why = raid.DevSpawnFamily(family.Id, SpawnMeters);
                        if (why != "blocked_InFlight" || Time.realtimeSinceStartup >= until) break;
                        yield return new WaitForSecondsRealtime(0.5f);
                    }
                    while (true);
                    if (why != null)
                    {
                        if (why.StartsWith("blocked_", StringComparison.Ordinal) || why == "raid_closed" || why == "no_player_scene")
                            stop = FamilyName(family) + ":" + why;
                        else
                            skipped.Add(FamilyName(family) + ":" + why);
                        continue;
                    }
                    while (testSave.IsCurrent && Time.realtimeSinceStartup < until)
                    {
                        raid.DevCountFamily(i, out alive, out dead);
                        if (alive + dead > before) break;
                        yield return null;
                    }
                    if (!testSave.IsCurrent) yield break;
                    if (alive + dead > before) made.Add(FamilyName(family));
                    else skipped.Add(FamilyName(family) + ":not_created_within_" + SpawnWaitSeconds + "s");
                }
            }
            finally
            {
                testSave.Dispose();
                if (ReferenceEquals(spawnEachSave, testSave)) spawnEachSave = null;
            }
            string text = L10n.T("百兽志各刷一只：刷出 ", "Bestiary spawn each: made ") + made.Count
                + (skipped.Count > 0 ? L10n.T("，跳过 ", ", skipped ") + string.Join("、", skipped.ToArray()) : "")
                + (stop != null ? L10n.T("，停在 ", ", stopped at ") + stop : "");
            Debug.Log("[Bestiary] F3_SPAWN_EACH " + text + " | made=" + string.Join("、", made.ToArray()));
            NotificationText.Push(text);
        }

        private static TextMeshProUGUI Button(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            GameObject child = new GameObject("BestiaryDebugButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            child.transform.SetParent(parent, false);
            Image image = child.GetComponent<Image>();
            image.color = color;
            BossRushUI.ApplyPanelSkin(image, 8);
            child.GetComponent<LayoutElement>().preferredHeight = 44;
            child.GetComponent<Button>().targetGraphic = image;
            child.GetComponent<Button>().onClick.AddListener(onClick);
            TextMeshProUGUI text = Label(child.transform, label, 18, 44);
            text.color = BossRushUI.GetButtonTextColor(image.color);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(8, 0);
            text.rectTransform.offsetMax = new Vector2(-8, 0);
            return text;
        }

        private static TextMeshProUGUI Label(Transform parent, string value, int size, float height)
        {
            GameObject child = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            child.transform.SetParent(parent, false);
            TextMeshProUGUI text = child.GetComponent<TextMeshProUGUI>();
            BossRushUI.ApplyGameFont(text);
            text.text = value;
            text.fontSize = size;
            text.color = BossRushHudColors.TextPrimary;
            text.raycastTarget = false;
            child.GetComponent<LayoutElement>().preferredHeight = height;
            return text;
        }
    }
}
#endif
