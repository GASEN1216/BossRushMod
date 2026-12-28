#!/usr/bin/env python3
"""AimKeySkillSuppressGuard — 用瞄准键放技能的武器，技能和官方瞄准不能一起触发（owner 2026-12-25 定）。

官方瞄准（镜头推近、走路变慢）是事件驱动的：按下那一下写 true，松开写 false。Mod 里用同一个键放技能的武器，
要在按着的时候把它压回 false。

1. 霜之哀伤、召唤法杖、噬魂挽歌：技能跟的是官方瞄准动作（玩家改键后跟着走），压瞄准的条件也要认那个动作，
   不能只看鼠标右键；不然改过键的玩家按新键，技能和官方瞄准一起出。
2. 星阙、折月：拿着就每帧压，Update 和 LateUpdate 各一遍。
3. 焚皇断界戟：读键的那一个函数同时喂给预览和压瞄准，里面要问到官方动作的按住状态。
4. 星阙的说明写「瞄准键（默认右键）」，不写死「按住右键」：它只认官方瞄准动作，改了键就不是右键了。
5. 另外五把（焚皇断界戟、霜之哀伤、召唤法杖、噬魂挽歌、折月）的说明和百科同样写「瞄准键（默认右键）」，
   不单写「右键」（owner 2026-12-25 定「统一改掉」）。只查字符串字面量，注释里的「右键」不管。

6. 六把武器读键都不看指针有没有压在界面上（IsPointerOverGameObject）：官方战斗输入没有这道判断，
   光标扫过局内 HUD 时技能放不出来、反倒进了官方瞄准。另外四把压瞄准那一句 Update、LateUpdate 各一遍。
7. 星阙：没按着也没收到「这一帧松开」就作废蓄势。切出窗口时输入系统只清状态、不报松开，不作废的话左键一直被挡着。
8. 全屏的演出和弹窗（调 BossRushUI.CreateBackdrop 的）要占住输入：共享模态租约、官方 InputManager.DisableInput 或官方 View。
   第 6 条去掉指针判断以后，光有一层遮罩拦不住瞄准键；许愿台抽奖动画漏了，演出期间按右键就放出技能（2026-12-25 实机查出）。
   只查到文件这一级：文件里有占用的调用就算过，不查归还，也分不清一份文件里的两个界面。

文本守卫只能钉住「条件在」，防不住官方那边换了写法；改键后的实际手感要在游戏里试。
"""
import io
import os
import re
import sys

from cs_source_util import clean_source

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

