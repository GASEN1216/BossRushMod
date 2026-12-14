"""望月川 5.2 条件复核期间的发布边界。换包时随设计侧签字更新，不能凭导出自动采纳。"""
import re
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
REVIEWED = {
    "States": "a1c9220f07568c848ba006d6e3aa5e11840ad7bdae19b59807b6c44783f22639",
    "Mechanisms": "77d7f3e31aa7a33020bb2d19854ae9213cc4c24446c37d3e59f06a5cf88fcb4b",
    "Navigation": "742ea4389fa477b2f158bfe55f4912d6287181b630c82527dfb79305d09b2fc4",
}


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def main():
    scene = "Moonwatch/MoonwatchRaidScene.cs"
    assert "private const bool Released = false;" in source(scene), "正式入口未获放行"
    assert body(scene, "internal static bool Enabled") == (
        "#if BOSSRUSH_DEV get { return true; } #else get { return Released; } #endif"
    ), "Dev 和正式入口分支"
    register = body("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs", "internal static void Register(")
    assert register.count("new MoonwatchRuntimeModule()") == 1
    assert "if (MoonwatchRaidScene.Enabled) host.Register(new MoonwatchRuntimeModule());" in register
    assert body(scene, "internal static bool OpenLayer(") == (
        'return !layer.StartsWith("obs", System.StringComparison.Ordinal);'
    ), "观测室所有层均须关闭"
    book = "Integration/WikiContentManager.cs"
    assert 'if (entryId == "map__moonwatch" && !MoonwatchRaidScene.Enabled) continue;' in body(
        book, "private void ParseCatalog("), "正式版隐藏地图目录"
    assert ('if (entryId == "system__achievements_list" && !MoonwatchRaidScene.Enabled) return PublishedAchievements(content);'
            in body(book, "public string LoadEntryContent(")), "正式版成就大全不能列出未开放的九项"
    published = body(book, "private static string PublishedAchievements(")
    assert "BossRushAchievementManager.GetStats().total" in published and (
        "BossRushAchievementManager.GetTotalRewardCash()" in published), "成就统计跟随已注册的清单"
    for lang, title in (("zh", "望月川"), ("en", "Moonwatch Vale")):
        text = (ROOT / "WikiContent" / lang / "system__achievements_list.md").read_text(encoding="utf-8-sig")
        assert title in published and text.splitlines().count("### " + title) == 1, lang + " 成就章节标题"
    transit = "Moonwatch/MoonwatchTransit.cs"
    assert ("if (!MoonwatchRaidScene.OpenLayer(from) || !MoonwatchRaidScene.OpenLayer(to)) continue;"
            in body(transit, "private void BindLinks()")), "关闭双向交互"
    assert ("if (!MoonwatchRaidScene.OpenLayer(to) || hoistBlock || riding || !player.movementControl) return;"
            in body(transit, "private void SwitchRegion(")), "关闭切层"
    assert ("if (!MoonwatchRaidScene.OpenLayer(dest)) continue;"
            in body("Moonwatch/MoonwatchMap.cs", "private void RebuildPoints()")), "关闭地图指引"
    nav = "Moonwatch/MoonwatchNavigation.cs"
    code = source(nav)
    dev = re.search(r"^#if BOSSRUSH_DEV\s+(.*?)^#else\s+(.*?)^#endif", code, re.M | re.S)
    assert dev, "候选摘要必须按构建区分"
    for name, sha in REVIEWED.items():
        assert code.count(sha) == 1 and ('string Reviewed%s = "%s";' % (name, sha)) in dev[1], name + " 仅 Dev"
        assert "string Reviewed%s = null;" % name in dev[2], name + " 正式保持关闭"
    assert "string ReviewedPrint = null;" in code, "未审定灰面摘要"
    data = body(nav, "internal void ReadData(")
    assert "if (hasPrint != (ReviewedPrint != null))" in data
    assert "if (triangles != 258150 || blocks != StateTileCount || layers.Count != 18 || Hops.Count != 71)" in data
    assert "internal const int StateTileCount = 688;" in code
    for path in ("compile_official.bat", "tools/resource_release_manifest.json"):
        raw = (ROOT / path).read_text(encoding="utf-8-sig").lower()
        for name in ("moonwatch_entry", "moonwatch_raid"):
            assert name not in raw, path + " 不得部署或发布 " + name
    print("MoonwatchRaidGuard: PASS (5.2 Dev only, observatory closed, no scene distribution)")


if __name__ == "__main__":
    main()
