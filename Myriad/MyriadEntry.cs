using System;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 纸门与关卡共用一份材质库。出发时先取得关卡的租约，再允许基地释放纸门。
    internal sealed class MyriadSurface : IDisposable
    {
        internal const string Path = "Assets/Myriad/myriad_surface";
        private static AssetBundle library;
        private static Material shared;
        private static int users;
        private bool active;
        internal MyriadSurface()
        {
            if (users == 0)
            {
                try
                {
                    library = ResourceBundleLoader.LoadFromFile(BossRushPacks.AssetPath(Path));
                    shared = library ? library.LoadAsset<Material>("Assets/Myriad/Surface.mat") : null;
                    if (!shared || !shared.shader || !shared.shader.isSupported || shared.shader.name != "BossRush/Myriad/Surface"
                        || shared.FindPass("GBuffer") < 0 || shared.FindPass("ShadowCaster") < 0)
                        throw new InvalidOperationException("Myriad deferred material");
                    var array = shared.GetTexture("_Grain") as Texture2DArray;
                    var table = shared.GetTexture("_Recipes");
                    if (!array || array.depth != 28 || array.width != 512 || !table || table.width != 3 || table.height != 28)
                        throw new InvalidOperationException("Myriad surface library");
                }
                catch { Unload(); throw; }
            }
            active = true;
            users++;
        }

        internal Material Palette { get { return active ? shared : null; } }

        // 着色器按线性值读顶点色，透明度那一格是材质配方号。直接写屏幕色会发白发粉。
        internal static Color32 Dye(byte r, byte g, byte b, byte recipe)
        {
            return ((Color)new Color32(r, g, b, recipe)).linear;
        }

        internal void Check(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            if (!active || !shared || renderers.Length == 0) throw new InvalidOperationException("Myriad missing geometry");
            foreach (var r in renderers)
                if (r.sharedMaterial != shared || !r.GetComponent<MeshFilter>() || !r.GetComponent<MeshFilter>().sharedMesh)
                    throw new InvalidOperationException("Myriad unbound material " + r.name);
        }

        private static void Unload()
        {
            if (library) library.Unload(true);
            shared = null;
            library = null;
        }

        public void Dispose()
        {
            if (!active) return;
            active = false;
            if (--users == 0) Unload();
        }
    }

    // 每次归来在月窗上添一枚朱印。印迹与墙缝都复用门的材质和纹理，不参与选门和碰撞。
    internal sealed class MyriadHomeMarks : IDisposable
    {
        private readonly Transform door;
        private readonly Material paper;
        private readonly bool firstNight;
        private Mesh stamps, line;
        private MeshRenderer ink, seam;
        private float checkAt;
        private bool noticed, haunted, crackRed;

        // 鸭掌轮廓，顺时针绕过三趾、两段脚蹼和掌根。坐标为毫米。
        internal static readonly Vector2[] Web = {
            new Vector2(-16,-56),new Vector2(-30,-34),new Vector2(-50,-9),new Vector2(-67,23),
            new Vector2(-68,35),new Vector2(-61,38),new Vector2(-44,30),new Vector2(-29,26),
            new Vector2(-20,31),new Vector2(-11,52),new Vector2(-6,69),new Vector2(0,74),
            new Vector2(7,70),new Vector2(13,51),new Vector2(21,30),new Vector2(29,25),
            new Vector2(44,29),new Vector2(63,38),new Vector2(69,32),new Vector2(67,20),
            new Vector2(51,-8),new Vector2(31,-32),new Vector2(17,-56),new Vector2(8,-62),
            new Vector2(-7,-62)
        };

        internal MyriadHomeMarks(Transform root, Material material, int count, bool arrived, bool haunted = false)
        {
            door = root;
            paper = material;
            firstNight = !arrived;
            this.haunted = haunted;
            try
            {
                if(count>0) Stamp(Math.Min(12,count));
                if(!arrived || haunted) Crack(haunted);
            }
            catch { Dispose();throw; }
        }

        internal void SetHaunted(bool value)
        {
            if (haunted == value) return;
            haunted = value;
            noticed = false;
            if (haunted && !seam) Crack(true);
            else if (line && crackRed != haunted) PaintCrack(haunted);
            if (!haunted && seam) seam.enabled = false;
        }

        private MeshRenderer Attach(Mesh mesh, Vector3[] vertices, Color32[] colors, int[] triangles)
        {
            mesh.vertices=vertices;
            mesh.colors32=colors;
            mesh.triangles=triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var part=new GameObject(mesh.name);
            part.transform.SetParent(door,false);
            part.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=part.AddComponent<MeshRenderer>();
            draw.sharedMaterial=paper;
            draw.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return draw;
        }

        private void Stamp(int count)
        {
            // 成品纸面 z=-.107，内铜圈半径 .553，中心压条到 |x|=.1055。
            // 每对沿门的两半向上走，起笔避开铜扣，末笔不跨门缝。
            int n=Web.Length;
            var points=new Vector3[count*(1+2*n)];
            var colors=new Color32[points.Length];
            var faces=new int[count*9*n];
            for(int i=0;i<count;i++)
            {
                int side=i%2==0?-1:1, step=i/2;
                float a=(39.4f+step*20.7f)*Mathf.Deg2Rad;
                var center=new Vector3(side*.4f*Mathf.Sin(a),1.716f-.4f*Mathf.Cos(a),-.1118f);
                var turn=Quaternion.AngleAxis(side*(step*5.8f-15f),Vector3.forward);
                int v=i*(1+2*n), f=i*9*n;
                points[v]=center;
                colors[v]=MyriadSurface.Dye(170,43,15,3);
                for(int j=0;j<n;j++)
                {
                    int p=v+1+j, q=v+1+(j+1)%n;
                    Vector3 offset=turn*(Vector3)Web[j]*.00094f;
                    points[p]=center+offset*.862f;
                    points[p+n]=center+offset;
                    colors[p]=MyriadSurface.Dye(112,23,12,3);
                    colors[p+n]=MyriadSurface.Dye(60,17,12,3);
                    faces[f++]=v;faces[f++]=p;faces[f++]=q;
                    faces[f++]=p;faces[f++]=p+n;faces[f++]=q+n;
                    faces[f++]=p;faces[f++]=q+n;faces[f++]=q;
                }
            }
            stamps=new Mesh {name="HomePrints"};
            ink=Attach(stamps,points,colors,faces);
        }

        private void PaintCrack(bool red)
        {
            crackRed = red;
            if (!line) return;
            var colors = new Color32[18];
            for (int i = 0; i < 6; i++)
            {
                int v = 3 * i;
                if (red)
                {
                    colors[v] = MyriadSurface.Dye(228, 46, 38, 27);
                    colors[v + 1] = MyriadSurface.Dye(255, 92, 74, 27);
                    colors[v + 2] = MyriadSurface.Dye(98, 12, 12, 27);
                }
                else
                {
                    colors[v] = MyriadSurface.Dye(254, 197, 102, 27);
                    colors[v + 1] = MyriadSurface.Dye(255, 243, 173, 27);
                    colors[v + 2] = MyriadSurface.Dye(112, 47, 9, 27);
                }
            }
            line.colors32 = colors;
        }

        private void Crack(bool red)
        {
            // 右柱边缘 x=1.2175，墙面 z=.054。收尖的薄缝嵌在两者之间，沿墙的外缘压暗。
            var points=new Vector3[18];
            var colors=new Color32[18];
            var faces=new int[60];
            float[] width={.002f,.023f,.031f,.018f,.025f,.002f};
            int f=0;
            for(int i=0;i<width.Length;i++)
            {
                int v=3*i;
                points[v]=new Vector3(1.215f,.534f+.419f*i,.042f);
                points[v+1]=points[v]+Vector3.right*(.55f*width[i]);
                points[v+2]=points[v]+Vector3.right*width[i];
                if(i==0)continue;
                for(int p=v;p<v+2;p++)
                {
                    faces[f++]=p-3;faces[f++]=p;faces[f++]=p+1;
                    faces[f++]=p-3;faces[f++]=p+1;faces[f++]=p-2;
                }
            }
            line=new Mesh {name="FirstNightSeam"};
            seam=Attach(line,points,colors,faces);
            PaintCrack(red);
            seam.enabled=false;
        }

        internal void Tick()
        {
            if(!seam || (!haunted && !firstNight) || Time.unscaledTime<checkAt)return;
            checkAt=Time.unscaledTime+.18f;
            var player=CharacterMainControl.Main;
            if(!player){seam.enabled=false;return;}
            Observe(MoonwatchNightLamps.Night((float)GameClock.TimeOfDay.TotalHours)>.5f,
                door.InverseTransformPoint(player.transform.position));
        }

        internal void Observe(bool night,Vector3 local)
        {
            if(!seam)return;
            float distSq = local.x*local.x+local.z*local.z;
            if(!night && !haunted) noticed=false;
            else if(distSq<=9f) noticed=true;
            else if(haunted && distSq>=49f) noticed=false;
            bool on=(night && firstNight || haunted) && !noticed;
            if(seam.enabled!=on)seam.enabled=on;
        }

        public void Dispose()
        {
            if(ink){ink.enabled=false;Object.Destroy(ink.gameObject);}
            if(seam){seam.enabled=false;Object.Destroy(seam.gameObject);}
            if(stamps)Object.Destroy(stamps);
            if(line)Object.Destroy(line);
            ink=seam=null;
            stamps=line=null;
        }
    }

    internal sealed class MyriadEntry : IDisposable
    {
        private static readonly Color WarmSpill = new Color(1f, .615f, .296f);
        private static readonly Color WarmBounce = new Color(1f, .673f, .384f);
        private static readonly Color RedSpill = new Color(.95f, .14f, .14f);
        private static readonly Color RedBounce = new Color(.78f, .11f, .12f);
        private AssetBundle bundle;
        private MyriadSurface surface;
        private GameObject door;
        private Light spillLight, bounceLight;
        private MyriadSounds.Listener listener;
        private MyriadModel model;
        private MyriadInkBook copybook;
        private MyriadHomeMarks marks;
        private MyriadEcho doppelganger;
        private Vector3 doppelPos;
        private float nextDoppel, doppelShownAt, doppelSeenAt, nextHauntCheck, huangRetry, beckonAt;
        private int doppelLine, huangTicket;
        private bool closed, beckoned, huangLoading, huangTalking, lastBanished, cachedHaunted, lightDirty = true, lastChinese, doppelSeen;
        private CharacterMainControl huang;
        private DuckovDialogueActor huangActor;
        private MyriadTalk huangTalk, huangToggle;
        private MyriadTalk stopSeam, rebranch;
        private MyriadDoorInteractable entryPoint;
        private int cachedStage, ending;
        private bool quiet, stageHint, canToggle, canRebranch;
        private Transform lantern, fan;
        private Mesh lanternMesh, fanMesh;
        private float nextFan, fold = 1f;
        private readonly CancellationTokenSource huangLife = new CancellationTokenSource();
        private CancellationTokenSource huangChat;

        internal bool Alive { get { return door; } }

        internal void TickModel()
        {
            if (closed || !door) return;
            float now = Time.unscaledTime;
            if (now >= nextHauntCheck)
            {
                nextHauntCheck = now + .35f;
                RefreshHaunt(now);
            }
            if (closed || !door) return;
            bool haunted = cachedHaunted;
            if (spillLight && bounceLight)
            {
                if (haunted)
                {
                    float pulse = quiet ? .45f : .5f + .5f * Mathf.Sin(now * (cachedStage == 1 ? 1.45f : 2.4f));
                    bool mild = cachedStage == 1;
                    float red = mild ? .37f + .16f * pulse : .45f + .45f * pulse;
                    spillLight.color = Color.Lerp(WarmSpill, RedSpill, red);
                    spillLight.intensity = mild ? 1.03f + .15f * pulse : 1.15f + .45f * pulse;
                    bounceLight.color = Color.Lerp(WarmBounce, RedBounce, red);
                    bounceLight.intensity = mild ? .72f + .12f * pulse : .85f + .35f * pulse;
                    lightDirty = true;
                }
                else if (lightDirty)
                {
                    spillLight.color = WarmSpill;
                    spillLight.intensity = 1.25f;
                    bounceLight.color = WarmBounce;
                    bounceLight.intensity = .94f;
                    lightDirty = false;
                }
            }
            if (cachedStage >= 2 && !quiet) TickDoppel(now);
            else if (doppelganger != null) ClearDoppel();
            if (fan && huang && now >= nextFan) FanHuang(now);
            model?.Tick();
            marks?.Tick();
        }

        private void RefreshHaunt(float now)
        {
            var data = MyriadRuntimeModule.Persistence?.Load();
            if (!closed && door && data != null) SetHomeStory(data, now);
        }

        private void SetHomeStory(MyriadStoryData data, float now)
        {
            ending = data.Ending;
            quiet = data.ReducedMotion;
            int stage = MyriadNews.HauntStage(data);
            if (stage != cachedStage)
            {
                cachedStage = stage;
                cachedHaunted = stage != 0;
                lightDirty = true;
                stageHint = false;
                if (stage >= 2) nextDoppel = now + 3f;
                else ClearDoppel();
                marks?.SetHaunted(cachedHaunted);
            }
            model?.SetStory(data, stage);
            copybook?.Refresh(data);
            bool lang = L10n.IsChinese;
            bool langChanged = lastChinese != lang;
            if (langChanged)
            {
                lastChinese = lang;
                MyriadRaidScene.InjectLocalization();
                entryPoint?.RefreshLanguage();
                model?.RefreshLanguage();
                if (stopSeam) stopSeam.Rename("M1.seam_action", MyriadLines.Text("M1.seam_action"));
                if (rebranch) rebranch.Rename("M4.rebranch_act", MyriadLines.Text("M4.rebranch_act"));
            }
            bool early = stage == 1 || stage == 2;
            if (early && !stopSeam) InstallSeam();
            if (stopSeam && stopSeam.gameObject.activeSelf != early) stopSeam.gameObject.SetActive(early);
            if (early && !stageHint && now >= beckonAt && NearPaperDoor(8f))
            {
                NotificationText.Push(MyriadLines.Text(stage == 1 ? "M1.stage1_a" : "M1.stage2_a"));
                stageHint = true;
            }
            // 红灯笼是东家的。重讨门牌或换了别的结局，就摘下来。
            if (ending == 4 && !lantern) HangLantern();
            if (lantern && lantern.gameObject.activeSelf != (ending == 4)) lantern.gameObject.SetActive(ending == 4);
            bool late = ending == 1 && data.PostRestVisits >= 2;
            canToggle = late && data.AskedSurprise;
            canRebranch = canToggle || ending == 2 || ending == 4;
            if (huangTalk) huangTalk.RefreshOptions();
            // 三结局集齐时若本轮是 A，仍须等到阶段 3 才在基地谢幕，惊喜摊牌另谈。
            bool crowned = data.EndingMask == 7 && !data.AllHeard;
            if (!data.HuangAtBase)
            {
                if (!huangTalking && (huang || huangLoading)) RetireHuang();
                return;
            }
            if ((crowned || late && !data.AskedSurprise) && huang && !beckoned && now >= beckonAt && NearPaperDoor(13f))
            {
                beckoned = true;
                NotificationText.Push(MyriadLines.Text("M1.beckon"));
            }
            if (!huang && !huangLoading && now >= huangRetry)
                SpawnHuang(++huangTicket).Forget();
            if (huang && langChanged)
            {
                string name = MyriadLines.Text("R07.name");
                NameHuang();
                NPCNameTagHelper.UpdateOriginalHealthBarDisplayName(huang.transform, name);
                huangTalk?.Rename("HUANG.base", name);
                huangToggle?.Rename(data.Banished ? "SURPRISE.on" : "SURPRISE.off", BaseSurpriseLabel(data.Banished));
            }
            if (huangToggle && lastBanished != data.Banished)
            {
                lastBanished = data.Banished;
                huangToggle.Rename(data.Banished ? "SURPRISE.on" : "SURPRISE.off", BaseSurpriseLabel(data.Banished));
            }
        }

        private bool NearPaperDoor(float radius)
        {
            var who = CharacterMainControl.Main;
            return !closed && door && who && !SceneLoader.IsSceneLoading && !View.ActiveView &&
                !DialogueManager.IsDialogueActive && !Dialogues.DialogueUI.Active &&
                !BossRushUI.IsGamePaused() && !BossRushUI.IsOfficialHudHidden() &&
                (who.transform.position-door.transform.position).sqrMagnitude <= radius*radius;
        }

        private void InstallSeam()
        {
            stopSeam = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                door.transform,"PressSeam",new Vector3(1.21f,.83f,-.32f), item =>
                {
                    item.Bind("M1.seam_action", MyriadLines.Text("M1.seam_action"),
                        () => !closed && cachedStage >= 1 && cachedStage <= 2 && !SceneLoader.IsSceneLoading, PressSeam);
                    var sensor = item.GetComponent<SphereCollider>();
                    sensor.radius = 1.22f;
                    sensor.isTrigger = true;
                });
        }

        private void PressSeam()
        {
            if (closed || !door || cachedStage < 1 || cachedStage > 2 || SceneLoader.IsSceneLoading) return;
            var save = MyriadRuntimeModule.Persistence;
            if (save == null || !save.Writable || !save.SetSurprise(true, false)) return;
            RefreshHaunt(Time.unscaledTime);
            if (closed || !door) return;
            EnemyStrikeMark.Sound("Myriad/d14_silence_bell.wav", door.transform.position, 1.3f);
            NotificationText.Push(MyriadLines.Text("M1.seam_done"));
        }

        private void HangLantern()
        {
            lanternMesh = MyriadJoinery.LandlordLantern();
            lantern = MyriadHouse.Child(door.transform,"LandlordLantern");
            lantern.localPosition = new Vector3(0,2.68f,-.803f);
            lantern.gameObject.AddComponent<MeshFilter>().sharedMesh = lanternMesh;
            lantern.gameObject.AddComponent<MeshRenderer>().sharedMaterial = surface.Palette;
            var hull = MyriadHouse.Child(lantern,"LanternHull",6);
            var shade = hull.gameObject.AddComponent<CapsuleCollider>();
            shade.radius = .239f;
            shade.height = .5f;
            MyriadFitting.Box(hull,new Vector3(0,.395f,.212f),new Vector3(.073f,.074f,.49f));
        }

        private void FanHuang(float now)
        {
            var who = CharacterMainControl.Main;
            if (!who || (huang.transform.position - who.transform.position).sqrMagnitude > 16f*16f)
            {
                nextFan = now + .28f;
                return;
            }
            // 扇钉钉在实际掌骨插槽上，扇面相对身体轻摇。收扇后只保留扇骨的宽度。
            float swing = quiet ? 0 : Mathf.Sin(now*4.9f);
            fold = Mathf.MoveTowards(fold, lastBanished && ending == 1 ? .085f : 1f, Time.unscaledDeltaTime*3.5f);
            fan.localScale = new Vector3(fold,1f,1f);
            fan.rotation = huang.transform.rotation * Quaternion.Euler(19f + 19f*swing*fold, -21f, -33f + 7f*swing*fold);
        }

        private static Vector3 SnapBaseGround(Vector3 wish)
        {
            Vector3 at = wish;
            if (AstarPath.active != null && !AstarPath.active.isScanning)
            {
                Pathfinding.NNInfo near = AstarPath.active.GetNearest(wish, Pathfinding.NNConstraint.Walkable);
                if (near.node != null && (new Vector2(near.position.x - wish.x, near.position.z - wish.z)).sqrMagnitude <= .85f * .85f)
                    at = near.position;
            }
            var layers = Duckov.Utilities.GameplayDataSettings.Layers;
            int groundMask = layers != null ? layers.groundLayerMask.value : Physics.DefaultRaycastLayers;
            if (groundMask == 0) groundMask = Physics.DefaultRaycastLayers;
            RaycastHit hit;
            if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out hit, 2.2f, groundMask, QueryTriggerInteraction.Ignore))
                at.y = hit.point.y;
            return at;
        }

        private bool DoppelSpotClear(Vector3 candidate, Vector3 playerPos, out Vector3 grounded)
        {
            grounded = candidate;
            float dSq = (new Vector3(candidate.x - playerPos.x, 0f, candidate.z - playerPos.z)).sqrMagnitude;
            if (dSq < 5.5f * 5.5f || dSq > 22f * 22f) return false;
            if (huang && (new Vector3(candidate.x - huang.transform.position.x, 0f, candidate.z - huang.transform.position.z)).sqrMagnitude < 1.8f * 1.8f)
                return false;
            if (AstarPath.active != null && !AstarPath.active.isScanning)
            {
                Pathfinding.NNInfo near = AstarPath.active.GetNearest(candidate, Pathfinding.NNConstraint.Walkable);
                if (near.node == null || (new Vector2(near.position.x - candidate.x, near.position.z - candidate.z)).sqrMagnitude > .9f * .9f)
                    return false;
                grounded = near.position;
            }
            var layers = Duckov.Utilities.GameplayDataSettings.Layers;
            int groundMask = layers != null ? layers.groundLayerMask.value : Physics.DefaultRaycastLayers;
            if (groundMask == 0) groundMask = Physics.DefaultRaycastLayers;
            int wallMask = layers != null ? (layers.wallLayerMask.value | layers.halfObsticleLayer.value) : Physics.DefaultRaycastLayers;
            RaycastHit hit;
            if (!Physics.Raycast(grounded + Vector3.up * 1.2f, Vector3.down, out hit, 2.2f, groundMask, QueryTriggerInteraction.Ignore))
                return false;
            grounded = hit.point;
            if (Mathf.Abs(grounded.y - candidate.y) > .8f || Mathf.Abs(grounded.y - playerPos.y) > 2.4f) return false;
            return wallMask == 0 || !Physics.CheckCapsule(grounded + Vector3.up * .55f, grounded + Vector3.up * 1.65f, .32f,
                wallMask, QueryTriggerInteraction.Ignore);
        }

        private bool TryFindDoppelSpot(Vector3 playerPos, out Vector3 spot)
        {
            spot = Vector3.zero;
            if (model != null && model.Bed)
            {
                bool hasBounds = false;
                Bounds bounds = default(Bounds);
                var mesh = model.Bed.GetComponentInChildren<MeshRenderer>();
                if (mesh) { bounds = mesh.bounds; hasBounds = true; }
                else
                {
                    var box = model.Bed.GetComponentInChildren<BoxCollider>();
                    if (box) { bounds = box.bounds; hasBounds = true; }
                }
                if (hasBounds)
                {
                    Vector3 c = bounds.center;
                    float floorY = bounds.min.y;
                    Vector3[] bedPoints = {
                        new Vector3(c.x, floorY, bounds.min.z - .85f),
                        new Vector3(c.x, floorY, bounds.max.z + .85f),
                        new Vector3(bounds.min.x - .85f, floorY, c.z),
                        new Vector3(bounds.max.x + .85f, floorY, c.z)
                    };
                    for (int i = 0; i < bedPoints.Length; ++i)
                        if (DoppelSpotClear(bedPoints[i], playerPos, out spot)) return true;
                }
            }
            Vector3[] doorPoints = {
                door.transform.TransformPoint(new Vector3(-0.35f, 0f, -2.35f)),
                door.transform.TransformPoint(new Vector3(0.55f, 0f, -2.55f))
            };
            for (int i = 0; i < doorPoints.Length; ++i)
                if (DoppelSpotClear(doorPoints[i], playerPos, out spot)) return true;
            return false;
        }

        private void TickDoppel(float now)
        {
            if (doppelganger == null && now < nextDoppel) return;
            var who = CharacterMainControl.Main;
            if (!who || !who.Health || who.Health.IsDead || SceneLoader.IsSceneLoading ||
                View.ActiveView || BossRushUI.IsGamePaused() || BossRushUI.IsOfficialHudHidden() ||
                (who.CurrentAction != null && who.CurrentAction.Running) || who.IsInAdsInput ||
                DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active)
            {
                ClearDoppel();
                nextDoppel = now + 3f;
                return;
            }
            if (doppelganger != null)
            {
                if (!doppelSeen)
                {
                    var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
                    if (cam)
                    {
                        Vector3 vp = cam.WorldToViewportPoint(doppelPos + Vector3.up * 1.1f);
                        if (vp.z > .5f && vp.x >= .06f && vp.x <= .94f && vp.y >= .06f && vp.y <= .94f)
                        {
                            doppelSeen = true;
                            doppelSeenAt = now;
                        }
                    }
                }
                float dSq = (who.transform.position - doppelPos).sqrMagnitude;
                if (dSq < 4.2f * 4.2f || (doppelSeen && now - doppelSeenAt >= .75f))
                {
                    EnemyStrikeMark.Sound("Myriad/p10_joint.wav", doppelPos, 1f);
                    EnemyStrikeMark.Sound("Myriad/p14_paper_shake.wav", doppelPos, 1f);
                    ClearDoppel();
                    nextDoppel = now + 45f;
                    int idx = doppelLine++ % 3;
                    if (idx == 0) NotificationText.Push(MyriadLines.Text("M1.echo_a"));
                    else if (idx == 1) NotificationText.Push(MyriadLines.Text("M1.echo_b"));
                    else NotificationText.Push(MyriadLines.Text("M1.echo_c"));
                    return;
                }
                if (now - doppelShownAt > 14f)
                {
                    ClearDoppel();
                    nextDoppel = now + 18f;
                }
                return;
            }
            if (!who.characterModel) return;
            Vector3 p = who.transform.position;
            try
            {
                Vector3 spot;
                if (!TryFindDoppelSpot(p, out spot)) { nextDoppel = now + 2f; return; }
                doppelganger = MyriadEcho.Capture(who, door.transform, false);
                if (doppelganger == null) { nextDoppel = now + 15f; return; }
                Vector3 away = spot - p;
                away.y = 0f;
                Quaternion rot = away.sqrMagnitude > .01f ? Quaternion.LookRotation(away.normalized) : Quaternion.identity;
                doppelganger.Place(spot, rot);
                doppelPos = spot;
                doppelShownAt = now;
                doppelSeen = false;
                doppelSeenAt = 0f;
            }
            catch (Exception e)
            {
                ClearDoppel();
                nextDoppel = now + 30f;
                Debug.LogWarning("[Myriad] doppel skipped " + e.Message);
            }
        }

        private void ClearDoppel()
        {
            doppelganger?.Dispose();
            doppelganger = null;
            doppelSeen = false;
            doppelSeenAt = 0f;
        }

        private static void NameHuang()
        {
            var name = MyriadLines.Pair("R07.name");
            DialogueActorFactory.RefreshBilingualName("myriad_huang_base", name[0], name[1]);
        }

        private static string BaseSurpriseLabel(bool banished)
        {
            return MyriadLines.Text(banished ? "M1.toggle_on" : "M1.toggle_off");
        }

        private async UniTaskVoid SpawnHuang(int ticket)
        {
            huangLoading = true;
            CharacterMainControl made = null;
            try
            {
                Vector3 at = SnapBaseGround(door.transform.TransformPoint(new Vector3(1.55f, 0f, -0.95f)));
                made = await DuckNpcSpawner.SpawnAsync("myriad_huang", at, Vector3.back, body =>
                {
                    if (closed || ticket != huangTicket || !door) return false;
                    if (body.movementControl)
                    {
                        body.movementControl.MovementEnabled = false;
                        body.movementControl.enabled = false;
                    }
                    var movement = body.GetComponent<ECM2.CharacterMovement>();
                    if (movement) movement.enabled = false;
                    var rigid = body.GetComponent<Rigidbody>();
                    if (rigid)
                    {
                        rigid.useGravity = false;
                        rigid.isKinematic = true;
                        rigid.interpolation = RigidbodyInterpolation.None;
                    }
                    body.SetPosition(at);
                    return true;
                });
                if (closed || ticket != huangTicket || !made)
                {
                    if (made) DuckNpcSpawner.Despawn(made);
                    else if (ticket == huangTicket) huangRetry = Time.unscaledTime + 20f;
                    made = null;
                    return;
                }
                var called = MyriadLines.Pair("R07.name");
                var actor = DialogueActorFactory.CreateBilingual(made.gameObject, "myriad_huang_base", called[0], called[1], Vector3.up * 1.52f);
                if (!actor) throw new InvalidOperationException("huang actor");
                NPCNameTagHelper.RegisterOriginalHealthBarName(made.transform, MyriadLines.Text("R07.name"), 2.2f, "[Myriad]");
                var talk = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadTalk>(
                    made.transform, "MyriadHuangBase", Vector3.up * .82f, marker =>
                    {
                        marker.Bind("HUANG.base", MyriadLines.Text("R07.name"), HuangClose, () => TalkHuang(false).Forget());
                        var hit = marker.GetComponent<SphereCollider>();
                        if (hit) { hit.radius = 1.6f; hit.isTrigger = true; }
                        NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(marker, "[Myriad]");
                    });
                if (!talk) throw new InvalidOperationException("huang talk");
                MyriadTalk toggle = null;
                bool banished = false;
                var group = NPCInteractionGroupHelper.GetOrCreateGroupList(talk, "[Myriad]");
                if (group != null)
                {
                    var d = MyriadRuntimeModule.Persistence?.Load();
                    banished = d != null && d.Banished;
                    toggle = NPCInteractionGroupHelper.AddSubInteractable<MyriadTalk>(
                        talk.transform, "BaseSurpriseToggle", group, opt => opt.Bind(
                            banished ? "SURPRISE.on" : "SURPRISE.off",
                            BaseSurpriseLabel(banished),
                            () => canToggle && HuangClose(),
                            () => TalkHuang(true).Forget()));
                    // 听鼓那件事贴着纸门就能做完，人就站在门边，也该当面交给他。
                    NpcQuestRuntimeModule.RegisterGiverHost(NpcQuestCatalog.FirstMyriadChain + 6, talk, group);
                    rebranch = NPCInteractionGroupHelper.AddSubInteractable<MyriadTalk>(
                        talk.transform, "BaseRebranch", group, opt => opt.Bind(
                            "M4.rebranch_act", MyriadLines.Text("M4.rebranch_act"),
                            () => canRebranch && HuangClose(), Rebranch));
                }
                if (!toggle || !rebranch) throw new InvalidOperationException("huang options");
                toggle.ShowWhen(() => canToggle);
                rebranch.ShowWhen(() => canRebranch);
                talk.BindOptions(group);
                var hand = made.characterModel ? made.characterModel.RightHandSocket : null;
                if (hand)
                {
                    if (!fanMesh) fanMesh = MyriadJoinery.HuangFan();
                    fan = MyriadHouse.Child(hand,"HuangFan");
                    fan.gameObject.AddComponent<MeshFilter>().sharedMesh = fanMesh;
                    fan.gameObject.AddComponent<MeshRenderer>().sharedMaterial = surface.Palette;
                }
                huang = made;
                huangActor = actor;
                huangTalk = talk;
                huangToggle = toggle;
                lastChinese = L10n.IsChinese;
                lastBanished = banished;
                made = null;
            }
            catch (Exception e)
            {
                if (made)
                {
                    NPCNameTagHelper.UnregisterOriginalHealthBarName(made.transform);
                    DialogueActorFactory.Remove(made.gameObject);
                    DuckNpcSpawner.Despawn(made);
                    made = null;
                }
                if (!closed && ticket == huangTicket)
                {
                    huangRetry = Time.unscaledTime + 20f;
                    Debug.LogWarning("[Myriad] huang base " + e.Message);
                }
            }
            finally { if (ticket == huangTicket) huangLoading = false; }
        }

        private bool HuangClose()
        {
            var who = CharacterMainControl.Main;
            return !closed && !huangTalking && huang && huangActor && who && !SceneLoader.IsSceneLoading &&
                (huang.transform.position - who.transform.position).sqrMagnitude <= 7.5f;
        }

        private void CancelHuang(UIInputEventData input)
        {
            if (input == null || input.Used || !huangActor || !DialogueManager.IsDialogueActiveFor(huangActor)) return;
            input.Use();
            huangChat?.Cancel();
        }

        private bool ApplySurprise(bool banish)
        {
            var save = MyriadRuntimeModule.Persistence;
            if (save == null || !save.Writable) return false;
            if (!save.SetSurprise(banish, true)) return false;
            if (banish)
            {
                ClearDoppel();
                EnemyStrikeMark.Sound("Myriad/d14_silence_bell.wav", huang ? huang.transform.position : door.transform.position, 2f);
            }
            else
            {
                nextDoppel = Time.unscaledTime + 4f;
                EnemyStrikeMark.Sound("Myriad/p14_paper_shake.wav", huang ? huang.transform.position : door.transform.position, 1.2f);
            }
            RefreshHaunt(Time.unscaledTime);
            return true;
        }

        private void Rebranch()
        {
            if (canRebranch) TalkHuang(false, true).Forget();
        }

        private async UniTaskVoid TalkHuang(bool toggleOnly, bool reselect = false)
        {
            if (!HuangClose() || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active) return;
            var save = MyriadRuntimeModule.Persistence;
            var data = save?.Load();
            if (data == null || closed) return;
            bool crowned = data.EndingMask == 7 && !data.AllHeard;
            if (!data.HuangAtBase) return;
            huangTalking = true;
            NameHuang();
            int serial = DialogueManager.SequenceFailureSerial;
            var span = CancellationTokenSource.CreateLinkedTokenSource(huangLife.Token);
            huangChat = span;
            UIInputManager.OnCancelEarly += CancelHuang;
            try
            {
                const string key = "BossRush_Myriad_HuangBase";
                if (reselect)
                {
                    if (!canRebranch || !save.Writable) return;
                    int slot = Saves.SavesSystem.CurrentSlot;
                    var question = MyriadLines.Pair("M4.rebranch_ask");
                    await DialogueManager.ShowDialogueSequenceBilingual(huangActor,
                        new[] { question }, key + "_Explain", span.Token);
                    if (span.IsCancellationRequested || closed || !huangActor || serial != DialogueManager.SequenceFailureSerial) return;
                    int next = await MyriadChoiceFit.ShowPrompt(huangActor, question,
                        new[] { MyriadLines.Pair("M4.rebranch_yes"), MyriadLines.Pair("UI.cancel") }, 0, key + "_Take", span.Token);
                    if (next != 0 || span.IsCancellationRequested || closed || !huangActor || serial != DialogueManager.SequenceFailureSerial ||
                        slot != Saves.SavesSystem.CurrentSlot || save != MyriadRuntimeModule.Persistence || !canRebranch ||
                        !save.Writable || save.Load().Ending != data.Ending || !save.Rebranch()) return;
                    canRebranch = canToggle = false;
                    if (huangTalk) huangTalk.RefreshOptions();
                    await DialogueManager.ShowDialogueSequenceBilingual(huangActor,
                        new[] { MyriadLines.Pair("M4.rebranch_done") }, key + "_Again", span.Token);
                    // 话说完，纸门响一声，人就不见了。
                    if (!closed && huang)
                        EnemyStrikeMark.Sound("Myriad/p14_paper_shake.wav", huang.transform.position, 1.2f);
                    nextHauntCheck = Time.unscaledTime + .1f;
                    return;
                }
                if (!toggleOnly && crowned)
                {
                    var finale = new[] { MyriadLines.Pair("M4.all_end_1"), MyriadLines.Pair("M4.all_end_2") };
                    await DialogueManager.ShowDialogueSequenceBilingual(huangActor, finale, key + "_All", span.Token);
                    // 谢幕就是谢幕。惊喜那件事另起一回再说。
                    if (!span.IsCancellationRequested && !closed && huangActor && serial == DialogueManager.SequenceFailureSerial &&
                        save.MarkAllHeard()) nextHauntCheck = Time.unscaledTime + .1f;
                    return;
                }
                if (data.Ending != 1)
                {
                    if (!toggleOnly)
                        await DialogueManager.ShowDialogueSequenceBilingual(huangActor,
                            new[] { MyriadLines.Pair(data.Ending == 4 ? "M4C.huang_base" : "M4B.huang_base") }, key + "_After", span.Token);
                    return;
                }
                if (toggleOnly)
                {
                    if (!canToggle || !data.AskedSurprise) return;
                    bool banish = !data.Banished;
                    if (!ApplySurprise(banish)) return;
                    string[] line = MyriadLines.Pair(banish ? "M1.huang_off" : "M1.huang_on");
                    await DialogueManager.ShowDialogueSequenceBilingual(huangActor, new[] { line }, key + "_Toggle", span.Token);
                    return;
                }
                if (!data.AskedSurprise)
                {
                    bool wasOff = data.Banished;
                    var intro = wasOff
                        ? new[] { MyriadLines.Pair("M1.huang_was_off") }
                        : new[] { MyriadLines.Pair("M1.huang_late_1"), MyriadLines.Pair("M1.huang_late_2"),
                            MyriadLines.Pair("M1.huang_late_3") };
                    await DialogueManager.ShowDialogueSequenceBilingual(huangActor, intro, key + "_Intro", span.Token);
                    if (span.IsCancellationRequested || closed || !huangActor || serial != DialogueManager.SequenceFailureSerial) return;
                    var choices = wasOff
                        ? new[] { MyriadLines.Pair("M1.huang_was_c0"), MyriadLines.Pair("M1.huang_was_c1") }
                        : new[] { MyriadLines.Pair("M1.huang_late_c0"), MyriadLines.Pair("M1.huang_late_c1") };
                    int pick = await MyriadChoiceFit.ShowPrompt(huangActor, intro[intro.Length - 1],
                        choices, 0, key + "_Ask", span.Token);
                    if (span.IsCancellationRequested || closed || !huangActor || serial != DialogueManager.SequenceFailureSerial || (pick != 0 && pick != 1)) return;
                    bool banish = wasOff ? pick == 0 : pick == 1;
                    if (!ApplySurprise(banish)) return;
                    string[] answer = MyriadLines.Pair(wasOff
                        ? (banish ? "M1.huang_keep_off" : "M1.huang_on")
                        : (banish ? "M1.huang_done_off" : "M1.huang_done_on"));
                    await DialogueManager.ShowDialogueSequenceBilingual(huangActor, new[] { answer }, key + "_Done", span.Token);
                    return;
                }
                string[] chat = MyriadLines.Pair(data.Banished ? "M1.huang_idle_off" : "M1.huang_idle_on");
                await DialogueManager.ShowDialogueSequenceBilingual(huangActor, new[] { chat }, key + "_Chat", span.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { if (!closed) Debug.LogWarning("[Myriad] huang talk " + e.Message); }
            finally
            {
                UIInputManager.OnCancelEarly -= CancelHuang;
                huangTalking = false;
                huangChat = null;
                span.Dispose();
            }
        }

        private void RetireHuang()
        {
            huangTicket++;
            huangLoading = false;
            UIInputManager.OnCancelEarly -= CancelHuang;
            huangChat?.Cancel();
            if (fan) Object.Destroy(fan.gameObject);
            fan = null;
            if (huang)
            {
                NPCNameTagHelper.UnregisterOriginalHealthBarName(huang.transform);
                DialogueActorFactory.Remove(huang.gameObject);
                DuckNpcSpawner.Despawn(huang);
            }
            huang = null;
            huangActor = null;
            huangTalk = null;
            huangToggle = null;
            rebranch = null;
        }

        internal MyriadEntry(Scene scene, ModBehaviour owner, MyriadPattern beat)
        {
            try
            {
                surface = new MyriadSurface();
                bundle = ResourceBundleLoader.LoadFromFile(BossRushPacks.AssetPath(MyriadRaidScene.EntryBundle));
                var asset = bundle ? bundle.LoadAsset<GameObject>("Assets/Myriad/MyriadEntry.prefab") : null;
                if (!asset || !asset.transform.Find("Latch")) throw new InvalidOperationException("Myriad entry");
                surface.Check(asset);
                door = Object.Instantiate(asset);
                door.SetActive(false);
                door.name = "MyriadEntry";
                SceneManager.MoveGameObjectToScene(door, scene);
                // 大厅地图牌右侧。墙前沿 z=-52.497，地窖交互点 x=4.59。
                door.transform.position = new Vector3(1.80f, .003f, -52.551f);
                var post = door.transform.Find("Latch");
                var point = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadDoorInteractable>(
                    door.transform, "PaperLatch", post.localPosition, x => x.Bind(owner, beat));
                if (!point) throw new InvalidOperationException("Myriad paper latch");
                entryPoint = point;
                listener = new MyriadSounds.Listener(point, post, beat);
                var glow = new GameObject("TransmittedPaper");
                glow.transform.SetParent(door.transform, false);
                glow.transform.localPosition = new Vector3(0f, 1.68f, -.71f);
                var spill = spillLight = glow.AddComponent<Light>();
                spill.type = LightType.Point;
                spill.color = WarmSpill;
                spill.range = 3.15f;
                spill.intensity = 1.25f;
                spill.shadows = LightShadows.None;
                // 低位散射光照亮门槛、石脚和靠近纸门的角色。灯位朝里，避免把大厅地面照成一整圈橙色。
                var sill = new GameObject("PaperThreshold");
                sill.transform.SetParent(door.transform, false);
                sill.transform.localPosition = new Vector3(0f, .64f, -.85f);
                var bounce = bounceLight = sill.AddComponent<Light>();
                bounce.type = LightType.Point;
                bounce.range = 2.68f;
                bounce.intensity = .94f;
                bounce.color = WarmBounce;
                bounce.shadows = LightShadows.None;
                door.SetActive(true);
                var data=MyriadRuntimeModule.Persistence.Load();
                lastChinese = L10n.IsChinese;
                marks=new MyriadHomeMarks(door.transform,surface.Palette,data.HomePrints,data.Arrived);
                float now = Time.unscaledTime;
                beckonAt = now + 3.5f;
                nextHauntCheck = now + .35f;
                try { model = new MyriadModel(scene, surface.Palette, data.Lights); }
                catch (Exception e) { Debug.LogWarning("[Myriad] model unavailable " + e); }
                if (data.Ink != 0)
                {
                    try { copybook = new MyriadInkBook(door.transform, surface.Palette, data); }
                    catch (Exception e) { Debug.LogWarning("[Myriad] copybook unavailable " + e); }
                }
                SetHomeStory(data,now);
                Debug.Log("[Myriad] ENTRY_READY " + door.transform.position + " " + beat);
            }
            catch { Dispose(); throw; }
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            RetireHuang();
            huangLife.Cancel();
            huangLife.Dispose();
            if (fanMesh) Object.Destroy(fanMesh);
            if (lanternMesh) Object.Destroy(lanternMesh);
            fanMesh = lanternMesh = null;
            ClearDoppel();
            copybook?.Dispose();
            copybook = null;
            model?.Dispose();
            model = null;
            listener?.Dispose();
            listener = null;
            marks?.Dispose();
            marks=null;
            entryPoint = null;
            spillLight = bounceLight = null;
            if (door) { door.SetActive(false); Object.Destroy(door); }
            if (bundle) bundle.Unload(true);
            door = null;
            bundle = null;
            surface?.Dispose();
            surface = null;
        }
    }

    public sealed class MyriadDoorInteractable : BossRushBuildingInteractableBase
    {
        private ModBehaviour owner;
        private MyriadPattern next;
        protected override string InteractNameKey { get { return MyriadRaidScene.EnterKey; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }

        internal void Bind(ModBehaviour host, MyriadPattern beat)
        {
            owner = host;
            next = beat;
            var sensor = GetComponent<SphereCollider>();
            if (sensor) { sensor.radius = 1.62f; sensor.isTrigger = true; }
        }

        internal void RefreshLanguage() { ApplyInteractName("door"); }

        internal bool CanTravel { get { return MyriadSession.CanEnter(owner); } }
        protected override bool IsBuildingInteractable() { return CanTravel; }
        protected override void OnInteractCompleted()
        {
            if (!IsBuildingInteractable() || BossRushConfirmDialog.IsOpen) return;
            // 头一回进门先把话说清楚：里头会吓人。快速出发要先到过一趟才开，不会绕过这里。
            if (MyriadRuntimeModule.Persistence.Load().Arrived) { ChooseTier(); return; }
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = MyriadLines.Text("M.scare_title"), Body = MyriadLines.Text("M.scare_body"), Warning = MyriadLines.Text("M.scare_warn"),
                ConfirmLabel = MyriadLines.Text("M.scare_go"), CancelLabel = MyriadLines.Text("M.scare_no"),
                Danger = false, Anchor = gameObject, OnConfirm = ChooseTier
            });
        }

        private void ChooseTier()
        {
            if (this && isActiveAndEnabled && IsBuildingInteractable())
                RaidTierSelectionUI.ShowModal(MyriadRaidScene.SceneId, MyriadRaidScene.DisplayName, Confirm);
        }

        private void Confirm()
        {
            if (this && isActiveAndEnabled && IsBuildingInteractable()) MyriadSession.Enter(owner, next);
        }
    }
}
