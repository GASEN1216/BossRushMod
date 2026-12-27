// ============================================================================
// ZheyueDragonFx.cs - 折月的龙影：岚君的头、身、尾缩小了接成一条，驮着人沿折痕飞
// ============================================================================
// 模型就用岚君自己那三件（StormLordBody.Folder）：都朝 +Z，轴线过原点。粗细按接口那一处的断面量，不能按外框——
// 角和骨刺都在框里，按外框居中会接歪。缺件时不拿别的顶：
// 记一条错误，人照样飞，只剩墨气和刀光。
// 身子跟着颈口走过的路走，按离头的距离取点；拐角磨圆一点，再加一点游动。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZheyueDragonFx : MonoBehaviour
    {
        private const int Bones = 18, TrunkParts = 3, TrailMax = 220;
        private const float Radius = 0.27f, RiseLoops = 1.15f;
        private static readonly int TintId = Shader.PropertyToID("_MaskTint"), GlowId = Shader.PropertyToID("_EmissionColor");

        private readonly Transform[] bones = new Transform[Bones];
        private readonly Vector3[] nodes = new Vector3[Bones], work = new Vector3[Bones];
        private readonly List<Vector3> trail = new List<Vector3>(TrailMax);
        private readonly List<Renderer> skins = new List<Renderer>(2);
        private MaterialPropertyBlock block;
        private Transform root, head;
        private Mesh trunk;
        private LineRenderer ridge;
        private ParticleSystem ink, gilt;
        private int leases;
        private float length, spacing, skullSize;
        private readonly SpriteRenderer[] eyes = new SpriteRenderer[3];
        /// <summary>两侧的眼睛（岚君头模自己的坐标，米），额上那只用 StormLordBody.EyeLocal。</summary>
        private static readonly Vector3 SideEye = new Vector3(0.68f, 0.45f, 3.95f);

        private enum Phase { Hidden, Rising, Flying, Leaving }
        private Phase phase;
        private float age, riseFor, scale = 1f, scaleTo = 1f, scaleRate, shown, glow, travelled, clock;
        private Vector3 joint, facing = Vector3.forward, wanted = Vector3.forward, riseAt, leaveSpeed;

        // ---- 停顿时目标身上的一点寒光 ----
        private SpriteRenderer across, down, spark;
        private Transform omenOn;
        private Vector3 omenAt;
        private float omenAge = -1f, omenFor;

        internal bool Ready { get { return trunk != null; } }

        internal static ZheyueDragonFx Create(Transform parent)
        {
            GameObject go = new GameObject("Zheyue_Dragon");
            go.transform.SetParent(parent, false);
            ZheyueDragonFx fx = go.AddComponent<ZheyueDragonFx>();
            try { fx.Build(); }
            catch (Exception e)
            {
                Debug.LogError("[BossRush] [ERROR] " + ZheyueConfig.LogPrefix + "龙影模型取不到，这次飞没有龙: " + e.Message);
                fx.Drop();
            }
            return fx;
        }

        internal void Dispose()
        {
            Drop();
            if (this != null) Destroy(gameObject);
        }

        private void OnDestroy() { Drop(); }

        private void Drop()
        {
            if (root != null) Destroy(root.gameObject);
            root = null;
            skins.Clear();
            if (trunk != null) Destroy(trunk);
            trunk = null;
            while (leases > 0) { leases--; BestiaryBodyAssets.Release(); }
        }

        // ====================================================================
        // 拼身子
        // ====================================================================

        private void Build()
        {
            block = new MaterialPropertyBlock();
            Effects();
            Mesh headMesh, bodyMesh, tailMesh;
            Material headLook = Borrow("head", out headMesh), bodyLook = Borrow("body", out bodyMesh), tailLook = Borrow("tail", out tailMesh);
            root = new GameObject("Body").transform;
            root.SetParent(transform, false);
            float girth = Girth(bodyMesh, 0f), size = Radius / girth;
            trunk = Weave(bodyMesh, tailMesh, size, Mathf.Clamp(Girth(headMesh, 0f) / girth, 0.45f, 1.1f), Mathf.Clamp(Girth(tailMesh, tailMesh.bounds.max.z) / girth, 0.3f, 0.95f));
            skullSize = size;
            for (int i = 0; i < Bones; i++)
            {
                bones[i] = new GameObject("Bone" + i).transform;
                bones[i].SetParent(root, false);
            }
            GameObject body = new GameObject("Trunk");
            body.transform.SetParent(root, false);
            SkinnedMeshRenderer skin = body.AddComponent<SkinnedMeshRenderer>();
            skin.bones = bones;
            skin.rootBone = bones[0];
            skin.sharedMesh = trunk;
            skin.sharedMaterials = new[] { bodyLook, tailLook };
            skin.quality = SkinQuality.Bone2;
            skin.updateWhenOffscreen = false;
            skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 24f);
            skins.Add(skin);
            head = new GameObject("Head").transform;
            head.SetParent(root, false);
            GameObject skull = new GameObject("Skull");
            skull.transform.SetParent(head, false);
            skull.transform.localScale = Vector3.one * size;
            skull.AddComponent<MeshFilter>().sharedMesh = headMesh;
            MeshRenderer face = skull.AddComponent<MeshRenderer>();
            face.sharedMaterial = headLook;
            skins.Add(face);
            for (int i = 0; i < eyes.Length; i++) eyes[i] = BossSignatureFx.Board(head, "Eye" + i, BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            root.gameObject.SetActive(false);
        }

        private Material Borrow(string part, out Mesh mesh)
        {
            GameObject template = BestiaryBodyAssets.AcquireColliderFile(StormLordBody.Folder + part + ".brcm");
            leases++;
            mesh = template.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            return template.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
        }

        /// <summary>z 那一处的断面半径：横着最宽和肚子最低取平均，背上的骨刺不算。量法和 StormLordBody 一致。</summary>
        private static float Girth(Mesh mesh, float z)
        {
            float wide = 0.1f, deep = 0.1f;
            foreach (Vector3 p in mesh.vertices)
            {
                if (Mathf.Abs(p.z - z) > 0.2f) continue;
                wide = Mathf.Max(wide, Mathf.Abs(p.x));
                deep = Mathf.Max(deep, -p.y);
            }
            return (wide + deep) * 0.5f;
        }

        /// <summary>几节龙身加一条尾巴接成一张蒙皮网格，顺 −Z 往后排。</summary>
        private Mesh Weave(Mesh body, Mesh tail, float size, float neck, float end)
        {
            Bounds bb = body.bounds, tb = tail.bounds;
            float run = bb.size.z * size, trunkLong = run * TrunkParts, tailLong = tb.size.z * size;
            length = trunkLong + tailLong;
            spacing = length / (Bones - 1);
            Vector3[] bv = body.vertices, bn = body.normals, tv = tail.vertices, tn = tail.normals;
            Vector2[] bu = body.uv, tu = tail.uv;
            int[] bi = body.triangles, ti = tail.triangles;
            int total = bv.Length * TrunkParts + tv.Length;
            var v = new Vector3[total];
            var n = new Vector3[total];
            var u = new Vector2[total];
            var w = new BoneWeight[total];
            var front = new int[bi.Length * TrunkParts];
            var back = new int[ti.Length];
            for (int s = 0; s < TrunkParts; s++)
            {
                int at = s * bv.Length;
                for (int i = 0; i < bv.Length; i++)
                {
                    float from = (s + (bb.max.z - bv[i].z) / bb.size.z) * run, k = from / trunkLong;
                    float g = size * (k < 0.3f ? Mathf.Lerp(neck, 1f, Mathf.SmoothStep(0f, 1f, k / 0.3f)) : Mathf.Lerp(1f, end, Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.7f)));
                    float tuck = Mathf.Clamp01(1f - from / (1.1f * size));   // 最前面一截收细，插进颈口的鳞里，不露断面
                    from -= 0.5f * size * tuck;
                    g *= 1f - 0.16f * tuck;
                    v[at + i] = new Vector3(bv[i].x * g, bv[i].y * g, -from);
                    n[at + i] = bn[i];
                    u[at + i] = bu[i];
                    w[at + i] = Weight(from);
                }
                for (int i = 0; i < bi.Length; i++) front[s * bi.Length + i] = bi[i] + at;
            }
            int tailAt = TrunkParts * bv.Length;
            for (int i = 0; i < tv.Length; i++)
            {
                float from = trunkLong - 0.35f * size + (tb.max.z - tv[i].z) / tb.size.z * (tailLong + 0.35f * size);
                v[tailAt + i] = new Vector3(tv[i].x * size, tv[i].y * size, -from);
                n[tailAt + i] = tn[i];
                u[tailAt + i] = tu[i];
                w[tailAt + i] = Weight(from);
            }
            for (int i = 0; i < ti.Length; i++) back[i] = ti[i] + tailAt;
            var mesh = new Mesh { name = "BossRush_ZheyueDragon" };
            if (total > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v;
            mesh.normals = n;
            mesh.uv = u;
            mesh.boneWeights = w;
            var bind = new Matrix4x4[Bones];
            for (int i = 0; i < Bones; i++) bind[i] = Matrix4x4.Translate(new Vector3(0f, 0f, i * spacing));
            mesh.bindposes = bind;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(front, 0);
            mesh.SetTriangles(back, 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>三只朱砂眼，和剑上那颗龙头一样；重劈前亮一截。</summary>
        private void Eyes(float level)
        {
            Quaternion view = BossSignatureFx.ViewRotation();
            for (int i = 0; i < eyes.Length; i++)
            {
                if (eyes[i] == null) continue;
                Vector3 at = i == 2 ? StormLordBody.EyeLocal : new Vector3((i == 0 ? 1f : -1f) * SideEye.x, SideEye.y, SideEye.z);
                BossSignatureFx.Face(eyes[i], view, (i == 2 ? 0.6f : 1.1f) * skullSize, (i == 2 ? 1.1f : 0.8f) * skullSize, ZheyueConfig.Cinnabar, 0.85f * level);
                eyes[i].transform.position = head.TransformPoint(at * skullSize) + view * Vector3.back * 0.12f;
            }
        }

        private BoneWeight Weight(float from)
        {
            float f = Mathf.Clamp(from / spacing, 0f, Bones - 1.001f);
            int i = (int)f;
            var w = new BoneWeight { boneIndex0 = i, boneIndex1 = i + 1, weight1 = f - i };
            w.weight0 = 1f - w.weight1;
            return w;
        }

        private void Effects()
        {
            ink = BossSignatureFx.Hand(transform, "InkBreath", BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 140,
                new Color(ZheyueConfig.Ink.r, ZheyueConfig.Ink.g, ZheyueConfig.Ink.b, 0.62f), 0.08f, 1.9f, 50f);
            gilt = BossSignatureFx.Streaks(transform, "Gilt", 120, ZheyueConfig.Gold, 0.045f);
            ridge = ArenaTrialsFx.GroundLine(transform, "Ridge", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.06f, 5);
            if (ridge != null)
            {
                ridge.alignment = LineAlignment.View;
                ridge.widthCurve = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0f));
                ridge.enabled = false;
            }
            Sprite dot = BossRushFxKit.GetShapeSprite(BossRushParticleShape.GlowDot);
            across = BossSignatureFx.Board(transform, "OmenAcross", dot, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            down = BossSignatureFx.Board(transform, "OmenDown", dot, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            spark = BossSignatureFx.Board(transform, "OmenStar", BossRushFxKit.GetShapeSprite(BossRushParticleShape.Star), BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            Omen(false);
        }

        // ====================================================================
        // 控制器说了算
        // ====================================================================

        /// <summary>收剑：龙影绕着人盘上来，到脚下为止。</summary>
        internal void Rise(Vector3 at, Vector3 toward, float seconds)
        {
            phase = Phase.Rising;
            age = clock = 0f;
            riseFor = Mathf.Max(0.05f, seconds - 0.14f);
            riseAt = at;
            toward.y = 0f;
            wanted = facing = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward;
            scale = scaleTo = 1f;
            glow = 0f;
            shown = 0f;
            trail.Clear();
            joint = Coil(0f);
            Push(joint);
            if (root != null) root.gameObject.SetActive(true);
            if (ridge != null) ridge.enabled = root != null;
        }

        private Vector3 Coil(float k)
        {
            float start = Mathf.Atan2(facing.z, facing.x), a = start - (1f - k) * RiseLoops * Mathf.PI * 2f, r = Mathf.Lerp(1.7f, 0.05f, k * k);
            return riseAt + new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(-0.5f, 0.12f, k), Mathf.Sin(a) * r);
        }

        /// <summary>人这一刻在哪、朝哪：颈口就在脚下。</summary>
        internal void Steer(Vector3 at, Vector3 dir, bool falling)
        {
            if (phase == Phase.Hidden || phase == Phase.Leaving) return;
            phase = Phase.Flying;
            if (dir.sqrMagnitude > 1e-4f) wanted = dir.normalized;
            Vector3 to = at + wanted * 0.2f - Vector3.up * (Radius * scale + 0.03f);
            leaveSpeed = Time.deltaTime > 0f ? Vector3.ClampMagnitude((to - joint) / Time.deltaTime, 16f) : leaveSpeed;
            Push(to);
        }

        internal void Swell(float to, float seconds)
        {
            scaleTo = to;
            scaleRate = Mathf.Abs(to - scale) / Mathf.Max(0.01f, seconds);
            glow = 1f;
        }

        internal void Leave()
        {
            if (phase == Phase.Hidden || phase == Phase.Leaving) return;
            phase = Phase.Leaving;
            age = 0f;
            leaveSpeed.y = 0f;
            if (leaveSpeed.sqrMagnitude < 9f) leaveSpeed = facing * 6f;
            leaveSpeed += Vector3.up * 3.5f;
        }

        private void Push(Vector3 to)
        {
            Vector3 step = to - joint;
            float far = step.magnitude;
            travelled += far;
            // 一帧能走一米多：中间补点，身子拐弯才不缺角
            int cuts = Mathf.Clamp(Mathf.CeilToInt(far / 0.25f), 1, 40);
            for (int i = 1; i <= cuts; i++) trail.Add(joint + step * ((float)i / cuts));
            if (trail.Count > TrailMax) trail.RemoveRange(0, trail.Count - TrailMax);
            joint = to;
        }

        // ====================================================================
        // 每帧
        // ====================================================================

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (omenAge >= 0f) Twinkle(dt);
            if (phase == Phase.Hidden) return;
            age += dt;
            clock += dt;
            scale = Mathf.MoveTowards(scale, scaleTo, scaleRate * dt);
            glow = Mathf.MoveTowards(glow, 0f, dt * 2.2f);
            float thin = 0f;
            if (phase == Phase.Rising)
            {
                float k = Mathf.Clamp01(age / riseFor);
                Vector3 to = Coil(k);
                if (dt > 0f && (to - joint).sqrMagnitude > 1e-6f) wanted = (to - joint).normalized;
                Push(to);
                shown = Mathf.Max(shown, k * 0.75f);
            }
            else if (phase == Phase.Flying) shown = Mathf.MoveTowards(shown, 1f, dt * 4f);
            else
            {
                thin = Mathf.Clamp01(age / 0.42f);
                wanted = leaveSpeed.normalized;
                Push(joint + leaveSpeed * dt * (1f - 0.5f * thin));
                if (thin >= 1f) { Hide(); return; }
            }
            if (dt > 0f) facing = Vector3.Slerp(facing, wanted, 1f - Mathf.Exp(-26f * dt)).normalized;
            Lay(thin);
            Breathe(thin);
        }

        private void Hide()
        {
            phase = Phase.Hidden;
            if (root != null) root.gameObject.SetActive(false);
            if (ridge != null) ridge.enabled = false;
            trail.Clear();
        }

        private void Lay(float thin)
        {
            float step = spacing * scale;
            if (step <= 0f) step = 0.36f * scale;
            // 沿走过的路往回取点
            int seg = trail.Count - 1;
            Vector3 cursor = joint;
            nodes[0] = joint;
            float need = step;
            int at = 1;
            while (at < Bones && seg >= 0)
            {
                float leg = Vector3.Distance(cursor, trail[seg]);
                if (leg < need) { need -= leg; cursor = trail[seg]; seg--; continue; }
                cursor = Vector3.Lerp(cursor, trail[seg], need / leg);
                nodes[at++] = cursor;
                need = step;
            }
            for (; at < Bones; at++) nodes[at] = at < 2 ? joint - facing * step : nodes[at - 1] + (nodes[at - 1] - nodes[at - 2]);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 1; i < Bones - 1; i++) work[i] = nodes[i] * 0.5f + (nodes[i - 1] + nodes[i + 1]) * 0.25f;
                for (int i = 1; i < Bones - 1; i++) nodes[i] = work[i];
            }
            for (int i = 1; i < Bones; i++)
            {
                float far = i / (Bones - 1f);
                Vector3 back = (nodes[i - 1] - nodes[i]).normalized, side = Vector3.Cross(Vector3.up, back);
                nodes[i] += side * (Mathf.Sin(clock * 11f - i * 0.75f) * 0.13f * far * scale) + Vector3.up * (Mathf.Sin(clock * 8f - i * 0.6f) * 0.09f * far * scale + 0.10f * far);
            }
            if (root == null) return;
            for (int i = 0; i < Bones; i++)
            {
                Vector3 look = i == 0 ? facing : nodes[i - 1] - nodes[i];
                if (look.sqrMagnitude < 1e-6f) look = facing;
                bones[i].position = nodes[i];
                bones[i].rotation = Quaternion.LookRotation(look, Vector3.up);
                // 从头往尾长出来，走的时候从尾往头收成一缕墨
                float far = i / (Bones - 1f), grown = Mathf.Clamp01((shown * 1.25f - far) / 0.25f), kept = Mathf.Clamp01(((1f - thin) * 1.3f - far) / 0.3f);
                bones[i].localScale = Vector3.one * Mathf.Max(0.001f, scale * grown * kept);
            }
            head.position = nodes[0];
            head.rotation = Quaternion.LookRotation(facing, Vector3.up);
            head.localScale = Vector3.one * Mathf.Max(0.001f, scale * Mathf.Clamp01(shown * 6f) * Mathf.Clamp01((1f - thin) * 2.2f));
            Eyes(Mathf.Clamp01(shown * 3f) * (1f - thin) * (0.7f + 0.3f * glow));
            Color hot = Color.Lerp(new Color(0.02f, 0.055f, 0.05f, 1f), new Color(0.55f, 0.40f, 0.16f, 1f), glow * glow);
            for (int i = 0; i < skins.Count; i++)
            {
                block.Clear();
                block.SetColor(TintId, Color.Lerp(new Color(0.62f, 0.80f, 0.78f, 1f), Color.white, glow));
                block.SetColor(GlowId, hot);
                skins[i].SetPropertyBlock(block);
            }
            if (ridge == null) return;
            if (ridge.positionCount != Bones) ridge.positionCount = Bones;
            for (int i = 0; i < Bones; i++) ridge.SetPosition(i, nodes[i] + Vector3.up * (Radius * 1.05f * bones[i].localScale.x));
            ridge.widthMultiplier = 0.05f * scale * (1f + 1.5f * glow);
            ArenaTrialsFx.Tint(ridge, Color.Lerp(ZheyueConfig.Gold, ZheyueConfig.MoonWarm, glow), (0.5f + 0.5f * glow) * Mathf.Clamp01(shown * 2f) * (1f - thin));
        }

        private void Breathe(float thin)
        {
            int puffs = Mathf.Min(8, Mathf.FloorToInt(travelled / 0.42f));
            travelled -= puffs * 0.42f;
            if (phase == Phase.Leaving) puffs = Mathf.Max(puffs, 2);
            for (int i = 0; i < puffs; i++)
            {
                int n = UnityEngine.Random.Range(0, Bones);
                if (n > Bones * shown) continue;
                Vector3 off = UnityEngine.Random.insideUnitSphere * 0.3f * scale;
                BossSignatureFx.Put(ink, nodes[n] + off, off * 1.6f + Vector3.up * 0.5f, UnityEngine.Random.Range(0.7f, 1.35f) * scale, UnityEngine.Random.Range(0.3f, 0.6f));
                if ((i & 1) == 0) BossSignatureFx.Put(gilt, nodes[n] + Vector3.up * Radius * scale, off * 3f + Vector3.up * 1.3f, UnityEngine.Random.Range(0.04f, 0.07f), UnityEngine.Random.Range(0.2f, 0.4f));
            }
        }

        // ====================================================================
        // 刀光、寒光、重劈
        // ====================================================================

        /// <summary>沿折痕的一道刀光。</summary>
        internal void Slash(ZheyueFold fold, float seconds)
        {
            ZheyueSlashLight.Draw(transform, fold.Start + Vector3.up * 0.75f, fold.End + Vector3.up * 0.75f, 0.30f, 0.16f + seconds * 0.4f, ZheyueConfig.Moon);
        }

        /// <summary>重劈前那半秒：目标身上一点十字寒光。</summary>
        internal void Omen(Transform on, Vector3 at, float seconds)
        {
            omenOn = on;
            omenAt = at;
            omenAge = 0f;
            omenFor = seconds;
        }

        private void Omen(bool on)
        {
            if (across != null) across.enabled = on;
            if (down != null) down.enabled = on;
            if (spark != null) spark.enabled = on;
        }

        private void Twinkle(float dt)
        {
            omenAge += dt;
            float k = omenAge / omenFor;
            if (k >= 1f || across == null || down == null) { omenAge = -1f; Omen(false); return; }
            if (omenOn != null) omenAt = omenOn.position;
            float open = Mathf.Sin(Mathf.PI * Mathf.Clamp01((k - 0.12f) / 0.8f));
            Omen(open > 0.01f);
            Quaternion view = BossSignatureFx.ViewRotation();
            Vector3 at = omenAt + Vector3.up * 1.05f - view * Vector3.forward * 1.2f;
            across.transform.position = down.transform.position = at;
            BossSignatureFx.Face(across, view, 3.4f * open, 0.085f, ZheyueConfig.MoonWarm, open);
            BossSignatureFx.Face(down, view, 0.075f, 1.9f * open, ZheyueConfig.MoonWarm, open);
            if (spark == null) return;
            spark.transform.position = at;
            BossSignatureFx.Face(spark, view * Quaternion.Euler(0f, 0f, 45f + 30f * k), 0.55f * open, 0.55f * open, ZheyueConfig.Moon, 0.8f * open);
        }

        /// <summary>重劈落下：一道长刀光，鎏金火星顺刀向喷，墨往两边溅。</summary>
        internal static void Cleave(Transform stage, Vector3 at, Vector3 dir, bool hit)
        {
            Vector3 body = at + Vector3.up * 0.8f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            ZheyueSlashLight.Draw(stage, body - dir * 5.5f, body + dir * 6.5f, 0.95f, 0.30f, ZheyueConfig.MoonWarm);
            ZheyueSlashLight.Draw(stage, body - dir * 4f + Vector3.up * 0.12f, body + dir * 8f + Vector3.up * 0.12f, 0.24f, 0.38f, ZheyueConfig.Gold);
            BossRushFxBurst gold = BossRushFxKit.Sparks(ZheyueConfig.Gold, hit ? 52 : 26);
            gold.Direction = dir + Vector3.up * 0.32f;
            gold.Cone = 24f;
            gold.SpeedMin = 9f;
            gold.SpeedMax = 21f;
            gold.SizeMin = 0.07f;
            gold.SizeMax = 0.13f;
            gold.LifeMin = 0.25f;
            gold.LifeMax = 0.6f;
            gold.Drag = 3.2f;
            gold.Gravity = 0.9f;
            BossRushFxKit.PlayBurst(body, gold);
            BossRushFxBurst wet = BossRushFxKit.Dust(ZheyueConfig.Ink, 12);
            BestiaryFxAtlas.Use(ref wet, BestiaryFxTex.InkDrops2x2);
            wet.Core = wet.Main = new Color(ZheyueConfig.Ink.r, ZheyueConfig.Ink.g, ZheyueConfig.Ink.b, 0.9f);
            wet.FlatOnGround = wet.Radial = false;
            wet.SizeMin = 0.3f;
            wet.SizeMax = 0.75f;
            wet.SpeedMin = 3f;
            wet.SpeedMax = 8f;
            wet.LifeMin = 0.3f;
            wet.LifeMax = 0.55f;
            wet.Gravity = 1.4f;
            wet.GrowTo = 0.7f;
            BossRushFxKit.PlayBurst(body, wet);
            BossRushFxBurst dust = BossRushFxKit.Dust(new Color(0.42f, 0.38f, 0.33f, 0.5f), 10);
            dust.SpeedMin = 3f;
            dust.SpeedMax = 6.5f;
            BossRushFxKit.PlayBurst(at + Vector3.up * 0.1f, dust);
            if (hit) BossRushFxKit.PlayBurst(body, BossRushFxKit.Glint(ZheyueConfig.MoonWarm, 3.4f, 0.14f));
            ArenaTrialsFx.Flash(body, ZheyueConfig.Gold, 2.8f, 10f, 0.24f);
        }

        /// <summary>打在一个目标身上的那一下。</summary>
        internal static void Contact(Vector3 at, Vector3 dir, ZheyueCut cut)
        {
            if (cut == ZheyueCut.Heavy || cut == ZheyueCut.Shatter)
            {
                BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(ZheyueConfig.MoonWarm, cut == ZheyueCut.Heavy ? 2.2f : 1.7f, 0.12f));
                return;
            }
            bool quick = cut == ZheyueCut.Quick;
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(quick ? ZheyueConfig.Moon : ZheyueConfig.Gold, quick ? 1.5f : 1.15f, 0.09f));
            BossRushFxBurst spray = BossRushFxKit.Sparks(quick ? ZheyueConfig.MoonWarm : ZheyueConfig.Cinnabar, quick ? 11 : 8);
            spray.Direction = dir + Vector3.up * 0.4f;
            spray.Cone = 30f;
            spray.SpeedMin = 5f;
            spray.SpeedMax = 11f;
            BossRushFxKit.PlayBurst(at, spray);
        }
    }

    /// <summary>一道刀光：中间宽、两头尖，一亮就收窄。</summary>
    internal sealed class ZheyueSlashLight : MonoBehaviour
    {
        private LineRenderer line;
        private float width, seconds, age;
        private Color color;

        internal static void Draw(Transform stage, Vector3 from, Vector3 to, float width, float seconds, Color color)
        {
            Material strip = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.TrailStrip, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            if (strip == null || stage == null) return;
            GameObject go = new GameObject("Zheyue_Slash");
            go.transform.SetParent(stage, false);
            ZheyueSlashLight light = go.AddComponent<ZheyueSlashLight>();
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.sharedMaterial = strip;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.positionCount = 5;
            for (int i = 0; i < 5; i++) line.SetPosition(i, Vector3.Lerp(from, to, i / 4f));
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0f, 0f, 1.6f), new Keyframe(0.6f, 1f, 0f, 0f), new Keyframe(1f, 0f, -4f, 0f));
            line.sortingOrder = 7;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            light.line = line;
            light.width = width;
            light.seconds = seconds;
            light.color = color;
            light.Paint();
        }

        private void LateUpdate()
        {
            age += Time.deltaTime;
            if (age >= seconds) { Destroy(gameObject); return; }
            Paint();
        }

        private void Paint()
        {
            float k = age / seconds, open = Mathf.Clamp01(k / 0.18f), shut = 1f - Mathf.Clamp01((k - 0.25f) / 0.75f);
            line.widthMultiplier = Mathf.Max(0.001f, width * Mathf.Lerp(0.5f, 1f, open) * shut * shut);
            ArenaTrialsFx.Tint(line, color, Mathf.Clamp01(shut * 1.4f));
        }
    }
}
