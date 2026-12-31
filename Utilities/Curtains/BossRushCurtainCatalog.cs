namespace BossRush
{
    /// <summary>自有内容切图过场用哪一套小景。None 表示不归我们管，官方幕布照旧。</summary>
    internal enum BossRushCurtainTheme { None, SkyIsland, Tidegate, LastShift, Arena, Zombie, Moonwatch, Myriad }

    /// <summary>出发、撤离回来、倒下回来。万间倒下有独立的合门画，其余主题复用归来远景。</summary>
    internal enum BossRushCurtainVariant { Go, Back, Fallen }

    /// <summary>路由判据：全部在调用官方 SceneLoader.LoadScene 的那一刻读出，纯数据，便于离线回归。</summary>
    internal struct BossRushCurtainRouteInput
    {
        /// <summary>目标是哪张 Mod 独立出击图（sceneID）；不是就为 null。</summary>
        public string TargetRaidSceneId;
        /// <summary>人现在在哪张 Mod 独立出击图；不在就为 null。</summary>
        public string ActiveRaidSceneId;
        public bool TargetIsBase;
        public bool TargetIsMainMenu;
        /// <summary>人现在在基地：模式标志可能是上一局的残留，基地里只认「正要进」的意图。</summary>
        public bool InBase;
        /// <summary>调用方传的是官方阵亡幕布。</summary>
        public bool FailCurtain;
        public bool ZombieActive;
        public bool ZombiePending;
        public bool BossRushActive;
        public bool BossRushPending;
        /// <summary>模式在切图前已经清掉时（丧尸阵亡、交给官方撤离），离场一方事先留下的主题；只对回基地有效。</summary>
        public BossRushCurtainTheme HeldLeavingTheme;
        /// <summary>留下的离场是倒下：官方以空幕布回基地，FailCurtain 看不出来。</summary>
        public bool HeldLeavingFallen;
    }

    /// <summary>
    /// 自有内容切图幕布的目录：主题怎么判、资源叫什么、屏幕上写什么。
    /// 运行时由 <see cref="BossRushCurtainRuntimeModule"/> 消费；这里不碰 Unity 对象。
    /// </summary>
    internal static class BossRushCurtainCatalog
    {
        /// <summary>幕布包：作者工程 `BossRushCurtainBuilder.BuildAndExit` 生成，每个主题一个小景预制体加两张远景。</summary>
        internal const string BundleRelativePath = "Assets/arenas/bossrush_curtains";

        internal static bool TryRoute(BossRushCurtainRouteInput input, out BossRushCurtainTheme theme, out BossRushCurtainVariant variant)
        {
            theme = BossRushCurtainTheme.None;
            variant = BossRushCurtainVariant.Go;
            if (input.TargetIsMainMenu) return false;

            // 去自己的图：按目标定主题。
            theme = ThemeOfRaid(input.TargetRaidSceneId);
            if (theme != BossRushCurtainTheme.None) return true;

            // 从自己的图出来（撤离或倒下）：按所在地定主题。
            BossRushCurtainVariant leaving = input.FailCurtain ? BossRushCurtainVariant.Fallen : BossRushCurtainVariant.Back;
            theme = ThemeOfRaid(input.ActiveRaidSceneId);
            if (theme != BossRushCurtainTheme.None) { variant = leaving; return true; }

            // 模式已先清掉的离场：按事先留下的主题回基地。
            if (input.TargetIsBase && input.HeldLeavingTheme != BossRushCurtainTheme.None)
            {
                theme = input.HeldLeavingTheme;
                variant = input.HeldLeavingFallen ? BossRushCurtainVariant.Fallen : leaving;
                return true;
            }

            // 模式局：丧尸先判，因为它也算 BossRush 系。
            if (!input.InBase && input.ZombieActive) return Mode(BossRushCurtainTheme.Zombie, input, out theme, out variant);
            if (input.ZombiePending && !input.TargetIsBase) { theme = BossRushCurtainTheme.Zombie; return true; }
            if (!input.InBase && input.BossRushActive) return Mode(BossRushCurtainTheme.Arena, input, out theme, out variant);
            if (input.BossRushPending && !input.TargetIsBase) { theme = BossRushCurtainTheme.Arena; return true; }
            return false;
        }

        private static bool Mode(BossRushCurtainTheme mode, BossRushCurtainRouteInput input, out BossRushCurtainTheme theme, out BossRushCurtainVariant variant)
        {
            theme = mode;
            variant = input.FailCurtain ? BossRushCurtainVariant.Fallen
                : input.TargetIsBase ? BossRushCurtainVariant.Back : BossRushCurtainVariant.Go;
            return true;
        }

        internal static BossRushCurtainTheme ThemeOfRaid(string sceneId)
        {
            switch (sceneId)
            {
                case SkyIslandSceneReferenceBridge.SceneId: return BossRushCurtainTheme.SkyIsland;
                case TidegateRaidScene.SceneId: return BossRushCurtainTheme.Tidegate;
                case LastShiftRaidScene.SceneId: return BossRushCurtainTheme.LastShift;
                case MoonwatchRaidScene.SceneId: return MoonwatchRaidScene.Enabled ? BossRushCurtainTheme.Moonwatch : BossRushCurtainTheme.None;
                case MyriadRaidScene.SceneId: return MyriadRaidScene.Enabled ? BossRushCurtainTheme.Myriad : BossRushCurtainTheme.None;
                default: return BossRushCurtainTheme.None;
            }
        }

        /// <summary>包里的资源名用小写主题键：小景 `curtain_set_<键>`，远景 `curtain_backdrop_<键>_go|back`（与画师清单同名）。</summary>
        internal static string Key(BossRushCurtainTheme theme)
        {
            switch (theme)
            {
                case BossRushCurtainTheme.SkyIsland: return "skyisland";
                case BossRushCurtainTheme.Tidegate: return "tidegate";
                case BossRushCurtainTheme.LastShift: return "lastshift";
                case BossRushCurtainTheme.Moonwatch: return "moonwatch";
                case BossRushCurtainTheme.Myriad: return "myriad";
                case BossRushCurtainTheme.Arena: return "arena";
                case BossRushCurtainTheme.Zombie: return "zombie";
                default: return null;
            }
        }

        internal static string SetAssetName(BossRushCurtainTheme theme) { return "curtain_set_" + Key(theme); }

        /// <summary>
        /// 地图重做以后，它的小景单独成包（`<键>_curtain`），跟着那张图走，不用连别的主题一起重打。
        /// 万间的小景和三张远景都在自己的包里。其他主题可回退到公共包，远景也取公共包。
        /// </summary>
        internal static string OwnSetBundle(BossRushCurtainTheme theme) { return "Assets/arenas/" + Key(theme) + "_curtain"; }

        internal static string BackdropAssetName(BossRushCurtainTheme theme, BossRushCurtainVariant variant)
        {
            if (theme == BossRushCurtainTheme.Myriad && variant == BossRushCurtainVariant.Fallen)
                return "curtain_backdrop_myriad_fallen";
            return "curtain_backdrop_" + Key(theme) + (variant == BossRushCurtainVariant.Go ? "_go" : "_back");
        }

        /// <summary>大字与小字，口吻照官方幕布（「出发！ / 嘎嘎搜刮」）：大字是一句动作，小字只写看见的事，不讲机制。取用时按当前语言解析。</summary>
        internal static void Lines(BossRushCurtainTheme theme, BossRushCurtainVariant variant, out string title, out string small)
        {
            switch (theme)
            {
                case BossRushCurtainTheme.SkyIsland:
                    Pick(variant, out title, out small,
                        "上岛！", "Up We Go!", "云海那头有人点了灯", "Someone lit a lantern across the clouds",
                        "回航", "Sailing Home", "回头看，群岛的灯一盏盏亮了", "Behind you, the isles light up one by one",
                        "噶在云上了", "Lost in the Clouds", "醒来时，已经在地堡", "You wake up back in the bunker");
                    return;
                case BossRushCurtainTheme.Tidegate:
                    Pick(variant, out title, out small,
                        "赶潮！", "Catch the Tide!", "退潮了，滩涂露了出来", "Low tide. The mudflats are out",
                        "上岸", "Ashore", "潮水又涨上来了", "The tide is coming back in",
                        "被潮水卷走", "Swept Away", "醒来时，鞋里还有沙", "You wake up with sand in your boots");
                    return;
                case BossRushCurtainTheme.Moonwatch:
                    Pick(variant, out title, out small,
                        "上车！", "All Aboard!", "车窗外，挂着那只假月亮", "The prop moon hangs past the window",
                        "答到", "Present!", "铜铃一响，人头对上了", "One chime. The headcount matches",
                        "少了一个", "One Short", "芦苇把脚印盖住了", "Reeds close over your tracks");
                    return;
                case BossRushCurtainTheme.Myriad:
                    Pick(variant, out title, out small,
                        "门后还有门！", "Door After Door!", "墙那边，有人在敲鼓", "Someone is drumming behind the wall",
                        "到家！", "This One's Mine!", "推开门，还是自己那张床", "Your own bed, right where you left it",
                        "住下了", "Checked In", "楼里又多了一间屋", "The house has one more room now");
                    return;
                case BossRushCurtainTheme.LastShift:
                    Pick(variant, out title, out small,
                        "赶末班车！", "Catch the Last Train!", "探照灯刚亮起来", "The floodlights are just coming on",
                        "收工", "Shift's Over", "末班车开走了", "The last train pulls away",
                        "误点了", "Missed the Train", "下一班，再来", "Next one, then");
                    return;
                case BossRushCurtainTheme.Arena:
                    Pick(variant, out title, out small,
                        "上擂台！", "Into the Ring!", "报名石上又多了个名字", "One more name on the stone",
                        "下擂台", "Out of the Ring", "彩纸还在飘", "Confetti still drifting down",
                        "被打下擂台", "Knocked Out", "冠军的甲还挂在那儿", "The champion's armor still hangs there");
                    return;
                case BossRushCurtainTheme.Zombie:
                    Pick(variant, out title, out small,
                        "进城！", "Into Town!", "天黑了，城里起了烟", "Night falls. Smoke over the town",
                        "活着回来了", "Made It Out", "天亮了", "Dawn breaks",
                        "被尸潮吞了", "Overrun", "天还是会亮的", "Dawn comes anyway");
                    return;
                default:
                    title = small = string.Empty;
                    return;
            }
        }

        private static void Pick(BossRushCurtainVariant variant, out string title, out string small,
            string goZh, string goEn, string goSmallZh, string goSmallEn,
            string backZh, string backEn, string backSmallZh, string backSmallEn,
            string fallZh, string fallEn, string fallSmallZh, string fallSmallEn)
        {
            switch (variant)
            {
                case BossRushCurtainVariant.Back:
                    title = L10n.T(backZh, backEn); small = L10n.T(backSmallZh, backSmallEn); return;
                case BossRushCurtainVariant.Fallen:
                    title = L10n.T(fallZh, fallEn); small = L10n.T(fallSmallZh, fallSmallEn); return;
                default:
                    title = L10n.T(goZh, goEn); small = L10n.T(goSmallZh, goSmallEn); return;
            }
        }

        /// <summary>大字上方的一行地名，和地图里的叫法一致。</summary>
        internal static string Place(BossRushCurtainTheme theme)
        {
            switch (theme)
            {
                case BossRushCurtainTheme.SkyIsland: return L10n.T("晴岚群岛 · 登云码头", "Qinglan Isles · Cloudrise Dock");
                case BossRushCurtainTheme.Tidegate: return L10n.T("潮闸镇", "Tidegate");
                case BossRushCurtainTheme.LastShift: return L10n.T("末班编组站", "Last Shift Yard");
                case BossRushCurtainTheme.Moonwatch: return L10n.T("望月川", "Moonwatch Vale");
                case BossRushCurtainTheme.Myriad: return MyriadRaidScene.DisplayName;
                case BossRushCurtainTheme.Arena: return L10n.T("BossRush 擂台", "BossRush Arena");
                case BossRushCurtainTheme.Zombie: return L10n.T("末日丧尸", "Zombie Mode");
                default: return string.Empty;
            }
        }

        /// <summary>大字右边那方朱印里的一个字。印文不随语言变：它是图章，不是说明。</summary>
        internal static string SealGlyph(BossRushCurtainTheme theme)
        {
            switch (theme)
            {
                case BossRushCurtainTheme.SkyIsland: return "云";
                case BossRushCurtainTheme.Tidegate: return "潮";
                case BossRushCurtainTheme.LastShift: return "站";
                case BossRushCurtainTheme.Moonwatch: return "川";
                case BossRushCurtainTheme.Myriad: return "间";
                case BossRushCurtainTheme.Arena: return "擂";
                case BossRushCurtainTheme.Zombie: return "尸";
                default: return null;
            }
        }

        /// <summary>
        /// 小景所用自研着色器的光照全局量前缀（`<前缀>LightingEnabled / SunDirection / SunColor / AmbientColor`）；用官方着色器的主题返回 null。
        /// 擂台与尸潮没有自己的地图，小景借潮闸镇的沙滩和镇口马路切出来（作者工程 curtain_sets.json），所以读潮闸镇的那组。
        /// </summary>
        internal static string LightingPrefix(BossRushCurtainTheme theme)
        {
            switch (theme)
            {
                case BossRushCurtainTheme.SkyIsland: return "_SkyIsland";
                case BossRushCurtainTheme.Tidegate:
                case BossRushCurtainTheme.Arena:
                case BossRushCurtainTheme.Zombie: return "_Tidegate";
                case BossRushCurtainTheme.LastShift: return "_LastShift";
                case BossRushCurtainTheme.Moonwatch: return "_Moonwatch";
                default: return null;
            }
        }
    }
}
