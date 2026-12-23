// ============================================================================
// StormBossMove.cs - 岚化 Boss 的一招：动作载体（StormBossActor）与招式底子（StormBossMove）
// ============================================================================
// 一招 = 一份时间线（Run，逐帧推进）+ 一份画法（Draw，挂在演出根上，招放完了还能把余韵演完）。每次放都新建一份，不复用旧状态。
// 时间线里只写「这一帧想往哪走、朝哪、摆什么姿势」（Actor.Go / Face / Pose），真正推角色的是 BestiaryLairs（官方移动只有那一处）。
// 伤害只打玩家：普通招走 BossSignatureStrike.Heavy（吃护甲），必杀走 Ultimate（不看护甲，扣七成）；翻滚中都打不着。
// ============================================================================

using System;
using System.Collections;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>放招的那只：位置、身体、活动范围、主角在哪、这一帧要它做什么。</summary>
    internal sealed class StormBossActor
    {
        internal readonly BestiaryMember Member;
        internal readonly CharacterMainControl Boss;
        internal readonly BestiaryBody Body;
        internal readonly StormInk Ink;
        /// <summary>岚化的身体压暗、偏冷，和图鉴的岚化立绘一致（乘在贴图主颜色上）。</summary>
        internal static readonly Color Weathered = new Color(0.8f, 0.91f, 1f);
        internal readonly Vector3 Center;
        internal readonly float Radius;

        internal float Now, Dt, DamageScale = 1f;
        /// <summary>这一帧要它做的事（BestiaryLairs 读走）。</summary>
        internal Vector3 Velocity, Facing;
        private Vector3 lastPlayer, playerVelocity, heading;
        private float lastSeen = -1f;

        internal StormBossActor(BestiaryMember member, BestiaryBody body, StormInk ink, Vector3 center, float radius)
        {
            Member = member;
            Boss = member.Character;
            Body = body;
            Ink = ink;
            Center = center;
            Radius = radius;
        }

        internal Vector3 At { get { return Boss.transform.position; } }

        internal Vector3 PlayerAt
        {
            get
            {
                CharacterMainControl player = CharacterMainControl.Main;
                return player != null ? player.transform.position : Boss.transform.position + Boss.transform.forward * 4f;
            }
        }

        internal Vector3 PlayerVelocity { get { return playerVelocity; } }

        /// <summary>指向主角的水平方向。</summary>
        internal Vector3 ToPlayer
        {
            get
            {
                Vector3 d = PlayerAt - At;
                d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) return d.normalized;
                d = Boss.CurrentAimDirection;
                d.y = 0f;
                return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
            }
        }

        internal float Distance { get { return Flat(PlayerAt - At).magnitude; } }

        /// <summary>每帧开头：记时刻、量主角走多快（平滑过，翻滚不算）。</summary>
        internal void Step(float now, float dt)
        {
            Now = now;
            Dt = dt;
            Velocity = Facing = Vector3.zero;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return;
            Vector3 at = player.transform.position;
            if (lastSeen >= 0f && dt > 1e-4f && now - lastSeen < 0.2f && !player.Dashing)
            {
                Vector3 v = Flat(at - lastPlayer) / dt;
                playerVelocity = Vector3.Lerp(playerVelocity, Vector3.ClampMagnitude(v, 8f), Mathf.Clamp01(dt * 9f));
            }
            lastPlayer = at;
            lastSeen = now;
        }

        internal void Go(Vector3 velocity) { Velocity = velocity; }
        internal void Face(Vector3 dir) { Facing = dir; }
        /// <summary>记下这会儿朝哪：后面从这个方向慢慢转。</summary>
        internal void Hold()
        {
            Vector3 d = Flat(Boss.CurrentAimDirection);
            heading = d.sqrMagnitude > 1e-4f ? d.normalized : ToPlayer;
        }

        /// <summary>官方的转身是一瞬间的事：不拦着的话它一直正对着你，亮在侧面和背后的金光谁也绕不过去。degrees 是每秒最多转几度。</summary>
        internal void Steer(float degrees)
        {
            if (Facing.sqrMagnitude > 1e-4f) heading = Vector3.RotateTowards(heading, Flat(Facing).normalized, degrees * Mathf.Deg2Rad * Dt, 0f).normalized;
            Facing = heading;
        }

        internal void Pose(BestiaryBodyPose pose) { if (Body != null) Body.HoldPose(pose, Now); }

        internal static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

        /// <summary>把一个点收到离 Boss 最多 reach 米：圈只画在它真到得了的地方。</summary>
        internal Vector3 Within(Vector3 at, float reach)
        {
            return At + Vector3.ClampMagnitude(at - At, Mathf.Max(0f, reach));
        }

        /// <summary>把一个点收进巢圈里。</summary>
        internal Vector3 Inside(Vector3 at, float margin = 0f)
        {
            Vector3 d = Flat(at - Center);
            float max = Mathf.Max(2f, Radius - margin);
            if (d.sqrMagnitude <= max * max) return at;
            Vector3 p = Center + d.normalized * max;
            return new Vector3(p.x, at.y, p.z);
        }

        /// <summary>这一点的地面高度；打不到地面就用原来的高度。</summary>
        internal static Vector3 Ground(Vector3 at)
        {
            RaycastHit hit;
            return Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out hit, 7f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore) ? hit.point : at;
        }

        // ---------------- 打人 ----------------

        /// <summary>普通招打中主角：吃护甲；重的那一档顺着 from → 主角的方向推一把（要往里拽就把 from 给到外侧）。返回打没打中。</summary>
        internal bool Hit(Vector3 from) { return Hit(StormBossRules.Damage, from); }

        internal bool Hit(float damage, Vector3 from)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (!BossSignatureStrike.Heavy(Boss, damage, DamageScale, from)) return false;
            Vector3 feet = player.transform.position;
            BossSignatureFx.Hit(feet + Vector3.up, Ink.Hot);
            BestiaryHitFeel.Play(BestiaryHitScene.HeavyHitsPlayer, damage >= StormBossRules.Damage ? BestiaryHitTier.Heavy : BestiaryHitTier.Medium,
                feet, feet - from, Material(), Boss, player, null);
            return true;
        }

        /// <summary>必杀打中主角：不看护甲、扣七成。</summary>
        internal bool Ultimate(Vector3 from)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (!BossSignatureStrike.Ultimate(Boss, BossSignatureRules.PunishShare, from)) return false;
            Vector3 feet = player.transform.position;
            BossSignatureFx.Hit(feet + Vector3.up, Ink.Hot);
            BestiaryHitFeel.Play(BestiaryHitScene.HeavyHitsPlayer, BestiaryHitTier.Heavy, feet, feet - from, Material(), Boss, player, null);
            return true;
        }

        /// <summary>从 from 推出来的浪和主角之间隔着实墙：不算打中（半人高的掩体不算墙）。</summary>
        internal bool Walled(Vector3 from) { return BossSignatureStrike.Blocked(from + Vector3.up * 1.2f, PlayerAt + Vector3.up * 1.2f, false); }

        /// <summary>主角离这一点多远（水平）。</summary>
        internal float PlayerFrom(Vector3 at) { return Flat(PlayerAt - at).magnitude; }

        private BestiaryHitMaterial Material()
        {
            switch (Ink.Style)
            {
                case BestiaryFxStyle.Mud: return BestiaryHitMaterial.Mud;
                case BestiaryFxStyle.Frost: return BestiaryHitMaterial.Ice;
                case BestiaryFxStyle.Lightning: return BestiaryHitMaterial.Electric;
                default: return BestiaryHitMaterial.Flesh;
            }
        }
    }

    /// <summary>一招的演出这一层：根、起手和落地的时刻、断了怎么收。岚化巢穴主和岚君共用。</summary>
    internal abstract class StormMoveShow
    {
        protected StormBossStage Fx;
        protected Transform Root;
        /// <summary>落地的时刻（从演出根算起的秒数）；没落地为 −1。</summary>
        private float landedAt = -1f, begun;

        /// <summary>演出最长多久（秒）。</summary>
        protected virtual float Safety { get { return 12f; } }

        /// <summary>搭起这一招的演出根；搭不起来也照打。</summary>
        protected void Open(Vector3 at, MonoBehaviour owner, CharacterMainControl boss)
        {
            begun = Time.time;
            try
            {
                Fx = StormBossStage.Create(GetType().Name, at, owner, boss, Safety);
                Root = Fx.transform;
                Build();
                Fx.Draw = Draw;
            }
            catch (Exception e)
            {
                // 画不出来也照打：招式的规矩（前摇、判定）不变，只是少一层画面。
                ModBehaviour.DevLog("[StormBoss] [WARNING] " + GetType().Name + " 搭演出: " + e.Message);
                if (Root == null) Root = new GameObject("BossRush_StormMove").transform;
            }
        }

        protected abstract void Build();
        /// <summary>每帧画：演出根还在就一直调，招放完以后也调。</summary>
        protected abstract void Draw(float dt);

        /// <summary>起手到现在几秒。</summary>
        protected float Age { get { return Time.time - begun; } }
        protected bool Landed { get { return landedAt >= 0f; } }
        /// <summary>落地到现在几秒（没落地为 −1）。</summary>
        protected float Since { get { return landedAt >= 0f ? Time.time - landedAt : -1f; } }

        protected void Land()
        {
            if (landedAt < 0f) landedAt = Time.time;
            if (Fx != null) Fx.Land();
        }

        protected void Close(float seconds) { if (Fx != null) Fx.End(seconds); }

        /// <summary>落地以后还有东西在往外推（石浪、泥浪）：这时被打断，得跟着收掉，不能定在半路。</summary>
        protected virtual bool Rolling { get { return false; } }

        /// <summary>被打断那一刻手里还有东西要松开（岚君尾巴上卷着的大件）。</summary>
        protected virtual void Dropped() { }

        /// <summary>被打断、Boss 倒下或换关：还没落地的、还在往外推的演出当场收掉。</summary>
        internal void Stop()
        {
            Dropped();
            if (Fx != null && (!Fx.Done || Rolling)) Fx.End(0.3f);
        }
    }

    /// <summary>一招。普通招在 Boss 身上亮金光、能打断；必杀不能。</summary>
    internal abstract class StormBossMove : StormMoveShow
    {
        protected StormBossActor A;

        internal IEnumerator Begin(StormBossActor actor)
        {
            A = actor;
            Open(actor.At, actor.Member, actor.Boss);
            return Run();
        }

        protected abstract IEnumerator Run();

        protected static BestiaryBodyPose Posture(float lift = 0f, float forward = 0f, float pitch = 0f, float tall = 1f, float wide = 1f, float gap = 0f, float pivot = 0f, float roll = 0f)
        {
            return new BestiaryBodyPose { Offset = new Vector3(0f, lift, forward), Stretch = new Vector3(wide, tall, wide), Pitch = pitch, Roll = roll, Gap = gap, Pivot = pivot };
        }
    }
}
