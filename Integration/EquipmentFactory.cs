// ============================================================================
// EquipmentFactory.cs - 自定义装备/武器工厂
// ============================================================================
// 模块说明：
//   提供简单的 API 从 AssetBundle 加载自定义装备、武器和Buff
//   支持自动扫描目录加载所有资源包
//
// ============================================================================
// 资源文件要求（放在 Assets/Equipment/ 目录下）：
// ============================================================================
//
//   BossRush/Assets/Equipment/
//   ├── my_equipment          # 可包含多个装备/武器的 AssetBundle（无扩展名）
//   └── ...
//
// ============================================================================
// Prefab 命名规范（重要！）：
// ============================================================================
//
//   格式：{自定义名}_{类型}_{后缀}
//
//   【装备类】
//   | Prefab 类型 | 命名格式                | 示例                    |
//   |-------------|-------------------------|-------------------------|
//   | 头盔物品    | {名称}_Helmet_Item      | MyGear_Helmet_Item      |
//   | 头盔模型    | {名称}_Helmet_Model     | MyGear_Helmet_Model     |
//   | 护甲物品    | {名称}_Armor_Item       | MyGear_Armor_Item       |
//   | 护甲模型    | {名称}_Armor_Model      | MyGear_Armor_Model      |
//   | 背包物品    | {名称}_Backpack_Item    | MyGear_Backpack_Item    |
//   | 背包模型    | {名称}_Backpack_Model   | MyGear_Backpack_Model   |
//   | 面罩物品    | {名称}_FaceMask_Item    | MyGear_FaceMask_Item    |
//   | 面罩模型    | {名称}_FaceMask_Model   | MyGear_FaceMask_Model   |
//   | 耳机物品    | {名称}_Headset_Item     | MyGear_Headset_Item     |
//   | 耳机模型    | {名称}_Headset_Model    | MyGear_Headset_Model    |
//   | 图腾物品    | {名称}_Totem_Item       | FlightTotem_Lv1_Item    |
//   | 图腾模型    | {名称}_Totem_Model      | FlightTotem_Lv1_Model   |
//
//   【武器类】
//   | Prefab 类型 | 命名格式                | 示例                    |
//   |-------------|-------------------------|-------------------------|
//   | 枪械物品    | {名称}_Gun_Item         | Dragon_Gun_Item         |
//   | 枪械模型    | {名称}_Gun_Model        | Dragon_Gun_Model（可选）|
//   | 子弹预制体  | {名称}_Bullet           | Dragon_Bullet           |
//   | Buff预制体  | {名称}_Buff             | Dragon_Buff             |
//
//   自动匹配规则：
//   - Dragon_Gun_Item 自动匹配 Dragon_Gun_Model、Dragon_Bullet、Dragon_Buff
//   - 武器的 Buff 和 Bullet 会自动注入到 ItemSetting_Gun 组件
//
// ============================================================================
// Unity 中 Prefab 配置要求：
// ============================================================================
//
// 【装备 Item Prefab】必须配置：
//   - Item 组件
//   - typeID：唯一ID（建议 600000+）
//   - ⚠️ 不需要配置 tags，代码会自动添加！
//
// 【图腾 Item Prefab】必须配置：
//   - Item 组件
//   - typeID：唯一ID（建议 600100+）
//   - displayName：本地化键名（如 "BossRush_FlightTotem"）
//   - quality：品质等级（1-8）
//   - ⚠️ 不需要配置 tags，代码会自动添加 Totem 标签
//
// 【武器 Item Prefab】必须配置：
//   - Item 组件 + ItemSetting_Gun 组件
//   - typeID：唯一ID
//   - ItemSetting_Gun 的基础属性（triggerMode, reloadMode 等）
//   - ⚠️ bulletPfb 和 buff 可以不配置，代码会自动关联同名资源
//
// 【Buff Prefab】必须配置：
//   - Buff 组件（来自 Duckov.Buffs 命名空间）
//   - id：唯一Buff ID
//   - maxLayers：最大叠加层数
//   - displayName/description：本地化键名
//   - limitedLifeTime/totalLifeTime：持续时间
//   - effects：Effect列表（可选）
//
// 【Bullet Prefab】必须配置：
//   - Projectile 组件
//   - radius：碰撞半径
//   - hitFx：命中特效（可选）
//
// ============================================================================
// 使用方式：
// ============================================================================
//
//   方式一：自动加载（推荐）
//   yield return EquipmentFactory.LoadAllEquipmentAsync(owner);  // 延迟 bootstrap 逐个异步预载并注册（FactoryResourceLoading）
//
//   方式二：手动加载单个 bundle
//   EquipmentFactory.LoadBundle("my_equipment");
//
//   方式三：获取已加载的Buff（用于代码中手动应用）
//   Buff dragonBuff = EquipmentFactory.GetLoadedBuff("Dragon");
//   character.AddBuff(dragonBuff, fromWho);
//
// ============================================================================

