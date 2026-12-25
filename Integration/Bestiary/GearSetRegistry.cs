// ============================================================================
// GearSetRegistry.cs - 两件套（头 + 甲）注册表：冰霜、雷霆、月岚、龙裔、龙皇与百兽志 18 套（纯规则，夹具整份编译）
// ============================================================================
// 计划 6.4「统一注册表」：套装检测改成数据驱动，全部按 TypeID 认，编号取各套自己的 Config 常量。不按名字认：显示名会改、会随语言变
// （龙皇套原来按「龙王之冕 / 龙王鳞铠」认，2026-12-09 改名后穿齐也不激活，英文界面一直不激活；2026-12-24 改）。
// 百兽志 18 套：本体头 + 本体甲、岚染头 + 岚染甲；本体和岚染混穿不成套（各是各的模型与效果档）。
// 百兽志套装的条件效果判据（不奔跑、站定、受击后、涉水、暴风天、下落、近战击退）也在这里，运行时在 BestiaryGearSetEffects（PC3）。
// ============================================================================

using System;

namespace BossRush
{
    internal static class GearSetRegistry
    {
        #region 纯判据

        internal const string Frost = "frost";
        internal const string Thunder = "thunder";
        internal const string Moonsquall = "moonsquall";
        internal const string Dragon = "dragon";
        internal const string DragonKing = "dragon_king";

        /// <summary>每套的 id、头、甲，三个数组同下标（百兽志另由 BestiarySetOf 按段算）。</summary>
        private static readonly string[] TypeIdSetIds = { Frost, Thunder, Moonsquall, Dragon, DragonKing };
        private static readonly int[] TypeIdSetHelmets =
        {
            FrostThunderSetConfig.FROST_HELMET_ID, FrostThunderSetConfig.THUNDER_HELMET_ID, BossRushItemIds.MoonsquallHelm,
            DragonDescendantConfig.DRAGON_HELM_TYPE_ID, DragonKingConfig.DRAGON_KING_HELM_TYPE_ID,
        };
        private static readonly int[] TypeIdSetArmors =
        {
            FrostThunderSetConfig.FROST_ARMOR_ID, FrostThunderSetConfig.THUNDER_ARMOR_ID, BossRushItemIds.MoonsquallArmor,
            DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID, DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID,
        };

        /// <summary>这一套是否穿齐：头和甲的 TypeID 都对上。不认识的套装 id 返回 false。</summary>
        internal static bool IsWorn(string setId, int helmetId, int armorId)
        {
            for (int i = 0; i < TypeIdSetIds.Length; i++)
                if (TypeIdSetIds[i] == setId) return helmetId == TypeIdSetHelmets[i] && armorId == TypeIdSetArmors[i];
            return false;
        }

        /// <summary>
        /// 百兽志套装：头甲同群系、同为本体或同为岚染才成套。返回套装下标（本体 0–8、岚染 9–17，即群系 + 岚染 × 9），不成套返回 -1。
        /// </summary>
        internal static int BestiarySetOf(int helmetId, int armorId)
        {
            if (BestiaryItemCatalog.GearSlotOf(helmetId) != BestiaryItemIds.GearHead) return -1;
            if (BestiaryItemCatalog.GearSlotOf(armorId) != BestiaryItemIds.GearArmor) return -1;
            int biome = BestiaryItemCatalog.BiomeOf(helmetId);
            bool storm = BestiaryItemCatalog.IsStormGear(helmetId);
            if (BestiaryItemCatalog.BiomeOf(armorId) != biome || BestiaryItemCatalog.IsStormGear(armorId) != storm) return -1;
            return biome + (storm ? BestiaryItemIds.BiomeCount : 0);
        }

        internal const int BestiarySetCount = 18;

        // 百兽志套装的常驻属性（名册 2.3 的两件套效果里能直接写成角色属性的那部分；数值本包定，交付说明列出）。
        // 每行：群系下标、属性键、加值。岚染版在本体那几行之外另加一档电系效果（电伤系数 -0.2）。
        // 条件类效果（不奔跑、站定 2 秒、受击后、涉水、暴风天、下落、近战击退）见下面「条件效果」一节，运行时在 BestiaryGearSetEffects（PC3）。
        internal static readonly int[] SetStatBiome = { 1, 5, 5, 6, 6, 7, 8 };
        internal static readonly string[] SetStatKey =
        {
            "MaxWeight",                  // 仓库区：负重上限提高
            "ElementFactor_Poison",       // J-Lab：毒抗
            "ElementFactor_Electricity",  // J-Lab：电抗
            "ColdProtection",             // 37 号：防寒
            "DashSpeed",                  // 37 号：冲刺更远
            "ElementFactor_Electricity",  // 风暴区：电抗
            "DashSpeed",                  // 天空岛：翻滚距离加长
        };
        internal static readonly float[] SetStatValue = { 10f, -0.3f, -0.3f, 1f, 0.15f, -0.3f, 0.15f };
        /// <summary>true 按百分比加（冲刺速度基础值不为 0），false 直接加值。</summary>
        internal static readonly bool[] SetStatPercent = { false, false, false, false, true, false, true };
        internal const string StormSetStatKey = "ElementFactor_Electricity";
        internal const float StormSetStatValue = -0.2f;

