"""检查发行 DLL、实际分包归属和远端读写协议。线上探测不新增记录。"""
from datetime import datetime
import json
from pathlib import Path
from urllib.request import Request, urlopen

from workshop_runtime_check import check_assets

ENDPOINT = "https://wish.ballplus.asia/v1/wishes"


def require(ok, message):
    if not ok:
        raise ValueError(message)


def check_binary(root, version):
    dll = (root / "BossRush.dll").read_bytes()
    require(dll.startswith(b"MZ") and ENDPOINT.encode("utf-16-le") in dll
            and b"BuildWishJson" in dll and b"ReadWishResponse" in dll, "候选 DLL 未接入许愿服务")
    for legacy in ("wish_config.dat", "open.feishu.cn", "tenant_access_token"):
        require(legacy.encode("utf-16-le") not in dll, "候选仍依赖旧许愿配置或直接鉴权")
    for lang in ("zh", "en"):
        page = root / "WikiContent" / lang / ("changelog__v" + version.replace(".", "_") + ".md")
        require(page.is_file() and version in page.read_text(encoding="utf-8-sig"), f"缺少 {lang} 版发行说明 {version}")
    for suffix in ("", ".png"):
        require((root / ("Assets/buildings/starwish_fountain" + suffix)).is_file(), "缺少许愿台模型或图标")


def check_package(merged, core, version):
    check_assets(merged)
    for folder in (merged, core):
        check_binary(folder, version)


def probe(version):
    def request(url, body=None):
        data = json.dumps(body, ensure_ascii=False).encode() if body else None
        req = Request(url, data=data, headers={"Content-Type": "application/json", "User-Agent": "BossRush-Workshop/" + version})
        with urlopen(req, timeout=15) as res:
            require(res.status == 200 and res.url == url, "许愿接口状态异常或发生跳转")
            value = json.load(res)
        require(isinstance(value, dict) and value.get("code") == 0, "许愿服务未就绪")
        return value

    fields = {"时间": datetime.now().strftime("%Y-%m-%d %H:%M:%S"), "版本": "v" + version,
              "玩家名": "匿名校验", "场景": "Release", "语言": "zh-CN", "心愿内容": "许愿台发布检查"}
    ack = request(ENDPOINT.removesuffix("wishes") + "check", {"fields": fields})
    require(ack.get("ok") is True, "许愿写入参数或目标表字段不匹配")
    feed = request(ENDPOINT)
    require(set(feed) == {"code", "data"} and isinstance(feed["data"], dict)
            and set(feed["data"]) == {"items"}, "弹幕接口返回了意外字段")
    items = feed["data"]["items"]
    require(isinstance(items, list) and len(items) <= 500, "弹幕列表格式或大小异常")
    for row in items:
        require(isinstance(row, dict) and set(row) == {"fields"} and isinstance(row["fields"], dict)
                and set(row["fields"]) == {"时间", "心愿内容"}
                and all(isinstance(v, str) for v in row["fields"].values()), "弹幕字段不合规")
    print("许愿服务预检通过，未写入心愿")


def before_upload(folder, version):
    import stage_workshop_items as stage
    cfg = stage.load_config()
    problems = stage.verify(folder, cfg, stage.load_rules(cfg))
    require(not problems, f"拆分包不完整或与合集不符 {problems[:3]}")
    dirs = {k: Path(folder) / d / name for k, d, name, _ in stage.item_layout(cfg)}
    for key, root in dirs.items():
        require(stage.read_ini(root / "info.ini").get("version") == version, f"{key} 的版本不一致")
    check_package(dirs["merged"], dirs["core"], version)
    probe(version)
