// ============================================================================
// BestiaryFxShared.cs - 百兽志特效库：走法与被动词条特效（FX-B1）共用的色板、共享发射器、读数与清理
// ============================================================================
// 2026-12-01 FX-B1。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// 这里只放 FX-B1 二十五条特效共用、又不是「一个特效」的东西（不是 MonoBehaviour，不进特效登记表）：
//   - 色板：计划 6.13 的 12 种色名各一个只读颜色（暖灰、墨、宣纸米、暖琥珀、余烬金、朱砂、金白、月白、青灰、苔绿、鎏金、压暗朱砂），
//     各特效只从这里取色，不写纯色常量；
//   - 共享发射器（计划 6.13「频繁出现的走库里共用的对象池」）：分裂、弹跳落地、钻地犁土、绕圈尘弧这几种一秒能出好几次，
//     不每次新建粒子物体：每一层在这张图第一次用到时建一个世界空间、常驻、零速率的发射器（BossRushFxKit.CreateInactiveBurst / StartBurst 配好再改成常驻），
//     之后每次只把它挪到落点、转到方向、经 Emit(EmitParams, n) 放 n 颗（起始色按风格覆盖），零分配；
//     粒子上限 = 这一层同时在场的上限（两三次重叠也不超），登记表的峰值按上限之和记；
//   - 读数（全自动验收只读）：每条特效演过几次（Plays）；池化的东西被用过几次（Touches，单调递增），群飞微尘池每挂上一次
//     累加它的粒子上限（TouchedCap），共享发射器按「哪几层在某次之后用过」算上限之和（SlotCapSince，同一层用几次只算一次上限）；
//     池化的物体名带 PooledPrefix，全自动比对「新出现的粒子系统」时跳过它们，改按这两个读数计；
//   - 清理：持续对象登记在 roots 里，模块销毁（BestiaryRuntimeModule.OnDestroy → ResetStaticCaches）时连同共享发射器、群飞微尘池一起销毁；
//     换图时这些都是场景里的物体，随场景销毁（Unity 判空为真，下次用到再建）。
//   - 远近：持续对象与高频的一次性入口离主角 35 米外不画（同 BestiaryFxStormTaint）。主角的 Transform 由玩法层登记成员时交进来（Ear），
//     特效库不碰官方角色类型（BestiaryAbilityGuard G）；
//   - 收尾：挂在怪身上的持续对象实现 IBestiaryFxBound，玩法层在倒下 / 收回时调一次 Release(body)（不在特效里读生命）。
// 每帧热路径零分配、不打日志；声音按条目节流（同一条 gap 秒内只响一次），免得一群史莱姆同时裂开时叠成一片。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>FX-B1 的 25 条特效（顺序同登记表；Count 不是特效）。读数下标用。</summary>
    internal enum BestiaryFxB1
    {
        GaitCharge, GaitLeap, GaitCasterBlink, GaitOrbit, GaitTether, GaitTurret, GaitBlindHearing, GaitMount, GaitSwarm, GaitBounce,
        GaitBurrow, GaitPhase,
        AffixSplit, AffixExplode, AffixDeathField, AffixHalfMorph, AffixNightMorph, AffixShell, AffixEgg, AffixHeal, AffixSummon,
        AffixBoneCrack, AffixMud, AffixArmorGnaw, AffixThief,
        Count,
    }

    /// <summary>挂在一只怪身上的持续特效：倒下 / 收回时由 BestiaryFxShared.Release(body) 收尾（特效库不读生命，玩法层通知）。</summary>
    internal interface IBestiaryFxBound
    {
        /// <summary>挂着的那只怪（已经收尾 / 回池的返回 null）。</summary>
        Transform BoundBody { get; }

        /// <summary>收尾：停发射，余韵走完再自毁 / 回池。幂等。</summary>
        void ReleaseBound();
    }

    internal static class BestiaryFxShared
    {
        // ------------------------------------------------------------------
        // 色板（计划 6.13；名字与登记表 palette 一一对应）
        // ------------------------------------------------------------------

        /// <summary>暖灰：尘、烟、通用物理。</summary>
        internal static readonly Color WarmGrey = new Color(0.62f, 0.58f, 0.52f, 1f);
        /// <summary>墨。</summary>
        internal static readonly Color Ink = new Color(0.07f, 0.06f, 0.06f, 1f);
        /// <summary>宣纸米：纸屑、骨白、亮笔触。</summary>
        internal static readonly Color PaperRice = new Color(0.90f, 0.85f, 0.76f, 1f);
        /// <summary>暖琥珀：原版画风的主调（H18–40），壳光、探照光。</summary>
        internal static readonly Color Amber = new Color(0.86f, 0.62f, 0.34f, 1f);
        /// <summary>余烬金：火星、火。</summary>
        internal static readonly Color EmberGold = new Color(1f, 0.62f, 0.28f, 1f);
        /// <summary>朱砂：火的尾色。</summary>
        internal static readonly Color Cinnabar = new Color(0.86f, 0.30f, 0.12f, 1f);
        /// <summary>金白：电弧芯、最亮的一点。</summary>
        internal static readonly Color GoldWhite = new Color(1f, 0.95f, 0.84f, 1f);
        /// <summary>月白：冷的亮色（声纹、冰）。</summary>
        internal static readonly Color MoonWhite = new Color(0.84f, 0.88f, 0.90f, 1f);
        /// <summary>青灰：冷的暗色。</summary>
        internal static readonly Color BlueGrey = new Color(0.50f, 0.56f, 0.58f, 1f);
        /// <summary>苔绿（偏灰）：毒、酸、蛋。</summary>
        internal static readonly Color Moss = new Color(0.46f, 0.54f, 0.32f, 1f);
        /// <summary>鎏金：治疗细线、偷来的东西、金色。</summary>
        internal static readonly Color Gilt = new Color(0.92f, 0.76f, 0.44f, 1f);
        /// <summary>压暗朱砂：入夜、赤月。</summary>
        internal static readonly Color DarkCinnabar = new Color(0.50f, 0.15f, 0.10f, 1f);
        /// <summary>泥（暖灰往墨里压，仍在暖灰一系）。</summary>
        internal static readonly Color Mud = new Color(0.30f, 0.24f, 0.17f, 1f);
        /// <summary>
        /// 共享发射器的模板底色：不是画面上的颜色，只是乘法单位——共享发射器每次 Emit 都用 startColor 换成色板里的颜色，
        /// 模板的渐变只管透明度的起落，所以模板建成全 1。
        /// </summary>
        internal static readonly Color TintBase = new Color(1f, 1f, 1f, 1f);

        /// <summary>持续对象离主角多远就不画（米，同 BestiaryFxStormTaint.CullMeters）。</summary>
        internal const float CullMeters = 35f;
        /// <summary>池化 / 共享发射器的物体名前缀（全自动比对新粒子系统时跳过，改按 TouchedCap 与 SlotCapSince 计）。</summary>
        internal const string PooledPrefix = "BossRush_BestiaryPooled";

        // ------------------------------------------------------------------
        // 读数（全自动验收只读）
        // ------------------------------------------------------------------

        private static readonly int[] plays = new int[(int)BestiaryFxB1.Count];
        private static readonly float[] soundNext = new float[(int)BestiaryFxB1.Count];

        /// <summary>这条特效这一局演过几次（一次性入口每调一次、持续对象每挂上一次 +1）。</summary>
        internal static int Plays(BestiaryFxB1 id)
        {
            int i = (int)id;
            return i >= 0 && i < plays.Length ? plays[i] : 0;
        }

        /// <summary>共享发射器与群飞微尘池一共被用过几次（单调递增，全自动记下当时的值作起点）。</summary>
        internal static int Touches { get; private set; }
        /// <summary>群飞微尘池每挂上一次累加它的粒子上限（单调递增，全自动按前后差读）。</summary>
        internal static int TouchedCap { get; private set; }

        internal static void Note(BestiaryFxB1 id)
        {
            int i = (int)id;
            if (i >= 0 && i < plays.Length) plays[i]++;
        }

        /// <summary>池化的东西（群飞微尘池）被拿来用了一次（上限 cap 颗）。</summary>
        internal static void Touch(int cap)
        {
            Touches++;
            TouchedCap += Mathf.Max(0, cap);
        }

        /// <summary>
        /// Touches 等于 mark 之后用过的共享发射器层（只看 first–last 这几层）的粒子上限之和：同一层用几次只算一次，它的粒子上限就是
        /// 这一层同时在场的上限。按层圈定，场上别的怪同时用别的层不算进来。
        /// </summary>
        internal static int SlotCapSince(int mark, Slot first, Slot last)
        {
            int sum = 0;
            for (int i = Mathf.Max(0, (int)first); i <= (int)last && i < shared.Length; i++)
                if (slotStamp[i] > mark && shared[i] != null) sum += shared[i].main.maxParticles;
            return sum;
        }

        /// <summary>这条特效这一刻该不该出声（同一条 gap 秒内只响一次）。</summary>
        internal static bool SoundDue(BestiaryFxB1 id, float gap)
        {
            int i = (int)id;
            if (i < 0 || i >= soundNext.Length) return false;
            float now = Time.time;
            if (now < soundNext[i]) return false;
            soundNext[i] = now + gap;
            return true;
        }

        // 「交上手那一下」的边沿：按成员的 InstanceID 记谁已经交上手（盲听用）。脱手当帧移除；倒下时还交着手的那条留到
        //   模块销毁一并清（只是一个整数），超过 LatchCap 条整份清一次（最坏多演一次，不会少演）。稳态零分配。
        private const int LatchCap = 256;
        private static readonly HashSet<int> latched = new HashSet<int>();

        /// <summary>on 为真且 owner 之前没交上手时返回真（演一次）；on 为假时移除 owner。</summary>
        internal static bool Rising(int owner, bool on)
        {
            if (!on)
            {
                latched.Remove(owner);
                return false;
            }
            if (latched.Contains(owner)) return false;
            if (latched.Count >= LatchCap) latched.Clear();
            latched.Add(owner);
            return true;
        }

        // ------------------------------------------------------------------
        // 远近、存活
        // ------------------------------------------------------------------

        /// <summary>
        /// 主角的 Transform（玩法层登记成员时交进来，同 BestiaryFxStormTaint 的 ear；全自动验收演之前也交一次）。
        /// 换图后旧的那个被销毁、判空为真，这时算近（宁可多画，不漏画）。
        /// </summary>
        internal static Transform Ear;

        /// <summary>离主角 35 米以内（不知道主角在哪时算近）。</summary>
        internal static bool Near(Vector3 at)
        {
            Transform ear = Ear;
            if (ear == null) return true;
            Vector3 d = ear.position - at;
            return d.x * d.x + d.z * d.z <= CullMeters * CullMeters;
        }

        /// <summary>挂着的那只没了：物体被销毁 / 停用（倒下由玩法层经 Release 当帧通知，这里是兜底）。</summary>
        internal static bool Gone(Transform body)
        {
            return body == null || !body.gameObject.activeInHierarchy;
        }

        private static readonly List<IBestiaryFxBound> bound = new List<IBestiaryFxBound>(32);

        internal static void Bind(IBestiaryFxBound fx)
        {
            if (fx != null) bound.Add(fx);
        }

        internal static void Unbind(IBestiaryFxBound fx)
        {
            for (int i = bound.Count - 1; i >= 0; i--)
                if (ReferenceEquals(bound[i], fx)) { bound.RemoveAt(i); return; }
        }

        /// <summary>这只怪倒下 / 被收回：挂在它身上的持续特效当帧收尾（停发射、余韵走完自毁 / 回池）。body 为空时什么都不做。</summary>
        internal static void Release(Transform body)
        {
            if (body == null) return;
            for (int i = bound.Count - 1; i >= 0; i--)
            {
                if (i >= bound.Count) continue;
                IBestiaryFxBound fx = bound[i];
                if (fx == null || !ReferenceEquals(fx.BoundBody, body)) continue;
                try { fx.ReleaseBound(); }
                catch (Exception e) { BestiaryAbilityFx.Warn("持续特效收尾", e); }
            }
        }

        /// <summary>把发射器的粒子上限钉死（Emitter 按速率估的上限可能偏大）。</summary>
        internal static void Cap(ParticleSystem ps, int max)
        {
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            main.maxParticles = Mathf.Max(1, max);
        }

        internal static int CapOf(ParticleSystem ps)
        {
            return ps != null ? ps.main.maxParticles : 0;
        }

        /// <summary>开 / 关一个常驻发射器（关：停发射、清粒子、关渲染），35 米外不画用。</summary>
        internal static void Show(ParticleSystem ps, bool on)
        {
            if (ps == null) return;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = on;
            if (on) { if (!ps.isPlaying) ps.Play(true); }
            else ps.Clear(true);
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null) renderer.enabled = on;
        }

        /// <summary>只停发射（已发出的走完寿命）。</summary>
        internal static void StopEmitting(ParticleSystem ps)
        {
            if (ps == null) return;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
        }

        // ------------------------------------------------------------------
        // 持续对象登记（模块销毁时一并收）
        // ------------------------------------------------------------------

        private static readonly List<GameObject> roots = new List<GameObject>(32);

        internal static void Track(GameObject root)
        {
            if (root != null) roots.Add(root);
        }

        internal static void Untrack(GameObject root)
        {
            for (int i = roots.Count - 1; i >= 0; i--)
                if (ReferenceEquals(roots[i], root)) { roots.RemoveAt(i); return; }
        }

        internal static int LiveRoots
        {
            get
            {
                int n = 0;
                for (int i = 0; i < roots.Count; i++) if (roots[i] != null) n++;
                return n;
            }
        }

        // ------------------------------------------------------------------
        // 爆发配方（手绘图集 + 色板；各特效拿来再改速度、数量）
        // ------------------------------------------------------------------

        /// <summary>手绘图集里环形图（笔刷环、刻度符环）的环在贴图半径约 0.45 处：粒子尺寸 S 的可见半径约 0.45S。</summary>
        internal const float RingTexRadius = 0.45f;

        internal static Color A(Color c, float alpha)
        {
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        }

        /// <summary>一次性爆发改用手绘图集的这张图（取不到时 Count 置 0，这一层不画；不退回程序贴图）。</summary>
        internal static BossRushFxBurst WithTex(BossRushFxBurst b, BestiaryFxTex tex)
        {
            BestiaryFxAtlas.Use(ref b, tex);
            return b;
        }

        /// <summary>
        /// 贴地的一圈环（BrushRing 笔刷环 / RuneRingTicks 刻度符环）：可见半径从 fromRadius 撑到 toRadius（米，向内收拢就反过来），
        /// life 秒淡尽；墨色走半透明、亮色走加色。
        /// </summary>
        internal static BossRushFxBurst Ring(BestiaryFxTex tex, Color color, float alpha, float fromRadius, float toRadius, float life, bool additive)
        {
            float from = Mathf.Max(0.05f, fromRadius);
            float to = Mathf.Max(0.05f, toRadius);
            BossRushFxBurst b = BossRushFxKit.Shockwave(A(color, alpha), from / RingTexRadius, to / from, life, true);
            b.Blend = additive ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha;
            b.Gain = additive ? BossRushFxKit.GainBright : BossRushFxKit.GainSoft;
            b.Core = A(color, alpha);
            b.Main = A(color, alpha);
            b.End = A(color, 0f);
            return WithTex(b, tex);
        }

        /// <summary>贴地的一块印子（墨渍、泥渍、焦痕）：半径 radius 米，fadeIn 占寿命的比例淡入，慢慢淡尽，几乎不长。</summary>
        internal static BossRushFxBurst Decal(BestiaryFxTex tex, Color color, float alpha, float radius, float life, float fadeIn)
        {
            BossRushFxBurst b = new BossRushFxBurst();
            b.Blend = BossRushFxBlend.Alpha;
            b.Gain = BossRushFxKit.GainSoft;
            b.Count = 1;
            b.SizeMin = b.SizeMax = Mathf.Max(0.1f, radius * 2f);
            b.LifeMin = b.LifeMax = Mathf.Max(0.1f, life);
            b.GrowTo = 1.08f;
            b.ShapeRadius = 0.001f;
            b.FlatOnGround = true;
            b.Spin = 3f;
            b.FadeIn = fadeIn;
            b.Core = A(color, alpha);
            b.Main = A(color, alpha);
            b.End = A(color, 0f);
            return WithTex(b, tex);
        }

        /// <summary>水平往外推开的几团尘 / 烟 / 泥（手绘尘团是侧面画的，朝镜头立着，不贴地）。</summary>
        internal static BossRushFxBurst Puffs(BestiaryFxTex tex, Color color, float alpha, int count, float speedMin, float speedMax,
            float sizeMin, float sizeMax, float lifeMin, float lifeMax)
        {
            BossRushFxBurst b = BossRushFxKit.Dust(A(color, alpha), count);
            b.FlatOnGround = false;
            b.SpeedMin = speedMin;
            b.SpeedMax = speedMax;
            b.SizeMin = sizeMin;
            b.SizeMax = sizeMax;
            b.LifeMin = lifeMin;
            b.LifeMax = lifeMax;
            return WithTex(b, tex);
        }

        /// <summary>有分量的实物碎片（木屑、土块、壳片、骨渣、纸屑）：半透明、会转、往上崩再落。</summary>
        internal static BossRushFxBurst Chips(Color color, int count, float speedMin, float speedMax, float gravity)
        {
            BossRushFxBurst b = BestiaryAbilityFx.Bits(BestiaryFxStyle.Dust, count);
            b.Upward = true;
            b.SpeedMin = speedMin;
            b.SpeedMax = speedMax;
            b.Gravity = gravity;
            b.ShapeRadius = 0.25f;
            b.Core = A(color, 0.95f);
            b.Main = A(color, 0.9f);
            b.End = A(color, 0f);
            return b;
        }

        /// <summary>发光的小点（余烬、火星、金屑、萤光）：金白出生、主色走完寿命；tex 为 None 时用程序光点。</summary>
        internal static BossRushFxBurst Motes(BestiaryFxTex tex, Color color, int count, float speedMin, float speedMax,
            float sizeMin, float sizeMax, float lifeMin, float lifeMax)
        {
            BossRushFxBurst b = BossRushFxKit.Sparks(color, count);
            b.Core = A(GoldWhite, 0.95f);
            b.Main = A(color, 0.9f);
            b.End = A(color, 0f);
            b.SpeedMin = speedMin;
            b.SpeedMax = speedMax;
            b.SizeMin = sizeMin;
            b.SizeMax = sizeMax;
            b.LifeMin = lifeMin;
            b.LifeMax = lifeMax;
            b.Stretch = 0f;
            b.Drag = 1.5f;
            b.GrowTo = 0.5f;
            b.FadeIn = 0.08f;
            return tex != BestiaryFxTex.None ? WithTex(b, tex) : b;
        }

        /// <summary>一撮半透明的墨 / 雾（墨团、一缕雾、墨点）：慢慢长大淡尽，墨散墨聚、入夜的烟都用它。</summary>
        internal static BossRushFxBurst Smoke(BestiaryFxTex tex, Color color, float alpha, int count, float speedMin, float speedMax,
            float sizeMin, float sizeMax, float lifeMin, float lifeMax, float grow)
        {
            BossRushFxBurst b = new BossRushFxBurst();
            b.Blend = BossRushFxBlend.Alpha;
            b.Gain = BossRushFxKit.GainSoft;
            b.Count = count;
            b.SpeedMin = speedMin;
            b.SpeedMax = speedMax;
            b.SizeMin = sizeMin;
            b.SizeMax = sizeMax;
            b.LifeMin = lifeMin;
            b.LifeMax = lifeMax;
            b.Drag = 2.5f;
            b.GrowTo = grow;
            b.Spin = 50f;
            b.FadeIn = 0.15f;
            b.ShapeRadius = 0.2f;
            b.Core = A(color, alpha);
            b.Main = A(color, alpha);
            b.End = A(color, 0f);
            return WithTex(b, tex);
        }

        /// <summary>在 at 放一次（材质 / 贴图取不到时这一层不画）。</summary>
        internal static void Play(Vector3 at, BossRushFxBurst spec)
        {
            BestiaryAbilityFx.Play(at, spec);
        }

        // ------------------------------------------------------------------
        // 共享发射器
        // ------------------------------------------------------------------

        /// <summary>共享发射器的槽位（每一层一个）。</summary>
        internal enum Slot
        {
            SplitBlobs, SplitDrops, SplitRing, SplitSplat,
            BounceSplash, BounceDrops, BounceRing,
            BurrowClods, BurrowDust,
            OrbitDust, OrbitGrit, OrbitArc,
            Count,
        }

        private static readonly ParticleSystem[] shared = new ParticleSystem[(int)Slot.Count];
        /// <summary>每一层最近一次被用时的 Touches 值（SlotCapSince 用）。</summary>
        private static readonly int[] slotStamp = new int[(int)Slot.Count];
        private static readonly ParticleSystem.Burst[] NoBursts = new ParticleSystem.Burst[0];

        /// <summary>
        /// 从共享发射器 slot 放 count 颗：发射器挪到 at、转向 dir（锥形喷射用；零向量不转），起始色乘 tint，rotation 不是 NaN 时
        /// 给这几颗定一个朝向（度，贴地的笔触沿切线摆）。spec.Count 是这一层的粒子上限（第一次用到时按它建）。
        /// 材质 / 贴图取不到时这一层不画。
        /// </summary>
        internal static void Emit(Slot slot, BossRushFxBurst spec, Vector3 at, Vector3 dir, Color tint, int count, float rotation)
        {
            int i = (int)slot;
            if (i < 0 || i >= shared.Length || count <= 0) return;
            ParticleSystem ps = shared[i];
            if (ps == null)
            {
                if (spec.Count <= 0) return;
                ps = Build(slot, spec, at);
                if (ps == null) return;
                shared[i] = ps;
            }
            Transform t = ps.transform;
            t.position = at;
            if (dir.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(dir, Vector3.up);
            ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
            ep.startColor = tint;
            if (!float.IsNaN(rotation)) ep.rotation = rotation;
            ps.Emit(ep, count);
            Touches++;
            slotStamp[i] = Touches;
        }

        /// <summary>按一次性爆发的配方建一个常驻、零速率的共享发射器（只在这张图第一次用到这一层时分配）。</summary>
        private static ParticleSystem Build(Slot slot, BossRushFxBurst spec, Vector3 at)
        {
            // 这一下只是建模板，不是画面：不走 PlayBurst，免得被联机表现投影当成一次爆发发给队友（队友会看到一团满员的白色粒子）。
            ParticleSystem ps = BossRushFxKit.CreateInactiveBurst(spec);
            if (ps == null) return null;
            BossRushFxKit.StartBurst(ps, at);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.gameObject.name = PooledPrefix + "_" + slot;
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.stopAction = ParticleSystemStopAction.None;
            main.playOnAwake = false;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.SetBursts(NoBursts);
            emission.rateOverTime = 0f;
            ps.Play(true);
            return ps;
        }

        // ------------------------------------------------------------------
        // 清理
        // ------------------------------------------------------------------

        /// <summary>模块销毁（BestiaryRuntimeModule.OnDestroy）：持续对象、共享发射器、群飞微尘池都销毁；读数归零。</summary>
        internal static void ResetStaticCaches()
        {
            for (int i = 0; i < roots.Count; i++)
                if (roots[i] != null) UnityEngine.Object.Destroy(roots[i]);
            roots.Clear();
            for (int i = 0; i < shared.Length; i++)
            {
                if (shared[i] != null) UnityEngine.Object.Destroy(shared[i].gameObject);
                shared[i] = null;
            }
            BestiaryFxSwarmMotes.ResetPool();
            Array.Clear(plays, 0, plays.Length);
            Array.Clear(soundNext, 0, soundNext.Length);
            latched.Clear();
            bound.Clear();
            Ear = null;
            Array.Clear(slotStamp, 0, slotStamp.Length);
            Touches = 0;
            TouchedCap = 0;
        }
    }
}
