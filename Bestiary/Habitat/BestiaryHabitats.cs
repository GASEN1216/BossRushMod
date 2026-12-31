// ============================================================================
// BestiaryHabitats.cs - 一趟出击里的百兽志栖息地：开图挑窝、挂图钉、玩家走近时报该出来的窝、记每窝的账
// ============================================================================
// 2026-12-19 owner 拍板改固定栖息地，取代环带补刷（判据与窝的账在 BestiaryHabitatRules.cs，挑家族、造怪、收回仍在 BestiaryRaid）。
// 归 BestiaryRaid 所有：构造时挑窝（候选窝址来自数据表，天空岛、望月川用固定出没点），每秒补挂 / 摘图钉，Dispose 摘掉全部图钉。
// 每秒只做至多 MaxHabitats 处窝的距离平方比较；窝所在子场景按名字认已加载的（同巢穴，BestiaryLairs.SceneIndexOf），没加载的不挂钉也不醒。
// 窝的成员不占同时存活上限，性能上限照挡（BestiaryRules.CanSpawnHabitat）；收回的成员回到窝里（BestiaryNest.Stow），整窝打完摘图钉。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryHabitats : IDisposable
    {
        /// <summary>窝所在子场景还没加载（出没点与 Mod 图建在场景包那张场景里，子场景记 -1，不会是这个值）。</summary>
        private const int NotLoaded = -2;
#if BOSSRUSH_DEV
        /// <summary>F3 全自动挪去窝旁边时跳过子场景没加载的窝。</summary>
        internal const int DevNotLoaded = NotLoaded;
#endif

        private sealed class Den
        {
            internal BestiaryNest Nest;
            internal string Id;
            /// <summary>官方子场景名或 Mod 图场景包里那张场景的名字；出没点为 null（子场景 -1）。</summary>
            internal string SceneName;
            internal Vector3 Center;
            internal bool Haunt;
            internal int Pin;
            internal BestiaryMember Leader;
            /// <summary>岚潮占住的窝（岚眼，StormSurgeField 定）；晶簇还立着时窝打完也留着图钉。</summary>
            internal bool Eye, HoldPin;
        }

        private readonly List<Den> dens = new List<Den>();
        private readonly BestiaryMapPins pins;
        private readonly float radius, wake;
        private bool disposed;

        /// <summary>候选窝址有几处（挑剩下的不安窝）。</summary>
        internal int Candidates { get; private set; }
        internal int Count { get { return dens.Count; } }
        /// <summary>成员散在窝中心几米内。</summary>
        internal float Radius { get { return radius; } }

        /// <param name="blocks">不能靠近的地方与各自的半径（出生点、撤离点、巢穴、开图时在场的官方头目）。</param>
        /// <param name="avoid">要躲开的点（官方普通敌人刷点、Mod 图守备槽位），只影响挑哪几处。</param>
        /// <param name="ground">窝中心站不站得住（导航面就在脚下、高差对得上）；null 不核。站不住的当作挡住，不挑。</param>
        internal BestiaryHabitats(BestiaryBiome biome, int seed, BestiaryMapPins pins, List<KeyValuePair<Vector3, float>> blocks, List<BestiaryPoint> avoid,
            Func<Vector3, string, bool> ground)
        {
            this.pins = pins;
            radius = biome.HabitatRadius;
            wake = biome.RingMax;
            var sites = new List<Den>();
            if (biome.UsesHaunts)
                foreach (BestiaryHauntSite h in biome.Haunts) sites.Add(new Den { Id = h.Id, Center = new Vector3(h.X, h.Y, h.Z), Haunt = true });
            else
                foreach (BestiaryHabitatSite s in biome.HabitatSites) sites.Add(new Den { Id = s.Id, SceneName = s.Scene, Center = new Vector3(s.X, s.Y, s.Z) });
            Candidates = sites.Count;
            int n = sites.Count;
            var sx = new float[n];
            var sz = new float[n];
            var blocked = new bool[n];
            int offGround = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 c = sites[i].Center;
                sx[i] = c.x;
                sz[i] = c.z;
                for (int k = 0; k < blocks.Count && !blocked[i]; k++)
                {
                    Vector3 b = blocks[k].Key;
                    blocked[i] = BestiaryHabitatRules.Within(c.x - b.x, c.z - b.z, blocks[k].Value);
                }
                if (!blocked[i] && ground != null && !ground(c, sites[i].SceneName)) { blocked[i] = true; offGround++; }
            }
            int m = avoid != null ? avoid.Count : 0;
            var ax = new float[m];
            var az = new float[m];
            for (int k = 0; k < m; k++)
            {
                ax[k] = avoid[k].Position.x;
                az[k] = avoid[k].Position.z;
            }
            var chosen = new List<int>(biome.HabitatCount);
            if (biome.Id == "Myriad")
                BestiaryHabitatRules.PlanRoofs(sx, sz, blocked, ax, az, biome.HabitatCount, seed, chosen, MyriadGrid.Width, MyriadGrid.Height);
            else
                BestiaryHabitatRules.Plan(sx, sz, blocked, ax, az, biome.HabitatCount, seed, chosen);
            for (int i = 0; i < chosen.Count; i++)
            {
                Den d = sites[chosen[i]];
                d.Nest = new BestiaryNest(chosen[i]);
                dens.Add(d);
            }
            int blockedCount = 0;
            for (int i = 0; i < n; i++) if (blocked[i]) blockedCount++;
            Debug.Log(BestiaryData.LogPrefix + "HABITATS biome=" + biome.Id + " planned=" + dens.Count + "/" + biome.HabitatCount
                + " candidates=" + n + " blocked=" + blockedCount + " offGround=" + offGround + " sites=" + Ids());
        }

        // 固定窝的身份和清窝进度不变，循环换位后只重挂搬走的点。
        internal void SyncHaunts(List<BestiaryPoint> points)
        {
            if (disposed || points == null) return;
            for (int i = 0; i < dens.Count; i++)
            {
                var d = dens[i];
                if (!d.Haunt || d.Nest.Site >= points.Count) continue;
                var center = points[d.Nest.Site].Position;
                if (d.Center == center) continue;
                d.Center = center;
                if (d.Pin != 0) { pins.Remove(d.Pin); d.Pin = 0; }
            }
        }

        // ---------------- 每秒 ----------------

        /// <summary>每秒：子场景加载了的窝补挂图钉，整窝打完的摘掉。</summary>
        internal void Tick()
        {
            if (disposed) return;
            for (int i = 0; i < dens.Count; i++)
            {
                Den d = dens[i];
                if (d.Nest.Cleared && !d.HoldPin)
                {
                    if (d.Pin != 0) { pins.Remove(d.Pin); d.Pin = 0; }
                    continue;
                }
                if (pins.Has(d.Pin)) continue;
                int scene = SceneOf(i);
                if (scene != NotLoaded)
                    d.Pin = pins.PinAt(d.Center, scene, d.Eye ? BestiaryLocalization.PinStormEye : BestiaryLocalization.PinHabitat,
                        d.Eye ? BestiaryPinStyle.Storm : BestiaryPinStyle.Other);
            }
        }

        /// <summary>
        /// 这一秒该出来的那一处窝（-1 为没有）：窝里还有、没有一只在途、没在等下次挑家族，窝所在子场景就是玩家这个，
        /// 玩家离窝中心的水平距离不超过群系环的外圈；几处都够得着时取最近的。
        /// </summary>
        internal int Due(Vector3 at, int playerScene, int mainScene, float now)
        {
            if (disposed) return -1;
            int best = -1;
            float bestD = float.PositiveInfinity;
            for (int i = 0; i < dens.Count; i++)
            {
                Den d = dens[i];
                BestiaryNest n = d.Nest;
                if (n.Flying || (n.Woken && n.Waiting.Count == 0) || now < n.RetryAt) continue;
                int scene = SceneOf(i);
                if (scene == NotLoaded || !(scene == playerScene || (scene < 0 && playerScene == mainScene))) continue;
                float dx = d.Center.x - at.x, dz = d.Center.z - at.z;
                if (!BestiaryHabitatRules.Within(dx, dz, wake)) continue;
                float dist = dx * dx + dz * dz;
                if (dist < bestD) { bestD = dist; best = i; }
            }
            return best;
        }

        /// <summary>这处窝定成岚眼：图钉换名换色（已经挂着的先摘掉，下一秒按新样子重挂）。</summary>
        internal void MarkEye(int den)
        {
            Den d = dens[den];
            d.Eye = true;
            if (d.Pin != 0) { pins.Remove(d.Pin); d.Pin = 0; }
        }

        internal bool IsEye(int den) { return den >= 0 && den < dens.Count && dens[den].Eye; }
        internal bool Marked(int den) { return !dens[den].Nest.Cleared || dens[den].HoldPin; }
        internal void HoldPin(int den, bool hold) { dens[den].HoldPin = hold; }
        internal BestiaryNest NestOf(int den) { return dens[den].Nest; }
        internal Vector3 Center(int den) { return dens[den].Center; }
        internal bool IsHaunt(int den) { return dens[den].Haunt; }

        /// <summary>窝所在子场景的 buildIndex：出没点为 -1（场景包那张场景），按名字认的没加载为 NotLoaded。</summary>
        internal int SceneOf(int den)
        {
            Den d = dens[den];
            if (d.SceneName == null) return -1;
            try
            {
                Scene s = SceneManager.GetSceneByName(d.SceneName);
                return s.IsValid() && s.isLoaded ? s.buildIndex : NotLoaded;
            }
            catch (Exception) { return NotLoaded; }
        }

        /// <summary>精英窝的领队还活着就给手下跟着；没有或倒下了为 null。</summary>
        internal BestiaryMember LeaderOf(int den)
        {
            BestiaryMember leader = dens[den].Leader;
            return leader != null && leader.Alive ? leader : null;
        }

        /// <summary>这一处窝先别出来（附近有活着的官方头目），到 until 再看。</summary>
        internal void Snooze(int den, float until) { dens[den].Nest.RetryAt = until; }

        /// <summary>已醒、领队（或稀有那一只）还没出来过的窝里，有几处住的是这个槽位：挑家族时把它们算作已刷，免得两处窝都挑中一趟只许一只的。</summary>
        internal int PendingOf(BestiarySlot slot, List<BestiaryFamily> families)
        {
            int count = 0;
            for (int i = 0; i < dens.Count; i++)
            {
                BestiaryNest n = dens[i].Nest;
                if (n.Woken && n.Placed == 0 && n.Family >= 0 && n.Family < families.Count && families[n.Family].Slot == slot) count++;
            }
            return count;
        }

        // ---------------- 记账（BestiaryRaid 的 Spawn / 清点 / 收回调用） ----------------

        internal void Landed(int den, BestiaryMember member)
        {
            if (den < 0 || den >= dens.Count) return;
            if (dens[den].Nest.Landed()) dens[den].Leader = member;
        }

        internal void Failed(int den)
        {
            if (den >= 0 && den < dens.Count) dens[den].Nest.Failed();
        }

        internal void OnDown(int den, BestiaryMember member)
        {
            if (den < 0 || den >= dens.Count) return;
            Den d = dens[den];
            d.Nest.OnDown();
            if (member != null && ReferenceEquals(member, d.Leader)) d.Leader = null;
        }

        /// <summary>没交手的被收回：回到窝里（领队回到第一个），下次走近再出来。</summary>
        internal void Stow(int den, int family, BestiaryMember member)
        {
            if (den < 0 || den >= dens.Count) return;
            Den d = dens[den];
            bool leader = member != null && ReferenceEquals(member, d.Leader);
            d.Nest.Stow(family, leader);
            if (leader) d.Leader = null;
        }

        // ---------------- 读数 ----------------
