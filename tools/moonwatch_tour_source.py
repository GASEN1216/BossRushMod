"""从当前正式设计源双端重放巡图版。隔离站点和输出，禁止再次注入美术补丁。"""

import argparse
import hashlib
import json
import shutil
import socket
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TOUR = ROOT / "ArtSource/Moonwatch/5.10-art-tour"
BASE = TOUR / "base510"


def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def export(work):
    expected = TOUR / "export/manifest.json"
    if (
        sha(expected)
        != json.loads((TOUR / "stage6.json").read_bytes())["exportManifest"]
    ):
        raise ValueError("巡图版导出清单与交接记录不符")
    project = work / "source"
    design = Path("docs/design/moonwatch-dam")
    dest = project / design
    export_dir = work / "export"
    work.mkdir(parents=True, exist_ok=False)
    (project / "tools").mkdir(parents=True)
    for name in ("export_moonwatch.mjs", "tidegate_dev_server.py"):
        shutil.copy2(ROOT / "tools" / name, project / "tools")
    for name in ("kit", "proto", "sketch", "../last-shift-yard/vendor"):
        shutil.copytree(ROOT / design / name, dest / name)
    for name in ("layout.js", "prototype.html"):
        shutil.copy2(ROOT / design / name, dest)
    # 换机时允许 Git 的 CRLF 差异，仅将隔离副本还原到验收时的换行。
    for key, digest in json.loads(expected.read_bytes())["sources"].items():
        file = project / key
        if sha(file) != digest:
            lf = file.read_bytes().replace(b"\r\n", b"\n")
            for candidate in (lf, lf.replace(b"\n", b"\r\n")):
                if hashlib.sha256(candidate).hexdigest() == digest:
                    file.write_bytes(candidate)
                    break
            else:
                raise ValueError(
                    f"设计源已变化，无法逐字节重放 5.10-art-tour，文件 {key}"
                )
    # 只换开发服务器端口，避免用到其他会话已启动的原型。
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = str(sock.getsockname()[1])
    script = project / "tools/export_moonwatch.mjs"
    script.write_text(
        script.read_text(encoding="utf8").replace("5486", port), encoding="utf8"
    )
    subprocess.run(
        ["node", "--max-old-space-size=8192", str(script), "--out", str(export_dir)],
        cwd=project,
        check=True,
    )
    if sha(export_dir / "manifest.json") != sha(expected):
        raise ValueError("重放的双端导出清单与巡图版不同，请对照来源及各文件摘要")
    print("TOUR_EXPORT_OK", sha(expected))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("work", type=Path, help="尚不存在的工作目录")
    export(parser.parse_args().work.resolve())
