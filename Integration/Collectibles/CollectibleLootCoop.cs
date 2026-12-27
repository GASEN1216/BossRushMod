using System;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class CollectibleLootRuntime
    {
        [Serializable] private sealed class BoxOpen
        {
            public string Token, Scene, IslandBox;
            public float X, Y, Z;
        }

        private readonly IDisposable openSubscription;
        private static readonly int interactableLayer = 1 << LayerMask.NameToLayer("Interactable");

        private static void ReportOpen(InteractableLootbox box, bool island)
        {
            if (!BossRushCoop.HasBoundScene || box == null) return;
            Vector3 at = box.transform.position;
            BossRushCoop.SendToHost("collectibles.open", new BoxOpen {
                Token = BossRushCoop.SceneToken, Scene = box.gameObject.scene.name,
                IslandBox = island ? box.name : null, X = at.x, Y = at.y, Z = at.z
            });
        }

        private void OnRemoteOpen(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || !LevelManager.AfterInit) return;
            BoxOpen request = message.Read<BoxOpen>();
            if (request == null || request.Token != BossRushCoop.SceneToken || string.IsNullOrEmpty(request.Scene)) return;
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(message.SenderId);
            if (player == null || !player.IsAlive || player.Character == null) return;
            Vector3 at = new Vector3(request.X, request.Y, request.Z);
            Vector3 feet = player.Character.transform.position;
            if (!((feet - at).sqrMagnitude <= 16f)) return;
            if (!string.IsNullOrEmpty(request.IslandBox))
            {
                if (owner == null || !SkyIslandSceneReferenceBridge.IsActiveScene) return;
                SkyIslandSession island = owner.GetComponent<SkyIslandSession>();
                if (island != null) island.ReportRemoteCollectible(request.IslandBox, request.Scene, feet);
                return;
            }
            if (ModRaidSceneBridge.ActiveIdentity != null || !IsOfficialRaid()) return;
            // Use the native interaction layer around the actual opener. Only a box on the
            // host at the reported scene and position can enter the normal first-open path.
            foreach (Collider collider in Physics.OverlapSphere(feet, 4f, interactableLayer, QueryTriggerInteraction.Collide))
            {
                InteractableLootbox box = collider.GetComponent<InteractableLootbox>();
                if (box == null || !box.gameObject.activeInHierarchy || box.gameObject.scene.name != request.Scene) continue;
                if ((box.transform.position - at).sqrMagnitude > 0.0225f || (box.transform.position - feet).sqrMagnitude > 16f) continue;
                OnStartLoot(box);
                // 客机不在本机加险境奖：房主核对过是哪只箱子后，按房主的档位补这一次。
                RaidTierLootRuntime.NotifyRemoteCrateOpened(box);
                return;
            }
        }
    }

    internal sealed partial class SkyIslandSession
    {
        internal void ReportRemoteCollectible(string name, string scene, Vector3 feet)
        {
            if (IsWorldSessionValid() && scavenging != null) scavenging.ReportRemoteCollectible(name, scene, feet);
        }
    }

    internal sealed partial class SkyIslandScavenging
    {
        internal void ReportRemoteCollectible(string name, string scene, Vector3 feet)
        {
            if (closed || !BossRushCoop.IsHost) return;
            foreach (Point point in points)
            {
                InteractableLootbox box = point.Box;
                if (box == null || !box.gameObject.activeInHierarchy || box.name != name || box.gameObject.scene.name != scene
                    || (box.transform.position - feet).sqrMagnitude > 16f) continue;
                CollectibleLootRuntime.NotifyModBoxFirstOpened(box, CollectibleSeries.SkyIsland,
                    point.Anchor.Tier == SkyIslandLootTier.Starworks ? CollectibleBoxTier.High : CollectibleBoxTier.Normal,
                    CollectibleTuning.SkyIslandQualityCap);
                RaidTierLootRuntime.NotifyModBoxFirstOpened(box, CollectibleTuning.SkyIslandQualityCap);
                return;
            }
        }
    }
}
