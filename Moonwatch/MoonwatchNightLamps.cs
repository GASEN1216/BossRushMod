using System;
using System.Collections.Generic;
using UnityEngine;
using Body = BossRush.MoonwatchNightLampTable.Body;
using Row = BossRush.MoonwatchNightLampTable.Row;

namespace BossRush
{
    /// <summary>
    /// 主图夜灯：把包里各只摆了一件的灯具沿坝顶、公路和街巷立起来，天黑时灯头发亮，光交给 <see cref="MoonwatchLamps"/> 的灯池。
    /// 模型共用包里的网格，只多一份会随昼夜改自发光的材质；立杆都在人本来就站不进去的格子里，另带一根细碰撞挡子弹。
    /// 坝顶那排要合上主闸才亮，跟着逐杆送电从开关站那头一盏盏亮过去。
    /// </summary>
    internal sealed class MoonwatchNightLamps : IDisposable
    {
        internal sealed class Lamp
        {
            internal Vector3 Light;
            internal Color Rgb;
            internal float Radius, Glow;
            internal bool Powered;
            /// <summary>第几盏夜游灯，不是就 -1。没拧上的夜里也不亮。</summary>
            internal int TourAt = -1;
            /// <summary>坝顶那排由西往东第几盏，不是就 -1。</summary>
            internal int CrestAt = -1;
            internal Renderer[] Bulbs;
        }

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        /// <summary>天擦黑开始亮、天亮前熄，各过渡半小时（游戏内钟点）。</summary>
        private const float Dusk = 18f, Dawn = 5.5f, Fade = .5f;

        /// <summary>老板娘惦记的五盏：停业以后没人点，委托「夜游灯」里一盏盏拧亮（位置同 MoonwatchNightLampTable）。</summary>
        internal static readonly Vector3[] Tour =
        {
            new Vector3(323.12f, 9.5f, -188.88f), new Vector3(375.38f, 9.5f, -188.62f), new Vector3(398.62f, 9.5f, -161.38f),
            new Vector3(340.88f, 9.5f, -222.38f), new Vector3(397.12f, 9.5f, -267.12f)
        };

        private readonly List<Lamp> lamps = new List<Lamp>();
        private Mesh rack;
        private Material wood;
        private readonly GameObject root;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private bool disposed;

        /// <summary>坝顶那排灯的盏数；压暗后多久没人再喂就自己恢复（秒）。</summary>
        internal const int Crest = 8;
        private const float HushHold = 1f;
        private static MoonwatchNightLamps live;
        private readonly float[] hush = new float[Crest], hushUntil = new float[Crest];

        /// <summary>首领演出借用坝顶路灯：第 lamp 盏（0 最西、7 最东）暂时压到 level 成亮（0 灭、1 照常），要一直喂。
        /// 只会压暗，白天和没送电时本来就不亮；不在望月川时什么也不做。</summary>
        internal static void Hush(int lamp, float level)
        {
            if (live == null || lamp < 0 || lamp >= Crest) return;
            live.hush[lamp] = Mathf.Clamp01(level);
            live.hushUntil[lamp] = Time.time + HushHold;
        }

        internal List<Lamp> Lamps { get { return lamps; } }

        /// <summary>0 白天，1 夜里。岚君在场时天光定在白天，灯和月光也按白天算。</summary>
        internal static float Night(float hour)
        {
            if (StormLordWeather.Daylight) return 0f;
            if (hour >= 12f) return Mathf.Clamp01((hour - Dusk) / Fade);
            return Mathf.Clamp01((Dawn + Fade - hour) / Fade);
        }

        private static string Source(Body body)
        {
            switch (body)
            {
                case Body.Globe: return "Visual/VIS_CORE_props/VIS_Prop_p766";
                case Body.Pole: return "Visual/VIS_SW_props/VIS_Prop_p790";
                case Body.Lantern: return "Visual/VIS_W_props/VIS_Prop_p376";
                case Body.Moon: return "Visual/VIS_SE_props/VIS_Prop_p706";
                default: return null;
            }
        }

