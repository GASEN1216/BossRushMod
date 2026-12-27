"""BestiaryBannerGuard: 鸭科夫百兽志 P4「旗帜」的结构不变式（2026-12-01，计划 6.5、13.2 P4）。

门槛档位、合计击杀点亮、加成倍率、进度文字与礼物分配由执行回归 tests/fixtures/BestiaryRules（BannerTests.cs）实跑；
本守卫钉那些夹具编不到的接线：

1. 门槛与倍率：BestiaryBannerRules 的四档门槛 20 / 10 / 5 / 3（2026-12-09 下调）、倍率 1.15 / 0.90 是常量；Threshold 每档只回对应常量；
   IsLit 是「门槛 > 0 且合计击杀 >= 门槛」；TierOf 按 id 认斥候 / 拟态（稀有）、风痕 / 赤月夜（精英）、巢穴主、小动物（不发）；
   DealtScale / TakenScale 只回这两个常量或 1；判据文件不引用 UnityEngine。
2. 只认合计击杀：Bestiary/Banner/ 里击杀只经 BestiaryLedgerRules.Kills（存档里本来就是本体 + 岚染合计），不读 StormKills、
   不直读 .Kills[ ；Rebuild 与 IssueOne 都按 BestiaryLedgerRules.Kills(d, id) 判 IsLit / ShouldIssue。
3. 只发一次：基地里造物品、用唯一的 TryIssueBanner 事务入口，官方收据确认交付后同批保存资产与领取标记，失败回滚。
   交给玩家（SendToPlayerCharacter / SendToPlayerStorage）只在 Deliver 里。
4. 加成走现有伤害管线：BestiaryBanners.Apply 只在 DamageReceiver.Hurt 前缀 ModeHFriendlyFireReceiverPatch 里调一次，
   并在 Mode H 早返之前；招式伤害在 BestiaryEcologyAbilityEffects.HitOne 里对本机主角乘 TakenScale(source) 一次，在 Hurt 之前；
   Bestiary/Banner/ 不写 Harmony 补丁。Apply / TakenScale 的热路径不分配（无 new、无字符串）、不写日志（Apply 只在 catch 里）、
   不做查找与遍历；倍率只来自 BestiaryBannerRules.DealtScale / TakenScale，运行时文件里不写倍率字面量。
5. 礼物只经 NPCGiftSystem 的现有登记：Bestiary/Banner/ 里 AffinityManager 只用 GetNPCConfig，取到的 INPCGiftConfig 只补
   PositiveItems；不实现 INPCGiftConfig、不调好感增减；DingdangNpcId / YuZhiNpcId 与 GoblinAffinityConfig / NurseAffinityConfig
   的 NPC_ID 一致；GifteeOf 的群系分组与 BestiaryItemCatalogText 里每面旗的中英说明一致：说明第二行以喜欢它的人开头
   （「叮当很喜欢收这面旗，」等，后半句按群系写缘由，不钉），不再写阿稳。
6. 页签只读：CodexView_Bestiary.cs 只用 BestiaryBanners.ProgressLine 一处；ProgressLine / ThresholdOf 不写任何状态。
   非 Dev 代码里 BestiaryBanners 的成员按调用方固定：前缀 IsArmed / Apply，招式 TakenScale，模块 Tick / ResetStaticCaches，
   页签 ProgressLine；整份包在 #if BOSSRUSH_DEV 里的 F3 用例不限。
7. 接线：两份新文件与 Dev 用例文件在编译清单里；BestiaryRuntimeModule 的 Tick 调 BestiaryBanners.Tick、OnDestroy 调
   BestiaryBanners.ResetStaticCaches；Bestiary/Banner/ 不订事件（无 += / -=）、不是 MonoBehaviour、不做运行时查找与反射。
8. 提示文本：BestiaryLocalization 有 NoticeBannerEarned / NoticeBannerStored 两个键，并在 Texts 里各配中英文；Deliver 用这两个键。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
RULES = ROOT / "Bestiary" / "Banner" / "BestiaryBannerRules.cs"
BANNERS = ROOT / "Bestiary" / "Banner" / "BestiaryBanners.cs"
MODULE = ROOT / "Bestiary" / "BestiaryRuntimeModule.cs"
ABILITY_FX = ROOT / "Bestiary" / "BestiaryEcologyAbilityEffects.cs"
RECEIVER = ROOT / "Patches" / "Combat" / "ModeHFriendlyFireReceiverPatch.cs"
TAB = ROOT / "Integration" / "Codex" / "CodexView_Bestiary.cs"
CATALOG_TEXT = ROOT / "Integration" / "Bestiary" / "BestiaryItemCatalogText.cs"
LOCALIZATION = ROOT / "Localization" / "BestiaryLocalization.cs"
GOBLIN = ROOT / "Integration" / "Affinity" / "NPCs" / "GoblinAffinityConfig.cs"
NURSE = ROOT / "Integration" / "Affinity" / "NPCs" / "NurseAffinityConfig.cs"

sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources  # noqa: E402

NEW_FILES = [
    "Bestiary/Banner/BestiaryBannerRules.cs",
    "Bestiary/Banner/BestiaryBanners.cs",
    "DebugAndTools/F3GameplayValidationAutotestBestiaryP4.cs",
]
THRESHOLDS = {"CommonThreshold": "20", "EliteThreshold": "10", "RareThreshold": "5", "LairThreshold": "3"}
TIER_CONST = {"Common": "CommonThreshold", "Elite": "EliteThreshold", "Rare": "RareThreshold", "Lair": "LairThreshold"}
# 群系前缀 -> 喜欢的人；风痕、斥候两位都喜欢（与 BestiaryBannerRules.GifteeOf 一致）
DINGDANG = ("gz", "wh", "ls", "jl", "sz")
YUZHI = ("fm", "tg", "ta", "si")
BOTH = ("all_windscar", "all_scout_drone")
# 说明第二行的开头（后半句按群系写缘由，不钉）
GIFT_TEXT = {
    "dingdang": ("\\n叮当很喜欢收这面旗，", "\\nDingdang loves receiving it. "),
    "yuzhi": ("\\n羽织很喜欢收这面旗，", "\\nYu Zhi loves receiving it. "),
    "both": ("\\n叮当和羽织都喜欢收这面旗，", "\\nDingdang and Yu Zhi both love receiving it. "),
}
# 非 Dev 代码里各调用方能用的 BestiaryBanners 成员
CALLERS = {
    "Patches/Combat/ModeHFriendlyFireReceiverPatch.cs": {"IsArmed", "Apply"},
    "Bestiary/BestiaryEcologyAbilityEffects.cs": {"TakenScale"},
    "Bestiary/BestiaryRuntimeModule.cs": {"Tick", "ResetStaticCaches"},
    "Integration/Codex/CodexView_Bestiary.cs": {"ProgressLine"},
}
# 好感系统里会改分数 / 记送礼的入口：旗帜不直接碰，送礼只走 NPCGiftSystem
AFFINITY_WRITES = ["AddPoints", "SetPoints", "RecordGiftGiven", "SetLastGiftDay", "RegisterNPC"]
# BestiaryBanners 的静态状态与会改状态的方法：页签读的 ThresholdOf / ProgressLine 一样都不能碰
STATIC_STATE = ["families", "thresholds", "lit", "armed", "seen", "pending", "giftsRegistered",
                "addedDingdang", "addedYuZhi", "DevIssued", "DevLastIssued", "DevLastStored"]
MUTATORS = ["Tick", "EnsureFamilies", "Rebuild", "IssueOne", "NotifyIssued", "RegisterGifts", "AddLiked",
            "RemoveLiked", "ResetStaticCaches", "DevInvalidate", "TryIssueBanner"]
HOT_FORBIDDEN = ["new ", '"', "DevLog", "Debug.", "FindObject", "GetComponents", "GetComponentIn", "Resources.",
                 "foreach", "for (", ".Where(", ".Any(", "ToString("]

errors = []


def err(msg):
    errors.append(msg)


def read_raw(path):
    if not path.exists():
        err("缺文件 " + path.relative_to(ROOT).as_posix())
        return ""
    return path.read_text(encoding="utf-8")


def read(path):
    return clean_source(read_raw(path))


def compact(text):
    return re.sub(r"\s+", " ", text)


def body_after(code, pattern, label):
    """返回 pattern 命中处之后第一个 { 到配对 } 之间的正文（跳过字符串与字符字面量）。"""
    m = re.search(pattern, code)
    if not m:
        err("找不到 " + label)
        return ""
    i = code.find("{", m.end())
    if i < 0:
        err(label + " 没有方法体")
        return ""
    depth = 0
    j = i
    n = len(code)
    while j < n:
        c = code[j]
        if c == '"':
            verbatim = j > 0 and code[j - 1] == "@"
            j += 1
            while j < n:
                if code[j] == "\\" and not verbatim:
                    j += 2
                    continue
                if code[j] == '"':
                    if verbatim and j + 1 < n and code[j + 1] == '"':
                        j += 2
                        continue
                    break
                j += 1
        elif c == "'":
            j += 1
            while j < n and code[j] != "'":
                j += 2 if code[j] == "\\" else 1
        elif c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return code[i + 1:j]
        j += 1
    err(label + " 的大括号不配对")
    return ""


def dev_wrapped(code):
    """整份包在 #if BOSSRUSH_DEV ... #endif 里（F3 用例文件）。"""
    lines = [ln.strip() for ln in code.splitlines() if ln.strip()]
    return bool(lines) and lines[0] == "#if BOSSRUSH_DEV" and lines[-1] == "#endif"


