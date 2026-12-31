using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Kit = BossRush.BossRushFxKit;
using Tex = BossRush.BestiaryFxTex;
using Blend = BossRush.BossRushFxBlend;

namespace BossRush
{
    // FX-09 的换层光雾独立跟随跳井状态，预警只从实际 MyriadStrike 进入。
    internal enum MyriadFx
    {
        Lamp = 1, Rail, Window, Lock, Join, Sun, Corner, Turn,
        Land = 10, Depth, Hole, Shadow, Joint, Lantern, Push, Panel, Mallet, Drop, Crash,
        Palm, Drawer, Cut, Seam, Seal, Sunrise
    }

    internal enum MyriadSeal { Swap, Mallet }
    internal enum MyriadPuppet { General, Carpenter, Drummer, Slap }

    /// <summary>一个场景一份。挂点给位置和朝向，会话决定启停；只读攻击和机关状态。</summary>
    internal sealed partial class MyriadEffects : IDisposable
    {
        internal const string BundlePath = "Assets/Myriad/myriad_fx";
        private const int Limit = 400;

        // 帘幕落下前准备本图实际会用的图集。避免首发火星、撕缝或破窗时才解码图片。
        // 图集也供其他关卡使用，持有和释放仍由 BestiaryFxAtlas 负责。
        private static readonly Tex[] RaidTextures =
        {
            Tex.ArcSpark, Tex.Ash2x2, Tex.BrushDryStroke, Tex.BrushRing,
            Tex.Ember, Tex.EmberStreak, Tex.GroundFogRing, Tex.InkBlot,
            Tex.InkDrops2x2, Tex.InkSplatter, Tex.MistPuff, Tex.MistWisp
        };

        internal static void PrepareTextures()
        {
            foreach (var texture in RaidTextures) BestiaryFxAtlas.TextureOf(texture);
        }

        private static readonly string[] Prefabs = { "zipline_sparks", "light_shaft", "scope_glint", "smolder", "baitouweng_ashbag" };
        private static readonly string[] Puppets = { "general", "carpenter", "drummer", "slap" };
        private static readonly Color Gold = new Color(1f, .665f, .258f, .94f);
        private static readonly Color Paper = new Color(1f, .86f, .625f, .87f);
        private static readonly Color Soot = new Color(.114f, .075f, .066f, .88f);
        private static readonly Color Red = new Color(.93f, .271f, .076f, .89f);
        private static readonly Color Cold = new Color(.515f, .79f, .815f, .75f);
        private static readonly int LampId = Shader.PropertyToID("_MyriadLamp");
        private static readonly int MotionId = Shader.PropertyToID("_MyriadMotion");
        private static readonly int DawnId = Shader.PropertyToID("_MyriadDawn");
        private static readonly int ShaftId = Shader.PropertyToID("_MyriadSunShaft");
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Transform world;
        private readonly MyriadKits kits;
        private MyriadSurface surface;
        private readonly List<Track> active = new List<Track>(32);
        private readonly GameObject[] originals = new GameObject[5];
        private readonly Texture2D[] silhouettes = new Texture2D[4];
        private AssetBundle bundle;
        private int next, claimed;
        private bool closed, sunrise;
        internal static MyriadEffects Active { get; private set; }
        internal int Reserved { get { return claimed; } }
        internal int Count { get { return active.Count; } }
        internal Action<MyriadFx, Vector3> Impact { get; set; }

        private sealed class Track
        {
            internal int Id, Budget;
            internal MyriadFx Kind;
            internal GameObject Root;
            internal Transform Anchor;
            internal Vector3 LocalStart, LocalAxis;
            internal float Start, Lifetime, Hit;
            internal Func<float> LampEnds;
            internal bool HitDone;
            internal Action<Track, float> Draw;
            internal Action<Track, Camera> View;
            internal Action<Track> Land;
            internal Action Restore;
            internal MyriadFxInk Warning;
            internal Splinters Chips;
            internal List<BossRushGroundSheet> Sheets;
            internal List<ParticleSystem> Loops;
            internal Renderer Target;
            internal int Property;
            internal Transform Transform { get { return Root.transform; } }
            internal Vector3 At { get { return Transform.position; } }
        }

        internal MyriadEffects(Transform root, MyriadKits library = null)
        {
            if (!root) throw new ArgumentNullException(nameof(root));
            if (Active != null) throw new InvalidOperationException("Myriad FX already active");
            world = root;
            kits = library;
            try
            {
                bundle = ResourceBundleLoader.LoadFromFile(BossRushPacks.AssetPath(BundlePath));
                if (!bundle) throw new InvalidOperationException(BundlePath);
                for (int i = 0; i < originals.Length; ++i)
                {
                    var prefab = bundle.LoadAsset<GameObject>("fx_my_" + Prefabs[i]);
                    if (!prefab) throw new InvalidOperationException(Prefabs[i]);
                    originals[i] = prefab;
                    foreach (var renderer in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    {
                        // 与望月川一致，保留队列、混合、深度和贴图，按当前游戏的 URP 绑定。
                        var mat = renderer.sharedMaterial;
                        if (!mat || !mat.shader || !mat.shader.name.StartsWith("Universal Render Pipeline/Particles/", StringComparison.Ordinal))
                            throw new InvalidOperationException(renderer.name);
                        var shader = Shader.Find(mat.shader.name);
                        if (shader && shader.isSupported && shader != mat.shader)
                        {
                            int queue = mat.renderQueue;
                            var keywords = mat.shaderKeywords;
                            mat.shader = shader;
                            mat.shaderKeywords = keywords;
                            mat.renderQueue = queue;
                        }
                        if (!mat.shader.isSupported || !mat.GetTexture("_BaseMap")) throw new InvalidOperationException(renderer.name);
                    }
                }
                for (int i = 0; i < silhouettes.Length; ++i)
                {
                    silhouettes[i] = bundle.LoadAsset<Texture2D>("fx_my_shadow_" + Puppets[i]);
                    if (!silhouettes[i]) throw new InvalidOperationException(Puppets[i]);
                }
                Active = this;
            }
            catch { Dispose(); throw; }
        }

        private Track New(MyriadFx id, Transform anchor, Vector3 point, Vector3 axis, float seconds)
        {
            if (closed || !world) throw new ObjectDisposedException(nameof(MyriadEffects));
            if (!(seconds > 0)) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!anchor) anchor = world;
            axis = axis.sqrMagnitude > .00001f ? axis.normalized : anchor.forward;
            var root = new GameObject("fx_my_" + id);
            root.SetActive(false);
            root.transform.SetParent(anchor, false);
            root.transform.position = point;
            var track = new Track
            {
                Id = ++next, Kind = id, Root = root, Anchor = anchor, Lifetime = seconds, Start = Time.time,
                LocalStart = root.transform.localPosition, LocalAxis = anchor.InverseTransformDirection(axis), Hit = 0
            };
            active.Add(track);
            return track;
        }

