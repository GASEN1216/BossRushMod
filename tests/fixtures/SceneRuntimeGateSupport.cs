// 仅供隔离 fixture 编译 SceneRuntimeGate；不模拟这些非本次测试目标的游戏服务。
// 官方 LevelManager 的最小替身：私有静态 instance 是官方缓存字段（场景门按反射直接读它，不扫描）；
// Instance 计数用来证明「没有关卡服务时每秒最多扫一次」。
public sealed class LevelManager
{
    private static LevelManager instance;
    public static int InstanceReads;
    public static LevelManager Instance { get { InstanceReads++; return instance; } }
    public static void SetForFixture(LevelManager value) { instance = value; }
}
public sealed class SceneLoader
{
    public static SceneLoader Instance;
    public static bool IsSceneLoading;
    public Duckov.Utilities.SceneReference defaultCurtainScene;
}
namespace Duckov.Scenes
{
    public sealed class MultiSceneCore
    {
        public static MultiSceneCore Instance;
        public bool IsLoading;
    }
}
namespace Duckov.Utilities
{
    public sealed class SceneReference { public string Name; }
    public sealed class SceneManagementSettings
    {
        public SceneReference MainMenuScene = new SceneReference { Name = "MainMenu" };
        public SceneReference FailLoadingScreenScene = new SceneReference { Name = "FailLoadingScreen" };
        public SceneReference EvacuateScreenScene = new SceneReference { Name = "EvacuateScreen" };
    }
    public static class GameplayDataSettings
    {
        public static SceneManagementSettings SceneManagement = new SceneManagementSettings();
    }
}
