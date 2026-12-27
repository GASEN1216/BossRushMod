using System;
using System.Collections.Generic;
using Duckov.Options;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    /// <summary>
    /// 天空岛草地：8 × 8 m 的草块网格铺在镜头落点周围，长不长、多高由着色器按遮罩定（避开路、广场、田、水、房脚）。
    /// 不建物体、不投影、不进导航；每块带包围盒交给引擎剔除。官方设置里关了草就不画。
    /// </summary>
    internal sealed class SkyIslandGrass : IDisposable
    {
        private const float Block = 8f;
        /// <summary>镜头落点到画面角约 17 m；草从 Near 开始变矮，Near + Fade 之外不再画。</summary>
        private const float Near = 24f, Fade = 8f;
        private static readonly int Focus = Shader.PropertyToID("_SkyGrassFocus"), Rect = Shader.PropertyToID("_Rect");

        private struct Lawn
        {
            internal Material Material;
            internal float X, Z, Span, Ground;
        }

        private readonly List<Lawn> lawns = new List<Lawn>();
        private readonly List<Mesh> tufts;
        private readonly int layer;
        private bool disposed;

        internal SkyIslandGrass(Dictionary<string, Material> materials, List<Mesh> tufts, int layer)
        {
            this.tufts = tufts;
            this.layer = layer;
            foreach (Material material in materials.Values)
            {
                Vector4 rect = material.GetVector(Rect);
                lawns.Add(new Lawn { Material = material, X = rect.x, Z = rect.y, Span = 1f / rect.z, Ground = rect.w });
            }
            if (lawns.Count == 0) throw new InvalidOperationException("观感包里没有草地材质");
        }

        /// <param name="focus">镜头中线落在玩家脚下高度的点。</param>
        internal void Tick(Vector3 focus)
        {
            if (disposed) return;
            // 花絮与流萤也跟着这个落点循环，关了草照样要写
            Shader.SetGlobalVector(Focus, new Vector4(focus.x, focus.z, Near, 1f / Fade));
            if (!Enabled()) return;
            const float reach = Near + Fade;
            int x0 = Mathf.FloorToInt((focus.x - reach) / Block), x1 = Mathf.FloorToInt((focus.x + reach) / Block);
            int z0 = Mathf.FloorToInt((focus.z - reach) / Block), z1 = Mathf.FloorToInt((focus.z + reach) / Block);
            foreach (Lawn lawn in lawns)
            {
                if (focus.x + reach < lawn.X || focus.x - reach > lawn.X + lawn.Span || focus.z + reach < lawn.Z || focus.z - reach > lawn.Z + lawn.Span) continue;
                var look = new RenderParams(lawn.Material)
                {
                    layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
                    lightProbeUsage = LightProbeUsage.Off, motionVectorMode = MotionVectorGenerationMode.Camera
                };
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float cx = (x + .5f) * Block, cz = (z + .5f) * Block;
                        if (cx + 4f < lawn.X || cx - 4f > lawn.X + lawn.Span || cz + 4f < lawn.Z || cz - 4f > lawn.Z + lawn.Span) continue;
                        float dx = Mathf.Max(Mathf.Abs(cx - focus.x) - 4f, 0f), dz = Mathf.Max(Mathf.Abs(cz - focus.z) - 4f, 0f);
                        if (dx * dx + dz * dz > reach * reach) continue;
                        // 三种草块 × 四个朝向，按格子坐标定，来回走不会变样
                        int pick = (x * 73856093 ^ z * 19349663) & 0x7fffffff;
                        int turn = pick / 3 % 4;
                        look.worldBounds = new Bounds(new Vector3(cx, lawn.Ground + .3f, cz), new Vector3(Block + 1.2f, 1.4f, Block + 1.2f));
                        var corner = new Vector3(x * Block + (turn == 2 || turn == 3 ? Block : 0f), lawn.Ground, z * Block + (turn == 1 || turn == 2 ? Block : 0f));
                        Graphics.RenderMesh(look, tufts[pick % 3], 0, Matrix4x4.TRS(corner, Quaternion.Euler(0f, turn * 90f, 0f), Vector3.one));
                    }
            }
        }

        private static int checkedFrame = -1;
        private static bool enabled = true;

        /// <summary>官方「草」选项，每秒看一次。</summary>
        private static bool Enabled()
        {
            if (Time.frameCount - checkedFrame > 60 || checkedFrame < 0 || Time.frameCount < checkedFrame)
            {
                checkedFrame = Time.frameCount;
                enabled = OptionsManager.Load<int>("GrassSettings", 1) != 0;
            }
            return enabled;
        }

        public void Dispose() { disposed = true; lawns.Clear(); }
    }
}
