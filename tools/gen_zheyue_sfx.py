#!/usr/bin/env python3
"""「折月」的全套音效，双声道 48 kHz / PCM16，写到 Assets/Sounds/NewWeapons/。

python -X utf8 tools/gen_zheyue_sfx.py --src <素材目录>                    生成
python -X utf8 tools/gen_zheyue_sfx.py --src <素材目录> --check            核对磁盘上的文件与重新混音的一致，并量响度关系
python -X utf8 tools/gen_zheyue_sfx.py --src <素材目录> --demo <wav>       按游戏里的时间点拼一段完整试听

结构照 owner 指的参考视频（只学做法，不用它的任何声音），实测数字见 docs/guides/melee-hit-feel/references/视频拆解.md「声音」：
1. 连斩底下有一条一直往上爬的长音，谷底只比峰低几分贝。以前每刀之间掉到 -45 分贝，听着是一串敲击，不是一整套。
2. 每一下是 0.3 秒厚实、各频段齐平的一声，不是一颗短响。
3. 攒满时留一根长音，收剑后的长音从同一个音高接着爬。
4. 重劈前高频抽空、只留低频；重劈的低音比撞击晚 0.15 秒涌上来，比撞击还响，撑一秒。
5. 碎裂这一声不照参考：owner 要「破音般的炸裂感」，嫌原来拖太久。先把重劈的尾巴抽掉空一下，再一声推到削平，一秒收完。

素材全部来自 OpenGameArt、CC0（可商用、可修改、不必署名）：一部分和「沙鹰刺客模组」同一批，登记在
tools/gen_deagle_spin_sfx.py 的 SOURCES；其余（金属磕碰、爆炸、碎裂、碎玻璃、远处闷响）登记在下面。
25-CC0-bang-sfx.zip 和 sfx_breaking_and_falling.zip 也要解在素材目录里（和那两个压缩包一样，放哪个子目录都行）。
重劈和碎裂整声都是真录音叠的，低音也是：炮声、爆炸和闷响降调到 40–200 Hz，不用正弦（正弦做的低音是一根直线，听着发闷）。
长音是拿真风声激出来的窄带音。只有收剑和停顿底下那一点低音是合成的，两处都很轻。
"""

import argparse
import hashlib
import sys
import wave
from pathlib import Path

import numpy as np
from scipy import signal

sys.path.insert(0, str(Path(__file__).resolve().parent))
import gen_deagle_spin_sfx as base  # noqa: E402

RATE, OUT, CLICKS = base.RATE, base.OUT, base.CLICKS
base.SOURCES.update({
    "clink1_0.wav": (base.PAGE + "metal-impact-sounds", "0d439cd2b1f36f501b94c39661e39f91d160affe25c79f77dff7a2cd0ed7eadd"),
    "clink2.wav": (base.PAGE + "metal-impact-sounds", "ecbf5a221f2aff32376b8584eea875d0b7d9963d22f6c16e237f5e7b63f51dc2"),
    "25-CC0-bang-sfx.zip": (base.PAGE + "25-cc0-bang-firework-sfx", "c0c9ecc11e2dc0d190f0cced755569858234b8528286bc83becb6314c663407f"),
    "sfx_breaking_and_falling.zip": (base.PAGE + "75-cc0-breaking-falling-hit-sfx", "e6ee04d91c5f4d30cfda1260d2c9d1faf96fda36319287215fbd07bcb1a80451"),
    "glass_breaking.wav": (base.PAGE + "glass-break", "37d29069c885afe3f7ca639293fa679fb6511a6a1e54316f0e403e4493f502b3"),
    "NenadSimic - Muffled Distant Explosion.wav": (base.PAGE + "muffled-distant-explosion", "13a0bf75af94ec6d332bc71cba489b573466e05c4b17288158b3d683b41de39f"),
})
CLINKS = (("clink1_0.wav", 0.030, 0.30), ("clink2.wav", 0.040, 0.25), ("clink3.wav", 0.024, 0.28))
MUFFLED = "NenadSimic - Muffled Distant Explosion.wav"
SHARDS = ("bfh1_glass_falling_01.ogg", "bfh1_glass_falling_02.ogg", "bfh1_glass_falling_03.ogg", "bfh1_glass_falling_04.ogg",
          "bfh1_glass_hit_01.ogg", "bfh1_glass_hit_02.ogg", "bfh1_glass_breaking_05.ogg")
AIRS = ("swosh-23.flac", "swosh-28.flac", "swosh-31.flac", "swosh-32.flac", "swosh-35.flac", "swosh-41.flac")
GAPS = (0.42, 0.37, 0.32, 0.28, 0.24, 0.21, 0.18, 0.16)
FOLDS, QUICKS, SHEATH, SHATTER = 9, 8, 0.35, 0.82
TRAVEL = 0.56                               # 一刀飞过去占这一拍的几成（ZheyueRules.TravelSeconds）
PAUSE = 0.50 + GAPS[-1] * (1 - TRAVEL)      # 最后一记快刀落完到重劈起手：代码在这一刻收长音、放 hold
EDGES = np.array([40, 80, 160, 320, 640, 1280, 2500, 5000, 10000, 20000], float)
CALL = 1976.0       # 攒满那根长音的音高；收剑后的长音从它开始爬
CLIMB = 1.5         # 一路爬到五度以上


