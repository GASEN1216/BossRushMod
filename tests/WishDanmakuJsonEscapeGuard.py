"""用聚合入口的独立构建执行生产 JSON、许愿提交和弹幕拉取代码。"""
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from run_runtime_regressions import PROJECT_FIXTURES, run_project_fixture

if __name__ == "__main__":
    name = "WishDanmaku"
    project = ROOT / "tests/fixtures" / name / PROJECT_FIXTURES[name]
    code, output = run_project_fixture(project, ROOT / "Build/runtime-regressions" / name, ROOT)
    print(output if code else "WishDanmakuJsonEscapeGuard: PASS")
    sys.exit(code)
