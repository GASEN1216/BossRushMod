using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 标记：面板打开时要「写」出来的墨笔（<see cref="BossRushInkSkin.PlayInkReveal"/>，
    /// 以及共享打开动效经 <see cref="BossRushInkTheme.WriteRevealStrokes"/>）。
    /// </summary>
    internal sealed class BossRushInkRevealStroke : MonoBehaviour
    {
        /// <summary>整笔宽度；小于 0 = 还没写过。</summary>
        internal float FullWidth = -1f;
    }

    /// <summary>
    /// 水墨动效的驱动器：挂在动效所属的界面物体上，物体销毁动效就停。
    /// unscaled 时间（模态面板会把 timeScale 压到 0），官方暂停菜单开着时冻结。
    /// 缓动只用 <see cref="BossRushUI.EaseOut"/> 与 <see cref="BossRushUI.SmoothStep"/>。
    /// </summary>
    internal sealed class BossRushInkMotion : MonoBehaviour
    {
        private sealed class Track
        {
            internal float Delay;
            internal float Duration;
            internal bool EaseOut;
            internal Action<float> Apply;
            internal Action Done;
            internal float Elapsed;
            internal bool Started;
        }

        private readonly List<Track> tracks = new List<Track>();

        internal static BossRushInkMotion For(GameObject host)
        {
            BossRushInkMotion motion = host.GetComponent<BossRushInkMotion>();
            if (motion == null) motion = host.AddComponent<BossRushInkMotion>();
            motion.enabled = true;
            return motion;
        }

        /// <summary>加一段动效：<paramref name="delay"/> 秒后开始，<paramref name="duration"/> 秒内把 0→1 交给 <paramref name="apply"/>。</summary>
        internal void Add(float delay, float duration, bool easeOut, Action<float> apply, Action done = null)
        {
            if (apply == null) return;
            Track track = new Track { Delay = Mathf.Max(0f, delay), Duration = Mathf.Max(0.01f, duration), EaseOut = easeOut, Apply = apply, Done = done };
            tracks.Add(track);
            if (track.Delay <= 0f)
            {
                track.Started = true;
                SafeApply(track, 0f);
            }
            enabled = true;
        }

        private void Update()
        {
            if (tracks.Count == 0)
            {
                enabled = false;
                return;
            }
            if (BossRushUI.IsGamePaused()) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                Track track = tracks[i];
                track.Elapsed += dt;
                if (track.Elapsed < track.Delay) continue;
                track.Started = true;
                float t = Mathf.Clamp01((track.Elapsed - track.Delay) / track.Duration);
                SafeApply(track, t);
                if (t >= 1f)
                {
                    tracks.RemoveAt(i);
                    if (track.Done != null)
                    {
                        try { track.Done(); }
                        catch (Exception e) { ModBehaviour.DevLog("[InkMotion] 收尾回调失败: " + e.Message); }
                    }
                }
            }
        }

        private static void SafeApply(Track track, float t)
        {
            float eased = track.EaseOut ? BossRushUI.EaseOut(t) : BossRushUI.SmoothStep(t);
            try { track.Apply(eased); }
            catch (Exception e) { ModBehaviour.DevLog("[InkMotion] 动效回调失败: " + e.Message); }
        }

        private void OnDestroy()
        {
            tracks.Clear();
        }
    }
}
