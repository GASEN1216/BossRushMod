"""BestiaryItemsGuard: 鸭科夫百兽志 P3 物品的接线、表结构与迁移后的单一事实源（2026-12-01，计划 6.4 / 13.2 P3）。

BestiaryItemIdsGuard 核号段本身；本守卫核 225 件「接得上」与配方 / 套装两张注册表迁移后不留第二份：

1. 编译清单：P3 的 11 个生产文件都在；夹具 tests/fixtures/BestiaryItems 登记在回归入口，工程整份编译六个纯文件与配方注册表。
2. TypeID ↔ 常量一一对应：文本表 = 件数 × 4、图标名表 = 件数，图标名唯一；动态注册计划、ItemFactory 配置器、本地化注入
   都按 BestiaryItemIds.First..Last / Count 整段循环（不写字面量、不漏号），Configure 写 DisplayNameRaw = NameKey、
   挂 Special（全部）、NotSellable（蓝图与冠菌蚓）、Bait（冠菌蚓）。
3. 纯文件不引用 Unity / 游戏程序集（夹具才能整份编译）：BestiaryItemIds、BestiaryItemCatalog(Text)、BestiaryDropRules、
   BestiaryRecipeRules、GearSetRegistry。
4. 配方表结构：TotalRecipes 101、头 / 甲 / 武器材料数 = 名册 3.3、岚染版 10 / 12 / 2、群系消耗品出 2；装备配方进表前要模型
   （IsGearModelReady），没模型不进表；配方 id 前缀 BossRush_Bestiary_，祝融号不在这个前缀下。
4b. 装备模型包 bestiary_gear（2026-12-01）：本体 27 个键 = 导入脚本 tools/bestiary_gear_import.py 的 27 件（头 / 甲 / 远程 / 草叉
   各归各表）；ModelBaseName = "Bestiary" + 本体键 + _Helmet / _Armor / _Melee / _Gun，岚染版取本体；ConfigureGear 头甲走
   TryBindLoadedEquipmentModel、草叉走 TryBindLoadedMeleeModel、枪走 TryBindLoadedGunModel（强制换掉克隆源的官方图形）；
   注册计划先载 GearBundleName；包登记在发布清单、物品包清单（27 个 _Model 加弹弓 BestiarySlingshot_Gun_Model、无 Item；弹弓 2026-12-02 进包，导入脚本 SLINGS 表只有它）；
   头盔校准表恰好 10 条 bestiary_gear（含月岚盔）；岚潮六件（StormArmsConfig.Pieces 带 Model 的）与它们同包。
5. 迁移后不留第二份：
   - 配方：官方配方表的 list 字段只有 CraftingRecipeRegistry 反射（编译清单里别处不许 AccessTools.Field(typeof(CraftingFormulaCollection)）。
   - 冰霜 / 雷霆：SetBonusManager 不再有 FROST_/THUNDER_*_TYPE_ID 常量，成套只经 GearSetRegistry.IsWorn；GearSetRegistry 的号取
     FrostThunderSetConfig 常量，不写字面量。
   - 龙裔 / 龙皇：成套只经 GearSetRegistry.IsWorn 按 TypeID 认，编号取 DragonDescendantConfig / DragonKingConfig 常量。GearSetRegistry 与
     DragonSetBonus.CheckDragonSetStatus 都不碰显示名：2026-12-09 改名后，按名字认的龙皇套穿齐也不激活（2026-12-24 修）。
6. 运行时接线：官方 OnDead 前缀委托给本趟死亡结算（代刷的经 IsBrood 挡掉、
   爆头经机制库同一条 IsHeadshotKill 判据给）、每秒 BestiaryRecipes.Tick、
   owner 销毁两处 ResetStaticCaches、本地化注入、ItemContentRegistry 注册配置器、SetBonusManager 刷新 / 清百兽志套装效果。
   BestiaryItemFacts 是 P1 存档门面 BestiaryLedger 的读写口（2026-12-01 合并 P1 后）：没有委托钩子与静态字段，
   写经 MarkMaterialSeen / MarkBlueprintRecorded，岚潮读 StormSurgeState.AfterFlip（开图快照），不原地改缓存的集合。
7. 夹具替身与生产逐字一致：祝融配方号、日志前缀、两句缺字段告警、百兽志日志前缀、冰霜雷霆与龙裔龙皇八个号。
"""

from pathlib import Path
import json
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources  # noqa: E402

