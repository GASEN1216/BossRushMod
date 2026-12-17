#if BOSSRUSH_DEV
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Duckov.Economy;
using Duckov.Economy.UI;
using Duckov.UI;
using Duckov.Weathers;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryRecallTrial
    {
        private readonly List<BestiaryMember> targets = new List<BestiaryMember>();
        private BestiaryRaid raid;

        internal void Reset()
        {
            raid = null;
            targets.Clear();
        }

        internal bool TryArm(BestiaryRaid current, out string evidence)
        {
            raid = current;
            targets.Clear();
            current.DevCollectRecallTargets(targets);
            var ids = new List<string>();
            foreach (BestiaryMember target in targets) ids.Add(target.FamilyId + "#" + target.GetInstanceID());
            evidence = string.Join(",", ids.ToArray());
            return targets.Count > 0;
        }

        internal bool Confirmed(BestiaryRaid current, bool automatic)
        {
            if (!ReferenceEquals(raid, current)) { targets.Clear(); raid = current; }
            if (!automatic && targets.Count == 0) current.DevCollectRecallTargets(targets);
            // Unity 销毁角色后保留托管标记；只有生产距离收回分支置位。
            foreach (BestiaryMember target in targets) if (target.DevRecalledForDistance) return true;
            return false;
        }
    }

    internal sealed partial class F3GameplayValidationRunner
    {
        private F3AutotestStepRecord _activeBestiaryStep, _habitRecord, _shownRecord;
        private Stat _observerStat;
        private Modifier _observerModifier;
        private bool _watchBestiaryEffects;
        private float _nextBestiaryCheckpoint;
        private BestiaryGuideSnapshot _habitStart;
        private BestiaryMember _shownMember, _shownFollower;

        private IEnumerator BestiaryPrepareHabit(F3AutotestStepRecord record)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "prepare_habit", gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP7Raid();
            if (raid == null) { AutotestFail(record, "prepare_habit", "raid_not_open", null, true); yield break; }
            if (record.Id == "BEST_AUTO_GZ_HUNT" || record.Id == "BEST_AUTO_GZ_SCAVENGE")
            {
                // 主角在镜头旁观察，避免官方搜敌先锁主角，导致本应空闲的猎手或拾荒者一直在交战。
                CharacterMainControl player = CharacterMainControl.Main;
                _observerStat = player == null || player.CharacterItem == null ? null : player.CharacterItem.GetStat(GearSetRegistry.StatVisible);
                if (_observerStat == null) { AutotestFail(record, "prepare_habit", "observer_stat_missing", null, true); yield break; }
                _observerModifier = new Modifier(ModifierType.PercentageMultiply, -1f, this);
                _observerStat.AddModifier(_observerModifier);
                if (record.Id == "BEST_AUTO_GZ_SCAVENGE") yield return BestiarySeekQuietStand(player, record);
            }
            _habitRecord = record;
            _huntIdleStaged = false;
            if (record.Id == "BEST_AUTO_GZ_SCAVENGE" || record.Id == "BEST_AUTO_GZ_HUNT")
                raid.DevHoldNatural = () => ReferenceEquals(_habitRecord, record) && !ShouldAbort();
            raid.DevResetFamilyTrial();
            _habitStart = new BestiaryGuideSnapshot();
            raid.DevObserve(ref _habitStart);
            // 让生产 Tick 重新计入空出的名额，再请求领队和手下。
            yield return WaitAutotestReal(1.2f);
        }

        private HashSet<BestiaryMember> _priorTrialResidents;
        private void EndBestiaryTrial()
        {
            BestiaryRaid raid = BestiaryP7Raid();
            if (raid != null) raid.DevHoldNatural = null;
            if (_observerStat != null && _observerModifier != null) _observerStat.RemoveModifier(_observerModifier);
            _observerStat = null;
            _observerModifier = null;
            _activeBestiaryStep = _shownRecord = _habitRecord = null;
            _scavengeBodyAt = null;
            _scavengeIdleStaged = false;
            _photoPropsStep = null;
            _photoProps = null;
            _shownMember = _shownFollower = null;
            _shownMimicDisguised = null;
            _watchBestiaryEffects = false;
            _priorTrialResidents = null;
            // 中断时取景协程的 finally 可能没跑到：输入在这里统一归还。
            BestiaryFreeFramingInput(true);
            foreach (Health h in _shelteredSubjects)
                if (h != null)
                {
                    try { h.SetInvincible(false); }
                    catch (Exception e) { ModBehaviour.DevLog("[Validation] 百兽志用例还原无敌失败: " + e.Message); }
                }
            _shelteredSubjects.Clear();
        }

        /// <summary>天空岛群飞身体用例临时无敌的那几只（EndBestiaryTrial 还原）。</summary>
        private readonly List<Health> _shelteredSubjects = new List<Health>();

        /// <summary>
        /// 天空岛群飞身体（PC2_SI_*）只核身体形状与截图：岛上巡逻队装备高（2026-12-01 实机 Patrol5 一队 q9 枪），
        /// 贴近时会在 1.5 秒内把只有一点血的岚雀群打掉，断言时一只不剩。刷出后到本步结束这几只临时无敌
        /// （官方 Health.SetInvincible 只挡伤害，AI、移动与群飞身体照常），本来就无敌的不碰。
        /// </summary>
        private void BestiaryShelterSubjects(F3AutotestStepRecord record, string familyId)
        {
            int n = 0;
            foreach (BestiaryMember member in BestiaryMembers(familyId))
            {
                Health h = member.Character == null ? null : member.Character.Health;
                if (h == null || h.IsDead || h.Invincible || _shelteredSubjects.Contains(h)) continue;
                h.SetInvincible(true);
                _shelteredSubjects.Add(h);
                n++;
            }
            record.Notes.Add("shelter:" + familyId + "=" + n);
        }

        /// <summary>挨打那几步主角不无敌（命中附带效果才会真的触发），一帧里几把枪同时打中仍可能直接打死（2026-12-01 仓库区搬运工那一步实死）。</summary>
        private const float BestiaryExposedHpBuffer = 2000f;
        private ItemStatsSystem.Stat _exposedHpStat;
        private ItemStatsSystem.Stats.Modifier _exposedHpModifier;

        /// <summary>
        /// 挨打期间给主角生命上限临时加一大截缓冲（同 07f 观察者修饰的做法：加在官方 MaxHealth 属性上，伤害、受击与附带效果照常结算），
        /// 不挨打时由每帧的 ProtectCurrentPlayer 摘掉并把血量压回上限。幂等，没挂时 O(1) 返回。
        /// </summary>
        private void BestiaryExposedBuffer(bool on)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            ItemStatsSystem.Stat stat = on && player != null && player.CharacterItem != null
                ? player.CharacterItem.GetStat("MaxHealth".GetHashCode()) : null;
            if (_exposedHpModifier != null && on && ReferenceEquals(stat, _exposedHpStat)) return;
            if (_exposedHpModifier != null)
            {
                try { if (_exposedHpStat != null) _exposedHpStat.RemoveModifier(_exposedHpModifier); }
                catch (Exception e) { Debug.LogWarning("[BossRushValidation] 摘掉挨打缓冲失败：" + e.Message); }
                _exposedHpStat = null;
                _exposedHpModifier = null;
                Health health = player == null ? null : player.Health;
                if (health != null && !health.IsDead && health.CurrentHealth > health.MaxHealth) health.SetHealth(health.MaxHealth);
            }
            if (stat == null) return;
            _exposedHpModifier = new ItemStatsSystem.Stats.Modifier(ItemStatsSystem.Stats.ModifierType.Add, BestiaryExposedHpBuffer, this);
            stat.AddModifier(_exposedHpModifier);
            _exposedHpStat = stat;
            if (player.Health != null && !player.Health.IsDead) player.Health.SetHealth(player.Health.MaxHealth);
        }

        private bool BestiaryHabitObserved(F3AutotestStepRecord record)
        {
            if (!ReferenceEquals(record, _habitRecord)) return true;
            BestiaryRaid raid = BestiaryP7Raid();
            if (raid == null) return false;
            var now = new BestiaryGuideSnapshot();
            raid.DevObserve(ref now);
            // 07a / 07b 是自然挑家族（不点名刷），清场之后本步里这个槽位真的又刷出了一只才算；展示放在判定之后。
            if (record.Id == "BEST_AUTO_GZ_NIGHT") return now.NightSpawned > _habitStart.NightSpawned;
            if (record.Id == "BEST_AUTO_GZ_WEATHER") return now.WeatherSpawned > _habitStart.WeatherSpawned;
            if (!ReferenceEquals(record, _shownRecord) || ReferenceEquals(_shownMember, null)) return false;
            switch (record.Id)
            {
                case "BEST_AUTO_GZ_ABILITIES": return now.AbilityKinds >= BestiaryGuideJudges.GuideAbilityKinds;
                case "BEST_AUTO_GZ_RARE": return now.RareFlees > _habitStart.RareFlees && _shownMember.DevFledOnSight;
                case "BEST_AUTO_GZ_ELITE": return now.FollowersSpawned > _habitStart.FollowersSpawned && now.PackFollowing > 0;
                case "BEST_AUTO_GZ_ROUT": return now.Routs > _habitStart.Routs && _shownMember.DevRoutedFollower;
                case "BEST_AUTO_GZ_CALL": return now.Calls > _habitStart.Calls && _shownMember.DevCalledToPlayer;
                // 捕猎与翻尸体不截图：同家族任何一只做到都算（2026-12-02 实机：引导已判通过，做的是同家族另一只，等满 25 秒超时）。
                case "BEST_AUTO_GZ_HUNT": return now.Hunts > _habitStart.Hunts && BestiarySameFamilyDid(m => m.DevHunted);
                case "BEST_AUTO_GZ_SCAVENGE": return now.Scavenges > _habitStart.Scavenges && BestiarySameFamilyDid(m => m.DevScavenged);
                default: return false;
            }
        }

        private bool BestiarySameFamilyDid(Func<BestiaryMember, bool> did)
        {
            if (did(_shownMember)) return true;
            foreach (BestiaryMember m in BestiaryMembers(_shownMember.FamilyId)) if (m != null && did(m)) return true;
            return false;
        }

        // 表演前用主游戏相机核模型投影和到模型的墙体遮挡，固定同一只成员供紧随其后的血条和技能取样。
        private IEnumerator BestiaryShowMember(F3AutotestStepRecord record, string selector)
        {
            const string label = "show_member";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryMember target = null;
            _shownFollower = null;
            // 01b 会击倒普通家族。01c 给下一只自然刷新留出时间，沿现有巡访路线换点。
            bool naturalPortrait = record.Id == "BEST_AUTO_GZ_LOOKS" && selector == "common";
            float nextRoam = Time.realtimeSinceStartup + 9f;
            float until = Time.realtimeSinceStartup + (naturalPortrait ? 80f : 9f);
            while (target == null && !ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
                List<BestiaryMember> members = BestiaryMembers(selector);
                if (record.Id == "BEST_AUTO_GZ_SCAVENGE" && _priorTrialResidents != null)
                    members.RemoveAll(m => _priorTrialResidents.Contains(m));
                if (members.Count > 0)
                {
                    BestiaryMember candidate = members[0];
                    // 有编队的展示等真正挂上领队的手下，再把玩家带近；手下出生也需满足 25 m。
                    bool needsPack = selector == "elite" || (record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal)
                        && candidate.FamilyIndex >= 0 && BestiaryP7Raid().DevFamilies[candidate.FamilyIndex].PackFamily != null);
                    if (record.Id == "BEST_AUTO_GZ_HUNT" || record.Id == "BEST_AUTO_GZ_CALL" || record.Id == "BEST_AUTO_GZ_SCAVENGE")
                    {
                        List<BestiaryMember> allies = BestiaryMembers(record.Id == "BEST_AUTO_GZ_HUNT" ? "gz_scav_duckling" : "gz_slingshot_brat");
                        if (allies.Count != 0) { target = candidate; _shownFollower = allies[0]; }
                    }
                    else if (!needsPack) target = candidate;
                    else foreach (BestiaryMember follower in BestiaryMembers("follower"))
                        if (members.Contains(follower.Leader) && follower.LeaderLinked) { target = follower.Leader; _shownFollower = follower; break; }
                }
                if (target == null && naturalPortrait && Time.realtimeSinceStartup >= nextRoam)
                {
                    BestiaryRoam(record);
                    nextRoam = Time.realtimeSinceStartup + 12f;
                }
                if (target == null) yield return WaitAutotestReal(0.25f);
            }
            if (ShouldAbort()) yield break;
            if (target == null) { AutotestFail(record, label, "no_live_subject_or_linked_pack", selector, true); yield break; }
            _shownRecord = record;
            _shownMember = target;
            if (_shownFollower != null && _shownFollower.Alive && record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal))
                BestiaryProtectView(_shownFollower.Character.Health);
            if (record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal) && target.Dormant
                && target.Ability != null && target.Ability.Kind == BestiaryAbilityKind.Ambush)
            {
                Vector3 landed;
                string why;
                if (BestiaryTeleportNear(target.Character.transform.position, target.Ability.Range * 0.6f, out landed, out why))
                    record.Notes.Add("view:approached_dormant_ambusher");
            }
            yield return BestiaryFrameActor(record, target.Character, target.FamilyId);
        }

        /// <summary>
        /// 取景期间目标只挡伤害（官方 Health.SetInvincible，AI 与招式照常），取景一结束还原：2026-12-02 实机 6 步在 2 秒取景里
        /// 就被打倒或自爆（subject_lost）。后面的挨打、击杀、亡语用例看的仍是原来的血量规则；中断时由 EndBestiaryTrial 统一还原。
        /// </summary>
        private IEnumerator BestiaryFrameActor(F3AutotestStepRecord record, CharacterMainControl actor, string selector,
            float stand = 4.5f, float minimum = 0f, float maximum = 9f, Action onHordeVisible = null, bool abilityOwnerOnly = false)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "show_member", gate, null, true); yield break; }
            Health guarded = BestiaryProtectView(actor == null ? null : actor.Health);
            BestiaryHoldFramingInput();
            try
            {
                // 01b/01c 观察已遇到的原家族。暂时定住拍摄对象，近照后归还原来的追路与 AI 状态。
                bool still = record.Id == "BEST_AUTO_GZ_LOOKS" || record.Id == "BEST_AUTO_GZ_FAMILIES";
                using (still && actor != null ? new BestiaryStationarySubject(actor) : null)
                    yield return BestiaryFrameActorCore(record, actor, selector, stand, minimum, maximum, onHordeVisible, abilityOwnerOnly);
            }
            finally
            {
                BestiaryFreeFramingInput(false);
                BestiaryReleaseView(guarded);
            }
        }

        private bool? _shownMimicDisguised;

        private IEnumerator BestiaryFrameForShot(F3AutotestStepRecord record, string action)
        {
            var subject = _shownMember;
            if (!ReferenceEquals(_shownRecord, record) || subject == null || !subject.Alive)
            { AutotestFail(record, "shot", "capture_subject_missing", action, true); yield break; }
            if (BestiaryNeedsSeparatedPortrait(record))
            {
                yield return BestiaryFrameSeparatedPortrait(record, subject);
                yield break;
            }
            bool crate = subject.Mech != null && subject.Mech.Disguised;
            if (record.Id.StartsWith("BEST_AUTO_P11_MIMIC_", StringComparison.Ordinal) && crate != _shownMimicDisguised)
            { AutotestFail(record, "shot", "tracked_mimic_state_changed", action, true); yield break; }
            float min = crate ? BestiaryMimicFrameMin : 0f;
            yield return BestiaryFrameActor(record, subject.Character, subject.FamilyId, Mathf.Max(5f, min + 1f), min, 9f);
            if (_autotest.StepFailed || ShouldAbort()) yield break;
            if (crate && (subject.Mech == null || !subject.Mech.Disguised))
                AutotestFail(record, "shot", "crate_revealed_before_capture", action, true);
            else if (record.Id == "BEST_AUTO_P11_MOUNT" && (subject.Mech == null || !subject.Mech.Mounted
                || subject.Mech.Steed == null || !subject.Mech.Steed.Alive))
                AutotestFail(record, "shot", "rider_dismounted_before_capture", action, true);
        }

        // 第一人称插件接管同一台 renderCamera。按俯视投影选点之前通过它的公开接口借用俯视，整轮结束时归还。
        private Type _cameraControllerType;
        private bool _cameraApiChecked, _restoreFirstPerson;

        private bool BestiaryUseOverhead(F3AutotestStepRecord record)
        {
            if (!_cameraApiChecked)
            {
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    _cameraControllerType = assembly.GetType("FirstPersonCamera.FirstPersonCameraController", false);
                    if (_cameraControllerType != null) break;
                }
                _cameraApiChecked = true;
            }
            if (_cameraControllerType == null) return true;
            try
            {
                object controller = _cameraControllerType.GetProperty("Instance").GetValue(null, null);
                if ((controller as UnityEngine.Object) == null) return true;
                var mode = _cameraControllerType.GetProperty("IsFirstPersonMode");
                if (!(bool)mode.GetValue(controller, null)) return true;
                _restoreFirstPerson = true;
                _cameraControllerType.GetMethod("SetFirstPerson", new[] { typeof(bool) }).Invoke(controller, new object[] { false });
                record.Notes.Add("camera:first_person_to_overhead");
                if (!(bool)mode.GetValue(controller, null)) return true;
            }
            catch (Exception e) { record.Notes.Add("camera:" + e.GetBaseException().Message); }
            AutotestFail(record, "camera", "overhead_camera_unavailable", null, true);
            return false;
        }

        private void BestiaryReturnCamera()
        {
            if (_restoreFirstPerson && _cameraControllerType != null)
            {
                try
                {
                    object controller = _cameraControllerType.GetProperty("Instance").GetValue(null, null);
                    if ((controller as UnityEngine.Object) != null)
                        _cameraControllerType.GetMethod("SetFirstPerson", new[] { typeof(bool) }).Invoke(controller, new object[] { true });
                }
                catch (Exception e) { Debug.LogWarning("[BossRushValidation] 归还第一人称视角失败：" + e.GetBaseException().Message); }
            }
            _restoreFirstPerson = _cameraApiChecked = false;
            _cameraControllerType = null;
        }

        /// <summary>
        /// 取景期间按住官方输入（同官方 View、F3 菜单的 InputManager.DisableInput）。输入开着时官方每帧按鼠标重设主角瞄准点，
        /// 镜头也朝鼠标偏出最多 maxAimOffset（GameCamera.UpdateAimOffsetNormal）：2026-12-02 两轮实机鼠标停在画面上沿，
        /// 贴身 1 m 的目标落在画面 y≈0.13–0.2，贴到 0.1 m 时出了安全区，挪 1.5–4.5 m 也拉不回来（no_reachable_viewpoint，moves=0）。
        /// 按住之后官方把镜头偏移收回 0，瞄准点保持本用例设的方向。按层数计，嵌套取景只在最外层归还；关卡换了 InputManager
        /// 就不在新的上面放开（官方 ActiveInput 直接解引用当前实例）。F3 菜单与取消走 Unity 原生按键，不受影响。
        /// </summary>
        private InputManager _framingInputOwner;
        private int _framingInputDepth;

        private void BestiaryHoldFramingInput()
        {
            if (_framingInputDepth++ > 0) return;
            try
            {
                InputManager manager = BossRushUIKit.CurrentInputManager;
                if (manager == null) return;
                InputManager.DisableInput(gameObject);
                _framingInputOwner = manager;
            }
            catch (Exception e) { Debug.LogWarning("[BossRushValidation] 取景时按住官方输入失败：" + e.Message); }
        }

        /// <summary>all 为真（EndBestiaryTrial 统一收尾）时不论层数直接归还。</summary>
        private void BestiaryFreeFramingInput(bool all)
        {
            if (!all && _framingInputDepth > 1) { _framingInputDepth--; return; }
            _framingInputDepth = 0;
            InputManager owner = _framingInputOwner;
            _framingInputOwner = null;
            if (owner == null) return;
            try { if (owner == BossRushUIKit.CurrentInputManager) InputManager.ActiveInput(gameObject); }
            catch (Exception e) { Debug.LogWarning("[BossRushValidation] 取景后归还官方输入失败：" + e.Message); }
        }

        private IEnumerator BestiaryFrameActorCore(F3AutotestStepRecord record, CharacterMainControl actor, string selector,
            float stand, float minimum, float maximum, Action onHordeVisible, bool abilityOwnerOnly)
        {
            const string label = "show_member";
            string gate;
            CharacterMainControl player = CharacterMainControl.Main;
            Camera camera = GameCamera.Instance == null ? Camera.main : GameCamera.Instance.renderCamera;
            if (camera == null || player == null) { AutotestFail(record, label, "no_game_camera_or_player", selector, true); yield break; }
            if (actor == null || actor.Health == null || actor.Health.IsDead)
            { AutotestFail(record, label, "no_live_subject", selector, true); yield break; }
            var member = actor.GetComponent<BestiaryMember>();
            var box = member != null && member.Mech != null && member.Mech.Disguised ? member.Mech.Box : null;
            Renderer[] renderers = box != null ? box.GetComponentsInChildren<Renderer>(true) : actor.GetComponentsInChildren<Renderer>(true);
            // 编队展示与截图已独立核对两只。读取领队的实际招式时，同伴走出画面不会改变领队的施法。
            bool needsCompanion = !abilityOwnerOnly && ReferenceEquals(_shownRecord, record) && _shownMember != null
                && actor == _shownMember.Character && !ReferenceEquals(_shownFollower, null);
            CharacterMainControl companion = needsCompanion && _shownFollower != null && _shownFollower.Alive ? _shownFollower.Character : null;
            if (needsCompanion && companion == null)
            { AutotestFail(record, label, "linked_companion_lost", selector, true); yield break; }
            Renderer[] pair = companion == null ? null : companion.GetComponentsInChildren<Renderer>(true);
            float nextMove = 0f, visibleSince = -1f;
            float longestView = 0f;
            int moves = 0;
            float started = Time.realtimeSinceStartup;
            bool stagingTried = false;
            bool canStage = record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal) || record.Id == "BEST_AUTO_P6_FLIP"
                || record.Id == "BEST_AUTO_P9_CHAMPION_KILL" || record.Id == "BEST_AUTO_P11_VEIL_DOWN" || ReferenceEquals(_habitRecord, record)
                || ((record.Id == "BEST_AUTO_P5_SHELL" || record.Id == "BEST_AUTO_P5_HEADSHOT" || record.Id == "BEST_AUTO_P8_SWARM" || BestiaryNeedsMechanicPhoto(record)) && member != null
                    && _priorTrialResidents != null && !_priorTrialResidents.Contains(member))
                || (box == null && member != null && member.Mech != null && !member.Mech.Disguised
                    && record.Id.StartsWith("BEST_AUTO_P11_MIMIC_", StringComparison.Ordinal));
            bool bodyPhoto = ReferenceEquals(_shownRecord, record) && member != null && member == _shownMember
                && (record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal) || BestiaryNeedsMechanicPhoto(record));
            bool playerInPhoto = bodyPhoto && BestiaryNeedsMechanicPhoto(record);
            bool separated = bodyPhoto && minimum >= 3f && BestiaryNeedsSeparatedPortrait(record);
            bool hordeTarget = onHordeVisible != null && member != null && selector == member.FamilyId;
            bool scavengePair = companion != null && record.Id == "BEST_AUTO_GZ_SCAVENGE" && !_scavengeBodyAt.HasValue;
            bool revealed = false;
            string why = "no_visible_model";
            Vector3 viewport = Vector3.zero;
            var tried = new List<Vector3>();
            Vector3 triedFor = actor.transform.position;
            float until = Time.realtimeSinceStartup + (record.Id == "BEST_AUTO_FAM_TG_LAIR_MUDEEL" ? 14f : 6f);
            // 截止时间限制寻找站位。已经开始的连续观测多给到下一次采样，仍须完整看满 0.8 秒。
            while (!ShouldAbort() && actor != null && actor.Health != null && !actor.Health.IsDead
                && (Time.realtimeSinceStartup < until || visibleSince >= 0f))
            {
                if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
                if (_autotest.PlayerExposed) BestiaryKeepPlayerAlive();
                float now = Time.realtimeSinceStartup;
                Vector3 at = actor.transform.position;
                // 编队与习性合影的两只可能位于主角瞄准线的两侧。迷雾会反复藏起配角，即使原先已显示。
                // 只在演练取景期间维持两只可画，连续时间、网格、墙体和后续行为见证仍分别核对。
                if (companion != null && now - started >= 1.5f
                    && (ReferenceEquals(_habitRecord, record) || record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal)))
                {
                    if (actor.Hidden) actor.Show();
                    if (companion.Hidden) companion.Show();
                }
                // 钻地家族的身体实际位于地下。让这只展示对象在当前位置停步，自然冒出后才计可见时间。
                var burrow = member == null ? null : member.Body as BestiaryBody;
                if (record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal) && burrow != null
                    && burrow.Underground && actor.GetComponentInChildren<AICharacterController>() is AICharacterController ai && ai.IsMoving())
                    ai.StopMove();
                Vector3 aimAt = companion == null ? at : Vector3.Lerp(at, companion.transform.position, 0.5f);
                player.SetAimPoint(aimAt + Vector3.up * BestiaryAbilityFx.BodyLift);
                float distance = Vector3.Distance(player.transform.position, at);
                Vector3 otherView;
                // 距离窗只在连续可见开始时核对：近身追击的怪在 0.8 秒里必然贴上来，窗口是给后续挑衅摆站位用的，
                // 可见性本身仍要求整段不断。
                if (!actor.Hidden && (visibleSince >= 0f || (distance >= minimum && distance <= maximum)) && BestiaryVisibleModel(camera, renderers, out viewport)
                    && (!bodyPhoto || BestiaryPhotoBodyVisible(camera, renderers))
                    && (!separated || BestiaryPortraitDetailsVisible(camera, member))
                    && (!scavengePair || (companion != null && (companion.transform.position - at).sqrMagnitude <= 6.25f
                        && FieldAdventureRoute.IsWalkable(at, companion.transform.position)))
                    && (!playerInPhoto || BestiaryPointInView(camera, player.transform.position + Vector3.up * 0.8f))
                    && (pair == null || (companion != null && !companion.Hidden && _shownFollower.Alive && BestiaryVisibleModel(camera, pair, out otherView))))
                {
                    if (visibleSince < 0f) visibleSince = now;
                    longestView = Mathf.Max(longestView, now - visibleSince);
                    if (now - visibleSince >= 0.8f)
                    {
                        string metrics = string.Format(CultureInfo.InvariantCulture, "family={0},instance={1},distance_m={2:F1},viewport={3:F2}/{4:F2},moves={5}",
                            selector, actor.GetInstanceID(), distance, viewport.x, viewport.y, moves);
                        if (companion != null) metrics += ",follower=" + companion.GetInstanceID();
                        record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
                        AutotestLog(record.Id, "subject", metrics);
                        if (onHordeVisible != null) onHordeVisible();
                        yield break;
                    }
                }
                else
                {
                    visibleSince = -1f;
                    if (now >= until) break;
                    if (now >= nextMove)
                    {
                        nextMove = now + 0.8f;
                        Vector3 landed;
                        // 官方战争迷雾（DuckovHider）把画面里的目标藏着：2026-12-02 实机零号区 4.5 m 内连挪 6 次仍被藏。
                        // 只在展示这一步让它显形一次（官方 Show），迷雾下次由藏转显时照常接管；不改生产逻辑。
                        if (!revealed && now - started >= 1.5f && (actor.Hidden || (companion != null && companion.Hidden)))
                        {
                            revealed = true;
                            actor.Show();
                            if (companion != null) companion.Show();
                            record.Notes.Add("view:fog_revealed");
                            until = Mathf.Max(until, now + 2.5f);
                            continue;
                        }
                        if (canStage && !stagingTried && now - started >= 2f)
                        {
                            stagingTried = true;
                            bool staged = false;
                            yield return BestiaryStageView(record, camera, player, actor, renderers, companion, pair, bodyPhoto, stand, minimum, maximum, () => staged = true);
                            if (staged)
                            {
                                record.Notes.Add("view:placed_subject_on_visible_ground");
                                tried.Clear();
                                until = Mathf.Max(until, Time.realtimeSinceStartup + 2.5f);
                                continue;
                            }
                        }
                        Vector3 focus = companion == null ? at : Vector3.Lerp(at, companion.transform.position, 0.5f);
                        if ((focus - triedFor).sqrMagnitude > 4f) { tried.Clear(); triedFor = focus; }
                        bool found = BestiaryFindViewpoint(camera, player, focus, stand, minimum, maximum, tried, out landed, bodyPhoto ? renderers : null);
                        // 拴桩的养蜂鸭可以从更远的无遮挡地面交战；只移动观察者，仍需看见同一只活体。
                        if (!found && hordeTarget)
                        {
                            maximum = 24f;
                            found = BestiaryFindViewpoint(camera, player, focus, 18f, 2f, maximum, tried, out landed);
                        }
                        if (!found && (hordeTarget || record.Id == "BEST_AUTO_GZ_FAMILIES" || record.Id == "BEST_AUTO_GZ_LOOKS"))
                            found = BestiaryFindViewpoint(camera, player, focus, stand, minimum, maximum, tried, out landed, probeFromGround: true);
                        if (found)
                        {
                            moves++;
                            tried.Add(landed);
                            player.SetPosition(landed);
                            if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                            why = actor.Hidden ? "subject_hidden_by_fog" : "model_off_screen_or_wall_blocked";
                        }
                        else why = "no_reachable_viewpoint";
                    }
                }
                yield return null;
            }
            if (onHordeVisible != null)
            {
                record.Notes.Add("horde_view_missed=" + selector + ",reason=" + (actor == null || actor.Health == null || actor.Health.IsDead ? "subject_lost"
                    : why + ",at=" + actor.transform.position + ",eye=" + player.transform.position + ",moves=" + moves + ",meshes=" + BestiaryVisibilityDiag(camera, renderers)));
                yield break;
            }
            if (!ShouldAbort()) AutotestFail(record, label, actor == null || actor.Health == null || actor.Health.IsDead ? "subject_lost" : why,
                string.Format(CultureInfo.InvariantCulture, "selector={0},moves={1},distance_m={2:F1},hidden={3},renderers={4}{5}", selector, moves,
                    actor == null || player == null ? -1f : Vector3.Distance(player.transform.position, actor.transform.position), actor != null && actor.Hidden,
                    actor == null ? "none" : BestiaryVisibilityDiag(camera, renderers) + ",at=" + actor.transform.position + ",eye=" + player.transform.position + ",continuous_s=" + longestView.ToString("F2", CultureInfo.InvariantCulture)
                        + ",distance_window=" + minimum.ToString("F1", CultureInfo.InvariantCulture) + "-" + maximum.ToString("F1", CultureInfo.InvariantCulture),
                    pair == null ? string.Empty : ",companion=" + (companion == null || companion.Health == null || companion.Health.IsDead ? "lost"
                        : BestiaryVisibilityDiag(camera, pair) + ",companion_hidden=" + companion.Hidden + ",companion_at=" + companion.transform.position))
                + (bodyPhoto ? ",body_framed=" + BestiaryPhotoBodyVisible(camera, renderers) : string.Empty), true);
        }

        /// <summary>沿目标周围 16 个方向找同层、连通且符合指定距离的站位，再移动玩家。</summary>
        private static bool BestiaryTeleportNear(Vector3 target, float meters, out Vector3 landed, out string why, float minimumHorizontal = 0f)
        {
            landed = target;
            why = null;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { why = "no_player"; return false; }
            Vector3 away = player.transform.position - target;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            float radius = Mathf.Max(1.5f, meters);
            Vector3 anchor = SpawnPositionHelper.IsReachableAnchor(target) ? target : player.transform.position;
            for (int i = 0; i < 16; i++)
            {
                Vector3 want = target + Quaternion.AngleAxis(i * 22.5f, Vector3.up) * away.normalized * radius;
                if (!SpawnPositionHelper.TryResolveReachableFrom(want, anchor, 3f, 0f, out landed)
                    || Mathf.Abs(landed.y - target.y) > 3.5f || BestiaryP7Horizontal(landed, target) < minimumHorizontal
                    || Mathf.Abs(BestiaryP7Horizontal(landed, target) - radius) > Mathf.Min(2.5f, radius * 0.5f)) continue;
                string gate;
                if (!AutotestWriteAllowed(out gate)) { why = gate; return false; }
                player.SetPosition(landed);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                return true;
            }
            why = "no_connected_landing_at_distance";
            return false;
        }

        /// <summary>
        /// 给取景找站位：先排「准星正对目标」的一侧（官方战争迷雾按玩家瞄准方向揭示，背对目标时夜里、室内只剩近身一圈），
        /// 再排镜头背后起顺时针 8 个方向；每个方向从 stand 往近收几档。每个候选都要从目标（目标不在导航面时退回玩家）走得到、
        /// 高差 ≤ 2 m、距离落在窗里，并按传送后镜头整体平移预测目标落在画面安全区、镜头与玩家到目标之间没有墙。
        /// 试过的站位跳过，目标走开 2 m 后重来；全都试过就从头再给。
        /// </summary>
        private static bool BestiaryFindViewpoint(Camera camera, CharacterMainControl player, Vector3 focus, float stand,
            float minimum, float maximum, List<Vector3> tried, out Vector3 landed, Renderer[] photoBody = null, bool probeFromGround = false)
        {
            landed = Vector3.zero;
            Vector3 here = player.transform.position;
            Vector3 anchor = SpawnPositionHelper.IsReachableAnchor(focus) ? focus : here;
            Vector3 aim = Vector3.ProjectOnPlane(player.GetCurrentAimPoint() - here, Vector3.up);
            Vector3 back = Vector3.ProjectOnPlane(-camera.transform.forward, Vector3.up);
            if (back.sqrMagnitude < 0.01f) back = Vector3.back;
            back.Normalize();
            float low = Mathf.Max(minimum, 1.5f), high = Mathf.Max(low, maximum);
            var radii = new List<float>(4);
            foreach (float r in new[] { stand, stand * 0.7f, stand * 0.5f, 3.5f })
            {
                float clamped = Mathf.Clamp(r, low, high);
                bool known = false;
                foreach (float k in radii) if (Mathf.Abs(k - clamped) < 0.5f) { known = true; break; }
                if (!known) radii.Add(clamped);
            }
            var directions = new List<Vector3>(9);
            if (aim.sqrMagnitude > 0.25f) directions.Add(-aim.normalized);
            for (int k = 0; k < 8; k++) directions.Add(Quaternion.Euler(0f, k * 45f, 0f) * back);
            Vector3 eye = focus + Vector3.up * 0.8f;
            Renderer body = photoBody == null ? null : BestiaryLargestVisibleMesh(camera, photoBody);
            Vector3 first = Vector3.zero;
            bool any = false;
            foreach (Vector3 direction in directions)
                foreach (float radius in radii)
                {
                    Vector3 point;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(focus + direction * radius, anchor, 1.5f, 0f, out point)) continue;
                    float d = Vector3.Distance(point, focus);
                    if (Mathf.Abs(point.y - focus.y) > 2f || d < minimum || d > maximum) continue;
                    Vector3 shift = point - here;
                    if (body != null && !BestiaryPhotoBodyVisible(camera, body, Vector3.zero, shift)) continue;
                    // 室内屋顶显隐会随玩家进屋改变。最后可先试地面视线连通的站位；落地后仍用真相机连续观察。
                    if ((!probeFromGround && (!BestiaryPointInShiftedView(camera, eye, shift) || !BestiaryPhotoPropsClear(camera, eye, shift)))
                        || Physics.Linecast(point + Vector3.up * 1.2f, eye, Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                    bool seen = false;
                    foreach (Vector3 old in tried) if ((old - point).sqrMagnitude < 1f) { seen = true; break; }
                    if (!seen) { landed = point; return true; }
                    if (!any) { first = point; any = true; }
                }
            if (!any) return false;
            tried.Clear();
            landed = first;
            return true;
        }

        /// <summary>
        /// spawn:&lt;家族&gt;[:&lt;米&gt;[:&lt;只数&gt;]]：在主角前方刷指定家族（BestiaryRaid.DevSpawnFamily：跳过挑家族的概率、槽位与环带，
        /// 存活上限、性能上限、冻结与在途照挡），逐只等待实例。展示步骤为单体找屏内近点，编队先按通常距离生成手下。
        /// </summary>
        private IEnumerator BestiarySpawn(F3AutotestStepRecord record, string familyId, float meters, int count)
        {
            string label = "action:spawn:" + familyId, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            bool family = record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal);
            Func<bool> currentTrial = () => ReferenceEquals(_activeBestiaryStep, record) && ReferenceEquals(BestiaryP7Raid(), raid) && !ShouldAbort()
                && !_autotest.StepFailed && AutotestWriteAllowed(out gate);
            bool fresh = _priorTrialResidents == null;
            if (fresh) _priorTrialResidents = raid.DevTrialResidents();
            raid.DevHoldNatural = currentTrial;
            bool stagedMimic = record.Id.StartsWith("BEST_AUTO_P11_MIMIC_", StringComparison.Ordinal) || record.Id == "BEST_AUTO_P11_TAPE_MIMIC";
            if (fresh && (family || stagedMimic
                || record.Id.StartsWith("BEST_AUTO_P5_", StringComparison.Ordinal)
                || record.Id.StartsWith("BEST_AUTO_FXB1_REAL_", StringComparison.Ordinal)))
            {
                // 独立家族展示这一步里按住巢穴补刷与普通刷怪（补手下、代刷、事件与拟态照常）：清场后巢穴不再当场补刷占性能上限，
                // 自然刷出的别家也不来抢名额、打展示对象。判断随步骤结束失效；上限本身不放宽。
                raid.DevResetFamilyTrial();
            }
            BestiaryFamily definition = BestiaryP6Family(familyId);
            bool stagedCombat = record.Id.StartsWith("BEST_AUTO_P5_", StringComparison.Ordinal)
                || record.Id.StartsWith("BEST_AUTO_P6_", StringComparison.Ordinal) || record.Id.StartsWith("BEST_AUTO_P11_", StringComparison.Ordinal)
                || record.Id.StartsWith("BEST_AUTO_PC2_", StringComparison.Ordinal) || record.Id.StartsWith("BEST_AUTO_PC3_", StringComparison.Ordinal)
                || record.Id.StartsWith("BEST_AUTO_FXB1_REAL_", StringComparison.Ordinal) || record.Id == "BEST_AUTO_GZ_LOOT_BUDGET"
                || record.Id == "BEST_AUTO_PC1_CANDLE" || record.Id == "BEST_AUTO_PC1_SMOKE";
            bool showcase = family || ReferenceEquals(_habitRecord, record) || record.Id == "BEST_AUTO_P5_HEAL" || record.Id == "BEST_AUTO_P8_SWARM"
                || record.Id == "BEST_AUTO_P11_MOUNT"
                || (stagedCombat && definition != null && definition.PackFamily == null);
            int want = Mathf.Clamp(count, 1, 6), made = 0;
            string why = null;
            bool relocated = false, standTried = false, snapped = false;
            int fights = 0, completionRetries = 0;
            for (int n = 0; n < want && !ShouldAbort(); n++)
            {
                bool? retained = null;
                Vector3? trialPosition = null;
                if (fresh && n == 0 && (stagedMimic || BestiaryNeedsMechanicPhoto(record) || record.Id == "BEST_AUTO_FAM_TG_LAIR_MUDEEL")
                    && CharacterMainControl.Main != null)
                {
                    Vector3 direction, visibleFloor;
                    float exhibitDistance = record.Id == "BEST_AUTO_P5_ORBIT" ? 15f : 5f;
                    if (stagedMimic) exhibitDistance = BestiaryMimicFrameMin + 3f;
                    if (BestiaryTryFxStage(record, CharacterMainControl.Main, exhibitDistance, out direction, out visibleFloor))
                        trialPosition = visibleFloor;
                }
                float until = Time.realtimeSinceStartup + BestiarySpawnWaitSeconds;
                // 别的在途（环带自己正在造的那只）挡着就等它落地再试。主角倒下直接停；主角站在导航面外先挪回一次；
                // 被性能上限挡住先离开醒着的营地一次（BestiaryQuietRelocate），再按原规则等名额。
                while (!ShouldAbort() && AutotestWriteAllowed(out gate) && Time.realtimeSinceStartup < until)
                {
                    why = raid.DevSpawnFamily(familyId, meters, showcase, currentTrial, success => retained = success, trialPosition);
                    if (why == null || why == "player_dead") break;
                    if (why == "player_off_navmesh" && !snapped) { snapped = true; BestiarySnapToNavmesh(record); }
                    // 近景展示只收主角 9 m 内同层、画面里的点；室内（2026-12-02 实机 J-Lab 9 步）一个都没有时改回通常距离刷，
                    // 取景照旧由 show_member 移动主角完成。
                    else if (why == "no_reachable_point" && showcase && definition != null && definition.PackFamily == null)
                    {
                        showcase = false;
                        record.Notes.Add("placement:no_close_point->regular");
                        continue;
                    }
                    else if (why == "no_reachable_point" && !standTried && CharacterMainControl.Main != null)
                    {
                        standTried = true;
                        Vector3? standAt = null;
                        // 等待在途名额与枚举两段可走路线是两件事。给分帧寻路单独留时间，受整步预算和取消门保护。
                        until = Mathf.Max(until, Time.realtimeSinceStartup + 2f * BestiarySpawnWaitSeconds);
                        yield return raid.DevFindTrialStand(CharacterMainControl.Main.transform.position, meters,
                            definition != null && definition.PackFamily != null, () => currentTrial() && Time.realtimeSinceStartup < until,
                            (stand, spawn) => { standAt = stand; trialPosition = spawn; });
                        if (!standAt.HasValue && currentTrial() && CharacterMainControl.Main != null
                            && (CharacterMainControl.Main.transform.position - _bestiaryRaidStart).sqrMagnitude > 64f && BestiarySolidFloor(_bestiaryRaidStart))
                        {
                            until = Time.realtimeSinceStartup + BestiarySpawnWaitSeconds;
                            record.Notes.Add("placement:try_raid_entrance");
                            yield return raid.DevFindTrialStand(_bestiaryRaidStart, meters, definition != null && definition.PackFamily != null,
                                () => currentTrial() && Time.realtimeSinceStartup < until,
                                (stand, spawn) => { standAt = stand; trialPosition = spawn; });
                        }
                        if (standAt.HasValue && currentTrial() && CharacterMainControl.Main != null && AutotestWriteAllowed(out gate))
                        {
                            CharacterMainControl.Main.SetPosition(standAt.Value);
                            if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                            record.Notes.Add("placement:walkable_pair,stand=" + standAt.Value + ",spawn=" + trialPosition.Value);
                            continue;
                        }
                        if (currentTrial() && CharacterMainControl.Main != null)
                            record.Notes.Add("placement:no_walkable_pair_from=" + CharacterMainControl.Main.transform.position);
                    }
                    // 官方营地或编队名额满时，有单独的一次安静点重试。
                    else if ((why == "blocked_" + BestiarySpawnBlock.OfficialActive || why == "blocked_pack_room") && !relocated)
                    {
                        relocated = true;
                        if (BestiaryQuietRelocate(record, raid)) until = Mathf.Max(until, Time.realtimeSinceStartup + BestiarySpawnWaitSeconds);
                    }
                    else if (why == "blocked_AliveCap" || why == "blocked_pack_room" || why == "blocked_OfficialActive")
                    {
                        if (raid.DevFreeTrialSlot(_priorTrialResidents)) record.Notes.Add("room:recalled_prior_subject");
                        else if (why != "blocked_AliveCap" && fights < 3 && CharacterMainControl.Main != null)
                        {
                            CharacterMainControl opponent = raid.DevOrdinaryOpponent(CharacterMainControl.Main.transform.position);
                            if (opponent != null)
                            {
                                fights++;
                                yield return BestiaryFrameActor(record, opponent, "room_" + opponent.characterPreset.nameKey);
                                if (!currentTrial()) yield break;
                                if (opponent != null && opponent.Health != null && !opponent.Health.IsDead
                                    && HurtAutotestToDeath(opponent, CharacterMainControl.Main))
                                    record.Notes.Add("room:ordinary_opponent_down");
                            }
                        }
                    }
                    yield return WaitAutotestReal(0.5f);
                }
                if (why != null || !AutotestWriteAllowed(out gate) || ShouldAbort()) break;
                // 发起之后另起一段等待：请求可能在重试快到期时才被接下（巢穴主先备身体），不和请求重试共用期限。
                float done = Time.realtimeSinceStartup + BestiarySpawnWaitSeconds;
                while (!retained.HasValue && Time.realtimeSinceStartup < done && currentTrial()) yield return null;
                if (retained != true)
                {
                    why = retained.HasValue ? "spawn_discarded" : "spawn_completion_timeout";
                    record.Notes.Add("spawn_completion=" + why + ",last_block=" + raid.DevLastBlock + ",current_block=" + raid.DevBlockNow);
                    // 异步造怪期间官方角色可能醒来。只有生产管线明确退回本只和预算，才能再请求同一个名额。
                    if (retained == false && raid.DevLastBlock == BestiarySpawnBlock.OfficialActive
                        && currentTrial() && completionRetries++ < 2)
                    {
                        yield return WaitAutotestReal(0.5f);
                        n--;
                        continue;
                    }
                    break;
                }
                if (record.Id == "BEST_AUTO_P3_DROP_COMMON" || (record.Id == "BEST_AUTO_GZ_HUNT" && familyId == "gz_scav_duckling"))
                    BestiaryShelterSubjects(record, familyId);
                made++;
            }
            string metrics = "family=" + familyId + ",made=" + made + "/" + want + ",placement=" + (showcase ? "showcase" : "regular") + ",requested_m=" + meters.ToString("F0", CultureInfo.InvariantCulture);
            record.Notes.Add("spawn:" + metrics);
            if (made < want) AutotestFail(record, label, why ?? "aborted", metrics, true);
            else if (record.Id.StartsWith("BEST_AUTO_PC2_SI_", StringComparison.Ordinal)) BestiaryShelterSubjects(record, familyId);
        }

        /// <summary>招式用例里对方贴在主角身上算「重叠」的水平距离。</summary>
        private const float BestiaryCastOverlap = 1.5f;

        /// <summary>
        /// 招式用例挑衅之后的站位：对方贴在主角身上（官方幽灵底模会飘到主角身上；2026-12-01 实机雷光幽灵、风痕都贴在 0.1 m 等满 90 秒），
        /// 或扑咬这类要隔开 MinCastRange 才放的被追到身前（草狼崽 0.3–1.7 m，25 秒一次没扑），就把主角挪到离它 stand 米、
        /// 与它连通的可走点，瞄准它、镜头跟上。挑衅刚把它的目标设成主角，下一次每秒判定就在可放的距离里。不碰触发条件本身。
        /// </summary>
        private static void BestiaryKeepCastGap(F3AutotestStepRecord record, BestiaryMember m, BestiaryAbility a, float stand)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || m == null || m.Character == null || a == null || a.Kind == BestiaryAbilityKind.Ambush) return;
            Vector3 at = m.Character.transform.position;
            float need = BestiaryAbilityRules.NeedsGap(a) ? BestiaryAbilityRules.MinCastRange + 0.5f : BestiaryCastOverlap;
            Vector3 flat = Vector3.ProjectOnPlane(player.transform.position - at, Vector3.up);
            if (flat.magnitude >= need) return;
            Vector3 dir = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.ProjectOnPlane(-player.transform.forward, Vector3.up);
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.back;
            float distance = Mathf.Max(stand, need + 1f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 landed;
                Vector3 spot = at + Quaternion.Euler(0f, (i + 1) / 2 * (i % 2 == 0 ? 45f : -45f), 0f) * dir * distance;
                if (!SpawnPositionHelper.TryResolveReachableFrom(spot, at, 1.5f, 0f, out landed)
                    || Vector3.ProjectOnPlane(landed - at, Vector3.up).magnitude < need) continue;
                player.SetPosition(landed);
                player.SetAimPoint(at + Vector3.up * BestiaryAbilityFx.BodyLift);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                record.Notes.Add("cast_gap:" + m.FamilyId + "=" + Vector3.ProjectOnPlane(landed - at, Vector3.up).magnitude.ToString("F1", CultureInfo.InvariantCulture));
                return;
            }
            record.Notes.Add("cast_gap:" + m.FamilyId + "=no_reachable_spot");
        }

        /// <summary>主角站在导航面外（台面、箱顶）时刷怪的锚点吸不上：挪到 8 米内最近的可走点，同步镜头。</summary>
        private static bool BestiarySnapToNavmesh(F3AutotestStepRecord record)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            AstarPath astar = AstarPath.active;
            if (player == null || astar == null) return false;
            Pathfinding.NNInfo near = astar.GetNearest(player.transform.position, Pathfinding.NNConstraint.Walkable);
            bool moved = near.node != null && Vector3.Distance(near.position, player.transform.position) <= 8f;
            if (moved)
            {
                player.SetPosition(near.position);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
            }
            record.Notes.Add("snap_to_navmesh=" + (moved ? "moved" : "no_walkable_node_within_8m"));
            return moved;
        }

        /// <summary>
        /// 刷怪被性能上限挡住时离开醒着的营地：落到本子场景刷点里附近活着的官方角色最少、和主角连通的一处（BestiaryRaid.DevQuietLanding）。
        /// 只换主角的位置，名额仍由官方 / Mod 图自己的距离休眠放出来。
        /// </summary>
        private static bool BestiaryQuietRelocate(F3AutotestStepRecord record, BestiaryRaid raid)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return false;
            Vector3 best;
            int crowd, here;
            string why = null;
            bool found = raid.DevQuietLanding(player.transform.position, out best, out crowd, out here);
            bool moved = found && AutotestWriteAllowed(out why);
            if (moved)
            {
                player.SetPosition(best);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
            }
            record.Notes.Add("quiet_relocate:officials_near=" + here + "->" + crowd + ",moved=" + (moved ? "true" : found ? why : "no_quieter_point"));
            return moved;
        }

        private bool BestiaryApproachNow(F3AutotestStepRecord record, string selector, float meters, bool failOnLanding)
        {
            List<BestiaryMember> members = BestiaryMembers(selector);
            BestiaryMember target = ReferenceEquals(_shownRecord, record) && _shownMember != null && members.Contains(_shownMember)
                ? _shownMember : BestiaryPickTarget(members, selector);
            // 精英优先挑还带着手下的；性能上限或编队空位不够时领队可能一个手下都没补上（2026-12-01 实机 P8_HUNTERS），
            // 贴近这一步就退到最近的领队本人，并记下来。
            if (target == null && selector == "elite" && members.Count > 0)
            {
                target = members[0];
                record.Notes.Add("approach_elite_without_followers=" + target.FamilyId);
            }
            if (!BestiaryP11SelectMimic(record, selector, members, ref target) || target == null) return false;
            // 贴近到见证机制之间有一段反应时间。挡住旁人提前击倒原对象，演练规定的击杀仍走官方伤害。
            if (record.Id == "BEST_AUTO_P11_THIEF_STEAL" || record.Id == "BEST_AUTO_P11_VEIL_DOWN")
                BestiaryProtectView(target.Character.Health);
            Vector3 landed;
            string why;
            // 看箱子时保留现形半径外的落脚点；专门走近触发的两米步骤仍可走进半径内。
            float minimum = target.Mech != null && target.Mech.Disguised && meters >= BestiaryMimicFrameMin ? BestiaryMimicFrameMin : 0f;
            if (!BestiaryTeleportNear(target.Character.transform.position, meters, out landed, out why, minimum))
            {
                if (failOnLanding) AutotestFail(record, "action:approach:" + selector, why, target.FamilyId, false);
                return false;
            }
            record.Notes.Add("approach=" + target.FamilyId);
            if (minimum > 0f) record.Notes.Add("crate_observation_distance_m=" + BestiaryP7Horizontal(landed, target.Character.transform.position).ToString("F1", CultureInfo.InvariantCulture));
            return true;
        }

        private IEnumerator BestiaryVisibleStrike(F3AutotestStepRecord record, string selector, bool kill, int count,
            float fraction, HashSet<int> hurtOnce, bool required)
        {
            string action = kill ? "kill" : "hurt", gate;
            for (int i = 0; i < Mathf.Max(1, count); i++)
            {
                if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, action, gate, null, true); yield break; }
                BestiaryMember member = null;
                float until = Time.realtimeSinceStartup + (required ? 8f : 0f);
                do
                {
                    List<BestiaryMember> candidates = BestiaryMembers(selector);
                    if (kill && record.Id == "BEST_AUTO_P11_THIEF_DOWN")
                        candidates.RemoveAll(x => !BestiaryHoldsStolenItem(x));
                    if (!kill && record.Id == "BEST_AUTO_P5_HEAL" && selector == "follower")
                        candidates.RemoveAll(x => x.Leader == null || !x.Leader.Alive || x.Leader.FamilyId != "jl_containment_captain"
                            || (_priorTrialResidents != null && _priorTrialResidents.Contains(x.Leader)));
                    if (hurtOnce != null && !kill) candidates.RemoveAll(x => hurtOnce.Contains(x.GetInstanceID()));
                    member = ReferenceEquals(_shownRecord, record) && _shownMember != null && candidates.Contains(_shownMember)
                        ? _shownMember : BestiaryPickTarget(candidates, selector);
                    if (!BestiaryP11SelectMimic(record, selector, candidates, ref member))
                    { AutotestFail(record, action, "tracked_mimic_lost", selector, true); yield break; }
                    if (member != null || !required || ShouldAbort()) break;
                    yield return WaitAutotestReal(0.25f);
                } while (Time.realtimeSinceStartup < until);
                if (ShouldAbort()) yield break;
                if (member == null)
                {
                    if (required) AutotestFail(record, action, "no_live_subject", selector, true);
                    yield break;
                }
                CharacterMainControl actor = member.Character;
                string family = member.FamilyId;
                int instance = actor.GetInstanceID(), memberId = member.GetInstanceID();
                bool scavenging = kill && record.Id == "BEST_AUTO_GZ_SCAVENGE";
                if (scavenging && (_shownMember == null || !_shownMember.Alive || !ReferenceEquals(member, _shownFollower)))
                { AutotestFail(record, action, "scavenger_or_bait_lost", family, true); yield break; }
                bool hitCrate = !kill && record.Id == "BEST_AUTO_P11_MIMIC_HIT";
                if (scavenging) yield return BestiaryFrameActor(record, _shownMember.Character, _shownMember.FamilyId);
                else if (hitCrate) yield return BestiaryFrameActor(record, actor, family, BestiaryMimicFrameMin + 1f, BestiaryMimicFrameMin, BestiaryMimicFrameMin + 3f);
                else yield return BestiaryFrameActor(record, actor, family);
                if (ShouldAbort() || _autotest.StepFailed) yield break;
                if (member == null || !member.Alive) { AutotestFail(record, action, "subject_lost", family, true); yield break; }
                if (hitCrate && (member.Mech == null || !member.Mech.Disguised))
                { AutotestFail(record, action, "crate_revealed_before_damage", family, true); yield break; }
                CharacterMainControl player = CharacterMainControl.Main;
                Health health = actor.Health;
                float before = health.CurrentHealth;
                if (!kill && record.Id == "BEST_AUTO_P5_HEAL" && member.Leader != null)
                {
                    _shownRecord = record;
                    _shownMember = member.Leader;
                    _shownFollower = member;
                    _healUsesBeforeInjury = member.Leader.DevMechanicUses(BestiaryMechanic.Heal);
                }
                bool worked = kill ? BestiaryKill(record, member, player) : BestiaryHurt(record, member, player, fraction);
                float after = health == null ? 0f : health.CurrentHealth;
                string metrics = string.Format(CultureInfo.InvariantCulture, "source=player,family={0},instance={1},hp={2:F1}->{3:F1}",
                    family, instance, before, after);
                AutotestLog(record.Id, action, metrics);
                if (!worked) { AutotestFail(record, action, "expected_health_change_missing", metrics, true); yield break; }
                if (!kill && record.Id == "BEST_AUTO_P5_HEAL") _injuredFollowerHp = after;
                if (hurtOnce != null && !kill) hurtOnce.Add(memberId);
                // 拟态挨这一下就现形扑人，本步接着要核它现形、再动手打倒：2026-12-02 实机挨打后 1 秒内就查无此怪（日志里没有本用例的击杀，
                // 扑到主角身边后来路不明地没了）。到本步结束临时无敌（EndBestiaryTrial 还原），kill 照常经 HurtAutotestToDeath 先放开。
                if (!kill && hurtOnce == null && record.Id.StartsWith("BEST_AUTO_P11_MIMIC_", StringComparison.Ordinal))
                    BestiaryShelterSubjects(record, family);
                record.Assertions.Add(AutotestAssertion("action:" + action, "PASS", null, metrics));
                BestiaryTestGuide guide = BestiaryTestGuide.Find(_host);
                if (guide != null) guide.ShowDamage(family, before, after);
                yield return WaitAutotestReal(1.2f);
            }
        }

        private Vector3? _scavengeBodyAt;
        private bool _scavengeIdleStaged;

        internal static void BestiaryObserveTrialCorpse(BestiaryMember victim, Vector3 at)
        {
            var runner = _instance;
            if (runner == null || runner._habitRecord == null || runner._habitRecord.Id != "BEST_AUTO_GZ_SCAVENGE"
                || !ReferenceEquals(victim, runner._shownFollower)) return;
            runner._scavengeBodyAt = at;
            runner._habitRecord.Notes.Add("scavenge_corpse=" + at + ",scavenger_m=" + (runner._shownMember == null || !runner._shownMember.Alive
                ? "lost" : Vector3.Distance(at, runner._shownMember.Character.transform.position).ToString("F2", CultureInfo.InvariantCulture)));
        }

        internal static void BestiaryStageIdleScavenger(BestiaryMember scavenger, AICharacterController ai)
        {
            var runner = _instance;
            if (runner == null || !runner._scavengeBodyAt.HasValue || runner._scavengeIdleStaged || !ReferenceEquals(scavenger, runner._shownMember)
                || !BestiaryActingInView(scavenger.Character)) return;
            string gate;
            if (!AutotestWriteAllowed(out gate)) return;
            runner._scavengeIdleStaged = true;
            runner._habitRecord.Notes.Add("scavenge_idle_setup:previous_target=" + (ai.searchedEnemy != null) + ",mode=" + scavenger.Mode);
            ai.searchedEnemy = null;
            ai.noticed = false;
        }

        internal static bool BestiaryScavengeViewReady(BestiaryMember member, Vector3 corpse)
        {
            var runner = _instance;
            if (runner == null || runner._habitRecord == null || runner._habitRecord.Id != "BEST_AUTO_GZ_SCAVENGE") return true;
            return ReferenceEquals(runner._shownMember, member) && runner._scavengeBodyAt.HasValue
                && (corpse - runner._scavengeBodyAt.Value).sqrMagnitude < 4f && BestiaryActingInView(member.Character);
        }

        internal static bool BestiaryHuntViewReady(BestiaryMember hunter, BestiaryMember prey)
        {
            var runner = _instance;
            if (runner == null || runner._habitRecord == null || runner._habitRecord.Id != "BEST_AUTO_GZ_HUNT") return true;
            return ReferenceEquals(runner._shownMember, hunter) && ReferenceEquals(runner._shownFollower, prey)
                && BestiaryActingInView(hunter.Character) && BestiaryActingInView(prey.Character);
        }

        internal static bool BestiaryActingInView(CharacterMainControl actor)
        {
            if (_instance == null || _instance._activeBestiaryStep == null || actor == null || !_instance._watchBestiaryEffects || _instance.ShouldAbort()) return false;
            Camera camera = GameCamera.Instance == null ? Camera.main : GameCamera.Instance.renderCamera;
            Vector3 viewport;
            if (camera == null) return false;
            if (BestiaryVisibleModel(camera, actor.GetComponentsInChildren<Renderer>(true), out viewport)) return true;
            // 伏击现身那一刻模型根还沉在地下（SunkModel），室内地面挡住模型中心（2026-12-02 实机仓库纸箱伏兵 23 次扑出 0 次算见）：
            // 按身体所在处判在不在画面里、有没有墙挡。
            BestiaryMember member = actor.GetComponent<BestiaryMember>();
            return member != null && !ReferenceEquals(member.SunkModel, null) && !actor.Hidden
                && BestiaryPointInView(camera, actor.transform.position + Vector3.up * BestiaryAbilityFx.BodyLift);
        }

        /// <summary>07i：轮流贴近各个家族（选择器内），主角此时不无敌，被打中的附带效果（减速等）才会真的触发。</summary>
        private bool BestiaryFightTurn(F3AutotestStepRecord record, string selector)
        {
            List<BestiaryMember> members = BestiaryMembers(selector);
            if (members.Count == 0) return false;
            var families = new List<string>();
            foreach (BestiaryMember member in members) if (!families.Contains(member.FamilyId)) families.Add(member.FamilyId);
            string family = families[_bestiaryFightTurn++ % families.Count];
            foreach (BestiaryMember member in members)
            {
                if (member.FamilyId != family) continue;
                Vector3 landed;
                string why;
                bool moved = BestiaryTeleportNear(member.Character.transform.position, 5f, out landed, out why);
                record.Notes.Add("fight=" + family + (moved ? string.Empty : "(" + why + ")"));
                return moved;
            }
            return false;
        }

        private IEnumerator BestiaryArmRecall(F3AutotestStepRecord record)
        {
            const string label = "recall_target";
            BestiaryRaid raid = BestiaryP7Raid();
            BestiaryTestGuide guide = BestiaryTestGuide.Find(_host);
            if (guide == null || raid == null) { AutotestFail(record, label, "raid_or_guide_missing", null, true); yield break; }
            float until = Time.realtimeSinceStartup + 15f, next = 0f;
            string why = null;
            while (!ShouldAbort() && ReferenceEquals(raid, BestiaryP7Raid()) && Time.realtimeSinceStartup < until)
            {
                string gate, evidence;
                if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
                if (guide.RecallTrial.TryArm(raid, out evidence))
                {
                    record.Assertions.Add(AutotestAssertion(label, "PASS", null, evidence));
                    yield break;
                }
                if (Time.realtimeSinceStartup >= next)
                {
                    why = raid.DevSpawnFamily("gz_scav_duckling", 30f);
                    next = why == null ? float.PositiveInfinity : Time.realtimeSinceStartup + 1f;
                }
                yield return null;
            }
            record.Assertions.Add(AutotestAssertion(label, "SKIP", "no_eligible_subject_before_move", why));
            _autotest.StepFailed = true;
        }

        // 核对官方血条的真实 TMP 文本、角色实例和当前语言；造型仍由截图判。
        private IEnumerator BestiaryNameplate(F3AutotestStepRecord record, string selector)
        {
            const string label = "family_nameplate";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP7Raid();
            List<BestiaryMember> members = BestiaryMembers(selector);
            if (raid == null) { AutotestFail(record, label, "raid_closed", selector, true); yield break; }
            BestiaryMember member = ReferenceEquals(_shownRecord, record) ? _shownMember : members.Count > 0 ? members[0] : null;
            if ((member == null || !member.Alive) && record.Id.StartsWith("BEST_AUTO_FAM_", StringComparison.Ordinal))
            {
                record.Notes.Add("nameplate:reacquiring_family_once=" + selector);
                if (members.Count == 0) yield return BestiarySpawn(record, selector, 6f, 1);
                if (ShouldAbort() || _autotest.StepFailed) yield break;
                yield return BestiaryShowMember(record, selector);
                if (ShouldAbort() || _autotest.StepFailed) yield break;
                member = _shownMember;
            }
            if (member == null || !member.Alive) { AutotestFail(record, label, "no_live_subject", selector, false); yield break; }
            BestiaryFamily family = null;
            foreach (BestiaryFamily candidate in raid.DevFamilies)
                if (candidate.Id == member.FamilyId) { family = candidate; break; }
            CharacterRandomPreset preset = member.Character.characterPreset;
            if (family == null || preset == null || preset.nameKey != family.NameKey || !preset.showName || !preset.showHealthBar)
            { AutotestFail(record, label, "wrong_nameplate_preset", member.FamilyId, false); yield break; }
            Health health = member.Character.Health;
            string expected = L10n.T(family.NameCN, family.NameEN);
            // 官方 HealthBar.LateUpdate 在目标被战争迷雾藏起（Health.Hidden）时当帧收回血条，名字只在 Setup 写一次。
            // 所以先把目标重新取进画面（迷雾按瞄准方向揭示），再在 1.5 秒内每 0.25 秒走一次官方请求事件、逐帧找同一实例的血条。
            yield return BestiaryFrameActor(record, member.Character, member.FamilyId);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            if (health == null || health.IsDead)
            { record.Assertions.Add(AutotestAssertion(label, "SKIP", "subject_gone", family.Id)); yield break; }
            bool matched = false;
            int bars = 0, hiddenFrames = 0, frames = 0;
            string seen = null;
            float until = Time.realtimeSinceStartup + 1.5f, nextRequest = 0f;
            while (!matched && !ShouldAbort() && health != null && !health.IsDead && Time.realtimeSinceStartup < until)
            {
                if (Time.realtimeSinceStartup >= nextRequest) { nextRequest = Time.realtimeSinceStartup + 0.25f; health.RequestHealthBar(); }
                yield return null;
                if (health == null) break;
                frames++;
                if (health.Hidden) hiddenFrames++;
                foreach (HealthBar bar in UnityEngine.Object.FindObjectsOfType<HealthBar>())
                {
                    if (bar.target != health || !bar.isActiveAndEnabled) continue;
                    bars++;
                    foreach (TMPro.TextMeshProUGUI part in bar.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
                    {
                        if (!part.isActiveAndEnabled || string.IsNullOrEmpty(part.text)) continue;
                        if (part.text == expected) { matched = true; break; }
                        if (seen == null) seen = part.text;
                    }
                    if (matched) break;
                }
            }
            if (ShouldAbort()) yield break;
            if (health == null || health.IsDead)
            { record.Assertions.Add(AutotestAssertion(label, "SKIP", "subject_gone", family.Id)); yield break; }
            if (family.Props.Count > 0 || family.Outfit.Count > 0)
            {
                int visible = BestiaryProps.DevAttached(member.Character, family);
                int official = BestiaryProps.DevOfficialUnderGear(member.Character, family);
                int slots = BestiaryProps.DevOutfitMismatches(member.Character, family);
                record.Assertions.Add(AutotestBool("family_props", BestiaryGuideJudges.PropsMatch(family.Props.Count, visible, official, slots),
                    "missing_prop_or_official_overlap", family.Id + ",declared=" + family.Props.Count + ",registered=" + visible + ",official_showing=" + official + ",wrong_slots=" + slots));
            }
            if (BestiaryAppearance.Has(family))
                record.Assertions.Add(AutotestBool("family_appearance", BestiaryAppearance.DevMatches(member.Character.characterModel, family),
                    "family_appearance_mismatch", family.Id));
            record.Assertions.Add(AutotestBool(label, matched, "family_name_not_on_official_bar",
                "family=" + family.Id + ",expected=" + expected + ",preset=" + preset.DisplayName
                + string.Format(CultureInfo.InvariantCulture, ",bar_frames={0}/{1},hidden_frames={2},other_text={3}", bars, frames, hiddenFrames, seen ?? "none")));
        }

        // 只量同一趟正常出击。以刷怪前的 P95 为基准，跨过角色实际创建的帧和随后两帧都算入峰值。
        private IEnumerator BestiarySpawnFrames(F3AutotestStepRecord record)
        {
            const string label = "spawn_frames";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP7Raid();
            if (raid == null) { AutotestFail(record, label, "raid_not_open", null, true); yield break; }
            Func<bool> active = () => ReferenceEquals(_activeBestiaryStep, record) && !ShouldAbort() && AutotestWriteAllowed(out gate);
            raid.DevHoldNatural = active;
            raid.DevResetFamilyTrial();
            yield return WaitAutotestReal(1f);
            var baseline = new List<float>(60);
            while (baseline.Count < 60 && !ShouldAbort())
            {
                yield return null;
                baseline.Add(Time.unscaledDeltaTime * 1000f);
            }
            if (ShouldAbort()) yield break;
            baseline.Sort();
            float p95 = baseline[56], peak = 0f;
            int before = raid.DevSpawnedCount;
            float began = Time.realtimeSinceStartup, nextTry = began;
            string why = null;
            bool? retained = null;
            bool relocated = false, submitted = false;
            while (active() && ReferenceEquals(raid, BestiaryP7Raid()) && Time.realtimeSinceStartup - began < 20f)
            {
                if (!submitted && Time.realtimeSinceStartup >= nextTry)
                {
                    why = raid.DevSpawnFamily("gz_scav_duckling", 30f, false, active, accepted => retained = accepted);
                    submitted = why == null;
                    if (!relocated && why == "blocked_OfficialActive") { relocated = true; BestiaryQuietRelocate(record, raid); }
                    else if (why == "player_off_navmesh") BestiarySnapToNavmesh(record);
                    nextTry = Time.realtimeSinceStartup + 1f;
                }
                yield return null;
                if (submitted) peak = Mathf.Max(peak, Time.unscaledDeltaTime * 1000f);
                if (retained.HasValue) break;
            }
            if (ShouldAbort()) yield break;
            if (!ReferenceEquals(raid, BestiaryP7Raid()) || retained != true || raid.DevSpawnedCount <= before)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", "no_spawn_sample", why ?? (retained == false ? "discarded" : "timeout")));
                yield break;
            }
            peak = Mathf.Max(peak, Time.unscaledDeltaTime * 1000f);
            for (int i = 0; i < 2; i++) { yield return null; peak = Mathf.Max(peak, Time.unscaledDeltaTime * 1000f); }
            float limit = F3AutotestJudges.BestiarySpawnFrameLimit(p95);
            string metrics = string.Format(CultureInfo.InvariantCulture, "baseline_frames=60,p95_ms={0:F2},spawn_peak_ms={1:F2},limit_ms={2:F2},spawned={3}->{4}",
                p95, peak, limit, before, raid.DevSpawnedCount);
            record.Assertions.Add(AutotestBool(label, peak <= limit, "spawn_frame_over_budget", metrics));
        }
    }
}
#endif
