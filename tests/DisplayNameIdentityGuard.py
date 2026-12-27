"""Guard: 不许按显示名认装备、物品、套装、Boss 或状态

显示名会改、会随语言变。真实出过的事（2026-12-24）：
- 龙皇套按「龙王之冕 / 龙王鳞铠」认，2026-12-09 改名后穿齐也不激活，英文界面从来没激活过；
- 大兴兴按「大兴兴」认，英文界面叫 Big Xing，DEMO 图自带的那只一直清不掉。

认东西用 TypeID、官方名称键（nameKey / DisplayNameKey）、预制体名或标签。

扫描 `compile_official.bat` 编进正式 DLL 的全部源文件，四种写法都算：
1. 直接拿显示名比较或查找：`x.DisplayName == y`、`x.DisplayName.Contains(...)`、`== x.DisplayName`；
2. 先存进局部变量再比较：`string n = x.DisplayName; if (n.Contains(...))`；
3. 拿显示名当字典 / 集合的键：`map.TryGetValue(x.DisplayName, ...)`；
4. 把显示名当参数传给别的方法，在那边比较或查找。龙皇套当初就是这样写的：`DragonHelmKind(raw, name)`
   再转给 `NameMatches(片段, raw, name)`。顺着参数往下跟三层。

`DisplayNameRaw` 存的是本地化键，和官方键整串比较（`==` / `!=`）是稳定的，不算；对它做片段查找仍然算。
确实只为显示服务的比较写进 ALLOWED，一处一条，写明原因；条目和代码必须一一对应，多了少了都红。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources  # noqa: E402

SHOWN = r"(?:\.DisplayName\b|\.displayName\b|\.GetDisplayName\(\s*\)|\.ToPlainText\(\s*\))"
FIND = r"\.(?:Contains|StartsWith|EndsWith|IndexOf|Equals)\("
KEYED = r"\b(?:TryGetValue|ContainsKey|Contains|Remove|IndexOf|Equals)\("
EMPTY = r'(?!\s*(?:null\b|string\.Empty\b|String\.Empty\b|""))'

DIRECT = re.compile(
    r"(?:" + SHOWN + r"|\.DisplayNameRaw\b(?=" + FIND + r"))\s*(?:" + FIND + r"|(?:==|!=)" + EMPTY + r")"
    r"|(?<!null )(?:==|!=)\s*[\w.]+" + SHOWN + r"(?!\s*(?:\.|\())"
    r"|" + KEYED + r"\s*[\w.]+" + SHOWN + r"\s*[,)]"
    r"|\bEquals\(\s*[^,()]+,\s*[\w.]+" + SHOWN + r"\s*[,)]")
ASSIGN = re.compile(r"(?:\bstring\s+|\bvar\s+|(?<![\w.]))(\w+)\s*=(?!=)\s*[^;{}]*?" + SHOWN + r"[^;{}]*;")

# (文件, 规整空白后的那一行) -> 为什么可以
ALLOWED = {
    ("Integration/Codex/CodexModels.cs", "|| string.Equals(existing.DisplayName, key, StringComparison.Ordinal)))"):
        "图鉴快照里的名字还是裸键时换成真名，条目本身按 key 找",
    ("Integration/Codex/CodexSceneNames.cs", "&& !string.Equals(display, sceneId, StringComparison.Ordinal)"):
        "没查到地名时会拿到场景 ID 本身，只决定显示哪个字",
    ("Integration/Codex/CodexSceneNames.cs", "&& display.IndexOf('*') < 0)"):
        "星号表示这条没有译文，只决定显示哪个字",
    ("Integration/DragonDescendant/DragonDescendantBoss.cs", 'preset.DisplayName == "???")'):
        "前两轮按官方键 Cname_Boss_Red 和预设名都找不到时的旧版兜底，「???」不随语言变",
    ("Integration/DragonKing/Weapons/DragonKingBossGunConfig.cs", "if (!string.IsNullOrEmpty(displayText) && !string.Equals(displayText, UnknownCaliberKey, StringComparison.Ordinal))"):
        "口径没有译文时会拿到键本身，只决定显示哪个字",
    ("Integration/NewWeapons/Zhurong/ZhurongWeaponConfig.cs", 'if (string.IsNullOrEmpty(small) || small == "PWS") small = L10n.T("能量", "Energy");'):
        "口径没有译文时会拿到键本身，只决定显示哪个字",
    ("Integration/NewWeapons/Zhurong/ZhurongWeaponConfig.cs", 'if (string.IsNullOrEmpty(large) || large == "PWL") large = L10n.T("能量-大型", "Energy (L)");'):
        "口径没有译文时会拿到键本身，只决定显示哪个字",
    ("Integration/Utils/NPCNameTagHelper.cs", "if (string.Equals(entry.DisplayName, next, StringComparison.Ordinal)) return true;"):
        "名牌文字没变就不重画",
    ("Integration/WishFountain/WishFountainRewardAnimationView.cs", 'if (displayName == "Item " + typeId && !string.IsNullOrEmpty(prefab.name))'):
        "没有名字的占位文案换成预制体名，只决定显示哪个字",
    ("Integration/WishFountain/WishFountainRewardSelection.cs", "if (normalizedText.Contains(normalizedAlias))"):
        "许愿池按名字把物品归进许愿分类，中英各有一套词；改了名最多少归一类，不影响物品本身",
    ("Integration/WishFountain/WishFountainRewardSelection.cs", 'if (paddedText.Contains(" " + alias + " "))'):
        "同上，英文那一半",
    ("ModeD/ModeDRuntimeModule_Selection.cs", 'if (name == "???" || name == "？？？") continue;'):
        "名字是问号的预设不进随机池，两种语言都写问号",
    ("PetNest/PetNestLostCubs.cs", "&& string.Equals(lineage.DisplayName, entry.displayName, StringComparison.Ordinal));"):
        "旧纪念册把没起过名的崽存成血脉名，只用来判断要不要留空；血脉按 lineageKey 找",
}

# 血猎的名牌：认出占位名（躯壳、克隆体名、内部前缀）就换一个名字显示，只决定显示哪个字
ALLOWED.update({("ModeF/ModeFUI.cs", line): "占位名换成别的名字显示" for line in (
    'return string.Equals(trimmed, "躯壳", StringComparison.OrdinalIgnoreCase) ||',
    'string.Equals(trimmed, "Shell", StringComparison.OrdinalIgnoreCase) ||',
    'string.Equals(trimmed, "Character(Clone)", StringComparison.OrdinalIgnoreCase) ||',
    'string.Equals(trimmed, "Character", StringComparison.OrdinalIgnoreCase) ||',
    'trimmed.StartsWith("ModeF_", StringComparison.Ordinal) ||',
    'trimmed.StartsWith("BossRush_", StringComparison.Ordinal) ||',
    'trimmed.StartsWith("Character(", StringComparison.OrdinalIgnoreCase);',
)})


def line_at(text, pos):
    start = text.rfind("\n", 0, pos) + 1
    end = text.find("\n", pos)
    return re.sub(r"\s+", " ", text[start:end if end >= 0 else len(text)]).strip()


def method_end(text, pos):
    """从赋值处往后走到包住它的方法收尾；括号按层数数，走出方法体为止。"""
    depth, i = 0, pos
    while i < len(text):
        c = text[i]
        if c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            tail = text[text.rfind("\n", 0, i) + 1:i]
            if depth < 0 and not tail.strip() and len(tail.expandtabs(4)) <= 8:
                return i
        i += 1
    return len(text)


def scan(text):
    """一份已去注释的源码里所有「拿显示名认东西」的位置。"""
    hits = {m.start() for m in DIRECT.finditer(text)}
    for m in ASSIGN.finditer(text):
        name = re.escape(m.group(1))
        body = text[m.end():method_end(text, m.end())]
        used = re.compile(
            r"(?<![\w.])" + name + r"\s*(?:" + FIND + r"|(?:==|!=)" + EMPTY + r")"
            r"|(?:==|!=)\s*" + name + r"\b(?!\s*[.(])"
            r"|" + KEYED + r"\s*" + name + r"\s*[,)]")
        hits.update(m.end() + u.start() for u in used.finditer(body))
    return sorted(hits)


HOPS = 3
DEFINED = re.compile(r"[\w>\]]\s+(\w+)\((?=[^()]*\bstring\s)")
STRING_PARAM = re.compile(r"\bstring\s+(\w+)\s*(?:=|$)")
COLLECTION = {"Add", "Insert", "Append", "AppendLine", "Remove", "Enqueue", "Push"}
TYPE = re.compile(r"\b(?:class|struct)\s+(\w+)")
NOT_CALLS = {"if", "for", "foreach", "while", "switch", "using", "lock", "catch", "return", "typeof", "nameof", "sizeof"}


def passed_on(body, arg):
    """这段代码里把 arg 整个当参数传出去的调用：{(点前面的名字, 方法名, 第几个参数, 一共几个参数)}。从参数往两头找，不逐个调用去拆。"""
    found = set()
    for m in re.finditer(r"(?<=[,(])(\s*)(?:" + arg + r")(?=\s*[,)])", body):
        depth, index, i = 0, 0, m.start() - 1
        while i >= 0:
            c = body[i]
            if c in ")]}":
                depth += 1
            elif c in "([{":
                if depth == 0:
                    break
                depth -= 1
            elif c == "," and depth == 0:
                index += 1
            elif c == ";" and depth == 0:
                i = -1
                break
            i -= 1
        head = re.search(r"(?:(\w+)\s*\.\s*)?(\w+)$", body[max(0, i - 120):i]) if i > 0 and body[i] == "(" else None
        if not head or head.group(2) in NOT_CALLS:
            continue
        depth, count, j = 0, index + 1, m.end()
        while j < len(body):
            c = body[j]
            if c in "([{":
                depth += 1
            elif c in ")]}":
                if depth == 0:
                    break
                depth -= 1
            elif c == "," and depth == 0:
                count += 1
            j += 1
        found.add((head.group(1) or "", head.group(2), index, count))
    return found


def close_at(text, pos, pair):
    """pos 在左括号后面，返回配对右括号的位置。"""
    depth = 1
    for m in re.compile("[" + re.escape(pair) + "]").finditer(text, pos):
        depth += 1 if m.group() == pair[0] else -1
        if depth == 0:
            return m.start()
    return len(text)


def method_body(text, pos):
    """方法签名右括号后面的方法体；接口声明没有方法体，返回 None。"""
    m = re.compile(r"\s*(?:where\b[^{;]*)?(\{|=>)").match(text, pos)
    if not m:
        return None
    end = text.find(";", m.end()) if m.group(1) == "=>" else close_at(text, m.end(), "{}")
    return m.end(), text[m.end():end if end >= 0 else len(text)]


def follow(sources, cleaned):
    """顺着参数跟进去：返回 {(文件, 位置)}，是别的方法里拿传进来的显示名去比较或查找的地方。"""
    where, types = {}, {}
    for rel, raw in sources.items():
        types[rel] = set(TYPE.findall(raw))
        for name in set(DEFINED.findall(raw)):
            where.setdefault(name, []).append(rel)
    todo, seen, hits = [], set(), set()
    for rel, raw in sources.items():
        if not re.search(SHOWN, raw):
            continue
        text = cleaned(rel)
        todo.extend((rel, key, 1) for key in passed_on(text, r"[\w.\[\]]+" + SHOWN))
        for m in ASSIGN.finditer(text):
            todo.extend((rel, key, 1) for key in passed_on(text[m.end():method_end(text, m.end())], re.escape(m.group(1))))
    while todo:
        caller, key, hop = todo.pop(0)
        if (caller, key) in seen:
            continue
        seen.add((caller, key))
        owner, method, index, count = key
        for rel in where.get(method, ()):
            # 点前面写着类名就只认那个类；什么都没写就是自己类里的方法；是变量就都看一遍（列表的 Add 除外）
            if owner[:1].islower() and owner not in ("this", "base") and method in COLLECTION:
                continue
            if owner[:1].isupper() and owner not in types[rel] and any(owner in types[r] for r in where[method]):
                continue
            if owner in ("", "this", "base") and not types[rel] & types[caller]:
                continue
            text = cleaned(rel)
            for m in re.finditer(r"[\w>\]]\s+" + method + r"\((?=[^()]*\bstring\s)", text):
                close = close_at(text, m.end(), "()")
                params = text[m.end():close].split(",")
                name = STRING_PARAM.search(params[index].strip()) if index < len(params) >= count else None
                body = method_body(text, close + 1) if name else None
                if not body:
                    continue
                # 方法里先转存一手再用的也算：string n = name ?? ""; if (n.Contains(…))
                names = {name.group(1)}
                names.update(a.group(1) for a in re.finditer(r"\bstring\s+(\w+)\s*=(?!=)[^;{}]*?(?<![\w.])" + re.escape(name.group(1)) + r"\b[^;{}]*;", body[1]))
                word = "(?:" + "|".join(sorted(re.escape(n) for n in names)) + ")"
                used = re.compile(
                    r"(?<![\w.])" + word + r"\s*(?:" + FIND + r"|(?:==|!=)" + EMPTY + r")"
                    r"|(?:==|!=)\s*" + word + r"\b(?!\s*[.(])"
                    r"|" + KEYED + r"\s*" + word + r"\s*[,)]")
                hits.update((rel, body[0] + u.start()) for u in used.finditer(body[1]))
                if hop < HOPS:
                    todo.extend((rel, k, hop + 1) for k in passed_on(body[1], word))
    return hits


SAMPLES_BAD = (
    'class A { void B(Item i) { if (i.DisplayName.Contains("龙王之冕")) C(); } }',
    'class A { void B(Item i) { if (i.DisplayNameRaw.Contains("龙王之冕")) C(); } }',
    'class A { void B(Item i) { if (i.DisplayName == wanted) C(); } }',
    'class A { void B(Item i) { if (wanted == i.DisplayName) C(); } }',
    'class A { void B(Item i) { if (map.TryGetValue(i.DisplayName, out v)) C(); } }',
    'class A { void B(Item i) { if (string.Equals("龙王之冕", i.DisplayName)) C(); } }',
    'class A {\n        void B(Item i)\n        {\n            string n = i.DisplayName ?? "";\n            if (n.Contains("甲")) C();\n        }\n}',
    'class A {\n        void B(Item i)\n        {\n            string n = null;\n            try\n            {\n                n = i.DisplayName;\n            }\n            catch {}\n            if (set.Contains(n)) C();\n        }\n}',
)
SAMPLES_GOOD = (
    'class A { void B(Item i) { if (i.TypeID == 500011) C(i.DisplayName); } }',
    'class A { void B(Item i) { if (i.DisplayName != null) C(i.DisplayName); } }',
    'class A { void B(Item i) { if (i.DisplayNameRaw != "Item_Grenade") return; } }',
    'class A { void B(Preset p) { if (p.nameKey == "Cname_XING") C(p.DisplayName); } }',
)


# 龙皇套改名前的真写法：显示名传两道手才拿去找片段
FOLLOWED_BAD = {
    "Bonus.cs": "class A { void B(Item helm) { string raw = helm.DisplayNameRaw; string shown = helm.DisplayName;\n"
                "int kind = Registry.HelmKind(raw, shown); } }",
    "Registry.cs": "class Registry { internal static int HelmKind(string nameRaw, string name) { if (NameMatches(Token, nameRaw, name)) return 1; return 0; }\n"
                   "internal static bool NameMatches(string token, string nameRaw, string name) { return !string.IsNullOrEmpty(name) && name.Contains(token); } }",
}
# 传进去以后先存成别的名字再比
FOLLOWED_ALIAS = {
    "Bonus.cs": "class A { void B(Item helm) { int kind = Registry.HelmKind(helm.DisplayName); } }",
    "Registry.cs": "class Registry { internal static int HelmKind(string name) { string n = name ?? \"\"; if (n.Contains(\"龙王\")) return 1; return 0; } }",
}
FOLLOWED_GOOD = {
    "Bonus.cs": "class A { void B(Item helm) { Show(helm.TypeID, helm.DisplayName); } void Show(int id, string name) { if (id == 500011) label.text = name; } }",
}


def main():
    for good, sample in ((False, FOLLOWED_BAD), (False, FOLLOWED_ALIAS), (True, FOLLOWED_GOOD)):
        if bool(follow(sample, lambda rel: sample[rel])) == good:
            print("DisplayNameIdentityGuard: FAIL - 跟参数的判据" + ("误伤了只拿去显示的写法" if good else "失灵，漏掉了龙皇套原来的写法"))
            return 1
    for sample in SAMPLES_BAD:
        if not scan(sample):
            print("DisplayNameIdentityGuard: FAIL - 判据失灵，漏掉了样例: " + sample[:90])
            return 1
    for sample in SAMPLES_GOOD:
        if scan(sample):
            print("DisplayNameIdentityGuard: FAIL - 判据误伤了样例: " + sample[:90])
            return 1

    files = [str(p).replace("\\", "/") for p in read_compile_sources()]
    if len(files) < 1000:
        print("DisplayNameIdentityGuard: FAIL - 编译清单只读到 %d 份源码" % len(files))
        return 1
    # 验收用例核对的就是显示名本身，不扫
    sources = {rel: (ROOT / rel).read_text(encoding="utf-8-sig", errors="replace") for rel in files if not rel.startswith("DebugAndTools/")}
    memo = {}

    def cleaned(rel):
        if rel not in memo:
            memo[rel] = clean_source(sources[rel])
        return memo[rel]

    places = {(rel, pos) for rel, raw in sources.items() if re.search(SHOWN + r"|DisplayNameRaw", raw) for pos in scan(cleaned(rel))}
    bad, seen = [], set()
    for rel, pos in sorted(places | follow(sources, cleaned)):
        text = cleaned(rel)
        key = (rel, line_at(text, pos))
        if key in ALLOWED:
            seen.add(key)
        else:
            bad.append("%s:%d  %s" % (rel, text.count("\n", 0, pos) + 1, key[1][:150]))
    stale = ["%s  %s" % key for key in ALLOWED if key not in seen]
    if bad or stale:
        for line in sorted(set(bad)):
            print("  按显示名认东西: " + line)
        for line in stale:
            print("  登记的例外已经不在代码里，请删掉: " + line)
        print("DisplayNameIdentityGuard: FAIL - 改用 TypeID、官方名称键、预制体名或标签")
        return 1
    print("DisplayNameIdentityGuard: PASS (%d files, %d display-only exceptions)" % (len(files), len(ALLOWED)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