using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using Duckov.Utilities;
using Duckov.Buffs;

namespace BossRush
{
    /// <summary>
    /// 物品类型枚举（扩展支持武器和图腾）
    /// </summary>
    public enum EquipmentType
    {
        Helmet,     // 头盔 - 使用 "Helmat" Tag（游戏原版拼写）
        Armor,      // 护甲 - 使用 "Armor" Tag
        Backpack,   // 背包 - 使用 "Backpack" Tag
        FaceMask,   // 面罩 - 使用 "FaceMask" Tag
        Headset,    // 耳机 - 使用 "Headset" Tag
        Gun,        // 枪械 - 使用 "Gun" Tag
        Totem,      // 图腾 - 使用 "Totem" Tag
        MeleeWeapon // 近战武器 - 使用 "Weapon" Tag
    }

    /// <summary>
    /// 自定义装备/武器工厂 - 从 AssetBundle 加载装备、武器和Buff
    /// </summary>
    public static partial class EquipmentFactory
    {
        private static readonly List<Action<Item, string>> gunConfigurators = new List<Action<Item, string>>();
        private static readonly Dictionary<string, int> gunConfiguratorIndexes = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<Action<Item, string>> equipmentConfigurators = new List<Action<Item, string>>();
        private static readonly Dictionary<string, int> equipmentConfiguratorIndexes = new Dictionary<string, int>(StringComparer.Ordinal);

        public static void RegisterGunConfigurator(string key, Action<Item, string> configurator)
        {
            RegisterConfiguratorInOrder(key, configurator, gunConfigurators, gunConfiguratorIndexes);
        }

        public static void RegisterConfigurator(string key, Action<Item, string> configurator)
        {
            RegisterConfiguratorInOrder(key, configurator, equipmentConfigurators, equipmentConfiguratorIndexes);
        }

        private static void RegisterConfiguratorInOrder(string key, Action<Item, string> configurator,
            List<Action<Item, string>> ordered, Dictionary<string, int> indexes)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Equipment configurator key is required", "key");
            if (configurator == null) throw new ArgumentNullException("configurator");
            int index;
            if (indexes.TryGetValue(key, out index))
            {
                ordered[index] = configurator;
                return;
            }
            indexes.Add(key, ordered.Count);
            ordered.Add(configurator);
        }

        private static void ApplyRegisteredConfigurators(List<Action<Item, string>> ordered, Item item, string baseName)
        {
            for (int index = 0; index < ordered.Count; index++) ordered[index](item, baseName);
        }

        // ========== 缓存字典 ==========

        // 已加载的模型缓存（TypeID -> ItemAgent）
        private static Dictionary<int, ItemAgent> loadedModels = new Dictionary<int, ItemAgent>();
        private static readonly Dictionary<ItemAgent, ItemAgent> meleeModelsByHandheld = new Dictionary<ItemAgent, ItemAgent>();
        private static readonly Dictionary<int, ItemAgent_MeleeWeapon> meleeHandheldsByType = new Dictionary<int, ItemAgent_MeleeWeapon>();

        // 已加载的模型缓存（BaseName -> ItemAgent），支持模型与物品分桶加载
        private static Dictionary<string, ItemAgent> loadedModelsByBaseName =
            new Dictionary<string, ItemAgent>(StringComparer.OrdinalIgnoreCase);

        // 已加载的Buff缓存（基础名 -> Buff预制体）
        private static Dictionary<string, Buff> loadedBuffs = new Dictionary<string, Buff>();

