"""InputActionBindingGuard：按名字取的官方输入动作，每帧读状态只走绑好的委托，委托跟着动作对象走。

背景（2026-12-24 内存审计 MEM03 与当天自审）：编译清单没有 InputSystem 引用，官方输入动作只能按名字取。
拿着武器时每帧都要问「按下 / 按住 / 松开」，以前用 MethodInfo.Invoke，每次都把返回值装箱。
现在统一经 ReflectionCache.BindBool 绑成 Func<bool>。委托拿着动作对象：动作一换（切图后重新取），
委托必须一起放下，否则读的还是旧动作。

不变式：
1. 三个状态名（WasPressedThisFrame / IsPressed / WasReleasedThisFrame）在整个编译清单里只作为
   BindBool 或 TryReadInput 的实参出现：别处按名字取出 MethodInfo 再每帧 Invoke 的写法进不来。
   「按住」用 IsPressed：官方 InputAction 上没有 ReadValueAsButton（那是回调参数 CallbackContext 的方法），
   以前按这个名字去绑永远绑不上，每次读都白查一遍再回退到旧输入；编译清单里不许再出现这个名字。
2. EquipmentAbilityManager：cachedInputAction 只在 SetInputAction 里赋值，SetInputAction 同时放下三个委托；
   切图和清理都走 SetInputAction(null)；三个状态各走自己的委托和方法名。
3. AstralStaffController：adsAction 只在 SetAdsAction 里赋值，三个委托在那里一起重绑；切图走 SetAdsAction(null)。
4. ZheyueController：瞄准键委托经 BindBool 绑（切图放下由 ZheyueWiringGuard 钉）。
5. BindBool 核对「无参、返回 bool」后才绑，绑不上返回 null（调用方照旧走备用检测）。
6. 子类改写 OnSceneChanged 时必须调 base.OnSceneChanged()：放下旧动作的那一步在基类里，漏了就一直读上一张图的按键。

委托换动作、切图后不读旧动作、读不到走备用键，由 EquipmentResourceScene 执行回归在生产代码上实跑。
委托在真实输入动作上绑不绑得上、读数和反射是否一致，只有实机能证（L3）：2026-12-25 隔离副本里三个名字都绑上，
往按键塞按下 / 松开 29 帧，委托与反射读数逐帧一致。
"""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))

from compile_list import parse_compile_sources  # noqa: E402
from cs_source_util import clean_source  # noqa: E402

CACHE = "Common/Utils/ReflectionCache.cs"
BASE = "Common/Equipment/EquipmentAbilityManager.cs"
ASTRAL = "Integration/NewWeapons/AstralStaff/AstralStaffController.cs"
ZHEYUE = "Integration/NewWeapons/Zheyue/ZheyueController.cs"

STATE_NAME = re.compile(r'"(?:WasPressedThisFrame|IsPressed|WasReleasedThisFrame)"')
# InputAction 上不存在的名字：按它绑永远是 null
DEAD_NAME = '"ReadValueAsButton"'
# 状态名前面只能是这两种调用的开头：BindBool(<对象>,  或  TryReadInput(ref <委托字段>,
# （压掉空白以后 return 会和方法名粘在一起，所以不要求词边界）
ALLOWED_BEFORE = re.compile(r"(?:BindBool\([\w.]+,|TryReadInput\(ref\w+,)$")
BINDER = "BossRush.Common.Utils.ReflectionCache.BindBool"
MANAGER_BASE = "EquipmentAbilityManager<"
SCENE_OVERRIDE = "public override void OnSceneChanged()"

BIND_BODY = ("if(target==null||string.IsNullOrEmpty(methodName))returnnull;"
             "try{MethodInfomethod=GetMethod(target.GetType(),methodName,BindingFlags.Public|BindingFlags.Instance);"
             "if(method==null||method.ReturnType!=typeof(bool)||method.GetParameters().Length!=0){returnnull;}"
             "return(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),target,method);}"
             "catch{returnnull;}")
SET_INPUT_BODY = "cachedInputAction=action;inputPressedThisFrame=null;inputHeld=null;inputReleasedThisFrame=null;"
TRY_READ_BODY = ("value=false;if(cachedInputAction==null)returnfalse;"
                 "if(bound==null){bound=Utils.ReflectionCache.BindBool(cachedInputAction,methodName);if(bound==null)returnfalse;}"
                 "value=bound();returntrue;")