def check_rules(rules):
    """1. 门槛与倍率。"""
    for name, value in THRESHOLDS.items():
        if not re.search(r"\bconst int " + name + r" = " + value + r";", rules):
            err("1 BestiaryBannerRules." + name + " 不是 " + value)
    if not re.search(r"\bconst float DamageDealtMultiplier = 1\.15f;", rules):
        err("1 BestiaryBannerRules.DamageDealtMultiplier 不是 1.15f")
    if not re.search(r"\bconst float DamageTakenMultiplier = 0\.90?f;", rules):
        err("1 BestiaryBannerRules.DamageTakenMultiplier 不是 0.90f")
    if re.search(r"\busing UnityEngine\b|\bUnityEngine\.", rules):
        err("1 BestiaryBannerRules 是纯判据，不能引用 UnityEngine")

    threshold = compact(body_after(rules, r"static int Threshold\(BestiaryBannerTier tier\)", "BestiaryBannerRules.Threshold"))
    for tier, const in TIER_CONST.items():
        if "case BestiaryBannerTier." + tier + ": return " + const + ";" not in threshold:
            err("1 Threshold 里 " + tier + " 档没有只回 " + const)
    if len(re.findall(r"\breturn\b", threshold)) != 5 or "return 0;" not in threshold:
        err("1 Threshold 应当只有四档常量加一个 return 0")

    is_lit = compact(body_after(rules, r"static bool IsLit\(int combinedKills, int threshold\)", "BestiaryBannerRules.IsLit"))
    if is_lit.strip() != "return threshold > 0 && combinedKills >= threshold;":
        err("1 IsLit 必须是「threshold > 0 && combinedKills >= threshold」：" + is_lit.strip())
    should = compact(body_after(rules, r"static bool ShouldIssue\(", "BestiaryBannerRules.ShouldIssue"))
    if should.strip() != "return !alreadyIssued && IsLit(combinedKills, threshold);":
        err("1 ShouldIssue 必须是「没发过且点亮」：" + should.strip())

    tier_of = compact(body_after(rules, r"static BestiaryBannerTier TierOf\(", "BestiaryBannerRules.TierOf"))
    wants = [
        (r'_critter_"[^;]*\) return BestiaryBannerTier\.None;', "小动物不发旗帜"),
        (r'familyId == "all_scout_drone" \|\| familyId\.EndsWith\("_mimic"[^;]*\) return BestiaryBannerTier\.Rare;', "斥候、拟态按稀有"),
        (r'familyId == "all_windscar" \|\| familyId\.IndexOf\("_redmoon_"[^;]*\) return BestiaryBannerTier\.Elite;', "风痕、赤月夜按精英"),
        (r'"_lair_"[^;]*\) return BestiaryBannerTier\.Lair;', "巢穴主按巢穴主档"),
    ]
    for pattern, label in wants:
        if not re.search(pattern, tier_of):
            err("1 TierOf 缺「" + label + "」")

    dealt = compact(body_after(rules, r"static float DealtScale\(", "BestiaryBannerRules.DealtScale"))
    if dealt.strip() != "return attackerIsMainCharacter && victimFamilyLit ? DamageDealtMultiplier : 1f;":
        err("1 DealtScale 只能回 DamageDealtMultiplier 或 1：" + dealt.strip())
    taken = compact(body_after(rules, r"static float TakenScale\(bool", "BestiaryBannerRules.TakenScale"))
    if taken.strip() != "return victimIsMainCharacter && attackerFamilyLit ? DamageTakenMultiplier : 1f;":
        err("1 TakenScale 只能回 DamageTakenMultiplier 或 1：" + taken.strip())


