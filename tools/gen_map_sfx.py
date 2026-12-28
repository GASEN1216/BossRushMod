#!/usr/bin/env python3
"""末班编组站、潮闸镇、天空岛共用回执和望月川动作录音。48 kHz 单声道 PCM16，输出到 Assets/Sounds 各图目录。

python -I -X utf8 tools/gen_map_sfx.py --src <素材目录> [<素材目录> ...] [--only 文件名 ...]    生成
python -I -X utf8 tools/gen_map_sfx.py --check                                                    只量磁盘上的成品，不要素材

TAKES 剪单个动作。复合事件由各自独立的录音按时点进入。另有以下处理。
  STRIKES  一声一声排出来的信号：站台钟两下，押运长的两短哨、三短哨。每一声都是一次单独的敲或吹，中间留空，没有一声用两回。
  MUFFLED  隔着老远听的两段（大闸、站场电铃）：收掉一部分高频。
  LOOPS    海浪要循环：尾巴和开头叠两秒。
  RECORDED 头目和望月川多轨现场音。--recorded 只剪这一批，需按 SOURCES 目录准备原包并保留原先已交付的码头与列车录音。
           直接读取 zip 成员，不用先解压。归档、成员、仓内底本分别校验，须使用相同版本的 ffmpeg。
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
    "cc0-100-cc0-metal-and-wood-sfx": ("oga/100-cc0-metal-and-wood-sfx/100-CC0-wood-metal-SFX.zip", "be6eba63b03409ac0c77787a956b1503a7c186403d04aef9725c52644a4b7878", None),
    "cc0-100-cc0-sfx": ("oga/100-cc0-sfx/100-CC0-SFX_0.zip", "a5c135878c132f1c59cca54e60061c296cd0ac27ad031ca2c41b8cd5cab3c706", None),
    "cc0-100-cc0-sfx-2": ("oga/100-cc0-sfx-2/sfx_100_v2.zip", "0fc61b4494e2e893c0c015ced4877b3f689c7d84a48cb61daecd7ddb52db797b", None),
    "cc0-25-cc0-bang-firework-sfx": ("oga/25-cc0-bang-firework-sfx/25-CC0-bang-sfx.zip", "c0c9ecc11e2dc0d190f0cced755569858234b8528286bc83becb6314c663407f", None),
    "cc0-40-cc0-water-splash-slime-sfx": ("oga/40-cc0-water-splash-slime-sfx/water-splash-slime-sfx.zip", "7cd39abb49d4362a37ba18dc0e454c7dc1d08029d4e5b683149046bc237b2eba", None),
    "cc0-75-cc0-breaking-falling-hit-sfx": ("oga/75-cc0-breaking-falling-hit-sfx/sfx_breaking_and_falling.zip", "e6ee04d91c5f4d30cfda1260d2c9d1faf96fda36319287215fbd07bcb1a80451", None),
    "cc0-chain-winch-sounds": ("oga/chain-winch-sounds/winch.zip", "276c46982e4ea7bd1cc1b90e2bcef8b460c967788be7668b83b1a235d198368a", None),
    "cc0-swishes-sound-pack": ("oga/swishes-sound-pack/swishes.zip", "7980215241b739a787dcf26f660ce510bb237900968789395a86911619795693", None),
    "cc0-tree-creaking": ("oga/tree-creaking/tree_creak.flac", "9bab7c7f68850136c43fb91216c7c1760ac2bda22b2a31659905c559a464d422", None),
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


# 录音原件键、包内路径、成员 sha256、动作开始秒。原件键留空时用已交付的 CC0 底本，路径相对 Assets/Sounds。
RECORDINGS = {
    "@buoy_bell": (None, "Tidegate/buoy_bell.wav", "ed14863506531b23263baa247dc6313e24adfa803b357fe9934859f5adfb5191", 0.0187),
    "@cart_screech": (None, "LastShift/cart_screech.wav", "0003c9890a8ecaba522ffe40f706c559920499cbd8e90576a4c2681bcfc2478a", 0.0011),
    "@chief_whistle_long": (None, "LastShift/chief_whistle_long.wav", "1c49a74a6bebca56dfc7c7ea9e67a0bc251f1aea04b57884470532bd36644f8e", 0.0076),
    "@chief_whistle_two": (None, "LastShift/chief_whistle_two.wav", "9d7a8113fd59cc35b3f2707d03881e958ec403b7720a6ae347741a62fc3eb21a", 0.009),
    "@gate_lift": (None, "Tidegate/gate_lift.wav", "e02a08803f85b57ed436fe077aa1e0c1483407c3e931c449a5149829f1d3a44e", 0.3948),
    "@sand_hook_rake": (None, "Tidegate/sand_hook_rake.wav", "0fc168ddad72cceb0f74c6ad71c4fe0185e767bc53d4d1829d871a10a7f1fe98", 0.008),
    "@sea_waves": (None, "Tidegate/sea_waves.wav", "c2b8a27365de2ff6e7ffdca3d41b324f91fc8440e645b5bcd7800dcbca81913d", 0.6415),
    "@signal_bell": (None, "LastShift/signal_bell.wav", "f87a61140aa87affb006ba215cc094999ae862510c8f7d8d83f5b13ffaedb593", 0.0192),
    "@ticket_punch": (None, "LastShift/ticket_punch.wav", "45b66462a328590c099734b4d62f2cfaf8af9a2173d60c406c0e2cfaa5f67600", 0.3021),
    "bubble_01": ("cc0-40-cc0-water-splash-slime-sfx", "bubble_01.ogg", "1d03d72347019be889280efc6de5ca5ea439d0b24b235e6db87e5bf7583ecb2b", 0.0023),
    "bubble_02": ("cc0-40-cc0-water-splash-slime-sfx", "bubble_02.ogg", "7992a1a4637ea727b177b3edbc086ec280167d67a8fad010bb8fb58893b2e2f2", 0.0487),
    "bubble_03": ("cc0-40-cc0-water-splash-slime-sfx", "bubble_03.ogg", "6189106305ab917f1a260b66a74380ed7d6e5be0fb4f5eba3ac93aeb89d9b7ca", 0.0549),
    "cannon_01": ("cc0-25-cc0-bang-firework-sfx", "cannon_01.ogg", "e87ca0ee6b53da1f21cd9086cb75f456495871618fdfed63388bd2208a872596", 0.0627),
    "cannon_02": ("cc0-25-cc0-bang-firework-sfx", "cannon_02.ogg", "716392af61b29dabe637c2616091207f390d25357aae3d4c625df5dfea7e961d", 0.0051),
    "fx_glass_breaking_03": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_glass_breaking_03.ogg", "065edd6caeb5846fa9cddbaeacbabcdea834e7c42182ff98297f2e49f126cc25", 0.0021),
    "fx_glass_breaking_06": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_glass_breaking_06.ogg", "5dad395c21e85d0750be4b1f9c110aeba366ee5da0dadae8c307497e0a4b4c0d", 0.0002),
    "fx_glass_falling_02": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_glass_falling_02.ogg", "27d1c4f6ded6aab19ce3c573139c65ed756719d6e200ca08bd387d499e27e6e0", 0.0064),
    "fx_glass_hit_02": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_glass_hit_02.ogg", "451e56c4c581305c985ad58ca1e6b15cd7562a5ff1b2a49d66a732fec0ca9a0b", 0.0002),
    "fx_hit_07": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_hit_07.ogg", "ef0d78e6079b8e66eeded21564f076ee537b8cfa789b140cb0d9d9e10980e04c", 0.0124),
    "fx_metal_falling_04": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_metal_falling_04.ogg", "bfa1a79f6f7f6f9e811d052fa5b6989ddf272243c98673bc107552caff1ed16a", 0.0084),
    "fx_metal_hit_03": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_metal_hit_03.ogg", "9ae472059557118675f843f5a0a16eea20331d1d1ee2a60a1b4757580579f00f", 0.0304),
    "fx_rock_breaking_02": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_rock_breaking_02.ogg", "3e06b794511f693b6aaca5eee1d47491bab74d814746a68de6c8bf4eec744ccc", 0.0004),
    "fx_rock_falling_01": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_rock_falling_01.ogg", "9e58d2d3302c1bad27267cef6a2b3b47bb636f49f77d8e4b986ac81a26e80d7b", 0.0165),
    "fx_rock_falling_02": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_rock_falling_02.ogg", "c8421825c5e08e4bf4ed290232963aeffcf4e179c28d33a6714c5fb9704f799f", 0.0065),
    "fx_rock_falling_03": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_rock_falling_03.ogg", "16080f9bc90924b0e4ede52922529e30e34e72af32a505b39bdfc5ebcbb9248c", 0.0678),
    "fx_rock_falling_04": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_rock_falling_04.ogg", "a60fb182abebc50819d4794adbed365c940219307b713c3224d93b7f384635e9", 0.0122),
    "fx_rock_falling_05": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_rock_falling_05.ogg", "5ccb5d99ae33341d9f80fe760174182f0d2d98477b8340ee51d3f7de31279693", 0.0192),
    "fx_rock_falling_07": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_rock_falling_07.ogg", "66a659f0082ab3a282804a3ce5c42f096d41706fff1fa24a5328905fe41883fc", 0.0041),
    "fx_rock_falling_09": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_rock_falling_09.ogg", "3a85c1110c4c67837270ad78b8679a8afb48a1bad3ee6351ef4e360f28fa6096", 0.0073),
    "fx_wood_breaking_03": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_wood_breaking_03.ogg", "0d230f703fe558b61e93cbd4d7cc6ebb5b73e752bcdd13f5c4347c013b405ca7", 0.0181),
    "fx_wood_breaking_04": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_wood_breaking_04.ogg", "11b697d90021f7e1639bb26c61465aa9bc03838a7b605d917a638dd92ee40ce8", 0.0441),
    "fx_wood_falling_01": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_wood_falling_01.ogg", "36e5d8905268c641c3d391c10f0297b9c46ba30d3b551e24d59eafcf33643a10", 0.019),
    "fx_wood_falling_02": ("cc0-75-cc0-breaking-falling-hit-sfx", "bfh1_wood_falling_02.ogg", "8f72d144e2cd9058ee8e81ff6f27f936e5d33008b3580d6b6c02d58fa4268a59", 0.0088),
    "lock_open_01": ("cc0-100-cc0-metal-and-wood-sfx", "lock_open_01.ogg", "f37728690c9559d32527b55e25102a1acb7beafdfab7ad12e099285d13d29e01", 0.0469),
    "loop_bubbles_02": ("cc0-40-cc0-water-splash-slime-sfx", "loop_bubbles_02.ogg", "e1b572a7a0ed264313b1ed3e66c3ee9839bcc04fd0bea913ff68158208623166", 0.0001),
    "loop_bubbles_1": ("cc0-40-cc0-water-splash-slime-sfx", "loop_bubbles_1.ogg", "5ae25a9734a05f60e57a1b1db2fa9afaddf972c1a2927c1e743e720fcdaaccfe", 0.0334),
    "loop_rain": ("cc0-40-cc0-water-splash-slime-sfx", "loop_rain.ogg", "4e836ff06b7d88b97c17ec08f43c3678201bee1ec414bcb456252f784a7be4a4", 0.0001),
    "loop_water_01": ("cc0-40-cc0-water-splash-slime-sfx", "loop_water_01.ogg", "11ebdc63e0178f4de48167570e51a60a9ce968451ce60ff49a3c1faceabf1e0b", 0.0008),
    "loop_water_02": ("cc0-40-cc0-water-splash-slime-sfx", "loop_water_02.ogg", "2a39d9c6d3069e94f15b092f15bcfac7de54ca1bdc7c0b9a02b151bda6f3a29d", 0),
    "metal_close_01": ("cc0-100-cc0-metal-and-wood-sfx", "metal_close_01.ogg", "f504b912782760ff3ec25814db6c27bd2d884a94cda2a94d0ffbec921ab478b6", 0.0513),
    "metal_falling_01": ("cc0-100-cc0-metal-and-wood-sfx", "metal_falling_01.ogg", "84f68de4298918630f328087486619e4b80892f7655724f9d391af730b37cea0", 0.1027),
    "metal_falling_02": ("cc0-100-cc0-metal-and-wood-sfx", "metal_falling_02.ogg", "df317939deadccb4c1b4c83f7b18d549cb0b4d46ed996607d703f1a6122fea6f", 0.0285),
    "metal_hit_01": ("cc0-100-cc0-metal-and-wood-sfx", "metal_hit_01.ogg", "f5fd185fce454947c1d91ce6757e219c4d7c6c139d4aa9d419cd7a79c7f6df3b", 0.0182),
    "metal_hit_02": ("cc0-100-cc0-metal-and-wood-sfx", "metal_hit_02.ogg", "9074c0828727bd00834cabcaaf5b8cbff2cfad7b45676b95d86c0919e444f8b1", 0.0081),
    "metal_hit_03": ("cc0-100-cc0-metal-and-wood-sfx", "metal_hit_03.ogg", "9daf6e7e1fc1871acfb063cb25ce050faab559ee6c42fed84bf18a4067f26a4d", 0.0254),
    "metal_hit_04": ("cc0-100-cc0-metal-and-wood-sfx", "metal_hit_04.ogg", "dfc5ebc2cafcf2670f3937882c5040abe5c8855885c886023592d9a0779dde48", 0.0221),
    "metal_hit_05": ("cc0-100-cc0-metal-and-wood-sfx", "metal_hit_05.ogg", "04e4d0926afd4bcd7d451884e0a74cea7c9661f56e211aeb8a4ee07bbccf4715", 0.0186),
    "metal_open_01": ("cc0-100-cc0-metal-and-wood-sfx", "metal_open_01.ogg", "b68844e779fd0d4234bd2511d91db1c72cbf10fa9bc0bbd49f3be6bdb311eb6d", 0.062),
    "metal_sheet_02": ("cc0-100-cc0-metal-and-wood-sfx", "metal_sheet_02.ogg", "152604697b4a7e36f7b0644bb4ffc9fbb96831c2387313e9e14c732068420606", 0.0088),
    "metal_sheet_03": ("cc0-100-cc0-metal-and-wood-sfx", "metal_sheet_03.ogg", "f7938996a1271dcd4e54e0b3fcbbbaa9960ec93dcc745dd4d0dbd7d300b0a9bc", 0.014),
    "metal_sheet_04": ("cc0-100-cc0-metal-and-wood-sfx", "metal_sheet_04.ogg", "4c3a2db2940ce846d745fea57407dd8644e60dc15ecc203dee2d02713ebb2fd4", 0.0045),
    "metal_sheet_05": ("cc0-100-cc0-metal-and-wood-sfx", "metal_sheet_05.ogg", "cea32d672ee3bbc4098cdfc9c5984858071b2a8255ff2abd30e4c900822dfd7f", 0.0056),
    "metal_slam_01": ("cc0-100-cc0-metal-and-wood-sfx", "metal_slam_01.ogg", "a335ccf202578bd740f930f0648a4dcbbbce3ebb2519335be023532578f56176", 0.0426),
    "metal_spring_01": ("cc0-100-cc0-metal-and-wood-sfx", "metal_spring_01.ogg", "bc7d84bf0353ef884c62dc0a9ef29e05864d452ac8509a40e125fb9d7507f98f", 0.0313),
    "metal_spring_02": ("cc0-100-cc0-metal-and-wood-sfx", "metal_spring_02.ogg", "373fb40c3f895e04623633057160a217005b04816a957094ae3c3d66fe21dca0", 0.0019),
    "splash_01": ("cc0-40-cc0-water-splash-slime-sfx", "splash_01.ogg", "156f4df0fa1a552d1c4e451284a55000417ea871954dc4b5e0d4302a49e228a8", 0.0672),
    "splash_03": ("cc0-40-cc0-water-splash-slime-sfx", "splash_03.ogg", "ae2cff9a47934ece590dda45ff18acf89c5c98cb5497ce71c50b3a315b225a94", 0.0326),
    "splash_04": ("cc0-40-cc0-water-splash-slime-sfx", "splash_04.ogg", "58dddea3843b89e9504e6f174ea49cd061b1002bb6ae8a94f358409fabb8340a", 0.0139),
    "splash_06": ("cc0-40-cc0-water-splash-slime-sfx", "splash_06.ogg", "3581e5bee7307cbe6be17715714029259685ba283cb3423938378506b386afb4", 0.0177),
    "splash_07": ("cc0-40-cc0-water-splash-slime-sfx", "splash_07.ogg", "307e6ea8d4ed122d1f54377437194daf4c2d6103d3a04dd9128c3d7a342d46b8", 0.0213),
    "splash_09": ("cc0-40-cc0-water-splash-slime-sfx", "splash_09.ogg", "123f78e6bef82b5dfb24f0a93f759b309bd12b21d05905ab401756fc588a31dc", 0.0113),
    "splash_10": ("cc0-40-cc0-water-splash-slime-sfx", "splash_10.ogg", "69ec352dc6c0ea4691435e692063f903c98e5292579ba71297d4fbdb51c33649", 0.0254),
    "splash_11": ("cc0-40-cc0-water-splash-slime-sfx", "splash_11.ogg", "408bd00463f8aba63b470c424b90672c71e8b8596d2cbc23b0d467752b18199a", 0.017),
    "splash_14": ("cc0-40-cc0-water-splash-slime-sfx", "splash_14.ogg", "018984c8e03488b65d4c2dd6e08a9c2115b395ded80cf7209f893e7e664c5d0e", 0.0133),
    "swish-11": ("cc0-swishes-sound-pack", "swishes/swish-11.wav", "9e81d548d8215fbb36f7a41b5771d4b52c2fd02fbb9b5ff9a4c65118fd88ee4d", 0.014),
    "swish-12": ("cc0-swishes-sound-pack", "swishes/swish-12.wav", "0513a86d428d9ed8601e93b8554580a5932c6c1a82d39d81a8f48883f1807a67", 0.0109),
    "swish-2": ("cc0-swishes-sound-pack", "swishes/swish-2.wav", "1ce7752cce3d43f16fc222ad7f7ffb69d9a5fc01e64b93d205765fc37b8e9b0d", 0.0237),
    "swish-7": ("cc0-swishes-sound-pack", "swishes/swish-7.wav", "e6de737a34de16afed094d6170d7679149022f149e0a8356d2f029b0e8f4a4d7", 0.0224),
    "tree_creak": ("cc0-tree-creaking", None, "9bab7c7f68850136c43fb91216c7c1760ac2bda22b2a31659905c559a464d422", 0.1992),
    "v1_bell_01": ("cc0-100-cc0-sfx", "bell_01.ogg", "b29cf8f3885eb2a266a16455227288dd3e004ea0414d2823b1a8677915f862d1", 0.0119),
    "v1_bell_02": ("cc0-100-cc0-sfx", "bell_02.ogg", "ea47ae29d3fe87c82414881084cf5dfa4a0a43c6def7437fcafbc21ffbf3ec72", 0.0181),
    "v1_bell_03": ("cc0-100-cc0-sfx", "bell_03.ogg", "9440896c5ffbc85d045b88953057d12019ddbf052f3694615216d83161a9e2d9", 0.0612),
    "v1_dishes_02": ("cc0-100-cc0-sfx", "dishes_02.ogg", "e78a817166e589e437b4a0e43d1fe382f290e1dafe8893921192bb8423f58346", 0.0428),
    "v1_dishes_03": ("cc0-100-cc0-sfx", "dishes_03.ogg", "f81cb8ecac99890d166f5700d4bd447539c9988f96c481f4dd1cd651f55017e9", 0.0311),
    "v1_door_close_02": ("cc0-100-cc0-sfx", "door_close_02.ogg", "3f4ce43f7a676d8907258908c90e88caecffd4526fce43e40df6726bf67ed91b", 0.0531),
    "v1_door_close_03": ("cc0-100-cc0-sfx", "door_close_03.ogg", "36f3e2337d7e606c431049f12704f42b9f2582a5b9149b7f682fcd2ee42fe4b4", 0.0239),
    "v1_door_close_04": ("cc0-100-cc0-sfx", "door_close_04.ogg", "db9247416558f6758aef358342ae5f96eb2be6ad3b9e39a230e7c46174ed733a", 0.0549),
    "v1_gong_01": ("cc0-100-cc0-sfx", "gong_01.ogg", "4780a38e91688b59899b3679cf3534b4b75654b45a177af9d9fb681c447f7f9a", 0.0143),
    "v1_gong_02": ("cc0-100-cc0-sfx", "gong_02.ogg", "eb53bd74d92ed2422568ed5770615b177b0a4d281f55959e6aa263d756412524", 0.0199),
    "v1_key_open_02": ("cc0-100-cc0-sfx", "key_open_02.ogg", "d1bdc1f001837e370902bf332bf3c08eef16bb9356d0c41e8ea1670fca76fa72", 0.0889),
    "v1_machine_01": ("cc0-100-cc0-sfx", "machine_01.ogg", "9b4ee1e0737a99c63b1ada16766f22231484de244a5deb53986e93957634eff6", 0),
    "v1_paper_01": ("cc0-100-cc0-sfx", "paper_01.ogg", "b2b2b55e44761c7a45283bce0196f41f72207180fb08c970d7dcf93b705d280c", 0.0651),
    "v1_paper_02": ("cc0-100-cc0-sfx", "paper_02.ogg", "4d0c68b367bd3fbdf9817e764908e5524b2cad6536eb0911fc74f6ab4f60c50a", 0.0476),
    "v1_paper_03": ("cc0-100-cc0-sfx", "paper_03.ogg", "90147dde68b9e2082404f439165bbcb6f7c2364e88e9373d1cd1f7446a37f7b2", 0.0427),
    "v1_paper_04": ("cc0-100-cc0-sfx", "paper_04.ogg", "afae7236bce275fad555922cc8578882eb0c0b5d822be0a9180c9efdadf4a770", 0.0407),
    "v1_pot_01": ("cc0-100-cc0-sfx", "pot_01.ogg", "5ceca8a2a860e8c8c0e96f74714b4b4f66a562e76353fdbf62bc94868e797778", 0.0378),
    "v1_pot_02": ("cc0-100-cc0-sfx", "pot_02.ogg", "d91aaf0c5f98e8c5380a8c28085d1f77ecdfba0a7307879abd72faaebefa3e94", 0.0546),
    "v1_slam_01": ("cc0-100-cc0-sfx", "slam_01.ogg", "30aad7b563efd45dbd652247c1c45a809a4f0cac3f7ea13e68893104431c5dca", 0.0095),
    "v1_slam_04": ("cc0-100-cc0-sfx", "slam_04.ogg", "2bb8a5ddbe612ca930f449c05c60c0f80af023f497e9aef4af1ba5303fca30fd", 0.0226),
    "v1_slam_05": ("cc0-100-cc0-sfx", "slam_05.ogg", "3b796f84c86ee1c2607841831345804f27f1af2537cd1fbefa37d568208e1a1d", 0.0176),
    "v1_splash_01": ("cc0-100-cc0-sfx", "splash_01.ogg", "8d48e8da680fbdfd3c885aa2f69d8e83ad16717bae43d178861d7af08d142849", 0.0024),
    "v1_splash_02": ("cc0-100-cc0-sfx", "splash_02.ogg", "e515b7da00b2a268263824dbea9b7bc0c2e972fbd189fe3c02576d2e29af3aa5", 0.0072),
    "v1_spring_02": ("cc0-100-cc0-sfx", "spring_02.ogg", "024b00be17500bc7d272089f95e4ce615c1bde6c6680926f61ea44a1e425fe58", 0.052),
    "v1_switch_01": ("cc0-100-cc0-sfx", "switch_01.ogg", "a24004ad0adbc08571324456963533c496bd27cf4808b40cb90833dc06b95792", 0.0254),
    "v1_switch_02": ("cc0-100-cc0-sfx", "switch_02.ogg", "769dca6ccbea5c33cef602cdaa6ab0350b0dc2b093f02eae36f33e2552036f67", 0.0389),
    "v2_air_01": ("cc0-100-cc0-sfx-2", "sfx100v2_air_01.ogg", "bb292a9fc082557e65199d01abe124459d910519b39c913ecb6c6f2207576d6f", 0.0059),
    "v2_air_02": ("cc0-100-cc0-sfx-2", "sfx100v2_air_02.ogg", "c2d5d5f73b70c155797c1655bdd1850145a47606803e1d9b6dd9c59d35a6909a", 0.0134),
    "v2_air_03": ("cc0-100-cc0-sfx-2", "sfx100v2_air_03.ogg", "df32019155c3a8b5fc77244126261695f762ba7018a4fc4c6d9ad201cedeb985", 0.0184),
    "v2_footstep_01": ("cc0-100-cc0-sfx-2", "sfx100v2_footstep_01.ogg", "007a96c62d6c335df0d292bdc5cf44fef768b7e2f14378759d03673be6be7ec6", 0.058),
    "v2_footstep_wood_01": ("cc0-100-cc0-sfx-2", "sfx100v2_footstep_wood_01.ogg", "52465eeb853a8fa3cd9f4e218dc0b28bdcb3bb52da72f5bece5d47cae2523a20", 0.0294),
    "v2_footstep_wood_03": ("cc0-100-cc0-sfx-2", "sfx100v2_footstep_wood_03.ogg", "c02fd155ca74ece4e5c9992f1d48c615bc768b0a8c712423d7091bc0f1207d4c", 0.0488),
    "v2_hit_01": ("cc0-100-cc0-sfx-2", "sfx100v2_hit_01.ogg", "61b8b2a790e2c8dcf315886933aaefc89a8e4053d81c6869c264e40aa80f8233", 0.0263),
    "v2_loop_machine_01": ("cc0-100-cc0-sfx-2", "sfx100v2_loop_machine_01.ogg", "18aa96bda8feb81ffa4158545749a4fddbd419124025832d0014bb0ddfaecc8a", 0.0001),
    "v2_loop_machine_02": ("cc0-100-cc0-sfx-2", "sfx100v2_loop_machine_02.ogg", "098f3c6ea71eef9ccd1667f36e9bd8cfd51857603ff56f649ab742dd75d8fe98", 0),
    "v2_loop_machine_04": ("cc0-100-cc0-sfx-2", "sfx100v2_loop_machine_04.ogg", "a704a39b52999a767e88416fd26cb6d43124b965d4fffd3c37272447bc6382c7", 0),
    "v2_loop_water_01": ("cc0-100-cc0-sfx-2", "sfx100v2_loop_water_01.ogg", "955a367cf87f150f7868e2ecf5745ef13cec2c78a29304eda27e74f1fea06c57", 0),
    "v2_loop_water_02": ("cc0-100-cc0-sfx-2", "sfx100v2_loop_water_02.ogg", "32bc3462ebd2376d9b84e8f602969f8c2a475f589adee9804207e19116cda768", 0),
    "v2_loop_water_03": ("cc0-100-cc0-sfx-2", "sfx100v2_loop_water_03.ogg", "33b123860425a34ce8de43cfa075b0b4ffb7a3cf090be5c21213c9b99f3d2fa3", 0.0003),
    "v2_stones_02": ("cc0-100-cc0-sfx-2", "sfx100v2_stones_02.ogg", "23f8c7335eb656ea759899946ed665712ec41f4572656f421f7f5652bea66279", 0.0244),
    "v2_switch_01": ("cc0-100-cc0-sfx-2", "sfx100v2_switch_01.ogg", "fa2c8ebd6361394762e9964698a0be2e31ae62dc91510f81c716c0ef8cf5741d", 0.0073),
    "v2_switch_02": ("cc0-100-cc0-sfx-2", "sfx100v2_switch_02.ogg", "4ea2e80d7b9bee89dcb878233ae6bd3a18c1cf960885ec844b3d43dfbf8d700b", 0.0144),
    "v2_thunder_01": ("cc0-100-cc0-sfx-2", "sfx100v2_thunder_01.ogg", "8a4f1dee999546b363f989eff92174375eeae7c241dc9beaa0892fb131ef12a9", 0.7219),
    "winch2": ("cc0-chain-winch-sounds", "winch - Marker #2.wav", "68e4bd28997874cc088c043cfb3b365523be6d669253ca63f2e5de2215e1713e", 0.2071),
    "winch5": ("cc0-chain-winch-sounds", "winch - Marker #5.wav", "081144e8801e1bf9516813bcdc6bda488338b9042fd71bf2f3f75c5581baa667", 0.1082),
    "winch6": ("cc0-chain-winch-sounds", "winch - Marker #6.wav", "91125d5fb316dc195d8dd59e1dab973d9d54e360cc2779ff9273f30819991818", 0.1221),
    "winch7": ("cc0-chain-winch-sounds", "winch - Marker #7.wav", "1c7ae30f8fbf0bde91e21abd474589ad5658ea9a62d0e8f907298c637298bef6", 0.0309),
    "winch8": ("cc0-chain-winch-sounds", "winch - Marker #8.wav", "c4b71e1fc97c878f01144c6ac99353eee54f6d19e7c1c6c484f1025282928411", 0.0353),
    "winch9": ("cc0-chain-winch-sounds", "winch - Marker #9.wav", "85277a66cf95ba97a13c289226dcac14e5c7c824e7a5b1108fae86818dde6bb6", 0.1536),
    "wood_breaking_01": ("cc0-100-cc0-metal-and-wood-sfx", "wood_breaking_01.ogg", "83a0e17e536a17897d5915e88c9e70d0be06d0a43bb3a38f44314ada46b06a3e", 0.0361),
    "wood_breaking_02": ("cc0-100-cc0-metal-and-wood-sfx", "wood_breaking_02.ogg", "042e97ceaa551dd3fcccba0e9bdf1e8145133ac4d2ee0b0cbcd0ee698b7cb229", 0.0014),
    "wood_cracking_03": ("cc0-100-cc0-metal-and-wood-sfx", "wood_cracking_03.ogg", "9d0a3e8ee99fbf4e83472fcc26a48f834a6ac01c60769b9712e93f1e2a7f3116", 0.0206),
    "wood_falling_01": ("cc0-100-cc0-metal-and-wood-sfx", "wood_falling_01.ogg", "38c5307455f35c3b61e06fbd01cae41f245cd45b12807747bd5830b2ff7448d1", 0.0107),
    "wood_falling_02": ("cc0-100-cc0-metal-and-wood-sfx", "wood_falling_02.ogg", "b5f8794539fb13d73444d1b955877dbf5e5bf4ad37723dc08e7d3eb1d75273f5", 0.0087),
    "wood_falling_05": ("cc0-100-cc0-metal-and-wood-sfx", "wood_falling_05.ogg", "b3ed00cd0113912a28b65f56488ecf66002ab7f3dba68a675eca81684f9b10d5", 0.0141),
    "wood_falling_06": ("cc0-100-cc0-metal-and-wood-sfx", "wood_falling_06.ogg", "663880c8e43f0f4fe9f001de8023f93ff874079fa84dde1d68aae0837c07a81f", 0.0068),
    "wood_hammer_01": ("cc0-100-cc0-metal-and-wood-sfx", "wood_hammer_01.ogg", "7af2b82ed659153da6c3dd69024e15bdb3c3c5b101c4086ee2181c1f846fe28a", 0.009),
    "wood_hit_01": ("cc0-100-cc0-metal-and-wood-sfx", "wood_hit_01.ogg", "cf3211d80094cd363e8e56906ad42a8baf10f31ef9e197f3f63464a957bade3a", 0.011),
    "wood_hit_02": ("cc0-100-cc0-metal-and-wood-sfx", "wood_hit_02.ogg", "533144d0633e756d91a7ee6d3a1f00bed81ad85d221232c5e4812e4fd7b14177", 0.0114),
    "wood_hit_03": ("cc0-100-cc0-metal-and-wood-sfx", "wood_hit_03.ogg", "0f78a5cbe44d2ee45dfc1709f72af87bcbe5e3a8ad369b52535cfe6dbbd626a6", 0.0092),
    "wood_hit_04": ("cc0-100-cc0-metal-and-wood-sfx", "wood_hit_04.ogg", "c7723f3c577cc6f46b091233fcb735016c6e15d462b371393baa4d265aef52b6", 0.0132),
    "wood_hit_07": ("cc0-100-cc0-metal-and-wood-sfx", "wood_hit_07.ogg", "80176bf1f0a503df1b802c758af2c62f72b6c93c586b8071615174fd7b5abfca", 0.01),
    "wood_hit_08": ("cc0-100-cc0-metal-and-wood-sfx", "wood_hit_08.ogg", "b91720c949e065eabf8980beefe95bc1ede281224d834838c32a6753f2ad93a1", 0.0195),
    "wood_hit_09": ("cc0-100-cc0-metal-and-wood-sfx", "wood_hit_09.ogg", "7e90e5834792ea302ef767235b92862045b4075021c73bc2e0ee3f352bc5cdc1", 0.0282),
    "wood_slam_01": ("cc0-100-cc0-metal-and-wood-sfx", "wood_slam_01.ogg", "a6c0789f549c57bf2022d2bc131b5d78b66c2ea9483d7bf2f6d2d5f74302137c", 0.0277),
    "wood_slam_02": ("cc0-100-cc0-metal-and-wood-sfx", "wood_slam_02.ogg", "73606869502682f640ebc0ab330c66801650a58a363f90c93c7882cd1abb587f", 0.0047),
    "wood_slam_03": ("cc0-100-cc0-metal-and-wood-sfx", "wood_slam_03.ogg", "fe61f296255b041c3bad6bbde0c7cf1325965b252d03833fe35deebaa7a1bd76", 0.0163),
    "wood_slam_04": ("cc0-100-cc0-metal-and-wood-sfx", "wood_slam_04.ogg", "a1b97f2f3821eb52ab42852fb4538b7bd0a6f080e1608fba0a813105ba85cace", 0.0667),
    "wood_squeak_01": ("cc0-100-cc0-metal-and-wood-sfx", "wood_squeak_01.ogg", "c6c90e02993b2e044937f344351b417aeff6841aa4cd683f208d85ececf23392", 0.0792),
    "wood_squeak_02": ("cc0-100-cc0-metal-and-wood-sfx", "wood_squeak_02.ogg", "841793c92034e419afec66538f7cf08f0f36f307aa3a1a5aaf7b664a0a178dee", 0.0487),
    "fw_02": ("cc0-25-cc0-bang-firework-sfx", "fw_02.ogg", "3f0e772c7608937de3e0d39167e1c7037c047f1891bbcf7f7ab6af21fe87177c", 0.0783),
    "fw_03": ("cc0-25-cc0-bang-firework-sfx", "fw_03.ogg", "2f2c7e9d44d61a5ddcdf7982383229e9b3fa6e0d37651c07030ab7d21baca49c", 0.013),
    "misc_01": ("cc0-100-cc0-metal-and-wood-sfx", "misc_01.ogg", "8f3417358d867d09ca4a7eb103d1662e6091255efcfa18e3789fd7afdcad79b7", 0.0285),
    "misc_02": ("cc0-100-cc0-metal-and-wood-sfx", "misc_02.ogg", "1dd47726713d8d9e5bc862658866e028f758ee3a07649ec887ceab2b371e5eaf", 0.0197),
    "misc_04": ("cc0-100-cc0-metal-and-wood-sfx", "misc_04.ogg", "97fad46cfefc55a1693e1fefa7e6529754b8ec2d678bed36a914a2fd8f7cf808", 0.0237),
    "misc_09": ("cc0-100-cc0-metal-and-wood-sfx", "misc_09.ogg", "e3de74b187495c4b519e6dd9e00312208a69281ffffcde01ed6acc0324b605cf", 0.0163),
    "misc_14": ("cc0-100-cc0-metal-and-wood-sfx", "misc_14.ogg", "7afafe15f3fa05ae071faf5eeee8eb43f8fbec6dcf51ef908caf59273c88e532", 0.0144),
    "misc_16": ("cc0-100-cc0-metal-and-wood-sfx", "misc_16.ogg", "db99816cdc8b8a6d6b86b37af7476a3fb04f1d7341c37be1b1c481eb76cbc7b0", 0.016),
    "slime_09": ("cc0-40-cc0-water-splash-slime-sfx", "slime_09.ogg", "a3e04bf955878cc5316e9c480739504ee6fb2f7a3a94aba8ca4efa1c4b74fb3c", 0.1007),
    "slime_10": ("cc0-40-cc0-water-splash-slime-sfx", "slime_10.ogg", "162ef7a48c3088c117bdd5c07d7eac76b790bd06412d85c1d5907ece86dafec1", 0.0905),
    "splash_02": ("cc0-40-cc0-water-splash-slime-sfx", "splash_02.ogg", "eab0bb4bc01386528ba1e6244c6fd8940ee8d3c91ddb9e9cfea186e8560e04de", 0.0213),
    "tools_01": ("cc0-100-cc0-metal-and-wood-sfx", "tools_01.ogg", "a679ab1a1d3fafcddf408e3f39fa55c23f5725ff84d8c9aff6e04511805616cc", 0.0655),
    "tools_02": ("cc0-100-cc0-metal-and-wood-sfx", "tools_02.ogg", "f38aa1f822bd1d4ba2fbf7df2a8c12ea27dbca537b81cf9032b8729fe7223822", 0.0277),
    "tools_03": ("cc0-100-cc0-metal-and-wood-sfx", "tools_03.ogg", "2e3e006dc02d0ddd462b7a961e86712922849862379ac4f9524bff876cac92e3", 0.0403),
    "tools_05": ("cc0-100-cc0-metal-and-wood-sfx", "tools_05.ogg", "32e51e074cfbf11c1bef75ad827ffd07be6215ced153d6a7eda7954703c193ce", 0.0339),
    "tools_06": ("cc0-100-cc0-metal-and-wood-sfx", "tools_06.ogg", "a8ca49d4c86d295c983312b8859d4620db4fdf198142f3e6defe71db615c1acd", 0.0425),
    "tools_07": ("cc0-100-cc0-metal-and-wood-sfx", "tools_07.ogg", "bd0b8f1b7438bf1a2e69cfda7e760ba98ca8dbe37195a1fc8e922fadfc291138", 0.0156),
    "tools_08": ("cc0-100-cc0-metal-and-wood-sfx", "tools_08.ogg", "7b12fb3f6e7eb4207e76809cc8b875bbd9161b1b340a3f13349023ed127e109d", 0.0213),
    "tools_09": ("cc0-100-cc0-metal-and-wood-sfx", "tools_09.ogg", "81a2a696eff9980f31e4081470d4ce5de40477f52177aa9c0d7f7f18166a2086", 0.018),
    "tools_10": ("cc0-100-cc0-metal-and-wood-sfx", "tools_10.ogg", "0ed377175537e140950a7656012d991910135925c8f2df93d6ed60819e51eedd", 0.0293),
    "tools_11": ("cc0-100-cc0-metal-and-wood-sfx", "tools_11.ogg", "04a8867b10ef3b694891cd3260747e7970de4eb0dea8db32f7935f24f44482a0", 0.0047),
    "v1_dishes_04": ("cc0-100-cc0-sfx", "dishes_04.ogg", "d8513896043521f0cecdc624028de7bb56205390cd2e003a2814b01f4dea53fe", 0.1049),
    "v1_metal_03": ("cc0-100-cc0-sfx", "metal_03.ogg", "35ec56e5136e7091f36470c3e502e714819c9ff843baff0910b095571459f274", 0.0001),
    "v1_metal_06": ("cc0-100-cc0-sfx", "metal_06.ogg", "5409b5a3a21e800b9dbfafe1ab0dfb219a53eca2a0654fa932ff04b4b5d4371b", 0.0474),
    "v1_metal_07": ("cc0-100-cc0-sfx", "metal_07.ogg", "16b6d8272f13ee84b40cb9e0863d412fcbf88e1ce46a5c59691eb53e18ed7d17", 0.0389),
    "v1_metal_08": ("cc0-100-cc0-sfx", "metal_08.ogg", "e563b1e5b137484250d70b800d2dab329dab601532f5aab9eef6db659d128a84", 0.0236),
    "v1_metal_10": ("cc0-100-cc0-sfx", "metal_10.ogg", "b11b6242c609bd61f3286c76ef9e2045f7323fa8d0c771309dd9409a6be59de5", 0.0214),
    "v1_metal_12": ("cc0-100-cc0-sfx", "metal_12.ogg", "ec09cebdd44a49ab1b744e86b7f881bbfb16a0ebb79e36b9a1ae3bf9a1612366", 0.2323),
    "v1_noise_01": ("cc0-100-cc0-sfx", "noise_01.ogg", "dd65899a487e2d307f86e7e5602f63b4cc2e2f77e6414b11ca84fca27ffdf10d", 0.0165),
    "v1_noise_02": ("cc0-100-cc0-sfx", "noise_02.ogg", "65c3fc73139f56af481a54082fefb10b671b1881dd5e1ea1ecfdc20b84f7f795", 0.0676),
    "v1_tools_01": ("cc0-100-cc0-sfx", "tools_01.ogg", "99cdef7f37b80cdea78681f24fee792a95fad1bb0f2c2b88dc3ae8baf539b0da", 0.0465),
    "v1_tools_02": ("cc0-100-cc0-sfx", "tools_02.ogg", "b8439c5881ea9a6d4f2d373a75d9e95b40b0b8c158a98f6c0fe69f5f3d0932c4", 0.0181),
    "v1_tools_03": ("cc0-100-cc0-sfx", "tools_03.ogg", "dafbd9b2eab999f124fef4e7949cbab1e45660692798c6e5b451ea95f6b9a66d", 0.0225),
    "v1_tools_04": ("cc0-100-cc0-sfx", "tools_04.ogg", "687bc635188854cdf0f82b73c611470992838fbd18ad238c8abdd742906b9a57", 0.0159),
    "v1_tools_05": ("cc0-100-cc0-sfx", "tools_05.ogg", "73d2db751d60c6dad1d4370a99075a9a614d2e1f0bf18279d9de54fd13c6e645", 0.0028),
    "v2_stones_01": ("cc0-100-cc0-sfx-2", "sfx100v2_stones_01.ogg", "20d293a892e1fa6330da2569065aa260a822198bddce2b183f8c11642e7deb4d", 0.0201),
    "v2_stones_03": ("cc0-100-cc0-sfx-2", "sfx100v2_stones_03.ogg", "94d7e0978fd90621d2d24e8ea33eefbae2933a434bb14c643cc12ea5175cefa9", 0.0032),
}

# 输出时长、最响 0.3 秒的目标 dBFS、循环重叠秒、动作列表。
# 动作依次是起点秒、录音、相对 dB、低通 Hz（0 为原声）、截取秒数（0 留到尾）、源起点秒（None 为动作起点）、淡出秒。
RECORDED = {
    # 头目共用
    "SkyIsland/boss_telegraph.wav": (0.8, -18.66, 0, (
        (0, "v1_bell_01", 0, 7800, 0, None, 0.04),
        (0.014, "metal_hit_01", -13, 2600, 0, None, 0.04),
    )),
    # 头目共用
    "SkyIsland/boss_impact.wav": (0.9, -25.13, 0, (
        (0, "fx_hit_07", 0, 1650, 0, None, 0.04),
        (0.015, "metal_slam_01", -7, 3300, 0, None, 0.04),
        (0.076, "fx_rock_falling_07", -20, 0, 0, None, 0.04),
    )),
    # 头目共用
    "SkyIsland/boss_phase.wav": (1.6, -19.25, 0, (
        (0.01, "winch5", -5, 4500, 0, None, 0.04),
        (0.26, "v1_bell_01", 0, 6500, 0, None, 0.04),
        (0.72, "v1_bell_02", -4, 5900, 0, None, 0.04),
    )),
    # 头目共用
    "SkyIsland/boss_defeat.wav": (2.4, -19.29, 0, (
        (0, "fx_rock_breaking_02", -9, 4300, 0, None, 0.04),
        (0.09, "v1_gong_02", -4, 2900, 0, None, 0.04),
        (0.16, "cannon_01", 0, 870, 0, None, 0.04),
        (0.67, "metal_falling_01", -12, 4350, 0, None, 0.04),
    )),
    # 行车三拍警铃持续 1.5 秒，接转子砸地与碎石
    "Moonwatch/sfx_mw_rotor_drop.wav": (3.3, -15.18, 0, (
        (0, "v1_bell_01", -3, 6200, 0, None, 0.04),
        (0.5, "v1_bell_02", -7, 6500, 0, None, 0.04),
        (1, "v1_gong_01", -5, 5200, 0.48, None, 0.04),
        (1.5, "v1_slam_01", -4, 2700, 0, None, 0.04),
        (1.535, "fx_hit_07", 0, 1200, 0, None, 0.04),
        (1.623, "fx_rock_breaking_02", -12, 4300, 0, None, 0.04),
        (2.06, "fx_rock_falling_01", -12, 0, 0, None, 0.04),
    )),
    # 水线预警 1 秒，水柱扫 1.35 秒
    "Moonwatch/sfx_mw_jet_sweep.wav": (2.35, -20.22, 0, (
        (0, "metal_open_01", -5, 5200, 0, None, 0.04),
        (0.046, "v2_air_02", -6, 6400, 0, None, 0.04),
        (1, "v2_loop_water_01", 0, 7000, 1.35, 0.2, 0.09),
        (1.1, "splash_07", -4, 0, 0, None, 0.04),
    )),
    # 卫队长拉闸、金喇叭拉总灯，0.02 秒断电，分排熄灯。来电另触发灯响
    "Moonwatch/sfx_mw_blackout.wav": (3, -18.59, 0, (
        (0.02, "v1_slam_05", -3, 2200, 0, None, 0.04),
        (0.05, "v2_air_03", -6, 0, 0, None, 0.04),
        (0.24, "v1_switch_02", -11, 0, 0, None, 0.04),
        (0.47, "v2_switch_01", -15, 0, 0, None, 0.04),
        (0.74, "v1_switch_01", -12, 0, 0, None, 0.04),
        (1.04, "v2_switch_02", -16, 0, 0, None, 0.04),
    )),
    # 白头翁水泥纸袋 0.04 秒砸地爆开，散灰随雾渐弱
    "Moonwatch/sfx_mw_cement_bag.wav": (8, -16.51, 0, (
        (0.04, "v2_hit_01", 0, 1500, 0, None, 0.04),
        (0.065, "v1_paper_02", -3, 5400, 0, None, 0.04),
        (0.11, "v2_air_01", -7, 4300, 0, None, 0.04),
        (0.5, "loop_rain", -17, 2100, 6.7, 0, 4.5),
    )),
    # 灰铲扫过，扇面预警 0.8 秒结束再触发
    "Moonwatch/sfx_mw_shovel.wav": (0.9, -22.95, 0, (
        (0, "@sand_hook_rake", 0, 6400, 0, None, 0.04),
    )),
    # 引线燃尽立即炸塌，0.8 秒碎石坍落，残尘共 6 秒
    "Moonwatch/sfx_mw_quarry_collapse.wav": (6, -13.17, 0, (
        (0, "cannon_02", -2, 3300, 0, None, 0.04),
        (0.09, "v2_thunder_01", 0, 850, 0, None, 0.04),
        (0.8, "fx_rock_breaking_02", -13, 3400, 0, None, 0.04),
        (1.22, "fx_rock_falling_03", -17, 4700, 0, None, 0.04),
        (1.66, "fx_rock_falling_01", -11, 0, 0, None, 0.04),
        (2.34, "v2_stones_02", -17, 0, 0, None, 0.04),
        (2.71, "fx_rock_falling_05", -19, 0, 0, None, 0.04),
    )),
    # 吊桥 0.03 秒绳索崩断，桥板散落
    "Moonwatch/sfx_mw_bridge_snap.wav": (1.8, -17.12, 0, (
        (0.03, "wood_breaking_01", -2, 4900, 0, None, 0.04),
        (0.069, "wood_cracking_03", -12, 0, 0, None, 0.04),
        (0.184, "wood_falling_05", -4, 0, 0, None, 0.04),
        (0.73, "fx_wood_falling_01", -6, 0, 0, None, 0.04),
        (1.24, "wood_falling_02", -10, 0, 0, None, 0.04),
    )),
    # 甩圈预警 1 秒，两圈
    "Moonwatch/sfx_mw_lasso_spin.wav": (1, -22.82, 0, (
        (0.02, "swish-7", 0, 0, 0, None, 0.04),
        (0.52, "swish-12", -1, 0, 0, None, 0.04),
    )),
    # 套中触发，0.02 秒拽紧，打空不响
    "Moonwatch/sfx_mw_lasso_yank.wav": (0.85, -18.92, 0, (
        (0.02, "wood_squeak_01", -9, 0, 0, None, 0.04),
        (0.034, "swish-2", 0, 0, 0, None, 0.04),
        (0.086, "wood_hit_03", -7, 1500, 0, None, 0.04),
    )),
    # 半血悬吊时麻绳受力摩擦
    "Moonwatch/sfx_mw_lasso_hoist.wav": (1.5, -24.48, 0, (
        (0.01, "tree_creak", 0, 4800, 1.48, 0.21, 0.11),
    )),
    # 锯工预警 1 秒后挥大锯，0.02 秒切入
    "Moonwatch/sfx_mw_saw_sweep.wav": (1.05, -21.67, 0, (
        (0.02, "v1_machine_01", 0, 7500, 0, None, 0.04),
        (0.045, "swish-11", -2, 0, 0, None, 0.04),
        (0.16, "metal_sheet_05", -6, 4650, 0, None, 0.04),
    )),
    # 哨子吹骨哨，颤音下滑
    "Moonwatch/sfx_mw_bone_whistle.wav": (1, -23.85, 0, (
        (0.01, "@chief_whistle_long", 0, 6400, 0, None, 0.04),
    )),
    # 捕兽夹咬合 0.01 秒，掉落物和场景共用
    "Moonwatch/sfx_mw_trap_snap.wav": (0.3, -22.41, 0, (
        (0.01, "metal_close_01", 0, 6700, 0, None, 0.04),
        (0.037, "metal_spring_01", -7, 7800, 0, None, 0.04),
    )),
    # 屋顶瓦响 0.02 秒，约 12 m。飞猫扑前按脚步先后渐强放三下
    "Moonwatch/sfx_mw_roof_step.wav": (0.4, -24.93, 0, (
        (0.02, "v2_footstep_wood_03", -3, 3100, 0, None, 0.04),
        (0.057, "fx_rock_falling_09", -8, 0, 0, None, 0.04),
    )),
    # 飞猫扑落 0.03 秒，套索坠地也可复用
    "Moonwatch/sfx_mw_pounce_land.wav": (0.9, -19.05, 0, (
        (0.03, "fx_hit_07", 0, 1400, 0, None, 0.04),
        (0.07, "v2_footstep_01", -7, 5100, 0, None, 0.04),
        (0.145, "fx_rock_falling_04", -15, 0, 0, None, 0.04),
    )),
    # 坐地虎铜锣，0.02 秒起。对每次敲中放一次，共三下
    "Moonwatch/sfx_mw_gong.wav": (2.35, -16.48, 0, (
        (0.02, "v1_gong_01", 0, 6800, 0, None, 0.04),
    )),
    # 翻八仙桌，0.05 秒离地，0.6 秒磕地
    "Moonwatch/sfx_mw_table_flip.wav": (1.1, -21.78, 0, (
        (0.05, "wood_squeak_02", -5, 0, 0, None, 0.04),
        (0.126, "wood_hit_02", -9, 0, 0, None, 0.04),
        (0.6, "wood_slam_02", 0, 0, 0, None, 0.04),
        (0.625, "v1_dishes_02", -9, 0, 0, None, 0.04),
    )),
    # 0.03 秒榫卯碎，瓷片散开
    "Moonwatch/sfx_mw_table_break.wav": (1.4, -17.94, 0, (
        (0.03, "wood_breaking_02", 0, 3800, 0, None, 0.04),
        (0.12, "fx_wood_breaking_04", -9, 0, 0, None, 0.04),
        (0.24, "fx_glass_breaking_03", -9, 5900, 0, None, 0.04),
        (0.46, "v1_dishes_03", -10, 0, 0, None, 0.04),
    )),
    # 清场喝声后，茶馆门板依次合上
    "Moonwatch/sfx_mw_tea_doors.wav": (2.4, -20.72, 0, (
        (0.04, "v1_door_close_03", 0, 0, 0, None, 0.04),
        (0.45, "wood_slam_01", -5, 0, 0, None, 0.04),
        (0.83, "v1_door_close_02", -2, 0, 0, None, 0.04),
        (1.28, "wood_slam_03", -3, 0, 0, None, 0.04),
        (1.76, "v1_door_close_04", -5, 0, 0, None, 0.04),
    )),
    # 红外线碰线 0.01 秒，配触发闪烁
    "Moonwatch/sfx_mw_tripwire.wav": (0.5, -24.58, 0, (
        (0.01, "metal_spring_02", 0, 7600, 0, None, 0.04),
        (0.04, "v2_switch_02", -7, 0, 0, None, 0.04),
    )),
    # 布线师傅支架落地、拉线、搭扣
    "Moonwatch/sfx_mw_wire_set.wav": (1.4, -22.38, 0, (
        (0.02, "fx_metal_falling_04", 0, 0, 0, None, 0.04),
        (0.37, "winch8", -8, 4600, 0, None, 0.04),
        (0.95, "lock_open_01", -4, 0, 0, None, 0.04),
    )),
    # 卷帘电机带门片快速下落，1 秒落底。首见演示半途停
    "Moonwatch/sfx_mw_shutter_down.wav": (1.3, -21.9, 0, (
        (0, "winch2", -4, 5900, 0, None, 0.04),
        (0.073, "metal_sheet_03", -8, 0, 0, None, 0.04),
        (1, "v1_slam_04", 0, 0, 0, None, 0.04),
    )),
    # 锁 30 秒后升起，首见演示按剩余行程截取
    "Moonwatch/sfx_mw_shutter_up.wav": (4, -23.56, 0, (
        (0, "metal_open_01", -5, 0, 0, None, 0.04),
        (0.112, "@gate_lift", 0, 3100, 3.86, 0.43, 0.22),
        (0.44, "winch9", -9, 4600, 0, None, 0.04),
        (3.55, "metal_hit_02", -5, 0, 0, None, 0.04),
    )),
    # 金喇叭招保安排队，两声哨
    "Moonwatch/sfx_mw_queue_whistle.wav": (1.35, -24.02, 0, (
        (0, "@chief_whistle_two", 0, 6400, 0, None, 0.04),
    )),
    # 圆顶开合、半血每 15 秒转一格
    "Moonwatch/sfx_mw_dome.wav": (3, -24.51, 0, (
        (0, "metal_hit_04", -4, 0, 0, None, 0.04),
        (0.15, "winch8", 0, 3200, 0, None, 0.04),
        (2.58, "metal_slam_01", -2, 0, 0, None, 0.04),
    )),
    # 泄压水枪喷流，随喷流开关，最多连喷 6 秒
    "Moonwatch/sfx_mw_water_jet_loop.wav": (3, -24.47, 0.24, (
        (0, "v2_loop_water_01", 0, 6500, 3.24, 2.92, 0.06),
    )),
    # 松手 3 秒后水罐开始回水，低泡音渐高
    "Moonwatch/sfx_mw_water_refill.wav": (2.4, -26.92, 0, (
        (0, "loop_bubbles_02", 0, 3300, 2.4, 1.6, 0.19),
        (0.86, "loop_water_01", -5, 6400, 1.54, 0.81, 0.16),
    )),
    # 喷流击中，0.02 秒溅开，连续命中限频
    "Moonwatch/sfx_mw_water_hit.wav": (0.7, -26.3, 0, (
        (0.02, "splash_04", 0, 7900, 0, None, 0.04),
    )),
    # 水罐见底，喷余气再滴水
    "Moonwatch/sfx_mw_water_empty.wav": (0.8, -23.79, 0, (
        (0, "v2_air_03", 0, 0, 0, None, 0.04),
        (0.32, "splash_09", -8, 0, 0, None, 0.04),
        (0.6, "bubble_01", -10, 0, 0, None, 0.04),
    )),
    # 湿身状态零星滴水，一次播完
    "Moonwatch/sfx_mw_soaked.wav": (4, -30.4, 0, (
        (0.05, "splash_06", -4, 0, 0, None, 0.04),
        (0.64, "splash_09", -1, 0, 0, None, 0.04),
        (1.04, "splash_10", 0, 0, 0, None, 0.04),
        (1.39, "bubble_02", -4, 0, 0, None, 0.04),
        (2.1, "splash_14", -6, 0, 0, None, 0.04),
        (3.24, "splash_03", -8, 0, 0, None, 0.04),
    )),
    # 探照灯开灯咔哒，单盏工灯、沙盘灯和展厅应急灯复用，0.02 秒
    "Moonwatch/sfx_mw_lamp_click.wav": (0.3, -26.52, 0, (
        (0.02, "v1_switch_01", -3, 5800, 0, None, 0.04),
        (0.058, "metal_hit_04", -3, 2900, 0, None, 0.04),
    )),
    # 开关柜合闸 0.02 秒。西南总闸也用
    "Moonwatch/sfx_mw_power_on.wav": (0.4, -21.28, 0, (
        (0.02, "v2_switch_02", -10, 3900, 0, None, 0.04),
        (0.04, "metal_slam_01", -2, 2300, 0, None, 0.04),
    )),
    # 挂上滑车金属扣响，读条完成时
    "Moonwatch/sfx_mw_zip_latch.wav": (0.48, -23.06, 0, (
        (0.012, "metal_close_01", 0, 0, 0, None, 0.04),
        (0.075, "metal_hit_03", -8, 0, 0, None, 0.04),
    )),
    # 跟滑车 4 秒，启动前 0.3 秒咬缆，长尖啸，约 40 m
    "Moonwatch/sfx_mw_zip_ride.wav": (4, -18.99, 0, (
        (0, "metal_hit_04", -4, 0, 0, None, 0.04),
        (0.035, "metal_sheet_04", -8, 0, 0, None, 0.04),
        (0.318, "@cart_screech", 0, 5600, 0, None, 0.04),
        (0.395, "winch9", -7, 4800, 0, None, 0.04),
        (1.39, "v2_air_01", -10, 3400, 0, None, 0.04),
    )),
    # 到终点时触发，前 0.3 秒急刹
    "Moonwatch/sfx_mw_zip_brake.wav": (0.8, -19.73, 0, (
        (0, "@cart_screech", -2, 4150, 0.38, 1.05, 0.09),
        (0.268, "metal_slam_01", 0, 0, 0, None, 0.04),
        (0.331, "metal_spring_02", -10, 0, 0, None, 0.04),
    )),
    # 开关站召回警铃，独立于泄洪长笛
    "Moonwatch/sfx_mw_switch_alarm.wav": (4, -21.34, 0, (
        (0.008, "@signal_bell", 0, 5800, 0, None, 0.04),
        (0.33, "v2_air_01", -17, 2800, 0, None, 0.04),
        (2.04, "v1_bell_03", -4, 6700, 0, None, 0.04),
    )),
    # 总闸合闸后警铃 2 秒，配撞栏和兽吼
    "Moonwatch/sfx_mw_pen_alarm.wav": (2, -21.88, 0, (
        (0.012, "v1_bell_03", 0, 0, 0, None, 0.04),
        (0.69, "metal_hit_03", -7, 0, 0, None, 0.04),
        (1.01, "v1_bell_01", -3, 0, 0, None, 0.04),
    )),
    # 正门、墙头报警，老电解除相应段时停
    "Moonwatch/sfx_mw_station_alarm.wav": (3.6, -20.07, 0, (
        (0.01, "@signal_bell", 0, 0, 0, None, 0.04),
        (0.07, "metal_close_01", -8, 0, 0, None, 0.04),
        (1.97, "v1_bell_01", -4, 0, 0, None, 0.04),
        (2.45, "v1_bell_03", -4, 0, 0, None, 0.04),
    )),
    # 电梯到站、钟姨手铃、片尾、到站铃单声。计 1–4 人逐声触发
    "Moonwatch/sfx_mw_arrival_bell.wav": (1.7, -20.85, 0, (
        (0.01, "v1_bell_01", 0, 0, 0, None, 0.04),
    )),
    # 到站铃至少 5 人连响，同一铜铃
    "Moonwatch/sfx_mw_arrival_peal.wav": (2.55, -24.03, 0, (
        (0.01, "v1_bell_01", 0, 0, 0, None, 0.04),
        (0.48, "v1_bell_03", -1, 0, 0, None, 0.04),
        (1.39, "v1_bell_02", -3, 0, 0, None, 0.04),
    )),
    # 码头摇铃叫船，约 30 m
    "Moonwatch/sfx_mw_ferry_call.wav": (2.7, -20.14, 0, (
        (0, "@buoy_bell", 0, 0, 0, None, 0.04),
    )),
    # 逐杆送电，0.03 秒瓷瓶继电器弹跳
    "Moonwatch/sfx_mw_pole_relay.wav": (0.5, -25.39, 0, (
        (0.03, "v2_switch_01", -10, 0, 0, None, 0.04),
        (0.065, "fx_glass_hit_02", -4, 7200, 0, None, 0.04),
    )),
    # 灯头玻璃碎裂，0.02 秒起爆，碎片陆续落地
    "Moonwatch/sfx_mw_lamp_break.wav": (1.2, -18.99, 0, (
        (0.02, "fx_glass_breaking_06", 0, 0, 0, None, 0.04),
        (0.43, "fx_glass_falling_02", -9, 0, 0, None, 0.04),
    )),
    # 门机收链，40 秒进度中每 5 秒与门机铃一起触发，停机暂停，约 40 m
    "Moonwatch/sfx_mw_crane_chain.wav": (3.2, -22.11, 0, (
        (0, "winch9", 0, 6000, 0, None, 0.04),
        (0.119, "metal_sheet_03", -13, 0, 0, None, 0.04),
        (2.48, "metal_hit_02", -9, 0, 0, None, 0.04),
    )),
    # 门机双锤警铃，每 5 秒一组
    "Moonwatch/sfx_mw_crane_bell.wav": (1.85, -20.25, 0, (
        (0.016, "v1_bell_02", -4, 0, 0, None, 0.04),
        (0.42, "v1_bell_01", 0, 0, 0, None, 0.04),
    )),
    # 手摇电梯摇把带齿轮，每 0.8 秒一圈，摇 20 秒，约 25 m
    "Moonwatch/sfx_mw_lift_crank_loop.wav": (4, -21.02, 0.18, (
        (0, "v2_loop_machine_01", -12, 780, 4.18, 1.08, 0.12),
        (0, "@gate_lift", -4, 970, 4.18, 0.18, 0.08),
        (0.074, "winch2", 0, 4600, 0.7, None, 0.04),
        (0.874, "winch8", -1, 4600, 0.72, None, 0.04),
        (1.674, "winch5", -2, 4600, 0.73, None, 0.04),
        (2.474, "winch6", 0, 4600, 0.71, None, 0.04),
        (3.274, "winch7", -1, 4600, 0.76, None, 0.04),
    )),
    # 工业电梯剪式门伸缩至闩锁
    "Moonwatch/sfx_mw_lift_gate.wav": (1, -24.13, 0, (
        (0, "winch8", -4, 5800, 0, None, 0.04),
        (0.696, "metal_close_01", 0, 0, 0, None, 0.04),
    )),
    # 开工时搅拌机转筒与碎石，限 15 m 内遮蔽脚步
    "Moonwatch/sfx_mw_mixer_loop.wav": (8, -17.95, 0.72, (
        (0, "v2_loop_machine_02", 0, 1510, 8.72, 0.25, 0.15),
        (0.57, "fx_rock_falling_03", -15, 3500, 0, None, 0.04),
        (2.68, "fx_rock_falling_01", -8, 0, 0, None, 0.04),
        (4.71, "fx_rock_falling_09", -14, 3400, 0, None, 0.04),
        (6.8, "fx_rock_falling_02", -11, 0, 0, None, 0.04),
    )),
    # 放灰预警，0.02 秒阀门闷响，仓体震动
    "Moonwatch/sfx_mw_silo_valve.wav": (0.55, -18.66, 0, (
        (0.02, "metal_slam_01", 0, 1800, 0, None, 0.04),
        (0.075, "metal_sheet_04", -7, 870, 0, None, 0.04),
    )),
    # 保险柜拨号咔哒，8 秒内每 2 秒一下，约 20 m
    "Moonwatch/sfx_mw_safe_dial.wav": (0.5, -23.9, 0, (
        (0.016, "v1_key_open_02", 0, 4900, 0, None, 0.04),
    )),
    # 破碎机张合，每 2.4 秒一击，合颚在 1.2、3.6 秒
    "Moonwatch/sfx_mw_crusher_loop.wav": (4.8, -16.57, 0.25, (
        (0, "v2_loop_machine_01", -6, 2400, 5.05, 1.3, 0.07),
        (0.45, "v2_air_02", -9, 0, 0, None, 0.04),
        (1.2, "metal_slam_01", 0, 2400, 0, None, 0.04),
        (1.26, "fx_rock_breaking_02", -10, 0, 0, None, 0.04),
        (2.49, "winch5", -11, 0, 0, None, 0.04),
        (3.6, "v1_slam_01", 0, 2300, 0, None, 0.04),
        (3.76, "fx_rock_falling_03", -15, 0, 0, None, 0.04),
    )),
    # 输送带空转与托辊
    "Moonwatch/sfx_mw_belt_loop.wav": (4, -28.09, 0.31, (
        (0, "v2_loop_machine_04", 0, 1100, 4.31, 0.17, 0.13),
    )),
    # 骑上带子叠加受重拍击，约 25 m，离带停
    "Moonwatch/sfx_mw_belt_ride_loop.wav": (4, -21.61, 0.25, (
        (0, "v2_loop_machine_02", -5, 1600, 4.25, 5.53, 0.12),
        (0.16, "wood_hit_02", -4, 1200, 0, None, 0.04),
        (0.93, "wood_hit_04", -2, 1600, 0, None, 0.04),
        (1.72, "wood_hit_09", 0, 2100, 0, None, 0.04),
        (2.53, "wood_hit_03", -3, 1250, 0, None, 0.04),
        (3.29, "wood_hit_01", -5, 1800, 0, None, 0.04),
    )),
    # 老放映机片盘与快门，影子戏也有，随机器停转
    "Moonwatch/sfx_mw_projector_loop.wav": (4.8, -30.61, 0.24, (
        (0, "v2_loop_machine_02", -9, 3800, 5.04, 3.1, 0.1),
        (0.19, "v2_loop_machine_04", 0, 7000, 4.54, 0, 0.26),
    )),
    # 片盘卡停，胶片拍打
    "Moonwatch/sfx_mw_film_break.wav": (1, -24.17, 0, (
        (0, "v1_machine_01", -7, 0, 0, None, 0.04),
        (0.18, "v1_paper_03", 0, 0, 0, None, 0.04),
        (0.52, "v1_paper_01", -5, 0, 0, None, 0.04),
    )),
    # 手摇密集架 3 秒转 6 圈，约 15 m，保安共用
    "Moonwatch/sfx_mw_shelf_crank.wav": (3, -19.79, 0, (
        (0, "winch8", -3, 2800, 0, None, 0.04),
        (0.032, "metal_hit_01", -4, 0, 0, None, 0.04),
        (0.531, "metal_hit_02", -6, 0, 0, None, 0.04),
        (1.028, "metal_hit_03", -4, 0, 0, None, 0.04),
        (1.539, "metal_hit_04", -5, 0, 0, None, 0.04),
        (2.036, "metal_hit_05", -8, 0, 0, None, 0.04),
        (2.54, "fx_metal_hit_03", -6, 0, 0, None, 0.04),
    )),
    # 五区景点铁皮章箱，盖章一次
    "Moonwatch/sfx_mw_stamp.wav": (0.44, -27.03, 0, (
        (0.008, "@ticket_punch", 0, 6600, 0, None, 0.04),
    )),
    # 冷库电磁锁断电 0.18 秒松脱，冷气外泄
    "Moonwatch/sfx_mw_cold_unlock.wav": (3, -22.75, 0, (
        (0.013, "v1_switch_02", -7, 0, 0, None, 0.04),
        (0.18, "metal_open_01", 0, 0, 0, None, 0.04),
        (0.31, "v2_air_01", -4, 6200, 0, None, 0.04),
    )),
    # 单栏弹开，0.03 秒。全开时六门各一份，按距离和并发衰减
    "Moonwatch/sfx_mw_pen_open.wav": (1, -24.73, 0, (
        (0.03, "metal_open_01", 0, 0, 0, None, 0.04),
        (0.083, "metal_spring_01", -3, 0, 0, None, 0.04),
        (0.4, "wood_slam_02", -7, 0, 0, None, 0.04),
    )),
    # 沙盘单孔小闸门，0.12 秒起水，三孔分别触发
    "Moonwatch/sfx_mw_model_gate.wav": (0.85, -28.95, 0, (
        (0.001, "v2_switch_01", -5, 0, 0, None, 0.04),
        (0.12, "splash_01", -2, 0, 0, None, 0.04),
    )),
    # 大巴柴油机 0.08 秒点火
    "Moonwatch/sfx_mw_coach_start.wav": (1, -19.04, 0, (
        (0.08, "metal_close_01", -3, 0, 0, None, 0.04),
        (0.16, "v2_loop_machine_01", 0, 2900, 0.84, 0, 0.1),
    )),
    # 0.75 秒起怠速，最多 60 秒，司机被拽下即收
    "Moonwatch/sfx_mw_coach_idle_loop.wav": (6, -26.43, 0.42, (
        (0, "v2_loop_machine_01", 0, 1750, 6.42, 0.71, 0.14),
    )),
    # 司机开走时升挡、远去
    "Moonwatch/sfx_mw_coach_leave.wav": (4, -21.4, 0, (
        (0.045, "v2_air_02", -3, 0, 0, None, 0.04),
        (0.115, "v2_loop_machine_01", 0, 2200, 3.82, 3.7, 2.55),
    )),
    # 门机铁箱出水 0.06 秒，淋水回落
    "Moonwatch/sfx_mw_box_rise.wav": (2, -20.51, 0, (
        (0.06, "splash_07", -3, 0, 0, None, 0.04),
        (0.136, "winch6", -2, 0, 0, None, 0.04),
        (0.7, "splash_11", -5, 0, 0, None, 0.04),
        (1.32, "splash_06", -9, 0, 0, None, 0.04),
    )),
    # 铁箱落坝顶 0.03 秒
    "Moonwatch/sfx_mw_box_land.wav": (1, -17.47, 0, (
        (0.03, "v1_slam_01", 0, 2400, 0, None, 0.04),
        (0.083, "metal_falling_02", -6, 3200, 0, None, 0.04),
    )),
    # 单孔开闸，按 0、2、4 秒分孔启动，渗水后 1.25 秒白水砸落
    "Moonwatch/sfx_mw_spillway.wav": (3, -17.07, 0, (
        (0, "@gate_lift", -8, 2300, 2.75, 0.68, 0.21),
        (0.51, "splash_11", -9, 0, 0, None, 0.04),
        (1.25, "v2_loop_water_01", 0, 7200, 1.75, 0.23, 0.15),
        (1.27, "v1_splash_02", -2, 0, 0, None, 0.04),
    )),
    # 泄洪急流，3 秒起手后接。洪峰期间按水面分区播，避免按粒子叠放
    "Moonwatch/sfx_mw_rapids_loop.wav": (10, -25.86, 0.56, (
        (0, "v2_loop_water_02", -6, 5800, 8.7, 0, 1.26),
        (4.3, "v2_loop_water_01", 0, 6700, 6.26, 0.02, 0.15),
        (0, "loop_water_02", 0, 5900, 6.6, 0.35, 2.4),
    )),
    # 洞内洪峰推进，0.08 秒起冲，之后接急流
    "Moonwatch/sfx_mw_tunnel_flood.wav": (2.4, -17.95, 0, (
        (0.08, "v2_loop_water_01", 0, 4600, 2.32, 2.3, 0.1),
        (0.094, "splash_04", -2, 0, 0, None, 0.04),
        (0.4, "loop_bubbles_1", -6, 2900, 1.99, 0.37, 0.2),
    )),
    # 尾水翻滚，导流洞预警时可放远处水声
    "Moonwatch/sfx_mw_tailwater_loop.wav": (12, -28.47, 0.64, (
        (0, "loop_water_02", 0, 4700, 6.94, 0, 1.6),
        (4.2, "v2_loop_water_03", 0, 4500, 8.44, 0.28, 0.21),
        (0.48, "loop_bubbles_1", -9, 2800, 4.23, 0.06, 0.79),
    )),
    # 老街河水，浅滩碎波
    "Moonwatch/sfx_mw_river_loop.wav": (12, -32.65, 0.73, (
        (0, "@sea_waves", -4, 2900, 12.73, 2.64, 0.25),
        (0, "v2_loop_water_02", 0, 4700, 8.67, 0, 2.64),
        (6.12, "loop_water_02", -4, 3700, 6.61, 0.14, 0.26),
    )),
    # 小水沿河道流，演示 40 秒到点收
    "Moonwatch/sfx_mw_model_water_loop.wav": (8, -27.53, 0.48, (
        (0, "v2_loop_water_03", 0, 5300, 8.48, 1.15, 0.17),
    )),
    # 冲入浅滩，0.06 秒撞水
    "Moonwatch/sfx_mw_moon_splash.wav": (2.5, -17.71, 0, (
        (0.06, "v1_splash_01", 0, 0, 0, None, 0.04),
        (0.105, "splash_07", -6, 0, 0, None, 0.04),
        (0.23, "loop_bubbles_02", -3, 3600, 2.26, 0.49, 0.78),
        (0.88, "splash_11", -8, 0, 0, None, 0.04),
    )),
    # 暗房水滴，间歇点放
    "Moonwatch/sfx_mw_darkroom_drip.wav": (2.25, -27.75, 0, (
        (0.02, "bubble_01", 0, 5700, 0, None, 0.04),
        (0.64, "bubble_03", -3, 0, 0, None, 0.04),
        (1.61, "splash_09", -6, 0, 0, None, 0.04),
    )),
    # 假月亮断缆 0.02 秒，隆隆预警，2 秒砸地
    "Moonwatch/sfx_mw_moon_drop.wav": (3.1, -15.92, 0, (
        (0.02, "wood_breaking_02", -3, 0, 0, None, 0.04),
        (0.07, "v2_thunder_01", -6, 600, 2.17, 0.89, 0.65),
        (2, "fx_hit_07", 0, 1550, 0, None, 0.04),
        (2.036, "wood_slam_03", -5, 0, 0, None, 0.04),
        (2.21, "wood_falling_05", -5, 0, 0, None, 0.04),
    )),
    # 撞穿道具仓板墙，0.04 秒断木
    "Moonwatch/sfx_mw_moon_wall.wav": (1.5, -16.65, 0, (
        (0.04, "fx_wood_breaking_03", -7, 0, 0, None, 0.04),
        (0.091, "wood_breaking_01", -3, 0, 0, None, 0.04),
        (0.19, "wood_falling_01", -4, 0, 0, None, 0.04),
        (0.56, "wood_falling_06", -7, 0, 0, None, 0.04),
        (0.88, "fx_wood_falling_02", -13, 0, 0, None, 0.04),
    )),
    # 景片触地时木框拍地，布面哗啦，碎木滚落
    "Moonwatch/sfx_mw_flat_fall.wav": (2, -19.36, 0, (
        (0.012, "wood_slam_04", 0, 0, 0, None, 0.04),
        (0.068, "v1_paper_04", -5, 0, 0, None, 0.04),
        (0.181, "fx_wood_falling_01", -6, 0, 0, None, 0.04),
        (0.799, "wood_falling_05", -10, 0, 0, None, 0.04),
        (1.47, "wood_hit_03", -15, 0, 0, None, 0.04),
    )),
    # 与阀门同时起，0.55 秒灰柱触地
    "Moonwatch/sfx_mw_ash_fall.wav": (2, -18.8, 0, (
        (0.016, "v2_air_02", -4, 4600, 0, None, 0.04),
        (0.55, "fx_hit_07", 0, 820, 0, None, 0.04),
        (0.591, "loop_rain", -7, 3500, 1.39, 1.58, 0.83),
    )),
    # 兽群躁动撞栏，日常看守敲栏可低电平触发
    "Moonwatch/sfx_mw_pen_rattle.wav": (2, -21.54, 0, (
        (0.02, "metal_sheet_02", 0, 0, 0, None, 0.04),
        (0.25, "winch6", -7, 4300, 0, None, 0.04),
        (0.56, "wood_slam_01", -5, 0, 0, None, 0.04),
        (0.93, "metal_hit_03", -6, 0, 0, None, 0.04),
        (1.45, "wood_hit_08", -9, 0, 0, None, 0.04),
    )),
    # 木桥单步，绳结吱响，约 15 m，跑动增加频次和电平
    "Moonwatch/sfx_mw_bridge_step.wav": (0.65, -22.29, 0, (
        (0.009, "v2_footstep_wood_01", 0, 0, 0, None, 0.04),
        (0.072, "wood_squeak_02", -9, 0, 0, None, 0.04),
    )),
    # 铁丝一颤 0.01 秒，几只空罐头先后相撞
    "Moonwatch/sfx_mw_cans.wav": (1.5, -18.94, 0, (
        (0.01, "v1_spring_02", -7, 0, 0, None, 0.04),
        (0.102, "v1_pot_01", 0, 0, 0, None, 0.04),
        (0.46, "v1_pot_02", -1, 0, 0, None, 0.04),
        (0.74, "metal_falling_02", -7, 0, 0, None, 0.04),
    )),
    # 说书先生讲见闻，醒木落桌
    "Moonwatch/sfx_mw_story_block.wav": (0.7, -22.25, 0, (
        (0.014, "wood_hammer_01", 0, 0, 0, None, 0.04),
        (0.029, "wood_hit_07", -8, 2300, 0, None, 0.04),
    )),
    # 铁楔逐次楔入、顶门、回手再撬，后两次发力间隔缩短，关锁在 10 秒处另接。
    "Moonwatch/sfx_mw_cold_pry.wav": (10, -22.2, 0, (
        (0.03, "v1_metal_10", -2, 2600, 0, None, 0.055),
        (0.14, "v1_tools_01", -4, 4700, 0, None, 0.055),
        (0.46, "misc_02", -9, 6000, 0, None, 0.055),
        (0.81, "v1_tools_02", -4, 4300, 0, None, 0.055),
        (1.12, "misc_01", 0, 4800, 0, None, 0.055),
        (1.81, "tools_07", -8, 5700, 0, None, 0.055),
        (2.23, "v1_metal_03", -2, 1500, 0, None, 0.055),
        (2.31, "v1_tools_04", -5, 4800, 0, None, 0.055),
        (2.68, "tools_06", -4, 4900, 0, None, 0.055),
        (3.2, "tools_03", -8, 5600, 0, None, 0.055),
        (3.36, "misc_04", -2, 3700, 0, None, 0.055),
        (4.08, "tools_01", -9, 4300, 0, None, 0.055),
        (4.26, "v1_metal_07", -3, 1500, 0, None, 0.055),
        (4.64, "tools_08", -5, 4400, 0, None, 0.055),
        (5.19, "misc_09", -4, 4900, 0, None, 0.055),
        (5.76, "tools_02", -6, 5000, 0, None, 0.055),
        (6.14, "v1_tools_03", -3, 4900, 0, None, 0.055),
        (6.39, "v1_metal_06", -3, 1550, 0, None, 0.055),
        (6.86, "tools_09", -6, 5500, 0, None, 0.055),
        (7.11, "misc_14", -3, 5300, 0, None, 0.055),
        (7.56, "tools_05", -5, 3300, 0, None, 0.055),
        (7.85, "v1_metal_08", -2, 1800, 0, None, 0.055),
        (8.16, "v1_tools_05", -6, 4900, 0, None, 0.055),
        (8.64, "tools_10", -6, 3800, 0, None, 0.055),
        (8.93, "tools_11", -4, 4300, 0, None, 0.055),
        (9.17, "v1_metal_12", 0, 3700, 0, None, 0.055),
        (9.57, "misc_16", -4, 4700, 0, None, 0.055),
    )),
    # 0.05 秒舀水，提起落两串水滴。用两段稠水翻涌拟 0.9 和 1.35 秒的吞咽。
    "Moonwatch/sfx_mw_well_drink.wav": (1.9, -21.99, 0, (
        (0.05, "splash_02", 0, 4600, 0, None, 0.055),
        (0.48, "splash_03", -9, 4800, 0, None, 0.055),
        (0.65, "splash_10", -12, 6500, 0, None, 0.055),
        (0.91, "slime_09", -0.7, 1400, 0.38, None, 0.055),
        (1.38, "slime_10", -2, 1300, 0.4, None, 0.055),
    )),
    # 0.04 秒碗底磕台，香灰下落，远处叶擦做两次微弱动静。
    "Moonwatch/sfx_mw_offering.wav": (2.2, -29.77, 0, (
        (0.04, "v1_metal_10", 0, 2300, 0, None, 0.055),
        (0.068, "v1_dishes_04", -11, 5300, 0, None, 0.055),
        (0.27, "loop_rain", -12, 6500, 0.68, 1.08, 0.29),
        (0.4, "v1_noise_01", -16, 4200, 0, None, 0.055),
        (1.09, "v1_paper_03", -13, 3200, 0, None, 0.055),
        (1.61, "v1_paper_04", -12, 3200, 0, None, 0.055),
    )),
    # 接 ash_fall 的细颗粒底声，三颗砂砾的密度与响度逐渐减低，尾段散尽。
    "Moonwatch/sfx_mw_ash_settle.wav": (3, -30.47, 0, (
        (0, "loop_rain", -2, 6200, 3, 3.37, 2.5),
        (0.015, "v1_noise_02", -9, 4200, 0, None, 0.055),
        (0.12, "v2_air_01", -5, 5700, 1.89, 0.6, 1.1),
        (0.07, "v2_stones_03", -5, 3500, 0, None, 0.055),
        (0.52, "v2_stones_01", -8, 3200, 0, None, 0.055),
        (1.29, "v2_stones_02", -14, 2600, 0, None, 0.055),
    )),
    # 药捻起头发脆，前后两段细爆裂，末尾在坍塌前 40 ms 收干净。
    "Moonwatch/sfx_mw_quarry_fuse.wav": (2, -27.23, 0, (
        (0, "fw_02", 0, 9000, 0, None, 0.055),
        (0.83, "fw_03", 1, 8200, 0.71, 0.38, 0.11),
        (0.016, "loop_rain", -4, 6500, 1.94, 2.87, 0.18),
        (1.18, "v2_air_02", -4, 6700, 0.79, 0.09, 0.06),
    )),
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


def render_recordings(sources, wanted):
    """录音按表中动作时刻入轨。每个动作保留独立起落，不复用同一段叠层。"""
    from functools import lru_cache
    from io import BytesIO
    from zipfile import ZipFile
    from scipy.signal import butter, sosfilt

    @lru_cache(maxsize=None)
    def original(key):
        relative, digest, _ = SOURCES[key]
        path = next((root / relative for root in sources if (root / relative).is_file()), None)
        if path is None:
            raise SystemExit("缺录音原件 " + relative)
        raw = path.read_bytes()
        if hashlib.sha256(raw).hexdigest() != digest:
            raise SystemExit("录音原件 sha256 不符 " + relative)
        return raw

    @lru_cache(maxsize=None)
    def decode(key):
        archive, file, digest, _ = RECORDINGS[key]
        if archive:
            raw = original(archive)
            if file:
                with ZipFile(BytesIO(raw)) as z:
                    raw = z.read(file)
        else:
            raw = (OUT / file).read_bytes()
        if hashlib.sha256(raw).hexdigest() != digest:
            raise SystemExit("剪辑底本 sha256 不符 " + key)
        decoded = subprocess.run(["ffmpeg", "-v", "error", "-i", "pipe:0", "-ac", "1",
                                  "-ar", str(RATE), "-f", "f32le", "pipe:1"],
                                 input=raw, capture_output=True, check=True)
        return np.frombuffer(decoded.stdout, "<f4").astype(float)

    for name, (duration, target, overlap, parts) in RECORDED.items():
        if not wanted(name):
            continue
        out = np.zeros(round((duration + overlap) * RATE))
        for at, key, relative, cutoff, length, start, fade in parts:
            # 留住起音前的 4 ms。连续底噪另给起止，长衔接两头都做淡变。
            if start is None:
                start = RECORDINGS[key][3]
                preroll = min(.004, start, at)
                at, start = at - preroll, start - min(start, .004)
            data = decode(key)
            begin = round(at * RATE)
            n = min(len(out) - begin, round(length * RATE) if length else len(data))
            first = round(start * RATE)
            x = data[first:first + n]
            if (length and len(x) < n - 2) or len(x) < .01 * RATE:
                raise SystemExit(f"{name} 的 {key} 裁切越界")
            if cutoff:
                x = sosfilt(butter(2, cutoff, fs=RATE, output="sos"), x)
            x = ends(x, min(fade, len(x) / RATE * .45))
            if begin and fade >= .2:
                head = min(len(x) // 3, round(min(.5, fade / 2) * RATE))
                x[:head] *= np.linspace(0, 1, head)
            gain = 10 ** ((relative - loudness(x)) / 20)
            out[begin:begin + len(x)] += x * gain
        x = looped(out, overlap) if overlap else ends(out, .008)
        write(name, x, target - loudness(x))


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
    render_recordings(sources, wanted)


def expected():
    """成品 -> (时长, 响度, 是不是循环)。"""
    rows = {name: (stop - start, target, False) for name, (_, start, stop, _, target) in TAKES.items()}
    rows.update({name: (seconds, target, False) for name, (seconds, _, target, _) in STRIKES.items()})
    rows.update({name: (stop - start - overlap, target, True) for name, (_, start, stop, overlap, target) in LOOPS.items()})
    rows.update({name: (duration, target, bool(overlap)) for name, (duration, target, overlap, _) in RECORDED.items()})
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
        peak, loud = db(np.abs(y).max()), loudness(y, seconds if name in LOOPS else SPAN)
        print("%-34s %5.2f 秒  峰值 %6.1f  响度 %6.1f%s" % (name, seconds, peak, loud, "（循环，整段平均）" if name in LOOPS else ""))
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
        raise SystemExit("地图录音不合格：\n  " + "\n  ".join(bad))
    print("地图录音 %d 段合格" % len(rows))


def main():
    parser = argparse.ArgumentParser(description="末班、潮闸镇、天空岛头目与望月川的录音")
    parser.add_argument("--src", type=Path, nargs="+", help="素材目录，可以给几个")
    parser.add_argument("--only", nargs="+", help="只重做这几个文件（只写文件名）")
    parser.add_argument("--check", action="store_true", help="只检查成品")
    parser.add_argument("--recorded", action="store_true", help="只剪共用回执、望月川动作组")
    args = parser.parse_args()
    if args.recorded:
        if args.only:
            parser.error("--recorded 与 --only 二选一")
        args.only = [Path(key).name for key in RECORDED]
    if not args.check:
        if args.src is None:
            parser.error("生成要给 --src；只检查用 --check")
        build(args.src, args.only)
    check()


if __name__ == "__main__":
    main()
