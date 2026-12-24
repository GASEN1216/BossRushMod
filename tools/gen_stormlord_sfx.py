#!/usr/bin/env python3
"""岚君的音效。单声道 48 kHz / PCM16，写进 Assets/Sounds/Moonwatch/sfx_mw_lord_*.wav。

python -X utf8 tools/gen_stormlord_sfx.py --src <素材目录> [--only 名字片段]     生成
python -X utf8 tools/gen_stormlord_sfx.py --check                              只量磁盘上的成品，不要素材

第一版被退回（owner 2026-12-24：「太AI了……要像折月一样有打击感」）。和折月并排量过，差在三处：
  起音慢（要 0.1 到 0.28 秒才到顶，折月 0.05 秒内）；到顶以后一直撑着不松（只掉 1 到 3 分贝，折月掉 10 分贝上下）；
  一多半层是通用音色库里的采样。所以听着是一片「呜——轰——」，没有打中的那一下。
第二版又被退回（同日：「有一些很清脆的音效明显不适合，龙这种大物件要沉一点的，像大型建筑物倒塌那种」；影子那声低吼「像战斗机掠过天空」）。
  折月是一把刀，低到高一样满；它是三十米长的身子，2000 赫兹往上要比整体低 13 分贝以上（--check 会拦）。玻璃、铁片、电火花、碎冰全撤，换成降调的塌方。
  飞机声的毛病是慢慢鼓起来、一路往下滑、拖一大片回声；真兽吼 0.3 秒内张开嘴，音先上后下，有一条条音纹（throat 量这两样）。
现在每一下都按折月的骨架搭（blow），料换成大东西的：
  撞   0 毫秒，炮击砸墙、断梁、闷石头，几层起音对齐；
  身   同一刻，把频段铺满，只撑 0.1 秒上下；
  沉   晚 0.05 到 0.15 秒涌上来，炮声、爆炸降调，比撞击还响；
  松   随后猛地掉 10 分贝以上，空出来才显得刚才那一下重；
  垮   砸地、砸工事、断招、必杀后面跟一片往下塌的（ruin）：沉船断裂、撞船、塌洞的长录音降调垫底，大块一截一截砸。
预警反过来：起手轻轻一记定时刻，然后往上收，最后一刀切断，把空档留给真打下来的那一声。

素材全是真录音，CC0（公有领域，可商用、可修改、不必署名）。原文件不进仓库：
  oga/<页面名>/   opengameart.org/content/<页面名>，压缩包解在旁边的 <包名>.x/ 里，SOURCES 按 sha256 核对；
  git/<库名>/     github.com 上的乐器采样，只用了大鼓、管钟、大锣、镲、贝斯弦，ORCHESTRA 按 sha256 核对。
"""

import argparse
import hashlib
import os
import subprocess
import wave
from multiprocessing import Pool
from pathlib import Path

os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")      # 几路一起混，矩阵库别再各占一大块内存

import numpy as np
from scipy import signal
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets/Sounds/Moonwatch"
RATE = 48000
CEILING = 10 ** (-0.8 / 20)
EDGES = np.array([40, 80, 160, 320, 640, 1280, 2500, 5000, 10000, 20000], float)

# 页面名: ((文件, sha256), ...)
SOURCES = {
    "100-cc0-metal-and-wood-sfx": (("100-CC0-wood-metal-SFX.zip", "be6eba63b03409ac0c77787a956b1503a7c186403d04aef9725c52644a4b7878"),),
    "100-cc0-sfx": (("100-CC0-SFX_0.zip", "a5c135878c132f1c59cca54e60061c296cd0ac27ad031ca2c41b8cd5cab3c706"),),
    "100-cc0-sfx-2": (("sfx_100_v2.zip", "0fc61b4494e2e893c0c015ced4877b3f689c7d84a48cb61daecd7ddb52db797b"),),
    "25-cc0-bang-firework-sfx": (("25-CC0-bang-sfx.zip", "c0c9ecc11e2dc0d190f0cced755569858234b8528286bc83becb6314c663407f"),),
    "27-metal-audio-samples-sfx": (("27-Metal-Audio-Samples-blacklodgegames.com_.zip", "479e85403898c2ff2d1e2d6a130b8cfb4ae00fbd8cbcaf440917450f996f5232"),),
    "35-wooden-crackshitsdestructions": (("independent_nu_ljudbank-wood_crack_hit_destruction.7z", "2f9723be0147c32ea07db8ef7406229fb8f1a6ce8feabdf0dbf2dc5ee2aacd1a"),),
    "40-cc0-water-splash-slime-sfx": (("water-splash-slime-sfx.zip", "7cd39abb49d4362a37ba18dc0e454c7dc1d08029d4e5b683149046bc237b2eba"),),
    "75-cc0-breaking-falling-hit-sfx": (("sfx_breaking_and_falling.zip", "e6ee04d91c5f4d30cfda1260d2c9d1faf96fda36319287215fbd07bcb1a80451"),),
    "80-cc0-creature-sfx": (("80-CC0-creature-SFX_0.zip", "5d4002eea42f278e76543bb36e8ddd2cb978588a13271984191d8228f5d26768"),),
    "80-cc0-creture-sfx-2": (("80-CC0-creature-sfx-2.zip", "6d251aeaaaa9c2fffed8fc2f64bab3104725ceabf9259a8441994e7a20cfe22f"),),
    "battle-at-sea": (("cannon_hit_1.ogg", "fd116464dda58e5c94436d17f0e76437b475b5f773603d4aaf8fa21c5f2d3b9e"), ("cannon_hit_ship_short.ogg", "24bdd9841ad964491b52e536cf191de15b59543076b60f1accbe0e44edd68ffe"), ("cannon_hit_wall_1.ogg", "6d15cf2ded4e8b868eefd59f683b788e7a57ef7de68cb448244544083208fa20"), ("cannon_hit_wall_no_splash.ogg", "7ae0a35447ca22ec446db9a6aa3e96be51c32814da1bf11fc6ce718367d7f4dd"), ("ship_destroyed_1.ogg", "c1d8ee6d4b2a39afa7566d9706360400c594ed98e35f5738c3dc4ddbf523a9cc"), ("ship_ram_ship_1.ogg", "77f185e2210bb5ad0dcaba8f0e7f7b0b31b9110f152f033363c6981f6e2cb841"),),
    "big-scary-troll-sounds": (("scrapped-troll-sounds.ogg", "90f2111887c0ad1569f1e91da8044aa15f605a3e30f7abb8f4475adb848a1f4e"), ("troll-idle-noises_0.ogg", "67d1e35bca545c9c17618333265deb90ed506d14e5b45ea730ef012695bd682a"), ("troll-roars_0.ogg", "7dc09cc3c3e424b66ac564ac83ac89ee91885c964780694d13f2c4957ac813c7"),),
    "cave-in": (("cave_in_-_starninjas_0.ogg", "345472d1ebf1517018463b9e314b9d99290881d587e543e7bb08219eb3a007b8"),),
    "chunky-explosion": (("Chunky Explosion.mp3", "4de53bffac187e59d3f5b43096df2f8fcb4160076b65b71a67074947950e025f"),),
    "explosion-somewhere-far": (("explosion_somewhere_far.mp3", "43ad87bd003fb82d1b5b822e4689a6529e61ffe9842b0e9e390ba6fb3a168a9c"),),
    "cc0-deep-monster-roar": (("monster_roar.wav", "040d2841619c732098c30a638731317d13d7647e5ce1a75a3246219ce4b162ff"),),
    "chain-winch-sounds": (("winch.zip", "276c46982e4ea7bd1cc1b90e2bcef8b460c967788be7668b83b1a235d198368a"),),
    "dragon-flap-0": (("dragonflap.wav", "0ace0026de57aa592558e8f40970edc640c53a68cc1cf1a8f45676b502339605"),),
    "electricity-game-sound-pack": (("charge.wav", "397e4a4da793558cc541d9fce3da5791cb21dddadf31c02442e67f3a58cbe1c8"), ("snaploop.wav", "350f26e58c47d2f061b0aa6681c245357258cb3084bcb0c48d34ddc8fca28cde"),),
    "gorilla-sounds": (("gorilla.zip", "4e1f3f14883eb26822e4e8ee0b2cf0f3c7b6d28b188f400647934daccfedcaa9"),),
    "metal-impact-sounds": (("clink1_0.wav", "0d439cd2b1f36f501b94c39661e39f91d160affe25c79f77dff7a2cd0ed7eadd"), ("clink2.wav", "ecbf5a221f2aff32376b8584eea875d0b7d9963d22f6c16e237f5e7b63f51dc2"), ("clink3.wav", "dd07516e51e9092efc36d13668de7d29d096955a437894cedeb5064933e2650f"),),
    "monster-or-beast-sounds": (("monsters_or_beasts.7z", "b032a255a22e32e08b31c9e7adc560b899d24661da12af5320346e5aa4c059ec"),),
    "muffled-distant-explosion": (("NenadSimic - Muffled Distant Explosion.wav", "13a0bf75af94ec6d332bc71cba489b573466e05c4b17288158b3d683b41de39f"),),
    "rain-long-thunder": (("rain-thunder.ogg", "9499fd1aefa3b5d8ba3764ea46d15c00ab449be7e19c029290a1f52228f1434c"),),
    "swish-bamboo-stick-weapon-swhoshes": (("swoshes.7z", "2d55b26f918a4d8042e2c97a4db81392757195f5aaac9039f5ec2c557b6f11f2"),),
    "swishes-sound-pack": (("swishes.zip", "7980215241b739a787dcf26f660ce510bb237900968789395a86911619795693"),),
    "tree-creaking": (("tree_creak.flac", "9bab7c7f68850136c43fb91216c7c1760ac2bda22b2a31659905c559a464d422"),),
    "water-waves": (("wave_02_cc0-11505__transitking__wavesound.flac", "afa112a66c4cafe06ef76d5e2d4d00a701d4520c58eef63b862afa771991d77a"), ("wave_03_cc0-11505__transitking__wavesound.flac", "1657a0002367e6e97eb34fc9f4d841f4a910981450c634bdc6c09ae1978049c1"),),
}
ORCHESTRA = {
    "VCSL/Idiophones/Struck Idiophones/Gong 1/gong_fff.wav": "998b27e21ee1639a73c1d71c8093e98cab4a10223640a59e8902ecfc557f74ac",
    "VCSL/Idiophones/Struck Idiophones/Suspended Cymbal 1/susCymb1_bow_13.wav": "41b06b2b7b5648574483f3dee1e7a6bdc72806fe54227ec1763779edd7d9d616",
    "VCSL/Idiophones/Struck Idiophones/Suspended Cymbal 1/susCymb1_cresc_1.5s.wav": "231ba14c10cf66eca3392d5d773c0895abf0584203f07affe173092bf0962e63",
    "VCSL/Idiophones/Struck Idiophones/Tubular Bells 1/chimes_D3_ff_rr1.wav": "ca1c64961ce8e96f6ea3ed3bf67bde09c0beb723b0fe346881b317695b1ce84f",
    "VCSL/Membranophones/Struck Membranophones/Bass Drum 1/BDrumNew_hit_v5_rr1_Sum.wav": "642aaf3375eaff1307973f7de3ccbf74d18e71fb3cf9412e021b08fc3bf1981c",
    "karoryfer.big-rusty-drums/Samples/tom_14/center/cl/t14_vl6_rr1.flac": "eaf3adf05ee8a9d6bfc307608a59f13cd4991413bc18176517d6e9a00697d853",
    "karoryfer.big-rusty-drums/Samples/tom_18/center/cl/t18_vl6_rr1.flac": "453fb9278102b8064c9b821857f81fc661b95c5804645da9e25f12c86cb1166c",
    "karoryfer.black-and-blue-basses/Samples/darkblack/reg/darkblack_b1_f_rr1.wav": "4fb3622a2f7f5069bac7eed78a91f15026af96f83e34a34ee43fdb1c99423619",
    "karoryfer.black-and-blue-basses/Samples/darkblack/reg/darkblack_d2_f_rr1.wav": "7845f038e8ffa52e2ad883dc5caeea1e69ae9c7bff6702235528ba12b065a765",
    "karoryfer.black-and-blue-basses/Samples/darkblack/reg/darkblack_e2_f_rr1.wav": "5546aeae5697f721422aae2a9badbd9a8ce2f2fb724003c4c2ff509a1c35e602",
    "karoryfer.black-and-blue-basses/Samples/darkblack/reg/darkblack_g2_f_rr1.wav": "ba6d831c4a61edbec2c9dc1a1232a0cf0bf6f3e1ecc04c883fb8a6aa004afff2",
}
SHORT = {
    "炮": "25-cc0-bang-firework-sfx", "碎": "75-cc0-breaking-falling-hit-sfx", "海": "battle-at-sea", "水": "40-cc0-water-splash-slime-sfx",
    "泼": "6-short-water-splashes", "浪": "water-waves", "杂": "100-cc0-sfx", "杂二": "100-cc0-sfx-2", "铁木": "100-cc0-metal-and-wood-sfx",
    "断木": "35-wooden-crackshitsdestructions", "兽": "monster-or-beast-sounds", "怪": "80-cc0-creature-sfx", "怪二": "80-cc0-creture-sfx-2",
    "吼": "cc0-deep-monster-roar", "猩": "gorilla-sounds", "风": "swish-bamboo-stick-weapon-swhoshes", "抽": "swishes-sound-pack",
    "闷铁": "27-metal-audio-samples-sfx", "磕": "metal-impact-sounds", "电": "electricity-game-sound-pack", "绞盘": "chain-winch-sounds",
    "树": "tree-creaking", "翅": "dragon-flap-0", "雷雨": "rain-long-thunder", "远爆": "muffled-distant-explosion", "远炸": "explosion-somewhere-far",
    "塌": "cave-in", "炸": "chunky-explosion", "巨": "big-scary-troll-sounds",
}

