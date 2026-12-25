#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""百兽厅的几处接线（规则本身由 tests/fixtures/BeastHollowRules 执行）。

1. 厅里的代码只经 BeastHollowScenery.FileAt 找文件，别处不拼 Mod 根目录。拆分版把厅的资源放在百兽志包里，漏一处就进不了厅。
2. 站进厅里才记到访；缺文件没搭成时走「没去成」，不说「到了」。
3. 每帧那几段都经 HollowSteps 跑，出界检查不在里面，哪一段坏了它都照跑。
4. M 地图只写真摆出来的岚使和岚君。
5. 地名横幅和考古学家的气泡共用一条声道。
6. 打包时少一张烘焙图要停下。
7. 展品照的是图鉴现在的样子：每只采集时记的外观摘要，要和 Assets/Data/Bestiary.json 现值对得上。
8. 挡墙是一个个盒子，不是整圈一张网格：后者在每秒十几帧时挡不住人（2026-12-25）。布局里写着盒子数，和挡墙文件不是同一版就不开厅。
"""

import io
import json
import math
import re
import struct
import sys
import tokenize
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tests"))
from cs_source_util import clean_source  # noqa: E402
from guard_mutation_util import squash  # noqa: E402

HALL = ROOT / "Integration" / "BeastHollow"
errors = []


def need(ok, message):
    if not ok:
        errors.append(message)


def body(source, head):
    """从 head 起的那一对花括号里的内容。"""
    at = source.find(head)
    if at < 0:
        errors.append("找不到 " + head)
        return ""
    start = source.index("{", at)
    depth = 0
    for i in range(start, len(source)):
        depth += {"{": 1, "}": -1}.get(source[i], 0)
        if depth == 0:
            return source[start + 1:i]
    return ""


def flat(source, head):
    """方法体，空白并成一格，好按整句比。"""
    return squash(body(source, head)).strip()


def ordered(text, *marks):
    """这几句各出现一次，而且是这个次序。"""
    at = [text.find(mark) for mark in marks]
    return all(text.count(mark) == 1 for mark in marks) and at == sorted(at)


def python_code(path):
    """Python 源码去掉注释：原句留在注释里、代码已经改掉时，子串判断看不出来。"""
    text = path.read_text(encoding="utf-8")
    rows = text.split("\n")
    for token in tokenize.generate_tokens(io.StringIO(text).readline):
        if token.type == tokenize.COMMENT:
            rows[token.start[0] - 1] = rows[token.start[0] - 1][:token.start[1]].rstrip()
    return "\n".join(rows)


files = {p.stem: clean_source(p.read_text(encoding="utf-8-sig")) for p in sorted(HALL.glob("*.cs"))}
need(len(files) >= 10, "Integration/BeastHollow 下的文件少了：" + ", ".join(files))

# 1 寻址
for name, source in files.items():
    found = len(re.findall(r"\bGetModPath\b|Application\s*\.\s*(?:dataPath|persistentDataPath|streamingAssetsPath)|\bAssembly\s*\.\s*(?:Get\w*Assembly|Location|CodeBase)|\b(?:CurrentDirectory|BaseDirectory)\b", source))
    allowed = 1 if name == "BeastHollowScenery" else 0
    need(found == allowed, "%s.cs 自己拼 Mod 根目录 %d 处（只许 BeastHollowScenery.FileAt 一处）" % (name, found))
    need(not re.search(r'Path\.Combine\(\s*(?:"|(?:\w+\.)*ChunkDir\b|MoonwatchModels\.)', source), "%s.cs 拿相对路径找文件，没经 FileAt" % name)
need(flat(files["BeastHollowScenery"], "internal static string FileAt(") == "return Path.Combine(ModBehaviour.GetModPath(), Path.Combine(parts));", "FileAt 没有从 Mod 根目录找文件")
for name, line in (("Exhibits", "directory = BeastHollowScenery.FileAt(BeastHollowScenery.ChunkDir);"), ("Secrets", 'directory = BeastHollowScenery.FileAt("Assets", "Sounds");'),
                   ("Scenery", "new Feed(FileAt(ChunkDir), chunks)"), ("Scenery", 'string path = FileAt(folder, name + ".brcm");'), ("Scenery", "File.ReadAllBytes(FileAt(ChunkDir, ")):
    need(line in files["BeastHollow" + name], "BeastHollow%s.cs 有一处找文件没经 FileAt，该是：%s" % (name, line))

# 2 到访
session = files["BeastHollowSession"]
arrive, close = body(session, "private IEnumerator Arrive()"), body(session, "internal void Close(string reason)")
need(arrive.count("visit.Arrive()") == 1 and session.count("visit.Arrive()") == 1, "visit.Arrive() 只该在 Arrive() 里叫一次")
need(-1 < arrive.find("player.SetPosition(") < arrive.find("visit.Arrive()") < arrive.find("warp.Out()"), "到访要在人站进厅里以后、画面拧开之前记：早了没去成也算去过，晚了写盘会卡在人刚能动的那一帧")
depart = body(session, "private IEnumerator Depart()")
need(-1 < depart.find("SendHome()") < depart.find("TearDown()") < depart.find("warp.Out()"), "回程没有在黑幕里先收厅：拧开时基地还罩着厅里的灯光，挡墙也会在人刚能动的那一帧拆")
need("TearDown()" in close, "中途收场没有收厅")
tear = flat(session, "private void TearDown()")
missed = [part for part in ("escort", "secrets", "map", "fx", "storm", "dragon", "exhibits", "scenery") if "if (%s != null) %s.Dispose();" % (part, part) not in tear]
need(not missed and "return" not in tear and "if (Ambience != null) Ambience.Set(false);" in tear, "收厅没收全：" + ("、".join(missed) or "环境声没停，或中途就退了"))
need(re.search(r"if \(feed != null\) feed\.Dispose\(\);\s*Lighting\.Dispose\(\);", files["BeastHollowScenery"]) and "using (feed = new Feed(" in files["BeastHollowScenery"], "布景读到一半收场时，后台读文件的线程不会退")
need("stop = true; room.Release();" in squash(files["BeastHollowScenery"]) and "room.Wait(); if (stop) return;" in squash(files["BeastHollowScenery"]), "收场时没叫醒后台读文件的线程，或叫醒了它不退")
need('Safe("callback", delegate { if (visit != null) visit.End(reason); });' in squash(close), "收场没有把原因交给 visit.End")
need('Safe("visit", delegate { if (visit != null) visit.Arrive(); });' in squash(arrive), "站进厅里没有记到访")
need(ordered(flat(session, "internal static BeastHollowSession Enter("), "session.visit = visit;", "session.StartCoroutine("), "进厅时没把 visit 记下来：到了、回来、没去成都没人说")
need(ordered(arrive, "scenery.Build()", "storm.Build()", "Prepare();", "new BeastHollowGuide(", "new BeastHollowSecrets(", "new HollowAmbience(", "visit.Arrive()", "Ready = true;"), "厅还没搭全就记了到访：后面哪样抛了，没去成也算去过")
need(re.search(r"current = steps\.Current; \} catch \(Exception e\) \{ Debug\.LogError\([^;]*\); Close\(HollowVisit\.BuildFailed\); yield break; \} yield return current; \}$", flat(session, "private IEnumerator Guarded(")), "没搭成时没有用 HollowVisit.BuildFailed 收场，或没把要等多久传给 Unity")
runs = re.findall(r"StartCoroutine\((?:session\.)?Guarded\((?:session\.)?(\w+)\(\)\)\);", session)
need(runs == ["Arrive", "Depart"] and session.count("StartCoroutine(") == 2, "进厅或回程没经 Guarded：里头抛了异常没人收场，画面一直黑着")
need(not re.search(r"yield return (?!null;|step\.Current;|new WaitForSeconds\()", arrive + depart), "yield return 一个 IEnumerator 时 Unity 另起一条协程，里头抛的异常 Guarded 接不到，画面一直黑着")
module = clean_source((ROOT / "Integration/Archaeologist/ArchaeologistRuntimeModule.cs").read_text(encoding="utf-8-sig"))
need(re.search(r"new HollowVisit\(\s*\(\) => Commit\(d => d\.Visits\+\+\),\s*\(\) => Say\(ArchaeologistText\.HollowReturned,[^)]*\),\s*"
               r"\(\) => Say\(ArchaeologistText\.HollowMissed,", module), "进厅时三样回话的次序不对：到了记到访、回来、没去成")
need(len(re.findall(r"\bVisits\s*(?:\+\+|--|[-+*/]?=(?!=))|(?:\+\+|--)\s*(?:\w+\.)*Visits\b", module)) == 1, "到访次数记了不止一处")

# 3 逐段隔离
update = body(session, "private void Update()")
need(not re.search(r"\.(?:Tick|Announce)\(", update), "Update 里还有直接调用的一段，没经 HollowSteps")
need(re.search(r"BeastHollowScenery\.Inside\([^;]*Close\(\"out_of_bounds\"\)", update), "Update 里没有直接做出界检查")
need("steps.Run(i)" in update, "Update 没有逐段跑")
need(squash(update).strip() ==
     'if (closed) return; if (player == null || guide == null || player != CharacterMainControl.Main) { Close("owner_lost"); return; } if (!moved) return; '
     "tickAt = player.transform.position; tickNow = Time.time; tickDt = Time.deltaTime; "
     "for (int i = 0; i < SceneSteps; i++) steps.Run(i); if (!Ready) return; "
     'if (!Leaving && !BeastHollowScenery.Inside(scenery.Local(tickAt))) { Close("out_of_bounds"); return; } '
     'if (!steps.Run(Escort)) { Close("guide_failed"); return; } '
     "steps.Run(Oddities); if (!Leaving) steps.Run(Names); if (Ambience.Enabled) steps.Run(Sound);",
     "Update 里那几句变了：前四段各跑各的，出界检查直接做，他走不动了送人回去，剩下三段各跑各的")
table = body(session, "private void Prepare()")
names, calls = re.search(r"new\[\]\s*\{([^}]*)\}", table), len(re.findall(r"\(\) =>", table))
need(names is not None and names.group(1).count('"') // 2 == calls, "分段的名字和步骤个数不一样")
need(len(re.findall(r"\.(?:Tick|Announce)\(", session)) == calls, "有几样并成了一段，或有一样没进分段表：一样坏了别的跟着停")
for index, text in (("SceneSteps", "escort.Tick"), ("Escort", "escort.Tick"), ("Oddities", "secrets.Tick"), ("Names", "fx.Announce"), ("Sound", "Ambience.Tick")):
    value = re.search(r"\b%s = (\d+)" % index, session)
    steps = re.findall(r"\(\) => ([\w.]+)\(", table)
    need(value and int(value.group(1)) < len(steps) and steps[int(value.group(1))] == text, "序号 %s 对不上 %s" % (index, text))

# 4 地图
label, storm = squash(files["BeastHollowMap"]), files["BeastHollowStorm"]
asked = re.findall(r'&& storm\.Placed\(([\w.]+)\)\) label \+= "\\n" \+ storm\.Name\(\1\);', label)
need(len(asked) == label.count("storm.Name(") > 1, "地图写岚使名字前没有先问 Placed")
need(flat(storm, "internal bool Placed(") == "if (who == Lord) return dragon.Placed; foreach (Guest guest in guests) if ((int)guest.Kind == who) return true; return false;"
     and any("internal bool Placed { get { return rig != null; } }" in source for source in files.values())
     and ordered(flat(storm, "internal IEnumerator Build()"), "if (!whole) { UnityEngine.Object.Destroy(guest.Root.gameObject); continue; }", "guests.Add(guest);"),
     "没摆出来的也算摆了：地图会写上厅里没有的岚使或岚君")

# 4b 厅里不改影子画多远。收到 66 米时，尾端浮岛底下的云海和崖壁会少一大片岛影，边还跟着人滑（2026-12-25 16:20 实机逐像素量过：80 米和 100 米一样，66 米差 5.7%）
need(not any(word in source for source in files.values() for word in ("shadowDistance", "cascadeBorder")), "厅里又改了影子画多远：尾端往下看，云海上的岛影会没掉一块；要改先跑 docs/design/beast-hall/live/reach.cs.txt")

# 4c 画外的展品不画：每帧看，圈要连影子一起包住，不然画面边上会缺一块（2026-12-25）
shows = files["BeastHollowExhibits"]
cull = squash(body(shows, "private void Cull()"))
need(ordered(squash(body(shows, "internal void Tick(")), "Sweep(player, now); }", "Cull();"), "画外不画没有每帧看：甩一下鼠标，展品会晚半拍才冒出来")
need("for (int i = 0; i < 4 && !hidden; i++) hidden = edges[i].GetDistanceToPoint(spot.World) < -spot.Reach;" in cull
     and "if (hidden != spot.Hidden) spot.Skin.forceRenderingOff = spot.Hidden = hidden;" in cull, "画外不画的判法变了，要重算 docs/design/beast-hall/tools/cull_proof.py")
reach = re.search(r"spot\.Reach = Vector3\.Distance\(whole\.center, spot\.World\) \+ whole\.extents\.magnitude \* ([\d.]+)f \+ ([\d.]+)f;", squash(body(shows, "private void BuildDisplay(")))
need(reach and float(reach.group(1)) >= 1.4 and float(reach.group(2)) >= 5, "展品的圈缩小了：影子会先从画面边上消失，甩一下鼠标展品会晚一帧才冒出来")

# 5 声道
fx, guide = files["BeastHollowFx"], files["BeastHollowGuide"]
announce = body(fx, "internal void Announce(")
need("|| !voice.Quiet(now)) return;" in announce and "voice.Speak(now, BestiaryFxInkBanner.TotalSeconds);" in announce, "地名横幅没有等人说完，或没有占住声道")
need("private void Say(string line) { Say(voice, line, guide.transform, " in squash(guide) and flat(guide, "internal static async UniTask Say(") == "voice.Begin(); try { await DialogueBubblesManager.Show(line, who, -1f, false, false, speed, hold); } finally { voice.End(Time.time); }", "考古学家说话没有从开口一直占到气泡收掉：机器慢时地名横幅会压上来")
need("if (voice.Quiet(now) && !hush(here)) Remark(now);" in squash(guide), "地名正挂着时考古学家还会开口")
need("at => !steps.Halted(Names) && fx.Naming(at));" in squash(arrive) and flat(fx, "internal bool Naming(").endswith("return here >= 0 && !announced[here];"), "他问不准「地名要出来了」：会抢在横幅前头开口，或者一直不开口")
hello = squash(arrive)
need("const float each = 6f;" in hello and "bool talked = false; int calm = 0; for (float still = 0f; calm < 4 || talked && still < 0.5f; still += Time.deltaTime) { bool busy = DialogueManager.IsDialogueActive; if (busy) { voice.Speak(Time.time, 1f); talked = true; still = 0f; } calm = busy ? 0 : calm + 1; yield return null; } "
     "if (closed || Leaving || guide == null) yield break; voice.Speak(Time.time, (hello.Length - i) * each); BeastHollowGuide.Say(voice, hello[i], " in hello
     and hello.count("yield return new WaitForSeconds(each); while (voice.Talking) yield return null; }") == 1, "进厅那两句问候没有等对话说完，或没有占住声道，或上一句没淡完就换下一句，或要走了还在说")
need(guide.count("DialogueBubblesManager.Show") == 1 and "DialogueBubblesManager" not in session, "他说话有绕过 Say 的")

# 6 地面贴图：少一张烘焙图要当场停，不能悄悄跳过（2026-12-25 雪地西北角因此亮出一条直缝）
pack = python_code(ROOT / "tools/beast_hall_pack.py")
picture = pack[pack.index("def texture(name)"):pack.index("def flip(v)")]
need("detail = name not in ('Deep', 'Back', 'Eyes')" in picture and "if lost: raise SystemExit(" in picture
     and "lost = [key for key in ('sun', 'sky', 'nrm', 'msk') if detail and not (bake / ('%s_%s.png' % (name, key))).exists()]" in picture, "打包脚本少一张烘焙图不会停")
need(picture.count(".exists()") == 2, "打包脚本又写成「有天光图才乘」（texture() 里只有查缺图、查自发光两处 exists()）")

# 7 展品过期：图鉴改了外观、展品没重采，厅里摆的就是旧样子（2026-12-24 有 64 只这样，靠人眼才比出来）
sys.path.insert(0, str(ROOT / "tools"))
import beast_hall_looks as looks  # noqa: E402

left = looks.stale(ROOT, looks.read(looks.RECORD))
need(not left, "厅里有 %d 只展品还是旧样子，要重采：%s\n   先在隔离副本里跑 docs/design/beast-hall/live/capture.py，再跑 tools/beast_hall_pack.py --layout"
     % (len(left), "、".join("%s（%s）" % row for row in sorted(left.items()))))
need("looks.write(looks.RECORD, record)" in pack, "打包脚本没有把采集时的外观摘要抄进仓库")
layout = json.loads((ROOT / "Assets/Data/BeastHollow.json").read_text(encoding="utf-8"))
record = looks.read(looks.RECORD)
stands, shown = {row[0] for row in layout["beasts"]}, set(layout["displays"])
need(stands == shown == set(record), "布局里的站位、展品和外观登记不是同一批，厅里会少几只：" + "、".join(sorted((stands | shown | set(record)) - (stands & shown & set(record)))))
# 上面全靠 stale 认得出来。拿一份改坏的登记试它：一只外观变了、一只没采过、多一只图鉴里没有的，其余全换了模型。
need(len(record) > 1, "tools/beast_hall_looks.json 不在，或里头不到两只")
if len(record) > 1:
    restyled, unseen = sorted(record)[:2]
    worn = {ident: [row[0], "x"] for ident, row in record.items() if ident != unseen}
    worn.update({restyled: ["x", record[restyled][1]], "x": ["x", "x"]})
    caught = set(looks.stale(ROOT, worn))
    absent = set(record) - caught   # 没报的只能是模型文件不在本签出的
    need({restyled, unseen, "x"} <= caught and all(mesh is None for _, mesh in looks.take(ROOT, absent).values()), "tools/beast_hall_looks.py 认不出过期的展品了：拿一份改坏的登记试它，有几种没报")
    if absent:
        print("BeastHollowGuard: SKIP %d 只展品的模型文件换没换（Assets/Bestiary/Bodies 不在本签出，或不全）" % len(absent))

# 8 挡墙
scenery = files["BeastHollowScenery"]
walls = body(scenery, "private IEnumerator Walls(int boxes)")
need("AddComponent<BoxCollider>" in walls and "MeshCollider" not in walls, "挡墙要一个个盒子建：整圈一张网格时，每秒十几帧人一步就能迈出厅外")
build, laid = flat(scenery, "internal IEnumerator Build()"), squash(walls)
need("bool building = true; while (pieces.MoveNext()) { building = building && walls.MoveNext(); yield return null; } while (building && walls.MoveNext()) yield return null; Solid(SheetFile, WallLayer);" in build,
     "挡墙没搭完，或搭墙时出的错被吞了，厅照样开")
for line in ("for (int i = 0; i < v.Length; i += 3) { Vector3 face = ", 'new GameObject("Wall") { layer = WallLayer };', "go.AddComponent<BoxCollider>().size = new Vector3(face.magnitude, high, deep.magnitude);"):
    need(line in laid, "挡墙的盒子不是照文件里的尺寸一个个搭的，少了：" + line)
need(not re.search(r"yield break|\b(?:catch|continue|isTrigger|enabled)\b", laid), "挡墙有盒子没搭，或搭了不挡人")
need('Walls(Layout.GetInt("walls", 0))' in scenery, "建厅时没拿布局里的盒子数去核对挡墙")
need(re.search(r'if \(boxes <= 0 \|\| v\.Length != boxes \* 3\) throw new InvalidDataException\(', walls)
     and 'if (!(v[i + 1].y > v[i].y) || Mathf.Abs(v[i + 2].y - v[i].y) > 0.01f) throw new InvalidDataException(WallFile + " 不是三个点一个盒子的写法");' in laid, "挡墙和布局不是同一版时没有停下来")
wall_file = re.search(r'const string WallFile = "(\w+)"', scenery)
need(wall_file and "('%s', box, np.arange(len(box))" % wall_file.group(1).replace("Solid_", "") in pack and "out['walls'] = len(box) // 3" in pack, "打包脚本写的挡墙和代码读的对不上（文件名、三个点一个盒子、盒子数）")
count = layout.get("walls") or 0
need(isinstance(count, int) and count > 1000, "BeastHollow.json 没写挡墙有几个盒子")
room = re.search(r"return local\.y > (-?[\d.]+)f && Mathf\.Abs\(local\.x\) < ([\d.]+)f && local\.z > (-?[\d.]+)f && local\.z < ([\d.]+)f;", scenery)
need(room, "出界范围的写法变了：高低、左右、前后要都在里面才算在厅里")
packed = ROOT / "Assets/Bestiary/Hollow" / (wall_file.group(1) + ".brcm") if wall_file else None      # 资源不进公开仓库，没有就跳过
if packed is None or not packed.exists():
    print("BeastHollowGuard: SKIP 挡墙文件的盒子数、高矮、厚薄和外框（Assets/Bestiary/Hollow 不在本签出）")
else:
    blob = packed.read_bytes()
    points = struct.unpack_from("<i", blob, 8)[0]                        # BRCM、版本、顶点数
    need(points == count * 3, "挡墙文件 %d 个点，布局写 %d 个盒子，两份不是同一版，进不了厅" % (points, count))
    boxes = range(0, points // 3 * 3, 3)
    frame = struct.unpack_from("<6f", blob, 20)                          # 外框的小角和大角，往后是 16 位的顶点
    at = [[frame[a] + (frame[a + 3] - frame[a]) * v / 65535 for a, v in enumerate(struct.unpack_from("<3H", blob, 44 + 6 * k))] for k in range(points)]
    # 盒子高过迷雾的视线（离地 1 米），官方迷雾每条射线都要逐个跳过沿途几十个，一帧多花一毫秒（2026-12-25）
    tall = max(at[k + 1][1] - at[k][1] for k in boxes)
    need(tall < 2.4, "挡墙的盒子最高 %.2f 米：又立到迷雾的视线以上了" % tall)
    deep = sorted(math.dist(at[k][::2], at[k + 2][::2]) for k in boxes)[len(boxes) // 2]
    need(deep > 1.2, "挡墙的盒子有一半不到 %.2f 米厚：每秒十几帧时人一步就能迈过去" % deep)
    if room:
        drop, side, near, far = map(float, room.groups())
        wide = max(-frame[0], frame[3])
        need(-10 < drop < frame[1] and wide < side < wide + 6 and frame[2] - 6 < near < frame[2] and frame[5] < far < frame[5] + 6,
             "出界范围和挡墙的外框对不上：要包住整圈墙，最多多出 6 米（外框 x ±%.1f、z %.1f 到 %.1f）" % (wide, frame[2], frame[5]))
collision = python_code(ROOT / "tools/beast_hall_collision.py")
curb = re.search(r"^CURB = ([\d.]+)", collision, re.M)
need(curb and 0.5 <= float(curb.group(1)) <= 0.8 and "+ 0.8 + CURB" in collision, "挡人的盒子要高过抬脚的 0.25 米、低过离地 1 米的迷雾射线")
number = {name: float(value) for name, value in re.findall(r"^(WALL|BEHIND|THICK) = ([\d.]+)", collision, re.M)}
need(number.get("THICK", 0) >= 1.7 and number.get("WALL", 0) >= 2 and number.get("BEHIND", 0) >= 0.05, "挡墙要厚过低帧时的一步（每秒 5 帧 1.7 米），墙面要高过人、并且退到人贴不到的地方")
sheet_file = re.search(r'SheetFile = "(\w+)"', scenery)
need(sheet_file and "Solid(SheetFile, WallLayer)" in scenery and "('%s', c['sheet_v'], c['wall_t'])" % sheet_file.group(1).replace("Solid_", "") in pack, "盒子只到膝上，上半截要有整张墙面挡子弹和投掷物")

if errors:
    print("BeastHollowGuard: FAIL")
    for e in errors:
        print(" - " + e)
    sys.exit(1)
print("BeastHollowGuard: PASS（%d 份源码，%d 只展品）" % (len(files), len(looks.read(looks.RECORD))))