        // ---------------- 条件效果（PC3；岚染版同本体，另加的一档电是上面的电抗） ----------------
        // 只在主角穿齐时由 BestiaryGearSetEffects.Frame 判（每 0.1 秒一次，条件翻转才换修饰）；脱套、换角色物件、死亡、切图、卸载立即摘。
        // 被发现的距离：官方 AIMainBrain.DoSearch 把搜敌距离乘目标角色的 VisableDistanceFactor（CharacterMainControl.VisableDistanceFactor
        //   读主角 CharacterItem 的同名属性），套装只在主角这条属性上挂 PercentageMultiply，不改任何 AI 的全局参数。
        // 官方没有蹲：零号区的「蹲着」按「不奔跑」算（官方 Movement.Running 要按住奔跑键才为真）。
        // 涉水：官方 Movement.UpdateNormalMove 在齐腰水里（BodyInWater，不含没头与游泳）把目标速度乘 0.6，套装在走 / 跑速度上乘回 1 / 0.6。
        // 暴风天：官方 TimeOfDayController.CurrentWeather 为 Stormy_I（3）或 Stormy_II（4），且不在基地（Duckov/Weathers/Weather.cs 的枚举值）。

        internal const string StatVisible = "VisableDistanceFactor", StatWalk = "WalkSpeed", StatRun = "RunSpeed";
        internal const int GroundZeroBiome = 0, WarehouseBiome = 1, LastShiftBiome = 2, FarmBiome = 3, TidegateBiome = 4,
            StormZoneBiome = 7, SkyBiome = 8;
        internal const int OfficialStormyI = 3, OfficialStormyII = 4;
        /// <summary>零号区：不奔跑时被发现的距离 ×0.75。</summary>
        internal const float SneakVisible = -0.25f;
        /// <summary>农场镇：站定 2 秒后被发现的距离 ×0.5。</summary>
        internal const float StillSeconds = 2f, StillVisible = -0.5f;
        /// <summary>末班编组站：挨打后 2.5 秒走 / 跑速度 +25%。</summary>
        internal const float HurtBoostSeconds = 2.5f, HurtBoostSpeed = 0.25f;
        /// <summary>潮闸镇：齐腰水里的 ×0.6 乘回去。</summary>
        internal const float OfficialWadeFactor = 0.6f;
        /// <summary>风暴区：暴风天走 / 跑速度 +15%。</summary>
        internal const float StormWeatherSpeed = 0.15f;
        /// <summary>仓库区：近战把目标往外推 1.5 米（9 米 / 秒）。</summary>
        internal const float KnockMeters = 1.5f, KnockSpeed = 9f;
        internal const float ConditionPollSeconds = 0.1f;

        internal const int CondSneak = 1, CondStill = 2, CondHurtBoost = 4, CondWade = 8, CondStormWeather = 16;

        /// <summary>套装下标 → 群系下标；-1 进 -1 出。</summary>
        internal static int SetBiome(int set)
        {
            return set < 0 ? -1 : set % BestiaryItemIds.BiomeCount;
        }

        internal static bool Wading(bool bodyInWater, bool headInWater, bool swimming)
        {
            return bodyInWater && !headInWater && !swimming;
        }

        internal static bool StormWeather(int officialWeather, bool baseLevel)
        {
            return !baseLevel && (officialWeather == OfficialStormyI || officialWeather == OfficialStormyII);
        }

        /// <summary>涉水补偿：PercentageMultiply 的值，乘上去正好抵掉官方的 ×0.6。</summary>
        internal static float WadeCompensation()
        {
            return 1f / OfficialWadeFactor - 1f;
        }

        /// <summary>这一刻该开着的条件位（只看这一套自己的那一条；不是带条件的套返回 0）。</summary>
        internal static int Conditions(int set, bool running, float stillFor, float sinceHurt, bool wading, bool stormWeather)
        {
            switch (SetBiome(set))
            {
                case GroundZeroBiome: return running ? 0 : CondSneak;
                case FarmBiome: return stillFor >= StillSeconds ? CondStill : 0;
                case LastShiftBiome: return sinceHurt >= 0f && sinceHurt < HurtBoostSeconds ? CondHurtBoost : 0;
                case TidegateBiome: return wading ? CondWade : 0;
                case StormZoneBiome: return stormWeather ? CondStormWeather : 0;
                default: return 0;
            }
        }

        /// <summary>某个条件位挂在哪两条属性上、挂多少（PercentageMultiply）；第二条为 null 表示只有一条。</summary>
        internal static void ConditionStats(int cond, out string statA, out string statB, out float value)
        {
            switch (cond)
            {
                case CondSneak: statA = StatVisible; statB = null; value = SneakVisible; return;
                case CondStill: statA = StatVisible; statB = null; value = StillVisible; return;
                case CondHurtBoost: statA = StatWalk; statB = StatRun; value = HurtBoostSpeed; return;
                case CondWade: statA = StatWalk; statB = StatRun; value = WadeCompensation(); return;
                case CondStormWeather: statA = StatWalk; statB = StatRun; value = StormWeatherSpeed; return;
                default: statA = null; statB = null; value = 0f; return;
            }
        }

        /// <summary>要不要听受击前缀：仓库区（主角近战击退）与末班编组站（主角挨打）两套。</summary>
        internal static bool ListensToHits(int set)
        {
            int biome = SetBiome(set);
            return biome == WarehouseBiome || biome == LastShiftBiome;
        }

        /// <summary>仓库区：主角近战打中、不是 Boss 才推。</summary>
        internal static bool KnocksBack(int set, bool mainMeleeHit, bool boss)
        {
            return SetBiome(set) == WarehouseBiome && mainMeleeHit && BestiaryItemCatalog.TakesControl(boss);
        }

        /// <summary>天空岛：下落减速（照浮石粉的 BestiaryConsumableRules.ClampFall，每帧判）。</summary>
        internal static bool SlowsFall(int set)
        {
            return SetBiome(set) == SkyBiome;
        }

        #endregion
    }
}
