// ============================================================================
// StormArmsParts.cs - 从岚使身上借来的那几件模型（链节、钩子、车头），和武器自己的声音
// ============================================================================
// 拿到手里才借，放下、特效也演完了才还；缺一件就抛异常，这把枪那一招不演，不拿别的东西顶替。
// 声音用仓库里已有的真实录音：吊机链子、套索收紧、捕兽夹、手推车，还有水墨那一套钟鼓。
// ============================================================================

using System;
using System.IO;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormArmsParts : IDisposable
    {
        private readonly Mesh[] meshes;
        private readonly Material skin;
        private int leases;

        /// <summary>skinned 是带贴图的那一件（一只岚使身上几件共用一张）。</summary>
        internal StormArmsParts(StormEnvoyKind kind, string skinned, params string[] files)
        {
            string folder = StormEnvoyBody.Folder + StormEnvoyRules.Ids[(int)kind] + "/";
            meshes = new Mesh[files.Length];
            try
            {
                skin = Take(folder + skinned).GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
                for (int i = 0; i < files.Length; i++) meshes[i] = Take(folder + files[i]).GetComponentInChildren<MeshFilter>(true).sharedMesh;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        private GameObject Take(string file)
        {
            GameObject template = BestiaryBodyAssets.AcquireFile(file + BestiaryBodyAssets.PartExtension);
            leases++;
            return template;
        }

        /// <summary>摆一件出来，挂在 parent 下面。</summary>
        internal Transform Put(Transform parent, int part, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = meshes[part];
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = skin;
            StormFx.Shadow(r);
            return go.transform;
        }

        public void Dispose()
        {
            for (; leases > 0; leases--) BestiaryBodyAssets.Release();
        }
    }

    internal static class StormArmsSound
    {
        internal const string ChainOut = "Moonwatch/sfx_mw_crane_chain.wav", ChainYank = "Moonwatch/sfx_mw_lasso_yank.wav", ChainBite = "Moonwatch/sfx_mw_trap_snap.wav",
            RailLay = "Moonwatch/sfx_mw_zip_latch.wav", RailRun = "LastShift/trolley_shove.wav", RailRam = "Moonwatch/sfx_mw_pounce_land.wav",
            SailSwing = "Moonwatch/sfx_mw_leaves.wav";

        internal static void Play(string file, Vector3 at)
        {
            try
            {
                var emitter = new GameObject("BossRush_StormArmsSfx");
                emitter.transform.position = at;
                string path = Path.Combine(ModBehaviour.GetModPath(), "Assets", "Sounds", file.Replace('/', Path.DirectorySeparatorChar));
                BossRushInkSkin.PlaySfxAtPath(file, emitter, path);
                UnityEngine.Object.Destroy(emitter, 6f);
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormArms] [WARNING] 声音: " + e.Message); }
        }
    }
}
