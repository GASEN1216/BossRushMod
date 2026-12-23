// ============================================================================
// ZhurongConfig.cs - 祝融喷火器（500221，捐赠物品）的数值、弹种档、来路与双语说明
// ============================================================================
// 构想来自捐赠者（见 Integration/Items/DonorItems.cs）：
//   - 小能量弹（官方 650，口径 PWS）与大型能量弹（官方 918，口径 PWL）都能装，强化小能量弹（1162）按小能量弹算；
//   - 两种弹每股火伤害、穿甲相同（都按小能量弹的弹药系数），区别在每发喷几股火与射程；
//   - 腰射是大面积短射程，瞄准收成小面积长射程（官方 ShotAngle 在瞄准时减半，射程倍数由本模块补）；
//   - 几股火在扇面里等距排开，每股再在自己那一格里随机摆动，连续喷火时整片扇面都烧得到，和画面一致。
// 「每发喷几股」就是官方 ShotCount：官方把一发的伤害平分到每股上，本模块在每股火初始化前改回「每股都是完整伤害」，
// 所以面板上的「伤害」就是每股火的伤害。
// 来路：击败龙皇后，小明的任务 590218「龙鳞里的火」交一枚逆鳞，换枪和蓝图（ZhurongMingQuest）；
// 蓝图在工作台登记后可自制，配方与小明的补货见 ZhurongBlueprint。
// ============================================================================

namespace BossRush
{
    /// <summary>祝融喷火器的一档弹种参数。</summary>
    internal struct ZhurongAmmoProfile
    {
        /// <summary>每发喷几股火（官方 ShotCount）。</summary>
        public int Streams;
        /// <summary>腰射射程（米）。瞄准时再乘 <see cref="ZhurongConfig.AdsRangeMultiplier"/>。</summary>
        public float Range;
        /// <summary>火焰特效：true 为大型能量弹的熔金烈焰，false 为小能量弹的朱砂火舌。</summary>
        public bool Molten;

        public ZhurongAmmoProfile(int streams, float range, bool molten)
        {
            Streams = streams;
            Range = range;
            Molten = molten;
        }
    }

    /// <summary>祝融喷火器的常量。</summary>
    public static class ZhurongConfig
    {
        public const int TypeId = BossRushItemIds.ZhurongFlamethrower;
        /// <summary>EquipmentFactory 命名规则的基名：包里是 Zhurong_Gun_Item 与 Zhurong_Gun_Model。</summary>
        public const string BaseName = "Zhurong_Gun";
        public const string BundleName = "zhurong_equipment";
        public const string LogPrefix = "[Zhurong]";
        public const string NameKey = "BossRush_Zhurong";
        public const string DisplayNameCN = "祝融喷火器";
        public const string DisplayNameEN = "Zhurong Flamethrower";

        public const int ItemQuality = 6;
        public const int ItemValue = 36000;
        public const float ItemWeight = 3.2f;
        public const float MaxDurability = 200f;
        public const float RepairLossRatio = 0.2f;

        // ---------------- 弹种 ----------------
        /// <summary>官方小能量弹。</summary>
        public const int SmallCellTypeId = 650;
        /// <summary>官方强化小能量弹（穿甲更高）。</summary>
        public const int EnhancedSmallCellTypeId = 1162;
        /// <summary>官方大型能量弹。</summary>
        public const int LargeCellTypeId = 918;
        public const string SmallCaliber = "PWS";
        public const string LargeCaliber = "PWL";

        internal static readonly ZhurongAmmoProfile SmallProfile = new ZhurongAmmoProfile(3, 7f, false);
        internal static readonly ZhurongAmmoProfile LargeProfile = new ZhurongAmmoProfile(5, 10f, true);

        /// <summary>瞄准时射程倍数（官方 ShotAngle 已在瞄准时减半，面积自然收窄）。</summary>
        public const float AdsRangeMultiplier = 1.45f;

