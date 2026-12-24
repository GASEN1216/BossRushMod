// ============================================================================
// DeagleSpinAccessory.cs - 转枪换弹的表现 owner：只在「手里这把沙漠之鹰装着模组」时存在
// ============================================================================
// 官方 ItemSetting_Accessory 在手持代理建好时把它克隆到枪上，拔下模组、收枪、死亡、切图时随枪一起销毁，
// 所以不用另外订阅手持事件，也没有常驻轮询（根 AGENTS.md §4.12）；没在换弹时每帧只读一次状态就返回。
// 转的是枪代理根节点下面的子节点，不动根节点：根节点的位置由官方后坐力每帧写（ItemAgent_Gun.UpdateVisualRecoil）。
// 本组件自己的挂点也是根节点的子节点，跳过不转，弧光按它的坐标系画。
// 顺带两件和手感有关的事，都只在手持期间生效、离手还原：
//   打完一发自动换弹（官方 autoReload 开关）；装上模组时弹匣里多出来的弹退回背包（官方 TakeOutAllBullets）。
// ============================================================================

using System.Collections.Generic;
using Duckov;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed class DeagleSpinAccessory : AccessoryBase
    {
        internal const string SocketName = "BossRush_DeagleSpinSocket";

        /// <summary>转轴：扳机护圈的位置（枪代理坐标系，米），按官方沙漠之鹰模型量的。</summary>
        internal static readonly Vector3 Pivot = new Vector3(0f, 0.05f, 0.085f);

        private struct Part
        {
            internal Transform Node;
            internal Vector3 Position;
            internal Quaternion Rotation;
        }

        private readonly List<Part> parts = new List<Part>(8);
        private ItemAgent_Gun gun;
        private ItemSetting_Gun setting;
        private DeagleSpinFx fx;
        private bool autoReloadBefore, autoReloadTaken;
        private bool surplusChecked;
        private bool spinning;
        private int turn;
        private bool caught;

        protected override void OnInit()
        {
            gun = parentAgent as ItemAgent_Gun;
            if (gun == null) return;
            setting = gun.GunItemSetting;
            if (setting == null) return;
            autoReloadBefore = setting.autoReload;
            setting.autoReload = true;
            autoReloadTaken = true;
        }

        private void LateUpdate()
        {
            if (gun == null || setting == null) return;
            if (!surplusChecked)
            {
                // 建代理的回调里动背包不稳妥，挪到第一帧末尾
                surplusChecked = true;
                ReturnSurplusBullets();
            }
            if (!gun.IsReloading())
            {
                if (spinning) EndSpin();
                return;
            }
            Progress progress = gun.GetReloadProgress();
            float u = progress.total > 0.0001f ? Mathf.Clamp01(progress.current / progress.total) : 1f;
            if (!spinning) BeginSpin(progress.total);
            Pose(u);
        }

        private void OnDisable()
        {
            if (spinning) EndSpin();
        }

        private void OnDestroy()
        {
            if (spinning) EndSpin();
            if (fx != null) fx.Release();
            fx = null;
            if (autoReloadTaken && setting != null) setting.autoReload = autoReloadBefore;
            autoReloadTaken = false;
        }

        private void ReturnSurplusBullets()
        {
            if (gun.Holder == null || !gun.Holder.IsMainCharacter) return;
            if (setting.LoadingBullets || setting.BulletCount <= DeagleSpinConfig.FixedCapacity) return;
            setting.TakeOutAllBullets();
            gun.CharacterReload();
        }

        private void BeginSpin(float reloadSeconds)
        {
            spinning = true;
            turn = 0;
            caught = false;
            parts.Clear();
            Transform root = gun.transform;
            Transform own = transform.parent;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (child == own) continue;
                parts.Add(new Part { Node = child, Position = child.localPosition, Rotation = child.localRotation });
            }
            if (fx == null) fx = DeagleSpinFx.Create(transform, Pivot);
            // 枪口取官方挂点的真实位置：它比转轴高，按「正前方」算弧光就会偏在枪口下面
            if (fx != null) fx.Begin(root.InverseTransformPoint(gun.muzzle.position) - Pivot, reloadSeconds);
        }

        private void Pose(float u)
        {
            // 只绕左右轴转：竖直面里翻，不往两边歪
            Quaternion turned = Quaternion.Euler(DeagleSpinMotion.Angle(u), 0f, 0f);
            Vector3 shift = DeagleSpinMotion.Reach(u) + Vector3.down * DeagleSpinMotion.Sink(u);
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.Node == null) continue;
                part.Node.localRotation = turned * part.Rotation;
                part.Node.localPosition = Pivot + turned * (part.Position - Pivot) + shift;
            }
            if (fx == null) return;
            fx.Pose(u, shift);
            int now = DeagleSpinMotion.TurnIndex(u);
            if (now > turn)
            {
                turn = now;
                fx.PlayTurn(turn);
            }
            if (!caught && u >= DeagleSpinMotion.CatchAt)
            {
                caught = true;
                fx.PlayCatch(gun.muzzle);
            }
        }

        /// <summary>换完、被打断、换枪都走这里：枪立刻回到握持姿势，弧光自己淡掉。</summary>
        private void EndSpin()
        {
            spinning = false;
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.Node == null) continue;
                part.Node.localPosition = part.Position;
                part.Node.localRotation = part.Rotation;
            }
            parts.Clear();
            if (fx != null) fx.End();
        }
    }
}
