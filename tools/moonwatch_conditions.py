"""望月川 v2 局部真值表与独立差格回放。"""
from collections import defaultdict
from itertools import product
from math import prod
import random
import numpy as np


class Conditions:
    def __init__(self, states, mechanisms):
        self.table = states
        self.choices = {g['id']:{r['id']:r for r in g['states']} for g in states['groups']}
        self.default = {g:next(k for k,r in states.items() if r['default']) for g,states in self.choices.items()}
        self.pressure = dict(self.default, flood='peak', seep='high')
        self.pressure['outer.culvert'] = 'culvert_wet'
        self.pressure.update({d['id']:'closed' for d in mechanisms['doors']})
        self.conditions = [[[]]]
        self.keys = {():0}
        self.tiles = {g:[] for g in self.choices}
        self.max_groups = self.max_product = self.max_height = 0
        self.pairs = set()
        self.cache = {}
        self.results = {}

    def condition(self, initial, actions):
        key = initial, tuple(actions)
        if key in self.cache:
            return self.cache[key]
        groups = sorted({g for g,_,_ in actions})
        count = prod(len(self.choices[g]) for g in groups)
        self.max_groups = max(self.max_groups,len(groups))
        self.max_product = max(self.max_product,count)
        if len(groups)>4 or count>64:
            raise ValueError(('格组合超限',groups,count))
        if len(groups)>1:
            assert any(set(groups)<=set(block['members']) for block in self.table['blocks']), groups
            self.pairs.add(tuple(groups))
        allow = []
        for options in product(*(self.choices[g] for g in groups)):
            current = dict(zip(groups,options))
            ops = {op for g,r,op in actions if current[g]==r}
            released = 'release' in ops
            if (initial or released) and 'block' not in ops and not (released and 'blockIfReleased' in ops):
                allow.append(options)
        # 同一前缀下，后续允许组合完全相同的状态合并为一个集合。
        def clauses(i, rows):
            if i == len(groups):
                return [()]
            suffixes = defaultdict(list)
            for state in self.choices[groups[i]]:
                tails = tuple(t[1:] for t in rows if t[0]==state)
                suffixes[tails].append(state)
            out = []
            for tails, values in suffixes.items():
                if tails:
                    term = () if len(values)==len(self.choices[groups[i]]) else ((groups[i],tuple(values)),)
                    out.extend(term+rest for rest in clauses(i+1,tails))
            return out
        code = 1
        if allow:
            terms = tuple(clauses(0,allow)) if len(allow)!=count else ()
            if terms not in self.keys:
                self.keys[terms] = len(self.conditions)
                self.conditions.append([[dict(group=g, states=values) for g,values in branch] for branch in terms])
            code = 2*self.keys[terms]
        self.cache[key] = code
        return code

    def compile(self, layer):
        name = layer['id']
        initial = (layer['mask']&1).astype('i4')
        field = initial.copy()
        edits = defaultdict(list)
        heights = defaultdict(list)
        for g, choices in self.choices.items():
            for r, state in choices.items():
                delta = state['delta'].get(name,{})
                for op in self.table['merge']:
                    for k in delta.get(op,()):
                        edits[k].append((g,r,op))
                for k,y in delta.get('height',()):
                    heights[k].append(y)
        for k,ys in heights.items():
            ys.append(float(layer['h'].flat[k]))
            span = max(ys)-min(ys)
            self.max_height = max(self.max_height,span)
            if span>.25:
                raise ValueError(('出现跨高度面，需独立层',name,k,ys))
        for k,ops in edits.items():
            field.flat[k] = self.condition(not initial.flat[k],ops)
        layer.update(mask=field,initial=initial,pruned=0)

    def flags(self, selection):
        return np.array([any(all(selection[t['group']] in t['states'] for t in branch) for branch in cond)
                         for cond in self.conditions])

    def cases(self):
        for g,opts in self.choices.items():
            for r in opts:
                yield 'single',dict(self.default,**{g:r})
        for a,b in sorted(self.pairs):
            for i,j in product(self.choices[a],self.choices[b]):
                yield 'pair',dict(self.default,**{a:i,b:j})
        rng = random.Random(521214)
        for i in range(200):
            yield 'random',{g:rng.choice(list(opts)) for g,opts in self.choices.items()}

    def check(self, layer, sample, face, graph):
        # sample 为实际三角剖分定位的格心面号。独立重放整个图层，不抽格。
        name = layer['id']
        source = layer['initial'].ravel()==0
        found = sample.ravel()
        delta = {(g,r):v['delta'][name] for g,opts in self.choices.items() for r,v in opts.items() if name in v['delta']}
        indices = {k:{op:np.asarray(row.get(op,[]),dtype='i4') for op in self.table['merge']} for k,row in delta.items()}
        counts = defaultdict(int)
        # 同层同样的差格只重放一次，仍对每组选择重新筛面。
        memo = {}
        for kind, selection in self.cases():
            active = self.flags(selection)[face//2]
            items = tuple(k for k in indices if selection[k[0]]==k[1])
            if items in memo:
                assert np.array_equal(active,memo[items])
            else:
                free = source.copy()
                for op in self.table['merge']:
                    for key in items:
                        free[indices[key][op]] = op=='release'
                actual = (found>=0) & active[found]
                if not np.array_equal(free,actual):
                    raise ValueError((name,items,np.flatnonzero(free!=actual)[:12]))
                memo[items] = active
            counts[kind] += 1
        self.results[name] = dict(counts,cells=len(source),unique=len(memo),errors=0)
        for tile in graph:
            used = {test['group'] for index in set(tile['conditions']) for branch in self.conditions[index] for test in branch}
            for g in used:
                self.tiles[g].append(dict(graph=name,x=tile['x'],z=tile['z']))
