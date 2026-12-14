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
        private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> loops = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        private readonly HashSet<string> loaded = new HashSet<string>();
        private AssetBundle fx, animation;

        internal MoonwatchShow(Transform world)
        {
            root = world;
            fx = Load("moonwatch_fx");
            animation = Load("moonwatch_anim");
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
        }

        private GameObject Source(string name)
        {
            if (!fx) return null;
            GameObject original;
            if (!prefabs.TryGetValue(name, out original))
            {
                original = fx.LoadAsset<GameObject>("assets/moonwatchfx/prefabs/fx_mw_" + name + ".prefab");
                prefabs[name] = original;
            }
            return original;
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
            var effect = Object.Instantiate(original, at, rotation, mount ? mount : root);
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
            foreach (var light in effect.GetComponentsInChildren<Light>()) Object.Destroy(light, .24f);
            return effect;
        }

        internal GameObject Cue(string name, int phase, Vector3 point, float duration = 6)
        {
            var go = Spawn(name, phase, null, point, Quaternion.identity);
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
            foreach (var go in loops.Values) if (go) Object.Destroy(go);
            loops.Clear();
            if (fx) fx.Unload(true);
            if (animation) animation.Unload(true);
            prefabs.Clear();
            clips.Clear();
            loaded.Clear();
        }
    }

    internal sealed class MoonwatchPose : MonoBehaviour
    {
        private AnimationClip motion;
        private float elapsed, until;

        internal void StartClip(AnimationClip clip, float duration)
        {
            elapsed = 0;
            until = duration > 0 ? duration : clip.length;
            motion = clip;
            enabled = true;
        }

        private void LateUpdate()
        {
            if (!motion || elapsed >= until) { enabled = false; motion = null; return; }
            motion.SampleAnimation(gameObject, elapsed % motion.length);
            elapsed += Time.deltaTime;
        }
    }
}
