// ============================================================================
// BestiaryLocalization.cs - 鸭科夫百兽志本地化的唯一注入入口
// ============================================================================
// 接线点：Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs 的 InjectLocalization_Extra_Integration()
// （启动时与切语言时都会走这条链，语言在注入那一刻解析）。
// 注入三类键（计划 13.1「本地化键」）：
//   1) 家族 nameKey（BossRush_Bestiary_<家族 id>），官方血条与击杀记录按它显示名字；中英文写在数据表里，这里不另写一份。
//   2) 事件横幅与常驻 HUD 的键（下面 Keys 表，P0 列齐）：横幅一句、中文不超过 14 字左右，只写看到、听到的（计划 13.6）。
//   3) 物品名与说明（BossRush_Bestiary_<物品键>，键由 Integration/Bestiary/BestiaryItemIds.cs 定）由物品包注入时并进这里，不另建入口。
// 三类键前缀相同，彼此不撞：家族 id 是小写加群系前缀，物品键是大写开头，事件键以 Event_ / Hud_ / Notice_ / Pin_ 开头（BestiaryItemIdsGuard 核）。
// ============================================================================

using System;

namespace BossRush
{
    internal static class BestiaryLocalization
    {
        // ---- 事件横幅（水墨横幅，一句见闻，不讲规则） ----
        internal const string EventStormSurge = "BossRush_Bestiary_Event_StormSurge";
        internal const string EventRedMoonStart = "BossRush_Bestiary_Event_RedMoonStart";
        internal const string EventRedMoonEnd = "BossRush_Bestiary_Event_RedMoonEnd";
        internal const string EventHordeStart = "BossRush_Bestiary_Event_HordeStart";
        internal const string EventHordeEnd = "BossRush_Bestiary_Event_HordeEnd";
        internal const string EventScoutEscaped = "BossRush_Bestiary_Event_ScoutEscaped";
        internal const string EventHuntersArrive = "BossRush_Bestiary_Event_HuntersArrive";
        internal const string EventFishingNothing = "BossRush_Bestiary_Event_FishingNothing";
        // ---- 常驻 HUD（经官方 HUD 显隐与暂停双门，登记 PersistentHudVisibilityGuard） ----
        /// <summary>兽潮进度：{0} 已打倒，{1} 总数。</summary>
        internal const string HudHordeProgress = "BossRush_Bestiary_Hud_HordeProgress";
        // ---- 地图图钉的名字（P8：兽潮来向；家族图钉用家族 nameKey，不另建键） ----
        internal const string PinHorde = "BossRush_Bestiary_Pin_Horde";
        /// <summary>栖息地的窝（2026-12-19 改固定栖息地）。</summary>
        internal const string PinHabitat = "BossRush_Bestiary_Pin_Habitat";
        // ---- 岚潮（2026-12-22）：岚眼、岚化首领的图钉，岚晶簇的交互名 ----
        internal const string PinRouteEye = "BossRush_Bestiary_Pin_RouteEye", PinRouteNext = "BossRush_Bestiary_Pin_RouteNext";
        internal const string PinStormEye = "BossRush_Bestiary_Pin_StormEye";
        internal const string PinStormHead = "BossRush_Bestiary_Pin_StormHead";
        internal const string PinStormEnvoy = "BossRush_Bestiary_Pin_StormEnvoy", PinStormLord = "BossRush_Bestiary_Pin_StormLord";
        internal const string InteractStormCluster = "BossRush_Bestiary_Interact_StormCluster";
        // ---- P11 偷东西：小偷身上的图钉、失物落地处的图钉、被摸走时的提示 ----
        internal const string PinThief = "BossRush_Bestiary_Pin_Thief";
        internal const string PinLostItem = "BossRush_Bestiary_Pin_LostItem";
        internal const string NoticeStolen = "BossRush_Bestiary_Notice_Stolen";
        // ---- 生态（2026-12-09）：拾荒成员叼着材料时的图钉；夜行 / 雨雪天家族换班撤离时的见闻（每趟最多一句） ----
        internal const string PinCarrying = "BossRush_Bestiary_Pin_Carrying";
        internal const string NoticeShiftDawn = "BossRush_Bestiary_Notice_ShiftDawn";
        internal const string NoticeShiftDusk = "BossRush_Bestiary_Notice_ShiftDusk";
        internal const string NoticeShiftWeather = "BossRush_Bestiary_Notice_ShiftWeather";
        // ---- 提示（官方右侧提示条，P4 旗帜）：{0} 是旗帜的物品名 ----
        internal const string NoticeBannerEarned = "BossRush_Bestiary_Notice_BannerEarned";
        internal const string NoticeBannerStored = "BossRush_Bestiary_Notice_BannerStored";
        // ---- 冠菌蚓（P9）：交互名与捧到后的提示（{0} 是物品名） ----
        internal const string InteractCrownworm = "BossRush_Bestiary_Interact_Crownworm";
        internal const string NoticeCrownwormCaught = "BossRush_Bestiary_Notice_CrownwormCaught";

