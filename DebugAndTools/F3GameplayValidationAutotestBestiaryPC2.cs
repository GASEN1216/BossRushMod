#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryPC2.cs - 百兽志全自动验收里 PC2「风痕、岚潮演出、岚染特效、天空岛群飞身体」的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的动词 / 断言分派转进来（步骤 id BEST_AUTO_PC2_，清单 M_BESTIARY_36–40）：
//   动词
//     pc2_windscar:<natural|force>:<秒>  natural 只等岚潮的门自己刷出风痕（岚潮后、暴风天）；force 不看天气，经同一个
//                                          BestiaryRaid.TrySpawnWindscar 发起（挡住了每半秒再试，存活上限挡着就打倒最远一只普通家族怪腾名额）。
//                                          场上已有活着的风痕就直接用它；natural 那只先被别人打倒了就补一只（记 natural_dead）
//     pc2_windscar_ability:<秒>          等这只风痕放出这张图该用的招（风暴区裂风，别的图借本地家族的招；判据同 ability）
//     pc2_windscar_kill                  记下倒下前的读数（阵营、生命上限、图钉、招式、换色、身体），主角一下打倒；收倒下处 8 米内
//                                          新出现的百兽志掉落、岚晶落地那盏小暖灯、击杀数与图钉的变化（判定交给 assert:pc2_windscar_down
//                                          与 P6 的 assert:surge_windscar）
//     pc2_taint_kill                     主角打倒 assert:pc2_taint 核过的那只岚染，等贴身雾走完余韵（DrainSeconds + 1 秒），记下这份特效的去向
//     pc2_fx:<特效 id>                   在主角前方 3 米演一次岚染词条 / 岚晶的一次性特效；同一帧前后比对新出现的粒子与灯
//     pc2_surge_present[:<秒>]           不翻世界阶段，只把岚潮演出排到下一拍（StormSurgeRuntime.DevPresentNow），等天边辉光亮起就返回
//   断言（只读）
//     pc2_windscar:<群系>                活着的风痕：招式按群系借、身体换色、阵营 all、生命 = 风痕生命表 × 官方难度系数（乘没乘都认）、
//                                          图钉跟着、悬浮身体装上了、不是岚染
//     pc2_windscar_down                  倒下：正好 3 个岚晶、别的百兽志材料 0、击杀 +1、图钉摘掉、岚晶落地光亮过
//     pc2_taint:<家族>:<near|far>        岚染贴身：挂在这只身上、粒子上限 ≤ 12、没有灯；near 要 35 米内且在画，far 要 35 米外且不画
//     pc2_taint_pool                     打倒之后这份贴身特效解绑、收回池里（池满就销毁），不留在场上
//     pc2_fx:<特效 id>                   这一次有粒子爆发、粒子上限之和与灯数不超过特效登记表（BestiaryFxManifest.json）写的数
//     pc2_surge_present                  辉光、闷雷、横幅各演一次，天边辉光的峰值到位、闷雷走了一次受击反馈；演完辉光与高空灯都收掉
//                                          （场景环境光只记读数：官方昼夜本来就在变）
//     pc2_swarm_body:<家族>              天空岛两种群飞家族装的是群飞身体（BestiaryBodyKind.Swarm，BestiaryFxSwarm.Clumps 团）
//     pc2_phase_off                      内存里的岚潮覆盖已撤（bestiary_phase:off 之后）
// 写入纪律：会动场上状态的五个动词第一句过 AutotestWriteAllowed；断言只读。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>pc2_windscar_kill 打倒后等多久收地上的掉落（秒，真实时间）；收集半径；岚晶落地灯离倒下处多远算数。</summary>
        private const float BestiaryPC2DropSettleSeconds = 1.5f, BestiaryPC2DropRadius = 8f, BestiaryPC2GlowRadius = 3f;
        /// <summary>pc2_fx 演在主角前方多远（米）。</summary>
        private const float BestiaryPC2FxAhead = 3f;
        /// <summary>岚晶落地灯与天边高空灯的物体名（ArenaTrialsFx.Flash / BestiaryFxSurgeSky.MakeLight 起的名字）。</summary>
        private const string BestiaryPC2GlowLight = "BossRush_TrialFlash", BestiaryPC2SkyLight = "BossRush_BestiarySurgeLight";

        /// <summary>
        /// 岚染词条与岚晶的一次性特效：粒子上限之和与灯数，和 Assets/Data/BestiaryFxManifest.json 的 particles / lights 同数
        /// （BestiaryFxManifestGuard 逐条比对）。
        /// </summary>
        private static readonly BestiaryPC2FxBudget[] BestiaryPC2FxBudgets =
        {
            new BestiaryPC2FxBudget("storm_remains", 17, 0),
            new BestiaryPC2FxBudget("storm_wind_blade", 15, 0),
            new BestiaryPC2FxBudget("storm_shell", 12, 0),
            new BestiaryPC2FxBudget("storm_gust_step", 16, 0),
            new BestiaryPC2FxBudget("storm_call_thunder", 8, 0),
            new BestiaryPC2FxBudget("storm_crystal_glow", 12, 1),
        };

        private struct BestiaryPC2FxBudget
        {
            internal readonly string Id;
            internal readonly int Particles, Lights;

            internal BestiaryPC2FxBudget(string id, int particles, int lights)
            {
                Id = id;
                Particles = particles;
                Lights = lights;
            }
        }

        /// <summary>一次 pc2_fx 的读数。</summary>
        private sealed class BestiaryPC2FxShot
        {
            internal int Bursts, Particles, Lights;
        }

        /// <summary>pc2_windscar_kill 记下的倒下前后读数。</summary>
        private sealed class BestiaryPC2Down
        {
            internal string Biome, Ability, Body, Observed;
            internal bool Forced, PinnedBefore, PinnedAfter, Storm;
            internal Teams Team;
            internal float MaxHealth;
            internal Color Tint;
            internal int KillsBefore, KillsAfter, Crystals, Others, Glow;
        }

        /// <summary>pc2_surge_present 开演前的读数。</summary>
        private sealed class BestiaryPC2Surge
        {
            internal int Presented, Thunders, Banners, Shown, Feedback, Shakes;
            internal Color Ambient;
            internal float AmbientIntensity;
        }

        private AutotestRun _bestiaryPC2Run;
        /// <summary>这一趟最近一只风痕是不是 force 补的（natural 等到的为 false）。</summary>
        private bool _bestiaryPC2Forced;
        private BestiaryPC2Down _bestiaryPC2Down;
        private BestiaryPC2Surge _bestiaryPC2Surge;
        /// <summary>assert:pc2_taint 核过的那份贴身特效与它挂着的那只（pc2_taint_kill 打倒它、assert:pc2_taint_pool 看去向）。</summary>
        private BestiaryFxStormTaint _bestiaryPC2Taint;
        private BestiaryMember _bestiaryPC2TaintMember;
        private bool _bestiaryPC2TaintKilled;
        private readonly Dictionary<string, BestiaryPC2FxShot> _bestiaryPC2Fx = new Dictionary<string, BestiaryPC2FxShot>(StringComparer.Ordinal);

        private void BestiaryPC2Own()
        {
            if (ReferenceEquals(_bestiaryPC2Run, _autotest)) return;
            _bestiaryPC2Run = _autotest;
            _bestiaryPC2Forced = false;
            _bestiaryPC2Down = null;
            _bestiaryPC2Surge = null;
            _bestiaryPC2Taint = null;
            _bestiaryPC2TaintMember = null;
            _bestiaryPC2TaintKilled = false;
            _bestiaryPC2Fx.Clear();
        }

        private static BestiaryRaid BestiaryPC2Raid()
        {
            return BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
        }

        #region 动词（会动场上状态的第一句过写入门）

        /// <summary>pc2_windscar:&lt;natural|force&gt;:&lt;秒&gt;：等到或发起一只活着的风痕（见文件头）。</summary>
        private IEnumerator BestiaryPC2Windscar(F3AutotestStepRecord record, string mode, float seconds)
        {
            string label = "action:pc2_windscar:" + mode, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryPC2Own();
            BestiaryRaid raid = BestiaryPC2Raid();
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (raid == null || module == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            if (mode != "natural" && mode != "force") { AutotestFail(record, label, "mode_must_be_natural_or_force", mode, true); yield break; }
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 5f, 300f), room = 0f;
            if (mode == "natural")
            {
                while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid.WindscarSpawned == 0) yield return WaitAutotestReal(0.5f);
                string natural = "spawned=" + raid.WindscarSpawned + ",tried=" + module.Surge.WindscarTried + ",result=" + (module.Surge.WindscarResult ?? "none")
                    + ",after_flip=" + StormSurgeState.AfterFlip + ",weather=" + StormSurgeVariants.CurrentWeather();
                record.Notes.Add("pc2_windscar_natural:" + natural);
                if (raid.WindscarSpawned == 0)
                {
                    AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "windscar_not_spawned_naturally", natural, true);
                    yield break;
                }
                if (BestiaryPC2LiveWindscar(raid) != null) { _bestiaryPC2Forced = false; yield break; }
                record.Notes.Add("pc2_windscar_natural_dead=true");
            }
            else if (BestiaryPC2LiveWindscar(raid) != null)
            {
                record.Notes.Add("pc2_windscar_already_live=true");
                _bestiaryPC2Forced = false;
                yield break;
            }
            yield return BestiaryPC2ForceWindscar(record, label, raid, until, room);
        }

        /// <summary>经生产的 TrySpawnWindscar 补一只（不看天气与「这一趟刷过没有」）；等它真的造出来。</summary>
        private IEnumerator BestiaryPC2ForceWindscar(F3AutotestStepRecord record, string label, BestiaryRaid raid, float until, float room)
        {
            int before = raid.WindscarSpawned;
            string result = null;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                result = raid.TrySpawnWindscar();
                if (result == "spawning") break;
                if (result == "family_not_in_raid" || result == "frozen") break;
                BestiaryP8MakeRoom(record, raid, ref room);
                yield return WaitAutotestReal(0.5f);
            }
            if (result == "spawning")
            {
                float made = Time.realtimeSinceStartup + BestiarySpawnWaitSeconds;
                while (!ShouldAbort() && Time.realtimeSinceStartup < made && raid.WindscarSpawned <= before) yield return null;
            }
            string metrics = "result=" + (result ?? "none") + ",spawned=" + before + "->" + raid.WindscarSpawned;
            record.Notes.Add("pc2_windscar_force:" + metrics);
            if (raid.WindscarSpawned <= before || BestiaryPC2LiveWindscar(raid) == null)
            {
                AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : result == "spawning" ? "windscar_not_created" : "windscar_blocked", metrics, true);
                yield break;
            }
            _bestiaryPC2Forced = true;
        }

        /// <summary>pc2_windscar_ability:&lt;秒&gt;：等风痕放出这张图该用的招（与 ability 同一套判据，记 ability 断言）。</summary>
        private IEnumerator BestiaryPC2WindscarAbility(F3AutotestStepRecord record, float seconds)
        {
            BestiaryPC2Own();
            return BestiaryWaitAbility(record, StormSurgeRules.WindscarId, seconds);
        }

        /// <summary>pc2_windscar_kill：记下倒下前的读数，主角一下打倒这一趟的风痕，收掉落与图钉、击杀数的变化（见文件头）。</summary>
        private IEnumerator BestiaryPC2WindscarKill(F3AutotestStepRecord record)
        {
            const string label = "action:pc2_windscar_kill";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryPC2Own();
            BestiaryRaid raid = BestiaryPC2Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryMember m = raid != null ? BestiaryPC2LiveWindscar(raid) : null;
            if (raid != null && player != null && m == null)
            {
                // 交手时被别的敌人打倒了（风痕谁都打）：补一只再打，结果里记一笔。
                record.Notes.Add("pc2_windscar_kill_respawn=true");
                yield return BestiaryPC2ForceWindscar(record, label, raid, Time.realtimeSinceStartup + 30f, 0f);
                m = BestiaryPC2LiveWindscar(raid);
                if (m != null) BestiaryApproachNow(record, StormSurgeRules.WindscarId, 8f, false);
            }
            if (raid == null || player == null || m == null)
            {
                AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : player == null ? "no_player" : "no_live_windscar", null, true);
                yield break;
            }
            CharacterMainControl c = m.Character;
            BestiaryBody body = raid.DevBodyOf(m);
            var down = new BestiaryPC2Down
            {
                Biome = raid.Biome.Id, Forced = _bestiaryPC2Forced, Team = c.Team, MaxHealth = c.Health != null ? c.Health.MaxHealth : 0f,
                Ability = m.Ability != null ? m.Ability.Id : "none", Storm = m.Storm, Tint = body != null ? body.Tint : Color.clear,
                Body = body == null ? "none" : body.Kind + "/" + body.PartCount, KillsBefore = BestiaryLedger.Kills(StormSurgeRules.WindscarId),
            };
            int pin = raid.WindscarPin;
            down.PinnedBefore = pin != 0 && raid.Pins.Has(pin) && raid.Pins.HasOn(c);
            Renderer[] model = c.GetComponentsInChildren<Renderer>(true);
            // 风痕会飘到玩家身上，再沿墙移动。跟住同一只的可见模型，并在九米内连续观察后才击倒。
            yield return BestiaryFrameMovingActor(record, c, label, 5f, camera => !c.Hidden
                && (c.transform.position - player.transform.position).sqrMagnitude <= 81f && BestiaryPhotoBodyVisible(camera, model));
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            Vector3 at = c.transform.position;
            HashSet<int> pickups = BestiaryNearbyDropBaseline();
            var lights = new HashSet<int>();
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null) lights.Add(light.GetInstanceID());
            if (!HurtAutotestToDeath(c, player)) { AutotestFail(record, label, "kill_failed", null, true); yield break; }
            _autotest.LastKilled++;
            bool expectedBox = m.LootDeath.WithBox;
            // 掉落在官方 OnDead 前缀同步结算，那盏 0.8 秒的灯这一帧就在。
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null && !lights.Contains(light.GetInstanceID()) && light.gameObject.name == BestiaryPC2GlowLight
                    && (light.transform.position - at).sqrMagnitude <= BestiaryPC2GlowRadius * BestiaryPC2GlowRadius) down.Glow++;
            yield return WaitAutotestReal(BestiaryPC2DropSettleSeconds);

            var described = new List<string>();
            var observed = new List<BestiaryDrop>();
            string routeProblem = BestiaryReadMemberDrops(record, pickups, at, BestiaryPC2DropRadius, expectedBox, observed, described);
            if (routeProblem != null) { AutotestFail(record, label, routeProblem, "expected_box=" + expectedBox, true); yield break; }
            foreach (BestiaryDrop drop in observed)
            {
                if (drop.TypeId == BestiaryItemIds.StormCrystal) down.Crystals += drop.Count;
                else down.Others += drop.Count;
            }
            down.Observed = described.Count == 0 ? "none" : string.Join("+", described.ToArray());
            down.KillsAfter = BestiaryLedger.Kills(StormSurgeRules.WindscarId);
            down.PinnedAfter = pin != 0 && raid.Pins.Has(pin);
            _bestiaryPC2Down = down;
            record.Notes.Add("pc2_windscar_kill:biome=" + down.Biome + ",forced=" + down.Forced + ",crystals=" + down.Crystals + ",others=" + down.Others
                + ",kills=" + down.KillsBefore + "->" + down.KillsAfter + ",pin=" + down.PinnedBefore + "->" + down.PinnedAfter + ",glow=" + down.Glow);
        }

        /// <summary>PC2 的远距测量保留近测那只岚染，落点须超过剔除距离，且在常规收回距离之内。</summary>
        private bool BestiaryPC2TaintDistance(F3AutotestStepRecord record, CharacterMainControl player, float meters, float recall)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "action:far", gate, null, true); return false; }
            BestiaryMember member = _bestiaryPC2TaintMember;
            if (member != null && member.Alive)
            {
                CharacterMainControl target = member.Character;
                Vector3 at = target.transform.position;
                for (int i = 0; i < 16; i++)
                {
                    Vector3 spot = at + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * (meters + 2f);
                    Vector3 landed;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(spot, player.transform.position, 2f, 0f, out landed)) continue;
                    float distance = Vector3.ProjectOnPlane(landed - at, Vector3.up).magnitude;
                    if (distance < meters || Vector3.Distance(landed, at) >= recall) continue;
                    // 零号区刷怪环从 35 m 开始，和特效剔除同为 35 m。官方补刷超上限时会收回环外满血对象。
                    // 只让这只试件处于非满血，仍走原来的距离、子场景与性能判定。直接设生命避免额外的受击特效。
                    Health health = target.Health;
                    float before = health.CurrentHealth;
                    if (before >= health.MaxHealth * 0.999f) health.SetHealth(health.MaxHealth * 0.99f);
                    player.SetPosition(landed);
                    if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                    record.Notes.Add(string.Format(CultureInfo.InvariantCulture, "taint_distance_m={0:F1},instance={1},hp={2:F2}->{3:F2}",
                        distance, target.GetInstanceID(), before, health.CurrentHealth));
                    return true;
                }
            }
            AutotestFail(record, "action:far", "no_reachable_taint_distance", null, true);
            return false;
        }

        private IEnumerator BestiaryPC2TaintKill(F3AutotestStepRecord record)
        {
            const string label = "action:pc2_taint_kill";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryPC2Own();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryMember member = _bestiaryPC2TaintMember;
            CharacterMainControl target = member != null && member.Alive ? member.Character : null;
            if (player == null || target == null || target.Health == null || target.Health.IsDead)
            {
                AutotestFail(record, label, player == null ? "no_player" : "no_checked_storm_member", null, true);
                yield break;
            }
            yield return BestiaryFrameActor(record, target, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            if (target == null || _bestiaryPC2Taint == null || _bestiaryPC2Taint.Target != target.transform)
            { AutotestFail(record, label, "checked_taint_lost_before_kill", null, true); yield break; }
            if (!HurtAutotestToDeath(target, player)) { AutotestFail(record, label, "kill_failed", null, true); yield break; }
            _autotest.LastKilled++;
            _bestiaryPC2TaintKilled = true;
            yield return WaitAutotestReal(BestiaryFxStormTaint.DrainSeconds + 1f);
            record.Notes.Add("pc2_taint_kill:live=" + BestiaryFxStormTaint.Live + ",pooled=" + BestiaryFxStormTaint.Pooled
                + ",built=" + BestiaryFxStormTaint.Built + ",reused=" + BestiaryFxStormTaint.Reused);
        }

        /// <summary>pc2_fx:&lt;特效 id&gt;：在主角前方演一次，同一帧前后比对新出现的粒子与灯（一次性特效当帧就建好、激活）。</summary>
        private void BestiaryPC2Fx(F3AutotestStepRecord record, string id)
        {
            string label = "action:pc2_fx:" + id, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryPC2Own();
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { AutotestFail(record, label, "no_player", null, true); return; }
            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            Vector3 at = player.transform.position + forward * BestiaryPC2FxAhead;
            var systems = new HashSet<int>();
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
                if (ps != null) systems.Add(ps.GetInstanceID());
            var lights = new HashSet<int>();
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null) lights.Add(light.GetInstanceID());
            switch (id)
            {
                case "storm_remains": BestiaryAbilityFx.StormRemains(at, 2.5f); break;
                case "storm_wind_blade": BestiaryAbilityFx.StormWindBlade(player.transform.position + forward, at + forward * 4f); break;
                case "storm_shell": BestiaryAbilityFx.StormShell(at, 2.2f); break;
                case "storm_gust_step": BestiaryAbilityFx.StormGustStep(at, forward); break;
                case "storm_call_thunder": BestiaryAbilityFx.StormCallThunder(at, 2f); break;
                case "storm_crystal_glow": BestiaryAbilityFx.StormCrystalGlow(at); break;
                default: AutotestFail(record, label, "fx_not_in_pc2_table", id, true); return;
            }
            var shot = new BestiaryPC2FxShot();
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
            {
                if (ps == null || systems.Contains(ps.GetInstanceID())) continue;
                shot.Bursts++;
                shot.Particles += ps.main.maxParticles;
            }
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null && !lights.Contains(light.GetInstanceID())) shot.Lights++;
            _bestiaryPC2Fx[id] = shot;
            record.Notes.Add("pc2_fx:" + id + ",bursts=" + shot.Bursts + ",particles=" + shot.Particles + ",lights=" + shot.Lights);
        }

        private bool BestiaryPC2SurgeCaptionVisible()
        {
            var module = BestiaryRuntimeModule.Current;
            var banner = BestiaryFxInkBanner.Current;
            return _bestiaryPC2Surge != null && module != null && module.Surge != null
                && module.Surge.Banners > _bestiaryPC2Surge.Banners && banner != null && banner.CanvasVisible && banner.Alpha >= 0.8f
                && BestiaryFxInkBanner.LastText == L10n.T(StormSurgeRuntime.BannerCN, StormSurgeRuntime.BannerEN);
        }

        /// <summary>pc2_surge_present[:&lt;秒&gt;]：记下读数，把岚潮演出排到下一拍，等天边辉光亮起（模块每秒 Tick 一次）。</summary>
        private IEnumerator BestiaryPC2SurgePresent(F3AutotestStepRecord record, float seconds)
        {
            const string label = "action:pc2_surge_present";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryPC2Own();
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || module.Raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            StormSurgeRuntime surge = module.Surge;
            _bestiaryPC2Surge = new BestiaryPC2Surge
            {
                Presented = surge.Presented, Thunders = surge.Thunders, Banners = surge.Banners, Shown = BestiaryFxSurgeSky.ShownCount,
                Feedback = BestiaryHitFeel.FeedbackCount, Shakes = BestiaryHitFx.ShakeCount, Ambient = RenderSettings.ambientLight,
                AmbientIntensity = RenderSettings.ambientIntensity,
            };
            surge.DevPresentNow();
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 2f, 20f);
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && surge.Presented <= _bestiaryPC2Surge.Presented) yield return null;
            string metrics = "presented=" + _bestiaryPC2Surge.Presented + "->" + surge.Presented + ",shown=" + BestiaryFxSurgeSky.ShownCount;
            record.Notes.Add("pc2_surge_present:" + metrics);
            if (surge.Presented <= _bestiaryPC2Surge.Presented)
                AutotestFail(record, label, ShouldAbort() ? DescribeAbortReason() : "surge_sky_not_shown", metrics, false);
        }

        #endregion

        #region 断言（只读）

        private F3AutotestAssertion EvaluateBestiaryPC2Assert(string label, string[] args)
        {
            BestiaryPC2Own();
            BestiaryRaid raid = BestiaryPC2Raid();
            switch (Arg(args, 0))
            {
                case "pc2_windscar": return BestiaryPC2AssertWindscar(label, raid, Arg(args, 1));
                case "pc2_windscar_down": return BestiaryPC2AssertDown(label, raid != null ? raid.Biome.Id : null);
                case "pc2_taint": return BestiaryPC2AssertTaint(label, Arg(args, 1), Arg(args, 2));
                case "pc2_taint_pool": return BestiaryPC2AssertTaintPool(label);
                case "pc2_fx": return BestiaryPC2AssertFx(label, Arg(args, 1));
                case "pc2_surge_present": return BestiaryPC2AssertSurge(label);
                case "pc2_swarm_body": return BestiaryPC2AssertSwarm(label, raid, Arg(args, 1));
                case "pc2_phase_off":
                    return AutotestBool(label, StormSurgeState.DevPhase < 0 && StormSurgeVariants.DevForceStorm < 0, "surge_override_still_on",
                        "dev_phase=" + StormSurgeState.DevPhase + ",force_storm=" + StormSurgeVariants.DevForceStorm);
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }

        /// <summary>pc2_windscar:&lt;群系&gt;：活着的风痕按这张图借招、换色，阵营 all、生命按表、图钉跟着、悬浮身体装上、不是岚染。</summary>
        private F3AutotestAssertion BestiaryPC2AssertWindscar(string label, BestiaryRaid raid, string biome)
        {
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            if (!string.Equals(raid.Biome.Id, biome, StringComparison.Ordinal))
                return AutotestAssertion(label, "FAIL", "bestiary_raid_on_other_biome", "raid=" + raid.Biome.Id + ",want=" + biome);
            BestiaryMember m = BestiaryPC2LiveWindscar(raid);
            if (m == null) return AutotestAssertion(label, "FAIL", "no_live_windscar", "spawned=" + raid.WindscarSpawned);
            CharacterMainControl c = m.Character;
            BestiaryBody body = raid.DevBodyOf(m);
            string want = StormSurgeRules.WindscarAbilityFor(biome);
            string ability = m.Ability != null ? m.Ability.Id : "none";
            float r, g, b;
            StormSurgeRules.WindscarTint(biome, out r, out g, out b);
            Color tint = body != null ? body.Tint : Color.clear;
            bool tintOk = body != null && Mathf.Abs(tint.r - r) <= 0.01f && Mathf.Abs(tint.g - g) <= 0.01f && Mathf.Abs(tint.b - b) <= 0.01f;
            string healthWhy;
            string healthMetrics = BestiaryPC2Health(c.Health != null ? c.Health.MaxHealth : 0f, out healthWhy);
            bool pinned = raid.WindscarPin != 0 && raid.Pins.Has(raid.WindscarPin) && raid.Pins.HasOn(c);
            bool bodyOk = body != null && body.Kind == BestiaryBodyKind.Float && body.Alive && body.PartCount >= 1;
            string metrics = "biome=" + biome + ",forced=" + _bestiaryPC2Forced + ",ability=" + ability + "(want " + want + "),team=" + c.Team
                + ",tint=" + BestiaryPC2Color(tint) + "(want " + BestiaryPC2Color(new Color(r, g, b, 1f)) + "),body=" + (body == null ? "none" : body.Kind + "/" + body.PartCount)
                + ",pin=" + raid.WindscarPin + ":" + pinned + ",storm=" + m.Storm + "," + healthMetrics;
            string why = ability != want ? "windscar_ability_not_for_biome" : !tintOk ? "windscar_tint_not_for_biome" : c.Team != Teams.all ? "windscar_team_not_all"
                : healthWhy != null ? healthWhy : !pinned ? "windscar_not_pinned" : !bodyOk ? "windscar_float_body_missing" : m.Storm ? "windscar_is_storm_variant" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>pc2_windscar_down：倒下正好 3 个岚晶、别的百兽志材料 0、击杀 +1、图钉摘掉、岚晶落地光亮过。</summary>
        private F3AutotestAssertion BestiaryPC2AssertDown(string label, string biome)
        {
            string metrics;
            string why = BestiaryPC2DownProblem(biome, out metrics);
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>
        /// 这一趟 pc2_windscar_kill 的结论（P6 的 assert:surge_windscar 也用它）：倒下前阵营 all、生命按表、图钉跟着；
        /// 倒下后正好 3 个岚晶、别的百兽志材料 0、击杀 +1、图钉摘掉、岚晶落地光亮过。没问题返回 null。
        /// </summary>
        private string BestiaryPC2DownProblem(string biome, out string metrics)
        {
            BestiaryPC2Down d = _bestiaryPC2Down;
            if (d == null) { metrics = "down=none"; return "windscar_not_killed"; }
            string healthWhy;
            string health = BestiaryPC2Health(d.MaxHealth, out healthWhy);
            metrics = "biome=" + d.Biome + ",forced=" + d.Forced + ",team=" + d.Team + ",ability=" + d.Ability + ",body=" + d.Body + ",tint=" + BestiaryPC2Color(d.Tint) + ",storm=" + d.Storm
                + "," + health + ",pin=" + d.PinnedBefore + "->" + d.PinnedAfter + ",kills=" + d.KillsBefore + "->" + d.KillsAfter
                + ",crystals=" + d.Crystals + "(want " + BestiaryDropRules.WindscarCrystals + "),others=" + d.Others + ",glow=" + d.Glow + ",observed=" + d.Observed;
            if (!string.Equals(d.Biome, biome, StringComparison.Ordinal)) return "windscar_killed_on_other_biome";
            if (d.Team != Teams.all) return "windscar_team_not_all";
            if (healthWhy != null) return healthWhy;
            if (!d.PinnedBefore) return "windscar_not_pinned";
            if (d.Crystals != BestiaryDropRules.WindscarCrystals || d.Others != 0) return "windscar_drop_wrong";
            if (d.KillsAfter != d.KillsBefore + 1) return "windscar_kill_not_counted";
            if (d.PinnedAfter) return "windscar_pin_left_after_down";
            if (d.Glow < 1) return "storm_crystal_glow_missing";
            return null;
        }

        /// <summary>生命上限 = 风痕生命表 × 岚潮生命系数；官方难度的敌人生命系数乘没乘都认（读数里写明）。不对时 why 给原因。</summary>
        private static string BestiaryPC2Health(float health, out string why)
        {
            float table = StormSurgeRules.WindscarHealthOf(StormSurgeTuning.LifeFactor);
            float factor = 1f;
            try { factor = Duckov.Rules.GameRulesManager.Current.EnemyHealthFactor; }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 读不到官方敌人生命系数，按 1 算: " + e.Message); factor = 1f; }
            bool withRule = Mathf.Abs(health - table * factor) <= 0.01f * table, plain = Mathf.Abs(health - table) <= 0.01f * table;
            why = withRule || plain ? null : "windscar_health_not_table";
            return "health=" + health.ToString("F0", CultureInfo.InvariantCulture) + ",table=" + table.ToString("F0", CultureInfo.InvariantCulture)
                + ",enemy_health_factor=" + factor.ToString("R", CultureInfo.InvariantCulture)
                + ",factor_applied=" + (withRule && !plain ? "yes" : plain && !withRule ? "no" : "same");
        }

        /// <summary>近测记录这只岚染及其特效，远测复核同一个实例。</summary>
        private F3AutotestAssertion BestiaryPC2AssertTaint(string label, string familyId, string mode)
        {
            if (mode != "near" && mode != "far") return AutotestAssertion(label, "FAIL", "mode_must_be_near_or_far", mode);
            CharacterMainControl player = CharacterMainControl.Main;
            bool near = mode == "near";
            BestiaryMember m = near ? BestiaryP6StormMember(familyId) : _bestiaryPC2TaintMember;
            if (player == null || m == null || !m.Alive || m.FamilyId != familyId)
                return AutotestAssertion(label, "FAIL", player == null ? "no_player" : near ? "no_storm_member" : "checked_storm_member_lost", "family=" + familyId);
            BestiaryFxStormTaint taint = m.StormFx;
            bool attached = taint != null && taint.isActiveAndEnabled && taint.Target == m.Character.transform;
            Vector3 d = m.Character.transform.position - player.transform.position;
            float meters = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            int lightCount = taint != null ? taint.GetComponentsInChildren<Light>(true).Length : -1;
            string metrics = "family=" + familyId + ",instance=" + m.Character.GetInstanceID() + ",mode=" + mode + ",meters=" + meters.ToString("F1", CultureInfo.InvariantCulture)
                + ",attached=" + attached + ",shown=" + (taint != null && taint.Shown) + ",cap=" + (taint != null ? taint.ParticleCap : -1)
                + "(max " + BestiaryFxStormTaint.MaxParticles + "),lights=" + lightCount + ",live=" + BestiaryFxStormTaint.Live + ",pooled=" + BestiaryFxStormTaint.Pooled;
            string why = !attached ? "storm_taint_not_attached" : !near && !ReferenceEquals(taint, _bestiaryPC2Taint) ? "storm_taint_instance_changed"
                : taint.ParticleCap > BestiaryFxStormTaint.MaxParticles || taint.ParticleCap <= 0 ? "storm_taint_particle_cap"
                : lightCount != 0 ? "storm_taint_has_light"
                : near ? (meters > BestiaryFxStormTaint.CullMeters ? "player_not_near" : !taint.Shown ? "storm_taint_hidden_when_near" : null)
                : (meters <= BestiaryFxStormTaint.CullMeters ? "player_not_far_enough" : taint.Shown ? "storm_taint_drawn_beyond_cull" : null);
            if (near)
            {
                _bestiaryPC2Taint = why == null ? taint : null;
                _bestiaryPC2TaintMember = why == null ? m : null;
                _bestiaryPC2TaintKilled = false;
            }
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>pc2_taint_pool：打倒之后那份贴身特效解绑、不在场上画（收回池里；池满时销毁也算）。</summary>
        private F3AutotestAssertion BestiaryPC2AssertTaintPool(string label)
        {
            BestiaryFxStormTaint taint = _bestiaryPC2Taint;
            bool destroyed = taint == null;
            bool parked = !destroyed && taint.Target == null && !taint.gameObject.activeSelf;
            string metrics = "killed=" + _bestiaryPC2TaintKilled + ",destroyed=" + destroyed + ",parked=" + parked + ",live=" + BestiaryFxStormTaint.Live
                + ",pooled=" + BestiaryFxStormTaint.Pooled + "(cap " + BestiaryFxStormTaint.PoolCap + "),built=" + BestiaryFxStormTaint.Built + ",reused=" + BestiaryFxStormTaint.Reused;
            if (!_bestiaryPC2TaintKilled) return AutotestAssertion(label, "FAIL", "storm_member_not_killed", metrics);
            string why = !(destroyed || parked) ? "storm_taint_left_on_field" : !destroyed && BestiaryFxStormTaint.Pooled < 1 ? "storm_taint_not_pooled" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>pc2_fx:&lt;特效 id&gt;：这一次有粒子爆发，粒子上限之和与灯数不超过登记表的数。</summary>
        private F3AutotestAssertion BestiaryPC2AssertFx(string label, string id)
        {
            BestiaryPC2FxBudget budget = default(BestiaryPC2FxBudget);
            bool known = false;
            for (int i = 0; i < BestiaryPC2FxBudgets.Length; i++)
                if (BestiaryPC2FxBudgets[i].Id == id) { budget = BestiaryPC2FxBudgets[i]; known = true; }
            BestiaryPC2FxShot shot;
            if (!known) return AutotestAssertion(label, "FAIL", "fx_not_in_pc2_table", id);
            if (!_bestiaryPC2Fx.TryGetValue(id, out shot)) return AutotestAssertion(label, "FAIL", "fx_not_played", id);
            string metrics = "fx=" + id + ",bursts=" + shot.Bursts + ",particles=" + shot.Particles + "(max " + budget.Particles + "),lights=" + shot.Lights
                + "(max " + budget.Lights + ")";
            string why = shot.Bursts == 0 ? "fx_no_burst" : shot.Particles > budget.Particles ? "fx_over_particle_budget" : shot.Lights > budget.Lights ? "fx_over_light_budget" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>pc2_surge_present：辉光、闷雷、横幅各一次，峰值到位、闷雷走了受击反馈；演完辉光与高空灯都收掉。</summary>
        private F3AutotestAssertion BestiaryPC2AssertSurge(string label)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryPC2Surge s = _bestiaryPC2Surge;
            if (module == null || s == null) return AutotestAssertion(label, "FAIL", module == null ? "bestiary_module_missing" : "surge_not_presented", null);
            StormSurgeRuntime surge = module.Surge;
            int skies = UnityEngine.Object.FindObjectsOfType<BestiaryFxSurgeSky>().Length, skyLights = 0;
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null && light.gameObject.name == BestiaryPC2SkyLight) skyLights++;
            int presented = surge.Presented - s.Presented, thunders = surge.Thunders - s.Thunders, banners = surge.Banners - s.Banners;
            string metrics = "presented=" + presented + ",thunders=" + thunders + ",banners=" + banners + ",shown=" + (BestiaryFxSurgeSky.ShownCount - s.Shown)
                + ",peak=" + BestiaryFxSurgeSky.LastPeak.ToString("F3", CultureInfo.InvariantCulture) + "(peak_alpha " + BestiaryFxSurgeSky.PeakAlpha.ToString("F2", CultureInfo.InvariantCulture) + ")"
                + ",feedback=+" + (BestiaryHitFeel.FeedbackCount - s.Feedback) + ",shakes=+" + (BestiaryHitFx.ShakeCount - s.Shakes)
                + ",skies_left=" + skies + ",sky_lights_left=" + skyLights
                + ",ambient=" + BestiaryPC2Color(s.Ambient) + "->" + BestiaryPC2Color(RenderSettings.ambientLight)
                + ",ambient_intensity=" + s.AmbientIntensity.ToString("F2", CultureInfo.InvariantCulture) + "->" + RenderSettings.ambientIntensity.ToString("F2", CultureInfo.InvariantCulture);
            string why = presented != 1 || BestiaryFxSurgeSky.ShownCount - s.Shown != 1 ? "surge_sky_not_once"
                : BestiaryFxSurgeSky.LastPeak < BestiaryFxSurgeSky.PeakAlpha * 0.8f ? "surge_sky_peak_low"
                : thunders != 1 || BestiaryHitFeel.FeedbackCount - s.Feedback < 1 ? "surge_thunder_not_once"
                : banners != 1 ? "surge_banner_not_once"
                : skies != 0 || skyLights != 0 ? "surge_sky_left_over" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>pc2_swarm_body:&lt;家族&gt;：离主角最近的一只装的是群飞身体（Swarm，BestiaryFxSwarm.Clumps 团、活着）。</summary>
        private F3AutotestAssertion BestiaryPC2AssertSwarm(string label, BestiaryRaid raid, string familyId)
        {
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            BestiaryFamily family = null;
            for (int i = 0; i < raid.DevFamilies.Count; i++)
                if (string.Equals(raid.DevFamilies[i].Id, familyId, StringComparison.Ordinal)) family = raid.DevFamilies[i];
            List<BestiaryMember> found = BestiaryMembers(familyId);
            BestiaryMember m = found.Find(candidate => _priorTrialResidents == null || !_priorTrialResidents.Contains(candidate));
            if (family == null || m == null) return AutotestAssertion(label, "FAIL", family == null ? "family_not_in_raid" : "no_member_of_family", "family=" + familyId);
            _shownRecord = _activeBestiaryStep;
            _shownMember = m;
            BestiaryBody body = raid.DevBodyOf(m);
            string metrics = "family=" + familyId + ",data_body=" + family.Body + ",gait=" + family.Gait + ",body=" + (body == null ? "none" : body.Kind + "/" + body.PartCount)
                + "(want Swarm/" + BestiaryFxSwarm.Clumps + "),alive=" + (body != null && body.Alive);
            string why = family.Body != BestiaryBodyKind.Swarm ? "family_not_swarm_body" : body == null ? "swarm_body_missing"
                : body.Kind != BestiaryBodyKind.Swarm || body.PartCount != BestiaryFxSwarm.Clumps ? "swarm_body_wrong_shape" : !body.Alive ? "swarm_body_not_alive" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        #endregion

        #region 小工具

        /// <summary>这一趟最近刷出的那只风痕，活着才返回。</summary>
        private static BestiaryMember BestiaryPC2LiveWindscar(BestiaryRaid raid)
        {
            BestiaryMember m = raid != null ? raid.Windscar : null;
            return m != null && m.Alive && m.Character != null && m.Character.Health != null && !m.Character.Health.IsDead ? m : null;
        }

        private static string BestiaryPC2Color(Color c)
        {
            return c.r.ToString("F2", CultureInfo.InvariantCulture) + "/" + c.g.ToString("F2", CultureInfo.InvariantCulture) + "/" + c.b.ToString("F2", CultureInfo.InvariantCulture);
        }

        #endregion
    }
}
#endif
