"""万间 G03。只剪有出处的 CC0 录音。官方事件保留路径，哑鼓不生成 WAV。
python -B -X utf8 tools/gen_myriad_sfx.py --build
python -B -X utf8 tools/gen_myriad_sfx.py --check
原始素材不入库，按 ArtSource/Myriad/Audio/sources.json 及 gen_map_sfx.SOURCES 核对。
"""
import argparse
import hashlib
import json
import subprocess
import wave
from functools import lru_cache
from io import BytesIO
from pathlib import Path
from zipfile import ZipFile

import numpy as np
import gen_map_sfx as base

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / 'ArtSource/Myriad/Audio'
OUT = ROOT / 'Assets/Sounds/Myriad'
WORK = ROOT / 'Build/MyriadAudio'
RATE = base.RATE
SOURCE_HASH = '72564d256f84f2b93901b6388610df714c5c0da1a6448d0953f0af8a334f32cd'
# 已核对的音效底本。仅取一槌、一次梆子等单独动作。
DRUMS = {f'd{v}{n}': f'BDrumNew_hit_v{v}_rr{n}_Sum.wav' for v in (2, 3, 5, 7) for n in (1, 2)}
RAW = {**DRUMS, 'b1':'wood_click_f_rr1.wav', 'b2':'wood_click_f_rr2.wav', 'b3':'wood_click_ff.wav',
       'b4':'wood_click_mp.wav', 'cat1':'814891_5287430-hq.ogg', 'cat2':'814892_5287430-hq.ogg',
       'bird':'616963_97550-hq.ogg'}


def checked(data, digest, label):
    if hashlib.sha256(data).hexdigest() != digest:
        raise ValueError(f'{label} 的 SHA-256 不相符')
    return data


def require(value, why):
    if not value:
        raise ValueError(why)


def part(key, at=0., gain=0., low=0, start=None, fade=.055, high=0):
    """在 at 秒落下，电平相对主动作。low/high 是低通 / 高通的分界频率。"""
    return (key, at, gain, low, start, fade, high)


