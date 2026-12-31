# 委托回话执行回归

分类：COMPAT。直接链接生产 `OfficialQuestReplies`、共享 `DialogueManager`、`SkyIslandResidentDialogue`（只用它的断句）与 `INPCController`。

执行的规则：任务页或暂停菜单开着时不说；关页后由本人按先后说；接了当场就交的只说交付那句；Esc 归这段对话并跳过剩下的；挨打、倒下、走远、切图、对方停用或销毁时不说或立刻收起，且恢复后不补说；别人在说话就等着；换了人只说眼前这位的；身上有对话角色就用现成的，没有才补一个；装置代收不出声；余响由本人说；说话前后让对方站住、转身再放开；没有官方对话界面时安静跳过。

`run.py` 从委托表、望月川、万间、岚潮、考古学家和天空岛的源码里抽出全部真实台词，逐条过一遍分屏：一字不少、单屏不超、最多六屏。

官方界面、角色层级和 UniTask 播放循环是可控替身（协程与官方对话替身借自 `SkyIslandDialogue`）。真实界面开合、层级查找、观感和多图场景由隔离副本验证。

运行：`python tools/run_runtime_regressions.py --filter QuestReplies`。
反向验证：把改坏的副本路径放进 `QUEST_REPLIES_SOURCE` 再跑 `run.py`，不用动工作区。2026-12-31 有 13 种改坏的写法逐一转红。
