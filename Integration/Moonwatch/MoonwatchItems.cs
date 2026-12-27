using System;
using System.Collections.Generic;
using Duckov.ItemUsage;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Stats;

namespace BossRush
{
    public static partial class EquipmentFactory
    {
        internal static void BindMoonwatchHand(Item item, bool blade)
        {
            var existing = GetHandheldPrefab(item);
            if (existing && existing.gameObject.name == "MoonwatchHand_" + item.TypeID) return;
            var go = new UnityEngine.GameObject("MoonwatchHand_" + item.TypeID);
            go.transform.SetParent(CollectibleShowcaseModels.TemplateRoot(), false);
            var agent = blade ? (DuckovItemAgent)go.AddComponent<ItemAgent_MeleeWeapon>() : go.AddComponent<DuckovItemAgent>();
            agent.handheldSocket = HandheldSocketTypes.normalHandheld;
            agent.handAnimationType = blade ? HandheldAnimationType.meleeWeapon : HandheldAnimationType.gun;
            SetAgentUtilityPrefab(item, HANDHELD_AGENT_KEY, agent);
        }

        // 只改穿戴代理，地上模型由物品自己的 ItemGraphic 提供。
        internal static void BindWearableAgent(Item item, ItemAgent model)
        {
            SetAgentUtilityPrefab(item, "EquipmentModel", model);
        }
    }

    internal static class MoonwatchItems
    {
        private const string LogPrefix = "[MoonwatchItems] ";
        // 官方 39 生存者背包的 InventoryCapacity 离线核得 +23，竹背篓多四格。
        private const int BasketCapacity = 23 + 4;
        // 合龙班三件（MoonwatchCrewRules）：比天空岛断风套各高一档，也比各自的克隆源强一截（不然打 Boss 掉的不如原件）：
        // 安全帽对官方二级轻型头盔 2.2 / 56；工装对三级作战防弹衣 3 / 104、+4 格，但轻 1.7 kg；工具包比竹背篓少几格、不拖慢脚步。
        private const int CrewHatArmor = 3, CrewJacketArmor = 3, CrewJacketPockets = 4, CrewBagCapacity = 20, CrewBagWeight = 12;
        private const float CrewHatDurability = 60f, CrewJacketDurability = 110f;
        private sealed class Definition
        {
            internal int TypeId;
            internal string LocKey;
            internal string NameCN;
            internal string NameEN;
            internal string DescCN;
            internal string DescEN;
            internal string IconName;
            internal int Value;
            internal int Quality;
            internal float Weight;
        }

        private static Definition[] _definitions;

        private static Definition[] Definitions
        {
            get
            {
                if (_definitions == null) _definitions = BuildDefinitions();
                return _definitions;
            }
        }

