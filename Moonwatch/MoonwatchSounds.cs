using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BossRush
{
    // 现场音效的发声体独立于官方交互对象。退出整趟时只停本图派发的声音。
    internal sealed class MoonwatchSounds : IDisposable
    {
        private readonly Dictionary<string, GameObject> sources = new Dictionary<string, GameObject>();
        private readonly Transform root;
                private readonly HashSet<string> missing = new HashSet<string>();

        internal MoonwatchSounds(Transform world) { root = world; }

        internal void Play(string name, Transform at, bool loop = false)
        {
            if (!at || !root || missing.Contains(name)) return;
            try
            {
                string path = BossRushPacks.AssetPath("Assets", "Sounds", "Moonwatch", (name == "drill" ? "bgm_mw_" : "sfx_mw_") + name + ".wav");
                if (!File.Exists(path)) throw new FileNotFoundException(path);
                GameObject source;
                if (!sources.TryGetValue(name, out source) || !source)
                {
                    source = new GameObject("MoonwatchSound_" + name);
                    sources[name] = source;
                }
                source.transform.SetParent(at, false);
                source.transform.localPosition = Vector3.zero;
                float range = MoonwatchSignal.Range(name);
                if (range > 0f)
                {
                    var signal = source.GetComponent<MoonwatchSignal>() ?? source.AddComponent<MoonwatchSignal>();
                    signal.Follow(at, range, loop);
                }
                object audio;
                Exception error;
                if (!BossRushOfficialAudio.HasStopAll || !BossRushOfficialAudio.HasPostCustomSfx)
                    throw new InvalidOperationException("未找到官方声音入口");
                if (!BossRushOfficialAudio.TryPostCustomSfx(path, source, loop, out audio, out error))
                    throw error ?? new InvalidOperationException(name);
            }
            catch (Exception e)
            {
                if (missing.Add(name)) ModBehaviour.DevLog("[Moonwatch] " + name + " " + e.Message);
            }
        }

        internal void Stop(string name)
        {
            GameObject source;
            if (!sources.TryGetValue(name, out source) || !source) return;
            var audio = source.GetComponent<Duckov.AudioObject>();
            Exception error;
            if (audio && !BossRushOfficialAudio.TryStopAll(audio, out error)) Debug.LogWarning("[Moonwatch] " + error);
            sources.Remove(name);
            UnityEngine.Object.Destroy(source);
        }

        public void Dispose()
        {
            foreach (var source in sources.Values)
            {
                if (!source) continue;
                var audio = source.GetComponent<Duckov.AudioObject>();
                Exception error;
                if (audio && !BossRushOfficialAudio.TryStopAll(audio, out error))
                    Debug.LogWarning("[Moonwatch] " + error);
                UnityEngine.Object.Destroy(source);
            }
            sources.Clear();
        }
    }

    /// <summary>这五种信号按原来的方向传到设计边界，在外侧再用 5 米淡回物理距离。</summary>
    internal sealed class MoonwatchSignal : MonoBehaviour
    {
        private Transform anchor;
        private float range;
        private float until;
        internal static float Range(string key)
        {
            switch (key)
            {
                case "crane_chain":
                case "zip_ride": return 40f;
                case "ferry_call": return 30f;
                case "lift_crank_loop":
                case "belt_ride_loop": return 25f;
                default: return 0f;
            }
        }

        internal void Follow(Transform target, float meters, bool loop)
        {
            anchor = target;
            range = meters;
            until = loop ? float.PositiveInfinity : Time.unscaledTime + 4.2f;
            enabled = true;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (!anchor || Time.unscaledTime >= until) { enabled = false; return; }
            var main = CharacterMainControl.Main;
            Vector3 at = anchor.position;
            if (!main) { transform.position = at; return; }
            Vector3 ear = main.transform.position;
            float distance = (at - ear).magnitude;
            transform.position = distance > range + 5f ? at :
                Vector3.Lerp(EnemyStrikeMark.Carry(at, ear), at, (distance - range) / 5f);
        }
    }
}
