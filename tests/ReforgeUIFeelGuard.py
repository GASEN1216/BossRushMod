"""重铸 / 词缀锻造界面的结构不变式（2026-12-04 换成自绘纸底界面后重写）。

守卫的是结构，不代替实机看图：
  1. 界面自绘：不再引用官方分解界面、不反射官方字段；颜色只走 BossRushUIColors。
  2. 固定 / 解除点两下：第一下只进待确认并 return，第二下才走材料事务（预留 → 写入并核对锁标记 → 提交），
     有实时超时，换物品撤回。
  3. 词缀解锁（锁定时花的熔石不退）必须先弹确认，UnlockSlot 只在确认回调里调一次；
     「锁定」挂不挂与 LockSlot 的拒绝同一判据；两颗付费按钮都写价钱。
  4. 出 Max / Min 后停手与连洗：主按钮听停手的，时钟每帧驱动，换物品、关界面必停（不然会接着扣钱）。
  5. 词缀名那一行放得下一行中文：TMP 的 Ellipsis 在第一行都放不下时会把整串清空（2026-09-22「词缀名不见了」）。
"""
from pathlib import Path
import math
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
REFORGE_DIR = ROOT / "Integration/Reforge"
HEX_IN_STRING = re.compile(r'"[^"\n]*#[0-9A-Fa-f]{6}[^"\n]*"')
PURE_COLORS = re.compile(r"\bColor\.(white|gray|grey|red|green|yellow|cyan|magenta)\b")
OFFICIAL_VIEW = re.compile(r"\b(ItemDecomposeView|ItemDetailsDisplay|ItemUIUtilities|BindingFlags)\b")
CJK_LINE_RATIO = 1.45
TMP_VERTICAL_MARGIN = 4


def read(path):
    return clean_source(path.read_text(encoding="utf-8-sig"))


def method_body(text, signature):
    start = text.index(signature)
    begin = text.index("{", start)
    depth, end = 1, begin + 1
    while depth:
        depth += (text[end] == "{") - (text[end] == "}")
        end += 1
    return text[begin:end]


def in_order(text, tokens):
    offsets = [text.find(token) for token in tokens]
    return all(at >= 0 for at in offsets) and offsets == sorted(offsets)


