#!/usr/bin/env python3
"""逐字执行天空岛纪念品、蛙卵和头目补发入口，链接真实库存事务验证失败回滚。"""
from pathlib import Path
import hashlib
import subprocess

ROOT = Path(__file__).resolve().parents[3]
HERE = Path(__file__).resolve().parent
OUT = ROOT / "Build" / "runtime-regressions" / "SkyIslandDelivery"


def method(source, marker):
    start = source.index(marker)
    opening = source.index("{", start)
    depth = 0
    for i in range(opening, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return source[start:i + 1]
    raise ValueError(marker)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    source_path = ROOT / "Integration" / "SkyIsland" / "SkyIslandItems.cs"
    source = source_path.read_text(encoding="utf-8-sig")
    extracted = method(source, "internal static bool TryGive(int typeId, bool toStorage, Func<bool> recordGrant")
    extracted += "\n" + method(source, "internal static bool TryGiveWithReceipt(")
    sky = ROOT / "SkyIsland"
    fieldcraft = (sky / "SkyIslandFieldcraft.cs").read_text(encoding="utf-8-sig")
    gnats = (sky / "SkyIslandGnats.cs").read_text(encoding="utf-8-sig")
    loot = (sky / "SkyIslandBossLoot.cs").read_text(encoding="utf-8-sig")
    generated = """using System;
using ItemStatsSystem;
namespace BossRush {
public static class SkyIslandItems {
private sealed class Definition { }
private const string LogPrefix = "[SkyIslandItems] ";
private static Definition GetDefinition(int typeId) { return typeId == BossRushItemIds.SkyIslandHomecomingBadge ? new Definition() : null; }
""" + extracted + "\n}\n" + "internal sealed partial class SkyIslandFieldcraft {\n" + method(fieldcraft, "internal bool ConsumeOne(int typeId)")
    # 旧实现保留在修复前的复现里；修复后生产只复用事务，不再保留第二份扣料算法。
    if "private static bool ConsumeFromPack(int typeId, int count)" in fieldcraft:
        generated += "\n" + method(fieldcraft, "private static bool ConsumeFromPack(int typeId, int count)")
    generated += "\n}\ninternal sealed partial class SkyIslandGnats {\n" + method(gnats, "internal bool TakeSpawn(out string message)")
    generated += "\n}\ninternal static class SkyIslandBossLoot {\n" + method(loot, "private static bool TryAddFresh(Item characterItem, int typeId)")
    generated += "\ninternal static bool Give(Item character, int id) { return TryAddFresh(character, id); }\n}\n}"
    npc = ROOT / "Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcStoryPlayer.cs"
    ticket = ROOT / "LastShiftYard/LastShiftStory.cs"
    bandage = ROOT / "LastShiftYard/LastShiftYuXiang.cs"
    rewards = ROOT / "Utilities/OfficialQuests/OfficialQuestItems.cs"
    generated += "\nnamespace BossRush { internal sealed partial class SettlementCases {\n"
    for path, names in ((npc, ("private void CompleteStory(", "private void TryGrantReward(", "internal void RetrySeenRewards(")),
                        (ticket, ("private static bool GiveStub(",)), (bandage, ("internal bool GiveBandage(",))):
        for name in names:
            generated += method(path.read_text(encoding="utf-8-sig"), name) + "\n"
    generated += "} internal static class OfficialQuestItems {" + method(rewards.read_text(encoding="utf-8-sig"), "internal static bool TryPlace(") + "}}"
    nurse = ROOT / "Integration/NPCs/Nurse/NurseNPCController.cs"
    supply = ROOT / "ZombieMode/ZombieModeRewardNpcServices.cs"
    generated += "\nnamespace BossRush { internal partial class DecemberRewards {\n"
    # 从正式配置提取奖励件数、TypeID 和旧档领取键，夹具与运行时使用同一份声明。
    config_fields = {
        "Integration/Affinity/NPCs/NurseAffinityConfig.cs": ("NPC_ID", "LEVEL3_REWARD_KEY", "LEVEL8_REWARD_KEY"),
        "Integration/Items/CalmingDropsConfig.cs": ("TYPE_ID", "REWARD_COUNT"),
        "Integration/Items/PeaceCharmConfig.cs": ("TYPE_ID",),
    }
    for filename, fields in config_fields.items():
        path = ROOT / filename
        lines = path.read_text(encoding="utf-8-sig").splitlines()
        generated += "private static class " + path.stem + " {\n"
        for field in fields:
            (declaration,) = (line for line in lines if "public const " in line and " " + field + " =" in line)
            generated += declaration + "\n"
        generated += "}\n"
    for path, signatures in [(nurse, ["private void TryGrantStoryReward(", "internal void RetrySeenStoryRewards(",
                                       "private bool GiveRewardItem(", "public bool TryGiveRewardItem("]),
                             (supply, ["private bool TryDeliverZombieModeItemToPlayerOrDrop("])]:
        for signature in signatures:
            generated += method(path.read_text(encoding="utf-8-sig"), signature) + "\n"
    rescue = (ROOT / "Integration/BossRushEquipmentRescue.cs").read_text(encoding="utf-8-sig")
    prefix = next(line for line in rescue.splitlines() if "const string FallbackNamePrefix =" in line)
    generated += "} internal static class BossRushEquipmentRescue {" + prefix
    generated += method(rescue, "internal static bool IsFallbackShell(") + "} }"
    (OUT / "Generated.cs").write_text(generated, encoding="utf-8")
    linked = [sky / "SkyIslandInventoryTransaction.cs", ROOT / "Utilities/InteractableLootboxInventoryHelper.cs",
              ROOT / "Config/ConfigItemIds.cs"]
    (OUT / "source-hashes.txt").write_text(
        "".join(hashlib.sha256(p.read_bytes()).hexdigest() + " " + p.relative_to(ROOT).as_posix() + "\n"
                for p in [source_path, sky / "SkyIslandFieldcraft.cs", sky / "SkyIslandGnats.cs", sky / "SkyIslandBossLoot.cs", npc, ticket, bandage, rewards, nurse, supply] + linked),
        encoding="utf-8")
    project = OUT / "SkyIslandDelivery.csproj"
    project.write_text(
        '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType>'
        '<TargetFramework>net8.0</TargetFramework><LangVersion>7.3</LangVersion>'
        '<EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup>'
        '<Compile Include="' + str(OUT / "Generated.cs") + '"/><Compile Include="'
        + str(HERE / "Program.cs") + '"/><Compile Include="' + str(HERE / "Stubs.cs")
        + '"/>' + ''.join('<Compile Include="' + str(p) + '"/>' for p in linked)
        + '<Compile Include="' + str(HERE / 'SettlementCases.cs') + '"/><Compile Include="' + str(HERE / "DecemberRewards.cs") + '"/><Compile Include="' + str(HERE / "InventoryRegression.cs") + '"/></ItemGroup></Project>', encoding="utf-8")
    import sys
    sys.path.insert(0, str(ROOT / "tools"))
    from run_runtime_regressions import run_project_fixture
    code, output = run_project_fixture(project, OUT, ROOT)
    print(output)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
