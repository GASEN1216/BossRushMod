using System;
using System.Collections.Generic;
using BossRush.Utils;
using Duckov.MiniMaps;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>
    /// 出击图复用基地木路牌并放大到 1.6 倍。万间在檐门使用本图无字的穿门箭。
    /// 读条钉上记号 = 官方信标的「激活」。owner 2026-12-18：「开启的信标你要设置的足够大足够醒目，并且在地图里标注出来」——
    /// 没钉的路牌立一道冲天的金色光柱、脚下一圈慢慢呼吸的光环和一盏大暖灯，M 图上用专属路牌图标标出；
    /// 钉过的光柱和光环收起，只留一盏小灯，地图标记换成淡色「已钉」。
    /// </summary>
    internal sealed class ModMapTravelSignpost : MonoBehaviour
    {
        private const float MarkSeconds = 2f;
        private const float ModelScale = 1.6f;
        private const float BeamHeight = 18f;
        private const float BeamWidth = 0.9f;
        private const float RingRadius = 2.4f;
        private const float RingWidth = 0.32f;
        private const int IconSize = 64;
        private static readonly Color BeaconColor = new Color(1f, 0.80f, 0.40f, 0.6f);
        private static readonly Color LockedPinColor = new Color(1f, 0.84f, 0.36f, 1f);
        private static readonly Color MarkedPinColor = new Color(0.86f, 0.80f, 0.66f, 1f);
        private static Texture2D iconTexture;
        private static Sprite iconSprite;
        private static readonly float[] Radii = { 3f, 4.5f, 2.2f, 6f, 8f };
        private const float SightDistance = 25f;
        private const float BuildingGap = 3f;
        /// <summary>路牌光圈（2.4 m）不碰撤离圈（1.65 m），再留 2 m 走动：锚在大巴、摆渡这类撤离点旁时也不压在撤离圈上。</summary>
        private const float ExitGap = 6.5f;

        private ModMapTravelRuntimeModule module;
        private int slotRevision;
        private ModMapTravelDestination dest;
        private ModMapTravelSignpostInteractable interactable;
        private GameObject pin;
        private bool pinMarked;
        private Light lamp;
        private GameObject beacon;
        // 檐门天花很低，只有一盏近地暖灯和两点星光。其余出击图仍用原有露天信标。
        private SpriteRenderer upper, lower;

        /// <summary>final=false 时世界根节点还没建好就先不放（下一秒再试），也不退到出生点旁。</summary>
        internal static ModMapTravelSignpost Place(ModMapTravelRuntimeModule module, ModMapTravelDestination dest, Scene scene, Vector3 playerAt, bool final)
        {
            try
            {
                GameObject root = null;
                foreach (GameObject candidate in scene.GetRootGameObjects())
                    if (candidate.name == dest.WorldRoot) { root = candidate; break; }
                if (root == null && !final) return null;
                if (dest.Id == MyriadRaidScene.SceneId)
                    return PlaceAtEaves(module, dest, scene, root, final);
                Vector3 at;
                float yaw;
                List<Bounds> fades = CollectFadeBounds(scene);
                List<Vector3> exits = CollectExits(root);
                Func<Vector3, bool> blocked = p => (dest.Forbidden != null && dest.Forbidden(p)) || NearExit(p, exits);
                // 第一轮要头顶露天（俯视镜头看得见，不藏在棚子、楼板底下）；都不行再放宽。
                for (int pass = 0; pass < 2; pass++)
                {
                    bool needSky = pass == 0;
                    if (root != null)
                    {
                        foreach (string path in dest.Anchors)
                        {
                            Transform anchor = root.transform.Find(path);
                            if (anchor != null && TryFindSpot(anchor.position, playerAt, needSky, fades, blocked, out at, out yaw))
                                return Spawn(module, dest, scene, root, at, yaw, path);
                        }
                    }
                    // 场景节点都落不下时立在出生点旁边，至少保证这一趟找得到、够得着。
                    if (final && TryFindSpot(playerAt, playerAt, needSky, fades, blocked, out at, out yaw)) return Spawn(module, dest, scene, root, at, yaw, "PlayerSpawn");
                }
                if (final) Debug.LogWarning("[ModMapTravel] " + dest.Id + " 找不到能立路牌的地方");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ModMapTravel] 路牌放置失败 " + (dest != null ? dest.Id : "?") + "：" + e);
            }
            return null;
        }

        /// <summary>
        /// 锚点四周按半径一圈圈找：吸到导航面、从玩家出生处走得到、脚下和朝锚点那一侧都踩得到实地（导航面可能铺在河床、水面上）、
        /// 高差不大、身边没墙、2.5 米内没有别的交互点；needSky 时头顶还要露天、俯视镜头看得到、光圈不压房子和大件摆设。
        /// </summary>
        internal static bool TryFindSpot(Vector3 anchor, Vector3 reachFrom, bool needSky, List<Bounds> fades, Func<Vector3, bool> forbidden, out Vector3 at, out float yaw)
        {
            int interactMask = LayerMask.GetMask("Interactable");
            for (int r = 0; r < Radii.Length; r++)
            {
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * 45f + r * 22.5f;
                    Vector3 candidate = anchor + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * Radii[r];
                    Vector3 p;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(candidate, reachFrom, 2f, 0f, out p)) continue;
                    if (Mathf.Abs(p.y - anchor.y) > 2.5f) continue;
                    if (forbidden != null && forbidden(p)) continue;
                    Vector3 face = anchor - p;
                    face.y = 0f;
                    Vector3 approach = face.sqrMagnitude > 0.01f ? p + face.normalized * 1.2f : p;
                    if (!Grounded(p) || !Grounded(approach)) continue;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.7f, p + Vector3.up * 1.9f, 0.32f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (HasInteractableNear(p, interactMask)) continue;
                    if (needSky && Physics.Raycast(p + Vector3.up * 2.6f, Vector3.up, 12f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (needSky && !CameraSees(p, fades)) continue;
                    if (needSky && !ClearOfBuildings(p, fades)) continue;
                    at = p;
                    yaw = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face).eulerAngles.y : 0f;
                    return true;
                }
            }
            at = Vector3.zero;
            yaw = 0f;
            return false;
        }

        /// <summary>
        /// 俯视镜头朝路牌看过来的那条视线上不能有棚顶、楼、车厢：头顶露天还不够，镜头是斜着看的。
        /// 2026-12-18 末班编组站实测路牌立在货棚檐下，棚顶只有画面没有碰撞体，射线查不到，主角走到棚外就看不见路牌和光柱。
        /// 所以除了碰撞体，还对官方 OcclusionFadeObject（棚顶、屋顶、会淡出的墙）的画面范围做同一条视线检查。
        /// 镜头方向取 Camera.main，没有就按 CameraArm 的全局俯仰 / 偏航。
        /// </summary>
        private static bool CameraSees(Vector3 p, List<Bounds> fades)
        {
            Camera cam = Camera.main;
            Vector3 toCamera = (cam != null ? -cam.transform.forward : Quaternion.Euler(CameraArm.globalPitch, CameraArm.globalYaw, 0f) * Vector3.back).normalized;
            Ray sight = new Ray(p + Vector3.up * 1.6f, toCamera);
            RaycastHit[] hits = Physics.RaycastAll(sight, SightDistance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
                if (hits[i].collider != null && hits[i].collider.GetComponentInParent<CharacterMainControl>() == null) return false;
            for (int i = 0; fades != null && i < fades.Count; i++)
            {
                float distance;
                if (fades[i].IntersectRay(sight, out distance) && distance <= SightDistance) return false;
            }
            return true;
        }

        /// <summary>
        /// 路牌连同地上光圈不压房子、棚子、车厢和大件摆设（owner 2026-12-18：「信标的位置不要遮挡其他建筑物」）：
        /// 光圈范围内离地 0.5–3 米没有实体碰撞体；离会淡出的屋顶、墙的画面至少 <see cref="BuildingGap"/> 米。
        /// </summary>
        private static bool ClearOfBuildings(Vector3 p, List<Bounds> fades)
        {
            Collider[] near = Physics.OverlapBox(p + Vector3.up * 1.75f, new Vector3(RingRadius, 1.25f, RingRadius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < near.Length; i++)
                if (near[i] != null && near[i].GetComponentInParent<CharacterMainControl>() == null) return false;
            for (int i = 0; fades != null && i < fades.Count; i++)
            {
                Bounds b = fades[i];
                if (b.max.y < p.y + 1f) continue;
                if (p.x > b.min.x - BuildingGap && p.x < b.max.x + BuildingGap && p.z > b.min.z - BuildingGap && p.z < b.max.z + BuildingGap) return false;
            }
            return true;
        }

        /// <summary>本图会被官方淡出的物件（棚顶、屋顶、遮挡墙）的画面范围；放路牌时只取一次。</summary>
        /// <summary>本图的撤离点（世界根节点下 Markers/Exits 的子节点）；天空岛等没有这一组的图返回空表。</summary>
        private static List<Vector3> CollectExits(GameObject root)
        {
            var exits = new List<Vector3>();
            Transform group = root != null ? root.transform.Find("Markers/Exits") : null;
            if (group != null)
                foreach (Transform exit in group) exits.Add(exit.position);
            return exits;
        }

        private static bool NearExit(Vector3 p, List<Vector3> exits)
        {
            for (int i = 0; i < exits.Count; i++)
            {
                float dx = exits[i].x - p.x, dz = exits[i].z - p.z;
                if (dx * dx + dz * dz < ExitGap * ExitGap) return true;
            }
            return false;
        }

        private static List<Bounds> CollectFadeBounds(Scene scene)
        {
            var result = new List<Bounds>();
            if (!scene.IsValid() || !scene.isLoaded) return result;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (OcclusionFadeObject fade in root.GetComponentsInChildren<OcclusionFadeObject>(true))
                {
                    Renderer[] renderers = fade.renderers;
                    if (renderers == null || renderers.Length == 0) renderers = fade.GetComponentsInChildren<Renderer>(true);
                    foreach (Renderer r in renderers)
                        if (r != null) result.Add(r.bounds);
                }
            }
            return result;
        }

        private static bool Grounded(Vector3 p)
        {
            RaycastHit hit;
            return Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out hit, 2f, ~0, QueryTriggerInteraction.Ignore)
                && Mathf.Abs(hit.point.y - p.y) < 0.45f;
        }

        private static bool HasInteractableNear(Vector3 p, int mask)
        {
            if (mask == 0) return false;
            Collider[] near = Physics.OverlapSphere(p + Vector3.up * 0.8f, 2.5f, mask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < near.Length; i++)
                if (near[i] != null && near[i].GetComponentInParent<InteractableBase>() != null) return true;
            return false;
        }

        private static ModMapTravelSignpost PlaceAtEaves(ModMapTravelRuntimeModule module,
            ModMapTravelDestination dest, Scene scene, GameObject world, bool final)
        {
            // 三层的图互不相连。验证从本间屋的中心能走到牌子前，不把玩家所在的另一层当成不可达。
            var anchor = MyriadRuntimeModule.SignpostAnchor;
            if (!world || MyriadWorld.Visit == null || !anchor || !anchor.parent || anchor.gameObject.scene != scene ||
                anchor.name != dest.Anchors[0] || !anchor.IsChildOf(world.transform)) return null;
            Vector3 at = anchor.position;
            Vector3 front = at + anchor.forward * 1.2f;
            Vector3 walk;
            var exits = CollectExits(world);
            exits.RemoveAll(exit => Mathf.Abs(exit.y - at.y) > 2.5f);
            if (!Grounded(at) || !Grounded(front) || NearExit(at, exits) ||
                !SpawnPositionHelper.TryResolveReachableFrom(front, anchor.parent.position, 10.5f, 0f, out walk) ||
                !ClearApproach(walk, front) || HasInteractableNear(at, LayerMask.GetMask("Interactable")) ||
                Physics.CheckCapsule(at + Vector3.up * .7f, at + Vector3.up * 1.9f, .32f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (final) Debug.LogWarning("[ModMapTravel] 檐门路牌无法落地或接近 " + at);
                return null;
            }
            return Spawn(module, dest, scene, anchor.gameObject, at, anchor.eulerAngles.y, anchor.name);
        }

        // 点图只含屋心和门，屋角离最近节点会超过 2 米。最后一程逐段验地面，扫玩家大小的胶囊，不能穿墙。
        private static bool ClearApproach(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (Mathf.Abs(delta.y) > .45f || distance > 10.5f) return false;
            if (distance < .01f) return Grounded(to);
            int count = Mathf.CeilToInt(distance / .5f);
            for (int i = 0; i < count; ++i)
                if (!Grounded(from + delta * ((float)i / count))) return false;
            return !Physics.CapsuleCast(from + Vector3.up * .48f, from + Vector3.up * 1.44f,
                .35f, delta / distance, distance, Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask,
                QueryTriggerInteraction.Ignore);
        }

        private static ModMapTravelSignpost Spawn(ModMapTravelRuntimeModule module, ModMapTravelDestination dest, Scene scene, GameObject root, Vector3 at, float yaw, string anchorName)
        {
            var go = new GameObject("BossRush_TravelSignpost_" + dest.Id);
            SceneManager.MoveGameObjectToScene(go, scene);
            if (root != null) go.transform.SetParent(root.transform, true);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            bool eaves = dest.Id == MyriadRaidScene.SceneId;
            GameObject model = eaves ? MyriadWorld.Visit.Library.EavesMarker(go.transform)
                : EntityModelFactory.CreateSignpost(at, Quaternion.Euler(0f, yaw + 90f, 0f));
            if (model != null && !eaves)
            {
                model.transform.SetParent(go.transform, true);
                model.transform.localScale *= ModelScale;
                // 硬实物配实体：去掉刚体（不被撞歪），碰撞体保持实心挡人。
                foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.Destroy(body);
                bool solid = false;
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) { c.isTrigger = false; solid = true; }
                if (!solid)
                {
                    CapsuleCollider post = go.AddComponent<CapsuleCollider>();
                    post.center = Vector3.up * 1.1f * ModelScale;
                    post.radius = 0.18f * ModelScale;
                    post.height = 2.2f * ModelScale;
                }
            }

            ModMapTravelSignpost sign = go.AddComponent<ModMapTravelSignpost>();
            sign.module = module;
            sign.slotRevision = module.SlotRevision;
            sign.dest = dest;

            var lampGo = new GameObject("Lamp");
            lampGo.transform.SetParent(go.transform, false);
            lampGo.transform.localPosition = new Vector3(0f, 2.2f * ModelScale, 0f);
            sign.lamp = lampGo.AddComponent<Light>();
            sign.lamp.type = LightType.Point;
            sign.lamp.color = new Color(1f, 0.78f, 0.46f, 1f);
            sign.lamp.range = 6f;
            sign.lamp.intensity = 1.8f;
            sign.lamp.shadows = LightShadows.None;

            if (dest.Id == MyriadRaidScene.SceneId) sign.HangEavesLamp(model);
            else sign.beacon = BuildBeacon(go.transform);

            sign.interactable = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<ModMapTravelSignpostInteractable>(
                go.transform, "Mark", Vector3.up * 0.9f, c => c.Bind(sign));
            if (sign.interactable != null)
            {
                SphereCollider reach = sign.interactable.GetComponent<SphereCollider>();
                if (reach != null) { reach.center = Vector3.down * 0.35f; reach.radius = 0.9f; }
            }
            sign.Refresh();
            Debug.Log("[ModMapTravel] SIGNPOST " + dest.Id + " at=" + at + " anchor=" + anchorName + " unlocked=" + sign.Unlocked);
            return sign;
        }

        internal ModMapTravelDestination Destination { get { return dest; } }
        internal bool Unlocked { get { return module != null && dest != null && module.IsUnlocked(dest.Id); } }
        internal bool CanMark { get { return module != null && module.CanMark(dest) && slotRevision == module.SlotRevision; } }

        internal void Mark()
        {
            if (!CanMark) return;
            bool ok = module.Unlock(dest);
            if (ok)
            {
                BossRushOfficialAudio.Post("UI/destination_confirm");
                ShowMessage(ModMapTravelRuntimeModule.Text.Marked(dest, module.MarkSavePending));
            }
            else ShowMessage(ModMapTravelRuntimeModule.Text.MarkFailed);
            Refresh();
        }

        private void ShowMessage(string text)
        {
            if (module != null) module.Notify(text);
        }

        /// <summary>钉过的路牌亮灯、收起信标，地图标记换成淡色「已钉」，保留重钉交互。</summary>
        internal void Refresh()
        {
            bool unlocked = Unlocked;
            if (lamp != null)
            {
                bool eaves = dest.Id == MyriadRaidScene.SceneId;
                lamp.enabled = eaves || unlocked;
                if (eaves) lamp.intensity = unlocked ? 1.2f : .92f;
            }
            if (beacon != null) beacon.SetActive(!unlocked);
            if (interactable != null) interactable.SetMarked(unlocked);
            if (pin != null && pinMarked != unlocked) { UnityEngine.Object.Destroy(pin); pin = null; }
            if (pin == null) { pin = CreatePin(unlocked); pinMarked = unlocked; }
        }

        private void HangEavesLamp(GameObject model)
        {
            lamp.transform.localPosition = new Vector3(0, 1.12f, .38f);
            lamp.color = new Color(1f, .63f, .29f);
            lamp.range = 3.2f;
            var anchor = new Vector3(.12f, 2.1f, .1f);
            if (model)
            {
                var face = model.GetComponentInChildren<MeshRenderer>();
                if (face) anchor.y = Mathf.Clamp(face.bounds.max.y - transform.position.y, 1.2f, 3.4f);
            }
            beacon = new GameObject("EavesLight");
            beacon.transform.SetParent(transform, false);
            beacon.transform.localPosition = anchor;
            try
            {
                var sprite = BossRushFxKit.GetShapeSprite(BossRushParticleShape.Star);
                if (!sprite) return;
                var mat = BossRushFxKit.GetSpriteMaterial(sprite, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
                if (!mat) return;
                upper = Star(sprite, mat, new Vector3(.04f, .15f, .1f));
                lower = Star(sprite, mat, new Vector3(-.27f, -.05f, .17f));
            }
            catch (Exception e) { Debug.LogWarning("[ModMapTravel] 檐门星光 " + e.Message); }
        }

        private SpriteRenderer Star(Sprite sprite, Material material, Vector3 at)
        {
            var point = new GameObject("Amber");
            point.transform.SetParent(beacon.transform, false);
            point.transform.localPosition = at;
            var star = point.AddComponent<SpriteRenderer>();
            star.sprite = sprite;
            star.sharedMaterial = material;
            star.color = new Color(1, .73f, .3f);
            return star;
        }

        private void LateUpdate()
        {
            if (!upper || !lower || !beacon.activeInHierarchy || !lamp) return;
            var game = GameCamera.Instance;
            if (!game || !game.renderCamera) return;
            var facing = game.renderCamera.transform.rotation;
            float pulse = .5f + .5f * Mathf.Sin(2.2f * Time.time);
            upper.transform.rotation = lower.transform.rotation = facing;
            upper.transform.localScale = Vector3.one * (.31f + .23f * pulse);
            lower.transform.localScale = Vector3.one * (.25f - .13f * pulse);
            lamp.intensity = .8f + .3f * pulse;
        }

        /// <summary>
        /// 没钉时的信标表现，全部复用天空岛现成的表现件、不新增着色器：
        /// 头目桩的光柱（<see cref="SkyIslandBossForge.ColumnLine"/>，底宽上收、顶端淡出）、
        /// 撤离环同款的贴地呼吸光环（<see cref="SkyIslandGroundRingPulse"/>），外加一盏大暖灯。
        /// 某一件画不出来只告警、路牌照常可用。
        /// </summary>
        private static GameObject BuildBeacon(Transform parent)
        {
            var root = new GameObject("Beacon");
            root.transform.SetParent(parent, false);
            try
            {
                LineRenderer beam = SkyIslandBossForge.ColumnLine(root.transform, "Beam", BeamWidth, BeaconColor);
                // 檐门会跟着屋子搬，光柱与地面光环一样用父物件的局部坐标。
                beam.useWorldSpace = false;
                beam.SetPosition(0, Vector3.up * 0.2f);
                beam.SetPosition(1, Vector3.up * BeamHeight);
            }
            catch (Exception e) { Debug.LogWarning("[ModMapTravel] 路牌光柱画不出来：" + e.Message); }
            try
            {
                LineRenderer ring = SkyIslandGroundRing.Create(root.transform, Vector3.up * SkyIslandGroundRing.GroundLift);
                if (ring.enabled)
                {
                    SkyIslandGroundRing.SetShape(ring, RingRadius, RingWidth, BeaconColor);
                    SpriteRenderer fill = SkyIslandGroundRing.AddFill(ring, RingRadius, new Color(BeaconColor.r, BeaconColor.g, BeaconColor.b, 0f));
                    SkyIslandGroundRingPulse.Attach(ring, RingWidth, BeaconColor, fill, 0.16f);
                }
                else UnityEngine.Object.Destroy(ring.gameObject);
            }
            catch (Exception e) { Debug.LogWarning("[ModMapTravel] 路牌光环画不出来：" + e.Message); }
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(root.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 3f, 0f);
            Light glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.80f, 0.45f, 1f);
            glow.range = 12f;
            glow.intensity = 3f;
            glow.shadows = LightShadows.None;
            return root;
        }

        private static string PinKey(string id, bool marked) { return "BossRush_ModMapTravel_Pin_" + id + (marked ? "_Marked" : "_Unmarked"); }

        /// <summary>M 图上的路牌名，五张图、钉没钉各一个。官方地图按键取字，所以挂在本地化总入口：切语言时那里会整份重写。</summary>
        internal static void InjectPinNames()
        {
            foreach (ModMapTravelDestination d in ModMapTravelCatalog.All)
            {
                string eaves = d.Id == MyriadRaidScene.SceneId ? L10n.T("檐门路牌", "Eaves Gate Sign") : null;
                LocalizationHelper.InjectLocalization(PinKey(d.Id, true), eaves ?? L10n.T("传送路牌（已钉）", "Travel Signpost (marked)"));
                LocalizationHelper.InjectLocalization(PinKey(d.Id, false), eaves ?? L10n.T("传送路牌（未钉）", "Travel Signpost (unmarked)"));
            }
        }

        /// <summary>M 图标记：没钉的亮金色、放大；钉过的换淡色「已钉」，以后来这张图还认得路牌在哪。</summary>
        private GameObject CreatePin(bool marked)
        {
            try
            {
                string key = PinKey(dest.Id, marked);
                var go = new GameObject(key);
                go.transform.SetParent(transform, false);
                SimplePointOfInterest poi = go.AddComponent<SimplePointOfInterest>();
                poi.Color = marked ? MarkedPinColor : LockedPinColor;
                // 末班东台靠近押运门，放大整枚路牌会让英文标签碰到出口名。
                poi.ScaleFactor = marked ? 1f : dest.Id == LastShiftRaidScene.SceneId ? 1.25f : 1.6f;
                poi.IsArea = false;
                poi.Setup(PinIcon(), key);
                return go;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ModMapTravel] 路牌地图标记创建失败：" + e.Message);
                return null;
            }
        }

        internal static float MarkTime { get { return MarkSeconds; } }

        /// <summary>
        /// 路牌专属的地图图标（不借官方出口图标，免得和撤离点混）：一道墨笔圈，圈里一块菱形信标立在短杆上。
        /// 64×64 白色形状贴图（形状只在 alpha 里），官方地图按 POI 的 Color 染色；建不出来时返回 null，官方退回默认图标。
        /// </summary>
        internal static Sprite PinIcon()
        {
            if (iconSprite != null) return iconSprite;
            try
            {
                iconTexture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, true);
                iconTexture.name = "BossRush_TravelSignpostIcon";
                iconTexture.hideFlags = HideFlags.HideAndDontSave;
                iconTexture.wrapMode = TextureWrapMode.Clamp;
                iconTexture.filterMode = FilterMode.Bilinear;
                var pixels = new Color32[IconSize * IconSize];
                for (int y = 0; y < IconSize; y++)
                    for (int x = 0; x < IconSize; x++)
                    {
                        float u = (x + 0.5f) / IconSize * 2f - 1f;
                        float v = (y + 0.5f) / IconSize * 2f - 1f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.09f);
                        float diamond = Mathf.Clamp01((0.36f - (Mathf.Abs(u) + Mathf.Abs(v - 0.16f))) / 0.05f);
                        float post = Mathf.Abs(u) < 0.07f && v > -0.6f && v < -0.1f ? 1f : 0f;
                        float alpha = Mathf.Max(ring, Mathf.Max(diamond, post));
                        pixels[y * IconSize + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                    }
                iconTexture.SetPixels32(pixels);
                iconTexture.Apply(true, false);
                iconSprite = Sprite.Create(iconTexture, new Rect(0f, 0f, IconSize, IconSize), new Vector2(0.5f, 0.5f), 100f);
                iconSprite.name = "BossRush_TravelSignpostIcon";
                iconSprite.hideFlags = HideFlags.HideAndDontSave;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ModMapTravel] 路牌图标生成失败，用官方默认图标：" + e.Message);
                ResetStaticCaches();
            }
            return iconSprite;
        }

        internal static void ResetStaticCaches()
        {
            if (iconSprite != null) UnityEngine.Object.Destroy(iconSprite);
            if (iconTexture != null) UnityEngine.Object.Destroy(iconTexture);
            iconSprite = null;
            iconTexture = null;
        }
    }

    /// <summary>路牌上的交互：读条 2 秒钉上记号。</summary>
    public sealed class ModMapTravelSignpostInteractable : BossRushBuildingInteractableBase
    {
        private const string Key = "BossRush_ModMapTravel_Mark";
        private ModMapTravelSignpost sign;
        private string labelText;
        private bool marked;

        private bool Eaves { get { return sign != null && sign.Destination.Id == MyriadRaidScene.SceneId; } }
        protected override string InteractNameKey { get { return marked ? "BossRush_ModMapTravel_Remark" : Eaves ? "BossRush_Myriad_Mark" : Key; } }
        protected override string LogPrefix { get { return "[ModMapTravel] "; } }

        internal void Bind(ModMapTravelSignpost owner)
        {
            sign = owner;
            Relabel();
            ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", ModMapTravelSignpost.MarkTime);
            if (Mathf.Abs(InteractTime - ModMapTravelSignpost.MarkTime) > 0.01f)
                Debug.LogWarning("[ModMapTravel] 路牌读条时长没有写进官方字段（可能已改名），将变成立即完成");
        }

        internal void SetMarked(bool value)
        {
            marked = value;
            Relabel();
        }

        private void Relabel()
        {
            string text = marked ? L10n.T("重新钉上路牌", "Re-mark Travel Signpost")
                : Eaves ? L10n.T("钉上路牌", "Nail up the sign") : L10n.T("钉上传送路牌", "Mark Travel Signpost");
            if (string.Equals(text, labelText, StringComparison.Ordinal)) return;
            labelText = text;
            LocalizationHelper.InjectLocalization(InteractNameKey, text);
            ApplyInteractName("bind");
        }

        protected override bool IsBuildingInteractable()
        {
            if (sign == null || !sign.CanMark) return false;
            Relabel();
            return true;
        }

        protected override void OnInteractCompleted()
        {
            if (sign != null) sign.Mark();
        }
    }
}
