using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 只取交付包里的具名单元。一次性粒子在场景根下回收，跟随效果另按挂点停止。
    internal sealed class MoonwatchShow : IDisposable
    {
        private readonly Transform root;
        private readonly Dictionary<string, MoonwatchRig> rigs = new Dictionary<string, MoonwatchRig>();
        private readonly List<MoonwatchProp> heldProps = new List<MoonwatchProp>();
        private Transform bursts;
        private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> loops = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        private readonly HashSet<string> loaded = new HashSet<string>();
        // 装备可跨图使用。地图、入口 NPC 和手持者各持一个租用，最后一个退出才卸载。
        private static AssetBundle sharedFx, sharedAnimation;
        private static int users;
        private const string ParticleUnlit = "Universal Render Pipeline/Particles/Unlit";
        private const string ParticleLit = "Universal Render Pipeline/Particles/Lit";
        private readonly Shader particleUnlit, particleLit;
        private AssetBundle fx, animation;
        private bool closed;
        // 粒子走前向，吃不到官方的室内灯（那是延迟管线里的体积光）。副图里不补上这一份，水花和灰比脚下的地暗四五倍，像一团黑烟。
        private static Vector3 lamplight = Vector3.one;
        private static readonly int ColorId = Shader.PropertyToID("_Color"), LitId = Shader.PropertyToID("_Lit");
        private MaterialPropertyBlock tint;
        private bool relit;

        internal MoonwatchShow(Transform world)
        {
            root = world;
            // 先取游戏的 URP 变体，再读包。包里的同名着色器即使 isSupported 也可能在实机渲染成粉色。
            particleUnlit = Shader.Find(ParticleUnlit);
            particleLit = Shader.Find(ParticleLit);
            users++;
            if (!sharedFx) sharedFx = Load("moonwatch_fx");
            if (!sharedAnimation) sharedAnimation = Load("moonwatch_anim");
            fx = sharedFx;
            animation = sharedAnimation;
        }

        private static AssetBundle Load(string name)
        {
            try
            {
                string file = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Moonwatch", name);
                if (File.Exists(file)) return ResourceBundleLoader.LoadFromFile(file);
            }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] " + name + " " + e.Message); }
            return null;
        }

        internal AnimationClip Clip(string actor, string motion)
        {
            if (!animation) return null;
            if (loaded.Add(actor))
            {
                string path = "assets/moonwatchanim/anim_mw_" + actor + ".fbx";
                foreach (var item in animation.LoadAssetWithSubAssets<AnimationClip>(path))
                    if (item) clips[actor + "/" + item.name] = item;
            }
            AnimationClip result;
            clips.TryGetValue(actor + "/" + motion, out result);
            return result;
        }

        internal void Act(CharacterMainControl actor, string model, string motion, float seconds = 0)
        {
            if (!actor || !actor.characterModel) return;
            var clip = Clip(model, motion);
            if (!clip) return;
            var animator = actor.characterModel.GetComponentInChildren<Animator>(true);
            if (!animator || !animator.transform.Find("Armature/Root")) return;
            var pose = animator.GetComponent<MoonwatchPose>();
            if (!pose) pose = animator.gameObject.AddComponent<MoonwatchPose>();
            pose.StartClip(clip, seconds);
            if (model == "npc_bell" && motion == "hold_film") pose.HoldFilm(actor);
            switch (motion)
            {
                case "strike_gong": HandProp(actor, "mw_gong_mallet", 3); break;
                case "saw_ready": HandProp(actor, "mw_two_man_saw", 2); break;
                case "set_tripwire": HandProp(actor, "mw_ir_tripod_emitter", 3); break;
                case "megaphone_shout": HandProp(actor, "mw_guide_bullhorn", 1.65f); break;
            }
        }

        private static void HandProp(CharacterMainControl actor, string name, float duration)
        {
            var hand = actor.RightHandSocket;
            if (!hand || hand.Find(name)) return;
            var copy = MoonwatchModels.Copy(name, hand, actor);
            if (!copy) return;
            Object.Destroy(copy, duration);
            MoonwatchChiefLook.Unsling(actor, name, duration);
        }

        internal MoonwatchRig Rig(string actor)
        {
            MoonwatchRig rig;
            if (rigs.TryGetValue(actor, out rig)) return rig;
            if (animation)
            {
                var model = animation.LoadAsset<GameObject>("assets/moonwatchanim/anim_mw_" + actor + ".fbx");
                if (model) rig = new MoonwatchRig(model, root);
            }
            rigs.Add(actor, rig);
            return rig;
        }

        internal float Travel(string actor, string motion, string bone, float fraction)
        {
            var clip = Clip(actor, motion);
            var rig = clip ? Rig(actor) : null;
            return rig != null ? rig.Travel(clip, bone, fraction) : fraction;
        }

        internal void Prop(CharacterMainControl actor, string id, string motion, Vector3 target, float duration)
        {
            var clip = Clip(id, motion);
            if (!clip || !actor || !actor.characterModel) return;
            Transform hand = actor.RightHandSocket;
            if (id == "gong")
                foreach (var node in actor.characterModel.GetComponentsInChildren<Transform>(true))
                    if (node.name == "Hand.Soket.L") { hand = node; break; }
            if (!hand) return;
            var asset = animation.LoadAsset<GameObject>("assets/moonwatchanim/anim_mw_" + id + ".fbx");
            if (!asset) return;
            heldProps.RemoveAll(p => !p);
            foreach (var previous in heldProps)
                if (previous && previous.transform.parent == hand) Object.Destroy(previous.gameObject);
            var go = Object.Instantiate(asset, hand, false);
            go.SetActive(true);
            var puppet = go.AddComponent<MoonwatchProp>();
            puppet.Play(clip, target, duration, id == "lasso_rope");
            heldProps.Add(puppet);
        }

        private GameObject Source(string name)
        {
            if (!fx) return null;
            GameObject original;
            if (!prefabs.TryGetValue(name, out original))
            {
                original = fx.LoadAsset<GameObject>("assets/moonwatchfx/prefabs/fx_mw_" + name + ".prefab");
                if (original)
                    foreach (var renderer in original.GetComponentsInChildren<Renderer>(true))
                        foreach (var material in renderer.sharedMaterials) BindParticleShader(material);
                prefabs[name] = original;
            }
            return original;
        }

        /// <summary>这一层的灯照在特效上，相当于环境光的几倍；主图是一。换层、送电、拉闸时变，正在放的也跟着变。</summary>
        internal void Relight(Vector3 share)
        {
            if (closed || (share - lamplight).sqrMagnitude < .0004f) return;
            lamplight = share;
            relit = true;
            foreach (var go in loops.Values) if (go) Lift(go);
            if (bursts) Lift(bursts.gameObject);
        }

        private void Lift(GameObject effect)
        {
            foreach (var painted in effect.GetComponentsInChildren<ParticleSystemRenderer>(true))
            {
                Material own = painted.sharedMaterial;
                // 自己发光的（火星、光柱、灯晕）不靠灯照，不动。
                if (!own || !own.HasProperty(LitId) || own.GetFloat(LitId) < .75f) continue;
                if (tint == null) tint = new MaterialPropertyBlock();
                Vector4 color = own.GetVector(ColorId);
                tint.SetVector(ColorId, new Vector4(color.x * lamplight.x, color.y * lamplight.y, color.z * lamplight.z, color.w));
                painted.SetPropertyBlock(tint);
            }
        }

        private void BindParticleShader(Material material)
        {
            if (!material || !material.shader) return;
            Shader shader;
            switch (material.shader.name)
            {
                case ParticleUnlit: shader = particleUnlit; break;
                case ParticleLit: shader = particleLit; break;
                default: return;
            }
            if (!shader || !shader.isSupported || shader == material.shader) return;
            // 只改本图 FX 包独有的材质。保留作者的混合方式、深度开关、粒子贴图和脚印绘制次序。
            int queue = material.renderQueue;
            var keywords = material.shaderKeywords;
            material.shader = shader;
            material.shaderKeywords = keywords;
            material.renderQueue = queue;
        }

        private static bool Match(string group, int phase)
        {
            if (phase == 0) return true;
            if (group == "Emitter_NormalGround" || group == "BeaconHousing_Glow_Loop") return phase == 1;
            if (group == "Emitter_AshGround") return phase == 2;
            if (phase == 4 && group.StartsWith("Stage4a_", StringComparison.Ordinal)) return true;
            if (phase == 5 && group.StartsWith("Stage4b_", StringComparison.Ordinal)) return true;
            if (group.StartsWith("Stage" + phase + "_", StringComparison.Ordinal) ||
                group.StartsWith("Phase" + phase + "_", StringComparison.Ordinal)) return true;
            if (phase == 1) return group == "Intro_Burst";
            if (phase == 2) return group == "Loop_Torrent";
            return phase == 3 && group == "Daytime_Rainbow";
        }

        private GameObject Spawn(string name, int phase, Transform mount, Vector3 at, Quaternion rotation)
        {
            GameObject original = Source(name);
            if (!original || !root) return null;
            if (!mount)
            {
                // 出手地点在世界空间保持不动。离手时一起销毁，避免包已卸载却仍在渲染。
                if (!bursts) bursts = new GameObject("MoonwatchBursts").transform;
                mount = bursts;
            }
            var effect = Object.Instantiate(original, at, rotation, mount);
            bool any = phase == 0;
            foreach (Transform child in effect.transform)
            {
                bool keep = Match(child.name, phase);
                child.gameObject.SetActive(keep);
                any |= keep;
            }
            if (!any) { Object.Destroy(effect); return null; }
            effect.SetActive(true);
            foreach (var system in effect.GetComponentsInChildren<ParticleSystem>())
                system.Play(false);
            if (lamplight != Vector3.one) Lift(effect);
            foreach (var light in effect.GetComponentsInChildren<Light>()) Object.Destroy(light, .24f);
            return effect;
        }

        internal GameObject Cue(string name, int phase, Vector3 point, float duration = 6)
        {
            return Cue(name, phase, point, Quaternion.identity, duration);
        }

        /// <summary>有方向的一次性特效：预制体的 +z 对准 facing。按一米做的拉伸件（光柱、电弧、布景板的灰）由调用处再给缩放。</summary>
        internal GameObject Cue(string name, int phase, Vector3 point, Quaternion facing, float duration = 6)
        {
            var go = Spawn(name, phase, null, point, facing);
            if (go) Object.Destroy(go, duration);
            return go;
        }

        internal GameObject Loop(string name, int phase, Transform mount)
        {
            if (!mount) return null;
            string key = name + "/" + phase + "/" + mount.GetInstanceID();
            GameObject go;
            if (loops.TryGetValue(key, out go) && go) return go;
            go = Spawn(name, phase, mount, mount.position, mount.rotation);
            if (go) loops[key] = go;
            return go;
        }

        internal void Stop(string name, int phase, Transform mount)
        {
            if (!mount) return;
            string key = name + "/" + phase + "/" + mount.GetInstanceID();
            GameObject go;
            if (!loops.TryGetValue(key, out go)) return;
            if (go) { go.SetActive(false); Object.Destroy(go); }
            loops.Remove(key);
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            if (relit) lamplight = Vector3.one;
            if (bursts) { bursts.gameObject.SetActive(false); Object.Destroy(bursts.gameObject); }
            foreach (var go in loops.Values) if (go) { go.SetActive(false); Object.Destroy(go); }
            loops.Clear();
            foreach (var rig in rigs.Values) rig?.Dispose();
            rigs.Clear();
            foreach (var prop in heldProps) if (prop) Object.Destroy(prop.gameObject);
            heldProps.Clear();
            if (--users == 0)
            {
                if (sharedFx) sharedFx.Unload(true);
                if (sharedAnimation) sharedAnimation.Unload(true);
                sharedFx = sharedAnimation = null;
            }
            fx = animation = null;
            prefabs.Clear();
            clips.Clear();
            loaded.Clear();
        }
    }

    internal sealed class MoonwatchPose : MonoBehaviour
    {
        private AnimationClip motion;
        private float elapsed, until;

        private GameObject bell, film;

        internal void HoldFilm(CharacterMainControl actor)
        {
            if (!bell)
                foreach (var node in actor.characterModel.GetComponentsInChildren<Transform>(true))
                    if (node.name == "mw_arrival_bell") { bell = node.gameObject; break; }
            if (!bell) return;
            if (!film) film = MoonwatchModels.Film(bell.transform.parent, actor);
            if (!film) return;
            bell.SetActive(false);
            film.SetActive(true);
        }

        private void RestoreBell()
        {
            if (film) film.SetActive(false);
            if (bell) bell.SetActive(true);
        }

        private void OnDisable()
        {
            RestoreBell();
            motion = null;
        }

        internal void StartClip(AnimationClip clip, float duration)
        {
            RestoreBell();
            elapsed = 0;
            until = duration > 0 ? duration : clip.length;
            motion = clip;
            enabled = true;
        }

        private void LateUpdate()
        {
            if (!motion || elapsed >= until) { enabled = false; return; }
            motion.SampleAnimation(gameObject, elapsed % motion.length);
            elapsed += Time.deltaTime;
        }
    }
}