        /// <summary>
        /// 每股火的伤害（面板「伤害」）。2026-11-29 由 8 调到 10（当时火流有缝、过半射程减半，贴脸还不如 AK-47）；
        /// 2026-11-30 owner 要求弹匣不动、秒伤和龙息（23 × 每秒 13 = 299）差不多或稍强，调到 7：
        /// 大型能量弹瞄准贴近 Boss（5 米内五股全中）每秒 5 × 7 × 9 = 315，小能量弹 189；距离拉远打中的股数变少，
        /// 普通敌人 5 / 7 米约 210 / 155。弹匣 45 发连喷 5 秒，算上换弹的持续秒伤（约 187）仍高于龙息，靠只有十来米射程抵。
        /// 2026-12-22 owner 要求加强、近处要最疼：近处调到 9（贴近 Boss 每秒 405），后半段降到 9 × 0.6 = 5.4，比原来的 7 低。
        /// </summary>
        public const float DamagePerStream = 9f;
        /// <summary>
        /// 超出一半射程后的伤害系数（官方 DmgOverDistance；枪上没有这条属性时官方按 0.5 结算）。
        /// 这条能重铸，最多到基础值的 1.5 倍：基础值写 1 时洗满是 1.5，越远越疼（2026-12-22 owner 反馈）。
        /// 0.6 洗满 0.9，远处始终低于近处；以前洗到 1.5 的旧枪读档时按同一上限夹回 0.9。
        /// </summary>
        public const float FarDamageFactor = 0.6f;
        /// <summary>
        /// 对丧尸的伤害倍率（官方 DamageFactorToZombie）。枪上没有这条属性时官方按 0 结算：2026-12-22 之前一直漏写，
        /// 火打在丧尸身上直接伤害全是 0，只有点燃在掉血。不在面板上显示，也就不进重铸池。
        /// </summary>
        public const float ZombieDamageFactor = 1.5f;
        public const float ShotsPerSecond = 9f;
        public const int Capacity = 45;
        public const float ReloadSeconds = 3.4f;
        /// <summary>腰射扇面总角度（度）：画面上火铺开的范围，也是判定实际烧得到的范围；瞄准时官方减半。</summary>
        public const float HipSprayAngle = 34f;
        /// <summary>
        /// 每股火在自己那一格里的随机摆动（度，官方逐发散布，左右各一半）。官方把几股火等距排在 ShotAngle 里，
        /// 不摆动时股与股之间是固定的缝（小能量弹 7 米处约 2 米），站在缝里的敌人烧不到，画面上却是满的。
        /// 取 12°：小能量弹三股各管 12°，连起来正好铺满 34°；大型能量弹五股互相重叠。
        /// </summary>
        public const float HipStreamJitter = 12f;
        /// <summary>官方 ShotAngle 只排每股的中心线：中心线扇面 + 摆动 = 画面扇面。</summary>
        public const float HipStreamSpan = HipSprayAngle - HipStreamJitter;
        /// <summary>腰射 / 瞄准的散布倍数（官方 ScatterFactor / ScatterFactorADS，面板上显示）。</summary>
        public const float HipScatterFactor = 6f;
        public const float AdsScatterFactor = 3f;
        /// <summary>官方散布值 = 散布基础值 × 散布倍数。基础值的默认与上限取同一个数，连续喷火时摆动幅度不涨不落。</summary>
        public const float HipScatterBase = HipStreamJitter / HipScatterFactor;
        /// <summary>瞄准时扇面减半，摆动也减半，覆盖范围仍是画面扇面的一半。</summary>
        public const float AdsScatterBase = HipStreamJitter * 0.5f / AdsScatterFactor;
        /// <summary>火焰飞行速度（米/秒）。慢一些，火舌看得见在往前推。</summary>
        public const float FlameSpeed = 24f;
        /// <summary>每股火最多再穿过几个敌人。2026-12-22 由 2 调到 4：尸群是一排排压过来的。</summary>
        public const float Penetrate = 4f;
        /// <summary>命中点燃几率（官方 BuffChance，借官方燃烧弹的燃烧效果）。</summary>
        public const float IgniteChance = 0.35f;