        private static Definition[] BuildDefinitions()
        {
            return new[]
            {
                Make(BossRushItemIds.MoonwatchDamAccessCard, "BossRush_DamAccessCard", "坝区门禁卡", "Dam Access Card",
                    "印着望月坝水电站徽记的塑料磁条卡，边角磨出了毛边。\n用途：东岸开关站送电后，可刷开中控楼一层保险柜室一次。",
                    "A plastic magstripe card bearing the Moonwatch Dam Hydropower emblem, corners frayed from years in uniform pockets.\nUsage: Once power is sent from the east switchyard, unlocks the Central Control Building 1F vault room once.",
                    "moonwatch_access_card", 2000, 4, 0.02f),
                Make(BossRushItemIds.MoonwatchDamArmoryKey, "BossRush_DamArmoryKey", "军械库钥匙", "Armory Key",
                    "拴着黄铜号牌的沉重双齿铁钥匙，齿槽里沾着枪油。\n用途：拧开西岸守备营军械库的大锁一次，开锁后锁芯卡死。",
                    "A heavy double-bitted iron key on a brass tag, teeth slick with gun oil.\nUsage: Unlocks the West Bank Guard Camp Armory once before the old cylinder seizes shut.",
                    "moonwatch_armory_key", 800, 3, 0.05f),
                Make(BossRushItemIds.MoonwatchSealedFilmCanister, "BossRush_SealedFilmCanister", "封存片盒", "Sealed Film Canister",
                    "封蜡完好的圆扁马口铁盒，盒盖钢印写着「七号摄制组·外景素材」。\n用途：封口完好，整盒带回基地能卖个好价钱；也可在背包里拆开封蜡，取出里头夹着的取景领片联。",
                    "A flat tin film reel can with unbroken sealing wax, stamped \"Film Unit No. 7 — Location Footage.\"\nUsage: Worth a tidy sum if brought back sealed — or choose Unseal in your pack to pull out the location claim slip inside.",
                    "moonwatch_film_canister", 4500, 4, 0.6f),
                Make(BossRushItemIds.MoonwatchLocationClaimSlip, "BossRush_LocationClaimSlip", "取景领片联", "Location Claim Slip",
                    "夹在片盒里的俯拍取景照，背面用铅笔写着器材柜所在的区与编号。\n用途：对照照片找到机位，凭联打开对应编号的取景器材柜一次，取走里头的《原片母带》。",
                    "A top-down location still tucked inside the canister, penciled on the back with a zone note and locker number.\nUsage: Match the photo on site to unlock the numbered camera locker once and claim the Master Negative Reel inside.",
                    "moonwatch_claim_slip", 0, 2, 0.01f),
                Make(BossRushItemIds.MoonwatchMasterNegativeReel, "BossRush_MasterNegativeReel", "原片母带", "Master Negative Reel",
                    "密封在防潮铝匣里的剪辑底片，齿孔齐整，引带写着《大坝撤离演习》。\n用途：保存完好的原版底片，平安带回基地能卖出一笔大价钱。",
                    "Spliced camera negative sealed in a moisture-proof aluminum case, leader marked Dam Evacuation Drill.\nUsage: Pristine edited negative — bring it back in one piece and buyers at base will pay handsomely.",
                    "moonwatch_master_negative", 13000, 5, 0.9f),
                Make(BossRushItemIds.MoonwatchUncutFinalReel, "BossRush_UncutFinalReel", "没剪的最后一卷", "Uncut Final Reel",
                    "从档案铁柜底翻出来的原片卷，胶布封口写着「第 7 场·尾卷·未剪」。\n用途：活着带回基地，交给站牌旁的钟姨——当年摇电梯的人还没看过这卷片尾。",
                    "An unedited reel pulled from the bottom of the archives cabinet, taped shut with \"Scene 7 — Tail Reel — Uncut.\"\nUsage: Carry it back alive to Auntie Bell by the base bus stop — the woman who cranked the lift that night still hasn't seen how the reel ends.",
                    "moonwatch_uncut_reel", 0, 5, 0.5f),
                Make(BossRushItemIds.MoonwatchFreightLiftCrank, "BossRush_FreightLiftCrank", "电梯摇把", "Freight Lift Crank",
                    "钟姨当年在井顶摇了十四趟的那把弯头钢摇把，木握柄被手汗磨得发亮。\n用途：带在身上用不坏。就算东岸开关站没送电，也能插进主厂房或坝顶塔站的井口手摇开动电梯——只是老齿轮咬起来声响很大。",
                    "The bent steel hand-crank Auntie Bell turned for fourteen trips the night power failed, its wooden grip worn glassy smooth.\nUsage: Built solid to last. Even when the switchyard is dark, slot it into the powerhouse or crest shaft to crank the lift by hand — just expect the old gears to make a racket.",
                    "moonwatch_lift_crank", 0, 5, 1.2f),
                Make(BossRushItemIds.MoonwatchBreakerBlade, "BossRush_BreakerBlade", "闸刀", "Breaker Blade",
                    "从老开关站拆下来的闸刀片，铜刃磨得发亮，绝缘柄上缠着胶布。\n【合闸】按住瞄准键（默认右键）蓄力 0.8 秒，砸下时朝前方 3 米、约 100° 的扇形范围放出电弧。每个命中的敌人受到 65 点电伤，并僵住 0.6 秒。Boss 和巢穴主电不住，伤害照吃。\n【跳闸】电弧会跳到 4 米内的另一个敌人；湿身的敌人跳得更远（8 米）、多跳一个，这一下伤害加四成。\n来源：望月坝卫队长 · 闸刀，打倒时低概率掉落。",
                    "A knife-switch blade pried off an old switchyard. The copper edge shines; the insulator grip is wrapped in tape.\n[Close the Circuit] Hold the aim key (right-click by default) for 0.8 s to slam it down, releasing an arc in a roughly 100° fan up to 3 m ahead. Each enemy hit takes 65 electric damage and staggers for 0.6 s. Bosses and lair lords take the damage but don't stagger.\n[Trip] The arc jumps to one more enemy within 4 m. Against soaked enemies it jumps farther (8 m), hits one more, and deals 40% more damage.\nSource: dropped on rare occasions by Captain Breaker at Moonwatch Dam.",
                    "moonwatch_breaker_blade", 18000, 6, 2.5f),
                Make(BossRushItemIds.MoonwatchPressureLance, "BossRush_PressureLance", "泄压水枪", "Pressure Lance",
                    "闸伯冲闸门淤泥用的老水枪，阀门拧开能把人冲个趔趄。\n【冲淤】按住喷出 8 米的高压水柱，伤害不高，能把人推开，打断近身冲锋。Boss 和巢穴主冲不动，也定不住。\n【湿身】被冲到的敌人湿身 4 秒：走得慢 15%，挨电属性伤害时多受四成，身上的火也被浇灭。\n【蓄水】自带水罐，连喷 6 秒见底；松手 3 秒后开始回水，不用弹药。\n来源：潮闸镇闸伯的委托「冲淤」；委托做完后，闸伯的店里也能买。",
                    "Old Zha's washdown lance for flushing silt off the gates. Crack the valve and it knocks people off their feet.\n[Flush] Hold to spray an 8 m high-pressure jet. Low damage, but it pushes enemies back and breaks up melee rushes. Bosses and lair lords can't be pushed or held in place.\n[Soaked] Enemies hit are soaked for 4 s: 15% slower, take 40% more electric damage, and any fire on them goes out.\n[Tank] Built-in water tank: 6 s of continuous spray. Starts refilling 3 s after you let go. No ammo needed.\nSource: Old Zha's request \"Flush the Silt\" in Tidegate; afterwards also sold in his shop.",
                    "moonwatch_pressure_lance", 16000, 6, 3f),
                Make(BossRushItemIds.MoonwatchArrivalBell, "BossRush_ArrivalBell", "到站铃", "Arrival Bell",
                    "钟姨开电梯时挂在轿厢门口的铜铃。到一层，响一声；人对上了，再响一声。\n【报数】装备在图腾槽，每 12 秒替你数一次周围 25 米内还活着的敌人，野兽也算；有几个就轻响几声，五个以上连响一串，一个都没有就不响。\n【只数不指】只告诉你有几个，不告诉你在哪。\n只有你听得见，基地里不响。来源：望月坝值班簿记满 6 条后，找站牌旁的钟姨领。",
                    "The brass bell that hung by the lift cage door. One ring per floor; one more when the headcount matched.\n[Headcount] Equip in a totem slot. Every 12 s it counts living enemies within 25 m, beasts included, and chimes once for each. Five or more and it rings in a run. If there are none, it stays silent.\n[Count, Not Point] It tells you how many, never where.\nOnly you can hear it. Silent in the base. Source: once six entries are written in the Moonwatch Dam duty log, collect it from Auntie Bell at the bus stop.",
                    "moonwatch_arrival_bell", 12000, 6, 0.2f),
                Make(BossRushItemIds.MoonwatchDutyArmband, "BossRush_DutyArmband", "值勤臂章", "Duty Armband",
                    "坝区守备队的黄臂章，背面写着别人的名字。\n【冒名】装备在图腾槽。在望月川里，站岗和围坐的守备隔着 12 米看见你，不会起身。\n【露馅】开枪、当着他们的面开箱、跑着靠近、走进 6 米，都会被认出来。卫队长和厂房警卫认得每张脸。\n只在望月川管用。来源：望月坝守备营的营房储物柜里，或巡坝员身上，偶尔能找到。",
                    "A yellow Dam Guard armband. Someone else's name is written on the back.\n[Borrowed Name] Equip in a totem slot. In Moonwatch Vale, Dam Guard sentries standing or sitting at their posts won't get up when they see you from more than 12 m away.\n[Blown Cover] Firing, opening a box in front of them, running up close, or stepping within 6 m gives you away. The Captain and the plant guards know every face.\nOnly works in Moonwatch Vale. Source: occasionally found in the barracks lockers at the Moonwatch Dam guard camp, or on dam patrollers.",
                    "moonwatch_duty_armband", 4800, 4, 0.1f),
                Make(BossRushItemIds.MoonwatchFloodLifeVest, "BossRush_FloodLifeVest", "防汛救生衣", "Flood Life Vest",
                    "橙色泡沫救生背心，领口挂着一只哨子，胸口的反光条沾了泥。\n【浮力】在急流、深水和涨潮的水里受到的伤害减半。\n护甲很薄，挡不住几颗子弹。来源：完成潮闸镇闸伯的委托「冲淤」后，可在他的店里购买。",
                    "An orange foam life vest, a whistle at the collar, mud on the reflective strip.\n[Buoyant] Halves damage taken in rapids, deep water and rising tides.\nThin armour; it won't stop many bullets. Source: sold at Old Zha's shop in Tidegate after completing his \"Flush the Silt\" errand.",
                    "moonwatch_flood_vest", 3000, 2, 1.2f),
                Make(BossRushItemIds.MoonwatchAshTreads, "BossRush_AshTreads", "踏灰", "Ash Treads",
                    "鞋底沾着一层凉下来的旧窑灰，踩上去软绵绵地不带一点回声。\n【踏灰无痕】装备在图腾槽。在望月川不会留下脚印；在其它区域行走与奔跑的脚步声范围缩小 20%。\n来源：西岸水泥厂 · 白头翁掉落。",
                    "The soles hold a thin layer of cooled kiln ash, softening every footstep till it drops silent.\n[Ash-Damped] Equip in a totem slot. Leaves no footprints in Moonwatch Vale; reduces walk and run noise range by 20% in other areas.\nSource: dropped by Old Greyhead at the Cement Plant.",
                    "moonwatch_ash_treads", 6000, 5, 0.65f),
                Make(BossRushItemIds.MoonwatchBearTrap, "BossRush_BearTrap", "捕兽夹", "Bear Trap",
                    "套索留在林场兽栏边上的重铁捕兽夹，弹簧磨得雪亮。\n【下夹】局内单次使用，在脚前平地支起一枚钢夹；踩中的敌人原地定身 2 秒，随后铁夹损毁。\n来源：西南林场兽栏 · 套索掉落。",
                    "A heavy steel jaw trap Lasso left by the forest pens, its trigger spring filed hair-light.\n[Set Jaw] Single use in a raid: sets a steel jaw on level ground in front of you. An enemy who steps on it is held in place for 2 s, then the trap breaks.\nSource: dropped by Lasso at the Forest Farm Pens.",
                    "moonwatch_bear_trap", 2000, 4, 1f),
                Make(BossRushItemIds.MoonwatchBambooBasket, "BossRush_BambooBasket", "竹背篓", "Bamboo Pack Basket",
                    "坐地虎收遍老街各铺子的那只竹背篓，篓底的竹皮已经被银元磨得发亮。\n【加荷】装备在背包槽，背包容量 +" + BasketCapacity + "，行走与奔跑速度各降低 5%。\n来源：南岸老街茶馆 · 坐地虎掉落。",
                    "The heavy bamboo pack basket Racketeer hauled through Old Street collecting dues, its base worn glassy smooth.\n[Bulk Load] Equip in a backpack slot. +" + BasketCapacity + " inventory capacity, -5% walk speed and run speed.\nSource: dropped by Racketeer at Old Street.",
                    "moonwatch_bamboo_basket", 7500, 5, 1.5f),
                Make(BossRushItemIds.MoonwatchGuideBullhorn, "BossRush_GuideBullhorn", "讲解喇叭", "Guide's Bullhorn",
                    "坝史馆沙盘厅里那只漆成金色的电喇叭，播惯了十年不变的「明月不落」讲解词。\n【鸣哨惊场】局内重复使用，吹响喇叭震慑周围 5 米内敌人，使其原地僵直定身 1 秒（冷却 60 秒）。\n来源：东南坝史馆 · 金喇叭掉落。",
                    "A gold-lacquered megaphone from the Dam Museum sand table, worn slick broadcasting the same decade-old folklore.\n[Bullhorn Blast] Reusable in a raid (60 s cooldown). Stuns and immobilizes enemies within 5 m for 1 s.\nSource: dropped by Golden Horn at the Dam Museum.",
                    "moonwatch_guide_bullhorn", 4800, 4, 0.9f),
                Make(BossRushItemIds.MoonwatchLunarGoggles, "BossRush_LunarGoggles", "测月员目镜", "Lunar Surveyor's Goggles",
                    "测月站值夜观测员戴了十九年零十一个月的防风目镜，镜框边缘用白漆写着「十九年十一月」。\n【夜视定标】装备在面罩槽，夜间视野距离增加 20%。\n来源：东岸测月站 · 望舒掉落。",
                    "Windproof night-shift goggles worn at the survey dome, etched in faded white paint along the temple: \"19y 11m\".\n[Night Calibration] Equip in a face mask slot. Increases view distance by 20% at night.\nSource: dropped by Wangshu at the Lunar Survey Station.",
                    "moonwatch_lunar_goggles", 7200, 5, 0.3f),
                // 合龙班三件：外形就是克隆源那件官方装备（模型与地上图形都留着），名字、数值与耐久是我们的。
                Make(BossRushItemIds.MoonwatchCrewHardHat, "BossRush_CrewHardHat", "合龙安全帽", "Closure Crew Hard Hat",
                    "橙漆掉了大半的旧安全帽，帽檐里侧用红漆写着「合龙」。\n装备在头盔槽，头部护甲 3。\n来源：望月川拌合站 · 合龙班 · 夯掉落。",
                    "An old hard hat with most of its orange paint gone. Inside the brim, in red: Closure.\nEquip in a helmet slot. Head armor 3.\nSource: dropped by Closure Crew · Rammer at the Batching Plant, Moonwatch Vale.",
                    "moonwatch_crew_hard_hat", 4200, 4, 0.8f),
                Make(BossRushItemIds.MoonwatchCrewJacket, "BossRush_CrewJacket", "合龙工装", "Closure Crew Coveralls",
                    "橙色连体工装，两肩磨出了亮斑，胸兜里还揣着半截粉笔。\n装备在护甲槽，身体护甲 3，背包容量 +" + CrewJacketPockets + "。\n来源：望月川职工村 · 合龙班 · 合掉落。",
                    "Orange coveralls worn shiny at both shoulders. Half a stick of chalk is still in the breast pocket.\nEquip in an armor slot. Body armor 3, +" + CrewJacketPockets + " inventory capacity.\nSource: dropped by Closure Crew · Closer at the Workers' Village, Moonwatch Vale.",
                    "moonwatch_crew_jacket", 5600, 4, 3.5f),
                Make(BossRushItemIds.MoonwatchCrewToolBag, "BossRush_CrewToolBag", "合龙工具包", "Closure Crew Tool Bag",
                    "帆布工具包，包底被扳手和撬棍磨出了白印。\n装备在背包槽，背包容量 +" + CrewBagCapacity + "，负重上限 +" + CrewBagWeight + " kg。\n来源：望月川筒仓与管道区 · 合龙班 · 顶掉落。",
                    "A canvas tool bag, its bottom rubbed pale by wrenches and pry bars.\nEquip in a backpack slot. +" + CrewBagCapacity + " inventory capacity, +" + CrewBagWeight + " kg carry weight.\nSource: dropped by Closure Crew · Brace at the Silo & Pipe Yard, Moonwatch Vale.",
                    "moonwatch_crew_tool_bag", 4800, 4, 1.2f),
            };
        }

