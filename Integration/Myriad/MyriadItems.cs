using System;
using System.Collections.Generic;
using ItemStatsSystem;

namespace BossRush
{
    /// <summary>万间的随身物、装备和图纸。十八件收集品由 CollectibleItems 统一注册。</summary>
    internal static class MyriadItems
    {
        private const string LogPrefix = "[MyriadItems] ";
        // 武器、护甲、背包、面具和耳机沿用官方相应物品的槽与组件。五张图纸都在工作台录入。
        private const int Rifle = 1286, Mallet = 1074, Totem = 319, Mask = 741, Armor = 2,
            Helmet = 43, Headset = 679, Backpack = 39, Blueprint = NpcQuestCatalog.OfficialBlueprintTypeId;

        private sealed class Definition
        {
            internal readonly int TypeId, Source, Quality, Value;
            internal readonly float Weight;
            internal readonly string LocKey, IconName, NameCN, NameEN, DescCN, DescEN;

            internal Definition(int id, string key, string icon, int source, int quality, int value, float weight,
                string nameCN, string nameEN, string descCN, string descEN)
            {
                TypeId = id;
                Source = source;
                LocKey = "BossRush_Myriad_" + key;
                IconName = icon;
                Quality = quality;
                Value = value;
                Weight = weight;
                NameCN = nameCN;
                NameEN = nameEN;
                DescCN = descCN;
                DescEN = descEN;
            }
        }

        private static readonly Definition[] Definitions = BuildDefinitions();