def check_banners(banners):
    """2 / 3 / 4（运行时一侧）/ 5 / 7（运行时一侧）/ 8（取键一侧）。"""
    if "StormKills" in banners:
        err("2 旗帜不读 StormKills：门槛只认本体 + 岚染合计（BestiaryLedgerRules.Kills）")
    if re.search(r"\.Kills\s*\[", banners):
        err("2 旗帜不直读存档的 Kills 字典，经 BestiaryLedgerRules.Kills")
    rebuild = compact(body_after(banners, r"static void Rebuild\(BestiarySaveData d\)", "BestiaryBanners.Rebuild"))
    if "int kills = BestiaryLedgerRules.Kills(d, id);" not in rebuild \
            or "BestiaryBannerRules.IsLit(kills, thresholds[i])" not in rebuild \
            or "BestiaryBannerRules.ShouldIssue(kills, thresholds[i], d.BannersIssued.Contains(id))" not in rebuild:
        err("2 Rebuild 要按 BestiaryLedgerRules.Kills(d, id) 判 IsLit / ShouldIssue")

    issue = compact(body_after(banners, r"static void IssueOne\(BestiarySaveData d\)", "BestiaryBanners.IssueOne"))
    if "BestiaryBannerRules.ShouldIssue(BestiaryLedgerRules.Kills(d, id), thresholds[i], d.BannersIssued.Contains(id))" not in issue:
        err("2 IssueOne 要按 BestiaryLedgerRules.Kills(d, id) 与已发集合判 ShouldIssue")
    make = issue.find("ItemAssetsCollection.InstantiateSync(")
    issue_at = issue.find("if (BestiaryLedger.TryIssueBanner(id, item, out stored)) NotifyIssued(id, name, stored);")
    if make < 0 or issue_at <= make or "finally { SkyIslandInventoryTransaction.DestroyUnowned(item); }" not in issue:
        err("3 IssueOne 先造实物，事务成功才提示，并清理失败未投递的物品")
    if issue.count("TryIssueBanner(") != 1 or issue.count("NotifyIssued(") != 1:
        err("3 IssueOne 恰有一次 TryIssueBanner 和一次成功提示")
    ledger = read(ROOT / "Bestiary/Save/BestiaryLedger.cs")
    transaction = compact(body_after(ledger, r"static bool TryIssueBanner\(", "BestiaryLedger.TryIssueBanner"))
    ordered = ["issuingBanner = true;", "bannerAssetCollector = OfficialQuestItems.AssetCollector(false);",
               "OfficialQuestItems.TryGive(", "if (SavesSystem.CurrentSlot != slot || !ReferenceEquals(before, store.Current) || !issuingBanner) return false;",
               "store.Store(next)", "engine.RequestFlush(out error, true)", "delivery.Commit();"]
    offsets = [transaction.find(token) for token in ordered]
    if -1 in offsets or offsets != sorted(offsets):
        err("3 TryIssueBanner 冻结采集、领取收据确认后才提交，物理保存后才释放收据")
    if "delivery.Dispose();" not in transaction or "failedBannerWrite = checkpoint; RestoreFailedBannerWrite();" not in transaction:
        err("3 TryIssueBanner 失败撤回投递与缓存")
    collect = compact(body_after(ledger, r"static bool BeforeCollectLedger\(", "BestiaryLedger.BeforeCollectLedger"))
    if collect.strip() != "return !issuingBanner && RestoreFailedBannerWrite();":
        err("3 官方采集必须等旗帜事务完成并恢复缓存")
    deliver_body = body_after(banners, r"static void NotifyIssued\(", "BestiaryBanners.NotifyIssued")
    for key in ("BestiaryLocalization.NoticeBannerEarned", "BestiaryLocalization.NoticeBannerStored"):
        if key not in deliver_body:
            err("8 NotifyIssued 的提示要用 " + key)

    if re.search(r"\b(1\.15f?|0\.90?f)\b", banners):
        err("4 BestiaryBanners 不写倍率字面量，倍率只来自 BestiaryBannerRules")
    apply_body = body_after(banners, r"static void Apply\(DamageReceiver receiver, ref DamageInfo info\)", "BestiaryBanners.Apply")
    cut = apply_body.find("catch")
    hot = apply_body if cut < 0 else apply_body[:cut]
    if not compact(hot).strip().startswith("if (!armed"):
        err("4 Apply 第一句要先读 armed 早返")
    if "BestiaryBannerRules.DealtScale(true, IsLit(member.FamilyId))" not in hot \
            or "BestiaryBannerRules.TakenScale(true, IsLit(member.FamilyId))" not in hot:
        err("4 Apply 的倍率只能来自 BestiaryBannerRules.DealtScale / TakenScale")
    if "from.IsMainCharacter" not in hot or "receiver.IsMainCharacter" not in hot:
        err("4 Apply 只算主角本人（from.IsMainCharacter / receiver.IsMainCharacter）")
    taken = body_after(banners, r"static float TakenScale\(CharacterMainControl source\)", "BestiaryBanners.TakenScale")
    if "BestiaryBannerRules.TakenScale(true, IsLit(member.FamilyId))" not in taken or not compact(taken).strip().startswith("if (!armed"):
        err("4 TakenScale 要先读 armed 早返，倍率来自 BestiaryBannerRules.TakenScale")
    for label, body in (("Apply", hot), ("TakenScale", taken)):
        for bad in HOT_FORBIDDEN:
            if bad in body:
                err("4 " + label + " 是受击热路径，不能出现 " + bad.strip())
    is_lit = compact(body_after(banners, r"static bool IsLit\(string familyId\)", "BestiaryBanners.IsLit"))
    if is_lit.strip() != "return armed && familyId != null && lit.Contains(familyId);":
        err("4 BestiaryBanners.IsLit 只查点亮集合（O(1)）：" + is_lit.strip())

    if re.search(r"\bAffinityManager\.(?!GetNPCConfig\()", banners):
        err("5 旗帜里 AffinityManager 只用 GetNPCConfig")
    for bad in AFFINITY_WRITES + ["NPCGiftSystem.", ": INPCGiftConfig", "INPCAffinityConfig"]:
        if bad in banners:
            err("5 旗帜不能碰 " + bad.strip() + "：礼物只补 INPCGiftConfig.PositiveItems，送礼走 NPCGiftSystem")
    if banners.count("as INPCGiftConfig") != 3 or "AffinityManager.GetNPCConfig(BestiaryBannerRules.DingdangNpcId) as INPCGiftConfig" not in banners \
            or "AffinityManager.GetNPCConfig(BestiaryBannerRules.YuZhiNpcId) as INPCGiftConfig" not in banners:
        err("5 礼物配置只从 AffinityManager.GetNPCConfig 按两位的 NPC id 取")
    add = compact(body_after(banners, r"static void AddLiked\(", "BestiaryBanners.AddLiked"))
    if "liked[typeId] = BestiaryBannerRules.GiftAffinity;" not in add or "liked.ContainsKey(typeId)) return;" not in add:
        err("5 AddLiked 只补 PositiveItems 里还没有的键，值用 GiftAffinity")

    tick = compact(body_after(banners, r"static void Tick\(bool canIssue\)", "BestiaryBanners.Tick"))
    if "if (!ReferenceEquals(d, seen))" not in tick or "IssueOne(d)" not in tick:
        err("7 Tick 要按存档引用变化重算、在允许时发旗")
    for label, pattern in (("ThresholdOf", r"static int ThresholdOf\(string familyId\)"),
                           ("ProgressLine", r"static string ProgressLine\(")):
        body = body_after(banners, pattern, "BestiaryBanners." + label)
        if re.search(r"\b(?:" + "|".join(STATIC_STATE) + r")\s*(?:=(?!=)|\+\+|--|\.(?:Add|Remove|Clear)\()", body) \
                or re.search(r"\b(?:" + "|".join(MUTATORS) + r")\(|\bBestiaryLedger\.", body):
            err("6 " + label + " 给页签读，不能写状态或调写入：" + compact(body).strip())


