"""重放天空岛剧情面板的布局算术，证明「文字画到面板外」在结构上不可能发生。

## 为什么要有这份

旧版面板把每个元素钉在写死的 anchoredPosition 上、字号写死、`overflowMode` 取 TMP 默认的
Overflow —— 超框既不裁剪也不省略，直接画到面板外。实测有两处真的超：

  · 标题框 750×55 / 字号 30，三条英文 `PointName` 要 810~975 px，折两行需 72 px；
  · 第 6 个选项会和固定在 y=-282 的「继续旅程」叠在一起（今天最多 5 个选项，撞不上，
    但那是数出来的巧合，不是结构保证）。

新版改成「先量后排、容不下按优先级挤」。这份测试把那套算术在 Python 里重放一遍，
对**真实文案**跑最坏情况，断言：面板不超屏、所有元素都在面板内、选项与页脚不重叠。

## 它证明什么、不证明什么

估宽模型保守：CJK/全角按 1.0em、其余按 0.5em，比 TMP 实际字形**偏宽**，
因此这里放得下、实机一定放得下。它证明的是**算术**，不证明 Unity 的实际排版、
字体度量与 ScrollRect 手感——那些只能实机看，见 docs/guides/sky-island/天空岛_待人工验证清单.md。

## 2026-09-15 第五轮（D3 / D5 / D8）

换正文（`SetBodyText`）按新正文走 `Show` 整页重建，不再塞进打开时按导语量好的视口；空正文收成 0 高、
连同它下面那道 Gap；「名称 + 计数」由 `MakeText` 统一包进 TMP 的 `<nobr>`，估高把包起来的一段当不可拆单元排。
三处各有绑定生产源码的判据与破坏探针（set_body_errors / body_collapse_errors / keep_counts_errors）。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

# 2026-09-23：SkyIslandHud / SkyIslandStoryPresentation 超 1200 行，按 AGENTS §4.15 原样拆出同一 partial 的新文件。
# 读主文件时把拆出去的那一半接在后面，断言照旧针对整个类。
SPLIT_PARTS = {
    "SkyIsland/SkyIslandHud.cs": "SkyIsland/SkyIslandHud_Layout.cs",
    "SkyIsland/SkyIslandStoryPresentation.cs": "SkyIsland/SkyIslandStoryPresentation_Parts.cs",
}


def read_with_parts(root, rel):
    text = (root / rel).read_text(encoding="utf-8-sig")
    part = SPLIT_PARTS.get(str(rel).replace("\\", "/"))
    if part and (root / part).is_file():
        text += "\n" + (root / part).read_text(encoding="utf-8-sig")
    return text

sys.path.insert(0, str(ROOT / 'tests'))
from cs_source_util import clean_source

PANEL = 'SkyIsland/SkyIslandStoryPresentation.cs'
STORY = 'SkyIsland/SkyIslandWorldStory.cs'
# 居民服务按钮与「航务委托」子页（2026-09-14 从主文件拆出的 partial）。
SERVICES = 'SkyIsland/SkyIslandWorldStoryServices.cs'
POINT_TEXT = 'SkyIsland/SkyIslandPointText.cs'
PAIR = r'L10n\.T\(\s*"((?:[^"\\]|\\.)*)"\s*,\s*"((?:[^"\\]|\\.)*)"\s*\)'


def read(rel):
    return clean_source(read_with_parts(ROOT, rel))


def const(src, name):
    """从生产源码读常量，**不在这里写第二份**：写死就会在生产改了之后继续用旧值算「安全」。"""
    m = re.search(r'\b' + name + r'\s*=\s*([0-9.]+)f', src)
    if not m:
        raise AssertionError('读不到面板常量 ' + name)
    return float(m.group(1))


PANEL_SRC = read(PANEL)
C = {n: const(PANEL_SRC, n) for n in (
    'PanelWidth', 'Pad', 'Gap', 'HeroMaxHeight', 'HeroMinHeight', 'HeroInset', 'PortraitSize',
    'TitleMinHeight', 'TitleFontMin', 'TitleFontMax', 'BodyMinHeight', 'BodyPreferredMax',
    'ChoiceMinHeight', 'ChoicePadY', 'ChoicePadX', 'ScrollbarGutter', 'KeyHintWidth',
    'DividerHeight', 'BodyFont', 'ChoiceFont', 'HeroFadeFraction', 'KeyCapSize', 'ChoiceIconSlot', 'BodyLineSpacing')}
CONTENT_W = C['PanelWidth'] - C['Pad'] * 2
# 2026-09-23 审美审查 UE-09：配方 / 点灯行在键帽右边多一格产物图标，那一行标签窄 ChoiceIconSlot。
# 哪一行有图标取决于运行时取不取得到官方图标，这里按「每一行都有图标」的最坏情况量高（只会更高、更保守）。
CHOICE_LABEL_W = CONTENT_W - C['ChoicePadX'] * 2 - C['KeyHintWidth'] - C['ChoiceIconSlot']

# D8（2026-09-15 第五轮）：面板把「名称 + 计数」包进 TMP 的 <nobr>（SkyIslandStoryPresentation.KeepCountsTogether，MakeText 统一过一遍）。
# 正则从生产源码逐字抽取、不在这里写第二份；.NET 与 Python 在这个子集（捕获组、字符类、\d、先行断言）上语义一致。
_COUNTED = re.search(r'CountedRun\s*=\s*new\s+[\w.]*Regex\(\s*@"((?:[^"]|"")*)"', PANEL_SRC)
if not _COUNTED:
    raise AssertionError('读不到面板的 CountedRun 正则（KeepCountsTogether）')
COUNTED_RUN = re.compile(_COUNTED.group(1).replace('""', '"'))
COUNTED_CAP = int(re.search(r'\{1,(\d+)\}', _COUNTED.group(1)).group(1))
NOBR = re.compile(r'<nobr>(.*?)</nobr>')


def keep_counts_together(s):
    """照生产 KeepCountsTogether：空串原样、已经带 <nobr> 的原样，其余把「名称 + 计数」包成不可拆的一段。"""
    if not s or '<nobr>' in s:
        return s or ''
    return COUNTED_RUN.sub(r'\1<nobr>\2</nobr>', s)


def cs_eval(expr, env, has_portrait):
    """把生产里的一条 C# 浮点表达式按 Python 求值。

    只认数字（带 f 后缀）、标识符、四则、`Mathf.Max` / `Mathf.Min` 与**顶层**的
    `portrait != null ? A : B`；认不出的写法直接抛异常——宁可红，也不许静默算成别的数。
    """
    e = re.sub(r'(\d+(?:\.\d+)?)f\b', r'\1', ' '.join(expr.split()))
    e = e.replace('Mathf.Max', 'max').replace('Mathf.Min', 'min')
    m = re.fullmatch(r'portrait != null \? (.+) : (.+)', e)
    if m:
        e = '(%s) if has_portrait else (%s)' % (m.group(1), m.group(2))
    if re.search(r'[^\w\s.+\-*/(),]', e):
        raise AssertionError('认不出的 C# 表达式：' + expr)
    scope = dict(env)
    scope['has_portrait'] = has_portrait
    return float(eval(e, {'__builtins__': {}, 'max': max, 'min': min}, scope))


def method_body(src, signature):
    """切出以 signature 开头的方法体（到配对的收尾大括号为止）。"""
    start = src.find(signature)
    if start < 0:
        raise AssertionError('找不到方法：' + signature)
    brace = src.index('{', start)
    depth = 0
    for i in range(brace, len(src)):
        if src[i] == '{':
            depth += 1
        elif src[i] == '}':
            depth -= 1
            if depth == 0:
                return src[brace + 1:i]
    raise AssertionError('方法体没有闭合：' + signature)


def show_assign(body, lhs):
    """Show 里 `<lhs> = …;` 的右边。找不到就抛：宁可红，也不许静默算成别的数。"""
    m = re.search(re.escape(lhs) + r'\s*=(?!=)\s*([^;]+);', body)
    if not m:
        raise AssertionError('Show 里找不到算式：' + lhs)
    return m.group(1)


def text_width(s, font):
    """一行文字的保守估宽：CJK/全角 1.0em、其余 0.5em（与 text_height 同一个模型）。"""
    w = 0.0
    for ch in s:
        o = ord(ch)
        wide = (0x2E80 <= o <= 0x9FFF) or (0xFF00 <= o <= 0xFFEF) or (0x3000 <= o <= 0x303F)
        w += (1.0 if wide else 0.5)
    return w * font


def fit_title_font(title, width):
    """照生产 FitTitleFont：TitleFontMax 一行放得下就用它；放不下按宽度等比缩，最小 TitleFontMin。

    2026-09-14 审核 F-12：旧版一律按 TitleFontMin 量标题，而生产按 TitleFontMax 量，长英文标题在 34pt 折成两行时
    实底带占主视觉 52–58%（F-11），这份测试却按 24pt 算出一行、全绿。
    """
    body = method_body(PANEL_SRC, 'private static float FitTitleFont(')
    for token in ('if (oneLine <= width) return TitleFontMax;',
                  'return Mathf.Max(TitleFontMin, Mathf.Floor(TitleFontMax * width / oneLine));'):
        if token not in body:
            raise AssertionError('FitTitleFont 的算式变了（缺 ' + token + '）：这份测试复算的字号对不上生产')
    show = method_body(PANEL_SRC, 'internal void Show(string title, string text, IList<Choice> choices,')
    if 'titleText.fontSize = FitTitleFont(titleText, title, titleWidth);' not in show:
        raise AssertionError('Show 不再按 FitTitleFont 定标题字号：这份测试复算的字号对不上生产')
    one_line = text_width(title, C['TitleFontMax'])
    if one_line <= width:
        return C['TitleFontMax']
    return max(C['TitleFontMin'], float(int(C['TitleFontMax'] * width / one_line)))


HERO_ASSIGN = re.compile(r'(?:\bfloat\s+)?\b(titleHeight|titleBlock|bandHeight)\s*=(?!=)\s*([^;]+);')


def show_title_block(src, title_h, has_portrait):
    """Show 里 `float titleBlock = …;` 按真实分支求值：它决定主视觉的地板，也是交给 BuildHero 的那一份。"""
    body = method_body(src, 'internal void Show(string title, string text, IList<Choice> choices,')
    m = re.search(r'\bfloat\s+titleBlock\s*=(?!=)\s*([^;]+);', body)
    if not m:
        raise AssertionError('Show 里找不到 titleBlock 的算式')
    env = dict(C)
    env['titleHeight'] = title_h
    return cs_eval(m.group(1), env, has_portrait)


def hero_geometry(src, title_block, hero_h, has_portrait):
    """按生产 BuildHero 的**真实分支**算它自己用的标题块与实底带高度，返回 (标题块, 实底带)。

    BuildHero 里按出现顺序的 `titleHeight` / `titleBlock` / `bandHeight` 赋值逐条求值，不在这里另写一份：
    2026-09-13 这份测试与离线预览都自己写了「标题块 = 标题本身」，而 BuildHero 里有立绘时另算的
    `max(PortraitSize, titleHeight)` 一直留着——居民面板的实底带被 208 的立绘顶到 169 高，
    盖掉 247 高插图的 68%，三处算术却全绿。
    """
    body = method_body(src, 'private static void BuildHero(')
    env = dict(C)
    env['titleBlock'] = title_block
    env['height'] = hero_h
    band = None
    for name, expr in HERO_ASSIGN.findall(body):
        env[name] = cs_eval(expr, env, has_portrait)
        if name == 'bandHeight':
            band = env[name]
            break
    if band is None:
        raise AssertionError('BuildHero 里找不到 bandHeight 的算式')
    return env['titleBlock'], band


# 一行标题的居民面板里，实底带最多占主视觉的一半（旧 bug 是 169 / 247 = 68%）。
BAND_MAX_SHARE = 0.5

# 带立绘的只有居民功能面板：今天最多 3 项（晴禾：交还记录 / 归航菜 / 灶台），预警跑到 5 项。
# 列表页（合成台、航务委托）不带立绘——立绘在主视觉里要占一截高度，还要给右上角 ESC 键帽让位（2026-09-14 审核 F-18），
# 6 条两行长选项加立绘会越过面板下内边距。「列表页不带立绘」由 main 里的结构断言钉住。
PORTRAIT_PAGE_MAX_CHOICES = 5

# 参考分辨率 1920×1080、Expand 缩放，逻辑视口高度至少 1080。
# 生产里是 Clamp(viewport.y - 140, 520, 980)，最坏情况取下界。
MAX_PANEL = min(980.0, 1080.0 - 140.0)


def text_height(s, width, font, spacing=0.0):
    """保守估高：按 1.0em/0.5em 估宽折行，行高 1.25em（正文再加 BodyLineSpacing/100 em 的行距），再加 MeasureTextHeight 的 +4。

    带 <nobr> 的行按「不可拆的一段整体换行」贪心排（D8）；不带的行照旧按总宽除行宽。
    """
    lines = 0
    for seg in s.replace('\\n', '\n').split('\n'):
        if '<nobr>' not in seg:
            w = text_width(seg, font)
            lines += max(1, int(w // width) + (1 if w % width else 0))
            continue
        atoms, pos = [], 0
        for m in NOBR.finditer(seg):
            atoms.extend(seg[pos:m.start()])
            atoms.append(m.group(1))
            pos = m.end()
        atoms.extend(seg[pos:])
        n, used = 1, 0.0
        for atom in atoms:
            w = text_width(atom, font)
            if used > 0 and used + w > width:
                n += 1
                used = 0.0
            used += w
            while used > width:   # 比整行还宽的一段：TMP 退回逐字断，这里按溢出多记行，偏保守
                n += 1
                used -= width
        lines += n
    return lines * font * (1.25 + spacing / 100.0) + 4.0


def layout(title, body, choices, has_portrait, has_banner, banner_aspect=1024.0 / 288.0, src=None):
    """逐字重放 SkyIslandStoryPresentation.Show 的算术。返回各块的高度与面板高。

    2026-09-13 版式：标题（与立绘）压在**全出血**的主视觉上，插图不再单占一块。
    从上往下是 hero（无上 Pad）→ Gap → 分隔线 → Gap → 正文 → Gap → 选项 → Gap → 页脚 → 下 Pad。
    `src` 缺省为生产源码；破坏探针传入改过的源码，按同一套求值走一遍。
    """
    src = PANEL_SRC if src is None else src
    # 照生产 MakeText：正文与选项文字先过 KeepCountsTogether（D8），估高按「不可拆的一段」排。
    body = keep_counts_together(body)
    choices = [keep_counts_together(label) for label in choices]
    show = method_body(src, 'internal void Show(string title, string text, IList<Choice> choices,')
    env = dict(C)
    # 标题可用宽度、字号与主视觉地板都按生产 Show 的算式求值，不在这里写第二份
    # （2026-09-14 审核 F-12：旧版只读两个赋值式，其余是复写——立绘时的地板少算了 ESC 键帽那一截）。
    env['heroContentWidth'] = cs_eval(show_assign(show, 'float heroContentWidth'), env, has_portrait)
    title_w = cs_eval(show_assign(show, 'float titleWidth'), env, has_portrait)
    title_h = max(C['TitleMinHeight'], text_height(title, title_w, fit_title_font(title, title_w)))
    # 标题块按生产 Show 的算式求值；BuildHero 自己用的那一份在收缩之后按真实分支再算。
    title_block = show_title_block(src, title_h, has_portrait)

    # hero 不会被整条撤掉（标题在它上面），只能压到这个地板；带立绘时还要装得下立绘与它头顶的 ESC 键帽。
    env['titleBlock'] = title_block
    hero_floor = cs_eval(show_assign(show, 'float heroFloor'), env, has_portrait)
    if has_portrait:
        env['heroFloor'] = hero_floor
        hero_floor = cs_eval(show_assign(show, 'if (portrait != null) heroFloor'), env, has_portrait)
    hero_art = 0.0
    if has_banner:
        # 全出血：按 PanelWidth 算，不是 CONTENT_W。
        hero_art = min(C['PanelWidth'] / banner_aspect, C['HeroMaxHeight'])
    hero_h = max(hero_floor, hero_art)

    choice_hs = []
    choices_h = 0.0
    for i, label in enumerate(choices):
        # 选项左侧有数字键帽（与产物图标），文字可用宽度要再扣掉（与生产 ChoiceLabelWidthFor 同一个算式，按有图标算）。
        h = max(C['ChoiceMinHeight'],
                text_height(label, CHOICE_LABEL_W, C['ChoiceFont'])
                + C['ChoicePadY'] * 2)
        choice_hs.append(h)
        choices_h += h + (C['Gap'] * 0.5 if i > 0 else 0.0)

    # 空正文收成 0 高、连同它下面那道 Gap（2026-09-15 第五轮 D5）；有正文按自然高度量，不再垫到 BodyMinHeight。
    has_body = bool(body)
    body_natural = text_height(body, CONTENT_W - C['ScrollbarGutter'], C['BodyFont'], C['BodyLineSpacing']) if has_body else 0.0
    body_gap = C['Gap'] if has_body else 0.0

    # 分隔线不再是 1px 裸 quad：它现在铺图集的 divider（8×8 / border 2），亮带在可拉伸中心区，
    # rect 高 1 时中心区归零、整条线画不出来。高度读生产常量，这里不写第二份。
    divider_block = C['DividerHeight'] + C['Gap']
    # 页脚「继续旅程」已删（2026-09-13）：它与 ESC 完全等价，纯冗余。
    # 现在是 hero → Gap → 分隔线 → Gap → 正文 → Gap → 选项 → 下 Pad，三个 Gap 里一个在 dividerBlock；空正文时正文下那道 Gap 是 0。
    chrome = C['Pad'] + hero_h + divider_block + choices_h + C['Gap'] + body_gap
    body_h = min(C['BodyPreferredMax'], body_natural)
    # 阅读页（2026-09-23 审美审查 UE-07）：正文比 BodyPreferredMax 长时先吃掉面板余量，再让主视觉退到地板，都用完才滚动。
    if body_natural > C['BodyPreferredMax']:
        hero_give = min(max(0.0, body_natural - (MAX_PANEL - chrome)), max(0.0, hero_h - hero_floor))
        hero_h -= hero_give
        chrome -= hero_give
        body_h = max(C['BodyPreferredMax'], min(body_natural, MAX_PANEL - chrome))
    panel_h = chrome + body_h
    if panel_h > MAX_PANEL:
        excess = panel_h - MAX_PANEL
        give = min(excess, max(0.0, body_h - C['BodyMinHeight']))
        body_h -= give
        excess -= give
        if excess > 0:
            give = min(excess, max(0.0, hero_h - hero_floor))
            hero_h -= give
            chrome -= give
        panel_h = min(MAX_PANEL, chrome + body_h)
    # 实底带与 BuildHero 自己用的标题块：按生产 BuildHero 的真实分支求值（有立绘 / 无立绘各走各的）。
    hero_block, band = hero_geometry(src, title_block, hero_h, has_portrait)
    # 标题在 BuildHero 的标题块里垂直居中，上沿在 inset + block/2 + title_h/2，再加一个 inset 就是渐隐至少要有的高度。
    title_top = C['HeroInset'] * 2 + hero_block * 0.5 + title_h * 0.5
    return dict(panel=panel_h, hero=hero_h, hero_floor=hero_floor, title=title_block,
                hero_title=hero_block, band=band, art=hero_art, has_portrait=has_portrait,
                title_top=title_top, body=body_h, body_natural=body_natural, body_gap=body_gap,
                choices=choice_hs, choices_total=choices_h, divider=divider_block)


def resident_band_errors(name, lay):
    """一行标题 + 立绘 + 区域插图的居民面板：实底带不许盖掉大半张插图。"""
    if lay['art'] <= 0 or lay['hero'] <= 0:
        return ['%s: 没有插图，判据不适用' % name]
    share = lay['band'] / lay['hero']
    if share > BAND_MAX_SHARE:
        return ['%s: 实底带 %.0f 盖掉主视觉 %.0f 的 %.0f%%（上限 %.0f%%）'
                % (name, lay['band'], lay['hero'], share * 100, BAND_MAX_SHARE * 100)]
    return []


def check(name, lay):
    """断言：面板不超屏；最后一个选项底边高于页脚顶边；所有块都在面板内。"""
    errors = []
    panel = lay['panel']
    if panel > MAX_PANEL + 0.5:
        errors.append('%s: 面板 %.0f 超出可用高度 %.0f' % (name, panel, MAX_PANEL))

    # hero 全出血：顶上没有 Pad。
    top = panel * 0.5
    # 标题块必须整个落在 hero 里（它压在 hero 的渐隐上，掉出去就骑到亮插图上了）。
    if lay['title'] + C['HeroInset'] * 2 > lay['hero'] + 0.5:
        errors.append('%s: 标题块 %.1f + 上下 inset 装不进主视觉 %.1f'
                      % (name, lay['title'], lay['hero']))
    # 而且标题的**上沿**必须落在渐隐里，否则最上面那行会骑到亮插图上。
    fade = min(lay['hero'], max(lay['hero'] * C['HeroFadeFraction'], lay['title_top']))
    if lay['title_top'] > fade + 0.5:
        errors.append('%s: 标题上沿 %.1f 高过渐隐 %.1f，会骑到亮插图上'
                      % (name, lay['title_top'], fade))
    # Show 与 BuildHero 必须是同一份标题块（2026-09-14）：BuildHero 另算一份的话，
    # 居民面板的实底带会被立绘顶高、盖掉大半张插图，而上面的版式算术照样全绿。
    if abs(lay['hero_title'] - lay['title']) > 0.01:
        errors.append('%s: BuildHero 的标题块 %.1f 与 Show 的 %.1f 不是同一个口径（%s）'
                      % (name, lay['hero_title'], lay['title'], '有立绘' if lay['has_portrait'] else '无立绘'))
    top -= lay['hero'] + C['Gap']
    top -= lay['divider']
    top -= lay['body'] + lay['body_gap']
    for i, h in enumerate(lay['choices']):
        bottom = top - h
        top = bottom - C['Gap'] * 0.5
        if i == len(lay['choices']) - 1:
            # 页脚删掉之后，最后一项的下界判据变成面板自己的下 Pad。
            floor = -panel * 0.5 + C['Pad']
            if bottom < floor - 0.5:
                errors.append('%s: 第 %d 个选项底边 %.1f 越过面板下内边距 %.1f'
                              % (name, i + 1, bottom, floor))
        if bottom < -panel * 0.5:
            errors.append('%s: 第 %d 个选项掉出面板底边' % (name, i + 1))
    return errors


def worst_strings():
    src = read(STORY) + read(SERVICES)
    point_src = read(POINT_TEXT)
    point = point_src.split('internal static string Name(', 1)[1].split('internal static string Brief(', 1)[0]
    titles = [s for pair in re.findall(PAIR, point) for s in pair]
    lore = point_src.split('internal static string Lore(', 1)[1]
    bodies = [s for pair in re.findall(PAIR, lore) for s in pair]
    labels = [s for pair in re.findall(
        r'(?:choices\.Add\(new SkyIslandStoryPresentation\.Choice\(|Add\(choices,\s*|Challenge\(|'
        r'ServiceChoice\(choices,\s*|string label = )\s*' + PAIR, src) for s in pair]
    # 服务选项的中英标签要覆盖每种状态。报价用五位数，苔药剩余秒数用三位数。
    service_tag = method_body(src, 'private static string ServiceTag(')
    tags = dict(re.findall(r'case SkyIslandServiceReadiness\.(\w+):\s*return ([^;]+);', service_tag))
    tag_samples = {'Ready': '99999', 'ShortOfMoney': '99999', 'CoolingDown': '999', 'BloodDebt': ''}
    service_labels = re.findall(r'string label = ' + PAIR, src)
    assert titles and bodies and labels and service_labels, '文案没解析到，正则与源码失步了'
    assert tags.keys() == tag_samples.keys(), '付费服务状态文案与布局样本不一致'
    for state, sample in tag_samples.items():
        fragments = re.findall(PAIR, tags[state])
        assert len(fragments) == (2 if sample else 1), '付费服务状态文案结构不符：' + state
        labels.extend(label[lang] + sample.join(fragment[lang] for fragment in fragments)
                      for label in service_labels for lang in (0, 1))
    longest = lambda xs: max(xs, key=len)
    return longest(titles), longest(bodies), labels, len(labels), titles


def batch_two_strings():
    """内容批次二的面板文案：信的题目与正文、谜题页（见闻 + 场景 + 提问）与三个选项、名册的名字与整页、手记章节名。

    谜题页正文按「最长见闻 + 最长场景 + 最长提问」拼（中英混拼只会更长，偏保守）；名册一页按该页全部句子拼。
    """
    arg = r'"((?:[^"\\]|\\.)*)"\s*,\s*"((?:[^"\\]|\\.)*)"'
    puzzles = read('SkyIsland/SkyIslandPuzzles.cs')
    letters = read('SkyIsland/SkyIslandLetters.cs')
    crew = read('SkyIsland/SkyIslandCrew.cs')
    journal = read('SkyIsland/SkyIslandJournal.cs')
    story = read(STORY)
    options = [s for pair in re.findall(r'Option\(\s*' + arg, puzzles) for s in pair]
    prompts = [s for pair in re.findall(r'Step\(\s*' + arg, puzzles) for s in pair]
    intros = [s for m in re.findall(r'Puzzle\("Search_S\d",\s*SkyIslandStoryFlag\.\w+,\s*' + arg + r',\s*' + arg, puzzles)
              for s in m[2:4]]
    letter_rows = re.findall(r'Letter\("Letter_\d+",\s*"\w+",\s*"\w+",\s*[^,]+,\s*' + arg + r',\s*' + arg, letters)
    letter_titles = [s for m in letter_rows for s in m[0:2]]
    letter_bodies = [s for m in letter_rows for s in m[2:4]]
    names_block = crew.split('internal static string Name(int index)', 1)[1].split('internal static string Intro', 1)[0]
    crew_names = [s for pair in re.findall(r'case \d: return L10n\.T\(\s*' + arg, names_block) for s in pair]
    pages = crew.split('internal static string Page(int index', 1)[1].split('case ')[1:]
    crew_pages = [''.join(pair[0] for pair in re.findall(PAIR, page)) for page in pages] + \
                 [''.join(pair[1] for pair in re.findall(PAIR, page)) for page in pages]
    chapters_block = journal.split('internal static string ChapterName', 1)[1].split('internal static bool Recorded', 1)[0]
    chapter_names = [s for pair in re.findall(r'case \d: return L10n\.T\(\s*' + arg, chapters_block) for s in pair]
    lore = [s for pair in re.findall(PAIR, read(POINT_TEXT).split('internal static string Lore(', 1)[1])
            for s in pair]
    assert options and prompts and intros and letter_titles and crew_names and chapter_names and crew_pages and lore, \
        '批次二文案没解析到，正则与源码失步了'
    longest = lambda xs: max(xs, key=len)
    # 2026-09-14 审核 F-24 ②：谜题页不再带见闻全文，只有场景（第一步才给）+ 当前这一步的提问。
    puzzle_page = longest(intros) + '\n\n' + '第 1/3 步 · ' + longest(prompts)
    kept_letter = longest(letter_bodies) + '\n\n' + longest(
        [s for pair in re.findall(PAIR, story.split('private void ReadLetter(', 1)[1].split('private void ReleasePigeon', 1)[0])
         for s in pair])
    titles = letter_titles
    bodies = [puzzle_page, kept_letter, longest(crew_pages)]
    labels = options + crew_names + chapter_names
    return titles, bodies, labels


def set_body_errors(src):
    """D3：换正文按新正文整页重建（与首次打开同一份量高与挤压算术），不是塞进打开时按导语量好的视口。"""
    body = ' '.join(method_body(src, 'private void SetBodyText(string value)').split())
    errors = []
    if 'if (!Visible) return;' not in body:
        errors.append('SetBodyText 不再先判面板是否还开着：挑战开始 / 引风收起面板之后回执会把面板重新打开')
    if 'Show(shownTitle, value, shownChoices, shownPortrait, shownBanner);' not in body:
        errors.append('SetBodyText 不再走 Show 整页重建：手记子页、名册翻页、谜题与合成回执又会被塞进打开时量好的视口（D3/D5）')
    if 'bodyViewport' in body or 'viewportHeight' in body:
        errors.append('SetBodyText 又在既有视口里换字（旧写法）')
    return errors


def body_collapse_errors(src):
    """D5：空正文收成 0 高、连同下面那道 Gap；有正文按自然高度量（不再垫到 BodyMinHeight）。"""
    show = ' '.join(method_body(src, 'internal void Show(string title, string text, IList<Choice> choices,').split())
    errors = []
    for token in ('bool hasBody = !string.IsNullOrEmpty(text);',
                  'float bodyNatural = hasBody ? BossRushUI.MeasureTextHeight(bodyText, ContentWidth - ScrollbarGutter, 0f) : 0f;',
                  'float bodyGap = hasBody ? Gap : 0f;',
                  'float chrome = Pad + heroHeight + dividerBlock + choicesHeight + Gap + bodyGap;',
                  'cursor -= bodyHeight + bodyGap;'):
        if token not in show:
            errors.append('Show 的空正文收拢口径变了（缺 ' + token + '）：这份测试复算的正文区与生产对不上')
    return errors


def reading_page_errors(src):
    """UE-07：阅读页的正文视口不再封在 BodyPreferredMax——先吃面板余量、再让主视觉退到地板，都用完才滚动。
    这份测试的 layout() 逐行镜像了这段挤压算术，生产改了而这里没跟上，算出来的「放得下」就是假的。"""
    show = ' '.join(method_body(src, 'internal void Show(string title, string text, IList<Choice> choices,').split())
    errors = []
    for token in ('if (bodyNatural > BodyPreferredMax)',
                  'float heroGive = Mathf.Clamp(bodyNatural - (maxPanelHeight - chrome), 0f, Mathf.Max(0f, heroHeight - heroFloor));',
                  'heroHeight -= heroGive; chrome -= heroGive;',
                  'bodyHeight = Mathf.Max(BodyPreferredMax, Mathf.Min(bodyNatural, maxPanelHeight - chrome));'):
        if token not in show:
            errors.append('Show 的阅读页挤压口径变了（缺 ' + token + '）：这份测试复算的正文区与主视觉对不上生产')
    return errors


def keep_counts_errors(src):
    """D8：第五轮截图里被拆开的五处都包成一段；叙事句不包；包起来的一段最长也放得进选项一行。"""
    errors = []
    make_text = ' '.join(method_body(src, 'private static TextMeshProUGUI MakeText(').split())
    if 'text.text = KeepCountsTogether(value);' not in make_text:
        errors.append('MakeText 不再给面板文字过 KeepCountsTogether（D8）')
    if 'CountedRun.Replace(value, "$1<nobr>$2</nobr>")' not in src:
        errors.append('KeepCountsTogether 不再包 <nobr>（D8）')
    must = [('归航船系在码头，船头挂着一本名册。四位归来的船员各写了一页。（已读 0/4）', '已读 0/4'),
            ('The homecoming boat is tied at the dock. (Read 1/4)', 'Read 1/4'),
            ('群岛手记 · 见闻 3/20 · 信鸽来信 0/12 · 到访区域 5/12 · 岛上的灯 3/10', '到访区域 5/12'),
            ('Archipelago journal · notes 3/20 · crew roster 1/4 · keepsakes 0/3', 'crew roster 1/4'),
            ('Archipelago journal · lights on the isles 3/10 · island lords and chiefs 0/2', 'island lords and chiefs 0/2'),
            ('Make Windcrystal Gnat Zapper (Brass Scrap 0/3 · Qinglan Windcrystal 1/1)', 'Brass Scrap 0/3'),
            ('Island materials in your pack (pack only, not base storage): Greenear Sheaf 2 · Driftwood 3', 'Greenear Sheaf 2'),
            ('背包里的群岛材料（只算背包，不算基地仓库）：青穗草 2 · 浮木 3\n还不会做 晴岚风晶（星灯修好之后）', '浮木 3')]
    for text, run in must:
        got = keep_counts_together(text)
        if '<nobr>' + run + '</nobr>' not in got:
            errors.append('D8：' + run + ' 没有包成不可拆的一段：' + got)
    for text in ('手记记了 5 页，还空着 15 页。', '第 1/3 步 · 哪一边的风先到？', '还有 3 封信在路上。',
                 'set down for about 5 minutes: draws nearby cloud gnats in', '渡口整备 · 修补随身装备（120）',
                 '还不会做 晴岚风晶（星灯修好之后）', '接委托 · 清理航路威胁 ×3'):
        if '<nobr>' in keep_counts_together(text):
            errors.append('D8：叙事句被误包：' + keep_counts_together(text))
    worst_run = COUNTED_CAP * 1.0 * C['ChoiceFont'] + len(' 99/99') * 0.5 * C['ChoiceFont']
    label_w = CHOICE_LABEL_W
    if worst_run > label_w:
        errors.append('D8：包起来的一段最长 %.0f px，超过选项一行 %.0f px（TMP 会被迫逐字断）' % (worst_run, label_w))
    return errors


def main():
    title, body, labels, label_count, point_titles = worst_strings()
    extra_titles, extra_bodies, extra_labels = batch_two_strings()
    three_titles, three_bodies, three_labels = batch_three_strings()
    weave_bodies, weave_labels, locked_blocks = weave_strings()
    gnat_labels = gnat_strings()
    echo_bodies, echo_labels = echo_strings()
    title = max([title] + extra_titles + three_titles, key=len)
    # 合成面板正文 = 开场白 + 背包摘要 + 还不会做的配方各一行。
    craft_bodies = [b + '\n' + max(locked_blocks, key=len) for b in three_bodies]
    body = max([body] + extra_bodies + craft_bodies + weave_bodies + echo_bodies, key=len)
    labels = labels + extra_labels + three_labels + weave_labels + gnat_labels + echo_labels
    label_count = len(labels)
    longest_label = max(labels, key=len)
    errors = []

    # 最坏情况组合：最长标题 + 最长正文 + N 条最长选项，横幅 / 立绘 / 立绘加横幅 / 无插图四种形态各跑一遍。
    # 6 条：列表页（渡口工台合成、航务委托页）今天最多 5 条，多跑一条是给内容扩张留的预警。
    # 立绘加横幅是居民功能面板的真实形态（2026-09-14 审核 F-12：旧版最坏组合里没有它）。
    for count in (0, 1, 3, 5, 6):
        for has_portrait, has_banner, shape in ((False, True, '装置面板/横幅'),
                                                (True, False, '居民面板/立绘'),
                                                (True, True, '居民面板/立绘+横幅'),
                                                (False, False, '无插图')):
            if has_portrait and count > PORTRAIT_PAGE_MAX_CHOICES:
                continue
            lay = layout(title, body, [longest_label] * count, has_portrait, has_banner)
            errors += check('%s %d 选项' % (shape, count), lay)

    # 列表页不带立绘（PORTRAIT_PAGE_MAX_CHOICES 的前提）：合成台与航务委托页的 Show 第四个参数必须是 null。
    story_src = read(STORY) + read(SERVICES)
    for signature in ('private void OpenCrafting(', 'private void OpenContracts('):
        page = ' '.join(method_body(story_src, signature).split())
        if 'presentation.Show(' not in page or 'choices, null,' not in page:
            errors.append(signature + ' 给列表页传了立绘：6 条长选项加立绘会越过面板下内边距')
    probe_page = ' '.join(method_body(story_src.replace('choices, null,', 'choices, portrait,'),
                                      'private void OpenContracts(').split())
    if 'choices, null,' in probe_page:
        errors.append('破坏探针失效：列表页传立绘时「列表页不带立绘」判据没有红')

    # 首次打开长正文时，滚动内容必须保留全部自然高度，而非 300px 的视口上限。
    long_body = body * 12
    scroll = layout(title, long_body, [], False, False)
    expected = text_height(long_body, CONTENT_W - C['ScrollbarGutter'], C['BodyFont'], C['BodyLineSpacing'])
    assert scroll['body_natural'] >= expected > scroll['body']
    # UE-07：长正文的阅读页把面板余量与主视觉让出的那一截给正文，视口高过旧的 300 上限；主视觉只退到地板，不整条撤掉。
    reading = layout(title, long_body, ['返回手记'], False, True)
    if not reading['body'] > C['BodyPreferredMax'] + 1.0:
        errors.append('阅读页长正文的视口仍被封在 %.0f px（UE-07），实际 %.0f px' % (C['BodyPreferredMax'], reading['body']))
    if reading['hero'] + 0.5 < reading['hero_floor']:
        errors.append('阅读页的主视觉被压到地板 %.0f 以下（%.0f）' % (reading['hero_floor'], reading['hero']))
    errors += check('阅读页/长正文', reading)
    presentation = read(PANEL)
    natural = presentation.split('float bodyNatural =', 1)[1].split(';', 1)[0]
    assert 'BodyPreferredMax' not in natural, '自然高度不能截为视口上限，否则末段不可滚动到达'
    assert 'BuildBody(panel, bodyText, bodyHeight, bodyNatural, cursor)' in presentation

    # 破坏探针：判据本身必须会红，否则上面的全绿只是恒真。
    huge = layout(title, body, [longest_label] * 40, False, True)
    if not check('探针40选项', huge):
        errors.append('探针失效：40 个选项都不报错，说明判据恒真')

    # 居民面板（一行标题 + 立绘 + 区域插图）：实底带按生产 BuildHero 的真实分支算。
    resident = layout('晴禾的菜畦', '一句导语。', ['接一单委托'] * 3, True, True)
    errors += check('居民面板/一行标题', resident)
    errors += resident_band_errors('居民面板/一行标题', resident)

    # 每一个见闻点名（中英）压在装置面板主视觉上：实底带同样不许盖掉大半张插图（2026-09-14 审核 F-11，
    # 旧版按 34pt 量长英文标题会折两行、实底带占到 52–58%；标题现在先缩字号保一行）。
    for point_title in point_titles:
        lay = layout(point_title, '一句导语。', ['收录见闻 / 物证'], False, True)
        errors += check('装置面板/' + point_title[:16], lay)
        errors += resident_band_errors('装置面板/' + point_title[:16], lay)

    # 破坏探针二：BuildHero 退回 2026-09-13 的写法（有立绘时另算 max(PortraitSize, titleHeight)）。
    # 「同一口径」与「实底带不许盖掉大半张插图」两条都必须红，否则这份测试又一次看不出这个缺陷。
    anchor = 'float titleHeight = titleBlock;'
    if anchor not in PANEL_SRC:
        errors.append('破坏探针二的锚点失效：BuildHero 里找不到 ' + anchor)
    else:
        legacy = PANEL_SRC.replace(anchor, anchor + '\n            titleBlock = portrait != null ? '
                                   'Mathf.Max(PortraitSize, titleHeight) : titleHeight;', 1)
        legacy_lay = layout('晴禾的菜畦', '一句导语。', ['接一单委托'] * 3, True, True, src=legacy)
        if not check('探针旧分支', legacy_lay):
            errors.append('破坏探针二失效：BuildHero 另算标题块时「同一口径」判据没有红')
        if not resident_band_errors('探针旧分支', legacy_lay):
            errors.append('破坏探针二失效：实底带盖掉 %.0f%% 插图时判据没有红'
                          % (legacy_lay['band'] / legacy_lay['hero'] * 100))

    # ---- D3 / D5 / D8（2026-09-15 第五轮）----
    errors += set_body_errors(PANEL_SRC) + body_collapse_errors(PANEL_SRC) + keep_counts_errors(PANEL_SRC)
    errors += reading_page_errors(PANEL_SRC)
    empty = layout('晴禾的菜畦', '', ['接一单委托'] * 3, True, True)
    if empty['body'] != 0 or empty['body_gap'] != 0:
        errors.append('空正文仍占 %.0f + %.0f px（D5）' % (empty['body'], empty['body_gap']))
    errors += check('居民面板/空正文', empty)
    for anchor, broken, fn, name in (
            ('Show(shownTitle, value, shownChoices, shownPortrait, shownBanner);', 'body.text = value;', set_body_errors, '三'),
            ('Gap + bodyGap;', 'Gap * 2f;', body_collapse_errors, '四'),
            ('text.text = KeepCountsTogether(value);', 'text.text = value ?? string.Empty;', keep_counts_errors, '五'),
            ('bodyHeight = Mathf.Max(BodyPreferredMax, Mathf.Min(bodyNatural, maxPanelHeight - chrome));',
             'bodyHeight = Mathf.Min(BodyPreferredMax, bodyNatural);', reading_page_errors, '六')):
        if anchor not in PANEL_SRC:
            errors.append('破坏探针' + name + '的锚点失效：' + anchor)
        elif not fn(PANEL_SRC.replace(anchor, broken, 1)):
            errors.append('破坏探针' + name + '失效：生产退回旧写法时判据没有红')

    if errors:
        for e in errors:
            print('  - ' + e)
        print('SkyIslandStoryPanelLayoutPropertyTest: FAIL')
        raise SystemExit(1)

    sample = layout(title, body, [longest_label] * 5, False, True)
    print('PASS SkyIslandStoryPanelLayoutPropertyTest '
          '(最长标题 %d 字 / 最长正文 %d 字 / %d 条选项文案；5 选项+横幅时面板 %.0f/%.0f px，'
          '15 种组合全部不溢出；居民面板实底带 %.0f/%.0f px（按 BuildHero 真实分支）；六个破坏探针被拒（含 UE-07 阅读页）)'
          % (len(title), len(body), label_count, sample['panel'], MAX_PANEL, resident['band'], resident['hero']))


def batch_three_strings():
    """内容批次三的面板文案：合成台标题、正文（开场白 + 七种材料都在背包里时最长的摘要）、配方按钮与「打开合成台」一项。

    配方按钮与背包摘要由 `SkyIslandFieldcraftRules.RecipeLabel` / `PackSummary` 在运行时拼，这里照同一个格式把最坏情况拼出来：
    件数按两位数算，物品名取 `SkyIslandItemRules.NameCn` / `NameEn`。每站至多 4 条配方，面板按最坏 6 条选项复算。
    """
    rules = read('SkyIsland/SkyIslandFieldcraftRules.cs')
    items = read('SkyIsland/SkyIslandItemRules.cs')
    name_row = r'case BossRushItemIds\.(\w+): return "([^"]+)";'
    cn = dict(re.findall(name_row, items.split('internal static string NameCn(', 1)[1].split('internal static string NameEn(', 1)[0]))
    en = dict(re.findall(name_row, items.split('internal static string NameEn(', 1)[1].split('internal static string Name(', 1)[0]))

    def block(start, end):
        return rules.split(start, 1)[1].split(end, 1)[0]

    titles = [s for pair in re.findall(PAIR, block('internal static string StationName(', 'internal static string StationChoice(')) for s in pair]
    choices = [s for pair in re.findall(PAIR, block('internal static string StationChoice(', 'internal static string StationIntro(')) for s in pair]
    intros = [s for pair in re.findall(PAIR, block('internal static string StationIntro(', 'internal static string PackSummary(')) for s in pair]
    pack = re.findall(PAIR, block('internal static string PackSummary(', 'internal static string RecipeLabel('))
    materials = re.findall(r'BossRushItemIds\.(\w+)', block('internal static readonly int[] MaterialTypeIds', '};'))
    recipes = re.findall(r'Recipe\("\w+",\s*SkyIslandCraftStation\.\w+,\s*BossRushItemIds\.(\w+),\s*(\d+),'
                         r'((?:\s*In\(BossRushItemIds\.\w+,\s*\d+\),?)+)\)', rules)
    # 批次三 8 条 + 内容批次四 3 条（纱笠、灭蚊灯、蒲扇）；渡口工台因此有 5 条，面板仍按最坏 6 条选项复算。
    assert titles and choices and len(intros) == 6 and len(pack) >= 2 and len(materials) == 7 and len(recipes) == 11, \
        '批次三 / 四配方文案没解析到，正则与源码失步了'
    bodies = []
    labels = list(choices)
    for lang, names, opening, closing, verb in ((0, cn, '（', '）', '制作 '), (1, en, ' (', ')', 'Make ')):
        summary = pack[1][lang] + ' · '.join(names[m] + ' 30' for m in materials)
        for intro in intros[lang::2]:
            bodies.append(intro + '\n\n' + max(summary, pack[0][lang], key=len))
        for output, count, inputs in recipes:
            parts = [names[t] + ' %s/%s' % (n, n) for t, n in re.findall(r'In\(BossRushItemIds\.(\w+),\s*(\d+)\)', inputs)]
            labels.append(verb + names[output] + (' ×' + count if int(count) > 1 else '') + opening + ' · '.join(parts) + closing)
    return titles, bodies, labels


def weave_strings():
    """内容串联的面板文案：七处装置上的「点起风晶灯」按钮、还不会做的配方按钮、手记「总览 · 岛上的灯 · 群岛之物」一页的正文。

    按钮照 `SkyIslandLights.ChoiceLabel` / `SkyIslandFieldcraftRules.LockedLabel` 的格式拼最坏情况：件数按两位数算，
    还不会做的配方按「每件成品 × 每句门槛提示」全拼（比实际只多不少）；手记那一页把灯的一页与群岛之物的全部句子拼上。
    """
    lights = read('SkyIsland/SkyIslandLights.cs')
    rules = read('SkyIsland/SkyIslandFieldcraftRules.cs')
    journal = read('SkyIsland/SkyIslandJournal.cs')
    items = read('SkyIsland/SkyIslandItemRules.cs')
    name_row = r'case BossRushItemIds\.(\w+): return "([^"]+)";'
    cn = dict(re.findall(name_row, items.split('internal static string NameCn(', 1)[1].split('internal static string NameEn(', 1)[0]))
    en = dict(re.findall(name_row, items.split('internal static string NameEn(', 1)[1].split('internal static string Name(', 1)[0]))
    crystal = re.search(r'int crystal = BossRushItemIds\.(\w+);', lights).group(1)

    def block(source, start, end):
        return source.split(start, 1)[1].split(end, 1)[0]

    lamp_inputs = re.findall(r'Lamp\("Light_\w+",\s*"\w+",\s*"\w+",\s*"Letter_\d+",\s*"(?:[^"\\]|\\.)*",\s*"(?:[^"\\]|\\.)*",\s*'
                             r'((?:In\([^)]*\),?\s*)+)\)', lights)
    choice = re.findall(PAIR, block(lights, 'internal static string ChoiceLabel(', 'internal static string CostList('))
    locked = re.findall(PAIR, block(rules, 'internal static string LockedLabel(', 'internal static string LockedMessage('))
    hints = re.findall(PAIR, block(rules, 'internal static string UnlockHint(', 'internal static string LockedLabel('))
    outputs = re.findall(r'Recipe\("\w+",\s*SkyIslandCraftStation\.\w+,\s*BossRushItemIds\.(\w+),', rules)
    chapter = re.findall(PAIR, block(lights, 'internal static string Chapter(', 'private static SkyIslandLight[] Build('))
    uses = re.findall(PAIR, block(journal, 'internal static string Uses()', 'private static void Use('))
    assert len(lamp_inputs) == 7 and len(choice) == 2 and len(locked) == 3 and hints and outputs and chapter and uses, \
        '串联文案没解析到，正则与源码失步了'
    labels, bodies, locked_blocks = [], [], []
    for lang, names in ((0, cn), (1, en)):
        for inputs in lamp_inputs:
            parts = [names[crystal if token == 'crystal' else token.split('.')[-1]] + ' 99/99'
                     for token, _ in re.findall(r'In\((\w+(?:\.\w+)?),\s*(\d+)\)', inputs)]
            labels.append(choice[0][lang] + ' · '.join(parts) + choice[1][lang])
        # 还不会做的配方不再是按钮（2026-09-14 审核 F-06），在合成面板正文末尾各占一行：按「每件成品 × 最长门槛提示」全拼。
        longest_hint = max((hint[lang] for hint in hints), key=len)
        locked_blocks.append('\n'.join(locked[0][lang] + names[output] + locked[1][lang] + longest_hint + locked[2][lang]
                                       for output in outputs))
        bodies.append('\n'.join(pair[lang] for pair in chapter) + '\n\n' + '\n'.join(pair[lang] for pair in uses))
    return bodies, labels, locked_blocks


def echo_strings():
    """2026-09-14 B 轮：鸣风栈道装置上的「引风」按钮，以及挂不出来时收进正文的三种「还差什么」（接在最长的见闻导语后面拼）。"""
    rules = read('SkyIsland/SkyIslandStoryRules.cs')
    echo = read('SkyIsland/SkyIslandStormEchoRules.cs')
    point = read(POINT_TEXT)
    choice = re.findall(PAIR, echo.split('internal static string ChoiceLabel', 1)[1].split('internal static string Opened', 1)[0])
    hints = re.findall(PAIR, rules.split('internal static bool CanSummonStormEcho(', 1)[1].split('internal static bool TryApply', 1)[0]
                       if 'internal static bool TryApply' in rules.split('internal static bool CanSummonStormEcho(', 1)[1]
                       else rules.split('internal static bool CanSummonStormEcho(', 1)[1].split('private static bool Describe(', 1)[0])
    briefs = re.findall(PAIR, point.split('internal static string Brief(', 1)[1].split('internal static string Lore(', 1)[0])
    assert len(choice) == 1 and len(hints) == 3 and briefs, '噬风·回响的面板文案没解析到，正则与源码失步了'
    longest = lambda xs: max(xs, key=len)
    bodies = [longest([b[lang] for b in briefs]) + '\n\n' + hint[lang] for hint in hints for lang in (0, 1)]
    return bodies, [choice[0][0], choice[0][1]]


def gnat_strings():
    """内容批次四的面板按钮：镜水寺池边「捧一团蛙卵」（夜里 / 白天两种写法）与蛙鸣池边「把蛙卵放回去」。

    照 `SkyIslandMosquitoRules.SpawnChoice` / `ReleaseChoice` 的拼法拼最坏情况：件数与进度都按两位数算。
    """
    rules = read('SkyIsland/SkyIslandMosquitoRules.cs')

    def block(start, end):
        return rules.split(start, 1)[1].split(end, 1)[0]

    spawn = re.findall(PAIR, block('internal static string SpawnChoice(', 'internal static string SpawnNeedsNight'))
    release = re.findall(PAIR, block('internal static string ReleaseChoice(', 'internal static string Released('))
    assert len(spawn) == 5 and len(release) == 2, '批次四蛙卵按钮文案没解析到，正则与源码失步了'
    labels = []
    for lang in (0, 1):
        labels.append(spawn[0][lang] + '99/99' + spawn[1][lang])
        labels.append(spawn[2][lang] + '99' + spawn[3][lang] + '99/99' + spawn[4][lang])
        labels.append(release[0][lang] + '99/99' + release[1][lang])
    return labels


if __name__ == '__main__':
    main()
