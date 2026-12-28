#!/usr/bin/env python3
"""望月川待替换音效。已转成录音的在 gen_map_sfx.py。固定逐文件种子，纯计算合成，单声道 32 kHz / PCM16。

python tools/gen_moonwatch_sfx.py [--check] [--only 文件名] [--report]
--list 可在生成前导出标注用途、时序和来源的清单。
"""

import argparse
import hashlib
import json
import math
import wave
from pathlib import Path

import numpy as np
from scipy import signal

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets/Sounds/Moonwatch"
WORK = ROOT / "Build/MoonwatchMusic/sfx"
RATE = 32000
TAU = math.tau

# 顺序就是接线清单。循环均以 _loop 结尾。电平为设计参考值，成品受峰值上限约束。
GROUPS = {
    "坝区 · 环境、提示、装备": [
        ("dam_hum_loop", 12, -36, "扩充 §10", "坝体低频嗡声，限坝边 40 m 内"),
        ("reed_flock", 3.6, -24, "扩充 §10", "踏芦苇惊起水鸟，拍翅后散开"),
        ("rollcall", 2.9, -22, "扩充 §2.1、§10", "报数喇叭先响双音，再进含混号召。洞内泄洪广播可复用"),
        ("radio_reply", 1.2, -25, "扩充 §2.1、W 招牌", "岗哨应声、替岗确认。西区追迹 30 秒后对讲机叫援也用这一条"),
        ("siren_random", 45, -21, "扩充 §10 · FX-03", "随机泄洪长笛，红灯转动全程。尾 10 秒改急促双拍"),
        ("siren_manual", 20, -21, "扩充 §10 · FX-03", "手动泄洪长笛，短起音，尾 10 秒同样催促"),
        ("blade_charge_loop", .8, -26, "扩充 §5.1、§10 · FX-08", "闸刀蓄电，按住每 0.8 秒一轮，松手即收"),
        ("blade_arc", 2.8, -21, "扩充 §10 · FX-08", "闸刀砸地电弧，冲击 0.03 秒，火星渐疏"),
        ("arc_jump", .86, -24, "扩充 §5.1 · FX-08", "跳电 0.03 秒，0.26 秒后残电 0.6 秒，湿身共用"),
    ],
    "坝区 · 大场面与厂房": [
        ("moon_roll_loop", 4, -24, "定稿 爆点 · FX-04", "落地后竹篾壳滚动，跟随球心至入水"),
        ("siege", 6.4, -21, "定稿 内层地图 · FX-12", "窗缝出现光束时，厂外警铃与包围喊话"),
    ],
    "西 · 水泥厂与地下输料廊道": [
        ("ash_step", .43, -27, "W 招牌 · FX-25", "踩灰单步，跟脚共用。已有脚步时仅作细砂层"),
        ("guard_call", 1.4, -23, "W 招牌、SW 敌人、S 招牌与头目", "发现新脚印、了望员示警、集市警告、清场喝声，复用无词呼声"),
        ("kiln_loop", 12, -33, "W 画面与声音", "回转窑低频轮转，半血抬高转动层"),
        ("ash_wind_loop", 12, -35, "W 画面与声音、爆点", "灰地沙沙风，60 秒灰幕可轻抬一层"),
        ("kiln_fire_loop", 8, -28, "W 画面与声音、头目 · FX-19b", "开窑后窑火轰声和炉渣"),
    ],
    "西南 · 林场与树上栈道": [
        ("herd", 5, -23, "SW 画面与声音、定稿 兽群过坝", "冲栏群蹄由近至远，过坝也可用"),
        ("beast", 2.15, -26, "SW 画面与声音、定稿 兽群过坝", "林场兽吼，入栏或过坝时点放"),
        ("forest_birds", 4.8, -30, "SW 画面与声音、爆点", "林鸟短鸣，开栏时叠芦苇惊鸟的拍翅"),
        ("bandsaw_loop", 6, -28, "SW 地标与楼、画面与声音", "锯木厂大棚带锯空转"),
        ("lamp_fire", 6, -25, "SW 头目", "套索煤油灯落地破裂后燃 6 秒"),
    ],
    "南 · 赶场老街与人防地道": [
        ("cracker_fuse", 3, -23, "S 爆点 · FX-15", "千响挂鞭引信爬升 3 秒"),
        ("crackers", 30, -16, "S 爆点 · FX-15", "引信结束即连响 30 秒，四段递进，覆盖整次事件"),
        ("stage_opera", 14, -18, "S 头目、NPC 与支线·赶大集", "清场和赶大集戏台唱段，近处锣鼓和无词拖腔，限场内触发一次"),
        ("air_drill", 40, -16, "S 副图、总纲 八", "人防地道广播室 40 秒防空演习，号音、含混扩音和解除提示"),
        ("market_loop", 18, -35, "S 画面与声音", "集市人群低声与远处叫卖，低于脚步，夜里降低"),
        ("dog", 2.6, -28, "S 画面与声音", "夜里远犬间歇吠叫"),
    ],
    "东南 · 游客中心、坝史馆与地下库房": [
        ("model_intro", 3, -21, "SE 爆点 · FX-16", "沙盘预警，喇叭先滋响再放开头短乐"),
        ("model_tour", 40, -18, "SE 爆点 · FX-16", "接短乐播放 40 秒大声讲解，无词扩音，随演示停止"),
        ("auto_guide_loop", 19, -34, "SE 画面与声音", "大厅自动讲解循环，音色较远，无开头短乐"),
        ("aircon_loop", 10, -36, "SE 画面与声音", "展厅空调送风与风扇"),
        ("megaphone", 1.65, -21, "SE 头目 · FX-22a", "举喇叭反馈啸叫 0.8 秒后喊出，后段 0.85 秒"),
        ("locator", 2.5, -22, "SE 头目", "金喇叭登场和黑馆报位置，断电另触发 blackout"),
        ("guide_horn", .6, -23, "SE 头目 · FX-27b", "玩家讲解喇叭短喊 0.02 秒"),
        ("coach_horn", 3.8, -20, "SE 头目", "发动同时大巴喇叭长鸣"),
    ],
    "东 · 测月站与地下观测室": [
        ("laser", 7.5, -24, "E 爆点 · FX-17", "电机嗡鸣加速预警 1.5 秒，机械扫光 6 秒"),
        ("laser_flash", .7, -26, "E 爆点 · FX-17", "扫到时 0.02 秒闪鸣，眩光维持期不重复"),
        ("dish_loop", 10, -34, "E 画面与声音", "天线旋转嗡声，转轴轻颤"),
        ("current_loop", 8, -36, "E 画面与声音", "站内电流底噪与接点杂音"),
        ("wall_wind_loop", 14, -35, "E 画面与声音", "墙头过风和间歇风哨"),
        ("range_tube_loop", 12, -36, "E 画面与声音、副图", "测距筒低频，观测室向下逐层收其余环境层"),
        ("station_radio", 1.2, -23, "E 头目 · B-11", "信号员每 45 秒广播报点，先发三音"),
        ("mark", 1.5, -27, "E 头目 · FX-23a", "绿点预警，末 0.3 秒收紧"),
        ("flare", 1.55, -22, "E 头目、定稿 另一支行动队 · FX-23b", "望舒照明弹飞行，行动队绿色信号弹升空复用。按出手帧触发"),
        ("flare_burn", 12, -27, "E 头目 · FX-23b", "望舒照明弹落地 0.02 秒燃起，持续 12 秒。绿色信号弹不用"),
    ],
    "田里、井边和土地庙": [
        ("leaves", .7, -30, "田野内容 2026-12-22 · 藏身与采摘", "拨开玉米、茶垄或芦苇，每走 1.5 m 一声，摘东西时共用"),
    ],
    "坝顶溜索与地下摄影棚": [
        ("studio_fan_loop", 12, -35, "定稿 副图·片场地下摄影棚、交接稿", "内景棚老通风机轴承低鸣"),
    ],
}

