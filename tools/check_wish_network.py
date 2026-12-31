"""Probe only the public health URL. No account credentials, player data or submissions."""
import argparse
import json
import time
from urllib.parse import urlsplit
from urllib.request import Request, urlopen

from workshop_wishes import ENDPOINT

API = "https://api.globalping.io/v1/measurements"
CARRIERS = {4134: "电信", 4837: "联通", 9808: "移动"}


def api(path="", payload=None):
    body = json.dumps(payload).encode() if payload else None
    with urlopen(Request(API + path, data=body, headers={
        "User-Agent": "BossRush-Workshop/2", "Content-Type": "application/json"
    }), timeout=20) as res:
        return json.load(res)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--id", help="读取一次已有测量")
    opts = parser.parse_args()
    host = urlsplit(ENDPOINT).hostname
    path = "/v1/health"
    measurement = opts.id or api(payload={
        "type": "http", "target": host,
        "locations": [{"country": "CN", "asn": n, "limit": 2} for n in CARRIERS] +
                     [{"country": "SG", "limit": 1}],
        "measurementOptions": {"protocol": "HTTPS", "request": {"method": "GET", "path": path}}
    })["id"]
    print(API + "/" + measurement, flush=True)
    for _ in range(20):
        time.sleep(2)
        summary = api("/" + measurement)
        if summary["status"] == "finished":
            break
    else:
        raise SystemExit("测量超时")
    if summary["target"] != host or summary["measurementOptions"]["request"]["path"] != path:
        raise SystemExit("目标与当前服务不符")
    passed = set()
    for row in summary["results"]:
        probe, result = row["probe"], row["result"]
        code = result.get("statusCode")
        ms = result.get("timings", {}).get("total")
        asn = probe["asn"]
        print(probe["country"], probe["city"], CARRIERS.get(asn, asn), result["status"], code, ms)
        if probe["country"] == "CN" and code == 200 and result["status"] == "finished":
            passed.add(asn)
    missing = [name for n, name in CARRIERS.items() if n not in passed]
    if missing:
        raise SystemExit("未获得成功样本 " + "、".join(missing))


if __name__ == "__main__":
    main()
