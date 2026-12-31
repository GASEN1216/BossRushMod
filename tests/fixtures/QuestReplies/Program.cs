using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BossRush;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.Quests;
using NodeCanvas.DialogueTrees;

internal static class Program
{
    private static int checks;
    private static OfficialQuestReplies replies = new OfficialQuestReplies();
    private static CharacterMainControl Me { get { return CharacterMainControl.Main; } }
    private static bool Talking { get { return DialogueManager.IsDialogueActive; } }

    private static void Check(bool condition, string label)
    { checks++; if (!condition) throw new Exception("FAIL " + label); }

    /// <summary>一帧：先走生产 Tick，再让等待中的对话往前推。</summary>
    private static void Frame() { replies.Tick(); UniTask.Pump(); }
    private static void Confirm() { DialogueTree.Lines[DialogueTree.Lines.Count - 1](); UniTask.Pump(); }
    private static string[] SpokenSince(int start) { return DialogueTree.ShownText.Skip(start).ToArray(); }

    private static QuestGiver Person(int id, DuckovDialogueActor actor)
    { return new QuestGiver { ID = (QuestGiverID)id, Parents = actor == null ? new object[0] : new object[] { actor } }; }

    private static void Open(QuestGiver giver) { NPCInteractionGroupHelper.InView = giver; BossRushUI.Hidden = true; }
    private static void Close() { NPCInteractionGroupHelper.InView = null; BossRushUI.Hidden = false; }

    private static void Reset()
    {
        replies.Clear();
        for (int i = 0; i < 6; i++) UniTask.Pump();
        Check(!Talking && !InputManager.Disabled && UIInputManager.Listeners == 0 && UniTask.Pending == 0,
            "上一例收干净：没有对话、没锁输入、没留订阅、没留等待");
        replies = new OfficialQuestReplies();
        CharacterMainControl.Main = new CharacterMainControl();
        BossRushUI.Hidden = BossRushUI.Paused = SceneLoader.IsSceneLoading = false;
        NPCInteractionGroupHelper.InView = null;
        DialogueActorFactory.Present.Clear();
        DialogueActorFactory.Created.Clear();
    }

    private static void Main(string[] args)
    {
        L10n.Chinese = true;
        SpeaksAfterThePageCloses();
        KeepsOrderAndDropsTheStaleAccept();
        EscapeSkipsTheRest();
        DangerAndDistanceStopIt();
        OthersGoFirst();
        SomeoneElsesPage();
        WhoSpeaks();
        TurnsToThePlayer();
        FailureStaysQuiet();
        Pages();
        RealLines(args[0]);
        Reset();
        Console.WriteLine("PASS QuestReplies (" + checks + " assertions)");
    }

    private static void SpeaksAfterThePageCloses()
    {
        Reset();
        var actor = new DuckovDialogueActor();
        int start = DialogueTree.ShownText.Count;
        Open(Person(5911, actor));
        replies.Add(590224, "叮当先把炉子烧起来等你。", false);
        for (int i = 0; i < 20; i++) Frame();
        Check(!Talking && SpokenSince(start).Length == 0, "任务页开着时一声不吭，不和官方界面抢输入");
        Close();
        BossRushUI.Paused = true; Frame();
        Check(!Talking, "暂停菜单盖着时先不说");
        BossRushUI.Paused = false; Frame();
        Check(Talking && DialogueManager.IsDialogueActiveFor(actor) && InputManager.Disabled, "关页后由本人开口，输入归对话");
        Check(SpokenSince(start).SequenceEqual(new[] { "叮当先把炉子烧起来等你。" }), "说的就是那一句");
        Frame(); Frame();
        Check(SpokenSince(start).Length == 1, "同一句不会每帧再开一次");
        Confirm(); Frame();
        Check(!Talking && !InputManager.Disabled && UIInputManager.Listeners == 0, "说完交还输入和 Esc");
        for (int i = 0; i < 5; i++) Frame();
        Check(SpokenSince(start).Length == 1, "说过就不再说");
    }

    private static void KeepsOrderAndDropsTheStaleAccept()
    {
        Reset();
        int start = DialogueTree.ShownText.Count;
        Open(Person(5911, new DuckovDialogueActor()));
        replies.Add(1, "前一件我收下了，东西都齐，做得不错嘛。", true);
        replies.Add(2, "这一件不急，你慢慢来，路上多看两眼。", false);
        replies.Add(3, "第三件也归你了，记得早点回来找我。", false);
        replies.Add(2, "咦，第二件你身上正好带着，那就结了。", true);
        Close(); Frame();
        for (int i = 0; i < 5 && Talking; i++) Confirm();
        Check(SpokenSince(start).SequenceEqual(new[] { "前一件我收下了，东西都齐，做得不错嘛。", "第三件也归你了，记得早点回来找我。", "咦，第二件你身上正好带着，那就结了。" }),
            "按先后说；接了当场就交的那条，不再说「等你」");
        Check(!Talking, "说完收场");
    }

