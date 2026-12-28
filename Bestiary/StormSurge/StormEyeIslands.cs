using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    // 地图变化依附于当前出击的世界根。可反复经过，但同一趟每处晶簇只能敲一次。
    internal static class StormEyeIslands
    {
        private static StormEyeShelf current;
        private static float retryAt;
        internal static readonly Vector3 WindBridge = new Vector3(35f, 18f, 31f);
        internal static readonly Vector3 Shipwreck = new Vector3(4f, -1.22f, -50f);

        internal static void Tick(Vector3 center, float radius, bool greater)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            ModBehaviour owner = module != null ? module.Host : null;
            if (!greater || owner == null || !(radius > 0f)) { Clear(); return; }
            string scene = SceneManager.GetActiveScene().name;
            bool sky = scene == "SkyIslandRaid";
            if (!sky && scene != "TidegateRaid") { Clear(); return; }
            Vector3 delta = center - (sky ? WindBridge : Shipwreck);
            delta.y = 0;
            // 风眼边缘能扫到岸边即可。离开时多留三米，避免牵引往复让桥频繁显隐。
            float reach = radius + (sky ? 5f : 9f) + (current != null ? 3f : 0f);
            if (!(delta.sqrMagnitude <= reach * reach)) { Clear(); return; }
            if (current != null)
            {
                if (current.Ready) { current.Hold(); return; }
                current.Stop();
            }
            if (Time.unscaledTime < retryAt) return;
            var island = sky ? owner.GetComponent<SkyIslandSession>() : null;
            var town = !sky ? owner.GetComponent<TidegateSession>() : null;
            if (sky ? island == null || !island.IsReady : town == null || !town.IsReady) return;
            var shelf = new GameObject(sky ? "StormEyeWindBridge" : "StormEyeSunkenHold");
            try
            {
                shelf.transform.SetParent(sky ? island.StormParent : town.StormParent, false);
                current = shelf.AddComponent<StormEyeShelf>();
                current.Open(island, town);
            }
            catch (Exception error)
            {
                retryAt = Time.unscaledTime + 20f;
                if (current != null) current.Stop(); else UnityEngine.Object.Destroy(shelf);
                ModBehaviour.CriticalLog("storm-eye-island", "[StormEye] 无法落地风眼地形 " + error.Message);
            }
        }

        internal static void Clear()
        {
            if (current == null) { current = null; return; }
            if (current.Ready) current.Leave();
            else current.Stop();
        }

        internal static void EndRaid()
        {
            retryAt = 0f;
            if (current != null) current.Stop();
            current = null;
        }

        internal static void Forget(StormEyeShelf shelf)
        {
            if (ReferenceEquals(current, shelf)) current = null;
        }
    }

    // 两份计数跟随会话；退场、重登、换图自然失效。领取不写独立存档。
    internal sealed partial class SkyIslandSession
    {
        internal Transform StormParent { get { return root.transform; } }
        internal int WindOre;
        internal void LeaveWindBridge(Vector3 shore, bool onBridge)
        {
            // 常规防坠会把桥面记作最近落脚点，收桥时同步改回岸边。
            if (StormEyeShelf.OnShelf(safePosition, shore) || onBridge)
                safePosition = shore + Vector3.up * .35f;
            if (onBridge && IsReady && player.Health != null && !player.Health.IsDead)
                Rescue();
        }
    }

    internal sealed partial class TidegateSession
    {
        internal Transform StormParent { get { return root.transform; } }
        internal int WindOre;
    }

    internal sealed class StormEyeShelf : MonoBehaviour
    {
        private const float ReturnWindow = 9f;
        private SkyIslandSession island;
        private TidegateSession town;
        private Vector3 shore;
        private float until, closing;
        private int groundMask, wallMask;
        private bool stopping, bridgeReady, wreckReady;
        private LineRenderer crest;
        private Vector3[] crestLine;
        private float redrawAt;
        private readonly List<LineRenderer> threads = new List<LineRenderer>();
        private FieldAdventureVisualLease visuals;

        internal bool Ready
        {
            get
            {
                CharacterMainControl hero = CharacterMainControl.Main;
                return !stopping && hero != null && hero.Health != null && !hero.Health.IsDead
                    && (island != null && island.IsReady || town != null && town.IsReady);
            }
        }

        internal void Open(SkyIslandSession sky, TidegateSession port)
        {
            island = sky;
            town = port;
            groundMask = GameplayDataSettings.Layers.groundLayerMask;
            wallMask = GameplayDataSettings.Layers.wallLayerMask;
            FieldAdventureVisualAssets.Acquire(gameObject);
            visuals = GetComponent<FieldAdventureVisualLease>();
            if (sky != null)
            {
                FindLanding();
                BuildCloud();
                bridgeReady = true;
                FieldAdventureSupport.Notify("鸣风栈道南缘升起了风桥。过桥敲岚晶，听到风息就往北回。",
                    "A wind bridge rises south of Windsong Boardwalk. Mine the crystals and return north when the wind fades.");
            }
            else
            {
                if (!FindQuay(out shore)) throw new InvalidOperationException("no dry quay");
                FieldAdventureSupport.Notify("南滩正在退潮，沉船南侧露出旧货箱。敲碎封口的岚晶，浪回来时往北跑。",
                    "The south shore is draining. Break the crystal seals on the crates south of the wreck. Run north when the sea returns.");
            }
            Hold();
        }

        internal void Hold()
        {
            until = Time.time + 1.5f;
            closing = 0f;
            if (crest != null) crest.enabled = false;
            if (town != null && town.Tide != null) town.Tide.StormEbb = 1f;
        }

        internal void Leave()
        {
            if (closing > 0f) return;
            closing = Time.time + ReturnWindow;
            if (island != null)
                FieldAdventureSupport.Notify("风桥还剩九秒。往北回栈道！", "Nine seconds left on the wind bridge. Run north!");
            else
                FieldAdventureSupport.Notify("海水倒灌！九秒内从沉船往北撤。", "The sea is rushing back! Run north from the wreck. Nine seconds!");
        }

        private bool ClearGround(Vector3 origin, float height, out Vector3 stand)
        {
            RaycastHit hit;
            stand = origin;
            if (!Physics.Raycast(origin + Vector3.up * 2f, Vector3.down, out hit, 4.2f, groundMask,
                QueryTriggerInteraction.Ignore) || hit.normal.y < .82f || Mathf.Abs(hit.point.y - origin.y) > height)
                return false;
            stand = hit.point;
            return !Physics.CheckCapsule(stand + Vector3.up * .56f, stand + Vector3.up * 1.48f, .45f,
                wallMask, QueryTriggerInteraction.Ignore);
        }

        // 栈道南沿的连续木栏高出地面 1.70 米。桥头退到栏北，沿缓坡越过原有碰撞。
        private const float LandingInset = 4f, RampRun = 7f, RampRise = 2.2f;
        private static readonly Vector3 RampDelta = new Vector3(0f, RampRise, -RampRun);

        private bool BridgeBlocked(Vector3 start)
        {
            Vector3 crestPoint = start + RampDelta;
            for (int j = -4; j <= 4; j++)
            {
                for (int k = 0; k <= 2; k++)
                {
                    Vector3 offset = new Vector3(j * .35f, .48f + k * .5f, 0f);
                    if (Physics.CheckCapsule(start + offset, crestPoint + offset, .42f, wallMask, QueryTriggerInteraction.Ignore)
                        || Physics.CheckCapsule(crestPoint + offset, crestPoint + offset + Vector3.back * 16f,
                            .42f, wallMask, QueryTriggerInteraction.Ignore)) return true;
                }
            }
            return false;
        }

        private void FindLanding()
        {
            foreach (float dx in new[] { 0f, 4f, -4f, 8f, -8f, 12f, -12f })
            {
                Vector3 q;
                if (!ClearGround(StormEyeIslands.WindBridge + Vector3.forward * LandingInset + Vector3.right * dx, .12f, out q)) continue;
                if (BridgeBlocked(q)) continue;
                shore = q;
                return;
            }
            throw new InvalidOperationException("no walkable bridge approach");
        }

        private bool FindQuay(out Vector3 destination)
        {
            destination = default(Vector3);
            for (int z = -17; z <= -7; z += 2)
                for (int x = 0; x <= 12; x += 2)
                    if (ClearGround(new Vector3(x, .8f, z), .15f, out destination)) return true;
            return false;
        }

        private void BuildCloud()
        {
            Vector3 mouth = shore + Vector3.up * .035f;
            Vector3 hub = mouth + Vector3.back * 23f + Vector3.up * RampRise;
            int level = 0;
            while (level < 31 && (groundMask & 1 << level) == 0) level++;
            if ((groundMask & 1 << level) == 0) throw new InvalidOperationException("no ground layer");
            var cloud = new Color(.39f, .72f, .73f);
            Vector3 mid = mouth + RampDelta * .5f;
            var ramp = Plate("WindRamp", mid, new Vector3(3.3f, .14f, RampDelta.magnitude + .12f), level, cloud);
            ramp.transform.rotation = Quaternion.Euler(Mathf.Atan2(RampRise, RampRun) * Mathf.Rad2Deg, 0f, 0f);
            ramp.transform.position = mid - ramp.transform.up * .07f;
            Plate("WindDeck", mouth + Vector3.back * 13.4f + Vector3.up * RampRise, new Vector3(3.3f, .14f, 13f), level, cloud);
            const int count = 24;
            var cap = new List<Vector3>();
            var rock = new List<Vector3>();
            Vector3[] rim = new Vector3[count], belt = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                var side = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                rim[i] = side * (5.72f + .22f * Mathf.Sin(angle * 5f));
                belt[i] = side * (5.1f + .55f * Mathf.Cos(angle * 3f)) - Vector3.up * (1.6f + .5f * Mathf.Sin(angle * 7f));
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                cap.Add(Vector3.zero); cap.Add(rim[next]); cap.Add(rim[i]);
                rock.Add(rim[i]); rock.Add(rim[next]); rock.Add(belt[i]);
                rock.Add(belt[i]); rock.Add(rim[next]); rock.Add(belt[next]);
                rock.Add(belt[i]); rock.Add(belt[next]); rock.Add(Vector3.down * 5f);
            }
            var top = Faces("CloudMeadow", hub - Vector3.up * .018f, cap, new Color(.35f, .59f, .46f));
            top.layer = level;
            top.AddComponent<MeshCollider>().sharedMesh = top.GetComponent<MeshFilter>().sharedMesh;
            Faces("CloudBasalt", hub - Vector3.up * .018f, rock, new Color(.25f, .31f, .43f));
            var points = new Vector3[32];
            for (int i = -1; i <= 1; i++)
            {
                var glow = Ribbon("WindThread", new Color(.41f, .94f, .96f, .87f), i == 0 ? .09f : .16f, 32);
                if (glow == null) continue;
                for (int k = 0; k < points.Length; k++)
                {
                    float f = k / 31f;
                    float rise = RampRise * Mathf.Clamp01(f * 20f / RampRun);
                    points[k] = mouth + new Vector3(i * 1.47f, rise + .07f + i * i * .2f * Mathf.Sin(f * Mathf.PI), -f * 20f);
                }
                glow.SetPositions(points);
                threads.Add(glow);
            }
            AddCrystal(0, hub + new Vector3(-2.6f, 0, .7f));
            AddCrystal(1, hub + new Vector3(2.55f, 0, .7f));
            AddCrystal(2, hub + new Vector3(0, 0, -2.7f));
        }

        private void BuildHold()
        {
            wreckReady = true;
            int wall = LayerMask.NameToLayer("Wall");
            if (wall < 0) return;
            // 甲板向南下滩，最深处在正常低潮仍有一米多水。逐只确认接地与净空。
            for (int i = 0; i < 2; i++)
            {
                if ((town.WindOre & 1 << i) != 0) continue;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 at;
                    float x = (i == 0 ? -7f : 15f) + (k % 4) * 1.4f;
                    if (!ClearGround(new Vector3(x, -2.55f, k < 4 ? -64f : -66f), .56f, out at)) continue;
                    // 刚退潮时玩家可能已经游到旧货箱上，不能把实心箱扣到人脚下。
                    var hero = CharacterMainControl.Main;
                    if (hero != null && (hero.transform.position - at).sqrMagnitude < 2.56f) continue;
                    if (Physics.CheckBox(at + Vector3.up * .51f, new Vector3(.8f, .4f, .65f),
                        Quaternion.identity, wallMask, QueryTriggerInteraction.Ignore)) continue;
                    var chest = Plate("DriftwoodChest", at + Vector3.up * .74f, new Vector3(1.38f, .8f, 1.05f), wall, new Color(.48f, .29f, .17f));
                    Plate("ChestLid", at + Vector3.up * .82f, new Vector3(1.48f, .13f, 1.14f), -1, new Color(.60f, .41f, .22f))
                        .transform.SetParent(chest.transform, true);
                    for (int band = -1; band <= 1; band += 2)
                        Plate("ChestBand", at + Vector3.up * .845f + Vector3.right * (.43f * band),
                            new Vector3(.12f, .88f, 1.17f), -1, new Color(.17f, .32f, .34f))
                            .transform.SetParent(chest.transform, true);
                    AddCrystal(i, at, chest);
                    break;
                }
            }
        }

        private void AddCrystal(int index, Vector3 at, GameObject chest = null)
        {
            int bit = 1 << index;
            if (((island != null ? island.WindOre : town.WindOre) & bit) != 0) return;
            var node = StormSurgeCluster.Create(at, index * 101f, cluster =>
            {
                if (!Ready || cluster == null) return;
                int prior = island != null ? island.WindOre : town.WindOre;
                if ((prior & bit) != 0) return;
                if (island != null) island.WindOre |= bit; else town.WindOre |= bit;
                // 晶封打开时箱体和碰撞一起撤去，掉落物不压在模型里。
                if (chest != null) chest.SetActive(false);
                BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, StormSurgeRules.ClusterCrystals, at + Vector3.up);
                // 每条支线第一次开封附一件本地收集品（星灯灯罩碎片或挖沙船船铃），不重复发放。
                if (prior == 0) BestiaryDrops.DropStack(island != null ? 500172 : 500180, 1, at + Vector3.up * 1.15f);
            });
            if (node != null)
            {
                node.transform.SetParent(transform, true);
                if (chest != null) chest.transform.SetParent(node.transform, true);
            }
            else if (chest != null)
            {
                chest.SetActive(false);
                Destroy(chest);
            }
        }

        internal static bool OnShelf(Vector3 p, Vector3 start)
        {
            return Mathf.Abs(p.x - start.x) < 8f && p.z < start.z - 1f && p.z >= start.z - 31f;
        }

        private void Update()
        {
            if (stopping) return;
            if (!Ready) { Stop(); return; }
            if (Time.time >= until && closing == 0f) Leave();
            float remaining = closing > 0f ? Mathf.Max(0f, closing - Time.time) : ReturnWindow;
            if (town != null && town.Tide != null)
            {
                if (!wreckReady && town.Tide.Level < -3f && closing == 0f) BuildHold();
                if (closing > 0f)
                {
                    town.Tide.StormEbb = remaining / ReturnWindow;
                    if (crestLine == null)
                    {
                        crestLine = new Vector3[33];
                        crest = Ribbon("ReturningSurf", new Color(.52f, .91f, 1f, .7f), .62f, crestLine.Length);
                    }
                    // 只限制浪花重绘，潮位与撤回时间每帧照常推进。
                    if (remaining <= 0f) { Stop(); return; }
                    if (crest == null || Time.time < redrawAt) return;
                    redrawAt = Time.time + .05f;
                    crest.enabled = true;
                    for (int i = 0; i < crestLine.Length; i++)
                    {
                        float z = -68f + 48f * (1f - remaining / ReturnWindow) + .54f * Mathf.Sin(Time.time * 3f + i);
                        RaycastHit hit;
                        Vector3 point = new Vector3(i * 1.5f - 20f, 4f, z);
                        float y = Physics.Raycast(point, Vector3.down, out hit, 10f, groundMask,
                            QueryTriggerInteraction.Ignore) ? hit.point.y : -3f;
                        point.y = Mathf.Max(y, town.Tide.Level) + .09f;
                        crestLine[i] = point;
                    }
                    crest.SetPositions(crestLine);
                }
            }
            else for (int i = 0; i < threads.Count; i++)
                threads[i].widthMultiplier = (i == 1 ? .09f : .16f) * (1f + .22f * Mathf.Sin(Time.time * (closing > 0 ? 12f : 3f) + i));
            if (remaining <= 0f) Stop();
        }

        internal void Stop()
        {
            if (stopping) return;
            stopping = true;
            StormEyeIslands.Forget(this);
            if (town != null && town.Tide != null) town.Tide.StormEbb = 0f;
            try
            {
                var player = CharacterMainControl.Main;
                if (player != null && player.Health != null && !player.Health.IsDead)
                {
                    Vector3 p = player.transform.position;
                    if (bridgeReady && island != null) island.LeaveWindBridge(shore, OnShelf(p, shore));
                    // 轻装玩家随回水浮上来，不能只凭脚底高度把他当作已上岸。
                    if (wreckReady && town != null && town.IsReady && (p.y < -.5f || player.Swimming)
                        && p.z < -35f && p.x > -22f && p.x < 30f)
                    {
                        town.ReturnFromStorm(shore);
                    }
                }
            }
            finally
            {
                gameObject.SetActive(false);
                FieldAdventureVisualAssets.ReleaseOwner(gameObject);
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            StormEyeIslands.Forget(this);
            if (!stopping && town != null && town.Tide != null) town.Tide.StormEbb = 0f;
        }

        private GameObject Faces(string name, Vector3 at, List<Vector3> faces, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var mesh = new Mesh { name = name };
            visuals.Own(mesh);
            int[] indices = new int[faces.Count];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            mesh.SetVertices(faces);
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = FieldAdventureVisualAssets.Solid;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
            return go;
        }

        private GameObject Plate(string name, Vector3 top, Vector3 size, int layer, Color color)
        {
            Vector3 r = size * .5f;
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++)
                p[i] = new Vector3((i & 1) == 0 ? -r.x : r.x, (i & 2) == 0 ? -r.y : r.y, (i & 4) == 0 ? -r.z : r.z);
            var triangles = new List<Vector3>();
            foreach (int index in new[] { 0,2,3, 0,3,1, 4,5,7, 4,7,6, 0,1,5, 0,5,4, 2,6,7, 2,7,3, 0,4,6, 0,6,2, 1,3,7, 1,7,5 })
                triangles.Add(p[index]);
            var go = Faces(name, top - Vector3.up * r.y, triangles, color);
            if (layer >= 0)
            {
                go.layer = layer;
                go.AddComponent<BoxCollider>().size = size;
            }
            return go;
        }

        private LineRenderer Ribbon(string name, Color color, float size, int count)
        {
            var line = BestiaryAbilityFx.ViewLine(transform, name, count);
            if (line != null)
            {
                line.widthMultiplier = size;
                line.startColor = line.endColor = color;
            }
            return line;
        }
    }
}
