namespace BossRush
{
    /// <summary>甩锅许可证的数值与双语说明；炸弹跟随携带者的直接攻击转移。</summary>
    public static class PassTheBombConfig
    {
        public const string BaseName = "PassTheBomb";
        public const string LogPrefix = "[PassTheBomb]";
        public const string DisplayNameCN = "甩锅许可证";
        public const string DisplayNameEN = "License to Pass the Buck";
        public const float FuseSeconds = 5f;
        public const float CooldownSeconds = 12f;
        public const float BlastRadius = 3f;
        public const float BlastDamage = 160f;
        public const float PlayerBlastDamage = 40f;
        public const int ItemQuality = 5;
        public const float ItemWeight = 0.3f;
        public const int ItemValue = 18000;

        public const string DescriptionCN = "本证只管转交，不管谁签收。\n<color=#FFB25B>【这锅归你】</color>直接命中敌人后挂一颗 5 秒炸弹；携带者下次直接打中别人就把炸弹转过去，不重置倒计时（也能甩回你头上）。\n<color=#FFF1CE>【谁拿谁负责】</color>炸开伤 3 米内无遮挡敌人 160 点、玩家 40 点物理伤害（冷却 12 秒，同时一颗）。\n<color=#BBBBBB>来源：天空岛浮舟的航前杂货（好感 3 级）。基地不生效。</color>";
        public const string DescriptionEN = "This license authorizes forwarding, not accepting responsibility.\n<color=#FFB25B>[Your Problem Now]</color> Direct hits plant a 5s bomb. Whoever holds it passes it on their next direct hit without resetting the fuse—yourself included.\n<color=#FFF1CE>[Handle with Care]</color> Blasts enemies in 3m line of sight for 160 physical damage (40 to you; 12s cooldown, one active).\n<color=#BBBBBB>Source: Fuzhou's Departure Supplies on the Sky Islands (affinity Lv.3). Inactive in base.</color>";
    }
}
