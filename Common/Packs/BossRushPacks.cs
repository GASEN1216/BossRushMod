// ============================================================================
// BossRushPacks.cs - 创意工坊拆分版的包判定、类型门控与资源寻址（唯一入口）
// ============================================================================
// 两种布局（方案见 docs/design/workshop-split/README.md）：
//   - 合集（老条目、日常开发部署）：Mod 根目录**没有** edition.json。全部内容生效，AssetPath 与
//     Path.Combine(GetModPath(), ...) 逐字相同，不扫描任何别的 Mod，行为与拆分前完全一致。
//   - 拆分版核心：根目录有 edition.json 且 "edition": "core"。内容包是独立的工坊条目
//     BossRushPack_<Name>，带空壳 DLL、pack.json（包 id 与资源版本）和本包资源（保持原相对路径）。
// 包是否生效照官方规则：官方 ModManager 扫到了它，并且玩家在 Mod 列表里勾选了（ModActive_<name>）。
// 再加两条：pack.json 的资源版本不低于核心要求，硬依赖的包也都生效。判定在第一次查询时做一次，
// 本次游戏进程内不变；中途改勾选，重启后生效（BossRushPacksRuntimeModule 负责提示）。
//
// 规则（PackManifestGuard 守卫）：
//   1. 包表 Definitions 与 architecture/packs.json 逐项一致。
//   2. 运行时模块与 Harmony 补丁类：放在非核心包目录里的，必须标 [BossRushPack] 或 [BossRushAlwaysOn]；
//      [BossRushPack] 只能写所在模块的包。未生效包的模块不回调，补丁类不安装（IsTypeEnabled）。
//      物品行为、多包共用的框架标 [BossRushAlwaysOn]，写明理由：物品始终登记，行为跟着物品走。
//   3. 进包的资源（packs.json 的 packAssets）只经 AssetPath 取路径：提到这些资源的文件不得直接调 GetModPath()。
//   4. 探测官方 Mod 列表的代码在 BossRushPacksScan.cs（partial 方法实现）；本文件不引用游戏类型，
//      夹具可以直接编本文件，不编扫描文件时 ScanInstalledMods 调用被编译器整个去掉。
//   5. 包 id 常量与两个标签在 BossRushPackAttributes.cs：只编带标签的源码时（多数夹具）只要那一份。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BossRush
{
    /// <summary>一个工坊条目的静态定义。HardDeps 不含核心（核心恒在）。</summary>
    internal sealed class BossRushPackDefinition
    {
        internal readonly string Id;
        internal readonly string InfoName;
        internal readonly string NameCN;
        internal readonly string NameEN;
        internal readonly int MinAssetVersion;
        internal readonly string[] HardDeps;

        internal BossRushPackDefinition(string id, string infoName, string nameCN, string nameEN, int minAssetVersion, params string[] hardDeps)
        {
            Id = id;
            InfoName = infoName;
            NameCN = nameCN;
            NameEN = nameEN;
            MinAssetVersion = minAssetVersion;
            HardDeps = hardDeps ?? new string[0];
        }
    }

    /// <summary>官方 Mod 列表里与本 Mod 相关的一个目录（核心 / 合集 / 内容包）。</summary>
    internal sealed class BossRushInstalledMod
    {
        internal string Name;
        internal string Directory;
        internal bool Ticked;
    }

    internal static partial class BossRushPacks
    {
        internal const string CoreInfoName = "BossRush";
        internal const string PackInfoPrefix = "BossRushPack_";
        internal const string EditionFileName = "edition.json";
        internal const string PackFileName = "pack.json";

        internal static readonly BossRushPackDefinition[] Definitions =
        {
            new BossRushPackDefinition(BossRushPackIds.Arena, "BossRushPack_Arena", "异象 · 竞技场", "Anomaly · Arena", 1),
            new BossRushPackDefinition(BossRushPackIds.Challenge, "BossRushPack_Challenge", "异象 · 挑战模式", "Anomaly · Challenge Modes", 1, BossRushPackIds.Arena),
            new BossRushPackDefinition(BossRushPackIds.Zombie, "BossRushPack_Zombie", "异象 · 末日丧尸", "Anomaly · Zombie Mode", 1),
            new BossRushPackDefinition(BossRushPackIds.Campaign, "BossRushPack_Campaign", "异象 · 鸭王征程", "Anomaly · Duck King Campaign", 1, BossRushPackIds.Arena),
            new BossRushPackDefinition(BossRushPackIds.Companions, "BossRushPack_Companions", "异象 · 基地伙伴", "Anomaly · Base Companions", 1),
            new BossRushPackDefinition(BossRushPackIds.DailyReport, "BossRushPack_DailyReport", "异象 · 鸭科夫日报", "Anomaly · The Duckov Daily", 1),
            new BossRushPackDefinition(BossRushPackIds.WishFountain, "BossRushPack_WishFountain", "异象 · 星愿许愿台", "Anomaly · StarWish Fountain", 1),
            new BossRushPackDefinition(BossRushPackIds.PetNest, "BossRushPack_PetNest", "异象 · 遗种巢", "Anomaly · Relic Nest", 1),
            new BossRushPackDefinition(BossRushPackIds.Collectibles, "BossRushPack_Collectibles", "异象 · 收藏册", "Anomaly · Collectibles & Album", 1),
            new BossRushPackDefinition(BossRushPackIds.FieldAdventures, "BossRushPack_FieldAdventures", "异象 · 野外趣事", "Anomaly · Field Adventures", 1),
            new BossRushPackDefinition(BossRushPackIds.DeathWraith, "BossRushPack_DeathWraith", "异象 · 死亡亡魂", "Anomaly · Death Wraith", 1),
            new BossRushPackDefinition(BossRushPackIds.RaidTiers, "BossRushPack_RaidTiers", "异象 · 险境档位", "Anomaly · Map Raid Tiers", 1),
            new BossRushPackDefinition(BossRushPackIds.Bestiary, "BossRushPack_Bestiary", "异象 · 百兽志", "Anomaly · Duckov Bestiary", 3),
            new BossRushPackDefinition(BossRushPackIds.SkyIsland, "BossRushPack_SkyIsland", "异象 · 天空岛", "Anomaly · Sky Islands", 3),
            new BossRushPackDefinition(BossRushPackIds.Tidegate, "BossRushPack_Tidegate", "异象 · 潮闸镇", "Anomaly · Tidegate", 3),
            new BossRushPackDefinition(BossRushPackIds.LastShift, "BossRushPack_LastShift", "异象 · 末班编组站", "Anomaly · Last Shift Yard", 3),
            new BossRushPackDefinition(BossRushPackIds.Moonwatch, "BossRushPack_Moonwatch", "异象 · 望月川", "Anomaly · Moonwatch Vale", 4),
            new BossRushPackDefinition(BossRushPackIds.Myriad, "BossRushPack_Myriad", "异象 · 万间", "Anomaly · The Myriad", 1),
        };

        private static readonly Regex EditionField = new Regex("\"edition\"\\s*:\\s*\"([A-Za-z-]+)\"");
        private static readonly Regex IdField = new Regex("\"id\"\\s*:\\s*\"([a-z-]+)\"");
        private static readonly Regex VersionField = new Regex("\"assetVersion\"\\s*:\\s*([0-9]+)");

        private static bool resolved;
        private static bool split;
        private static string[] activeDirectories = new string[0];
        private static readonly List<string> outdated = new List<string>();
        private static readonly List<string> missingDependency = new List<string>();
        // 拆分版里「相对路径 → 实际所在目录的绝对路径」；路径在一次游戏进程内不变。
        private static readonly Dictionary<string, string> resolvedPathCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>官方 Mod 列表里本 Mod 相关的目录（实现在 BossRushPacksScan.cs）。</summary>
        static partial void ScanInstalledMods(List<BossRushInstalledMod> into);

        /// <summary>是否拆分版核心。合集恒为 false。</summary>
        internal static bool IsSplitEdition { get { EnsureResolved(); return split; } }

        /// <summary>资源版本不够、按未装处理的包 id。</summary>
        internal static IList<string> OutdatedPacks { get { EnsureResolved(); return outdated.AsReadOnly(); } }

        /// <summary>勾选了、但硬依赖的包没生效的包 id。</summary>
        internal static IList<string> PacksMissingDependency { get { EnsureResolved(); return missingDependency.AsReadOnly(); } }

        internal static BossRushPackDefinition Find(string packId)
        {
            int index = IndexOf(packId);
            return index < 0 ? null : Definitions[index];
        }

        internal static bool IsOn(string packId)
        {
            // 空 id 当核心：表里没登记归属的内容（官方 Boss、核心物品）一律视为可用
            if (string.IsNullOrEmpty(packId) || string.Equals(packId, BossRushPackIds.Core, StringComparison.Ordinal)) return true;
            EnsureResolved();
            if (!split) return true;
            int index = IndexOf(packId);
            return index >= 0 && activeDirectories[index] != null;
        }

        /// <summary>交集内容：涉及的包全部生效才出现。</summary>
        internal static bool AllOn(params string[] packIds)
        {
            if (packIds == null) return true;
            for (int i = 0; i < packIds.Length; i++)
                if (!IsOn(packIds[i])) return false;
            return true;
        }

        /// <summary>
        /// 运行时模块 / Harmony 补丁类在本布局下是否运行：从类型本身往外层类型找第一个包标签。
        /// 合集恒为 true，不读特性。
        /// </summary>
        internal static bool IsTypeEnabled(Type type)
        {
            EnsureResolved();
            if (!split) return true;
            for (Type current = type; current != null; current = current.DeclaringType)
            {
                object[] packs = current.GetCustomAttributes(typeof(BossRushPackAttribute), false);
                if (packs.Length > 0) return IsOn(((BossRushPackAttribute)packs[0]).PackId);
                if (current.GetCustomAttributes(typeof(BossRushAlwaysOnAttribute), false).Length > 0) return true;
            }
            return true;
        }

        /// <summary>
        /// Mod 资源的绝对路径。parts 与原来 Path.Combine(GetModPath(), parts...) 的后半段相同。
        /// 合集：逐字等于 Path.Combine(GetModPath(), parts...)。拆分版：核心目录里有就用核心的，
        /// 否则用第一个含它的已生效包目录；都没有时仍返回核心路径（调用方的 File.Exists 照旧判为缺失）。
        /// Mod 根目录取不到时返回 null。
        /// </summary>
        internal static string AssetPath(params string[] parts)
        {
            return AssetPathUnder(ModBehaviour.GetModPath(), parts);
        }

        /// <summary>同 AssetPath，但 Mod 根目录由调用方给（场景租约的老接口传进来的 modDirectory）。</summary>
        internal static string AssetPathUnder(string root, params string[] parts)
        {
            if (string.IsNullOrEmpty(root) || parts == null) return null;
            string[] all = new string[parts.Length + 1];
            all[0] = root;
            Array.Copy(parts, 0, all, 1, parts.Length);
            string core = Path.Combine(all);
            EnsureResolved();
            if (!split) return core;

            string cached;
            if (resolvedPathCache.TryGetValue(core, out cached)) return cached;
            string result = core;
            if (!File.Exists(core) && !Directory.Exists(core))
            {
                for (int i = 0; i < activeDirectories.Length; i++)
                {
                    if (activeDirectories[i] == null) continue;
                    all[0] = activeDirectories[i];
                    string candidate = Path.Combine(all);
                    if (File.Exists(candidate) || Directory.Exists(candidate)) { result = candidate; break; }
                }
            }
            resolvedPathCache[core] = result;
            return result;
        }

        /// <summary>Mod 停用 / 重新启用时清空判定与路径缓存（BossRushPacksRuntimeModule.OnDestroy 调用）。</summary>
        internal static void ResetStaticCaches()
        {
            resolved = false;
            split = false;
            activeDirectories = new string[0];
            outdated.Clear();
            missingDependency.Clear();
            resolvedPathCache.Clear();
        }

        private static int IndexOf(string packId)
        {
            if (string.IsNullOrEmpty(packId)) return -1;
            for (int i = 0; i < Definitions.Length; i++)
                if (string.Equals(Definitions[i].Id, packId, StringComparison.Ordinal)) return i;
            return -1;
        }

        private static void EnsureResolved()
        {
            if (resolved) return;
            resolved = true;
            activeDirectories = new string[Definitions.Length];
            string root = ModBehaviour.GetModPath();
            split = !string.IsNullOrEmpty(root)
                && string.Equals(ReadField(Path.Combine(root, EditionFileName), EditionField), "core", StringComparison.Ordinal);
            if (!split) return;

            List<BossRushInstalledMod> installed = new List<BossRushInstalledMod>();
            ScanInstalledMods(installed);
            bool[] ticked = new bool[Definitions.Length];
            for (int i = 0; i < installed.Count; i++)
            {
                BossRushInstalledMod mod = installed[i];
                int index = IndexOfInfoName(mod.Name);
                // 同名目录只认官方列表里的第一个，与官方按 name 激活一致。
                if (index < 0 || ticked[index] || !mod.Ticked || string.IsNullOrEmpty(mod.Directory)) continue;
                ticked[index] = true;
                string packFile = Path.Combine(mod.Directory, PackFileName);
                int version;
                if (!string.Equals(ReadField(packFile, IdField), Definitions[index].Id, StringComparison.Ordinal)
                    || !int.TryParse(ReadField(packFile, VersionField), out version)
                    || version < Definitions[index].MinAssetVersion)
                {
                    outdated.Add(Definitions[index].Id);
                    continue;
                }
                activeDirectories[index] = mod.Directory;
            }

            // 硬依赖不在的包按未生效处理；依赖链（挑战模式 → 竞技场）一轮轮传递到稳定。
            for (bool changed = true; changed; )
            {
                changed = false;
                for (int i = 0; i < Definitions.Length; i++)
                {
                    if (activeDirectories[i] == null) continue;
                    string[] deps = Definitions[i].HardDeps;
                    for (int d = 0; d < deps.Length; d++)
                    {
                        int dep = IndexOf(deps[d]);
                        if (dep >= 0 && activeDirectories[dep] != null) continue;
                        activeDirectories[i] = null;
                        if (!missingDependency.Contains(Definitions[i].Id)) missingDependency.Add(Definitions[i].Id);
                        changed = true;
                        break;
                    }
                }
            }
        }

        private static int IndexOfInfoName(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            for (int i = 0; i < Definitions.Length; i++)
                if (string.Equals(Definitions[i].InfoName, name, StringComparison.Ordinal)) return i;
            return -1;
        }

        private static string ReadField(string path, Regex field)
        {
            try
            {
                if (!File.Exists(path)) return null;
                Match match = field.Match(File.ReadAllText(path));
                return match.Success ? match.Groups[1].Value : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
