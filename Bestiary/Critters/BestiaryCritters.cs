// ============================================================================
// BestiaryCritters.cs - 小动物（P9，计划 6.9、13.1）：轻量物体，不当官方角色造、不进性能上限 BestiaryCeiling
// ============================================================================
// owner：BestiaryRuntimeModule（唯一 owner，§4.15）。本类不是 MonoBehaviour、没有静态状态；模块每秒调 Tick、每帧调 Frame、销毁时 Shutdown。
// 一只小动物 = 一个根物体（挪进玩家当时所在的子场景，子场景卸载时跟着没）+ 身体模型（BestiaryBodyAssets 从 .brcm 拼的模板复制一份）
//   + 一个受击体子物体（官方轻量血量：DamageReceiver.useSimpleHealth + HealthSimpleBase，只认主角的伤害，
//   damageMultiplierIfNotMainCharacter = 0；打空后官方把受击体 SetActive(false)，这里按 activeSelf 读回，不订任何事件）。
// 金色：同一个模型，只用 MaterialPropertyBlock 把主颜色调成鎏金（换材质，不另做模型；名册 1.5）。
// 缺模型：硬失败（[ERROR] 记一次原因，这一只不刷，不拿别的模型顶替；owner 否决降级）。
// 刷：开图后 FirstDelay 秒放第一只、之后每 Interval 秒一只，本趟 4–6 只；刷在玩家此刻所在位置的环带外圈（屏幕外，导航可达），
//   天空岛刷在固定出没点附近（数据表 haunts，P7 写死的岛上出没点；开图时读进来）。
// 行为：不打人。玩家走近 8 m / 跑近 13 m 或挨了打就背着玩家跑（飞的往上飞、飞满几秒就飞走），跑远或跑够就停下；平时在出生点附近闲逛。
// 每帧成本：没有小动物时一次整数判断；有时逐只（≤ 6）判一次受击体；只有正在跑 / 闲逛的才挪位置；50 m 外的不想事（计划 13.1）。
// 打倒：BestiaryDrops.OnCritterDown（生肉，金色另掉金毛团）+ 百兽志击杀记一只（与家族同一口径，不发旗帜）+ 一团烟。
// 冠菌蚓（BestiaryCrownworm.cs）由本类在开图时按 BestiaryCritterRules.CrownwormRolls 掷一次后托管。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Scenes;
using Duckov.Utilities;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryCritterRuntime
    {
        internal const string LogPrefix = "[Bestiary][Critter] ";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color"), MaskTintId = Shader.PropertyToID("_MaskTint");
        /// <summary>金色版的主颜色倍率（鎏金，计划 6.13 色板）。</summary>
        internal static readonly Color GildTint = new Color(1f, 0.78f, 0.34f, 1f);
        private const float GroundProbe = 4f, WallProbe = 1.2f;

        private sealed class Critter
        {
            internal BestiaryCritter Kind;
            internal int Index;
            internal bool Golden, Leased, Fleeing, Wandering, Seen, FlownAway;
            internal GameObject Root, Receiver;
            internal Transform Body;
            internal HealthSimpleBase Health;
            /// <summary>只有联机客机有：本机记的血量。</summary>
            internal BestiaryClientVitality Vitality;
            internal Vector3 Home, Target, FleeDir;
            internal float NextThink, FleeSince, FlownAt, NextWander, Phase, GroundY, Lift;
        }

        private readonly List<Critter> critters = new List<Critter>(BestiaryCritterRules.MaxOnScreen);
        private readonly List<BestiaryCritter> kinds = new List<BestiaryCritter>();
        private readonly List<Vector3> fixedPoints = new List<Vector3>();
        private BestiaryRuntimeModule gate;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly BestiaryCrownworm crownworm = new BestiaryCrownworm();
        private ModBehaviour owner;
        private LevelManager level, rejected;
        private BestiaryBiome biome;
        private int seed, quota, released, attempts;
        private float openedAt;
        private Collider playerCollider;
        private CharacterMainControl colliderOwner;
        private bool warnedPlace, warnedBody;
        /// <summary>草籽饵（PC1，Bestiary/Consumables/）：撒下的位置与截止时刻；30 米内的小动物围着它站。</summary>
        private Vector3 baitAt;
        private float baitUntil;

        // ---- 读数（F3 与全自动验收读回；正式构建也有，开销是几个整数） ----
        internal int Spawned, Downed, Fled, GoldenSpawned, BodyFailures;
        internal int LastDropCount = -1;
        internal bool LastDropGolden;
        internal string LastBodyFailure;

        internal bool Open { get { return level != null; } }
        internal int Alive { get { return critters.Count; } }
        internal int Quota { get { return quota; } }
        internal string BiomeId { get { return biome != null ? biome.Id : null; } }
        internal BestiaryCrownworm Crownworm { get { return crownworm; } }

        internal void Attach(ModBehaviour host, BestiaryRuntimeModule module)
        {
            owner = host;
            gate = module;
        }

        /// <summary>出击判据只有一个入口（BestiaryRuntimeModule.TryGetRaidNow，计划 6.7）：三张 Mod 图按身份认。</summary>
        private bool RaidNow(out CharacterMainControl player, out Scene scene, out string modScene)
        {
            if (gate != null) return gate.RaidNow(out player, out scene, out modScene);
            player = null;
            scene = default(Scene);
            modScene = null;
            return false;
        }

        /// <summary>天空岛的固定出没点：数据表 haunts（P7 写死的岛上出没点，每座玩家走得到的浮岛至少一个）。别的群系清空。</summary>
        private void LoadFixedPoints(BestiaryBiome b)
        {
            fixedPoints.Clear();
            if (b == null || b.Haunts == null) return;
            for (int i = 0; i < b.Haunts.Count; i++) fixedPoints.Add(new Vector3(b.Haunts[i].X, b.Haunts[i].Y, b.Haunts[i].Z));
        }

        /// <summary>每秒一次（BestiaryRuntimeModule.Tick）：开 / 关这一趟、放到期的那一只、托管冠菌蚓。</summary>
        internal void Tick(LevelManager current, bool modeTookMap, float now)
        {
            if (owner == null || current == null) { Close(); return; }
            // 按引用比：上一关的 LevelManager 随场景销毁以后，用 Unity 的 != 去比已经等于 null，这里就永远收不到尾。
            if (!ReferenceEquals(level, null) && !ReferenceEquals(level, current)) Close();
            CharacterMainControl player;
            Scene scene;
            string modScene;
            if (level == null)
            {
                if (ReferenceEquals(rejected, current)) return;
                if (current.IsBaseLevel || !current.IsRaidMap || modeTookMap) { rejected = current; return; }
                // 关卡还没初始化完、主角还没就位时下一秒再看，不记成否决。
                if (!RaidNow(out player, out scene, out modScene)) return;
                if (!OpenFor(current, now, modScene)) { rejected = current; return; }
            }
            Prune(now);
            if (modeTookMap || !RaidNow(out player, out scene, out modScene)) return;
            crownworm.Tick(player, scene, now);
            if (!BestiaryCritterRules.SpawnDue(released, quota, now - openedAt)) return;
            if (!BestiaryCritterRules.Room(critters.Count)) return;
            if (TrySpawnNear(player, scene, now)) released++;
        }

        private bool OpenFor(LevelManager current, float now, string modScene)
        {
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            // 群系取法同刷怪（TryOpenRaid）：官方图按主场景 ID；Mod 图按认出来的身份，而且只认标成非官方的那一条。
            biome = catalog != null ? catalog.BiomeForScene(modScene ?? MultiSceneCore.MainSceneID) : null;
            if (biome == null || biome.Official == (modScene != null)) { biome = null; return false; }
            LoadFixedPoints(biome);
            BestiaryCatalog.CrittersOf(catalog, biome.Id, kinds);
            BestiaryCritter worm = BestiaryCatalog.CritterOf(catalog, BestiaryCatalog.CrownwormId);
            seed = unchecked(Environment.TickCount * 17 + current.GetInstanceID());
            quota = kinds.Count > 0 ? BestiaryCritterRules.Quota(seed) : 0;
            level = current;
            openedAt = now;
            released = 0;
            attempts = 0;
            bool rolls = worm != null && BestiaryCritterRules.CrownwormRolls(StormSurgeState.AfterFlip,
                string.Equals(biome.Id, BestiaryCritterRules.CrownwormBiome, StringComparison.Ordinal), AtNight(), BestiaryCritterRules.CrownwormRoll(seed));
            crownworm.Arm(worm, rolls);
            Debug.Log(LogPrefix + "OPEN biome=" + biome.Id + " kinds=" + kinds.Count + " quota=" + quota + " crownworm=" + rolls
                + " fixedPoints=" + fixedPoints.Count);
            return true;
        }

        /// <summary>出图 / 换关卡 / 模块销毁：撤掉场上的小动物与冠菌蚓，退还模型租约。场景卸载时根物体已经没了，只退租约。</summary>
        internal void Close()
        {
            baitUntil = 0f;
            for (int i = critters.Count - 1; i >= 0; i--) Despawn(critters[i]);
            critters.Clear();
            crownworm.Close();
            if (!ReferenceEquals(level, null)) Debug.Log(LogPrefix + "CLOSE spawned=" + Spawned + " downed=" + Downed + " fled=" + Fled + " golden=" + GoldenSpawned);
            level = null;
            rejected = null;
            biome = null;
            kinds.Clear();
            quota = released = attempts = 0;
            playerCollider = null;
            colliderOwner = null;
        }

        /// <summary>
        /// 切图时（BestiaryRuntimeModule.OnSceneLoaded，和刷怪那一趟同一个时机）：上一关已经拆掉就收尾。子场景加载时关卡还在，不收。
        /// 要赶在读条里收：基地公交站的铃也占一份模型租约，等它先借走再还，租约归不了零，上一张图的模板就整库留在基地里。
        /// </summary>
        internal void CloseIfLevelGone()
        {
            if (!ReferenceEquals(level, null) && level == null) Close();
        }

        internal void Shutdown()
        {
            Close();
            fixedPoints.Clear();
            owner = null;
        }

        #region 放一只

        private bool TrySpawnNear(CharacterMainControl player, Scene scene, float now)
        {
            attempts++;
            int pick = BestiaryCritterRules.PickKind(seed, attempts, kinds.Count);
            if (pick < 0) return false;
            Vector3 position;
            if (!TryPlace(player.transform.position, out position))
            {
                if (!warnedPlace) { warnedPlace = true; ModBehaviour.DevLog(LogPrefix + "这一秒没找到能放小动物的点，下一秒再试 biome=" + biome.Id); }
                return false;
            }
            int index = released;
            return Spawn(kinds[pick], position, scene, BestiaryCritterRules.Golden(seed, index), index, player, now) != null;
        }

        private bool TryPlace(Vector3 at, out Vector3 position)
        {
            position = Vector3.zero;
            bool fixedMode = BestiaryCritterRules.UsesFixedPoints(biome.Id);
            if (fixedMode && fixedPoints.Count == 0) return false;
            float ringMin, ringMax;
            BestiaryCritterRules.Ring(biome.RingMin, biome.RingMax, out ringMin, out ringMax);
            for (int k = 0; k < BestiaryCritterRules.PlaceTries; k++)
            {
                float dx, dz;
                Vector3 resolved;
                if (fixedMode)
                {
                    int p = BestiaryCritterRules.FixedPointPick(seed, attempts, k, fixedPoints.Count, out dx, out dz);
                    // 浮岛之间不一定连通：固定点只贴地，不要求从玩家那里走得到（点位本身由 P7 按走得到写死）。
                    if (!SpawnPositionHelper.TrySnapToGround(fixedPoints[p] + new Vector3(dx, 0f, dz), out resolved, 0.02f)) continue;
                }
                else
                {
                    BestiaryCritterRules.OuterBandOffset(seed, attempts, k, ringMin, ringMax, out dx, out dz);
                    if (!SpawnPositionHelper.TryResolveReachableFrom(at + new Vector3(dx, 0f, dz), at, 2.5f, 0.02f, out resolved)) continue;
                }
                if (TooClose(resolved)) continue;
                position = resolved;
                return true;
            }
            return false;
        }

        private bool TooClose(Vector3 point)
        {
            float min = BestiaryCritterRules.Spacing * BestiaryCritterRules.Spacing;
            for (int i = 0; i < critters.Count; i++)
            {
                GameObject root = critters[i].Root;
                if (root != null && (root.transform.position - point).sqrMagnitude < min) return true;
            }
            return false;
        }

        /// <summary>造一只。缺模型硬失败返回 null（记 [ERROR]，不刷、不换模型）。</summary>
        private Critter Spawn(BestiaryCritter kind, Vector3 position, Scene scene, bool golden, int index, CharacterMainControl player, float now)
        {
            GameObject template;
            try { template = BestiaryBodyAssets.Acquire(kind.Id, BestiaryBodyKind.Bounce); }
            catch (Exception e)
            {
                BodyFailures++;
                LastBodyFailure = kind.Id + ": " + e.Message;
                if (!warnedBody) { warnedBody = true; Debug.LogError(LogPrefix + "[ERROR] 小动物缺模型，这一只不刷（不换模型） " + LastBodyFailure); }
                return null;
            }
            var c = new Critter { Kind = kind, Index = index, Golden = golden, Leased = true, Home = position, Phase = index * 1.7f };
            try
            {
                GameObject root = new GameObject("BossRush_BestiaryCritter_" + kind.Id);
                c.Root = root;
                root.SetActive(false);
                if (scene.IsValid() && scene.isLoaded && root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
                float yaw = (float)(BestiaryCritterRules.Roll01(seed, index * 31 + 5) * 360.0);
                root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
                c.GroundY = position.y;
                GameObject body = UnityEngine.Object.Instantiate(template, root.transform, false);
                body.name = "Body";
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                c.Body = body.transform;
                if (golden) Gild(c.Body);
                c.Receiver = BuildReceiver(root.transform, kind, out c.Health, out c.Vitality);
                root.SetActive(true);
                c.Receiver.SetActive(true);
                if (golden) BestiaryFxCritterGleam.Attach(root.transform, player != null ? player.transform : null);
                IgnorePlayer(c.Receiver, player);
                ModEntityFogVisibility.Attach(root, root.transform);
                c.NextThink = now;
                c.NextWander = now + BestiaryCritterRules.WanderEvery;
                critters.Add(c);
                Spawned++;
                if (golden) GoldenSpawned++;
                ModBehaviour.DevLog(LogPrefix + "放出 " + kind.Id + (golden ? "（金色）" : "") + " 离玩家 "
                    + (player != null ? Vector3.Distance(position, player.transform.position).ToString("0.0") : "?") + " m，第 " + (index + 1) + "/" + quota + " 只");
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning(LogPrefix + "放小动物失败 " + kind.Id + ": " + e.Message);
                Despawn(c);
                return null;
            }
        }

        /// <summary>官方轻量血量的受击体：先停用再挂组件（HealthSimpleBase.Awake 要先有 dmgReceiver），最后由调用方启用。</summary>
        private static GameObject BuildReceiver(Transform parent, BestiaryCritter kind, out HealthSimpleBase health, out BestiaryClientVitality vitality)
        {
            int layer = LayerMask.NameToLayer("DamageReceiver");
            if (layer < 0) throw new InvalidOperationException("damage_receiver_layer_missing");
            GameObject go = new GameObject("Receiver");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            SphereCollider sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = false;
            sphere.radius = Mathf.Max(0.18f, kind.Size * 0.55f);
            sphere.center = new Vector3(0f, Mathf.Max(0.12f, kind.Size * 0.5f), 0f);
            Rigidbody body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            DamageReceiver receiver = go.AddComponent<DamageReceiver>();
            receiver.useSimpleHealth = true;
            if (receiver.OnHurtEvent == null) receiver.OnHurtEvent = new UnityEvent<DamageInfo>();
            if (receiver.OnDeadEvent == null) receiver.OnDeadEvent = new UnityEvent<DamageInfo>();
            health = BestiaryClientVitality.HealthHost(go).AddComponent<HealthSimpleBase>();
            health.team = Teams.wolf;
            health.maxHealthValue = kind.Health;
            // 只认主角：怪打怪、环境伤害对小动物是 0（被打到也不掉血，不会被别的怪打死）。
            health.damageMultiplierIfNotMainCharacter = 0f;
            health.dmgReceiver = receiver;
            receiver.simpleHealth = health;
            // 联机客机：官方这份血量会被联机模组拦下，另挂一份本机的（BestiaryCrownworm.cs 文件尾）；单机与房主为 null。
            vitality = BestiaryClientVitality.Attach(go, receiver, kind.Health);
            return go;
        }

        /// <summary>不把主角顶开（官方弹道扫掠照样打得到；必须在启用之后调，碰撞体禁用再启用会清掉逐对状态）。</summary>
        private void IgnorePlayer(GameObject receiver, CharacterMainControl player)
        {
            if (receiver == null || player == null) return;
            try
            {
                if (!ReferenceEquals(colliderOwner, player) || playerCollider == null)
                {
                    colliderOwner = player;
                    playerCollider = player.GetComponent<Collider>();
                }
                Collider own = receiver.GetComponent<Collider>();
                if (own != null && playerCollider != null) Physics.IgnoreCollision(own, playerCollider, true);
            }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "屏蔽主角接触失败: " + e.Message); }
        }

        /// <summary>金色：同一个模型，主颜色乘鎏金（MaterialPropertyBlock，不改共享材质）。</summary>
        private void Gild(Transform body)
        {
            if (body == null || body.childCount == 0) return;
            Renderer r = body.GetChild(0).GetComponent<Renderer>();
            Material m = r != null ? r.sharedMaterial : null;
            if (m == null) return;
            int id = m.HasProperty(BaseColorId) ? BaseColorId : m.HasProperty(ColorId) ? ColorId : MaskTintId;
            Color baseColor = m.HasProperty(id) ? m.GetColor(id) : Color.white;
            r.GetPropertyBlock(block);
            block.SetColor(id, new Color(baseColor.r * GildTint.r, baseColor.g * GildTint.g, baseColor.b * GildTint.b, baseColor.a));
            r.SetPropertyBlock(block);
            block.Clear();
        }

        #endregion

        #region 每帧

        /// <summary>每帧（BestiaryRuntimeModule.OnUpdate）。没有小动物、也没有冠菌蚓时一次判断就返回。</summary>
        internal void Frame(float now, float dt)
        {
            if (level == null) return;
            crownworm.Frame(now, dt);
            if (critters.Count == 0) return;
            CharacterMainControl player = CharacterMainControl.Main;
            for (int i = critters.Count - 1; i >= 0; i--)
            {
                Critter c = critters[i];
                if (c.Root == null) { DropLease(c); critters.RemoveAt(i); continue; }
                if (c.Receiver == null || !c.Receiver.activeSelf) { Down(c); critters.RemoveAt(i); continue; }
                if (now >= c.NextThink) Think(c, player, now);
                if (c.Fleeing || c.Wandering) Move(c, dt, now);
            }
        }

        private void Think(Critter c, CharacterMainControl player, float now)
        {
            Vector3 at = c.Root.transform.position;
            if (player == null) { c.NextThink = now + 1f; return; }
            Vector3 delta = at - player.transform.position;
            delta.y = 0f;
            float distSqr = delta.sqrMagnitude;
            if (!BestiaryCritterRules.Awake(distSqr))
            {
                // 50 m 外不想事、不动（计划 13.1）；一秒后再看一眼远近。
                c.Fleeing = c.Wandering = false;
                c.NextThink = now + 1f;
                return;
            }
            c.NextThink = now + BestiaryCritterRules.ThinkSeconds;
            if (!c.Seen && distSqr <= BestiaryCritterRules.SeenRadius * BestiaryCritterRules.SeenRadius)
            {
                c.Seen = true;
                BestiaryLedger.MarkCritterSeen(c.Kind.Id);
            }
            bool hurt = (c.Health != null && c.Health.HealthValue < c.Kind.Health - 0.01f) || (c.Vitality != null && c.Vitality.Wounded);
            if (c.Fleeing)
            {
                if (BestiaryCritterRules.FleeDone(distSqr, now - c.FleeSince))
                {
                    if (c.Kind.Move == BestiaryCritterMove.Fly) { if (!c.FlownAway) { c.FlownAway = true; c.FlownAt = now; } return; }
                    c.Fleeing = false;
                    c.Home = at;
                    c.NextWander = now + BestiaryCritterRules.WanderEvery;
                    return;
                }
                Steer(c, delta);
                return;
            }
            if (BestiaryCritterRules.ShouldFlee(distSqr, player.Running, hurt))
            {
                c.Fleeing = true;
                c.Wandering = false;
                c.FleeSince = now;
                c.FleeDir = distSqr > 0.01f ? delta.normalized : c.Root.transform.forward;
                Fled++;
                BestiaryAbilityFx.CritterStartle(at, c.FleeDir, c.Golden);
                Steer(c, delta);
                return;
            }
            if (BaitPulls(c, at, now)) return;
            if (!c.Wandering && now >= c.NextWander)
            {
                float a = (float)(BestiaryCritterRules.Roll01(seed, c.Index * 131 + (int)now) * Math.PI * 2.0);
                float r = BestiaryCritterRules.WanderRadius * (0.4f + 0.6f * (float)BestiaryCritterRules.Roll01(seed, c.Index * 17 + (int)(now * 3f)));
                c.Target = c.Home + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                c.Wandering = true;
            }
            if (c.Wandering) SnapGround(c);
        }

        /// <summary>草籽饵（PC1）：从现在到 until，30 米内的小动物围着 at 站（不逃的时候）。</summary>
        internal void Gather(Vector3 at, float until)
        {
            baitAt = at;
            baitUntil = until;
        }

        /// <summary>饵还在、离饵 30 米内（BestiaryConsumableRules.BaitGathers）：出生点挪到饵边上按序号错开的一点，走过去。玩家走近照样惊跑（先判逃跑）。</summary>
        private bool BaitPulls(Critter c, Vector3 at, float now)
        {
            if (!(now < baitUntil)) return false;
            Vector3 d = at - baitAt;
            d.y = 0f;
            if (!BestiaryConsumableRules.BaitGathers(d.sqrMagnitude)) return false;
            float dx, dz;
            BestiaryConsumableRules.BaitSpot(c.Index, out dx, out dz);
            c.Home = new Vector3(baitAt.x + dx, baitAt.y, baitAt.z + dz);
            c.NextWander = now + BestiaryCritterRules.WanderEvery;
            if (!c.Wandering)
            {
                c.Target = c.Home;
                c.Wandering = true;
            }
            SnapGround(c);
            return true;
        }

        /// <summary>逃跑方向：背着玩家，前面有墙就偏 60°（左右按序号错开）；顺便贴一次地。</summary>
        private void Steer(Critter c, Vector3 awayFromPlayer)
        {
            Vector3 dir = awayFromPlayer.sqrMagnitude > 0.01f ? awayFromPlayer.normalized : c.FleeDir;
            c.FleeDir = Vector3.Slerp(c.FleeDir, dir, 0.5f);
            if (c.Kind.Move != BestiaryCritterMove.Fly)
            {
                Vector3 from = c.Root.transform.position + Vector3.up * 0.3f;
                if (Physics.Raycast(from, c.FleeDir, WallProbe + c.Kind.Speed * BestiaryCritterRules.ThinkSeconds, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore))
                    c.FleeDir = Quaternion.Euler(0f, (c.Index & 1) == 0 ? 60f : -60f, 0f) * c.FleeDir;
                SnapGround(c);
            }
        }

        private void SnapGround(Critter c)
        {
            RaycastHit hit;
            Vector3 at = c.Root.transform.position;
            if (Physics.Raycast(new Vector3(at.x, c.GroundY + GroundProbe * 0.5f, at.z), Vector3.down, out hit, GroundProbe, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore))
                c.GroundY = hit.point.y;
        }

        private void Move(Critter c, float dt, float now)
        {
            Transform t = c.Root.transform;
            Vector3 at = t.position;
            Vector3 dir;
            float speed;
            if (c.Fleeing)
            {
                dir = c.FleeDir;
                speed = c.Kind.Speed;
                if (c.Kind.Move == BestiaryCritterMove.Fly) c.Lift = Mathf.Min(BestiaryCritterRules.FlyHeight, c.Lift + speed * 0.6f * dt);
                if (c.FlownAway) { t.position = at + (dir + Vector3.up) * speed * dt; return; }
            }
            else
            {
                Vector3 to = c.Target - at;
                to.y = 0f;
                if (to.sqrMagnitude < 0.04f) { c.Wandering = false; c.NextWander = now + BestiaryCritterRules.WanderEvery; return; }
                dir = to.normalized;
                speed = c.Kind.Speed * BestiaryCritterRules.WanderSpeedFactor;
            }
            c.Phase += dt * speed * 2.2f;
            Vector3 next = at + dir * speed * dt;
            float bob = 0f;
            switch (c.Kind.Move)
            {
                case BestiaryCritterMove.Hop: bob = Mathf.Abs(Mathf.Sin(c.Phase * 2.4f)) * Mathf.Max(0.12f, c.Kind.Size * 0.6f); break;
                case BestiaryCritterMove.Run: bob = Mathf.Abs(Mathf.Sin(c.Phase * 5f)) * c.Kind.Size * 0.06f; break;
                case BestiaryCritterMove.Fly: bob = c.Lift + Mathf.Sin(c.Phase * 6f) * 0.05f; break;
            }
            next.y = Mathf.Lerp(at.y, c.GroundY, Mathf.Clamp01(dt * 10f));
            t.position = next;
            if (dir.sqrMagnitude > 0.01f) t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(dt * 12f));
            if (c.Body != null)
            {
                float wobble = c.Kind.Move == BestiaryCritterMove.Crawl ? Mathf.Sin(c.Phase * 4f) * 6f : 0f;
                c.Body.localPosition = new Vector3(0f, bob, 0f);
                c.Body.localRotation = Quaternion.Euler(0f, wobble, 0f);
            }
            // 飞起来时受击体跟着身体抬高（打得到天上那只，地上不留空气靶）。
            if (c.Kind.Move == BestiaryCritterMove.Fly && c.Receiver != null) c.Receiver.transform.localPosition = new Vector3(0f, bob, 0f);
        }

        #endregion

        #region 打倒与撤掉

        /// <summary>主角打倒的（受击体只认主角伤害）：掉生肉（金色另掉金毛团）、记一只、一团烟、撤掉。</summary>
        private void Down(Critter c)
        {
            Vector3 at = c.Root != null ? c.Root.transform.position : Vector3.zero;
            try
            {
                LastDropCount = BestiaryDrops.OnCritterDown(at, c.Golden);
                LastDropGolden = c.Golden;
                BestiaryLedger.MarkCritterSeen(c.Kind.Id);
                BestiaryLedger.RecordKill(c.Kind.Id, false, BestiarySlot.Common);
                BestiaryAbilityFx.Puff(at, c.Golden ? BestiaryFxStyle.Gold : BestiaryFxStyle.Dust);
                Downed++;
            }
            catch (Exception e) { Debug.LogWarning(LogPrefix + "小动物倒下结算失败 " + c.Kind.Id + ": " + e.Message); }
            Despawn(c);
        }

        private static void Despawn(Critter c)
        {
            if (c == null) return;
            if (c.Root != null) UnityEngine.Object.Destroy(c.Root);
            c.Root = null;
            c.Receiver = null;
            c.Body = null;
            DropLease(c);
        }

        private static void DropLease(Critter c)
        {
            if (!c.Leased) return;
            c.Leased = false;
            BestiaryBodyAssets.Release();
        }

        /// <summary>每秒：子场景卸载带走的、飞走两秒以上的撤掉（退租约）。</summary>
        private void Prune(float now)
        {
            for (int i = critters.Count - 1; i >= 0; i--)
            {
                Critter c = critters[i];
                if (c.Root != null && !(c.FlownAway && now - c.FlownAt > 2f)) continue;
                Despawn(c);
                critters.RemoveAt(i);
            }
        }

        private static bool AtNight()
        {
            try { return TimeOfDayController.Instance != null && TimeOfDayController.Instance.AtNight; }
            catch (Exception) { return false; }
        }

        #endregion

