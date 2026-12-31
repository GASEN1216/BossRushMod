using System;
using System.Collections.Generic;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static partial class MyriadItemRuntime
    {
        private struct Flight
        {
            internal Vector3 From;
            internal int Left;
        }

        private static readonly Dictionary<Projectile,Flight> flights = new Dictionary<Projectile,Flight>(16);
        private static MyriadBead bead;
        private static ItemSetting_Gun loadedShot;
        private static MyriadCoat coat;
        private static Transform ink;
        private static float inkUntil;

        static partial void OnEquipmentChanged(int previousMask, Item previousWeapon)
        {
            if (!ReferenceEquals(held, previousWeapon))
            {
                flights.Clear();
                bead.Reset();
                loadedShot = null;
            }
            int lost = previousMask & ~equipped;
            if ((lost & Flag(BossRushItemIds.MyriadSeventhBead)) != 0)
            {
                bead.Reset();
                loadedShot = null;
            }
            if ((lost & Flag(BossRushItemIds.MyriadInkLine)) != 0) RemoveInk();
            if ((lost & Flag(BossRushItemIds.MyriadPaperCoat)) != 0) coat.Remove();
            if ((equipped & ~previousMask & Flag(BossRushItemIds.MyriadPaperCoat)) != 0) coat.Wear(Time.time);
            OtherGearChanged(previousMask, previousWeapon);
        }

        static partial void OtherGearChanged(int previousMask, Item previousWeapon);
        static partial void ClearOtherGear();

        static partial void ClearEffects()
        {
            flights.Clear();
            bead.Reset();
            loadedShot = null;
            coat.Remove();
            RemoveInk();
            ClearOtherGear();
        }

        private static void RemoveInk()
        {
            if (ink) { ink.gameObject.SetActive(false); UnityEngine.Object.Destroy(ink.gameObject); }
            ink = null;
            inkUntil = 0;
        }

        static partial void CheckInk(Vector3 muzzle, Vector3 direction, ref bool aligned);

        internal static void Shot(Projectile bullet, ref ProjectileContext context)
        {
            if (flights.Count != 0) flights.Remove(bullet); // 池化实例可能上次命中后已经还回。
            if (equipped == 0 || !player || context.realFromCharacter != player || !held ||
                context.fromWeaponItemID != held.TypeID || !context.fromGunItemSetting ||
                context.fromGunItemSetting.Item != held || player != CharacterMainControl.Main) return;
            if (Has(BossRushItemIds.MyriadSeventhBead))
            {
                loadedShot = context.fromGunItemSetting;
                if (bead.Ready)
                {
                    context.damage *= MyriadGearRules.SeventhScale;
                    context.explosionDamage *= MyriadGearRules.SeventhScale;
                }
            }
            if (Has(BossRushItemIds.MyriadPaperCoat)) coat.Combat(Time.time, false);
            if (ink && Has(BossRushItemIds.MyriadInkLine))
            {
                bool aligned = false;
                if (Time.time < inkUntil) CheckInk(bullet.transform.position, context.direction, ref aligned);
                else RemoveInk();
                if (aligned) ++context.penetrate;
            }
            if (context.fromWeaponItemID == BossRushItemIds.MyriadRoundAgain && Has(BossRushItemIds.MyriadRoundAgain))
            {
                context.traceTarget = null;
                context.traceAbility = 0;
                flights[bullet] = new Flight { From = bullet.transform.position, Left = context.penetrate };
            }
        }

        internal static bool SpendRound(ItemSetting_Gun source)
        {
            if (!ReferenceEquals(loadedShot, source)) return true;
            loadedShot = null;
            if (!Has(BossRushItemIds.MyriadSeventhBead) || !bead.Fire()) return true;
            // 第七颗珠子落位。这一枪不耗子弹又打得重，听得见才好踩着数打。
            var gun = player.GetGun();
            Vector3 muzzle = gun && gun.muzzle ? gun.muzzle.position : player.transform.position + Vector3.up;
            GearCue("B15", muzzle);
            GearSpark(false, muzzle, player.CurrentAimDirection);
            return false;
        }

        internal static void Reload(ItemAgent_Gun gun)
        {
            if (!Has(BossRushItemIds.MyriadSeventhBead) || gun.Holder != player || gun.Item != held) return;
            bead.Reset();
            loadedShot = null;
        }

        internal static void CheckFlight(Projectile p, bool dead, ref float traveled, ref Vector3 origin, TrailRenderer trail)
        {
            Flight f;
            if (flights.Count == 0 || !flights.TryGetValue(p, out f)) return;
            if (dead || p.context.penetrate != f.Left || p.context.realFromCharacter != player ||
                !Has(BossRushItemIds.MyriadRoundAgain) || !GameCamera.Instance || !GameCamera.Instance.renderCamera)
            {
                flights.Remove(p);
                return;
            }

            Camera camera = GameCamera.Instance.renderCamera;
            Vector3 now = p.transform.position;
            Vector3 from = MyriadView.ToFrame(camera, f.From);
            Vector3 to = MyriadView.ToFrame(camera, now);
            float x,y;
            if (from.z <= 0 || to.z <= 0)
            {
                flights.Remove(p);
                return;
            }
            if (!MyriadGearRules.Opposite(from.x,from.y,to.x,to.y,out x,out y))
            {
                f.From = now;
                flights[p] = f;
                return;
            }

            // 仍是官方飞行中的同一颗子弹。先撤销资格，避免回程再触发；不重调开火、扣弹、射击音效。
            flights.Remove(p);
            Vector3 at;
            if (!MyriadView.FromFrame(camera, x, y, now.y, out at)) return;
            if ((at-now).sqrMagnitude > 40000f) return;
            origin = at;
            MoveAcrossSeam(p, trail, at);
            traveled = 0;
            p.context.damage *= MyriadGearRules.ReturnScale;
            p.context.explosionDamage *= MyriadGearRules.ReturnScale;
            GearCue("E01", now);
            GearCue("E02", at);
            GearSeam(now,at);
        }

        internal static void MoveAcrossSeam(Projectile p, TrailRenderer trail, Vector3 at)
        {
            // 清空时尾迹会从当前变换重新取点，必须先过缝，避免首尾在画面中连成一条长线。
            bool emitting = trail && trail.emitting;
            if (emitting) trail.emitting = false;
            p.transform.position = at;
            if (trail)
            {
                trail.Clear();
                if (emitting) trail.emitting = true;
            }
        }
    }

    [BossRushAlwaysOn("绕梁、墨斗、算盘珠随已装备的物品生效")]
    [HarmonyPatch(typeof(Projectile), nameof(Projectile.Init), new Type[] { typeof(ProjectileContext) })]
    internal static class MyriadShotPatch
    {
        [HarmonyPrefix]
        internal static void Prefix(Projectile __instance, ref ProjectileContext _context)
        {
            MyriadItemRuntime.Shot(__instance, ref _context);
        }
    }

    [BossRushAlwaysOn("算盘珠在同一次开火的所有弹丸发出后才记一发")]
    [HarmonyPatch(typeof(ItemSetting_Gun), nameof(ItemSetting_Gun.UseABullet), new Type[] { })]
    internal static class MyriadBeadPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(ItemSetting_Gun __instance) { return MyriadItemRuntime.SpendRound(__instance); }
    }

    [BossRushAlwaysOn("成功开始换弹时清掉已佩戴算盘珠的计数")]
    [HarmonyPatch(typeof(ItemAgent_Gun), nameof(ItemAgent_Gun.BeginReload), new Type[] { })]
    internal static class MyriadReloadPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(ItemAgent_Gun __instance, bool __result)
        {
            if (__result) MyriadItemRuntime.Reload(__instance);
        }
    }

    [BossRushAlwaysOn("只有绕梁打偏而且穿过画框的子弹才能从对边回来一次")]
    [HarmonyPatch(typeof(Projectile), "UpdateMoveAndCheck", new Type[] { })]
    internal static class MyriadReturnPatch
    {
        [HarmonyPostfix]
        internal static void Postfix(Projectile __instance, bool ___dead, ref float ___traveledDistance,
            ref Vector3 ___startPoint, TrailRenderer ___trail)
        {
            MyriadItemRuntime.CheckFlight(__instance, ___dead, ref ___traveledDistance, ref ___startPoint, ___trail);
        }
    }
}
