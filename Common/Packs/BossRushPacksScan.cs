// ============================================================================
// BossRushPacksScan.cs - 读官方 Mod 列表（BossRushPacks.ScanInstalledMods 的实现）
// ============================================================================
// 官方 ModManager.ScanAndActivateMods 先 Rescan 填满 modInfos（本地 Mods 与创意工坊条目都在里面），
// 再逐个激活，所以核心 Awake 时名单已经完整，与包在核心之前还是之后激活无关。
// 勾选状态就是官方存的 ModActive_<name>（SavesSystem 全局存档，默认 false）。
// 单列一个文件：BossRushPacks.cs 不引用游戏类型，夹具可以只编它。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Modding;
using Saves;

namespace BossRush
{
    internal static partial class BossRushPacks
    {
        static partial void ScanInstalledMods(List<BossRushInstalledMod> into)
        {
            List<ModInfo> infos;
            try { infos = ModManager.modInfos; }
            catch (Exception) { return; }
            if (infos == null) return;
            for (int i = 0; i < infos.Count; i++)
            {
                ModInfo info = infos[i];
                string name = info.name;
                if (string.IsNullOrEmpty(name)) continue;
                if (!string.Equals(name, CoreInfoName, StringComparison.Ordinal)
                    && !name.StartsWith(PackInfoPrefix, StringComparison.Ordinal)) continue;
                bool ticked = false;
                try { ticked = info.dllFound && SavesSystem.LoadGlobal<bool>("ModActive_" + name, false); }
                catch (Exception) { ticked = false; }
                into.Add(new BossRushInstalledMod { Name = name, Directory = info.path, Ticked = ticked });
            }
        }

        /// <summary>官方 Mod 列表里本 Mod 相关的目录快照（提示用；不改变本次进程的判定）。</summary>
        internal static List<BossRushInstalledMod> SnapshotInstalledMods()
        {
            List<BossRushInstalledMod> result = new List<BossRushInstalledMod>();
            ScanInstalledMods(result);
            return result;
        }
    }
}