def check_banner_dir():
    """7. Bestiary/Banner/ 不订事件、不挂组件、不做运行时查找与反射；不写 Harmony 补丁。"""
    for path in (RULES, BANNERS):
        code = read(path)
        rel = path.relative_to(ROOT).as_posix()
        if re.search(r"[^+\-]\+=|[^+\-]-=", code):
            err("7 " + rel + " 不订事件（不出现 += / -=）")
        for bad in ("MonoBehaviour", "FindObjectOfType", "FindObjectsOfType", "GameObject.Find", "System.Reflection",
                    "GetType(", "GetField(", "GetMethod(", "AccessTools", "HarmonyPatch", "Traverse"):
            if bad in code:
                err("7 " + rel + " 不能出现 " + bad)


def check_callers(sources):
    """3（全清单）/ 4 / 6 / 7：调用方与接线。"""
    marks = 0
    for rel in sources:
        path = ROOT / rel
        if not path.exists() or rel.startswith("Bestiary/Banner/"):
            continue
        code = read(path)
        marks += len(re.findall(r"(?<!bool )\bTryIssueBanner\(", code))
        members = set(re.findall(r"\bBestiaryBanners\.(\w+)", code))
        if not members:
            continue
        if rel in CALLERS:
            extra = members - CALLERS[rel]
            if extra:
                err("6 " + rel + " 只能用 BestiaryBanners." + " / ".join(sorted(CALLERS[rel])) + "，多了 " + ", ".join(sorted(extra)))
        elif not dev_wrapped(code):
            err("6 " + rel + " 不在旗帜的调用方名单里，却用了 BestiaryBanners." + ", ".join(sorted(members)))
    if marks != 0:
        err("3 TryIssueBanner 只能由 BestiaryBanners.IssueOne 调（别处出现 " + str(marks) + " 次）")
    banners = read(BANNERS)
    if len(re.findall(r"\bTryIssueBanner\(", banners)) != 1:
        err("3 BestiaryBanners 里 TryIssueBanner 只调一次")

    receiver = compact(read(RECEIVER))
    line = "if (BestiaryBanners.IsArmed) BestiaryBanners.Apply(__instance, ref damageInfo);"
    if receiver.count(line) != 1 or receiver.count("BestiaryBanners.Apply(") != 1:
        err("4 ModeHFriendlyFireReceiverPatch 的前缀里要恰有一行 " + line)
    else:
        early = receiver.find("if (!ModeHFriendlyFireBarrier.IsArmed) return true;")
        if early < 0 or receiver.find(line) > early:
            err("4 旗帜加成要在 Mode H 早返之前（否则一面都不生效）")

    fx = compact(read(ABILITY_FX))
    hit = compact(body_after(read(ABILITY_FX), r"private bool HitOne\(", "BestiaryEcologyAbilityEffects.HitOne"))
    # local：本机主角（联机时队友也按玩家口径挨打，但旗帜读的是房主自己的存档，不替队友减）。
    scale = "if (local) damage *= BestiaryBanners.TakenScale(source);"
    if fx.count("BestiaryBanners.") != 1 or hit.count(scale) != 1:
        err("4 招式伤害只在 HitOne 里乘一次 BestiaryBanners.TakenScale(source)")
    elif hit.find(scale) > hit.find("Hurt(h, victim, damage"):
        err("4 TakenScale 要在 Hurt 之前乘")

    tab = read(TAB)
    if len(re.findall(r"\bBestiaryBanners\.ProgressLine\(family\.Id, kills, zh\)", tab)) != 1:
        err("6 页签恰有一处 BestiaryBanners.ProgressLine(family.Id, kills, zh)")

    module = read(MODULE)
    tick = compact(body_after(module, r"\bvoid Tick\(", "BestiaryRuntimeModule.Tick"))
    if tick.count("BestiaryBanners.Tick(level.IsBaseLevel);") != 1 or tick.count("BestiaryBanners.Tick(") != 1:
        err("7 BestiaryRuntimeModule.Tick 每秒更新旗帜，只在基地允许发放实物")
    destroy = compact(body_after(module, r"\bvoid OnDestroy\(", "BestiaryRuntimeModule.OnDestroy"))
    if destroy.count("BestiaryBanners.ResetStaticCaches();") != 1:
        err("7 BestiaryRuntimeModule.OnDestroy 要调 BestiaryBanners.ResetStaticCaches")

    for rel in NEW_FILES:
        if rel not in sources:
            err("7 编译清单缺 " + rel)


