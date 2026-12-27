using System;
using System.Collections.Generic;

// Button/layout/native UI are stateful boundaries. The click, label resolution,
// production bet suffix and co-op page decoration are extracted verbatim.
namespace HButtonBoundary
{
    internal sealed class HButtonText { internal string text; }
    internal sealed class HButtonEvent { internal Action Handler; internal void Invoke() { if (Handler != null) Handler(); } }
    internal sealed class HButtonButton
    {
        internal bool isActiveAndEnabled = true, Interactable = true;
        internal string name;
        internal readonly HButtonText Text = new HButtonText();
        internal readonly HButtonEvent onClick = new HButtonEvent();
        internal bool IsInteractable() { return Interactable; }
        internal T GetComponentInChildren<T>() where T : class { return Text as T; }
    }
    internal sealed class HButtonGameObject
    {
        internal static HButtonGameObject Current;
        internal readonly List<HButtonButton> Buttons = new List<HButtonButton>();
        internal static HButtonGameObject Find(string name) { return name == "ModeH_Modal" ? Current : null; }
        internal T[] GetComponentsInChildren<T>(bool inactive) where T : class
        { return Buttons.ConvertAll(button => button as T).ToArray(); }
    }
    internal static class L10n
    {
        internal static bool Chinese;
        internal static string T(string cn, string en) { return Chinese ? cn : en; }
        internal static string T(string key) { return key; }
    }
    internal static class ModeHConfig { internal const string LocalizationKeyPrefix = "ModeH_"; }
    internal sealed class BossRushCoopPlayer { internal string Id; internal bool IsConnected = true; }
    internal static class BossRushCoop
    {
        internal static bool IsConnected, IsHost = true;
        internal static string LocalPlayerId;
        internal static readonly List<BossRushCoopPlayer> Players = new List<BossRushCoopPlayer>();
    }
    internal sealed class ModeHActionData { internal string Label; internal Action OnClick; }
    internal sealed class ModeHPageContent
    {
        internal readonly List<ModeHActionData> Actions = new List<ModeHActionData>();
        internal readonly List<string> OptionRows = new List<string>(), Lines = new List<string>();
    }
    internal sealed class ModeHRunState { internal string RunId = "season-A"; }
    internal sealed class ModeHCashBetRecord { internal int kind; internal long amount; internal string items; }
    internal sealed partial class ModeHItemBetEntry
    {
        internal int TypeId, Count, Quality;
        internal long Value;
        internal string Name, Identity;
    }
    internal static class ModeHCashBetService
    {
        internal const int KindItems = 1, KindChips = 2;
        internal static bool IsAvailable = true, IsCustomStandingBet;
        internal static long StandingChips;
        // 报价规则由 ModeH 专用夹具执行。这里只提供本赛季当前报价。
        internal static long StandingChipsFor(string runId, int odds, int quotedWinPermille)
        { return runId == "season-A" ? StandingChips : 0; }
    }
    internal sealed class View { internal string[] Exited, Funded; }
    internal sealed partial class ModeHRuntimeModule
    {
        internal static bool GroupModeEnabled = true;
        internal ModeHRunState _runState = new ModeHRunState();
        internal bool CoopLocalReady;
        internal readonly HashSet<string> _coopExited = new HashSet<string>();
        internal readonly HashSet<string> Funded = new HashSet<string>();
        internal View _coopView;
        internal int ConfirmedStartCalls;
        // This boundary observes which actual UI callback is invoked. The complete
        // funding/skip/refund policy is executed by the ModeHCoop fixture.
        private void StartCoopWithConfirmedPlayers() { ConfirmedStartCalls++; }
        internal ModeHCashBetRecord Carried;
        private ModeHCashBetRecord CarriedBetForCurrentMatch() { return Carried; }
        private int ResolveStandingCashOdds() { return 2; }
        private int ResolveStandingWinPermille() { return 0; }
        private bool IsCoopFunded(string id) { return Funded.Contains(id); }
        private static bool Contains(string[] values, string id) { return values != null && Array.IndexOf(values, id) >= 0; }
        internal void Decorate(ModeHPageContent page) { DecorateCoopBetPage(page); }
    }
    internal sealed class HButtonHost { internal ModeHRuntimeModule ModeHRuntime = new ModeHRuntimeModule(); }
    internal sealed partial class ProductionHButtonCase
    {
        internal readonly HButtonHost _host = new HButtonHost();
        internal readonly List<string> Actions = new List<string>();
        private void WriteRaw(string message) { Actions.Add(message); }
        internal bool Click(string label, string name = null) { return TryClickModeHButton(name, label); }
    }
    internal static class ModeHButtons
    {
        private static HButtonButton Render(ModeHPageContent page)
        {
            HButtonGameObject.Current = new HButtonGameObject();
            for (int i = 0; i < page.Actions.Count; i++)
            {
                var button = new HButtonButton { name = "ModeH_Action_" + i };
                button.Text.text = page.Actions[i].Label; button.onClick.Handler = page.Actions[i].OnClick;
                HButtonGameObject.Current.Buttons.Add(button);
            }
            return HButtonGameObject.Current.Buttons[0];
        }
        internal static void Run(Action<bool, string> check)
        {
            foreach (bool chinese in new[] { false, true })
            {
                L10n.Chinese = chinese; BossRushCoop.IsConnected = true; BossRushCoop.IsHost = true;
                BossRushCoop.LocalPlayerId = "host";
                BossRushCoop.Players.Clear();
                foreach (string id in new[] { "host", "guest1", "guest2" }) BossRushCoop.Players.Add(new BossRushCoopPlayer { Id = id });
                var test = new ProductionHButtonCase(); var runtime = test._host.ModeHRuntime;
                runtime.Funded.Add("guest1"); runtime.Funded.Add("guest2");
                int starts = 0;
                var page = new ModeHPageContent();
                page.Actions.Add(new ModeHActionData { Label = L10n.T("ModeH_Button_StartMatch") + " stale suffix", OnClick = () => starts++ });
                runtime.Decorate(page); HButtonButton button = Render(page);
                check(page.Actions.Count == 1, "H unfunded host has no force-start action");
                check(page.Actions[0].Label == L10n.T("确认押注并准备", "Confirm bet and ready"), "H real co-op page replaces start label");
                check(test.Click(L10n.T("ModeH_Button_StartMatch")) && starts == 1 && test.Actions.Count == 1, "H F3 clicks actual decorated ready button in both languages");
                button.Interactable = false;
                check(!test.Click(L10n.T("ModeH_Button_StartMatch")) && starts == 1, "H disabled button is never invoked");
                button.Interactable = true; button.isActiveAndEnabled = false;
                check(!test.Click(L10n.T("ModeH_Button_StartMatch")), "H inactive button is never invoked");
                button.isActiveAndEnabled = true; button.Text.text += " another action";
                check(!test.Click(L10n.T("ModeH_Button_StartMatch")), "H exact label cannot accidentally match an action sharing a prefix");
                HButtonGameObject.Current = null;
                check(!test.Click(L10n.T("ModeH_Button_StartMatch")), "H absent modal records no fictitious UI action");

                runtime.Funded.Add("host");
                var confirmedPage = new ModeHPageContent();
                confirmedPage.Actions.Add(new ModeHActionData { Label = "original", OnClick = () => starts++ });
                runtime.Decorate(confirmedPage); Render(confirmedPage);
                check(confirmedPage.Actions.Count == 2 && test.Click(L10n.T("开始并跳过未确认", "Start and skip unconfirmed"))
                    && runtime.ConfirmedStartCalls == 1 && starts == 1,
                    "H funded host rendered start action invokes its own callback, not ready again");
                BossRushCoop.IsHost = false;
                var guestPage = new ModeHPageContent();
                guestPage.Actions.Add(new ModeHActionData { Label = "original" });
                runtime.Decorate(guestPage);
                check(guestPage.Actions.Count == 1, "H guest never receives host force-start action");
                BossRushCoop.IsHost = true;

                BossRushCoop.IsConnected = false;
                foreach (string label in new[] { "ModeH_Button_StartMatch", "ModeH_Button_LockIn" })
                {
                    ModeHCashBetService.StandingChips = 2000;
                    page.Actions[0].Label = label + L10n.T(" · 押筹码 2,000", " · Bet 2,000 chips"); Render(page);
                    check(test.Click(label), "H solo seasonal chip amount reaches the correct button");
                    ModeHCashBetService.StandingChips = 3000;
                    check(!test.Click(label), "H updated chip quote rejects the stale amount");
                    ModeHCashBetService.IsCustomStandingBet = true;
                    page.Actions[0].Label = label + L10n.T(" · 自选筹码", " · Custom stake"); Render(page);
                    check(test.Click(label), "H custom chip slider uses a label independent of the previous amount");
                    ModeHCashBetService.IsCustomStandingBet = false;
                }
                runtime.Carried = new ModeHCashBetRecord { kind = ModeHCashBetService.KindChips, amount = 4500 };
                page.Actions[0].Label = "ModeH_Button_StartMatch" + L10n.T(" · 已押 筹码 4,500", " · Bet placed: 4,500 chips"); Render(page);
                check(test.Click("ModeH_Button_StartMatch"), "H carried chips take precedence over current standing amount");
                runtime.Carried = new ModeHCashBetRecord { kind = ModeHCashBetService.KindItems, amount = 48000, items = "42|1|48000|3|old item" };
                page.Actions[0].Label = "ModeH_Button_StartMatch" + L10n.T(" · 已押 1 件物品（估值 48,000）", " · Bet placed: 1 item(s) (worth 48,000)"); Render(page);
                check(test.Click("ModeH_Button_StartMatch"), "H resumed legacy item stake still resolves its button");
                runtime._runState = null;
                check(!test.Click("ModeH_Button_StartMatch"), "H ended season rejects stale carried bet label");
            }
            BossRushCoop.IsConnected = false; HButtonGameObject.Current = null;
        }
    }
}
