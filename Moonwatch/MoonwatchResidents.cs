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
            BindFolk();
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
                    if (fair) return new[] { "满街放炮仗，眼线全都散去看戏了——快看看我摊角，压箱底的好货刚掀了布。",
                        "Firecrackers popping all down the street and the lookouts all wandered off to watch — quick, check the crate corners while the tarp is off." };
                    if (done && Zones.Completed(18)) return new[] { "三段话全对上号喽，那盏「假月亮」真不是我想多了。下回街口再有风声，我头一个告诉你。",
                        "All three whispers line up—I wasn't imagining that fake moon lamp after all. Next time word blows down the street, you'll hear it from me first." };
                    if (done && Zones.Completed(0)) return new[] { "算你手稳没打草惊蛇。以后老街当铺外头摆的好货，见了能收就收，别外传。",
                        "Steady hands, didn't rattle a soul. Any clean goods laid out by the pawnshop corner are yours to deal — just keep quiet." };
                    return new[] { "别问来路。麻袋口没动过之前，东西好不好先看你的胆色——摸不摸？",
                        "Don't ask where it came from. Before you touch the knot, let's see your nerve — want to try your luck?" };
                case 1:
                    if (fair) return new[] { "山下难得这么红火，我溜出来听半出戏……可别跟东山头三号柜那个臭小子说我来过。",
                        "Rare to see the valley this lively — slipped down for half an opera act. Just don't tell that stubborn kid in dorm locker three I came." };
                    if (done && Zones.Completed(2)) return new[] { "水把当年三号窑留下的窑皮都冲没喽，省得厂里老伙计路过看了心里添堵。",
                        "Water washed the last slag off Kiln Three after it collapsed — spares the old plant hands a sore sight when they walk past." };
                    return new[] { "这三号窑当年一口气烧了四十一天没熄火，大伙儿都说是急着保坝……我怎么越对数越不对劲？",
                        "Kiln Three burned forty-one days straight without banking the coals. Everyone said it was emergency dam work... though the numbers never quite squared." };
                case 2:
                    if (fair) return new[] { "总算不蹲那扇铁笼子前头了——你看那头老母鹿，逛到戏台边时耳朵上还挂着红纸屑呢！",
                        "Nice to finally step away from those iron bars — even the old doe wandered down by the stage with red firecracker paper on her ears!" };
                    if (done && Zones.Completed(4)) return new[] { "外头灌木丛刚才又响了两声，那大家伙没走远，许是守着栏外几只小的呢。",
                        "Heard the brush shake out back just now — that big one hasn't gone far, probably keeping watch over the young ones outside the fence." };
                    return new[] { "先别管我——三号栏那只左腿缠过网的，夜里总对着大坝方向嚎。",
                        "Never mind me — the one in pen three with net scars on its leg keeps howling toward the dam every night." };
                case 3:
                    if (fair) return new[] { "逢场三日茶水免钱，我这半担山货也挑下来凑个热闹——难得整条街响一遭铜锣。",
                        "Market days mean free tea down the block, so I carried half my mountain goods down too — rare enough to hear the gongs ring out." };
                    if (done && Zones.Completed(17)) return new[] { "三座庙的香都接上了，这趟挑担上山腿都不觉得沉。山里头风调雨顺，比什么都强。",
                        "All three shrines are lit and my packs felt lighter coming up the ridge. Kind weather beats anything in the valley." };
                    if (done && Zones.Completed(5)) return new[] { "下回进老街歇脚，记得去孙婆摊上讨碗热姜茶，老婆子刚添了红糖。",
                        "Next time you stop in Old Street, grab a mug of hot ginger tea from Granny Sun's stall — she just stirred in fresh brown sugar." };
                    return new[] { "哎呀这个成色……算了算了，牌子上写了就收，山里跑一趟也不容易。",
                        "Look at the state of it... Oh, fine. If it's chalked on the board, I'll take it." };
                case 4:
                    if (fair) return new[] { "炮仗响成这样，今天弹壳我不拆了！换完子弹坐下喝碗茶！",
                        "Firecrackers loud enough to rattle windows — no shell-sorting today! Swap your rounds and pull up a stool for tea!" };
                    if (done && Zones.Completed(6)) return new[] { "那些防汛弹箱底印还亮着呢。要多少、换哪种？还是折一成，熟人也不能再少了。",
                        "Those flood-issue crates still have shiny stamps. How many, which caliber? Still a tenth off the top — can't go lower, even for you." };
                    return new[] { "多少发？换哪种？……行行行，折一成，少去打听是谁交进来的货。",
                        "How many rounds? Which caliber? ...Fine, a tenth off the top — and don't go asking who brought this lot in." };
                case 5:
                    if (fair) return new[] { "药炉今天熄火喽，老婆子也搬张凳出来听戏！抓完药顺路喝碗姜茶再走！",
                        "Herb brazier's banked today — this old woman's pulling up a stool for the opera too! Grab a cup of ginger tea down the stall!" };
                    if (done && Zones.Completed(8)) return new[] { "旧药箱上完油收在里屋啦，新摘的野薄荷晾在檐下，路过呛着烟灰就抓几片去。",
                        "Oiled the old chest and tucked it inside; fresh wild mint is drying under the eaves if the valley ash makes you cough." };
                    return Zones.Current.Debt > 0 && !onCredit ? new[] { "上回的账还没结呢。先把旧账还上，再来拿药。", "You still owe from last time. Settle that first, then we'll talk medicine." } :
                        new[] { "拿去，下回记得还。老婆子眼花，账本可一点没花。", "Take it, and settle up next visit. My eyes are dim, not my ledger." };
                case 6:
                    if (fair) return new[] { "石阶底下都挂起红纸招贴啦！有急件照样找我，邮袋还背在肩上呢！",
                        "Even the steps down Old Street are hung with red market banners today! Still got post to send? Mailbag's right on my shoulder!" };
                    if (done && Zones.Completed(9)) return new[] { "这双胶底鞋都跑穿了底，可下回有谁捎口信回新街，我照样给递上门。",
                        "Walked clean through these rubber soles already, though anytime someone wants a word carried back to New Street, I'll still run it." };
                    return new[] { "贴好邮票！地址写清楚！就算老镇早沉库底了，能递到的人我照样跑断腿送！",
                        "Stamp it tight! Write the address clear! Even for names left under the reservoir, I'll run my boots flat till someone signs!" };
                case 7:
                    if (states?.Current("outer.bridge") == "bridge_broken")
                        return new[] { "听说今儿吊桥那头的绳子断了。", "Word is the rope snapped at the far end of the bridge." };
                    if (states?.Current("outer.gate") == "gate_shut")
                        return new[] { "东头测月站正门今天关着。", "The main gate of the Lunar Survey Station is shut today." };
                    if (fair) return new[] { "戏台底下难得挤得站不下脚！茶馆门板全卸了，下半册话本今儿亮亮堂堂放桌上念！",
                        "Front rows are packed shoulder-to-shoulder! Teahouse shutters are all off — no more hiding the second half of my storybook under the counter!" };
                    if (Bus) return done && Zones.Completed(11) ?
                        new[] { "游客中心那辆大巴还在前坪候客。上回那半册《明月镇江录》，台下头几排听客今儿催着念两遍了。",
                            "The coach is still waiting out front at the visitor center. Front-row folks already made me read two encores of The Moonlit River Chronicle." } :
                        new[] { "今儿游客中心那辆大巴还在停着。上回忘在坝史馆那半册《明月镇江录》，哪天帮老朽捎回来吧。",
                            "The coach is still parked by the visitor center today. Whenever you pass the Dam Museum, ask the counter for that half-finished storybook I left." };
                    return done && Zones.Completed(11) ?
                        new[] { "游客中心那辆大巴早开走喽。算了，闺女还在山腰铺子里守着呢。",
                            "The visitor center coach pulled out ages ago. Good thing my daughter's still running her counter halfway up the ridge." } :
                        new[] { "游客中心那辆大巴，早开走喽。幸好老街茶碗还在响。",
                            "The visitor center coach has already left. At least the teacups still rattle on Old Street." };
                case 8:
                    if (fair) return new[] { "把茶台都搬到街边来啦，连我爹那张老戏台也拉上了亮灯——零食饮料管够！",
                        "Hauled the tea stall right onto the street, and Dad's old stage even has lights strung up — plenty of snacks and cold drinks!" };
                    if (done && Zones.Completed(19)) return new[] { "石板路五盏月亮灯夜夜都亮着，连馆门口的石阶都映得发白，夜里走山路再也不慌了。",
                        "All five moon lamps shine along the flagstones every night now—lights up the museum steps and takes the chill out of walking after dark." };
                    if (done && Zones.Completed(12)) return new[] { "山腰柜台今儿摆出几枚多印的冰箱贴，省得真有迷路的游客找过来扑个空。",
                        "Put a few extra fridge magnets out on the ridge counter so no stray hiker walks up empty-handed." };
                    return new[] { "来都来了，盖个章嘛！五个点全是我和老头子连夜刷好印泥的，集齐了有礼物。",
                        "You're already on the trail — grab a stamp! Dad and I oiled all five ink pads ourselves; there's a keepsake if you fill the page." };
                case 9:
                    if (fair) return new[] { "不念沙盘讲解词喽，难得下山啃麻花看戏！反正那一套，全川早没人当真了。",
                        "Skipping sand-table speeches — down here with fried twists watching the opera! Not a soul in the valley still buys that old brochure anyway." };
                    if ((StormEnvoyHost.Beaten() & StormEnvoyRules.LordBeaten) != 0)
                        return new[] { "各位游客，今儿不用指东山头了——云散了，水面上倒着的才是真月亮！",
                            "Visitors, no need to point up East Hill today—the clouds broke, and that's the real moon in the water!" };
                    if ((StormEnvoyHost.Beaten() & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten)
                        return new[] { "坝顶水面立起那么粗一道风柱，我那张讲解词可没写这一出……",
                            "A column of wind right off the dam water... none of my old tour cards covered that one." };
                    if (done && Zones.Completed(13)) return new[] { "底稿撕也晚喽，沙盘那只喇叭到点还自个儿往外念呢。下回我进馆顺手把那根线扯了。",
                        "Too late to tear the draft — that sand-table speaker still plays itself on the hour. Next trip inside, I'm yanking that cord." };
                    return new[] { "各位游客，请看坝顶——那轮月亮，从来不落……唉，念了十几年，我自己有时候都要信了。",
                        "Visitors, please look up at the crest — that moon never sets... Funny, say it for ten years and even I start half-believing it." };
                case 10:
                    if (fair) return new[] { "十九年零十一个月的表先歇一天！戏台正热闹，有人递了颗薄荷糖过来，竟比测月台清净。",
                        "Pause that nineteen-year clock for one day! Stage is lively tonight and somebody slipped a peppermint into my hand — sweeter than East Hill's wind." };
                    if ((StormEnvoyHost.Beaten() & StormEnvoyRules.LordBeaten) != 0)
                        return new[] { "乌云退净了，表也走满了二十年。今夜不用戴目镜，站窗边就能瞧见真的月亮。",
                            "The clouds are gone and the clock finally cleared twenty years. No goggles tonight—just the real moon outside the window." };
                    if ((StormEnvoyHost.Beaten() & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten)
                        return new[] { "坝顶风柱里那只眼睛一直盯着岭上的假月亮……要是真打起来，记得把山腰那盏灯点亮，它准会怔住。",
                            "The eye in that dam column stays fixed on East Hill's fake moon... if you fight it, light that ridge lamp—it'll freeze right up staring." };
                    if (done && Zones.Completed(15)) return new[] { "圆顶昨晚又吱呀转了半圈，我懒得上去瞄了——嗓子眼含颗薄荷糖比算仰角自在。",
                        "The dome creaked half a turn last night and I didn't bother climbing up — a peppermint under the tongue beats checking elevation angles." };
                    return new[] { "不是二十年，是十九年零十一个月。差那一个月，整座站里的人都不敢先摘下目镜。",
                        "Not twenty years — nineteen years and eleven months. One month short, and nobody at the Lunar Survey Station dares take off the goggles first." };
                default:
                    if (fair) return new[] { "戏台那盏头灯是我连夜用老铜线扯上去的！比在东山头对着那盏假月亮拉线痛快多啦！",
                        "Strung that stage floodlight up myself last night with heavy copper wire! Feels a hundred times better than wiring the East Hill rig at that fake moon!" };
                    if (done && Zones.Completed(16)) return new[] { "天线阵那台稳压盒现在安静多了，只剩风吹钢缆嗡嗡响。",
                        "Voltage box down the antenna array runs quiet now — only the river wind humming in the cables." };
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
