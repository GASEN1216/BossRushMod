// ============================================================================
// StormArmsConfig.cs - 岚使与岚君给的十件东西：四把武器、月岚盔甲、三样信物、召岚铃
// ============================================================================
// 武器和盔甲克隆官方同类（枪的口径、换弹方式、开火声都是现成的），外观换成 bestiary_gear 里自己的模型；
// 模型没载进来就抛异常、这件不注册——不拿克隆源的样子顶替。信物和铃铛没有模型，掉在地上用图标。
// 数值全在 StormArmsRules。幂等：动态注册、读档补配、实例化出来的都走 Configure，结果一致。
// ============================================================================

using System;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal enum StormArmsShape { Gun, Melee, Head, Body, Small }

    /// <summary>一件东西：克隆谁、用哪个模型、叫什么、值多少。</summary>
    internal sealed class StormArmsPiece
    {
        internal int TypeId, Source, Quality, Value;
        internal StormArmsShape Shape;
        internal string Key, Model, Icon, NameCN, NameEN, DescCN, DescEN;
        internal float Weight, Durability;
    }

    internal static class StormArmsConfig
    {
        internal const string LogPrefix = "[StormArms] ";
        private const int Shotgun = 250, Crossbow = 1289, Rifle = 1286, Bat = 1074, Helmet = 43, Vest = 2;

        internal static readonly StormArmsPiece[] Pieces =
        {
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.AnchorChainCannon, Source = Shotgun, Shape = StormArmsShape.Gun, Key = "BossRush_AnchorChainCannon", Model = "BestiaryAnchorChainCannon_Gun",
                Icon = "bestiary_item_anchor_chain_cannon", Quality = 7, Value = 82000, Weight = 6.5f, Durability = 120f, NameCN = "锚链炮", NameEN = "Anchor Chain Cannon",
                DescCN = "沉锚胸口那台绞盘，改成了一门能端着跑的炮。\n打出去是一条带钩的链子，到头顿一下再拽回来，把一路上的怪全扯到你面前。Boss 拽不动，但照样挨两下。",
                DescEN = "The winch from Sunken Anchor's chest, cut down to something you can run with.\nFires a hooked chain. It stops at full stretch, then comes back and drags everything along the way to your feet. Bosses won't budge, but they get hit twice."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.SpikeRepeater, Source = Crossbow, Shape = StormArmsShape.Gun, Key = "BossRush_SpikeRepeater", Model = "BestiarySpikeRepeater_Gun",
                Icon = "bestiary_item_spike_repeater", Quality = 7, Value = 82000, Weight = 5f, Durability = 160f, NameCN = "道钉连弩", NameEN = "Spike Repeater",
                DescCN = "道岔拉杆做的弓臂，枕木做的弩身，一匣子道钉。\n第一发在地上钉出一段轨道，下一发会有一节车头沿着它冲过去，挡路的都往两边飞。轨道只留四秒。",
                DescEN = "Switch-lever limbs, a railway-sleeper stock and a box of spikes.\nThe first shot nails a stretch of track to the ground. The next sends an engine down it, and anything in the way goes flying. The track lasts four seconds."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.Sailblade, Source = Bat, Shape = StormArmsShape.Melee, Key = "BossRush_Sailblade", Model = "BestiarySailblade_Melee",
                Icon = "bestiary_item_sailblade", Quality = 7, Value = 82000, Weight = 2.8f, Durability = 180f, NameCN = "帆刃", NameEN = "Sailblade",
                DescCN = "长帆折下来的一截桅杆，刀刃是它自己的帆。\n挥一刀，风带着你往走的方向滑一段，飞来的子弹也会被吹偏。连着第三刀整面帆张开，把前面的怪推出去。",
                DescEN = "A length of Longsail's mast, edged with its own canvas.\nEach swing slides you the way you're walking and blows incoming bullets off course. Every third swing in a row opens the whole sail and shoves back whatever is in front."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.Moonwatcher, Source = Rifle, Shape = StormArmsShape.Gun, Key = "BossRush_Moonwatcher", Model = "BestiaryMoonwatcher_Gun",
                Icon = "bestiary_item_moonwatcher", Quality = 8, Value = 120000, Weight = 4.6f, Durability = 160f, NameCN = "望月", NameEN = "Moonwatcher",
                DescCN = "岚君尚未闭上的一只眼睛。与「折月」龙脊折风相对，这一管将高天月色凝在弹尖。\n一匣的最后一发会在落点睁开：先把周围的怪吸过去，再炸开。这一匣打得越多，炸得越重。",
                DescEN = "One of the Stormlord's eyes, still open. Where Moonfold bends the wind through dragon bone, Moonwatcher gathers the high moon into a single round.\nThe last round of a magazine opens where it lands: it pulls everything nearby in, then bursts. The more of the magazine you fired, the harder it hits."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.MoonsquallHelm, Source = Helmet, Shape = StormArmsShape.Head, Key = "BossRush_MoonsquallHelm", Model = "BestiaryMoonsquallHelm_Helmet",
                Icon = "bestiary_item_moonsquall_helm", Quality = 8, Value = 88000, Weight = 3f, Durability = StormArmsRules.WearLife, NameCN = "月岚盔", NameEN = "Moonsquall Helm",
                DescCN = "岚君额上的鳞拼的，两支角留着原样。\n和月岚甲穿齐：胸口的月亮每 16 秒满一次，满的时候挨打，月光把身边的怪和子弹推开。",
                DescEN = "Scales from the Stormlord's brow, horns left as they grew.\nWith Moonsquall Armor: the moon on your chest fills every 16 seconds. Get hit while it's full and moonlight throws back nearby enemies and bullets."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.MoonsquallArmor, Source = Vest, Shape = StormArmsShape.Body, Key = "BossRush_MoonsquallArmor", Model = "BestiaryMoonsquallArmor_Armor",
                Icon = "bestiary_item_moonsquall_armor", Quality = 8, Value = 92000, Weight = 9f, Durability = StormArmsRules.WearLife, NameCN = "月岚甲", NameEN = "Moonsquall Armor",
                DescCN = "岚君背上的鳞，胸口嵌着一轮月亮，肩上那片帆布是它自己挂着的。\n和月岚盔穿齐：月亮每 16 秒满一次，满的时候挨打，月光把身边的怪和子弹推开。",
                DescEN = "Scales from the Stormlord's back around a small moon. The canvas on the shoulder was already there.\nWith Moonsquall Helm: the moon fills every 16 seconds. Get hit while it's full and moonlight throws back nearby enemies and bullets."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.EnvoyTokenTide, Shape = StormArmsShape.Small, Key = "BossRush_EnvoyTokenTide", Icon = "bestiary_item_envoy_token_tide", Quality = 6, Value = 6000, Weight = 0.4f,
                NameCN = "潮信", NameEN = "Tide Keepsake",
                DescCN = "沉锚身上的船名牌，字早磨没了，还挂着一小截链子。\n三只岚使俱倒后，望月川水面自会立起风柱引出岚君；收齐三样信物与岚晶，亦可在工作台打成召岚铃，日后再请它现身。",
                DescEN = "Sunken Anchor's nameplate. The name wore off long ago; a bit of chain is still attached.\nOnce all three envoys fall, a wind column rises over Moonwatch Dam to call the Stormlord; all three keepsakes plus Storm Crystals can also forge a Storm Bell for rematches."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.EnvoyTokenIron, Shape = StormArmsShape.Small, Key = "BossRush_EnvoyTokenIron", Icon = "bestiary_item_envoy_token_iron", Quality = 6, Value = 6000, Weight = 0.3f,
                NameCN = "铁信", NameEN = "Iron Keepsake",
                DescCN = "脱轨驾驶室里的怀表，表链上扣着一枚道钉。它还在走，只是没有一刻是准的。\n三只岚使俱倒后，望月川水面自会立起风柱引出岚君；收齐三样信物与岚晶，亦可在工作台打成召岚铃，日后再请它现身。",
                DescEN = "The pocket watch from Derailed's cab, a rail spike on its chain. Still ticking, never right.\nOnce all three envoys fall, a wind column rises over Moonwatch Dam to call the Stormlord; all three keepsakes plus Storm Crystals can also forge a Storm Bell for rematches."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.EnvoyTokenCloud, Shape = StormArmsShape.Small, Key = "BossRush_EnvoyTokenCloud", Icon = "bestiary_item_envoy_token_cloud", Quality = 6, Value = 6000, Weight = 0.2f,
                NameCN = "云信", NameEN = "Cloud Keepsake",
                DescCN = "长帆翅膀里夹着的一只铜羽毛，从哪座风向标上掰下来的。\n三只岚使俱倒后，望月川水面自会立起风柱引出岚君；收齐三样信物与岚晶，亦可在工作台打成召岚铃，日后再请它现身。",
                DescEN = "A copper feather caught in Longsail's wing, snapped off a weathervane somewhere.\nOnce all three envoys fall, a wind column rises over Moonwatch Dam to call the Stormlord; all three keepsakes plus Storm Crystals can also forge a Storm Bell for rematches."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.StormBell, Shape = StormArmsShape.Small, Key = "BossRush_StormBell", Icon = "bestiary_item_storm_bell", Quality = 7, Value = 30000, Weight = 0.6f,
                Durability = StormBellUsage.FullDurability,
                NameCN = "召岚铃", NameEN = "Storm Bell",
                DescCN = "铃舌是一小截龙的骨刺。声音不大，它听得见。\n到望月川，站在露天的地方摇响，岚君会来。只能摇一次。",
                DescEN = "The clapper is a sliver of dragon spine. It isn't loud, but it carries.\nRing it under open sky in Moonwatch Vale and the Stormlord comes. Good for one ring."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.StormKite, Shape = StormArmsShape.Small, Key = "BossRush_StormKite", Icon = "bestiary_item_storm_kite", Quality = 4, Value = 2400, Weight = 0.2f,
                Durability = 1f, NameCN = "岚鸢", NameEN = "Storm Kite",
                DescCN = "线一绷，风也得听你的。\n在风眼内使用，系在腰间牵着风走。再用一次钉在脚边或挂到近旁的车厢上。每次出击只可牵一次。",
                DescEN = "Draw the line taut and the wind follows.\nUse inside a moving eye to tether it. Use again to anchor it on the ground or a nearby wagon. One tether per raid."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.StormHeart, Shape = StormArmsShape.Small, Key = "BossRush_StormHeart", Icon = "bestiary_item_storm_heart", Quality = 6, Value = 7500, Weight = 0.18f,
                NameCN = "岚心", NameEN = "Storm Heart",
                DescCN = "岚化首领倒下时，风声结成了这一小块。\n交给叮当，给一把原装枪、一顶头盔或一件护甲开淬。",
                DescEN = "Wind crystallized at the fall of a storm-touched boss.\nTake it to Dingdang to temper a standard gun, helmet or vest."
            },
            new StormArmsPiece
            {
                TypeId = BossRushItemIds.Stormscale, Shape = StormArmsShape.Small, Key = "BossRush_Stormscale", Icon = "bestiary_item_stormscale", Quality = 5, Value = 4200, Weight = 0.55f,
                NameCN = "岚鳞鱼", NameEN = "Stormscale",
                DescCN = "只在风眼里的水面咬钩。捞上岸以后，鳞片间还跳着一缕金色的电光。",
                DescEN = "It only bites in the eye of the storm. A gold spark still skips between its scales on shore."
            },
        };

        internal static StormArmsPiece Find(int typeId)
        {
            for (int i = 0; i < Pieces.Length; i++) if (Pieces[i].TypeId == typeId) return Pieces[i];
            return null;
        }

        internal static int[] TypeIds()
        {
            var ids = new int[Pieces.Length];
            for (int i = 0; i < ids.Length; i++) ids[i] = Pieces[i].TypeId;
            return ids;
        }

        internal static string IconOf(int typeId)
        {
            StormArmsPiece piece = Find(typeId);
            return piece != null ? piece.Icon : null;
        }

        // ---------------- 注册 ----------------

        internal static bool EnsureRegistered(int typeId)
        {
            StormArmsPiece piece = Find(typeId);
            if (piece == null) return false;
            return RuntimeItemFallback.Ensure(typeId, piece.Key, LogPrefix, () => Source(piece), clone =>
            {
                if (piece.Shape == StormArmsShape.Small) ModeFItemConfigHelper.ClearInheritedUsage(clone);
                if (piece.Shape == StormArmsShape.Head || piece.Shape == StormArmsShape.Body)
                {
                    // 官方那件自带的修饰和变量不能跟过来
                    if (clone.Modifiers != null) clone.Modifiers.Clear();
                    clone.Variables.Clear();
                }
                if (piece.Shape == StormArmsShape.Melee) EquipmentFactory.RegisterMeleeWeapon(typeId);
                Apply(piece, clone);
                if (piece.Durability > 0f) clone.Durability = piece.Durability;   // 新出的一件是满的，不跟克隆源走
            }, Configure);
        }

        private static Item Source(StormArmsPiece piece)
        {
            return piece.Shape == StormArmsShape.Small ? RuntimeItemFallback.FindSmallItemSource() : ItemAssetsCollection.GetPrefab(piece.Source);
        }

        /// <summary>已发布的 prefab 和实例化出来的都走这里。</summary>
        internal static void Configure(Item item)
        {
            StormArmsPiece piece = item != null ? Find(item.TypeID) : null;
            if (piece == null) return;
            try { Apply(piece, item); }
            catch (Exception e) { Debug.LogError(LogPrefix + piece.NameCN + "没配好: " + e.Message); }
        }

        private static void Apply(StormArmsPiece piece, Item item)
        {
            item.DisplayNameRaw = piece.Key;
            item.name = piece.NameEN;
            item.Quality = piece.Quality;
            item.DisplayQuality = (DisplayQuality)piece.Quality;
            item.Value = piece.Value;
            item.MaxStackCount = piece.Shape == StormArmsShape.Small && piece.TypeId != BossRushItemIds.StormBell && piece.TypeId != BossRushItemIds.StormKite ? 9 : 1;
            if (item.StackCount <= 0) item.StackCount = 1;
            // 先写上限再写当前值：Durability 会被上限钳住
            item.MaxDurability = piece.Durability;
            if (piece.Durability > 0f && (item.Durability <= 0f || item.Durability > piece.Durability)) item.Durability = piece.Durability;
            ModeFItemConfigHelper.SetHiddenMember(item, "weight", piece.Weight);
            EquipmentHelper.AddTagToItem(item, "Special");
            if (piece.Shape == StormArmsShape.Small)
            {
                item.useSpriteForPickup = true;
                foreach (Renderer r in item.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                if (piece.TypeId == BossRushItemIds.StormBell) StormBellUsage.Attach(item);
                if (piece.TypeId == BossRushItemIds.StormKite) StormKiteUsage.Attach(item);
                return;
            }
            EquipmentHelper.AddRepairableTag(item);
            EquipmentHelper.SetItemConstant(item, "RepairLossRatio", 0.2f);
            bool bound;
            switch (piece.Shape)
            {
                case StormArmsShape.Head:
                    EquipmentHelper.AddTagToItem(item, "Helmat");
                    Wear(item, "HeadArmor", StormArmsRules.HelmLife, StormArmsRules.HelmPhysics);
                    bound = EquipmentFactory.TryBindLoadedEquipmentModel(item, piece.Model);
                    break;
                case StormArmsShape.Body:
                    EquipmentHelper.AddTagToItem(item, "Armor");
                    Wear(item, "BodyArmor", StormArmsRules.ArmorLife, StormArmsRules.ArmorPhysics);
                    bound = EquipmentFactory.TryBindLoadedEquipmentModel(item, piece.Model);
                    break;
                case StormArmsShape.Melee:
                    Sail(item);
                    bound = EquipmentFactory.TryBindLoadedMeleeModel(item, piece.Model, piece.Model);
                    break;
                default:
                    Gun(piece.TypeId, item);
                    bound = EquipmentFactory.TryBindLoadedGunModel(item, piece.Model);
                    break;
            }
            if (!bound) throw new InvalidOperationException("模型没载进来 " + piece.Model);
        }

        private static void Wear(Item item, string slot, float life, float physics)
        {
            EquipmentHelper.EnsureModifierOnItem(item, slot, ModifierType.Add, StormArmsRules.ArmorLevel, true);
            EquipmentHelper.EnsureModifierOnItem(item, "MaxHealth", ModifierType.Add, life, true);
            EquipmentHelper.EnsureModifierOnItem(item, "ElementFactor_Physics", ModifierType.Add, physics, true);
        }

        // ---------------- 数值（只改官方那把已有的属性） ----------------

        private static void Gun(int typeId, Item item)
        {
            ItemSetting_Gun gun = item.GetComponent<ItemSetting_Gun>();
            if (gun == null || item.Stats == null) throw new InvalidOperationException("克隆源不是枪");
            StatCollection s = item.Stats;
            Set(s, "ShotCount", 1f);
            Set(s, "ShotAngle", 0f);
            Set(s, "BurstCount", 1f);
            Set(s, "DamageFactorToZombie", 1f);
            if (typeId == BossRushItemIds.AnchorChainCannon)
            {
                gun.triggerMode = ItemSetting_Gun.TriggerModes.semi;
                gun.reloadMode = ItemSetting_Gun.ReloadModes.singleBullet;
                Fire(s, StormArmsRules.ChainDamage, StormArmsRules.ChainRate, StormArmsRules.ChainRounds, StormArmsRules.ChainReload, StormArmsRules.ChainSpeed, StormArmsRules.ChainLong, StormArmsRules.ChainPiercing);
                Set(s, "Penetrate", StormArmsRules.ChainThrough);
                Set(s, "DmgOverDistance", 1f);
                Set(s, "CritDamageFactor", 1.4f);
                Straight(s);
            }
            else if (typeId == BossRushItemIds.SpikeRepeater)
            {
                gun.triggerMode = ItemSetting_Gun.TriggerModes.semi;
                gun.reloadMode = ItemSetting_Gun.ReloadModes.fullMag;
                Fire(s, StormArmsRules.SpikeDamage, StormArmsRules.SpikeRate, StormArmsRules.SpikeRounds, StormArmsRules.SpikeReload, StormArmsRules.SpikeSpeed, StormArmsRules.SpikeReach, StormArmsRules.SpikePiercing);
                // 官方十字弩一发一上弦，连着打会越打越飘；连弩要稳
                Set(s, "ScatterFactor", 12f);
                Set(s, "ScatterFactorADS", 2.5f);
                Set(s, "MaxScatterADS", 0.7f);
                Set(s, "ScatterGrow", 0.2f);
                Set(s, "ScatterGrowADS", 0.2f);
            }
            else
            {
                gun.triggerMode = ItemSetting_Gun.TriggerModes.auto;
                gun.reloadMode = ItemSetting_Gun.ReloadModes.fullMag;
                Fire(s, StormArmsRules.MoonDamage, StormArmsRules.MoonRate, StormArmsRules.MoonRounds, StormArmsRules.MoonReload, StormArmsRules.MoonSpeed, StormArmsRules.MoonReach, StormArmsRules.MoonPiercing);
                Set(s, "CritDamageFactor", 1.6f);
            }
        }

        private static void Fire(StatCollection s, float damage, float rate, int rounds, float reload, float speed, float reach, float piercing)
        {
            Set(s, "Damage", damage);
            Set(s, "ShootSpeed", rate);
            Set(s, "Capacity", rounds);
            Set(s, "ReloadTime", reload);
            Set(s, "BulletSpeed", speed);
            Set(s, "BulletDistance", reach);
            Set(s, "ArmorPiercing", piercing);
        }

        /// <summary>霰弹枪底子散得厉害（腰射八十度），一条链子要指哪打哪：腰射四度，瞄准一度。</summary>
        private static void Straight(StatCollection s)
        {
            Set(s, "ScatterFactor", 4f);
            Set(s, "ScatterFactorADS", 1f);
            foreach (string key in new[] { "DefaultScatter", "DefaultScatterADS", "MaxScatter", "MaxScatterADS" }) Set(s, key, 1f);
        }

        private static void Sail(Item item)
        {
            if (item.Stats == null) throw new InvalidOperationException("克隆源没有属性");
            StatCollection s = item.Stats;
            Set(s, "Damage", StormArmsRules.SailDamage);
            Set(s, "AttackSpeed", StormArmsRules.SailRate);
            Set(s, "AttackRange", StormArmsRules.SailRange);
            Set(s, "ArmorPiercing", StormArmsRules.SailPiercing);
            Set(s, "StaminaCost", StormArmsRules.SailStamina);
            Set(s, "CritRate", 0.15f);
            Set(s, "CritDamageFactor", 1.6f);
            Set(s, "BleedChance", 0f);
            Set(s, "MoveSpeedMultiplier", 1f);
            Set(s, "DamageFactorToZombie", 1f);
            EquipmentHelper.ConfigureGemSlots(item, 2);
        }

        private static void Set(StatCollection stats, string key, float value)
        {
            Stat stat = stats.GetStat(key);
            if (stat != null) stat.BaseValue = value;
        }

        // ---------------- 文案 ----------------

        internal static void InjectLocalization()
        {
            for (int i = 0; i < Pieces.Length; i++)
            {
                StormArmsPiece p = Pieces[i];
                string name = L10n.T(p.NameCN, p.NameEN), desc = L10n.T(p.DescCN, p.DescEN);
                LocalizationHelper.InjectLocalization(p.Key, name);
                LocalizationHelper.InjectLocalization(p.Key + "_Desc", desc);
                LocalizationHelper.InjectLocalization("Item_" + p.TypeId, name);
                LocalizationHelper.InjectLocalization("Item_" + p.TypeId + "_Desc", desc);
            }
        }
    }
}
