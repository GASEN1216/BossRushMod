// ============================================================================
// CodexBestiaryText.cs - 鸭皇图鉴「百兽志」页签的文案（P1；纯函数、不引用 Unity，夹具 BestiaryRules 直接编它）
// ============================================================================
// 计划 13.6：页签每项一行（出没、习性、招式、掉落），每个招式写一句破法。只写玩家看得到、用得上的，
// 不讲内部机制、不报数字，不用开发词与 AI 腔。家族名、群系名、招式名都从 Bestiary.json 与招式表取（BestiaryCatalog /
// BestiaryAbilityRules），这里只补那几样表里没有的：时段与天气的说法、习性的说法、每个招式的破法。
// 语言在取用时解析：调用方传 zh（L10n.IsChinese），玩家在游戏里切语言后面板下一帧重画。
// 破法表与招式表一一对应：BestiaryRules 夹具逐条核「88 个招式（60 个家族招式 + 9 个巢穴主招式 + 10 个事件家族招式 + 9 个拟态招式）都有破法、长度不超、不含禁用词」，守卫 BestiaryLedgerGuard 也核覆盖。
// ============================================================================

using System.Collections.Generic;
using System.Text;

namespace BossRush
{
    internal static class CodexBestiaryText
    {
        /// <summary>破法一句的长度上限：中文字数、英文字符数（单行，详情弹层值列放得下）。</summary>
        internal const int CounterMaxCN = 20, CounterMaxEN = 56;

        internal static string Pick(bool zh, string cn, string en) { return zh ? cn : en; }

        /// <summary>出没：群系 · 时段 · 天气（· 室内也有）。没有限制的项不写。</summary>
        internal static string Haunt(BestiaryFamily family, string biomeName, bool zh)
        {
            var sb = new StringBuilder(biomeName ?? string.Empty);
            if (family == null) return sb.ToString();
            string when = When(family.When, zh), weather = Weather(family.Weather, zh);
            if (when != null) sb.Append(" · ").Append(when);
            if (weather != null) sb.Append(" · ").Append(weather);
            if (family.Weather != BestiaryWeather.Any && family.Indoor) sb.Append(" · ").Append(Pick(zh, "屋里也有", "indoors too"));
            if (family.Slot == BestiarySlot.Rare) sb.Append(" · ").Append(Pick(zh, "难得一见", "rarely seen"));
            // 事件家族（P8）：赤月夜的团只在赤月夜出来；斥候无人机难得一见。
            if (family.Slot == BestiarySlot.Event)
                sb.Append(" · ").Append(family.Id != null && family.Id.Contains("_redmoon_") ? Pick(zh, "赤月夜", "red-moon nights") : Pick(zh, "难得一见", "rarely seen"));
            // 拟态（P11）：装成箱子蹲着，一趟最多碰上一只。
            if (family.Slot == BestiarySlot.Mimic) sb.Append(" · ").Append(Pick(zh, "装成箱子", "posing as a crate"));
            return sb.ToString();
        }

        /// <summary>全图共用的家族（biome 写 all，如斥候无人机）在出没里写的群系名。</summary>
        internal static string SharedBiomeName(bool zh) { return Pick(zh, "各地", "all maps"); }

        internal static string When(BestiaryWhen when, bool zh)
        {
            switch (when)
            {
                case BestiaryWhen.Day: return Pick(zh, "白天", "by day");
                case BestiaryWhen.Night: return Pick(zh, "夜里", "at night");
                default: return null;
            }
        }

        internal static string Weather(BestiaryWeather weather, bool zh)
        {
            switch (weather)
            {
                case BestiaryWeather.Clear: return Pick(zh, "晴天", "clear skies");
                case BestiaryWeather.Wet: return Pick(zh, "雨雪天", "rain or snow");
                case BestiaryWeather.Storm: return Pick(zh, "暴风天", "storms");
                default: return null;
            }
        }

