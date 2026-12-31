// ============================================================================
// RaidTierConfig.cs - 每图险境档位（E）12 档律令数值表与地图白名单
// ============================================================================
// 仅对正常出击生效：7 张官方出击图（StormSurgeRules.BuffMainScenes）+ 3 张自研出击图。
// 0 档表示原版无修改；1..12 档为累进律令（选第 N 档同时背负 Ⅰ..N 的全部律令）。
// 全部玩家文本使用 GBK 字符与双语 L10n.T。
// ============================================================================

using System;
using System.Text;
using Duckov.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal static class RaidTierConfig
    {
        internal const int MaxTier = 12;

        internal static readonly string[] OfficialMapIds =
        {
            "Level_GroundZero_Main",
            "Level_HiddenWarehouse_Main",
            "Level_Farm_Main",
            "Level_JLab_Main",
            "Level_SnowMilitaryBase_Main",
            "Level_SnowMilitaryBase_ColdStorage_Main",
            "Level_StormZone_Main",
        };

        internal static readonly string[] SupportedMapIds =
        {
            "Level_GroundZero_Main",
            "Level_HiddenWarehouse_Main",
            "Level_Farm_Main",
            "Level_JLab_Main",
            "Level_SnowMilitaryBase_Main",
            "Level_SnowMilitaryBase_ColdStorage_Main",
            "Level_StormZone_Main",
            SkyIslandSceneReferenceBridge.SceneId,
            TidegateRaidScene.SceneId,
            LastShiftRaidScene.SceneId,
            MyriadRaidScene.SceneId,
        };

        static RaidTierConfig()
        {
            if (MoonwatchRaidScene.Enabled)
            {
                var expanded = new string[SupportedMapIds.Length + 1];
                Array.Copy(SupportedMapIds, expanded, SupportedMapIds.Length);
                expanded[expanded.Length - 1] = MoonwatchRaidScene.SceneId;
                SupportedMapIds = expanded;
            }
        }

        private static readonly string[] RomanNumerals =
        {
            "0", "Ⅰ", "Ⅱ", "Ⅲ", "Ⅳ", "Ⅴ", "Ⅵ", "Ⅶ", "Ⅷ", "Ⅸ", "Ⅹ", "Ⅺ", "Ⅻ"
        };

        private static readonly float[] GruntHealthMultipliers =
        {
            1.0f, 1.3f, 1.6f, 2.0f, 2.5f, 3.0f, 3.5f, 4.5f, 5.5f, 6.5f, 8.0f, 9.0f, 10.0f
        };

        private static readonly float[] BossHealthMultipliers =
        {
            1.0f, 1.5f, 2.0f, 3.0f, 4.5f, 6.0f, 9.0f, 12.0f, 16.0f, 22.0f, 30.0f, 42.0f, 60.0f
        };

        private static readonly float[] LootBonusRates =
        {
            0f, 0.15f, 0.30f, 0.45f, 0.60f, 0.80f, 1.00f, 1.20f, 1.50f, 1.80f, 2.10f, 2.40f, 2.80f
        };

        internal static int ClampTier(int tier)
        {
            if (tier < 0) return 0;
            if (tier > MaxTier) return MaxTier;
            return tier;
        }

        internal static string Roman(int tier)
        {
            int clamped = ClampTier(tier);
            return RomanNumerals[clamped];
        }

        internal static float GruntHealthMultiplier(int tier)
        {
            return GruntHealthMultipliers[ClampTier(tier)];
        }

        internal static float BossHealthMultiplier(int tier)
        {
            return BossHealthMultipliers[ClampTier(tier)];
        }

        internal static float EnemyDamageMultiplier(int tier)
        {
            int clamped = ClampTier(tier);
            return 1f + clamped * 0.05f;
        }

        internal static float LootBonusRate(int tier)
        {
            return LootBonusRates[ClampTier(tier)];
        }

        internal static int QualityFloorBonus(int tier)
        {
            int clamped = ClampTier(tier);
            if (clamped >= 12) return 4;
            if (clamped >= 9) return 3;
            if (clamped >= 6) return 2;
            if (clamped >= 3) return 1;
            return 0;
        }

        internal static bool IsSupportedMapId(string mapId)
        {
            if (string.IsNullOrEmpty(mapId)) return false;
            for (int i = 0; i < SupportedMapIds.Length; i++)
            {
                if (string.Equals(mapId, SupportedMapIds[i], StringComparison.Ordinal)) return true;
            }
            return false;
        }

        internal static bool IsModMapId(string mapId)
        {
            return string.Equals(mapId, SkyIslandSceneReferenceBridge.SceneId, StringComparison.Ordinal)
                || string.Equals(mapId, TidegateRaidScene.SceneId, StringComparison.Ordinal)
                || (MyriadRaidScene.Enabled && string.Equals(mapId, MyriadRaidScene.SceneId, StringComparison.Ordinal))
                || (MoonwatchRaidScene.Enabled && string.Equals(mapId, MoonwatchRaidScene.SceneId, StringComparison.Ordinal))
                || string.Equals(mapId, LastShiftRaidScene.SceneId, StringComparison.Ordinal);
        }

        internal static string ResolveActiveMapId(Scene ownerScene)
        {
            string modId = FieldAdventureSupport.ModRaidSceneIdOf(ownerScene);
            if (!string.IsNullOrEmpty(modId)) return modId;
            try
            {
                string mainId = MultiSceneCore.MainSceneID;
                if (IsSupportedMapId(mainId)) return mainId;
            }
            catch (Exception e) { ModBehaviour.DevLog("[RaidTiers] 读取主场景 ID 失败: " + e.Message); }
            return null;
        }

        /// <summary>迷宫若无独立选图条目，且自身选档为 0 时，继承 37 号雪地基地档位。</summary>
        internal static string FallbackParentMapId(string mapId)
        {
            if (string.Equals(mapId, "Level_SnowMilitaryBase_ColdStorage_Main", StringComparison.Ordinal))
            {
                return "Level_SnowMilitaryBase_Main";
            }
            return null;
        }

        internal static ArenaTrialProfile BuildTrialProfile(int tier)
        {
            int t = ClampTier(tier);
            ArenaTrialProfile p = new ArenaTrialProfile();
            if (t <= 0) return p;

            if (t >= 1)
            {
                p.OmenWavesMin = 1;
                p.OmenWavesMax = 1;
            }
            if (t >= 2)
            {
                p.CurseLevel = t >= 8 ? 2 : 1;
            }
            if (t >= 3)
            {
                p.Affixes = t >= 11 ? 2 : 1;
                p.FinaleAffixes = p.Affixes;
                p.AffixDistinctKinds = true;
            }
            if (t >= 4)
            {
                p.HazardSecondsMin = t >= 8 ? 20f : 30f;
                p.HazardSecondsMax = t >= 8 ? 32f : 45f;
                p.HazardDoubleChance = t >= 8 ? 0.35f : 0f;
            }
            if (t >= 6) p.Blind = true;
            if (t >= 10) p.BloodDebt = true;
            return p;
        }

        internal static string FormatTierBadge(int tier)
        {
            int t = ClampTier(tier);
            if (t <= 0) return string.Empty;
            if (t >= MaxTier) return L10n.T("险境 Ⅻ · 炼狱", "Tier Ⅻ · Inferno");
            return L10n.T("险境 ", "Tier ") + Roman(t);
        }

        internal static string FormatShortStepTitle(int tier)
        {
            int t = ClampTier(tier);
            if (t <= 0) return L10n.T("无险境 (0)", "None (0)");
            if (t >= MaxTier) return L10n.T("险境 Ⅻ (炼狱)", "Tier Ⅻ (Inferno)");
            return L10n.T("险境 ", "Tier ") + Roman(t);
        }

        internal static string EdictHeadline(int tier)
        {
            switch (tier)
            {
                case 1: return L10n.T("天象无常：每 4-6 分钟变天（暴雪/雷暴/血月/永夜/暴雨）", "Shifting Omens: Weather shifts every 4-6 min");
                case 2: return L10n.T("厄运：每次变天抽 1 条诅咒", "Hex: Rolls 1 curse per weather shift");
                case 3: return L10n.T("凶相（Boss 1 词缀）+ 警觉", "Ominous Boss (+1 affix) + Alert grunts");
                case 4: return L10n.T("天灾：每 30-45 秒在附近落灾", "Hazards: Strikes nearby every 30-45s");
                case 5: return L10n.T("精英潮：三成小兵带 1 条词缀", "Elite Tide: 30% grunts carry an affix");
                case 6: return L10n.T("失明（视野收窄）+ 增援（Boss 必带护驾）", "Blindness + Reinforcements (Boss Escort)");
                case 7: return L10n.T("追猎：入图后精英小队追击猎杀", "Manhunt: Elite stalker squad hunts you");
                case 8: return L10n.T("厄运·重 + 天灾连环（可叠两种）", "Dire Hex + Chain Hazards (double stack)");
                case 9: return L10n.T("夜长梦多：每多待 5 分钟敌伤 +5%", "Drawn Out: Enemy dmg +5% every 5 min");
                case 10: return L10n.T("血债：仅击杀回血，Boss 命中压生命上限", "Blood Debt: Only kills heal; Boss hits cap HP");
                case 11: return L10n.T("凶煞（Boss 2 条词缀）+ 天翻地覆（变天加速）", "Baleful (Boss 2 affixes) + Rapid Omens");
                case 12: return L10n.T("炼狱：六成小兵带词缀 + 脚下地火 + 暗红天色余烬", "Inferno: 60% affix grunts + Hellfire + Crimson sky");
                default: return L10n.T("常规险度与收获，不施加任何险境律令", "Standard raid rules and spoils, with no peril edicts");
            }
        }

        internal static string FormatMultiplierSummary(int tier)
        {
            int t = ClampTier(tier);
            if (t <= 0)
            {
                return L10n.T("常规险度 · 无律令", "Standard · No Edicts");
            }

            int floor = QualityFloorBonus(t);
            string qText = floor > 0
                ? string.Format(L10n.T(" | 品质下限+{0}", " | Min Q+{0}"), floor)
                : string.Empty;
            return string.Format(
                L10n.T("小兵×{0:0.#} · Boss×{1:0.#} · 敌伤+{2}% · 掉率+{3}%{4}",
                    "Grunts×{0:0.#} · Boss×{1:0.#} · Dmg+{2}% · Loot+{3}%{4}"),
                GruntHealthMultiplier(t),
                BossHealthMultiplier(t),
                Mathf.RoundToInt((EnemyDamageMultiplier(t) - 1f) * 100f),
                Mathf.RoundToInt(LootBonusRate(t) * 100f),
                qText);
        }

        internal static string EdictShortName(int tier)
        {
            switch (tier)
            {
                case 1: return L10n.T("天象无常", "Shifting Omens");
                case 2: return L10n.T("厄运缠身", "Malefic Hex");
                case 3: return L10n.T("凶相警觉", "Ominous Alert");
                case 4: return L10n.T("天灾降世", "Sky Hazards");
                case 5: return L10n.T("精英涌潮", "Elite Tide");
                case 6: return L10n.T("失明增援", "Blind Escort");
                case 7: return L10n.T("煞影追猎", "Stalker Hunt");
                case 8: return L10n.T("双祸连环", "Dire Chain");
                case 9: return L10n.T("夜长梦多", "Drawn Out");
                case 10: return L10n.T("血债难偿", "Blood Debt");
                case 11: return L10n.T("凶煞倾天", "Baleful Storm");
                case 12: return L10n.T("万劫炼狱", "Apex Inferno");
                default: return L10n.T("无险境", "No Peril");
            }
        }

        internal static string EdictDetail(int tier)
        {
            switch (tier)
            {
                case 1: return L10n.T("每 4-6 分钟轮转异常天象（暴雪/雷暴/血月/永夜/暴雨）", "Weather rotates every 4-6 min (blizzard / storm / blood moon / eclipse / deluge)");
                case 2: return L10n.T("每次天象轮转额外抽取 1 道轻度诅咒缠身压制", "Each weather shift inflicts 1 minor curse");
                case 3: return L10n.T("首领携带 1 条词缀，小兵嗅觉警觉范围扩大", "Bosses gain 1 affix; grunts stay heightened and alert");
                case 4: return L10n.T("每 30-45 秒在四周降下天灾轰击", "Hazards strike nearby every 30-45s");
                case 5: return L10n.T("约 30% 小兵附带 1 条随机词缀且更耐打", "30% of grunts carry a random combat affix");
                case 6: return L10n.T("视野受暗雾压窄；首领必带随从护驾出场", "Darkness narrows vision; bosses arrive with an escort");
                case 7: return L10n.T("入图约 150 秒后派出 3 人精英追猎小队锁敌追击", "A 3-unit stalker squad deploys at 150s to hunt you down");
                case 8: return L10n.T("升级为重度诅咒；天灾提速且 35% 概率连环双灾", "Curses deepen (Lv.2); hazards accelerate with 35% double-strike");
                case 9: return L10n.T("在图内每滞留 5 分钟，区域内的敌人伤害额外 +5%", "Every 5 min spent in raid grants +5% enemy damage");
                case 10: return L10n.T("禁用常规回血仅可击杀吸血；首领命中削减生命上限", "Only kills restore HP; Boss hits sear away max health");
                case 11: return L10n.T("首领固定携带 2 条不同词缀；变天压缩至 2.5-3.5 分钟", "Bosses carry 2 distinct affixes; weather shifts every 2.5-3.5 min");
                case 12: return L10n.T("60% 小兵带词缀 · 脚下周期爆裂地火 · 血色炼狱天幕", "60% affix grunts · Periodic hellfire rings · Crimson sky & embers");
                default: return L10n.T("保持常规出击险度、天象与收获规则，无额外险境律令。", "Standard raid intensity, weather, and loot rules. No peril edicts active.");
            }
        }

        internal static string EdictSealGlyph(int tier)
        {
            switch (tier)
            {
                case 1: return "象";
                case 2: return "厄";
                case 3: return "凶";
                case 4: return "灾";
                case 5: return "潮";
                case 6: return "盲";
                case 7: return "猎";
                case 8: return "殃";
                case 9: return "暮";
                case 10: return "债";
                case 11: return "煞";
                case 12: return "狱";
                default: return "安";
            }
        }

        internal static string TierBandSubtitle(int tier)
        {
            int t = ClampTier(tier);
            if (t <= 0) return L10n.T("安稳常行 · 依常规风浪出击", "Steady Pace · Standard Raid Rules");
            if (t <= 3) return L10n.T("初涉险境 · 天象与首领初现异动", "Mild Peril · Shifting Skies & Alert Foes");
            if (t <= 6) return L10n.T("深陷煞潮 · 天灾与精英并起围堵", "Deep Peril · Hazards & Elite Escorts");
            if (t <= 9) return L10n.T("绝域追亡 · 追猎小队与重咒紧逼", "Grave Peril · Stalkers, Dire Hex & Overtime");
            if (t <= 11) return L10n.T("血战死地 · 血债封疗与双词缀首领", "Lethal Peril · Blood Debt & Baleful Bosses");
            return L10n.T("极境炼狱 · 万劫叠加而重赏极巅", "Apex Inferno · All Edicts & Peak Bounty");
        }

        internal static string GetMapDisplayName(string mapId)
        {
            if (string.IsNullOrEmpty(mapId)) return string.Empty;
            switch (mapId)
            {
                case "Level_GroundZero_Main": return L10n.T("零号区", "Ground Zero");
                case "Level_HiddenWarehouse_Main": return L10n.T("仓库区", "Warehouse");
                case "Level_Farm_Main": return L10n.T("农场镇", "Farm Town");
                case "Level_JLab_Main": return "J-Lab";
                case "Level_SnowMilitaryBase_Main": return L10n.T("37 号实验区", "Test Area 37");
                case "Level_SnowMilitaryBase_ColdStorage_Main": return L10n.T("雪地冷库", "Cold Storage");
                case "Level_StormZone_Main": return L10n.T("风暴区", "Storm Zone");
                case SkyIslandSceneReferenceBridge.SceneId: return L10n.T("天空岛", "Sky Islands");
                case TidegateRaidScene.SceneId: return L10n.T("潮闸镇", "Tidegate");
                case MyriadRaidScene.SceneId: return MyriadRaidScene.DisplayName;
                case MoonwatchRaidScene.SceneId: return L10n.T("望月川", "Moonwatch Vale");
                case LastShiftRaidScene.SceneId: return L10n.T("末班编组站", "Last Shift Yard");
                default: return mapId;
            }
        }

        internal static string FormatCumulativeEdicts(int tier)
        {
            int t = ClampTier(tier);
            if (t <= 0) return EdictHeadline(0);
            StringBuilder sb = new StringBuilder(256);
            for (int i = 1; i <= t; i++)
            {
                if (i > 1) sb.Append('\n');
                sb.Append(Roman(i)).Append("  ").Append(EdictHeadline(i));
            }
            return sb.ToString();
        }
    }
}
