// ============================================================================
// EquipmentLocalization.cs - 装备本地化
// ============================================================================
// 模块说明：
//   统一管理所有自定义装备的本地化文本注入
//   - 龙套装（龙头、龙甲）
//   - 未来可扩展其他装备
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 装备本地化管理
    /// </summary>
    public static class EquipmentLocalization
    {
        #region 龙套装本地化数据
        
        // 赤龙首（原龙头）
        private static readonly string DragonHelmNameCN = "赤龙首";
        private static readonly string DragonHelmNameEN = "Crimson Dragon Helm";
        private static readonly string DragonHelmDescCN = "火龙残骸锻成的头盔，摸着还热。\n<color=#FFD700>【龙裔套装】</color>与焰鳞甲同时穿戴：\n双击方向键冲刺约2.4米。80%火焰伤害转为治疗。";
        private static readonly string DragonHelmDescEN = "A helm forged from fire dragon remains. Still warm to the touch.\n<color=#FFD700>[Dragon Set]</color> Wear with Flame Scale Armor:\nDouble-tap movement to dash about 2.4m. 80% of fire damage taken heals you.";
        
        // 焰鳞甲（原龙甲）
        private static readonly string DragonArmorNameCN = "焰鳞甲";
        private static readonly string DragonArmorNameEN = "Flame Scale Armor";
        private static readonly string DragonArmorDescCN = "护甲留着火龙胸鳞的弧度，贴身的一面总是温的。\n<color=#FFD700>【龙裔套装】</color>与赤龙首同时穿戴：\n双击方向键冲刺约2.4米。80%火焰伤害转为治疗。";
        private static readonly string DragonArmorDescEN = "Armor shaped from a fire dragon's chest scales. Warm against the skin.\n<color=#FFD700>[Dragon Set]</color> Wear with Crimson Dragon Helm:\nDouble-tap movement to dash about 2.4m. 80% of fire damage taken heals you.";
        
        #endregion
        
        #region 龙裔遗族Boss本地化数据
        
        // 龙裔遗族Boss名称（红色显示）
        private static readonly string DragonDescendantNameCN = "<color=red>龙裔遗族</color>";
        private static readonly string DragonDescendantNameEN = "<color=red>Dragon Descendant</color>";
        
        // 龙裔遗族头顶气泡台词：中英文的唯一出口是本类的 GetDragonDescendant*Dialogue()。
        // 复活台词的文字只在 DragonDescendantConfig 定义一份，这里引用，不再另写英文版本。
        private static readonly string DragonDescendantResurrectionCN = DragonDescendantConfig.ResurrectionDialogue;
        private static readonly string DragonDescendantResurrectionEN = DragonDescendantConfig.ResurrectionDialogueEN;
        private static readonly string DragonDescendantResurrectionPreludeCN = "我……";
        private static readonly string DragonDescendantResurrectionPreludeEN = "I...";
        private static readonly string DragonDescendantIceSlowCN = "这点冷，冻得住火吗……";
        private static readonly string DragonDescendantIceSlowEN = "You think a little cold can put this fire out...?";
        private static readonly string DragonDescendantIceRecoveryCN = "喘够气了？轮到我了！";
        private static readonly string DragonDescendantIceRecoveryEN = "Caught your breath? My turn!";
        
        #endregion
        
        #region 龙王套装本地化数据
        
        // 焚天龙皇Boss名称（红色显示）
        private static readonly string DragonKingBossNameCN = "<color=red>焚天龙皇</color>";
        private static readonly string DragonKingBossNameEN = "<color=red>Skyburner Dragon Lord</color>";
        
        // 龙皇之冕（龙皇专属头盔）
        private static readonly string DragonKingHelmNameCN = "龙皇之冕";
        private static readonly string DragonKingHelmNameEN = "Dragon Lord's Crown";
        private static readonly string DragonKingHelmDescCN = "龙皇遗下的冠冕，额前的王印烫得碰不得。\n<color=#FFD700>【龙皇套装】</color>与龙皇鳞铠同时穿戴：\n双击方向键冲刺约4.5米，可再接一次约2.3米冲刺。\n冲刺留下熔浆灼烧敌人。80%火焰伤害转为治疗。";
        private static readonly string DragonKingHelmDescEN = "The crown the Dragon Lord left behind. Its royal seal is too hot to touch.\n<color=#FFD700>[Dragon Lord Set]</color> Wear with Dragon Lord's Scale Mail:\nDouble-tap movement to dash about 4.5m, then chain another dash of about 2.3m.\nDashes leave burning lava. 80% of fire damage taken heals you.";
        
        // 龙皇鳞铠（龙皇专属护甲）
        private static readonly string DragonKingArmorNameCN = "龙皇鳞铠";
        private static readonly string DragonKingArmorNameEN = "Dragon Lord's Scale Mail";
        private static readonly string DragonKingArmorDescCN = "龙皇心口的鳞甲锻成，贴近时能听到微弱的跳动。\n<color=#FFD700>【龙皇套装】</color>与龙皇之冕同时穿戴：\n双击方向键冲刺约4.5米，可再接一次约2.3米冲刺。\n冲刺留下熔浆灼烧敌人。80%火焰伤害转为治疗。";
        private static readonly string DragonKingArmorDescEN = "Forged from scales over the Dragon Lord's heart. A faint beat remains.\n<color=#FFD700>[Dragon Lord Set]</color> Wear with Dragon Lord's Crown:\nDouble-tap movement to dash about 4.5m, then chain another dash of about 2.3m.\nDashes leave burning lava. 80% of fire damage taken heals you.";
        
        #endregion

        #region 幽灵女巫Boss本地化数据

        private static readonly string PhantomWitchBossNameCN = "<color=red>幽灵女巫</color>";
        private static readonly string PhantomWitchBossNameEN = "<color=red>Phantom Witch</color>";

        #endregion
        
        #region 龙息武器本地化数据
        
        // 龙息武器名称
        private static readonly string DragonBreathNameCN = "龙息";
        private static readonly string DragonBreathNameEN = "Dragon's Breath";
        
        // 龙息武器描述
        private static readonly string DragonBreathDescCN = "J-Lab拿赤龙残骸改的MCX。扣一次扳机你就懂了：「生存」和「撤离」之外还有第三个选项，把路烤出来。\n<color=#FF7043>【龙焰灼烧】</color>命中有 50% 概率施加灼烧：每层每秒 0.1% 最大生命 + 1 点火焰伤害，最多 10 层，持续 10 秒。";
        private static readonly string DragonBreathDescEN = "J-Lab bolted crimson dragon remains onto an MCX. Pull the trigger once and you'll get it: besides 'survive' and 'extract', there's a third option. Burn your way out.\n<color=#FF7043>[Dragon Burn]</color> Hits have a 50% chance to burn: 0.1% max HP + 1 fire damage per stack per second, up to 10 stacks, 10s.";
        
        #endregion
        
        #region 龙焰灼烧Buff本地化数据
        
        // 龙焰灼烧Buff名称
        private static readonly string DragonBurnNameCN = "龙焰灼烧";
        private static readonly string DragonBurnNameEN = "Dragon Burn";
        
        // 龙焰灼烧Buff描述
        private static readonly string DragonBurnDescCN = "龙焰沾上就灭不掉。\n<color=#FF7043>每秒 0.1%最大生命+1 火伤，叠10层，持续10秒</color>";
        private static readonly string DragonBurnDescEN = "Dragonfire clings until it burns out.\n<color=#FF7043>0.1% max HP + 1 fire damage per second, up to 10 stacks, 10 seconds</color>";
        
        #endregion
        
        #region 公共方法
        
        /// <summary>
        /// 注入所有装备本地化
        /// </summary>
        public static void InjectAllEquipmentLocalizations()
        {
            try
            {
                InjectDragonSetLocalization();
                InjectDragonKingSetLocalization();  // 龙王套装
                InjectPhantomWitchBossLocalization();
                InjectDragonDescendantLocalization();
                InjectDragonBreathWeaponLocalization();
                InjectDragonBurnBuffLocalization();
                InjectFrostSetLocalization();       // 冰霜套装
                InjectThunderSetLocalization();     // 雷霆套装
                SkyIslandBossGearConfig.InjectLocalization();  // 天空岛头目 / 岛主的专属装备
                ModBehaviour.DevLog("[EquipmentLocalization] 所有装备本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入装备本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 注入龙裔遗族Boss本地化
        /// </summary>
        public static void InjectDragonDescendantLocalization()
        {
            try
            {
                string displayName = L10n.T(DragonDescendantNameCN, DragonDescendantNameEN);
                
                // 注入Boss名称键
                LocalizationHelper.InjectLocalization(DragonDescendantConfig.BOSS_NAME_KEY, displayName);
                LocalizationHelper.InjectLocalization("Characters_" + DragonDescendantConfig.BOSS_NAME_KEY, displayName);
                LocalizationHelper.InjectLocalization("DragonDescendant_Preset", displayName);
                LocalizationHelper.InjectLocalization(DragonDescendantConfig.BOSS_NAME_CN, displayName);
                LocalizationHelper.InjectLocalization(DragonDescendantConfig.BOSS_NAME_EN, displayName);
                LocalizationHelper.InjectLocalization("龙裔遗族", displayName);
                
                ModBehaviour.DevLog("[EquipmentLocalization] 龙裔遗族本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入龙裔遗族本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 获取龙裔遗族显示名称
        /// </summary>
        public static string GetDragonDescendantName()
        {
            return L10n.T(DragonDescendantNameCN, DragonDescendantNameEN);
        }
        
        /// <summary>
        /// 获取龙裔遗族复活台词
        /// </summary>
        public static string GetDragonDescendantResurrectionDialogue()
        {
            return L10n.T(DragonDescendantResurrectionCN, DragonDescendantResurrectionEN);
        }

        /// <summary>
        /// 获取龙裔遗族复活前的半句台词（悬念）
        /// </summary>
        public static string GetDragonDescendantResurrectionPrelude()
        {
            return L10n.T(DragonDescendantResurrectionPreludeCN, DragonDescendantResurrectionPreludeEN);
        }

        /// <summary>
        /// 获取龙裔遗族被冰冻减速时的气泡台词
        /// </summary>
        public static string GetDragonDescendantIceSlowDialogue()
        {
            return L10n.T(DragonDescendantIceSlowCN, DragonDescendantIceSlowEN);
        }

        /// <summary>
        /// 获取龙裔遗族从冰冻中恢复时的气泡台词
        /// </summary>
        public static string GetDragonDescendantIceRecoveryDialogue()
        {
            return L10n.T(DragonDescendantIceRecoveryCN, DragonDescendantIceRecoveryEN);
        }
        
        /// <summary>
        /// 注入龙套装本地化（龙头 + 龙甲）
        /// </summary>
        public static void InjectDragonSetLocalization()
        {
            InjectDragonHelmLocalization(0);
            InjectDragonArmorLocalization(0);
        }
        
        /// <summary>
        /// 注入龙王套装本地化（龙王之冕 + 龙王鳞铠 + Boss名称）
        /// </summary>
        public static void InjectDragonKingSetLocalization()
        {
            InjectDragonKingBossLocalization();
            InjectDragonKingHelmLocalization(0);
            InjectDragonKingArmorLocalization(0);
            InjectDragonKingBossGunLocalization();
        }
        
        /// <summary>
        /// 注入焚天龙皇Boss名称本地化
        /// </summary>
        public static void InjectDragonKingBossLocalization()
        {
            try
            {
                string displayName = L10n.T(DragonKingBossNameCN, DragonKingBossNameEN);
                
                // 注入Boss名称键（与DragonKingConfig.BossNameKey一致）
                LocalizationHelper.InjectLocalization(DragonKingConfig.BossNameKey, displayName);
                LocalizationHelper.InjectLocalization("Characters_" + DragonKingConfig.BossNameKey, displayName);
                LocalizationHelper.InjectLocalization("DragonKing_Preset", displayName);
                LocalizationHelper.InjectLocalization(DragonKingConfig.BossNameCN, displayName);
                LocalizationHelper.InjectLocalization(DragonKingConfig.BossNameEN, displayName);
                // 也注入旧名称键以保持兼容
                LocalizationHelper.InjectLocalization("龙王", displayName);
                LocalizationHelper.InjectLocalization("Dragon King", displayName);
                
                ModBehaviour.DevLog("[EquipmentLocalization] 焚天龙皇Boss本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入焚天龙皇Boss本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 获取焚天龙皇Boss显示名称
        /// </summary>
        public static string GetDragonKingBossName()
        {
            return L10n.T(DragonKingBossNameCN, DragonKingBossNameEN);
        }

        /// <summary>
        /// 注入幽灵女巫Boss名称本地化
        /// </summary>
        public static void InjectPhantomWitchBossLocalization()
        {
            try
            {
                string displayName = L10n.T(PhantomWitchBossNameCN, PhantomWitchBossNameEN);

                LocalizationHelper.InjectLocalization(PhantomWitchConfig.BossNameKey, displayName);
                LocalizationHelper.InjectLocalization("Characters_" + PhantomWitchConfig.BossNameKey, displayName);
                LocalizationHelper.InjectLocalization("PhantomWitch_Preset", displayName);
                LocalizationHelper.InjectLocalization(PhantomWitchConfig.BossNameCN, displayName);
                LocalizationHelper.InjectLocalization(PhantomWitchConfig.BossNameEN, displayName);

                ModBehaviour.DevLog("[EquipmentLocalization] 幽灵女巫Boss本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入幽灵女巫Boss本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 注入龙头本地化
        /// </summary>
        /// <param name="typeId">物品 TypeID，用于注入 Item_xxx 键（0 表示不注入）</param>
        public static void InjectDragonHelmLocalization(int typeId)
        {
            try
            {
                string displayName = L10n.T(DragonHelmNameCN, DragonHelmNameEN);
                string description = L10n.T(DragonHelmDescCN, DragonHelmDescEN);
                
                // 注入原始键（Item 的 displayName 字段值为 "龙头"）
                LocalizationHelper.InjectLocalization("龙头", displayName);
                LocalizationHelper.InjectLocalization("龙头_Desc", description);
                
                // 注入物品 ID 键
                if (typeId > 0)
                {
                    string itemKey = "Item_" + typeId;
                    LocalizationHelper.InjectLocalization(itemKey, displayName);
                    LocalizationHelper.InjectLocalization(itemKey + "_Desc", description);
                }
                
                ModBehaviour.DevLog("[EquipmentLocalization] 赤龙首本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入赤龙首本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 注入龙甲本地化
        /// </summary>
        /// <param name="typeId">物品 TypeID，用于注入 Item_xxx 键（0 表示不注入）</param>
        public static void InjectDragonArmorLocalization(int typeId)
        {
            try
            {
                string displayName = L10n.T(DragonArmorNameCN, DragonArmorNameEN);
                string description = L10n.T(DragonArmorDescCN, DragonArmorDescEN);
                
                // 注入原始键（Item 的 displayName 字段值为 "龙甲"）
                LocalizationHelper.InjectLocalization("龙甲", displayName);
                LocalizationHelper.InjectLocalization("龙甲_Desc", description);
                
                // 注入物品 ID 键
                if (typeId > 0)
                {
                    string itemKey = "Item_" + typeId;
                    LocalizationHelper.InjectLocalization(itemKey, displayName);
                    LocalizationHelper.InjectLocalization(itemKey + "_Desc", description);
                }
                
                ModBehaviour.DevLog("[EquipmentLocalization] 焰鳞甲本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入焰鳞甲本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 注入龙王之冕本地化
        /// </summary>
        /// <param name="typeId">物品 TypeID，用于注入 Item_xxx 键（0 表示不注入）</param>
        public static void InjectDragonKingHelmLocalization(int typeId)
        {
            try
            {
                string displayName = L10n.T(DragonKingHelmNameCN, DragonKingHelmNameEN);
                string description = L10n.T(DragonKingHelmDescCN, DragonKingHelmDescEN);
                
                // 注入原始键（Unity Prefab 中 displayName 字段值）
                LocalizationHelper.InjectLocalization("dragonking_Helmet_Item", displayName);
                LocalizationHelper.InjectLocalization("dragonking_Helmet_Item_Desc", description);
                // 也注入旧名称与新名称键以保持兼容
                LocalizationHelper.InjectLocalization("龙王之冕", displayName);
                LocalizationHelper.InjectLocalization("龙王之冕_Desc", description);
                LocalizationHelper.InjectLocalization("龙皇之冕", displayName);
                LocalizationHelper.InjectLocalization("龙皇之冕_Desc", description);
                
                // 注入物品 ID 键
                if (typeId > 0)
                {
                    string itemKey = "Item_" + typeId;
                    LocalizationHelper.InjectLocalization(itemKey, displayName);
                    LocalizationHelper.InjectLocalization(itemKey + "_Desc", description);
                }
                
                ModBehaviour.DevLog("[EquipmentLocalization] 龙王之冕本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入龙王之冕本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 注入龙王鳞铠本地化
        /// </summary>
        /// <param name="typeId">物品 TypeID，用于注入 Item_xxx 键（0 表示不注入）</param>
        public static void InjectDragonKingArmorLocalization(int typeId)
        {
            try
            {
                string displayName = L10n.T(DragonKingArmorNameCN, DragonKingArmorNameEN);
                string description = L10n.T(DragonKingArmorDescCN, DragonKingArmorDescEN);
                
                // 注入原始键（Unity Prefab 中 displayName 字段值）
                LocalizationHelper.InjectLocalization("dragonking_Armor_Item", displayName);
                LocalizationHelper.InjectLocalization("dragonking_Armor_Item_Desc", description);
                // 也注入旧名称与新名称键以保持兼容
                LocalizationHelper.InjectLocalization("龙王鳞铠", displayName);
                LocalizationHelper.InjectLocalization("龙王鳞铠_Desc", description);
                LocalizationHelper.InjectLocalization("龙皇鳞铠", displayName);
                LocalizationHelper.InjectLocalization("龙皇鳞铠_Desc", description);
                
                // 注入物品 ID 键
                if (typeId > 0)
                {
                    string itemKey = "Item_" + typeId;
                    LocalizationHelper.InjectLocalization(itemKey, displayName);
                    LocalizationHelper.InjectLocalization(itemKey + "_Desc", description);
                }
                
                ModBehaviour.DevLog("[EquipmentLocalization] 龙王鳞铠本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入龙王鳞铠本地化失败: " + e.Message);
            }
        }

        /// <summary>
        /// 注入焚天龙铳本地化
        /// </summary>
        public static void InjectDragonKingBossGunLocalization()
        {
            try
            {
                DragonKingBossGunConfig.InjectLocalization();
                ModBehaviour.DevLog("[EquipmentLocalization] 焚天龙铳本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入焚天龙铳本地化失败: " + e.Message);
            }
        }
        
        #endregion
        
        #region 辅助方法 - 获取本地化文本
        
        /// <summary>
        /// 获取赤龙首显示名称
        /// </summary>
        public static string GetDragonHelmName()
        {
            return L10n.T(DragonHelmNameCN, DragonHelmNameEN);
        }
        
        /// <summary>
        /// 获取赤龙首描述
        /// </summary>
        public static string GetDragonHelmDescription()
        {
            return L10n.T(DragonHelmDescCN, DragonHelmDescEN);
        }
        
        /// <summary>
        /// 获取焰鳞甲显示名称
        /// </summary>
        public static string GetDragonArmorName()
        {
            return L10n.T(DragonArmorNameCN, DragonArmorNameEN);
        }
        
        /// <summary>
        /// 获取焰鳞甲描述
        /// </summary>
        public static string GetDragonArmorDescription()
        {
            return L10n.T(DragonArmorDescCN, DragonArmorDescEN);
        }
        
        /// <summary>
        /// 获取龙王之冕显示名称
        /// </summary>
        public static string GetDragonKingHelmName()
        {
            return L10n.T(DragonKingHelmNameCN, DragonKingHelmNameEN);
        }
        
        /// <summary>
        /// 获取龙王之冕描述
        /// </summary>
        public static string GetDragonKingHelmDescription()
        {
            return L10n.T(DragonKingHelmDescCN, DragonKingHelmDescEN);
        }
        
        /// <summary>
        /// 获取龙王鳞铠显示名称
        /// </summary>
        public static string GetDragonKingArmorName()
        {
            return L10n.T(DragonKingArmorNameCN, DragonKingArmorNameEN);
        }
        
        /// <summary>
        /// 获取龙王鳞铠描述
        /// </summary>
        public static string GetDragonKingArmorDescription()
        {
            return L10n.T(DragonKingArmorDescCN, DragonKingArmorDescEN);
        }
        
        #endregion
        
        #region 龙息武器本地化方法
        
        /// <summary>
        /// 注入龙息武器本地化
        /// </summary>
        public static void InjectDragonBreathWeaponLocalization()
        {
            try
            {
                string displayName = L10n.T(DragonBreathNameCN, DragonBreathNameEN);
                string description = L10n.T(DragonBreathDescCN, DragonBreathDescEN);
                
                // 注入原始键（Item 的 displayName 字段值为 "龙息"）
                LocalizationHelper.InjectLocalization("龙息", displayName);
                LocalizationHelper.InjectLocalization("龙息_Desc", description);
                
                // 注入 DragonBreathConfig 中定义的本地化键
                LocalizationHelper.InjectLocalization(DragonBreathConfig.LOC_KEY_WEAPON_NAME, displayName);
                LocalizationHelper.InjectLocalization(DragonBreathConfig.LOC_KEY_WEAPON_DESC, description);
                
                // 注入物品 ID 键（TypeID = 500005）
                int typeId = DragonBreathConfig.WEAPON_TYPE_ID;
                string itemKey = "Item_" + typeId;
                LocalizationHelper.InjectLocalization(itemKey, displayName);
                LocalizationHelper.InjectLocalization(itemKey + "_Desc", description);
                
                ModBehaviour.DevLog("[EquipmentLocalization] 龙息武器本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入龙息武器本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 获取龙息武器显示名称
        /// </summary>
        public static string GetDragonBreathName()
        {
            return L10n.T(DragonBreathNameCN, DragonBreathNameEN);
        }
        
        /// <summary>
        /// 获取龙息武器描述
        /// </summary>
        public static string GetDragonBreathDescription()
        {
            return L10n.T(DragonBreathDescCN, DragonBreathDescEN);
        }
        
        #endregion
        
        #region 龙焰灼烧Buff本地化方法
        
        /// <summary>
        /// 注入龙焰灼烧Buff本地化
        /// </summary>
        public static void InjectDragonBurnBuffLocalization()
        {
            try
            {
                string displayName = L10n.T(DragonBurnNameCN, DragonBurnNameEN);
                string description = L10n.T(DragonBurnDescCN, DragonBurnDescEN);
                
                // 注入 DragonBreathConfig 中定义的本地化键
                LocalizationHelper.InjectLocalization(DragonBreathConfig.LOC_KEY_BUFF_NAME, displayName);
                LocalizationHelper.InjectLocalization(DragonBreathConfig.LOC_KEY_BUFF_DESC, description);
                
                // 注入原始键（Buff 的 displayName 字段值）
                LocalizationHelper.InjectLocalization("龙焰灼烧", displayName);
                LocalizationHelper.InjectLocalization("龙焰灼烧_Desc", description);
                
                // 注入 Buff ID 键（BuffID = 500006）
                int buffId = DragonBreathConfig.BUFF_ID;
                string buffKey = "Buff_" + buffId;
                LocalizationHelper.InjectLocalization(buffKey, displayName);
                LocalizationHelper.InjectLocalization(buffKey + "_Desc", description);
                
                ModBehaviour.DevLog("[EquipmentLocalization] 龙焰灼烧Buff本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入龙焰灼烧Buff本地化失败: " + e.Message);
            }
        }
        
        /// <summary>
        /// 获取龙焰灼烧Buff显示名称
        /// </summary>
        public static string GetDragonBurnName()
        {
            return L10n.T(DragonBurnNameCN, DragonBurnNameEN);
        }
        
        /// <summary>
        /// 获取龙焰灼烧Buff描述
        /// </summary>
        public static string GetDragonBurnDescription()
        {
            return L10n.T(DragonBurnDescCN, DragonBurnDescEN);
        }
        
        #endregion

        #region 冰霜套装本地化数据

        // 霜冠（冰霜头盔）
        private static readonly string FrostHelmNameCN = "霜冠";
        private static readonly string FrostHelmNameEN = "Frost Crown";
        private static readonly string FrostHelmDescCN = "冠沿结着白霜，隔着手套也冷。\n<color=#87CEEB>【寒冰之护】穿齐 2 件</color>\n<color=#AADDFF>冰抗 +50%，受到的冰伤有一半转成治疗。\n命中时追加冰伤，可能冻住目标；被近身打中时，可能把攻击者冻住。</color>\n<color=#BBBBBB>来源：「???」首领掉落 / 叮当的小店（好感 6）</color>";
        private static readonly string FrostHelmDescEN = "Frost rims the crown. Cold even through gloves.\n<color=#87CEEB>[Frost Ward] Requires 2 pieces</color>\n<color=#AADDFF>Ice Resist +50%; half the ice damage you take heals you.\nYour hits add ice damage and may freeze the target. Close-range attackers who hit you may get frozen.</color>\n<color=#BBBBBB>Source: \"???\" boss drop / Dingdang's Shop (affinity 6)</color>";

        // 寒冰铠甲
        private static readonly string FrostArmorNameCN = "寒冰铠甲";
        private static readonly string FrostArmorNameEN = "Ice Armor";
        private static readonly string FrostArmorDescCN = "铠甲内侧凝着冰，走动时簌簌作响。\n<color=#87CEEB>【寒冰之护】穿齐 2 件</color>\n<color=#AADDFF>冰抗 +50%，受到的冰伤有一半转成治疗。\n命中时追加冰伤，可能冻住目标；被近身打中时，可能把攻击者冻住。</color>\n<color=#BBBBBB>来源：「???」首领掉落 / 叮当的小店（好感 6）</color>";
        private static readonly string FrostArmorDescEN = "Ice lines the armor, crackling with each step.\n<color=#87CEEB>[Frost Ward] Requires 2 pieces</color>\n<color=#AADDFF>Ice Resist +50%; half the ice damage you take heals you.\nYour hits add ice damage and may freeze the target. Close-range attackers who hit you may get frozen.</color>\n<color=#BBBBBB>Source: \"???\" boss drop / Dingdang's Shop (affinity 6)</color>";

        // 冰冻 Buff
        private static readonly string FrostBuffNameCN = "冰冻";
        private static readonly string FrostBuffNameEN = "Frozen";
        private static readonly string FrostBuffDescCN = "冻住了，走不动道。";
        private static readonly string FrostBuffDescEN = "Frozen stiff. Can barely move.";

        #endregion

        #region 雷霆套装本地化数据

        // 雷神之角（雷霆头盔）
        private static readonly string ThunderHelmNameCN = "雷神之角";
        private static readonly string ThunderHelmNameEN = "Thunder Horn";
        private static readonly string ThunderHelmDescCN = "角尖不时跳出电弧。\n<color=#FFD700>【雷霆之怒】穿齐 2 件</color>\n<color=#FFEE88>电抗 +50%，受到的电伤有一半转成治疗。\n命中时电弧会跳向附近的敌人；被近身打中时，可能在身边炸开一圈雷霆反震。</color>\n<color=#BBBBBB>来源：风暴区 Boss / 叮当的小店（好感 6）</color>";
        private static readonly string ThunderHelmDescEN = "Arcs flicker between the horns.\n<color=#FFD700>[Thunder's Wrath] Requires 2 pieces</color>\n<color=#FFEE88>Shock Resist +50%; half the shock damage you take heals you.\nYour hits arc to nearby foes. Close-range attackers who hit you may set off a counter-shock around you.</color>\n<color=#BBBBBB>Source: Storm Zone boss / Dingdang's Shop (affinity 6)</color>";

        // 雷霆战甲
        private static readonly string ThunderArmorNameCN = "雷霆战甲";
        private static readonly string ThunderArmorNameEN = "Thunder Armor";
        private static readonly string ThunderArmorDescCN = "甲片间藏着电光，碰一下就麻手。\n<color=#FFD700>【雷霆之怒】穿齐 2 件</color>\n<color=#FFEE88>电抗 +50%，受到的电伤有一半转成治疗。\n命中时电弧会跳向附近的敌人；被近身打中时，可能在身边炸开一圈雷霆反震。</color>\n<color=#BBBBBB>来源：风暴区 Boss / 叮当的小店（好感 6）</color>";
        private static readonly string ThunderArmorDescEN = "Sparks hide between the plates. A touch numbs your fingers.\n<color=#FFD700>[Thunder's Wrath] Requires 2 pieces</color>\n<color=#FFEE88>Shock Resist +50%; half the shock damage you take heals you.\nYour hits arc to nearby foes. Close-range attackers who hit you may set off a counter-shock around you.</color>\n<color=#BBBBBB>Source: Storm Zone boss / Dingdang's Shop (affinity 6)</color>";

        #endregion

        #region 冰霜套装本地化注入

        /// <summary>
        /// 注入冰霜套装本地化
        /// </summary>
        public static void InjectFrostSetLocalization()
        {
            try
            {
                // 霜冠
                string frostHelmName = L10n.T(FrostHelmNameCN, FrostHelmNameEN);
                string frostHelmDesc = L10n.T(FrostHelmDescCN, FrostHelmDescEN);
                LocalizationHelper.InjectLocalization("BossRush_FrostCrown", frostHelmName);
                LocalizationHelper.InjectLocalization("BossRush_FrostCrown_Desc", frostHelmDesc);
                LocalizationHelper.InjectLocalization("霜冠", frostHelmName);
                LocalizationHelper.InjectLocalization("霜冠_Desc", frostHelmDesc);
                LocalizationHelper.InjectLocalization("Item_500053", frostHelmName);
                LocalizationHelper.InjectLocalization("Item_500053_Desc", frostHelmDesc);

                // 寒冰铠甲
                string frostArmorName = L10n.T(FrostArmorNameCN, FrostArmorNameEN);
                string frostArmorDesc = L10n.T(FrostArmorDescCN, FrostArmorDescEN);
                LocalizationHelper.InjectLocalization("BossRush_IceArmor", frostArmorName);
                LocalizationHelper.InjectLocalization("BossRush_IceArmor_Desc", frostArmorDesc);
                LocalizationHelper.InjectLocalization("寒冰铠甲", frostArmorName);
                LocalizationHelper.InjectLocalization("寒冰铠甲_Desc", frostArmorDesc);
                LocalizationHelper.InjectLocalization("Item_500054", frostArmorName);
                LocalizationHelper.InjectLocalization("Item_500054_Desc", frostArmorDesc);

                // 冰冻 Buff
                string frostBuffName = L10n.T(FrostBuffNameCN, FrostBuffNameEN);
                string frostBuffDesc = L10n.T(FrostBuffDescCN, FrostBuffDescEN);
                LocalizationHelper.InjectLocalization("FrostSet_Freeze", frostBuffName);
                LocalizationHelper.InjectLocalization("FrostSet_Freeze_Desc", frostBuffDesc);

                ModBehaviour.DevLog("[EquipmentLocalization] 冰霜套装本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入冰霜套装本地化失败: " + e.Message);
            }
        }

        /// <summary>
        /// 获取霜冠显示名称
        /// </summary>
        public static string GetFrostHelmName()
        {
            return L10n.T(FrostHelmNameCN, FrostHelmNameEN);
        }

        /// <summary>
        /// 获取寒冰铠甲显示名称
        /// </summary>
        public static string GetFrostArmorName()
        {
            return L10n.T(FrostArmorNameCN, FrostArmorNameEN);
        }

        #endregion

        #region 雷霆套装本地化注入

        /// <summary>
        /// 注入雷霆套装本地化
        /// </summary>
        public static void InjectThunderSetLocalization()
        {
            try
            {
                // 雷神之角
                string thunderHelmName = L10n.T(ThunderHelmNameCN, ThunderHelmNameEN);
                string thunderHelmDesc = L10n.T(ThunderHelmDescCN, ThunderHelmDescEN);
                LocalizationHelper.InjectLocalization("BossRush_ThunderHorn", thunderHelmName);
                LocalizationHelper.InjectLocalization("BossRush_ThunderHorn_Desc", thunderHelmDesc);
                LocalizationHelper.InjectLocalization("雷神之角", thunderHelmName);
                LocalizationHelper.InjectLocalization("雷神之角_Desc", thunderHelmDesc);
                LocalizationHelper.InjectLocalization("Item_500055", thunderHelmName);
                LocalizationHelper.InjectLocalization("Item_500055_Desc", thunderHelmDesc);

                // 雷霆战甲
                string thunderArmorName = L10n.T(ThunderArmorNameCN, ThunderArmorNameEN);
                string thunderArmorDesc = L10n.T(ThunderArmorDescCN, ThunderArmorDescEN);
                LocalizationHelper.InjectLocalization("BossRush_ThunderArmor", thunderArmorName);
                LocalizationHelper.InjectLocalization("BossRush_ThunderArmor_Desc", thunderArmorDesc);
                LocalizationHelper.InjectLocalization("雷霆战甲", thunderArmorName);
                LocalizationHelper.InjectLocalization("雷霆战甲_Desc", thunderArmorDesc);
                LocalizationHelper.InjectLocalization("Item_500056", thunderArmorName);
                LocalizationHelper.InjectLocalization("Item_500056_Desc", thunderArmorDesc);

                ModBehaviour.DevLog("[EquipmentLocalization] 雷霆套装本地化注入完成");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[EquipmentLocalization] 注入雷霆套装本地化失败: " + e.Message);
            }
        }

        /// <summary>
        /// 获取雷神之角显示名称
        /// </summary>
        public static string GetThunderHelmName()
        {
            return L10n.T(ThunderHelmNameCN, ThunderHelmNameEN);
        }

        /// <summary>
        /// 获取雷霆战甲显示名称
        /// </summary>
        public static string GetThunderArmorName()
        {
            return L10n.T(ThunderArmorNameCN, ThunderArmorNameEN);
        }

        #endregion
    }
}
