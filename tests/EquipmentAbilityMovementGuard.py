"""EquipmentAbilityMovementGuard：装备能力动作每帧要问官方移动组件的三件事，不走反射调用、不每帧抛异常。

背景（2026-12-24 内存审计自审 MEM07、MEM08）：
- 落地判断以前按名字反射读 Movement.IsOnGround，每次把返回值装箱；那是官方公开属性，直接读。
- 暂停地面约束以前用 MethodInfo.Invoke，飞行时每帧为参数开一个数组再装箱一个 float；
  ECM2.CharacterMovement.PauseGroundConstraint 是公开方法，编译清单本来就引用 ECM2.dll，直接调。
- 飞行想写官方移动体的 velocity，可它是只读的 ref 属性（返回 ref Vector3、没有 set）：
  反射读在游戏内嵌的 Mono 上直接抛 NotSupportedException，写更不可能。以前每个物理帧抛一次再接住、
  回退去改位置；现在缓存时就放下这种写不了的属性，两处使用点直接走回退。

不变式：
1. EquipmentAbilityAction.IsOnGround：空判断之后只读 characterController.movementControl.IsOnGround，
   官方属性抛异常时返回 false；不缓存结果、不缓存移动组件（动作换角色、角色换移动组件都要读新的）。
2. EquipmentAbilityAction.PauseGroundConstraint：把 GetCharacterMovement() 的结果当 ECM2.CharacterMovement 直接调。
3. 旧的反射缓存（pauseGroundConstraintMethod、cachedIsOnGroundProperty、cachedIsOnGroundField）不再出现。
4. CA_Flight.CacheMoveSpeedReflection：取到 velocity 属性后，写不了或是 ref 属性就放下；
   velocityProperty 只在声明、取属性、放下这三处赋值；两处使用点都先判 velocityProperty != null。
5. EquipmentAbilityMovement 执行回归登记在统一入口，并链接生产源码。

守卫只钉结构，挡不住「保留这几句、把执行路径掐掉」。行为（换角色读新的、不分配托管内存、飞行照旧靠改位置上升、
不抛异常）由 EquipmentAbilityMovement 执行回归在生产代码上实跑；官方移动体在真实游戏里的表现只有实机能证（L3）。
"""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))

from cs_source_util import clean_source  # noqa: E402

ACTION = "Common/Equipment/EquipmentAbilityAction.cs"
FLIGHT = "Integration/FlightTotem/CA_Flight.cs"
FIXTURE = "tests/fixtures/EquipmentAbilityMovement/EquipmentAbilityMovement.csproj"
RUNNER = "tools/run_runtime_regressions.py"

ON_GROUND_BODY = ("if(characterController?.movementControl==null)returnfalse;"
                  "try{returncharacterController.movementControl.IsOnGround;}catch{returnfalse;}")
PAUSE_BODY = ("try{ECM2.CharacterMovementcharacterMovement=GetCharacterMovement()asECM2.CharacterMovement;"
              "if(characterMovement!=null){characterMovement.PauseGroundConstraint(duration);}}catch{}")
VELOCITY_LOOKUP = ('velocityProperty=BossRush.Common.Utils.ReflectionCache.GetProperty('
                   'characterMovementType,"velocity",BindingFlags.Public|BindingFlags.Instance);')
VELOCITY_GATE = ("if(velocityProperty!=null&&(!velocityProperty.CanWrite||velocityProperty.PropertyType.IsByRef))"
                 "{velocityProperty=null;}")
VELOCITY_USE = "if(characterMovement!=null&&velocityProperty!=null){"
OLD_CACHES = ("pauseGroundConstraintMethod", "cachedIsOnGroundProperty", "cachedIsOnGroundField")
LINKED = ("Common/Equipment/EquipmentAbilityAction.cs", "Common/Equipment/EquipmentAbilityConfig.cs",
          "Common/Utils/ReflectionCache.cs", "Integration/FlightTotem/CA_Flight.cs", "Integration/FlightTotem/FlightConfig.cs")


def compact(text):
    return re.sub(r"\s+", "", text)


