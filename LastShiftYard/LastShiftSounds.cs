using System;
using System.IO;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// COMPAT：末班编组站的提示音。文件由 `tools/gen_map_sfx.py` 从真实录音剪出来（来源逐条写在脚本里），放 `Assets/Sounds/LastShift`，
    /// 随正式编译的 `Assets\Sounds` 整树部署。正式构建不引用 FMOD：与潮闸镇 `TidegateSounds` 一样经 `BossRushOfficialAudio`
    /// 调官方 `AudioManager.PostCustomSFX`（官方把事件挂在发声体上做 3D 定位）。文件缺了只记一次警告，玩法照常。
    /// 哨子、电铃、汽笛是给全场听的信号，发声点挪到主角跟前（<see cref="EnemyStrikeMark.Carry"/>）：进站那一刻车头离站台六十多米，
    /// 照原位放一声也听不见，响着的时候还一直跟着重挪（<see cref="LastShiftSignal"/>）。剪票钳、推车、车挡这些近处的响动照旧跟着发声体走。
    /// </summary>
    internal static class LastShiftSounds
    {
        internal const string TicketPunch = "ticket_punch.wav";
        internal const string TannoyChime = "tannoy_chime.wav";
        internal const string TrainWhistle = "train_whistle.wav";
        /// <summary>押运长的豌豆哨：封线两声短、响墩一声长、半血三声短（站场哨音的停车 / 注意 / 危险）。</summary>
        internal const string ChiefWhistleTwo = "chief_whistle_two.wav";
        internal const string ChiefWhistleLong = "chief_whistle_long.wav";
        internal const string ChiefWhistleThree = "chief_whistle_three.wav";
        /// <summary>小队长（2026-11-13）：调车长放溜放推车时的轮缘尖啸、信号工长点名的站场电铃、押运班长推车挡的一声闷撞。</summary>
        internal const string CartScreech = "cart_screech.wav";
        internal const string SignalBell = "signal_bell.wav";
        internal const string TrolleyShove = "trolley_shove.wav";
        /// <summary>挪近的发声点留多久，比最长的一声（汽笛）长就行。</summary>
        private const float SignalSeconds = 8f;
        private static bool warned;

        private static bool IsSignal(string file)
        {
            switch (file)
            {
                case TrainWhistle: case SignalBell: case ChiefWhistleTwo: case ChiefWhistleLong: case ChiefWhistleThree: return true;
                default: return false;
            }
        }

        /// <summary>在 <paramref name="emitter"/> 上放一次。发声体为空时什么都不做。</summary>
        internal static void Play(string file, GameObject emitter)
        {
            if (emitter == null) return;
            try
            {
                if (!BossRushOfficialAudio.HasPostCustomSfx) throw new InvalidOperationException("官方音效入口缺失");
                string path = Path.Combine(Path.Combine(Path.Combine(ModBehaviour.GetModPath(), "Assets"), "Sounds"), Path.Combine("LastShift", file));
                if (!File.Exists(path)) throw new FileNotFoundException("末班编组站音效未部署", file);
                CharacterMainControl main = CharacterMainControl.Main;
                if (main != null && IsSignal(file))
                {
                    Vector3 near = EnemyStrikeMark.Carry(emitter.transform.position, main.transform.position);
                    Transform source = emitter.transform;
                    emitter = new GameObject("LastShiftSignal");
                    emitter.transform.position = near;
                    emitter.AddComponent<LastShiftSignal>().Follow(source);
                    UnityEngine.Object.Destroy(emitter, SignalSeconds);
                }
                object instance;
                Exception error;
                if (!BossRushOfficialAudio.TryPostCustomSfx(path, emitter, false, out instance, out error)) throw error;
            }
            catch (Exception e)
            {
                if (warned) return;
                warned = true;
                Debug.LogWarning(LastShiftRaidScene.LogTag + " 音效不可用（玩法照常）" + file + "：" + e.Message);
            }
        }

        /// <summary>跟着玩家放（站场广播、提示）。</summary>
        internal static void PlayAtPlayer(string file)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            if (main != null) Play(file, main.gameObject);
        }

        /// <summary>发声体要停用了：官方声音体停用后照样把一整段放完，先收声。</summary>
        internal static void Stop(GameObject emitter)
        {
            Duckov.AudioObject audio = emitter != null ? emitter.GetComponent<Duckov.AudioObject>() : null;
            Exception error;
            if (audio != null && !BossRushOfficialAudio.TryStopAll(audio, out error) && error != null) ModBehaviour.DevLog(LastShiftRaidScene.LogTag + " 音效没停下：" + error.Message);
        }

        internal static void ResetStaticCaches() { warned = false; }
    }

    /// <summary>
    /// 挪到主角跟前放的那一声：还响着就照主角现在站的地方重挪，边跑边听方向也对，不会跑出十几米就断（口径同岚君）。
    /// 声源会动（进站的车头、追着人跑的押运长）就跟着它，没了停在最后那处。
    /// </summary>
    internal sealed class LastShiftSignal : MonoBehaviour
    {
        private Transform source;
        private Vector3 at;

        internal void Follow(Transform from)
        {
            source = from;
            at = from.position;
        }

        private void Update()
        {
            CharacterMainControl main = CharacterMainControl.Main;
            if (main == null) return;
            if (source != null) at = source.position;
            transform.position = EnemyStrikeMark.Carry(at, main.transform.position);
        }
    }

    /// <summary>
    /// 剪票处的打孔钳：模型里钳柄是 `Mesh_12/13/14` 三块（离线按包围盒对过原型的钳柄），装到一个转轴下，
    /// 剪票时压下再弹回（原型 transfer.mjs 的 handle，最大约 25°）。找不到零件就不动，不影响上车。
    /// </summary>
    internal sealed class LastShiftTicketPunch : MonoBehaviour
    {
        private static readonly string[] HandleParts = { "Mesh_12", "Mesh_13", "Mesh_14" };
        /// <summary>转轴：模型本地坐标（three.js 原型 (.55, 1.53, -.13) 镜像 X）。</summary>
        private static readonly Vector3 Pivot = new Vector3(-0.55f, 1.53f, -0.13f);
        private const float PressAngle = -25f, Duration = 0.75f;
        private Transform pivot;
        private float started = -1f;

        internal static LastShiftTicketPunch Attach(Transform model)
        {
            if (model == null) return null;
            var go = new GameObject("TicketPunchPivot");
            go.transform.SetParent(model, false);
            go.transform.localPosition = Pivot;
            int found = 0;
            foreach (string name in HandleParts)
            {
                Transform part = model.Find(name);
                if (part == null) continue;
                part.SetParent(go.transform, true);
                found++;
            }
            if (found == 0)
            {
                Destroy(go);
                Debug.LogWarning(LastShiftRaidScene.LogTag + " 剪票处模型里找不到打孔钳零件，剪票时钳子不动");
                return null;
            }
            var punch = model.gameObject.AddComponent<LastShiftTicketPunch>();
            punch.pivot = go.transform;
            return punch;
        }

        internal void Press() { started = Time.unscaledTime; }

        private void Update()
        {
            if (pivot == null || started < 0f) return;
            float t = (Time.unscaledTime - started) / Duration;
            if (t >= 1f) { started = -1f; pivot.localRotation = Quaternion.identity; return; }
            pivot.localRotation = Quaternion.Euler(0f, 0f, PressAngle * Mathf.Sin(Mathf.PI * t));
        }
    }
}
