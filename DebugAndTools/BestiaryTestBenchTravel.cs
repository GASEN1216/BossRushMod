#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestBenchTravel.cs - 百兽志测试台：去别的图、传送到巢穴、包抄凑队（只在 Dev 构建里存在）
// ============================================================================
// 与 BestiaryTestBenchCases.cs 是同一个 partial 类，页面、常量与「要一只活的」等共用方法都在那份里。
// 不在本图的家族不跨群系刷（要改出击的家族表与几处按家族下标排的表）：群系页、家族页给一个「去这张图」，
//   官方图回基地后经官方 SceneLoader.LoadScene 出击（与全自动 enter_raid 同一条），潮闸镇 / 天空岛回基地后走各自会话的 Enter，
//   末班编组站先进仓库区再走 LastShiftSession.Enter；百兽志这一趟在目标群系建起来就算到了，页面随即换成能测的按钮。
// 巢穴主另有「传送到巢穴附近」：落在巢穴触发带里，等它按生产规则在巢里刷出。
// 包抄要「前面有同伴、自己在后排」：先凑齐 3 只（不够就逐只刷），1 只摆在主角跟前、2 只摆在后排，再对后排逐只触发。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Pathfinding;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal static partial class BestiaryTestBenchCases
    {
        // ---------------- 去别的图 ----------------

        private sealed class TravelState
        {
            internal string Stage = "出发", Error;
            internal bool Returned;
        }

        /// <summary>
        /// 去这个群系的图：百兽志这一趟在目标群系建起来就算到了，随后整个页面栈按新图重建。
        /// 会直接离开当前这趟出击（回基地），只用测试档。
        /// </summary>
        private static BenchCase TravelCase(BestiaryTestBench bench, BestiaryBiome biome)
        {
            return new BenchCase
            {
                Id = "travel." + biome.Id,
                LabelCn = "去「" + biome.NameCN + "」（" + TravelHowCn(biome) + "；会离开当前这趟出击，只用测试档）",
                LabelEn = "Go to " + biome.NameEN + " (" + TravelHowEn(biome) + "; leaves the current raid, test saves only)",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 480f,
                Start = run =>
                {
                    string reason;
                    if (!bench.CanWrite(out reason)) return reason;
                    if (IsIn(biome.Id)) return null;
                    var t = new TravelState();
                    run.State = t;
                    bench.Note("BENCH_TRAVEL " + biome.Id + " start");
                    bench.StartCoroutine(Travel(bench, biome, t));
                    return null;
                },
                Probe = run =>
                {
                    if (IsIn(biome.Id))
                    {
                        bench.RequestRefresh();
                        return BenchProbe.Pass("到了「" + biome.NameCN + "」，页面已换成能测的按钮");
                    }
                    var t = run.State as TravelState;
                    if (t != null && t.Error != null) return BenchProbe.Fail(t.Error);
                    return BenchProbe.Pending(t != null ? t.Stage : "等出击建好");
                },
            };
        }

        private static IEnumerator Travel(BestiaryTestBench bench, BestiaryBiome biome, TravelState t)
        {
            if (!CanContinueTravel(bench, t)) yield break;
            bool viaWarehouse = biome.Id == LastShiftBiome;
            BestiaryBiome official = viaWarehouse ? FindBiome(WarehouseBiome) : biome.Official ? biome : null;
            // 1. 回基地：官方图要从基地出击，潮闸镇 / 天空岛要从基地出发；末班编组站已在仓库区出击里就不用回。
            if (!(official != null && IsIn(official.Id)) && !InBase())
            {
                t.Stage = "回基地";
                bench.Note("BENCH_TRAVEL " + biome.Id + " 回基地");
                ReturnToBase(bench, t).Forget();
                yield return WaitFor(bench, () => t.Error != null || (t.Returned && InBase() && SceneReady() && NoJourney(bench.Host)),
                    120f, t, "回基地超时（或上一张 Mod 图的会话还没收拾完）");
                if (t.Error != null) yield break;
                yield return new WaitForSecondsRealtime(1f);
            }
            // 2. 官方图：与全自动 enter_raid 同一条（官方出击点 + SceneLoader.LoadScene）。
            if (official != null && !IsIn(official.Id))
            {
                BossRushMapConfig map = MapOf(official);
                if (map == null) { t.Error = "地图选择表里没有 " + official.Scene; yield break; }
                t.Stage = "进「" + official.NameCN + "」";
                bench.Note("BENCH_TRAVEL " + biome.Id + " load " + map.sceneID + " beacon=" + map.beaconIndex);
                if (!CanContinueTravel(bench, t)) yield break;
                LevelManager.loadLevelBeaconIndex = map.beaconIndex;
                try { SceneLoader.Instance.LoadScene(map.sceneID, null, true).Forget(); }
                catch (Exception e) { t.Error = "进图抛错：" + e.GetType().Name + " " + e.Message; yield break; }
                yield return WaitFor(bench, () => IsIn(official.Id), 150f, t, "进图超时（百兽志这一趟没建起来）");
                if (t.Error != null || !viaWarehouse) yield break;
            }
            // 3. Mod 图：各自现成的会话入口（CanEnter 照常判）。
            t.Stage = "转去「" + biome.NameCN + "」";
            yield return new WaitForSecondsRealtime(1f);
            yield return WaitFor(bench, () => SceneReady() && NoJourney(bench.Host), 30f, t, "场景还没就绪（或上一张 Mod 图的会话还没收拾完）");
            if (t.Error != null || !CanContinueTravel(bench, t)) yield break;
            Action<string, bool> report = (message, error) =>
            {
                bench.Note("BENCH_TRAVEL " + biome.Id + (error ? " refused " : " ") + message);
                if (error) t.Error = "入口没放行：" + message;
            };
            string why = null;
            try
            {
                if (biome.Id == TidegateBiome) why = TidegateRuntimeModule.DevBoard(report);
                else if (biome.Id == SkyIslandBiome) SkyIslandSession.Enter(bench.Host, report);
                else if (viaWarehouse)
                {
                    if (SettleTravelLoss(t) && CanContinueTravel(bench, t)) LastShiftSession.Enter(bench.Host, report);
                }
                else why = "不知道怎么去这张图";
            }
            catch (Exception e) { why = "入口抛错：" + e.GetType().Name + " " + e.Message; }
            if (why != null) { t.Error = why; yield break; }
            if (t.Error != null) yield break;
            yield return WaitFor(bench, () => IsIn(biome.Id) || t.Error != null, 180f, t, "进图超时（百兽志这一趟没建起来）");
        }

        private static async UniTask ReturnToBase(BestiaryTestBench bench, TravelState t)
        {
            try
            {
                if (!CanContinueTravel(bench, t) || !SettleTravelLoss(t) || !CanContinueTravel(bench, t)) return;
                await SceneLoader.Instance.LoadBaseScene(null, true);
                if (CanContinueTravel(bench, t)) t.Returned = true;
            }
            catch (Exception e) { t.Error = "回基地抛错：" + e.GetType().Name + " " + e.Message; }
        }

        private static bool SettleTravelLoss(TravelState t)
        {
            // 官方切图事件在角色快照之后才发。这里先确认失物已回到可保存的库存。
            BestiaryLostItems lost = Raid()?.LostItems;
            if (lost == null || lost.ReturnAll(BestiaryLostEvent.SceneChange)) return true;
            t.Error = L10n.T("有失物尚未送回，已取消切图。", "Travel cancelled because a stolen item could not be returned.");
            return false;
        }

        private static bool CanContinueTravel(BestiaryTestBench bench, TravelState t)
        {
            string reason = "test_bench_closed";
            if (bench != null && bench.CanWrite(out reason)) return true;
            t.Error = reason;
            return false;
        }

        private static IEnumerator WaitFor(BestiaryTestBench bench, Func<bool> done, float seconds, TravelState t, string timeout)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (bench != null && bench.OwnsTestSave)
            {
                if (done()) yield break;
                if (Time.realtimeSinceStartup > until) { t.Error = timeout; yield break; }
                yield return null;
            }
            CanContinueTravel(bench, t);
        }

        private static string TravelHowCn(BestiaryBiome biome)
        {
            if (biome.Id == LastShiftBiome) return "先进仓库区，再转末班车";
            if (biome.Id == TidegateBiome) return "回基地坐竹筏";
            if (biome.Id == SkyIslandBiome) return "回基地出航";
            return "回基地再出击";
        }

        private static string TravelHowEn(BestiaryBiome biome)
        {
            if (biome.Id == LastShiftBiome) return "via a Warehouse raid and the last train";
            if (biome.Id == TidegateBiome) return "from base by raft";
            if (biome.Id == SkyIslandBiome) return "from base by sailing";
            return "from base";
        }

        /// <summary>能「去」的群系：接进了出击、官方图在地图选择表里，或是三张有现成入口的 Mod 图。</summary>
        private static BestiaryBiome Travelable(string biomeId)
        {
            BestiaryBiome biome = FindBiome(biomeId);
            if (biome == null || !biome.Wired) return null;
            if (biome.Official) return MapOf(biome) != null ? biome : null;
            return biomeId == TidegateBiome || biomeId == SkyIslandBiome || biomeId == LastShiftBiome ? biome : null;
        }

        private static BestiaryBiome FindBiome(string biomeId)
        {
            foreach (BestiaryBiome biome in BestiaryData.Catalog.Biomes)
                if (string.Equals(biome.Id, biomeId, StringComparison.Ordinal)) return biome;
            return null;
        }

        private static BossRushMapConfig MapOf(BestiaryBiome biome)
        {
            BossRushMapConfig[] maps = ModBehaviour.GetAllMapConfigs() ?? new BossRushMapConfig[0];
            foreach (BossRushMapConfig map in maps)
                if (map != null && !string.IsNullOrEmpty(map.sceneName) && string.Equals(map.sceneID, biome.Scene, StringComparison.Ordinal)) return map;
            return null;
        }

        private static bool IsIn(string biomeId)
        {
            BestiaryRaid raid = Raid();
            return raid != null && string.Equals(raid.Biome.Id, biomeId, StringComparison.Ordinal);
        }

        private static bool InBase()
        {
            return SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name);
        }

        /// <summary>没有正在进行或正在收拾的场景旅程（三张 Mod 图与竞技场原型的会话；各自的 CanEnter 也按这个互斥）。</summary>
        private static bool NoJourney(ModBehaviour host)
        {
            return host != null && host.GetComponent<TidegateSession>() == null && host.GetComponent<SkyIslandSession>() == null
                && host.GetComponent<LastShiftSession>() == null && host.GetComponent<ArenaPrototypeSession>() == null;
        }

        private static bool SceneReady()
        {
            CharacterMainControl main = CharacterMainControl.Main;
            return !SceneLoader.IsSceneLoading && !LevelManager.LevelInitializing && LevelManager.LevelInited
                && main != null && main.Health != null && !main.Health.IsDead;
        }

        // ---------------- 巢穴 ----------------

        /// <summary>巢穴主：把主角放到这一趟在家的巢穴触发带里（离巢心约 33–60 米、走得到），等它按生产规则在巢里刷出。</summary>
        private static BenchCase LairCase(BestiaryFamily f)
        {
            return new BenchCase
            {
                Id = f.Id + ".lair",
                LabelCn = "传送到巢穴附近，等巢穴主在巢里刷出",
                LabelEn = "Teleport near the lair and wait for its master to appear there",
                Judge = BenchJudge.Auto,
                TimeoutSeconds = 40f,
                Start = run =>
                {
                    BestiaryRaid raid = Raid();
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (raid == null) return NotInRaid;
                    if (player == null) return "没有主角";
                    BestiaryLairs lairs = raid.Lairs;
                    if (lairs.SiteCount == 0) return "这张图没有巢穴";
                    int site = -1;
                    for (int i = 0; site < 0 && i < lairs.SiteCount; i++) if (lairs.HomeAt(i)) site = i;
                    if (site < 0) return "这一趟巢穴主不在家（看岚潮阶段与巢穴信物）：" + lairs.Describe();
                    Vector3 landed;
                    if (!LairLanding(lairs.Center(site), player.transform.position, out landed)) return "巢穴周围找不到走得到的落脚点";
                    player.SetPosition(landed);
                    run.Base0 = lairs.Spawned;
                    run.State = lairs.BodyFailures;
                    return null;
                },
                Probe = run =>
                {
                    BestiaryRaid raid = Raid();
                    if (raid == null) return BenchProbe.Fail(NotInRaid);
                    BestiaryLairs lairs = raid.Lairs;
                    if (lairs.Spawned > run.Base0) return BenchProbe.Pass("巢穴主刷出了（" + lairs.Describe() + "）");
                    if (lairs.BodyFailures > (int)run.State) return BenchProbe.Fail("巢穴主模型没造出来：" + lairs.LastFailure);
                    return BenchProbe.Pending("等巢穴主刷出（" + lairs.Describe() + "）");
                },
            };
        }

        /// <summary>同全自动 lair_approach 的落点：围着巢心按 40 / 50 / 33 / 60 米找可走点，要在触发带里、同一层、和巢心连通。</summary>
        private static bool LairLanding(Vector3 center, Vector3 from, out Vector3 landed)
        {
            landed = center;
            AstarPath astar = AstarPath.active;
            if (astar == null) return false;
            Vector3 away = from - center;
            away.y = 0f;
            float start = away.sqrMagnitude > 0.01f ? Mathf.Atan2(away.z, away.x) : 0f;
            float[] radii = { 40f, 50f, 33f, 60f };
            foreach (float radius in radii)
            {
                for (int k = 0; k < 12; k++)
                {
                    float angle = start + k * Mathf.PI / 6f;
                    NNInfo near = astar.GetNearest(center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius, NNConstraint.Walkable);
                    if (near.node == null) continue;
                    Vector3 point = near.position;
                    float h = Mathf.Sqrt((point.x - center.x) * (point.x - center.x) + (point.z - center.z) * (point.z - center.z));
                    if (h < BestiaryLairRules.TriggerMin + 3f || h > BestiaryLairRules.TriggerMax - 10f || Mathf.Abs(point.y - center.y) > 3.5f) continue;
                    Vector3 resolved;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(center, point, 1.5f, 0f, out resolved)) continue;
                    landed = point;
                    return true;
                }
            }
            return false;
        }

        // ---------------- 包抄 ----------------

        private sealed class FlankRun
        {
            internal readonly SpawnState Spawn = new SpawnState();
            internal bool Arranged, Short;
            internal int Base, Pack;
        }

        /// <summary>
        /// 包抄：后排的要「前面已经有同伴、自己在 30 米内」才绕。先凑齐 FlankPack 只同一家（不够就逐只刷，被上限挡住时有 2 只也照测），
        /// 最近的一只摆到主角跟前 4 米，其余摆到正前方 12 米起的后排，再对后排逐只经 DevTriggerMechanic 触发。
        /// </summary>
        private static BenchCase FlankCase(BestiaryFamily f, string kindCn, string kindEn, string nameCn, string nameEn, bool eyes)
        {
            return new BenchCase
            {
                Id = f.Id + (eyes ? ".flank_look" : ".mech_flank"),
                LabelCn = (eyes ? "看" : string.Empty) + kindCn + "「" + nameCn + "」（凑 " + FlankPack + " 只同伴：1 只在你跟前，其余从后排绕）",
                LabelEn = (eyes ? "Look at " : string.Empty) + kindEn + " \"" + nameEn + "\" (pack of " + FlankPack + ": one in front, the rest circle round)",
                Judge = eyes ? BenchJudge.Eyes : BenchJudge.Auto,
                TimeoutSeconds = 60f,
                EyesCn = "后排的往你身侧 / 背后绕，不是直线冲过来；绕到位后再扑上来",
                EyesEn = "The back ones swing round to your side or back instead of charging straight, then close in",
                Start = run =>
                {
                    BestiaryRaid raid;
                    int index;
                    string why = Locate(f, out raid, out index);
                    if (why != null) return why;
                    run.State = new FlankRun();
                    return null;
                },
                Probe = run =>
                {
                    BestiaryRaid raid;
                    int index;
                    string why = Locate(f, out raid, out index);
                    if (why != null) return BenchProbe.Fail(why);
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (player == null) return BenchProbe.Fail("没有主角");
                    var r = (FlankRun)run.State;
                    if (r.Arranged)
                    {
                        int uses = raid.DevMechanicUses(BestiaryMechanic.Flank);
                        return uses > r.Base ? BenchProbe.Pass("包抄了 " + (uses - r.Base) + " 只（一共 " + r.Pack + " 只同伴" + (r.Short ? "，刷满被上限挡住" : string.Empty) + "）")
                            : BenchProbe.Pending("等后排绕起来");
                    }
                    List<BestiaryMember> pack = Members(f.Id);
                    if (pack.Count < FlankPack && !r.Short)
                    {
                        string spawn = null;
                        if (r.Spawn.LastAt <= 0f || Time.time - r.Spawn.LastAt >= SpawnRetrySeconds) spawn = TrySpawn(raid, f, r.Spawn);
                        if (spawn == null) return BenchProbe.Pending("凑同伴 " + pack.Count + "/" + FlankPack + "：" + r.Spawn.Waiting);
                        if (pack.Count < 2) return BenchProbe.Fail("凑不齐两只同伴：" + spawn);
                        r.Short = true;
                    }
                    r.Pack = pack.Count;
                    Vector3 at = player.transform.position, forward = player.transform.forward, right;
                    forward.y = 0f;
                    forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
                    right = new Vector3(forward.z, 0f, -forward.x);
                    Place(pack[0], at, at + forward * 4f);
                    for (int i = 1; i < pack.Count; i++) Place(pack[i], at, at + forward * (8f + 4f * i) + right * (i % 2 == 0 ? -3f : 3f));
                    r.Base = raid.DevMechanicUses(BestiaryMechanic.Flank);
                    string refused = null;
                    int started = 0;
                    for (int i = 1; i < pack.Count; i++)
                    {
                        string result = raid.DevTriggerMechanic(BestiaryMechanic.Flank, pack[i], player);
                        if (result == null) started++;
                        else refused = result;
                    }
                    r.Arranged = true;
                    return started > 0 ? BenchProbe.Pending("后排 " + started + " 只开始绕") : BenchProbe.Fail("后排一只也没绕：" + refused);
                },
            };
        }

        private static void Place(BestiaryMember m, Vector3 from, Vector3 target)
        {
            if (m == null || m.Character == null) return;
            Vector3 landed;
            if (!SpawnPositionHelper.TryResolveReachableFrom(target, from, 1.5f, 0f, out landed)) landed = target;
            m.Character.SetPosition(landed);
        }
    }
}
#endif
