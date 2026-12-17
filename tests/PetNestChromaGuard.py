"""遗种巢炫彩 / 异色：调色板不变式 + 文字可读性 + 接线。

守的三件事：
1. 调色板 id 是存档面（写进 PetNestPetRecord.chromaA/B），必须唯一且只增不改；
2. 两档文字色的正文对比度都 >= 4.5:1（AGENTS 4.14）：TextHex 写在浅纸面板（BossRushUIColors）上，
   HudHex 写在深底 HUD（BossRushHudColors）上。owner 明确要求「黑白弄成黑白渐变色，但要确保字能够看见」——
   本色的白在纸上、本色的黑在深底上都看不见，所以必须是**可读的那一档**，不是本色；
3. 炫彩必须真的接到玩家看得见的三处：名字装饰、孵化演出、崽身上的光环。

计算口径与 AGENTS 4.14 一致：游戏跑在 Linear 色彩空间，半透明底在线性光里混合，
因此先把 sRGB 转线性、按 alpha 与 Surface 合成出**实际底色**，再算 WCAG 相对亮度。
"""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
CHROMA = ROOT / "PetNest/PetNestChroma.cs"
SPAWNER = ROOT / "PetNest/PetNestCompanionSpawner.cs"
REVEAL = ROOT / "PetNest/PetNestHatchRevealView.cs"
SERVICE = ROOT / "PetNest/PetNestService.cs"
TUNING = ROOT / "PetNest/PetNestTuning.cs"
CODEC = ROOT / "PetNest/PetNestPersistenceCodec.cs"
MODELS = ROOT / "PetNest/PetNestModels.cs"

UI_COLORS = ROOT / "Common/UI/BossRushUI.cs"
HUD_COLORS = ROOT / "Common/UI/BossRushHudColors.cs"
COLOR = re.compile(r"Color (Surface|SurfaceRaised) = new Color\(([\d.]+)f, ([\d.]+)f, ([\d.]+)f, ([\d.]+)f\)")


def panels(path):
    """面板底与卡片底都从生产 token 里读，取最差的一档。"""
    return [(m[0], tuple(float(v) for v in m[1:4]), float(m[4]))
            for m in COLOR.findall(path.read_text(encoding="utf-8-sig"))]


# 面板后面是游戏画面 + Backdrop 遮罩，这里按最亮的合理底（中灰）估，结论更保守。
BEHIND = (0.35, 0.35, 0.35)


