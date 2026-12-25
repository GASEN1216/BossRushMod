using System;
using System.IO;

namespace BossRush
{
    internal static class MoonwatchRaidScene
    {
        // 2026-12-15 阶段 6 第五轮实机后由 owner 放开（5.6 场景包）。
        private const bool Released = true;
        internal static bool Enabled
        {
#if BOSSRUSH_DEV
            get { return true; }
#else
            get { return Released; }
#endif
        }

        // 5.3 的图层清单同时约束导航、切层交互与地图指引。
        private static readonly string[] ReviewedLayers =
        {
            "main", "tunnel", "G", "T", "D", "air_raid", "archive", "observatory", "obs2", "obs3", "obs4",
            "conveyor", "soundstage", "tower", "gallery", "upper", "roofs", "canopy", "dome_ring", "truck_roof"
        };

        internal static bool OpenLayer(string layer)
        {
            return Enabled && Array.IndexOf(ReviewedLayers, layer) >= 0;
        }

        internal const string SceneId = "BossRush_Moonwatch";
        internal const string ScenePath = "Assets/Moonwatch/MoonwatchRaid.unity";
        internal const string SceneName = "MoonwatchRaid";
        /// <summary>作者工程里 `MoonwatchRaid.unity.meta` 的 GUID，桥接用它登记 Eflatun 路径表。</summary>
        private const string SceneGuid = "73cc55dd54845a74a86c75db1c53e6e3";
        internal const string BundleRelativePath = "Assets/arenas/moonwatch_raid";
        internal const string ServicesRootName = "MoonwatchLevel";
        internal const string WorldRootName = "MoonwatchWorld";
        internal const string LogTag = "[Moonwatch]";

        internal static readonly ModRaidSceneIdentity Identity =
            new ModRaidSceneIdentity(SceneId, ScenePath, SceneGuid, "BossRush_Moonwatch_SceneName", InjectLocalization, LogTag);

        internal static string DisplayName { get { return L10n.T("望月川", "Moonwatch Vale"); } }

        internal static void InjectLocalization()
        {
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_SceneName", DisplayName);
            MoonwatchCombatTuning.Localize();
            MoonwatchText.Inject();
            if (Enabled)
            {
                MoonwatchSession.LocalizeParcels();
                MoonwatchFindings.Inject();
            }
            LocalizationHelper.InjectLocalization(MoonwatchBusInteractable.NameKey, L10n.T("去望月川", "Board for Moonwatch Vale"));
        }

        internal static bool IsScene(UnityEngine.SceneManagement.Scene scene) { return ModRaidSceneBridge.IsScene(Identity, scene); }

        internal static bool IsActiveScene
        {
            get { return IsScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); }
        }

        internal static ModRaidProfile CreateProfile()
        {
            return new ModRaidProfile
            {
                Identity = Identity,
                BundleRelativePath = BundleRelativePath,
                ServicesRootName = ServicesRootName,
                WorldRootName = WorldRootName,
                NavigationTiles = 576,
                SpawnMarkerPath = "Markers/PlayerSpawn",
                RequiredWorldPaths = new[] { "Markers/Exits", "Markers/Loot", "Markers/Spawn", "Collision", "Visual", "Markers/StartPoints/PlayerSpawn" },
                // 基地晴天三时段的室内 Volume 换成官方户外资源，交给原版控制器切换与混合。
                AdjustTimeOfDay = RaidOfficialLighting.ApplyOutdoorWeather,
                SceneLoaded = SkyIslandExplosionObstaclePatch.Arm,
                SceneUnloaded = delegate (UnityEngine.SceneManagement.Scene scene) { SkyIslandExplosionObstaclePatch.Disarm(); },
                DisplayName = delegate { return DisplayName; },
            };
        }

        // 与装配时缺文件即中止的三个步骤保持一致，确认付款前只做文件检查。
        internal static bool HasWorldAssets()
        {
            try
            {
                string folder = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Moonwatch");
                return File.Exists(Path.Combine(folder, MoonwatchSurface.BundleFile))
                    && File.Exists(Path.Combine(folder, MoonwatchGreens.DataFile))
                    && File.Exists(Path.Combine(folder, MoonwatchOverheadFade.BundleFile));
            }
            catch (Exception) { return false; }
        }

        internal static bool IsBundleDeployed()
        {
            return ModRaidLease.IsBundleDeployed(new ModRaidProfile { BundleRelativePath = BundleRelativePath });
        }
    }
}