        internal static string Trait(BestiaryTrait trait, bool zh)
        {
            switch (trait)
            {
                case BestiaryTrait.Flee: return Pick(zh, "见人就跑", "flees on sight");
                case BestiaryTrait.Skittish: return Pick(zh, "伤重会躲", "backs off when hurt");
                case BestiaryTrait.Scavenger: return Pick(zh, "翻找尸体", "picks at bodies");
                case BestiaryTrait.Hunter: return Pick(zh, "会捕猎", "hunts other beasts");
                case BestiaryTrait.Caller: return Pick(zh, "挨打喊帮手", "calls for help");
                default: return null;
            }
        }

        private static readonly BestiaryTrait[] TraitOrder =
        {
            BestiaryTrait.Flee, BestiaryTrait.Skittish, BestiaryTrait.Scavenger, BestiaryTrait.Hunter, BestiaryTrait.Caller,
        };

        /// <summary>习性：习性词、走法（官方原样的步兵不写）、被动词条，用顿号连起来；都没有时写「见人就打」。</summary>
        internal static string Habits(BestiaryFamily family, bool zh)
        {
            var parts = new List<string>();
            if (family != null)
            {
                foreach (BestiaryTrait trait in TraitOrder)
                    if (family.Has(trait)) parts.Add(Trait(trait, zh));
                if (family.Gait != BestiaryMechanicRules.DefaultGait)
                {
                    BestiaryGait gait = BestiaryMechanicRules.FindGait(family.Gait);
                    if (gait != null) parts.Add(Pick(zh, gait.NameCN, gait.NameEN.ToLowerInvariant()));
                }
                foreach (string id in family.Affixes)
                {
                    BestiaryAffix affix = BestiaryMechanicRules.FindAffix(id);
                    if (affix != null) parts.Add(Pick(zh, affix.NameCN, affix.NameEN.ToLowerInvariant()));
                }
            }
            if (parts.Count == 0) return Pick(zh, "见人就打", "fights on sight");
            return string.Join(Pick(zh, "、", ", "), parts.ToArray());
        }

        /// <summary>小动物的出没（P9）：群系；冠菌蚓另写它只在什么时候、什么地方露头。</summary>
        internal static string CritterHaunt(BestiaryCritter critter, string biomeName, bool zh)
        {
            string head = biomeName ?? string.Empty;
            if (critter == null || !critter.Egg) return head;
            return head + Pick(zh, " · 云漫出来以后的夜里 · 钓点旁林边的土里", " · nights after the clouds spill out · soil at the wood's edge by the fishing spot");
        }

        /// <summary>小动物的习性（P9）：按走法一句，只写看得到的。</summary>
        internal static string CritterHabits(BestiaryCritter critter, bool zh)
        {
            if (critter == null) return "—";
            switch (critter.Move)
            {
                case BestiaryCritterMove.Hop: return Pick(zh, "见人就蹦着跑远", "Hops away when it spots you");
                case BestiaryCritterMove.Fly: return Pick(zh, "一有动静就飞走", "Takes off at the slightest noise");
                case BestiaryCritterMove.Crawl: return Pick(zh, "爬得慢，见人就往外挪", "A slow crawler that inches away from you");
                case BestiaryCritterMove.Burrow: return Pick(zh, "听见跑步声就钻进土里，放轻脚步才凑得近", "Ducks underground at running footsteps. Walk softly.");
                default: return Pick(zh, "见人就贴着地乱窜", "Scurries off low when it spots you");
            }
        }

        /// <summary>
        /// 图鉴「食物链」行（2026-12-09，原「猎物」行）：「吃：A、B　怕：C」，只有一边就只写一边，两边都没有为「—」。
        /// eats 是本家族的猎物，fears 是把本家族当猎物的家族。
        /// </summary>
        internal static string FoodChain(IList<string> eats, IList<string> fears, bool zh)
        {
            string sep = Pick(zh, "、", ", ");
            string a = eats != null && eats.Count > 0 ? Pick(zh, "吃：", "Eats ") + string.Join(sep, eats) : null;
            string b = fears != null && fears.Count > 0 ? Pick(zh, "怕：", "Fears ") + string.Join(sep, fears) : null;
            if (a == null) return b ?? "—";
            return b == null ? a : a + Pick(zh, "　", " · ") + b;
        }