        /// <summary>灯头离地高度、照明半径和光色（线性 RGB）。改观感只改这里。</summary>
        internal static void Shape(Body body, out float height, out float radius, out Color rgb)
        {
            switch (body)
            {
                case Body.Globe: height = 2.2f; radius = 9.5f; rgb = new Color(1.25f, .98f, .62f); break;
                case Body.Pole: height = 2.1f; radius = 9.5f; rgb = new Color(1.3f, .78f, .34f); break;
                case Body.Lantern: height = 1.9f; radius = 5.5f; rgb = new Color(1.15f, .34f, .12f); break;
                case Body.Moon: height = 2.2f; radius = 6.5f; rgb = new Color(.85f, .95f, 1.1f); break;
                case Body.Flood: height = 0f; radius = 12f; rgb = new Color(1.05f, 1.1f, 1.2f); break;
                case Body.Sign: height = 0f; radius = 5f; rgb = new Color(.95f, .8f, .55f); break;
                case Body.Ember: height = 0f; radius = 3.5f; rgb = new Color(1.1f, .32f, .08f); break;
                default: height = 0f; radius = 5f; rgb = new Color(1.1f, .66f, .28f); break;
            }
        }

        internal MoonwatchNightLamps(Transform world)
        {
            root = new GameObject("MoonwatchNightLamps");
            root.transform.SetParent(world, false);
            var sources = new Dictionary<Body, Transform>();
            int crest = 0;
            foreach (Row row in MoonwatchNightLampTable.Rows)
            {
                float height, radius;
                Color rgb;
                Shape(row.Body, out height, out radius, out rgb);
                var lamp = new Lamp { Light = row.At + Vector3.up * height, Rgb = rgb, Radius = radius, Powered = row.Powered,
                    TourAt = Array.FindIndex(Tour, at => (at - row.At).sqrMagnitude < .01f),
                    CrestAt = row.Powered && row.Body == Body.Globe && crest < Crest ? crest++ : -1 };
                if (row.Stand)
                {
                    Transform source;
                    if (!sources.TryGetValue(row.Body, out source)) sources.Add(row.Body, source = world.Find(Source(row.Body)));
                    if (!source) { Debug.LogWarning("[Moonwatch] 缺少灯具模型 " + row.Body); continue; }
                    lamp.Bulbs = Stand(source, row);
                }
                lamps.Add(lamp);
            }
            live = this;
            ModBehaviour.DevLog("[Moonwatch] NIGHT_LAMPS " + lamps.Count);
        }

        private Renderer[] Stand(Transform source, Row row)
        {
            var post = new GameObject("NightLamp_" + row.Body) { layer = MoonwatchWorld.WallLayer };
            post.transform.SetParent(root.transform, false);
            var bulbs = new List<Renderer>();
            Bounds box = default(Bounds);
            bool any = false;
            foreach (var part in source.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (any) box.Encapsulate(part.bounds);
                else box = part.bounds;
                any = true;
            }
            var foot = new Vector3(box.center.x, box.min.y, box.center.z);
            // 灯笼原本挂在墙上，单独立在街边时给它一副木架，灯笼提到横杆底下。
            bool hung = row.Body == Body.Lantern;
            if (hung)
            {
                foot.y -= RackHeight - .12f - box.size.y;
                Rack(post, source);
            }
            foreach (var part in source.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = part.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                var copy = new GameObject(part.name) { layer = part.gameObject.layer };
                copy.transform.SetParent(post.transform, false);
                copy.transform.localPosition = part.transform.position - foot;
                copy.transform.localRotation = part.transform.rotation;
                copy.transform.localScale = part.transform.lossyScale;
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = copy.AddComponent<MeshRenderer>();
                var materials = part.sharedMaterials;
                bool glows = false;
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && materials[i].HasProperty(EmissionId) && materials[i].GetColor(EmissionId).maxColorComponent > .02f) glows = true;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = part.shadowCastingMode;
                if (glows) bulbs.Add(renderer);
            }
            post.transform.SetPositionAndRotation(row.At, Quaternion.Euler(0f, row.Yaw, 0f));
            var stem = post.AddComponent<CapsuleCollider>();
            stem.radius = .1f;
            stem.height = hung ? RackHeight : Mathf.Max(1f, box.size.y);
            stem.center = Vector3.up * stem.height * .5f;
            return bulbs.ToArray();
        }

        private const float RackHeight = 2.5f;

