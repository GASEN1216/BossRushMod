"""NpcQuestCatalogGuard：NPC 委托表与存档位的结构不变式。

不变式（表在 Integration/NpcQuests/NpcQuestCatalog.cs，存档在 NpcQuestPersistence.cs）：
1. 蓝图表按 TypeID 连续排列：第 i 条（B(...) 的出现顺序）的号 = FirstBlueprintTypeId + i，
   最后一条就是 LastBlueprintTypeId；NpcQuestCatalog.Blueprint(typeId) 按下标取，顺序错了会把配方配到别的蓝图上。
2. 录入位（recorded）是一个 int 的 0–30 位：蓝图最多 31 张。第 32 张的 1 << 31 是负数，读档校验会把整槽判坏。
   存档校验的上限必须用 long 算（1L << Blueprints.Length），int 移 31 位溢出会拒读所有存档。
3. 任务号 = 590224 + 全局序号，只能往表尾加：Add(...) 的条数不超过 owner 授权的 590224–590299（76 条）；
   每串的交付位按串内下标存（Done 的 int 位），一串最多 31 条。
4. RewardItemIds 只能是本表蓝图。一次性实物走独立 GiftTypeId，不能补寄或录入。
5. 每串一个给予者号与中英名字：GiverIds、NpcZh、NpcEn 的长度都等于 ChainCount；给予者号落在 5900–5949 且不重复。
6. 台账同步：AGENTS.md §10「现用 590224–590xxx」的末号等于表里最后一条任务号。
7. 望月川和万间独立追加。任务号、给予者、同一人的接取次序和场景门控按本图检查。
"""

from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))

from cs_source_util import clean_source  # noqa: E402

CATALOG = ROOT / "Integration/NpcQuests/NpcQuestCatalog.cs"
PERSISTENCE = ROOT / "Integration/NpcQuests/NpcQuestPersistence.cs"
ITEM_IDS = ROOT / "Config/ConfigItemIds.cs"
AGENTS = ROOT / "AGENTS.md"
FIRST_QUEST = 590224
LAST_AUTHORIZED_QUEST = 590299
NAME = "NpcQuestCatalogGuard"


def fail(message):
    print(NAME + ": FAIL - " + message)
    return 1


def item_ids():
    ids = {}
    for m in re.finditer(r"public const int (\w+) = (\d+);", clean_source(ITEM_IDS.read_text(encoding="utf-8"))):
        ids[m.group(1)] = int(m.group(2))
    return ids


def section(src, start, end):
    i = src.index(start)
    j = src.index(end, i)
    return src[i:j]


