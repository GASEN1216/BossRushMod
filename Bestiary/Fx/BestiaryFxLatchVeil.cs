// ============================================================================
// BestiaryFxLatchVeil.cs - 百兽志特效库：吸附时糊在脸上的那一团墨（P11，登记表 fx 的 affix_latch）
// ============================================================================
// 吸附词条（BestiaryEcologyMechanics*）咬住主角时，从一侧屏幕边往里洇开一片墨，挡住 Chance 那么宽（夹在 10%–50%，
//   判据 BestiaryMechanicJudge.VeilFraction）；翻滚甩掉或吸附到点、咬它的倒下 / 被收回时当场撤掉（Close 立即销毁，不拖尾）。
// 画布走共享库 BossRushUI.CreateCanvasRoot 的 ScreenAmbience 层（压在官方 HUD 画布之下，只挡场景、不挡血条与快捷栏，
//   同赤月夜暗角 BestiaryFxRedMoonSky），不可交互、点击穿透；墨色用共享 token BossRushInkColors.InkWash，
//   边缘是共享墨晕贴图 BossRushInkSkin.GetBlotSprite（不规则洇开的边，不是一条直线）。
// 起：0.2 秒洇开（SmoothStep）；承：一直挂着，墨边 2.4 秒一次轻轻起伏（只用正弦）；收：立即销毁。
// 常驻全屏层：每帧经官方 HUD 显隐与暂停双门（登记 PersistentHudVisibilityGuard）。不碰角色、不出粒子与灯。
// ============================================================================

using System;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class BestiaryFxLatchVeil : MonoBehaviour
    {
        internal const float SpreadSeconds = 0.2f, BreathSeconds = 2.4f, WashAlpha = 0.86f, EdgeWidth = 0.16f;

        private Canvas canvas;
        private RectTransform wash, edge;
        private Image washImage, edgeImage;
        private float fraction, age;
        private bool fromLeft;

        /// <summary>读数（全自动验收 / F3）：挡住的比例与这一刻的浓度。</summary>
        internal float Fraction { get { return fraction; } }
        internal float Alpha { get { return washImage != null ? washImage.color.a : 0f; } }

        /// <summary>挂一片墨：fraction 是挡住的屏幕宽度比例，fromLeft 决定从哪一侧洇进来。建不出来返回 null。</summary>
        internal static BestiaryFxLatchVeil Show(float fraction, bool fromLeft)
        {
            Canvas canvas = null;
            try
            {
                canvas = BossRushUI.CreateCanvasRoot("BossRush_BestiaryLatchVeil", BossRushUILayers.ScreenAmbience, false);
                if (canvas == null) return null;
                BestiaryFxLatchVeil veil = canvas.gameObject.AddComponent<BestiaryFxLatchVeil>();
                veil.canvas = canvas;
                veil.fraction = Mathf.Clamp01(fraction);
                veil.fromLeft = fromLeft;
                veil.Build();
                veil.Apply(0f);
                return veil;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("吸附遮挡", e);
                if (canvas != null) Destroy(canvas.gameObject);
                return null;
            }
        }

        private void Build()
        {
            Vector2 pivot = fromLeft ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            Vector2 side = fromLeft ? Vector2.zero : new Vector2(1f, 0f);
            GameObject washGo = ZombieModeUIHelper.CreateRect("Wash", canvas.transform, side, new Vector2(side.x, 1f), Vector2.zero, Vector2.zero, pivot);
            wash = (RectTransform)washGo.transform;
            washImage = washGo.AddComponent<Image>();
            washImage.color = Tint(0f);
            washImage.raycastTarget = false;
            GameObject edgeGo = ZombieModeUIHelper.CreateRect("Edge", canvas.transform, side, new Vector2(side.x, 1f), Vector2.zero, Vector2.zero,
                new Vector2(0.5f, 0.5f));
            edge = (RectTransform)edgeGo.transform;
            edgeImage = edgeGo.AddComponent<Image>();
            edgeImage.sprite = BossRushInkSkin.GetBlotSprite();
            edgeImage.preserveAspect = false;
            edgeImage.color = Tint(0f);
            edgeImage.raycastTarget = false;
        }

        /// <summary>撤掉（翻滚甩掉、到点、咬它的没了、出图）：当场销毁。幂等。</summary>
        internal void Close()
        {
            if (this == null) return;
            Destroy(gameObject);
        }

        private void LateUpdate()
        {
            if (canvas == null || washImage == null) { Destroy(gameObject); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            canvas.enabled = visible;
            if (!visible) return;
            try
            {
                age += Time.deltaTime;
                Apply(age);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("吸附遮挡", e);
                Destroy(gameObject);
            }
        }

        /// <summary>按时间摆：墨面宽到 fraction（起），墨边在交界处轻轻起伏（承）。</summary>
        private void Apply(float t)
        {
            float spread = BossRushUI.SmoothStep(Mathf.Clamp01(t / SpreadSeconds));
            float wave = Mathf.Sin(t * (Mathf.PI * 2f) / BreathSeconds) * 0.012f;
            float reach = Mathf.Max(0f, fraction * spread + wave * spread);
            float dir = fromLeft ? 1f : -1f;
            float sideX = fromLeft ? 0f : 1f;
            float inner = Mathf.Max(0f, reach - EdgeWidth * 0.35f);
            wash.anchorMin = new Vector2(fromLeft ? 0f : 1f - inner, 0f);
            wash.anchorMax = new Vector2(fromLeft ? inner : 1f, 1f);
            wash.offsetMin = Vector2.zero;
            wash.offsetMax = Vector2.zero;
            float centre = sideX + dir * reach;
            edge.anchorMin = new Vector2(centre - EdgeWidth * 0.5f, -0.08f);
            edge.anchorMax = new Vector2(centre + EdgeWidth * 0.5f, 1.08f);
            edge.offsetMin = Vector2.zero;
            edge.offsetMax = Vector2.zero;
            washImage.color = Tint(WashAlpha * spread);
            edgeImage.color = Tint(WashAlpha * spread);
        }

        private static Color Tint(float alpha)
        {
            Color c = BossRushInkColors.InkWash;
            c.a = alpha;
            return c;
        }
    }
}