CUES = {f"sfx_mw_{name}.wav": (name, duration, level)
        for group in GROUPS.values() for name, duration, level, *_ in group}


def catalog(results=None):
    print("## 音效接线表\n")
    print(f"共 {len(CUES)} 个文件，均在 `Assets/Sounds/Moonwatch/`。表内时刻从各音效触发计，单位为秒。"
          "后缀 `_loop` 的文件整段循环，离开声源或动作中断时短淡出。其余单次触发。"
          "半径、随距离衰减、遮蔽脚步和 AI 反应由阶段 6 控制，不能由单声道文件保证。\n")
    print("原稿相对 `docs/design/moonwatch-dam/`。定稿指 `README.md`，扩充指 `内容扩充-2026-12-11.md`，"
          "总纲指 `zones/README.md`。W、SW、S、SE、E 依次对应 `zones/W.md`、`zones/SW.md`、"
          "`zones/S.md`、`zones/SE.md`、`zones/E.md`。交接稿指 `docs/prompts/望月川音乐与音效提示词.md`。"
          "FX 编号见 `外包-特效需求.md`、`外包-特效需求-外区.md`，细拍参照 `ArtSource/Moonwatch/FX/README.md`。"
          "A、B 编号见 `外包-骨骼动画需求.md`、`外包-骨骼动画需求-外区.md`。\n")
    for group, cues in GROUPS.items():
        print(f"### {group}\n")
        print("| 文件名 | 秒 | LUFS-I | 用途与触发 | 原稿与章节 |")
        print("| --- | ---: | ---: | --- | --- |")
        for key, duration, _, source, detail in cues:
            name = f"sfx_mw_{key}.wav"
            level = f"{results[name]['lufs']:.1f}" if results else "待测"
            print(f"| `{name}` | {duration:g} | {level} | {detail} | {source} |")
        print()