        // 已加载的子弹缓存（基础名 -> Projectile预制体）
        private static Dictionary<string, Projectile> loadedBullets = new Dictionary<string, Projectile>();

        // 已加载的武器缓存（TypeID -> Item）
        private static Dictionary<int, Item> loadedGuns = new Dictionary<int, Item>();

        // 已加载的 bundle 列表（避免重复加载）
        private static HashSet<string> loadedBundles = new HashSet<string>();
        private static readonly HashSet<AssetBundle> ownedBundles = new HashSet<AssetBundle>();
        private static readonly Dictionary<string, FactoryBundleRegistration> bundleRegistrations = new Dictionary<string, FactoryBundleRegistration>();
        private static readonly Dictionary<string, List<ItemAgent>> bundleModels = new Dictionary<string, List<ItemAgent>>();
        private static readonly Dictionary<GameObject, ItemAgent> modelWrappers = new Dictionary<GameObject, ItemAgent>();

        // 自定义近战武器 TypeID 列表（防止被 ItemSetting_Gun 误识别为枪械）
        private static HashSet<int> customMeleeWeaponTypeIds = new HashSet<int>();

        // 装备资源目录（固定路径）
        private const string EQUIPMENT_PATH = "Assets/Equipment";

        // Character Layer 常量（游戏中 Character 层为 9）
        private const int CHARACTER_LAYER = 9;
        private const string HANDHELD_AGENT_KEY = "Handheld";

        // 游戏使用的 Shader 名称
        private const string GAME_SHADER_NAME = "SodaCraft/SodaCharacter";

        // 缓存的游戏 Shader
        private static Shader gameShader = null;

        // ========== 公开 API ==========

        /// <summary>
        /// 从 AssetBundle 加载装备/武器（自动识别类型）
        /// </summary>
        public static int LoadBundle(string bundleName)
        {
            if (IsBundleReady(bundleName))
            {
                ModBehaviour.DevLog("[EquipmentFactory] Bundle 已加载，跳过: " + bundleName);
                return 0;
            }

            string modDirectory = ModBehaviour.GetModPath();
            if (string.IsNullOrEmpty(modDirectory)) return 0;
            string bundlePath = Path.Combine(modDirectory, EQUIPMENT_PATH, bundleName);

            if (!File.Exists(bundlePath))
            {
                ModBehaviour.DevLog("[EquipmentFactory] 未找到 AssetBundle: " + bundlePath);
                return 0;
            }

            FactoryBundleRegistration registration;
            if (!bundleRegistrations.TryGetValue(bundleName, out registration))
            {
                registration = new FactoryBundleRegistration();
                bundleRegistrations.Add(bundleName, registration);
            }
            if (registration.Loading) return 0;

            loadedBundles.Remove(bundleName);
            registration.Loading = true;
            try { return LoadBundleInternal(bundlePath, bundleName); }
            finally { registration.Loading = false; }
        }

        private static bool IsBundleReady(string bundleName)
        {
            if (!loadedBundles.Contains(bundleName) || !bundleRegistrations[bundleName].AllPrefabsLive()) return false;
            foreach (ItemAgent model in bundleModels[bundleName])
            {
                if (model == null) return false;
            }
            return true;
        }

        /// <summary>
        /// 获取已加载的Buff预制体（用于代码中手动应用Buff）
        /// </summary>
        /// <param name="baseName">Buff基础名（如 "Dragon" 对应 Dragon_Buff）</param>
        public static Buff GetLoadedBuff(string baseName)
        {
            Buff buff;
            if (loadedBuffs.TryGetValue(baseName, out buff))
            {
                return buff;
            }
            return null;
        }

        /// <summary>
        /// 获取已加载的Buff预制体（通过Buff ID）
        /// </summary>
        public static Buff GetLoadedBuffById(int buffId)
        {
            foreach (var kvp in loadedBuffs)
            {
                if (kvp.Value != null && kvp.Value.ID == buffId)
                {
                    return kvp.Value;
                }
            }
            return null;
        }

