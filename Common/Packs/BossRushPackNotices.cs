// ============================================================================
// BossRushPackNotices.cs - 缺包时给玩家看的统一说法（拆分版）
// ============================================================================
// 「看的」内容（百科页、成就、图鉴、收藏册格子）缺包时照常显示，标一句要订阅哪个包；
// 「做的」内容缺包时直接不出现，不用这里的文字。玩家可见文本中英双语，取用时按当前语言解析。
// ============================================================================

using Duckov.UI;

namespace BossRush
{
    internal static class BossRushPackNotices
    {
        /// <summary>
        /// 玩家碰到一个所在包没生效的入口（老档里建过的建筑、手里已有的入场物品）：弹一句要订阅哪个包，
        /// 返回 true 表示调用方应就此停手。包生效（含合集版）时返回 false，什么都不做。
        /// </summary>
        internal static bool BlockIfOff(string packId)
        {
            if (BossRushPacks.IsOn(packId)) return false;
            try { NotificationText.Push(Requires(packId)); }
            catch (System.Exception e) { UnityEngine.Debug.LogWarning("[BossRush] 缺包提示推送失败: " + e.Message); }
            return true;
        }

        /// <summary>「需要订阅「异象 · 竞技场」」。包 id 不认识时返回空串。</summary>
        internal static string Requires(string packId)
        {
            BossRushPackDefinition definition = BossRushPacks.Find(packId);
            if (definition == null) return string.Empty;
            return L10n.T("需要订阅「" + definition.NameCN + "」", "Requires " + definition.NameEN);
        }

        /// <summary>百科页顶上的一行：没装的包，这页写的东西在游戏里拿不到。</summary>
        internal static string WikiBanner(string packId)
        {
            BossRushPackDefinition definition = BossRushPacks.Find(packId);
            if (definition == null) return string.Empty;
            return L10n.T("订阅「" + definition.NameCN + "」后才能玩到这一篇写的内容。",
                "Subscribe to " + definition.NameEN + " to play what this page describes.");
        }
    }
}
