using System;
using System.IO;
using System.Text;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal static class MyriadRaidScene
    {
        internal const string SceneId = "BossRush_Myriad";
        internal const string SceneName = "MyriadRaid";
        internal const string ScenePath = "Assets/Myriad/MyriadRaid.unity";
        internal const string SceneGuid = "bea0cc01dc530144a8ca0e59b8e94d50";
        internal const string Bundle = "Assets/arenas/myriad_raid";
        internal const string EntryBundle = "Assets/arenas/myriad_entry";
        internal const string World = "MyriadWorld";
        internal const string Services = "MyriadLevel";
        internal const string Tag = "[Myriad]";
        internal const string EnterKey = "BossRush_Myriad_Enter";
        internal const string NameKey = "BossRush_Myriad_SceneName";
        internal static bool Enabled { get { return true; } }
        internal static string DisplayName { get { return L10n.T("万间", "The Myriad"); } }

        internal static readonly ModRaidSceneIdentity Identity =
            new ModRaidSceneIdentity(SceneId, ScenePath, SceneGuid, NameKey, InjectLocalization, Tag);

        internal static void InjectLocalization()
        {
            LocalizationHelper.InjectLocalization(NameKey, DisplayName);
            LocalizationHelper.InjectLocalization(EnterKey, L10n.T("推门", "Push the door open"));
        }

        internal static bool IsScene(Scene scene) { return ModRaidSceneBridge.IsScene(Identity, scene); }
        internal static bool IsActiveScene { get { return IsScene(SceneManager.GetActiveScene()); } }

        internal static ModRaidProfile CreateProfile()
        {
            return new ModRaidProfile
            {
                Identity = Identity, BundleRelativePath = Bundle, WorldRootName = World, ServicesRootName = Services,
                SpawnMarkerPath = "Markers/PlayerSpawn",
                RequiredWorldPaths = new[] { "Collision", "Visual", "Navigation", "Markers/Exits", "Markers/StartPoints/PlayerSpawn" },
                AdjustTimeOfDay = RaidOfficialLighting.ApplyOutdoorWeather,
                SceneLoaded = SkyIslandExplosionObstaclePatch.Arm,
                SceneUnloaded = scene => SkyIslandExplosionObstaclePatch.Disarm(),
                DisplayName = () => DisplayName
            };
        }

        internal const string CurtainBundle = "Assets/arenas/myriad_curtain";
        internal const string GuideModel = "Assets/Collectibles/Models/myriad_gilt_cage.brcm";

        internal static bool HasAssets()
        {
            return Enabled && CheckAssets(relative => BossRushPacks.AssetPath(relative));
        }

        // 基地轮询和付费前只读小块。UnityFS 目录中的 CAB 前缀区分同引擎、同格式的不同包，
        // 场景用 BuildPlayer 路径。重烘后由守卫对照实际目录，完整资源分别由原加载器验证。
        internal static bool CheckAssets(Func<string,string> resolve)
        {
            try
            {
                var head = new byte[4096];
                return ValidBundle(resolve(Bundle), "BuildPlayer-MyriadRaid.sharedAssets", head)
                    && ValidBundle(resolve(EntryBundle), "CAB-37ce3a431ab9edaa", head)
                    && ValidBundle(resolve(MyriadKits.Path), "CAB-9dae7abc68e3a805", head)
                    && ValidBundle(resolve(MyriadSurface.Path), "CAB-58aa2ecccfa4ef1c", head)
                    && ValidBundle(resolve(MyriadSunveil.BundlePath), "CAB-1b7d866bfddfb4fd", head)
                    && ValidBundle(resolve(MyriadEffects.BundlePath), "CAB-b8dfa7abfe63aff2", head)
                    && ValidBundle(resolve(MyriadEquipmentModels.GearPath), "CAB-f8046e02a2c3a03f", head)
                    && ValidBundle(resolve(CurtainBundle), "CAB-b31d449e3ed058d7", head)
                    && ValidGuide(resolve(GuideModel));
            }
            catch (Exception) { return false; }
        }

        private static bool ValidBundle(string path, string identity, byte[] head)
        {
            if (!ModRaidLease.IsWhole(path)) return false;
            using (var file = File.OpenRead(path))
            {
                int n = file.Read(head, 0, head.Length);
                // Unity 2022.3 的 UnityFS 8，头部对齐 16 字节，LZ4 目录置前。
                const string header = "UnityFS\0\0\0\0\b5.x.x\0" + "2022.3.";
                if (n < 64 || Encoding.ASCII.GetString(head, 0, header.Length) != header) return false;
                int at = Array.IndexOf(head, (byte)0, header.Length, 44 - header.Length);
                if (at < 0) return false;
                at += 9; // 跳过版本串终止符和已核对的文件长度。
                int length = head[at] << 24 | head[at+1] << 16 | head[at+2] << 8 | head[at+3];
                if (length <= 0 || length > file.Length - 64 || (head[at+11] & 0xbf) != 3) return false;
                return Encoding.ASCII.GetString(head, 64, Math.Min(length, n-64)).Contains(identity);
            }
        }

        private static bool ValidGuide(string path)
        {
            // 金鸟按固定三角面段拆翅膀。先核版本、拓扑、贴图块和总长，出发时再验证全部索引。
            using (var input = new BinaryReader(File.OpenRead(path)))
            {
                if (input.ReadUInt32() != 0x4D435242 || input.ReadInt32() != 1 ||
                    input.ReadInt32() != 6153 || input.ReadInt32() != 26394 || input.ReadInt32() != 16) return false;
                input.BaseStream.Position = 44 + 6153*14 + 26394*2;
                return input.ReadInt32() == 1024 && input.ReadInt32() == 1024 &&
                    input.ReadInt32() == 11 && input.ReadInt32() == 1 && input.ReadInt32() == 699064 &&
                    input.BaseStream.Length == input.BaseStream.Position + 699064;
            }
        }
    }
}
