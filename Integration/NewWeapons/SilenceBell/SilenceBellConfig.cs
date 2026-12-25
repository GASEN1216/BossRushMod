namespace BossRush
{
    /// <summary>
    /// 止语钟罩（500220，玩家许愿第 10 项「自充能护盾」）的数值、来路与双语说明。
    /// 回充式护罩：先于血量吃敌人的伤害，挨打后停一会儿再回；无声钟守好感 5 级、30 枚随身贝壳兑换。
    /// </summary>
    public static class SilenceBellConfig
    {
        public const string BaseName = "SilenceBell";
        public const string LogPrefix = "[SilenceBell]";
        public const string DisplayNameCN = "止语钟罩";
        public const string DisplayNameEN = "Hushbell Ward";

        /// <summary>护罩上限。约等于普通敌人四五发步枪弹，扛一轮突然开火，不扛正面硬拼。</summary>
        public const float Capacity = 80f;
        /// <summary>最后一次挨打后多久开始回充。</summary>
        public const float RechargeDelaySeconds = 5f;
        /// <summary>被打碎后至少多久才开始回充（期间再挨打仍按上面的 5 秒顺延）。</summary>
        public const float BrokenDelaySeconds = 9f;
        public const float RechargePerSecond = 20f;
        /// <summary>单帧最多回充多少秒：卡顿后的长帧不一次补满。</summary>
        public const float MaxTickSeconds = 0.25f;

        public const int ItemQuality = 5;
        public const int ItemValue = 18000;
        public const float ItemWeight = 0.4f;

        internal const string VendorNpcId = ReloadMetronomeConfig.VendorNpcId;
        internal const int ShellCost = 30;

        // 头顶护罩条：官方血条锚在头盔挂点上方 0.5 米，这条再高 0.35 米，压在血条上沿。
        internal const float HudHeadClearance = 0.85f;
        /// <summary>回满后护罩条停留多久再淡出；没挨打时头顶不常驻一条。</summary>
        internal const float HudLingerSeconds = 1.2f;
        /// <summary>连续中弹时钟鸣最短间隔，冲锋枪扫过来不连成一片。</summary>
        internal const float HumIntervalSeconds = 0.35f;

        public const string DescriptionCN = "钟守在铜牌上写：它不出声，替你挨打时才响。\n<color=#E0B46A>【止语】</color>周身罩一层 80 点铜钟护罩，先于血量挡敌方直伤与爆炸（持续伤害不算）。\n<color=#FFE4AC>【余响】</color>停火 5 秒后每秒回 20 点；被打碎则静 9 秒再回。卸下保留余量，死亡或切图满罩。\n<color=#BBBBBB>来源：天空岛无声钟守好感 5 级，30 枚随身贝壳兑换。基地不生效。</color>";
        public const string DescriptionEN = "The Bell Keeper scratched on the brass plate: It stays silent. It only rings when it takes a hit for you.\n<color=#E0B46A>[Hush]</color> Wraps you in an 80-point bronze ward that absorbs enemy hits and blasts before your health (not DoT).\n<color=#FFE4AC>[Echo]</color> Refills 20/s after 5s out of hits; 9s if shattered. Unequipping keeps charge; death or travel refills it.\n<color=#BBBBBB>Source: Bell Keeper on the Sky Islands at affinity Lv.5 for 30 seashells. Inactive in base.</color>";
    }
}
