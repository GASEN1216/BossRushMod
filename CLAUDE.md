# CLAUDE.md

本仓库的协作规则在 `AGENTS.md`，下面一行把它导入 Claude Code 的上下文。本文件不维护独立规则。

@AGENTS.md

开工先运行 `python tools/task_context.py --module <id>`；id 见 `MODULES.md`。

子目录另有专项规则：在 `Integration/`、`Patches/`、`Utilities/`、`ZombieMode/`、`DebugAndTools/`、`SkyIsland/`、`Common/UI/`、`tests/`、`docs/`、`wiki-site/` 下工作时，先读该目录的 `AGENTS.md`。

隔离游戏自动化测试（只用隔离副本、打开即静音、用完 `down`）见 `AGENTS.md` §8。
