using System;

namespace BossRush
{
    internal static class MoonwatchFindings
    {
        internal sealed class Entry
        {
            internal readonly string Path, Zh, En, TextZh, TextEn;
            internal Entry(string path, string zh, string en, string textZh, string textEn)
            {
                Path = path; Zh = zh; En = en; TextZh = textZh; TextEn = textEn;
            }
        }

        internal static readonly Entry[] All =
        {
            new Entry("Loot/cabinet-w_lab-3", "化验室墙上的生产记录", "Production log on the lab wall",
                "「三号窑，连烧第四十一天。坝上要的料，一车没欠。」",
                "Kiln Three, forty-one days straight. Every load for the dam delivered on time."),
            new Entry("Loot/cabinet-w_lab-0", "抽检单", "Spot inspection report",
                "「本批强度合格。附：七号组要的两座布景基座，按大坝主坝标号急浇，厂长亲批。」",
                "Strength meets spec. Addendum: cast Film Unit Seven's two set foundations to main dam concrete grade. Urgent. Approved by the director."),
            new Entry("Loot/cabinet-w_ctrl-3", "厂长的私账", "Director's private accounts",
                "「七号组记账：借水泥厂高压电、高标号熟料二车，待片尾字幕折抵。另记：三号窑昨夜烧塌，欠窑工工钱暂挂。」",
                "\"Account — Film Unit 7: Plant power and two loads of dam-grade clinker on tab against end credits. Note: Kiln 3 collapsed last night; kiln hands' wages deferred.\""),
            new Entry("Loot/cabinet-w_dorm-0", "宿舍门上的粉笔字", "Chalk on the dormitory door",
                "「灰大，衣服收屋里晾。——三楼全体」",
                "Too much dust. Dry your clothes inside. — Everyone on the third floor"),
            new Entry("Loot/cabinet-sw_gate-0", "原站长的值班日志", "The former keeper’s log",
                "「二号栏的小家伙今天肯吃东西了。雨季前得把栏顶补好。」后一页被撕了半张，剩一行：「他们说是来帮忙的。」",
                "The little one in pen two ate today. Fix the roof before the rains. Half of the next page is missing. One line remains. “They said they came to help.”"),
            new Entry("Interact/field-48", "兽栏档案卡", "Pen record",
                "「收容原因：夜里顺水下来，腿上缠着渔网。放归日期：（空）」",
                "Admitted after drifting downstream at night, leg caught in a fishing net. Release date left blank."),
            new Entry("Loot/cabinet-sw_cold-0", "盗猎的账本", "Poacher’s accounts",
                "「三张整皮，老街当铺，朝奉收。价压得狠，下回送别家。」",
                "Three whole hides, received by the Old Street pawnbroker. Drove a hard bargain. Try someone else next time."),
            new Entry("Loot/cabinet-sw_tower-1", "瞭望塔柱子上刻的字", "Carving on the lookout post",
                "「护林第十二年。今天没火。」",
                "Twelfth year on fire watch. No fires today."),
            new Entry("POI/field-88", "移民纪念碑", "Resettlement monument",
                "「老镇一千三百一十二口，迁至下游新街。」下面密密麻麻的名字，有几个被人用手摸得发亮。",
                "All 1,312 residents moved downstream to New Street. A few names among the hundreds have been rubbed shiny."),
            new Entry("Loot/cabinet-s_tea-0", "茶馆的账本", "Teahouse ledger",
                "「逢场三日，茶钱照旧。搬下来那年头一场，没收钱。」",
                "Three days of market, tea at the usual price. No charge at the first market after we moved."),
            new Entry("Loot/cabinet-s_post-0", "邮电所没寄出的信", "Unsent letter at the post office",
                "「妈：新街的房子朝南，就是看不见原先那棵黄桷树了。水底下它应该还在吧。」",
                "Ma, the new house faces south. I just miss that big fig tree. It must still be there under the water."),
            new Entry("Loot/cabinet-s_shrine-0", "祠堂墙上的老照片", "Old photograph in the ancestral hall",
                "「老镇码头，修坝前一年摄。」照片里的河比现在窄。",
                "The old pier, one year before construction began. The river looks narrower."),
            new Entry("Loot/cabinet-se_museum-0", "坝史馆第一展厅的展板", "First gallery plaque",
                "「此坝初建时只有编号。自那年起，坝顶夜夜明月不落，乡人称奇，遂名望月坝。」",
                "At first the dam had only a number. Then the moon stopped setting over its crest. The locals called it Moonwatch Dam."),
            new Entry("Loot/cabinet-se_sand-0", "沙盘厅讲台上的讲解词", "Notes on the lectern",
                "「各位游客，请看坝顶——那轮月亮，从来不落。（此处停顿，等掌声）」",
                "Everyone, look up at the crest. That moon never sets. (Pause for applause.)"),
            new Entry("Loot/cabinet-se_hall-0", "游客中心的留言簿", "Visitor book",
                "「来了三回，月亮回回都在同一个地方。神了。」",
                "My third visit. The moon is in exactly the same place every time. Incredible."),
            new Entry("Interact/original_folio", "地下库房档案柜里的坝史原稿", "Original history in the archive",
                "「明月不落」四个字下面，红笔批着一行：「小马这稿子写得像真事。改名一事，宣传口径从此统一，原编号封存。」",
                "Beneath \"the moon never sets\" a red marginal note reads: \"Young Ma drafted this convincingly enough. Use this account for the renaming from now on; seal the old dam number.\""),
            new Entry("Loot/cabinet-e_main-0", "主控楼一层的值班记录", "Main building night log",
                "「二十三点零五分，月亮位置不变。二十三点十分，位置不变。二十三点十五分，位置不变。」",
                "23:05. Moon stationary. 23:10. No change. 23:15. No change."),
            new Entry("Loot/cabinet-e_weather-0", "气象观测小屋的观测本", "Weather station notebook",
                "「今晚有云。云遮住了月亮，测距仪照样有回波。」",
                "Cloudy tonight. The clouds covered the moon. The range finder still gave a return."),
            new Entry("Loot/cabinet-e_main-2", "站长室的批文", "Order in the director's office",
                "「本站建于望月坝改名之后，专为测此月；满二十年经费结项。——另：地下观测井深处禁止非值班人员进入，站长望舒签。」",
                "This station was built after the dam was renamed, solely to measure this moon. Funding ends at twenty years. — Note: the lower shaft is off-limits to anyone not on shift. Signed, Chief Wangshu."),
            new Entry("Interact/last_page", "观测室井底的最后一页", "Last page at the bottom of the shaft",
                "最后一页只剩半行被红笔圈死的数据：「23:40，激光回波：412.6 米，方位正指坝下片场棚顶。起风时晃了三寸。」底下笔迹骤然歪斜：「十九年零十一个月。望舒今天把我的名字从值夜表上划掉了。」",
                "Half a line remains on the last page, ringed hard in red ink: \"23:40. Laser return: 412.6 m — dead on the film set roof below the dam. Swayed three inches in the wind.\" Below, the hand goes crooked: \"Nineteen years and eleven months. Wangshu crossed my name off the night roster today.\""),
        };

