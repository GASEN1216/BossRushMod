using System;
using BossRush;

// 自有内容切图幕布的路由回归：直接编译生产 Utilities/Curtains/BossRushCurtainCatalog.cs（纯数据，无 Unity），
// 逐条断言「哪种切图换哪张幕布」：去自己的图按目标定主题，从自己的图出来按所在地定主题，
// 模式局丧尸先于 BossRush 判，基地里只认「正要进」的意图，回主菜单与无关切图一律交还官方。
internal static class Program
{
    private static int failures;

    private static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
        if (!ok) failures++;
    }

    private static void Route(string what, BossRushCurtainRouteInput input, BossRushCurtainTheme theme, BossRushCurtainVariant variant)
    {
        BossRushCurtainTheme gotTheme;
        BossRushCurtainVariant gotVariant;
        bool routed = BossRushCurtainCatalog.TryRoute(input, out gotTheme, out gotVariant);
        Check(routed && gotTheme == theme && gotVariant == variant,
            what + " → " + (routed ? gotTheme + "/" + gotVariant : "官方幕布") + "（应为 " + theme + "/" + variant + "）");
    }

    private static void Official(string what, BossRushCurtainRouteInput input)
    {
        BossRushCurtainTheme gotTheme;
        BossRushCurtainVariant gotVariant;
        bool routed = BossRushCurtainCatalog.TryRoute(input, out gotTheme, out gotVariant);
        Check(!routed, what + " → " + (routed ? gotTheme + "/" + gotVariant : "官方幕布") + "（应为官方幕布）");
    }

    private static int Main()
    {
        string sky = SkyIslandSceneReferenceBridge.SceneId, tide = TidegateRaidScene.SceneId, yard = LastShiftRaidScene.SceneId;

        // 去自己的图：按目标定主题，一律「出发」；目标优先于残留的模式标志。
        string vale = MoonwatchRaidScene.SceneId;
        Official("未开启的望月川", new BossRushCurtainRouteInput { TargetRaidSceneId = vale, InBase = true });
        MoonwatchRaidScene.Enabled = true;
        Route("基地进望月川", new BossRushCurtainRouteInput { TargetRaidSceneId = vale, InBase = true }, BossRushCurtainTheme.Moonwatch, BossRushCurtainVariant.Go);
        Route("望月川返航", new BossRushCurtainRouteInput { ActiveRaidSceneId = vale, TargetIsBase = true }, BossRushCurtainTheme.Moonwatch, BossRushCurtainVariant.Back);
        Route("望月川倒下", new BossRushCurtainRouteInput { ActiveRaidSceneId = vale, FailCurtain = true, TargetIsBase = true }, BossRushCurtainTheme.Moonwatch, BossRushCurtainVariant.Fallen);
        Check(BossRushCurtainCatalog.SetAssetName(BossRushCurtainTheme.Moonwatch) == "curtain_set_moonwatch", "望月川小景");
        Check(BossRushCurtainCatalog.BackdropAssetName(BossRushCurtainTheme.Moonwatch, BossRushCurtainVariant.Fallen) == "curtain_backdrop_moonwatch_back", "望月川倒下远景");
        string house = MyriadRaidScene.SceneId;
        var myriad = BossRushCurtainTheme.Myriad;
        Official("未开启的万间", new BossRushCurtainRouteInput { TargetRaidSceneId = house, InBase = true });
        MyriadRaidScene.Enabled = true;
        Route("基地纸门进万间", new BossRushCurtainRouteInput { TargetRaidSceneId = house, InBase = true, ZombieActive = true }, myriad, BossRushCurtainVariant.Go);
        Route("万间撤离", new BossRushCurtainRouteInput { ActiveRaidSceneId = house, TargetIsBase = true }, myriad, BossRushCurtainVariant.Back);
        Route("万间阵亡", new BossRushCurtainRouteInput { ActiveRaidSceneId = house, TargetIsBase = true, FailCurtain = true }, myriad, BossRushCurtainVariant.Fallen);
        Official("万间退出游戏", new BossRushCurtainRouteInput { ActiveRaidSceneId = house, TargetIsMainMenu = true });
        Check(BossRushCurtainCatalog.OwnSetBundle(myriad) == "Assets/arenas/myriad_curtain"
            && BossRushCurtainCatalog.SetAssetName(myriad) == "curtain_set_myriad"
            && BossRushCurtainCatalog.SealGlyph(myriad) == "间", "万间幕布包、小景、朱印");
        Check(BossRushCurtainCatalog.BackdropAssetName(myriad, BossRushCurtainVariant.Go) == "curtain_backdrop_myriad_go"
            && BossRushCurtainCatalog.BackdropAssetName(myriad, BossRushCurtainVariant.Back) == "curtain_backdrop_myriad_back"
            && BossRushCurtainCatalog.BackdropAssetName(myriad, BossRushCurtainVariant.Fallen) == "curtain_backdrop_myriad_fallen", "万间三种结局各一张远景");
        foreach (bool english in new[] { false, true })
        {
            L10n.English = english;
            var titles = english ? new[] { "Door After Door!", "This One's Mine!", "Checked In" } : new[] { "门后还有门！", "到家！", "住下了" };
            var subtitles = english ? new[] { "Someone is drumming behind the wall", "Your own bed, right where you left it", "The house has one more room now" }
                : new[] { "墙那边，有人在敲鼓", "推开门，还是自己那张床", "楼里又多了一间屋" };
            foreach (BossRushCurtainVariant v in Enum.GetValues(typeof(BossRushCurtainVariant)))
            {
                string title, small;
                BossRushCurtainCatalog.Lines(myriad, v, out title, out small);
                Check(title == titles[(int)v] && small == subtitles[(int)v], "万间 " + v + " " + title);
            }
        }
        L10n.English = false;
        Route("基地进天空岛", new BossRushCurtainRouteInput { TargetRaidSceneId = sky, InBase = true }, BossRushCurtainTheme.SkyIsland, BossRushCurtainVariant.Go);
        Route("基地进潮闸镇", new BossRushCurtainRouteInput { TargetRaidSceneId = tide, InBase = true }, BossRushCurtainTheme.Tidegate, BossRushCurtainVariant.Go);
        Route("基地进末班编组站", new BossRushCurtainRouteInput { TargetRaidSceneId = yard, InBase = true }, BossRushCurtainTheme.LastShift, BossRushCurtainVariant.Go);
        Route("模式残留时进潮闸镇仍按目标", new BossRushCurtainRouteInput { TargetRaidSceneId = tide, InBase = true, BossRushActive = true, ZombieActive = true }, BossRushCurtainTheme.Tidegate, BossRushCurtainVariant.Go);

        // 从自己的图出来：撤离是「归来」，带官方阵亡幕布是「倒下」。
        Route("天空岛撤离回基地", new BossRushCurtainRouteInput { ActiveRaidSceneId = sky, TargetIsBase = true }, BossRushCurtainTheme.SkyIsland, BossRushCurtainVariant.Back);
        Route("潮闸镇撤离回基地", new BossRushCurtainRouteInput { ActiveRaidSceneId = tide, TargetIsBase = true }, BossRushCurtainTheme.Tidegate, BossRushCurtainVariant.Back);
        Route("编组站倒下回基地", new BossRushCurtainRouteInput { ActiveRaidSceneId = yard, TargetIsBase = true, FailCurtain = true }, BossRushCurtainTheme.LastShift, BossRushCurtainVariant.Fallen);
        Route("天空岛倒下回基地", new BossRushCurtainRouteInput { ActiveRaidSceneId = sky, TargetIsBase = true, FailCurtain = true }, BossRushCurtainTheme.SkyIsland, BossRushCurtainVariant.Fallen);

        // 模式局：基地里只认「正要进」的意图；局内按方向分出发 / 归来 / 倒下；丧尸先于 BossRush。
        Route("基地进 BossRush", new BossRushCurtainRouteInput { InBase = true, BossRushPending = true }, BossRushCurtainTheme.Arena, BossRushCurtainVariant.Go);
        Route("基地进末日丧尸", new BossRushCurtainRouteInput { InBase = true, ZombiePending = true }, BossRushCurtainTheme.Zombie, BossRushCurtainVariant.Go);
        Route("两种意图都在时丧尸优先", new BossRushCurtainRouteInput { InBase = true, ZombiePending = true, BossRushPending = true }, BossRushCurtainTheme.Zombie, BossRushCurtainVariant.Go);
        Route("BossRush 局内回基地", new BossRushCurtainRouteInput { BossRushActive = true, TargetIsBase = true }, BossRushCurtainTheme.Arena, BossRushCurtainVariant.Back);
        Route("BossRush 局内倒下", new BossRushCurtainRouteInput { BossRushActive = true, TargetIsBase = true, FailCurtain = true }, BossRushCurtainTheme.Arena, BossRushCurtainVariant.Fallen);
        Route("BossRush 局内换下一张图", new BossRushCurtainRouteInput { BossRushActive = true }, BossRushCurtainTheme.Arena, BossRushCurtainVariant.Go);
        Route("丧尸局内回基地", new BossRushCurtainRouteInput { ZombieActive = true, BossRushActive = true, TargetIsBase = true }, BossRushCurtainTheme.Zombie, BossRushCurtainVariant.Back);
        Route("丧尸局内倒下", new BossRushCurtainRouteInput { ZombieActive = true, TargetIsBase = true, FailCurtain = true }, BossRushCurtainTheme.Zombie, BossRushCurtainVariant.Fallen);

        // 模式先清掉再切图：丧尸阵亡（空幕布回基地）与交给官方撤离，按离场一方留下的主题演归来或倒下；只对回基地有效。
        Route("丧尸阵亡模式已清回基地", new BossRushCurtainRouteInput { TargetIsBase = true, HeldLeavingTheme = BossRushCurtainTheme.Zombie, HeldLeavingFallen = true }, BossRushCurtainTheme.Zombie, BossRushCurtainVariant.Fallen);
        Route("丧尸交给官方撤离回基地", new BossRushCurtainRouteInput { TargetIsBase = true, HeldLeavingTheme = BossRushCurtainTheme.Zombie }, BossRushCurtainTheme.Zombie, BossRushCurtainVariant.Back);
        Route("留下的离场带官方阵亡幕布也是倒下", new BossRushCurtainRouteInput { TargetIsBase = true, FailCurtain = true, HeldLeavingTheme = BossRushCurtainTheme.Zombie }, BossRushCurtainTheme.Zombie, BossRushCurtainVariant.Fallen);
        Official("留下的离场但回主菜单", new BossRushCurtainRouteInput { TargetIsMainMenu = true, HeldLeavingTheme = BossRushCurtainTheme.Zombie, HeldLeavingFallen = true });
        Official("留下的离场但目标不是基地", new BossRushCurtainRouteInput { HeldLeavingTheme = BossRushCurtainTheme.Zombie });

        // 交还官方：回主菜单、基地里残留的模式标志、意图指向基地、与我们无关的切图。
        Official("天空岛里回主菜单", new BossRushCurtainRouteInput { ActiveRaidSceneId = sky, TargetIsMainMenu = true });
        Official("模式局里回主菜单", new BossRushCurtainRouteInput { BossRushActive = true, TargetIsMainMenu = true });
        Official("基地里模式标志是上一局残留", new BossRushCurtainRouteInput { InBase = true, BossRushActive = true, ZombieActive = true });
        Official("意图在但目标是基地", new BossRushCurtainRouteInput { InBase = true, BossRushPending = true, ZombiePending = true, TargetIsBase = true });
        Official("基地去官方出击图", new BossRushCurtainRouteInput { InBase = true });
        Official("官方图倒下回基地", new BossRushCurtainRouteInput { TargetIsBase = true, FailCurtain = true });
        Official("未知场景 ID", new BossRushCurtainRouteInput { TargetRaidSceneId = "SomethingElse", InBase = true });

        // 资源名与画师清单同名；每个主题都有地名、印文与双语的大字小字。
        Check(BossRushCurtainCatalog.SetAssetName(BossRushCurtainTheme.Tidegate) == "curtain_set_tidegate", "小景资源名");
        Check(BossRushCurtainCatalog.BackdropAssetName(BossRushCurtainTheme.Zombie, BossRushCurtainVariant.Fallen) == "curtain_backdrop_zombie_back", "倒下复用归来的远景");
        Check(BossRushCurtainCatalog.BackdropAssetName(BossRushCurtainTheme.Arena, BossRushCurtainVariant.Go) == "curtain_backdrop_arena_go", "出发远景资源名");
        Check(BossRushCurtainCatalog.Key(BossRushCurtainTheme.None) == null, "None 没有资源键");
        // 地图自己的小景包按 <键>_curtain 认，文件名与 compile_official.bat 的部署段、发布清单一致
        Check(BossRushCurtainCatalog.OwnSetBundle(BossRushCurtainTheme.LastShift) == "Assets/arenas/lastshift_curtain", "末班编组站自己的小景包");
        Check(BossRushCurtainCatalog.OwnSetBundle(BossRushCurtainTheme.SkyIsland) == "Assets/arenas/skyisland_curtain", "天空岛自己的小景包");
        foreach (BossRushCurtainTheme theme in new[] { BossRushCurtainTheme.SkyIsland, BossRushCurtainTheme.Tidegate, BossRushCurtainTheme.LastShift, BossRushCurtainTheme.Moonwatch, BossRushCurtainTheme.Arena, BossRushCurtainTheme.Zombie })
        {
            Check(!string.IsNullOrEmpty(BossRushCurtainCatalog.SealGlyph(theme)) && BossRushCurtainCatalog.SealGlyph(theme).Length == 1, theme + " 印文是一个字");
            Check(!string.IsNullOrEmpty(BossRushCurtainCatalog.LightingPrefix(theme)), theme + " 小景着色器有光照前缀");
            foreach (BossRushCurtainVariant variant in new[] { BossRushCurtainVariant.Go, BossRushCurtainVariant.Back, BossRushCurtainVariant.Fallen })
            {
                string zhTitle, zhSmall, enTitle, enSmall;
                L10n.English = false; BossRushCurtainCatalog.Lines(theme, variant, out zhTitle, out zhSmall); string zhPlace = BossRushCurtainCatalog.Place(theme);
                L10n.English = true; BossRushCurtainCatalog.Lines(theme, variant, out enTitle, out enSmall); string enPlace = BossRushCurtainCatalog.Place(theme);
                L10n.English = false;
                Check(zhTitle.Length > 0 && zhSmall.Length > 0 && enTitle.Length > 0 && enSmall.Length > 0 && zhTitle != enTitle && zhPlace != enPlace,
                    theme + "/" + variant + " 中英文案齐全且取用时按语言解析");
            }
        }

        Console.WriteLine(failures == 0 ? "BossRushCurtainRoute: PASS" : "BossRushCurtainRoute: FAIL " + failures);
        return failures == 0 ? 0 : 1;
    }
}
