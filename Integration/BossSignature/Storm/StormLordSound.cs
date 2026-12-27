// ============================================================================
// StormLordSound.cs - 岚君的声音：每招的响动、垫底的风雨、两段配乐
// ============================================================================
// 官方的自定义音效事件只在 20 米内听得见，10 米已经轻了一大截，而它常在十几到三十米外出招。
// 所以发声点不放在真位置上，而是顺着真方向挪到主角跟前几米（StormLordRules.Hear）：
//   左右前后照样分得出，近的响、远的轻，但再远也听得见。跟着它飞的声音每帧重算。
// 预警按躲法分六种，听见就知道该怎么动，和地上亮的东西同一刻响。
// 打击照折月的路数：每一声都先是对齐的一下撞，沉的晚到，随后猛地松开；预警收在真打下来之前，中间空一拍。
// 重的落地时配乐让一让（Yield）。声音全是 sfx_mw_lord_*（tools/gen_stormlord_sfx.py）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;

namespace BossRush
{
    /// <summary>岚君的每一种响动。</summary>
    internal enum StormCue
    {
        None,
        // 预警：让开这条道 / 找缺口 / 贴着东西 / 别停 / 离开这条线 / 要命的那一下
        TellDive, TellWave, TellRain, TellThunder, TellCrush, TellKill, Suck,
        Arrive, Roar, Growl, Strain, Snap,
        Pass, Gale, Fall, Slam, Stomp, Flood, Burst, Bolt, Volley, Drag, Doom,
        Glow, Spit, Pearl, Catch, Shoot, Spike, Taut, Cut, Haul, Wreck, Crumble, Mark,
        Struck, Break, Lantern, Moon, Rise, Scatter, Thunder
    }

    internal sealed class StormLordSound
    {
        private sealed class Voice
        {
            internal GameObject Go;
            internal Vector3 At;
            internal Func<Vector3> Where;
            internal float Until;
            // 循环声才有下面这几个
            internal object Playing;
            internal Func<bool> On;
            internal Func<float> Level;
            internal float Now, Sent, Gain;
        }

        private readonly StormLord lord;
        private readonly List<Voice> voices = new List<Voice>(24);
        private readonly float[] next = new float[(int)StormCue.Thunder + 1];
        private Voice voice;
        private string tune;
        private float still, stillWanted, thunderAt, nearest = 99f, passedAt, markAt, fit = 1f, yield, sent = 1f, bellAt = -9f;
        private float heavyAt = -9f;
        private readonly int[] last = new int[(int)StormCue.Thunder + 1];
        private int marks;
        private bool warned, closed;

        internal StormLordSound(StormLord lord) { this.lord = lord; }