def check_gifts(rules):
    """5. NPC id 与官方配置一致；群系分组与物品说明一致。"""
    for path, const in ((GOBLIN, "DingdangNpcId"), (NURSE, "YuZhiNpcId")):
        m = re.search(r'NPC_ID = "([^"]+)";', read(path))
        n = re.search(r"\bconst string " + const + r' = "([^"]+)";', rules)
        if not m or not n or m.group(1) != n.group(1):
            err("5 BestiaryBannerRules." + const + " 要与 " + path.name + " 的 NPC_ID 一致")

    giftee = compact(body_after(rules, r"static BestiaryBannerGiftee GifteeOf\(", "BestiaryBannerRules.GifteeOf"))
    both = 'if (familyId == "' + BOTH[0] + '" || familyId == "' + BOTH[1] + '") return BestiaryBannerGiftee.Dingdang | BestiaryBannerGiftee.YuZhi;'
    if both not in giftee:
        err("5 GifteeOf 要让风痕、斥候两位都喜欢")
    for prefixes, who in ((DINGDANG, "Dingdang"), (YUZHI, "YuZhi")):
        group = " ".join('case "' + p + '":' for p in prefixes) + " return BestiaryBannerGiftee." + who + ";"
        if group not in giftee:
            err("5 GifteeOf 的 " + who + " 组应当是 " + ", ".join(prefixes))

    raw = read_raw(CATALOG_TEXT)
    block = re.compile(r'//\s*\d+\s+Banner_(\w+)\s*\n\s*"[^"\n]*",\s*"[^"\n]*",\s*\n\s*"([^"\n]*)",\s*\n\s*"([^"\n]*)"')
    seen = 0
    for m in block.finditer(raw):
        family, zh, en = m.group(1), m.group(2), m.group(3)
        seen += 1
        prefix = family.split("_", 1)[0]
        if "_critter_" in family:
            want = None
        elif family in BOTH:
            want = "both"
        elif prefix in DINGDANG:
            want = "dingdang"
        elif prefix in YUZHI:
            want = "yuzhi"
        else:
            want = None
        if want is None:
            err("5 Banner_" + family + " 没有人喜欢，说明里却写了旗帜")
            continue
        zh_line, en_line = GIFT_TEXT[want]
        if zh.count("\\n") != 1 or en.count("\\n") != 1 or zh_line not in zh or en_line not in en:
            err("5 Banner_" + family + " 的说明与 GifteeOf 不一致（应当写 " + zh_line[2:] + "）")
    if seen != 89:
        err("5 BestiaryItemCatalogText 里应当有 89 面旗的说明，读到 " + str(seen))
    if "阿稳" in raw or "Awen" in raw:
        err("5 旗帜说明不再写阿稳（快递员没有好感与送礼系统）")


