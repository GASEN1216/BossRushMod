// ============================================================================
// BirthdayRuntimeModule.cs - 12 月生日活动的 owner（AGENTS.md §4.15）
// ============================================================================
// 只持有 OnAwake 传进来的宿主引用，给随机传送药剂判断当前在哪个模式里（不走宿主的全局单例）。
// 没有订阅、没有每帧逻辑；日子与礼包内容在 BirthdayCalendar，礼包发放沿用 IntegrationRuntimeModule 的生日蛋糕流程。
// ============================================================================

namespace BossRush
{
    [BossRushPack(BossRushPackIds.Companions)]
    internal sealed class BirthdayRuntimeModule : BossRushRuntimeModuleBase
    {
        internal static BirthdayRuntimeModule Current { get; private set; }

        public override string ModuleName { get { return "Birthday"; } }

        /// <summary>宿主；模块销毁后为 null。</summary>
        internal ModBehaviour Owner { get; private set; }

        public override void OnAwake(ModBehaviour owner)
        {
            Owner = owner;
            Current = this;
        }

        public override void OnDestroy()
        {
            Owner = null;
            if (Current == this) Current = null;
#if BOSSRUSH_DEV
            BirthdayCalendar.DevForceFestival = false;
#endif
        }
    }
}
