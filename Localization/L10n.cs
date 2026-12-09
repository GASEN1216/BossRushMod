// ============================================================================
// L10n.cs - BossRush 本地化工具类
// ============================================================================
// 模块说明：
//   提供简单的本地化支持，根据游戏语言返回中文或英文文本
//   
// 主要功能：
//   - IsChinese: 检测当前游戏语言是否为中文
//   - T(cn, en): 根据语言返回对应文本
//   - Direction(cn): 方位名称本地化
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using SodaCraft.Localizations;

namespace BossRush
{
    /// <summary>
    /// BossRush 本地化工具类
    /// </summary>
    public static class L10n
    {
        // 方位名称映射表
        private static readonly Dictionary<string, string> DirectionMap = new Dictionary<string, string>
        {
            { "东", "East" },
            { "西", "West" },
            { "南", "South" },
            { "北", "North" },
            { "正东", "East" },
            { "正西", "West" },
            { "正南", "South" },
            { "正北", "North" },
            { "东北", "Northeast" },
            { "东南", "Southeast" },
            { "西北", "Northwest" },
            { "西南", "Southwest" }
        };
        
        /// <summary>
        /// 检测当前游戏语言是否为中文
        /// <para>使用游戏内的 LocalizationManager.CurrentLanguage 而非系统语言</para>
        /// </summary>
        public static bool IsChinese
        {
            get
            {
                try
                {
                    // 使用游戏的本地化管理器获取当前语言设置
                    SystemLanguage lang = LocalizationManager.CurrentLanguage;
                    return (lang == SystemLanguage.Chinese || 
                            lang == SystemLanguage.ChineseSimplified || 
                            lang == SystemLanguage.ChineseTraditional);
                }
                catch
                {
                    // 如果检测失败，默认返回中文（保持向后兼容）
                    return true;
                }
            }
        }
        
        /// <summary>
        /// 根据语言返回对应文本
        /// </summary>
        /// <param name="cn">中文文本</param>
        /// <param name="en">英文文本</param>
        /// <returns>当前语言对应的文本</returns>
        public static string T(string cn, string en)
        {
            // 处理 null 情况
            if (cn == null && en == null) return "";
            if (cn == null) return en;
            if (en == null) return cn;
            
            return IsChinese ? cn : en;
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return "";
            }

            return LocalizationHelper.GetLocalizedText(key);
        }
        
        /// <summary>
        /// 方位名称本地化
        /// </summary>
        /// <param name="cnDirection">中文方位名称</param>
        /// <returns>本地化后的方位名称</returns>
        public static string Direction(string cnDirection)
        {
            if (string.IsNullOrEmpty(cnDirection)) return cnDirection;
            
            if (IsChinese)
            {
                return cnDirection;
            }
            
            // 尝试从映射表获取英文方位
            string enDirection;
            if (DirectionMap.TryGetValue(cnDirection, out enDirection))
            {
                return enDirection;
            }
            
            // 未找到映射，返回原始文本
            return cnDirection;
        }
        
        // ========== 龙息武器本地化 ==========
        
        /// <summary>
        /// 获取龙息武器名称
        /// </summary>
        public static string DragonBreathName
        {
            get { return T("龙息", "Dragon's Breath"); }
        }
        
        /// <summary>
        /// 获取龙息武器描述
        /// </summary>
        public static string DragonBreathDesc
        {
            get { return T("J-Lab拿赤龙残骸改的MCX。扣一次扳机你就懂了：\"生存\"和\"撤离\"之外还有第三个选项，把路烤出来。\n<color=#FF7043>【龙焰灼烧】</color>命中有 50% 概率施加灼烧：每层每秒 0.1% 最大生命 + 1 点火焰伤害，最多 10 层，持续 10 秒。",
                          "A J-Lab MCX rebuilt with Crimson Dragon scrap. One pull of the trigger teaches you there's a third option besides \"survive\" and \"extract\": roast a path through.\n<color=#FF7043>[Dragon Burn]</color> Hits have a 50% chance to apply Burn: 0.1% max HP + 1 fire damage/sec per stack, up to 10 stacks for 10s."); }
        }
        
        /// <summary>
        /// 获取龙焰灼烧Buff名称
        /// </summary>
        public static string DragonBurnName
        {
            get { return T("龙焰灼烧", "Dragon Burn"); }
        }
        
        /// <summary>
        /// 获取龙焰灼烧Buff描述
        /// </summary>
        public static string DragonBurnDesc
        {
            get { return T("龙焰沾上就灭不掉。\n<color=#FF7043>每秒 0.1%最大生命+1 火伤，叠10层，持续10秒</color>",
                          "Dragonfire clings until it burns out.\n<color=#FF7043>0.1% max HP + 1 fire damage per second, up to 10 stacks, 10 seconds</color>"); }
        }
        
        // ========== 焚天龙皇Boss本地化 ==========
        
        /// <summary>
        /// 获取焚天龙皇Boss名称
        /// </summary>
        public static string DragonKingName
        {
            get { return T("<color=red>焚天龙皇</color>", "<color=red>Skyburner Dragon Lord</color>"); }
        }
        
        /// <summary>
        /// 获取焚天龙皇出现消息
        /// </summary>
        public static string DragonKingAppeared
        {
            get { return T("热浪卷地而来——焚天龙皇降临战场！", "A scorching wave sweeps the ground--the Skyburner Dragon Lord descends!"); }
        }
        
        /// <summary>
        /// 获取焚天龙皇被击败消息
        /// </summary>
        public static string DragonKingDefeated
        {
            get { return T("烈焰渐熄，焚天龙皇终于倒下了！", "The flames subside at last--the Skyburner Dragon Lord has fallen!"); }
        }
        
        /// <summary>
        /// 获取焚天龙皇进入狂暴状态消息
        /// </summary>
        public static string DragonKingEnraged
        {
            get { return T("龙鳞怒张，焚天龙皇彻底暴怒了！", "Its scales flare crimson--the Skyburner Dragon Lord flies into a rage!"); }
        }
        
    }
}
