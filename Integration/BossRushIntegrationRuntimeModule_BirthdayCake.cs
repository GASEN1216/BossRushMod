using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BossRush.Utils;
using UnityEngine;
using Duckov.ItemUsage;
using Duckov.Buffs;
using Duckov.Economy;
using Duckov.Utilities;
using ItemStatsSystem;

namespace BossRush
{
    internal sealed partial class IntegrationRuntimeModule : BossRushRuntimeModuleBase
    {
        // ============================================================================
        // 生日蛋糕配置
        // ============================================================================

        /// <summary>
        /// 生日蛋糕物品 TypeID（需要与 Unity 预制体中的 typeID 一致）
        /// </summary>
        private const int BIRTHDAY_CAKE_TYPE_ID = BossRushItemIds.BirthdayCake;

        /// <summary>
        /// 生日蛋糕显示名称（中文）
        /// </summary>
        private const string BIRTHDAY_CAKE_DISPLAY_NAME_CN = "生日蛋糕";

        /// <summary>
        /// 生日蛋糕显示名称（英文）
        /// </summary>
        private const string BIRTHDAY_CAKE_DISPLAY_NAME_EN = "Birthday Cake";

        /// <summary>
        /// 生日蛋糕描述（中文）
        /// </summary>
        private const string BIRTHDAY_CAKE_DESCRIPTION_CN = "祝你永远开开心心快快乐乐！——来自小猪鲨的祝福";

        /// <summary>
        /// 生日蛋糕描述（英文）
        /// </summary>
        private const string BIRTHDAY_CAKE_DESCRIPTION_EN = "May you always be happy! — Blessings from Little Pig Shark";

        /// <summary>
        /// 获取本地化的生日蛋糕名称
        /// </summary>
        private static string BIRTHDAY_CAKE_DISPLAY_NAME { get { return L10n.T(BIRTHDAY_CAKE_DISPLAY_NAME_CN, BIRTHDAY_CAKE_DISPLAY_NAME_EN); } }

        /// <summary>
        /// 获取本地化的生日蛋糕描述
        /// </summary>
        private static string BIRTHDAY_CAKE_DESCRIPTION { get { return L10n.T(BIRTHDAY_CAKE_DESCRIPTION_CN, BIRTHDAY_CAKE_DESCRIPTION_EN); } }

        /// <summary>
        /// 生日蛋糕 AssetBundle 文件名
        /// </summary>
        private const string BIRTHDAY_CAKE_BUNDLE_NAME = "birthday_cake";

        /// <summary>
        /// 饱食度恢复值（100% = 100）
        /// </summary>
        private const float ENERGY_RESTORE_VALUE = 100f;

        private bool birthdayCakeInitializing;

        // 生日蛋糕物品 TypeID（运行时确认）
        private int birthdayCakeTypeId = BIRTHDAY_CAKE_TYPE_ID;

        // 缓存的"高兴"Buff 预制体
        private Buff happyBuffPrefab = null;

        // ============================================================================
        // 初始化方法
        // ============================================================================

