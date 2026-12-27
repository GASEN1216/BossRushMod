#!/usr/bin/env python3
"""原创程序化群岛环境音；标准库生成 32 kHz / mono / PCM16 WAV，不依赖外部录音。

python tools/gen_sky_island_sfx.py [--check]
产物属于 Assets/Sounds/SkyIsland，由正式编译脚本随 Mod 部署。
"""
import argparse
import math
import random
import struct
import wave
from pathlib import Path

RATE = 32000
OUT = Path(__file__).resolve().parents[1] / "Assets/Sounds/SkyIsland"
DURATIONS = {"island_wind.wav": 8.0, "wind_chimes.wav": 4.0,
             "homecoming_bell.wav": 7.0, "device_awake.wav": 2.5, "gnat_buzz.wav": 1.0,
             "frog_chorus.wav": 5.0, "waterfall.wav": 8.0, "wheel_water.wav": 6.4,
             # 头目 / 岛主招式的一次性回执（SkyIslandBossSfx）：蓄力、落地、桩碎、换阶段、倒下。
             "boss_telegraph.wav": 0.8, "boss_impact.wav": 0.9, "boss_shatter.wav": 0.7,
             "boss_phase.wav": 1.6, "boss_defeat.wav": 2.4}
# 无缝循环：不做首尾淡出，校验「接缝处的跳变不大于文件内部最大的相邻采样跳变」。
# 云蚋的嗡声全场只有一个共享发声体循环播放（SkyIslandGnats），接缝处一顿就是每秒一次的咔哒。
# 瀑布与水车的水声同理：噪声按整段首尾相接地滤波，气泡越过结尾的部分绕回开头。
LOOPS = {"gnat_buzz.wav", "waterfall.wav", "wheel_water.wav"}


def gnat_buzz(t):
    # 整数赫兹 + 整秒时长：每个分量在循环边界上回到同一相位，t=0 处全部分量为 0。
    # 410 Hz 的锯齿味谐波叠一条 423 Hz 的副声（13 Hz 拍频，听起来是一群而不是一只），再按 23 Hz 振翅起伏。
    wing = .78 + .22 * math.sin(math.tau * 23 * t)
    tone = sum(a * math.sin(math.tau * f * t) for f, a in ((410, 1.0), (820, .5), (1230, .3), (1640, .16), (2050, .09)))
    swarm = .45 * math.sin(math.tau * 423 * t) + .2 * math.sin(math.tau * 846 * t)
    return (tone + swarm) * wing


def bell(t, frequency, decay):
    if t < 0:
        return 0.0
    attack = min(1.0, t * 350)
    return attack * sum(math.sin(math.tau * frequency * partial * t) *
                        math.exp(-t * decay * (1 + i * .32)) / (1 + i * 1.4)
                        for i, partial in enumerate((1, 2.013, 2.71, 4.08, 5.43)))


def frog_chorus(t):
    # 两只成蛙错落应答：短促气囊脉冲、下降音高与谐波共鸣，中间留白，避免连续高音盖住脚步。
    value = 0.0
    for start, frequency, length in ((.15, 340, .65), (.95, 290, .8), (2.25, 340, .6), (3.35, 290, .85)):
        local = t - start
        if not 0 < local < length:
            continue
        phase = math.tau * (frequency * local - 35 * local * local / length)
        envelope = math.sin(math.pi * local / length) ** 2
        pulse = (.5 + .5 * math.sin(math.tau * 31 * local)) ** 2
        value += envelope * pulse * (math.sin(phase) + .55 * math.sin(phase * 2) + .3 * math.sin(phase * 3))
    return value


def ringed_band(white, low, high):
    """首尾相接的一段噪声过一道带通：先空跑一圈让滤波器进入稳态，第二圈的结尾就接得上开头。"""
    a, b = math.exp(-math.tau * low / RATE), math.exp(-math.tau * high / RATE)
    slow = fast = soft = 0.0
    out = []
    for lap in range(2):
        for x in white:
            fast += (x - fast) * (1 - b)
            soft += (fast - soft) * (1 - b)                                     # 高处多滤一道，水声不带沙沙的刺
            slow += (soft - slow) * (1 - a)
            if lap:
                out.append(soft - slow)
    level = math.sqrt(sum(v * v for v in out) / len(out))
    return [v / level for v in out]


def bubble(values, start, frequency, length, gain):
    """一个气泡：短短一声往上滑的水音，越过结尾就绕回开头。"""
    count, total = int(length * 5 * RATE), len(values)
    for i in range(count):
        t = i / RATE
        values[(start + i) % total] += gain * min(1.0, t * 900) * math.exp(-t / length) * math.sin(math.tau * frequency * (t + .9 * t * t / length))


