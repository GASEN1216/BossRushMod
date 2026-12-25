"""Guard: 许愿抽奖揭晓与收场的结构不变式（2026-09-23 审美审查 UD-11 / UD-12 / UD-15 / UD-21）。

锁住三件事，任何一件退回去都会让玩家「抽到了什么都不知道」或重复拿奖：
1. 奖励只在 Complete() 里发一次：先置 finished、再回调、再走共享淡出；OnDestroy 的保底回调只在 !finished 时触发。
   收场不能退回一帧 Destroy(gameObject)。
2. Esc 在滚动阶段只「跳到揭晓」（置 skipRequested），揭晓阶段才 Complete()；只走官方取消键，不再自己读键盘：
   关许愿面板的那一下 Esc，刚建好的动画同一帧还读得到，会把整段轮带跳掉（2026-12-25）。
   点击按松开收下：收下那一刻就还回操作，还按着的左键会让全自动枪走火一两发。
   轮带循环要认 skipRequested，结束后进 PlayRevealSequence。
3. 揭晓横幅把奖品名写到屏幕上；许愿面板成功后走 BeginSuccessBeat，抽奖只在 OnClose 的
   ReleaseSuccessBeatOnClose 出口开一次。
4. 演出那几秒占住输入（2026-12-25）：界面建好就占共享模态租约、挂取消键；收下、外部销毁、创建失败三条出口都归还。
   遮罩只盖画面不拦操作时，按右键会放出手上武器的技能（实机：断界戟 4 帧、噬魂挽歌 11 帧），Esc 会打开官方暂停菜单。
5. 心愿发到一半关面板，许愿台还能再点开（2026-12-25 WISH01）：发送协程挂在面板自己身上，面板停用它就断，
   没人替它走 finally；面板停用时要把 IsSending 收掉。以后要是把协程挪到别的宿主上，这一条要跟着重写。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source


RAV = Path("Integration/WishFountain/WishFountainRewardAnimationView.cs")
REVEAL = Path("Integration/WishFountain/WishFountainRewardAnimationView_Reveal.cs")
UI = Path("Integration/WishFountain/WishFountainUI.cs")
UI_FEEL = Path("Integration/WishFountain/WishFountainUI_Feel.cs")


def fail(message: str) -> int:
    print("WishRewardRevealGuard: FAIL - " + message)
    return 1


def extract_block(text: str, signature: str) -> str:
    start = text.find(signature)
    if start == -1:
        return ""
    brace_start = text.find("{", start)
    if brace_start == -1:
        return ""
    depth = 0
    for index in range(brace_start, len(text)):
        char = text[index]
        if char == "{":
            depth += 1
        elif char == "}":
            depth -= 1
            if depth == 0:
                return text[start:index + 1]
    return ""


def main() -> int:
    for path in (RAV, REVEAL, UI, UI_FEEL):
        if not path.exists():
            return fail("missing " + path.as_posix())

    rav = clean_source(RAV.read_text(encoding="utf-8"))
    reveal = clean_source(REVEAL.read_text(encoding="utf-8"))
    ui = clean_source(UI.read_text(encoding="utf-8"))
    ui_feel = clean_source(UI_FEEL.read_text(encoding="utf-8"))

    # 1) 一次发奖 + 淡出收场
    complete = extract_block(rav, "private void Complete()")
    if not complete:
        return fail("missing Complete()")
    i_guard = complete.find("if (finished)")
    i_flag = complete.find("finished = true;")
    i_callback = complete.find("finishedCallback(rewardTypeId, rewardDisplayName)")
    if min(i_guard, i_flag, i_callback) < 0 or not (i_guard < i_flag < i_callback):
        return fail("Complete() must early-return on finished, set finished before invoking the reward callback")
    if "BossRushUIKit.PlayCloseAndDestroy(gameObject" not in complete:
        return fail("Complete() must close through the shared fade (BossRushUIKit.PlayCloseAndDestroy)")
    if "Destroy(gameObject)" in complete.replace("PlayCloseAndDestroy(gameObject", ""):
        return fail("Complete() must not destroy the overlay in one frame")
    on_destroy = extract_block(rav, "private void OnDestroy()")
    if "if (!finished && finishedCallback != null)" not in on_destroy:
        return fail("OnDestroy fallback callback must stay gated by !finished")

    # 2) Esc：滚动中跳到揭晓，揭晓中才收下
    update = extract_block(rav, "private void Update()")
    if "GetKeyDown(KeyCode.Escape)" in update:
        return fail("Update() must not handle Esc directly; route through HandleRevealInput")
    if "HandleRevealInput();" not in update:
        return fail("Update() must call HandleRevealInput()")
    handle = extract_block(reveal, "private void HandleRevealInput()")
    if "KeyCode.Escape" in rav or "KeyCode.Escape" in reveal:
        return fail("Esc must come from the cancel key only; the press that closes the wish panel is still down when this overlay is built")
    if "return;" not in extract_block(handle, "if (!revealStarted || revealElapsed < RevealDismissDelaySeconds)"):
        return fail("clicks while rolling or right after the reveal starts must do nothing")
    pressed = extract_block(handle, "if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))")
    released = extract_block(handle, "if (collecting && !Input.GetMouseButton(0) && !Input.GetMouseButton(1))")
    if "collecting = true;" not in pressed or "Complete()" in pressed or "Complete();" not in released or handle.count("Complete()") != 1:
        return fail("a click during the reveal must collect via Complete() once the button is up, or the held trigger fires the gun in hand")
    roll = extract_block(rav, "private IEnumerator PlayAnimationCoroutine()")
    if "!skipRequested" not in roll or "PlayRevealSequence()" not in roll:
        return fail("roll loop must honour skipRequested and then play the reveal")

    # 3) 屏幕上出现奖品名；许愿面板成功后停一拍、只在关闭出口开抽
    banner = extract_block(reveal, "private void ShowResultBanner(")
    if "rewardDisplayName" not in banner:
        return fail("reveal banner must put the reward name on screen")
    if "BeginSuccessBeat();" not in ui:
        return fail("successful wish must go through BeginSuccessBeat()")
    on_close = extract_block(ui, "protected override void OnClose()")
    if "ReleaseSuccessBeatOnClose();" not in on_close:
        return fail("OnClose must release the pending draw via ReleaseSuccessBeatOnClose()")
    release = extract_block(ui_feel, "private void ReleaseSuccessBeatOnClose()")
    i_check = release.find("if (!rewardPendingOnClose)")
    i_clear = release.find("rewardPendingOnClose = false;")
    i_notify = release.find("NotifyClosedAfterSuccessfulWish();")
    if min(i_check, i_clear, i_notify) < 0 or not (i_check < i_clear < i_notify):
        return fail("ReleaseSuccessBeatOnClose must be idempotent (check, clear, then start the draw)")
    if ui.count("NotifyClosedAfterSuccessfulWish();") != 0:
        return fail("WishFountainUI.cs must not start the draw directly; only ReleaseSuccessBeatOnClose may")

    # 4) 演出期间占住输入，三条出口都归还
    initialize = extract_block(rav, "private void Initialize()")
    if 'modalLease = BossRushUIKit.ClaimModalInput(gameObject,' not in initialize:
        return fail("Initialize() must claim the shared modal input lease")
    if "cancelKey = PetNestCancelKey.Attach(gameObject, OnCancelKey, null);" not in initialize:
        return fail("Initialize() must attach the cancel key, otherwise Esc opens the vanilla pause menu")
    give_back = extract_block(rav, "private void ReleaseInput()")
    if "cancelKey.Detach();" not in give_back or "modalLease.Release();" not in give_back:
        return fail("ReleaseInput() must detach the cancel key and release the lease")
    settled = extract_block(complete, "finally")
    if settled.find("ReleaseInput();") < 0 or settled.find("ReleaseInput();") > settled.find("BossRushUIKit.PlayCloseAndDestroy("):
        return fail("Complete() must give the input back in its finally block, before the fade")
    if not (0 < on_destroy.find("ReleaseInput();") < on_destroy.find("if (!finished && finishedCallback != null)")):
        return fail("OnDestroy must give the input back before the fallback callback")
    broken = extract_block(extract_block(rav, "public static void PlayRuntime("), "catch (Exception e)")
    i_done = broken.find("activeInstance.finished = true;")
    i_gone = broken.find("UnityEngine.Object.Destroy(activeInstance.gameObject);")
    i_paid = broken.find("onFinished(")
    if min(i_done, i_gone, i_paid) < 0 or not (i_done < i_gone < i_paid):
        return fail("a half-built overlay must be marked finished and destroyed before the fallback reward, or the safety timeout pays twice")
    cancel = extract_block(reveal, "private void OnCancelKey()")
    skipping = extract_block(cancel, "if (!revealStarted)")
    if "skipRequested = true;" not in skipping or "Complete()" in skipping:
        return fail("cancel key while rolling must only request skip-to-reveal")
    if "else if (revealElapsed >= RevealDismissDelaySeconds)" not in cancel or "Complete();" not in cancel.replace(skipping, ""):
        return fail("cancel key during the reveal must wait the dismiss delay, then collect via Complete()")

    # 5) 发到一半关面板：协程挂在面板上跟着断，面板停用时把「发送中」收掉
    sends = [p.as_posix() for p in sorted(Path("Integration/WishFountain").glob("*.cs"))
             for _ in range(clean_source(p.read_text(encoding="utf-8")).count("WishFountainService.SendWish("))]
    if sends != [UI.as_posix()] or not re.search(r"(?<![\w.])StartCoroutine\(WishFountainService\.SendWish\(", ui):
        return fail("the only send must run on the panel's own StartCoroutine; OnDisable below relies on it")
    disabled = extract_block(extract_block(ui_feel, "private void OnDisable()"), "if (Instance == this)")
    if "WishFountainService.IsSending = false;" not in disabled:
        return fail("OnDisable must clear IsSending: closing the panel mid-send kills the coroutine and the altar would never open again")

    print("WishRewardRevealGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
