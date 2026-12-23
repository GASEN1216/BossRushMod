// ============================================================================
// WitchSignatureFx.cs - 幽灵女巫的两套演出：谢幕（必杀）与回旋镰
// ============================================================================
// 谢幕：起 = 一束冷白的光落在你脚下，四周被墨幕围暗；三个一模一样的身影滑步围拢，只有真身眼里有那道朱砂光。
//       承 = 光圈一收，三片刀路在地上亮出来，两片之间的黑处就是出路。
//       落 = 三道镰光从三面同时切过圆心，光一灭，两个影子塌成墨。
//       余 = 墨点慢慢落地，光圈暗下去。
// 回旋镰：她手里那把镰刀真的飞出去（手上的那把先收起来），贴地一条墨痕是去路；尽头悬半拍，回来的弧线先亮出来再飞。
// 影子是本体此刻的样子：每帧烤一次姿势，两个影子共用同一份网格，动作和真身一模一样。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>照着一个角色此刻的姿势画出来的影子（可以同时摆好几个）。蒙皮网格每帧烤一次、所有影子共用。</summary>
    internal sealed class BossFxMirror
    {
        private const int PartLimit = 28;

        private sealed class Part
        {
            internal Transform Source;
            internal Renderer Renderer;
            internal SkinnedMeshRenderer Skin;
            internal Mesh Baked;
            internal Transform[] Copies;
            internal MeshRenderer[] Drawn;
            /// <summary>露过面：之后真身就算被视野遮住，影子也照样站着。</summary>
            internal bool Seen;
        }

        private readonly Transform body;
        private readonly List<Part> parts = new List<Part>(PartLimit);
        private readonly int count;

        internal BossFxMirror(Transform parent, CharacterMainControl source, int copies)
        {
            body = source.transform;
            count = copies;
            if (source.characterModel == null) return;
            foreach (Renderer renderer in source.characterModel.GetComponentsInChildren<Renderer>(true))
            {
                if (parts.Count >= PartLimit) break;
                if (!renderer.enabled && !renderer.gameObject.activeInHierarchy || !BossSignatureFx.IsBody(renderer, true)) continue;
                SkinnedMeshRenderer skin = renderer as SkinnedMeshRenderer;
                MeshFilter filter = skin == null && renderer is MeshRenderer ? renderer.GetComponent<MeshFilter>() : null;
                if (skin != null ? skin.sharedMesh == null : filter == null || filter.sharedMesh == null) continue;
                Part part = new Part { Source = renderer.transform, Renderer = renderer, Skin = skin, Copies = new Transform[copies], Drawn = new MeshRenderer[copies] };
                Mesh mesh = skin != null ? (part.Baked = new Mesh()) : filter.sharedMesh;
                MaterialPropertyBlock look = null;
                if (renderer.HasPropertyBlock()) renderer.GetPropertyBlock(look = new MaterialPropertyBlock());
                for (int i = 0; i < copies; i++)
                {
                    GameObject go = new GameObject("MirrorPart");
                    go.layer = BossSignatureFx.CharacterLayer;
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer drawn = go.AddComponent<MeshRenderer>();
                    drawn.sharedMaterials = renderer.sharedMaterials;
                    if (look != null) drawn.SetPropertyBlock(look);
                    drawn.enabled = false;
                    part.Copies[i] = go.transform;
                    part.Drawn[i] = drawn;
                }
                parts.Add(part);
            }
        }

        /// <summary>这一帧的姿势（一帧一次）。</summary>
        internal void Bake()
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p.Skin != null) p.Skin.BakeMesh(p.Baked, true);
            }
        }

        /// <summary>把第 index 个影子摆到 at、转到 yaw（相对本体此刻的朝向换算）。</summary>
        internal void Place(int index, Vector3 at, float yaw, bool visible)
        {
            if (body == null || index < 0 || index >= count) return;
            Quaternion turn = Quaternion.Euler(0f, yaw - body.eulerAngles.y, 0f);
            for (int i = 0; i < parts.Count; i++)
            {
                Part p = parts[i];
                if (p.Drawn[index] == null) continue;
                if (!p.Seen && p.Renderer != null && p.Renderer.enabled && p.Renderer.gameObject.activeInHierarchy) p.Seen = true;
                bool on = visible && p.Seen && p.Source != null;
                p.Drawn[index].enabled = on;
                if (!on) continue;
                p.Copies[index].SetPositionAndRotation(at + turn * (p.Source.position - body.position), turn * p.Source.rotation);
                p.Copies[index].localScale = p.Skin != null ? Vector3.one : p.Source.lossyScale;
            }
        }

        internal void Release()
        {
            for (int i = 0; i < parts.Count; i++) if (parts[i].Baked != null) UnityEngine.Object.Destroy(parts[i].Baked);
            parts.Clear();
        }
    }

    internal sealed class CurtainCallFx : BossSignatureStage
    {
        private const float StageRadius = 8.5f;
        private readonly BossFxFan[] fans = new BossFxFan[BossSignatureRules.CurtainFigures];
        private readonly SpriteRenderer[] cuts = new SpriteRenderer[BossSignatureRules.CurtainFigures];
        private readonly SpriteRenderer[] arcs = new SpriteRenderer[BossSignatureRules.CurtainFigures];
        private readonly Vector3[] figures = new Vector3[BossSignatureRules.CurtainFigures];
        private readonly float[] arcRadius = new float[BossSignatureRules.CurtainFigures];
        private CharacterMainControl boss;
        private BossFxMirror mirror;
        private SpriteRenderer wash, spot, ring, fog;
        private float ringRadius, fogRadius;
        private ParticleSystem mist, ink, drops, sparks;
        private Light lamp;
        private int real;
        private float shown, lockedAt = -1f, landedAt = -1f, mistDebt;
        private bool shadowsGone;

        internal static CurtainCallFx Begin(CharacterMainControl boss, MonoBehaviour owner, Vector3 center, int realIndex)
        {
            if (boss == null) return null;
            CurtainCallFx fx = null;
            try
            {
                fx = Open<CurtainCallFx>("CurtainCall", center, owner, boss);
                fx.Build(boss, realIndex);
                return fx;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 谢幕演出: " + e.Message);
                if (fx != null) Destroy(fx.gameObject);
                return null;
            }
        }

        private void Build(CharacterMainControl source, int realIndex)
        {
            boss = source;
            real = realIndex;
            wash = BossSignatureFx.Wash(transform, StageRadius * 1.3f);
            fog = BossSignatureFx.Flat(transform, "Curtain", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, StageRadius, 0.01f, out fogRadius);
            spot = ArenaTrialsFx.FlatSoft(transform, "Spot", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            ring = BossSignatureFx.Flat(transform, "Ring", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 3f, 0.03f, out ringRadius);
            mist = BossSignatureFx.Hand(transform, "Mist", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 70,
                new Color(0.1f, 0.085f, 0.12f, 0.5f), 0.25f, 1.9f, 18f);
            ink = BossSignatureFx.Hand(transform, "Ink", BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 40,
                BossSignatureFx.A(BossSignatureFx.Ink, 0.92f), 0.04f, 1.5f, 50f);
            drops = BossSignatureFx.Hand(transform, "Drops", BestiaryFxTex.InkDrops2x2, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 60,
                BossSignatureFx.A(BossSignatureFx.Ink, 0.9f), 0.05f, 0.8f, 60f);
            if (drops != null) { ParticleSystem.MainModule main = drops.main; main.gravityModifier = 0.55f; }
            sparks = BossSignatureFx.Streaks(transform, "Sparks", 70, BossSignatureFx.MoonWhite, 0.05f);
            lamp = BossSignatureFx.Lamp(transform, Vector3.up * 3.2f, BossSignatureFx.MoonWhite, 10f);
            for (int i = 0; i < fans.Length; i++)
            {
                fans[i] = new BossFxFan(transform, "CutPath", BossSignatureRules.CurtainReach, BossSignatureRules.CurtainHalfAngle, BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 0.02f, 3, BestiaryFxTex.BrushRing);
                cuts[i] = ArenaTrialsFx.FlatSoft(transform, "Cut", BossRushFxBlend.Additive, BossRushFxKit.GainHot);
                arcs[i] = BossSignatureFx.Flat(transform, "Arc", BestiaryFxTex.BrushArc, BossRushFxBlend.Additive, BossRushFxKit.GainHot, 1f, 1.1f, out arcRadius[i]);
            }
        }

        /// <summary>身影从墨里站出来：真身那一处由她自己的瞬移烟盖着。</summary>
        internal void Appear(Vector3[] at)
        {
            if (this == null) return;
            if (mirror == null) mirror = new BossFxMirror(transform, boss, BossSignatureRules.CurtainFigures);
            for (int i = 0; i < figures.Length; i++)
            {
                figures[i] = at[i];
                Puff(at[i], 6, 1f);
            }
            shown = Mathf.Max(Age, 0.001f);
        }

        /// <summary>这一帧三个身影站在哪、圆心在哪。</summary>
        internal void Follow(Vector3 center, Vector3[] at)
        {
            if (this == null) return;
            transform.position = center;
            for (int i = 0; i < figures.Length; i++) figures[i] = at[i];
        }

        /// <summary>圆心锁死：三片刀路亮出来。</summary>
        internal void Lock()
        {
            if (this == null || lockedAt >= 0f) return;
            lockedAt = Age;
            for (int i = 0; i < fans.Length; i++)
            {
                Vector3 to = transform.position - figures[i];
                to.y = 0f;
                fans[i].Root.position = new Vector3(figures[i].x, transform.position.y + ArenaTrialsFx.GroundLift + 0.02f, figures[i].z);
                fans[i].Root.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : Vector3.forward);
            }
            BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, transform.position);
        }

        internal void Land()
        {
            if (Landed || this == null) return;
            Landed = true;
            landedAt = Age;
            Vector3 center = transform.position;
            for (int i = 0; i < figures.Length; i++)
            {
                Vector3 to = center - figures[i];
                to.y = 0f;
                to = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward;
                for (int s = 0; s < 9; s++)
                    BossSignatureFx.Put(sparks, center + Vector3.up * 0.9f - to * 0.5f, Quaternion.Euler(0f, UnityEngine.Random.Range(-26f, 26f), 0f) * to * UnityEngine.Random.Range(5f, 15f)
                        + Vector3.up * UnityEngine.Random.Range(0.5f, 4f), UnityEngine.Random.Range(0.05f, 0.1f), UnityEngine.Random.Range(0.3f, 0.6f));
                for (int s = 0; s < 7; s++)
                    BossSignatureFx.Put(drops, center + Vector3.up * UnityEngine.Random.Range(0.6f, 1.6f), Quaternion.Euler(0f, UnityEngine.Random.Range(-40f, 40f), 0f) * to * UnityEngine.Random.Range(2f, 8f)
                        + Vector3.up * UnityEngine.Random.Range(1f, 4f), UnityEngine.Random.Range(0.25f, 0.6f), UnityEngine.Random.Range(0.7f, 1.4f));
            }
            BossRushFxKit.PlayBurst(center + Vector3.up, BossRushFxKit.Glint(BossSignatureFx.MoonWhite, 4.5f, 0.16f));
            DragonKingFxShared.Shake(center, 0.75f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, center);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, center);
        }

        private void Puff(Vector3 at, int n, float size)
        {
            for (int i = 0; i < n; i++)
                BossSignatureFx.Put(ink, at + Vector3.up * UnityEngine.Random.Range(0.4f, 3f) + UnityEngine.Random.insideUnitSphere * 0.5f,
                    UnityEngine.Random.insideUnitSphere * 0.9f + Vector3.up * 0.3f, UnityEngine.Random.Range(1.6f, 2.6f) * size, UnityEngine.Random.Range(0.45f, 0.8f));
        }

        protected override void Tick(float dt)
        {
            float open = BossSignatureFx.Smooth(Age / 0.35f), t = landedAt >= 0f ? Age - landedAt : -1f;
            float gone = t < 0f ? 0f : BossSignatureFx.Smooth((t - 0.45f) / 1.9f);
            float locked = lockedAt < 0f ? 0f : Mathf.Clamp01((Age - lockedAt) / BossSignatureRules.CurtainLock);
            Vector3 center = transform.position;

            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.7f * open * (1f - gone));
            ArenaTrialsFx.Tint(fog, new Color(0.07f, 0.055f, 0.085f, 1f), 0.8f * open * (1f - gone));
            ArenaTrialsFx.Spin(fog, dt * 9f);
            // 追光：锁定时一收、发白；落刀那一下全灭，只剩刀光
            float spotRadius = Mathf.Lerp(3.6f, 2.3f, BossSignatureFx.EaseOut(locked));
            float dark = t < 0f ? 1f : 0.35f * (1f - gone);
            ArenaTrialsFx.SetRadius(spot, spotRadius, ArenaTrialsFx.SoftRadius);
            ArenaTrialsFx.Tint(spot, BossSignatureFx.MoonWhite, open * dark * Mathf.Lerp(0.2f, 0.36f, locked));
            ArenaTrialsFx.SetRadius(ring, spotRadius * 0.86f, ringRadius);
            ArenaTrialsFx.Tint(ring, BossSignatureFx.MoonWhite, open * dark * Mathf.Lerp(0.28f, 0.6f, locked));
            ArenaTrialsFx.Spin(ring, dt * Mathf.Lerp(14f, 60f, locked));
            if (lamp != null) lamp.intensity = t < 0f ? open * Mathf.Lerp(1.6f, 3f, locked) : t < 0.12f ? 8f : 1.4f * (1f - gone);

            for (int i = 0; i < fans.Length; i++)
            {
                Vector3 to = center - figures[i];
                to.y = 0f;
                to = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward;
                if (lockedAt >= 0f && t < 0f)
                {
                    float flash = 1f - Mathf.Clamp01((Age - lockedAt) / 0.18f);
                    // 刀光顺着将要挥的方向走一遍：走完就是落刀
                    fans[i].Paint(Color.Lerp(BossSignatureFx.Dusk, BossSignatureFx.MoonWhite, 0.35f + 0.65f * locked), 0.28f + 0.26f * locked + 0.2f * flash, Mathf.Min(0.995f, locked * 1.05f), 0.3f, -1f);
                }
                else if (t >= 0f) fans[i].Paint(BossSignatureFx.MoonWhite, 0.25f * (1f - BossSignatureFx.Smooth(t / 0.28f)), 1f, 0f);
                Cut(i, to, center, t);
            }
            Figures(dt, center, t);
            if (t > 2.6f) End(0.5f);
        }

        /// <summary>一道镰光：先是一条细亮的横切穿过圆心，跟着月牙扫过去，0.3 秒里收细熄掉。</summary>
        private void Cut(int i, Vector3 to, Vector3 center, float t)
        {
            if (cuts[i] == null) return;
            if (t < 0f || t > 0.42f)
            {
                ArenaTrialsFx.Tint(cuts[i], Color.clear, 0f);
                float ready = t < 0f && lockedAt >= 0f ? Mathf.Clamp01((Age - lockedAt) / BossSignatureRules.CurtainLock) : 0f;
                if (ready > 0f) Crescent(i, to, Mathf.Lerp(96f, 62f, BossSignatureFx.EaseOut(ready)), 0f, 0.1f + 0.28f * ready * ready);
                else ArenaTrialsFx.Tint(arcs[i], Color.clear, 0f);
                return;
            }
            float k = Mathf.Clamp01(t / 0.1f), fade = 1f - BossSignatureFx.Smooth((t - 0.08f) / 0.32f);
            Quaternion flat = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.down, to));
            float length = BossSignatureRules.CurtainReach * 2.1f * BossSignatureFx.EaseOut(k);
            cuts[i].transform.SetPositionAndRotation(center + Vector3.up * (0.9f + 0.12f * i) + to * (length * 0.5f - BossSignatureRules.CurtainDistance), flat);
            cuts[i].transform.localScale = new Vector3(length, 0.34f * fade + 0.02f, 1f);
            ArenaTrialsFx.Tint(cuts[i], BossSignatureFx.GoldWhite, fade);
            Crescent(i, to, Mathf.Lerp(62f, -62f, BossSignatureFx.EaseOut(t / 0.2f)), 1.1f, 0.9f * fade);
        }

        /// <summary>刀走的那道月牙。站定时先淡淡地举在起手的位置，落刀时从那里扫过去。</summary>
        private void Crescent(int i, Vector3 to, float swing, float height, float level)
        {
            if (arcs[i] == null) return;
            Vector3 facing = Quaternion.Euler(0f, swing, 0f) * to;
            arcs[i].transform.SetPositionAndRotation(figures[i] + Vector3.up * (height + ArenaTrialsFx.GroundLift + 0.03f), Quaternion.LookRotation(Vector3.down, facing));
            arcs[i].transform.localScale = Vector3.one * (BossSignatureRules.CurtainReach * 0.95f / Mathf.Max(0.01f, arcRadius[i]));
            ArenaTrialsFx.Tint(arcs[i], BossSignatureFx.MoonWhite, level);
        }

        private void Figures(float dt, Vector3 center, float t)
        {
            if (mirror == null) return;
            bool visible = shown > 0f && Age - shown > 0.06f && !shadowsGone;
            if (visible || boss != null && boss.Hidden) mirror.Bake();
            // 她站到你背后时官方不画她：这一场三个身影都得看得见，真身那个就由影子顶上
            bool unseen = boss != null && boss.Hidden;
            for (int i = 0; i < figures.Length; i++)
            {
                Vector3 to = center - figures[i];
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                mirror.Place(i, figures[i], yaw, i == real ? unseen && shown > 0f && t < 2f : visible);
            }
            if (t >= 0.3f && !shadowsGone)
            {
                shadowsGone = true;
                for (int i = 0; i < figures.Length; i++)
                {
                    if (i == real) continue;
                    Puff(figures[i], 9, 1.15f);
                    for (int s = 0; s < 8; s++)
                        BossSignatureFx.Put(drops, figures[i] + Vector3.up * UnityEngine.Random.Range(0.8f, 3f), UnityEngine.Random.insideUnitSphere * 1.6f, UnityEngine.Random.Range(0.3f, 0.6f), UnityEngine.Random.Range(0.8f, 1.5f));
                }
            }
            if (t > 0.9f || shown <= 0f) return;
            mistDebt += dt * 26f;
            while (mistDebt >= 1f)
            {
                mistDebt -= 1f;
                Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                BossSignatureFx.Put(mist, center + dir * UnityEngine.Random.Range(5.2f, 8.2f) + Vector3.up * UnityEngine.Random.Range(0.2f, 0.9f),
                    Vector3.Cross(Vector3.up, dir) * 0.8f + Vector3.up * 0.25f, UnityEngine.Random.Range(2f, 3.4f), UnityEngine.Random.Range(1.2f, 2f));
            }
        }

        protected override void OnEnding()
        {
            for (int i = 0; i < fans.Length; i++) if (fans[i] != null) fans[i].Paint(Color.clear, 0f, 1f, 0f);
            if (mirror != null) for (int i = 0; i < figures.Length; i++) mirror.Place(i, figures[i], 0f, false);
        }

        private void OnDestroy()
        {
            if (mirror != null) mirror.Release();
            for (int i = 0; i < fans.Length; i++) if (fans[i] != null) fans[i].Release();
        }
    }

    /// <summary>飞出去的那把镰刀：照手里那把的网格拼一把，躺平了转；手上的先不画，收回来再画。</summary>
    internal sealed class ScytheReturnFx : BossSignatureStage
    {
        private const int CurvePoints = 22;
        private readonly List<Renderer> hidden = new List<Renderer>(4);
        private readonly Vector3[] trail = new Vector3[14];
        private int trailCount;
        private Transform blade;
        private SpriteRenderer stroke, edgeLight, spinA, spinB, shadow;
        private float spinRadius, endRadius;
        private LineRenderer path, pathInk, tail;
        private SpriteRenderer end;
        private ParticleSystem mist, sparks;
        private Light lamp;
        private CharacterMainControl boss;
        private Vector3 from, to;
        private float warnSeconds = 1f, pathLevel, runDebt;
        private bool flying, returning, held = true;

        internal static ScytheReturnFx Begin(CharacterMainControl boss, MonoBehaviour owner, float windup)
        {
            if (boss == null) return null;
            ScytheReturnFx fx = null;
            try
            {
                fx = Open<ScytheReturnFx>("ScytheReturn", boss.transform.position, owner, boss);
                fx.Build(boss, windup);
                return fx;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 回旋镰演出: " + e.Message);
                if (fx != null) Destroy(fx.gameObject);
                return null;
            }
        }

        private void Build(CharacterMainControl source, float windup)
        {
            boss = source;
            warnSeconds = Mathf.Max(0.1f, windup);
            SafetySeconds = 5f;
            float visible;
            stroke = BossSignatureFx.Flat(transform, "Stroke", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0f, out visible);
            edgeLight = BossSignatureFx.Flat(transform, "EdgeLight", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 1f, 0.01f, out visible);
            pathInk = BossSignatureFx.Line(transform, "PathInk", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, BossSignatureRules.ScytheHitRadius * 2f, 2);
            path = BossSignatureFx.Line(transform, "Path", BossRushFxBlend.Additive, BossRushFxKit.GainHot, 0.14f, 4);
            Lane(pathInk);
            Lane(path);
            end = BossSignatureFx.Flat(transform, "End", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, BossSignatureRules.ScytheHitRadius, 0.03f, out endRadius);
            tail = BossSignatureFx.Line(transform, "Tail", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 1.1f, 5);
            if (tail != null) tail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            mist = BossSignatureFx.Hand(transform, "Mist", BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 40,
                new Color(0.12f, 0.1f, 0.15f, 0.55f), 0.1f, 1.7f, 50f);
            sparks = BossSignatureFx.Streaks(transform, "Sparks", 60, BossSignatureFx.MoonWhite, 0.045f);

            GameObject root = new GameObject("Blade");
            root.transform.SetParent(transform, false);
            blade = root.transform;
            Copy(source, root.transform);
            shadow = ArenaTrialsFx.FlatSoft(transform, "Shadow", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            ArenaTrialsFx.SetRadius(shadow, 1.5f, ArenaTrialsFx.SoftRadius);
            spinA = BossSignatureFx.Flat(blade, "SpinA", BestiaryFxTex.BrushArc, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 2.35f, -0.05f, out spinRadius);
            spinB = BossSignatureFx.Flat(blade, "SpinB", BestiaryFxTex.BrushArc, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 2f, 0f, out spinRadius);
            if (spinB != null) spinB.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * spinB.transform.localRotation;
            lamp = BossSignatureFx.Lamp(blade, Vector3.zero, BossSignatureFx.MoonWhite, 5f);
            root.SetActive(false);
        }

        /// <summary>照手里那把的网格拼一把：最长的一边躺平，最薄的一边朝上，重心放到转轴上。</summary>
        private void Copy(CharacterMainControl source, Transform root)
        {
            Transform agent = source.CurrentHoldItemAgent != null ? source.CurrentHoldItemAgent.transform : null;
            if (agent == null) return;
            GameObject model = new GameObject("Model");
            model.transform.SetParent(root, false);
            Bounds bounds = new Bounds();
            bool any = false;
            foreach (MeshRenderer renderer in agent.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter filter = renderer.enabled ? renderer.GetComponent<MeshFilter>() : null;
                if (filter == null || filter.sharedMesh == null) continue;
                GameObject part = new GameObject("Part");
                part.layer = BossSignatureFx.CharacterLayer;
                part.transform.SetParent(model.transform, false);
                part.transform.localPosition = Quaternion.Inverse(agent.rotation) * (renderer.transform.position - agent.position);
                part.transform.localRotation = Quaternion.Inverse(agent.rotation) * renderer.transform.rotation;
                part.transform.localScale = renderer.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                MeshRenderer drawn = part.AddComponent<MeshRenderer>();
                drawn.sharedMaterials = renderer.sharedMaterials;
                hidden.Add(renderer);
                Bounds local = filter.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = local.center + Vector3.Scale(local.extents, new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f));
                    Vector3 p = part.transform.localPosition + part.transform.localRotation * Vector3.Scale(part.transform.localScale, corner);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            if (!any) return;
            Vector3 size = bounds.size;
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            int wide = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            if (thin == wide) wide = (thin + 1) % 3;
            Vector3 up = Vector3.zero, forward = Vector3.zero;
            up[thin] = 1f;
            forward[wide] = 1f;
            Quaternion lay = Quaternion.Inverse(Quaternion.LookRotation(forward, up));
            model.transform.localRotation = lay;
            model.transform.localPosition = -(lay * bounds.center);
        }

        internal void Aim(Vector3 origin, Vector3 target)
        {
            if (this == null || flying) return;
            from = origin;
            to = target;
        }

        internal void Throw()
        {
            if (this == null || flying) return;
            flying = true;
            held = false;
            for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = false;
            blade.position = from + Vector3.up * 1.15f;
            blade.gameObject.SetActive(true);
            trailCount = 0;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, from);
        }

        /// <summary>这一帧镰刀在哪（贴地坐标）。</summary>
        internal void Move(Vector3 at, float dt)
        {
            if (this == null || !flying) return;
            Vector3 p = at + Vector3.up * 1.15f;
            runDebt += (p - blade.position).magnitude;
            blade.position = p;
            blade.Rotate(0f, -1150f * dt, 0f, Space.World);
            if (trailCount < trail.Length) trailCount++;
            for (int i = trailCount - 1; i > 0; i--) trail[i] = trail[i - 1];
            trail[0] = p;
            while (runDebt > 0.7f)
            {
                runDebt -= 0.7f;
                BossSignatureFx.Put(mist, p + UnityEngine.Random.insideUnitSphere * 0.5f, UnityEngine.Random.insideUnitSphere * 0.5f + Vector3.up * 0.3f, UnityEngine.Random.Range(1.1f, 1.9f), UnityEngine.Random.Range(0.5f, 0.9f));
                Vector3 off = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                BossSignatureFx.Put(sparks, p + off * 1.2f, Vector3.Cross(Vector3.up, off) * -7f + Vector3.up, 0.06f, 0.35f);
            }
        }

        /// <summary>回程的弧线先亮出来，再飞。</summary>
        internal void ShowReturn(Vector3 bend, Vector3 home)
        {
            if (this == null || returning) return;
            returning = true;
            pathLevel = 1f;
            float start = BossSignatureRules.ScytheOut + BossSignatureRules.ScytheHover;
            Vector3 tip = blade.position;
            for (int l = 0; l < 2; l++)
            {
                LineRenderer line = l == 0 ? pathInk : path;
                if (line == null) continue;
                line.positionCount = CurvePoints;
                for (int i = 0; i < CurvePoints; i++)
                {
                    float x, z;
                    float t = start + BossSignatureRules.ScytheBack * Mathf.Min(0.999f, i / (float)(CurvePoints - 1));
                    BossSignatureRules.ScytheAt(t, from.x, from.z, tip.x, tip.z, bend.x, bend.z, home.x, home.z, out x, out z);
                    line.SetPosition(i, new Vector3(x, home.y + ArenaTrialsFx.GroundLift + 0.02f * l, z));
                }
            }
            BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, tip);
        }

        internal void Catch()
        {
            if (this == null || !flying) return;
            flying = false;
            Restore();
            Landed = true;
            Vector3 at = blade.position;
            blade.gameObject.SetActive(false);
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(BossSignatureFx.MoonWhite, 1.8f, 0.14f));
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, at);
            End(0.5f);
        }

        private void Restore()
        {
            if (held) return;
            held = true;
            for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].enabled = true;
        }

        protected override void Tick(float dt)
        {
            float k = Mathf.Clamp01(Age / warnSeconds);
            Vector3 dir = to - from;
            dir.y = 0f;
            float length = dir.magnitude;
            dir = length > 0.01f ? dir / length : Vector3.forward;
            float y = from.y + ArenaTrialsFx.GroundLift;
            if (stroke != null)
            {
                float drawn = length * BossSignatureFx.EaseOut(k / 0.75f);
                Brush(stroke, new Vector3(from.x, y - 0.01f, from.z), dir, drawn, BossSignatureFx.Ink, returning ? 0f : 0.8f, dt);
                Brush(edgeLight, new Vector3(from.x, y, from.z), dir, drawn, BossSignatureFx.MoonWhite, returning ? 0f : 0.05f + 0.17f * k * k, dt);
            }
            if (end != null)
            {
                end.transform.position = new Vector3(to.x, y + 0.02f, to.z);
                ArenaTrialsFx.Tint(end, BossSignatureFx.MoonWhite, returning ? 0f : 0.2f + 0.45f * k);
                ArenaTrialsFx.Spin(end, -dt * 240f);
            }
            if (!returning && path != null)
            {
                path.positionCount = 2;
                path.SetPosition(0, new Vector3(from.x, y, from.z));
                path.SetPosition(1, new Vector3(from.x, y, from.z) + dir * (length * BossSignatureFx.EaseOut(k)));
                pathLevel = 0.25f + 0.5f * k;
            }
            else pathLevel = Mathf.MoveTowards(pathLevel, 0.25f, dt * 1.6f);
            ArenaTrialsFx.Tint(path, BossSignatureFx.MoonWhite, pathLevel);
            ArenaTrialsFx.Tint(pathInk, BossSignatureFx.Ink, returning ? 0.55f * pathLevel + 0.12f : 0f);
            if (shadow != null)
            {
                shadow.transform.position = new Vector3(blade.position.x, y, blade.position.z);
                ArenaTrialsFx.Tint(shadow, BossSignatureFx.Ink, flying ? 0.55f : 0f);
            }
            ArenaTrialsFx.Tint(spinA, BossSignatureFx.MoonWhite, 0.8f);
            ArenaTrialsFx.Tint(spinB, BossSignatureFx.Dusk, 0.9f);
            if (lamp != null) lamp.intensity = 2.4f;
            if (tail != null)
            {
                tail.positionCount = flying ? trailCount : 0;
                for (int i = 0; i < tail.positionCount; i++) tail.SetPosition(i, trail[i]);
                tail.startColor = BossSignatureFx.A(BossSignatureFx.MoonWhite, 0.4f);
                tail.endColor = BossSignatureFx.A(BossSignatureFx.Dusk, 0f);
            }
        }

        /// <summary>回程那条道两头收、中间宽，像一笔带过去的墨。</summary>
        private static void Lane(LineRenderer line)
        {
            if (line != null) line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.25f, 0.85f), new Keyframe(0.6f, 1f), new Keyframe(1f, 0.45f));
        }

        private static void Brush(SpriteRenderer r, Vector3 start, Vector3 dir, float run, Color color, float level, float dt)
        {
            if (r == null) return;
            Vector3 size = r.sprite.bounds.size;
            r.transform.SetPositionAndRotation(start + dir * (run * 0.5f), Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.down, dir)));
            r.transform.localScale = new Vector3(Mathf.Max(0.01f, run) * 1.16f / size.x, BossSignatureRules.ScytheHitRadius * 2f / (size.y * 0.21f), 1f);
            float now = r.color.a;
            r.color = BossSignatureFx.A(color, Mathf.MoveTowards(now, level, dt * (level > now ? 4f : 1.5f)));
        }

        protected override void OnEnding() { Restore(); if (blade != null) blade.gameObject.SetActive(false); if (tail != null) tail.positionCount = 0; }
        private void OnDestroy() { Restore(); }
    }
}
