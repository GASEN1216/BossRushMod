// ============================================================================
// DuckNpcMovement.cs - 捏脸 NPC 的移动（官方寻路，零战斗面）
// ============================================================================
// 模块说明：
//   给捏脸 NPC 加"会自己走动"的能力。走的是**官方 A\* 寻路 + 官方移动管线**，
//   既不自己造 A\*，也不引入官方战斗 AI。
//
//   为什么不用整个 AICharacterController：
//     - 它的 pathControl / 四棵行为树都是 private SerializeField，只能由 preset 的
//       prefab 提供 —— 必须反射 CharacterRandomPreset.aiController 才拿得到
//       （DeathWraith 就是这么干的），凭空多一个易碎绑定面。
//     - Init() 有一串对交互 NPC 全是负资产的副作用：覆写音色、占用技能槽、
//       给角色物品挂 GunScatterMultiplier Modifier、注册 OnHurt 监听。
//     - 拿到的是一整棵战斗行为树（SearchEnemyAround / Shoot / TraceTarget…），
//       然后要逐项压制十几个字段再反射禁用四棵 BT。这是负工作量。
//
//   本文件的做法：只取官方寻路组件 AI_PathControl + A\* 的 Seeker。
//   AI_PathControl 的字段（seeker / controller / nextWaypointDistance / stopDistance）
//   **全是 public 且有合理默认值**，可以直接 AddComponent 后接线，零反射。
//   它内部每帧算出方向后调 controller.SetMoveInput(...)，
//   于是 ECM2 位移、重力、涉水减速、走路动画参数全部白送
//   （CharacterMainControl.Update 每帧本来就在跑 movementControl.UpdateMovement）。
//
//   一个必须自己补的坑见 UpdateFacing()。
// ============================================================================

