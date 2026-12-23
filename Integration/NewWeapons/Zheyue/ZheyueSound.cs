// ============================================================================
// ZheyueSound.cs - 折月的声音：每个时刻放哪一条，两条长音什么时候收
// ============================================================================
// 文件由 tools/gen_zheyue_sfx.py 用 CC0 真实录音分层混成，音高和轻重都混在文件里：
// 画线九条一道比一道高半音，快刀八条一刀比一刀沉。这里只负责在对的时刻放对的那条。
//
// 底下垫着两条长音，听起来才是一整套而不是一串敲击：
// - full：攒满九道悬着的那一根，等玩家收剑。
// - bed：收剑起一直往上爬的那一条，盖住刀与刀之间的空。
// 折痕有三到九道、随时能翻滚跳出来，所以它们都按最长的做，由 Release 提前淡掉。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class ZheyueSound
    {
        /// <summary>一条能提前收掉的长音。</summary>
        private sealed class Voice
        {
            private readonly string file;
            private readonly float length;
            private object handle;
            private float endsAt, fadeAt, fadeFor;

            internal Voice(string name, float seconds) { file = "zheyue_" + name + ".wav"; length = seconds; }

            internal bool Playing { get { return handle != null; } }

            internal void Start()
            {
                Cut();
                CharacterMainControl player = CharacterMainControl.Main;
                string path = NewWeaponSfx.ResolvePath(file);
                if (player == null || !player.gameObject.activeInHierarchy || string.IsNullOrEmpty(path)) return;
                Exception error;
                if (!BossRushOfficialAudio.TryPostCustomSfx(path, player.gameObject, false, out handle, out error) && error != null)
                {
                    ModBehaviour.DevLog(ZheyueConfig.LogPrefix + "[WARNING] 长音放不出来: " + error.Message);
                }
                endsAt = Time.unscaledTime + length;
                fadeFor = 0f;
            }

            /// <summary>在 seconds 秒里淡掉。已经在淡的不重来。</summary>
            internal void Release(float seconds)
            {
                if (handle == null || fadeFor > 0f) return;
                fadeAt = Time.unscaledTime;
                fadeFor = Mathf.Max(0.02f, seconds);
            }

            internal void Tick()
            {
                if (handle == null) return;
                // 放完了官方自己回收，这里只松手
                if (Time.unscaledTime >= endsAt) { handle = null; return; }
                if (fadeFor <= 0f) return;
                float left = 1f - (Time.unscaledTime - fadeAt) / fadeFor;
                Exception ignored;
                if (left > 0f) BossRushOfficialAudio.TrySetEventVolume(handle, left, out ignored);
                else Cut();
            }

            internal void Cut()
            {
                object it = handle;
                handle = null;
                Exception ignored;
                if (it != null) BossRushOfficialAudio.TryStopEvent(it, out ignored);
            }
        }

        private const float BiteGap = 0.045f;
        private static float biteAt;
        // 长度和 gen_zheyue_sfx.py 里的 full / bed 一致
        private static readonly Voice full = new Voice("full", 4.2f);
        private static readonly Voice bed = new Voice("bed", 2.98f);

        private static void Play(string name) { NewWeaponFx.PlaySound("zheyue_" + name + ".wav"); }

        /// <summary>画第 index 道（从 0 数）。</summary>
        internal static void Draw(int index) { Play("draw_" + (Mathf.Clamp(index, 0, ZheyueRules.MaxFolds - 1) + 1)); }

        /// <summary>九道攒满：长音悬着。上一根还没散就不重来，免得越砍越吵。</summary>
        internal static void Full() { if (!full.Playing) full.Start(); }

        /// <summary>收剑：悬着的那根让给往上爬的这条。</summary>
        internal static void Sheath()
        {
            Play("sheath");
            full.Release(0.4f);
            bed.Start();
        }

        internal static void Quick(int index) { Play("quick_" + (Mathf.Clamp(index, 0, ZheyueRules.QuickGaps.Length - 1) + 1)); }

        /// <summary>重劈前那半秒：底下的长音抽走，只剩低频。</summary>
        internal static void Hold()
        {
            bed.Release(0.25f);
            Play("hold");
        }

        internal static void Heavy() { Play("heavy"); }
        internal static void DrawIn() { Play("drawin"); }
        internal static void Shatter() { Play("shatter"); }
        internal static void Refuse() { Play("refuse"); }

        /// <summary>折痕散了：自己散的、翻滚跳出来的都是这一声。</summary>
        internal static void Fade()
        {
            Quiet(0.2f);
            Play("fade");
        }

        /// <summary>收掉两条长音，不出别的声。</summary>
        internal static void Quiet(float seconds)
        {
            full.Release(seconds);
            bed.Release(seconds);
        }

        /// <summary>当场掐断：切图、死亡、Mod 卸载，后面没人再走 Tick 了。</summary>
        internal static void Cut()
        {
            full.Cut();
            bed.Cut();
        }

        internal static void Tick()
        {
            full.Tick();
            bed.Tick();
        }

        /// <summary>砍进身上。一刀扫到一群也只响一声，不叠成一片。</summary>
        internal static void Contact(ZheyueCut cut)
        {
            if (Time.unscaledTime - biteAt < BiteGap) return;
            biteAt = Time.unscaledTime;
            Play(cut == ZheyueCut.Heavy || cut == ZheyueCut.Shatter ? "bite_heavy" : "bite");
        }

        internal static void ResetStaticCaches()
        {
            Cut();
            biteAt = 0f;
        }
    }
}