        private static Definition[] BuildDefinitions()
        {
            return new[]
            {
                new Definition(BossRushItemIds.MyriadDrumToken, "DrumToken", "myriad_drum_token", 0, 4, 3200, 0.05f,
                    "鼓令", "Drum Token",
                    "木片两面各敲着槌印，拿久了手心发烫像在催你快敲。\n在地图上挑一排屋子，定好方向和格数，花一枚敲一次鼓。能带到下趟再用。\n头目、更夫、藏鼓令的箱子和客栈",
                    "Stamped with drumsticks on both sides, warming in your palm like it wants a beat.\nChoose a row or column, direction and distance on the map. Spend one token to play a beat, or save it for your next visit.\nBosses, watchmen, token chests and the inn"),
                new Definition(BossRushItemIds.MyriadDrawerKey, "DrawerKey", "myriad_drawer_key", 0, 3, 1850, 0.06f,
                    "百斗钥匙", "Drawer Key",
                    "钥匙柄磨白了，刻着个「里」字，背面细看全是牙印。\n能开百斗房的里间三次，不必先打倒百斗先生。\n守屋人",
                    "Worn pale at the bow with \"Inside\" carved deep and tiny teeth marks along the back.\nOpens the back room in the Hall of Drawers three times, even with the Cabinet Master still standing.\nHouse Guards"),
                new Definition(BossRushItemIds.MyriadLampOil, "LampOil", "myriad_lamp_oil", 0, 2, 800, 0.25f,
                    "灯油", "Lamp Oil",
                    "隔着瓶塞闻着香，点着以后火苗偏偏朝你歪。\n点亮檐灯，或在工作台生火做热饭、提神茶。\n檐上、厨房",
                    "Smells sweet through the cork. Light it and the flame leans straight toward you.\nLight an eaves lantern or fuel the fire for a Hot Meal or Pick-Me-Up Tea at the workbench.\nRooftops and Kitchen"),
                new Definition(BossRushItemIds.MyriadHotMeal, "HotMeal", "myriad_hot_meal", 0, 3, 1800, 0.35f,
                    "热饭", "Hot Meal",
                    "揭开小碟还冒热气，碗底沉着一粒没煮熟的米像颗牙。\n吃下补回生命和体力。\n厨房与水房合屋，或在工作台制作",
                    "Still steaming under the saucer. One hard grain at the bottom clicks like a tooth.\nEat to restore health and stamina.\nJoin the Kitchen and Water Room, or cook at the workbench"),
                new Definition(BossRushItemIds.MyriadRestoringTea, "RestoringTea", "myriad_restoring_tea", 0, 3, 1350, 0.22f,
                    "提神茶", "Pick-Me-Up Tea",
                    "浓得照不见底，喝完觉得墙里头好像安静了半分钟。\n喝下后，一段时间内消耗体力更慢。\n茶室，或在工作台制作",
                    "Brewed pitch dark. Take a sip and the walls seem to shut up for half a minute.\nDrink to slow stamina drain for a while.\nTea Room, or brew at the workbench"),
                new Definition(BossRushItemIds.MyriadRouteChalk, "RouteChalk", "myriad_route_chalk", 0, 2, 420, 0.04f,
                    "记路粉笔", "Trail Chalk",
                    "一头磨扁了，丢在地上转一圈总会自己滚回脚边。\n在地上和地图上留下记号，直到这趟结束。屋子走，记号跟着走。\n私塾、客栈",
                    "Worn flat at one end. Drop it and it rolls straight back to your heel.\nMark the floor and map for the rest of the trip. The mark moves with the room.\nSchoolroom and Inn"),
                new Definition(BossRushItemIds.MyriadKuangPlaque, "KuangPlaque", "myriad_kuang_plaque", 0, 5, 0, 0.18f,
                    "空白门牌", "Unmarked Doorplate",
                    "一块没字的木牌，背后用线绑着两枚钉子。凑近看，木纹自己正在往里凹，像是等不及要长出谁的名字。\n掌鼓人、老炉、小砚都认得这块牌子，各有各的用法。\n带回四条线索后再进万间",
                    "A blank wooden plate with two nails tied behind. Lean in close and the grain dimples inward, impatient for a name.\nThe Drumkeeper, Old Lu and Yan all know this plate. Each has a different use for it.\nReturn to The Myriad after bringing home all four clues"),
                new Definition(BossRushItemIds.MyriadRoundAgain, "RoundAgain", "myriad_round_again", Rifle, 6, 19500, 3.1f,
                    "绕梁", "Round Again",
                    "枪托箭尾指回自己，打空的那一发总爱绕回你背后找个交代。\n打偏的子弹从另一边飞回来，再打一次，造成 70% 伤害。不会伤到自己。\n背枪客",
                    "Carved arrow points back at the stock. Missed shots swing behind looking for a target.\nMissed shots return from the opposite side for a second pass at 70% damage. They can't hurt you.\nThe Backshot"),
                new Definition(BossRushItemIds.MyriadFinalBeat, "FinalBeat", "myriad_final_beat", Mallet, 6, 18000, 2.8f,
                    "定音槌", "Final Beat",
                    "槌头粘着鼓皮上磨掉的红漆，还有一点洗不净的皮屑。\n砸地留下一圈鼓印。再砸一次，圈上的敌人一起眩晕 0.8 秒，头目时间减半。\n掌鼓人",
                    "Red lacquer worn off the drumhead clings to the mallet along with stubborn flakes of skin.\nSlam the ground to leave a drum ring. Slam again to stun all enemies on the ring for 0.8 s, half as long for bosses.\nThe Drumkeeper"),
                new Definition(BossRushItemIds.MyriadSwapDrum, "SwapDrum", "myriad_swap_drum", Totem, 6, 14000, 0.3f,
                    "换位鼓", "Swap Drum",
                    "两面鼓皮各印着一只脚印，仔细比对跟你靴底花纹一样。\n和准星下 15 米内的敌人交换位置。对头目无效。冷却 25 秒。\n照影",
                    "One footprint stamped on each drumhead. Matches the tread of your own boots.\nSwap places with the enemy in your sights within 15 m. Doesn't work on bosses. Cooldown 25 s.\nThe Reflection"),
                new Definition(BossRushItemIds.MyriadWoodenFace, "WoodenFace", "myriad_wooden_face", Mask, 5, 7900, 0.35f,
                    "木头人面具", "Wooden Face",
                    "嘴角那道笑纹越来越深，戴久了会忘掉原来长什么样。\n站着不动时，敌人认出你要花两倍的时间。\n牵木头的，或在工作台制作",
                    "That carved grin deepens every day. Wear it long enough and you forget your own face.\nStand still and enemies take twice as long to spot you.\nThe Puppeteer, or craft at the workbench"),
                new Definition(BossRushItemIds.MyriadPaperCoat, "PaperCoat", "myriad_paper_coat", Armor, 6, 14800, 1.6f,
                    "纸衣甲", "Paper Coat",
                    "迎光一照，纸衣夹层里还缝着一个比你更瘦的你。\n脱战 12 秒后，下一发命中你的子弹只打中影子，不掉血。\n影班主",
                    "Hold it up to the light. A thinner copy of you is stitched inside the lining.\nAfter 12 s out of combat, the next bullet that hits you strikes your shadow instead. You take no damage.\nThe Shadow Master"),
                new Definition(BossRushItemIds.MyriadStuddedHelm, "StuddedHelm", "myriad_studded_helm", Helmet, 6, 12800, 1.35f,
                    "门钉盔", "Studded Helm",
                    "后脑勺几颗铜钉磨得最亮，像老有人在背后拿手指敲。\n背后三步内有墙时，受到的枪击伤害减少 15%。\n门神",
                    "The brass studs in back shine brightest, polished by fingers tapping behind your head.\nWith a wall within three steps behind you, take 15% less bullet damage.\nThe Gate Guardians"),
                new Definition(BossRushItemIds.MyriadDeadweight, "Deadweight", "myriad_deadweight", Totem, 5, 7200, 3f,
                    "千斤坠", "Deadweight",
                    "一搁上桌桌面就矮一寸，压得地板底下不敢吱声。\n免受推、拉和击飞。自重 3 公斤。\n滚地灯",
                    "Set it on a table and the boards sag an inch, hushing whatever scrapes below.\nPrevents pushes, pulls and launches. Weighs 3 kg.\nRolling Light"),
                new Definition(BossRushItemIds.MyriadEaveBell, "EaveBell", "myriad_eave_bell", Headset, 5, 8300, 0.25f,
                    "檐铃", "Eave Bell",
                    "左右小铃各有调子，没人的时候左边那只会自己晃两下。\n25 米内有视野外的敌人瞄准你，对应一侧的铃就会响。\n三更，或在工作台制作",
                    "Two tuned bells. Even in an empty hall, the left one gives a soft shiver on its own.\nWhen an offscreen enemy within 25 m aims at you, the bell on that side rings.\nThird Watch, or craft at the workbench"),
                new Definition(BossRushItemIds.MyriadInkLine, "InkLineTool", "myriad_ink_line", Totem, 5, 8200, 0.4f,
                    "墨斗", "Ink Line",
                    "黑线收进匣子了，指尖那道印子洗三天也搓不掉。\n弹出 8 米墨线。接下来 10 秒，沿线打出的子弹能多穿过一人。\n弹线的",
                    "The line reels back in. That black mark across your fingers refuses to scrub off.\nSnap an 8 m ink line. For 10 s, shots fired along it pierce one more target.\nThe Linesman"),
                new Definition(BossRushItemIds.MyriadLanternReel, "LanternReel", "myriad_lantern_reel", Totem, 5, 8500, 0.5f,
                    "走马灯", "Lantern Reel",
                    "灯纸里的小人不跟你走，总慢半拍站在你刚待过的地方。\n翻滚后原地留下一个纸人，撑 1.5 秒，敌人优先攻击它。冷却 8 秒。\n梁上客",
                    "The tiny figure inside lags a beat behind, lingering where you just stood.\nRolling leaves a paper double standing for 1.5 s. Enemies target it first. Cooldown 8 s.\nThe Rafter Guest"),
                new Definition(BossRushItemIds.MyriadSeventhBead, "SeventhBead", "myriad_seventh_bead", Totem, 6, 12500, 0.1f,
                    "算盘珠", "Seventh Bead",
                    "拨过去一颗，另一颗自己弹回来，像在算你还欠几条命。\n每第七发子弹不耗弹药，伤害增加 60%。换弹后重新数。\n铁算盘",
                    "Slide one bead over and another snaps back, tallying how many lives you still owe.\nEvery seventh shot costs no ammo and deals 60% more damage. Reloading resets the count.\nIron Abacus"),
                new Definition(BossRushItemIds.MyriadHundredDrawers, "HundredDrawers", "myriad_hundred_drawers", Backpack, 6, 16800, 1.85f,
                    "百斗匣", "Hundred Drawers",
                    "每格都垫着棉花，跑起来药瓶不响，只偶尔听见指甲挠木板。\n背包容量增加 5 格，药品堆叠上限翻倍。\n百斗先生，或在工作台制作",
                    "Cotton-lined drawers keep bottles silent at a run, save for an occasional soft scratch inside.\nAdds 5 backpack slots and doubles the stack limit for medicine.\nThe Cabinet Master, or craft at the workbench"),
                new Definition(BossRushItemIds.MyriadEaveBellBlueprint, "EaveBellBlueprint", "myriad_eave_bell_blueprint", Blueprint, 4, 50, 0.05f,
                    "檐铃蓝图", "Eave Bell Blueprint",
                    "图纸角落用红笔圈着：左边铃响，千万别回头。\n学会在工作台制作檐铃。\n老漏的委托《三更以后》",
                    "Circled in red along the corner: when the left bell rings, do not turn around.\nLearn to craft the Eave Bell at the workbench.\nOld Lou's request \"After the Third Watch\""),
                new Definition(BossRushItemIds.MyriadHundredDrawersBlueprint, "HundredDrawersBlueprint", "myriad_hundred_drawers_blueprint", Blueprint, 4, 50, 0.05f,
                    "百斗匣蓝图", "Hundred Drawers Blueprint",
                    "纸边粘着团白棉花，摸上去还有点潮。\n学会在工作台制作百斗匣。\n陈三味的委托《第一百零一味》",
                    "A tuft of cotton clings to the edge, oddly damp to the touch.\nLearn to craft Hundred Drawers at the workbench.\nChen Sanwei's request \"The Hundred and First Ingredient\""),
                new Definition(BossRushItemIds.MyriadWoodenFaceBlueprint, "WoodenFaceBlueprint", "myriad_wooden_face_blueprint", Blueprint, 4, 50, 0.05f,
                    "木头人面具蓝图", "Wooden Face Blueprint",
                    "眼窝下画着两道弯弧，像它正在眯眼认你的眉骨。\n学会在工作台制作木头人面具。\n老炉的委托《看着它》",
                    "Two curved gouges beneath the eye holes, squinting to memorize your brow.\nLearn to craft the Wooden Face at the workbench.\nOld Lu's request \"Keep Watching\""),
                new Definition(BossRushItemIds.MyriadHotMealRecipe, "HotMealRecipe", "myriad_hot_meal_recipe", Blueprint, 4, 50, 0.05f,
                    "热饭配方", "Hot Meal Recipe",
                    "纸角沾着一粒干透的米，晃一晃听着挺脆。\n学会用灯油生火，在工作台做热饭。\n灯婆的委托《晒被子》",
                    "One dry grain of rice clings to the corner, rattling crisp.\nLearn to cook a Hot Meal at the workbench using Lamp Oil for the fire.\nGranny Lantern's request \"Quilts in the Sun\""),
                new Definition(BossRushItemIds.MyriadRestoringTeaRecipe, "RestoringTeaRecipe", "myriad_restoring_tea_recipe", Blueprint, 4, 50, 0.05f,
                    "提神茶配方", "Pick-Me-Up Tea Recipe",
                    "压在棋盘底下，茶渍圈里隐约印着个「别走」字样。\n学会用灯油生火，在工作台泡提神茶。\n茶室里的残局桌、门房簿十章",
                    "Tucked under a game board, its tea stain almost spelling \"stay.\"\nLearn to brew Pick-Me-Up Tea at the workbench using Lamp Oil for the fire.\nThe unfinished game table in the Tea Room, or ten Guest Ledger stamps"),
            };
        }

