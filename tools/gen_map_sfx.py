#!/usr/bin/env python3
"""末班编组站和潮闸镇的声音，全部从真实录音里剪。单声道 48 kHz / PCM16，写进 Assets/Sounds/LastShift 与 Assets/Sounds/Tidegate。

python -I -X utf8 tools/gen_map_sfx.py --src <素材目录> [<素材目录> ...] [--only 文件名 ...]    生成
python -I -X utf8 tools/gen_map_sfx.py --check                                                    只量磁盘上的成品，不要素材

每一段都是一条完整的真实录音：掐头去尾、收一下音量，别的不动——不压缩、不拼碎片、不拿自己叠自己（owner 2026-12-24 对金属声的要求）。
只有三处例外，各写在自己那一张表里：
  STRIKES  一声一声排出来的信号：站台钟两下，押运长的两短哨、三短哨。每一声都是一次单独的敲或吹，中间留空，没有一声用两回。
  MUFFLED  隔着老远听的两段（大闸、站场电铃）：收掉一部分高频。
  LOOPS    海浪要循环：尾巴和开头叠两秒。
官方音效库里有的直接放官方的（潮闸镇灯塔合闸，EnemyStrikeMark.Cue），不在这里。

素材都是 CC0（公有领域，可商用、可修改、不必署名），原文件不进仓库，SOURCES 按 sha256 核对。目录：
  oga/<页面名>/      opengameart.org/content/<页面名>，压缩包解在旁边的 <包名>.x/ 里（和 tools/gen_stormlord_sfx.py 同一套目录）
  git/VCSL/          github.com/sgossner/VCSL
  freesound/<编号>/  freesound.org/s/<编号>/，下的是网站试听用的高清 ogg：cdn.freesound.org/previews/<编号去掉末三位>/<文件名>
"""

import argparse
import hashlib
import subprocess
import wave
from pathlib import Path

import numpy as np

OUT = Path(__file__).resolve().parents[1] / "Assets/Sounds"
RATE = 48000
CEILING = -0.8    # 峰值上限（dBFS）
SPAN = 0.3        # 响度按最响的 0.3 秒算

WINCH, WINCH_SHA = "oga/chain-winch-sounds/winch.zip", "276c46982e4ea7bd1cc1b90e2bcef8b460c967788be7668b83b1a235d198368a"
TUBES = "git/VCSL/Idiophones/Struck Idiophones/Tubular Bells 1/"
# 素材: (相对 --src 的文件, sha256, 压缩包里的录音名；不是压缩包就空着)
SOURCES = {
    "chain #9": (WINCH, WINCH_SHA, "winch - Marker #9"),
    "chain #2": (WINCH, WINCH_SHA, "winch - Marker #2"),
    "chain #8": (WINCH, WINCH_SHA, "winch - Marker #8"),
    "chain 2": (WINCH, WINCH_SHA, "winch - Marker 2"),
    "grit": ("oga/27-metal-audio-samples-sfx/27-Metal-Audio-Samples-blacklodgegames.com_.zip",
             "479e85403898c2ff2d1e2d6a130b8cfb4ae00fbd8cbcaf440917450f996f5232", "metal_grit_02_44k_32bit_stereo"),
    "clank": ("oga/100-cc0-sfx/100-CC0-SFX_0.zip", "a5c135878c132f1c59cca54e60061c296cd0ac27ad031ca2c41b8cd5cab3c706", "metal_06"),
    "tube A#": (TUBES + "chimes_A#3_ff_rr1.wav", "55fcfdb825026629670e3486f47762e6a3c4a89e138990fbd0e65c3f0a1d6a79", ""),
    "tube G#": (TUBES + "chimes_G#3_ff_rr1.wav", "ec7743ccc27b4546f51852965e7d96e97cc14270f6051040c2890fd4d34c24c2", ""),
    "whistle": ("freesound/568995/568995_313970-hq.ogg", "fb85406d4295bdba4bee14489dba62048f2d25efa16189960e0f20c5b9b9a5ef", ""),  # strongbot
    "steam": ("freesound/870876/870876_18412227-hq.ogg", "3eaf90fe621b74a4af24fc7f9dd412804d5afd0c6244ee78ea8660156939a6fd", ""),  # CHallSmith
    "gate squeal": ("freesound/184935/184935_71257-hq.ogg", "a0e4914aafdd307f6540ed632cfa1e945dfea9dc8d20720ef005f3b24b1a1473", ""),  # qubodup
    "bell": ("freesound/675867/675867_2524442-hq.ogg", "1bdad168f9375d118a3d0b6731ea9b2b63e69c3394329d808c78d1641a70463c", ""),  # craigsmith
    "punch": ("freesound/248034/248034_4361022-hq.ogg", "d0a2deeb2e201ed0c781c41ac63abff7967204b732cba5f5a8a10184e8464169", ""),  # sophiehall3535
    "siren": ("freesound/239498/239498_109726-hq.ogg", "9026500a709fc606a82ed626dbfc8139fa19852556dd089352d46563ead6c58c", ""),  # mikewest
    "ship": ("freesound/573826/573826_97550-hq.ogg", "6c7b6cdf82e7296b6476a244cb8fc275e30168e45050c47a4cbbc083b1734c2b", ""),  # TRP
    "foghorn": ("freesound/570906/570906_11519060-hq.ogg", "832399836dd454df0494959093cb48dbe51d07c1a7dc231b03027e76af9cae45", ""),  # bruno.auzet
    "shutter": ("freesound/637583/637583_612689-hq.ogg", "970365c2fcf5af3e557eb2359627fc11e37b7f4795a9b5a8522d5d6c022a23e9", ""),  # kyles
    "buoy": ("freesound/675693/675693_2524442-hq.ogg", "fddb35a9af96c42b515ca70fc3ddc1e20d5c4cc92a60da946a7c30b8ddc4fa47", ""),  # craigsmith
    "crank": ("freesound/395041/395041_7487276-hq.ogg", "7fde7c861d330709e7608ce174ec37b289a01e9d2d69dcc148e3d9cc9bb1df09", ""),  # AslakHostaker
    "pier": ("freesound/838025/838025_11519060-hq.ogg", "61022212dd5ea9abf719a0df8d6b2b58ee873b1650a16b543ff70e50f34c6fb1", ""),  # bruno.auzet
}

