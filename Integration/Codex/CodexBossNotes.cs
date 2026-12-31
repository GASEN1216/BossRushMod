// ============================================================================
// CodexBossNotes.cs - 鸭皇图鉴详情页的「见闻线索 / 考古手记」文案
// ============================================================================
// 注意：严禁命名方法为 GetEncounterHint（CodexPresentationGuard 禁用）。
// 未解锁给出沉浸式寻踪线索，已解锁给出背景见闻与机制/部位暗线；
// 其余普通条目返回 null，详情页保持留白。
// ============================================================================

namespace BossRush
{
    internal static class CodexBossNotes
    {
        internal static string ResolveBossNote(string key, bool unlocked)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var row = MyriadIllustrations.ByKey(key);
            if (row != null) return row.Description(unlocked);

            // ---- 三只岚使 ----
            if (key == "BossRush_StormEnvoy_Anchor")
            {
                return unlocked
                    ? L10n.T("沉在闸底多年的旧铁锚，借着岚潮重新立起。打断胸口金光可令它跪倒，码头那台老吊机落下的重货同样能砸停它的招式。",
                        "An old harbor anchor roused from the riverbed by the Storm Surge. Break the golden flare on its frame—or drop a load from the dock crane—to stagger it.")
                    : L10n.T("岚潮之后，在潮闸镇清干净一处风眼，留意码头水下传来的铁链声与新图钉。",
                        "After the Storm Surge, clear a wind-eye in Tidegate and listen for chains rattling beneath the wharf.");
            }
            if (key == "BossRush_StormEnvoy_Derail")
            {
                return unlocked
                    ? L10n.T("不在任何时刻表上的幽灵车头，沿断轨横冲直撞。抓住它亮金光的瞬间断势，或者留意它自己撞上铁轨死路。",
                        "A ghost locomotive absent from every timetable. Shatter its golden telegraph—or let it slam straight into its own dead track.")
                    : L10n.T("岚潮之后，在末班编组站清干净一处风眼，循着不该响起的汽笛去断轨那头找。",
                        "After the Storm Surge, clear a wind-eye in Last Shift Yard and follow the stray whistle toward the dead tracks.");
            }
            if (key == "BossRush_StormEnvoy_Longsail")
            {
                return unlocked
                    ? L10n.T("借云头滑行的焦黑旧帆，从高处俯压航路。它甩落在地的航标一旦点亮，火光会灼伤它的双眼，把它晃落地面。",
                        "A scorched old sail riding the high clouds. Light the beacons it drops—the flare blinds it and brings it crashing down.")
                    : L10n.T("岚潮之后，在天空岛清干净一处风眼，高处风声里会夹杂帆布骤然抖开的动静。",
                        "After the Storm Surge, clear a wind-eye on the Sky Islands and listen for canvas snapping overhead.");
            }

            // ---- 岚君 ----
            if (key == StormLordHost.NameKey)
            {
                return unlocked
                    ? L10n.T("盘踞望月川云隙的风暴巨龙。点亮山腰的纸月亮能让它怔住片刻；最后落手在它的眼、角、鳞或背脊，往往决定了它落下的那一件遗物。若拾得龙脊，可带回地堡找叮当。",
                        "The storm dragon coiled above Moonwatch Vale. Lighting the ridge's paper moon makes it freeze and stare; the last part you strike—eye, brow, back, or spine—shapes what it drops. Bring any Dragon Spine to Dingdang.")
                    : L10n.T("潮信、铁信、云信三风俱散后，望月川坝顶的水面上会立起一道通天风柱。",
                        "Once all three Storm Envoys fall, a tall column of wind rises over the reservoir water by Moonwatch Dam.");
            }

            // ---- 三只重做自定义 Boss 与沙暴冠军 ----
            if (key == DragonDescendantConfig.BOSS_NAME_KEY)
            {
                return unlocked
                    ? L10n.T("曾守在洞口灰烬边的幼龙后裔。复起后三连冲的第三下会顿半拍；必杀「归烬」蓄势吸灰时，退出火圈、躲墙后或掐准翻滚都能生还。",
                        "A dragon scion haunting the scorched cave mouth. Its third dash pauses half a beat; when it draws ash inward for Ash Return, clear the ring, take cover, or roll the wave.")
                    : L10n.T("零号区洞口外常有未熄的火光，草皮被烧黑了一大片。岚潮漫过后，它有时会在那里守着。",
                        "Firelight flickers outside the Ground Zero cave mouth over blackened grass. After the Surge, it sometimes keeps watch there.");
            }
            if (key == DragonKingConfig.BossNameKey)
            {
                return unlocked
                    ? L10n.T("云端暴怒的古龙，对那小子的灰味异常敏感。半血后吸气蓄势的「龙息横扫」威力极大，绕到背后、躲进掩体或翻滚穿火是唯一生路。",
                        "An ancient dragon raging in the clouds, keenly aware of the scion's ash. Past half health, break line of sight, flank behind it, or roll through Flame Sweep.")
                    : L10n.T("只有先在野外放倒过零号区的龙裔遗族，风暴区厚云里那道更响的怒吼才会现身。",
                        "Only after felling the Dragon Descendant out in the wild will the louder roar in the Storm Zone clouds reveal itself.");
            }
            if (key == PhantomWitchConfig.BossNameKey)
            {
                return unlocked
                    ? L10n.T("入夜在麦田里低吟的影子。二阶段起的「谢幕」会唤出三道分身同时落刀——唯有眼里泛着红光的那个，才是真身。",
                        "A whispering shade among the wheat after dusk. In Curtain Call, three silhouettes close in—only the one with red-lit eyes is real.")
                    : L10n.T("岚潮之后，切记别在半夜独自走近农场镇的麦田，风里会传来不像人声的歌谣。",
                        "After the Storm Surge, stay alert in the Farm Town wheat at night—something hums a lullaby that isn't human.");
            }
            if (key == "BossRush_Campaign_FinalBoss_Name")
            {
                return unlocked
                    ? L10n.T("沉睡在沙底的旧日冠军。风暴漫过后若被钩起，半血时会化沙成漏斗「流沙葬」——别被拖进中心，紧盯沙底双眼神光掐准翻滚。",
                        "An old champion resting under the dunes. Fished up after the Surge, it sinks into a Sand Burial funnel past half health—run clear of the core or time your roll to the glowing eyes.")
                    : L10n.T("听考古学家的师兄说，岚潮之后在农场镇水边甩竿，偶尔能把比人还高的沙影拽出水面。",
                        "Rumors say that after the Surge, casting a line in Farm Town can haul a towering shadow straight out of the sand beneath the water.");
            }

            return null;
        }
    }
}