        private static Definition Make(int typeId, string locKey, string nameCN, string nameEN, string descCN, string descEN,
            string iconName, int value, int quality, float weight)
        {
            return new Definition
            {
                TypeId = typeId, LocKey = locKey, NameCN = nameCN, NameEN = nameEN, DescCN = descCN, DescEN = descEN,
                IconName = iconName, Value = value, Quality = quality, Weight = weight
            };
        }

        private static Definition GetDefinition(int typeId)
        {
            Definition[] all = Definitions;
            for (int i = 0; i < all.Length; i++)
                if (all[i].TypeId == typeId) return all[i];
            return null;
        }

        /// <summary>本模块物品的图标名（声明在定义表里），由 ModItemIcons 统一取用。</summary>
        internal static string IconNameOf(int typeId)
        {
            Definition def = GetDefinition(typeId);
            return def != null ? def.IconName : null;
        }

        private static bool _configuratorsRegistered;

        /// <summary>幂等注册全部物品配置器（Integration/Items/ItemContentRegistry.cs 调用）。</summary>
        public static void RegisterConfigurators()
        {
            if (_configuratorsRegistered) return;
            _configuratorsRegistered = true;
            Definition[] all = Definitions;
            for (int i = 0; i < all.Length; i++)
            {
                int typeId = all[i].TypeId;
                ItemFactory.RegisterConfigurator(typeId, delegate(Item item) { ConfigureItem(typeId, item); });
            }
            ModBehaviour.DevLog(LogPrefix + "物品配置器已注册 " + all.Length + " 件");
        }