        /// <summary>
        /// 初始化生日蛋糕物品（从 AssetBundle 加载）
        /// </summary>
        internal void InitializeBirthdayCakeItem()
        {
            if (birthdayCakeInitializing || BossRushDynamicItemRegistry.HasRegisteredPrefabWithoutEnsuring(BIRTHDAY_CAKE_TYPE_ID))
            {
                return;
            }
            birthdayCakeInitializing = true;

            AssetBundle bundle = null;
            try
            {
                string modDir = ModBehaviour.GetModPath();
                string bundlePath = Path.Combine(modDir, "Assets", BIRTHDAY_CAKE_BUNDLE_NAME);

                if (!File.Exists(bundlePath))
                {
                    ModBehaviour.DevLog("[BirthdayCake] 未找到 AssetBundle: " + bundlePath);
                    return;
                }

                bundle = ResourceBundleLoader.LoadFromFile(bundlePath);
                if (bundle == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] 加载 AssetBundle 失败: " + bundlePath);
                    return;
                }

                UnityEngine.Object[] assets = ResourceBundleLoader.LoadAllAssets<UnityEngine.Object>(bundle);
                if (assets == null || assets.Length == 0)
                {
                    ModBehaviour.DevLog("[BirthdayCake] AssetBundle 中未找到任何资源");
                    return;
                }

                int itemCount = 0;
                foreach (UnityEngine.Object obj in assets)
                {
                    GameObject go = obj as GameObject;
                    if (go == null) continue;

                    Item itemPrefab = go.GetComponent<Item>();
                    if (itemPrefab == null) continue;

                    if (BossRushDynamicItemRegistry.GetRegisteredPrefabWithoutEnsuring(itemPrefab.TypeID) == itemPrefab) continue;
                    if (!ConfigureBirthdayCakeItem(itemPrefab) || !BossRushDynamicItemRegistry.Publish(itemPrefab)
                        || BossRushDynamicItemRegistry.GetRegisteredPrefabWithoutEnsuring(itemPrefab.TypeID) != itemPrefab) continue;
                    itemCount++;

                    if (birthdayCakeTypeId <= 0 && itemPrefab.TypeID > 0)
                    {
                        birthdayCakeTypeId = itemPrefab.TypeID;
                    }

                    ModBehaviour.DevLog("[BirthdayCake] 成功加载生日蛋糕物品: TypeID=" + itemPrefab.TypeID);
                }

                ModBehaviour.DevLog("[BirthdayCake] 初始化完成，加载了 " + itemCount + " 个物品");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BirthdayCake] 初始化失败: " + e.Message);
            }
            finally
            {
                AssetBundleUnloadHelper.TryUnload(bundle, "[BirthdayCake]");
                birthdayCakeInitializing = false;
            }
        }

        /// <summary>
        /// 配置生日蛋糕物品（添加食物功能、Buff、Tag）
        /// </summary>
        private bool ConfigureBirthdayCakeItem(Item itemPrefab)
        {
            try
            {
                // 1. 添加 UsageUtilities 组件
                UsageUtilities usageUtils = itemPrefab.GetComponent<UsageUtilities>();
                if (usageUtils == null)
                {
                    usageUtils = itemPrefab.gameObject.AddComponent<UsageUtilities>();
                }

                // 确保 behaviors 列表存在
                if (usageUtils.behaviors == null)
                {
                    usageUtils.behaviors = new List<UsageBehavior>();
                }

                // 1.5 配置音效（使用食物音效）
                usageUtils.hasSound = true;
                // 官方饺子 449 的吃东西声（2026-12-09 从实机 prefab 读出）；原先的 pickup_food / put_food 在 FMOD 里不存在，每次吃都报错。
                usageUtils.actionSound = "SFX/Item/use_food";
                usageUtils.useSound = string.Empty;
                ModBehaviour.DevLog("[BirthdayCake] 已配置音效: actionSound=" + usageUtils.actionSound + ", useSound=" + usageUtils.useSound);

                // 2. 添加 FoodDrink 行为（恢复100%饱食度）
                FoodDrink foodBehavior = itemPrefab.GetComponent<FoodDrink>();
                if (foodBehavior == null) foodBehavior = itemPrefab.gameObject.AddComponent<FoodDrink>();
                foodBehavior.energyValue = ENERGY_RESTORE_VALUE;
                foodBehavior.waterValue = 0f;  // 不恢复水分
                foodBehavior.UseDurability = 0f;  // 一次性消耗品
                if (!usageUtils.behaviors.Contains(foodBehavior)) usageUtils.behaviors.Add(foodBehavior);
                ModBehaviour.DevLog("[BirthdayCake] 已添加食物功能: 饱食度+" + ENERGY_RESTORE_VALUE);

                // 3. 添加 AddBuff 行为（高兴 Buff）
                Buff happyBuff = FindHappyBuff();
                if (happyBuff != null)
                {
                    AddBuff buffBehavior = itemPrefab.GetComponent<AddBuff>();
                    if (buffBehavior == null) buffBehavior = itemPrefab.gameObject.AddComponent<AddBuff>();
                    buffBehavior.buffPrefab = happyBuff;
                    buffBehavior.chance = 1f;
                    if (!usageUtils.behaviors.Contains(buffBehavior)) usageUtils.behaviors.Add(buffBehavior);
                    ModBehaviour.DevLog("[BirthdayCake] 已添加高兴Buff: " + happyBuff.DisplayName + " " + happyBuff.TotalLifeTime + "s");
                }
                else
                {
                    ModBehaviour.DevLog("[BirthdayCake] 警告：未找到高兴Buff，跳过Buff添加");
                }

                // 4. 关联 UsageUtilities 到 Item
                var usageField = typeof(Item).GetField("usageUtilities",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (usageField == null) throw new MissingFieldException(typeof(Item).FullName, "usageUtilities");
                usageField.SetValue(itemPrefab, usageUtils);

                // 5. 添加 Tag（食物）
                AddTagsToItem(itemPrefab, new string[] { "Food", "食物" });

                ModBehaviour.DevLog("[BirthdayCake] 物品配置完成");
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BirthdayCake] 配置物品失败: " + e.Message);
                return false;
            }
        }


        /// <summary>
        /// 查找"高兴"Buff（从游戏的 allBuffs 列表中查找）
        /// </summary>
        private Buff FindHappyBuff()
        {
            if (happyBuffPrefab != null)
            {
                return happyBuffPrefab;
            }

            try
            {
                // 尝试从 GameplayDataSettings.Buffs 获取 allBuffs 列表
                var buffsData = GameplayDataSettings.Buffs;
                if (buffsData == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] GameplayDataSettings.Buffs 为空");
                    return null;
                }

                // 通过反射获取 allBuffs 字段
                var allBuffsField = buffsData.GetType().GetField("allBuffs",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (allBuffsField == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] 未找到 allBuffs 字段");
                    return null;
                }

                var allBuffs = allBuffsField.GetValue(buffsData) as List<Buff>;
                if (allBuffs == null || allBuffs.Count == 0)
                {
                    ModBehaviour.DevLog("[BirthdayCake] allBuffs 列表为空");
                    return null;
                }

                // 搜索"高兴"相关的 Buff（尝试多种可能的名称）
                string[] happyBuffNames = new string[]
                {
                    "高兴", "Happy", "happy", "Happiness", "Joy", "joy",
                    "开心", "愉快", "满足", "Satisfied", "Well", "Good"
                };

                foreach (Buff buff in allBuffs)
                {
                    if (buff == null) continue;

                    string buffName = buff.name ?? "";
                    string displayName = buff.DisplayName ?? "";
                    string displayNameKey = buff.DisplayNameKey ?? "";

                    // 检查是否匹配任何高兴相关的名称
                    foreach (string name in happyBuffNames)
                    {
                        if (buffName.Contains(name) ||
                            displayName.Contains(name) ||
                            displayNameKey.Contains(name))
                        {
                            ModBehaviour.DevLog("[BirthdayCake] 找到高兴Buff: " + buffName + " (DisplayName: " + displayName + ")");
                            happyBuffPrefab = buff;
                            return buff;
                        }
                    }
                }

                // 如果没找到，打印所有可用的 Buff 供调试
                ModBehaviour.DevLog("[BirthdayCake] 未找到高兴Buff，可用的Buff列表：");
                foreach (Buff buff in allBuffs)
                {
                    if (buff != null)
                    {
                        ModBehaviour.DevLog("  - " + buff.name + " (ID:" + buff.ID + ", DisplayName:" + buff.DisplayName + ")");
                    }
                }

                return null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BirthdayCake] 查找高兴Buff失败: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// 为物品添加 Tag
        /// </summary>
        internal void AddTagsToItem(Item itemPrefab, string[] tagNames)
        {
            try
            {
                var allTags = GameplayDataSettings.Tags.AllTags;
                if (allTags == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] AllTags 为空");
                    return;
                }

                // 获取 Item 的 tags 字段
                var tagsField = typeof(Item).GetField("tags",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (tagsField == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] 未找到 tags 字段");
                    return;
                }

                var tagCollection = tagsField.GetValue(itemPrefab);
                if (tagCollection == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] tagCollection 为空");
                    return;
                }

                // 获取 TagCollection 的 list 字段
                var listField = tagCollection.GetType().GetField("list",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (listField == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] 未找到 list 字段");
                    return;
                }

                var tagList = listField.GetValue(tagCollection) as List<Tag>;
                if (tagList == null)
                {
                    tagList = new List<Tag>();
                    listField.SetValue(tagCollection, tagList);
                }

                // 添加匹配的 Tag
                foreach (string tagName in tagNames)
                {
                    foreach (Tag tag in allTags)
                    {
                        if (tag != null && (tag.name == tagName || tag.name.Contains(tagName)))
                        {
                            if (!tagList.Contains(tag))
                            {
                                tagList.Add(tag);
                                ModBehaviour.DevLog("[BirthdayCake] 已添加 Tag: " + tag.name);
                            }
                            break;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BirthdayCake] 添加 Tag 失败: " + e.Message);
            }
        }

        /// <summary>
        /// 注入生日蛋糕本地化（委托给 LocalizationInjector）
        /// </summary>
        internal void InjectBirthdayCakeLocalization()
        {
            LocalizationInjector.InjectCakeLocalization(birthdayCakeTypeId);
            ModBehaviour.DevLog("[BirthdayCake] 本地化注入完成");
        }


        // ============================================================================
        // 12 月生日礼包：整个 12 月第一次回基地送一份，每个存档每年一份（日子与内容在 BirthdayCalendar）
        // ============================================================================

        /// <summary>
        /// 延迟发放生日礼包（等待场景完全加载）
        /// </summary>
        internal System.Collections.IEnumerator DelayedBirthdayCakeGift()
        {
            yield return new WaitForSeconds(2f);  // 等待2秒确保玩家角色和背包已加载
            CheckAndGiveDecemberBirthdayCake();
        }

        /// <summary>
        /// 检查并发放今年的生日礼包：生日蛋糕 + 当年小猪鲨的新研究 + 当年的年礼手稿（没登记的年份只有蛋糕）。
        /// 先把整份礼包实例化齐，缺一件就整份不发、不写键；送到之后才写当年的键。
        /// 旧版的 BossRush_BirthdayCakeGiven_2024 只送过一次蛋糕，不再读写：老玩家今年照样收到礼包。
        /// </summary>
        private void CheckAndGiveDecemberBirthdayCake()
        {
            List<Item> parcel = null;
            int delivered = 0;
            try
            {
                if (!BirthdayCalendar.GiftSeasonNow)
                {
                    return;
                }

                int year = BirthdayCalendar.CurrentYear;
                string giftKey = BirthdayCalendar.GiftKey(year);
                if (Saves.SavesSystem.KeyExisits(giftKey) && Saves.SavesSystem.Load<bool>(giftKey))
                {
                    ModBehaviour.DevLog("[BirthdayCake] 今年的生日礼包已送过，跳过");
                    return;
                }

                if (birthdayCakeTypeId <= 0)
                {
                    ModBehaviour.DevLog("[BirthdayCake] 物品未初始化，无法发放礼包");
                    return;
                }

                CharacterMainControl player = CharacterMainControl.Main;
                Item characterItem = player != null ? player.CharacterItem : null;
                Inventory inventory = characterItem != null ? characterItem.Inventory : null;
                if (inventory == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] 未找到玩家背包，无法发放礼包");
                    return;
                }

                parcel = BuildBirthdayParcel(year);
                if (parcel == null)
                {
                    return;
                }

                bool sentToStorage = false;
                for (; delivered < parcel.Count; delivered++)
                {
                    Item item = parcel[delivered];
                    if (inventory.AddAndMerge(item, 0))
                    {
                        continue;
                    }
                    // 背包满（UD-48）：走官方 SendToPlayer，放不下的进仓库；不在基地或仓库也满时进快递缓冲
                    // （官方 PlayerStorage.Push 自带「已送到快递」通知）。
                    ItemUtilities.SendToPlayer(item, false, true);
                    if (item != null && item.InInventory != null)
                    {
                        sentToStorage = true;
                    }
                }

                // 送到了才走到这里（SendToPlayer 抛异常会落进外层 catch，不写当年的键）
                Saves.SavesSystem.Save<bool>(giftKey, true);
                ModBehaviour.DevLog("[BirthdayCake] " + year + " 年生日礼包已发放，共 " + parcel.Count + " 件");
                ShowBirthdayBanner();
                string parcelLine = BirthdayCalendar.ParcelLine(year);
                if (!string.IsNullOrEmpty(parcelLine))
                {
                    Duckov.UI.NotificationText.Push(parcelLine);
                }
                if (sentToStorage)
                {
                    Duckov.UI.NotificationText.Push(L10n.T("背包放不下，礼包里的东西放进仓库了。", "Inventory full. The parcel went into your storage."));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BirthdayCake] 发放生日礼包失败: " + e.Message);
            }
            finally
            {
                // 没送出去的那几件就地销毁，下次回基地整份重发。
                if (parcel != null)
                {
                    for (int i = delivered; i < parcel.Count; i++)
                    {
                        Item leftover = parcel[i];
                        if (leftover != null && leftover.InInventory == null && leftover.gameObject != null)
                        {
                            UnityEngine.Object.Destroy(leftover.gameObject);
                        }
                    }
                }
            }
        }

        /// <summary>把今年的礼包整份实例化出来；缺任何一件都销毁已建的并返回 null。</summary>
        private List<Item> BuildBirthdayParcel(int year)
        {
            var parcel = new List<Item>();
            bool complete = false;
            try
            {
                Item cake = ItemAssetsCollection.InstantiateSync(birthdayCakeTypeId);
                if (cake == null) return null;
                EquipmentHelper.AddTagToItem(cake, "Special");
                parcel.Add(cake);

                int researchTypeId, researchCount, keepsakeTypeId;
                if (BirthdayCalendar.TryGetYearGift(year, out researchTypeId, out researchCount, out keepsakeTypeId))
                {
                    if (researchTypeId > 0 && researchCount > 0)
                    {
                        Item research = ItemAssetsCollection.InstantiateSync(researchTypeId);
                        if (research == null || research.TypeID != researchTypeId) return null;
                        parcel.Add(research);
                        if (research.Stackable)
                        {
                            research.StackCount = researchCount;
                        }
                        else
                        {
                            for (int i = 1; i < researchCount; i++)
                            {
                                Item extra = ItemAssetsCollection.InstantiateSync(researchTypeId);
                                if (extra == null || extra.TypeID != researchTypeId) return null;
                                parcel.Add(extra);
                            }
                        }
                    }
                    if (keepsakeTypeId > 0)
                    {
                        Item keepsake = CollectibleItems.InstantiateChecked(keepsakeTypeId);
                        if (keepsake == null) return null;
                        parcel.Add(keepsake);
                    }
                }
                complete = true;
                return parcel;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BirthdayCake] 礼包实例化失败: " + e.Message);
                return null;
            }
            finally
            {
                if (!complete)
                {
                    for (int i = 0; i < parcel.Count; i++)
                    {
                        if (parcel[i] != null && parcel[i].gameObject != null) UnityEngine.Object.Destroy(parcel[i].gameObject);
                    }
                }
            }
        }

        /// <summary>
        /// 显示生日祝福大横幅
        /// </summary>
        private void ShowBirthdayBanner()
        {
            try
            {
                // 使用 NotificationText 显示祝福语（会在屏幕中央显示）
                Duckov.UI.NotificationText.Push(BIRTHDAY_CAKE_DESCRIPTION);

                ModBehaviour.DevLog("[BirthdayCake] 已显示祝福横幅");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BirthdayCake] 显示横幅失败: " + e.Message);
            }
        }

        /// <summary>
        /// 调试功能：给予玩家一个生日蛋糕并显示横幅（F11 调用）
        /// </summary>
        internal void DebugGiveBirthdayCake()
        {
            try
            {
                // 检查物品是否已初始化
                if (birthdayCakeTypeId <= 0)
                {
                    ModBehaviour.DevLog("[BirthdayCake] F11: 物品未初始化，无法给予");
                    return;
                }

                // 获取玩家角色
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null)
                {
                    player = UnityEngine.Object.FindObjectOfType<CharacterMainControl>();
                }

                if (player == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] F11: 未找到玩家角色");
                    return;
                }

                // 获取玩家背包
                Item characterItem = player.CharacterItem;
                if (characterItem == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] F11: 未找到玩家 CharacterItem");
                    return;
                }

                Inventory inventory = characterItem.Inventory;
                if (inventory == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] F11: 未找到玩家背包");
                    return;
                }

                // 创建生日蛋糕物品
                Item cakeItem = ItemAssetsCollection.InstantiateSync(birthdayCakeTypeId);
                if (cakeItem == null)
                {
                    ModBehaviour.DevLog("[BirthdayCake] F11: 创建物品失败");
                    return;
                }

                // 尝试添加到背包
                bool added = inventory.AddAndMerge(cakeItem, 0);
                if (added)
                {
                    ModBehaviour.DevLog("[BirthdayCake] F11: 已给予生日蛋糕！");

                    // 显示大横幅祝福语
                    ShowBirthdayBanner();
                }
                else
                {
                    // 背包满了，销毁物品
                    UnityEngine.Object.Destroy(cakeItem.gameObject);
                    ModBehaviour.DevLog("[BirthdayCake] F11: 背包已满，无法给予");
                    Duckov.UI.NotificationText.Push("背包已满，无法给予生日蛋糕");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BirthdayCake] F11 给予失败: " + e.Message);
            }
        }
    }
}