    private static void EscapeSkipsTheRest()
    {
        Reset();
        int start = DialogueTree.ShownText.Count;
        Open(Person(5911, new DuckovDialogueActor()));
        replies.Add(1, "第一句话要说够长，才会单独占住一屏的位置。", true);
        replies.Add(2, "第二句话也要说够长，才会单独占住一屏的位置。", false);
        Check(!UIInputManager.Escape(), "还没开口时 Esc 归官方任务页");
        Close(); Frame();
        Check(Talking && UIInputManager.Escape(), "说话时 Esc 由这段对话收下，不会顺带弹出暂停菜单");
        UniTask.Pump(); Frame();
        Check(!Talking && !InputManager.Disabled && SpokenSince(start).Length == 1, "剩下的一并跳过");
        for (int i = 0; i < 5; i++) Frame();
        Check(SpokenSince(start).Length == 1 && !UIInputManager.Escape(), "跳过后不会再冒出来，Esc 也还回去了");
    }

    private static void DangerAndDistanceStopIt()
    {
        var reasons = new Dictionary<string, Action<DuckovDialogueActor>>
        {
            { "挨打", a => Me.Health.CurrentHealth -= 5f },
            { "倒下", a => Me.Health.IsDead = true },
            { "主角没了", a => CharacterMainControl.Main = null },
            { "走远", a => Me.transform.position = new UnityEngine.Vector3(9f, 0f, 0f) },
            { "切图", a => SceneLoader.IsSceneLoading = true },
            { "对方停用", a => a.isActiveAndEnabled = false },
            { "对方销毁", a => UnityEngine.Object.Destroy(a) },
        };
        foreach (var reason in reasons)
        {
            Reset();
            var actor = new DuckovDialogueActor();
            int start = DialogueTree.ShownText.Count;
            Open(Person(5911, actor)); replies.Add(1, "这句等着说。", false); Frame();
            reason.Value(actor); Frame(); Close();
            for (int i = 0; i < 4; i++) Frame();
            Check(!Talking && SpokenSince(start).Length == 0, "等着说话时" + reason.Key + "：不说了");
            SceneLoader.IsSceneLoading = false; CharacterMainControl.Main = new CharacterMainControl(); actor.isActiveAndEnabled = true;
            for (int i = 0; i < 4; i++) Frame();
            Check(SpokenSince(start).Length == 0, reason.Key + "之后恢复正常也不补说");

            Reset();
            actor = new DuckovDialogueActor();
            start = DialogueTree.ShownText.Count;
            Open(Person(5911, actor)); replies.Add(1, "这句说到一半。", false); Close(); Frame();
            Check(Talking && InputManager.Disabled, "先开口");
            reason.Value(actor); Frame();
            for (int i = 0; i < 4; i++) Frame();
            Check(!Talking && !InputManager.Disabled && UIInputManager.Listeners == 0, "说到一半" + reason.Key + "：立刻收起，手还给玩家");
        }

        Reset();
        Open(Person(5911, new DuckovDialogueActor())); replies.Add(1, "血慢慢涨回来不算挨打。", false);
        Me.Health.CurrentHealth = 20f; Frame(); Me.Health.CurrentHealth = 30f; Frame(); Close(); Frame();
        Check(Talking, "回血不打断");
        Me.Health.CurrentHealth = 35f; Frame(); Frame();
        Check(Talking, "说话时回血也不打断");
        Me.transform.position = new UnityEngine.Vector3(3f, 0f, 4f); Frame(); Frame();
        Check(Talking, "五米之内还算在跟前");
    }

    private static void OthersGoFirst()
    {
        Reset();
        var other = new DuckovDialogueActor();
        var mine = new DuckovDialogueActor();
        var running = DialogueManager.ShowDialogueSequenceBilingual(other, new[] { new[] { "别人先说", "someone else first" } }).task;
        int start = DialogueTree.ShownText.Count;
        Open(Person(1, mine)); replies.Add(590217, "册子你拿着。", false); Close();
        for (int i = 0; i < 5; i++) Frame();
        Check(DialogueManager.IsDialogueActiveFor(other) && SpokenSince(start).Length == 0, "别人在说话就等着");
        Check(!UIInputManager.Escape(), "等着的时候不抢别人的 Esc");
        Confirm(); running.GetAwaiter().GetResult(); Frame();
        Check(DialogueManager.IsDialogueActiveFor(mine) && SpokenSince(start).SequenceEqual(new[] { "册子你拿着。" }), "别人说完接着说");
    }