# 成品: (素材, 从第几秒, 到第几秒, 收尾几秒淡出, 响度 dBFS)
TAKES = {
    # ---- 末班编组站 ----
    # 押运长的一长哨。
    "LastShift/chief_whistle_long.wav": ("whistle", 12.73, 13.70, .06, -19.0),
    # 列车进站：一声拉满的蒸汽汽笛，自己收住。
    "LastShift/train_whistle.wav": ("steam", .04, 5.32, .30, -14.0),
    # 溜放推车：铁轴干磨，一声尖叫往下滑，停在撞上之前。
    "LastShift/cart_screech.wav": ("gate squeal", 1.95, 3.85, .10, -23.5),
    # 信号工长点名：老式电铃短短一阵，铃碗自己的余音。百兽厅的站台也用它。
    "LastShift/signal_bell.wav": ("bell", .30, 2.20, .25, -21.5),
    # 剪票钳：夹住票、咬断、弹开。咬断那一下在 0.34 秒，正是钳柄压到底（LastShiftTicketPunch.Duration 的一半附近）。
    "LastShift/ticket_punch.wav": ("punch", .42, 1.28, .04, -31.0),
    # 押运班长把车挡推出去：一声沉的撞，四只轮子落地。岚潮武器的钢轨那一招也用它。
    "LastShift/trolley_shove.wav": ("clank", .02, .66, .12, -26.6),

    # ---- 潮闸镇 ----
    # 涨潮警报：手摇警报器由低摇到高，再松手往下掉。隔 15 秒会响第二回，所以只留 10 秒。
    "Tidegate/tide_siren.wav": ("siren", 3.30, 13.30, 2.6, -20.0),
    # 来船：一声长鸣，港湾里的回音。
    "Tidegate/boat_horn.wav": ("ship", .00, 4.95, .60, -15.0),
    # 灯塔点亮：雾号一长声，底下是海。开头留半拍海浪，先让合闸那一下（官方音效，0.45 秒）落下去。
    "Tidegate/lighthouse_ignite.wav": ("foghorn", 14.90, 21.60, 1.4, -17.0),
    # 锈手轮拧到头：使劲一扳，吱地松开，再空转半圈。
    "Tidegate/valve_turn.wav": ("crank", .03, 1.78, .10, -27.0),
    # 大闸提起来：一整扇锈铁门稀里哗啦地起。
    "Tidegate/gate_lift.wav": ("shutter", .28, 4.80, 1.0, -25.5),
    # 渡口的浮标钟：浪推着敲两下，余音自己散。
    "Tidegate/buoy_bell.wav": ("buoy", 7.46, 10.90, .90, -28.5),

    # ---- 潮闸镇的沙老大，时间对着 Tidegate/TidegateSandRig.cs：抡钩 2.0 秒、贴地犁 0.26 秒；吊锤 2.6 秒，放到头顶约 1.5 秒，松闸 0.42 秒砸到底 ----
    # 抡钩那两秒一直在响的链子，稀里哗啦一整条。
    "Tidegate/sand_chain_rattle.wav": ("chain #9", .13, 2.55, .45, -21.5),
    # 铁钩犁进沙里：自己由轻到重、再松下去，最重的半秒盖住犁地和甩开那一下。
    "Tidegate/sand_hook_rake.wav": ("grit", .20, 1.14, .10, -17.0),
    # 链子绷紧、把钩拖回手里。
    "Tidegate/sand_chain_pull.wav": ("chain #2", .28, 1.12, .08, -18.5),
    # 绞盘一格一格往下放，最响的一下正好是铁砣停在头顶。
    "Tidegate/sand_winch_lower.wav": ("chain #8", .12, 2.27, .20, -19.5),
    # 松闸：链子一口气冲出去。
    "Tidegate/sand_winch_release.wav": ("chain 2", .03, .50, .06, -21.0),
}
# 隔得远的声音，高频先散掉：成品 -> (低通的阶数, 频率)。大闸在泻湖那头；电铃挂在站场的杆子上，贴着录的那股尖响收一收，免得扎耳。
MUFFLED = {"Tidegate/gate_lift.wav": (1, 600), "LastShift/signal_bell.wav": (2, 2200)}

