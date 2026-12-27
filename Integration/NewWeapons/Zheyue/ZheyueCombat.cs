// ============================================================================
// ZheyueCombat.cs - 折月的伤害、击退与停顿
// ============================================================================
// 左键照常吃暴击；飞的每一刀和最后碎开都不吃（暴击率写 0，官方按概率重掷，不会中）。
// 停顿分两种：快刀只让挨打的那只停一下，人照样飞；重劈和碎裂才停全场（官方子弹时间，暂停与拍照会正确盖过它）。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal enum ZheyueCut { Dash, Quick, Heavy, Shatter }

    /// <summary>出手那一刻的剑：飞完以后换了枪，碎开那一下也照这把算。</summary>
    internal struct ZheyueEdge
    {
        internal float Damage, ZombieFactor, Piercing, CritRate, CritFactor;

        internal static bool Take(CharacterMainControl player, out ZheyueEdge edge)
        {
            edge = default(ZheyueEdge);
            ItemAgent_MeleeWeapon melee = player != null ? player.GetMeleeWeapon() : null;
            if (melee == null || melee.Item == null || melee.Item.TypeID != ZheyueConfig.TypeId) return false;
            edge.Damage = melee.Damage * melee.CharacterDamageMultiplier;
            edge.ZombieFactor = melee.DamageFactorToZombie;
            edge.Piercing = melee.ArmorPiercing;
            edge.CritRate = melee.CritRate * (1f + melee.CharacterCritRateGain);
            edge.CritFactor = melee.CritDamageFactor * (1f + melee.CharacterCritDamageGain);
            return true;
        }
    }

    internal static class ZheyueCombat
    {
        private struct Knock { internal CharacterMainControl Target; internal Vector3 Velocity; internal float Until; }

        private static readonly Collider[] Near = new Collider[160];
        private static readonly List<Knock> Knocks = new List<Knock>(24);

        /// <summary>
        /// 从 a 划到 b：两侧 reach 以内、中间没有墙的敌人各挨一下。struck 记这一刀打过谁（同一只不重复挨），
        /// landed 把挨过的都记下来，给最后碎开用。返回这一段新打中几只。
        /// </summary>
        internal static int Sweep(CharacterMainControl player, ZheyueEdge edge, ZheyueCut cut, float multiplier, Vector3 a, Vector3 b, float reach,
            HashSet<int> struck, List<DamageReceiver> landed)
        {
            Vector3 way = b - a;
            way.y = 0f;
            Vector3 dir = way.sqrMagnitude > 1e-5f ? way.normalized : player.CurrentAimDirection;
            Vector3 middle = (a + b) * 0.5f + Vector3.up;
            int count = Physics.OverlapSphereNonAlloc(middle, way.magnitude * 0.5f + reach + 0.6f, Near, FenHuangHalberdRuntime.DamageReceiverLayerMask, QueryTriggerInteraction.Collide);
            int hits = 0;
            for (int i = 0; i < count; i++)
            {
                Collider c = Near[i];
                Near[i] = null;
                DamageReceiver receiver = Target(player, c);
                if (receiver == null) continue;
                int id = IdOf(receiver);
                if (struck != null && struck.Contains(id)) continue;
                CharacterMainControl victim = VictimOf(receiver);
                if (cut == ZheyueCut.Dash && victim != null && victim.Dashing) continue;
                Bounds box = c.bounds;
                Vector3 beside = Beside(a, b, box.center), edgeOf = box.ClosestPoint(beside + Vector3.up);
                if (box.min.y > beside.y + 3.2f || box.max.y < beside.y - 1f) continue;
                Vector3 off = edgeOf - beside;
                off.y = 0f;
                if (off.magnitude > reach || Walled(beside, box.center)) continue;
                if (struck != null) struck.Add(id);
                Vector3 at = Vector3.Lerp(edgeOf, box.center, 0.35f);
                if (!Hurt(player, edge, receiver, multiplier, cut == ZheyueCut.Dash, at, -dir)) continue;
                hits++;
                if (landed != null && !landed.Contains(receiver)) landed.Add(receiver);
                Feel(player, victim, cut, at, dir, hits);
            }
            return hits;
        }

        /// <summary>折痕碎开：爆心里的全额，这一趟飞的时候砍中过、但站在外面的一半。</summary>
        internal static int Shatter(CharacterMainControl player, ZheyueEdge edge, Vector3 center, List<DamageReceiver> landed, HashSet<int> struck)
        {
            struck.Clear();
            int hits = 0;
            int count = Physics.OverlapSphereNonAlloc(center + Vector3.up, ZheyueConfig.ShatterRadius + 1f, Near, FenHuangHalberdRuntime.DamageReceiverLayerMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider c = Near[i];
                Near[i] = null;
                DamageReceiver receiver = Target(player, c);
                if (receiver == null || struck.Contains(IdOf(receiver))) continue;
                Bounds box = c.bounds;
                Vector3 off = box.ClosestPoint(center + Vector3.up) - center;
                if (Mathf.Abs(off.y) > 3.5f) continue;
                off.y = 0f;
                // 没被这一趟砍中过、又隔着墙的不算
                if (off.magnitude > ZheyueConfig.ShatterRadius || !landed.Contains(receiver) && Walled(center, box.center)) continue;
                struck.Add(IdOf(receiver));
                if (Burst(player, edge, receiver, true, box.center, center, hits)) hits++;
            }
            for (int i = 0; i < landed.Count; i++)
            {
                DamageReceiver receiver = landed[i];
                if (!Alive(receiver) || struck.Contains(IdOf(receiver))) continue;
                struck.Add(IdOf(receiver));
                if (Burst(player, edge, receiver, false, receiver.transform.position, center, hits)) hits++;
            }
            return hits;
        }

        private static bool Burst(CharacterMainControl player, ZheyueEdge edge, DamageReceiver receiver, bool inside, Vector3 at, Vector3 center, int index)
        {
            Vector3 away = at - center;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : player.CurrentAimDirection;
            if (!Hurt(player, edge, receiver, ZheyueRules.ShatterMultiplier(inside), false, at, -away)) return false;
            Feel(player, VictimOf(receiver), ZheyueCut.Shatter, at, away, index + 1);
            return true;
        }

        // ---------------- 打谁 ----------------

        private static DamageReceiver Target(CharacterMainControl player, Collider c)
        {
            if (c == null) return null;
            DamageReceiver receiver = FenHuangHalberdRuntime.TryGetDamageReceiver(c);
            if (!Alive(receiver) || !Team.IsEnemy(player.Team, receiver.Team)) return null;
            return VictimOf(receiver) == player ? null : receiver;
        }

        internal static bool Alive(DamageReceiver receiver)
        {
            if (receiver == null) return false;
            return receiver.useSimpleHealth ? receiver.simpleHealth != null && receiver.simpleHealth.HealthValue > 0f : receiver.health != null && !receiver.health.IsDead;
        }

        private static int IdOf(DamageReceiver receiver)
        {
            return receiver.useSimpleHealth ? receiver.simpleHealth.GetInstanceID() : receiver.health.GetInstanceID();
        }

        private static CharacterMainControl VictimOf(DamageReceiver receiver)
        {
            return receiver.useSimpleHealth || receiver.health == null ? null : receiver.health.TryGetCharacter();
        }

        /// <summary>挨打的里面血最厚的那只：重劈和碎裂都围着它演。</summary>
        internal static DamageReceiver Toughest(List<DamageReceiver> landed, HashSet<int> among)
        {
            DamageReceiver best = null;
            float most = -1f;
            for (int i = 0; i < landed.Count; i++)
            {
                DamageReceiver receiver = landed[i];
                if (receiver == null || among != null && !among.Contains(IdOf(receiver))) continue;
                float max = receiver.useSimpleHealth ? 1f : receiver.health.MaxHealth;
                if (max <= most) continue;
                most = max;
                best = receiver;
            }
            return best;
        }

        private static Vector3 Beside(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 way = b - a, flat = new Vector3(way.x, 0f, way.z), to = new Vector3(p.x - a.x, 0f, p.z - a.z);
            float length = flat.sqrMagnitude;
            return length < 1e-5f ? a : a + way * Mathf.Clamp01(Vector3.Dot(to, flat) / length);
        }

        private static bool Walled(Vector3 from, Vector3 to)
        {
            int mask = FenHuangHalberdRuntime.WallLayerMask;
            return mask != 0 && Physics.Linecast(from + Vector3.up * 1.1f, to, mask, QueryTriggerInteraction.Ignore);
        }

        private static bool Hurt(CharacterMainControl player, ZheyueEdge edge, DamageReceiver receiver, float multiplier, bool canCrit, Vector3 at, Vector3 normal)
        {
            bool simple = receiver.useSimpleHealth;
            Health health = receiver.health;
            HealthSimpleBase prop = receiver.simpleHealth;
            float before = simple ? prop.HealthValue : health.CurrentHealth;
            DamageInfo info = new DamageInfo(player);
            info.damageValue = edge.Damage * multiplier;
            info.damageFactorToZombie = edge.ZombieFactor;
            info.armorPiercing = edge.Piercing;
            info.critRate = canCrit ? edge.CritRate : 0f;
            info.critDamageFactor = edge.CritFactor;
            info.crit = -1;
            info.damagePoint = at;
            info.damageNormal = normal;
            info.fromWeaponItemID = ZheyueConfig.TypeId;
            info.fromCharacter = player;
            info.elementFactors.Add(new ElementFactor(ElementTypes.physics, 1f));
            if (!receiver.Hurt(info)) return false;
            if (!simple && health == null) return false;
            // 无敌、免疫的那种只是把请求收下了：真掉了血才算砍中。
            // 联机客机例外：敌人的血由房主结算，这一下只是报上去，本机当场看不到掉血（联机模组 1.4 起如此），收下就算砍中；
            // 不然客机拿着折月每一刀都算砍空，没有手感，也攒不出折痕。
            if (!BossRushCoop.IsClient && (simple ? prop != null && prop.HealthValue >= before : health.CurrentHealth >= before)) return false;
            if (!simple)
            {
                try { receiver.AddBuff(GameplayDataSettings.Buffs.Pain, player); } catch { /* 没有疼痛效果的目标 */ }
            }
            return true;
        }

        // ---------------- 手感 ----------------

        private static void Feel(CharacterMainControl player, CharacterMainControl victim, ZheyueCut cut, Vector3 at, Vector3 dir, int index)
        {
            try
            {
                if (index <= ZheyueConfig.MaxHitFx) ZheyueDragonFx.Contact(at, dir, cut);
                if (index == 1) ZheyueSound.Contact(cut);
                if (victim == null) return;
                if (cut == ZheyueCut.Dash || cut == ZheyueCut.Quick) BestiaryHitFeel.Freeze(victim, ZheyueConfig.HitStopVictim);
                float push = cut == ZheyueCut.Dash ? ZheyueConfig.DashKnock : cut == ZheyueCut.Heavy ? ZheyueConfig.HeavyKnock : cut == ZheyueCut.Shatter ? ZheyueConfig.ShatterKnock : 0f;
                // 快刀不推人：推开了，后面几刀就砍空
                if (push > 0f) Push(victim, dir * push);
            }
            catch (Exception e) { ModBehaviour.DevLog(ZheyueConfig.LogPrefix + "[WARNING] 命中表现: " + e.Message); }
        }

        internal static void Stop(float seconds)
        {
            try { GameManager.TimeScaleManager.EnterBulletTime(seconds); }
            catch (Exception e) { ModBehaviour.DevLog(ZheyueConfig.LogPrefix + "[WARNING] 停顿: " + e.Message); }
        }

        internal static void Shake(Vector3 dir, float strength, bool heavy)
        {
            try
            {
                CameraShaker.Shake(dir * strength + Vector3.up * strength * 0.2f, heavy ? CameraShaker.CameraShakeTypes.explosion : CameraShaker.CameraShakeTypes.meleeAttackHit);
            }
            catch { /* 相机还没就绪 */ }
        }

        private static void Push(CharacterMainControl victim, Vector3 velocity)
        {
            if (Knocks.Count >= 24 || victim.Health == null) return;
            // 巢穴主一律不吃击退（owner 2026-12-25 定，CR-2026-12-25-KB01）：它自己的移动每帧都写官方那一份强制速度，推不推得动原先看每帧的先后
            if (BestiaryWeaponTraits.IsLairLord(victim)) return;
            // 血厚的只吃三成，不把 Boss 推着走
            if (victim.Health.MaxHealth > 900f) velocity *= 0.3f;
            velocity.y = 0f;
            // 联机客机：击退交给房主推（独立联机版）
            if (CoopEnemyShove.Relay(victim, velocity, ZheyueConfig.KnockSeconds, true)) return;
            Knocks.Add(new Knock { Target = victim, Velocity = velocity, Until = Time.time + ZheyueConfig.KnockSeconds });
        }

        /// <summary>每帧把还在退的推一把；没有就立刻返回。</summary>
        internal static void Tick()
        {
            for (int i = Knocks.Count - 1; i >= 0; i--)
            {
                Knock k = Knocks[i];
                float left = (k.Until - Time.time) / ZheyueConfig.KnockSeconds;
                if (left <= 0f || k.Target == null || k.Target.Health == null || k.Target.Health.IsDead) { Knocks.RemoveAt(i); continue; }
                k.Target.SetForceMoveVelocity(k.Velocity * Mathf.Clamp01(left));
            }
        }

        internal static void ResetStaticCaches()
        {
            Knocks.Clear();
            Array.Clear(Near, 0, Near.Length);
        }
    }
}
