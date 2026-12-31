using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 一副灯架还是一张网格。灯纸用六张实物剪影，铜盏来自原屋，不挪用别间屋的窗位。
    internal sealed partial class MyriadKits
    {
        private readonly Mesh[] signs = new Mesh[7];
        private readonly Dictionary<long, Mesh> noticeSets = new Dictionary<long, Mesh>();

        private void BindLanterns()
        {
            string[] keys = { "common", "pair", "treasure", "chief", "exit", "empty" };
            for (int i = 0; i < keys.Length; i++) signs[i + 1] = MeshFor("notice_" + keys[i]);
            foreach (var room in rooms.Values) meshes.TryGetValue(room.Key + "_wicks", out room.Wicks);
        }

        // 按真实悬挑方向落灯。东面换到北柱，南面向里让开深檐。纸面始终朝向同一条相机轴。
        // 余光、枪灭判定、局部光源和挪排预警都读这里。灯下的铜盏仍在原窗格投低影。
        private static readonly Vector3[] HangingLamps = {
            new Vector3(2.54f, 2.22f, 7.45f), new Vector3(7.45f, 2.22f, 2.54f),
            new Vector3(-2.54f, 2.22f, -7.05f), new Vector3(-7.45f, 2.22f, 2.54f)
        };
        private static readonly Vector3[] RailLights = {
            new Vector3(2.374f, 2, 8.914f), new Vector3(8.914f, 2, -2.374f),
            new Vector3(-2.374f, 2, -8.914f), new Vector3(-8.914f, 2, 2.374f)
        };
        internal static Vector3 LanternPoint(bool rail, int side)
        {
            return (rail ? RailLights : HangingLamps)[side];
        }

        internal static Matrix4x4 LanternPlacement(bool rail, int side)
        {
            return Matrix4x4.Translate(LanternPoint(rail, side));
        }

        internal Mesh DoorSet(Kit kit, bool rail, int mask)
        {
            // 三位一个灯号。四面相同的组合跨房复用，吊桥、矮栏和铜盏变体各算一副。
            long key = ((long)(kit.Wicks ? kit.Wicks.GetInstanceID() : 0) << 16) | (uint)(mask | (rail ? 4096 : 0));
            if (noticeSets.TryGetValue(key, out var found)) return found;
            int count = kit.Wicks ? 1 : 0;
            for (int i = 0; i < 4; i++) if (((mask >> (3 * i)) & 7) != 0) count++;
            if (count == 0) return null;
            var parts = new CombineInstance[count];
            int n = 0;
            if (kit.Wicks) parts[n++] = new CombineInstance { mesh = kit.Wicks, transform = Matrix4x4.identity };
            for (int i = 0; i < 4; i++)
            {
                int index = (mask >> (3 * i)) & 7;
                if (index == 0) continue;
                parts[n++] = new CombineInstance { mesh = signs[index], transform = LanternPlacement(rail, i) };
            }
            var result = new Mesh { name = "MyriadLanterns_" + mask };
            noticeSets.Add(key, result);
            result.CombineMeshes(parts, true, true);
            result.UploadMeshData(true);
            return result;
        }

        private void ReleaseLanterns()
        {
            foreach (var mesh in noticeSets.Values) if (mesh) Object.Destroy(mesh);
            noticeSets.Clear();
        }
    }

    internal sealed partial class MyriadHouse
    {
        private static readonly int WickId = Shader.PropertyToID("_MyriadWicks");
        private int notice, stillWicks = -1;
        private MyriadKits.Kit shownKit;

        internal int Notice(int side) { return (notice >> (side * 3)) & 7; }
        internal bool RailLamps { get { return Deck == MyriadDeck.Eaves || Deck == MyriadDeck.Well && Id >= 24; } }
        internal bool WickLit(int side) { return Notice(side) != 6; }

        internal bool HangSigns(int next, int fixedMask)
        {
            if (shownKit == kit && notice == next && fixedMask == stillWicks) return false;
            shownKit = kit;
            notice = next;
            stillWicks = fixedMask;
            lights.sharedMesh = library.DoorSet(kit, RailLamps, next);
            var wick = Vector4.zero;
            for (int i = 0; i < 4; ++i)
                if (WickLit(i)) wick[i] = (fixedMask & (1 << i)) == 0 ? 1f + Id * 1.427f : -1;
            if (property == null) property = new MaterialPropertyBlock();
            Lamps.GetPropertyBlock(property);
            property.SetVector(WickId, wick);
            Lamps.SetPropertyBlock(property);
            return true;
        }
    }

    internal sealed partial class MyriadWorld
    {
        // 一副灯架的网格包围盒跨过整间屋。四盏都在取景框外时，原盒子仍可能覆盖屏幕。
        // 局部盒含灯架、六种灯罩与低铜盏，留足余量。checks/lamp_bounds.py 按完整三角形核对。
        private static readonly Bounds NorthLantern = new Bounds(new Vector3(2.70f, 1.65f, 8.42f), new Vector3(2.10f, 3.80f, 3.26f));
        private static readonly Bounds EastLantern = new Bounds(new Vector3(8.42f, 1.65f, 0), new Vector3(3.26f, 3.80f, 7.50f));
        private static readonly Bounds SouthLantern = new Bounds(new Vector3(-2.70f, 1.65f, -8.25f), new Vector3(2.10f, 3.80f, 3.60f));
        private static readonly Bounds WestLantern = new Bounds(new Vector3(-8.42f, 1.65f, 2.70f), new Vector3(3.26f, 3.80f, 2.10f));
        private readonly List<MeshRenderer> culledLamps = new List<MeshRenderer>(24);
        private readonly Plane[] lampFrustum = new Plane[6], lampLocal = new Plane[6];
        private bool watchingLamps;
        private MyriadDepthFirst depthFirst;

        private void WatchLanternView(bool watch)
        {
            if (watchingLamps == watch) return;
            watchingLamps = watch;
            if (watch)
            {
                RenderPipelineManager.beginCameraRendering += BeginLanternView;
                RenderPipelineManager.endCameraRendering += EndLanternView;
            }
            else
            {
                RenderPipelineManager.beginCameraRendering -= BeginLanternView;
                RenderPipelineManager.endCameraRendering -= EndLanternView;
                RestoreLanternView();
            }
        }

        private void RestoreLanternView()
        {
            foreach (var lamp in culledLamps) if (lamp) lamp.forceRenderingOff = false;
            culledLamps.Clear();
        }

        private void EndLanternView(ScriptableRenderContext context, Camera camera)
        {
            if (culledLamps.Count != 0) RestoreLanternView();
        }

        private void BeginLanternView(ScriptableRenderContext context, Camera camera)
        {
            // 嵌套相机、上一次绘制中断时宁可多画。只在玩家本次渲染暂缓提交，不改变灯源和启用状态。
            if (culledLamps.Count != 0) RestoreLanternView();
            if (disposed || !camera) return;
            try
            {
                paper?.RevealPaper(camera);
                if (!GameCamera.Instance || camera != GameCamera.Instance.renderCamera || camera.stereoEnabled) return;
                depthFirst?.Enqueue(camera);
                var clip = camera.cullingMatrix;
                GeometryUtility.CalculateFrustumPlanes(clip, lampFrustum);
                foreach (var room in Rooms)
                {
                    var lamp = room.Lamps;
                    if (!lamp || !lamp.enabled || lamp.forceRenderingOff || !lamp.gameObject.activeInHierarchy ||
                        lamp.shadowCastingMode != ShadowCastingMode.Off ||
                        !GeometryUtility.TestPlanesAABB(lampFrustum, lamp.bounds)) continue;
                    // 以本帧矩阵换到灯架局部空间，挪排、翻面及极限开镜都不复用前一帧的位置。
                    GeometryUtility.CalculateFrustumPlanes(clip * lamp.localToWorldMatrix, lampLocal);
                    if (GeometryUtility.TestPlanesAABB(lampLocal, NorthLantern) ||
                        GeometryUtility.TestPlanesAABB(lampLocal, EastLantern) ||
                        GeometryUtility.TestPlanesAABB(lampLocal, SouthLantern) ||
                        GeometryUtility.TestPlanesAABB(lampLocal, WestLantern)) continue;
                    culledLamps.Add(lamp);
                    lamp.forceRenderingOff = true;
                }
            }
            catch (System.Exception error)
            {
                WatchLanternView(false);
                paper?.ResumeFullExposure();
                Debug.LogException(error);
            }
        }

        private float nextNotice;
        private MyriadDeck noticeDeck = (MyriadDeck)255;
        private int noticeBeat = -1;

        private static Color NoticeColour(int sign)
        {
            switch (sign)
            {
                case 2: return new Color(.27f, .61f, .99f);
                case 3: return new Color(1.19f, .62f, .12f);
                case 4: return new Color(1.13f, .24f, .082f);
                case 5: return new Color(.19f, .97f, .68f);
                case 6: return Color.black;
                default: return new Color(1.05f, .73f, .46f);
            }
        }

        private int DoorSign(MyriadDeck deck, int id, ulong chiefs, ulong searched, ulong rich)
        {
            ulong flag = 1UL << id;
            if (deck == MyriadDeck.Gallery)
            {
                if (tints[id] != 0) return tints[id];
                if (id == MyriadGrid.ExitA || id == MyriadGrid.ExitB) return 5;
                if (id == MyriadGrid.FalseVault && !exposed) return 3;
                if (First && id == introA && (searched & flag) == 0) return 3;
            }
            if (deck == MyriadDeck.Eaves && ById[(int)deck, id].Front == "roof08") return 5;
            if ((chiefs & flag) != 0) return 4;
            if ((searched & flag) != 0) return 6;
            if (deck == MyriadDeck.Gallery && id < 16) return 2;
            return (rich & flag) != 0 ? 3 : 1;
        }

        private int DoorBeyond(MyriadHouse room, int side, MyriadGrid grid)
        {
            if (grid != null) return grid.LinkedRoom(room.Id, 1 << side);
            if ((room.Doors & (1 << side)) == 0) return -1;
            if (room.Deck == MyriadDeck.Eaves) return MyriadGrid.Neighbor(room.Id, 1 << side);
            int c = towerCells[room.Id];
            int x = c % 4 + (side == 1 ? 1 : side == 3 ? -1 : 0);
            int z = c / 4 + (side == 0 ? 1 : side == 2 ? -1 : 0);
            return towerRooms[(x & 3) + 4 * (z & 3)];
        }

        private void TickLanterns()
        {
            if (shifting || TowerMoving || InCloset) return;
            if (Time.time < nextNotice && noticeDeck == Current && noticeBeat == beatIndex) return;
            nextNotice = Time.time + .25f;
            noticeDeck = Current;
            noticeBeat = beatIndex;
            RefreshDoors(Current);
            // 从屋外能看见下一层的门灯，远楼不必逐层更新。
            if (Current == MyriadDeck.Eaves) RefreshDoors(MyriadDeck.Gallery);
            else if (Current == MyriadDeck.Gallery) RefreshDoors(MyriadDeck.Well);
        }

        private void RefreshDoors(MyriadDeck layer)
        {
            int deck = (int)layer;
            ulong searched = Loot.Searched(layer), rich = Loot.Rich(layer), chiefs = 0;
            if (Enemies != null)
                foreach (var guard in Enemies.Posts)
                {
                    if (guard.Dead || guard.Away || guard.Home.Deck != layer ||
                        guard.Slot.Post != MyriadPost.Named && guard.Slot.Post != MyriadPost.Turf) continue;
                    var at = guard.Alive ? Find(layer, guard.Actor.transform.position) : guard.Home;
                    if (at != null) chiefs |= 1UL << at.Id;
                }
            Rhythm clock = layer == MyriadDeck.Gallery ? galleryClock : wellClock;
            MyriadGrid view = layer == MyriadDeck.Gallery ? Gallery : layer == MyriadDeck.Well ? Well : null;
            if (view != null && clock.Preview != null && Time.time >= clock.PreviewAt) view = clock.Preview;
            for (int i = 0; i < (layer == MyriadDeck.Tower ? 16 : 48); ++i)
            {
                var room = ById[deck, i];
                if (room == null) continue;
                int next = 0, fixedMask = 0;
                for (int side = 0; side < 4; ++side)
                {
                    int other = DoorBeyond(room, side, view);
                    if (other < 0) continue;
                    int sign = DoorSign(layer, other, chiefs, searched, rich);
                    if (layer == MyriadDeck.Gallery)
                    {
                        if (tints[i] != 0) sign = tints[i];
                        else if (First && i == introA && (searched & (1UL << i)) == 0) sign = 3;
                        if (other == MyriadGrid.FalseVault && !exposed && sign == 3) fixedMask |= 1 << side;
                    }
                    next |= sign << (side * 3);
                }
                if (room.HangSigns(next, fixedMask)) paper?.ChangeLight(room);
            }
        }
    }
}
