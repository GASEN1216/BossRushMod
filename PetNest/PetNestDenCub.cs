// ============================================================================
// PetNestDenCub.cs - 留在家里的一只崽怎么过日子
// ============================================================================
// 自己找事做：溜达、闻地、坐着、睡觉（爱挨着别的崽睡）、去找别的崽玩、追着跑。
// 对你的反应：走近了打招呼，走了送几步，听见「嘎嘎叫」应一声，能摸；你在基地里做的事由 PetNestDenScenes 告诉它。
// 粘人的（忠诚的，或者离不开你的）在基地里一直跟着你，你一停下就凑上来亲你。
// 由 PetNestDen 每 0.25 秒推一次；走路交给 DuckNpcMovement，动作交给 PetNestBody，表情在 PetNestEmote。
// ============================================================================

using Duckov.UI;
using UnityEngine;

namespace BossRush
{
    internal sealed class PetNestDenCub
    {
        private const float AwayRange = 48f;
        private const float BackRange = 40f;
        private const float ClingGap = 1.6f;

        private readonly PetNestDen _den;
        private readonly CharacterMainControl _self;
        private readonly PetNestBody _body;
        private readonly PetNestEmote _emote;
        private readonly DuckNpcMovement _movement;
        private readonly string _personality;

        private float _nextAt;
        private float _walkFrom;
        private float _movedAt;
        private float _leash;
        private float _walkUntil;
        private float _replyAt;
        private float _nextSnore;
        private float _nextBond;
        private float _nextGreet;
        private float _nextYield;
        private float _sceneUntil;
        private float _danceUntil;
        private float _comeAt;
        private float _comeGap;
        private float _nextKiss;
        private float _kissFrom;
        private Vector3 _beside;
        private Vector3 _via;
        private bool _detour;
        private readonly float _bulk;
        private bool _coming;
        private bool _parked;
        private bool _near;
        private bool _off;
        /// <summary>什么系的（PetNestQuirks）：窝边闲着时的招牌小动作、白天还是夜里犯困。</summary>
        private readonly PetNestQuirk _quirk;
        /// <summary>一天内刚自己出门回来：第一次见你先转一圈显摆。</summary>
        private bool _showOff;

        // 走到之后要做的
        private PetNestGesture _arriveGesture;
        private PetNestPosture _arrivePosture;
        private PetNestMood _arriveMood;
        private PetNestDenCub _arriveMate;
        private float _arriveStay;

        internal PetNestCompanionHandle Handle { get; private set; }
        internal string PetId { get; private set; }
        internal int Stage { get; private set; }
        internal bool Walking { get; private set; }
        internal bool Asleep { get; private set; }
        /// <summary>正粘着你。</summary>
        internal bool Clinging { get; private set; }
        internal float ClingSince { get; private set; }
        /// <summary>过来陪你做的那件事。</summary>
        internal PetNestCompany Company { get; set; }
        /// <summary>正要去的地方；没在走就是站着的地方。</summary>
        internal Vector3 Goal { get; private set; }

        internal bool Alive { get { return _self != null && _body != null; } }
        internal Vector3 Position { get { return _self != null ? _self.transform.position : Goal; } }
        /// <summary>正在演一出（打架）。</summary>
        internal bool InScene { get { return Alive && Time.time < _sceneUntil; } }
        /// <summary>能被叫去做别的。</summary>
        internal bool Free { get { return Alive && !_off && !InScene; } }

        internal PetNestDenCub(PetNestDen den, PetNestCompanionHandle handle, PetNestPetRecord pet)
        {
            _den = den;
            Handle = handle;
            PetId = pet.id;
            _self = handle.Character;
            _personality = pet.personalityId;
            Stage = PetNestBond.Stage(pet);
            _quirk = PetNestQuirks.Of(pet.lineageKey);
            long sinceHome = System.DateTime.UtcNow.Ticks - pet.lastHomeTicks;
            _showOff = pet.lastHomeTicks > 0 && sinceHome >= 0 && sinceHome < System.TimeSpan.TicksPerDay;
            _body = PetNestBody.For(_self);
            _emote = PetNestEmote.For(_self);
            _movement = _self.GetComponent<DuckNpcMovement>();
            if (_self.agentHolder != null) _self.agentHolder.ChangeHoldItem(null);
            // 个头大的站远一点，别把你挡住
            _bulk = Mathf.Clamp(_self.modelRoot.lossyScale.y - 0.7f, 0f, 0.6f);
            Goal = _self.transform.position;
            _nextAt = Time.time + Random.Range(1f, 4f);
            _nextKiss = Time.time + Random.Range(4f, 9f);
            _nextGreet = Time.time + 6f;
            PetNestDenPat.Attach(this, _self);
            PassThrough(true);
            _self.SetAimPoint(_self.transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 5f);
        }

