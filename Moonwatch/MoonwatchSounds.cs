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
        private readonly string directory = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Sounds", "Moonwatch");
        private readonly HashSet<string> missing = new HashSet<string>();

        internal MoonwatchSounds(Transform world) { root = world; }

        internal void Play(string name, Transform at, bool loop = false)
        {
            if (!at || !root || missing.Contains(name)) return;
            try
            {
                string path = Path.Combine(directory, (name == "drill" ? "bgm_mw_" : "sfx_mw_") + name + ".wav");
                if (!File.Exists(path)) throw new FileNotFoundException(path);
                GameObject source;
                if (!sources.TryGetValue(name, out source) || !source)
                {
                    source = new GameObject("MoonwatchSound_" + name);
                    sources[name] = source;
                }
                source.transform.SetParent(at, false);
                source.transform.localPosition = Vector3.zero;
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
}
