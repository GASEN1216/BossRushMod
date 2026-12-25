// ============================================================================
// ZheyueConfig.cs - 折月（500522）与一截龙脊（500523）的编号、文案、面板与手感数值
// ============================================================================
// 设计稿：docs/design/final-melee/折月-设计稿-2026-12-22.md。节奏与伤害分配在 ZheyueRules.cs（纯规则，夹具逐条核）。
// 面板按「未重铸」写：重铸把伤害拉满是 1.5 倍，左键 87 → 130，一整套 4670 → 7000。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal static class ZheyueConfig
    {
        internal const int TypeId = BossRushItemIds.Zheyue;
        internal const int SpineTypeId = BossRushItemIds.DragonSpine;
        internal const string PrefabName = "Zheyue_Runtime";
        internal const string SpinePrefabName = "DragonSpine_Runtime";
        internal const string NameKey = "BossRush_Zheyue";
        internal const string SpineNameKey = "BossRush_DragonSpine";
        internal const string LogPrefix = "[Zheyue] ";

        // ========== 文案 ==========
        internal const string NameCN = "折月";
        internal const string NameEN = "Moonfold";
        internal const string DescriptionCN =
            "叮当拿岚君的一截龙脊打的剑。与「望月」龙目凝月相对，这一柄折风回刃，记得自己飞过的每一道线。\n"
            + "<color=#E9A48F>【画线】</color>左键朝准星突进，穿过敌人，身后留下一道折痕，最多九道。\n"
            + "<color=#F3D9A0>【九折】</color>三道以上按瞄准键（默认右键）收剑：踩着龙影，照先后沿折痕一道道飞回去，越飞越快。\n"
            + "<color=#E8EEF6>【劈碎】</color>画满九道，最后一剑是重劈，折痕随后全部碎开。\n"
            + "飞的时候照样会受伤。翻滚可以随时跳下来，没飞完的折痕当场散掉。";
        internal const string DescriptionEN =
            "Dingdang forged it from a length of the Stormlord's spine. Where Moonwatcher gathers the moon in a dragon's eye, Moonfold bends the wind along the blade and remembers every line it has flown.\n"
            + "<color=#E9A48F>[Draw]</color> Left-click lunges toward the crosshair, cuts through enemies and leaves a fold behind, up to nine.\n"
            + "<color=#F3D9A0>[Ninefold]</color> With three or more folds, press the aim key (right-click by default) to ride the dragon's shadow back along each one in order, faster and faster.\n"
            + "<color=#E8EEF6>[Shatter]</color> With all nine, the last pass is a heavy cleave, then every fold breaks apart.\n"
            + "You can still be hurt while riding. Roll to jump off at any time; unridden folds scatter at once.";

        internal const string SpineNameCN = "一截龙脊";
        internal const string SpineNameEN = "Length of Dragon Spine";
        internal const string SpineDescriptionCN =
            "从岚君背脊上断下来的一节，三根金刺里还留着云端未散的雷。握在手里，它总往起雾的方向微偏。\n拿给叮当看看——他的锤子或许认得这副风骨。";
        internal const string SpineDescriptionEN =
            "A single joint broken from the Stormlord's back. Thunder from the high clouds still hums in its three golden spines, and it keeps leaning toward the fog.\n"
            + "Show it to Dingdang—his hammer may know what this bone wants to become.";

        // ========== 物品属性 ==========
        internal const int Quality = 6;
        internal const int Value = 96000;
        internal const float MaxDurability = 120f;
        internal const int SpineValue = 26000;
        internal const float Weight = 2.4f, SpineWeight = 3f;

        // ========== 近战面板 ==========
        internal const float Damage = 87f;
        /// <summary>每秒几剑：0.37 秒一道，九道约 3.3 秒。</summary>
        internal const float AttackSpeed = 2.7f;
        internal const float AttackRange = 2.4f;
        internal const float CritRate = 0.08f;
        internal const float CritDamageFactor = 1.5f;
        internal const float ArmorPiercing = 6f;
        /// <summary>画线不耗体力：体力要留给飞的时候翻滚。</summary>
        internal const float StaminaCost = 0f;
        internal const float DealDamageTime = 0.1f;
        internal const float MoveSpeedMultiplier = 1.05f;

        // ========== 画线 ==========
        internal const float DashMin = 3f, DashMax = 8f;
        /// <summary>突进用时 = 底数 + 每米。3 米 0.13 秒，8 米 0.19 秒。</summary>
        internal const float DashBaseSeconds = 0.094f, DashSecondsPerMeter = 0.012f;
        /// <summary>沿线多宽以内算砍到（半宽，米）。</summary>
        internal const float DashReach = 1.15f;
        /// <summary>短于这个长度的突进不留折痕（贴着墙原地挥）。</summary>
        internal const float MinFoldLength = 1.2f;
        internal const float FoldSeconds = 10f;
        /// <summary>右键提前按多久还算数。</summary>
        internal const float RideBuffer = 0.3f;

        // ========== 飞 ==========
        internal const float RideReach = 1.25f, HeavyReach = 2.1f;
        /// <summary>两道之间最多隔几米；从站的地方到第一道放宽到一屏。</summary>
        internal const float LinkMax = 12f, FirstLinkMax = 20f;
        internal const float ShatterRadius = 5f;
        /// <summary>地上有折痕时，身边多看清几米（官方原本 1.5 米）。</summary>
        internal const float SenseMore = 9f;
        /// <summary>踩在龙背上离地多高。</summary>
        internal const float RideLift = 0.42f;

        // ========== 打击感 ==========
        /// <summary>重劈与碎裂停全场（官方子弹时间，未缩放秒数）；快刀只停挨打的那只。</summary>
        internal const float HitStopHeavy = 0.14f, HitStopShatter = 0.05f, HitStopVictim = 0.05f;
        internal const float ShakeDash = 0.035f, ShakeQuick = 0.055f, ShakeHeavy = 0.42f, ShakeShatter = 0.3f;
        internal const float DashKnock = 2.2f, HeavyKnock = 10f, ShatterKnock = 7f, KnockSeconds = 0.14f;
        /// <summary>一下最多给几只怪画接触的光：群怪时伤害照结，画面不堆。</summary>
        internal const int MaxHitFx = 6;

        // ========== 配色 ==========
        internal static readonly Color Ink = new Color(0.035f, 0.05f, 0.055f, 1f);
        internal static readonly Color Teal = new Color(0.07f, 0.2f, 0.22f, 1f);
        internal static readonly Color TealLight = new Color(0.24f, 0.5f, 0.52f, 1f);
        internal static readonly Color Cinnabar = new Color(0.93f, 0.17f, 0.07f, 1f);
        internal static readonly Color Gold = new Color(1f, 0.74f, 0.36f, 1f);
        internal static readonly Color Moon = new Color(0.86f, 0.92f, 1f, 1f);
        internal static readonly Color MoonWarm = new Color(1f, 0.95f, 0.85f, 1f);
    }
}
