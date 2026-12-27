"""UiArtSceneReleaseGuard：官方切图开始时放下界面美术的借出记录，翻过的立绘和插画不占到进程结束。

背景（2026-12-24 内存审计）：按路径取图的缓存、图鉴立绘缓存只进不出，图鉴面板关闭后只是隐藏、卡片还压着立绘。
放手的时机钉在 SceneLoader.onStartedLoadingScene：它早于官方用 Single 模式载入幕布场景，
引擎在那一步顺带回收没人再引用的资源；挂在更晚的回调上要多等一次切图才回收。

不变式：
1. ProductionIconCache.ReleaseSprites 只清借出字典，不卸包、不销毁；只有 ModSprites 调它。
2. ModSprites.ReleaseBorrowed 留下自己解码的散图（带 DontSave，引擎不回收，丢了记录再取会多解一份），
   其余条目移出缓存，再调 ProductionIconCache.ReleaseSprites；不销毁任何对象、不整表清空。
3. CodexPortraitCache.ReleasePortraits 只清两张立绘字典：不卸包、不动官方图标表与 preset 表。
4. CodexView.ReleaseHiddenCards 面板开着就返回，关着才拆卡片；Open 仍然全量 RefreshAll（拆掉的卡片下次打开会重建）。
   RefreshAll 只有「界面没建好」和「当前是百兽志页」两处提前返回：加一条「数据没变就不刷」，切图后打开就是空网格。
5. IntegrationRuntimeModule 幂等订阅 SceneLoader.onStartedLoadingScene，OnAwake 订阅、OnDestroy 退订；
   回调逐项用 SafeRuntime.Run 隔离（官方直接 Invoke 这个事件，回调抛异常会打断整个切图流程）。
6. 这几个放手方法只在那一个回调里调，别处不得顺手清缓存。

文本守卫防不住「保留 token、杀掉执行路径」；ModSprites.ReleaseBorrowed 的行为由 AchievementIcons 执行回归覆盖。
引擎是否真的回收、回收后能否从包里重取，只有实机能证（L3）。
"""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))

from compile_list import parse_compile_sources  # noqa: E402
from cs_source_util import clean_source  # noqa: E402

SPRITES = "Integration/ModSprites.cs"
ICONS = "Integration/ProductionIconCache.cs"
PORTRAITS = "Integration/Codex/CodexPortraitCache.cs"
VIEW = "Integration/Codex/CodexView.cs"
MODULE = "Integration/BossRushIntegrationRuntimeModule.cs"
HOOK = "Integration/BossRushIntegrationRuntimeModule_SceneLifecycle.cs"

# 放手方法 -> 唯一允许调用它的文件
RELEASE_CALLERS = (
    (re.compile(r"\bProductionIconCache\s*\.\s*ReleaseSprites\b"), "ProductionIconCache.ReleaseSprites", SPRITES),
    (re.compile(r"\bModSprites\s*\.\s*ReleaseBorrowed\b"), "ModSprites.ReleaseBorrowed", HOOK),
    (re.compile(r"\bCodexPortraitCache\s*\.\s*ReleasePortraits\b"), "CodexPortraitCache.ReleasePortraits", HOOK),
    (re.compile(r"\bCodexView\s*\.\s*ReleaseHiddenCards\b"), "CodexView.ReleaseHiddenCards", HOOK),
)

HANDLER_BODY = (
    'SafeRuntime.Run("CodexView.ReleaseHiddenCards",CodexView.ReleaseHiddenCards);'
    'SafeRuntime.Run("CodexPortraitCache.ReleasePortraits",CodexPortraitCache.ReleasePortraits);'
    'SafeRuntime.Run("ModSprites.ReleaseBorrowed",ModSprites.ReleaseBorrowed);'
)


def compact(text):
    return re.sub(r"\s+", "", text)


def has_plain_call(packed, call, depth=0):
    """去空白的方法体里，call 单独成句、正好在第 depth 层花括号里，前面没挂条件（if / else / 循环）。"""
    at = packed.find(call)
    while at >= 0:
        level = packed.count("{", 0, at) - packed.count("}", 0, at)
        if level == depth and (at == 0 or packed[at - 1] in ";{}"):
            return True
        at = packed.find(call, at + 1)
    return False


