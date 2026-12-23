#!/usr/bin/env python3
"""沙漠之鹰模组「孤鹰回旋」的三段转枪音效：用真实录音剪辑、分层、混音，单声道 48 kHz / PCM16。

python tools/gen_deagle_spin_sfx.py --src <素材目录>            生成到 Assets/Sounds/NewWeapons/
python tools/gen_deagle_spin_sfx.py --src <素材目录> --check    只核对磁盘上的文件与重新混音的一致

素材全部来自 OpenGameArt，CC0（公有领域，可商用、可修改、不必署名）。原文件不进仓库，要重做时按 SOURCES 里的
地址下载到同一个目录，两个压缩包解在原地；脚本按 sha256 核对，不对就停。读 FLAC 要本机有 ffmpeg。

deagle_spin_turn.wav   往前翻：每圈一记护圈重磕，中间是松动零件的碎响，越走越疏
deagle_spin_turn2.wav  往回转：磕一下掉头，碎响越转越密
deagle_spin_catch.wav  落回掌心：啪地拍实，滑套拉到底、合上，枪身闷闷一震

全合成的那一版被退回（owner 2026-12-22：「有点塑料」）。教训写在这里：
  - 正弦模态加噪声没有真金属的杂乱细节，再怎么调也像玩具；
  - 录音直接用也不行：近距离录的小机件 500 Hz 以下是空的，又尖又薄。每一响都要分三层：
    原速留清脆，降调出枪身，再降出底，最后过一点房间；
  - 气枪的录音别用，它本来就是塑料壳；
  - 转枪的主角是金属碎响，不是风声：第一版真实录音把风声放得最重，和 owner 指的参考正好相反。
时间点按 DeagleSpinMotion 的角度曲线（1.2 秒一次换弹）算，和画面同拍。上膛声仍由官方换弹完成音接在后面。
"""

import argparse
import hashlib
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np
from scipy import signal

OUT = Path(__file__).resolve().parents[1] / "Assets/Sounds/NewWeapons"
RATE = 48000
RELOAD = 1.2
PAGE = "https://opengameart.org/content/"
SOURCES = {
    # 文件: (页面, sha256)
    "reload.wav": (PAGE + "handgun-reload-sound-effect", "091399145b174ac3b2e0df245b4712a13ce85df072e37256b0fc32658718be53"),
    "equipment_clicks3.wav": (PAGE + "equipment-clicks-iii", "1cd2612f226886a7c0badbe26e9732e097a448e97cbea72a3e3cd2c8aa91ace8"),
    "clink3.wav": (PAGE + "metal-impact-sounds", "dd07516e51e9092efc36d13668de7d29d096955a437894cedeb5064933e2650f"),
    "swoshes.7z": (PAGE + "swish-bamboo-stick-weapon-swhoshes", "2d55b26f918a4d8042e2c97a4db81392757195f5aaac9039f5ec2c557b6f11f2"),
    "swishes.zip": (PAGE + "swishes-sound-pack", "7980215241b739a787dcf26f660ce510bb237900968789395a86911619795693"),
}