        /// <summary>它来之前先把声音文件过一遍硬盘。官方每次放都现读文件，头一声冷着读会晚半拍，和画面对不上。</summary>
        internal static void Warm()
        {
            string dir = Path.GetDirectoryName(BossRushPacks.AssetPath("Assets", "Sounds", "Moonwatch", "bgm_mw_stormlord.wav"));
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var buffer = new byte[65536];
                    foreach (string path in Directory.GetFiles(dir, "*_mw_*lord*.wav"))
                        using (FileStream file = File.OpenRead(path))
                            while (file.Read(buffer, 0, buffer.Length) > 0) { }
                }
                // 只是提前读，读不成就照旧现读
                catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 声音没能提前读: " + e.Message); }
            });
        }

        // 逐个文件找：拆分版里影子的吼声和落雷留在核心包，其余在望月川包，两边都有 Moonwatch 这个目录，按目录找会落到核心那边。
        private static string FileOf(string name) { return BossRushPacks.AssetPath("Assets", "Sounds", "Moonwatch", "sfx_mw_lord_" + name + ".wav"); }

        // ---------------- 配乐 ----------------

        /// <summary>换曲子；给 null 就停。两段不能同时占着，先还再借。</summary>
        internal void Tune(string key)
        {
            if (tune == key) return;
            BossRushAudioManager audio = BossRushAudioManager.Instance;
            if (audio == null) return;
            if (tune != null) audio.StopBossBGM(tune, lord);
            tune = null;
            sent = 1f;
            if (key != null && audio.PlayBossBGM(key, lord)) tune = key;
        }

        /// <summary>配乐给重招让路：落地那一刻压下去，半秒多回来。两招要命的跟着天上的灯一起断，演完才还；登场不断，曲子就是那时候起的。</summary>
        private void Yield(float dt)
        {
            yield = Mathf.MoveTowards(yield, 0f, dt * 1.3f);
            float want = 1f - yield;
            if (lord.Fighting) want = Mathf.Min(want, 1f - still);
            if (tune == null || Mathf.Abs(want - sent) < 0.02f) return;
            sent = want;
            BossBgmCoordinator.Level(tune, want);
#if BOSSRUSH_DEV
            Note("D", lord.gameObject, tune, want, 1f);
#endif
        }

        /// <summary>这一声落地时配乐让多少。</summary>
        private static float Weight(StormCue cue)
        {
            switch (cue)
            {
                case StormCue.Doom: return 0.85f;
                case StormCue.Break: case StormCue.Snap: return 0.7f;
                case StormCue.Slam: case StormCue.Flood: case StormCue.Burst: case StormCue.Wreck: case StormCue.Struck: return 0.5f;
                case StormCue.Drag: case StormCue.Roar: case StormCue.Cut: case StormCue.Bolt: return 0.3f;
                default: return 0f;
            }
        }

        internal static void Won()
        {
            BossRushAudioManager audio = BossRushAudioManager.Instance;
            if (audio != null) audio.PlayStinger(BossBgmEvents.BossVictory);
        }

        // ---------------- 每帧 ----------------

        /// <summary>要命的那两招和登场：别的都压下去，只剩它。每帧喂。</summary>
        internal void Hush(float level) { stillWanted = Mathf.Max(stillWanted, level); }

        internal void Begin()
        {
            thunderAt = Time.time + StormFx.Rnd(9f, 14f);
            Loop("storm_loop", 0f, () => true, () => lord.PlayerAt, () => lord.Fighting ? 1f - 0.75f * still : 0.3f);
        }

        internal void Step(float dt)
        {
            still = Mathf.MoveTowards(still, stillWanted, dt * (stillWanted > still ? 2.5f : 0.8f));
            stillWanted = 0f;
            float now = Time.time;
            if (lord.Fighting && now >= thunderAt)
            {
                thunderAt = now + StormFx.Rnd(9f, 17f);
                if (still < 0.3f) Play(StormCue.Thunder, lord.PlayerAt + StormFx.AnyDir() * 60f);
            }
            Brush(now);
            Yield(dt);
            for (int i = voices.Count - 1; i >= 0; i--)
            {
                Voice v = voices[i];
                if (v.On != null)
                {
                    bool on = Alive(v);
                    v.Now = Mathf.MoveTowards(v.Now, on ? Mathf.Clamp01(v.Level()) : 0f, dt * (on ? 1.6f : 3f));
                    if (!on && v.Now <= 0f) { Halt(v); voices.RemoveAt(i); continue; }
                    if (Mathf.Abs(v.Now - v.Sent) > 0.02f || v.Now <= 0f && v.Sent > 0f) Send(v);
                }
                else if (now >= v.Until || v.Go == null) { voices.RemoveAt(i); continue; }
                Place(v);
            }
        }

        /// <summary>身子从你跟前掠过去：不是哪一招，只要够快够近就带一阵风。</summary>
        private void Brush(float now)
        {
            float d = (lord.Body.HeadAt - lord.PlayerAt).magnitude;
            if (d < nearest) { nearest = d; return; }
            if (d < nearest + 1.5f) return;
            if (nearest < 8f && lord.Speed > 11f && now - passedAt > 1.3f) Emit(StormCue.Pass, lord.Body.HeadAt, () => lord.Body.HeadAt, -7f);
            nearest = d;
        }

        // ---------------- 放 ----------------

        internal void Play(StormCue cue, Vector3 at) { Emit(cue, at, null, 0f); }

        /// <summary>预警：seconds 秒后打下来，声音在那之前收住，留出一个空拍。</summary>
        internal void Tell(StormCue cue, Vector3 at, float seconds)
        {
            fit = Mathf.Clamp((cue == StormCue.TellCrush ? 0.76f : 0.5f) / Mathf.Max(0.1f, seconds - 0.06f), 0.75f, 1.5f);
            Emit(cue, at, null, 0f);
            fit = 1f;
        }

        /// <summary>跟着走的：身子掠过去的风、吼声。</summary>
        internal void Follow(StormCue cue, Func<Vector3> where) { Emit(cue, where(), where, 0f); }

        private void Emit(StormCue cue, Vector3 at, Func<Vector3> where, float trim)
        {
            if (cue == StormCue.None || closed) return;
            float now = Time.time;
            if (now < next[(int)cue]) return;
            next[(int)cue] = now + Rest(cue);
            // 身子不在这一招上时，它的响动退半步，把前头让给正在扑过来的
            if (lord.Quiet && cue > StormCue.Suck && cue != StormCue.Struck) trim -= 2.5f;
            float weight = Weight(cue);
            // 砸地、塌工事和你挨的那一下常在同一瞬：后到的退四分贝，两声叠起来才不破
            if (weight >= 0.3f || cue == StormCue.Stomp || cue == StormCue.Crumble)
            {
                if (now - heavyAt < 0.08f) trim -= 4f;
                heavyAt = now;
            }
            yield = Mathf.Max(yield, weight);
            // 大钟是要命的那两招的记号，和它一起出来的吼往后站
            if (cue == StormCue.TellKill) bellAt = now;
            else if (cue == StormCue.Roar && now - bellAt < 0.5f) trim -= 8f;
            voice = new Voice { Go = new GameObject("StormLordVoice"), At = at, Where = where, Until = now + 6.5f };
            Place(voice);
            UnityEngine.Object.Destroy(voice.Go, 7f);
            voices.Add(voice);
            Layers(cue, trim);
            voice = null;
        }

        /// <summary>同一种声隔多久才再放：密的招不会叠成一团。</summary>
        private static float Rest(StormCue cue)
        {
            switch (cue)
            {
                case StormCue.Shoot: case StormCue.Spike: case StormCue.Mark: return 0.05f;
                case StormCue.Bolt: case StormCue.Stomp: case StormCue.Pearl: return 0.09f;
                case StormCue.Pass: case StormCue.Gale: return 0.45f;
                case StormCue.Growl: return 6f;
                case StormCue.Struck: return 0.3f;
                case StormCue.Roar: case StormCue.TellKill: return 1.2f;
                default: return 0.15f;
            }
        }

        /// <summary>
        /// t 往后的数是分贝。官方步枪连射约 −12.5：预警抬到差不多响，落地的重招盖过它，其余在它下面。
        /// </summary>
        private void Layers(StormCue cue, float t)
        {
            float p = StormFx.Rnd(0.96f, 1.04f);
            switch (cue)
            {
                case StormCue.TellDive: Own("tell_dive", t + 3.5f, fit); break;
                case StormCue.TellWave: Own("tell_wave", t + 3.5f, 1f); break;
                case StormCue.TellRain: Own("tell_rain", t + 3f, 1f); break;
                case StormCue.TellThunder: Own("tell_thunder", t + 3f, 1f); break;
                case StormCue.TellCrush: Own("tell_crush", t + 3.5f, fit); break;
                case StormCue.TellKill: Own("tell_kill", t + 2.5f, 1f); break;
                case StormCue.Suck: Own("suck", t + 3f, 1f); break;

                case StormCue.Arrive: Own("thunder_1", t + 4f, 1f); break;
                case StormCue.Roar: Own("roar", t, p); break;
                case StormCue.Growl: Own("growl", t - 1f, StormFx.Rnd(0.88f, 1.08f)); break;
                case StormCue.Strain: Own("strain", t + 2f, 1f); break;
                case StormCue.Snap: Own("snap", t + 0.5f, 1f); break;

                case StormCue.Pass:
                    passedAt = Time.time;
                    Own("pass_" + Other(cue, 3), t, p);
                    break;
                case StormCue.Gale: Own("gale", t, p); break;
                case StormCue.Fall: Own("fall", t + 1f, 1f); break;
                case StormCue.Slam: Own("slam_" + Other(cue, 2), t, p); break;
                case StormCue.Stomp: Own("stomp_" + Other(cue, 2), t, p); break;
                case StormCue.Flood: Own("flood", t, p); Own("slam_1", t - 5f, 0.9f); break;
                case StormCue.Burst: Own("burst", t, p); break;
                case StormCue.Bolt: Own("bolt_" + Other(cue, 3), t, p); break;
                case StormCue.Volley: Own("volley", t + 1f, p); break;
                case StormCue.Drag: Own("drag", t, p); break;
                case StormCue.Doom: Own("doom", t + 1f, 1f); break;

                case StormCue.Glow: Own("glow", t + 1f, 1f); break;
                case StormCue.Spit: Own("spit", t + 1f, p); break;
                case StormCue.Pearl: Own("pearl", t + 1f, p); break;
                case StormCue.Catch: Own("catch", t + 1f, p); break;
                case StormCue.Shoot: Own("shoot", t, StormFx.Rnd(0.92f, 1.1f)); break;
                case StormCue.Spike: Own("spike_" + Other(cue, 2), t, StormFx.Rnd(0.92f, 1.08f)); break;
                case StormCue.Taut: Own("taut", t + 1f, 1f); break;
                case StormCue.Cut: Own("string_cut", t + 1f, p); break;
                case StormCue.Haul: Own("haul", t, p); break;
                case StormCue.Wreck: Own("wreck", t, p); break;
                case StormCue.Crumble: Own("crumble", t, p); break;
                case StormCue.Mark: Own("mark", t + 3f, Step()); break;

                case StormCue.Struck: Own("struck_" + Other(cue, 2), t - 4f, p); break;
                case StormCue.Break: Own("broken", t + 1.5f, p); break;
                case StormCue.Lantern: Own("glow", t + 4f, 1.35f); break;
                case StormCue.Moon: Own("bell", t + 1f, 1.12f); break;
                case StormCue.Rise: Own("bell", t + 1f, 0.84f); break;
                case StormCue.Scatter: Own("scatter", t + 1f, 1f); break;
                case StormCue.Thunder: Own("thunder_" + Other(cue, 2), t, p); break;
            }
        }

        /// <summary>几条里随便挑一条，但不和自己上一回重样。</summary>
        private int Other(StormCue cue, int of)
        {
            int was = last[(int)cue], pick = was == 0 ? UnityEngine.Random.Range(1, of + 1) : UnityEngine.Random.Range(1, of);
            if (was != 0 && pick >= was) pick++;
            return last[(int)cue] = pick;
        }

        /// <summary>要记先后的那几道痕：一道比一道高，按五声音阶往上走；停一阵再从头数。</summary>
        private float Step()
        {
            if (Time.time - markAt > 2f) marks = 0;
            markAt = Time.time;
            switch (marks++ % 5)
            {
                case 0: return 0.75f;
                case 1: return 0.8909f;
                case 2: return 1f;
                case 3: return 1.1225f;
                default: return 1.3348f;
            }
        }

        // ---------------- 循环 ----------------

        /// <summary>一直响着的：on 说停就淡掉。它不在了、招收了都会停，不靠谁记得关。</summary>
        internal void Loop(string file, float gain, Func<bool> on, Func<Vector3> where, Func<float> level)
        {
            if (closed) return;
            var v = new Voice { Go = new GameObject("StormLordLoop"), Where = where, On = on, Level = level, Gain = gain, Sent = -1f };
            Place(v);
            v.Playing = Start(FileOf(file), v.Go, true);
            if (v.Playing == null) { UnityEngine.Object.Destroy(v.Go); return; }
            Send(v);
            voices.Add(v);
        }

        private static bool Alive(Voice v)
        {
            try { return v.On(); }
            catch (Exception e) { ModBehaviour.DevLog("[StormLord] [WARNING] 循环声的主人没了: " + e.Message); return false; }
        }

        private void Send(Voice v)
        {
            v.Sent = v.Now;
            Exception error;
            float volume = v.Now * Db(v.Gain);
            if (!BossRushOfficialAudio.TrySetEventVolume(v.Playing, volume, out error)) Warn("调音量", error);
#if BOSSRUSH_DEV
            Note("V", v.Go, "", volume, 1f);
#endif
        }

        private void Halt(Voice v)
        {
            Exception error;
            if (v.Playing != null) BossRushOfficialAudio.TryStopEvent(v.Playing, out error);
#if BOSSRUSH_DEV
            Note("E", v.Go, "", 0f, 1f);
#endif
            v.Playing = null;
            if (v.Go != null) UnityEngine.Object.Destroy(v.Go, 1f);
        }

        /// <summary>它走了：曲子还掉，循环的都停。响到一半的一声由它自己响完。</summary>
        internal void Close()
        {
            if (closed) return;
            closed = true;
            Tune(null);
            for (int i = voices.Count - 1; i >= 0; i--) if (voices[i].On != null) Halt(voices[i]);
            voices.Clear();
        }

        // ---------------- 落到官方音频 ----------------

        /// <summary>顺着真方向放到主角跟前：方向不变，距离压短。</summary>
        private void Place(Voice v)
        {
            if (v.Go == null) return;
            if (v.Where != null && (v.On == null || Alive(v))) v.At = v.Where();
            Vector3 ear = lord.PlayerAt, d = v.At - ear;
            float far = d.magnitude;
            v.Go.transform.position = far < 0.05f ? ear : ear + d * (StormLordRules.Hear(far) / far);
#if BOSSRUSH_DEV
            Note("M", v.Go, "", 0f, 1f);
#endif
        }

        /// <summary>打赢它以前，影子掠过去时云上面那一声低吼：两条轮着来。它这时没有真身，声音挂在影子自己的那个点上。</summary>
        internal static void Above(GameObject on, bool second)
        {
            object playing;
            Exception error;
            string path = FileOf("above_" + (second ? "2" : "1"));
            if (!BossRushOfficialAudio.TryPostCustomSfx(path, on, false, out playing, out error)) { ModBehaviour.DevLog("[StormLord] [WARNING] 影子那声吼放不出来: " + (error != null ? error.Message : path)); return; }
            if (playing != null) BossRushOfficialAudio.TrySetEventPitch(playing, StormFx.Rnd(0.94f, 1.04f), out error);
        }

        private void Own(string file, float db, float pitch) { Set(Start(FileOf(file), voice.Go, false), db, pitch); }

        private object Start(string path, GameObject on, bool loop)
        {
            object playing = null;
            Exception error = null;
            if (!File.Exists(path)) Warn("缺文件 " + path, null);
            else if (!BossRushOfficialAudio.TryPostCustomSfx(path, on, loop, out playing, out error)) Warn(path, error);
#if BOSSRUSH_DEV
            Note(loop ? "L" : "S", on, path, 1f, 1f);
#endif
            return playing;
        }

        private void Set(object playing, float db, float pitch)
        {
            if (playing == null) return;
            Exception error;
            if (!BossRushOfficialAudio.TrySetEventVolume(playing, Db(db), out error)) Warn("调音量", error);
            if (Mathf.Abs(pitch - 1f) > 0.001f && !BossRushOfficialAudio.TrySetEventPitch(playing, pitch, out error)) Warn("调音高", error);
#if BOSSRUSH_DEV
            Note("P", voice.Go, "", Db(db), pitch);
#endif
        }

        private void Warn(string what, Exception error)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning("[StormLord] 声音放不出来（打法不受影响）：" + what + (error != null ? " " + error.Message : ""));
        }

        private static float Db(float db) { return Mathf.Pow(10f, db / 20f); }

#if BOSSRUSH_DEV
        /// <summary>离线混样片用的记录：谁、什么时候、在主角的哪边、多响。接上才记。</summary>
        internal static Action<string> DevTape;

        private void Note(string kind, GameObject go, string what, float volume, float pitch)
        {
            if (DevTape == null || go == null) return;
            Vector3 d = go.transform.position - lord.PlayerAt;
            DevTape(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}\t{1:0.0000}\t{2}\t{3:0.000}\t{4:0.000}\t{5:0.000}\t{6:0.0000}\t{7:0.0000}\t{8}",
                kind, Time.time, go.GetInstanceID(), Vector3.Dot(d, lord.Side), d.y, Vector3.Dot(d, lord.Up), volume, pitch, what));
        }
#endif
    }
}
