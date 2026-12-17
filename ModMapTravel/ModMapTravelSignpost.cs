using System;
using BossRush.Utils;
using Duckov.MiniMaps;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>
    /// 出击图里的传送路牌：复用 Mod 已有的木路牌模型（基地里「传送路牌」用的同一件），
    /// 读条钉上记号 = 官方信标的「激活」；钉过的路牌亮起一盏暖灯、交互收起、地图标记撤掉。
    /// </summary>
    internal sealed class ModMapTravelSignpost : MonoBehaviour
    {
        private const float MarkSeconds = 2f;
        private static readonly float[] Radii = { 3f, 4.5f, 2.2f, 6f };

        private ModMapTravelRuntimeModule module;
        private ModMapTravelDestination dest;
        private ModMapTravelSignpostInteractable interactable;
        private GameObject pin;
        private Light lamp;

        /// <summary>final=false 时世界根节点还没建好就先不放（下一秒再试），也不退到出生点旁。</summary>
        internal static ModMapTravelSignpost Place(ModMapTravelRuntimeModule module, ModMapTravelDestination dest, Scene scene, Vector3 playerAt, bool final)
        {
            try
            {
                GameObject root = null;
                foreach (GameObject candidate in scene.GetRootGameObjects())
                    if (candidate.name == dest.WorldRoot) { root = candidate; break; }
                if (root == null && !final) return null;
                Vector3 at;
                float yaw;
                // 第一轮要头顶露天（俯视镜头看得见，不藏在棚子、楼板底下）；都不行再放宽。
                for (int pass = 0; pass < 2; pass++)
                {
                    bool needSky = pass == 0;
                    if (root != null)
                    {
                        foreach (string path in dest.Anchors)
                        {
                            Transform anchor = root.transform.Find(path);
                            if (anchor != null && TryFindSpot(anchor.position, playerAt, needSky, out at, out yaw))
                                return Spawn(module, dest, scene, root, at, yaw, path);
                        }
                    }
                    // 场景节点都落不下时立在出生点旁边，至少保证这一趟找得到、够得着。
                    if (final && TryFindSpot(playerAt, playerAt, needSky, out at, out yaw)) return Spawn(module, dest, scene, root, at, yaw, "PlayerSpawn");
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
        /// 高差不大、身边没墙、2.5 米内没有别的交互点；needSky 时头顶还要露天。
        /// </summary>
        internal static bool TryFindSpot(Vector3 anchor, Vector3 reachFrom, bool needSky, out Vector3 at, out float yaw)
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
                    Vector3 face = anchor - p;
                    face.y = 0f;
                    Vector3 approach = face.sqrMagnitude > 0.01f ? p + face.normalized * 1.2f : p;
                    if (!Grounded(p) || !Grounded(approach)) continue;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.7f, p + Vector3.up * 1.9f, 0.32f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (HasInteractableNear(p, interactMask)) continue;
                    if (needSky && Physics.Raycast(p + Vector3.up * 2.6f, Vector3.up, 12f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    at = p;
                    yaw = face.sqrMagnitude > 0.01f ? Quaternion.LookRotation(face).eulerAngles.y : 0f;
                    return true;
                }
            }
            at = Vector3.zero;
            yaw = 0f;
            return false;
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

        private static ModMapTravelSignpost Spawn(ModMapTravelRuntimeModule module, ModMapTravelDestination dest, Scene scene, GameObject root, Vector3 at, float yaw, string anchorName)
        {
            var go = new GameObject("BossRush_TravelSignpost_" + dest.Id);
            SceneManager.MoveGameObjectToScene(go, scene);
            if (root != null) go.transform.SetParent(root.transform, true);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject model = EntityModelFactory.CreateSignpost(at, Quaternion.Euler(0f, yaw + 90f, 0f));
            if (model != null)
            {
                model.transform.SetParent(go.transform, true);
                // 硬实物配实体：去掉刚体（不被撞歪），碰撞体保持实心挡人。
                foreach (Rigidbody body in model.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.Destroy(body);
                bool solid = false;
                foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) { c.isTrigger = false; solid = true; }
                if (!solid)
                {
                    CapsuleCollider post = go.AddComponent<CapsuleCollider>();
                    post.center = Vector3.up * 1.1f;
                    post.radius = 0.18f;
                    post.height = 2.2f;
                }
            }

            ModMapTravelSignpost sign = go.AddComponent<ModMapTravelSignpost>();
            sign.module = module;
            sign.dest = dest;

            var lampGo = new GameObject("Lamp");
            lampGo.transform.SetParent(go.transform, false);
            lampGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            sign.lamp = lampGo.AddComponent<Light>();
            sign.lamp.type = LightType.Point;
            sign.lamp.color = new Color(1f, 0.78f, 0.46f, 1f);
            sign.lamp.range = 6f;
            sign.lamp.intensity = 1.8f;
            sign.lamp.shadows = LightShadows.None;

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
        internal bool CanMark { get { return module != null && dest != null && !Unlocked && module.Writable; } }

        internal void Mark()
        {
            if (!CanMark) return;
            bool ok = module.Unlock(dest);
            if (ok)
            {
                BossRushOfficialAudio.Post("UI/destination_confirm");
                ShowMessage(ModMapTravelRuntimeModule.Text.Marked(dest));
            }
            else ShowMessage(ModMapTravelRuntimeModule.Text.MarkFailed);
            Refresh();
        }

        private void ShowMessage(string text)
        {
            if (module != null) module.Notify(text);
        }

        /// <summary>按开放状态切换：没钉的有交互、有地图标记、灯灭；钉过的灯亮、交互与标记收起（同官方信标）。</summary>
        internal void Refresh()
        {
            bool unlocked = Unlocked;
            if (lamp != null) lamp.enabled = unlocked;
            if (interactable != null) interactable.gameObject.SetActive(!unlocked);
            if (!unlocked && pin == null) pin = CreatePin();
            else if (unlocked && pin != null) { UnityEngine.Object.Destroy(pin); pin = null; }
        }

        private GameObject CreatePin()
        {
            try
            {
                string key = "BossRush_ModMapTravel_Pin_" + dest.Id;
                LocalizationHelper.InjectLocalization(key, L10n.T("传送路牌（未钉）", "Travel Signpost (unmarked)"));
                var go = new GameObject(key);
                go.transform.SetParent(transform, false);
                SimplePointOfInterest poi = go.AddComponent<SimplePointOfInterest>();
                poi.Color = new Color(1f, 0.80f, 0.48f, 1f);
                poi.ScaleFactor = 1.2f;
                poi.IsArea = false;
                poi.Setup(SkyIslandMapMarkers.ExitIcon(), key);
                return go;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ModMapTravel] 路牌地图标记创建失败：" + e.Message);
                return null;
            }
        }

        internal static float MarkTime { get { return MarkSeconds; } }
    }

    /// <summary>路牌上的交互：读条 2 秒钉上记号。</summary>
    public sealed class ModMapTravelSignpostInteractable : BossRushBuildingInteractableBase
    {
        private const string Key = "BossRush_ModMapTravel_Mark";
        private ModMapTravelSignpost sign;
        private string labelText;

        protected override string InteractNameKey { get { return Key; } }
        protected override string LogPrefix { get { return "[ModMapTravel] "; } }

        internal void Bind(ModMapTravelSignpost owner)
        {
            sign = owner;
            Relabel();
            ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", ModMapTravelSignpost.MarkTime);
            if (Mathf.Abs(InteractTime - ModMapTravelSignpost.MarkTime) > 0.01f)
                Debug.LogWarning("[ModMapTravel] 路牌读条时长没有写进官方字段（可能已改名），将变成立即完成");
        }

        private void Relabel()
        {
            string text = L10n.T("钉上传送路牌", "Mark Travel Signpost");
            if (string.Equals(text, labelText, StringComparison.Ordinal)) return;
            labelText = text;
            LocalizationHelper.InjectLocalization(Key, text);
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
