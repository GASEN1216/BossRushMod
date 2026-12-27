// ============================================================================
// ZombieModeHordeCombos.cs - 四个组合技与「大块头」：丧尸之间打配合（定稿 §5）
// ============================================================================
// 大块头：第 2 波起场上维持 1 只，每周期 +1、最多 4 只；就地从离主角较远的普通丧尸里长出来（体型 ×1.35、血 ×2.5、慢两成，
//   ZombieModeRuntimeModule.HordePromoteBrute）。它专门承担投掷和托举。
// 人体炮弹（第 2 波）：大块头抓起 3 米内一只小丧尸举过头顶，蓄力 0.6 秒朝主角预判落点抛出，飞 1 秒；落点先出墨痕。
//   落点 2.5 米内最大生命 25% + 击倒 0.6 秒；小丧尸躺一下爬起来接着追。每只大块头 7 秒一次。
// 踩肩扑击（第 2 波）：冲刺者冲到 6 米内的大块头身边一跃踩上肩（1.5 秒冲不到 3 米内就作罢），大块头蹲托 0.5 秒把它弹起，腾空 0.7 秒扑向主角预判落点；
//   扑中最大生命 30% + 压倒（减速 60%，1.5 秒）。每只冲刺者 10 秒一次。
// 点火连爆（第 3 波）：瘟疫者朝 6 米内两只以上自爆者喷毒点燃（0.8 秒），被点着的冒火星、1.8 倍速冲锋 4 秒后自爆：
//   4 米内最大生命 45%，范围内其他点着的 0.3 秒后接连引爆；玩家打死点着的会原地炸开，对丧尸伤害 ×2。每只瘟疫者 12 秒一次。
// 合围收网（第 4 波）：指挥官精英举臂发令（战鼓），20 米内（不隔墙）凑够 9 只就分三组从正前、左后、右后包抄；「正前」取尸群压过来的一侧，
//   按方位三等分、沿外圈绕到三个方向 7 米处（至少 3 秒，七成到位或满 5 秒），再一起收网；地上一圈墨线从 14 米收到 3 米；收网期间移速 +20%，贴到主角身边就放回去咬人。
//   打死指挥官包围瓦解，丧尸迟疑 1 秒。每只指挥官 20 秒一次。
// 参与者被接管期间不走官方 AI（ZombieModeHordeMember），动作结束立即放回；尸团集结时不起新招（一次只演一件事）。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeCombos
    {
        private abstract class Act
        {
            /// <summary>推一帧；做完返回 false（参与者已放回）。</summary>
            internal abstract bool Tick(float dt, float now);
            /// <summary>立刻收手，参与者全部放回。</summary>
            internal abstract void Release();
        }

        private readonly ZombieModeHordeRuntime runtime;
        private readonly List<Act> acts = new List<Act>();
        private readonly List<ZombieModeHordeMember> brutes = new List<ZombieModeHordeMember>();
        private readonly HashSet<int> bruteIds = new HashSet<int>();
        private readonly Dictionary<int, float> cannonReady = new Dictionary<int, float>();
        private readonly Dictionary<int, float> vaultReady = new Dictionary<int, float>();
        private readonly Dictionary<int, float> igniteReady = new Dictionary<int, float>();
        private readonly Dictionary<int, float> encircleReady = new Dictionary<int, float>();
        private readonly List<ZombieModeEnemyRuntimeMarker> scan = new List<ZombieModeEnemyRuntimeMarker>();
        private readonly List<ZombieModeEnemyRuntimeMarker> sprinters = new List<ZombieModeEnemyRuntimeMarker>();
        private readonly List<ZombieModeEnemyRuntimeMarker> plagues = new List<ZombieModeEnemyRuntimeMarker>();
        private readonly List<ZombieModeEnemyRuntimeMarker> exploders = new List<ZombieModeEnemyRuntimeMarker>();
        private readonly List<int> igniteCandidates = new List<int>(3);
        private readonly List<ZombieModeEnemyRuntimeMarker> commanders = new List<ZombieModeEnemyRuntimeMarker>();
        private readonly List<ZombieModeEnemyRuntimeMarker> normals = new List<ZombieModeEnemyRuntimeMarker>();
        private readonly List<ZombieModeEnemyRuntimeMarker> reachable = new List<ZombieModeEnemyRuntimeMarker>();
        private int wave;
        private float nextScan;
        private float nextBrute;
        private int cannons;
        private bool vaulting;
        private bool igniting;
        private bool encircling;

        internal ZombieModeHordeCombos(ZombieModeHordeRuntime runtime)
        {
            this.runtime = runtime;
        }

        internal bool Busy { get { return acts.Count > 0; } }

        internal bool IsBrute(int instanceId)
        {
            return bruteIds.Count > 0 && bruteIds.Contains(instanceId);
        }

        internal void OnWave(int currentWave)
        {
            wave = currentWave;
        }

        internal void Tick(float dt, float now)
        {
            for (int i = acts.Count - 1; i >= 0; i--)
            {
                Act act = acts[i];
                bool keep;
                try { keep = act.Tick(dt, now); }
                catch (System.Exception e)
                {
                    ModBehaviour.DevLog("[ZombieMode] 组合技每帧失败: " + e.Message);
                    act.Release();
                    keep = false;
                }
                // 致死伤害会同步触发整局清理，ReleaseAll 已经放回全部成员并清空 acts。
                if (acts.Count == 0) return;
                if (keep) continue;
                Done(act);
                acts.RemoveAt(i);
            }
            if (wave < ZombieModeHordeTuning.CannonballUnlockWave) return;
            if (now >= nextBrute) TickBrutes(now);
            if (now < nextScan) return;
            nextScan = now + ZombieModeHordeTuning.ComboScanSeconds;
            ZombieModeHordeFormation formation = runtime.Active;
            if (formation != null && formation.Gathering) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.CurrentHealth <= 0f) return;
            Scan(player, now);
        }

        private void Done(Act act)
        {
            if (act is Cannonball) cannons = Mathf.Max(0, cannons - 1);
            else if (act is Vault) vaulting = false;
            else if (act is Ignite) igniting = false;
            else if (act is Encircle) encircling = false;
        }

        // ------------------------------------------------------------------
        // 大块头
        // ------------------------------------------------------------------

        private void TickBrutes(float now)
        {
            nextBrute = now + 1f;
            for (int i = brutes.Count - 1; i >= 0; i--)
            {
                if (brutes[i].Alive) continue;
                bruteIds.Remove(brutes[i].InstanceId);
                brutes.RemoveAt(i);
            }
            int quota = ZombieModeHordeRules.BruteQuota(wave);
            if (brutes.Count >= quota) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return;
            Vector3 p = player.transform.position;
            runtime.Host.CollectHordeCandidates(scan);
            // 从离主角 12 米外的普通丧尸里挑一只就地长大（看不见它变身）。
            for (int i = 0; i < scan.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker m = scan[i];
                if (!runtime.Pullable(m)) continue;
                if (FlatDistance(m.transform.position, p) < 12f) continue;
                CharacterMainControl c = Owner(m);
                runtime.Host.HordePromoteBrute(c, m);
                ZombieModeHordeMember brute = new ZombieModeHordeMember(c, m);
                brutes.Add(brute);
                bruteIds.Add(brute.InstanceId);
                break;
            }
            scan.Clear();
        }

        // ------------------------------------------------------------------
        // 扫场找配合
        // ------------------------------------------------------------------

        private void Scan(CharacterMainControl player, float now)
        {
            Vector3 p = player.transform.position;
            runtime.Host.CollectHordeCandidates(scan);
            sprinters.Clear();
            plagues.Clear();
            exploders.Clear();
            commanders.Clear();
            normals.Clear();
            for (int i = 0; i < scan.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker m = scan[i];
                if (m == null || m.IsBoss || m.DeathSettled || m.RemovedFromRuntime) continue;
                CharacterMainControl c = Owner(m);
                if (c == null || !c.gameObject.activeInHierarchy || runtime.IsControlled(c.GetInstanceID())) continue;
                if (FlatDistance(c.transform.position, p) > ZombieModeHordeTuning.EncircleRadius + 6f) continue;
                if (m.EnemyKind == ZombieModeEnemyKind.Special)
                {
                    if (m.SpecialKind == ZombieModeSpecialKind.Sprinter) sprinters.Add(m);
                    else if (m.SpecialKind == ZombieModeSpecialKind.Plague) plagues.Add(m);
                    else if (m.SpecialKind == ZombieModeSpecialKind.Exploder || m.SpecialKind == ZombieModeSpecialKind.OfficialExploder) exploders.Add(m);
                }
                else if (m.EnemyKind == ZombieModeEnemyKind.Elite)
                {
                    // 合围的号令：任何精英都能擂鼓（之前只认「号令」词条，那个词条要腐化三档才解锁，第 4 波起的合围几乎见不到）。
                    commanders.Add(m);
                }
                else if (bruteIds.Contains(c.GetInstanceID()))
                {
                    commanders.Add(m);
                }
                else if (!runtime.Host.HordeIsObjectiveElite(m))
                {
                    normals.Add(m);
                }
            }
            scan.Clear();

            // 尸团在场时一次只演一件事：只留人体炮弹，且同时最多一只在天上。
            bool hordeUp = runtime.Active != null;
            int cannonCap = hordeUp ? 1 : 2;
            if (cannons < cannonCap && ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.HumanCannonball, wave)) TryCannonball(p, now, cannonCap);
            if (hordeUp) return;
            if (!vaulting && ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.ShoulderVault, wave)) TryVault(p, now);
            if (!igniting && ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.IgnitionChain, wave)) TryIgnite(p, now);
            if (!encircling && ZombieModeHordeRules.ComboUnlocked(ZombieModeHordeCombo.Encircle, wave)) TryEncircle(player, p, now);
        }

        private void TryCannonball(Vector3 p, float now, int cap)
        {
            for (int b = 0; b < brutes.Count; b++)
            {
                ZombieModeHordeMember brute = brutes[b];
                if (!brute.Alive || runtime.IsControlled(brute.InstanceId) || !Ready(cannonReady, brute.InstanceId, now)) continue;
                float d = FlatDistance(brute.Position, p);
                if (d < ZombieModeHordeTuning.CannonballRangeMin || d > ZombieModeHordeTuning.CannonballRangeMax) continue;
                ZombieModeEnemyRuntimeMarker pick = Nearest(normals, brute.Position, ZombieModeHordeTuning.CannonballPickRadius);
                if (pick == null) continue;
                ZombieModeHordeMember thrower = runtime.Claim(brute.Character, brute.Marker);
                if (thrower == null) continue;
                ZombieModeHordeMember thrown = runtime.Claim(Owner(pick), pick);
                if (thrown == null)
                {
                    runtime.Release(thrower, 0f);
                    continue;
                }
                normals.Remove(pick);
                cannonReady[brute.InstanceId] = now + ZombieModeHordeTuning.CannonballCooldownSeconds;
                acts.Add(new Cannonball(this, thrower, thrown, now));
                cannons++;
                if (cannons >= cap) return;
            }
        }

        private void TryVault(Vector3 p, float now)
        {
            for (int s = 0; s < sprinters.Count; s++)
            {
                ZombieModeEnemyRuntimeMarker sm = sprinters[s];
                CharacterMainControl sc = Owner(sm);
                if (!Ready(vaultReady, sc.GetInstanceID(), now)) continue;
                float d = FlatDistance(sc.transform.position, p);
                if (d < ZombieModeHordeTuning.VaultRangeMin || d > ZombieModeHordeTuning.VaultRangeMax) continue;
                ZombieModeHordeMember brute = null;
                for (int b = 0; b < brutes.Count; b++)
                {
                    ZombieModeHordeMember cand = brutes[b];
                    if (!cand.Alive || runtime.IsControlled(cand.InstanceId)) continue;
                    if (FlatDistance(cand.Position, sc.transform.position) > ZombieModeHordeTuning.VaultBruteRadius) continue;
                    if (!ZombieModeHordeRuntime.ClearLine(sc.transform.position, cand.Position)) continue;
                    brute = cand;
                    break;
                }
                if (brute == null) continue;
                ZombieModeHordeMember lifter = runtime.Claim(brute.Character, brute.Marker);
                if (lifter == null) continue;
                ZombieModeHordeMember jumper = runtime.Claim(sc, sm);
                if (jumper == null)
                {
                    runtime.Release(lifter, 0f);
                    continue;
                }
                vaultReady[sc.GetInstanceID()] = now + ZombieModeHordeTuning.VaultCooldownSeconds;
                acts.Add(new Vault(this, lifter, jumper, now));
                vaulting = true;
                return;
            }
        }

        private void TryIgnite(Vector3 p, float now)
        {
            if (exploders.Count < 2) return;
            for (int i = 0; i < plagues.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker pm = plagues[i];
                CharacterMainControl pc = Owner(pm);
                if (!Ready(igniteReady, pc.GetInstanceID(), now)) continue;
                Vector3 source = pc.transform.position;
                igniteCandidates.Clear();
                for (int e = 0; e < exploders.Count && igniteCandidates.Count < 3; e++)
                {
                    if (FlatDistance(exploders[e].transform.position, source) <= ZombieModeHordeTuning.IgniteRadius) igniteCandidates.Add(e);
                }
                if (igniteCandidates.Count < 2) continue;
                ZombieModeHordeMember spitter = runtime.Claim(pc, pm);
                if (spitter == null) continue;
                List<ZombieModeHordeMember> fuses = new List<ZombieModeHordeMember>(igniteCandidates.Count);
                for (int e = 0; e < igniteCandidates.Count; e++)
                {
                    ZombieModeEnemyRuntimeMarker candidate = exploders[igniteCandidates[e]];
                    ZombieModeHordeMember f = runtime.Claim(Owner(candidate), candidate);
                    if (f != null) fuses.Add(f);
                }
                if (fuses.Count < 2)
                {
                    runtime.Release(spitter, 0f);
                    for (int e = 0; e < fuses.Count; e++) runtime.Release(fuses[e], 0f);
                    continue;
                }
                igniteReady[pc.GetInstanceID()] = now + ZombieModeHordeTuning.IgniteCooldownSeconds;
                acts.Add(new Ignite(this, spitter, fuses, now));
                igniting = true;
                return;
            }
        }

        private void TryEncircle(CharacterMainControl player, Vector3 p, float now)
        {
            if (normals.Count < ZombieModeHordeTuning.EncircleMinimumZombies) return;
            // 合围目标是同一个主角，与谁擂鼓无关。只在找到第一名合格指挥者时检查一次视线。
            reachable.Clear();
            for (int i = 0; i < commanders.Count; i++)
            {
                ZombieModeEnemyRuntimeMarker cm = commanders[i];
                CharacterMainControl cc = Owner(cm);
                if (!Ready(encircleReady, cc.GetInstanceID(), now)) continue;
                if (FlatDistance(cc.transform.position, p) > ZombieModeHordeTuning.EncircleRadius) continue;
                if (reachable.Count == 0)
                {
                    for (int n = 0; n < normals.Count; n++)
                    {
                        Vector3 at = normals[n].transform.position;
                        if (FlatDistance(at, p) > ZombieModeHordeTuning.EncircleRadius) continue;
                        if (!ZombieModeHordeRuntime.ClearLine(at, p)) continue;
                        reachable.Add(normals[n]);
                    }
                    if (reachable.Count < ZombieModeHordeTuning.EncircleMinimumZombies) return;
                }
                ZombieModeHordeMember commander = runtime.Claim(cc, cm);
                if (commander == null) continue;
                List<ZombieModeHordeMember> pack = new List<ZombieModeHordeMember>(12);
                for (int n = 0; n < reachable.Count && pack.Count < 12; n++)
                {
                    ZombieModeHordeMember m = runtime.Claim(Owner(reachable[n]), reachable[n]);
                    if (m != null) pack.Add(m);
                }
                reachable.Clear();
                encircleReady[cc.GetInstanceID()] = now + ZombieModeHordeTuning.EncircleCooldownSeconds;
                acts.Add(new Encircle(this, commander, pack, player, now));
                encircling = true;
                return;
            }
        }

        // ------------------------------------------------------------------
        // 收尾
        // ------------------------------------------------------------------

        internal void ReleaseAll()
        {
            for (int i = 0; i < acts.Count; i++)
            {
                try { acts[i].Release(); }
                catch (System.Exception e) { ModBehaviour.DevLog("[ZombieMode] 组合技收尾放回失败: " + e.Message); }
            }
            acts.Clear();
            cannons = 0;
            vaulting = igniting = encircling = false;
        }

        internal void Reset()
        {
            ReleaseAll();
            brutes.Clear();
            bruteIds.Clear();
            cannonReady.Clear();
            vaultReady.Clear();
            igniteReady.Clear();
            encircleReady.Clear();
            scan.Clear();
            sprinters.Clear();
            plagues.Clear();
            exploders.Clear();
            igniteCandidates.Clear();
            commanders.Clear();
            normals.Clear();
            reachable.Clear();
            nextScan = 0f;
            nextBrute = 0f;
        }

        // ------------------------------------------------------------------
        // 小工具
        // ------------------------------------------------------------------

        private static bool Ready(Dictionary<int, float> table, int id, float now)
        {
            float at;
            return !table.TryGetValue(id, out at) || now >= at;
        }

        private static CharacterMainControl Owner(ZombieModeEnemyRuntimeMarker m)
        {
            return m == null ? null : (m.Owner != null ? m.Owner : m.GetComponent<CharacterMainControl>());
        }

        private ZombieModeEnemyRuntimeMarker Nearest(List<ZombieModeEnemyRuntimeMarker> list, Vector3 at, float radius)
        {
            ZombieModeEnemyRuntimeMarker best = null;
            float bestD = radius;
            for (int i = 0; i < list.Count; i++)
            {
                CharacterMainControl c = Owner(list[i]);
                if (c == null || runtime.IsControlled(c.GetInstanceID())) continue;
                float d = FlatDistance(c.transform.position, at);
                if (d <= bestD) { bestD = d; best = list[i]; }
            }
            return best;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        /// <summary>主角 seconds 秒后大概在哪（按当前速度，最多提前 maxLead 米），再求一个可达的落点。</summary>
        private static Vector3 Predict(float seconds, float maxLead)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) return Vector3.zero;
            Vector3 p = player.transform.position;
            Vector3 lead = Flat(player.Velocity) * seconds;
            if (lead.magnitude > maxLead) lead = lead.normalized * maxLead;
            Vector3 raw = p + lead;
            Vector3 resolved;
            return SpawnPositionHelper.TryResolveReachableFrom(raw, p, 2f, 0f, out resolved) ? resolved : p;
        }

        // ==================================================================
        // 人体炮弹
        // ==================================================================

        private sealed class Cannonball : Act
        {
            private readonly ZombieModeHordeCombos owner;
            private readonly ZombieModeHordeMember brute;
            private readonly ZombieModeHordeMember thrown;
            private readonly float releaseAt;
            private bool flying;
            private bool bruteFree;
            private ZombieModeHordeArc arc;

            internal Cannonball(ZombieModeHordeCombos owner, ZombieModeHordeMember brute, ZombieModeHordeMember thrown, float now)
            {
                this.owner = owner;
                this.brute = brute;
                this.thrown = thrown;
                releaseAt = now + ZombieModeHordeTuning.CannonballWindupSeconds;
                ZombieModeHordeFx.Bark(brute.Character);
                ZombieModeHordeFx.Cue(brute.Position, 1.6f);
                ModBehaviour.DevLog("[ZombieMode] 组合技: 人体炮弹");
                ZombieModeHordeFx.Hit(BestiaryHitTier.Light, brute.Position);
            }

            internal override bool Tick(float dt, float now)
            {
                if (!thrown.Alive)
                {
                    Release();
                    return false;
                }
                CharacterMainControl player = CharacterMainControl.Main;
                Vector3 p = player != null ? player.transform.position : brute.Position;
                if (!flying)
                {
                    if (!brute.Alive)
                    {
                        Release();
                        return false;
                    }
                    Vector3 face = Flat(p - brute.Position);
                    brute.Hold(face);
                    // 举过头顶、往后仰（蓄力）。
                    float t = 1f - Mathf.Clamp01((releaseAt - now) / ZombieModeHordeTuning.CannonballWindupSeconds);
                    Vector3 back = face.sqrMagnitude > 0.01f ? -face.normalized : Vector3.zero;
                    thrown.PlaceInAir(brute.Position + Vector3.up * (1.9f + 0.3f * t) + back * (0.2f + 0.4f * t), face);
                    if (now < releaseAt) return true;
                    Vector3 target = Predict(ZombieModeHordeTuning.CannonballFlightSeconds, 4f);
                    if (FlatDistance(target, brute.Position) > ZombieModeHordeTuning.CannonballRangeMax + 2f) target = p;
                    arc = new ZombieModeHordeArc(thrown.Position, target, 3f, now, ZombieModeHordeTuning.CannonballFlightSeconds);
                    ZombieModeHordeFx.LandingMark(target, ZombieModeHordeTuning.CannonballRadius, ZombieModeHordeTuning.CannonballFlightSeconds + 0.2f);
                    flying = true;
                    thrown.Flying = true;
                    owner.runtime.Release(brute, 0f);
                    bruteFree = true;
                    return true;
                }
                thrown.PlaceInAir(arc.At(now), arc.Heading);
                if (!arc.Done(now)) return true;
                Vector3 at = arc.To;
                thrown.PlaceInAir(at, arc.Heading);
                ZombieModeHordeFx.Impact(at, ZombieModeHordeTuning.CannonballRadius);
                if (player != null && FlatDistance(p, at) <= ZombieModeHordeTuning.CannonballRadius)
                {
                    owner.runtime.HitPlayer(thrown.Character, at, ZombieModeHordeTuning.CannonballFraction, 0f, 0.6f, 90f, BestiaryHitTier.Medium);
                }
                thrown.Flying = false;
                owner.runtime.Release(thrown, 0.6f);
                return false;
            }

            internal override void Release()
            {
                if (!bruteFree) owner.runtime.Release(brute, 0f);
                bruteFree = true;
                thrown.Flying = false;
                owner.runtime.Release(thrown, 0f);
            }
        }

        // ==================================================================
        // 踩肩扑击
        // ==================================================================

        private sealed class Vault : Act
        {
            private enum Step { Run, Hop, Crouch, Fly }

            private readonly ZombieModeHordeCombos owner;
            private readonly ZombieModeHordeMember brute;
            private readonly ZombieModeHordeMember jumper;
            private Step step;
            private float stepAt;
            private bool bruteFree;
            private ZombieModeHordeArc arc;
            private ZombieModeHordeArc hop;

            internal Vault(ZombieModeHordeCombos owner, ZombieModeHordeMember brute, ZombieModeHordeMember jumper, float now)
            {
                this.owner = owner;
                this.brute = brute;
                this.jumper = jumper;
                step = Step.Run;
                stepAt = now;
            }

            internal override bool Tick(float dt, float now)
            {
                if (!jumper.Alive)
                {
                    Release();
                    return false;
                }
                CharacterMainControl player = CharacterMainControl.Main;
                Vector3 p = player != null ? player.transform.position : jumper.Position;
                switch (step)
                {
                    case Step.Run:
                    {
                        if (!brute.Alive) { Release(); return false; }
                        Vector3 face = Flat(p - brute.Position);
                        brute.Hold(face);
                        // 冲到大块头身边一跃踩上肩（实测挤在尸群里走不到身后的精确站位，冲刺者在 3 米外来回被挤）。
                        if (FlatDistance(jumper.Position, brute.Position) <= ZombieModeHordeTuning.VaultHopDistance)
                        {
                            hop = new ZombieModeHordeArc(jumper.Position, brute.Position + Vector3.up * 1.2f, 0.8f, now, ZombieModeHordeTuning.VaultHopSeconds);
                            step = Step.Hop;
                            stepAt = now;
                            jumper.Flying = true;
                            ZombieModeHordeFx.Bark(jumper.Character);
                            ZombieModeHordeFx.Cue(brute.Position, 1.4f);
                            ModBehaviour.DevLog("[ZombieMode] 组合技: 踩肩扑击");
                            return true;
                        }
                        // 1.5 秒还没冲到身边（被墙、尸群挡住）就不起跳：硬摆上肩会瞬移好几米。
                        if (now - stepAt > 1.5f)
                        {
                            Release();
                            return false;
                        }
                        jumper.DriveTo(brute.Position, jumper.RunSpeed * 1.2f, dt, brute.Position - jumper.Position);
                        return true;
                    }
                    case Step.Hop:
                    {
                        if (!brute.Alive) { Release(); return false; }
                        Vector3 face = Flat(p - brute.Position);
                        brute.Hold(face);
                        jumper.PlaceInAir(hop.At(now), face);
                        if (!hop.Done(now)) return true;
                        step = Step.Crouch;
                        stepAt = now;
                        return true;
                    }
                    case Step.Crouch:
                    {
                        if (!brute.Alive) { Release(); return false; }
                        Vector3 face = Flat(p - brute.Position);
                        brute.Hold(face);
                        float t = Mathf.Clamp01((now - stepAt) / ZombieModeHordeTuning.VaultCrouchSeconds);
                        jumper.PlaceInAir(brute.Position + Vector3.up * Mathf.Lerp(1.2f, 0.9f, t), face);
                        if (t < 1f) return true;
                        Vector3 target = Predict(ZombieModeHordeTuning.VaultFlightSeconds, 3f);
                        arc = new ZombieModeHordeArc(jumper.Position, target, 2.5f, now, ZombieModeHordeTuning.VaultFlightSeconds);
                        // 落点先出墨痕（照人体炮弹），扑过来之前看得见往哪躲。
                        ZombieModeHordeFx.LandingMark(target, ZombieModeHordeTuning.VaultHitRadius, ZombieModeHordeTuning.VaultFlightSeconds + 0.15f);
                        step = Step.Fly;
                        stepAt = now;
                        jumper.Flying = true;
                        owner.runtime.Release(brute, 0f);
                        bruteFree = true;
                        ZombieModeHordeFx.Impact(brute.Position, 1.2f);
                        return true;
                    }
                    default:
                    {
                        jumper.PlaceInAir(arc.At(now), arc.Heading);
                        if (!arc.Done(now)) return true;
                        Vector3 at = arc.To;
                        ZombieModeHordeFx.Impact(at, ZombieModeHordeTuning.VaultHitRadius);
                        if (player != null && FlatDistance(p, at) <= ZombieModeHordeTuning.VaultHitRadius)
                        {
                            owner.runtime.HitPlayer(jumper.Character, at, ZombieModeHordeTuning.VaultFraction, 0f,
                                ZombieModeHordeTuning.VaultSlowSeconds, ZombieModeHordeTuning.VaultSlowPercent, BestiaryHitTier.Medium);
                        }
                        jumper.Flying = false;
                        owner.runtime.Release(jumper, 0.3f);
                        return false;
                    }
                }
            }

            internal override void Release()
            {
                if (!bruteFree) owner.runtime.Release(brute, 0f);
                bruteFree = true;
                jumper.Flying = false;
                owner.runtime.Release(jumper, 0f);
            }
        }

        // ==================================================================
        // 点火连爆
        // ==================================================================

        private sealed class Ignite : Act
        {
            private sealed class Fuse
            {
                internal ZombieModeHordeMember Member;
                internal Vector3 LastPosition;
                internal float BlowAt;
                internal bool Gone;
                internal GameObject Glow;
            }

            private readonly ZombieModeHordeCombos owner;
            private readonly ZombieModeHordeMember spitter;
            private readonly List<Fuse> fuses = new List<Fuse>();
            private readonly float litAt;
            private readonly float chargeEnd;
            private bool spitterFree;
            private float nextEmber;

            internal Ignite(ZombieModeHordeCombos owner, ZombieModeHordeMember spitter, List<ZombieModeHordeMember> members, float now)
            {
                this.owner = owner;
                this.spitter = spitter;
                litAt = now + ZombieModeHordeTuning.IgniteSpitSeconds;
                chargeEnd = litAt + ZombieModeHordeTuning.IgniteChargeSeconds;
                ZombieModeHordeFx.Bark(spitter.Character);
                ZombieModeHordeFx.Cue(spitter.Position, 1.4f);
                ModBehaviour.DevLog("[ZombieMode] 组合技: 点火连爆");
                for (int i = 0; i < members.Count; i++)
                {
                    fuses.Add(new Fuse { Member = members[i], LastPosition = members[i].Position });
                    ZombieModeHordeFx.Streak(spitter.Position, members[i].Position, ZombieModeHordeFx.Rust, ZombieModeHordeTuning.IgniteSpitSeconds);
                }
            }

            internal override bool Tick(float dt, float now)
            {
                CharacterMainControl player = CharacterMainControl.Main;
                Vector3 p = player != null ? player.transform.position : spitter.Position;
                if (!spitterFree)
                {
                    if (spitter.Alive) spitter.Hold(fuses.Count > 0 ? fuses[0].Member.Position - spitter.Position : Vector3.zero);
                    if (now >= litAt || !spitter.Alive)
                    {
                        owner.runtime.Release(spitter, 0f);
                        spitterFree = true;
                    }
                }
                bool embers = now >= nextEmber;
                if (embers) nextEmber = now + 0.3f;
                int live = 0;
                for (int i = 0; i < fuses.Count; i++)
                {
                    Fuse f = fuses[i];
                    if (f.Gone) continue;
                    if (!f.Member.Alive)
                    {
                        // 玩家把点着的打死了：原地炸开，专伤丧尸（×2），旁边点着的接连引爆。
                        f.Gone = true;
                        Douse(f);
                        owner.runtime.Forget(f.Member);
                        if (now >= litAt && f.Member.Marker != null && f.Member.Marker.DeathSettled)
                        {
                            Blast(f.LastPosition, true, null);
                            Chain(f.LastPosition, now);
                        }
                        continue;
                    }
                    f.LastPosition = f.Member.Position;
                    live++;
                    if (now < litAt)
                    {
                        f.Member.Hold(p - f.Member.Position);
                        continue;
                    }
                    // 点着了：身上一团红光，边跑边掉火星、地上留焦痕。
                    if (f.Glow == null) f.Glow = ZombieModeHordeFx.IgniteGlow(f.Member.Character != null ? f.Member.Character.transform : null);
                    if (embers)
                    {
                        ZombieModeHordeFx.Embers(f.LastPosition);
                        ZombieModeHordeFx.Scorch(f.LastPosition);
                    }
                    bool blow = (f.BlowAt > 0f && now >= f.BlowAt) || now >= chargeEnd ||
                                (player != null && FlatDistance(p, f.LastPosition) <= 1.5f);
                    if (blow)
                    {
                        f.Gone = true;
                        Douse(f);
                        owner.runtime.Forget(f.Member);
                        Blast(f.LastPosition, false, f.Member.Character);
                        owner.runtime.Host.HordeKillSelf(f.Member.Character, f.LastPosition);
                        Chain(f.LastPosition, now);
                        continue;
                    }
                    f.Member.DriveTo(p, f.Member.RunSpeed * ZombieModeHordeTuning.IgniteSpeedMultiplier, dt, p - f.Member.Position);
                }
                return live > 0 || !spitterFree;
            }

            private void Chain(Vector3 at, float now)
            {
                for (int i = 0; i < fuses.Count; i++)
                {
                    Fuse f = fuses[i];
                    if (f.Gone || f.BlowAt > 0f) continue;
                    if (FlatDistance(f.LastPosition, at) > ZombieModeHordeTuning.IgniteBlastRadius) continue;
                    f.BlowAt = now + ZombieModeHordeTuning.IgniteChainDelaySeconds;
                }
            }

            /// <summary>byPlayer：玩家打死的，炸丧尸不炸主角（来源记主角）；否则自爆者撞上来，炸主角。</summary>
            private void Blast(Vector3 at, bool byPlayer, CharacterMainControl source)
            {
                ZombieModeHordeFx.Burst(at, ZombieModeHordeTuning.IgniteBlastRadius * 0.6f);
                if (byPlayer)
                {
                    CharacterMainControl main = CharacterMainControl.Main;
                    if (main != null)
                    {
                        owner.runtime.Host.HordeExplosion(main, at, ZombieModeHordeTuning.IgniteBlastRadius,
                            ZombieModeTuning.ExploderDeathDamage * ZombieModeHordeTuning.IgniteZombieDamageMultiplier);
                    }
                    return;
                }
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null || player.Health == null) return;
                if (FlatDistance(player.transform.position, at) > ZombieModeHordeTuning.IgniteBlastRadius) return;
                owner.runtime.HitPlayer(source, at, ZombieModeHordeTuning.IgniteFraction, 2f, 0f, 0f, BestiaryHitTier.Heavy);
            }

            private static void Douse(Fuse f)
            {
                if (f.Glow != null) Object.Destroy(f.Glow);
                f.Glow = null;
            }

            internal override void Release()
            {
                if (!spitterFree) owner.runtime.Release(spitter, 0f);
                spitterFree = true;
                for (int i = 0; i < fuses.Count; i++)
                {
                    Douse(fuses[i]);
                    if (fuses[i].Gone) continue;
                    fuses[i].Gone = true;
                    owner.runtime.Release(fuses[i].Member, 0f);
                }
            }
        }

        // ==================================================================
        // 合围收网
        // ==================================================================

        private sealed class Encircle : Act
        {
            private readonly ZombieModeHordeCombos owner;
            private readonly ZombieModeHordeMember commander;
            private readonly List<ZombieModeHordeMember> pack;
            private readonly Vector3 front;
            private readonly float start;
            private readonly ZombieModeHordeRing ring;
            private readonly Dictionary<int, float> goals = new Dictionary<int, float>();
            private bool commanderFree;
            private bool closing;

            internal Encircle(ZombieModeHordeCombos owner, ZombieModeHordeMember commander, List<ZombieModeHordeMember> pack, CharacterMainControl player, float now)
            {
                this.owner = owner;
                this.commander = commander;
                this.pack = pack;
                start = now;
                // 「正前」取丧尸压过来的那一侧（玩家一般正对着尸群开枪，多数时候就是玩家正前）：
                // 实测按玩家朝向分组时尸群全在一侧，3 秒绕不到位，还会从主角身边直穿过去。
                Vector3 p = player.transform.position;
                Vector3 bearing = Vector3.zero;
                for (int i = 0; i < pack.Count; i++)
                {
                    Vector3 d = Flat(pack[i].Position - p);
                    if (d.sqrMagnitude > 0.01f) bearing += d.normalized;
                }
                Vector3 f = bearing.sqrMagnitude > 0.01f ? bearing : Flat(player.transform.forward);
                front = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                AssignGroups(p);
                ZombieModeHordeFx.Bark(commander.Character);
                ZombieModeHordeFx.Cue(commander.Position, 2f);
                ModBehaviour.DevLog("[ZombieMode] 组合技: 合围收网");
                ZombieModeHordeFx.Drum(commander.Position);
                ring = new ZombieModeHordeRing(player.transform.position, ZombieModeHordeTuning.EncircleRingRadius);
                owner.runtime.Track(ring.Root);
            }

            internal override bool Tick(float dt, float now)
            {
                CharacterMainControl player = CharacterMainControl.Main;
                float t = now - start;
                if (player == null || t >= ZombieModeHordeTuning.EncircleSeconds)
                {
                    Finish(0f);
                    return false;
                }
                Vector3 p = player.transform.position;
                if (!commanderFree)
                {
                    if (commander.Alive) commander.Hold(p - commander.Position);
                    if (t >= 0.8f || !commander.Alive)
                    {
                        owner.runtime.Release(commander, 0f);
                        commanderFree = true;
                    }
                }
                else if (!commander.Alive)
                {
                    // 指挥官死了：包围瓦解，丧尸迟疑 1 秒。
                    ZombieModeHordeFx.Bell(p);
                    Finish(ZombieModeHordeTuning.EncircleFalterSeconds);
                    return false;
                }

                float k = Mathf.Clamp01(t / ZombieModeHordeTuning.EncircleSeconds);
                float radius = Mathf.Lerp(ZombieModeHordeTuning.EncircleRingRadius, 3f, k * k * (3f - 2f * k));
                ring.Set(p, radius, Mathf.Clamp01(t * 3f));
                int placed = 0;
                for (int i = pack.Count - 1; i >= 0; i--)
                {
                    ZombieModeHordeMember m = pack[i];
                    if (!m.Alive)
                    {
                        owner.runtime.Forget(m);
                        pack.RemoveAt(i);
                        continue;
                    }
                    float speed = m.RunSpeed * ZombieModeHordeTuning.EncircleSpeedMultiplier;
                    if (!closing)
                    {
                        // 绕位：每步最多往目标方位转 50°，沿主角外圈绕过去。
                        float goal;
                        if (!goals.TryGetValue(m.InstanceId, out goal)) goal = 0f;
                        Vector3 rel = Flat(m.Position - p);
                        float angle = rel.sqrMagnitude > 0.01f ? Vector3.SignedAngle(front, rel, Vector3.up) : goal;
                        float delta = Mathf.DeltaAngle(angle, goal);
                        if (Mathf.Abs(delta) <= 20f && Mathf.Abs(rel.magnitude - ZombieModeHordeTuning.EncircleFlankRadius) <= 2.5f) placed++;
                        float step = Mathf.Clamp(delta, -ZombieModeHordeTuning.EncircleFlankStepDegrees, ZombieModeHordeTuning.EncircleFlankStepDegrees);
                        Vector3 dir = Quaternion.Euler(0f, angle + step, 0f) * front;
                        m.DriveTo(p + dir * ZombieModeHordeTuning.EncircleFlankRadius, speed, dt, p - m.Position);
                        continue;
                    }
                    // 收网：贴到身边就放回去咬人。
                    if (FlatDistance(m.Position, p) <= 2f)
                    {
                        owner.runtime.Release(m, 0f);
                        pack.RemoveAt(i);
                        continue;
                    }
                    m.DriveTo(p, speed, dt, p - m.Position);
                }
                // 满 3 秒且七成到位就一起收网；绕不过去的最多拖到 5 秒。
                if (!closing && t >= ZombieModeHordeTuning.EncircleFlankSeconds &&
                    (placed * 10 >= pack.Count * 7 || t >= ZombieModeHordeTuning.EncircleFlankMaxSeconds))
                {
                    closing = true;
                }
                return true;
            }

            /// <summary>按相对「正前」的方位排序后三等分：偏左的一组去左后、中间的留正前、偏右的去右后，谁都不用横穿。</summary>
            private void AssignGroups(Vector3 p)
            {
                int n = pack.Count;
                if (n == 0) return;
                List<KeyValuePair<float, int>> order = new List<KeyValuePair<float, int>>(n);
                for (int i = 0; i < n; i++)
                {
                    Vector3 rel = Flat(pack[i].Position - p);
                    float angle = rel.sqrMagnitude > 0.01f ? Vector3.SignedAngle(front, rel, Vector3.up) : 0f;
                    order.Add(new KeyValuePair<float, int>(angle, i));
                }
                order.Sort((a, b) => a.Key.CompareTo(b.Key));
                for (int k = 0; k < n; k++)
                {
                    int group = k * 3 / n;
                    float yaw = group == 0 ? -135f : group == 1 ? 0f : 135f;
                    // 同组里左右错开一点，别叠成一串。
                    goals[pack[order[k].Value].InstanceId] = yaw + (k % 4 - 1.5f) * 9f;
                }
            }

            private void Finish(float falter)
            {
                if (!commanderFree) owner.runtime.Release(commander, 0f);
                commanderFree = true;
                for (int i = 0; i < pack.Count; i++) owner.runtime.Release(pack[i], falter);
                pack.Clear();
                ring.Retire();
            }

            internal override void Release()
            {
                Finish(0f);
            }
        }
    }
}