B = "Integration/Bestiary/"
P3_FILES = [
    B + "BestiaryItemCatalog.cs", B + "BestiaryItemCatalogText.cs", B + "BestiaryItems.cs", B + "BestiaryItemFacts.cs",
    B + "BestiaryDropRules.cs", B + "BestiaryDrops.cs", B + "CraftingRecipeRegistry.cs", B + "BestiaryRecipes.cs",
    B + "BestiaryRecipeRules.cs", B + "GearSetRegistry.cs", B + "BestiaryGearSetEffects.cs",
]
PURE_FILES = [B + "BestiaryItemIds.cs", B + "BestiaryItemCatalog.cs", B + "BestiaryItemCatalogText.cs",
              B + "BestiaryDropRules.cs", B + "BestiaryRecipeRules.cs", B + "GearSetRegistry.cs"]
FIXTURE = "tests/fixtures/BestiaryItems/"
FIXTURE_SOURCES = PURE_FILES + [B + "CraftingRecipeRegistry.cs"]
FORBIDDEN_USINGS = ("UnityEngine", "Duckov", "ItemStatsSystem", "HarmonyLib", "Cysharp", "SodaCraft")

errors = []


def err(msg):
    errors.append(msg)


def read(rel):
    p = ROOT / rel
    if not p.exists():
        err("缺文件 " + rel)
        return ""
    return p.read_text(encoding="utf-8-sig")


def compact(text):
    return re.sub(r"\s+", "", text)


def body_of(src, signature):
    """返回 signature 之后第一对花括号里的内容（按括号配对，源码已剥注释）。"""
    at = src.find(signature)
    if at < 0:
        return None
    start = src.find("{", at)
    if start < 0:
        return None
    depth = 0
    for i in range(start, len(src)):
        if src[i] == "{":
            depth += 1
        elif src[i] == "}":
            depth -= 1
            if depth == 0:
                return src[start + 1:i]
    return None


def need_body(rel, src, signature):
    b = body_of(src, signature)
    if b is None:
        err("%s 找不到 %s" % (rel, signature))
        return ""
    return compact(b)


def string_literal(src, pattern, label):
    m = re.search(pattern, src)
    if not m:
        err("找不到 " + label)
        return None
    return m.group(1)


def int_const(src, name):
    m = re.search(r"\bconst\s+int\s+(?:[A-Za-z_]\w*\s*=\s*[^,;]+,\s*)*" + name + r"\s*=\s*(\d+)\s*[,;]", src)
    return int(m.group(1)) if m else None


def count_strings(src, name):
    m = re.search(r"\bstring\[\]\s+" + name + r"\s*=\s*\{(.*?)\};", src, re.S)
    if not m:
        err("找不到字符串表 " + name)
        return None
    return re.findall(r'"((?:[^"\\]|\\.)*)"', m.group(1))


