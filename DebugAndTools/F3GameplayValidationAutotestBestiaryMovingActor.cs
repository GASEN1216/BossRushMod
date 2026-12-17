#if BOSSRUSH_DEV
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        // 嵌套取景与招式共用同一份还原记录。只有实际取得保护的调用方才持有释放权。
        private Health BestiaryProtectView(Health health)
        {
            if (health == null || health.IsDead || health.Invincible || _shelteredSubjects.Contains(health)) return null;
            health.SetInvincible(true);
            _shelteredSubjects.Add(health);
            return health;
        }

        private void BestiaryReleaseView(Health health)
        {
            if (health == null || !_shelteredSubjects.Contains(health)) return;
            try
            {
                health.SetInvincible(false);
                _shelteredSubjects.Remove(health);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 取景保护将在步骤结束重试归还：" + e.Message); }
        }

        // 正交相机的各个像素有各自的射线原点。预测平移后的视野也必须用该像素的近平面射线测遮挡。
        private static bool BestiaryPointInShiftedView(Camera camera, Vector3 point, Vector3 cameraShift)
        {
            if (camera == null) return false;
            Vector3 viewport = camera.WorldToViewportPoint(point - cameraShift);
            if (!F3AutotestJudges.BestiaryInFrame(viewport.x, viewport.y, viewport.z, camera.nearClipPlane, camera.farClipPlane)) return false;
            Ray ray = camera.ViewportPointToRay(viewport);
            ray.origin += cameraShift;
            return !Physics.Raycast(ray, Vector3.Distance(ray.origin, point),
                Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask | Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask
                | Duckov.Utilities.GameplayDataSettings.Layers.halfObsticleLayer, QueryTriggerInteraction.Ignore);
        }

        private static bool BestiarySolidFloor(Vector3 at)
        {
            RaycastHit hit;
            return Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out hit, 1.5f,
                Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.8f && Mathf.Abs(hit.point.y - at.y) <= 0.45f;
        }

        // 粒子演示选玩家可走到的地面，并给拍摄区留空，防止实战弹道和拾取提示混进起峰收三帧。
        private bool BestiaryTryFxStage(F3AutotestStepRecord record, CharacterMainControl player, float ahead,
            out Vector3 forward, out Vector3 at)
        {
            forward = Vector3.forward;
            at = player.transform.position;
            Camera camera = GameCamera.Instance == null ? Camera.main : GameCamera.Instance.renderCamera;
            string gate;
            if (camera == null || !AutotestWriteAllowed(out gate)) return false;
            var occupied = new List<Vector3>();
            Vector3 nativeGround = _bestiaryRaidStart;
            float closestNative = float.MaxValue;
            foreach (CharacterMainControl actor in UnityEngine.Object.FindObjectsOfType<CharacterMainControl>())
            {
                if (actor == player || actor.Health == null || actor.Health.IsDead) continue;
                Vector3 position = actor.transform.position;
                occupied.Add(position);
                float distance = (position - _bestiaryRaidStart).sqrMagnitude;
                if (distance < closestNative && actor.GetComponent<BestiaryMember>() == null && BestiarySolidFloor(position)
                    && position.y >= Mathf.Min(0f, _bestiaryRaidStart.y) - 1.2f)
                { closestNative = distance; nativeGround = position; }
            }
            foreach (ItemStatsSystem.ItemAgent item in UnityEngine.Object.FindObjectsOfType<ItemStatsSystem.ItemAgent>())
                if (item.transform.GetComponentInParent<CharacterMainControl>() == null) occupied.Add(item.transform.position);
            Vector3 home = player.transform.position;
            Vector3 side = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            // 同一地图的入场位置由官方出生逻辑给出。当前导航位置悬空或已走到岸外时，从入场点重新找实地。
            bool orbit = record.Id == "BEST_AUTO_P5_ORBIT";
            bool isolatedFx = orbit || BestiaryNeedsSeparatedPortrait(record) || record.Id.StartsWith("BEST_AUTO_FXA_", StringComparison.Ordinal)
                || record.Id.StartsWith("BEST_AUTO_FXB1_", StringComparison.Ordinal) || record.Id.StartsWith("BEST_AUTO_FXB2_", StringComparison.Ordinal);
            var interactions = new List<Vector3>();
            if (isolatedFx)
                foreach (InteractableBase target in UnityEngine.Object.FindObjectsOfType<InteractableBase>())
                    if (target.isActiveAndEnabled && target.GetComponentInParent<CharacterMainControl>() == null)
                        interactions.Add(target.transform.position);
            bool entry = isolatedFx && BestiarySolidFloor(_bestiaryRaidStart);
            const int candidates = 97;
            int origins = closestNative < float.MaxValue && isolatedFx ? 3 : 2;
            for (int i = 0; i < candidates * origins; i++)
            {
                int offset = i % candidates;
                bool native = i >= candidates * 2;
                Vector3 origin = native ? nativeGround : (i < candidates) == entry ? _bestiaryRaidStart : home;
                Vector3 stand = origin;
                if (offset > 0)
                {
                    Vector3 raw = origin + Quaternion.Euler(0f, offset * 45f, 0f) * side * (8f + 8f * ((offset - 1) / 8));
                    if (!SpawnPositionHelper.TryResolveReachableFrom(raw, origin, 3f, 0f, out stand)) continue;
                }
                if (!BestiarySolidFloor(stand) || !BestiaryPointInShiftedView(camera, stand + Vector3.up * 0.8f, stand - home)) continue;
                if (isolatedFx)
                {
                    if (interactions.Exists(p => (stand - p).sqrMagnitude < 25f)) continue;
                    BestiaryCollectPhotoProps(record, stand);
                }
                for (int j = 0; j < 8; j++)
                {
                    Vector3 dir = Quaternion.Euler(0f, j * 45f, 0f) * side;
                    Vector3 floor;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(stand + dir * ahead, stand, 1f, 0f, out floor)
                        || Mathf.Abs(floor.y - stand.y) > 0.6f || !BestiarySolidFloor(floor)
                        || !BestiaryPointInShiftedView(camera, floor + Vector3.up * 0.25f, stand - home)
                        || (isolatedFx && !BestiaryPhotoPropsClear(camera, floor + Vector3.up * 0.25f, stand - home))) continue;
                    bool clear = true;
                    foreach (Vector3 obstacle in occupied)
                        if ((obstacle - floor).sqrMagnitude < 144f || (obstacle - stand).sqrMagnitude < 36f) { clear = false; break; }
                    if (!clear || !FieldAdventureRoute.IsWalkable(stand, floor)) continue;
                    // 绕行截图要同时看见玩家和 12–18 米外的移动角色。5 米宽的平台只够近照。
                    if (orbit && !BestiaryHasOrbitArc(camera, stand, floor, stand - home)) continue;
                    // 零号区入场有时在高出的集装箱上。可沿真实通路下到地面，岸外负高度仍不作为舞台。
                    if (isolatedFx && (stand.y < Mathf.Min(_bestiaryRaidStart.y, 0f) - 1.2f
                        || !FieldAdventureRoute.IsWalkable(native ? nativeGround : _bestiaryRaidStart, stand))) continue;
                    if ((stand - home).sqrMagnitude > 0.05f) player.SetPosition(stand);
                    player.SetAimPoint(floor);
                    if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                    forward = dir;
                    at = floor;
                    record.Notes.Add("fx_ground=" + floor + ",stand=" + stand);
                    return true;
                }
            }
            return false;
        }

        private static bool BestiaryMeshVisibleToCamera(Camera camera, Renderer renderer)
        {
            return renderer != null && renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy
                && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer) && (camera.cullingMask & (1 << renderer.gameObject.layer)) != 0
                && renderer.bounds.size.sqrMagnitude >= 0.04f;
        }

        /// <summary>取景失败时的诊断：网格渲染器总数 / 显示中 / 中心在画面安全区 / 其中被墙挡住。</summary>
        private static string BestiaryVisibilityDiag(Camera camera, Renderer[] renderers)
        {
            int total = 0, shown = 0, framed = 0, walled = 0;
            foreach (Renderer r in renderers)
            {
                if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                total++;
                if (!r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy
                    || (camera.cullingMask & (1 << r.gameObject.layer)) == 0 || r.bounds.size.sqrMagnitude < 0.04f) continue;
                shown++;
                Vector3 view = camera.WorldToViewportPoint(r.bounds.center);
                if (!F3AutotestJudges.BestiaryInFrame(view.x, view.y, view.z, camera.nearClipPlane, camera.farClipPlane)) continue;
                framed++;
                if (!BestiaryPointInView(camera, r.bounds.center)) walled++;
            }
            return total + "/" + shown + "/" + framed + "/" + walled;
        }

        internal static bool BestiaryPointInView(Camera camera, Vector3 point)
        {
            return BestiaryPointInShiftedView(camera, point, Vector3.zero);
        }

        internal static void BestiaryObserveBlink(BestiaryMember member, ParticleSystem departure)
        {
            var runner = _instance;
            if (runner == null || runner._activeBestiaryStep == null || !runner._watchBestiaryEffects || member == null || departure == null) return;
            runner.StartCoroutine(runner.BestiaryObserveBlinkParticles(member, departure, runner._activeBestiaryStep));
        }

        // 闪离后模型可能已在屏外，离场粒子仍然留在原处。核对同一次施法真实发射的世界坐标粒子。
        private IEnumerator BestiaryObserveBlinkParticles(BestiaryMember member, ParticleSystem departure, F3AutotestStepRecord step)
        {
            var particles = new ParticleSystem.Particle[8];
            var renderer = departure.GetComponent<ParticleSystemRenderer>();
            while (member != null && departure != null && renderer != null && ReferenceEquals(step, _activeBestiaryStep) && !ShouldAbort())
            {
                Camera camera = GameCamera.Instance == null ? Camera.main : GameCamera.Instance.renderCamera;
                if (camera != null && renderer.enabled && !renderer.forceRenderingOff && renderer.gameObject.activeInHierarchy
                    && (camera.cullingMask & (1 << renderer.gameObject.layer)) != 0)
                {
                    int count = departure.GetParticles(particles);
                    for (int i = 0; i < count; i++)
                        if (particles[i].remainingLifetime > 0f && BestiaryPointInView(camera, particles[i].position))
                        {
                            member.DevVisibleBlinkDepartures++;
                            yield break;
                        }
                }
                yield return null;
            }
        }

        private static bool BestiaryStagePoint(Camera camera, Vector3 stand, Vector3 cameraShift,
            CharacterMainControl actor, Renderer[] renderers, Vector3 raw, out Vector3 point, bool bodyPhoto = false)
        {
            if (!SpawnPositionHelper.TryResolveReachableFrom(raw, stand, 1.5f, 0f, out point)
                || Mathf.Abs(point.y - stand.y) > 1.5f
                || Physics.Linecast(stand + Vector3.up * 1.2f, point + Vector3.up * 0.8f,
                    Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 offset = point - actor.transform.position;
            var member = actor.GetComponent<BestiaryMember>();
            var body = member == null ? null : member.Body as BestiaryBody;
            if (body != null) offset += Vector3.up * body.DevSurfaceOffset;
            // 雾里的领队在原地可能没有可画的网格。先按角色胸口预测候选站位；
            // 传送后仍由 BestiaryFrameActorCore 要求同一实例的真实身体连续可见。
            Renderer visibleBody = BestiaryLargestVisibleMesh(camera, renderers);
            if (visibleBody == null)
            {
                Vector3 eye = point + Vector3.up * 0.8f;
                return BestiaryPointInShiftedView(camera, eye, cameraShift) && BestiaryPhotoPropsClear(camera, eye, cameraShift);
            }
            if (bodyPhoto) return BestiaryPhotoBodyVisible(camera, visibleBody, offset, cameraShift);
            foreach (Renderer r in renderers)
            {
                if (!BestiaryMeshVisibleToCamera(camera, r)) continue;
                if (BestiaryPointInShiftedView(camera, r.bounds.center + offset, cameraShift)
                    && BestiaryPhotoPropsClear(camera, r.bounds.center + offset, cameraShift)) return true;
            }
            return false;
        }

        // 先找齐能从当前位置走到、能同时入镜的站位。任何一个角色缺位都不移动，下一帧仍用原实例实测视野。
        private IEnumerator BestiaryStageView(F3AutotestStepRecord record, Camera camera, CharacterMainControl player,
            CharacterMainControl actor, Renderer[] renderers, CharacterMainControl companion, Renderer[] pair,
            bool bodyPhoto, float stand, float minimum, float maximum, Action staged)
        {
            Vector3 home = player.transform.position;
            Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            int probes = 0;
            // 仓库连片屋顶可能盖住附近全部站位。也从同趟可达的入场点寻找露天地面。
            const int positions = 41;
            bool useEntry = (home - _bestiaryRaidStart).sqrMagnitude > 256f
                && BestiarySolidFloor(_bestiaryRaidStart) && FieldAdventureRoute.IsWalkable(home, _bestiaryRaidStart);
            for (int candidate = 0; candidate < positions * (useEntry ? 2 : 1); candidate++)
            {
                if (candidate != 0 && candidate % 8 == 0) yield return null;
                if (ShouldAbort() || player == null || camera == null) yield break;
                int i = candidate % positions;
                Vector3 origin = candidate < positions ? home : _bestiaryRaidStart;
                Vector3 eyeAt = origin;
                if (i > 0)
                {
                    float radius = i <= 16 ? (i <= 8 ? 4f : 8f) : 8f * ((i - 1) / 8);
                    Vector3 raw = origin + Quaternion.AngleAxis((i - 1) * 45f, Vector3.up) * right * radius;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(raw, origin, 1.5f, 0f, out eyeAt)
                        || Mathf.Abs(eyeAt.y - origin.y) > 1.5f || !FieldAdventureRoute.IsWalkable(origin, eyeAt)) continue;
                }
                if (!BestiaryPointInShiftedView(camera, eyeAt + Vector3.up * 0.8f, eyeAt - player.transform.position)) continue;
                for (int j = 0; j < 16; j++)
                {
                    if (++probes % 8 == 0) yield return null;
                    string gate;
                    if (ShouldAbort() || !ReferenceEquals(record, _activeBestiaryStep) || !AutotestWriteAllowed(out gate)
                        || player == null || camera == null || actor == null || actor.Health == null || actor.Health.IsDead
                        || (pair != null && (companion == null || companion.Health == null || companion.Health.IsDead))) yield break;
                    Vector3 shift = eyeAt - player.transform.position;
                    if (!BestiaryPointInShiftedView(camera, eyeAt + Vector3.up * 0.8f, shift)) continue;
                    float radius = Mathf.Clamp(j < 8 ? stand : 3f, minimum, maximum);
                    Vector3 side = Quaternion.AngleAxis(j * 45f, Vector3.up) * right;
                    Vector3 spot;
                    if (!BestiaryStagePoint(camera, eyeAt, shift, actor, renderers, eyeAt + side * radius, out spot, bodyPhoto)) continue;
                    if (record.Id == "BEST_AUTO_P5_ORBIT" && bodyPhoto && minimum >= 12f)
                    {
                        // 同一只绕行者还在移动。两侧各留一段真实可走、主体无遮挡的弧，避免刚走半秒就进树冠。
                        Vector3 radial = spot - eyeAt, left, rightArc;
                        if (!BestiaryStagePoint(camera, eyeAt, shift, actor, renderers, eyeAt + Quaternion.AngleAxis(-15f, Vector3.up) * radial, out left, true)
                            || !BestiaryStagePoint(camera, eyeAt, shift, actor, renderers, eyeAt + Quaternion.AngleAxis(15f, Vector3.up) * radial, out rightArc, true)
                            || !FieldAdventureRoute.IsWalkable(left, spot) || !FieldAdventureRoute.IsWalkable(spot, rightArc)) continue;
                    }
                    float distance = Vector3.Distance(eyeAt, spot);
                    if (distance < minimum || distance > maximum) continue;
                    Vector3 partner = Vector3.zero;
                    if (pair != null)
                    {
                        bool fits = false;
                        for (int k = 0; k < 4 && !fits; k++)
                        {
                            Vector3 raw = spot + Quaternion.AngleAxis(k * 90f, Vector3.up) * right * 2f;
                            fits = BestiaryStagePoint(camera, eyeAt, shift, companion, pair, raw, out partner)
                                && BestiaryP7Horizontal(spot, partner) >= 1f;
                        }
                        if (!fits) continue;
                    }
                    if (!FieldAdventureRoute.IsWalkable(eyeAt, spot)
                        || (pair != null && !FieldAdventureRoute.IsWalkable(spot, partner))) continue;
                    if ((eyeAt - player.transform.position).sqrMagnitude > 0.01f) player.SetPosition(eyeAt);
                    actor.SetPosition(spot);
                    if (pair != null) companion.SetPosition(partner);
                    player.SetAimPoint(spot + Vector3.up * BestiaryAbilityFx.BodyLift);
                    if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                    staged();
                    yield break;
                }
            }
        }

        // 闻声调查和拾尸都让小鸭离开原地。在交火的出击里先选安静的可达地面观察拾尸，两个生产机制照常运行。
        private IEnumerator BestiarySeekQuietStand(CharacterMainControl player, F3AutotestStepRecord record)
        {
            Vector3 origin = player.transform.position;
            var nearbyCombat = new List<Vector3>();
            foreach (var ai in UnityEngine.Object.FindObjectsOfType<AICharacterController>())
                if (ai != null && ai.searchedEnemy != null) nearbyCombat.Add(ai.transform.position);
            float quietRadius = BestiaryMechanicJudge.HeedRadius + 12f;
            if (!nearbyCombat.Exists(at => (at - origin).sqrMagnitude < quietRadius * quietRadius)) yield break;
            for (int i = 0; i < 24; i++)
            {
                if (i % 4 == 0) yield return null;
                string gate;
                if (ShouldAbort() || player == null || !AutotestWriteAllowed(out gate)) yield break;
                Vector3 raw = origin + Quaternion.AngleAxis(i * 45f, Vector3.up) * Vector3.forward * (40f + 40f * (i / 8)), stand;
                if (!SpawnPositionHelper.TryResolveReachableFrom(raw, origin, 3f, 0f, out stand) || !BestiarySolidFloor(stand)
                    || nearbyCombat.Exists(at => (at - stand).sqrMagnitude < quietRadius * quietRadius)) continue;
                player.SetPosition(stand);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                record.Notes.Add("scavenge_quiet_stand=" + stand + ",active_fights=" + nearbyCombat.Count);
                yield break;
            }
        }

        // 按招式和当下手持武器确定观察者站位。近战命中必须进真武器的射程。
        private static bool BestiaryCastDistances(BestiaryMember m, BestiaryAbility a, out float stand, out float minimum, out float maximum)
        {
            float range = a.Range > 0f ? a.Range : 4f;
            stand = a.Kind == BestiaryAbilityKind.Ambush ? Mathf.Max(1.5f, range * 0.5f)
                : Mathf.Clamp(range * 0.6f, BestiaryAbilityRules.MinCastRange + 1.5f, Mathf.Max(BestiaryAbilityRules.MinCastRange + 1.5f, range - 1f));
            minimum = BestiaryAbilityRules.NeedsGap(a) ? BestiaryAbilityRules.MinCastRange : 0f;
            maximum = a.Range > minimum ? Mathf.Min(stand + 2f, a.Range) : stand + 2f;
            maximum = Mathf.Max(minimum, Mathf.Min(maximum, BestiaryAbilityFrameMax));
            stand = Mathf.Clamp(stand, minimum, maximum);
            var melee = a.Kind == BestiaryAbilityKind.OnHit ? m.Character.GetMeleeWeapon() : null;
            if (melee != null && melee.AttackRange > 0f)
            {
                minimum = 0f;
                maximum = Mathf.Max(0.3f, melee.AttackRange * 0.9f);
                stand = maximum * 0.8f;
            }
            return melee != null;
        }

        private static bool BestiaryWithinGelCastRange(BestiaryMember member, BestiaryAbility ability)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || member.Character == null) return false;
            Vector3 at = member.Character.transform.position;
            float distance = BestiaryP7Horizontal(player.transform.position, at);
            if (distance >= 1f && distance <= ability.Range) return true;
            Vector3 landed;
            string why;
            if (!BestiaryTeleportNear(at, ability.Range * 0.7f, out landed, out why)) return false;
            distance = BestiaryP7Horizontal(landed, at);
            return distance >= 1f && distance <= ability.Range;
        }

        private static bool BestiaryNeedsMechanicPhoto(F3AutotestStepRecord record)
        {
            switch (record.Id)
            {
                case "BEST_AUTO_PC2_SI_SPARROWS":
                case "BEST_AUTO_PC2_SI_STARDUST":
                case "BEST_AUTO_P5_ORBIT":
                case "BEST_AUTO_P5_BLIND_HEARING":
                case "BEST_AUTO_P5_CASTER_BLINK":
                case "BEST_AUTO_P5_LATCH":
                case "BEST_AUTO_P5_ARMOR_GNAW":
                case "BEST_AUTO_P5_EGG": return true;
                default: return false;
            }
        }

        private bool _huntIdleStaged;

        // 07g 的前提是空闲猎手。在真实生态 Tick 到来前，官方 AI 可能已锁定被保护的猎物。
        // 仅为本轮入镜的指定两只准备一次空闲状态，捕猎半径、阵营、冷却、索敌和计数仍走生产判据。
        internal static void BestiaryStageIdleHunter(BestiaryMember hunter, AICharacterController ai)
        {
            var runner = _instance;
            if (runner == null || runner._huntIdleStaged || runner._habitRecord == null || runner._habitRecord.Id != "BEST_AUTO_GZ_HUNT"
                || !ReferenceEquals(runner._shownRecord, runner._habitRecord) || !ReferenceEquals(runner._shownMember, hunter)) return;
            var prey = runner._shownFollower;
            if (prey == null || !prey.Alive || hunter.Character.Team == prey.Character.Team
                || !BestiaryEcologyRules.InHuntRange((hunter.Character.transform.position - prey.Character.transform.position).sqrMagnitude)
                || !BestiaryHuntViewReady(hunter, prey)) return;
            string gate;
            if (!AutotestWriteAllowed(out gate)) return;
            runner._huntIdleStaged = true;
            runner._habitRecord.Notes.Add("hunt_idle_setup:previous_target=" + (ai.searchedEnemy != null));
            ai.searchedEnemy = null;
            ai.noticed = false;
        }

        private bool BestiaryPhotoSubjectVisible(F3AutotestStepRecord record)
        {
            var subject = _shownMember;
            if (!ReferenceEquals(_shownRecord, record) || subject == null || !subject.Alive || subject.Character.Hidden) return false;
            Camera camera = GameCamera.Instance == null ? Camera.main : GameCamera.Instance.renderCamera;
            if (camera == null) return false;
            if (BestiaryNeedsSeparatedPortrait(record) && !BestiaryPortraitDetailsVisible(camera, subject)) return false;
            var box = subject.Mech != null && subject.Mech.Disguised ? subject.Mech.Box : null;
            var renderers = box == null ? subject.Character.GetComponentsInChildren<Renderer>(true) : box.GetComponentsInChildren<Renderer>(true);
            return BestiaryPhotoBodyVisible(camera, renderers);
        }

        private static bool BestiaryNeedsSeparatedPortrait(F3AutotestStepRecord record)
        {
            return record.Id == "BEST_AUTO_PC2_SI_SPARROWS" || record.Id == "BEST_AUTO_PC2_SI_STARDUST"
                || record.Id == "BEST_AUTO_FAM_LS_ESCORT_RUNNER" || record.Id == "BEST_AUTO_FAM_LS_REDMOON_COALSLURRY"
                || record.Id == "BEST_AUTO_FAM_SI_REDMOON_CLOUDFLUFF";
        }

        private static bool BestiaryPortraitDetailsVisible(Camera camera, BestiaryMember subject)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || subject == null || !subject.Alive) return false;
            Vector3 center = subject.Character.transform.position + Vector3.up * 0.8f;
            Vector2 delta = camera.WorldToScreenPoint(center) - camera.WorldToScreenPoint(player.transform.position + Vector3.up * 0.8f);
            if (delta.magnitude < camera.pixelHeight * 0.075f) return false;
            var body = subject.Body as BestiaryBody;
            if (body == null || body.Kind != BestiaryBodyKind.Swarm) return true;
            Transform root = subject.Character.transform.Find("BossRush_BestiaryBody");
            if (root == null || root.childCount != BestiaryFxSwarm.Clumps) return false;
            foreach (Transform part in root)
            {
                var r = part.GetComponent<MeshRenderer>();
                if (!BestiaryMeshVisibleToCamera(camera, r) || !BestiaryPointInView(camera, r.bounds.center)
                    || !BestiaryPhotoPropsClear(camera, r.bounds.center, Vector3.zero)) return false;
            }
            return true;
        }

        private IEnumerator BestiaryFrameSeparatedPortrait(F3AutotestStepRecord record, BestiaryMember subject)
        {
            var player = CharacterMainControl.Main;
            var actor = subject.Character;
            Vector3 direction, at;
            if (player != null && _priorTrialResidents != null && !_priorTrialResidents.Contains(subject)
                && BestiaryTryFxStage(record, player, 7f, out direction, out at)) actor.SetPosition(at);
            using (new BestiaryStationarySubject(actor))
            {
                BestiaryCollectPhotoProps(record, actor.transform.position);
                yield return BestiaryFrameActor(record, actor, subject.FamilyId, 7f, 3f, 11f);
            }
        }

        private sealed class BestiaryStationarySubject : IDisposable
        {
            private readonly AICharacterController ai;
            private readonly AI_PathControl path;

            internal BestiaryStationarySubject(CharacterMainControl actor)
            {
                var controller = actor.GetComponentInChildren<AICharacterController>(true);
                var movement = actor.GetComponentInChildren<AI_PathControl>(true);
                ai = controller != null && controller.enabled ? controller : null;
                path = movement != null && movement.enabled ? movement : null;
                try
                {
                    // StopMove 之后仍可能收到旧寻路回调；只暂停原本开启的组件，保留角色与生态 Tick。
                    if (ai != null) { ai.StopMove(); ai.enabled = false; }
                    if (path != null) { path.enabled = false; actor.SetMoveInput(Vector3.zero); }
                }
                catch { Dispose(); throw; }
            }

            public void Dispose()
            {
                if (path != null) path.enabled = true;
                if (ai != null) ai.enabled = true;
            }
        }

        private static bool BestiaryVisibleModel(Camera camera, Renderer[] renderers, out Vector3 viewport)
        {
            viewport = Vector3.zero;
            foreach (Renderer r in renderers)
            {
                if (!BestiaryMeshVisibleToCamera(camera, r)) continue;
                Vector3 center = r.bounds.center;
                if (!BestiaryPointInView(camera, center)) continue;
                viewport = camera.WorldToViewportPoint(center);
                return true;
            }
            return false;
        }

        private static bool BestiaryPhotoBodyVisible(Camera camera, Renderer[] renderers)
        {
            return BestiaryPhotoBodyVisible(camera, BestiaryLargestVisibleMesh(camera, renderers), Vector3.zero, Vector3.zero);
        }

        // 绕背演练要给目标身后留出真实落脚点；站位合适时不动，施法判定仍由生态 Tick 自己完成。
        private static void BestiaryLeaveBlinkLanding(F3AutotestStepRecord record, CharacterMainControl player,
            CharacterMainControl caster, BestiaryAbility ability)
        {
            Vector3 from = player.transform.position, at = caster.transform.position;
            Vector3 facing = player.CurrentAimDirection;
            for (int i = 0; i <= 8; i++)
            {
                Vector3 stand = from;
                if (i != 0)
                {
                    Vector3 raw = at + Quaternion.Euler(0f, (i - 1) * 45f, 0f) * Vector3.forward * Mathf.Min(5f, ability.Range * 0.6f);
                    if (!SpawnPositionHelper.TryResolveReachableFrom(raw, from, 1.5f, 0f, out stand)
                        || !FieldAdventureRoute.IsWalkable(from, stand)) continue;
                    facing = at - stand;
                }
                float x, z;
                BestiaryAbilityRules.BehindPoint(stand.x, stand.z, facing.x, facing.z, at.x, at.z, ability.Radius, out x, out z);
                Vector3 behind;
                if (!SpawnPositionHelper.TryResolveReachableFrom(new Vector3(x, stand.y, z), stand, BestiaryAbilityRules.BlinkSnap, 0f, out behind)) continue;
                if (i == 0) return;
                player.SetPosition(stand);
                player.SetAimPoint(at + Vector3.up * BestiaryAbilityFx.BodyLift);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                record.Notes.Add("blink_landing:stand=" + stand + ",behind=" + behind);
                return;
            }
        }

        private static Renderer BestiaryLargestVisibleMesh(Camera camera, Renderer[] renderers)
        {
            Renderer body = null;
            foreach (Renderer r in renderers)
                if (BestiaryMeshVisibleToCamera(camera, r) && (body == null || r.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude)) body = r;
            return body;
        }

        // 摆位用预测坐标，落地与保存帧用实际坐标，两者检查同一块主体网格与三个取样点。
        private static bool BestiaryPhotoBodyVisible(Camera camera, Renderer body, Vector3 bodyShift, Vector3 cameraShift)
        {
            if (body == null) return false;
            var bounds = body.bounds;
            Vector3 center = bounds.center + bodyShift;
            Vector3 side = camera.transform.right * (Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.4f);
            return BestiaryPhotoPropsClear(camera, center, cameraShift)
                && BestiaryPointInShiftedView(camera, center, cameraShift) && BestiaryPointInShiftedView(camera, center - side, cameraShift)
                && BestiaryPointInShiftedView(camera, center + side, cameraShift);
        }

        private List<Bounds> _photoProps;
        private F3AutotestStepRecord _photoPropsStep;
        private Vector3 _photoPropsCenter;

        // 树冠往往只有树干有碰撞体，官方透墙轮廓也会透过树冠。拍绕圈时把周围的立体布景列入取景。
        private void BestiaryCollectPhotoProps(F3AutotestStepRecord record, Vector3 center)
        {
            if (ReferenceEquals(_photoPropsStep, record) && (center - _photoPropsCenter).sqrMagnitude < 900f) return;
            _photoPropsStep = record;
            _photoPropsCenter = center;
            _photoProps = new List<Bounds>();
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
            {
                Bounds b = r.bounds;
                if (!r.enabled || r.forceRenderingOff || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    || b.size.y < 0.12f || b.size.x < 0.7f || b.size.z < 0.7f || b.size.sqrMagnitude > 2500f
                    || b.SqrDistance(center) > 3600f || r.GetComponentInParent<CharacterMainControl>() != null
                    || r.sharedMaterial == null || r.sharedMaterial.renderQueue > 2500) continue;
                _photoProps.Add(b);
            }
            // 合批树冠可能覆盖一整片林地。地面树干仍各有实体，用其包围盒给树冠留出侧向空间。
            foreach (Collider trunk in Physics.OverlapSphere(center, 60f, ~0, QueryTriggerInteraction.Ignore))
            {
                for (Transform t = trunk.transform; t != null; t = t.parent)
                {
                    string name = t.name;
                    if (name.IndexOf("tree", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("pine", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    Bounds canopy = trunk.bounds;
                    if (canopy.size.sqrMagnitude > 256f) break;
                    canopy.Expand(new Vector3(2.5f, 3f, 2.5f));
                    canopy.center += Vector3.up;
                    _photoProps.Add(canopy);
                    break;
                }
            }
        }

        private static bool BestiaryHasOrbitArc(Camera camera, Vector3 stand, Vector3 center, Vector3 cameraShift)
        {
            Vector3 radial = center - stand;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 edge;
                if (!SpawnPositionHelper.TryResolveReachableFrom(stand + Quaternion.AngleAxis(side * 15f, Vector3.up) * radial, stand, 1f, 0f, out edge)
                    || Mathf.Abs(edge.y - center.y) > 0.6f || !BestiarySolidFloor(edge) || !FieldAdventureRoute.IsWalkable(center, edge)
                    || !BestiaryPointInShiftedView(camera, edge + Vector3.up * 0.8f, cameraShift)
                    || !BestiaryPhotoPropsClear(camera, edge + Vector3.up * 0.8f, cameraShift)) return false;
            }
            return true;
        }

        private static bool BestiaryPhotoPropsClear(Camera camera, Vector3 point, Vector3 shift)
        {
            var runner = _instance;
            if (runner == null || runner._photoProps == null || !ReferenceEquals(runner._activeBestiaryStep, runner._photoPropsStep)) return true;
            Ray ray = camera.ViewportPointToRay(camera.WorldToViewportPoint(point - shift));
            ray.origin += shift;
            float depth = Vector3.Distance(ray.origin, point);
            foreach (Bounds prop in runner._photoProps)
            {
                float entry;
                if (prop.IntersectRay(ray, out entry) && entry >= 0f && entry < depth - 0.15f) return false;
            }
            return true;
        }

        private IEnumerator BestiaryFrameMechanicPhoto(F3AutotestStepRecord record)
        {
            var subject = _shownMember;
            if (!ReferenceEquals(_shownRecord, record) || subject == null || !subject.Alive)
            { AutotestFail(record, "shot", "mechanic_subject_missing", record.Id, true); yield break; }
            if (BestiaryNeedsSeparatedPortrait(record))
            {
                yield return BestiaryFrameSeparatedPortrait(record, subject);
                yield break;
            }
            bool orbit = record.Id == "BEST_AUTO_P5_ORBIT";
            if (orbit || record.Id.StartsWith("BEST_AUTO_PC2_SI_", StringComparison.Ordinal))
                BestiaryCollectPhotoProps(record, subject.Character.transform.position);
            bool hearing = record.Id == "BEST_AUTO_P5_BLIND_HEARING";
            yield return BestiaryFrameActor(record, subject.Character, subject.FamilyId, orbit ? 15f : hearing ? 10f : 4f,
                orbit ? 12f : hearing ? 8f : 0f, orbit ? 18f : hearing ? 12f : 7f);
        }

        private int BestiaryVisibleBeeClumps(Camera camera)
        {
            var m = _shownMember;
            if (m == null || !m.Alive || camera == null || m.Aura == null || !m.Aura.Live || m.Aura.Fx == null) return 0;
            var swarm = m.Aura.Fx.GetComponentInChildren<BestiaryFxSwarm>();
            if (swarm == null || !swarm.isActiveAndEnabled) return 0;
            int visible = 0;
            foreach (Transform clump in swarm.transform)
            {
                foreach (MeshRenderer mesh in clump.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!BestiaryMeshVisibleToCamera(camera, mesh)) continue;
                    var b = mesh.bounds;
                    float height = (camera.WorldToScreenPoint(b.center + camera.transform.up * b.extents.magnitude)
                        - camera.WorldToScreenPoint(b.center)).magnitude;
                    if (height < 5f || !BestiaryPointInView(camera, b.center)) continue;
                    visible++;
                    break;
                }
            }
            return visible;
        }

        private IEnumerator BestiaryFrameSwarmPhoto(F3AutotestStepRecord record)
        {
            var m = _shownMember;
            if (!ReferenceEquals(_shownRecord, record) || m == null || !m.Alive)
            { AutotestFail(record, "shot", "swarm_owner_missing", null, true); yield break; }
            yield return BestiaryFrameMovingActor(record, m.Character, m.FamilyId, 4f,
                camera => BestiaryVisibleBeeClumps(camera) == BestiaryFxSwarm.Clumps);
        }

        private IEnumerator BestiaryFrameAuroraShot(F3AutotestStepRecord record, string action)
        {
            BestiaryMember subject = _shownMember;
            if (!ReferenceEquals(_shownRecord, record) || subject == null || !subject.Alive || subject.FamilyId != "ta_aurora_duck")
            { AutotestFail(record, "shot", "capture_subject_missing", action, true); yield break; }
            yield return BestiaryFrameMovingActor(record, subject.Character, subject.FamilyId, 5f, requirePhotoBody: true);
        }

        // 快速移动的角色需要逐帧采样。找站位可以重试，连续取景期间始终锁定原角色。
        private IEnumerator BestiaryFrameMovingActor(F3AutotestStepRecord record, CharacterMainControl actor, string selector,
            float stand, Func<Camera, bool> customVisual = null, bool requirePhotoBody = false)
        {
            const string label = "show_member";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            Camera camera = GameCamera.Instance == null ? Camera.main : GameCamera.Instance.renderCamera;
            if (player == null || camera == null) { AutotestFail(record, label, "no_game_camera_or_player", selector, true); yield break; }
            if (actor == null || actor.Health == null || actor.Health.IsDead)
            { AutotestFail(record, label, "no_live_subject", selector, true); yield break; }

            Renderer[] renderers = customVisual == null ? actor.GetComponentsInChildren<Renderer>(true) : null;
            Health shield = BestiaryProtectView(actor.Health);
            var tried = new List<Vector3>();
            Vector3 followed = actor.transform.position;
            float until = Time.realtimeSinceStartup + 12f, nextMove = 0f, visibleSince = -1f, longest = 0f;
            int instance = actor.GetInstanceID(), moves = 0;
            BestiaryHoldFramingInput();
            try
            {
                while (!ShouldAbort() && actor != null && actor.Health != null && !actor.Health.IsDead && Time.realtimeSinceStartup < until)
                {
                    if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
                    if (player == null || camera == null) break;
                    if (_autotest.PlayerExposed) BestiaryKeepPlayerAlive();
                    float now = Time.realtimeSinceStartup;
                    Vector3 at = actor.transform.position, viewport;
                    player.SetAimPoint(at + Vector3.up * BestiaryAbilityFx.BodyLift);
                    float distance = Vector3.Distance(at, player.transform.position);
                    bool visible = (visibleSince >= 0f || distance <= 9f) && (customVisual != null ? customVisual(camera)
                        : !actor.Hidden && BestiaryVisibleModel(camera, renderers, out viewport)
                            && (!requirePhotoBody || BestiaryPhotoBodyVisible(camera, renderers)));
                    float seconds;
                    if (F3AutotestJudges.BestiaryContinuousView(visible, now, ref visibleSince, out seconds))
                    {
                        string metrics = string.Format(CultureInfo.InvariantCulture, "family={0},instance={1},distance_m={2:F1},continuous_s={3:F2},moves={4}",
                            selector, instance, distance, seconds, moves);
                        record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
                        AutotestLog(record.Id, "subject", metrics);
                        yield break;
                    }
                    longest = Mathf.Max(longest, seconds);
                    if (!visible && now >= nextMove)
                    {
                        nextMove = now + 0.35f;
                        if (actor.Hidden && customVisual == null) actor.Show();
                        if ((at - followed).sqrMagnitude > 4f) { tried.Clear(); followed = at; }
                        Vector3 landed;
                        string why;
                        if (BestiaryFindViewpoint(camera, player, at, stand, 0f, 9f, tried, out landed))
                        {
                            tried.Add(landed);
                            player.SetPosition(landed);
                            if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                            moves++;
                        }
                        else if (BestiaryTeleportNear(at, stand, out landed, out why)) moves++;
                    }
                    yield return null;
                }
            }
            finally
            {
                BestiaryFreeFramingInput(false);
                BestiaryReleaseView(shield);
            }
            if (!ShouldAbort()) AutotestFail(record, label, actor == null || actor.Health == null || actor.Health.IsDead ? "subject_lost" : "moving_subject_not_visible",
                string.Format(CultureInfo.InvariantCulture, "selector={0},instance={1},moves={2},continuous_s={3:F2}", selector, instance, moves, longest), true);
        }
    }
}
#endif
