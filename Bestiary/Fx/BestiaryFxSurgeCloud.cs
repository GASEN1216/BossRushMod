// ============================================================================
// BestiaryFxSurgeCloud.cs - 百兽志特效库：岚潮后天边常驻的一小团云光（FX-B2；计划 6.13「岚潮外溢」同一行的后半句）
// ============================================================================
// 岚潮外溢那一下的天边辉光（BestiaryFxSurgeSky）演完就没了；之后的每一趟出击，天边都留着一小团被岚潮染过的云——
//   提醒玩家「世界已经不一样了」，但不抢戏。
// 三行：看到屏幕上沿偏右（岚潮辉光出现过的那块天）一小团暖灰的云，云底透出一点鎏金的光，九秒一次慢慢明暗；
//   起：开图后 4 秒淡入；承：常驻（9 秒一次正弦呼吸）；收：离图 / 回基地 2 秒淡出后自毁；暖灰、鎏金，约占屏宽三分之一、只露下半团。
// 为什么是屏幕层而不是世界里的粒子：鸭科夫是俯视镜头，一屏只看得到约 28×20 米地面，看不到天和地平线，摆在世界里的云谁也看不见；
//   做法照岚潮辉光：共用软圆精灵拉成扁椭圆、圆心在画面之外，ScreenAmbience 层（压在官方 HUD 画布之下、只染场景）。
// 预算：0 颗粒子、不带灯、不出声；每帧经官方 HUD 显隐与暂停双门（登记 PersistentHudVisibilityGuard），零分配。
// 读点：只认 StormSurgeState.AfterFlip（开图快照）。StormSurgeRuntime.Tick 每秒一行调 Sync（出击里且岚潮后才要）；同时只有一份。
// ============================================================================

using System;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed class BestiaryFxSurgeCloud : MonoBehaviour
    {
        internal const float FadeInSeconds = 4f, FadeOutSeconds = 2f, BreathSeconds = 9f;
        internal const float GlowLow = 0.08f, GlowHigh = 0.13f, CloudAlpha = 0.12f;

        /// <summary>云底透出来的光：鎏金往宣纸米提一点（和岚潮辉光同色）。</summary>
        private static readonly Color GlowColor = new Color(0.93f, 0.78f, 0.50f, 1f);
        /// <summary>云：暖灰。</summary>
        private static readonly Color CloudColor = new Color(0.55f, 0.52f, 0.47f, 1f);

        private static BestiaryFxSurgeCloud current;

        /// <summary>读数（全自动验收 / F3）：建过几份、这一刻在不在（淡出中不算）。</summary>
        internal static int Built;
        internal static bool Active { get { return current != null && current.fadeFrom < 0f; } }
        internal static BestiaryFxSurgeCloud Current { get { return current; } }

        private Canvas canvas;
        private Image glow, cloud;
        private float age;
        private float fadeFrom = -1f;
        private float fadeStartLevel = 1f;
        private float level;

        /// <summary>读数：这一刻的光浓度（0..GlowHigh）。</summary>
        internal float GlowAlpha { get { return glow != null ? glow.color.a : 0f; } }
        internal bool Fading { get { return fadeFrom >= 0f; } }

        /// <summary>
        /// StormSurgeRuntime.Tick 每秒调：want 为真（出击里、岚潮后）且场上没有就建一份；为假就让场上那份淡出。
        /// 拿不到软圆精灵就不建（不退回平涂）。
        /// </summary>
        internal static void Sync(bool want)
        {
            if (want)
            {
                if (current == null || current.fadeFrom >= 0f) Show();
            }
            else if (current != null) current.FadeOut();
        }

        private static void Show()
        {
            Canvas root = null;
            try
            {
                Sprite sprite = BossRushFxKit.GetSoftCircleSprite();
                if (sprite == null) return;
                if (current != null) Destroy(current.gameObject);
                current = null;
                root = BossRushUI.CreateCanvasRoot("BossRush_BestiarySurgeCloud", BossRushUILayers.ScreenAmbience, false);
                if (root == null) return;
                // 光在下、云在上：云的圆心比光略高略靠右，云底一圈露出光，像云后面透出来的。
                Image under = Ellipse(root.transform, "Glow", sprite, GlowColor, new Vector2(0.58f, 0.86f), new Vector2(1.08f, 1.2f));
                Image body = Ellipse(root.transform, "Cloud", sprite, CloudColor, new Vector2(0.66f, 0.91f), new Vector2(1.04f, 1.19f));
                BestiaryFxSurgeCloud fx = root.gameObject.AddComponent<BestiaryFxSurgeCloud>();
                fx.canvas = root;
                fx.glow = under;
                fx.cloud = body;
                current = fx;
                Built++;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("岚潮后天边云光", e);
                if (root != null) Destroy(root.gameObject);
            }
        }

        private static Image Ellipse(Transform parent, string name, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.raycastTarget = false;
            image.color = new Color(color.r, color.g, color.b, 0f);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return image;
        }

        /// <summary>离图 / 回基地：从这一刻的浓度淡出，淡完自毁（重复调用只算第一次）。</summary>
        internal void FadeOut()
        {
            if (fadeFrom >= 0f) return;
            fadeFrom = age;
            fadeStartLevel = level;
        }

        private void LateUpdate()
        {
            if (canvas == null || glow == null || cloud == null) { Destroy(gameObject); return; }
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            canvas.enabled = visible;
            if (!visible) return;
            try
            {
                age += Time.deltaTime;
                if (fadeFrom >= 0f)
                {
                    float k = Mathf.Clamp01((age - fadeFrom) / FadeOutSeconds);
                    level = fadeStartLevel * (1f - BossRushUI.SmoothStep(k));
                    if (k >= 1f) { Destroy(gameObject); return; }
                }
                else level = BossRushUI.SmoothStep(Mathf.Clamp01(age / FadeInSeconds));
                float wave = (Mathf.Sin(age * (Mathf.PI * 2f) / BreathSeconds) + 1f) * 0.5f;
                Color g = glow.color;
                g.a = Mathf.Lerp(GlowLow, GlowHigh, wave) * level;
                glow.color = g;
                Color c = cloud.color;
                c.a = CloudAlpha * level;
                cloud.color = c;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("岚潮后天边云光", e);
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(current, this)) current = null;
        }

        /// <summary>模块销毁（经 BestiaryAbilityFx.ResetFxB2Caches）：场上那份销毁、读数归零。</summary>
        internal static void ResetStaticCaches()
        {
            if (current != null) Destroy(current.gameObject);
            current = null;
            Built = 0;
        }
    }
}
