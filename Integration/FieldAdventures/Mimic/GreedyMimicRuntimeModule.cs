using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    [BossRushPack(BossRushPackIds.FieldAdventures)]
    internal sealed partial class GreedyMimicRuntimeModule : BossRushRuntimeModuleBase
    {
        private ModBehaviour owner;
        private GreedyMimicEncounter encounter;
        private LevelManager raidOwner;
        private int spawnAttempts;
        private bool spawned;
        private float nextCheck, readyTime;
        private static readonly float[] SpawnBands = { 20f, 36f, 12f, 24f };
        /// <summary>每趟出击的遇敌掷点；离线夹具可替换成定值。</summary>
        internal static Func<float> SpawnRoll = () => UnityEngine.Random.Range(0f, 1f);
        public override string ModuleName { get { return "GreedyMimic"; } }
        public override void OnAwake(ModBehaviour host)
        {
            owner = host;
            SubscribeCoop();
#if BOSSRUSH_DEV
            DevCurrent = this;
#endif
        }
        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            if (encounter != null && (!encounter.Scene.IsValid() || !encounter.Scene.isLoaded || context.LoadMode == LoadSceneMode.Single)) Cleanup();
        }
        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            try
            {
                TickCoop(unscaledDeltaTime);
                if (!BossRushCoop.HasWorldAuthority) return;
                CharacterMainControl player;
                Scene scene;
                if (encounter != null)
                {
                    // 平时用按帧共享的结果；房主倒下、队友还在打时它不通过，再按联机口径补问一次，遭遇不被清掉。
                    if (!(FieldAdventureSupport.TryGetRaidThisFrame(owner, out player, out scene) || BossRushCoop.IsHost && FieldAdventureSupport.TryGetTeamRaid(owner, out player, out scene)) || scene.handle != encounter.Scene.handle)
                    { Cleanup(); return; }
                    if (BossRushCoop.IsHost) player = BossRushCoop.GetCombatTarget(encounter.Position);
                    encounter.SyncHudVisibility();
                    if (BossRushUI.IsGamePaused()) return;
                    if (StormLord.Active != null) encounter.Leave();
                    encounter.Tick(Mathf.Clamp(deltaTime, 0f, 0.1f), player);
                    if (encounter.Finished) Cleanup();
                    return;
                }
                if (BossRushUI.IsGamePaused() || SceneLoader.IsSceneLoading) return;
                nextCheck -= deltaTime;
                if (nextCheck > 0f) return;
                nextCheck = 1f;
                if (!FieldAdventureSupport.TryGetRaid(owner, out player, out scene, true)
                    || BossRushCoop.IsHost && !BossRushCoop.HasBoundScene) return;
                if (!ReferenceEquals(raidOwner, LevelManager.Instance))
                {
                    // 不是每趟都有：先掷一次，遇上了也在 30~150 秒之间的随机时刻才冒出来。
                    raidOwner = LevelManager.Instance; spawnAttempts = 0;
                    spawned = SpawnRoll() >= GreedyMimicRules.SpawnChance;
                    readyTime = UnityEngine.Random.Range(30f, 150f);
                }
                // 打岚君的时候不冒，打完这一趟也不冒了。
                if (StormLord.Active != null) spawned = true;
                if (spawned) return;
                readyTime -= 1f;
                if (readyTime > 0f) return;
                Vector3 position;
                if (++spawnAttempts > 12) { spawned = true; return; }
                // 远档整轮落空就退到近档：只认 20–36 米时，拥挤地图里 12 次尝试全落空，掷中的宝箱怪整趟都不出来。
                if (!FieldAdventureSupport.TryFindGroundBands(player.transform.position, SpawnBands, out position)) return;
                // 成长后的箱体和药瓶远大于普通落点胶囊，额外预留完整模型净空。
                if (Physics.CheckBox(position + Vector3.up * 3f, new Vector3(2.5f, 2.9f, 2.3f), Quaternion.identity,
                    Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) return;
                spawned = true;
                encounter = new GreedyMimicEncounter(owner, scene, position, player, this);
                FieldAdventureSupport.Notify("附近有一只肚子咕咕叫的巨大宝箱。靠近选择投喂，或直接开席。", "A giant hungry chest is rumbling nearby. Approach to feed it, or start its feast.");
            }
            catch (Exception e) { Debug.LogWarning("[GreedyMimic] 遭遇运行失败，已清理: " + e.Message); Cleanup(); }
        }
        private void Cleanup() { if (encounter != null) encounter.Dispose(); encounter = null; }
        public override void OnDestroy()
        {
            DestroyCoop(); Cleanup(); owner = null; raidOwner = null; spawned = false;
#if BOSSRUSH_DEV
            if (DevCurrent == this) DevCurrent = null;
#endif
        }
#if BOSSRUSH_DEV
        internal static GreedyMimicRuntimeModule DevCurrent { get; private set; }
        private static readonly float[] DevSpawnBands = { 9f, 15f, 6f, 18f };

        /// <summary>F3 录制模式：替掉本趟掷点，立刻在玩家身边 9–15 米放一只宝箱怪（已有的那只先回收）。</summary>
        internal bool DevForceSpawn(out string reason)
        {
            reason = string.Empty;
            CharacterMainControl player;
            Scene scene;
            if (!BossRushCoop.HasWorldAuthority || !FieldAdventureSupport.TryGetRaid(owner, out player, out scene, true)) { reason = "not_in_raid"; return false; }
            Cleanup();
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 position;
                if (!FieldAdventureSupport.TryFindGroundBands(player.transform.position, DevSpawnBands, out position)) continue;
                if (Physics.CheckBox(position + Vector3.up * 3f, new Vector3(2.5f, 2.9f, 2.3f), Quaternion.identity,
                    Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                raidOwner = LevelManager.Instance;
                spawned = true;
                encounter = new GreedyMimicEncounter(owner, scene, position, player, this);
                return true;
            }
            reason = "no_clear_ground";
            return false;
        }
#endif
    }
}