class Bank(object):
    def __init__(self, root):
        self.root = root
        self.cache = {}
        for name, (page, digest) in SOURCES.items():
            path = root / name
            if not path.exists():
                raise SystemExit("缺素材 %s，从 %s 下载" % (name, page))
            if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise SystemExit("素材 %s 和登记的 sha256 不一致" % name)

    def read(self, name):
        if name not in self.cache:
            hits = sorted(p for p in self.root.rglob(name) if "__MACOSX" not in p.parts)
            if not hits:
                raise SystemExit("缺 %s：把 swoshes.7z 和 swishes.zip 解在素材目录里" % name)
            raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(hits[0]), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"],
                                 check=True, capture_output=True).stdout
            self.cache[name] = np.frombuffer(raw, "<f4").astype(float)
        return self.cache[name]

    def cut(self, name, start=0.0, end=None, pitch=1.0, low=None, high=None, fade=0.012):
        """剪一段、变调（变速）、滤波，峰值归一。"""
        x = self.read(name)
        x = x[int(start * RATE):None if end is None else int(end * RATE)].copy()
        if pitch != 1.0:
            x = signal.resample(x, int(len(x) / pitch))
        if low:
            x = signal.sosfilt(signal.butter(2, low, "high", fs=RATE, output="sos"), x)
        if high:
            x = signal.sosfilt(signal.butter(2, high, "low", fs=RATE, output="sos"), x)
        head, tail = int(RATE * 0.0008), min(len(x) // 2, int(RATE * fade))
        x[:head] *= np.linspace(0, 1, head)
        x[-tail:] *= np.cos(np.linspace(0, np.pi / 2, tail)) ** 2
        return x / np.max(np.abs(x))


class Track(object):
    def __init__(self, seconds):
        self.x = np.zeros(int(RATE * seconds))

    def swing(self, at, clip, gain):
        """风声：最响处落在 at。"""
        self.put(int(at * RATE) - int(np.argmax(np.convolve(clip ** 2, np.ones(480) / 480, "same"))), clip, gain)

    def strike(self, at, clip, gain):
        """击打：起音落在 at。同一响的几层变调不同，起音前的空白也不同，不对齐就会散成一片。"""
        self.put(int(at * RATE) - int(np.argmax(np.abs(clip) > 0.45)), clip, gain)

    def put(self, start, clip, gain):
        skip = max(0, -start)
        clip = clip[skip:]
        start = max(0, start)
        n = min(len(clip), len(self.x) - start)
        if n > 0:
            self.x[start:start + n] += clip[:n] * gain

    def finish(self, room, drive, peak_db, tail):
        """房间是一小段衰减噪声的卷积，只留中低频；最后轻压一下，让几层粘在一起。"""
        rng = np.random.default_rng(785)
        t = np.arange(int(RATE * 0.16)) / RATE
        ir = rng.standard_normal(len(t)) * np.exp(-t / 0.032) * np.clip((t - 0.004) / 0.004, 0, 1)
        ir = signal.sosfilt(signal.butter(2, [180, 3600], "band", fs=RATE, output="sos"), ir)
        ir /= np.sqrt(np.sum(ir ** 2))
        x = self.x + room * signal.fftconvolve(self.x, ir)[:len(self.x)]
        x = signal.sosfilt(signal.butter(2, 42, "high", fs=RATE, output="sos"), x)
        x = np.tanh(drive * x / np.max(np.abs(x)))
        n = int(RATE * tail)
        x[-n:] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2
        x *= 10 ** (peak_db / 20) / np.max(np.abs(x))
        return np.round(x * 32767).astype("<i2").tobytes()


def angle(u):
    """DeagleSpinMotion.Angle 的同一条曲线（度）。"""
    ease = lambda x, p: 1 - (1 - np.clip(x, 0, 1)) ** p
    forward = -70 + 520 * ease(np.clip((u - 0.11) / 0.35, 0, 1) ** 1.25, 1.7)
    hang = 450 + 9 * np.sin(np.clip((u - 0.46) / 0.10, 0, 1) * np.pi)
    back = 450 - 458 * ease(np.clip((u - 0.56) / 0.31, 0, 1) ** 1.45, 1.5)
    return np.where(u <= 0.46, forward, np.where(u <= 0.56, hang, back))


def crossing(begin, end, degrees):
    """枪口转到某个角度的时刻，从这一段起点算（秒）。"""
    u = np.linspace(begin, end, 6000)
    a = angle(u)
    return (u[int(np.argmin(np.abs(a - degrees)))] - begin) * RELOAD


CLICKS = "equipment_clicks3.wav"
# 一圈里的零件声：(离重磕多少度, 轻重)。重磕是护圈挂回手指，后面跟一记回弹，其余是松动零件的碎响。
# 疏密和轻重比例照 owner 指的参考（每圈一记重的，碎响多在它的一到三成），排法是自己的。
RATTLE = ((0, 1.00), (13, 0.30), (41, 0.13), (74, 0.50), (103, 0.17), (138, 0.12), (166, 0.27), (201, 0.14),
          (229, 0.21), (262, 0.11), (291, 0.29), (318, 0.15), (342, 0.20))
# 碎响用的颗粒：都是真机件的短促一响，轮着用，免得听出重复
GRAINS = (5.108, 7.992, 8.633, 12.569, 14.681, 9.653, 7.274, 14.640)


def knock(track, bank, at, gain, pitch=1.0):
    """重磕：原速的脆、降调的枪身、再降出底，外加一丝钢声。"""
    track.strike(at, bank.cut(CLICKS, 16.292, 16.33, 0.80 * pitch, low=900, high=10000, fade=0.03), gain * 0.80)
    track.strike(at, bank.cut(CLICKS, 18.055, 18.09, 0.66 * pitch, low=320, high=5000, fade=0.03), gain * 0.78)
    track.strike(at, bank.cut(CLICKS, 18.055, 18.085, 0.38 * pitch, low=130, high=1500, fade=0.045), gain * 0.42)
    track.strike(at, bank.cut("clink3.wav", 0.024, 0.20, 0.78 * pitch, low=1200, high=7000, fade=0.10), gain * 0.07)


def tick(track, bank, index, at, gain, rng):
    """碎响：一颗短促的机件声，配一层降调的薄身子。"""
    start = GRAINS[index % len(GRAINS)]
    pitch = rng.uniform(0.74, 0.98)
    track.strike(at, bank.cut(CLICKS, start, start + 0.032, pitch, low=700, high=10500), gain * 0.85)
    track.strike(at, bank.cut(CLICKS, start, start + 0.032, pitch * 0.52, low=260, high=3800, fade=0.03), gain * 0.70)


def rattle(track, bank, begin, end, first, last, seed):
    """枪从 first 度转到 last 度，沿途按 RATTLE 发声；转得快就密，转得慢就疏。重磕落在 90 度（枪口朝下）。"""
    rng = np.random.default_rng(seed)
    low, high = min(first, last), max(first, last)
    way = 1 if last > first else -1
    index = 0
    for turn in range(-2, 4):
        for offset, weight in RATTLE:
            degrees = 90 + 360 * turn + way * offset
            if not low <= degrees <= high:
                continue
            at = crossing(begin, end, degrees)
            if weight == 1.0:
                knock(track, bank, at, 1.0, rng.uniform(0.95, 1.05))
            else:
                tick(track, bank, index, at, weight * rng.uniform(0.85, 1.15), rng)
                index += 1


def turn_forward(bank):
    track = Track(0.52)
    rattle(track, bank, 0.11, 0.46, -70, 450, 1)
    # 风声只垫在底下，听得出在转就够
    track.swing(crossing(0.11, 0.46, 60), bank.cut("swosh-17.flac", pitch=1.60, low=420), 0.20)
    track.swing(crossing(0.11, 0.46, 260), bank.cut("swosh-16.flac", pitch=1.35, low=420), 0.14)
    return track.finish(0.10, 1.35, -3.0, 0.05)


def turn_back(bank):
    track = Track(0.372)
    rattle(track, bank, 0.56, 0.87, 450, -8, 2)
    track.swing(crossing(0.56, 0.87, 95), bank.cut("swosh-17.flac", pitch=1.80, low=450), 0.22)
    return track.finish(0.10, 1.35, -3.0, 0.045)


def catch(bank):
    track = Track(0.60)
    # 啪：掌心拍实。用挥棍的低频和降了一个多八度的机件，不用正弦波
    track.swing(0.014, bank.cut("swish-3.wav", pitch=0.70, high=380), 0.80)
    track.strike(0.002, bank.cut(CLICKS, 18.055, 18.19, 0.32, low=80, high=1500, fade=0.12), 0.70)
    track.strike(0.002, bank.cut(CLICKS, 18.055, 18.12, 0.80, low=500, high=6000), 0.30)
    # 咔：滑套拉到底
    pull, slam = 0.050, 0.108
    track.strike(pull, bank.cut("reload.wav", 1.098, 1.150, 0.90, low=1000, high=9000), 0.30)
    track.strike(pull, bank.cut("reload.wav", 1.098, 1.140, 0.48, low=260, high=4000, fade=0.05), 0.48)
    # 嚓：滑套合上，四层起音对齐，一下到位
    track.strike(slam, bank.cut("reload.wav", 1.196, 1.330, 0.92, low=1300, high=10000), 0.62)
    track.strike(slam, bank.cut("reload.wav", 1.196, 1.290, 0.50, low=280, high=4500, fade=0.10), 0.80)
    track.strike(slam, bank.cut(CLICKS, 21.325, 21.44, 0.38, low=140, high=2600, fade=0.16), 0.95)
    track.strike(slam, bank.cut(CLICKS, 18.055, 18.19, 0.24, low=65, high=650, fade=0.20), 0.85)
    # 钢的余震，压得很低
    track.strike(slam, bank.cut("clink3.wav", 0.024, 0.29, 0.62, low=700, high=5200, fade=0.15), 0.10)
    return track.finish(0.24, 1.9, -3.5, 0.12)


def build(bank):
    return {
        "deagle_spin_turn.wav": turn_forward(bank),
        "deagle_spin_turn2.wav": turn_back(bank),
        "deagle_spin_catch.wav": catch(bank),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--src", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    bad = []
    for name, pcm in build(Bank(args.src)).items():
        path = OUT / name
        if args.check:
            if not path.exists():
                bad.append(name + " 不存在")
                continue
            with wave.open(str(path)) as w:
                old = np.frombuffer(w.readframes(w.getnframes()), "<i2").astype(int)
                new = np.frombuffer(pcm, "<i2").astype(int)
                if (w.getframerate(), w.getnchannels(), w.getsampwidth()) != (RATE, 1, 2) or len(old) != len(new) or np.max(np.abs(old - new)) > 2:
                    bad.append(name + " 与脚本混音的不一致")
            continue
        with wave.open(str(path), "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(pcm)
        print(name, round(len(pcm) / 2 / RATE, 2), "秒")
    if bad:
        print("\n".join(bad))
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
