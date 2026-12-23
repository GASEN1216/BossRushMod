// ============================================================================
// ZheyueRideAction.cs - 右键：收剑，踩着龙影沿折痕飞回去
// ============================================================================
// 接进官方动作系统，优先级和挥砍一样：翻滚、用药、交互都能顶掉它，顶掉就是跳下来。
// 飞的时候人不受地形管（官方移动关掉，碰撞体留着：撤离区这些触发区照样认得出人进出），受击体没动，照样挨打。
// 收尾只有 OnStop 一处：飞完、跳下来、死了、被抓走、切图都从这里出去，操作一定还得回来。
// ============================================================================

using System;
using System.Collections.Generic;
using ECM2;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZheyueRideAction : CharacterActionBase
    {
        private const float Snatched = 1.5f;

        private ZheyueController owner;
        private readonly List<ZheyueFold> flown = new List<ZheyueFold>(ZheyueRules.MaxFolds);
        private readonly HashSet<int> struck = new HashSet<int>();
        internal readonly List<DamageReceiver> Landed = new List<DamageReceiver>(32);
        internal ZheyueEdge Edge;
        private CharacterMovement mover;
        private Vector3 stand, put, foot;
        private bool heavy, placed, taken, blocked;
        private int quick, begun;
        private float clock, was, ends;

        internal bool Heavy { get { return heavy; } }
        /// <summary>重劈已经落下去了：从这儿起跳下来也不耽误碎开。</summary>
        internal bool HeavyDone { get; private set; }
        internal Vector3 HeavyAt { get; private set; }
        internal DamageReceiver HeavyVictim { get; private set; }

        public override ActionPriorities ActionPriority() { return ActionPriorities.Attack; }
        public override bool CanMove() { return false; }
        public override bool CanRun() { return false; }
        public override bool CanUseHand() { return false; }
        public override bool CanControlAim() { return false; }
        public override bool IsReady() { return !Running && flown.Count > 0; }

        internal bool Begin(ZheyueController from, CharacterMainControl player, List<ZheyueFold> plan, bool full, ZheyueEdge edge)
        {
            owner = from;
            progressHUD = false;
            flown.Clear();
            flown.AddRange(plan);
            heavy = full;
            quick = flown.Count - (heavy ? 1 : 0);
            Edge = edge;
            Landed.Clear();
            struck.Clear();
            HeavyDone = false;
            HeavyVictim = null;
            bool started = player.StartAction(this);
            if (!started) flown.Clear();
            return started;
        }

        protected override bool OnStart()
        {
            mover = ZheyueGround.MoverOf(characterController);
            if (mover == null) return false;
            clock = was = -ZheyueRules.SheathSeconds;
            ends = ZheyueRules.RideEnds(quick, heavy);
            begun = -1;
            placed = taken = blocked = false;
            stand = foot = characterController.transform.position;
            owner.RideOpened(flown);
            return true;
        }

        protected override void OnUpdateAction(float deltaTime)
        {
            // 切图、换手是从外面停的，官方当帧还会再走它一次，这时折痕已经清空了
            if (!Running) return;
            try { Fly(deltaTime); }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZheyueConfig.LogPrefix + "[WARNING] 飞行中断: " + e.Message);
                StopAction();
            }
        }

        private void Fly(float dt)
        {
            CharacterMainControl player = characterController;
            if (player == null || player.Health == null || player.Health.IsDead || !owner.StillRiding(player)) { StopAction(); return; }
            if (placed && (player.transform.position - put).sqrMagnitude > Snatched * Snatched)
            {
                taken = true;   // 被抓走、被传走：人已经不归这条龙管了，别再往回拽
                StopAction();
                return;
            }
            was = clock;
            clock += dt;
            for (int i = 0; i < flown.Count && !blocked; i++) Pass(player, i);
            if (blocked || clock >= ends) { StopAction(); return; }
            if (clock > -0.14f) Place(player);
        }

        private float StartOf(int i) { return heavy && i == quick ? ZheyueRules.HeavyAt(quick) : ZheyueRules.QuickAt(i); }

        private float SecondsOf(int i) { return heavy && i == quick ? ZheyueRules.HeavyTravel : ZheyueRules.TravelSeconds(i); }

        /// <summary>这一帧在第 i 道上走过的那一截：伤害只结这一截，帧率低也不漏、不重。</summary>
        private void Pass(CharacterMainControl player, int i)
        {
            float start = StartOf(i), seconds = SecondsOf(i);
            float from = Mathf.Clamp01((was - start) / seconds), to = Mathf.Clamp01((clock - start) / seconds);
            if (clock < start || from >= 1f) return;
            bool last = heavy && i == quick;
            ZheyueFold fold = flown[i];
            if (begun < i)
            {
                begun = i;
                struck.Clear();
                owner.PassOpened(fold, i, quick, last);
                try { if (player.characterModel != null) player.characterModel.ForcePlayAttackAnimation(); }
                catch (Exception e) { ModBehaviour.DevLog(ZheyueConfig.LogPrefix + "[WARNING] 挥剑动作: " + e.Message); }
            }
            float open = ZheyueGround.Reach(player, fold);
            if (open < 1f && to >= open) { to = open; blocked = true; }   // 门关上了：停在门前，算跳下来
            foot = fold.At(to);
            if (to > from)
            {
                float multiplier = last ? ZheyueRules.HeavyMultiplier : ZheyueRules.QuickMultiplier(i);
                ZheyueCombat.Sweep(player, Edge, last ? ZheyueCut.Heavy : ZheyueCut.Quick, multiplier, fold.At(from), foot,
                    last ? ZheyueConfig.HeavyReach : ZheyueConfig.RideReach, struck, Landed);
            }
            if (to < 1f) return;
            owner.PassClosed(fold, i, last, struck.Count);
            if (!last) return;
            HeavyVictim = ZheyueCombat.Toughest(Landed, struck);
            HeavyAt = HeavyVictim != null ? HeavyVictim.transform.position : fold.At(0.5f);
            HeavyDone = true;
        }

        /// <summary>人这会儿在哪、朝哪。两道之间一闪带过，重劈前在它头上悬半秒。</summary>
        private void Place(CharacterMainControl player)
        {
            Vector3 at, dir;
            float lift = ZheyueConfig.RideLift;
            int i = Mathf.Max(0, begun);
            if (clock < 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, 1f + clock / 0.14f);
                at = Vector3.Lerp(stand, flown[0].Start, k);
                dir = flown[0].Start - stand;
                lift *= k;
                foot = k < 0.5f ? stand : flown[0].Start;
            }
            else
            {
                ZheyueFold fold = flown[i];
                float start = StartOf(i), seconds = SecondsOf(i), k = (clock - start) / seconds;
                if (k <= 1f || i + 1 >= flown.Count)
                {
                    k = Mathf.Clamp01(k);
                    at = fold.At(k);
                    dir = fold.At(Mathf.Min(1f, k + 0.15f)) - fold.At(Mathf.Max(0f, k - 0.15f));
                    if (heavy && i == quick) lift *= 1.25f;
                }
                else
                {
                    bool gather = heavy && i + 1 == quick;
                    ZheyueFold next = flown[i + 1];
                    float leave = start + seconds, arrive = gather ? ZheyueRules.QuickAt(quick) : StartOf(i + 1);
                    float go = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(leave, arrive, clock));
                    at = Vector3.Lerp(fold.End, next.Start, go);
                    dir = go < 0.5f ? next.Start - fold.End : next.At(0.3f) - next.Start;
                    // 收势那半秒盘起来悬着，最后一瞬沉下去
                    if (gather) lift += 1.15f * go * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ZheyueRules.HeavyAt(quick) - 0.07f, ZheyueRules.HeavyAt(quick), clock)));
                    foot = go < 0.5f ? fold.End : next.Start;
                }
            }
            Put(player, at + Vector3.up * lift);
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-4f) player.movementControl.ForceTurnTo(dir);
            owner.RideMoved(put, dir, clock, heavy && begun == quick);
        }

        private void Put(CharacterMainControl player, Vector3 at)
        {
            if (!placed) Loose(player, mover, true);
            placed = true;
            put = at;
            ZheyueGround.Put(mover, at);
        }

        /// <summary>官方移动关掉或还回去。碰撞体一直留着。</summary>
        internal static void Loose(CharacterMainControl player, CharacterMovement mover, bool loose)
        {
            if (player == null || player.movementControl == null || mover == null) return;
            player.movementControl.MovementEnabled = !loose;
            mover.collider.enabled = true;
            mover.velocity = Vector3.zero;
        }

        protected override void OnStop()
        {
            bool rode = placed;
            placed = false;
            CharacterMainControl player = characterController;
            if (rode && player != null)
            {
                try { if (!taken) ZheyueGround.Put(mover, foot); }
                finally { Loose(player, mover, false); }
            }
            flown.Clear();
            if (owner != null) owner.RideClosed(this, clock >= ends);
        }
    }
}
