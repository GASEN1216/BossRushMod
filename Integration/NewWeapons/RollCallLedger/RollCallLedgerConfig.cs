namespace BossRush
{
    /// <summary>点名册的玩法与文案单点；三人逐个记名，鼓励群战切换目标。</summary>
    public static class RollCallLedgerConfig
    {
        public const string BaseName = "RollCallLedger";
        public const string LogPrefix = "[RollCallLedger]";
        public const string DisplayNameCN = "教导主任的点名册";
        public const string DisplayNameEN = "Headmaster's Roll-Call Ledger";
        public const int TargetCount = 3;
        public const float WindowSeconds = 5f;
        public const float CooldownSeconds = 6f;
        public const float BonusBaseDamage = 20f;
        public const float BonusHitDamageRatio = 0.25f;
        public const int ItemQuality = 5;
        public const int ItemValue = 20000;
        public const float ItemWeight = 0.3f;

        // 每人以自己的点名一击结算，避免用轻弹点两人、重击第三人复制三份高伤。
        public const string DescriptionCN = "别只盯着一个，后排的也得点到。\n<color=#E99580>【全员到齐】</color>5 秒内用武器直接命中 3 名不同敌人，第三名到齐时对存活名单同时追伤：每人 20 + 点名那一击实际伤害的 25%（冷却 6 秒）。\n<color=#BBBBBB>来源：天空岛浮舟的航前杂货（好感 3 级）。基地不生效。</color>";
        public const string DescriptionEN = "The back row needs calling on, too.\n<color=#E99580>[All Present!]</color> Directly hit 3 different enemies within 5s; on the third, every surviving mark takes 20 + 25% of the hit that marked it as bonus physical damage (6s cooldown).\n<color=#BBBBBB>Source: Fuzhou's Departure Supplies on the Sky Islands (affinity Lv.3). Inactive in base.</color>";
    }
}