        private static void ConfigureItem(int typeId, Item item)
        {
            if (item == null) return;
            Definition def = GetDefinition(typeId);
            if (def == null) return;
            try
            {
                ModeFItemConfigHelper.ClearInheritedUsage(item);
                if (CollectibleShowcaseModels.ExtraModel(typeId) != null)
                    CollectibleShowcaseModels.ClearInheritedGraphic(item);
                item.DisplayNameRaw = def.LocKey;
                item.name = def.NameEN;
                // 不可堆叠；不设就会隐式继承克隆兜底源的堆叠上限。
                item.MaxStackCount = 1;
                item.StackCount = 1;
                item.Value = def.Value;
                item.Quality = def.Quality;
                ModeFItemConfigHelper.SetHiddenMember(item, "weight", def.Weight);
                EquipmentHelper.AddTagToItem(item, "Special");
                if (ConfigureGear(typeId, item)) return;
                item.MaxDurability = 0f;
                if (def.Value == 0) EquipmentHelper.AddTagToItem(item, "NotSellable");
                if (typeId == BossRushItemIds.MoonwatchBearTrap || typeId == BossRushItemIds.MoonwatchGuideBullhorn)
                {
                    item.MaxDurability = 1;
                    item.Durability = 1;
                    AttachUsage(item, typeId == BossRushItemIds.MoonwatchBearTrap ? 1f : .4f, Component<MoonwatchToolUsage>(item));
                }
                if (typeId == BossRushItemIds.MoonwatchSealedFilmCanister || typeId == BossRushItemIds.MoonwatchLocationClaimSlip)
                {
                    // CA_UseItem 在行为返回后检查耐久。只有实际交付成功才耗尽片盒。
                    item.MaxDurability = 999f;
                    item.Durability = 999f;
                    AttachUsage(item, .4f, Component<MoonwatchFilmUsage>(item));
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "配置物品失败 " + typeId + ": " + e.Message);
            }
        }

