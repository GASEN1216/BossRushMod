// ============================================================================
// BestiaryRaidWindscar.cs - 风痕的刷出（BestiaryRaid 的 partial，PC2；计划 6.1「风痕」、名册与经济表 1.2 / 3.6）
// ============================================================================
// 门在 StormSurgeRuntime（岚潮后、暴风天、这一趟还没刷成；缺模型硬失败）；这里只管「在哪、怎么刷、刷出来之后」：
//   构造：本趟家族表里的风痕换成按群系借招的副本（LocalizeWindscar：StormSurgeRules.WindscarAbilityFor，风暴区用自己的 windscar_gale）；
//         数据表与图鉴仍读原件。
//   刷：  挡法同补手下（CanSpawnFollower：存活上限、性能上限、在途、冻结），选点经 TryPickPoint（交出刷点来源；天空岛落在固定出没点），
//         走同一个 Spawn（克隆官方底模 → StormSurgeVariants.TuneClone 写绝对生命 → 官方创建 → Adopt 定阵营 Teams.all →
//         OnEventCreated 装悬浮身体，装不上这只不刷），标签 BestiaryEventTag.Windscar。
//   刷出来之后（OnEventSpawned 转进 OnWindscarSpawned）：身体按群系换色（StormSurgeRules.WindscarTint）、地图上标一个跟着走的图钉（6.12）。
//   倒下：掉 3 个岚晶（BestiaryDropRules：all_windscar → Windscar 行）、击杀与旗帜照百兽志同一套（BestiaryLedger.CollectKill），都不在这里写。
// 不出岚染（StormSurgeRules.IsStorm 对 Event 槽位恒否）；不加 Harmony、不订事件、不写存档。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryRaid
    {
        private BestiaryMember windscar;
        private int windscarStarted, windscarSpawned, windscarPin;

        /// <summary>这一趟发起过几次风痕（StormSurgeRuntime 的门按它判「这一趟刷过没有」）。</summary>
        internal int WindscarStarted { get { return windscarStarted; } }

        /// <summary>构造时（全图共用家族并进来之后）：风痕换成本趟群系借招的副本。没有风痕（底模找不到）什么都不做。</summary>
        private static void LocalizeWindscar(List<BestiaryFamily> all, string biomeId)
        {
            string ability = StormSurgeRules.WindscarAbilityFor(biomeId);
            for (int i = 0; i < all.Count; i++)
            {
                BestiaryFamily f = all[i];
                if (!string.Equals(f.Id, StormSurgeRules.WindscarId, StringComparison.Ordinal)) continue;
                if (!string.Equals(f.Ability, ability, StringComparison.Ordinal) && BestiaryAbilityRules.Find(ability) != null) all[i] = f.WithAbility(ability);
                return;
            }
        }

        /// <summary>
        /// 发起一只风痕（StormSurgeRuntime.Tick 在门开着时每秒调一次，直到发起成功）。返回这一次的结果：
        /// spawning（已发起）/ family_not_in_raid / frozen / blocked_&lt;原因&gt; / no_player / no_point。
        /// </summary>
        internal string TrySpawnWindscar()
        {
            if (disposed || frozen) return "frozen";
            int index = -1;
            for (int i = 0; i < families.Count; i++)
                if (string.Equals(families[i].Id, StormSurgeRules.WindscarId, StringComparison.Ordinal)) { index = i; break; }
            if (index < 0) return "family_not_in_raid";
            lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);
            if (lastBlock != BestiarySpawnBlock.None) return "blocked_" + lastBlock;
            CharacterMainControl player = CharacterMainControl.Main;
            int playerScene;
            if (player == null || !TryPlayerScene(out playerScene)) return "no_player";
            float now = Time.time;
            Vector3 at = player.transform.position, position;
            int scene;
            BestiaryPointSource source;
            attempts++;
            if (!TryPickPoint(at, playerScene, now, out position, out scene, out source)) { lastBlock = BestiarySpawnBlock.NoPoint; return "no_point"; }
            windscarStarted++;
            lastSpawnAt = now;
            pendingSource = source;
            Spawn(index, PickSource(index), position, scene, Facing(at, position), null, 0, default(BestiaryBroodRequest), BestiaryEventTag.Windscar);
            return "spawning";
        }

        /// <summary>OnEventSpawned 转进来：身体按群系换色、标跟着走的图钉。</summary>
        private void OnWindscarSpawned(BestiaryMember member, CharacterMainControl created, int scene, BestiaryFamily family)
        {
            windscar = member;
            windscarSpawned++;
            float r, g, b;
            StormSurgeRules.WindscarTint(Biome.Id, out r, out g, out b);
            BestiaryBody body = eventBodies.BodyOf(member);
            if (body != null) body.SetTint(new Color(r, g, b, 1f));
            windscarPin = pins.PinOn(created, scene, family.NameKey, BestiaryPinStyle.Other);
            Debug.Log(BestiaryData.LogPrefix + "WINDSCAR_SPAWN biome=" + Biome.Id + " ability=" + family.Ability + " health="
                + (created.Health != null ? created.Health.MaxHealth.ToString("0") : "?") + " team=" + created.Team);
        }

        /// <summary>读数（岚潮的 F3 描述与全自动验收）：这一趟刷出的那只风痕（没刷出为空）、它的图钉编号、刷成几只。</summary>
        internal BestiaryMember Windscar { get { return windscar; } }
        internal int WindscarPin { get { return windscarPin; } }
        internal int WindscarSpawned { get { return windscarSpawned; } }

#if BOSSRUSH_DEV
        /// <summary>全自动验收读回：事件身体（风痕、群飞家族的身体在这里）。</summary>
        internal BestiaryBody DevBodyOf(BestiaryMember member) { return eventBodies.BodyOf(member); }
#endif
    }
}