# 一声一声排出来的信号: 总长, 收尾几秒淡出, 响度, ((第几秒响, 素材, 从第几秒, 到第几秒, 降几个半音, 比素材原来轻几 dB), ...)
# 三声短哨是同一个人拿同一只哨子在三处各吹的一下，本来就一样响；连着吹的间隔照录音里真人的 0.2–0.3 秒。
SHORT_BLOWS = ((3.695, 3.935), (18.470, 18.672), (15.605, 15.870))
STRIKES = {
    # 广播前的叮——咚。这套管钟没有 F#，第二下用 G# 降两个半音。
    "LastShift/tannoy_chime.wav": (2.9, 1.9, -22.7, ((0.0, "tube A#", 0.0, 2.9, 0, 0.0), (.62, "tube G#", 0.0, 2.9, 2, 4.1))),
    # 押运长封线的两短哨。
    "LastShift/chief_whistle_two.wav": (.57, .04, -21.0, tuple((.30 * i, "whistle", a, b, 0, 0.0) for i, (a, b) in enumerate(SHORT_BLOWS[1:]))),
    # 半血换红灯的三短哨。
    "LastShift/chief_whistle_three.wav": (.75, .04, -21.0, tuple((.24 * i, "whistle", a, b, 0, 0.0) for i, (a, b) in enumerate(SHORT_BLOWS))),
}
# 要循环的: (素材, 从第几秒, 到第几秒, 首尾叠几秒, 整段平均响度)。平均而不是最响：浪头一阵一阵，按最响的算平时就听不见了。
LOOPS = {
    # 岸边的海浪，拍在水泥码头上。沿岸四处和百兽厅共用。
    "Tidegate/sea_waves.wav": ("pier", 4.6, 25.6, 2.0, -36.5),
}


def db(v):
    return 20 * np.log10(max(float(v), 1e-9))


def loudness(x, seconds=SPAN):
    n = min(len(x), int(seconds * RATE))
    total = np.concatenate(([0.0], np.cumsum(x * x)))
    return 10 * np.log10((total[n:] - total[:-n]).max() / n + 1e-12)


def recording(sources, key, start, stop):
    relative, digest, member = SOURCES[key]
    path = next((root / relative for root in sources if (root / relative).is_file()), None)
    if path is None:
        raise SystemExit("素材目录里没有 %s" % relative)
    if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise SystemExit("素材对不上登记的 sha256：%s" % path)
    if member:
        hits = [p for p in path.parent.rglob("*") if p.stem == member and p.suffix in (".wav", ".ogg", ".flac") and not p.name.startswith("._")]
        if len(hits) != 1:
            raise SystemExit("素材 %s/%s 找到 %d 份" % (relative, member, len(hits)))
        path = hits[0]
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"], check=True, capture_output=True).stdout
    x = np.frombuffer(raw, "<f4").astype(float)[int(start * RATE):int(stop * RATE)]
    if len(x) < int(stop * RATE) - int(start * RATE):
        raise SystemExit("素材 %s 没有第 %.2f 秒" % (key, stop))
    return x


def ends(x, fade):
    x = x - x.mean()
    head, tail = int(.004 * RATE), int(fade * RATE)
    x[:head] *= np.linspace(0, 1, head)
    x[-tail:] *= np.cos(np.linspace(0, np.pi / 2, tail)) ** 2
    return x


def struck(sources, seconds, fade, blows):
    from scipy.signal import resample_poly
    out = np.zeros(int(seconds * RATE))
    for at, key, start, stop, down, softer in blows:
        x = recording(sources, key, start, stop)
        if down:
            x = resample_poly(x, round(2 ** (down / 12) * 400), 400)
        begin = int(at * RATE)
        x = ends(x, .02)[:len(out) - begin]
        out[begin:begin + len(x)] += x * 10 ** (-softer / 20)
    return ends(out, fade)