def recipes():
    cues = {}
    def put(code, slug, duration, level, *parts, cross=0., lead=0., side=0):
        require(code not in cues, '重复 '+code)
        cues[code] = (slug, duration, level, parts, cross, lead, side)

    # 预备窗口三秒。最后一击对准同一个时刻，靠三次实敲区分平、急、反。
    # 近处留鼓皮的脆头，远处改录音、减高频，贴门播放无需变调。
    patterns = [
        ('level', (0.,1.5,3.), (0.,-.45,-.15), ('d51','d52','d31'), ('d32','d51','d52')),
        ('rush', (.85,2.25,3.), (-2.,-1.,0.), ('d32','d52','d71'), ('d31','d51','d72')),
        ('reverse', (0.,1.5,3.), (-10.,-9.,0.), ('d21','d22','d72'), ('d22','d31','d71')),
    ]
    for i,(name,times,vol,near,far) in enumerate(patterns):
        for dist, keys in enumerate((near,far)):
            put('D%02d'%(1+2*i+dist),name+('_far' if dist else '_near'),4.5-times[0],-25 if dist else -17,
                *(part(key, t-times[0], db, 440 if dist else 0, fade=.32)
                  for t,key,db in zip(times,keys,vol)),lead=3.-times[0])
    put('D09','ready_one',1.15,-23,part('d31',fade=.23))
    put('D10','ready_two',1.2,-22,part('d32',fade=.25))
    put('D11','ready_three',1.7,-17,part('d71',fade=.3))
    put('D12','command_token',.43,-31,part('wood_hit_03'))
    put('D13','command_strike',1.75,-18,part('d52',low=2300,fade=.26))
    put('D14','silence_bell',1.75,-25,part('v1_bell_03',low=2800,fade=.21))
    put('D15','eaves_arrival',3.35,-16,part('d72',fade=.48))
    put('D16','relief_beat',1.6,-29,part('d21',.165,low=1450,fade=.3))

    put('R01','depart_near',1.63,-23,part('sand_chain_pull.wav'),part('winch5',.072,-6,2600,fade=.28))
    put('R02','depart_next',1.9,-27,part('winch6',low=1400,fade=.21))
    put('R03','depart_far',.58,-32,part('metal_slam_01',low=700))
    put('R04','slide_near',3.,-25,part('v2_loop_machine_01',start=.15,low=4900,fade=.245))
    put('R05','slide_next',3.,-29,part('v2_loop_machine_02',start=3.8,low=1800,fade=.26))
    put('R06','slide_far',3.,-34,part('v2_loop_machine_04',start=.41,low=650,fade=.31))
    # 提前刹车，末端锁止卡在 3.0 秒。
    put('R07','latch_near',2.38,-21,part('cart_screech.wav',gain=-7,low=1950,fade=.18),
        part('metal_close_01',1.66),lead=1.66)
    put('R08','latch_next',.55,-25,part('metal_hit_04',low=3200),part('wood_slam_03',.044,-2,1800))
    put('R09','latch_far',.65,-30,part('trolley_shove.wav',low=650))
    put('R10','flip_unlock',1.64,-26,part('valve_turn.wav',low=2700,fade=.19))
    put('R11','flip_wind',1.6,-24,part('v2_air_01',start=.025,fade=.3),part('wood_squeak_01',.478,-3))
    put('R12','flip_dock',.48,-21,part('wood_slam_02'))
    put('R13','merge_lift',3.84,-25,part('gate_lift.wav',start=.34,fade=.38))
    put('R14','merge_lower',2.15,-26,part('sand_winch_lower.wav',low=2200,fade=.16))
    put('R15','bridge_fold',.67,-23,part('sand_winch_release.wav'),part('wood_falling_02',.16,-3))
    put('R16','bridge_meet',.54,-23,part('wood_slam_01'),part('metal_hit_02',.036,-5,3050))
    put('R17','gate_drop',1.45,-22,part('gate_lift.wav',gain=-4,start=1.15,fade=.25),part('metal_slam_01',.93),lead=.93)

    put('V02','shaft_wind',1.07,-27,part('v2_air_02',fade=.17))
    put('V03','land',.44,-22,part('v2_footstep_wood_01'),part('wood_slam_04',.037,-2,1900))
    put('V04','rope_catch',1.19,-25,part('swish-7',gain=-3),part('tree_creak',.075,0,3500,2.57,.21))
    put('V05','lift_start',2.18,-26,part('valve_turn.wav',gain=-3),part('winch7',.35))
    put('V06','lift_stop',2.4,-23,part('sand_winch_lower.wav',gain=-3),part('metal_close_01',1.78),lead=1.78)
    put('V07','coin_out',.39,-31,part('v1_metal_03',low=4300))
    put('V08','coin_back',.94,-29,part('v1_metal_07'),part('v1_dishes_02',.31,-5,5500))

    put('H03','drip',2.05,-32,part('bubble_01'),part('bubble_02',.848,-4),part('bubble_03',1.476,-2))
    put('H04','ladle',1.35,-28,part('splash_02'),part('splash_03',.58,-3,5800))
    put('H05','pot',.43,-31,part('v1_pot_01',low=4500))
    put('H06','shuttle',.46,-30,part('swish-2',gain=-4),part('wood_hit_08',.098))
    put('H07','treadle',.61,-29,part('wood_squeak_02',gain=-4),part('wood_hammer_01',.27))
    put('H08','sparrow',2.47,-30,part('bird',start=17.32,low=9500,high=1600,fade=.19))
    put('H09','wings',.6,-28,part('v1_paper_03',low=4700),part('swish-11',.14,-3))
    put('H10','tea_loop',5.,-36,part('loop_bubbles_02',low=2900,start=.22),cross=.4)
    put('H11','teacup',.6,-30,part('v1_dishes_04',low=4800))
    put('H13','drawer_close',.35,-32,part('wood_hit_01',low=3100))
    put('H14','stone',.4,-29,part('wood_hit_02'))
    put('H15','stones_reset',.69,-29,part('wood_falling_05',low=4200))
    put('H16','abacus',.49,-30,part('wood_hit_07'),part('wood_hit_09',.185,-2))
    put('H17','stage_open',1.46,-23,part('v1_gong_01',low=5200,fade=.18))
    put('H18','stage_end',1.21,-25,part('v1_gong_02',low=5300,fade=.15))
    put('H19','cat_greet',.70,-26,part('cat1',high=90,fade=.035))
    put('H20','cat_lead',1.47,-26,part('cat2',high=90,fade=.055))
    put('W02','gear_loop',7.,-29,part('v2_loop_machine_02',start=.1,low=2100),part('winch9',1.73,-4,2600),cross=.45)
    put('W03','gear_brake',2.53,-22,part('cart_screech.wav',gain=-4,low=2650),part('metal_close_01',1.79),lead=1.79)
    put('W04','chain_up',.85,-26,part('sand_chain_pull.wav',low=2700))
    put('W05','chain_rattle',2.43,-28,part('sand_chain_rattle.wav',low=3200))
    put('W06','well_loop',3.9,-35,part('v2_loop_machine_04',low=360,start=.01),cross=.4)

    put('P01','watch_near',.65,-22,part('b1',low=6700))
    put('P02','watch_next',.6,-27,part('b2',low=2300))
    put('P03','watch_return',.58,-24,part('b3',low=4700))
    put('P04','crank_begin',1.75,-24,part('valve_turn.wav',low=4500))
    put('P05','crank_work',6.,-25,part('winch5'),part('winch7',1.62,-1),part('winch8',3.23,-.5,fade=.3))
    put('P06','crank_release',.48,-24,part('sand_winch_release.wav',low=4200))
    put('P07','lantern_push',.65,-24,part('trolley_shove.wav'))
    put('P08','lantern_bridge',.92,-23,part('wood_falling_06'),part('trolley_shove.wav',.234,-3,2400))
    put('P10','joint',.32,-26,part('wood_cracking_03'))
    put('P11','puppet_grip',.56,-22,part('wood_slam_02'),part('metal_hit_03',.071,-5,4800))
    put('P12','tile_slip',1.08,-26,part('fx_rock_falling_03',low=4400),part('v2_stones_02',.42,-3))
    put('P13','paper_hole',.44,-24,part('v1_paper_01',high=650,fade=.027))
    put('P14','paper_shake',.62,-33,part('v1_paper_04',low=3200))

    put('B02','mallet_second',.58,-17.5,part('swish-12',gain=-5),part('wood_slam_03',.087),lead=.087)
    put('B03','panel_unlock',.76,-23,part('lock_open_01',low=3800))
    put('B04','panel_fall',.73,-23,part('wood_falling_01'),part('fx_wood_falling_02',.16,-4))
    put('B05','wall_strike',.94,-16,part('metal_slam_01',low=1500),part('wood_breaking_01',.041,-2),
        part('fx_wood_breaking_03',.288,-5,3500))
    put('B06','shadow_raise',.56,-24,part('v1_paper_03',high=300))
    put('B07','shadow_strike',.69,-18,part('wood_slam_04'),part('v1_paper_04',.072,-6))
    put('B08','drawer_spring',.67,-22,part('metal_spring_01',low=4200),part('wood_hit_04',.115,-4))
    put('B14','abacus_one',.31,-28,part('wood_hit_07',low=6100))
    put('B15','abacus_seven',.32,-21,part('wood_hammer_01'))

    put('E03','imprint',1.49,-19,part('d51',low=1700,fade=.32))
    put('E04','stagger',1.98,-17,part('d72',low=2700,fade=.3))
    put('E05','exchange',1.14,-22,part('d32',low=950,fade=.27))
    # 耳铃方向在官方发声点计算，两侧共用同一条单声道母带。
    put('E06','bell',1.32,-25,part('v1_bell_01',low=3200,fade=.16),side=-1)
    # 高频触发的动作换独立实录，不改音高。
    for code, family, keys, seconds, level, low in (
        ('P01','watch_near',('b2','b3'),.65,-22,6700),
        ('P02','watch_next',('b1','b4'),.6,-27,2300),
        ('P03','watch_return',('b1','b2'),.58,-24,4700),
        ('H14','stone',('wood_hit_04','wood_hit_09'),.4,-29,0),
        ('B14','abacus_one',('wood_hit_01','wood_hit_03'),.41,-28,6100),
        ('P13','paper_hole',('v1_paper_02','v1_paper_04'),.63,-24,0),
        ('V03','land',('v2_footstep_wood_03','v2_footstep_wood_01'),.55,-22,0),
        ('P10','joint',('wood_squeak_02','wood_squeak_01'),.48,-26,4900),
    ):
        for take,key in enumerate(keys,2):
            layers = [part(key,low=low,high=650 if code=='P13' else 0)]
            if code=='V03':
                layers.append(part('wood_slam_01' if take==2 else 'wood_slam_02',.048,-2,1800))
            put(code+str(take),family+'_'+str(take),seconds,level,*layers)
    return cues


