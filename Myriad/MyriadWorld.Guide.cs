using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private Transform carrier, bird, leftWing, rightWing;
        private Mesh cageMesh;
        private readonly List<Mesh> birdParts = new List<Mesh>(3);
        private Texture2D gold;
        private Material guidePaint;
        private bool guideActive;
        private int guidingRoom, guideGoal, guidePort, guideStep;
        private float waitTill;
        private readonly Queue<int> flyQueue = new Queue<int>(48);
        private readonly int[] flight = new int[48];

        private static Transform Plume(Transform parent, string name, Mesh mesh, Material paint)
        {
            var part = MyriadHouse.Child(parent, name);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return part;
        }

        // 与 tools/myriad_showcase.py 的 gilt_cage 同一只小鸟。笼、躯干与翅膀按原始三角形段拆分，
        // 共用烘焙好的法线与木漆图集。分开摆翼，不改网格顶点。仅在首次靠近鸟房时上传。
        private Transform Feather(CollectibleShowcaseModels.DecodedModel data, string name,
            int begin, int end, Vector3 pivot)
        {
            var faces = new List<int>();
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uv = new List<Vector2>();
            var remap = new Dictionary<int,int>();
            for (int n = begin; n < end; n++)
            {
                if (begin == 6718 && (n >= 7582 && n < 7778 || n >= 8190 && n < 8386)) continue;
                for (int k = 0; k < 3; ++k)
                {
                    int p = data.Indices[n * 3 + k], j;
                    if (!remap.TryGetValue(p, out j))
                    {
                        j = verts.Count;
                        remap[p] = j;
                        verts.Add(data.Vertices[p] - pivot);
                        norms.Add(data.Normals[p]);
                        uv.Add(data.UV[p]);
                    }
                    faces.Add(j);
                }
            }
            var mesh = new Mesh { name = name };
            birdParts.Add(mesh);
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(faces, 0, true);
            mesh.UploadMeshData(true);
            var part = Plume(bird, name, mesh, guidePaint);
            part.localPosition = pivot - new Vector3(.0157f, .167f, -.0543f);
            return part;
        }

        private void BindGuide(Lodger v, MyriadTalk talk, List<InteractableBase> group)
        {
            if (!carrier)
            {
                var model = Library.TakeGuide();
                CollectibleShowcaseModels.Upload(model, "GiltGuide", out cageMesh, out gold);
                guidePaint = new Material(CollectibleShowcaseModels.MaterialTemplate());
                guidePaint.mainTexture = gold;
                if (guidePaint.HasProperty("_MainTex")) guidePaint.SetTexture("_MainTex", gold);
                carrier = Plume(v.Room.Visual, "QueueCage", cageMesh, guidePaint);
                carrier.localPosition = new Vector3(-2.71f, 0, 3.18f);
                carrier.localScale = Vector3.one * 1.83f;
                bird = MyriadHouse.Child(Root, "Wayfinder");
                bird.gameObject.SetActive(false);
                bird.localScale = Vector3.one * 3.91f;
                Feather(model, "Que", 6718, 8798, new Vector3(.0157f, .167f, -.0543f));
                leftWing = Feather(model, "Left", 7582, 7778, new Vector3(-.0157f,.188f,-.047f));
                rightWing = Feather(model, "Right", 8190, 8386, new Vector3(.0471f,.188f,-.047f));
            }
            var carry = NPCInteractionGroupHelper.AddSubInteractable<MyriadTalk>(talk.transform, "Cage", group, option =>
                option.BindLine("Cage", "Q05.carry",
                    () => Available(v) && !cage && NpcQuestRuntimeModule.Tracking(590404), () => SetCage(true)));
            var release = NPCInteractionGroupHelper.AddSubInteractable<MyriadTalk>(talk.transform, "ReturnCage", group, option =>
                option.BindLine("ReturnCage", "Q05.release",
                    () => Available(v) && cage, () => SetCage(false)));
            carry.ShowWhen(() => !cage && NpcQuestRuntimeModule.Tracking(590404));
            release.ShowWhen(() => cage);
        }

        private void SetCage(bool take)
        {
            var who = CharacterMainControl.Main;
            if (!who || !carrier || Current != MyriadDeck.Gallery || Find(Current, who.transform.position) != Hall(15)) return;
            cage = take;
            carrier.SetParent(take ? who.transform : Hall(15).Visual, false);
            carrier.localPosition = take ? new Vector3(.41f, .33f, -.09f) : new Vector3(-2.71f, 0, 3.18f);
            carrier.localScale = Vector3.one * (take ? 1f : 1.83f);
            sounds.Play(take ? "H08" : "H09", carrier);
            if (take) Quests?.TakeCage();
            else Quests?.ReleaseBird(true, true);
            lodgers[8]?.Menu?.RefreshOptions();
        }

        private MyriadGalleryExits GalleryExits
        {
            get { return new MyriadGalleryExits(fakeExitId, LandlordExit, checkedOut); }
        }

        private void SeedFlight(int room)
        {
            if (!IsTrueExitRoom(room)) return;
            flight[room] = 0;
            flyQueue.Enqueue(room);
        }

        private bool FlightPlan()
        {
            flyQueue.Clear();
            for (int i = 0; i < 48; ++i) flight[i] = -1;
            SeedFlight(MyriadGrid.ExitA);
            SeedFlight(MyriadGrid.ExitB);
            SeedFlight(MyriadGalleryExits.Inn);
            while (flyQueue.Count > 0)
            {
                int n = flyQueue.Dequeue();
                for (int d = 1; d <= 8; d <<= 1)
                {
                    int next = Gallery.LinkedRoom(n, d);
                    if (next < 0 || flight[next] >= 0) continue;
                    flight[next] = flight[n] + 1;
                    flyQueue.Enqueue(next);
                }
            }
            return flight[guidingRoom] >= 0;
        }

        private bool FlyGuide()
        {
            if (!bird || guideActive || Current != MyriadDeck.Gallery) return false;
            guidingRoom = 15;
            if (!FlightPlan()) return false;
            bird.SetParent(Hall(15).Root, false);
            bird.localPosition = new Vector3(-2.71f, 1.2f, 3.18f);
            bird.gameObject.SetActive(true);
            guideActive = true;
            guideStep = 0;
            guideGoal = guidePort = 0;
            waitTill = 0;
            sounds.Play("H09", bird);
            return true;
        }

        private void TickGuide()
        {
            if (!bird || !guideActive) return;
            // 鸟已停在门口时再挪走日头格，原先的 EX-6 可能重新变成假门。
            if (waitTill > 0 && !IsTrueExitRoom(guidingRoom)) waitTill = 0;
            if (waitTill > 0 && Time.time > waitTill)
            {
                guideActive = false;
                bird.gameObject.SetActive(false);
                return;
            }
            if (Current != MyriadDeck.Gallery || InCloset) return;
            float flap = Mathf.Sin(Time.time * 29);
            leftWing.localRotation = Quaternion.Euler(0, 0, -57f + flap * 46f);
            rightWing.localRotation = Quaternion.Euler(0, 0, 57f - flap * 46f);
            var room = Hall(guidingRoom);
            if ((CharacterMainControl.Main.transform.position - bird.position).sqrMagnitude > 13f * 13f) return;
            if (guidePort == 0)
            {
                if ((flight[guidingRoom] != 0 || !IsTrueExitRoom(guidingRoom)) && !FlightPlan()) return;
                for (int d = 1; d <= 8; d <<= 1)
                {
                    int next = Gallery.LinkedRoom(guidingRoom, d);
                    if (next < 0 || flight[next] >= flight[guidingRoom]) continue;
                    guidePort = d;
                    guideGoal = next;
                    break;
                }
            }
            if (guidePort != 0 && Gallery.LinkedRoom(guidingRoom, guidePort) != guideGoal)
            {
                guidePort = 0;
                guideStep = 0;
                FlightPlan();
                return;
            }
            var axis = guidePort == 1 ? Vector3.forward : guidePort == 2 ? Vector3.right :
                guidePort == 4 ? Vector3.back : Vector3.left;
            Vector3 target = guidePort == 0 ? new Vector3(0, 1.84f, guidingRoom == 11 ? 7.53f : -6.14f)
                : guideStep == 0 ? Vector3.up * 2.73f :
                    axis * (guideStep == 1 ? 8f : 15.8f) + Vector3.up * 2.19f;
            target.y += Mathf.Sin(Time.time * 4.5f) * .097f;
            Vector3 delta = target - bird.localPosition;
            if (delta.sqrMagnitude > .15f)
            {
                bird.localRotation = Quaternion.Slerp(bird.localRotation, Quaternion.LookRotation(delta), 11 * Time.deltaTime);
                bird.localPosition = Vector3.MoveTowards(bird.localPosition, target, Time.deltaTime * 4.23f);
                return;
            }
            if (guidePort == 0)
            {
                if (waitTill == 0)
                {
                    sounds.Play("H08", bird);
                    waitTill = Time.time + 27f;
                }
                return;
            }
            if (++guideStep < 3) return;
            guidingRoom = guideGoal;
            guidePort = guideStep = 0;
            bird.SetParent(Hall(guidingRoom).Root, true);
        }

        private void ClearGuide()
        {
            if (carrier) Object.Destroy(carrier.gameObject);
            if (bird) Object.Destroy(bird.gameObject);
            if (guidePaint) Object.Destroy(guidePaint);
            if (gold) Object.Destroy(gold);
            if (cageMesh) Object.Destroy(cageMesh);
            foreach (var mesh in birdParts) if (mesh) Object.Destroy(mesh);
            birdParts.Clear();
        }
    }
}