def water_loop(rng, seconds, wheel):
    """瀑布：低处的轰响、水帘的沙响和不断破开的气泡。水车：竹筒一只接一只倒水，木轴偶尔吱一声。"""
    total = int(seconds * RATE)
    white = [rng.uniform(-1, 1) for _ in range(total)]
    layers = [ringed_band(white, 240, 1300), ringed_band(white[total // 3:] + white[:total // 3], 1300, 6200)]
    layers.append(ringed_band(white[total // 5:] + white[:total // 5], 55, 230))
    turns = [(k, rng.uniform(0, math.tau)) for k in (1, 2, 3, 5, 8, 13)]        # 整数圈的起伏，循环边界上接得住
    values = []
    for i in range(total):
        u = i / total
        swell = 1 + .16 * sum(math.sin(math.tau * k * u + phase) for k, phase in turns) / 2.4
        if wheel:
            since = (u * 3 % 1) * seconds / 3                                   # 一圈声里倒三回，和轮子上竹筒的间隔一样
            pour = min(1.0, since / .07) * math.exp(-max(0.0, since - .42) / .26)
            values.append(layers[0][i] * (.10 + .62 * pour) + layers[1][i] * (.045 + .34 * pour) * swell + layers[2][i] * .10 * swell)
        else:
            values.append((layers[2][i] * .95 + layers[0][i] * .62) * swell + layers[1][i] * .30 * (2 - swell))
    for _ in range(int(seconds * (34 if wheel else 95))):
        at = rng.random()
        if wheel and rng.random() < .8:                                         # 气泡大多跟在倒下来的那股水后面
            at = (rng.randrange(3) + min(.62, .03 + rng.expovariate(5.5))) / 3
        size = rng.random() ** 2
        bubble(values, int(at * total) % total, 1750 - 1250 * size + rng.uniform(-90, 90), .006 + .022 * size, rng.uniform(.35, 1.1) * (1.0 if wheel else .85))
    if wheel:
        for k in range(26):                                                     # 木轴：一小串越来越密的涩响
            bubble(values, int((.735 + .00052 * k ** 1.55) * total), 410 + 5 * k, .010, .30 * math.sin(math.pi * (k + 1) / 27))
    start = min((i for i in range(total) if values[i - 1] < 0 <= values[i]), key=lambda i: abs(values[i]))
    return values[start:] + values[:start]


def boss_telegraph(t, seconds, noise):
    # 蓄力：一条从 196 Hz 滑到 392 Hz 的暖色长音越来越响，外面裹一层风声；最后 0.1 秒收掉，落地声接在后面。
    swell = min(1.0, t * 40) * (t / seconds) ** 1.6
    f0, f1 = 196.0, 392.0
    phase = math.tau * (f0 * t + (f1 - f0) * t * t / (2 * seconds))
    tone = math.sin(phase) + .45 * math.sin(2 * phase) + .2 * math.sin(3 * phase)
    return swell * (tone + 1.4 * noise)


def boss_impact(t, noise):
    # 落地：90 Hz 滑到 42 Hz 的闷响（胸口那一下）+ 一团快速衰减的低通噪声（扬尘）+ 起手一声短促的咔。
    glide = 42 + 48 * math.exp(-t * 9)
    phase = math.tau * (42 * t + 48 * (1 - math.exp(-t * 9)) / 9)
    thump = math.sin(phase) * math.exp(-t * 6.5) * min(1.0, t * 900)
    dust = noise * 3.2 * math.exp(-t * 11) * min(1.0, t * 600)
    click = math.sin(math.tau * 1800 * t) * math.exp(-t * 90) * .35 * min(1.0, t * 2000)
    return thump * (1.0 + .2 * (glide / 90)) + dust + click


def boss_shatter(t, rng):
    # 桩碎：星铜片那种短促的金属叮当（非谐分音、衰减快）+ 碎屑的噼啪。
    ring = bell(t, 1318.5, 6.0) * .7 + bell(t - .045, 1760, 7.5) * .45 + bell(t - .11, 987.8, 5.0) * .35
    crackle = (rng.uniform(-1, 1) if rng.random() < .35 else 0.0) * math.exp(-t * 16) * min(1.0, t * 800)
    return ring + crackle * .9


def boss_phase(t, noise):
    # 换阶段：一记低沉的锣（110 / 165 Hz）+ 由弱到强再退的风涌。
    gong = bell(t, 110, 1.1) * .9 + bell(t - .06, 164.8, 1.4) * .5
    surge = noise * 2.4 * math.sin(math.pi * min(1.0, t / 1.2)) ** 2
    return gong + surge


def boss_defeat(t):
    # 倒下：一条从 330 Hz 落到 110 Hz 的叹息音，接一声渐远的钟。
    fall = 330 * math.exp(-t * .95)
    phase = math.tau * 330 * (1 - math.exp(-t * .95)) / .95
    sigh = (math.sin(phase) + .35 * math.sin(2 * phase)) * math.exp(-t * 1.6) * min(1.0, t * 60) * (.6 + .4 * fall / 330)
    return sigh * .8 + bell(t - .35, 196, .9) * .75 + bell(t - .35, 293.7, 1.2) * .3


def generate(name, seconds):
    rng = random.Random(20260908)
    low = 0.0
    values = water_loop(rng, seconds, name == "wheel_water.wav") if name in ("waterfall.wav", "wheel_water.wav") else []
    for index in range(0 if values else int(seconds * RATE)):
        t = index / RATE
        if name == "island_wind.wav":
            low = low * .985 + rng.uniform(-1, 1) * .015
            value = low * (.6 + .24 * math.sin(math.tau * t / seconds))
            value *= min(1, t / .5, (seconds - t) / .5)
        elif name == "wind_chimes.wav":
            value = sum(bell(t - delay, freq, 1.4) * .10 for delay, freq in
                        ((0, 1046.5), (.35, 1318.5), (.82, 1568), (1.8, 1174.7)))
        elif name == "homecoming_bell.wav":
            value = bell(t, 220, .53) * .22 + bell(t - 1.8, 329.63, .65) * .12
        elif name == "gnat_buzz.wav":
            value = gnat_buzz(t)
        elif name == "frog_chorus.wav":
            value = frog_chorus(t)
        elif name == "boss_telegraph.wav":
            low = low * .9 + rng.uniform(-1, 1) * .1
            value = boss_telegraph(t, seconds, low)
        elif name == "boss_impact.wav":
            low = low * .82 + rng.uniform(-1, 1) * .18
            value = boss_impact(t, low)
        elif name == "boss_shatter.wav":
            value = boss_shatter(t, rng)
        elif name == "boss_phase.wav":
            low = low * .94 + rng.uniform(-1, 1) * .06
            value = boss_phase(t, low)
        elif name == "boss_defeat.wav":
            value = boss_defeat(t)
        else:
            value = sum(bell(t - delay, freq, 2.0) * .12 for delay, freq in
                        ((0, 523.25), (.22, 659.25), (.44, 783.99), (.66, 1046.5)))
        values.append(value if name in LOOPS else value * min(1, max(0, seconds - t) / .12))
    peak = max(abs(v) for v in values)
    # 环境风比提示音轻，峰值有明确上限，循环边界归零。嗡声介于风与提示音之间：听得见、盖不过枪声。
    target = .09 if name == "island_wind.wav" else .12 if name in ("gnat_buzz.wav", "frog_chorus.wav") else .17 if name in LOOPS else .32
    scale = target / max(peak, .001)
    with wave.open(str(OUT / name), "wb") as wav:
        wav.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        wav.writeframes(b"".join(struct.pack("<h", round(v * scale * 32767)) for v in values))


def check():
    for name, seconds in DURATIONS.items():
        with wave.open(str(OUT / name), "rb") as wav:
            assert (wav.getnchannels(), wav.getsampwidth(), wav.getframerate()) == (1, 2, RATE), name
            assert wav.getnframes() == int(seconds * RATE), name
            raw = wav.readframes(wav.getnframes())
        samples = struct.unpack("<" + "h" * (len(raw) // 2), raw)
        assert 500 < max(abs(v) for v in samples) < 15000, name
        if name in LOOPS:
            largest_step = max(abs(samples[i + 1] - samples[i]) for i in range(len(samples) - 1))
            assert abs(samples[0]) < 50 and abs(samples[-1] - samples[0]) <= largest_step, name + " 循环接缝不连续"
        else:
            assert abs(samples[0]) < 50 and abs(samples[-1]) < 50, name
        print("PASS", name, len(samples), "samples")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--only", choices=tuple(DURATIONS), help="只重建指定音效，随后仍校验整套文件")
    args = parser.parse_args()
    if not args.check:
        OUT.mkdir(parents=True, exist_ok=True)
        for filename, duration in DURATIONS.items():
            if args.only is None or filename == args.only:
                generate(filename, duration)
    check()