def check_localization():
    """8. 提示键与中英文。"""
    code = read(LOCALIZATION)
    for const, key in (("NoticeBannerEarned", "BossRush_Bestiary_Notice_BannerEarned"),
                       ("NoticeBannerStored", "BossRush_Bestiary_Notice_BannerStored")):
        if not re.search(r"\bconst string " + const + r' = "' + key + r'";', code):
            err("8 BestiaryLocalization 缺 " + const + " = " + key)
        m = re.search(r"\b" + const + r',\s*"([^"]*)",\s*"([^"]*)",', code)
        if not m or "{0}" not in m.group(1) or "{0}" not in m.group(2) or not re.search(r"[一-鿿]", m.group(1)) \
                or re.search(r"[一-鿿]", m.group(2)):
            err("8 " + const + " 要在 Texts 里配中文、英文两句，都带 {0}（旗帜名）")


def main():
    sources = read_compile_sources()
    rules = read(RULES)
    banners = read(BANNERS)
    check_rules(rules)
    check_banners(banners)
    check_banner_dir()
    check_callers(sources)
    check_gifts(rules)
    check_localization()
    if errors:
        print("FAIL: BestiaryBannerGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryBannerGuard（门槛 / 合计击杀 / 倍率 / 只发一次 / 礼物登记 / 页签只读 / 接线 / 提示文本）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