def main():
    # 1. 编译清单与夹具登记
    listed = {s.replace("\\", "/") for s in read_compile_sources(ROOT / "compile_official.bat")}
    for rel in P3_FILES:
        if rel not in listed:
            err("编译清单缺 " + rel)
    runner = read("tools/run_runtime_regressions.py")
    if '"BestiaryItems": "BestiaryItems.csproj"' not in runner:
        err("回归入口 PROJECT_FIXTURES 没登记 BestiaryItems 夹具")
    csproj = read(FIXTURE + "BestiaryItems.csproj")
    for rel in FIXTURE_SOURCES:
        if '<Compile Include="../../../' + rel + '" />' not in csproj:
            err("夹具工程没整份编译 " + rel)

    # 2. 号段与表一一对应
    ids = clean_source(read(B + "BestiaryItemIds.cs"))
    counts = [int_const(ids, n + "Count") for n in ("Material", "Consumable", "Equipment", "Blueprint", "Banner", "Critter")]
    if any(c is None for c in counts):
        err("BestiaryItemIds 的六个类别件数解析不到")
        total = 0
    else:
        total = sum(counts)
    text_src = read(B + "BestiaryItemCatalogText.cs")
    texts = count_strings(text_src, "Texts")
    icons = count_strings(text_src, "IconNames")
    if texts is not None and len(texts) != total * 4:
        err("文本表 %d 条，应为件数 %d × 4" % (len(texts), total))
    if texts is not None and any(t == "" or t.startswith("BossRush_") for t in texts):
        err("文本表里有空串或原始键")
    if icons is not None:
        if len(icons) != total:
            err("图标名表 %d 个，应为件数 %d" % (len(icons), total))
        if len(set(icons)) != len(icons):
            err("图标名有重复")
        bad = [i for i in icons if not re.fullmatch(r"bestiary_[a-z0-9_]+", i)]
        if bad:
            err("图标名要 bestiary_ 前缀小写：%s" % bad[:5])

    items_rel = B + "BestiaryItems.cs"
    items = clean_source(read(items_rel))
    reg = need_body(items_rel, items, "internal static void RegisterConfigurators()")
    if "for(intid=BestiaryItemIds.First;id<=BestiaryItemIds.Last;id++)" not in reg or "ItemFactory.RegisterConfigurator(typeId," not in reg:
        err("RegisterConfigurators 要按 First..Last 整段登记 ItemFactory 配置器")
    loc = need_body(items_rel, items, "internal static void InjectLocalization()")
    if "for(intid=BestiaryItemIds.First;id<=BestiaryItemIds.Last;id++)" not in loc or '+"_Desc"' not in loc:
        err("InjectLocalization 要按 First..Last 整段注入名字与 _Desc 说明")
    configure = need_body(items_rel, items, "internal static void Configure(int typeId, Item item)")
    for token, why in (("item.DisplayNameRaw=BestiaryItemIds.NameKey(typeId);", "DisplayNameRaw = NameKey"),
                       ('EquipmentHelper.AddTagToItem(item,"Special");', "全部挂 Special"),
                       ('if(BestiaryItemCatalog.IsNotSellable(typeId))EquipmentHelper.AddTagToItem(item,"NotSellable");', "蓝图与冠菌蚓挂 NotSellable"),
                       ('if(typeId==BestiaryItemIds.CrowncapWorm)EquipmentHelper.AddTagToItem(item,"Bait");', "冠菌蚓挂 Bait")):
        if token not in configure:
            err("Configure 缺：" + why)
    if "RuntimeItemFallback.Ensure(" not in compact(items):
        err("EnsureRuntimeRegistration 要走 RuntimeItemFallback.Ensure（统一入口，不自建注册）")

    dyn_rel = "Integration/BossRushDynamicItemRegistry.cs"
    dyn = clean_source(read(dyn_rel))
    if "returnBestiaryItems.EnsureRuntimeRegistration(typeId);}},BestiaryTypeIds());" not in compact(dyn):
        err("动态物品注册计划要有一条 BestiaryItems.EnsureRuntimeRegistration + BestiaryTypeIds()")
    ids_body = need_body(dyn_rel, dyn, "private static int[] BestiaryTypeIds()")
    if "newint[BestiaryItemIds.Count]" not in ids_body or "BestiaryItemIds.First+i" not in ids_body:
        err("BestiaryTypeIds 要按 First + i 覆盖 Count 件")

    # 3. 纯文件
    for rel in PURE_FILES:
        src = read(rel)
        for ns in re.findall(r"^\s*using\s+([\w.]+)\s*;", src, re.M):
            if ns.split(".")[0] in FORBIDDEN_USINGS:
                err("%s 是纯规则文件，不能 using %s（夹具要整份编译它）" % (rel, ns))

    # 4. 配方表结构
    rules_rel = B + "BestiaryRecipeRules.cs"
    rules = clean_source(read(rules_rel))
    if int_const(rules, "TotalRecipes") != 101:
        err("TotalRecipes 应为 101（名册 3.3）")
    if int_const(rules, "BiomeConsumableYield") != 2:
        err("群系消耗品一次出 2（名册 2.2）")
    # 装备按群系档位取价（2026-12-09 低档打折）：下标是档位 1–5，4–5 档维持名册 3.3 原价。
    for name, want in (("HeadCostByTier", "{null,new[]{5,2,1,1},new[]{7,4,1,1},new[]{10,5,1,1},new[]{12,6,1,1},new[]{12,6,1,1}}"),
                       ("ArmorCostByTier", "{null,new[]{6,3,1,1},new[]{10,5,1,1},new[]{13,6,2,1},new[]{16,8,2,1},new[]{16,8,2,1}}"),
                       ("WeaponCostByTier", "{null,new[]{8,4,1,2},new[]{12,6,2,2},new[]{16,8,2,2},new[]{20,10,3,2},new[]{20,10,3,2}}")):
        m = re.search(r"int\[\]\[\]\s+" + name + r"\s*=\s*(\{.*?\});", rules, re.S)
        if not m or compact(m.group(1)) != want:
            err("%s 应为 %s（名册 3.3，12-09 按档位修订）" % (name, want))
    if "return table[BestiaryItemCatalog.BiomeTier[biome]];" not in rules or "int[] c = GearCost(b, slot);" not in rules:
        err("装备配方要按群系档位（BestiaryItemCatalog.BiomeTier）查 GearCost")
    for name, want in (("StormCrystalCost", 10), ("StormMaterialCost", 12), ("StormCoreCost", 2)):
        if int_const(rules, name) != want:
            err("%s 应为 %d（名册 3.3 岚染版）" % (name, want))
    recipes_rel = B + "BestiaryRecipes.cs"
    recipes = clean_source(read(recipes_rel))
    entries = need_body(recipes_rel, recipes, "internal static List<CraftingRecipe> Entries()")
    readiness = ("IsAvailable=delegate{returnBestiaryItemFacts.Available"
                 "&&(!spec.NeedsGearModel||BestiaryItems.IsGearModelReady(spec.ResultTypeId))"
                 "&&BossRushDynamicItemRegistry.EnsureRegistered(spec.ResultTypeId);}")
    if readiness not in entries:
        err("配方进表前要档可用、装备模型就绪、产物可实例化，避免扣料后造不出")
    blueprint_submit = need_body(recipes_rel, recipes, "private static bool TryRegisterBlueprint(")
    check = "if(!BlueprintRecipesReady(typeId)||!BestiaryItemFacts.TryRecordBlueprint(typeId))returnfalse;"
    if check not in blueprint_submit or blueprint_submit.index(check) > blueprint_submit.find("submitSlot.Unplug();"):
        err("蓝图先核三条配方齐全且记住录入，再收原件")
    ready = need_body(recipes_rel, recipes, "private static bool BlueprintRecipesReady(")
    for token in ("slot=BestiaryItemIds.GearHead;slot<=BestiaryItemIds.GearWeapon;",
                  "if(entry==null||!entry.IsAvailable())returnfalse;", "CraftingRecipeRegistry.EnsureInjected(id);",
                  "if(!CraftingFormulaCollection.TryGetFormula(id,outformula)||formula.result.id!=gearTypeId)returnfalse;"):
        if token not in ready:
            err("蓝图须核同群系同版本的头、甲、武器全部进入官方表：" + token)
    if "entry.BlueprintTypeId=blueprint;" not in entries or "GearSlotOf(spec.ResultTypeId)==BestiaryItemIds.GearHead" not in entries:
        err("一张蓝图的登记事务只挂在头那一条")
    if "Specs" in recipes.replace("BestiaryRecipeRules.Specs", ""):
        err("BestiaryRecipes 不能再有自己的配方表（只读 BestiaryRecipeRules.Specs）")
    zhurong_rel = "Integration/NewWeapons/Zhurong/ZhurongBlueprint.cs"
    zhurong = clean_source(read(zhurong_rel))
    zid = string_literal(zhurong, r'internal\s+const\s+string\s+FormulaId\s*=\s*"([^"]+)"', "ZhurongBlueprint.FormulaId")
    if zid is not None and zid.startswith("BossRush_Bestiary_"):
        err("祝融配方号不能落在百兽志前缀下")
    if 'BestiaryItemIds.KeyPrefix+key' not in compact(rules):
        err("百兽志配方 id 要以 BestiaryItemIds.KeyPrefix（BossRush_Bestiary_）开头")

    # 4b. 装备模型包 bestiary_gear：键、基础名、绑定、注册计划与三份清单一起钉住
    ids_raw = clean_source(read(B + "BestiaryItemIds.cs"))
    gear_keys = count_strings(ids_raw, "GearKeys") or []
    base_keys = [k for k in gear_keys if not k.startswith("StormTouched")]
    if len(base_keys) != 27 or gear_keys[27:] != ["StormTouched" + k for k in base_keys]:
        err("GearKeys 要本体 27 件、岚染版 27 件同序（StormTouched + 本体键）")
    heads, armors, weapons = base_keys[0::3], base_keys[1::3], base_keys[2::3]
    catalog = clean_source(read(B + "BestiaryItemCatalog.cs"))
    melee_biome = int_const(catalog, "MeleeWeaponBiome")
    melee_keys = [weapons[melee_biome]] if melee_biome is not None and 0 <= melee_biome < len(weapons) else []
    gun_keys = [k for k in weapons if k not in melee_keys]
    importer = read("tools/bestiary_gear_import.py")

    def py_table(name):
        m = re.search(r"^" + name + r" = \{\n(.*?)^\}", importer, re.S | re.M)
        if not m:
            err("导入脚本找不到表 " + name)
            return []
        return re.findall(r"^    '(\w+)':\s*\('[^']*',\s*'?([A-Za-z]*)", m.group(1), re.M)

    # 岚潮六件（望月、月岚盔甲、三把岚使武器）和百兽志装备同包：键取自 StormArmsConfig.Pieces 的 Model
    arms = clean_source(read("Integration/NewWeapons/StormArms/StormArmsConfig.cs"))
    storm_models = re.findall(r'\bModel\s*=\s*"Bestiary(\w+)_(Helmet|Armor|Gun|Melee)"', arms)
    pieces = re.findall(r"new\s+StormArmsPiece\s*\{([^{}]+)\}", arms)
    for name in ("StormKite", "StormHeart", "Stormscale"):
        matches = [p for p in pieces if re.search(r"\bTypeId\s*=\s*BossRushItemIds\." + name + r"\b", p)]
        if len(matches) != 1 or not re.search(r"\bShape\s*=\s*StormArmsShape\.Small\b", matches[0]) or re.search(r"\bModel\s*=", matches[0]):
            err(name + " 必须唯一登记为小件，不得要求装备模型")
    storm = {kind: [k for k, t in storm_models if t == kind] for kind in ("Helmet", "Armor", "Gun", "Melee")}
    if len(storm_models) != 6 or len(set(storm_models)) != 6:
        err("StormArmsConfig.Pieces 要正好 6 件带模型的（Bestiary<键>_<类型>），解析到 %r" % storm_models)

    wearables = py_table("WEARABLES")
    if sorted(k for k, slot in wearables if slot == "Helmat") != sorted(heads + storm["Helmet"]):
        err("导入脚本 WEARABLES 的 Helmat 件要正好是 9 个头的键加月岚盔")
    if sorted(k for k, slot in wearables if slot == "Armor") != sorted(armors + storm["Armor"]):
        err("导入脚本 WEARABLES 的 Armor 件要正好是 9 件甲的键加月岚甲")
    if sorted(k for k, _ in py_table("GUNS") + py_table("AXIS_GUNS")) != sorted(gun_keys + storm["Gun"]):
        err("导入脚本 GUNS、AXIS_GUNS 合起来要正好是 8 把远程武器的键加锚链炮、道钉连弩、望月")
    if sorted(k for k, _ in py_table("MELEE") + py_table("AXIS_MELEE")) != sorted(melee_keys + storm["Melee"]):
        err("导入脚本 MELEE、AXIS_MELEE 合起来要正好是近战群系（MeleeWeaponBiome）那一件加帆刃")
    # 弹弓 500448（号段外的单件）同进 bestiary_gear：导入脚本 SLINGS 只有它，基础名与 BestiarySlingshot.ModelBaseName 一致
    if [k for k, _ in py_table("SLINGS")] != ["Slingshot"]:
        err("导入脚本 SLINGS 要正好是 Slingshot 一件")
    sling_src = clean_source(read("Integration/Bestiary/BestiarySlingshot.cs"))
    if string_literal(sling_src, r'const\s+string\s+ModelBaseName\s*=\s*"([^"]+)"', "BestiarySlingshot.ModelBaseName") != "BestiarySlingshot_Gun":
        err("BestiarySlingshot.ModelBaseName 应为 BestiarySlingshot_Gun（导入脚本按 Bestiary<键>_Gun 出件）")
    if string_literal(items, r'const\s+string\s+GearBundleName\s*=\s*"([^"]+)"', "BestiaryItems.GearBundleName") != "bestiary_gear":
        err("BestiaryItems.GearBundleName 应为 bestiary_gear")
    model_name = need_body(items_rel, items, "internal static string ModelBaseName(int typeId)")
    for token in ('BestiaryItemCatalog.IsStormGear(typeId)?BestiaryItemCatalog.BaseOfStormVariant(typeId):typeId',
                  'slot==BestiaryItemIds.GearHead?"_Helmet":slot==BestiaryItemIds.GearArmor?"_Armor":IsMeleeGear(baseId)?"_Melee":"_Gun";',
                  'return"Bestiary"+BestiaryItemIds.Key(baseId)+suffix;'):
        if token not in model_name:
            err("ModelBaseName 缺 " + token + "（包里的预制体名 Bestiary<本体键>_<类型>_Model，岚染版共用本体模型）")
    gear_cfg = need_body(items_rel, items, "private static void ConfigureGear(int typeId, Item item)")
    if gear_cfg.count("EquipmentFactory.TryBindLoadedEquipmentModel(item,ModelBaseName(typeId));") != 2:
        err("ConfigureGear 头、甲各要一行 TryBindLoadedEquipmentModel(item, ModelBaseName(typeId))")
    if "if(IsMeleeGear(typeId))EquipmentFactory.TryBindLoadedMeleeModel(item,model,model);elseEquipmentFactory.TryBindLoadedGunModel(item,model);" not in gear_cfg:
        err("ConfigureGear 的武器要草叉走 TryBindLoadedMeleeModel、枪走 TryBindLoadedGunModel")
    if "EquipmentBundles=newstring[]{BestiaryItems.GearBundleName}," not in compact(dyn):
        err("百兽志注册计划要先载 BestiaryItems.GearBundleName（克隆前绑上模型）")
    ef_rel = "Integration/EquipmentFactory.cs"
    gun_bind = need_body(ef_rel, clean_source(read(ef_rel)), "public static bool TryBindLoadedGunModel(Item itemPrefab, string modelBaseName)")
    if "InjectItemGraphic(itemPrefab,modelAgent,true);" not in gun_bind or "loadedModels[itemPrefab.TypeID]=modelAgent;" not in gun_bind:
        err("TryBindLoadedGunModel 要强制换图形（forceReplace = true）并记进 loadedModels")
    ip_rel = "Integration/EquipmentFactory_ItemProcessing.cs"
    inject = need_body(ip_rel, clean_source(read(ip_rel)), "private static void InjectItemGraphic(Item item, ItemAgent modelAgent, bool forceReplace = false)")
    if "if(existingGraphic!=null&&!forceReplace)" not in inject:
        err("InjectItemGraphic 的有效性检查要让 forceReplace 跳过（克隆官方枪自带有效图形）")
    bundle_key = "Assets/Equipment/bestiary_gear"
    try:
        manifest = json.loads(read("tools/resource_release_manifest.json") or "{}")
        if bundle_key not in manifest.get("bundles", []):
            err("发布清单 resource_release_manifest.json 没登记 " + bundle_key)
    except ValueError as e:
        err("发布清单解析失败：%s" % e)
    want_models = sorted(["Bestiary%s_Helmet_Model" % k for k in heads] + ["Bestiary%s_Armor_Model" % k for k in armors]
                         + ["Bestiary%s_Gun_Model" % k for k in gun_keys] + ["Bestiary%s_Melee_Model" % k for k in melee_keys]
                         + ["BestiarySlingshot_Gun_Model"] + ["Bestiary%s_%s_Model" % (k, t) for k, t in storm_models])
    try:
        entry = json.loads(read("tools/item_bundle_inventory.json") or "{}").get("bundles", {}).get(bundle_key)
        if entry is None:
            err("物品包清单 item_bundle_inventory.json 没登记 " + bundle_key)
        elif entry.get("items") != [] or entry.get("models") != want_models:
            err("物品包清单里 %s 要无 Item、正好 27 个 Bestiary<键>_<类型>_Model 加弹弓 BestiarySlingshot_Gun_Model 与岚潮六件" % bundle_key)
    except ValueError as e:
        err("物品包清单解析失败：%s" % e)
    try:
        profiles = json.loads(read("tools/helmet_fit_profiles.json") or "{}").get("profiles", [])
        ours = [x for x in profiles if x.get("bundle") == "bestiary_gear"]
        if sorted(x.get("baseName") for x in ours) != sorted("Bestiary%s_Helmet" % k for k in heads + storm["Helmet"]):
            err("头盔校准表里 bestiary_gear 要正好 10 条 Bestiary<头键>_Helmet（9 个头加月岚盔）")
        for x in ours:
            if x.get("referenceOnly") or x.get("prefab") != "Assets/BestiaryGear/Prefabs/%s_Model.prefab" % x.get("baseName"):
                err("头盔校准表 %s 要 referenceOnly=false、prefab 在 Assets/BestiaryGear/Prefabs" % x.get("baseName"))
    except ValueError as e:
        err("头盔校准表解析失败：%s" % e)

    # 5. 迁移后不留第二份
    for rel in sorted(listed):
        if rel == B + "CraftingRecipeRegistry.cs" or not (ROOT / rel).exists():
            continue
        src = compact(clean_source((ROOT / rel).read_text(encoding="utf-8-sig", errors="replace")))
        if "AccessTools.Field(typeof(CraftingFormulaCollection)" in src:
            err("%s 自己反射官方配方表 list：配方追加 / 撤回只在 CraftingRecipeRegistry" % rel)
    sbm_rel = "Integration/Bonus/SetBonusManager.cs"
    sbm = clean_source(read(sbm_rel))
    for name in ("FROST_HELMET_TYPE_ID", "FROST_ARMOR_TYPE_ID", "THUNDER_HELMET_TYPE_ID", "THUNDER_ARMOR_TYPE_ID"):
        if name in sbm:
            err("SetBonusManager 还留着 %s：冰霜 / 雷霆的号只在 GearSetRegistry（取 FrostThunderSetConfig）" % name)
    sbm_c = compact(sbm)
    for token in ("newFrostSet=GearSetRegistry.IsWorn(GearSetRegistry.Frost,helmetId,armorId);",
                  "newThunderSet=GearSetRegistry.IsWorn(GearSetRegistry.Thunder,helmetId,armorId);",
                  "bestiarySetEffects.Refresh(character.CharacterItem,helmetId,armorId);", "bestiarySetEffects.Clear();"):
        if token not in sbm_c:
            err("SetBonusManager 缺 " + token)
    gsr = clean_source(read(B + "GearSetRegistry.cs"))
    if re.search(r"\b500\d{3}\b", gsr):
        err("GearSetRegistry 不写 500xxx 字面量（编号取各套自己的 Config 常量）")
    for name in ("FROST_HELMET_ID", "FROST_ARMOR_ID", "THUNDER_HELMET_ID", "THUNDER_ARMOR_ID"):
        if "FrostThunderSetConfig." + name not in gsr:
            err("GearSetRegistry 要用 FrostThunderSetConfig." + name)
    if re.search(r"(?i)displayname|nameraw|\.(?:Contains|IndexOf|StartsWith|EndsWith)\s*\(", gsr):
        err("GearSetRegistry 不按名字认套装：显示名会改、会随语言变，只比 TypeID")
    # 三个数组同下标：龙裔、龙皇排在最后两格，头甲各取自己 Config 的常量
    gsr_c = compact(gsr)
    for token in ("TypeIdSetIds={Frost,Thunder,Moonsquall,Dragon,DragonKing};",
                  "BossRushItemIds.MoonsquallHelm,DragonDescendantConfig.DRAGON_HELM_TYPE_ID,DragonKingConfig.DRAGON_KING_HELM_TYPE_ID,};",
                  "BossRushItemIds.MoonsquallArmor,DragonDescendantConfig.DRAGON_ARMOR_TYPE_ID,DragonKingConfig.DRAGON_KING_ARMOR_TYPE_ID,};"):
        if token not in gsr_c:
            err("GearSetRegistry 缺 " + token)
    dragon_rel = "Integration/Bonus/DragonSetBonus.cs"
    check = need_body(dragon_rel, clean_source(read(dragon_rel)), "private void CheckDragonSetStatus(")
    if re.search(r"(?i)displayname|nameraw|\.(?:Contains|IndexOf|StartsWith|EndsWith)\(", check):
        err("DragonSetBonus.CheckDragonSetStatus 不按名字认套装，只比 TypeID")
    for token in ("inthelmetId=helmetItem!=null?helmetItem.TypeID:0;", "intarmorId=armorItem!=null?armorItem.TypeID:0;",
                  "boolhasFullDragonSet=GearSetRegistry.IsWorn(GearSetRegistry.Dragon,helmetId,armorId);",
                  "boolhasFullDragonKingSet=GearSetRegistry.IsWorn(GearSetRegistry.DragonKing,helmetId,armorId);",
                  "boolshouldBeActive=hasFullDragonSet||hasFullDragonKingSet;"):
        if token not in check:
            err("DragonSetBonus.CheckDragonSetStatus 缺 " + token)

    # 5b. 物品事实只是 P1 存档门面的读写口：不留委托钩子与第二份状态，写只经 BestiaryLedger 的写入口（复制 → 改 → Store），不原地改缓存
    facts = clean_source(read(B + "BestiaryItemFacts.cs"))
    if "Func<" in facts or re.search(r"\bstatic\s+(?:readonly\s+)?[\w<>\[\],]+\s+\w+\s*(?:=|;)", facts):
        err("BestiaryItemFacts 不留委托钩子或静态字段：读写都经 BestiaryLedger")
    # 岚潮读 P6 的开图快照（StormSurgeState 是世界阶段的唯一读点；击杀那一趟只有演出，下一趟起生效）
    for token in ("BestiaryLedger.MarkMaterialSeen(", "BestiaryLedger.MarkBlueprintRecorded(", "StormSurgeState.AfterFlip"):
        if token not in facts:
            err("BestiaryItemFacts 要经 " + token + " 读写本槽存档")
    if re.search(r"\.(?:Add|Remove|Clear|UnionWith)\s*\(", facts):
        err("BestiaryItemFacts 不原地改 BestiaryLedger.Data 的集合（缓存只读，写走写入口）")

    weapon_stats = need_body(B + "BestiaryItems.cs", clean_source(read(B + "BestiaryItems.cs")), "private static void ApplyWeaponStats(")
    if 'EquipmentHelper.SetItemConstant(item,"RepairLossRatio",0.2f);' not in weapon_stats:
        err("群系武器（含草叉和岚染版）要按名册的 0.2 修理损耗写入官方常量")

    # 6. 运行时接线
    eco = clean_source(read("Bestiary/BestiaryEcology.cs"))
    dead = need_body("Bestiary/BestiaryEcology.cs", eco, "internal void OnMemberDead(BestiaryMember m, DamageInfo info)")
    if "BestiaryDrops." in dead:
        err("官方箱子已建好，BestiaryEcology.OnMemberDead 不得再执行掉落")
    prefix_rel = "Patches/Combat/CharacterOnDeadPatch.cs"
    prefix = need_body(prefix_rel, clean_source(read(prefix_rel)), "public static void Prefix(")
    if prefix.count("BestiaryDrops.OnCharacterDead(__instance,dmgInfo);") != 1:
        err("CharacterOnDeadPatch.Prefix 必须在建箱前恰好调一次百兽志成员结算")
    drops_rel = B + "BestiaryDrops.cs"
    drops = clean_source(read(drops_rel))
    member_down = need_body(drops_rel, drops, "internal static void OnMemberDown(")
    for token in ("BestiaryEcology.IsHeadshotKill(info, CharacterMainControl.Main)", "headshot, member.Storm",
                  "character.dropBoxOnDead && character.CharacterItem != null ? character.CharacterItem.Inventory : null",
                  "Grant(context, at, family.Id, member, inventory);"):
        if compact(token) not in member_down:
            err("成员原生掉落、爆头与岚染投放缺 " + token)
    grant = need_body(drops_rel, drops, "internal static int Grant(")
    if grant.count("BestiaryDropRules.Roll(c,UnityRoll,drops);") != 1:
        err("同一只成员的掉落只在死亡时掷一次")
    stack = need_body(drops_rel, drops, "internal static int DropStack(")
    if "InteractableLootboxInventoryHelper.TryAddExtraItem(inventory,item,keepUnownedOnFailure:true)" not in stack or "item.Drop(" not in stack:
        err("预算内走官方角色库存追加，超额走 Item.Drop")
    if "item.Tags.Remove(deny);" not in stack or "GameplayDataSettings.Tags.DestroyOnLootBox" not in stack:
        err("新建的奖励入库存之前要摘掉会被官方尸体箱过滤的克隆标签")
    module = clean_source(read("Bestiary/BestiaryRuntimeModule.cs"))
    if "BestiaryRecipes.Tick();" not in module:
        err("BestiaryRuntimeModule.Tick 要调 BestiaryRecipes.Tick()")
    destroy = need_body("Bestiary/BestiaryRuntimeModule.cs", module, "OnDestroy(")
    for token in ("BestiaryRecipes.ResetStaticCaches();", "BestiaryItems.ResetStaticCaches();"):
        if token not in destroy:
            err("BestiaryRuntimeModule.OnDestroy 缺 " + token)
    if "BestiaryItems.InjectLocalization();" not in compact(clean_source(read("Localization/BestiaryLocalization.cs"))):
        err("BestiaryLocalization.Inject 要调 BestiaryItems.InjectLocalization()")
    if "BestiaryItems.RegisterConfigurators();" not in compact(clean_source(read("Integration/Items/ItemContentRegistry.cs"))):
        err("ItemContentRegistry 要调 BestiaryItems.RegisterConfigurators()")

    # 7. 替身与旧实现副本
    stubs = read(FIXTURE + "Stubs.cs")
    pairs = [
        (r'internal\s+const\s+string\s+FormulaId\s*=\s*"([^"]+)"', zhurong, stubs, "祝融配方号"),
        (r'internal\s+const\s+string\s+LogPrefix\s*=\s*"([^"]+)"', zhurong, stubs, "祝融日志前缀"),
        (r'ListMissingWarning\s*=\s*"([^"]+喷火器[^"]*)"', zhurong, stubs, "祝融缺字段告警"),
        (r'ListMissingWarning\s*=\s*"([^"]+百兽志[^"]*)"', recipes, stubs, "百兽志缺字段告警"),
        (r'internal\s+const\s+string\s+LogPrefix\s*=\s*"(\[BestiaryRecipes\][^"]*)"', recipes, stubs, "百兽志日志前缀"),
    ]
    for pattern, prod, stub, label in pairs:
        a = string_literal(prod, pattern, "生产 " + label)
        b = string_literal(stub, pattern, "替身 " + label)
        if a is not None and b is not None and a != b:
            err("夹具替身的%s与生产不一致：%r vs %r" % (label, b, a))
    ftc = clean_source(read("Integration/Config/FrostThunderSetConfig.cs"))
    legacy = read(FIXTURE + "LegacySets.cs")
    for name, legacy_name in (("FROST_HELMET_ID", "FROST_HELMET_TYPE_ID"), ("FROST_ARMOR_ID", "FROST_ARMOR_TYPE_ID"),
                              ("THUNDER_HELMET_ID", "THUNDER_HELMET_TYPE_ID"), ("THUNDER_ARMOR_ID", "THUNDER_ARMOR_TYPE_ID")):
        prod = int_const(ftc, name)
        if prod is None or int_const(stubs, name) != prod or int_const(legacy, legacy_name) != prod:
            err("冰霜雷霆 %s：生产 %r、替身 %r、旧实现副本 %r 要一致" % (name, prod, int_const(stubs, name), int_const(legacy, legacy_name)))
    for rel, name in (("Integration/DragonDescendant/DragonDescendantConfig.cs", "DRAGON_HELM_TYPE_ID"),
                      ("Integration/DragonDescendant/DragonDescendantConfig.cs", "DRAGON_ARMOR_TYPE_ID"),
                      ("Integration/DragonKing/DragonKingConfig.cs", "DRAGON_KING_HELM_TYPE_ID"),
                      ("Integration/DragonKing/DragonKingConfig.cs", "DRAGON_KING_ARMOR_TYPE_ID")):
        prod = int_const(clean_source(read(rel)), name)
        if prod is None or int_const(stubs, name) != prod:
            err("龙裔龙皇 %s：生产 %r、替身 %r 要一致" % (name, prod, int_const(stubs, name)))

    if errors:
        for e in errors:
            print("FAIL BestiaryItemsGuard: " + e)
        return 1
    print("PASS BestiaryItemsGuard: %d 件、%d 个 P3 生产文件、配方 / 套装注册表单一事实源、接线与夹具替身" % (total, len(P3_FILES)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
