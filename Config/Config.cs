// ============================================================================
// Config.cs - BossRush 配置系统
// ============================================================================
// 模块说明：
//   管理 BossRush 模组的配置项，支持：
//   - 本地文件配置（BossRushModConfig.txt）
//   - ModConfig 模组动态配置（如果已安装）
//   
// 配置项：
//   - waveIntervalSeconds: 波次间休息时间（2-60秒，默认15秒）
//   - enableRandomBossLoot: Boss 掉落随机化（时间加成）
//   - useLegacyBossLootProbabilities: 标准 Boss 战利品原版概率掉落
//   - useInteractBetweenWaves: 波次间使用交互点开启下一波
//   - lootBoxBlocksBullets: Boss 掉落箱作为掩体（挡子弹）
//   - infiniteHellBossesPerWave: 无间炼狱每波 Boss 数量（1-10，默认3）
//   - bossStatMultiplier: Boss 全局数值倍率（0.1-10，默认1）
//   - modeDEnemiesPerWave: 白手起家每波敌人数（1-10，默认3）
//   - disabledBosses: 被禁用的 Boss 名称列表（用于 Boss 池筛选）
//   - enableDeathWraithSystem: 死亡亡魂系统开关
//   - mutatorCount: 每局变异词条数量（1-10，默认3）
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// BossRush 配置系统模块
    /// </summary>
    public partial class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        #region 配置数据结构
        
        /// <summary>
        /// BossRush 配置数据类
        /// </summary>
        [Serializable]
        private partial class BossRushConfig
        { // 遗种巢开关 petNestEnabled 见 Config/ConfigPetNest.cs（同一 partial 类）
            public float waveIntervalSeconds = 15f;
            public bool enableRandomBossLoot = true;
            public bool useLegacyBossLootProbabilities = true;
            public bool useInteractBetweenWaves = false;
            public bool lootBoxBlocksBullets = false;
            public int infiniteHellBossesPerWave = 3;
            public float bossStatMultiplier = 1f;
            /// <summary>Boss 生命比例，100 保持原值；仅在生成时应用。</summary>
            public int bossHealthPercent = 100;
            /// <summary>岚潮外溢后原版地图官方敌人的加强留几成（0–100），100 为设计值。</summary>
            public int stormSurgeOfficialStrength = StormSurgeStrengthConfig.DefaultPercent;

            /// <summary>每5波额外休息时间（秒），0=不额外休息</summary>
            public float milestoneRestBonusSeconds = 30f;

            /// <summary>白手起家每波敌人数（1-10，默认3）</summary>
            public int modeDEnemiesPerWave = 3;

            /// <summary>被禁用的 Boss 名称列表（用于 Boss 池筛选）</summary>
            public List<string> disabledBosses = new List<string>();

            /// <summary>Boss 无间炼狱刷新因子（key: boss name, value: factor）</summary>
            public Dictionary<string, float> bossInfiniteHellFactors = new Dictionary<string, float>();

            /// <summary>龙套装冲刺功能开关（默认开启）</summary>
            public bool enableDragonDash = true;

            /// <summary>成就界面快捷键（默认L键，索引对应KeyCode枚举）</summary>
            public int achievementHotkey = (int)UnityEngine.KeyCode.L;

            /// <summary>荒野号角使用狼模型替换坐骑（默认开启）</summary>
            public bool useWolfModelForWildHorn = true;

            /// <summary>死亡亡魂系统开关（默认开启）</summary>
            public bool enableDeathWraithSystem = true;

            /// <summary>每局变异词条系统开关（默认开启，所有 BossRush 模式开局随机抽取词条）</summary>
            public bool enableMutators = true;

            /// <summary>每局变异词条数量（1-10，默认3）</summary>
            public int mutatorCount = 3;

            /// <summary>Mode H 兼容字段。玩法已归入默认内容，运行时恒为开启。</summary>
            public bool modeHEnabled = true;

        }
        
        #endregion
        
        #region 配置字段
        
        /// <summary>模组名称（用于 ModConfig 注册）</summary>
        private const string ModName = "BossRush";

        private const int MutatorCountMin = 1;
        private const int MutatorCountMax = 10;
        
        /// <summary>当前配置实例</summary>
        private BossRushConfig config = new BossRushConfig();
        
        #endregion
        
        #region 配置文件路径

        /// <summary>
        /// 配置文件路径（StreamingAssets/BossRushModConfig.txt）
        /// </summary>
        private static string ConfigFilePath
        {
            get
            {
                try
                {
                    return Path.Combine(Application.streamingAssetsPath, "BossRushModConfig.txt");
                }
                catch
                {
                    return null;
                }
            }
        }
        
        #endregion
        
        #region 配置加载与保存

        /// <summary>
        /// 从本地文件加载配置
        /// </summary>
        private void LoadConfigFromFile()
        {
            try
            {
                string path = ConfigFilePath;
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }

                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    if (!string.IsNullOrEmpty(json))
                    {
                        BossRushConfig loaded = JsonUtility.FromJson<BossRushConfig>(json);
                        if (loaded != null)
                        {
                            loaded.bossInfiniteHellFactors = BossPoolFactorJson.Read(json);
                            if (loaded.waveIntervalSeconds <= 0f)
                            {
                                loaded.waveIntervalSeconds = 15f;
                            }

                            if (json.IndexOf("\"useLegacyBossLootProbabilities\"", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                loaded.useLegacyBossLootProbabilities = true;
                            }

                            if (json.IndexOf("\"bossHealthPercent\"", StringComparison.OrdinalIgnoreCase) < 0)
                                loaded.bossHealthPercent = 100;
                            loaded.bossHealthPercent = Mathf.Clamp(loaded.bossHealthPercent, 10, 200);
                            loaded.stormSurgeOfficialStrength = StormSurgeStrengthConfig.FromFile(json, loaded.stormSurgeOfficialStrength);

                            config = loaded;
                        }
                    }
                }
                else
                {
                    SaveConfigToFile();
                }

                ForceContentSystemSwitchesOn();
            }
            catch (Exception e)
            {
                DevLog("[BossRush] [WARNING] 从本地文件加载配置失败: " + e.Message);
            }
        }

        /// <summary>
        /// 保存配置到本地文件
        /// </summary>
        private void SaveConfigToFile()
        {
            try
            {
                string path = ConfigFilePath;
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }

                if (config == null)
                {
                    config = new BossRushConfig();
                }

                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = BossPoolFactorJson.Write(JsonUtility.ToJson(config, true), config.bossInfiniteHellFactors);
                File.WriteAllText(path, json);
            }
            catch (Exception e)
            {
                DevLog("[BossRush] [WARNING] 保存本地配置失败: " + e.Message);
            }
        }

        /// <summary>
        /// 从 ModConfig 模组加载配置
        /// </summary>
        private void LoadConfigFromModConfig()
        {
            try
            {
                Type optionsManagerType = ModConfigAPI.FindLoadedType("ModConfig.OptionsManager_Mod");
                if (optionsManagerType == null)
                {
                    DevLog("[BossRush] ModConfig.OptionsManager_Mod 类型未找到");
                    return;
                }
                
                DevLog("[BossRush] 找到 ModConfig.OptionsManager_Mod 类型，开始加载配置");

                if (config == null)
                {
                    config = new BossRushConfig();
                }

                float currentWave = config.waveIntervalSeconds;
                string waveKey = ModName + "_waveIntervalSeconds";
                string lootKey = ModName + "_EnableRandomBossLoot";
                string legacyLootKey = ModName + "_UseLegacyBossLootProbabilities";
                string interactKey = ModName + "_UseInteractBetweenWaves";
                string coverKey = ModName + "_LootBoxBlocksBullets";
                string hellBossKey = ModName + "_InfiniteHellBossesPerWave";
                string bossStatKey = ModName + "_BossStatMultiplier";
                string milestoneRestKey = ModName + "_milestoneRestBonusSeconds";
                string deathWraithKey = ModName + "_EnableDeathWraithSystem";
                string mutatorsKey = ModName + "_EnableMutators";
                string mutatorCountKey = ModName + "_MutatorCount";
                MethodInfo loadMethod = optionsManagerType.GetMethod("Load", BindingFlags.Public | BindingFlags.Static);
                if (loadMethod != null)
                {
                    MethodInfo floatLoadMethod = loadMethod.MakeGenericMethod(typeof(float));
                    object waveResult = floatLoadMethod.Invoke(null, new object[] { waveKey, currentWave });
                    float loadedWave = (float)waveResult;

                    if (loadedWave <= 0f)
                    {
                        loadedWave = 15f;
                    }

                    if (loadedWave < 2f)
                    {
                        loadedWave = 2f;
                    }

                    if (loadedWave > 60f)
                    {
                        loadedWave = 60f;
                    }

                    config.waveIntervalSeconds = loadedWave;

                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object lootResult = boolLoadMethod.Invoke(null, new object[] { lootKey, config.enableRandomBossLoot });
                    bool loadedLoot = (bool)lootResult;
                    config.enableRandomBossLoot = loadedLoot;

                    object legacyLootResult = boolLoadMethod.Invoke(null, new object[] { legacyLootKey, config.useLegacyBossLootProbabilities });
                    bool loadedLegacyLoot = (bool)legacyLootResult;
                    config.useLegacyBossLootProbabilities = loadedLegacyLoot;

                    object interactResult = boolLoadMethod.Invoke(null, new object[] { interactKey, config.useInteractBetweenWaves });
                    bool loadedInteract = (bool)interactResult;
                    config.useInteractBetweenWaves = loadedInteract;

                    object coverResult = boolLoadMethod.Invoke(null, new object[] { coverKey, config.lootBoxBlocksBullets });
                    bool loadedCover = (bool)coverResult;
                    config.lootBoxBlocksBullets = loadedCover;

                    MethodInfo intLoadMethod = loadMethod.MakeGenericMethod(typeof(int));
                    config.bossHealthPercent = Mathf.Clamp((int)intLoadMethod.Invoke(null,
                        new object[] { ModName + "_BossHealthPercent", config.bossHealthPercent }), 10, 200);
                    int currentHell = config.infiniteHellBossesPerWave;
                    object hellResult = intLoadMethod.Invoke(null, new object[] { hellBossKey, currentHell });
                    int loadedHell = (int)hellResult;
                    if (loadedHell < 1)
                    {
                        loadedHell = 1;
                    }
                    if (loadedHell > 10)
                    {
                        loadedHell = 10;
                    }
                    config.infiniteHellBossesPerWave = loadedHell;

                    float currentBossStat = config.bossStatMultiplier;
                    object bossStatResult = floatLoadMethod.Invoke(null, new object[] { bossStatKey, currentBossStat });
                    float loadedBossStat = (float)bossStatResult;
                    if (loadedBossStat < 0.1f)
                    {
                        loadedBossStat = 0.1f;
                    }
                    if (loadedBossStat > 10f)
                    {
                        loadedBossStat = 10f;
                    }
                    config.bossStatMultiplier = loadedBossStat;

                    // 加载每5波额外休息时间
                    float currentMilestone = config.milestoneRestBonusSeconds;
                    object milestoneResult = floatLoadMethod.Invoke(null, new object[] { milestoneRestKey, currentMilestone });
                    float loadedMilestone = (float)milestoneResult;
                    if (loadedMilestone < 0f)
                    {
                        loadedMilestone = 0f;
                    }
                    if (loadedMilestone > 120f)
                    {
                        loadedMilestone = 120f;
                    }
                    config.milestoneRestBonusSeconds = loadedMilestone;

                    // 加载 Mode D 每波敌人数
                    string modeDKey = ModName + "_ModeDEnemiesPerWave";
                    int currentModeD = config.modeDEnemiesPerWave;
                    object modeDResult = intLoadMethod.Invoke(null, new object[] { modeDKey, currentModeD });
                    int loadedModeD = (int)modeDResult;
                    if (loadedModeD < 1)
                    {
                        loadedModeD = 1;
                    }
                    if (loadedModeD > 10)
                    {
                        loadedModeD = 10;
                    }
                    config.modeDEnemiesPerWave = loadedModeD;

                    // 加载龙套装冲刺开关
                    string dragonDashKey = ModName + "_EnableDragonDash";
                    object dragonDashResult = boolLoadMethod.Invoke(null, new object[] { dragonDashKey, config.enableDragonDash });
                    bool loadedDragonDash = (bool)dragonDashResult;
                    config.enableDragonDash = loadedDragonDash;

                    // 加载成就界面快捷键
                    string achievementHotkeyKey = ModName + "_AchievementHotkey";
                    int currentHotkey = config.achievementHotkey;
                    object hotkeyResult = intLoadMethod.Invoke(null, new object[] { achievementHotkeyKey, currentHotkey });
                    int loadedHotkey = (int)hotkeyResult;
                    config.achievementHotkey = loadedHotkey;
                    LoadModeGAbandonHotkeyFromModConfig(intLoadMethod);

                    // 加载荒野号角狼模型开关
                    string wolfModelKey = ModName + "_UseWolfModelForWildHorn";
                    object wolfModelResult = boolLoadMethod.Invoke(null, new object[] { wolfModelKey, config.useWolfModelForWildHorn });
                    bool loadedWolfModel = (bool)wolfModelResult;
                    config.useWolfModelForWildHorn = loadedWolfModel;

                    object deathWraithResult = boolLoadMethod.Invoke(null, new object[] { deathWraithKey, config.enableDeathWraithSystem });
                    bool loadedDeathWraith = (bool)deathWraithResult;
                    config.enableDeathWraithSystem = loadedDeathWraith;

                    object mutatorsResult = boolLoadMethod.Invoke(null, new object[] { mutatorsKey, config.enableMutators });
                    bool loadedMutators = (bool)mutatorsResult;
                    config.enableMutators = loadedMutators;

                    object mutatorCountResult = intLoadMethod.Invoke(null, new object[] { mutatorCountKey, config.mutatorCount });
                    int loadedMutatorCount = ClampMutatorCount((int)mutatorCountResult);
                    config.mutatorCount = loadedMutatorCount;

                    // Mode H 是恒开内容系统；保留旧键只为兼容，不再读取历史 false。
                    // 恒开的内容总开关不读取历史 false；随机事件保留玩家选择，
                    // 读回来会把玩家永久关在系统外面（UI 已撤，无处改回）。
                    LoadRandomEventsConfigFromModConfig(intLoadMethod, boolLoadMethod);
                    StormSurgeStrengthConfig.Load(ModName, intLoadMethod, ref config.stormSurgeOfficialStrength);
                    DevLog("[BossRush] 从 ModConfig 加载配置: waveIntervalSeconds=" + loadedWave + ", enableRandomBossLoot=" + loadedLoot + ", useLegacyBossLootProbabilities=" + loadedLegacyLoot + ", useInteractBetweenWaves=" + loadedInteract + ", lootBoxBlocksBullets=" + loadedCover + ", infiniteHellBossesPerWave=" + loadedHell + ", bossStatMultiplier=" + loadedBossStat + ", milestoneRestBonusSeconds=" + loadedMilestone + ", modeDEnemiesPerWave=" + loadedModeD + ", enableDragonDash=" + loadedDragonDash + ", achievementHotkey=" + loadedHotkey + ", useWolfModelForWildHorn=" + loadedWolfModel + ", enableDeathWraithSystem=" + loadedDeathWraith + ", enableMutators=" + loadedMutators + ", mutatorCount=" + loadedMutatorCount);
                }
                else
                {
                    DevLog("[BossRush] 未找到 Load 方法");
                }
            }
            catch (Exception ex)
            {
                DevLog("[BossRush] LoadConfigFromModConfig 失败: " + ex.Message);
            }
        }

        private bool TryLoadSingleModConfigValue(string changedKey)
        {
            try
            {
                if (string.IsNullOrEmpty(changedKey))
                {
                    return false;
                }

                Type optionsManagerType = ModConfigAPI.FindLoadedType("ModConfig.OptionsManager_Mod");
                if (optionsManagerType == null)
                {
                    return false;
                }

                if (config == null)
                {
                    config = new BossRushConfig();
                }

                MethodInfo loadMethod = optionsManagerType.GetMethod("Load", BindingFlags.Public | BindingFlags.Static);
                if (loadMethod == null)
                {
                    DevLog("[BossRush] 未找到 Load 方法");
                    return false;
                }

                string waveKey = ModName + "_waveIntervalSeconds";
                if (changedKey == waveKey)
                {
                    MethodInfo floatLoadMethod = loadMethod.MakeGenericMethod(typeof(float));
                    object waveResult = floatLoadMethod.Invoke(null, new object[] { waveKey, config.waveIntervalSeconds });
                    float loadedWave = Mathf.Clamp((float)waveResult, 2f, 60f);
                    config.waveIntervalSeconds = loadedWave;
                    return true;
                }

                string lootKey = ModName + "_EnableRandomBossLoot";
                if (changedKey == lootKey)
                {
                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object lootResult = boolLoadMethod.Invoke(null, new object[] { lootKey, config.enableRandomBossLoot });
                    config.enableRandomBossLoot = (bool)lootResult;
                    return true;
                }

                string legacyLootKey = ModName + "_UseLegacyBossLootProbabilities";
                if (changedKey == legacyLootKey)
                {
                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object legacyLootResult = boolLoadMethod.Invoke(null, new object[] { legacyLootKey, config.useLegacyBossLootProbabilities });
                    config.useLegacyBossLootProbabilities = (bool)legacyLootResult;
                    return true;
                }

                string interactKey = ModName + "_UseInteractBetweenWaves";
                if (changedKey == interactKey)
                {
                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object interactResult = boolLoadMethod.Invoke(null, new object[] { interactKey, config.useInteractBetweenWaves });
                    config.useInteractBetweenWaves = (bool)interactResult;
                    return true;
                }

                string coverKey = ModName + "_LootBoxBlocksBullets";
                if (changedKey == coverKey)
                {
                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object coverResult = boolLoadMethod.Invoke(null, new object[] { coverKey, config.lootBoxBlocksBullets });
                    config.lootBoxBlocksBullets = (bool)coverResult;
                    return true;
                }

                string hellBossKey = ModName + "_InfiniteHellBossesPerWave";
                if (changedKey == hellBossKey)
                {
                    MethodInfo intLoadMethod = loadMethod.MakeGenericMethod(typeof(int));
                    object hellResult = intLoadMethod.Invoke(null, new object[] { hellBossKey, config.infiniteHellBossesPerWave });
                    int loadedHell = Mathf.Clamp((int)hellResult, 1, 10);
                    config.infiniteHellBossesPerWave = loadedHell;
                    return true;
                }

                string bossStatKey = ModName + "_BossStatMultiplier";
                if (changedKey == bossStatKey)
                {
                    MethodInfo floatLoadMethod = loadMethod.MakeGenericMethod(typeof(float));
                    object bossStatResult = floatLoadMethod.Invoke(null, new object[] { bossStatKey, config.bossStatMultiplier });
                    float loadedBossStat = Mathf.Clamp((float)bossStatResult, 0.1f, 10f);
                    config.bossStatMultiplier = loadedBossStat;
                    return true;
                }

                if (changedKey == ModName + "_BossHealthPercent")
                {
                    config.bossHealthPercent = Mathf.Clamp((int)loadMethod.MakeGenericMethod(typeof(int)).Invoke(null,
                        new object[] { changedKey, config.bossHealthPercent }), 10, 200);
                    return true;
                }

                string milestoneRestKey = ModName + "_milestoneRestBonusSeconds";
                if (changedKey == milestoneRestKey)
                {
                    MethodInfo floatLoadMethod = loadMethod.MakeGenericMethod(typeof(float));
                    object milestoneResult = floatLoadMethod.Invoke(null, new object[] { milestoneRestKey, config.milestoneRestBonusSeconds });
                    float loadedMilestone = Mathf.Clamp((float)milestoneResult, 0f, 120f);
                    config.milestoneRestBonusSeconds = loadedMilestone;
                    return true;
                }

                string modeDKey = ModName + "_ModeDEnemiesPerWave";
                if (changedKey == modeDKey)
                {
                    MethodInfo intLoadMethod = loadMethod.MakeGenericMethod(typeof(int));
                    object modeDResult = intLoadMethod.Invoke(null, new object[] { modeDKey, config.modeDEnemiesPerWave });
                    int loadedModeD = Mathf.Clamp((int)modeDResult, 1, 10);
                    config.modeDEnemiesPerWave = loadedModeD;
                    return true;
                }

                string dragonDashKey = ModName + "_EnableDragonDash";
                if (changedKey == dragonDashKey)
                {
                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object dragonDashResult = boolLoadMethod.Invoke(null, new object[] { dragonDashKey, config.enableDragonDash });
                    config.enableDragonDash = (bool)dragonDashResult;
                    return true;
                }

                string achievementHotkeyKey = ModName + "_AchievementHotkey";
                if (changedKey == achievementHotkeyKey)
                {
                    MethodInfo intLoadMethod = loadMethod.MakeGenericMethod(typeof(int));
                    object hotkeyResult = intLoadMethod.Invoke(null, new object[] { achievementHotkeyKey, config.achievementHotkey });
                    config.achievementHotkey = (int)hotkeyResult;
                    return true;
                }

                if (TryLoadModeGAbandonHotkeySingleModConfigValue(changedKey, loadMethod)) return true;

                string wolfModelKey = ModName + "_UseWolfModelForWildHorn";
                if (changedKey == wolfModelKey)
                {
                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object wolfModelResult = boolLoadMethod.Invoke(null, new object[] { wolfModelKey, config.useWolfModelForWildHorn });
                    config.useWolfModelForWildHorn = (bool)wolfModelResult;
                    return true;
                }

                string deathWraithKey = ModName + "_EnableDeathWraithSystem";
                if (changedKey == deathWraithKey)
                {
                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object deathWraithResult = boolLoadMethod.Invoke(null, new object[] { deathWraithKey, config.enableDeathWraithSystem });
                    config.enableDeathWraithSystem = (bool)deathWraithResult;
                    return true;
                }

                string mutatorsKey = ModName + "_EnableMutators";
                if (changedKey == mutatorsKey)
                {
                    MethodInfo boolLoadMethod = loadMethod.MakeGenericMethod(typeof(bool));
                    object mutatorsResult = boolLoadMethod.Invoke(null, new object[] { mutatorsKey, config.enableMutators });
                    config.enableMutators = (bool)mutatorsResult;
                    return true;
                }

                string mutatorCountKey = ModName + "_MutatorCount";
                if (changedKey == mutatorCountKey)
                {
                    MethodInfo intLoadMethod = loadMethod.MakeGenericMethod(typeof(int));
                    object mutatorCountResult = intLoadMethod.Invoke(null, new object[] { mutatorCountKey, config.mutatorCount });
                    config.mutatorCount = ClampMutatorCount((int)mutatorCountResult);
                    return true;
                }

                string modeHSingleKey = ModName + "_ModeHEnabled";
                if (changedKey == modeHSingleKey)
                {
                    // Mode H 是恒开内容系统；单键刷新也不得把历史 false 灌回运行时。
                    config.modeHEnabled = true;
                    return true;
                }
                if (TryLoadPetNestSingleModConfigValue(changedKey, loadMethod)) return true;
                if (TryLoadDailyReportSingleModConfigValue(changedKey, loadMethod)) return true;
                if (TryLoadCodexSingleModConfigValue(changedKey, loadMethod)) return true;
                if (TryLoadAffixForgeSingleModConfigValue(changedKey, loadMethod)) return true;
                if (TryLoadRandomEventsSingleModConfigValue(changedKey, loadMethod)) return true;
                return StormSurgeStrengthConfig.TryLoad(ModName, changedKey, loadMethod, ref config.stormSurgeOfficialStrength);
            }
            catch (Exception ex)
            {
                DevLog("[BossRush] TryLoadSingleModConfigValue 失败: " + changedKey + ", " + ex.Message);
            }

            return false;
        }

        #endregion
        
        #region ModConfig 事件处理
        
        /// <summary>
        /// ModConfig 配置变更事件处理
        /// </summary>
        /// <param name="changedKey">变更的配置键</param>
        private void OnModConfigOptionsChanged(string changedKey)
        {
            try
            {
                if (!IsHandledModConfigOptionKey(changedKey))
                {
                    return;
                }

                LogModConfigOptionChanged(changedKey);

                if (TryLoadSingleModConfigValue(changedKey))
                {
                    SaveConfigToFile();
                    ApplyPostModConfigOptionChange(changedKey);
                    DevLog("[BossRush] 配置已更新并保存到本地文件");
                }

                // 基础波次间隔允许立即更新当前倒计时；
                // 每5波额外休息时间只在下一次命中里程碑波次时生效，不影响本次已开始的休息阶段。
                if (changedKey == ModName + "_waveIntervalSeconds" && waitingForNextWave)
                {
                    DevLog("[BossRush] 波次间隔配置在倒计时过程中被修改，静默重算下一波倒计时");
                    StartNextWaveCountdown(false, true);
                }
            }
            catch (Exception ex)
            {
                DevLog("[BossRush] OnModConfigOptionsChanged 失败: " + ex.Message);
            }
        }

        // IsHandledModConfigOptionKey 已提取至 Config/ConfigModConfigKeys.cs（同一 partial 类），
        // 拆开只为单文件行数预算。新增配置项必须在那张白名单里登记。

        private void LogModConfigOptionChanged(string changedKey)
        {
            if (changedKey == ModName + "_EnableDragonDash")
            {
                DevLog("[BossRush] 检测到龙套装冲刺配置变更");
                return;
            }

            if (changedKey == ModName + "_UseWolfModelForWildHorn")
            {
                DevLog("[BossRush] 检测到荒野号角狼模型配置变更");
                return;
            }

            if (changedKey == ModName + "_EnableDeathWraithSystem")
            {
                DevLog("[BossRush] 检测到死亡亡魂系统配置变更");
                return;
            }

            if (changedKey == ModName + "_EnableMutators")
            {
                DevLog("[BossRush] 检测到变异词条系统配置变更");
                return;
            }

            DevLog("[BossRush] 检测到配置变更: " + changedKey);
        }

        private void ApplyPostModConfigOptionChange(string changedKey)
        {
            if (changedKey == ModName + "_EnableRandomBossLoot" ||
                changedKey == ModName + "_UseLegacyBossLootProbabilities")
            {
                RefreshBossRushLootboxPathTrackingForTrackedBosses();
                return;
            }

            if (changedKey == ModName + "_EnableDeathWraithSystem")
            {
                HandleDeathWraithConfigChanged_DeathWraith();
                return;
            }

            if (changedKey == ModName + "_EnableMutators")
            {
                if (config != null && !config.enableMutators)
                {
                    ClearMutatorsForMode("Config");
                }
                return;
            }

            if (changedKey == ModName + "_InfiniteHellBossesPerWave" &&
                infiniteHellMode &&
                config != null &&
                config.infiniteHellBossesPerWave > 0)
            {
                bossesPerWave = config.infiniteHellBossesPerWave;
                DevLog("[BossRush] 无间炼狱每波Boss数量已同步更新: " + bossesPerWave);
            }
        }

        /// <summary>
        /// 设置 ModConfig 配置项（注册到 ModConfig 模组）
        /// </summary>
        private void SetupModConfig()
        {
            try
            {
                Type modBehaviourType = ModConfigAPI.FindLoadedType("ModConfig.ModBehaviour");
                if (modBehaviourType == null)
                {
                    DevLog("[BossRush] ModConfig.ModBehaviour 类型未找到，ModConfig 可能未安装");
                    return;
                }
                
                DevLog("[BossRush] 找到 ModConfig.ModBehaviour 类型，开始注册配置项");
                
                // 注册配置变更事件监听
                MethodInfo addDelegateMethod = modBehaviourType.GetMethod("AddOnOptionsChangedDelegate", BindingFlags.Public | BindingFlags.Static);
                if (addDelegateMethod != null)
                {
                    Action<string> handler = new Action<string>(OnModConfigOptionsChanged);
                    addDelegateMethod.Invoke(null, new object[] { handler });
                    DevLog("[BossRush] 已注册配置变更事件监听");
                }

                if (config == null)
                {
                    config = new BossRushConfig();
                }

                MethodInfo addSliderMethod = modBehaviourType.GetMethod("AddInputWithSlider", BindingFlags.Public | BindingFlags.Static);
                MethodInfo addBoolMethod = modBehaviourType.GetMethod("AddBoolDropdownList", BindingFlags.Public | BindingFlags.Static);

                // ========== 开关类配置 ==========
                
                // Boss 掉落随机化（时间加成）
                try
                {
                    string lootKey = ModName + "_EnableRandomBossLoot";
                    string lootLabel = ModConfigOptionLocalization.Label(lootKey, "随机 Boss 战利品（血越厚、杀得越快，品质越好）", "Random Boss loot (tougher bosses and faster kills roll better)");
                    
                    if (addBoolMethod != null)
                    {
                        BossRushPackOptions.Add(addBoolMethod, new object[] { ModName, lootKey, lootLabel, config.enableRandomBossLoot });
                        DevLog("[BossRush] 随机掉落配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册随机掉落配置项失败: " + ex.Message);
                }

                // 标准 Boss 战利品原版概率掉落
                try
                {
                    string legacyLootKey = ModName + "_UseLegacyBossLootProbabilities";
                    string legacyLootLabel = ModConfigOptionLocalization.Label(legacyLootKey, "战利品用原版品质分布（生命超过 250 的 Boss 保底 1 件 Q5+）", "Vanilla loot quality odds (bosses over 250 HP guarantee one Q5+)");

                    if (addBoolMethod != null)
                    {
                        BossRushPackOptions.Add(addBoolMethod, new object[] { ModName, legacyLootKey, legacyLootLabel, config.useLegacyBossLootProbabilities });
                        DevLog("[BossRush] 原版战利品概率配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册原版战利品概率配置项失败: " + ex.Message);
                }

                // Boss 掉落箱作为掩体
                try
                {
                    string coverKey = ModName + "_LootBoxBlocksBullets";
                    string coverLabel = ModConfigOptionLocalization.Label(coverKey, "Boss掉落箱作为掩体（挡子弹）", "Boss loot box blocks bullets");
                    
                    if (addBoolMethod != null)
                    {
                        BossRushPackOptions.Add(addBoolMethod, new object[] { ModName, coverKey, coverLabel, config.lootBoxBlocksBullets });
                        DevLog("[BossRush] 掉落箱掩体配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册掉落箱掩体配置项失败: " + ex.Message);
                }

                // 波次间使用交互点开启下一波
                try
                {
                    string interactKey = ModName + "_UseInteractBetweenWaves";
                    string interactLabel = ModConfigOptionLocalization.Label(interactKey, "波次间改为手动在路牌开下一波", "Start the next wave manually at the signpost");
                    
                    if (addBoolMethod != null)
                    {
                        BossRushPackOptions.Add(addBoolMethod, new object[] { ModName, interactKey, interactLabel, config.useInteractBetweenWaves });
                        DevLog("[BossRush] 波次交互配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册波次交互配置项失败: " + ex.Message);
                }

                // 龙套装：双击冲刺
                try
                {
                    string dragonDashKey = ModName + "_EnableDragonDash";
                    string dragonDashLabel = ModConfigOptionLocalization.Label(dragonDashKey, "龙套装：双击冲刺", "Dragon Set: Double-tap Dash");
                    
                    if (addBoolMethod != null)
                    {
                        BossRushPackOptions.Add(addBoolMethod, new object[] { ModName, dragonDashKey, dragonDashLabel, config.enableDragonDash });
                        DevLog("[BossRush] 龙套装冲刺配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册龙套装冲刺配置项失败: " + ex.Message);
                }

                // 荒野号角使用狼模型
                try
                {
                    string wolfModelKey = ModName + "_UseWolfModelForWildHorn";
                    string wolfModelLabel = ModConfigOptionLocalization.Label(wolfModelKey, "荒野号角：使用狼模型", "Wild Horn: Use Wolf Model");
                    
                    if (addBoolMethod != null)
                    {
                        BossRushPackOptions.Add(addBoolMethod, new object[] { ModName, wolfModelKey, wolfModelLabel, config.useWolfModelForWildHorn });
                        DevLog("[BossRush] 荒野号角狼模型配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册荒野号角狼模型配置项失败: " + ex.Message);
                }

                // 死亡亡魂系统
                try
                {
                    string deathWraithKey = ModName + "_EnableDeathWraithSystem";
                    string deathWraithLabel = ModConfigOptionLocalization.Label(deathWraithKey, "死亡亡魂系统", "Death Wraith System");

                    if (addBoolMethod != null)
                    {
                        BossRushPackOptions.Add(addBoolMethod, new object[] { ModName, deathWraithKey, deathWraithLabel, config.enableDeathWraithSystem });
                        DevLog("[BossRush] 死亡亡魂配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册死亡亡魂配置项失败: " + ex.Message);
                }

                // 变异词条系统：默认开启，玩家可在此关闭
                try
                {
                    string mutatorsKey = ModName + "_EnableMutators";
                    string mutatorsLabel = ModConfigOptionLocalization.Label(mutatorsKey, "每局变异词条系统", "Run Mutators");

                    if (addBoolMethod != null)
                    {
                        BossRushPackOptions.Add(addBoolMethod, new object[] { ModName, mutatorsKey, mutatorsLabel, config.enableMutators });
                        DevLog("[BossRush] 变异词条配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册变异词条配置项失败: " + ex.Message);
                }

                // 遗种巢 / 日报 / 图鉴 / 词缀锻造 / 鸭王征程 /
                // 竞技场后山 / Mode H 是默认内容，总开关不再
                // 暴露给玩家（恒为开启，见 Config/ConfigContentSystemSwitches.cs）。
                // 频率档这类调参旋钮照常暴露。
                RegisterRandomEventsModConfigOptions(addSliderMethod, addBoolMethod);
                StormSurgeStrengthConfig.Register(ModName, addSliderMethod, config.stormSurgeOfficialStrength);
                // ========== 数值滑条类配置 ==========
                
                // 波次间休息时间
                try
                {
                    float waveValue = Mathf.Clamp(config.waveIntervalSeconds, 2f, 60f);
                    config.waveIntervalSeconds = waveValue;
                    
                    string waveLabel = L10n.T("波次间休息时间(秒)", "Wave Interval (seconds)");
                    string waveKey = ModName + "_waveIntervalSeconds";
                    
                    if (addSliderMethod != null)
                    {
                        BossRushPackOptions.Add(addSliderMethod, new object[] { ModName, waveKey, waveLabel, typeof(float), waveValue, new Vector2(2f, 60f) });
                        DevLog("[BossRush] 波次间隔配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册波次间隔配置项失败: " + ex.Message);
                }

                // 每5波额外休息时间
                try
                {
                    float milestoneValue = Mathf.Clamp(config.milestoneRestBonusSeconds, 0f, 120f);
                    config.milestoneRestBonusSeconds = milestoneValue;

                    string milestoneLabel = L10n.T("每5波额外休息时间(秒)", "Milestone rest bonus (seconds)");
                    string milestoneKey = ModName + "_milestoneRestBonusSeconds";

                    if (addSliderMethod != null)
                    {
                        BossRushPackOptions.Add(addSliderMethod, new object[] { ModName, milestoneKey, milestoneLabel, typeof(float), milestoneValue, new Vector2(0f, 120f) });
                        DevLog("[BossRush] 每5波额外休息配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册每5波额外休息配置项失败: " + ex.Message);
                }

                // Boss 全局数值倍率
                try
                {
                    float bossStatValue = Mathf.Clamp(config.bossStatMultiplier, 0.1f, 10f);
                    config.bossStatMultiplier = bossStatValue;
                    
                    string bossStatLabel = L10n.T("Boss 数值倍率（血量、伤害、反应；伤害最高 3 倍）", "Boss stat multiplier (HP, damage, reaction; damage caps at 3x)");
                    string bossStatKey = ModName + "_BossStatMultiplier";
                    
                    if (addSliderMethod != null)
                    {
                        BossRushPackOptions.Add(addSliderMethod, new object[] { ModName, bossStatKey, bossStatLabel, typeof(float), bossStatValue, new Vector2(0.1f, 10f) });
                        DevLog("[BossRush] Boss数值倍率配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册Boss数值倍率配置项失败: " + ex.Message);
                }

                try
                {
                    config.bossHealthPercent = Mathf.Clamp(config.bossHealthPercent, 10, 200);
                    if (addSliderMethod != null)
                        BossRushPackOptions.Add(addSliderMethod, new object[] { ModName, ModName + "_BossHealthPercent",
                            L10n.T("Boss 生命比例（%，100 为原样，新生成生效）", "Boss HP (% of normal, 100 = unchanged; new spawns)"),
                            typeof(int), config.bossHealthPercent, new Vector2(10f, 200f) });
                }
                catch (Exception ex) { DevLog("[BossRush] 注册 Boss 生命比例失败: " + ex.Message); }

                // 无间炼狱每波 Boss 数量
                try
                {
                    int hellValue = Mathf.Clamp(config.infiniteHellBossesPerWave, 1, 10);
                    config.infiniteHellBossesPerWave = hellValue;
                    
                    string hellLabel = L10n.T("无间炼狱：每波Boss数量", "Infinite Hell: bosses per wave");
                    string hellKey = ModName + "_InfiniteHellBossesPerWave";
                    
                    if (addSliderMethod != null)
                    {
                        BossRushPackOptions.Add(addSliderMethod, new object[] { ModName, hellKey, hellLabel, typeof(int), hellValue, new Vector2(1f, 10f) });
                        DevLog("[BossRush] 无间炼狱Boss数配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册无间炼狱Boss数配置项失败: " + ex.Message);
                }

                // 白手起家每波敌人数
                try
                {
                    int modeDValue = Mathf.Clamp(config.modeDEnemiesPerWave, 1, 10);
                    config.modeDEnemiesPerWave = modeDValue;
                    
                    string modeDLabel = L10n.T("白手起家：每波敌人数", "From Scratch: enemies per wave");
                    string modeDKey = ModName + "_ModeDEnemiesPerWave";
                    
                    if (addSliderMethod != null)
                    {
                        BossRushPackOptions.Add(addSliderMethod, new object[] { ModName, modeDKey, modeDLabel, typeof(int), modeDValue, new Vector2(1f, 10f) });
                        DevLog("[BossRush] 白手起家敌人数配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册白手起家敌人数配置项失败: " + ex.Message);
                }

                // 变异词条数量
                try
                {
                    int mutatorCountValue = ClampMutatorCount(config.mutatorCount);
                    config.mutatorCount = mutatorCountValue;

                    string mutatorCountLabel = L10n.T("每局变异词条数量", "Run Mutator Count");
                    string mutatorCountKey = ModName + "_MutatorCount";

                    if (addSliderMethod != null)
                    {
                        BossRushPackOptions.Add(addSliderMethod, new object[] { ModName, mutatorCountKey, mutatorCountLabel, typeof(int), mutatorCountValue, new Vector2(MutatorCountMin, MutatorCountMax) });
                        DevLog("[BossRush] 变异词条数量配置项注册成功");
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册变异词条数量配置项失败: " + ex.Message);
                }

                // ========== 按键配置 ==========
                
                // 成就界面快捷键
                try
                {
                    MethodInfo addDropdownMethod = modBehaviourType.GetMethod("AddDropdownList", BindingFlags.Public | BindingFlags.Static);
                    if (addDropdownMethod != null)
                    {
                        string hotkeyKey = ModName + "_AchievementHotkey";
                        string hotkeyLabel = ModConfigOptionLocalization.Label(hotkeyKey, "成就面板热键", "Achievement panel hotkey");
                        
                        // 创建按键选项列表
                        var hotkeyOptions = new System.Collections.Generic.SortedDictionary<string, object>();
                        hotkeyOptions.Add("L", (int)UnityEngine.KeyCode.L);
                        hotkeyOptions.Add("K", (int)UnityEngine.KeyCode.K);
                        hotkeyOptions.Add("J", (int)UnityEngine.KeyCode.J);
                        hotkeyOptions.Add("H", (int)UnityEngine.KeyCode.H);
                        hotkeyOptions.Add("G", (int)UnityEngine.KeyCode.G);
                        hotkeyOptions.Add("Y", (int)UnityEngine.KeyCode.Y);
                        hotkeyOptions.Add("U", (int)UnityEngine.KeyCode.U);
                        hotkeyOptions.Add("O", (int)UnityEngine.KeyCode.O);
                        hotkeyOptions.Add("P", (int)UnityEngine.KeyCode.P);
                        hotkeyOptions.Add("F5", (int)UnityEngine.KeyCode.F5);
                        hotkeyOptions.Add("F6", (int)UnityEngine.KeyCode.F6);
                        hotkeyOptions.Add("F7", (int)UnityEngine.KeyCode.F7);
                        hotkeyOptions.Add("F8", (int)UnityEngine.KeyCode.F8);
                        // 「禁用」存 0（KeyCode.None）：成就与宿命回响两处轮询都按 <= 0 早返，不退回默认键
                        hotkeyOptions.Add(L10n.T("禁用", "None"), (int)UnityEngine.KeyCode.None);
                        
                        BossRushPackOptions.Add(addDropdownMethod, new object[] { ModName, hotkeyKey, hotkeyLabel, hotkeyOptions, typeof(int), config.achievementHotkey });
                        DevLog("[BossRush] 成就界面快捷键配置项注册成功");
                        RegisterModeGAbandonHotkeyDropdown(addDropdownMethod, hotkeyOptions);
                    }
                }
                catch (Exception ex)
                {
                    DevLog("[BossRush] 注册成就界面快捷键配置项失败: " + ex.Message);
                }

            }
            catch (Exception ex)
            {
                DevLog("[BossRush] SetupModConfig 失败: " + ex.Message);
                DevLog("[BossRush] 堆栈: " + ex.StackTrace);
            }
        }

        #endregion
        
        #region 配置访问方法

        internal float GetBossHealthMultiplier()
        {
            return config != null ? Mathf.Clamp(config.bossHealthPercent, 10, 200) * 0.01f : 1f;
        }

        private int ClampMutatorCount(int value)
        {
            return Mathf.Clamp(value, MutatorCountMin, MutatorCountMax);
        }
        
        /// <summary>
        /// 获取波次间隔时间（秒）
        /// </summary>
        /// <returns>波次间隔时间，范围 2-60 秒</returns>
        internal float GetWaveIntervalSeconds()
        {
            float value = 15f;
            if (config != null)
            {
                value = float.IsNaN(config.waveIntervalSeconds) ? value : config.waveIntervalSeconds;
            }

            if (value < 2f)
            {
                value = 2f;
            }

            if (value > 60f)
            {
                value = 60f;
            }

            return value;
        }

        /// <summary>
        /// 获取每5波额外休息时间（秒）
        /// </summary>
        /// <returns>额外休息时间，范围 0-120 秒</returns>
        internal float GetMilestoneRestBonusSeconds()
        {
            float value = 30f;
            if (config != null)
            {
                value = float.IsNaN(config.milestoneRestBonusSeconds) ? value : config.milestoneRestBonusSeconds;
            }

            if (value < 0f)
            {
                value = 0f;
            }

            if (value > 120f)
            {
                value = 120f;
            }

            return value;
        }

        /// <summary>
        /// 获取荒野号角是否使用狼模型
        /// </summary>
        /// <returns>true 使用狼模型，false 使用原版马匹模型</returns>
        public bool GetUseWolfModelForWildHorn()
        {
            if (config != null)
            {
                return config.useWolfModelForWildHorn;
            }
            return true; // 默认开启
        }

        /// <summary>
        /// 获取死亡亡魂系统是否启用
        /// </summary>
        /// <returns>true 启用，false 关闭</returns>
        private bool IsDeathWraithSystemEnabled()
        {
            if (config != null)
            {
                return config.enableDeathWraithSystem;
            }
            return true;
        }

        /// <summary>Mode H 入口总开关的唯一只读入口（§24.1）：no-throw，缺配置返回 false，
        /// 禁止反射私有字段或把开关缓存进 ModeHConfig / 存档。</summary>
        internal bool IsModeHConfiguredEnabled()
        {
            try
            {
                return config != null && config.modeHEnabled && BossRushPacks.IsOn(BossRushPackIds.Challenge);
            }
            catch (Exception)
            {
                return false;
            }
        }


        #endregion
    }
}