class Library:
    def __init__(self, raw_dir, pack_dir):
        self.raw_dir, self.pack_dir = raw_dir, pack_dir
        # git/autocrlf 允许换行不同，其余字节必须相符。
        self.sources = json.loads(checked((ART/'sources.json').read_bytes().replace(b'\r\n',b'\n'),SOURCE_HASH,'来源表'))

    @lru_cache(None)
    def archive(self, name):
        rel, digest, _ = base.SOURCES[name]
        return checked((self.pack_dir/rel).read_bytes(),digest,rel)

    @lru_cache(None)
    def read(self, key):
        if key in RAW:
            filename = RAW[key]
            entry = self.sources['cc0'][filename]
            require(entry['license']=='CC0-1.0',key)
            data = checked((self.raw_dir/filename).read_bytes(),entry['sha256'],key)
            start = {'b1':.005,'b2':.0155,'b3':.0155,'b4':.0245}.get(key,0.)
        elif key.endswith('.wav'):
            row = self.sources['shipped'][key]
            require(base.SOURCES[base.TAKES[row['file']][0]][1]==row['origin_expected_sha256'],key)
            data = checked((base.OUT/row['file']).read_bytes(),row['file_sha256'],key)
            start = 0.
        else:
            archive, member, digest, start = base.RECORDINGS[key]
            data = self.archive(archive)
            if member:
                with ZipFile(BytesIO(data)) as pack:
                    data = pack.read(member)
            checked(data,digest,key)
        audio = subprocess.run(['ffmpeg','-v','error','-i','pipe:0','-ac','1','-ar',str(RATE),
                                '-f','f32le','pipe:1'],input=data,capture_output=True,check=True)
        x = np.frombuffer(audio.stdout,'<f4').astype(float)
        require(np.isfinite(x).all() and np.any(x),key)
        return x, max(0.,start-.004)

    def render(self, seconds, level, layers, cross):
        from scipy.signal import butter, sosfilt
        mix = np.zeros(round((seconds+cross)*RATE))
        for key, at, db, low, start, fade, high in layers:
            x, onset = self.read(key)
            begin = round(at*RATE)
            first = round((onset if start is None else start)*RATE)
            data = x[first:first+len(mix)-begin]
            require(len(data)>.04*RATE,key)
            if low:
                data = sosfilt(butter(2,low,fs=RATE,output='sos'),data)
            if high:
                data = sosfilt(butter(2,high,btype='highpass',fs=RATE,output='sos'),data)
            data = base.ends(data,min(fade,len(data)/RATE*.36))
            if start is not None:
                n = min(len(data)//3,int(.09*RATE))
                data[:n] *= np.linspace(0.,1.,n)
            require(np.max(np.abs(data))>.0001,key)
            mix[begin:begin+len(data)] += data*10**((db-base.loudness(data))/20)
        if cross:
            mix = base.looped(mix,cross)
        else:
            mix = base.ends(mix,.012)
        gain = min(base.CEILING-base.db(abs(mix).max()),level-base.loudness(mix))
        return np.round(mix*10**(gain/20)*32767).astype('<i2').tobytes()


def name(code, row):
    return code[:3].lower()+'_'+row[0]+'.wav'


def write(path, raw):
    with wave.open(str(path),'wb') as w:
        w.setparams((1,2,RATE,0,'NONE','not compressed'))
        w.writeframes(raw)


def measure(path, row):
    slug,duration,level,parts,cross,lead,side = row
    with wave.open(str(path)) as w:
        require((w.getframerate(),w.getnchannels(),w.getsampwidth())==(RATE,1,2),path.name)
        x = np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32767
    peak, loud = base.db(max(abs(x))), float(base.loudness(x))
    require(len(x)==round(duration*RATE),f'{slug} 时长不合')
    require(-60<peak<=base.CEILING+.02 and loud<=level+.05 and
            (loud>=level-.12 or peak>=base.CEILING-.05),f'{slug} 音量异常 {loud} / {peak}')
    if cross:
        require(abs(x[-1]-x[0])<=6*np.std(np.diff(x)),f'{slug} 循环接缝')
    else:
        require(max(abs(x[0]),abs(x[-1]))<.0001,f'{slug} 头尾不收')
    return dict(file=path.name, seconds=round(duration,4), rms300=round(loud,2),
                peak=round(peak,2), loop=bool(cross), before=lead, side=side,
                sources=[p[0] for p in parts],sha256=hashlib.sha256(path.read_bytes()).hexdigest())


def inspect_drums(folder, cues):
    """由录制后的音量包络识别三击。只找跨过阈值且间隔超过 450 ms 的独立鼓头。"""
    result = {}
    for k in ['D01','D02','D03','D04','D05','D06']:
        with wave.open(str(folder/name(k,cues[k]))) as w:
            y = np.frombuffer(w.readframes(w.getnframes()),'<i2').astype(float)/32767
        env = np.sqrt(np.mean(y[:len(y)//480*480].reshape(-1,480)**2,axis=1))
        starts = []
        for i,amp in enumerate(env):
            if amp>max(env)*.185 and (not starts or i>starts[-1]+45):
                starts.append(i)
        require(len(starts)==3,f'{k} 只听出 {len(starts)} 次起音 {starts}')
        rms = [round(base.db(np.mean(env[i:i+17]**2)**.5),1) for i in starts]
        gap = np.diff(starts)
        require((gap[0]-gap[1]>35) if k in ('D03','D04') else abs(gap[0]-gap[1])<4,k+' 间隔')
        require((rms[-1]-max(rms[:2])>7) if k in ('D05','D06') else max(rms)-min(rms)<4,k+' 重音')
        require(abs(starts[-1]/100-cues[k][5])<.035,k+' 第三击不同步')
        result[k] = dict(onsets_s=[i/100 for i in starts],rms170=rms)
    return result


def main():
    ap=argparse.ArgumentParser(description=__doc__)
    mode=ap.add_mutually_exclusive_group(required=True)
    mode.add_argument('--build',action='store_true')
    mode.add_argument('--check',action='store_true')
    ap.add_argument('--folder',type=Path,default=OUT)
    ap.add_argument('--raw',type=Path,default=WORK/'cc0')
    ap.add_argument('--packs',type=Path,default=ROOT/'Build/sl-en-1227/cc0')
    args=ap.parse_args()
    events=json.loads((ART/'events.json').read_text(encoding='utf8'))
    all_ids=[f'{c}{i:02}' for c,n in zip('DRVHWPBE',(16,18,8,20,6,14,15,8)) for i in range(1,n+1)]
    require(list(events)==all_ids,'用途表不全')
    cues=recipes()
    silent={k for k,e in events.items() if e['type']=='仅震动'}
    official={k for k,e in events.items() if e['type']=='官方有'}
    require(silent=={'D07','D08'} and len(official)==16,'官方或哑鼓数量')
    require(set(all_ids)-silent-official-{'E07'}=={k[:3] for k in cues},'用途表和剪辑表不符')
    folder=args.folder
    # 校验成品也要校验录音归属。原始音频只在重剪时需要。
    src=Library(args.raw,args.packs)
    for code,(_,duration,_,parts,cross,lead,_) in cues.items():
        require(parts and 0<=lead<duration, f'{code} 缺少剪辑或提前量越界')
        for key,at,*_ in parts:
            require(0<=at<duration,f'{code} 音源起点越界')
            if key in RAW:
                require(RAW[key] in src.sources['cc0'],f'{code} 缺 CC0 录音 {key}')
            elif key.endswith('.wav'):
                require(key in src.sources['shipped'],f'{code} 缺仓内底本 {key}')
            else:
                require(key in base.RECORDINGS,f'{code} 没有登记录音 {key}')
    if args.build:
        folder.mkdir(parents=True,exist_ok=True)
        prepared={k:src.render(seconds,level,parts,cross)
                  for k,(_,seconds,level,parts,cross,_,_) in cues.items()}
        for code,samples in prepared.items():
            write(folder/name(code,cues[code]),samples)
    expect={name(k,r) for k,r in cues.items()}
    actual={p.name for p in folder.glob('*.wav')}
    require(len(expect)==len(cues),'剪辑文件名重复')
    require(expect==actual,f'文件清单不匹配，缺 {sorted(expect-actual)}，多 {sorted(actual-expect)}')
    rows={k:measure(folder/name(k,r),r) for k,r in cues.items()}
    require(len({v['sha256'] for v in rows.values()})==len(rows),'有重复文件')
    summary=inspect_drums(folder,cues)
    mapping={}
    for code,event in events.items():
        if code in official:
            mapping[code]={'event':'event:/'+event['source']}
        elif code in silent:
            mapping[code]={'vibration':True}
        elif code=='E07':
            mapping[code]={'clips':['E06'],'side':1}
        else:
            mapping[code]={'clips':[k for k in rows if k[:3]==code],'side':rows[code]['side']}
    result=dict(uses=mapping,files=rows,patterns=summary)
    manifest=ART/'clips.json'
    if args.build:
        manifest.write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf8')
    else:
        require(result==json.loads(manifest.read_text(encoding='utf8')),'文件内容或剪辑参数发生变化')
    print('万间',len(rows),'份实录剪辑，16 处引用官方，2 处仅震动，左右檐铃共用母带')
    print(json.dumps(summary,ensure_ascii=False))


if __name__=='__main__':
    main()
