// ============================================================================
// BestiaryRedMoonDoors.cs - 赤月夜的破门（P8）：丧尸类家族追人时，开路上 2 m 内的普通门
// ============================================================================
// 条件与官方 DoorTrigger.OnTriggerEnter 一模一样（鸭科夫源码/TeamSoda.Duckov.Core/DoorTrigger.cs，2026-12-01 离线核）：
//   门关着、不要钥匙（Door.NoRequireItem）、交互体要么没有要么启用着（任务门的交互体没启用）才开；判据在 BestiaryEventRules.ClassifyDoor。
//   官方 Door.Open() 不看钥匙也不看任务、直接写进这一趟的关卡数据（MultiSceneCore.inLevelData），所以只许对 Normal 调。
// 找门：在丧尸身边 DoorReach 内按物理查询取官方 DoorTrigger（门自己的触发体），经它公开的 parent 拿到 Door；不扫场景。
// 复核：碰到过的门（钥匙门、任务门、普通门）记下键与事件开始时关卡数据里的值（定长 MaxDoorRecords 条，不扩容），
//   收场时再读一次：钥匙门、任务门的值必须没变（BestiaryEventRules.DoorStateChanged）；变了记一条严重日志。
// ============================================================================

using System;
using Duckov.Scenes;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryRedMoonDoors
    {
        private const int HitBuffer = 64;

        private readonly Collider[] hits = new Collider[HitBuffer];
        private readonly Door[] doors = new Door[BestiaryEventRules.MaxDoorRecords];
        private readonly BestiaryDoorKind[] kinds = new BestiaryDoorKind[BestiaryEventRules.MaxDoorRecords];
        private readonly int[] keys = new int[BestiaryEventRules.MaxDoorRecords];
        private readonly int[] before = new int[BestiaryEventRules.MaxDoorRecords];
        private readonly int[] after = new int[BestiaryEventRules.MaxDoorRecords];

        /// <summary>读数：记下了几扇门、开了几次普通门、碰到几次钥匙门 / 任务门没开。</summary>
        internal int Count, Opened, Refused;

        internal void Begin()
        {
            for (int i = 0; i < Count; i++) doors[i] = null;
            Count = Opened = Refused = 0;
        }

        /// <summary>丧尸 at 处身边 DoorReach 内的门：普通门打开，其余只记下不碰。</summary>
        internal void Sweep(Vector3 at)
        {
            int n = Physics.OverlapSphereNonAlloc(at, BestiaryEventRules.DoorReach, hits, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                Collider c = hits[i];
                hits[i] = null;
                if (c == null || !c.isTrigger) continue;
                DoorTrigger trigger = c.GetComponent<DoorTrigger>();
                if (trigger == null || trigger.parent == null) continue;
                Handle(trigger.parent);
            }
        }

        /// <summary>对一扇门按官方 DoorTrigger 的条件处理（Dev 的全自动验收也经这里，同一条路）。返回它的分类。</summary>
        internal BestiaryDoorKind Handle(Door door)
        {
            InteractableBase interact = door.Interact;
            BestiaryDoorKind kind = BestiaryEventRules.ClassifyDoor(door.IsOpen, door.NoRequireItem, interact != null,
                interact != null && interact.gameObject.activeInHierarchy);
            Remember(door, kind);
            if (kind == BestiaryDoorKind.Normal)
            {
                door.Open();
                Opened++;
            }
            else if (kind == BestiaryDoorKind.Keyed || kind == BestiaryDoorKind.Locked) Refused++;
            return kind;
        }

        private void Remember(Door door, BestiaryDoorKind kind)
        {
            for (int i = 0; i < Count; i++)
            {
                if (!ReferenceEquals(doors[i], door)) continue;
                // 同一扇门：钥匙门 / 任务门的身份以第一次见到的为准（开着的门后来被玩家关上，再按新的分类记）。
                if (kinds[i] == BestiaryDoorKind.AlreadyOpen && kind != BestiaryDoorKind.AlreadyOpen) kinds[i] = kind;
                return;
            }
            if (Count >= doors.Length) return;
            int key = KeyOf(door);
            doors[Count] = door;
            kinds[Count] = kind;
            keys[Count] = key;
            before[Count] = ReadLevel(key);
            Count++;
        }

        /// <summary>官方 Door.GetKey 的写法：位置 ×10 四舍五入，「Door_(x, y, z)」的字符串散列（每扇门第一次见到时算一次）。</summary>
        internal static int KeyOf(Door door)
        {
            Vector3 v = door.transform.position * 10f;
            return BestiaryEventRules.DoorKeyText(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z)).GetHashCode();
        }

        /// <summary>关卡数据里这扇门的值：-1 没有这一项，0 开，1 关（官方存的是 closed）。</summary>
        internal static int ReadLevel(int key)
        {
            try
            {
                MultiSceneCore core = MultiSceneCore.Instance;
                object value;
                if (core == null || core.inLevelData == null || !core.inLevelData.TryGetValue(key, out value) || !(value is bool)) return -1;
                return (bool)value ? 1 : 0;
            }
            catch (Exception) { return -1; }
        }

        /// <summary>复核：钥匙门、任务门在关卡数据里的值和第一次见到时一样。返回第一扇不一样的下标，全一样为 -1。</summary>
        internal int Verify()
        {
            for (int i = 0; i < Count; i++) after[i] = ReadLevel(keys[i]);
            return BestiaryEventRules.DoorStateChanged(kinds, before, after, Count);
        }

        internal int KeyedOrLocked
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Count; i++) if (kinds[i] == BestiaryDoorKind.Keyed || kinds[i] == BestiaryDoorKind.Locked) n++;
                return n;
            }
        }

        internal void Clear()
        {
            Begin();
        }
    }
}