    private static void SomeoneElsesPage()
    {
        Reset();
        int start = DialogueTree.ShownText.Count;
        replies.Add(1, "没有任务页，说给谁听。", false);
        for (int i = 0; i < 3; i++) Frame();
        Check(!Talking && SpokenSince(start).Length == 0, "读档重建、演练直接接取：不出声");
        var first = new DuckovDialogueActor();
        var second = new DuckovDialogueActor();
        Open(Person(5911, first)); replies.Add(1, "甲的话。", false);
        Open(Person(5912, second)); replies.Add(2, "乙的话。", false); replies.Add(3, "", false); replies.Add(4, null, true);
        Close(); Frame();
        Check(DialogueManager.IsDialogueActiveFor(second) && SpokenSince(start).SequenceEqual(new[] { "乙的话。" }), "换了人就只说眼前这位的，空话不算话");
    }

    private static void WhoSpeaks()
    {
        Reset();
        var own = new DuckovDialogueActor { Id = "goblin_dingdang" };
        Open(Person(5911, own)); replies.Add(1, "用身上现成的角色。", false); Close(); Frame();
        Check(DialogueManager.IsDialogueActiveFor(own) && DialogueActorFactory.Created.Count == 0, "身上有对话角色就用它，不另建");

        Reset();
        var jeff = Person((int)QuestGiverID.Jeff, null);
        Open(jeff); replies.Add(1, "官方的人。", false); Close(); Frame();
        var made = DialogueActorFactory.Created.Single();
        Check(Talking && made.NameKey == "Character_Jeff" && made.Host == jeff.gameObject && made.Portrait.name == "codex_Character_Jeff",
            "杰夫没有现成角色：在任务入口上补一个，名字取官方任务页的键，立绘取图鉴");

        Reset();
        var qinghe = new QuestGiver { ID = (QuestGiverID)5904, Parents = new object[] { new Resident { NpcId = "sky_qinghe" } } };
        Open(qinghe); replies.Add(1, "还没聊过天的居民。", false); Close(); Frame();
        made = DialogueActorFactory.Created.Single();
        Check(Talking && made.NameKey == "Character_5904" && made.Portrait.name == "skyisland_portrait_sky_qinghe", "居民用自己的名字和立绘");

        Reset();
        Open(new QuestGiver { ID = (QuestGiverID)5914, Parents = new object[] { new Resident { NpcId = "tidegate_zhabo" } } });
        replies.Add(1, "没有立绘也能说。", false); Close(); Frame();
        Check(Talking && DialogueActorFactory.Created.Single().Portrait == null, "没有立绘的人照样开口");

        Reset();
        Open(new QuestGiver { ID = (QuestGiverID)5901 }); replies.Add(1, "委托板不会说话。", false); Close();
        for (int i = 0; i < 3; i++) Frame();
        Check(!Talking && DialogueActorFactory.Created.Count == 0, "任务挂在装置上、人不在场：不出声");

        Reset();
        Open(new QuestGiver { ID = (QuestGiverID)5915 }); replies.Add(1, "末班车不等人。", false); Close(); Frame();
        Check(!Talking, "余响没在台子后头就不出声");
        Reset();
        var yuxiang = DialogueActorFactory.Present["lastshift_yuxiang"] = new DuckovDialogueActor { Id = "lastshift_yuxiang" };
        Open(new QuestGiver { ID = (QuestGiverID)5915 }); replies.Add(1, "末班车不等人。", false); Close(); Frame();
        Check(DialogueManager.IsDialogueActiveFor(yuxiang), "余响的任务挂在检票台上，说话的是她本人");
    }

    private static void TurnsToThePlayer()
    {
        Reset();
        var body = new Resident { NpcId = "goblin_dingdang" };
        Open(Person(5911, new DuckovDialogueActor { Body = body })); replies.Add(1, "转过来说。", false);
        for (int i = 0; i < 3; i++) Frame();
        Check(body.Acts.Count == 0, "任务页开着时不去动他");
        Close(); Frame();
        Check(body.Acts.SequenceEqual(new[] { "start" }), "开口前站住、转向玩家");
        Confirm(); Frame();
        Check(body.Acts.SequenceEqual(new[] { "start", "stay6" }), "说完再站一会儿，只收一次");

        Reset();
        body = new Resident { NpcId = "goblin_dingdang" };
        Open(Person(5911, new DuckovDialogueActor { Body = body })); replies.Add(1, "说到一半挨打。", false); Close(); Frame();
        Me.Health.CurrentHealth -= 3f; Frame(); Frame();
        Check(!Talking && body.Acts.SequenceEqual(new[] { "start", "stay6" }), "被打断也要把他放开，不然他会一直站着");

        Reset();
        var awen = new CourierNPCController();
        Open(Person(5913, new DuckovDialogueActor { Body = awen })); replies.Add(1, "谢啦！我先去理单子。", false); Close(); Frame(); Confirm(); Frame();
        Check(awen.Acts.SequenceEqual(new[] { "face", "talk", "stop" }), "阿稳用他自己的说话动作，不另冒随机气泡");

        Reset();
        body = new Resident { NpcId = "broken", Broken = true };
        Open(Person(5911, new DuckovDialogueActor { Body = body })); replies.Add(1, "转不过来也照说。", false); Close(); Frame();
        Check(Talking, "控制器出错不耽误说话");
        Confirm(); Frame();
        Check(!Talking && !InputManager.Disabled, "出错也照样收干净");
    }

