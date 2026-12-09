// ============================================================================
// BeastHollowExhibits.cs - 地底百兽厅里的百兽：按生态站好，没打倒过的只是一团黑影，打倒过的有颜色、会动
// ============================================================================
// 造法同测试台陈列（BestiaryExhibit）：停 AI、无敌、不掉箱。全部由近到远一只一只造，画面外的收起来。
// 走近了才转头看你；远处站着的停掉角色逻辑（每只每帧约 0.5 毫秒），只留待机动作。
// 认没认识只看本槽击杀。展品外观用定稿的身形、着色与站姿，原生角色负责交互、名牌与实体。
// ============================================================================

using System;
using System.Collections.Generic;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using SodaCraft;
using TMPro;
using UnityEngine;

namespace BossRush
{
    /// <summary>一个站位。</summary>
    internal sealed class HollowSpot
    {
        internal BestiaryFamily Family;
        internal Vector3 Local, Facing;
        internal bool Known;
        internal BestiaryExhibit Exhibit;
        internal bool Asked;
        internal int FrozenIn = -1;
        internal Behaviour[] Brain;
        internal bool Resting;
        internal bool FixedDisplay;
        internal Transform Display;
        internal Vector3 Pivot;
        internal string Motion;
        internal float Phase, Hover, Attention;
        internal float AwakeUntil;
    }

    internal sealed class BeastHollowExhibits : IDisposable
    {
        private const float ShowMargin = 0.14f, HideMargin = 0.2f, BuildGap = 0.12f, LookWithin = 5.5f;

        /// <summary>陈列的比野外大一圈，从高处看得清。</summary>
        internal const float Size = 1.42f;
        internal readonly List<HollowSpot> Spots = new List<HollowSpot>();
        private readonly BeastHollowScenery scenery;
        private readonly Material shadow;
        private readonly Texture2D black;
        private readonly int scene;
        private bool closed, building;
        private float nextBuild, nextSweep;
        internal int Failed { get; private set; }
        internal int Ready { get; private set; }
        internal int KnownCount { get; private set; }

        internal BeastHollowExhibits(BeastHollowScenery scenery, int scene)
        {
            this.scenery = scenery;
            this.scene = scene;
            black = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            // Texture2D 是 sRGB 贴图。定稿的暗部是线性光值，先转 sRGB，凹凸才读得出来。
            Color charcoal = new Color(0.008f, 0.010f, 0.014f).gamma;
            for (int i = 0; i < 4; i++) black.SetPixel(i & 1, i >> 1, charcoal);
            black.Apply();
            shadow = new Material(Shader.Find("SodaCraft/SodaLit")) { name = "BossRush_HollowShadow" };
            shadow.SetTexture("_MainTex", black);
            shadow.SetFloat("_Smoothness", 0f);
            shadow.SetFloat("_Metallic", 0f);
            if (scenery.Layout.GetBool("silhouettes", false))
            {
                const int samples = 128;
                var rim = scenery.Own(new Texture2D(samples, 1, TextureFormat.RGBA32, false, true));
                rim.wrapMode = TextureWrapMode.Clamp;
                for (int i = 0; i < samples; i++)
                    rim.SetPixel(i, 0, Color.white * Mathf.Pow(i / (samples - 1f), 3f));
                rim.Apply(false, true);
                shadow.SetTexture("_EmissionMap", rim);
                shadow.SetColor("_EmissionColor", new Color(0.11f, 0.13f, 0.15f));
            }
            Plan();
        }

        private void Plan()
        {
            BestiarySaveData ledger = BestiaryLedger.Data;
            var left = new HashSet<string>(StringComparer.Ordinal);
            foreach (BestiaryFamily family in BestiaryData.Catalog.Families)
            {
                HollowStand stand;
                if (!scenery.Stands.TryGetValue(family.Id, out stand)) continue;
                bool known = BestiaryLedgerRules.Kills(ledger, family.Id) > 0;
                Spots.Add(new HollowSpot { Family = family, Known = known, Local = stand.At, Facing = stand.Facing });
                if (known) KnownCount++;
                else left.Add(family.Biome);
            }
            foreach (BestiaryBiome biome in BestiaryData.Catalog.Biomes) if (!left.Contains(biome.Id)) scenery.Brighten(biome.Id);
        }

        /// <summary>名字走友好角色的官方名牌：走近了浮在头顶，没碰上过的只有问号。</summary>
        private static void Name(HollowSpot spot, bool on)
        {
            Transform at = spot.Exhibit.Character.transform;
            if (!on) { NPCNameTagHelper.UnregisterOriginalHealthBarName(at); return; }
            string name = !spot.Known ? L10n.T("？？？", "???") : L10n.IsChinese ? spot.Family.NameCN : spot.Family.NameEN;
            NPCNameTagHelper.RegisterOriginalHealthBarName(at, name, 2.2f, BestiaryData.LogPrefix);
        }

