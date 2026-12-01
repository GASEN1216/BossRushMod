// ============================================================================
// BestiaryFxLairPresence.cs - 百兽志特效库：巢穴主在场（FX-B2；计划 6.13「巢穴主」的登场、阶段转换、倒下、岚化外观、领地淡墨边界）
// ============================================================================
// 一只巢穴主一份，BestiaryLairs 在四处各一行调：造好（Attach）、每帧（Track，交进生命比例与主角）、倒下（Fall）、收回 / 出图（Detach）。
//   键是玩法侧交进来的一个对象（BestiaryMember，这里只当不透明的键比引用），表现层不读角色与生命（BestiaryAbilityGuard G）。
//   - 登场：主角第一次走到它 RevealMeters 米内（第一次看见它）时演一拍；巢穴主是在 25–75 米外刷的，刷出那一刻多半在屏幕外。
//   - 阶段转换：Track 交进来的生命比例第一次掉过一半时演一拍（巢穴主的玩法没有分阶段，这里只是演出，交付说明写明）。
//   - 倒下：BestiaryLairs.OnDown 告诉它，演一拍，边界淡出、岚化光环收掉，3 秒后整份销毁。
//   - 岚化外观：挂上时这只是岚化巢穴主（BestiaryMember.Storm）就带一份 BestiaryFxStormAura（体型 BossScale）。
//   - 领地淡墨边界：拴绳边界（巢穴半径 + LeashSlack，出了这圈它就回巢）上一段淡墨弧，只在主角离边界 BandMeters 米内时画：
//     弧心对着主角、张角 ArcDegrees、两头收细，一缕淡墨雾在弧上离主角最近处慢慢冒（≤ 8 颗）。主角走远、进到巢穴深处或离开都慢慢淡掉。
// 三行（边界）：看到地上离自己不远处一道淡墨笔痕弯成弧，弧上冒一缕淡雾；起 0.8 秒淡入，承常驻（跟着主角在圈上滑），收 0.8 秒淡出；
//   墨色 alpha ≤ 0.42，线宽 0.32 米，范围 = 拴绳半径（约 24 米）上的 100° 一段。
// 预算：常驻 8 颗雾 + 一条贴地线（算 1 个地面区域），不带灯；主角 35 米外不画（边界只在 12 米内画，天然满足）。
// 不挂到巢穴主身上：根是独立物体；表现层只读 Transform 与玩法侧交进来的生命比例，不改任何玩法状态。
// 每帧零分配（弧的点位数组建时分配一次，线的粗细曲线建时设一次）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxLairPresence : MonoBehaviour
    {
        internal const float RevealMeters = 22f, BandMeters = 12f, ArcDegrees = 100f, LineWidth = 0.32f, FadeSeconds = 0.8f;
        internal const float PhaseAt = 0.5f, BossScale = 1.4f, RetireSeconds = 3f, InkAlpha = 0.42f;
        internal const int ArcPoints = 25, RimMistMax = 8;

        /// <summary>淡墨（暖一点的墨）。</summary>
        private static readonly Color InkTint = new Color(0.17f, 0.15f, 0.13f, 1f);
        /// <summary>弧上的一缕淡雾（暖灰往墨里压）。</summary>
        private static readonly Color RimTint = new Color(0.36f, 0.33f, 0.30f, 0.26f);

        private static readonly List<BestiaryFxLairPresence> live = new List<BestiaryFxLairPresence>(4);

        /// <summary>读数（全自动验收 / F3）：场上的份数（含正在淡出的）、建过几份。</summary>
        internal static int Live { get { return live.Count; } }
        internal static int Built;

        private object key;
        private Transform target, listener;
        private string family;
        private Vector3 center;
        private float ringRadius, alpha;
        private LineRenderer border;
        private ParticleSystem rim;
        private ParticleSystemRenderer rimRenderer;
        private BestiaryFxStormAura aura;
        private readonly Vector3[] points = new Vector3[ArcPoints];
        private bool revealed, phased, fallen, retiring, rimOn;
        private float dropAt = -1f;

        internal string Family { get { return family; } }
        internal bool Revealed { get { return revealed; } }
        internal bool Phased { get { return phased; } }
        internal bool Fallen { get { return fallen; } }
        internal float BorderAlpha { get { return alpha; } }
        internal BestiaryFxStormAura Aura { get { return aura; } }
        internal int ParticleCap { get { return rim != null ? rim.main.maxParticles : 0; } }

        /// <summary>
        /// 巢穴主造好后（BestiaryLairs.OnBossCreated）调：owner 是玩法侧的键（这只的 BestiaryMember），boss 是它的 Transform，
        /// familyId 是家族 id（九只之一才演三拍），storm 是不是岚化，center 与 leashRadius 是巢穴圈心与拴绳半径
        /// （巢穴半径 + BestiaryLairRules.LeashSlack）。材质不可用时边界不画，三拍照演。
        /// </summary>
        internal static BestiaryFxLairPresence Attach(object owner, Transform boss, string familyId, bool storm, Vector3 center, float leashRadius)
        {
            if (owner == null || boss == null) return null;
            try
            {
                Detach(owner);
                GameObject go = new GameObject("BossRush_BestiaryLairPresence");
                BestiaryFxLairPresence fx = go.AddComponent<BestiaryFxLairPresence>();
                fx.key = owner;
                fx.target = boss;
                fx.family = familyId;
                fx.center = center;
                fx.ringRadius = Mathf.Max(4f, leashRadius);
                fx.BuildBorder();
                if (storm) fx.aura = BestiaryFxStormAura.Attach(boss, null, BossScale, null);
                live.Add(fx);
                Built++;
                return fx;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("巢穴主在场", e);
                return null;
            }
        }

        /// <summary>
        /// 每帧（BestiaryLairs.Drive）：health 是这只的生命比例（0..1），player 是主角的 Transform（没有时为 null）。
        /// 主角第一次走近演登场、生命第一次掉过一半演阶段转换；边界与远近也看这个主角。名单一般一两份，线性找、不分配。
        /// </summary>
        internal static void Track(object owner, float health, Transform player)
        {
            BestiaryFxLairPresence fx = Find(owner);
            if (fx == null || fx.target == null) return;
            fx.listener = player;
            if (player == null) return;
            Vector3 bossAt = fx.target.position;
            if (!fx.revealed && Flat(player.position, bossAt) <= RevealMeters)
            {
                fx.revealed = true;
                BestiaryAbilityFx.PlayLairBeat(fx.family, bossAt, BestiaryLairBeat.Entrance, BossScale);
            }
            if (fx.revealed && !fx.phased && health > 0f && health <= PhaseAt)
            {
                fx.phased = true;
                BestiaryAbilityFx.PlayLairBeat(fx.family, bossAt, BestiaryLairBeat.Phase, BossScale);
            }
            if (fx.aura != null) fx.aura.Listen(player);
        }

        /// <summary>巢穴主倒下（BestiaryLairs.OnDown）：演倒下那一拍，边界淡出、光环收掉、稍后销毁（幂等）。</summary>
        internal static void Fall(object owner, Vector3 at)
        {
            BestiaryFxLairPresence fx = Find(owner);
            if (fx == null || fx.fallen) return;
            fx.fallen = true;
            BestiaryAbilityFx.PlayLairBeat(fx.family, at, BestiaryLairBeat.Fall, BossScale);
            fx.Retire();
        }

        /// <summary>巢穴主被收回 / 出图 / 巢穴整份释放（BestiaryLairs.Release）：不演，边界淡出、光环收掉（幂等；已倒下的不重复）。</summary>
        internal static void Detach(object owner)
        {
            BestiaryFxLairPresence fx = Find(owner);
            if (fx != null) fx.Retire();
        }

        private static BestiaryFxLairPresence Find(object owner)
        {
            if (owner == null) return null;
            for (int i = 0; i < live.Count; i++)
                if (live[i] != null && ReferenceEquals(live[i].key, owner) && !live[i].retiring) return live[i];
            return null;
        }

        private void BuildBorder()
        {
            border = ArenaTrialsFx.GroundLine(transform, "Border", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, LineWidth, 0);
            if (border != null)
            {
                // 干笔飞白贴图沿弧拉开（取不到就用条带原样）；两头收细，淡入淡出只改颜色。
                Material brush = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
                if (brush != null) border.sharedMaterial = brush;
                border.positionCount = ArcPoints;
                border.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f));
                ArenaTrialsFx.Tint(border, InkTint, 0f);
                border.enabled = false;
            }
            BestiaryFxEmitSpec m = BestiaryAbilityFx.Spec(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, RimTint, RimTint);
            m.FadeIn = 0.3f;
            m.Area = 2.5f;
            m.Height = ArenaTrialsFx.GroundLift + 0.1f;
            m.Rate = 3f;
            m.Life = 2.4f;
            m.SizeMin = 1.2f;
            m.SizeMax = 2f;
            m.Rise = 0.12f;
            m.Drift = 0.2f;
            m.GrowFrom = 0.8f;
            m.GrowTo = 1.5f;
            m.Spin = 10f;
            m.Flat = true;
            m.World = true;
            m.Tex = BestiaryFxTex.MistPuff;
            rim = BestiaryAbilityFx.Emitter(transform, "RimMist", m);
            if (rim != null)
            {
                ParticleSystem.MainModule main = rim.main;
                main.maxParticles = RimMistMax;
                rimRenderer = rim.GetComponent<ParticleSystemRenderer>();
                rimOn = true;
                SetRim(false);
            }
        }

        private void SetRim(bool on)
        {
            if (rim == null || on == rimOn) return;
            rimOn = on;
            ParticleSystem.EmissionModule emission = rim.emission;
            emission.enabled = on;
            if (on && !rim.isPlaying) rim.Play(true);
            if (rimRenderer != null && on) rimRenderer.enabled = true;
        }

        private void Retire()
        {
            if (retiring) return;
            retiring = true;
            SetRim(false);
            if (aura != null) aura.Release();
            aura = null;
            dropAt = Time.time + Mathf.Max(FadeSeconds, RetireSeconds);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (retiring)
            {
                alpha = Mathf.MoveTowards(alpha, 0f, dt / FadeSeconds);
                ApplyAlpha();
                // 边界淡尽、弧上的雾走完寿命后整份销毁。
                if (Time.time >= dropAt) Destroy(gameObject);
                return;
            }
            Transform t = target;
            if (t == null || !t.gameObject.activeInHierarchy)
            {
                // 巢穴主没了却没人告诉（换图、被销毁）：不演，自己收。
                Retire();
                return;
            }
            Transform ear = listener;
            if (ear != null)
            {
                Vector3 player = ear.position;
                float toCenter = Flat(player, center);
                bool want = border != null && Mathf.Abs(toCenter - ringRadius) <= BandMeters;
                alpha = Mathf.MoveTowards(alpha, want ? 1f : 0f, dt / FadeSeconds);
                if (alpha > 0f) Trace(player, toCenter);
                SetRim(want);
            }
            else
            {
                alpha = Mathf.MoveTowards(alpha, 0f, dt / FadeSeconds);
                SetRim(false);
            }
            ApplyAlpha();
        }

        /// <summary>弧心对着主角，沿拴绳边界取 ArcPoints 个点（高度取主角脚下）；淡雾挪到弧上离主角最近处。</summary>
        private void Trace(Vector3 player, float toCenter)
        {
            float dx = player.x - center.x, dz = player.z - center.z;
            float mid = toCenter > 0.01f ? Mathf.Atan2(dz, dx) : 0f;
            float span = ArcDegrees * Mathf.Deg2Rad;
            float y = player.y + ArenaTrialsFx.GroundLift;
            for (int i = 0; i < ArcPoints; i++)
            {
                float a = mid + ((float)i / (ArcPoints - 1) - 0.5f) * span;
                points[i] = new Vector3(center.x + Mathf.Cos(a) * ringRadius, y, center.z + Mathf.Sin(a) * ringRadius);
            }
            if (border != null) border.SetPositions(points);
            if (rim != null) rim.transform.position = points[ArcPoints / 2];
        }

        private void ApplyAlpha()
        {
            if (border == null) return;
            bool on = alpha > 0.001f;
            if (border.enabled != on) border.enabled = on;
            if (on) ArenaTrialsFx.Tint(border, InkTint, InkAlpha * BossRushUI.SmoothStep(alpha));
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void OnDestroy()
        {
            live.Remove(this);
            if (aura != null) aura.Release();
            aura = null;
        }

        /// <summary>模块销毁（经 BestiaryAbilityFx.ResetFxB2Caches）：场上的销毁、名单清空、读数归零。</summary>
        internal static void ResetStaticCaches()
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                BestiaryFxLairPresence fx = live[i];
                if (fx != null) Destroy(fx.gameObject);
            }
            live.Clear();
            Built = 0;
        }
    }
}