using System;
using BossRush.Utils;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 捏脸 NPC 的漫步移动。挂在 CharacterMainControl 的 GameObject 上。
    /// </summary>
    internal sealed class DuckNpcMovement : MonoBehaviour
    {
        private const string LogPrefix = "[DuckNpc]";

        /// <summary>到点后停多久再选下一个目标。</summary>
        private const float MinIdleSeconds = 3f;
        private const float MaxIdleSeconds = 7f;

        /// <summary>单次寻路的最长容忍时间，超时就放弃这个目标点重选。</summary>
        private const float PathTimeoutSeconds = 12f;

        /// <summary>朝向前瞻距离。</summary>
        private const float AimLookAheadDistance = 10f;

        /// <summary>跟随时靠到这个距离内就停。</summary>
        private const float FollowStopDistance = 2.5f;

        /// <summary>跟随掉队超过这个距离直接瞬移（与现有 NPC 跟随同量级）。</summary>
        private const float FollowTeleportDistance = 40f;

        /// <summary>跟随时的重规划间隔。</summary>
        private const float FollowRepathSeconds = 0.6f;

        private CharacterMainControl _character;
        private AI_PathControl _pathControl;
        private Vector3 _homePosition;
        private float _wanderRadius = 8f;
        private float _nextMoveTime;
        private float _pathDeadline;
        private float _pauseUntil;
        private bool _ready;
        private bool _held;
        private bool _dialogueHeld;
        private bool _pathPending;
        private int _pathRevision;
        private Transform _followTarget;
        private float _nextFollowPath;
        private Vector3 _visitPoint;
        private float _visitUntil;

        /// <summary>跟随时靠到多近就停（米）。崽按性格贴近或离远一点。</summary>
        internal float FollowStop { get; set; } = FollowStopDistance;

        /// <summary>离目标超过这个距离就跑起来，追上再走；0 = 从不跑（NPC 一直是走）。</summary>
        internal float RunBeyond { get; set; }

        /// <summary>
        /// 路线拉直了（挂着 FunnelModifier）：拐点贴着墙角，走到跟前再转。
        /// 官方离拐点 3 米就转向下一段，斜切过去会顶在墙上；最后一段仍从 3 米起收步。
        /// </summary>
        internal bool TurnAtCorners { get; set; }

        // ====================================================================
        // 装配
        // ====================================================================

        /// <summary>
        /// 接线。失败返回 false（此时组件会自我禁用，NPC 退回站桩）。
        /// </summary>
        /// <summary>
        /// 平时站在 home 不漫步，只有开了跟随才走（CR-2026-09-30-004）。给按人设站定的永久 NPC（折翎、无声钟守）用：
        /// 他们也能结婚，婚后开跟随要靠这个组件走路，所以组件照挂，只是不随便溜达。
        /// </summary>
        internal bool StayHomeUnlessFollowing { get; set; }
        internal bool HasPlayerFollow { get { return _followTarget != null; } }

        internal bool Bind(CharacterMainControl character, Vector3 homePosition, float wanderRadius)
        {
            _character = character;
            _homePosition = homePosition;
            _wanderRadius = wanderRadius > 0f ? wanderRadius : 8f;

            if (_character == null)
            {
                enabled = false;
                return false;
            }

            // A* 图是场景级资产。基地/大厅这类场景可能压根没有图，
            // 此时 Seeker.StartPath 的回调会带 error，NPC 会"就是不走"且毫无提示 ——
            // 所以这里提前判掉并明说，别让人去查一个不存在的 bug。
            if (AstarPath.active == null)
            {
                ModBehaviour.DevLog(LogPrefix + " 当前场景没有 A* 图（AstarPath.active 为空），"
                    + "捏脸 NPC 退回站桩: " + SafeName());
                enabled = false;
                return false;
            }

            try
            {
                Seeker seeker = gameObject.GetComponent<Seeker>();
                if (seeker == null)
                {
                    seeker = gameObject.AddComponent<Seeker>();
                }

                _pathControl = gameObject.GetComponent<AI_PathControl>();
                if (_pathControl == null)
                {
                    _pathControl = gameObject.AddComponent<AI_PathControl>();
                }

                // AI_PathControl 的这两个引用是 public 字段，官方靠 prefab 序列化填，
                // 我们是运行时组装，必须手动接上，否则它每帧解引用 null。
                _pathControl.seeker = seeker;
                _pathControl.controller = _character;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 装配寻路组件失败: " + e.Message);
                enabled = false;
                return false;
            }

            _ready = true;
            _nextMoveTime = Time.time + UnityEngine.Random.Range(MinIdleSeconds, MaxIdleSeconds);
            return true;
        }

        // ====================================================================
        // 主循环
        // ====================================================================

        private void Update()
        {
            if (!_ready || _character == null)
            {
                return;
            }

            try
            {
                // 朝向必须一直刷，**即使在对话中被挂起**：
                // 官方 Movement.UpdateAiming 每帧按 aimPoint 推朝向，
                // 停刷就会被生成时那个陈旧的 aimPoint 锁死（NPC 横着站/横着走）。
                UpdateFacing();
                if (TurnAtCorners) _pathControl.nextWaypointDistance = OnLastLeg() ? 3f : 0.5f;

                if (IsHeld || Time.time < _pauseUntil)
                {
                    return;
                }

                if (NPCInteractionGroupHelper.HasInteractionFocus(this))
                {
                    // 官方 AI_PathControl 会自行逐帧驱动角色，须同时停下现有路线并作废在途回调。
                    if (_pathPending || _pathControl.path != null) CancelMovement();
                    if (_followTarget == null) ScheduleNextMove();
                    return;
                }

                UpdateWander();
            }
            catch (Exception e)
            {
                // 移动出错不该拖垮 NPC 本身：停掉移动，NPC 退回站桩仍可交互。
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 移动更新异常，已停用移动: " + e.Message);
                CancelMovement();
                _ready = false;
                enabled = false;
            }
        }

        /// <summary>
        /// 每帧把 aimPoint 推到"当前位置 + 移动方向"。
        /// </summary>
        /// <remarks>
        /// **这一步不是可选优化，是必做项。**
        /// 官方 Movement.UpdateAiming() 的朝向优先级是：
        /// 若 aimPoint 距自身 &gt; 0.6m 且在瞄准，就朝 aimPoint，而不是朝移动方向。
        /// DuckNpcFactory 生成时设过一个固定的世界点 aimPoint，NPC 一旦走开，
        /// 那个陈旧的点会把模型朝向锁死在原地方向 —— 看起来像螃蟹横着走。
        /// 官方 AI 是靠 AICharacterController.Update 每帧重写 aimPoint 规避的，
        /// 我们没有那个 AI，就得自己来。
        /// </remarks>
        private void UpdateFacing()
        {
            if (!_pathControl.Moving)
            {
                return;
            }

            Vector3 velocity = _character.movementControl != null
                ? _character.movementControl.CurrentMoveDirectionXZ
                : Vector3.zero;

            if (velocity.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            _character.SetAimPoint(transform.position + velocity.normalized * AimLookAheadDistance);
        }

        private bool OnLastLeg()
        {
            if (_pathControl.path == null) return true;
            System.Collections.Generic.List<Vector3> way = _pathControl.path.vectorPath;
            if (way.Count < 3) return true;
            Vector3 corner = way[way.Count - 2];
            Vector3 end = way[way.Count - 1];
            // 到两头的距离加起来正好是这一段的长度：已经走在最后一段上了
            return Vector3.Distance(corner, transform.position) + Vector3.Distance(transform.position, end)
                < Vector3.Distance(corner, end) + 0.2f;
        }

        private void UpdateWander()
        {
            // 跟随在走路期间也要检查新目标；暂停/驻留已由 Update 优先拦截。
            if (_followTarget != null)
            {
                if (Time.time >= _nextMoveTime)
                {
                    MoveTowardFollowTarget();
                }
                return;
            }

            if (StayHomeUnlessFollowing)
            {
                return;
            }

            if (_pathControl.path != null || _pathPending)
            {
                // 寻路卡住（目标不可达、图有洞）时不能无限等，否则 NPC 会永久僵在原地。
                if (Time.time > _pathDeadline)
                {
                    CancelMovement();
                    ScheduleNextMove();
                }
                return;
            }

            if (Time.time < _nextMoveTime)
            {
                return;
            }

            MoveToRandomPointNearHome();
        }

        /// <summary>
        /// 跟随：离得远就走过去，够近就不动。
        /// </summary>
        private void MoveTowardFollowTarget()
        {
            // 主人走远了就不在那边待着了
            bool visiting = Time.time < _visitUntil && (_followTarget.position - _visitPoint).sqrMagnitude < 30f;
            Vector3 targetPos = visiting ? _visitPoint : _followTarget.position;
            float distance = Vector3.Distance(transform.position, targetPos);
            float stop = visiting ? 0.7f : FollowStop;
            // 快到了就早点回来看一眼，免得一路冲到人身上才停
            _nextMoveTime = Time.time + (distance <= stop ? FollowRepathSeconds
                : Mathf.Clamp((distance - stop) / 6f, 0.1f, FollowRepathSeconds));
            if (RunBeyond > 0f) _character.SetRunInput(distance > RunBeyond);

            if (distance <= stop)
            {
                CancelMovement();
                return;
            }

            // 掉队太远直接瞬移跟上，否则玩家过图/跑图后配偶会永远追不上。
            if (distance >= FollowTeleportDistance)
            {
                try
                {
                    CancelMovement();
                    _character.SetPosition(targetPos);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(LogPrefix + " [WARNING] 跟随瞬移失败: " + e.Message);
                }
                return;
            }

            // 计算尚未完成时保留这次请求，避免慢图被每 0.6 秒取消而永远算不完。
            // 距离过近/过远的分支仍可立即取消；异常超时后允许重试。
            if (_pathPending && Time.time <= _pathDeadline) return;
            // 快到时只是看距离看得勤，重新寻路仍按原来的间隔
            if (Time.time < _nextFollowPath) return;
            _nextFollowPath = Time.time + (TurnAtCorners ? FollowRepathSeconds * 0.5f : FollowRepathSeconds);
            RequestMovement(targetPos, true);
        }

        private void MoveToRandomPointNearHome()
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * _wanderRadius;
            Vector3 target = _homePosition + new Vector3(offset.x, 0f, offset.y);

            RequestMovement(target);
            ScheduleNextMove();
        }

        /// <summary>
        /// 只接管请求所有权；路径跟随仍由官方 AI_PathControl 完成。
        /// keepWalking：跟随时一直在重新寻路，旧路线先走着，新的算好再换，不一步一刹。
        /// </summary>
        private void RequestMovement(Vector3 target, bool keepWalking = false)
        {
            if (keepWalking) CancelRequest();
            else CancelMovement();
            int revision = _pathRevision;
            _pathPending = true;
            _pathDeadline = Time.time + PathTimeoutSeconds;
            _pathControl.seeker.StartPath(transform.position, target, path =>
            {
                // CancelCurrentPathRequest 不能替代所有权判断：已进入完成队列的旧回调也必须失效。
                if (revision != _pathRevision || !_ready || !isActiveAndEnabled
                    || _character == null || IsHeld || Time.time < _pauseUntil
                    || NPCInteractionGroupHelper.HasInteractionFocus(this)) return;
                _pathPending = false;
                if (path != null && !path.error)
                {
                    _pathControl.OnPathComplete(path);
                }
            });
        }

        /// <summary>作废还没算完的寻路，脚下的路线不动。</summary>
        private void CancelRequest()
        {
            unchecked { _pathRevision++; }
            _pathPending = false;
            if (_pathControl == null) return;
            try
            {
                if (_pathControl.seeker != null)
                {
                    _pathControl.seeker.CancelCurrentPathRequest(true);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 取消寻路失败: " + e.Message);
            }
        }

        private void CancelMovement()
        {
            CancelRequest();
            if (_pathControl == null) return;
            // 取消失败也要归零输入；所有权版本已经令旧回调失效。
            try
            {
                _pathControl.StopMove();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 停止移动失败: " + e.Message);
            }
        }

        private void OnDisable()
        {
            CancelMovement();
        }

        private void ScheduleNextMove()
        {
            _nextMoveTime = Time.time + UnityEngine.Random.Range(MinIdleSeconds, MaxIdleSeconds);
        }

        // ====================================================================
        // 外部控制
        // ====================================================================

        /// <summary>
        /// 开始跟随玩家（婚后配偶）。传 null 等同于 DisablePlayerFollow。
        /// </summary>
        /// <remarks>
        /// 跟随与漫步互斥：跟随目标非空时 UpdateWander 改为「离目标太远就走过去」。
        /// 复用同一套 AI_PathControl，不另起一套移动栈。
        /// </remarks>
        internal void EnablePlayerFollow(Transform target)
        {
            CancelMovement();
            _followTarget = target;
            _nextMoveTime = 0f;
            _nextFollowPath = 0f;
        }

        /// <summary>先去一个地方待 seconds 秒，再接着跟。只在跟随中有效，重复调用以最后一次为准。</summary>
        internal void VisitThenFollow(Vector3 point, float seconds)
        {
            _visitPoint = point;
            _visitUntil = Time.time + seconds;
            _nextMoveTime = 0f;
            _nextFollowPath = 0f;
        }

        /// <summary>自己走到一个点就停（不跟随、不漫步的角色用；走不到由调用方超时后 PauseFor 叫停）。</summary>
        internal void Stroll(Vector3 point)
        {
            if (_ready && !IsHeld) RequestMovement(point);
        }

        /// <summary>停止跟随，回到以 home 为中心的漫步。</summary>
        internal void DisablePlayerFollow()
        {
            CancelMovement();
            _followTarget = null;
            _nextMoveTime = Time.time + MinIdleSeconds;
        }

        /// <summary>把漫步中心挪到新位置（婚礼教堂驻留、离婚复位等）。</summary>
        internal void SetHome(Vector3 home)
        {
            _homePosition = home;
        }

        /// <summary>
        /// 无限期挂起移动，直到 Release()。
        /// </summary>
        /// <remarks>
        /// 供婚姻驻留等移动意图使用；对话通过独立的 HoldForDialogue 持有暂停。
        /// </remarks>
        internal void Hold()
        {
            _held = true;
            CancelMovement();
        }

        /// <summary>解除挂起，并在 idleSeconds 后才重新开始漫步。</summary>
        internal void Release(float idleSeconds)
        {
            _held = false;
            PauseFor(idleSeconds);
        }

        internal void HoldForDialogue()
        {
            _dialogueHeld = true;
            CancelMovement();
        }

        internal void ReleaseFromDialogue(float idleSeconds)
        {
            if (!_dialogueHeld) return;
            _dialogueHeld = false;
            PauseFor(idleSeconds);
        }

        /// <summary>当前是否被挂起。</summary>
        internal bool IsHeld
        {
            get { return _held || _dialogueHeld; }
        }

        /// <summary>停下并在原地待命指定秒数（对话期间用）。</summary>
        internal void PauseFor(float seconds)
        {
            CancelMovement();
            _pauseUntil = Mathf.Max(_pauseUntil, Time.time + Mathf.Max(0f, seconds));
            _nextMoveTime = Time.time;
        }

        /// <summary>是否正在移动。</summary>
        internal bool IsMoving
        {
            get
            {
                if (!_ready || _pathControl == null)
                {
                    return false;
                }
                try
                {
                    return _pathControl.Moving;
                }
                catch
                {
                    return false;
                }
            }
        }

        private string SafeName()
        {
            try
            {
                return gameObject.name;
            }
            catch
            {
                return "(未知)";
            }
        }
    }
}
