// ============================================================================
// StormStoryText.cs - 岚潮终局接力主线（590350–590356）与《岚潮风录》笔记的中英文文案
// ============================================================================
// 取用时按当前语言解析；切语言时由 InjectLocalization 重注入官方任务与笔记键。
// 所有玩家可见字符均为 GBK 可编码字符（PlayerFacingGlyphGuard）。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    internal static class StormStoryText
    {
        private static string[] L(string cn, string en) { return new[] { cn, en }; }

        private static readonly string[][] QuestNames =
        {
            L("风眼初开", "First Eye of the Storm"),
            L("潮信 · 沉锚", "Tide Keepsake: Sunken Anchor"),
            L("铁信 · 脱轨", "Iron Keepsake: Derailed"),
            L("云信 · 长帆", "Cloud Keepsake: Longsail"),
            L("三风归谷", "Three Winds to the Valley"),
            L("假月与真龙", "The Paper Moon and the Stormlord"),
            L("风止录", "When the Gale Settles"),
        };

        private static readonly string[][] QuestBodies =
        {
            L("岚潮掀翻以后，外头好些地方都立起了会转的风眼，里头的野兽跟着换了一副皮色。你帮我去探一探虚实——放倒几只岚染的家伙，或是清掉一处岚化巢穴，好让我把第二本笔记的头几页补上。",
              "Since the Storm Surge spilled over, turning wind-eyes have sprung up across the maps, leaving the beasts inside touched by the gale. Bring down a few storm-touched creatures—or clear a stormbound lair—so I can start filling in my second notebook."),
            L("风眼扫过码头那阵，水底下有条老铁链没消停过。听水声，是那具沉下去多少年的老锚借着风站起来了。等风眼清干净，你往码头那边留意着——要是撞见它，顺手敲打敲打；上头那台老吊机，兴许也派得上用场。",
              "Ever since the wind-eye swept the docks, an old anchor chain beneath the water hasn't stopped rattling. Clear the wind-eye first, then keep an eye near the wharf—if that relic stands up, put it back down. The old crane overhead might lend a hand."),
            L("时刻表上没写的那班车，这几天总在风眼散了以后拉响汽笛。我守台子这么久，头一回见废掉的车头还能借风喘气。你进去要是碰见「脱轨」，替我把它拦回断轨上——别让它再惊扰站台了。",
              "A train that isn't on any timetable has been blowing its whistle whenever the wind-eye clears. In all my years at the ticket desk, I've never seen a dead locomotive breathe on the wind. If you cross paths with Derailed, put it back to rest on the broken rails."),
            L("风眼消停后，岛外头的云头常拖着一面焦黑的旧帆。老船员认得，那是早些年折在岚里的东西。要是它落下来了，记着点亮它甩出来的航标——火光能晃得它掉下来。",
              "Once the wind-eye clears, a scorched old sail drags across the clouds beyond the isles. Old hands know what fell in the gales years back. If Longsail comes down, light the beacons it drops—the firelight brings it crashing back to earth."),
            L("三处旧地传来的风信我全记下了，把它们散去的方向画在图上，偏偏全指着北面的望月川。三风俱散，坝顶水面定会立起一道风柱。去吧，看看那片蓄水谷里，究竟是谁扯着云走了这么久。",
              "I plotted the compass drift from all three relics on my map—every line points straight north to Moonwatch Vale. With all three winds scattered, a column of wind must be standing on the dam's water now. Go see what has been dragging those clouds across the valley."),
            L("我在这儿测了十九年零十一月，头一回见坝顶的风柱长得像只眼睛，死死盯着东山头那轮假月亮。如果它真扑下来，别忘了山腰那轮假月——亮起来的时候，连风龙都要怔上一怔。",
              "Nineteen years and eleven months at this station, and I've never seen a wind column open like an eye—fixed dead on the fake moon up East Hill. If the dragon comes down, remember that ridge lamp. When the paper moon lights up, even a storm dragon stops to stare."),
            L("乌云散开以后，我把这本笔记合上了，可外头的风铃声还没断。你要是把三样信物打成了召岚铃，或是拿着那截龙脊去地堡找叮当折成了剑，带回来让我看一眼——若都不在手边，再请它下来走一遭也算数。",
              "I've closed this notebook since the clouds parted, yet the chimes haven't gone quiet. Bring back word once you've forged a Storm Bell or had Dingdang fold that dragon spine into Moonfold—or face the Stormlord once more if you'd rather prove it in the sky."),
        };

        private static readonly string[][] QuestGoals =
        {
            L("击倒岚染或岚化野兽 3 只，或击倒任意 1 只岚化巢穴主", "Defeat 3 storm-touched beasts, or 1 stormbound lair lord"),
            L("在潮闸镇击倒岚使「沉锚」", "Defeat the Storm Envoy Sunken Anchor in Tidegate"),
            L("在末班编组站击倒岚使「脱轨」", "Defeat the Storm Envoy Derailed in Last Shift Yard"),
            L("在天空岛击倒岚使「长帆」", "Defeat the Storm Envoy Longsail on the Sky Islands"),
            L("在望月川击倒岚君", "Defeat the Stormlord in Moonwatch Vale"),
            L("击倒盘踞望月川坝顶的岚君", "Defeat the Stormlord above Moonwatch Dam"),
            L("持有召岚铃或折月，或累计击败岚君 2 次", "Hold a Storm Bell or Moonfold, or defeat the Stormlord twice"),
        };

        private static readonly string[][] QuestHints =
        {
            L("风眼里的野兽皮色泛岚光，清完一处风眼还能引来异动。", "Look for storm-tinted beasts gathered inside turning wind-eyes. Clear one out, and something else may stir."),
            // 独立联机版：岚使不进联机房间（StormSurgeCall.Hush 只在房主那台机器上说一声），三条都写明要单人去，客机也看得到
            L("本趟清干净一处岚眼后，码头方向会出现图钉与铁链声。岚使只在单人出击时现身。", "Clear a Storm Eye this run, then follow the chain-rattle pin near the wharf. Envoys only show up on solo raids."),
            L("本趟清干净一处岚眼后，留意断轨处的汽笛与图钉。岚使只在单人出击时现身。", "Clear a Storm Eye this run, then follow the whistle pin by the dead track. Envoys only show up on solo raids."),
            L("本趟清干净一处岚眼后，望向云头和帆声传来的图钉。岚使只在单人出击时现身。", "Clear a Storm Eye this run, then follow the sail-snap pin in the sky. Envoys only show up on solo raids."),
            L("三只岚使俱倒后，望月川坝顶水面自会立起风柱。", "After all three envoys fall, a wind column rises on the water by Moonwatch Dam."),
            L("风柱就立在坝顶公路外侧的水面上，走近就会睁眼。", "The column stands on the water past the dam crest road; step close to wake it."),
            L("三信加岚晶可在工作台造召岚铃；一截龙脊带去基地找叮当。", "Keepsakes + crystals craft a Storm Bell; take a Dragon Spine to Dingdang at base."),
        };

        private static readonly string[][] QuestAccepts =
        {
            L("去吧，风眼里的灰尘别吸太多。打倒了回来跟我说说长什么样。", "Off you go. Don't breathe too much storm dust. Tell me what they looked like."),
            L("水底下凉，站稳了再敲。老吊机那根钩子，瞅准了能砸它个趔趄。", "Cold down by the water—keep your footing. A well-timed crane drop can knock it flat."),
            L("汽笛响的时候捂紧耳朵。别站在铁轨正中间。", "Cover your ears when the whistle blows. Don't stand square on the rails."),
            L("抓紧缆绳，风大。航标亮起来的时候，就是它露破绽的当口。", "Hold fast to the lines. When the beacons flare, that's your opening."),
            L("带着三处旧地的风信去吧。我也想听听，那片山谷里到底藏着什么。", "Take the drift of all three winds with you. I want to know what waits in that valley."),
            L("岭上的假月亮还亮着。它要是盯着发愣，就替这十九年算一算账。", "The ridge's paper moon still burns. If it stops to stare, settle nineteen years of watching."),
            L("不急，好器物和好故事一样，都得慢慢打磨。", "No hurry. Good blades and good field notes both take time."),
        };

        private static readonly string[][] QuestFinishes =
        {
            L("原来不是兽群自己变了，是风眼把它们往里聚……等等，潮闸镇、编组站和天空岛那边，刚托人捎来三封急信。你出击路过的话，顺道去找闸伯、余响和浮舟问一问。",
              "So the packs didn't just change on their own—the wind-eyes draw them in... Wait. Three urgent letters just came in from Tidegate, Last Shift Yard, and the Sky Islands. Drop by Old Zha, Yu Xiang, and Fuzhou when you head out."),
            L("沉锚歇了？好，这下码头底下总算只剩潮声。余风好像还往北拽，你收好那枚潮信。",
              "Sunken Anchor is quiet? Good—just the tide beneath the wharf now. Hold onto that Tide Keepsake; the wind still pulls north."),
            L("汽笛总算停了。铁信收好，站台这边的风，往后不用再绕道走了。",
              "The whistle's gone at last. Keep the Iron Keepsake. The yard wind won't turn trains off the rails anymore."),
            L("那面旧帆收住了，风也顺回航线。云信揣稳，西北边的云头还没完全散呢。",
              "The old sail is furled and the wind sits true along the lane. Keep the Cloud Keepsake—the clouds to the northwest haven't cleared yet."),
            L("真月照回水库了……这一笔我得写大一点。若手里还留着那截龙脊，拿去给地堡里的叮当瞧瞧吧。",
              "The real moon shines on the reservoir again... I'll write this entry in bold. If you kept that length of dragon spine, show it to Dingdang down at base."),
            L("十九年零十一个月，总算盼到云散。今夜不戴目镜了——我站窗边，好好看看真正的月亮。",
              "Nineteen years and eleven months, waiting for the clouds to break. No goggles tonight—I'm standing by the window to look at the real moon."),
            L("行，这第二本笔记，总算写到句号了。往后要是再起风，我照旧在这儿给你留着墨。",
              "That puts a period at the end of my second notebook. If the wind ever picks up again, I'll keep the ink warm for you right here."),
        };

        internal static string NameKey(int i) { return "BossRush_StormStory_Quest" + (i + 1) + "_Name"; }
        internal static string BodyKey(int i) { return "BossRush_StormStory_Quest" + (i + 1) + "_Description"; }

        internal static string QuestName(int i) { return Pick(QuestNames[i]); }
        internal static string QuestBody(int i) { return Pick(QuestBodies[i]); }
        internal static string QuestGoal(int i) { return Pick(QuestGoals[i]); }
        internal static string QuestHint(int i) { return Pick(QuestHints[i]); }
        internal static string QuestAccept(int i) { return Pick(QuestAccepts[i]); }
        internal static string QuestFinish(int i) { return Pick(QuestFinishes[i]); }
        internal static string QuestLater { get { return L10n.T("风声太大，过会儿再说。", "The wind's too loud right now. Ask again in a moment."); } }
        internal static string QuestNotYet { get { return L10n.T("外头的风还没歇呢。", "That wind hasn't settled yet."); } }

        // ---------------- 《岚潮风录》四篇官方笔记 ----------------

        private static readonly string[][] NoteTitles =
        {
            L("岚潮风录 · 其一：风眼过境", "Storm Chronicle I: Eye Over the Land"),
            L("岚潮风录 · 其二：旧物借风", "Storm Chronicle II: Relics in the Gale"),
            L("岚潮风录 · 其三：三风归谷", "Storm Chronicle III: Three Winds to the Valley"),
            L("岚潮风录 · 其四：云散见月", "Storm Chronicle IV: The Moon Beyond the Clouds"),
        };

        private static readonly string[][] NoteBodies =
        {
            L("风暴区那位倒下之后，灰云没有散，反而顺着风向漫进了每一张地图。野外立起了会转的风眼，兽群被卷进去染上岚色；出招时身上亮起金光的地方，正是能打断势头的破绽。风眼散尽时，远处的旧物似乎跟着醒了。",
              "After the Storm Zone's master fell, the grey clouds refused to disperse. Turning wind-eyes now rise across every map, drawing beasts inside and staining them with the gale. Where golden light flares during an attack, a sharp blow can break their momentum—and when an eye clears, older things stir in the distance."),
            L("第一只岚使已经倒下。无论是潮闸镇的沉锚、末班编组站的脱轨，还是天空岛的长帆，它们都不是野兽，而是旧世遗留下的铁链、车头与帆骨，借着岚潮重新站起。它们留下的信物，指针全都固执地往北偏。",
              "The first Storm Envoy has fallen. Whether Sunken Anchor in Tidegate, Derailed in Last Shift Yard, or Longsail on the Sky Islands, none of them are beasts—they are old-world iron, locomotives, and canvas roused by the surge. Every keepsake they leave tugs stubbornly north."),
            L("潮信、铁信、云信俱已到手，三处旧地的余风同时散去。将三处罗盘的偏角连在一起，汇点正是望月川的蓄水大坝。此刻坝顶的水面上一定立起了一道通天风柱——走近它，或者用三信在工作台铸成召岚铃，都能唤醒高天的那双眼睛。",
              "With Tide, Iron, and Cloud all quieted, the three compass drifts converge straight on Moonwatch Dam. A wind column now rises over the reservoir water. Step close to wake the eye inside—or forge the three keepsakes into a Storm Bell at the workbench to call it back anytime."),
            L("风暴巨龙在望月川上空散作一阵长风。乌云退去后，这一回照进水库的，不再是东山头测月站那轮假月亮，而是高天上真正的月色。若拾得那一截带雷的龙脊，不妨带去基地给叮当看看——他或许能把这阵风折进一把剑里。",
              "The storm dragon dissolved into a high gale above Moonwatch Vale. When the clouds finally parted, the moon reflected in the reservoir was no longer East Hill's lamp, but the real sky's silver. If you claimed a thunder-humming length of dragon spine, bring it to Dingdang—his anvil may fold that wind into a blade."),
        };

        internal static string NoteTitle(int index) { return Pick(NoteTitles[index]); }
        internal static string NoteBody(int index) { return Pick(NoteBodies[index]); }

        // ---------------- 跨模块叙事挂钩文本（解耦离线回归夹具编译边界） ----------------

        internal static string SkyIslandResidentLine(string id)
        {
            if (!StormSurgeState.FlippedNow) return string.Empty;
            int beaten = StormEnvoyHost.Beaten();
            bool longsailDone = (beaten & (1 << (int)StormEnvoyKind.Longsail)) != 0;
            bool lordDone = (beaten & StormEnvoyRules.LordBeaten) != 0;
            if (id == "sky_fuzhou")
            {
                if (!longsailDone)
                    return L10n.T("\n西北风里裹着旧帆布的腥气。岛上风眼清净后若撞见它，记得点亮它甩落的航标，火光能晃得它掉下来。",
                        "\nThe northwest wind reeks of old canvas. If it comes down after a wind-eye clears, light the beacons it drops—the flare knocks it out of the sky.");
                if (!lordDone)
                    return L10n.T("\n那面旧帆收住了，可云头还在往北边蓄水的地方卷。",
                        "\nThe old sail is furled, yet the clouds keep coiling north toward the reservoir.");
                return L10n.T("\n今天风顺了，码头的绳结也不用再打双扣。",
                    "\nEasy wind today. No need to double-tie the dock lines.");
            }
            if (id == "sky_bellkeeper")
            {
                if (!longsailDone)
                    return L10n.T("\n（他在铜牌背面又划了一行：云里有面不该升起的帆。）",
                        "\n(He scratches one more line on the back of the brass plate: A sail flies in the clouds that should never rise.)");
                if (!lordDone)
                    return L10n.T("\n（铜牌上多了一行小字：三阵风散了，北边的钟还在响。）",
                        "\n(A small line appears on the brass plate: Three winds scattered. The northern bell still rings.)");
                return L10n.T("\n（他把铜牌翻过来，只写了两字：风平。）",
                    "\n(He turns the brass plate over and writes two words: Wind calm.)");
            }
            return string.Empty;
        }

        internal static string[] YuXiangStormLine()
        {
            if (!StormSurgeState.FlippedNow) return null;
            int beaten = StormEnvoyHost.Beaten();
            bool derailDone = (beaten & (1 << (int)StormEnvoyKind.Derail)) != 0;
            bool lordDone = (beaten & StormEnvoyRules.LordBeaten) != 0;
            if (lordDone)
                return L("夜里的雾散了，远处的天色总算亮回从前的样子。", "The night fog parted. The sky out past the yard finally looks right again.");
            if (derailDone)
                return L("断轨那头的汽笛消停了，风却还一个劲往北边山谷扯。", "The whistle by the dead track went silent, though the wind still tugs north toward the valley.");
            return L("风眼散尽以后，时刻表外头多了一班空车头。撞见了留神铁轨——别傻站在正当中。", "After the wind-eye clears, an unscheduled engine rolls off the dead tracks. Keep clear of the rails if it sounds its whistle.");
        }

        internal static string[] DailyMilestoneHeadline(int reportedDay)
        {
            if (StormStoryRuntimeModule.StormLordSlainOn(reportedDay))
                return new[]
                {
                    L10n.T("望月川云散见真月", "Moonwatch Clouds Part Over the True Moon"),
                    L10n.T("盘踞水库上空的风暴巨龙已归于沉寂，东山头测月站昨晚熄了那盏假月亮。据称有人从坝顶带回了一截仍在轻响的龙脊。",
                        "The storm dragon coiled above Moonwatch Dam has fallen silent. East Hill dimmed its ridge lamp last night, and rumors speak of a humming length of spine brought down from the crest.")
                };
            if (StormStoryRuntimeModule.AllEnvoysSlainOn(reportedDay))
                return new[]
                {
                    L10n.T("三处旧地异物俱平，望月川骤起风柱", "Three Relics Fall Silent; Wind Column Rises at Moonwatch"),
                    L10n.T("潮闸镇、末班编组站与天空岛的岚使接连退场，三股余风尽数北指。目击者称望月川坝顶水面已立起一道通天风柱。",
                        "Envoys across Tidegate, Last Shift Yard, and the Sky Islands have been felled. With all three drifts pulling north, witnesses report a tall wind column standing over Moonwatch Dam.")
                };
            if (StormStoryRuntimeModule.FirstEnvoySlainOn(reportedDay))
                return new[]
                {
                    L10n.T("旧世遗物随风眼现身", "Old-World Relic Rises From a Wind-Eye"),
                    L10n.T("据前线消息，风眼散尽后有旧日铁器借岚苏醒，已被赏金猎人放倒并带回一枚偏北的信物。",
                        "Frontline reports confirm an old-world relic roused after a wind-eye cleared—felled by a hunter who returned with a keepsake tugging north.")
                };
            return null;
        }

        internal static void InjectLocalization()
        {
            var map = new Dictionary<string, string>(QuestNames.Length * 2 + NoteTitles.Length * 2);
            for (int i = 0; i < QuestNames.Length; i++)
            {
                map[NameKey(i)] = QuestName(i);
                map[BodyKey(i)] = QuestBody(i);
            }
            for (int i = 0; i < NoteTitles.Length; i++)
            {
                string key = StormStoryNoteBridge.Key(i);
                map["Note_" + key + "_Title"] = NoteTitle(i);
                map["Note_" + key + "_Content"] = NoteBody(i);
            }
            LocalizationHelper.InjectLocalizations(map);
        }

        private static string Pick(string[] line) { return L10n.T(line[0], line[1]); }
    }
}