        private static int Source(int typeId)
        {
            switch (typeId)
            {
                case BossRushItemIds.MoonwatchBreakerBlade: return 1074;
                case BossRushItemIds.MoonwatchArrivalBell:
                case BossRushItemIds.MoonwatchDutyArmband:
                case BossRushItemIds.MoonwatchAshTreads: return 319;
                case BossRushItemIds.MoonwatchFloodLifeVest: return 33;
                case BossRushItemIds.MoonwatchBambooBasket: return 36;
                case BossRushItemIds.MoonwatchLunarGoggles: return 741;
                default: return 0;
            }
        }

        /// <summary>合龙班三件的克隆源：官方原件，外形照用。</summary>
        private static int CrewSource(int typeId)
        {
            switch (typeId)
            {
                case BossRushItemIds.MoonwatchCrewHardHat: return CrewHatSource;
                case BossRushItemIds.MoonwatchCrewJacket: return CrewJacketSource;
                case BossRushItemIds.MoonwatchCrewToolBag: return CrewBagSource;
                default: return 0;
            }
        }

        /// <summary>官方原件：1144 二级轻型头盔（橙色壳）、1077 石棉工作服（橙色连体工装）、37 小学背包（米色帆布包）；2026-12-18 隔离进程里核过图标与外形。</summary>
        private const int CrewHatSource = 1144, CrewJacketSource = 1077, CrewBagSource = 37;

