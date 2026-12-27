using System.Collections;
using UnityEngine;

namespace BossRush
{
    /// <summary>Integration-owned scene scheduling and delayed common NPC spawn flow.</summary>
    internal sealed partial class IntegrationRuntimeModule
    {
        private bool _uiArtReleaseSubscribed;

        private void SubscribeUiArtRelease()
        {
            if (_uiArtReleaseSubscribed) return;
            SceneLoader.onStartedLoadingScene += OnSceneLoadingReleaseUiArt;
            _uiArtReleaseSubscribed = true;
        }

        private void UnsubscribeUiArtRelease()
        {
            if (!_uiArtReleaseSubscribed) return;
            SceneLoader.onStartedLoadingScene -= OnSceneLoadingReleaseUiArt;
            _uiArtReleaseSubscribed = false;
        }

        /// <summary>
        /// 官方切图开始：放下界面美术的借出记录（关着的图鉴面板上留着的卡片、图鉴立绘、按路径取的压缩图）。
        /// 这之后官方用 Single 模式载入幕布场景，引擎顺带回收没人再引用的资源，
        /// 上一张图里翻过的立绘和插画不会一直占到进程结束。这里只放引用、不销毁，谁还在用就原样留着。
        /// 官方直接 Invoke 这个事件，回调里抛异常会打断整个切图流程，所以逐项隔离。
        /// </summary>
        private void OnSceneLoadingReleaseUiArt(SceneLoadingContext context)
        {
            SafeRuntime.Run("CodexView.ReleaseHiddenCards", CodexView.ReleaseHiddenCards);
            SafeRuntime.Run("CodexPortraitCache.ReleasePortraits", CodexPortraitCache.ReleasePortraits);
            SafeRuntime.Run("ModSprites.ReleaseBorrowed", ModSprites.ReleaseBorrowed);
        }

        internal void ScheduleWishRewardPoolWarmup()
        {
            _owner.StartCoroutine(WishFountainService.WarmupWishRewardPoolAfterDelay());
        }

        internal void ScheduleDelayedSpawnCommonNPCsInNormalMode(string sceneName)
        {
            _owner.StartCoroutine(DelayedSpawnCommonNPCsInNormalMode(sceneName));
        }

        private IEnumerator DelayedSpawnCommonNPCsInNormalMode(string sceneName)
        {
            // Wait until the scene and its level have initialized before spawning shared NPCs.
            const float maxWait = 10f;
            const float interval = 0.2f;
            float elapsed = 0f;

            while (elapsed < maxWait)
            {
                bool mainExists = ReadMainExistsWithWarning("DelayedSpawnCommonNPCsInNormalMode");
                bool levelInited = ReadLevelInitedWithWarning("DelayedSpawnCommonNPCsInNormalMode");

                if (mainExists && levelInited)
                {
                    break;
                }

                yield return new WaitForSeconds(interval);
                elapsed += interval;
            }

            // Give scene physics colliders time to finish loading.
            yield return new WaitForSeconds(0.5f);

            // Cancel if the player moved to a different scene while this coroutine was waiting.
            string currentScene = ReadActiveSceneNameWithWarning("DelayedSpawnCommonNPCsInNormalMode");

            if (currentScene != sceneName)
            {
                ModBehaviour.DevLog("[NPCSpawn] 场景已切换，取消普通模式公共NPC生成");
                yield break;
            }

            // BossRush may have started while scene initialization was pending.
            if (_owner.ShouldSuppressBaseNpcSpawnForCurrentMode())
            {
                ModBehaviour.DevLog("[NPCSpawn] 已进入 BossRush 模式，跳过普通模式公共NPC生成");
                yield break;
            }

            _owner.SpawnCommonNPCsForIntegrationRuntimeModule("普通模式场景初始化完成");
            _owner.ScheduleRestoreFollowingSpouse(sceneName, "普通模式场景初始化完成");
        }
    }
}