        private int Start(Track t, Action<Track> land = null, float hit = 0)
        {
            try
            {
                t.Land = land;
                t.Hit = hit;
                t.Draw?.Invoke(t, 0);
                t.Root.SetActive(true);
                if (t.Loops != null) foreach (var ps in t.Loops) if (ps) ps.Play(false);
                if (hit <= 0f) Land(t);
                return t.Id;
            }
            catch { Cancel(t.Id); throw; }
        }

        private void Land(Track t)
        {
            if (t.HitDone) return;
            t.HitDone = true;
            t.Land?.Invoke(t);
            Impact?.Invoke(t.Kind, t.At);
        }

        internal void Tick()
        {
            if (closed || active.Count == 0) return;
            for (int i = active.Count - 1; i >= 0; --i)
            {
                var t = active[i];
                try
                {
                    float age = Time.time - t.Start;
                    // 另一层先动或临时停鼓时，红灯末段仍按实际第三击倒数。
                    if (t.LampEnds!=null) t.Lifetime=Mathf.Max(.001f,t.LampEnds()-t.Start);
                    if (!t.Root || !t.Anchor || t.Property != 0 && !t.Target)
                    {
                        Remove(i);
                        continue;
                    }
                    if (age >= t.Hit) Land(t);
                    if (age >= t.Lifetime) { Remove(i); continue; }
                    t.Draw?.Invoke(t, age);
                    if (t.Chips != null) t.Chips.Step(age - t.Hit);
                }
                catch (Exception ex)
                {
                    Cancel(t.Id);
                    Debug.LogError("[Myriad] " + t.Kind + " " + ex);
                }
            }
        }

        internal void Cancel(int id)
        {
            if (id <= 0) return;
            for (int i = active.Count - 1; i >= 0; --i)
                if (active[i].Id == id) { Remove(i); return; }
        }

        private bool watching;
        private void Watch(bool on)
        {
            if (watching == on) return;
            watching = on;
            if (on) UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += FaceCamera;
            else UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= FaceCamera;
        }

        // 贴着镜头的条带要等镜头动完再摆。
        private void FaceCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            if (closed || !GameCamera.Instance || camera != GameCamera.Instance.renderCamera) return;
            bool any = false;
            foreach (var t in active)
            {
                if (t.View == null || !t.Root) continue;
                any = true;
                t.View(t, camera);
            }
            if (!any) Watch(false);
        }

        private void Remove(int i)
        {
            var t = active[i];
            active.RemoveAt(i);
            claimed -= t.Budget;
            if (t.Root) t.Root.SetActive(false);
            t.Restore?.Invoke();
            t.Warning?.Dispose();
            t.Chips?.Dispose();
            if (t.Sheets != null) foreach (var sheet in t.Sheets) sheet.Dispose();
            if (t.Root) Object.Destroy(t.Root);
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            Watch(false);
            if (ReferenceEquals(Active, this)) Active = null;
            Impact = null;
            for (int i = active.Count - 1; i >= 0; --i) Remove(i);
            Array.Clear(silhouettes, 0, silhouettes.Length);
            Array.Clear(originals, 0, originals.Length);
            if (bundle) bundle.Unload(true);
            bundle = null;
            surface?.Dispose();
            surface = null;
        }

        private bool Reserve(Track t, int count)
        {
            int cap = t.Kind == MyriadFx.Crash ? Limit : t.Kind == MyriadFx.Mallet ? 150 : 60;
            if (count < 1 || claimed + count > Limit || t.Budget + count > cap) return false;
            t.Budget += count;
            claimed += count;
            return true;
        }

        private void Burst(Track t, Vector3 at, BossRushFxBurst spec)
        {
            if (!Reserve(t, spec.Count)) return;
            var effect = Kit.CreateInactiveBurst(spec);
            if (!effect) throw new InvalidOperationException("fx_my_" + t.Kind);
            effect.transform.SetParent(t.Transform, true);
            var main = effect.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            Kit.StartBurst(effect, at);
        }

        private Transform Group(Track t, int index, Vector3 at, Vector3 axis, Vector3 scale,
            string stage = null, float speed = 1f, Color? tint = null)
        {
            var obj = Object.Instantiate(originals[index], t.Transform, false);
            obj.SetActive(false);
            obj.transform.SetPositionAndRotation(at, Quaternion.LookRotation(axis.sqrMagnitude > .00001f ? axis : Vector3.forward,
                Mathf.Abs(axis.y) > .99f ? Vector3.forward : Vector3.up));
            obj.transform.localScale = scale;
            if (stage != null)
            {
                if (!obj.transform.Find(stage)) throw new InvalidOperationException(stage);
                foreach (Transform child in obj.transform) child.gameObject.SetActive(child.name == stage);
            }
            var parts = obj.GetComponentsInChildren<ParticleSystem>(true);
            int count = 0;
            foreach (var ps in parts)
            {
                if (stage != null && !ps.transform.IsChildOf(obj.transform.Find(stage))) continue;
                count += ps.main.maxParticles;
            }
            if (!Reserve(t, count)) { Object.Destroy(obj); return null; }
            if (t.Loops == null) t.Loops = new List<ParticleSystem>();
            obj.SetActive(true);
            foreach (var ps in parts)
            {
                if (stage != null && !ps.transform.IsChildOf(obj.transform.Find(stage))) continue;
                var main = ps.main;
                main.simulationSpeed = speed;
                if (tint.HasValue) main.startColor = tint.Value;
                t.Loops.Add(ps);
                if (obj.activeInHierarchy) ps.Play(false);
            }
            return obj.transform;
        }

        private static BossRushGroundSheet Quad(Track t, string name, Texture texture, Blend mode, Vector3 center,
            Vector3 right, Vector3 up, Color color, int order = 64)
        {
            if (!texture) throw new InvalidOperationException(name);
            var sheet = new BossRushGroundSheet(t.Transform, "fx_my_" + name,
                Kit.GetMaterial(mode, texture, mode == Blend.Additive ? Kit.GainBright : Kit.GainSoft), 1, 2, 2, order);
            if (t.Sheets == null) t.Sheets = new List<BossRushGroundSheet>();
            t.Sheets.Add(sheet);
            for (int i = 0; i < 4; ++i)
            {
                float u = i % 2, v = i / 2;
                sheet.Points[i] = center + right * (u - .5f) + up * (v - .5f);
                sheet.Uv[i] = new Vector2(u, v);
            }
            sheet.Reshape();
            sheet.Fill(color.linear);
            sheet.Shown = true;
            return sheet;
        }

