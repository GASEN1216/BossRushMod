// ============================================================================
// ZombieModeHordeMountain.cs - 尸山：丧尸一层压一层堆成小山，山主坐在顶上扔丧尸、吐毒；底座打空就塌一层，最后雪崩
// ============================================================================
// 假体路线（定稿 §8）：上层高过子弹平面，真身做不到。成型时到场的丧尸悄悄收走，每只留一具外形复制品堆成三层（14:10:5，
//   ZombieModeHordeRules.SplitMountain）加顶上一只大的山主；受击只有底座一圈（竖胶囊受击面），上层纯表现。
// 坍塌（§4.2）：当前底层吃满「这一层只数 × 每只的血 × 0.7」就塌：冲击环 + 重档震屏，掉下来的三分之一甩出去变真丧尸冲出，
//   其余化开；上一层落下来成新底层。塌到只剩顶层时山主落地 → 雪崩。巨坦砸地落在山脚也会让它当场塌一层。
// 山主：每 3 秒从顶上往主角扔一只（落点先出墨痕，落地 2.5 米内最大生命 25% + 击倒 0.6 秒，扔下来的爬起来接着追），
//   每 8 秒朝主角脚下吐一团毒云（瘟疫者那团）。
// 雪崩：山主落地，或存在满 45 秒：扇形墨痕预警 1.2 秒（60°、12 米），剩下的全部朝主角扇形滑冲，扇内最大生命 50% + 击倒；
//   滑出去的都变真丧尸。山主落地引发的雪崩算击溃（给奖），拖满 45 秒的不给。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeMountain : ZombieModeHordeFormation
    {
        private static readonly float[] RingRadius = { 2.2f, 1.45f, 0.8f };
        private static readonly float[] RingHeight = { 0.05f, 0.85f, 1.6f };

        private GameObject root;
        private readonly List<ZombieModeHordeCorpse>[] layers =
        {
            new List<ZombieModeHordeCorpse>(), new List<ZombieModeHordeCorpse>(), new List<ZombieModeHordeCorpse>()
        };
        private readonly List<ZombieModeHordeCorpse> flying = new List<ZombieModeHordeCorpse>();
        private readonly List<bool> flyingHurts = new List<bool>();
        private ZombieModeHordeCorpse lord;
        private ZombieModeHordeHitShell hit;
        private int baseLayer;
        private float layerDamage;
        private float layerHealth;
        private float average = 100f;
        private int initial;
        private float nextThrow;
        private float nextSpit;
        private float quakeAt;
        private bool avalanche;
        private float avalancheAt;
        private bool slid;
        private Vector3 fanDir;
        private ZombieModeHordeFan fan;
        private ZombieModeHordeEndReason avalancheReason;

        internal ZombieModeHordeMountain(ZombieModeHordeRuntime runtime, Vector3 center, int planned, ZombieModeBossInstance boss)
            : base(runtime, ZombieModeHordeKind.Mountain, center, planned, boss)
        {
        }

        internal override float Health01
        {
            get
            {
                if (initial <= 0) return 0f;
                int left = 0;
                for (int i = baseLayer; i < layers.Length; i++) left += layers[i].Count;
                return Mathf.Clamp01(left / (float)initial);
            }
        }

        protected override float FormedRadius { get { return ZombieModeHordeTuning.MountainFlatRadius * 0.7f; } }

        protected override void OnFormed(float now)
        {
            root = new GameObject("ZombieMode_HordeMountain");
            root.transform.position = Center;
            Runtime.Track(root);

            // 最壮的一只当山主（取血最多的），其余按 14:10:5 分层。
            int lordIndex = 0;
            float most = -1f;
            float sum = 0f;
            for (int i = 0; i < Members.Count; i++)
            {
                CharacterMainControl c = Members[i].Character;
                float h = c != null && c.Health != null ? c.Health.MaxHealth : 100f;
                sum += h;
                if (h > most) { most = h; lordIndex = i; }
            }
            average = Members.Count > 0 ? sum / Members.Count : 100f;
            int bottom, middle, top;
            ZombieModeHordeRules.SplitMountain(Members.Count, out bottom, out middle, out top);
            int cursor = 0;
            for (int i = 0; i < Members.Count; i++)
            {
                ZombieModeHordeMember m = Members[i];
                ZombieModeHordeCorpse corpse = ZombieModeHordeCorpse.CloneFrom(m.Character, root.transform);
                if (corpse != null)
                {
                    if (i == lordIndex)
                    {
                        corpse.Elite = true;
                        corpse.Root.localScale = Vector3.one * 1.3f;
                        lord = corpse;
                    }
                    else
                    {
                        int layer = cursor < bottom ? 0 : cursor < bottom + middle ? 1 : 2;
                        layers[layer].Add(corpse);
                        cursor++;
                    }
                }
                Runtime.Host.HordeAbsorb(m.Marker);
                Runtime.Forget(m);
            }
            Members.Clear();
            for (int l = 0; l < layers.Length; l++) initial += layers[l].Count;
            for (int l = 0; l < layers.Length; l++) LayOut(l, true);
            PlaceLord(true, 0f);
            layerHealth = LayerHealth(0);
            hit = ZombieModeHordeHitShell.Capsule(root.transform, "Hit", RingRadius[0] + 0.45f, 2.2f, new Vector3(0f, 1.1f, 0f), (d, info) => layerDamage += d);
            nextThrow = now + 1.5f;
            nextSpit = now + 4f;
        }

        private float LayerHealth(int layer)
        {
            int count = layer < layers.Length ? layers[layer].Count : 0;
            return Mathf.Max(30f, count * average * ZombieModeHordeTuning.MountainLayerHealthFraction);
        }

        /// <summary>第 layer 层按它现在离地第几层摆成一圈：身子靠向山心、乱蹬。</summary>
        private void LayOut(int layer, bool snap)
        {
            List<ZombieModeHordeCorpse> list = layers[layer];
            int v = Mathf.Clamp(layer - baseLayer, 0, RingRadius.Length - 1);
            float r = RingRadius[v];
            float y = RingHeight[v];
            for (int i = 0; i < list.Count; i++)
            {
                ZombieModeHordeCorpse c = list[i];
                float a = (i + 0.5f * layer) / Mathf.Max(1, list.Count) * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float jitter = Mathf.Sin(c.Phase * 3f) * 0.18f;
                c.Slot = outward * (r + jitter) + Vector3.up * (y + Mathf.Abs(jitter) * 0.5f);
                if (snap)
                {
                    float pitch = v == 0 ? -55f : -30f;
                    c.SlotRotation = Quaternion.LookRotation(-outward, Vector3.up) * Quaternion.Euler(pitch + c.Phase * 4f, c.Phase * 7f - 20f, c.Phase * 9f - 25f);
                    c.Root.localPosition = c.Slot;
                    c.Root.localRotation = c.SlotRotation;
                }
            }
        }

        private Vector3 LordSlot()
        {
            int top = layers.Length - 1;
            while (top > baseLayer && layers[top].Count == 0) top--;
            int v = Mathf.Clamp(top - baseLayer, 0, RingHeight.Length - 1);
            return Vector3.up * (RingHeight[v] + 0.85f);
        }

        private void PlaceLord(bool snap, float dt)
        {
            if (lord == null || lord.Root == null) return;
            Vector3 slot = LordSlot();
            lord.Root.localPosition = snap ? slot : Vector3.MoveTowards(lord.Root.localPosition, slot, 3f * dt);
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null)
            {
                Vector3 face = Flat(player.transform.position - Center);
                if (face.sqrMagnitude > 0.01f) lord.Root.rotation = Quaternion.Slerp(lord.Root.rotation, Quaternion.LookRotation(face), 0.15f);
            }
        }

        internal void QueueQuake(Vector3 origin, float radius, float at)
        {
            if (avalanche) return;
            if (FlatDistance(origin, Center) > radius + RingRadius[0] + 1f) return;
            quakeAt = at;
        }

        protected override void TickActive(float dt, float now)
        {
            TickFlying(now);
            if (avalanche)
            {
                TickAvalanche(now);
                return;
            }
            if (now - FormedAt >= ZombieModeHordeTuning.MountainLifetimeSeconds)
            {
                BeginAvalanche(ZombieModeHordeEndReason.TimedOut, now);
                return;
            }
            if (quakeAt > 0f && now >= quakeAt)
            {
                quakeAt = 0f;
                Collapse(now);
                if (avalanche) return;
            }
            if (layerDamage >= layerHealth)
            {
                Collapse(now);
                if (avalanche) return;
            }

            // 上层落下来的那一下：慢慢挪到新位置。
            float step = 4f * dt;
            for (int l = baseLayer; l < layers.Length; l++)
            {
                List<ZombieModeHordeCorpse> list = layers[l];
                for (int i = 0; i < list.Count; i++)
                {
                    ZombieModeHordeCorpse c = list[i];
                    if (c.Root != null) c.Root.localPosition = Vector3.MoveTowards(c.Root.localPosition, c.Slot, step);
                }
            }
            PlaceLord(false, dt);

            CharacterMainControl player;
            Vector3 p;
            if (!TryPlayer(out player, out p)) return;
            if (now >= nextThrow)
            {
                nextThrow = now + ZombieModeHordeTuning.MountainThrowEverySeconds;
                ThrowOne(player, p, now);
            }
            if (now >= nextSpit)
            {
                nextSpit = now + ZombieModeHordeTuning.MountainSpitEverySeconds;
                Runtime.Host.HordeSpitCloud(null, p);
                ZombieModeHordeFx.Streak(LordWorld(), p, ZombieModeHordeFx.Rust, 0.6f);
            }
        }

        private Vector3 LordWorld()
        {
            return lord != null && lord.Root != null ? lord.Root.position + Vector3.up * 0.6f : Center + Vector3.up * 2.5f;
        }

        // ---------------- 坍塌 ----------------

        private void Collapse(float now)
        {
            if (baseLayer >= layers.Length) return;
            List<ZombieModeHordeCorpse> falling = layers[baseLayer];
            int spill = ZombieModeHordeRules.CollapseSpill(falling.Count);
            for (int i = 0; i < falling.Count; i++)
            {
                if (i < spill) Launch(falling[i], RandomAround(2.5f, 5f), 0.9f, 0.55f, 0f, false);
                else falling[i].Destroy();
            }
            falling.Clear();
            ZombieModeHordeFx.Collapse(Center, RingRadius[0] + 1.5f);
            baseLayer++;
            layerDamage = 0f;
            for (int l = baseLayer; l < layers.Length; l++) LayOut(l, false);
            if (baseLayer >= layers.Length - 1)
            {
                // 只剩顶层：山主落地，雪崩。
                BeginAvalanche(ZombieModeHordeEndReason.Defeated, now);
                return;
            }
            layerHealth = LayerHealth(baseLayer);
            if (hit != null && hit.Root != null)
            {
                CapsuleCollider capsule = hit.Root.GetComponent<CapsuleCollider>();
                if (capsule != null) capsule.radius = RingRadius[0] + 0.25f;
            }
        }

        private Vector3 RandomAround(float inner, float outer)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
            return Center + dir * Random.Range(inner, outer);
        }

        // ---------------- 山主扔丧尸 ----------------

        private void ThrowOne(CharacterMainControl player, Vector3 p, float now)
        {
            // 从最上面一层拿；只剩底层时不扔（底层是山的身子）。
            ZombieModeHordeCorpse c = null;
            for (int l = layers.Length - 1; l > baseLayer && c == null; l--)
            {
                List<ZombieModeHordeCorpse> list = layers[l];
                if (list.Count == 0) continue;
                c = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);
            }
            if (c == null) return;
            Vector3 lead = player.Velocity;
            lead.y = 0f;
            Vector3 target = p + lead * ZombieModeHordeTuning.CannonballFlightSeconds;
            if (FlatDistance(target, p) > 4f) target = p + (target - p).normalized * 4f;
            ZombieModeHordeFx.LandingMark(target, ZombieModeHordeTuning.CannonballRadius, ZombieModeHordeTuning.CannonballFlightSeconds + 0.2f);
            Launch(c, target, 3f, ZombieModeHordeTuning.CannonballFlightSeconds, 0f, true);
            ZombieModeHordeFx.Hit(BestiaryHitTier.Light, LordWorld());
        }

        /// <summary>甩出去一具：落到 target（先求可达点），落地刷真丧尸；hurts 为真时落点砸主角（人体炮弹同一套）。</summary>
        private void Launch(ZombieModeHordeCorpse c, Vector3 target, float apex, float seconds, float delay, bool hurts)
        {
            if (c == null || c.Root == null) return;
            Vector3 from = c.Root.position;
            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 anchor = player != null ? player.transform.position : Center;
            Vector3 resolved;
            Vector3 landing = SpawnPositionHelper.TryResolveReachableFrom(target, anchor, 2.5f, 0f, out resolved) ? resolved : target;
            c.Root.SetParent(null, true);
            c.Flight = new ZombieModeHordeArc(from, landing, apex, Runtime.Now + delay, seconds);
            c.Flail(true);
            flying.Add(c);
            flyingHurts.Add(hurts);
        }

        private void TickFlying(float now)
        {
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                ZombieModeHordeCorpse c = flying[i];
                if (c.Root == null)
                {
                    flying.RemoveAt(i);
                    flyingHurts.RemoveAt(i);
                    continue;
                }
                if (now < c.Flight.Start) continue;
                c.Root.position = c.Flight.At(now);
                c.Root.rotation = Quaternion.LookRotation(c.Flight.Heading) * Quaternion.Euler(Mathf.Lerp(-30f, 70f, c.Flight.Progress(now)), 0f, 0f);
                if (!c.Flight.Done(now)) continue;
                bool hurts = flyingHurts[i];
                flying.RemoveAt(i);
                flyingHurts.RemoveAt(i);
                Vector3 at = c.Flight.To;
                c.Destroy();
                ZombieModeHordeFx.Impact(at, hurts ? ZombieModeHordeTuning.CannonballRadius : 1.2f);
                if (hurts)
                {
                    CharacterMainControl player = CharacterMainControl.Main;
                    if (player != null && FlatDistance(player.transform.position, at) <= ZombieModeHordeTuning.CannonballRadius)
                    {
                        Runtime.HitPlayer(null, at, ZombieModeHordeTuning.CannonballFraction, 0f, 0.6f, 90f, BestiaryHitTier.Medium);
                    }
                }
                Runtime.SpawnEjected(at, hurts ? 0.6f : 0.4f, false);
            }
        }

        // ---------------- 雪崩 ----------------

        private void BeginAvalanche(ZombieModeHordeEndReason reason, float now)
        {
            if (avalanche) return;
            avalanche = true;
            avalancheReason = reason;
            avalancheAt = now + ZombieModeHordeTuning.AvalancheWarnSeconds;
            CharacterMainControl player = CharacterMainControl.Main;
            fanDir = player != null ? Flat(player.transform.position - Center) : Vector3.forward;
            if (fanDir.sqrMagnitude < 0.01f) fanDir = Vector3.forward;
            fanDir.Normalize();
            fan = new ZombieModeHordeFan(Center, fanDir, ZombieModeHordeTuning.AvalancheAngleDegrees, ZombieModeHordeTuning.AvalancheReach);
            ZombieModeHordeFx.Drum(Center);
            ZombieModeHordeFx.Shake(BestiaryHitTier.Medium, Center, fanDir);
            if (hit != null) hit.Dispose();
            hit = null;
            if (lord != null)
            {
                lord.Flail(true);
                if (reason == ZombieModeHordeEndReason.Defeated) ZombieModeHordeFx.Impact(Center, 2.5f);
            }
        }

        private void TickAvalanche(float now)
        {
            if (!slid)
            {
                if (fan != null) fan.Set(1f - (avalancheAt - now) / ZombieModeHordeTuning.AvalancheWarnSeconds);
                if (now < avalancheAt) return;
                slid = true;
                if (fan != null) fan.Retire();
                fan = null;
                Slide(now);
                return;
            }
            if (flying.Count == 0) End(avalancheReason, now);
        }

        private void Slide(float now)
        {
            float half = ZombieModeHordeTuning.AvalancheAngleDegrees * 0.5f;
            int n = 0;
            for (int l = baseLayer; l < layers.Length; l++)
            {
                List<ZombieModeHordeCorpse> list = layers[l];
                for (int i = 0; i < list.Count; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, Random.Range(-half, half), 0f) * fanDir;
                    Vector3 target = Center + dir * Random.Range(4f, ZombieModeHordeTuning.AvalancheReach);
                    Launch(list[i], target, 0.35f, Random.Range(0.55f, 0.85f), (n++) * 0.02f, false);
                }
                list.Clear();
            }
            if (lord != null)
            {
                Launch(lord, Center + fanDir * 3f, 0.4f, 0.6f, 0f, false);
                lord = null;
            }
            ZombieModeHordeFx.Collapse(Center, RingRadius[0] + 2f);
            ZombieModeHordeFx.DustWall(Center + fanDir * 4f, ZombieModeHordeTuning.AvalancheReach * 0.6f);
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null)
            {
                Vector3 d = Flat(player.transform.position - Center);
                if (ZombieModeHordeRules.InFan(d.x, d.z, fanDir.x, fanDir.z, ZombieModeHordeTuning.AvalancheAngleDegrees, ZombieModeHordeTuning.AvalancheReach))
                {
                    Runtime.HitPlayer(null, Center, ZombieModeHordeTuning.AvalancheFraction, 3f, 1f, 90f, BestiaryHitTier.Heavy);
                }
            }
        }

        // ---------------- 收尾 ----------------

        protected override void OnEnd(ZombieModeHordeEndReason reason, float now)
        {
            DestroyAll();
        }

        protected override void OnAbort()
        {
            DestroyAll();
        }

        private void DestroyAll()
        {
            if (hit != null) hit.Dispose();
            hit = null;
            if (fan != null) fan.Retire();
            fan = null;
            for (int i = 0; i < flying.Count; i++) flying[i].Destroy();
            flying.Clear();
            flyingHurts.Clear();
            for (int l = 0; l < layers.Length; l++)
            {
                for (int i = 0; i < layers[l].Count; i++) layers[l][i].Destroy();
                layers[l].Clear();
            }
            if (lord != null) lord.Destroy();
            lord = null;
            if (root != null) Object.Destroy(root);
            root = null;
        }
    }
}
