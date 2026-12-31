"""从楼缝向下看的远楼，独立于可碰撞的三层，按 72 米整块连续拼合。"""
from math import pi
import numpy as np
import moonwatch_art4_shapes as S
from myriad_machine import box, PAPER
from myriad_rooms import tile_rect

def backdrop():
    dark='1d222b'
    rng=np.random.default_rng(422)
    # 楼缝和远处屋脊故意错开，避免重合时直接见天。
    pieces=[tile_rect(0,-13,0,72.01,72.01,'192334',S.ROCK)]
    for i in range(4):
        for j in range(4):
            x=(i-1.5)*18
            z=(j-1.5)*18
            y=float(rng.uniform(-6.64,-1.29))
            w=float(rng.uniform(11.62,15.78))
            c=['2a303d','2d3340','343745','323646'][(i+3*j)%4]
            b=[box((0,-6.16,0),(w-1.45,11.61,9.82),dark,S.WOOD),
               box((0,-.66,0),(w,.46,10.38),'423037',S.WOOD)]
            for side in [-1,1]:
                b.extend([box((0,-.097,side*3.05),(w+.71,.28,6.45),c,S.ROOFTILE,pitch=side*.309),
                          box((0,-1.193,side*5.967),(w+.9,.33,.386),dark,S.ROOFTILE),
                          box((0,-4.544,side*5.14),(w-.163,.28,1.49),'3b3032',S.PLANKS)])
                for k in range(14):
                    xx=(k-6.5)*(w+.6)/14
                    b.append(box((xx,.047,side*3.06),(.086,.121,6.417),'454655',S.ROOFTILE,pitch=side*.309))
                for k in range(7):
                    xx=(k-3)*(w-2)/7
                    b.append(box((xx,-2.812,side*4.926),(1.19,1.79,.12),
                                 rng.choice(['aa6343','91543b','513d3f','393143','705149']),PAPER))
                    b.append(box((xx,-2.658,side*5.014),(1.211,.103,.088),dark))
                    b.append(box((xx-.57,-3.13,side*5.087),(.218,4.606,.206),'452a2e'))
                for k in range(3):
                    b.append(box((side*(w*.5+.26+k*.285),1.05+.162*k,0),(.437,.286,.446),'63503e',S.ROOFTILE,roll=side*.45))
            b.append(box((0,.96,0),(w+1.03,.42,.44),dark,S.ROOFTILE))
            pieces.append(S.place(S.join(b),(x,y,z),yaw=pi*.5*((i+j*2)%4)))
    m=S.join(pieces)
    assert len(m.tri)<25000 and abs(m.pos[:,[0,2]]).max()<36.1
    return m
