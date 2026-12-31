using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.Economy;
using Duckov.Quests;
using Duckov.UI;
using Duckov.UI.Animations;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>
    /// 官方出发地图末尾的 Mod 图条目（owner 2026-12-18「仿照 BossRush 地图选择器，方式和官方的一样」）。
    /// 只在普通出击选图里挂（BossRush / 尸潮借用选图时不挂）；条目照官方样式克隆列表里最后一张，
    /// 锁定用官方 <see cref="Condition"/> + lockedIndicator，费用用官方 <see cref="Cost"/> 与 CostDisplay。
    /// 点中后照官方 LoadTask 走「即将前往 → 出发！ / 取消」确认、付费、确认音，最后交给那张图自己的出发入口
    /// （官方 LoadScene 加载不了 Mod 场景，所以只替换最后这一步）。险境命令条照常由 RaidTierSelectionUI 挂上。
    /// </summary>
    internal static class ModMapTravelSelection
    {
        private const string EntryPrefix = "BossRush_ModMapTravel_";
        private static readonly List<GameObject> created = new List<GameObject>();
        private static int clickGeneration;
        private static bool confirming;

        private static readonly AccessTools.FieldRef<MapSelectionEntry, TextMeshProUGUI> EntryName =
            AccessTools.FieldRefAccess<MapSelectionEntry, TextMeshProUGUI>("displayNameText");
        private static readonly AccessTools.FieldRef<MapSelectionEntry, CostDisplay> EntryCost =
            AccessTools.FieldRefAccess<MapSelectionEntry, CostDisplay>("costDisplay");
        private static readonly AccessTools.FieldRef<MapSelectionEntry, GameObject> EntryLock =
            AccessTools.FieldRefAccess<MapSelectionEntry, GameObject>("lockedIndicator");
        private static readonly AccessTools.FieldRef<MapSelectionView, Button> ViewConfirm =
            AccessTools.FieldRefAccess<MapSelectionView, Button>("btnConfirm");
        private static readonly AccessTools.FieldRef<MapSelectionView, Button> ViewCancel =
            AccessTools.FieldRefAccess<MapSelectionView, Button>("btnCancel");
        private static readonly AccessTools.FieldRef<MapSelectionView, FadeGroup> ViewConfirmGroup =
            AccessTools.FieldRefAccess<MapSelectionView, FadeGroup>("confirmIndicatorFadeGroup");
        private static readonly AccessTools.FieldRef<MapSelectionView, TextMeshProUGUI> ViewDestination =
            AccessTools.FieldRefAccess<MapSelectionView, TextMeshProUGUI>("destinationDisplayNameText");
        private static readonly AccessTools.FieldRef<MapSelectionView, CostDisplay> ViewCost =
            AccessTools.FieldRefAccess<MapSelectionView, CostDisplay>("confirmCostDisplay");
        private static readonly AccessTools.FieldRef<MapSelectionView, ColorPunch> ViewPunch =
            AccessTools.FieldRefAccess<MapSelectionView, ColorPunch>("confirmColorPunch");
        private static readonly AccessTools.FieldRef<MapSelectionView, bool> ViewLoading =
            AccessTools.FieldRefAccess<MapSelectionView, bool>("loading");
        private static readonly AccessTools.FieldRef<MapSelectionView, bool> ViewConfirmClicked =
            AccessTools.FieldRefAccess<MapSelectionView, bool>("confirmButtonClicked");
        private static readonly AccessTools.FieldRef<MapSelectionView, bool> ViewCancelClicked =
            AccessTools.FieldRefAccess<MapSelectionView, bool>("cancelButtonClicked");

        internal static void ResetStaticCaches()
        {
            DestroyCreated();
            clickGeneration = 0;
            confirming = false;
        }

        // ---------------- 挂条目 ----------------

        internal static void OnOpen(MapSelectionView view)
        {
            DestroyCreated();
            if (view == null || ModMapTravelRuntimeModule.Current == null || !RaidTierSelectionUI.IsNormalRaidMapSelection()) return;
            try
            {
                MapSelectionEntry[] entries = view.GetComponentsInChildren<MapSelectionEntry>(true);
                MapSelectionEntry template = null;
                for (int i = entries.Length - 1; i >= 0 && template == null; i--)
                {
                    MapSelectionEntry e = entries[i];
                    if (e != null && e.gameObject.activeSelf && e.GetComponent<ModMapTravelEntryTag>() == null
                        && e.GetComponent<BossRushMapEntryClickHandler>() == null && e.GetComponent<ZombieModeMapEntryClickHandler>() == null)
                        template = e;
                }
                if (template == null) return;
                Transform parent = template.transform.parent;
                foreach (ModMapTravelDestination dest in ModMapTravelCatalog.All)
                {
                    if (!ModMapTravelCatalog.Offered(dest)) continue;
                    GameObject clone = null;
                    try
                    {
                        clone = UnityEngine.Object.Instantiate(template.gameObject, parent);
                        clone.SetActive(false);
                        clone.name = EntryPrefix + dest.Id;
                        MapSelectionEntry entry = clone.GetComponent<MapSelectionEntry>();
                        clone.AddComponent<ModMapTravelEntryTag>().Id = dest.Id;
                        var condition = clone.AddComponent<ModMapTravelUnlockCondition>();
                        condition.Id = dest.Id;
                        MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "sceneID", dest.Id);
                        MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "beaconIndex", 0);
                        MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "cost", new Cost(dest.Fee));
                        MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "conditions", new Condition[] { condition });
                        // 万间的预览使用实机截图。图缺失时保留文字，不显示克隆模板所属地图的照片。
                        if (dest.Id == MyriadRaidScene.SceneId && !MapThumbnailCache.GetOrLoad(dest.Preview))
                        {
                            foreach (Image image in entry.GetComponentsInChildren<Image>(true))
                                if (image.sprite && image.sprite.name.StartsWith("Map_", StringComparison.Ordinal))
                                { image.sprite = null; image.enabled = false; }
                            MapSelectionEntryInjectionHelper.SetMapSelectionEntryField(entry, "fullScreenImage", null);
                        }
                        BossRushMapSelectionHelper.UpdateEntryThumbnailWithImage(entry, dest.Preview);
                        FitCardImage(entry, dest.Preview);
                        clone.transform.SetAsLastSibling();
                        created.Add(clone);
                        clone.SetActive(true);
                        entry.Setup(view);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[ModMapTravel] 出发地图条目创建失败 " + dest.Id + "：" + e.Message);
                        if (clone != null) { created.Remove(clone); UnityEngine.Object.Destroy(clone); }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ModMapTravel] 出发地图挂条目失败：" + e.Message);
            }
        }

        internal static void OnClose()
        {
            clickGeneration++;
            DestroyCreated();
        }

        private static void DestroyCreated()
        {
            for (int i = 0; i < created.Count; i++)
                if (created[i] != null) { created[i].SetActive(false); UnityEngine.Object.Destroy(created[i]); }
            created.Clear();
        }

        /// <summary>官方 Refresh 会去 SceneInfoCollection 查名字（Mod 场景还没桥接时是空的）：自有条目换成自己刷。返回 true 表示已处理。</summary>
        internal static bool Refresh(MapSelectionEntry entry)
        {
            ModMapTravelEntryTag tag = entry != null ? entry.GetComponent<ModMapTravelEntryTag>() : null;
            if (tag == null) return false;
            try
            {
                ModMapTravelDestination dest = ModMapTravelCatalog.Find(tag.Id);
                TextMeshProUGUI name = EntryName(entry);
                if (name != null && dest != null) name.text = dest.Name;
                GameObject locked = EntryLock(entry);
                if (locked != null) locked.SetActive(!entry.ConditionsSatisfied);
                CostDisplay cost = EntryCost(entry);
                if (cost != null)
                {
                    cost.Setup(entry.Cost, 1);
                    cost.gameObject.SetActive(!entry.Cost.IsFree);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ModMapTravel] 条目刷新失败 " + tag.Id + "：" + e.Message);
            }
            return true;
        }

        // ---------------- 点中与确认 ----------------

        /// <summary>官方 NotifyEntryClicked 的前缀。返回 false 表示自有条目已接管（官方原方法不跑）。</summary>
        internal static bool OnEntryClicked(MapSelectionView view, MapSelectionEntry entry)
        {
            // 自有条目的确认还没走完时，任何条目的点击都吞掉，免得和官方 LoadTask 两套流程同时跑。
            if (confirming) return false;
            ModMapTravelEntryTag tag = entry != null ? entry.GetComponent<ModMapTravelEntryTag>() : null;
            if (tag == null) return true;
            ModMapTravelRuntimeModule module = ModMapTravelRuntimeModule.Current;
            ModMapTravelDestination dest = ModMapTravelCatalog.Find(tag.Id);
            if (view == null || module == null || dest == null || ViewLoading(view)) return false;
            string reason;
            if (!module.CanDepart(dest, out reason))
            {
                module.Notify(reason);
                return false;
            }
            if (!entry.Cost.Enough)
            {
                module.Notify(L10n.T("钱不够付入场费。", "Not enough money for the entry fee."));
                return false;
            }
            BossRushOfficialAudio.Post("UI/confirm");
            module.StartCoroutine(Confirm(view, entry, dest, ++clickGeneration));
            return false;
        }

        /// <summary>照官方 LoadTask：亮「即将前往」与费用 → 等「出发！」或「取消」→ 付费、闪一下、确认音 → 0.5 秒后出发。</summary>
        private static IEnumerator Confirm(MapSelectionView view, MapSelectionEntry entry, ModMapTravelDestination dest, int generation)
        {
            confirming = true;
            ViewLoading(view) = true;
            Button confirm = ViewConfirm(view), cancel = ViewCancel(view);
            FadeGroup group = ViewConfirmGroup(view);
            Cost cost = entry.Cost;
            bool go = false;
            try
            {
                if (cancel != null) cancel.gameObject.SetActive(true);
                if (confirm != null) confirm.gameObject.SetActive(false);
                TextMeshProUGUI destination = ViewDestination(view);
                if (destination != null) { destination.text = dest.Name; destination.color = Color.white; }
                CostDisplay costDisplay = ViewCost(view);
                if (costDisplay != null) { costDisplay.Setup(cost, 1); costDisplay.gameObject.SetActive(!cost.IsFree); }
                BossRushOfficialAudio.Post("UI/destination_show");
                if (group != null) group.Show();
            }
            catch (Exception e) { Debug.LogWarning("[ModMapTravel] 确认区展开失败：" + e.Message); }

            float shownAt = Time.unscaledTime;
            while (group != null && group.IsShowingInProgress && Time.unscaledTime - shownAt < 2f && Alive(view, generation)) yield return null;
            if (Alive(view, generation))
            {
                if (confirm != null) confirm.gameObject.SetActive(true);
                ViewConfirmClicked(view) = false;
                ViewCancelClicked(view) = false;
                while (Alive(view, generation) && !ViewCancelClicked(view) && !ViewConfirmClicked(view)) yield return null;
                go = Alive(view, generation) && ViewConfirmClicked(view);
            }
            if (view != null)
            {
                if (cancel != null) cancel.gameObject.SetActive(false);
                if (confirm != null) confirm.gameObject.SetActive(false);
            }

            ModMapTravelRuntimeModule module = ModMapTravelRuntimeModule.Current;
            string reason = null;
            ModMapTravelRuntimeModule.Departure trip = null;
            if (go && module != null && module.CanDepart(dest, out reason) && cost.Enough)
                trip = module.TryPay(dest, cost, out reason);
            if (trip == null)
            {
                if (go && module != null) module.Notify(reason ?? L10n.T("钱不够付入场费。", "Not enough money for the entry fee."));
                if (group != null && view != null) group.Hide();
                if (view != null) ViewLoading(view) = false;
                confirming = false;
                yield break;
            }

            try
            {
                try
                {
                    ColorPunch punch = ViewPunch(view);
                    if (punch != null) punch.Punch();
                    BossRushOfficialAudio.Post("UI/destination_confirm");
                }
                catch (Exception) { }
                yield return new WaitForSecondsRealtime(0.5f);
                if (view != null) ViewLoading(view) = false;
                if (!Alive(view, generation)) yield break;
                if (group != null) group.Hide();
                try { view.Close(); } catch (Exception e) { Debug.LogWarning("[ModMapTravel] 关闭出发地图失败：" + e.Message); }
                module.Depart(trip);
            }
            finally
            {
                confirming = false;
                // 出发前界面关闭、被销毁或协程中止时撤销预扣。已交接给会话的交易由入场回执结算。
                module.CancelDeparture(trip);
            }
        }

        private static bool Alive(MapSelectionView view, int generation)
        {
            return view != null && view.isActiveAndEnabled && generation == clickGeneration;
        }

        /// <summary>
        /// 卡片按自身比例（约 3:1）取预览图的正中一条，不再把整张 1067×647 压扁塞进去（实机截图里月亮球、017 车头被压成椭圆）；
        /// 选中后的全屏背景仍用整张图（UpdateEntryThumbnailWithImage 写进 fullScreenImage）。
        /// 官方卡片自带圆角，按贴图坐标 0 到 1 算：这一条要单独拷成一张贴图，只取大图里的一块，四个角就成直的（owner 2026-12-25 选圆角）。
        /// </summary>
        private static void FitCardImage(MapSelectionEntry entry, string imageName)
        {
            try
            {
                Sprite full = MapThumbnailCache.GetOrLoad(imageName);
                ModMapTravelEntryTag tag = entry != null ? entry.GetComponent<ModMapTravelEntryTag>() : null;
                if (full == null || full.texture == null || tag == null) return;
                foreach (Image img in entry.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite != full) continue;
                    Rect box = img.rectTransform.rect;
                    float aspect = box.width > 1f && box.height > 1f ? box.width / box.height : 3.1f;
                    Rect src = full.rect;
                    float w = src.width, h = src.height;
                    if (w / h < aspect) h = w / aspect; else w = h * aspect;
                    if (tag.CardSprite == null)
                    {
                        // 预览图是 BC7，只能按 4×4 的块拷：起点和大小都对齐到 4。
                        int cw = (int)w & ~3, ch = (int)h & ~3;
                        int cx = (int)(src.x + (src.width - cw) * 0.5f) & ~3, cy = (int)(src.y + (src.height - ch) * 0.5f) & ~3;
                        Texture2D strip = tag.CardTexture = new Texture2D(cw, ch, full.texture.graphicsFormat, TextureCreationFlags.None);
                        strip.name = full.name + "_card";
                        strip.wrapMode = TextureWrapMode.Clamp;
                        strip.Apply(false, true);
                        Graphics.CopyTexture(full.texture, 0, 0, cx, cy, cw, ch, strip, 0, 0, 0, 0);
                        tag.CardSprite = Sprite.Create(strip, new Rect(0f, 0f, cw, ch), new Vector2(0.5f, 0.5f), full.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                        tag.CardSprite.name = strip.name;
                    }
                    img.sprite = tag.CardSprite;
                    img.SetAllDirty();
                }
            }
            catch (Exception e) { ModBehaviour.DevLog("[ModMapTravel] 卡片缩略图裁切失败 " + imageName + "：" + e.Message); }
        }

        /// <summary>锁着的条目官方点了没反应：补一句去哪开。</summary>
        internal static void OnLockedClick(ModMapTravelEntryTag tag)
        {
            ModMapTravelRuntimeModule module = ModMapTravelRuntimeModule.Current;
            ModMapTravelDestination dest = ModMapTravelCatalog.Find(tag != null ? tag.Id : null);
            if (module != null && dest != null && !module.IsUnlocked(dest.Id)) module.Notify(module.LockedReason(dest));
        }
    }

    /// <summary>标记自有条目，同时负责「锁着点了给一句提示」。</summary>
    public sealed class ModMapTravelEntryTag : MonoBehaviour, IPointerClickHandler
    {
        public string Id;
        /// <summary>按卡片比例裁出的缩略图和它那一小张贴图，随条目一起销毁（原图归 ModSprites，不在这里释放）。</summary>
        internal Sprite CardSprite;
        internal Texture2D CardTexture;

        private void OnDestroy()
        {
            if (CardSprite != null) Destroy(CardSprite);
            if (CardTexture != null) Destroy(CardTexture);
            CardSprite = null;
            CardTexture = null;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            MapSelectionEntry entry = GetComponent<MapSelectionEntry>();
            if (entry != null && !entry.ConditionsSatisfied) ModMapTravelSelection.OnLockedClick(this);
        }
    }

    /// <summary>官方条件：这张图的路牌钉过没有。</summary>
    public sealed class ModMapTravelUnlockCondition : Condition
    {
        public string Id;

        public override bool Evaluate()
        {
            ModMapTravelRuntimeModule module = ModMapTravelRuntimeModule.Current;
            return module != null && module.IsUnlocked(Id);
        }

        public override string DisplayText
        {
            get { return L10n.T("在图里找到传送路牌钉上记号", "Mark the travel signpost inside the map"); }
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "OnOpen")]
    internal static class ModMapTravelOpenPatch
    {
        // 排在险境角标（RaidTierSelectionUI，默认优先级）之前，好让角标也挂到自有条目上。
        [HarmonyPostfix, HarmonyPriority(Priority.HigherThanNormal)]
        internal static void Postfix(MapSelectionView __instance)
        {
            ModMapTravelSelection.OnOpen(__instance);
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "OnClose")]
    internal static class ModMapTravelClosePatch
    {
        [HarmonyPostfix]
        internal static void Postfix()
        {
            ModMapTravelSelection.OnClose();
        }
    }

    [HarmonyPatch(typeof(MapSelectionView), "NotifyEntryClicked", new Type[] { typeof(MapSelectionEntry), typeof(PointerEventData) })]
    internal static class ModMapTravelClickPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(MapSelectionView __instance, MapSelectionEntry mapSelectionEntry)
        {
            try { return ModMapTravelSelection.OnEntryClicked(__instance, mapSelectionEntry); }
            catch (Exception e)
            {
                Debug.LogWarning("[ModMapTravel] 点中条目处理失败：" + e.Message);
                return mapSelectionEntry == null || mapSelectionEntry.GetComponent<ModMapTravelEntryTag>() == null;
            }
        }
    }

    [HarmonyPatch(typeof(MapSelectionEntry), "Refresh")]
    internal static class ModMapTravelEntryRefreshPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(MapSelectionEntry __instance)
        {
            return !ModMapTravelSelection.Refresh(__instance);
        }
    }
}
