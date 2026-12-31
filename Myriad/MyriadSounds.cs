using System;
using System.Collections.Generic;
using System.IO;
using ThreadPool = System.Threading.ThreadPool;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 只保留声源和相对文件名。地图与装备拆包后，同一目录下的不同录音可能来自不同包。
    internal sealed partial class MyriadSounds : IDisposable
    {
        private sealed class Cue
        {
            internal string Event;
            internal string[] Files;
            internal bool Loop, Silent;
            internal float Seconds;
        }

        // 生成表只含固定标识、路径和录音长度。构造后不可增删，不存场景对象。
        private static readonly IReadOnlyDictionary<string, Cue> Index = BuildIndex();
        private static readonly string[] Shifts = { "R01", "R02", "R03", "R04", "R05", "R06", "R07", "R08", "R09" };
        private static readonly string[] Themes = { "MyriadM1", "MyriadM2a", "MyriadM2b", "MyriadM2c",
            "MyriadM2d", "MyriadM2e", "MyriadM3", "MyriadM4", "MyriadM5" };



        private sealed class Voice
        {
            internal readonly GameObject Emitter;
            internal readonly Duckov.AudioObject Audio;
            internal Transform Follow;
            internal Vector3 Point;
            internal string Code;
            internal object Event;
            internal float TimeLeft, Volume;
            internal bool Loop;

            internal Voice(Transform parent)
            {
                Emitter = new GameObject("MyriadVoice");
                Emitter.transform.SetParent(parent, false);
                Audio = Emitter.AddComponent<Duckov.AudioObject>();
            }

            internal void Level(float value)
            {
                if (Event == null || Mathf.Abs(Volume - value) < .005f && value != 0 && value != 1 || Volume == value) return;
                Exception error;
                if (BossRushOfficialAudio.TrySetEventVolume(Event, value, out error)) Volume = value;
            }

            internal void Stop()
            {
                if (Event != null)
                {
                    Exception error;
                    if (!BossRushOfficialAudio.TryStopAll(Audio, out error)) BossRushOfficialAudio.TryStopEvent(Event, out error);
                }
                Code = null;
                Event = null;
                Follow = null;
                Loop = false;
            }
        }

        private readonly Transform group;
        private readonly List<Voice> voices = new List<Voice>(24);
        private readonly Dictionary<string, int> next = new Dictionary<string, int>(16);
        private readonly Dictionary<string, string> paths = new Dictionary<string, string>(104);
        private readonly HashSet<string> warned = new HashSet<string>();
        private readonly List<Lease> bosses = new List<Lease>(6);
        private readonly Voice layer;
        private object mainTrack;
        private string scene, layerFile, stageFile;
        private bool finale, extraHit;
        private bool storySilent;
        private float storyGain = 1f;
        private float well;
        private Transform stage;
        private volatile Exception primeFailure;
        private volatile bool closed;
        private volatile bool warmed;
        private volatile int read;
        private MyriadDeck current;
        private bool entered;

        internal bool Warmed { get { return warmed; } }
        internal bool InBattle { get { return bosses.Count != 0 || finale; } }
        internal int Preloaded { get { return read; } }

        internal MyriadSounds(Transform root)
        {
            if (!root) throw new ArgumentNullException(nameof(root));
            group = new GameObject("MyriadSounds").transform;
            group.SetParent(root, false);
            for (int i = 0; i < 12; ++i) voices.Add(new Voice(group));
            layer = new Voice(group);
            Prepare();
        }

        private void Problem(string key, Exception e = null)
        {
            if (warned.Add(key))
                ModBehaviour.CriticalLog("myriad-audio-" + key, "[Myriad] audio " + key + " " + e?.Message);
        }

        // 预编译发声链，不触碰引擎或播放事件。只在装图期间跑一次。
        private void PrimeMethods()
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.DeclaredOnly;
            foreach (var method in typeof(MyriadSounds).GetMethods(flags))
            {
                if (closed) return;
                switch (method.Name)
                {
                    case nameof(Emit): case nameof(Play): case nameof(Warn): case nameof(Find):
                    case nameof(Take): case nameof(Rent): case nameof(Ear): case nameof(Position):
                    case nameof(Move): case nameof(OneShot):
                        method.MethodHandle.GetFunctionPointer();
                        break;
                }
            }
        }

        // 路径与包归属在主线程解析。后台只翻页预读，不创建实例、不往混音器投静音事件。
        private void Prepare()
        {
            var warm = new List<string>(112);
            foreach (var cue in Index.Values)
            {
                if (cue.Files == null) continue;
                foreach (var name in cue.Files)
                {
                    if (paths.ContainsKey(name)) continue;
                    string path = BossRushPacks.AssetPath("Assets", "Sounds", "Myriad", name);
                    paths.Add(name, path);
                    warm.Add(path);
                }
            }
            layerFile = BossBgmCoordinator.ScoreFile(Themes[0], true);
            stageFile = BossBgmCoordinator.ScoreFile(Themes[8]);
            foreach (var key in Themes) warm.Add(BossBgmCoordinator.ScoreFile(key));
            warm.Add(layerFile);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    try
                    {
                        PrimeMethods();
                        BossRushOfficialAudio.PrepareCustomSfxMethods(() => !closed);
                    }
                    catch (Exception e) { primeFailure = e; }
                    var buffer = new byte[65536];
                    foreach (var file in warm)
                    {
                        if (closed) return;
                        if (string.IsNullOrEmpty(file)) continue;
                        try
                        {
                            using (var input = File.OpenRead(file))
                                while (input.Read(buffer, 0, buffer.Length) != 0) if (closed) return;
                            ++read;
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                }
                finally { warmed = true; }
            });
        }

        private static Vector3 Ear()
        {
            var main = CharacterMainControl.Main;
            return main ? main.transform.position : Vector3.zero;
        }

        internal static Vector3 Position(string code, Vector3 at, Vector3 ear, bool tower = false)
        {
            // 声音按最近一圈定位。不要给发声体套在会原地重排、卸载的屋根上。
            at.x = (float)MyriadGrid.Nearest(at.x, ear.x, tower ? MyriadGrid.Pitch * 4 : MyriadGrid.Width);
            at.z = (float)MyriadGrid.Nearest(at.z, ear.z, tower ? MyriadGrid.Pitch * 4 : MyriadGrid.Height);
            switch (code)
            {
                case "D01": case "D02": case "D03": case "D04": case "D05": case "D06":
                case "D09": case "D10": case "D11": case "D14": case "D15": case "D16":
                case "R01": case "R02": case "R03": case "R04": case "R05": case "R06":
                case "R07": case "R08": case "R09":
                    // 远近已由录音分档，一排只发一次，不再按 19 米截断。
                    return ear + Vector3.ClampMagnitude(at - ear, 3.2f);
                case "D13":
                    return (at - ear).sqrMagnitude <= 1600 ? EnemyStrikeMark.Carry(at, ear) : at;
                case "W06": return ear + Vector3.down * 3f;
                case "P01": case "P02": case "P03": case "P05":
                    return EnemyStrikeMark.Carry(at, ear);
                default: return at;
            }
        }

        internal void Play(string code, Transform source)
        {
            if (source) Emit(code, source, source.position);
        }

        internal void Play(string code, Vector3 at) { Emit(code, null, at); }

        private Voice Find(string code, Transform source)
        {
            foreach (var v in voices)
                if (v.Code == code && ReferenceEquals(v.Follow, source)) return v;
            return null;
        }

        internal void Stop(string code, Transform source)
        {
            if (string.IsNullOrEmpty(code)) return;
            foreach (var v in voices)
                if (v.Code == code && ReferenceEquals(v.Follow, source)) v.Stop();
        }

        private Voice Rent()
        {
            Voice spare = null;
            foreach (var v in voices)
            {
                if (v.Code == null) return v;
                if (!v.Loop && v.Code != "M5" && v.Code[0] != 'D' && (spare == null || spare.TimeLeft > v.TimeLeft))
                    spare = v;
            }
            if (voices.Count < 24)
            {
                var fresh = new Voice(group);
                voices.Add(fresh);
                return fresh;
            }
            spare?.Stop();
            return spare;
        }

        private void Emit(string code, Transform source, Vector3 point)
        {
            if (closed || !group || string.IsNullOrEmpty(code)) return;
            Cue cue;
            bool music = code == "M5";
            if (music) cue = StageCue;
            else if (!Index.TryGetValue(code, out cue)) { Problem(code); return; }
            if (cue.Silent || storySilent && !cue.Loop && !music) return;
            if ((cue.Loop || music || code[0] == 'D' || code[0] == 'R') && Find(code, source) != null) return;
            var ear = Ear();
            var at = Position(code, point, ear, current == MyriadDeck.Tower);
            if (code == "D13" && (at - ear).sqrMagnitude > 1600) return;
            // 常规怪物招式的短促声走公用入口。更夫、绞盘的移动信号需要跟随和打断。
            if (code[0] == 'B' || code[0] == 'P' && code != "P01" && code != "P02" && code != "P03" && code != "P05")
            {
                OneShot(cue, at, Take(code, cue));
                return;
            }
            var voice = Rent();
            if (voice == null) { Problem("voices"); return; }
            voice.Code = code;
            voice.Follow = source;
            voice.Point = point;
            voice.Loop = cue.Loop;
            voice.TimeLeft = cue.Seconds + (music ? 0 : .16f);
            voice.Volume = 1f;
            voice.Emitter.transform.position = at;
            Exception error = null;
            string file = music ? stageFile : cue.Files == null ? null : paths[Take(code, cue)];
            bool posted = cue.Event != null
                ? BossRushOfficialAudio.TryPost(cue.Event, voice.Emitter, out voice.Event, out error)
                : !string.IsNullOrEmpty(file) && File.Exists(file) &&
                    BossRushOfficialAudio.TryPostCustomSfx(file, voice.Emitter, cue.Loop, out voice.Event, out error);
            if (!posted || voice.Event == null)
            {
                voice.Stop();
                Problem(code, error);
                return;
            }
            voice.Level(BaseGain(code) * (cue.Loop || music ? storyGain : 1f));
        }

        // 只借空的发声体，不挤掉预警、枪响或机关。不再向 AI 发第二次脚步/使用物品的噪声。
        internal bool Whisper(string cueOrEvent, Vector3 point, float volume)
        {
            if (closed || storySilent || !group || string.IsNullOrEmpty(cueOrEvent)) return false;
            Cue cue;
            bool known = Index.TryGetValue(cueOrEvent, out cue);
            if (known && (cue.Loop || cue.Silent)) return false;
            foreach (var voice in voices)
            {
                if (voice.Code != null) continue;
                voice.Code = "Ghost";
                voice.Point = voice.Emitter.transform.position = point;
                voice.TimeLeft = known ? cue.Seconds + .16f : 2.5f;
                voice.Volume = 1f;
                Exception error;
                bool posted = known && cue.Files != null
                    ? BossRushOfficialAudio.TryPostCustomSfx(paths[Take(cueOrEvent, cue)], voice.Emitter,
                        false, out voice.Event, out error)
                    : BossRushOfficialAudio.TryPost(known ? cue.Event : cueOrEvent, voice.Emitter, out voice.Event, out error);
                if (!posted || voice.Event == null)
                {
                    voice.Stop();
                    Problem(cueOrEvent, error);
                    return false;
                }
                voice.Level(Mathf.Clamp01(volume));
                return true;
            }
            return false;
        }

        internal void StopWhispers() { Stop("Ghost", null); }

        private string Take(string code, Cue cue)
        {
            if (cue.Files == null) return null;
            if (cue.Files.Length == 1) return cue.Files[0];
            int i;
            next.TryGetValue(code, out i);
            next[code] = (i + 1) % cue.Files.Length;
            return cue.Files[i];
        }

        private static void OneShot(Cue cue, Vector3 at, string name)
        {
            if (cue.Event != null) EnemyStrikeMark.Cue(cue.Event, at);
            else EnemyStrikeMark.Sound("Myriad/" + name, at, cue.Seconds + .35f);
        }

        // 装备跟角色离开万间，在核心包取自己的四个录音。左右铃共用同一录音，左右声像来自拍摄方向。
        internal static void Equipment(string code, Vector3 at)
        {
            Cue cue;
            // 纸衣、算盘珠和纸人借窗纸、铁算盘、皮影的录音，别的场景声不从装备上放。
            if (string.IsNullOrEmpty(code) || code[0] != 'E' && code != "P13" && code != "P14" && code != "B07" && code != "B15" ||
                !Index.TryGetValue(code, out cue)) return;
            var ear = Ear();
            if (code == "E06" || code == "E07")
            {
                var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
                var right = cam ? cam.transform.right : Vector3.right;
                at = ear + right * (code == "E06" ? -4 : 4) + Vector3.up;
            }
            else if (code == "E01" || code == "E02") at = EnemyStrikeMark.Carry(at, ear);
            OneShot(cue, at, cue.Files == null ? null : cue.Files[0]);
        }

        internal void Warn(MyriadPattern pattern, bool far, Transform origin)
        {
            if (!MyriadRules.VibrationOnly(pattern)) Play(MyriadRules.DrumCue(pattern, far), origin);
        }

        internal void Impact(MyriadPattern pattern)
        {
            if (closed || !MyriadRules.VibrationOnly(pattern)) return;
            var ear = Ear();
            BestiaryHitFx.Shake(BestiaryHitTier.Medium, ear, Vector3.down, ear, Time.time);
        }

        internal void Move(Transform room, int distance, int phase)
        {
            Motion(room,distance,phase,false);
        }

        internal void Latch(Transform room, int distance, bool brakePlayed)
        {
            Motion(room,distance,2,brakePlayed);
        }

        private void Motion(Transform room, int distance, int phase, bool brakePlayed)
        {
            if (!room || distance < 0 || (uint)phase > 2) return;
            if (phase == 2)
                for (int i = 3; i < 6; ++i) Stop(Shifts[i], room);
            if (phase!=2 || !brakePlayed) Play(Shifts[phase * 3 + Math.Min(distance, 2)], room);
            // 听得见的一间发一次，避免半桥两端、四道门或整排相互叠响。
            if (distance!=0) return;
            if (phase==0)
            {
                Play("R15",room);
                Play("R17",room);
            }
            else if (phase==2) Play("R16",room);
        }


        private static readonly Cue StageCue = new Cue { Seconds = 90f };

        // 戏台的单声道乐曲只挂在真实舞台上，离开听距后仍按原进度演下去。
        internal void Stage(Transform source)
        {
            if (closed || ReferenceEquals(source, stage)) return;
            if (stage) Stop("M5", stage);
            stage = source;
            if (!stage) return;
            Play("H17", stage);
            Play("M5", stage);
        }

        internal void Finale(bool active)
        {
            if (closed || active == finale) return;
            finale = active;
            RefreshScene();
        }

        private void RefreshScene()
        {
            string desired = finale ? Themes[7] : entered && current == MyriadDeck.Eaves ? Themes[6] : null;
            if (desired == scene) return;
            if (scene != null) BossBgmCoordinator.ReleaseSceneBgm(group);
            scene = desired;
            if (scene != null && !BossBgmCoordinator.AcquireSceneBgm(scene, group)) Problem(scene);
        }

        private struct Lease
        {
            internal Object Owner;
            internal Transform Token;
            internal string Key;
        }

        internal void Boss(string code, Object owner, bool active)
        {
            if (closed || ReferenceEquals(owner, null)) return;
            string key = null;
            for (int i = 0; i < 6; ++i)
                if (string.Equals(Themes[i], code, StringComparison.Ordinal) ||
                    string.Equals(Themes[i].Substring(6), code, StringComparison.Ordinal)) { key = Themes[i]; break; }
            if (key == null) return;
            for (int i = bosses.Count - 1; i >= 0; --i)
            {
                var old = bosses[i];
                if (!ReferenceEquals(old.Owner, owner)) continue;
                if (active && old.Key == key || !active && old.Key != key) return;
                Release(i);
            }
            if (active && owner)
            {
                // 主体有可能先被池化或销毁。给自己持有的租约留一份有效令牌，能在后续帧归还。
                var token = new GameObject(key).transform;
                token.SetParent(group, false);
                if (BossBgmCoordinator.AcquireBossBgm(key, token))
                    bosses.Add(new Lease { Key = key, Owner = owner, Token = token });
                else
                {
                    Object.Destroy(token.gameObject);
                    Problem(key);
                }
            }
            SyncLayer();
        }

        private void Release(int i)
        {
            Lease lease = bosses[i];
            bosses.RemoveAt(i);
            BossBgmCoordinator.ReleaseBossBgm(lease.Key, lease.Token);
            if (lease.Token) Object.Destroy(lease.Token.gameObject);
            if (lease.Key == Themes[0] && !HasDrummer()) extraHit = false;
        }

        private bool HasDrummer()
        {
            foreach (var lease in bosses) if (lease.Key == Themes[0]) return true;
            return false;
        }

        // M1 两条 PCM 轨同帧投给官方 Music/custom_loop。半血只动第二槌音量，不重启主曲。
        private void SyncLayer()
        {
            object playing = HasDrummer() ? BossBgmCoordinator.BossEvent(Themes[0]) : null;
            if (ReferenceEquals(playing, mainTrack)) return;
            layer.Stop();
            mainTrack = playing;
            if (playing == null) return;
            Exception error = null;
            if (string.IsNullOrEmpty(layerFile) || !File.Exists(layerFile) ||
                !BossRushOfficialAudio.TryMusicLayer(layer.Audio, layerFile, out layer.Event, out error))
            {
                Problem("M1 layer", error);
                return;
            }
            layer.Volume = 1f;
            layer.Level(extraHit ? storyGain : 0f);
        }

        internal void DoubleMallet(bool active)
        {
            if (closed) return;
            extraHit = active;
            layer.Level(active ? storyGain : 0f);
        }

        private float BaseGain(string code)
        {
            if (code == "W06" || code == "W02") return well;
            if (code == "H02") return .25f;
            return code == "H10" ? .62f : 1f;
        }

        // 不碰总线和用户设置。只调本局自己持有的曲子和循环声源，保留录音播放相位。
        internal void StorySilence(bool active)
        {
            if (closed || active == storySilent) return;
            storySilent = active;
            if (!active) return;
            storyGain = 0;
            foreach (var voice in voices)
                if (voice.Code != null)
                {
                    if (voice.Loop || voice.Code == "M5") voice.Level(0);
                    else voice.Stop();
                }
            ScoreGain();
        }

        private void ScoreGain()
        {
            var key = BossBgmCoordinator.PlayingBossKey;
            if (key == null)
            {
                if (scene != null && scene == BossBgmCoordinator.PlayingSceneKey)
                    BossBgmCoordinator.Level(null, storyGain);
            }
            else
                foreach (var music in bosses)
                    if (music.Key == key) { BossBgmCoordinator.Level(key, storyGain); break; }
            layer.Level(extraHit ? storyGain : 0f);
        }

        internal void Tick(MyriadDeck deck, float dt)
        {
            if (closed || !group) return;
            if (primeFailure != null)
            {
                ModBehaviour.DevLog("[Myriad] 声音预编译未完成 " + primeFailure.Message);
                primeFailure = null;
            }
            if (!entered || deck != current)
            {
                entered = true;
                current = deck;
                RefreshScene();
                if (deck == MyriadDeck.Well) Play("W06", group);
            }
            dt = Mathf.Max(0, dt);
            bool resuming = storyGain < 1f;
            if (resuming && !storySilent) storyGain = Mathf.MoveTowards(storyGain, 1f, dt * 1.54f);
            well = Mathf.MoveTowards(well, deck == MyriadDeck.Well ? 1f : 0f, dt * 1.6f);
            var ear = Ear();
            bool curtain = false;
            foreach (var voice in voices)
            {
                if (voice.Code == null) continue;
                if (!ReferenceEquals(voice.Follow, null) && !voice.Follow)
                {
                    if (voice.Code == "M5") stage = null;
                    voice.Stop();
                    continue;
                }
                if (!voice.Loop && (voice.TimeLeft -= dt) <= 0)
                {
                    curtain |= voice.Code == "M5";
                    voice.Stop();
                    continue;
                }
                if (voice.Code == "W06")
                {
                    if (well == 0 && deck != MyriadDeck.Well) { voice.Stop(); continue; }
                }
                if (voice.Code == "W06" || voice.Code == "W02" || resuming && (voice.Loop || voice.Code == "M5"))
                    voice.Level(BaseGain(voice.Code) * storyGain);
                Vector3 at = voice.Follow ? voice.Follow.position : voice.Point;
                voice.Emitter.transform.position = Position(voice.Code, at, ear, current == MyriadDeck.Tower);
            }
            if (curtain && stage) { Play("H18", stage); stage = null; }
            for (int i = bosses.Count - 1; i >= 0; --i)
                if (!bosses[i].Owner) Release(i);
            SyncLayer();
            if (resuming) ScoreGain();
        }

        public void Dispose()
        {
            if (closed) return;
            if (storyGain < 1f) { storyGain = 1f; ScoreGain(); }
            closed = true;
            if (scene != null) BossBgmCoordinator.ReleaseSceneBgm(group);
            layer.Stop();
            mainTrack = null;
            // 先归还早期租约，避免清场时把已被抢占的曲子接回来一次。
            while (bosses.Count != 0) Release(0);
            foreach (var v in voices) v.Stop();
            if (group) Object.Destroy(group.gameObject);
            stage = null;
        }
    }

    internal static partial class MyriadItemRuntime
    {
        static partial void GearCue(string code, Vector3 position) { MyriadSounds.Equipment(code, position); }
    }
}