        internal static readonly string[] Keys =
        {
            "BossRushMoonwatchZones_Dust", "BossRushMoonwatchZones_Pens", "BossRushMoonwatchZones_Street",
            "BossRushMoonwatchZones_Museum", "BossRushMoonwatchZones_Station", "BossRushMoonwatchZones_Moon"
        };

        internal static void Inject()
        {
            string[] cn = { "灰场", "兽栏", "老街", "坝史馆", "测月站", "望月" };
            string[] en = { "Ash Yard", "The Pens", "Old Street", "Dam Museum", "Lunar Survey Station", "Moonwatch" };
            for (int i = 0; i < Keys.Length; i++)
            {
                string key = "Note_" + Keys[i];
                LocalizationHelper.InjectLocalization(key + "_Title", L10n.T(cn[i], en[i]));
                string text = "";
                int first = i == 5 ? 19 : i * 4;
                int count = i == 5 ? 1 : i == 4 ? 3 : 4;
                for (int j = first; j < first + count; j++)
                {
                    var e = All[j];
                    if (j != first) text += "\n\n";
                    text += L10n.T(e.Zh, e.En) + "\n" + L10n.T(e.TextZh, e.TextEn);
                }
                LocalizationHelper.InjectLocalization(key + "_Content", text);
            }
        }
    }

    internal sealed partial class MoonwatchSession
    {
        private void BindFindings()
        {
            for (int n = 0; n < MoonwatchFindings.All.Length; n++)
            {
                int i = n;
                var entry = MoonwatchFindings.All[n];
                AtSite(entry.Path, "Note" + i, () => L10n.T(entry.Zh, entry.En),
                    () => (Zones.Current.Findings & (1 << i)) == 0, () => ReadFinding(i),
                    i == 15 ? "archive" : i == 19 ? "obs4" : "main", false);
            }
        }

        private void ReadFinding(int i)
        {
            if (!Zones.Change(d =>
            {
                d.Findings |= 1 << i;
                d.Notes = MoonwatchRules.Notebook(d.Findings);
            })) return;
            var e = MoonwatchFindings.All[i];
            Status(L10n.T(e.TextZh, e.TextEn), false);
        }
    }
}