def srgb_to_linear(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def relative_luminance(rgb):
    r, g, b = (srgb_to_linear(c) for c in rgb)
    return 0.2126 * r + 0.7152 * g + 0.0722 * b


def composite(front, alpha, back):
    """线性光里按 alpha 合成，再转回相对亮度所需的 sRGB 分量。"""
    out = []
    for f, b in zip(front, back):
        lin = srgb_to_linear(f) * alpha + srgb_to_linear(b) * (1 - alpha)
        # 转回 sRGB，供统一的 relative_luminance 使用
        out.append(1.055 * (lin ** (1 / 2.4)) - 0.055 if lin > 0.0031308 else lin * 12.92)
    return tuple(max(0.0, min(1.0, c)) for c in out)


def contrast(fg, bg):
    l1, l2 = relative_luminance(fg), relative_luminance(bg)
    if l1 < l2:
        l1, l2 = l2, l1
    return (l1 + 0.05) / (l2 + 0.05)


def hex_rgb(text):
    text = text.lstrip("#")
    return tuple(int(text[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def main():
    errors = []
    for path in (CHROMA, SPAWNER, REVEAL, SERVICE, TUNING, CODEC, MODELS):
        if not path.exists():
            print("PetNestChromaGuard: FAIL - missing source " + path.as_posix())
            return 1

    chroma = CHROMA.read_text(encoding="utf-8-sig")

    entries = re.findall(
        r'Make\("([a-z]+)",\s*"([^"]+)",\s*"([^"]+)",\s*'
        r'([0-9.]+)f,\s*([0-9.]+)f,\s*([0-9.]+)f,\s*"(#[0-9A-Fa-f]{6})",\s*"(#[0-9A-Fa-f]{6})"\)',
        chroma)
    if len(entries) < 6:
        errors.append("调色板条目太少，解析到 %d 条" % len(entries))

    surfaces = {"TextHex": panels(UI_COLORS), "HudHex": panels(HUD_COLORS)}
    for kind, rows in surfaces.items():
        if len(rows) != 2:
            print("PetNestChromaGuard: FAIL - 读不到 %s 对应的面板底色" % kind)
            return 1

    def worst_contrast(kind, text_hex):
        return min(contrast(hex_rgb(text_hex), composite(panel, alpha, BEHIND)) for _l, panel, alpha in surfaces[kind])

    ids = [e[0] for e in entries]
    if len(set(ids)) != len(ids):
        errors.append("调色板 id 重复：" + ",".join(ids))

    for entry in entries:
        color_id, name_cn, _name_en, _r, _g, _b, text_hex, hud_hex = entry
        if len(name_cn) != 1:
            errors.append("中文色名必须是单字（拼「黑白」这种搭配名）：" + color_id)
        for kind, value in (("TextHex", text_hex), ("HudHex", hud_hex)):
            worst = worst_contrast(kind, value)
            if worst < 4.5:
                errors.append("文字色对比度不足 4.5:1（%.2f）：%s %s %s" % (worst, color_id, kind, value))

    for name, kind in (("ShinyTextHex", "TextHex"), ("ShinyHudHex", "HudHex")):
        shiny = re.search(name + r'\s*=\s*"(#[0-9A-Fa-f]{6})"', chroma)
        if shiny is None:
            errors.append("缺少异色文字色常量 " + name)
            continue
        worst = worst_contrast(kind, shiny.group(1))
        if worst < 4.5:
            errors.append("异色文字色对比度不足 4.5:1（%.2f）：%s" % (worst, name))

    # 两色必须不同：RollPair 的 offset 偏移是唯一保证
    if "int offset = Clamp(roll1, count - 1);" not in chroma or "offset >= a ? offset + 1 : offset" not in chroma:
        errors.append("RollPair 必须保证两色不同（owner：任意两个颜色搭配）")

    # 存档面
    models = MODELS.read_text(encoding="utf-8-sig")
    if "public string chromaA;" not in models or "public string chromaB;" not in models:
        errors.append("PetNestPetRecord 缺少 chromaA / chromaB 字段")
    if "clone.chromaA = chromaA;" not in models or "clone.chromaB = chromaB;" not in models:
        errors.append("深拷贝必须带上炫彩字段（PetNestModelsGuard 同款纪律）")
    codec = CODEC.read_text(encoding="utf-8-sig")
    for token in ('.Str("chromaA"', '.Str("chromaB"', 'GetString("chromaA"', 'GetString("chromaB"'):
        if token not in codec:
            errors.append("编解码缺少炫彩字段：" + token)

    # 概率：异色必须比炫彩稀有得多（owner：异色极为稀有）
    tuning = TUNING.read_text(encoding="utf-8-sig")
    shiny_chance = re.search(r"ShinyChance\s*=\s*([0-9.]+)f", tuning)
    chroma_chance = re.search(r"ChromaChance\s*=\s*([0-9.]+)f", tuning)
    if shiny_chance is None or chroma_chance is None:
        errors.append("缺少 ShinyChance / ChromaChance")
    elif float(shiny_chance.group(1)) >= float(chroma_chance.group(1)):
        errors.append("异色概率必须明显低于炫彩概率")

    # 接线：名字、演出、崽身上的光环
    if "PetNestChroma.Decorate(pet, raw" not in SERVICE.read_text(encoding="utf-8-sig"):
        errors.append("GetDecoratedPetName 必须经 PetNestChroma.Decorate")
    reveal = REVEAL.read_text(encoding="utf-8-sig")
    if "PetNestChroma.DescribePair" not in reveal:
        errors.append("孵化演出必须显示炫彩搭配名")
    if "PlayJackpotMusic" not in reveal or "lottery" not in reveal:
        errors.append("异色必须复用许愿台的大奖音乐")
    spawner = SPAWNER.read_text(encoding="utf-8-sig")
    if "AttachChromaAura(" not in spawner or "DetachChromaAura(" not in spawner:
        errors.append("崽身上的光环必须成对创建 / 回收")
    if "if (!pet.shiny && !chroma) return;" not in spawner:
        errors.append("普通崽必须零对象（AGENTS 4.12 按实际使用状态门控）")

    if errors:
        print("PetNestChromaGuard: FAIL (%d errors)" % len(errors))
        for error in errors:
            print("  - " + error)
        return 1

    print("PetNestChromaGuard: PASS (%d palette entries)" % len(entries))
    return 0


if __name__ == "__main__":
    sys.exit(main())
