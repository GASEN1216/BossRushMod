// ============================================================================
// BeastHollowExhibits.cs - 地底百兽厅里的百兽：按生态站好，没打倒过的只是一团黑影，打倒过的有颜色、会动
// ============================================================================
// 按离玩家的距离逐帧摆好。定稿网格自己表现动作，独立的站位提供实体和姓名，无需在底下再造一只全套角色。
// 没有定稿网格的旧布局才走测试台的 BestiaryExhibit：停 AI、无敌、不掉箱。认没认识只看本槽击杀。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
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
        internal Vector3 Local, World, Facing;
        internal bool Known;
        internal BestiaryExhibit Exhibit;
        internal bool Asked;
        internal int FrozenIn = -1;
        internal Behaviour[] Brain;
        internal bool Resting;
        internal bool Visible;
        internal Transform Anchor;
        internal Transform Display;
        internal Renderer Skin;
        internal float Reach;
        internal bool Hidden;
        internal Vector3 Pivot;
        internal string Motion;
        internal float Phase, Hover, Attention;
        internal float AwakeUntil;
    }

    internal sealed class BeastHollowExhibits : IDisposable
    {
        // 一份正在上传时，下一份可以在后台解码。队列长度同时限制工作线程与待上传数据的数量。
        private const int ReadAhead = 2;
        private const float ShowMargin = 0.14f, HideMargin = 0.2f, ActorBuildGap = 0.12f, LookWithin = 5.5f;

        /// <summary>陈列的比野外大一圈，从高处看得清。</summary>
        internal const float Size = 1.42f;
        internal readonly List<HollowSpot> Spots = new List<HollowSpot>();
        private readonly List<HollowSpot> active = new List<HollowSpot>();
        private readonly BeastHollowScenery scenery;
        private readonly string directory;
        private readonly List<DisplayRead> pending = new List<DisplayRead>(ReadAhead);
        private readonly Plane[] edges = new Plane[6];
        private readonly Material shadow;
        private readonly Texture2D black;
        private readonly int scene;
        private bool closed, stopped, building;
        private float nextBuild, nextSweep;
        internal int Failed { get; private set; }
        /// <summary>没认识的那一身黑。岚潮来的几位也穿它。</summary>
        internal Material Shadow { get { return shadow; } }
        internal int Ready { get; private set; }
        internal int KnownCount { get; private set; }

        internal BeastHollowExhibits(BeastHollowScenery scenery, int scene)
        {
            this.scenery = scenery;
            directory = BeastHollowScenery.FileAt(BeastHollowScenery.ChunkDir);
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
                Spots.Add(new HollowSpot { Family = family, Known = known, Local = stand.At, World = scenery.World(stand.At), Facing = stand.Facing });
                if (known) KnownCount++;
                else left.Add(family.Biome);
            }
            foreach (BestiaryBiome biome in BestiaryData.Catalog.Biomes) if (!left.Contains(biome.Id)) scenery.Brighten(biome.Id);
        }

        /// <summary>名字走友好角色的官方名牌：走近了浮在头顶，没碰上过的只有问号。</summary>
        private static void Name(HollowSpot spot, bool on)
        {
            Transform at = spot.Anchor;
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
            Cull();
            Vector3 localPlayer = scenery.Local(player);
            foreach (HollowSpot spot in active)
            {
                if (spot.Display != null)
                {
                    Animate(spot, now, dt, localPlayer);
                    continue;
                }
                BestiaryExhibit e = spot.Exhibit;
                if (e == null || e.Character == null) continue;
                if (spot.FrozenIn > 0 && --spot.FrozenIn == 0) Freeze(spot);
                if (spot.Known) e.Frame(now, dt);
            }
            if (!stopped && !building && now >= nextBuild) BuildNext(player);
        }

        private static void Animate(HollowSpot spot, float now, float dt, Vector3 localPlayer)
        {
            float phase = spot.Phase;
            bool soft = spot.Motion == "ooze";
            float pulse = Mathf.Sin(now * (1.55f + .07f * phase) + phase);
            float lift = 0f, lean = 0f, turn = 0f;
            Vector3 delta = localPlayer - spot.Pivot;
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
            GameCamera gameCamera = GameCamera.Instance;
            Camera camera = gameCamera != null ? gameCamera.renderCamera : null;
            if (camera == null) return;
            active.Clear();
            foreach (HollowSpot spot in Spots)
            {
                if (spot.Anchor == null) continue;
                Vector3 at = spot.World, view = camera.WorldToViewportPoint(at + Vector3.up);
                float margin = spot.Visible ? HideMargin : ShowMargin;
                bool on = view.z > 0f && view.x > -margin && view.x < 1f + margin && view.y > -margin && view.y < 1f + margin;
                BestiaryExhibit e = spot.Exhibit;
                if (on != spot.Visible)
                {
                    spot.Visible = on;
                    if (e != null)
                    {
                        e.Character.gameObject.SetActive(on);
                        if (e.Body != null) e.Body.ShowTrail(on);
                    }
                    Name(spot, on);
                }
                if (!on) continue;
                if (spot.Display != null || e != null) active.Add(spot);
                if (e == null) continue;
                bool close = Vector3.Distance(at, player) < LookWithin;
                if (spot.Known) e.Character.SetAimPoint(close ? player : at + scenery.Direction(spot.Facing) * 8f);
                // 黑影定住以后就不再醒。
                if (spot.Known ? close : spot.FrozenIn != 0) spot.AwakeUntil = now + 2f;
                Rest(spot, now > spot.AwakeUntil);
            }
        }

        /// <summary>画面外的展品不画，影子也省了。不然影子那一遍每帧都要把画外的原模型白画一趟。</summary>
        private void Cull()
        {
            GameCamera gameCamera = GameCamera.Instance;
            Camera camera = gameCamera != null ? gameCamera.renderCamera : null;
            if (camera == null) return;
            GeometryUtility.CalculateFrustumPlanes(camera, edges);
            foreach (HollowSpot spot in Spots)
            {
                if (spot.Skin == null) continue;
                bool hidden = false;
                // 前四面是画面的左右下上，远近两面不看。
                for (int i = 0; i < 4 && !hidden; i++) hidden = edges[i].GetDistanceToPoint(spot.World) < -spot.Reach;
                if (hidden != spot.Hidden) spot.Skin.forceRenderingOff = spot.Hidden = hidden;
            }
        }

        private static void Rest(HollowSpot spot, bool rest)
        {
            if (rest == spot.Resting) return;
            spot.Resting = rest;
            foreach (Behaviour part in spot.Brain) if (part != null) part.enabled = !rest;
        }

        // 只有文件和托管数组跨线程。晚到的结果没有回调，退厅后也没有机会碰 Unity 对象。
        private sealed class DisplayRead
        {
            internal HollowSpot Spot;
            internal List<BossRushJsonValue> Style;
            internal string Name, Glow;
            internal CollectibleShowcaseModels.DecodedModel Model, Light;
            internal Exception Error;
            internal volatile bool Cancelled, Complete;

            internal void Run(object folder)
            {
                try
                {
                    if (!Cancelled) Model = Decode((string)folder, Name);
                    if (!Cancelled && Glow != null) Light = Decode((string)folder, Glow);
                }
                catch (Exception e) { Error = e; }
                finally { Complete = true; }
            }

            private CollectibleShowcaseModels.DecodedModel Decode(string folder, string name)
            {
                byte[] data = File.ReadAllBytes(Path.Combine(folder, name + ".brcm"));
                if (Cancelled) return null;
                var model = CollectibleShowcaseModels.Decode(data);
                if (model == null) throw new InvalidDataException("展品格式不对：" + name);
                return model;
            }
        }

        private void BuildNext(Vector3 player)
        {
            // 不等慢文件，按请求顺序取第一份已完成的展品，每帧只上传一件。
            for (int i = 0; i < pending.Count; i++)
            {
                DisplayRead job = pending[i];
                if (!job.Complete) continue;
                pending.RemoveAt(i);
                try
                {
                    if (job.Error != null) throw job.Error;
                    BuildDisplay(job);
                    Ready++;
                }
                catch (Exception e) { ReportFailure(job.Spot, e.Message); }
                break;
            }
            while (pending.Count < ReadAhead)
            {
                HollowSpot spot = Nearest(player);
                if (spot == null)
                {
                    if (pending.Count == 0) nextBuild = float.MaxValue;
                    return;
                }
                spot.Asked = true;
                try
                {
                    DisplayRead job = Request(spot);
                    if (job == null)
                    {
                        BuildActor(spot).Forget();
                        return;
                    }
                    if (!ThreadPool.QueueUserWorkItem(job.Run, directory))
                        throw new InvalidOperationException("无法安排展品读取");
                    pending.Add(job);
                }
                catch (Exception e) { ReportFailure(spot, e.Message); return; }
            }
        }

        private void ReportFailure(HollowSpot spot, string error)
        {
            Failed++;
            Debug.LogWarning(BestiaryData.LogPrefix + "百兽厅少了一只 " + spot.Family.Id + "：" + error);
        }

        private HollowSpot Nearest(Vector3 player)
        {
            HollowSpot next = null;
            float best = float.MaxValue;
            foreach (HollowSpot spot in Spots)
            {
                if (spot.Asked) continue;
                float d = (spot.World - player).sqrMagnitude;
                if (d < best) { best = d; next = spot; }
            }
            return next;
        }

        private static float Scale(BestiaryFamily family)
        {
            return family.Slot == BestiarySlot.Lair ? 1.3f : family.Slot == BestiarySlot.Event ? 1.35f : Size;
        }

        private async UniTaskVoid BuildActor(HollowSpot next)
        {
            building = true;
            BestiaryExhibit made = null;
            try
            {
                made = await BestiaryExhibit.Create(next.Family, next.World, scenery.Direction(next.Facing), scene, false, delegate { return stopped; });
                if (stopped || made.Character == null)
                {
                    if (!stopped) ReportFailure(next, made.Error);
                    made.Dispose();
                    return;
                }
                // 厅里谁也不打谁。
                made.Character.SetTeam(Teams.middle);
                made.Character.transform.localScale = Vector3.one * Scale(next.Family);
                next.Exhibit = made;
                next.Anchor = made.Character.transform;
                next.Visible = true;
                Name(next, true);
                next.AwakeUntil = Time.time + 2f;
                var brain = new List<Behaviour> { made.Character };
                brain.AddRange(made.Character.GetComponentsInChildren<CharacterAnimationControl>(true));
                brain.AddRange(made.Character.GetComponentsInChildren<CharacterAnimationControl_MagicBlend>(true));
                next.Brain = brain.ToArray();
                Ready++;
                if (!next.Known)
                {
                    Blacken(made);
                    next.FrozenIn = 20;
                }
            }
            catch (Exception e)
            {
                if (made != null) made.Dispose();
                if (!stopped) ReportFailure(next, e.Message);
            }
            finally
            {
                building = false;
                nextBuild = Time.time + ActorBuildGap;
            }
        }

        private DisplayRead Request(HollowSpot spot)
        {
            string id = spot.Family.Id;
            var displays = scenery.Layout.GetObject("displays");
            var style = spot.Known && displays != null ? displays.GetArray(id) : null;
            bool animated = style != null && style.Count == 7;
            string name = null;
            if (animated) name = "Known_" + id;
            else if (!spot.Known && scenery.Layout.GetBool("silhouettes", false)) name = "Shadow_" + id;
            if (string.IsNullOrEmpty(name)) return null;
            return new DisplayRead
            {
                Spot = spot, Name = name, Style = animated ? style : null,
                Glow = animated && style[6].BoolValue ? name + "_glow" : null
            };
        }

        private void BuildDisplay(DisplayRead job)
        {
            HollowSpot spot = job.Spot;
            var style = job.Style;
            Mesh mesh;
            Texture2D texture;
            scenery.Upload(job.Name, job.Model, out mesh, out texture);
            Material surface = spot.Known ? scenery.Lit(job.Name, texture, job.Glow, job.Light) : shadow;
            Transform piece = scenery.Piece(job.Name, scenery.Root.transform, mesh, surface).transform;
            if (style != null)
            {
                spot.Display = piece;
                spot.Pivot = new Vector3(style[0].AsFloat(0f), style[1].AsFloat(0f), style[2].AsFloat(0f));
                spot.Motion = style[3].AsString("idle");
                spot.Phase = style[4].AsFloat(0f);
                spot.Hover = style[5].AsFloat(0f);
                piece.localPosition = spot.Pivot;
                // 羽毛皮毛几乎不反光，黏糊糊的才湿亮。
                surface.SetFloat("_Smoothness", spot.Motion == "ooze" ? 0.5f : 0.12f);
                if (job.Glow != null) surface.SetColor("_EmissionColor", Color.white * 1.6f);
            }

            // 离脚点多远就碰不到画面了：到最远那只角，再加影子拖出去的，再留五米：甩一下鼠标，镜头一帧能挪四米。
            spot.Skin = piece.GetComponent<Renderer>();
            Bounds whole = spot.Skin.bounds;
            spot.Reach = Vector3.Distance(whole.center, spot.World) + whole.extents.magnitude * 1.4f + 5f;

            // 黑影顶点是厅内坐标，已知展品会浮动、转身。两者的名牌和胶囊都固定在原角色的脚点。
            // 沿用实机 Character 根胶囊的层、半径与高度，不挂 AI、装备、伤害接收器或动画控制器。
            float scale = Scale(spot.Family);
            var stand = new GameObject("Stand_" + spot.Family.Id) { layer = LayerMask.NameToLayer("Character") };
            spot.Anchor = stand.transform;
            spot.Anchor.SetParent(scenery.Root.transform, false);
            spot.Anchor.localPosition = spot.Local;
            // 展品胶囊与官方鸭子同在角色层，主角行走时忽略这一层，可以穿过所有展品。
            // 雷云团、斥候无人机整只悬在头顶，省去脚下的胶囊不影响通行。
            if (whole.min.y - spot.World.y > 1.3f) return;
            CapsuleCollider body = stand.AddComponent<CapsuleCollider>();
            body.radius = 0.3f * scale;
            body.height = scale;
            body.center = Vector3.up * (0.5f * scale);
        }

        // ---------------- 旧布局的黑影 ----------------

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

        private void Freeze(HollowSpot spot)
        {
            // 官方换装在头几帧还会补材质，再涂一遍再定住。
            BestiaryExhibit e = spot.Exhibit;
            Blacken(e);
            foreach (Animator animator in e.Character.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (ParticleSystem ps in e.Character.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        internal void StopBuilding()
        {
            stopped = true;
            foreach (DisplayRead job in pending) job.Cancelled = true;
            pending.Clear();
        }

        public void Dispose()
        {
            closed = true;
            StopBuilding();
            foreach (HollowSpot spot in Spots)
            {
                if (spot.Visible && spot.Anchor != null) Name(spot, false);
                if (spot.Exhibit != null) spot.Exhibit.Dispose();
                spot.Exhibit = null;
                spot.Anchor = null;
            }
            active.Clear();
            UnityEngine.Object.Destroy(shadow);
            UnityEngine.Object.Destroy(black);
        }
    }
}
