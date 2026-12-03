"""静态布局回归：容器边界、阅读区避让、逻辑像素与重复乘色。

从生产源码读取几何参数；不声称模拟了 Unity/TMP 排版。字体、滚动与实际观感需实机。
反向检查仅在内存中恢复旧的错误参数，确保断言确实能抓住本轮修复。
"""
from pathlib import Path
import re


ROOT = Path(__file__).resolve().parent.parent
PATHS = [
    "Common/UI/BossRushUI.cs", "Common/UI/BossRushUIFoundation.cs", "ZombieMode/ZombieModeUIHelper.cs",
    "PetNest/PetNestUI.cs", "PetNest/PetNestUILayout.cs", "PetNest/PetNestUIMotion.cs", "PetNest/PetNestUIPartnerPage.cs",
    "Common/UI/BossRushInkSkin.cs",
    "ModeH/ModeHUI.cs", "ModeH/ModeHUIPages.cs",
    "Integration/UI/ImageViewerUI.cs", "Achievement/SteamAchievementPopup.cs",
    "Achievement/AchievementView.cs", "Integration/Codex/CodexView.cs",
    "Common/Effects/RingParticleEffect.cs", "ModeH/ModeHRecoveryPanel.cs",
    "Integration/Bonus/FrostMistEffect.cs", "Integration/Affinity/AffinityUIManager.cs",
    "Achievement/AchievementEntryUI.cs",
]
VECTOR = re.compile(r"new Vector2\(\s*(-?\d+(?:\.\d+)?)f?\s*,\s*(-?\d+(?:\.\d+)?)f?\s*\)")
COLOR = re.compile(
    r"Color (\w+) = new Color\("
    r"\s*(-?[\d.]+)f\s*,\s*(-?[\d.]+)f\s*,\s*(-?[\d.]+)f")
FILLED = re.compile(r"(\w+)\.type = Image\.Type\.Filled;")
TINT_CHANNEL = re.compile(r"colors\.\w+Color = new Color\(\s*([\d.]+)f")
LIGHT_THRESHOLD = re.compile(r"LightBackgroundLuminance = ([\d.]+)f")

# 会被当作按钮底色用的设计 token，全部要离亮底阈值足够远。
BUTTON_TOKENS = ("Accent", "AccentFill", "Success", "Warning", "Danger", "Surface", "SurfaceRaised",
                 "Disabled", "RarityLegendary")
# 阈值余量下限。低于这个值说明某个 token 已经挤到判定刀刃上，
# 下一次配色微调就会把标签静默从白翻黑。
TOKEN_MARGIN = 0.20


def vectors(text):
    return [tuple(map(float, m)) for m in VECTOR.findall(text)]


def to_linear(channel):
    """Unity Mathf.GammaToLinearSpace 的 sRGB 分段函数。"""
    if channel <= 0.04045:
        return channel / 12.92
    if channel < 1.0:
        return ((channel + 0.055) / 1.055) ** 2.4
    return channel ** 2.2


def relative_luminance(rgb):
    r, g, b = (to_linear(c) for c in rgb)
    return r * 0.2126 + g * 0.7152 + b * 0.0722


def filled_without_sprite(text):
    """Image.Type.Filled 且附近没给 sprite —— fillAmount 会被 Unity 完全忽略。"""
    missing = []
    for match in FILLED.finditer(text):
        name = match.group(1)
        window = text[max(0, match.start() - 800):match.start()]
        if name + ".sprite =" not in window:
            missing.append(name)
    return missing


def call(text, marker):
    start = text.index(marker)
    return text[start:text.index(";", start)]


def field_size(text, name):
    return vectors(call(text, name + " ="))[0]


def const(text, name):
    match = re.search(r"const float " + name + r" = (-?[\d.]+)f;", text)
    return float(match.group(1)) if match else None


