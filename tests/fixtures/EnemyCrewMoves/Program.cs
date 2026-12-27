using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using BossRush;

internal static class Program
{
    internal static bool Valid = true;
    private const float Step = 1f / 60f;
    private static int checks;
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message + "  t=" + Time.time.ToString("F2")); checks++; }

    // ---------------- 一场戏 ----------------
    private static LastShiftEnemies yard;
    private static CharacterMainControl player;

    private static CharacterMainControl Duck(string name, float x, float z)
    {
        var go = new GameObject(name);
        var c = go.AddComponent<CharacterMainControl>();
        go.transform.SetParent(yard.Root, false);
        go.transform.position = new Vector3(x, 0f, z);
        var model = new GameObject("model"); model.transform.SetParent(go.transform, false);
        c.characterModel = model.AddComponent<CharacterModel>();
        c.mainDamageReceiver = go.AddComponent<DamageReceiver>(); c.mainDamageReceiver.Owner = c;
        c.characterPreset = new CharacterRandomPreset();
        return c;
    }

    private static LastShiftEnemies.Guard Man(string name, LastShiftPost post, float x, float z)
    {
        CharacterMainControl c = Duck(name, x, z);
        var brain = new GameObject("ai"); brain.transform.SetParent(c.transform, false);
        var ai = brain.AddComponent<AICharacterController>(); ai.Body = c;
        brain.AddComponent<AI_PathControl>();
        c.Hold(true);
        var g = new LastShiftEnemies.Guard { Character = c, Ai = ai, Post = post, Id = name };
        yard.guards.Add(g);
        return g;
    }

    private static void Stage()
    {
        // 上一场照离图的方式收走：人在出招中途也不许报错、不许留下东西。
        if (yard != null) { UnityEngine.Object.Destroy(yard.Root.gameObject); Check(GameObject.All.All(g => g.dead), "left behind after the raid: " + string.Join(",", GameObject.All.Where(g => !g.dead).Select(g => g.name))); GameObject.All.Clear(); }
        Time.time += 100f; Valid = true; Physics.WallX = Physics.CoverX = float.NaN;
        BossAIController.Held = BossAIController.Cleaned = 0; Debug.Warnings.Clear(); ModBehaviour.Dev.Clear(); EnemyStrikeMark.Quiet();
        yard = new LastShiftEnemies(); yard.Open();
        player = Duck("player", 6f, 0f); player.Team = Teams.player; CharacterMainControl.Main = player;
    }

    private static void Run(float seconds, Action each = null)
    {
        for (float left = seconds; left > 1e-4f; left -= Step)
        {
            Time.time += Step; Time.deltaTime = Step;
            foreach (GameObject go in GameObject.All.ToArray())
            {
                if (go.dead || !go.activeInHierarchy) continue;
                foreach (Component c in go.components.ToArray())
                {
                    var mono = c as MonoBehaviour;
                    if (mono == null || mono.dead || !mono.enabled) continue;
                    var legs = mono as AI_PathControl;
                    if (legs != null) legs.GetComponent<AICharacterController>().Walk(4f); else mono.Send("Update");
                }
            }
            GameObject.All.RemoveAll(g => g.dead);
            if (each != null) each();
        }
    }

    private static T Get<T>(object from, string field) { return (T)from.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(from); }
    private static string Phase(LastShiftSpiker s) { return Get<object>(s, "phase").ToString(); }
    private static LastShiftSledge[] Sledges() { return GameObject.All.Where(g => !g.dead).Select(g => g.GetComponent<LastShiftSledge>()).Where(s => s != null).ToArray(); }

    private static LastShiftSpiker Spiker(string name, out LastShiftEnemies.Guard g, float x = 0f)
    {
        g = Man(name, LastShiftPost.Spiker, x, 0f); yard.Bind(g);
        return g.Character.GetComponent<LastShiftSpiker>();
    }

    private static void Until(LastShiftSpiker s, string phase, float limit)
    {
        for (float t = 0f; t < limit && Phase(s) != phase; t += Step) Run(Step);
        Check(Phase(s) == phase, "spiker never reached " + phase + ", still " + Phase(s));
    }

    // ---------------- 道钉工 ----------------
    private static void SpikerCases()
    {
        LastShiftEnemies.Guard g;
        Stage(); LastShiftSpiker s = Spiker("a", out g); EnemyStrikeMark mark = yard.Marks.Marks[0];
        int casts = Physics.Casts; Run(3f);
        Check(mark.Lanes == 0 && Physics.Casts == casts, "threw at someone he never saw, or paid for a ray while idle");
        g.Ai.searchedEnemy = player.mainDamageReceiver; Physics.WallX = 3f; Run(3f);
        Check(mark.Lanes == 0, "threw through a wall");
        Physics.WallX = float.NaN; Physics.CoverX = 4f; Run(3f);
        Check(mark.Lanes == 0, "threw although the cover stops the hammer short of the player");
        Physics.CoverX = float.NaN; player.transform.position = new Vector3(2f, 0f, 0f); Run(3f);
        Check(mark.Lanes == 0, "threw at arm's length instead of using the plain swing");
        player.transform.position = new Vector3(6f, 0f, 0f);

        // 站着不动：预警走满、挨一下、只挨一下。
        Until(s, "Windup", 1f); float opened = Time.time;
        Check(mark.Telegraph && Math.Abs(mark.Length - (LastShiftSpiker.Reach - .5f)) < .01f && Math.Abs(mark.Half - LastShiftSpiker.HalfWidth) < .001f, "the painted lane is not the lane that hits");
        Check(!g.Ai.enabled && BossAIController.Held == 1 && g.Character.CurrentHoldItemAgent != null, "not held still with the hammer in hand");
        g.Ai.enabled = true; Run(Step); Check(!g.Ai.enabled, "a squad wake-up lets the AI walk off mid-swing");
        Run(LastShiftSpiker.Windup - (Time.time - opened) - .05f);
        Check(player.Health.Hits.Count == 0 && mark.Strikes == 0, "hit before the warning ran out");
        Until(s, "Throw", .2f);
        Check(Sledges().Length == 1 && g.Character.CurrentHoldItemAgent == null && mark.Strikes == 1, "the hammer did not leave his hands");
        LastShiftSledge sledge = Sledges()[0]; float thrown = Time.time; Vector3 last = sledge.transform.position;
        float hitAt = 0f; bool forwardOnly = true;
        Run(LastShiftSpiker.Flight + .05f, () =>
        {
            if (hitAt == 0f && player.Health.Hits.Count > 0) hitAt = Time.time;
            if (sledge.transform.position.x < last.x - 1e-3f) forwardOnly = false; last = sledge.transform.position;
        });
        Check(player.Health.Hits.Count == 1 && Math.Abs(player.Health.Hits[0].damageValue - 26f) < .01f && player.Health.Hits[0].from == g.Character, "standing in the lane should cost exactly one 26");
        Check(hitAt - thrown > .22f && hitAt - thrown < .4f, "the hit is not on the beat of the flying hammer: " + (hitAt - thrown));
        Check(EnemyStrikeMark.Crashes == 1 && BestiaryHitFx.Shakes == 1 && EnemyStrikeMark.Cues.Count == 2, "a throw is one swing and one thud, got " + string.Join("|", EnemyStrikeMark.Cues));
        Check(forwardOnly && Math.Abs(sledge.Spot.x - (LastShiftSpiker.Reach - .35f)) < .02f && sledge.Spot.y == 0f, "the hammer flew to the wrong place " + sledge.Spot);
        // 扎住的样子：锤头那端在地面以下一点，另一端朝上、歪向来路。
        Transform copy = sledge.transform.children[0]; Vector3 grip = copy.TransformPoint(Vector3.zero), head = copy.TransformPoint(new Vector3(0f, .73f, 0f));
        Check(head.y < -.05f && head.y > -.25f && grip.y > .4f && grip.x < head.x - .1f, "planted pose is off: head " + head + " grip " + grip);

        // 捡锤：两手空空跑过去，拔出来才又有武器；一路上别人叫不动他。
        Until(s, "Fetch", 1f); Run(Step);
        Check(g.Ai.noticed && Time.time - g.Ai.NoticedAt < .1f && g.Character.Running, "looks idle to the squad while fetching");
        bool armedEarly = false; Run(.5f, () => { if (g.Character.CurrentHoldItemAgent != null) armedEarly = true; });
        Check(!armedEarly && !g.Ai.enabled && g.Character.transform.position.x > 1f, "not running for the hammer empty-handed");
        Until(s, "Pull", 5f);
        Check(Sledges().Length == 0 && g.Character.CurrentHoldItemAgent != null && !g.Character.Running && !g.Ai.GetComponent<AI_PathControl>().enabled, "did not take the hammer back");
        Until(s, "Idle", 1f);
        Check(g.Ai.enabled && g.Ai.GetComponent<AI_PathControl>().enabled && BossAIController.Held == 0 && g.Ai.searchedEnemy == player.mainDamageReceiver, "AI was not handed back");
        Check(Quaternion.Angle(g.Character.characterModel.transform.localRotation, Quaternion.identity) < .1f, "left leaning over");
        int lanes = mark.Lanes + yard.Marks.Marks[1].Lanes; player.transform.position = g.Character.transform.position + new Vector3(6f, 0f, 0f); Run(8.5f);
        Check(mark.Lanes + yard.Marks.Marks[1].Lanes == lanes, "cooldown ignored"); Run(1.5f);
        Check(mark.Lanes + yard.Marks.Marks[1].Lanes == lanes + 1, "never throws again");

        // 来回探头：丢了人再认上不清冷却，冷却走完照常再扔。
        player.Dashing = true; Until(s, "Idle", 9f); lanes = mark.Lanes + yard.Marks.Marks[1].Lanes;
        for (int i = 0; i < 4; i++) { g.Ai.searchedEnemy = null; Run(.4f); g.Ai.searchedEnemy = player.mainDamageReceiver; player.transform.position = g.Character.transform.position + new Vector3(6f, 0f, 0f); Run(1.6f); }
        Check(mark.Lanes + yard.Marks.Marks[1].Lanes == lanes, "peeking in and out wipes the cooldown"); Run(2f);
        Check(mark.Lanes + yard.Marks.Marks[1].Lanes == lanes + 1, "never throws again after losing sight once");

        // 侧移、翻滚、出手之后躲到掩体后面都躲得掉；踩在道外 1 米不挨。
        foreach (string dodge in new[] { "side", "dash", "cover" })
        {
            Stage(); s = Spiker("d", out g); g.Ai.searchedEnemy = player.mainDamageReceiver; Until(s, "Throw", 4f);
            if (dodge == "side") player.transform.position = new Vector3(6f, 0f, 1f); else if (dodge == "dash") player.Dashing = true; else Physics.WallX = 4f;
            Run(1f); Check(player.Health.Hits.Count == 0, "dodging by " + dodge + " does not work");
        }
        // 墙在身后不算掩体。
        Stage(); s = Spiker("d", out g); g.Ai.searchedEnemy = player.mainDamageReceiver; Until(s, "Throw", 4f); Physics.WallX = 7f;
        Run(1f); Check(player.Health.Hits.Count == 1, "a wall behind the player stopped the hammer");

        // 走不到：六秒作罢，锤子留几秒再沉掉，人自己恢复。
        Stage(); s = Spiker("e", out g); g.Ai.searchedEnemy = player.mainDamageReceiver; Until(s, "Fetch", 4f); g.Ai.Blocked = true; Run(5.8f);
        Check(Phase(s) == "Fetch" && g.Ai.Moves > 5, "gave up too early or never asked for a new path"); Run(.4f);
        Check(Phase(s) == "Idle" && g.Ai.enabled && BossAIController.Held == 0 && !g.Character.Running && Sledges().Length == 1, "did not give up cleanly");
        Run(3f); Check(Sledges().Length == 1, "the hammer vanished at once"); Run(3f); Check(Sledges().Length == 0, "the abandoned hammer never goes away");

        // 四个阶段里倒下、被整只停用：都收干净。
        foreach (string phase in new[] { "Windup", "Throw", "Fetch", "Pull" })
            foreach (bool dies in new[] { true, false })
            {
                Stage(); s = Spiker("f", out g); mark = yard.Marks.Marks[0]; g.Ai.searchedEnemy = player.mainDamageReceiver; player.Dashing = true; Until(s, phase, 9f); string tag = (dies ? "dead in " : "parked in ") + phase;
                if (dies) { g.Character.Health.IsDead = true; Run(Step); Check(BossAIController.Cleaned == 1, tag + ": hold not written off"); }
                else { g.Character.gameObject.SetActive(false); Check(g.Ai.enabled, tag + ": AI stays off"); }
                Check(Phase(s) == "Idle" && BossAIController.Held == 0 && !mark.Telegraph, tag + ": leftovers");
                Check(mark.Withdraws == (phase == "Windup" ? 1 : 0), tag + ": warning not withdrawn");
                Run(7f); Check(Sledges().Length == 0 && Debug.Warnings.Count == 0, tag + ": hammer left behind or complaints " + string.Join("|", Debug.Warnings));
                if (!dies) { g.Character.gameObject.SetActive(true); g.Ai.searchedEnemy = player.mainDamageReceiver; player.transform.position = g.Character.transform.position + new Vector3(5f, 0f, 0f); Until(s, "Windup", 8f); }
            }

        // 预警还回池子之后被另一个人借走：前一个人倒下不许把它收掉。
        Stage(); LastShiftEnemies.Guard h; s = Spiker("g", out g); LastShiftSpiker other = Spiker("h", out h); mark = yard.Marks.Marks[0]; player.Dashing = true;
        g.Ai.searchedEnemy = player.mainDamageReceiver; Until(s, "Fetch", 4f); g.Ai.Blocked = true; yard.Marks.Marks[1].Telegraph = true; Run(2.2f);
        h.Ai.searchedEnemy = player.mainDamageReceiver; Until(other, "Windup", 2f); Check(mark.Telegraph && Phase(s) == "Fetch", "staging: the second man should hold the first mark");
        g.Character.Health.IsDead = true; Run(Step * 2f); Check(mark.Telegraph && mark.Withdraws == 0 && Phase(other) == "Windup", "a dying man wiped someone else's warning");

        // 预警画不出、手持件没网格：前者不出手，后者当一锤砸完就收。
        Stage(); yard.Marks.Broken = true; s = Spiker("i", out g); g.Ai.searchedEnemy = player.mainDamageReceiver; Run(5f);
        Check(BossAIController.Held == 0 && player.Health.Hits.Count == 0, "attacked without a warning");
        Stage(); s = Spiker("j", out g); g.Character.NoMesh = true; g.Ai.searchedEnemy = player.mainDamageReceiver; Until(s, "Throw", 4f); Run(1.2f);
        Check(Phase(s) == "Idle" && Sledges().Length == 0 && g.Character.CurrentHoldItemAgent != null && player.Health.Hits.Count == 1 && EnemyStrikeMark.Crashes == 1 && g.Ai.enabled, "the fallback slam broke");
        Valid = false; Run(12f); Check(player.Health.Hits.Count == 1, "attacks after the raid closed");
    }

    // 手上那一下还没抡完，官方不让换手持：先不起手，抡完再起，蓄力时手里得有锤。
    // 锤子飞到一半他倒了：照原来的快慢飞完，不许一下跳到头。
    private static void SpikerEdgeCases()
    {
        LastShiftEnemies.Guard g;
        Stage(); LastShiftSpiker s = Spiker("busy", out g); EnemyStrikeMark mark = yard.Marks.Marks[0];
        g.Ai.searchedEnemy = player.mainDamageReceiver; g.Character.Busy = true; Run(3f);
        Check(mark.Lanes == 0 && Phase(s) == "Idle", "opened in the middle of a plain swing");
        g.Character.Busy = false; Until(s, "Windup", 1f); Check(g.Character.CurrentHoldItemAgent != null, "winding up with empty hands");

        // 认上人先愣一拍；丢了再认上，这一拍重新算。
        Stage(); s = Spiker("first", out g); mark = yard.Marks.Marks[0]; g.Ai.searchedEnemy = player.mainDamageReceiver; Run(1f);
        Check(mark.Lanes == 0 && Phase(s) == "Idle", "throws the moment he sees you"); Until(s, "Windup", .4f);
        Stage(); s = Spiker("again", out g); mark = yard.Marks.Marks[0]; g.Ai.searchedEnemy = player.mainDamageReceiver; Run(.8f); g.Ai.searchedEnemy = null; Run(.4f); g.Ai.searchedEnemy = player.mainDamageReceiver; Run(1f);
        Check(mark.Lanes == 0 && Phase(s) == "Idle", "no beat after finding you again"); Until(s, "Windup", .4f);

        // 出手以后蹲到六十厘米高的矮掩体后面，锤子够不着。
        Stage(); s = Spiker("low", out g); g.Ai.searchedEnemy = player.mainDamageReceiver; Until(s, "Throw", 4f); Physics.CoverX = 4f; Run(1f);
        Check(player.Health.Hits.Count == 0, "a low cover does not stop the hammer");

        Stage(); s = Spiker("falls", out g); g.Ai.searchedEnemy = player.mainDamageReceiver; Until(s, "Throw", 4f); Run(LastShiftSpiker.Flight * .4f);
        LastShiftSledge sledge = Sledges()[0]; g.Character.Health.IsDead = true; Vector3 last = sledge.transform.position; float stride = 0f; int thuds = EnemyStrikeMark.Crashes;
        Run(LastShiftSpiker.Flight, () => { stride = Math.Max(stride, (sledge.transform.position - last).magnitude); last = sledge.transform.position; });
        Check(stride < LastShiftSpiker.Reach / LastShiftSpiker.Flight * Step * 2f, "the hammer jumps when he falls: " + stride + " m in one frame");
        Check(Math.Abs(last.x - sledge.Spot.x) < .01f, "the hammer never lands after he falls, stops at " + last);
        Check(EnemyStrikeMark.Crashes == thuds + 1 && player.Health.Hits.Count == 0, "the orphaned hammer lands without a thud, or still hurts");
        Run(6f); Check(Sledges().Length == 0 && Debug.Warnings.Count == 0 && EnemyStrikeMark.Crashes == thuds + 1, "the orphaned hammer stays forever, or thuds twice");
    }

    // ---------------- 轨检机 ----------------
    // ---------------- 选角：流动岗换谁、同岗穿哪一身 ----------------
    private static void CastingCases()
    {
        Stage(); Check(BossAIController.Held == 0, "staging");
        Func<LastShiftPost, string, LastShiftPost> seat = (post, duty) => yard.Seat(post, duty);
        string row = ""; for (int i = 0; i < 8; i++) row += seat(LastShiftPost.Walker, null) == LastShiftPost.Spiker ? "S" : ".";
        Check(row == ".S...S..", "one roaming walker in four should be a spike driver, got " + row);
        Stage(); for (int i = 0; i < 11; i++) Check(seat(LastShiftPost.Walker, "post") == LastShiftPost.Walker && seat(LastShiftPost.Escort, null) == LastShiftPost.Escort, "a fixed post or an escort was traded");
        Check(seat(LastShiftPost.Inspector, null) == LastShiftPost.Inspector && seat(LastShiftPost.Inspector, null) == LastShiftPost.Crawler, "fixed posts eat up the roaming seats");
        // 同一种场上只走一名：活着的、正在刷的、排着队的都算；守货岗那几名不算；倒下就空出来。
        foreach (string held in new[] { "alive", "spawning", "queued", "dead", "squad" })
        {
            Stage(); var other = Man("other", LastShiftPost.Spiker, 90f, 0f);
            if (held == "spawning") { other.Character = null; other.Spawning = true; }
            else if (held == "queued") { yard.guards.Remove(other); yard.queue.Add(other); }
            else if (held == "dead") other.Character.Health.IsDead = true;
            else if (held == "squad") other.Duty = "squad:x";
            seat(LastShiftPost.Walker, null); bool traded = seat(LastShiftPost.Walker, null) == LastShiftPost.Spiker;
            Check(traded == (held == "dead" || held == "squad"), "a second spike driver on the same line: " + held + " -> " + traded);
            seat(LastShiftPost.Walker, null); seat(LastShiftPost.Walker, null); seat(LastShiftPost.Inspector, null);
            Check(seat(LastShiftPost.Inspector, null) == LastShiftPost.Crawler, "one shape blocks the other: " + held);
        }
        // 打扮：一屏以内同岗不重样，编号怎么连、谁先来都一样；倒下的不占；隔得远可以重样，但先挑穿的人少的。
        var rnd = new System.Random(20261225);
        for (int trial = 0; trial < 300; trial++)
        {
            Stage(); LastShiftPost post = trial % 3 == 0 ? LastShiftPost.Spiker : trial % 3 == 1 ? LastShiftPost.Walker : LastShiftPost.Escort; int sets = LastShiftEnemyIdentity.Wears(post);
            for (int i = 0; i < 9; i++) { var far = Man("far" + i, post, 200f + i * 60f, 0f); far.Index = rnd.Next(100); yard.Wear(far); }
            var seen = new HashSet<int>();
            for (int i = 0; i < sets; i++) { var g = Man("g" + i, post, (float)rnd.NextDouble() * 28f, 0f); g.Index = rnd.Next(100) - 50; Check(seen.Add(yard.Wear(g)) && g.Wear >= 0 && g.Wear < sets, "two of the same post on one screen dress alike, trial " + trial); }
        }
        Stage(); var one = Man("one", LastShiftPost.Walker, 0f, 0f); one.Index = 2; Check(yard.Wear(one) == 2, "the first man should wear the outfit of his number");
        var two = Man("two", LastShiftPost.Walker, 80f, 0f); two.Index = 6; Check(yard.Wear(two) == 3, "repeats an outfit although others are free");
        one.Character.Health.IsDead = true; var heir = Man("heir", LastShiftPost.Walker, 0f, 0f); heir.Index = 2; Check(yard.Wear(heir) == 2, "a dead man keeps his outfit reserved");
        var inspector = Man("inspector", LastShiftPost.Inspector, 0f, 0f); inspector.Index = 2; Check(yard.Wear(inspector) == 2, "another post's outfits count against this one");
    }

    private static LastShiftEnemies.Guard Machine(string name, float x) { var g = Man(name, LastShiftPost.Crawler, x, 0f); yard.Bind(g); g.Ai.searchedEnemy = player.mainDamageReceiver; return g; }

    private static void CrawlerCases()
    {
        Stage(); LastShiftEnemies.Guard m = Machine("m", 0f); BestiaryAbilityFx.Puffs = BestiaryAbilityFx.Emitters = 0;
        m.Character.Health.CurrentHealth = 61f; Run(2f); Check(BestiaryAbilityFx.Puffs == 0 && m.Character.Team == Teams.scav, "shorted out above sixty percent");
        m.Ai.enabled = false; m.Character.Health.CurrentHealth = 50f; Run(2f); Check(BestiaryAbilityFx.Puffs == 0, "a frozen machine shorted out"); m.Ai.enabled = true;
        Run(.4f); Check(BossAIController.Held == 1 && BestiaryAbilityFx.Puffs >= 1 && m.Character.CurrentHoldItemAgent != null && m.Character.Team == Teams.scav, "no warning twitch, or the gun vanished");
        Run(.75f); Check(m.Character.Team == Teams.lab && BossAIController.Held == 0 && m.Ai.enabled && BestiaryAbilityFx.Emitters == 1, "did not go haywire after the twitch");
        Check(EnemyStrikeMark.Cues.Count == 2 && Math.Abs(EnemyStrikeMark.Buzzing - .9f) < .001f, "one zap, and a crackle that lasts exactly as long as the twitch; got " + string.Join("|", EnemyStrikeMark.Cues) + " for " + EnemyStrikeMark.Buzzing);
        Check(m.Ai.searchedEnemy == player.mainDamageReceiver && yard.Barks.Count == 0, "alone it should keep fighting the player");
        Check(m.Character.characterPreset.aiCombatFactor == .5f, "a broken machine hits the escorts at full strength");
        Check(Quaternion.Angle(m.Character.characterModel.transform.localRotation, Quaternion.identity) < .1f, "left crooked");
        int puffs = BestiaryAbilityFx.Puffs; Run(3f); Check(BestiaryAbilityFx.Puffs > puffs + 1 && BestiaryAbilityFx.Puffs < puffs + 8, "sparks missing or spamming");
        m.Character.Hidden = true; Run(.3f); puffs = BestiaryAbilityFx.Puffs; int shows = BestiaryFxShared.Shows; Run(4f); Check(!BestiaryFxShared.Shown && BestiaryAbilityFx.Puffs == puffs && BestiaryFxShared.Shows == shows, "gives itself away behind a wall, or toggles the smoke every look");
        m.Character.Hidden = false; Run(.3f); Check(BestiaryFxShared.Shown, "smoke never comes back");
        m.Character.Health.CurrentHealth = 5f; Run(3f); Check(Debug.Lines.Count(l => l.Contains("CRAWLER_HAYWIRE id=m ")) == 1, "shorted out twice");

        // 换队后咬谁：最近两名看得见、醒着的押运；押运长、冻着的、停用的、墙后的不算。
        Stage(); m = Machine("m2", 0f); m.Lured = true; m.BellUntil = 99f; m.GoalKey = 7;
        var boss = Man("boss", LastShiftPost.Escort, 1f, 1f); boss.Boss = true; var frozen = Man("frozen", LastShiftPost.Walker, 1.5f, 1f); frozen.Frozen = true;
        var parked = Man("parked", LastShiftPost.Walker, 1.6f, 1f); parked.Suspended = true; var third = Man("third", LastShiftPost.Walker, 9f, 0f); var near = Man("near", LastShiftPost.Escort, 3f, 0f);
        var second = Man("second", LastShiftPost.Spiker, 5f, 0f); var walled = Man("walled", LastShiftPost.Walker, -2f, 0f); Physics.WallX = -1f;
        m.Character.Health.CurrentHealth = 40f; Run(1.4f);
        Check(m.Ai.searchedEnemy == near.Character.mainDamageReceiver, "bit " + (m.Ai.searchedEnemy == null ? "nobody" : m.Ai.searchedEnemy.name) + " instead of the nearest escort");
        Check(near.Ai.searchedEnemy == m.Character.mainDamageReceiver && second.Ai.searchedEnemy == m.Character.mainDamageReceiver && near.Ai.noticed, "the two nearest do not turn on it");
        Check(third.Ai.searchedEnemy == null && boss.Ai.searchedEnemy == null && frozen.Ai.searchedEnemy == null && parked.Ai.searchedEnemy == null && walled.Ai.searchedEnemy == null, "someone turned who should not have");
        Check(yard.Barks.Count == 1 && yard.Barks[0].StartsWith("near:"), "nobody calls it out"); Check(yard.Ignores(m) && !yard.Ignores(near), "leaders can still order the machine about");
        Check(!m.Lured && m.BellUntil < 0f && m.GoalKey == 0, "it still runs the errand it was sent on before it shorted");
        // 旁边两台都是机器：没人喊。
        Stage(); m = Machine("m6", 0f); Machine("left", 3f); Machine("right", 5f); m.Character.Health.CurrentHealth = 40f; Run(1.4f);
        Check(yard.Barks.Count == 0, "one machine calls out another");
        // 只有另一台机器在旁边：照样互咬，但机器不会喊话。
        Stage(); m = Machine("m3", 0f); var twin = Machine("twin", 3f); m.Character.Health.CurrentHealth = 40f; Run(1.4f);
        Check(m.Ai.searchedEnemy == twin.Character.mainDamageReceiver && yard.Barks.Count == 0, "a machine talked");

        // 抽到一半：倒下就算了；整只停用回来要重抽，不会没抽就疯。
        Stage(); m = Machine("m4", 0f); m.Character.Health.CurrentHealth = 40f; Run(.6f); m.Character.Health.IsDead = true; Run(2f);
        Check(m.Character.Team == Teams.scav && BossAIController.Held == 0 && BossAIController.Cleaned == 1, "a dead machine went haywire");
        Stage(); m = Machine("m5", 0f); m.Character.Health.CurrentHealth = 40f; Run(.6f); m.Character.gameObject.SetActive(false);
        Check(BossAIController.Held == 0 && m.Ai.enabled, "parked machine left on hold"); Run(1f); m.Character.gameObject.SetActive(true); Run(.35f);
        Check(m.Character.Team == Teams.scav && BossAIController.Held == 1, "went haywire without a warning after coming back"); Run(1f); Check(m.Character.Team == Teams.lab, "never recovers its short circuit");
    }

    // ---------------- 扛砂工 ----------------
    private static CharacterMainControl Hauler(TidegateTide tide, out AICharacterController ai, bool sack = true)
    {
        var g = Man("hauler", LastShiftPost.Walker, 0f, 0f); ai = g.Ai; ai.searchedEnemy = player.mainDamageReceiver;
        var back = new GameObject("Backpack"); back.transform.SetParent(g.Character.characterModel.transform, false); back.transform.localPosition = new Vector3(0f, .7f, -.3f);
        if (sack)
        {
            var worn = new GameObject(BestiaryProps.InstancePrefix + "mw_cement_sack"); worn.transform.SetParent(back.transform, false);
            var content = new GameObject("Content"); content.transform.SetParent(worn.transform, false); content.AddComponent<MeshFilter>().sharedMesh = new Mesh(); content.AddComponent<MeshRenderer>();
        }
        TidegateEnemyActors.Equip(g.Character, tide);
        return g.Character;
    }

    private static TidegateSandbag Bag() { return GameObject.All.Where(g => !g.dead).Select(g => g.GetComponent<TidegateSandbag>()).FirstOrDefault(b => b != null); }

    private static void HaulerCases()
    {
        Stage(); AICharacterController ai; int leases = BestiaryBodyAssets.Leases; CharacterMainControl c = Hauler(new TidegateTide(), out ai);
        Func<bool> loaded = () => Math.Abs(c.Speed["WalkSpeed"] + .25f) < 1e-4f && Math.Abs(c.Speed["RunSpeed"] + .25f) < 1e-4f;
        Check(loaded(), "the sack does not slow him"); player.Gun = null; Run(.5f); player.Gun = new ItemAgent_Gun(); Run(1f); Check(loaded() && Bag() == null, "dropped it although nobody is reloading");
        player.Gun.Reloading = true;
        ai.searchedEnemy = null; Run(.5f); Check(loaded(), "reads the reload of someone he has not noticed"); ai.searchedEnemy = player.mainDamageReceiver;
        ai.enabled = false; Run(.5f); Check(loaded(), "reads the reload while parked"); ai.enabled = true;
        Physics.WallX = 3f; Run(.5f); Check(loaded(), "sees through the wall"); Physics.WallX = float.NaN;
        player.transform.position = new Vector3(15f, 0f, 0f); Run(.5f); Check(loaded(), "sees too far"); player.transform.position = new Vector3(9f, 0f, 0f);
        Duckov.UI.DialogueBubbles.DialogueBubblesManager.Said.Clear(); BestiaryAbilityFx.Splashes.Clear(); Run(.15f);
        Check(Math.Abs(c.Speed["WalkSpeed"]) < 1e-4f && Math.Abs(c.Speed["RunSpeed"]) < 1e-4f && Bag() != null && !c.GetComponent<TidegateHauler>().enabled, "saw the reload and kept the sack");
        Check(c.characterModel.transform.Find("Backpack").children.Count == 0 && BestiaryBodyAssets.Leases == leases + 1 && Duckov.UI.DialogueBubbles.DialogueBubblesManager.Said.Count == 1, "the sack is in two places, or he says nothing");
        TidegateSandbag bag = Bag(); Check(bag.transform.children[0].gameObject.layer == 0 && bag.transform.position.y > .5f, "the thrown sack starts in the wrong place " + bag.transform.position);
        Run(.5f); Check(BestiaryAbilityFx.Splashes.Count == 1 && BestiaryAbilityFx.Splashes[0] == BestiaryFxStyle.Dust && Math.Abs(bag.transform.position.y - .12f) < .02f && bag.transform.position.magnitude < 1.6f, "landed wrong " + bag.transform.position);
        Run(6f); Check(Bag() != null, "gone too soon"); Run(3.5f); Check(Bag() == null && BestiaryBodyAssets.Leases == leases, "the sack or its lease leaks");
        player.Gun.Reloading = false; Run(.5f); player.Gun.Reloading = true; Run(1f); Check(Duckov.UI.DialogueBubbles.DialogueBubblesManager.Said.Count == 1, "threw a sack he no longer has");

        // 模型缺了照样冲；水里落一片水花；倒下的人不甩。
        Stage(); player.Gun = new ItemAgent_Gun { Reloading = true }; c = Hauler(null, out ai, false); Run(.3f); Check(Math.Abs(c.Speed["RunSpeed"]) < 1e-4f && Bag() == null && Debug.Warnings.Count == 0, "a missing model keeps him slow");
        Stage(); player.Gun = new ItemAgent_Gun { Reloading = true }; BestiaryAbilityFx.Splashes.Clear(); c = Hauler(new TidegateTide { Level = .4f }, out ai); Run(1f); Check(BestiaryAbilityFx.Splashes.Count == 1 && BestiaryAbilityFx.Splashes[0] == BestiaryFxStyle.Water, "dust under water");
        Stage(); player.Gun = new ItemAgent_Gun { Reloading = true }; c = Hauler(new TidegateTide(), out ai); c.Health.IsDead = true; Run(1f); Check(Bag() == null, "a dead man threw his sack");
    }

    private static void SpikerParty()
    {
        Stage();
        LastShiftEnemies.Guard g;
        var s = Spiker("coop", out g);
        var guest = Duck("guest", 6f, 0f);
        guest.Team = Teams.player;
        player.Health.IsDead = true;
        g.Ai.searchedEnemy = guest.mainDamageReceiver;
        BossRushCoop.IsHost = true;
        BossRushCoop.Players.Add(new BossRushCoopPlayer { Character = player });
        BossRushCoop.Players.Add(new BossRushCoopPlayer { Character = guest });
        try
        {
            Until(s, "Windup", 4f);
            var warnings = yard.CaptureHammers();
            Check(warnings != null && warnings.Length == 1 && warnings[0].Length > 6f, "a guest targeted after host death needs the same lane warning");
            var viewer = new LastShiftEnemies();
            BossRushCoop.IsClient = true;
            viewer.ApplyHammers(warnings);
            viewer.ApplyHammers(warnings);
            var first = viewer.Marks.Marks[0];
            Check(first.Telegraph && first.Lanes == 1 && first.Half == LastShiftSpiker.HalfWidth, "repeated snapshots must reuse the guest warning");
            BossRushCoop.IsClient = false;
            Run(LastShiftSpiker.Windup + LastShiftSpiker.Flight + .15f);
            viewer.TickHammerWarnings();
            viewer.TickHammerWarnings();
            Check(!first.Telegraph && first.Strikes == 1, "the guest warning must close even after a lost update");
            Check(player.Health.Hits.Count == 0 && guest.Health.Hits.Count == 1 && CoopCombat.Relays == 1, "hammer must relay exactly once to a living peer");
            UnityEngine.Object.Destroy(viewer.Root.gameObject);
        }
        finally
        {
            BossRushCoop.IsHost = BossRushCoop.IsClient = false;
            BossRushCoop.Players.Clear();
        }
    }

    private static int Main()
    {
        try { SpikerCases(); SpikerEdgeCases(); SpikerParty(); CrawlerCases(); HaulerCases(); CastingCases(); }
        catch (Exception e) { Console.WriteLine("FAIL EnemyCrewMoves: " + e.Message + "\n" + e.StackTrace); return 1; }
        Console.WriteLine("PASS EnemyCrewMoves checks=" + checks);
        return 0;
    }
}