        private static Definition GetDefinition(int typeId)
        {
            int i = typeId - BossRushItemIds.MyriadDrumToken;
            if ((uint)i >= (uint)Definitions.Length || Definitions[i].TypeId != typeId) return null;
            return Definitions[i];
        }

        internal static string IconNameOf(int typeId)
        {
            Definition def = GetDefinition(typeId);
            return def != null ? def.IconName : null;
        }

        internal static string FormulaId(int typeId)
        {
            Definition def = GetDefinition(typeId);
            return def != null && def.Source == Blueprint ? def.LocKey + "_Formula" : null;
        }

        internal static void RegisterConfigurators()
        {
            // ItemFactory 按 typeId 覆写，重进时不积累委托，也不在静态变量中保留场景引用。
            foreach (Definition def in Definitions)
                ItemFactory.RegisterConfigurator(def.TypeId, item => Configure(def, item));
        }

        private static void Configure(Definition def, Item item)
        {
            if (item == null || item.TypeID != def.TypeId)
                throw new InvalidOperationException(LogPrefix + "物品类型不符 " + def.TypeId);
            if (def.Source == Blueprint)
            {
                ItemSetting_Formula formula = item.GetComponent<ItemSetting_Formula>();
                if (formula == null) throw new InvalidOperationException(LogPrefix + "缺少工作台配方组件 " + def.TypeId);
                formula.formulaID = FormulaId(def.TypeId);
            }
            item.DisplayNameRaw = def.LocKey;
            item.name = def.NameEN;
            item.MaxStackCount = 1;
            item.Value = def.Value;
            item.Quality = def.Quality;
            item.DisplayQuality = (DisplayQuality)CollectibleTuning.DisplayQualityOf(def.Quality);
            ModeFItemConfigHelper.SetHiddenMember(item, "weight", def.Weight);
            EquipmentHelper.AddTagToItem(item, "Special");
            // 官方假鸭没有背包槽，百斗匣走普通展示柜的实物槽。
            if (def.TypeId == BossRushItemIds.MyriadHundredDrawers) EquipmentHelper.AddTagToItem(item, "ShowCase");
            MyriadToolUsage.Attach(item);
            MyriadEquipment.Configure(item);
            if (def.Source == Blueprint || def.Value == 0) EquipmentHelper.AddTagToItem(item, "NotSellable");
            if (def.Source == Totem) EquipmentHelper.AddTagToItem(item, "Totem");
            if (def.Source != 0 && def.Source != Blueprint && def.Source != Totem && item.MaxDurability > 0)
                EquipmentHelper.AddRepairableTag(item);
        }

