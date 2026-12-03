#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP9.cs - 百兽志全自动验收里 P9「小动物与钓鱼彩蛋」的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的动词 / 断言分派转进来（步骤 id BEST_AUTO_P9_，清单 M_BESTIARY_91–98；计划 13.9）。
// 一个出击阶段 p9_farm（农场镇，进图前用 P6 的 bestiary_phase:1 只在内存里切到岚潮后）：
//   assert:p9_critters_open:<群系>  小动物这一趟开了：群系对、每趟 4–6 只的名额、冠菌蚓掷骰按生产判据
//   p9_critter_spawn:<只数>[:golden] 在主角身边（受惊半径外、一屏以内）马上放几只（不等节拍；golden 强制金色），读数核同屏不超过 6 只
//   assert:p9_critters              场上的都是轻量物体（没有官方角色、不是百兽志成员），同屏 ≤ 6
//   p9_critter_cap                  再要 10 只：同屏封顶 6 只
//   p9_critter_flee                 把一只挪到主角 4 m 内：受惊逃跑计数 +1、它在跑
//   p9_critter_down:<normal|golden> 以主角为来源打倒一只（金色优先打场上已有的）：生肉 1（金色另掉金毛团）、百兽志击杀 +1、记为见过、地上有那几件
//   p9_goto:<spot|worm>             把主角放到农场镇钓点 / 冠菌蚓出没点旁（落点取 A* 最近的可走点）
//   p9_worm_force                   不管掷骰与时段，这一趟强制放出冠菌蚓（主角要在钓点那个子场景里）：探着头、能捧、读条约 1 秒
//   p9_worm_run                     当作主角在旁边跑（只改盲听那一个输入）→ 钻土、交互不亮；停跑满 8 秒 → 探头
//   p9_worm_pickup                  完成交互：新物品进背包，满包时出现在脚边的官方拾取体；核实后收回本次原件。
//   p9_worm_kill                    再放一条并打死：击杀 +1、地上不多任何东西
//   p9_fish:<饵>:<bite|cancel>:<期望> 在 FishingPoint_7 的官方钓鱼动作上替官方走「落钩 → 等鱼 / 收竿」（生产 BeforeOfficialSpawn 与 Step），
//                                   饵是脱离背包单独造的一叠 2 个；期望 official / cancelled / fizzle / champion，扣饵数逐项核。
//                                   饵 crownworm = 冠菌蚓；normal = 百兽志种子诱饵，代表「不是冠菌蚓的饵」（判档只看是不是冠菌蚓，不认官方鱼饵编号）。
//                                   期望 fizzle 而前提其实满足（测试档真的打赢过征程、场上没有冠军之影）时不抛竿，记 SKIP
//   p9_fish_redmoon                 赤月夜第 2 档：P8 未合并，记 SKIP
//   p9_campaign_beaten:<on|off>     只在内存里把「征程里打赢过冠军之影」临时设为已完成 / 未完成（不写征程存档）
//   p9_champion_enrage              主角走到钓点 40 m 外 → 控制器记「场地激怒=True」；走回 → 「场地激怒=False」（数日志行）
//   p9_champion_kill                以主角为来源打倒钓出来的那只：倒下 +1、百兽志目录外 Boss 击杀 +1
//   p9_codex:<小动物>              图鉴百兽志页签：小动物栏画全 19 张、这一种的详情开着（关图鉴用 P1 的 codex_close）
//   assert:p9_critter_portraits     小动物立绘都在包里（缺一张 FAIL，页签只画空框）
//   p9_restore                      撤掉本包的内存覆盖、清场（小动物、钓出来的冠军之影；冠菌蚓随出图收掉），读数核干净
// 写入纪律：会写状态的动词第一句过 AutotestWriteAllowed；小动物击杀、见过与冠军之影击杀写进专用测试档的百兽志存档缓存，
// 由 P1 阶段的 ledger_restore 按开跑前的快照整份换回（p1_ledger 排在本阶段之后）。
// 不真的抛竿：官方钓鱼要手持鱼竿、挂饵、在钓点读条后再等 3–9 秒，全自动走不稳；这里替官方调同两处写入点后面的生产方法，
// 两个 Harmony 前缀本身只转一行，由 tests/BestiaryFishingGuard.py 逐字钉。真抛竿（含浮漂、收竿动画、提示）留给 M_BESTIARY_98 人工。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>小动物放在主角身边多远（米）：在受惊半径（站着 8 m）外，放下来先不跑；一屏约 28×20 m，多半在画面里。</summary>
        private const float BestiaryP9SpawnMin = 8.5f, BestiaryP9SpawnMax = 12f;
        /// <summary>挪到主角身边多近（米）：走着也会惊（受惊半径 8 m）。</summary>
        private const float BestiaryP9StartleMeters = 4f;
        /// <summary>打倒后等多久再收集地上的掉落（秒，真实时间）；收集半径。</summary>
        private const float BestiaryP9DropSettleSeconds = 1.5f, BestiaryP9DropRadius = 6f;
        /// <summary>冠军之影最多等多久升起来（秒，真实时间，含工厂异步）；暴怒要在场外连续 1.2 秒，给足。</summary>
        private const float BestiaryP9ChampionWaitSeconds = 20f, BestiaryP9EnrageWaitSeconds = 3.5f;
        private const string BestiaryP9EnragedLine = "场地激怒=True", BestiaryP9CalmedLine = "场地激怒=False";

        #region 动词

        private static BestiaryCritterRuntime BestiaryP9Critters()
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module != null ? module.Critters : null;
        }

        private static BestiaryFishingRuntime BestiaryP9Fishing()
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module != null ? module.Fishing : null;
        }

        /// <summary>
        /// p9_critter_spawn:&lt;只数&gt;[:golden]：在主角身边马上放几只（生产 Spawn，不占本趟名额；golden 强制金色）。
        /// 同屏放不下这么多时先撤掉场上的（不算打倒、不掉东西）。
        /// </summary>
        private IEnumerator BestiaryP9CritterSpawn(F3AutotestStepRecord record, int count, bool golden)
        {
            string label = "p9_critter_spawn:" + count + (golden ? ":golden" : string.Empty), gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            if (critters == null || !critters.Open) { AutotestFail(record, label, critters == null ? "bestiary_module_missing" : "critters_not_open", null, true); yield break; }
            count = Mathf.Clamp(count, 1, BestiaryCritterRules.MaxOnScreen);
            int cleared = 0;
            if (critters.Alive + count > BestiaryCritterRules.MaxOnScreen) { cleared = critters.Alive; critters.DevClear(); }
            int made = critters.DevSpawnNear(count, BestiaryP9SpawnMin, BestiaryP9SpawnMax, golden, null);
            if (made < 1 && critters.Alive > 0)
            {
                // 场上已有几只时，身边一圈的空位常被 6 m 间距占满（实机 5 只在场、金色那只 made=0）：撤掉场上的（不算打倒、不掉东西）再放一次。
                cleared += critters.Alive;
                critters.DevClear();
                made = critters.DevSpawnNear(count, BestiaryP9SpawnMin, BestiaryP9SpawnMax, golden, null);
            }
            yield return WaitAutotestReal(1f);
            int goldenAlive = 0;
            for (int i = 0; i < critters.Alive; i++)
            {
                string id;
                Vector3 at;
                bool fleeing, g;
                if (critters.DevRead(i, out id, out at, out fleeing, out g) && g) goldenAlive++;
            }
            string reason = made < 1 ? "no_critter_spawned:" + (critters.LastBodyFailure ?? "no_ground")
                : critters.Alive > BestiaryCritterRules.MaxOnScreen ? "over_screen_cap" : golden && goldenAlive < 1 ? "golden_not_golden" : null;
            record.Assertions.Add(AutotestBool(label, reason == null, reason,
                "made=" + made + ",cleared=" + cleared + ",golden_alive=" + goldenAlive + "," + critters.DevDescribe()));
        }

        /// <summary>p9_critter_cap：再要 10 只，同屏封顶 6 只。地面不够放不满 6 只时 SKIP。</summary>
        private void BestiaryP9CritterCap(F3AutotestStepRecord record)
        {
            const string label = "p9_critter_cap";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            if (critters == null || !critters.Open) { AutotestFail(record, label, "critters_not_open", null, true); return; }
            int made = critters.DevSpawnNear(10, BestiaryP9SpawnMin, BestiaryP9SpawnMax + 8f, false, null);
            string metrics = "asked=10,made=" + made + ",alive=" + critters.Alive + ",cap=" + BestiaryCritterRules.MaxOnScreen;
            if (critters.Alive > BestiaryCritterRules.MaxOnScreen) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "over_screen_cap", metrics)); return; }
            if (critters.Alive < BestiaryCritterRules.MaxOnScreen) { record.Assertions.Add(AutotestAssertion(label, "SKIP", "not_enough_ground_for_six", metrics)); return; }
            record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
        }

        /// <summary>p9_critter_flee：把一只没在跑的挪到主角 4 m 内，等一拍：受惊计数 +1、它在跑（飞的可能已经飞走）。</summary>
        private IEnumerator BestiaryP9CritterFlee(F3AutotestStepRecord record)
        {
            const string label = "p9_critter_flee";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            CharacterMainControl player = CharacterMainControl.Main;
            if (critters == null || player == null) { AutotestFail(record, label, "critters_or_player_missing", null, true); yield break; }
            int pick = -1;
            string id = null;
            Vector3 at = Vector3.zero;
            for (int i = 0; i < critters.Alive && pick < 0; i++)
            {
                bool fleeing, golden;
                if (critters.DevRead(i, out id, out at, out fleeing, out golden) && !fleeing) pick = i;
            }
            if (pick < 0) { AutotestFail(record, label, "no_calm_critter", critters.DevDescribe(), true); yield break; }
            Vector3 want;
            if (!FieldAdventureSupport.TryFindGround(player.transform.position, BestiaryP9StartleMeters - 1.5f, BestiaryP9StartleMeters, out want))
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "no_ground_within_4m", critters.DevDescribe()));
                yield break;
            }
            int fled0 = critters.Fled;
            critters.DevPlace(pick, want);
            yield return WaitAutotestReal(1.5f);
            string id1;
            Vector3 at1;
            bool fleeing1, golden1;
            bool still = critters.DevRead(pick, out id1, out at1, out fleeing1, out golden1) && id1 == id;
            float dist = still ? Vector3.Distance(at1, player.transform.position) : -1f;
            bool ok = critters.Fled > fled0 && (!still || fleeing1 || dist > BestiaryP9StartleMeters + 1f);
            record.Assertions.Add(AutotestBool(label, ok, critters.Fled == fled0 ? "not_startled" : "startled_but_not_moving",
                "critter=" + id + ",fled=" + fled0 + "->" + critters.Fled + ",still=" + still + ",fleeing=" + fleeing1
                + ",dist=" + dist.ToString("F1", CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// p9_critter_down:&lt;normal|golden&gt;：金色的先在身边放一只；以主角为来源一下打倒（走官方 DamageReceiver.Hurt）。
        /// 断言：倒下 +1、掉 1 件（金色 2 件）、地上有生肉（金色另有金毛团）、百兽志击杀 +1、记为见过。
        /// </summary>
        private IEnumerator BestiaryP9CritterDown(F3AutotestStepRecord record, string which)
        {
            string label = "p9_critter_down:" + which, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            CharacterMainControl player = CharacterMainControl.Main;
            if (critters == null || player == null || !critters.Open) { AutotestFail(record, label, "critters_not_open", null, true); yield break; }
            bool golden = which == "golden";
            int pick = BestiaryP9Find(critters, golden);
            if (pick < 0 && golden)
            {
                // 场上没有金色的：先放一只（同屏满了先撤掉场上的，不算打倒、不掉东西）。
                if (critters.Alive >= BestiaryCritterRules.MaxOnScreen) critters.DevClear();
                if (critters.DevSpawnNear(1, BestiaryP9SpawnMin, BestiaryP9SpawnMax, true, null) < 1) { AutotestFail(record, label, "golden_not_spawned:" + (critters.LastBodyFailure ?? "no_ground"), null, true); yield break; }
                yield return WaitAutotestReal(0.5f);
                pick = BestiaryP9Find(critters, true);
            }
            string id = null;
            Vector3 at = Vector3.zero;
            bool fleeingNow, goldenNow;
            if (pick >= 0 && !critters.DevRead(pick, out id, out at, out fleeingNow, out goldenNow)) pick = -1;
            DamageReceiver receiver = pick >= 0 ? critters.DevReceiver(pick) : null;
            if (receiver == null) { AutotestFail(record, label, "no_" + which + "_critter", critters.DevDescribe(), true); yield break; }
            int downed0 = critters.Downed, kills0 = BestiaryLedger.Kills(id);
            HashSet<int> before = BestiaryP9PickupIds(at, 30f);
            bool hit;
            try
            {
                var damage = new DamageInfo(player);
                damage.damageValue = 99999f;
                damage.ignoreArmor = true;
                damage.damagePoint = at;
                hit = receiver.Hurt(damage);
            }
            catch (Exception e) { AutotestFail(record, label, "hurt_threw:" + e.GetType().Name, null, true); yield break; }
            yield return WaitAutotestReal(BestiaryP9DropSettleSeconds);
            Dictionary<int, int> found = BestiaryP9NewPickups(at, BestiaryP9DropRadius, before);
            int meat, fluff;
            found.TryGetValue(BestiaryItemIds.RawMeat, out meat);
            found.TryGetValue(BestiaryItemIds.GoldenFluff, out fluff);
            int want = golden ? 2 : 1;
            bool seen = BestiaryLedger.Data != null && BestiaryLedger.Data.SeenCritters.Contains(id);
            bool counted = critters.Downed == downed0 + 1 && BestiaryLedger.Kills(id) == kills0 + 1 && seen;
            bool dropped = critters.LastDropCount == want && critters.LastDropGolden == golden && meat >= 1 && (golden ? fluff >= 1 : fluff == 0);
            string metrics = "critter=" + id + ",hit=" + hit + ",downed=" + downed0 + "->" + critters.Downed + ",kills=" + kills0 + "->" + BestiaryLedger.Kills(id)
                + ",seen=" + seen + ",drop_count=" + critters.LastDropCount + ",raw_meat=" + meat + ",golden_fluff=" + fluff;
            if (counted) _autotest.LastKilled++;
            record.Assertions.Add(AutotestBool(label + ":ledger", counted, !seen ? "not_marked_seen" : "critter_kill_not_counted", metrics));
            record.Assertions.Add(AutotestBool(label + ":drop", dropped, "critter_drop_wrong", metrics));
        }

        /// <summary>p9_goto:&lt;spot|worm&gt;：主角落到农场镇钓点 / 冠菌蚓出没点旁，等子场景切过来。</summary>
        private IEnumerator BestiaryP9Goto(F3AutotestStepRecord record, string where)
        {
            Vector3 target = where == "worm"
                ? new Vector3(BestiaryCritterRules.CrownwormX, BestiaryCritterRules.CrownwormY, BestiaryCritterRules.CrownwormZ)
                : new Vector3(BestiaryFishingRules.FarmSpotX, BestiaryFishingRules.FarmSpotY, BestiaryFishingRules.FarmSpotZ);
            Vector3 landed;
            string why, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "action:p9_goto:" + where, gate, null, true); yield break; }
            if (!BestiaryTeleportNear(target, where == "worm" ? 8f : 5f, out landed, out why))
            {
                AutotestFail(record, "action:p9_goto:" + where, why, null, true);
                yield break;
            }
            record.Notes.Add("p9_goto=" + where + ",landed=" + landed.ToString("F1"));
            yield return WaitAutotestReal(2.5f);
        }

        /// <summary>p9_worm_force：这一趟强制放出冠菌蚓；断言探着头、能捧、交互读条约 1 秒（官方私有字段写进去了）。</summary>
        private void BestiaryP9WormForce(F3AutotestStepRecord record)
        {
            const string label = "p9_worm_force";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            BestiaryCritter worm = BestiaryData.Catalog != null ? BestiaryCatalog.CritterOf(BestiaryData.Catalog, BestiaryCatalog.CrownwormId) : null;
            CharacterMainControl player;
            Scene scene;
            if (critters == null || worm == null || !FieldAdventureSupport.TryGetRaid(_host, out player, out scene))
            {
                AutotestFail(record, label, critters == null ? "bestiary_module_missing" : worm == null ? "crownworm_not_in_catalog" : "not_in_raid", null, true);
                return;
            }
            BestiaryCrownworm w = critters.Crownworm;
            if (!string.Equals(scene.name, BestiaryFishingRules.FarmSpotScene, StringComparison.Ordinal))
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "player_not_in_farm_spot_scene", "scene=" + scene.name));
                return;
            }
            bool present = w.DevForce(worm, player, scene, Time.time);
            float seconds = w.DevPickupSeconds;
            string metrics = "scene=" + scene.name + ",at=" + w.Position.ToString("F1") + ",state=" + w.State + ",pickable=" + w.Pickable
                + ",interact_seconds=" + seconds.ToString("F2", CultureInfo.InvariantCulture) + "," + w.DevDescribe();
            string reason = !present ? "crownworm_not_spawned:" + (w.LastFailure ?? "-") : !w.Pickable ? "not_pickable"
                : Mathf.Abs(seconds - BestiaryCritterRules.PickupSeconds) > 0.05f ? "interact_time_not_written" : null;
            record.Assertions.Add(AutotestBool(label, reason == null, reason, metrics));
        }

        /// <summary>p9_worm_run：当作主角在 6 m 内跑 → 钻土、交互不亮；停跑满 8 秒（主角还站在旁边）→ 探头、能捧。</summary>
        private IEnumerator BestiaryP9WormRun(F3AutotestStepRecord record)
        {
            const string label = "p9_worm_run";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            BestiaryCrownworm w = critters != null ? critters.Crownworm : null;
            if (w == null || !w.Present) { AutotestFail(record, label, "crownworm_not_present", null, true); yield break; }
            Vector3 landed;
            string why;
            if (!BestiaryTeleportNear(w.Position, 6f, out landed, out why)) { AutotestFail(record, label, why, null, true); yield break; }
            int burrows0 = w.Burrows, emerges0 = w.Emerges;
            w.DevRunning = true;
            yield return WaitAutotestReal(1f);
            bool burrowed = w.State == BestiaryCrownwormState.Burrowed && w.Burrows == burrows0 + 1 && !w.DevPickupLit;
            w.DevRunning = false;
            record.Assertions.Add(AutotestBool(label + ":burrow", burrowed, "did_not_burrow_on_running", "state=" + w.State + ",burrows=" + burrows0 + "->" + w.Burrows
                + ",lit=" + w.DevPickupLit));
            yield return WaitAutotestReal(BestiaryCritterRules.EmergeAfter + 1.5f);
            bool emerged = w.State == BestiaryCrownwormState.Out && w.Emerges == emerges0 + 1 && w.Pickable;
            record.Assertions.Add(AutotestBool(label + ":emerge", emerged, "did_not_emerge_when_quiet", "state=" + w.State + ",emerges=" + emerges0 + "->" + w.Emerges
                + ",pickable=" + w.Pickable));
        }

        /// <summary>p9_worm_pickup：按交互前的背包容量核对新原件的去向，再收回这条冠菌蚓。</summary>
        private void BestiaryP9WormPickup(F3AutotestStepRecord record)
        {
            const string label = "p9_worm_pickup";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            BestiaryCrownworm w = critters != null ? critters.Crownworm : null;
            if (w == null || !w.Pickable) { AutotestFail(record, label, w == null ? "crownworm_missing" : "not_pickable", w != null ? w.DevDescribe() : null, true); return; }
            CharacterMainControl player = CharacterMainControl.Main;
            Inventory pack = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (pack == null) { AutotestFail(record, label, "no_player_pack", null, true); return; }
            int slot = pack.GetFirstEmptyPosition();
            bool room = slot >= 0 && slot < pack.Capacity;
            string where0, where1, where2;
            int owned0 = CountOwnedItems(BestiaryItemIds.CrowncapWorm, out where0), pickups0 = w.Pickups;
            Item caught = w.OnPickedUp();
            int owned1 = CountOwnedItems(BestiaryItemIds.CrowncapWorm, out where1);
            bool inPack = caught != null && caught.InInventory == pack;
            InteractablePickup ground = BestiaryCrownworm.GroundPickup(caught);
            bool nearby = ground != null && (ground.transform.position - player.transform.position).sqrMagnitude <= 9f;
            bool routed = caught != null && caught.TypeID == BestiaryItemIds.CrowncapWorm && caught.StackCount == 1
                && (room ? inPack && owned1 == owned0 + 1 : nearby && owned1 == owned0);
            bool picked = routed && w.Pickups == pickups0 + 1 && w.Done && !w.Present;
            if (caught != null)
            {
                caught.AgentUtilities.ReleaseActiveAgent();
                caught.Detach();
                caught.DestroyTree();
            }
            int owned2 = CountOwnedItems(BestiaryItemIds.CrowncapWorm, out where2);
            string reason = !routed ? (room ? "not_in_backpack" : "full_pack_drop_missing") : "still_present_after_pickup";
            record.Assertions.Add(AutotestBool(label, picked, reason, "room=" + room + ",in_pack=" + inPack + ",ground_nearby=" + nearby
                + ",owned=" + owned0 + "(" + where0 + ")->" + owned1 + "(" + where1 + "),pickups=" + pickups0 + "->" + w.Pickups + ",done=" + w.Done + ",present=" + w.Present));
            bool reclaimed = caught != null && caught.IsBeingDestroyed && BestiaryCrownworm.GroundPickup(caught) == null && owned2 == owned0;
            record.Assertions.Add(AutotestBool(label + ":reclaim", reclaimed, "crownworm_not_reclaimed", "owned=" + owned2 + "(" + where2 + ")"));
        }

        /// <summary>p9_worm_kill：再放一条，以主角为来源打死：击杀 +1、倒下处地上不多任何东西。</summary>
        private IEnumerator BestiaryP9WormKill(F3AutotestStepRecord record)
        {
            const string label = "p9_worm_kill";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            BestiaryCritter worm = BestiaryData.Catalog != null ? BestiaryCatalog.CritterOf(BestiaryData.Catalog, BestiaryCatalog.CrownwormId) : null;
            CharacterMainControl player;
            Scene scene;
            if (critters == null || worm == null || !FieldAdventureSupport.TryGetRaid(_host, out player, out scene)) { AutotestFail(record, label, "not_in_raid", null, true); yield break; }
            BestiaryCrownworm w = critters.Crownworm;
            if (!w.DevForce(worm, player, scene, Time.time)) { AutotestFail(record, label, "crownworm_not_spawned:" + (w.LastFailure ?? scene.name), null, true); yield break; }
            HealthSimpleBase health = w.DevHealth;
            DamageReceiver receiver = health != null ? health.dmgReceiver : null;
            if (receiver == null) { AutotestFail(record, label, "no_receiver", null, true); yield break; }
            Vector3 at = w.Position;
            HashSet<int> before = BestiaryP9PickupIds(at, 30f);
            int kills0 = w.Kills, ledger0 = BestiaryLedger.Kills(worm.Id);
            try
            {
                var damage = new DamageInfo(player);
                damage.damageValue = 99999f;
                damage.ignoreArmor = true;
                damage.damagePoint = at;
                receiver.Hurt(damage);
            }
            catch (Exception e) { AutotestFail(record, label, "hurt_threw:" + e.GetType().Name, null, true); yield break; }
            yield return WaitAutotestReal(BestiaryP9DropSettleSeconds);
            Dictionary<int, int> found = BestiaryP9NewPickups(at, BestiaryP9DropRadius, before);
            bool killed = w.Kills == kills0 + 1 && BestiaryLedger.Kills(worm.Id) == ledger0 + 1 && !w.Present;
            record.Assertions.Add(AutotestBool(label, killed && found.Count == 0, !killed ? "crownworm_kill_not_counted" : "crownworm_dropped_something",
                "kills=" + kills0 + "->" + w.Kills + ",ledger=" + ledger0 + "->" + BestiaryLedger.Kills(worm.Id) + ",new_pickups=" + found.Count));
            if (killed) _autotest.LastKilled++;
        }

        /// <summary>
        /// p9_fish:&lt;crownworm|normal&gt;:&lt;bite|cancel&gt;:&lt;official|cancelled|fizzle|champion&gt;：在 FishingPoint_7 的官方钓鱼动作上
        /// 替官方走「落钩」（生产 BeforeOfficialSpawn）与「等鱼那一帧」（生产 Step，经 DevWait），核判档、结局与扣饵。
        /// 饵是脱离背包单独造的一叠 2 个（不进背包），用完销毁。
        /// </summary>
        private IEnumerator BestiaryP9Fish(F3AutotestStepRecord record, string bait, string how, string expect)
        {
            string label = "p9_fish:" + bait + ":" + how + ":" + expect, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryFishingRuntime fishing = BestiaryP9Fishing();
            Action_FishingV2 action = BestiaryP9FarmSpot();
            if (fishing == null || action == null) { AutotestFail(record, label, fishing == null ? "bestiary_module_missing" : "farm_fishing_spot_not_loaded", null, true); yield break; }
            if (fishing.Pending) { AutotestFail(record, label, "previous_cast_pending", fishing.DevDescribe(), true); yield break; }
            int typeId = bait == "crownworm" ? BestiaryItemIds.CrowncapWorm : BestiaryItemIds.SeedBait;
            Item item = null;
            try
            {
                if (BossRushDynamicItemRegistry.EnsureRegistered(typeId)) item = ItemAssetsCollection.InstantiateSync(typeId);
                if (item != null && item.Stackable) item.StackCount = 2;
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 百兽志钓鱼用例造饵失败: " + e.Message); }
            if (item == null) { AutotestFail(record, label, "bait_not_created:" + typeId, null, true); yield break; }
            int stack0 = BestiaryP9Stack(item);
            int rewritten0 = fishing.Rewritten, cancelled0 = fishing.Cancelled, fizzles0 = fishing.Fizzles, spawns0 = fishing.Spawns, consumed0 = fishing.BaitConsumed;
            int champion0 = fishing.Champion.Spawned;
            bool official = fishing.BeforeOfficialSpawn(action, item);
            BestiaryFishingTier tier = fishing.LastTier;
            if (!official)
            {
                BestiaryFishingStep step = fishing.DevWait(how == "cancel");
                record.Notes.Add("tier=" + tier + ",step=" + step);
                float until = Time.realtimeSinceStartup + (expect == "champion" ? BestiaryP9ChampionWaitSeconds : 3f);
                while (fishing.Pending && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
                if (expect == "champion") yield return WaitAutotestReal(1f);
            }
            int stack1 = BestiaryP9Stack(item);
            int used = stack0 - stack1;
            string metrics = "tier=" + tier + ",official=" + official + ",rewritten=" + rewritten0 + "->" + fishing.Rewritten + ",cancelled=" + cancelled0 + "->" + fishing.Cancelled
                + ",fizzles=" + fizzles0 + "->" + fishing.Fizzles + ",spawns=" + spawns0 + "->" + fishing.Spawns + ",bait=" + stack0 + "->" + stack1
                + ",consumed=" + consumed0 + "->" + fishing.BaitConsumed + ",pending=" + fishing.Pending + ",outcome=" + (fishing.LastOutcome ?? "-");
            string reason = null;
            switch (expect)
            {
                case "official":
                    if (!official || fishing.Rewritten != rewritten0 || fishing.Pending) reason = "not_left_to_official";
                    else if (used != 0) reason = "bait_touched";
                    break;
                case "cancelled":
                    if (official || fishing.Cancelled != cancelled0 + 1) reason = "cancel_not_recorded";
                    else if (used != 0 || fishing.BaitConsumed != consumed0) reason = "bait_consumed_on_cancel";
                    break;
                case "fizzle":
                    if (official || tier != BestiaryFishingTier.Fizzle || fishing.Fizzles != fizzles0 + 1) reason = "not_fizzle";
                    else if (used != 0 || fishing.BaitConsumed != consumed0) reason = "bait_consumed_on_fizzle";
                    break;
                case "champion":
                {
                    BestiaryMapChampion champion = fishing.Champion;
                    CharacterMainControl boss = champion.Boss;
                    float max = boss != null && boss.Health != null ? boss.Health.MaxHealth : -1f;
                    metrics += ",champion=" + champion0 + "->" + champion.Spawned + ",alive=" + champion.Alive + ",max_health=" + max.ToString("F0", CultureInfo.InvariantCulture)
                        + ",at=" + champion.LastSpawnAt.ToString("F1") + (champion.LastFailure != null ? ",fail=" + champion.LastFailure : string.Empty);
                    if (official || tier != BestiaryFishingTier.Champion) reason = "not_champion_tier";
                    else if (champion.Spawned != champion0 + 1 || !champion.Alive) reason = "champion_not_risen:" + (champion.LastFailure ?? "-");
                    else if (Mathf.Abs(max - BestiaryFishingRules.ChampionMapHealth) > 1f) reason = "champion_health_not_40000";
                    else if (used != BestiaryFishingRules.BaitPerCatch || fishing.BaitConsumed != consumed0 + 1) reason = "bait_not_consumed_once";
                    break;
                }
                case "redmoon":
                    if (official || tier != BestiaryFishingTier.RedMoon) reason = "not_redmoon_tier";
                    else if (fishing.Spawns != spawns0 + 1) reason = "redmoon_family_not_spawned:" + (fishing.LastOutcome ?? "-");
                    else if (used != BestiaryFishingRules.BaitPerCatch || fishing.BaitConsumed != consumed0 + 1) reason = "bait_not_consumed_once";
                    break;
                default:
                    reason = "unknown_expectation";
                    break;
            }
            try { if (item != null) item.DestroyTree(); }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 百兽志钓鱼用例收饵失败: " + e.Message); }
            record.Assertions.Add(AutotestBool(label, reason == null, reason, metrics));
        }

        /// <summary>
        /// p9_fish_redmoon：赤月夜里（先 p8_force_red_moon:on）挂普通饵、判档掷点钉成 0（必进第 2 档）抛一竿：
        /// 本群系赤月夜家族多刷一只、只扣 1 个饵（同 p9_fish 的判法，期望 redmoon）。掷点覆盖在收尾时撤掉。
        /// </summary>
        private IEnumerator BestiaryP9FishRedMoon(F3AutotestStepRecord record)
        {
            const string label = "p9_fish_redmoon";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryRuntimeModule.Current != null ? BestiaryRuntimeModule.Current.Raid : null;
            if (raid == null || !raid.DevRedMoonActive) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "red_moon_not_active", null, true); yield break; }
            int family0 = raid.DevRedMoonFamilySpawned;
            BestiaryFishingRuntime.DevRedMoonRoll = 0.0;
            try { yield return BestiaryP9Fish(record, "seed", "wait", "redmoon"); }
            finally { BestiaryFishingRuntime.DevRedMoonRoll = -1.0; }
            float until = Time.realtimeSinceStartup + 5f;
            while (raid.DevRedMoonFamilySpawned == family0 && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
            string metrics = "red_moon_family=" + family0 + "->" + raid.DevRedMoonFamilySpawned;
            record.Assertions.Add(AutotestBool(label + ":family_spawned", raid.DevRedMoonFamilySpawned > family0,
                raid.DevRedMoonFamilySpawned > family0 ? null : "red_moon_family_not_in_raid", metrics));
        }

        /// <summary>p9_campaign_beaten:&lt;on|off&gt;：只在内存里把「征程里打赢过冠军之影」临时设为已完成 / 未完成，不写征程存档。</summary>
        private void BestiaryP9CampaignBeaten(F3AutotestStepRecord record, string onOff)
        {
            string label = "action:p9_campaign_beaten:" + onOff, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryMapChampion.DevForceCampaignBeaten = onOff == "on";
            record.Notes.Add("campaign_beaten=" + BestiaryMapChampion.CampaignBeaten() + ",forced=" + BestiaryMapChampion.DevForceCampaignBeaten
                + ",after_flip=" + StormSurgeState.AfterFlip);
        }

        /// <summary>p9_champion_enrage：主角走到钓点 40 m 外，控制器记一行「场地激怒=True」；走回 36 m 内，记一行「场地激怒=False」。</summary>
        private IEnumerator BestiaryP9ChampionEnrage(F3AutotestStepRecord record)
        {
            const string label = "p9_champion_enrage";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryFishingRuntime fishing = BestiaryP9Fishing();
            CharacterMainControl player = CharacterMainControl.Main;
            if (fishing == null || player == null || !fishing.Champion.Alive) { AutotestFail(record, label, "champion_not_alive", null, true); yield break; }
            Vector3 center = new Vector3(BestiaryFishingRules.FarmSpotX, BestiaryFishingRules.FarmSpotY, BestiaryFishingRules.FarmSpotZ);
            int enraged0 = BestiaryP9LogCount(BestiaryP9EnragedLine), calmed0 = BestiaryP9LogCount(BestiaryP9CalmedLine);
            Vector3 landed;
            string why;
            if (!BestiaryTeleportNear(center, BestiaryFishingRules.ChampionEnrageRadius + 7f, out landed, out why))
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "no_ground_beyond_40m:" + why, null));
                yield break;
            }
            Vector3 gap = landed - center;
            gap.y = 0f;
            if (gap.magnitude <= BestiaryFishingRules.ChampionEnrageRadius + 0.5f)
            {
                record.Assertions.Add(AutotestAssertion(label, "SKIP", "landed_inside_40m", "dist=" + gap.magnitude.ToString("F1", CultureInfo.InvariantCulture)));
                yield break;
            }
            yield return WaitAutotestReal(BestiaryP9EnrageWaitSeconds);
            int enraged1 = BestiaryP9LogCount(BestiaryP9EnragedLine);
            record.Assertions.Add(AutotestBool(label + ":out", enraged1 > enraged0, "no_enrage_beyond_40m",
                "dist=" + gap.magnitude.ToString("F1", CultureInfo.InvariantCulture) + ",enraged_lines=" + enraged0 + "->" + enraged1));
            if (!BestiaryTeleportNear(center, 10f, out landed, out why)) { AutotestFail(record, label + ":back", why, null, false); yield break; }
            yield return WaitAutotestReal(BestiaryP9EnrageWaitSeconds);
            int calmed1 = BestiaryP9LogCount(BestiaryP9CalmedLine);
            record.Assertions.Add(AutotestBool(label + ":back", calmed1 > calmed0, "no_calm_after_return", "calmed_lines=" + calmed0 + "->" + calmed1));
        }

        /// <summary>p9_champion_kill：以主角为来源打倒钓出来的那只：倒下 +1、百兽志目录外 Boss 击杀 +1。</summary>
        private IEnumerator BestiaryP9ChampionKill(F3AutotestStepRecord record)
        {
            const string label = "p9_champion_kill";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryFishingRuntime fishing = BestiaryP9Fishing();
            CharacterMainControl player = CharacterMainControl.Main;
            if (fishing == null || player == null || !fishing.Champion.Alive) { AutotestFail(record, label, "champion_not_alive", null, true); yield break; }
            BestiaryMapChampion champion = fishing.Champion;
            CharacterMainControl actor = champion.Boss;
            SandstormChampionController controller = actor.GetComponent<SandstormChampionController>();
            SandstormChampionBody visual = controller == null ? null : controller.DevVisualBody;
            if (visual == null) { AutotestFail(record, label, "champion_visual_body_missing", null, true); yield break; }
            var particles = visual.GetComponentsInChildren<ParticleSystem>(true);
            var renderers = new ParticleSystemRenderer[particles.Length];
            for (int i = 0; i < particles.Length; i++) renderers[i] = particles[i].GetComponent<ParticleSystemRenderer>();
            yield return BestiaryFrameMovingActor(record, actor, label, 6f, camera => BestiaryChampionBodyInView(camera, particles, renderers));
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            if (!champion.Alive || !ReferenceEquals(champion.Boss, actor) || player == null)
            { AutotestFail(record, label, "tracked_champion_lost", null, true); yield break; }
            int downed0 = champion.Downed, kills0 = BestiaryLedger.Kills(BestiaryMapChampion.BossId);
            bool killed = HurtAutotestToDeath(actor, player);
            if (killed) _autotest.LastKilled++;
            yield return WaitAutotestReal(1f);
            bool ok = killed && champion.Downed == downed0 + 1 && BestiaryLedger.Kills(BestiaryMapChampion.BossId) == kills0 + 1;
            record.Assertions.Add(AutotestBool(label, ok, !killed ? "champion_not_killed" : "champion_kill_not_recorded",
                "downed=" + downed0 + "->" + champion.Downed + ",ledger=" + kills0 + "->" + BestiaryLedger.Kills(BestiaryMapChampion.BossId)));
        }

        // 冠军把基础角色网格隐藏，可见本体是控制器拥有的独立粒子渲染器。
        private static bool BestiaryChampionBodyInView(Camera camera, ParticleSystem[] particles, ParticleSystemRenderer[] renderers)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                ParticleSystemRenderer r = renderers[i];
                if (r == null || particles[i] == null || particles[i].particleCount == 0 || !r.enabled || r.forceRenderingOff
                    || !r.gameObject.activeInHierarchy || (camera.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                Bounds bounds = r.bounds;
                if (bounds.size.sqrMagnitude >= 0.04f && BestiaryPointInView(camera, bounds.center)) return true;
            }
            return false;
        }

        /// <summary>p9_codex:&lt;小动物&gt;：开图鉴、切到百兽志页签，小动物栏画全、这一种的详情开着（关图鉴用 P1 的 codex_close）。</summary>
        private IEnumerator BestiaryP9Codex(F3AutotestStepRecord record, string critterId)
        {
            string label = "p9_codex:" + critterId;
            CodexRuntimeModule codex = _host != null ? _host.CodexRuntime : null;
            CodexView view = CodexView.Instance;
            if (codex == null || view == null) { AutotestFail(record, label, codex == null ? "codex_runtime_missing" : "codex_view_missing", null, true); yield break; }
            if (!view.IsOpen) codex.ToggleCodexPanel();
            float until = Time.realtimeSinceStartup + 3f;
            while (!view.IsOpen && Time.realtimeSinceStartup < until) yield return null;
            if (!view.IsOpen) { AutotestFail(record, label, "codex_not_open", null, true); yield break; }
            StartCoroutine(BestiaryP1CodexWatchdog(record));
            string reason;
            if (!view.DevShowBestiaryCritter(critterId, out reason)) { AutotestFail(record, label, reason, null, true); yield break; }
            yield return WaitAutotestReal(0.5f);
            int cards, expected, missing;
            string metrics = view.DevBestiaryCritterState(out cards, out expected, out missing);
            string why = expected != 19 ? "critter_table_not_19" : cards != expected ? "critter_cards_differ" : !view.IsDetailOpen ? "critter_detail_not_open" : null;
            record.Assertions.Add(AutotestBool(label, why == null, why, metrics));
        }

        /// <summary>p9_restore：撤掉本包的内存覆盖，清场（小动物、钓出来的冠军之影；冠菌蚓随出图收掉），读数核干净。</summary>
        private void BestiaryP9Restore(F3AutotestStepRecord record)
        {
            const string label = "p9_restore";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryMapChampion.DevForceCampaignBeaten = null;
            BestiaryFishingRuntime.DevRedMoonRoll = -1.0;
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            BestiaryFishingRuntime fishing = BestiaryP9Fishing();
            if (critters != null)
            {
                critters.Crownworm.DevRunning = false;
                critters.DevClear();
            }
            if (fishing != null) fishing.Champion.DevClear();
            bool clean = !BestiaryMapChampion.DevForceCampaignBeaten.HasValue && (critters == null || (critters.Alive == 0 && !critters.Crownworm.DevRunning))
                && (fishing == null || (!fishing.Champion.Alive && !fishing.Pending));
            record.Assertions.Add(AutotestBool(label, clean, "p9_state_left_over",
                (critters != null ? critters.DevDescribe() : "critters=none") + " | " + (fishing != null ? fishing.DevDescribe() : "fishing=none")));
        }

        /// <summary>会话收尾（RunBestiaryAutotestSession 的 finally）：P9 阶段中途停下、没走到 p9_restore 时，也撤掉本包的内存覆盖。</summary>
        private static void BestiaryP9ClearOverrides()
        {
            BestiaryMapChampion.DevForceCampaignBeaten = null;
            BestiaryFishingRuntime.DevRedMoonRoll = -1.0;
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            if (critters != null) critters.Crownworm.DevRunning = false;
        }

        #endregion

        #region 断言（只读）

        private F3AutotestAssertion EvaluateBestiaryP9Assert(string label, string[] args)
        {
            switch (Arg(args, 0))
            {
                case "p9_critters_open": return BestiaryP9Open(label, Arg(args, 1));
                case "p9_critters": return BestiaryP9Light(label);
                case "p9_critter_portraits": return BestiaryP9Portraits(label);
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }

        /// <summary>p9_critters_open:&lt;群系&gt;：这一趟小动物开了、群系对、名额 4–6；冠菌蚓掷没掷中按生产判据（写进读数）。</summary>
        private static F3AutotestAssertion BestiaryP9Open(string label, string biome)
        {
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            if (critters == null) return AutotestAssertion(label, "FAIL", "bestiary_module_missing", null);
            bool ok = critters.Open && string.Equals(critters.BiomeId, biome, StringComparison.Ordinal)
                && critters.Quota >= BestiaryCritterRules.QuotaMin && critters.Quota <= BestiaryCritterRules.QuotaMax;
            string reason = !critters.Open ? "critters_not_open" : critters.BiomeId != biome ? "critters_on_other_biome" : "quota_out_of_range";
            return AutotestBool(label, ok, reason, "after_flip=" + StormSurgeState.AfterFlip + "," + critters.DevDescribe());
        }

        /// <summary>p9_critters：场上的小动物都是轻量物体（没有官方角色组件、不是百兽志成员），同屏 ≤ 6。</summary>
        private static F3AutotestAssertion BestiaryP9Light(string label)
        {
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            if (critters == null || !critters.Open) return AutotestAssertion(label, "FAIL", "critters_not_open", null);
            int heavy = 0, checkedCount = 0;
            for (int i = 0; i < critters.Alive; i++)
            {
                DamageReceiver dr = critters.DevReceiver(i);
                if (dr == null) continue;
                checkedCount++;
                if (dr.GetComponentInParent<CharacterMainControl>() != null || dr.GetComponentInParent<BestiaryMember>() != null) heavy++;
            }
            string metrics = "checked=" + checkedCount + ",heavy=" + heavy + "," + critters.DevDescribe();
            if (checkedCount == 0) return AutotestAssertion(label, "FAIL", "no_critter_alive", metrics);
            return AutotestBool(label, heavy == 0 && critters.Alive <= BestiaryCritterRules.MaxOnScreen, heavy > 0 ? "critter_is_a_character" : "over_screen_cap", metrics);
        }

        /// <summary>p9_critter_portraits：19 种小动物的立绘都在包里（缺一张 FAIL；页签不画替身，只画空框）。只问包里有没有。</summary>
        private static F3AutotestAssertion BestiaryP9Portraits(string label)
        {
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null) return AutotestAssertion(label, "FAIL", "bestiary_catalog_missing", null);
            var missing = new List<string>();
            foreach (BestiaryCritter critter in catalog.Critters)
                if (!CodexPortraitCache.DevBestiaryPortraitInBundle(CodexPortraitCache.BestiaryPortraitAssetName(critter.Id, false))) missing.Add(critter.Id);
            string metrics = "checked=" + catalog.Critters.Count + ",missing=" + missing.Count + ",bundle=" + CodexTuning.PortraitBundleName
                + (missing.Count > 0 ? ",first=" + string.Join("|", missing.GetRange(0, Math.Min(8, missing.Count)).ToArray()) : string.Empty);
            return AutotestBool(label, missing.Count == 0, "critter_portraits_missing_hard_fail", metrics);
        }

        #endregion

        #region 小工具

        /// <summary>活着的小动物里最后放的那只金色 / 普通的序号（没有返回 -1）。</summary>
        private static int BestiaryP9Find(BestiaryCritterRuntime critters, bool golden)
        {
            for (int i = critters.Alive - 1; i >= 0; i--)
            {
                string id;
                Vector3 at;
                bool fleeing, g;
                if (critters.DevRead(i, out id, out at, out fleeing, out g) && g == golden) return i;
            }
            return -1;
        }

        /// <summary>农场镇那个官方钓点的钓鱼动作（子场景没加载时为 null）。</summary>
        private static Action_FishingV2 BestiaryP9FarmSpot()
        {
            foreach (Action_FishingV2 action in UnityEngine.Object.FindObjectsOfType<Action_FishingV2>())
            {
                if (action == null) continue;
                Vector3 p = action.transform.position;
                if (BestiaryFishingRules.IsFarmSpot(action.gameObject.scene.name, p.x, p.z)) return action;
            }
            return null;
        }

        /// <summary>饵还剩几个：被销毁了（不可堆叠扣掉）算 0。</summary>
        private static int BestiaryP9Stack(Item item)
        {
            if (item == null) return 0;
            return item.Stackable ? item.StackCount : 1;
        }

        /// <summary>at 附近 radius 米内地上物品的实例 id（打之前记基线）。</summary>
        private static HashSet<int> BestiaryP9PickupIds(Vector3 at, float radius)
        {
            var ids = new HashSet<int>();
            foreach (InteractablePickup pickup in UnityEngine.Object.FindObjectsOfType<InteractablePickup>())
                if (pickup != null && (pickup.transform.position - at).sqrMagnitude <= radius * radius) ids.Add(pickup.GetInstanceID());
            return ids;
        }

        /// <summary>at 附近 radius 米内、基线里没有的地上物品，按 TypeID 计件。</summary>
        private static Dictionary<int, int> BestiaryP9NewPickups(Vector3 at, float radius, HashSet<int> before)
        {
            var result = new Dictionary<int, int>();
            foreach (InteractablePickup pickup in UnityEngine.Object.FindObjectsOfType<InteractablePickup>())
            {
                if (pickup == null || before.Contains(pickup.GetInstanceID()) || (pickup.transform.position - at).sqrMagnitude > radius * radius) continue;
                Item item = pickup.ItemAgent != null ? pickup.ItemAgent.Item : null;
                if (item == null) continue;
                int n;
                result.TryGetValue(item.TypeID, out n);
                result[item.TypeID] = n + Math.Max(1, item.StackCount);
            }
            return result;
        }

        /// <summary>Player.log 末尾一段里某一行出现了几次（冠军之影控制器的暴怒 / 平息日志）。</summary>
        private static int BestiaryP9LogCount(string line)
        {
            string log = ReadAutotestSharedTail(Application.consoleLogPath, 2 * 1024 * 1024);
            if (string.IsNullOrEmpty(log)) return 0;
            int count = 0;
            for (int i = log.IndexOf(line, StringComparison.Ordinal); i >= 0; i = log.IndexOf(line, i + line.Length, StringComparison.Ordinal)) count++;
            return count;
        }

        #endregion
    }
}
#endif