        /// <summary>击杀：「12」或「12（岚染 3）」。</summary>
        internal static string KillLine(int kills, int storm, bool zh)
        {
            if (storm <= 0) return kills.ToString();
            return kills.ToString() + Pick(zh, "（岚染 ", " (storm-touched ") + storm.ToString() + Pick(zh, "）", ")");
        }

        /// <summary>每个招式的破法，一句。没有这条返回 null（夹具与守卫会报出来）。</summary>
        internal static string Counter(string abilityId, bool zh)
        {
            switch (abilityId)
            {
                // ---- GroundZero ----
                case "duckling_mob": return Pick(zh, "成群时更凶，先打散再逐个收拾。", "Fiercer in a pack. Split them up first.");
                case "pup_pounce": return Pick(zh, "它一顿就要扑，横跨一步让它扑空。", "It pauses, then leaps. Sidestep it.");
                case "sling_sting": return Pick(zh, "挨了弹弓腿发软，别站空地对射。", "Its shots slow your legs. Don't trade in the open.");
                case "lantern_smash": return Pick(zh, "头一下打中就摔灯，先退出火圈。", "The lantern breaks on the first hit. Leave the fire.");
                case "puddle_ambush": return Pick(zh, "水塘边别贴着走，先开一枪探探。", "Don't hug puddles. Fire a shot first.");
                case "gold_glare": return Pick(zh, "金光一亮就退出圈外。", "When the gold flares, step back out.");
                case "foreman_whistle": return Pick(zh, "哨子一响全冲上来，先打吹哨的。", "The whistle sends them in. Drop the foreman.");
                // ---- Warehouse ----
                case "crowbar_gash": return Pick(zh, "被撬棍砸中会流血，别让它贴身。", "The crowbar leaves you bleeding. Keep away.");
                case "tape_spit": return Pick(zh, "胶带落地黏一片，看准落点挪开。", "Tape sticks where it lands. Move off the spot.");
                case "crate_shield": return Pick(zh, "正面打货箱不疼，绕到侧面打。", "The crate takes frontal fire. Flank it.");
                case "flashlight_sweep": return Pick(zh, "被手电照到会招人，先打拿灯的。", "The beam brings friends. Shoot the light first.");
                case "leak_arc": return Pick(zh, "身边一圈带电，别近身。", "The air around it sparks. Don't close in.");
                case "box_ambush": return Pick(zh, "可疑的纸箱，先开一枪再过去。", "Shoot suspicious boxes before walking up.");
                case "chief_whistle": return Pick(zh, "他一喊，头顶就要掉货，看脚下的圈挪开。", "He shouts and cargo drops on you. Leave the ring.");
                // ---- Farm ----
                case "hive_burst": return Pick(zh, "蜂箱一破毒蜂绕身，打完马上拉开。", "Crack the hive and bees swarm. Back off fast.");
                case "grain_spill": return Pick(zh, "撒的粮会引来同伴，别守在粮堆边。", "Spilled grain draws others. Don't wait by it.");
                case "night_howl": return Pick(zh, "入夜更凶，天黑前清掉或绕开。", "Worse after dark. Clear them early or avoid.");
                case "pitchfork_lunge": return Pick(zh, "顿一下就要刺，侧移躲开。", "It pauses before it stabs. Sidestep.");
                case "mud_wade": return Pick(zh, "满身泥的近了腿沉，拉开再打。", "Its mud slows you up close. Make room.");
                case "egg_toss": return Pick(zh, "逃跑时往后丢蛋，别跟着它的路线追。", "It lobs eggs as it runs. Don't chase in its path.");
                case "rancher_whistle": return Pick(zh, "唤狼哨一响狼就扑来，先打吹哨的。", "The whistle calls the wolves. Drop the rancher.");
                // ---- JLab ----
                case "mutant_lunge": return Pick(zh, "扑来前会顿一下，看准了侧身。", "It pauses before it lunges. Step aside.");
                case "acid_spit": return Pick(zh, "酸液落地留一滩，别站在里面打。", "Acid pools where it lands. Fight elsewhere.");
                case "flame_sweep": return Pick(zh, "火舌扫前方，绕到它身侧。", "The flames sweep forward. Get to its side.");
                case "night_screech": return Pick(zh, "一声尖叫引来一群，先打叫的。", "One screech brings the rest. Shoot the screamer.");
                case "static_burst": return Pick(zh, "倒下后还会放电，打倒就赶紧退开。", "It discharges after it falls. Back away at once.");
                case "jar_ambush": return Pick(zh, "标本罐里可能有东西，远处先打。", "Something may be in the jars. Shoot from afar.");
                case "stun_shield": return Pick(zh, "护盾亮起先退开，散了电再打。", "When the shield lights, back off until it bursts.");
                // ---- TestArea37 ----
                case "frost_round": return Pick(zh, "冻弹打中脚步变慢，找掩体换弹。", "Frost rounds slow you. Reload behind cover.");
                case "bear_charge": return Pick(zh, "蓄力冲撞直来直去，等它冲了再闪。", "The charge runs straight. Dodge once it commits.");
                case "ice_trap": return Pick(zh, "挨打会在脚下结冰，打它时别站太近。", "Hit it and ice forms below. Don't stand close.");
                case "frost_aura": return Pick(zh, "寒气绕身，近身会冻得走不动。", "Its chill slows you up close. Keep distance.");
                case "snowball": return Pick(zh, "雪球飞得慢，看着弧线挪步。", "Snowballs fly slow. Watch the arc and step.");
                case "aurora_blink": return Pick(zh, "被发现就闪走，悄悄摸近再开枪。", "It blinks off when seen. Sneak close, then shoot.");
                case "flare_mark": return Pick(zh, "照明弹落在脚边，快挪开别被围。", "A flare at your feet marks you. Move.");
                // ---- StormZone ----
                case "rod_lightning": return Pick(zh, "脚下亮起就是要落雷，马上挪开。", "A glow underfoot means lightning. Move.");
                case "arc_round": return Pick(zh, "被电弧打中会麻，别和它对枪太久。", "Arc rounds shock you. Don't trade too long.");
                case "storm_pounce": return Pick(zh, "雷扑直线扑来，侧闪后反打。", "It pounces in a line. Sidestep, then punish.");
                case "ghost_blink": return Pick(zh, "它会闪到背后，打完就回头看。", "It blinks behind you. Turn after each shot.");
                case "eye_gust": return Pick(zh, "风眼落下会困人，见光圈就跑出去。", "The gale circle traps you. Leave it fast.");
                case "thunder_call": return Pick(zh, "雷连劈三下，一直走别停。", "Three bolts in a row. Keep moving.");
                case "warden_slam": return Pick(zh, "脚下起圈就要震地，退出圈外。", "A ring under it means a slam. Step out.");
                // ---- LastShift ----
                case "wrench_knee": return Pick(zh, "扳手砸一下就迈不开腿，别让他近身。", "One whack and you can't step. Keep him off you.");
                case "flag_signal": return Pick(zh, "举旗叫来的都加速冲来，先打举旗的。", "The flag rallies others at a run. Shoot the flagger.");
                case "boxcar_ambush": return Pick(zh, "车皮门口别久站，里面可能扑出来。", "Don't linger by boxcars. Something jumps out.");
                case "lamp_out_blink": return Pick(zh, "灯一灭它就到你身后，靠墙站。", "When the lights die it's behind you. Back to a wall.");
                case "bottle_toss": return Pick(zh, "酒瓶抛过来，看准了躲开。", "Bottles come in an arc. Watch and dodge.");
                case "spike_scatter": return Pick(zh, "追他时留神身后撒的道钉，踩上会流血。", "Chasing him? The spikes he drops make you bleed.");
                case "signal_flare": return Pick(zh, "信号弹一连三发，落地就烧，别停下。", "Three flares in a row, and they burn. Keep moving.");
                // ---- Tidegate ----
                case "conch_toss": return Pick(zh, "海螺砸中会慢，看着弧线挪开。", "Conchs slow you. Watch the arc and move.");
                case "drag_hook": return Pick(zh, "钩子落脚下会被拽过去，看准预警走开。", "The hook drags you in. Step off the marked spot.");
                case "surf_pounce": return Pick(zh, "扑浪会把你撞开，等它扑了再闪。", "Its pounce knocks you back. Dodge when it leaps.");
                case "fishlamp_aura": return Pick(zh, "灯光里会被一把把扯过去，退出灯光。", "The lamplight keeps tugging you in. Step out of it.");
                case "drown_pool": return Pick(zh, "挨打会淌一滩臭水，站进去会中毒。", "Hit it and foul water spills. Step out or be poisoned.");
                case "pearl_dive": return Pick(zh, "被发现就潜水，再从远处冒头，悄悄摸近。", "Spotted, it dives and surfaces far off. Sneak up.");
                case "sluice_call": return Pick(zh, "号令一下手下齐冲、脚下冒水，先打它。", "Its order sends the crew in and floods your feet.");
                // ---- SkyIsland ----
                case "flock_dive": return Pick(zh, "成群俯冲直线下来，横着跑开。", "The flock dives in lines. Run sideways.");
                case "stardust_fall": return Pick(zh, "星屑落处会亮，见亮就挪。", "The ground glows where stardust falls. Move.");
                case "fog_blink": return Pick(zh, "打中一下就散进雾里，接着回头看。", "Hit it and it fades into fog. Then look behind you.");
                case "dove_alarm": return Pick(zh, "放出鸽子就会招人，先打放鸽的。", "The doves bring help. Shoot the handler first.");
                // ---- 巢穴主 ----
                case "rust_slam": return Pick(zh, "它一顿就砸地，退到三步外再打。", "It pauses, then slams. Back off three steps.");
                case "crate_sweep": return Pick(zh, "它只扫正前方，绕到侧面打。", "It sweeps straight ahead. Fight from the side.");
                case "coal_toss": return Pick(zh, "煤块落地会着火，看准落点挪开。", "Burning coal arcs in. Step off the landing spot.");
                case "straw_blaze": return Pick(zh, "挨打就在身边点火，打一轮就退。", "When hurt it burns around itself. Hit, then back off.");
                case "mud_burst": return Pick(zh, "脚下起泥圈就是它要冒头，快跑开。", "A mud ring underfoot means it's surfacing. Run.");
                case "vat_spray": return Pick(zh, "培养液落地成毒滩，别站进去。", "The spray leaves a toxic pool. Stay out of it.");
                case "ice_breach": return Pick(zh, "脚下冰面起圈就是它要破冰，快挪。", "A ring on the ice means it's breaking through. Move.");
                case "chain_lightning": return Pick(zh, "闪电连劈三下，别停在原地。", "Lightning strikes three times. Keep moving.");
                case "pumice_toss": return Pick(zh, "浮石抛得远，看着弧线横着跑。", "Pumice flies far. Watch the arc and run sideways.");
                // ---- 世界事件专属（P8）：赤月夜的团、斥候无人机 ----
                case "bloodmud_slam": return Pick(zh, "落地一砸带出血，别贴着它打。", "Its landing slam makes you bleed. Don't fight up close.");
                case "rustwater_slam": return Pick(zh, "落地溅锈水会中毒，隔开两步。", "Rusty splashes poison you. Keep two steps away.");
                case "coalslurry_slam": return Pick(zh, "落地压一片煤浆，腿会发沉。", "It lands in coal slurry that slows you. Step back.");
                case "wheatmash_slam": return Pick(zh, "落地糊一地麦浆，退开再打。", "It lands in sticky mash. Back off, then shoot.");
                case "tidefoam_slam": return Pick(zh, "落地拍起潮沫，脚下一滑就慢。", "Its landing spray slows you. Keep your distance.");
                case "gel_slam": return Pick(zh, "落地黏一片毒胶，别站进去。", "It lands in toxic gel. Don't stand in it.");
                case "frostslush_slam": return Pick(zh, "落地碎冰溅开，挨了走不动。", "Frozen slush bursts when it lands. Stay clear.");
                case "thunderslush_slam": return Pick(zh, "落地炸开带电，别贴身。", "Its landing crackles with shock. Don't close in.");
                case "cloudfluff_slam": return Pick(zh, "落地扑起云絮，退一步就躲开。", "It lands in a puff of fluff. One step back clears it.");
                case "scout_flash": return Pick(zh, "它一闪就跑去报信，追上打下来。", "It flashes and flees to report you. Chase it down.");
                // 拟态（P11）
                case "splinter_spray": return Pick(zh, "它一缩就要迸木刺，先退开两步。", "It tenses before spraying splinters. Step back.");
                case "carton_crush": return Pick(zh, "地上一圈是砸落点，走出去。", "A ring on the floor marks the drop. Walk out.");
                case "strap_lash": return Pick(zh, "行李带往前抽，绕到侧面打。", "The strap lashes forward. Hit it from the side.");
                case "chaff_burst": return Pick(zh, "谷壳扬起来腿发沉，退出那片再打。", "Chaff slows you. Step out of the cloud first.");
                case "brine_slosh": return Pick(zh, "鱼水泼过来是一滩，看准落点挪开。", "Brine pools where it lands. Move off the spot.");
                case "spark_short": return Pick(zh, "挨了打就漏电，别贴着它打。", "It sparks once hurt. Don't fight it up close.");
                case "frost_seal": return Pick(zh, "挨打冒寒气，打一下就拉开。", "Hitting it lets out a chill. Hit and back off.");
                case "breaker_arc": return Pick(zh, "电弧落下前有预警，看见就挪。", "The arc is telegraphed. Move when you see it.");
                case "cloud_puff": return Pick(zh, "云团抛得慢，看着弧线横着走。", "The cloud puff flies slow. Sidestep the arc.");
                // ---- 风痕（PC2）：风暴区用自己的招，别的图借本地家族的一招 ----
                case "windscar_gale": return Pick(zh, "裂风落在你脚下，看见风圈就横跑。", "Rending gales land at your feet. Sidestep the wind ring.");
                default: return null;
            }
        }