def frames(seconds):
    return int(round(seconds * RATE))


def curve(t, points):
    """以片段的局部时间拉伸折线包络。"""
    if np.ndim(points) == 0:
        return points
    return np.interp(t, np.linspace(0, t[-1], len(points)), points)


def band(x, low, high, order=2):
    return signal.sosfilt(signal.butter(order, (low, high), btype="bandpass", fs=RATE, output="sos"), x)


def oscillate(t, hz, harmonics, vibrato=0):
    freq = curve(t, hz)
    if vibrato:
        freq = freq * (1 + vibrato * np.sin(TAU * 5.8 * t))
    phase = TAU * freq * t if np.ndim(freq) == 0 else np.cumsum(freq) * (TAU / RATE)
    return sum(level * np.sin(phase * k) for k, level in enumerate(harmonics, 1) if level)


def envelope(t, attack, release, decay):
    return (np.minimum(1, t / attack) * np.minimum(1, (t[-1] - t) / release)
            * np.exp(-decay * t))


class Sound:
    """所有片段以秒定位。循环多生成一小段，用等功率交叉衔接底噪，保留机械拍点。"""

    def __init__(self, key, seconds):
        self.seconds = seconds
        self.extra = min(.21, seconds * .14) if key.endswith("_loop") else 0
        self.length = seconds + self.extra
        self.t = np.arange(frames(self.length)) / RATE
        self.x = np.zeros_like(self.t)
        self.rng = np.random.default_rng(int.from_bytes(hashlib.sha256(key.encode()).digest()[:8], "little"))
        self.r = self.rng.uniform

    def add(self, at, data):
        i = frames(at)
        if i < self.x.size:
            self.x[i:i + len(data)] += data[:len(self.x) - i]

    def tone(self, at, duration, hz, level, harmonics=(1,), attack=.003, release=.02, decay=0,
             vibrato=0, pulse=0):
        t = self.t[:frames(duration)]
        v = oscillate(t, hz, harmonics, vibrato)
        if pulse:
            v *= .74 + .26 * np.cos(TAU * pulse * t)
        self.add(at, v * envelope(t, attack, release, decay) * curve(t, level))

    def noise(self, at, duration, lo, hi, level, attack=.003, release=.04, decay=0, pulse=0):
        t = self.t[:frames(duration)]
        v = band(self.rng.standard_normal(len(t)), lo, hi)
        v /= max(1.e-5, np.std(v))
        if pulse:
            v *= .68 + .32 * np.cos(TAU * pulse * t)
        self.add(at, v * envelope(t, attack, release, decay) * curve(t, level))

    def bed(self, lo, hi, level, shifts=6, pulse=0):
        self.noise(0, self.length, lo, hi, self.r(.55, 1, shifts) * level, pulse=pulse)

    def motor(self, hz, level, pulse, wobble=.006):
        pitches = self.r(1 - wobble, 1 + wobble, max(4, round(self.length * 3))) * hz
        self.tone(0, self.length, pitches, level, (1, .5, .28, .06, .13), pulse=pulse)
        self.bed(hz * .85, hz * 1.4, level * .28, pulse=pulse)
        self.bed(hz * 5, hz * 10, level * .08, pulse=pulse)

    def ring(self, at, hz, decay, level, ratios=(1, 2.04, 2.72, 4.31, 5.69), bend=1):
        # 非整数模态，越高的分音消失越早。
        for i, ratio in enumerate(ratios):
            f = hz * ratio
            if max(1, bend) * f < 14500:
                pitch = [f, f * bend, f * bend] if bend != 1 else f
                self.tone(at, min(6 / decay, self.length), pitch, level / (1 + .79 * i),
                          attack=.0015, decay=decay * (1 + .29 * i))

    def hit(self, at, hz, level=1, decay=14, bright=2200):
        # 接触的短促宽频前沿，随后低频结构振动。
        self.noise(at, .105, 280, bright, level * .46, .0006, .005, 61)
        self.tone(at, .18, [hz * 2.2, hz, hz * .86, hz * .84], level, (1, .23),
                  .001, .042, decay)
        self.noise(at, min(.92, 5 / decay), hz * .74, hz * 2.4, level * .52, .002, .03, decay)

    def grit(self, at, duration, count, hz, level, material="dust", fade=.8):
        """碎屑、滴水或散落金属，各粒按单独速度振铃。"""
        for p in np.sort(self.rng.random(count)):
            start = at + p * duration
            f = self.r(.68, 1.45) * hz
            gain = level * self.r(.33, 1) * (1 - p * fade)
            if material == "metal":
                self.ring(start, f, self.r(15, 38), gain, (1, 1.56, 3.8))
            elif material == "water":
                self.tone(start, .099, [f * .7, f, f * 1.38], gain, (1, .16), decay=49)
            elif material == "wood":
                self.hit(start, f, gain, 36, 3200)
            else:
                self.noise(start, self.r(.014, .048), f * .4, min(f * 2.1, 14000), gain,
                           .0006, .003, self.r(40, 120))

    def water(self, at, duration, gain, depth):
        self.noise(at, duration, depth, depth * 5, gain, .045, .22)
        self.noise(at, duration, depth * 4, depth * 18, gain * .6, .09, .18, pulse=4.7)
        self.grit(at, duration, round(26 * duration), 760 + depth * 2, gain * 1.1, "water", .13)

    def distant(self, taps=((.048, .21), (.089, .13), (.155, .075))):
        dry = band(self.x, 120, 3150)
        for delay, level in taps:
            self.add(delay, dry * level)

    def murmur(self, at, duration, level, base=132):
        # 无音素、无文本。缓变的脉冲列经过三个游移的共振区，只保留说话般的疏密和高低。
        now = at
        while now < at + duration - .07:
            d = min(self.r(.11, .33), at + duration - now)
            t = self.t[:frames(d)]
            f = self.r(.74, 1.30) * base
            src = oscillate(t, [f, f * self.r(.9, 1.4), .88 * f],
                            (1, .95, .9, .85, .78, .7, .64, .6, .5, .44, .32, .29, .24, .2, .17))
            src += self.rng.standard_normal(len(t)) * .21
            body = sum(band(src, center * .79, center * 1.26) * g for center, g in
                       ((self.r(340, 690), .60), (self.r(810, 1530), .85), (2320, .41)))
            self.add(now, np.tanh(body) * envelope(t, .025, .06, .4) * level * self.r(.45, 1))
            now += d + self.r(-.026, .046)

    def pa(self):
        # 扩音器窄频、振膜过载、底噪与两面墙的反射。
        self.bed(1000, 4900, .042)
        self.bed(165, 210, .023)
        self.x = band(np.tanh(self.x * 2.6), 330, 3230, 3)
        self.distant()

    def finish(self, level):
        n = frames(self.seconds)
        out = signal.sosfilt(signal.butter(2, 36, btype="highpass", fs=RATE, output="sos"), self.x)
        if self.extra:
            m = len(out) - n
            w = np.linspace(0, np.pi * .5, m)
            out[:m] = np.sin(w) * out[:m] + np.cos(w) * out[n:]
            out = out[:n]
        else:
            out[:24] *= np.linspace(0, 1, 24)
            out[-448:] *= np.linspace(1, 0, 448)
        # 以 K 加权近似综合响度设增益，软压住脉冲峰值，实际 LUFS 另由 FFmpeg 复测。
        peak = .45
        out *= 10 ** ((level - integrated(out)) / 20)
        if np.max(np.abs(out)) > peak:
            out = peak * np.tanh(out / peak)
        if self.extra:
            # 仅在首毫秒附近择相邻过零点，优先保持拍点；必要时向后找低频过零。
            near_zero = np.flatnonzero(np.abs(out) < 44 / 32767)
            nearby = near_zero[near_zero < frames(.018)]
            if not len(nearby):
                nearby = near_zero[:1]
            cost = np.abs(out[nearby]) + np.abs(out[nearby - 1]) + nearby * .000002
            out = np.roll(out, -int(nearby[cost.argmin()]))
        return np.rint(out * 32767).astype("<i2")


