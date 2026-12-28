// ============================================================================
// BestiaryProps.cs - 家族招牌件：认领时把模型挂到官方 CharacterModel 的插槽下（外观方案第二步）
// ============================================================================
// 数据：家族 props（Bestiary/BestiaryCatalogProps.cs），每件写来源、插槽、局部位置 / 旋转与大小。
// 来源（2026-12-02 起五种，原版有的先用原版、Mod 已有的不重做）：
//   tripo       Assets/Bestiary/Bodies/prop_<model>/part_00.brcm（Tripo 第四、五批，离线已做成最长边 1 米、原点底面中心），
//               经 BestiaryBodyAssets 借模板，size 就是最长边；一个模型可给两个家族共用（马灯、鱼篓）。
//               挂头插槽、背插槽的 tripo 件是换帽 / 换背包（报纸帽、安全帽、大帆布包），同 gear 一样停用同插槽官方模型。
//   body        Assets/Bestiary/Bodies/<model>/part_00.brcm（百兽志小动物身体，如云雀），同上借模板。
//   collectible Assets/Collectibles/Models/<model>.brcm（收集品陈列模型），同上借模板（BestiaryBodyAssets.AcquireFile）。
//   moonwatch   Assets/Moonwatch/Models/<model>.brcm（望月川道具模型），同上；只给地图守备用，不进家族数据表。
//   wear        官方帽、甲、眼镜、耳机只借外形（望月川的具名头目）：复制官方 ItemGraphic 的网格挂在插槽原点，槽里原来那件的模型停用，
//               护甲数值与掉落不变；同样只给地图守备用。离线核过：官方穿戴件都是「空根 + 第 0 个子物体带网格」，只有三级盔 43 多一层空壳。
//   item        官方物品：BestiaryPropLook.OfficialModel 白名单写死用展示模型还是手持模型、网格是模型根下第几个子物体（离线读出）。
//   gear        百兽志群系装备的头 / 甲模型（bestiary_gear 包，EquipmentFactory 已载入的 Bestiary<键>_Helmet / _Armor_Model），
//               离线读包核过：18 件都是「空根 + 第 0 个子物体带网格」（佩戴校准写在这个子物体上）。
//   fx          招牌特效（特效库 BestiaryFxSignature，独立的根跟着插槽走，不在插槽下建物体）：被官方迷雾藏起来时不画，
//               判据在这里给（表现层不读角色）；倒下时随 MemberDown 的 BestiaryFxShared.Release 收尾。
// 不在运行时查找：不实例化官方 / 装备预制体、不在层级里搜组件，只按写死的下标取那几个网格节点，复制网格与材质
//   （官方预制体上的脚本、灯、光晕球都不带过来）。body / collectible 的模板是 BestiaryBodyAssets 自己拼的「根 + part_NN」。
// 摆法：每件一个容器 BossRush_BestiaryProp_<model>（位置、旋转、缩放）→ 子物体 Content → 网格节点。
//   body / collectible / item 的原点和尺寸各不相同，按网格包围盒摆成「底面中心在原点、最长边 = size」（Normalize）；
//   tripo 离线已摆好，size 直接当缩放；gear 照官方 ChangeEquipmentModel 放在插槽原点不转，size 只当缩放倍数，
//   挂好后把该装备槽物品绑定的官方代理停用（HideOfficial），官方件仍在装备槽里，护甲数值与尸体箱照旧。
//   定好大小后再乘一次逐轴拉伸 fit（要套住身体的件，见 BestiaryCatalogProps 文件头）。
// 容器挂 CharacterSubVisuals、SetCharacter，渲染器进官方受击闪白与迷雾隐藏（同 DangerousPrototypeVisuals）。
// 只挂模型、不进装备槽：不改掉落、数值和 AI。插槽用官方 CharacterModel 的属性取（不按名字查找）；底模没有那个插槽就跳过这一件。
// 失败（模型缺、读不出、没载入、插槽缺、官方模型层级变了）：这一件不挂，记一次警告，角色照常（招牌件是外观，不拦刷怪）。
// ============================================================================