SET_ADS_BODY = ("adsAction=action;"
                "readButton=" + BINDER + '(action,"IsPressed");'
                "wasPressed=" + BINDER + '(action,"WasPressedThisFrame");'
                "wasReleased=" + BINDER + '(action,"WasReleasedThisFrame");')


def compact(text):
    return re.sub(r"\s+", "", text)


def assignments(text, name):
    """name 被赋值几次（带初值的声明也算，写成 this.name / base.name 也算，== 不算）。"""
    return len(re.findall(r"(?<![\w.])(?:(?:this|base)\s*\.\s*)?" + re.escape(name) + r"\s*=(?!=)", text))


def validate(root=ROOT):
    errors = []

    def code(path):
        file = root / path
        if not file.exists():
            errors.append(path + ": 文件不在")
            return ""
        return clean_source(file.read_text(encoding="utf-8-sig"))

    def body(text, signature, label):
        if text.count(signature) != 1:
            errors.append(label + ": 方法签名不唯一或缺失 " + signature)
            return ""
        start = text.index("{", text.index(signature)) + 1
        depth, end = 1, start
        while depth and end < len(text):
            depth += {"{": 1, "}": -1}.get(text[end], 0)
            end += 1
        return compact(text[start:end - 1])

    # ---------- 5：绑定入口 ----------
    cache = code(CACHE)
    if cache and body(cache, "public static Func<bool> BindBool(object target, string methodName)", CACHE) != BIND_BODY:
        errors.append(CACHE + ": BindBool 必须先核对「无参、返回 bool」再 Delegate.CreateDelegate，绑不上返回 null、不抛异常")

    # ---------- 2：装备能力基类 ----------
    base = code(BASE)
    if base:
        if body(base, "private void SetInputAction(object action)", BASE) != SET_INPUT_BODY:
            errors.append(BASE + ": SetInputAction 换动作时必须把三个状态委托一起放下")
        if body(base, "private bool TryReadInput(ref Func<bool> bound, string methodName, out bool value)", BASE) != TRY_READ_BODY:
            errors.append(BASE + ": TryReadInput 必须是「没有动作返回 false；委托按需经 BindBool 绑在当前动作上；绑不上返回 false；否则调委托」")
        if body(base, "protected bool TryReadInputHeld(out bool held)", BASE) != 'returnTryReadInput(refinputHeld,"IsPressed",outheld);':
            errors.append(BASE + ": TryReadInputHeld 必须用 inputHeld 委托读 IsPressed（InputAction 上没有 ReadValueAsButton）")
        if body(base, "protected bool TryReadInputReleasedThisFrame(out bool released)", BASE) != \
                'returnTryReadInput(refinputReleasedThisFrame,"WasReleasedThisFrame",outreleased);':
            errors.append(BASE + ": TryReadInputReleasedThisFrame 必须用 inputReleasedThisFrame 委托读 WasReleasedThisFrame")
        pressed = body(base, "protected virtual bool IsInputPressed()", BASE)
        if 'if(TryReadInput(refinputPressedThisFrame,"WasPressedThisFrame",outpressed)){returnpressed;}' not in pressed \
                or not pressed.endswith("returnIsInputPressedFallback();"):
            errors.append(BASE + ": IsInputPressed 必须用 inputPressedThisFrame 委托读 WasPressedThisFrame，读不到再走备用检测")
        if not body(base, "public virtual void OnSceneChanged()", BASE).startswith("SetInputAction(null);inputActionCached=false;"):
            errors.append(BASE + ": OnSceneChanged 第一件事必须是 SetInputAction(null) 并复位 inputActionCached")
        if body(base, "protected void CleanupInputCache()", BASE) != "SetInputAction(null);inputActionCached=false;":
            errors.append(BASE + ": CleanupInputCache 必须走 SetInputAction(null) 并复位 inputActionCached")
        cache_action = body(base, "protected virtual void TryCacheInputAction()", BASE)
        for token in ("SetInputAction(actionField.GetValue(inputActions));",
                      'inputPressedThisFrame=Utils.ReflectionCache.BindBool(cachedInputAction,"WasPressedThisFrame");'
                      "if(inputPressedThisFrame!=null){inputActionCached=true;"):
            if token not in cache_action:
                errors.append(BASE + ": TryCacheInputAction 缺少 " + token)
        # 声明带初值算一次
        for name, expected in (("cachedInputAction", 2), ("inputHeld", 2), ("inputReleasedThisFrame", 2), ("inputPressedThisFrame", 3)):
            if assignments(base, name) != expected:
                errors.append(BASE + ": " + name + " 的赋值应当恰好 " + str(expected) + " 处（声明、SetInputAction"
                              + ("、TryCacheInputAction" if expected == 3 else "") + "），现在 " + str(assignments(base, name)) + " 处")

    # ---------- 3：星杖 ----------
    astral = code(ASTRAL)
    if astral:
        if body(astral, "private void SetAdsAction(object action)", ASTRAL) != SET_ADS_BODY:
            errors.append(ASTRAL + ": SetAdsAction 换动作时必须把三个状态委托一起经 BindBool 重绑")
        if "SetAdsAction(null);" not in body(astral, "internal void OnSceneChanged()", ASTRAL):
            errors.append(ASTRAL + ": OnSceneChanged 必须走 SetAdsAction(null)")
        resolve = body(astral, "private void ResolveAds()", ASTRAL)
        if "SetAdsAction(adsField!=null?adsField.GetValue(actions):null);adsResolved=readButton!=null;" not in resolve:
            errors.append(ASTRAL + ": ResolveAds 取到动作后必须走 SetAdsAction，再按 readButton 是否绑上定 adsResolved")
        read = body(astral, "private void ReadAds(out bool held, out bool pressed, out bool released)", ASTRAL)
        if "held=readButton();pressed=wasPressed!=null?wasPressed():(held&&!lastAdsHeld);released=wasReleased!=null?wasReleased():(!held&&lastAdsHeld);" not in read:
            errors.append(ASTRAL + ": ReadAds 必须直接调三个委托（按下、松开绑不上时用按住的前后变化推）")
        for name in ("adsAction", "readButton", "wasPressed", "wasReleased"):
            if assignments(astral, name) != 1:
                errors.append(ASTRAL + ": " + name + " 只能在 SetAdsAction 里赋值，现在 " + str(assignments(astral, name)) + " 处")

    # ---------- 4：折月 ----------
    zheyue = code(ZHEYUE)
    if zheyue and "aimPressed=" + BINDER + '(aim,"WasPressedThisFrame");' not in body(zheyue, "private bool Pressed()", ZHEYUE):
        errors.append(ZHEYUE + ": 瞄准键委托必须经 ReflectionCache.BindBool 绑")

    # ---------- 1、2：整个编译清单 ----------
    bat = (root / "compile_official.bat").read_text(encoding="utf-8", errors="replace")
    for path in parse_compile_sources(bat):
        file = root / path
        if not file.exists():
            continue
        text = file.read_text(encoding="utf-8-sig", errors="replace")
        names = "ThisFrame" in text or '"IsPressed"' in text
        if "ReadValueAsButton" in text and DEAD_NAME in clean_source(text):
            errors.append(path + ": " + DEAD_NAME + " 在官方 InputAction 上不存在，按它绑不上；「按住」用 IsPressed")
        action = path != BASE and "cachedInputAction" in text
        manager = path != BASE and MANAGER_BASE in text
        if not names and not action and not manager:
            continue
        cleaned = clean_source(text)
        if manager and SCENE_OVERRIDE in cleaned and "base.OnSceneChanged();" not in body(cleaned, SCENE_OVERRIDE, path):
            errors.append(path + ": 改写 OnSceneChanged 时必须调 base.OnSceneChanged()，不然切图后还读着旧动作")
        if action and assignments(cleaned, "cachedInputAction"):
            errors.append(path + ": cachedInputAction 只能由 " + BASE + " 的 SetInputAction 赋值（绑在它上面的委托要一起放下）")
        if names:
            packed = compact(cleaned)
            for match in STATE_NAME.finditer(packed):
                if not ALLOWED_BEFORE.search(packed[max(0, match.start() - 80):match.start()]):
                    errors.append(path + ": 输入动作的状态 " + match.group(0) + " 只能经 ReflectionCache.BindBool 绑成委托来读"
                                  "（基类子类用 TryReadInputHeld / TryReadInputReleasedThisFrame），不按名字取 MethodInfo 再每帧 Invoke")
    return errors


def main():
    errors = validate()
    if errors:
        print("InputActionBindingGuard: FAIL")
        for error in errors:
            print("  - " + error)
        return 1
    print("InputActionBindingGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