        private static void ConfigureCrewGear(int typeId, Item item)
        {
            if (typeId == BossRushItemIds.MoonwatchCrewToolBag)
            {
                item.MaxDurability = 0;
                EquipmentHelper.AddTagToItem(item, "Backpack");
                EquipmentHelper.EnsureModifierOnItem(item, "InventoryCapacity", ModifierType.Add, CrewBagCapacity, true);
                EquipmentHelper.EnsureModifierOnItem(item, "MaxWeight", ModifierType.Add, CrewBagWeight, true);
                return;
            }
            bool hat = typeId == BossRushItemIds.MoonwatchCrewHardHat;
            float durability = hat ? CrewHatDurability : CrewJacketDurability;
            // 只有新做的模板赋满耐久；维修损耗与现存耐久在重配时保留。
            if (!Mathf.Approximately(item.MaxDurability, durability))
            {
                item.MaxDurability = durability;
                item.Durability = durability;
            }
            EquipmentHelper.AddTagToItem(item, hat ? "Helmat" : "Armor");
            EquipmentHelper.EnsureModifierOnItem(item, hat ? "HeadArmor" : "BodyArmor", ModifierType.Add, hat ? CrewHatArmor : CrewJacketArmor, true);
            if (!hat) EquipmentHelper.EnsureModifierOnItem(item, "InventoryCapacity", ModifierType.Add, CrewJacketPockets, true);
            EquipmentHelper.AddRepairableTag(item);
        }

