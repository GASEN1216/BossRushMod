using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>37 号普通探索的单次遭遇。名额属于关卡 owner，代际令牌覆盖异步生成。</summary>
    [BossRushAlwaysOn("原创 Boss 也在挑战模式、征程与遗种巢里出场，装备与武器行为跟着物品走")]
    internal sealed class EclipseBloomRuntimeModule : BossRushRuntimeModuleBase
    {
        internal static EclipseBloomRuntimeModule Current { get; private set; }
        internal static bool IsEncounterActive { get { return Current != null && Current.active; } }
        internal static void NotifyOwnedBossDefeated(CharacterMainControl defeated)
        {
            EclipseBloomRuntimeModule current = Current;
            if (current == null || defeated == null || current.boss != defeated
                || current.spawning || !current.IsCurrent(current.generation)) return;
            // 百兽志 P10：探索花冠掉落照旧，岚潮后另加 3 个岚晶（花冠的 OnDead 前缀先恢复官方身份就返回，结算在这里补一行）。
            BestiaryMapBossLoot.OnCharacterDead(defeated);
            if (BossRushCoop.IsConnected) EclipseBloomCoopRuntime.CompleteEncounter(defeated);
            else EclipseBloomIntroduction.NotifyDefeated();
        }
        public override string ModuleName { get { return "EclipseBloom"; } }
        private ModBehaviour owner;
        private CharacterMainControl boss;
        private LevelManager levelOwner;
        private Scene levelScene;
        private Scene encounterScene;
        private int generation;
        private int candidateIndex;
        private bool active;
        private bool spawning;
        private bool consumed;
        private bool relaxedPlacement;
        private bool encounterRolled, encounterAllowed;
        private bool encounterWasConnected;
        private string encounterRun;
        /// <summary>完成引导后的随机遇敌掷点；离线夹具可替换成定值。</summary>
        internal static Func<float> EncounterRoll = () => UnityEngine.Random.Range(0f, 1f);
        private float retryAt;

        public override void OnAwake(ModBehaviour host)
        {
            owner = host;
            Current = this;
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            // 同一关卡的主/子场景、资源 additive 回调都不构成新出击。
            RefreshLevelOwner(context.NoLevelManager);
            if (active && !IsCurrent(generation)) Cleanup();
        }

        internal bool OtherModeActive()
        {
            if (owner == null || owner.IsActive || owner.IsCampaignFinalBossActive
                || owner.CampaignArenaActiveForRuntime || WavesArenaRuntimeModule.ArenaPlanned
                || WavesArenaRuntimeModule.ArenaActive
                || BossRushMapSelectionHelper.GetPendingEntryKind() != BossRushPendingEntryKind.None
                || owner.CampaignModeDActiveForRuntime || owner.CampaignModeEActiveForRuntime
                || owner.CampaignModeFActiveForRuntime || owner.CampaignModeGActiveForRuntime) return true;
            if (owner.CampaignZombieRunForRuntime != null
                && owner.CampaignZombieRunForRuntime.LifecyclePhase != ZombieModeLifecyclePhase.None) return true;
            return owner.ModeHRuntime != null && owner.ModeHRuntime.RunState != null
                && owner.ModeHRuntime.RunState.Lifecycle != ModeHLifecycle.None;
        }

        private bool RefreshLevelOwner(bool noLevelManager = false)
        {
            Scene current;
            if (noLevelManager || !EclipseBloomEncounterPlacement.TryGetLevelOwnerScene(out current))
            {
                if (levelOwner != null || levelScene.IsValid())
                {
                    Cleanup();
                    levelOwner = null;
                    levelScene = default(Scene);
                    consumed = false;
                    candidateIndex = 0;
                    relaxedPlacement = false;
                    encounterRolled = false;
                    retryAt = 0f;
                }
                return false;
            }
            if (levelOwner != LevelManager.Instance || levelScene.handle != current.handle)
            {
                Cleanup();
                levelOwner = LevelManager.Instance;
                levelScene = current;
                consumed = false;
                candidateIndex = 0;
                relaxedPlacement = false;
                encounterRolled = false;
                retryAt = 0f;
            }
            return true;
        }

        private bool CanRunEncounter()
        {
            CharacterMainControl player = BossRushCoop.GetCombatTarget(EclipseBloomEncounterPlacement.ObjectiveAnchor);
            return owner != null && Current == this && player != null && player.Health != null && !player.Health.IsDead
                && CanRunWorld() && encounterWasConnected == BossRushCoop.IsConnected
                && (!encounterWasConnected || encounterRun == BossRushCoop.RunId) && !OtherModeActive()
                && EclipseBloomEncounterPlacement.IsCurrent(encounterScene, levelScene, levelOwner);
        }

        private static bool CanRunWorld()
        {
            return !BossRushCoop.IsConnected ? EclipseBloomIntroduction.CanSpawnEncounter
                : BossRushCoop.IsHost && BossRushCoop.SessionReady && BossRushCoop.HasBoundScene;
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (!RefreshLevelOwner()) return;
            if (active)
            {
                if (!spawning && boss != null && boss.Health != null && boss.Health.IsDead)
                {
                    // 死亡与掉落已归角色 owner；本次出击的成功名额不因清理或切子场景返还。
                    NotifyOwnedBossDefeated(boss);
                    boss = null;
                    active = false;
                    generation++;
                    return;
                }
                if (!IsCurrent(generation)) { Cleanup(); return; }
                if (!spawning && (boss == null || boss.Health == null)) Cleanup();
                return;
            }
            if (consumed || SceneLoader.IsSceneLoading || EclipseBloomEncounterPlacement.IsLoadingSubScene
                || !LevelManager.AfterInit || OtherModeActive()
                || !CanRunWorld() || Time.unscaledTime < retryAt) return;
            Scene target;
            if (!EclipseBloomEncounterPlacement.TryGetExplorationScene(out target)) return;
            // 引导任务进行中必刷（任务目标）；完成之后每趟 37 号只按概率遇到一次，不再进图必刷。
            int eligibility = EclipseBloomCoopRuntime.GetEncounterEligibility();
            if (eligibility == 0) return;
            if (eligibility == 1)
            {
                if (!encounterRolled)
                {
                    encounterRolled = true;
                    encounterAllowed = BossEncounterRules.RollHome(BossEncounterTable.EclipseBloom, EncounterRoll());
                }
                if (!encounterAllowed) return;
                // 这一趟在家：从开图起在目标圈钉头目图钉（百兽志 BestiaryMapPins；任务期间由引导的任务标记负责）。
                BossEncounterPins.Home(MapBossIds.EclipseBloom, EclipseBloomBoss.NameKey, EclipseBloomEncounterPlacement.ObjectiveAnchor, target);
            }
            encounterScene = target;
            // 联机标记要在 CanRunEncounter 之前记下：它拿这两个值和当前会话比，晚写的话房主联机时永远对不上，花冠刷不出来。
            encounterWasConnected = BossRushCoop.IsConnected;
            encounterRun = BossRushCoop.RunId;
            if (!CanRunEncounter()) return;
            Vector3 position;
            CharacterMainControl targetPlayer = BossRushCoop.GetCombatTarget(EclipseBloomEncounterPlacement.ObjectiveAnchor);
            if (targetPlayer == null) return;
            bool found = EclipseBloomEncounterPlacement.TryResolveCandidate(candidateIndex,
                targetPlayer.transform.position, relaxedPlacement, out position);
            candidateIndex = (candidateIndex + 1) % EclipseBloomEncounterPlacement.CandidateCount;
            // 一帧最多验证一个位置；一轮失败后放宽一档并退避，等待导航或玩家位置变化。
            retryAt = Time.unscaledTime + (candidateIndex == 0 ? 2f : 0.2f);
            if (!found && candidateIndex == 0)
            {
                ModBehaviour.DevLog("[EclipseBloom] 37 号目标圈本轮 " + EclipseBloomEncounterPlacement.CandidateCount
                    + " 个候选都未通过净空检查" + (relaxedPlacement ? "（已放宽）" : "，下一轮放宽门槛"));
                relaxedPlacement = true;
            }
            if (!found) return;
            active = true;
            spawning = true;
            int token = ++generation;
            owner.ShowMessage(L10n.T("天色骤暗，蚀日花冠正于雪原深处绽放——灼目花瓣将那轮黑日严严实实护在其中。",
                "Darkness falls over the snowfield as the Eclipse Bloom opens--blazing petals shroud the darkened sun within."));
            Spawn(token, position, target).Forget();
        }

        private bool IsCurrent(int token)
        {
            return active && token == generation && Current == this && CanRunEncounter();
        }

        private async UniTask Spawn(int token, Vector3 position, Scene target)
        {
            CharacterMainControl created = await EclipseBloomBoss.SpawnAsync(owner, position, () => IsCurrent(token), target);
            // 旧工厂结果只能回收自己的角色，不能清掉新代际的 active/spawning/名额。
            if (!IsCurrent(token))
            {
                if (created != null) UnityEngine.Object.Destroy(created.gameObject);
                return;
            }
            boss = created;
            spawning = false;
            if (created != null)
            {
                consumed = true;
                EclipseBloomCoopRuntime.MarkEncounter(created);
                // 百兽志 P10：打地图版标记（倒下另给岚晶；岚潮后不加强，照原数值），图钉挪到它身上。
                BestiaryMapBoss.Adopt(created, MapBossIds.EclipseBloom, false, true);
                if (!EclipseBloomIntroduction.EncounterIsQuestObjective) BossEncounterPins.OnBoss(MapBossIds.EclipseBloom, EclipseBloomBoss.NameKey, created);
                return;
            }
            Cleanup();
            retryAt = Time.unscaledTime + 2f;
        }

        private void Cleanup()
        {
            generation++;
            active = false;
            spawning = false;
            if (boss != null)
            {
                EclipseBloomAbilityController controller = boss.GetComponent<EclipseBloomAbilityController>();
                if (controller != null) controller.StopBattle(false);
                if (boss.Health == null || !boss.Health.IsDead) UnityEngine.Object.Destroy(boss.gameObject);
            }
            boss = null;
        }

        public override void OnDestroy()
        {
            Cleanup();
            // 部位减伤登记（花冠护核、宝箱铁皮）握着 DamageReceiver 引用；战斗 owner 正常会撤销，探索模块卸载时兜底整表清空。
            ReceiverDamageScaling.ResetStaticCaches();
            if (Current == this) Current = null;
            owner = null;
            levelOwner = null;
        }
    }
}
