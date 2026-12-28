"""末班编组站和潮闸镇的声音都要是真的（2026-12-25 owner：早先 16 段脚本合成的「换掉」）。

望月川的 133 段现场音另查生成归属，避免换好后被旧脚本覆盖。

钉四件事：
  1. 两个播放器里写到的每个 .wav，都在 tools/gen_map_sfx.py 里写明是从哪条录音剪的；Assets/Sounds 的这两个目录里没有来路不明的 .wav。
  2. 那份脚本只剪录音：不许出现造波形、造噪声的写法；每条素材都按 sha256 核对。旧的两份合成脚本不许回来，跑一次就会把录音盖掉。
  3. 给全场听的信号要挪到主角跟前放，响着的时候跟着重挪：官方的自定义音效 19 米外就没声，进站那一刻车头离站台六十多米，2026-12-25 前那声汽笛一直没人听见。
     推车撞停要收声：官方声音体停用后照样把一整段放完。
  4. 成品在本机时，按脚本自己的 --check 量一遍（时长、响度、峰值、头尾）；干净签出没有音频文件，这一项记 SKIP。
"""

import ast
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = "tools/gen_map_sfx.py"
PLAYERS = {"LastShift": "LastShiftYard/LastShiftSounds.cs", "Tidegate": "Tidegate/TidegateSounds.cs"}
OLD_SCRIPTS = ("tools/gen_lastshift_sfx.py", "tools/gen_tidegate_sfx.py")
SIGNALS = {"TrainWhistle", "SignalBell", "ChiefWhistleTwo", "ChiefWhistleLong", "ChiefWhistleThree"}
# 挪到跟前放的声音跟多久：短过最长的那一段（末班进站汽笛 5.28 秒、潮闸镇灯塔雾号 6.7 秒），响到一半就停在原地断掉。
FOLLOWS = {"LastShift": ("SignalSeconds", 5.28), "Tidegate": ("SpotSeconds", 6.7)}
# 造波形、造噪声的写法。只有淡出（ends）和首尾相叠（looped）用得着 np.cos，别处出现也算；别的三角函数、随机数、削波函数在这份脚本里都没有正当用处。
FADES = {"ends", "looped"}
SYNTH = {"sin", "random", "sign", "tanh", "tau", "chirp", "sawtooth", "square", "default_rng", "standard_normal", "uniform", "normal"}


def compact(text):
    return re.sub(r"\s+", "", text)


def assigned(tree):
    """脚本顶层的「名字 = 值」；A, B = x, y 拆开记。"""
    table = {}
    for node in tree.body:
        if not isinstance(node, ast.Assign):
            continue
        target = node.targets[0]
        if isinstance(target, ast.Tuple) and isinstance(node.value, ast.Tuple):
            table.update({t.id: v for t, v in zip(target.elts, node.value.elts)})
        elif isinstance(target, ast.Name):
            table[target.id] = node.value
    return table


def body(source, signature):
    """方法体（去掉空白）；找不到返回空串。"""
    at = source.find(signature)
    if at < 0:
        return ""
    start = source.index("{", at)
    depth = 0
    for i in range(start, len(source)):
        depth += {"{": 1, "}": -1}.get(source[i], 0)
        if depth == 0:
            return compact(source[start + 1:i])
    return ""


def check_moonwatch(made, errors):
    """望月川分批换录音。每段现场音必须由且只由一份脚本生成。岚君独立生成。"""
    old = ROOT / "tools/gen_moonwatch_sfx.py"
    generated = set()
    if old.is_file():
        groups = assigned(ast.parse(old.read_text(encoding="utf-8-sig"))).get("GROUPS")
        if not isinstance(groups, ast.Dict):
            errors.append(f"{old.name} 需要用 GROUPS 登记尚未替换的声音")
            return
        for rows in groups.values:
            for row in rows.elts:
                key = f"Moonwatch/sfx_mw_{ast.literal_eval(row.elts[0])}.wav"
                if key in generated:
                    errors.append(f"{key} 在 GROUPS 重复登记")
                generated.add(key)
    recorded = {path for path in made if path.startswith("Moonwatch/sfx_mw_")}
    for key in sorted(generated & recorded):
        errors.append(f"{key} 由两份脚本生成，重跑会覆盖录音")
    registered = generated | recorded
    if len(registered) != 133:
        errors.append(f"望月川现场音登记了 {len(registered)} 段，预期 133 段")
    directory = ROOT / "Assets/Sounds/Moonwatch"
    shipped = {f"Moonwatch/{path.name}" for path in directory.glob("sfx_mw_*.wav")
               if not path.name.startswith("sfx_mw_lord_")}
    if shipped:
        for key in sorted(shipped - registered):
            errors.append(f"{key} 没有生成来源")
        for key in sorted(registered - shipped):
            errors.append(f"{key} 登记过却没有成品")


