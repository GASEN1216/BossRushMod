// ============================================================================
// PetNestDenScenes.cs - 家里的热闹：看你在基地里干什么，安排崽们凑过来
// ============================================================================
// owner 2026-12-03：「根据玩家会在基地做的行为做出更多多元化的举动，比如欢迎撤离回来，
// 然后随机两只会打架什么的，粘人的就一直跟着玩家亲亲」。
//   - 回家：撤离回来一只接一只跑来迎你；倒在外面才回来的，围过来挨着你坐一会儿；
//   - 一下子的事：放音乐、开枪、挥刀、翻滚、睡醒、盖好房子、买东西、吃东西、受了伤、连嘎三声；
//   - 你正忙的事：打游戏机、做东西、翻箱子、种菜、站着歇会儿，有的会过来陪着；
//   - 打架：随机两只，闹着玩，有输有赢；你走到跟前或摸一下就散了。
// 同一件事隔一阵才会再有反应，不会每次都一窝蜂。只做表现，不改数值，不打真的。
// 全局事件由 PetNestDen 的 OnEnable / OnDisable 成对管理；事件里只记一笔，到下一次 Tick 才处理。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.Buildings;
using Duckov.Crops.UI;
using Duckov.Economy;
using Duckov.MiniGames;
using Duckov.UI;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>你正忙的事，崽会过来陪着。</summary>
    internal enum PetNestCompany
    {
        None,
        Gaming,
        Working,
        Storing,
        Garden,
        Resting,
    }

    internal sealed class PetNestDenScenes
    {
        private enum Moment
        {
            Music,
            Shot,
            Swing,
            Dash,
            Slept,
            Built,
            Bought,
            Eating,
            Hurt,
            Called,
            Count,
        }

        private const float HomecomingSeconds = 60f;
        private const float HomecomingRange = 45f;
        private const float SceneRange = 26f;

        /// <summary>上次离开家的时刻（Time.unscaledTime，和官方 RaidInfo 同一个钟）；0 = 这次开游戏还没离开过。</summary>
        private static float _leftAt;
        /// <summary>刚到家：迎到什么时候为止；是不是倒在外面才回来的。巢被关掉又打开不算重新到家。</summary>
        private static float _homeUntil;
        private static bool _downed;

        private readonly PetNestDen _den;
        private readonly float[] _again = new float[(int)Moment.Count];
        private int _pending;
        private TimeSpan _clock;
        private float _clockAt;
        private PetNestCompany _company;
        private PetNestCompany _seen;
        private float _seenFor;
        private float _nextFight;
        private int _quacks;
        private float _lastQuack;

        internal PetNestDenScenes(PetNestDen den)
        {
            _den = den;
        }

        /// <summary>陪你打游戏时看着屏幕；没有就是 null。</summary>
        internal Transform Focus { get; private set; }

        #region 装上与拆下

        internal void Open()
        {
            InteractableBase.OnInteractStartStaticEvent += HandleInteract;
            ItemAgent_Gun.OnMainCharacterShootEvent += HandleShot;
            BuildingManager.OnBuildingBuilt += HandleBuilt;
            StockShop.OnItemPurchased += HandleBought;
            if (_leftAt <= 0f || Time.unscaledTime - _leftAt > 20f)
            {
                _homeUntil = Time.time + HomecomingSeconds;
                _downed = DownedOutside();
            }
            _nextFight = Time.time + UnityEngine.Random.Range(30f, 60f);
        }

        internal void Close()
        {
            InteractableBase.OnInteractStartStaticEvent -= HandleInteract;
            ItemAgent_Gun.OnMainCharacterShootEvent -= HandleShot;
            BuildingManager.OnBuildingBuilt -= HandleBuilt;
            StockShop.OnItemPurchased -= HandleBought;
            _leftAt = Time.unscaledTime;
        }

        internal static void ResetStaticCaches()
        {
            _leftAt = 0f;
            _homeUntil = 0f;
            _downed = false;
        }

        /// <summary>这趟是不是倒在外面才回来的。</summary>
        private static bool DownedOutside()
        {
            if (_leftAt <= 0f) return false;
            RaidUtilities.RaidInfo raid = RaidUtilities.CurrentRaid;
            return raid.valid && raid.dead && raid.raidEndTime >= _leftAt;
        }

        private void Note(Moment moment)
        {
            _pending |= 1 << (int)moment;
        }

        private void HandleInteract(InteractableBase target)
        {
            // 官方音乐机的「上一首 / 下一首」都挂在选曲器上
            if (target != null && target.GetComponentInParent<BaseBGMSelector>() != null) Note(Moment.Music);
        }

        private void HandleShot(ItemAgent_Gun gun)
        {
            Note(Moment.Shot);
        }

        private void HandleBuilt(int guid)
        {
            Note(Moment.Built);
        }

        private void HandleBought(StockShop shop, Item item)
        {
            Note(Moment.Bought);
        }

        /// <summary>家里一只都没有：这会儿发生的事不攒着等它们出来再演。</summary>
        internal void Forget()
        {
            _pending = 0;
            _clockAt = 0f;
        }

        internal void HearQuack(float now)
        {
            _quacks = now - _lastQuack < 4.5f ? _quacks + 1 : 1;
            _lastQuack = now;
            if (_quacks < 3) return;
            _quacks = 0;
            Note(Moment.Called);
        }

        #endregion

        #region 看你在干什么

        internal void Tick(CharacterMainControl player, float now)
        {
            Sense(player, now);
            for (int i = 0; i < (int)Moment.Count; i++)
            {
                if ((_pending & (1 << i)) == 0) continue;
                if (now >= _again[i])
                {
                    _again[i] = now + RestSeconds((Moment)i);
                    Happen((Moment)i, player, now);
                }
            }
            _pending = 0;
            WatchCompany(player, now);
            if (now >= _nextFight) TryFight(player, now);
        }

        private void Sense(CharacterMainControl player, float now)
        {
            CharacterActionBase action = player.CurrentAction;
            if (action != null && action.Running)
            {
                if (action is CA_Attack) Note(Moment.Swing);
                else if (action is CA_UseItem) Note(Moment.Eating);
            }
            if (player.Dashing) Note(Moment.Dash);
            Health health = player.Health;
            if (health != null && !health.IsDead && health.CurrentHealth < health.MaxHealth * 0.35f) Note(Moment.Hurt);
            // 游戏里的钟一下子跳过去很多：你睡了一觉
            TimeSpan clock = GameClock.Now;
            if (_clockAt > 0f && (clock - _clock).TotalMinutes > 20d) Note(Moment.Slept);
            _clock = clock;
            _clockAt = now;
        }

        private static float RestSeconds(Moment moment)
        {
            switch (moment)
            {
                case Moment.Music: return 3f;
                case Moment.Shot: return 16f;
                case Moment.Swing: return 12f;
                case Moment.Dash: return 9f;
                case Moment.Built: return 8f;
                case Moment.Called: return 4f;
                case Moment.Slept: return 20f;
                case Moment.Bought: return 45f;
                default: return 60f;
            }
        }

        #endregion

        #region 一下子的事

        private void Happen(Moment moment, CharacterMainControl player, float now)
        {
            int came = 0;
            List<PetNestDenCub> cubs = _den.Cubs;
            for (int i = 0; i < cubs.Count; i++)
            {
                PetNestDenCub cub = cubs[i];
                if (!cub.Free) continue;
                float distance = (player.transform.position - cub.Position).magnitude;
                float late = 0.25f + i * 0.35f + UnityEngine.Random.value * 0.4f;
                switch (moment)
                {
                    case Moment.Music:
                        if (distance < SceneRange) cub.Dance(now, UnityEngine.Random.Range(11f, 17f));
                        break;
                    case Moment.Shot:
                        if (distance < SceneRange) cub.HearShot(player);
                        break;
                    case Moment.Swing:
                        if (distance < 8f && !cub.Asleep) cub.SeeSwing(player);
                        break;
                    case Moment.Dash:
                        // 你翻滚，它也学着滚一个
                        if (distance < 7f && !cub.Asleep && came < 2 && UnityEngine.Random.value < 0.7f)
                        {
                            came++;
                            cub.Act(PetNestGesture.Roll, PetNestMood.Note, 3f);
                        }
                        break;
                    case Moment.Slept:
                        // 你睡醒了：都伸个懒腰，亲近的过来道早安
                        cub.Act(PetNestGesture.Stretch, PetNestMood.Note, 3f);
                        if (cub.Stage >= PetNestBond.StageClose && distance < SceneRange)
                            cub.Come(1.7f, PetNestGesture.Hop, PetNestMood.Heart, PetNestPosture.Stand, 5f, 2.4f + late);
                        break;
                    case Moment.Built:
                        // 家里多了东西：去看看
                        if (distance < SceneRange)
                            cub.Come(2f + i * 0.3f, PetNestGesture.Look, PetNestMood.Star, PetNestPosture.Stand, 5f, late);
                        break;
                    case Moment.Bought:
                        if (came == 0 && distance < 16f && !cub.Asleep)
                        {
                            came++;
                            cub.Come(1.5f, PetNestGesture.Sniff, PetNestMood.Ask, PetNestPosture.Stand, 5f, 1f);
                        }
                        break;
                    case Moment.Eating:
                        if (came < 2 && distance < 9f && !cub.Asleep)
                        {
                            came++;
                            cub.Come(1.5f, PetNestGesture.Beg, PetNestMood.Food, PetNestPosture.Stand, 5f, late);
                        }
                        break;
                    case Moment.Hurt:
                        if (came < 2 && distance < SceneRange && cub.Stage >= PetNestBond.StageFamiliar)
                        {
                            came++;
                            cub.Come(1.4f, PetNestGesture.Nuzzle, PetNestMood.Sweat, PetNestPosture.Sit, 12f, late);
                        }
                        break;
                    case Moment.Called:
                        // 连嘎三声：全家集合
                        cub.Come(1.6f + i * 0.2f, PetNestGesture.Hop, PetNestMood.Note, PetNestPosture.Stand, 6f, late);
                        break;
                }
            }
            if (moment == Moment.Music) PetNestLife.JoinIn(PetNestGesture.Dance, PetNestMood.Note);
            else if (moment == Moment.Slept) PetNestLife.JoinIn(PetNestGesture.Stretch, PetNestMood.Note);
            else if (moment == Moment.Built) PetNestLife.JoinIn(PetNestGesture.Look, PetNestMood.Star);
        }

        /// <summary>刚出来的崽：你刚到家就跑来迎你，返回 true。</summary>
        internal bool Welcome(PetNestDenCub cub, CharacterMainControl player, int order)
        {
            if (Time.time > _homeUntil || (player.transform.position - cub.Position).magnitude > HomecomingRange) return false;
            if (_downed)
            {
                // 倒在外面才回来的：不闹，挨着你坐一会儿
                cub.Come(1.5f + order * 0.2f, PetNestGesture.Nuzzle, PetNestMood.Sweat, PetNestPosture.Sit, UnityEngine.Random.Range(14f, 22f), 0.3f);
                return true;
            }
            switch (cub.Stage)
            {
                case PetNestBond.StageShy:
                    cub.Come(4.2f, PetNestGesture.Tilt, PetNestMood.Ask, PetNestPosture.Stand, 5f, 0.6f);
                    break;
                case PetNestBond.StageFamiliar:
                    cub.Come(2.3f, PetNestGesture.Hop, PetNestMood.Note, PetNestPosture.Stand, 6f, 0.3f);
                    break;
                case PetNestBond.StageClose:
                    cub.Come(1.7f + order * 0.15f, PetNestGesture.Spin, PetNestMood.Heart, PetNestPosture.Stand, 7f, 0.2f);
                    break;
                default:
                    cub.Come(1.15f + order * 0.15f, PetNestGesture.Kiss, PetNestMood.Heart, PetNestPosture.Stand, 7f, 0.1f);
                    break;
            }
            return true;
        }

        #endregion

        #region 你正忙的事

        private void WatchCompany(CharacterMainControl player, float now)
        {
            PetNestCompany kind = Resolve(player);
            if (kind != _seen)
            {
                _seen = kind;
                _seenFor = now;
            }
            // 一晃而过的不算，忙上一会儿才过来
            PetNestCompany settled = now - _seenFor > 1.5f ? _seen : _company;
            if (settled == _company) return;
            _company = settled;
            if (_company == PetNestCompany.None) return;
            int wanted = _company == PetNestCompany.Gaming ? 3 : _company == PetNestCompany.Garden || _company == PetNestCompany.Resting ? 2 : 1;
            float reach = _company == PetNestCompany.Gaming ? SceneRange : _company == PetNestCompany.Resting ? 9f : 14f;
            List<PetNestDenCub> cubs = _den.Cubs;
            for (int i = 0; i < cubs.Count && wanted > 0; i++)
            {
                PetNestDenCub cub = cubs[i];
                if (!cub.Free || cub.Asleep || cub.Clinging || cub.Stage == PetNestBond.StageShy
                    || (player.transform.position - cub.Position).magnitude > reach) continue;
                wanted--;
                bool sit = _company == PetNestCompany.Gaming || _company == PetNestCompany.Resting;
                cub.Company = _company;
                cub.Come(1.7f + wanted * 0.25f, sit ? PetNestGesture.None : PetNestGesture.Sniff, PetNestMood.Ask,
                    sit ? PetNestPosture.Sit : PetNestPosture.Stand, UnityEngine.Random.Range(3f, 6f), 0.3f + wanted * 0.5f);
            }
        }

        private PetNestCompany Resolve(CharacterMainControl player)
        {
            CA_Interact interact = player.interactAction;
            GamingConsole console = interact != null && interact.Running ? interact.InteractingTarget as GamingConsole : null;
            Focus = console != null ? console.transform : null;
            if (console != null) return PetNestCompany.Gaming;
            View view = View.ActiveView;
            if (view == null) return _den.PlayerStill > 9f ? PetNestCompany.Resting : PetNestCompany.None;
            if (view is LootView) return PetNestCompany.Storing;
            if (view is GardenView) return PetNestCompany.Garden;
            return view is CraftView || view is ItemRepairView || view is ItemDecomposeView || view is ItemCustomizeView
                ? PetNestCompany.Working : PetNestCompany.None;
        }

        /// <summary>还在陪你：做点应景的小动作，返回 true；你忙完了返回 false。</summary>
        internal bool KeepCompany(PetNestDenCub cub)
        {
            if (_company == PetNestCompany.None || (cub.Company != _company && !cub.Clinging)) return false;
            int roll = UnityEngine.Random.Range(0, 100);
            switch (_company)
            {
                case PetNestCompany.Gaming:
                    if (roll < 26) cub.Gesture(PetNestGesture.Hop, PetNestMood.Star);
                    else if (roll < 42) cub.Gesture(PetNestGesture.Stomp, PetNestMood.Angry);
                    else if (roll < 70) cub.Gesture(PetNestGesture.Tilt);
                    break;
                case PetNestCompany.Garden:
                    if (roll < 34) cub.Gesture(PetNestGesture.Sniff);
                    else if (roll < 60) cub.Gesture(PetNestGesture.Roll, PetNestMood.Note);
                    else if (roll < 80) cub.Gesture(PetNestGesture.Look);
                    break;
                case PetNestCompany.Resting:
                    if (roll < 30) cub.Gesture(PetNestGesture.Nuzzle);
                    else if (roll < 60) cub.Gesture(PetNestGesture.Look);
                    break;
                default:
                    if (roll < 40) cub.Gesture(PetNestGesture.Sniff);
                    else if (roll < 70) cub.Gesture(PetNestGesture.Tilt, PetNestMood.Ask);
                    break;
            }
            return true;
        }

        #endregion

        #region 打架（闹着玩）

        private void TryFight(CharacterMainControl player, float now)
        {
            _nextFight = now + 8f;
            if (View.ActiveView != null) return;
            List<PetNestDenCub> cubs = _den.Cubs;
            int start = cubs.Count > 0 ? UnityEngine.Random.Range(0, cubs.Count) : 0;
            PetNestDenCub first = null;
            for (int i = 0; i < cubs.Count; i++)
            {
                PetNestDenCub cub = cubs[(start + i) % cubs.Count];
                if (!cub.Free || cub.Walking || (cub.Company != PetNestCompany.None && cub.Company != PetNestCompany.Resting)
                    || (player.transform.position - cub.Position).sqrMagnitude > 400f) continue;
                // 挑事的得醒着；另一只睡着就是被它闹醒的
                if (first == null)
                {
                    if (!cub.Asleep) first = cub;
                    continue;
                }
                Vector3 gap = first.Position - cub.Position;
                gap.y = 0f;
                Vector3 spot;
                if (gap.magnitude > 9f || !_den.TryGround(cub.Position + gap.normalized * 1.15f, cub.Position, first, out spot)) continue;
                _nextFight = now + UnityEngine.Random.Range(70f, 130f);
                _den.StartCoroutine(Fight(first, cub, spot));
                return;
            }
        }

        private IEnumerator Fight(PetNestDenCub first, PetNestDenCub second, Vector3 spot)
        {
            WaitForSeconds beat = new WaitForSeconds(0.25f);
            first.EnterScene(22f);
            second.EnterScene(22f);
            first.Walk(spot, true, PetNestGesture.None, PetNestPosture.Stand, 0f);
            for (int i = 0; i < 18 && first.Walking; i++) yield return beat;
            Vector3 middle = (first.Position + second.Position) * 0.5f;
            // 离得远的，你走到跟前就装没事；本来就在你身边争你的，照打
            CharacterMainControl player = CharacterMainControl.Main;
            float shy = player != null && (player.transform.position - middle).sqrMagnitude > 9f ? 2.2f : 0f;
            if (!Fighting(first, second, middle, shy)) yield break;

            // 先瞪一会儿，跺脚叫板
            first.FaceTo(second.Position);
            second.FaceTo(first.Position);
            first.Gesture(PetNestGesture.Stomp, PetNestMood.Angry);
            Cheer(first, second, middle);
            yield return new WaitForSeconds(0.7f);
            second.Gesture(PetNestGesture.Stomp, PetNestMood.Angry);
            yield return new WaitForSeconds(1.2f);

            // 你一下我一下
            PetNestDenCub hitter = first;
            PetNestDenCub other = second;
            for (int i = UnityEngine.Random.Range(2, 5); i > 0; i--)
            {
                if (!Fighting(first, second, middle, shy)) yield break;
                hitter.Gesture(PetNestGesture.Bump);
                yield return new WaitForSeconds(0.34f);
                other.Gesture(PetNestGesture.Flinch);
                other.Squeal();
                Puff(middle, 7, 0.15f);
                yield return new WaitForSeconds(0.42f);
                PetNestDenCub next = other;
                other = hitter;
                hitter = next;
            }

            // 扭成一团，灰都扬起来了
            for (int i = 0; i < 4; i++)
            {
                if (!Fighting(first, second, middle, shy)) yield break;
                first.Gesture(PetNestGesture.Bump);
                second.Gesture(PetNestGesture.Bump);
                for (int puff = 0; puff < 3; puff++)
                {
                    Puff(middle, 6, 0.45f);
                    yield return new WaitForSeconds(0.16f);
                }
            }
            if (!Fighting(first, second, middle, shy)) yield break;
            bool firstWon = UnityEngine.Random.value < 0.5f;
            hitter = firstWon ? first : second;
            other = firstWon ? second : first;
            other.Gesture(PetNestGesture.Tumble);
            Puff(middle, 12, 0.2f);
            yield return new WaitForSeconds(0.9f);
            if (!Fighting(first, second, middle, shy)) yield break;
            hitter.Gesture(PetNestGesture.Hop, PetNestMood.Star);
            yield return new WaitForSeconds(2.1f);
            if (!Fighting(first, second, middle, shy)) yield break;
            if (UnityEngine.Random.value < 0.6f)
            {
                // 打完就好
                hitter.Gesture(PetNestGesture.Nuzzle, PetNestMood.Heart);
                other.Gesture(PetNestGesture.Nuzzle, PetNestMood.Heart);
                yield return new WaitForSeconds(1.8f);
                first.LeaveScene(3f);
                second.LeaveScene(4f);
                yield break;
            }
            // 输的那只不服气，跑一边坐着
            other.Gesture(PetNestGesture.Stomp, PetNestMood.Angry);
            yield return new WaitForSeconds(1.3f);
            first.LeaveScene(3f);
            second.LeaveScene(3f);
            if (other.Alive) other.Sulk();
        }

        /// <summary>还打不打：你走到跟前，或者摸了其中一只，就散了。</summary>
        private static bool Fighting(PetNestDenCub first, PetNestDenCub second, Vector3 middle, float shy)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            bool caught = player != null && (player.transform.position - middle).sqrMagnitude < shy;
            if (!caught && first.InScene && second.InScene) return true;
            // 被你撞见了：装没事
            if (caught && first.InScene) first.Caught(player);
            if (caught && second.InScene) second.Caught(player);
            first.LeaveScene(3f);
            second.LeaveScene(3f);
            return false;
        }

        private void Cheer(PetNestDenCub first, PetNestDenCub second, Vector3 middle)
        {
            List<PetNestDenCub> cubs = _den.Cubs;
            for (int i = 0; i < cubs.Count; i++)
            {
                PetNestDenCub cub = cubs[i];
                if (cub == first || cub == second || !cub.Free || cub.Asleep || cub.Walking || cub.Clinging
                    || (cub.Position - middle).sqrMagnitude > 64f) continue;
                cub.FaceTo(middle);
                cub.Act(UnityEngine.Random.value < 0.5f ? PetNestGesture.Hop : PetNestGesture.Tilt, PetNestMood.Note, 7f);
            }
        }

        /// <summary>撞在一起扬起的一点灰。</summary>
        private static void Puff(Vector3 middle, int count, float height)
        {
            BossRushFxBurst dust = BossRushFxKit.Dust(new Color(0.84f, 0.79f, 0.7f, 0.75f), count);
            dust.SpeedMin = 0.6f;
            dust.SpeedMax = 1.8f;
            dust.SizeMin = 0.35f;
            dust.SizeMax = 0.7f;
            dust.LifeMin = 0.5f;
            dust.LifeMax = 0.95f;
            dust.FlatOnGround = false;
            BossRushFxKit.PlayBurst(middle + Vector3.up * height, dust);
        }

        #endregion
    }
}
