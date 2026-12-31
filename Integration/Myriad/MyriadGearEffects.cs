using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BossRush
{
    // 鼓印、墨线和粉笔都是干笔画在地上的。跟着脚下那块地板走，淡进淡出，收掉时带走自己的网格。
    internal sealed class MyriadGearMark : MonoBehaviour
    {
        private const float Appear = .16f, Vanish = .45f;
        private static readonly Rect Brush = new Rect(.17f, .42f, .58f, .175f);
        private readonly List<BossRushGroundSheet> sheets = new List<BossRushGroundSheet>(3);
        private readonly List<Color> inks = new List<Color>(3);
        private float born, ends, shown;
        private bool breathes;

        internal static MyriadGearMark On(Transform root, float seconds, bool breathes)
        {
            var mark = root.gameObject.AddComponent<MyriadGearMark>();
            mark.born = Time.time;
            mark.ends = Time.time + seconds;
            mark.breathes = breathes;
            return mark;
        }

        private BossRushGroundSheet Sheet(string name, BossRushFxBlend blend, Color ink, int strips, int rows)
        {
            var sheet = BossRushInkLane.Painted(transform, name, BestiaryFxTex.BrushDryStroke, blend, strips, rows, 3, 41 + sheets.Count, Brush);
            sheets.Add(sheet);
            inks.Add(ink);
            return sheet;
        }

        // 内外两圈就是打得着的边。笔触一正一反接着走，首尾合得上。
        internal void Ring(string name, BossRushFxBlend blend, Color ink, float inner, float outer)
        {
            const int rows = 73;
            var sheet = Sheet(name, blend, ink, 1, rows);
            for (int i = 0; i < rows; i++)
            {
                float a = i * Mathf.PI * 2f / (rows - 1f), along = Mathf.PingPong(i * 6f / (rows - 1f), 1f);
                Vector3 spoke = transform.right * Mathf.Cos(a) + transform.forward * Mathf.Sin(a);
                for (int c = 0; c < 3; c++)
                {
                    sheet.Points[i * 3 + c] = transform.position + spoke * Mathf.Lerp(inner, outer, c * .5f);
                    sheet.Uv[i * 3 + c].x = Brush.x + Brush.width * along;
                }
            }
            Lay(sheet);
        }

        internal void Lines(string name, BossRushFxBlend blend, Color ink, float width, params Vector3[] ends)
        {
            const int rows = 9;
            var sheet = Sheet(name, blend, ink, ends.Length / 2, rows);
            for (int s = 0; s < ends.Length / 2; s++)
            {
                Vector3 from = transform.TransformPoint(ends[2 * s]), to = transform.TransformPoint(ends[2 * s + 1]);
                Vector3 side = Vector3.Cross(transform.up, (to - from).normalized) * (width * .5f);
                for (int i = 0; i < rows * 3; i++)
                    sheet.Points[s * rows * 3 + i] = Vector3.Lerp(from, to, i / 3 / (rows - 1f)) + side * (i % 3 - 1f);
            }
            Lay(sheet);
        }

        private static void Lay(BossRushGroundSheet sheet)
        {
            sheet.Reshape();
            sheet.Fill(Color.clear);
            sheet.Shown = true;
        }

        private void Update()
        {
            float now = Time.time;
            float alpha = Mathf.SmoothStep(0, 1, (now - born) / Appear) * Mathf.SmoothStep(0, 1, (ends - now) / Vanish);
            if (breathes) alpha *= .87f + .13f * Mathf.Sin((now - born) * 5.1f);
            if (alpha == shown)
            {
                // 粉笔印画完就不再改，留到离场。
                if (float.IsPositiveInfinity(ends) && now > born + Appear) enabled = false;
                return;
            }
            shown = alpha;
            for (int i = 0; i < sheets.Count; i++)
            {
                var ink = inks[i].linear;
                ink.a *= alpha;
                sheets[i].Fill(ink);
            }
        }

        private void OnDestroy()
        {
            foreach (var sheet in sheets) sheet.Dispose();
            sheets.Clear();
        }
    }

    // 万间以外也能装备。实际触发时才借包，短特效收尽就停 Tick，换图走道具原本的清理路径。
    internal sealed class MyriadGearEffects : MonoBehaviour
    {
        internal MyriadEffects Effects;

        private void Update()
        {
            if (Effects == null) { enabled = false; return; }
            Effects.Tick();
            if (Effects.Count == 0) enabled = false;
        }

        internal void Release()
        {
            enabled = false;
            Effects?.Dispose();
            Effects = null;
        }

        private void OnDestroy() { Release(); }
    }

    internal sealed class MyriadGearClock : MonoBehaviour { }

    internal static partial class MyriadItemRuntime
    {
        private static MyriadGearEffects gearFx;
        private static bool unavailable;

        static partial void ClearGearFx()
        {
            unavailable = false;
            if (gearFx)
            {
                gearFx.Release();
                UnityEngine.Object.Destroy(gearFx.gameObject);
            }
            gearFx = null;
        }

        private static MyriadEffects GearEffects()
        {
            if (unavailable || !player || SceneLoader.IsSceneLoading) return null;
            if (gearFx) gearFx.enabled = true;
            if (MyriadEffects.Active != null) return MyriadEffects.Active;
            if (!File.Exists(BossRushPacks.AssetPath(MyriadEffects.BundlePath)))
            {
                unavailable = true;
                return null;
            }
            if (!gearFx) gearFx = new GameObject("MyriadGearEffects").AddComponent<MyriadGearEffects>();
            gearFx.Effects = new MyriadEffects(gearFx.transform);
            return gearFx.Effects;
        }

        // 在真实弹道投影的两边各向画面内收半个亮核，避免最后一帧弹丸已经飞到画外。
        private static Vector3 PinToScreen(Camera camera, Vector3 at)
        {
            if (MyriadView.EyeLevel(camera)) return at;
            Vector3 uv = camera.WorldToViewportPoint(at);
            uv.x = Mathf.Clamp(uv.x, .018f, .982f);
            uv.y = Mathf.Clamp(uv.y, .026f, .974f);
            return camera.ViewportToWorldPoint(uv);
        }

        static partial void GearSeam(Vector3 exit, Vector3 entry)
        {
            try
            {
                var camera = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
                if (!camera) return;
                GearEffects()?.Seam(null, PinToScreen(camera, exit), PinToScreen(camera, entry), false, .22f);
            }
            catch (Exception e) { NoGearFx(e); }
        }

        static partial void GearSeal(int id, Vector3 position, float radius, float seconds)
        {
            try
            {
                var kind = id == BossRushItemIds.MyriadFinalBeat ? MyriadSeal.Mallet : MyriadSeal.Swap;
                GearEffects()?.Seal(kind, null, position, radius, seconds);
            }
            catch (Exception e) { NoGearFx(e); }
        }

        static partial void GearSpark(bool paper, Vector3 at, Vector3 axis)
        {
            try
            {
                var effects = GearEffects();
                if (paper) effects?.Scraps(at, axis);
                else effects?.Bead(at);
            }
            catch (Exception e) { NoGearFx(e); }
        }

        private static void NoGearFx(Exception e)
        {
            ClearGearFx();
            unavailable = true;
            ModBehaviour.DevLog("[Myriad] Gear FX " + e.Message);
        }
    }
}
