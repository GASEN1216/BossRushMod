// 岚染武器借九只巢穴主的动作。只接原有武器循环与弹体初始化，效果伤害不能再触发武器。
using System;
using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal static partial class BestiaryWeaponTraits
    {
        private struct StormZone
        {
            internal Vector3 Point;
            internal float Radius, End, Next, Damage;
            internal int Weapon;
            internal BestiaryFxStyle Style;
            internal BestiaryFxField Field;
        }

        private struct Landing
        {
            internal int Weapon;
            internal Vector3 At, Forward;
            internal bool HitActor;
        }

        private static StormWeaponRhythm rhythm;
        private static CharacterMainControl lineOwner, hooked;
        private static float releaseAt = float.NegativeInfinity, pulledAt, pullDistance;
        private static Vector3 sniperFeet, frostForward;
        private static bool frostShot, stabbed;
        private static CA_Attack forkAttack;
        private static readonly StormZone[] zones = new StormZone[5];
        private static readonly Landing[] landings = new Landing[8];
        private static readonly GameObject[] blocks = new GameObject[StormWeaponRhythm.MaxStones];
        private static readonly float[] blockExpiry = new float[StormWeaponRhythm.MaxStones];
        private static int zoneCount, landingCount, blockNext, blockCount;
        private static int generation;
        internal static readonly int[] StormMoveUses = new int[BestiaryItemCatalog.TraitCount];

        private static void StormSwitch(CharacterMainControl main, int typeId)
        {
            if (!ReferenceEquals(lineOwner, null)) lineOwner.OnTriggerInputUpdateEvent -= TriggerState;
            if (!ReferenceEquals(forkAttack, null)) forkAttack.OnAttack -= ForkSwing;
            forkAttack = null;
            frostShot = stabbed = false;
            frostForward = Vector3.zero;
            rhythm = default(StormWeaponRhythm);
            releaseAt = float.NegativeInfinity;
            hooked = lineOwner = null;
            if (!main || !BestiaryItemCatalog.IsStormGear(typeId)) return;
            sniperFeet = main.transform.position;
            if (heldTrait == BestiaryItemCatalog.TraitPierce && main.attackAction != null)
            {
                forkAttack = main.attackAction;
                forkAttack.OnAttack += ForkSwing;
            }
            if (heldTrait == BestiaryItemCatalog.TraitPull)
            {
                lineOwner = main;
                main.OnTriggerInputUpdateEvent += TriggerState;
            }
        }

        private static void ForkSwing() { stabbed = true; }

        private static void TriggerState(bool held, bool pressed, bool released)
        {
            if (pressed) releaseAt = float.NegativeInfinity;
            if (released) releaseAt = Time.time;
        }

        // 官方弹体先 Init，再扣枪内一发。用它区分真开枪与卸下子弹，不从准星猜落点。
        internal static void WatchStormRound(Projectile shot)
        {
            if (shot == null) return;
            int weapon = shot.context.fromWeaponItemID;
            if (!BestiaryItemCatalog.IsStormGear(weapon) || BestiaryRuntimeModule.Current == null) return;
            try
            {
                var main = shot.context.fromCharacter;
                if (main == null || !ReferenceEquals(main, CharacterMainControl.Main)) return;
                var gun = main.CurrentHoldItemAgent as ItemAgent_Gun;
                if (gun == null || gun.Item == null || gun.Item.TypeID != weapon) return;
                int trait = BestiaryItemCatalog.TraitOf(weapon);
                if (trait == BestiaryItemCatalog.TraitFrost)
                {
                    if (heldGun == gun && heldTypeId == weapon)
                    {
                        // Init 已经应用过本发散布。到逐帧判定时玩家可能已转身。
                        frostShot = gun.IsInAds;
                        if (frostShot) frostForward = Flat(shot.context.direction);
                    }
                    return;
                }
                if (trait == BestiaryItemCatalog.TraitBleed)
                {
                    if (heldGun == gun && heldTypeId == weapon) rhythm.Shot(gun.BulletCount);
                    return;
                }
                if (trait == BestiaryItemCatalog.TraitPin && !StormWeaponRhythm.LastRound(gun.BulletCount)) return;
                if (trait != BestiaryItemCatalog.TraitPin && trait != BestiaryItemCatalog.TraitIgnite
                    && trait != BestiaryItemCatalog.TraitBurst) return;
                var flag = shot.GetComponent<StormRoundImpact>();
                if (flag == null) flag = shot.gameObject.AddComponent<StormRoundImpact>();
                flag.Arm(shot, generation);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Storm] 弹道登记失败 " + e.Message); }
        }

        internal static void LandStormRound(Projectile shot, int run)
        {
            if (run != generation || landingCount >= landings.Length || shot == null || !lastMain
                || !ReferenceEquals(shot.context.fromCharacter, lastMain)) return;
            bool actor = false;
            var list = shot.damagedObjects;
            if (list != null)
                for (int i = 0; i < list.Count; i++)
                    if (list[i] && list[i].GetComponent<DamageReceiver>() != null) { actor = true; break; }
            landings[landingCount++] = new Landing { Weapon = shot.context.fromWeaponItemID, At = shot.transform.position,
                Forward = shot.context.direction, HitActor = actor };
        }

        private static void StormHeld(CharacterMainControl main, float now, bool fired)
        {
            if (!BestiaryItemCatalog.IsStormGear(heldTypeId) || !main.Health || main.Health.IsDead) return;
            Vector3 at = main.transform.position;
            switch (heldTrait)
            {
                case BestiaryItemCatalog.TraitBleed:
                    if (heldGun && rhythm.Refilled(heldGun.BulletCount))
                    {
                        BestiaryFxRingWave.Launch(at, 4.5f, BestiaryFxStyle.Mud);
                        BestiaryAbilityFx.Impact(at, BestiaryFxStyle.Slam, 3.8f);
                        StormSweep(main, heldTypeId, at, Vector3.zero, 4.5f, 0f, 0f, now);
                        StormMoveUses[heldTrait]++;
                    }
                    break;
                case BestiaryItemCatalog.TraitPierce:
                    // 官方 OnAttack 每次有效挥击仅发一次，避免持续按键时错过两次动作间的空帧。
                    bool thrust = forkAttack != null ? stabbed : fired;
                    stabbed = false;
                    if (thrust && rhythm.Stab(now))
                    {
                        Vector3 dir = Flat(main.CurrentAimDirection);
                        for (int i = -1; i <= 1; i++)
                        {
                            Vector3 p = at + Quaternion.Euler(0f, i * 26f, 0f) * dir * 3.2f;
                            if (!Blocked(at, p)) BestiaryAbilityFx.Impact(p, BestiaryFxStyle.Fire, 1.3f, false);
                        }
                        StormSweep(main, heldTypeId, at, dir, 4.5f, 0f, 30f, now);
                        StormMoveUses[heldTrait]++;
                    }
                    break;
                case BestiaryItemCatalog.TraitPull:
                    if (hooked == null || now - pulledAt > StormWeaponRhythm.HookWindow
                        || !hooked.Health || hooked.Health.IsDead) { hooked = null; break; }
                    if (StormWeaponRhythm.Hoist(ImmuneToPlayerDisplacement(hooked), pullDistance, pulledAt, releaseAt, now))
                    {
                        CharacterMainControl foe = hooked;
                        hooked = null;
                        BestiaryAbilityFx.Emerge(foe.transform.position, BestiaryFxStyle.Mud);
                        BestiaryFxRingWave.Launch(foe.transform.position, 1.6f, BestiaryFxStyle.Water);
                        if (foe.movementControl != null) foe.movementControl.SetYVelocity(4.2f);
                        var slot = SlotFor(foe);
                        if (slot != null) MergeSlow(slot, 1f, now + .65f, now);
                        StormMoveUses[heldTrait]++;
                    }
                    break;
                case BestiaryItemCatalog.TraitFrost:
                    bool still = (at - sniperFeet).sqrMagnitude < .0025f && main.MoveInput.sqrMagnitude < .01f;
                    sniperFeet = at;
                    // 只接受真实的开镜弹体。卸弹也会让弹匣数变小，最后一发又可能已触发自动换弹。
                    bool round = frostShot;
                    frostShot = false;
                    if (rhythm.Aim(round || heldGun && heldGun.IsInAds && !heldGun.IsReloading(), still, round, now))
                    {
                        var forward = frostForward;
                        float reach = 15f;
                        RaycastHit hit;
                        if (Physics.Raycast(at + Vector3.up * .58f, forward, out hit, reach,
                            GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) reach = hit.distance;
                        for (float step = 1.3f; step < reach; step += 1.85f)
                            BestiaryAbilityFx.Emerge(at + forward * step, BestiaryFxStyle.Frost);
                        StormSweep(main, heldTypeId, at, forward, reach, 1.2f, 52f, now);
                        StormMoveUses[heldTrait]++;
                    }
                    break;
            }
        }

        private static Vector3 Flat(Vector3 direction)
        {
            direction.y = 0;
            return direction.sqrMagnitude > .001f ? direction.normalized : Vector3.forward;
        }

        private static bool Blocked(Vector3 from, Vector3 to)
        {
            Vector3 up = Vector3.up * .58f;
            return Physics.Linecast(from + up, to + up, GameplayDataSettings.Layers.wallLayerMask,
                QueryTriggerInteraction.Ignore);
        }

        private static void StormFrame(CharacterMainControl main, float now)
        {
            if (landingCount == 0 && zoneCount == 0 && blockCount == 0) return;
            if (!main || !main.Health || main.Health.IsDead) { ClearStorm(); return; }
            try
            {
                for (int i = 0; i < landingCount; i++) StormLanding(landings[i], main, now);
                for (int i = zoneCount - 1; i >= 0; i--)
                {
                    var zone = zones[i];
                    if (now >= zone.End)
                    {
                        if (zone.Field) zone.Field.Retire(.18f);
                        zones[i] = zones[--zoneCount];
                        zones[zoneCount] = default(StormZone);
                        continue;
                    }
                    if (now < zone.Next) continue;
                    zones[i].Next = now + .6f;
                    if (zone.Field) zone.Field.Pulse();
                    StormSweep(main, zone.Weapon, zone.Point, Vector3.zero, zone.Radius, 0, zone.Damage, now);
                }
                if (blockCount > 0)
                    for (int i = 0; i < blocks.Length; i++)
                        if (blockExpiry[i] > 0 && now >= blockExpiry[i]) DropStone(i);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Storm] 落点结算失败 " + e.Message); }
            finally { landingCount = 0; }
        }

        private static void StormLanding(Landing shot, CharacterMainControl main, float now)
        {
            int trait = BestiaryItemCatalog.TraitOf(shot.Weapon);
            if (trait == BestiaryItemCatalog.TraitPin)
            {
                Vector3 along = Vector3.Cross(Vector3.up, Flat(shot.Forward));
                BestiaryAbilityFx.Beam(shot.At - along * 3.8f, shot.At + along * 3.8f, BestiaryFxStyle.Tape);
                BestiaryFxRingWave.Launch(shot.At, 1.2f, BestiaryFxStyle.Slam);
                StormSweep(main, shot.Weapon, shot.At, along, 4f, 1.2f, 48f, now);
            }
            else
            {
                RaycastHit floor;
                if (!Physics.Raycast(shot.At + Vector3.up * .35f, Vector3.down, out floor, 2.4f,
                        GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore) || floor.normal.y < .65f) return;
                if (trait == BestiaryItemCatalog.TraitIgnite)
                {
                    if (shot.HitActor || Mathf.Abs(floor.point.y - shot.At.y) > .35f) return;
                    MakeZone(shot.Weapon, floor.point, BestiaryFxStyle.Fire, 2.2f, 3.2f, 12f, now);
                }
                else if (trait != BestiaryItemCatalog.TraitBurst || !RaiseStone(floor.point, shot.Forward, main, now)) return;
            }
            StormMoveUses[trait]++;
        }

        private static void MakeZone(int weapon, Vector3 at, BestiaryFxStyle style, float radius, float seconds, float damage, float now)
        {
            // 重叠处只刷新同类地面效果，避免射速叠乘。
            int slot = -1;
            for (int i = 0; i < zoneCount; i++)
                if (zones[i].Style == style && (zones[i].Point - at).sqrMagnitude < radius * radius) { slot = i; break; }
            if (slot < 0)
            {
                if (zoneCount < zones.Length) slot = zoneCount++;
                else
                {
                    slot = 0;
                    for (int i = 1; i < zones.Length; i++) if (zones[i].End < zones[slot].End) slot = i;
                }
            }
            if (zones[slot].Field) zones[slot].Field.Retire(.18f);
            zones[slot] = new StormZone { Point = at, Radius = radius, End = now + seconds, Weapon = weapon,
                Damage = damage, Style = style, Field = BestiaryFxField.Create(at, radius, style) };
        }

        // 复用普通武器的去重缓冲；先选目标，再走官方受击。技能伤害不触发特性。
        private static void StormSweep(CharacterMainControl main, int weapon, Vector3 origin, Vector3 axis,
            float radius, float width, float damage, float now)
        {
            int trait = BestiaryItemCatalog.TraitOf(weapon);
            Vector3 start = origin + Vector3.up * .65f;
            int n = width > .01f
                ? Physics.OverlapCapsuleNonAlloc(trait == BestiaryItemCatalog.TraitPin ? start - axis * radius : start,
                    start + axis * radius, width, overlap, GameplayDataSettings.Layers.damageReceiverLayerMask)
                : Physics.OverlapSphereNonAlloc(start, radius, overlap, GameplayDataSettings.Layers.damageReceiverLayerMask);
            int hits = 0;
            try
            {
                for (int i = 0; i < n && hits < picked.Length; i++)
                {
                    var receiver = EnemyReceiver(overlap[i], main);
                    if (!receiver || AlreadyPicked(receiver.health, hits)) continue;
                    var point = receiver.health.TryGetCharacter().transform.position;
                    if (trait == BestiaryItemCatalog.TraitPierce && Vector3.Dot(axis, Flat(point - origin)) < .77f) continue;
                    if (Blocked(origin, point)) continue;
                    picked[hits++] = receiver;
                }
                for (int i = 0; i < hits; i++)
                {
                    var r = picked[i];
                    if (!r || !r.health || r.health.IsDead) continue;
                    var foe = r.health.TryGetCharacter();
                    if (!foe) continue;
                    var point = foe.transform.position;
                    if (trait == BestiaryItemCatalog.TraitBleed)
                    {
                        if (!ImmuneToPlayerDisplacement(foe)) StartShove(foe, Flat(point - origin) * 9f, now + .22f);
                        continue;
                    }
                    if (trait == BestiaryItemCatalog.TraitFrost)
                    {
                        var slot = SlotFor(foe);
                        if (slot != null) MergeSlow(slot, BestiaryItemCatalog.ScaledSlow(.35f, IsBoss(foe)), now + 2.5f, now);
                    }
                    var info = new DamageInfo(main);
                    info.damageValue = damage;
                    info.fromWeaponItemID = weapon;
                    info.isFromBuffOrEffect = true;
                    info.damagePoint = point + Vector3.up * .65f;
                    info.damageNormal = Flat(point - origin);
                    if (trait == BestiaryItemCatalog.TraitIgnite || trait == BestiaryItemCatalog.TraitPierce)
                    {
                        info.AddElementFactor(ElementTypes.fire, 1f);
                        if (trait == BestiaryItemCatalog.TraitPierce) { info.buff = GameplayDataSettings.Buffs.Burn; info.buffChance = 1f; }
                    }
                    else if (trait == BestiaryItemCatalog.TraitMark) info.AddElementFactor(ElementTypes.poison, 1f);
                    else if (trait == BestiaryItemCatalog.TraitFrost) info.AddElementFactor(ElementTypes.ice, 1f);
                    else info.AddElementFactor(ElementTypes.physics, 1f);
                    r.Hurt(info);
                }
            }
            finally
            {
                Array.Clear(picked, 0, hits);
                Array.Clear(overlap, 0, n);
            }
        }

        // 借浮石巨像顶层石块；半掩体走现有穿透与贴靠规则，空位不足时不在角色脚下造墙。
        private static bool RaiseStone(Vector3 at, Vector3 aim, CharacterMainControl main, float now)
        {
            int wall = LayerMask.NameToLayer("Wall");
            if (wall < 0 || (main.transform.position - at).sqrMagnitude < 2.25f) return false;
            Quaternion rotation = Quaternion.LookRotation(Flat(aim));
            Vector3 center = at + Vector3.up * .54f;
            int mask = GameplayDataSettings.Layers.wallLayerMask.value | GameplayDataSettings.Layers.damageReceiverLayerMask.value;
            if (Physics.CheckBox(center, new Vector3(1.02f, .52f, .48f), rotation, mask, QueryTriggerInteraction.Collide)) return false;
            var template = BestiaryBodyAssets.Acquire(BestiaryLairRules.FloatstoneId, BestiaryBodyKind.Stack);
            GameObject root = null;
            bool installed = false;
            try
            {
                root = new GameObject("StormWeapon_Floatstone");
                root.layer = wall;
                root.transform.SetPositionAndRotation(at, rotation);
                Transform stone = Object.Instantiate(template.transform.GetChild(2), root.transform, false);
                stone.localRotation = Quaternion.identity;
                var bounds = stone.GetComponent<MeshFilter>().sharedMesh.bounds;
                Vector3 size = bounds.size;
                if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) <= .001f) return false;
                stone.localScale = new Vector3(1.84f / size.x, 1.12f / size.y, .87f / size.z);
                stone.localPosition = Vector3.up * .52f - Vector3.Scale(bounds.center, stone.localScale);
                var box = root.AddComponent<BoxCollider>();
                box.center = Vector3.up * .53f;
                box.size = new Vector3(1.74f, 1.06f, .79f);
                if (!RaidHalfCover.RegisterGroup(root.transform, new List<BoxCollider>(1) { box })) return false;
                int slot = blockNext;
                blockNext = (blockNext + 1) % blocks.Length;
                DropStone(slot);
                blocks[slot] = root;
                blockExpiry[slot] = now + 15f;
                blockCount++;
                installed = true;
                BestiaryAbilityFx.Emerge(at, BestiaryFxStyle.Slam);
                return true;
            }
            finally
            {
                if (!installed)
                {
                    if (root) Object.Destroy(root);
                    BestiaryBodyAssets.Release();
                }
            }
        }

        private static void DropStone(int i)
        {
            if (blockExpiry[i] <= 0f) return;
            if (blocks[i]) { blocks[i].SetActive(false); Object.Destroy(blocks[i]); }
            BestiaryBodyAssets.Release();
            blocks[i] = null;
            blockExpiry[i] = 0;
            blockCount--;
        }

        private static void ClearStorm()
        {
            generation++;
            StormSwitch(null, 0);
            for (int i = 0; i < zoneCount; i++) if (zones[i].Field) zones[i].Field.Retire(.1f);
            Array.Clear(zones, 0, zoneCount);
            landingCount = zoneCount = blockNext = 0;
            for (int i = 0; i < blocks.Length; i++) DropStone(i);
        }
    }

    /// <summary>官方弹体入池停用时，记录一次最后位置。复用该弹体发射其他武器不触发。</summary>
    internal sealed class StormRoundImpact : MonoBehaviour
    {
        private Projectile shot;
        private int run;
        internal void Arm(Projectile value, int token) { shot = value; run = token; }
        private void OnDisable()
        {
            Projectile old = shot;
            shot = null;
            if (old != null) BestiaryWeaponTraits.LandStormRound(old, run);
        }
    }
}