def check_actions(made, tables, tree, errors):
    try:
        masters = ast.literal_eval(tables["RECORDINGS"])
        events = ast.literal_eval(tables["RECORDED"])
        archives = {ast.literal_eval(k) for k in tables["SOURCES"].keys}
    except (KeyError, ValueError, TypeError) as exc:
        errors.append(f"共用回执、望月川多轨剪辑表读不出来 {exc}")
        return
    for key, (archive, member, digest, _) in masters.items():
        if not re.fullmatch("[a-f0-9]{64}", digest):
            errors.append(f"剪辑底本 {key} 没写 sha256")
        if archive and archive not in archives:
            errors.append(f"录音 {key} 没有登记原包 {archive}")
        if not archive and (member not in made or member in events):
            errors.append(f"只允许从原有潮闸镇、末班录音转剪，查 {key} 的来源 {member}")
    used = set()
    for name, (seconds, _, overlap, parts) in events.items():
        if not parts or name.endswith("_loop.wav") != bool(overlap):
            errors.append(f"剪辑表 {name} 为空或循环未交叠")
        digests = set()
        for at, key, *args in parts:
            if at < 0 or at >= seconds or key not in masters:
                errors.append(f"{name} 的 {key} 未登记或起点越界")
                continue
            used.add(key)
            if masters[key][2] in digests:
                errors.append(f"{name} 有动作重复使用同一底本 {key}")
            digests.add(masters[key][2])
    if used != set(masters):
        errors.append(f"录音表和剪辑表有差异 {sorted(set(masters) ^ used)}")
    render = next((node for node in tree.body if getattr(node, "name", "") == "render_recordings"), None)
    if not render or compact(ast.unparse(render)).count("ifhashlib.sha256(raw).hexdigest()!=digest:raiseSystemExit(") < 2:
        errors.append("剪辑前须核对原包和成员两层 sha256")
    for cue, seconds in (("telegraph", .8), ("impact", .9), ("phase", 1.6), ("defeat", 2.4)):
        path = "SkyIsland/boss_" + cue + ".wav"
        if path not in events or events[path][0] != seconds:
            errors.append(f"{path} 必须由录音剪辑，长度 {seconds} 秒")
    for cue, hits in (("rotor_drop", (0, .5, 1, 1.5)), ("jet_sweep", (1,)), ("blackout", (.02,)),
                      ("crusher_loop", (1.2, 3.6)), ("moon_drop", (2,)), ("ash_fall", (.55,))):
        path = "Moonwatch/sfx_mw_" + cue + ".wav"
        if path not in events or not set(hits) <= {p[0] for p in events[path][-1]}:
            errors.append(f"{cue} 缺动作时点 {hits}")
    drone = clean_source((ROOT / "Tidegate/TidegateDroneWreck.cs").read_text(encoding="utf-8-sig"))
    land = body(drone, "private void Land()")
    if ("warning.Fire(false)" not in land or "EnemyStrikeMark.Crash(target,Radius*.7f,CrashCue," not in land
            or '"SFX/Combat/Hit/hit_mech_crit"' not in drone):
        errors.append("无人机落地应独放官方 hit_mech_crit，火系落点需显式静音")
    tele = compact(clean_source((ROOT / "Bestiary/Fx/BestiaryFxTelegraph.cs").read_text(encoding="utf-8-sig")))
    shots = compact(clean_source((ROOT / "Bestiary/Fx/BestiaryFxOneShots.cs").read_text(encoding="utf-8-sig")))
    if ("Fire(){Fire(true);}" not in tele or "BestiaryAbilityFx.Impact(at,style,radius,playFireSound);" not in tele
            or "if(playFireSound)BestiaryFxPreparation.FireSound(at);" not in shots):
        errors.append("无人机静音要传到 FireSound，其他火系预警保留原声")


