using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 摄像臂在 LateUpdate 中收尾。角色翻滚和拉镜时也以本帧胸口投影扣出亮圈。
    [DefaultExecutionOrder(19000)]
    internal sealed class MyriadDarkVisibility : MonoBehaviour
    {
        internal MyriadDarkness owner;
        private void LateUpdate()
        {
            var canvas = owner.Canvas;
            bool visible = !BossRushUI.IsOfficialHudHidden() && !BossRushUI.IsGamePaused();
            canvas.enabled = visible;
            if (visible) owner.Align();
        }
    }

    // 遮罩压在血条、准星、交互和撤离计时之下。短句另走字幕层，不被官方界面盖住。
    internal sealed class MyriadDarkness : IDisposable
    {
        private readonly Canvas canvas;
        private readonly RawImage wash;
        private readonly MyriadCaption words;
        private readonly TextMeshProUGUI line;
        private Texture2D soot;
        private float radius, opacity, leaving, lean;
        private Vector3 beside;
        internal Canvas Canvas { get { return canvas; } }
        internal float Radius { get { return radius; } }
        internal bool Speaking { get { return words.Speaking; } }

        internal MyriadDarkness()
        {
            canvas = BossRushUI.CreateCanvasRoot("MyriadDarkness", BossRushUILayers.ScreenAmbience, false);
            canvas.gameObject.AddComponent<MyriadDarkVisibility>().owner=this;
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.interactable = group.blocksRaycasts = false;
            wash = new GameObject("Wick", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            wash.transform.SetParent(canvas.transform, false);
            wash.rectTransform.anchorMin = Vector2.zero;
            wash.rectTransform.anchorMax = Vector2.one;
            wash.rectTransform.offsetMin = wash.rectTransform.offsetMax = Vector2.zero;
            wash.raycastTarget = false;
            wash.enabled = false;
            canvas.gameObject.SetActive(false);
            words = new MyriadCaption("MyriadWhisper");
            line = words.Line;
        }

        // 0.32 是半影中点。夹取的纹理边缘完全不透明，避免超宽屏拉出亮角。
        private static Texture2D Vignette()
        {
            const int n = 256;
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; ++y)
                for (int x = 0; x < n; ++x)
                {
                    float u = (x + .5f) / n, v = (y + .5f) / n;
                    float r = Mathf.Sqrt((u-.5f)*(u-.5f)+(v-.5f)*(v-.5f));
                    float grain = Mathf.PerlinNoise(u*14, v*14) - .5f;
                    float veil = Mathf.SmoothStep(0, 1, (r + grain*.034f - .208f) / .224f);
                    pixels[x+y*n] = new Color32(1, 3, 7, (byte)Mathf.RoundToInt(veil*255));
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
                { name = "MyriadWick", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        internal void Align()
        {
            if (opacity <= 0) return;
            if (leaving > 0)
            {
                // 被打断时灯也不是一下跳亮，用四分之一秒收回去。
                leaving -= Time.deltaTime;
                if (leaving <= 0) { opacity = 0; canvas.gameObject.SetActive(false); return; }
                wash.color = new Color(1, 1, 1, opacity * Mathf.SmoothStep(0, 1, leaving / .25f));
            }
            var who = CharacterMainControl.Main;
            var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if (!cam || !who) { wash.enabled = false; return; }
            if (MyriadView.EyeLevel(cam) && cam.pixelWidth > 0)
            {
                // 第一人称看不见自己，灯就提在手上：以画面正中为圆心，照样留一圈亮。
                float half = .32f * radius / 5.5f, wide = .32f / half, high = wide * cam.pixelHeight / cam.pixelWidth;
                Vector3 mid = new Vector3(.5f, .5f, 1), other = lean > 0 ? cam.WorldToViewportPoint(beside + Vector3.up * .75f) : mid;
                if (other.z > 0) mid = Vector3.Lerp(mid, other, lean);
                wash.uvRect = new Rect(.5f - mid.x*wide, .5f - mid.y*high, wide, high);
                wash.enabled = true;
                return;
            }
            var chest = Vector3.Lerp(who.transform.position, beside, lean) + Vector3.up * .75f;
            var c = cam.WorldToViewportPoint(chest);
            var edge = cam.WorldToViewportPoint(chest + cam.transform.right * radius);
            if (c.z <= 0 || edge.x <= c.x || cam.pixelWidth < 1) { wash.enabled = false; return; }
            float kx = .32f / (edge.x - c.x), ky = kx * cam.pixelHeight / cam.pixelWidth;
            wash.uvRect = new Rect(.5f - c.x*kx, .5f - c.y*ky, kx, ky);
            wash.enabled = true;
        }

        // 暗角图在进场幕布后先画好，头一回关灯才不会顿一下。
        internal void Preheat() { if (!soot) wash.texture = soot = Vignette(); }

        /// <summary>灯圈往旁边那个人挪过去几成。0 是只照着你。</summary>
        internal void Lean(Vector3 at, float share) { beside = at; lean = share; }

        internal void Mask(float metres, float strength)
        {
            radius = metres;
            opacity = strength;
            leaving = 0;
            if (strength <= 0) { wash.enabled = false; return; }
            Preheat();
            wash.color = new Color(1, 1, 1, strength);
            if (!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
        }

        internal void Say(string text)
        {
            words.Rest(MyriadCaption.Perch);
            words.Say(text, MyriadCaption.Reading(text));
        }

        // 孤灯短句固定一秒半。保留渐显，避开奔跑时偏到画面上半部的角色和血条。
        internal void Murmur(string text)
        {
            words.Rest(.79f);
            words.Say(text, 1.5f);
        }

        // 只闪一下，不淡入淡出。看清了就没了。
        internal void Flash(string text, float seconds, bool nearTop = false)
        {
            words.Rest(nearTop ? .79f : MyriadCaption.Perch);
            words.Say(text, seconds, true);
        }

        internal void Hush() { words.Clear(); }

        // 只调整这一句，避开玩家画面里的手指和纸窗，后续短句仍在原位。
        internal void ClearSightline(Vector3 palm)
        {
            var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if (!cam) return;
            float v = cam.WorldToViewportPoint(palm).y;
            // 角色上方还要留给头肩和血条。纸窗邻近原字幕高度时，改用其另一侧。
            words.Rest(Mathf.Abs(v-.78f)>.086f ? .78f : (v < .83f ? .92f : .736f));
        }

        internal void Clear(bool immediate)
        {
            words.Clear();
            lean = 0;
            // 复明瞬间要露出门框里的残影。切减晕时也不能把旧黑度带到新模式。
            // 回基地时，场景可能已经卸掉了遮罩的原生组件。
            if (immediate || !canvas || !wash || !canvas.enabled)
            {
                opacity = leaving = 0;
                if (wash) wash.enabled = false;
                if (canvas) canvas.gameObject.SetActive(false);
            }
            else if (opacity > 0 && leaving <= 0) leaving = .25f;
        }

        public void Dispose()
        {
            words.Dispose();
            if (canvas) { canvas.gameObject.SetActive(false); Object.Destroy(canvas.gameObject); }
            if (soot) Object.Destroy(soot);
        }
    }

    // 一格纸受光，背光压在手影与纸晕之下，不点亮整面窗，也不触碰熄灯状态。
    internal sealed class MyriadHandLight : IDisposable
    {
        private readonly BossRushGroundSheet sheet;
        private readonly float[] veil;

        internal MyriadHandLight(Transform pane, Vector3 center, Vector3 normal, float width, float height)
        {
            const int rows = 27, cols = 21;
            sheet = new BossRushGroundSheet(pane, "MyriadPaperGlow",
                BossRushFxMaterials.Get(BossRushFxBlend.Additive, Texture2D.whiteTexture), 1, rows, cols, 62);
            veil = new float[rows*cols];
            var across = Vector3.Cross(Vector3.up, normal);
            for (int y=0; y<rows; ++y)
                for (int x=0; x<cols; ++x)
                {
                    int i = y*cols+x;
                    float u = x*2f/(cols-1)-1f, v = y*2f/(rows-1)-1f;
                    sheet.Points[i] = center + across*(u*width*.5f) + Vector3.up*(v*height*.5f);
                    // 侧上方漏下一格月光，保留纸纤维。靠窗框先暗，最亮的一缕从指缝挤出来。
                    float fibre = Mathf.PerlinNoise(x*.77f,y*.21f);
                    float incidence = u-.18f*v;
                    float beam = Mathf.Clamp01(1f-.43f*incidence*incidence-.37f*(v-.18f)*(v-.18f));
                    float edge = Mathf.SmoothStep(0,1,(1-Mathf.Max(Mathf.Abs(u),Mathf.Abs(v)))*7f);
                    veil[i] = edge * (.60f+.4f*beam) * (.81f+.29f*fibre);
                    sheet.Tints[i] = Color.Lerp(new Color(.118f,.21f,.30f),new Color(.76f,.87f,.91f),beam);
                }
            sheet.Reshape();
            Tick(1.38f);
            sheet.Shown = true;
        }

        internal void Tick(float remaining)
        {
            float age = 1.38f - remaining;
            float light = (.87f+.13f*Mathf.Exp(-age*7f))*Mathf.SmoothStep(0f,1f,remaining/.32f);
            for (int i=0; i<veil.Length; ++i) sheet.Tints[i].a = light*veil[i];
            sheet.Recolor();
        }

        public void Dispose() { sheet.Shown = false; sheet.Dispose(); }
    }

    // 一批顶点共用全局白贴图，每枚脚印由掌心、湿边和透明外沿构成，走到头就复用最旧的。
    internal sealed class MyriadWetPrints : IDisposable
    {
        private const int Count = 10;
        private readonly BossRushGroundSheet sheet;
        private readonly float[] fade = new float[Count];
        private readonly float[] edge = new float[Count * (MyriadHomeMarks.Web.Length+1)];
        private int step;

        internal MyriadWetPrints(Transform root)
        {
            sheet = new BossRushGroundSheet(root, "MyriadWetPrints",
                BossRushFxMaterials.Get(BossRushFxBlend.Alpha, Texture2D.whiteTexture),
                Count, 4, MyriadHomeMarks.Web.Length + 1, 58);
        }

        internal void Leave(Vector3 foot, Vector3 forward)
        {
            int slot = step++ % Count, first = slot * sheet.Cols * sheet.Rows;
            float side = (slot & 1) == 0 ? 1 : -1;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            var turn = Quaternion.LookRotation(forward) * Quaternion.Euler(0, side * 13, 0);
            foot += right * (side*.095f) + Vector3.up*.018f;
            var web = MyriadHomeMarks.Web;
            for (int i = 0; i <= web.Length; ++i)
            {
                var v = web[i % web.Length];
                // 俯视下趾缝只有几像素。保留鸭掌母版，向掌心收两处趾根，水光只接在迎光侧。
                float gap = Mathf.Abs(v.x);
                if (v.y > 0 && gap >= 20f && gap < 45f) v.y *= gap<31f ? .59f : .79f;
                var delta = turn * new Vector3(v.x*side, 0, v.y) * .00243f;
                sheet.Points[first+i] = foot;
                sheet.Points[first+i+sheet.Cols] = foot + delta*.67f;
                sheet.Points[first+i+2*sheet.Cols] = foot + delta*.9f;
                sheet.Points[first+i+3*sheet.Cols] = foot + delta*1.07f;
                edge[slot*sheet.Cols+i] = Mathf.Clamp01(.17f+(delta.z-delta.x*.6f)*5.3f);
            }
            fade[slot] = Time.time + 2.1f;
            sheet.Reshape();
            sheet.Shown = true;
        }

        internal void Tick()
        {
            if (!sheet.Shown) return;
            bool wet = false;
            for (int k = 0; k < Count; ++k)
            {
                float a = Mathf.SmoothStep(0, 1, (fade[k] - Time.time) / 1.25f);
                wet |= a > 0;
                var center = new Color(.006f,.009f,.014f,.88f*a);
                var palm = new Color(.014f,.024f,.031f,.87f*a);
                float gloss = Mathf.Clamp01((fade[k]-Time.time)*.6f);
                int first = k*sheet.Cols*sheet.Rows;
                for (int i = 0; i < sheet.Cols; ++i)
                {
                    float light = edge[k*sheet.Cols+i]*gloss;
                    sheet.Tints[first+i] = center;
                    sheet.Tints[first+i+sheet.Cols] = palm;
                    sheet.Tints[first+i+2*sheet.Cols] = new Color(.029f+.24f*light,
                        .043f+.31f*light,.055f+.33f*light,.82f*a);
                }
            }
            if (wet) sheet.Recolor();
            else sheet.Shown = false;
        }

        public void Dispose() { sheet.Shown = false; sheet.Dispose(); }
    }
}
