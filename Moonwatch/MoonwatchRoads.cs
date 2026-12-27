using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 望月川铺好的路：公路沥青、水泥路与场坪、老街石板、景区砖步道，连同路缘石、标线、车位、井盖、落叶和积水。
    /// 地表页一米只有十个像素，裂缝和标线画在页里是糊的；这一层用高清图，贴着地面一厘米，只有外观，没有碰撞。
    /// 网格由 tools/build_moonwatch_roads.py 离线铺好（roads.bytes），图由 tools/build_moonwatch_paving.py 画，都在望月川表面包里；缺了当场报错。
    /// </summary>
    internal sealed class MoonwatchRoads : IDisposable
    {
        private const int Version = 1, Head = 36, Stride = 28;
        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        /// <summary>一种铺法：用哪张图、是不是路面、算材质库哪一类、排在地皮之后第几个画。</summary>
        private struct Coat
        {
            internal string Map;
            internal bool Paving;
            internal int Kind, Order;
        }

        // 序号就是 roads.bytes 里的材质号。都不写深度，谁压着谁只看先后：石板、砖、水泥先画，沥青压上去，再是标线、井盖落叶、积水；地上原有的贴花排在 10
        private static readonly Coat[] Coats =
        {
            new Coat { Map = "road_tar.png", Paving = true, Kind = MoonwatchSurface.Paving, Order = 7 },
            new Coat { Map = "road_slab.png", Paving = true, Kind = MoonwatchSurface.Paving, Order = 6 },
            new Coat { Map = "road_stone.png", Paving = true, Kind = MoonwatchSurface.Paving, Order = 6 },
            new Coat { Map = "road_brick.png", Paving = true, Kind = MoonwatchSurface.Paving, Order = 6 },
            new Coat { Map = "road_lines.png", Kind = MoonwatchSurface.Paving, Order = 8 },
            new Coat { Map = "road_marks.png", Kind = MoonwatchSurface.Paving, Order = 9 },
            new Coat { Map = "road_marks.png", Kind = MoonwatchSurface.Glass, Order = 10 }
        };

        private readonly Transform parent;
        private readonly int layer;
        private readonly MoonwatchSurface surface;
        private readonly Material[] materials = new Material[Coats.Length];
        private readonly List<Mesh> meshes = new List<Mesh>();
        private GameObject root;
        private bool disposed;

        internal IEnumerable<Material> Materials { get { return materials; } }

        internal MoonwatchRoads(Transform parent, int layer, MoonwatchSurface surface)
        {
            this.parent = parent;
            this.layer = layer;
            this.surface = surface;
        }

        /// <summary>分帧铺：先等图读完，再一块块建网格。</summary>
        internal IEnumerator Lay()
        {
            byte[] data = null;
            var step = surface.Load<TextAsset>("roads.bytes", asset => data = asset.bytes);
            while (step.MoveNext()) yield return step.Current;
            for (int i = 0; i < Coats.Length; i++)
            {
                Texture map = null;
                step = surface.Load<Texture2D>(Coats[i].Map, t => map = t);
                while (step.MoveNext()) yield return step.Current;
                if (disposed) yield break;
                materials[i] = surface.Overlay("MoonwatchRoad_" + i, map, Coats[i].Paving, Coats[i].Kind, (int)RenderQueue.Geometry + Coats[i].Order);
            }
            if (data.Length < 12 || Encoding.ASCII.GetString(data, 0, 4) != "MWRD" || BitConverter.ToInt32(data, 4) != Version)
                throw new InvalidOperationException("望月川路面数据格式不对");
            root = new GameObject("MoonwatchRoads") { layer = layer };
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            int count = BitConverter.ToInt32(data, 8), at = 12;
            for (int i = 0; i < count; i++)
            {
                if (disposed) yield break;
                int coat = BitConverter.ToInt32(data, at), points = BitConverter.ToInt32(data, at + 4), corners = BitConverter.ToInt32(data, at + 8) * 3;
                var bounds = new Bounds();
                bounds.SetMinMax(Point(data, at + 12), Point(data, at + 24));
                at += Head;
                var mesh = new Mesh { name = "MoonwatchRoad", hideFlags = HideFlags.HideAndDontSave };
                meshes.Add(mesh);
                mesh.SetVertexBufferParams(points, Layout);
                mesh.SetVertexBufferData(data, at, 0, points * Stride, 0, Quiet);
                at += points * Stride;
                mesh.SetIndexBufferParams(corners, IndexFormat.UInt16);
                mesh.SetIndexBufferData(data, at, 0, corners * 2, Quiet);
                at += corners * 2;
                mesh.subMeshCount = 1;
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, corners) { bounds = bounds, vertexCount = points }, Quiet);
                mesh.bounds = bounds;
                mesh.UploadMeshData(true);
                var block = new GameObject("Block") { layer = layer };
                block.transform.SetParent(root.transform, false);
                block.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = block.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = materials[coat];
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                if (i % 24 == 23) yield return null;
            }
            if (at != data.Length) throw new InvalidOperationException("望月川路面数据长度不对 " + at + " / " + data.Length);
            ModBehaviour.DevLog("[Moonwatch] ROADS blocks=" + count + " bytes=" + data.Length);
        }

        private static Vector3 Point(byte[] data, int at)
        {
            return new Vector3(BitConverter.ToSingle(data, at), BitConverter.ToSingle(data, at + 4), BitConverter.ToSingle(data, at + 8));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (root) UnityEngine.Object.Destroy(root);
            foreach (var mesh in meshes) if (mesh) UnityEngine.Object.Destroy(mesh);
            foreach (var material in materials) if (material) UnityEngine.Object.Destroy(material);
            meshes.Clear();
        }
    }
}