        private static Color Alpha(Color color, float opacity)
        {
            color.a *= Mathf.Clamp01(opacity);
            return color;
        }

        private static Vector3 Flat(Vector3 axis)
        {
            axis.y = 0;
            return axis.sqrMagnitude > .00001f ? axis.normalized : Vector3.forward;
        }

        private static float Smooth(float t) { return Mathf.SmoothStep(0, 1, Mathf.Clamp01(t)); }

        private static BossRushFxBurst Ash(int count, float size, float speed, Color color)
        {
            var ash = Kit.Dust(color, count);
            BestiaryFxAtlas.Use(ref ash, Tex.MistPuff);
            ash.SizeMin = size * .6f;
            ash.SizeMax = size;
            ash.SpeedMin = speed * .55f;
            ash.SpeedMax = speed;
            ash.FlatOnGround = false;
            ash.LifeMin = .41f;
            ash.LifeMax = 1.12f;
            ash.Spin = 89f;
            return ash;
        }

        internal const float DropSpan = .69f, DropContact = DropSpan * .7f;

        // 实战只动交互点下面这把槌。飞行、触地、回弹用落点的局部坐标，整间移动时不会脱节。
        internal int Toss(Transform floor, Transform model, Vector3 release)
        {
            var t = New(MyriadFx.Drop,floor,model.position,model.position-release,DropSpan);
            try { return Fall(t,model,release); }
            catch { Cancel(t.Id); throw; }
        }

        private int Fall(Track t, Transform model, Vector3 release)
        {
            var end = model.localPosition;
            var start = model.parent.InverseTransformPoint(release);
            var rest = model.localRotation;
            t.Restore = () =>
            {
                if (!model) return;
                model.localPosition=end;
                model.localRotation=rest;
            };
            t.Draw = (track, age) =>
            {
                if (!model) return;
                float u = Mathf.Clamp01(age / track.Hit);
                float bounce = Mathf.Clamp(age - track.Hit, 0, .21f);
                float lift=4.905f*(track.Hit*track.Hit*u*(1-u)+bounce*(.21f-bounce));
                model.localPosition = Vector3.Lerp(start,end,u)+Vector3.up*lift;
                // 旋转末段槌头高于手柄，木槌先落地才轻弹，末帧与拾取实体共用同一姿势。
                model.localRotation = rest*Quaternion.Euler(0, 71f*(1-u), 265f*(u-1f));
            };
            return Start(t, track =>
            {
                Wood(track, 9, .247f, 2.16f);
                Burst(track, track.At + Vector3.up * .23f, Kit.Glint(Paper, 1.43f, .34f));
                Burst(track, track.At + Vector3.up * .17f, Kit.Sparks(Gold, 17));
                var dust = Ash(8, .52f, 1.04f, Alpha(Paper, .73f));
                dust.ShapeRadius = .44f;
                dust.ShellOnly = true;
                Burst(track, track.At + Vector3.up * .29f, dust);
            }, Mathf.Min(.59f, t.Lifetime * .7f));
        }

        private void Rebound(Track t)
        {
            // 主撞击、木梁断裂、对侧二次扬尘依次传来，预算也按实际发生的次序占用。
            int step = 0;
            t.Draw = (track, age) =>
            {
                if (age >= .077f && step == 0)
                {
                    ++step;
                    var dust = Ash(19, 1.8f, 4.2f, new Color(.68f,.35f,.19f,.73f));
                    // 沿撞击法线把第二股尘从断梁抛向上方。竖向烟片的最低边须高于地板。
                    dust.ShapeRadius = .77f;
                    dust.Radial = false;
                    dust.Upward = true;
                    dust.GrowTo = 1.28f;
                    var carry = Flat(track.Anchor.TransformDirection(track.LocalAxis));
                    Burst(track, track.At + 1.31f * Vector3.up + .63f * carry, dust);
                    var burst = Kit.Sparks(Paper, 23);
                    burst.SpeedMin = 7f; burst.SpeedMax = 13f;
                    burst.Upward = true; burst.SizeMin = .16f; burst.SizeMax = .23f;
                    Burst(track, track.At, burst);
                }
                if (age >= .215f && step == 1)
                {
                    ++step;
                    var wake = Kit.Shockwave(Alpha(Paper,.62f), 3.2f, 3.44f, .58f, true);
                    BestiaryFxAtlas.Use(ref wake, Tex.GroundFogRing);
                    Burst(track, track.At + .095f * Vector3.up, wake);
                }
            };
        }

        private void Strike(Track t, bool giant)
        {
            Vector3 at = t.At + Vector3.up * .17f;
            float k = giant ? 1.8f : 1;
            Burst(t, at, Kit.Glint(Gold, 1.22f * k, .129f));
            var ring = Kit.Shockwave(Paper, 1.2f * k, 5.2f, .47f, true);
            BestiaryFxAtlas.Use(ref ring, Tex.BrushRing);
            if (giant)
            {
                ring.Gain=Kit.GainSoft;
                ring.Core=new Color(1f,.84f,.54f,.76f);
                ring.Main=new Color(.93f,.60f,.27f,.54f);
            }
            Burst(t, at, ring);
            Wood(t, giant ? 39 : 13, giant ? .64f : .42f, giant ? 6.7f : 4.9f);
            Burst(t, at, Chips(giant ? 63 : 21, k * 4.5f));
            // 第一层贴地散开。竖向公告板在离板 17 厘米处会被地板沿水平线截断。
            var ground = Ash(giant ? 29 : 11, 1.31f * k, 5.9f * k, Alpha(Paper, .74f));
            ground.FlatOnGround = true;
            Burst(t, at, ground);
            var sparks = Kit.Sparks(Gold, giant ? 49 : 17);
            sparks.SpeedMin = 4f * k;
            sparks.SpeedMax = 9f * k;
            sparks.SizeMin = .094f * k;
            sparks.SizeMax = .16f * k;
            sparks.Upward = true;
            Burst(t, at, sparks);
        }