def main():
    errors = []
    tree = ast.parse((ROOT / SCRIPT).read_text(encoding="utf-8"))
    tables = assigned(tree)
    # 只认四张成品表的键；脚本别处写到的文件名不算登记过。
    made = set()
    for name in ("TAKES", "STRIKES", "LOOPS", "RECORDED"):
        table = tables.get(name)
        if isinstance(table, ast.Dict):
            for node in table.keys:
                key = ast.literal_eval(node)
                if key in made:
                    errors.append(f"{key} 在成品表重复登记")
                made.add(key)
        else:
            errors.append(f"{SCRIPT} 的 {name} 读不出来")
    check_moonwatch(made, errors)
    check_actions(made, tables, tree, errors)
    if len(made) < 20:
        errors.append(f"{SCRIPT} 只登记了 {len(made)} 段成品，两张图一共二十来段")
    names = {node.attr for node in ast.walk(tree) if isinstance(node, ast.Attribute)} | {node.id for node in ast.walk(tree) if isinstance(node, ast.Name)}
    for found in sorted(names & SYNTH):
        errors.append(f"{SCRIPT} 出现造波形的写法 {found}，这里只剪录音")
    for node in tree.body:
        if getattr(node, "name", None) not in FADES and any(getattr(part, "attr", getattr(part, "id", None)) == "cos" for part in ast.walk(node)):
            errors.append(f"{SCRIPT} 第 {node.lineno} 行起用了 cos，除了淡出和首尾相叠都算造波形")
    cut = next((node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name == "recording"), None)
    if cut is None or "ifhashlib.sha256(path.read_bytes()).hexdigest()!=digest:raiseSystemExit(" not in compact(ast.unparse(cut)):
        errors.append(f"{SCRIPT} 的 recording 不再核对素材的 sha256，换了素材也不会报")
    sources = tables.get("SOURCES")
    if not isinstance(sources, ast.Dict) or not sources.keys:
        errors.append(f"{SCRIPT} 的 SOURCES 读不出来")
    else:
        for key, row in zip(sources.keys, sources.values):
            digest = row.elts[1] if isinstance(row, ast.Tuple) and len(row.elts) == 3 else None
            if isinstance(digest, ast.Name):
                digest = tables.get(digest.id)
            if not (isinstance(digest, ast.Constant) and re.fullmatch(r"[0-9a-f]{64}", str(digest.value))):
                errors.append(f"{SCRIPT}: 素材 {ast.literal_eval(key)} 没有登记 sha256")
    for old in OLD_SCRIPTS:
        if (ROOT / old).exists():
            errors.append(f"{old} 是旧的合成脚本，跑一次就会把录音盖掉")

    used = set()
    for folder, path in PLAYERS.items():
        source = clean_source((ROOT / path).read_text(encoding="utf-8-sig"))
        names = set(re.findall(r'"(\w+\.wav)"', source))
        if not names:
            errors.append(f"{path}: 没读出任何 .wav，入口改过名就同步这里")
        used |= {f"{folder}/{name}" for name in names}
    for name in sorted(used - made):
        errors.append(f"{name} 在用，却没在 {SCRIPT} 里写明是从哪条录音剪的")
    for folder in PLAYERS:
        for path in sorted((ROOT / "Assets/Sounds" / folder).glob("*.wav")):
            if f"{folder}/{path.name}" not in made:
                errors.append(f"Assets/Sounds/{folder}/{path.name} 来路不明，没在 {SCRIPT} 里")

    carry = body(clean_source((ROOT / "Utilities/EnemyStrikeMark.cs").read_text(encoding="utf-8-sig")), "internal static Vector3 Carry(Vector3 at, Vector3 ear)")
    if not carry.startswith("Vector3way=at-ear;floatfar=way.magnitude;return") or "ear+way*(StormLordRules.Hear(far)/far)" not in carry:
        errors.append("EnemyStrikeMark.Carry 要顺着真方向按岚君那条曲线挪近")
    yard = clean_source((ROOT / PLAYERS["LastShift"]).read_text(encoding="utf-8-sig"))
    signals = set(re.findall(r"case(\w+):", re.sub(r"\s+", "", re.search(r"static bool IsSignal\(string file\)\s*\{([\s\S]*?)default:", yard).group(1)))) \
        if "static bool IsSignal(string file)" in yard else set()
    if signals != SIGNALS:
        errors.append(f"末班要全场听见的声音应是 {sorted(SIGNALS)}，现在是 {sorted(signals)}")
    play = body(yard, "internal static void Play(string file, GameObject emitter)")
    steps = ["if(main!=null&&IsSignal(file)){Vector3near=EnemyStrikeMark.Carry(emitter.transform.position,main.transform.position);",
             'emitter=newGameObject("LastShiftSignal");', "emitter.transform.position=near;", "emitter.AddComponent<LastShiftSignal>().Follow(source);", "UnityEngine.Object.Destroy(emitter,SignalSeconds);", "BossRushOfficialAudio.TryPostCustomSfx("]
    places = [play.find(step) for step in steps]
    if -1 in places or places != sorted(places):
        errors.append("末班的汽笛、哨、电铃要另起一个发声体、挪到主角跟前再放，不然站台上听不见进站，或者把车头本身搬过来")
    if "transform.position=EnemyStrikeMark.Carry(at,main.transform.position);" not in body(yard, "private void Update()"):
        errors.append("末班的信号声响着的时候要跟着主角重挪，不然跑出十几米就断")
    leaders = clean_source((ROOT / "LastShiftYard/LastShiftLeaders.cs").read_text(encoding="utf-8-sig"))
    if "LastShiftSounds.Stop(st.Cart);st.Cart.SetActive(false);" not in body(leaders, "private static void Interrupt(LeaderState st, float now)") or compact(leaders).count("st.Cart.SetActive(false)") != 1:
        errors.append("溜放推车收起之前要先停声，不然车没了尖啸还在响")
    tide = compact(clean_source((ROOT / PLAYERS["Tidegate"]).read_text(encoding="utf-8-sig")))
    moved, posted = tide.find("spot.transform.position=EnemyStrikeMark.Carry(at.Value,main.transform.position)+Vector3.up;"), tide.find("Post(CueFiles[index],spot,false,refunused);")
    if not 0 < moved < posted:
        errors.append("潮闸镇的船笛、灯塔要挪到主角跟前、在那一处放，不然 19 米外听不见或者没了方向")
    if "if(Time.time<spotUntil&&spot!=null)spot.transform.position=EnemyStrikeMark.Carry(spotAt,player)+Vector3.up;" not in tide:
        errors.append("潮闸镇的船笛、灯塔响着的时候要跟着主角重挪，不然跑出十几米就断")

    if "spotAt=at.Value;spotUntil=Time.time+SpotSeconds;" not in tide:
        errors.append("潮闸镇放船笛、灯塔时没记下事发处和截止时间，跟着重挪那一行一次都不会走")
    for folder, (name, longest) in FOLLOWS.items():
        held = re.search(r"\b%s\s*=\s*([\d.]+)f" % name, clean_source((ROOT / PLAYERS[folder]).read_text(encoding="utf-8-sig")))
        if not held or float(held.group(1)) < longest:
            errors.append(f"{PLAYERS[folder]}: {name} 要长过最长的那一段（{longest} 秒）")

    note = measure(made, errors)
    if errors:
        print("MapSoundGuard: FAIL")
        for error in errors:
            print(" -", error)
        return 1
    print(f"MapSoundGuard: PASS（{len(made)} 段都写明了录音来源；{note}）")
    return 0


def measure(made, errors):
    if not any((ROOT / "Assets/Sounds" / name).is_file() for name in made):
        return "本机没有音频成品，响度 SKIP"
    sys.path.insert(0, str(ROOT / "tools"))
    try:
        import gen_map_sfx
    except ImportError as missing:
        return f"缺 {missing.name}，响度 SKIP"
    try:
        gen_map_sfx.check()
    except SystemExit as bad:
        errors.append(str(bad))
    return "成品量过"


if __name__ == "__main__":
    sys.exit(main())
