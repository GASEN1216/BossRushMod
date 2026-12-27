// ============================================================================
// PhantomWitchAbilityController_Signature.cs - 幽灵女巫对玩家的招牌打法（2026-12-22 owner 定稿）
// ============================================================================
// 对手是主角本人时：
//   现有招更大更快（范围 ×1.16、起手 ×0.85、两套之间歇得更短），镰斩按重招伤害算；
//   瞬移斩后面再接刀：一阶段一记快刀，二阶段快刀后面顿半拍再来一记重刀，三阶段快刀接残喘重斩；
//   回旋镰：把镰刀掷出 9 米再飞回来，去一趟回一趟各躲一次；
//   必杀「谢幕」（二阶段起，约 12 秒一次）：三个身影围住你，1.6 秒后一起落刀，只有真身眼里有红光；放完停 1.5 秒。
// 鸭王杯 / 阵营战里和别的 Boss 互打时一律照旧。血量、护甲、抗性不动。
// 数值与判定几何在 BossSignatureRules，演出在 WitchSignatureFx。
// ============================================================================

using System;
using System.Collections;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    public partial class PhantomWitchAbilityController
    {
        private const float PlayerReach = 1.16f, PlayerHaste = 0.85f, ScytheInterval = 8f;
        private const float QuickSlashWindup = 0.34f, HeavySlashWindup = 0.8f;
        private static readonly WaitForSeconds waitPlayerInterval1 = new WaitForSeconds(1f);
        private static readonly WaitForSeconds waitPlayerInterval2 = new WaitForSeconds(0.7f);
        private static readonly WaitForSeconds waitPlayerInterval3 = new WaitForSeconds(0.9f);

        private readonly Vector3[] curtainSlots = new Vector3[BossSignatureRules.CurtainFigures];
        private float curtainNotBefore = -1f;
        private float scytheNotBefore;
        private bool ultimateHold;
        private BossSignatureStage activeSignature;

        private bool FightingPlayer(CharacterMainControl target)
        {
            return bossCharacter != null && BossSignatureStrike.IsPlayer(target) && !ModeHRuntimeGates.IsModeHRunOwnerActive
                && Team.IsEnemy(bossCharacter.Team, target.Team);
        }

        /// <summary>范围倍数：对手是主角时放大，预警与判定用同一个数。</summary>
        private float Reach(CharacterMainControl target) { return FightingPlayer(target) ? PlayerReach : 1f; }

        /// <summary>起手倍数：对手是主角时更快。</summary>
        private float Haste(CharacterMainControl target) { return FightingPlayer(target) ? PlayerHaste : 1f; }

        private WaitForSeconds PlayerIntervalYield()
        {
            return CurrentPhase == PhantomWitchPhase.Phase2 ? waitPlayerInterval2 : CurrentPhase == PhantomWitchPhase.Phase3 ? waitPlayerInterval3 : waitPlayerInterval1;
        }

        private bool CanSignature(CharacterMainControl target)
        {
            return isActiveAndEnabled && CanContinueAttacking() && CurrentPhase != PhantomWitchPhase.Transitioning && FightingPlayer(target);
        }

        /// <summary>这一手要不要放招牌招：能放谢幕就放，其次隔一阵掷一次镰；都不放返回 false，照旧从袋里抽。</summary>
        private bool PickSignature(CharacterMainControl target, out PhantomWitchAttackPackageType package)
        {
            package = PhantomWitchAttackPackageType.CurtainCall;
            if (!FightingPlayer(target)) return false;
            float now = Time.time, distance = Mathf.Sqrt(GetFlatDistanceSqr(bossCharacter.transform.position, target.transform.position));
            bool inView = BossSignatureStrike.InView(bossCharacter), late = CurrentPhase == PhantomWitchPhase.Phase2 || CurrentPhase == PhantomWitchPhase.Phase3;
            if (late && curtainNotBefore < 0f) curtainNotBefore = now + BossSignatureRules.UltimateFirstDelay;
            if (BossSignatureRules.UltimateReady(late, inView, distance <= BossSignatureRules.CurtainUseRange, now, curtainNotBefore)) return true;
            if (now < scytheNotBefore || !inView || distance < 3f || distance > BossSignatureRules.ScytheReach + 1.5f
                || BossSignatureStrike.Blocked(bossCharacter.transform.position + Vector3.up, target.transform.position + Vector3.up, false)) return false;
            package = PhantomWitchAttackPackageType.ScytheReturn;
            return true;
        }

        /// <summary>招放到一半被换阶段 / 看门狗打断：演出收掉，手里的镰刀还回来。</summary>
        private void EndSignature()
        {
            ultimateHold = false;
            if (activeSignature != null) activeSignature.End(0.3f);
            activeSignature = null;
        }

        // ---------------- 瞬移斩后面接的刀 ----------------

        private IEnumerator ExecuteFollowUps(CharacterMainControl target)
        {
            if (!FightingPlayer(target)) yield break;
            yield return ExecuteChainSlash(target, false);
            if (CurrentPhase == PhantomWitchPhase.Phase2) yield return ExecuteChainSlash(target, true);
        }

        /// <summary>连段里的一刀：起手往前跟一步，扇形预警画到哪就砍到哪。</summary>
        private IEnumerator ExecuteChainSlash(CharacterMainControl target, bool heavy)
        {
            if (!CanSignature(target)) yield break;
            float radius = (heavy ? PhantomWitchConfig.HeavyScytheSlashRadius : PhantomWitchConfig.ScytheSweepRadius) * Reach(target);
            float half = heavy ? PhantomWitchConfig.HeavyScytheSlashHalfAngle : PhantomWitchConfig.ScytheSweepHalfAngle;
            float offset = heavy ? PhantomWitchConfig.HeavyScytheSlashForwardOffset : PhantomWitchConfig.ScytheSweepForwardOffset;
            float windup = heavy ? HeavySlashWindup : QuickSlashWindup;
            if (heavy) PlaySkillWindupCue();
            TrackEffect(PhantomWitchAssetManager.CreateConeTelegraph(bossCharacter.transform, target.transform, radius, half, offset, windup));
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                if (!CanSignature(target)) yield break;
                TouchAttackLoopProgress();
                FaceTarget(target);
                // 跟一步：离得远才往前滑，最后一小段站定
                Vector3 to = target.transform.position - bossCharacter.transform.position;
                to.y = 0f;
                if (t < windup * 0.7f && to.magnitude > 2.4f) bossCharacter.SetForceMoveVelocity(to.normalized * 8f);
                yield return null;
            }
            if (!CanSignature(target)) yield break;
            ForceScytheAttackAnimation(target);
            Vector3 forward = ResolveAttackForward(target);
            Vector3 origin = bossCharacter.transform.position + forward * offset;
            TrackEffect(heavy
                ? PhantomWitchAssetManager.CreateHeavySlashEffect(origin, forward, radius)
                : PhantomWitchAssetManager.CreateScytheSweepEffect(origin, forward, radius, half));
            DealConeDamage(radius, half, heavy ? PhantomWitchConfig.HeavyScytheSlashDamage : PhantomWitchConfig.ScytheSweepDamage, false, offset, target,
                heavy ? BossSignatureRules.HeavyDamage : BossSignatureRules.QuickDamage);
            TouchAttackLoopProgress();
        }

        // ---------------- 回旋镰 ----------------

        private IEnumerator ExecuteScytheReturnPackage()
        {
            CharacterMainControl target;
            TryResolveCombatTarget(out target);
            scytheNotBefore = Time.time + ScytheInterval;
            if (!CanSignature(target)) yield break;
            PauseAI();
            SetStealthMode(PhantomWitchStealthMode.Visible);
            ForceScytheAttackAnimation(target);
            ScytheReturnFx fx = ScytheReturnFx.Begin(bossCharacter, this, BossSignatureRules.ScytheWindup);
            activeSignature = fx;
            PlaySkillWindupCue();
            Vector3 origin = bossCharacter.transform.position, dir = ResolveAttackForward(target), end = origin;
            for (float t = 0f; t < BossSignatureRules.ScytheWindup; t += Time.deltaTime)
            {
                if (!CanSignature(target)) break;
                TouchAttackLoopProgress();
                if (t < BossSignatureRules.ScytheWindup * BossSignatureRules.DashTrackShare) { dir = ResolveAttackForward(target); FaceTarget(target); }
                origin = bossCharacter.transform.position;
                end = ScytheEnd(origin, dir);
                if (fx != null) fx.Aim(origin, end);
                yield return null;
            }
            if (CanSignature(target))
            {
                ForceScytheAttackAnimation(target);
                if (fx != null) fx.Throw();
                yield return FlyScythe(fx, target, origin, end);
                yield return waitRequiemArcRecovery;
            }
            else if (fx != null) fx.End(0.3f);
            ResumeAI(target);
        }

        /// <summary>掷到哪：9 米，撞墙就停在墙前。</summary>
        private static Vector3 ScytheEnd(Vector3 origin, Vector3 dir)
        {
            RaycastHit hit;
            float reach = BossSignatureRules.ScytheReach;
            if (Physics.Raycast(origin + Vector3.up, dir, out hit, reach, Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore))
                reach = Mathf.Max(0f, hit.distance - 0.5f);
            return origin + dir * reach;
        }

        private static bool ScytheReturnClear(Vector3 end, Vector3 bend, Vector3 home)
        {
            // 只在定返程时查一次，用实际飞行的曲线验证到手里的整段。
            const int samples = 12;
            const float start = BossSignatureRules.ScytheOut + BossSignatureRules.ScytheHover;
            Vector3 before = end + Vector3.up;
            for (int i = 1; i <= samples; i++)
            {
                float x, z, k = i / (float)samples;
                BossSignatureRules.ScytheAt(start + BossSignatureRules.ScytheBack * k,
                    home.x, home.z, end.x, end.z, bend.x, bend.z, home.x, home.z, out x, out z);
                Vector3 next = new Vector3(x, Mathf.Lerp(end.y, home.y, k) + 1f, z);
                if (BossSignatureStrike.Blocked(before, next, false)) return false;
                before = next;
            }
            return true;
        }

        private IEnumerator FlyScythe(ScytheReturnFx fx, CharacterMainControl target, Vector3 origin, Vector3 end)
        {
            Vector3 before = origin, bend = end, home = origin;
            bool hitOut = false, hitBack = false;
            int stage = 0;
            for (float t = 0f; stage < 3;)
            {
                yield return null;
                if (!CanSignature(target)) { if (fx != null) fx.End(0.2f); yield break; }
                TouchAttackLoopProgress();
                float dt = Time.deltaTime, x, z;
                t += dt;
                bool turn = stage == 0 && t >= BossSignatureRules.ScytheOut;
                if (turn)
                {
                    // 降帧也要停在尽头，让预警从真正的折返点画起。
                    t = BossSignatureRules.ScytheOut;
                    home = bossCharacter.transform.position;
                    bend = target.transform.position;
                    Vector3 lean = bend - end;
                    lean.y = 0f;
                    if (lean.magnitude > BossSignatureRules.ScytheReach) bend = end + lean.normalized * BossSignatureRules.ScytheReach;
                    if (!ScytheReturnClear(end, bend, home))
                    {
                        home = origin;
                        bend = (end + home) * 0.5f;
                    }
                }
                int now = BossSignatureRules.ScytheAt(t, origin.x, origin.z, end.x, end.z, bend.x, bend.z, home.x, home.z, out x, out z);
                stage = now;
                Vector3 at = new Vector3(x, Mathf.Lerp(origin.y, target.transform.position.y, 0.5f), z);
                if (fx != null)
                {
                    fx.Move(at, dt);
                    if (turn) fx.ShowReturn(bend, home);
                }
                if (now != 1 && !(now == 0 ? hitOut : hitBack) && ScytheTouches(target, before, at))
                {
                    if (BossSignatureStrike.Heavy(bossCharacter, BossSignatureRules.HeavyDamage, ResolveSkillDamageScale(), before))
                    {
                        if (now == 0) hitOut = true; else hitBack = true;
                        currentPackageHadAttackLanded = true;
                        TrackEffect(PhantomWitchAssetManager.CreateDamageHitEffect(target.transform.position + Vector3.up));
                        DragonKingFxShared.Shake(target.transform.position, 0.35f);
                    }
                }
                before = at;
            }
            if (fx != null) fx.Catch();
            ForceScytheAttackAnimation(target);
        }

        private static bool ScytheTouches(CharacterMainControl target, Vector3 before, Vector3 now)
        {
            Vector3 p = target.transform.position;
            float r = BossSignatureRules.ScytheHitRadius;
            if (!(Mathf.Abs(p.y - now.y) < 2f && BossSignatureRules.SegmentDistanceSqr(before.x, before.z, now.x, now.z, p.x, p.z) <= r * r)) return false;
            Vector3 segment = now - before, offset = p - before;
            segment.y = offset.y = 0f;
            float length = segment.sqrMagnitude;
            float along = length > 1e-6f ? Mathf.Clamp01(Vector3.Dot(offset, segment) / length) : 0f;
            Vector3 near = Vector3.Lerp(before, now, along);
            return !BossSignatureStrike.Blocked(near + Vector3.up, p + Vector3.up, false);
        }

        // ---------------- 必杀：谢幕 ----------------

        /// <summary>
        /// 谢幕：三个身影围着你滑步收拢 1 秒，圆心锁死，0.6 秒后三刀一起切过圆心。
        /// 从两个身影中间走出去、掐准翻滚都能活；眼里有红光的那个是真身。放完停 1.5 秒。
        /// </summary>
        private IEnumerator ExecuteCurtainCallPackage()
        {
            CharacterMainControl target;
            TryResolveCombatTarget(out target);
            curtainNotBefore = Time.time + BossSignatureRules.UltimateInterval;
            if (!CanSignature(target)) yield break;
            ultimateHold = true;
            PauseAI();
            int real = UnityEngine.Random.Range(0, BossSignatureRules.CurtainFigures);
            Vector3 center = target.transform.position;
            float angle = ResolveCurtainAngle(center, real), distance = BossSignatureRules.CurtainDistance + 2f;
            Arrange(center, angle, distance);
            HoldScythe();
            yield return TeleportTo(SampleNavMeshOrFallback(curtainSlots[real], bossCharacter.transform.position));
            CurtainCallFx fx = CanSignature(target) ? CurtainCallFx.Begin(bossCharacter, this, center, real) : null;
            activeSignature = fx;
            if (fx != null)
            {
                SetStealthMode(PhantomWitchStealthMode.Visible);
                HoldScythe();
                fx.Appear(curtainSlots);
                BossSignatureTell.Begin(bossCharacter, this, BossSignatureRules.CurtainFollow + BossSignatureRules.CurtainLock);
                BossSignatureTell.Say(bossCharacter, L10n.T("这一出，该落幕了。", "Curtain call."));
            }

            const float total = BossSignatureRules.CurtainFollow + BossSignatureRules.CurtainLock;
            bool locked = false;
            for (float t = 0f; t < total && CanSignature(target); t += Time.deltaTime)
            {
                TouchAttackLoopProgress();
                if (t < BossSignatureRules.CurtainFollow)
                {
                    float k = BossSignatureFx.Smooth(t / BossSignatureRules.CurtainFollow);
                    center = Vector3.MoveTowards(center, target.transform.position, 9f * Time.deltaTime);
                    Arrange(center, angle + 46f * k, Mathf.Lerp(BossSignatureRules.CurtainDistance + 2f, BossSignatureRules.CurtainDistance, k));
                    Vector3 step = curtainSlots[real] - bossCharacter.transform.position;
                    step.y = 0f;
                    bossCharacter.SetForceMoveVelocity(Vector3.ClampMagnitude(step * 14f, 16f));
                }
                else if (!locked)
                {
                    locked = true;
                    if (fx != null) fx.Lock();
                }
                // 真身站哪刀就从哪落：被墙挡着没滑到位也按她实际站的地方算
                curtainSlots[real] = bossCharacter.transform.position;
                if (fx != null && !locked) fx.Follow(center, curtainSlots);
                FaceTarget(target);
                yield return null;
            }
            if (CanSignature(target))
            {
                ForceScytheAttackAnimation(target);
                if (fx != null) fx.Land();
                StrikeCurtain(target, center);
                for (float t = 0f; t < BossSignatureRules.UltimateRest && CanContinueAttacking(); t += Time.deltaTime) { TouchAttackLoopProgress(); yield return null; }
            }
            else if (fx != null) fx.End(0.3f);
            ultimateHold = false;
            ResumeAI(target);
        }

        /// <summary>镰刀先拿在手上：影子照着她此刻的样子站，空着手就少了那股杀气。</summary>
        private void HoldScythe()
        {
            Slot melee = bossCharacter.MeleeWeaponSlot();
            if (melee == null || melee.Content == null) return;
            DuckovItemAgent held = bossCharacter.CurrentHoldItemAgent;
            if (held == null || held.Item != melee.Content) bossCharacter.ChangeHoldItem(melee.Content);
        }

        /// <summary>挑一个朝向：三个位置尽量都不在墙里，真身那个必须站得住。</summary>
        private float ResolveCurtainAngle(Vector3 center, int real)
        {
            float start = UnityEngine.Random.Range(0f, 360f), best = start;
            int bestFree = -1;
            for (int i = 0; i < 8 && bestFree < BossSignatureRules.CurtainFigures + 2; i++)
            {
                float angle = start + i * 15f;
                int free = 0;
                Arrange(center, angle, BossSignatureRules.CurtainDistance);
                for (int s = 0; s < curtainSlots.Length; s++)
                    if (!BossSignatureStrike.Blocked(center + Vector3.up, curtainSlots[s] + Vector3.up, false)) free += s == real ? 3 : 1;
                if (free <= bestFree) continue;
                bestFree = free;
                best = angle;
            }
            return best;
        }

        /// <summary>三个身影的位置：围着圆心隔 120 度，撞墙就贴着墙站近一点。</summary>
        private void Arrange(Vector3 center, float angle, float distance)
        {
            int wall = Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask;
            for (int i = 0; i < curtainSlots.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, BossSignatureRules.CurtainAngle(angle, i), 0f) * Vector3.forward;
                RaycastHit hit;
                float d = Physics.Raycast(center + Vector3.up, dir, out hit, distance, wall, QueryTriggerInteraction.Ignore) ? Mathf.Max(1.2f, hit.distance - 0.6f) : distance;
                curtainSlots[i] = center + dir * d;
            }
        }

        private void StrikeCurtain(CharacterMainControl target, Vector3 center)
        {
            Vector3 p = target.transform.position;
            for (int i = 0; i < curtainSlots.Length; i++)
            {
                Vector3 to = center - curtainSlots[i];
                to.y = 0f;
                if (to.sqrMagnitude < 0.01f || Mathf.Abs(p.y - center.y) > 2.5f) continue;
                to.Normalize();
                if (!BossSignatureRules.ConeHits(curtainSlots[i].x, curtainSlots[i].z, to.x, to.z, BossSignatureRules.CurtainReach, BossSignatureRules.CurtainHalfAngle, p.x, p.z)) continue;
                if (!BossSignatureStrike.Ultimate(bossCharacter, BossSignatureRules.PunishShare, curtainSlots[i])) return;
                currentPackageHadAttackLanded = true;
                TrackEffect(PhantomWitchAssetManager.CreateDamageHitEffect(p + Vector3.up));
                BossSignatureStrike.Push(target, curtainSlots[i], 7f);
                return;
            }
        }
    }
}