        private static bool ConfigureGear(int typeId, Item item)
        {
            if (CrewSource(typeId) != 0)
            {
                ConfigureCrewGear(typeId, item);
                return true;
            }
            int source = Source(typeId);
            if (source == 1074 || typeId == BossRushItemIds.MoonwatchPressureLance)
            {
                bool blade = source == 1074;
                item.MaxDurability = 0;
                EquipmentHelper.AddTagToItem(item, "Weapon");
                EquipmentHelper.AddTagToItem(item, blade ? "MeleeWeapon" : "Gun");
                if (blade && item.Stats != null)
                {
                    var stat = item.Stats.GetStat("Damage");
                    if (stat != null) stat.BaseValue = 24;
                }
                EquipmentFactory.BindMoonwatchHand(item, blade);
                return true;
            }
            if (source == 0) return false;
            if (source == 319)
            {
                EquipmentHelper.AddTagToItem(item, "Totem");
                EquipmentHelper.AddTagToItem(item, "DontDropOnDeadInSlot");
                item.MaxDurability = 0;
                return true;
            }
            // 官方穿戴槽只取 EquipmentModel。地上掉落另取本件的 ItemGraphic。
            if (!(item.AgentUtilities.GetPrefab(CharacterEquipmentController.equipmentModelHash) is MoonwatchWearable))
            {
                var go = new GameObject("MoonwatchWearable_" + typeId);
                go.transform.SetParent(CollectibleShowcaseModels.TemplateRoot(), false);
                EquipmentFactory.BindWearableAgent(item, go.AddComponent<MoonwatchWearable>());
            }
            if (source == 33)
            {
                EquipmentHelper.AddTagToItem(item, "Armor");
                EquipmentHelper.AddRepairableTag(item);
                EquipmentHelper.EnsureModifierOnItem(item, "BodyArmor", ModifierType.Add, 2, true);
                CollectibleShowcaseModels.ClearInheritedGraphic(item);
            }
            else
            {
                item.MaxDurability = 0;
                if (source == 36)
                {
                    EquipmentHelper.AddTagToItem(item, "Backpack");
                    EquipmentHelper.EnsureModifierOnItem(item, "InventoryCapacity", ModifierType.Add, BasketCapacity, true);
                    EquipmentHelper.EnsureModifierOnItem(item, "WalkSpeed", ModifierType.PercentageMultiply, -.05f, true);
                    EquipmentHelper.EnsureModifierOnItem(item, "RunSpeed", ModifierType.PercentageMultiply, -.05f, true);
                }
                else EquipmentHelper.AddTagToItem(item, "FaceMask");
            }
            return true;
        }

