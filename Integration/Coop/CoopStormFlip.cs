// ============================================================================
// CoopStormFlip.cs - 联机里打倒风暴区首领：岚潮翻转分给在场的队友
// ============================================================================
// 岚潮的世界阶段是每个人自己存档里的事，岚潮主线、风录第一篇都看它。首领只在房主那台机器上真正结算，
// 所以由房主判（StormSurgeRuntime.JudgeAndFlip），成立就给在场的每位队友送一张个人收据，由他自己的存档翻。
// 队友那头翻过了再收到一张不会重复翻，也不重复演。单机不经过这里。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class CoopStormFlipRuntimeModule : BossRushRuntimeModuleBase
    {
        [Serializable] private sealed class Flip { public string Scene; }

        /// <summary>存档一直写不进去时，最多让房主重发这么多次，之后当处理完了，免得他每秒发到散场。</summary>
        private const int MostTries = 10;

        private static CoopStormFlipRuntimeModule active;
        private CoopPersonalDelivery<Flip> flips;
        private int tries;

        public override string ModuleName { get { return "CoopStormFlip"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            active = this;
            flips = new CoopPersonalDelivery<Flip>("stormflip", Apply);
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (flips != null) flips.Tick(unscaledDeltaTime);
        }

        /// <summary>房主倒地、队友还站着时的出击判据：和 TryGetRaid 同一道门，只是主角换成还活着的队友。</summary>
        internal static bool TeamRaid(ModBehaviour owner)
        {
            CharacterMainControl player;
            Scene scene;
            return BossRushCoop.IsHost && FieldAdventureSupport.TryGetRaid(owner, out player, out scene, true);
        }

        /// <summary>房主：判据成立，给在场的每位队友送一张。同一张图里只送一次（收据 id 固定）。出错不连累房主自己翻。</summary>
        internal static void Share(string scene)
        {
            CoopStormFlipRuntimeModule module = active;
            if (module == null || module.flips == null || !BossRushCoop.IsHost) return;
            try
            {
                IReadOnlyList<BossRushCoopPlayer> players = BossRushCoop.Players;
                for (int i = 0; i < players.Count; i++)
                {
                    BossRushCoopPlayer player = players[i];
                    if (player == null || player.IsLocal || !player.IsConnected || player.Character == null) continue;
                    if (!module.flips.Deliver(player.Id, "flip", new Flip { Scene = scene }))
                        ModBehaviour.DevLog("[BossRush Coop] [WARNING] 岚潮翻转没能分给队友 " + player.Id);
                }
            }
            catch (Exception e) { Debug.LogWarning("[BossRush Coop] 岚潮翻转分给队友时出错: " + e.Message); }
        }

        /// <summary>队友：收到一张。返回 true 表示处理完了；false 让房主过会儿重发（还在读图，或这一下没写进去）。</summary>
        private bool Apply(Flip data)
        {
            if (!string.Equals(data.Scene, StormSurgeRules.FlipMainScene, StringComparison.Ordinal)) return true;
            BestiaryRuntimeModule bestiary = BestiaryRuntimeModule.Current;
            if (bestiary == null || LevelManager.Instance == null || !LevelManager.AfterInit) return false;
            if (!bestiary.Surge.TakeTeamFlip())
            {
                if (++tries < MostTries) return false;
                Debug.LogWarning("[BossRush Coop] 岚潮翻转一直写不进本机存档，这次不翻，下次再打");
            }
            tries = 0;
            return true;
        }

        public override void OnDestroy()
        {
            if (flips != null) flips.Dispose();
            flips = null;
            tries = 0;
            if (active == this) active = null;
        }
    }
}