    private static void FailureStaysQuiet()
    {
        Reset();
        var ui = Dialogues.DialogueUI.instance;
        Open(Person(5911, new DuckovDialogueActor())); replies.Add(1, "没有对话界面的图。", false);
        Dialogues.DialogueUI.instance = null; Close();
        for (int i = 0; i < 4; i++) Frame();
        Check(!Talking && !InputManager.Disabled && UIInputManager.Listeners == 0, "场上没有官方对话界面：安静跳过，不报错不锁输入");
        Dialogues.DialogueUI.instance = ui;

        Reset();
        Open(Person(5911, new DuckovDialogueActor())); replies.Add(1, "切图的时候正说着。", false); Close(); Frame();
        Check(Talking, "先开口");
        replies.Clear(); replies.Clear();
        for (int i = 0; i < 4; i++) UniTask.Pump();
        Check(!Talking && !InputManager.Disabled && UIInputManager.Listeners == 0, "切图或卸载时收干净，重复收也没事");
    }

    private static string[] Page(string line)
    {
        var pages = new List<string[]>();
        OfficialQuestReplies.AddPages(pages, line);
        foreach (var page in pages) Check(page.Length == 2 && page[0] == page[1] && page[0].Length > 0, "每屏两个语位同一句，且不为空");
        return pages.Select(p => p[0]).ToArray();
    }

    private static float Width(string text) { return text.Sum(c => c < 0x2E80 ? .45f : 1f); }

    private static void Pages()
    {
        Check(Page("要顶级的！普通的叮当不要。").Length == 1, "两个短句同一屏");
        Check(Page("去吧。路上别受伤，省我的绷带。").Length == 1, "半句并进下一句");
        var three = Page("听说最后那枪正中脑门？痛快。这套沙鹰刺客模组你拿去装上，多转两回手就熟了。哪天丢了，备齐零件上工作台，做法我给你留那儿了。");
        Check(three.Length == 3 && three[1] == "痛快。这套沙鹰刺客模组你拿去装上，多转两回手就熟了。", "长的一段按句分成三屏");
        var english = Page("Go. Don't get hurt on the way. Save me the bandages.");
        Check(english.Length == 1 && english[0] == "Go. Don't get hurt on the way. Save me the bandages.", "英文拼回一屏时句间空一格");
        Check(Page("（他点点头。）").Single() == "（他点点头。）", "动作描写原样");
        Check(Page("一整句特别特别特别特别特别特别特别特别特别特别特别特别特别特别长也不在中间断开。").Length == 1, "单独一句超长也整句照放");
        Check(Page("").Length == 0, "空话没有屏");
    }

    /// <summary>所有写好的接取 / 交付台词逐条过一遍分屏：一字不少、单屏不超、不碎成一堆。</summary>
    private static void RealLines(string file)
    {
        string[] lines = File.ReadAllLines(file, Encoding.UTF8).Where(l => l.Length > 0).ToArray();
        Check(lines.Length >= 340, "真实台词条数 " + lines.Length);
        int most = 0;
        foreach (string line in lines)
        {
            string[] pages = Page(line);
            Check(pages.Length > 0 && string.Concat(pages).Replace(" ", "") == line.Replace(" ", ""), "一字不少：" + line);
            foreach (string page in pages)
                if (Width(page) > 28.001f)
                    Check(SkyIslandResidentDialogue.Split(page).Length == 1, "超宽的只能是单独一句：" + page);
            most = Math.Max(most, pages.Length);
        }
        Check(most <= 6, "一条话最多六屏，实际 " + most);
        Console.WriteLine("real lines=" + lines.Length + " most pages=" + most);
    }

    private sealed class Resident : INPCController
    {
        public string NpcId { get; set; }
        public UnityEngine.Transform NpcTransform { get { return null; } }
        internal readonly List<string> Acts = new List<string>();
        internal bool Broken;
        public void StartDialogue() { if (Broken) throw new InvalidOperationException("controller"); Acts.Add("start"); }
        public void EndDialogueWithStay(float stayDuration, bool showFarewell = false)
        { if (Broken) throw new InvalidOperationException("controller"); Acts.Add("stay" + stayDuration + (showFarewell ? "+farewell" : "")); }
        public void ShowLoveHeartBubble() { }
        public void ShowBrokenHeartBubble() { }
    }
}
