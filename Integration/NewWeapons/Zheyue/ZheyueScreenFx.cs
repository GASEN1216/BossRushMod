// ============================================================================
// ZheyueScreenFx.cs - 折月的镜头与屏边：突进和飞行时镜头跟得软一点，收剑时四周暗下来
// ============================================================================
// 镜头：官方在 LateUpdate 里把镜头摆到人身上，再通知 OnCameraPosUpdate；只在突进、飞行那几秒订阅，把这一帧的位置改软，
// 追上了就退订，平时零开销。
// 屏边：压在官方 HUD 下面，只染场景；看不见时画布关掉，暂停和收起 HUD 时跟着收。
// ============================================================================

using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class ZheyueScreenFx : MonoBehaviour
    {
        private const float Snap = 24f;

        private Canvas canvas;
        private Image edge;
        private float alpha, alphaTo, alphaRate;

        private bool riding, listening;
        private float soft, keepUntil;
        private Vector3 at, speed;

        internal static ZheyueScreenFx Create(Transform parent)
        {
            GameObject go = new GameObject("Zheyue_Screen");
            go.transform.SetParent(parent, false);
            return go.AddComponent<ZheyueScreenFx>();
        }

        internal void Dispose()
        {
            Listen(false);
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = null;
            if (this != null) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            Listen(false);
            if (canvas != null) Destroy(canvas.gameObject);
        }

        /// <summary>四周暗到几成，用多久。</summary>
        internal void Dim(float to, float seconds)
        {
            alphaTo = to;
            alphaRate = Mathf.Abs(to - alpha) / Mathf.Max(0.02f, seconds);
            if (canvas != null || to <= 0f) return;
            canvas = BossRushUI.CreateCanvasRoot("BossRush_ZheyueDim", BossRushUILayers.ScreenAmbience, false);
            if (canvas == null) return;
            edge = RandomEventFx.CreateScreenVignette(canvas.transform, ZheyueConfig.Ink);
            canvas.enabled = false;
        }

        /// <summary>镜头跟得多软（秒）。0 是收尾：追上就放手。keep 大于 0 时再软那么久才收。</summary>
        internal void Glide(float smooth, float keep = 0f)
        {
            riding = smooth > 0f && keep <= 0f;
            if (smooth > 0f) soft = smooth;
            keepUntil = Time.time + keep;
            if (smooth > 0f) Listen(true);
        }

        private void Listen(bool on)
        {
            if (listening == on) return;
            listening = on;
            if (on)
            {
                GameCamera camera = GameCamera.Instance;
                at = camera != null ? camera.transform.position : Vector3.zero;
                speed = Vector3.zero;
                GameCamera.OnCameraPosUpdate += Follow;
            }
            else GameCamera.OnCameraPosUpdate -= Follow;
        }

        private void Follow(GameCamera camera, CharacterMainControl target)
        {
            if (camera == null || Time.deltaTime <= 0f) { if (camera != null) camera.transform.position = at; return; }
            if (!riding && Time.time >= keepUntil) soft = Mathf.MoveTowards(soft, 0.005f, Time.deltaTime * 0.35f);   // 收尾时越跟越紧，人跑着也追得上
            Vector3 want = camera.transform.position;
            float far = (want - at).sqrMagnitude;
            if (far > Snap * Snap) at = want;   // 传送、切图：别拖着镜头飞过去
            else at = Vector3.SmoothDamp(at, want, ref speed, soft);
            if (!riding && Time.time >= keepUntil && (want - at).sqrMagnitude < 0.0025f)
            {
                Listen(false);
                return;
            }
            camera.transform.position = at;
        }

        private void LateUpdate()
        {
            if (canvas == null) return;
            alpha = Mathf.MoveTowards(alpha, alphaTo, alphaRate * Time.deltaTime);
            bool visible = alpha > 0.004f && !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            if (canvas.enabled != visible) canvas.enabled = visible;
            if (visible && edge != null) edge.color = new Color(ZheyueConfig.Ink.r, ZheyueConfig.Ink.g, ZheyueConfig.Ink.b, alpha);
        }
    }
}
