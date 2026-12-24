// ============================================================================
// DragonDescendantAbilities_Signature.cs - 龙裔遗族对玩家的招牌打法（2026-12-22 owner 定稿）
// ============================================================================
// 复活前：子弹伤害 +50%、燃烧弹 5 秒一发改 3 秒、约 9 秒冲刺一次。
// 复活后：三连冲（第三下顿半拍）、直线点射、扇形扫射打乱着出；约 12 秒一次必杀「归烬」，放完停 1.5 秒。
// 只在目标是主角本人且敌对时用；鸭王杯 / 阵营战里打别的 Boss、「孩儿护我」召唤出来的小龙裔都照旧。
// 数值与判定几何在 BossSignatureRules，演出在 DescendantSignatureFx。血量、护甲、抗性不动。
// ============================================================================

using System;
using System.Collections;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    public partial class DragonDescendantAbilityController
    {
        private const int MoveDash = 0, MoveLinear = 1, MoveFan = 2;
        private const float PlayerBulletBonus = 0.5f, PlayerGrenadeInterval = 3f, PressureCheckSeconds = 0.5f;
        private static readonly WaitForSeconds waitPressure = new WaitForSeconds(PressureCheckSeconds);

        private readonly BossMoveBag signatureBag = new BossMoveBag(MoveDash, MoveLinear, MoveFan, MoveDash);
        private bool signatureDisabled;
        private bool signatureHold;
        private bool signatureDashing;
        private float ultimateNotBefore;
        private float nextEarlyDash;
        private Stat bulletBonusStat;

        /// <summary>「孩儿护我」召唤出来的小龙裔：不用招牌打法。</summary>
        internal void DisableSignature() { signatureDisabled = true; }

        /// <summary>这会儿的对手是不是主角本人（敌对、活着）。</summary>
        private bool FightingPlayer()
        {
            return !signatureDisabled && bossCharacter != null && BossSignatureStrike.IsPlayer(playerCharacter)
                && Team.IsEnemy(bossCharacter.Team, playerCharacter.Team) && !ModeHRuntimeGates.IsModeHRunOwnerActive
                && !IsPlayerAlly() && !IsPlayerOutOfLeashRange();
        }

        /// <summary>招式还能不能接着放：死亡、复活对话、停用、目标没了都立刻收手。</summary>
        private bool CanSignature()
        {
            return isActiveAndEnabled && bossCharacter != null && bossHealth != null && !bossHealth.IsDead && !isResurrecting && FightingPlayer();
        }

        private float FlatDistanceToPlayer()
        {
            Vector3 d = playerCharacter.transform.position - bossCharacter.transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private void FaceSignature(Vector3 dir)
        {
            if (dir.sqrMagnitude < 1e-4f) return;
            bossCharacter.SetAimPoint(bossCharacter.transform.position + dir * 12f + Vector3.up);
            if (bossCharacter.movementControl != null) bossCharacter.movementControl.ForceTurnTo(dir);
        }

        // ---------------- 复活前：子弹、燃烧弹、偶尔冲一下 ----------------

        private float GrenadeInterval()
        {
            if (isEnraged) return DragonDescendantConfig.EnragedGrenadeInterval;
            return FightingPlayer() ? PlayerGrenadeInterval : DragonDescendantConfig.NormalGrenadeInterval;
        }

        private IEnumerator EarlyPressureCoroutine()
        {
            nextEarlyDash = Time.time + BossSignatureRules.EarlyDashInterval;
            bool warmed = false;
            while (!hasResurrected && !isEnraged)
            {
                yield return waitPressure;
                bool fighting = FightingPlayer();
                if (fighting && !warmed) { warmed = true; StartCoroutine(BossSignatureFx.WarmUp()); }
                SetBulletBonus(fighting && !isResurrecting);
                if (!fighting || isResurrecting || aiPaused || Time.time < nextEarlyDash) continue;
                AICharacterController ai = bossCharacter.aiCharacterController;
                if (ai == null || ai.searchedEnemy == null) continue;
                float distance = FlatDistanceToPlayer();
                if (distance < 2.5f || distance > 12f || !BossSignatureStrike.InView(bossCharacter)
                    || BossSignatureStrike.Blocked(bossCharacter.transform.position + Vector3.up, playerCharacter.transform.position + Vector3.up, false)) continue;
                nextEarlyDash = Time.time + BossSignatureRules.EarlyDashInterval;
                yield return StartCoroutine(EarlyDash());
            }
            SetBulletBonus(false);
        }

        private IEnumerator EarlyDash()
        {
            PauseAI();
            DescendantDashFx fx = DescendantDashFx.Begin(bossCharacter, this);
            yield return StartCoroutine(SignatureDash(fx, BossSignatureRules.EarlyDashWindup, false));
            if (fx != null) fx.Done();
            // 冲到一半被打进复活对话：AI 由复活序列接手，这里不放开
            if (!isResurrecting && bossCharacter != null) ResumeAI();
        }

        /// <summary>对玩家的子弹伤害 +50%：挂在 Stat 上的临时修正，不改基础值（全局倍率、二阶段换算都读基础值）。</summary>
        private void SetBulletBonus(bool on)
        {
            try
            {
                if (on == (bulletBonusStat != null)) return;
                if (on)
                {
                    Item item = bossCharacter != null ? bossCharacter.CharacterItem : null;
                    Stat stat = item != null ? item.GetStat("GunDamageMultiplier") : null;
                    if (stat == null) return;
                    stat.AddModifier(new Modifier(ModifierType.PercentageMultiply, PlayerBulletBonus, this));
                    bulletBonusStat = stat;
                }
                else
                {
                    Stat stat = bulletBonusStat;
                    bulletBonusStat = null;
                    stat.RemoveAllModifiersFromSource(this);
                }
            }
            catch (Exception e) { ModBehaviour.DevLog("[DragonDescendant] [WARNING] 子弹加成失败: " + e.Message); }
        }

        // ---------------- 复活后 ----------------

        private void PrepareSignature()
        {
            SetBulletBonus(false);
            signatureBag.Reset();
            ultimateNotBefore = Time.time + BossSignatureRules.UltimateFirstDelay;
        }

        /// <summary>对玩家出一手：能放必杀就放，够不着就先冲过去；其余从袋里抽。</summary>
        private IEnumerator SignatureTurn()
        {
            StopMovement();
            SetMoveability(1f);
            float now = Time.time, distance = FlatDistanceToPlayer();
            bool due = now >= ultimateNotBefore;
            if (BossSignatureRules.UltimateReady(hasResurrected, BossSignatureStrike.InView(bossCharacter), distance <= BossSignatureRules.AshUseRange, now, ultimateNotBefore))
            {
                yield return StartCoroutine(AshReturn());
                yield break;
            }
            int move = due ? MoveDash : signatureBag.Next(UnityEngine.Random.value);
            if (move == MoveLinear) yield return StartCoroutine(FireLinearBullets(GetDirectionToPlayer(), 10, 0.1f));
            else if (move == MoveFan) yield return StartCoroutine(FireFanBulletsSweep(GetDirectionToPlayer(), 30, 3f, 60f));
            else yield return StartCoroutine(TripleDash());
            yield return wait02s;
        }

        private IEnumerator TripleDash()
        {
            PauseAI();
            DescendantDashFx fx = DescendantDashFx.Begin(bossCharacter, this);
            int count = BossSignatureRules.DashWindups.Length;
            for (int i = 0; i < count && CanSignature(); i++)
                yield return StartCoroutine(SignatureDash(fx, BossSignatureRules.DashWindups[i], i == count - 1));
            if (fx != null) fx.Done();
            if (bossCharacter != null) ResumeAI();
        }

        /// <summary>一下冲刺：起手先跟着你转，锁死方向后直冲过你身后；一下最多打中一次。</summary>
        private IEnumerator SignatureDash(DescendantDashFx fx, float windup, bool last)
        {
            if (!CanSignature()) yield break;
            Vector3 dir = GetDirectionToPlayer();
            float length = BossSignatureRules.DashLength(FlatDistanceToPlayer()), t = 0f;
            bool locked = false;
            if (fx != null) fx.Warn(bossCharacter.transform.position, dir, length, windup, last);
            PlayDragonCue(DragonKingConfig.Sound_DashCharge);
            while (t < windup)
            {
                if (!CanSignature()) yield break;
                if (t < windup * BossSignatureRules.DashTrackShare)
                {
                    dir = GetDirectionToPlayer();
                    length = BossSignatureRules.DashLength(FlatDistanceToPlayer());
                    if (fx != null) fx.Aim(bossCharacter.transform.position, dir, length);
                }
                else if (!locked)
                {
                    locked = true;
                    if (fx != null) fx.Lock();
                }
                FaceSignature(dir);
                t += Time.deltaTime;
                yield return null;
            }
            if (!CanSignature()) yield break;

            if (fx != null) fx.Go();
            PlayDragonCue(DragonKingConfig.Sound_DashBurst);
            signatureDashing = true;
            float left = length / BossSignatureRules.DashSpeed;
            bool hit = false;
            int stuck = 0;
            Vector3 before = bossCharacter.transform.position;
            while (left > 0f && CanSignature())
            {
                bossCharacter.SetForceMoveVelocity(dir * BossSignatureRules.DashSpeed);
                FaceSignature(dir);
                yield return null;
                if (!CanSignature()) break;
                float dt = Time.deltaTime;
                left -= dt;
                Vector3 now = bossCharacter.transform.position;
                if (!hit) hit = DashHit(before, now);
                // 顶在墙上就停，不在原地空跑
                stuck = (now - before).sqrMagnitude < 0.0025f * BossSignatureRules.DashSpeed * dt ? stuck + 1 : 0;
                before = now;
                if (stuck > 4) break;
            }
            signatureDashing = false;
            if (bossCharacter != null) bossCharacter.SetForceMoveVelocity(Vector3.zero);
            if (fx != null) fx.Stop();
        }

        private bool DashHit(Vector3 before, Vector3 now)
        {
            Vector3 p = playerCharacter.transform.position;
            float r = BossSignatureRules.DashHitRadius;
            if (Mathf.Abs(p.y - now.y) > 2f || BossSignatureRules.SegmentDistanceSqr(before.x, before.z, now.x, now.z, p.x, p.z) > r * r) return false;
            if (BossSignatureStrike.Blocked(now + Vector3.up, p + Vector3.up, false)) return false;
            float baseline = isEnraged ? DragonDescendantConfig.Phase2DamageMultiplier : DragonDescendantConfig.DamageMultiplier;
            if (!BossSignatureStrike.Heavy(bossCharacter, BossSignatureRules.HeavyDamage, BossSkillDamageRules.ResolveGunDamageScale(bossCharacter, baseline), now)) return false;
            lastCollisionTime = Time.time;
            PlayCollisionSound();
            ApplyKnockback(playerCharacter);
            BossSignatureFx.Hit(p + Vector3.up, BossSignatureFx.Gold);
            DragonKingFxShared.Shake(p, 0.5f);
            return true;
        }

        // ---------------- 必杀：归烬 ----------------

        /// <summary>
        /// 归烬：站定，把满地余烬吸回身上，1.6 秒后一道火浪推到 7 米外。跑出圈、站到墙后、掐准翻滚都能活。
        /// 放的时候不扔燃烧弹；放完停 1.5 秒。
        /// </summary>
        private IEnumerator AshReturn()
        {
            ultimateNotBefore = Time.time + BossSignatureRules.UltimateInterval;
            signatureHold = true;
            PauseAI();
            StopMovement();
            BossSignatureTell.Begin(bossCharacter, this, BossSignatureRules.AshWindup);
            BossSignatureTell.Say(bossCharacter, L10n.T("一起化灰吧！", "Turn to ash with me!"));
            AshReturnFx fx = AshReturnFx.Begin(bossCharacter, this);
            float t = 0f;
            while (t < BossSignatureRules.AshWindup && CanSignature())
            {
                FaceSignature(GetDirectionToPlayer());
                t += Time.deltaTime;
                yield return null;
            }
            if (CanSignature())
            {
                if (fx != null) fx.Land();
                Vector3 center = bossCharacter.transform.position;
                float before = 0f;
                bool hit = false;
                for (t = 0f; t < BossSignatureRules.AshFrontSeconds && CanSignature();)
                {
                    t += Time.deltaTime;
                    float front = BossSignatureRules.AshFront(t);
                    Vector3 p = playerCharacter.transform.position, d = p - center;
                    float height = Mathf.Abs(d.y);
                    d.y = 0f;
                    if (!hit && height < 2.5f && BossSignatureRules.RingHits(before, front, d.magnitude, BossSignatureRules.AshRadius)
                        && !BossSignatureStrike.Blocked(center + Vector3.up, p + Vector3.up, false))
                    {
                        hit = BossSignatureStrike.Ultimate(bossCharacter, BossSignatureRules.PunishShare, center);
                        if (hit) BossSignatureStrike.Push(playerCharacter, center, 11f);
                    }
                    before = front;
                    yield return null;
                }
                for (t = 0f; t < BossSignatureRules.UltimateRest && CanSignature(); t += Time.deltaTime) yield return null;
            }
            else if (fx != null) fx.End(0.4f);
            signatureHold = false;
            if (!isResurrecting && bossCharacter != null) ResumeAI();
        }
    }
}
