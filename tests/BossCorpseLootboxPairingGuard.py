#!/usr/bin/env python3
"""BossCorpseLootboxPairingGuard — BossRush 本波 Boss 尸体箱只标记自己那只（CR-2026-11-29-001）。

07ea620f 让 HandleBossDeath 对本波每只 Boss 死亡按 3 米范围搜箱打 BossRush 标记，
旁边的原版箱、别的尸体箱、开局难度奖励箱都会被标上；垃圾桶「清空所有箱子」会连同里面的东西一起删掉。
这几条结构不能退回去：

1. HandleBossDeath 不再按范围搜箱（不调 DecorateLootboxesNearPosition），改调 DecorateCorpseLootboxOf。
2. 配对只认官方 CreateFromItem 的源 Item 与 Boss 的 CharacterItem 是同一个对象（ReferenceEquals）。
3. 官方 CreateFromItem 后置（TombLootboxPatch）把每只新建箱交给 NoteCorpseLootboxCreated；
   两头谁先到都能配上（建箱记录 + 待配对），记录按帧过期、待配对有上限。
"""
import re
import sys
from pathlib import Path
from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parent.parent
WAVE_DEATHS = ROOT / "WavesArena/WavesArenaRuntimeModule_WaveDeaths.cs"
LOOTBOX = ROOT / "Interactables/BossRushCorpseLootboxPairing.cs"
TOMB_PATCH = ROOT / "Patches/Death/TombLootboxPatch.cs"


def compact(text):
    return re.sub(r"\s+", "", text or "")


def body_of(source, signature):
    at = source.find(signature)
    if at < 0 or source.find(signature, at + 1) >= 0:
        return ""
    brace = source.find("{", at)
    if brace < 0:
        return ""
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return compact(source[brace:i + 1])
    return ""


def ordered(text, tokens):
    at = 0
    for token in tokens:
        found = text.find(token, at)
        if found < 0:
            return False
        at = found + len(token)
    return True


def main():
    errors = []

    def require(condition, message):
        if not condition:
            errors.append(message)

    deaths = clean_source(WAVE_DEATHS.read_text(encoding="utf-8"))
    lootbox = clean_source(LOOTBOX.read_text(encoding="utf-8"))
    tomb = clean_source(TOMB_PATCH.read_text(encoding="utf-8"))

    handle = body_of(deaths, "internal void HandleBossDeath(CharacterMainControl bossMain, DamageInfo damageInfo)")
    require(handle != "", "找不到 HandleBossDeath")
    require("DecorateLootboxesNearPosition" not in handle, "HandleBossDeath 不许再按范围搜箱打标记")
    require(ordered(handle, ["if(!IsCurrentWaveBossMember(bossMain))", "BossRushLootboxUtility.DecorateCorpseLootboxOf(owner,bossMain);"]),
            "HandleBossDeath 在本波成员校验之后只标记这只 Boss 自己的尸体箱")

    note = body_of(lootbox, "internal static void NoteCorpseLootboxCreated(Item source, InteractableLootbox lootbox)")
    require(ordered(note, ["if(frame-pending.Frame>CorpseLootboxPairingFrames){PendingCorpseLootboxPairings.RemoveAt(i);continue;}",
                           "if(ReferenceEquals(pending.Source,source))", "PendingCorpseLootboxPairings.RemoveAt(i);",
                           "DecorateLootbox(lootbox,pending.Owner,false);", "return;",
                           "RecentCorpseLootboxes[recentCorpseLootboxCursor]=newCorpseLootboxPairing{Source=source,Lootbox=lootbox,Frame=frame};"]),
            "建箱后置：先清过期待配对，再配同源的待配对，配不上就记下这只箱子（复审：过期的不再认）")
    reset = body_of(lootbox, "internal static void ResetCorpseLootboxPairings()")
    require(ordered(reset, ["Array.Clear(RecentCorpseLootboxes,0,RecentCorpseLootboxes.Length);", "recentCorpseLootboxCursor=0;",
                            "PendingCorpseLootboxPairings.Clear();"]),
            "记录与待配对可整体清空")
    arena = clean_source((ROOT / "WavesArena/WavesArenaRuntimeModule.cs").read_text(encoding="utf-8"))
    for signature in ("public override void OnSceneLoaded(SceneRuntimeContext context)", "public override void OnDestroy()"):
        require("BossRushLootboxUtility.ResetCorpseLootboxPairings();" in body_of(arena, signature),
                "竞技场模块 " + signature.split("(")[0].split()[-1] + " 清掉尸体箱配对记录")

    decorate = body_of(lootbox, "internal static void DecorateCorpseLootboxOf(ModBehaviour owner, CharacterMainControl character)")
    require(ordered(decorate, ["source=character!=null?character.CharacterItem:null;",
                               "if(!ReferenceEquals(recent.Source,source))", "continue;",
                               "if(frame-recent.Frame>CorpseLootboxPairingFrames||recent.Lootbox==null)continue;",
                               "DecorateLootbox(recent.Lootbox,owner,false);", "return;",
                               "if(PendingCorpseLootboxPairings.Count>=CorpseLootboxPendingLimit)",
                               "PendingCorpseLootboxPairings.Add(newCorpseLootboxPairing{Source=source,Owner=owner,Frame=frame});"]),
            "Boss 死亡：按 CharacterItem 身份认箱，没建箱就挂待配对（有上限）")
    require("Physics.OverlapSphere" not in decorate and "Physics.OverlapSphere" not in note, "精确配对不做物理范围查询")

    postfix = body_of(tomb, "public static void Postfix(")
    require(ordered(postfix, ["BossRushLootboxUtility.NoteCorpseLootboxCreated(item,__result);", "ModBehaviourinst=ModBehaviour.Instance;"]),
            "官方 CreateFromItem 后置先把新建箱交给配对（不受死神系统早返影响）")

    if errors:
        print("FAIL BossCorpseLootboxPairingGuard")
        for error in errors:
            print("  - " + error)
        return 1
    print("PASS BossCorpseLootboxPairingGuard")
    return 0


if __name__ == "__main__":
    sys.exit(main())
