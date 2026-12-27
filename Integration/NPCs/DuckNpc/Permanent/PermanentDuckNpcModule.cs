// ============================================================================
// PermanentDuckNpcModule.cs - 永久捏脸 NPC 接入 NPC 模块注册中心
// ============================================================================
// 模块说明：
//   与 DuckNpcModule（一次性随机 NPC）并列的第二个模块，区别只有两点：
//     1. CreateAffinityConfig() 返回**真配置**而不是 null —— 这是"永久"的根基；
//     2. 生成后额外挂交互（PermanentDuckNpcInteractable）与名字标签，
//        并登记进 PermanentDuckNpcRegistry 供婚姻系统反查。
//
//   注册方式：**不需要手动注册**，NPCModuleRegistry.AutoDiscoverModules() 会扫到。
//   要求 public 无参构造 —— 本类 internal sealed 且不写显式构造，隐式构造是 public。
//   **不要加 private 构造函数**，那会让它被静默跳过。
//
//   与羽织/叮当的一处关键差异：它们一个模块管一只 NPC；
//   本模块管**所有** isPermanent 的蓝图，因此 NpcId 返回的是模块自己的标识，
//   而不是某只 NPC 的 id。好感度配置按蓝图逐条注册（见 RegisterAllAffinityConfigs）。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using BossRush.Utils;

namespace BossRush
{
    /// <summary>
    /// 永久捏脸 NPC 模块。
    /// </summary>
    internal sealed class PermanentDuckNpcModule : INPCModule
    {
        private const string LogPrefix = "[PermanentDuckNpc]";

        /// <summary>名字标签高度。</summary>
        private const float NameTagHeight = 2.2f;

        public string NpcId
        {
            get { return "duck_npc_permanent"; }
        }

        /// <summary>管着多位归属不同的常驻居民：模块本身归核心，逐位按 BossRushPacks.PackOfDuckNpc 判包。</summary>
        public string Pack
        {
            get { return BossRushPackIds.Core; }
        }

        /// <summary>
        /// 现有：快递员 10、哥布林 20、护士 30、一次性捏脸 40。这里取 50。
        /// 该值只决定遍历顺序，但必须与现有值互不相同（List.Sort 不稳定）。
        /// </summary>
        public int SpawnOrder
        {
            get { return 50; }
        }

        /// <summary>
        /// 注册中心只允许一个模块返回一份配置，而本模块管 N 只 NPC。
        /// 因此这里返回第一条永久蓝图的配置，其余在 Spawn 时补注册。
        /// </summary>
        /// <remarks>
        /// AffinityManager.RegisterNPC 是幂等的（按 npcId 覆盖写字典），
        /// 重复注册无副作用，所以"先注册一条、其余延后"是安全的。
        /// </remarks>
        public INPCAffinityConfig CreateAffinityConfig()
        {
            RegisterAllAffinityConfigs();

            List<DuckNpcBlueprint> permanents = PermanentDuckNpcRegistry.GetAllPermanent();
            if (permanents.Count == 0)
            {
                return null;
            }
            return GetOrCreateConfig(permanents[0]);
        }

        // ====================================================================
        // 好感度配置
        // ====================================================================

        private static readonly Dictionary<string, PermanentDuckNpcAffinityConfig> _configs =
            new Dictionary<string, PermanentDuckNpcAffinityConfig>(StringComparer.Ordinal);

        internal static PermanentDuckNpcAffinityConfig GetOrCreateConfig(DuckNpcBlueprint blueprint)
        {
            if (blueprint == null || string.IsNullOrEmpty(blueprint.id))
            {
                return null;
            }

            PermanentDuckNpcAffinityConfig config;
            if (_configs.TryGetValue(blueprint.id, out config))
            {
                return config;
            }

            config = new PermanentDuckNpcAffinityConfig(blueprint);
            _configs[blueprint.id] = config;
            return config;
        }

        /// <summary>把所有永久蓝图逐条注册进 AffinityManager。</summary>
        internal static void RegisterAllAffinityConfigs()
        {
            List<DuckNpcBlueprint> permanents = PermanentDuckNpcRegistry.GetAllPermanent();
            for (int i = 0; i < permanents.Count; i++)
            {
                PermanentDuckNpcAffinityConfig config = GetOrCreateConfig(permanents[i]);
                if (config == null)
                {
                    continue;
                }

                try
                {
                    AffinityManager.RegisterNPC(config);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog(LogPrefix + " [WARNING] 注册好感度配置失败 "
                        + permanents[i].id + ": " + e.Message);
                }
            }
        }

