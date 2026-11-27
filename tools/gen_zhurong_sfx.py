#!/usr/bin/env python3
"""程序化合成祝融喷火器（500221）的持续火声，输出到 Assets/Sounds/NewWeapons/。

用法：
    python tools/gen_zhurong_sfx.py            # 生成 3 个 wav
    python tools/gen_zhurong_sfx.py --check    # 只检查文件是否齐全

产物（32 kHz 单声道 16-bit，峰值约 -6 dBFS，与新武器音效同一响度口径）：
    zhurong_ignite.wav      开喷：一记低沉的「轰」+ 往上卷的风声，像一口气点着了
    zhurong_roar_loop.wav   喷着不放：低频火吼 + 中频翻滚 + 稀疏的噼啪，2 秒无缝循环（首尾交叉淡化）
    zhurong_tail.wav        松手：火声往下收、吐两声噗噗的余火

逐发枪声由 ZhurongRuntime 的循环火声代替（ZhurongPatches 静音官方 PostShootSound）；
这三个文件缺失时运行时退回官方枪声，不会变成哑枪。
Assets/ 整体被 .gitignore 忽略（local-only），本脚本进 git 保证可复现；
compile_official.bat 的部署段会把 Assets\\Sounds\\NewWeapons 拷到游戏目录。
只依赖 numpy 与标准库 wave。
"""

from __future__ import annotations

import argparse
import os
import sys
import wave

import numpy as np

SAMPLE_RATE = 32000
PEAK = 0.5  # -6 dBFS

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT_DIR = os.path.join(ROOT, "Assets", "Sounds", "NewWeapons")
FILES = ("zhurong_ignite.wav", "zhurong_roar_loop.wav", "zhurong_tail.wav")


def _t(duration: float) -> np.ndarray:
    return np.arange(int(SAMPLE_RATE * duration)) / SAMPLE_RATE


def _one_pole_lowpass(x: np.ndarray, cutoff_hz) -> np.ndarray:
    """一阶低通；cutoff_hz 可以是标量，也可以是逐样本的数组（做扫频）。"""
    dt = 1.0 / SAMPLE_RATE
    cut = np.broadcast_to(np.asarray(cutoff_hz, dtype=float), x.shape)
    rc = 1.0 / (2 * np.pi * cut)
    alpha = dt / (rc + dt)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += alpha[i] * (v - acc)
        y[i] = acc
    return y


def _highpass(x: np.ndarray, cutoff_hz) -> np.ndarray:
    return x - _one_pole_lowpass(x, cutoff_hz)


def _bandpass(x: np.ndarray, low_hz, high_hz) -> np.ndarray:
    return _highpass(_one_pole_lowpass(x, high_hz), low_hz)


def _smooth_noise(rng: np.random.Generator, n: int, rate_hz: float) -> np.ndarray:
    """慢变的 0..1 随机包络（火焰翻滚的起伏），按 rate_hz 取控制点再线性插值。"""
    points = max(2, int(n / SAMPLE_RATE * rate_hz) + 2)
    ctrl = rng.uniform(0.0, 1.0, size=points)
    xs = np.linspace(0, points - 1, n)
    return np.interp(xs, np.arange(points), ctrl)


def _crackles(rng: np.random.Generator, n: int, per_second: float, tau: float = 0.004) -> np.ndarray:
    """噼啪：随机时刻的极短衰减脉冲，过一道高通，像木料和油脂在火里炸开。"""
    out = np.zeros(n)
    count = rng.poisson(per_second * n / SAMPLE_RATE)
    width = int(tau * 8 * SAMPLE_RATE)
    seg = np.arange(width) / SAMPLE_RATE
    for start in rng.integers(0, max(1, n - width), size=count):
        amp = rng.uniform(0.3, 1.0) * rng.choice([-1.0, 1.0])
        out[start:start + width] += amp * rng.standard_normal(width) * np.exp(-seg / tau)
    return _highpass(out, 1800.0)


def _normalize(x: np.ndarray, peak: float = PEAK) -> np.ndarray:
    m = float(np.max(np.abs(x))) if x.size else 0.0
    return x if m <= 1e-9 else x * (peak / m)


def _write_wav(path: str, samples: np.ndarray) -> None:
    pcm = (np.clip(samples, -1.0, 1.0) * 32767.0).astype("<i2")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(pcm.tobytes())