        internal void Tick(Vector3 player, float now, float dt)
        {
            if (closed) return;
            if (now >= nextSweep)
            {
                nextSweep = now + 0.2f;
                Sweep(player, now);
            }
            foreach (HollowSpot spot in Spots)
            {
                BestiaryExhibit e = spot.Exhibit;
                if (e == null || e.Character == null || !e.Character.gameObject.activeSelf) continue;
                if (spot.FrozenIn > 0 && --spot.FrozenIn == 0)
                {
                    if (spot.Known) HideOriginal(e); else Freeze(spot);
                }
                if (!spot.Known) continue;
                if (spot.Display != null) Animate(spot, now, dt, player);
                else if (!spot.FixedDisplay) e.Frame(now, dt);
            }
            if (!building && now >= nextBuild) BuildNext(player).Forget();
        }

        private void Animate(HollowSpot spot, float now, float dt, Vector3 player)
        {
            float phase = spot.Phase;
            bool soft = spot.Motion == "ooze";
            float pulse = Mathf.Sin(now * (1.55f + .07f * phase) + phase);
            float lift = 0f, lean = 0f, turn = 0f;
            Vector3 delta = scenery.Local(player) - spot.Pivot;
            if (spot.Hover != 0f) { lift = .16f * Mathf.Sin(now * 1.26f + phase); turn = 8.6f * Mathf.Sin(now * .52f + phase); }
            else if (spot.Motion == "hop") lift = .22f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(now * 1.45f + phase)), 16f);
            else if (spot.Motion == "forage")
            {
                lean = 7.45f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(now * .87f + phase)), 5f);
                turn = 6.88f * Mathf.Sin(now * .56f + phase);
            }
            else if (spot.Motion == "mimic" && delta.sqrMagnitude < 16f) turn = 5.73f * Mathf.Sin(now * 4.6f + phase);
            delta.y = 0f;
            float attention = 0f;
            if (delta.sqrMagnitude < LookWithin * LookWithin && spot.Family.Slot != BestiarySlot.Lair)
                attention = Mathf.Clamp(Vector3.SignedAngle(spot.Facing, delta, Vector3.up), -18f, 18f);
            spot.Attention = Mathf.MoveTowards(spot.Attention, attention, 40f * dt);
            float breadth = 1f - pulse * (soft ? .054f : .011f);
            spot.Display.localScale = new Vector3(breadth, 1f + pulse * (soft ? .068f : .013f), breadth);
            spot.Display.localPosition = spot.Pivot + Vector3.up * lift;
            spot.Display.localRotation = Quaternion.AngleAxis(spot.Attention - turn, Vector3.up)
                * Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, spot.Facing));
        }

        /// <summary>画面里的亮出来，画面外的收起来；走到跟前的看着你。</summary>
        private void Sweep(Vector3 player, float now)
        {
            Camera camera = GameCamera.Instance.renderCamera;
            foreach (HollowSpot spot in Spots)
            {
                BestiaryExhibit e = spot.Exhibit;
                if (e == null || e.Character == null) continue;
                Vector3 at = scenery.World(spot.Local), view = camera.WorldToViewportPoint(at + Vector3.up);
                bool on = e.Character.gameObject.activeSelf;
                float margin = on ? HideMargin : ShowMargin;
                if (on != (view.x > -margin && view.x < 1f + margin && view.y > -margin && view.y < 1f + margin))
                {
                    e.Character.gameObject.SetActive(!on);
                    on = !on;
                    if (e.Body != null && !spot.FixedDisplay) e.Body.ShowTrail(on);
                    Name(spot, on);
                }
                if (!on) continue;
                bool close = Vector3.Distance(at, player) < LookWithin;
                if (spot.Known) e.Character.SetAimPoint(close ? player : at + scenery.Direction(spot.Facing) * 8f);
                // 黑影定住以后就不再醒。
                if (spot.Known ? close : spot.FrozenIn != 0) spot.AwakeUntil = now + 2f;
                Rest(spot, now > spot.AwakeUntil);
            }
        }

        private static void Rest(HollowSpot spot, bool rest)
        {
            if (rest == spot.Resting) return;
            spot.Resting = rest;
            foreach (Behaviour part in spot.Brain) if (part != null) part.enabled = !rest;
        }

        private async UniTaskVoid BuildNext(Vector3 player)
        {
            HollowSpot next = null;
            float best = float.MaxValue;
            foreach (HollowSpot spot in Spots)
            {
                if (spot.Asked) continue;
                float d = (scenery.World(spot.Local) - player).sqrMagnitude;
                if (d < best) { best = d; next = spot; }
            }
            if (next == null) { nextBuild = float.MaxValue; return; }
            next.Asked = true;
            building = true;
            BestiaryExhibit made = null;
            try
            {
                made = await BestiaryExhibit.Create(next.Family, scenery.World(next.Local), scenery.Direction(next.Facing), scene, false, delegate { return closed; });
                if (closed || made.Character == null)
                {
                    if (!closed) { Failed++; Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅少了一只 " + next.Family.Id + "：" + made.Error); }
                    made.Dispose();
                    return;
                }
                // 厅里谁也不打谁。
                made.Character.SetTeam(Teams.middle);
                float scale = next.Family.Slot == BestiarySlot.Lair ? 1.3f : next.Family.Slot == BestiarySlot.Event ? 1.35f : Size;
                made.Character.transform.localScale = Vector3.one * scale;
                string standMesh = null;
                var displays = scenery.Layout.GetObject("displays");
                var style = next.Known && displays != null ? displays.GetArray(next.Family.Id) : null;
                if (style != null && style.Count == 7) standMesh = "Known_" + next.Family.Id;
                else if (!next.Known && scenery.Layout.GetBool("silhouettes", false)) standMesh = "Shadow_" + next.Family.Id;
                else if (next.Family.Id == BestiaryLairRules.StackwormId) standMesh = scenery.Layout.GetString("stackworm", null);
                if (!string.IsNullOrEmpty(standMesh))
                {
                    Mesh display;
                    Texture2D texture;
                    scenery.Read(standMesh, false, out display, out texture);
                    string glow = style != null && style.Count == 7 && style[6].BoolValue ? standMesh + "_glow" : null;
                    Material surface = next.Known ? scenery.Lit(standMesh, texture, glow) : shadow;
                    Transform piece = scenery.Piece(standMesh, scenery.Root.transform, display, surface).transform;
                    if (style != null && style.Count == 7)
                    {
                        next.Display = piece;
                        next.Pivot = new Vector3(style[0].AsFloat(0f), style[1].AsFloat(0f), style[2].AsFloat(0f));
                        next.Motion = style[3].AsString("idle");
                        next.Phase = style[4].AsFloat(0f);
                        next.Hover = style[5].AsFloat(0f);
                        piece.localPosition = next.Pivot;
                        if (glow != null) surface.SetColor("_EmissionColor", Color.white * 1.6f);
                        next.FrozenIn = 20;
                    }
                    // 网格按自身边界裁剪，原角色继续提供交互和实体。
                    HideOriginal(made);
                    next.FixedDisplay = true;
                }
                next.Exhibit = made;
                Name(next, true);
                next.AwakeUntil = Time.time + 2f;
                var brain = new List<Behaviour> { made.Character };
                brain.AddRange(made.Character.GetComponentsInChildren<CharacterAnimationControl>(true));
                brain.AddRange(made.Character.GetComponentsInChildren<CharacterAnimationControl_MagicBlend>(true));
                next.Brain = brain.ToArray();
                Ready++;
                if (!next.Known)
                {
                    if (!next.FixedDisplay) Blacken(made);
                    next.FrozenIn = 20;
                }
            }
            catch (Exception e)
            {
                Failed++;
                if (made != null) made.Dispose();
                Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅少了一只 " + next.Family.Id + "：" + e.Message);
            }
            finally
            {
                building = false;
                nextBuild = Time.time + BuildGap;
            }
        }

        // ---------------- 黑影 ----------------

        private void Blacken(BestiaryExhibit e)
        {
            foreach (Renderer r in e.Character.GetComponentsInChildren<Renderer>(true)) Blacken(r);
            if (e.Body != null) foreach (Renderer r in e.Body.Renderers) if (r != null) Blacken(r);
            foreach (Light light in e.Character.GetComponentsInChildren<Light>(true)) light.enabled = false;
        }

        private void Blacken(Renderer r)
        {
            bool solid = r is MeshRenderer || r is SkinnedMeshRenderer;
            Material[] slots = solid && r.GetComponent<SodaPointLight>() == null && r.GetComponent<TMP_Text>() == null ? r.sharedMaterials : null;
            if (slots != null)
                for (int i = 0; slots != null && i < slots.Length; i++)
                    if (slots[i] != null && slots[i].renderQueue >= 2600) slots = null;
            if (slots == null)
            {
                r.forceRenderingOff = true;
                return;
            }
            for (int i = 0; i < slots.Length; i++) slots[i] = shadow;
            r.sharedMaterials = slots;
            r.SetPropertyBlock(null);
        }

        private static void HideOriginal(BestiaryExhibit e)
        {
            foreach (Renderer r in e.Character.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            foreach (Light light in e.Character.GetComponentsInChildren<Light>(true)) light.enabled = false;
            if (e.Body == null) return;
            e.Body.ShowTrail(false);
            foreach (Renderer r in e.Body.Renderers) if (r != null) r.forceRenderingOff = true;
        }

        private void Freeze(HollowSpot spot)
        {
            // 官方换装在头几帧还会补材质，再涂一遍再定住。
            BestiaryExhibit e = spot.Exhibit;
            if (spot.FixedDisplay) HideOriginal(e); else Blacken(e);
            foreach (Animator animator in e.Character.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (ParticleSystem ps in e.Character.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void Dispose()
        {
            closed = true;
            foreach (HollowSpot spot in Spots)
            {
                if (spot.Exhibit == null) continue;
                if (spot.Exhibit.Character != null) Name(spot, false);
                spot.Exhibit.Dispose();
                spot.Exhibit = null;
            }
            UnityEngine.Object.Destroy(shadow);
            UnityEngine.Object.Destroy(black);
        }
    }
}
