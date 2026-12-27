// ============================================================================
// BestiaryCrownworm.cs - 冠菌蚓（P9，计划 6.10）：岚潮外溢后、农场镇、夜里开图掷一次 30%，一趟最多 1 条
// ============================================================================
// owner：BestiaryCritterRuntime（开图时掷，掷中就托管这一条；模块的唯一 owner 链不变）。
// 出没点写死在钓点 FishingPoint_7 旁的林地边（BestiaryCritterRules.CrownwormX/Y/Z），玩家进了钓点所在子场景才放出来、挪进那个子场景；
//   子场景卸载带走了、玩家回来再放（还是这一趟这一条，没被捧走 / 打死就一直在）。
// 听脚步（盲听）：玩家跑着进到 9 m 内就钻进土里；钻土满 8 秒、且附近没人在跑才探出头（BestiaryCritterRules.CrownwormNext）。
// 捧：放慢脚步走到跟前，交互读条约 1 秒（官方 InteractableBase 的私有序列化字段 interactTime，写进去后读回公开的 InteractTime 核对，
//   对不上记警告——官方改名时「有声」）。捧到的是冠菌蚓物品（BestiaryItemIds.CrowncapWorm，带官方 Bait 标签，放得进鱼竿的鱼饵槽）。
// 打死：不掉东西（计划 6.10），百兽志记一只（与小动物同一口径）。受击体只认主角的伤害。
// 不打人、不进 BestiaryCeiling、不在地图上标（计划 6.12：要靠自己找）。缺模型硬失败：这一趟不出，记 [ERROR]。
// ============================================================================

