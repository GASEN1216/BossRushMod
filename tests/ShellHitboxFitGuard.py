#!/usr/bin/env python3
"""自制身体的受击壳：判定跟着看得见的身体走。

2026-12-18 实测（隔离副本，仓库货堆长虫）：官方爆头球挂在藏起来的熊模型头盔插槽下，跟着看不见的熊头转，
离看得见的虫头 2.4 米；受击胶囊在壳中心，虫头只罩住一小半——玩家「只能从出血位置判断打哪里」。
麦垛怪的爆头球同样落在草垛前沿外面。owner 问「百兽志的怪是不是都没有爆头判定」，按此修正。不变式：

1. CharacterShellVisuals 提供 MoveHead（官方 HeadCollider 从头盔插槽挪到 anchor 下）、FitCapsule
   （mainDamageReceiver 的胶囊水平挪位、改半径）与 ReturnHitboxes（放回插槽、胶囊还原）；Restore 先 ReturnHitboxes。
2. BestiaryBody.Frame 在摆姿势之前一次性 FitHitboxes；FitHitboxes 跳过群飞与当崽养的，分节把爆头球挂到第一节、
   受击胶囊每帧（摆完姿势后）跟着第一节（出招时头会扑出去），其余把爆头球放在整具身体顶上；
   Collapse、Dispose、RideOn 都先 ReturnHitboxes 并停掉胶囊跟随。
3. 沙暴冠军（沙身藏了鸭模型）的爆头球挪到两眼处（与 UpdateEyes 同一组 2.25 / 0.42），Dissipate 时放回。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SHELL = "Utilities/CharacterShellVisuals.cs"
BODY = "Bestiary/Body/BestiaryBody.cs"
CHAMP = "Integration/SandstormChampion/SandstormChampionBody.cs"


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def strip_comments(code):
    code = re.sub(r"/\*[\s\S]*?\*/", "", code)
    return re.sub(r"//[^\n]*", "", code)


def body_of(code, signature):
    i = code.find(signature)
    if i < 0:
        return ""
    j = code.find("{", i)
    depth = 0
    for k in range(j, len(code)):
        if code[k] == "{":
            depth += 1
        elif code[k] == "}":
            depth -= 1
            if depth == 0:
                return code[j:k + 1]
    return ""


def main():
    errors = []
    shell = strip_comments(read(SHELL))
    move = body_of(shell, "internal void MoveHead(")
    fit = body_of(shell, "internal void FitCapsule(")
    ret = body_of(shell, "internal void ReturnHitboxes()")
    restore = body_of(shell, "internal void Restore(")
    if "HelmatSocket" not in move or "GetComponentInChildren<HeadCollider>(true)" not in move or "SetParent(anchor, false)" not in move:
        errors.append("MoveHead 要从模型头盔插槽取官方 HeadCollider 挪到 anchor 下")
    if "t.position += center - sphere.transform.TransformPoint(sphere.center)" not in move \
            or "radius / now" not in move:
        errors.append("MoveHead 要按球心对准 center、按世界半径 radius 缩放")
    if "mainDamageReceiver.GetComponent<CapsuleCollider>()" not in fit or "capsule.radius = radius / scale" not in fit \
            or "capsuleCenter.y" not in fit:
        errors.append("FitCapsule 要挪 mainDamageReceiver 的胶囊（水平挪、高度不动）并按世界半径设半径")
    if "SetParent(headHome, false)" not in ret or "capsule.radius = capsuleRadius" not in ret:
        errors.append("ReturnHitboxes 要把爆头球放回插槽、胶囊半径还原")
    if not restore.lstrip("{ \r\n\t").startswith("ReturnHitboxes();"):
        errors.append("Restore 要先 ReturnHitboxes（壳死活都放回判定）")

    body = strip_comments(read(BODY))
    frame = body_of(body, "internal float Frame(")
    fit_body = body_of(body, "private void FitHitboxes()")
    collapse = body_of(body, "internal void Collapse(")
    dispose = body_of(body, "internal void Dispose()")
    ride = body_of(body, "internal void RideOn(")
    f_fit, f_pose = frame.find("if (!hitboxFitted) FitHitboxes();"), frame.find("switch (Kind)")
    if f_fit < 0 or f_pose < 0 or f_fit > f_pose:
        errors.append("Frame 要在摆姿势（switch (Kind)）之前一次性 FitHitboxes")
    if "hitboxFitted = true;" not in fit_body or "cub || Kind == BestiaryBodyKind.Swarm" not in fit_body:
        errors.append("FitHitboxes 只做一次，跳过群飞与当崽养的")
    if "shellVisuals.FitCapsule(shell, body.center" not in fit_body or "shellVisuals.MoveHead(shell, parts[0], body.center" not in fit_body \
            or "capsuleAnchor = parts[0].InverseTransformPoint(body.center);" not in fit_body or "capsuleFollows = true;" not in fit_body:
        errors.append("分节：受击胶囊与爆头球挪到第一节，胶囊记下第一节里的锚点并开启跟随")
    f_follow = frame.find("if (capsuleFollows) shellVisuals.FitCapsule(shell, parts[0].TransformPoint(capsuleAnchor), capsuleRadius);")
    f_scale = frame.find("t.localScale = scale * rootScale;")
    if f_follow < 0 or f_scale < 0 or f_follow < f_scale:
        errors.append("分节的受击胶囊要在每帧摆完姿势后跟着第一节走")
    if "shellVisuals.MoveHead(shell, root.transform, new Vector3(body.center.x, body.max.y - r, body.center.z), r)" not in fit_body:
        errors.append("其余身体：爆头球放在整具身体顶上那一截")
    for name, part in (("Collapse", collapse), ("Dispose", dispose), ("RideOn", ride)):
        if "shellVisuals.ReturnHitboxes();" not in part or "capsuleFollows = false;" not in part:
            errors.append(name + " 要先 ReturnHitboxes 并停掉胶囊跟随（爆头球别跟着散架的身体一起销毁）")
    d_ret, d_destroy = dispose.find("shellVisuals.ReturnHitboxes();"), dispose.find("Destroy(root)")
    if d_ret < 0 or d_destroy < 0 or d_ret > d_destroy:
        errors.append("Dispose 要在销毁身体之前放回爆头球")

    champ = strip_comments(read(CHAMP))
    attach = body_of(champ, "internal static SandstormChampionBody Attach(")
    dissipate = body_of(champ, "internal void Dissipate()")
    eyes = body_of(champ, "private void UpdateEyes(")
    if "body._hitbox.MoveHead(boss, go.transform, go.transform.TransformPoint(new Vector3(0f, 2.25f * body._scale, 0.42f * body._scale))" not in attach:
        errors.append("沙暴冠军的爆头球要挪到两眼处（身体根下 2.25 / 0.42 倍缩放）")
    if "Vector3.up * (2.25f * _scale) + fwd * (0.42f * _scale)" not in eyes:
        errors.append("沙暴冠军的眼睛位置变了：同步爆头球的 2.25 / 0.42")
    if "_hitbox.ReturnHitboxes();" not in dissipate:
        errors.append("沙暴冠军退场时要放回爆头球")

    if errors:
        print("ShellHitboxFitGuard FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("ShellHitboxFitGuard PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
