// ============================================================================
// BestiaryEventCoop.cs - 联机时让队友也看见百兽志的赤月夜与兽潮：天色、进度条、开始与收场的横幅
// ============================================================================
// 事件只在房主那边跑（BestiaryRaid），怪由联机模组同步过来，但天色、进度条和横幅只画在房主屏幕上。
// 这里由房主把三项现态（赤月夜、兽潮、打倒几只）在变化时发给队友，开着的时候隔几秒补发一次给后来的人；
// 客机核对来自房主、同一房间同一张图以后，用自己的语言画同一套界面。
// 只管看：不写 BestiaryRedMoon.Active（那是钓鱼与掉落的判据）、不造怪、不发奖励。图钉、斥候与猎杀队的演出不同步。
// 单机与没有事件时：每帧一次布尔判断；房主每秒读一次现态。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryEventCoopRuntimeModule : BossRushRuntimeModuleBase
    {
        private const string Topic = "bestiary.events";
        /// <summary>房主多久看一次现态、事件开着时多久补发一次；客机多久没收到就当事件已经没了（秒）。</summary>
        private const float PollEvery = 1f, ResendEvery = 5f, StaleAfter = 20f;

        /// <summary>Open 为假表示房主这一趟已经关了：界面收掉，不出收场横幅。</summary>
        [Serializable]
        private sealed class State
        {
            public string Run, SceneToken;
            public int Scene, Killed;
            public bool Open, Moon, Horde, Won;
        }

        private IDisposable subscription;
        private bool subscribed;
        // ---- 房主：上一次发出去的 ----
        private bool sentMoon, sentHorde;
        private int sentKilled;
        private float nextPoll, nextResend;
        // ---- 客机：正在画的 ----
        private bool moon, horde;
        private float heardAt;
        private BestiaryFxRedMoonSky sky;
        private BestiaryHordeHud hud;
        // ---- 两边共用：这份状态属于哪个房间、哪张图 ----
        private string run, token;
        private int scene = -1;

        public override string ModuleName { get { return "BestiaryEventCoop"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            subscription = BossRushCoop.Register(Topic, Receive);
            if (!subscribed) { BossRushCoop.SessionChanged += Clear; subscribed = true; }
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (!BossRushCoop.IsConnected)
            {
                if (moon || horde || sentMoon || sentHorde) Clear();
                return;
            }
            if (BossRushCoop.IsHost) { Publish(Time.unscaledTime); return; }
            if ((moon || horde) && (!BossRushCoop.HasBoundScene || !SameWorld() || Time.unscaledTime - heardAt > StaleAfter)) Clear();
        }

        private bool SameWorld()
        {
            return scene == BossRushCoop.SceneGeneration && string.Equals(run, BossRushCoop.RunId, StringComparison.Ordinal)
                && string.Equals(token, BossRushCoop.SceneToken, StringComparison.Ordinal);
        }

        /// <summary>换房间、换图之后，上一张图的状态作废。</summary>
        private void Bind()
        {
            if (SameWorld()) return;
            Clear();
            run = BossRushCoop.RunId;
            token = BossRushCoop.SceneToken;
            scene = BossRushCoop.SceneGeneration;
        }

        // ---------------- 房主 ----------------

        private void Publish(float now)
        {
            if (now < nextPoll) return;
            nextPoll = now + PollEvery;
            if (!BossRushCoop.HasBoundScene || string.IsNullOrEmpty(BossRushCoop.SceneToken)) return;
            Bind();
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryRaid raid = module != null ? module.Raid : null;
            bool redMoon = false, tide = false, won = false;
            int killed = 0;
            if (raid != null) raid.ReadEvents(out redMoon, out tide, out killed, out won);
            bool changed = redMoon != sentMoon || tide != sentHorde || (tide && killed != sentKilled);
            if (!changed && !((redMoon || tide) && now >= nextResend)) return;
            sentMoon = redMoon;
            sentHorde = tide;
            sentKilled = killed;
            nextResend = now + ResendEvery;
            BossRushCoop.Broadcast(Topic, new State
            {
                Run = run, SceneToken = token, Scene = scene, Killed = killed, Open = raid != null, Moon = redMoon, Horde = tide, Won = won,
            });
        }

        // ---------------- 客机 ----------------

        private void Receive(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsClient || !message.IsFromHost || !BossRushCoop.HasBoundScene) return;
            State s = message.Read<State>();
            if (s == null || s.Scene != BossRushCoop.SceneGeneration || string.IsNullOrEmpty(s.SceneToken)
                || !string.Equals(s.Run, BossRushCoop.RunId, StringComparison.Ordinal)
                || !string.Equals(s.SceneToken, BossRushCoop.SceneToken, StringComparison.Ordinal)
                || s.Killed < 0 || s.Killed > BestiaryEventRules.HordeTotal) return;
            Bind();
            heardAt = Time.unscaledTime;
            if (s.Moon != moon)
            {
                moon = s.Moon;
                if (!moon) CloseSky();
                if (moon) Banner(BestiaryLocalization.EventRedMoonStart);
                else if (s.Open) Banner(BestiaryLocalization.EventRedMoonEnd);
            }
            if (s.Horde != horde)
            {
                horde = s.Horde;
                if (horde) Banner(BestiaryLocalization.EventHordeStart);
                else
                {
                    if (hud != null) hud.Set(s.Killed, BestiaryEventRules.HordeTotal);
                    CloseHud();
                    if (s.Open && s.Won) Banner(BestiaryLocalization.EventHordeEnd);
                }
            }
            // 天色和进度条的画布建在当时的子场景里，换子场景会被一起卸掉；这里按现态补画，房主每几秒的补发就能把它们画回来，横幅不重出。
            if (moon && sky == null) sky = BestiaryFxRedMoonSky.Show();
            if (horde && hud == null) hud = BestiaryHordeHud.Show(BestiaryEventRules.HordeTotal);
            if (horde && hud != null) hud.Set(s.Killed, BestiaryEventRules.HordeTotal);
        }

        private static void Banner(string key)
        {
            try { BestiaryFxInkBanner.Show(LocalizationHelper.GetLocalizedText(key)); }
            catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 百兽志事件横幅失败 " + key + ": " + e.Message); }
        }

        private void CloseSky()
        {
            if (sky != null) sky.FadeOut();
            sky = null;
        }

        private void CloseHud()
        {
            if (hud != null) hud.Close();
            hud = null;
        }

        // ---------------- 清理 ----------------

        private void Clear()
        {
            CloseSky();
            CloseHud();
            moon = horde = sentMoon = sentHorde = false;
            sentKilled = 0;
            nextPoll = nextResend = 0f;
            run = token = null;
            scene = -1;
        }

        public override void OnDestroy()
        {
            if (subscribed) { BossRushCoop.SessionChanged -= Clear; subscribed = false; }
            if (subscription != null) subscription.Dispose();
            subscription = null;
            Clear();
        }
    }
}