using System;
using Duckov.UI;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed class BestiaryCrownworm
    {
        internal const string LogPrefix = "[Bestiary][Crownworm] ";
        /// <summary>钻土 / 探头的动作时长（秒）。</summary>
        private const float SinkSeconds = 0.35f;

        private BestiaryCritter kind;
        private bool armed, done, leased, awake, collecting;
        private GameObject root, receiver;
        private Transform body;
        private HealthSimpleBase health;
        private BestiaryCrownwormPickup pickup;
        private BestiaryCrownwormState state;
        private float burrowedSince, nextThink, sink, phase;

        // ---- 读数（F3 读回） ----
        internal bool Rolled;
        internal int Spawns, Burrows, Emerges, Pickups, Kills;
        internal string LastFailure;

        internal bool Present { get { return root != null; } }
        internal bool Done { get { return done; } }
        internal BestiaryCrownwormState State { get { return state; } }
        internal bool Pickable { get { return root != null && BestiaryCritterRules.CrownwormPickable(state) && sink < 0.5f; } }
        internal Vector3 Position { get { return root != null ? root.transform.position : Vector3.zero; } }

        /// <summary>开图时由 BestiaryCritterRuntime 调一次：rolls 为真表示这一趟有一条。</summary>
        internal void Arm(BestiaryCritter worm, bool rolls)
        {
            Close();
            kind = worm;
            armed = rolls && worm != null;
            Rolled = armed;
        }

        /// <summary>每秒：掷中了、还没出、玩家在钓点那个子场景里，就放出来。</summary>
        internal void Tick(CharacterMainControl player, Scene scene, float now)
        {
            if (!armed || done || root != null || player == null) return;
            if (!string.Equals(scene.name, BestiaryFishingRules.FarmSpotScene, StringComparison.Ordinal)) return;
            Spawn(scene, now);
        }

        private void Spawn(Scene scene, float now)
        {
            GameObject template;
            try { template = BestiaryBodyAssets.Acquire(kind.Id, BestiaryBodyKind.Bounce); }
            catch (Exception e)
            {
                LastFailure = e.Message;
                done = true;
                Debug.LogError(LogPrefix + "[ERROR] 冠菌蚓缺模型，这一趟不出（不换模型）: " + e.Message);
                return;
            }
            leased = true;
            try
            {
                Vector3 at = new Vector3(BestiaryCritterRules.CrownwormX, BestiaryCritterRules.CrownwormY, BestiaryCritterRules.CrownwormZ);
                Vector3 snapped;
                if (SpawnPositionHelper.TrySnapToGround(at, out snapped, 0f)) at = snapped;
                root = new GameObject("BossRush_BestiaryCrownworm");
                root.SetActive(false);
                if (scene.IsValid() && scene.isLoaded && root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
                root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 200f, 0f));
                GameObject model = UnityEngine.Object.Instantiate(template, root.transform, false);
                model.name = "Body";
                body = model.transform;
                receiver = BuildReceiver(root.transform, kind, out health);
                BuildPickup(root.transform);
                root.SetActive(true);
                receiver.SetActive(true);
                IgnorePlayer(receiver);
                ModEntityFogVisibility.Attach(root, root.transform);
                state = BestiaryCrownwormState.Out;
                sink = 0f;
                nextThink = now;
                Spawns++;
                LastFailure = null;
                Debug.Log(LogPrefix + "出来了 at=" + at.ToString("F1") + " scene=" + scene.name);
            }
            catch (Exception e)
            {
                LastFailure = e.Message;
                done = true;
                Debug.LogWarning(LogPrefix + "放冠菌蚓失败，这一趟不出: " + e.Message);
                Despawn();
            }
        }

        private static GameObject BuildReceiver(Transform parent, BestiaryCritter kind, out HealthSimpleBase health)
        {
            int layer = LayerMask.NameToLayer("DamageReceiver");
            if (layer < 0) throw new InvalidOperationException("damage_receiver_layer_missing");
            GameObject go = new GameObject("Receiver");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            SphereCollider sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = false;
            sphere.radius = Mathf.Max(0.18f, kind.Size * 0.5f);
            sphere.center = new Vector3(0f, Mathf.Max(0.1f, kind.Size * 0.4f), 0f);
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            DamageReceiver dr = go.AddComponent<DamageReceiver>();
            dr.useSimpleHealth = true;
            if (dr.OnHurtEvent == null) dr.OnHurtEvent = new UnityEvent<DamageInfo>();
            if (dr.OnDeadEvent == null) dr.OnDeadEvent = new UnityEvent<DamageInfo>();
            health = BestiaryClientVitality.HealthHost(go).AddComponent<HealthSimpleBase>();
            health.team = Teams.wolf;
            health.maxHealthValue = kind.Health;
            health.damageMultiplierIfNotMainCharacter = 0f;
            health.dmgReceiver = dr;
            dr.simpleHealth = health;
            BestiaryClientVitality.Attach(go, dr, kind.Health);
            return go;
        }

        private void BuildPickup(Transform parent)
        {
            GameObject go = new GameObject("Pickup");
            go.transform.SetParent(parent, false);
            go.layer = LayerMask.NameToLayer("Interactable");
            BoxCollider trigger = go.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.5f, 0f);
            trigger.size = new Vector3(1.4f, 1.2f, 1.4f);
            pickup = go.AddComponent<BestiaryCrownwormPickup>();
            pickup.Bind(this, BestiaryCritterRules.PickupSeconds);
        }

        private static void IgnorePlayer(GameObject go)
        {
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                Collider own = go != null ? go.GetComponent<Collider>() : null;
                Collider other = player != null ? player.GetComponent<Collider>() : null;
                if (own != null && other != null) Physics.IgnoreCollision(own, other, true);
            }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "屏蔽主角接触失败: " + e.Message); }
        }

        /// <summary>每帧（BestiaryCritterRuntime.Frame）：没放出来时一次判断就返回。</summary>
        internal void Frame(float now, float dt)
        {
            if (!leased) return;
            if (root == null) { ReleaseLease(); return; }   // 子场景卸载带走了：玩家回来再放
            if (receiver == null || !receiver.activeSelf) { Killed(); return; }
            if (now >= nextThink) Think(now);
            if (!awake) return;
            float target = state == BestiaryCrownwormState.Burrowed ? 1f : 0f;
            if (sink != target) sink = Mathf.MoveTowards(sink, target, dt / SinkSeconds);
            phase += dt;
            float depth = sink * Mathf.Max(0.3f, kind.Size * 1.3f);
            if (body != null)
            {
                body.localPosition = new Vector3(0f, -depth, 0f);
                body.localRotation = Quaternion.Euler(0f, Mathf.Sin(phase * 3.1f) * 9f * (1f - sink), Mathf.Sin(phase * 4.7f) * 5f * (1f - sink));
            }
            receiver.transform.localPosition = new Vector3(0f, -depth, 0f);
        }

        private void Think(float now)
        {
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { nextThink = now + 1f; awake = false; return; }
            Vector3 delta = root.transform.position - player.transform.position;
            delta.y = 0f;
            float distSqr = delta.sqrMagnitude;
            awake = BestiaryCritterRules.Awake(distSqr);
            if (!awake) { nextThink = now + 1f; return; }
            nextThink = now + BestiaryCritterRules.ThinkSeconds;
            if (distSqr <= BestiaryCritterRules.SeenRadius * BestiaryCritterRules.SeenRadius) BestiaryLedger.MarkCritterSeen(kind.Id);
            bool running = player.Running;
#if BOSSRUSH_DEV
            if (DevRunning) running = true;
#endif
            BestiaryCrownwormState next = BestiaryCritterRules.CrownwormNext(state, now - burrowedSince, distSqr, running);
            if (next == state) return;
            state = next;
            if (state == BestiaryCrownwormState.Burrowed) { burrowedSince = now; Burrows++; }
            else Emerges++;
            BestiaryAbilityFx.CrownwormBurrow(root.transform.position, state != BestiaryCrownwormState.Burrowed);
        }

        /// <summary>捧起来（交互读条完成）：放进背包，背包满了掉在脚边；这一趟不再出。</summary>
        internal Item OnPickedUp()
        {
            if (collecting || !Pickable) return null;
            CharacterMainControl player = CharacterMainControl.Main;
            Inventory pack = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (pack == null) return null;
            collecting = true;
            try { return DeliverPickup(player, pack); }
            finally { collecting = false; }
        }

        private Item DeliverPickup(CharacterMainControl player, Inventory pack)
        {
            Item item = null;
            string name = null;
            try
            {
                if (!BossRushDynamicItemRegistry.EnsureRegistered(BestiaryItemIds.CrowncapWorm)) throw new InvalidOperationException("crowncap_worm_unregistered");
                item = ItemAssetsCollection.InstantiateSync(BestiaryItemIds.CrowncapWorm);
                if (item == null) throw new InvalidOperationException("crowncap_worm_instantiate_failed");
                name = item.DisplayName;
                // 冠菌蚓每格一条。保留这次新建的原件，可核对具体归属。
                ItemUtilities.SendToPlayerCharacterInventory(item, true);
                if (item.InInventory != pack) item.Drop(player, true);
            }
            catch (Exception e) { Debug.LogWarning(LogPrefix + "捧冠菌蚓交付异常: " + e.Message); }
            if (item == null || item.IsBeingDestroyed || (item.InInventory != pack && GroundPickup(item) == null))
            {
                Debug.LogWarning(LogPrefix + "捧冠菌蚓缺少交付证据，它仍在原地");
                if (item != null && !item.IsBeingDestroyed)
                {
                    try { item.AgentUtilities.ReleaseActiveAgent(); item.Detach(); item.DestroyTree(); }
                    catch (Exception e) { Debug.LogWarning(LogPrefix + "清理未交付的物品失败: " + e.Message); }
                }
                return null;
            }
            Pickups++;
            done = true;
            Despawn();
            try
            {
                BestiaryLedger.MarkCritterSeen(kind.Id);
                NotificationText.Push(string.Format(LocalizationHelper.GetLocalizedText(BestiaryLocalization.NoticeCrownwormCaught), name));
            }
            catch (Exception e) { ModBehaviour.DevLog(LogPrefix + "记录捧起失败: " + e.Message); }
            return item;
        }

        internal static InteractablePickup GroundPickup(Item item)
        {
            if (item == null || item.IsBeingDestroyed || item.AgentUtilities == null || item.InInventory != null || item.PluggedIntoSlot != null) return null;
            ItemAgent agent = item.AgentUtilities.ActiveAgent;
            if (agent == null || agent.Item != item) return null;
            InteractablePickup ground = agent.GetComponent<InteractablePickup>();
            return ground != null && ground.isActiveAndEnabled ? ground : null;
        }

        /// <summary>被主角打死：不掉东西，记一只。</summary>
        private void Killed()
        {
            Vector3 at = root.transform.position;
            try
            {
                BestiaryLedger.MarkCritterSeen(kind.Id);
                BestiaryLedger.RecordKill(kind.Id, false, BestiarySlot.Common);
                BestiaryAbilityFx.Puff(at, BestiaryFxStyle.Mud);
                Kills++;
            }
            catch (Exception e) { Debug.LogWarning(LogPrefix + "冠菌蚓倒下结算失败: " + e.Message); }
            done = true;
            Despawn();
        }

        private void Despawn()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            receiver = null;
            body = null;
            health = null;
            pickup = null;
            awake = false;
            ReleaseLease();
        }

        private void ReleaseLease()
        {
            root = null;
            if (!leased) return;
            leased = false;
            BestiaryBodyAssets.Release();
        }

        /// <summary>出图 / 换关卡：撤掉、退租约，下一趟重新掷。</summary>
        internal void Close()
        {
            Despawn();
            armed = done = Rolled = false;
            kind = null;
            state = BestiaryCrownwormState.Out;
            sink = 0f;
#if BOSSRUSH_DEV
            DevRunning = false;
#endif
        }

