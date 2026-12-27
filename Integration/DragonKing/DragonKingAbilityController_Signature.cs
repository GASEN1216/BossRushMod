// ============================================================================
// DragonKingAbilityController_Signature.cs - 焚天龙皇对玩家的招牌打法（2026-12-22 owner 定稿）
// ============================================================================
// 对手是主角本人时：
//   出招从袋里抽，一袋里每招都出过一遍、同一招不连着出；冲刺和光矛按重招伤害算，同一刻穿过来的几根矛只算一下；
//   半血后冲刺多一段，第三段顿半拍；彩虹环收回来的最后 0.8 秒亮一圈，爆一下；
//   必杀「龙息横扫」（半血后，约 12 秒一次）：吸气 1.5 秒，火扫过面前一大片，被烧到一下就倒；
//   躲到掩体后面、绕到背后、掐准翻滚都能活。放完停 1.5 秒。
// 鸭王杯 / 阵营战里和别的 Boss 互打时一律照旧。血量、护甲、抗性不动。
// 数值与判定几何在 BossSignatureRules，演出在 KingSignatureFx。
// ============================================================================

using System.Collections;
using UnityEngine;

namespace BossRush
{
    public partial class DragonKingAbilityController
    {
        private readonly BossMoveBag signatureBag1 = BagOf(DragonKingConfig.Phase1Sequence);
        private readonly BossMoveBag signatureBag2 = BagOf(DragonKingConfig.Phase2Sequence);
        private float flameSweepNotBefore = -1f;
        private float lastLanceHitAt = -1f;
        private float contactMutedUntil = -1f;
        private bool signatureWarmed;

        private static BossMoveBag BagOf(DragonKingAttackType[] sequence)
        {
            int[] moves = new int[sequence.Length];
            for (int i = 0; i < moves.Length; i++) moves[i] = (int)sequence[i];
            return new BossMoveBag(moves);
        }

        private bool FightingPlayer()
        {
            return bossCharacter != null && BossSignatureStrike.IsPlayer(playerCharacter) && !ModeHRuntimeGates.IsModeHRunOwnerActive
                && Team.IsEnemy(bossCharacter.Team, playerCharacter.Team);
        }

        private bool CanSignature()
        {
            return isActiveAndEnabled && bossHealth != null && !bossHealth.IsDead && !isInChildProtection
                && (CurrentPhase == DragonKingPhase.Phase1 || CurrentPhase == DragonKingPhase.Phase2) && FightingPlayer();
        }

        private Vector3 FlatToPlayer()
        {
            Vector3 d = playerCharacter.transform.position - bossCharacter.transform.position;
            d.y = 0f;
            return d;
        }

        /// <summary>打玩家的伤害：冲刺、光矛按重招算（只升不降），打别的 Boss 照旧。</summary>
        private float HeavyFor(float existing)
        {
            return BossSignatureRules.SkillDamage(existing, BossSignatureRules.HeavyDamage, FightingPlayer());
        }

        /// <summary>冲刺自己判命中：对玩家冲刺时身体接触只推开、不再补一刀，一下就是一下。</summary>
        private void MuteContact()
        {
            if (FightingPlayer()) contactMutedUntil = Time.time + 0.4f;
        }

        /// <summary>光矛命中：一波十根同时穿过来，对玩家 0.25 秒内只算一下。</summary>
        private void ApplyLanceDamage(CharacterMainControl target)
        {
            if (FightingPlayer())
            {
                if (Time.time < lastLanceHitAt + BossSignatureRules.LanceHitGap) return;
                if (!BossSkillDamageRules.IsDodging(target)) lastLanceHitAt = Time.time;
            }
            ApplyDamageToPlayer(HeavyFor(DragonKingConfig.EtherealLanceDamage), target);
        }