        // 灯和窗直接在原纸材质上写透光量。分开保存和还原字段，以免盖掉同一渲染器上的别的效果。
        private void PaperParameter(Track t, Renderer target, int property, bool all = false)
        {
            if (!target || !target.sharedMaterial || !target.sharedMaterial.HasProperty(property))
                throw new InvalidOperationException("Myriad/Surface missing " + t.Kind);
            for (int i = active.Count - 1; i >= 0; --i)
                if (active[i] != t && active[i].Target == target && active[i].Property == property) Remove(i);
            target.GetPropertyBlock(block);
            var previous = block.GetVector(property);
            var frame = all ? target.transform.parent : null;
            var threshold = frame ? frame.Find("Interior")?.GetComponent<MeshRenderer>() : null;
            var bridge = frame ? frame.Find("Bridge")?.GetComponent<MeshRenderer>() : null;
            if (threshold) threshold.GetPropertyBlock(block);
            var oldDoor = threshold ? block.GetVector(property) : Vector4.zero;
            if (bridge) bridge.GetPropertyBlock(block);
            var oldBridge = bridge ? block.GetVector(property) : Vector4.zero;
            t.Target = target;
            t.Property = property;
            t.Restore = () =>
            {
                SetLight(target, property, previous);
                if (threshold) SetLight(threshold, property, oldDoor);
                if (bridge) SetLight(bridge, property, oldBridge);
            };
            t.Draw = (track, age) =>
            {
                float u = age / track.Lifetime;
                var p = track.LocalStart;
                // 自然鼓的头一段把本排叫红。预告新邻屋时退到正常灯色，收桥前最后再亮一次。
                float warning = all && track.Lifetime > 4 ? Mathf.Max(1 - Smooth((age - 1.33f) / .26f),
                    1 - Smooth((track.Lifetime - age - .49f) / .38f)) : 1;
                var vec = property == LampId
                    ? new Vector4(p.x, p.y, p.z, (all ? -warning : 1) * Mathf.Clamp01(age / .54f) * Smooth((track.Lifetime - age) / .16f))
                    : new Vector4(t.LocalAxis.x, t.LocalAxis.z, Mathf.Sin(u * Mathf.PI), 0f);
                SetLight(target, property, vec);
                if (threshold) SetLight(threshold, property, vec);
                if (bridge) SetLight(bridge, property, vec);
            };
        }

        internal int Lamp(Renderer target, Vector3 point, float seconds)
        {
            return Play(MyriadFx.Lamp, target.transform, point, target.transform.forward, seconds);
        }

        internal int Lamps(Renderer target, float seconds, bool fence = false, Func<float> endAt = null)
        {
            var spot = MyriadKits.LanternPoint(fence,0);
            var t = New(MyriadFx.Lamp, target.transform, target.transform.TransformPoint(spot), target.transform.forward, seconds);
            try
            {
                t.LampEnds=endAt;
                PaperParameter(t, target, LampId, true);
                return Start(t, null, .31f);
            }
            catch { Cancel(t.Id); throw; }
        }

        internal int Window(Renderer target, Vector3 axis, float seconds)
        {
            return Play(MyriadFx.Window, target.transform, target.transform.position, axis, seconds);
        }

        private void Join(Track t, Vector3 axis, float span, bool corner)
        {
            Vector3 cross = Vector3.Cross(Vector3.up, axis);
            var trail = BossRushInkLane.Painted(t.Transform, "fx_my_join", Tex.BrushDryStroke, Blend.Additive,
                1, 39, 3, 58, new Rect(.1f, .34f, .68f, .30f));
            t.Sheets = new List<BossRushGroundSheet> { trail };
            for (int i = 0; i < trail.Points.Length; ++i)
            {
                float f = i / 3 / 38f;
                trail.Points[i] = t.At + Vector3.up * .066f + (f - .5f) * span * axis +
                    (i % 3 - 1) * (.18f + Mathf.PerlinNoise(f * 21, .6f) * .196f) * cross;
                trail.Uv[i].x = .10f + Mathf.PingPong(f * Mathf.Ceil(span / 4f), 1f) * .68f;
            }
            trail.Reshape();
            trail.Shown = true;
            t.Draw = (track, age) =>
            {
                float u = age / track.Lifetime;
                for (int i = 0; i < trail.Tints.Length; ++i)
                {
                    float f = i / 3 / 38f;
                    float front = corner ? Mathf.Abs(2 * f - 1) : f;
                    float phase = u * 1.9f - front;
                    Color c = Color.Lerp(Gold, Paper, Mathf.Clamp01(1 - phase * 6)).linear * 1.54f;
                    c.a = Smooth(phase * 9) * Smooth((.92f - phase) * 1.4f) * (i % 3 == 1 ? 1f : .16f);
                    trail.Tints[i] = c;
                }
                trail.Recolor();
            };
        }

        private void Beam(Track t, Vector3 axis, float length)
        {
            const string stage = "Stage1_DayWarmWhite_Loop";
            var warm = Group(t, 1, t.At, axis, Vector3.one, stage);
            if (!warm) return;
            // Group 在未激活的根下实例化。此时只改本次的四个发射器，Start 才放出第一粒。
            var shaft = warm.Find(stage + "/DayShaft_VolumetricBeam");
            var pool = warm.Find(stage + "/DayShaft_GroundSoftPool");
            var dust = warm.Find(stage + "/DayShaft_FloatingDustMotes");
            var lip = warm.Find(stage + "/DayShaft_TopApertureGlow");
            if (!shaft || !pool || !dust || !lip) throw new InvalidOperationException(stage);
            foreach (var ps in t.Loops)
            {
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
            }
            // 原光柱的圆形贴地粒子会把木纹盖成一整块亮斑。保留上端、浮灰和斜射的尘光，
            // 把地面光斑交给屋面和家具共用的受光材质，随屋移动时也按同一个檐隙投影。
            var boards = t.Anchor.Find("Visual/Interior")?.GetComponent<MeshRenderer>();
            if (!boards || !boards.sharedMaterial.HasProperty(ShaftId))
                throw new InvalidOperationException("Myriad daylight receiver");
            boards.GetPropertyBlock(block);
            var prior = block.GetVector(ShaftId);
            t.Restore = () => SetLight(boards, ShaftId, prior);
            pool.GetComponent<ParticleSystemRenderer>().enabled = false;
            var light = shaft.GetComponent<ParticleSystem>().main;
            light.scalingMode = ParticleSystemScalingMode.Hierarchy;
            light.startColor = new Color(1f,.913f,.731f,.35f);
            var sky = t.Anchor.InverseTransformDirection(warm.forward);
            // 上端仅留檐隙一抹暖色。这个粒子只缩放发射形状，需直接设出生尺寸。
            var halo = lip.GetComponent<ParticleSystem>().main;
            halo.startSize3D = true;
            halo.startSizeX = 1.15f;
            halo.startSizeY = .4f;
            halo.startRotation = -.27f;
            halo.startColor = new Color(1f,.94f,.80f,.16f);
            var aperture = lip.localPosition = new Vector3(1.46f,5.22f,.45f);
            t.Draw = (track, age) =>
            {
                float u = Smooth(age / 1.37f);
                var foot = Vector3.back * (length * (1 - u));
                var ray = aperture - foot;
                float width = .25f + 1.05f * u;
                var receiver = track.LocalStart - sky * (length * (1 - u));
                SetLight(boards, ShaftId, new Vector4(receiver.x, receiver.z, sky.x * width, sky.z * width));
                shaft.localPosition = foot;
                shaft.localRotation = Quaternion.FromToRotation(Vector3.up, ray);
                shaft.localScale = new Vector3(1.12f * width, ray.magnitude / 8f, width * .73f);
                dust.localPosition = foot + ray * .5f;
                dust.localRotation = shaft.localRotation;
                if (u >= 1) track.Draw = null;
            };
        }