def assignments(text, name):
    """name 被赋值几次（带初值的声明也算，== 不算）。"""
    return len(re.findall(r"(?<![\w.])" + re.escape(name) + r"\s*=(?!=)", text))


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

    # ---------- 1、2、3：能力动作基类 ----------
    action = code(ACTION)
    if action:
        if body(action, "protected bool IsOnGround()", ACTION) != ON_GROUND_BODY:
            errors.append(ACTION + ": IsOnGround 必须是「空判断 → 直接读 characterController.movementControl.IsOnGround → 抛异常返回 false」，"
                          "不走反射、不缓存结果或移动组件")
        if body(action, "protected void PauseGroundConstraint(float duration)", ACTION) != PAUSE_BODY:
            errors.append(ACTION + ": PauseGroundConstraint 必须把 GetCharacterMovement() 当 ECM2.CharacterMovement 直接调，"
                          "不用 MethodInfo.Invoke（每次要开数组、装箱）")
        for name in OLD_CACHES:
            if re.search(r"(?<![\w.])" + name + r"(?!\w)", action):
                errors.append(ACTION + ": 旧的反射缓存 " + name + " 不应再出现")
        if "if(isCoolingDown&&IsOnGround()){isCoolingDown=false;" not in body(action, "private void Update()", ACTION):
            errors.append(ACTION + ": 冷却必须靠 IsOnGround() 收尾（先判 isCoolingDown，没在冷却时不问）")

    # ---------- 4：飞行 ----------
    flight = code(FLIGHT)
    if flight:
        cache = body(flight, "private static void CacheMoveSpeedReflection()", FLIGHT)
        if VELOCITY_LOOKUP + VELOCITY_GATE not in cache:
            errors.append(FLIGHT + ": CacheMoveSpeedReflection 取到 velocity 属性后必须紧跟着放下写不了的（!CanWrite 或 ref 属性），"
                          "否则每个物理帧都要抛一次异常再回退")
        if assignments(flight, "velocityProperty") != 3:
            errors.append(FLIGHT + ": velocityProperty 的赋值应当恰好 3 处（声明、取属性、放下），现在 "
                          + str(assignments(flight, "velocityProperty")) + " 处")
        for signature, what in (("private void UpdateFlightPlatform()", "物理帧更新"), ("protected override void OnAbilityStop()", "停止飞行")):
            method = body(flight, signature, FLIGHT)
            uses = method.count("velocityProperty.GetValue(") + method.count("velocityProperty.SetValue(")
            if method.count(VELOCITY_USE) != 1 or uses != 2 or method.index(VELOCITY_USE) > method.index("velocityProperty.GetValue("):
                errors.append(FLIGHT + ": " + what + "里读写速度属性之前必须先判 velocityProperty != null（一处判断、一读一写）")
        fixed = body(flight, "private void FixedUpdate()", FLIGHT)
        if fixed != "if(!Running){pendingVerticalDelta=0f;return;}UpdateFlightPlatform();":
            errors.append(FLIGHT + ": FixedUpdate 必须是「没在飞就清零返回，否则 UpdateFlightPlatform()」")

    # ---------- 5：执行回归 ----------
    project = root / FIXTURE
    if not project.exists():
        errors.append(FIXTURE + ": 执行回归工程不在")
    else:
        text = project.read_text(encoding="utf-8-sig")
        for source in LINKED:
            if '<Compile Include="../../../' + source + '"' not in text:
                errors.append(FIXTURE + ": 回归必须链接生产源码 " + source)
    runner = root / RUNNER
    if not runner.exists() or '"EquipmentAbilityMovement": "EquipmentAbilityMovement.csproj"' not in runner.read_text(encoding="utf-8-sig"):
        errors.append(RUNNER + ": EquipmentAbilityMovement 没登记进 PROJECT_FIXTURES")
    return errors


def main():
    errors = validate()
    if errors:
        print("EquipmentAbilityMovementGuard: FAIL")
        for error in errors:
            print("  - " + error)
        return 1
    print("EquipmentAbilityMovementGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
