using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BossRush
{
    /// <summary>
    /// 几层楼叠在一个画面里，房屋着色器又逐像素镂空，被挡住的面照样要算完整的木纹和灯光。
    /// 主镜头先写楼板和室内主体的深度，挡在后面的面就不再上色。
    /// 窗格、灯笼和桥等细件仍走正常上色通道，避免为了很少的遮挡再画一遍。
    /// DepthOnly 与主通道共用顶点位移和全部镂空判定，画面逐像素不变。改主通道的 clip 必须同步 DepthOnly。
    /// </summary>
    internal sealed class MyriadDepthFirst : ScriptableRenderPass
    {
        // 官方管线没有开光照分层，这一位只用来认本图的房屋，不影响受光。
        private const uint House = 1u << 23;
        private static readonly ShaderTagId DepthOnly = new ShaderTagId("DepthOnly");
        private FilteringSettings houses = new FilteringSettings(RenderQueueRange.opaque, 1, House);

        internal MyriadDepthFirst(MyriadHouse[] rooms, Shader surface)
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingGbuffer;
            foreach (var room in rooms)
            {
                var r = room?.Interior;
                if (r && r.gameObject.layer == 0 && r.sharedMaterial && r.sharedMaterial.shader == surface)
                    r.renderingLayerMask |= House;
            }
        }

        internal void Enqueue(Camera camera)
        {
            var data = camera.GetUniversalAdditionalCameraData();
            if (data && data.scriptableRenderer != null) data.scriptableRenderer.EnqueuePass(this);
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData data)
        {
            var drawing = CreateDrawingSettings(DepthOnly, ref data, SortingCriteria.CommonOpaque);
            drawing.perObjectData = PerObjectData.None;
            context.DrawRenderers(data.cullResults, ref drawing, ref houses);
        }
    }
}
