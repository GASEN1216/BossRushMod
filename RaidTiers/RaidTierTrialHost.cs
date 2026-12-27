// ============================================================================
// RaidTierTrialHost.cs - 正常出击地图的律令与战规节拍驱动
// ============================================================================
// 时间节拍代替竞技场开波/收波：
//   - Ⅰ+  每 4-6 分钟变天（Ⅺ 起加速至 2.5-3.5 分钟）；官方已有雨雪时不重复画自绘降水；
//           鸭生无常血月激活期间以血月为准、暂停变天计时；
//   - Ⅱ/Ⅷ 每次变天随切一条诅咒（Ⅷ+ 为重厄）；
//   - Ⅳ/Ⅷ 每 30-45 秒在附近落灾（Ⅷ+ 缩短间隔并概率连环叠两种）；
//   - Ⅴ/Ⅻ 精英潮：30% / 60% 小兵附着 1 条不刷身体的词缀（按玩家距离门控表现与 Tick）；
//   - Ⅶ    追猎：入图约 150 秒后一支 3 人精英小队追击猎杀（Walkable 选点 + 解除休眠 + 拉脱重定位）；
//   - Ⅸ    夜长梦多：每多待 5 分钟敌伤额外 +5%；
//   - Ⅻ    炼狱地火：玩家脚下周期冒出灼烧火圈（复用预警红环）。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.Weathers;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class RaidTierTrialHost
    {
        private const int StalkerSquadSize = 3;
        private const float StalkerSpawnDelay = 150f;
        private const float StalkerRetrySeconds = 6f;
        private const float StalkerRelocateDistance = 65f;
        private const string StalkerNamePrefix = "BossRush_RaidStalker_";
        private const string StalkerNameKey = "BossRush_RaidTierStalker";
        private const string AffixBodyNameKey = "BossRush_RaidTierAffixBody";

        private int activeTier;
        private float elapsedSeconds;
        private float nextOmenSeconds;
        private int omenCycle;
        private int stalkersSpawned;
        private int stalkerGeneration;
        private bool spawningStalkers;
        private float nextHellfireSeconds;
        private float nextStalkerSpawnTime;
        private float nextStalkerRelocateTime;

        private readonly List<CharacterMainControl> stalkers = new List<CharacterMainControl>(StalkerSquadSize);
        private readonly List<HellfirePatch> activeHellfires = new List<HellfirePatch>(4);

        private sealed class HellfirePatch
        {
            internal Vector3 Center;
            internal float Elapsed;
            internal GameObject RingGo;
            internal bool Damaged;
        }

        internal static int OvertimeSteps { get; private set; }
        internal static bool IsActive { get; private set; }

        internal void Begin(int tier, Scene raidScene, Func<bool> isLive)
        {
            Shutdown();
            activeTier = RaidTierConfig.ClampTier(tier);
            if (activeTier <= 0) return;

            IsActive = true;
            elapsedSeconds = 0f;
            omenCycle = 1;
            nextOmenSeconds = NextOmenInterval(activeTier);
            nextHellfireSeconds = activeTier >= 12 ? 12f : -1f;

            ArenaTrialProfile profile = RaidTierConfig.BuildTrialProfile(activeTier);
            // 压制标志要在 BeginRaid 首次配天气粒子之前就位，否则开局下雨时会叠出两层雨。
            ArenaTrials.RaidPrecipitationSuppressed = IsOfficialRainingOrSnowing();
            ArenaTrials.RaidSpawnBodyAsync = SpawnAffixBodyAsync;
            ArenaTrials.BeginRaid(profile, activeTier >= 6, raidScene, isLive);
        }

        internal void Shutdown()
        {
            IsActive = false;
            activeTier = 0;
            OvertimeSteps = 0;
            stalkerGeneration++;
            stalkersSpawned = 0;
            spawningStalkers = false;
            nextStalkerSpawnTime = 0f;
            nextStalkerRelocateTime = 0f;
            ArenaTrials.RaidPrecipitationSuppressed = false;
            RaidTierHud.SetAmbienceSuppressed(false);
            ArenaTrials.RaidSpawnBodyAsync = null;
            if (ArenaTrials.Active != null && ArenaTrials.Active.IsRaidMode)
            {
                ArenaTrials.End();
            }
            ClearHellfires();
            stalkers.Clear();
        }

        internal void ClearSubsceneEffects()
        {
            ClearHellfires();
            ArenaTrials trials = ArenaTrials.Active;
            if (trials != null && trials.IsRaidMode) trials.Hazards?.ClearSubsceneEffects();
        }

        /// <summary>收掉场上的地火圈。换层、收局用；联机房主倒下后 Tick 停了，也靠它收。</summary>
        internal void ClearHellfires()
        {
            for (int i = activeHellfires.Count - 1; i >= 0; i--)
            {
                DestroyHellfireVisual(activeHellfires[i]);
            }
            activeHellfires.Clear();
        }

        internal void Tick(float deltaTime, float unscaledTime, ModBehaviour owner, Func<bool> isLive)
        {
            if (!IsActive || activeTier <= 0) return;
            if (BossRushUI.IsGamePaused()) return;

            bool bloodMoon = IsRandomEventsBloodMoonActive(owner);
            ArenaTrials.RaidPrecipitationSuppressed = bloodMoon || IsOfficialRainingOrSnowing();
            RaidTierHud.SetAmbienceSuppressed(bloodMoon);

            if (deltaTime <= 0f) return;
            elapsedSeconds += deltaTime;

            if (!bloodMoon && elapsedSeconds >= nextOmenSeconds)
            {
                nextOmenSeconds = elapsedSeconds + NextOmenInterval(activeTier);
                if (ArenaTrials.Active != null && ArenaTrials.Active.IsRaidMode)
                {
                    ArenaTrials.NotifyWaveStart(omenCycle++, false);
                }
            }

            if (activeTier >= 9)
            {
                int steps = Mathf.FloorToInt(elapsedSeconds / 300f);
                if (steps != OvertimeSteps)
                {
                    OvertimeSteps = steps;
                    RaidTierEnemyScaling.ApplyOvertimeStep(activeTier, steps);
                }
            }

            if (activeTier >= 7)
            {
                TickStalkerSquad(unscaledTime, isLive);
            }

            if (activeTier >= 12)
            {
                TickHellfire(deltaTime);
            }
        }

        private static float NextOmenInterval(int tier)
        {
            if (tier >= 11) return UnityEngine.Random.Range(150f, 210f);
            return UnityEngine.Random.Range(240f, 360f);
        }

        internal static bool IsOfficialRainingOrSnowing()
        {
            try
            {
                Weather w = WeatherManager.GetWeather();
                return w == Weather.Rainy || w == Weather.Snow || w == Weather.Stormy_I || w == Weather.Stormy_II;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool IsRandomEventsBloodMoonActive(ModBehaviour owner)
        {
            try
            {
                RandomEventsRuntimeModule re = owner != null ? owner.RandomEventsRuntime : null;
                return re != null && re.Director != null && re.Director.ActiveEventId == RandomEventId.BloodMoon;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ====================================================================
        // 精英潮小兵词缀（Ⅴ 30% / Ⅻ 60%，仅挂不刷身体的词缀）
        // ====================================================================

        internal static void EnsureEscortOnRaidBearer(ArenaAffixBearer bearer)
        {
            if (bearer == null || ArenaTrials.Active == null || !ArenaTrials.Active.ForceEscort || bearer.Template == null) return;
            if (bearer.Affixes.Contains(ArenaAffix.Escort)) return;
            // Ⅵ 起「增援」是在原有词缀之上再加护卫，Ⅵ–Ⅹ 档首领因此是凶相 + 护卫两条。
            bearer.Affixes.Add(ArenaAffix.Escort);
        }

        internal static void TryApplyEliteTideToGrunt(CharacterMainControl grunt, int tier)
        {
            if (grunt == null || tier < 5 || ArenaTrials.Active == null || !ArenaTrials.Active.IsRaidMode) return;
            if (ArenaTrials.Active.Affixes == null) return;
            float chance = tier >= 12 ? 0.60f : 0.30f;
            if (UnityEngine.Random.value > chance) return;

            ArenaAffix[] pool =
            {
                ArenaAffix.Blink,
                ArenaAffix.Frenzy,
                ArenaAffix.Wraith,
                ArenaAffix.Volatile
            };
            ArenaAffix chosen = pool[UnityEngine.Random.Range(0, pool.Length)];
            ArenaTrials.Active.Affixes.AttachRaidGruntBearer(grunt, chosen);
        }

        internal static void LeashRaidBody(ArenaAffixBody body)
        {
            if (body == null || body.Body == null || body.Master == null || !body.Master.Alive) return;
            if (body.Role != ArenaAffixRole.Guard && body.Role != ArenaAffixRole.Shade) return;
            Vector3 masterPos = body.Master.Body.transform.position;
            if (ArenaTrials.FlatSqr(body.LastPosition, masterPos) <= 24f * 24f) return;
            float now = Time.unscaledTime;
            if (now < body.NextRaidLeashTime) return;
            // 成功或失败都歇 1.5 秒再看：寻路解析失败时不在每帧重算。
            body.NextRaidLeashTime = now + 1.5f;

            Vector3 resolved;
            if (SpawnPositionHelper.TryResolveReachableFrom(masterPos, masterPos, 3.5f, 0.08f, out resolved) ||
                SpawnPositionHelper.TryFindAroundPlayer(masterPos, 8, 3.2f, out resolved, 0.08f, 1.5f, 2f))
            {
                try { body.Body.SetPosition(resolved); }
                catch (Exception) { body.Body.transform.position = resolved; }
            }
        }

        internal static bool IsRaidGruntOutOfRange(ArenaAffixBearer bearer)
        {
            if (bearer == null || !bearer.IsGrunt) return false;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return false;
            return ArenaTrials.FlatSqr(player.transform.position, bearer.LastPosition) > 38f * 38f;
        }

        // ====================================================================
        // Ⅶ 追猎精英小队（入图后出现、解除距离休眠、拉脱重定位）
        // ====================================================================

        private void TickStalkerSquad(float unscaledTime, Func<bool> isLive)
        {
            // 联机时只有房主刷这支小队；客机本机刷出来的只有自己看得见
            if (!BossRushCoop.HasWorldAuthority) return;
            if (elapsedSeconds >= StalkerSpawnDelay && stalkersSpawned < StalkerSquadSize &&
                !spawningStalkers && unscaledTime >= nextStalkerSpawnTime)
            {
                nextStalkerSpawnTime = unscaledTime + StalkerRetrySeconds;
                spawningStalkers = true;
                SpawnStalkerSquadAsync(stalkerGeneration, isLive).Forget();
            }

            if (unscaledTime < nextStalkerRelocateTime) return;
            nextStalkerRelocateTime = unscaledTime + 6f;

            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead) return;
            Vector3 pPos = player.transform.position;

            for (int i = stalkers.Count - 1; i >= 0; i--)
            {
                CharacterMainControl c = stalkers[i];
                if (c == null || c.Health == null || c.Health.IsDead)
                {
                    stalkers.RemoveAt(i);
                    continue;
                }

                bool inactive = !c.gameObject.activeInHierarchy;
                if (!inactive && ArenaTrials.FlatSqr(c.transform.position, pPos) <= StalkerRelocateDistance * StalkerRelocateDistance)
                    continue;

                Vector3 spot;
                if (!SpawnPositionHelper.TryFindAroundPlayer(pPos, 10, 22f, out spot, 0.1f, 14f, 3f) ||
                    !FieldAdventureRoute.IsWalkable(pPos, spot)) continue;

                try
                {
                    if (inactive)
                    {
                        // 换层后旧父物体已停用。迁移现有队员，保留伤势与本趟名额。
                        if (!SpawnedEnemyActivationHelper.TryRestoreInactiveEnemy(c, spot)) continue;
                        AICharacterController brain = c.GetComponentInChildren<AICharacterController>(true);
                        if (brain != null) brain.SetNoticedToTarget(player.mainDamageReceiver);
                    }
                    else c.SetPosition(spot);
                }
                catch (Exception e)
                {
                    if (!inactive) c.transform.position = spot;
                    ModBehaviour.DevLog("[RaidTiers] 追猎者重定位失败: " + e.Message);
                }
            }
        }

        private async UniTaskVoid SpawnStalkerSquadAsync(int generation, Func<bool> isLive)
        {
            CharacterMainControl hunter = null;
            CharacterRandomPreset hunterPreset = null;
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                Scene scene = SceneManager.GetActiveScene();
                if (!IsStalkerSpawnCurrent(generation, scene, player, isLive)) return;

                CharacterRandomPreset source = FindAnyRaidEnemyPreset();
                if (source == null) return;

                Vector3 anchor = player.transform.position;
                Vector3 groupPos;
                if (!SpawnPositionHelper.TryFindAroundPlayer(anchor, 12, 26f, out groupPos, 0.1f, 16f, 3.5f)) return;
                if (!FieldAdventureRoute.IsWalkable(anchor, groupPos)) return;

                while (stalkersSpawned < StalkerSquadSize && IsStalkerSpawnCurrent(generation, scene, player, isLive))
                {
                    Vector3 candidate = groupPos + Quaternion.Euler(0f, stalkersSpawned * 120f, 0f) * Vector3.forward * 2.2f;
                    Vector3 pos;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(candidate, anchor, 3.5f, 0.1f, out pos))
                    {
                        pos = groupPos;
                    }

                    Vector3 facing = anchor - pos;
                    facing.y = 0f;
                    // 每个追猎者持有自己的 preset 副本：模板可能是守备队的克隆，原主死后会被销毁。
                    hunterPreset = UnityEngine.Object.Instantiate(source);
                    hunterPreset.nameKey = StalkerNameKey;
                    hunterPreset.isBoss = false;
                    hunter = await hunterPreset.CreateCharacterAsync(pos, facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward,
                        scene.buildIndex, null, false);
                    if (hunter == null || !IsStalkerSpawnCurrent(generation, scene, player, isLive)) return;
                    hunter.gameObject.AddComponent<RaidTierAffixPresetOwner>().Preset = hunterPreset;
                    hunterPreset = null;

                    if (!Team.IsEnemy(Teams.player, hunter.Team)) hunter.SetTeam(Teams.wolf);
                    AICharacterController brain = hunter.GetComponentInChildren<AICharacterController>(true);
                    if (brain == null) return;
                    brain.forceTracePlayerDistance = Mathf.Max(brain.forceTracePlayerDistance, StalkerRelocateDistance + 10f);
                    brain.SetNoticedToTarget(player.mainDamageReceiver);
                    hunter.gameObject.name = StalkerNamePrefix + stalkersSpawned;
                    hunter.gameObject.SetActive(true);
                    ShareWithTeam(hunter);
                    SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(hunter);
                    RaidTierEnemyScaling.TryScaleImmediate(hunter);
                    stalkers.Add(hunter);
                    stalkersSpawned++;
                    hunter = null;
                    await UniTask.Yield();
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 追猎小队生成失败: " + e.Message);
            }
            finally
            {
                if (hunter != null) UnityEngine.Object.Destroy(hunter.gameObject);
                if (hunterPreset != null) UnityEngine.Object.Destroy(hunterPreset);
                if (generation == stalkerGeneration) spawningStalkers = false;
            }
        }

        private bool IsStalkerSpawnCurrent(int generation, Scene scene, CharacterMainControl player, Func<bool> isLive)
        {
            return generation == stalkerGeneration && IsActive && BossRushCoop.HasWorldAuthority && (isLive == null || isLive())
                && player != null && player == CharacterMainControl.Main && player.Health != null && !player.Health.IsDead
                && scene == SceneManager.GetActiveScene() && SceneRuntimeGate.CanRunGameplayRuntimeNow(scene.name);
        }

        /// <summary>房主：把刚刷出来的单位登记给联机模组，队友那边才有它。登记失败不影响本机这一只。</summary>
        private static void ShareWithTeam(CharacterMainControl character)
        {
            if (!BossRushCoop.IsHost) return;
            try { BossRushCoop.RequestAiRegistration(character); }
            catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 登记联机单位失败: " + e.Message); }
        }

        private static CharacterRandomPreset FindAnyRaidEnemyPreset()
        {
            try
            {
                CharacterMainControl[] all = UnityEngine.Object.FindObjectsOfType<CharacterMainControl>();
                for (int i = 0; i < all.Length; i++)
                {
                    CharacterMainControl c = all[i];
                    if (c == null || c.IsMainCharacter || !Team.IsEnemy(Teams.player, c.Team)
                        || c.Health == null || c.Health.IsDead || c.name.StartsWith(StalkerNamePrefix, StringComparison.Ordinal)
                        || c.GetComponentInChildren<AICharacterController>(true) == null) continue;
                    // 模板只取本图的普通敌人（官方或本图守备队）；百兽志成员和词缀身体不当追猎者。
                    if (c.GetComponent<BestiaryMember>() != null || c.GetComponent<RaidTierAffixPresetOwner>() != null) continue;
                    CharacterRandomPreset p = c.characterPreset;
                    if (p == null || p.isBoss || p.nameKey == AffixBodyNameKey || p.nameKey == StalkerNameKey) continue;
                    return p;
                }
            }
            catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 查找普通敌人模板失败: " + e.Message); }
            return null;
        }

        // ====================================================================
        // Ⅻ 炼狱脚下地火
        // ====================================================================

        private void TickHellfire(float deltaTime)
        {
            nextHellfireSeconds -= deltaTime;
            if (nextHellfireSeconds <= 0f)
            {
                nextHellfireSeconds = UnityEngine.Random.Range(10f, 15f);
                SpawnHellfireUnderPlayer();
            }

            CharacterMainControl player = CharacterMainControl.Main;
            for (int i = activeHellfires.Count - 1; i >= 0; i--)
            {
                HellfirePatch patch = activeHellfires[i];
                patch.Elapsed += deltaTime;
                if (!patch.Damaged && patch.Elapsed >= 1.35f)
                {
                    patch.Damaged = true;
                    if (player != null && player.Health != null && !player.Health.IsDead &&
                        ArenaTrials.FlatSqr(player.transform.position, patch.Center) <= 3.1f * 3.1f)
                    {
                        float dmg = ArenaTrials.ShareOfMaxHealth(player.Health, 0.14f);
                        ArenaTrials.HurtNeutral(player.Health, dmg, patch.Center, false, ElementTypes.fire);
                    }
                }
                if (patch.Elapsed >= 2.1f)
                {
                    DestroyHellfireVisual(patch);
                    activeHellfires.RemoveAt(i);
                }
            }
        }

        private void SpawnHellfireUnderPlayer()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead) return;
            Vector3 center = player.transform.position;
            Vector3 snapped;
            if (SpawnPositionHelper.TrySampleNavMesh(center, out snapped, 0f, 2f)) center = snapped;

            GameObject ringGo = new GameObject("RaidTier_HellfireRing");
            ringGo.transform.position = center + Vector3.up * 0.08f;
            LineRenderer line = ringGo.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 49;
            line.widthMultiplier = 0.14f;
            Material mat = ZombieModeZoneVisuals.GetRingMaterial();
            if (mat != null) line.sharedMaterial = mat;
            Color fireCol = new Color(0.96f, 0.28f, 0.10f, 0.85f);
            line.startColor = fireCol;
            line.endColor = fireCol;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            const float r = 3.0f;
            for (int i = 0; i <= 48; i++)
            {
                float a = (Mathf.PI * 2f * i) / 48f;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }

            activeHellfires.Add(new HellfirePatch { Center = center, RingGo = ringGo });
        }

        private static void DestroyHellfireVisual(HellfirePatch patch)
        {
            if (patch != null && patch.RingGo != null)
            {
                try { UnityEngine.Object.Destroy(patch.RingGo); }
                catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 清理炼狱地火失败: " + e.Message); }
                patch.RingGo = null;
            }
        }

        // ====================================================================
        // 词缀身体刷出适配（无竞技场宿主时使用）
        // ====================================================================

        internal static void InjectLocalization()
        {
            LocalizationHelper.InjectLocalization(AffixBodyNameKey, L10n.T("险境侍从", "Raid Attendant"));
            LocalizationHelper.InjectLocalization(StalkerNameKey, L10n.T("险境追猎者", "Raid Stalker"));
        }

        private static async UniTask<CharacterMainControl> SpawnAffixBodyAsync(
            EnemyPresetInfo unusedPreset,
            CharacterRandomPreset template,
            Teams team,
            Vector3 position,
            Func<bool> isCurrent)
        {
            if (template == null || !IsActive || !BossRushCoop.HasWorldAuthority) return null;
            CharacterRandomPreset clone = null;
            CharacterMainControl character = null;
            try
            {
                // 官方击杀任务与岚潮读 characterPreset.nameKey，衍生单位须有独立的身份。
                clone = UnityEngine.Object.Instantiate(template);
                clone.nameKey = AffixBodyNameKey;
                clone.isBoss = false;
                clone.dropBoxOnDead = false;

                CharacterMainControl player = CharacterMainControl.Main;
                Vector3 facing = player != null ? player.transform.position - position : Vector3.forward;
                facing.y = 0f;
                int relatedScene = SceneManager.GetActiveScene().buildIndex;
                character = await clone.CreateCharacterAsync(position, facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward, relatedScene, null, false);
                if (character == null) return null;
                if (!IsActive || (isCurrent != null && !isCurrent()))
                {
                    UnityEngine.Object.Destroy(character.gameObject);
                    return null;
                }
                try
                {
                    if (character.Team != team) character.SetTeam(team);
                    if (!Team.IsEnemy(Teams.player, character.Team)) character.SetTeam(Teams.wolf);
                }
                catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 词缀身体阵营设置失败: " + e.Message); }
                character.gameObject.AddComponent<RaidTierAffixPresetOwner>().Preset = clone;
                clone = null;
                RaidTierEnemyScaling.TryScaleImmediate(character, attachAffixes: false);
                character.gameObject.SetActive(true);
                ShareWithTeam(character);
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(character);
                return character;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[RaidTiers] 词缀身体刷出失败: " + e.Message);
                if (character != null && character.gameObject != null) UnityEngine.Object.Destroy(character.gameObject);
                return null;
            }
            finally
            {
                if (clone != null) UnityEngine.Object.Destroy(clone);
            }
        }
    }

    internal sealed class RaidTierAffixPresetOwner : MonoBehaviour
    {
        internal CharacterRandomPreset Preset;

        private void OnDestroy()
        {
            if (Preset != null) Destroy(Preset);
            Preset = null;
        }
    }
}