        /// <summary>这一手出什么：能放龙息就放，够不着先冲过去；其余从袋里抽。对手不是玩家返回 false，照旧按序列。</summary>
        private bool PickSignature(out DragonKingAttackType attack)
        {
            attack = DragonKingAttackType.FlameSweep;
            if (!CanSignature()) return false;
            bool late = CurrentPhase == DragonKingPhase.Phase2;
            if (!signatureWarmed) { signatureWarmed = true; StartCoroutine(BossSignatureFx.WarmUp()); }
            if (late)
            {
                if (flameSweepNotBefore < 0f) flameSweepNotBefore = Time.time + BossSignatureRules.UltimateFirstDelay;
                float distance = FlatToPlayer().magnitude;
                if (BossSignatureRules.UltimateReady(true, BossSignatureStrike.InView(bossCharacter), distance <= BossSignatureRules.BreathUseRange, Time.time, flameSweepNotBefore)) return true;
                if (Time.time >= flameSweepNotBefore) { attack = DragonKingAttackType.Dash; return true; }
            }
            attack = (DragonKingAttackType)(late ? signatureBag2 : signatureBag1).Next(Random.value);
            return true;
        }

        private void FaceSignature(Vector3 dir)
        {
            if (dir.sqrMagnitude < 1e-4f) return;
            bossCharacter.SetAimPoint(bossCharacter.transform.position + dir * 12f + Vector3.up);
            if (bossCharacter.movementControl != null) bossCharacter.movementControl.ForceTurnTo(dir);
        }

        // ---------------- 必杀：龙息横扫 ----------------

        private IEnumerator ExecuteFlameSweep()
        {
            flameSweepNotBefore = Time.time + BossSignatureRules.UltimateInterval;
            if (!CanSignature()) yield break;
            StopBossMovementAndShooting();
            float side = Random.value < 0.5f ? 1f : -1f;
            BossSignatureTell.Begin(bossCharacter, this, BossSignatureRules.BreathWindup);
            BossSignatureTell.Say(bossCharacter, L10n.T("连云带骨，一并焚尽！", "Burn—clouds, bone, and all!"));
            KingFlameSweepFx fx = KingFlameSweepFx.Begin(bossCharacter, this, side);
            Vector3 facing = FlatToPlayer().normalized;
            for (float t = 0f; t < BossSignatureRules.BreathWindup && CanSignature(); t += Time.deltaTime)
            {
                if (t < BossSignatureRules.BreathTrack)
                {
                    Vector3 to = FlatToPlayer();
                    if (to.sqrMagnitude > 0.04f) facing = to.normalized;
                }
                FaceSignature(facing);
                if (fx != null) fx.Aim(bossCharacter.transform.position, facing);
                yield return null;
            }
            if (!CanSignature())
            {
                if (fx != null) fx.End(0.4f);
                if (bossCharacter != null && !isInChildProtection) ResumeBossMovementAndShooting();
                yield break;
            }

            if (fx != null) fx.Fire();
            Vector3 center = bossCharacter.transform.position;
            bool hit = false;
            for (float t = 0f; t < BossSignatureRules.BreathTotal && CanSignature();)
            {
                FaceSignature(Quaternion.Euler(0f, BossSignatureRules.BreathAngle(t, side), 0f) * facing);
                yield return null;
                if (!CanSignature()) break;
                t += Time.deltaTime;
                if (hit) continue;
                Vector3 p = playerCharacter.transform.position, to = p - center;
                float height = Mathf.Abs(to.y);
                to.y = 0f;
                if (height > 2.5f || !BossSignatureRules.BreathHits(t, side, to.magnitude, Vector3.SignedAngle(facing, to, Vector3.up))) continue;
                // 墙和半人高的掩体都挡得住：从嘴边量到你腰上
                if (BossSignatureStrike.Blocked(center + Vector3.up * 1.3f, p + Vector3.up * 0.5f, true)) continue;
                hit = BossSignatureStrike.Ultimate(bossCharacter, BossSignatureRules.ExecuteShare, center);
            }
            for (float t = 0f; t < BossSignatureRules.UltimateRest && CanSignature(); t += Time.deltaTime) yield return null;
            if (bossCharacter != null && !isInChildProtection) ResumeBossMovementAndShooting();
        }

