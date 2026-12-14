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
            pawnType = rng.Next(2) == 0 ? 500182 : 500190;
            int count = rng.Next(4, 7);
            while (specialties.Count < count)
            {
                int index = rng.Next(goods.Count);
                specialties.Add(goods[index]);
                goods.RemoveAt(index);
            }
            int[] order = { 70, BestiaryItemIds.Material(3, BestiaryItemIds.MaterialCommon),
                BestiaryItemIds.Material(4, BestiaryItemIds.MaterialCommon) };
            dailyOrder = order[(BestiaryLedger.CurrentDay() & int.MaxValue) % order.Length];
            fair = Zones.MarketDue();
            AtSite("Loot/cabinet-s_pawn-0", "Pawn", () => ServiceName(13) + "  " + Caption(pawnType, 1,
                MoonwatchTrade.Price(Value(pawnType), 1, 13, true)), () => Serving(13) && Available("13_" + pawnType),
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
            // 进图合同检查通过才记这一趟。保留集市两摊，沿红线内圈摆开，其余居民移到当日摊位。
            var stalls = new Dictionary<Resident, Vector3>();
            int slot = 0;
            foreach (var v in villagers)
            {
                if (v.Number == 4 || v.Number == 5) continue;
                bool found = false;
                for (int j=0;j<10 && !found;j++)
                {
                    float angle = (slot + .25f + .035f*j) * Mathf.PI / 5;
                    float radius = 22 - j * 1.4f;
                    var at = new Vector3(44 + radius * Mathf.Cos(angle), 3, -170 + radius * Mathf.Sin(angle));
                    Vector3 feet;
                    if (!TryLanding("main", at, out feet)) continue;
                    stalls.Add(v, feet);
                    found = true;
                }
                if (!found) throw new InvalidOperationException(v.Id);
                slot++;
            }
            if (!Zones.Change(d => d.Market = true)) throw new InvalidOperationException("赶大集存档失败");
            foreach (var pair in stalls) pair.Key.Site = Anchor("Fair_" + pair.Key.Number, pair.Value);
            vetFree = true;
        }
    }
}
