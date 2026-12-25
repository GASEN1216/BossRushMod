using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 贴地的网格：<c>strips</c> 条互不相连的带子，每条 <c>rows</c> 行、<c>cols</c> 列。位置、贴图坐标、颜色由调用方直接写数组，
    /// 再用 <see cref="Reshape"/>、<see cref="Recolor"/> 交给显卡。建一次反复用，不按帧分配。
    /// 为什么不用 LineRenderer（2026-12-24）：URP 的粒子着色器声明了 _BaseMap_ST 却从来不读，用属性块裁贴图、让花纹流动既不报错也没有效果，
    /// 这两件事只能写进顶点的贴图坐标；宽条带拐急弯时 LineRenderer 还会自己压自己，叠出一根根扇骨。
    /// 父节点要是不缩放的世界根：<see cref="Points"/> 按世界坐标填。
    /// </summary>
    internal sealed class BossRushGroundSheet : IDisposable
    {
        internal readonly int Rows, Cols;
        internal readonly Vector3[] Points;
        internal readonly Vector2[] Uv;
        /// <summary>线性空间的颜色（先取 <c>Color.linear</c>）：LineRenderer 和粒子会自己换算，网格的顶点色原样交给着色器。</summary>
        internal readonly Color[] Tints;
        private readonly GameObject holder;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;

        internal BossRushGroundSheet(Transform parent, string name, Material material, int strips, int rows, int cols, int sortingOrder)
        {
            if (material == null) throw new InvalidOperationException("贴地网格缺材质：" + name);
            Rows = rows;
            Cols = cols;
            Points = new Vector3[strips * rows * cols];
            Uv = new Vector2[Points.Length];
            Tints = new Color[Points.Length];
            holder = new GameObject(name);
            if (parent != null) holder.transform.SetParent(parent, false);
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.vertices = Points;
            mesh.uv = Uv;
            var corners = new int[strips * (rows - 1) * (cols - 1) * 6];
            int n = 0;
            for (int s = 0; s < strips; s++)
                for (int r = 0; r < rows - 1; r++)
                    for (int c = 0; c < cols - 1; c++)
                    {
                        int a = (s * rows + r) * cols + c, b = a + cols;
                        corners[n++] = a; corners[n++] = b; corners[n++] = a + 1;
                        corners[n++] = a + 1; corners[n++] = b; corners[n++] = b + 1;
                    }
            mesh.triangles = corners;
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = sortingOrder;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.enabled = false;
        }

        internal bool Shown
        {
            get { return renderer != null && renderer.enabled; }
            set { if (renderer != null && renderer.enabled != value) renderer.enabled = value; }
        }

        /// <summary>位置和贴图坐标改完后调。</summary>
        internal void Reshape()
        {
            if (holder == null) return;
            holder.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh.SetVertices(Points);
            mesh.SetUVs(0, Uv);
            mesh.RecalculateBounds();
        }

        /// <summary>颜色改完后调。</summary>
        internal void Recolor() { if (holder != null) mesh.SetColors(Tints); }

        /// <summary>整张一个颜色（线性）。</summary>
        internal void Fill(Color linear)
        {
            for (int i = 0; i < Tints.Length; i++) Tints[i] = linear;
            Recolor();
        }

        public void Dispose()
        {
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (holder != null) UnityEngine.Object.Destroy(holder);
        }
    }
}