        /// <summary>你在家待着的时候出来的：多半已经在睡觉、坐着了，不是一排站好等你。</summary>
        internal void SettleIn()
        {
            float roll = Random.value;
            if (roll < (Sleepy() ? 0.6f : 0.25f) && _den.MaySleep()) FallAsleep();
            else if (roll < 0.6f) Sit();
        }

        /// <summary>你和它互相穿得过去：它再粘人也不会把你堵在过道里。</summary>
        internal void PassThrough(bool ignore)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || _self == null) return;
            ECM2.CharacterMovement yours = player.GetComponent<ECM2.CharacterMovement>();
            ECM2.CharacterMovement its = _self.GetComponent<ECM2.CharacterMovement>();
            if (yours == null || its == null) return;
            yours.IgnoreCollision(its.collider, ignore);
            its.IgnoreCollision(yours.collider, ignore);
        }

        internal void Tick(CharacterMainControl player, float now)
        {
            if (!Alive) return;
            float distance = (player.transform.position - Position).magnitude;
            if (_off ? distance < BackRange : distance > AwayRange)
            {
                _off = !_off;
                _self.gameObject.SetActive(!_off);
            }
            if (_off) return;
            Transform focus = Company == PetNestCompany.Gaming || Clinging ? _den.Scenes.Focus : null;
            _body.Watch(Asleep || InScene ? null : focus != null ? focus : distance < 7f ? player.transform : null);

            if (_comeAt > 0f && now >= _comeAt && !InScene)
            {
                _comeAt = 0f;
                GoToPlayer(player, distance, now);
                return;
            }
            if (_detour && ((_via - Position).sqrMagnitude < 0.5f || (now > _walkFrom + 0.7f && !_movement.IsMoving))) Head(Goal);
            if (Walking)
            {
                if (_self.Velocity.sqrMagnitude > 0.05f) _movedAt = now;
                if (_coming)
                {
                    // 你走开了：改去你现在站的地方；快到了就放慢
                    if ((player.transform.position - _beside).magnitude > Mathf.Max(1.3f, distance * 0.25f)) Approach(player, _comeGap);
                    _self.SetRunInput((Goal - Position).sqrMagnitude > 5f);
                }
                // 到了、走太久了，或者被挡住一步也没挪动：就在这儿停下
                if (now > _walkUntil || now > _movedAt + 1.5f || (now > _walkFrom + 0.7f && !_movement.IsMoving)) Arrive(now);
                return;
            }
            if (InScene) return;
            if (!Clinging) NoticePlayer(player, distance, now);
            if (_replyAt > 0f && now >= _replyAt)
            {
                _replyAt = 0f;
                Act(Asleep ? PetNestGesture.Look : Random.value < 0.5f ? PetNestGesture.Hop : PetNestGesture.Tilt, PetNestMood.Note, 3f);
                return;
            }
            if (distance < 0.65f && _den.PlayerStill > 0.8f && now >= _nextYield && !Asleep && View.ActiveView == null)
            {
                // 你站到它身上了：让一步
                _nextYield = now + 4f;
                Vector3 aside;
                if (_den.TryBeside(this, player.transform.position, ClingGap + _bulk, out aside))
                {
                    Walk(aside, false, PetNestGesture.Look, PetNestPosture.Stand, 3f);
                    return;
                }
            }
            if (now < _danceUntil)
            {
                if (_body.Busy) return;
                Gesture(Random.value < 0.8f ? PetNestGesture.Dance : PetNestGesture.Spin);
                if (Random.value < 0.4f) _emote.Show(PetNestMood.Note, 2f);
                return;
            }
            if (Clinging)
            {
                Cling(player, distance, now);
                return;
            }
            if (Asleep && now >= _nextSnore)
            {
                _nextSnore = now + Random.Range(8f, 13f);
                if (distance < 12f) _emote.Show(PetNestMood.Sleep, 3f);
            }
            if (now < _nextAt || _body.Busy || Walking) return;
            if (Asleep)
            {
                WakeUp();
                _body.Play(PetNestGesture.Stretch);
                _nextAt = now + Random.Range(3f, 6f);
                return;
            }
            Choose(player, now);
        }

        #region 对你的反应

        private void NoticePlayer(CharacterMainControl player, float distance, float now)
        {
            if (!_near && distance < 4.5f)
            {
                _near = true;
                if (now >= _nextGreet) Greet(player, now);
            }
            else if (_near && distance > 7.5f)
            {
                _near = false;
                if (Asleep || Stage < PetNestBond.StageClose || Random.value < 0.4f
                    || (_den.transform.position - Position).sqrMagnitude > 36f) return;
                // 你要走了：送几步，停在窝边看着
                Vector3 away = player.transform.position - _den.transform.position;
                away.y = 0f;
                Vector3 spot;
                if (_den.TrySnap(_den.transform.position + away.normalized * 3.6f, this, out spot))
                    Walk(spot, false, PetNestGesture.Nod, PetNestPosture.Stand, Random.Range(4f, 7f));
            }
        }

        private void Greet(CharacterMainControl player, float now)
        {
            // 睡得沉的不一定醒
            if (Asleep && (Sleepy() || Random.value < 0.5f)) return;
            _nextGreet = now + 30f;
            RefreshStage();
            FaceTo(player.transform.position);
            _body.Excite(Stage * 0.34f);
            float stay = Random.Range(3f, 6f);
            if (_showOff)
            {
                // 刚从外面回来：先转一圈给你看，再照常
                _showOff = false;
                _body.Excite(1f);
                Act(PetNestGesture.Spin, PetNestMood.Star, stay);
                return;
            }
            if (Stage == PetNestBond.StageShy)
                Act(_personality == PetNestTuning.PersonalityCautious ? PetNestGesture.Flinch : PetNestGesture.Tilt, PetNestMood.Ask, stay);
            else if (Stage == PetNestBond.StageFamiliar) Act(PetNestGesture.Nod, PetNestMood.Note, stay);
            else Act(PetNestGesture.Hop, Stage == PetNestBond.StageClose ? PetNestMood.Note : PetNestMood.Heart, stay);
        }

        /// <summary>你嘎了一声：它们先后应你，不会齐声。</summary>
        internal void HearQuack()
        {
            if (Free && _replyAt <= 0f) _replyAt = Time.time + Random.Range(0.4f, 1.8f);
        }

        internal void Pat()
        {
            if (!Alive) return;
            if (InScene) LeaveScene(0f);
            if (Walking) StopWalking();
            float now = Time.time;
            _danceUntil = 0f;
            _body.Excite(1f);
            if (CharacterMainControl.Main != null) FaceTo(CharacterMainControl.Main.transform.position);
            Act(_personality == PetNestTuning.PersonalityLazy ? PetNestGesture.Roll
                : Stage == PetNestBond.StageInseparable ? PetNestGesture.Kiss : PetNestGesture.Nuzzle, PetNestMood.Heart, Random.Range(5f, 9f));
            if (now < _nextBond) return;
            _nextBond = now + 180f;
            PetNestBond.Grow(PetId, 2);
            RefreshStage();
        }

        /// <summary>听见枪响：莽的跟着比划，胆小的躲到窝后面，懒的被吵醒发脾气，别的看看你。</summary>
        internal void HearShot(CharacterMainControl player)
        {
            switch (_personality)
            {
                case PetNestTuning.PersonalityReckless:
                    FaceTo(player.GetCurrentAimPoint());
                    Act(PetNestGesture.Stomp, PetNestMood.Star, 3f);
                    Swing();
                    return;
                case PetNestTuning.PersonalityCautious:
                    Act(PetNestGesture.Flinch, PetNestMood.Sweat, 6f);
                    Vector3 spot;
                    Vector3 away = _den.transform.position - player.transform.position;
                    away.y = 0f;
                    if (!Clinging && _den.TrySnap(_den.transform.position + away.normalized * 2.2f, this, out spot))
                        Walk(spot, true, PetNestGesture.None, PetNestPosture.Cower, Random.Range(6f, 10f));
                    return;
                case PetNestTuning.PersonalityLazy:
                    if (Asleep) Act(PetNestGesture.Stomp, PetNestMood.Angry, 4f);
                    else Act(PetNestGesture.Tilt, PetNestMood.Ask, 3f);
                    return;
                default:
                    Act(PetNestGesture.Look, PetNestMood.Alert, 3f);
                    return;
            }
        }

        /// <summary>看见你挥刀：莽的学一下，胆小的往后缩。</summary>
        internal void SeeSwing(CharacterMainControl player)
        {
            FaceTo(player.transform.position);
            if (_personality == PetNestTuning.PersonalityCautious) { Act(PetNestGesture.Flinch, PetNestMood.Alert, 3f); return; }
            if (_personality != PetNestTuning.PersonalityReckless) { Act(PetNestGesture.Tilt, PetNestMood.Ask, 3f); return; }
            Act(PetNestGesture.Hop, PetNestMood.Star, 3f);
            Swing();
        }

        private void Swing()
        {
            if (_self.characterModel != null) _self.characterModel.ForcePlayAttackAnimation();
        }

        internal void Dance(float now, float seconds)
        {
            // 懒的睡着了就不起来跳
            if (Asleep && _personality == PetNestTuning.PersonalityLazy) return;
            if (Asleep) WakeUp();
            if (Walking) StopWalking();
            _body.SetPosture(PetNestPosture.Stand);
            _body.Excite(1f);
            _danceUntil = now + seconds;
            _nextAt = _danceUntil;
        }

        /// <summary>过 delay 秒到你跟前来：停在 gap 米外，做个动作，留 stay 秒。粘着你的原地做。</summary>
        internal void Come(float gap, PetNestGesture gesture, PetNestMood mood, PetNestPosture posture, float stay, float delay)
        {
            if (Walking) StopWalking();
            _comeAt = Time.time + delay;
            _comeGap = gap;
            _arriveGesture = gesture;
            _arriveMood = mood;
            _arrivePosture = posture;
            _arriveStay = stay;
            _arriveMate = null;
            _nextAt = _comeAt + 1f;
        }

        private void GoToPlayer(CharacterMainControl player, float distance, float now)
        {
            if (Asleep) WakeUp();
            _danceUntil = 0f;
            _coming = true;
            _near = true;
            _nextGreet = now + 30f;
            if (Clinging || _movement == null || !_movement.enabled || distance < _comeGap + 0.4f || !Approach(player, _comeGap))
            {
                Arrive(now);
                return;
            }
            _body.SetPosture(PetNestPosture.Stand);
            Walking = true;
            _walkUntil = now + 5f + distance / 1.6f;
        }

        /// <summary>走到你身边空着的那个方位。</summary>
        private bool Approach(CharacterMainControl player, float gap)
        {
            Vector3 spot;
            if (!_den.TryBeside(this, player.transform.position, gap + _bulk, out spot)) return false;
            _beside = player.transform.position;
            Head(spot);
            return true;
        }

        private void Head(Vector3 spot)
        {
            Goal = spot;
            _walkFrom = _movedAt = Time.time;
            _detour = _den.TryDetour(this, spot, out _via);
            _movement.Stroll(_via);
        }

        #endregion

        #region 粘着你

        private bool Clingy()
        {
            return Stage == PetNestBond.StageInseparable
                || (_personality == PetNestTuning.PersonalityLoyal && Stage >= PetNestBond.StageFamiliar);
        }

        private void BeginCling(CharacterMainControl player, float now)
        {
            Clinging = true;
            ClingSince = now;
            Company = PetNestCompany.None;
            _nextAt = now + 3f;
            Trail(player);
        }

        private void Trail(CharacterMainControl player)
        {
            _parked = false;
            _detour = false;
            _kissFrom = 0f;
            _body.SetPosture(PetNestPosture.Stand);
            _movement.FollowStop = ClingGap + _bulk;
            _movement.RunBeyond = 4f;
            _movement.EnablePlayerFollow(player.transform);
        }

        /// <summary>换别的崽粘你，它先回窝边。</summary>
        internal void EndCling()
        {
            Clinging = false;
            _kissFrom = 0f;
            StopWalking();
            _nextAt = Time.time + 1f;
        }

        private void Cling(CharacterMainControl player, float distance, float now)
        {
            if (_parked ? distance > _leash : _den.PlayerStill < 0.7f)
            {
                // 你走它就跟着
                if (_parked) Trail(player);
                return;
            }
            if (_den.PlayerStill < 0.7f || _body.Busy) return;
            if (!_parked)
            {
                // 你停下了：跟到跟前，在你旁边找个地方待着，不挤你（没空位、走不过来就待在最近的地方）
                _leash = 2.8f + _bulk;
                if (distance > _leash)
                {
                    if (distance > 5f || _movement.IsMoving || _den.PlayerStill < 2.5f) return;
                    _leash = distance + 0.5f;
                }
                _parked = true;
                _movement.DisablePlayerFollow();
                _self.SetRunInput(false);
                Approach(player, ClingGap);
                return;
            }
            // 落脚的地方被挡住了：就在这儿待着，不顶着东西一直走
            if (_movement.IsMoving && now > _walkFrom + 4.5f) Halt();
            if (_kissFrom > 0f)
            {
                // 正凑过来
                if ((_movement.IsMoving || now < _kissFrom + 0.6f) && now < _kissFrom + 2.4f) return;
                _kissFrom = 0f;
                Halt();
                _nextKiss = now + Random.Range(9f, 18f);
                if (distance > 1.7f + _bulk) return;
                FaceTo(player.transform.position);
                _body.Excite(1f);
                Gesture(PetNestGesture.Kiss, PetNestMood.Heart);
                return;
            }
            if (now >= _nextKiss && distance < 5f && View.ActiveView == null && _den.Scenes.Focus == null)
            {
                _body.SetPosture(PetNestPosture.Stand);
                if (Approach(player, 0.8f)) _kissFrom = now;
                else _nextKiss = now + 3f;
                return;
            }
            if (!_movement.IsMoving) FaceTo(_den.Scenes.Focus != null ? _den.Scenes.Focus.position : player.transform.position);
            if (now < _nextAt || distance > 4f) return;
            _nextAt = now + Random.Range(4f, 8f);
            if (_den.PlayerStill > 5f) _body.SetPosture(PetNestPosture.Sit);
            if (_den.Scenes.KeepCompany(this)) return;
            int roll = Random.Range(0, 100);
            if (roll < 30) Gesture(PetNestGesture.Tilt);
            else if (roll < 50) Gesture(PetNestGesture.Look);
            else if (roll < 68) Gesture(PetNestGesture.Beg, PetNestMood.Heart);
            else if (roll < 80) Gesture(PetNestGesture.Spin, PetNestMood.Note);
        }

        #endregion

        #region 演一出

        internal void EnterScene(float seconds)
        {
            if (Asleep) WakeUp();
            if (Walking) StopWalking();
            _comeAt = 0f;
            _danceUntil = 0f;
            if (Clinging)
            {
                _movement.DisablePlayerFollow();
                _parked = true;
            }
            _body.SetPosture(PetNestPosture.Stand);
            _sceneUntil = Time.time + seconds;
        }

        internal void LeaveScene(float rest)
        {
            _sceneUntil = 0f;
            _nextAt = Time.time + rest;
        }

        /// <summary>打架被你撞见。</summary>
        internal void Caught(CharacterMainControl player)
        {
            FaceTo(player.transform.position);
            Gesture(PetNestGesture.Nod, PetNestMood.Sweat);
        }

        /// <summary>生闷气：跑到一边坐着。</summary>
        internal void Sulk()
        {
            Vector3 spot;
            if (Clinging) EndCling();
            if (_den.TryFindSpot(this, out spot)) Walk(spot, true, PetNestGesture.None, PetNestPosture.Sit, Random.Range(9f, 14f));
        }

        internal void Squeal()
        {
            if (Alive) PetNestVoice.Speak(_self, PetNestService.TryGetPet(PetId), true);
        }

        /// <summary>只做动作，不管它原来在干什么。</summary>
        internal void Gesture(PetNestGesture gesture)
        {
            if (Alive) _body.Play(gesture);
        }

        internal void Gesture(PetNestGesture gesture, PetNestMood mood)
        {
            if (!Alive) return;
            _body.Play(gesture);
            Express(mood, 2.2f);
        }

        /// <summary>醒过来站好，做个动作，再过 rest 秒才找别的事。</summary>
        internal void Act(PetNestGesture gesture, PetNestMood mood, float rest)
        {
            if (!Alive) return;
            if (Asleep) WakeUp();
            _body.SetPosture(PetNestPosture.Stand);
            _nextAt = Time.time + rest;
            Gesture(gesture, mood);
        }

        #endregion

        #region 自己找事做

        private bool Sleepy()
        {
            bool night = TimeOfDayController.Instance != null && TimeOfDayController.Instance.AtNight;
            return PetNestQuirks.DenSleepy(_quirk, _personality == PetNestTuning.PersonalityLazy, night);
        }

        private void Choose(CharacterMainControl player, float now)
        {
            if (Company != PetNestCompany.None)
            {
                if ((player.transform.position - Position).sqrMagnitude < 25f && _den.Scenes.KeepCompany(this))
                {
                    _nextAt = now + Random.Range(3f, 7f);
                    return;
                }
                Company = PetNestCompany.None;
            }
            if (Clingy() && _movement != null && _movement.enabled && _den.TakeCling(now))
            {
                BeginCling(player, now);
                return;
            }
            Vector3 spot;
            if ((_den.transform.position - Position).sqrMagnitude > 36f && _den.TryFindSpot(this, out spot))
            {
                // 陪完你了，自己走回窝边
                Walk(spot, false, PetNestGesture.Look, PetNestPosture.Stand, Random.Range(3f, 6f));
                return;
            }
            int roll = Random.Range(0, 100);
            if (roll < (Sleepy() ? 38 : 12) && _den.MaySleep()) { GoSleep(); return; }
            roll = Random.Range(0, 100);
            if (roll < 20) { Sit(); return; }
            if (roll < 48 && TryPlayWithMate()) return;
            if (roll < 76 && _den.TryFindSpot(this, out spot))
            {
                Walk(spot, false, Random.value < 0.6f ? PetNestGesture.Sniff : PetNestGesture.Look, PetNestPosture.Stand, Random.Range(3f, 7f));
                return;
            }
            _body.SetPosture(PetNestPosture.Stand);
            _nextAt = now + Random.Range(4f, 8f);
            PetNestGesture flourish = PetNestQuirks.DenFlourish(_quirk);
            if (flourish != PetNestGesture.None && Random.value < 0.3f)
            {
                // 各系的招牌小动作：冰系打滚、火系伸懒腰、电系转圈、毒系闻地、幽灵系张望、空间系蹦一下
                _body.Play(flourish);
                if (_quirk == PetNestQuirk.Ember) _body.SetPosture(PetNestPosture.Sit);
                return;
            }
            switch (_personality)
            {
                case PetNestTuning.PersonalityReckless: _body.Play(PetNestGesture.Stomp); break;
                case PetNestTuning.PersonalityCautious: _body.Play(PetNestGesture.Look); break;
                case PetNestTuning.PersonalityLazy: _body.Play(PetNestGesture.Roll); break;
                default: _body.Play(Random.value < 0.5f ? PetNestGesture.Stretch : PetNestGesture.Spin); break;
            }
        }

        /// <summary>去找另一只：凑过去蹭蹭，或者一前一后跑一圈。</summary>
        private bool TryPlayWithMate()
        {
            PetNestDenCub mate = _den.FindMate(this, false);
            if (mate == null) return false;
            Vector3 spot;
            if (Random.value < (_personality == PetNestTuning.PersonalityReckless ? 0.6f : 0.35f) && _den.TryFindSpot(mate, out spot))
            {
                // 你追我赶：它先跑，我跟着跑到它旁边
                Vector3 beside;
                if (!_den.TrySnap(spot + (Position - spot).normalized * 1.15f, this, out beside)) return false;
                mate.Walk(spot, true, PetNestGesture.Hop, PetNestPosture.Stand, Random.Range(3f, 6f));
                Walk(beside, true, PetNestGesture.Hop, PetNestPosture.Stand, Random.Range(3f, 6f));
                _emote.Show(PetNestMood.Note, 2f);
                return true;
            }
            Vector3 gap = Position - mate.Position;
            gap.y = 0f;
            if (!_den.TrySnap(mate.Position + gap.normalized * 1.15f, this, out spot)) return false;
            Walk(spot, false, PetNestGesture.Nuzzle, PetNestPosture.Stand, Random.Range(3f, 6f));
            _arriveMate = mate;
            return true;
        }

        private void GoSleep()
        {
            PetNestDenCub mate = _den.FindMate(this, true);
            Vector3 spot;
            if (mate != null)
            {
                Vector3 gap = Position - mate.Position;
                gap.y = 0f;
                // 已经挨着了就地睡，没挨着先凑过去
                if (gap.sqrMagnitude > 2f && _den.TrySnap(mate.Position + gap.normalized * 1.05f, this, out spot))
                {
                    Walk(spot, false, PetNestGesture.None, PetNestPosture.Sleep, 0f);
                    return;
                }
            }
            FallAsleep();
        }

        private void FallAsleep()
        {
            Asleep = true;
            _body.SetPosture(PetNestPosture.Sleep);
            _nextSnore = Time.time + Random.Range(1f, 6f);
            _nextAt = Time.time + Random.Range(25f, 55f) * (Sleepy() ? 1.5f : 1f);
        }

        private void WakeUp()
        {
            Asleep = false;
            _body.SetPosture(PetNestPosture.Stand);
            _emote.Hide();
        }

        private void Sit()
        {
            _body.SetPosture(PetNestPosture.Sit);
            _nextAt = Time.time + Random.Range(9f, 20f);
        }

        #endregion

        #region 走路

        internal void Walk(Vector3 point, bool run, PetNestGesture gesture, PetNestPosture posture, float stay)
        {
            if (Walking) StopWalking();
            _arriveGesture = gesture;
            _arrivePosture = posture;
            _arriveMate = null;
            _arriveStay = stay;
            _coming = false;
            _comeAt = 0f;
            _body.SetPosture(PetNestPosture.Stand);
            _walkUntil = Time.time + 6f + (point - Position).magnitude / 1.5f;
            if (_movement == null || !_movement.enabled)
            {
                // 这里没有能走的路：原地做
                Arrive(Time.time);
                return;
            }
            Walking = true;
            _self.SetRunInput(run);
            Head(point);
        }

        private void Halt()
        {
            _detour = false;
            Goal = Position;
            _movement.PauseFor(0f);
        }

        private void StopWalking()
        {
            Walking = false;
            _detour = false;
            Goal = Position;
            _self.SetRunInput(false);
            if (_movement == null) return;
            if (!Clinging) _movement.DisablePlayerFollow();
            _movement.PauseFor(0f);
        }

        private void Arrive(float now)
        {
            if (Walking) StopWalking();
            PetNestDenCub mate = _arriveMate;
            _arriveMate = null;
            _nextAt = now + _arriveStay;
            if (_arrivePosture == PetNestPosture.Sleep) { FallAsleep(); return; }
            _body.SetPosture(_arrivePosture);
            if (_arriveGesture != PetNestGesture.None) _body.Play(_arriveGesture);
            if (_coming)
            {
                _coming = false;
                if (CharacterMainControl.Main != null) FaceTo(CharacterMainControl.Main.transform.position);
                _body.Excite(Stage * 0.34f);
                Express(_arriveMood, 2.4f);
            }
            if (mate == null || !mate.Free || mate.Asleep || mate.Walking || (mate.Position - Position).sqrMagnitude > 4f) return;
            FaceTo(mate.Position);
            mate.Answer(this, now);
        }

        /// <summary>别的崽凑过来了：转过去，回它一下。</summary>
        private void Answer(PetNestDenCub other, float now)
        {
            _body.SetPosture(PetNestPosture.Stand);
            FaceTo(other.Position);
            _body.Play(Random.value < 0.5f ? PetNestGesture.Tilt : PetNestGesture.Nuzzle);
            _emote.Show(Random.value < 0.6f ? PetNestMood.Note : PetNestMood.Heart, 2f);
            _nextAt = Mathf.Max(_nextAt, now + 3f);
        }

        internal void FaceTo(Vector3 point)
        {
            if (Alive) _self.SetAimPoint(point + Vector3.up * 0.5f);
        }

        private void RefreshStage()
        {
            Stage = PetNestBond.Stage(PetNestService.TryGetPet(PetId));
        }

        private void Express(PetNestMood mood, float seconds)
        {
            _emote.Show(mood, seconds);
            PetNestVoice.Speak(_self, PetNestService.TryGetPet(PetId), false);
        }

        #endregion
    }
}
