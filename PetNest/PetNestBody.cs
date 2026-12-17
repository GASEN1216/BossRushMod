// ============================================================================
// PetNestBody.cs - 崽的身体语言：小动作、坐卧、看人、眨眼、摇尾巴
// ============================================================================
// 崽不说人话，想什么全靠动作（参照《洛克王国：世界》：像婴儿，单纯、有点傻气）。
// 官方动画只有站、走、滚、砍四种，这里在动画之后把姿势叠到骨头上，不加任何动画资源：
//   - 骨头按名字找（官方角色共用一副骨架）；找不到头和脊椎的模型只动整个身子，照样能蹦能抖；
//   - 叠加只在动画写完之后做，动画这一帧没写过的骨头从记下的原值重新叠，不会越转越歪；
//   - 整身的动作只动 characterModel，碰撞体、瞄准、血条都不受影响；
//   - 组件随角色一起销毁；离主人太远时整段跳过。
// 决定「什么时候做什么」的是 PetNestLife.cs，这里只管怎么动。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>一次性的小动作，做完自己收住。</summary>
    internal enum PetNestGesture
    {
        None,
        /// <summary>原地蹦两下（高兴）。</summary>
        Hop,
        /// <summary>转一圈（很高兴）。</summary>
        Spin,
        /// <summary>歪头（好奇、听你说话）。</summary>
        Tilt,
        /// <summary>抖抖身子（淋了雨、睡醒、站起来）。</summary>
        Shake,
        /// <summary>点点头（应一声）。</summary>
        Nod,
        /// <summary>伸懒腰。</summary>
        Stretch,
        /// <summary>低头闻地。</summary>
        Sniff,
        /// <summary>左右张望。</summary>
        Look,
        /// <summary>仰着头扑翅膀（讨吃的、要抱）。</summary>
        Beg,
        /// <summary>贴上来蹭。</summary>
        Nuzzle,
        /// <summary>吓一跳，往后缩。</summary>
        Flinch,
        /// <summary>躺倒打滚。</summary>
        Roll,
        /// <summary>跺脚（闹脾气）。</summary>
        Stomp,
        /// <summary>踮脚亲两口。</summary>
        Kiss,
        /// <summary>往前一撞（打闹）。</summary>
        Bump,
        /// <summary>被撞翻，蹬蹬腿再爬起来。</summary>
        Tumble,
        /// <summary>跟着音乐扭。</summary>
        Dance,
    }

    /// <summary>一直保持的姿势。</summary>
    internal enum PetNestPosture
    {
        Stand,
        /// <summary>坐着。</summary>
        Sit,
        /// <summary>缩成一团打盹。</summary>
        Sleep,
        /// <summary>躺平（被打趴以后歇着）。</summary>
        Lie,
        /// <summary>缩着发抖。</summary>
        Cower,
    }

    // 排在官方 CustomFaceInstance.LateUpdate 之前：它要按骨头的最终位置摆翅膀。
    [DefaultExecutionOrder(-60)]
    internal sealed class PetNestBody : MonoBehaviour
    {
        private const float MaxViewDistanceSqr = 45f * 45f;
        private const float MaxHeadYaw = 62f;
        private const float MaxHeadPitchUp = 34f;
        private const float MaxHeadPitchDown = 24f;

        /// <summary>一个姿势。角度一律按崽自己的前后左右算：x 低头、y 往右转、z 往右歪。</summary>
        private struct Pose
        {
            internal Vector3 Offset;
            internal Vector3 Turn;
            internal float Stretch;
            internal Vector3 Spine;
            internal Vector3 Head;
            internal float Arms;
            internal float Legs;
            internal float Eyes;
        }

        private struct Bone
        {
            internal Transform Transform;
            private Quaternion _base;
            private Quaternion _written;
            private bool _has;

            internal void Add(Quaternion frame, Vector3 euler)
            {
                if (Transform == null) return;
                Quaternion now = Transform.localRotation;
                if (_has && now == _written) now = _base;
                _base = now;
                Transform.localRotation = now;
                if (euler.sqrMagnitude > 0.0001f)
                    Transform.rotation = frame * Quaternion.Euler(euler) * Quaternion.Inverse(frame) * Transform.rotation;
                _written = Transform.localRotation;
                _has = true;
            }
        }

        private CharacterMainControl _self;
        private Transform _model;
        private Vector3 _modelPosition;
        private Quaternion _modelRotation;
        private Vector3 _modelScale;
        private Bone _spine;
        private Bone _head;
        private Bone _armL;
        private Bone _armR;
        private Bone _legL;
        private Bone _legR;
        private Bone _tail;
        private Transform _eyeL;
        private Transform _eyeR;
        private Vector3 _eyeScale;

        private PetNestGesture _gesture;
        private float _gestureTime;
        private float _gestureSeconds;
        private PetNestPosture _posture;
        private PetNestPosture _shownPosture;
        private float _postureWeight;
        private Transform _lookAt;
        private float _lookYaw;
        private float _lookPitch;
        private float _excite;
        private float _blinkAt;
        private float _seed;

        internal PetNestPosture Posture { get { return _posture; } }

        /// <summary>正在做一个小动作。</summary>
        internal bool Busy { get { return _gesture != PetNestGesture.None; } }

        internal static PetNestBody For(CharacterMainControl self)
        {
            if (self == null || self.characterModel == null) return null;
            PetNestBody body = self.GetComponent<PetNestBody>();
            if (body != null) return body;
            body = self.gameObject.AddComponent<PetNestBody>();
            body.Bind(self);
            return body;
        }

        private void Bind(CharacterMainControl self)
        {
            _self = self;
            _model = self.characterModel.transform;
            _modelPosition = _model.localPosition;
            _modelRotation = _model.localRotation;
            _modelScale = _model.localScale;
            _seed = UnityEngine.Random.value * 10f;
            _blinkAt = Time.time + 2f;
            Transform[] all = _model.GetComponentsInChildren<Transform>(true);
            _spine.Transform = Find(all, "Spine.002");
            _head.Transform = Find(all, "Head");
            _armL.Transform = Find(all, "UpperArm.L");
            _armR.Transform = Find(all, "UpperArm.R");
            _legL.Transform = Find(all, "Thigh.L");
            _legR.Transform = Find(all, "Thigh.R");
            _tail.Transform = Find(all, "TailSocket");
            try
            {
                CustomFaceInstance face = self.characterModel.CustomFace;
                CustomFacePart eyes = face != null ? face.eyePart.PartInstance : null;
                if (eyes != null && eyes.leftObject != null && eyes.rightObject != null)
                {
                    _eyeL = eyes.leftObject;
                    _eyeR = eyes.rightObject;
                    _eyeScale = _eyeL.localScale;
                }
            }
            catch (Exception) { /* 没有可动的眼睛就不眨眼 */ }
        }

        private static Transform Find(Transform[] all, string name)
        {
            for (int i = 0; i < all.Length; i++)
                if (string.Equals(all[i].name, name, StringComparison.Ordinal)) return all[i];
            return null;
        }

        /// <summary>做一个小动作。正在做别的就换成新的。</summary>
        internal void Play(PetNestGesture gesture)
        {
            _gesture = gesture;
            _gestureTime = 0f;
            _gestureSeconds = Seconds(gesture);
        }

        internal void SetPosture(PetNestPosture posture)
        {
            _posture = posture;
        }

        /// <summary>头朝着谁；传 null 就看前面。</summary>
        internal void Watch(Transform target)
        {
            _lookAt = target;
        }

        /// <summary>高兴劲儿：尾巴摇得欢，一会儿自己平下来。</summary>
        internal void Excite(float amount)
        {
            _excite = Mathf.Clamp01(Mathf.Max(_excite, amount));
        }

        /// <summary>马上停下所有小动作站好（要打架了）。</summary>
        internal void Snap()
        {
            _gesture = PetNestGesture.None;
            _posture = PetNestPosture.Stand;
            _lookAt = null;
        }

        private void LateUpdate()
        {
            if (_model == null) { enabled = false; return; }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            CharacterMainControl main = CharacterMainControl.Main;
            if (main != null && (main.transform.position - transform.position).sqrMagnitude > MaxViewDistanceSqr) return;

            Pose pose = default(Pose);
            TickPosture(dt, ref pose);
            TickGesture(dt, ref pose);
            TickLook(dt);
            _excite = Mathf.MoveTowards(_excite, 0f, dt * 0.16f);

            Apply(ref pose);
            ApplyEyes(pose.Eyes);
        }

        private void TickPosture(float dt, ref Pose pose)
        {
            // 跑起来就先站直，停下再按姿势坐下 / 躺下
            bool still = _self.Velocity.sqrMagnitude < 0.09f;
            PetNestPosture wanted = still ? _posture : PetNestPosture.Stand;
            if (_shownPosture != wanted)
            {
                _postureWeight = Mathf.MoveTowards(_postureWeight, 0f, dt / 0.22f);
                if (_postureWeight <= 0f) _shownPosture = wanted;
            }
            else if (_shownPosture != PetNestPosture.Stand)
            {
                _postureWeight = Mathf.MoveTowards(_postureWeight, 1f, dt / 0.42f);
            }
            if (_shownPosture == PetNestPosture.Stand || _postureWeight <= 0f) return;

            float w = BossRushUI.SmoothStep(_postureWeight);
            float t = Time.time + _seed;
            switch (_shownPosture)
            {
                case PetNestPosture.Sit:
                    pose.Offset.y -= 0.15f * w;
                    pose.Offset.z -= 0.04f * w;
                    pose.Turn.x -= 9f * w;
                    pose.Legs += 74f * w;
                    pose.Head.x += 6f * w;
                    pose.Arms += (6f + 3f * Mathf.Sin(t * 1.3f)) * w;
                    break;
                case PetNestPosture.Sleep:
                {
                    float breath = Mathf.Sin(t * 1.7f);
                    pose.Offset.y -= 0.17f * w;
                    pose.Legs += 70f * w;
                    pose.Turn.x += 7f * w;
                    pose.Turn.z += 5f * w;
                    pose.Spine.x += (14f + breath * 2.5f) * w;
                    pose.Head.x += (30f + breath * 3.5f) * w;
                    pose.Head.z += 13f * w;
                    pose.Stretch += breath * 0.025f * w;
                    pose.Eyes = Mathf.Max(pose.Eyes, w);
                    break;
                }
                case PetNestPosture.Lie:
                    pose.Turn.x -= 78f * w;
                    pose.Offset.y += 0.35f * w;
                    pose.Offset.z += 0.2f * w;
                    pose.Stretch += Mathf.Sin(t * 3.4f) * 0.03f * w;
                    pose.Eyes = Mathf.Max(pose.Eyes, 0.85f * w);
                    break;
                case PetNestPosture.Cower:
                    pose.Offset.y -= 0.13f * w;
                    pose.Legs += 46f * w;
                    pose.Spine.x += 20f * w;
                    pose.Head.x += 18f * w;
                    pose.Turn.z += Mathf.Sin(t * 34f) * 1.1f * w;
                    break;
            }
        }

        private void TickGesture(float dt, ref Pose pose)
        {
            if (_gesture == PetNestGesture.None) return;
            _gestureTime += dt;
            float p = _gestureTime / _gestureSeconds;
            if (p >= 1f) { _gesture = PetNestGesture.None; return; }
            // 起手和收尾各有一小段过渡，中途换动作也不会跳
            float w = Mathf.Min(Ramp(p, 0f, 0.12f), 1f - Ramp(p, 0.86f, 1f));
            Evaluate(_gesture, p, w, ref pose);
        }

        private static float Seconds(PetNestGesture gesture)
        {
            switch (gesture)
            {
                case PetNestGesture.Hop: return 1.05f;
                case PetNestGesture.Spin: return 0.85f;
                case PetNestGesture.Tilt: return 1.5f;
                case PetNestGesture.Shake: return 0.95f;
                case PetNestGesture.Nod: return 0.8f;
                case PetNestGesture.Stretch: return 2f;
                case PetNestGesture.Sniff: return 2.1f;
                case PetNestGesture.Look: return 2.8f;
                case PetNestGesture.Beg: return 1.7f;
                case PetNestGesture.Nuzzle: return 1.7f;
                case PetNestGesture.Flinch: return 0.6f;
                case PetNestGesture.Roll: return 2.4f;
                case PetNestGesture.Stomp: return 1.3f;
                case PetNestGesture.Kiss: return 1.6f;
                case PetNestGesture.Bump: return 0.75f;
                case PetNestGesture.Tumble: return 2.6f;
                case PetNestGesture.Dance: return 2.4f;
                default: return 0.1f;
            }
        }

        private static void Evaluate(PetNestGesture gesture, float p, float w, ref Pose pose)
        {
            switch (gesture)
            {
                case PetNestGesture.Hop:
                {
                    float q = Mathf.Repeat(p * 2f, 1f);
                    float u = Mathf.Clamp01((q - 0.24f) / 0.52f);
                    float air = 4f * u * (1f - u);
                    float squash = q < 0.24f ? Bell(q / 0.24f) : q > 0.76f ? Bell((q - 0.76f) / 0.24f) : 0f;
                    pose.Offset.y += air * 0.3f;
                    pose.Stretch += air * 0.07f - squash * 0.15f;
                    pose.Arms += air * 74f;
                    pose.Head.x -= air * 14f;
                    break;
                }
                case PetNestGesture.Spin:
                {
                    float e = BossRushUI.SmoothStep(p);
                    pose.Turn.y += e * 360f;
                    pose.Turn.z += Bell(p) * 9f;
                    pose.Offset.y += Bell(p) * 0.12f;
                    pose.Arms += Bell(p) * 80f;
                    break;
                }
                case PetNestGesture.Tilt:
                    pose.Head.z += 24f * w;
                    pose.Spine.z += 6f * w;
                    pose.Head.x -= 4f * w;
                    break;
                case PetNestGesture.Shake:
                {
                    float fade = (1f - p) * w;
                    pose.Turn.y += Mathf.Sin(p * 46f) * 17f * fade;
                    pose.Head.z += Mathf.Sin(p * 46f + 1.2f) * 20f * fade;
                    pose.Arms += 30f * fade;
                    pose.Stretch -= 0.05f * fade;
                    break;
                }
                case PetNestGesture.Nod:
                    pose.Head.x += Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2f)) * 24f;
                    break;
                case PetNestGesture.Stretch:
                {
                    float down = Bell(Mathf.Clamp01(p / 0.5f));
                    float up = Bell(Mathf.Clamp01((p - 0.42f) / 0.58f));
                    pose.Turn.x += down * 24f - up * 13f;
                    pose.Stretch += up * 0.12f - down * 0.1f;
                    pose.Head.x -= down * 22f + up * 18f;
                    pose.Arms += up * 96f + down * 20f;
                    pose.Eyes = Mathf.Max(pose.Eyes, up);
                    break;
                }
                case PetNestGesture.Sniff:
                {
                    float sniff = Mathf.Sin(p * 52f) * 3f;
                    pose.Turn.x += 22f * w;
                    pose.Offset.z -= 0.05f * w;
                    pose.Spine.x += 14f * w;
                    pose.Head.x += (12f + sniff) * w;
                    pose.Head.y += Mathf.Sin(p * Mathf.PI * 2f) * 20f * w;
                    break;
                }
                case PetNestGesture.Look:
                {
                    // 看一边、停一下、再看另一边
                    float side = Ramp(p, 0.06f, 0.2f) - 2f * Ramp(p, 0.44f, 0.6f) + Ramp(p, 0.86f, 1f);
                    pose.Head.y += side * 50f;
                    pose.Spine.y += side * 13f;
                    pose.Head.x -= 8f * w;
                    pose.Stretch += 0.035f * w;
                    break;
                }
                case PetNestGesture.Beg:
                {
                    float flap = Mathf.Abs(Mathf.Sin(p * 24f));
                    pose.Head.x -= 22f * w;
                    pose.Turn.x -= 6f * w;
                    pose.Arms += flap * 58f * w;
                    pose.Offset.y += flap * 0.035f * w;
                    break;
                }
                case PetNestGesture.Nuzzle:
                    pose.Turn.x += 11f * w;
                    pose.Offset.z += 0.12f * w;
                    pose.Turn.z += Mathf.Sin(p * 15f) * 9f * w;
                    pose.Head.z += Mathf.Sin(p * 15f + 0.8f) * 17f * w;
                    pose.Eyes = Mathf.Max(pose.Eyes, w);
                    break;
                case PetNestGesture.Flinch:
                {
                    float k = p < 0.25f ? p / 0.25f : 1f - Ramp(p, 0.25f, 1f);
                    pose.Offset.z -= 0.16f * k;
                    pose.Offset.y += Bell(Mathf.Clamp01(p / 0.5f)) * 0.16f;
                    pose.Turn.x -= 15f * k;
                    pose.Arms += 70f * k;
                    pose.Stretch += 0.06f * k;
                    break;
                }
                case PetNestGesture.Roll:
                {
                    float lie = Mathf.Min(Ramp(p, 0f, 0.2f), 1f - Ramp(p, 0.8f, 1f));
                    pose.Turn.x -= 78f * lie;
                    pose.Offset.y += 0.35f * lie;
                    pose.Offset.z += 0.2f * lie;
                    pose.Turn.z += Mathf.Sin(p * 13f) * 30f * lie;
                    pose.Arms += (40f + Mathf.Sin(p * 30f) * 30f) * lie;
                    pose.Legs += Mathf.Sin(p * 30f) * 30f * lie;
                    pose.Eyes = Mathf.Max(pose.Eyes, lie);
                    break;
                }
                case PetNestGesture.Stomp:
                {
                    float step = Mathf.Sin(p * Mathf.PI * 8f);
                    pose.Turn.z += step * 8f * w;
                    pose.Offset.y += Mathf.Abs(step) * 0.05f * w;
                    pose.Head.x += 14f * w;
                    pose.Arms += 34f * w;
                    break;
                }
                case PetNestGesture.Kiss:
                {
                    float peck = Bell(Mathf.Clamp01((p - 0.16f) / 0.28f)) + Bell(Mathf.Clamp01((p - 0.5f) / 0.3f));
                    pose.Offset.z += 0.05f * w + peck * 0.2f;
                    pose.Offset.y += peck * 0.06f;
                    pose.Turn.x += 6f * w + peck * 10f;
                    pose.Head.x -= 16f * w;
                    pose.Arms += 34f * w + peck * 18f;
                    pose.Eyes = Mathf.Max(pose.Eyes, Mathf.Clamp01(peck * 1.4f));
                    break;
                }
                case PetNestGesture.Bump:
                {
                    float back = Bell(Mathf.Clamp01(p / 0.36f));
                    float hit = Bell(Mathf.Clamp01((p - 0.28f) / 0.44f));
                    pose.Offset.z += hit * 0.5f - back * 0.15f;
                    pose.Offset.y += hit * 0.15f;
                    pose.Turn.x += hit * 26f - back * 13f;
                    pose.Arms += hit * 72f;
                    pose.Stretch += hit * 0.05f - back * 0.09f;
                    break;
                }
                case PetNestGesture.Tumble:
                {
                    float lie = Mathf.Min(Ramp(p, 0f, 0.12f), 1f - Ramp(p, 0.8f, 1f));
                    pose.Turn.x -= 84f * lie;
                    pose.Offset.y += 0.35f * lie + Bell(Mathf.Clamp01(p / 0.18f)) * 0.26f;
                    pose.Offset.z -= 0.3f * lie;
                    pose.Arms += 70f * lie;
                    pose.Legs += Mathf.Sin(p * 34f) * 34f * lie * (1f - p);
                    pose.Head.z += Mathf.Sin(p * 12f) * 16f * lie;
                    pose.Eyes = Mathf.Max(pose.Eyes, 0.8f * lie);
                    break;
                }
                case PetNestGesture.Dance:
                {
                    float beat = Mathf.Sin(p * Mathf.PI * 8f);
                    pose.Offset.x += beat * 0.08f * w;
                    pose.Offset.y += Mathf.Abs(Mathf.Cos(p * Mathf.PI * 8f)) * 0.07f * w;
                    pose.Turn.z -= beat * 13f * w;
                    pose.Turn.y += Mathf.Sin(p * Mathf.PI * 4f) * 24f * w;
                    pose.Head.z += beat * 12f * w;
                    pose.Arms += (44f + beat * 34f) * w;
                    break;
                }
            }
        }

        private void TickLook(float dt)
        {
            float yaw = 0f;
            float pitch = 0f;
            bool awake = _posture != PetNestPosture.Sleep && _posture != PetNestPosture.Lie;
            if (awake && _lookAt != null && _head.Transform != null)
            {
                Vector3 to = Quaternion.Inverse(Facing()) * (_lookAt.position + Vector3.up * 0.9f - _head.Transform.position);
                float flat = new Vector2(to.x, to.z).magnitude;
                if (flat > 0.15f)
                {
                    float raw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    // 完全在身后就不硬扭，等身子转过来
                    yaw = Mathf.Abs(raw) > 135f ? 0f : Mathf.Clamp(raw, -MaxHeadYaw, MaxHeadYaw);
                    pitch = Mathf.Clamp(-Mathf.Atan2(to.y, flat) * Mathf.Rad2Deg, -MaxHeadPitchUp, MaxHeadPitchDown);
                }
            }
            float k = 1f - Mathf.Exp(-dt * 7f);
            _lookYaw = Mathf.Lerp(_lookYaw, yaw, k);
            _lookPitch = Mathf.Lerp(_lookPitch, pitch, k);
        }

        private Quaternion Facing()
        {
            return _model.parent != null ? _model.parent.rotation * _modelRotation : _modelRotation;
        }

        private void Apply(ref Pose pose)
        {
            _model.localPosition = _modelPosition + _modelRotation * pose.Offset;
            _model.localRotation = _modelRotation * Quaternion.Euler(pose.Turn);
            float y = 1f + pose.Stretch;
            float xz = 1f - pose.Stretch * 0.5f;
            _model.localScale = new Vector3(_modelScale.x * xz, _modelScale.y * y, _modelScale.z * xz);

            Quaternion frame = _model.rotation;
            float wag = Mathf.Sin((Time.time + _seed) * (6f + _excite * 16f)) * (4f + _excite * 34f);
            _spine.Add(frame, pose.Spine);
            _head.Add(frame, pose.Head + new Vector3(_lookPitch, _lookYaw, 0f));
            _armL.Add(frame, new Vector3(0f, 0f, pose.Arms));
            _armR.Add(frame, new Vector3(0f, 0f, -pose.Arms));
            _legL.Add(frame, new Vector3(-pose.Legs, 0f, 0f));
            _legR.Add(frame, new Vector3(-pose.Legs, 0f, 0f));
            _tail.Add(frame, new Vector3(0f, wag, 0f));
        }

        private void ApplyEyes(float closed)
        {
            if (_eyeL == null || _eyeR == null) return;
            float now = Time.time;
            if (now >= _blinkAt)
            {
                closed = Mathf.Max(closed, Bell(Mathf.Clamp01((now - _blinkAt) / 0.16f)));
                if (now > _blinkAt + 0.16f) _blinkAt = now + UnityEngine.Random.Range(1.6f, 5.2f);
            }
            Vector3 scale = new Vector3(_eyeScale.x, _eyeScale.y * Mathf.Lerp(1f, 0.12f, closed), _eyeScale.z);
            _eyeL.localScale = scale;
            _eyeR.localScale = scale;
        }

        private static float Ramp(float value, float from, float to)
        {
            return BossRushUI.SmoothStep(Mathf.Clamp01((value - from) / (to - from)));
        }

        private static float Bell(float value)
        {
            return Mathf.Sin(Mathf.Clamp01(value) * Mathf.PI);
        }
    }
}