#if BOSSRUSH_DEV
        /// <summary>F3 引导：离 at 最近的一处还没打完的窝有多远（水平，米）；一处都没有时 -1。</summary>
        internal float DevNearest(Vector3 at)
        {
            float best = -1f;
            for (int i = 0; i < dens.Count; i++)
            {
                if (dens[i].Nest.Cleared) continue;
                Vector3 c = dens[i].Center;
                float d = Mathf.Sqrt((c.x - at.x) * (c.x - at.x) + (c.z - at.z) * (c.z - at.z));
                if (best < 0f || d < best) best = d;
            }
            return best;
        }
#endif

        private string Ids()
        {
            var parts = new string[dens.Count];
            for (int i = 0; i < dens.Count; i++) parts[i] = dens[i].Id;
            return string.Join(",", parts);
        }

        /// <summary>RAID_CLOSE 的一段：安了几处、醒了几处、打完几处，出来、打倒、收回回窝的只数。</summary>
        internal string Summary()
        {
            int woken = 0, cleared = 0, placed = 0, down = 0, stowed = 0;
            for (int i = 0; i < dens.Count; i++)
            {
                BestiaryNest n = dens[i].Nest;
                if (n.Woken) woken++;
                if (n.Cleared) cleared++;
                placed += n.Placed;
                down += n.Down;
                stowed += n.Stowed;
            }
            return " habitats=" + dens.Count + "/" + Candidates + " woken=" + woken + " cleared=" + cleared
                + " nestPlaced=" + placed + " nestDown=" + down + " nestStowed=" + stowed;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            for (int i = 0; i < dens.Count; i++)
                if (dens[i].Pin != 0) { pins.Remove(dens[i].Pin); dens[i].Pin = 0; }
            dens.Clear();
        }
    }
}