def main():
    errors = []

    def check(ok, message):
        if not ok:
            errors.append(message)

    paths = sorted(REFORGE_DIR.glob("ReforgeUIManager*.cs")) + [REFORGE_DIR / "ReforgePropertyRow.cs"]
    sources = {path.name: read(path) for path in paths}

    # 1. 自绘界面
    for name, text in sources.items():
        for match in HEX_IN_STRING.finditer(text):
            errors.append("%s: 字符串里写死了颜色 %s（改用 BossRushUIColors）" % (name, match.group(0)[:60]))
        for match in PURE_COLORS.finditer(text):
            errors.append("%s: 使用了纯色 %s（改用 BossRushUIColors）" % (name, match.group(0)))
        for match in OFFICIAL_VIEW.finditer(text):
            errors.append("%s: 又去碰官方界面了（%s）" % (name, match.group(0)))

    shell = sources["ReforgeUIManager.cs"]
    page = sources["ReforgeUIManager_Reforge.cs"]
    run = sources["ReforgeUIManager_AutoReforge.cs"]
    affix = sources["ReforgeUIManager_AffixForge.cs"]
    row = sources["ReforgePropertyRow.cs"]

    # 2. 两步固定
    click = method_body(page, "private void OnPropertyLockClick(ReforgePropertyRow row)")
    first = re.search(r"if \(!ReferenceEquals\(pendingLockRow, row\)\)\s*\{[^{}]*pendingLockUntil = Time\.unscaledTime \+ PropertyLockConfirmSeconds;"
                      r"[^{}]*return;\s*\}", click)
    consume = click.find("row.TryChangeLockWithMaterial(locking, locking ? ColdQuenchFluidConfig.TYPE_ID : TemperingSolventConfig.TYPE_ID)")
    check(first and consume > first.end(), "固定 / 解除的第一下必须只进待确认并 return，第二下才扣冷淬液 / 回火液")
    check("Time.unscaledTime >= pendingLockUntil" in method_body(page, "private void TickPropertyLockPending()")
          and "TickPropertyLockPending();" in method_body(shell, "private void Update()"), "待确认必须有实时超时")
    check("CancelPropertyLockPending();" in method_body(page, "private void ShowReforgeItem()"), "换物品必须撤回待确认")
    change = method_body(row, "internal bool TryChangeLockWithMaterial(bool locked, int materialTypeId)")
    check(in_order(change, ["applyingPropertyChange = true;", "SkyIslandInventoryTransaction.TryReserve(", "using (material)",
                            "PropertyLockSystem.LockProperty(TargetItem, PropertyKey, PropType)",
                            "if (!changed && IsLocked != locked) return false;", "material.Commit();"]),
          "固定 / 解除必须独占预留材料、核对实际锁标记后提交，失败还原原件")
    check("finally { applyingPropertyChange = false; }" in change, "材料事务必须释放重入门")
    check("ItemFactory.ConsumeItem(" not in click + change, "固定 / 解除不得回到不能判断提交结果的 ConsumeItem")

    # 3. 词缀锁定与价钱
    lock_click = method_body(affix, "private void OnAffixLockClick(int slot, AffixSlotView view)")
    check(re.search(r"if \(view\.Locked\)\s*\{\s*RequestAffixUnlock\(slot, view\);\s*return;", lock_click), "已锁的槽点按钮必须弹确认")
    request = method_body(affix, "private void RequestAffixUnlock(int slot, AffixSlotView view)")
    check("BossRushConfirmDialog.Show(" in request
          and re.search(r"OnConfirm = delegate \{[^}]*AffixForgeSystem\.UnlockSlot\(", request)
          and affix.count("AffixForgeSystem.UnlockSlot(") == 1, "词缀界面只能在确认回调里调一次 UnlockSlot")
    system = read(ROOT / "Integration/AffixForge/AffixForgeSystem.cs")
    check("!LeavesUnlockedSlotAfterLock(item)" in method_body(system, "public static AffixForgeResult LockSlot(Item item, int slotIndex)")
          and "bool canLock = definition != null && !view.Locked && AffixForgeSystem.LeavesUnlockedSlotAfterLock(selectedItem);" in affix,
          "「锁定」挂不挂与 LockSlot 的拒绝必须同一判据")
    check("bool canUnlock = definition != null && view.Locked;" in affix, "未知词缀不给解锁（解锁后下一次随机会抹掉它）")
    check("FormatAmount(moneyCost)" in method_body(affix, "private void RefreshAffixCosts(AffixForgeResult result)"), "「随机词缀」按钮必须写价钱")
    check("FormatAmount(totalCost)" in method_body(run, "private void RefreshReforgeButtons("), "「重铸」按钮必须写价钱")

    # 4. 停手与连洗
    check("mainButton.interactable = reforgeReady && !held && !running;" in run, "出 Max / Min 后主按钮必须停用，否则不会停手")
    check("TickReforgeRun();" in method_body(shell, "private void Update()"), "停手与连洗必须每帧驱动，否则按钮不会恢复")
    check("StopAutoReforge();" in method_body(shell, "private void Release()")
          and "view.Release();" in method_body(shell, "public static void CloseUI()")
          and "Release();" in method_body(shell, "private void OnDestroy()"), "关界面必须停下连洗")
    check("StopAutoReforge();" in method_body(shell, "private void SelectItem(Item item)"), "换物品必须停下连洗")
    check("StopAutoReforge();" in method_body(shell, "private void SwitchPage()"), "切到词缀页必须停下连洗")

    # 5. 词缀名框高
    size = re.search(r"const float NameFontSize = ([\d.]+)f;", shell)
    height = re.search(r"const float AffixNameHeight = ([\d.]+)f;", affix)
    need = math.ceil(float(size.group(1)) * CJK_LINE_RATIO) + TMP_VERTICAL_MARGIN if size else 0
    check(size and height and float(height.group(1)) >= need, "词缀名框高放不下一行中文（至少 %d）：TMP 会把整行清空" % need)

    for error in errors:
        print("[FAIL] " + error)
    print("ReforgeUIFeelGuard: " + ("FAIL" if errors else "PASS"))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