        /// <summary>
        /// 获取已加载的子弹预制体
        /// </summary>
        public static Projectile GetLoadedBullet(string baseName)
        {
            Projectile bullet;
            if (loadedBullets.TryGetValue(baseName, out bullet))
            {
                return bullet;
            }
            return null;
        }

        /// <summary>
        /// 获取已加载的武器（通过TypeID）
        /// </summary>
        public static Item GetLoadedGun(int typeId)
        {
            Item gun;
            if (loadedGuns.TryGetValue(typeId, out gun))
            {
                return gun;
            }
            return null;
        }

        /// <summary>
        /// 获取已加载的模型缓存
        /// </summary>
        public static Dictionary<int, ItemAgent> GetLoadedModels()
        {
            return loadedModels;
        }

        /// <summary>
        /// 通过模型基础名获取已加载的 3D 模型
        /// </summary>
        public static bool TryGetLoadedModel(string baseName, out ItemAgent modelAgent)
        {
            modelAgent = null;
            if (string.IsNullOrEmpty(baseName))
            {
                return false;
            }

            return loadedModelsByBaseName.TryGetValue(baseName, out modelAgent);
        }

        /// <summary>
        /// 将已加载的近战模型绑定到物品 prefab，并补齐 Handheld 代理。
        /// </summary>
        public static bool TryBindLoadedMeleeModel(Item itemPrefab, string modelBaseName, string handheldBaseName)
        {
            if (itemPrefab == null)
            {
                return false;
            }

            ItemAgent modelAgent;
            if (!TryGetLoadedModel(modelBaseName, out modelAgent) || modelAgent == null)
            {
                return false;
            }

            if (HasBoundMeleeModel(itemPrefab, modelAgent)) return true;
            InjectItemGraphicForEquipment(itemPrefab, modelAgent, true);
            if (!FinalizeCustomMeleeWeapon(itemPrefab, modelAgent, handheldBaseName)) return false;
            loadedModels[itemPrefab.TypeID] = modelAgent;
            return true;
        }

        internal static bool HasBoundMeleeModel(Item item, ItemAgent model)
        {
            if (item == null || model == null) return false;
            // 克隆可继承同一个真实 Handheld，但同 TypeID 的新 prefab 可能还没有绑定。
            ItemAgent handheld = GetHandheldPrefab(item);
            ItemAgent source;
            return handheld != null && meleeModelsByHandheld.TryGetValue(handheld, out source) && source == model;
        }

        private static ItemAgent GetHandheldPrefab(Item item)
        {
            try { return item.AgentUtilities.GetPrefab(HANDHELD_AGENT_KEY); }
            catch { return null; }
        }

        internal static bool HasBoundEquipmentModel(Item item, ItemAgent model)
        {
            try { return item != null && model != null && item.AgentUtilities.GetPrefab("EquipmentModel") == model; }
            catch { return false; }
        }

        /// <summary>
        /// 将已加载的装备模型绑定到占位 Item，覆盖克隆源继承的外观。
        /// </summary>
        public static bool TryBindLoadedEquipmentModel(Item itemPrefab, string modelBaseName)
        {
            if (itemPrefab == null)
            {
                return false;
            }

            ItemAgent modelAgent;
            if (!TryGetLoadedModel(modelBaseName, out modelAgent) || modelAgent == null)
            {
                return false;
            }

            loadedModels[itemPrefab.TypeID] = modelAgent;
            EnsureModelSubVisuals(modelAgent.gameObject);
            SetAgentUtilityPrefab(itemPrefab, "EquipmentModel", modelAgent);
            InjectItemGraphicForEquipment(itemPrefab, modelAgent, true);
            return true;
        }

        /// <summary>
        /// 将已加载的枪模型绑定到克隆官方枪的占位 Item：克隆源自带有效的官方 ItemGraphic，必须强制替换，
        /// 否则手持（ItemAgent_Gun.BuildAgent(ItemGraphic)）与掉落显示仍是官方枪。模型须带 Sockets/Muzzle 与 Tec。
        /// </summary>
        public static bool TryBindLoadedGunModel(Item itemPrefab, string modelBaseName)
        {
            if (itemPrefab == null)
            {
                return false;
            }

            ItemAgent modelAgent;
            if (!TryGetLoadedModel(modelBaseName, out modelAgent) || modelAgent == null)
            {
                return false;
            }

            if (!HasBoundGunModel(itemPrefab, modelAgent)) InjectItemGraphic(itemPrefab, modelAgent, true);
            if (!HasBoundGunModel(itemPrefab, modelAgent)) return false;
            loadedModels[itemPrefab.TypeID] = modelAgent;
            return true;
        }

