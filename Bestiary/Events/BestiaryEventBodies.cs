// ============================================================================
// BestiaryEventBodies.cs - 事件家族的自制身体（P8：赤月夜家族弹跳、斥候无人机悬浮）
// ============================================================================
// 同巢穴主（BestiaryLairs）：官方角色当受击壳，外形用 BestiaryBody（P2）画；不同的是事件家族的官方 AI 照常跑
// （赤月夜家族用官方狼的追咬，斥候用官方的走位，见人就逃由习性层管），身体只跟着壳画动作，不推移动、不读移动比例
// （弹跳原型「只在空中前进」的比例是巢穴主自己推移动时才用的）。
// 装不上身体（缺 .brcm、格式不对、拿不到官方材质）就硬失败：这只不刷（BestiaryRaid.Spawn 的 finally 销毁），记一次警告。
// 分裂出来的小只按幼体倍率缩身体（BestiaryBody.SetScale）；官方 characterModel 的缩放管不到这具身体。
// 每帧：没有事件身体时只判一次计数；倒下的散架约 1.4 秒后自己销毁；被收回 / 出图时撤掉（还原壳的外形、还租约）。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryEventBodies
    {
        private struct Entry
        {
            internal BestiaryMember Member;
            internal BestiaryBody Body;
            internal bool Down;
            internal Vector3 Last;
        }

        /// <summary>壳每秒挪动超过这么多（米）才画走动（弹跳 / 悬浮前倾），否则画原地待机。</summary>
        private const float MovingSpeed = 0.3f;

        private readonly List<Entry> entries = new List<Entry>();
        private bool warned;

        /// <summary>读数（F3 与全自动验收读回）：装上过几具、装不上几次、最近一次失败原因。</summary>
        internal int Attached, Failures;
        internal string LastFailure;

        internal int Count { get { return entries.Count; } }

        /// <summary>给刚造好的事件家族成员装身体；装不上返回 false（调用方不刷这只）。</summary>
        internal bool Attach(BestiaryMember member, BestiaryFamily family, float scale)
        {
            if (member == null || member.Character == null || family == null) return false;
            string reason;
            BestiaryBody body = BestiaryBody.Attach(member.Character, family, out reason);
            if (body == null)
            {
                Failures++;
                LastFailure = reason;
                if (!warned)
                {
                    warned = true;
                    ModBehaviour.CriticalLog("bestiary-event-body", BestiaryData.LogPrefix + "[ERROR] 事件家族 " + family.Id + " 没有刷出（身体装不上）：" + reason);
                }
                return false;
            }
            if (scale > 0f && scale != 1f) body.SetScale(scale);
            member.Body = body;
            entries.Add(new Entry { Member = member, Body = body, Last = member.Character.transform.position });
            Attached++;
            return true;
        }

        internal BestiaryBody BodyOf(BestiaryMember member)
        {
            for (int i = 0; i < entries.Count; i++) if (ReferenceEquals(entries[i].Member, member)) return entries[i].Body;
            return null;
        }

        /// <summary>每帧：画动作；倒下的转散架；壳没了（被销毁）的撤掉。</summary>
        internal void Frame(float now, float dt)
        {
            if (entries.Count == 0) return;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                Entry e = entries[i];
                if (e.Down)
                {
                    if (e.Body.Collapsing) e.Body.Frame(now, dt, false, 0f);
                    else { Release(e); entries.RemoveAt(i); }
                    continue;
                }
                BestiaryMember m = e.Member;
                if (m == null || m.Character == null) { Release(e); entries.RemoveAt(i); continue; }
                if (m.Down || !m.Alive)
                {
                    e.Down = true;
                    m.Body = null;
                    e.Body.Collapse(now);
                    entries[i] = e;
                    continue;
                }
                Vector3 at = m.Character.transform.position;
                bool moving = dt > 0f && (at - e.Last).sqrMagnitude > MovingSpeed * MovingSpeed * dt * dt;
                e.Last = at;
                entries[i] = e;
                e.Body.Frame(now, dt, moving, 0f);
            }
        }

        /// <summary>被收回（BestiaryRaid.Recall 前）：撤身体。</summary>
        internal void Forget(BestiaryMember member)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(entries[i].Member, member)) continue;
                Release(entries[i]);
                entries.RemoveAt(i);
            }
        }

        private static void Release(Entry e)
        {
            if (e.Member != null && ReferenceEquals(e.Member.Body, e.Body)) e.Member.Body = null;
            e.Body.Dispose();
        }

        internal void Dispose()
        {
            for (int i = 0; i < entries.Count; i++) Release(entries[i]);
            entries.Clear();
        }
    }
}
