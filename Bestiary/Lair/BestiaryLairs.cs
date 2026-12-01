// ============================================================================
// BestiaryLairs.cs - 一趟出击里的巢穴（计划 6.2，P2 包）：在不在家、图钉、走近时刷巢穴主、拴绳、倒下
// ============================================================================
// owner 是 BestiaryRaid（开图时建、出图时 Dispose）；刷怪仍走 BestiaryRaid.Spawn 的造怪六步（同一个存活上限与性能上限），
//   这里只决定「哪一处、什么时候」，并在造好后给巢穴主停官方 AI、装自制身体（缺资源硬失败：这只不刷）。
// 在家：开图时每处掷一次（BestiaryLairRules.AtHome）；巢穴信物待生效的那张图全部在家，用掉即清。
// 图钉：在家开图就标朱砂（子场景还没加载时等加载了再标）；不在家或已打倒的，发现过的留淡色；走到 75 m 内算发现。
// 刷：主角与巢穴同一子场景、离巢穴 25–75 m；存活或性能上限满了先收回一只没交手的，下一秒再刷（巢穴主优先）。
// 拴绳：主角在巢穴半径加余量内才追（BestiaryMember.LairTarget 交给习性层当交战目标，放招式），否则回巢；
//   移动经官方 SetForceMoveVelocity（重力、贴地、碰撞归官方），朝向经官方 ForceTurnTo，不 SetPosition。
//   手下照精英的做法跟着领队（官方 leader 字段），领队倒下由习性层让手下四散。「任何阵营进圈都打」还没做。
// 倒下：巢穴图钉转淡色、记「发现过」，打击感按「打倒巢穴主」重档，身体散架。
// 记忆：发现过的巢穴点、巢穴信物待生效与岚潮世界阶段都在本槽存档里（P1），经 BestiaryLairMemory 读写。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>跨出击的巢穴记忆：发现过的巢穴点、巢穴信物待生效、岚潮是否翻转。本身不存状态，读写都走本槽存档
    /// （BestiaryLedger：BossRush_Bestiary_v1 的 discoveredLairs / lairTokenPending，BossRush_StormSurge_v1 的世界阶段）。
    /// 出击里写只入队，回基地落盘；存档读不动或写屏障时什么都不记（照「什么都没发现、没有信物、没翻转」走）。</summary>
    internal sealed class BestiaryLairMemory
    {
        /// <summary>这一趟按岚潮后算没有：读开图快照（StormSurgeState 是世界阶段的唯一读点）。</summary>
        internal bool Flipped { get { return StormSurgeState.AfterFlip; } }

        /// <summary>这个巢穴点（如 gz_lair_scrapyard）发现过没有。</summary>
        internal bool IsDiscovered(string siteId)
        {
            BestiarySaveData d = BestiaryLedger.Data;
            return d != null && siteId != null && d.DiscoveredLairs.Contains(siteId);
        }

        /// <summary>记「发现过」；已记过的直接返回（每秒调也只是一次集合查询）。</summary>
        internal void MarkDiscovered(string siteId)
        {
            if (!IsDiscovered(siteId)) BestiaryLedger.MarkLairDiscovered(siteId);
        }

        /// <summary>巢穴信物待生效：这一趟开图用掉（这张图的巢穴主都在家）并清掉。清不掉（写屏障）就不生效，免得一枚信物管两趟。</summary>
        internal bool ConsumeToken()
        {
            BestiarySaveData d = BestiaryLedger.Data;
            return d != null && d.LairTokenPending && BestiaryLedger.SetLairTokenPending(false);
        }
    }

    internal sealed class BestiaryLairs : IDisposable
    {
        private const int NoSpawn = int.MinValue, DevAnchor = -1;
        /// <summary>巢穴所在场景还没加载（三张 Mod 图的场景包 buildIndex 本身就是 -1，不能再拿 -1 当「没加载」，计划 6.7）。</summary>
        private const int NotLoaded = -2;
        private const float DevRadius = 18f, ChaseStop = 2.2f;

        private sealed class Site
        {
            internal BestiaryLairSite Data;
            internal Vector3 Center;
            internal bool Home, Defeated;
            internal int Pin;
            internal BestiaryMember Boss;
        }

        private sealed class Lair
        {
            internal int Site;
            internal BestiaryMember Member;
            internal BestiaryBody Body;
            internal Vector3 Center;
            internal float Radius;
            internal bool Down;
        }

        internal readonly int BossIndex;
        private readonly BestiaryFamily boss;
        private readonly BestiaryBiome biome;
        private readonly BestiaryLairMemory memory;
        private readonly BestiaryMapPins pins;
        private readonly List<Site> sites = new List<Site>();
        private readonly List<Lair> lairs = new List<Lair>();
        private int spawning = NoSpawn;
        private bool disposed, warned, bodyUnavailable, preparedBody;
        private float retryAt;

        /// <summary>读数（F3 与全自动验收读回）。</summary>
        internal int HomeCount, Spawned, Defeated, BodyFailures;
        internal string LastFailure;

        internal int SiteCount { get { return sites.Count; } }
        internal bool Spawning { get { return spawning != NoSpawn; } }

        internal BestiaryLairs(BestiaryBiome biome, BestiaryFamily boss, int bossIndex, int seed, BestiaryLairMemory memory, BestiaryMapPins pins)
        {
            this.biome = biome;
            this.boss = boss;
            BossIndex = boss != null ? bossIndex : -1;
            this.memory = memory ?? new BestiaryLairMemory();
            this.pins = pins;
            bool token = boss != null && this.memory.ConsumeToken();
            for (int i = 0; i < biome.Lairs.Count; i++)
            {
                BestiaryLairSite data = biome.Lairs[i];
                var site = new Site
                {
                    Data = data,
                    Center = new Vector3(data.X, data.Y, data.Z),
                    Home = boss != null && BestiaryLairRules.AtHome(seed, i, biome.Id, this.memory.Flipped, token),
                };
                if (site.Home) HomeCount++;
                sites.Add(site);
            }
        }

        // ---------------- 每秒 ----------------

        /// <summary>每秒：补挂 / 换样式图钉（子场景加载了才挂）、记发现。</summary>
        internal void Tick(CharacterMainControl player, int playerScene)
        {
            if (disposed) return;
            for (int i = 0; i < sites.Count; i++)
            {
                Site s = sites[i];
                int scene = SceneIndexOf(s.Data.Scene);
                if (player != null && scene != NotLoaded && scene == playerScene
                    && BestiaryLairRules.Discovers(Horizontal(player.transform.position, s.Center)))
                    memory.MarkDiscovered(s.Data.Id);
                BestiaryPinStyle style;
                bool want = BestiaryLairRules.PinOf(s.Home, s.Defeated, memory.IsDiscovered(s.Data.Id), out style);
                if (!want)
                {
                    if (s.Pin != 0) { pins.Remove(s.Pin); s.Pin = 0; }
                    continue;
                }
                if (pins.Has(s.Pin)) pins.Restyle(s.Pin, style);
                else if (scene != NotLoaded && boss != null) s.Pin = pins.PinAt(s.Center, scene, boss.NameKey, style);
            }
        }

        /// <summary>该刷的那一处（-1 为没有）：在家、没打倒、场上没有、没在途、同一子场景、在 25–75 m 带里。</summary>
        internal int Due(CharacterMainControl player, int playerScene)
        {
            if (disposed || player == null || boss == null || spawning != NoSpawn || bodyUnavailable || Time.time < retryAt) return -1;
            for (int i = 0; i < sites.Count; i++)
            {
                Site s = sites[i];
                if (!s.Home || s.Defeated || s.Boss != null) continue;
                if (SceneIndexOf(s.Data.Scene) != playerScene) continue;
                if (BestiaryLairRules.InTriggerBand(Horizontal(player.transform.position, s.Center))) return i;
            }
            ReleasePreparedBody();
            return -1;
        }

        internal Vector3 Center(int site) { return site >= 0 && site < sites.Count ? sites[site].Center : Vector3.zero; }

        /// <summary>发起刷巢穴主前调（site 为 -1 是 Dev 全自动验收在玩家前方刷的，巢穴中心取刷出点）。</summary>
        internal void BeginSpawn(int site) { spawning = site; }

        // 在占用一个角色或收回别的成员前验证身体。临时租约让 Attach 复用同一模板。
        internal bool PrepareBody()
        {
            if (disposed || bodyUnavailable || Time.time < retryAt || boss == null) return false;
            if (preparedBody) return true;
            try
            {
                BestiaryBodyAssets.Acquire(boss.Id, boss.Body);
                preparedBody = true;
                return true;
            }
            catch (Exception e)
            {
                bodyUnavailable = e is System.IO.InvalidDataException || e is NotSupportedException;
                RecordBodyFailure(e.Message);
                SpawnFailed();
                return false;
            }
        }

        private void ReleasePreparedBody()
        {
            if (!preparedBody) return;
            preparedBody = false;
            BestiaryBodyAssets.Release();
        }

        internal void SpawnFailed()
        {
            spawning = NoSpawn;
            retryAt = Time.time + 10f;
            ReleasePreparedBody();
        }

        private void RecordBodyFailure(string reason)
        {
            BodyFailures++;
            LastFailure = reason;
            if (warned) return;
            warned = true;
            Debug.LogWarning(BestiaryData.LogPrefix + "巢穴主 " + boss.Id + " 没有刷出：" + reason);
        }

        /// <summary>克隆上调参（BestiaryActors.Tune 之后）：生命按档位表写成最终值，经验按生命倍率折算。</summary>
        internal void TuneBoss(CharacterRandomPreset clone)
        {
            float baseHealth = clone.health;
            float health = BestiaryLairRules.HealthOf(biome.Tier, false, 1f);
            clone.health = health;
            clone.exp = BestiaryLairRules.ExpOf(clone.exp, baseHealth, health);
        }

        /// <summary>造好后：停官方 AI、交给官方移动、装身体。失败（缺资源等）返回 false，调用方销毁这只（硬失败，不退回鸭子外形）。</summary>
        internal bool OnBossCreated(BestiaryMember member, Vector3 at)
        {
            int site = spawning;
            spawning = NoSpawn;
            if (disposed || member == null || boss == null) return false;
            CharacterMainControl c = member.Character;
            string reason = null;
            try
            {
                EclipseBloomBoss.StopVanillaAI(c);
                c.movementControl.MovementEnabled = true;
                c.movementControl.SetGravityFactor(1f);
            }
            catch (Exception e) { reason = "bestiary_lair_ai_stop_failed: " + e.Message; }
            BestiaryBody body = reason == null ? BestiaryBody.Attach(c, boss, out reason) : null;
            if (body == null)
            {
                RecordBodyFailure(reason);
                return false;
            }
            ReleasePreparedBody();
            member.Body = body;
            bool anchored = site >= 0 && site < sites.Count;
            lairs.Add(new Lair
            {
                Site = anchored ? site : DevAnchor,
                Member = member,
                Body = body,
                Center = anchored ? sites[site].Center : at,
                Radius = anchored ? sites[site].Data.Radius : DevRadius,
            });
            if (anchored) sites[site].Boss = member;
            Spawned++;
            BestiaryFxLairPresence.Attach(member, c.transform, boss.Id, member.Storm, lairs[lairs.Count - 1].Center, lairs[lairs.Count - 1].Radius + BestiaryLairRules.LeashSlack);
            return true;
        }

        /// <summary>被收回（性能上限、出图前）：撤身体，巢穴回到「场上没有」，主角再走进距离带会重刷。</summary>
        internal void Forget(BestiaryMember member)
        {
            for (int i = lairs.Count - 1; i >= 0; i--)
            {
                Lair l = lairs[i];
                if (!ReferenceEquals(l.Member, member)) continue;
                Release(l);
                lairs.RemoveAt(i);
            }
        }

        internal bool IsBoss(BestiaryMember member)
        {
            for (int i = 0; i < lairs.Count; i++) if (ReferenceEquals(lairs[i].Member, member)) return true;
            return false;
        }

        // ---------------- 每帧 ----------------

        /// <summary>每帧：拴绳内追主角、出了就回巢；身体动作；倒下转图钉、散架。没有巢穴主在场时只判一次计数。</summary>
        internal void Frame(float now, float dt)
        {
            if (lairs.Count == 0) return;
            CharacterMainControl player = CharacterMainControl.Main;
            for (int i = lairs.Count - 1; i >= 0; i--)
            {
                Lair l = lairs[i];
                if (l.Down)
                {
                    if (l.Body.Collapsing) l.Body.Frame(now, dt, false, 0f);
                    else { Release(l); lairs.RemoveAt(i); }
                    continue;
                }
                BestiaryMember m = l.Member;
                if (m == null || m.Character == null) { Release(l); lairs.RemoveAt(i); continue; }
                if (m.Down || !m.Alive) { OnDown(l, now); continue; }
                Drive(l, player, now, dt);
            }
        }

        private void Drive(Lair l, CharacterMainControl player, float now, float dt)
        {
            CharacterMainControl c = l.Member.Character;
            Vector3 pos = c.transform.position;
            bool chase = player != null && player.Health != null && !player.Health.IsDead && Team.IsEnemy(l.Member.Team, player.Team)
                && BestiaryLairRules.Chases(Horizontal(player.transform.position, l.Center), l.Radius);
            l.Member.LairTarget = chase ? player : null;
            Vector3 goal = chase ? ClampToCircle(player.transform.position, l.Center, l.Radius) : l.Center;
            Vector3 to = goal - pos;
            to.y = 0f;
            float distance = to.magnitude;
            bool moving = distance > (chase ? ChaseStop : BestiaryLairRules.HomeArrive);
            float factor = l.Body.Frame(now, dt, moving, distance);
            Vector3 velocity = moving && factor > 0f && distance > 1e-3f ? to / distance * (BestiaryBodyGaits.SpeedOf(l.Body.Kind) * factor) : Vector3.zero;
            try
            {
                c.SetForceMoveVelocity(velocity);
                Vector3 face = chase ? player.transform.position - pos : to;
                face.y = 0f;
                if (face.sqrMagnitude > 0.01f && c.movementControl != null) c.movementControl.ForceTurnTo(face.normalized);
            }
            catch (Exception) { }
            BestiaryFxLairPresence.Track(l.Member, c.Health != null && c.Health.MaxHealth > 0f ? c.Health.CurrentHealth / c.Health.MaxHealth : 1f, player != null ? player.transform : null);
        }

        private void OnDown(Lair l, float now)
        {
            l.Down = true;
            Defeated++;
            l.Member.LairTarget = null;
            CharacterMainControl c = l.Member.Character;
            Vector3 at = c != null ? c.transform.position : l.Center;
            if (l.Site >= 0)
            {
                Site s = sites[l.Site];
                s.Defeated = true;
                s.Boss = null;
                memory.MarkDiscovered(s.Data.Id);
                if (s.Pin != 0) pins.Restyle(s.Pin, BestiaryPinStyle.Faded);
            }
            CharacterMainControl main = CharacterMainControl.Main;
            BestiaryHitFeel.Play(BestiaryHitScene.KillLairBoss, BestiaryHitTier.Heavy, at, main != null ? at - main.transform.position : Vector3.forward,
                BestiaryHitMaterial.Flesh, main, c, l.Body);
            BestiaryFxLairPresence.Fall(l.Member, at);
            l.Body.Collapse(now);
            l.Member.Body = null;
        }

        private void Release(Lair l)
        {
            if (l.Member != null)
            {
                l.Member.LairTarget = null;
                l.Member.Body = null;
                BestiaryFxLairPresence.Detach(l.Member);
                CharacterMainControl c = l.Member.Character;
                if (c != null && !l.Down && c.movementControl != null) c.SetForceMoveVelocity(Vector3.zero);
            }
            if (l.Site >= 0 && l.Site < sites.Count && ReferenceEquals(sites[l.Site].Boss, l.Member)) sites[l.Site].Boss = null;
            l.Body.Dispose();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            for (int i = 0; i < lairs.Count; i++)
            {
                Lair l = lairs[i];
                CharacterMainControl livingBoss = l.Member != null && l.Member.Alive ? l.Member.Character : null;
                Release(l);
                // 这类首领已停用官方 AI；撤去唯一驱动时直接退场，不触发死亡、掉落或图鉴。
                if (livingBoss != null) UnityEngine.Object.Destroy(livingBoss.gameObject);
            }
            lairs.Clear();
            ReleasePreparedBody();
            spawning = NoSpawn;
        }

        // ---------------- 小工具 ----------------

        private static float Horizontal(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Vector3 ClampToCircle(Vector3 p, Vector3 center, float radius)
        {
            Vector3 d = p - center;
            d.y = 0f;
            if (d.sqrMagnitude <= radius * radius) return p;
            return center + d.normalized * radius;
        }

        /// <summary>巢穴所在子场景（按名字认已加载的）的 buildIndex；没加载为 -1。</summary>
        private static int SceneIndexOf(string sceneName)
        {
            try
            {
                Scene s = SceneManager.GetSceneByName(sceneName);
                return s.IsValid() && s.isLoaded ? s.buildIndex : NotLoaded;
            }
            catch (Exception) { return NotLoaded; }
        }

        /// <summary>Dev 读数：每处巢穴「id 在家/打倒/图钉」。</summary>
        internal string Describe()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < sites.Count; i++)
            {
                Site s = sites[i];
                if (i > 0) sb.Append("; ");
                sb.Append(s.Data.Id).Append(s.Home ? " 在家" : " 不在").Append(s.Defeated ? " 已打倒" : "").Append(s.Pin != 0 ? " 有图钉" : "");
            }
            return sb.ToString();
        }

        /// <summary>某处巢穴的图钉编号（0 为没有；全自动验收读回）。</summary>
        internal int PinOfSite(int site) { return site >= 0 && site < sites.Count ? sites[site].Pin : 0; }

        internal bool HomeAt(int site) { return site >= 0 && site < sites.Count && sites[site].Home; }

        internal BestiaryBody BodyOf(BestiaryMember member)
        {
            for (int i = 0; i < lairs.Count; i++) if (ReferenceEquals(lairs[i].Member, member)) return lairs[i].Body;
            return null;
        }
    }
}
