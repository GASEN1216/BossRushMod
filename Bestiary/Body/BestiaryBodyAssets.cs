// ============================================================================
// BestiaryBodyAssets.cs - 巢穴主自制身体的模型模板与租约（按需读、最后一具身体撤掉后全部销毁）
// ============================================================================
// 资源：<Mod 根>/Assets/Bestiary/Bodies/<家族 id>/part_NN.brcm，由 tools/bestiary_body_mesh.py（Blender）与
//   tools/bestiary_body_pack.py 从 Tripo 模型离线切块打包；格式同收集品陈列模型，用 CollectibleShowcaseModels.Parse 读，
//   材质复制官方奖杯的 SodaLit（与收集品同一个模板）只换 _MainTex。不打 AssetBundle、不经作者工程，所以不碰 URP 变体剥离。
// part_00 带整张贴图，其余部件只带 4×4 占位贴图（读完即销毁）：一只巢穴主的部件共用 part_00 那张贴图做的一份材质。
// 部件摆法按运动原型推，与 tools/bestiary_body_mesh.py 的 split() 一致，不读额外的布局文件：
//   分节第 i 节 z = BestiaryBodyGaits.SegmentZ(i, n)（part_00 是头、在最前）；叠罗汉第 i 层 y = 下面各层网格包围盒顶的累加；其余在原点。
//   部件数：弹跳 / 悬浮 / 钻地恰好 1 块，分节与叠罗汉 2–12 块（按文件连号数）。
// 模板挂在一个停用的 DontDestroyOnLoad 根下（照 CollectibleShowcaseModels）：模板自身 activeSelf 为真，BestiaryBody 复制到受击壳下就显示。
// 缺文件、格式不对、部件数不对、拿不到官方材质：硬失败（这只巢穴主不刷，记一次警告），不退回官方外形或简化外形（owner 否决着色器降级）。
// 不在运行时查找：只按约定路径读文件、按下标取子物体。
// 2026-12-02 招牌件借用：AcquireFile 把 Mod 根下任意一个 .brcm（收集品陈列模型）借成单块模板，同一套租约与销毁（BestiaryProps）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryBodyAssets
    {
        internal const string BodiesRelativeDir = "Assets/Bestiary/Bodies";
        internal const string PartPrefix = "part_", PartExtension = ".brcm";
        internal const int MinParts = 1, MaxParts = 12;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static readonly List<UnityEngine.Object> ownedObjects = new List<UnityEngine.Object>();
        private static GameObject templateRoot;
        private static int references;
        /// <summary>最近一次失败的原因（F3 读数与全自动验收读回；成功时为空）。</summary>
        internal static string LastFailure;

        internal static string PartPath(string modPath, string familyId, int index)
        {
            return Path.Combine(modPath, BodiesRelativeDir, familyId, PartPrefix + index.ToString("00") + PartExtension);
        }

        /// <summary>发布模型的完整部件数，与切块工具的 SEGMENTS、LAYERS 一致。</summary>
        internal static bool PartCountFits(BestiaryBodyKind kind, int count)
        {
            if (count < MinParts || count > MaxParts) return false;
            if (kind == BestiaryBodyKind.Segmented) return count == 5;
            if (kind == BestiaryBodyKind.Stack) return count == 3;
            return count == 1;
        }

        /// <summary>借一具身体的模板：成功时租约 +1（之后必须 Release 一次）；失败抛出带原因的异常，不加租约。</summary>
        internal static GameObject Acquire(string familyId, BestiaryBodyKind kind)
        {
            return AcquireCore(familyId, kind, null);
        }

        /// <summary>借 Mod 根下一个 .brcm 文件（相对路径，如收集品陈列模型）做单块模板；租约同 Acquire。</summary>
        internal static GameObject AcquireFile(string relativePath)
        {
            return AcquireCore("file:" + relativePath, BestiaryBodyKind.Bounce, relativePath);
        }

        /// <summary>静态合形碰撞要保留 CPU 顶点，与纯显示版分开缓存。</summary>
        internal static GameObject AcquireColliderFile(string relativePath)
        {
            return AcquireCore("solid:" + relativePath, BestiaryBodyKind.Bounce, relativePath, true);
        }

        private static GameObject AcquireCore(string key, BestiaryBodyKind kind, string file, bool readable = false)
        {
            try
            {
                GameObject template;
                if (!templates.TryGetValue(key, out template) || template == null)
                {
                    template = Build(key, kind, file, readable);
                    templates[key] = template;
                }
                references++;
                LastFailure = null;
                return template;
            }
            catch (Exception e)
            {
                LastFailure = e.Message;
                if (references == 0) ResetStaticCaches();
                throw;
            }
        }

        private static Transform TemplateRoot()
        {
            if (templateRoot == null)
            {
                templateRoot = new GameObject("BossRush_BestiaryBodyTemplates");
                templateRoot.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(templateRoot);
                templateRoot.hideFlags = HideFlags.HideAndDontSave;
            }
            return templateRoot.transform;
        }

        /// <summary>读一只巢穴主的全部部件、拼成模板（file 非空时只读这一个文件）。半路失败时把这次建的网格、贴图、材质、物体全部销毁再抛出。</summary>
        private static GameObject Build(string familyId, BestiaryBodyKind kind, string file, bool readable)
        {
            string modPath = ModBehaviour.GetModPath();
            if (string.IsNullOrEmpty(modPath)) throw new InvalidOperationException("bestiary_body_mod_path_missing");
            int count = 0;
            if (file != null) count = File.Exists(BossRushPacks.AssetPath(file)) ? 1 : 0;
            else while (count <= MaxParts && File.Exists(PartPath(modPath, familyId, count))) count++;
            if (count == 0) throw new InvalidDataException("bestiary_body_files_missing_" + familyId);
            if (!PartCountFits(kind, count)) throw new InvalidDataException("bestiary_body_part_count_" + familyId + "_" + count);
            if (!SystemInfo.SupportsTextureFormat(TextureFormat.DXT1)) throw new NotSupportedException("bestiary_body_dxt1_unsupported");

            var created = new List<UnityEngine.Object>();
            GameObject root = null;
            try
            {
                var meshes = new Mesh[count];
                Material material = null;
                for (int i = 0; i < count; i++)
                {
                    Mesh mesh;
                    Texture2D texture;
                    string path = file != null ? BossRushPacks.AssetPath(file) : PartPath(modPath, familyId, i);
                    bool ok = CollectibleShowcaseModels.Parse(File.ReadAllBytes(path), "Bestiary_" + familyId + "_" + i, out mesh, out texture, readable);
                    if (mesh != null) created.Add(mesh);
                    if (!ok || mesh == null || texture == null)
                    {
                        if (texture != null) UnityEngine.Object.Destroy(texture);
                        throw new InvalidDataException("bestiary_body_part_unreadable_" + familyId + "_" + i);
                    }
                    meshes[i] = mesh;
                    if (i > 0) { UnityEngine.Object.Destroy(texture); continue; }   // 占位贴图：部件共用 part_00 的材质
                    created.Add(texture);
                    Material official = CollectibleShowcaseModels.MaterialTemplate();
                    if (official == null) throw new InvalidOperationException("bestiary_body_material_template_missing");
                    material = new Material(official);
                    created.Add(material);
                    material.name = "BossRush_BestiaryBody_" + familyId;
                    material.mainTexture = texture;
                    if (material.HasProperty(MainTexId)) material.SetTexture(MainTexId, texture);
                    if (material.shader == null || !material.shader.isSupported) throw new NotSupportedException("bestiary_body_material_unsupported_" + familyId);
                }

                root = new GameObject("BossRush_BestiaryBodyTemplate_" + familyId);
                root.transform.SetParent(TemplateRoot(), false);
                float stackY = 0f;
                for (int i = 0; i < count; i++)
                {
                    GameObject part = new GameObject(PartPrefix + i.ToString("00"));
                    part.transform.SetParent(root.transform, false);
                    if (kind == BestiaryBodyKind.Segmented) part.transform.localPosition = new Vector3(0f, 0f, BestiaryBodyGaits.SegmentZ(i, count));
                    else if (kind == BestiaryBodyKind.Stack) { part.transform.localPosition = new Vector3(0f, stackY, 0f); stackY += meshes[i].bounds.max.y; }
                    part.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                    part.AddComponent<MeshRenderer>().sharedMaterial = material;
                }
                ownedObjects.AddRange(created);
                return root;
            }
            catch
            {
                for (int i = 0; i < created.Count; i++) if (created[i] != null) UnityEngine.Object.Destroy(created[i]);
                if (root != null) UnityEngine.Object.Destroy(root);
                throw;
            }
        }

        /// <summary>整趟都会反复借模板的地图先占一份租约（离图时 Release 一次）：场上最后一件撤掉时不清模板，下一批不用重新读盘。</summary>
        internal static void Hold()
        {
            references++;
        }

        internal static void Release()
        {
            if (references > 0) references--;
            if (references == 0) ResetStaticCaches();
        }

        /// <summary>模块销毁与最后一具身体撤掉时：销毁模板、网格、贴图与材质（此时已没有身体在用它们）。</summary>
        internal static void ResetStaticCaches()
        {
            templates.Clear();
            for (int i = 0; i < ownedObjects.Count; i++) if (ownedObjects[i] != null) UnityEngine.Object.Destroy(ownedObjects[i]);
            ownedObjects.Clear();
            if (templateRoot != null) UnityEngine.Object.Destroy(templateRoot);
            templateRoot = null;
            references = 0;
        }
    }
}
