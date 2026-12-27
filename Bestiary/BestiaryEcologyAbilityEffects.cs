// ============================================================================
// BestiaryEcologyAbilityEffects.cs - 专属招式的另一半：打到人怎么结算、减速与加成怎么挂摘、正面减伤 / 护盾、关闭与小工具
// ============================================================================
// 与 BestiaryEcologyAbilities.cs（放招、预警、抛物、区域、扑击、伏击、每帧）同属 BestiaryEcology 的 partial，
//   2026-11-30 因单文件行数预算拆开，行为不变；文件头里的范围、公平性与还原约定见 BestiaryEcologyAbilities.cs。
// 打到谁：Tick 交来的玩家与登记的成员（联机房主再加圈里的队友），按官方 Team.IsEnemy 判敌我；伤害只经 BestiaryAbilityRules 的 DamageToPlayer / DamageFor 算、
//   只在 Hurt 里交给官方 Health.Hurt（队友是代理角色，经它的受击体转给本人）。
// 减速与加成挂在受害者 / 成员自己的 CharacterItem 上（官方运行时修饰，不进存档），到点、注销与关闭时摘掉。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryEcology
    {
        // ---------------- 结算 ----------------

        /// <summary>
        /// 攻击范围内的玩家、登记成员、巢穴招式锁定的场景角色各结算一次。返回打到几个。
        /// teammates 为 false 表示联机队友那头看不见这一下（跟着怪走的光环没有投影），不伤队友。
        /// </summary>
        private int HitArea(BestiaryAbility a, Teams team, CharacterMainControl source, BestiaryMight might, Vector3 center, float radius,
            bool dodgeable, float now, CharacterMainControl lairVictim = null, bool teammates = true)
        {
            float r2 = radius * radius;
            int hits = 0;
            CharacterMainControl p = player;
            // 房主倒下后 Tick 交来的「玩家」是队友，同样看 teammates
            if (p != null && (teammates || !Teammate(p)) && Hittable(p, team, center, r2) && HitOne(a, p, true, source, might, center, dodgeable, now)) hits++;
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember o = members[i];
                if (o == null || o.Down || o.Dormant) continue;
                CharacterMainControl c = o.Character;
                if (c == null || ReferenceEquals(c, p) || ReferenceEquals(c, source) || !c.gameObject.activeInHierarchy) continue;
                if (Hittable(c, team, center, r2) && HitOne(a, c, false, source, might, center, dodgeable, now)) hits++;
            }
            if (lairVictim != null && lairVictim != p && lairVictim != source && lairVictim.gameObject.activeInHierarchy
                && MemberOf(lairVictim) == null && (teammates || !Teammate(lairVictim)) && Hittable(lairVictim, team, center, r2)
                && HitOne(a, lairVictim, false, source, might, center, dodgeable, now)) hits++;
            if (teammates && BossRushCoop.IsHost) hits += HitTeammates(a, team, source, might, center, r2, dodgeable, now, lairVictim);
            return hits;
        }

        /// <summary>
        /// 联机房主：圈里的队友也各结算一次（上面三段只认 Tick 交来的那一位、登记成员和巢穴主锁定的目标）。
        /// 队友那头看得见这一招，靠的是建预警、放区域时投影过去（BestiaryFxTelegraph.PlayTimed / BestiaryFxField.PlayTimed）。
        /// </summary>
        private int HitTeammates(BestiaryAbility a, Teams team, CharacterMainControl source, BestiaryMight might, Vector3 center, float r2,
            bool dodgeable, float now, CharacterMainControl lairVictim)
        {
            int hits = 0;
            IReadOnlyList<BossRushCoopPlayer> all = BossRushCoop.Players;
            for (int i = 0; i < all.Count; i++)
            {
                CharacterMainControl c = all[i].Character;
                if (all[i].IsLocal || c == null || ReferenceEquals(c, player) || ReferenceEquals(c, source) || ReferenceEquals(c, lairVictim)
                    || !c.gameObject.activeInHierarchy) continue;
                if (Hittable(c, team, center, r2) && HitOne(a, c, false, source, might, center, dodgeable, now)) hits++;
            }
            return hits;
        }

        /// <summary>联机房主：把刚建的落点预警投影给队友，他们那头自己按 seconds 走完（BestiaryFxTelegraph.PlayTimed）。单机什么都不做。</summary>
        private static void ShowTelegraph(Vector3 at, float radius, BestiaryFxStyle style, float seconds)
        {
            if (BossRushCoop.IsHost) BestiaryFxTelegraph.PlayTimed(at, radius, (int)style, seconds);
        }

        /// <summary>
        /// 联机房主：把刚放下的区域投影给队友（BestiaryFxField.PlayTimed）。只投不跟着怪走的：跟着走的要逐帧位置，投不过去。
        /// 返回队友那头看不看得见；伏击痕迹（quiet）没有效果，不用投。
        /// </summary>
        private static bool ShowArea(Vector3 at, float radius, BestiaryFxStyle style, BestiaryMember follow, bool quiet, float seconds)
        {
            if (follow != null) return false;
            if (!quiet && BossRushCoop.IsHost) BestiaryFxField.PlayTimed(at, radius, (int)style, seconds);
            return true;
        }

        /// <summary>联机房主眼里的队友：别的玩家在这台机器上的代理角色。单机与客机恒为假。</summary>
        private static bool Teammate(CharacterMainControl c)
        {
            return BossRushCoop.IsHost && c != null && !c.IsMainCharacter && BossRushCoop.IsPlayer(c);
        }

        /// <summary>闪电的下一跳：离上一个最近、没劈过的敌人（主角或别的阵营的成员），ChainReach 米内。</summary>
        private CharacterMainControl NextInChain(BestiaryMember m, CharacterMainControl first, CharacterMainControl last)
        {
            CharacterMainControl best = null;
            float bestD2 = BestiaryLairRules.ChainReach * BestiaryLairRules.ChainReach;
            for (int i = -1; i < members.Count; i++)
            {
                CharacterMainControl c = i < 0 ? player : members[i] != null && !members[i].Down && !members[i].Dormant ? members[i].Character : null;
                if (c == null || ReferenceEquals(c, first) || ReferenceEquals(c, last) || c.Health == null || c.Health.IsDead
                    || !c.gameObject.activeInHierarchy || !Team.IsEnemy(m.Team, c.Team)) continue;
                float d2 = HorizontalD2(c.transform.position, last.transform.position);
                if (d2 > bestD2) continue;
                best = c;
                bestD2 = d2;
            }
            return best;
        }

        /// <summary>沉下去，赶到目标脚下再冲出来（淤泥鳗、培养舱）：落点要走得到、在巢圈里，没赶到就不结算。</summary>
        private bool Surge(BestiaryMember m, BestiaryAbility a, CharacterMainControl target, Vector3 pos, Vector3 tp, float now)
        {
            Vector3 center;
            if (!BestiaryLairs.CanTarget(m, target, false)
                || !SpawnPositionHelper.TryResolveReachableFrom(tp, pos, 0.5f, 0f, out center)
                || HorizontalD2(center, m.LairCenter) > m.LairRadius * m.LairRadius) return false;
            return StartStrike(m, a, center, a.Warn, now, false, target, true);
        }

        private static bool Hittable(CharacterMainControl c, Teams team, Vector3 center, float r2)
        {
            Health h = c.Health;
            if (h == null || h.IsDead || !Team.IsEnemy(team, c.Team)) return false;
            Vector3 at = c.transform.position;
            return HorizontalD2(at, center) <= r2 && Mathf.Abs(at.y - center.y) <= VerticalReach;
        }

        /// <summary>这个成员出手有多疼：家族倍率，加上岚染按岚潮后装备算的成数。</summary>
        private BestiaryMight MightOf(BestiaryMember m) { return new BestiaryMight(families[m.FamilyIndex].Damage, m.StormMight); }

        /// <summary>打一个人：玩家按 DamageToPlayer（固定伤害、吃护甲），怪按 DamageFor；0 的只附带状态，减速按 MergeSlow；翻滚中的躲得过可躲的招。</summary>
        private bool HitOne(BestiaryAbility a, CharacterMainControl victim, bool isPlayer, CharacterMainControl source, BestiaryMight might, Vector3 from,
            bool dodgeable, float now)
        {
            Health h = victim.Health;
            if (h == null || h.IsDead) return false;
            if (dodgeable && victim.Dashing) return false;
            // 联机队友也是玩家：伤害照打玩家的算、吃护甲。旗帜减伤读的是房主自己的存档，受击手感是房主的镜头，这两样只对本机主角。
            bool mate = Teammate(victim);
            bool local = isPlayer && !mate;
            isPlayer = isPlayer || mate;
            float damage = isPlayer ? BestiaryAbilityRules.DamageToPlayer(a, tier, might) : BestiaryAbilityRules.DamageFor(a, h.MaxHealth, tier, might.Family, false);
            if (local) damage *= BestiaryBanners.TakenScale(source);
            if (damage > 0f) Hurt(h, victim, damage, isPlayer, a, source, from);
            else if (a.Buff != BestiaryAbilityBuff.None && UnityEngine.Random.value < a.BuffChance) AddBuff(victim, a.Buff, source);
            if (local && damage > 0f) PlayerHitFeel(a, victim, source, damage * StormSurgeRules.ArmorFactor(h.BodyArmor, 0f), h.MaxHealth, from); // 6.14 打中主角那一下：轻重看过甲之后
            if (a.Slow > 0f) ApplySlow(victim, a.Slow, now + a.SlowSeconds, now);
            if (isPlayer && a.Pull != 0f) PullPlayer(a, victim, source, from);
            return true;
        }

        /// <summary>
        /// 拽 / 推玩家一下（2026-12-02：捞钩、渔灯往施放者拽，扑浪往外推）：方向按施放者位置（没有施放者按招式落点），
        /// 距离按 PullTravel，经群系武器共用的官方强制移动队列（BestiaryWeaponTraits.StartShove）走 PullSeconds 秒。
        /// </summary>
        private static void PullPlayer(BestiaryAbility a, CharacterMainControl p, CharacterMainControl source, Vector3 from)
        {
            Vector3 anchor = source != null ? source.transform.position : from;
            Vector3 to = anchor - p.transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.01f) return;
            float travel = BestiaryAbilityRules.PullTravel(a.Pull, dist);
            if (!(travel > 0f)) return;
            Vector3 dir = (a.Pull > 0f ? to : -to) / dist;
            if (Teammate(p))
            {
                // 队友的位置归他本人：交给他那台机器走。那条通道的速度随时间线性减到零（最长 1 秒），起步速度翻倍，走的距离才一样。
                float seconds = Mathf.Min(a.PullSeconds, 1f);
                if (seconds > 0f)
                    DragonKingCoopContactRuntimeModule.Push(p, dir * (2f * travel / seconds), "bestiary-pull:" + Guid.NewGuid().ToString("N"), seconds);
                return;
            }
            float now = Time.time;
            BestiaryWeaponTraits.StartShove(p, dir * (travel / a.PullSeconds), now + a.PullSeconds);
        }

        /// <summary>
        /// 算难度、按元素结算、标成效果伤害（不触发挨打型招式的连锁）。打玩家走官方护甲（穿得好就更肉，owner 2026-12-22）；
        /// 打怪是按对方生命上限的比例算的，不再过一次护甲。
        /// </summary>
        private static void Hurt(Health h, CharacterMainControl victim, float damage, bool armored, BestiaryAbility a, CharacterMainControl source, Vector3 from)
        {
            DamageInfo info = new DamageInfo(source != null ? source : null);
            info.damageValue = damage;
            info.ignoreArmor = !armored;
            info.isFromBuffOrEffect = true;
            info.fromWeaponItemID = 0;
            if (a.Element != BestiaryAbilityElement.Physics && info.elementFactors != null) info.elementFactors.Add(new ElementFactor(ElementOf(a.Element), 1f));
            if (a.Buff == BestiaryAbilityBuff.Bleed) info.bleedChance = a.BuffChance;
            else if (a.Buff != BestiaryAbilityBuff.None)
            {
                info.buff = BestiaryWards.BlocksBuff(victim, a.Buff) ? null : BuffOf(a.Buff);
                info.buffChance = info.buff != null ? a.BuffChance : 0f;
            }
            Vector3 at = victim.transform.position + Vector3.up * 0.6f;
            info.damagePoint = at;
            Vector3 normal = at - from;
            normal.y = 0f;
            info.damageNormal = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.forward;
            // 效果伤害直进 Health；复用受击体减伤，旗帜已由 HitOne 独立结算。
            if (ReceiverDamageScaling.IsArmed) ReceiverDamageScaling.Apply(victim.mainDamageReceiver, ref info);
            if (Teammate(victim))
            {
                // 队友在这台机器上只是代理角色：直进它的 Health 会被联机模组整个吞掉，经受击体才会转给他本人结算。
                DamageReceiver body = victim.mainDamageReceiver;
                if (body != null) body.Hurt(info);
                return;
            }
            h.Hurt(info);
        }

        /// <summary>
        /// 6.14 招式打中主角那一下：巢穴主（含岚化）的招走「巢穴主和 Boss 的重招打中玩家」（震屏、推开、落点留痕，落点取脚下）；
        /// 别的怪走「怪的普通招式打中玩家」，按这一下占主角生命上限的比例分轻 / 中（BestiaryHitFeel.PlayerHitTier）。
        /// </summary>
        private void PlayerHitFeel(BestiaryAbility a, CharacterMainControl p, CharacterMainControl source, float damage, float maxHealth, Vector3 from)
        {
            BestiaryMember by = source != null ? MemberOf(source) : null;
            Vector3 feet = p.transform.position;
            Vector3 dir = feet - from;
            dir.y = 0f;
            BestiaryHitMaterial material = a.Element == BestiaryAbilityElement.Electric ? BestiaryHitMaterial.Electric
                : a.Style == BestiaryFxStyle.Mud ? BestiaryHitMaterial.Mud : a.Style == BestiaryFxStyle.Frost ? BestiaryHitMaterial.Ice : BestiaryHitMaterial.Flesh;
            if (by != null && families[by.FamilyIndex].Slot == BestiarySlot.Lair)
                BestiaryHitFeel.Play(BestiaryHitScene.HeavyHitsPlayer, BestiaryHitTier.Heavy, feet, dir, material, source, p, null);
            else
                BestiaryHitFeel.Play(BestiaryHitScene.MinionHitsPlayer, BestiaryHitFeel.PlayerHitTier(damage, maxHealth), feet + Vector3.up * 0.6f, dir,
                    material, source, p, null);
        }

        private static void AddBuff(CharacterMainControl victim, BestiaryAbilityBuff buff, CharacterMainControl source)
        {
            if (BestiaryWards.BlocksBuff(victim, buff)) return;
            Duckov.Buffs.Buff prefab = buff == BestiaryAbilityBuff.Bleed ? Duckov.Utilities.GameplayDataSettings.Buffs.BleedSBuff : BuffOf(buff);
            if (prefab != null) victim.AddBuff(prefab, source != null ? source : null, 0);
        }

        private static Duckov.Buffs.Buff BuffOf(BestiaryAbilityBuff buff)
        {
            switch (buff)
            {
                case BestiaryAbilityBuff.Burn: return Duckov.Utilities.GameplayDataSettings.Buffs.Burn;
                case BestiaryAbilityBuff.Poison: return Duckov.Utilities.GameplayDataSettings.Buffs.Poison;
                case BestiaryAbilityBuff.Electric: return Duckov.Utilities.GameplayDataSettings.Buffs.Electric;
                case BestiaryAbilityBuff.Bleed: return Duckov.Utilities.GameplayDataSettings.Buffs.BleedSBuff;
            }
            return null;
        }

        private static ElementTypes ElementOf(BestiaryAbilityElement element)
        {
            switch (element)
            {
                case BestiaryAbilityElement.Fire: return ElementTypes.fire;
                case BestiaryAbilityElement.Poison: return ElementTypes.poison;
                case BestiaryAbilityElement.Electric: return ElementTypes.electricity;
            }
            return ElementTypes.physics;
        }

        // ---------------- 减速与加成 ----------------

        /// <summary>同一个人只挂一份减速：取更强的比例、更晚的截止（MergeSlow）；比例变了才摘掉重挂。池子满了不减速。</summary>
        private void ApplySlow(CharacterMainControl who, float amount, float until, float now)
        {
            if (who == null || !(amount > 0f) || BestiaryWards.Immune(who, BestiaryWard.Slow)) return;
            BestiarySlowed s = null, free = null;
            for (int i = 0; i < slows.Length; i++)
            {
                BestiarySlowed e = slows[i];
                if (ReferenceEquals(e.Who, who)) { s = e; break; }
                if (free == null && ReferenceEquals(e.Who, null)) free = e;
            }
            if (s == null)
            {
                if (free == null) return;
                s = free;
                s.Who = who;
                s.Amount = 0f;
                s.Until = 0f;
                liveSlows++;
            }
            float merged, mergedUntil;
            if (BestiaryAbilityRules.MergeSlow(s.Amount, s.Until, now, amount, until, out merged, out mergedUntil))
            {
                RuntimeStatModifierTracker.RemoveAll(s.Records, ModifierContext);
                RuntimeStatModifierTracker.TryAdd(who, StatWalk, -merged, this, s.Records, ModifierContext);
                RuntimeStatModifierTracker.TryAdd(who, StatRun, -merged, this, s.Records, ModifierContext);
                s.Amount = merged;
            }
            s.Until = mergedUntil;
        }

        private static void ClearSlow(BestiarySlowed s)
        {
            RuntimeStatModifierTracker.RemoveAll(s.Records, ModifierContext);
            s.Who = null;
            s.Amount = 0f;
            s.Until = 0f;
        }

        private static bool SameBoost(BestiaryMember m, float speed, float power)
        {
            return Mathf.Abs(m.BoostSpeed - speed) < 1e-4f && Mathf.Abs(m.BoostPower - power) < 1e-4f;
        }

        /// <summary>成员自己的移速 / 伤害加成（负的移速是蓄力定身）：同样的加成只续时长，不同的先摘掉旧的再挂。</summary>
        private void ApplyBoost(BestiaryMember m, float speed, float power, float until)
        {
            if (m.Boosted && SameBoost(m, speed, power))
            {
                if (until > m.BoostUntil) m.BoostUntil = until;
                if (until < float.MaxValue) frameMembers = true;
                return;
            }
            EndBoost(m);
            CharacterMainControl c = m.Character;
            if (c == null) return;
            if (m.BoostRecords == null) m.BoostRecords = new List<BossRushStatModifierRecord>(4);
            if (speed != 0f)
            {
                RuntimeStatModifierTracker.TryAdd(c, StatWalk, speed, this, m.BoostRecords, ModifierContext);
                RuntimeStatModifierTracker.TryAdd(c, StatRun, speed, this, m.BoostRecords, ModifierContext);
            }
            if (power > 0f)
            {
                RuntimeStatModifierTracker.TryAdd(c, StatGun, power, this, m.BoostRecords, ModifierContext);
                RuntimeStatModifierTracker.TryAdd(c, StatMelee, power, this, m.BoostRecords, ModifierContext);
            }
            m.Boosted = true;
            m.BoostSpeed = speed;
            m.BoostPower = power;
            m.BoostUntil = until;
            if (until < float.MaxValue) frameMembers = true;
        }

        private static void EndBoost(BestiaryMember m)
        {
            if (!m.Boosted) return;
            m.Boosted = false;
            m.BoostSpeed = 0f;
            m.BoostPower = 0f;
            RuntimeStatModifierTracker.RemoveAll(m.BoostRecords, ModifierContext);
        }

        // ---------------- 正面减伤 / 护盾 ----------------

        internal static void RegisterGuard(BestiaryMember m)
        {
            DamageReceiver r = m.Character != null ? m.Character.mainDamageReceiver : null;
            if (r == null || !ReferenceEquals(m.GuardReceiver, null)) return;
            ReceiverDamageScaling.Register(r, m.GuardScaler);
            m.GuardReceiver = r;
        }

        private static void UnregisterGuard(BestiaryMember m)
        {
            DamageReceiver r = m.GuardReceiver;
            m.GuardReceiver = null;
            if (!ReferenceEquals(r, null)) ReceiverDamageScaling.Unregister(r);
        }

        /// <summary>BestiaryMember 登记的减伤倍率（DamageReceiver.Hurt 前缀里调）：正面（货箱）或护盾开着时按招式倍率，挡下时闪一下。</summary>
        internal float GuardMultiplier(BestiaryMember m, DamageInfo info)
        {
            if (disposed || m.Down) return 1f;
            BestiaryAbility a = m.Ability;
            CharacterMainControl c = m.Character;
            float now = Time.time;
            // 长虫的身子多几颗受击球：同一刀碰到的后几下不算。
            if (m.LairCut != null && !(m.LairCut(info) > 0f)) return 0f;
            // 缩壳词条（机制库）与招式的正面减伤 / 护盾共用这一个登记，倍率相乘。
            float shell = ShellMultiplier(m, info, now);
            if (a == null || c == null) return shell;
            bool shieldUp = m.ShieldUntil > now;
            bool front = false;
            if (a.Kind == BestiaryAbilityKind.Guard)
            {
                Vector3 pos = c.transform.position;
                Vector3 from = info.fromCharacter != null ? info.fromCharacter.transform.position : info.damagePoint;
                Vector3 forward = FacingOf(c);
                front = BestiaryAbilityRules.InFront(forward.x, forward.z, from.x - pos.x, from.z - pos.z, a.GuardHalfAngle);
            }
            float scale = BestiaryAbilityRules.GuardScale(a, front, shieldUp);
            if (scale < 1f && now >= m.GuardFlashAt)
            {
                m.GuardFlashAt = now + BestiaryAbilityRules.GuardFlashGap;
                if (shieldUp && m.ShieldFx != null) m.ShieldFx.Hit(info.damagePoint);
                else BestiaryAbilityFx.HitPuff(info.damagePoint, a.Style);
            }
            return scale * shell;
        }

        // ---------------- 关闭 ----------------

        /// <summary>Dispose 一开始调：取消预警与抛物、收掉区域、摘掉所有减速与加成、升回模型、撤销减伤、退订玩家挨打。</summary>
        private void AbilityDispose()
        {
            for (int i = 0; i < casts.Length; i++) if (casts[i].Live) CancelCast(casts[i]);
            for (int i = 0; i < areas.Length; i++) if (areas[i].Live) RetireArea(areas[i], 0.3f);
            for (int i = 0; i < slows.Length; i++) if (!ReferenceEquals(slows[i].Who, null)) ClearSlow(slows[i]);
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                if (m == null) continue;
                try { AbilityRelease(m, false); }
                catch (Exception e) { WarnOnce("关闭招式", e); }
            }
            liveCasts = liveAreas = liveSlows = 0;
            frameMembers = false;
            UnwatchPlayer();
        }

        // ---------------- 小工具 ----------------

        /// <summary>成员的目标：官方 AI 盯着的、活着、敌对的角色（engaged）；没有就退回敌对的玩家（不算 engaged）。</summary>
        private CharacterMainControl TargetOf(BestiaryMember m, AICharacterController ai, out bool engaged)
        {
            engaged = false;
            // 巢穴主和有领队的手下只对巢圈内的目标发招。
            BestiaryMember guard = m.LairRadius > 0f ? m : m.LairLeader;
            if (guard != null)
            {
                engaged = BestiaryLairs.CanTarget(guard, guard.LairTarget, true);
                return engaged ? guard.LairTarget : null;
            }
            DamageReceiver r = ai.searchedEnemy;
            if (r != null && r.health != null)
            {
                CharacterMainControl t = r.health.TryGetCharacter();
                if (t != null && !ReferenceEquals(t, m.Character) && t.Health != null && !t.Health.IsDead && Team.IsEnemy(m.Team, t.Team))
                {
                    engaged = true;
                    return t;
                }
            }
            CharacterMainControl p = player;
            if (p != null && p.Health != null && !p.Health.IsDead && Team.IsEnemy(m.Team, p.Team)) return p;
            return null;
        }

        private BestiaryMember MemberOf(CharacterMainControl c)
        {
            for (int i = 0; i < members.Count; i++)
            {
                BestiaryMember m = members[i];
                if (m != null && ReferenceEquals(m.Character, c)) return m;
            }
            return null;
        }

        private static float HorizontalD2(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        /// <summary>从 from 指向 to 的水平单位向量；两点重合时用角色朝向。</summary>
        private static Vector3 FlatDirection(Vector3 from, Vector3 to, CharacterMainControl c)
        {
            Vector3 d = to - from;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) return d.normalized;
            return FacingOf(c);
        }

        /// <summary>角色水平朝向：官方瞄准方向，读不到用模型朝向。</summary>
        private static Vector3 FacingOf(CharacterMainControl c)
        {
            if (c == null) return Vector3.forward;
            Vector3 aim = c.CurrentAimDirection;
            aim.y = 0f;
            if (aim.sqrMagnitude > 1e-4f) return aim.normalized;
            Vector3 f = c.characterModel != null ? c.characterModel.transform.forward : c.transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }

        private void Used(BestiaryMember m, BestiaryAbility a)
        {
            abilityUses[(int)a.Kind]++;
#if BOSSRUSH_DEV
            m.DevRecordAbility(a.Kind);
#endif
            if (m.Mech != null) m.Mech.Casts++;
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "招式：" + families[m.FamilyIndex].Id + " " + a.Id);
        }

