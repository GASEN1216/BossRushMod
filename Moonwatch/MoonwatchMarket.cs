using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private void PrepareMarket()
        {
            var goods = new List<int> { 500181, 500182, 500187, 500188, 500189, 500190, 500077, 500078, 500079 };
            // 拆分版：收集品要收藏册包、500077–500079 要天空岛包，没生效的不上架（合集版一件不少，随机序列不变）
            goods.RemoveAll(id => !BossRushPacks.IsItemOn(id));
            pawnType = rng.Next(2) == 0 ? 500182 : 500190;
            int count = Math.Min(rng.Next(4, 7), goods.Count);
            while (specialties.Count < count)
            {
                int index = rng.Next(goods.Count);
                specialties.Add(goods[index]);
                goods.RemoveAt(index);
            }
            int[] order = { 70, BestiaryItemIds.Material(3, BestiaryItemIds.MaterialCommon),
                BestiaryItemIds.Material(4, BestiaryItemIds.MaterialCommon) };
            dailyOrder = order[(BestiaryLedger.CurrentDay() & int.MaxValue) % order.Length];
            if (!BossRushPacks.IsItemOn(dailyOrder)) dailyOrder = order[0]; // 百兽志材料的日单在百兽志包没生效时换成原版那一样
            AtSite("Loot/cabinet-s_pawn-0", "Pawn", () => ServiceName(13) + "  " + Caption(pawnType, 1,
                MoonwatchTrade.Price(Value(pawnType), 1, 13, true)), () => Serving(13) && Available("13_" + pawnType) && BossRushPacks.IsItemOn(pawnType),
                () => ShowCounter(root.transform.Find("Markers/Loot/cabinet-s_pawn-0"), 13, pawnType), "main", false);
            if (states == null) return;
            // 货郎车没有单独的 Spawn 标记。使用作者当前状态下车身实体的中心，探头放在车身长边外侧。
            string choice = states.Current("outer.peddler");
            var row = navigation.States.Groups["outer.peddler"].Find(choice);
            var body = row.Body;
            if (body == null || body.Count < 6) throw new FormatException(row.Path);
            Vector3 at = new Vector3(body[0].AsFloat(0), body[2].AsFloat(0), body[1].AsFloat(0));
            Vector3 near;
            if (!TryLanding("main", at + Vector3.forward * 1.5f, out near) &&
                !TryLanding("main", at - Vector3.forward * 1.5f, out near)) throw new InvalidOperationException(row.Path);
            peddler = Anchor("Cart", near);
            var talk = MoonwatchDevices.Bind(peddler, 0, () => ServiceName(12),
                () => IsReady && region == "main" && Serving(12), () =>
                {
                    var list = Offers(12);
                    if (list.Count > 0) ConfirmOffer(peddler, 12, list[0]);
                });
            NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(talk, MoonwatchRaidScene.LogTag);
            var group = NPCInteractionGroupHelper.GetOrCreateGroupList(talk, MoonwatchRaidScene.LogTag);
            foreach (int id in specialties)
            {
                string key = "12_" + id;
                NPCInteractionGroupHelper.AddSubInteractable<MoonwatchDeviceInteractable>(talk.transform,
                    key, group, x => x.Bind("cart_" + id, 0, () => Caption(id, 1, MoonwatchTrade.Price(Value(id),1,16,true)),
                        () => IsReady && region == "main" && Serving(12) && Available(key),
                        () => ShowCounter(peddler, 12, id)));
            }
        }

        private bool Available(string key)
        {
            int left;
            return !stock.TryGetValue(key, out left) || left > 0;
        }

        private void ShowCounter(Transform site, int service, int type)
        {
            var offers = new List<Offer>();
            QuoteGoods(offers, service, type, 1);
            if (offers.Count > 0) ConfirmOffer(site, service, offers[0]);
        }

        private Transform Anchor(string name, Vector3 at)
        {
            var point = new GameObject("Moonwatch_" + name).transform;
            point.SetParent(root.transform, false);
            point.position = at;
            return point;
        }

        private void OpenFair()
        {
            if (!fair) return;
            // 等合同通过、十个摊位都能放下，才发布本槽的一次性标记。
            var stalls = new Dictionary<Resident, Transform>();
            string failure;
            try
            {
                failure = StageFairStalls(stalls);
                if (failure == null && !Zones.TryOpenMarket()) failure = "开集标记写入失败";
            }
            catch (Exception e) { failure = e.Message; }
            if (failure != null)
            {
                CancelFair(stalls, failure);
                return;
            }
            foreach (var pair in stalls) pair.Key.Site = pair.Value;
            deferredMarketGuards.Clear();
            vetFree = true;
        }

        private string StageFairStalls(Dictionary<Resident, Transform> stalls)
        {
            int slot = 0;
            foreach (var v in villagers)
            {
                if (v.Number == 4 || v.Number == 5) continue;
                Vector3 feet;
                if (!TryFairStall(slot, out feet)) return "摊位无落点 " + v.Id;
                stalls.Add(v, Anchor("Fair_" + v.Number, feet));
                slot++;
            }
            return null;
        }

        private bool TryFairStall(int slot, out Vector3 feet)
        {
            for (int j = 0; j < 10; j++)
            {
                float angle = (slot + .25f + .035f * j) * Mathf.PI / 5;
                float radius = 22 - j * 1.4f;
                var at = new Vector3(44 + radius * Mathf.Cos(angle), 3, -170 + radius * Mathf.Sin(angle));
                if (TryLanding("main", at, out feet)) return true;
            }
            feet = default(Vector3);
            return false;
        }

        private void CancelFair(Dictionary<Resident, Transform> stalls, string reason)
        {
            fair = false;
            foreach (var stall in stalls.Values) Destroy(stall.gameObject);
            Debug.LogWarning(MoonwatchRaidScene.LogTag + " 大集本趟停开：" + reason);
            RestoreMarketGuards();
        }
    }
}
