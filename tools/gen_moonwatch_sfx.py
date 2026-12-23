#!/usr/bin/env python3
"""望月川音效。固定逐文件种子，纯计算合成，单声道 32 kHz / PCM16。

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
        ("tailwater_loop", 12, -31, "扩充 §10", "尾水翻滚，导流洞预警时可放远处水声"),
        ("reed_flock", 3.6, -24, "扩充 §10", "踏芦苇惊起水鸟，拍翅后散开"),
        ("rollcall", 2.9, -22, "扩充 §2.1、§10", "报数喇叭先响双音，再进含混号召。洞内泄洪广播可复用"),
        ("radio_reply", 1.2, -25, "扩充 §2.1、W 招牌", "岗哨应声、替岗确认。西区追迹 30 秒后对讲机叫援也用这一条"),
        ("siren_random", 45, -21, "扩充 §10 · FX-03", "随机泄洪长笛，红灯转动全程。尾 10 秒改急促双拍"),
        ("siren_manual", 20, -21, "扩充 §10 · FX-03", "手动泄洪长笛，短起音，尾 10 秒同样催促"),
        ("power_on", .4, -21, "扩充 §10 · FX-01、18", "开关柜合闸 0.02 秒。西南总闸也用"),
        ("pole_relay", .5, -28, "FX-01", "逐杆送电，0.03 秒瓷瓶继电器弹跳"),
        ("switch_alarm", 4, -22, "定稿 招牌机制 · 送电", "开关站召回警铃，独立于泄洪长笛"),
        ("lamp_click", .3, -26, "扩充 §2.2、§10 · FX-01、07、16", "探照灯开灯咔哒，单盏工灯、沙盘灯和展厅应急灯复用，0.02 秒"),
        ("lamp_break", 1.2, -22, "扩充 §10 · FX-07", "灯头玻璃碎裂，0.02 秒起爆，碎片陆续落地"),
        ("crane_chain", 3.2, -23, "扩充 §10、定稿 爆点 · FX-05", "门机收链，40 秒进度中每 5 秒与门机铃一起触发，停机暂停，约 40 m"),
        ("crane_bell", 1.85, -24, "扩充 §10、定稿 爆点 · FX-05", "门机双锤警铃，每 5 秒一组"),
        ("lift_crank_loop", 4, -22, "扩充 §10、定稿 招牌机制 · A-05", "手摇电梯摇把带齿轮，每 0.8 秒一圈，摇 20 秒，约 25 m"),
        ("lift_gate", 1, -26, "定稿 出生与撤离 · A-05", "工业电梯剪式门伸缩至闩锁"),
        ("arrival_bell", 1.7, -26, "扩充 §4.2、§8、§10", "电梯到站、钟姨手铃、片尾、到站铃单声。计 1–4 人逐声触发"),
        ("arrival_peal", 2.55, -26, "扩充 §4.2、§10", "到站铃至少 5 人连响，同一铜铃"),
        ("mixer_loop", 8, -19, "定稿 每趟的变化 · 拌合站", "开工时搅拌机转筒与碎石，限 15 m 内遮蔽脚步"),
        ("ferry_call", 2.7, -23, "定稿 每趟的变化 · 渡船", "码头摇铃叫船，约 30 m"),
        ("blade_charge_loop", .8, -26, "扩充 §5.1、§10 · FX-08", "闸刀蓄电，按住每 0.8 秒一轮，松手即收"),
        ("blade_arc", 2.8, -21, "扩充 §10 · FX-08", "闸刀砸地电弧，冲击 0.03 秒，火星渐疏"),
        ("arc_jump", .86, -24, "扩充 §5.1 · FX-08", "跳电 0.03 秒，0.26 秒后残电 0.6 秒，湿身共用"),
        ("water_jet_loop", 3, -24, "扩充 §5.2、§10 · FX-09", "泄压水枪喷流，随喷流开关，最多连喷 6 秒"),
        ("water_refill", 2.4, -28, "扩充 §5.2、§10", "松手 3 秒后水罐开始回水，低泡音渐高"),
        ("water_hit", .7, -27, "FX-09", "喷流击中，0.02 秒溅开，连续命中限频"),
        ("water_empty", .8, -27, "FX-09", "水罐见底，喷余气再滴水"),
        ("soaked", 4, -34, "FX-10", "湿身状态零星滴水，一次播完"),
    ],
    "坝区 · 大场面与厂房": [
        ("spillway", 3, -21, "定稿 爆点 · FX-02、A-04", "单孔开闸，按 0、2、4 秒分孔启动，渗水后 1.25 秒白水砸落"),
        ("rapids_loop", 10, -27, "定稿 爆点 · FX-02、11", "泄洪急流，3 秒起手后接。洪峰期间按水面分区播，避免按粒子叠放"),
        ("tunnel_flood", 2.4, -21, "定稿 副图·导流洞 · FX-11", "洞内洪峰推进，0.08 秒起冲，之后接急流"),
        ("moon_drop", 3.1, -22, "定稿 爆点 · FX-04", "假月亮断缆 0.02 秒，隆隆预警，2 秒砸地"),
        ("moon_roll_loop", 4, -24, "定稿 爆点 · FX-04", "落地后竹篾壳滚动，跟随球心至入水"),
        ("moon_wall", 1.5, -21, "定稿 爆点 · FX-04", "撞穿道具仓板墙，0.04 秒断木"),
        ("moon_splash", 2.5, -21, "定稿 爆点 · FX-04", "冲入浅滩，0.06 秒撞水"),
        ("box_rise", 2, -24, "定稿 爆点 · FX-05", "门机铁箱出水 0.06 秒，淋水回落"),
        ("box_land", 1, -22, "定稿 爆点 · FX-05", "铁箱落坝顶 0.03 秒"),
        ("rotor_drop", 3.3, -21, "定稿 专属 Boss · FX-06a", "行车三拍警铃持续 1.5 秒，接转子砸地与碎石"),
        ("jet_sweep", 2.35, -22, "定稿 专属 Boss · FX-06b", "水线预警 1 秒，水柱扫 1.35 秒"),
        ("blackout", 3, -23, "定稿 专属 Boss · FX-06c、SE 头目", "卫队长拉闸、金喇叭拉总灯，0.02 秒断电，分排熄灯。来电另触发灯响"),
        ("siege", 6.4, -21, "定稿 内层地图 · FX-12", "窗缝出现光束时，厂外警铃与包围喊话"),
        ("projector_loop", 4.8, -32, "定稿 画风与声音 · FX-13、A-06", "老放映机片盘与快门，影子戏也有，随机器停转"),
        ("film_break", 1, -26, "定稿 画风与声音 · A-06", "片盘卡停，胶片拍打"),
    ],
    "西 · 水泥厂与地下输料廊道": [
        ("silo_valve", .55, -22, "W 爆点 · FX-14", "放灰预警，0.02 秒阀门闷响，仓体震动"),
        ("ash_fall", 2, -22, "W 爆点 · FX-14", "与阀门同时起，0.55 秒灰柱触地"),
        ("ash_settle", 3, -32, "W 爆点 · FX-14", "60 秒灰幕末 3 秒，颗粒落平"),
        ("ash_step", .43, -27, "W 招牌 · FX-25", "踩灰单步，跟脚共用。已有脚步时仅作细砂层"),
        ("guard_call", 1.4, -23, "W 招牌、SW 敌人、S 招牌与头目", "发现新脚印、了望员示警、集市警告、清场喝声，复用无词呼声"),
        ("cement_bag", 8, -23, "W 头目 · FX-19a", "白头翁水泥纸袋 0.04 秒砸地爆开，散灰随雾渐弱"),
        ("shovel", .9, -24, "W 头目", "灰铲扫过，扇面预警 0.8 秒结束再触发"),
        ("kiln_loop", 12, -33, "W 画面与声音", "回转窑低频轮转，半血抬高转动层"),
        ("ash_wind_loop", 12, -35, "W 画面与声音、爆点", "灰地沙沙风，60 秒灰幕可轻抬一层"),
        ("kiln_fire_loop", 8, -28, "W 画面与声音、头目 · FX-19b", "开窑后窑火轰声和炉渣"),
        ("quarry_fuse", 2, -25, "W 头目 · FX-24", "爆破手台阶引线，2 秒后接坍塌"),
        ("quarry_collapse", 6, -21, "W 头目 · FX-24、B-20", "引线燃尽立即炸塌，0.8 秒碎石坍落，残尘共 6 秒"),
        ("safe_dial", .5, -24, "W 搜刮与大奖", "保险柜拨号咔哒，8 秒内每 2 秒一下，约 20 m"),
        ("crusher_loop", 4.8, -23, "W 副图、总纲 八 · B-16", "破碎机张合，每 2.4 秒一击，合颚在 1.2、3.6 秒"),
        ("belt_loop", 4, -30, "W 副图、总纲 八", "输送带空转与托辊"),
        ("belt_ride_loop", 4, -23, "W 副图、总纲 八", "骑上带子叠加受重拍击，约 25 m，离带停"),
    ],
    "西南 · 林场与树上栈道": [
        ("pen_alarm", 2, -21, "SW 爆点 · FX-18", "总闸合闸后警铃 2 秒，配撞栏和兽吼"),
        ("pen_rattle", 2, -25, "SW 爆点、敌人", "兽群躁动撞栏，日常看守敲栏可低电平触发"),
        ("pen_open", 1, -28, "SW 招牌、爆点 · FX-18", "单栏弹开，0.03 秒。全开时六门各一份，按距离和并发衰减"),
        ("cold_unlock", 3, -25, "SW 爆点 · FX-18", "冷库电磁锁断电 0.18 秒松脱，冷气外泄"),
        ("cold_pry", 10, -23, "SW 搜刮与大奖", "替代开法，撬锁全程铁器摩擦，约 15 m，中断即收"),
        ("herd", 5, -23, "SW 画面与声音、定稿 兽群过坝", "冲栏群蹄由近至远，过坝也可用"),
        ("beast", 2.15, -26, "SW 画面与声音、定稿 兽群过坝", "林场兽吼，入栏或过坝时点放"),
        ("forest_birds", 4.8, -30, "SW 画面与声音、爆点", "林鸟短鸣，开栏时叠芦苇惊鸟的拍翅"),
        ("bandsaw_loop", 6, -28, "SW 地标与楼、画面与声音", "锯木厂大棚带锯空转"),
        ("bridge_step", .65, -25, "SW 树上盗猎栈道、总纲 八", "木桥单步，绳结吱响，约 15 m，跑动增加频次和电平"),
        ("bridge_snap", 1.8, -22, "SW 头目 · FX-20a", "吊桥 0.03 秒绳索崩断，桥板散落"),
        ("lasso_spin", 1, -24, "SW 头目 · FX-20a、B-02", "甩圈预警 1 秒，两圈"),
        ("lasso_yank", .85, -22, "SW 头目 · FX-20a", "套中触发，0.02 秒拽紧，打空不响"),
        ("lasso_hoist", 1.5, -25, "SW 头目 · FX-20a", "半血悬吊时麻绳受力摩擦"),
        ("lamp_fire", 6, -25, "SW 头目", "套索煤油灯落地破裂后燃 6 秒"),
        ("saw_sweep", 1.05, -22, "SW 头目 · FX-20b", "锯工预警 1 秒后挥大锯，0.02 秒切入"),
        ("bone_whistle", 1, -23, "SW 头目 · B-09", "哨子吹骨哨，颤音下滑"),
        ("trap_snap", .3, -22, "SW 招牌、头目 · FX-27a", "捕兽夹咬合 0.01 秒，掉落物和场景共用"),
    ],
    "南 · 赶场老街与人防地道": [
        ("cracker_fuse", 3, -23, "S 爆点 · FX-15", "千响挂鞭引信爬升 3 秒"),
        ("crackers", 30, -16, "S 爆点 · FX-15", "引信结束即连响 30 秒，四段递进，覆盖整次事件"),
        ("roof_step", .4, -25, "S 地标与楼、头目 · FX-21b", "屋顶瓦响 0.02 秒，约 12 m。飞猫扑前按脚步先后渐强放三下"),
        ("pounce_land", .9, -23, "S 头目 · FX-21b", "飞猫扑落 0.03 秒，套索坠地也可复用"),
        ("gong", 2.35, -22, "S 头目 · FX-21a、B-04", "坐地虎铜锣，0.02 秒起。对每次敲中放一次，共三下"),
        ("table_flip", 1.1, -23, "S 头目 · FX-21a", "翻八仙桌，0.05 秒离地，0.6 秒磕地"),
        ("table_break", 1.4, -22, "S 头目 · FX-21a", "0.03 秒榫卯碎，瓷片散开"),
        ("tea_doors", 2.4, -23, "S 头目", "清场喝声后，茶馆门板依次合上"),
        ("stage_opera", 14, -18, "S 头目、NPC 与支线·赶大集", "清场和赶大集戏台唱段，近处锣鼓和无词拖腔，限场内触发一次"),
        ("air_drill", 40, -16, "S 副图、总纲 八", "人防地道广播室 40 秒防空演习，号音、含混扩音和解除提示"),
        ("market_loop", 18, -35, "S 画面与声音", "集市人群低声与远处叫卖，低于脚步，夜里降低"),
        ("river_loop", 12, -34, "S 画面与声音", "老街河水，浅滩碎波"),
        ("dog", 2.6, -28, "S 画面与声音", "夜里远犬间歇吠叫"),
        ("story_block", .7, -25, "S NPC 与支线", "说书先生讲见闻，醒木落桌"),
    ],
    "东南 · 游客中心、坝史馆与地下库房": [
        ("model_intro", 3, -21, "SE 爆点 · FX-16", "沙盘预警，喇叭先滋响再放开头短乐"),
        ("model_tour", 40, -18, "SE 爆点 · FX-16", "接短乐播放 40 秒大声讲解，无词扩音，随演示停止"),
        ("model_gate", .85, -28, "SE 爆点 · FX-16", "沙盘单孔小闸门，0.12 秒起水，三孔分别触发"),
        ("model_water_loop", 8, -27, "SE 爆点 · FX-16", "小水沿河道流，演示 40 秒到点收"),
        ("auto_guide_loop", 19, -34, "SE 画面与声音", "大厅自动讲解循环，音色较远，无开头短乐"),
        ("aircon_loop", 10, -36, "SE 画面与声音", "展厅空调送风与风扇"),
        ("tripwire", .5, -25, "SE 招牌 · FX-22b", "红外线碰线 0.01 秒，配触发闪烁"),
        ("wire_set", 1.4, -27, "SE 头目 · B-10", "布线师傅支架落地、拉线、搭扣"),
        ("shutter_down", 1.3, -23, "SE 招牌 · B-19", "卷帘电机带门片快速下落，1 秒落底。首见演示半途停"),
        ("shutter_up", 4, -26, "SE 招牌 · B-19", "锁 30 秒后升起，首见演示按剩余行程截取"),
        ("shelf_crank", 3, -22, "SE 副图、总纲 八 · B-17", "手摇密集架 3 秒转 6 圈，约 15 m，保安共用"),
        ("megaphone", 1.65, -21, "SE 头目 · FX-22a", "举喇叭反馈啸叫 0.8 秒后喊出，后段 0.85 秒"),
        ("queue_whistle", 1.35, -23, "SE 头目", "金喇叭招保安排队，两声哨"),
        ("locator", 2.5, -22, "SE 头目", "金喇叭登场和黑馆报位置，断电另触发 blackout"),
        ("guide_horn", .6, -23, "SE 头目 · FX-27b", "玩家讲解喇叭短喊 0.02 秒"),
        ("coach_start", 1, -22, "SE 头目 · FX-26", "大巴柴油机 0.08 秒点火"),
        ("coach_idle_loop", 6, -29, "SE 头目 · FX-26", "0.75 秒起怠速，最多 60 秒，司机被拽下即收"),
        ("coach_horn", 3.8, -20, "SE 头目", "发动同时大巴喇叭长鸣"),
        ("coach_leave", 4, -24, "SE 头目", "司机开走时升挡、远去"),
        ("stamp", .44, -28, "SE NPC 与支线", "五区景点铁皮章箱，盖章一次"),
    ],
    "东 · 测月站与地下观测室": [
        ("laser", 7.5, -24, "E 爆点 · FX-17", "电机嗡鸣加速预警 1.5 秒，机械扫光 6 秒"),
        ("laser_flash", .7, -26, "E 爆点 · FX-17", "扫到时 0.02 秒闪鸣，眩光维持期不重复"),
        ("station_alarm", 3.6, -22, "E 招牌、NPC 与支线", "正门、墙头报警，老电解除相应段时停"),
        ("dish_loop", 10, -34, "E 画面与声音", "天线旋转嗡声，转轴轻颤"),
        ("current_loop", 8, -36, "E 画面与声音", "站内电流底噪与接点杂音"),
        ("wall_wind_loop", 14, -35, "E 画面与声音", "墙头过风和间歇风哨"),
        ("range_tube_loop", 12, -36, "E 画面与声音、副图", "测距筒低频，观测室向下逐层收其余环境层"),
        ("station_radio", 1.2, -23, "E 头目 · B-11", "信号员每 45 秒广播报点，先发三音"),
        ("dome", 3, -26, "E 头目 · B-18", "圆顶开合、半血每 15 秒转一格"),
        ("mark", 1.5, -27, "E 头目 · FX-23a", "绿点预警，末 0.3 秒收紧"),
        ("flare", 1.55, -22, "E 头目、定稿 另一支行动队 · FX-23b", "望舒照明弹飞行，行动队绿色信号弹升空复用。按出手帧触发"),
        ("flare_burn", 12, -27, "E 头目 · FX-23b", "望舒照明弹落地 0.02 秒燃起，持续 12 秒。绿色信号弹不用"),
    ],
    "田里、井边和土地庙": [
        ("leaves", .7, -30, "田野内容 2026-12-22 · 藏身与采摘", "拨开玉米、茶垄或芦苇，每走 1.5 m 一声，摘东西时共用"),
        ("well_drink", 1.9, -27, "田野内容 2026-12-22 · 老井与水缸", "水瓢入水 0.05 秒，提起滴落，0.9 秒起咽两口"),
        ("offering", 2.2, -30, "田野内容 2026-12-22 · 土地庙", "供品搁上石台 0.04 秒，香灰簌簌落，庙后草动"),
        ("cans", 1.5, -23, "田野内容 2026-12-22 · 铁丝网", "铁丝一颤 0.01 秒，几只空罐头先后相撞"),
    ],
    "坝顶溜索与地下摄影棚": [
        ("zip_latch", .48, -23, "定稿 坝顶溜索 · B-21", "挂上滑车金属扣响，读条完成时"),
        ("zip_ride", 4, -18, "定稿 坝顶溜索 · FX-28", "跟滑车 4 秒，启动前 0.3 秒咬缆，长尖啸，约 40 m"),
        ("zip_brake", .8, -21, "定稿 坝顶溜索 · FX-28", "到终点时触发，前 0.3 秒急刹"),
        ("flat_fall", 2, -22, "定稿 副图·片场地下摄影棚 · FX-29", "景片触地时木框拍地，布面哗啦，碎木滚落"),
        ("studio_fan_loop", 12, -35, "定稿 副图·片场地下摄影棚、交接稿", "内景棚老通风机轴承低鸣"),
        ("darkroom_drip", 2.25, -32, "定稿 副图·片场地下摄影棚、交接稿", "暗房水滴，间歇点放"),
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
    elif k in ("tailwater_loop", "rapids_loop", "river_loop", "water_jet_loop", "model_water_loop"):
        depth, bubbles, flutter = {
            "tailwater_loop": (57, 41, 2.2), "rapids_loop": (115, 86, 4.1),
            "river_loop": (205, 65, .88), "water_jet_loop": (347, 146, 14),
            "model_water_loop": (489, 108, 7)}[k]
        s.bed(depth, 4 * depth, .78, 11, flutter)
        s.bed(depth * 2, 3400 + depth * 8, .42, 22)
        s.grit(0, s.length, int(bubbles * s.length), 580 + depth * 2, .83, "water", .05)
        if k == "water_jet_loop":
            s.tone(0, s.length, [739, 713, 761, 706], .28, (1, .29), pulse=28)
            s.bed(4900, 10500, .32)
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
    elif k in ("power_on", "pole_relay", "lamp_click"):
        at, f, buzz = {"power_on": (.02, 99, .74), "pole_relay": (.03, 391, .47),
                       "lamp_click": (.02, 654, .15)}[k]
        s.hit(at, f, 1, 20, 6450)
        s.hit(at + .048, f * 1.54, .63, 42)
        s.grit(at, .18, 26, 3210, buzz)
        s.tone(at, s.seconds, [111, 100], buzz, (1, .52, .16, .08), decay=8)
        s.ring(at, f * 3, 24, .35)
    elif k in ("switch_alarm", "pen_alarm"):
        f = 689 if k == "switch_alarm" else 1210
        for i, t in enumerate(np.arange(.015, s.seconds - .04, .16 if f == 689 else .113)):
            s.ring(t, f * (1 + .017 * (i % 2)), 7.4, .92 - .13 * (i % 3))
            s.hit(t, 317, .4, 37)
        s.distant()
    elif k in ("lamp_break", "lamp_fire"):
        s.hit(.02, 216, .9, 29, 8400)
        s.grit(.02, .3, 34, 3730, .34, "metal")
        s.grit(.23, .83, 48, 2210, .31, "metal")
        s.noise(.02, .34, 650, 9100, .51, decay=12)
        if k == "lamp_fire":
            s.noise(.13, 5.84, 74, 480, [.98, .34, .45, .38, .2], .24, .55, pulse=5.52)
            s.grit(.14, 5.78, 214, 2530, .51)
    elif k == "crane_chain":
        s.noise(0, 3.2, 61, 344, .28, .06, .52, pulse=9)
        for i in range(22):
            t = .022 + i * .124 + s.r(-.008, .008)
            f = s.r(690, 880)
            s.hit(t, f * .35, .72, 21)
            s.ring(t + .017, f, 13, .67)
            s.ring(t + .045, f * 1.65, 18, .43)
        s.distant()
    elif k in ("arrival_bell", "arrival_peal", "crane_bell", "ferry_call"):
        f, times, decay = {
            "arrival_bell": (963, [.01], 3.55), "arrival_peal": (963, [.01, .17, .32, .46, .61, .79, 1], 3.55),
            "crane_bell": (542, [.01, .38], 3.3), "ferry_call": (716, [.02, .43, .64, 1.11], 3.15)}[k]
        for i, t in enumerate(times):
            s.ring(t, f, decay, 1 - .21 * (i % 2), (1, 1.99, 2.48, 3.09, 4.28, 5.86))
            s.ring(t + .003, f * 1.004, decay * 1.4, .36)
            s.hit(t, 365, .15, 48)
    elif k == "lift_crank_loop":
        s.motor(97, .36, 1.25)
        for i in range(5):
            t = .24 + .8 * i
            s.tone(t, .46, [420, 677, 553], .45, (1, .26), .06, .19, pulse=31)
            for j in range(8):
                u = t + .1 * j
                s.hit(u, s.r(153, 195), 1.2 if not j else .6, 34, 4950)
                s.ring(u + .019, s.r(600, 752), 28, .53)
    elif k == "mixer_loop":
        s.motor(95, .62, .75)
        s.bed(175, 2600, .42, 24, .75)
        s.grit(0, s.length, 95, 248, .75, "wood", 0)
        for t in np.arange(.4, 8, 4 / 3):
            s.noise(t, .88, 250, 4900, .36, .31, .4)
            s.ring(t, 312, 5, .41)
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
    elif k in ("water_refill", "water_empty", "water_hit"):
        if k == "water_refill":
            s.hit(.02, 361, .43, 26)
            s.water(.08, 2.15, .38, 104)
            s.tone(.11, 2.2, [217, 278, 406, 433], .27, (1, .29), .12, .17, pulse=5.4)
            s.hit(2.22, 251, .37)
        elif k == "water_empty":
            s.noise(.02, .4, 360, 5500, .46, decay=6)
            s.tone(.085, .26, [397, 128], .38, (1, .26), release=.11)
            s.grit(.33, .36, 4, 834, .77, "water")
        else:
            s.noise(.02, .4, 242, 3320, .89, decay=8)
            s.water(.02, .68, .42, 312)
    elif k in ("soaked", "darkroom_drip"):
        times = [.11, .34, .87, 1.12, 1.93, 2.54, 3.28] if k == "soaked" else [.03, .74, .87]
        for t in times:
            f = s.r(554, 1250)
            s.tone(t, .147, [f * .58, f * 1.36, f * 1.52], .8, (1, .29), decay=29)
            s.noise(t, .14, 520, 3350, .27, decay=36)
        if k == "darkroom_drip":
            s.ring(.034, 372, 3.45, .24)
            s.distant(((.048, .44), (.106, .28), (.19, .19), (.33, .13)))
    else:
        return False
    return True



def plant(k, s):
    if k in ("spillway", "tunnel_flood", "moon_splash", "box_rise"):
        at, hz = {"spillway": (1.25, 70), "tunnel_flood": (.08, 90),
                  "moon_splash": (.06, 159), "box_rise": (.06, 241)}[k]
        if k == "spillway":
            s.tone(.015, 1.35, [81, 122, 112], .61, (1, .34, .22), .05, .19, pulse=8)
            s.noise(.021, 1.58, 460, 3730, [.02, .16, .46], .19, .13)
        if k == "box_rise":
            s.ring(at, 295, 5, .44)
        s.noise(at, .95, 48, 299, 1, .005, .26, 2.3)
        s.water(at, s.seconds - at, .46, hz)
        s.grit(at + .08, s.seconds - at - .16, 191, hz * 6, .65, "water")
        if k == "tunnel_flood":
            s.distant(((.062, .51), (.185, .39), (.353, .24)))
    elif k == "moon_drop":
        for at in (.02, .21, .45):
            s.ring(at, s.r(411, 708), 12, .68, bend=.64)
            s.noise(at, .28, 740, 5300, .61, decay=15)
        s.noise(.05, 2.2, 48, 274, [.03, .11, .38, .8], .16, .19, pulse=8)
        s.hit(2, 61, 2, 6, 1660)
        s.grit(2.02, .86, 33, 363, .62, "wood")
    elif k == "moon_roll_loop":
        s.bed(53, 246, .77, 12, 2)
        s.bed(328, 1367, .31, 22)
        s.grit(.013, s.length, 74, 337, .66, "wood", 0)
        for at in (.36, 1.36, 2.36, 3.36):
            s.hit(at, 93, .84, 8, 980)
    elif k in ("moon_wall", "table_break", "bridge_snap"):
        at = {"moon_wall": .04, "table_break": .03, "bridge_snap": .03}[k]
        s.hit(at, 79 if k == "moon_wall" else 164, 1.38, 9, 5500)
        s.noise(at, .6, 442, 7560, .66, decay=6)
        s.grit(at, s.seconds * .88, 54 if k == "moon_wall" else 23,
               238 if k == "moon_wall" else 538, 1.31, "wood")
        if k == "table_break":
            s.grit(.09, .94, 28, 2810, .64, "metal")
        elif k == "bridge_snap":
            s.tone(at, .48, [887, 313, 129], .86, (1, .42, .32), release=.32, pulse=18)
            s.hit(.71, 116, 1.1, 9)
            s.hit(1.24, 153, .86, 9)
        else:
            s.hit(.24, 66, 1.25, 6, 1330)
    elif k == "box_land":
        s.hit(.03, 78, 1.43, 13)
        s.ring(.03, 229, 5, .79)
        s.ring(.134, 368, 7, .51)
        s.grit(.12, .72, 21, 723, .28, "water")
    elif k == "rotor_drop":
        for t in (.018, .518, 1.018):
            s.ring(t, 746, 6, .71)
        s.noise(.07, 1.47, 94, 640, [.08, .26, .55], pulse=16)
        s.hit(1.5, 61, 2.1, 6, 5000)
        s.ring(1.5, 178, 3.2, .83)
        s.grit(1.55, 1.33, 88, 344, .84, "wood")
        s.distant()
    elif k == "jet_sweep":
        s.tone(.03, .91, [158, 331, 508], .47, (1, .27), .03, .14)
        s.noise(.12, .95, 420, 6300, [.04, .44], .14, .24)
        s.hit(1, 124, .92, 8, 4860)
        s.water(1, 1.35, .73, 205)
    elif k == "blackout":
        s.hit(.02, 87, 1.28, 15)
        s.tone(.02, 1.5, [223, 142, 51], .67, (1, .5, .22), release=.93)
        for at in (.02, .43, .79, 1.04, 1.41, 1.73, 2.21):
            s.grit(at, .235, 26, 3730, .8 - at * .21)
            s.ring(at, 517, 13, .45 - .14 * at)
        s.distant()
    elif k == "projector_loop":
        s.motor(72, .4, 5)
        for i in range(120):
            at = .22 + i / 25 + s.r(-.001, .001)
            s.noise(at, .022, 770, 4400, .54, .0008, .003, 151)
            s.tone(at, .024, 488 if i % 4 else 591, .46, decay=113, release=.005)
    elif k == "film_break":
        s.hit(.012, 219)
        s.tone(.01, .64, [403, 207, 72], .64, (1, .26, .17), pulse=23)
        for t in (.12, .16, .23, .31, .45, .63, .82):
            s.noise(t, .085, 630, 3910, .47, .008, .05)
    elif k in ("shutter_down", "shutter_up", "lift_gate"):
        stop = {"shutter_down": 1, "shutter_up": 3.77, "lift_gate": .83}[k]
        s.tone(0, stop, [112, 217, 166] if k == "shutter_up" else [219, 154, 120],
               .58, (1, .53, .39, .21), pulse=18)
        s.noise(.015, stop, 265, 3710, .25, .016, .13, pulse=23)
        for t in np.linspace(.03, stop - .09, 9 if k == "lift_gate" else 27):
            s.ring(t, s.r(526, 740) if k != "lift_gate" else s.r(890, 1120), 31, .34)
            s.hit(t, 164, .45, 31)
        s.hit(stop, 89 if k == "shutter_down" else 188, 1.48, 17)
        s.ring(stop + .043, 456, 16, .63)
    else:
        return False
    return True


def west(k, s):
    if k == "silo_valve":
        s.hit(.02, 87, 1.35, 13, 840)
        s.ring(.024, 151, 9, .42)
        s.noise(.05, .46, 55, 165, .53, decay=4, pulse=18)
    elif k == "ash_fall":
        s.noise(.015, .56, 318, 2550, [.02, .19, .63], .07, .084)
        s.hit(.55, 57, .95, 7, 952)
        s.noise(.55, 1.45, 101, 1810, [.81, .43, .23, .11], release=.42)
        s.grit(.66, 1.27, 87, 2112, .34)
    elif k in ("ash_settle", "ash_step", "ash_wind_loop"):
        if k == "ash_wind_loop":
            s.bed(324, 1470, .46, 13)
            s.bed(1520, 6760, .24, 16)
            s.grit(0, s.length, 312, 3700, .37, fade=0)
        elif k == "ash_step":
            s.hit(.012, 127, .51, 31, 1640)
            s.noise(.027, .33, 846, 3932, [.22, .53, .19], .06, .18)
            s.grit(.031, .33, 19, 3341, .22)
        else:
            s.noise(0, 3, 320, 2300, .32, .24, .94, decay=.49)
            s.grit(.01, 2.87, 143, 3114, .31)
    elif k == "guard_call":
        s.murmur(.01, 1.12, .93, 162)
        s.distant(((.078, .35), (.23, .15)))
    elif k == "cement_bag":
        s.hit(.04, 83, 1.8, 14, 1113)
        s.noise(.04, .56, 1250, 5200, .91, decay=9)
        s.grit(.05, .64, 35, 2134, .72)
        s.noise(.08, 7.9, 221, 1680, [.56, .21, .07, .04], .076, 1.71, decay=.23)
    elif k == "shovel":
        s.noise(.01, .58, 310, 2430, .73, .24, .25)
        s.ring(.29, 495, 8, 1.05, bend=.9)
        s.grit(.3, .46, 28, 2333, .43)
    elif k == "kiln_loop":
        s.motor(61, .93, .5)
        for t in np.arange(.38, 12, 2):
            s.noise(t, .7, 72, 373, .49, .2, .41)
            s.ring(t + .1, s.r(152, 170), 5, .2)
    elif k == "kiln_fire_loop":
        s.bed(49, 256, .8, 13, 4.3)
        s.bed(201, 1802, .41, 42)
        s.grit(0, s.length, 118, 1300, .74, fade=0)
    elif k in ("quarry_fuse", "cracker_fuse"):
        s.noise(0, s.seconds, 1464, 8150, [.17, .22, .52], .04, .022, pulse=22)
        s.grit(.005, s.seconds, round(s.seconds * 94), 3714, .78, fade=.06)
        if k == "quarry_fuse":
            s.tone(.08, 1.89, [1134, 788], .28, (1, .36), pulse=9)
        else:
            s.noise(.12, 2.85, 730, 1770, [.04, .32], .12, .04, pulse=14)
    elif k == "quarry_collapse":
        s.noise(0, 1.85, 40, 149, 1.46, .002, .43, 3.2)
        s.noise(0, .92, 225, 4100, 1.55, .0005, .24, 9.31)
        s.hit(.008, 68, 1.82, 5, 2900)
        for t in (.142, .214, .35, .486, .686, .795):
            s.hit(t, s.r(73, 163), .94, 12)
        s.grit(.27, 4.45, 147, 296, .65, "wood")
        s.noise(.45, 5.5, 244, 1230, .41, .16, 1.2, .47)
        s.distant(((.132, .37), (.285, .24), (.541, .14)))
    elif k == "safe_dial":
        for i in range(5):
            s.ring(.017 + i * .048, 1117, 55, .35)
        s.hit(.268, 295, 1.08, 29, 5700)
        s.ring(.274, 823, 22, .58)
    elif k == "crusher_loop":
        s.motor(78, .46, 3.75)
        for at in (1.2, 3.6):
            s.tone(at - .77, .75, [274, 529, 332], .37, (1, .22), .14, .08, pulse=41)
            s.hit(at, 62, 1.91, 7, 2970)
            s.ring(at, 183, 5, .74)
            s.grit(at + .04, .67, 35, 313, .71, "wood")
            s.noise(at + .62, .68, 365, 2312, .24, .19, .33)
    elif k in ("belt_loop", "belt_ride_loop"):
        if k == "belt_loop":
            s.motor(107, .63, 5)
            s.bed(279, 1374, .31, 23)
            for t in np.arange(.25, 4, .4):
                s.ring(t, s.r(450, 492), 23, .34)
        else:
            s.bed(94, 471, .51, 29, 10)
            for t in np.arange(.24, 4.15, .2):
                s.hit(t, s.r(86, 132), .91, 31)
                s.noise(t + .038, .127, 330, 2430, .32, .018, .08)
    else:
        return False
    return True



def forest(k, s):
    if k in ("pen_open", "cold_unlock", "trap_snap"):
        at, f = {"pen_open": (.03, 276), "cold_unlock": (.18, 139), "trap_snap": (.01, 501)}[k]
        s.hit(at, f, 1.2, 23, 6740)
        s.ring(at, f * 2, 14, .87)
        if k == "pen_open":
            s.tone(.05, .51, [453, 932, 701], .58, (1, .38), pulse=33)
            s.hit(.56, 146, .88, 22)
            s.ring(.58, 431, 10, .58)
        elif k == "cold_unlock":
            s.noise(.23, 2.73, 354, 5130, .43, .23, 1.12, .39)
            s.tone(.11, .29, [205, 71], .42, (1, .33))
        else:
            s.hit(.056, 226, .74, 29)
            s.ring(.056, 1403, 36, .56)
    elif k == "pen_rattle":
        for at in (.04, .32, .711, .872, 1.24, 1.52, 1.72):
            s.hit(at, 88, .91)
            s.ring(at, s.r(289, 369), 15, .84)
            s.grit(at, .18, 6, 938, .41, "metal")
    elif k == "cold_pry":
        for i in range(15):
            at = .034 + i * .64
            s.hit(at, s.r(201, 391), .88, 27)
            s.ring(at, s.r(722, 1120), 12, .57)
            s.noise(at + .08, .48, 734, 4134, .27, .12, .12, pulse=s.r(26, 55))
            s.tone(at + .08, .38, s.r(391, 924, 3), .33, (1, .38, .13), .12, .13, pulse=27)
        s.hit(9.78, 184, 1.11)
    elif k == "herd":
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
    elif k in ("bridge_step", "roof_step", "pounce_land", "story_block"):
        at, hz = {"bridge_step": (.02, 172), "roof_step": (.02, 359),
                  "pounce_land": (.03, 89), "story_block": (.02, 476)}[k]
        s.hit(at, hz, 1.13, 22, 4360)
        if k == "bridge_step":
            s.tone(.034, .45, [267, 511, 453], .56, (1, .24), .09, .13, pulse=31)
            s.ring(.094, 129, 12, .63)
        elif k == "roof_step":
            s.ring(.027, 1154, 23, .86, (1, 1.63, 2.74))
            s.grit(.07, .23, 7, 1788, .53, "metal")
        elif k == "pounce_land":
            s.hit(.103, 119, .66, 21)
            s.noise(.088, .62, 214, 1741, .4, decay=5)
        else:
            s.ring(.02, 722, 27, .92, (1, 2.44, 4.84))
            s.tone(.023, .45, 213, .72, decay=14)
            s.distant()
    elif k in ("lasso_spin", "lasso_yank", "lasso_hoist"):
        if k == "lasso_spin":
            for at in (.015, .51):
                s.noise(at, .475, 214, 1720, .74, .26, .18)
                s.tone(at, .468, [347, 649, 229], .48, (1, .26), .24, .2)
        elif k == "lasso_yank":
            s.hit(.02, 196, 1.07, 19, 4120)
            s.noise(.021, .55, 365, 2962, .52, decay=3, pulse=31)
            s.tone(.021, .42, [278, 490, 864], .67, (1, .31), release=.14)
        else:
            s.tone(.04, 1.37, [198, 369, 324, 433], .62, (1, .27, .17), .14, .21, pulse=23)
            s.noise(0, 1.44, 554, 2914, .27, .19, .28, pulse=16)
            s.grit(.01, 1.38, 14, 1384, .56)
    elif k == "saw_sweep":
        s.noise(.02, .78, 250, 2410, .58, .14, .42)
        s.tone(.02, .81, [346, 707, 201], .54, (1, .82, .37), .06, .31, pulse=47)
        for at in np.arange(.024, .57, .018):
            s.noise(at, .027, 825, 5112, .53, .001, .012, 33)
        s.grit(.09, .82, 19, 421, .46, "wood")
    elif k in ("bone_whistle", "queue_whistle"):
        if k == "bone_whistle":
            s.tone(.06, .816, [1200, 1614, 1552, 1487, 997], .84,
                   (1, .19, .22), .058, .14, vibrato=.026, pulse=13)
            s.noise(.02, .84, 889, 4704, .15, .06, .21)
        else:
            for at, d in ((.035, .25), (.443, .65)):
                s.tone(at, d, [2052, 2238, 2224], .72, (1, .32), .024, .064, pulse=27)
                s.tone(at, d, 2381, .39, release=.05)
        s.distant()
    else:
        return False
    return True


def country(k, s):
    if k == "leaves":
        for at in (.004, .13, .29, .41):
            s.noise(at, s.r(.16, .26), 1650, 7600, s.r(.5, .9), .03, .09, pulse=s.r(19, 34))
        s.noise(.02, .6, 480, 1900, .22, .08, .3)
        s.grit(.03, .5, 13, 3900, .42)
    elif k == "well_drink":
        s.hit(.05, 148, .8, 24, 1900)
        s.water(.06, .5, .7, 210)
        s.grit(.5, .7, 11, 1180, .55, "water")
        for at in (.93, 1.31):
            s.tone(at, .15, [232, 351, 197], .8, (1, .34), .02, .06)
            s.noise(at, .12, 380, 1500, .24, .02, .06)
    elif k == "offering":
        s.hit(.04, 236, .9, 27, 2600)
        s.ring(.045, 512, 24, .34, (1, 2.3, 4.1))
        s.noise(.38, .74, 2300, 7200, .13, .2, .4)
        s.grit(.42, .6, 16, 2700, .2)
        for at in (1.28, 1.52, 1.83):
            s.noise(at, .2, 1500, 6900, .36, .04, .1, pulse=27)
    elif k == "cans":
        s.ring(.01, 214, 9, .5, (1, 1.52, 2.9, 4.4))
        for at in (.03, .1, .21, .27, .44, .58, .83, 1.05):
            s.ring(at, s.r(690, 1480), s.r(17, 29), .95 * (1 - at * .55), (1, 1.47, 2.61, 4.13))
            s.noise(at, .03, 1900, 8200, .4 * (1 - at * .5), .0008, .008, 60)
        s.distant()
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
    elif k == "gong":
        s.hit(.02, 179, .51, 36, 5813)
        # 大锣击后往下走，主振型和裙边模态略错开。
        for f, amp, rate in ((297, .92, 1.8), (301, .46, 2.1), (462, .64, 2.4),
                             (701, .43, 2.8), (786, .32, 3.3), (1157, .24, 4.6), (1751, .24, 5)):
            s.tone(.02, 2.32, [f * 1.15, f, f * .97, f * .96, f * .96], amp, (1, .14),
                   .023, .23, rate, pulse=4.6)
        s.noise(.02, .64, 881, 5630, .22, .018, .32, 6)
        s.distant()
    elif k in ("table_flip", "tea_doors", "flat_fall"):
        times = {"table_flip": [.05, .6], "tea_doors": [.012, .47, .96, 1.27, 1.8],
                 "flat_fall": [.012, .064, .19]}[k]
        for t in times:
            s.hit(t, s.r(84, 170), 1.11, 16, 3438)
            s.ring(t + .01, s.r(191, 307), 14, .64, (1, 2.51, 4.36))
            s.grit(t + .016, .21, 5, 479, .36, "wood")
        if k == "flat_fall":
            s.noise(.023, 1.24, 284, 3250, [.08, .81, .32, .54, .06], .04, .38, pulse=8)
            s.grit(.26, 1.57, 33, 1634, .37)
        elif k == "table_flip":
            s.noise(.11, .5, 214, 1721, .32, .12, .23)
        else:
            s.distant()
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
    elif k in ("model_gate", "stamp", "wire_set", "tripwire"):
        if k == "model_gate":
            s.ring(.02, 736, 31, .57)
            s.water(.12, .73, .45, 482)
        elif k == "stamp":
            s.hit(.025, 171, 1.22, 25)
            s.ring(.098, 874, 25, .68)
            s.hit(.19, 450, .46, 37)
        elif k == "wire_set":
            s.hit(.03, 187)
            s.tone(.24, .72, [432, 613, 911], .33, (1, .22), .09, .22, pulse=42)
            s.hit(1.11, 531, .83, 33)
            s.ring(1.16, 1340, 21, .43)
        else:
            s.hit(.01, 543, .7)
            for at in (.014, .186):
                s.tone(at, .131, 1715, .72, (1, .26))
    elif k == "shelf_crank":
        s.noise(0, 3, 67, 435, .31, .15, .27, pulse=12)
        for i in range(6):
            at = .5 * i + .015
            s.tone(at, .41, [371, 569, 347], .41, (1, .34), .075, .21, pulse=22)
            for j in range(5):
                s.hit(at + j * .087, 289, .78 if j == 0 else .39, 31)
                s.ring(at + .01 + j * .087, 506, 27, .32)
        s.hit(2.82, 83, 1.32)
    elif k in ("coach_start", "coach_idle_loop", "coach_leave"):
        if k == "coach_start":
            s.hit(.08, 77, 1.41, 13)
            s.noise(.08, .79, 54, 670, .65, decay=1.8, pulse=13)
            s.tone(.08, .88, [48, 82, 132, 87], .71, (1, .78, .45, .12), pulse=29)
        elif k == "coach_idle_loop":
            s.motor(74, .83, 12.4, .018)
            s.bed(94, 782, .43, 45, 25)
            for t in np.arange(.24, 6.16, .16):
                s.noise(t, .067, 75, 350, s.r(.34, .52), decay=27)
        else:
            s.tone(.014, 3.93, [84, 155, 97, 175, 127, 142], [.96, .83, .58, .07],
                   (1, .82, .61, .36), .12, .74, pulse=23)
            s.noise(.06, 3.87, 113, 1176, [.28, .61, .25, .05], .23, .82, pulse=14)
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
    elif k == "station_alarm":
        for i in range(6):
            hz = (811, 601)[i % 2]
            s.tone(.02 + .53 * i, .456, hz, .78, (1, .72, .37), .03, .115, pulse=17)
        s.distant()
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
    elif k == "dome":
        s.hit(.02, 125, .81)
        s.tone(.016, 2.82, [72, 153, 142, 151, 89], .68, (1, .31, .22), .26, .51, pulse=8)
        s.noise(.037, 2.79, 264, 1711, .34, .49, .47, pulse=17)
        s.hit(2.77, 107, 1.07)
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
    elif k == "zip_latch":
        s.hit(.023, 427, .97, 27, 5890)
        s.ring(.026, 1183, 13, .87)
        s.hit(.102, 291, .94, 31, 6670)
        s.ring(.118, 713, 17, .72)
    elif k == "zip_ride":
        s.hit(.016, 238, .84, 23, 5560)
        s.grit(0, .3, 24, 3260, .64)
        s.noise(.01, 3.98, 312, 4210, [.18, .29, .49], .21, .08, pulse=29)
        for ratio, level in ((1, .74), (1.022, .38), (.47, .41)):
            path = np.interp(np.linspace(0, 1, 146), [0, .09, .42, .71, .94, 1],
                             [568, 1192, 1537, 1760, 1890, 1700])
            s.tone(.01, 3.99, path * ratio * s.r(.978, 1.022, len(path)), level,
                   (1, .27, .13), .13, .051, pulse=38)
        s.distant()
    elif k == "zip_brake":
        s.tone(.005, .31, [1870, 1390, 522, 179], .89, (1, .29), pulse=32)
        s.noise(.005, .34, 647, 7580, .53, release=.12)
        s.hit(.25, 112, 1.43)
        s.ring(.28, 643, 12, .79)
        s.grit(.26, .4, 12, 1211, .61, "metal")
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
