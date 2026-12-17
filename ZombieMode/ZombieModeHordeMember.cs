// ============================================================================
// ZombieModeHordeMember.cs - 尸团与组合技里「被接管的那只真丧尸」：停官方 AI、由阵型推着走、抛起来飞、放回去接着追
// ============================================================================
// 真身路线（尸蛇、尸墙、组合技）：成员保留官方 CharacterMainControl，受击、血条、死亡结算、掉落照官方与本模式原路走。
//   接管：官方 AI 挂在角色子物体上（AICharacterController.Init 保证），整颗子物体停用即停掉行为树与技能（照蚀日花冠
//   EclipseBloomBoss.StopVanillaAI）；与之不同的是这里要还回去：子物体重新启用后官方 GraphOwner 会重启行为树，再把目标指回主角。
//   移动：每帧经官方 SetForceMoveVelocity（官方 Movement 用一次就清，所以接管期间每帧写；重力、贴地、碰撞仍归官方 ECM2），
//   朝向经官方 Movement.ForceTurnTo；抛飞期间每帧经官方 SetPosition（它会暂停贴地，落地后自己恢复）。
// 接管中的丧尸由 ZombieModeHordeRuntime 登记，恢复监控与叠罗汉拨离对它们早返（ZombieModeRuntimeModule_Recovery）。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeMember
    {
        internal readonly CharacterMainControl Character;
        internal readonly ZombieModeEnemyRuntimeMarker Marker;
        internal readonly int InstanceId;
        private GameObject aiObject;
        private AICharacterController ai;
        private bool suspended;

        /// <summary>阵型里的用途标记（各形态自己用：第几节、第几块盾、是否已到集结点等）。</summary>
        internal int Slot = -1;
        internal bool Arrived;
        internal bool Flying;
        /// <summary>集结时的进展记录：上次记的时间与离集结点的距离（顶住不动就放回去）。</summary>
        internal float ProgressAt;
        internal float ProgressDistance;

        internal ZombieModeHordeMember(CharacterMainControl character, ZombieModeEnemyRuntimeMarker marker)
        {
            Character = character;
            Marker = marker;
            InstanceId = character != null ? character.GetInstanceID() : 0;
        }

        internal bool Suspended { get { return suspended; } }

        /// <summary>还活着、还归本局管（被打死、被安全区收走、被销毁都算不在了）。</summary>
        internal bool Alive
        {
            get
            {
                if (Character == null || Marker == null) return false;
                if (Marker.DeathSettled || Marker.RemovedFromRuntime) return false;
                Health health = Character.Health;
                return health != null && health.CurrentHealth > 0f && Character.gameObject.activeInHierarchy;
            }
        }

        internal Vector3 Position { get { return Character != null ? Character.transform.position : Vector3.zero; } }

        /// <summary>停官方 AI（可还原）。AI 子物体就是角色本体时不接管，返回 false。</summary>
        internal bool Suspend()
        {
            if (suspended) return true;
            if (!Alive) return false;
            try
            {
                ai = Character.GetComponentInChildren<AICharacterController>(true);
                if (ai == null || ai.gameObject == Character.gameObject) return false;
                try { ai.StopMove(); }
                catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团接管停步失败: " + e.Message); }
                aiObject = ai.gameObject;
                aiObject.SetActive(false);
                suspended = true;
                Character.SetForceMoveVelocity(Vector3.zero);
                return true;
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团接管丧尸失败: " + e.Message);
                return false;
            }
        }

        /// <summary>放回官方 AI，目标指回主角，清掉寻路节流记录（下一次寻路立即放行）。</summary>
        internal void Resume()
        {
            if (!suspended) return;
            suspended = false;
            Flying = false;
            try
            {
                if (Character != null && Character.movementControl != null) Character.SetForceMoveVelocity(Vector3.zero);
                if (aiObject != null && Alive)
                {
                    aiObject.SetActive(true);
                    ZombieModeRuntimeModule.SetZombieModeEnemyTargetToMainPlayer(ai);
                }
                if (Marker != null)
                {
                    Marker.HasPathRequest = false;
                    Marker.StackedSampleCount = 0;
                }
            }
            catch (System.Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团放回丧尸失败: " + e.Message);
            }
        }

        /// <summary>朝 target 走（水平），speed 米/秒；离得够近就停下并面朝 face（可为零向量）。返回是否已到。</summary>
        internal bool DriveTo(Vector3 target, float speed, float dt, Vector3 face)
        {
            if (!suspended || !Alive) return false;
            Vector3 delta = target - Character.transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            Movement movement = Character.movementControl;
            if (movement == null) return false;
            if (distance < 0.12f)
            {
                Character.SetForceMoveVelocity(Vector3.zero);
                if (face.sqrMagnitude > 0.01f) movement.ForceTurnTo(face);
                return true;
            }
            float step = dt > 1e-4f ? distance / dt : speed;
            Vector3 velocity = delta / distance * Mathf.Min(speed, step);
            Character.SetForceMoveVelocity(velocity);
            movement.ForceTurnTo(face.sqrMagnitude > 0.01f ? face : delta);
            return distance < 0.35f;
        }

        /// <summary>原地停住并面朝 face。</summary>
        internal void Hold(Vector3 face)
        {
            if (!suspended || !Alive) return;
            Character.SetForceMoveVelocity(Vector3.zero);
            if (face.sqrMagnitude > 0.01f && Character.movementControl != null) Character.movementControl.ForceTurnTo(face);
        }

        /// <summary>抛飞的一帧：直接摆到弧线上的位置（官方 SetPosition 暂停贴地并清速度）。</summary>
        internal void PlaceInAir(Vector3 position, Vector3 face)
        {
            if (!Alive) return;
            try
            {
                Character.SetPosition(position);
                if (face.sqrMagnitude > 0.01f && Character.movementControl != null) Character.movementControl.ForceTurnTo(face);
            }
            catch { }
        }

        /// <summary>官方奔跑速度（取不到按 5 米/秒）。</summary>
        internal float RunSpeed
        {
            get
            {
                try
                {
                    if (Character != null && Character.CharacterItem != null)
                    {
                        ItemStatsSystem.Stat stat = Character.CharacterItem.GetStat(ZombieModeStatNames.RunSpeed);
                        float v = stat != null ? stat.Value : 0f;
                        if (v > 0.5f && v < 30f) return v;
                    }
                }
                catch { }
                return 5f;
            }
        }

        /// <summary>扣掉当前生命的一部分（从尸团里摔出来、被扔出去落地），不致死。</summary>
        internal void Bruise(float fraction)
        {
            if (!Alive || fraction <= 0f) return;
            try
            {
                Health health = Character.Health;
                float loss = Mathf.Min(health.CurrentHealth - 1f, health.MaxHealth * fraction);
                if (loss > 0f) health.CurrentHealth = health.CurrentHealth - loss;
            }
            catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 尸团摔伤扣血失败: " + e.Message); }
        }
    }

    /// <summary>一段抛物线飞行（人体炮弹、踩肩扑击、尸团吐出来的丧尸共用）：只算位置，不碰角色。</summary>
    internal struct ZombieModeHordeArc
    {
        internal Vector3 From;
        internal Vector3 To;
        internal float Apex;
        internal float Start;
        internal float Duration;

        internal ZombieModeHordeArc(Vector3 from, Vector3 to, float apex, float start, float duration)
        {
            From = from;
            To = to;
            Apex = apex;
            Start = start;
            Duration = Mathf.Max(0.05f, duration);
        }

        internal float Progress(float now) { return Mathf.Clamp01((now - Start) / Duration); }

        internal bool Done(float now) { return now - Start >= Duration; }

        internal Vector3 At(float now)
        {
            float t = Progress(now);
            Vector3 flat = Vector3.Lerp(From, To, t);
            flat.y = Mathf.Lerp(From.y, To.y, t) + ZombieModeHordeRules.ArcHeight(t, Apex);
            return flat;
        }

        internal Vector3 Heading
        {
            get
            {
                Vector3 d = To - From;
                d.y = 0f;
                return d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward;
            }
        }
    }
}
