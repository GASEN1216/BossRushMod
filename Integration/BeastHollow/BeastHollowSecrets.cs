// ============================================================================
// BeastHollowSecrets.cs - 地底百兽厅的两件怪事：天空岛的石台上站着你自己；在厅里嘎一声，最后那声回音不是你的
// ============================================================================

using System;
using System.IO;
using Cysharp.Threading.Tasks;
using BossRush.Utils;
using Duckov.UI.DialogueBubbles;
using UnityEngine;

namespace BossRush
{
    internal sealed class BeastHollowSecrets : IDisposable
    {
        private readonly CharacterMainControl player;
        private readonly BeastHollowScenery scenery;
        private readonly Transform[] echoes = new Transform[4];
        private GameObject mirror;
        private int heard = -1;
        private float nextEcho;

        internal BeastHollowSecrets(CharacterMainControl player, BeastHollowScenery scenery)
        {
            this.player = player;
            this.scenery = scenery;
            for (int i = 0; i < echoes.Length; i++)
            {
                echoes[i] = new GameObject("Echo").transform;
                echoes[i].SetParent(scenery.Root.transform, false);
            }
            try { Mirror(); }
            catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "石台上的那只没摆成：" + e.Message); }
            AIMainBrain.OnSoundSpawned += OnSound;
        }

        /// <summary>照着主角现在的样子摆一只：只留网格与动画，别的组件一个不带。</summary>
        private void Mirror()
        {
            mirror = new GameObject("Mirror");
            mirror.SetActive(false);
            mirror.transform.SetParent(scenery.Root.transform, false);
            mirror.transform.localPosition = scenery.MirrorSpot;
            mirror.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            mirror.transform.localScale = Vector3.one * BeastHollowExhibits.Size;
            GameObject copy = UnityEngine.Object.Instantiate(player.characterModel.gameObject, mirror.transform);
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            Transform helmet = copy.GetComponent<CharacterModel>().HelmatSocket;
            // 组件之间有依赖，删到没有为止。
            for (int round = 0; round < 6; round++)
            {
                bool any = false;
                foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true))
                    if (script != null) { UnityEngine.Object.DestroyImmediate(script); any = true; }
                if (!any) break;
            }
            foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Rigidbody c in copy.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(c);
            mirror.layer = scenery.WallLayer;
            CapsuleCollider body = mirror.AddComponent<CapsuleCollider>();
            body.radius = 0.28f;
            body.height = 1.2f;
            body.center = Vector3.up * 0.6f;
            mirror.SetActive(true);
            float head = helmet.position.y - mirror.transform.position.y;
            NPCNameTagHelper.RegisterOriginalHealthBarName(mirror.transform, L10n.T("最难研究的一种", "Hardest one to study"), head + 1f, BestiaryData.LogPrefix);
        }

        private void OnSound(AISound sound)
        {
            if (sound.fromCharacter != player || sound.soundType != SoundTypes.unknowNoise || heard >= 0 || Time.time < nextEcho) return;
            heard = 0;
            nextEcho = Time.time + 0.9f;
        }

        internal void Tick(float now)
        {
            if (heard < 0 || now < nextEcho) return;
            bool last = heard == echoes.Length - 1;
            // 一声比一声远，往厅的深处去；最后一声从天空岛那头回过来，晚半拍，调子也不对。
            Vector3 at = last ? new Vector3(0f, 1f, 70f) : scenery.Local(player.transform.position) + new Vector3(heard * 1.5f - 1.5f, 0.6f, 1.8f + heard * 1.6f);
            if (last && Vector3.Distance(scenery.Local(player.transform.position), at) > 12f)
                at = scenery.Local(player.transform.position) + new Vector3(-5f, 0.6f, -5.5f);
            Transform spot = echoes[heard];
            spot.localPosition = at;
            object sound = BossRushOfficialAudio.Post("Char/Voice/PlayerQuak", spot.gameObject);
            Exception ignored;
            BossRushOfficialAudio.TrySetEventVolume(sound, last ? 0.8f : 0.6f - heard * 0.15f, out ignored);
            BossRushOfficialAudio.TrySetEventPitch(sound, last ? 0.55f : 0.94f - heard * 0.05f, out ignored);
            string text = last ? L10n.T("……嘎？", "...quack?") : heard == 0 ? L10n.T("嘎……", "Quack...") : L10n.T("嘎…", "quack...");
            DialogueBubblesManager.Show(text, spot, 0.6f, false, false, -1f, 1.2f).Forget();
            heard = last ? -1 : heard + 1;
            nextEcho = now + (last ? 6f : heard == echoes.Length - 1 ? 2.6f : 0.75f);
        }

        public void Dispose()
        {
            AIMainBrain.OnSoundSpawned -= OnSound;
            if (mirror != null) NPCNameTagHelper.UnregisterOriginalHealthBarName(mirror.transform);
        }
    }

    /// <summary>随参观者所在位置淡入海浪与岛风，在站台、风铃门和集齐后的头骨旁播放单响。</summary>
    internal sealed class HollowAmbience
    {
        private readonly GameObject listener;
        private readonly string directory;
        private readonly bool complete;
        private object waves, wind;
        private float wavesLevel, windLevel, next;
        private bool station, arch, left, home, warned;
        internal bool Enabled { get; private set; }

        internal HollowAmbience(BeastHollowScenery scenery, bool complete)
        {
            this.complete = complete;
            directory = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Sounds");
            listener = new GameObject("BeastHollowAmbience");
            listener.transform.SetParent(scenery.Root.transform, false);
        }

        internal void Set(bool enabled)
        {
            Enabled = enabled;
            if (enabled) { next = 0f; return; }
            var audio = listener != null ? listener.GetComponent<Duckov.AudioObject>() : null;
            Exception error;
            if (audio != null) BossRushOfficialAudio.TryStopAll(audio, out error);
            waves = wind = null;
            wavesLevel = windLevel = 0f;
            station = arch = left = home = false;
        }

        internal void Tick(Vector3 p, float now)
        {
            if (!Enabled || now < next) return;
            float dt = Mathf.Clamp(now - next + 0.1f, 0.1f, 0.6f);
            next = now + 0.1f;
            listener.transform.localPosition = p;
            Bed("Tidegate/sea_waves.wav", 0.19f * Near(p, -16f, 25f, 17f, 12f), dt, ref wavesLevel, ref waves);
            Bed("SkyIsland/island_wind.wav", 0.17f * Near(p, 0f, 68f, 27f, 22f), dt, ref windLevel, ref wind);
            Cue("LastShift/signal_bell.wav", Near(p, 16f, 8f, 15f, 10f), 0.62f, 0.17f, ref station);
            Cue("SkyIsland/wind_chimes.wav", Near(p, -2f, 77f, 6f, 6f), 0.34f, 0.22f, ref arch);
            if (p.z > -30f) left = true;
            if (complete && left && !home && Near(p, 0f, -43f, 9f, 10f) > 0.25f)
            {
                Play("InkUI/chime_stone.wav", false, 0.20f);
                home = true;
            }
        }

        private static float Near(Vector3 p, float x, float z, float rx, float rz)
        {
            return Mathf.Clamp01(1f - new Vector2((p.x - x) / rx, (p.z - z) / rz).magnitude);
        }

        private void Cue(string path, float presence, float threshold, float level, ref bool inside)
        {
            if (presence == 0f) inside = false;
            else if (!inside && presence > threshold) { Play(path, false, level); inside = true; }
        }

        private void Bed(string path, float target, float dt, ref float level, ref object sound)
        {
            if (sound == null && target > 0.001f) sound = Play(path, true, 0f);
            if (sound == null) return;
            float value = Mathf.Lerp(level, target, 1f - Mathf.Exp(-dt / 0.3f));
            if (Mathf.Abs(value - level) < 0.0001f && target > 0f) return;
            level = value;
            Exception error;
            if (target == 0f && level < 0.001f)
            {
                BossRushOfficialAudio.TryStopEvent(sound, out error);
                sound = null;
                level = 0f;
            }
            else BossRushOfficialAudio.TrySetEventVolume(sound, level * 0.75f, out error);
        }

        private object Play(string file, bool loop, float level)
        {
            if (warned) return null;
            object sound;
            Exception error;
            string path = Path.Combine(directory, file);
            if (File.Exists(path) && BossRushOfficialAudio.TryPostCustomSfx(path, listener, loop, out sound, out error) && sound != null)
            {
                BossRushOfficialAudio.TrySetEventVolume(sound, level * 0.75f, out error);
                return sound;
            }
            warned = true;
            Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅环境声未能载入 " + file);
            return null;
        }
    }
}
