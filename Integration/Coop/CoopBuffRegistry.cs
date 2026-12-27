// ============================================================================
// CoopBuffRegistry.cs - 联机期间把自研 Buff 放进官方 Buff 总表
// ============================================================================
// 联机模组跨机器只传 Buff 编号，收到后先查官方总表；查不到就按武器编号造一把物品出来找，
// 造完不销毁，再把全部已加载资源扫一遍。龙焰灼烧、诅咒每命中一次就走一遍，物品越堆越多。
// 所以联机期间把它们登记进总表，断线、卸载时撤下；单机从不碰官方总表。
// 对方遍历总表时不判空，销毁 Buff 预制体之前必须先 Unregister，表里不能留已销毁的对象。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Buffs;
using Duckov.Utilities;

namespace BossRush
{
    /// <summary>造出自研 Buff 的地方登记，销毁它的地方撤下；进不进官方总表由是否联机决定。</summary>
    internal static class CoopBuffRegistry
    {
        private static readonly List<Buff> ours = new List<Buff>(4);
        private static readonly FieldInfo officialListField =
            typeof(GameplayDataSettings.BuffsData).GetField("allBuffs", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static bool published;

        internal static void Register(Buff buff)
        {
            if (buff == null) return;
            if (IndexOf(ours, buff) < 0) ours.Add(buff);
            if (published) Publish();
        }

        /// <summary>必须在销毁之前调用；没登记过的、已经销毁的传进来也没事。</summary>
        internal static void Unregister(Buff buff)
        {
            if (ReferenceEquals(buff, null)) return;
            RemoveFrom(ours, buff);
            if (!published) return;
            List<Buff> official = OfficialList();
            if (official != null) RemoveFrom(official, buff);
        }

        /// <summary>联机状态变了才动手，平时每帧只是一次布尔比较。</summary>
        internal static void Follow(bool connected)
        {
            if (connected == published) return;
            published = connected;
            if (connected) Publish();
            else Withdraw();
        }

        private static void Publish()
        {
            List<Buff> official = OfficialList();
            if (official == null) return;
            RemoveDead(ours);
            RemoveDead(official);
            for (int i = 0; i < ours.Count; i++)
            {
                // 编号没填的不登记；编号已经有主的（官方或别的模组）也不去顶替
                int id = ours[i].ID;
                if (id > 0 && !HasId(official, id)) official.Add(ours[i]);
            }
        }

        private static void Withdraw()
        {
            List<Buff> official = OfficialList();
            if (official == null) return;
            for (int i = 0; i < ours.Count; i++) RemoveFrom(official, ours[i]);
        }

        /// <summary>官方改了字段或数据还没就绪时返回 null，调用方什么都不做。</summary>
        private static List<Buff> OfficialList()
        {
            try
            {
                if (officialListField == null) return null;
                GameplayDataSettings.BuffsData data = GameplayDataSettings.Buffs;
                return data != null ? officialListField.GetValue(data) as List<Buff> : null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush Coop] [WARNING] 读取官方 Buff 总表失败: " + e.Message);
                return null;
            }
        }

        private static bool HasId(List<Buff> list, int id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].ID == id) return true;
            return false;
        }

        // 按引用找：已销毁的 Unity 对象用 == 比较会等于 null，认不出是哪一个
        private static int IndexOf(List<Buff> list, Buff buff)
        {
            for (int i = 0; i < list.Count; i++) if (ReferenceEquals(list[i], buff)) return i;
            return -1;
        }

        private static void RemoveFrom(List<Buff> list, Buff buff)
        {
            for (int i = list.Count - 1; i >= 0; i--) if (ReferenceEquals(list[i], buff)) list.RemoveAt(i);
        }

        private static void RemoveDead(List<Buff> list)
        {
            for (int i = list.Count - 1; i >= 0; i--) if (list[i] == null) list.RemoveAt(i);
        }
    }

    internal sealed class CoopBuffRegistryRuntimeModule : BossRushRuntimeModuleBase
    {
        public override string ModuleName { get { return "CoopBuffRegistry"; } }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            CoopBuffRegistry.Follow(BossRushCoop.IsConnected);
        }

        public override void OnDestroy()
        {
            CoopBuffRegistry.Follow(false);
        }
    }
}
