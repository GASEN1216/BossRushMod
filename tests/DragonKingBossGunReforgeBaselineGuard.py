"""龙铳弹种只修改运行时战斗值。重铸和恢复必须刷新弹种。"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source


ROOT = Path(__file__).resolve().parents[1]
RUNTIME = "Integration/DragonKing/Weapons/DragonKingBossGunRuntime.cs"
REFORGE = "Integration/Reforge/ReforgeSystem.cs"
PERSISTENCE = "Integration/Reforge/ReforgeDataPersistence.cs"
INTEGRATION_MODULE = "Integration/BossRushIntegrationRuntimeModule_Initialization.cs"
INTEGRATION_HOST = "Integration/BossRushIntegration.cs"


def fail(message: str) -> int:
    print("DragonKingBossGunReforgeBaselineGuard: FAIL - " + message)
    return 1


def read(path: str) -> str:
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def method_body(source: str, signature: str) -> str:
    start = source.find(signature)
    if start < 0:
        return ""
    opening = source.find("{", start + len(signature))
    if opening < 0:
        return ""
    depth = 1
    for index in range(opening + 1, len(source)):
        depth += (source[index] == "{") - (source[index] == "}")
        if depth == 0:
            return " ".join(source[opening + 1:index].split())
    return ""


def in_order(source: str, *snippets: str) -> bool:
    end = 0
    for snippet in snippets:
        start = source.find(snippet, end)
        if start < 0:
            return False
        end = start + len(snippet)
    return True


def main() -> int:
    runtime = read(RUNTIME)
    if re.search(r"\.\s*BaseValue\s*(?:=(?!=)|[+\-*/%]=|\+\+|--)", runtime):
        return fail(f"{RUNTIME}: ammo effects must leave the persistent base value available to reforge")

    set_delta = method_body(runtime, "public void SetModifier(")
    if not re.search(r"\bconst int AmmoModifierOrder\s*=\s*-1\s*;", runtime) or not re.search(
        r"new Modifier\(ModifierType\.Add,\s*delta,\s*true,\s*AmmoModifierOrder\s*,", set_delta
    ):
        return fail(f"{RUNTIME}: the runtime ammo adjustment must run before attachment modifiers")

    ammo_stat = method_body(runtime, "private static void SetAmmoStatModifier(")
    if not in_order(ammo_stat, "float baseValue = stat.BaseValue;", "state.SetModifier(stat, effective - baseValue);"):
        return fail(f"{RUNTIME}: derive the ammo adjustment from the gun's current base value")

    apply = method_body(runtime, "internal static bool TryApplyAmmoProfile(")
    if not re.search(r"if\s*\(\s*!refresh\s*&&\s*state\.ProfileId\s*==\s*profile\.Id\s*\)\s*\{\s*return false;", apply):
        return fail(f"{RUNTIME}: repeated shots with the same ammo profile must keep the fast path")
    if "gunItem.onDestroy += OnAmmoProfileItemDestroyed;" not in apply:
        return fail(f"{RUNTIME}: ammo state must subscribe to the item's destruction")

    refresh = method_body(runtime, "public static void RefreshAmmoProfileAfterRuntimeRestore(")
    if not re.search(r"TryApplyAmmoProfileFromLoadedBullet\([^;]*,\s*(?:refresh:\s*)?true\s*\);", refresh):
        return fail(f"{RUNTIME}: reforge and runtime restore must recompute even for the same ammo profile")
    for signature in (
        "internal static bool TryApplyAmmoProfileFromLoadedBullet(",
        "internal static bool TryApplyAmmoProfileFromTargetType(",
    ):
        apply_from_ammo = method_body(runtime, signature)
        if not apply_from_ammo.endswith("return ClearAmmoProfile(gunSetting.Item);"):
            return fail(f"{RUNTIME}: remove the old ammo adjustment if neither loaded nor selected ammo resolves")

    cleanup = method_body(runtime, "public static void CleanupRuntime()")
    scene_cleanup = method_body(runtime, "public static void ClearSceneCaches()")
    if "ClearAmmoProfileStateCaches();" not in cleanup or "ClearAmmoProfileStateCaches();" in scene_cleanup:
        return fail(f"{RUNTIME}: only runtime shutdown should clear live item ammo state")
    clear_all = method_body(runtime, "private static void ClearAmmoProfileStateCaches()")
    clear_item = method_body(runtime, "private static bool ClearAmmoProfile(")
    destroyed = method_body(runtime, "private static void OnAmmoProfileItemDestroyed(")
    if not (
        in_order(clear_all, "entry.Key.onDestroy -= OnAmmoProfileItemDestroyed;", "entry.Value.RemoveModifiers();", "ammoProfileByItem.Clear();")
        and in_order(clear_item, "ammoProfileByItem.Remove(item);", "item.onDestroy -= OnAmmoProfileItemDestroyed;", "state.RemoveModifiers();")
        and "ClearAmmoProfile(item);" in destroyed
        and "modifier.RemoveFromTarget();" in method_body(runtime, "public void RemoveModifiers()")
    ):
        return fail(f"{RUNTIME}: remove runtime modifiers and unsubscribe when the gun or the module is destroyed")

    reforge = method_body(read(REFORGE), "public static ReforgeResult Reforge(")
    refresh_call = "CustomItemRuntimeStateHelper.RefreshDerivedRuntimeState(item);"
    if not in_order(reforge, "ApplyPropertyChange(prop, newValue, item, prefab);", refresh_call, "result.Success = true;"):
        return fail(f"{REFORGE}: publish reforge success after writing the properties and refreshing the ammo effects")

    persistence = read(PERSISTENCE)
    restore = method_body(persistence, "public static bool TryRestoreReforgeData(")
    if not in_order(restore, "TryRestoreStat(item, statKey, delta)", "_restoredItems.Add(itemId);", refresh_call, "return true;"):
        return fail(f"{PERSISTENCE}: refresh derived state after reforge data is restored, including the modifier reapply entry")

    notify = method_body(persistence, "internal static void RefreshDerivedRuntimeState(")
    if not re.search(r"\bentry\.RefreshDerivedState(?:\?\.Invoke)?\(\s*item\s*\);", notify) or "entry.AfterRestore" in notify:
        return fail(f"{PERSISTENCE}: refresh must reach the derived-state callback without invoking the restore callback")
    register_derived = method_body(persistence, "internal static void RegisterDerivedRuntimeState(")
    if "entry.RefreshDerivedState = refresh;" not in register_derived:
        return fail(f"{PERSISTENCE}: store the derived-state refresh callback on its item configuration")

    registration = method_body(read(INTEGRATION_MODULE), "internal void RegisterCustomWeaponRuntimeConfigs()")
    if not re.search(
        r"RegisterGunRuntimeConfiguredItem\(\s*DragonKingBossGunConfig\.WeaponTypeId,[^;]*;\s*"
        r"CustomItemRuntimeStateHelper\.RegisterDerivedRuntimeState\(\s*DragonKingBossGunConfig\.WeaponTypeId,\s*"
        r"DragonKingBossGunRuntime\.RefreshAmmoProfileAfterRuntimeRestore\s*\);",
        registration,
    ):
        return fail(f"{INTEGRATION_MODULE}: register the dragon cannon's derived-state callback after its item configuration")

    host_bridge = method_body(read(INTEGRATION_HOST), "private void RegisterCustomWeaponRuntimeConfigs()")
    if "bossRushIntegrationRuntime.RegisterCustomWeaponRuntimeConfigs();" not in host_bridge:
        return fail(f"{INTEGRATION_HOST}: the legacy registration entry must forward to the integration module")

    print("DragonKingBossGunReforgeBaselineGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