#if BOSSRUSH_DEV
        /// <summary>F3：不管掷没掷中、在不在夜里，这一趟强制有一条（玩家在钓点子场景里就放出来）。</summary>
        internal bool DevForce(BestiaryCritter worm, CharacterMainControl player, Scene scene, float now)
        {
            if (worm == null) return false;
            if (root == null)
            {
                kind = worm;
                armed = true;
                Rolled = true;
                done = false;
                Tick(player, scene, now);
            }
            return root != null;
        }

        internal HealthSimpleBase DevHealth { get { return health; } }

        /// <summary>F3：当作主角在跑（全自动没法真的按住奔跑键；只改盲听这一个输入，判据照生产）。</summary>
        internal bool DevRunning;

        /// <summary>F3：交互读条实际写进官方字段的秒数（-1 表示没有交互体）。</summary>
        internal float DevPickupSeconds { get { return pickup != null ? pickup.InteractTime : -1f; } }

        /// <summary>F3：交互体此刻亮不亮（探着头才亮）。</summary>
        internal bool DevPickupLit { get { return pickup != null && Pickable; } }

        internal string DevDescribe()
        {
            return "crownworm rolled=" + Rolled + " present=" + Present + " state=" + state + " sink=" + sink.ToString("0.00") + " spawns=" + Spawns
                + " burrows=" + Burrows + " emerges=" + Emerges + " pickups=" + Pickups + " kills=" + Kills + (LastFailure != null ? " fail=" + LastFailure : "");
        }