def _roar_body(rng: np.random.Generator, n: int) -> np.ndarray:
    """持续火声的本体：低频火吼 + 中频翻滚 + 高频嘶声，各自按慢变包络起伏。"""
    white = rng.standard_normal(n)
    # 低频火吼：60–420 Hz，起伏慢（约 3 Hz），是「一股火在往外推」的分量
    rumble = _bandpass(white, 60.0, 420.0) * (0.7 + 0.5 * _smooth_noise(rng, n, 3.0))
    # 中频翻滚：400–1600 Hz，起伏快一些（约 9 Hz），火舌在抖
    churn = _bandpass(rng.standard_normal(n), 400.0, 1600.0) * (0.45 + 0.55 * _smooth_noise(rng, n, 9.0))
    # 高频嘶声：2.5–7 kHz，压得很低，只给一点「喷射」的气流感
    hiss = _bandpass(rng.standard_normal(n), 2500.0, 7000.0) * (0.6 + 0.4 * _smooth_noise(rng, n, 5.0))
    return rumble * 1.0 + churn * 0.55 + hiss * 0.18 + _crackles(rng, n, 14.0) * 0.35


def zhurong_ignite(rng: np.random.Generator) -> np.ndarray:
    """「轰」：低频下滑的闷响 + 往上卷的风声，前 30 毫秒最响，之后让位给循环火声。"""
    t = _t(0.55)
    freq = 110.0 * np.exp(-t / 0.08) + 48.0
    thump = np.sin(2 * np.pi * np.cumsum(freq) / SAMPLE_RATE) * np.exp(-t / 0.12) * np.clip(t / 0.006, 0, 1)
    sweep = 300.0 + 2600.0 * np.clip(t / 0.12, 0, 1)
    whoosh = _one_pole_lowpass(rng.standard_normal(t.size), sweep)
    whoosh = _highpass(whoosh, 120.0) * np.clip(t / 0.03, 0, 1) * np.exp(-np.clip(t - 0.08, 0, None) / 0.16)
    body = _roar_body(rng, t.size) * np.clip((t - 0.05) / 0.2, 0, 1) * np.exp(-np.clip(t - 0.3, 0, None) / 0.12)
    return _normalize(thump * 0.9 + whoosh * 0.8 + body * 0.35)


def zhurong_roar_loop(rng: np.random.Generator) -> np.ndarray:
    """2 秒无缝循环：多合成 0.25 秒，把尾巴按等功率曲线叠回开头，首尾的电平与相位都连得上。"""
    length = int(2.0 * SAMPLE_RATE)
    fade = int(0.25 * SAMPLE_RATE)
    raw = _roar_body(rng, length + fade)
    head = raw[:fade]
    tail = raw[length:length + fade]
    w = np.linspace(0.0, np.pi / 2, fade)
    loop = raw[:length].copy()
    loop[:fade] = head * np.sin(w) + tail * np.cos(w)
    return _normalize(loop, PEAK * 0.85)


def zhurong_tail(rng: np.random.Generator) -> np.ndarray:
    """松手：火声低通往下收，跟两声「噗」的余火。"""
    t = _t(0.7)
    cutoff = 2400.0 * np.exp(-t / 0.18) + 180.0
    body = _one_pole_lowpass(_roar_body(rng, t.size), cutoff) * np.exp(-t / 0.2)
    puffs = np.zeros_like(t)
    for start, amp in ((0.16, 0.8), (0.33, 0.5)):
        idx = int(start * SAMPLE_RATE)
        seg = t[: t.size - idx]
        puff = _bandpass(rng.standard_normal(seg.size), 150.0, 900.0) * np.exp(-seg / 0.04) * np.clip(seg / 0.004, 0, 1)
        puffs[idx:] += puff * amp
    return _normalize(body * 1.0 + puffs * 0.9 + _crackles(rng, t.size, 10.0) * np.exp(-t / 0.3) * 0.3)


GENERATORS = {
    "zhurong_ignite.wav": zhurong_ignite,
    "zhurong_roar_loop.wav": zhurong_roar_loop,
    "zhurong_tail.wav": zhurong_tail,
}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--check", action="store_true", help="只检查产物是否齐全")
    args = parser.parse_args()

    if args.check:
        missing = [name for name in FILES if not os.path.isfile(os.path.join(OUT_DIR, name))]
        if missing:
            print("gen_zhurong_sfx: MISSING " + ", ".join(missing))
            return 1
        print("gen_zhurong_sfx: OK (" + OUT_DIR + ")")
        return 0

    rng = np.random.default_rng(20261127)
    for name, gen in GENERATORS.items():
        samples = gen(rng)
        path = os.path.join(OUT_DIR, name)
        _write_wav(path, samples)
        print("wrote %s (%.2fs, peak %.2f)" % (path, samples.size / SAMPLE_RATE, float(np.max(np.abs(samples)))))
    return 0


if __name__ == "__main__":
    sys.exit(main())
