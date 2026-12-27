// ============================================================================
// DeagleSpinFx.cs - 转枪换弹的画面与声音：枪口弧光、枪口余烟、接住时的一点金属反光
// ============================================================================
// 审美口径（owner：高级、大气、有分量，不要塑料感和廉价光）：
//   - 弧光是钢的反光，不是能量条：冷银色，头亮尾淡、尾端收尖，外沿一线亮、里面一层薄薄的带；
//     枪在竖直面里转，俯视镜头常常正对着侧边看，所以外沿另有一条横着的亮边，从哪边看都有一道弧；
//   - 刚开过的枪口拖着一缕烟，跟着枪转成螺旋，散得慢；
//   - 接住那一下枪口亮一颗小反光、手里一声「啪—咔嚓」，不炸火花、不闪屏。反光挂在枪口上，跟着枪走；
// 几何按 DeagleSpinMotion 的同一条曲线算，不记历史点：掉帧、慢放、换弹加速都不会断开或错位。
// 网格与发射器随转枪组件一起建、一起毁；材质取 BossRushFxKit 的共享材质，不改它。
// ============================================================================

using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal sealed class DeagleSpinFx
    {
        /// <summary>每一声各有三个变体，下标相同的三声是一套；连着两枪不放同一套，听着不像复读。</summary>
        private static readonly string[] TurnSounds = { "deagle_spin_turn.wav", "deagle_spin_turn_b.wav", "deagle_spin_turn_c.wav" };
        private static readonly string[] BackSounds = { "deagle_spin_turn2.wav", "deagle_spin_turn2_b.wav", "deagle_spin_turn2_c.wav" };
        /// <summary>同样的录音，磕碰隔得开一些：换弹 1.8 秒（没重铸）时和画面同拍；快于 SlowFrom 秒用上面那套（按 1.2 秒对的）。</summary>
        private static readonly string[] SlowTurnSounds = { "deagle_spin_turn_slow.wav", "deagle_spin_turn_slow_b.wav", "deagle_spin_turn_slow_c.wav" };
        private static readonly string[] SlowBackSounds = { "deagle_spin_turn2_slow.wav", "deagle_spin_turn2_slow_b.wav", "deagle_spin_turn2_slow_c.wav" };
        private const float SlowFrom = 1.5f;
        private static readonly string[] CatchSounds = { "deagle_spin_catch.wav", "deagle_spin_catch_b.wav", "deagle_spin_catch_c.wav" };
        private const float SmokeRate = 70f;
        /// <summary>量不到枪口挂点时用的半径（官方沙漠之鹰，米）。</summary>
        private const float DefaultRadius = 0.325f;

        private static readonly Color SteelHead = new Color(1f, 0.985f, 0.95f, 1f);
        private static readonly Color SteelBody = new Color(0.78f, 0.84f, 0.92f, 1f);
        private static readonly Color SteelTail = new Color(0.52f, 0.60f, 0.72f, 1f);

        private readonly GameObject root;
        private readonly Vector3 pivot;
        private readonly DeagleSpinArc band, rim, edge;
        private readonly ParticleSystem smoke;
        /// <summary>接住的反光：整把枪只有一颗，每次重播。挂在枪口下的一次性粒子播完不会自毁，逐枪新建会越攒越多。</summary>
        private ParticleSystem glint;
        /// <summary>枪口到转轴的距离、枪口高出转轴正前方的角度、枪口的左右偏移，每次起转时现量。</summary>
        private float radius = DefaultRadius, lift, side;
        /// <summary>这一枪放哪一套声音，每次起转时换。</summary>
        private int take;
        private bool slow;

        private DeagleSpinFx(GameObject root, Vector3 pivot)
        {
            this.root = root;
            this.pivot = pivot;
            band = DeagleSpinArc.Create(root.transform, "Band", BossRushFxKit.GainBright, 0.62f, 0.42f);
            rim = DeagleSpinArc.Create(root.transform, "Rim", BossRushFxKit.GainBright, 0.17f, 1f);
            edge = DeagleSpinArc.Create(root.transform, "Edge", BossRushFxKit.GainBright, 0.34f, 0.95f, true);
            smoke = CreateSmoke(root.transform);
        }

        internal static DeagleSpinFx Create(Transform parent, Vector3 pivot)
        {
            GameObject go = null;
            try
            {
                go = new GameObject("DeagleSpinFx");
                go.transform.SetParent(parent, false);
                return new DeagleSpinFx(go, pivot);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(DeagleSpinConfig.LogPrefix + "转枪特效建不起来: " + e.Message);
                if (go != null) UnityEngine.Object.Destroy(go);
                return null;
            }
        }

        private static ParticleSystem CreateSmoke(Transform parent)
        {
            Material material = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            ParticleSystem ps = BossRushFxKit.CreateEmitter("MuzzleSmoke", parent, Vector3.zero, material, 96, true);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.15f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.gravityModifier = -0.03f;
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 2.5f)));
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = BossRushFxKit.FadeGradient(new Color(0.90f, 0.90f, 0.89f, 0.55f), new Color(0.74f, 0.75f, 0.77f, 0.32f),
                new Color(0.55f, 0.57f, 0.60f, 0f), 0.12f);
            ps.Play();
            return ps;
        }

        /// <param name="muzzle">枪口相对转轴的位置（枪代理坐标系）；弧光、烟都从这一点拖出来。</param>
        /// <param name="reloadSeconds">这次换弹总共几秒，决定放快的还是慢的那套声音。</param>
        internal void Begin(Vector3 muzzle, float reloadSeconds)
        {
            take = (take + UnityEngine.Random.Range(1, TurnSounds.Length)) % TurnSounds.Length;
            slow = reloadSeconds >= SlowFrom;
            SetSmoke(false);
            bool valid = muzzle.z > 0.1f;
            radius = valid ? new Vector2(muzzle.z, muzzle.y).magnitude : DefaultRadius;
            lift = valid ? Mathf.Atan2(muzzle.y, muzzle.z) * Mathf.Rad2Deg : 0f;
            side = valid ? muzzle.x : 0f;
        }

        internal void Pose(float u, Vector3 shift)
        {
            float strength = DeagleSpinMotion.ArcStrength(u);
            float head = DeagleSpinMotion.Angle(u) - lift;
            float tail = DeagleSpinMotion.TrailAngle(u) - lift;
            Vector3 center = pivot + shift + Vector3.right * side;
            if (band != null) band.Draw(center, radius, head, tail, strength, SteelBody, SteelTail);
            if (rim != null) rim.Draw(center, radius, head, tail, strength, SteelHead, SteelBody);
            if (edge != null) edge.Draw(center, radius, head, tail, strength, SteelHead, SteelBody);
            if (smoke == null) return;
            smoke.transform.localPosition = center + Quaternion.Euler(head, 0f, 0f) * new Vector3(0f, 0f, radius);
            SetSmoke(strength > 0.05f);
        }

        private void SetSmoke(bool on)
        {
            if (smoke == null) return;
            ParticleSystem.EmissionModule emission = smoke.emission;
            emission.rateOverTime = on ? SmokeRate : 0f;
        }

        internal void PlayTurn(int index)
        {
            if (index <= 1) Play((slow ? SlowTurnSounds : TurnSounds)[take]);
            else Play((slow ? SlowBackSounds : BackSounds)[take]);
        }

        /// <summary>接住：枪口亮一颗小反光。挂在枪口上按本地坐标放，压枪、走动时都不离开枪口。</summary>
        internal void PlayCatch(Transform muzzle)
        {
            Play(CatchSounds[take]);
            if (muzzle == null) return;
            if (glint == null)
            {
                glint = BossRushFxKit.CreateInactiveBurst(BossRushFxKit.Glint(SteelHead, 0.42f, 0.24f));
                if (glint == null) return;
                ParticleSystem.MainModule main = glint.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.stopAction = ParticleSystemStopAction.None;
            }
            glint.transform.SetParent(muzzle, false);
            glint.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            BossRushFxKit.StartBurst(glint, muzzle.position);
        }

        internal void End()
        {
            SetSmoke(false);
            if (band != null) band.Hide();
            if (rim != null) rim.Hide();
            if (edge != null) edge.Hide();
        }

        /// <summary>枪被收起或销毁：弧光立即撤，已经飘出去的烟留在原地散完。</summary>
        internal void Release()
        {
            if (band != null) band.Dispose();
            if (rim != null) rim.Dispose();
            if (edge != null) edge.Dispose();
            if (glint != null) UnityEngine.Object.Destroy(glint.gameObject);
            glint = null;
            if (smoke != null && smoke.gameObject.activeInHierarchy) BossRushFxKit.Release(smoke.gameObject, 0f, 1.2f, true);
            if (root != null) UnityEngine.Object.Destroy(root);
        }

        private void Play(string file)
        {
            if (root == null) return;
            string path = NewWeaponSfx.ResolvePath(file);
            if (path == null || !File.Exists(path)) return;
            object ignored;
            Exception error;
            if (!BossRushOfficialAudio.TryPostCustomSfx(path, root, false, out ignored, out error) && error != null)
                ModBehaviour.DevLog(DeagleSpinConfig.LogPrefix + "转枪声播放失败: " + error.Message);
        }
    }

    /// <summary>跟着枪口走的一段弧带：头宽尾尖，沿弧渐隐。网格建一次，每帧只改顶点与颜色。</summary>
    internal sealed class DeagleSpinArc
    {
        private const int Segments = 44;

        private readonly GameObject go;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly Vector3[] vertices = new Vector3[(Segments + 1) * 2];
        private readonly Color[] colors = new Color[(Segments + 1) * 2];
        private readonly float width, alpha;
        private readonly bool across;

        private DeagleSpinArc(GameObject go, Mesh mesh, MeshRenderer renderer, float width, float alpha, bool across)
        {
            this.go = go;
            this.mesh = mesh;
            this.renderer = renderer;
            this.width = width;
            this.alpha = alpha;
            this.across = across;
        }

        /// <param name="width">带宽占半径的比例，从枪口所在的外沿往里算；across 时是横着的总宽。</param>
        /// <param name="across">带子横在转圈平面上（顺着转轴展开），正对侧边看也有宽度。</param>
        internal static DeagleSpinArc Create(Transform parent, string name, float gain, float width, float alpha, bool across = false)
        {
            Material material = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.TrailStrip, BossRushFxBlend.Additive, gain);
            if (material == null) return null;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Mesh mesh = new Mesh { name = "DeagleSpinArc_" + name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            Vector2[] uv = new Vector2[(Segments + 1) * 2];
            int[] triangles = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                float t = i / (float)Segments;
                uv[i * 2] = new Vector2(t, 0f);
                uv[i * 2 + 1] = new Vector2(t, 1f);
                if (i == Segments) break;
                int v = i * 2, k = i * 6;
                triangles[k] = v; triangles[k + 1] = v + 1; triangles[k + 2] = v + 2;
                triangles[k + 3] = v + 2; triangles[k + 4] = v + 1; triangles[k + 5] = v + 3;
            }
            mesh.vertices = new Vector3[(Segments + 1) * 2];
            mesh.uv = uv;
            mesh.triangles = triangles;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            return new DeagleSpinArc(go, mesh, renderer, width, alpha, across);
        }

        internal void Draw(Vector3 center, float radius, float head, float tail, float strength, Color near, Color far)
        {
            if (strength <= 0.01f || Mathf.Abs(head - tail) < 1.5f)
            {
                Hide();
                return;
            }
            for (int i = 0; i <= Segments; i++)
            {
                float t = i / (float)Segments;                      // 0 = 尾，1 = 枪口
                float angle = Mathf.LerpUnclamped(tail, head, t) * Mathf.Deg2Rad;
                // 绕 X 轴正转：前方先朝下
                Vector3 direction = new Vector3(0f, -Mathf.Sin(angle), Mathf.Cos(angle));
                float taper = Mathf.Sin(Mathf.Clamp01(t * 1.12f) * Mathf.PI * 0.5f);
                Vector3 rimPoint = center + direction * radius;
                Vector3 half = Vector3.right * (radius * width * taper * 0.5f);
                vertices[i * 2] = across ? rimPoint - half : center + direction * (radius * (1f - width * taper));
                vertices[i * 2 + 1] = across ? rimPoint + half : rimPoint;
                Color c = Color.LerpUnclamped(far, near, t * t);
                float lead = 1f - Mathf.Clamp01((t - 0.94f) / 0.06f) * 0.65f;   // 枪口处略收，不顶出一条硬边
                c.a = alpha * strength * Mathf.Pow(t, 1.4f) * lead;
                colors[i * 2] = c;
                colors[i * 2 + 1] = c;
            }
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.RecalculateBounds();
            renderer.enabled = true;
        }

        internal void Hide()
        {
            if (renderer != null) renderer.enabled = false;
        }

        internal void Dispose()
        {
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            if (go != null) UnityEngine.Object.Destroy(go);
        }
    }
}
