// ============================================================================
// ZombieModeHordeCorpse.cs - 尸球 / 尸山的「假体」：复制被吸进去那只丧尸的外形，加一块大号受击面
// ============================================================================
// 尸球要整体翻滚、尸山上层高过子弹平面，真身做不到，所以成型时把到场的丧尸悄悄收走（不算击杀、不掉落），
//   每只留一具外形复制品拼成团；剥落 / 炸散时在落点重新刷真丧尸（ZombieModeHordeRuntime.SpawnEjected）。
// 外形复制照百兽厅「镜中鸭」（BeastHollowSecrets.Mirror）：在停用的壳下复制官方 CharacterModel，删到一个 MonoBehaviour 都不剩，
//   碰撞体与刚体也删；Animator 不是 MonoBehaviour，留着让它接着跑（奔跑参数随机，手脚乱蹬）。官方捏脸颜色在 MaterialPropertyBlock 上，
//   复制不过去，按同序渲染器逐个抄。不在运行时查找场景：外形直接取被收走那只的 characterModel。
// 受击面照尸巢目标（ZombieModeZombieNestRuntime）：DamageReceiver 层上的碰撞体 + 官方 HealthSimpleBase，
//   血量给到很大永远打不死，伤害经它的 OnHurtEvent 读出来交给形态自己算（剥皮、核心、塌层）。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZombieModeHordeCorpse
    {
        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int DashingHash = Animator.StringToHash("Dashing");

        internal readonly Transform Root;
        private readonly Animator animator;

        /// <summary>形态自己用：这一具在团里的位置、朝向、相位、脱落后的飞行。</summary>
        internal Vector3 Slot;
        internal Quaternion SlotRotation = Quaternion.identity;
        internal float Phase;
        internal ZombieModeHordeArc Flight;
        internal bool Elite;

        private ZombieModeHordeCorpse(Transform root, Animator animator)
        {
            Root = root;
            this.animator = animator;
        }

        internal bool Valid { get { return Root != null; } }

        /// <summary>照 source 现在的样子复制一具（只留网格与动画）。失败返回 null，形态少一具就是了。</summary>
        internal static ZombieModeHordeCorpse CloneFrom(CharacterMainControl source, Transform parent)
        {
            if (source == null || source.characterModel == null || parent == null) return null;
            GameObject holder = null;
            try
            {
                holder = new GameObject("ZombieMode_HordeCorpse");
                holder.SetActive(false);
                holder.transform.SetParent(parent, false);
                CharacterModel model = source.characterModel;
                GameObject copy = UnityEngine.Object.Instantiate(model.gameObject, holder.transform);
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                copy.transform.localScale = model.transform.lossyScale;
                // 组件之间有依赖，删到没有为止。
                for (int round = 0; round < 6; round++)
                {
                    bool any = false;
                    foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (script != null) { UnityEngine.Object.DestroyImmediate(script); any = true; }
                    }
                    if (!any) break;
                }
                foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (Rigidbody r in copy.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(r);
                CopyLook(model.gameObject, copy);
                KeepModelOnly(copy);

                Animator animator = copy.GetComponentInChildren<Animator>(true);
                if (animator != null)
                {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.applyRootMotion = false;
                    animator.speed = UnityEngine.Random.Range(0.85f, 1.35f);
                }
                holder.SetActive(true);
                var corpse = new ZombieModeHordeCorpse(holder.transform, animator);
                corpse.Phase = UnityEngine.Random.value * 6.2832f;
                corpse.Flail(UnityEngine.Random.value < 0.4f);
                return corpse;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团外形复制失败: " + e.Message);
                if (holder != null) UnityEngine.Object.Destroy(holder);
                return null;
            }
        }

        /// <summary>
        /// 官方把视野外的角色渲染器挪到 SpecialCamera 层来藏（CharacterSubVisuals.SetRenderersHidden），原丧尸当时在视野外，
        /// 复制品就会一直隐身：挪回 Character 层，并去掉隔墙透视那一遍（挤在尸团里会画成红网格）。挂在身上的别的东西（攻击预警等特效，不在这两层）不带走。
        /// </summary>
        private static void KeepModelOnly(GameObject copy)
        {
            int shown = LayerMask.NameToLayer("Character");
            int hidden = LayerMask.NameToLayer("SpecialCamera");
            if (shown < 0) return;
            foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                int layer = r.gameObject.layer;
                if (layer == hidden) r.gameObject.layer = shown;
                else if (layer != shown) { r.enabled = false; continue; }
                Material[] mats = r.sharedMaterials;
                Material[] solid = ZombieModeHordePalette.Solid(mats);
                if (solid != mats) r.sharedMaterials = solid;
            }
        }

        /// <summary>捏脸颜色、描边光都在 MaterialPropertyBlock 上，复制品要逐个抄过去。</summary>
        private static void CopyLook(GameObject source, GameObject copy)
        {
            Renderer[] from = source.GetComponentsInChildren<Renderer>(true);
            Renderer[] to = copy.GetComponentsInChildren<Renderer>(true);
            if (from.Length != to.Length) return;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            for (int i = 0; i < from.Length; i++)
            {
                Renderer a = from[i];
                Renderer b = to[i];
                if (a == null || b == null) continue;
                b.enabled = a.enabled;
                b.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (!a.HasPropertyBlock()) continue;
                a.GetPropertyBlock(block);
                b.SetPropertyBlock(block);
                block.Clear();
            }
        }

        /// <summary>手脚乱蹬：奔跑参数开到底；dashing 时是扑腾的那一套。</summary>
        internal void Flail(bool dashing)
        {
            if (animator == null) return;
            try
            {
                animator.SetFloat(MoveSpeedHash, UnityEngine.Random.Range(0.75f, 1f));
                animator.SetBool(DashingHash, dashing);
            }
            catch { }
        }

        /// <summary>停在当前姿势（落地躺着时用）。</summary>
        internal void Freeze()
        {
            if (animator != null) animator.speed = 0f;
        }

        internal void Destroy()
        {
            if (Root != null) UnityEngine.Object.Destroy(Root.gameObject);
        }
    }

    /// <summary>尸球 / 尸山的受击面：DamageReceiver 层的碰撞体 + 官方简易血量（打不死），伤害交给回调。</summary>
    internal sealed class ZombieModeHordeHitShell
    {
        private const float Bottomless = 10000000f;

        internal readonly GameObject Root;
        private readonly HealthSimpleBase health;
        private readonly Collider collider;
        private readonly Action<float, DamageInfo> onDamage;

        private ZombieModeHordeHitShell(GameObject root, HealthSimpleBase health, Collider collider, Action<float, DamageInfo> onDamage)
        {
            Root = root;
            this.health = health;
            this.collider = collider;
            this.onDamage = onDamage;
            health.OnHurtEvent += Hurt;
        }

        /// <summary>球形受击面（尸球外壳、尸球核心）。</summary>
        internal static ZombieModeHordeHitShell Sphere(Transform parent, string name, float radius, Vector3 center, Action<float, DamageInfo> onDamage)
        {
            return Create(parent, name, onDamage, go =>
            {
                SphereCollider sphere = go.AddComponent<SphereCollider>();
                sphere.radius = radius;
                sphere.center = center;
                return sphere;
            });
        }

        /// <summary>竖着的胶囊受击面（尸山底座一圈）。</summary>
        internal static ZombieModeHordeHitShell Capsule(Transform parent, string name, float radius, float height, Vector3 center, Action<float, DamageInfo> onDamage)
        {
            return Capsule(parent, name, radius, height, center, 1, onDamage);
        }

        /// <summary>胶囊受击面，direction 0/1/2 = 本地 X/Y/Z（尸蛇一节是横着的 Z）。</summary>
        internal static ZombieModeHordeHitShell Capsule(Transform parent, string name, float radius, float height, Vector3 center, int direction, Action<float, DamageInfo> onDamage)
        {
            return Create(parent, name, onDamage, go =>
            {
                CapsuleCollider capsule = go.AddComponent<CapsuleCollider>();
                capsule.direction = direction;
                capsule.radius = radius;
                capsule.height = Mathf.Max(height, radius * 2f);
                capsule.center = center;
                return capsule;
            });
        }

        /// <summary>立着的板状受击面（尸墙的盾）：本地 Z 朝外。</summary>
        internal static ZombieModeHordeHitShell Box(Transform parent, string name, Vector3 size, Vector3 center, Action<float, DamageInfo> onDamage)
        {
            return Create(parent, name, onDamage, go =>
            {
                BoxCollider box = go.AddComponent<BoxCollider>();
                box.size = size;
                box.center = center;
                return box;
            });
        }

        private static ZombieModeHordeHitShell Create(Transform parent, string name, Action<float, DamageInfo> onDamage, Func<GameObject, Collider> shape)
        {
            int layer = LayerMask.NameToLayer("DamageReceiver");
            if (layer < 0 || parent == null) return null;
            GameObject go = null;
            try
            {
                go = new GameObject(name);
                go.SetActive(false);
                go.transform.SetParent(parent, false);
                go.layer = layer;
                Collider collider = shape(go);
                collider.isTrigger = false;
                Rigidbody body = go.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;

                DamageReceiver receiver = go.AddComponent<DamageReceiver>();
                receiver.useSimpleHealth = true;
                if (receiver.OnHurtEvent == null) receiver.OnHurtEvent = new UnityEngine.Events.UnityEvent<DamageInfo>();
                if (receiver.OnDeadEvent == null) receiver.OnDeadEvent = new UnityEngine.Events.UnityEvent<DamageInfo>();

                HealthSimpleBase h = go.AddComponent<HealthSimpleBase>();
                h.team = Teams.wolf;
                h.maxHealthValue = Bottomless;
                h.damageMultiplierIfNotMainCharacter = 1f;
                h.dmgReceiver = receiver;
                receiver.simpleHealth = h;
                go.SetActive(true);

                CharacterMainControl player = CharacterMainControl.Main;
                Collider playerCollider = player != null ? player.GetComponent<Collider>() : null;
                if (playerCollider != null) Physics.IgnoreCollision(collider, playerCollider, true);
                return new ZombieModeHordeHitShell(go, h, collider, onDamage);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团受击面构建失败: " + e.Message);
                if (go != null) UnityEngine.Object.Destroy(go);
                return null;
            }
        }

        /// <summary>开关受击（尸球核心只在张开时挨打）。</summary>
        internal bool Enabled
        {
            get { return collider != null && collider.enabled; }
            set { if (collider != null) collider.enabled = value; }
        }

        private void Hurt(DamageInfo info)
        {
            try
            {
                // 只算玩家一方打的：旁边的丧尸挥砍主角时会砍到盾、砍到尸球（实测尸墙没挨枪就掉了一半盾）。
                // 丧尸默认是 scav 队（与玩家不敌对时才换 wolf），所以按「与玩家敌对」排除，不按壳的队伍比。
                CharacterMainControl from = info.fromCharacter;
                if (from != null && !from.IsMainCharacter && Team.IsEnemy(Teams.player, from.Team)) return;
                float damage = info.damageValue * (info.crit > 0 ? Mathf.Max(1f, info.critDamageFactor) : 1f);
                if (damage <= 0f || onDamage == null) return;
                onDamage(damage, info);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ZombieMode] 尸团受击结算失败: " + e.Message);
            }
        }

        internal void Dispose()
        {
            if (health != null) health.OnHurtEvent -= Hurt;
            if (Root != null) UnityEngine.Object.Destroy(Root);
        }
    }
}
