// ============================================================================
// PetNestInteractable.cs - 遗种巢建筑交互点（实施计划 步骤 9）
// ============================================================================
// 全案只加**一个**建筑、一项交互：走近按一下，打开伙伴面板；孵化与图鉴是面板里的页签。
// （2026-12-03 去掉「孵化」「远征」两个子选项，owner：「不想交互按键这么多」。）
// ============================================================================

using System;
using BossRush.Utils;
using UnityEngine;

namespace BossRush
{
    /// <summary>遗种巢建筑的交互点。</summary>
    public class PetNestInteractable : InteractableBase
    {
        /// <summary>交互名的本地化 key。</summary>
        internal const string HostInteractKey = "BossRush_PetNest_Interact";

        protected override void Awake()
        {
            try
            {
                this.interactMarkerOffset = new Vector3(0f, 1.5f, 0f);
            }
            catch (Exception)
            {
                // 标记偏移失败不影响交互本身
            }

            try
            {
                this.overrideInteractName = true;
                this._overrideInteractNameKey = HostInteractKey;
                this.InteractName = HostInteractKey;
            }
            catch (Exception)
            {
                // 名字覆盖失败时官方会显示默认名
            }

            try
            {
                // 只为把自己的分组列表初始化成空表，避免基类解引用 null
                NPCInteractionGroupHelper.GetOrCreateGroupList(this, "[PetNest]");
            }
            catch (Exception)
            {
                // 分组列表初始化失败不致命
            }

            try
            {
                if (this.interactCollider == null)
                {
                    this.interactCollider = GetComponent<Collider>();
                }
                int layer = LayerMask.NameToLayer("Interactable");
                if (layer != -1) gameObject.layer = layer;
            }
            catch (Exception)
            {
                // 碰撞体/层设置失败由官方 InteractableBase.Awake 兜底
            }

            try
            {
                base.Awake();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 交互点 Awake 失败: " + e.Message);
            }

            try
            {
                if (this.interactCollider != null) this.interactCollider.enabled = true;
            }
            catch (Exception)
            {
                // 同上
            }
        }

        protected override void Start()
        {
            try
            {
                base.Start();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 交互点 Start 失败: " + e.Message);
            }

            try
            {
                this.overrideInteractName = true;
                this._overrideInteractNameKey = HostInteractKey;
                this.InteractName = HostInteractKey;
            }
            catch (Exception)
            {
                // 名字被官方覆盖时不致命
            }

            PetNestDen.Attach(gameObject);
        }

        protected override bool IsInteractable()
        {
            return PetNestUIBridge.IsPetNestUsable();
        }

        protected override void OnTimeOut()
        {
            try
            {
                base.OnTimeOut();
            }
            catch (Exception)
            {
                // 基类超时处理失败不阻断打开面板
            }
            PetNestUIBridge.OpenPage(PetNestUIPage.Nest);
        }
    }
}
