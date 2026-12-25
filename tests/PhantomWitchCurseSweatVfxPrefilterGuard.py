"""诅咒视觉回调只观察已有 Buff，不为无关伤害加载诅咒资源。"""
from pathlib import Path
import re
from ArchitectureStructureGuard import extract_method_body
from cs_source_util import clean_source


def main():
    path = Path("Integration/PhantomWitch/PhantomWitchCurseSweatVfx.cs")
    source = clean_source(path.read_text(encoding="utf-8-sig"))
    hook = re.sub(r"\s+", "", extract_method_body(source, "private static void OnGlobalHurt("))
    lookup = re.sub(r"\s+", "", extract_method_body(source, "private static Buff FindCurse("))
    attach = ("CharacterMainControlcharacter=TryGetTargetCharacter(hurtHealth);"
              "if(character!=null&&FindCurse(character)!=null){TryAttach(character.gameObject);}")
    if attach not in hook or hook.count("TryAttach(") != 1:
        print(f"{path}: OnGlobalHurt must attach only to the hurt character with an existing curse")
        return 1
    if any(call in hook + lookup for call in ("GetCurseBuff(", ".HasBuff(", ".Find(")):
        print(f"{path}: curse observation must not load resources or use a predicate lookup")
        return 1
    match = ("for(inti=0;i<buffs.Count;i++){Buffbuff=buffs[i];"
             "if(buff!=null&&buff.ID==PhantomWitchConfig.CurseBuffID){returnbuff;}}")
    if ("CharacterBuffManagerbuffMgr=TryGetBuffManager(character);" not in lookup
            or "varbuffs=buffMgr.Buffs;" not in lookup or match not in lookup
            or not lookup.endswith("returnnull;}")):
        print(f"{path}: FindCurse must scan the existing buffs for the first live matching ID")
        return 1
    print("PhantomWitchCurseSweatVfxPrefilterGuard: PASS")
    return 0

if __name__ == "__main__":
    raise SystemExit(main())
