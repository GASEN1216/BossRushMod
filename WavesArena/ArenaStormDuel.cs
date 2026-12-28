using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>仅构造单首领出征的本局副本，不污染阵营战、无间和丧尸共用的筛选缓存。</summary>
    internal static class ArenaStormDuel
    {
        internal static List<EnemyPresetInfo> Unlocked()
        {
            return Candidates(StormSurgeState.AfterFlip ? StormEnvoyHost.Beaten() : 0);
        }

        internal static List<EnemyPresetInfo> Candidates(int beaten)
        {
            var found = new List<EnemyPresetInfo>();
            for (int i = 0; i < 4; i++)
            {
                if ((beaten & (1 << i)) == 0) continue;
                StormEnvoyDen den = i == 3 ? null : StormEnvoyHost.DenOf((StormEnvoyKind)i);
                found.Add(new EnemyPresetInfo
                {
                    name = den == null ? StormLordHost.NameKey : den.NameKey,
                    displayName = den == null ? StormLordHost.DisplayName : L10n.T(den.NameCN, den.NameEN),
                    team = (int)Teams.wolf, baseHealth = den == null ? StormLordRules.Health : StormEnvoyRules.Health,
                    baseDamage = 20f, healthMultiplier = 1f, damageMultiplier = 1f, expReward = 400
                });
            }
            return found;
        }

        internal static List<EnemyPresetInfo> Include(List<EnemyPresetInfo> filtered, List<EnemyPresetInfo> extra)
        {
            if (filtered == null || extra == null || extra.Count == 0) return filtered;
            var result = new List<EnemyPresetInfo>(filtered);
            foreach (EnemyPresetInfo preset in extra)
            {
                if (result.Exists(p => p != null && p.name == preset.name)) continue;
                int first = Mathf.Min(result.Count, 20);
                result.Insert(UnityEngine.Random.Range(first, result.Count + 1), preset);
            }
            return result;
        }

        internal static bool Handles(EnemyPresetInfo preset)
        {
            return preset != null && StormEnvoyHost.OwnKey(preset.name);
        }

        internal static async UniTask<CharacterMainControl> SpawnAsync(ModBehaviour owner, EnemyPresetInfo preset,
            Vector3 position, Func<bool> live)
        {
            int scene = SceneManager.GetActiveScene().handle;
            ArenaExpeditionRun run = ArenaExpeditionState.Current;
            bool Current() => owner != null && !owner.IsModeDActive && run != null && run.Order.Lineup == ArenaExpeditionLineup.Single
                && run == ArenaExpeditionState.Current && !SceneLoader.IsSceneLoading && CharacterMainControl.Main != null
                && scene == SceneManager.GetActiveScene().handle && (live == null || live());
            if (!Current()) return null;
            GameObject controller = null;
            GameObject stage = null;
            bool registered = false;
            try
            {
                CharacterMainControl boss;
                StormEnvoy envoy = null;
                if (preset.name == StormLordHost.NameKey)
                {
                    stage = new GameObject("BossRush_ArenaLordStandby");
                    stage.transform.position = position;
                    StormLord lord = await StormLordHost.SpawnAsync(stage.transform, Current);
                    if (lord == null) return null;
                    controller = lord.gameObject;
                    boss = lord.Boss;
                }
                else
                {
                    StormEnvoyDen den = null;
                    for (int i = 0; i < 3; i++)
                    {
                        StormEnvoyDen candidate = StormEnvoyHost.DenOf((StormEnvoyKind)i);
                        if (candidate.NameKey == preset.name) den = candidate;
                    }
                    if (den == null) return null;
                    Vector3 delta = CharacterMainControl.Main.transform.position - position;
                    envoy = await StormEnvoyHost.SpawnAsync(den, position, Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, Current, owner);
                    if (envoy == null) return null;
                    envoy.ArenaSummoned = true;
                    controller = envoy.gameObject;
                    boss = envoy.Boss;
                }
                if (!Current() || boss == null || controller == null) return null;
                var lease = controller.AddComponent<ArenaStormLease>();
                try { lease.Bind(owner, boss, envoy); }
                catch (Exception e)
                {
                    // 机关加载失败不能令整波首领消失，仍可打弱点断招。
                    lease.DisableBrake();
                    Debug.LogWarning("[BossRush] 断风闸加载失败 " + e.Message);
                }
                owner.RegisterArenaWaveBossFromContent(boss);
                registered = true;
                return boss;
            }
            finally
            {
                if (stage != null) UnityEngine.Object.Destroy(stage);
                if (!registered && controller != null) UnityEngine.Object.Destroy(controller);
            }
        }
    }

    /// <summary>与本波演出共生。断招只在 Knock 确认成功后消耗，必杀期间不能浪费机关。</summary>
    internal sealed class ArenaStormLease : MonoBehaviour
    {
        private ModBehaviour owner;
        private CharacterMainControl boss;
        private StormEnvoy target;
        private GameObject tripod;
        private const string Model = MoonwatchModels.Folder + "mw_ir_tripod_emitter.brcm";

        internal void Bind(ModBehaviour host, CharacterMainControl character, StormEnvoy envoy)
        {
            owner = host;
            boss = character;
            target = envoy;
            if (target == null) return;
            Vector3 feet = CharacterMainControl.Main.transform.position;
            Vector3 forward = StormBossActor.Flat(target.Home - feet).normalized;
            if (forward == Vector3.zero) forward = Vector3.forward;
            Vector3 at = feet;
            for (int i = 0; i < 8; i++)
            {
                Vector3 candidate;
                Vector3 p = feet + Quaternion.Euler(0f, i * 45f, 0f) * forward * 3f;
                // 官方关卡用 A*。优先放在与玩家同一可走区域、看得见且不贴脚的位置。
                if (!SpawnPositionHelper.TryResolveReachableFrom(p, feet, 1f, 0f, out candidate)
                    || Mathf.Abs(candidate.y - feet.y) > .7f || (candidate - feet).sqrMagnitude < 4f) continue;
                int walls = Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask;
                Vector3 lift = Vector3.up * .6f;
                if (Physics.Linecast(feet + lift, candidate + lift, walls, QueryTriggerInteraction.Ignore)
                    || Physics.CheckSphere(candidate + lift, .4f, walls, QueryTriggerInteraction.Ignore)) continue;
                at = candidate;
                break;
            }
            tripod = new GameObject("BossRush_ArenaStormBrake");
            tripod.transform.SetParent(transform, true);
            tripod.transform.position = at;
            GameObject source = BestiaryBodyAssets.AcquireFile(Model);
            try { tripod.AddComponent<BestiaryPropLease>(); }
            catch { BestiaryBodyAssets.Release(); throw; }
            var body = Instantiate(source, tripod.transform, false);
            StormLordArena.Fit(body, 1.5f);
            body.SetActive(true);
            BossSignatureFx.Lamp(tripod.transform, Vector3.up, BossSignatureFx.MoonWhite, 5f);
            MoonwatchDevices.Bind(tripod.transform, .45f, () => L10n.T("扳下断风闸（一次）", "Trip wind brake (once)"),
                () => target != null && target.Fighting && !target.Dying && tripod != null, Trip);
        }

        internal bool TripOnce()
        {
            if (tripod == null || target == null || target.Dying || !target.Knock()) return false;
            DisableBrake();
            return true;
        }

        internal void DisableBrake()
        {
            if (tripod) Destroy(tripod);
            tripod = null;
        }

        private void Trip() { TripOnce(); }

        private void OnDestroy()
        {
            if (owner == null) return;
            owner.ClearArenaCurrentBossFromContent(boss);
            owner.RemoveArenaWaveBossFromContent(boss);
            owner = null;
        }
    }
}
