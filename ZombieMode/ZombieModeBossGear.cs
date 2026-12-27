// ============================================================================
// ZombieModeBossGear.cs - 丧尸 Boss 的实物部件：挂到官方插槽、崩碎块、换肤色、护身的石板 / 骨板
// ============================================================================
// 模型由 tools/zombie_boss_gear.py 做好，存 Assets/ZombieMode/BossGear/<键>.brcm；用官方 SodaLit 材质，
// 和场景同一套光照与受击闪白。顶点在离线时就换算到插槽空间，挂上去不用再摆。只有模型，没有碰撞体，不进装备槽。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class ZombieModeBossGear
    {
        internal const string Folder = "Assets/ZombieMode/BossGear/";

        /// <summary>和战斗同一个暂停口径：暂停菜单、模态面板、拍照模式都停。联机时世界不因本机开面板而停，预警画面跟着照走，否则伤害准时结算、地面却没画出来。</summary>
        internal static bool Paused { get { return !BossRushCoop.IsConnected && (ZombieModeUIHelper.IsModalInputPaused || BossRushUI.IsGamePaused() || CameraMode.Active); } }

        /// <summary>借一件模型复制到 parent 下。租约随复制品销毁归还；读不出来就抛错，由调用方决定怎么收场。</summary>
        internal static GameObject Copy(string part, Transform parent)
        {
            GameObject template = BestiaryBodyAssets.AcquireFile(Folder + part + ".brcm");
            GameObject holder;
            try
            {
                holder = new GameObject("ZombieMode_BossGear_" + part);
                holder.AddComponent<BestiaryPropLease>();
            }
            catch
            {
                BestiaryBodyAssets.Release();
                throw;
            }
            try
            {
                holder.transform.SetParent(parent, false);
                UnityEngine.Object.Instantiate(template, holder.transform, false);
                return holder;
            }
            catch
            {
                UnityEngine.Object.Destroy(holder);
                throw;
            }
        }

        /// <summary>挂到角色插槽，并进官方的受击闪白与迷雾隐藏名单。</summary>
        internal static Transform Wear(CharacterMainControl character, Transform socket, string part)
        {
            if (socket == null) throw new InvalidOperationException("socket missing: " + part);
            GameObject holder = Copy(part, socket);
            try
            {
                Bind(holder, character);
                return holder.transform;
            }
            catch
            {
                UnityEngine.Object.Destroy(holder);
                throw;
            }
        }

        internal static void Bind(GameObject holder, CharacterMainControl character)
        {
            CharacterSubVisuals visuals = holder.AddComponent<CharacterSubVisuals>();
            foreach (MeshRenderer renderer in holder.GetComponentsInChildren<MeshRenderer>(true)) visuals.AddRenderer(renderer);
            visuals.SetCharacter(character);
        }

        /// <summary>
        /// 换身子。Boss 按 Cname_Zombie 取底子，官方有五种丧尸同用这个名字（有的没胳膊，有的戴头盔），所以统一成同一副：
        /// 头身比例、翅膀和脚固定，体、喙、四肢换色，官方头盔 / 护甲 / 背包只藏模型，护甲值照旧。
        /// 自爆丧尸那层荧光绿的轮廓光和头上的辉光也压掉，否则什么颜色都会被染绿，也会让人以为 Boss 要自爆。
        /// </summary>
        internal static void Body(CharacterModel model, Color skin)
        {
            CustomFaceInstance instance = model != null ? model.CustomFace : null;
            if (instance == null) return;
            Color limbs = new Color(skin.r * 0.55f, skin.g * 0.55f, skin.b * 0.55f, 1f);
            CustomFaceSettingData face = instance.ConvertToSaveData();
            face.savedSetting = true;
            face.headSetting.mainColor = skin;
            face.headSetting.headScaleOffset = 0.25f;
            face.headSetting.foreheadHeight = 0.07f;
            face.mouthID = 2;
            face.mouthInfo.color = limbs;
            face.footID = 3;
            face.footInfo.color = limbs;
            face.wingID = 0;
            face.wingInfo.color = skin;
            // 官方爆头碰撞体挂在头盔插槽下，会跟着头一起放大；量前后比例缩回去，判定大小不变。
            float headScale = model.HelmatSocket != null ? model.HelmatSocket.lossyScale.y : 0f;
            model.SetFaceFromData(face);
            HeadCollider hit = headScale > 0f ? model.HelmatSocket.GetComponentInChildren<HeadCollider>(true) : null;
            if (hit != null) hit.transform.localScale *= headScale / model.HelmatSocket.lossyScale.y;
            foreach (Renderer renderer in instance.mainRenderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(skinBlock);
                skinBlock.SetColor(EdgeLightId, limbs * 0.45f);
                renderer.SetPropertyBlock(skinBlock);
            }
            foreach (ParticleSystem glow in instance.GetComponentsInChildren<ParticleSystem>(true)) glow.gameObject.SetActive(false);
            Open(instance.righthandSocket, model.transform);
            Open(instance.leftHandSocket, model.transform);
            Bare(model.HelmatSocket);
            Bare(model.ArmorSocket);
            Bare(model.FaceMaskSocket);
            Bare(model.BackpackSocket);
            model.SyncHiddenToMainCharacter();
        }

        private static void Open(Transform joint, Transform model)
        {
            for (; joint != null && joint != model; joint = joint.parent) joint.gameObject.SetActive(true);
        }

        private static void Bare(Transform socket)
        {
            if (socket == null) return;
            foreach (ItemStatsSystem.ItemAgent worn in socket.GetComponentsInChildren<ItemStatsSystem.ItemAgent>(true)) worn.gameObject.SetActive(false);
        }

        private static readonly MaterialPropertyBlock skinBlock = new MaterialPropertyBlock();
        private static readonly int EdgeLightId = Shader.PropertyToID("_EdgeLightColor");

        /// <summary>
        /// 一把实物碎块：抛起、落地弹一下、停住、最后缩没。ground 是脚下的点，从 ground + up 的高度往外崩。
        /// 取不到模型就不崩（招式和伤害照旧）。
        /// </summary>
        internal static void Debris(string part, Vector3 ground, float up, int count, float area, float speed, float size)
        {
            ZombieModeBossDebris debris = ZombieModeBossDebris.Lay(part, ground, count, 0f, area, size);
            if (debris != null) debris.Throw(up, speed);
        }
    }

    /// <summary>
    /// 一堆实物碎块。先躺在地上（预警时会发颤、浮起），再一把崩开。
    /// .brcm 的网格上传后不可读，粒子系统的网格模式画不出来，所以逐块搬真物件；全堆共用一份网格与材质。
    /// </summary>
    internal sealed class ZombieModeBossDebris : MonoBehaviour
    {
        private const float Gravity = 22f;
        private const float ShrinkSeconds = 0.45f;

        private Transform[] pieces;
        private Vector3[] velocity;
        private Vector3[] spin;
        private float[] size;
        private float[] life;
        private float floor;
        private float age;
        private float stir;
        private bool thrown;
        private bool fading;

        /// <summary>铺一圈碎块：inner 到 outer 之间随机散开，半埋在地上。取不到模型返回 null。</summary>
        internal static ZombieModeBossDebris Lay(string part, Vector3 ground, int count, float inner, float outer, float size)
        {
            GameObject root = null;
            try
            {
                GameObject template = BestiaryBodyAssets.AcquireFile(ZombieModeBossGear.Folder + part + ".brcm");
                try
                {
                    root = new GameObject("ZombieMode_BossDebris_" + part);
                    root.AddComponent<BestiaryPropLease>();
                }
                catch
                {
                    BestiaryBodyAssets.Release();
                    throw;
                }
                root.transform.position = ground;
                ZombieModeBossDebris debris = root.AddComponent<ZombieModeBossDebris>();
                debris.Build(template.transform.GetChild(0).gameObject, ground.y, count, inner, outer, size);
                return debris;
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("zombie-boss-debris-" + part, "[ZombieMode] Boss debris failed: " + part + " " + e.Message);
                if (root != null) Destroy(root);
                return null;
            }
        }

        private void Build(GameObject piece, float ground, int count, float inner, float outer, float baseSize)
        {
            floor = ground;
            pieces = new Transform[count];
            velocity = new Vector3[count];
            spin = new Vector3[count];
            size = new float[count];
            life = new float[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 way = UnityEngine.Random.insideUnitCircle.normalized * Mathf.Lerp(inner, outer, Mathf.Sqrt(UnityEngine.Random.value));
                Transform t = Instantiate(piece, transform, false).transform;
                t.localPosition = new Vector3(way.x, 0f, way.y);
                t.localRotation = UnityEngine.Random.rotationUniform;
                // 大多是碎渣，偶尔一块大的，堆出来才有轻重。
                size[i] = baseSize * Mathf.Lerp(0.45f, 1.35f, Mathf.Pow(UnityEngine.Random.value, 2f));
                t.localScale = Vector3.zero;
                pieces[i] = t;
            }
        }

        /// <summary>预警读条 0→1：碎块从地里拱出来，越抖越高。</summary>
        internal void Stir(float progress) { stir = progress; }

        /// <summary>崩开。up 是起跳高度。</summary>
        internal void Throw(float up, float speed)
        {
            thrown = true;
            age = 0f;
            for (int i = 0; i < pieces.Length; i++)
            {
                Vector3 away = pieces[i].localPosition;
                away.y = 0f;
                away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward;
                // 大块飞得低而近，碎渣飞得高而远。
                float light = Mathf.Clamp(1.25f - 0.35f * size[i], 0.5f, 1.2f);
                velocity[i] = (away * UnityEngine.Random.Range(0.35f, 0.85f) + Vector3.up * UnityEngine.Random.Range(0.55f, 1.05f)) * (speed * light);
                spin[i] = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(240f, 620f);
                life[i] = UnityEngine.Random.Range(1.7f, 2.9f);
                pieces[i].localPosition += Vector3.up * up;
                pieces[i].localScale = Vector3.one * size[i];
            }
        }

        /// <summary>没崩开就收场（预警取消）：原地缩没。</summary>
        internal void Fade()
        {
            if (thrown || fading) return;
            fading = true;
            age = 0f;
        }

        private void Update()
        {
            if (ZombieModeBossGear.Paused) return;
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            age += dt;
            if (!thrown) { Simmer(dt); return; }
            bool alive = false;
            for (int i = 0; i < pieces.Length; i++)
            {
                if (age >= life[i]) { pieces[i].localScale = Vector3.zero; continue; }
                alive = true;
                if (spin[i] != Vector3.zero)
                {
                    velocity[i].y -= Gravity * dt;
                    Vector3 at = pieces[i].position + velocity[i] * dt;
                    pieces[i].Rotate(spin[i] * dt, Space.World);
                    float rest = floor + 0.05f * size[i];
                    if (at.y <= rest && velocity[i].y < 0f)
                    {
                        at.y = rest;
                        bool still = velocity[i].y > -2.6f;
                        velocity[i] = new Vector3(velocity[i].x * 0.45f, -velocity[i].y * 0.26f, velocity[i].z * 0.45f);
                        spin[i] = still ? Vector3.zero : spin[i] * 0.4f;
                    }
                    pieces[i].position = at;
                }
                pieces[i].localScale = Vector3.one * (size[i] * Mathf.Clamp01((life[i] - age) / ShrinkSeconds));
            }
            if (!alive) Destroy(gameObject);
        }

        private void Simmer(float dt)
        {
            float shown = fading ? 1f - Mathf.Clamp01(age / ShrinkSeconds) : 1f;
            for (int i = 0; i < pieces.Length; i++)
            {
                float own = Mathf.Clamp01(stir * 1.7f - 0.7f * i / pieces.Length);
                float lift = own * own * (0.25f + 0.55f * ((i * 7) % 5) / 4f);
                float shake = own * 0.045f;
                Vector3 at = pieces[i].localPosition;
                at.y = lift + Mathf.Sin(age * 47f + i * 2.1f) * shake;
                pieces[i].localPosition = at;
                pieces[i].Rotate(Vector3.up, own * 70f * dt, Space.World);
                pieces[i].localScale = Vector3.one * (size[i] * shown * BossRushUI.SmoothStep(Mathf.Clamp01(own * 3f)));
            }
            if (fading && shown <= 0f) Destroy(gameObject);
        }
    }

    /// <summary>
    /// 护身的实物：巨坦硬化时浮起一圈石块，护盾统御开盾时立起一圈骨板。从地里升起、绕身慢转，盾没了就散架落地。
    /// </summary>
    internal sealed class ZombieModeBossWard : MonoBehaviour
    {
        private const float RiseSeconds = 0.6f;
        private Transform[] pieces;
        private Transform body;
        private string chunk;
        private float radius;
        private float size;
        private float age;

        internal static ZombieModeBossWard Raise(CharacterMainControl character, string part, string chunk, int count, float radius, float size)
        {
            GameObject root = new GameObject("ZombieMode_BossWard");
            try
            {
                ZombieModeBossWard ward = root.AddComponent<ZombieModeBossWard>();
                ward.body = character.transform;
                ward.chunk = chunk;
                ward.radius = radius;
                ward.size = size;
                ward.pieces = new Transform[count];
                root.transform.position = ward.body.position;
                for (int i = 0; i < count; i++) ward.pieces[i] = ZombieModeBossGear.Copy(part, root.transform).transform;
                ZombieModeBossGear.Bind(root, character);
                ward.Place();
                BossRushFxKit.PlayBurst(ward.body.position + Vector3.up * 0.1f, BossRushFxKit.Dust(new Color(0.46f, 0.38f, 0.29f, 0.5f), 10));
                return ward;
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("zombie-boss-ward-" + part, "[ZombieMode] Boss ward failed: " + part + " " + e.Message);
                Destroy(root);
                return null;
            }
        }

        private void Update()
        {
            if (body == null) { Destroy(gameObject); return; }
            if (ZombieModeBossGear.Paused) return;
            age += Time.unscaledDeltaTime;
            Place();
        }

        private void Place()
        {
            transform.position = body.position;
            for (int i = 0; i < pieces.Length; i++)
            {
                float rise = BossRushUI.SmoothStep(Mathf.Clamp01((age - i * 0.05f) / RiseSeconds));
                float angle = i * Mathf.PI * 2f / pieces.Length + age * 0.55f;
                Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                float hover = 0.22f + 0.07f * Mathf.Sin(age * 1.4f + i * 1.7f);
                pieces[i].localPosition = outward * radius + Vector3.up * Mathf.Lerp(-size, hover, rise);
                pieces[i].localRotation = Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(-9f, 0f, 0f);
                pieces[i].localScale = Vector3.one * size;
            }
        }

        /// <summary>盾没了：原地散架。</summary>
        internal void Drop()
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                Vector3 at = pieces[i].position;
                ZombieModeBossGear.Debris(chunk, new Vector3(at.x, body != null ? body.position.y : at.y, at.z), 0.5f * size, 3, 0.15f, 2.6f, size);
            }
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, transform.position);
            Destroy(gameObject);
        }
    }
}
