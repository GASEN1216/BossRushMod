using UnityEngine.SceneManagement;

namespace BossRush
{
    internal struct SceneRuntimeContext
    {
        public readonly Scene Scene;
        public readonly LoadSceneMode LoadMode;
        public readonly string SceneName;
        public readonly int SceneBuildIndex;
        // 黑幕、主菜单等没有关卡的场景，读一次 Main / Instance 就会全场查找一次。
        // 只在非游戏场景共享缺失结果，附加加载时已有的关卡仍照常处理。
        internal readonly bool NoLevelManager;

        public SceneRuntimeContext(Scene scene, LoadSceneMode loadMode)
        {
            Scene = scene;
            LoadMode = loadMode;
            SceneName = scene.name;
            SceneBuildIndex = scene.buildIndex;
            NoLevelManager = !SceneRuntimeGate.IsGameplaySceneName(SceneName)
                && !SceneRuntimeGate.HasLevelManagerThrottled(SceneName);
        }
    }
}