def main():
    src = clean_source(CATALOG.read_text(encoding="utf-8"))
    ids = item_ids()

    first = re.search(r"FirstBlueprintTypeId = BossRushItemIds\.(\w+);", src)
    last = re.search(r"LastBlueprintTypeId = BossRushItemIds\.(\w+);", src)
    if not first or not last:
        return fail("找不到 FirstBlueprintTypeId / LastBlueprintTypeId")
    first_id, last_id = ids[first.group(1)], ids[last.group(1)]

    blueprints = section(src, "private static NpcBlueprintDef[] BuildBlueprints()", "private static NpcBlueprintDef B(")
    order = re.findall(r"\bB\(BossRushItemIds\.(\w+),", blueprints)
    if not order:
        return fail("蓝图表是空的或写法变了（B(BossRushItemIds.X, ...)）")
    for i, name in enumerate(order):
        if name not in ids:
            return fail("蓝图常量不在 ConfigItemIds.cs：" + name)
        if ids[name] != first_id + i:
            return fail("蓝图表第 %d 条 %s=%d，应为 %d（表要按 TypeID 连续排列）" % (i, name, ids[name], first_id + i))
    if first_id + len(order) - 1 != last_id:
        return fail("LastBlueprintTypeId=%d，表里最后一条是 %d" % (last_id, first_id + len(order) - 1))
    if len(order) > 31:
        return fail("蓝图 %d 张，录入位只有一个 int 的 0–30 位（最多 31 张），先给存档加第二个字" % len(order))
    blueprint_ids = set(ids[n] for n in order)

    persistence = clean_source(PERSISTENCE.read_text(encoding="utf-8"))
    if "(1L << NpcQuestCatalog.Blueprints.Length)" not in persistence:
        return fail("NpcQuestPersistence 的 recorded 上限要用 long 算：(1L << NpcQuestCatalog.Blueprints.Length)")
    if re.search(r"[^L]\(1 << NpcQuestCatalog\.Blueprints\.Length\)", persistence):
        return fail("NpcQuestPersistence 里还有 int 的 (1 << Blueprints.Length)，31 张时溢出")

    quests = section(src, "private static NpcQuestDef[] BuildQuests()", "private static int[] Submit(")
    calls = list(re.finditer(r"\bAdd\(list, (\w+), ", quests))
    if not calls:
        return fail("任务表是空的或写法变了（Add(list, 串, ...)）")
    last_quest = FIRST_QUEST + len(calls) - 1
    if last_quest > LAST_AUTHORIZED_QUEST:
        return fail("任务号到 %d，超出 owner 授权的 590224–590299" % last_quest)
    per_chain = {}
    for c in calls:
        per_chain[c.group(1)] = per_chain.get(c.group(1), 0) + 1
    for chain, n in per_chain.items():
        if n > 31:
            return fail("串 %s 有 %d 条，交付位只有 31 位" % (chain, n))

    for i, c in enumerate(calls):
        body = quests[c.start(): calls[i + 1].start() if i + 1 < len(calls) else len(quests)]
        for group in re.findall(r"new\[\] \{([^}]*)\}", body):
            for name in re.findall(r"BossRushItemIds\.(\w+)", group):
                if ids.get(name) not in blueprint_ids:
                    return fail("任务 %d 的奖励 %s 不是本表的蓝图" % (FIRST_QUEST + i, name))

    # 实物奖励绝不能进入蓝图补寄。还要锁定三个剧情事实和授权编号的对应关系。
    for offset, fact in enumerate(("MoonwatchGauge", "MoonwatchLever", "MoonwatchOutlet")):
        i = 590263 + offset - FIRST_QUEST
        if i >= len(calls) or calls[i].group(1) != "Zhabo":
            return fail("上游来水的任务编号或给予者改变")
        body = quests[calls[i].start(): calls[i + 1].start() if i + 1 < len(calls) else len(quests)]
        if "NpcQuestFact." + fact + ", 1)" not in body:
            return fail("上游来水进度事实错位：" + fact)
        if (".GiftTypeId =" in body) != (offset == 2):
            return fail("上游来水的实物只在冲淤交付时发放")
    if "outlet.GiftTypeId = BossRushItemIds.MoonwatchPressureLance;" not in quests:
        return fail("冲淤谢礼不是泄压水枪")
    runtime = (CATALOG.parent / "NpcQuestRuntimeModule.cs").read_text(encoding="utf-8-sig")
    if "new OfficialQuestItemStack(q.GiftTypeId, 1)" not in runtime or "quest.GiftTypeId" in runtime:
        return fail("实物奖励要由官方任务发一份，不得在蓝图补寄遍历中使用")

    chain_count = re.search(r"internal const int ChainCount = (\d+);", src)
    givers = re.search(r"GiverIds = \{([^}]*)\};", src)
    zh = re.search(r"NpcZh = \{([^}]*)\};", src)
    en = re.search(r"NpcEn = \{([^}]*)\};", src)
    if not (chain_count and givers and zh and en):
        return fail("找不到 ChainCount / GiverIds / NpcZh / NpcEn")
    n = int(chain_count.group(1))
    giver_ids = [int(x) for x in re.findall(r"\d+", givers.group(1))]
    if len(giver_ids) != n or len(re.findall(r'"[^"]*"', zh.group(1))) != n or len(re.findall(r'"[^"]*"', en.group(1))) != n:
        return fail("GiverIds / NpcZh / NpcEn 的长度要都等于 ChainCount=%d" % n)
    if len(set(giver_ids)) != n or any(g < 5900 or g > 5949 for g in giver_ids):
        return fail("给予者号要在 5900–5949 且不重复：%s" % giver_ids)

    side = clean_source((ROOT / "Moonwatch/MoonwatchContracts.cs").read_text(encoding="utf-8-sig"))
    side_ids = re.findall(r"Side\(entries, (\d+), (\d+), ", side)
    owners = [0, 1, 1, 2, 2, 3, 4, 5, 5, 6, 6, 7, 8, 9, 10, 10, 11, 3, 0, 8]
    if side_ids != [(str(590300+i), str(who)) for i, who in enumerate(owners)]:
        return fail("外区 590300–590319 必须依次保留原给予者及串内下标")
    if n != 33 or giver_ids[11:23] != list(range(5920, 5932)) or "FirstMoonwatchChain = 11;" not in src:
        return fail("外区给予者必须追加在原 11 串之后")
    if "MoonwatchContracts.Append(list);" not in quests or "MoonwatchSide + (id - Start)" not in side:
        return fail("外区支线没有接到原委托表和独立事实段")
    if "RewardItemIds" in side or "Side(entries, 590312, 8, BossRushItemIds.MwSouvenirMagnet," not in side:
        return fail("外区任务不能混入蓝图，盖章奖励应当是夜游冰箱贴")
    if "if (quest.Chain >= NpcQuestCatalog.FirstMoonwatchChain) return MoonwatchRaidScene.Enabled;" not in runtime:
        return fail("正式构建不能注册未发布的外区支线")
    if "if (q.Chain >= NpcQuestCatalog.FirstMoonwatchChain && !GateOpen(q.Chain)) return false;" not in runtime:
        return fail("外区任务只在地图里交付")
    if "MoonwatchRaidScene.Enabled && MoonwatchRaidScene.IsActiveScene" not in runtime:
        return fail("外区委托缺场景检查")
    if giver_ids[23:] != list(range(5932, 5942)) or "FirstMyriadChain = 23;" not in src:
        return fail("万间 10 位住客必须追加为第 23–32 串，给予者 5932–5941")
    myriad = clean_source((ROOT / "Myriad/MyriadContracts.cs").read_text(encoding="utf-8-sig"))
    commissions = re.findall(r"\bnew\s+MyriadCommission\s*\(\s*(\d+)\s*,\s*(\d+)\s*,", myriad)
    residents = [5, 2, 0, 4, 8, 7, 3, 6, 1, 2, 9, 0, 5, 6]
    if commissions != [(str(590400+i), str(who)) for i, who in enumerate(residents)]:
        return fail("万间 590400–590413 的编号、给予者或顺序偏离已批支线表")
    if "MyriadContracts.Append(list);" not in quests or "NpcQuestFact.MyriadSide +" not in myriad:
        return fail("万间缺少任务表接入或独立事实段")
    if "RewardItemIds" in myriad or "GiftTypeId = row.Item" not in myriad:
        return fail("万间实物只发一次，不能占用常驻 31 张蓝图的录入位")
    if "int MyriadGoals;" not in persistence or 'w.Int("myriadGoals",' not in persistence:
        return fail("万间任务达标待交没有独立记录")
    gate = "if (quest.Chain >= NpcQuestCatalog.FirstMyriadChain) return MyriadRaidScene.Enabled;"
    if gate not in runtime or runtime.index(gate) > runtime.index("if (quest.Chain >= NpcQuestCatalog.FirstMoonwatchChain)"):
        return fail("万间支线不能随望月川启用")
    if "MyriadRaidScene.Enabled && MyriadRaidScene.IsActiveScene" not in runtime or "BossRushPackIds.Myriad" not in runtime:
        return fail("万间委托缺场景或分包检查")
    # 兽栏是 590304 的目标。普通访客可能是人形，笼舍只允许普通动物。
    import json
    pens = clean_source((ROOT / "Moonwatch/MoonwatchVisitors.cs").read_text(encoding="utf-8-sig"))
    candidates = re.findall(r'case "([^"]+)"', section(pens, "internal static bool PenFamily", "internal bool ReleasePen"))
    book = json.loads((ROOT / "Assets/Data/Bestiary.json").read_text(encoding="utf-8-sig"))
    tiers = {b["id"]: b["tier"] for b in book["biomes"]}
    animals = {f["id"]: f for f in book["families"]}
    if not candidates or any(k not in animals or animals[k]["slot"] != "common" or
                             not all(b.startswith("EnemyPreset_Animal_") for b in animals[k]["bases"]) for k in candidates):
        return fail("林场兽栏必须使用已登记的普通动物家族")
    if {tiers[animals[k]["biome"]] > 3 for k in candidates} != {False, True}:
        return fail("普通栏和高档栏都要有候选")
    if "captive.Weight = 0;" not in pens or "families[i].Weight > 0" not in pens:
        return fail("候补兽不能混进当天访客和过坝池")
    agents = AGENTS.read_text(encoding="utf-8")
    if "590400–590449（现用 590400–590413" not in agents:
        return fail("万间授权和在用段与表不一致")
    if "590300–590349（现用 590300–590319" not in agents:
        return fail("外区授权和在用段与表不一致")
    m = re.search(r"现用 590224–(\d+)", agents)
    if not m:
        return fail("AGENTS.md §10 找不到「现用 590224–590xxx」")
    if int(m.group(1)) != last_quest:
        return fail("AGENTS.md §10 写现用到 %s，表里最后一条是 %d" % (m.group(1), last_quest))

    print(NAME + ": PASS（蓝图 %d 张 %d–%d，常驻任务 %d 条到 %d，望月川 20 条、万间 14 条，合计 %d 串）" % (len(order), first_id, last_id, len(calls), last_quest, n))
    return 0


if __name__ == "__main__":
    sys.exit(main())
