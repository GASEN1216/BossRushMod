#!/usr/bin/env python3
"""
PackEntryGateGuard：创意工坊拆分版的「入口层」门控（阶段 2）。

拆分版里没生效的内容包，玩家不能有任何来路拿到它的内容。代码全在核心 DLL 里，所以门控落在
几个共享入口上，本守卫钉住这些入口（规则写在 docs/design/workshop-split/README.md §3.3–3.5）：

1. 货架：凡是构造 `new StockShopDatabase.ItemEntry` 的方法，都要调 `BossRushPacks.IsItemOn(...)`，
   或者走已含包门控的黑名单判断（`LootBlacklistRegistry.Contains` / `IsItemBlacklisted`）；
   只卖原版物品、核心物品或玩家自己寄存物品的方法登记在 SHOP_EXEMPT，写明理由。
2. 随机奖池：`LootBlacklistRegistry.Contains` 把来路包未生效的物品当黑名单。
3. 官方任务投影：`OfficialQuestProjection.Register` 先过 `PacksOn`，按任务号归属 / 客户端写的包 / 交付物来路判定。
4. ModConfig 选项：Config/ 下注册选项的反射调用（add*Method，订阅变更事件的 addDelegateMethod 除外）
   一律经 `BossRushPackOptions.Add`，它按键名查包、包没生效不注册。
5. 看的内容：百科页（WikiContentManager.LoadEntryContent）与成就（AchievementEntryUI 未解锁说明）
   缺包时照常显示，标「需要订阅」。
6. 各包的入口与交集：ENTRY_GATES 逐条钉住「哪个方法里必须有哪句包判定」（方法体内找，注释不算）。
   入口换了地方时同步改表，不要删条目了事。
7. 快速出发：每个目的地都写 Pack（空包按核心算，漏写就等于永远开放），Offered 先判包。
8. 收藏册「需要订阅」只写给真拿不到的系列：全图系列（CollectibleSeriesInfo 的 local = false 且会掉落）哪张图都能翻到，
   CollectionBookView.PackOfSeries 不得把它们归给某个包。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
sys.path.insert(0, str(ROOT / "tests"))
from compile_list import read_compile_sources  # noqa: E402
from cs_source_util import clean_source, _TOKEN  # noqa: E402

errors = []

# (文件, 方法名) → 理由。方法名取方法头里括号前的最后一个标识符。
SHOP_EXEMPT = {
    ("Achievement/AchievementMedalItem.cs", "TryInjectAchievementMedalIntoShop"): "成就勋章是核心物品",
    ("Integration/BossRushIntegrationRuntimeModule.cs", "TryInjectAdventureJournalIntoShop"): "冒险家日志是核心物品（百科入口）",
    ("Integration/BossRushIntegrationRuntimeModule_CodexBook.cs", "TryInjectCodexBookIntoShop"): "鸭皇图鉴是核心物品",
    ("Integration/BossRushIntegrationRuntimeModule_AmmoShop.cs", "EnsureAmmoShop_Utilities"): "只卖原版弹药",
    ("Integration/NPCs/Courier/StorageDepositLifecycle.cs", "RefreshShopEntries"): "列的是玩家自己寄存的物品",
}

GATE_TOKENS = ("BossRushPacks.IsItemOn(", "LootBlacklistRegistry.Contains(", "IsItemBlacklisted(")
CONTROL = {"if", "for", "foreach", "while", "switch", "try", "catch", "finally", "else", "using", "lock", "do",
           "checked", "unchecked", "fixed", "unsafe"}


def fail(message):
    errors.append(message)


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def mask_literals(code):
    out, last = [], 0
    for m in _TOKEN.finditer(code):
        if m.lastgroup in ("lc", "bc"):
            continue
        text = m.group(0)
        out.append(code[last:m.start()])
        out.append(text[0] + " " * max(0, len(text) - 2) + (text[-1] if len(text) > 1 else ""))
        last = m.end()
    out.append(code[last:])
    return "".join(out)


def brace_pairs(masked):
    pairs, stack = {}, []
    for m in re.finditer(r"[{}]", masked):
        if m.group(0) == "{":
            stack.append(m.start())
        elif stack:
            pairs[stack.pop()] = m.start()
    for opening in stack:
        pairs[opening] = len(masked) - 1
    return pairs


def header_before(masked, opening):
    i = opening - 1
    depth = 0
    while i >= 0:
        ch = masked[i]
        if ch == ")":
            depth += 1
        elif ch == "(":
            depth -= 1
        elif depth == 0 and ch in ";{}":
            break
        i -= 1
    return masked[i + 1:opening].strip()


def enclosing_method(masked, pairs, pos):
    """pos 所在的方法：从里往外找第一个「像方法头」的块（跳过控制语句、lambda、初始化器）。"""
    blocks = sorted((o for o, c in pairs.items() if o < pos <= c), reverse=True)
    for opening in blocks:
        header = header_before(masked, opening)
        if not header or "=>" in header or header.endswith("=") or header.endswith("new"):
            continue
        words = re.findall(r"[A-Za-z_]\w*", header)
        if not words or words[0] in CONTROL or (words[-1] in CONTROL and "(" not in header):
            continue
        if re.search(r"\b(class|struct|interface|namespace|enum)\b", header):
            return None, None
        m = re.search(r"([A-Za-z_]\w*)\s*(?:<[^()]*>)?\s*\(", header)
        name = m.group(1) if m else words[-1]
        if name in CONTROL:
            continue
        return name, masked[opening:pairs[opening] + 1]
    return None, None


def check_shops(sources):
    used_exempt = set()
    for rel in sources:
        if not rel.endswith(".cs") or rel.startswith("DebugAndTools/"):
            continue
        text = clean_source(read(rel))
        if "StockShopDatabase.ItemEntry" not in text:
            continue
        masked = mask_literals(text)
        pairs = brace_pairs(masked)
        for m in re.finditer(r"\bnew\s+StockShopDatabase\.ItemEntry\b", masked):
            name, body = enclosing_method(masked, pairs, m.start())
            if name is None:
                fail(rel + ": 找不到构造货架条目的方法，守卫要能定位到方法")
                continue
            key = (rel, name)
            if key in SHOP_EXEMPT:
                used_exempt.add(key)
                continue
            if not any(token in body for token in GATE_TOKENS):
                fail(rel + ": " + name + " 往货架上放物品前没有按包门控（调 BossRushPacks.IsItemOn(typeId)，"
                     "或在 SHOP_EXEMPT 登记理由）")
    for key in SHOP_EXEMPT:
        if key not in used_exempt:
            fail("SHOP_EXEMPT 里的 " + key[0] + " / " + key[1] + " 已经不构造货架条目了，删掉这条豁免")


def check_central_gates():
    loot = clean_source(read("Config/LootBlacklistRegistry.cs"))
    m = re.search(r"public static bool Contains\(int itemId\)\s*\{(.*?)\}", loot, re.S)
    if not m or "!BossRushPacks.IsItemOn(itemId)" not in m.group(1):
        fail("Config/LootBlacklistRegistry.cs: Contains 要把来路包未生效的物品当黑名单（|| !BossRushPacks.IsItemOn(itemId)）")
    quest = clean_source(read("Utilities/OfficialQuests/OfficialQuestProjection.cs"))
    m = re.search(r"internal void Register\(OfficialQuestBinding binding\)\s*\{(.*?)AppendSubmissionTasks\(binding\);", quest, re.S)
    if not m or "if (!PacksOn(binding))" not in m.group(1):
        fail("OfficialQuestProjection.Register: 登记前要先过 PacksOn(binding)")
    m = re.search(r"internal static bool PacksOn\(OfficialQuestBinding binding\)\s*\{(.*?)\n        \}", quest, re.S)
    body = m.group(1) if m else ""
    for token in ("BossRushPacks.IsSplitEdition", "BossRushPacks.AllOn(binding.Packs)",
                  "BossRushPacks.PackOfQuest(binding.QuestId)", "BossRushPacks.IsItemOn(binding.RequiredItemId)",
                  "BossRushPacks.IsItemOn(submission.TypeIds[j])"):
        if token not in body:
            fail("OfficialQuestProjection.PacksOn 缺判定: " + token)


def check_options():
    for path in sorted((ROOT / "Config").glob("*.cs")):
        code = clean_source(path.read_text(encoding="utf-8-sig"))
        for m in re.finditer(r"\b(add\w*Method)\.Invoke\(", code):
            if m.group(1) != "addDelegateMethod":
                fail("Config/" + path.name + ": " + m.group(1) + ".Invoke 要改成 BossRushPackOptions.Add(" + m.group(1) + ", ...)（按包注册选项）")
    gate = clean_source(read("Common/Packs/BossRushPackOptions.cs"))
    if "!BossRushPacks.IsOn(BossRushPacks.PackOfOption(args[1] as string))" not in gate:
        fail("Common/Packs/BossRushPackOptions.cs: Add 要按 args[1] 的键名查包，包没生效不注册")


# (文件, 方法名, 必须出现的判定, 为什么)
ENTRY_GATES = [
    ("Myriad/MyriadRuntimeModule.cs", None, "[BossRushPack(BossRushPackIds.Myriad)]", "万间纸门和场景只在订阅后加载"),
    ("Myriad/MyriadSession.cs", "CanEnter", "!BossRushPacks.IsOn(BossRushPackIds.Myriad)", "万间纸门和快速出发"),
    ("Integration/Myriad/MyriadPlans.cs", "Ready", "!BossRushPacks.IsItemOn(sheet)", "万间工作台配方不在缺包时解锁或产出"),
    ("Common/Packs/BossRushPacks.cs", "IsOn", "string.IsNullOrEmpty(packId)", "空包 id 按核心算（官方 Boss、核心物品没有归属行）"),
    ("Integration/NPCs/Common/NPCModuleRegistry.cs", "SpawnForCurrentScene", "BossRushPacks.IsOn(module.Pack)", "伙伴 NPC 按包刷出"),
    ("Integration/NPCs/Common/NPCModuleRegistry.cs", "ShouldSpawnAnyInScene", "BossRushPacks.IsOn(module.Pack)", "伙伴 NPC 按包刷出"),
    ("Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcRegistry.cs", "AllowsAutoSpawn", "BossRushPacks.PackOfDuckNpc(blueprint.id)", "常驻居民按包刷出"),
    ("Integration/NpcQuests/NpcQuestRuntimeModule.cs", "Enabled", "PacksOk(quest)", "NPC 委托逐条按交集判"),
    ("Integration/StormStory/StormStoryQuests.cs", "Build", "Packs = new[] { BossRushPackIds.Bestiary, QuestMapPacks[i] }", "岚潮主线每条要百兽志加对应的地图包"),
    ("Campaign/CampaignProgressService.cs", "IsUnlockedByPrerequisite", "CampaignContentCatalog.PackOfMode(previous.Mode)", "缺包的章节跳过、不挡后面"),
    ("Campaign/CampaignProgressService.cs", "GetActiveChapterId", "ChapterPackOn(record.chapterId)", "缺包的进行中章节不挡别的章"),
    ("Campaign/CampaignOfficialQuestClient.cs", "BuildBinding", "CampaignContentCatalog.PackOfMode(def.Mode)", "缺包的章节不登记"),
    ("Campaign/CampaignOfficialQuestClient.cs", "GuidePrerequisiteMet", "BossRushPacks.PackOfQuest(guide.QuestId)", "缺包的引导排到后面"),
    ("WavesArena/BossRushEntryFlow.cs", "DetermineBossRushEntryMode", "BossRushEntryPackGate.ChallengeOff(context)", "挑战模式缺包时一律按普通竞技场"),
    ("WavesArena/BossRushEntryPackGate.cs", "ChallengeOff", "if (BossRushPacks.IsOn(BossRushPackIds.Challenge)) return false;", "挑战模式缺包时一律按普通竞技场"),
    ("UIAndSigns/UIAndSigns.cs", "InjectIntoInteractableBaseGroup_UIAndSigns", "BossRushPacks.IsOn(BossRushPackIds.Arena)", "基地的竞技场入口"),
    ("UIAndSigns/UIAndSigns.cs", "TryInjectModeHEntryOption", "BossRushPacks.IsOn(BossRushPackIds.Challenge)", "百战留痕入口"),
    ("Integration/WishFountain/WishFountainInteractable.cs", "OnInteractCompleted", "BossRushPackNotices.BlockIfOff(BossRushPackIds.WishFountain)", "许愿台"),
    ("Integration/WishFountain/WishFountainRewardSelection.cs", "TryGiveWishRewardItem", "BossRushPacks.IsItemOn(typeId)", "许愿奖池按包过滤"),
    ("Integration/Items/ZombieTideInvitationUsage.cs", "OnUse", "BossRushPackNotices.BlockIfOff(BossRushPackIds.Zombie)", "手里的尸潮邀请函"),
    ("Integration/Tidegate/TidegateLetterUsage.cs", "OnUse", "BossRushPackNotices.BlockIfOff(BossRushPackIds.Tidegate)", "手里的潮闸镇来信"),
    ("Integration/DailyReport/DailyReportRuntimeModule_UI.cs", "OpenDailyReportUI", "BossRushPackNotices.BlockIfOff(BossRushPackIds.DailyReport)", "日报"),
    ("RaidTiers/RaidTierWritModal.cs", "Show", "BossRushPacks.IsOn(BossRushPackIds.RaidTiers)", "出击档位面板缺包时直接出发"),
    ("Config/Config.cs", "IsModeHConfiguredEnabled", "BossRushPacks.IsOn(BossRushPackIds.Challenge)", "开关读取口带包"),
    ("Config/ConfigAffixForge.cs", "IsAffixForgeConfiguredEnabled", "BossRushPacks.IsOn(BossRushPackIds.Companions)", "开关读取口带包"),
    ("Config/ConfigBackMountain.cs", "IsBackMountainConfiguredEnabled", "BossRushPacks.IsOn(BossRushPackIds.Campaign)", "开关读取口带包"),
    ("Config/ConfigCampaign.cs", "IsCampaignConfiguredEnabled", "BossRushPacks.IsOn(BossRushPackIds.Campaign)", "开关读取口带包"),
    ("Config/ConfigDailyReport.cs", "IsDailyReportConfiguredEnabled", "BossRushPacks.IsOn(BossRushPackIds.DailyReport)", "开关读取口带包"),
    ("Config/ConfigPetNest.cs", "IsPetNestConfiguredEnabled", "BossRushPacks.IsOn(BossRushPackIds.PetNest)", "开关读取口带包"),
    ("Config/ConfigRandomEvents.cs", "IsRandomEventsConfiguredEnabled", "BossRushPacks.IsOn(BossRushPackIds.Arena)", "开关读取口带包"),
    ("Integration/SandstormChampion/SandstormChampionPoolAdapter.cs", "Register", "BossRushPacks.IsOn(BossRushPackIds.Campaign)", "竞技场 × 征程：冠军之影"),
    ("Bestiary/BossEncounters/BestiaryBossEncounters.cs", "Tick", "BossRushPacks.IsOn(BossRushPackIds.Arena)", "百兽志 × 竞技场：地图版龙裔 / 龙皇 / 女巫"),
    ("Bestiary/Fishing/BestiaryMapChampion.cs", "CampaignBeaten", "BossRushPacks.IsOn(BossRushPackIds.Campaign)", "百兽志 × 征程：钓冠军之影"),
    ("ModeH/ModeHGroupBeasts.cs", "AppendTo", "BossRushPacks.IsOn(BossRushPackIds.Bestiary)", "挑战 × 百兽志：百战留痕的兽群"),
    ("Integration/BossRushIntegrationRuntimeModule_BirthdayCake.cs", "CheckAndGiveDecemberBirthdayCake", "BossRushPacks.IsOn(BossRushPackIds.Companions)", "生日活动归基地伙伴"),
    ("Integration/BossRushIntegrationRuntimeModule_BirthdayCake.cs", "BuildBirthdayParcel", "BossRushPacks.IsItemOn(keepsakeTypeId)", "年礼手稿要收藏册包"),
    ("PetNest/PetNestExpeditionService.cs", "PickDestination", "BossRushPacks.IsOn(BossRushPackIds.Moonwatch)", "遗种巢 × 望月川：河谷行程"),
    ("PetNest/PetNestExpeditionService.cs", "PickTrinket", "BossRushPacks.IsItemOn(material)", "遗种巢 × 百兽志：河谷带回的材料"),
    ("Moonwatch/MoonwatchMarket.cs", "PrepareMarket", "goods.RemoveAll(id => !BossRushPacks.IsItemOn(id))", "望月川集市上架按包"),
    ("Integration/Reforge/GoblinReforgeInteractable.cs", "EnsureGroupedInteractionOptions", "BossRushPacks.IsOn(BossRushPackIds.Companions)", "丧尸借来的哥布林只留货架"),
    ("Integration/NPCs/Nurse/NurseInteractable.cs", "EnsureGroupedInteractionOptions", "BossRushPacks.IsOn(BossRushPackIds.Companions)", "丧尸借来的羽织只留治疗"),
    ("Integration/Bonus/SetBonusBossDropHandler.cs", None, "BossRushPacks.IsItemOn(typeId)", "原版 Boss 套装掉落"),
    ("Integration/NewWeapons/Common/NewWeaponBossDropHandler.cs", None, "BossRushPacks.IsItemOn(weaponId)", "原版 Boss 新武器掉落"),
    ("Integration/Frostmourne/FrostmourneBootstrap.cs", None, "BossRushPacks.IsItemOn(FrostmourneIds.WeaponTypeId)", "原版 Boss 霜之哀伤掉落"),
    ("Integration/PhantomWitch/PhantomWitchScytheBootstrap.cs", None, "BossRushPacks.IsItemOn(PhantomWitchScytheIds.WeaponTypeId)", "原版 Boss 女巫镰刀掉落"),
    ("Integration/NewWeapons/Zheyue/ZheyueForge.cs", "RegisterHost", "BossRushPacks.IsItemOn(ZheyueConfig.TypeId)", "基地伙伴 × 百兽志：叮当打折月"),
    ("Integration/NewWeapons/StormArms/StormBell.cs", "Entry", "BossRushPacks.IsItemOn(BossRushItemIds.StormBell)", "召岚铃配方按包出现"),
    ("Integration/NewWeapons/StormArms/StormBell.cs", "Welcome", "BossRushPacks.IsOn(BossRushPackIds.Bestiary)", "手里的召岚铃（用掉就没，不能等到 OnUse 再拦）"),
    ("Integration/Codex/CodexBossCatalog.cs", "AddCustomEntries", "entry.Pack = BossRushPackIds.Arena", "图鉴：竞技场 Boss 标包"),
    ("Integration/Codex/CodexBossCatalog.cs", "AddZombieEntries", "entry.Pack = BossRushPackIds.Zombie", "图鉴：丧尸 Boss 标包"),
    ("Integration/Codex/CodexBossCatalog.cs", "AddMoonwatchRows", "Pack = BossRushPackIds.Moonwatch", "图鉴：望月川头目标包"),
    ("Integration/Codex/CodexBossCatalog.cs", "AddChampionWhenCampaignOff", "entry.Pack = BossRushPackIds.Campaign", "图鉴：征程包没生效时冠军之影补锁定卡"),
    ("Integration/Codex/CodexView_Grid.cs", None, "BossRushPackNotices.Requires(info.Pack)", "图鉴详情写要订阅哪个包"),
    ("Integration/Codex/CodexView_Bestiary.cs", "UpdateBestiaryProgress", "BossRushPackNotices.Requires(BossRushPackIds.Bestiary)", "图鉴百兽志页写要订阅"),
    ("Integration/Collectibles/CollectionBookView.cs", None, "BossRushPackNotices.Requires(seriesPack)", "收藏册系列写要订阅哪个包"),
]


def method_bodies(masked, name):
    """masked 源码里名为 name 的方法体（块体或表达式体），可能有多个重载。"""
    bodies = []
    for m in re.finditer(r"\b" + re.escape(name) + r"\s*\(", masked):
        depth, i = 0, m.end() - 1
        while i < len(masked):
            if masked[i] == "(":
                depth += 1
            elif masked[i] == ")":
                depth -= 1
                if depth == 0:
                    break
            i += 1
        rest = masked[i + 1:]
        stripped = rest.lstrip()
        if stripped.startswith("{"):
            start = i + 1 + (len(rest) - len(stripped))
            pairs = brace_pairs(masked[start:])
            bodies.append(masked[start:start + pairs.get(0, len(masked) - start) + 1])
        elif stripped.startswith("=>"):
            end = rest.find(";")
            bodies.append(rest[:end])
    return bodies


def check_entry_gates():
    for rel, method, token, why in ENTRY_GATES:
        path = ROOT / rel
        if not path.exists():
            fail(rel + " 不存在（" + why + "）：入口挪了地方就同步改 ENTRY_GATES")
            continue
        code = clean_source(read(rel))
        if method is None:
            if token not in code:
                fail(rel + " 缺包判定 " + token + "（" + why + "）")
            continue
        # 去注释、字符串里的内容抹成空格（字符串里的花括号不打乱配对）：判定写在方法体里才算
        bodies = method_bodies(mask_literals(code), method)
        if not bodies:
            fail(rel + ": 找不到方法 " + method + "（" + why + "）")
        elif not any(token in body for body in bodies):
            fail(rel + ": " + method + " 缺包判定 " + token + "（" + why + "）")


def check_myriad_items():
    # Enabled 是整图发布开关。分包开关只能挡住来路，不能让存档里的 42 件物品丢失。
    scene = mask_literals(read("Myriad/MyriadRaidScene.cs"))
    if not re.search(r"\bbool\s+Enabled\s*\{\s*get\s*\{\s*return\s+true\s*;\s*\}\s*\}", scene):
        fail("MyriadRaidScene.Enabled 不能跟随订阅变化，物品和收集品依赖它恢复")
    for rel in ("Integration/Myriad/MyriadEquipmentModels.cs", "Integration/Myriad/MyriadItems.cs"):
        source = mask_literals(read(rel))
        if re.search(r"\bBossRushPacks\s*\.\s*(?:IsItemOn|IsOn)\s*\(|\bMyriadRaidScene\s*\.", source):
            fail(rel + "：万间已获得物品及材质不随地图包开关")
    for rel, token in (
        ("Integration/BossRushDynamicItemRegistry.cs", "FallbackLoader = MyriadItems.EnsureRuntimeRegistration"),
        ("Integration/Items/ItemContentRegistry.cs", "MyriadItems.RegisterConfigurators()"),
        ("Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs", "MyriadItems.InjectLocalization()"),
        ("Integration/BossRushIntegrationRuntimeModule.cs", "MyriadItemRuntime.Subscribe()"),
    ):
        source = mask_literals(read(rel))
        pos = source.find(token)
        if pos < 0:
            fail(rel + "：缺少万间物品接线 " + token)
            continue
        heads = [header_before(source, start) for start, end in brace_pairs(source).items() if start < pos < end]
        heads.append(source[source.rfind("\n", 0, pos) + 1:pos])
        if any("BossRushPacks." in header for header in heads):
            fail(rel + "：不能按包拦截旧物品 " + token)


def check_map_travel():
    code = clean_source(read("ModMapTravel/ModMapTravelCatalog.cs"))
    made = len(re.findall(r"\bnew\s+ModMapTravelDestination\b", code))
    tagged = len(re.findall(r"\bPack\s*=\s*BossRushPackIds\.\w+", code))
    if made == 0 or made != tagged:
        fail("ModMapTravelCatalog: " + str(made) + " 个快速出发目的地只有 " + str(tagged) + " 个写了 Pack（漏写的目的地拆分版永远开放）")
    bodies = method_bodies(mask_literals(code), "Offered")
    if not bodies or "!BossRushPacks.IsOn(d.Pack)" not in bodies[0]:
        fail("ModMapTravelCatalog.Offered 要先判目的地的包（!BossRushPacks.IsOn(d.Pack)）")


def check_collection_series():
    catalog = clean_source(read("Integration/Collectibles/CollectibleCatalog.cs"))
    rows = re.findall(r'new CollectibleSeriesInfo\(CollectibleSeries\.(\w+),\s*"[^"]*",\s*"[^"]*",\s*(true|false),\s*(?:true|false)(?:,\s*(true|false))?\)', catalog)
    if not rows:
        fail("CollectibleCatalog.SeriesTable 没解析到系列")
    view = clean_source(read("Integration/Collectibles/CollectionBookView.cs"))
    m = re.search(r"string PackOfSeries\(CollectibleSeries series\)\s*\{(.*?)\n        \}", view, re.S)
    body = m.group(1) if m else ""
    if not m:
        fail("CollectionBookView.PackOfSeries 不见了")
    owners = {}
    for cases, pack in re.findall(r"((?:case CollectibleSeries\.\w+:\s*)+)return BossRushPackIds\.(\w+);", body):
        for name in re.findall(r"CollectibleSeries\.(\w+)", cases):
            owners[name] = pack
    for name, local, droppable in rows:
        if local == "false" and droppable != "false" and owners.get(name, "Core") != "Core":
            fail("CollectionBookView.PackOfSeries: " + name + " 是全图系列，没订 " + owners[name] + " 也能翻到，不能提示要订阅")


def check_view_labels():
    wiki = clean_source(read("Integration/WikiContentManager.cs"))
    m = re.search(r"public string LoadEntryContent\(string entryId\)\s*\{(.*?)\n        \}", wiki, re.S)
    body = m.group(1) if m else ""
    for token in ("BossRushPacks.PackOfWikiEntry(entryId)", "BossRushPackNotices.WikiBanner("):
        if token not in body:
            fail("WikiContentManager.LoadEntryContent 缺包时页顶要标订阅提示: " + token)
    ach = clean_source(read("Achievement/AchievementEntryUI.cs"))
    m = re.search(r"case AchievementEntryState\.Locked:(.*?)break;", ach, re.S)
    if not m or "LockedDescription(isChinese)" not in m.group(1):
        fail("AchievementEntryUI: 未解锁成就的说明要走 LockedDescription（缺包时写要订阅哪个包）")
    if "BossRushPacks.PackOfAchievement(achievement.id)" not in ach:
        fail("AchievementEntryUI.LockedDescription 要按 PackOfAchievement 判包")


def main():
    sources = read_compile_sources()
    check_shops(sources)
    check_central_gates()
    check_options()
    check_view_labels()
    check_entry_gates()
    check_map_travel()
    check_myriad_items()
    check_collection_series()
    if errors:
        print("PackEntryGateGuard FAIL（" + str(len(errors)) + " 处）")
        for e in errors:
            print("  - " + e)
        return 1
    print("PackEntryGateGuard PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