#endif
    }

    /// <summary>
    /// 联机客机上小动物与冠菌蚓的血量。它们各端各放一套，房主那边没有对应的东西，而联机模组在客机整段拦下官方轻量血量的扣血、
    /// 只往房主报，结果客机怎么打都不掉血。这里在客机另记一份，只认本机主角的伤害，暴击与扣血照官方 HealthSimpleBase.OnHurt。
    /// 官方那个组件照样建（别的武器靠它认阵营与死活），只是挪到子物体上：联机模组从受击体往上找它，找不到就不拦近战。
    /// 单机与房主不挂。
    /// </summary>
    internal sealed class BestiaryClientVitality : MonoBehaviour
    {
        private float left;
        private bool down;

        /// <summary>挨过本机主角的打（小动物据此受惊）。</summary>
        internal bool Wounded { get; private set; }

        /// <summary>官方轻量血量挂在哪个物体上：客机挂到受击体的子物体，单机与房主就挂在受击体上。调用时受击体还没启用。</summary>
        internal static GameObject HealthHost(GameObject receiver)
        {
            if (!BossRushCoop.IsClient) return receiver;
            GameObject host = new GameObject("Health");
            host.transform.SetParent(receiver.transform, false);
            return host;
        }

        /// <summary>客机挂上本机血量；单机与房主返回 null。</summary>
        internal static BestiaryClientVitality Attach(GameObject go, DamageReceiver receiver, float max)
        {
            if (!BossRushCoop.IsClient) return null;
            BestiaryClientVitality v = go.AddComponent<BestiaryClientVitality>();
            v.left = max;
            receiver.OnHurtEvent.AddListener(v.OnHurt);
            return v;
        }

        private void OnHurt(DamageInfo info)
        {
            if (down || !info.fromCharacter || !info.fromCharacter.IsMainCharacter) return;
            bool crit = UnityEngine.Random.Range(0f, 1f) <= info.critRate;
            left -= (crit ? info.critDamageFactor : 1f) * info.damageValue;
            Wounded = true;
            if (left > 0f) return;
            down = true;
            gameObject.SetActive(false);   // 倒下的读法与单机一样：受击体停用
        }
    }

    /// <summary>冠菌蚓的交互体：探着头才亮，读条约 1 秒，完成后交给 BestiaryCrownworm.OnPickedUp。</summary>
    internal sealed class BestiaryCrownwormPickup : BossRushBuildingInteractableBase
    {
        private BestiaryCrownworm worm;

        protected override string InteractNameKey { get { return BestiaryLocalization.InteractCrownworm; } }
        protected override string LogPrefix { get { return BestiaryCrownworm.LogPrefix; } }
        protected override float InteractMarkerHeight { get { return 0.5f; } }
        protected override bool IsBuildingInteractable() { return worm != null && worm.Pickable; }

        internal void Bind(BestiaryCrownworm owner, float seconds)
        {
            worm = owner;
            // 读条时长是官方 InteractableBase 的私有序列化字段，运行时 AddComponent 恒为 0（首帧就完成）。
            // 与天空岛采集同一写法写进去，再读回公开的 InteractTime 核对（BestiaryFishingGuard 钉这是 Bestiary/ 里唯一一处）。
            ModeFItemConfigHelper.SetHiddenMember(this, "interactTime", seconds);
            if (Mathf.Abs(InteractTime - seconds) > 0.01f)
                Debug.LogWarning(BestiaryCrownworm.LogPrefix + "读条时长没有写进官方字段（可能已改名），会变成一按就捧起来");
        }

        protected override void OnInteractCompleted()
        {
            if (worm != null) worm.OnPickedUp();
        }
    }
}