        private void SetLight(Renderer target, int property, Vector4 value)
        {
            if (!target) return;
            target.GetPropertyBlock(block);
            // 门灯保持同一亮度时省去重复提交。仍以当前属性为准，允许同一盏灯被别的机关接手。
            if (property == LampId && block.GetVector(property).Equals(value)) return;
            block.SetVector(property, value);
            target.SetPropertyBlock(block);
        }

        private void Dawn(Track t)
        {
            // hall39 的床是西南侧第一件掩体。光从挂好门牌的南门射入，迟于地面才爬到枕边。
            var boards = t.Anchor.Find("Visual/Interior")?.GetComponent<MeshRenderer>();
            var frame = t.Anchor.Find("Visual/Windows")?.GetComponent<MeshRenderer>();
            if (!boards || !frame || !boards.sharedMaterial.HasProperty(DawnId))
                throw new InvalidOperationException("Myriad low doorway surface");
            boards.GetPropertyBlock(block);
            var before = block.GetVector(DawnId);
            frame.GetPropertyBlock(block);
            var windows = block.GetVector(DawnId);
            t.Restore = () => { SetLight(boards, DawnId, before); SetLight(frame, DawnId, windows); };
            var bed = t.Anchor.TransformPoint(-5f,.89f,-1.55f);
            var gate = t.Anchor.TransformPoint(-.1f,1.765f,-9.80f);
            var mote = BestiaryFxAtlas.TextureOf(Tex.MistWisp);
            var left = Quad(t,"morning",mote,Blend.Additive,(bed+gate)*.5f,
                bed-gate,t.Anchor.right*3.63f,Gold);
            var right = Quad(t,"morning_paper",mote,Blend.Additive,
                (bed+gate)*.5f + t.Anchor.right*2.72f, bed-gate,t.Anchor.right*1.73f,Paper);
            if (Reserve(t, 31))
            {
                var ash = Kit.CreateEmitter("fx_my_motes",t.Transform,t.Transform.InverseTransformPoint((bed+gate)*.5f),
                    BestiaryFxAtlas.MaterialOf(Tex.Ember,Blend.Additive,Kit.GainBright),31,false);
                if (!ash) throw new InvalidOperationException("fx_my_motes");
                var main = ash.main;
                main.startColor = new Color(1f,.893f,.66f,.88f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.31f,4.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(.074f,.189f);
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var shape = ash.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(1.86f,1.12f,8.65f);
                ash.transform.rotation = Quaternion.LookRotation(bed-gate);
                var emission = ash.emission;
                emission.rateOverTime = 8f;
                var drift = ash.velocityOverLifetime;
                drift.enabled = true;
                drift.x = new ParticleSystem.MinMaxCurve(-.095f,.113f);
                drift.y = new ParticleSystem.MinMaxCurve(-.061f,.174f);
                drift.z = new ParticleSystem.MinMaxCurve(.072f,.32f);
                var color = ash.colorOverLifetime;
                color.enabled = true;
                var shine = new Gradient();
                shine.SetKeys(new[] { new GradientColorKey(Gold,0f), new GradientColorKey(Paper,1f) },
                    new[] { new GradientAlphaKey(0f,0f), new GradientAlphaKey(.84f,.26f),
                            new GradientAlphaKey(.78f,.62f), new GradientAlphaKey(0f,1f) });
                color.color = shine;
                if (t.Loops == null) t.Loops = new List<ParticleSystem>();
                t.Loops.Add(ash);
            }
            bool complete = false;
            t.Draw = (track,age) =>
            {
                if (complete) return;
                float f = Smooth(age/3.79f);
                float light = Smooth(age/1.16f);
                var spread = new Vector4(light, 12.3f*f, 0, 0);
                SetLight(boards,DawnId,spread);
                SetLight(frame,DawnId,spread);
                left.Fill(Alpha(Paper,.158f * Smooth((f-.05f)*2.41f)).linear);
                right.Fill(Alpha(Gold,.067f * Smooth((f-.18f)*2.08f)).linear);
                complete = age >= 3.79f;
            };
        }

        private void Deep(Track t, Vector3 heading)
        {
            // ECM2.SetPosition 会在同一帧先禁用再启用整只鸭子，挂在它下面的粒子会被清空并停发。
            // 保留角色作为定位和失效依据，井光、浮灰则跟场景存活，仍由原句柄统一回收。
            t.Transform.SetParent(world, true);
            t.Draw = (track, age) => track.Transform.SetPositionAndRotation(
                track.Anchor.TransformPoint(track.LocalStart), Quaternion.identity);
            // 灰从比行走面低一层的井壁向上浮，天空、远楼和雾色由场景保管。
            Group(t, 1, t.At + Vector3.down * 8.25f, heading, new Vector3(3.1f, 1, 3.1f),
                "Stage2_NightOvercastCoolGrey_Loop");
            if (!Reserve(t, 42)) return;
            var ash = Kit.CreateEmitter("fx_my_ash", t.Transform, new Vector3(0,-2.31f,0),
                BestiaryFxAtlas.MaterialOf(Tex.Ash2x2, Blend.Additive, Kit.GainBright), 42, false);
            if (!ash) throw new InvalidOperationException("fx_my_ash");
            Kit.ApplyTileSheet(ash, 2);
            var main = ash.main;
            main.prewarm = true;
            main.startColor = new Color(.76f,.89f,1f,.84f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.1f, 6.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(.136f, .325f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var rate = ash.emission;
            rate.rateOverTime = 8f;
            var shape = ash.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(24, 3, 21);
            var velocity = ash.velocityOverLifetime;
            velocity.enabled = true;
            velocity.x = new ParticleSystem.MinMaxCurve(-.18f,.29f);
            velocity.y = new ParticleSystem.MinMaxCurve(.87f,1.19f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.09f,.26f);
            var color = ash.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Cold,0f), new GradientColorKey(Color.white,1f) },
                new[] { new GradientAlphaKey(0f,0f), new GradientAlphaKey(.87f,.31f),
                        new GradientAlphaKey(.81f,.65f), new GradientAlphaKey(0f,1f) });
            color.color = gradient;
            if (t.Loops == null) t.Loops = new List<ParticleSystem>();
            t.Loops.Add(ash);
            // 灰与冷光从地板下方升起，初始包围盒可能整个位于遮挡外。只让井底
            // 这一个随身组持续模拟，离层时仍由原来的深井句柄回收。
            foreach (var layer in t.Loops)
            {
                var settings=layer.main;
                settings.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            }
        }

