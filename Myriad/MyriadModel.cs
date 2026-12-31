using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 桌面楼壳承接实体碰撞。黑窗不进入 24 位存档，影子也不带角色脚本。
    internal sealed class MyriadModel : IDisposable
    {
        private readonly Material paint;
        private readonly Transform desk, bed, house;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Transform[] rooms = new Transform[48], silhouettes = new Transform[24];
        private readonly MeshFilter[] shadows = new MeshFilter[24];
        private readonly Mesh[] faces = new Mesh[6];
        private readonly int[] looks = new int[24];
        private readonly int lit;
        private readonly bool moving;
        private int hauntStage, stalled = -1;
        private float stallUntil, nextStall;
        private bool stallNoticed;
        private Transform charm;
        internal Transform Bed { get { return bed; } }
        private Transform linen, smallDrum;
        private float checkDrum, nextSelfDrum;
        private int sunrise;
        private float change, next, check;
        private bool closed;
        private CancellationTokenSource reading;
        private DuckovDialogueActor actor;
        private MyriadTalk inspect;

        private static Transform Furniture(Scene scene, string path)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Enviroment") continue;
                var part = root.transform.Find(path);
                if (part) return part;
            }
            throw new InvalidOperationException("Missing base prop " + path);
        }

        internal MyriadModel(Scene scene, Material palette, int lights)
        {
            paint = palette;
            lit = lights;
            moving = lights == 0xffffff;
            desk = Furniture(scene, "Pfb_Indoors_Table_03/SM_Indoors_Table_02_3");
            bed = Furniture(scene, "Prfb_Indoors_Bedroom_Bed_01");
            try
            {
                var surface = desk.GetComponent<MeshRenderer>().bounds;
                house = MyriadHouse.Child(desk, "MyriadModel");
                house.position = new Vector3(surface.center.x-.31f, surface.max.y+.003f, surface.center.z+.075f);
                house.rotation = Quaternion.Euler(0,176f,0);
                house.localScale = Vector3.one*.0495f;
                var shell = Piece(house, "Eaves", Own(MyriadJoinery.House()));
                MyriadFitting.Cover(shell,"HouseHull",false);
                var windows = new Mesh[3,2];
                for (int i = 0; i < 3; i++)
                    for (int k = 0; k < 2; k++) windows[i,k] = Own(MyriadJoinery.Bay(i,k!=0));
                faces[0] = Own(MyriadJoinery.Figure());
                for (int i = 0; i < 48; ++i)
                {
                    int x=i%8, z=i/8, pin=i/2;
                    bool canLight = ((x+z)&1)==0;
                    bool glow = canLight && (lit & 1<<pin) != 0;
                    var frame = Piece(house, "Window"+(i+1), windows[(x+z*2)%3,glow?1:0]);
                    rooms[i] = frame;
                    if (!canLight)
                    {
                        silhouettes[pin] = Piece(frame,"Shadow",faces[0]);
                        shadows[pin] = silhouettes[pin].GetComponent<MeshFilter>();
                    }
                }
                sunrise = Morning();
                Arrange(0);
                ShowDrum();
                InstallLook();
                if (moving) AddLinen();
                Debug.Log("[Myriad] MODEL_READY 48/24 lights=" + MyriadStoryData.Bits(lit) + " at=" + house.position);
            }
            catch { Dispose(); throw; }
        }

        private Mesh Own(Mesh mesh) { meshes.Add(mesh); return mesh; }

        internal void SetStory(MyriadStoryData data, int stage)
        {
            if (stage != hauntStage)
            {
                hauntStage = stage;
                stalled = -1;
                stallNoticed = false;
                nextStall = Time.unscaledTime + 1.2f;
                nextSelfDrum = Time.unscaledTime + 2.5f;
                if (stage >= 2 && !faces[1])
                    for (int j = 1; j < faces.Length; ++j) faces[j] = Own(MyriadJoinery.Watcher(j-3));
                for (int j = 0; j < shadows.Length; ++j) Face(j,0);
                next = 0;
            }
            // 在最后一行中央附近的黑窗中只撤去人影，窗格、灯位与移屋轨迹照旧。
            var missing = silhouettes[21].gameObject;
            if (missing.activeSelf == (data.Ending == 2)) missing.SetActive(data.Ending != 2);
            // 徽饰是黄先生谢幕时亲手给的，听完那两句才挂上来。
            if (data.AllHeard && !charm)
            {
                charm = Piece(house, "ThreeLacquerSeals", Own(MyriadJoinery.EndingCharm()));
                charm.localPosition = new Vector3(0,8.42f,0);
                charm.localRotation = Quaternion.Euler(-90,0,0);
                MyriadFitting.Cover(charm,"SealHull",false);
            }
            if (charm && charm.gameObject.activeSelf != data.AllHeard) charm.gameObject.SetActive(data.AllHeard);
        }

        internal void RefreshLanguage()
        {
            LocalizationHelper.InjectLocalization("BossRush_Myriad_MOD.name", MyriadLines.Text("MOD.name"));
            if (inspect) inspect.Rename("MOD.look",MyriadLines.Text("MOD.look"));
        }

        private Transform Piece(Transform owner,string name,Mesh mesh)
        {
            var part = MyriadHouse.Child(owner,name);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var surface = part.gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterial = paint;
            if (name == "Shadow") surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return part;
        }

        private void ShowDrum()
        {
            checkDrum = Time.unscaledTime + 2f;
            if (smallDrum || !NpcQuestRuntimeModule.Finished(590413)) return;
            var surface = desk.GetComponent<MeshRenderer>().bounds;
            // 鼓楼的三卷云、赤漆箍和铜钉缩成桌面摆件。基地不用载入整座鼓楼。
            var stand = new MyriadJoinery();
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 1.35f;
                stand.Rail(x,.177f,0,.49f,.354f,3.59f,MyriadJoinery.Walnut);
                stand.Rail(x,.375f,0,.34f,.13f,3.47f,MyriadJoinery.Brass,1);
                stand.Rail(x,.812f,.91f,.29f,1.29f,.31f,MyriadJoinery.Rose,26,-29);
                stand.Rail(x,.633f,-.97f,.29f,.77f,.31f,MyriadJoinery.Rose,26,36);
                stand.Rail(0,.215f,side*.89f,2.81f,.24f,.24f,MyriadJoinery.Rose,26);
                stand.Rail(x,.169f,-1.687f,.51f,.29f,.117f,MyriadJoinery.Brass,1);
            }
            smallDrum = Piece(house,"SmallDrum",Own(stand.Complete("Myriad_Desk_Stand")));
            smallDrum.position = new Vector3(surface.center.x+.26f,surface.max.y+.003f,surface.center.z+.071f);
            var skin = Piece(smallDrum,"Clouds",Own(MakeDrumShell("Myriad_Desk_Drum")));
            skin.localPosition = Vector3.up * 2.226f;
            skin.localRotation = Quaternion.Euler(-23.5f,0,0);
            MyriadFitting.Cover(smallDrum,"StandHull",false);
            MyriadFitting.Cover(skin,"DrumHull",false);
            Debug.Log("[Myriad] SMALL_DRUM_READY " + smallDrum.position);
        }

        // 与中央升斗的引路鼓共用同一套云纹、鼓皮和铜钉，网格归调用方释放。
        internal static Mesh MakeDrumShell(string meshName)
        {
            var shell = new MyriadJoinery();
            shell.Round(0,0,0,2.08f,1.5f,1.991f,MyriadJoinery.Rose,26);
            shell.Round(0,0,0,2.167f,2,.913f,0xB53F24,26);
            for (int s = -1; s <= 1; s += 2)
            {
                shell.Round(0,s*.911f,0,2.111f,2,.101f,MyriadJoinery.Brass,1);
                shell.Round(0,s*1.024f,0,2.037f,1.872f,.169f,MyriadJoinery.Walnut,3);
                shell.Round(0,s*1.066f,0,1.886f,.002f,.078f,0xF3CE89,8);
                shell.Round(0,s*.371f,0,2.19f,2.143f,.067f,MyriadJoinery.Brass,1);
            }
            shell.Round(0,1.111f,0,1.535f,1.463f,.01f,MyriadJoinery.Rose,26);
            shell.Round(0,1.112f,0,.305f,.002f,.01f,MyriadJoinery.Rose,26);
            for (int i = 0; i < 20; ++i)
            {
                float a = i*Mathf.PI/10;
                shell.Rail(1.946f*Mathf.Sin(a),1.127f,1.946f*Mathf.Cos(a),.105f,.068f,.105f,MyriadJoinery.Brass,1);
            }
            for (int i = 0; i < 3; ++i)
                shell.DrumCloud(i*2*Mathf.PI/3);
            return shell.Complete(meshName);
        }

        private void AddLinen()
        {
            BoxCollider mattress = null;
            float biggest = 0;
            foreach (var box in bed.GetComponentsInChildren<BoxCollider>())
            {
                var b = box.bounds;
                float area = b.size.x*b.size.z;
                if (area <= biggest || box.isTrigger) continue;
                mattress = box;
                biggest = area;
            }
            if (!mattress) throw new InvalidOperationException("Missing base mattress");
            var bounds = mattress.bounds;
            linen = Piece(bed, "TimberBedding", Own(MyriadJoinery.Linen()));
            linen.position = new Vector3(bounds.center.x,bounds.max.y+.016f,bounds.center.z);
            linen.rotation = Quaternion.Euler(0,-90,0);
            linen.localScale = new Vector3(bounds.size.z,1,bounds.size.x);
            Debug.Log("[Myriad] BED_READY " + bounds);
        }

        // 换日按官方游戏钟清晨六点。睡过清晨、切场、读档都从同一天的格位继续。
        private static int Morning()
        {
            int day = BestiaryLedger.CurrentDay();
            if (day < 0) return 0;
            return (day + (GameClock.Now.Hours < 6 ? 7 : 8)) % 8;
        }

        private void Arrange(float slip)
        {
            for (int i = 0; i < rooms.Length; ++i)
            {
                int row = i/8;
                float at = i%8;
                if (moving)
                {
                    float dir = (row&1)==0 ? 1 : -1;
                    float u = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.066f*row, .64f+.066f*row, slip));
                    float delta = slip > 0 ? u-1 : 0;
                    at = Mathf.Repeat(at+.5f+(sunrise+delta)*dir,8)-.5f;
                    float width = Mathf.Clamp01((4-Mathf.Abs(at-3.5f))*2);
                    rooms[i].localScale = new Vector3(Mathf.Max(.01f,width),1,1);
                }
                rooms[i].localPosition = new Vector3(at-3.5f,.98f+row,-1.512f);
            }
        }

        private void InstallLook()
        {
            LocalizationHelper.InjectLocalization("BossRush_Myriad_MOD.name", MyriadLines.Text("MOD.name"));
            inspect = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                desk,"InspectMyriad",desk.InverseTransformPoint(house.position + new Vector3(0,.14f,.21f)), item =>
                {
                    item.Bind("MOD.look",MyriadLines.Text("MOD.look"),Close,() => Inspect().Forget());
                    var sensor = item.GetComponent<SphereCollider>();
                    sensor.radius = 1.52f;
                    sensor.isTrigger = true;
                });
            if (!inspect) throw new InvalidOperationException("Missing model interaction");
        }

        private bool Close()
        {
            var who = CharacterMainControl.Main;
            return !closed && house && who && !SceneLoader.IsSceneLoading &&
                (house.position-who.transform.position).sqrMagnitude < 6.25f;
        }

        private void Cancel(UIInputEventData input)
        {
            if (input == null || input.Used || !actor || !DialogueManager.IsDialogueActiveFor(actor)) return;
            input.Use();
            reading?.Cancel();
        }

        private async UniTaskVoid Inspect()
        {
            if (!Close() || reading != null || Dialogues.DialogueUI.Active || DialogueManager.IsDialogueActive) return;
            var token = reading = new CancellationTokenSource();
            UIInputManager.OnCancelEarly += Cancel;
            try
            {
                const string key = "BossRush_Myriad_MOD";
                actor = DialogueActorFactory.Create(inspect.gameObject,key,key+".name",Vector3.up*.2f);
                if (!actor) return;
                var save = MyriadRuntimeModule.Persistence;
                var data = save?.Load();
                if (data != null && data.Ending == 2 && !data.MirrorSeen)
                {
                    int serial = DialogueManager.SequenceFailureSerial;
                    await DialogueManager.ShowDialogueSequenceBilingual(actor,
                        new[] { MyriadLines.Pair("M4B.base_mirror") }, key+"_Mirror", token.Token);
                    if (!Close() || !actor || token.IsCancellationRequested || serial != DialogueManager.SequenceFailureSerial) return;
                    // 少了一道影子，看到这儿就够了。点灯的清单下回再翻。
                    if (save == MyriadRuntimeModule.Persistence) save.MarkMirrorSeen();
                    return;
                }
                int n = MyriadStoryData.Bits(lit);
                var count = MyriadLines.Pair("MOD.count");
                string[] info = { string.Format(count[0],n), string.Format(count[1],n) };
                if (data != null && data.Ink != 0)
                {
                    var menu = new[] {
                        new[] { "看楼模的灯", "Check the windows" },
                        new[] { "翻《万间字帖》", "Read the Myriad Copybook" },
                        MyriadLines.Pair("UI.cancel")
                    };
                    int serial = DialogueManager.SequenceFailureSerial;
                    int choice = await MyriadChoiceFit.ShowPrompt(actor, info, menu, 0, key+"_Menu", token.Token);
                    if (!Close() || !actor || token.IsCancellationRequested || serial != DialogueManager.SequenceFailureSerial) return;
                    if (choice == 1) await MyriadInkBook.Browse(actor, Close, token.Token);
                    if (choice != 0) return;
                }
                var pages = new List<string[]> { info, MyriadLines.Pair(n<8 ? "MOD.eight" : n<16 ? "MOD.sixteen" : "MOD.all") };
                for (int j = 0; j < 24; j += 4)
                {
                    var lines = new string[2] { "", "" };
                    for (int i = j; i < j+4; ++i)
                    {
                        string mark = (lit & 1<<i) != 0 ? "◆ " : "◇ ";
                        var text = MyriadLines.Pair("W."+(i+1).ToString("D2"));
                        for (int lang = 0; lang < 2; ++lang)
                            lines[lang] += (i == j ? "" : "\n") + mark + text[lang];
                    }
                    pages.Add(lines);
                }
                await DialogueManager.ShowDialogueSequenceBilingual(actor, pages.ToArray(), key, token.Token);
                if (!Close() || !linen || token.IsCancellationRequested) return;
                var options = new[] { MyriadLines.Pair("MOD.bed"), MyriadLines.Pair("UI.cancel") };
                int pick = await MyriadChoiceFit.Show(actor, options, 0, key+"_Linen", token.Token);
                if (pick == 0 && Close() && linen && !token.IsCancellationRequested)
                {
                    linen.gameObject.SetActive(!linen.gameObject.activeSelf);
                    Duckov.UI.NotificationText.Push(MyriadLines.Text("MOD.lookonly"));
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!closed) Debug.LogWarning("[Myriad] model " + e); }
            finally
            {
                UIInputManager.OnCancelEarly -= Cancel;
                token.Dispose();
                reading = null;
            }
        }

        private void Face(int i,int look)
        {
            if (looks[i] == look) return;
            shadows[i].sharedMesh = faces[look];
            looks[i] = look;
        }

        internal void Tick()
        {
            if (closed || !house || Time.unscaledTime < next) return;
            var who = CharacterMainControl.Main;
            float d = who ? (who.transform.position-house.position).sqrMagnitude : 1024;
            bool close = d < 20;
            float now = Time.unscaledTime;
            if (close && !smallDrum && now >= checkDrum) ShowDrum();
            next = now + (close ? .032f : .45f);
            if (house.gameObject.activeSelf != (d < 196)) house.gameObject.SetActive(d < 196);
            if (reading != null && !Close()) reading.Cancel();
            if (moving && now > check)
            {
                check = now + .55f;
                int current = Morning();
                if (sunrise != current) { sunrise = current; change = now; }
            }
            if (change > 0)
            {
                float t = Mathf.Clamp01((now-change)/2.7f);
                Arrange(Mathf.Max(.0001f,t));
                if (t >= 1) change = 0;
            }
            if (!close) return;
            bool quiet = hauntStage == 0 || BossRushUI.IsGamePaused() || BossRushUI.IsOfficialHudHidden() ||
                Duckov.UI.View.ActiveView || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active;
            if (!quiet && hauntStage >= 2 && d < 9f && now >= nextSelfDrum &&
                MoonwatchNightLamps.Night((float)GameClock.TimeOfDay.TotalHours) > .5f)
            {
                nextSelfDrum = now + 24f;
                var source = smallDrum ? smallDrum : house;
                EnemyStrikeMark.Sound("Myriad/d16_relief_beat.wav", source.position, 2f);
            }
            bool freeze = hauntStage >= 2 && d < 8.5f;
            Vector3 viewer = freeze ? house.InverseTransformPoint(who.transform.position) : Vector3.zero;
            if (stalled >= 0 && (quiet || now >= stallUntil))
            {
                if (!quiet && !stallNoticed && d < 9f && now < stallUntil + .25f)
                {
                    stallNoticed = true;
                    Duckov.UI.NotificationText.Push(MyriadLines.Text("M1.stage1_b"));
                }
                stalled = -1;
            }
            if (!quiet && hauntStage == 1 && d < 9f && now >= nextStall)
            {
                stalled = (17 + sunrise*5) % silhouettes.Length;
                stallUntil = now + 1f;
                nextStall = now + 29f;
            }
            for (int i = 0; i < silhouettes.Length; ++i)
            {
                var figure = silhouettes[i];
                if (i == stalled || !figure.gameObject.activeSelf) continue;
                if (freeze)
                {
                    float angle = 2f*(viewer.x-figure.parent.localPosition.x)/Mathf.Max(7f,Mathf.Abs(viewer.z+1.512f));
                    // 视线在两档之间留一点余量，避免站定时因瞄准修正反复抖动。
                    int gaze = Mathf.Clamp(Mathf.RoundToInt(angle), -2, 2)+3;
                    if (looks[i] == 0 || Mathf.Abs(angle-(looks[i]-3)) > .59f) Face(i,gaze);
                    figure.localPosition = Vector3.zero;
                    figure.localScale = Vector3.one;
                    continue;
                }
                Face(i,0);
                float phase = now*(.48f+.103f*(i%7))+i*3.5f;
                float sway = Mathf.Sin(phase);
                figure.localPosition = new Vector3(.171f*sway,.009f*Mathf.Sin(phase*13),0);
                figure.localScale = new Vector3(Mathf.Clamp(6f*Mathf.Cos(phase),-1,1),1,1);
            }
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            reading?.Cancel();
            UIInputManager.OnCancelEarly -= Cancel;
            if (inspect)
            {
                DialogueActorFactory.Remove(inspect.gameObject);
                Object.Destroy(inspect.gameObject);
            }
            if (house) Object.Destroy(house.gameObject);
            if (linen) Object.Destroy(linen.gameObject);
            foreach (var mesh in meshes) if (mesh) Object.Destroy(mesh);
            meshes.Clear();
        }
    }
}