        private static void PrepareClone(Definition def, Item item)
        {
            // 只在首建清理克隆源。已有物品重配时不重置弹匣、剩余次数、维修损耗与叠数。
            if (def.Source == 0 || def.Source == Totem)
            {
                ModeFItemConfigHelper.ClearInheritedUsage(item);
                if (item.Tags != null) item.Tags.Clear();
                if (item.Modifiers != null) item.Modifiers.Clear();
                item.Variables.Clear();
                item.MaxDurability = 0;
                CollectibleShowcaseModels.ClearInheritedGraphic(item);
                if (def.Source == Totem) EquipmentHelper.AddTagToItem(item, "DontDropOnDeadInSlot");
            }
            if (def.TypeId >= BossRushItemIds.MyriadHotMeal && def.TypeId <= BossRushItemIds.MyriadRouteChalk)
            {
                item.MaxDurability = 1;
                item.Durability = 1;
            }
            if (def.TypeId == BossRushItemIds.MyriadDrawerKey)
            {
                item.MaxDurability = 3;
                item.Durability = 3;
            }
            MyriadEquipment.Prepare(item);
            Configure(def, item);
            if (def.TypeId >= BossRushItemIds.MyriadRoundAgain && def.TypeId <= BossRushItemIds.MyriadHundredDrawers &&
                item.MaxDurability > 0) item.Durability = item.MaxDurability;
            item.StackCount = 1;
        }

        internal static bool EnsureRuntimeRegistration(int typeId)
        {
            Definition def = GetDefinition(typeId);
            if (def == null) return false;
            return RuntimeItemFallback.Ensure(typeId, def.LocKey, LogPrefix,
                () => def.Source == 0 ? RuntimeItemFallback.FindSmallItemSource() : ItemAssetsCollection.GetPrefab(def.Source),
                item => PrepareClone(def, item), item => Configure(def, item));
        }

        internal static void InjectLocalization()
        {
            var map = new Dictionary<string, string>();
            foreach (Definition def in Definitions)
            {
                string title = L10n.T(def.NameCN, def.NameEN);
                string description = L10n.T(def.DescCN, def.DescEN);
                map[def.LocKey] = title;
                map[def.LocKey + "_Desc"] = description;
                map["Item_" + def.TypeId] = title;
                map["Item_" + def.TypeId + "_Desc"] = description;
            }
            map["BossRush_Myriad_ChalkMark"] = L10n.T("粉笔印", "Chalk mark");
            LocalizationHelper.InjectLocalizations(map);
        }
    }
}