        private void Roll(Track t, Vector3 heading, float span)
        {
            Vector3 cross = Vector3.Cross(Vector3.up, heading);
            var mesh = new GameObject("fx_my_lantern").transform;
            mesh.SetParent(t.Transform, false);
            if (kits == null) throw new InvalidOperationException("Missing Myriad room kit");
            mesh.gameObject.AddComponent<MeshFilter>().sharedMesh = kits.MeshFor("lamp_chief");
            mesh.gameObject.AddComponent<MeshRenderer>().sharedMaterial = kits.Material;
            mesh.localScale = Vector3.one * 1.58f;
            var smolder = Group(t, 3, t.At, heading, Vector3.one * 1.73f);
            var trail = BossRushInkLane.Painted(t.Transform,"fx_my_char",Tex.BrushDryStroke,Blend.Alpha,
                1,45,3,52,new Rect(.13f,.329f,.71f,.35f));
            var sparks = BossRushInkLane.Painted(t.Transform,"fx_my_ember",Tex.EmberStreak,Blend.Additive,
                1,45,3,53,new Rect(.14f,.36f,.72f,.28f));
            t.Sheets = new List<BossRushGroundSheet> { trail, sparks };
            for (int i=0; i<trail.Points.Length; ++i)
            {
                float u = (i / 3) / 44f;
                float width = .48f + .34f * Mathf.PerlinNoise(u * 22.65f, .715f);
                var p = t.At + heading * (span * u) + cross * (i % 3 - 1) * width;
                trail.Points[i] = p + Vector3.up * .049f;
                sparks.Points[i] = p + Vector3.up * .079f;
            }
            trail.Reshape(); sparks.Reshape();
            trail.Shown = sparks.Shown = true;
            t.Draw = (track,age) =>
            {
                float u = Mathf.Clamp01(age/track.Lifetime);
                float distance = u * span;
                // 被挪排打断的灯会从剩余路程接着滚。颠簸仍锁在桥心，不能随剩余长度漂移。
                float fromBridge = distance + (24f - span) - 12f;
                float bounce = Mathf.Max(0, 1 - fromBridge * fromBridge / (1.71f * 1.71f));
                mesh.position = track.At + heading * distance + Vector3.up * (.613f + .129f*bounce);
                mesh.rotation = Quaternion.AngleAxis(distance / .61f * Mathf.Rad2Deg, cross)
                    * Quaternion.LookRotation(heading) * Quaternion.Euler(0,0,90f);
                if (smolder) smolder.position = track.At + heading * distance;
                for(int i=0; i<trail.Tints.Length; ++i)
                {
                    float behind = (u-(i/3)/44f) * track.Lifetime;
                    float start = Smooth(behind * 14) * Smooth((track.Lifetime-age)*8);
                    float heat = Smooth(1f - behind/.73f);
                    float edge = i%3==1 ? 1f : .27f;
                    trail.Tints[i] = Alpha(Soot, start * edge).linear;
                    sparks.Tints[i] = Alpha(Color.Lerp(Red,Gold,heat), heat * start * edge).linear;
                }
                trail.Recolor();
                sparks.Recolor();
            };
        }

        // 每间屋的每一个面保存自己的穿孔。三张网格分别绘制纸纤维、透光与短光束，
        // 无论射击多少次，近处的同一间屋最多提交三批，停火后不再重传顶点。
        internal sealed class PaperHoles : IDisposable
        {
            private readonly MyriadHouse room;
            private readonly string key;
            private readonly List<Vector3> holes = new List<Vector3>(8);
            private readonly HashSet<int> punched = new HashSet<int>();
            private BossRushGroundSheet ink, light, leak;
            private int capacity, lifted = -1, rendered, stamped;
            private bool shown;

            internal PaperHoles(MyriadHouse room)
            {
                this.room = room;
                key = room.Key;
            }

            internal bool Matches(MyriadHouse who) { return who == room && key == room.Key; }

            // 以实际命中点落笔。同一小片已经掀开时，后续子弹穿原洞，不再往上叠加亮度。
            internal bool Add(Vector3 center)
            {
                bool ns = Mathf.Abs(center.z) >= Mathf.Abs(center.x);
                int side = ns ? (center.z > 0 ? 1 : 4) : (center.x > 0 ? 2 : 8);
                int column = Mathf.Clamp(Mathf.FloorToInt(((ns ? center.x : center.z) + 10) / .18f), 0, 111);
                int row = Mathf.Clamp(Mathf.FloorToInt((center.y - .54f) / .149f), 0, 15);
                if (!punched.Add((side << 12) | (column << 4) | row)) return false;
                holes.Add(center);
                return true;
            }

            private BossRushGroundSheet Sheet(string label, Tex texture, Blend mode, int order)
            {
                var material = Kit.GetMaterial(mode, BestiaryFxAtlas.TextureOf(texture),
                    mode == Blend.Additive ? Kit.GainBright : Kit.GainSoft);
                return new BossRushGroundSheet(room.Windows.transform, "fx_my_" + label, material, capacity*2, 2, 2, order);
            }

