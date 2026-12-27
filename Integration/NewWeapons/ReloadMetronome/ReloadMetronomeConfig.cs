namespace BossRush
{
    internal static class ReloadMetronomeConfig
    {
        internal const string VendorNpcId = "sky_bellkeeper";
        internal const int ShopUnlockLevel = 5;
        internal const int ShopStock = 1;
        internal const int ShellCost = 20;
        internal const string BaseName = "ReloadMetronome";
        internal const string NameCN = "钟守节拍器";
        internal const string NameEN = "Bell Keeper's Metronome";
        internal const string DescriptionCN = "铜牌上刻着：装填有时，开火有节。\n<color=#FFB25B>【合拍装填】</color>整匣换弹（满 0.75 秒）时准星下出现节拍条，白针进金窗再按换弹直接装满。每轮一次，按歪按原速，不罚。\n<color=#BBBBBB>来源：急速团长旧物；或天空岛无声钟守好感 5 级以 20 枚随身贝壳换得（基地可练）。</color>";
        internal const string DescriptionEN = "The brass plate reads: A time to reload, a beat to fire.\n<color=#FFB25B>[On Beat]</color> Magazine reloads (0.75s+) show a bar below the crosshair; tap reload inside the gold window to finish early. One try per reload, zero penalty for missing.\n<color=#BBBBBB>Source: carried by Speedy, or Silent Bell Keeper at affinity Lv.5 for 20 seashells (works in base).</color>";

        // 固定在约六成处，窗口按秒限宽；长装填不能随时按，短装填也保留反应余地。
        internal const float MinimumReloadSeconds = 0.75f;
        internal const float WindowCenter = 0.62f;
        internal const float WindowFraction = 0.15f;
        internal const float MinimumWindowSeconds = 0.16f;
        internal const float MaximumWindowSeconds = 0.30f;
    }
}
