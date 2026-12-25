namespace BossRush
{
    /// <summary>空仓地雷盒：把打空弹匣的时机变成一次撤退布雷机会。</summary>
    public static class EmptyMagazineMineConfig
    {
        public const string BaseName = "EmptyMagazineMine";
        public const string LogPrefix = "[EmptyMagazineMine]";
        public const string DisplayNameCN = "空仓地雷盒";
        public const string DisplayNameEN = "Empty-Mag Mine Box";
        public const string DescriptionCN = "把最后一发留给敌人，把空弹匣也留给敌人。\n<color=#FFB25B>【空仓礼物】</color>同一轮装填开火至少 6 次后打空弹匣，在脚下留雷：1.5 秒后炸开，对 4 米内无遮挡敌人造成 160 点物理伤害，不伤友方（冷却 6 秒）。\n<color=#BBBBBB>来源：炸弹狂人随身物件，野外亦有几率缴获。基地不生效。</color>";
        public const string DescriptionEN = "Save the last round for your enemy. Leave them the empty magazine, too.\n<color=#FFB25B>[Parting Gift]</color> Fire at least 6 shots in one mag, then empty it to drop a mine at your feet: blasts 160 physical damage in 4m after 1.5s, line of sight, no friendly fire (6s cooldown).\n<color=#BBBBBB>Source: carried by Mad Bomber or found in field encounters. Inactive in base.</color>";

        // 一轮至少六次真实开火，限制低容量枪反复换弹；弹丸数不算开火次数。
        public const int MinimumShots = 6;
        public const float CooldownSeconds = 6f;
        public const float FuseSeconds = 1.5f;
        public const float BlastRadius = 4f;
        public const float BlastDamage = 160f;
        public const int ItemQuality = 5;
        public const float ItemWeight = 0.5f;
    }
}
