// ============================================================================
// BossRushPackOptions.cs - ModConfig 选项按包注册（拆分版）
// ============================================================================
// Config/ 下所有 AddBoolDropdownList / AddInputWithSlider / AddDropdownList 的反射调用都经 Add：
// 参数第二位是键名，键所在包没生效就不注册（玩家看不到没订阅内容的旋钮）。合集版照常全部注册。
// 归属表在 BossRushPackOwnership 的 OptionOwners（PackManifestGuard 守卫与 packs.json 一致）。
// ============================================================================

using System.Reflection;

namespace BossRush
{
    internal static class BossRushPackOptions
    {
        /// <summary>注册一条 ModConfig 选项；method 为空或键所在包没生效时不注册，返回 false。</summary>
        internal static bool Add(MethodInfo method, object[] args)
        {
            if (method == null || args == null || args.Length < 2) return false;
            if (BossRushPacks.IsSplitEdition && !BossRushPacks.IsOn(BossRushPacks.PackOfOption(args[1] as string))) return false;
            method.Invoke(null, args);
            return true;
        }
    }
}
