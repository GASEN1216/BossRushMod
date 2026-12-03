#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryOfficials.cs - 百兽志全自动：官方角色与神秘商人、官方蘑菇人
// ============================================================================
// 2026-12-03 按行数预算从 F3GameplayValidationAutotestBestiaryField.cs 原样拆出，同属 F3GameplayValidationRunner 的 partial。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using Duckov.Economy;
using Duckov.Economy.UI;
using Duckov.UI;
using Duckov.Weathers;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        // 只接受官方刷怪根登记的实例，排除百兽志借用同一底模制造的角色。
        private IEnumerator BestiaryOfficialNeighbors(F3AutotestStepRecord record)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, "official_neighbors", gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP7Raid();
            if (raid == null) { AutotestFail(record, "official_neighbors", "raid_not_open", null, true); yield break; }
            CharacterMainControl merchant = null;
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (CharacterMainControl npc in raid.DevOfficials)
            {
                if (npc == null || npc.characterPreset == null || npc.Health == null || npc.Health.IsDead) continue;
                string key = npc.characterPreset.nameKey;
                keys.Add(key);
                if (key == "MerchantName_Myst") merchant = npc;
            }
            foreach (string presetName in new[] { "EnemyPreset_Scav", "EnemyPreset_Animal_Wolf", "EnemyPreset_Merchant_Myst", "EnemyPreset_Mushroom" })
            {
                // 旧步骤表只有本次清点；新表在全程出击结束后判定随机蘑菇。
                if (presetName == "EnemyPreset_Mushroom" && F3AutotestJudges.FindStep(_autotest.Table, "BEST_AUTO_OFFICIAL_MUSHROOM") != null)
                    continue;
                CharacterRandomPreset preset = BestiaryData.OfficialPreset(presetName);
                if (preset == null)
                {
                    record.Assertions.Add(AutotestAssertion("official:" + presetName, "FAIL", "missing_official_preset", null));
                    continue;
                }
                string key = preset.nameKey;
                bool seen = F3AutotestJudges.BestiaryOfficialSeen(keys, key);
                record.Assertions.Add(AutotestAssertion("official:" + key, seen ? "PASS" : "SKIP", seen ? null : "not_observed_on_this_raid", null));
            }
            if (merchant == null) yield break;
            // 官方神秘商人的 preset 阵营本来就是 all（官方 Team.IsEnemy(all, player) 恒真，归档 CR-2026-11-29-B02）；这里核的是百兽志没动它：阵营仍是官方 preset 的、没被收编成成员。
            Teams official = merchant.characterPreset != null ? merchant.characterPreset.team : merchant.Team;
            bool adopted = merchant.GetComponent<BestiaryMember>() != null;
            record.Assertions.Add(AutotestBool("merchant_untouched", merchant.Team == official && !adopted,
                adopted ? "merchant_adopted_by_bestiary" : "merchant_team_changed",
                "team=" + merchant.Team + ",official=" + official + ",adopted=" + adopted));
            Vector3 landed;
            string why;
            if (!BestiaryTeleportNear(merchant.transform.position, 3f, out landed, out why))
            { AutotestFail(record, "merchant_shop", why, null, true); yield break; }
            yield return WaitAutotestReal(1f);
            if (merchant == null || !AutotestWriteAllowed(out gate))
            { AutotestFail(record, "merchant_shop", gate ?? "merchant_gone", null, true); yield break; }
            AISpecialAttachment_Shop attachment = merchant.GetComponentInChildren<AISpecialAttachment_Shop>(true);
            StockShop shop = attachment != null && attachment.shop != null ? attachment.shop.GetComponentInChildren<StockShop>(true) : null;
            if (shop == null) shop = merchant.GetComponentInChildren<StockShop>(true);
            if (shop == null || !shop.gameObject.activeInHierarchy)
            { AutotestFail(record, "merchant_shop", "official_shop_unavailable", null, true); yield break; }
            StockShopView view = StockShopView.Instance;
            try
            {
                shop.ShowUI();
                yield return null;
                bool opened = view != null && View.ActiveView == view && view.Target == shop;
                int available = 0;
                foreach (StockShop.Entry entry in shop.entries)
                    if (entry != null && entry.Show && entry.CurrentStock > 0) available++;
                record.Assertions.Add(AutotestBool("merchant_shop_ui", opened, "wrong_or_closed_shop", "shop=" + shop.MerchantID));
                record.Assertions.Add(AutotestAssertion("merchant_goods", available > 0 ? "PASS" : "SKIP",
                    available > 0 ? null : "no_saleable_stock_this_visit", "visible_in_stock=" + available));
            }
            finally { if (view != null && View.ActiveView == view && view.Target == shop) view.Close(); }
        }

        internal static void ObserveBestiaryOfficialMushroom(CharacterMainControl npc, int scene)
        {
            AutotestRun run = _instance != null ? _instance._autotest : null;
            if (run == null || !run.Active || !run.SnapshotPersisted || !run.IncludeBestiarySnapshot
                || run.OfficialMushroomReceipt != null || npc == null || npc.characterPreset == null
                || npc.characterPreset.nameKey != "Cname_Mushroom" || npc.Health == null || npc.Health.IsDead
                || npc.GetComponent<BestiaryMember>() != null) return;
            string gate;
            if (!AutotestWriteAllowed(out gate) || npc.characterPreset != BestiaryData.OfficialPreset("EnemyPreset_Mushroom")) return;
            WeatherManager weather = WeatherManager.Instance;
            TimeOfDayController time = TimeOfDayController.Instance;
            if (weather == null || time == null) return;
            run.OfficialMushroomReceipt = "source=official_spawner_root,scene_index=" + scene
                + ",instance=" + npc.GetInstanceID() + ",preset=" + npc.characterPreset.name + ",key=" + npc.characterPreset.nameKey
                + ",weather_source=" + (weather.ForceWeather ? "controlled_weather" : "natural_weather") + ",weather=" + time.CurrentWeather;
        }

        private IEnumerator BestiaryWaitForMushroomSpawn(F3AutotestStepRecord record)
        {
            const string label = "official:Cname_Mushroom";
            WeatherManager weather = WeatherManager.Instance;
            TimeOfDayController time = TimeOfDayController.Instance;
            if (weather == null || time == null) { AutotestFail(record, label, "weather_unavailable", null, true); yield break; }
            int scene = SceneManager.GetActiveScene().handle;
            bool previousForce = weather.ForceWeather;
            Weather previousValue = weather.ForceWeatherValue;
            record.Notes.Add("mushroom_weather_before=" + time.CurrentWeather + ",force=" + previousForce + ",value=" + previousValue);
            bool changed = false;
            try
            {
                float until = Time.realtimeSinceStartup + 20f;
                while (_autotest.OfficialMushroomReceipt == null && !ShouldAbort() && Time.realtimeSinceStartup < until)
                {
                    if (SceneManager.GetActiveScene().handle != scene || weather == null || weather != WeatherManager.Instance
                        || time == null || time != TimeOfDayController.Instance)
                    { AutotestFail(record, label, "weather_scene_changed", null, true); yield break; }
                    // 零号区地表的 MushroomGroups 在雨雪且进图满 5 秒后，自行挑选一片刷点。
                    if (!changed && time.CurrentWeather != Weather.Rainy && time.CurrentWeather != Weather.Snow)
                    {
                        string gate;
                        if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
                        changed = true;
                        WeatherManager.SetForceWeather(true, Weather.Rainy);
                    }
                    yield return WaitAutotestReal(0.5f);
                }
            }
            finally
            {
                // 控制器的下一次 Update 从这两个官方设置重新读取实时天气。切图时只归还这趟原实例。
                if (changed && weather != null)
                {
                    weather.ForceWeatherValue = previousValue;
                    weather.ForceWeather = previousForce;
                }
            }
            if (changed && !ShouldAbort()) yield return null;
        }

        private IEnumerator BestiaryOfficialMushroomTrial(F3AutotestStepRecord record)
        {
            const string label = "official:Cname_Mushroom";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterRandomPreset preset = BestiaryData.OfficialPreset("EnemyPreset_Mushroom");
            if (preset == null || preset.nameKey != "Cname_Mushroom")
            { AutotestFail(record, label, "missing_or_wrong_official_preset", null, true); yield break; }
            int visits = 0;
            while (_autotest.OfficialMushroomReceipt == null && visits < 2 && !ShouldAbort())
            {
                visits++;
                yield return BestiaryEnterMap(record, "GroundZero", false);
                if (_autotest.StepFailed || ShouldAbort()) yield break;
                if (_autotest.OfficialMushroomReceipt == null)
                    yield return BestiaryWaitForMushroomSpawn(record);
                if (ShouldAbort()) yield break;
                yield return BestiaryReturnBase(record);
                if (_autotest.StepFailed || ShouldAbort()) yield break;
            }
            if (ShouldAbort()) yield break;
            string receipt = _autotest.OfficialMushroomReceipt;
            record.Assertions.Add(AutotestAssertion(label, receipt != null ? "PASS" : "SKIP",
                receipt != null ? null : "not_observed_on_this_run", "extra_raids=" + visits + "," + (receipt ?? "source=none")));
        }
    }
}
#endif
