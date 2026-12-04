#if BOSSRUSH_DEV
// ============================================================================
// BestiaryRaidDevTrial.cs - 百兽志全自动独立家族展示的两处 Dev 辅助（BestiaryRaid 的 partial，整份 Dev 构建）
// ============================================================================
// DevHoldNatural：展示步骤里巢穴补刷与普通刷怪让位（Tick 里 #if BOSSRUSH_DEV 两行读它）；上限照挡。
// DevQuietLanding：刷怪被性能上限挡住时给执行器找个官方角色少的落点（只读）。
// 从 BestiaryRaid.cs 拆出来是为了守住新文件 1200 行预算（LargeFileBudgetGuard）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryRaid
    {
        /// <summary>
        /// 全自动独立家族展示期间为真（执行器给的是「还在这一步」的判断，步骤一结束自动失效）：Tick 里巢穴补刷与普通刷怪让位，
        /// 免得清场后巢穴当场补刷、自然刷怪占名额或把展示对象打死；补手下、代刷、事件与拟态照常。存活上限与性能上限照挡。
        /// </summary>
        internal Func<bool> DevHoldNatural;

        // 只有本步骤开始前已经存在的百兽志成员可以让位，同一步刚刷出的同伴和领队必须留下。
        internal HashSet<BestiaryMember> DevTrialResidents()
        {
            var residents = new HashSet<BestiaryMember>();
            foreach (Live entry in live) if (entry.Member != null && entry.Member.Alive) residents.Add(entry.Member);
            return residents;
        }

        internal bool DevFreeTrialSlot(HashSet<BestiaryMember> residents)
        {
            string gate;
            if (residents == null || !F3GameplayValidationRunner.AutotestWriteAllowed(out gate)) return false;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                BestiaryMember member = live[i].Member;
                if (member == null || !member.Alive || !residents.Remove(member)) continue;
                Recall(i, live[i]);
                return true;
            }
            return false;
        }

        // 只有普通敌对底模能在专用测试档中作为清场战斗对象。排除所有商人、随从与特殊角色。
        internal CharacterMainControl DevOrdinaryOpponent(Vector3 playerAt)
        {
            CharacterMainControl best = null;
            float nearest = float.MaxValue;
            foreach (CharacterMainControl c in roster.Officials)
            {
                if (c == null || c == CharacterMainControl.Main || c.characterPreset == null || c.Health == null || c.Health.IsDead
                    || c.characterPreset.isBoss || !c.gameObject.activeInHierarchy || !Team.IsEnemy(c.Team, Teams.player)) continue;
                // 只接受百兽志已经解析的同一个官方模板对象。不同 NPC 可能共用 nameKey。
                bool ordinary = false;
                foreach (var group in basesByFamily)
                    foreach (CharacterRandomPreset preset in group)
                        if (preset != null && preset == c.characterPreset && preset.name.StartsWith("EnemyPreset_", StringComparison.Ordinal))
                            ordinary = true;
                if (!ordinary) continue;
                float d = (c.transform.position - playerAt).sqrMagnitude;
                if (d < nearest) { nearest = d; best = c; }
            }
            return best;
        }

        /// <summary>只读：这一刻按当前角色点数的刷怪门（同 SpawnBlockNow）。</summary>
        internal BestiarySpawnBlock DevBlockNow { get { return SpawnBlockNow(); } }
        /// <summary>只读：上一秒每秒刷怪被什么挡住（lastBlock）。</summary>
        internal BestiarySpawnBlock DevLastBlock { get { return lastBlock; } }

        internal bool DevPackPending(BestiaryMember leader)
        {
            return ReferenceEquals(packLeader, leader) && packLeft > 0 && Time.time <= packUntil;
        }

        /// <summary>
        /// 只读：每秒刷怪排在拟态与普通刷怪前面的几道（编队补手下、幼体、世界事件）此刻占没占着这一秒，上一秒被什么挡住，
        /// 以及名额读数。全自动「等自然刷 / 拟态」失败时记进 metrics，下一轮能看出卡在哪一道。
        /// </summary>
        internal string DevPipeline()
        {
            return "block=" + lastBlock + ",now=" + SpawnBlockNow() + ",pack_left=" + packLeft + ",brood=" + ecology.BroodPending + ",scout=" + scoutPhase
                + ",horde=" + horde + ",red_moon=" + redMoon + ",frozen=" + frozen + ",in_flight=" + inFlight + ",alive=" + census.Alive + "/" + aliveCap
                + ",awake=" + census.OfficialActive + "+" + census.Active + "/" + roster.Ceiling.Value + ",unreachable=" + unreachable;
        }

        /// <summary>只读：这只的专属招式每秒判定此刻看到的输入（目标、是否交战、距离、冷却、忙不忙）。</summary>
        internal string DevAbilityProbe(BestiaryMember m)
        {
            return disposed ? "raid_closed" : ecology.DevAbilityProbe(m);
        }

        private bool DevHolding()
        {
            try { return DevHoldNatural != null && DevHoldNatural(); }
            catch (Exception) { DevHoldNatural = null; return false; }
        }

        /// <summary>在本子场景选择一对能实际走通的站位与刷点。实验室的弯廊不能用固定角度、半径反推另一端。</summary>
        internal IEnumerator DevFindTrialStand(Vector3 from, float distance, bool needsPack, Func<bool> current, Action<Vector3, Vector3> found)
        {
            int scene;
            if (!TryPlayerScene(out scene)) yield break;
            var raw = new List<Vector3>();
            foreach (BestiaryPoint p in haunts ?? roster.Points)
                if (SameScene(p.Scene, scene)) raw.Add(p.Position);
            var subScene = Duckov.Scenes.MultiSceneCore.ActiveSubScene;
            Vector3[] authored = subScene.HasValue ? BossRushMapRuntime.GetSpawnPointsForScene(subScene.Value.name) : null;
            if (authored != null) raw.AddRange(authored);
            // 狭窄走廊的转弯处通常没有出生标记，也可作为观察者站位；后面仍须实走校验两段路径。
            for (int i = 0; i < 16; i++)
                raw.Add(from + Quaternion.Euler(0f, (i % 8) * 45f, 0f) * Vector3.forward * (i < 8 ? 8f : 16f));
            raw.Sort((a, b) => (a - from).sqrMagnitude.CompareTo((b - from).sqrMagnitude));

            // 先用当前站位。编队需要在领队周围再补手下，给官方起刷距离留足一圈。
            var points = new List<Vector3> { from };
            for (int i = 0; i < raw.Count && current(); i++)
            {
                if (i % 8 == 0) yield return null;
                Vector3 point;
                if (SpawnPositionHelper.TryResolveReachableFrom(raw[i], from, 3f, 0f, out point)
                    && !points.Exists(p => (p - point).sqrMagnitude < 1f)) points.Add(point);
            }
            float minimum = BestiaryRules.OfficialMinSpawnDistance + (needsPack ? BestiaryRules.FollowerRadiusMax : 0f) + 1f;
            float aim = Mathf.Max(minimum + 1f, distance);
            int probes = 0;
            // 先为每一处站位试少量优选方向，避免在第一条死胡同耗尽整步时间；第二遍再穷举。
            for (int pass = 0; pass < 2 && current(); pass++)
            {
                for (int i = 0; i < points.Count && current(); i++)
                {
                    Vector3 stand = points[i];
                    if (i != 0)
                    {
                        yield return null;
                        if (!current() || !FieldAdventureRoute.IsWalkable(from, stand)) continue;
                    }
                    var candidates = new List<Vector3>(points);
                    candidates.RemoveAll(p => Vector3.Distance(p, stand) < minimum);
                    candidates.Sort((a, b) => Mathf.Abs(Vector3.Distance(a, stand) - aim).CompareTo(Mathf.Abs(Vector3.Distance(b, stand) - aim)));
                    if (pass == 0 && candidates.Count > 4) candidates.RemoveRange(4, candidates.Count - 4);
                    for (int j = 0; j < 16; j += pass == 0 ? 4 : 1)
                        candidates.Add(stand + Quaternion.Euler(0f, j * 22.5f, 0f) * Vector3.forward * aim);
                    foreach (Vector3 candidate in candidates)
                    {
                        Vector3 spawn;
                        if (Vector3.Distance(stand, candidate) < minimum) continue;
                        if (++probes % 2 == 0) yield return null;
                        if (!current()) yield break;
                        if (!SpawnPositionHelper.TryResolveReachableFrom(candidate, stand, 3f, 0f, out spawn)
                            || Vector3.Distance(stand, spawn) < minimum || !FieldAdventureRoute.IsWalkable(stand, spawn)) continue;
                        found(stand, spawn);
                        yield break;
                    }
                }
            }
        }

        /// <summary>
        /// 全自动刷怪被性能上限挡住时，从当前子场景的刷点、地图配置点与休眠半径附近寻找安静的连通落点。
        /// crowd 是实际落点的官方角色数，here 是 from 这里的数。
        /// 只是把主角带离醒着的营地，让官方 / Mod 图自己的距离休眠把它们放回去；上限本身不放宽。
        /// </summary>
        internal bool DevQuietLanding(Vector3 from, out Vector3 best, out int crowd, out int here)
        {
            float sleep = BestiaryRoster.SleepRadius(), sleep2 = sleep * sleep;
            List<CharacterMainControl> officials = roster.Officials;
            Func<Vector3, int> count = spot =>
            {
                int n = 0;
                for (int i = 0; i < officials.Count; i++)
                {
                    CharacterMainControl c = officials[i];
                    if (c != null && c.Health != null && !c.Health.IsDead && (c.transform.position - spot).sqrMagnitude < sleep2) n++;
                }
                return n;
            };
            here = count(from);
            best = from;
            crowd = here;
            int scene;
            if (!TryPlayerScene(out scene)) return false;
            var candidates = new List<Vector3>();
            foreach (BestiaryPoint p in haunts ?? roster.Points)
                if (SameScene(p.Scene, scene)) candidates.Add(p.Position);
            var subScene = Duckov.Scenes.MultiSceneCore.ActiveSubScene;
            Vector3[] authored = subScene.HasValue ? BossRushMapRuntime.GetSpawnPointsForScene(subScene.Value.name) : null;
            if (authored != null) candidates.AddRange(authored);
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, (i % 8) * 45f, 0f) * Vector3.forward;
                candidates.Add(from + dir * (sleep * (i < 8 ? 1.1f : 0.6f)));
            }
            bool found = false;
            foreach (Vector3 candidate in candidates)
            {
                Vector3 landed;
                if (count(candidate) >= crowd || !SpawnPositionHelper.TryResolveReachableFrom(candidate, from, 3f, 0f, out landed)) continue;
                int n = count(landed);
                if (n >= crowd || !FieldAdventureRoute.IsWalkable(from, landed)) continue;
                crowd = n;
                best = landed;
                found = true;
                if (crowd == 0) break;
            }
            return found;
        }
    }
}
#endif
