using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>官方音效（反射调用 AudioManager.Post：返回值是 FMOD 类型，编译清单没有 FMOD 引用）。</summary>
    internal static class AstralStaffSound
    {
        internal const string Swing = "SFX/Combat/Melee/attack_default";

        // 星阙专属程序化音效（tools/gen_astral_staff_sfx.py 生成，部署在 Assets/Sounds/NewWeapons）。
        // 官方近战没有挂 hitFx 时命中只有 HitMarker 的「嗒」，没有打在身上的那一下；这里补上。
        internal const string HitFile = "astral_hit.wav";
        internal const string HitFinisherFile = "astral_hit_finisher.wav";
        internal const string HeavyHitFile = "astral_heavy_hit.wav";
        internal const string SlamFile = "astral_slam.wav";
        internal const string KillFile = "astral_kill.wav";
        internal const string SwingFile = "astral_swing.wav";
        internal const string BeanFile = "astral_bean_1.wav";
        internal const string Bean2File = "astral_bean_2.wav";
        internal const string BeanFullFile = "astral_bean_full.wav";
        internal const string ReleaseFile = "astral_release.wav";
        internal const string ReleaseMaxFile = "astral_release_max.wav";
        internal const string FizzleFile = "astral_fizzle.wav";

        private static float lastCustomTime = -1f;
        private static string lastCustomFile;

        internal static void PostSwing(CharacterMainControl at, int tier, bool second = false)
        {
            float pitch = tier == 1 ? 1.02f : tier == 2 ? (second ? 0.81f : 0.91f) : 0.66f;
            Post(Swing, at, pitch, tier == 3 ? 0.95f : second ? 0.82f : 0.72f);
        }

        /// <summary>
        /// 播放一条星阙专属音效。同一条音效同一帧（20 ms 内）只放一次：群怪多杀、多段同帧命中不叠成爆音。
        /// 文件缺失时 NewWeaponFx.PlaySound 静默返回。
        /// </summary>
        internal static void PostCustom(string fileName)
        {
            float now = Time.unscaledTime;
            if (fileName == lastCustomFile && now - lastCustomTime < 0.02f) return;
            lastCustomFile = fileName;
            lastCustomTime = now;
            NewWeaponFx.PlaySound(fileName);
        }

        internal static void PostFizzle(CharacterMainControl at)
        {
            PostCustom(FizzleFile);
        }

        internal static void PostFocus(CharacterMainControl at, int beans)
        {
            // 不再叠官方 UI 悬停 / 确认音：界面音和棍势「叮」混在一起会显得廉价。
            PostCustom(beans >= AstralStaffConfig.MaxBeans ? BeanFullFile : beans >= 2 ? Bean2File : BeanFile);
        }

        private static void Post(string eventName, CharacterMainControl at, float pitch, float volume)
        {
            try
            {
                if (BossRushOfficialAudio.HasPost && at != null)
                {
                    object handle = BossRushOfficialAudio.Post(eventName, at.gameObject);
                    if (handle == null) return;
                    // 已对照本机 FMODUnity：EventInstance.setPitch/Volume(float)。
                    // 只调整这次官方事件，音量仍经过游戏的 Master / SFX bus；调音高抛出时不再调音量（同从前）。
                    Exception error;
                    if (!BossRushOfficialAudio.TrySetEventPitch(handle, pitch, out error) && error != null) return;
                    BossRushOfficialAudio.TrySetEventVolume(handle, volume, out error);
                }
            }
            catch { /* 音效不是关键路径 */ }
        }

        internal static void ResetStaticCaches()
        {
            lastCustomTime = -1f;
            lastCustomFile = null;
        }
    }
}
