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
            CharacterMainControl actor, Renderer[] renderers, Vector3 raw, out Vector3 point)
        {
            if (!SpawnPositionHelper.TryResolveReachableFrom(raw, stand, 1.5f, 0f, out point)
                || Mathf.Abs(point.y - stand.y) > 1.5f
                || Physics.Linecast(stand + Vector3.up * 1.2f, point + Vector3.up * 0.8f,
                    Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 offset = point - actor.transform.position;
            var member = actor.GetComponent<BestiaryMember>();
            var body = member == null ? null : member.Body as BestiaryBody;
            if (body != null) offset += Vector3.up * body.DevSurfaceOffset;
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
            float stand, float minimum, float maximum, Action staged)
        {
            Vector3 home = player.transform.position;
            Vector3 right = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            int probes = 0;
            int positions = companion == null ? 16 : 40;
            for (int i = 0; i <= positions; i++)
            {
                Vector3 eyeAt = home;
                if (i > 0)
                {
                    float radius = i <= 16 ? (i <= 8 ? 4f : 8f) : 8f * ((i - 1) / 8);
                    Vector3 raw = home + Quaternion.AngleAxis((i - 1) * 45f, Vector3.up) * right * radius;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(raw, home, 1.5f, 0f, out eyeAt)
                        || Mathf.Abs(eyeAt.y - home.y) > 1.5f || !FieldAdventureRoute.IsWalkable(home, eyeAt)) continue;
                }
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
                    if (!BestiaryStagePoint(camera, eyeAt, shift, actor, renderers, eyeAt + side * radius, out spot)) continue;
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
                    if (i != 0) player.SetPosition(eyeAt);
                    actor.SetPosition(spot);
                    if (pair != null) companion.SetPosition(partner);
                    player.SetAimPoint(spot + Vector3.up * BestiaryAbilityFx.BodyLift);
                    if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                    staged();
                    yield break;
                }
            }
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
                || record.Id == "BEST_AUTO_FAM_LS_REDMOON_COALSLURRY" || record.Id == "BEST_AUTO_FAM_SI_REDMOON_CLOUDFLUFF";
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
            var ai = actor.GetComponentInChildren<AICharacterController>();
            bool wasEnabled = ai != null && ai.enabled;
            try
            {
                if (wasEnabled) { ai.StopMove(); ai.enabled = false; }
                BestiaryCollectPhotoProps(record, actor.transform.position);
                yield return BestiaryFrameActor(record, actor, subject.FamilyId, 7f, 3f, 11f);
            }
            finally { if (wasEnabled && ai != null) ai.enabled = true; }
        }

        private static bool BestiaryPhotoBodyVisible(Camera camera, Renderer[] renderers)
        {
            Renderer body = null;
            foreach (Renderer r in renderers)
                if (BestiaryMeshVisibleToCamera(camera, r) && (body == null || r.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude)) body = r;
            if (body == null) return false;
            var bounds = body.bounds;
            Vector3 side = camera.transform.right * (Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.4f);
            return BestiaryPhotoPropsClear(camera, bounds.center, Vector3.zero)
                && BestiaryPointInView(camera, bounds.center) && BestiaryPointInView(camera, bounds.center - side)
                && BestiaryPointInView(camera, bounds.center + side);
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
            yield return BestiaryFrameMovingActor(record, subject.Character, subject.FamilyId, 5f);
        }

        // 快速移动的角色需要逐帧采样。找站位可以重试，连续取景期间始终锁定原角色。
        private IEnumerator BestiaryFrameMovingActor(F3AutotestStepRecord record, CharacterMainControl actor, string selector,
            float stand, Func<Camera, bool> customVisual = null)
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
                        : !actor.Hidden && BestiaryVisibleModel(camera, renderers, out viewport));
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
