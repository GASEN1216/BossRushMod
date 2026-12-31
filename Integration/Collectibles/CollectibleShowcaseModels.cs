// ============================================================================
// CollectibleShowcaseModels.cs - 收集品的 3D 模型（官方陈列柜、地上掉落都显示这件东西本身）
// ============================================================================
// owner 2026-11-19：「要的」——让收集品能摆上官方陈列柜（Showcase01，12 个位全要「展示品」ShowCase 标签），
// 模型用 owner 的 Tripo 账号按稀有度生成（tools/collectible_showcase_mesh.py + collectible_showcase_pack.py）。
//
// 官方怎么摆：Showcase.RefreshSlot 调 ItemGraphicInfo.CreateAGraphic(物品, 展示位, snapToGround, useSpriteIfNoGraphic: false)，
// 物品没有 ItemGraphic 就什么都不摆；地上掉落（InteractablePickup）、作物、鱼缸也都经 CreateAGraphic。
// 所以只在 CreateAGraphic 前置补丁（CollectibleShowcasePatch）里按需给收集品挂模板，挂到实例和 prefab 上，后续实例直接带着。
//
// 模板（照官方 IG_Luxury_Trophy 的结构：根挂 ItemGraphicInfo，子物体 GroundPoint 在底面，网格在另一个子物体，图层 0）：
//   - 有 Assets/Collectibles/Models/<key>.brcm：网格 + DXT1 贴图，材质复制官方奖杯（TypeID 111）的 SodaLit 材质只换 _MainTex，
//     质感与原版摆件一致（_Color 0.59、无金属度）；
//   - 没有或读坏了：退回官方图标立牌（ItemGraphicInfo.spriteGraphicPfb 的复制品，换成这件的图标），陈列柜里至少看得到东西。
// 模板挂在一个停用的 DontDestroyOnLoad 根下：模板自身 activeSelf 为真，复制出来的实例换了父物体就显示，模板本身不显示。
// .brcm 是离线压好的原始数据，运行时只做内存拷贝（不解码图片、不留 CPU 副本）；第一次用到某件时才读，不用不占内存（§4.12）。
// 6–8 档的模型模板另挂特效锚点（CollectibleShowcaseFx：光晕、符文环、光柱、金点、星芒、扫光环、点光，8 档浮空自转），
// 只在实例进了镜头时才建特效；图标立牌兜底不挂。
// 模块销毁时 ResetStaticCaches 先拆活着的特效，再销毁模板、网格、贴图与材质。
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class CollectibleShowcaseModels
    {
        internal const string ModelFolder = "Assets/Collectibles/Models/";
        /// <summary>官方奖杯（Trophy）：它的展示模型用 SodaCraft/SodaLit、贴图在 _MainTex，复制它的材质当模板。</summary>
        internal const int OfficialMaterialTemplateTypeId = 111;
        private const uint BrcmMagic = 0x4D435242; // 'BRCM'
        private const int MaxVertices = 65535 * 2;

        private static readonly Dictionary<int, ItemGraphicInfo> templates = new Dictionary<int, ItemGraphicInfo>();
        private static readonly HashSet<int> unavailable = new HashSet<int>();
        private static readonly List<UnityEngine.Object> ownedObjects = new List<UnityEngine.Object>();
        private static GameObject templateRoot;
        private static Material cachedMaterialTemplate;
        private static readonly FieldInfo ItemGraphicField =
            typeof(Item).GetField("itemGraphic", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>配置收集品 prefab 时清掉克隆源带来的模型（否则地上掉落会长成便携安全区装置一类），交给按需挂载。</summary>
        internal static void ClearInheritedGraphic(Item item)
        {
            if (item == null || ItemGraphicField == null) return;
            ItemGraphicInfo current = item.ItemGraphic;
            if (current == null) return;
            ItemGraphicInfo ours;
            if (templates.TryGetValue(item.TypeID, out ours) && ours == current) return;
            try { ItemGraphicField.SetValue(item, null); }
            catch (Exception e) { ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 清除继承模型失败 " + item.TypeID + ": " + e.Message); }
        }

        // 这些随身物品只复用陈列模型格式，不登记收藏册、不参与陈列特效或图标立牌兜底。
        internal static string ExtraModel(int typeId)
        {
            if (typeId == BossRushItemIds.RandomTeleportPotion) return "random_teleport_potion";
            if (typeId == BossRushItemIds.MyriadDrumToken) return "myriad_drum_token";
            if (typeId == BossRushItemIds.MyriadKuangPlaque) return "myriad_kuang_plaque";
            if (!MoonwatchRaidScene.Enabled) return null;
            switch (typeId)
            {
                case BossRushItemIds.MoonwatchDamAccessCard: return "mw_access_card";
                case BossRushItemIds.MoonwatchDamArmoryKey: return "mw_armory_key";
                case BossRushItemIds.MoonwatchSealedFilmCanister: return "mw_film_canister";
                case BossRushItemIds.MoonwatchLocationClaimSlip: return "mw_claim_slip";
                case BossRushItemIds.MoonwatchMasterNegativeReel: return "mw_master_negative";
                case BossRushItemIds.MoonwatchUncutFinalReel: return "mw_uncut_reel";
                case BossRushItemIds.MoonwatchFreightLiftCrank: return "mw_lift_crank";
                case BossRushItemIds.MoonwatchBreakerBlade: return "mw_breaker_blade";
                case BossRushItemIds.MoonwatchPressureLance: return "mw_pressure_lance";
                case BossRushItemIds.MoonwatchArrivalBell: return "mw_arrival_bell";
                case BossRushItemIds.MoonwatchFloodLifeVest: return "mw_flood_vest";
                case BossRushItemIds.MoonwatchAshTreads: return "mw_ash_treads";
                case BossRushItemIds.MoonwatchBearTrap: return "mw_bear_trap_closed";
                case BossRushItemIds.MoonwatchBambooBasket: return "mw_bamboo_basket";
                case BossRushItemIds.MoonwatchGuideBullhorn: return "mw_guide_bullhorn";
                case BossRushItemIds.MoonwatchLunarGoggles: return "mw_lunar_goggles";
                default: return null;
            }
        }

        /// <summary>CreateAGraphic 前置补丁调用：只在官方首次请求时建模板，实例与 prefab 共用。</summary>
        internal static void EnsureGraphic(Item item)
        {
            if (item == null || ItemGraphicField == null || item.ItemGraphic != null) return;
            // 万间这两件实物属于核心；未安装收藏册时由装备静态清理链回收模板。
            if (CollectiblesRuntimeModule.Current == null && item.TypeID != BossRushItemIds.MyriadDrumToken &&
                item.TypeID != BossRushItemIds.MyriadKuangPlaque) return;
            CollectibleDefinition def = CollectibleCatalog.Get(item.TypeID);
            string extra = def == null ? ExtraModel(item.TypeID) : null;
            if (def == null && extra == null) return;
            ItemGraphicInfo template = GetTemplate(def, item, extra);
            if (template == null) return;
            Assign(item, template);
            Item prefab = null;
            try { prefab = ItemAssetsCollection.GetPrefab(item.TypeID); }
            catch (Exception) { /* prefab 取不到就只挂实例 */ }
            if (prefab != null && prefab != item && prefab.ItemGraphic == null) Assign(prefab, template);
        }

        private static void Assign(Item item, ItemGraphicInfo template)
        {
            try { ItemGraphicField.SetValue(item, template); }
            catch (Exception e) { ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 挂模型失败 " + item.TypeID + ": " + e.Message); }
        }

        /// <summary>这件收集品有没有随包的模型文件（守卫与 F3 用；不读文件内容）。</summary>
        internal static bool HasModelFile(CollectibleDefinition def)
        {
            string path = ModelPath(def?.Key);
            return path != null && File.Exists(path);
        }

        private static string ModelPath(string key)
        {
            return string.IsNullOrEmpty(key) ? null : BossRushPacks.AssetPath(ModelFolder + key + ".brcm");
        }

        private static ItemGraphicInfo GetTemplate(CollectibleDefinition def, Item item, string extra)
        {
            ItemGraphicInfo template;
            if (templates.TryGetValue(item.TypeID, out template))
            {
                if (template != null) return template;
                templates.Remove(item.TypeID);
            }
            if (unavailable.Contains(item.TypeID)) return null;
            template = extra == null ? BuildModelTemplate(def) ?? BuildStandeeTemplate(def, item)
                : LoadModel(extra, null, MoonwatchModels.IsFullSize(extra) ? MoonwatchModels.Folder : ModelFolder);
            if (template == null) { unavailable.Add(item.TypeID); return null; }
            templates[item.TypeID] = template;
            return template;
        }

        internal static Transform TemplateRoot()
        {
            if (templateRoot == null)
            {
                templateRoot = new GameObject("BossRush_CollectibleGraphicTemplates");
                templateRoot.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(templateRoot);
                templateRoot.hideFlags = HideFlags.HideAndDontSave;
            }
            return templateRoot.transform;
        }

        // ---------------- 模型模板 ----------------

        private static ItemGraphicInfo BuildModelTemplate(CollectibleDefinition def)
        {
            return LoadModel(def.Key, model =>
            {
                CollectibleShowcaseFxAnchor.AttachToTemplate(model, def.Quality);
            });
        }

        private static ItemGraphicInfo LoadModel(string key, Action<GameObject> attach, string folder = ModelFolder)
        {
            string path = folder == ModelFolder ? ModelPath(key) : BossRushPacks.AssetPath(folder + key + ".brcm");
            if (path == null || !File.Exists(path)) return null;
            if (!SystemInfo.SupportsTextureFormat(TextureFormat.DXT1)) return null;
            Mesh mesh = null;
            Texture2D texture = null;
            Material material = null, glass = null;
            GameObject root = null;
            try
            {
                bool bottle = key == "myriad_house_bottle";
                if (!Parse(File.ReadAllBytes(path), key, out mesh, out texture, bottle)) throw new InvalidDataException("模型文件格式不对");
                material = CreateMaterial(texture, key);
                if (material == null) throw new InvalidOperationException("拿不到官方摆件材质");

                if (bottle) glass = BottleGlass(mesh);
                root = new GameObject("IG_BossRush_Collectible_" + key);
                root.transform.SetParent(TemplateRoot(), false);
                GameObject ground = new GameObject("GroundPoint");
                ground.transform.SetParent(root.transform, false);
                GameObject model = new GameObject("Model");
                model.transform.SetParent(root.transform, false);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = model.AddComponent<MeshRenderer>();
                if (glass) renderer.sharedMaterials = new[] { material, glass };
                else renderer.sharedMaterial = material;
                // 6–8 档：模型上挂特效锚点，随官方复制到每个实例，进了镜头才建特效（CollectibleShowcaseFx）。
                attach?.Invoke(model);
                ItemGraphicInfo info = root.AddComponent<ItemGraphicInfo>();
                info.groundPoint = ground.transform;   // 模型原点就在底面中心，贴地不用再偏移
                ownedObjects.Add(mesh);
                ownedObjects.Add(texture);
                ownedObjects.Add(material);
                if (glass) ownedObjects.Add(glass);
                return info;
            }
            catch (Exception e)
            {
                if (root != null) UnityEngine.Object.Destroy(root);
                if (glass != null) UnityEngine.Object.Destroy(glass);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
                if (texture != null) UnityEngine.Object.Destroy(texture);
                if (material != null) UnityEngine.Object.Destroy(material);
                Debug.LogWarning(CollectibleTuning.LogPrefix + "物品模型读取失败 " + key + ": " + e.Message);
                return null;
            }
        }

        // 仅万间「瓶子里的楼」。BRCM 本身不变：U=65535 的末段是玻璃，V 记录沿瓶壁的反光强度。
        // 先画不透明木楼，再只画凸瓶壳朝外一面。两个子网格共用一个渲染器，陈列特效与地面定位仍读整体。
        private static Material BottleGlass(Mesh mesh)
        {
            var uv = mesh.uv;
            var colors = new Color32[mesh.vertexCount];
            var tris = mesh.triangles;
            int cut = 0;
            while (cut < tris.Length && uv[tris[cut]].x < 1f) cut++;
            if (cut == 0 || cut % 3 != 0 || cut == tris.Length)
                throw new InvalidDataException("瓶壁没有独立三角面");
            for (int i = cut; i < tris.Length; i++)
                if (uv[tris[i]].x < 1f) throw new InvalidDataException("瓶壁与木楼共用顶点");
            for (int i = 0; i < colors.Length; i++)
            {
                if (uv[i].x < 1f) { colors[i] = Color.white; continue; }
                float light = uv[i].y;
                if (light < .07f || light > .75f) throw new InvalidDataException("瓶壁透光范围错误");
                colors[i] = new Color(.38f + .82f * light, .81f + .24f * light, .78f + .30f * light, light);
            }
            mesh.colors32 = colors;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tris, 0, cut, 0, false);
            mesh.SetTriangles(tris, cut, tris.Length - cut, 1, false);
            mesh.UploadMeshData(true);
            var source = BossRushFxMaterials.Get(BossRushFxBlend.Alpha, Texture2D.whiteTexture);
            if (!source || !source.HasProperty("_Cull") || !source.HasProperty("_ZWrite"))
                throw new InvalidOperationException("缺少瓶壁透明材质");
            var glass = new Material(source);
            glass.name = "BossRush_Myriad_HouseGlass";
            glass.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            glass.SetFloat("_ZWrite", 0);
            glass.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 1;
            return glass;
        }

        private static Material CreateMaterial(Texture2D texture, string key)
        {
            Material template = MaterialTemplate();
            if (template == null) return null;
            Material material = new Material(template);
            material.name = "BossRush_Collectible_" + key;
            material.mainTexture = texture;
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            return material;
        }

        /// <summary>官方奖杯的 SodaLit 材质（共用的官方资源，只读、不销毁）。百兽志巢穴主身体（BestiaryBodyAssets）也复制它当模板。</summary>
        internal static Material MaterialTemplate()
        {
            if (cachedMaterialTemplate != null) return cachedMaterialTemplate;
            try
            {
                Item trophy = ItemAssetsCollection.GetPrefab(OfficialMaterialTemplateTypeId);
                ItemGraphicInfo graphic = trophy != null ? trophy.ItemGraphic : null;
                Renderer renderer = graphic != null ? graphic.GetComponentInChildren<Renderer>(true) : null;
                cachedMaterialTemplate = renderer != null ? renderer.sharedMaterial : null;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 读官方奖杯材质失败: " + e.Message);
            }
            return cachedMaterialTemplate;
        }

        /// <summary>单个模型的托管数据。后台解码不访问场景，也不持有需要主线程销毁的资源。</summary>
        internal sealed class DecodedModel
        {
            internal Vector3[] Vertices, Normals;
            internal Vector2[] UV;
            internal int[] Indices;
            internal int Size, MipCount;
            /// <summary>1 DXT1（底色）、2 DXT5（金属度与光滑度）、3 BC5（法线）。后两种只有百兽厅的地景在用。</summary>
            internal int Format;
            /// <summary>贴图字节就留在读进来的文件缓冲里，不另拷一份；上传时按偏移直接喂给贴图。</summary>
            internal byte[] TextureSource;
            internal int TextureOffset, TextureLength;
        }

        /// <summary>单件物品仍可同步创建。百兽厅批量加载会分开调 Decode 和 Upload。</summary>
        internal static bool Parse(byte[] data, string name, out Mesh mesh, out Texture2D texture, bool readable = false)
        {
            mesh = null;
            texture = null;
            DecodedModel model = Decode(data);
            if (model == null) return false;
            Upload(model, name, out mesh, out texture, readable);
            return true;
        }

        private static int UInt16At(byte[] data, int offset)
        {
            return data[offset] | (data[offset + 1] << 8);
        }

        /// <summary>
        /// 解析 .brcm（布局见 tools/collectible_showcase_pack.py）。只用托管数组与向量值类型。
        /// 返回的模型一直引用 <paramref name="data"/>（贴图字节不再另拷），上传前调用方不能改写或复用这块缓冲。
        /// </summary>
        internal static DecodedModel Decode(byte[] data)
        {
            if (data == null || data.Length < 64) return null;
            Vector3[] vertices;
            Vector3[] normals;
            Vector2[] uvs;
            int[] indices;
            int width, height, mipCount, format;
            int textureOffset, textureLength;
            using (MemoryStream stream = new MemoryStream(data, false))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                if (reader.ReadUInt32() != BrcmMagic || reader.ReadInt32() != 1) return null;
                int vertexCount = reader.ReadInt32();
                int indexCount = reader.ReadInt32();
                int indexBits = reader.ReadInt32();
                if (vertexCount < 3 || vertexCount > MaxVertices || indexCount < 3 || indexCount % 3 != 0) return null;
                if (indexBits != 16 && indexBits != 32) return null;
                Vector3 min = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                Vector3 max = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                Vector3 span = max - min;
                long needed = (long)vertexCount * 14 + (long)indexCount * (indexBits / 8);
                int padding = indexBits == 16 && indexCount % 2 == 1 ? 2 : 0;
                if (stream.Length - stream.Position < needed + padding + 20) return null;

                // 一次核对全部长度，直接读小端顶点和索引，避免每个分量都调用 BinaryReader。
                int offset = (int)stream.Position;
                vertices = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++, offset += 6)
                {
                    vertices[i] = new Vector3(
                        min.x + UInt16At(data, offset) / 65535f * span.x,
                        min.y + UInt16At(data, offset + 2) / 65535f * span.y,
                        min.z + UInt16At(data, offset + 4) / 65535f * span.z);
                }
                normals = new Vector3[vertexCount];
                for (int i = 0; i < vertexCount; i++, offset += 4)
                {
                    Vector3 n = new Vector3(unchecked((sbyte)data[offset]) / 127f,
                        unchecked((sbyte)data[offset + 1]) / 127f, unchecked((sbyte)data[offset + 2]) / 127f);
                    normals[i] = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.up;
                }
                uvs = new Vector2[vertexCount];
                for (int i = 0; i < vertexCount; i++, offset += 4)
                    uvs[i] = new Vector2(UInt16At(data, offset) / 65535f, UInt16At(data, offset + 2) / 65535f);
                indices = new int[indexCount];
                int stride = indexBits / 8;
                for (int i = 0; i < indexCount; i++, offset += stride)
                {
                    int index = UInt16At(data, offset);
                    if (indexBits == 32) index |= UInt16At(data, offset + 2) << 16;
                    if (index < 0 || index >= vertexCount) return null;
                    indices[i] = index;
                }
                stream.Position = offset + padding;

                width = reader.ReadInt32();
                height = reader.ReadInt32();
                mipCount = reader.ReadInt32();
                format = reader.ReadInt32();
                int textureBytes = reader.ReadInt32();
                if (format < 1 || format > 3 || width < 4 || width > 2048 || height != width || mipCount < 1 || mipCount > 12) return null;
                if (textureBytes != BlockBytes(width, height, mipCount, format == 1 ? 8 : 16) || stream.Length - stream.Position != textureBytes) return null;
                // 上面已核对贴图块正好占到文件末尾：记下位置就够了，不用 ReadBytes 再拷一份。
                textureOffset = (int)stream.Position;
                textureLength = textureBytes;
            }
            return new DecodedModel
            {
                Vertices = vertices, Normals = normals, UV = uvs, Indices = indices,
                Size = width, MipCount = mipCount, Format = format,
                TextureSource = data, TextureOffset = textureOffset, TextureLength = textureLength
            };
        }

        /// <summary>在 Unity 主线程创建网格与贴图，由调用方管理资源寿命。</summary>
        internal static void Upload(DecodedModel model, string name, out Mesh mesh, out Texture2D texture, bool readable = false, bool tangents = false)
        {
            // 贴图是按指针喂的，原生层不认数组边界：先核对贴图块整个落在缓冲里，再建任何 Unity 对象。
            // Decode 出来的模型一定对得上；对不上说明模型被别处改过，抛托管异常，不让它越界读。
            byte[] source = model.TextureSource;
            if (source == null || model.TextureOffset < 0 || model.TextureLength <= 0 || model.TextureOffset > source.Length - model.TextureLength)
                throw new InvalidDataException("模型贴图块不在文件缓冲里：" + name);
            mesh = new Mesh();
            mesh.name = "BossRush_Collectible_" + name;
            if (model.Vertices.Length > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = model.Vertices;
            mesh.normals = model.Normals;
            mesh.uv = model.UV;
            mesh.triangles = model.Indices;    // 赋值时 Unity 同时重算 bounds
            if (tangents) mesh.RecalculateTangents();   // 要读法线贴图的才算
            mesh.UploadMeshData(!readable);   // 当碰撞用或还要切开的网格得留着可读

            TextureFormat packed = model.Format == 2 ? TextureFormat.DXT5 : model.Format == 3 ? TextureFormat.BC5 : TextureFormat.DXT1;
            texture = new Texture2D(model.Size, model.Size, packed, model.MipCount, model.Format != 1);   // 底色是 sRGB，另两种是数据
            texture.name = "BossRush_Collectible_" + name;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 2;
            // 钉住文件缓冲，从贴图块的位置直接喂给贴图；LoadRawTextureData 当场拷进贴图，钉住只需盖住这一次调用。
            System.Runtime.InteropServices.GCHandle pinned = System.Runtime.InteropServices.GCHandle.Alloc(
                source, System.Runtime.InteropServices.GCHandleType.Pinned);
            try { texture.LoadRawTextureData(IntPtr.Add(pinned.AddrOfPinnedObject(), model.TextureOffset), model.TextureLength); }
            finally { pinned.Free(); }
            texture.Apply(false, true);
        }

        private static int BlockBytes(int width, int height, int mipCount, int block)
        {
            int total = 0;
            for (int i = 0; i < mipCount; i++)
            {
                int w = Math.Max(1, width >> i), h = Math.Max(1, height >> i);
                total += Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * block;
            }
            return total;
        }

        // ---------------- 图标立牌（兜底） ----------------

        private static ItemGraphicInfo BuildStandeeTemplate(CollectibleDefinition def, Item item)
        {
            try
            {
                ItemGraphicInfo source = ItemGraphicInfo.spriteGraphicPfb;
                if (source == null) return null;
                ItemGraphicInfo standee = UnityEngine.Object.Instantiate(source, TemplateRoot(), false);
                standee.name = "IG_BossRush_CollectibleStandee_" + def.Key;
                Sprite icon = item != null ? item.Icon : null;
                if (standee.fallbackSprite != null && icon != null) standee.fallbackSprite.sprite = icon;
                return standee;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(CollectibleTuning.LogPrefix + "[WARNING] 图标立牌失败 " + def.Key + ": " + e.Message);
                return null;
            }
        }

        // ---------------- 清理 ----------------

        internal static void ResetStaticCaches()
        {
            // 先拆场景里活着的陈列特效并还原模型，再销毁模板与它们共用的网格、贴图、材质。
            CollectibleShowcaseFx.ResetStaticCaches();
            templates.Clear();
            unavailable.Clear();
            for (int i = 0; i < ownedObjects.Count; i++)
            {
                try { if (ownedObjects[i] != null) UnityEngine.Object.Destroy(ownedObjects[i]); }
                catch (Exception) { /* 销毁失败不得拖崩宿主清理链 */ }
            }
            ownedObjects.Clear();
            if (templateRoot != null)
            {
                try { UnityEngine.Object.Destroy(templateRoot); }
                catch (Exception) { /* 同上 */ }
            }
            templateRoot = null;
            cachedMaterialTemplate = null;
        }
    }
}
