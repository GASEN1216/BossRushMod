using System;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadSounds
    {
        // 贴门只向官方声道投本趟这一段，基地不预读整张地图。
        internal sealed class Listener : IDisposable
        {
            private readonly MyriadDoorInteractable point;
            private readonly MyriadPattern pattern;
            private readonly Transform latch;
            private readonly Voice voice;
            private readonly Vector3 center;
            private bool closed, playing, score;
            private MyriadCaption words;

            internal Listener(MyriadDoorInteractable host, Transform post, MyriadPattern next)
            {
                point = host;
                pattern = next;
                latch = post;
                center = post.localPosition;
                voice = new Voice(post);
                var group = NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(point, "[Myriad]");
                var action = NPCInteractionGroupHelper.AddSubInteractable<MyriadTalk>(point.transform, "Listen", group, x =>
                {
                    NPCInteractionGroupHelper.GetOrCreateGroupList(x, "[Myriad]");
                    x.BindLine("M.listen", "M.listen", CanListen, () => Listen().Forget());
                });
                if (!action) throw new InvalidOperationException("Myriad listen");
            }

            private bool Close()
            {
                var who = CharacterMainControl.Main;
                return !closed && point && latch && who && !SceneLoader.IsSceneLoading &&
                    (point.transform.position - who.transform.position).sqrMagnitude < 10;
            }

            private bool CanListen() { return Close() && !playing && point.CanTravel; }

            private void Beat(string key, float gain)
            {
                string file = BossRushPacks.AssetPath("Assets", "Sounds", "Myriad", Index[key].Files[0]);
                Exception error;
                voice.Stop();
                if (!BossRushOfficialAudio.TryPostCustomSfx(file, voice.Emitter, false, out voice.Event, out error))
                    throw new InvalidOperationException("Myriad door " + key, error);
                voice.Volume = 1f;
                voice.Level(gain);
            }

            private async UniTaskVoid Listen()
            {
                if (!CanListen()) return;
                playing = true;
                try
                {
                    int listeningSlot = Saves.SavesSystem.CurrentSlot;
                    // 掌鼓人歇下以后，谁家敲鼓就有了讲究。换过别的结局也还听得出来。
                    var story = MyriadRuntimeModule.Persistence?.Load();
                    bool after = story != null && story.SignedBefore;
                    string id = "D0" + (1 + (int)pattern);
                    string text = MyriadLines.Text(id + ".name") + "  " + MyriadLines.Text(id + ".ear");
                    if (after) text += "\n" + MyriadLines.Text(id + ".shift") + (story.Rested ? "  " + MyriadLines.Text(id + ".after") : "");
                    // 鼓要敲四五秒，字也陪着留到敲完。
                    if (words == null) words = new MyriadCaption("MyriadListen");
                    words.Say(text, Mathf.Max(5f, MyriadCaption.Reading(text)));
                    string preview = MyriadRules.DrumCue(pattern, false);
                    var cue = Index[preview];
                    bool plain = pattern == MyriadPattern.Plain;
                    if (!cue.Silent && !plain) Beat(preview, .5f);
                    float begin = Time.unscaledTime;
                    int pulse = 0;
                    while (Close())
                    {
                        float t = Time.unscaledTime - begin;
                        if (t >= (cue.Silent ? 3.2f : plain ? 4.7f : cue.Seconds)) break;
                        if (plain && pulse < 3 && t >= 1.5f * pulse)
                        {
                            // 三击各量起音 150 ms，照近场平鼓的相对力度还原。
                            // 原始 D11 比 D09 高 6 dB，原样拼会听成反鼓。
                            if (pulse == 0) Beat("D09", 1f);
                            else if (pulse == 1) Beat("D10", .85f);
                            else Beat("D11", .495f);
                            ++pulse;
                        }
                        if (cue.Silent)
                        {
                            if (pulse < 3 && t >= pulse)
                            {
                                var at = Ear();
                                BestiaryHitFx.Shake(BestiaryHitTier.Medium, at, Vector3.down, at, Time.time);
                                ++pulse;
                            }
                            float a = Mathf.Repeat(t, 1);
                            latch.localPosition = center + Vector3.forward * (.018f * Mathf.Exp(-a * 8) * Mathf.Sin(69 * a));
                        }
                        await UniTask.Yield();
                    }
                    if (Close() && (!(plain || cue.Silent) || pulse == 3))
                    {
                        NpcQuestRuntimeModule.HeardThroughDoor(listeningSlot);
                        if (!after) return;
                        score = BossBgmCoordinator.AcquireSceneBgm(Themes[7], latch);
                        while (score && Close() && Time.unscaledTime - begin < 64) await UniTask.Yield();
                    }
                }
                catch (Exception ex) { if (!closed) Debug.LogWarning("[Myriad] door " + ex); }
                finally { if (!closed) Stop(); }
            }

            private void Stop()
            {
                playing = false;
                if (score) BossBgmCoordinator.ReleaseSceneBgm(latch);
                score = false;
                if (latch) latch.localPosition = center;
                voice.Stop();
            }

            public void Dispose()
            {
                if (closed) return;
                closed = true;
                Stop();
                words?.Dispose();
                words = null;
                if (voice.Emitter) UnityEngine.Object.Destroy(voice.Emitter);
            }
        }
    }
}