        // ====================================================================
        // 场景门控
        // ====================================================================

        public bool ShouldSpawnInScene(ModBehaviour mod, string sceneName)
        {
            if (mod == null || string.IsNullOrEmpty(sceneName))
            {
                return false;
            }

            // 独立天空岛由地图会话按固定地标管理居民，普通地图刷新不能争抢其 registry。
            if (string.Equals(sceneName, "SkyIslandRaid", StringComparison.Ordinal)) return false;
            if (string.Equals(sceneName, "TidegateRaid", StringComparison.Ordinal)) return false;

            // 竞技场让位：注册中心在竞技场有「随机支援 NPC 三选一」抽签，
            // 参与就会挤掉羽织/叮当的名额。永久 NPC 常驻主城/普通图即可。
            if (IsArenaLikeScene(mod, sceneName))
            {
                return false;
            }

            List<DuckNpcBlueprint> permanents = PermanentDuckNpcRegistry.GetAllPermanent();
            for (int i = 0; i < permanents.Count; i++)
            {
                DuckNpcBlueprint blueprint = permanents[i];
                if (blueprint == null || !blueprint.AllowsScene(sceneName) || !PermanentDuckNpcRegistry.AllowsAutoSpawn(blueprint))
                {
                    continue;
                }

                // 已婚 NPC 不在普通地图刷新（只在婚礼教堂由婚姻系统强制生成），
                // 与羽织/叮当同一条规则。
                if (!BossRushCoop.IsConnected && AffinityManager.IsMarriedToPlayer(blueprint.id))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private static bool IsArenaLikeScene(ModBehaviour mod, string sceneName)
        {
            try
            {
                if (mod.ShouldUseRandomSupportNpcSelection(sceneName))
                {
                    return true;
                }
                if (mod.UsesArenaSupportNpcPlacement())
                {
                    return true;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 竞技场判定失败，按不生成处理: " + e.Message);
                return true;
            }
            return false;
        }

        // ====================================================================
        // 生成 / 销毁
        // ====================================================================

        private bool _spawnInFlight;
        private static int _spawnGeneration;
        private PermanentSpawnRequest _activeSpawnRequest;
        private PermanentSpawnRequest _pendingSpawnRequest;

        private sealed class PermanentSpawnRequest
        {
            public ModBehaviour Owner;
            public string SceneName;
            public int SceneHandle;
            public int Generation;
        }

        public void Spawn(ModBehaviour mod)
        {
            if (mod == null)
            {
                return;
            }

            try
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                // 旧请求仍在 await 时只保留最新目的地；清理不会提前释放 busy。
                _pendingSpawnRequest = new PermanentSpawnRequest
                {
                    Owner = mod,
                    SceneName = scene.name,
                    SceneHandle = scene.handle,
                    Generation = _spawnGeneration
                };
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 取当前场景名失败: " + e.Message);
                return;
            }

            TryStartPendingSpawn();
        }

        private void TryStartPendingSpawn()
        {
            if (_spawnInFlight) return;
            PermanentSpawnRequest request = _pendingSpawnRequest;
            _pendingSpawnRequest = null;
            if (!IsSpawnRequestValid(request)) return;
            if (!ShouldSpawnInScene(request.Owner, request.SceneName)) return;

            _activeSpawnRequest = request;
            _spawnInFlight = true;
            SpawnForSceneAsync(request).Forget();
        }

        private async UniTaskVoid SpawnForSceneAsync(PermanentSpawnRequest request)
        {
            try
            {
                RegisterAllAffinityConfigs();

                List<DuckNpcBlueprint> permanents = PermanentDuckNpcRegistry.GetAllPermanent();
                for (int i = 0; i < permanents.Count; i++)
                {
                    if (!IsSpawnRequestValid(request))
                    {
                        return;
                    }
                    DuckNpcBlueprint blueprint = permanents[i];
                    if (blueprint == null || !blueprint.AllowsScene(request.SceneName) || !PermanentDuckNpcRegistry.AllowsAutoSpawn(blueprint))
                    {
                        continue;
                    }

                    if (!BossRushCoop.IsConnected && AffinityManager.IsMarriedToPlayer(blueprint.id))
                    {
                        continue;
                    }

                    if (PermanentDuckNpcRegistry.GetInstance(blueprint.id) != null)
                    {
                        continue;
                    }

                    // 与羽织/叮当一致：生成时统一结算每日好感度衰减
                    NPCAffinityInteractionHelper.ApplyDailyDecayOnSpawn(blueprint.id, LogPrefix);

                    await SpawnOneAsync(blueprint, request);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 生成异常: " + e.Message);
            }
            finally
            {
                // 只有持有当前请求的收尾能交接 busy，旧 finally 不得清掉后继状态。
                if (_activeSpawnRequest == request)
                {
                    _activeSpawnRequest = null;
                    _spawnInFlight = false;
                    TryStartPendingSpawn();
                }
            }
        }

        private async UniTask SpawnOneAsync(DuckNpcBlueprint blueprint, PermanentSpawnRequest request)
        {
            Vector3 position;
            if (!TryResolveSpawnPosition(request.SceneName, out position))
            {
                ModBehaviour.DevLog(LogPrefix + " 取不到刷新点，跳过: " + blueprint.id);
                return;
            }

            CharacterMainControl npc = await DuckNpcSpawner.SpawnAsync(blueprint, position, Vector3.back);
            if (npc == null)
            {
                return;
            }

            bool registered = false;
            try
            {
                // await 后重验 owner、世代和场景实例；失效对象只回收自身。
                if (!IsSpawnRequestValid(request) || (!BossRushCoop.IsConnected && AffinityManager.IsMarriedToPlayer(blueprint.id))
                    || PermanentDuckNpcRegistry.GetInstance(blueprint.id) != null)
                {
                    return;
                }

                AttachPermanentParts(npc, blueprint, position);
                PermanentDuckNpcRegistry.RegisterInstance(blueprint.id, npc);
                registered = true;
                ModBehaviour.DevLog(LogPrefix + " 已生成永久 NPC " + blueprint.id + " @ " + position);
            }
            finally
            {
                if (!registered) DuckNpcSpawner.Despawn(npc);
            }
        }

        internal static void AttachPermanentParts(
            CharacterMainControl npc, DuckNpcBlueprint blueprint, Vector3 home)
        {
            // 交互：**必须**挂到专用子物体，不能挂角色根节点。
            // 官方 InteractableBase.Awake 会征用同 GO 上的 Collider 并把该 GO 的层
            // 改成 Interactable —— 挂根节点会把 ECM2 移动胶囊和 Character 层一起毁掉。
            try
            {
                PermanentDuckNpcInteractable.Attach(npc, blueprint.id);
                SkyIslandResidentInteractable.AttachPermanent(npc, blueprint.id);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 挂交互失败 " + blueprint.id + ": " + e.Message);
            }

            // 名字标签：走与现有三位 NPC 相同的 helper，取配置里的 DisplayName，
            // 不硬编码字符串。
            try
            {
                PermanentDuckNpcAffinityConfig config = GetOrCreateConfig(blueprint);
                if (config != null)
                {
                    NPCNameTagHelper.RegisterOriginalHealthBarName(
                        npc.transform, config.DisplayName, NameTagHeight, LogPrefix);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 注册名字标签失败 " + blueprint.id + ": " + e.Message);
            }

            // 永久 NPC 都能结婚，婚后开跟随要靠 DuckNpcMovement 走路，所以一律挂上（CR-2026-09-30-004：
            // 折翎、无声钟守按人设 canWander=false，以前不挂，婚后开跟随原地不动）。按人设站定的只是平时不溜达。
            try
            {
                DuckNpcMovement movement = npc.gameObject.AddComponent<DuckNpcMovement>();
                movement.StayHomeUnlessFollowing = !blueprint.canWander;
                // Bind 失败（场景无 A* 图等）时组件自我禁用，NPC 退回站桩，不是致命错误。
                movement.Bind(npc, home, blueprint.wanderRadius);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 挂移动组件失败 " + blueprint.id + ": " + e.Message);
            }
        }

        private static bool IsSpawnRequestValid(PermanentSpawnRequest request)
        {
            if (request == null || request.Owner == null || ModBehaviour.Instance != request.Owner
                || request.Generation != _spawnGeneration) return false;
            try
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                return scene.name == request.SceneName && scene.handle == request.SceneHandle;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryResolveSpawnPosition(string sceneName, out Vector3 position)
        {
            position = Vector3.zero;

            try
            {
                Vector3[] points = ModBehaviour.GetSharedCommonNPCSpawnPointsForScene(sceneName);
                if (!NPCSpawnConfig.TryGetSharedSpawnPosition(points, out position, null))
                {
                    return false;
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 取刷新点异常: " + e.Message);
                return false;
            }

            try
            {
                RaycastHit hit;
                if (Physics.Raycast(position + Vector3.up, Vector3.down, out hit, 5f))
                {
                    position = hit.point + new Vector3(0f, 0.1f, 0f);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + " [WARNING] 落点贴地修正失败: " + e.Message);
            }

            return position != Vector3.zero;
        }

        public void Destroy(ModBehaviour mod)
        {
            _spawnGeneration++;
            _pendingSpawnRequest = null;
            List<DuckNpcBlueprint> permanents = PermanentDuckNpcRegistry.GetAllPermanent();
            for (int i = 0; i < permanents.Count; i++)
            {
                DuckNpcBlueprint blueprint = permanents[i];
                if (blueprint == null)
                {
                    continue;
                }

                CharacterMainControl npc = PermanentDuckNpcRegistry.GetInstance(blueprint.id);
                if (npc != null)
                {
                    DuckNpcSpawner.Despawn(npc);
                }
                PermanentDuckNpcRegistry.UnregisterInstance(blueprint.id);
            }

            // 注意不要在这里把 _spawnInFlight 置 false：那条 async 还在飞，
            // 它自己的 finally 会置位。提前放开会让下一次 Spawn 与它并发。
        }

        /// <summary>
        /// 离婚时回收真实配偶及登记；原居民由其场景 owner 在后续进入时恢复。
        /// </summary>
        internal static void ReleaseDivorcedNpc(string npcId)
        {
            if (!PermanentDuckNpcRegistry.IsPermanentDuckNpc(npcId)) return;
            CharacterMainControl npc = PermanentDuckNpcRegistry.GetInstance(npcId);
            if (npc != null) DuckNpcSpawner.Despawn(npc);
            PermanentDuckNpcRegistry.UnregisterInstance(npcId);
            // 原居住场景由蓝图与场景 owner 决定；天空岛居民下一趟回岛，不能在基地重刷。
        }

        /// <summary>由婚姻 owner 在指定位置恢复永久 NPC，异步完成前后均复核请求。</summary>
        internal static async UniTask<CharacterMainControl> ForceSpawnAtAsync(
            string npcId, Vector3 position, bool stayStill, Func<bool> isRequestValid = null)
        {
            int generation = _spawnGeneration;
            int sceneHandle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (isRequestValid != null && !isRequestValid())
            {
                return null;
            }

            DuckNpcBlueprint blueprint;
            if (!PermanentDuckNpcRegistry.TryGetBlueprint(npcId, out blueprint))
            {
                return null;
            }

            CharacterMainControl existing = PermanentDuckNpcRegistry.GetInstance(npcId);
            if (existing != null)
            {
                return existing;
            }

            CharacterMainControl npc = await DuckNpcSpawner.SpawnAsync(blueprint, position, Vector3.back);
            if (npc == null)
            {
                return null;
            }

            bool registered = false;
            try
            {
                // await 后先验证 owner，再挂交互/登记。失效请求只回收自己生成的对象，
                // 不注销 registry，避免删掉较新请求已经登记的同名 NPC。
                if (generation != _spawnGeneration
                    || sceneHandle != UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle
                    || (isRequestValid != null && !isRequestValid()))
                {
                    return null;
                }

                existing = PermanentDuckNpcRegistry.GetInstance(npcId);
                if (existing != null)
                {
                    return existing;
                }

                // 婚后恢复（教堂站桩 / 跟随）与普通生成同一口径结算每日好感衰减：已婚的永久 NPC 不走普通刷新，
                // 这里是它们唯一的生成入口（CR-2026-09-30-006）。放在 await 后复核之后，失效请求不扣；同一天只结算一次。
                NPCAffinityInteractionHelper.ApplyDailyDecayOnSpawn(npcId, LogPrefix);
                AttachPermanentParts(npc, blueprint, position);

                if (stayStill)
                {
                    try
                    {
                        DuckNpcMovement movement = npc.GetComponent<DuckNpcMovement>();
                        if (movement != null)
                        {
                            movement.Hold();
                        }
                    }
                    catch (Exception e)
                    {
                        ModBehaviour.DevLog(LogPrefix + " [WARNING] 站桩设置失败 " + npcId + ": " + e.Message);
                    }
                }

                PermanentDuckNpcRegistry.RegisterInstance(npcId, npc);
                registered = true;
                return npc;
            }
            finally
            {
                if (!registered)
                {
                    DuckNpcSpawner.Despawn(npc);
                }
            }
        }

        /// <summary>清空配置缓存。Mod 卸载时调用。</summary>
        internal static void ResetStaticCaches()
        {
            _spawnGeneration++;
            _configs.Clear();
        }
    }
}
