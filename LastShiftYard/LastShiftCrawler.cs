using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 轨检机：站场自己那台巡道的四足机器（官方黄色机器蛛整份预设，收窄见 <see cref="EnemyBodyKit.TameMachine"/>）。
    /// 会开枪，打残了会短路：血掉到六成以下，它顿住、一抽一抽地冒三下电火花，接着就不认人了——见谁打谁，押运也照打，押运也会掉头对付它。
    /// 旁边有押运的时候，打残了别急着打死。一台只短路一回；短路之后头上一直冒烟、噼啪闪着电花，远远就认得出来。
    /// 换队与咬谁写在 <see cref="LastShiftEnemies"/>（LastShiftCrew.cs 的 Haywire），这里只管看血、抽搐和表现，不改它的数值。
    /// 平时每 0.15 秒看一眼自己的血；只有抽搐那 0.9 秒逐帧跑，短路后半秒到一秒闪一次电花。
    /// </summary>
    internal sealed class LastShiftCrawler : MonoBehaviour
    {
        /// <summary>血掉到几成短路；抽几下、一下多久。</summary>
        internal const float FaultShare = .6f, Beat = .3f;
        internal const int Beats = 3;
        private const float LookStep = .15f, TopHeight = 1.05f;
        /// <summary>官方音效：电击手雷炸开的那一下（压低音量），接触电时的噼啪声。</summary>
        private const string Zap = "SFX/Combat/Explosive/explode_elec", Crackle = "SFX/Combat/Hit/debuff_elec";
        private static readonly Color Lamp = new Color(1f, .26f, .14f, 1f);
        private enum State { Sound, Twitching, Wild }

        private CharacterMainControl owner;
        private AICharacterController ai;
        private Func<bool> valid;
        private Action turnWild;
        private BossAIController hold;
        private Transform body;
        private Quaternion rest;
        private Vector3 tilt;
        private ParticleSystem smoke;
        private State state;
        private float nextLook, nextSpark, since;
        private int beat;
        private bool shown = true;

        internal void Bind(CharacterMainControl character, AICharacterController controller, Func<bool> stillValid, Action haywire)
        {
            owner = character; ai = controller; valid = stillValid; turnWild = haywire;
            body = character.characterModel != null ? character.characterModel.transform : null;
        }

        private void Update()
        {
            float now = Time.time;
            if (state != State.Twitching)
            {
                if (now < nextLook) return;
                nextLook = now + LookStep;
            }
            Health health = owner != null ? owner.Health : null;
            if (health == null || health.IsDead) { Settle(false); enabled = false; return; }
            if (valid == null || !valid()) return;
            switch (state)
            {
                case State.Sound:
                    if (health.CurrentHealth > health.MaxHealth * FaultShare) return;
                    // 冻着的、停着的机器不短路：没人在跟它打。
                    if (ai == null || !ai.enabled || !ai.gameObject.activeInHierarchy) return;
                    state = State.Twitching;
                    since = now;
                    beat = -1;
                    if (body != null) rest = body.localRotation;
                    if (hold == null) hold = new BossAIController(owner, "LastShiftCrawler");
                    hold.Pause();
                    // 停手会把枪收起来：拿回来，炮塔不能抽着抽着空了。
                    owner.SwitchToFirstAvailableWeapon();
                    Twitch(now);
                    return;
                case State.Twitching:
                    Twitch(now);
                    return;
                default:
                    Smoulder(now);
                    return;
            }
        }

        /// <summary>一抽一抽：每一下猛地歪一边、慢慢正回来，冒一次电火花；抽完就换队。</summary>
        private void Twitch(float now)
        {
            float age = now - since;
            int current = Mathf.FloorToInt(age / Beat);
            if (current >= Beats)
            {
                state = State.Wild;
                Settle(true);
                BuildSmoke();
                turnWild();
                return;
            }
            if (current != beat)
            {
                beat = current;
                tilt = new Vector3(UnityEngine.Random.Range(5f, 10f) * Sign(), UnityEngine.Random.Range(6f, 14f) * Sign(), UnityEngine.Random.Range(5f, 10f) * Sign());
                Vector3 top = Top();
                BestiaryAbilityFx.HitPuff(top, BestiaryFxStyle.Lightning);
                ArenaTrialsFx.Flash(top, Lamp, 2.2f, 4.5f, .2f);
                if (beat == 0)
                {
                    EnemyStrikeMark.Cue(Zap, top, .25f);
                    EnemyStrikeMark.Buzz(Crackle, top, Beats * Beat);
                }
            }
            float left = 1f - Mathf.Clamp01((age - beat * Beat) / (Beat * .85f));
            if (body != null) body.localRotation = rest * Quaternion.Euler(tilt * (left * left));
        }

        /// <summary>短路之后：玩家看得见它的时候才冒烟、闪电花，不隔着墙露馅。</summary>
        private void Smoulder(float now)
        {
            bool seen = !owner.Hidden;
            if (seen != shown) { shown = seen; BestiaryFxShared.Show(smoke, seen); }
            if (!seen || now < nextSpark) return;
            nextSpark = now + UnityEngine.Random.Range(.5f, 1.05f);
            BestiaryAbilityFx.HitPuff(Top() + UnityEngine.Random.insideUnitSphere * .28f, BestiaryFxStyle.Lightning);
        }

        private void BuildSmoke()
        {
            try
            {
                BestiaryFxEmitSpec s = BestiaryAbilityFx.Spec(BossRushParticleShape.GlowDot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft,
                    BestiaryFxShared.A(BestiaryFxShared.Ink, .6f), BestiaryFxShared.A(BestiaryFxShared.WarmGrey, .34f));
                s.Tex = BestiaryFxTex.MistPuff; s.World = true; s.FadeIn = .15f; s.Area = .1f; s.Height = TopHeight; s.Rate = 5f; s.Life = 1.6f;
                s.SizeMin = .28f; s.SizeMax = .5f; s.GrowFrom = .6f; s.GrowTo = 2.2f; s.Rise = 1f; s.Drift = .18f; s.Spin = 35f;
                smoke = BestiaryAbilityFx.Emitter(transform, "ShortCircuitSmoke", s);
            }
            catch (Exception e) { ModBehaviour.DevLog(LastShiftRaidScene.LogTag + " 轨检机的烟没冒出来：" + e.Message); }
        }

        /// <summary>身子摆正、把 AI 还回去（<paramref name="resume"/>）或只退记账（倒下、收尾）。</summary>
        private void Settle(bool resume)
        {
            if (hold == null) return;
            if (body != null) body.localRotation = rest;
            if (resume) hold.Resume();
            else hold.Cleanup();
            hold = null;
        }

        private Vector3 Top() { return owner.transform.position + Vector3.up * TopHeight; }

        private static float Sign() { return UnityEngine.Random.value < .5f ? -1f : 1f; }

        // 远处整只停用：抽到一半就当没抽过，回来再说。
        private void OnDisable()
        {
            if (state != State.Twitching) return;
            state = State.Sound;
            Settle(owner != null && owner.Health != null && !owner.Health.IsDead);
        }
    }
}
