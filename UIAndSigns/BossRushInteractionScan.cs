using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed partial class UIAndSignsRuntimeModule
    {
        private readonly List<InteractableBase> baseHubBoats = new List<InteractableBase>();
        private readonly List<Scene> checkedBoatScenes = new List<Scene>();

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            ForgetUnloadedBoats();
        }

        /// <summary>
        /// 在原有重试窗口内等待船点和交互组就绪，任一轮成功即停止。
        /// </summary>
        internal IEnumerator FindInteractionTargets(int scanTimes)
        {
            int count = 0;
            while (count < scanTimes)
            {
                bool injected = ScanAndInject();
                count++;

                if (injected)
                {
                    ModBehaviour.DevLog("[BossRush] 场景扫描成功，已注入 BossRush 交互点，停止扫描。");
                    yield break;
                }

                yield return owner.UIAndSignsSharedWait1s;
            }
            ModBehaviour.DevLog("[BossRush] 场景扫描结束（未找到合适的注入点）。");
        }

        internal bool IsBaseHubBoatInteractable(InteractableBase interactable)
        {
            if (interactable == null || interactable.gameObject == null)
            {
                return false;
            }

            if (interactable is BossRushInteractable)
            {
                return false;
            }

            string sceneName = string.Empty;
            try { sceneName = interactable.gameObject.scene.name; } catch { }
            if (!SceneRuntimeGate.IsBaseHubSceneName(sceneName))
            {
                return false;
            }

            string goName = interactable.gameObject.name ?? string.Empty;
            bool isMainInteract = goName == "Interact" || interactable.interactableGroup;
            bool isSubInteract = goName.Contains("_");
            if (!isMainInteract || isSubInteract)
            {
                return false;
            }

            string path = GetGameObjectPath(interactable.gameObject);
            return path.IndexOf("Boat", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal bool TryInjectBaseHubBoatInteractable(InteractableBase interactable)
        {
            if (!IsBaseHubBoatInteractable(interactable))
            {
                return false;
            }

            // 官方 Start 后缀也走这里。即使交互组还没准备好，两个入口下一次都可以再试。
            if (!baseHubBoats.Contains(interactable)) baseHubBoats.Add(interactable);
            return InjectIntoInteractableBaseGroup_UIAndSigns(interactable);
        }

        private void ForgetUnloadedBoats()
        {
            for (int i = checkedBoatScenes.Count - 1; i >= 0; i--)
                if (!checkedBoatScenes[i].IsValid() || !checkedBoatScenes[i].isLoaded)
                    checkedBoatScenes.RemoveAt(i);
            for (int i = baseHubBoats.Count - 1; i >= 0; i--)
            {
                InteractableBase boat = baseHubBoats[i];
                if (boat == null || boat.gameObject == null || !boat.gameObject.scene.isLoaded)
                    baseHubBoats.RemoveAt(i);
            }
        }

        /// <summary>
        /// BossRush 与天空岛共享 Start 登记。Mod 晚于官方 Start 加载时，按已加载的基地场景补查一次。
        /// 空结果也记住，码头子场景后来加载会带来新的 Scene，迟到的交互仍由 Start 直接登记。
        /// </summary>
        internal List<InteractableBase> GetBaseHubBoatCandidates()
        {
            ForgetUnloadedBoats();
            if (baseHubBoats.Count > 0) return baseHubBoats;

            bool needsLookup = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || checkedBoatScenes.Contains(scene) ||
                    !SceneRuntimeGate.IsBaseHubSceneName(scene.name)) continue;
                checkedBoatScenes.Add(scene);
                needsLookup = true;
            }
            if (!needsLookup) return baseHubBoats;

            foreach (InteractableBase candidate in UnityEngine.Object.FindObjectsOfType<InteractableBase>(true))
                if (IsBaseHubBoatInteractable(candidate) && candidate.gameObject.scene.isLoaded)
                    baseHubBoats.Add(candidate);
            return baseHubBoats;
        }

        private bool ScanAndInject()
        {
            try
            {
                if (!ModBehaviour.IsBaseHubSceneName(SceneManager.GetActiveScene().name)) return false;
                Vector3 targetPos = owner.UIAndSignsBaseEntryPosition;
                InteractableBase boatInteract = null;
                float boatDistSq = float.MaxValue;
                foreach (InteractableBase interact in GetBaseHubBoatCandidates())
                {
                    float distSq = (interact.transform.position - targetPos).sqrMagnitude;
                    if (distSq >= boatDistSq) continue;
                    boatDistSq = distSq;
                    boatInteract = interact;
                }
                return boatInteract != null && owner.TryInjectBaseHubBoatInteractable(boatInteract);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] 扫描出错: " + e.Message + "\n" + e.StackTrace);
                return false;
            }
        }

        /// <summary>
        /// 获取 GameObject 的完整层级路径
        /// </summary>
        internal string GetGameObjectPath(GameObject obj)
        {
            if (obj == null) return "<null>";
            string path = obj.name;
            Transform parent = obj.transform.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }
            return path;
        }

        /// <summary>
        /// 获取私有的 group 列表
        /// </summary>
        private List<InteractableBase> GetGroupList(InteractableBase target)
        {
            try
            {
                var field = BossRushEagerReflectionCache.InteractableBase_OtherInterablesInGroup;
                if (field != null)
                {
                    return field.GetValue(target) as List<InteractableBase>;
                }
            }
            catch {}
            return null;
        }

        /// <summary>
        /// 通过反射注入到 InteractableBase 的 group 列表
        /// </summary>
        internal bool InjectIntoInteractableBaseGroup(InteractableBase target)
        {
            return InjectIntoInteractableBaseGroup_UIAndSigns(target);
        }
    }
}
