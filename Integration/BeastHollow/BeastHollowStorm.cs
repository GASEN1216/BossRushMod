// ============================================================================
// BeastHollowStorm.cs - 百兽厅里岚潮来的四位：沉锚、脱轨、长帆各站一处，岚君在尾端云海里盘旋
// ============================================================================
// 模型直接用它们打架时那一套（Assets/Bestiary/Bodies），这里只摆姿势：不建角色、不带受击体、不出招。
// 没打倒过的和别的百兽一样只是一团黑影，但眼睛亮着；打倒过的有颜色、会动。岚君不论认不认识都在底下游。
// 岚君借 StormLordBody.Parts 的蒙皮和 StormLordSpine 的脊线，整条在一个缩小的架子里算；人不在天空岛附近就整个停掉。
// 少一件模型只少那一位，厅照常逛。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal sealed class BeastHollowStorm : IDisposable
    {
        internal const int Lord = 3;
        private const float Size = 0.62f, NameWithin = 11f, NameOut = 13f;
        private static readonly Color EyeColor = new Color(0.78f, 0.88f, 1f);
        /// <summary>从物体朝镜头的方向（厅内坐标），眼里的光往前挪一点，不会被眼眶吃掉。</summary>
        private static readonly Vector3 TowardCamera = new Vector3(-0.177f, 0.819f, -0.546f);

        private sealed class Guest
        {
            internal StormEnvoyKind Kind;
            internal StormEnvoyRig Rig;
            internal bool Known, Named;
            internal Transform Root;
            internal Transform[] Parts;
            internal Transform Stand;
            internal Vector3 At;
            internal float Phase;
        }

        private readonly BeastHollowScenery scenery;
        private readonly Material shadow;
        private readonly List<Guest> guests = new List<Guest>();
        private readonly int beaten;
        private readonly HollowDragon dragon;
        private ParticleSystem eyes;
        private readonly ParticleSystem.Particle[] glints = new ParticleSystem.Particle[8];
        private int leases;
        private bool closed;
        private float nextName;

        /// <summary>岚君的龙身（尾端的实机检查用）。</summary>
        internal HollowDragon Dragon { get { return dragon; } }

        /// <summary>dragon 由会话先建好、和布景一起读模型，也由会话收走。</summary>
        internal BeastHollowStorm(BeastHollowScenery scenery, Material shadow, HollowDragon dragon)
        {
            this.scenery = scenery;
            this.shadow = shadow;
            this.dragon = dragon;
            beaten = StormEnvoyHost.Beaten();
        }

        internal bool Knows(int who) { return (beaten & 1 << who) != 0; }

        /// <summary>第几位真的摆出来了。少一件模型就少一位，地图上也不写它。</summary>
        internal bool Placed(int who)
        {
            if (who == Lord) return dragon.Placed;
            foreach (Guest guest in guests) if ((int)guest.Kind == who) return true;
            return false;
        }

        /// <summary>第几位叫什么；没打倒过的只有问号。</summary>
        internal string Name(int who)
        {
            if (!Knows(who)) return L10n.T("？？？", "???");
            if (who == Lord) return StormLordHost.DisplayName;
            StormEnvoyDen den = StormEnvoyHost.DenOf((StormEnvoyKind)who);
            return L10n.T(den.NameCN, den.NameEN);
        }

        /// <summary>这处群系里站着第几位；没有就是 -1。天空岛除了长帆还有底下的岚君。</summary>
        internal static int In(string biome)
        {
            StormEnvoyDen den = StormEnvoyHost.DenIn(biome);
            return den == null ? -1 : (int)den.Kind;
        }

        // ---------------- 搭起来 ----------------

        /// <summary>在入场的画面扭曲后面做，一帧一件。</summary>
        internal IEnumerator Build()
        {
            foreach (BossRushJsonValue row in scenery.Layout.GetArray("storm"))
            {
                float[] v = BeastHollowScenery.Numbers(row);
                int kind = Array.IndexOf(StormEnvoyRules.Ids, row.Items[0].AsString(null));
                if (kind < 0) continue;
                var guest = new Guest { Kind = (StormEnvoyKind)kind, Known = Knows(kind), At = BeastHollowScenery.Point(v, 1), Phase = 1.7f * kind };
                guest.Rig = StormEnvoyRig.Of(guest.Kind);
                // 脱轨在野外拖着三节车厢，厅里只停得下车头和煤水车。
                int count = guest.Kind == StormEnvoyKind.Derail ? 2 : guest.Rig.Files.Length;
                guest.Parts = new Transform[count];
                float yaw = v[4] * Mathf.Deg2Rad;
                guest.Root = Child(scenery.Root.transform, "Storm_" + StormEnvoyRules.Ids[kind]);
                guest.Root.localPosition = guest.At + Vector3.up * v[5];
                guest.Root.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Sin(yaw), 0f, -Mathf.Cos(yaw)));
                guest.Root.localScale = Vector3.one * Size;
                bool whole = true;
                for (int i = 0; i < count && whole; i++)
                {
                    whole = Add(guest, i);
                    yield return null;
                }
                if (!whole) { UnityEngine.Object.Destroy(guest.Root.gameObject); continue; }
                Stand(guest);
                Wisps(guest);
                if (guest.Known && guest.Kind == StormEnvoyKind.Derail) Smoke(guest);
                Pose(guest, 0f);
                if (!guest.Known) Outline(guest);
                guests.Add(guest);
            }
            Material halo = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, 1f);
            eyes = BossRushFxKit.CreateEmitter("StormEyes", scenery.Root.transform, Vector3.zero, halo, glints.Length, false);
            if (eyes != null) eyes.Play();
            while (!dragon.Settled) yield return null;
            dragon.Assemble(Knows(Lord) ? null : Plain());
        }

        /// <summary>会扭会弯的那条不描边：描边的明暗是按定格姿势算好的。</summary>
        private Material Plain()
        {
            Material plain = scenery.Own(new Material(shadow) { name = "BossRush_HollowShadowPlain" });
            plain.SetTexture("_EmissionMap", null);
            plain.SetColor("_EmissionColor", Color.black);
            return plain;
        }

        /// <summary>黑影的边缘光认网格坐标：越侧对镜头越亮。每一部件照自己站定的朝向算一份。</summary>
        private void Outline(Guest guest)
        {
            Vector3 toCamera = scenery.Root.transform.TransformDirection(TowardCamera);
            foreach (Transform part in guest.Parts)
            {
                MeshFilter filter = part.GetComponent<MeshFilter>();
                Mesh copy = scenery.Own(UnityEngine.Object.Instantiate(filter.sharedMesh));
                Vector3[] normals = copy.normals;
                var uv = new Vector2[normals.Length];
                for (int k = 0; k < uv.Length; k++) uv[k] = new Vector2(1f - Mathf.Clamp01(Vector3.Dot(part.TransformDirection(normals[k]), toCamera)), 0.5f);
                copy.uv = uv;
                filter.sharedMesh = copy;
            }
        }

        private bool Add(Guest guest, int i)
        {
            try
            {
                GameObject template = BestiaryBodyAssets.AcquireColliderFile(StormEnvoyBody.Folder + StormEnvoyRules.Ids[(int)guest.Kind] + "/" + guest.Rig.Files[i] + ".brcm");
                leases++;
                int parent = guest.Rig.Parent[i];
                Transform part = Child(parent < 0 ? guest.Root : guest.Parts[parent], guest.Rig.Files[i]);
                part.localPosition = guest.Rig.At[i];
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = template.GetComponentInChildren<MeshFilter>(true).sharedMesh;
                Material skin = guest.Rig.Skin[i] == i ? template.GetComponentInChildren<MeshRenderer>(true).sharedMaterial
                    : guest.Parts[guest.Rig.Skin[i]].GetComponent<MeshRenderer>().sharedMaterial;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = guest.Known ? skin : shadow;
                guest.Parts[i] = part;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅少了一位 " + guest.Kind + "：" + e.Message);
                return false;
            }
        }

        /// <summary>看得见的大块头拦得住人。站着的用墙那一层（考古学家会绕开），飘着的跟别的百兽一样只在脚下立一根。</summary>
        private void Stand(Guest guest)
        {
            var go = new GameObject("Stand_" + StormEnvoyRules.Ids[(int)guest.Kind]);
            guest.Stand = go.transform;
            guest.Stand.SetParent(scenery.Root.transform, false);
            guest.Stand.localPosition = guest.At;
            guest.Stand.localRotation = guest.Root.localRotation;
            if (guest.Kind == StormEnvoyKind.Longsail)
            {
                go.layer = LayerMask.NameToLayer("Character");
                var post = go.AddComponent<CapsuleCollider>();
                post.radius = 0.55f;
                post.height = 3f;
                post.center = Vector3.up * 1.5f;
                return;
            }
            go.layer = scenery.WallLayer;
            foreach (StormEnvoyRig.Slab slab in guest.Rig.Slabs)
            {
                if (slab.On >= guest.Parts.Length) continue;
                Pose(guest, 0f);
                Transform part = guest.Parts[slab.On];
                var solid = new GameObject("Solid") { layer = scenery.WallLayer };
                solid.transform.SetParent(guest.Stand, false);
                solid.transform.position = part.TransformPoint(slab.At);
                solid.transform.rotation = part.rotation;
                solid.AddComponent<BoxCollider>().size = slab.Size * Size;
            }
        }

        /// <summary>脚下缠着一圈岚气，和别的百兽区分开。</summary>
        private void Wisps(Guest guest)
        {
            Material material = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, 1f);
            ParticleSystem ps = BossRushFxKit.CreateEmitter("StormWisps", guest.Stand, Vector3.up * 0.25f, material, 26, false);
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.62f, 0.7f, 0.95f, 0.22f);
            main.prewarm = true;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.5f;
            shape.radiusThickness = 0.35f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 5f;
            ParticleSystem.VelocityOverLifetimeModule drift = ps.velocityOverLifetime;
            drift.enabled = true;
            drift.orbitalY = 0.55f;
            drift.y = 0.12f;
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.5f));
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = BossRushFxKit.FadeGradient(Color.white, Color.white, new Color(1f, 1f, 1f, 0f), 0.3f);
            ps.Play();
        }

        private void Smoke(Guest guest)
        {
            Material material = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, 1f);
            ParticleSystem ps = BossRushFxKit.CreateEmitter("Smoke", guest.Parts[0], new Vector3(0.12f, 3.05f, 0.95f), material, 24, true);
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = true;        // 走远会整组关掉，再打开得自己接着冒
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.36f, 0.35f, 0.38f, 0.4f);
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 5f;
            ParticleSystem.VelocityOverLifetimeModule drift = ps.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = 0.3f;
            drift.y = 0.9f;
            drift.z = 0.1f;
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 3f));
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = BossRushFxKit.FadeGradient(Color.white, Color.white, new Color(1f, 1f, 1f, 0f), 0.12f);
            ps.Play();
        }

        // ---------------- 每帧 ----------------

        internal void Tick(Vector3 player, float now, float dt)
        {
            Vector3 local = scenery.Local(player);
            int lit = 0;
            foreach (Guest guest in guests)
            {
                float away = Flat(local - guest.At);
                bool near = away < 30f;
                if (guest.Root.gameObject.activeSelf != near) guest.Root.gameObject.SetActive(near);
                if (!near) { if (guest.Named) Tag(guest, false); continue; }
                if (guest.Known) Pose(guest, now);
                for (int i = 0; i < guest.Rig.Eyes.Length; i++)
                    Glint(ref lit, guest.Parts[guest.Rig.EyeOn].TransformPoint(guest.Rig.Eyes[i]), guest.Rig.EyeSize * Size * 1.7f, now, guest.Phase);
                if (now >= nextName && away < (guest.Named ? NameOut : NameWithin) != guest.Named) Tag(guest, !guest.Named);
            }
            if (now >= nextName) nextName = now + 0.2f;
            dragon.Tick(local, now, dt, Name(Lord));
            if (dragon.Awake)
                for (int i = 0; i < 3; i++) Glint(ref lit, dragon.Eye(i), i == 2 ? 0.95f : 0.6f, now, i);
            if (eyes != null) eyes.SetParticles(glints, lit);
        }

        private void Glint(ref int lit, Vector3 world, float size, float now, float phase)
        {
            if (lit >= glints.Length) return;
            // 半天眨一回。
            float blink = Mathf.Clamp01(Mathf.Abs((now + phase * 3.1f) % 6.3f - 0.12f) / 0.12f), pulse = blink * (0.82f + 0.18f * Mathf.Sin(now * 1.7f + phase));
            glints[lit].position = scenery.Local(world) + TowardCamera * 0.3f;
            glints[lit].startSize = size * (0.7f + 0.3f * pulse);
            glints[lit].startColor = new Color(EyeColor.r, EyeColor.g, EyeColor.b, pulse);
            glints[lit].startLifetime = glints[lit].remainingLifetime = 60f;
            lit++;
        }

        private void Tag(Guest guest, bool on)
        {
            guest.Named = on;
            if (!on) { NPCNameTagHelper.UnregisterOriginalHealthBarName(guest.Stand); return; }
            NPCNameTagHelper.RegisterOriginalHealthBarName(guest.Stand, Name((int)guest.Kind), guest.Kind == StormEnvoyKind.Longsail ? 3.6f : 3.2f, BestiaryData.LogPrefix);
        }

        /// <summary>站着时的小动作：吊臂晃、链子慢半拍、车头喘气、翅膀扇。</summary>
        private static void Pose(Guest guest, float now)
        {
            Transform[] p = guest.Parts;
            float t = now + guest.Phase;
            switch (guest.Kind)
            {
                case StormEnvoyKind.Anchor:
                    p[0].localRotation = Quaternion.Euler(1.4f * Wave(t, 0.7f), 2.4f * Wave(t, 0.31f), 1.8f * Wave(t, 0.53f));
                    p[1].localRotation = Quaternion.Euler(0f, 6f * Wave(t, 0.41f), 4f * Wave(t, 0.6f));
                    p[2].localRotation = Quaternion.Euler(8f * Wave(t - 0.7f, 0.95f), 0f, 7f * Wave(t - 1.2f, 0.6f));
                    p[3].localRotation = Quaternion.Euler(0f, 5f * Wave(t + 2f, 0.37f), 4f * Wave(t + 1f, 0.55f));
                    p[4].localRotation = Quaternion.Euler(6f * Wave(t, 0.88f), 0f, 6f * Wave(t - 0.4f, 0.55f));
                    p[5].localRotation = Quaternion.Euler(8f * Wave(t - 0.6f, 0.88f), 0f, 8f * Wave(t - 1f, 0.55f));
                    break;
                case StormEnvoyKind.Derail:
                    // 车头歪在前面，煤水车拐着接在后头，一看就是出了轨的。
                    float puff = Mathf.Pow(Mathf.Max(0f, Wave(t, 2.6f)), 6f);
                    p[0].localPosition = new Vector3(0f, 0.02f + 0.045f * puff, 1.1f);
                    p[0].localRotation = Quaternion.Euler(-1.2f * puff, 8f, 1.5f + 0.7f * Wave(t, 5.2f));
                    p[1].localPosition = new Vector3(-0.24f, 0.02f, -0.62f);
                    p[1].localRotation = Quaternion.Euler(0f, 27f, -2f + 0.5f * Wave(t - 0.3f, 5.2f));
                    break;
                default:
                    float s = Mathf.Sin(t * 2.3f + 0.35f * Mathf.Sin(t * 2.3f)), open = 8f + 17f * s;
                    p[0].localPosition = new Vector3(0f, 0.12f * -Mathf.Cos(t * 2.3f) + 0.16f * Wave(t, 0.6f), 0f);
                    p[0].localRotation = Quaternion.Euler(3f * Wave(t, 0.5f), 7f * Wave(t, 0.27f), 3f * Wave(t, 0.39f));
                    p[1].localRotation = Quaternion.Euler(-2f * s, 13f * Wave(t, 0.43f), -2f * Wave(t, 0.39f));
                    p[2].localRotation = Quaternion.Euler(0f, 6f, open);
                    p[3].localRotation = Quaternion.Euler(0f, -6f, -open);
                    p[4].localRotation = Quaternion.Euler(8f + 4f * s, 0f, 0f);
                    p[5].localRotation = Quaternion.Euler(8f + 4f * s + 4f * Wave(t, 1.1f), 0f, 0f);
                    break;
            }
        }

        private static float Wave(float t, float speed) { return Mathf.Sin(t * speed); }
        private static float Flat(Vector3 d) { return Mathf.Sqrt(d.x * d.x + d.z * d.z); }

        internal static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>你身边是第几位；岚君要站到浮岛上、它正好在底下才算。没有就是 -1。</summary>
        internal int Beside(Vector3 player, float within)
        {
            Vector3 local = scenery.Local(player);
            foreach (Guest guest in guests) if (Flat(local - guest.At) < within) return (int)guest.Kind;
            return dragon.Awake && local.z > 56f && Flat(local - dragon.At) < 15f ? Lord : -1;
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            foreach (Guest guest in guests) if (guest.Named && guest.Stand != null) Tag(guest, false);
            guests.Clear();
            for (; leases > 0; leases--) BestiaryBodyAssets.Release();
        }
    }
}