            private static void Stamp(BossRushGroundSheet sheet, int start, Vector3 center,
                Vector3 right, Vector3 up, Color tint, bool taper)
            {
                for (int i=0; i<4; ++i)
                {
                    float u = i % 2, v = i / 2;
                    sheet.Points[start+i] = center + right * (u-.5f) + up * (v-.5f);
                    sheet.Uv[start+i] = new Vector2(u,v);
                    sheet.Tints[start+i] = taper && u>.5f ? Color.clear : tint;
                }
            }

            private static void Finish(BossRushGroundSheet sheet, int end)
            {
                // 未使用的面折回当前窗格上的一个点，不能把包围盒一直拖到世界原点。
                for (int i=end; i<sheet.Points.Length; ++i) sheet.Points[i] = sheet.Points[0];
                sheet.Reshape();
                sheet.Recolor();
            }

            internal void Refresh(MyriadDeck deck, Vector3 feet)
            {
                bool visible = room.Deck==deck && room.Key==key && (room.Position-feet).sqrMagnitude<36f*36f;
                if (!visible)
                {
                    if (shown) ink.Shown=light.Shown=leak.Shown=shown=false;
                    return;
                }
                if (holes.Count>capacity)
                {
                    Dispose();
                    // 最多 4 × 112 × 16 个不重复区域。每处正反各四个顶点，始终在 16 位索引内。
                    capacity = Mathf.Min(7168, Mathf.NextPowerOfTwo(Mathf.Max(4,holes.Count)));
                    ink = Sheet("fibres",Tex.InkSplatter,Blend.Alpha,64);
                    light = Sheet("pinhole",Tex.InkBlot,Blend.Additive,65);
                    leak = Sheet("leak",Tex.MistWisp,Blend.Additive,66);
                }
                if (rendered!=holes.Count || lifted!=room.RaisedSide)
                {
                    lifted=room.RaisedSide;
                    var frame=room.Windows.transform;
                    var soot=Soot.linear;
                    var core=Paper.linear;
                    var ray=Alpha(Gold,.79f).linear;
                    int cursor=0;
                    foreach (var hit in holes)
                    {
                        bool ns=Mathf.Abs(hit.z)>=Mathf.Abs(hit.x);
                        int wall=ns?(hit.z>0?1:4):(hit.x>0?2:8);
                        if (lifted==wall) continue;
                        var center=frame.TransformPoint(hit);
                        var normal=frame.TransformDirection(ns?Vector3.forward:Vector3.right);
                        for (int i=0;i<2;++i)
                        {
                            var side=Vector3.Cross(frame.up,normal);
                            var spot=center+normal*.079f;
                            Stamp(ink,cursor,spot,side*.372f,frame.up*.351f,soot,false);
                            Stamp(light,cursor,spot+normal*.005f,side*.195f,frame.up*.167f,core,false);
                            Stamp(leak,cursor,spot+normal*.72f,normal*1.44f,(frame.up+side)*.22f,ray,true);
                            cursor+=4;
                            normal=-normal;
                        }
                    }
                    stamped=cursor;
                    if (stamped!=0)
                    {
                        Finish(ink,cursor);
                        Finish(light,cursor);
                        Finish(leak,cursor);
                    }
                    rendered=holes.Count;
                }
                if (shown!=(stamped!=0)) ink.Shown=light.Shown=leak.Shown=shown=stamped!=0;
            }

            public void Dispose()
            {
                // Destroy 在帧末生效，扩容时先隐藏旧层，以免亮孔短暂重叠。
                if (shown) ink.Shown=light.Shown=leak.Shown=false;
                ink?.Dispose();light?.Dispose();leak?.Dispose();
                ink=light=leak=null;
                capacity=rendered=stamped=0;
                shown=false;
            }
        }

        private void Tear(Track t, Vector3 normal)
        {
            // 破纸的深色纤维压住孔边，暖色亮芯和透出的短光束随原窗转动，直到本次会话销毁。
            var side = Vector3.Cross(Vector3.up, normal);
            if (side.sqrMagnitude < .0001f) side = Vector3.right;
            side.Normalize();
            Vector3 up = Vector3.Cross(normal, side).normalized;
            var spot = t.At + normal * .026f;
            Quad(t, "fibres", BestiaryFxAtlas.TextureOf(Tex.InkSplatter), Blend.Alpha, spot,
                side * .372f, up * .351f, Soot);
            Quad(t, "pinhole", BestiaryFxAtlas.TextureOf(Tex.InkBlot), Blend.Additive, spot + normal * .005f,
                side * .195f, up * .167f, Paper, 65);
            var ray = Quad(t, "leak", BestiaryFxAtlas.TextureOf(Tex.MistWisp), Blend.Additive, spot + normal * .72f,
                normal * 1.44f, (up + side) * .22f, Alpha(Gold, .79f), 66);
            for (int i = 0; i < ray.Tints.Length; ++i) if ((i & 1) != 0) ray.Tints[i] = Color.clear;
            ray.Recolor();
        }

        internal int Shadow(Transform screen, Vector3 point, Vector3 normal, MyriadPuppet puppet, float height, float seconds,
            Texture2D hand = null)
        {
            var t = New(MyriadFx.Shadow, screen, point, normal, seconds);
            try
            {
                var side = Vector3.Cross(Vector3.up, normal.normalized).normalized;
                var tex = hand ? hand : silhouettes[(int)puppet];
                Vector3 up = Vector3.Cross(normal.normalized, side);
                Vector3 fall = t.Anchor.InverseTransformVector(Vector3.down);
                bool slap = puppet == MyriadPuppet.Slap;
                if (hand)
                {
                    // 微微歪着按上来，五指张开。
                    var tilt = Quaternion.AngleAxis(-7f, normal);
                    height = Mathf.Min(height, 1.86f);
                    side = tilt*side * ((float)hand.width/hand.height);
                    up = tilt*up;
                }
                else if (slap)
                {
                    // 让掌根压在下横棂，三指伸向上半扇透光的窗纸。只转动影子，保留纸面和弹道。
                    var turn = Quaternion.AngleAxis(67f, normal);
                    height = Mathf.Min(height, 1.93f);
                    point += (side*.026f-up*.041f)*height;
                    side = turn*side;
                    up = turn*up;
                }
                var shadow = Quad(t, "puppet", tex, Blend.Alpha, point + normal.normalized * .018f, side * height, up * height, Soot);
                // 第二层较浅的纸晕只在轮廓外露一点；火苗投影带来的短促抖动没有固定往复周期。
                Quad(t, "penumbra", tex, Blend.Alpha, point + normal.normalized * .014f, side * height * 1.045f,
                    up * height * 1.033f, Alpha(Soot, .25f), 63);
                float phase = (int)puppet * 7.142f;
                Vector3 local = t.Anchor.InverseTransformVector(side);
                t.Draw = (track, age) =>
                {
                    float flicker = Mathf.PerlinNoise(phase + age * 9.2f, .618f) - .5f;
                    if (slap)
                    {
                        // 拍上来时影子收紧，窗纸轻颤一次后压住。掌心仍贴着原纸面。
                        float strike = Mathf.Exp(-18f*age);
                        track.Transform.localPosition = track.LocalStart + local*(.038f*flicker-.036f*strike);
                        // 拍住以后不松开，顺着窗纸往下拖一截。
                        if (hand) track.Transform.localPosition += fall*(.21f*Mathf.SmoothStep(0,1,(age-.42f)/.72f));
                        track.Transform.localScale = Vector3.one * (1f-.132f*strike*Mathf.Cos(42f*age));
                        shadow.Fill(Alpha(Soot, .99f-.13f*strike).linear);
                        return;
                    }
                    track.Transform.localPosition = track.LocalStart + local * (.082f * flicker);
                    track.Transform.localScale = Vector3.one * (1f + .038f * flicker);
                    shadow.Fill(Alpha(Soot, .89f + .21f * flicker).linear);
                };
                return Start(t);
            }
            catch { Cancel(t.Id); throw; }
        }