#if BOSSRUSH_DEV
        /// <summary>只读：本趟放过几种类别的招式（返回值）、一共几次（uses）。DevObserve 填快照用。</summary>
        private int DevAbilityKinds(out int uses)
        {
            int kinds = 0;
            uses = 0;
            for (int i = 1; i < abilityUses.Length; i++)
            {
                if (abilityUses[i] <= 0) continue;
                kinds++;
                uses += abilityUses[i];
            }
            return kinds;
        }

        /// <summary>只读：这一趟某一类招式放过几次（全自动验收经 BestiaryRaid.DevAbilityUses 读）。</summary>
        internal int DevAbilityUses(BestiaryAbilityKind kind)
        {
            int i = (int)kind;
            return i >= 0 && i < abilityUses.Length ? abilityUses[i] : 0;
        }

        /// <summary>只读（全自动招式用例失败时的读数）：每秒判定此刻看到的目标、交战、水平距离、冷却与忙碌状态。</summary>
        internal string DevAbilityProbe(BestiaryMember m)
        {
            if (m == null || m.Character == null) return "member_gone";
            AICharacterController ai = AiOf(m);
            if (ai == null) return "no_ai";
            bool engaged;
            CharacterMainControl t = TargetOf(m, ai, out engaged);
            float d = t == null ? -1f : Mathf.Sqrt(HorizontalD2(m.Character.transform.position, t.transform.position));
            return "target=" + (t == null ? "none" : ReferenceEquals(t, player) ? "player" : "other") + ",engaged=" + engaged
                + ",searched=" + (ai.searchedEnemy != null) + ",d_m=" + d.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                + ",ready_in_s=" + (m.AbilityReadyAt - Time.time).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
                + ",rush=" + m.RushPhase + ",shield=" + (m.ShieldUntil > 0f) + ",dormant=" + m.Dormant + ",active=" + m.Character.gameObject.activeInHierarchy;
        }
#endif
    }
}
