# -*- coding: utf-8 -*-
"""灯晕、光束、信号灯、贴轨流光：全是加色的小四边形，形状在 LastShiftGlow.shader 里算，这里只排位置。

静态的（工灯、出口门架灯）合成一件，亮度跟着昼夜全局量走，运行时不用管；会变的（进路灯红绿、蜂鸣器、检修灯、流光）各自成件，
运行时按名字取、开关。机车大灯和守车尾灯直接挂在车身模板底下，列车克隆出来时一起带走。
"""
from __future__ import annotations

import numpy as np

GLOW = np.dtype([('p', '<f4', 3), ('x', '<f4', 3), ('t', '<f4', 4), ('c', '<f4', 4), ('s', '<f4', 4)])                # 72 字节
SPRITE, RIBBON, BEAM = 0., 1., 2.
SODIUM, RED, GREEN, AMBER, HEAD = np.array([1., .70, .36]), np.array([1., .115, .055]), np.array([.10, 1., .42]), np.array([1., .52, .12]), np.array([1., .86, .62])
LAMP = np.array([0., 3.84, -.56])                                                                                     # 灯片相对灯脚
LOCO, VAN = 'Templates/VIS_vehicles/31 hood shunter', 'Templates/VIS_vehicles/Green brake van'
ROOF = 'Visual/VIS_buildings/BLD_%s/BLD_%s_Roof'
STEM, DECK = -20., 46.                                                                                                # 流光从南端直线段起、到月台尽头（Unity z）
BOARD, BOARD_TILT = np.array([-10., 6.85, -2.78]), .55                                                                # 司机室进路盘：盘心、往后仰多少（弧度）


