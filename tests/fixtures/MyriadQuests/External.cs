// 委托表的旧配方依赖其他地图的物品配置。测试不生成旧物品，留独立的假编号供表初始化。
// 万间的任务号、奖励 ID、剧情数据和旧蓝图表仍直接链接生产代码。
namespace BossRush
{
    public static partial class BossRushItemIds
    {
        public const int DragonSeed = 500062, EmberSeed = 500063, PhantomSpore = 500064;
    }
    internal static class BarbedWirePackConfig { internal const int TYPE_ID = -1; }
    internal static class CalmingDropsConfig { internal const int TYPE_ID = -2; }
    internal static class DragonBreathConfig { internal const int WEAPON_TYPE_ID = -3; }
    internal static class DragonDescendantConfig { internal const int DRAGON_ARMOR_TYPE_ID = -4, DRAGON_HELM_TYPE_ID = -5; }
    internal static class DragonKingBossGunConfig { internal const int WeaponTypeId = -6; }
    internal static class DragonKingConfig { internal const int DRAGON_KING_ARMOR_TYPE_ID = -7, DRAGON_KING_HELM_TYPE_ID = -8, FEN_HUANG_HALBERD_TYPE_ID = -9; }
    internal static class EmergencyRepairSprayConfig { internal const int TYPE_ID = -10; }
    internal static class FlightConfig { internal const int TotemTypeIdBase = -11; }
    internal static class FoldableCoverPackConfig { internal const int TYPE_ID = -12; }
    internal static class FrostmourneIds { internal const int WeaponTypeId = -13; }
    internal static class FrostThunderSetConfig { internal const int FROST_ARMOR_ID = -14, FROST_HELMET_ID = -15, THUNDER_ARMOR_ID = -16, THUNDER_HELMET_ID = -17; }
    internal static class PhantomWitchScytheIds { internal const int WeaponTypeId = -18; }
    internal static class ReinforcedRoadblockPackConfig { internal const int TYPE_ID = -19; }
    internal static class ReverseScaleConfig { internal const int TotemTypeId = -20; }
    internal static class LastShiftStory { internal const int NoteCount = 1; }
    internal static class TidegateStory { internal const int PageCount = 4; }
    internal static class SkyIslandItemRules
    {
        internal static string NameCn(int id) { return id.ToString(); }
        internal static string NameEn(int id) { return id.ToString(); }
    }
}

namespace Duckov
{
    internal sealed class EXPManager
    {
        internal static EXPManager Instance;
        internal long GenerateSaveData() { return 15L; }
    }
}

namespace Duckov.Economy
{
    internal sealed class EconomyManager
    {
        internal static EconomyManager Instance;
        internal struct SaveData { }
        internal SaveData GenerateSaveData() { return new SaveData(); }
    }
}