        /// <summary>九只巢穴主岚化后的必杀与应对（独立方法，不改动 Counter 的 1:1 覆盖表）。</summary>
        internal static string StormLairNote(string familyId, bool zh)
        {
            switch (familyId)
            {
                case "gz_lair_rustslime":
                    return Pick(zh, "拍扁：无声摊开再猛收，看见停拍就往外退。", "Flatten: spreads silent then snaps shut; clear out on the pause.");
                case "wh_lair_stackworm":
                    return Pick(zh, "散架：几节依次立起砸向脚下，一直侧跑别停。", "Topple: segments slam in sequence; keep moving sideways.");
                case "ls_lair_coalgolem":
                    return Pick(zh, "添煤：炉门往里猛吸后喷火，顺反方向跑开。", "Stoke: draws air inward before blasting fire; run away early.");
                case "fm_lair_haystack":
                    return Pick(zh, "燎原：四面起火往内收，找准留出的缺口穿出。", "Wildfire: flames close inward; slip through the open gap.");
                case "tg_lair_mudeel":
                    return Pick(zh, "退潮：泥水抽空停半拍，掀来泥浪时掐准翻滚。", "Ebb: mud pulls back before a wave; time your roll.");
                case "jl_lair_vat":
                    return Pick(zh, "破舱：罐上五道裂缝逐一亮起，亮完前躲开或绕墙。", "Rupture: five cracks light in turn; leave sightline before the fifth.");
                case "ta_lair_iceworm":
                    return Pick(zh, "塌冰：冰面分三拍碎裂，踩着先塌过的那片走。", "Slab Fall: ice drops in three beats; step onto cleared ground.");
                case "sz_lair_thundercloud":
                    return Pick(zh, "落幕雷：云影跟着走，鼓响第三下才真正落雷。", "Curtain Bolt: shadow tracks you; dodge on the third drumbeat.");
                case "si_lair_floatstone":
                    return Pick(zh, "悬山：石头升空铺开影子，站进影子之间的空档。", "Hanging Peak: stones float above shadows; stand between the marks.");
                default:
                    return null;
            }
        }
    }
}
