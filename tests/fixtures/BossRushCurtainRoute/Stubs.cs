// 幕布路由回归的宿主替身：只有目录文件用到的三个场景 ID 与双语取字。ID 与生产常量同值。
namespace BossRush
{
    internal static class SkyIslandSceneReferenceBridge { internal const string SceneId = "BossRush_SkyIsland"; }
    internal static class TidegateRaidScene { internal const string SceneId = "BossRush_Tidegate"; }
    internal static class MoonwatchRaidScene { internal const string SceneId = "BossRush_Moonwatch"; internal static bool Enabled; }
    internal static class LastShiftRaidScene { internal const string SceneId = "BossRush_LastShiftYard"; }

    public static class L10n
    {
        public static bool English;
        public static string T(string cn, string en) { return English ? en : cn; }
    }
}