        /// <summary>键、中文、英文。改文案只改这里。</summary>
        private static readonly string[] Texts =
        {
            // 岚潮横幅的文字只在 StormSurgeRuntime 写一份（StormSurgeGuard 钉它的 Show 调用），这里引同一处。
            EventStormSurge, StormSurgeRuntime.BannerCN, StormSurgeRuntime.BannerEN,
            EventRedMoonStart, "月亮红得发暗。", "The moon has turned a dull red.",
            EventRedMoonEnd, "天边发白，月色退了。", "The sky pales and the red moon fades.",
            EventHordeStart, "远处扬起一片尘土。", "Dust is rising in the distance.",
            EventHordeEnd, "尘土落定了。", "The dust settles.",
            EventScoutEscaped, "那架无人机飞远了。", "The drone is gone.",
            EventHuntersArrive, "四周响起了脚步声。", "Footsteps, all around you.",
            EventFishingNothing, "水面翻了一下，又平静了。", "The water churns, then goes still.",
            HudHordeProgress, "兽潮 {0} / {1}", "Beast Tide {0} / {1}",
            PinHorde, "兽潮", "Beast Tide",
            PinHabitat, "兽窝", "Beast Den",
            PinRouteEye, "游动风眼", "Moving Eye",
            PinRouteNext, "风眼下一站", "Next Stop",
            PinStormEye, "岚眼", "Storm Eye",
            PinStormHead, "岚化首领", "Stormbound Boss",
            PinStormEnvoy, "岚使", "Storm Envoy",
            PinStormLord, "风柱", "Wind Column",
            InteractStormCluster, "敲碎晶簇", "Shatter the crystal cluster",
            PinThief, "小偷", "Thief",
            PinLostItem, "失物", "Lost Item",
            NoticeStolen, "包里少了一件东西。", "Something's missing from your pack.",
            PinCarrying, "叼着东西", "Carrying loot",
            NoticeShiftDawn, "天亮了，夜里那拨在往回撤。", "Dawn. The night prowlers are heading home.",
            NoticeShiftDusk, "天黑了，白天那拨在往回撤。", "Dusk. The day crowd is heading home.",
            NoticeShiftWeather, "天变了，跟着天气出来的那拨在往回撤。", "The weather's turned. The ones that came with it are heading home.",
            NoticeBannerEarned, "得了一面{0}。", "You earned the {0}.",
            NoticeBannerStored, "得了一面{0}，放在仓库里。", "You earned the {0}. It's in your storage.",
            InteractCrownworm, "捧起来", "Scoop up",
            NoticeCrownwormCaught, "捧起了一条{0}。", "You scooped up a {0}.",
        };

        internal static string StormNameKey(BestiaryFamily family)
        {
            return family.NameKey + BestiaryLedgerRules.StormSuffix;
        }

        internal static string StormName(BestiaryFamily family)
        {
            return family.Slot == BestiarySlot.Lair
                ? L10n.T("岚化 · " + family.NameCN, "Stormbound " + family.NameEN)
                : L10n.T("岚染 · " + family.NameCN, "Storm-touched " + family.NameEN);
        }

        internal static void Inject()
        {
            try
            {
                BestiaryCatalogData catalog = BestiaryData.Catalog;
                foreach (BestiaryFamily family in catalog.Families)
                {
                    LocalizationHelper.InjectLocalization(family.NameKey, L10n.T(family.NameCN, family.NameEN));
                    if (family.Slot != BestiarySlot.Event)
                        LocalizationHelper.InjectLocalization(StormNameKey(family), StormName(family));
                }
                // 小动物与冠菌蚓的名字（P9，图鉴「小动物」栏）：同样写在数据表里。
                foreach (BestiaryCritter critter in catalog.Critters)
                    LocalizationHelper.InjectLocalization(critter.NameKey, L10n.T(critter.NameCN, critter.NameEN));
                for (int i = 0; i + 2 < Texts.Length; i += 3)
                    LocalizationHelper.InjectLocalization(Texts[i], L10n.T(Texts[i + 1], Texts[i + 2]));
                // 物品 225 件的名字与说明（P3）：文本在 Integration/Bestiary/BestiaryItemCatalogText.cs，键 BossRush_Bestiary_<物品键> 与 _Desc。
                BestiaryItems.InjectLocalization();
                ArchaeologistRuntimeModule.InjectLocalization();
                // 官方已存在的血条只在首次绑定时读取名字；重新请求只更新偏移。
                var module = BestiaryRuntimeModule.Current;
                if (module != null && module.Raid != null)
                    foreach (var bar in UnityEngine.Object.FindObjectsOfType<Duckov.UI.HealthBar>())
                    {
                        CharacterMainControl actor = bar.target == null ? null : bar.target.TryGetCharacter();
                        if (actor != null && actor.GetComponent<BestiaryMember>() != null)
                            bar.SendMessage("RefreshCharacterIcon", UnityEngine.SendMessageOptions.DontRequireReceiver);
                    }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 本地化注入失败: " + e.Message);
            }
        }
    }
}