using System;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryProps
    {
        internal const string ModelPrefix = "prop_", InstancePrefix = "BossRush_BestiaryProp_";
        private const string HandheldAgentKey = "Handheld", ContentName = "Content";
        /// <summary>bestiary_gear 的头 / 甲模型：网格在根下第 0 个子物体（2026-12-02 用 UnityPy 读包核过 18 件）。</summary>
        private const int GearMeshChild = 0;

        /// <summary>认领时调：挂上这个家族的全部招牌件，返回挂上了几件。</summary>
        internal static int Attach(CharacterMainControl character, BestiaryFamily family)
        {
            if (family == null || family.Props.Count == 0 || character == null) return 0;
            int attached = 0;
            foreach (BestiaryPropLook look in family.Props)
            {
                try
                {
                    AttachOne(character, look);
                    attached++;
                }
                catch (Exception e)
                {
                    ModBehaviour.CriticalLog("bestiary-prop-" + family.Id + "-" + look.Model,
                        BestiaryData.LogPrefix + "招牌件未挂上 " + family.Id + " " + BestiaryPropLook.SourceName(look.Source) + ":" + look.Model + "：" + e.Message);
                }
            }
            if (attached > 0 && character.characterModel != null) character.characterModel.SyncHiddenToMainCharacter();
            return attached;
        }

        /// <summary>地图守备的写死清单用：一件的来源、模型、插槽、最长边、局部位置与旋转。</summary>
        internal static BestiaryPropLook Worn(BestiaryPropSource source, string model, BestiaryPropSocket at, float size, Vector3 position, Vector3 rotation)
        {
            return new BestiaryPropLook
            {
                Source = source, Model = model, At = at, Size = size,
                PosX = position.x, PosY = position.y, PosZ = position.z, RotX = rotation.x, RotY = rotation.y, RotZ = rotation.z,
            };
        }

        /// <summary>
        /// 不属于百兽志家族的角色按清单挂件（末班编组站、潮闸镇的守备）：来源、插槽、租约与失败口径同上，返回挂上了几件。
        /// <paramref name="tag"/> 只进日志键：同一件只警告一次。整趟都要用模型的地图先调 <see cref="BestiaryBodyAssets.Hold"/>，免得反复读盘。
        /// </summary>
        internal static int AttachAll(CharacterMainControl character, string tag, BestiaryPropLook[] looks)
        {
            if (character == null || looks == null) return 0;
            int attached = 0;
            foreach (BestiaryPropLook look in looks)
            {
                try
                {
                    AttachOne(character, look);
                    // 背上驮着东西的不再露出官方背包（只关模型，物品仍在槽里、照常掉落）。
                    if (look.At == BestiaryPropSocket.Back && look.Source != BestiaryPropSource.Tripo) HideOfficial(character, look.At);
                    attached++;
                }
                catch (Exception e)
                {
                    ModBehaviour.CriticalLog("enemy-prop-" + tag + "-" + look.Model,
                        BestiaryData.LogPrefix + "随身件未挂上 " + tag + " " + BestiaryPropLook.SourceName(look.Source) + ":" + look.Model + "：" + e.Message);
                }
            }
            if (attached > 0 && character.characterModel != null) character.characterModel.SyncHiddenToMainCharacter();
            return attached;
        }

        /// <summary>提前把这几件的模型读进来（进图读条时调，配合 <see cref="BestiaryBodyAssets.Hold"/>）；读不出的留到真挂时再记警告。</summary>
        internal static void Preload(BestiaryPropLook[] looks)
        {
            if (looks == null) return;
            foreach (BestiaryPropLook look in looks)
            {
                try
                {
                    string file = FileOf(look);
                    if (file != null) BestiaryBodyAssets.AcquireFile(file);
                    else if (look.Source == BestiaryPropSource.Tripo) BestiaryBodyAssets.Acquire(ModelPrefix + look.Model, BestiaryBodyKind.Bounce);
                    else continue;
                    BestiaryBodyAssets.Release();
                }
                catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "随身件预读失败 " + look.Model + "：" + e.Message); }
            }
        }

        /// <summary>整个模型就是一个 .brcm 文件的来源（收集品陈列模型、望月川道具模型）的相对路径；别的来源返回 null。</summary>
        private static string FileOf(BestiaryPropLook look)
        {
            if (look.Source == BestiaryPropSource.Collectible) return CollectibleShowcaseModels.ModelFolder + look.Model + ".brcm";
            if (look.Source == BestiaryPropSource.Moonwatch) return MoonwatchModels.Folder + look.Model + ".brcm";
            return null;
        }

        internal static Transform Socket(CharacterModel model, BestiaryPropSocket at)
        {
            if (model == null) return null;
            switch (at)
            {
                case BestiaryPropSocket.Face: return model.FaceMaskSocket;
                case BestiaryPropSocket.Chest: return model.ArmorSocket;
                case BestiaryPropSocket.Back: return model.BackpackSocket;
                default: return model.HelmatSocket;
            }
        }

        private static void AttachOne(CharacterMainControl character, BestiaryPropLook look)
        {
            Transform socket = Socket(character.characterModel, look.At);
            if (socket == null) throw new InvalidOperationException("socket missing: " + BestiaryPropLook.SocketName(look.At));
            switch (look.Source)
            {
                case BestiaryPropSource.Body:
                    AttachLeased(character, socket, look, BestiaryBodyAssets.Acquire(look.Model, BestiaryBodyKind.Bounce), true);
                    return;
                case BestiaryPropSource.Collectible:
                case BestiaryPropSource.Moonwatch:
                    AttachLeased(character, socket, look, BestiaryBodyAssets.AcquireFile(FileOf(look)), true);
                    return;
                case BestiaryPropSource.Item:
                    AttachOfficial(character, socket, look);
                    return;
                case BestiaryPropSource.Gear:
                    AttachGear(character, socket, look);
                    return;
                case BestiaryPropSource.Wear:
                    AttachWear(character, socket, look);
                    return;
                case BestiaryPropSource.Fx:
                    AttachFx(character, socket, look);
                    return;
                default:
                    AttachLeased(character, socket, look, BestiaryBodyAssets.Acquire(ModelPrefix + look.Model, BestiaryBodyKind.Bounce), false);
                    if (ReplacesOfficial(look)) HideOfficial(character, look.At);
                    return;
            }
        }

        /// <summary>
        /// 借来的 .brcm 模板（已加了一次租约）：复制进容器。normalize 为 false 是 Tripo 件（离线已是最长边 1 米、原点底面中心），
        /// size 直接当缩放；否则按包围盒摆正。租约随容器上的 BestiaryPropLease 还。
        /// </summary>
        private static void AttachLeased(CharacterMainControl character, Transform socket, BestiaryPropLook look, GameObject template, bool normalize)
        {
            GameObject holder;
            try
            {
                holder = new GameObject(InstancePrefix + look.Model);
                holder.AddComponent<BestiaryPropLease>();
            }
            catch
            {
                BestiaryBodyAssets.Release();
                throw;
            }
            try
            {
                holder.transform.SetParent(socket, false);
                GameObject content = UnityEngine.Object.Instantiate(template, holder.transform, false);
                content.name = ContentName;
                if (normalize) Normalize(holder.transform, content.transform, look.Size);
                else holder.transform.localScale = Vector3.one * look.Size;
                Pose(holder.transform, look);
                Bind(holder, character);
                if (look.Model == "night_subject_blindfold")
                {
                    // 布条与头顶留有空隙，俯视会看到白眼。只在布成功挂上后收起这只角色的眼睛。
                    CustomFaceInstance face = character.characterModel.CustomFace;
                    CustomFacePart eyes = face != null && face.eyePart != null ? face.eyePart.PartInstance : null;
                    if (eyes != null && !holder.transform.IsChildOf(eyes.transform))
                        holder.AddComponent<BestiaryBlindfold>().Cover(eyes.gameObject);
                }
            }
            catch
            {
                UnityEngine.Object.Destroy(holder);   // 租约随 BestiaryPropLease.OnDestroy 还
                throw;
            }
        }

        /// <summary>白名单里的官方物品：按写死的模型种类与子物体下标复制网格。官方名对不上或模型缺就抛错。</summary>
        private static void AttachOfficial(CharacterMainControl character, Transform socket, BestiaryPropLook look)
        {
            int typeId = look.TypeId;
            string key;
            bool handheld;
            int[] meshChildren;
            if (!BestiaryPropLook.OfficialModel(typeId, out key, out handheld, out meshChildren))
                throw new InvalidOperationException("official item not whitelisted " + typeId);
            Item prefab = ItemAssetsCollection.GetPrefab(typeId);
            if (prefab == null || prefab.DisplayNameRaw != key) throw new InvalidOperationException("official item unavailable " + typeId);
            Transform source = null;
            if (handheld)
            {
                ItemAgent agent = prefab.AgentUtilities != null ? prefab.AgentUtilities.GetPrefab(HandheldAgentKey) : null;
                if (agent != null) source = agent.transform;
            }
            else if (prefab.ItemGraphic != null) source = prefab.ItemGraphic.transform;
            if (source == null) throw new InvalidOperationException("official item has no model " + typeId);
            GameObject holder = BuildCopy(socket, look, source, meshChildren);
            try
            {
                Normalize(holder.transform, holder.transform.GetChild(0), look.Size);
                Pose(holder.transform, look);
                Bind(holder, character);
            }
            catch
            {
                UnityEngine.Object.Destroy(holder);
                throw;
            }
        }

        /// <summary>百兽志群系装备的头 / 甲模型（bestiary_gear 包随百兽志注册载入）。没载入就抛错，不拿别的模型顶。</summary>
        private static void AttachGear(CharacterMainControl character, Transform socket, BestiaryPropLook look)
        {
            string baseName = BestiaryItems.ModelBaseName(look.TypeId);
            ItemAgent model;
            if (baseName == null || !EquipmentFactory.TryGetLoadedModel(baseName, out model) || model == null)
                throw new InvalidOperationException("gear model not loaded " + look.Model);
            GameObject holder = BuildCopy(socket, look, model.transform, new[] { GearMeshChild });
            try
            {
                // 照官方 ChangeEquipmentModel：插槽原点、不转；网格节点带着模型自己的佩戴校准。
                holder.transform.localScale = Vector3.one * look.Size;
                Pose(holder.transform, look);
                Bind(holder, character);
            }
            catch
            {
                UnityEngine.Object.Destroy(holder);
                throw;
            }
            HideOfficial(character, look.At);
        }

        /// <summary>官方穿戴件只借外形：照官方 ChangeEquipmentModel 挂在插槽原点（pos 只用来微调眼镜这类对不上脸的件）。</summary>
        private static void AttachWear(CharacterMainControl character, Transform socket, BestiaryPropLook look)
        {
            const int nestedHelmet = 43;
            int typeId = look.TypeId;
            Item prefab = ItemAssetsCollection.GetPrefab(typeId);
            if (prefab == null || prefab.DisplayNameRaw != EnemyOutfitKit.OfficialKey(typeId) || prefab.ItemGraphic == null)
                throw new InvalidOperationException("official wear unavailable " + typeId);
            Transform source = prefab.ItemGraphic.transform;
            bool nested = typeId == nestedHelmet;
            if (nested) source = source.GetChild(0);
            GameObject holder = BuildCopy(socket, look, source, nested ? new[] { 0, 1 } : new[] { GearMeshChild });
            try
            {
                if (nested) holder.transform.GetChild(0).localPosition = source.localPosition;
                holder.transform.localScale = Vector3.one * look.Size;
                Pose(holder.transform, look);
                Bind(holder, character);
            }
            catch
            {
                UnityEngine.Object.Destroy(holder);
                throw;
            }
            HideOfficial(character, look.At);
        }

        /// <summary>招牌特效：特效库建不出来（材质不可用）就抛错，这一件不挂。</summary>
        private static void AttachFx(CharacterMainControl character, Transform socket, BestiaryPropLook look)
        {
            BestiaryFxSignatureKind kind;
            if (!BestiaryFxSignature.TryKind(look.Model, out kind)) throw new InvalidOperationException("unknown fx " + look.Model);
            BestiaryFxSignature fx = BestiaryFxSignature.Attach(kind, character.transform, socket, new Vector3(look.PosX, look.PosY, look.PosZ),
                look.Size, () => character == null || character.Hidden);
            if (fx == null) throw new InvalidOperationException("fx unavailable " + look.Model);
        }

        /// <summary>容器 + Content，再按下标把 source 根下那几个子物体的网格与材质复制过来（保留各自的局部变换）。半路失败销毁容器再抛。</summary>
        private static GameObject BuildCopy(Transform socket, BestiaryPropLook look, Transform source, int[] meshChildren)
        {
            var holder = new GameObject(InstancePrefix + look.Model);
            try
            {
                holder.transform.SetParent(socket, false);
                var content = new GameObject(ContentName).transform;
                content.SetParent(holder.transform, false);
                foreach (int index in meshChildren) CopyMesh(source, index, content);
                return holder;
            }
            catch
            {
                UnityEngine.Object.Destroy(holder);
                throw;
            }
        }

        private static void CopyMesh(Transform source, int index, Transform content)
        {
            if (index < 0 || index >= source.childCount) throw new InvalidOperationException("model layout changed: " + source.name + " has no child " + index);
            Transform node = source.GetChild(index);
            MeshFilter filter = node.GetComponent<MeshFilter>();
            MeshRenderer renderer = node.GetComponent<MeshRenderer>();
            if (filter == null || filter.sharedMesh == null || renderer == null)
                throw new InvalidOperationException("model layout changed: " + source.name + "/" + node.name + " has no mesh");
            var copy = new GameObject(node.name);
            copy.transform.SetParent(content, false);
            copy.transform.localPosition = node.localPosition;
            copy.transform.localRotation = node.localRotation;
            copy.transform.localScale = node.localScale;
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer target = copy.AddComponent<MeshRenderer>();
            target.sharedMaterials = renderer.sharedMaterials;
            target.shadowCastingMode = renderer.shadowCastingMode;
            target.receiveShadows = renderer.receiveShadows;
        }

        private static void Pose(Transform t, BestiaryPropLook look)
        {
            t.localPosition = new Vector3(look.PosX, look.PosY, look.PosZ);
            t.localRotation = Quaternion.Euler(look.RotX, look.RotY, look.RotZ);
            t.localScale = Vector3.Scale(t.localScale, new Vector3(look.FitX, look.FitY, look.FitZ));
        }

        /// <summary>按部件登记已建好的网格；SetCharacter 把它们接进官方受击闪白，并按当前显隐设图层。</summary>
        private static void Bind(GameObject prop, CharacterMainControl character)
        {
            CharacterSubVisuals visuals = prop.AddComponent<CharacterSubVisuals>();
            Transform content = prop.transform.GetChild(0);
            if (content.childCount == 0) throw new InvalidOperationException("empty prop: " + prop.name);
            for (int i = 0; i < content.childCount; i++)
            {
                MeshRenderer renderer = content.GetChild(i).GetComponent<MeshRenderer>();
                if (renderer == null) throw new InvalidOperationException("missing prop mesh: " + prop.name);
                visuals.AddRenderer(renderer);
            }
            visuals.SetCharacter(character);
        }

        /// <summary>
        /// 这一件顶替同插槽的官方帽 / 甲 / 背包外观：群系装备；挂头、背插槽的 Tripo 件；套在躯干外的衣服（IsClothing）。
        /// 腰间、胸前的小件也挂胸插槽，不顶替护甲。
        /// </summary>
        internal static bool ReplacesOfficial(BestiaryPropLook look)
        {
            if (look == null) return false;
            if (look.Source == BestiaryPropSource.Gear) return true;
            return look.IsClothing || look.Source == BestiaryPropSource.Tripo && (look.At == BestiaryPropSocket.Head || look.At == BestiaryPropSocket.Back);
        }

        // 帽子和耳机可能共用同一个 Transform。只操作官方绑定在目标物品实例上的装备代理。
        private static ItemAgent OfficialAgent(CharacterMainControl character, BestiaryPropSocket at)
        {
            Item body = character != null ? character.CharacterItem : null;
            if (body == null || body.Slots == null) return null;
            int hash = at == BestiaryPropSocket.Back ? CharacterEquipmentController.backpackHash
                : at == BestiaryPropSocket.Chest ? CharacterEquipmentController.armorHash
                : at == BestiaryPropSocket.Face ? CharacterEquipmentController.faceMaskHash : CharacterEquipmentController.helmatHash;
            var slot = body.Slots.GetSlot(hash);
            Item item = slot != null ? slot.Content : null;
            ItemAgent agent = item != null && item.AgentUtilities != null ? item.AgentUtilities.ActiveAgent : null;
            return agent != null && agent.AgentType == ItemAgent.AgentTypes.equipment && agent.Item == item
                && agent.transform.parent == Socket(character.characterModel, at) ? agent : null;
        }

        /// <summary>停用这个插槽上官方装备的模型；物品仍在槽里，数值与掉落不变。槽空着就什么也不做。</summary>
        internal static void HideOfficial(CharacterMainControl character, BestiaryPropSocket at)
        {
            ItemAgent agent = OfficialAgent(character, at);
            if (agent != null) agent.gameObject.SetActive(false);
        }

        /// <summary>把 content 按网格包围盒摆成「底面中心在 holder 原点、最长边 = size」（holder 此时还没缩放）。没有网格抛错。</summary>
        private static void Normalize(Transform holder, Transform content, float size)
        {
            holder.localScale = Vector3.one;
            bool any = false;
            Vector3 min = Vector3.zero, max = Vector3.zero;
            for (int i = 0; i < content.childCount; i++)
            {
                Transform part = content.GetChild(i);
                MeshFilter filter = part.GetComponent<MeshFilter>();
                if (filter != null) Accumulate(holder, part, filter.sharedMesh, ref any, ref min, ref max);
            }
            Vector3 extent = max - min;
            float longest = Mathf.Max(extent.x, Mathf.Max(extent.y, extent.z));
            if (!any || !(longest > 0.0001f)) throw new InvalidOperationException("prop has no mesh");
            content.localPosition -= new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
            holder.localScale = Vector3.one * (size / longest);
        }

        private static void Accumulate(Transform holder, Transform t, Mesh mesh, ref bool any, ref Vector3 min, ref Vector3 max)
        {
            if (mesh == null) return;
            Bounds b = mesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 p = holder.InverseTransformPoint(t.TransformPoint(corner));
                if (!any) { min = max = p; any = true; continue; }
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
        }