SRC = None
CACHE = {}


def db(v):
    return 10 ** (v / 20)


def level(x):
    return 10 * np.log10(np.mean(x ** 2) + 1e-12)


def source(name):
    """“炮:cannon_04” 是 SHORT 里那个包的一条，“乐:库名/路径” 是乐器采样。归一到峰值 1。"""
    if name not in CACHE:
        kind, what = name.split(":", 1)
        if kind == "乐":
            path = SRC / "git" / what
        else:
            folder = SRC / "oga" / SHORT[kind]
            hits = sorted(p for p in folder.rglob("*") if p.is_file() and (p.stem == what or p.name == what))
            if not hits:
                raise SystemExit("缺素材 %s：%s 里没有" % (name, folder))
            path = hits[0]
        raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"], check=True, capture_output=True).stdout
        x = np.frombuffer(raw, "<f4").astype(float)
        x = signal.sosfiltfilt(signal.butter(2, 18, "high", fs=RATE, output="sos"), x)
        CACHE[name] = x / np.abs(x).max()
    return CACHE[name]


def curve(points, n):
    at, gain = zip(*points)
    return db(np.interp(np.arange(n) / RATE, at, gain))


def cut(name, a=0.0, b=None, pitch=1.0, low=None, high=None, ease=0.0006, fade=0.03, long=None, back=False):
    """剪一段、变速变调、滤波，峰值归一。pitch 给几个数就是从头一路滑过去；long 是要多长，不够就来回接着放。"""
    x = source(name)[int(a * RATE):None if b is None else int(b * RATE)]
    path = pitch if isinstance(pitch, tuple) else (pitch, pitch)
    knots = np.linspace(0, 1, len(path))
    n = int(long * RATE) if long else int(len(x) / np.trapezoid(path, knots))
    where = np.cumsum(np.interp(np.linspace(0, 1, n), knots, path))
    if long and where[-1] > len(x) - 2:
        where = len(x) - 2 - np.abs(where % (2 * (len(x) - 2)) - (len(x) - 2))
    where = np.minimum(where, len(x) - 2)
    i = where.astype(int)
    if max(path) > 1.05:
        x = signal.sosfilt(signal.butter(6, RATE * .46 / max(path), "low", fs=RATE, output="sos"), x)
    y = x[i] + (x[i + 1] - x[i]) * (where - i)
    if low:
        y = signal.sosfilt(signal.butter(2, low, "high", fs=RATE, output="sos"), y)
    if high:
        y = signal.sosfilt(signal.butter(2, high, "low", fs=RATE, output="sos"), y)
    if back:
        y = y[::-1].copy()
    p, q = min(n // 2, max(1, int(ease * RATE))), min(n // 2, max(1, int(fade * RATE)))
    y[:p] *= np.sin(np.linspace(0, np.pi / 2, p)) ** 2
    y[-q:] *= np.cos(np.linspace(0, np.pi / 2, q)) ** 2
    return y / (np.abs(y).max() + 1e-9)


class Track(object):
    def __init__(self, seconds, seed):
        self.x = np.zeros(int(seconds * RATE))
        self.rng = np.random.default_rng(seed)

    def put(self, at, gain, clip, shape=None):
        """at 是这一层从哪开始；gain 分贝；shape 是它自己的音量线。"""
        if shape:
            clip = clip * curve(shape, len(clip))
        start = int(at * RATE)
        n = min(len(clip), len(self.x) - start)
        if n > 0:
            self.x[start:start + n] += clip[:n] * db(gain)
        return self

    def hit(self, at, gain, clip):
        """击打：起音对齐到 at，几层一起响才是一下，不会散成一片。"""
        start = int(at * RATE) - int(np.argmax(np.abs(clip) > .45))
        if start < 0:
            clip, start = clip[-start:].copy(), 0
            clip[:24] *= np.linspace(0, 1, 24)
        return self.put(start / RATE, gain, clip)

    def peak(self, at, gain, clip):
        """风声：最响处落在 at。"""
        w = int(.02 * RATE)
        start = int(at * RATE) - int(np.argmax(np.convolve(clip ** 2, np.ones(w) / w, "same")))
        if start < 0:
            clip, start = clip[-start:].copy(), 0
            clip[:400] *= np.linspace(0, 1, 400)
        return self.put(start / RATE, gain, clip)

    def rows(self, at, rows):
        """rows 每行：(分贝, 素材名, 变调, 低切, 高切[, 从第几秒, 到第几秒])。全部对齐到 at。"""
        for r in rows:
            a, b = (r[5], r[6]) if len(r) > 5 else (0.0, None)
            self.hit(at, r[0], cut(r[1], a, b, r[2], r[3], r[4], fade=.05))
        return self


def pile(seconds, at, rows):
    return Track(seconds, 0).rows(at, rows).x


def unit(x, a, b):
    """按 a 到 b 秒那一段的响度归一。"""
    return x / (np.sqrt(np.mean(x[int(a * RATE):int(b * RATE)] ** 2)) + 1e-9)


def bands(x, start, stop):
    """九个频段各有多响，和 gen_zheyue_sfx.py 同一套算法。"""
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


def tint(x, target, start, stop, limit=12):
    """把 start 到 stop 这一段的九段频响往 target 上调，整条走同一个滤波。"""
    centre = np.log(np.sqrt(EDGES[:-1] * EDGES[1:]))
    hz = np.fft.rfftfreq(len(x), 1 / RATE)
    target = np.asarray(target, float)
    total = np.zeros(9)
    for _ in range(3):
        now = bands(x, start, stop)
        step = target - now - np.median(target - now)
        new = np.clip(total + step, -limit, limit)
        x = np.fft.irfft(np.fft.rfft(x) * db(np.interp(np.log(np.maximum(hz, 20)), centre, new - total)), len(x))
        total = new
    return x


def rip(x, drive):
    """故意推过头、削平：先抬高频再削，撕裂声才出得来；四倍采样率下削，不带数码杂音。"""
    x = x / np.max(np.abs(x))
    x = x + .5 * signal.sosfilt(signal.butter(1, 1200, "high", fs=RATE, output="sos"), x)
    y = signal.resample_poly(x, 4, 1) * drive
    y = np.clip(y + .08, -.93, 1.0) - .08
    y = signal.resample_poly(y, 1, 4)[:len(x)]
    return y - .5 * signal.sosfilt(signal.butter(1, 5500, "high", fs=RATE, output="sos"), y)


def valley(x, wet, seconds, seed, bright=2600, gap=.11):
    """河谷里弹回来的那几声：先空一拍再回，不糊住刚打的那一下。"""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    ir = np.random.default_rng(seed).standard_normal(n) * np.exp(-t * 6.2 / seconds) * np.clip((t - gap) / .03, 0, 1)
    ir = signal.sosfilt(signal.butter(1, [120, bright], "band", fs=RATE, output="sos"), ir)
    return x + db(wet) * signal.fftconvolve(x, ir / np.sqrt(np.sum(ir ** 2)))[:len(x)]


HEAVY = (-14, -12, -10, -11, -14, -18, -24, -32, -42)     # 大东西垮下来的样子：分量在 40 到 1000 赫兹，尖的没有。照折月那样低到高一样满，owner 听着清脆，不像这么大一条龙
SPLIT = (-17, -14, -12, -12, -13, -16, -21, -29, -39)     # 要听出“裂开”的几样（雷、断招）：中间多留一点，尖的照样没有
BLOCKS = ("碎:bfh1_hit_06", "碎:bfh1_rock_falling_01", "断木:impactwood17.mp3", "碎:bfh1_rock_falling_09", "杂:slam_04", "碎:bfh1_rock_falling_02", "断木:impactwood10.mp3")


def ruin(seconds, seed, big=1.0):
    """楼塌下来那一片：船身断裂、撞船、塌洞的长录音降下来垫底，大块的石头木头一截一截往下砸，越砸越稀。big 越大块头越大、越沉。"""
    n = int(seconds * RATE)
    t = Track(seconds, seed)
    a = t.rng.uniform(.4, 3.0)
    slow = .62 / big
    t.put(0, 0, cut("海:ship_destroyed_1", a, a + seconds * slow, pitch=slow, low=34, high=1300, ease=.03, fade=seconds * .4))
    t.put(.03, -3, cut("海:ship_ram_ship_1", 1.3, min(5.0, 1.3 + seconds * slow), pitch=slow, low=40, high=1500, ease=.03, fade=seconds * .4))
    t.put(.02, -5, cut("塌:cave_in_-_starninjas_0", .15, min(4.0, .15 + seconds * .42), pitch=(.44 / big, .36 / big), low=60, high=1400, ease=.03, fade=seconds * .4))
    at, gap, k = .10, .085 * big, seed
    while at < seconds - .3:
        t.hit(at, 2 - 9 * at / seconds - t.rng.uniform(0, 4), cut(BLOCKS[k % 7], 0, .9, pitch=t.rng.uniform(.36, .54) / big, low=42, high=1900, fade=.12))
        at += gap * t.rng.uniform(.8, 1.25)
        gap *= 1.16
        k += 1
    t.x = signal.sosfilt(signal.butter(1, 900 / big, "low", fs=RATE, output="sos"), t.x)      # 碎石头的哗啦声不要，只留轰隆
    return unit(t.x, .08, min(seconds, .7)) * curve([(0, -14), (.07, 0), (.4 * seconds, -4), (.72 * seconds, -15), (seconds, -46)], n)


def blow(seconds, seed, hard, body, deep, fall=(), late=.09, hold=.10, drop=13, stay=.20, levels=(-10, -7.5, -25), drive=4.0, colour=HEAVY, echo=-16, at=.006, ease=0.0, down=None, dull=3600):
    """一记打实的。hard / body / deep 是 Track.rows 的行；fall 是 (第几秒, 行…)。levels 是身、沉、碎各自的响度；down 是（多响，多大）：后面跟着垮下来的那一片；dull 往上慢慢收，不留尖的；ease 是撞完 40 毫秒后身子先让几分贝，大爆炸不加这个就是平顶一堵墙。"""
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    front = unit(pile(seconds, at, hard), at, at + .04) + .9 * unit(pile(seconds, at, body), at, at + .10)
    front = rip(tint(front, colour, at, at + .11), drive)
    front = unit(front, at, at + .09) * db(levels[0]) * curve([(0, 0), (at + .04, 0), (at + .065, -ease), (at + hold, -ease), (at + hold + .10, -drop), (at + hold + .5, -drop - 16), (seconds, -60)], n)
    front[:int((at - .002) * RATE)] = 0
    low = np.tanh(1.5 * unit(pile(seconds, at + late, deep), at + late, at + late + .12))
    low = signal.sosfilt(signal.butter(2, 30, "high", fs=RATE, output="sos"), low)
    low = unit(low, at + late, at + late + .12) * db(levels[1] - 1.5) * curve([(0, 0), (at + late + stay, 0), (at + late + stay + .22, -14), (at + late + stay + .9, -44), (seconds, -70)], n)
    x = valley(front + low, echo, min(1.6, seconds * .7), seed) if echo else front + low
    if fall:
        bits = Track(seconds, seed)
        for start, *row in fall:
            bits.rows(start, [row])
        x = x + unit(bits.x, .2, min(seconds, 1.0)) * db(levels[2]) * np.clip((t - .10) / .12, 0, 1)
    if down:
        k = int((at + late * .6) * RATE)
        x[k:] += ruin(seconds, seed, down[1])[:n - k] * db(down[0])
    return signal.sosfilt(signal.butter(1, dull, "low", fs=RATE, output="sos"), x)


def finish(x, loud, span=.12, tail=.2, floor=38):
    """收成品：去掉听不见的极低频，按最响的 span 秒定响度，顶上圆着收。"""
    x = signal.sosfilt(signal.butter(2, floor, "high", fs=RATE, output="sos"), x)
    n = int(tail * RATE)
    x[-n:] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2
    x[:16] *= np.linspace(0, 1, 16)
    for _ in range(5):
        x = x * db(loud - loudest(x, span))
        hot = np.abs(x) > CEILING * .62
        x[hot] = np.sign(x[hot]) * CEILING * (.62 + .38 * np.tanh((np.abs(x[hot]) / CEILING - .62) / .38))
    return x


def loudest(x, seconds=.4):
    n = min(len(x), int(seconds * RATE))
    c = np.concatenate([[0], np.cumsum(x ** 2)])
    return 10 * np.log10(((c[n:] - c[:-n]) / n).max() + 1e-12)


LONG_AIRS = ("风:swosh-23", "风:swosh-28", "风:swosh-31", "风:swosh-32", "风:swosh-35", "风:swosh-41")


def air(seconds, seed, low=.35, high=.8):
    """不断的风：把几条长风声切成碎粒随机叠起来，没有循环感。"""
    rng = np.random.default_rng(seed)
    x = np.zeros(int(RATE * (seconds + .6)))
    grain = int(.24 * RATE)
    window = np.hanning(grain)
    for at in range(0, len(x) - grain, grain // 7):
        clip = source(LONG_AIRS[rng.integers(len(LONG_AIRS))])
        pitch = rng.uniform(low, high)
        need = int(grain * pitch) + 2
        where = rng.integers(0, max(1, len(clip) - need))
        piece = np.interp(np.arange(grain) * pitch, np.arange(need), clip[where:where + need])
        x[at:at + grain] += piece / (np.sqrt(np.mean(piece ** 2)) + 1e-3) * window
    x = x[int(.3 * RATE):][:int(seconds * RATE)]
    return x / np.sqrt(np.mean(x ** 2))


def loop(x, join, loud):
    """首尾等功率叠一段，接成循环。"""
    n = int(join * RATE)
    body = x[n:].copy()
    k = np.linspace(0, np.pi / 2, n)
    body[-n:] = x[-n:] * np.cos(k) + x[:n] * np.sin(k)
    body = signal.sosfiltfilt(signal.butter(2, 34, "high", fs=RATE, output="sos"), np.concatenate([body[-RATE:], body, body[:RATE]]))[RATE:-RATE]
    return np.clip(body * db(loud - loudest(body)), -CEILING, CEILING)


def swell(seconds, rng, low, high, slow):
    """一阵一阵的风：慢慢起伏的音量线（倍数）。"""
    knots = np.arange(0, seconds + slow * 2, slow)
    return np.interp(np.arange(int(seconds * RATE)) / RATE, knots, db(rng.uniform(low, high, len(knots))))


BELL = "乐:VCSL/Idiophones/Struck Idiophones/Tubular Bells 1/chimes_D3_ff_rr1.wav"
GONG = "乐:VCSL/Idiophones/Struck Idiophones/Gong 1/gong_fff.wav"
CYMBAL_IN = "乐:VCSL/Idiophones/Struck Idiophones/Suspended Cymbal 1/susCymb1_cresc_1.5s.wav"
DRUM = "乐:VCSL/Membranophones/Struck Membranophones/Bass Drum 1/BDrumNew_hit_v5_rr1_Sum.wav"
TOM = "乐:karoryfer.big-rusty-drums/Samples/tom_%d/center/cl/t%d_vl%d_rr%d.flac"
STRING = "乐:karoryfer.black-and-blue-basses/Samples/darkblack/reg/darkblack_%s_f_rr1.wav"


# ---------------- 身子 ----------------

def roar(strong):
    """长吼：一张嘴先是一记爆开的喝，再拖出胸腔里的长音。真兽吼四层降调，推到嗓子撕开。"""
    seconds, slow = (3.4, 1.0) if strong else (1.9, 1.12)
    n = int(seconds * RATE)
    t = Track(seconds, 11 if strong else 12)
    t.put(0, 0, cut("兽:Dieing Beast", .02, pitch=(.66 * slow, .46 * slow), ease=.01, fade=.4))
    t.put(0, -2, cut("猩:gorilla_roar", .06, pitch=(.56 * slow, .40 * slow), ease=.01, fade=.5))
    t.put(0, -1, cut("吼:monster_roar", .42, 5.2, pitch=(1.45 * slow, 1.05 * slow), ease=.02, fade=1.0))
    t.put(.03, -5, cut("怪二:roar_05", .18, pitch=(.62 * slow, .5 * slow), ease=.02, fade=.4))
    if strong:
        t.put(.9, -4, cut("兽:Demon Growl", .4, 3.4, pitch=(1.05, .8), ease=.25, fade=1.0))
        t.put(.02, -7, cut("怪:scream_01", pitch=(.42, .3), low=500, ease=.02, fade=.8))
    x = tint(t.x, (-20, -15, -14, -15, -18, -20, -24, -32, -44), .05, .9, 14)
    x = signal.sosfilt(signal.butter(1, 2600, "low", fs=RATE, output="sos"), rip(x, 3.2))
    line = [(0, -6), (.03, 2), (.24, 2), (.42, -2), (1.25, -4), (2.2, -17), (3.4, -50)] if strong else [(0, -8), (.05, 0), (.5, -3), (1.1, -14), (1.9, -48)]
    x = x * curve(line, n)
    kick = pile(seconds, .03, ((0, "炮:bang_03", .34, 32, 170), (-2, "海:cannon_hit_ship_short", .8, 32, 160)))
    x = unit(x, .05, .3) + (.8 if strong else .5) * unit(kick, .03, .2) * curve([(0, 0), (.25, 0), (.7, -30), (seconds, -60)], n)
    return finish(valley(x, -9 if strong else -13, 2.2 if strong else 1.2, 11, 2200, .05), -9 if strong else -12.5, .25, .5)


def above(i):
    """打赢它以前，影子从脚边掠过去时，云上面那一声。先是喉咙里滚两下，1.35 秒张嘴吼出来：音先往上顶再沉下去，口型一开一合，喉咙一直在颤；头掠到脚边（2.1 秒）正吼到最响，收得干脆，后面是山谷一声一声弹回来的。
    不许慢慢鼓起来、一路往下滑、拖一大片糊的回声：第一版就是那样，owner 听着像战斗机飞过去。"""
    seconds, at, hold = 7.0, 1.35, (1.55, 1.75)[i]
    n = int(seconds * RATE)
    t = np.arange(n) / RATE
    mouth = (.80, 1.06, 1.0, .84, .62) if i == 0 else (.74, .92, 1.04, .96, .66)      # 音高的走向
    lay = Track(seconds, 85 + i)
    for gain, name, a, b, base in (
            ((0, "巨:troll-roars_0", 5.33, 6.55, .64), (-10, "巨:troll-roars_0", 5.33, 6.55, .32), (-19, "兽:Beast Growl 5", .1, 2.6, 1.05)),
            ((0, "巨:troll-roars_0", .02, 1.25, .60), (-10, "巨:troll-roars_0", .02, 1.25, .30), (-19, "兽:Beast Growl 3", .1, 2.7, .98)))[i]:      # 一头领吼，同一头低八度垫在下面；几头音高不同的叠一起会糊成风声
        long = hold + .55
        lay.put(at, gain, unit(cut(name, a, b, pitch=tuple(base * m for m in mouth), ease=.07, fade=.5, long=long), .2, 1.2) * .1)
    # 喉咙一开一合地颤，一秒二十几下，快慢不匀
    rng = np.random.default_rng(870 + i)
    rate = np.interp(t, (0, at, at + .5, at + hold, seconds), (17, 23, 29, 20, 15)) * (1 + .10 * np.interp(t, np.arange(0, seconds + .1, .06), rng.standard_normal(int(seconds / .06) + 3)[:len(np.arange(0, seconds + .1, .06))]))
    phase = np.cumsum(rate) / RATE % 1
    flap = np.exp(-3.2 * phase) * np.clip(phase / .06, 0, 1)
    voice = signal.sosfilt(signal.butter(2, 48, "high", fs=RATE, output="sos"), lay.x)
    swing = np.sqrt(signal.sosfiltfilt(signal.butter(1, 3, "low", fs=RATE, output="sos"), voice ** 2).clip(0) + 1e-9)
    voice = voice / (swing + .15 * swing.max()) ** .75      # 一口气撑住，不吼到一半就软下去
    voice = np.tanh(.9 * voice / np.sqrt(np.mean(voice[int((at + .2) * RATE):int((at + 1.2) * RATE)] ** 2)) / 2) * (.72 + .6 * flap)
    # 口型：三个共鸣跟着嘴走，开的时候往上抬，合的时候往下落
    open_ = np.interp(t, (at, at + .30, at + .95, at + hold, at + hold + .5), (.35, 1, .9, .45, .2))
    said = np.zeros(n)
    hop, win = 480, 1920
    shape = np.hanning(win)
    for a in range(int(at * RATE), int((at + hold + .75) * RATE), hop):
        o = open_[a]
        f = np.fft.rfftfreq(win, 1 / RATE)
        gain = sum(g / (1 + ((f - c) / w) ** 2) for g, c, w in ((.7, 170 + 130 * o, 90), (1.0, 420 + 330 * o, 130), (.8, 1000 + 650 * o, 230))) + .10
        said[a:a + win] += np.fft.irfft(np.fft.rfft(voice[a:a + win] * shape) * gain, win) / 2
    chest = pile(seconds, at + .03, ((0, "炮:bang_03", .34, 32, 150), (-2, "海:cannon_hit_ship_short", .7, 32, 150)))
    said = unit(said, at + .3, at + 1.2) * curve([(0, -60), (at - .02, -60), (at + .09, -3), (at + .35, 0), (at + .95, 0), (at + hold, -5), (at + hold + .38, -24), (at + hold + .8, -60), (seconds, -70)], n)
    said = said + .25 * unit(chest, at + .03, at + .2) * curve([(0, 0), (at + .25, 0), (at + .8, -30), (seconds, -60)], n)
    low = Track(seconds, 88)
    low.put(.20, 0, cut("巨:troll-idle-noises_0", 1.2, 2.2, pitch=(.95, 1.1, 1.0), low=45, high=900, ease=.10, fade=.30))
    said = said + unit(low.x, .3, .9) * db(-19)
    # 一声一声弹回来：越来越暗、越来越远，喉咙的颤还在
    out = said.copy()
    for late, gain, high in ((.95, -16, 900), (1.85, -21, 650), (2.95, -26, 480)):
        k = int(late * RATE)
        out[k:] += db(gain) * signal.sosfilt(signal.butter(2, high, "low", fs=RATE, output="sos"), said)[:n - k]
    return finish(signal.sosfilt(signal.butter(1, 2600, "low", fs=RATE, output="sos"), out), -15.5, .4, 1.0, 34)


def passing(i):
    """整条身子贴着地掠过去：风往上提，到跟前「呜」地劈开，跟着一记闷的，随即就空了。最响在 0.22 秒：放声时头刚进道口，这时正好到你跟前。"""
    seconds, at = 1.5, .22
    n = int(seconds * RATE)
    t = Track(seconds, 20 + i)
    t.peak(at, 0, cut(("风:swosh-35", "风:swosh-41", "风:swosh-32")[i], pitch=(.52, .55, .6)[i], fade=.2))
    t.peak(at, -1, cut(("风:swosh-24", "风:swosh-30", "风:swosh-33")[i], pitch=(.55, .62, .58)[i], fade=.2))
    t.peak(at + .01, 0, cut(("抽:swish-5", "抽:swish-7", "抽:swish-3")[i], pitch=(.42, .5, .38)[i], fade=.05))
    t.peak(at, -3, cut(("风:swosh-17", "风:swosh-20", "风:swosh-13")[i], pitch=(.9, .95, 1.0)[i], low=400, fade=.08))
    wind = unit(tint(t.x, (-20, -15, -13, -14, -17, -20, -25, -32, -43), at - .06, at + .08, 16), at - .04, at + .06)
    wind = np.tanh(1.3 * wind) * curve([(0, -28), (.10, -16), (at - .02, 0), (at + .06, 0), (at + .17, -11), (at + .5, -25), (seconds, -52)], n)
    drag = air(seconds, 24 + i, .5, 1.0) * curve([(0, -34), (at, -13), (at + .3, -16), (seconds, -50)], n)
    thump = unit(pile(seconds, at + .035, ((0, "炮:bang_03", (.44, .4, .48)[i], 34, 220), (-1, "翅:dragonflap.wav", 1.3, 34, 260, .3, .7))), at + .035, at + .14)
    thump = np.tanh(1.4 * thump) * curve([(0, 0), (at + .17, 0), (at + .4, -18), (seconds, -60)], n)
    return finish(valley(wind + drag + .95 * thump, -19, .9, 21), -10.5)


def gale():
    """横扫一整片的风：比掠过那一下大一倍，最响在 0.28 秒，后面拖着卷起来的水。"""
    seconds, at = 2.2, .28
    n = int(seconds * RATE)
    t = Track(seconds, 26)
    for k, (name, pitch, gain) in enumerate((("风:swosh-41", .36, 0), ("风:swosh-28", .42, 0), ("风:swosh-32", .4, -1), ("抽:swish-9", .3, 1), ("抽:swish-6", .26, 1), ("风:swosh-13", .7, -3))):
        t.peak(at + (.0, .02, -.03, .02, .03, 0)[k], gain, cut(name, pitch=pitch, fade=.2))
    wind = unit(tint(t.x, (-17, -13, -12, -14, -17, -21, -26, -33, -43), at - .06, at + .10, 16), at - .05, at + .08)
    wind = np.tanh(1.5 * wind) * curve([(0, -28), (.14, -14), (at - .03, 0), (at + .10, 0), (at + .26, -9), (at + .8, -20), (seconds, -50)], n)
    thump = unit(pile(seconds, at + .05, ((0, "海:cannon_hit_1", .9, 32, 200), (0, "炮:cannon_01", .4, 32, 220), (-1, "翅:dragonflap.wav", .9, 32, 240, .3, .8))), at + .05, at + .2)
    thump = np.tanh(1.5 * thump) * curve([(0, 0), (at + .28, 0), (at + .6, -18), (seconds, -60)], n)
    wet = Track(seconds, 27)
    for k in range(9):
        wet.put(at + .08 + .09 * k, -2 * k, cut("水:splash_%02d" % (1, 5, 7, 13, 2, 11, 5, 14, 1)[k], pitch=(.45, .42, .5, .55, .52, .6, .55, .65, .6)[k], low=120, high=2400, fade=.1))
    return finish(valley(wind + 1.05 * thump, -15, 1.4, 28) + unit(wet.x, at + .1, at + .6) * db(-15), -9, .15, .4)


def slam(i):
    """整条身子砸在湿地上，像一栋楼倒下来：一记闷实的，低音晚一拍翻上来，跟着整片往下垮。"""
    return finish(blow(
        3.0, 31 + i,
        ((0, "炮:cannon_04", (.60, .55)[i], 50, None), (0, "海:cannon_hit_wall_no_splash", (.62, .7)[i], 60, None), (-3, "碎:bfh1_rock_breaking_01", (.42, .48)[i], 120, None)),
        ((0, "炮:bang_06", (.52, .47)[i], 40, None), (0, "断木:impactwood17.mp3", (.55, .5)[i], 45, None), (0, "碎:bfh1_hit_06", .48, 45, None), (-5, "水:splash_05", .42, 100, 1500)),
        ((0, "炮:bang_03", (.32, .30)[i], 28, 260), (0, "炸:Chunky Explosion", .62, 28, 260), (0, "远爆:NenadSimic - Muffled Distant Explosion", 1.5, 28, 200)),
        late=.11, hold=.14, drop=11, stay=.34, levels=(-9.5, -5.5, -25), drive=4.5, down=(-11.5, 1.15)), -7, .15, .7)


def stomp(i):
    """一爪子按进地里：闷、沉，地跟着陷下去一块。"""
    return finish(blow(
        1.5, 34 + i,
        ((0, ("碎:bfh1_hit_08", "碎:bfh1_hit_01")[i], .5, 60, None), (-4, "碎:bfh1_rock_breaking_01", .5, 150, None)),
        ((0, "碎:bfh1_hit_06", (.5, .55)[i], 42, None), (0, ("杂:slam_04", "杂:slam_03")[i], .55, 42, None), (-2, "断木:impactwood10.mp3", .5, 45, None)),
        ((0, "炮:bang_03", (.38, .35)[i], 30, 240), (0, "怪二:stomp_01", .6, 30, 220)),
        late=.05, hold=.08, drop=13, stay=.15, levels=(-11, -8.5, -27), drive=4, echo=-19, down=(-16, .9)), -8.5, .12, .4)


def flood():
    """暴洪那圈浪：先是一堵水砸开的那一下，再「哗」地翻出去，压过来又退走。"""
    seconds = 2.8
    n = int(seconds * RATE)
    x = blow(
        seconds, 33,
        ((0, "水:splash_05", .72, 300, None), (0, "水:splash_07", .6, 500, None), (-2, "炮:shot_02", .6, 200, 6000)),
        ((0, "海:cannon_hit_wall_1", .9, 60, None, 1.5, 2.6), (0, "水:splash_01", .5, 100, None), (0, "碎:bfh1_hit_06", .55, 50, None), (-2, "水:splash_13", .5, 100, None)),
        ((0, "海:cannon_hit_1", 1.0, 30, 220), (-1, "炮:cannon_01", .40, 30, 260)),
        late=.10, hold=.13, drop=9, stay=.32, levels=(-10, -7, -20), drive=4, colour=(-14, -11, -11, -13, -16, -19, -24, -31, -41), dull=3600, down=(-15, 1.1))
    wash = Track(seconds, 330)
    wash.put(.10, 0, cut("浪:wave_02_cc0-11505__transitking__wavesound", .35, 2.6, pitch=(.75, .55), high=2400, ease=.06, fade=.8))
    wash.put(.16, -2, cut("浪:wave_03_cc0-11505__transitking__wavesound", .6, 2.3, pitch=(.68, .5), high=2400, ease=.06, fade=.8))
    for k in range(12):
        wash.put(.12 + .10 * k + wash.rng.uniform(0, .04), -4 - 1.6 * k, cut("水:splash_%02d" % (1, 5, 7, 13, 11, 2, 14, 5, 3, 8, 12, 1)[k], pitch=wash.rng.uniform(.42, .62), low=90, high=2400, fade=.12))
    return finish(x + unit(wash.x, .15, .6) * db(-14) * curve([(0, -20), (.16, -3), (.4, 0), (1.0, -6), (seconds, -34)], n), -6.8, .15, .6)


def struck(i):
    """它打中你：骨头上挨的那一记，短、近、闷，盖过那一刻所有的声。"""
    return finish(blow(
        .75, 36 + i,
        ((0, ("碎:bfh1_hit_08", "杂:slam_05")[i], .85, 200, None), (-1, "铁木:wood_cracking_01", .7, 400, None), (-3, "抽:swish-3", .8, 100, None)),
        ((0, "杂二:sfx100v2_hit_02", .7, 50, None), (0, "碎:bfh1_hit_06", (.62, .7)[i], 50, None), (-2, "怪:eat_02", .6, 60, None), (-2, "杂:other_07", .7, 50, None)),
        ((0, "炮:bang_03", (.42, .38)[i], 32, 240), (0, "碎:bfh1_hit_02", .5, 32, 240)),
        late=.05, hold=.09, drop=18, stay=.14, levels=(-9, -6.5, -30), drive=7, colour=(-20, -16, -16, -18, -20, -20, -22, -28, -38), echo=None, dull=5000), -6.5, .12, .15)


# ---------------- 天上的 ----------------

def bolt(i):
    """一道落雷：天塌下来一样地劈开，紧跟着压下来，再滚出去。"""
    seconds = 2.8
    n = int(seconds * RATE)
    x = blow(
        seconds, 40 + i,
        ((0, "炮:shot_02", (.60, .54, .66)[i], 120, None), (0, "杂:shot_02", (.58, .64, .52)[i], 150, None), (-2, "断木:crack0%d.mp3" % (1, 4, 6)[i], .45, 150, None)),
        ((0, "炮:bang_10", (.6, .54, .66)[i], 60, None), (-1, "断木:impactwood22.mp3", (.5, .55, .46)[i], 60, None), (0, "炮:bang_06", .6, 45, None)),
        ((0, "炮:cannon_01", (.40, .36, .44)[i], 28, 280), (0, "远炸:explosion_somewhere_far", (.9, .8, 1.0)[i], 28, 260), (0, "炮:bang_03", .4, 28, 280)),
        late=.07, hold=.11, drop=12, stay=.26, levels=(-8.5, -7, -22), drive=6, colour=SPLIT, dull=4200)
    # 撕开以后不是平平地小下去，是一截一截劈开
    grain = signal.sosfiltfilt(signal.butter(2, 40, "low", fs=RATE, output="sos"), np.random.default_rng(420 + i).standard_normal(n))
    grain = 1 / (1 + np.exp(-6 * grain / np.std(grain)))
    x *= 1 - .6 * np.clip((np.arange(n) / RATE - .10) / .1, 0, 1) * (1 - grain) * curve([(0, 0), (.7, 0), (1.0, -40), (seconds, -60)], n)
    roll = Track(seconds, 43)
    roll.put(.20, 0, cut("杂二:sfx100v2_thunder_01", .9, 4.0, pitch=(1.0, .75), low=32, high=700, ease=.12, fade=.8))
    return finish(x + unit(roll.x, .3, .9) * db(-13) * curve([(0, -20), (.3, 0), (.9, -4), (1.2, -1), (seconds, -30)], n), -7.6, .12, .5)


def thunder(i):
    """远处的闷雷：看不见在哪，只听见在云里滚。"""
    seconds = 5.4
    t = Track(seconds, 45 + i)
    if i:
        t.put(0, 0, cut("雷雨:rain-thunder", 21.4, 28.0, pitch=(1.15, .95), low=30, high=260, ease=.35, fade=1.6))
    else:
        t.put(0, 0, cut("杂二:sfx100v2_thunder_01", .3, 5.2, pitch=(.85, .68), low=30, high=420, ease=.3, fade=1.6))
    return finish(valley(t.x, -8, 2.6, 46, 700, .1), -16, .4, 1.2)


def volley():
    """一排冰柱从天上砸下来：0.13 秒起一根接一根夯进地里，越砸越重，0.3 秒那一根最实。"""
    seconds = 1.5
    t = Track(seconds, 50)
    t.peak(.10, -3, cut("风:swosh-41", pitch=.6, low=80, high=1500, fade=.08))
    thuds = ("碎:bfh1_hit_06", "断木:impactwood10.mp3", "杂:slam_04", "碎:bfh1_hit_02", "铁木:wood_slam_04", "碎:bfh1_hit_01")
    for k in range(8):
        at = .13 + .024 * k + t.rng.uniform(-.005, .005)
        soft = -6 + 5 * k / 7 - t.rng.uniform(0, 3)
        t.hit(at, soft, cut(thuds[k % 6], 0, .6, pitch=t.rng.uniform(.5, .72), low=45, high=2400, fade=.05))
        t.hit(at, soft - 5, cut("碎:bfh1_rock_breaking_03", 0, .2, pitch=t.rng.uniform(.42, .6), low=150, high=2400, fade=.04))
    body = unit(np.tanh(1.8 * t.x / np.abs(t.x).max()), .13, .32)
    last = blow(seconds, 51, ((0, "碎:bfh1_hit_04", .5, 100, None), (-2, "碎:bfh1_rock_breaking_02", .5, 120, None, .44, .8)),
                ((0, "碎:bfh1_hit_06", .52, 42, None), (0, "断木:impactwood17.mp3", .62, 42, None)),
                ((0, "炮:bang_03", .38, 30, 240),), late=.045, hold=.07, stay=.14, drop=12, levels=(-9, -7.5, -27), at=.31, echo=-20, down=(-16, .85))
    return finish(body * db(-12.5) + last, -8.2, .12, .4)


def fall():
    """竖起来的身子往下倒：风越压越急，0.40 秒收住，0.44 秒砸到。"""
    t = Track(.6, 29)
    t.peak(.38, 0, cut("风:swosh-41", pitch=(.4, .8), fade=.02))
    t.peak(.39, 0, cut("风:swosh-23", 2.1, 2.6, pitch=(.45, .85), fade=.02))
    t.peak(.38, -2, cut("抽:swish-9", pitch=.32, fade=.02))
    t.put(0, -8, cut("树:tree_creak.flac", 2.2, 2.8, pitch=(.5, .9), low=80, ease=.02, fade=.02), [(0, -4), (.4, 0)])
    return closing(np.tanh(1.7 * t.x) * curve([(0, -14), (.36, 0), (.6, 0)], len(t.x)), .40, -10.5)


def burst():
    """风眼炸开：一记沉的空气爆，水和石头整圈掀出去，再垮下来。"""
    seconds = 2.6
    n = int(seconds * RATE)
    x = blow(
        seconds, 85,
        ((0, "炮:cannon_02", .62, 60, None), (0, "海:cannon_hit_wall_no_splash", .75, 60, None)),
        ((0, "炮:bang_09", .55, 45, None), (0, "炮:bang_06", .55, 45, None), (-2, "水:splash_05", .42, 100, 1800), (-2, "抽:swish-6", .4, 50, None)),
        ((0, "炮:bang_03", .30, 28, 280), (0, "炸:Chunky Explosion", .6, 28, 240)),
        late=.09, hold=.12, drop=11, stay=.28, levels=(-9, -6.5, -27), drive=5, ease=2, down=(-13, 1.0))
    out = Track(seconds, 851)
    out.peak(.17, 0, cut("风:swosh-41", pitch=.45, high=1500, fade=.3))
    out.peak(.20, 0, cut("风:swosh-32", pitch=.4, high=1500, fade=.3))
    return finish(x + unit(out.x, .1, .3) * db(-14) * curve([(0, -10), (.17, 0), (.5, -8), (seconds, -36)], n), -6.4, .15, .5)


def drag():
    """两只爪子抓进地里往回犁：先吃进去，再一路把地皮掀起来，0.6 秒停。"""
    seconds = 1.5
    n = int(seconds * RATE)
    x = blow(
        seconds, 88,
        ((0, "断木:crack02.mp3", .5, 100, None), (0, "碎:bfh1_rock_breaking_01", .48, 100, None)),
        ((0, "碎:bfh1_hit_06", .5, 45, None), (0, "杂:slam_03", .5, 45, None), (0, "断木:impactwood10.mp3", .5, 45, None)),
        ((0, "炮:bang_03", .34, 30, 240),), late=.05, hold=.09, drop=8, stay=.17, levels=(-10, -8.5, -30), drive=5, echo=-19)
    tear = Track(seconds, 881)
    tear.put(.08, 0, cut("海:ship_ram_ship_1", 1.5, 2.2, pitch=(.8, 1.1), low=50, high=1600, ease=.03, fade=.08))
    for k in range(7):
        tear.hit(.10 + .07 * k, -2 + .3 * k, cut(("碎:bfh1_rock_falling_08", "碎:bfh1_rock_breaking_01", "断木:crack04.mp3")[k % 3], 0, .35, pitch=tear.rng.uniform(.36, .52), low=50, high=1800, fade=.08))
    rough = rip(tear.x, 2.5)
    return finish(x + signal.sosfilt(signal.butter(1, 1500, "low", fs=RATE, output="sos"), unit(rough, .15, .55)) * db(-13) * curve([(0, -10), (.12, 0), (.60, 1), (.72, -14), (seconds, -44)], n), -6.7, .12, .3)


# ---------------- 预警：一招一种躲法，一种躲法一种声 ----------------

def closing(x, stop, loud, tail=.02):
    """预警的收尾：往上收到 stop，一刀切断，后面是空的。"""
    n = int(tail * RATE)
    k = int(stop * RATE)
    x = x.copy()
    x[k:k + n] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2
    x[k + n:] *= .0
    return finish(valley(x, -22, .35, 60, 3000, .02), loud, .12, .03)


def tell_dive():
    """有一条道要被撞穿：大东西蹭着山崖加速冲过来，石头一路磨着响，越磨越高。答案是横着让开。"""
    t = Track(.7, 60)
    t.rows(.006, ((0, "碎:bfh1_hit_06", .6, 45, None), (-1, "断木:impactwood10.mp3", .6, 45, None)))
    t.put(.03, 0, cut("海:ship_ram_ship_1", .75, 1.35, pitch=(.7, .95, 1.6), low=90, high=2200, ease=.03, fade=.02), [(0, -12), (.43, 0)])
    t.put(.03, -1, cut("兽:Beast Growl 5", .5, 1.6, pitch=(1.2, 1.6, 2.6), low=90, high=2200, ease=.04, fade=.02), [(0, -14), (.43, 0)])
    t.peak(.48, 0, cut("风:swosh-41", pitch=(.6, 1.1), low=100, high=2200, fade=.03))
    return closing(np.tanh(1.8 * t.x / np.abs(t.x).max()), .50, -10.5)


def tell_wave():
    """一圈要从里往外推：一记大鼓，水哗地全往回抽，越抽越急，抽到底没声了。答案是找缺口。1.22 秒收，1.3 秒砸下来。"""
    t = Track(1.45, 61)
    t.rows(.006, ((0, DRUM, .8, 30, 900), (-3, "水:splash_04", .6, 40, 600)))
    t.put(.10, 0, cut("浪:wave_02_cc0-11505__transitking__wavesound", .45, 2.1, pitch=(1.1, 1.9), low=150, ease=.02, fade=.10, back=True), [(0, -20), (1.0, 0)])
    t.put(.55, -3, cut("水:splash_01", .1, 1.2, pitch=1.6, low=400, ease=.01, fade=.2, back=True), [(0, -8), (.6, 0)])
    t.rows(.62, ((-5, DRUM, .95, 30, 900),))
    t.peak(1.20, 0, cut("风:swosh-31", pitch=(.8, 1.2), low=150, fade=.03))
    return closing(np.tanh(1.5 * t.x), 1.22, -13)


def tell_rain():
    """天上要砸下来：头顶的冰一层一层裂开，闷的，一声比一声近、比一声密。答案是贴着东西。"""
    t = Track(.95, 62)
    at, gap, k = .006, .135, 0
    ice = ("断木:impactwood10.mp3", "碎:bfh1_wood_hit_03", "断木:crack02.mp3", "碎:bfh1_hit_01")
    while at < .54:
        t.hit(at, -7 + 7 * at / .54, cut(ice[k % 4], 0, .3, pitch=.52 + .045 * k, low=70, high=1700, fade=.08))
        t.hit(at, -8 + 7 * at / .54, cut("碎:bfh1_hit_08", 0, .2, pitch=.55 + .035 * k, low=50, high=1200, fade=.06))
        at += gap
        gap = max(.045, gap * .82)
        k += 1
    t.put(.05, -3, cut("树:tree_creak.flac", 1.9, 2.8, pitch=(.6, 1.1), low=80, high=1400, ease=.05, fade=.03), [(0, -12), (.45, 0)])
    return closing(np.tanh(1.8 * t.x), .56, -10)


def tell_thunder():
    """脚下要落雷：地底下嗡嗡地往上顶，一鼓一鼓越来越急。答案是别停。"""
    seconds = .8
    n = int(seconds * RATE)
    t = Track(seconds, 63)
    t.rows(.006, ((-1, "炮:shot_03", .5, 50, None), (0, DRUM, .75, 30, 700)))
    beat = np.sin(np.pi * np.cumsum(np.interp(np.arange(n) / RATE, (0, .62), (7, 24))) / RATE) ** 2      # 一鼓一鼓的
    hum = Track(seconds, 631)
    hum.put(0, 0, cut("电:charge", 1.6, 3.6, pitch=(.9, 1.3, 2.0), low=170, high=2400, ease=.03, fade=.05))
    hum.put(0, 1, cut("杂二:sfx100v2_thunder_01", .4, 2.2, pitch=(1.3, 1.8, 2.8), low=170, high=2400, ease=.03, fade=.05))
    hum.put(0, -1, cut("电:snaploop", 2.0, 3.4, pitch=.6, low=250, high=1900, ease=.03, fade=.05))
    t.x += unit(hum.x, .1, .6) * .8 * (.25 + beat) * curve([(0, -13), (.6, 0), (seconds, 0)], n)
    return closing(np.tanh(1.8 * t.x / np.abs(t.x).max()), .62, -8)


def tell_crush():
    """有重东西要倒下来：两记越来越近的闷响，梁柱绷不住了，长长地呻吟一声。答案是离开这条线。"""
    t = Track(.98, 64)
    t.rows(.006, ((-4, "杂:slam_04", .55, 40, None), (-4, DRUM, .8, 30, 600)))
    t.rows(.185, ((0, "断木:impactwood10.mp3", .6, 40, None), (0, "杂:slam_04", .45, 40, None), (0, DRUM, .7, 30, 700)))
    t.put(.22, 0, cut("树:tree_creak.flac", 2.84, 3.42, pitch=(.55, .95), low=80, high=1800, ease=.02, fade=.03), [(0, -8), (.45, 0)])
    t.put(.24, 0, cut("海:ship_ram_ship_1", .5, 1.3, pitch=(.75, 1.2), low=60, high=1600, ease=.03, fade=.05), [(0, -8), (.45, 0)])
    return closing(signal.sosfilt(signal.butter(1, 1800, "low", fs=RATE, output="sos"), np.tanh(1.8 * t.x)), .76, -12)


def tell_kill():
    """要人命的那一下：四下忽然都静了，只剩一口沉到底的大钟。1.4 秒收干净，把空档让出来。"""
    seconds = 1.6
    t = Track(seconds, 65)
    t.hit(.006, 0, cut(BELL, 0, 4.0, pitch=.36, high=1100, fade=1.0))
    t.hit(.006, -1, cut(GONG, 0, 3.4, pitch=.45, high=900, fade=1.2))
    t.hit(.006, 1, cut(DRUM, pitch=.55, high=400, fade=.2))
    t.hit(.006, -3, cut("炸:Chunky Explosion", 0, 1.4, pitch=.6, low=30, high=400, fade=.4))
    toll = np.tanh(2.2 * t.x / np.abs(t.x).max()) * curve([(0, 0), (.4, -4), (1.0, -13), (1.38, -40), (seconds, -70)], len(t.x))
    return finish(toll, -8.5, .12, .1)


def suck():
    """合眼落下之前：天地间的气全往一处吸，像塌楼倒着放，越吸越紧，1.38 秒一刀断掉。接着的 0.07 秒什么都没有。"""
    t = Track(1.6, 66)
    t.put(0, 0, ruin(1.38, 66)[::-1].copy())
    t.x = unit(t.x, .7, 1.3) * .2
    t.put(0, -2, cut("兽:Demon Call", 8.6, 10.9, pitch=(1.1, 1.5), low=60, high=1500, ease=.4, fade=.02), [(0, -20), (1.38, 0)])
    t.peak(1.36, -2, cut("风:swosh-28", pitch=(.45, .8), low=80, high=1600, fade=.02))
    return closing(np.tanh(1.8 * t.x / np.abs(t.x).max()), 1.38, -9.8)


# ---------------- 单招 ----------------

def spit():
    """含着的水珠吐出来：喉咙里「喝」一声，水团撞开空气。"""
    return finish(blow(
        1.1, 70,
        ((0, "猩:gorilla_snarl_02", .55, 100, None, .15, .5), (0, "炮:shot_03", .6, 80, None)),
        ((0, "炮:cannon_02", .58, 45, None), (-2, "水:splash_10", .42, 80, 1800), (0, "碎:bfh1_hit_06", .6, 45, None)),
        ((0, "炮:bang_03", .42, 30, 260),),
        ((.16, 0, "水:splash_12", .5, 100, 1500), (.27, -4, "水:splash_14", .55, 100, 1500)),
        late=.05, hold=.09, drop=12, stay=.14, levels=(-11, -9.5, -37), echo=-18), -9)


def pearl():
    """水珠砸在地上又弹起来：几吨重的一颗，地先一沉，水往四面炸。"""
    return finish(blow(
        1.3, 71,
        ((0, "水:splash_09", .5, 80, None), (0, "碎:bfh1_hit_08", .6, 80, None)),
        ((0, "杂二:sfx100v2_hit_02", .55, 45, None), (0, "碎:bfh1_hit_06", .5, 45, None), (-1, "水:splash_03", .4, 80, 1800), (-2, "断木:impactwood10.mp3", .5, 45, None)),
        ((0, "炮:bang_03", .38, 30, 240), (-1, "碎:bfh1_hit_02", .42, 30, 240)),
        ((.15, 0, "水:splash_07", .5, 80, 1600), (.27, -3, "水:splash_14", .5, 80, 1600), (.42, -6, "水:splash_12", .55, 80, 1600)),
        late=.045, hold=.08, drop=13, stay=.13, levels=(-10.5, -8.5, -32), echo=-18), -8.8)


def spike(i):
    """一根背刺钉进地里：打桩一样夯下去，桩身还在颤。"""
    seconds = 1.0
    n = int(seconds * RATE)
    x = blow(
        seconds, 72 + i,
        ((0, "断木:impactwood10.mp3", (.62, .7)[i], 80, None), (0, "碎:bfh1_hit_04", .5, 80, None)),
        ((0, "碎:bfh1_hit_06", (.58, .52)[i], 45, None), (0, "铁木:wood_hit_08", .5, 45, None), (-4, "碎:bfh1_rock_breaking_01", .55, 100, None)),
        ((0, "炮:bang_03", .42, 32, 240), (0, "碎:bfh1_wood_hit_02", .36, 32, 240)),
        late=.035, hold=.06, drop=14, stay=.09, levels=(-11, -9.5, -28), echo=-20)
    shake = Track(seconds, 74)
    shake.put(.02, 0, cut("闷铁:wobble_01_44k_32bit_stereo", .03, pitch=(.55, .62)[i], low=60, high=900, fade=.1))
    buzz = 1 + .8 * np.sin(2 * np.pi * 21 * np.arange(n) / RATE)      # 颤的那几下
    return finish(x + unit(shake.x * buzz, .03, .2) * db(-19), -9.5)


def string_cut():
    """绷着的弦齐齐一割：几根缆绳那么粗的弦一起崩断，低音整个弹回来。"""
    seconds = 1.7
    n = int(seconds * RATE)
    t = Track(seconds, 73)
    for k, note in enumerate(("e2", "b1", "g2", "d2")):
        t.hit(.006 + .006 * k, -k, cut(STRING % note, 0, 1.0, pitch=(1.0, .68), low=45, high=1800, fade=.5))
    twang = rip(t.x, 5) * curve([(0, 0), (.12, 0), (.28, -9), (.9, -26), (seconds, -60)], n)
    x = blow(
        seconds, 73,
        ((0, "炮:shot_02", .6, 100, None), (0, "断木:crack03.mp3", .5, 100, None)),
        ((0, "炮:bang_10", .6, 50, None), (0, "碎:bfh1_hit_06", .55, 45, None)),
        ((0, "炮:bang_03", .4, 30, 260),), late=.06, hold=.07, drop=14, stay=.14, levels=(-11, -9, -30), drive=5)
    slice_ = Track(seconds, 731)
    slice_.peak(.07, 0, cut("风:swosh-16", pitch=.5, low=100, high=1500, fade=.1))
    return finish(x + signal.sosfilt(signal.butter(1, 1500, "low", fs=RATE, output="sos"), unit(twang, .01, .1)) * db(-10) + unit(slice_.x, .04, .1) * db(-15), -8)


def strain():
    """鸢线越绷越紧：0.95 秒里大缆越拧越高、整根桅杆跟着叫，断的那一下另放。"""
    t = Track(1.0, 74)
    t.put(0, -4, cut("绞盘:winch - Marker 2", .15, 1.75, pitch=(.5, 1.2), low=80, high=1500, ease=.01, fade=.01), [(0, -12), (.95, 0)])
    t.put(0, 1, cut("树:tree_creak.flac", 2.2, 3.35, pitch=(.45, 1.0), low=70, high=1800, ease=.04, fade=.01), [(0, -12), (.95, 0)])
    t.put(0, 0, cut("海:ship_ram_ship_1", .5, 1.4, pitch=(.6, 1.2), low=60, high=1600, ease=.04, fade=.01), [(0, -12), (.95, 0)])
    t.put(0, -2, cut(STRING % "e2", .1, 2.2, pitch=(.6, 1.35), low=70, high=1800, ease=.05, fade=.01), [(0, -14), (.95, 0)])
    return finish(signal.sosfilt(signal.butter(1, 1800, "low", fs=RATE, output="sos"), rip(t.x, 2.2)), -12.5, .2, .012)


def taut():
    """割弦之前的一紧：0.33 秒，几根粗弦一起往上拧。"""
    t = Track(.36, 76)
    t.put(0, 0, cut(STRING % "b1", .1, 1.0, pitch=(.8, 1.7), low=70, high=1700, ease=.02, fade=.01), [(0, -14), (.31, 0)])
    t.put(0, -1, cut(STRING % "g2", .1, 1.0, pitch=(.65, 1.45), low=70, high=1700, ease=.02, fade=.01), [(0, -14), (.31, 0)])
    t.put(0, 1, cut("树:tree_creak.flac", 2.92, 3.42, pitch=(.6, 1.1), low=80, high=1700, ease=.02, fade=.01), [(0, -10), (.31, 0)])
    return closing(signal.sosfilt(signal.butter(1, 1800, "low", fs=RATE, output="sos"), rip(t.x, 2.5)), .31, -12.5)


def shoot():
    """背刺离身：骨头「咚」地一弹，压着风走了。"""
    t = Track(.40, 77)
    t.rows(.005, ((0, "断木:crack04.mp3", .7, 100, None, .25, .34), (0, "铁木:wood_hammer_02", .6, 50, None), (-1, "碎:bfh1_hit_06", .85, 50, None)))
    t.peak(.07, -2, cut("抽:swish-4", pitch=.5, low=80, high=1600, fade=.03))
    t.peak(.11, -5, cut("风:swosh-09", pitch=.6, low=100, high=1600, fade=.05))
    return finish(signal.sosfilt(signal.butter(1, 1900, "low", fs=RATE, output="sos"), np.tanh(2.0 * t.x / np.abs(t.x).max())), -12.5, .08, .08)


def snapped():
    """线断了：大缆崩开的一记闷炸，紧跟着全身的风一下子放开，低音翻上来。"""
    seconds = 2.8
    n = int(seconds * RATE)
    x = blow(
        seconds, 75,
        ((0, "炮:shot_02", .62, 80, None), (0, "断木:crack03.mp3", .5, 80, None), (-2, "抽:swish-7", .9, 80, None)),
        ((0, "炮:cannon_04", .62, 45, None), (0, "炮:bang_06", .6, 45, None), (0, "断木:impactwood17.mp3", .55, 45, None)),
        ((0, "炮:cannon_01", .36, 28, 260), (0, "远爆:NenadSimic - Muffled Distant Explosion", 1.7, 28, 200), (0, "炮:bang_03", .32, 28, 280)),
        late=.13, hold=.12, drop=12, stay=.36, levels=(-8.5, -5.5, -24), drive=6, colour=SPLIT, dull=4200, down=(-13.5, 1.0))
    out = Track(seconds, 751)
    out.peak(.20, 0, cut("风:swosh-41", pitch=.4, high=1500, fade=.3))
    out.peak(.24, 0, cut("风:swosh-28", pitch=.36, high=1500, fade=.3))
    return finish(x + unit(out.x, .14, .3) * db(-13) * curve([(0, -8), (.2, 0), (.5, -5), (seconds, -30)], n), -6.8, .15, .5)


def haul():
    """尾巴把水里的铁疙瘩拔出来：沉船离底一样闷闷地一震，船壳长长地拧着响，水往下淌。"""
    seconds = 2.0
    x = blow(
        seconds, 80,
        ((0, "闷铁:dull_metal_collision_05_44k_32bit_stereo", .36, 60, None), (0, "海:cannon_hit_wall_no_splash", .7, 60, None)),
        ((0, "闷铁:dull_metal_collision_12_44k_32bit_stereo", .34, 45, None), (0, "碎:bfh1_hit_06", .48, 45, None), (-3, "水:splash_05", .42, 80, 1600)),
        ((0, "炮:bang_03", .35, 30, 240),), late=.07, hold=.11, drop=9, stay=.18, levels=(-12, -10, -22), drive=3.5)
    rest = Track(seconds, 801)
    rest.put(.10, 0, cut("海:ship_ram_ship_1", .5, 1.6, pitch=(.55, .8, .6), low=50, high=1500, ease=.06, fade=.5))
    rest.put(.12, -3, cut("树:tree_creak.flac", 2.3, 3.3, pitch=(.5, .75), low=70, high=1300, ease=.06, fade=.5))
    for k in range(6):
        rest.put(.25 + .16 * k, -8 - 1.5 * k, cut("水:splash_%02d" % (1, 13, 11, 7, 2, 14)[k], pitch=rest.rng.uniform(.45, .6), low=100, high=1500, fade=.1))
    return finish(x + unit(rest.x, .2, .9) * db(-15.5), -8.6, .15, .4)


def wreck():
    """那块铁疙瘩砸下来：半条船拍在地上，低音跟上，整个壳子塌下去。"""
    return finish(blow(
        2.8, 81,
        ((0, "闷铁:dull_metal_collision_07_44k_32bit_stereo", .36, 60, None), (0, "炮:cannon_04", .58, 50, None), (0, "海:cannon_hit_wall_no_splash", .6, 60, None)),
        ((0, "闷铁:dull_metal_collision_12_44k_32bit_stereo", .32, 45, None), (0, "铁木:metal_slam_01", .36, 45, None), (0, "炮:bang_06", .5, 45, None), (0, "断木:impactwood17.mp3", .5, 45, None)),
        ((0, "炮:bang_03", .30, 28, 280), (0, "炸:Chunky Explosion", .6, 28, 260), (-1, "海:cannon_hit_1", .75, 28, 220)),
        ((.24, 0, "碎:bfh1_metal_falling_01", .34, 70, 1600), (.50, -2, "铁木:metal_falling_01", .32, 70, 1600), (.95, -6, "碎:bfh1_metal_falling_02", .38, 70, 1600)),
        late=.11, hold=.14, drop=11, stay=.32, levels=(-8.5, -6.5, -29), drive=5, down=(-13.5, 1.05)), -6.6, .15, .6)


def crumble():
    """工事塌掉一块：石头和木头一起垮，比砸下来轻一档。"""
    return finish(blow(
        1.9, 84,
        ((0, "碎:bfh1_rock_breaking_01", .46, 90, None), (0, "断木:crack02.mp3", .5, 90, None)),
        ((0, "断木:impactwood10.mp3", .55, 45, None), (0, "杂:slam_04", .5, 45, None), (0, "碎:bfh1_hit_06", .52, 45, None)),
        ((0, "炮:bang_03", .36, 30, 260),),
        late=.05, hold=.09, drop=10, stay=.15, levels=(-11.5, -9.5, -25), drive=4, down=(-13, .85)), -9, .12, .4)


def broken():
    """断招：山壁从中间劈开的那一声，身子整个塌下去。比别的落地都靠前，一听就知道成了。"""
    seconds = 2.2
    return finish(blow(
        seconds, 82,
        ((0, "炮:shot_02", .62, 80, None), (0, "碎:bfh1_rock_breaking_01", .55, 100, None), (0, "断木:crack03.mp3", .55, 100, None), (0, "断木:impactwood22.mp3", .6, 80, None)),
        ((0, "炮:bang_10", .62, 50, None), (0, "炮:cannon_04", .62, 50, None), (0, "炮:bang_06", .6, 45, None), (0, "海:cannon_hit_wall_no_splash", .7, 50, None)),
        ((0, "炮:bang_03", .42, 28, 280), (0, "炮:cannon_01", .44, 28, 280), (0, "远爆:NenadSimic - Muffled Distant Explosion", 2.0, 28, 200)),
        late=.05, hold=.15, drop=11, stay=.30, levels=(-7.5, -6.5, -22), drive=8, colour=SPLIT, echo=-15, ease=1.5, dull=4500, down=(-12.5, .85)), -6.2, .12, .4)


def doom():
    """要人命的那一下落地：一整座山塌在你跟前。先一声压实的，低音隔 0.15 秒翻上来压住全场，后面垮上三秒。"""
    seconds = 3.6
    n = int(seconds * RATE)
    x = blow(
        seconds, 86,
        ((0, "炮:cannon_04", .52, 45, None), (0, "海:cannon_hit_wall_no_splash", .55, 50, None), (0, "碎:bfh1_rock_breaking_01", .40, 80, None)),
        ((0, "炮:bang_06", .44, 40, None), (0, "炮:bang_10", .5, 40, None), (0, "断木:impactwood17.mp3", .46, 40, None)),
        ((0, "炮:bang_03", .27, 28, 280), (0, "炸:Chunky Explosion", .5, 28, 260), (2, "远爆:NenadSimic - Muffled Distant Explosion", 1.2, 28, 200), (-1, "海:cannon_hit_ship_short", .6, 28, 220)),
        late=.15, hold=.16, drop=10, stay=.65, levels=(-8, -4.4, -23.5), drive=6.5, echo=-13, ease=3, down=(-10, 1.3))
    toll = Track(seconds, 861)
    toll.hit(.02, 0, cut(GONG, 0, 3.2, pitch=.40, low=40, high=900, fade=1.2))
    return finish(x + unit(toll.x, .1, .6) * db(-19) * curve([(0, 0), (seconds, -18)], n), -5.4, .2, .9)


def mark():
    """要记先后的那几道痕：一记大通鼓，闷而有力，好数。音高由代码一道一道往上提。"""
    t = Track(.6, 87)
    t.rows(.005, ((0, TOM % (14, 14, 6, 1), .78, 45, 1800), (0, DRUM, .9, 35, 700), (-3, "碎:bfh1_hit_06", .7, 50, 1500)))
    return finish(np.tanh(2.2 * t.x / np.abs(t.x).max()) * curve([(0, 0), (.09, 0), (.26, -13), (.6, -44)], len(t.x)), -11.5)


def catch():
    """爪子一把攥住水珠：啪地合拢，水从指缝里挤出来。"""
    return finish(blow(
        .9, 88,
        ((0, "水:splash_10", .55, 80, None), (0, "碎:bfh1_hit_08", .58, 70, None)),
        ((0, "杂二:sfx100v2_hit_02", .6, 45, None), (0, "怪:eat_02", .42, 50, None), (0, "碎:bfh1_hit_06", .55, 45, None)),
        ((0, "炮:bang_03", .42, 30, 260),),
        ((.12, 0, "水:splash_12", .5, 80, 1500), (.24, -4, "水:splash_14", .55, 80, 1500)),
        late=.03, hold=.06, drop=13, stay=.09, levels=(-12, -11, -32), drive=3.5, echo=-20), -9.6)


def glow():
    """弱点亮起来：弓拉在大镲上降到底的那一声，从身子里慢慢透出来，不抢。"""
    t = Track(1.3, 89)
    t.put(0, 0, cut("乐:VCSL/Idiophones/Struck Idiophones/Suspended Cymbal 1/susCymb1_bow_13.wav", .1, 1.0, pitch=.42, low=80, high=1400, ease=.12, fade=.8))
    t.hit(.02, -3, cut(TOM % (18, 18, 6, 1), pitch=.62, high=350, fade=.2))
    return finish(t.x * curve([(0, -4), (.2, 0), (1.3, -24)], len(t.x)), -18, .3, .3)


def bell():
    """河谷里那口钟：几人高的大钟，真管钟降下去一个多八度，垫一口大锣。"""
    t = Track(3.0, 90)
    t.hit(.006, 0, cut(BELL, 0, 3.0, pitch=.45, high=1300, fade=1.4))
    t.hit(.006, -4, cut(GONG, 0, 2.6, pitch=.55, high=1100, fade=1.4))
    t.hit(.006, -2, cut(DRUM, pitch=.7, high=450, fade=.2))
    return finish(np.tanh(1.4 * t.x / np.abs(t.x).max()) * curve([(0, 0), (.6, -5), (3.0, -28)], len(t.x)), -13, .3, .9)


def scattered():
    """它散成一阵风：长长一口气往上走，远处滚一声雷，钟响一下，雨也停了。"""
    seconds = 5.0
    n = int(seconds * RATE)
    t = Track(seconds, 83)
    t.x += air(seconds, 831, .45, 1.1) * curve([(0, -14), (.5, 0), (1.6, -2), (3.4, -16), (5, -46)], n)
    t.x = unit(t.x, .4, 1.4) * db(-3)
    far = Track(seconds, 832)
    far.put(.1, 0, cut("吼:monster_roar", 1.2, 6.8, pitch=(1.2, 1.7), low=60, high=1400, ease=.3, fade=2.0))
    far.put(.9, 1, cut("杂二:sfx100v2_thunder_01", .4, 5.0, pitch=.95, low=34, high=500, ease=.3, fade=1.4))
    t.x += unit(far.x, .5, 1.6) * db(-2) * curve([(0, 0), (2.0, -4), (4.2, -26), (5, -50)], n)
    toll = Track(seconds, 833)
    toll.hit(1.5, 0, cut(BELL, 0, 3.4, pitch=.45, high=1300, fade=2.0))
    t.x += unit(toll.x, 1.5, 2.0) * db(-3) * curve([(0, 0), (1.6, 0), (5, -26)], n)
    return finish(valley(t.x, -8, 2.6, 834, 2400, .05), -14, .4, 1.4)


# ---------------- 一直响着的 ----------------

def storm_loop():
    """打着的时候一直垫在底下：河谷里的风、雨。雷另外随机放。"""
    seconds, join = 20.0, 2.5
    total = seconds + join
    rng = np.random.default_rng(90)
    low, mid = air(total, 91, .22, .42), air(total, 92, .5, .9)
    low = signal.sosfilt(signal.butter(2, 420, "low", fs=RATE, output="sos"), low)
    rain = cut("水:loop_rain", .2, 6.6, low=300, high=4500, long=total)
    x = unit(low, 0, total) * swell(total, rng, -9, 0, 1.9) + unit(mid, 0, total) * db(-7) * swell(total, rng, -12, 0, 1.5) + unit(rain, 0, total) * db(-9) * swell(total, rng, -4, 0, 2.3)
    return loop(x, join, -25)


def funnel_loop():
    """困住人的风柱：风绕着你转，每转到跟前「呼」地一下，正好和看得见的那一圈同步（每秒 474 度）。"""
    turn = 360 / 474
    turns = 6
    seconds, join = turn * turns, turn
    total = seconds + join
    t = Track(total + 1, 93)
    for k in range(turns + 2):
        i = k % turns                                   # 首尾用同一声，接缝才对得上
        at = k * turn
        t.peak(at + .02, 0, cut(LONG_AIRS[i], pitch=.55 + .03 * (i % 3), fade=.15))
        t.peak(at + .02, -1, cut("抽:swish-%d" % (5, 7, 3, 6, 9, 1)[i], pitch=.4, fade=.05))
        t.peak(at + .05, 1, cut("翅:dragonflap.wav", .3, .75, pitch=1.1 + .05 * (i % 2), high=260, fade=.1))
    x = t.x[:int(total * RATE)]
    bed = air(total, 94, .45, .9)
    phase = np.arange(len(x)) / RATE / turn
    x = np.tanh(1.2 * unit(x, 0, total)) + bed[:len(x)] * db(-9 + 3 * np.cos(2 * np.pi * phase))
    return loop(x, join, -16)


MADE = {
    "roar": lambda: roar(True), "growl": lambda: roar(False), "above_1": lambda: above(0), "above_2": lambda: above(1),
    "pass_1": lambda: passing(0), "pass_2": lambda: passing(1), "pass_3": lambda: passing(2), "gale": gale, "fall": fall, "burst": burst, "drag": drag,
    "slam_1": lambda: slam(0), "slam_2": lambda: slam(1), "stomp_1": lambda: stomp(0), "stomp_2": lambda: stomp(1), "flood": flood,
    "struck_1": lambda: struck(0), "struck_2": lambda: struck(1),
    "bolt_1": lambda: bolt(0), "bolt_2": lambda: bolt(1), "bolt_3": lambda: bolt(2), "thunder_1": lambda: thunder(0), "thunder_2": lambda: thunder(1), "volley": volley,
    "tell_dive": tell_dive, "tell_wave": tell_wave, "tell_rain": tell_rain, "tell_thunder": tell_thunder, "tell_crush": tell_crush, "tell_kill": tell_kill, "suck": suck,
    "spit": spit, "pearl": pearl, "spike_1": lambda: spike(0), "spike_2": lambda: spike(1), "string_cut": string_cut, "strain": strain, "taut": taut, "shoot": shoot, "snap": snapped,
    "haul": haul, "wreck": wreck, "crumble": crumble, "broken": broken, "doom": doom,
    "mark": mark, "catch": catch, "glow": glow, "bell": bell, "scatter": scattered,
    "storm_loop": storm_loop, "funnel_loop": funnel_loop,
}
# 打实的那些：起音要快，打完要松
HITS = ("slam_1", "slam_2", "stomp_1", "stomp_2", "flood", "struck_1", "struck_2", "bolt_1", "bolt_2", "bolt_3", "spit", "pearl", "spike_1", "spike_2",
        "string_cut", "snap", "haul", "wreck", "crumble", "broken", "doom", "mark", "catch", "burst", "drag", "shoot")
WET = ("flood", "haul", "drag")     # 这几声打完还有水要翻出去、地要一路撕过去
FALL = ("slam_1", "slam_2", "wreck", "crumble", "broken", "doom", "burst", "bolt_1", "bolt_2", "bolt_3", "snap")     # 砸完还要往下垮，松得慢一点


def bite(x):
    """开头那一撞（1000 赫兹往上，40 毫秒）比 0.12 秒之后任何一处碎屑、水声高多少分贝。折月的重击是 2.4。"""
    w = int(.01 * RATE)
    y = signal.sosfiltfilt(signal.butter(4, 1000, "high", fs=RATE, output="sos"), x)[:len(x) // w * w].reshape(-1, w)
    e = 10 * np.log10(np.mean(y ** 2, axis=1) + 1e-12)
    k = int(np.argmax(e > e.max() - 14))
    return e[k:k + 4].max() - e[k + 12:].max() if len(e) > k + 12 else 60.0


def measure(x):
    """起音（毫秒）；松：300 赫兹以上那一层，打完 0.3 秒比撞上那一刻低多少；沉：最低那一层从撞上到涌满隔多久、又高出多少。"""
    w = int(.02 * RATE)

    def layer(kind, hz):
        y = signal.sosfiltfilt(signal.butter(4, hz, kind, fs=RATE, output="sos"), x)[:len(x) // w * w].reshape(-1, w)
        return 10 * np.log10(np.mean(y ** 2, axis=1) + 1e-12)
    e = np.abs(x)
    first = int(np.argmax(e > e.max() * .5)) * 1000 // RATE
    high, low = layer("high", 300), layer("low", 200)
    k = int(np.argmax(high[:40]))
    let = high[max(0, k - 1):k + 3].max() - high[k + 15:k + 20].mean() if len(high) > k + 20 else 60.0
    j = int(np.argmax(low[k:k + 30])) if len(low) > k else 0
    return first, let, j * 20, low[k + j] - low[k]


def throat(x):
    """是吼还是风：从低 20 分贝到低 3 分贝要多久（风和飞机是慢慢鼓起来的）；最响那一秒里，音纹比中间的底噪高多少分贝（素材里的真兽吼 9 到 15，造出来的飞机声 7；主要靠前一个数分）。"""
    w = int(.02 * RATE)
    e = 10 * np.log10(np.convolve(np.mean(x[:len(x) // w * w].reshape(-1, w) ** 2, axis=1), np.ones(4) / 4, "same") + 1e-12)
    top = int(np.argmax(e > e.max() - 3))
    k = top - int(np.argmax(e[:top + 1][::-1] < e.max() - 20))
    f, _, S = signal.spectrogram(x[top * w:top * w + RATE], RATE, nperseg=8192, noverlap=6144)
    S = 10 * np.log10(S[(f >= 120) & (f <= 1200)] + 1e-14)
    S = S - signal.savgol_filter(S, 61, 2, axis=0)
    return (top - k) * .02, float(np.mean(np.percentile(S, 97, axis=0) - np.median(S, axis=0)))


def check():
    bad = []
    for name in MADE:
        path = OUT / ("sfx_mw_lord_%s.wav" % name)
        if not path.exists():
            bad.append(name + " 不存在")
            continue
        rate, raw = wavfile.read(path)
        x = raw.astype(float) / 32768
        if rate != RATE or raw.ndim != 1 or np.abs(x).max() > .97:
            bad.append(name + " 格式或削顶")
            continue
        first, let, late, more = measure(x)
        print("%-12s %5.2f 秒  0.4 秒 %6.1f  0.12 秒 %6.1f  起音 %4d 毫秒  松 %5.1f 分贝  沉 晚 %3d 毫秒 高 %4.1f 分贝"
              % (name, len(x) / RATE, loudest(x), loudest(x, .12), first, let, late, more), flush=True)
        if name in HITS and (first > 20 or let < (2 if name in WET else 4 if name in FALL else 8)):
            bad.append(name + " 没有打中的那一下（起音 %d 毫秒，松 %.1f 分贝）" % (first, let))
        if name in HITS and name not in WET and bite(x) < 1:
            bad.append(name + " 后面的碎屑盖过了开头那一撞（只高 %.1f 分贝）" % bite(x))
        spread, power = signal.welch(x, RATE, nperseg=4096)
        crisp = 10 * np.log10(power[spread >= 2000].sum() / power.sum() + 1e-12)
        if crisp > (-9 if name == "storm_loop" else -13):
            bad.append(name + " 太脆（2000 赫兹往上占 %.1f 分贝）" % crisp)
        if name.startswith("above"):
            burst_, line = throat(x)
            print("             开口 %.2f 秒  音纹 %.1f 分贝" % (burst_, line))
            if burst_ > .3 or line < 10:
                bad.append(name + " 不像喉咙里出来的，像一阵风（开口 %.2f 秒，音纹 %.1f 分贝）" % (burst_, line))
        if name.endswith("_loop"):
            if abs(x[0] - x[-1]) > np.abs(np.diff(x)).max():
                bad.append(name + " 接缝")
        elif abs(x[-1]) > .002:
            bad.append(name + " 尾巴没收住")
    return bad


def verify():
    """素材和登记的对得上才开工。"""
    for page, files in SOURCES.items():
        for name, digest in files:
            path = SRC / "oga" / page / name
            if not path.exists():
                raise SystemExit("缺素材 %s，从 https://opengameart.org/content/%s 下载" % (path, page))
            if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise SystemExit("%s 和登记的 sha256 不一致" % path)
    for name, digest in ORCHESTRA.items():
        path = SRC / "git" / name
        if not path.exists() or hashlib.sha256(path.read_bytes()).hexdigest() != digest:
            raise SystemExit("缺 %s 或和登记的 sha256 不一致（库名就是 github.com 上的仓库名）" % path)


def render(job):
    global SRC
    name, folder = job
    SRC = Path(folder)
    pcm = np.rint(MADE[name]() * 32767).clip(-32768, 32767).astype("<i2")
    with wave.open(str(OUT / ("sfx_mw_lord_%s.wav" % name)), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(pcm.tobytes())


def main():
    global SRC
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--src", type=Path)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--only")
    a = ap.parse_args()
    if not a.check:
        if a.src is None:
            raise SystemExit("要 --src <素材目录>，或者 --check 只量成品")
        SRC = a.src
        verify()
        todo = [(name, str(SRC)) for name in MADE if not a.only or a.only in name]
        with Pool(min(4, len(todo)), maxtasksperchild=3) as pool:
            for _ in pool.imap_unordered(render, todo):
                pass
    bad = check()
    if bad:
        raise SystemExit("不合格:\n  " + "\n  ".join(bad))


if __name__ == "__main__":
    main()