def span(seconds):
    return np.arange(int(RATE * seconds)) / RATE


def db(value):
    return 10 ** (value / 20)


def level(x):
    return 10 * np.log10(np.mean(x ** 2) + 1e-12)


def curve(points, n):
    """[(秒, 分贝), ...] 连成一条增益曲线。"""
    at, gain = zip(*points)
    return db(np.interp(np.arange(n) / RATE, at, gain))


def bands(x, start, stop):
    """九个频段各有多响，和量参考视频时同一套算法。"""
    size, total, count = 2048, np.zeros(9), 0
    hz = np.arange(size // 2) * RATE / size
    for at in range(int(start * RATE), max(int(start * RATE) + 1, int(stop * RATE)), size // 4):
        frame = np.zeros(size)
        a, b = max(0, at - size // 2), min(len(x), at + size // 2)
        if b > a:
            frame[a - at + size // 2:b - at + size // 2] = x[a:b]
        power = np.abs(np.fft.rfft(frame * np.hanning(size))[:size // 2]) ** 2 / (size * size / 16)
        total += [power[(hz >= EDGES[j]) & (hz < EDGES[j + 1])].sum() for j in range(9)]
        count += 1
    return 10 * np.log10(total / count + 1e-12)


def shape(x, target, start, stop, limit=26):
    """把 start 到 stop 这一段调成 target 的九段频响，整条按同一个滤波走。"""
    centre = np.log(np.sqrt(EDGES[:-1] * EDGES[1:]))
    hz = np.fft.rfftfreq(len(x), 1 / RATE)
    for _ in range(4):
        gain = np.clip(np.asarray(target, float) - bands(x, start, stop), -limit, limit)
        x = np.fft.irfft(np.fft.rfft(x) * db(np.interp(np.log(np.maximum(hz, 20)), centre, gain)), len(x))
    return x


def air(bank, seconds, seed, low=0.55, high=1.5):
    """不断的风：把几条长风声切成碎粒随机叠起来，没有循环感。"""
    rng = np.random.default_rng(seed)
    x = np.zeros(int(RATE * (seconds + 0.4)))
    grain = int(0.16 * RATE)
    window = np.hanning(grain)
    for at in range(0, len(x) - grain, grain // 7):
        clip = bank.read(AIRS[rng.integers(len(AIRS))])
        pitch = rng.uniform(low, high)
        need = int(grain * pitch) + 2
        where = rng.integers(0, max(1, len(clip) - need))
        piece = np.interp(np.arange(grain) * pitch, np.arange(need), np.resize(clip[where:where + need], need))
        x[at:at + grain] += piece / (np.sqrt(np.mean(piece ** 2)) + 1e-3) * window
    x = x[int(0.2 * RATE):][:int(seconds * RATE)]
    return x / np.sqrt(np.mean(x ** 2))


def sing(breath, hz, width):
    """用真风声激出来的音：取风声里窄窄一条，搬到 hz（可以随时间滑）。带着风自己的起伏，不像电子音。"""
    hz = np.broadcast_to(np.asarray(hz, float), (len(breath),))
    t = np.arange(len(breath)) / RATE
    slow = signal.sosfiltfilt(signal.butter(2, width, "low", fs=RATE, output="sos"),
                              np.stack([breath * np.cos(2 * np.pi * 900 * t), breath * np.sin(2 * np.pi * 900 * t)]))
    slow /= np.sqrt(np.mean(slow ** 2)) + 1e-9
    steady = 0.75 + 0.45 * slow          # 一半稳、一半抖
    phase = 2 * np.pi * np.cumsum(hz) / RATE
    return (steady[0] * np.cos(phase) + steady[1] * np.sin(phase)) * 0.8


def low(seconds, points, hz, warm=1.6):
    """收剑和停顿底下那一点低音：hz 可以是曲线。压出一点泛音，小喇叭也听得到。"""
    n = int(seconds * RATE)
    phase = 2 * np.pi * np.cumsum(np.broadcast_to(np.asarray(hz, float), (n,))) / RATE
    x = np.sin(phase) * curve(points, n)
    return np.tanh(warm * x) / np.tanh(warm)


def hall(x, seconds, decay, seed, bright=5200):
    """把一下拉成一片：和一段衰减的噪声卷积。"""
    t = span(seconds)
    ir = np.random.default_rng(seed).standard_normal(len(t)) * np.exp(-t / decay) * np.clip(t / 0.003, 0, 1)
    ir = signal.sosfilt(signal.butter(1, bright, "low", fs=RATE, output="sos"), ir)
    return signal.fftconvolve(x, ir / np.sqrt(np.sum(ir ** 2)))[:len(x)]


def widen(mid, side_db, seed):
    """两侧的宽度：中间那份打散相位、去掉低音，再左右反相加进去。合成单声道时正好抵消，不会丢东西。"""
    side = signal.sosfilt(signal.butter(2, 260, "high", fs=RATE, output="sos"), hall(mid, 0.05, 0.016, seed, 9000))
    side *= db(side_db)
    return np.stack([mid + side, mid - side], axis=1)


def pack(mid, seconds, side_db, seed, tail, peak_db=-0.8, spread=None):
    x = widen(mid[:int(seconds * RATE)], side_db, seed)
    if spread is not None:
        x += np.stack([spread, -spread], axis=1)
    x = signal.sosfilt(signal.butter(2, 28, "high", fs=RATE, output="sos"), x, axis=0)
    top = db(peak_db)
    x = np.where(np.abs(x) > 0.6 * top, np.sign(x) * top * (0.6 + 0.4 * np.tanh((np.abs(x) / top - 0.6) / 0.4)), x)
    n = int(RATE * tail)
    x[-n:] *= (np.cos(np.linspace(0, np.pi / 2, n)) ** 2)[:, None]
    x[:96] *= np.linspace(0, 1, 96)[:, None]
    return np.round(x * 32767).astype("<i2").tobytes()


def slab(bank, seconds, pitch, seed, metal=0.5):
    """一记厚的：真机件和金属碰响叠三个高度，压实，再拉成一片。"""
    track = base.Track(seconds)
    at = 0.012
    name, a, b = CLINKS[seed % 3]
    track.strike(at, bank.cut(name, a, b, 0.90 * pitch, low=900, high=12000, fade=0.12), metal)
    track.strike(at, bank.cut(name, a, b, 0.42 * pitch, low=300, high=6000, fade=0.14), metal * 0.8)
    track.strike(at, bank.cut(CLICKS, 16.292, 16.33, 0.55 * pitch, low=400, high=9000, fade=0.03), 0.8)
    track.strike(at, bank.cut(CLICKS, 18.055, 18.19, 0.36 * pitch, low=120, high=2600, fade=0.10), 0.9)
    track.strike(at, bank.cut(CLICKS, 18.055, 18.19, 0.17 * pitch, low=45, high=700, fade=0.16), 0.9)
    x = np.tanh(3.0 * track.x)
    return x + 0.9 * hall(x, 0.40, 0.16, seed + 40)


def cleave(bank, seconds, fast, seed):
    """剑划过去：两条真挥声一高一低，最响处在 0.05 秒。"""
    track = base.Track(seconds)
    track.swing(0.050, bank.cut(("swosh-17.flac", "swosh-16.flac", "swosh-12.flac")[seed % 3], pitch=1.2 * fast, low=250), 0.8)
    track.swing(0.060, bank.cut("swosh-03.flac", 0.0, 0.34, 0.95, low=60, high=700, fade=0.12), 0.8)
    return track.x


def blow(bank, seconds, target, points, pitch, seed, metal=0.5, fast=1.0):
    """左键和快刀共用：风 + 剑划过 + 一记厚的，调成齐平的频响，再按 points 走响度。"""
    n = int(seconds * RATE)
    x = 0.55 * slab(bank, seconds, pitch, seed, metal) / 1.0
    x = x + 0.9 * cleave(bank, seconds, fast, seed) + 0.16 * air(bank, seconds, seed + 100, 0.8, 1.8)
    x = shape(x, target, 0.02, 0.20)
    # 先把响度压平，再按曲线走：参考里每一下前 0.3 秒几乎一样响，不是一点就没
    follow = np.sqrt(signal.sosfiltfilt(signal.butter(1, 14, "low", fs=RATE, output="sos"), x ** 2).clip(1e-9))
    x = x / (follow + 0.25 * np.max(follow))
    x = shape(x / np.sqrt(np.mean(x[:int(0.2 * RATE)] ** 2)) * db(-20), target, 0.02, 0.20)
    return x * curve(points, n)


def draw(bank, i):
    """画一道折痕：厚的一声，尾巴留一根音，一道比一道高，第九道正好落在长音的音高上。"""
    seconds = 0.62
    target = np.array([-28, -26, -29, -30, -29, -24, -26, -29, -38]) - 1.0 + 0.25 * i
    x = blow(bank, seconds, target, [(0, 0), (0.28, -1), (0.40, -13), (0.62, -40)], 2 ** (i / 24), i, 0.6)
    n, note = len(x), CALL * 2 ** ((i - 8) / 12)
    breath = air(bank, seconds, 300 + i)
    ring = sing(breath, note, 9) + 0.35 * sing(breath[::-1], note * 1.504, 9) + 0.18 * sing(breath, note * 0.461, 7)
    x = x + ring * curve([(0, -60), (0.03, -31), (0.30, -33), (0.62, -46)], n)
    return pack(x, seconds, -15, i, 0.12)


def full(bank):
    """九道攒满：一根长音悬着，等你收剑。"""
    seconds = 4.2
    n = int(seconds * RATE)
    breath = air(bank, seconds, 390)
    x = sing(breath, CALL, 5) + 0.30 * sing(breath[::-1], CALL * 1.112, 5) + 0.26 * sing(breath, CALL * 0.461, 4) + 0.10 * sing(breath, CALL * 3.0, 9)
    x *= curve([(0, -60), (0.05, -27), (1.2, -30), (4.2, -48)], n)
    return pack(x + air(bank, seconds, 391) * curve([(0, -60), (0.2, -46), (4.2, -58)], n), seconds, -13, 21, 0.6)


def bed(bank):
    """飞的时候一直垫在底下的那条：从收剑起，音往上爬，风越来越急，低频一直在滚。停顿和落地由代码收掉。"""
    ride = SHEATH + sum(GAPS)
    seconds = ride + 0.45
    t = span(seconds)
    k = np.clip((t - SHEATH * 0.6) / (ride - SHEATH * 0.6), 0, 1)
    hz = CALL * CLIMB ** (k ** 1.25)
    a, b, c = air(bank, seconds, 401), air(bank, seconds, 402), air(bank, seconds, 403, 0.35, 0.7)
    wind = shape(0.6 * a + 0.6 * c, [-27, -26, -30, -31, -32, -31, -31, -34, -44], 0.6, 2.2)
    song = (sing(a, hz, 11) + 0.55 * sing(b, hz * 1.392, 13) + 0.45 * sing(b, hz * 0.70, 22) + 0.40 * sing(a[::-1], hz * 0.885, 22)
            + 0.20 * sing(b[::-1], hz * 2.02, 26))
    roll = sing(c, 58, 16) + 0.6 * sing(c[::-1], 104, 26)
    roll *= db(-27 - level(roll))
    n = len(t)
    x = (wind + 0.8 * roll) * curve([(0, -40), (0.12, -14), (SHEATH, -1), (ride * 0.7, 1.5), (ride, 3), (seconds, 3)], n)
    x += song * curve([(0, -60), (0.10, -32), (SHEATH, -28), (ride * 0.7, -26), (ride, -24), (seconds, -25)], n)
    return pack(x, seconds, -13, 22, 0.20)


def quick(bank, i):
    """快刀：压在长音上面，一刀比一刀沉、比一刀亮。身子里有一团往上翻的低中频。"""
    k = i / (QUICKS - 1)
    seconds = 0.60
    target = np.array([-26 + 2 * k, -23 + 2 * k, -22 + 3 * k, -25, -25, -21 + k, -24 + 3 * k, -28 + 2 * k, -37 + 3 * k]) - 1.0
    hold = GAPS[i] * 0.66
    x = blow(bank, seconds, target, [(0, 0), (hold, -1.5), (hold + 0.14, -8), (0.60, -36)], 0.95 + 0.25 * k, i + 3, 0.45, 1 + 0.25 * k)
    t = span(seconds)
    heave = sing(air(bank, seconds, 440 + i), 118 + (75 + 25 * k) * np.clip(t / 0.22, 0, 1), 20)
    x = x + heave * curve([(0, -60), (0.05, -27), (0.14, -21 + 2 * k), (0.26, -30), (0.60, -60)], len(t))
    return pack(x, seconds, -17, 30 + i, 0.15)


def sheath(bank):
    """收剑：剑身滑进去，越滑越紧，咔一下到底。"""
    track = base.Track(0.80)
    slide = bank.cut("reload.wav", 0.66, 1.10, 0.95, low=1600, high=12000)[:int(0.27 * RATE)]
    track.put(int(0.02 * RATE), slide * np.linspace(0, 1, len(slide)) ** 0.7, 0.30)
    wind = bank.cut("swosh-24.flac", 0.05, 0.60, 1.5, low=200, high=6000)[::-1][-int(0.29 * RATE):]
    track.put(int(0.30 * RATE) - len(wind), wind * np.linspace(0, 1, len(wind)) ** 1.5, 0.55)
    at = 0.300
    track.strike(at, bank.cut("reload.wav", 1.196, 1.330, 0.80, low=1200, high=10000), 0.42)
    track.strike(at, bank.cut("reload.wav", 1.196, 1.290, 0.44, low=240, high=4000, fade=0.10), 0.62)
    track.strike(at, bank.cut(CLICKS, 18.055, 18.19, 0.22, low=55, high=600, fade=0.18), 0.80)
    track.strike(at, bank.cut("clink2.wav", 0.04, 0.25, 0.50, low=700, high=6000, fade=0.12), 0.18)
    x = np.tanh(2.0 * track.x)
    x = x + 0.4 * hall(x, 0.35, 0.09, 61)
    x += low(0.80, [(0, -60), (0.295, -60), (0.32, -14), (0.45, -21), (0.80, -50)], 62)
    return pack(x * db(-19) / np.sqrt(np.mean(x[int(0.28 * RATE):int(0.38 * RATE)] ** 2)) * db(3), 0.80, -15, 23, 0.25)


def refuse(bank):
    """收不住：剑在鞘口磕了两下，闷的。"""
    track = base.Track(0.42)
    for at, gain in ((0.012, 1.0), (0.105, 0.62)):
        track.strike(at, bank.cut(CLICKS, 18.055, 18.09, 0.46, low=160, high=2200, fade=0.03), 0.70 * gain)
        track.strike(at, bank.cut(CLICKS, 18.055, 18.19, 0.22, low=60, high=600, fade=0.08), 0.70 * gain)
        track.strike(at, bank.cut("clink1_0.wav", 0.030, 0.16, 0.42, low=500, high=3200, fade=0.06), 0.30 * gain)
    x = np.tanh(1.6 * track.x)
    x = x + 0.35 * hall(x, 0.25, 0.07, 62, 2600)
    return pack(x * db(-22) / np.sqrt(np.mean(x[:int(0.1 * RATE)] ** 2)), 0.42, -18, 24, 0.12)


def fade(bank):
    """折痕散了：长音往下泄，一口气呼出去。"""
    seconds = 1.0
    t = span(seconds)
    breath = air(bank, seconds, 471, 0.5, 1.0)
    x = shape(breath, [-52, -44, -38, -35, -34, -35, -38, -44, -54], 0.05, 0.4) * curve([(0, -20), (0.06, 0), (0.35, -4), (1.0, -34)], len(t))
    x += sing(breath, CALL * 0.75 ** (t / 0.8), 10) * curve([(0, -60), (0.04, -35), (0.4, -40), (1.0, -64)], len(t))
    return pack(x, seconds, -11, 25, 0.35)


def hold(bank):
    """重劈前那半秒：亮的全抽走，只剩低频；后半截剑往后抡，低音开始往上涌。"""
    seconds = PAUSE + 0.12
    n = int(seconds * RATE)
    x = shape(air(bank, seconds, 481, 0.4, 0.8), [-29, -31, -34, -39, -47, -50, -50, -54, -60], 0.05, 0.28, 40)
    x *= curve([(0, 2), (0.24, -3), (0.42, 0), (seconds, -12)], n)
    lift = base.Track(seconds)
    lift.swing(PAUSE - 0.09, bank.cut("swosh-15.flac", pitch=0.80, low=90), 0.8)
    lift.swing(PAUSE - 0.06, bank.cut("swosh-24.flac", 0.05, 0.60, 1.1, low=700), 0.5)
    up = shape(lift.x + 1e-4 * air(bank, seconds, 482), [-24, -28, -29, -33, -35, -31, -28, -30, -40], PAUSE - 0.18, PAUSE - 0.02, 40)
    x += up * curve([(0, -60), (0.22, -40), (0.40, 0), (seconds, -4)], n)
    x += low(seconds, [(0, -46), (0.25, -34), (PAUSE, -17), (seconds, -20)], np.linspace(40, 58, n))
    return pack(x, seconds, -10, 26, 0.10)


def pile(bank, seconds, rows):
    """把几条真录音叠成一声。rows 每行：(第几秒, 响度, 文件, 变调, 低切, 高切)。"""
    track = base.Track(seconds)
    for at, gain, name, pitch, low_cut, high_cut in rows:
        track.strike(at, bank.cut(name, pitch=pitch, low=low_cut, high=high_cut, fade=0.06), gain)
    return track.x


def settle(x, start, stop, loud):
    """压一下让几层粘在一起，再把 start 到 stop 定到 loud 分贝。"""
    x = np.tanh(1.8 * x / (np.max(np.abs(x)) + 1e-9))
    return x * db(loud - level(x[int(start * RATE):int(stop * RATE)]))


def heavy(bank):
    """重劈：炮声、爆炸和大块金属先撞一下，低音晚 0.15 秒炸开，比撞击还响；后面一秒不掉，碎石和铁片往下落。"""
    seconds = 2.9
    n = int(seconds * RATE)
    hit = pile(bank, seconds, (
        (0.012, 0.90, "cannon_04.ogg", 0.86, 60, None), (0.012, 0.80, "bang_06.ogg", 0.72, 60, None),
        (0.012, 0.70, "bfh1_metal_hit_02.ogg", 0.56, 200, None), (0.013, 0.55, "bfh1_metal_hit_06.ogg", 0.42, 120, 8000),
        (0.018, 0.45, "bfh1_breaking_01.ogg", 0.62, 300, None)))
    cut = cleave(bank, 0.6, 0.95, 0)
    hit[:len(cut)] += 0.5 * cut
    hit = settle(shape(hit, [-22, -18, -17, -20, -21, -16, -16, -20, -28], 0.01, 0.16, 10), 0.01, 0.12, -13)
    under = pile(bank, seconds, (
        (0.160, 1.00, "bang_03.ogg", 0.36, 32, 300), (0.175, 0.85, "cannon_01.ogg", 0.42, 32, 260),
        (0.155, 1.10, MUFFLED, 1.75, 32, 200), (0.420, 0.60, "cannon_02.ogg", 0.38, 32, 500),
        (0.700, 0.40, "bang_04.ogg", 0.40, 32, 700)))
    under = settle(under, 0.17, 0.30, -6.5)
    wash = shape(air(bank, seconds, 491, 0.4, 1.3), [-34, -31, -30, -32, -32, -25, -24, -28, -38], 0.2, 1.0)
    x = hit + under + wash * curve([(0, -40), (0.04, -2), (0.20, 2), (0.70, 2), (1.0, -3), (1.5, -17), (seconds, -44)], n)
    fall = pile(bank, seconds, (
        (0.30, 0.8, "bfh1_rock_falling_01.ogg", 0.70, 90, 5000), (0.42, 0.7, "bfh1_metal_falling_01.ogg", 0.62, 200, None),
        (0.66, 0.6, "bfh1_rock_falling_09.ogg", 0.75, 200, None), (0.95, 0.5, "bfh1_metal_falling_02.ogg", 0.70, 250, None),
        (1.35, 0.35, "bfh1_rock_falling_03.ogg", 0.80, 200, None)))
    x += settle(fall, 0.3, 1.2, -25)
    breath = air(bank, seconds, 492)
    for ratio, gain, drop in ((1.055, -33, 9), (1.76, -29, 14), (2.43, -34, 20), (0.665, -38, 8)):
        x += sing(breath, CALL * ratio, 4) * curve([(0, -60), (0.02, gain), (seconds, gain - drop * seconds)], n)
    # 碎裂固定在 0.82 秒炸。炸之前把尾巴抽掉，空那一下，炸声才显得出来；炸完也不再拖
    x *= curve([(0, 0), (0.62, 0), (0.78, -15), (1.4, -18), (seconds, -24)], n)
    return pack(x, seconds, -11, 27, 0.6)


def drawin(bank):
    """碎之前：线往一处收，长音往下一沉，风倒着吸进去。"""
    seconds, long = 0.50, 0.44
    n = int(seconds * RATE)
    t = span(seconds)
    k = np.clip(t / long, 0, 1)
    breath = air(bank, seconds, 501)
    pull = shape(breath, [-30, -29, -30, -31, -31, -29, -28, -30, -38], 0.2, 0.42) * db(-26 * (1 - k ** 1.6)) * (t < long + 0.02)
    x = pull + sing(breath[::-1], CALL * 1.05 * 0.52 ** (np.clip((k - 0.45) / 0.55, 0, 1) ** 1.4), 16) * curve([(0, -46), (0.25, -30), (long, -24), (seconds, -60)], n)
    for j in range(9):
        name, a, b = CLINKS[j % 3]
        track = base.Track(seconds)
        track.strike(max(0.02, long * (1 - (1 - j / 9) ** 1.8 * 0.95) - 0.02), bank.cut(name, a, b, 0.7 + 0.13 * j, low=1100, fade=0.05), 0.02 + 0.010 * j)
        x += track.x
    return pack(x, seconds, -10, 28, 0.05)


def rip(x, drive):
    """故意推过头、削平：话筒录爆了的那种破音。先抬高频再削，撕裂声才出得来；四倍采样率下削，不带数码杂音。"""
    x = x / np.max(np.abs(x))
    x = x + 0.6 * signal.sosfilt(signal.butter(1, 1200, "high", fs=RATE, output="sos"), x)
    y = signal.resample_poly(x, 4, 1) * drive
    y = np.clip(y + 0.10, -0.92, 1.0) - 0.10
    return signal.resample_poly(y, 1, 4)[:len(x)]


def shatter(bank, drive=9.0, tear=0.65):
    """碎：一声炸裂。枪声的脆、爆炸的身子、碎玻璃的尖叠在一起推到削平，前 0.13 秒一直顶满，之后边裂边散，一秒收完。"""
    seconds = 1.15
    n = int(seconds * RATE)
    t = span(seconds)
    at = 0.014
    low_end = pile(bank, seconds, (
        (at, 1.00, "bang_03.ogg", 0.62, 34, 260), (at, 0.90, "cannon_01.ogg", 0.60, 34, 260), (at, 0.70, MUFFLED, 2.60, 34, 200)))
    body = pile(bank, seconds, (
        (at, 1.00, "bang_10.ogg", 0.92, 90, None), (at, 0.90, "shot_02.ogg", 0.90, 150, None), (at, 0.90, "cannon_04.ogg", 0.95, 80, None),
        (at + 0.001, 0.80, "bang_06.ogg", 0.90, 80, None), (at + 0.001, 0.70, "bfh1_rock_breaking_01.ogg", 0.85, 200, None),
        (at + 0.055, 0.70, "bang_08.ogg", 1.05, 200, None)))
    glass = pile(bank, seconds, (
        (at, 1.00, "glass_breaking.wav", 1.05, 700, None), (at + 0.001, 0.80, "bfh1_glass_breaking_01.ogg", 0.95, 900, None),
        (at + 0.002, 0.60, "bfh1_glass_breaking_06.ogg", 1.00, 1500, None), (at, 0.60, "bfh1_breaking_01.ogg", 1.00, 500, None)))

    def unit(x):
        return x / np.sqrt(np.mean(x[int(at * RATE):int((at + 0.10) * RATE)] ** 2))
    # 高低一起推过去：低音每翻一下就把高频掐断一次，这就是破音；另垫一层单独推过的玻璃，尖的那头不被低音吃光
    x = rip(0.9 * unit(low_end) + 1.2 * unit(body) + 0.40 * unit(glass), drive) + 0.30 * rip(unit(glass) + 0.8 * unit(body), drive * 0.7)
    x -= 0.55 * signal.sosfilt(signal.butter(1, 5500, "high", fs=RATE, output="sos"), x)      # 削出来的刺往回收，要炸不要扎耳朵
    # 散的那一段不是平平地小下去，是一截一截裂开
    grain = signal.sosfiltfilt(signal.butter(2, 85, "low", fs=RATE, output="sos"), np.random.default_rng(523).standard_normal(n))
    grain = 1 / (1 + np.exp(-6 * grain / np.std(grain)))
    x *= 1 - tear * np.clip((t - 0.13) / 0.15, 0, 1) * (1 - grain)
    x *= curve([(0, 0), (0.13, 0), (0.30, -7), (0.52, -16), (0.82, -32), (seconds, -60)], n)
    x[:int((at - 0.003) * RATE)] = 0        # 削平会把起音前的底噪也抬上来
    boom = np.tanh(2.2 * unit(low_end) * 0.5) * curve([(0, 0), (0.16, 0), (0.45, -9), (0.80, -30), (seconds, -60)], n)
    x = 0.62 * x + 0.34 * boom
    spread = np.zeros(n)
    rng = np.random.default_rng(522)
    for j in range(9):          # 几片碎渣贴着炸声飞出去，不留尾巴
        loud = db(-15 - 1.5 * j) * rng.uniform(0.6, 1.0)
        chip = pile(bank, seconds, ((0.16 + 0.055 * j, loud, SHARDS[rng.integers(len(SHARDS))], rng.uniform(0.9, 1.4), 1500, None),))
        x += chip
        spread += chip * rng.uniform(-0.9, 0.9)
    return pack(x, seconds, -10, 29, 0.25, spread=spread)


def bite(bank, heavy_one):
    """砍进身上的那一下，轻重两种：短、闷、带肉。"""
    seconds = 0.42 if heavy_one else 0.28
    track = base.Track(seconds)
    down = 0.55 if heavy_one else 0.80
    track.strike(0.006, bank.cut("swish-3.wav", pitch=down, low=90, high=1500), 0.80)
    track.strike(0.006, bank.cut(CLICKS, 18.055, 18.12, down * 0.62, low=120, high=1900, fade=0.05), 0.70)
    track.strike(0.006, bank.cut(CLICKS, 18.055, 18.19, down * 0.26, low=50, high=500, fade=0.10), 0.80)
    track.strike(0.006, bank.cut(CLICKS, 9.653, 9.685, down, low=700, high=6000), 0.24)
    x = np.tanh(2.4 * track.x)
    x = x + 0.4 * hall(x, 0.3, 0.07, 91, 2800)
    return pack(x * db(-16 if heavy_one else -21) / np.sqrt(np.mean(x[:int(0.1 * RATE)] ** 2)), seconds, -18, 31, 0.10)


def build(bank):
    made = {"zheyue_draw_%d.wav" % (i + 1): draw(bank, i) for i in range(FOLDS)}
    made.update({"zheyue_quick_%d.wav" % (i + 1): quick(bank, i) for i in range(QUICKS)})
    made.update({
        "zheyue_full.wav": full(bank), "zheyue_bed.wav": bed(bank),
        "zheyue_sheath.wav": sheath(bank), "zheyue_refuse.wav": refuse(bank), "zheyue_fade.wav": fade(bank), "zheyue_hold.wav": hold(bank),
        "zheyue_heavy.wav": heavy(bank), "zheyue_drawin.wav": drawin(bank), "zheyue_shatter.wav": shatter(bank),
        "zheyue_bite.wav": bite(bank, False), "zheyue_bite_heavy.wav": bite(bank, True),
    })
    return made


def read(pcm):
    return np.frombuffer(pcm, "<i2").astype(float).reshape(-1, 2) / 32768


def play(made, folds=FOLDS):
    """按游戏里的时间点拼一遍，收掉长音的时刻和 ZheyueSound 一致。返回混音和几个关键时刻。"""
    begin = 0.3
    ride = begin + folds * 0.40 + 0.35
    hits = [ride + SHEATH + sum(GAPS[:i]) for i in range(min(folds, QUICKS))]
    end = hits[-1] + GAPS[len(hits) - 1] * TRAVEL
    mix = np.zeros((int(RATE * (end + 5.5)), 2))

    def put(at, name, stop=None, gone=0.25):
        x, s = read(made["zheyue_%s.wav" % name]).copy(), int(at * RATE)
        if stop is not None:      # ZheyueSound.Release：线性收掉
            x *= np.clip(1 - (np.arange(len(x)) / RATE + at - stop) / gone, 0, 1)[:, None]
        mix[s:s + len(x)] += x[:len(mix) - s]
    for i in range(folds):
        put(begin + i * 0.40, "draw_%d" % (i + 1))
    if folds == FOLDS:
        put(begin + 8 * 0.40 + 0.08, "full", ride, 0.40)
    put(ride, "sheath")
    put(ride, "bed", end)
    for i, at in enumerate(hits):
        put(at, "quick_%d" % (i + 1))
        put(at + 0.05, "bite")
    marks = {"ride": ride, "first": hits[0], "end": end}
    if folds == FOLDS:
        put(end, "hold")
        slam = end + PAUSE
        put(slam, "heavy")
        put(slam + 0.03, "bite_heavy")
        put(slam + SHATTER - 0.44, "drawin")
        put(slam + SHATTER, "shatter")
        marks.update(slam=slam, shatter=slam + SHATTER)
    return mix, marks


def judge(made):
    """听感的硬指标。碎裂之前照参考视频量来的关系：没有静音坑、停顿抽空、低音晚到；碎裂按 owner 的要求。文件本身都不许顶格。"""
    bad = []
    mix, at = play(made)
    mid = mix.mean(axis=1)

    def loud(a, b):
        return level(mid[int(a * RATE):int(b * RATE)])
    combo = [loud(t, t + 0.05) for t in np.arange(at["first"], at["end"] - 0.05, 0.05)]
    hole = np.median(combo) - min(combo)
    if hole > 8:
        bad.append("连斩中间有坑：谷底比中位低 %.1f 分贝" % hole)
    quiet = min(loud(t, t + 0.05) for t in np.arange(at["end"] + 0.1, at["slam"] - 0.15, 0.05))
    if np.median(combo) - quiet < 6:
        bad.append("停顿不够静")
    top = [bands(mid, at["end"] - 0.15, at["end"])[6], bands(mid, at["end"] + 0.22, at["end"] + 0.32)[6]]
    if top[0] - top[1] < 14:
        bad.append("停顿的高频没抽空")
    slam = [loud(at["slam"] + t, at["slam"] + t + 0.05) for t in np.arange(0, 0.8, 0.05)]
    if not 0.10 <= 0.05 * int(np.argmax(slam)) <= 0.30:
        bad.append("重劈的低音没有晚到")
    if max(slam) - np.median(combo) < 8:
        bad.append("重劈不够响")
    if slam[11] < max(slam) - 14:
        bad.append("重劈后掉得太快")
    # 碎裂要炸：炸前空一下、一上来就顶满削平、一秒内收完（owner 2026-12-23：不够炸、拖太久）
    blast, before, after = [loud(at["shatter"] + a, at["shatter"] + b)
                            for a, b in ((0.014, 0.114), (-0.08, -0.02), (0.8, 1.0))]
    if blast < max(slam) + 1 or blast - before < 14:
        bad.append("碎裂不够炸：%.1f，炸前 %.1f" % (blast, before))
    if blast - after < 30:
        bad.append("碎裂拖得太久")
    burst = read(made["zheyue_shatter.wav"]).mean(axis=1)[int(0.014 * RATE):int(0.114 * RATE)]
    if 20 * np.log10(np.max(np.abs(burst))) - level(burst) > 5:
        bad.append("碎裂没有削平，听不出破音")
    for name, pcm in made.items():
        if np.max(np.abs(np.frombuffer(pcm, "<i2").astype(int))) >= 32700:
            bad.append(name + " 顶格")
        if np.max(np.abs(read(pcm)[:480])) > 0.45:
            bad.append(name + " 开头有炸音")
    if np.max(np.abs(mix)) > 1.25:
        bad.append("叠起来太满 %.2f" % np.max(np.abs(mix)))
    top = 20 * np.log10(np.max(np.abs(mix)))
    return bad, dict(连斩=np.median(combo), 坑=hole, 停顿=quiet, 重劈=max(slam), 炸前=before, 碎裂=blast, 碎裂后九百毫秒=after, 叠加峰值=top)


def write(path, pcm):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(pcm)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--src", type=Path, required=True)
    parser.add_argument("--out", type=Path, default=OUT)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--demo", type=Path)
    args = parser.parse_args()
    made = build(base.Bank(args.src))
    bad, numbers = judge(made)
    for name, pcm in made.items():
        path = args.out / name
        if args.check:
            if not path.exists():
                bad.append(name + " 不存在")
                continue
            with wave.open(str(path)) as w:
                old, new = np.frombuffer(w.readframes(w.getnframes()), "<i2").astype(int), np.frombuffer(pcm, "<i2").astype(int)
                if (w.getframerate(), w.getnchannels(), w.getsampwidth()) != (RATE, 2, 2) or len(old) != len(new) or np.max(np.abs(old - new)) > 2:
                    bad.append(name + " 与脚本混音的不一致")
        else:
            write(path, pcm)
    if args.demo:
        mix, _ = play(made)
        write(args.demo, np.round(mix / max(1.0, np.max(np.abs(mix)) / 0.98) * 32767).astype("<i2").tobytes())
    print("，".join("%s %.1f" % item for item in numbers.items()))
    print("ZHEYUE_SFX_FAIL " + "；".join(bad) if bad else "ZHEYUE_SFX_PASS %d 个文件" % len(made))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
