"""在内存里观察现有参考脚本。只记录输入和结果，棋盘与点鼓始终由 grid_sim 本身推演。"""
import ast
import contextlib
import io
import random
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(root / "docs/design/myriad-rooms/checks"))
import grid_sim as sim

draws = []
original_deal, original_careful = sim.deal, sim.careful
counts = [0, 0]


class Recorded(random.Random):
    def __init__(self, seed):
        if seed != 1227:
            raise ValueError("grid_sim.rule 种子与对照不符")
        super().__init__(seed)

    def _randbelow(self, n):
        value = super()._randbelow(n)
        draws.append(f"{n}:{value}")
        return value


def state(grid):
    cells = [grid[c, r] for r in range(sim.ROWS) for c in range(sim.COLS)]
    ids = "".join(f"{i:02x}" for i, _ in cells)
    doors = "".join(f"{sum(1 << 'NESW'.index(d) for d in flags):x}" for _, flags in cells)
    return ids + doors


def deal(rng, *args):
    draws.clear()
    grid = original_deal(rng, *args)
    counts[0] += 1
    print("D", ",".join(draws), state(grid), file=sys.__stdout__)
    return grid


def careful(rng, grid, at, exits):
    draws.clear()
    g, p, retries = original_careful(rng, grid, at, exits)
    distance = sim.flood(g, p)
    by_id = [255] * (sim.COLS * sim.ROWS)
    for cell, n in distance.items():
        by_id[g[cell][0]] = n
    counts[1] += 1
    print("B", ",".join(draws), grid[at][0], *sorted(exits), retries, state(g), bytes(by_id).hex(),
          file=sys.__stdout__)
    return g, p, retries


# pair/corner 自己枚举 47 种相对位置并打印直方图，交给夹具对比。
with contextlib.redirect_stdout(io.StringIO()) as out:
    if not sim.pair() or sim.corner() > 3:
        raise ValueError("参考脚本最短步数异常")
for line in out.getvalue().splitlines():
    if "{" in line:
        hist = ast.literal_eval(line[line.index("{"):])
        print("H", *(hist.get(i, 0) for i in range(4)))

sim.deal, sim.careful = deal, careful
sim.random.Random = Recorded
with contextlib.redirect_stdout(io.StringIO()) as out:
    if not sim.rule(runs=600, beats=20):
        raise ValueError("参考脚本出现不可通行棋盘")
print("END", *counts)
print(out.getvalue().strip(), file=sys.stderr)