def check(sources):
    errors = []

    def require(condition, message):
        if not condition:
            errors.append(message)

    pet = sources["PetNest/PetNestUI.cs"]
    panel = field_size(pet, "PanelSize")
    motion = sources["PetNest/PetNestUIMotion.cs"]
    layout = sources["PetNest/PetNestUILayout.cs"]
    partner = sources["PetNest/PetNestUIPartnerPage.cs"]
    # 2026-12-03 伙伴化改版：正文区与动作条由 LayoutBody 按下面五个常量排，面板四周留 20px
    body = dict((n, const(pet, n)) for n in
                ("BodyTop", "TotalBodyHeight", "BodyWidth", "ActionGap", "ActionAreaHeight", "ContentWidth"))
    require(all(v is not None for v in body.values()), "PetNest 正文区的几何常量必须声明为 const float")
    tab_rule = const(motion, "TabRuleY")
    if all(v is not None for v in body.values()) and tab_rule is not None:
        require(body["ActionGap"] >= 12, "PetNest 内容与动作条必须留出至少 12px 间隔")
        require(body["BodyTop"] + 16 <= tab_rule, "PetNest 正文顶到页签下面的分隔笔")
        require(body["TotalBodyHeight"] - body["BodyTop"] <= panel[1] / 2 - 20
                and body["BodyWidth"] / 2 <= panel[0] / 2 - 20, "PetNest 正文区超出面板安全边距")
        require("BodyTop - contentHeight - ActionGap - ActionAreaHeight * 0.5f" in pet
                and "TotalBodyHeight - (hasActions ? ActionAreaHeight + ActionGap : 0f)" in pet,
                "PetNest 动作条必须从正文高度里扣出来，不能叠在内容上")
    # 2026-11-25 水墨统一：标题是墨笔大字（BossRushInkSkin.CreateBrushTitle）。按它的固定版式复算：
    # 根节点 900 × 字号·2.4；英文小字中心在 -字号·0.98、框高 round(字号·0.36)·1.45+4。
    ink = sources["Common/UI/BossRushInkSkin.cs"]
    require("new Vector2(900f, fontSize * 2.4f)" in ink and "new Vector2(0f, -fontSize * 0.98f)" in ink
            and "Mathf.Round(fontSize * 0.36f) * 1.45f + 4f" in ink,
            "墨笔标题的版式变了：同步本守卫的标题几何复算")
    brush = re.search(r'CreateBrushTitle\(parent, "[^"]+", "[^"]+", ([\d.]+)f\);\s*'
                      r'title\.anchoredPosition = new Vector2\((-?[\d.]+)f, (-?[\d.]+)f\);', pet)
    tab_y = const(motion, "TabStripY")
    require(brush is not None and tab_y is not None, "PetNest 标题必须是显式定位的墨笔大字，页签行高度必须是 const")
    if brush is not None and tab_y is not None:
        font, title_x, title_y = (float(v) for v in brush.groups())
        require(abs(title_x) + 450 <= panel[0] / 2 - 24, "PetNest 标题越过面板左右边界")
        require(title_y + font * 1.2 <= panel[1] / 2, "PetNest 标题越过面板上边")
        subtitle_bottom = title_y - font * 0.98 - (round(font * 0.36) * 1.45 + 4) / 2
        require(subtitle_bottom >= tab_y + 22, "PetNest 标题的英文小字压到页签行")
    # 伙伴页三栏：头像盒子 / 立绘 / 属性卡，画在 PetNestUIPartnerPage.cs
    geo = dict((n, const(partner, n)) for n in
               ("PartnerCenterY", "BoxWidth", "StageLeft", "StageWidth", "SheetLeft", "SheetWidth", "CellSize", "CellStep"))
    require(all(v is not None for v in geo.values()), "PetNest 伙伴页三栏的几何常量必须声明为 const float")
    if all(v is not None for v in geo.values()) and all(v is not None for v in body.values()):
        size = field_size(partner, "PartnerSize")
        require(geo["StageLeft"] - geo["BoxWidth"] >= 12
                and geo["SheetLeft"] - geo["StageLeft"] - geo["StageWidth"] >= 12,
                "PetNest 伙伴页三栏之间必须留出至少 12px 间隔")
        require(geo["SheetLeft"] + geo["SheetWidth"] <= size[0] and size[0] <= body["BodyWidth"],
                "PetNest 伙伴页的属性卡超出正文区")
        require(geo["PartnerCenterY"] + size[1] / 2 <= body["BodyTop"]
                and size[1] / 2 - geo["PartnerCenterY"] <= panel[1] / 2 - 20, "PetNest 伙伴页超出正文区上下边")
        columns = re.search(r"const int BoxColumns = (\d+);", partner)
        require(columns is not None and geo["CellStep"] >= geo["CellSize"] + 8
                and int(columns.group(1)) * geo["CellStep"] - (geo["CellStep"] - geo["CellSize"]) <= geo["BoxWidth"],
                "PetNest 头像盒子的格子重叠或超出左栏")
    # 孵化 / 图鉴的网格：一排放得下；立绘下面三行字（顶 10、间 6、第三行在 +52 高 25）落在格子里
    grid = field_size(layout, "GridCellSize")
    spacing, portrait = const(layout, "GridSpacing"), const(layout, "GridPortraitSize")
    columns = re.search(r"const int GridColumns = (\d+);", layout)
    require(columns is not None and spacing is not None and portrait is not None, "PetNest 网格的几何常量必须声明为 const")
    if columns is not None and spacing is not None and portrait is not None and body["ContentWidth"] is not None:
        count = int(columns.group(1))
        require(count * grid[0] + (count - 1) * spacing <= body["ContentWidth"], "PetNest 网格一排放不下")
        require(10 + portrait + 6 + 52 + 25 + 8 <= grid[1], "PetNest 网格格子的第三行字越过格子底边")
    require("SetLayoutHeight(label.gameObject, BossRushUI.MeasureTextHeight(label, width" in pet,
            "PetNest 长正文必须扩展行高，不能缩小或截断")
    require("_tabs[page] = tab" in pet and "pair.Key == _page" in pet, "PetNest 必须显示当前页签")

    hud = sources["ModeH/ModeHUI.cs"]
    _, status_height = field_size(hud, "StatusSize")
    rows = re.findall(r'CreateHudLine\(status.transform, "\w+", (-?[\d.]+)f,', hud)
    require(len(rows) == 3, "Mode H 三条状态行必须完整")
    offsets = sorted(float(v) for v in rows)
    # 行框高读生产常量（2026-09-23 HUD 收小：18 号正文、34 高的行）：行框不出背景、相邻行框之间留 4
    line_height = re.search(r"HudLineHeight = ([\d.]+)f", hud)
    require(line_height is not None, "Mode H 状态行必须声明行框高 HudLineHeight")
    half_line = float(line_height.group(1)) / 2 if line_height else 22
    require(all(abs(y) + half_line <= status_height / 2 - 12 for y in offsets), "Mode H 状态行超出背景")
    require(all(b - a >= half_line * 2 + 4 for a, b in zip(offsets, offsets[1:])), "Mode H 状态行间距不足")
    require(re.search(r'"TimerText", -?[\d.]+f, TimerSize\.x - 32f', hud) is not None,
            "计时文字必须按计时背景宽度排版")
    require('size, BossRushUIColors.Accent, createBackdrop: false)' in hud,
            "Mode H 页面不能在既有 Backdrop 上再叠一层遮罩")

    pages = sources["ModeH/ModeHUIPages.cs"]
    sections = []
    # 有立绘（名人堂冠军，B-18）时三段整体下移 shift，基准位置写在 "- shift" 前面；
    # 正文高度是变量 bodyHeight：无立绘分支写死数值，有立绘分支按「让开卡底按钮」现算
    body_height = re.search(r"float bodyHeight = hasPortrait\s*\?\s*\(([\d.]+)f - shift\) \+ CardHeight \* 0\.5f"
                            r" - \(data\.OnClick != null \? ([\d.]+)f : ([\d.]+)f\)\s*:\s*([\d.]+)f;", pages)
    require(body_height is not None, "Mode H 卡片正文高度必须按有无立绘两支声明")
    for name in ("Title", "Subtitle", "Body"):
        text = call(pages, 'CreateCardText(card.transform, "' + name + '"')
        match = re.search(r"cardWidth, (-?[\d.]+)f(?: - shift)?, (?:([\d.]+)f|bodyHeight)\)", text)
        require(match is not None, "Mode H 卡片各文本区必须声明独立高度")
        if match:
            top = float(match.group(1))
            if match.group(2) is not None:
                height = float(match.group(2))
            else:
                height = float(body_height.group(4)) if body_height else 0.0
            sections.append((top - height, top))
    require(all(-84 <= bottom < top <= 134 for bottom, top in sections), "Mode H 卡片文字越过标题/动作边界")
    ordered = sorted(sections)
    require(all(b[0] - a[1] >= 4 for a, b in zip(ordered, ordered[1:])), "Mode H 卡片文本区重叠")
    # 有立绘分支：标题整体下移后要落在立绘下沿之下，正文下沿要让开卡底按钮（按钮顶 = 卡底 + 34 + 22）
    card_h = re.search(r"const float CardHeight = ([\d.]+)f;", pages)
    portrait = re.search(r"const float GridPortraitSize = ([\d.]+)f;", pages)
    shift_expr = re.search(r"float shift = hasPortrait \? GridPortraitSize \+ ([\d.]+)f : 0f;", pages)
    portrait_top = re.search(r"CreatePortrait\(card\.transform, data, new Vector2\(0f, (-?[\d.]+)f\), GridPortraitSize\)", pages)
    require(card_h and portrait and shift_expr and portrait_top and body_height and sections,
            "Mode H 卡片立绘分支的几何常量必须可读")
    if card_h and portrait and shift_expr and portrait_top and body_height and sections:
        half = float(card_h.group(1)) / 2
        size = float(portrait.group(1))
        shift = size + float(shift_expr.group(1))
        portrait_bottom = half + float(portrait_top.group(1)) - size
        title_top = max(top for _, top in sections) - shift
        require(title_top <= portrait_bottom - 4, "Mode H 卡片有立绘时标题压到立绘")
        body_top = float(body_height.group(1)) - shift
        with_button = body_top - (body_top + half - float(body_height.group(2)))
        button_top = -half + 34 + 22
        require(with_button >= button_top + 4, "Mode H 卡片有立绘时正文压到卡底按钮")
    require(pages.count("GetActionBandReserve(panelSize, content)") >= 3,
            "卡片、战报、配装列表都必须避让换行后的动作区")
    require("BossRushUI.MeasureTextHeight(text" in pages, "战报长行应换行增高并滚动")


    helper = sources["ZombieMode/ZombieModeUIHelper.cs"]
    foundation = sources["Common/UI/BossRushUIFoundation.cs"]
    lib = sources["Common/UI/BossRushUI.cs"]
    require("BossRushUIKit.ConfigureCanvasScaler(scaler);" in helper
            and "scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;" in foundation,
            "参考画布必须在两轴都容纳布局")
    require("graphic.color = Color.white;" in helper, "绝对按钮配色前必须清除 Graphic 重复乘色")
    require("label.rectTransform.anchorMax = Vector2.one;" in helper, "按钮文字必须随点击区拉伸")
    require("scroll.verticalScrollbar = scrollbar;" in lib and "hitArea.raycastTarget = true;" in lib,
            "滚动列表必须支持拖动滑块及空白处滚轮")
    for path in ("Achievement/AchievementView.cs", "Integration/Codex/CodexView.cs"):
        require("GetReferenceViewportSize()" in sources[path], path + " 不得按物理像素重复缩放")
    viewer = sources["Integration/UI/ImageViewerUI.cs"]
    require("Screen.width * IMAGE_MAX_SCALE" not in viewer and "Screen.height * IMAGE_MAX_SCALE" not in viewer,
            "图片查看器不得把物理像素直接写进缩放画布")
    require("imgRect.offsetMin = new Vector2(0f, 110f);" in viewer
            and "imgRect.offsetMax = new Vector2(0f, -110f);" in viewer,
            "图片必须避让标题和关闭提示，并在分辨率变化时保持锚定")
    require("Loading image..." not in viewer, "已失败的图片加载不得继续提示加载中")
    popup = sources["Achievement/SteamAchievementPopup.cs"]
    require("TextOverflowModes.Overflow" not in popup, "成就弹窗长名称/说明不得画到面板外")
    fx = sources["Common/Effects/RingParticleEffect.cs"]
    require("new GradientColorKey(tint" not in fx, "共享雾效生命周期颜色不得再次乘 tint")
    require("new GradientAlphaKey(0f, 0f)" in fx, "雾效应从透明进入，避免出生即亮斑")
    # alpha 只能施加一次：startColor 给强度，梯度只描述形状。两边都乘会得到 alpha²，
    # 常量含义失真，调参变成平方响应。
    require("new GradientAlphaKey(alpha" not in fx, "雾效 alpha 不得在梯度里再乘一次")
    require("main.startColor = new Color(tint.r, tint.g, tint.b, alpha);" in fx,
            "雾效强度必须由 startColor 一次性给足")

    # Image.Type.Filled 必须配 sprite，否则 Image 退回整块矩形、fillAmount 失效。
    for path, text in sources.items():
        for name in filled_without_sprite(text):
            errors.append(path + " 的 " + name + " 用了 Image.Type.Filled 却没赋 sprite，fillAmount 会失效")

    # 按钮三态不得依赖大于 1 的中性乘色：CanvasRenderer 的 tint 是 32 位色，>1 会被夹回白，
    # 悬停与常态完全一致。底色一律走 ColorBlock 绝对色。
    for value in TINT_CHANNEL.findall(helper):
        require(float(value) <= 1.0, "按钮 ColorBlock 不得使用大于 1 的乘色做悬停")
    require("ApplyButtonColors(button, backgroundColor," in helper,
            "CreateButton 必须与 ApplyButtonColors 走同一套绝对配色")
    require("Mathf.Max(0f, (size.x - textSize.x) * 0.5f)" in helper,
            "按钮内边距不得压到调用方给的 textSize 以下")
    require("internal static void SetButtonBaseColor(" in helper,
            "改按钮底色必须有共享入口，不能各自写 Image.color")
    require("scaler.matchWidthOrHeight" not in helper,
            "Expand 模式下 matchWidthOrHeight 是死参数，不要再赋值")
    require("SetButtonBaseColor(" in sources["ModeH/ModeHUI.cs"],
            "Mode H 拍铃改底色必须走 SetButtonBaseColor，直接写 Image.color 会和 ColorTint 相乘")
    # 遗种巢页签 2026-11-25 改成水墨一行字（常态透明、悬停淡金），三态色经共享 ColorBlock 入口 ApplyButtonColors。
    tab_style = motion[motion.find("private static void ApplyTabStyle("):]
    tab_style = tab_style[:tab_style.find("\n        }\n")]
    require("ApplyTabStyle(pair.Value, selected);" in pet
            and "ZombieModeUIHelper.ApplyButtonColors(tab," in tab_style
            and ".color =" not in tab_style.replace("label.color =", ""),
            "遗种巢页签改底色必须走共享 ColorBlock 入口，直接写 Image.color 会和 ColorTint 相乘")

    # 亮底阈值与设计 token 的余量：任一 token 贴到阈值上，配色微调就会静默翻转标签。
    threshold = LIGHT_THRESHOLD.search(lib)
    require(threshold is not None, "共享库必须显式声明亮底判定阈值")
    if threshold:
        limit = float(threshold.group(1))
        tokens = dict((m[0], relative_luminance([float(v) for v in m[1:]]))
                      for m in COLOR.findall(lib))
        for name in BUTTON_TOKENS:
            require(name in tokens, "缺少按钮底色 token " + name)
            if name not in tokens:
                continue
            margin = abs(tokens[name] - limit) / limit
            require(margin >= TOKEN_MARGIN,
                    "按钮底色 " + name + " 的相对亮度贴着亮底阈值（余量 "
                    + format(margin, ".1%") + "），标签会随配色微调静默翻转")

    recovery = sources["ModeH/ModeHRecoveryPanel.cs"]
    require("createBackdrop: false" in recovery,
            "Mode H 恢复壳的根上已有 Backdrop，不能再叠第二层")
    require(pages.count("ConfigureScrollRect") >= 1 and "ConfigureScrollRect(scrollRect)" in pages,
            "押品格滚动区必须接入共享滚轮/滑块设置")
    require("BossRushUIColors.BackdropStrong" in viewer,
            "全屏看图要用强遮罩 token，不能沿用面板级 0.62")
    return errors


