// ============================================================================
// BestiaryEcologyStormAffix.cs - 岚染词条的执行（BestiaryEcology 的分部，P6）
// ============================================================================
// 岚染变种从 StormSurgeRules.Affixes 抽 1 条（雷爆遗骸 / 风刃 / 导电护壳 / 疾风步 / 招雷），叠在家族招式上；
// 词条表是百兽志自己的招式表，不进共享变异系统（AGENTS.md §4.11）。
// 执行复用家族招式的同一套落招 / 区域 / 加速原语（池子、预警、结算、特效都是一份），冷却单独记在 BestiaryMember.StormAffixReadyAt。
// 入口是 BestiaryEcology 里三行一句的转发（每秒的 TickMember、挨打的 ReactToHurt、倒下的 MemberDown），都只在 m.Storm 时走。
// 特效（PC2）：招式自己的预警 / 落点 / 区域照常演，词条用上的那一下再补一笔「岚染」（StormAffixCue → 特效库 BestiaryAbilityFx.Storm*，
//   五条各一个）；疾风步的提速那一下只演岚染这一笔（不再叠狂暴的金环），一次只演一件事。
//   倒下时 StormAffixDown 先把这只身上的贴身雾与细弧（BestiaryMember.StormFx）交还特效库，余韵走完回池。
// 每秒零分配：不建集合、不拼字符串（DevLog 只在 Dev 构建存在）。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryEcology
    {
        /// <summary>每秒一次（成员醒着、不在伏击潜伏）：贴近 / 见人触发的词条。</summary>
        private void StormAffixTick(BestiaryMember m, AICharacterController ai, Vector3 pos, bool hasPlayer, Vector3 at, float now)
        {
            BestiaryAbility a = StormSurgeRules.AffixAt(m.StormAffix);
            if (a == null || ai == null) return;
            if (m.StormAffixReadyAt <= 0f) { m.StormAffixReadyAt = now + BestiaryAbilityRules.FirstReadySeconds; return; }
            if (a.Trigger != BestiaryAbilityTrigger.Near && a.Trigger != BestiaryAbilityTrigger.Spotted) return;
            if (!hasPlayer || HorizontalD2(pos, at) > BestiaryAbilityRules.ActiveRadius * BestiaryAbilityRules.ActiveRadius) return;
            if (!BestiaryAbilityRules.Ready(m.StormAffixReadyAt, now) || m.RushPhase != 0) return;
            bool engaged;
            CharacterMainControl target = TargetOf(m, ai, out engaged);
            var s = new BestiaryTriggerInput
            {
                HasTarget = target != null,
                Engaged = engaged,
                TargetDistance2 = target != null ? HorizontalD2(pos, target.transform.position) : float.MaxValue,
                Fleeing = m.Mode == BestiaryEcoMode.Flee,
                Night = AtNight,
            };
            if (target == null || !BestiaryAbilityRules.Triggered(a, s)) return;
            bool done = false;
            switch (a.Kind)
            {
                case BestiaryAbilityKind.Strike:
                    done = CastStrike(m, a, target, pos, target.transform.position, now);
                    break;
                case BestiaryAbilityKind.Frenzy:
                    ApplyBoost(m, a.Speed, a.Power, now + a.BoostSeconds);
                    done = true;
                    break;
            }
            if (!done) return;
            StormAffixUsed(m, a, now);
            StormAffixCue(a, pos, target.transform.position);
        }

        /// <summary>挨打（ReactToHurt 一开始）：挨打触发的词条（导电护壳）。</summary>
        private void StormAffixHurt(BestiaryMember m, bool real, float now)
        {
            BestiaryAbility a = StormSurgeRules.AffixAt(m.StormAffix);
            if (a == null || !real || a.Trigger != BestiaryAbilityTrigger.Hurt) return;
            if (!BestiaryAbilityRules.Ready(m.StormAffixReadyAt, now)) return;
            CharacterMainControl c = m.Character;
            if (c == null || !c.gameObject.activeInHierarchy) return;
            if (a.Kind != BestiaryAbilityKind.Field) return;
            if (CreateArea(a, m.Team, c, families[m.FamilyIndex].Damage, c.transform.position, a.Radius, m, now + a.Duration, false, now) == null) return;
            StormAffixUsed(m, a, now);
            StormAffixCue(a, c.transform.position, c.transform.position);
        }

        /// <summary>倒下（MemberDown，在家族招式的亡语之后）：雷爆遗骸在尸体处预警后炸开。</summary>
        private void StormAffixDown(BestiaryMember m, Vector3 at, float now)
        {
            // 贴身雾与细弧（PC2）：倒下这一刻停发射，余韵走完回池。
            if (m.StormFx != null) { m.StormFx.Release(m.Character != null ? m.Character.transform : null); m.StormFx = null; }
            BestiaryAbility a = StormSurgeRules.AffixAt(m.StormAffix);
            if (a == null || a.Kind != BestiaryAbilityKind.Strike || a.Trigger != BestiaryAbilityTrigger.Death) return;
            if (!StartStrike(m, a, at, a.Warn, now, true, null)) return;
            StormAffixUsed(m, a, now);
            StormAffixCue(a, at, at);
        }

        /// <summary>词条用上的那一下补的「岚染」一笔（from 是它自己 / 尸体的位置，to 是目标的位置）。</summary>
        private static void StormAffixCue(BestiaryAbility a, Vector3 from, Vector3 to)
        {
            switch (a.Id)
            {
                case "storm_remains": BestiaryAbilityFx.StormRemains(from, a.Radius); break;
                case "storm_wind_blade": BestiaryAbilityFx.StormWindBlade(from, to); break;
                case "storm_shell": BestiaryAbilityFx.StormShell(from, a.Radius); break;
                case "storm_gust_step": BestiaryAbilityFx.StormGustStep(from, to - from); break;
                case "storm_call_thunder": BestiaryAbilityFx.StormCallThunder(to, a.Radius); break;
            }
        }

        private void StormAffixUsed(BestiaryMember m, BestiaryAbility a, float now)
        {
            m.StormAffixReadyAt = now + a.Cooldown;
            stormAffixUses++;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "岚染词条：" + families[m.FamilyIndex].Id + " " + a.Id);
        }

        /// <summary>本趟岚染词条放过几次（F3 读数）。</summary>
        private int stormAffixUses;

        internal int StormAffixUses { get { return stormAffixUses; } }
    }
}