def integrated(x):
    # BS.1770 预滤波与 RLB，400 ms 帧，75% 重叠。短提示尾部补零到一帧。
    k = np.tan(np.pi * 1681.974450955533 / RATE)
    a = k / .7071752369554196
    v = 10 ** (3.999843853973347 / 20)
    b = v ** .4996667741545416
    y = signal.lfilter([v + b*a + k*k, 2*(k*k - v), v - b*a + k*k],
                       [1 + a + k*k, 2*(k*k - 1), 1 - a + k*k], x)
    k = np.tan(np.pi * 38.13547087602444 / RATE)
    a = k / .5003270373238773
    y = signal.lfilter([1, -2, 1], [1, 2*(k*k - 1)/(1 + a + k*k),
                                    (1 - a + k*k)/(1 + a + k*k)], y)
    size = frames(.4)
    y = np.pad(y, (0, max(0, size - len(y))))
    blocks = np.lib.stride_tricks.sliding_window_view(y * y, size)[::size // 4]
    energy = blocks.mean(axis=1)
    audible = energy[energy > 10 ** ((-70 + .691) / 10)]
    if not len(audible):
        raise ValueError("静音")
    return 10 * np.log10(audible[audible > .1 * audible.mean()].mean()) - .691



def public_address(k, s):
    if k == "rollcall":
        s.hit(.01, 264, .33)
        for t, hz in ((.11, 554), (.42, 830)):
            s.tone(t, .28, hz, .44, (1, .27), .01, .06)
        s.murmur(.82, 1.82, .96)
    elif k in ("radio_reply", "station_radio"):
        tones = [650, 1090, 880] if k == "station_radio" else [1260]
        for i, hz in enumerate(tones):
            s.tone(.02 + .084 * i, .065, hz, .34)
        s.murmur(.27, .79, .94, 143 if len(tones) > 1 else 108)
        s.noise(1.05, .11, 450, 4200, .31, decay=16)
    elif k == "siege":
        for i in range(18):
            s.ring(.022 + i * .106, 847 + i % 2 * 57, 6, .32)
        s.murmur(1.4, 2.05, .93, 144)
        s.murmur(3.75, 2.4, .9, 151)
    elif k == "model_intro":
        s.noise(.01, .48, 560, 7400, [.72, .16, .28, .01], pulse=34)
        # 沙盘的原创短乐，和厅堂内的 M2 独立。
        for i, hz in enumerate((391.99, 523.25, 659.25, 783.99, 587.33, 659.25, 523.25)):
            duration = .55 if i == 6 else .306
            t = .41 + .3125 * i
            s.tone(t, duration, [hz * .99, hz, hz], .32, (1, .62, .35, .2), .028, .076, 1.1)
            s.ring(t, hz * 2, 7, .21)
            if i % 2 == 0:
                s.tone(t, .43, 130.81 if i != 4 else 196, .32, (1, .6, .4), .02, .12)
    elif k in ("model_tour", "auto_guide_loop"):
        now = .16
        while now < s.seconds - .9:
            span = min(s.r(1.45, 3.7), s.seconds - now - .18)
            s.murmur(now, span, 1.05, 175 if k == "model_tour" else 136)
            now += span + s.r(.13, .56)
        if k == "model_tour":
            for t in (7.8, 17.47, 31.3):
                s.ring(t, 658, 4, .47)
                s.ring(t + .28, 834, 5, .37)
        else:
            s.distant(((.042, .48), (.12, .3), (.228, .12)))
    elif k == "air_drill":
        s.noise(.006, .57, 220, 5900, .56, decay=7)
        for i in range(4):
            s.tone(.16 + i * .36, .245, 788 if i < 3 else 1052, .46, (1, .35), release=.05)
        for at, span in [(1.74, 3.6), (6, 2.3), (12.5, 4), (17.4, 2.5),
                         (23.6, 3.6), (27.7, 1.9), (33.4, 3.35), (37.3, 1.7)]:
            s.murmur(at, span, 1.15, 118)
        for t in [4.7, 9.1, 15.6, 20, 24.4]:
            s.tone(t, 4.2, [290, 524, 563, 530, 279], [.2, .54, .33],
                   (1, .42, .24, .11), .37, .86, pulse=12)
        s.tone(29.84, 4.1, [441, 466, 466, 466, 435], .43, (1, .67, .27), .44, .6)
        s.tone(39.18, .43, 657, .45, release=.11)
        s.noise(39.72, .17, 220, 5900, .42, decay=9)
        s.distant(((.072, .37), (.148, .26), (.285, .15)))
    elif k == "stage_opera":
        # 戏台扩音机的锣鼓、梆和拖腔，安排短句换气。
        for t, length, f in ((.77, 2.1, [370, 439, 495, 443]), (3.25, 2.75, [554, 493, 371, 329]),
                             (6.83, 1.68, [330, 441, 494]), (9, 3.5, [495, 665, 556, 441, 370])):
            s.tone(t, length, f, .45, (1, .74, .42, .31, .13, .17), .07, .26, vibrato=.022)
        for i in range(5):
            t = .01 + i * 2.625
            s.ring(t, 289 + 16 * (i % 2), 2, .6, (1, 1.59, 1.88, 2.43, 3.78), .86)
            for beat in (0, .47, .65, 1.23, 1.6, 2.04, 2.31):
                s.hit(t + beat, 209 if beat < .6 else 778, .58, 28, 4600)
            s.noise(t + 1.26, .41, 1400, 7700, .31, decay=5)
    elif k == "megaphone":
        s.hit(.02, 402, .42)
        s.tone(.08, .76, [1250, 1670, 1654, 2190], [.05, .13, .36, .3], (1, .22), vibrato=.014)
        s.noise(.8, .56, 232, 2900, .79, decay=8)
        s.murmur(.8, .8, 1.6, 185)
    elif k == "guide_horn":
        s.tone(.02, .33, [1770, 1490, 1950], .5, (1, .22), decay=5)
        s.murmur(.035, .54, 1.5, 204)
    elif k == "locator":
        s.tone(.02, .4, [840, 1390], .32, (1, .24), decay=3)
        s.murmur(.22, 2.18, 1.22, 158)
    else:
        return False
    s.pa()
    return True


def dam(k, s):
    if k == "dam_hum_loop":
        s.motor(49.8, .84, .63)
        s.tone(0, s.length, 100.4, .24, (1, .2))
        s.bed(95, 420, .11)
    elif k == "reed_flock":
        for i in range(19):
            t = .02 + i * .138
            s.noise(t, .174, 290, 3800, .75 * (1 - i / 23), .04, .087)
            s.noise(t + .068, .18, 65, 290, .65 * (1 - i / 22), .04, .09)
        for t in (.25, .43, .61, 1.03, 1.84, 2.11, 2.66):
            f = s.r(560, 975)
            s.tone(t, .4, [f, 1.22 * f, .68 * f], (1 - t / 4), (1, .56, .23), .029, .15, vibrato=.033)
        s.distant()
    elif k.startswith("siren_"):
        # 双喇叭有拍频，最后十秒改成更靠近的短呼。
        t = s.t
        cycle = 4 if k == "siren_random" else 2.5
        phase = np.where(t < s.seconds - 10, t / cycle, (t - s.seconds + 10) / 1.25)
        pitch = 409 + 164 * np.sin(np.pi * phase) ** 2 + 3 * np.sin(TAU * 5.9 * t)
        gain = envelope(t, .48 if cycle == 4 else .2, .84, 0)
        gain *= .76 - .24 * np.cos(TAU * phase)
        for ratio, amp in ((1, 1), (.992, .51)):
            p = np.cumsum(pitch) * TAU * ratio / RATE
            s.x += gain * amp * (np.sin(p) + .47 * np.sin(2 * p) + .29 * np.sin(3 * p))
        s.bed(220, 740, .07)
        s.distant(((.07, .16), (.183, .099), (.392, .06)))
    elif k == "lamp_fire":
        s.hit(.02, 216, .9, 29, 8400)
        s.grit(.02, .3, 34, 3730, .34, "metal")
        s.grit(.23, .83, 48, 2210, .31, "metal")
        s.noise(.02, .34, 650, 9100, .51, decay=12)
        s.noise(.13, 5.84, 74, 480, [.98, .34, .45, .38, .2], .24, .55, pulse=5.52)
        s.grit(.14, 5.78, 214, 2530, .51)
    elif k in ("blade_charge_loop", "blade_arc", "arc_jump"):
        if k == "blade_charge_loop":
            s.motor(99, .61, 5)
            s.tone(.07, .73, [366, 531, 926], [.12, .7], (1, .44, .3), .05, .13, pulse=17)
            s.grit(.01, .77, 37, 3913, .68, fade=.05)
        else:
            s.hit(.03, 73 if k == "blade_arc" else 207, 1.65, 9, 6080)
            s.tone(.03, .31, [888, 264, 119], .71, (1, .7, .37, .32), decay=8, pulse=53)
            s.noise(.03, .36, 539, 8200, 1.19, decay=14, pulse=87)
            s.grit(.043, s.seconds * .91, 108 if k == "blade_arc" else 62, 3519, .72)
            s.distant()
    else:
        return False
    return True



def plant(k, s):
    if k == "moon_roll_loop":
        s.bed(53, 246, .77, 12, 2)
        s.bed(328, 1367, .31, 22)
        s.grit(.013, s.length, 74, 337, .66, "wood", 0)
        for at in (.36, 1.36, 2.36, 3.36):
            s.hit(at, 93, .84, 8, 980)
    else:
        return False
    return True


def west(k, s):
    if k in ("ash_step", "ash_wind_loop"):
        if k == "ash_wind_loop":
            s.bed(324, 1470, .46, 13)
            s.bed(1520, 6760, .24, 16)
            s.grit(0, s.length, 312, 3700, .37, fade=0)
        else:
            s.hit(.012, 127, .51, 31, 1640)
            s.noise(.027, .33, 846, 3932, [.22, .53, .19], .06, .18)
            s.grit(.031, .33, 19, 3341, .22)
    elif k == "guard_call":
        s.murmur(.01, 1.12, .93, 162)
        s.distant(((.078, .35), (.23, .15)))
    elif k == "kiln_loop":
        s.motor(61, .93, .5)
        for t in np.arange(.38, 12, 2):
            s.noise(t, .7, 72, 373, .49, .2, .41)
            s.ring(t + .1, s.r(152, 170), 5, .2)
    elif k == "kiln_fire_loop":
        s.bed(49, 256, .8, 13, 4.3)
        s.bed(201, 1802, .41, 42)
        s.grit(0, s.length, 118, 1300, .74, fade=0)
    elif k == "cracker_fuse":
        s.noise(0, s.seconds, 1464, 8150, [.17, .22, .52], .04, .022, pulse=22)
        s.grit(.005, s.seconds, round(s.seconds * 94), 3714, .78, fade=.06)
        s.noise(.12, 2.85, 730, 1770, [.04, .32], .12, .04, pulse=14)
    else:
        return False
    return True



def forest(k, s):
    if k == "herd":
        for animal in range(6):
            for step in range(9):
                at = animal * .13 + step * .438 + s.r(.001, .054)
                for tap in (0, .083, .203):
                    s.hit(at + tap, s.r(86, 230), .98 - .16 * at, 31, 1650)
        s.noise(.19, 4.6, 142, 1037, .22, .56, 1.94, pulse=8.24)
    elif k in ("beast", "dog"):
        times = (.01,) if k == "beast" else (.013, .4, 1.39)
        for at in times:
            f, d = (93, 1.75) if k == "beast" else (s.r(262, 331), .285)
            s.tone(at, d, [f * .9, f * 1.62, f, f * .68], 1, (1, .82, .65, .48, .37, .39, .25),
                   d * .09, d * .43, vibrato=.057, pulse=23)
            s.noise(at, d, f * 2, f * 7, .52, d * .1, d * .43, pulse=27)
        s.x = np.tanh(s.x * 1.41)
        s.distant(((.114, .39), (.222, .21), (.386, .11)))
    elif k == "forest_birds":
        for at in (.021, .22, .44, 1.37, 1.62, 2.21, 2.43, 2.66, 3.5, 3.91, 4.12):
            f = s.r(1566, 2860)
            s.tone(at, s.r(.12, .33), [f, f * 1.43, f * .71, f * .99], s.r(.5, 1),
                   (1, .13), .021, .08, vibrato=.061)
        s.distant()
    elif k == "bandsaw_loop":
        s.motor(166, .72, 2.5)
        s.bed(741, 4220, .25, 22, 39)
        s.tone(0, s.length, s.r(821, 829, 25), .42, (1, .24), pulse=6)
        for at in np.arange(.32, 6, .75):
            s.noise(at, .08, 650, 2675, .37, decay=30)
    else:
        return False
    return True


def country(k, s):
    if k == "leaves":
        for at in (.004, .13, .29, .41):
            s.noise(at, s.r(.16, .26), 1650, 7600, s.r(.5, .9), .03, .09, pulse=s.r(19, 34))
        s.noise(.02, .6, 480, 1900, .22, .08, .3)
        s.grit(.03, .5, 13, 3900, .42)
    else:
        return False
    return True


def town(k, s):
    if k == "crackers":
        # 一千个独立爆点。间距逐段压紧，带巷道短反射和远处低响。
        for part, count in enumerate((191, 224, 267, 318)):
            gaps = s.rng.gamma(2.31, 1, count)
            times = np.r_[0., np.cumsum(gaps[:-1])] / gaps.sum() * 7.42
            for i, t in enumerate(times + 7.5 * part):
                level = 1.33 if i % 19 == 0 else s.r(.46, 1)
                s.noise(t, .04, s.r(330, 1400), 7170, level, .0004, .008, s.r(92, 189))
                s.tone(t, .055, s.r(216, 557), level, (1, .41), .0006, .011, 84)
                if i % 5 == 0:
                    s.noise(t, .12, 92, 445, .59, decay=23)
        s.distant(((.033, .42), (.072, .35), (.112, .23), (.21, .17)))
    elif k == "market_loop":
        s.bed(160, 730, .37, 22)
        for layer in range(6):
            t = s.r(0, .6)
            while t < s.seconds:
                d = s.r(.48, 1.84)
                s.murmur(t, d, .45, s.r(93, 205))
                t += d + s.r(.31, 1.42)
        for t in (1.4, 6.2, 10.7, 15.3):
            s.murmur(t, 1.32, 1.09, 214)
        s.x = band(s.x, 147, 1650, 3)
    elif k == "coach_horn":
        for hz in (174, 221, 262):
            s.tone(.025, 3.36, [hz * .957, hz, hz, hz * .995, hz], .65,
                   (1, .67, .55, .39, .31, .21, .16, .15), .057, .176, pulse=8)
        s.distant(((.14, .25), (.298, .12)))
    else:
        return False
    return True



def east_and_studio(k, s):
    if k == "laser":
        s.tone(.01, 1.49, [61, 129, 331], [.18, .78], (1, .6, .28), .16, .08, pulse=12)
        s.hit(1.5, 163, 1.11)
        s.tone(1.5, 6, [331, 344, 358, 336, 327, 286, 114], .72, (1, .51, .17), .03, .32, pulse=23)
        s.noise(1.5, 6, 119, 912, [.23, .31, .48, .17], .08, .45)
        s.hit(7.29, 132, .65)
    elif k == "laser_flash":
        s.noise(.02, .47, 590, 5040, .46, decay=9)
        s.tone(.02, .67, [1689, 1260, 1117], .41, (1, .13), decay=5.4)
    elif k in ("dish_loop", "studio_fan_loop", "aircon_loop", "range_tube_loop", "current_loop"):
        speed, pulse, band_lo, band_hi, air = {
            "dish_loop": (112, 1.3, 324, 819, .17),
            "studio_fan_loop": (57, 4.25, 98, 312, .44),
            "aircon_loop": (83, 19, 270, 1570, .74),
            "range_tube_loop": (47, .35, 55, 149, .24),
            "current_loop": (100, 2.1, 349, 2120, .31),
        }[k]
        s.motor(speed, .76, pulse)
        s.bed(band_lo, band_hi, air, 15)
        if k == "range_tube_loop":
            s.tone(0, s.length, 94.6, .37)
        elif k == "studio_fan_loop":
            for t in np.arange(.24, s.length - .06, .71):
                s.noise(t, .19, 221, 673, .28, .037, .12)
        elif k == "dish_loop":
            s.tone(0, s.length, [221, 236, 229, 221], .31, pulse=5)
        elif k == "current_loop":
            s.grit(0, s.length, 153, 2136, .42, fade=0)
    elif k == "wall_wind_loop":
        s.bed(84, 370, .64, 13)
        s.bed(512, 2100, .23, 17)
        for at in (.43, 5.3, 9.2):
            s.tone(at, 3.17, s.r(417, 532, 12), .31, (1, .13), 1.14, 1.29)
    elif k == "mark":
        s.tone(0, 1.48, [440, 463, 494, 519, 628, 841], [.21, .38, .76], (1, .18), .23, .054)
        for at in (1.2, 1.32, 1.41):
            s.hit(at, 487, .61, 48)
    elif k == "flare":
        s.hit(.013, 112, 1, 13, 3660)
        s.noise(.019, 1.49, 378, 5130, [.62, .31, .17, .05], release=.43)
        s.tone(.049, 1.36, [427, 991, 1541, 1341], [.86, .44, .07], (1, .34), .09, .27, vibrato=.009)
    elif k == "flare_burn":
        s.hit(.02, 216, 1.19)
        s.noise(.02, 11.98, 578, 4950, [.68, .31, .32, .31, .16], .01, .64, pulse=11)
        s.grit(.028, 11.87, 479, 3874, .63, fade=.24)
    else:
        return False
    return True


def generate(path):
    key, seconds, level = CUES[path.name]
    sound = Sound(key, seconds)
    if not any(section(key, sound) for section in (public_address, dam, plant, west, forest, country, town, east_and_studio)):
        raise KeyError(key)
    samples = sound.finish(level)
    with wave.open(str(path), "wb") as f:
        f.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        f.writeframes(samples.tobytes())


def check(path):
    key, duration, _ = CUES[path.name]
    with wave.open(str(path), "rb") as f:
        if (f.getnchannels(), f.getsampwidth(), f.getframerate(), f.getnframes()) != (1, 2, RATE, frames(duration)):
            raise ValueError(f"{key} 格式或长度不符")
        x = np.frombuffer(f.readframes(f.getnframes()), dtype="<i2").astype(np.float64)
    peak = int(np.max(np.abs(x)))
    if not 500 < peak < 15000:
        raise ValueError(f"{key} 峰值越界 {peak}")
    seam = abs(x[-1] - x[0])
    if key.endswith("_loop"):
        if seam > np.max(np.abs(np.diff(x))) or abs(x[0]) >= 50:
            raise ValueError(f"{key} 接缝异常 {x[0]}, {x[-1]}")
        if min(np.std(w) for w in np.array_split(x, round(duration * 10))) < .08 * np.std(x):
            raise ValueError(f"{key} 循环中出现低于平均电平 22 dB 的断档")
    elif x[0] or x[-1]:
        raise ValueError(f"{key} 单次端点非零")
    # EBU R128 非重叠起点固定。短事件仅在测量时补到 400 ms。
    return dict(sha256=hashlib.sha256(path.read_bytes()).hexdigest(), seconds=len(x) / RATE,
                lufs=round(float(integrated(x / 32768)), 2), peak_pcm=peak, seam_pcm=int(seam))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--list", action="store_true", help="仅列出预定文件、时序和来源")
    parser.add_argument("--check", action="store_true", help="仅回读校验现有 WAV")
    parser.add_argument("--only", choices=tuple(CUES), help="只重建选定文件，随后校验整套")
    parser.add_argument("--report", action="store_true", help="另在 Build 写核对数据与实测表")
    args = parser.parse_args()
    if len(CUES) != sum(map(len, GROUPS.values())):
        raise ValueError("文件名重复")
    if args.list:
        catalog()
        return
    if not args.check:
        OUT.mkdir(parents=True, exist_ok=True)
        for filename in CUES:
            if not args.only or args.only == filename:
                generate(OUT / filename)
    results = {filename: check(OUT / filename) for filename in CUES}
    if len(set(r["sha256"] for r in results.values())) != len(CUES):
        raise ValueError("存在重复成品")
    if args.report:
        from contextlib import redirect_stdout
        WORK.mkdir(parents=True, exist_ok=True)
        (WORK / "report.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8", newline="\n")
        with (WORK / "catalog.md").open("w", encoding="utf-8", newline="\n") as f:
            with redirect_stdout(f):
                catalog(results)
    digest = hashlib.sha256("".join(r["sha256"] for r in results.values()).encode()).hexdigest()
    print("MOONWATCH_SFX_OK", len(results), "files", digest)


if __name__ == "__main__":
    main()
