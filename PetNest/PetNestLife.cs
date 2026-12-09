// ============================================================================
// PetNestLife.cs - 崽怎么过日子：看你在干什么，自己找事做
// ============================================================================
// owner 2026-12-03：「学习洛克王国里面是如何让精灵有活着的感觉的」「弄成一个可以陪伴你的伙伴」。
// 照《洛克王国：世界》的几条做法：
//   - 像婴儿，单纯、有点傻气；不说人话，只有动作、表情和叫声；
//   - 对你做的事有反应：你嘎它也嘎、你停下它就坐过来、你翻东西它凑近看、你快倒了它着急；
//   - 性子不同，同一件事反应不同；跟你越亲，靠得越近；
//   - 有很多没什么用的小片段：闻地、打滚、追着自己转圈；
//   - 会跟你要东西：想被摸、想吃的时候，身上那一项「背包」临时变成「摸摸它」「喂它」，按键不变多。
// 纪律：
//   - 只做表现，不改战斗数值；一打起来立刻站好、闭嘴（PetNestCompanionAgent.Calm 为准）；
//   - 4 次 / 秒判断一次，热路径不分配；找附近敌人用固定数组，1.5 秒一次、只在局内；
//   - 听你「嘎」用官方 AIMainBrain.OnSoundSpawned，有崽在场才订阅，最后一只离场就退订；
//   - 走路全部交给 DuckNpcMovement，动作交给 PetNestBody，表情与叫声在 PetNestEmote。
// 2026-12-09 生态优化：
//   - 什么系的有什么小癖好（PetNestQuirks）：下雪冰系打滚、火系挨过来发抖，暴风天电系转圈，幽灵系夜里精神；
//   - 局内闲着时偶尔闻到你还没开过的箱子（PetNestSniff），跑过去闻一闻；你开箱靠官方 OnStartLoot，与「嘎」同一个订阅开关；
//   - 新记得的事：第一次带它去的地方、第一次在外面挨着你睡着、你快倒下时它替你放倒一个（PetNestMemories）。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.UI;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>它现在想要什么。</summary>
    internal enum PetNestWish
    {
        None,
        /// <summary>想被摸摸。</summary>
        Pat,
        /// <summary>想吃东西（你身上正好有，它也没吃饱）。</summary>
        Food,
    }

    internal sealed class PetNestLife : MonoBehaviour
    {
        private const float TickSeconds = 0.25f;
        /// <summary>官方「嘎嘎叫」发出的声音半径（CharacterMainControl.Quack）。脚步是 8 / 16，负重时 12 / 24，不会撞上。</summary>
        private const float QuackRadius = 15f;
        private const float WishSeconds = 24f;
        private const float SenseRadius = 15f;
        private const float YieldDistance = 0.95f;

        private static readonly List<PetNestLife> Living = new List<PetNestLife>();
        private static readonly Collider[] Around = new Collider[48];
        private static bool _listening;

        private CharacterMainControl _self;
        private PetNestCompanionAgent _agent;
        private PetNestBody _body;
        private PetNestEmote _emote;
        private PetNestBackpack _backpack;
        private DuckNpcMovement _movement;
        private string _petId;
        private string _personality;
        private int _stage;
        private bool _inRaid;
        private PetNestQuirk _quirk;
        private bool _sleptNoted;
        private bool _savedYou;
        private float _nextSniff;

        private float _nextTick;
        private float _playerStill;
        private float _nextMoment;
        private float _nextWish;
        private float _wishUntil;
        private float _nextWishCall;
        private float _nextWorry;
        private float _nextPeek;
        private float _nextBeg;
        private float _nextSense;
        private float _nextWarn;
        private float _nextSnore;
        private float _nextYield;
        private float _nextVoice;
        private float _nextTouch;
        private float _settleAt;
        private float _usualGap = 2.5f;
        private bool _close;
        private float _greetAt;
        private float _giftAt;
        private float _replyAt;
        private float _lastQuack;
        private float _arriveAt;
        private float _cheerUntil;
        private PetNestGesture _arriveGesture;
        private PetNestWish _wish;
        private string _cheerBoss;
        private int _quacks;
        private bool _calm = true;
        private bool _resting;
        private bool _wet;
        private bool _asleep;

        internal PetNestWish Wish { get { return _wish; } }

        #region 装上与拆下

        internal static PetNestLife Attach(CharacterMainControl self, PetNestPetRecord pet, PetNestCompanionAgent agent,
            PetNestBackpack backpack, bool inRaid)
        {
            if (self == null || pet == null || agent == null) return null;
            PetNestLife life = self.GetComponent<PetNestLife>();
            if (life == null) life = self.gameObject.AddComponent<PetNestLife>();
            life._self = self;
            life._agent = agent;
            life._backpack = backpack;
            life._petId = pet.id;
            life._personality = pet.personalityId;
            life._stage = PetNestBond.Stage(pet);
            life._inRaid = inRaid;
            life._quirk = PetNestQuirks.Of(pet.lineageKey);
            life._sleptNoted = !inRaid || PetNestMemories.Knows(pet, PetNestMemories.Sleep);
            life._savedYou = false;
            life._body = PetNestBody.For(self);
            life._emote = PetNestEmote.For(self);
            float now = Time.time;
            life._greetAt = now + 1.4f;
            life._nextMoment = now + 7f;
            life._nextWish = now + UnityEngine.Random.Range(45f, 100f);
            life._nextSense = now + 6f;
            life._nextSniff = now + UnityEngine.Random.Range(40f, 80f);
            // 第一次带它来这张图：记一笔（同一张图不重复开事务）
            if (inRaid) NotePlace(pet);
            // 在家不端着枪；局内由行动方式收放（PetNestCompanionAgent.SuspendAi）
            if (!inRaid && self.agentHolder != null) self.agentHolder.ChangeHoldItem(null);
            return life;
        }

        private void OnEnable()
        {
            if (!Living.Contains(this)) Living.Add(this);
            if (_listening) return;
            AIMainBrain.OnSoundSpawned += HandleSound;
            InteractableLootbox.OnStartLoot += HandleLoot;
            _listening = true;
        }

        private void OnDisable()
        {
            Living.Remove(this);
            if (Living.Count > 0) return;
            StopListening();
        }

        private static void StopListening()
        {
            if (!_listening) return;
            AIMainBrain.OnSoundSpawned -= HandleSound;
            InteractableLootbox.OnStartLoot -= HandleLoot;
            _listening = false;
            // 最后一只崽离场（切图）：这张图开过、闻过的箱子都忘掉
            PetNestSniff.ResetStaticCaches();
        }

        /// <summary>静态状态重置（Mod 卸载 / 宿主重建）。</summary>
        internal static void ResetStaticCaches()
        {
            StopListening();
            Living.Clear();
        }

        internal static PetNestLife For(CharacterMainControl self)
        {
            return self != null ? self.GetComponent<PetNestLife>() : null;
        }

        private static void NotePlace(PetNestPetRecord pet)
        {
            try
            {
                string sceneId = CodexSceneNames.Capture();
                if (string.IsNullOrEmpty(PetNestLookups.PlaceName(sceneId))
                    || PetNestMemories.Knows(pet, PetNestMemories.Place, sceneId)) return;
                PetNestBond.Grow(pet.id, 0, PetNestBond.MemoryPlace, sceneId);
            }
            catch (Exception)
            {
                // 地图名没就绪：这次不记
            }
        }

        #endregion

        #region 外面告诉它的事

        /// <summary>这一声是不是你按「嘎嘎叫」发出来的。</summary>
        internal static bool IsPlayerQuack(AISound sound, CharacterMainControl main)
        {
            return sound.radius == QuackRadius && sound.soundType == SoundTypes.unknowNoise
                && main != null && sound.fromCharacter == main && sound.fromObject == main.gameObject;
        }

        /// <summary>你开了一只箱子：它以后不会再去闻这只。</summary>
        private static void HandleLoot(InteractableLootbox box)
        {
            try { PetNestSniff.NoteOpened(box); }
            catch (Exception) { /* 不打断官方的开箱广播 */ }
        }

        private static void HandleSound(AISound sound)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            if (!IsPlayerQuack(sound, main)) return;
            for (int i = 0; i < Living.Count; i++)
            {
                try { Living[i].HearQuack(main); }
                catch (Exception) { /* 没听见就没听见，不打断官方的声音广播 */ }
            }
        }

        /// <summary>基地里跟着你的那只也凑个热闹（放音乐、睡醒、盖好房子，PetNestDenScenes 通知）。</summary>
        internal static void JoinIn(PetNestGesture gesture, PetNestMood mood)
        {
            for (int i = 0; i < Living.Count; i++)
            {
                PetNestLife life = Living[i];
                if (life._inRaid || life._body == null || life._resting) continue;
                life.StayUp();
                life._body.Play(gesture);
                life._body.Excite(1f);
                life.Express(mood, 2.4f, false);
            }
        }

        /// <summary>全场死亡回调（PetNestProgressionService 转过来，只在带崽时有）：你或崽打倒了敌人，等打完再庆祝。</summary>
        internal static void NotifyDead(Health victim, DamageInfo info)
        {
            CharacterMainControl killer = info.fromCharacter;
            if (Living.Count == 0 || victim == null || killer == null
                || (killer != CharacterMainControl.Main && !PetNestCompanionAgent.IsCompanionCharacter(killer))) return;
            CharacterMainControl character = victim.TryGetCharacter();
            if (character == null || !Team.IsEnemy(killer.Team, character.Team)) return;
            CharacterRandomPreset preset = character.characterPreset;
            PetNestLineageInfo boss = null;
            bool isBoss = preset != null && PetNestLineageCatalog.TryGet(preset.nameKey, out boss) && boss != null && !boss.IsBeast;
            // 你快撑不住了，是它把身边的这个放倒的
            CharacterMainControl main = CharacterMainControl.Main;
            Health mine = main != null ? main.Health : null;
            bool youWereDown = mine != null && !mine.IsDead && mine.CurrentHealth < mine.MaxHealth * 0.35f
                && (character.transform.position - main.transform.position).sqrMagnitude < 15f * 15f;
            for (int i = 0; i < Living.Count; i++)
            {
                PetNestLife life = Living[i];
                if (!life._inRaid) continue;
                if (isBoss) life._cheerBoss = boss.LineageKey;
                if (youWereDown && killer == life._self) life._savedYou = true;
                life._cheerUntil = Time.time + 20f;
            }
        }

        /// <summary>被打趴歇着 / 歇好了（PetNestCompanionAgent 通知）。</summary>
        internal static void NotifyRest(CharacterMainControl self, bool started)
        {
            PetNestLife life = For(self);
            if (life != null) life.Rest(started);
        }

        private void Rest(bool started)
        {
            _resting = started;
            EndWish();
            if (_body == null) return;
            if (started)
            {
                _body.Snap();
                _body.SetPosture(PetNestPosture.Lie);
                Express(PetNestMood.Sweat, 3f, true);
                PetNestBond.Grow(_petId, 1, PetNestBond.MemoryDowned);
                return;
            }
            _body.SetPosture(PetNestPosture.Stand);
            _body.Play(PetNestGesture.Shake);
            Express(PetNestMood.Note, 2f, false);
        }

        /// <summary>吃到东西了。</summary>
        internal void Fed()
        {
            EndWish();
            StayUp();
            _body.Play(PetNestGesture.Hop);
            _body.Excite(1f);
            Express(PetNestMood.Heart, 2.4f, false);
        }

        /// <summary>按了它身上那一项：它正想要什么就给它，返回 true；没想要什么返回 false（照常打开背包）。</summary>
        internal bool TryAnswer()
        {
            if (_wish == PetNestWish.None || _self == null) return false;
            PetNestWish wish = _wish;
            EndWish();
            if (wish == PetNestWish.Food)
            {
                string message;
                PetNestCareService.TryFeed(_petId, _self, out message);
                NotificationText.Push(message);
                return true;
            }
            Pat();
            PetNestBond.Grow(_petId, 2);
            return true;
        }

        /// <summary>翻它的背包时顺手碰到它：隔一会儿才有大反应，平时只摇摇尾巴。</summary>
        internal void Touch()
        {
            if (Time.time >= _nextTouch) Pat();
            else if (_body != null) _body.Excite(0.6f);
            _nextTouch = Time.time + 40f;
        }

        /// <summary>摸一下。</summary>
        private void Pat()
        {
            if (_body == null) return;
            RefreshStage();
            _body.Excite(1f);
            StayUp();
            if (_stage == PetNestBond.StageShy && _personality == PetNestTuning.PersonalityCautious) _body.Play(PetNestGesture.Flinch);
            else if (_personality == PetNestTuning.PersonalityLazy) _body.Play(PetNestGesture.Roll);
            else _body.Play(PetNestGesture.Nuzzle);
            Express(PetNestMood.Heart, 2.4f, false);
        }

        #endregion

        #region 过日子

        private void Update()
        {
            float now = Time.time;
            if (now < _nextTick) return;
            _nextTick = now + TickSeconds;
            try { Tick(now); }
            catch (Exception) { /* 少一个小动作不影响别的 */ }
        }

        private void Tick(float now)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || _self == null || _body == null || _emote == null || _agent == null) return;

            if (!_agent.Calm)
            {
                if (!_calm) return;
                _calm = false;
                _asleep = false;
                EndWish();
                _emote.Hide();
                _body.Snap();
                return;
            }
            if (!_calm)
            {
                _calm = true;
                _nextMoment = now + 4f;
            }
            if (_resting)
            {
                if (now >= _nextSnore)
                {
                    _nextSnore = now + 9f;
                    _emote.Show(PetNestMood.Sweat, 2f);
                }
                return;
            }

            Vector3 to = player.transform.position - transform.position;
            float distance = to.magnitude;
            bool playerStill = player.Velocity.sqrMagnitude < 0.04f;
            bool selfStill = _self.Velocity.sqrMagnitude < 0.04f;
            _playerStill = playerStill ? _playerStill + TickSeconds : 0f;
            PrepareMovement();
            _body.Watch(distance < 12f ? player.transform : null);

            if (_asleep && !playerStill) Wake(true);
            if (_close && !playerStill && _wish == PetNestWish.None) StayClose(false);
            if (ReactToMoments(player, distance, selfStill, now)) return;
            UpdatePosture(player, to, distance, selfStill, now);
            if (_wish != PetNestWish.None) { TickWish(player, distance, now); return; }
            if (_asleep || !selfStill || _body.Busy) return;

            if (distance < YieldDistance && _playerStill > 0.6f && now >= _nextYield && View.ActiveView == null)
            {
                // 你贴着它停下：往旁边让一步，别叠在一起
                _nextYield = now + 4f;
                ComeTo(player, 1.8f, 2.5f, PetNestGesture.None);
                return;
            }

            if (now >= _nextWish && playerStill && distance < 9f)
            {
                BeginWish(player, now);
                return;
            }
            if (now >= _nextMoment)
            {
                _nextMoment = now + UnityEngine.Random.Range(4.5f, 10f) * (_personality == PetNestTuning.PersonalityLazy ? 1.5f : 1f);
                IdleMoment(player, distance);
            }
        }

        /// <summary>有事发生时的反应，按要紧程度排。反应了返回 true。</summary>
        private bool ReactToMoments(CharacterMainControl player, float distance, bool selfStill, float now)
        {
            if (_arriveAt > 0f && now >= _arriveAt)
            {
                _arriveAt = 0f;
                _body.Play(_arriveGesture);
            }
            if (_replyAt > 0f && now >= _replyAt)
            {
                _replyAt = 0f;
                Reply(player, distance);
                return true;
            }
            if (_greetAt > 0f && now >= _greetAt)
            {
                _greetAt = 0f;
                Greet(player, now);
                return true;
            }
            if (_giftAt > 0f && now >= _giftAt)
            {
                _giftAt = 0f;
                if (PetNestBond.TryLeaveGift(_petId, transform.position + _self.modelRoot.forward * 0.6f + Vector3.up * 0.5f))
                {
                    _body.Play(PetNestGesture.Nod);
                    Express(PetNestMood.Star, 3f, false);
                }
                return true;
            }

            if (_savedYou)
            {
                // 打完了：跑过来蹭蹭你，看你还好不好
                _savedYou = false;
                PetNestBond.Grow(_petId, 2, PetNestBond.MemoryRescue);
                ComeTo(player, 1.2f, 4f, PetNestGesture.Nuzzle);
                Express(PetNestMood.Heart, 2.6f, false);
                RefreshStage();
                return true;
            }

            Health health = player.Health;
            if (_inRaid && now >= _nextWorry && health != null && !health.IsDead && health.CurrentHealth < health.MaxHealth * 0.35f)
            {
                _nextWorry = now + 18f;
                if (_asleep) Wake(false);
                EndWish();
                ComeTo(player, 1.5f, 6f, PetNestGesture.Stomp);
                Express(PetNestMood.Sweat, 3f, true);
                return true;
            }
            if (_cheerUntil > 0f && (selfStill || now >= _cheerUntil))
            {
                bool boss = _cheerBoss != null;
                bool late = now >= _cheerUntil;
                _cheerUntil = 0f;
                if (!late && (boss || UnityEngine.Random.value < 0.5f))
                {
                    _settleAt = now + 3f;
                    _body.Play(boss ? PetNestGesture.Spin : PetNestGesture.Hop);
                    _body.Excite(1f);
                    Express(boss ? PetNestMood.Star : PetNestMood.Note, 2.2f, false);
                    if (boss) PetNestBond.Grow(_petId, 4, PetNestBond.MemoryBoss, _cheerBoss);
                    RefreshStage();
                    _cheerBoss = null;
                    return true;
                }
                _cheerBoss = null;
            }
            if (_inRaid && now >= _nextSense)
            {
                _nextSense = now + 1.5f;
                if (now >= _nextWarn && SenseDanger(player)) return true;
            }

            // 官方只给主角算涉水：它跟在你脚边，你踩着水它也踩着水
            bool wet = player.FootInWater && distance < 5f;
            if (_wet && !wet && selfStill)
            {
                _wet = false;
                _body.Play(PetNestGesture.Shake);
                return true;
            }
            if (wet) _wet = true;

            if (now >= _nextPeek && distance < 8f && View.ActiveView is LootView && _playerStill > 1.5f && !_asleep)
            {
                _nextPeek = now + 45f;
                ComeTo(player, 1.5f, 4f, PetNestGesture.Sniff);
                Express(PetNestMood.Ask, 2.4f, false);
                return true;
            }
            if (now >= _nextBeg && distance < 7f && !_asleep && player.CurrentAction is CA_UseItem && player.CurrentAction.Running)
            {
                _nextBeg = now + 60f;
                _body.Play(PetNestGesture.Beg);
                Express(PetNestMood.Food, 2.4f, false);
                return true;
            }
            return false;
        }

        /// <summary>你停下来，它就坐到你旁边；停久了睡着。</summary>
        private void UpdatePosture(CharacterMainControl player, Vector3 to, float distance, bool selfStill, float now)
        {
            float sitAfter;
            float sleepAfter;
            switch (_personality)
            {
                case PetNestTuning.PersonalityLazy: sitAfter = 3.5f; sleepAfter = 18f; break;
                case PetNestTuning.PersonalityReckless: sitAfter = 14f; sleepAfter = 60f; break;
                case PetNestTuning.PersonalityCautious: sitAfter = 9f; sleepAfter = _inRaid ? 75f : 38f; break;
                default: sitAfter = 6f; sleepAfter = 32f; break;
            }
            bool night = TimeOfDayController.Instance != null && TimeOfDayController.Instance.AtNight;
            sleepAfter *= PetNestQuirks.SleepFactor(_quirk, night);
            if (_stage == PetNestBond.StageShy) sleepAfter *= 1.6f;

            bool settle = distance < 5f && selfStill && _agent.Relaxed && _wish == PetNestWish.None && _arriveAt <= 0f;
            if (settle && _playerStill > sleepAfter)
            {
                if (!_asleep)
                {
                    _asleep = true;
                    _nextSnore = now + 1.5f;
                    if (!_sleptNoted)
                    {
                        // 第一次在外面挨着你睡着
                        _sleptNoted = true;
                        PetNestBond.Grow(_petId, 1, PetNestBond.MemorySleep);
                    }
                }
                _body.SetPosture(PetNestPosture.Sleep);
                if (now >= _nextSnore)
                {
                    _nextSnore = now + 7f;
                    _emote.Show(PetNestMood.Sleep, 3f);
                }
                return;
            }
            if (_asleep) return;
            bool sit = settle && _playerStill > sitAfter && now >= _settleAt;
            if (sit && !_close && _stage >= PetNestBond.StageClose && distance > 2f)
            {
                // 亲近的会先挪到你身边再坐
                StayClose(true);
                _settleAt = now + 1.6f;
                return;
            }
            _body.SetPosture(sit ? PetNestPosture.Sit : PetNestPosture.Stand);
            // 站着等你的时候，身子跟着转向你（头能转到的角度就只转头）
            if (selfStill && distance > 0.8f && distance < 10f && _arriveAt <= 0f)
            {
                Vector3 flat = new Vector3(to.x, 0f, to.z).normalized;
                if (Vector3.Dot(_self.modelRoot.forward, flat) < 0.45f) _self.SetAimPoint(player.transform.position + Vector3.up * 0.5f);
            }
        }

        private void IdleMoment(CharacterMainControl player, float distance)
        {
            if (_inRaid && OutdoorMoment(player)) return;
            if (_inRaid && Time.time >= _nextSniff && _body.Posture != PetNestPosture.Sit && TrySniff(player)) return;
            int roll = UnityEngine.Random.Range(0, 100);
            // 粘人的：忠诚的，或者离不开你的，动不动就凑上来亲你
            bool clingy = _stage == PetNestBond.StageInseparable
                || (_personality == PetNestTuning.PersonalityLoyal && _stage >= PetNestBond.StageFamiliar);
            if (clingy && _playerStill > 0.7f && UnityEngine.Random.value < (_inRaid ? 0.12f : 0.4f))
            {
                _body.SetPosture(PetNestPosture.Stand);
                _settleAt = Time.time + 4f;
                ComeTo(player, 1.1f, 3f, PetNestGesture.Kiss);
                Express(PetNestMood.Heart, 3f, false);
                return;
            }
            if (_body.Posture == PetNestPosture.Sit)
            {
                if (roll < 34) _body.Play(PetNestGesture.Look);
                else if (roll < 60) _body.Play(PetNestGesture.Tilt);
                else if (roll < 78) _body.Play(PetNestGesture.Stretch);
                else { _body.Play(PetNestGesture.Nod); Express(PetNestMood.Note, 2.2f, false); }
                return;
            }
            if (roll < 18) { _body.Play(PetNestGesture.Look); return; }
            if (roll < 32) { _body.Play(PetNestGesture.Tilt); if (roll < 25) Express(PetNestMood.Ask, 2f, false); return; }
            if (roll < 42) { _body.Play(PetNestGesture.Stretch); return; }
            if (roll < 50) { _body.Play(PetNestGesture.Shake); return; }
            // 去闻闻基地那条狗
            CharacterMainControl dog = LevelManager.Instance != null ? LevelManager.Instance.PetCharacter : null;
            if (roll < 58 && dog != null && dog != _self && (dog.transform.position - transform.position).sqrMagnitude < 64f)
            {
                Visit(dog.transform.position + (transform.position - dog.transform.position).normalized, 4.2f, PetNestGesture.Sniff, 1.4f);
                Express(PetNestMood.Ask, 2.4f, false);
                return;
            }
            if (roll < 72)
            {
                // 跑去旁边闻一闻，再回来
                Vector2 away = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(2.2f, 4.2f);
                Visit(player.transform.position + new Vector3(away.x, 0f, away.y), 4.2f, PetNestGesture.Sniff, 1.7f);
                return;
            }
            switch (_personality)
            {
                case PetNestTuning.PersonalityReckless:
                    // 对着空气挥两下
                    if (_self.characterModel != null) _self.characterModel.ForcePlayAttackAnimation();
                    _body.Play(PetNestGesture.Stomp);
                    break;
                case PetNestTuning.PersonalityCautious:
                    ComeTo(player, 1.6f, 5f, PetNestGesture.Look);
                    break;
                case PetNestTuning.PersonalityLazy:
                    _body.Play(PetNestGesture.Roll);
                    break;
                default:
                    if (_stage >= PetNestBond.StageClose) ComeTo(player, 1.4f, 4f, PetNestGesture.Nuzzle);
                    else _body.Play(PetNestGesture.Spin);
                    break;
            }
        }

        /// <summary>天气或地方让它想做点什么（PetNestQuirks）。只是偶尔，不是每次闲着都做。</summary>
        private bool OutdoorMoment(CharacterMainControl player)
        {
            if (UnityEngine.Random.value >= 0.3f) return false;
            bool night = TimeOfDayController.Instance != null && TimeOfDayController.Instance.AtNight;
            PetNestGesture gesture;
            PetNestMood mood;
            bool huddle;
            if (!PetNestQuirks.OutdoorMoment(_quirk, night, out gesture, out mood, out huddle)) return false;
            if (huddle)
            {
                // 冷：挨到你身边发抖
                ComeTo(player, 1.1f, 4f, gesture);
                Express(mood, 2.4f, false);
                return true;
            }
            _body.Play(gesture);
            _body.Excite(0.7f);
            Express(mood, 2.2f, false);
            return true;
        }

        /// <summary>闻到附近还没开过的箱子：跑过去闻一闻，回头看看你，再跟上。</summary>
        private bool TrySniff(CharacterMainControl player)
        {
            _nextSniff = Time.time + UnityEngine.Random.Range(30f, 60f);
            // 认生的不离开你身边
            if (_stage == PetNestBond.StageShy) return false;
            Vector3 box;
            if (!PetNestSniff.TryFind(transform.position, player.transform.position, out box)) return false;
            Vector3 from = transform.position - box;
            from.y = 0f;
            Vector3 beside = box + (from.sqrMagnitude > 0.01f ? from.normalized : Vector3.forward) * 1.1f;
            float far = Vector3.Distance(transform.position, beside);
            Visit(beside, 3.5f + far / 4f, PetNestGesture.Sniff, Mathf.Clamp(far / 4.5f, 0.3f, 4f));
            Express(PetNestMood.Ask, 2.4f, false);
            return true;
        }

        #endregion

        #region 跟你打招呼、应声

        private void Greet(CharacterMainControl player, float now)
        {
            RefreshStage();
            switch (_stage)
            {
                case PetNestBond.StageShy:
                    _body.Play(PetNestGesture.Tilt);
                    Express(PetNestMood.Ask, 2f, false);
                    break;
                case PetNestBond.StageFamiliar:
                    _body.Play(PetNestGesture.Nod);
                    Express(PetNestMood.Note, 2f, false);
                    break;
                case PetNestBond.StageClose:
                    ComeTo(player, 1.6f, 4f, PetNestGesture.Hop);
                    Express(PetNestMood.Note, 2.4f, false);
                    break;
                default:
                    ComeTo(player, 1.5f, 4f, PetNestGesture.Spin);
                    Express(PetNestMood.Heart, 2.4f, false);
                    break;
            }
            _body.Excite(_stage * 0.34f);
            if (!_inRaid) _giftAt = now + 5f;
        }

        private void HearQuack(CharacterMainControl main)
        {
            if (_resting || _self == null || (main.transform.position - transform.position).sqrMagnitude > 1600f) return;
            float now = Time.time;
            _quacks = now - _lastQuack < 4.5f ? _quacks + 1 : 1;
            _lastQuack = now;
            // 正在打也听得见：丢下手上的先回来
            _agent.Recall();
            if (_replyAt <= 0f) _replyAt = now + UnityEngine.Random.Range(0.3f, 0.7f);
        }

        /// <summary>你嘎一声它应一声；离得远就跑回来；连着嘎，它会越来越来劲。</summary>
        private void Reply(CharacterMainControl player, float distance)
        {
            StayUp();
            EndWish();
            if (distance > 4.5f)
            {
                ComeTo(player, 1.6f, 5f, PetNestGesture.Nod);
                Express(PetNestMood.Alert, 1.6f, false);
                return;
            }
            if (_quacks >= 3)
            {
                _quacks = 0;
                _body.Play(PetNestGesture.Spin);
                _body.Excite(1f);
                Express(PetNestMood.Heart, 2.4f, false);
                return;
            }
            _body.Play(_quacks == 2 ? PetNestGesture.Hop : PetNestGesture.Tilt);
            _body.Excite(0.4f);
            Express(PetNestMood.Note, 1.8f, false);
        }

        /// <summary>你理它了：醒过来，过一阵才会再困。</summary>
        private void StayUp()
        {
            if (_asleep) Wake(false);
            _playerStill = Mathf.Min(_playerStill, 7f);
            _settleAt = Time.time + 3f;
        }

        private void Wake(bool startled)
        {
            _asleep = false;
            _body.SetPosture(PetNestPosture.Stand);
            _emote.Hide();
            if (!startled) return;
            // 你一动它就醒：胆小的吓一跳，别的抖抖身子跟上
            bool shy = _personality == PetNestTuning.PersonalityCautious;
            _body.Play(shy ? PetNestGesture.Flinch : PetNestGesture.Shake);
            if (shy) Express(PetNestMood.Alert, 1.4f, true);
        }

        /// <summary>听见附近有敌人：转过去盯着那边，叫一声提醒你。不越过你去打。</summary>
        private bool SenseDanger(CharacterMainControl player)
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, SenseRadius, Around, GameplayDataSettings.Layers.damageReceiverLayerMask);
            Transform closest = null;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                DamageReceiver receiver = Around[i] != null ? Around[i].GetComponent<DamageReceiver>() : null;
                Around[i] = null;
                if (receiver == null || receiver.health == null || receiver.health.IsDead) continue;
                CharacterMainControl enemy = receiver.health.TryGetCharacter();
                if (enemy == null || enemy == player || enemy == _self || !Team.IsEnemy(_self.Team, enemy.Team)) continue;
                float sqr = (enemy.transform.position - transform.position).sqrMagnitude;
                if (sqr >= best) continue;
                best = sqr;
                closest = enemy.transform;
            }
            if (closest == null) return false;
            _nextWarn = Time.time + 28f;
            if (_asleep) Wake(false);
            EndWish();
            _body.SetPosture(PetNestPosture.Stand);
            _body.Watch(closest);
            _self.SetAimPoint(closest.position + Vector3.up * 0.5f);
            _body.Play(_personality == PetNestTuning.PersonalityCautious ? PetNestGesture.Flinch : PetNestGesture.Stomp);
            Express(PetNestMood.Alert, 2.6f, true);
            _nextTick = Time.time + 1.6f;
            return true;
        }

        #endregion

        #region 跟你要东西

        private void BeginWish(CharacterMainControl player, float now)
        {
            PetNestPetRecord pet = PetNestService.TryGetPet(_petId);
            if (pet == null) return;
            _stage = PetNestBond.Stage(pet);
            bool hungry = PetNestCareService.FeedCooldownMinutesLeft(pet) == 0 && PetNestCareService.NextFoodName() != null;
            _wish = hungry && UnityEngine.Random.value < 0.55f ? PetNestWish.Food : PetNestWish.Pat;
            _wishUntil = now + WishSeconds;
            _nextWishCall = now + 1.4f;
            if (_backpack != null) _backpack.ShowWish(_wish);
            StayClose(true);
        }

        private void TickWish(CharacterMainControl player, float distance, float now)
        {
            if (now >= _wishUntil || distance > 14f)
            {
                EndWish();
                // 没等到：闹一下脾气，或者蔫一下
                _body.Play(_personality == PetNestTuning.PersonalityReckless ? PetNestGesture.Stomp : PetNestGesture.Nod);
                Express(_personality == PetNestTuning.PersonalityReckless ? PetNestMood.Angry : PetNestMood.Sweat, 2f, false);
                return;
            }
            if (now < _nextWishCall || _body.Busy) return;
            _nextWishCall = now + 4.6f;
            _body.Play(PetNestGesture.Beg);
            Express(_wish == PetNestWish.Food ? PetNestMood.Food : PetNestMood.Heart, 3.6f, false);
        }

        private void EndWish()
        {
            if (_wish == PetNestWish.None) return;
            _wish = PetNestWish.None;
            _nextWish = Time.time + UnityEngine.Random.Range(150f, 320f) * (_stage >= PetNestBond.StageClose ? 0.7f : 1f);
            if (_backpack != null) _backpack.ShowWish(PetNestWish.None);
            StayClose(false);
        }

        #endregion

        #region 小工具

        private void RefreshStage()
        {
            _stage = PetNestBond.Stage(PetNestService.TryGetPet(_petId));
        }

        private void Express(PetNestMood mood, float seconds, bool surprised)
        {
            _emote.Show(mood, seconds);
            if (Time.time < _nextVoice) return;
            _nextVoice = Time.time + 1.1f;
            PetNestVoice.Speak(_self, PetNestService.TryGetPet(_petId), surprised);
        }

        private void PrepareMovement()
        {
            if (_movement != null) return;
            _movement = _self.GetComponent<DuckNpcMovement>();
            if (_movement == null) return;
            float gap = _personality == PetNestTuning.PersonalityLoyal ? 1.7f
                : _personality == PetNestTuning.PersonalityLazy ? 3f : 2.3f;
            _usualGap = gap + (_stage == PetNestBond.StageShy ? 0.8f : 0f);
            _movement.RunBeyond = 5f;
            StayClose(_close);
        }

        /// <summary>贴到你身边 / 回到平时的距离。</summary>
        private void StayClose(bool close)
        {
            _close = close;
            if (_movement != null) _movement.FollowStop = close ? 1.6f : _usualGap;
        }

        private void ComeTo(CharacterMainControl player, float gap, float seconds, PetNestGesture gesture)
        {
            Vector3 from = transform.position - player.transform.position;
            from.y = 0f;
            float distance = from.magnitude;
            Vector3 side = distance > 0.2f ? from / distance : player.transform.right;
            Visit(player.transform.position + side * gap, seconds, gesture, Mathf.Clamp((distance - gap) / 4.5f, 0f, 3f) + 0.25f);
        }

        /// <summary>过去一趟，到了再做动作。现在走不了（官方 AI 管着腿）就原地做。</summary>
        private void Visit(Vector3 point, float seconds, PetNestGesture gesture, float arriveAfter)
        {
            bool canWalk = _movement != null && _movement.enabled;
            if (canWalk) _movement.VisitThenFollow(point, seconds);
            if (gesture == PetNestGesture.None) return;
            _arriveGesture = gesture;
            _arriveAt = Time.time + (canWalk ? arriveAfter : 0.1f);
        }

        #endregion
    }
}