class Quads:
    def __init__(self):
        self.v, self.lo, self.hi = [], np.full(3, 1e9), np.full(3, -1e9)

    def _grow(self, p, r):
        self.lo, self.hi = np.minimum(self.lo, np.asarray(p) - r), np.maximum(self.hi, np.asarray(p) + r)

    def _quad(self, p, x, corner, colour, day, s):
        q = np.zeros(4, GLOW)
        q['p'], q['x'], q['t'], q['c'][:, :3], q['c'][:, 3], q['s'] = p, x, corner, colour, day, s
        self.v.append(q)

    def sprite(self, at, size, colour, gain, day=0., core=.10, push=.35):
        """day = 白天还剩几成亮度；core = 灼白的灯芯占多大；push = 往镜头推多少，免得被自己的灯罩切掉。"""
        c = np.array([(-1, -1), (-1, 1), (1, 1), (1, -1)], 'f8')
        self._quad(at, (0, 1, 0), np.c_[c, np.full(4, size), np.full(4, SPRITE)], np.asarray(colour) * gain, day, (core, push, len(self.v) * .317 % 1, 0))
        self._grow(at, size * 1.5)

    def beam(self, at, axis, reach, start, tan, colour, gain, day=0., noise=1.):
        """锥形光束：start 出口半径，tan 每米张开多少。"""
        axis = np.asarray(axis, 'f8') / np.linalg.norm(axis)
        c = np.array([(-1, 0), (-1, 1), (1, 1), (1, 0)], 'f8')
        self._quad(at, axis, np.c_[c, np.full(4, reach), np.full(4, BEAM)], np.asarray(colour) * gain, day, (start, tan, len(self.v) * .618 % 1, noise))
        end, w = np.asarray(at) + axis * reach, (start + reach * tan) * 2.3
        self._grow(at, start * 2.3)
        self._grow(end, w)

    def ribbon(self, pts, width, colour, gain, kind=0., origin=0.):
        """贴着钢轨走的一条带子；角标存横向 -1…1 和沿线米数，origin 是岔心在第几米（光从那里亮开）。"""
        p = np.asarray(pts, 'f8')
        d = np.gradient(p, axis=0)
        d /= np.linalg.norm(d, axis=1)[:, None]
        side = np.stack([d[:, 2], np.zeros(len(d)), -d[:, 0]], 1) * width / 2
        along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
        for k in range(len(p) - 1):
            at = np.stack([p[k] - side[k], p[k + 1] - side[k + 1], p[k + 1] + side[k + 1], p[k] + side[k]])
            self._quad(at, (0, 1, 0), [(-1, along[k], along[-1], RIBBON), (-1, along[k + 1], along[-1], RIBBON), (1, along[k + 1], along[-1], RIBBON), (1, along[k], along[-1], RIBBON)],
                       np.asarray(colour) * gain, 1., (kind, origin, 0, 0))
        self._grow(p.min(0), width)
        self._grow(p.max(0), width)

    def strip(self, a, b, normal, width, colour, gain):
        """盘面上一截常亮的灯线：不流动，不分昼夜。"""
        a, b = np.asarray(a, 'f8'), np.asarray(b, 'f8')
        d = (b - a) / np.linalg.norm(b - a)
        side = np.cross(d, normal) * width / 2
        self._quad(np.stack([a - side, b - side, b + side, a + side]), (0, 1, 0), [(-1, 0, 1, RIBBON), (-1, 1, 1, RIBBON), (1, 1, 1, RIBBON), (1, 0, 1, RIBBON)], np.asarray(colour) * gain, 1., (2., 0, 0, 0))
        self._grow(np.minimum(a, b), width)
        self._grow(np.maximum(a, b), width)

    def done(self):
        v = np.concatenate(self.v)
        k = np.arange(len(v) // 4)[:, None] * 4
        return v, np.concatenate([k + (0, 1, 2), k + (0, 2, 3)], 1).reshape(-1, 3), self.lo, self.hi


def rail_x(z, line):
    n = np.clip((8 + z) / 32., 0, 1)                                                                                  # Unity z；与 LastShiftTimetable.RailX 同一条线
    return line * 24 * n * n * (3 - 2 * n)


def build(points, layout):
    """返回 [(路径, 名字, Quads, 转轴)]。"""
    out = []

    def group(path, name, pivot=None):
        q = Quads()
        out.append((path, name, q, pivot))
        return q

    yard, bridge = group('Visual/VIS_fx', 'Lamps'), group(ROOF % ('bridge', 'bridge'), 'Fx lamps')
    for l in layout['lamps']:
        x, y, z = l['position']
        q = bridge if y > 3 else yard
        at = np.array([x, y, -z]) + LAMP
        q.sprite(at + (0, -.04, 0), 2.3, SODIUM, 2.6, .0, .085, .45)
        q.beam(at + (0, .10, 0), (0, -1, 0), 4.7, .36, .92, SODIUM, .60, 0.)
    lens = {}
    for name, c, r in points:
        lens.setdefault(name.rsplit('_', 1)[0] if name.startswith('route') else name, []).append((np.asarray(c), r))
    for c, r in lens.get('gate', []):
        yard.sprite(c, .85, SODIUM, 1.9, .0, .09, .25)
    for c, r in lens.get('cab', []):
        yard.sprite(c, .75, SODIUM, 1.2, .25, .12, .15)
    top = ROOF % ('loco017', 'loco017')
    for line in 'WE':
        for tag, colour in (('red', RED), ('green', GREEN)):
            q = group(top, 'Fx route %s %s' % (line, tag))
            for c, r in lens['route_' + line]:
                q.sprite(c, r * 6.2, colour, 3.4, .55, .20, r + .12)
    for name, colour, pivot in (('buzzer', AMBER, True), ('steam', AMBER, False), ('panel', AMBER, False)):
        c, r = lens[name][0]
        q = group('Visual/VIS_fx', 'Fx ' + name, c if pivot else None)
        q.sprite(c, max(r * 7, .55), colour, 3.2, .7, .16, .2)
        if pivot:                                                                                                     # 旋转警灯：两道对开的短光束
            for s in (-1, 1):
                q.beam(c, (s, -.10, 0), 7.5, .13, .26, colour, 1.15, .35, .6)
    q = group(LOCO, 'Fx headlight')
    for s in (-1, 1):
        q.sprite((s * .78, 1.95, 5.07), 1.35, HEAD, 3.6, .45, .15, .3)
        q.beam((s * .78, 1.95, 5.0), (s * .02, -.040, 1), 38., .17, .150, HEAD, 1.45, .10)
    q = group(VAN, 'Fx taillight')
    for s in (-1, 1):
        q.sprite((s * 1.10, 1.95, -4.42), .80, RED, 3.0, .6, .16, .2)
    # 司机室进路盘：扳到哪条线，哪条线的灯亮着
    from . import signs
    from .kit import rot
    R = rot(0, BOARD_TILT)
    at = lambda s, q: BOARD + R @ np.array([s * q[0], q[1], -.016])
    for tag, s in (('W', -1), ('E', 1)):
        q = group('Visual/VIS_fx', 'Fx board ' + tag)
        for a, b in ((signs.STEM, signs.NEAR), (signs.NEAR, signs.FAR)):
            q.strip(at(s, a), at(s, b), R @ np.array([0, 0, -1.]), .085, np.array([1., .74, .34]), 1.7)
        q.sprite(at(s, signs.FAR), .115, np.array([1., .80, .42]), 2.4, 1., .26, .03)
    z = np.arange(STEM, DECK + .01, 1.)
    for tag, line in (('W', -1), ('E', 1)):
        q = group('Visual/VIS_fx', 'Fx flow ' + tag)
        x = rail_x(z, line)
        p = np.stack([x, np.full(len(z), .285), z], 1)
        t = np.gradient(p, axis=0)
        n = np.stack([t[:, 2], np.zeros(len(t)), -t[:, 0]], 1) / np.linalg.norm(t, axis=1)[:, None]
        q.ribbon(p + (0, .02, 0), 3.3, AMBER, .62, 1., -8. - STEM)                                                                # 道床上铺开的一层柔光
        for s in (-1, 1):
            q.ribbon(p + n * s * .745, .34, np.array([1., .74, .38]), 2.6, 0., -8. - STEM)                                            # 两根轨头上的亮线
    return out
