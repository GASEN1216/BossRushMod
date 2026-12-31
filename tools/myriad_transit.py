"""升斗行板和救生绳。绳端拉手的原点是手部交互判定点，行板上沿 y=0。"""
from math import tau,cos,sin,pi
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from myriad_machine import box,lathe,torus,BRASS,IRON,COPPER,BLACK,RED

def transit():
    frame=[]
    for i in range(10):
        x=(i-4.5)*.338
        frame.append(box((x,-.113,0),(.33,.226,2.95),['67382a','5e3021','794433'][i%3],S.WOOD,.016))
    for s in [-1,1]:
        frame.extend([box((0,-.24,s*1.133),(3.622,.175,.255),BLACK),
                      box((s*1.63,-.126,0),(.174,.289,3.043),COPPER,S.METAL,.027),
                      box((s*1.556,.087,0),(.16,.15,2.879),BLACK)])
        for t in [-1,1]:
            x=s*1.625;z=t*1.164
            frame.extend([box((x,.12,z),(.298,.39,.285),IRON,S.METAL,.023),
                          box((x,.265,z),(.304,.053,.299),BRASS,S.METAL),
                          W.rod((x,.276,z),(x,2.887,z),.048,'c48f5a',S.WOOD,8),
                          box((x,.034,t*1.401),(.16,.066,.16),BRASS,S.METAL)])
        frame.append(box((s*1.625,2.865,0),(.13,.126,2.507),IRON,S.METAL,.019))
        frame.append(box((0,-.071,s*1.487),(3.416,.119,.091),BRASS,S.METAL))
    # 铜包角和束绳，拉手边有两匝朱线。绳股沿三螺线缠绕。
    line=[W.rod((0,.231,0),(0,6.277,0),.051,'94633f',S.WOOD,9),
          S.place(torus(.237,.038,BRASS,loops=8),(0,0,0),pitch=pi/2),
          lathe([(.063,.17),(.095,.213),(.075,.306),(.075,.636),(.051,.665)],12,BLACK)]
    for strand,c in enumerate(['95653f','b38350','d0a16a']):
        def pt(k):
            a=tau*(strand/3+k/7)
            return (.033*cos(a),.594+k*.036,.033*sin(a))
        for i in range(156):
            line.append(W.rod(pt(i),pt(i+1),.032,c,S.WOOD,4,False))
    for y,c in [(.27,BRASS),(.504,RED),(.562,RED),(.618,BRASS)]:
        line.append(S.place(torus(.075,.017,c,sides=12),(0,y,0)))
    return dict(hoist=S.join(frame),lifeline=S.join(line))
