using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.UI.DialogueBubbles;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Resident
        {
            internal int Number;
            internal Transform Site;
            internal CharacterMainControl Duck;
            internal DuckovDialogueActor Actor;
            internal bool Loading;
            internal float Retry;
            internal int Chain { get { return NpcQuestCatalog.FirstMoonwatchChain + Number; } }
            internal string Label { get { return L10n.T(NpcQuestCatalog.NpcNameZh(Chain), NpcQuestCatalog.NpcNameEn(Chain)); } }
            internal string Key { get { return "Character_" + NpcQuestCatalog.GiverIds[Chain]; } }
            internal string Id { get { return "moonwatch_" + MoonwatchContracts.Residents[Number]; } }
            internal readonly List<GameObject> Options = new List<GameObject>();
            internal readonly List<Func<bool>> Checks = new List<Func<bool>>();

            internal void Release()
            {
                Options.Clear();
                Checks.Clear();
                Actor = null;
                var old = Duck;
                Duck = null;
                if (!old) return;
                DialogueActorFactory.Remove(old.gameObject);
                old.gameObject.SetActive(false);
                DuckNpcSpawner.Despawn(old);
            }
        }

        private readonly List<Resident> villagers = new List<Resident>();
        private readonly CancellationTokenSource village = new CancellationTokenSource();
        private static MoonwatchZones Zones { get { return MoonwatchRuntimeModule.Zones; } }
        private float nextVillage;
        private bool chatting, vetFree;
        private CancellationTokenSource speaking;
        private DuckovDialogueActor speaker;

        private void CancelSpeech(UIInputEventData input)
        {
            if (input == null || input.Used || !speaker || !DialogueManager.IsDialogueActiveFor(speaker)) return;
            input.Use();
            speaking?.Cancel();
        }

        private void BindResidents()
        {
            for (int i = 0; i < MoonwatchContracts.Residents.Length; i++)
            {
                var site = root.transform.Find("Markers/Spawn/npc/" + MoonwatchContracts.Residents[i]);
                if (!site) throw new InvalidOperationException(MoonwatchContracts.Residents[i]);
                villagers.Add(new Resident { Number = i, Site = site });
            }
            PrepareMarket();
            BindErrands();
            BindFindings();
        }

        internal void MarkResidents(Action<string, Vector3, string> mark)
        {
            foreach (var v in villagers)
                if (v.Site) mark(v.Id, v.Site.position, v.Label);
            if (peddler) mark("mw_cart", peddler.position, ServiceName(12));
            MarkErrands(mark);
        }

        private void TickResidents(float dt)
        {
            if (dt <= 0 || (nextVillage -= dt) > 0 || region != "main") return;
            nextVillage = .25f;
            RefreshOptions();
            bool started = false;
            foreach (var v in villagers)
            {
                if (!v.Site || (v.Site.position - player.transform.position).sqrMagnitude > 42 * 42) continue;
                if (!v.Duck && !v.Loading && !started && v.Retry <= elapsed)
                {
                    started = true;
                    SpawnResident(v, village.Token).Forget();
                }
                if (!v.Actor) continue;
                for (int i = 0; i < v.Options.Count; i++)
                {
                    bool show = v.Checks[i]();
                    var option = v.Options[i];
                    if (option && option.activeSelf != show) option.SetActive(show);
                }
            }
        }

        private async UniTaskVoid SpawnResident(Resident v, CancellationToken lifetime)
        {
            v.Loading = true;
            try
            {
                var npc = await DuckNpcSpawner.SpawnAsync(v.Id, v.Site.position, v.Site.forward, duck =>
                {
                    if (lifetime.IsCancellationRequested || !IsReady || !v.Site) return false;
                    duck.transform.SetParent(v.Site, true);
                    v.Duck = duck;
                    return true;
                });
                if (lifetime.IsCancellationRequested) return;
                if (!npc || v.Duck != npc) throw new InvalidOperationException(v.Id);
                v.Actor = DialogueActorFactory.Create(npc.gameObject, v.Id, v.Key, Vector3.up * 1.5f);
                if (!v.Actor) throw new InvalidOperationException(v.Key);
                BindResident(v);
            }
            catch (Exception e)
            {
                if (!lifetime.IsCancellationRequested)
                {
                    v.Release();
                    v.Retry = elapsed + 25;
                    Debug.LogWarning("[Moonwatch] " + v.Id + " " + e.Message);
                }
            }
            finally { v.Loading = false; }
        }

        private bool CanSpeak(Resident v)
        {
            return IsReady && v.Actor && !chatting && region == "main" && (v.Number != 2 || vetFree);
        }

        private void BindResident(Resident v)
        {
            var target = v.Duck.transform;
            if (v.Number == 2 && !vetFree)
            {
                MoonwatchDevices.Bind(v.Site, 2f, () => L10n.T("打开笼门", "Open the cage"),
                    () => IsReady && !vetFree && v.Actor, () =>
                    {
                        vetFree = true;
                        var anchor = v.Duck ? v.Duck.transform : v.Site;
                        if (anchor)
                            DialogueBubblesManager.Show(L10n.T("总算有人肯开这把锁了！套索那帮人把我关在这儿三天——别管我了，先去看看栏里那些受伤的家伙！",
                                "Somebody finally opened this lock! Lasso's gang kept me shut in here three days — never mind me, go check the injured ones in the pens!"),
                                anchor, 2.8f, false, false, -1f, 1.2f).Forget();
                    });
            }
            var talk = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MoonwatchDeviceInteractable>(
                target, "ResidentTalk", Vector3.up * .9f, x =>
                {
                    x.Bind(v.Id, 0f, () => v.Label, () => CanSpeak(v), () => Speak(v).Forget());
                    var sphere = x.GetComponent<SphereCollider>();
                    if (sphere) sphere.radius = 1.45f;
                    NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(x, MoonwatchRaidScene.LogTag);
                });
            if (!talk) throw new InvalidOperationException(v.Id);
            var group = NPCInteractionGroupHelper.GetOrCreateGroupList(talk, MoonwatchRaidScene.LogTag);
            if (group == null) throw new InvalidOperationException(v.Id);
            NpcQuestRuntimeModule.RegisterGiverHost(v.Chain, talk, group);
            OfferErrands(v, talk, group);
            OfferServices(v, talk, group);
        }

        private void Choice(Resident v, MoonwatchDeviceInteractable talk, List<InteractableBase> group,
            string key, Func<string> title, Func<bool> show, Action act)
        {
            var option = NPCInteractionGroupHelper.AddSubInteractable<MoonwatchDeviceInteractable>(talk.transform,
                key, group, x => x.Bind(v.Id + "_" + key, 0f, title, () => CanSpeak(v) && show(), act));
            if (!option) throw new InvalidOperationException(v.Id + "/" + key);
            v.Options.Add(option.gameObject);
            v.Checks.Add(show);
            option.gameObject.SetActive(show());
        }

        private string[] VillageLine(int n)
        {
            bool done = Zones != null;
            switch (n)
            {
                case 0:
                    if (fair) return new[] { "今儿满街点着炮仗，没人顾得上盯着旧货摊——正好把压箱底的旧件翻出来晾晾。",
                        "Firecrackers popping all down the street — nobody's watching the back stalls. Fine day to air out the crates at the bottom of the pile." };
                    if (done && Zones.Completed(0)) return new[] { "那块湿窑砖扔进河了？手稳口紧的人，老街当铺随时给留着账面。",
                        "Tossed that damp kiln brick in the river? Steady hands and quiet mouths always keep credit open at the Old Street pawnshop." };
                    return new[] { "别问来路。麻袋口没动过之前，东西好不好先看你的胆色——摸不摸？",
                        "Don't ask where it came from. Before you touch the knot, let's see your nerve — want to try your luck?" };
                case 1:
                    if (fair) return new[] { "今儿山下难得闹猛，我偷跑来听半出戏……可别跟东山头三号柜那个臭小子提我来过。",
                        "Rare to see the valley this lively — slipped down for half an opera act. Just don't tell that stubborn kid in dorm locker three I came." };
                    if (done && Zones.Completed(2)) return new[] { "三号窑烧塌了换来的两块布景底座，如今还在导流洞口泡着水呢。人走茶凉，算了。",
                        "Forty-one days of burning Kiln Three just cast two prop bases soaking in the diversion tunnel. People move on; let it rest." };
                    return new[] { "这三号窑当年一口气烧了四十一天没熄火，大伙儿都说是急着保坝……我怎么越对数越不对劲？",
                        "Kiln Three burned forty-one days straight without banking the coals. Everyone said it was emergency dam work... though the numbers never quite squared." };
                case 2:
                    if (fair) return new[] { "今儿总算不蹲那扇铁笼子前头了——你看那头老母鹿，跑下山逛街时角上还沾着红纸屑呢！",
                        "Nice to finally step away from those iron bars — even the old hind came down the slope with red cracker scraps caught on her antlers!" };
                    if (done && Zones.Completed(4)) return new[] { "六号重栏空下来之后，外头林子安静多了。老站长当年真不是为了贩肉才建的栏。",
                        "Since Pen 6 stood empty, the woods outside calmed right down. The old keeper never built those pens for pelts." };
                    return new[] { "先别管我——三号栏那只左腿缠过网的，夜里总对着大坝方向嚎。",
                        "Never mind me — the one in pen three with net scars on its leg keeps howling toward the dam every night." };
                case 3:
                    if (fair) return new[] { "逢场三日茶水免钱，我那半担山货今天也按半价算——难得整条街响一遭铜锣。",
                        "Market days mean free tea down the block, so half my mountain packs are half off today — rare enough to hear brass gongs ring out." };
                    if (done && Zones.Completed(5)) return new[] { "孙婆那本账哪是真糊涂啊，她是故意把零头抹着、等着老街人回齐了再算。",
                        "Granny Sun isn't forgetful in the least. She left those lines open on purpose, waiting till Old Street came back whole." };
                    return new[] { "哎呀这个成色……算了算了，牌子上写了就收，山里跑一趟也不容易。",
                        "Look at the state of it... Oh, fine. If it's chalked on the board, I'll take it." };
                case 4:
                    if (fair) return new[] { "炮仗响成这样，我今天收工歇摊不拆弹壳！坐下喝碗茶！",
                        "Firecrackers loud enough to rattle windows — knocking off early from counting brass today! Pull up a stool for tea!" };
                    if (done && Zones.Completed(6)) return new[] { "那些防汛弹箱底印还亮着呢。要多少、换哪种？今天零头全给你抹了。",
                        "Bottom stamps on those flood-issue crates still shine. How many, what caliber? Rounding off the odd change for you today." };
                    return new[] { "多少发？换哪种？……行行行，零头给你抹了，少去打听是谁交进来的货。",
                        "How many rounds? Which gauge? ...Fine, I'll round it down — just don't pry into who cleared the lot." };
                case 5:
                    if (fair) return new[] { "今儿药炉歇火，老婆子也摆张凳听戏！你抓完药顺路喝口姜茶去！",
                        "Herb brazier's banked today — this old woman's pulling up a stool for the opera too! Grab a cup of ginger tea down the stall!" };
                    if (done && Zones.Completed(8)) return new[] { "我老伴儿当年记的那本蓝皮方子找回来啦。搬新街头一年抢伤寒药，二十多户一文钱没记账……老婆子这点赊账算啥。",
                        "Got my husband's blue prescription book back. Back in the first flood year, twenty-odd families needed fever draughts and he wrote zeroes across every line — what's a little credit from me?" };
                    return Zones.Current.Debt > 0 && !onCredit ? new[] { "上回的账还没结呢，不过急着要用药就先拿。", "You still owe from last time, though take what you need if it's urgent." } :
                        new[] { "拿去，下回记得还。老婆子眼花，账本可一点没花。", "Take it, and settle up next visit. My eyes are dim, not my ledger." };
                case 6:
                    if (fair) return new[] { "今天邮筒清不了箱，我干脆挂上牌子休班！连老街石阶下头都贴红喜字啦！",
                        "Mailbox isn't clearing today, so I hung up an off-duty sign! Even the steps down Old Street are dressed in festival red!" };
                    if (done && Zones.Completed(9)) return new[] { "那只老绿邮筒其实早停清箱了，可看着最后一封家书投进去……好像真有人把话带到了。",
                        "Truth is they stopped emptying that green box years ago, yet hearing those last letters drop in... feels like somebody finally heard them." };
                    return new[] { "贴好邮票！地址写清楚！就算老镇早沉库底了，能递到的人我照样跑断腿送！",
                        "Stamp it tight! Write the address clear! Even for names left under the reservoir, I'll run my boots flat till someone signs!" };
                case 7:
                    if (states?.Current("outer.bridge") == "bridge_broken")
                        return new[] { "听说今儿吊桥那头的绳子断了。", "Word is the rope snapped at the far end of the bridge." };
                    if (states?.Current("outer.gate") == "gate_shut")
                        return new[] { "东头测月站正门今天关着。", "The main gate of the Lunar Survey Station is shut today." };
                    if (fair) return new[] { "今儿台下坐满了人！茶馆门扇全敞着，下半册话本终于不用藏茶壶底下了！",
                        "Front rows are packed today! Teahouse doors thrown wide open — no more hiding the second half of my storybook behind the kettle!" };
                    if (Bus) return done && Zones.Completed(11) ?
                        new[] { "今儿游客中心那辆大巴还在前坪停着。……对了，我闺女在山腰铺子里偷偷攒的药钱，比茶客打赏厚道多了。",
                            "The coach is still parked out front at the visitor center today... Oh, and that tonic money my daughter stashes at her mountain counter beats any teahouse tip." } :
                        new[] { "今儿游客中心那辆大巴还在停着。上回忘在坝史馆那半册《明月镇江录》，哪天帮老朽捎回来吧。",
                            "The coach is still parked by the visitor center today. Whenever you pass the Dam Museum, ask the counter for that half-finished storybook I left." };
                    return done && Zones.Completed(11) ?
                        new[] { "游客中心那辆大巴早开走喽。算了，闺女还在山腰铺子里守着呢。",
                            "The visitor center coach pulled out ages ago. Good thing my daughter's still running her counter halfway up the ridge." } :
                        new[] { "游客中心那辆大巴，早开走喽。幸好老街茶碗还在响。",
                            "The visitor center coach has already left. At least the teacups still rattle on Old Street." };
                case 8:
                    if (fair) return new[] { "今儿把茶台摆到大街边了，连我爹那张老戏台也通了亮堂灯——夜游冰箱贴摆满整排等你选！",
                        "Set the tea stall right on the main drag today, and even my dad's old stage got bright floodlights strung up — plenty of Night Tour magnets left on the rack!" };
                    if (done && Zones.Completed(12)) return new[] { "五枚红戳全齐啦！这景区没等来几拨外地客，倒真等来一个肯把山梁走透的人。",
                        "All five stamps in! Barely caught any outside tour buses, yet we finally met one traveler willing to walk the whole ridge." };
                    return new[] { "来都来了，盖个章嘛！五个点全是我和老头子连夜刷好印泥的，集齐了有礼物。",
                        "You're already on the trail — grab a stamp! Dad and I oiled all five ink pads ourselves; there's a keepsake if you fill the page." };
                case 9:
                    if (fair) return new[] { "今儿不念沙盘词，专来街尾啃麻花看戏！反正「明月不落」那一套，全川早没人信啰。",
                        "No sand-table speeches today — I'm down here with fried twists watching the opera! Not a soul in the valley still buys 'the moon never sets' anyway." };
                    if (done && Zones.Completed(13)) return new[] { "当年图省事编的那句「明月不落」，哄了游客也哄了东山头那帮老学究十九年……对不住啊，小马糊涂。",
                        "Spun 'the moon never sets' to rush a brochure draft, and wound up fooling both tourists and the scholars on East Hill for nineteen years... Forgive old Ma." };
                    return new[] { "各位游客，请看坝顶——那轮月亮，从来不落……唉，念了十几年，我自己有时候都要信了。",
                        "Visitors, please look up at the crest — that moon never sets... Funny, say it for ten years and even I start half-believing it." };
                case 10:
                    if (fair) return new[] { "十九年零十一个月的表先停一天！今儿老街唱戏，台下居然有人递了一颗老薄荷糖过来。",
                        "Let the nineteen-year clock pause for one day! Old Street's running the opera tonight, and someone slipped an old peppermint drop into my hand." };
                    if (done && Zones.Completed(15)) return new[] { "那只假月亮明儿就满二十年结项了。随它吧——其实邮差捎来的老薄荷糖，可比观测台铜表甜多啦。",
                        "Tomorrow rounds out twenty years on that false moon. Let it close — honestly, those old peppermint drops the postman brought beat staring at brass dials." };
                    return new[] { "不是二十年，是十九年零十一个月。差那一个月，整座站里的人都不敢先摘下目镜。",
                        "Not twenty years — nineteen years and eleven months. One month short, and nobody at the Lunar Survey Station dares take off the goggles first." };
                default:
                    if (fair) return new[] { "戏台那盏头灯是我连夜用老铜线扯上去的！比在东山头对着那盏假月亮拉线痛快多啦！",
                        "Strung that stage floodlight up myself last night with heavy copper wire! Feels a hundred times better than wiring the East Hill rig at that fake moon!" };
                    if (done && Zones.Completed(16)) return new[] { "嘶……老石给的那盒厚铜保险丝，焊锡脚还是热的——这老家伙，嘴上嫌我替东山拉线，暗地里还留着压箱底的铜排。",
                        "...Uncle Shi's box of heavy copper fuses still had warm solder on the tabs — stubborn old man complains about me wiring East Hill, yet cuts his own spare busbar for me." };
                    return new[] { "谁在天线上乱接的飞线？乱七八糟……喂，别跟山下机修间那个老头说我还在用老铜线！",
                        "Who patched jumper leads all over this array? What a mess... Hey, don't tell the old man in the plant workshop I'm still running copper wire!" };
            }
        }

        private async UniTaskVoid Speak(Resident v)
        {
            if (!CanSpeak(v) || Dialogues.DialogueUI.instance == null || Dialogues.DialogueUI.Active || DialogueManager.IsDialogueActive) return;
            chatting = true;
            speaker = v.Actor;
            var line = CancellationTokenSource.CreateLinkedTokenSource(village.Token);
            speaking = line;
            UIInputManager.OnCancelEarly += CancelSpeech;
            try
            {
                if (v.Id == "moonwatch_shuoshu") sounds.Play("story_block", v.Actor.transform);
                await DialogueManager.ShowDialogueSequenceBilingual(v.Actor, new[] { VillageLine(v.Number) },
                    "BossRush_" + v.Id + "_Chat", line.Token);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] " + v.Id + " " + e.Message); }
            finally
            {
                UIInputManager.OnCancelEarly -= CancelSpeech;
                line.Dispose();
                speaking = null;
                speaker = null;
                chatting = false;
            }
        }

        private void ReleaseResidents()
        {
            UIInputManager.OnCancelEarly -= CancelSpeech;
            village.Cancel();
            foreach (var v in villagers) Safe(v.Id, v.Release);
            villagers.Clear();
            village.Dispose();
        }
    }
}