#if BOSSRUSH_DEV
        /// <summary>F3：在玩家身边 [min, max] 米内马上放 count 只（不等节拍、不占本趟名额）；golden 强制金色。返回放出的只数。</summary>
        internal int DevSpawnNear(int count, float min, float max, bool golden, string kindId)
        {
            CharacterMainControl player;
            Scene scene;
            string modScene;
            if (level == null || owner == null || !RaidNow(out player, out scene, out modScene)) return 0;
            int made = 0;
            for (int n = 0; n < count && BestiaryCritterRules.Room(critters.Count); n++)
            {
                BestiaryCritter kind = null;
                if (!string.IsNullOrEmpty(kindId)) kind = BestiaryCatalog.CritterOf(BestiaryData.Catalog, kindId);
                else if (kinds.Count > 0) kind = kinds[(attempts + n) % kinds.Count];
                if (kind == null) break;
                // 一只最多找 PlaceTries 轮（每轮 TryFindGround 自己 12 个候选，起始角随机）：场上已有几只时，
                // 一轮落下的点常被 6 m 间距挡掉（2026-12-01 实机 5 只在场时放金色的一只 made=0）。生产节拍走 TryPlace，不经这里。
                Vector3 position = Vector3.zero;
                bool placed = false;
                for (int t = 0; t < BestiaryCritterRules.PlaceTries && !placed; t++)
                    placed = FieldAdventureSupport.TryFindGround(player.transform.position, min, max, out position) && !TooClose(position);
                if (!placed) continue;
                if (Spawn(kind, position, scene, golden, 100 + Spawned, player, Time.time) != null) made++;
            }
            return made;
        }

        /// <summary>F3：活着的小动物里第 i 只的读数（离玩家距离、是否在跑、是否金色、是否还活着）。</summary>
        internal bool DevRead(int i, out string id, out Vector3 at, out bool fleeing, out bool golden)
        {
            id = null; at = Vector3.zero; fleeing = golden = false;
            if (i < 0 || i >= critters.Count || critters[i].Root == null) return false;
            Critter c = critters[i];
            id = c.Kind.Id; at = c.Root.transform.position; fleeing = c.Fleeing; golden = c.Golden;
            return true;
        }

        /// <summary>F3：第 i 只的受击体（全自动以主角为来源打它）。</summary>
        internal DamageReceiver DevReceiver(int i)
        {
            if (i < 0 || i >= critters.Count || critters[i].Receiver == null) return null;
            return critters[i].Receiver.GetComponent<DamageReceiver>();
        }

        /// <summary>F3：把第 i 只挪到 at（贴近玩家，看它跑不跑）。</summary>
        internal void DevPlace(int i, Vector3 at)
        {
            if (i < 0 || i >= critters.Count || critters[i].Root == null) return;
            critters[i].Root.transform.position = at;
            critters[i].Home = at;
            critters[i].GroundY = at.y;
            critters[i].NextThink = 0f;
        }

        /// <summary>F3（PC1 草籽饵）：活着的小动物里出生点已经挪到饵边上（饵 3 米内）的只数。</summary>
        internal int DevGathered()
        {
            if (!(Time.time < baitUntil)) return 0;
            int n = 0;
            for (int i = 0; i < critters.Count; i++)
            {
                Vector3 d = critters[i].Home - baitAt;
                d.y = 0f;
                if (d.sqrMagnitude <= 9f) n++;
            }
            return n;
        }

        /// <summary>F3：撤掉全部小动物（不算打倒、不掉东西）。</summary>
        internal void DevClear()
        {
            for (int i = critters.Count - 1; i >= 0; i--) Despawn(critters[i]);
            critters.Clear();
        }

        internal string DevDescribe()
        {
            return "critters open=" + Open + " biome=" + (BiomeId ?? "-") + " alive=" + critters.Count + " quota=" + quota + " released=" + released
                + " spawned=" + Spawned + " downed=" + Downed + " fled=" + Fled + " golden=" + GoldenSpawned + " bodyFail=" + BodyFailures
                + " fixedPoints=" + fixedPoints.Count + " | " + crownworm.DevDescribe();
        }
#endif
    }
}
