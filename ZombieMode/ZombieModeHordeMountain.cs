// ============================================================================
// ZombieModeHordeMountain.cs - 尸山：丧尸一层压一层堆成小山，山主坐在顶上扔丧尸、吐毒；底座打空就塌一层，最后雪崩
// ============================================================================
// 假体路线（定稿 §8）：上层高过子弹平面，真身做不到。成型时到场的丧尸悄悄收走，每只留一具外形复制品堆成三层（14:10:5，
//   ZombieModeHordeRules.SplitMountain）加顶上一只大的山主；受击只有底座一圈（竖胶囊受击面），上层纯表现。
// 巨型（owner 2026-12-08，占屏八成）：底径 18 米、三段圆台各高 3.3 米，每段一堆烘焙尸体（ZombieModeHordeMass）撑体量，
//   复制品贴在各段表面蹬腿；山主 ×2.6 坐在顶上。成型时往背离主角的方向挪 5 米。山体里有一根 Default 层的挡体，人走不进去。
//   塌一层：底段尸堆在尘浪里散掉，上面两段整块落下来。
// 坍塌（§4.2）：当前底层吃满「这一层只数 × 每只的血 × 0.7」就塌：冲击环 + 重档震屏，掉下来的三分之一甩出去变真丧尸冲出，
//   其余化开；上一层落下来成新底层。塌到只剩顶层时山主落地 → 雪崩。巨坦砸地落在山脚也会让它当场塌一层。
// 山主：每 3 秒从顶上往主角扔一只（落点先出墨痕，落地 2.5 米内最大生命 25% + 击倒 0.6 秒，扔下来的爬起来接着追），
//   每 8 秒朝主角脚下吐一团毒云（瘟疫者那团）。
// 雪崩：山主落地，或存在满 45 秒：扇形墨痕预警 1.2 秒（60°、20 米），剩下的全部朝主角扇形滑冲，扇内最大生命 50% + 击倒；
//   滑出去的都变真丧尸。山主落地引发的雪崩算击溃（给奖），拖满 45 秒的不给。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeMountain : ZombieModeHordeFormation
    {
        /// <summary>四道圈（三段圆台的上下沿）占底半径的比例。</summary>
        private static readonly float[] RimFraction = { 1f, 0.7f, 0.42f, 0.14f };

        private GameObject root;
        private readonly ZombieModeHordeMass[] masses = new ZombieModeHordeMass[3];
        private Collider blocker;
        private float slideStarted;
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

        protected override float FormedRadius { get { return ZombieModeHordeTuning.MountainBaseRadius * 0.8f; } }

        private static float Rim(int i)
        {
            return ZombieModeHordeTuning.MountainBaseRadius * RimFraction[Mathf.Clamp(i, 0, RimFraction.Length - 1)];
        }

        private static float RimHeight(int i)
        {
            return ZombieModeHordeTuning.MountainLayerHeight * i;
        }

        /// <summary>塌了几层，上面的就整体往下落几层。</summary>
        private float Drop { get { return RimHeight(baseLayer); } }

        protected override int PlannedMasses { get { return masses.Length; } }

        /// <summary>第 l 层的尸堆：圆台侧面，三层按 1.2 : 1 : 0.6 分。</summary>
        protected override List<ZombieModeHordeBody> MassBodies(int l, System.Random rng)
        {
            float share = l == 0 ? 1.2f : l == 1 ? 1f : 0.6f;
            List<ZombieModeHordeBody> bodies = new List<ZombieModeHordeBody>();
            ZombieModeHordeShapes.Frustum(bodies, Mathf.RoundToInt(ZombieModeHordeTuning.MountainMassPerLayer * share),
                Rim(l) * 0.95f, RimHeight(l) + 0.4f, Rim(l + 1) * 0.95f, RimHeight(l + 1) + 0.4f, 1.5f, 2.05f, rng);
            return bodies;
        }

        protected override void OnFormed(float now)
        {
            BackOff(ZombieModeHordeTuning.MountainFormBackoff);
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
                        corpse.Root.localScale = Vector3.one * ZombieModeHordeTuning.MountainLordScale;
                        lord = corpse;
                    }
                    else
                    {
                        int layer = cursor < bottom ? 0 : cursor < bottom + middle ? 1 : 2;
                        corpse.Root.localScale = Vector3.one * ZombieModeHordeTuning.GiantCorpseScale;
                        layers[layer].Add(corpse);
                        cursor++;
                    }
                }
                Runtime.Host.HordeAbsorb(m.Marker);
                Runtime.Forget(m);
            }
            Members.Clear();
            for (int l = 0; l < layers.Length; l++) initial += layers[l].Count;
            for (int l = 0; l < masses.Length; l++) masses[l] = TakeMass(l, root.transform, "Layer" + l);
            for (int l = 0; l < layers.Length; l++) LayOut(l, true);
            PlaceLord(true, 0f);
            layerHealth = LayerHealth(0);
            hit = ZombieModeHordeHitShell.Capsule(root.transform, "Hit", Rim(0) + 0.45f, ZombieModeHordeTuning.MountainLayerHeight + 1f,
                new Vector3(0f, (ZombieModeHordeTuning.MountainLayerHeight + 1f) * 0.5f, 0f), (d, info) => layerDamage += d);
            ResizeBlocker();
            nextThrow = now + 1.5f;
            nextSpit = now + 4f;
        }

        /// <summary>挡体跟着当前底层的半径收（比受击面小一圈，子弹先打到受击面）。</summary>
        private void ResizeBlocker()
        {
            float height = RimHeight(layers.Length - baseLayer);
            float radius = Mathf.Max(1f, Rim(baseLayer) - 1.2f);
            if (blocker == null) blocker = ZombieModeHordeBlocker.Capsule(root.transform, "Blocker", radius, height, new Vector3(0f, height * 0.5f, 0f), 1);
            CapsuleCollider capsule = blocker as CapsuleCollider;
            if (capsule == null) return;
            capsule.radius = radius;
            capsule.height = Mathf.Max(height, radius * 2f);
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
        }

        private float LayerHealth(int layer)
        {
            int count = layer < layers.Length ? layers[layer].Count : 0;
            return Mathf.Max(30f, count * average * ZombieModeHordeTuning.MountainLayerHealthFraction);
        }

        /// <summary>第 layer 层的复制品贴在这一段圆台的表面（塌过几层就整体往下落几层）：身子靠向山心、乱蹬。</summary>
        private void LayOut(int layer, bool snap)
        {
            List<ZombieModeHordeCorpse> list = layers[layer];
            int v = Mathf.Clamp(layer - baseLayer, 0, RimFraction.Length - 2);
            for (int i = 0; i < list.Count; i++)
            {
                ZombieModeHordeCorpse c = list[i];
                float a = (i + 0.5f * layer) / Mathf.Max(1, list.Count) * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float t = 0.2f + 0.6f * Mathf.Repeat(i * 0.618f, 1f);
                float r = Mathf.Lerp(Rim(layer), Rim(layer + 1), t);
                float y = Mathf.Lerp(RimHeight(layer), RimHeight(layer + 1), t) - Drop;
                float jitter = Mathf.Sin(c.Phase * 3f) * 0.35f;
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
            return Vector3.up * (RimHeight(layers.Length) - Drop + 0.2f);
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
            if (FlatDistance(origin, Center) > radius + Rim(baseLayer) + 1f) return;
            quakeAt = at;
        }

        protected override void TickActive(float dt, float now)
        {
            TickFlying(now);
            if (!Active) return;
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

            // 上层落下来的那一下：尸堆和复制品一起挪到新高度。
            float step = 5f * dt;
            for (int l = baseLayer; l < masses.Length; l++)
            {
                Transform m = masses[l] != null ? masses[l].Transform : null;
                if (m != null) m.localPosition = Vector3.MoveTowards(m.localPosition, Vector3.down * Drop, step);
            }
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
                ThrowOne(player, p);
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
            return lord != null && lord.Root != null ? lord.Root.position + Vector3.up * 1.6f : Center + Vector3.up * RimHeight(layers.Length);
        }

        // ---------------- 坍塌 ----------------

        private void Collapse(float now)
        {
            if (baseLayer >= layers.Length) return;
            List<ZombieModeHordeCorpse> falling = layers[baseLayer];
            int spill = ZombieModeHordeRules.CollapseSpill(falling.Count);
            float rim = Rim(baseLayer);
            for (int i = 0; i < falling.Count; i++)
            {
                if (i < spill) Launch(falling[i], RandomAround(rim + 0.5f, rim + 3.5f), 1.6f, 0.7f, 0f, false);
                else falling[i].Destroy();
            }
            falling.Clear();
            if (masses[baseLayer] != null) masses[baseLayer].Destroy();
            masses[baseLayer] = null;
            ZombieModeHordeFx.Collapse(Center, rim + 1.5f);
            ZombieModeHordeFx.Debris("chunk_flesh", Center + Vector3.up * 1.5f, 22, rim, 7f);
            ZombieModeHordeFx.Shake(BestiaryHitTier.Heavy, Center, Vector3.down);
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
                if (capsule != null) capsule.radius = Rim(baseLayer) + 0.45f;
            }
            ResizeBlocker();
        }

        private Vector3 RandomAround(float inner, float outer)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
            return Center + dir * Random.Range(inner, outer);
        }

        // ---------------- 山主扔丧尸 ----------------

        private void ThrowOne(CharacterMainControl player, Vector3 p)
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
            Launch(c, target, 2.5f, ZombieModeHordeTuning.CannonballFlightSeconds + 0.2f, 0f, true);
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
            // 预警与伤害共用寻路修正后的落点，避免标记与实际命中区域错开。
            if (hurts) ZombieModeHordeFx.LandingMark(landing, ZombieModeHordeTuning.CannonballRadius, seconds);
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
                        if (!Active) return; // 主角阵亡会同步清空飞行列表。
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
            ZombieModeHordeBlocker.Destroy(blocker);
            blocker = null;
            if (lord != null)
            {
                lord.Flail(true);
                if (reason == ZombieModeHordeEndReason.Defeated) ZombieModeHordeFx.Impact(Center, 4f);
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
            // 尸堆顺着扇形泻下去：往前滑、压扁，0.8 秒后没进尘浪里。
            float k = Mathf.Clamp01((now - slideStarted) / 0.8f);
            bool any = false;
            Vector3 local = root != null ? root.transform.InverseTransformDirection(fanDir) : fanDir;
            for (int l = 0; l < masses.Length; l++)
            {
                ZombieModeHordeMass m = masses[l];
                if (m == null) continue;
                if (k >= 1f || m.Transform == null)
                {
                    m.Destroy();
                    masses[l] = null;
                    continue;
                }
                any = true;
                m.Transform.localPosition = Vector3.down * Mathf.Lerp(Drop, RimHeight(l), k) + local * (ZombieModeHordeTuning.AvalancheReach * 0.45f * k);
                m.Transform.localScale = new Vector3(1f + 0.3f * k, Mathf.Max(0.05f, 1f - k), 1f + 0.3f * k);
            }
            if (flying.Count == 0 && !any) End(avalancheReason, now);
        }

        private void Slide(float now)
        {
            slideStarted = now;
            float half = ZombieModeHordeTuning.AvalancheAngleDegrees * 0.5f;
            int n = 0;
            for (int l = baseLayer; l < layers.Length; l++)
            {
                List<ZombieModeHordeCorpse> list = layers[l];
                for (int i = 0; i < list.Count; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, Random.Range(-half, half), 0f) * fanDir;
                    Vector3 target = Center + dir * Random.Range(Rim(baseLayer) * 0.6f, ZombieModeHordeTuning.AvalancheReach);
                    Launch(list[i], target, 0.35f, Random.Range(0.55f, 0.85f), (n++) * 0.02f, false);
                }
                list.Clear();
            }
            if (lord != null)
            {
                Launch(lord, Center + fanDir * Rim(baseLayer), 1.2f, 0.7f, 0f, false);
                lord = null;
            }
            ZombieModeHordeFx.Collapse(Center, Rim(baseLayer) + 2f);
            ZombieModeHordeFx.DustWall(Center + fanDir * (ZombieModeHordeTuning.AvalancheReach * 0.4f), ZombieModeHordeTuning.AvalancheReach * 0.6f);
            ZombieModeHordeFx.Shake(BestiaryHitTier.Heavy, Center, fanDir);
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null)
            {
                Vector3 d = Flat(player.transform.position - Center);
                if (ZombieModeHordeRules.InFan(d.x, d.z, fanDir.x, fanDir.z, ZombieModeHordeTuning.AvalancheAngleDegrees, ZombieModeHordeTuning.AvalancheReach))
                {
                    Runtime.HitPlayer(null, Center, ZombieModeHordeTuning.AvalancheFraction, 3f, 1f, 90f, BestiaryHitTier.Heavy,
                        ZombieModeHordeTuning.HeavyArmorPiercing);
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
            ZombieModeHordeBlocker.Destroy(blocker);
            blocker = null;
            for (int l = 0; l < masses.Length; l++)
            {
                if (masses[l] != null) masses[l].Destroy();
                masses[l] = null;
            }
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
