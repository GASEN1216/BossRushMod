// ============================================================================
// NPCContextDialogueHook.cs - 问候时的轻量情境反应（低血量 / 标志装备 / 天气 / 深夜）
// ============================================================================
// 只读主玩家与天气时钟状态，带按 (npcId, contextKey) 的 120 秒冷却；
// 挂载在 NPCDialogueSystem.GetDialogue 的 Greeting 分支，事件播报之后、常规池之前。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Weathers;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class NPCContextDialogueHook
    {
        private const float CooldownSeconds = 120f;
        private const float LowHpThreshold = 0.45f;
        private const float LowHpChance = 0.75f;
        private const float GearChance = 0.45f;
        private const float BadWeatherChance = 0.40f;
        private const float NightChance = 0.35f;

        private static readonly Dictionary<string, float> lastShownAt = new Dictionary<string, float>(StringComparer.Ordinal);

        public static void ResetStaticCaches()
        {
            lastShownAt.Clear();
        }

        internal static string TryLine(string npcId)
        {
            if (string.IsNullOrEmpty(npcId))
            {
                return null;
            }

            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (player != null && player.Health != null && !player.Health.IsDead)
                {
                    float maxHp = player.Health.MaxHealth;
                    if (maxHp > 0f && player.Health.CurrentHealth / maxHp <= LowHpThreshold)
                    {
                        string lowHp = TryEmit(npcId, "low_hp", LowHpChance, GetLowHpLine(npcId));
                        if (!string.IsNullOrEmpty(lowHp)) return lowHp;
                    }

                    string gearKey = DetectIconicGearKey(player);
                    if (!string.IsNullOrEmpty(gearKey))
                    {
                        string gearLine = TryEmit(npcId, gearKey, GearChance, GetGearLine(npcId, gearKey));
                        if (!string.IsNullOrEmpty(gearLine)) return gearLine;
                    }
                }

                if (IsBadWeather())
                {
                    string weatherLine = TryEmit(npcId, "bad_weather", BadWeatherChance, GetBadWeatherLine(npcId));
                    if (!string.IsNullOrEmpty(weatherLine)) return weatherLine;
                }

                if (IsNightNow())
                {
                    string nightLine = TryEmit(npcId, "night", NightChance, GetNightLine(npcId));
                    if (!string.IsNullOrEmpty(nightLine)) return nightLine;
                }
            }
            catch
            {
                return null;
            }

            return null;
        }

        private static string TryEmit(string npcId, string contextKey, float chance, string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return null;
            }

            string cacheKey = npcId + ":" + contextKey;
            float now = Time.unscaledTime;
            float last;
            if (lastShownAt.TryGetValue(cacheKey, out last) && now >= last && now - last < CooldownSeconds)
            {
                return null;
            }

            if (UnityEngine.Random.value > chance)
            {
                return null;
            }

            lastShownAt[cacheKey] = now;
            return line;
        }

        private static string DetectIconicGearKey(CharacterMainControl player)
        {
            int heldTypeId = 0;
            DuckovItemAgent holdAgent = player.CurrentHoldItemAgent;
            if (holdAgent != null && holdAgent.Item != null)
            {
                heldTypeId = holdAgent.Item.TypeID;
            }

            if (heldTypeId == BossRushItemIds.Zheyue)
            {
                return "gear_zheyue";
            }
            if (heldTypeId == PhantomWitchScytheIds.WeaponTypeId)
            {
                return "gear_scythe";
            }
            if (heldTypeId == DragonKingBossGunConfig.WeaponTypeId)
            {
                return "gear_dragon_gun";
            }

            Item helmet = player.GetHelmatItem();
            if (helmet != null && helmet.TypeID == DragonKingConfig.DRAGON_KING_HELM_TYPE_ID)
            {
                return "gear_dragon_armor";
            }
            Item armor = player.GetArmorItem();
            if (armor != null && armor.TypeID == DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID)
            {
                return "gear_dragon_armor";
            }

            return null;
        }

        private static bool IsBadWeather()
        {
            TimeOfDayController controller = TimeOfDayController.Instance;
            if (controller == null)
            {
                return false;
            }

            Weather weather = controller.CurrentWeather;
            return weather == Weather.Rainy
                || weather == Weather.Stormy_I
                || weather == Weather.Stormy_II
                || weather == Weather.Snow;
        }

        private static bool IsNightNow()
        {
            return SkyIslandNight.IsNight(SkyIslandLighting.ClockHours());
        }

        private static string GetLowHpLine(string npcId)
        {
            switch (npcId)
            {
                case NurseAffinityConfig.NPC_ID:
                    return L10n.T(
                        "先别说话，站住——你这身血是打算流到我的地砖上才肯治？",
                        "Don't talk, hold still—are you waiting to bleed all over my floor before you let me patch you up?");
                case GoblinAffinityConfig.NPC_ID:
                    return L10n.T(
                        "哎呀！你怎么喘成这样！先靠着砧子歇会儿，别硬撑啦！",
                        "Whoa! Why are you breathing like that? Lean by the anvil and rest—don't push it!");
                case "tidegate_zhabo":
                    return L10n.T(
                        "脸色白得跟浸了水的帆布一样，先坐闸房门槛上缓口气。",
                        "You're pale as soaked canvas. Sit on the sluice house step and catch your breath.");
                case "sky_qinghe":
                    return L10n.T(
                        "天哪，你的袖子都渗红了！快先停下来，我那儿有干净布条。",
                        "Oh no, your sleeve's soaking through! Stop for a second—I've got clean cloth over by the bench.");
                case "sky_weibai":
                    return L10n.T(
                        "你走路都在晃，先别管风铃了，找地方坐稳吧。",
                        "You're swaying on your feet. Forget the chimes—sit down somewhere steady first.");
                case "sky_fuzhou":
                    return L10n.T(
                        "伤成这样还赶路？船还没开呢，你先喘匀了再说。",
                        "Walking around hurt like that? The boat isn't leaving yet—catch your breath first.");
                case "sky_miantai":
                    return L10n.T(
                        "别动，让我看一眼。这伤口再拖下去，明天连药臼都举不动了。",
                        "Hold still, let me look. Leave that wound much longer and you won't even lift a pestle tomorrow.");
                case "sky_zheling":
                    return L10n.T(
                        "血味重了。站我身后歇一会儿，外头的事晚点再看。",
                        "Strong smell of blood. Rest behind me a moment—whatever's out there can wait.");
                case "sky_bellkeeper":
                    return L10n.T(
                        "（他一眼瞥见你肩上的血，急急举起铜牌：「先歇着。」）",
                        "(He catches sight of the blood on your shoulder and hurries to raise the brass plate: \"Rest first.\")");
                default:
                    return null;
            }
        }

        private static string GetGearLine(string npcId, string gearKey)
        {
            if (gearKey == "gear_zheyue")
            {
                switch (npcId)
                {
                    case GoblinAffinityConfig.NPC_ID:
                        return L10n.T(
                            "嘿嘿，折月还顺手吧？那截龙脊敲了叮当整整一下午，可不能弄钝了。",
                            "Hehe, Moonfold still handle right? That spine took Dingdang a whole afternoon to hammer—don't dull the edge.");
                    case "sky_bellkeeper":
                        return L10n.T(
                            "（他盯着剑身停了很久，在铜牌上慢吞吞写：「那风声，我听过。」）",
                            "(He watches the blade for a long time, then slowly writes on the brass plate: \"I know that wind.\")");
                    case "sky_zheling":
                        return L10n.T(
                            "好轻的一把剑……走风的时候别离人太近，收不住。",
                            "Light blade... Keep a wide arc when you cut with the wind. Hard to pull back.");
                    default:
                        return null;
                }
            }

            if (gearKey == "gear_scythe")
            {
                switch (npcId)
                {
                    case GoblinAffinityConfig.NPC_ID:
                        return L10n.T(
                            "嘶……你这把大镰冷嗖嗖的，别凑着炉子放，火都要打哆嗦了。",
                            "Brr... that scythe's freezing. Keep it off the forge—you'll make the coals shiver.");
                    case NurseAffinityConfig.NPC_ID:
                        return L10n.T(
                            "那柄镰刀离药柜远一点，上次你从边上走过，纱布都结了一层霜。",
                            "Keep that scythe away from the cabinet. Last time you walked past, the gauze frosted over.");
                    case "tidegate_zhabo":
                        return L10n.T(
                            "这么长一把家伙，过窄桥时小心别钩着缆绳。",
                            "Awful long piece of iron. Mind it doesn't snag the mooring lines on the narrow bridge.");
                    default:
                        return null;
                }
            }

            if (gearKey == "gear_dragon_gun")
            {
                switch (npcId)
                {
                    case GoblinAffinityConfig.NPC_ID:
                        return L10n.T(
                            "哇！龙铳的枪口还在冒热气呢，你最近换什么口径了？",
                            "Whoa! That dragon cannon's muzzle is still steaming. What caliber are you running lately?");
                    case NurseAffinityConfig.NPC_ID:
                        return L10n.T(
                            "你那把铳管烫得隔两步都能闻到焦味，收工记得凉透了再擦。",
                            "I can smell scorched metal two steps off that barrel. Let it cool all the way before you clean it.");
                    case "tidegate_zhabo":
                        return L10n.T(
                            "这铁家伙比渡口的信号炮还响，别在闸房门口试枪啊。",
                            "That iron's louder than the ferry signal gun. Don't test-fire it outside the sluice house.");
                    default:
                        return null;
                }
            }

            if (gearKey == "gear_dragon_armor")
            {
                switch (npcId)
                {
                    case GoblinAffinityConfig.NPC_ID:
                        return L10n.T(
                            "这身鳞甲敲起来当当响！哪天松了扣子，拿来叮当给你补。",
                            "That scale plate rings solid when you tap it! If a clasp comes loose, bring it to Dingdang.");
                    case NurseAffinityConfig.NPC_ID:
                        return L10n.T(
                            "穿这么重一套甲，肩颈迟早劳损。进屋了记得把护具解下来透气。",
                            "Hauling armor that heavy's going to wreck your shoulders. Take it off indoors and let your skin breathe.");
                    case "tidegate_zhabo":
                        return L10n.T(
                            "穿得跟火炉子似的，落水可沉得快，过桥看着脚下。",
                            "Dressed like a furnace. Drop in the water wearing that and you'll sink like a stone—watch your footing.");
                    default:
                        return null;
                }
            }

            return null;
        }

        private static string GetBadWeatherLine(string npcId)
        {
            switch (npcId)
            {
                case GoblinAffinityConfig.NPC_ID:
                    return L10n.T(
                        "外头噼里啪啦的，炉火烧得更欢了！你要不要烤烤手再走？",
                        "It's pouring out there—makes the forge roar even louder! Want to warm your hands before you go?");
                case NurseAffinityConfig.NPC_ID:
                    return L10n.T(
                        "这种天最容易潮气入骨，回来的时候把湿衣服脱在门外。",
                        "Weather like this gets right into the joints. Leave your wet coat by the door when you come in.");
                case "tidegate_zhabo":
                    return L10n.T(
                        "雨一密，水位涨得就快，闸口这会儿听着都发闷。",
                        "Thick rain pushes the waterline up fast. Even the sluice sounds heavy right now.");
                case "sky_qinghe":
                    return L10n.T(
                        "刚抢收了一筐青穗，还好没泡坏……你鞋子全湿透了吧？",
                        "Just got a basket of greens in before they soaked... Your boots must be drenched.");
                case "sky_weibai":
                    return L10n.T(
                        "风急雨斜，铜铃自己就撞成一片，调子全乱了。",
                        "Driving rain's got every chime ringing out of turn. Not a single clean note left.");
                case "sky_fuzhou":
                    return L10n.T(
                        "这天云压得低，靠岸得多看两眼桩子，缆绳容易打滑。",
                        "Clouds are hanging low today. Double-check the cleats when you dock—wet rope slips.");
                case "sky_miantai":
                    return L10n.T(
                        "药草得赶紧往里收了，潮气一重全得返青。",
                        "Gotta pull the herbs indoors before the damp ruins the whole tray.");
                case "sky_zheling":
                    return L10n.T(
                        "雨声盖住脚步了，巡路的时候把耳朵竖高些。",
                        "Rain hides footsteps. Keep your ears open on the paths today.");
                case "sky_bellkeeper":
                    return L10n.T(
                        "（他把铜牌往檐下缩了缩，擦掉一滴水，写了句：「淋湿了。」）",
                        "(He tucks the brass plate under the eaves, wipes off a drop, and writes: \"Getting wet.\")");
                default:
                    return null;
            }
        }

        private static string GetNightLine(string npcId)
        {
            switch (npcId)
            {
                case GoblinAffinityConfig.NPC_ID:
                    return L10n.T(
                        "这么晚还来敲叮当的门呀？炉子里还留着点炭火，没灭。",
                        "Knocking on Dingdang's door this late? Good thing there's still a few live coals in the forge.");
                case NurseAffinityConfig.NPC_ID:
                    return L10n.T(
                        "都几点了还在外头晃？灯快熬干了，没伤就早点歇着。",
                        "Do you know what hour it is? My lamp oil's nearly out—if you're not bleeding, go get some sleep.");
                case "tidegate_zhabo":
                    return L10n.T(
                        "夜潮黑，岸边石头滑。提着灯走，别省那点油。",
                        "Night tide runs black and the stones turn slick. Carry a lamp—don't pinch pennies on oil.");
                case "sky_qinghe":
                    return L10n.T(
                        "夜露凉下来了，田埂上全是虫鸣，走慢点别踩到苗。",
                        "Dew's settled cold and the ridge is loud with crickets. Walk slow so you don't step on the sprouts.");
                case "sky_weibai":
                    return L10n.T(
                        "夜风稳，敲一下铃能飘到半座岛外头去。",
                        "Night wind carries steady. One tap on a chime reaches halfway past the island.");
                case "sky_fuzhou":
                    return L10n.T(
                        "夜里雾重，渡口两盏灯我没灭，怕你回来找不着岸。",
                        "Fog gets thick after dark. Left both dock lanterns burning so you can find the pier.");
                case "sky_miantai":
                    return L10n.T(
                        "这么晚还不睡？我正好在分夜里才晒得干的根茎。",
                        "Still up this late? I'm just sorting roots that only dry cleanly in the cool air.");
                case "sky_zheling":
                    return L10n.T(
                        "星夜亮得清，石阶上谁走过都能看见影。",
                        "Clear starlight tonight. You can spot a shadow crossing the stone steps from far off.");
                case "sky_bellkeeper":
                    return L10n.T(
                        "（他在灯影里抬起铜牌：「夜深，小心。」）",
                        "(He lifts the brass plate in the lamplight: \"Late. Careful.\")");
                default:
                    return null;
            }
        }
    }
}
