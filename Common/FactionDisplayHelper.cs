using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 共享阵营显示名称与双色板配色（Mode E HUD 深底与图鉴浅纸共用）。
    /// </summary>
    internal static class FactionDisplayHelper
    {
        private static readonly string HudTagNeutral = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.TextSecondary) + ">";
        private static readonly string HudTagUsec = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.RarityRare) + ">";
        private static readonly string HudTagBear = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.DangerText) + ">";
        private static readonly string HudTagLab = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.RarityEpic) + ">";
        private static readonly string HudTagWolf = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.WarningText) + ">";
        private static readonly string HudTagPlayer = "<color=#" + ColorUtility.ToHtmlStringRGB(BossRushHudColors.SuccessText) + ">";

        internal static string GetFactionDisplayName(Teams faction)
        {
            switch (faction)
            {
                case Teams.scav:   return L10n.T("拾荒者", "Scav");
                case Teams.usec:   return L10n.T("USEC", "USEC");
                case Teams.bear:   return L10n.T("BEAR", "BEAR");
                case Teams.lab:    return L10n.T("实验室", "Lab");
                case Teams.wolf:   return L10n.T("狼群", "Wolf");
                case Teams.player: return L10n.T("独狼", "Lone Wolf");
                default:           return string.Empty;
            }
        }

        internal static string GetHudFactionColorTag(Teams faction)
        {
            switch (faction)
            {
                case Teams.usec:   return HudTagUsec;
                case Teams.bear:   return HudTagBear;
                case Teams.lab:    return HudTagLab;
                case Teams.wolf:   return HudTagWolf;
                case Teams.player: return HudTagPlayer;
                default:           return HudTagNeutral;
            }
        }

        internal static Color GetPaperFactionColor(Teams faction)
        {
            switch (faction)
            {
                case Teams.usec:   return BossRushUIColors.RarityRare;
                case Teams.bear:   return BossRushUIColors.DangerText;
                case Teams.lab:    return BossRushUIColors.RarityEpic;
                case Teams.wolf:   return BossRushUIColors.WarningText;
                case Teams.player: return BossRushUIColors.SuccessText;
                default:           return BossRushUIColors.TextSecondary;
            }
        }
    }
}
