using System;
using System.Collections.Generic;

namespace HordeScheduling
{
    // 调度段、事件优先级、幼体队首回收均逐字抽取生产体。宿主只提供可控的格数与刷点。
    internal sealed partial class Raid
    {
        private sealed class CharacterMainControl { }
        private sealed class Map { internal string Id = "Moonwatch"; }
        private readonly Map Biome = new Map();
        private static class MyriadWorld { internal static bool OnRoof; }
        private enum BestiaryScoutPhase { Pending, Escaped, None }
        private static class BestiaryEventRules { internal static bool HuntersDue(float escaped, float now) { return true; } }
        private sealed class Lairs { internal int Due(object player, int scene) { return -1; } }
        internal struct BestiaryBroodRequest { internal int Family; internal float Until; internal object Parent; }

        private sealed class Ecology { internal bool ScenesHeld; }
        private readonly Lairs lairs = new Lairs();
        private readonly Ecology ecology = new Ecology();
        private readonly List<int> families = new List<int> { 0 };
        private readonly List<int> hordeMembers = new List<int>();
        private readonly BestiaryBroodRequest[] broodQueue = new BestiaryBroodRequest[3];
        private readonly List<string> actions = new List<string>();
        private int broodCount, broodHead, alive = 9;
        private bool horde = true, hasPoint = true;
        private BestiaryScoutPhase scoutPhase = BestiaryScoutPhase.Pending;
        private const float scoutDueAt = 0f, scoutEscapedAt = 0f;

        private bool DevHolding() { return false; }
        private void TickEvents(CharacterMainControl player, int scene, float now) { }
        private bool ContinuePack(CharacterMainControl player, float now) { return false; }
        private void TrySpawnLair(int site, CharacterMainControl player, int scene) { }
        private bool ContinueMimic(CharacterMainControl player, int scene, float now) { return false; }
        private bool ContinueBrood(CharacterMainControl player, int scene, float now)
        {
            if (broodCount == 0) return false;
            actions.Add("brood");
            BestiaryBroodRequest r;
            if (alive < 9 && TakeBrood(out r)) alive++;
            return true;
        }
        private bool SpawnScout(CharacterMainControl player, int scene, float now) { actions.Add("scout"); return true; }
        private bool SpawnHunters(CharacterMainControl player, int scene, float now) { actions.Add("hunters"); return true; }
        private bool ContinueHorde(CharacterMainControl player, int scene, float now)
        {
            if (alive == 9) { alive--; actions.Add("yield"); return true; }
            if (!hasPoint) { actions.Add("no_point"); return false; }
            alive++;
            hordeMembers.Add(1);
            actions.Add("horde");
            return true;
        }

        private void Second(float now)
        {
            ExpireBrood(now);
            Dispatch(new CharacterMainControl(), 1, now);
        }

        internal static void Verify(Action<bool, string> check)
        {
            var raid = new Raid { broodHead = 2, broodCount = 2 };
            raid.broodQueue[2] = new BestiaryBroodRequest { Parent = raid, Until = 9 };
            raid.broodQueue[0] = new BestiaryBroodRequest { Parent = raid, Until = 12 };
            raid.Second(10);
            check(raid.broodQueue[2].Parent == null && raid.broodCount == 1 && raid.alive == 8 &&
                string.Join(",", raid.actions) == "yield", "9/9 时过期幼体释放亲代，鲜活幼体与到期斥候不能阻挡空场兽潮让位");
            raid.Second(11);
            check(raid.alive == 9 && raid.hordeMembers.Count == 1 && raid.broodCount == 1 &&
                string.Join(",", raid.actions) == "yield,horde", "腾出的唯一名额归第一只兽潮成员，同一秒没有第二次刷怪");
            raid.alive--;
            raid.Second(12);
            check(raid.broodCount == 0 && raid.broodQueue[0].Parent == null && raid.actions[2] == "brood",
                "有兽潮目标可打时，仍在有效期边界的幼体按原优先级获得下一格");
            raid.Second(13);
            check(raid.actions[3] == "scout", "已有兽潮目标时斥候恢复正常调度");
            raid.hordeMembers.Clear();
            raid.alive = 8;
            raid.hasPoint = false;
            raid.scoutPhase = BestiaryScoutPhase.Escaped;
            raid.Second(14);
            check(raid.actions.Count == 6 && raid.actions[4] == "no_point" && raid.actions[5] == "hunters",
                "兽潮找不到可用刷点时，本秒仍能调度到期的猎队");

            VerifyRoof(check, BestiaryScoutPhase.Pending, "scout");
            VerifyRoof(check, BestiaryScoutPhase.Escaped, "hunters");
            VerifyRoof(check, BestiaryScoutPhase.None, "horde");
        }

        private static void VerifyRoof(Action<bool, string> check, BestiaryScoutPhase phase, string expected)
        {
            var raid = new Raid { scoutPhase = phase, alive = 8 };
            raid.Biome.Id = "Myriad";
            raid.hordeMembers.Add(1);
            var player = new CharacterMainControl();
            try
            {
                MyriadWorld.OnRoof = false;
                check(!raid.ContinueEvents(player, 1, 10) && raid.actions.Count == 0 &&
                    raid.alive == 8 && raid.hordeMembers.Count == 1 && raid.scoutPhase == phase,
                    "万间室内暂停到期事件，不占用调度或消耗名额 " + expected);
                MyriadWorld.OnRoof = true;
                check(raid.ContinueEvents(player, 1, 11) && raid.actions.Count == 1 && raid.actions[0] == expected,
                    "回到檐上后仍按优先级调度一次 " + expected);
            }
            finally { MyriadWorld.OnRoof = false; }
        }
    }
}
