#if BOSSRUSH_DEV
// ============================================================================
// BestiaryRaidDevProbe.cs - 百兽志出击的 F3 只读观测与测试台辅助（BestiaryRaid 的 partial，整份 Dev 构建）
// ============================================================================
// 2026-12-09 从 BestiaryRaid.cs 原样搬出（之后只加了复审 026 的测试台禁换班标志 devNoShiftFamily）；为的是守住新文件 1200 行预算（LargeFileBudgetGuard）。
// 守卫（BestiaryTestGuideGuard、BestiarySpawnBudgetGuard）把这份和 BestiaryRaid.cs 合起来读。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryRaid
    {
        // ---------------- F3 验收引导的只读观测（Dev 构建） ----------------

        /// <summary>只读（P7 全自动验收读回）：本趟第一只按刷点刷出来的从哪来；某一来源刷出了几只；性能上限；Mod 图报进来的守备槽位数；出没点数。</summary>
        internal BestiaryPointSource FirstSource { get { return firstSource; } }
        internal int SpawnedFrom(BestiaryPointSource source) { return sourceSpawned[(int)source]; }
        internal int CeilingValue { get { return roster.Ceiling.Value; } }
        internal int GarrisonSlots { get { return roster.GarrisonSlots; } }
        // 独立家族用例从空的百兽志名额开始。只收本出击管理的活体，官方角色与正常刷怪上限保留。
        internal void DevResetFamilyTrial()
        {
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i].Member != null && live[i].Member.Alive) Recall(i, live[i]);
        }

        internal IList<CharacterMainControl> DevOfficials { get { return roster.Officials; } }
        internal int DevSpawnedCount { get { return spawned; } }
        internal void DevCollectRecallTargets(List<BestiaryMember> targets)
        {
            int scene;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || !TryPlayerScene(out scene)) return;
            foreach (Live m in live)
            {
                if (m.FarSince >= 0f || m.Member == null || !m.Member.Alive || !FullHealth(m.Member.Character) || !SameScene(m.Scene, scene)) continue;
                if (Vector3.Distance(m.Member.Character.transform.position, player.transform.position) < Biome.RecallDistance)
                    targets.Add(m.Member);
            }
        }
        internal int HauntCount { get { return haunts != null ? haunts.Count : 0; } }

        /// <summary>某处离本趟活着的百兽志怪最近有多远；一只都没有时是 float.MaxValue。只读。</summary>
        internal float DevClearance(Vector3 at)
        {
            float nearest = float.MaxValue;
            foreach (Live m in live)
                if (m.Member != null && m.Member.Alive) nearest = Mathf.Min(nearest, Vector3.Distance(m.Member.Character.transform.position, at));
            return nearest;
        }

        /// <summary>
        /// 全自动「跑远」找落点（只读）：候选是调用方给的几处，再追加本趟玩家所在子场景的刷点；先只看和 from 连通的（A* 同一连通区），
        /// 挑离活着的百兽志怪最远的一处；都不连通（主角站在台面上，吸不上导航面）时不看连通再挑一遍。
        /// </summary>
        internal void DevFarthestLanding(Vector3 from, List<Vector3> candidates, out Vector3 best, out float clearance, Vector3? subject = null)
        {
            int scene;
            if (TryPlayerScene(out scene))
                foreach (BestiaryPoint p in haunts ?? roster.Points)
                    if (SameScene(p.Scene, scene)) candidates.Add(p.Position);
            best = from;
            clearance = -1f;
            for (int pass = 0; pass < (subject.HasValue ? 1 : 2) && clearance < 0f; pass++)
                foreach (Vector3 at in candidates)
                {
                    Vector3 landed = at;
                    if (pass == 0 && !SpawnPositionHelper.TryResolveReachableFrom(at, from, 3f, 0f, out landed)) continue;
                    float c = subject.HasValue ? Vector3.Distance(subject.Value, landed) : DevClearance(landed);
                    if (c <= clearance) continue;
                    clearance = c;
                    best = landed;
                }
        }

        /// <summary>把这一趟的点数、刷怪与预算情况填进引导快照。只读，不改任何状态。</summary>
        internal void DevObserve(ref BestiaryGuideSnapshot s)
        {
            s.RaidOpen = true;
            s.Frozen = frozen;
            s.Spawned = spawned;
            for (int i = 0; i < families.Count; i++)
            {
                // 01b 只看普通家族：夜行、天气、稀有、精英要各自的场景才出，由 07a–07d 单独验。
                if (families[i].Slot == BestiarySlot.Common)
                {
                    s.FamiliesTotal++;
                    if (spawnedByFamily[i] > 0) s.FamiliesSeen++;
                }
                s.Dead += downByFamily[i];
                s.Recalled += recalledByFamily[i];
            }
            s.LootDown = lootUsed;
            s.NoLootDown = noLootDown;
            // 刚倒下、下一秒才清点的也算倒下（官方 Health.DestroyOnDead 之后身份标记可能已经是空引用）。
            foreach (Live m in live)
            {
                if (m.Member == null || !m.Member.Alive)
                {
                    s.Dead++;
                    continue;
                }
                // 窝里出来的不占同时存活上限，单独计（2026-12-19 改固定栖息地）。
                if (m.Habitat >= 0) s.HabitatAlive++;
                else s.Alive++;
                if (!Team.IsEnemy(m.Member.Character.Team, Teams.player)) s.NotHostile++;
            }
            s.Dens = habitats.Count;
            CharacterMainControl main = CharacterMainControl.Main;
            s.NearestDen = main != null ? habitats.DevNearest(main.transform.position) : -1f;
            s.DenRadius = habitats.Radius;
            s.AliveCap = aliveCap;
            s.LastSpawnDistance = lastSpawnDistance;
            s.RingMin = Biome.RingMin;
            s.RingMax = Biome.RingMax;
            s.RecallDistance = Biome.RecallDistance;
            s.LootBudget = lootBudget;
            s.LootUsed = lootUsed;
            s.OfficialAlive = census.OfficialAlive;
            s.OfficialActive = census.OfficialActive;
            s.OfficialCeiling = roster.Ceiling.Value;
            s.Active = census.Active + census.HabitatActive;
            s.OverTicks = overTicks;
            s.Officials = roster.Officials.Count;
            s.Points = roster.Points.Count;
            s.SampledPoints = roster.SampledPoints;
            s.Unreachable = unreachable;
            s.Block = lastBlock;
            s.BiomeId = Biome.Id;
            s.AtNight = context.AtNight;
            s.Indoor = context.Indoor;
            s.Weather = context.Weather;
            s.Scenario = BestiaryRuntimeModule.DevScenario;
            s.RareHere = RareHere || context.RareAlways;
            s.NightSpawned = slotSpawned[(int)BestiarySlot.Night];
            s.WeatherSpawned = slotSpawned[(int)BestiarySlot.Weather];
            s.RareSpawned = slotSpawned[(int)BestiarySlot.Rare];
            s.EliteSpawned = slotSpawned[(int)BestiarySlot.Elite];
            s.FollowersSpawned = followersSpawned;
            ecology.DevObserve(ref s);
        }

        /// <summary>某个家族这一趟：还活着的与已经倒下的（收回的不算倒下）。</summary>
        internal void DevCountFamily(int index, out int alive, out int dead)
        {
            alive = 0;
            dead = downByFamily[index];
            foreach (Live m in live)
            {
                if (m.Family != index) continue;
                if (m.Member != null && m.Member.Alive) alive++;
                else dead++;
            }
        }

        /// <summary>这一趟参与抽取的家族（引导按它列读数）。</summary>
        internal IList<BestiaryFamily> DevFamilies { get { return families; } }

        /// <summary>测试台单刷的家族下标：紧接着的那次 Spawn 同步段里取走并清空，刷成的那只标 DevNoShift（不按时段 / 天气换班）。</summary>
        private int devNoShiftFamily = -1;

        /// <summary>
        /// 百兽志全自动验收 spawn：在主角前方约 <paramref name="meters"/> 米刷一只指定家族，跳过挑家族的概率、槽位与环带；
        /// 普通试刷与编队遵守官方起刷距离；仅持有验收写门的展示步骤可在近景创建单体，仍检查预算和在途。
        /// 发起了返回 null，没发起返回原因。精英照常带手下。
        /// </summary>
        internal string DevSpawnFamily(string familyId, float meters, bool showcase = false,
            Func<bool> currentTrial = null, Action<bool> completed = null, Vector3? trialPosition = null)
        {
            if (disposed) return "raid_closed";
            int pick = -1;
            for (int i = 0; i < families.Count; i++)
                if (string.Equals(families[i].Id, familyId, StringComparison.Ordinal)) { pick = i; break; }
            if (pick < 0) return "family_not_in_this_biome";
            if (basesByFamily[pick].Count == 0) return "family_has_no_base";
            CharacterMainControl player = CharacterMainControl.Main;
            int playerScene;
            if (player == null || !TryPlayerScene(out playerScene)) return "no_player_scene";
            // 主角倒下后 Spawn 的 TrySpawnPlayer 必然失败、当场丢弃：直接报出来，不再让调用方等成 spawn_discarded。
            if (player.Health == null || player.Health.IsDead) return "player_dead";
            BestiarySpawnBlock block = SpawnBlockNow();
            if (block != BestiarySpawnBlock.None) return "blocked_" + block;
            Vector3 at = player.transform.position, forward = player.transform.forward;
            // 锚点吸不上导航面时下面每个候选都判不可达；单独报出来，调用方把主角挪回可走面再试。
            if (!SpawnPositionHelper.IsReachableAnchor(at)) return "player_off_navmesh";
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            string gate;
            if (showcase && !F3GameplayValidationRunner.AutotestWriteAllowed(out gate)) return gate;
            if (showcase && (currentTrial == null || !currentTrial())) return "showcase_ended";
            if (trialPosition.HasValue && (currentTrial == null || !currentTrial()
                || !F3GameplayValidationRunner.AutotestWriteAllowed(out gate))) return "trial_ended";
            // 领队先在通常距离等生产管线补齐手下。普通展示目标就近刷；首刷、性能、自然生态仍用原距离。
            bool close = showcase && families[pick].PackFamily == null;
            Camera camera = !close ? null : GameCamera.Instance != null ? GameCamera.Instance.renderCamera : Camera.main;
            if (close && camera != null)
            {
                Vector3 heading = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
                if (heading.sqrMagnitude > 0.01f) forward = heading.normalized;
            }
            float minimum = close ? 3f : BestiaryRules.OfficialMinSpawnDistance;
            float distance = close ? 6f : Mathf.Max(meters, minimum + 2f);
            float min = minimum * minimum;
            // 候选：整圈八个方向（每 45°，前方优先、左右交替，连续展示多个演员时错开首选方位），每个方向先试主角同高的点，
            // 再试从上方往下打到地面的点（坡地、台阶上同高点吸不上导航面）；之后是本趟同子场景的刷点，按离要的距离远近排。
            // 2026-12-01 实机：普通试刷只试前方 ±140° 同高点，室内与坡地 11 步 no_reachable_point，同时自然刷怪在官方刷点照常刷出。
            var candidates = new List<Vector3>(24);
            if (trialPosition.HasValue) candidates.Add(trialPosition.Value);
            int ground = GameplayDataSettings.Layers.groundLayerMask;
            for (int k = 0; k < 8; k++)
            {
                int direction = close ? (k + attempts % 3) % 8 : k;
                float angle = ((direction + 1) / 2) * (direction % 2 == 0 ? 1f : -1f) * 45f;
                Vector3 raw = at + Quaternion.Euler(0f, angle, 0f) * forward * distance;
                candidates.Add(raw);
                RaycastHit hit;
                if (Physics.Raycast(raw + Vector3.up * SampleRayHeight, Vector3.down, out hit, SampleRayHeight * 2f, ground, QueryTriggerInteraction.Ignore)
                    && Mathf.Abs(hit.point.y - raw.y) > 0.5f) candidates.Add(hit.point);
            }
            int directional = candidates.Count;
            var points = new List<Vector3>();
            foreach (BestiaryPoint p in haunts ?? roster.Points)
            {
                float d2 = (p.Position - at).sqrMagnitude;
                if (SameScene(p.Scene, playerScene) && d2 >= min && (!close || d2 <= 81f)) points.Add(p.Position);
            }
            points.Sort((a, b) => Mathf.Abs(Vector3.Distance(a, at) - distance).CompareTo(Mathf.Abs(Vector3.Distance(b, at) - distance)));
            for (int i = 0; i < points.Count && i < 16; i++) candidates.Add(points[i]);
            for (int k = 0; k < candidates.Count; k++)
            {
                Vector3 position;
                if (!SpawnPositionHelper.TryResolveReachableFrom(candidates[k], at, 1.5f, 0f, out position)
                    || (position - at).sqrMagnitude < min) continue;
                if (close && (Vector3.Distance(position, at) > 9f || Mathf.Abs(position.y - at.y) > 2f)) continue;
                // 刷点兜底不在画面里也收：取景由执行器移动主角完成。
                if (close && k < directional && !F3GameplayValidationRunner.BestiaryPointInView(camera, position + Vector3.up * 0.8f)) continue;
                attempts++;
                BestiaryFamily family = families[pick];
                int packSize = (family.Slot == BestiarySlot.Elite || family.Slot == BestiarySlot.Lair) && packIndex[pick] >= 0
                    ? Math.Max(0, BestiaryRules.PackSize(Seed, attempts, family.PackMin, family.PackMax, context.Room)) : 0;
                if (showcase && family.PackFamily != null && packSize < 1) return "blocked_pack_room";
                if (family.Slot == BestiarySlot.Lair)
                {
                    if (!lairs.PrepareBody()) return lairs.LastFailure ?? "lair_retry_pending";
                    lairs.BeginSpawn(-1);
                }
                devNoShiftFamily = pick;
                Spawn(pick, PickSource(pick), position, playerScene, Facing(at, position), null, packSize,
                    minimumDistance: minimum, completed: completed, stillRequested: currentTrial);
                return null;
            }
            return "no_reachable_point";
        }

        /// <summary>只读：这一趟某一类招式放过几次（全自动验收判「这个家族的招式放出来了」）。</summary>
        internal int DevAbilityUses(BestiaryAbilityKind kind) { return ecology.DevAbilityUses(kind); }

        internal string Describe()
        {
            var sb = new StringBuilder();
            sb.Append(L10n.T("群系：", "Biome: ")).Append(L10n.T(Biome.NameCN, Biome.NameEN))
                .Append(L10n.T("　种子 ", "  seed ")).Append(Seed);
            if (BestiaryData.UsingFallback) sb.Append(L10n.T("　（数据表读取失败，用的是内置兜底）", "  (data file failed, using built-in fallback)"));
            if (frozen) sb.Append(L10n.T("　（有模式占了地图，已停止刷怪）", "  (a mode took the map, spawning stopped)"));
            sb.Append('\n').Append(context.AtNight ? L10n.T("夜里", "Night") : L10n.T("白天", "Day"))
                .Append(L10n.T("　天气 ", "  weather ")).Append(WeatherName(context.Weather))
                .Append(context.Indoor ? L10n.T("　室内", "  indoors") : L10n.T("　户外", "  outdoors"))
                .Append(L10n.T("　本趟稀有：", "  rare this raid: ")).Append(RareHere ? L10n.T("在", "yes") : L10n.T("不在", "no"));
            if (BestiaryRuntimeModule.DevScenario != BestiaryDevScenario.None)
                sb.Append(L10n.T("　引导场景：", "  guide scenario: ")).Append(ScenarioName(BestiaryRuntimeModule.DevScenario));
            sb.Append('\n').Append(L10n.T("醒着：官方 ", "Awake: official ")).Append(census.OfficialActive)
                .Append(L10n.T(" + 百兽志 ", " + Bestiary ")).Append(census.Active)
                .Append(L10n.T(" / 上限 ", " / cap ")).Append(roster.Ceiling.Value)
                .Append(L10n.T("（原版本趟最挤处）", " (vanilla's most crowded spot this raid)"))
                .Append(L10n.T("　超出 ", "  over ")).Append(overTicks).Append(L10n.T(" 秒", " s"));
            sb.Append('\n').Append(L10n.T("刷出 ", "Spawned ")).Append(spawned)
                .Append(L10n.T("　掉落预算 ", "  loot budget ")).Append(lootUsed).Append('/').Append(lootBudget)
                .Append(L10n.T("　倒下：掉箱 ", "  down: with box ")).Append(lootUsed)
                .Append(L10n.T("、不掉箱 ", ", no box ")).Append(noLootDown)
                .Append(L10n.T("　刷点 ", "  points ")).Append(roster.Points.Count)
                .Append(L10n.T("（环上取的 ", " (sampled ")).Append(roster.SampledPoints).Append(L10n.T("）", ")"))
                .Append(L10n.T("　走不到 ", "  unreachable ")).Append(unreachable);
            for (int i = 0; i < families.Count; i++)
            {
                int alive, dead;
                DevCountFamily(i, out alive, out dead);
                sb.Append('\n').Append(L10n.T(families[i].NameCN, families[i].NameEN)).Append(SlotTag(families[i].Slot))
                    .Append(L10n.T("：存活 ", ": alive ")).Append(alive)
                    .Append(L10n.T("，倒下 ", ", down ")).Append(dead).Append(L10n.T("，收回 ", ", recalled ")).Append(recalledByFamily[i]);
            }
            return sb.ToString();
        }

        private static string WeatherName(BestiaryWeather weather)
        {
            switch (weather)
            {
                case BestiaryWeather.Clear: return L10n.T("晴", "clear");
                case BestiaryWeather.Wet: return L10n.T("雨雪", "rain / snow");
                case BestiaryWeather.Storm: return L10n.T("暴风", "storm");
                default: return L10n.T("读不到", "unknown");
            }
        }

        private static string ScenarioName(BestiaryDevScenario scenario)
        {
            switch (scenario)
            {
                case BestiaryDevScenario.Night: return L10n.T("当夜里", "treat as night");
                case BestiaryDevScenario.Weather: return L10n.T("按天气家族要的天气、当户外", "weather family's weather, outdoors");
                case BestiaryDevScenario.Rare: return L10n.T("稀有必在、优先刷稀有", "rare present, rare first");
                case BestiaryDevScenario.Elite: return L10n.T("优先刷精英", "elite first");
                default: return L10n.T("无", "none");
            }
        }

        private static string SlotTag(BestiarySlot slot)
        {
            switch (slot)
            {
                case BestiarySlot.Night: return L10n.T("（夜行）", " (night)");
                case BestiarySlot.Weather: return L10n.T("（天气）", " (weather)");
                case BestiarySlot.Rare: return L10n.T("（稀有）", " (rare)");
                case BestiarySlot.Elite: return L10n.T("（精英）", " (elite)");
                case BestiarySlot.Mimic: return L10n.T("（拟态）", " (mimic)");
                default: return string.Empty;
            }
        }
    }
}
#endif
