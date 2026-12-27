// ============================================================================
// ZombieModeClassCardsRuntime.cs - 丧尸模式工兵炮台、爆破手雷与专属卡池运行时
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using Duckov.Utilities;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    [HarmonyPatch(typeof(Grenade), "Explode", new Type[0])]
    [BossRushPack(BossRushPackIds.Zombie)]
    internal static class ZombieModeGrenadeExplosionPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            var create = AccessTools.Method(typeof(ExplosionManager), nameof(ExplosionManager.CreateExplosion), new[]
            {
                typeof(Vector3), typeof(float), typeof(DamageInfo), typeof(ExplosionFxTypes), typeof(float), typeof(bool)
            });
            if (create == null) throw new MissingMethodException(nameof(ExplosionManager), nameof(ExplosionManager.CreateExplosion));

            CodeInstruction match = null;
            foreach (CodeInstruction code in codes)
            {
                if (!code.Calls(create)) continue;
                if (match != null) throw new InvalidOperationException("[ZombieMode] Grenade.Explode has multiple explosion calls");
                match = code;
            }
            if (match == null) throw new InvalidOperationException("[ZombieMode] Grenade.Explode no longer calls CreateExplosion");

            match.opcode = OpCodes.Call;
            match.operand = AccessTools.Method(typeof(ZombieModeGrenadeExplosionPatch), nameof(CreateGrenadeExplosion));
            return codes;
        }

        private static void CreateGrenadeExplosion(ExplosionManager manager, Vector3 center, float radius,
            DamageInfo damage, ExplosionFxTypes fxType, float shakeStrength, bool canHurtSelf)
        {
            float scale = ZombieModeRuntimeModule.GetZombieModeGrenadeScale(damage);
            damage.damageValue *= scale;
            // 破片扩爆只强化对敌：爆破手自己的放大雷不再伤到自己，原版雷（scale = 1）保持官方自伤规则。
            bool hurtSelf = canHurtSelf && scale <= 1.0001f;
            manager.CreateExplosion(center, radius * scale, damage, fxType, shakeStrength, hurtSelf);
        }
    }

    internal sealed partial class ZombieModeRuntimeModule
    {
        private static int[] cachedOfficialGrenadeTypeIds;
        private readonly List<ZombieModeAutoTurretRuntime> activeZombieModeTurrets =
            new List<ZombieModeAutoTurretRuntime>();
        private readonly List<ZombieModeEnemyRuntimeMarker> zombieModeTurretEnemyScratch =
            new List<ZombieModeEnemyRuntimeMarker>();

        internal static bool IsOfficialDamagingGrenadeItem(Item item)
        {
            if (item == null || item.TypeID <= 0 || item.TypeID >= BossRushItemIds.BossRushTicket)
            {
                return false;
            }

            if (item.Tags != null && (item.Tags.Contains("Quest") || item.Tags.Contains("Special")))
            {
                return false;
            }

            ItemSetting_Skill skill = item.GetComponent<ItemSetting_Skill>();
            Skill_Grenade grenade = skill != null ? skill.Skill as Skill_Grenade : null;
            return skill != null &&
                   skill.onRelease == ItemSetting_Skill.OnReleaseAction.reduceCount &&
                   grenade != null &&
                   grenade.createExplosion &&
                   grenade.damageInfo.damageValue > 0f;
        }

        private static int[] GetOfficialDamagingGrenadeTypeIds()
        {
            if (cachedOfficialGrenadeTypeIds != null && cachedOfficialGrenadeTypeIds.Length > 0)
            {
                return cachedOfficialGrenadeTypeIds;
            }

            List<int> found = new List<int>();
            try
            {
                Tag explosiveTag = null;
                if (GameplayDataSettings.Tags != null && GameplayDataSettings.Tags.AllTags != null)
                {
                    foreach (Tag t in GameplayDataSettings.Tags.AllTags)
                    {
                        if (t != null && string.Equals(t.name, "Explosive", StringComparison.OrdinalIgnoreCase))
                        {
                            explosiveTag = t;
                            break;
                        }
                    }
                }

                ItemFilter filter = new ItemFilter();
                if (explosiveTag != null)
                {
                    filter.requireTags = new Tag[] { explosiveTag };
                }
                filter.minQuality = 1;
                filter.maxQuality = 6;
                int[] candidates = ItemAssetsCollection.GetAllTypeIds(filter);
                if (candidates != null)
                {
                    for (int i = 0; i < candidates.Length; i++)
                    {
                        int id = candidates[i];
                        Item prefab = ItemAssetsCollection.GetPrefab(id);
                        if (IsOfficialDamagingGrenadeItem(prefab))
                        {
                            found.Add(id);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 扫描手雷池失败，使用默认手雷: " + e.Message);
            }

            if (found.Count == 0)
            {
                found.Add(DragonDescendantConfig.IncendiaryGrenadeTypeId);
            }

            cachedOfficialGrenadeTypeIds = found.ToArray();
            return cachedOfficialGrenadeTypeIds;
        }

        internal bool TryGiveZombieModeOfficialGrenades(int count, bool showPopup)
        {
            if (count <= 0)
            {
                return false;
            }

            int[] pool = GetOfficialDamagingGrenadeTypeIds();
            int typeId = pool[UnityEngine.Random.Range(0, pool.Length)];
            CharacterMainControl player = CharacterMainControl.Main;
            Inventory inventory = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;

            // 先合并进已有同类/手雷堆
            if (inventory != null && inventory.Content != null)
            {
                for (int i = 0; i < inventory.Content.Count; i++)
                {
                    Item existing = inventory.Content[i];
                    if (existing != null &&
                        existing.Stackable &&
                        existing.StackCount < existing.MaxStackCount &&
                        IsOfficialDamagingGrenadeItem(existing))
                    {
                        int add = Mathf.Clamp(count, 1, existing.MaxStackCount - existing.StackCount);
                        existing.StackCount += add;
                        if (showPopup && player != null)
                        {
                            player.PopText(string.Format(L10n.T("BossRush_ZombieMode_Demo_GrenadeRecharged"), add));
                        }
                        return true;
                    }
                }
            }

            int delivered = 0;
            try
            {
                Item created = ItemAssetsCollection.InstantiateSync(typeId);
                if (created != null)
                {
                    if (created.Stackable)
                    {
                        delivered = Mathf.Clamp(count, 1, Mathf.Max(1, created.MaxStackCount));
                        created.StackCount = delivered;
                    }
                    else
                    {
                        delivered = 1;
                    }

                    if (!TryDeliverZombieModeItemToPlayerOrDrop(created, "OfficialGrenade"))
                    {
                        delivered = 0;
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 发放手雷失败: " + e.Message);
                delivered = 0;
            }

            if (delivered <= 0)
            {
                AddZombieModeEarnedPurificationPoints(10 * count);
                return false;
            }

            if (showPopup && player != null)
            {
                player.PopText(string.Format(L10n.T("BossRush_ZombieMode_Demo_GrenadeRecharged"), delivered));
            }
            return true;
        }

        private float GetZombieModeExplosionScale()
        {
            return 1f + 0.25f * Mathf.Clamp(runState.OptionRuntime.DemoBlastRadiusStacks, 0, 3);
        }

        internal static float GetZombieModeGrenadeScale(DamageInfo damage)
        {
            ZombieModeRuntimeModule module = projectileSpreadOwner;
            if (module == null || !module.IsZombieModeActive || !module.IsZombieModeRunValid(module.runState.RunId) ||
                damage.fromCharacter == null ||
                damage.fromWeaponItemID <= 0 || damage.fromWeaponItemID >= BossRushItemIds.BossRushTicket ||
                damage.damageValue <= 0f)
            {
                return 1f;
            }

            bool own = damage.fromCharacter.IsMainCharacter;
            if (own && module.runState.StarterLoadout != ZombieModeStarterLoadout.Demolitionist) return 1f;
            // 联机：队友扔的雷由房主引爆，流派与层数要按扔的人查，不能看房主自己选了什么。
            float scale = own ? module.GetZombieModeExplosionScale() : module.GetCoopZombieRemoteExplosionScale(damage.fromCharacter);
            if (scale <= 1f) return 1f;
            try
            {
                return IsOfficialDamagingGrenadeItem(ItemAssetsCollection.GetPrefab(damage.fromWeaponItemID)) ? scale : 1f;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 未能核对爆炸手雷: " + e.Message);
                return 1f;
            }
        }

        private void DeployZombieModeEngineerTurretNearPlayer(int runId)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return;
            }

            PruneZombieModeDeadTurrets();
            int cap = Mathf.Clamp(runState.OptionRuntime.EngineerAutoTurretStacks, 1, 3);
            if (activeZombieModeTurrets.Count >= cap)
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return;
            }

            Vector3 forward = GetZombieModePlayerModelForward(player);
            Vector3 desired = player.transform.position + Quaternion.Euler(0f, activeZombieModeTurrets.Count * 90f, 0f) * forward * 2.2f;
            Vector3 resolved = desired;
            if (SpawnPositionHelper.TryResolveReachableFrom(desired, player.transform.position, 3.5f, 0.05f, out resolved))
            {
                desired = resolved;
            }

            GameObject turretObj = new GameObject("ZombieMode_EngineerTurret");
            turretObj.transform.position = desired;
            ZombieModeAutoTurretRuntime turret = turretObj.AddComponent<ZombieModeAutoTurretRuntime>();
            turret.Initialize(this, runId, forward);
            activeZombieModeTurrets.Add(turret);
            RegisterZombieModeRunOnlyObject(runId, ZombieModeRunOnlyObjectKind.Fortification, turretObj, turret, () =>
            {
                activeZombieModeTurrets.Remove(turret);
            });
        }

        private void PruneZombieModeDeadTurrets()
        {
            for (int i = activeZombieModeTurrets.Count - 1; i >= 0; i--)
            {
                if (activeZombieModeTurrets[i] == null)
                {
                    activeZombieModeTurrets.RemoveAt(i);
                }
            }
        }

        private void TickZombieModeClassRuntime()
        {
            ZombieModeOptionRuntimeState options = runState.OptionRuntime;
            bool isDemo = runState.StarterLoadout == ZombieModeStarterLoadout.Demolitionist;
            bool hasTurrets = options.EngineerAutoTurretStacks > 0;
            if (!isDemo && !hasTurrets)
            {
                return;
            }

            float now = GetZombieModeRuntimeNow();
            if (isDemo && runState.CombatPhase == ZombieModeCombatPhase.Combat)
            {
                if (runState.DemolitionistNextGrenadeTime <= 0f)
                {
                    runState.DemolitionistNextGrenadeTime = now + 20f;
                }
                else if (now >= runState.DemolitionistNextGrenadeTime)
                {
                    float cooldown = Mathf.Max(10f, 22f - 3f * Mathf.Min(3, options.DemoBlastRadiusStacks));
                    runState.DemolitionistNextGrenadeTime = now + cooldown;
                    TryGiveZombieModeOfficialGrenades(1, true);
                }
            }

            if (hasTurrets &&
                (runState.CombatPhase == ZombieModeCombatPhase.Combat || runState.CombatPhase == ZombieModeCombatPhase.Preparation))
            {
                PruneZombieModeDeadTurrets();
                if (activeZombieModeTurrets.Count < Mathf.Min(3, options.EngineerAutoTurretStacks) &&
                    now - options.LastTurretAutoDeployTime >= 15f)
                {
                    options.LastTurretAutoDeployTime = now;
                    DeployZombieModeEngineerTurretNearPlayer(runState.RunId);
                }
            }
        }

        private void HandleZombieModeClassHurtEffects(
            int runId,
            CharacterMainControl player,
            CharacterMainControl victim,
            ZombieModeEnemyRuntimeMarker marker,
            DamageInfo damageInfo,
            ZombieModeOptionRuntimeState options)
        {
            if (player == null || victim == null || options == null)
            {
                return;
            }

            if (options.DemoChainDetonationStacks > 0 && damageInfo.isExplosion)
            {
                float now = GetZombieModeRuntimeNow();
                if (now - options.LastDemoChainTime >= 0.35f)
                {
                    int stacks = Mathf.Min(2, options.DemoChainDetonationStacks);
                    float chance = stacks >= 2 ? 0.70f : 0.45f;
                    if (UnityEngine.Random.value <= chance)
                    {
                        options.LastDemoChainTime = now;
                        CharacterMainControl chainTarget = TryFindZombieModeNearestEnemyTarget(runId, victim, 5.5f);
                        Vector3 blastPos = chainTarget != null ? chainTarget.transform.position : victim.transform.position;
                        CreateZombieModeOptionExplosion(
                            runId,
                            blastPos,
                            2.4f,
                            Mathf.Max(18f, damageInfo.finalDamage * (0.45f + 0.15f * (stacks - 1))));
                    }
                }
            }
        }

        private void HandleZombieModeClassKillEffects(
            int runId,
            CharacterMainControl player,
            CharacterMainControl victim,
            DamageInfo damageInfo,
            ZombieModeOptionRuntimeState options)
        {
            if (player == null || victim == null || options == null)
            {
                return;
            }

            if (runState.StarterLoadout == ZombieModeStarterLoadout.Demolitionist)
            {
                runState.DemolitionistKillCounter++;
                if (runState.DemolitionistKillCounter >= 4)
                {
                    runState.DemolitionistKillCounter = 0;
                    TryGiveZombieModeOfficialGrenades(1, true);
                }
            }

            if (options.DemoMartyrBlastStacks > 0)
            {
                float now = GetZombieModeRuntimeNow();
                if (now - options.LastDemoMartyrTime >= 0.15f)
                {
                    options.LastDemoMartyrTime = now;
                    int stacks = Mathf.Min(3, options.DemoMartyrBlastStacks);
                    CreateZombieModeOptionExplosion(
                        runId,
                        victim.transform.position,
                        2.5f + 0.4f * (stacks - 1),
                        28f + 14f * (stacks - 1));
                }
            }
        }

        internal void TurretAttackEnemy(int runId, CharacterMainControl target, float damage, float slowFraction)
        {
            if (!IsZombieModeRunValid(runId) || target == null)
            {
                return;
            }

            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null)
            {
                return;
            }

            DealZombieModeEffectDamage(player, target, damage, 1f);
            if (slowFraction > 0f && TryGetZombieModeKnownEnemyMarker(target, out ZombieModeEnemyRuntimeMarker marker) && marker != null)
            {
                TryApplyZombieModeEnemyStasis(target, marker, slowFraction, 1.5f);
            }
        }

        internal CharacterMainControl FindNearestEnemyForTurret(int runId, Vector3 origin, float radius)
        {
            if (!IsZombieModeRunValid(runId))
            {
                return null;
            }

            int count = CollectZombieModeRuntimeEnemyMarkers(runId, zombieModeTurretEnemyScratch, false);
            if (count <= 0)
            {
                return null;
            }

            CharacterMainControl best = null;
            float bestSqr = radius * radius;
            for (int i = 0; i < zombieModeTurretEnemyScratch.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker marker = zombieModeTurretEnemyScratch[i];
                if (marker == null || marker.RunId != runId || marker.DeathSettled || marker.RemovedFromRuntime)
                {
                    continue;
                }

                CharacterMainControl enemy = marker.Owner != null ? marker.Owner : marker.GetComponent<CharacterMainControl>();
                if (enemy == null || enemy.Health == null || enemy.Health.CurrentHealth <= 0f)
                {
                    continue;
                }

                float sqr = (enemy.transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = enemy;
                }
            }

            zombieModeTurretEnemyScratch.Clear();
            return best;
        }
    }

    internal sealed class ZombieModeAutoTurretRuntime : MonoBehaviour
    {
        private ZombieModeRuntimeModule module;
        private int runId;
        private Vector3 facing;
        private float nextFireTime;
        private float nextPulseTime;
        private float tracerHideTime;
        private Transform barrelTransform;
        private LineRenderer beamCone;
        private LineRenderer tracerLine;

        internal void Initialize(ZombieModeRuntimeModule ownerModule, int newRunId, Vector3 initialFacing)
        {
            module = ownerModule;
            runId = newRunId;
            initialFacing.y = 0f;
            facing = initialFacing.sqrMagnitude > 0.001f ? initialFacing.normalized : Vector3.forward;
            BuildVisual();
            float now = module != null ? module.GetZombieModeRuntimeNow() : Time.unscaledTime;
            nextFireTime = now + 0.5f;
            nextPulseTime = now + 2f;
        }

        private void BuildVisual()
        {
            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "TurretBase";
            pedestal.transform.SetParent(transform, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            pedestal.transform.localScale = new Vector3(0.55f, 0.35f, 0.55f);
            Collider baseCol = pedestal.GetComponent<Collider>();
            if (baseCol != null) UnityEngine.Object.Destroy(baseCol);

            GameObject barrelPivot = new GameObject("TurretBarrel");
            barrelPivot.transform.SetParent(transform, false);
            barrelPivot.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            barrelPivot.transform.forward = facing;
            barrelTransform = barrelPivot.transform;

            GameObject barrelMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            barrelMesh.name = "BarrelMesh";
            barrelMesh.transform.SetParent(barrelTransform, false);
            barrelMesh.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            barrelMesh.transform.localScale = new Vector3(0.18f, 0.18f, 0.75f);
            Collider barrelCol = barrelMesh.GetComponent<Collider>();
            if (barrelCol != null) UnityEngine.Object.Destroy(barrelCol);

            beamCone = ArenaTrialsFx.GroundLine(transform, "TurretCone", BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 1f, 1);
            if (beamCone != null)
            {
                beamCone.positionCount = 2;
                float range = 13f;
                beamCone.widthCurve = new AnimationCurve(
                    new Keyframe(0f, 0.25f),
                    new Keyframe(1f, 2f * range * Mathf.Tan(9f * Mathf.Deg2Rad)));
                beamCone.startColor = new Color(1f, 0.72f, 0.28f, 0.22f);
                beamCone.endColor = new Color(1f, 0.72f, 0.28f, 0f);
                beamCone.SetPosition(0, transform.position + Vector3.up * 0.08f);
                beamCone.SetPosition(1, transform.position + facing * range + Vector3.up * 0.08f);
            }

            tracerLine = ArenaTrialsFx.GroundLine(transform, "TurretTracer", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.08f, 2);
            if (tracerLine != null)
            {
                tracerLine.positionCount = 2;
                tracerLine.startColor = new Color(1f, 0.90f, 0.50f, 0.9f);
                tracerLine.endColor = new Color(1f, 0.65f, 0.20f, 0.2f);
                tracerLine.enabled = false;
            }
        }

        private void Update()
        {
            if (module == null || !module.IsZombieModeRunValid(runId))
            {
                Destroy(gameObject);
                return;
            }

            if (module.IsZombieModeRuntimePaused())
            {
                return;
            }

            float now = module.GetZombieModeRuntimeNow();
            if (tracerLine != null && tracerLine.enabled && now >= tracerHideTime)
            {
                tracerLine.enabled = false;
            }

            if (module.RunState.CombatPhase != ZombieModeCombatPhase.Combat)
            {
                return;
            }

            int overclock = Mathf.Clamp(module.RunState.OptionRuntime.EngineerTurretOverclockStacks, 0, 3);
            int fortress = Mathf.Clamp(module.RunState.OptionRuntime.EngineerFortressRepairStacks, 0, 2);
            float fireInterval = 0.65f / (1f + 0.35f * overclock);

            if (now >= nextFireTime)
            {
                nextFireTime = now + fireInterval;
                CharacterMainControl target = module.FindNearestEnemyForTurret(runId, transform.position, 14f);
                if (target != null)
                {
                    Vector3 aim = target.transform.position - transform.position;
                    aim.y = 0f;
                    if (aim.sqrMagnitude > 0.001f)
                    {
                        facing = aim.normalized;
                        if (barrelTransform != null)
                        {
                            barrelTransform.forward = facing;
                        }
                        if (beamCone != null)
                        {
                            beamCone.SetPosition(0, transform.position + Vector3.up * 0.08f);
                            beamCone.SetPosition(1, transform.position + facing * 13f + Vector3.up * 0.08f);
                        }
                    }

                    float dmg = 22f + 8f * overclock;
                    module.TurretAttackEnemy(runId, target, dmg, fortress > 0 ? 0.35f : 0f);
                    if (tracerLine != null)
                    {
                        tracerLine.SetPosition(0, transform.position + Vector3.up * 0.78f);
                        tracerLine.SetPosition(1, target.transform.position + Vector3.up * 0.8f);
                        tracerLine.enabled = true;
                        tracerHideTime = now + 0.07f;
                    }
                }
            }

            if (fortress > 0 && now >= nextPulseTime)
            {
                nextPulseTime = now + 4.0f;
                CharacterMainControl player = CharacterMainControl.Main;
                if (player != null && player.Health != null && player.Health.CurrentHealth > 0f &&
                    (player.transform.position - transform.position).sqrMagnitude <= 100f)
                {
                    player.Health.AddHealth(3f * fortress);
                }
            }
        }
    }
}
