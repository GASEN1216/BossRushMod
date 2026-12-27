// ============================================================================
// SkyIslandSessionSurface.cs - 天空岛出击：观感装配与撤离圈（同一 partial，会话主文件贴着 1200 行预算）
// ============================================================================
// 观感（SkyIslandSurface）在读条幕布里装配：早于 root.SetActive(true)，旧件与新件不会有一帧同时露面。
// 缺包、着色器不可用、两份包对不上都当场抛错返航，不拿旧样子顶替（owner 2026-09-10）。
// 离岛先还原旧材质、卸包，再收光照与材质转换。
// ============================================================================

using System.Collections;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class SkyIslandSession
    {
        private SkyIslandSurface surface;

        private IEnumerator DressSurface(int groundLayer, int wallLayer)
        {
            surface = new SkyIslandSurface(root);
            IEnumerator work = surface.Dress(groundLayer, wallLayer);
            while (work.MoveNext()) yield return work.Current;
            mapFog.Repaint(surface.Charts);
        }

        /// <summary>风、天色、云海与草地跟着主角和镜头走。排在光照与路灯之后，读的是这一帧的日光色。</summary>
        private void TickSurface()
        {
            if (surface == null) return;
            GameCamera view = GameCamera.Instance;
            surface.Tick(player.transform.position, view == null ? null : view.renderCamera, story != null && story.Current.Has(SkyIslandStoryFlag.WindBeacon),
                lighting == null ? Vector4.zero : lighting.Rain);
        }

        private void DisposeSurface()
        {
            if (surface != null) surface.Dispose();
            surface = null;
        }

        private void BuildExtractionRings()
        {
            extractionRings = new SkyIslandExtractionRings(root.transform, exitMarker, bellExit,
                ExtractionRadius, groundMask);
            extractionRings.Apply(BellExitIfUnlocked() != null);
            extractionRings.AddBeaconRings(root.transform, windExit, starExit, ExtractionRadius, groundMask);
            extractionRings.ApplyBeacons(WindExitIfUnlocked() != null, StarExitIfUnlocked() != null);
        }
    }
}
