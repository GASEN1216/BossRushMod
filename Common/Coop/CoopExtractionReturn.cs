using System;
using Cysharp.Threading.Tasks;
using Duckov.Utilities;

namespace BossRush
{
    /// <summary>
    /// 成功撤离收齐个人回执，或参战者全部失败而仍有旁观者存活时，申请组队返航。
    /// 拒绝或超时仍在同一场时，仅重试投票。
    /// LoadBaseScene 不经过联机模组的场景引用拦截，直接调用会把客机留在旧图。
    /// </summary>
    internal sealed class CoopExtractionReturn
    {
        private string room;
        private string token;
        private int generation;
        private bool requesting, evacuated;
        private float retryIn;

        internal void Reset()
        {
            room = token = null;
            generation = 0;
            requesting = evacuated = false;
            retryIn = 0f;
        }

        // 发出首张收据之前绑定出行。旧回执可以继续入账，不能让下一局发起返航。
        internal bool TryArm()
        {
            if (!BossRushCoop.IsConnected || !BossRushCoop.IsHost || !BossRushCoop.HasBoundScene
                || SceneLoader.IsSceneLoading || string.IsNullOrEmpty(BossRushCoop.RunId)
                || string.IsNullOrEmpty(BossRushCoop.SceneToken)) return false;
            Reset();
            room = BossRushCoop.RunId;
            generation = BossRushCoop.SceneGeneration;
            token = BossRushCoop.SceneToken;
            return true;
        }

        internal bool IsCurrent
        {
            get
            {
                return token != null && BossRushCoop.IsConnected && BossRushCoop.IsHost
                    && BossRushCoop.HasBoundScene && !SceneLoader.IsSceneLoading
                    && room == BossRushCoop.RunId && generation == BossRushCoop.SceneGeneration
                    && token == BossRushCoop.SceneToken;
            }
        }

        internal bool Begin(bool successfulExtraction = true)
        {
            if (!IsCurrent || requesting) return false;
            evacuated = successfulExtraction;
            requesting = true;
            Tick(0f);
            return true;
        }

        internal void Tick(float unscaledDeltaTime)
        {
            if (token == null) return;
            if (!IsCurrent || (requesting && !evacuated && !BossRushCoop.AnyPlayerAlive))
            {
                Reset();
                return;
            }
            if (!requesting) return;
            retryIn -= unscaledDeltaTime;
            if (retryIn > 0f || !BossRushCoop.SessionReady || SceneLoader.Instance == null) return;
            // 与 ModRaidLease 使用同一投票入口和等待时间。撤离通知由实际切图发出。
            retryIn = 45f;
            try
            {
                SceneLoader.Instance.LoadScene(GameplayDataSettings.SceneManagement.BaseScene,
                    evacuated ? GameplayDataSettings.SceneManagement.EvacuateScreenScene : null,
                    clickToConinue: false, notifyEvacuation: evacuated, saveToFile: true).Forget();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Coop] 申请组队返航失败，将在原场重试：" + e.Message);
            }
        }
    }
}