        private void Rack(GameObject post, Transform source)
        {
            if (!rack)
            {
                var points = new List<Vector3>();
                var normals = new List<Vector3>();
                var colors = new List<Color32>();
                var index = new List<int>();
                Beam(points, normals, colors, index, new Vector3(0f, RackHeight * .5f - .05f, -.16f), new Vector3(.055f, RackHeight * .5f + .05f, .055f));
                Beam(points, normals, colors, index, new Vector3(0f, RackHeight - .06f, 0f), new Vector3(.6f, .035f, .04f));
                Beam(points, normals, colors, index, new Vector3(0f, RackHeight - .16f, -.08f), new Vector3(.03f, .03f, .12f));
                Beam(points, normals, colors, index, new Vector3(0f, .06f, -.16f), new Vector3(.16f, .08f, .16f));
                rack = new Mesh { name = "MoonwatchLanternRack", hideFlags = HideFlags.HideAndDontSave };
                rack.SetVertices(points);
                rack.SetNormals(normals);
                rack.SetColors(colors);
                rack.SetTriangles(index, 0);
                wood = new Material(source.GetComponentInChildren<MeshRenderer>(true).sharedMaterial.shader)
                    { name = "MoonwatchLanternRack", hideFlags = HideFlags.HideAndDontSave };
                wood.SetFloat("_UseVertexColor", 1f);
                wood.SetFloat("_Class", MoonwatchSurface.Wood);
            }
            var frame = new GameObject("Rack") { layer = source.gameObject.layer };
            frame.transform.SetParent(post.transform, false);
            frame.AddComponent<MeshFilter>().sharedMesh = rack;
            frame.AddComponent<MeshRenderer>().sharedMaterial = wood;
        }

        private static readonly Vector3[] Sides = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };

        private static void Beam(List<Vector3> points, List<Vector3> normals, List<Color32> colors, List<int> index, Vector3 center, Vector3 half)
        {
            foreach (Vector3 n in Sides)
            {
                Vector3 u = Mathf.Abs(n.y) > .5f ? Vector3.right : Vector3.up, v = Vector3.Cross(n, u);
                int first = points.Count;
                for (int i = 0; i < 4; i++)
                {
                    points.Add(center + Vector3.Scale(half, n + u * (i == 0 || i == 3 ? -1f : 1f) + v * (i < 2 ? -1f : 1f)));
                    normals.Add(n);
                    // 旧木头，顶上一面稍亮（线性 RGB）
                    colors.Add(n.y > .5f ? new Color32(66, 45, 29, 255) : new Color32(46, 31, 20, 255));
                }
                index.Add(first); index.Add(first + 1); index.Add(first + 2);
                index.Add(first); index.Add(first + 2); index.Add(first + 3);
            }
        }

        /// <summary>按送电、昼夜和拧亮了哪几盏夜游灯（位掩码）算每盏的亮度，灯头自发光跟着走。守备轮询每 0.25 秒一次。</summary>
        internal void Refresh(float night, bool powered, float litTo, int tour)
        {
            foreach (var lamp in lamps)
            {
                float glow = !lamp.Powered ? night : powered && lamp.Light.x >= litTo ? night : 0f;
                if (lamp.TourAt >= 0 && (tour & 1 << lamp.TourAt) == 0) glow = 0f;
                if (lamp.CrestAt >= 0 && Time.time < hushUntil[lamp.CrestAt]) glow *= hush[lamp.CrestAt];
                if (Mathf.Abs(glow - lamp.Glow) < .01f) continue;
                lamp.Glow = glow;
                if (lamp.Bulbs == null) continue;
                foreach (var bulb in lamp.Bulbs)
                {
                    if (!bulb) continue;
                    bulb.GetPropertyBlock(block);
                    block.SetColor(EmissionId, bulb.sharedMaterial.GetColor(EmissionId) * Mathf.Lerp(.08f, 1f, glow));
                    bulb.SetPropertyBlock(block);
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (live == this) live = null;
            lamps.Clear();
            if (root) UnityEngine.Object.Destroy(root);
            if (rack) UnityEngine.Object.Destroy(rack);
            if (wood) UnityEngine.Object.Destroy(wood);
        }
    }
}