#if BOSSRUSH_DEV
        /// <summary>Dev 读回：这个家族的招牌件挂上了几件（插槽下有约定名的容器、挂了 CharacterSubVisuals、Content 下有开着的渲染器；特效看特效库里挂着的份数）。</summary>
        internal static int DevAttached(CharacterMainControl character, BestiaryFamily family)
        {
            if (character == null || family == null) return 0;
            int n = 0;
            foreach (BestiaryPropLook look in family.Props)
            {
                if (look.Source == BestiaryPropSource.Fx)
                {
                    BestiaryFxSignatureKind kind;
                    if (BestiaryFxSignature.TryKind(look.Model, out kind) && BestiaryFxSignature.DevLiveOn(character.transform, kind, Socket(character.characterModel, look.At)) == 1) n++;
                    continue;
                }
                Transform socket = Socket(character.characterModel, look.At);
                if (socket == null) continue;
                string name = InstancePrefix + look.Model;
                for (int i = 0; i < socket.childCount; i++)
                {
                    Transform prop = socket.GetChild(i);
                    if (prop.name != name || prop.childCount == 0 || prop.GetComponent<CharacterSubVisuals>() == null) continue;
                    if (DevShowing(prop, character.characterModel)) { n++; break; }
                }
            }
            return n;
        }

        private static bool DevShowing(Transform prop, CharacterModel model)
        {
            CharacterSubVisuals visuals = prop.GetComponent<CharacterSubVisuals>();
            Transform content = prop.GetChild(0);
            if (visuals == null || visuals.mainModel != model || content.childCount == 0 || visuals.renderers.Count != content.childCount) return false;
            for (int i = 0; i < content.childCount; i++)
            {
                MeshRenderer renderer = content.GetChild(i).GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || !visuals.renderers.Contains(renderer)) return false;
            }
            // RemoveVisual 不清 mainModel。仅在 Dev 验收时用一个网格验证它仍在官方显隐列表中。
            GameObject probe = visuals.renderers[0].gameObject;
            const int ignoreRaycastLayer = 2; // Unity 内置层索引，物理用的 IgnoreRaycastLayer 常量是掩码。
            int layer = probe.layer;
            try
            {
                probe.layer = ignoreRaycastLayer;
                model.SyncHiddenToMainCharacter();
                return probe.layer != ignoreRaycastLayer;
            }
            finally { probe.layer = layer; }
        }

        /// <summary>Dev 读回：挂了顶替件（群系装备、头 / 背插槽的 Tripo 件）的插槽下还开着的官方装备模型个数（应为 0）。</summary>
        internal static int DevOfficialUnderGear(CharacterMainControl character, BestiaryFamily family)
        {
            if (character == null || family == null) return 0;
            int n = 0;
            foreach (BestiaryPropLook look in family.Props)
                if (ReplacesOfficial(look)) n += DevOfficialShowing(character, look.At);
            return n;
        }

        internal static int DevOutfitMismatches(CharacterMainControl character, BestiaryFamily family)
        {
            int wrong = 0;
            foreach (BestiaryOutfitPiece piece in family.Outfit)
            {
                var slot = SkyIslandBossForge.FindSlot(character.CharacterItem, piece.Slot);
                Item equipped = slot != null ? slot.Content : null;
                if ((equipped != null ? equipped.TypeID : 0) != piece.TypeId) wrong++;
            }
            return wrong;
        }

        private static int DevOfficialShowing(CharacterMainControl character, BestiaryPropSocket at)
        {
            ItemAgent agent = OfficialAgent(character, at);
            return agent != null && agent.gameObject.activeSelf ? 1 : 0;
        }
#endif
    }

    /// <summary>蒙眼布和眼睛一起随角色显隐。只恢复自己关过的眼睛，卸下布条时保留原来的脸。</summary>
    internal sealed class BestiaryBlindfold : MonoBehaviour
    {
        private GameObject eyes;
        private bool covered;

        internal void Cover(GameObject eyePart)
        {
            eyes = eyePart;
            if (isActiveAndEnabled) HideEyes();
        }

        private void OnEnable() { HideEyes(); }

        private void HideEyes()
        {
            if (eyes == null || !eyes.activeSelf) return;
            eyes.SetActive(false);
            covered = true;
        }

        private void OnDisable()
        {
            if (covered && eyes != null) eyes.SetActive(true);
            covered = false;
        }
    }

    /// <summary>招牌件复制品身上的租约：销毁时还给 BestiaryBodyAssets 一次（幂等）。</summary>
    internal sealed class BestiaryPropLease : MonoBehaviour
    {
        private bool released;

        private void OnDestroy()
        {
            if (released) return;
            released = true;
            BestiaryBodyAssets.Release();
        }
    }
}
