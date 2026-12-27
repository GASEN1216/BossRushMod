using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>离岛物理保存被官方 IsSaving 推迟时保留唯一 store owner，避免场景销毁吞掉待保存事实。</summary>
    internal sealed class SkyIslandStorySaveRecovery : MonoBehaviour
    {
        // 只有 CloseOrRetain 创建接管对象。它们独立于 Mod 宿主，直到交还或销毁才退表。
        // 每次切图同步笔记只需检查这些待存记录，避免连没有岛上进度的普通地图也遍历全部物件。
        private static readonly List<SkyIslandStorySaveRecovery> retained = new List<SkyIslandStorySaveRecovery>();
        private SkyIslandStoryService story;
        private float retryAt;

        private static SkyIslandStorySaveRecovery CurrentOwner()
        {
            foreach (var recovery in retained)
                if (recovery != null && recovery.story != null && recovery.story.IsCurrentSlot) return recovery;
            return null;
        }

        internal static bool IsPending() { return CurrentOwner() != null; }

        /// <summary>
        /// 当前槽还压着没写盘的剧情时返回它的内存进度，否则 null。
        /// 基地的图鉴镜像读的是磁盘；离岛写盘被推迟时磁盘还是旧值，照它反向 Relock 会把这趟刚收录的见闻收回（发版审查 A-04）。
        /// </summary>
        internal static SkyIslandStoryData PendingCurrent()
        {
            var recovery = CurrentOwner();
            return recovery == null ? null : recovery.story.Current;
        }

        internal static void CloseOrRetain(SkyIslandStoryService value)
        {
            if (value == null || value.TryClose()) return;
            foreach (var existing in retained)
                if (existing != null && ReferenceEquals(existing.story, value)) return;
            // 从第一次移交起就独立于 Mod 宿主；后续禁用 Mod 或重建宿主不会销毁待保存 owner。
            GameObject recoveryRoot = new GameObject("SkyIslandStorySaveRecovery");
            UnityEngine.Object.DontDestroyOnLoad(recoveryRoot);
            var recovery = recoveryRoot.AddComponent<SkyIslandStorySaveRecovery>();
            recovery.story = value;
            recovery.retryAt = Time.unscaledTime + 1f;
            retained.Add(recovery);
            Debug.LogWarning("[SkyIsland] 离岛进度保存推迟，已保留记录并等待官方存档完成。");
        }

        /// <summary>同槽序章重开时转交原门面，保留内存事实、写屏障和重试义务；始终只有一个 owner。</summary>
        internal static SkyIslandStoryService TakeCurrent()
        {
            var recovery = CurrentOwner();
            if (recovery == null) return null;
            SkyIslandStoryService value = recovery.story;
            recovery.story = null;
            retained.Remove(recovery);
            Destroy(recovery.gameObject);
            return value;
        }

        private void Update()
        {
            if (story == null || Time.unscaledTime < retryAt) return;
            retryAt = Time.unscaledTime + 1f;
            if (!story.IsCurrentSlot || story.TryClose())
            {
                story.Close();
                story = null;
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            retained.Remove(this);
            if (story != null) story.Close();
            story = null;
        }
    }
}
