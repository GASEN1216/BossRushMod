using System;
using System.Collections.Generic;
using ItemStatsSystem;

namespace BossRush
{
    public static class BloodhuntTransponderConfig
    {
        public const int TYPE_ID = 500036;
        public const string BUNDLE_NAME = "bloodhunt_transponder";
        public const string PREFAB_NAME = "BossRush_ModeF_BloodhuntTransponder";
        public const string LOC_KEY_DISPLAY = "BossRush_BloodhuntTransponder";
        public const string DISPLAY_NAME_CN = "血猎收发器";
        public const string DISPLAY_NAME_EN = "Bloodhunt Transponder";
        public const string DESCRIPTION_CN = "改装过的军用定位器，能标记悬赏目标。你的命在倒数。\n<color=#BBBBBB>空装携带船票进场，击杀Boss回血，撤离带走悬赏。</color>";
        public const string DESCRIPTION_EN = "A modified military locator that marks bounties. Your life is on a timer.\n<color=#BBBBBB>Enter with a ticket and no gear, heal on Boss kills, and extract with the bounty.</color>";

        public static string GetDisplayName()
        {
            return L10n.T(DISPLAY_NAME_CN, DISPLAY_NAME_EN);
        }

        public static string GetDescription()
        {
            return L10n.T(DESCRIPTION_CN, DESCRIPTION_EN);
        }

        public static void ConfigureItem(Item item)
        {
            if (item == null) return;

            try
            {
                item.DisplayNameRaw = LOC_KEY_DISPLAY;
                item.MaxStackCount = 1;
                item.StackCount = 1;
                item.Value = 15000;
                item.Quality = 5;
                item.name = DISPLAY_NAME_EN;
                ModeFItemConfigHelper.SetHiddenMember(item, "description", GetDescription());
                ModeFItemConfigHelper.SetHiddenMember(item, "DescriptionRaw", GetDescription());

                EquipmentHelper.AddTagToItem(item, "Key");
                EquipmentHelper.AddTagToItem(item, "SpecialKey");
                EquipmentHelper.AddTagToItem(item, "Special");

                ModBehaviour.DevLog("[BloodhuntTransponderConfig] Item configured: TypeID=" + TYPE_ID);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BloodhuntTransponderConfig] ConfigureItem failed: " + e.Message);
            }
        }

        public static void RegisterConfigurator()
        {
            ItemFactory.RegisterConfigurator(TYPE_ID, ConfigureItem);
            ModBehaviour.DevLog("[BloodhuntTransponderConfig] Registered item configurator");
        }

        /// <summary>
        /// 将血猎收发器注入到基地售货机
        /// </summary>
        public static void InjectIntoShops(string targetSceneName = null)
        {
            try
            {
                string currentScene = targetSceneName;
                if (string.IsNullOrEmpty(currentScene))
                {
                    try { currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; } catch { }
                }
                if (currentScene != "Base_SceneV2") return;

                Duckov.Economy.StockShop[] shops = ObjectCache.GetStockShops();
                if (shops == null || shops.Length == 0) return;

                ModBehaviour inst = ModBehaviour.Instance;
                int addedCount = 0;
                foreach (Duckov.Economy.StockShop shop in shops)
                {
                    if (TryInjectIntoShop(shop, inst)) addedCount++;
                }

                if (addedCount > 0)
                {
                    ModBehaviour.DevLog("[BloodhuntTransponderConfig] 商店注入完成，新增 " + addedCount + " 个条目");
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BloodhuntTransponderConfig] 商店注入失败: " + e.Message);
            }
        }

        public static bool TryInjectIntoShop(Duckov.Economy.StockShop shop, ModBehaviour inst = null)
        {
            if (shop == null || shop.entries == null) return false;

            inst = inst ?? ModBehaviour.Instance;
            if (inst == null || !inst.IsBaseHubNormalMerchantShop(shop)) return false;

            foreach (Duckov.Economy.StockShop.Entry entry in shop.entries)
            {
                if (entry != null && entry.ItemTypeID == TYPE_ID) return false;
            }
            if (!BossRushPacks.IsItemOn(TYPE_ID)) return false;

            StockShopDatabase.ItemEntry itemEntry = new StockShopDatabase.ItemEntry();
            itemEntry.typeID = TYPE_ID;
            itemEntry.maxStock = 5;
            itemEntry.forceUnlock = true;
            itemEntry.priceFactor = 1f;
            itemEntry.possibility = 1f;
            itemEntry.lockInDemo = false;

            Duckov.Economy.StockShop.Entry wrapped = new Duckov.Economy.StockShop.Entry(itemEntry);
            wrapped.CurrentStock = 5;
            wrapped.Show = true;
            shop.entries.Add(wrapped);
            return true;
        }

    }
}