        /// <summary>官方带火 AK-47：燃烧效果与燃烧弹从它身上借。</summary>
        internal const int FireAk47TypeId = 862;

        internal static ZhurongAmmoProfile ProfileFor(int bulletTypeId)
        {
            return bulletTypeId == LargeCellTypeId ? LargeProfile : SmallProfile;
        }

        internal static bool IsAcceptedCaliber(string caliber)
        {
            return string.Equals(caliber, SmallCaliber, System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(caliber, LargeCaliber, System.StringComparison.OrdinalIgnoreCase);
        }

        public static string DescriptionCN
        {
            get
            {
                return DonorItems.WithTagCN(
                    "小明照着画了好几年的图纸做的，火芯是一枚龙皇的逆鳞。" +
                    "\n<color=#E8A25A>【双芯】</color>小能量弹和大型能量弹都能装，强化小能量弹也行。小能量弹每发喷 " + SmallProfile.Streams +
                    " 股火、射程 " + SmallProfile.Range.ToString("0") + " 米；大型能量弹每发喷 " + LargeProfile.Streams + " 股、射程 " +
                    LargeProfile.Range.ToString("0") + " 米。每股火伤害相同，能再穿过 " + Penetrate.ToString("0") + " 个敌人。" +
                    "\n<color=#F0C27A>【收束】</color>腰射时火舌铺开，贴脸烧一片；瞄准时收成一道，射程远 " +
                    ((AdsRangeMultiplier - 1f) * 100f).ToString("0") + "%。离得越近烧得越疼，过了一半射程火就弱了。" +
                    "\n<color=#E0705A>【焚尸】</color>对丧尸伤害高 " + ((ZombieDamageFactor - 1f) * 100f).ToString("0") + "%。" +
                    "\n<color=#D9785B>【余烬】</color>火属性，每股火有 " + (IgniteChance * 100f).ToString("0") + "% 几率点燃。" +
                    "\n<color=#BBBBBB>来源：击败龙皇后，小明的任务「龙鳞里的火」，交一枚逆鳞换枪和蓝图；蓝图在工作台登记后可以自己做。</color>");
            }
        }

        public static string DescriptionEN
        {
            get
            {
                return DonorItems.WithTagEN(
                    "Xiaoming built it from plans he had been drawing for years. The fuel core is a reverse scale from the Dragon Lord." +
                    "\n<color=#E8A25A>[Twin Cells]</color> Takes small energy cells and large energy cells; enhanced small cells work too. Small cells spray " +
                    SmallProfile.Streams + " streams per shot out to " + SmallProfile.Range.ToString("0") + " m; large cells spray " + LargeProfile.Streams +
                    " streams out to " + LargeProfile.Range.ToString("0") + " m. Every stream deals the same damage and can pass through " +
                    Penetrate.ToString("0") + " more enemies." +
                    "\n<color=#F0C27A>[Focus]</color> From the hip the flames fan out and burn everything up close; aimed, they narrow into one jet that reaches " +
                    ((AdsRangeMultiplier - 1f) * 100f).ToString("0") + "% farther. It burns hottest up close and weakens past half its range." +
                    "\n<color=#E0705A>[Pyre]</color> Deals " + ((ZombieDamageFactor - 1f) * 100f).ToString("0") + "% more damage to zombies." +
                    "\n<color=#D9785B>[Embers]</color> Fire damage. Each stream has a " + (IgniteChance * 100f).ToString("0") + "% chance to set the target alight." +
                    "\n<color=#BBBBBB>Source: after you defeat the Dragon Lord, Xiaoming's quest \"Fire in the Scale\" trades a Reverse Scale " +
                    "for the gun and its blueprint. Register the blueprint at the workbench to build more.</color>");
            }
        }
    }
}