def looped(x, overlap):
    n = int(overlap * RATE)
    turn = np.linspace(0, np.pi / 2, n)
    x = x - x.mean()
    out = x[:-n].copy()
    out[:n] = x[:n] * np.cos(turn[::-1]) + x[-n:] * np.cos(turn)
    return out


def write(name, x, gain):
    path = OUT / name
    path.parent.mkdir(parents=True, exist_ok=True)
    # 先按响度，撞到峰值上限就以峰值为准：不压缩，真录音的起伏照旧。
    gain = min(gain, CEILING - db(np.abs(x).max()))
    with wave.open(str(path), "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes(np.round(x * 10 ** (gain / 20) * 32767).astype("<i2").tobytes())


def build(sources, only):
    from scipy.signal import butter, lfilter  # 只有剪的时候才用得上；守卫只跑 check()，不必等它加载

    def wanted(name):
        return not only or Path(name).name in only
    for name, (key, start, stop, fade, target) in TAKES.items():
        if wanted(name):
            x = recording(sources, key, start, stop)
            if name in MUFFLED:
                x = lfilter(*butter(*MUFFLED[name], fs=RATE), x)
            x = ends(x, fade)
            write(name, x, target - loudness(x))
    for name, (seconds, fade, target, blows) in STRIKES.items():
        if wanted(name):
            x = struck(sources, seconds, fade, blows)
            write(name, x, target - loudness(x))
    for name, (key, start, stop, overlap, target) in LOOPS.items():
        if wanted(name):
            x = looped(recording(sources, key, start, stop), overlap)
            write(name, x, target - loudness(x, len(x) / RATE))


def expected():
    """成品 -> (时长, 响度, 是不是循环)。"""
    rows = {name: (stop - start, target, False) for name, (_, start, stop, _, target) in TAKES.items()}
    rows.update({name: (seconds, target, False) for name, (seconds, _, target, _) in STRIKES.items()})
    rows.update({name: (stop - start - overlap, target, True) for name, (_, start, stop, overlap, target) in LOOPS.items()})
    return rows


def check():
    bad, rows = [], expected()
    for name, (_, _, _, blows) in STRIKES.items():
        if len({blow[1:3] for blow in blows}) != len(blows):
            bad.append("%s 有一声用了两回" % name)
    for name, (length, target, loop) in rows.items():
        path = OUT / name
        if not path.is_file():
            bad.append("缺 " + name)
            continue
        with wave.open(str(path), "rb") as wav:
            if (wav.getframerate(), wav.getnchannels(), wav.getsampwidth()) != (RATE, 1, 2):
                bad.append("%s 应是 48 kHz / 单声道 / PCM16" % name)
                continue
            y = np.frombuffer(wav.readframes(wav.getnframes()), "<i2").astype(float) / 32767
        seconds = len(y) / RATE
        peak, loud = db(np.abs(y).max()), loudness(y, seconds if loop else SPAN)
        print("%-34s %5.2f 秒  峰值 %6.1f  响度 %6.1f%s" % (name, seconds, peak, loud, "（循环，整段平均）" if loop else ""))
        if abs(seconds - length) > .01:
            bad.append("%s 时长 %.2f，应为 %.2f" % (name, seconds, length))
        if peak > CEILING + .05:
            bad.append("%s 峰值 %.1f 超过 %.1f" % (name, peak, CEILING))
        if loud > target + .3 or (loud < target - .3 and peak < CEILING - .3):
            bad.append("%s 响度 %.1f，应为 %.1f" % (name, loud, target))
        if loop:
            # 接缝处那一步不能比平常相邻两点的差大出一截。
            if abs(y[0] - y[-1]) > 6 * np.sqrt(np.mean(np.diff(y) ** 2)):
                bad.append("%s 首尾接不上，每圈会「哒」一声" % name)
        elif max(abs(y[0]), abs(y[-1])) > .003:
            bad.append("%s 头尾没收干净，会有「哒」一声" % name)
    if bad:
        raise SystemExit("两张图的录音不合格：\n  " + "\n  ".join(bad))
    print("两张图的录音 %d 段合格" % len(rows))


def main():
    parser = argparse.ArgumentParser(description="末班编组站、潮闸镇的录音")
    parser.add_argument("--src", type=Path, nargs="+", help="素材目录，可以给几个")
    parser.add_argument("--only", nargs="+", help="只重做这几个文件（只写文件名）")
    parser.add_argument("--check", action="store_true", help="只检查成品")
    args = parser.parse_args()
    if not args.check:
        if args.src is None:
            parser.error("生成要给 --src；只检查用 --check")
        build(args.src, args.only)
    check()


if __name__ == "__main__":
    main()
