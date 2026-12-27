// ============================================================================
// NPCModuleRegistry.cs - NPC模块注册中心
// ============================================================================
// 模块说明：
//   统一管理公共NPC（快递员、哥布林、护士等）的注册、好感度配置注册与场景生成。
//   目标：新增NPC时尽量只新增“模块类 + 业务实现”，减少对 ModBehaviour 的侵入修改。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>
    /// NPC运行模块接口
    /// </summary>
    public interface INPCModule
    {
        /// <summary>模块唯一标识（建议与 NPC ID 一致）</summary>
        string NpcId { get; }

        /// <summary>
        /// 所在创意工坊资源包（BossRushPackIds）。拆分版里包没生效时注册中心不生成它；
        /// 一个模块管多个归属不同的 NPC（捏脸 NPC）时写 Core，在模块里按 NPC 逐个判包。
        /// </summary>
        string Pack { get; }

        /// <summary>生成顺序（越小越先生成）</summary>
        int SpawnOrder { get; }

        /// <summary>创建该NPC的好感度配置（无则返回 null）</summary>
        INPCAffinityConfig CreateAffinityConfig();

        /// <summary>是否应在当前场景生成</summary>
        bool ShouldSpawnInScene(ModBehaviour mod, string sceneName);

        /// <summary>执行生成</summary>
        void Spawn(ModBehaviour mod);

        /// <summary>执行销毁</summary>
        void Destroy(ModBehaviour mod);
    }

    /// <summary>
    /// NPC模块注册中心
    /// </summary>
    public static class NPCModuleRegistry
    {
        private static readonly List<INPCModule> modules = new List<INPCModule>();
        private static readonly HashSet<Type> registeredTypes = new HashSet<Type>();
        private static readonly HashSet<string> registeredNpcIds = new HashSet<string>();
        private static bool initialized = false;
        /// <summary>上一把竞技场里来的是哪位支援 NPC；下一把先换另一位，免得连着十几把都是同一位。</summary>
        private static string lastSupportNpcId;

        /// <summary>
        /// 初始化模块中心（幂等）
        /// </summary>
        public static void Initialize()
        {
            if (initialized) return;

            modules.Clear();
            registeredTypes.Clear();
            registeredNpcIds.Clear();

            // 内置核心模块
            RegisterInternal(new CourierNPCModule());
            RegisterInternal(new GoblinNPCModule());
            RegisterInternal(new NurseNPCModule());

            // 自动发现模块（可选扩展）
            AutoDiscoverModules();

            modules.Sort((a, b) => a.SpawnOrder.CompareTo(b.SpawnOrder));
            initialized = true;
            ModBehaviour.DevLog("[NPCRegistry] 初始化完成，模块数量: " + modules.Count);
        }

        /// <summary>
        /// 外部注册模块（运行时扩展）
        /// </summary>
        public static bool Register(INPCModule module)
        {
            Initialize();
            bool registered = RegisterInternal(module);
            if (registered)
            {
                modules.Sort((a, b) => a.SpawnOrder.CompareTo(b.SpawnOrder));

                try
                {
                    INPCAffinityConfig config = module.CreateAffinityConfig();
                    if (config != null)
                    {
                        AffinityManager.RegisterNPC(config);
                    }
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCRegistry] [WARNING] Register affinity config failed: " + module.NpcId + " - " + e.Message);
                }

                ModBehaviour.DevLog("[NPCRegistry] External module registered: " + module.NpcId + ", total=" + modules.Count);
            }
            return registered;
        }

        /// <summary>
        /// 统一注册全部模块的好感度配置
        /// </summary>
        public static int RegisterAffinityConfigs()
        {
            Initialize();
            int count = 0;

            for (int i = 0; i < modules.Count; i++)
            {
                INPCModule module = modules[i];
                if (module == null) continue;

                try
                {
                    INPCAffinityConfig config = module.CreateAffinityConfig();
                    if (config == null) continue;

                    AffinityManager.RegisterNPC(config);
                    count++;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCRegistry] [WARNING] 注册好感度配置失败: " + module.NpcId + " - " + e.Message);
                }
            }

            ModBehaviour.DevLog("[NPCRegistry] 好感度配置注册完成，数量: " + count);
            return count;
        }

        /// <summary>
        /// 在当前场景按模块规则生成公共NPC
        /// </summary>
        public static int SpawnForCurrentScene(ModBehaviour mod, string context)
        {
            if (mod == null) return 0;
            if (!CoopNpcWorld.MaySpawn) return 0;

            Initialize();
            string sceneName = SceneManager.GetActiveScene().name;
            bool useRandomSupportNpcSelection = mod.ShouldUseRandomSupportNpcSelection(sceneName);
            List<INPCModule> supportNpcCandidates = useRandomSupportNpcSelection ? new List<INPCModule>() : null;

            int spawnCount = 0;
            for (int i = 0; i < modules.Count; i++)
            {
                INPCModule module = modules[i];
                if (module == null || !BossRushPacks.IsOn(module.Pack)) continue;

                bool shouldSpawn = false;
                try
                {
                    shouldSpawn = module.ShouldSpawnInScene(mod, sceneName);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCRegistry] [WARNING] ShouldSpawnInScene 异常: " + module.NpcId + " - " + e.Message);
                }

                if (!shouldSpawn) continue;

                if (useRandomSupportNpcSelection && IsSupportNpcCandidate(module))
                {
                    supportNpcCandidates.Add(module);
                    continue;
                }

                try
                {
                    module.Spawn(mod);
                    spawnCount++;
                    IsMissing(module, mod, sceneName);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCRegistry] [WARNING] Spawn 异常: " + module.NpcId + " - " + e.Message);
                }
            }

            if (useRandomSupportNpcSelection && supportNpcCandidates != null && supportNpcCandidates.Count > 0)
            {
                // 选中的那位没刷出来就换下一位，不让竞技场里一位都没有。
                while (supportNpcCandidates.Count > 0)
                {
                    int randomIndex = PickSupportNpc(supportNpcCandidates);
                    INPCModule selectedModule = supportNpcCandidates[randomIndex];
                    supportNpcCandidates.RemoveAt(randomIndex);

                    try
                    {
                        selectedModule.Spawn(mod);
                    }
                    catch (Exception e)
                    {
                        UnityEngine.Debug.LogWarning("[BossRush] 支援 NPC 刷新出错: " + selectedModule.NpcId + " - " + e.Message);
                    }

                    if (IsMissing(selectedModule, mod, sceneName)) continue;
                    lastSupportNpcId = selectedModule.NpcId;
                    spawnCount++;
                    ModBehaviour.DevLog("[NPCRegistry] Random support NPC selected: " + selectedModule.NpcId);
                    break;
                }
            }

            ModBehaviour.DevLog("[NPCRegistry] " + context + "，场景=" + sceneName + "，触发生成模块数: " + spawnCount);
            return spawnCount;
        }

        /// <summary>
        /// 判断指定场景是否有任意模块需要生成
        /// </summary>
        public static bool ShouldSpawnAnyInScene(ModBehaviour mod, string sceneName)
        {
            if (mod == null || string.IsNullOrEmpty(sceneName)) return false;

            Initialize();
            for (int i = 0; i < modules.Count; i++)
            {
                INPCModule module = modules[i];
                if (module == null || !BossRushPacks.IsOn(module.Pack)) continue;

                try
                {
                    if (module.ShouldSpawnInScene(mod, sceneName))
                    {
                        return true;
                    }
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCRegistry] [WARNING] ShouldSpawnAnyInScene 异常: " + module.NpcId + " - " + e.Message);
                }
            }

            return false;
        }

        /// <summary>
        /// 重置注册中心状态（热重载/Mod卸载时调用）
        /// </summary>
        public static void Reset()
        {
            modules.Clear();
            registeredTypes.Clear();
            registeredNpcIds.Clear();
            initialized = false;
            ModBehaviour.DevLog("[NPCRegistry] 注册中心已重置");
        }

        /// <summary>
        /// 销毁全部已注册模块对应的NPC实例
        /// </summary>
        public static int DestroyAll(ModBehaviour mod, string reason)
        {
            if (mod == null) return 0;

            Initialize();
            int destroyCount = 0;
            string currentScene = SceneManager.GetActiveScene().name;

            for (int i = 0; i < modules.Count; i++)
            {
                INPCModule module = modules[i];
                if (module == null) continue;

                if (ShouldSkipDestroyForMarriedNpc(reason, currentScene, module.NpcId))
                {
                    ModBehaviour.DevLog("[NPCRegistry] Keep married NPC alive: " + module.NpcId + ", reason=" + reason);
                    continue;
                }

                try
                {
                    module.Destroy(mod);
                    destroyCount++;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[NPCRegistry] [WARNING] Destroy failed: " + module.NpcId + " - " + e.Message);
                }
            }

            ModBehaviour.DevLog("[NPCRegistry] DestroyAll completed, reason=" + reason + ", count=" + destroyCount);
            return destroyCount;
        }

        private static bool ShouldSkipDestroyForMarriedNpc(string reason, string sceneName, string npcId)
        {
            if (!string.Equals(reason, "离开竞技场场景", StringComparison.Ordinal))
            {
                return false;
            }

            if (!ModBehaviour.IsBaseHubSceneName(sceneName))
            {
                return false;
            }

            if (string.IsNullOrEmpty(npcId))
            {
                return false;
            }

            if (npcId == GoblinAffinityConfig.NPC_ID || npcId == NurseAffinityConfig.NPC_ID)
            {
                return AffinityManager.IsMarriedToPlayer(npcId);
            }

            return false;
        }

        /// <summary>叮当、羽织刷完核一下人在不在；不在就留一行日志（正式版也留，玩家发日志来能查）。别的模块不核。</summary>
        private static bool IsMissing(INPCModule module, ModBehaviour mod, string sceneName)
        {
            ArenaSupportNpcModuleBase support = module as ArenaSupportNpcModuleBase;
            if (support == null || support.IsPresent(mod)) return false;
            UnityEngine.Debug.LogWarning("[BossRush] 支援 NPC 没刷出来: " + support.NpcId + " 场景=" + sceneName);
            return true;
        }

        /// <summary>挑这一把来哪位：先不要上一把那位（只有两位时就是轮着来），第一把照旧随机。</summary>
        private static int PickSupportNpc(List<INPCModule> candidates)
        {
            int previous = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (string.Equals(candidates[i].NpcId, lastSupportNpcId, StringComparison.Ordinal)) previous = i;
            }
            if (previous < 0 || candidates.Count < 2) return UnityEngine.Random.Range(0, candidates.Count);
            int pick = UnityEngine.Random.Range(0, candidates.Count - 1);
            return pick >= previous ? pick + 1 : pick;
        }

        private static bool IsSupportNpcCandidate(INPCModule module)
        {
            if (module == null || string.IsNullOrEmpty(module.NpcId))
            {
                return false;
            }

            return !string.Equals(module.NpcId, "courier_awen", StringComparison.Ordinal);
        }

        private static bool RegisterInternal(INPCModule module)
        {
            if (module == null) return false;

            Type type = module.GetType();
            if (registeredTypes.Contains(type)) return false;

            string npcId = module.NpcId;
            if (string.IsNullOrEmpty(npcId))
            {
                ModBehaviour.DevLog("[NPCRegistry] [WARNING] 跳过注册：NpcId 为空，类型=" + type.FullName);
                return false;
            }

            if (registeredNpcIds.Contains(npcId))
            {
                ModBehaviour.DevLog("[NPCRegistry] [WARNING] 跳过注册：NpcId 冲突 " + npcId + "，类型=" + type.FullName);
                return false;
            }

            modules.Add(module);
            registeredTypes.Add(type);
            registeredNpcIds.Add(npcId);
            return true;
        }

        private static void AutoDiscoverModules()
        {
            try
            {
                Assembly assembly = typeof(ModBehaviour).Assembly;
                Type moduleType = typeof(INPCModule);
                int discovered = 0;

                Type[] types = assembly.GetTypes();
                for (int i = 0; i < types.Length; i++)
                {
                    Type type = types[i];
                    if (type == null || type.IsAbstract || type.IsInterface) continue;
                    if (!moduleType.IsAssignableFrom(type)) continue;

                    ConstructorInfo ctor = type.GetConstructor(Type.EmptyTypes);
                    if (ctor == null) continue;

                    INPCModule module = ctor.Invoke(null) as INPCModule;
                    if (RegisterInternal(module))
                    {
                        discovered++;
                    }
                }

                if (discovered > 0)
                {
                    ModBehaviour.DevLog("[NPCRegistry] 自动发现模块数量: " + discovered);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[NPCRegistry] [WARNING] 自动发现模块失败: " + e.Message);
            }
        }
    }

    /// <summary>
    /// 快递员模块
    /// </summary>
    internal sealed class CourierNPCModule : INPCModule
    {
        public string NpcId { get { return "courier_awen"; } }
        public string Pack { get { return BossRushPackIds.Companions; } }
        public int SpawnOrder { get { return 10; } }
        public INPCAffinityConfig CreateAffinityConfig() { return null; }

        public bool ShouldSpawnInScene(ModBehaviour mod, string sceneName)
        {
            if (mod == null || string.IsNullOrEmpty(sceneName)) return false;

            // BossRush相关模式下始终允许（内部会按场景坐标规则处理）
            if (mod.IsAnyBossRushLikeModeActive())
            {
                return true;
            }

            // 普通模式仅在配置场景生成
            return NPCSpawnConfig.HasCourierNormalModeConfig(sceneName);
        }

        public void Spawn(ModBehaviour mod)
        {
            mod.SpawnCourierNPC();
        }

        public void Destroy(ModBehaviour mod)
        {
            mod.DestroyCourierNPC();
        }
    }

    /// <summary>
    /// 竞技场辅助 NPC（哥布林、护士）的共享基类。
    ///
    /// 这两个模块的 ShouldSpawnInScene 此前逐字相同，唯一差异是拿哪个 NPC_ID 判断婚姻状态；
    /// 而 NpcId 本来就是接口成员，所以直接提到基类即可，两边行为逐字不变。
    /// 快递员不走这里——它没有婚姻门控，竞技场判定也不同（见 CourierNPCModule）。
    /// </summary>
    internal abstract class ArenaSupportNpcModuleBase : INPCModule
    {
        public abstract string NpcId { get; }
        /// <summary>叮当、羽织：基地伙伴包（竞技场摊位是竞技场 + 基地伙伴的交集）。</summary>
        public string Pack { get { return BossRushPackIds.Companions; } }
        public abstract int SpawnOrder { get; }
        public abstract INPCAffinityConfig CreateAffinityConfig();
        public abstract void Spawn(ModBehaviour mod);
        public abstract void Destroy(ModBehaviour mod);
        /// <summary>人在场上（刚刷出来，或本来就在）。</summary>
        internal abstract bool IsPresent(ModBehaviour mod);

        /// <summary>
        /// 已与玩家结婚的 NPC 不再作为竞技场辅助 NPC 刷新；
        /// 随机辅助 NPC 选择或竞技场安置模式下按竞技场场景判定；
        /// 其余情况沿用快递员的普通模式场景配置表。
        /// </summary>
        public bool ShouldSpawnInScene(ModBehaviour mod, string sceneName)
        {
            if (AffinityManager.IsMarriedToPlayer(NpcId))
            {
                return false;
            }
            if (mod == null || string.IsNullOrEmpty(sceneName))
            {
                return false;
            }

            if (mod.ShouldUseRandomSupportNpcSelection(sceneName))
            {
                return mod.IsValidBossRushArenaScene(sceneName);
            }
            if (mod.UsesArenaSupportNpcPlacement())
            {
                return mod.IsValidBossRushArenaScene(sceneName);
            }

            return NPCSpawnConfig.HasCourierNormalModeConfig(sceneName);
        }
    }

    /// <summary>
    /// 哥布林模块
    /// </summary>
    internal sealed class GoblinNPCModule : ArenaSupportNpcModuleBase
    {
        public override string NpcId { get { return GoblinAffinityConfig.NPC_ID; } }
        public override int SpawnOrder { get { return 20; } }
        public override INPCAffinityConfig CreateAffinityConfig() { return GoblinAffinityConfig.Instance; }

        public override void Spawn(ModBehaviour mod)
        {
            mod.SpawnGoblinNPC();
        }

        public override void Destroy(ModBehaviour mod)
        {
            mod.DestroyGoblinNPC();
        }

        internal override bool IsPresent(ModBehaviour mod) { return mod.GetGoblinController() != null; }
    }

    /// <summary>
    /// 护士模块
    /// </summary>
    internal sealed class NurseNPCModule : ArenaSupportNpcModuleBase
    {
        public override string NpcId { get { return NurseAffinityConfig.NPC_ID; } }
        public override int SpawnOrder { get { return 30; } }
        public override INPCAffinityConfig CreateAffinityConfig() { return NurseAffinityConfig.Instance; }

        public override void Spawn(ModBehaviour mod)
        {
            mod.SpawnNurseNPC();
        }

        public override void Destroy(ModBehaviour mod)
        {
            mod.DestroyNurseNPC();
        }

        internal override bool IsPresent(ModBehaviour mod) { return mod.GetNurseController() != null; }
    }
}