        private static T Component<T>(Item item) where T : Component
        {
            T existing = item.GetComponent<T>();
            return existing != null ? existing : item.gameObject.AddComponent<T>();
        }

        /// <summary>挂使用行为：克隆源带过来的行为先清掉，再挂本物品自己的；私有成员绑定复用 ModeFItemConfigHelper。</summary>
        private static void AttachUsage(Item item, float useTime, UsageBehavior behavior)
        {
            UsageUtilities usage = item.GetComponent<UsageUtilities>();
            if (usage == null) usage = item.gameObject.AddComponent<UsageUtilities>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            else usage.behaviors.Clear();
            if (behavior != null) usage.behaviors.Add(behavior);
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, useTime);
        }

        public static bool EnsureRuntimeRegistration(int typeId)
        {
            Definition def = GetDefinition(typeId);
            if (def == null) return false;
            Action<Item> configure = item => ConfigureItem(typeId, item);
            int crew = CrewSource(typeId);
            if (crew != 0)
                // 合龙班三件留着官方原件的模型与地上图形，只清掉原件的数值修正，换成我们的。
                return RuntimeItemFallback.Ensure(typeId, def.LocKey, LogPrefix, () => ItemAssetsCollection.GetPrefab(crew), clone =>
                {
                    if (clone.Modifiers != null) clone.Modifiers.Clear();
                    clone.Variables.Clear();
                    configure(clone);
                }, configure);
            int source = Source(typeId);
            if (source == 0)
                return RuntimeItemFallback.Ensure(typeId, def.LocKey, LogPrefix,
                    RuntimeItemFallback.FindSmallItemSource, configure, configure);
            return RuntimeItemFallback.Ensure(typeId, def.LocKey, LogPrefix,
                () => ItemAssetsCollection.GetPrefab(source), clone =>
                {
                    if (source != 1074)
                    {
                        if (clone.Modifiers != null) clone.Modifiers.Clear();
                        clone.Variables.Clear();
                    }
                    CollectibleShowcaseModels.ClearInheritedGraphic(clone);
                    if (source == 33)
                    {
                        // 只有新建模板赋初始耐久。维修损耗与现存耐久在重配时保留。
                        clone.MaxDurability = 20;
                        clone.Durability = 20;
                    }
                    configure(clone);
                }, configure);
        }

        /// <summary>官方描述固定查询 DisplayNameRaw + "_Desc"，名称和描述一起随语言刷新（挂在 InjectLocalization_Extra_Integration）。</summary>
        public static void InjectLocalization()
        {
            try
            {
                var map = new Dictionary<string, string>();
                Definition[] all = Definitions;
                for (int i = 0; i < all.Length; i++)
                {
                    map[all[i].LocKey] = L10n.T(all[i].NameCN, all[i].NameEN);
                    map[all[i].LocKey + "_Desc"] = L10n.T(all[i].DescCN, all[i].DescEN);
                }
                LocalizationHelper.InjectLocalizations(map);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogPrefix + "本地化注入失败: " + e.Message);
            }
        }

        /// <summary>Integration 运行时模块销毁时调用：下次装载要重新登记配置器与兜底注册。</summary>
        internal static void ResetStaticCaches()
        {
            _configuratorsRegistered = false;
        }
    }
}