MANAGERS = (
    ("霜之哀伤", "Integration/Frostmourne/FrostmourneAbilityManager.cs"),
    ("召唤法杖", "Integration/NewWeapons/SummonStaff/SummonStaffManager.cs"),
    ("噬魂挽歌", "Integration/PhantomWitch/PhantomWitchScytheAbilityManager.cs"),
)
STAFF = "Integration/NewWeapons/AstralStaff/AstralStaffController.cs"
STAFF_TEXT = "Integration/NewWeapons/AstralStaff/AstralStaffConfig.cs"
ZHEYUE = "Integration/NewWeapons/Zheyue/ZheyueController.cs"
HALBERD = "Integration/DragonKing/Weapons/FenHuangHalberdAbilityManager.cs"
SKILL_TEXT = (
    ("焚皇断界戟", "Integration/DragonKing/Weapons/FenHuangHalberdConfig.cs"),
    ("霜之哀伤", "Integration/Frostmourne/FrostmourneConfig.cs"),
    ("召唤法杖", "Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs"),
    ("折月", "Integration/NewWeapons/Zheyue/ZheyueConfig.cs"),
    ("噬魂挽歌", "Integration/PhantomWitch/PhantomWitchScytheConfig.cs"),
)
WIKI = (
    ("WikiContent/zh/equipment/equipment__astral_staff.md", "按住瞄准键（默认右键）蓄势", "按住右键"),
    ("WikiContent/en/equipment/equipment__astral_staff.md", "Hold the aim key (right-click by default) to charge", "Hold right-click"),
    ("WikiContent/zh/equipment/equipment__halberd.md", "龙皇裂地（瞄准键，默认右键）", "按住右键"),
    ("WikiContent/zh/equipment/equipment__frostmourne.md", "亡灵召唤（瞄准键，默认右键）", "（右键）"),
    ("WikiContent/zh/equipment/equipment__summon_staff.md", "灵魂投射（瞄准键，默认右键）", "（右键）"),
    ("WikiContent/zh/equipment/equipment__phantom_scythe.md", "挽歌领域（瞄准键，默认右键）", "（右键）"),
    ("WikiContent/zh/equipment/equipment__moonfold.md", "**瞄准键（默认右键）：**", "**右键：**"),
    ("WikiContent/en/equipment/equipment__halberd.md", "Dragon Lord Fissure (Aim Key, Right-Click by Default)", "(Right Click)"),
    ("WikiContent/en/equipment/equipment__frostmourne.md", "Undead Summoning (Aim Key, Right-Click by Default)", "(Right Click)"),
    ("WikiContent/en/equipment/equipment__summon_staff.md", "Soul Projection (Aim Key, Right-Click by Default)", "(Right Click)"),
    ("WikiContent/en/equipment/equipment__phantom_scythe.md", "Requiem Realm (Aim Key, Right-Click by Default)", "(Right Click)"),
    ("WikiContent/en/equipment/equipment__moonfold.md", "**Aim key (right-click by default):**", "**Right-click:**"),
)
SUPPRESS = "LevelManager.Instance.InputManager.SetAdsInput(false);"
CLAIMS = re.compile(r"\bClaimModalInput\s*\(|\bInputManager\s*\.\s*DisableInput\s*\(|\bclass\s+\w+\s*:\s*View\b")
# 占用写在同一个界面的另一个文件里的，点名是哪份；那份里也要真的占。
CLAIMED_IN = {
    "BossFilter/BossFilterUi.cs": "BossFilter/BossFilter.cs",
    "Integration/Codex/CodexView_Bestiary.cs": "Integration/Codex/CodexView.cs",
    "Integration/Codex/CodexView_Grid.cs": "Integration/Codex/CodexView.cs",
    "Integration/WikiUIManager_InkView.cs": "Integration/WikiUIManager.cs",
}
BACKDROP_HOME = "Common/UI/BossRushUI.cs"


def raw(path):
    full = os.path.join(ROOT, *path.split("/"))
    if not os.path.isfile(full):
        return ""
    with io.open(full, "r", encoding="utf-8-sig", errors="ignore") as fh:
        return fh.read()


def read(path):
    return clean_source(raw(path))


def literals(text):
    """非注释行里的字符串字面量拼在一起：只看玩家读得到的字。"""
    out = []
    for line in text.splitlines():
        if line.lstrip().startswith("//"):
            continue
        out.extend(re.findall(r'"((?:[^"\\]|\\.)*)"', line))
    return "\n".join(out)


def compact(text):
    return re.sub(r"\s+", "", text)


def compiled():
    """正式编译清单里的源码（正斜杠相对路径）。"""
    listed = re.findall(r"^echo\((\S.*?\.cs)\s*$", raw("compile_official.bat"), re.M)
    return sorted({p.replace("\\", "/") for p in listed})


def body(source, signature):
    """唯一签名对应的方法体（去空白）；找不到或不唯一返回空串，由调用方判红。"""
    if source.count(signature) != 1:
        return ""
    start = source.index("{", source.index(signature))
    depth = 0
    for i in range(start, len(source)):
        depth += (source[i] == "{") - (source[i] == "}")
        if depth == 0:
            return compact(source[start + 1:i])
    return ""


def before(text, first, second):
    a = text.find(first)
    b = text.find(second)
    return a >= 0 and b >= 0 and a < b