        // ---------------- 冲刺第三段 ----------------

        /// <summary>第三段：顿半拍，起手前段还跟着你转，锁死后直冲过你身后。只对玩家、只在半血后。</summary>
        private IEnumerator ExecuteThirdDash()
        {
            if (CurrentPhase != DragonKingPhase.Phase2 || !CanSignature()) yield break;
            DescendantDashFx fx = DescendantDashFx.Begin(bossCharacter, this);
            Vector3 dir = FlatToPlayer().normalized;
            float windup = BossSignatureRules.KingThirdDashWindup, length = BossSignatureRules.DashLength(FlatToPlayer().magnitude);
            bool locked = false;
            if (fx != null) fx.Warn(bossCharacter.transform.position, dir, length, windup, true);
            BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, bossCharacter.transform.position);
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                if (!CanSignature()) { if (fx != null) fx.End(0.3f); yield break; }
                if (t < windup * BossSignatureRules.DashTrackShare)
                {
                    Vector3 to = FlatToPlayer();
                    if (to.sqrMagnitude > 0.04f) dir = to.normalized;
                    length = BossSignatureRules.DashLength(to.magnitude);
                    if (fx != null) fx.Aim(bossCharacter.transform.position, dir, length);
                }
                else if (!locked) { locked = true; if (fx != null) fx.Lock(); }
                FaceSignature(dir);
                yield return null;
            }
            if (!CanSignature()) { if (fx != null) fx.End(0.3f); yield break; }

            if (fx != null) fx.Go();
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, bossCharacter.transform.position);
            float speed = BossSignatureRules.DashSpeed * 1.12f, left = length / speed, trail = 0f;
            Vector3 before = bossCharacter.transform.position;
            bool hit = false;
            while (left > 0f && CanSignature())
            {
                bossCharacter.SetForceMoveVelocity(dir * speed);
                MuteContact();
                yield return null;
                if (!CanSignature()) break;
                left -= Time.deltaTime;
                trail -= Time.deltaTime;
                Vector3 now = bossCharacter.transform.position, p = playerCharacter.transform.position;
                if (trail <= 0f) { trail = 0.08f; SpawnDashTrailEffect(now); }
                float r = BossSignatureRules.DashHitRadius;
                if (!hit && Mathf.Abs(p.y - now.y) < 2f && BossSignatureRules.SegmentDistanceSqr(before.x, before.z, now.x, now.z, p.x, p.z) <= r * r
                    && !BossSkillDamageRules.IsDodging(playerCharacter))
                {
                    hit = true;
                    ApplyDamageToPlayer(HeavyFor(DragonKingConfig.DashDamage));
                    BossSignatureFx.Hit(p + Vector3.up, BossSignatureFx.Gold);
                }
                before = now;
            }
            if (bossCharacter != null) bossCharacter.SetForceMoveVelocity(Vector3.zero);
            if (fx != null) { fx.Stop(); fx.Done(); }
        }

        // ---------------- 彩虹环收尾 ----------------

        /// <summary>光从身边炸开：4.5 米内没躲开就挨一下重招。</summary>
        private void StrikeRainbowBurst(RainbowBurstFx fx)
        {
            if (fx == null) return;
            if (!CanSignature()) { fx.End(0.3f); return; }
            fx.Land();
            Vector3 center = bossCharacter.transform.position;
            if (FlatToPlayer().magnitude > BossSignatureRules.RainbowBurstRadius + 0.3f
                || BossSignatureStrike.Blocked(center + Vector3.up, playerCharacter.transform.position + Vector3.up, false)) return;
            if (BossSignatureStrike.Heavy(bossCharacter, BossSignatureRules.HeavyDamage, BossSkillDamageRules.ResolveGunDamageScale(bossCharacter, DragonKingConfig.DamageMultiplier), center))
                BossSignatureStrike.Push(playerCharacter, center, 9f);
        }
    }
}
