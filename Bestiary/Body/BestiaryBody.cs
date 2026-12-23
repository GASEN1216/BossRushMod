// ============================================================================
// BestiaryBody.cs - 巢穴主的自制身体（计划第 7 节「招牌怪物」，P2 包）：官方角色当受击壳，外形与动作自己画
// ============================================================================
// 照蚀日花冠：官方角色负责受击、血条、掉落与击杀记录（巢穴主的官方 AI 停掉，移动由 BestiaryLairs 经官方 SetForceMoveVelocity 推，
//   重力、贴地、碰撞仍归官方 ECM2），这里只画身体：装身体前藏起壳自己的外形（Utilities/CharacterShellVisuals），
//   身体模板（BestiaryBodyAssets 从 .brcm 部件拼的）复制到壳下面跟着走，接官方战争迷雾（ModEntityFogVisibility）。
// 五种运动原型共用这一个组件，按 Kind 分支，数学在 BestiaryBodyGaits（纯函数，夹具测）。
// 群飞（PC2：岚雀群、星屑萤群）也走这里：模板只有一团，装上时复制成 BestiaryFxSwarm.Clumps 团，绕受击壳转（绕法与养蜂鸭的蜂群同一个
//   BestiaryFxSwarm.PoseClump），受击闪、抖、散架照常。
// 换色（PC2：风痕按群系）：SetTint 乘在材质主颜色上，经同一个 MaterialPropertyBlock。官方 SodaLit 的主颜色是 _MaskTint：
//   它也列着 _Tint，但写了不起作用（2026-12-22 隔离实机逐个属性试过，写纯黑都没变化）。
// 受击：实现 IBestiaryHitBody，自己闪（MaterialPropertyBlock 提亮官方 SodaLit 的 _EmissionColor）、
//   自己抖、硬直时停步后仰；由打击感入口 BestiaryHitFeel 调。
// 出招（owner 2026-12-02「大型怪出招要有力量感」）：习性层在招式预警期间每帧给 Windup(进度)、结算那一下给 Strike，
//   姿态数学在 BestiaryBodyGaits.AttackPose（蓄力慢起渐快地攒劲并抖、出手一甩、收势正弦减速归位，不回弹）；蓄力与出手期间原地站定。
//   落地的冲击（尘土环、裂痕、闷鼓、震屏）由习性层经特效库 BestiaryHitFx.Landing 放，身体这边只管姿态。
// 倒下：身体从壳上摘下来散架落地、缩小淡出约 1.4 秒后销毁（官方 0.5 秒后会销毁尸体，挂在壳下面会跟着一起没）。
// 不是 MonoBehaviour：每帧由 BestiaryLairs.Frame 驱动；不在运行时查找（部件按下标取模板的直接子物体）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>岚化的新招自己摆的姿势（StormBossPilot 每帧喂一次）：挪、拉伸、绕离地 Pivot 米处转、叠罗汉的几层之间张开多少。</summary>
    internal struct BestiaryBodyPose
    {
        internal Vector3 Offset, Stretch;
        internal float Pitch, Roll, Pivot, Gap;

        internal static BestiaryBodyPose Rest { get { return new BestiaryBodyPose { Stretch = Vector3.one }; } }
    }

    internal sealed class BestiaryBody : IBestiaryHitBody
    {
        internal const float FlashLight = 0.08f, FlashHeavy = 0.12f, FlashWhite = 0.42f;
        internal const float ShakeSeconds = 0.15f, ShakeLight = 0.04f, ShakeMedium = 0.08f, ShakeHeavy = 0.15f;
        internal const float StaggerTilt = 8f, CollapseSeconds = 1.4f, PuffEvery = 0.3f;
        /// <summary>群飞身体绕受击壳的半径与离地高度（米；PC2）。</summary>
        internal const float SwarmRadius = 0.8f, SwarmHeight = 0.9f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color"), MaskTintId = Shader.PropertyToID("_MaskTint"), EmissionId = Shader.PropertyToID("_EmissionColor");

        internal readonly BestiaryBodyKind Kind;
        private readonly CharacterMainControl shell;
        private readonly string familyId;
        private readonly CharacterShellVisuals shellVisuals;
        private GameObject root;
        private GameObject trail;
        private readonly Transform[] parts;
        private readonly Vector3[] baseLocalPos;
        private readonly Quaternion[] baseLocalRot;
        private readonly Renderer[] renderers;
        private readonly Color[] baseColors;
        private readonly int[] colorIds;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Vector3[] collapseVelocity;
        private bool leased, flashing, underground, collapsing, wasAirborne, tinted;
        private Color tint = Color.white;
        /// <summary>出招：蓄力进度（-1 = 不在蓄力）与最近一次喂进度的时刻、最近一次出手的时刻。</summary>
        private float windupProgress = -1f, windupSeen = float.NegativeInfinity, strikeAt = float.NegativeInfinity;
        /// <summary>蓄力喂进度断了多久就算撤招（施法者被打断、招式作罢）。</summary>
        private const float WindupLapse = 0.25f;
        private float phase, lift, flashUntil, flashFor, shakeUntil, shakeAmp, staggerUntil, staggerFor, surfacedAt, collapseStart, lastPuff;
        private Vector3 shakeDir;
        private bool breaching, surfaceBreach, pumiceBorrowed, scattered;
        /// <summary>悬浮的散开程度（0 聚着、1 散尽）；分节的每一节什么时候脱落的（0 = 还在身上）。</summary>
        private float scatter;
        private float[] shedAt;
        internal Vector3 BreachGoal { get; private set; }
        internal bool Breaching { get { return breaching; } }
        private Quaternion attackTilt = Quaternion.identity;
        /// <summary>岚化新招摆的姿势：停喂 PoseLapse 秒就慢慢归位。</summary>
        private const float PoseLapse = 0.08f, PoseIn = 9f, PoseOut = 3.2f;
        private BestiaryBodyPose pose = BestiaryBodyPose.Rest;
        private float poseSeen = float.NegativeInfinity, poseWeight;
        /// <summary>分节的某一节被单独摆到世界里哪一处（立起来、甩出去）：停喂就慢慢接回身后。</summary>
        private Vector3[] heldAt, followAt;
        private Quaternion[] heldTurn;
        private float[] heldSeen, heldWeight;
        /// <summary>整具身体的缩放（分裂出来的小只按幼体倍率缩，SetScale 设；弹跳的压扁乘在它上面）。</summary>
        private float rootScale = 1f;
        /// <summary>当崽养时整体缩到多小（分节的尾段挂在场景根下，要自己乘）；场上的一律 1。</summary>
        private float cubScale = 1f;
        private bool cub;
        private bool hitboxFitted;
        // 分节的受击胶囊跟着第一节走（出招时头会扑出去、压低）：第一节局部坐标里的中心与世界半径。
        private bool capsuleFollows;
        private Vector3 capsuleAnchor;
        private float capsuleRadius;
        // 爆头球世界半径的上下限（米）：官方鸭头约 0.35。
        private const float HeadMin = 0.3f, HeadMax = 1f;

        /// <summary>读数（F3 与全自动验收读回）。</summary>
        internal int FlashCount, ShakeCount, StaggerCount, StrikeCount;

        internal bool Alive { get { return root != null && !collapsing; } }
        internal bool Collapsing { get { return collapsing; } }
        internal bool Underground { get { return underground; } }
#if BOSSRUSH_DEV
        internal float DevSurfaceOffset { get { return Kind == BestiaryBodyKind.Burrow ? Mathf.Max(0f, -lift) : 0f; } }
#endif
        internal int PartCount { get { return parts.Length; } }
        internal bool Staggered(float now) { return now < staggerUntil; }

        /// <summary>整具身体缩放（P8：赤月夜家族分裂出来的小只按幼体倍率缩；官方模型的缩放管不到藏起来的壳外这具身体）。</summary>
        internal void SetScale(float scale)
        {
            rootScale = scale > 0.05f ? scale : 1f;
            if (root != null && !collapsing) root.transform.localScale = Vector3.one * rootScale;
        }

        /// <summary>当崽养（遗种巢）：挂到官方模型下面，跟着它一起缩放、坐卧、打滚；缩到 size 米大，落地与钻土的特效不放。</summary>
        internal void RideOn(Transform model, float size)
        {
            if (root == null || model == null) return;
            Bounds all = new Bounds(root.transform.position, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null && (Kind != BestiaryBodyKind.Segmented || i == 0)) all.Encapsulate(renderers[i].bounds);
            float biggest = Mathf.Max(all.size.y, Mathf.Max(all.size.x, all.size.z) * 0.75f);
            shellVisuals.ReturnHitboxes();
            capsuleFollows = false;
            root.transform.SetParent(model, false);
            cub = true;
            SetScale(biggest > 0.01f ? size / biggest : 1f);
            cubScale = root.transform.lossyScale.y;
            if (trail != null)
                for (int i = 1; i < parts.Length; i++) parts[i].localScale *= cubScale;
        }

        /// <summary>整具身体换色（乘在材质主颜色上，0..1；PC2 风痕按群系）。白色等于不换。</summary>
        internal void SetTint(Color color)
        {
            tint = new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), 1f);
            tinted = tint != Color.white;
            if (root == null || flashing) return;
            for (int i = 0; i < renderers.Length; i++) ApplyColor(i, 0f);
        }

        /// <summary>读数（全自动验收读回）：这具身体换的色。</summary>
        internal Color Tint { get { return tint; } }

        /// <summary>给受击壳装身体。缺资源或拼装失败返回 null 并给出原因（硬失败：调用方不刷这只）。</summary>
        internal static BestiaryBody Attach(CharacterMainControl shell, BestiaryFamily family, out string reason)
        {
            reason = null;
            if (shell == null || family == null || family.Body == BestiaryBodyKind.None) { reason = "bestiary_body_not_a_lair"; return null; }
            GameObject prefab;
            try { prefab = BestiaryBodyAssets.Acquire(family.Id, family.Body); }
            catch (Exception e) { reason = e.Message; return null; }
            try
            {
                return new BestiaryBody(shell, family.Id, family.Body, prefab);
            }
            catch (Exception e)
            {
                BestiaryBodyAssets.Release();
                reason = "bestiary_body_build_failed: " + e.Message;
                BestiaryBodyAssets.LastFailure = reason;
                return null;
            }
        }

        private BestiaryBody(CharacterMainControl shell, string familyId, BestiaryBodyKind kind, GameObject prefab)
        {
            this.familyId = familyId;
            this.shell = shell;
            Kind = kind;
            leased = true;
            shellVisuals = CharacterShellVisuals.Hide(shell);
            try
            {
                root = UnityEngine.Object.Instantiate(prefab, shell.transform, false);
                root.name = "BossRush_BestiaryBody";
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                // 群飞：模板是一团，复制成几团（模板本身不动）。
                if (kind == BestiaryBodyKind.Swarm && root.transform.childCount == 1)
                    for (int i = 1; i < BestiaryFxSwarm.Clumps; i++) UnityEngine.Object.Instantiate(root.transform.GetChild(0).gameObject, root.transform, false);
                int n = root.transform.childCount;
                parts = new Transform[n];
                baseLocalPos = new Vector3[n];
                baseLocalRot = new Quaternion[n];
                renderers = new Renderer[n];
                baseColors = new Color[n];
                colorIds = new int[n];
                collapseVelocity = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    Transform p = root.transform.GetChild(i);
                    parts[i] = p;
                    baseLocalPos[i] = p.localPosition;
                    baseLocalRot[i] = p.localRotation;
                    Renderer r = p.GetComponent<Renderer>();
                    renderers[i] = r;
                    Material m = r != null ? r.sharedMaterial : null;
                    colorIds[i] = m == null ? ColorId : m.HasProperty(BaseColorId) ? BaseColorId : m.HasProperty(ColorId) ? ColorId : MaskTintId;
                    baseColors[i] = m != null && m.HasProperty(colorIds[i]) ? m.GetColor(colorIds[i]) : Color.white;
                }
                ModEntityFogVisibility.Attach(root, shell.transform);
                // 分节：头以外的节段放到场景根下，按世界坐标一节追一节（挂在壳下会被壳的移动拖一帧再拉回，抖）。
                if (kind == BestiaryBodyKind.Segmented && n > 1)
                {
                    trail = new GameObject("BossRush_BestiaryBodyTrail");
                    for (int i = 1; i < n; i++) parts[i].SetParent(trail.transform, true);
                }
                surfacedAt = float.NegativeInfinity;
            }
            catch
            {
                if (root != null) UnityEngine.Object.Destroy(root);
                if (trail != null) UnityEngine.Object.Destroy(trail);
                root = null;
                trail = null;
                shellVisuals.Restore(shell);
                throw;
            }
        }

        /// <summary>身体各部件的渲染器（分节的尾段在场景根下，从角色身上找不到）。</summary>
        internal Renderer[] Renderers { get { return renderers; } }

        /// <summary>跟着角色一起收起 / 亮出：分节的尾段不挂在角色下面。</summary>
        internal void ShowTrail(bool on) { if (trail != null) trail.SetActive(on); }

        // ---------------- 受击（IBestiaryHitBody） ----------------

        public void Flash(BestiaryHitTier tier)
        {
            if (!Alive) return;
            flashFor = tier == BestiaryHitTier.Heavy ? FlashHeavy : FlashLight;
            flashUntil = Time.time + flashFor;
            flashing = true;
            FlashCount++;
        }

        public void Shake(Vector3 direction, BestiaryHitTier tier)
        {
            if (!Alive) return;
            shakeDir = direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector3.forward;
            shakeAmp = tier == BestiaryHitTier.Heavy ? ShakeHeavy : tier == BestiaryHitTier.Medium ? ShakeMedium : ShakeLight;
            shakeUntil = Time.time + ShakeSeconds;
            ShakeCount++;
        }

        public void Stagger(float seconds)
        {
            if (!Alive || seconds <= 0f) return;
            float until = Time.time + seconds;
            if (until > staggerUntil) { staggerUntil = until; staggerFor = seconds; }
            StaggerCount++;
        }

        // ---------------- 出招 ----------------

        /// <summary>招式预警期间每帧喂一次蓄力进度（0–1）；停喂 WindupLapse 秒就当撤招、姿态归位。</summary>
        internal void Windup(float progress, float now)
        {
            if (!Alive) return;
            windupProgress = progress < 0f ? 0f : progress > 1f ? 1f : progress;
            windupSeen = now;
        }

        /// <summary>出手那一下（落招结算、抛物出手）：从蓄力姿态甩到出手姿态再收势。</summary>
        internal void Strike(float now)
        {
            if (!Alive) return;
            strikeAt = now;
            windupProgress = -1f;
            StrikeCount++;
        }

        /// <summary>这一刻在不在出招（蓄力或收势中）。</summary>
        internal bool Attacking(float now)
        {
            return now - strikeAt < BestiaryBodyGaits.StrikeSeconds || windupProgress >= 0f && now - windupSeen < WindupLapse;
        }

        /// <summary>岚化新招这一帧摆的姿势；连着喂就一直摆着。</summary>
        internal void HoldPose(BestiaryBodyPose next, float now)
        {
            if (!Alive) return;
            pose = next;
            poseSeen = now;
        }

        /// <summary>分节：把第 index 节（1 起）摆到世界里 at 处。连着喂就一直摆着。</summary>
        internal void HoldPart(int index, Vector3 at, Quaternion turn, float now)
        {
            if (!Alive || Kind != BestiaryBodyKind.Segmented || index < 1 || index >= parts.Length) return;
            if (heldAt == null)
            {
                heldAt = new Vector3[parts.Length];
                followAt = new Vector3[parts.Length];
                heldTurn = new Quaternion[parts.Length];
                heldSeen = new float[parts.Length];
                heldWeight = new float[parts.Length];
                for (int i = 0; i < heldSeen.Length; i++)
                {
                    heldSeen[i] = float.NegativeInfinity;
                    followAt[i] = parts[i] != null ? parts[i].position : Vector3.zero;
                }
            }
            heldAt[index] = at;
            heldTurn[index] = turn;
            heldSeen[index] = now;
        }

        /// <summary>第 index 块部件的网格与材质，另摆一份（滚出去的草捆、提起来的石头）。身体撤掉时网格跟着没，调用方要先收。</summary>
        internal GameObject CopyPart(int index, Transform parent)
        {
            Transform part = Alive && index >= 0 && index < parts.Length ? parts[index] : null;
            MeshFilter mesh = part != null ? part.GetComponent<MeshFilter>() : null;
            if (mesh == null || mesh.sharedMesh == null || renderers[index] == null) return null;
            GameObject copy = new GameObject("StormPart");
            copy.transform.SetParent(parent, false);
            copy.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            MeshRenderer look = copy.AddComponent<MeshRenderer>();
            look.sharedMaterial = renderers[index].sharedMaterial;
            if (tinted)
            {
                // 身体染过色的，复制出来的那块跟着染
                var paint = new MaterialPropertyBlock();
                Color c = baseColors[index] * tint;
                c.a = baseColors[index].a;
                paint.SetColor(colorIds[index], c);
                look.SetPropertyBlock(paint);
            }
            return copy;
        }

        /// <summary>整具身体此刻占多大（世界坐标；分节只算头）。</summary>
        internal Bounds Size
        {
            get
            {
                Bounds all = new Bounds(shell.transform.position + Vector3.up, Vector3.zero);
                bool any = false;
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null || Kind == BestiaryBodyKind.Segmented && i > 0) continue;
                    if (any) all.Encapsulate(renderers[i].bounds);
                    else { all = renderers[i].bounds; any = true; }
                }
                return all;
            }
        }

        internal bool TryPumiceOrigin(out Vector3 origin)
        {
            origin = Vector3.zero;
            if (familyId != BestiaryLairRules.FloatstoneId || !Alive || pumiceBorrowed || parts.Length < 2) return false;
            Transform part = parts[parts.Length - 1];
            if (part == null || !part.gameObject.activeSelf) return false;
            origin = part.position;
            return true;
        }

        internal GameObject BorrowPumice(Transform parent)
        {
            Vector3 ignored;
            if (!TryPumiceOrigin(out ignored)) return null;
            Transform part = parts[parts.Length - 1];
            BestiaryBodyAssets.Acquire(familyId, Kind);
            GameObject copy = null;
            try
            {
                copy = UnityEngine.Object.Instantiate(part.gameObject, parent, false);
                copy.transform.localPosition = Vector3.zero;
                copy.transform.rotation = part.rotation;
                copy.transform.localScale = part.lossyScale;
                Renderer renderer = copy.GetComponent<Renderer>();
                if (renderer != null) renderer.enabled = true;
                ModEntityFogVisibility.Attach(copy, shell.transform);
                part.gameObject.SetActive(false);
                pumiceBorrowed = true;
                return copy;
            }
            catch
            {
                if (copy != null) UnityEngine.Object.Destroy(copy);
                BestiaryBodyAssets.Release();
                throw;
            }
        }

        internal void ReturnPumice()
        {
            if (!pumiceBorrowed) return;
            pumiceBorrowed = false;
            try
            {
                Transform part = parts[parts.Length - 1];
                if (Alive && part != null) part.gameObject.SetActive(true);
            }
            finally { BestiaryBodyAssets.Release(); }
        }

        // ---------------- 断节与散开（BestiaryLairAct） ----------------

        /// <summary>断了几节。</summary>
        internal int ShedCount { get; private set; }

        /// <summary>第 index 节（1 起）还在不在身上，在的话在哪。</summary>
        internal bool TryLink(int index, out Vector3 at)
        {
            bool on = Alive && index > 0 && index < parts.Length && parts[index] != null && (shedAt == null || shedAt[index] <= 0f);
            at = on ? parts[index].position : Vector3.zero;
            return on;
        }

        /// <summary>离 near 最近的一节脱落，滚到一边散掉；后面的接到前一节上。没有可断的返回 false。</summary>
        internal bool ShedLink(Vector3 near, float now)
        {
            int cut = -1;
            float best = float.MaxValue;
            for (int i = 1; i < parts.Length; i++)
            {
                Vector3 at;
                if (!TryLink(i, out at)) continue;
                float d2 = (at - near).sqrMagnitude;
                if (d2 >= best) continue;
                best = d2;
                cut = i;
            }
            if (cut < 0) return false;
            if (shedAt == null) shedAt = new float[parts.Length];
            shedAt[cut] = now;
            ShedCount++;
            Vector3 side = Vector3.Cross(Vector3.up, parts[cut].forward);
            collapseVelocity[cut] = side.normalized * (cut % 2 == 0 ? 2.4f : -2.4f) + Vector3.up * 3f;
            BestiaryFxRingWave.Launch(parts[cut].position, 2f, BestiaryFxStyle.Dust);
            BestiaryHitFeel.Play(BestiaryHitScene.BreakInterrupt, BestiaryHitTier.Medium, parts[cut].position + Vector3.up * 0.5f, side, BestiaryHitMaterial.Flesh,
                null, shell, this);
            return true;
        }

        /// <summary>悬浮的散开 / 聚拢。</summary>
        internal void Scatter(bool on) { scattered = on; }

        internal void BeginBreach(Vector3 at)
        {
            BreachGoal = at;
            breaching = true;
        }

        internal bool EndBreach(bool complete)
        {
            if (!breaching) return false;
            breaching = false;
            Vector3 offset = shell.transform.position - BreachGoal;
            surfaceBreach = complete && BestiaryLairRules.BreachArrived(offset.x * offset.x + offset.z * offset.z, Mathf.Abs(offset.y));
            return surfaceBreach;
        }

        // ---------------- 每帧 ----------------

        /// <summary>
        /// 画这一帧，返回这一刻往前走的比例（0–1；硬直、落地、冒头停顿时为 0）。
        /// moving：控制器这一刻想不想走；distanceToGoal：离要去的点多远（钻地用）。
        /// </summary>
        internal float Frame(float now, float dt, bool moving, float distanceToGoal)
        {
            if (root == null) return 0f;
            if (collapsing) { AnimateCollapse(now, dt); return 0f; }
            if (!hitboxFitted) FitHitboxes();
            Transform t = root.transform;
            float move = 0f;
            Vector3 local = Vector3.zero;
            Vector3 scale = Vector3.one;
            switch (Kind)
            {
                case BestiaryBodyKind.Bounce:
                {
                    phase += dt / (BestiaryBodyGaits.BounceCycle * (moving ? 1f : 1.6f));
                    float p = phase - Mathf.Floor(phase);
                    bool air = BestiaryBodyGaits.Airborne(p);
                    if (wasAirborne && !air && !cub) BestiaryAbilityFx.GaitBounce(shell.transform.position);
                    wasAirborne = air;
                    local.y = BestiaryBodyGaits.BounceLift(p);
                    float squash = BestiaryBodyGaits.BounceSquashOf(p);
                    scale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f);
                    move = moving ? BestiaryBodyGaits.MoveFactor(Kind, p, false) : 0f;
                    break;
                }
                case BestiaryBodyKind.Segmented:
                {
                    Vector3 prev = parts[0] != null ? parts[0].position : shell.transform.position;
                    for (int i = 1; i < parts.Length; i++)
                    {
                        Transform cur = parts[i];
                        if (cur == null) continue;
                        if (shedAt != null && shedAt[i] > 0f) { Fall(i, (now - shedAt[i]) / CollapseSeconds, shell.transform.position.y, dt); continue; }
                        Vector3 follow = Follow(prev, followAt == null ? cur.position : followAt[i], BestiaryBodyGaits.SegmentSpacing * cubScale);
                        follow.y = shell.transform.position.y + baseLocalPos[i].y * cubScale;
                        Vector3 side = Vector3.Cross(Vector3.up, prev - follow);
                        if (side.sqrMagnitude > 1e-4f) follow += side.normalized * BestiaryBodyGaits.SegmentOffset(i, now) * dt * 4f;
                        cur.position = follow;
                        Vector3 look = prev - follow;
                        look.y = 0f;
                        if (look.sqrMagnitude > 1e-4f) cur.rotation = Quaternion.LookRotation(look) * baseLocalRot[i];
                        prev = follow;
                        if (heldAt == null) continue;
                        // 单独摆着的那几节：跟随照算（后面的接得上），画在摆的地方；放手后滑回来。
                        followAt[i] = follow;
                        heldWeight[i] = Mathf.MoveTowards(heldWeight[i], now - heldSeen[i] < PoseLapse ? 1f : 0f, dt * (now - heldSeen[i] < PoseLapse ? PoseIn : PoseOut));
                        if (heldWeight[i] <= 0f) continue;
                        float eased = Mathf.SmoothStep(0f, 1f, heldWeight[i]);
                        cur.position = Vector3.Lerp(cur.position, heldAt[i], eased);
                        cur.rotation = Quaternion.Slerp(cur.rotation, heldTurn[i], eased);
                    }
                    move = moving ? 1f : 0f;
                    break;
                }
                case BestiaryBodyKind.Float:
                {
                    // 沉进地里赶路（培养舱）：一口气沉下去才动身，到了脚下一下子顶上来。
                    if (underground && !breaching)
                        BestiaryAbilityFx.GaitBurrow(shell.transform.position, shell.transform.forward, true);
                    underground = breaching;
                    lift = Mathf.MoveTowards(lift, underground ? -BestiaryBodyGaits.BurrowDepth : 0f, dt * BestiaryBodyGaits.BurrowDepth * 6f);
                    if (underground && now - lastPuff >= PuffEvery)
                    {
                        lastPuff = now;
                        BestiaryAbilityFx.GaitBurrow(shell.transform.position, shell.transform.forward, false);
                    }
                    local.y = BestiaryBodyGaits.FloatLift(now) * (1f + lift / BestiaryBodyGaits.BurrowDepth) + lift;
                    // 打散（雷云）：缩成一小缕压低了飘走，聚起来再胀回去。
                    scatter = Mathf.MoveTowards(scatter, scattered ? 1f : 0f, dt * 3f);
                    if (scatter > 0f) scale = Vector3.one * Mathf.Lerp(1f, 0.16f, Mathf.SmoothStep(0f, 1f, scatter));
                    for (int i = 0; i < parts.Length; i++)
                        if (parts[i] != null)
                            parts[i].localRotation = baseLocalRot[i] * Quaternion.Euler(0f, Mathf.Sin(now * 0.7f + i) * BestiaryBodyGaits.FloatSpin * 0.4f, 0f);
                    move = underground ? (lift < -BestiaryBodyGaits.BurrowDepth * 0.7f ? 1f : 0f) : moving ? 1f : 0f;
                    break;
                }
                case BestiaryBodyKind.Burrow:
                {
                    bool next = !surfaceBreach && (breaching || BestiaryBodyGaits.BurrowNext(underground, moving ? distanceToGoal : 0f, now, surfacedAt));
                    surfaceBreach = false;
                    if (underground && !next)
                    {
                        surfacedAt = now;
                        BestiaryAbilityFx.GaitBurrow(shell.transform.position, shell.transform.forward, true,
                            familyId == BestiaryLairRules.IcewormId);
                    }
                    underground = next;
                    lift = BestiaryBodyGaits.BurrowLift(lift, underground, dt);
                    local.y = lift;
                    if (underground && now - lastPuff >= PuffEvery)
                    {
                        lastPuff = now;
                        BestiaryAbilityFx.GaitBurrow(shell.transform.position, shell.transform.forward, false);
                    }
                    move = BestiaryBodyGaits.MoveFactor(Kind, 0f, underground);
                    break;
                }
                case BestiaryBodyKind.Stack:
                {
                    for (int i = 0; i < parts.Length; i++)
                    {
                        if (parts[i] == null) continue;
                        float a = BestiaryBodyGaits.StackAngle(i, now, moving);
                        parts[i].localRotation = baseLocalRot[i] * Quaternion.Euler(a, 0f, a * 0.5f);
                        parts[i].localPosition = baseLocalPos[i] + Vector3.up * (pose.Gap * poseWeight * i);
                    }
                    move = moving ? 1f : 0f;
                    break;
                }
                case BestiaryBodyKind.Swarm:
                {
                    // 绕受击壳转（和养蜂鸭的蜂群同一套绕法），走动时收得紧一点。
                    float radius = moving ? SwarmRadius * 0.8f : SwarmRadius;
                    for (int i = 0; i < parts.Length; i++)
                        if (parts[i] != null) BestiaryFxSwarm.PoseClump(parts[i], i, parts.Length, now, radius, SwarmHeight, BestiaryFxSwarm.ClumpScale);
                    move = moving ? 1f : 0f;
                    break;
                }
            }
            float strikeAge = now - strikeAt;
            float windup = windupProgress >= 0f && now - windupSeen < WindupLapse ? windupProgress : -1f;
            if (strikeAge < BestiaryBodyGaits.StrikeSeconds || windup >= 0f)
            {
                float aLift, aSquash, aPitch, aLunge;
                BestiaryBodyGaits.AttackPose(Kind, windup, strikeAge < BestiaryBodyGaits.StrikeSeconds ? strikeAge : -1f, out aLift, out aSquash, out aPitch, out aLunge);
                local.y += aLift;
                local.z += aLunge;
                local.x += BestiaryBodyGaits.WindupShiver(windup) * Mathf.Sin(now * 47f);
                scale = Vector3.Scale(scale, new Vector3(1f + aSquash * 0.5f, 1f - aSquash, 1f + aSquash * 0.5f));
                attackTilt = Quaternion.Euler(aPitch, 0f, 0f);
                if (!breaching) move = 0f;   // 除钻地冲出外，出招时原地站定
            }
            else
            {
                attackTilt = Quaternion.identity;
                windupProgress = -1f;
            }
            if (now < shakeUntil)
                local += shakeDir * shakeAmp * ((shakeUntil - now) / ShakeSeconds) * Mathf.Sin(now * 60f);
            Quaternion tilt = Quaternion.identity;
            if (now < staggerUntil)
            {
                tilt = Quaternion.Euler(-StaggerTilt * Mathf.Clamp01((staggerUntil - now) / Mathf.Max(0.01f, staggerFor)), 0f, 0f);
                move = 0f;
            }
            Quaternion turn = attackTilt * tilt;
            bool posing = now - poseSeen < PoseLapse;
            poseWeight = Mathf.MoveTowards(poseWeight, posing ? 1f : 0f, dt * (posing ? PoseIn : PoseOut));
            if (poseWeight > 0f)
            {
                Quaternion held = Quaternion.Euler(pose.Pitch, 0f, pose.Roll);
                Vector3 pivot = Vector3.up * pose.Pivot;
                local = Vector3.Lerp(local, pose.Offset + pivot - held * pivot, poseWeight);
                scale = Vector3.Lerp(scale, pose.Stretch, poseWeight);
                turn = Quaternion.Slerp(turn, held, poseWeight);
            }
            t.localPosition = local;
            t.localRotation = turn;
            t.localScale = scale * rootScale;
            if (capsuleFollows) shellVisuals.FitCapsule(shell, parts[0].TransformPoint(capsuleAnchor), capsuleRadius);
            if (flashing) ApplyFlash(now);
            return move;
        }

        /// <summary>
        /// 判定跟着看得见的身体（第一帧摆姿势之前调一次；之后缩放、起伏、钻地都随身体自己走）：
        /// 官方爆头球原本挂在藏起来的熊头上、跟着看不见的头转，打看得见的头反而不算爆头。
        /// 分节：爆头球挂到第一节上，受击胶囊每帧跟着第一节（后面几节由 BestiaryLairAct 的节球接）；其余：爆头球放在整具身体顶上那一截。
        /// 群飞没有头、当崽养的不挨打，不挪。
        /// </summary>
        private void FitHitboxes()
        {
            hitboxFitted = true;
            if (cub || Kind == BestiaryBodyKind.Swarm) return;
            bool segmented = Kind == BestiaryBodyKind.Segmented;
            Bounds body = new Bounds();
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || (segmented && i > 0)) continue;
                if (!any) { body = renderers[i].bounds; any = true; }
                else body.Encapsulate(renderers[i].bounds);
            }
            if (!any) return;
            if (segmented)
            {
                float r = Mathf.Clamp(0.5f * Mathf.Min(body.size.x, body.size.z), HeadMin, HeadMax);
                capsuleAnchor = parts[0].InverseTransformPoint(body.center);
                capsuleRadius = Mathf.Max(body.extents.x, body.extents.z);
                capsuleFollows = true;
                shellVisuals.FitCapsule(shell, body.center, capsuleRadius);
                shellVisuals.MoveHead(shell, parts[0], body.center, r);
            }
            else
            {
                float r = Mathf.Clamp(0.35f * Mathf.Min(body.size.x, body.size.z), HeadMin, HeadMax);
                shellVisuals.MoveHead(shell, root.transform, new Vector3(body.center.x, body.max.y - r, body.center.z), r);
            }
        }

        /// <summary>分节跟随：给前一节位置与本节当前位置，求本节新位置（水平方向保持间距）。</summary>
        private static Vector3 Follow(Vector3 previous, Vector3 current, float spacing)
        {
            Vector3 d = current - previous;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) d = Vector3.back;
            Vector3 p = previous + d.normalized * spacing;
            p.y = current.y;
            return p;
        }

        private void ApplyFlash(float now)
        {
            float k = flashFor > 0f ? Mathf.Clamp01((flashUntil - now) / flashFor) : 0f;
            if (k <= 0f) flashing = false;
            for (int i = 0; i < renderers.Length; i++) ApplyColor(i, flashing ? FlashWhite * k : 0f);
        }

        /// <summary>第 i 块的主颜色和受击时自己亮起来的那一下（white = 0 就不亮）。没换色又不闪时清掉属性块，回到材质原色。</summary>
        private void ApplyColor(int i, float white)
        {
            Renderer r = renderers[i];
            if (r == null) return;
            if (white <= 0f && !tinted) { r.SetPropertyBlock(null); return; }
            Color c = baseColors[i] * tint;
            c.a = baseColors[i].a;
            r.GetPropertyBlock(block);
            block.SetColor(colorIds[i], c);
            block.SetColor(EmissionId, new Color(white, white, white, 1f));
            r.SetPropertyBlock(block);
        }

        // ---------------- 倒下与撤掉 ----------------

        /// <summary>倒下：从壳上摘下来散架，约 1.4 秒后自己销毁（期间 Frame 只播散架）。</summary>
        internal void Collapse(float now)
        {
            if (root == null || collapsing) return;
            collapsing = true;
            collapseStart = now;
            shellVisuals.ReturnHitboxes();
            capsuleFollows = false;
            flashing = false;
            root.transform.SetParent(null, true);
            Vector3 center = root.transform.position;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null) continue;
                if (parts[i].parent != root.transform) parts[i].SetParent(root.transform, true);
                Vector3 outward = parts[i].position - center;
                outward.y = 0f;
                if (outward.sqrMagnitude < 1e-4f) outward = Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward;
                collapseVelocity[i] = outward.normalized * (1.2f + 0.25f * (i % 3)) + Vector3.up * (2.2f + 0.3f * (i % 2));
            }
            BestiaryFxRingWave.Launch(center, 3f, BestiaryFxStyle.Dust);
        }

        private void AnimateCollapse(float now, float dt)
        {
            float k = (now - collapseStart) / CollapseSeconds;
            if (k >= 1f) { Dispose(); return; }
            float ground = root.transform.position.y;
            for (int i = 0; i < parts.Length; i++)
            {
                Transform p = parts[i];
                if (p == null) continue;
                if (shedAt == null || shedAt[i] <= 0f) Fall(i, k, ground, dt);
            }
        }

        /// <summary>一块散架的部件这一帧怎么落：抛出去、落地滑两下、后半段缩没。k 是散架进度 0–1。</summary>
        private void Fall(int i, float k, float ground, float dt)
        {
            Transform p = parts[i];
            if (k >= 1f) { if (p.gameObject.activeSelf) p.gameObject.SetActive(false); return; }
            collapseVelocity[i] += Vector3.down * 9.8f * dt;
            Vector3 next = p.position + collapseVelocity[i] * dt;
            if (next.y < ground) { next.y = ground; collapseVelocity[i] = new Vector3(collapseVelocity[i].x * 0.5f, 0f, collapseVelocity[i].z * 0.5f); }
            p.position = next;
            p.localScale = Vector3.one * (Kind == BestiaryBodyKind.Swarm ? BestiaryFxSwarm.ClumpScale : 1f) * Mathf.Lerp(1f, 0f, Mathf.Clamp01((k - 0.45f) / 0.55f));
        }

        /// <summary>撤掉身体（收回、出图、拼装后放弃）：销毁自己建的物体，壳还活着就还原它的外形，还租约。幂等。</summary>
        internal void Dispose()
        {
            shellVisuals.ReturnHitboxes();
            capsuleFollows = false;
            if (root != null) UnityEngine.Object.Destroy(root);
            if (trail != null) UnityEngine.Object.Destroy(trail);
            root = null;
            trail = null;
            collapsing = false;
            shellVisuals.Restore(shell);
            if (leased)
            {
                leased = false;
                BestiaryBodyAssets.Release();
            }
        }
    }
}
