#!/usr/bin/env python3
"""沙漠之鹰模组「沙鹰刺客模组」的转枪音效：整段真实动作录音，单声道 48 kHz / PCM16。

python tools/gen_deagle_spin_sfx.py --src <素材目录>            生成到 Assets/Sounds/NewWeapons/
python tools/gen_deagle_spin_sfx.py --src <素材目录> --check    只核对磁盘上的文件与重新混音的一致

素材全部来自 OpenGameArt，CC0（公有领域，可商用、可修改、不必署名）。原文件不进仓库，要重做时按 SPIN_SOURCES 里的
地址下载到同一个目录，压缩包解在原地；脚本按 sha256 核对，不对就停。读 OGG 要本机有 ffmpeg。

deagle_spin_turn.wav   往前翻：枪口两次朝下各磕一下，第二下重，中间是手指蹭着金属
deagle_spin_turn2.wav  往回转：碰一下掉头，转到底磕实
deagle_spin_catch.wav  落回掌心：手里一沉，滑套一拉一合
每段另有 _b、_c 两个变体，游戏里换着放，不会每枪一模一样。
turn、turn2 另有 _slow 一套：同样的录音、同样的轻重，只把几下磕碰隔开，配 1.8 秒的换弹（没重铸时）；换弹快于 1.5 秒放原来那套。

前三版都被退回（全合成「有点塑料」；真实录音拼的「太 AI 了」，owner 2026-12-22、12-24）。教训写在这里：
  - 别把录音切成几十毫秒的碎片再排密：频谱上是一格一格的砖，尾音全断，一圈十几响也不是真枪的疏密；
  - 别降调叠自己：高频全没了，又闷又塑料。这条机件录音不变调时，高低频比例和官方换弹声几乎一样；
  - 一段就用一口气录下来的动作，切口落在录音本来就安静的地方，尾音留全，不加失真和假混响；
  - 响度贴着官方换弹声走，别盖过它；要枪身的分量就垫一记真的大件金属声，垫得很轻；
  - 气枪的录音别用，它本来就是塑料壳。
时间点按 DeagleSpinMotion 的角度曲线（1.2 秒一次换弹，_slow 按 1.8 秒）定，和画面同拍。上膛声仍由官方换弹完成音接在后面。

Bank、Track 与 SOURCES 由 tools/gen_zheyue_sfx.py 复用，改它们要连折月一起核对。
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
    def __init__(self, root, sources=None):
        self.root = root
        self.cache = {}
        for name, (page, digest) in (sources or SOURCES).items():
            path = root / name
            if not path.exists():
                raise SystemExit("缺素材 %s，从 %s 下载" % (name, page))
            if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
                raise SystemExit("素材 %s 和登记的 sha256 不一致" % name)

    def read(self, name):
        if name not in self.cache:
            hits = sorted(p for p in self.root.rglob(name) if "__MACOSX" not in p.parts)
            if not hits:
                raise SystemExit("缺 %s：把压缩包解在素材目录里" % name)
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


CLICKS = "equipment_clicks3.wav"
SLIDE = "reload.wav"
SPIN_SOURCES = {name: SOURCES[name] for name in (CLICKS, SLIDE)}
SPIN_SOURCES.update({
    "thud3.wav": (PAGE + "metal-impact-sounds", "3aa636679ffdc9602d27655ca59a7c7342ae137b68e54c61aad0fb3c414506ca"),
    "100-CC0-SFX_0.zip": (PAGE + "100-cc0-sfx", "a5c135878c132f1c59cca54e60061c296cd0ac27ad031ca2c41b8cd5cab3c706"),
    "sfx_100_v2.zip": (PAGE + "100-cc0-sfx-2", "0fc61b4494e2e893c0c015ced4877b3f689c7d84a48cb61daecd7ddb52db797b"),
})
VARIANTS = ("", "_b", "_c")
# 枪口朝下、磕在手指上的时刻，从各段起点算（秒）；RACK 是滑套合上
DOWN_FIRST, DOWN_SECOND, DOWN_BACK, RACK = 0.117, 0.420, 0.282, 0.112
SLOW = 1.8 / 1.2

# 每一条：(录音, 起, 止, 录音里对准画面的那一刻, 落在哪一刻, 轻重)。同一行里的几响是同一口气录下来的，不拆开。
FORWARD = (
    ((CLICKS, 0.17, 0.40, 0.216, DOWN_FIRST, 0.45), (CLICKS, 13.10, 13.50, 13.31, DOWN_SECOND, 0.62), (CLICKS, 15.02, 15.62, 15.22, 0.25, 1.5)),
    ((CLICKS, 2.14, 2.44, 2.187, DOWN_FIRST, 0.70), (CLICKS, 9.59, 9.86, 9.655, DOWN_SECOND, 0.62), (CLICKS, 15.02, 15.62, 15.35, 0.27, 1.4)),
    ((CLICKS, 17.43, 17.66, 17.468, DOWN_FIRST, 1.9), (CLICKS, 18.90, 19.28, 19.12, DOWN_SECOND, 0.95), (CLICKS, 15.02, 15.62, 15.28, 0.24, 1.5)),
)
BACK = (
    ((CLICKS, 14.62, 14.99, 14.645, 0.012, 0.55), (CLICKS, 18.05, 18.28, 18.078, DOWN_BACK, 0.62), (CLICKS, 15.02, 15.62, 15.22, 0.17, 1.3)),
    ((CLICKS, 8.60, 8.74, 8.637, 0.020, 0.42), (CLICKS, 22.53, 22.80, 22.590, DOWN_BACK, 0.62), (CLICKS, 15.02, 15.62, 15.35, 0.16, 1.3)),
    ((CLICKS, 5.68, 6.00, 5.710, 0.015, 0.95), (CLICKS, 19.64, 19.98, 19.742, DOWN_BACK, 0.58), (CLICKS, 15.02, 15.62, 15.28, 0.16, 1.2)),
)
CATCH = (
    ((SLIDE, 1.098, 1.50, 1.112, 0.018, 0.30), (CLICKS, 0.84, 1.08, 0.890, 0.002, 0.42)),
    ((SLIDE, 1.098, 1.50, 1.112, 0.024, 0.29), (CLICKS, 21.97, 22.25, 22.020, 0.002, 0.34)),
    ((SLIDE, 1.098, 1.50, 1.112, 0.015, 0.30), (CLICKS, 4.27, 4.52, 4.350, 0.002, 0.36)),
)
# 枪身的分量：真的大件金属声，(录音, 起音时刻)，轻轻垫在主要那一磕底下
BODIES = (("metal_03.ogg", 0.010), ("sfx100v2_metal_hit_01.ogg", 0.010), ("metal_10.ogg", 0.028))


def place(track, clip, mark, at, gain):
    """把片段里的 mark 秒对到音轨的 at 秒。"""
    start = int((at - mark) * RATE)
    skip = max(0, -start)
    start = max(0, start)
    n = min(len(clip) - skip, len(track) - start)
    track[start:start + n] += clip[skip:skip + n] * gain


def moves(bank, seconds, rows, pace=1.0):
    """整段动作按原速、原调放上去，只在两头各留一点淡入淡出；pace 只挪落点，不拉长录音。"""
    track = np.zeros(int(seconds * RATE))
    head, tail = int(0.004 * RATE), int(0.03 * RATE)
    for name, begin, end, mark, at, gain in rows:
        clip = bank.read(name)[int(begin * RATE):int(end * RATE)].copy()
        clip[:head] *= np.linspace(0, 1, head)
        clip[-tail:] *= np.cos(np.linspace(0, np.pi / 2, tail)) ** 2
        place(track, clip, mark - begin, at * pace, gain)
    return track


def whole(bank, track, name, mark, at, gain):
    clip = bank.read(name)
    place(track, clip / np.abs(clip).max(), mark, at, gain)


def finish(track, peak_db):
    track = track * 10 ** (peak_db / 20) / np.abs(track).max()
    return np.round(track * 32767).astype("<i2").tobytes()


def turn_forward(bank, k, seconds=0.80, pace=1.0):
    track = moves(bank, seconds, FORWARD[k], pace)
    whole(bank, track, *BODIES[k], DOWN_FIRST * pace, 0.13)
    whole(bank, track, *BODIES[k], DOWN_SECOND * pace, 0.22)
    return finish(track, -8.0)


def turn_back(bank, k, seconds=0.62, pace=1.0):
    track = moves(bank, seconds, BACK[k], pace)
    whole(bank, track, *BODIES[(k + 1) % 3], DOWN_BACK * pace, 0.22)
    return finish(track, -8.5)


def catch(bank, k):
    track = moves(bank, 0.70, CATCH[k])
    whole(bank, track, "thud3.wav", 0.020, 0.004, 0.40)
    whole(bank, track, *BODIES[k], RACK, 0.34)
    # 滑套录音偏亮：6 kHz 以上整体放低 5 dB，不砍掉
    low = signal.sosfiltfilt(signal.butter(1, 6000, "low", fs=RATE, output="sos"), track)
    return finish(low + (track - low) * 10 ** (-5 / 20), -4.5)


def build(bank):
    made = {}
    for k, suffix in enumerate(VARIANTS):
        made["deagle_spin_turn%s.wav" % suffix] = turn_forward(bank, k)
        made["deagle_spin_turn2%s.wav" % suffix] = turn_back(bank, k)
        made["deagle_spin_catch%s.wav" % suffix] = catch(bank, k)
        made["deagle_spin_turn_slow%s.wav" % suffix] = turn_forward(bank, k, 1.01, SLOW)
        made["deagle_spin_turn2_slow%s.wav" % suffix] = turn_back(bank, k, 0.76, SLOW)
    return made


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--src", type=Path, required=True)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    bad = []
    for name, pcm in build(Bank(args.src, SPIN_SOURCES)).items():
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