        internal static bool HasBoundGunModel(Item item, ItemAgent model)
        {
            try { return item != null && model != null && item.ItemGraphic != null && item.ItemGraphic.gameObject == model.gameObject; }
            catch { return false; }
        }

        /// <summary>
        /// 检查 TypeID 是否是已加载的自定义物品
        /// </summary>
        public static bool IsCustomEquipment(int typeId)
        {
            return loadedModels.ContainsKey(typeId) || loadedGuns.ContainsKey(typeId);
        }

        /// <summary>
        /// 注册自定义近战武器 TypeID（防止被 ItemSetting_Gun 误识别为枪械）
        /// </summary>
        public static void RegisterMeleeWeapon(int typeId)
        {
            customMeleeWeaponTypeIds.Add(typeId);
            ModBehaviour.DevLog("[EquipmentFactory] 已注册自定义近战武器 TypeID: " + typeId);
        }

        /// <summary>
        /// 获取所有已加载的Buff（只读）
        /// </summary>
        public static IReadOnlyDictionary<string, Buff> GetAllLoadedBuffs()
        {
            return loadedBuffs;
        }

        // ========== 类型解析方法 ==========

        /// <summary>
        /// 获取物品类型对应的 Tag 名称
        /// </summary>
        private static string GetTagName(EquipmentType type)
        {
            switch (type)
            {
                case EquipmentType.Helmet: return "Helmat";  // 注意：游戏原版拼写
                case EquipmentType.Armor: return "Armor";
                case EquipmentType.Backpack: return "Backpack";
                case EquipmentType.FaceMask: return "FaceMask";
                case EquipmentType.Headset: return "Headset";
                case EquipmentType.Gun: return "Gun";
                case EquipmentType.Totem: return "Totem";
                case EquipmentType.MeleeWeapon: return "Weapon";
                default: return "Helmat";
            }
        }

        /// <summary>
        /// 从 Prefab 名称中解析物品类型
        /// 命名格式：{自定义名}_{类型}_{Model/Item}
        /// </summary>
        private static EquipmentType? ParseEquipmentTypeFromName(string prefabName)
        {
            string nameLower = prefabName.ToLower();

            // 武器类型（优先检测）
            if (nameLower.Contains("_gun_")) return EquipmentType.Gun;
            if (nameLower.Contains("_weapon_")) return EquipmentType.Gun;
            if (nameLower.Contains("_rifle_")) return EquipmentType.Gun;
            if (nameLower.Contains("_pistol_")) return EquipmentType.Gun;
            if (nameLower.Contains("_shotgun_")) return EquipmentType.Gun;
            if (nameLower.Contains("_smg_")) return EquipmentType.Gun;

            // 近战武器类型
            if (nameLower.Contains("_melee_")) return EquipmentType.MeleeWeapon;
            if (nameLower.Contains("_sword_")) return EquipmentType.MeleeWeapon;
            if (nameLower.Contains("_axe_")) return EquipmentType.MeleeWeapon;

            // 图腾类型
            if (nameLower.Contains("_totem_")) return EquipmentType.Totem;
            if (nameLower.Contains("totem")) return EquipmentType.Totem;

            // 装备类型
            if (nameLower.Contains("_helmet_")) return EquipmentType.Helmet;
            if (nameLower.Contains("_armor_")) return EquipmentType.Armor;
            if (nameLower.Contains("_platecarrier_")) return EquipmentType.Armor;
            if (nameLower.Contains("_backpack_")) return EquipmentType.Backpack;
            if (nameLower.Contains("_bag_")) return EquipmentType.Backpack;
            if (nameLower.Contains("_facemask_")) return EquipmentType.FaceMask;
            if (nameLower.Contains("_mask_")) return EquipmentType.FaceMask;
            if (nameLower.Contains("_headset_")) return EquipmentType.Headset;

            return null;
        }

