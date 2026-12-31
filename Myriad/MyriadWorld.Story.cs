using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    // 笔记页只镜像当前存档。每次进场、切槽或切语言重新注入标题与正文。
    internal sealed class MyriadNotes
    {
        private readonly string[] keys = new string[16];
        private int mask = -1;
        private bool chinese, signed, warned;

        internal static string Id(int i) { return "N" + (i + 1).ToString("D2"); }
        private static void AppendParagraphs(List<string[]> list, string[] pair)
        {
            string[] zh = pair[0].Split('\n');
            string[] en = pair[1].Split('\n');
            int count = Math.Max(zh.Length, en.Length);
            for (int k = 0; k < count; k++)
                list.Add(new[] { k < zh.Length ? zh[k] : string.Empty, k < en.Length ? en[k] : string.Empty });
        }

        internal static string[][] Lines(int i, bool paid)
        {
            var list = new List<string[]>();
            AppendParagraphs(list, MyriadLines.Pair(Id(i) + ".body"));
            if (i == 1)
            {
                AppendParagraphs(list, MyriadLines.Pair("N02.under"));
                if (paid) AppendParagraphs(list, MyriadLines.Pair("S.paid"));
            }
            else if (i == 3)
            {
                AppendParagraphs(list, MyriadLines.Pair("N04.line"));
            }
            else if (i == 13)
            {
                AppendParagraphs(list, MyriadLines.Pair("N14.last"));
            }
            return list.ToArray();
        }

        internal void Reset() { mask = -1; }

        internal void Mirror(MyriadPersistence save)
        {
            if (save == null || !save.Writable) return;
            var d = save.Load();
            int now = d.Clues | d.Hidden << 4 | d.Heard << 7 | (save.ShownEndings(d) << 13);
            bool lang = L10n.IsChinese;
            bool paid = d.Rested && (now & 8192) != 0;
            if (now == mask && lang == chinese && paid == signed) return;
            try
            {
                for (int i = 0; i < keys.Length; ++i)
                {
                    string id = Id(i);
                    keys[i] = "BossRush_Myriad_" + id;
                    string prefix = "Note_" + keys[i];
                    LocalizationHelper.InjectLocalization(prefix + "_Title", MyriadLines.Text(id + ".title"));
                    var body = Lines(i, paid);
                    string text = "";
                    for (int j = 0; j < body.Length; j++)
                        text += (j == 0 ? "" : "\n") + body[j][lang ? 0 : 1];
                    LocalizationHelper.InjectLocalization(prefix + "_Content", text);
                }
                if (!MoonwatchStory.Mirror(keys, now)) return;
                if (d.LightCount == 24) MyriadHonors.Award("lights_on");
                mask = now;
                chinese = lang;
                signed = paid;
                warned = false;
            }
            catch (Exception ex)
            {
                if (!warned) Debug.LogWarning("[Myriad] NoteIndex " + ex);
                warned = true;
            }
        }
    }

    internal sealed partial class MyriadWorld
    {
        private CancellationTokenSource reading;
        private DuckovDialogueActor paperReader;
        private int readPages;

        private void InstallPages()
        {
            var collection = CollectiblesRuntimeModule.Current?.Data;
            if (collection != null && collection.RegisteredInSeries(CollectibleSeries.Myriad) == 18)
                MyriadRuntimeModule.Persistence?.Stage(lights: 1 << 22);
            readPages = Story.Clues | Story.Hidden << 4 | Story.Heard << 7;
            foreach (var room in Rooms)
            {
                if (room == null) continue;
                if (room.Front == "roof09") Page(room, 0, "plaque", -3f, 1);
                if (room.Front == "well10" && !states.Current(MyriadSite.Gear).Baseline)
                    Page(room, 5, "wheel", -1.92f, 0);
            }
            Page(ById[1, 5], 1, "debt", -4, -2.49f);
            Page(LowHome, 2, "bed", -3.45f, -3);
            Page(ById[3, 0], 3, "wall", -4, 5.09f);
            Page(ById[1, 12], 4, "ink", 4, -2.49f);
            Page(ById[1, 30], 6, "mirror", -6.87f, -6.87f);
            InstallBranches();
            PlaqueHung += RestAtLast;
        }

        private void Page(MyriadHouse room, int i, string prompt, float x, float z)
        {
            if (i >= 2 && !Story.SecondChapter) return;
            var id = MyriadNotes.Id(i);
            string key = "BossRush_Myriad_" + id;
            Sign(key, id + ".title");
            var site = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                room.Root, "Clue_" + id, new Vector3(x, .82f, z), marker =>
                {
                    marker.BindLine("Read_" + id, "S." + prompt, () => AtPage(room, marker),
                        () => ReadPage(room, marker, i, key).Forget());
                    var sensor = marker.GetComponent<SphereCollider>();
                    sensor.radius = 1.44f;
                    sensor.isTrigger = true;
                });
            if (!site) throw new InvalidOperationException(key);
        }

        private bool AtPage(MyriadHouse room, MyriadTalk marker)
        {
            var player = CharacterMainControl.Main;
            return !disposed && player && marker && !TellingEnding && CanUseSite() && !FloorMoving && !InCloset && !Traveling &&
                !TokenBusy && Current == room.Deck && (player.transform.position - marker.transform.position).sqrMagnitude <= 5;
        }

        private void ClosePage(UIInputEventData input)
        {
            if (input == null || input.Used || !paperReader || !DialogueManager.IsDialogueActiveFor(paperReader)) return;
            input.Use();
            reading?.Cancel();
        }

        private async UniTaskVoid ReadPage(MyriadHouse room, MyriadTalk marker, int i, string key)
        {
            if (!AtPage(room, marker) || reading != null || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active) return;
            var span = new CancellationTokenSource();
            reading = span;
            UIInputManager.OnCancelEarly += ClosePage;
            try
            {
                int serial = DialogueManager.SequenceFailureSerial;
                paperReader = DialogueActorFactory.Create(marker.gameObject, key, key, Vector3.up);
                if (!paperReader) return;
                if (i == 1)
                {
                    sounds.Play("H16", marker.transform);
                    sounds.Play("P14", marker.transform);
                    FlickerRoom(room, .65f);
                }
                else if (i == 2)
                {
                    sounds.Play("P10", marker.transform);
                    FlickerRoom(room, .8f);
                }
                else if (i == 3)
                {
                    sounds.Play("B05", marker.transform);
                }
                else if (i >= 4 && i <= 6)
                {
                    sounds.Play(i == 6 ? "P10" : "P13", marker.transform);
                    FlickerRoom(room, .5f);
                }
                var pages = new List<string[]>(MyriadNotes.Lines(i, Story.Rested && !TellingEnding));
                if (i == 2 && (Story.Clues & 4) == 0) pages.Insert(0, MyriadLines.Pair("M1.lowdoor_open"));
                if (i == 3 && Story.Visits > 0)
                    pages.Add(Fill(MyriadLines.Pair(Story.Deaths > 0 ? "N04.count" : "N04.never"), Story.Visits, Story.Deaths));
                await DialogueManager.ShowDialogueSequenceBilingual(paperReader, pages.ToArray(), key, span.Token);
                if (span.IsCancellationRequested || !AtPage(room, marker) || serial != DialogueManager.SequenceFailureSerial ||
                    (readPages & 1 << i) != 0) return;
                var save = MyriadRuntimeModule.Persistence;
                if (save == null || !save.Stage(clues: i < 4 ? 1 << i : 0, hidden: i < 4 ? 0 : 1 << (i - 4))) return;
                readPages |= 1 << i;
                var count = i < 4 ? MyriadStoryData.Bits(readPages & 15) : MyriadStoryData.Bits((readPages >> 4) & 7);
                await DialogueManager.ShowDialogueSequenceBilingual(paperReader,
                    new[] { Fill(MyriadLines.Pair(i < 4 ? "S.short" : "S.paper"), count), MyriadLines.Pair("S.return") }, key + "_Keep", span.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!disposed) Debug.LogWarning("[Myriad] read " + key + " " + ex); }
            finally
            {
                UIInputManager.OnCancelEarly -= ClosePage;
                paperReader = null;
                reading = null;
                span.Dispose();
            }
        }

        // 序号 0..5 对应 N08..N13。由完整听完一段谈话的回调调用。
        internal void Overheard(int i)
        {
            if (disposed || (uint)i >= 6 || (readPages & 128 << i) != 0) return;
            if (MyriadRuntimeModule.Persistence?.Stage(heard: 1 << i) == true) readPages |= 128 << i;
        }

        private MyriadEcho sleeper, reflection;
        private MyriadHouse flickerRoom;
        private float restAt, flickerUntil, stareUntil;
        private bool tapping, noted, finaleDark, twistA, twistB, wasFacingMirror, asleepQuiet;
        private int dawnBeam;
        private ulong darkNeighbours;
        private static readonly int DoorWicksId = Shader.PropertyToID("_MyriadWicks");
        private static readonly int DoorSpillId = Shader.PropertyToID("_MyriadDawn");
        private HouseLight doorEmber;
        private MeshRenderer emberBoards, emberFrame;

        // FX-26 退光后才接管 z。保留日照和纸窗、天气、遮挡已有的其它分量。
        private void DoorSpill(MeshRenderer target, float power)
        {
            if (!target) return;
            target.GetPropertyBlock(motionBlock);
            var beam = motionBlock.GetVector(DoorSpillId);
            beam.z = power;
            motionBlock.SetVector(DoorSpillId, beam);
            target.SetPropertyBlock(motionBlock);
            motionBlock.Clear();
        }
        private Vector4 savedLamp;
        private float savedSouthWick;

        // 门槛左边那盏实铜灯。借原有的单灯红芯，只熄南面铜盘的黄火，床沿仍由 WarmWindow 照着。
        private const float EmberLife=9f;
        private float notedAt;
        private void DoorEmber(float age)
        {
            var home=LowHome;
            if (!home.Lamps || !Session || !home.Visual.gameObject.activeInHierarchy)
            {
                ClearDoorEmber();
                return;
            }
            var lamp=home.Lamps;
            lamp.GetPropertyBlock(motionBlock);
            var wicks=motionBlock.GetVector(DoorWicksId);
            if (!doorEmber.Anchor)
            {
                savedLamp=motionBlock.GetVector(CrossLantern);
                savedSouthWick=wicks.z;
                emberBoards=home.Interior;
                emberFrame=home.Windows;
                doorEmber.Anchor=lamp.transform;
                doorEmber.Point=new Vector3(-2.18f,.72f,-9.04f);
                doorEmber.Colour=new Color(1.13f,.036f,.013f);
            }
            float rest=Mathf.SmoothStep(0,1,age/.65f);
            float fade=Mathf.SmoothStep(0,1,(EmberLife-age)/.57f);
            float pulse=Reduced ? 0 : .026f*Mathf.Sin(age*6.18f)+.012f*Mathf.Sin(age*11.31f);
            wicks.z=0;
            motionBlock.SetVector(DoorWicksId,wicks);
            motionBlock.SetVector(CrossLantern,new Vector4(-2.54f,.38f,-9.337f,.64f+.28f*rest-pulse));
            lamp.SetPropertyBlock(motionBlock);
            motionBlock.Clear();
            float fire=(1.21f-.28f*rest+pulse)*fade;
            doorEmber.Render(home.Visual,Session,fire,4.36f);
            DoorSpill(emberBoards,fire);
            DoorSpill(emberFrame,fire);
        }

        private void ClearDoorEmber()
        {
            if (doorEmber.Anchor)
            {
                var lamp=LowHome.Lamps;
                if (lamp)
                {
                    lamp.GetPropertyBlock(motionBlock);
                    var wicks=motionBlock.GetVector(DoorWicksId);
                    wicks.z=savedSouthWick;
                    motionBlock.SetVector(DoorWicksId,wicks);
                    motionBlock.SetVector(CrossLantern,savedLamp);
                    lamp.SetPropertyBlock(motionBlock);
                    motionBlock.Clear();
                }
            }
            if (doorEmber.Host)
            {
                doorEmber.Host.SetActive(false);
                UnityEngine.Object.Destroy(doorEmber.Host);
            }
            DoorSpill(emberBoards,0);
            DoorSpill(emberFrame,0);
            emberBoards=emberFrame=null;
            doorEmber=default;
        }

        private void Sunset(bool dark)
        {
            if (dark)
            {
                int cell = Gallery.CellOf(MyriadGrid.LowDoor);
                darkNeighbours = 1UL << MyriadGrid.LowDoor;
                for (int side = 1; side <= 8; side <<= 1)
                    darkNeighbours |= 1UL << Gallery.RoomAt(MyriadGrid.Neighbor(cell, side));
            }
            for (int i = 0; i < MyriadGrid.Count; i++)
            {
                if ((darkNeighbours & (1UL << i)) == 0) continue;
                paper?.Dim(MyriadDeck.Gallery, i, dark || grannyDark.Contains(i) || NightDimmed(MyriadDeck.Gallery, i)
                    || flickerRoom != null && flickerRoom.Id == i);
            }
            if (!dark) darkNeighbours = 0;
        }

        private Quaternion stareRot;
        private Vector3 mirrorCorner, mirrorBearing;
        private bool staring;
        private readonly Quaternion[] history = new Quaternion[13];
        private readonly float[] turnsAt = new float[13];
        private int turn;
        private float nextTurn;

        private void RestoreWindow()
        {
            int id = flickerRoom.Id;
            paper?.Dim(flickerRoom.Deck, id, grannyDark.Contains(id) || NightDimmed(flickerRoom.Deck, id) ||
                (darkNeighbours & (1UL << id)) != 0);
        }

        internal void FlickerRoom(MyriadHouse room, float seconds)
        {
            if (disposed || room == null || room.Deck != MyriadDeck.Gallery || grannyDark.Contains(room.Id)) return;
            if (flickerRoom != null && flickerRoom != room) RestoreWindow();
            flickerRoom = room;
            flickerUntil = Time.time + seconds;
            paper?.Dim(room.Deck, room.Id, true);
        }

        private void KeeperImage(MyriadRoster.Post keeper)
        {
            if (keeper.Slot.Chief == MyriadChief.Drum) RememberKeeper(keeper);
        }

        private void RememberKeeper(MyriadRoster.Post keeper)
        {
            if (!Story.Blank || sleeper != null) return;
            try { sleeper = MyriadEcho.Capture(keeper.Actor, LowHome.Root, false); }
            catch (Exception ex) { Debug.LogWarning("[Myriad] keeper " + ex); }
        }

        private void RestAtLast(MyriadHouse room)
        {
            restAt = Time.time;
            tapping = asleepQuiet = false;
            noted = false;
            finaleDark = false;
            twistA = false;
            twistB = false;
            OpenDoorView();
            BeginDoorQuiet();
            MapPauseUntil(Mathf.Max(pausedUntil, restAt + MyriadEcho.Asleep + 15f));
            sounds.Finale(true);
            if (sleeper != null) sleeper.Rest(0);
            else Debug.LogWarning("[Myriad] Missing Drumkeeper image");
        }

        // 门前停步观看到那声轻鼓为止。只借用现有的停手计数，玩家仍能走动，也不改血量或无敌状态。
        private System.Collections.Generic.List<BossAIController> doorQuiet;
        private Vector3 doorStand;

        private void BeginDoorQuiet()
        {
            var who=CharacterMainControl.Main;
            if(!who || Enemies==null || Current!=MyriadDeck.Gallery)return;
            doorStand=who.transform.position-LowHome.Position;
            doorQuiet=new System.Collections.Generic.List<BossAIController>(16);
            PauseChiefs();
            foreach(var post in Enemies.Posts) HushPost(post);
        }

        private void HushPost(MyriadRoster.Post post)
        {
            if(doorQuiet==null || !ActivePost(post))return;
            var hold=new BossAIController(post.Actor,"Myriad");
            doorQuiet.Add(hold);
            hold.Pause();
        }

        private bool WatchingFinale(Vector3 player)
        {
            if(doorQuiet==null)return false;
            var who=CharacterMainControl.Main;
            // C 线是一边走进屋一边听，许他在屋里走动。A 线是停在门前看。话说完再收回安静。
            bool telling=takingOver || restAt>0 && (!noted || Time.time<notedAt+2f);
            if(who && who.Health && !who.Health.IsDead && (takingOver || !who.IsInAdsInput) &&
               Current==MyriadDeck.Gallery && !Traveling && !InCloset && !TokenBusy && telling &&
               (player-LowHome.Position-doorStand).sqrMagnitude<(takingOver?169f:1.44f))return true;
            EndDoorQuiet();
            return false;
        }

        private void EndDoorQuiet()
        {
            var held=doorQuiet;
            if(held==null)return;
            doorQuiet=null;
            foreach(var hold in held)
            {
                hold.Resume();
                hold.Cleanup();
            }
        }

        // 倒下的人不再说话，也不再挑选项。
        internal void HangUp()
        {
            var who = CharacterMainControl.Main;
            if (who && who.Health && !who.Health.IsDead) return;
            Cancel(reading);
            Cancel(staying);
            Cancel(pairMenu);
            Cancel(mercyLife);
            narration?.Clear();
        }

        private static void Cancel(CancellationTokenSource talk)
        {
            if (talk != null && !talk.IsCancellationRequested) talk.Cancel();
        }

        private void TickPages()
        {
            TickWords();
            TickBranches();
            if (flickerRoom != null && Time.time >= flickerUntil)
            {
                if (!grannyDark.Contains(flickerRoom.Id)) RestoreWindow();
                flickerRoom = null;
            }
            if (reading != null && (FloorMoving || Traveling || InCloset)) reading.Cancel();
            if (restAt > 0)
            {
                var time = Time.time - restAt;
                if (!noted && pausedUntil < Time.time + .5f) MapPauseUntil(Time.time + 1f);
                if (!tapping) sleeper?.Rest(time);
                if(doorLight)
                {
                    // 人没了，灯先灭一下，再从红里慢慢亮起来。亮度压在床和影子都看得清的地方。
                    float sun=Mathf.SmoothStep(0,1,time/3.7f), gone=time-MyriadEcho.Asleep-3f;
                    doorLight.intensity=gone>=0
                        ? 1.72f*Mathf.SmoothStep(0,1,(gone-.16f)/1.1f)
                        : 1.58f+sun*(3.56f-2.05f*Mathf.SmoothStep(0,1,(time-10f)/4f));
                    doorLight.transform.localPosition=Vector3.Lerp(new Vector3(-.9f,2.13f,-8f),
                        new Vector3(-4.12f,2.3f,-3.82f),Mathf.SmoothStep(0,1,time/6.15f));
                }
                if (time >= MyriadEcho.Asleep && !asleepQuiet)
                {
                    asleepQuiet = true;
                    sounds.StorySilence(true);
                    Debug.Log("[Myriad] A_ASLEEP elapsed=" + time);
                }
                if (time >= MyriadEcho.Asleep + 3f && !finaleDark)
                {
                    finaleDark = true;
                    if (dawnBeam != 0) { fx.Cancel(dawnBeam); dawnBeam = 0; }
                    Sunset(true);
                    sleeper?.Visible(false);
                    if (doorLight) doorLight.color = new Color(.92f, .106f, .048f);
                    // 先收了暖曲再放开声音，空床上只剩纸响。
                    sounds.Finale(false);
                    sounds.StorySilence(false);
                    sounds.Play("P14", LowHome.Root);
                    Debug.Log("[Myriad] A_EMPTY elapsed=" + time);
                }
                if (finaleDark)
                {
                    if (!noted && time<MyriadEcho.Asleep+3f+EmberLife) DoorEmber(time-MyriadEcho.Asleep-3f);
                    sleeper?.Visible(false);
                    ShakeScreen(time - MyriadEcho.Asleep - 3f);
                    if (time >= MyriadEcho.Asleep + 3.18f && !tapping)
                    {
                        tapping = true;
                        sounds.Play("D16", LowHome.Root);
                    }
                }
                if (time >= MyriadEcho.Asleep + 3.2f && !twistA)
                {
                    twistA = true;
                    Narrate("M1.sign_name");
                }
                if (time >= MyriadEcho.Asleep + 4.8f && !twistB)
                {
                    twistB = true;
                    Narrate("M1.sign_voice");
                }
                // 门里那句道谢念完，灯再亮回来。
                if (!noted && twistB && SaidBy(time - MyriadEcho.Asleep, 6.4f, 12f))
                {
                    noted = true;
                    notedAt = Time.time;
                    ClearDoorEmber();
                    Sunset(false);
                    RevealNote(1, "N14.title");
                    Debug.Log("[Myriad] A_NOTE elapsed=" + time);
                }
                if (time > 60f || noted && Current != MyriadDeck.Gallery)
                {
                    sounds.Finale(false);
                    restAt = 0f;
                    sleeper?.Visible(false);
                }
            }
            // 拿到任意一条线索即开始延迟；三张暗线纸齐全或通关后，转身背对镜子会被死盯后背。
            if (!Story.SecondChapter || ((readPages & 127) == 0 && Story.EndingMask == 0) || Time.time < nextTurn) return;
            nextTurn = Time.time + .025f;
            var room = ById[1, 30];
            var who = CharacterMainControl.Main;
            if (Current != MyriadDeck.Gallery || InCloset || !who || !who.characterModel ||
                (who.transform.position - room.Position).sqrMagnitude > 144)
            {
                if (reflection != null) reflection.Visible(false);
                turn = 0;
                wasFacingMirror = staring = false;
                return;
            }
            if (reflection == null) reflection = MyriadEcho.Capture(who, room.Root, true);
            if (reflection == null) return;
            // 原 40 Hz 的 12 个采样间隔。按时间插值，低帧率也只慢半拍。
            int latest = turn % history.Length;
            history[latest] = who.characterModel.transform.rotation;
            turnsAt[latest] = Time.time;
            ++turn;
            float at = Time.time - .30f;
            int lower = Mathf.Max(0, turn - history.Length);
            int index = turn - 1;
            while (index > lower && turnsAt[index % history.Length] > at) --index;
            int a = index % history.Length, b = (index + 1) % history.Length;
            var facing = turnsAt[a] >= at || a == latest ? history[a] :
                Quaternion.Slerp(history[a], history[b], Mathf.InverseLerp(turnsAt[a], turnsAt[b], at));
            Vector3 local = who.transform.position - room.Position;
            if (!MyriadEcho.TryMirror(local, out var corner))
            {
                wasFacingMirror = staring = false;
                reflection.Visible(false);
                return;
            }
            if (corner != mirrorCorner)
            {
                mirrorCorner = corner;
                wasFacingMirror = staring = false;
            }
            bool papers = ((readPages >> 4) & 7) == 7;
            if (papers || Story.EndingMask != 0)
            {
                Vector3 toCorner = corner - local;
                toCorner.y = 0f;
                if (toCorner.sqrMagnitude <= .16f) wasFacingMirror = false;
                else
                {
                    toCorner.Normalize();
                    var forward = who.characterModel.transform.forward;
                    float dot = Vector3.Dot(forward, toCorner);
                    if (dot > .3f)
                    {
                        wasFacingMirror = true;
                        mirrorBearing = toCorner;
                    }
                    // 既要背对眼前这面镜子，又要确实转过身。平移绕过镜脚或跨入另一面镜子都不算。
                    else if (wasFacingMirror && dot < -.25f && Vector3.Dot(forward, mirrorBearing) < -.25f)
                    {
                        wasFacingMirror = false;
                        if (Time.time > stareUntil + 4f)
                        {
                            staring = true;
                            stareUntil = Time.time + 1.15f;
                            if (papers) DropChalk(room, corner);
                            // 镜像沿镜面法线负缩放，先把视线反射回去，镜里的脸才朝着玩家。
                            stareRot = Quaternion.LookRotation(Vector3.Reflect(-toCorner, corner.normalized));
                            sounds.Play("P10", room.Position + corner);
                        }
                    }
                }
            }
            if (Time.time >= stareUntil) staring = false;
            reflection.Look(local, corner, staring ? stareRot : facing, staring);
        }

        private void DisposePages()
        {
            if (flickerRoom != null && !grannyDark.Contains(flickerRoom.Id)) RestoreWindow();
            flickerRoom = null;
            EndDoorQuiet();
            CloseDoorView();
            ClearDoorEmber();
            if (darkNeighbours != 0) Sunset(false);
            if (asleepQuiet || takingOver) sounds?.StorySilence(false);
            PlaqueHung -= RestAtLast;
            UIInputManager.OnCancelEarly -= ClosePage;
            reading?.Cancel();
            sleeper?.Dispose();
            reflection?.Dispose();
            sleeper = reflection = null;
        }
    }
}
