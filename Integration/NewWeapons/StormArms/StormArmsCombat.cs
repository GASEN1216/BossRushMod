// ============================================================================
// StormArmsCombat.cs - 四把武器额外那一下：打谁、多疼、推去哪、把子弹吹去哪
// ============================================================================
// 数值取开枪那一刻的（换了枪也照出手那把算），护甲照吃，不爆头；标成效果伤害，不会再触发别的武器特性。
// 推拉走百兽志那条（BestiaryWeaponTraits.StartShove）：Boss 照挨打，推不动也拽不动。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>一个池对象只挂一次，停用时把它的最终位置交给这一发的演出。</summary>
    internal sealed class StormArmsProjectileEnd : MonoBehaviour
    {
        private Action<Transform> onRelease;

        internal static StormArmsProjectileEnd Watch(Projectile bullet, Action<Transform> release)
        {
            var end = bullet.GetComponent<StormArmsProjectileEnd>();
            if (end == null) end = bullet.gameObject.AddComponent<StormArmsProjectileEnd>();
            end.onRelease = release;
            return end;
        }

        internal void Forget(Action<Transform> release)
        {
            if (onRelease == release) onRelease = null;
        }

        private void OnDisable()
        {
            Action<Transform> release = onRelease;
            onRelease = null;
            if (release != null) release(transform);
        }
    }

    /// <summary>出手那一刻的一发。</summary>
    internal struct StormArmsShot
    {
        internal int Weapon;
        internal float Damage, Zombie, Piercing;

        internal static StormArmsShot Of(ItemAgent_Gun gun)
        {
            return new StormArmsShot
            {
                Weapon = gun.Item.TypeID,
                Damage = gun.Damage * gun.BulletDamageMultiplier * gun.CharacterDamageMultiplier,
                Zombie = gun.DamageFactorToZombie,
                Piercing = gun.ArmorPiercing + gun.BulletArmorPiercingGain
            };
        }

        internal static StormArmsShot Of(ItemAgent_MeleeWeapon blade)
        {
            return new StormArmsShot
            {
                Weapon = blade.Item.TypeID,
                Damage = blade.Damage * blade.CharacterDamageMultiplier,
                Zombie = blade.DamageFactorToZombie,
                Piercing = blade.ArmorPiercing
            };
        }
    }

    /// <summary>圈到的一个：受击体、是谁（箱子之类没有人）、在哪。</summary>
    internal struct StormArmsTarget
    {
        internal DamageReceiver Receiver;
        internal CharacterMainControl Who;
        internal Vector3 At, Middle;
        internal int Id;
    }

    internal static class StormArmsCombat
    {
        private const int Most = 48;
        private static readonly Collider[] Near = new Collider[192];
        private static readonly HashSet<int> Seen = new HashSet<int>();

        /// <summary>以 center 为心 radius 米内能打的，一个只算一次；list 会先清空。</summary>
        internal static void Around(CharacterMainControl player, Vector3 center, float radius, List<StormArmsTarget> list)
        {
            list.Clear();
            Seen.Clear();
            int n = Physics.OverlapSphereNonAlloc(center + Vector3.up, radius + 0.8f, Near, FenHuangHalberdRuntime.DamageReceiverLayerMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n && list.Count < Most; i++)
            {
                Collider c = Near[i];
                DamageReceiver receiver = FenHuangHalberdRuntime.TryGetDamageReceiver(c);
                if (!ZheyueCombat.Alive(receiver) || !Team.IsEnemy(player.Team, receiver.Team)) continue;
                CharacterMainControl who = receiver.useSimpleHealth ? null : receiver.health.TryGetCharacter();
                if (who == player) continue;
                int id = receiver.useSimpleHealth ? receiver.simpleHealth.GetInstanceID() : receiver.health.GetInstanceID();
                if (!Seen.Add(id)) continue;
                Bounds box = c.bounds;
                Vector3 at = who != null ? who.transform.position : new Vector3(box.center.x, box.min.y, box.center.z);
                // 大个子的脚和身体不在一处：离它最近的那块身体算数
                Vector3 close = box.ClosestPoint(center + Vector3.up);
                if (Flat(close - center).sqrMagnitude < Flat(at - center).sqrMagnitude) at = new Vector3(close.x, at.y, close.z);
                list.Add(new StormArmsTarget { Receiver = receiver, Who = who, At = at, Middle = box.center, Id = id });
            }
            Array.Clear(Near, 0, n);
        }

        internal static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        internal static bool Walled(Vector3 from, Vector3 to)
        {
            int mask = FenHuangHalberdRuntime.WallLayerMask;
            return mask != 0 && Physics.Linecast(from + Vector3.up * 1.1f, to, mask, QueryTriggerInteraction.Ignore);
        }

        internal static bool Hurt(CharacterMainControl player, StormArmsShot shot, StormArmsTarget target, float share, Vector3 from)
        {
            if (!ZheyueCombat.Alive(target.Receiver)) return false;
            Vector3 push = Flat(target.Middle - from);
            DamageInfo info = new DamageInfo(player);
            info.damageValue = shot.Damage * share;
            info.damageFactorToZombie = shot.Zombie;
            info.armorPiercing = shot.Piercing;
            info.isFromBuffOrEffect = true;
            info.fromWeaponItemID = shot.Weapon;
            info.damagePoint = target.Middle;
            info.damageNormal = push.sqrMagnitude > 1e-4f ? -push.normalized : Vector3.up;
            info.elementFactors.Add(new ElementFactor(ElementTypes.physics, 1f));
            return target.Receiver.Hurt(info);
        }

        /// <summary>推不推得动：Boss 和不是人的都不动。</summary>
        internal static bool Light(StormArmsTarget target)
        {
            return target.Who != null && target.Who.Health != null && !target.Who.Health.IsDead && !BestiaryWeaponTraits.IsBoss(target.Who);
        }

        internal static void Shove(StormArmsTarget target, Vector3 velocity, float seconds)
        {
            // 至少撑到下一帧：帧率低的时候不然还没推就过期了
            if (Light(target)) BestiaryWeaponTraits.StartShove(target.Who, velocity, Time.time + Mathf.Max(seconds, Time.deltaTime * 1.6f));
        }

        // ---------------- 子弹 ----------------

        /// <summary>把 at 身边 radius 米内、朝 dir 左右 half 度里的敌方子弹吹偏。返回吹偏了几颗。</summary>
        internal static int Blow(CharacterMainControl player, Vector3 at, float radius, Vector3 dir, float half, Action<Vector3, Vector3> each)
        {
            LevelManager level = LevelManager.Instance;
            Transform pool = level != null && level.BulletPool != null ? level.BulletPool.transform : null;
            if (pool == null) return 0;
            int blown = 0;
            for (int i = 0; i < pool.childCount; i++)
            {
                Transform t = pool.GetChild(i);
                if (!t.gameObject.activeSelf) continue;
                Vector3 to = Flat(t.position - at);
                if (to.sqrMagnitude > radius * radius || half < 179f && Vector3.Angle(dir, to) > half && to.sqrMagnitude > 0.5f) continue;
                Projectile p = t.GetComponent<Projectile>();
                if (p == null || !Team.IsEnemy(player.Team, p.context.team)) continue;
                ProjectileContext c = p.context;
                Vector3 old = c.direction;
                // 已经往外飞的（擦着过去的、刚吹过的）不管
                if (Vector3.Dot(Flat(old), -to) < 0f) continue;
                float side = Vector3.Cross(Flat(old), -to).y > 0f ? -1f : 1f;
                c.direction = (Quaternion.Euler(0f, side * UnityEngine.Random.Range(62f, 96f), 0f) * old + Vector3.up * 0.12f).normalized;
                c.traceTarget = null;
                c.firstFrameCheck = false;
                c.distance = Mathf.Min(c.distance, 14f);
                t.rotation = Quaternion.LookRotation(c.direction);
                p.Init(c);
                blown++;
                if (each != null && blown <= 6) each(t.position, c.direction);
            }
            return blown;
        }

        internal static void ResetStaticCaches()
        {
            Array.Clear(Near, 0, Near.Length);
            Seen.Clear();
        }
    }
}