def main():
    errors = []

    def require(ok, message):
        if not ok:
            errors.append(message)

    shortcuts = read("Patches/UI/ModalInputShortcutPatch.cs")
    targets = body(shortcuts, "private static IEnumerable<MethodBase> TargetMethods()")
    for name in ("OnUIInventoryInput", "OnUIMapInput", "OnUIQuestViewInput", "OnReloadInput"):
        require("nameof(CharacterInputControl." + name + ")" in targets, "模态输入缺少拦截 " + name)
    require("BossRushUIKit.BlocksOfficialViewKeys" in shortcuts and "[HarmonyPrefix]" in shortcuts,
            "模态输入需要在官方回调之前拦截")

    # ---- 1. 三把跟官方瞄准动作走的武器
    for name, path in MANAGERS:
        source = read(path)
        require(source, "缺少 " + path)
        if not source:
            continue
        require('protectedoverridestringGetInputActionName(){return"ADS";}' in compact(source),
                path + "：" + name + " 的技能要跟官方瞄准动作 ADS 走")
        press = body(source, "private bool IsAdsPressed()")
        require("returnIsInputPressed();" in press and "GetMouseButton" not in press,
                path + "：技能只走官方动作，失效时由基类回退右键")
        text = body(source, "private void SuppressVanillaAdsIfNeeded()")
        require(text, path + "：找不到唯一的 SuppressVanillaAdsIfNeeded")
        require(before(text, "if(!adsPressed){try{boolheld;if(TryReadInputHeld(outheld))adsPressed=held;}catch{}}",
                       "if(!adsPressed&&!IsActionRunning)"),
                path + "：" + name + " 压官方瞄准的条件要认官方瞄准动作的按住状态（TryReadInputHeld），而且排在早返之前")
        require(before(text, "if(!adsPressed&&!IsActionRunning)", SUPPRESS),
                path + "：" + name + " 要在按着技能键或技能进行中时把官方瞄准压回 false")

    # ---- 2. 星阙、折月：拿着就每帧压
    staff = read(STAFF)
    require(staff, "缺少 " + STAFF)
    if staff:
        flat = compact(staff)
        require(SUPPRESS in body(staff, "private static void SuppressVanillaAds()"),
                STAFF + "：SuppressVanillaAds 要把官方瞄准压回 false")
        require(before(flat, "wasHolding=true;SuppressVanillaAds();TickInput(player);", "privatevoidLateUpdate()"),
                STAFF + "：拿着星阙时 Update 里先压官方瞄准再读键")
        require("if(wasHolding)SuppressVanillaAds();" in body(staff, "private void LateUpdate()"),
                STAFF + "：拿着星阙时 LateUpdate 里再压一遍官方瞄准")
        require('actions.GetType().GetField("ADS"' in flat,
                STAFF + "：星阙的重击键取官方瞄准动作 ADS")

    zheyue = read(ZHEYUE)
    require(zheyue, "缺少 " + ZHEYUE)
    if zheyue:
        flat = compact(zheyue)
        require("level.InputManager.SetAdsInput(false);" in body(zheyue, "private static void CalmAim()"),
                ZHEYUE + "：CalmAim 要把官方瞄准压回 false")
        require(flat.count("CalmAim();") >= 2 and "if(wasHolding)CalmAim();" in flat,
                ZHEYUE + "：拿着折月时 Update 和 LateUpdate 都要压官方瞄准")

    # ---- 3. 断界戟：同一份读键结果喂给预览和压瞄准
    halberd = read(HALBERD)
    require(halberd, "缺少 " + HALBERD)
    if halberd:
        state = body(halberd, "private void GetAdsInputState(out bool held, out bool pressed, out bool released)")
        require(state, HALBERD + "：找不到唯一的 GetAdsInputState")
        require("held=IsAdsInputHeld();" in state and "pressed=IsInputPressed();" in state,
                HALBERD + "：GetAdsInputState 要问到官方瞄准动作（按下和按住）")
        require("GetMouseButton" not in state and "released=IsAdsReleasedThisFrame();" in state,
                HALBERD + "：不要在读取官方动作前直接响应鼠标")
        for method, action, flag, fallback in (
            ("IsAdsInputHeld", "Held", "held", "GetMouseButton"),
            ("IsAdsReleasedThisFrame", "ReleasedThisFrame", "released", "GetMouseButtonUp"),
        ):
            check = body(halberd, "private bool " + method + "()")
            require(before(check, "if(TryReadInput" + action + "(out" + flag + ")){" + "return" + flag + ";}",
                           "Input." + fallback + "(1)"), HALBERD + "：只有读不到官方动作才能回退鼠标 " + method)
        flat = compact(halberd)
        require(before(flat, "GetAdsInputState(outbooladsHeld,outbooladsPressed,outbooladsReleased);if(!adsHeld&&!adsPressed&&!adsReleased&&!IsActionRunning&&!isPreviewing){return;}",
                       SUPPRESS),
                HALBERD + "：压官方瞄准要用 GetAdsInputState 的结果（鼠标右键和官方动作都算）")

    # ---- 6. 不看指针悬停；四把在 Update、LateUpdate 里各压一遍
    for path in [p for _, p in MANAGERS] + [HALBERD, STAFF, ZHEYUE]:
        require("IsPointerOverGameObject" not in read(path),
                path + "：读瞄准键时不要看指针有没有压在界面上，光标扫过 HUD 会放不出技能、反倒进官方瞄准")
    for path in [p for _, p in MANAGERS] + [HALBERD]:
        source = read(path)
        for signature in ("protected override void Update()", "private void LateUpdate()"):
            require("SuppressVanillaAdsIfNeeded();" in body(source, signature),
                    path + "：" + signature + " 里要压一遍官方瞄准")
    # ---- 7. 星阙：丢了「松开」也要作废蓄势
    require(before(body(staff, "private void TickInput(CharacterMainControl player)"),
                   "if(heavyRunning)return;if(!held&&!pressed&&!released&&pressTime>=0f){charging=false;pressTime=-1f;chargeProgress=0f;return;}",
                   "if(pressed&&pressTime<0f)"),
            STAFF + "：没按着也没收到松开时要作废蓄势（切出窗口不报松开），不然左键一直被挡着")

    # ---- 8. 全屏的演出和弹窗要占住输入
    screens = [p for p in compiled() if p != BACKDROP_HOME and "CreateBackdrop" in raw(p) and "BossRushUI.CreateBackdrop(" in read(p)]
    require(len(screens) >= 20, "全屏界面只找到 %d 处：CreateBackdrop 改名或编译清单换了写法，同步本守卫" % len(screens))
    for path in screens:
        home = CLAIMED_IN.get(path, path)
        require(CLAIMS.search(read(home)),
                path + "：全屏遮罩只盖画面、不拦操作，要占住输入（ClaimModalInput / InputManager.DisableInput / 官方 View），不然按瞄准键会放出手上武器的技能")

    # ---- 4. 星阙的文字
    text = raw(STAFF_TEXT)
    require(text, "缺少 " + STAFF_TEXT)
    if text:
        require("按住瞄准键（默认右键）蓄势也会聚势" in text, STAFF_TEXT + "：中文说明要写「按住瞄准键（默认右键）蓄势」")
        require("Hold the aim key (right-click by default) to charge" in text, STAFF_TEXT + "：英文说明要写 aim key (right-click by default)")
        require("按住右键" not in text and "Hold right-click" not in text,
                STAFF_TEXT + "：说明里不要再写死「按住右键」/ Hold right-click")
    # ---- 5. 另外五把的文字
    for name, path in SKILL_TEXT:
        text = raw(path)
        require(text, "缺少 " + path)
        if not text:
            continue
        shown = literals(text)
        require("瞄准键（默认右键）" in shown, path + "：" + name + "的中文说明要写「瞄准键（默认右键）」")
        require("aim key (right-click by default)" in shown,
                path + "：" + name + "的英文说明要写 aim key (right-click by default)")
        rest = shown.replace("默认右键", "").replace("right-click by default", "")
        require("右键" not in rest and not re.search(r"right[- ]click|right mouse", rest, re.I),
                path + "：" + name + "的说明里不要再单写「右键」/ right-click")

    for path, want, banned in WIKI:
        page = raw(path)
        require(page, "缺少 " + path)
        if page:
            require(want in page, path + "：要写 " + want)
            require(banned not in page, path + "：不要再写死 " + banned)

    if errors:
        print("FAIL AimKeySkillSuppressGuard")
        for e in errors:
            print("  " + e)
        return 1
    print("PASS AimKeySkillSuppressGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