        /// <summary>
        /// 从 Prefab 名称中提取基础名（去掉后缀）
        /// 例如：Dragon_Gun_Item -> Dragon_Gun, Dragon_Bullet -> Dragon
        /// </summary>
        private static string ExtractBaseName(string prefabName)
        {
            string name = prefabName;

            // 去掉常见后缀
            string[] suffixes = { "_Item", "_Model", "_Bullet", "_Buff", "_FX", "_Effect" };
            foreach (string suffix in suffixes)
            {
                if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    name = name.Substring(0, name.Length - suffix.Length);
                    break;
                }
            }

            return name;
        }

        /// <summary>
        /// 从武器基础名中提取Buff/Bullet匹配名
        /// 例如：Dragon_Gun -> Dragon（用于匹配 Dragon_Bullet, Dragon_Buff）
        /// </summary>
        private static string ExtractWeaponPrefix(string gunBaseName)
        {
            // 去掉 _Gun, _Weapon 等后缀
            string[] weaponSuffixes = { "_Gun", "_Weapon", "_Rifle", "_Pistol", "_Shotgun", "_SMG" };
            foreach (string suffix in weaponSuffixes)
            {
                if (gunBaseName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return gunBaseName.Substring(0, gunBaseName.Length - suffix.Length);
                }
            }
            return gunBaseName;
        }

        // ========== 核心加载逻辑 ==========

        /// <summary>
        /// 本工厂已持有的同名包（上次加载保留了包、却因计数为 0 没进 loadedBundles）；没有返回 null。
        /// </summary>
        private static AssetBundle FindOwnedBundle(string bundleName)
        {
            foreach (AssetBundle owned in ownedBundles)
            {
                if (ResourceBundleLoader.IsNamed(owned, bundleName)) return owned;
            }
            return null;
        }

        /// <summary>
        /// 加载 AssetBundle 并自动检测所有资源类型
        /// </summary>
        private static int LoadBundleInternal(string bundlePath, string bundleName)
        {
            AssetBundle bundle = null;
            bool acquired = false, retained = false;

            try
            {
                // 先复用本工厂已持有的同名包：同一文件再 LoadFromFile 会被 Unity 拒绝并报错。
                bundle = FindOwnedBundle(bundleName);
                if (bundle == null)
                {
                    bundle = ResourceBundleLoader.LoadFromFile(bundlePath);
                    acquired = bundle != null;
                }
                if (bundle == null)
                {
                    ModBehaviour.DevLog("[EquipmentFactory] 加载 AssetBundle 失败: " + bundlePath);
                    return 0;
                }

                var assets = ResourceBundleLoader.LoadAllAssets<GameObject>(bundle);
                if (assets == null || assets.Length == 0)
                {
                    ModBehaviour.DevLog("[EquipmentFactory] AssetBundle 中未找到任何资源: " + bundleName);
                    return 0;
                }

                ownedBundles.Add(bundle);
                retained = true;
                // 分类收集所有资源
                Dictionary<string, Item> itemsByBaseName = new Dictionary<string, Item>();
                Dictionary<string, ItemAgent> modelsByBaseName = new Dictionary<string, ItemAgent>();
                Dictionary<string, EquipmentType> typesByBaseName = new Dictionary<string, EquipmentType>();
                Dictionary<string, Buff> buffsByPrefix = new Dictionary<string, Buff>();
                Dictionary<string, Projectile> bulletsByPrefix = new Dictionary<string, Projectile>();
                Dictionary<string, ItemSetting_Gun> gunSettingsByBaseName = new Dictionary<string, ItemSetting_Gun>();
                FactoryBundleRegistration registration = bundleRegistrations[bundleName];
                bool allPublished = true;

                // 第一遍：分类所有资源
                foreach (var go in assets)
                {
                    if (go == null)
                    {
                        allPublished = false;
                        continue;
                    }
                    string goName = go.name;
                    string baseName = ExtractBaseName(goName);

                    // 检查是否是 Buff 预制体
                    Buff buff = go.GetComponent<Buff>();
                    if (buff != null)
                    {
                        string prefix = baseName; // Dragon_Buff -> Dragon
                        buffsByPrefix[prefix] = buff;
                        loadedBuffs[prefix] = buff;
                        CoopBuffRegistry.Register(buff);
                        ModBehaviour.DevLog("[EquipmentFactory] 发现 Buff: " + goName + " (ID=" + buff.ID + ", Prefix=" + prefix + ")");
                        continue;
                    }

                    // 检查是否是 Projectile（子弹）预制体
                    Projectile projectile = go.GetComponent<Projectile>();
                    if (projectile != null)
                    {
                        string prefix = baseName; // Dragon_Bullet -> Dragon
                        bulletsByPrefix[prefix] = projectile;
                        loadedBullets[prefix] = projectile;
                        ModBehaviour.DevLog("[EquipmentFactory] 发现 Bullet: " + goName + " (Prefix=" + prefix + ")");
                        continue;
                    }

                    // 检查是否是 Item 预制体
                    Item item = go.GetComponent<Item>();
                    if (item != null)
                    {
                        EquipmentType? detectedType = ParseEquipmentTypeFromName(goName);

                        // 检查是否是武器（有 ItemSetting_Gun 组件）
                        ItemSetting_Gun gunSetting = go.GetComponent<ItemSetting_Gun>();
                        if (gunSetting != null)
                        {
                            // 如果已注册为近战武器，跳过枪械识别并清除 Gun 组件
                            if (customMeleeWeaponTypeIds.Contains(item.TypeID))
                            {
                                UnityEngine.Object.DestroyImmediate(gunSetting, true);
                                ModBehaviour.DevLog("[EquipmentFactory] TypeID=" + item.TypeID + " 已注册为近战武器，跳过枪械识别并清除 Gun 组件");
                            }
                            else
                            {
                                detectedType = EquipmentType.Gun;
                                gunSettingsByBaseName[baseName] = gunSetting;
                            }
                        }

                        itemsByBaseName[baseName] = item;
                        if (detectedType.HasValue)
                        {
                            typesByBaseName[baseName] = detectedType.Value;
                        }

                        string typeStr = detectedType.HasValue ? detectedType.Value.ToString() : "未知";
                        ModBehaviour.DevLog("[EquipmentFactory] 发现 Item: " + goName + " (TypeID=" + item.TypeID + ", Type=" + typeStr + ")");
                        continue;
                    }

                    // 检查是否是 Model 预制体
                    ItemAgent agent = go.GetComponent<ItemAgent>();
                    bool isModel = agent != null || goName.ToLower().EndsWith("_model");

                    if (isModel)
                    {
                        if (agent == null)
                        {
                            // AssetBundle 中缺少 DuckovItemAgent 组件
                            // 创建一个运行时包装器 prefab，而不是直接修改原始对象
                            if (!modelWrappers.TryGetValue(go, out agent) || agent == null)
                            {
                                agent = CreateModelWrapper(go, goName);
                                if (agent != null) modelWrappers[go] = agent;
                            }
                            if (agent == null)
                            {
                                allPublished = false;
                                ModBehaviour.DevLog("[EquipmentFactory] 无法为 Model 创建包装器: " + goName);
                                continue;
                            }
                            ModBehaviour.DevLog("[EquipmentFactory] 为 Model 创建了运行时包装器: " + goName);
                        }
                        FixModelLayerAndShader(agent.gameObject);
                        modelsByBaseName[baseName] = agent;
                        loadedModelsByBaseName[baseName] = agent;

                        EquipmentType? detectedType = ParseEquipmentTypeFromName(goName);
                        if (detectedType != EquipmentType.Gun)
                        {
                            EnsureModelSubVisuals(agent.gameObject);
                        }
                        if (detectedType.HasValue && !typesByBaseName.ContainsKey(baseName))
                        {
                            typesByBaseName[baseName] = detectedType.Value;
                        }
                        ModBehaviour.DevLog("[EquipmentFactory] 发现 Model: " + goName + " -> BaseName=" + baseName);
                    }
                }

                // 第二遍：处理每个 Item，关联相关资源
                int loadedCount = 0;
                int standaloneModelCount = 0;

                foreach (var modelEntry in modelsByBaseName)
                {
                    if (!itemsByBaseName.ContainsKey(modelEntry.Key))
                    {
                        standaloneModelCount++;
                    }
                }

                foreach (var kvp in itemsByBaseName)
                {
                    string baseName = kvp.Key;
                    Item itemPrefab = kvp.Value;

                    try
                    {
                        if (registration.IsPublished(itemPrefab)) continue;
                        if (registration.IsConfigured(itemPrefab))
                        {
                            if (registration.TryPublish(itemPrefab, bundleName)) loadedCount++;
                            else allPublished = false;
                            continue;
                        }

                        // 获取物品类型
                        EquipmentType equipType = EquipmentType.Helmet; // 默认
                        if (typesByBaseName.ContainsKey(baseName))
                        {
                            equipType = typesByBaseName[baseName];
                        }

                        // 查找匹配的 Model
                        ItemAgent modelAgent = null;
                        if (modelsByBaseName.ContainsKey(baseName))
                        {
                            modelAgent = modelsByBaseName[baseName];
                        }
                        if (equipType == EquipmentType.MeleeWeapon && modelAgent == null)
                        {
                            modelAgent = TryCreateEmbeddedMeleeModel(itemPrefab, baseName);
                            if (modelAgent != null)
                            {
                                modelsByBaseName[baseName] = modelAgent;
                            }
                        }

                        // 根据类型处理
                        if (equipType == EquipmentType.Gun)
                        {
                            // 武器处理
                            ApplyRegisteredConfigurators(gunConfigurators, itemPrefab, baseName);
                            ProcessGunItem(itemPrefab, baseName, modelAgent, gunSettingsByBaseName, buffsByPrefix, bulletsByPrefix);
                            loadedGuns[itemPrefab.TypeID] = itemPrefab;
                        }
                        else if (equipType == EquipmentType.MeleeWeapon)
                        {
                            // 近战武器处理：只添加基础 Tag，具体组件/Stats 由配置器完成
                            EquipmentHelper.AddTagToItem(itemPrefab, "Weapon");
                            if (modelAgent != null)
                            {
                                InjectItemGraphicForEquipment(itemPrefab, modelAgent);
                            }
                        }
                        else
                        {
                            // 装备处理
                            ProcessEquipmentItem(itemPrefab, baseName, equipType, modelAgent);
                        }

                        // 缓存模型
                        if (modelAgent != null)
                        {
                            loadedModels[itemPrefab.TypeID] = modelAgent;
                        }

                        // 各装备配置器在内容初始化时按旧顺序登记；工厂只执行登记结果。
                        ApplyRegisteredConfigurators(equipmentConfigurators, itemPrefab, baseName);

                        // 注册到游戏物品系统
                        if (equipType == EquipmentType.MeleeWeapon)
                        {
                            FinalizeCustomMeleeWeapon(itemPrefab, modelAgent, baseName);
                        }

                        if (!registration.TryPublish(itemPrefab, bundleName))
                        {
                            allPublished = false;
                            continue;
                        }
                        loadedCount++;

                        ModBehaviour.DevLog("[EquipmentFactory] 成功加载: " + itemPrefab.gameObject.name +
                            " (TypeID=" + itemPrefab.TypeID + ", Type=" + equipType + ")");
                    }
                    catch (Exception e)
                    {
                        allPublished = false;
                        ModBehaviour.DevLog("[EquipmentFactory] 处理 Item 失败: " + itemPrefab.gameObject.name + " - " + e.Message);
                    }
                }

                loadedCount += standaloneModelCount;
                if (allPublished && (itemsByBaseName.Count > 0 || standaloneModelCount > 0) && registration.AllPrefabsLive())
                {
                    bundleModels[bundleName] = new List<ItemAgent>(modelsByBaseName.Values);
                    loadedBundles.Add(bundleName);
                }

                ModBehaviour.DevLog("[EquipmentFactory] Bundle '" + bundleName + "' 加载完成，共 " + loadedCount + " 个条目");
                return loadedCount;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentFactory] LoadBundleInternal 出错: " + e.Message + "\n" + e.StackTrace);
                return 0;
            }
            finally
            {
                // Before publication no external object can own this failed/empty bundle; a reused owned bundle stays owned.
                if (acquired && !retained && bundle != null) bundle.Unload(true);
            }
        }

    }
}