def main():
    sources = {p: (ROOT / p).read_text(encoding="utf-8-sig") for p in PATHS}
    errors = check(sources)
    probes = [
        ("PetNest/PetNestUI.cs", "const float TotalBodyHeight = 632f;", "const float TotalBodyHeight = 660f;"),
        # 2026-11-25 墨笔标题：上移越过面板上边、页签行上移压到英文小字、页签底色绕开共享入口，都必须转红。
        ("PetNest/PetNestUI.cs", "title.anchoredPosition = new Vector2(0f, 364f);",
         "title.anchoredPosition = new Vector2(0f, 384f);"),
        ("PetNest/PetNestUIMotion.cs", "const float TabStripY = 292f;", "const float TabStripY = 312f;"),
        ("PetNest/PetNestUIMotion.cs", "ZombieModeUIHelper.ApplyButtonColors(tab, clear,",
         "tab.targetGraphic.color = clear; ZombieModeUIHelper.ApplyButtonColors(tab, clear,"),
        ("PetNest/PetNestUIPartnerPage.cs", "const float StageWidth = 480f;", "const float StageWidth = 520f;"),
        ("PetNest/PetNestUIPartnerPage.cs", "const float SheetWidth = 448f;", "const float SheetWidth = 470f;"),
        ("PetNest/PetNestUIPartnerPage.cs", "const float CellStep = 96f;", "const float CellStep = 104f;"),
        ("PetNest/PetNestUILayout.cs", "new Vector2(248f, 198f)", "new Vector2(248f, 180f)"),
        ("PetNest/PetNestUILayout.cs", "const float GridSpacing = 12f;", "const float GridSpacing = 20f;"),
        ("ModeH/ModeHUI.cs", '"Enemies", -38f', '"Enemies", -78f'),
        ("ModeH/ModeHUIPages.cs", "cardWidth, 134f - shift, 40f", "cardWidth, 122f - shift, 96f"),
        ("ModeH/ModeHUIPages.cs", "float shift = hasPortrait ? GridPortraitSize + 10f : 0f;",
         "float shift = hasPortrait ? GridPortraitSize - 30f : 0f;"),
        ("ZombieMode/ZombieModeUIHelper.cs", "if (graphic != null) graphic.color = Color.white;", ""),
        ("Common/Effects/RingParticleEffect.cs", "new GradientColorKey(Color.white, 0f)",
         "new GradientColorKey(tint, 0f)"),
        ("ModeH/ModeHRecoveryPanel.cs", "BossRushUIColors.Warning, createBackdrop: false)",
         "BossRushUIColors.Warning)"),
        # 好感度面板（原 Filled 进度条的锚点）是死代码，2026-09-24 删除（A-35）；锚点换到成就条目的累计进度条。
        ("Achievement/AchievementEntryUI.cs",
         "progressFill.sprite = BossRushUI.GetSolidSprite();", ""),
        ("ZombieMode/ZombieModeUIHelper.cs", "Mathf.Max(0f, (size.x - textSize.x) * 0.5f)",
         "Mathf.Max(8f, (size.x - textSize.x) * 0.5f)"),
        # 2026-11-25 水墨 token：石绿 / 赭石 / 朱砂的亮度都在 0.115 附近，阈值挪到 0.12 必须转红。
        ("Common/UI/BossRushUI.cs", "LightBackgroundLuminance = 0.30f",
         "LightBackgroundLuminance = 0.12f"),
        ("Common/Effects/RingParticleEffect.cs", "new GradientAlphaKey(1f, 0.18f)",
         "new GradientAlphaKey(alpha, 0.18f)"),
    ]
    for path, before, after in probes:
        if before not in sources[path]:
            errors.append("反向检查锚点失效：" + path)
            continue
        altered = dict(sources)
        altered[path] = altered[path].replace(before, after, 1)
        if not check(altered):
            errors.append("未拦截旧布局错误：" + path)
    if errors:
        print("UILayoutReadabilityGuard: FAIL\n  " + "\n  ".join(errors))
        return 1
    print("UILayoutReadabilityGuard: PASS（几何边界 + "
          + str(len(probes)) + " 个内存反向检查；非 Unity 实机）")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
