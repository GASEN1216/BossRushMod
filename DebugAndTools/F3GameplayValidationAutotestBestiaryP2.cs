#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP2.cs - 百兽志全自动验收：P2 包（地图图钉、巢穴）的断言
// ============================================================================
// 只读：不刷、不打、不改存档；刷与打用现成动作（spawn / kill）。登记在 F3GameplayValidationAutotestBestiary.cs 的断言名单与分派里。
//   pinned:<家族>:on   这个家族有一只领队（不是手下）挂着图钉，图钉跟在它身上（1.5 m 内）；记下图钉编号。
//   pinned:<家族>:moved_en   同一枚官方图钉已移动、仍跟随目标，用英文名；从中文切换时须重新登记。
//   pinned:<家族>:off  上一次 on 记下的图钉已经摘了（倒下、被收回之后）。
//   lair_pins          这一趟在家的巢穴都标了图钉（子场景已加载时；读数带每处巢穴的状态）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        private int bestiaryP2LastPin;
        private Vector3 bestiaryP2PinStart;
        private int bestiaryP2PinRevision;
        private bool bestiaryP2PinStartedInChinese;

        // 只移动这一步已核对的活角色；图钉的坐标、登记与刷新仍由生产逻辑处理。
        private IEnumerator BestiaryP2MovePinTarget(F3AutotestStepRecord record)
        {
            const string label = "action:move_pin_target";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP7Raid();
            BestiaryMember m = ReferenceEquals(_shownRecord, record) ? _shownMember : null;
            if (raid == null || m == null || !m.Alive || m.Character == null || bestiaryP2LastPin == 0
                || raid.Pins.IdOn(m.Character) != bestiaryP2LastPin)
            { AutotestFail(record, label, "recorded_pin_target_lost", null, true); yield break; }
            Vector3 start = m.Character.transform.position;
            for (int i = 0; i < 8; i++)
            {
                Vector3 want = start + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 4f;
                Vector3 at;
                if (!SpawnPositionHelper.TryResolveReachableFrom(want, start, 1.5f, 0f, out at)
                    || Mathf.Abs(at.y - start.y) > 1f || (at - start).sqrMagnitude < 4f
                    || (at - bestiaryP2PinStart).sqrMagnitude < 4f || !FieldAdventureRoute.IsWalkable(start, at)) continue;
                m.Character.SetPosition(at);
                record.Notes.Add("pin_target=" + m.Character.GetInstanceID() + ",from=" + start + ",to=" + at);
                yield break;
            }
            AutotestFail(record, label, "no_walkable_pin_target_position", start.ToString(), true);
        }

        private F3AutotestAssertion BestiaryP2AssertPinned(string label, string[] args)
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            string family = Arg(args, 1);
            string state = Arg(args, 2);
            if (state == "off")
                return AutotestBool(label, bestiaryP2LastPin != 0 && !raid.Pins.Has(bestiaryP2LastPin),
                    bestiaryP2LastPin == 0 ? "no_pin_recorded" : "pin_still_there_after_down", "pin=" + bestiaryP2LastPin + ",pins=" + raid.Pins.Count);
            bool moved = state == "moved_en";
            List<BestiaryMember> found = BestiaryMembers(family);
            for (int i = 0; i < found.Count; i++)
            {
                BestiaryMember m = found[i];
                if (m == null || m.Leader != null || m.Character == null
                    || (_priorTrialResidents != null && _priorTrialResidents.Contains(m))) continue;
                int id = raid.Pins.IdOn(m.Character);
                if (id == 0 || (moved && id != bestiaryP2LastPin)) continue;
                Vector3 at;
                string name;
                int revision;
                if (!raid.Pins.DevReadPublishedPin(id, out at, out name, out revision))
                    return AutotestAssertion(label, "FAIL", "pin_not_registered_in_current_scene", "pin=" + id);
                float offset = Vector3.Distance(at, m.Character.transform.position);
                string metrics = "pin=" + id + ",offset=" + offset.ToString("0.00");
                if (!moved)
                {
                    _shownRecord = _activeBestiaryStep;
                    _shownMember = m;
                    bestiaryP2LastPin = id;
                    bestiaryP2PinStart = at;
                    bestiaryP2PinRevision = revision;
                    bestiaryP2PinStartedInChinese = L10n.IsChinese;
                    return AutotestBool(label, offset < 1.5f, "pin_not_following", metrics);
                }
                BestiaryFamily entry = BestiaryData.Catalog.Family(family);
                float traveled = Vector3.Distance(bestiaryP2PinStart, at);
                bool translated = !L10n.IsChinese && entry != null && string.Equals(name, entry.NameEN, StringComparison.Ordinal);
                bool republished = !bestiaryP2PinStartedInChinese || revision > bestiaryP2PinRevision;
                string reason = offset >= 1.5f ? "pin_not_following" : traveled < 1f ? "pin_never_moved"
                    : !translated ? "pin_name_not_english" : "pin_not_republished_after_language_change";
                return AutotestBool(label, offset < 1.5f && traveled >= 1f && translated && republished, reason,
                    metrics + ",traveled=" + traveled.ToString("0.00") + ",name=" + name + ",revision=" + bestiaryP2PinRevision + "->" + revision);
            }
            return AutotestAssertion(label, "FAIL", found.Count == 0 ? "no_member_of_family" : "member_has_no_pin", "family=" + family + ",members=" + found.Count);
        }

        private F3AutotestAssertion BestiaryP2AssertLairPins(string label)
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            BestiaryLairs lairs = raid.Lairs;
            int home = 0, pinned = 0;
            string unloaded = null;
            for (int i = 0; i < lairs.SiteCount; i++)
            {
                if (!lairs.HomeAt(i)) continue;
                home++;
                if (lairs.PinOfSite(i) != 0) { pinned++; continue; }
                // 生产按设计只在巢穴所在子场景加载了才挂图钉（地图标记按子场景显示）：风暴区巢穴在地下 B0，进图落在地面那一层时
                // 没有图钉是对的，单独报出来，由步骤先下到那一层（lair_approach 会经官方 LoadAndTeleport 下去）再核。
                bool loaded;
                string scene = lairs.DevSceneOf(i, out loaded);
                if (!loaded && unloaded == null) unloaded = scene;
            }
            string metrics = "sites=" + lairs.SiteCount + ",home=" + home + ",pinned=" + pinned + (unloaded != null ? ",unloaded_scene=" + unloaded : string.Empty)
                + "," + lairs.Describe();
            string reason = lairs.SiteCount == 0 ? "biome_has_no_lair" : unloaded != null ? "home_lair_subscene_not_loaded:" + unloaded : "home_lair_without_pin";
            return AutotestBool(label, lairs.SiteCount > 0 && home == pinned, reason, metrics);
        }
    }
}
#endif
