using UnityEngine;

namespace BossRush
{
    internal sealed class ModeEFSpawnProfiler
    {
        private static readonly ModeEFSpawnProfiler Disabled = new ModeEFSpawnProfiler();
        private readonly bool enabled;
        private readonly string scope;
        private readonly float startTime;
        private float lastCheckpointTime;
        private bool completed;

        // 关闭采样时 Mark 和 Complete 在写入任何状态之前返回，可共享空实例。
        private ModeEFSpawnProfiler() { }

        internal static ModeEFSpawnProfiler Start(string scope, string detail = null)
        {
            return ModBehaviour.DevModeEnabled && ModBehaviour.ModeEFSpawnProfilingEnabled
                ? new ModeEFSpawnProfiler(scope, detail)
                : Disabled;
        }

        private ModeEFSpawnProfiler(string scope, string detail)
        {
            enabled = true;
            this.scope = string.IsNullOrEmpty(detail) ? scope : scope + " [" + detail + "]";
            startTime = Time.realtimeSinceStartup;
            lastCheckpointTime = startTime;
            ModBehaviour.DevLog("[ModeE/F] [Profile] " + this.scope + " begin");
        }

        public void Mark(string stageName)
        {
            if (!enabled || completed)
            {
                return;
            }

            float now = Time.realtimeSinceStartup;
            ModBehaviour.DevLog("[ModeE/F] [Profile] " + scope + " | " + stageName + ": +" +
                ((now - lastCheckpointTime) * 1000f).ToString("F1") + " ms");
            lastCheckpointTime = now;
        }

        public void Complete(string status = "completed")
        {
            if (!enabled || completed)
            {
                return;
            }

            completed = true;
            float now = Time.realtimeSinceStartup;
            ModBehaviour.DevLog("[ModeE/F] [Profile] " + scope + " | " + status + " | total=" +
                ((now - startTime) * 1000f).ToString("F1") + " ms");
        }
    }

}