        // 起滑和刹车只播对应的一小段。灯罩中心、房檐下沿、脚底等挂点由房间模型提供。
        internal int Play(MyriadFx id, Transform anchor, Vector3 point, Vector3 axis, float seconds,
            bool brake = false, float span = 3f)
        {
            if (id == MyriadFx.Sunrise && sunrise) return 0;
            if (id == MyriadFx.Shadow) return Shadow(anchor, point, axis, MyriadPuppet.General, span, seconds);
            var t = New(id, anchor, point, axis, id == MyriadFx.Hole ? float.PositiveInfinity : seconds);
            try
            {
                Vector3 heading = Flat(axis);
                switch (id)
                {
                    case MyriadFx.Lamp:
                    case MyriadFx.Window:
                        PaperParameter(t, anchor.GetComponent<Renderer>(), id == MyriadFx.Lamp ? LampId : MotionId);
                        return Start(t, null, id == MyriadFx.Lamp ? .31f : 0);
                    case MyriadFx.Rail:
                        Group(t, 0, point, heading, Vector3.one * 1.55f, brake ? "Stage3_BrakeStop_0p3s" : "Stage1_StartBurst_0p3s");
                        return Start(t, track =>
                        {
                            var fire = Kit.Sparks(Gold, brake ? 19 : 12);
                            fire.Cone = brake ? 33f : 17f;
                            fire.Direction = (brake ? heading : -heading) + Vector3.up * .47f;
                            fire.SizeMin = .113f; fire.SizeMax = .197f;
                            fire.SpeedMax = 9f; fire.Stretch = .083f;
                            Burst(track, track.At + Vector3.up * .135f, fire);
                        });
                    case MyriadFx.Lock:
                        return Start(t, track =>
                        {
                            var dust = Ash(22, .33f, .77f, Alpha(Paper, .53f));
                            dust.Gravity = .6f;
                            dust.ShapeRadius = 1.32f;
                            Burst(track, track.At, dust);
                        });
                    case MyriadFx.Join:
                    case MyriadFx.Corner:
                        Join(t, heading, span, id == MyriadFx.Corner);
                        return Start(t, track => Burst(track, track.At, Kit.Sparks(Gold, id == MyriadFx.Corner ? 19 : 9)), .47f * seconds);
                    case MyriadFx.Sunrise:
                        Dawn(t);
                        int handle = Start(t, track => Burst(track, track.Anchor.TransformPoint(-4.06f,.85f,-2.7f),
                            Kit.Glint(Paper, 1.49f, .61f)), 3.1f);
                        sunrise = true;
                        return handle;
                    case MyriadFx.Sun:
                        Beam(t, heading, span);
                        break;
                    case MyriadFx.Turn:
                        return Start(t, track =>
                        {
                            var gust = Ash(22, 1.04f, 6.26f, Alpha(Paper, .48f));
                            gust.ShapeRadius = 1.38f;
                            gust.Cone = 26f;
                            gust.Direction = heading + Vector3.up * .26f;
                            gust.Spin = 156f;
                            Burst(track, track.At, gust);
                            var scraps = Chips(14, 4.1f);
                            scraps.Shape = BossRushParticleShape.Leaf;
                            scraps.Cone = 30f;
                            scraps.Direction = gust.Direction;
                            scraps.Gravity = .49f;
                            Burst(track, track.At, scraps);
                        }, .07f);
                    case MyriadFx.Land:
                        return Start(t, track =>
                        {
                            Wood(track, 13, .296f, 3.3f);
                            var dust = Chips(21, 3.6f);
                            dust.ShapeRadius = .32f;
                            dust.ShellOnly = true;
                            Burst(track, track.At + Vector3.up * .067f, dust);
                            Burst(track, track.At + Vector3.up * .12f, Ash(7, .48f, 2.74f, Alpha(Paper, .61f)));
                        });
                    case MyriadFx.Depth:
                        Deep(t, heading);
                        break;
                    case MyriadFx.Hole:
                        Tear(t, axis.normalized);
                        break;
                    case MyriadFx.Joint:
                        return Start(t, track =>
                        {
                            Wood(track, 7, .295f, 1.45f, .72f);
                            Burst(track, track.At, Chips(7, 1.25f));
                        });
                    case MyriadFx.Lantern:
                        Roll(t, heading, span);
                        break;
                    case MyriadFx.Drop:
                        // 单独预览没有拾取点，也按实战实体的支点和比例运行。
                        var stick = Object.Instantiate(MyriadEquipmentModels.Prefab("MyriadFinalBeat"), t.Transform, false);
                        stick.transform.localScale = Vector3.one * 1.8f;
                        stick.transform.localPosition = Vector3.up*.115f;
                        stick.transform.localRotation = Quaternion.Euler(-12,40,90);
                        stick.SetActive(true);
                        return Fall(t, stick.transform, point-heading*1.51f+Vector3.up*.94f);
                    case MyriadFx.Crash:
                        Rebound(t);
                        return Start(t, track => Strike(track, true));
                    default: throw new ArgumentException("Attack and gear effects require their actual geometry.", nameof(id));
                }
                return Start(t);
            }
            catch { Cancel(t.Id); throw; }
        }
    }
}