def validate(root=ROOT):
    errors = []

    def code(path):
        return clean_source((root / path).read_text(encoding="utf-8-sig"))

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

    # ---------- 1：图标包只清借出字典 ----------
    icons = code(ICONS)
    if body(icons, "internal static void ReleaseSprites()", ICONS) != "sprites.Clear();":
        errors.append(ICONS + ": ReleaseSprites 只能清借出字典（sprites.Clear();），不卸包、不销毁")

    # ---------- 2：按路径取图只放下借来的 ----------
    sprites = code(SPRITES)
    release = body(sprites, "internal static void ReleaseBorrowed()", SPRITES)
    for token in ("if(pair.Value!=null&&ownedSprites.Contains(pair.Value))continue;",
                  "sprites.Remove(borrowed[i]);", "ProductionIconCache.ReleaseSprites();"):
        if token not in release:
            errors.append(SPRITES + ": ReleaseBorrowed 缺少 " + token)
    for token in ("Destroy(", "sprites.Clear()", "ownedSprites.Clear()", "ownedSprites.Remove(", "ownedTextures."):
        if token in release:
            errors.append(SPRITES + ": ReleaseBorrowed 只放引用，不得出现 " + token)

    # ---------- 3：立绘缓存只清两张立绘字典 ----------
    if body(code(PORTRAITS), "internal static void ReleasePortraits()", PORTRAITS) != "_portraits.Clear();_bestiaryPortraits.Clear();":
        errors.append(PORTRAITS + ": ReleasePortraits 只清 _portraits 与 _bestiaryPortraits，不卸包、不动官方图标表")

    # ---------- 4：图鉴面板关着才拆卡片，打开全量重建 ----------
    view = code(VIEW)
    if body(view, "internal static void ReleaseHiddenCards()", VIEW) != \
            "CodexViewview=_instance;if(view==null||view._isOpen)return;view.ClearCards();":
        errors.append(VIEW + ": ReleaseHiddenCards 必须是「没有实例或面板开着就返回，否则 ClearCards」")
    if "RefreshAll();" not in body(view, "public void Open()", VIEW):
        errors.append(VIEW + ": Open 必须全量 RefreshAll，切图时拆掉的卡片才会重建")
    refresh = body(view, "public void RefreshAll()", VIEW)
    if not refresh.startswith("if(!_uiBuilt)return;") or "if(RefreshBestiaryTab())return;" not in refresh \
            or refresh.count("return") != 2 or not has_plain_call(refresh, "PopulateGrid(data);", 1):
        errors.append(VIEW + ": RefreshAll 除了「界面没建好」「当前是百兽志页」不许提前返回，最后要 PopulateGrid(data)")

    # ---------- 5：订阅、退订与回调 ----------
    hook = code(HOOK)
    subscribe = body(hook, "private void SubscribeUiArtRelease()", HOOK)
    if subscribe != "if(_uiArtReleaseSubscribed)return;SceneLoader.onStartedLoadingScene+=OnSceneLoadingReleaseUiArt;_uiArtReleaseSubscribed=true;":
        errors.append(HOOK + ": SubscribeUiArtRelease 必须幂等订阅 SceneLoader.onStartedLoadingScene（早于官方 Single 载入幕布场景）")
    unsubscribe = body(hook, "private void UnsubscribeUiArtRelease()", HOOK)
    if unsubscribe != "if(!_uiArtReleaseSubscribed)return;SceneLoader.onStartedLoadingScene-=OnSceneLoadingReleaseUiArt;_uiArtReleaseSubscribed=false;":
        errors.append(HOOK + ": UnsubscribeUiArtRelease 必须成对退订并复位标志")
    if body(hook, "private void OnSceneLoadingReleaseUiArt(SceneLoadingContext context)", HOOK) != HANDLER_BODY:
        errors.append(HOOK + ": OnSceneLoadingReleaseUiArt 必须逐项 SafeRuntime.Run：先拆关着的图鉴卡片，再放立绘，再放按路径取的压缩图")
    module = code(MODULE)
    if not has_plain_call(body(module, "public override void OnAwake(ModBehaviour owner)", MODULE), "SubscribeUiArtRelease();"):
        errors.append(MODULE + ": OnAwake 必须调 SubscribeUiArtRelease()")
    if not has_plain_call(body(module, "public override void OnDestroy()", MODULE), "UnsubscribeUiArtRelease();"):
        errors.append(MODULE + ": OnDestroy 必须调 UnsubscribeUiArtRelease()")

    # ---------- 6：放手方法只有一个调用点 ----------
    bat = (root / "compile_official.bat").read_text(encoding="utf-8", errors="replace")
    for path in parse_compile_sources(bat):
        file = root / path
        if not file.exists():
            continue
        text = file.read_text(encoding="utf-8-sig", errors="replace")
        if "Release" not in text:
            continue
        cleaned = None
        for pattern, name, owner in RELEASE_CALLERS:
            if path == owner or not pattern.search(text):
                continue
            if cleaned is None:
                cleaned = clean_source(text)
            if pattern.search(cleaned):
                errors.append(path + ": " + name + " 只能由 " + owner + " 调，别处不得顺手清界面美术缓存")
    return errors


def main():
    errors = validate()
    if errors:
        print("UiArtSceneReleaseGuard: FAIL")
        for error in errors:
            print("  - " + error)
        return 1
    print("UiArtSceneReleaseGuard: PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
