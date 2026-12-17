"""Freeze the Sky Island content expansion: scavenging points, enemy tiers, the Storm boss and resident services.

断言口径与仓库其余守卫一致：先剥 C# 注释再比对，避免「注释里出现同名 token」骗过守卫；
数值类断言钉具体数字，不只钉赋值语句在位。
"""
import json
import re
from pathlib import Path

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parent.parent
SKY = ROOT / 'SkyIsland'

# 每个区域必须有产出，深处更值钱。改动内容表时必须同步这张表。
EXPECTED_REGION_COUNTS = {
    'A': 3, 'B': 4, 'C': 4, 'D': 4, 'E': 4, 'F': 4, 'G': 4, 'H': 4,
    'S1': 2, 'S2': 2, 'S3': 2, 'S4': 2,
}
EXPECTED_TIER_COUNTS = {'Supply': 11, 'Voyage': 18, 'Starworks': 10}
EXPECTED_TOTAL = 39

# 遭遇表的稳定身份：(marker, count, manual, tier, lead)
EXPECTED_ENCOUNTERS = {
    # 2026-09-13：自动组人数 2 -> 3（设计规格是「每点 2–4 敌」，现状原本取下限），
    # 并补 5 组：3 个空着的捷径中继平台 + E/H 两岛（此前只有手动组，通关后永久零敌）。
    # 全部复用 layout.json 里已存在的 marker，不重烘导航、不重打包。
    # 2026-09-15 头目 / 岛主 R2–R4：C / D 带队是岛主（穗镰、悬根猎首），S1 / S2 / S3 / F 与 K1–K3 中继平台带队是头目；
    # 同 R1 只换带队档次，id、marker、人数都不变。
    'C': ('EnemySpawn_C', 3, False, 'Scav', 'Lord'),
    'C_02': ('Search_C_02', 3, False, 'Scav', 'Scav'),
    'D': ('EnemySpawn_D', 3, False, 'Scav', 'Lord'),
    'D_02': ('Search_D_02', 3, False, 'Scav', 'Scav'),
    'E': ('Relay_DE', 3, False, 'Scav', 'Scav'),
    'E_02': ('Relay_GE', 3, False, 'Scav', 'Scav'),
    # 2026-09-14 头目 / 岛主 R1：G 组带队换成岛主「残星匠首」、S4 组带队换成头目「瞭台观星手」（SkyIslandBossRules）；
    # id、marker、人数都不变，修星灯与观星镜的前置自然包含它们。
    'G': ('EnemySpawn_G', 3, False, 'Scav', 'Lord'),
    'G_02': ('Search_G_02', 3, False, 'Scav', 'Scav'),
    'S1': ('EnemySpawn_S1', 3, False, 'Scav', 'Chief'),
    'S2': ('EnemySpawn_S2', 3, False, 'Scav', 'Chief'),
    'S3': ('EnemySpawn_S3', 3, False, 'Scav', 'Chief'),
    'S4': ('EnemySpawn_S4', 3, False, 'Scav', 'Chief'),
    'F': ('Search_F_02', 3, False, 'Scav', 'Chief'),
    'Zheling': ('EnemySpawn_F', 1, True, 'Champion', 'Champion'),
    'BellKeeper': ('EnemySpawn_H', 3, True, 'Scav', 'Champion'),
    'Storm': ('POI_E', 3, True, 'Elite', 'Storm'),
    'K1_Relay': ('Relay_K1', 3, False, 'Scav', 'Chief'),
    'K2_Relay': ('Relay_K2', 3, False, 'Scav', 'Chief'),
    'K3_Relay': ('Relay_K3', 3, False, 'Scav', 'Chief'),
    'E_03': ('EnemySpawn_E', 3, False, 'Scav', 'Elite'),
    'H_02': ('Search_H_02', 3, False, 'Scav', 'Elite'),
    # 2026-09-14 B 轮：噬风·回响。同一处风眼、首战的编成，独立 id（沿用 "Storm" 会被一次性判定当成已清场）。
    'StormEcho': ('POI_E', 3, True, 'Elite', 'Storm'),
}


NEW_SOURCES = (
    'SkyIslandLootTables.cs', 'SkyIslandLootPools.cs', 'SkyIslandRewardCrate.cs',
    'SkyIslandScavenging.cs', 'SkyIslandEnemyTiers.cs', 'SkyIslandStormBoss.cs',
    'SkyIslandBounty.cs', 'SkyIslandServices.cs', 'SkyIslandEnemyTier.cs',
)


# 真实作者布局里的标记集合：搜刮点与遭遇点的 marker 必须实际存在。
AUTHOR_MARKERS = {
    m['id'] for m in json.loads(
        (ROOT / 'ArtSource/SkyIsland/layout.json').read_text(encoding='utf-8'))['markers']
}


def source(name):
    return clean_source((SKY / name).read_text(encoding='utf-8'))


def or_terms(condition):
    """顶层按 `||` 拆条件（括号内的 || 不算，`(a || b) && c` 不该被拆开）。"""
    parts, depth, start, i = [], 0, 0, 0
    while i < len(condition):
        ch = condition[i]
        if ch == '(':
            depth += 1
        elif ch == ')':
            depth -= 1
        elif depth == 0 and condition.startswith('||', i):
            parts.append(condition[start:i])
            start = i + 2
            i += 1
        i += 1
    parts.append(condition[start:])
    return [p.strip() for p in parts]


def combat_gate_first(body):
    """战斗门必须是方法**开头那串早退卫句**里的一条，而且真的拦得住。

    接受（强度相同，都是「战斗时一定 return」）：
        if (BlockedByCombat()) return;
        if (disposed || 别的 || BlockedByCombat()) return;    纯 || 链，任一项为真即拦
        if (disposed) return;  if (BlockedByCombat()) return; 拆成两条卫句
    拒绝（都拦不住）：
        if (A && BlockedByCombat()) return;    A 为假就漏过去
        if (!BlockedByCombat()) return;        正好反了
        干了正事之后才判                        前面那段已经在战斗中跑过了
        整条没了
    """
    # 只扫方法开头连续的 `if (...) return;`；遇到第一条别的语句就停——
    # 门挪到正事后面就等于没门。
    for m in re.finditer(r'(?:^|;|\{|\})\s*if \((.+?)\) return;', body, re.S):
        prefix = body[:m.start()]
        # 前面只允许有空白与 `{`：一旦出现真正的语句，后面的判断就不算卫句了。
        if prefix.strip(' \t\r\n{'):
            break
        if 'BlockedByCombat()' in m.group(1):
            return 'BlockedByCombat()' in or_terms(m.group(1))
        # 这条卫句不是战斗门，继续往下看下一条卫句。
        body = body[m.end():]
        return combat_gate_first(body)
    return False


def check_loot_anchors():
    tables = source('SkyIslandLootTables.cs')
    anchors = re.findall(
        r'Anchor\("([A-Za-z0-9_]+)",\s*"([A-Za-z0-9_]+)",\s*([0-9.]+)f,\s*([0-9.]+)f,\s*'
        r'SkyIslandLootTier\.(\w+),\s*"([A-Za-z0-9]+)"\)', tables)
    assert len(anchors) == EXPECTED_TOTAL, 'Sky Island loot anchors changed: %d' % len(anchors)
    ids = [a[0] for a in anchors]
    assert len(set(ids)) == len(ids), 'Duplicate loot anchor id'
    regions = {}
    tiers = {}
    for anchor_id, marker, bearing, distance, tier, region in anchors:
        regions[region] = regions.get(region, 0) + 1
        tiers[tier] = tiers.get(tier, 0) + 1
        assert 4.0 <= float(distance) <= 12.0, 'Anchor %s offset out of sane range' % anchor_id
        assert 0.0 <= float(bearing) < 360.0, 'Anchor %s bearing out of range' % anchor_id
        # 搜刮点只能挂在**真实存在的**作者标记上：新增标记需要重建 54 MB 场景包，
        # 而写错名字在运行时只会静默跳过该点（Find 返回 null），编译与其它守卫都查不出来。
        assert marker in AUTHOR_MARKERS, 'Anchor %s references a marker absent from the author layout: %s' % (
            anchor_id, marker)
    assert regions == EXPECTED_REGION_COUNTS, 'Loot coverage per region changed: %r' % regions
    assert tiers == EXPECTED_TIER_COUNTS, 'Loot tier mix changed: %r' % tiers
    # 品质带必须单调递增且档次之间有区分度，否则「深处更值钱」这条设计承诺就是空的。
    # 只钉「赋值语句在位」是没断言：这里解析方法体，把每档的实际数字取出来比。
    bands = {}
    for accessor in ('MinQuality', 'MaxQuality'):
        marker = 'internal static int %s(SkyIslandLootTier tier)' % accessor
        assert marker in tables, 'Quality band accessor missing: ' + accessor
        body = tables.split(marker, 1)[1].split('\n        }', 1)[0]
        values = dict(re.findall(r'if \(tier == SkyIslandLootTier\.(\w+)\) return (\d+);', body))
        default = re.search(r'\n\s*return (\d+);', body)
        assert default, 'Quality band %s has no default branch' % accessor
        values['Supply'] = default.group(1)
        bands[accessor] = {k: int(v) for k, v in values.items()}
    assert bands['MinQuality'] == {'Supply': 1, 'Voyage': 2, 'Starworks': 4}, \
        'Loot minimum quality band changed: %r' % bands['MinQuality']
    # 游戏一共 8 档；最深一档必须够得到顶档，否则第 8 档物品在天空岛永远刷不出来。
    assert bands['MaxQuality'] == {'Supply': 3, 'Voyage': 5, 'Starworks': 8}, \
        'Loot maximum quality band changed: %r' % bands['MaxQuality']
    for tier_name in ('Supply', 'Voyage', 'Starworks'):
        assert bands['MinQuality'][tier_name] < bands['MaxQuality'][tier_name], \
            'Quality band inverted for ' + tier_name
    # 保底只给「赚来的」奖励，且必须落在该档常规带内。
    guarantee_body = tables.split('internal static int GuaranteeMinQuality(SkyIslandLootTier tier)', 1)[1] \
        .split('\n        }', 1)[0]
    guarantees = dict(re.findall(r'if \(tier == SkyIslandLootTier\.(\w+)\) return (\d+);', guarantee_body))
    assert guarantees == {'Starworks': '6', 'Voyage': '4'}, 'Guarantee bands changed: %r' % guarantees
    assert 'return 0;' in guarantee_body, 'Supply tier must have no guarantee'
    for tier_name, floor in guarantees.items():
        assert bands['MinQuality'][tier_name] <= int(floor) <= bands['MaxQuality'][tier_name], \
            'Guarantee floor for %s falls outside its own quality band' % tier_name
    # 件数同样必须随档次单调不减。历史教训：航务补给曾经是 2–4、星工遗存只有 2–3，
    # 中段区域比全图最深处出得还多，与品质带的递增方向相反，而件数一个数字都没被钉。
    counts = {}
    for accessor in ('MinCount', 'MaxCount'):
        marker = 'internal static int %s(SkyIslandLootTier tier)' % accessor
        assert marker in tables, 'Item count accessor missing: ' + accessor
        body = tables.split(marker, 1)[1].split('\n        }', 1)[0]
        values = dict(re.findall(r'if \(tier == SkyIslandLootTier\.(\w+)\) return (\d+);', body))
        ternary = re.search(r'return tier == SkyIslandLootTier\.(\w+) \? (\d+) : (\d+);', body)
        if ternary:
            assert ternary.group(2) != ternary.group(3), 'Degenerate ternary: both branches return the same count'
            values[ternary.group(1)] = ternary.group(2)
            values['Voyage'] = values['Starworks'] = ternary.group(3)
        else:
            default = re.search(r'\n\s*return (\d+);', body)
            assert default, 'Item count %s has no default branch' % accessor
            values['Supply'] = default.group(1)
        counts[accessor] = {k: int(v) for k, v in values.items()}
    # owner 2026-10-01：每箱 3–7 格（含保底的一格岛上特产），生活物资 3–4、航务补给 4–6、星工遗存 5–7。
    assert counts['MinCount'] == {'Supply': 3, 'Voyage': 4, 'Starworks': 5}, \
        'Loot minimum counts changed: %r' % counts['MinCount']
    assert counts['MaxCount'] == {'Supply': 4, 'Voyage': 6, 'Starworks': 7}, \
        'Loot maximum counts changed: %r' % counts['MaxCount']
    for accessor, table in counts.items():
        ordered = [table['Supply'], table['Voyage'], table['Starworks']]
        assert ordered == sorted(ordered), \
            '%s must not invert against the quality bands: %r' % (accessor, ordered)
    slot_min = re.search(r'internal const int CrateMinSlots = (\d+);', tables)
    slot_max = re.search(r'internal const int CrateMaxSlots = (\d+);', tables)
    assert slot_min and slot_max and (int(slot_min.group(1)), int(slot_max.group(1))) == (3, 7), \
        'Crate slot clamp must stay at owner 2026-10-01 [3, 7]'
    capacity = re.search(r'internal const int InventoryCapacity = (\d+);', source('SkyIslandRewardCrate.cs'))
    assert capacity and int(slot_max.group(1)) < int(capacity.group(1)), 'Crate slots must fit in the crate inventory'
    for tier_name in ('Supply', 'Voyage', 'Starworks'):
        assert 3 <= counts['MinCount'][tier_name] <= counts['MaxCount'][tier_name] <= 7, \
            'Crate budget broken for ' + tier_name
    # 富裕岛区（格子数 +1）与巡守 rank ≥ 6 的岛区是同一批：换岛区分级时两边一起改。
    rich_body = tables.split('internal static bool IsRichRegion(string region)', 1)[1].split('\n        }', 1)[0]
    rich = set(re.findall(r'case "(\w+)":', rich_body))
    patrol_ranks = json.loads((ROOT / 'Assets/Data/SkyIsland/Patrols.json').read_text(encoding='utf-8-sig'))
    profiles = patrol_ranks.get('profiles', patrol_ranks) if isinstance(patrol_ranks, dict) else patrol_ranks
    deep = {row['regionId'] for row in profiles if int(row['rank']) >= 6}
    assert rich == deep == {'F', 'G', 'H', 'S3', 'S4'}, 'Rich loot regions drifted from patrol rank >= 6: %r / %r' % (rich, deep)
    roll = tables.split('internal static int RollCount(SkyIslandLootTier tier, string region, Random random)', 1)
    assert len(roll) == 2, 'RollCount must take the anchor region'
    roll = roll[1].split('\n        }', 1)[0]
    for token in ('IsRichRegion(region) ? RichRegionBonus : 0', 'ClampSlots(MinCount(tier) + bonus)',
                  'ClampSlots(MaxCount(tier) + bonus)', 'min + random.Next(max - min + 1)'):
        assert token in roll, 'RollCount must shift by region richness and clamp into [3, 7]: ' + token
    assert 'MarkerClearance = 4.5f' in tables, 'Marker clearance must stay >= interaction pick radius'
    assert 'ActivationRange = 72f' in tables, 'Scavenging activation gate changed'
    # Mono 与 .NET Core 的 string.GetHashCode 口径不同，抽样必须用自带稳定散列。
    assert 'StableHash' in tables and 'GetHashCode' not in tables, 'Loot sampling must not use string.GetHashCode'


def check_pools():
    pools = source('SkyIslandLootPools.cs')
    # 官方 Search 在结果为空时会自行降级 quality 反复重搜，会把星工遗存悄悄降成杂物。
    assert 'ItemAssetsCollection.GetAllTypeIds(filter)' in pools, 'Pool query must use GetAllTypeIds'
    assert 'ItemAssetsCollection.Search(' not in pools, 'Never use the down-grading official Search for tiered loot'
    assert 'LootBlacklistRegistry.Contains(ids[i])' in pools, 'Custom content must be excluded via the loot blacklist'
    assert 'result.Sort()' in pools, 'Pool order must be stable across machines for the seeded stream'
    assert 'internal static int[] GetGuaranteeBand(SkyIslandLootTier tier)' in pools, 'Guarantee band query missing'
    assert 'int key = minQuality * 100 + maxQuality' in pools, 'Pools must cache per quality band, not per tier'
    assert 'ResetStaticCaches' in pools, 'Pool cache needs a lifecycle reset'
    # 只缓存完整跑完的查询：标签表还没就绪、或查询中途抛异常时得到的空池若也进缓存，缓存要到模块销毁才清，
    # 本进程之后每一趟出击的箱子都是空的（2026-09-10 全方位审核）。
    query = pools.split('int key = minQuality * 100 + maxQuality', 1)[1].split(chr(10) + '        }', 1)[0]
    # 2026-09-12：缓存从一行变成一个块（池子 + 权重表一起进缓存），判据改为「写缓存必须在 complete 门内」。
    assert 'if (complete)' in query, 'Only a fully completed pool query may be cached'
    guarded = query.split('if (complete)', 1)[1]
    for token in ('cache[key] = cached;', 'weights[key] = cumulative;'):
        assert token in guarded, '未完整跑完的查询不得进缓存：' + token + ' 必须在 complete 门内'
    assert query.split('if (complete)', 1)[0].count('cache[key]') == 0,         '写池子缓存不得排在 complete 门之前'
    # 上面的「必须在 complete 门内 + 门之前不得出现」两条合起来已经等价于原来那条负向正则，
    # 且对「一行」与「一个块」两种写法都成立（2026-09-12 缓存改成块之后，原正则恒假红）。
    assert query.index('result.AddRange(unique);') < query.index('complete = true;'), \
        'complete must be set only after the pool was actually built'
    # 单件价值上限（CR-2026-09-11-001）：品质带内按种类均匀抽，皇冠（21,593,218）与两把神秘钥匙（15–25 万）会把整张图的经济抹平。
    assert 'result.RemoveAll(id => !WithinValueCap(id));' in query, 'Island pools must drop collectibles above the value cap'
    assert query.index('result.AddRange(unique);') < query.index('result.RemoveAll(id => !WithinValueCap(id));') \
        < query.index('complete = true;'), 'The value cap must filter the built pool before it is marked complete and cached'
    value_cap = pools.split('private static bool WithinValueCap(int typeId)', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'SkyIslandLootTables.AllowedInPool(prefab.Value)' in value_cap, \
        'The value cap must read the official prefab value through the shared pure rule'
    # CR-2026-09-12-019：抽样必须按品质加权，不能回到「在 TypeID 清单上均匀抽」。
    crate = source('SkyIslandRewardCrate.cs')
    assert 'SkyIslandLootPools.Pick(tier, i == 0 && guaranteeTopBand, random)' in crate,         '装箱必须走按品质加权的 Pick；均匀抽会让高品质按"种类多少"决定概率'
    assert 'random.Next(source.Length)' not in crate,         '装箱不得退回在 TypeID 清单上均匀抽'
    pools = source('SkyIslandLootPools.cs')
    for token, why in (
            ('SkyIslandLootTables.QualityWeight(quality, minQuality)', '权重必须相对本带下界算'),
            ('prefab.Quality', '权重要读官方品质，不能凭 TypeID 猜'),
            ('weights.Clear()', '权重表必须与池子一起在模块销毁时释放')):
        assert token in pools, '按品质加权的接线缺失：' + why + '（缺 ' + token + '）'
    tables_src = source('SkyIslandLootTables.cs')
    assert 'internal const double QualityFalloffPerStep = 0.6;' in tables_src,         '品质衰减系数被改动：这是经济口径，改它要同步 Wiki 与 CODE_REVIEW_FINDINGS'
    assert 'internal const int MaxPoolItemValue = 100000;' in source('SkyIslandLootTables.cs'), \
        'Island pool value cap changed: the crown (21.6M) and the mysterious keys (150-250k) must stay out'
    # 排除口径必须走共享策略：只给 excludeTags 会漏掉 DestroyOnLootBox / DontDropOnDeadInSlot /
    # LockInDemoTag 这三类「设计上不该进箱子」的物品（既有 Boss 奖池一直在排它们）。
    assert 'LootExcludeTagPolicy.BuildExcludeTags(' in pools, \
        'Pool exclusions must come from the shared policy, not a local hand-written list'
    # 池形状必须与既有 Boss 奖池一致：逐 tag requireTags 再取并集，
    # 否则无 tag 物品（占位件、内部道具、无标签任务件）会整批落进池子。
    assert 'filter.requireTags = new[] { tag }' in pools, \
        'Pool must be built per official tag so untagged items stay out'
    assert 'foreach (Tag tag in tags.AllTags)' in pools, 'Pool must iterate the official tag set'

    # 搜刮箱的类别池（owner 2026-10-01）与通用带同一套口径：不降级、共享排除、黑名单、价值上限、只缓存完整查询、按品质加权；
    # 另照敌人配枪口径排除本 Mod 500xxx。
    category = pools.split('internal static int[] GetCategoryBand(SkyIslandLootCategory category, int minQuality, int maxQuality)', 1)
    assert len(category) == 2, 'Category pool query missing'
    category = category[1].split(chr(10) + '        }', 1)[0]
    for token in ('ItemAssetsCollection.GetAllTypeIds(filter)', 'LootExcludeTagPolicy.BuildExcludeTags(',
                  'filter.requireTags = new[] { tag }', 'foreach (Tag tag in CategoryTags(tags, category))',
                  'LootBlacklistRegistry.Contains(ids[i])', 'SkyIslandEnemyArmoryRules.IsOwnModItem(ids[i])',
                  'result.RemoveAll(id => !WithinValueCap(id));', 'result.Sort()',
                  'BuildCumulativeWeights(cached, minQuality)'):
        assert token in category, 'Category pool must keep the island pool contract: ' + token
    assert 'ItemAssetsCollection.Search(' not in category, 'Category pools must not use the down-grading Search'
    assert 'if (complete)' in category and category.split('if (complete)', 1)[0].count('cache[key]') == 0, \
        'Category pools may cache only completed queries'
    assert category.index('result.AddRange(unique);') < category.index('result.RemoveAll(id => !WithinValueCap(id));') \
        < category.index('complete = true;'), 'Category pool value cap must run before the query is marked complete'
    pick_category = pools.split('internal static int PickCategory(', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'return Pick(tier, false, random);' in pick_category and 'PickFrom(band, CategoryKey(category, min, max), random)' in pick_category, \
        'Category picks must stay quality weighted and General must be the regular band without the guarantee'
    assert '(int)category * 1000 + minQuality * 100 + maxQuality' in pools, 'Category cache keys must not collide with band keys'
    prewarm = pools.split('internal static IEnumerator Prewarm()', 1)[1].split(chr(10) + '        }', 1)[0]
    cat_loop = prewarm.split('for (int c = 0; c < categoryBands.Length; c++)', 1)
    assert 'int[][] categoryBands = SkyIslandLootTables.PrewarmCategoryBands();' in prewarm and len(cat_loop) == 2, \
        'Category pools must be prewarmed on the assembly path'
    cat_loop = cat_loop[1].split(chr(10) + '            }', 1)[0]
    assert cat_loop.index('IsCategoryCached(') < cat_loop.index('GetCategoryBand(') < cat_loop.index('yield return null;'), \
        'Category prewarm must skip cached pools and yield one frame per built pool'
    assert prewarm.index('categoryBands') < prewarm.index('SkyIslandEnemyArmory.Prewarm()'), \
        'Category pools are prewarmed together with the loot bands'
    category_bands = source('SkyIslandLootTables.cs').split('internal static int[][] PrewarmCategoryBands()', 1)[1].split('\n        }', 1)[0]
    assert 'PoolCategories' in category_bands and 'MinQuality(tiers[i]), MaxQuality(tiers[i])' in category_bands, \
        'Category prewarm must cover every tier x every category of the regular band'

    policy = clean_source((ROOT / 'Config/LootExcludeTagPolicy.cs').read_text(encoding='utf-8'))
    for token in ('tagsData.DestroyOnLootBox', 'tagsData.DontDropOnDeadInSlot',
                  'tagsData.LockInDemoTag', 'TryFindQuestTag(tagsData)'):
        assert token in policy, 'Shared loot exclusion dropped a tag: ' + token
    # 既有 Boss 奖池必须复用同一份列表，否则两条路又会各写各的。
    loot = clean_source((ROOT / 'LootAndRewards/LootAndRewards.cs').read_text(encoding='utf-8'))
    assert 'return LootExcludeTagPolicy.BuildExcludeTags(tagsData, includeCharacterTag);' in loot, \
        'The boss loot pool must delegate its exclusions to the shared policy'


def check_crate():
    crate = source('SkyIslandRewardCrate.cs')
    # 官方 LootBoxLoader.Awake 会按位置哈希随机 SetActive 并写 inLevelData；必须在 Awake 之前摘掉。
    assert 'staging.SetActive(false)' in crate, 'Crate must be instantiated under an inactive parent'
    assert 'LootBoxLoader loader = box.GetComponent<LootBoxLoader>()' in crate, 'Crate must strip the official loader'
    # Destroy 帧末才移除组件，而 SetParent 到活动父节点会在本帧触发 Awake，
    # LootBoxLoader.Awake 照样会按位置哈希把箱子随机 SetActive(false)。必须 DestroyImmediate。
    assert 'UnityEngine.Object.DestroyImmediate(loader)' in crate, \
        'Loader must be removed immediately; deferred Destroy still lets Awake run on activation'
    build = crate.split('internal static InteractableLootbox Build(', 1)[1].split('\n        }', 1)[0]
    assert build.index('DestroyImmediate(loader)') < build.index('SetParent(parent, true)'), \
        'Loader must be stripped while the clone is still inactive'
    assert build.index('box.transform.position = position') < build.index('SetParent(parent, true)'), \
        'World position must be final before activation; official code keys off transform.position'
    assert 'InteractableLootboxInventoryHelper.EnsureLocalInventory' in crate, 'Crates need independent local inventories'
    # InstantiateSync 缺资源时返回空壳 FallbackItem，既不为 null 也不抛；而官方 InstantiateFallbackItem
    # 把**同一个 TypeID** 写回去，回读 TypeID 分辨不出它（2026-09-10 全方位审核核对反编译源）。
    # 必须在实例化之前问 GetPrefab；TypeID 回读只留作第二道防线。
    fill = crate.split('internal static int Fill(', 1)[1].split('\n        }', 1)[0]
    assert 'ItemAssetsCollection.GetPrefab(typeId) == null' in fill, \
        'Crate fill must check the prefab before InstantiateSync; a FallbackItem shell carries the same TypeID'
    assert fill.index('ItemAssetsCollection.GetPrefab(typeId)') < fill.index('ItemAssetsCollection.InstantiateSync(typeId)'), \
        'The prefab check must run before instantiation'
    assert 'item.TypeID != typeId' in fill, 'Keep the null/TypeID read-back as a second line of defence'
    # 一件都没装进去的箱子必须收回并报失败：委托谢礼「先送达再消费」全靠 Create 的返回值，
    # 把空箱也算建成，玩家交了单拿到空箱，委托却已经被消耗。
    create = crate.split('internal static bool Create(', 1)[1].split('\n        }', 1)[0]
    empty = create.split('if (added == 0)', 1)
    assert len(empty) == 2, 'A crate that received no item must be withdrawn, not reported as built'
    empty_branch = empty[1].split('}', 1)[0]
    assert 'Destroy(box.gameObject)' in empty_branch and 'return false;' in empty_branch, \
        'An empty crate must be destroyed and reported as a failure so bounty rewards are not consumed'
    assert create.index('if (added == 0)') < create.index('return true;'), \
        'The empty-crate check must run before the crate is reported as built'
    assert 'item.DestroyTree()' in crate, 'Failed item must not leak as a free-floating object'
    # 官方 CreateLocalInventory() 只 AddComponent<Inventory>()，NeedInspection 字段默认 false、
    # 容量是默认 64。不补就得到「开箱即全明牌」的箱子，与本 Mod 其余三条建箱路径和原版都不一致。
    assert 'box.needInspect = true' in crate, 'Crate must keep the official inspect flow'
    assert 'box.Inventory.NeedInspection = true' in crate, \
        'A local inventory never inherits needInspect; it must be set explicitly'
    assert 'box.Inventory.SetCapacity(InventoryCapacity)' in crate, \
        'fallbackCapacity only applies on the fallback path; capacity must be set explicitly'
    # owner 2026-10-01：搜刮点箱子交互名「搜集」、去掉尸体箱预制体的「搬起」；只在激活前改，只对搜刮点。
    assert 'string name, out string error, bool searchCache = false, bool sharedWorld = false)' in crate, 'Build must default to the official private earned crate'
    assert 'if (searchCache) PrepareSearchCache(box);' in build, 'Search-cache preparation must be opt-in'
    assert build.index('PrepareSearchCache(box)') < build.index('SetParent(parent, true)'), \
        'Carry interaction and the name key must be changed while the clone is still inactive (before Awake / Start)'
    assert build.index('SetActive(true)') < build.index('box.interactableGroup = false') , \
        'The group flag is decided after activation through the official GetInteractableList'
    assert 'if (searchCache && box.GetInteractableList().Count <= 1) box.interactableGroup = false;' in build, \
        'Only a crate left alone in its group may switch the group off'
    prepare = crate.split('private static void PrepareSearchCache(InteractableLootbox box)', 1)[1].split('\n        }', 1)[0]
    for token in ('GetComponentsInChildren<InteractableCarriable>(true)', 'UnityEngine.Object.DestroyImmediate(carry);',
                  'UnityEngine.Object.DestroyImmediate(trigger);', 'GetComponentsInChildren<Carriable>(true)',
                  'LootboxDisplayNameKeyField.SetValue(box, SearchNameKey);'):
        assert token in prepare, 'Search-cache preparation incomplete: ' + token
    assert 'carry.gameObject != box.gameObject' in prepare, 'Never strip the crate\'s own interaction collider'
    assert 'GetField("displayNameKey", BindingFlags.Instance | BindingFlags.NonPublic)' in crate, \
        'The official name key is private and only read before Start'
    assert 'LocalizationHelper.InjectLocalization(SearchNameKey, L10n.T("搜集", "Search"));' in crate, \
        'Search name must be bilingual and resolved at use time'
    for earned in ('internal static bool Create(', 'internal static bool CreateWithGoods('):
        body = crate.split(earned, 1)[1].split('\n        }', 1)[0]
        assert 'Build(parent, position, 0f, name, out error, false, sharedWorld);' in body, earned + ' must keep the official earned crate and opt into shared inventory explicitly'


def check_scavenging():
    scav = source('SkyIslandScavenging.cs')
    assert 'InteractableLootbox.OnStartLoot += OnStartLoot' in scav, 'Loot progress needs the official open event'
    assert 'InteractableLootbox.OnStartLoot -= OnStartLoot' in scav, 'Event subscription must be released'
    assert 'SkyIslandRewardCrate.Build' in scav and 'SkyIslandRewardCrate.FillScavenge(' in scav, 'Reuse the shared crate builder'
    assert '"SkyIslandLoot_" + point.Anchor.Id, out error, true);' in scav, 'Scavenging crates must opt into the search name'
    # 4.12 门控：进入范围才建箱，一次一个；不在进图时预生成整图战利品。
    assert 'if (best != null) Build(best);' in scav, 'Only one crate may be built per tick'
    assert 'SkyIslandLootTables.ActivationRange' in scav, 'Crate construction must be range gated'
    assert 'TooCloseToMarker' in scav and 'TooCloseToPlacedPoint' in scav, 'Placement must avoid interaction competition'
    assert 'Physics.CheckCapsule' in scav and 'Physics.Raycast' in scav, 'Placement needs ground and wall checks'
    body = scav.split('public void Dispose()', 1)[1]
    assert 'UnityEngine.Object.Destroy(point.Box.gameObject)' in body, 'Session exit must destroy crates it owns'
    # owner 2026-09-30：搜刮箱头顶不挂浮空字（旧的 39 块档次牌子连同距离门控一起删掉）。
    assert 'TextMeshPro' not in scav and 'AttachLabel' not in scav, 'Crates must not carry floating world text'
    # 地上捡到的箱子不得开保底：十个星工遗存箱各保底一件高品质，一趟就发烂了。
    fill_call = scav.split('SkyIslandRewardCrate.FillScavenge(', 1)[1].split(');', 1)[0]
    assert 'true' not in fill_call, 'Found loot must not request the guaranteed top band'
    crate = source('SkyIslandRewardCrate.cs')
    fill = crate.split('internal static int FillScavenge(', 1)[1].split('\n        }', 1)[0]
    assert 'Pick(tier, true' not in fill and 'GetGuaranteeBand' not in fill, 'Found loot must not use the guarantee band'
    order = ['SkyIslandLootTables.RollCount(tier, anchor.Region,', 'SkyIslandItemRules.IslandStapleFor(tier,',
             'SkyIslandBossRules.HunterIslandExtraRoll(', 'SkyIslandLootTables.OfficialSlots(slots, extra != 0)',
             'SkyIslandLootPools.PickCategory(category, tier, random)', 'SkyIslandLootPools.Pick(tier, false, random)',
             'SkyIslandLootTables.RollAmmoStack(tier, random)']
    at = -1
    for token in order:
        found = fill.find(token, at + 1)
        assert found > at, 'Scavenge fill order broken (count -> staple -> extra -> categories -> fallback -> ammo stack): ' + token
        at = found
    for stream in ('"count:" + anchor.Id', 'anchor.Id + "#staple"', 'anchor.Id + "#island"', 'CreateStream(raidSeed, anchor.Id)'):
        assert stream in fill, 'Every part of a crate rolls on its own fixed stream: ' + stream
    assert 'if (typeId == 0 && category != SkyIslandLootCategory.General)' in fill, 'Empty category pools fall back to the regular band'
    assert 'category == SkyIslandLootCategory.Ammo ? SkyIslandLootTables.RollAmmoStack(tier, random) : 1' in fill, \
        'Only ammo comes in random stacks'
    add = crate.split('private static bool AddStack(', 1)[1].split('\n        }', 1)[0]
    assert add.index('ItemAssetsCollection.GetPrefab(typeId) == null') < add.index('ItemAssetsCollection.InstantiateSync(typeId)'), \
        'Crate fill must check the prefab before InstantiateSync'
    assert 'item.TypeID != typeId' in add and 'Mathf.Clamp(amount, 1, Mathf.Max(1, item.MaxStackCount))' in add, \
        'One slot is one stack clamped by the official stack limit'


def check_enemy_tiers():
    tiers = source('SkyIslandEnemyTiers.cs')
    # 档次枚举单独放在无依赖文件里，隔离回归才能只链接它。
    enum_source = source('SkyIslandEnemyTier.cs')
    for name in ('Scav = 0', 'Elite = 1', 'Champion = 2', 'Storm = 3'):
        assert name in enum_source, 'Enemy tier ordinal changed: ' + name
    assert 'using ' not in enum_source, 'Tier enum file must stay dependency free'
    assert 'MaterialPropertyBlock' in tiers, 'Tint must go through a property block'
    assert 'renderer.GetPropertyBlock' in tiers and 'renderer.SetPropertyBlock' in tiers, \
        'Tint must be applied through the renderer property block'
    assert 'HasProperty(' in tiers, 'Tint must probe the material for a usable color property'
    assert re.search(r'renderer\.sharedMaterial\s*=', tiers) is None, 'Never assign sharedMaterial; it pollutes every same-model enemy'
    # 只缩放模型：角色 transform 不动，碰撞体与导航半径保持官方口径。
    assert 'character.characterModel.transform.localScale' in tiers, 'Tier scaling must target the model only'
    assert re.search(r'character\.transform\.localScale\s*=', tiers) is None, 'Never scale the character transform'
    # 基础属性已迁到生成前的固定原版参照；SkyIslandCombatBalanceGuard 钉倍率（×3 / 感知 ×1.5）、基准快照和创建时序。
    from SkyIslandCombatBalanceGuard import check as check_combat_balance
    check_combat_balance(ROOT)
    # Champion 保留自己的脸与名字，染色/放大会毁掉具名角色的辨识度。
    champion = tiers.split('internal static void Apply(', 1)[1].split('\n        }', 1)[0]
    assert 'decorate = tier != SkyIslandEnemyTier.Champion' in champion, 'Champions must skip appearance decoration'
    assert 'ApplyStoryChampion' in tiers, 'Named story foes need their own entry point'
    # HealthBar 有 `if (!characterPreset.showName) return;` 的门控，只改 nameKey 血条上根本不显示。
    # 精英与 Boss 必须显式打开。
    assert 'if (tier != SkyIslandEnemyTier.Scav) character.characterPreset.showName = true;' in tiers, \
        'Renaming a tier without enabling showName leaves the health bar unchanged'
    # Scav 不改名：2026-10-01 起小兵的底模是抽到的那位官方 Boss（SkyIslandEnemySources），
    # 头顶就该是 Boss 自己的名字（Killa、Tagilla……），不再是「拾荒者」，也不硬套一个岛区名。
    assert 'if (decorate && tier != SkyIslandEnemyTier.Scav)' in champion, \
        'Plain island enemies must keep their own official boss name'
    # 身份与外观仍需幂等；战斗基础数值不再从这里施加。
    # 这两条必须按**方法体**判断：只在整份源码里找 token，删掉一处另一处还在，子串仍会命中。
    assert 'MarkApplied(character)' in champion, 'Tier application must be idempotent'
    champ_body = tiers.split('internal static void ApplyStoryChampion(', 1)[1] \
        .split(chr(10) + '        }', 1)[0]
    assert 'MarkApplied(character)' in champ_body, 'Named champion application must be idempotent too'
    # AI 调参必须用自己的标记：AICharacterController 常常就挂在角色本体上，
    # 共用一个标记会让先跑的 ApplyAi 把后跑的 Apply 一起挡掉。
    apply_ai = tiers.split('internal static void ApplyAi(', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'GetComponent<SkyIslandEnemyAiMark>()' in apply_ai, \
        'AI tuning must be guarded against re-application'
    assert 'AddComponent<SkyIslandEnemyAiMark>()' in apply_ai, 'AI guard must actually set its mark'
    assert 'SkyIslandEnemyTierMark' not in apply_ai, \
        'AI tuning must not reuse the tier mark; it would suppress Apply on the same object'


def check_storm_boss():
    boss = source('SkyIslandStormBoss.cs')
    assert 'PhaseThresholds = { 0.80f, 0.60f, 0.40f, 0.20f }' in boss, 'Storm boss phase thresholds changed'
    assert 'PulseDamage = 38f' in boss and 'PulseRadius = 7f' in boss, 'Storm pulse tuning changed'
    assert 'PulseTelegraph = 1.4f' in boss, 'Storm pulse must stay telegraphed'
    # 相位数是这场 Boss 战的**唯一**节奏来源：只有两档就是「打很久的血包 + 两次特殊时刻」。
    thresholds = re.search(r'PhaseThresholds = \{([^}]*)\}', boss)
    assert thresholds, 'Phase threshold table must stay parseable'
    phases = [float(v.strip().rstrip('f')) for v in thresholds.group(1).split(',') if v.strip()]
    assert len(phases) >= 4, 'The storm needs at least four telegraphed moments, not a long health bar'
    assert phases == sorted(phases, reverse=True), 'Phase thresholds must be listed high to low'
    # 官方 ExplosionManager.CreateExplosion 没有距离衰减，圈内一律吃满伤：
    # 能不能逃掉完全由 半径 ÷ 预警秒数 决定。旧值 9m/1s 需要 9 m/s，贴脸的近战流数学上逃不掉。
    radius = float(re.search(r'PulseRadius = ([\d.]+)f', boss).group(1))
    telegraph = float(re.search(r'PulseTelegraph = ([\d.]+)f', boss).group(1))
    assert radius / telegraph <= 5.5, \
        'First pulse must be escapable at a normal run speed: %.2f m/s required' % (radius / telegraph)
    # 俯视视角下一盏点光源读不出 AoE 边界，而三波 38 伤害站在中心必死：预警必须是贴地圆环。
    assert 'CreateWarningRing' in boss and 'LineRenderer' in boss, 'Storm pulse needs a ground-projected ring'
    assert 'internal static float RadiusForWave(int wave)' in boss, \
        'Wave radius must live in one place so the ring and the damage cannot drift apart'
    assert 'SetRing(ring, RadiusForWave(0)' in boss, 'The telegraph ring must use the real wave radius'
    # 2026-09-23 VB-23：下一波的圈在间隔里用 0.12 s 从上一波半径滑到下一波判定半径，过渡结束恒等于下一波半径。
    assert ('StartCoroutine(EaseRing(ring, RadiusForWave(wave), RadiusForWave(wave + 1)))' in boss
            and 'if (line != null) SetRing(line, to, 1f);' in boss), \
        'Later waves must be telegraphed during the inter-wave gap'
    # 自建伤害三件套：不显式传就会打到玩家自己 / 被当成直接击杀起链。
    detonate = boss.split('private void Detonate(int wave)', 1)[1].split('\n        }', 1)[0]
    assert 'damage.isFromBuffOrEffect = true' in detonate, 'Storm pulse must use the buff/effect channel'
    assert 'damage.fromWeaponItemID = 0' in detonate, 'Storm pulse must not claim a weapon'
    surge_skill = clean_source((ROOT / 'Bestiary/BossEncounters/StormSurgeMapBuff.cs').read_text(encoding='utf-8'))
    assert 'StormSurgeMapBuff.CreateSkillExplosion' in detonate and 'ExplosionFxTypes.normal, SkyIslandImpactFx.StormShake)' in detonate \
        and 'manager.CreateExplosion(center, radius, info, fx, shake, false);' in surge_skill, \
        'Storm pulse must use the official skill explosion with canHurtSelf:false'
    assert 'RadiusForWave(wave)' in detonate, 'Damage radius must come from the shared accessor'
    assert 'health.OnDeadEvent.AddListener(OnDead)' in boss and 'health.OnDeadEvent.RemoveListener(OnDead)' in boss, \
        'Boss death subscription must be paired'
    assert 'SkyIslandRewardCrate.Create' in boss, 'Trophy must reuse the shared crate builder'
    # Boss 战利品与委托谢礼是赚来的，必须开保底。
    assert 'TrophyItemCount, true, true)' in boss, 'Boss trophy must request the guaranteed top band and authoritative shared inventory'
    services = source('SkyIslandServices.cs')
    assert 'BountyRewardItemCount, true)' in services, 'Bounty reward must request the guaranteed top band'
    # 剧情事实挂在本体死亡上：否则杀了 Boss 留着随从离岛，下次还能再刷一次战利品。
    session = source('SkyIslandSession.cs')
    # 2026-09-14 B 轮：回调带上遭遇 id（噬风·回响在方法开头分流到回响遗存），首战的判据不变。
    defeated = session.split('private void OnStormDefeated(string id, Vector3 position)', 1)[1].split('\n        }', 1)[0]
    assert 'SkyIslandStoryAction.StormSlain' in defeated, \
        'Storm flag must be written when the boss itself dies, not only when the whole group is cleared'
    assert defeated.index('StormSlain') < defeated.index('DropTrophy'), \
        'Record the permanent fact before handing out the trophy'
    # 奖励箱不得与噬风自己的尸体箱同点（官方 OnDead 把尸体箱放在倒下位置 +0.1 m）：官方 CA_Interact
    # 按到交互体轴心的距离严格小于取唯一目标，两个箱子几乎重合时总有一个整局选不中（2026-09-10 全方位审核）。
    assert 'SkyIslandRewardCrate.TryFindCratePosition(' in defeated, \
        'The trophy must step away from the boss corpse lootbox'
    assert defeated.index('TryFindCratePosition(') < defeated.index('DropTrophy('), \
        'Placement must be resolved before the trophy is dropped'
    assert 'SkyIslandStormBoss.DropTrophy(root.transform, drop, raidSeed)' in defeated, \
        'The trophy must use the resolved position, not the raw death position'
    # CS1631：catch 子句体内不能 yield return。
    for block in re.findall(r'catch\s*\([^)]*\)\s*\{[^}]*\}', boss):
        assert 'yield return' not in block, 'yield return inside catch is CS1631'


def check_content_table():
    content = source('SkyIslandContent.cs')
    fallback = re.findall(
        r'Encounter\("([A-Za-z0-9_]+)",\s*"([A-Za-z0-9_]+)",\s*(\d+)'
        r'(?:,\s*(true|false))?(?:,\s*SkyIslandEnemyTier\.(\w+))?(?:,\s*SkyIslandEnemyTier\.(\w+))?\)',
        content)
    assert len(fallback) == len(EXPECTED_ENCOUNTERS), 'Fallback encounter count changed: %d' % len(fallback)
    parsed = {}
    for enc_id, marker, count, manual, tier, lead in fallback:
        tier = tier or 'Scav'
        parsed[enc_id] = (marker, int(count), manual == 'true', tier, lead or tier)
    assert parsed == EXPECTED_ENCOUNTERS, 'Fallback encounter table drifted:\n%r' % parsed

    # JSON 与内置表必须逐字段一致：运行时的严格校验会因不一致整表回退，玩家看不到任何报错。
    data = json.loads((ROOT / 'Assets/Data/SkyIsland/World.json').read_text(encoding='utf-8'))
    assert data['version'] == 1, 'World.json version changed without parser review'
    json_table = {}
    for entry in data['encounters']:
        assert set(entry) == {'id', 'marker', 'count', 'manual', 'tier', 'lead'}, \
            'World.json encounter fields must match the strict parser exactly'
        json_table[entry['id']] = (entry['marker'], entry['count'], entry['manual'], entry['tier'], entry['lead'])
    assert json_table == EXPECTED_ENCOUNTERS, 'World.json encounter table drifted:\n%r' % json_table
    assert 'TryParseTier' in content, 'Tier must be parsed from a stable string, not an enum ordinal'
    assert 'known.Tier != parsedTier || known.Lead != parsedLead' in content, 'Parser must verify tier bindings'


def check_story_contract():
    rules = source('SkyIslandStoryRules.cs')
    codec = source('SkyIslandStoryCodec.cs')
    session = source('SkyIslandSession.cs')
    assert 'StormSlain = 32768' in rules, 'Storm flag bit changed; save compatibility depends on it'
    assert 'KnownFlags = 65535' in rules, 'KnownFlags must cover the new bit or decoding rejects every save'
    assert 'SkyIslandStoryAction.StormSlain' in session, 'Storm clear must be recorded through the story funnel'
    # 噬风只在双航标点亮后到场，所以「已击败但航标没亮」必然是坏数据。
    assert 'data.Has(SkyIslandStoryFlag.StormSlain) && !data.BothBeacons' in codec, 'Codec must reject impossible storm state'
    assert '!source.StormResolved' in rules, 'Beating the storm must count as a bell keeper persuasion route'
    assert 'id == "Storm" && (!story.Current.BothBeacons || story.Current.StormResolved)' in session, \
        'Storm challenge must be gated on both beacons and be one-shot'
    assert 'SkyIslandStormBoss.DropTrophy' in session, 'Storm defeat must drop its trophy'


def check_services_and_bounty():
    services = source('SkyIslandServices.cs')
    bounty = source('SkyIslandBounty.cs')
    # 独立出击关卡不保证有 StockShopView，服务一律自带 UI。
    assert 'StockShopView' not in services and 'NPCShopSystem' not in services, \
        'Island services must not depend on the scene-local official shop UI'
    assert 'EconomyManager.IsEnough' in services and 'EconomyManager.Pay' in services, 'Paid services must pre-check then pay'
    assert services.index('EconomyManager.IsEnough') < services.index('EconomyManager.Pay'), \
        'Affordability must be checked before charging'
    # 维修必须走官方口径：按**物品价值**计价（旧的「缺口耐久 × 3」价值无关，
    # 盈亏平衡点在 Value = 6 × MaxDurability，高价值武器会被卖得比官方维修台便宜一到两个数量级），
    # 并且每修一次都要累加永久磨损，否则渡口就是「又便宜又无损」的修理站。
    assert 'RepairPricePerPoint' not in services, 'Flat per-point repair pricing is value-blind; use the official formula'
    assert 'itemValue * (repairAmount / maxDurability) * 0.5f' in services, \
        'Repair price must follow the official value-based formula'
    assert 'item.GetRepairLossRatio()' in services, 'Repair must read the official repair-loss ratio'
    assert 'entry.Item.DurabilityLoss += entry.LostPercentage;' in services, \
        'Repairing must accrue permanent durability loss exactly like the official bench'
    # 入列门与官方维修台 ItemRepairView.CanRepair 一致：Repairable（UseDurability 且带 Repairable 标签）、
    # 剩余上限不低于 1。只看 UseDurability 会把药品、食物这类「用耐久记剩余次数」的物品按维修价补满次数，
    # 官方维修台对它们显示「无法维修」（2026-09-10 全方位审核）。
    assert 'item.Repairable && item.MaxDurabilityWithLoss >= 1f' in services, \
        'Repair eligibility must match the official bench (Repairable tag and at least 1 durability cap left)'
    assert 'item.UseDurability && item.MaxDurability > 0f' not in services, \
        'UseDurability alone admits consumables that count uses through durability'
    # 账户门控读 LevelConfig.accountAvailable，**不是** SaveCharacter：
    # 后者是「是否把主角写回存档」，raid 图里同样为 true（天空岛的官方合同还硬性要求 true），
    # 拿它当账户门控恒真、等于没门控。accountAvailable 才是官方表达「账户在本图可用」的字段。
    assert 'EconomyManager.IsEnough(new Cost((long)price), true, true)' not in services, \
        'Paid services must read the account gate, not hard-code it'
    assert 'LevelConfig.Instance.AccountAvailable' in services, \
        'Account availability must follow LevelConfig.accountAvailable'
    assert 'LevelConfig.SaveCharacter' not in services, \
        'SaveCharacter is not an account gate; it is true on raid maps'
    assert services.count('bool account = AccountAvailable;') >= 2, 'Every paid island service needs the same gate'
    # 苔药必须按缺失血量比例计价，不能是定额。定额 120 + 全额回满 + 120 秒冷却，加上
    # accountAvailable 让银行存款在出击图里也能花，等于岛上根本没有血量压力。
    # 用比例而不是按血量点数，报价与玩家 MaxHealth 的实际量级无关。
    assert 'HealPrice = ' not in services, 'Flat heal pricing removes all attrition pressure from the raid'
    assert 'HealPriceFull = 480' in services, 'Full-restore heal price changed'
    assert 'HealPriceMinimum = 60' in services, 'Heal service floor changed'
    assert 'HealCooldown = 300f' in services, 'Heal cooldown changed'
    heal_price = services.split('internal static int HealPriceFor(float currentHealth, float maxHealth)', 1)[1] \
        .split(chr(10) + '        }', 1)[0]
    assert '(maxHealth - currentHealth) / maxHealth' in heal_price, \
        'Heal price must scale with the missing health fraction, not with absolute points'
    assert 'HealPriceFull * missing' in heal_price, 'Heal price must be derived from the full-restore price'
    # 报价收在 EvaluateHeal（面板按钮状态与点下去共用，2026-09-14 审核 F-06）。
    heal = services.split('private SkyIslandServiceReadiness EvaluateHeal(', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'HealPriceFor(player.Health.CurrentHealth, player.Health.MaxHealth)' in heal, \
        'The heal service must quote through the shared pricing helper'
    # 免费的归航菜如果能回满血，眠苔那副付费苔药就永远没人买。
    meal = services.split('internal string Meal(bool plantingDelivered)', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'player.Health.SetHealth(player.Health.MaxHealth)' not in meal, \
        'The free meal must top up only the gained cap, not fully heal'
    # 晴禾是永久 NPC：与玩家结婚后由婚姻系统接管、不再上岛（SkyIslandResidents 跳过生成，
    # PermanentDuckNpcModule 对 SkyIslandRaid 恒返回 false）。归航菜若只挂在她身上就会永久失联。
    # 苇白的委托早有留言板兜底，这条纪律必须对称。
    world_story = source('SkyIslandWorldStory.cs')
    read_point = world_story.split('internal void ReadPoint(string key, Action recorded)', 1)[1] \
        .split('internal void Talk(', 1)[0]
    assert 'case "Search_C":' in read_point and 'MealChoice(choices);' in read_point, \
        'The homecoming meal needs a world-device fallback for when Qinghe has married and left the island'
    assert 'RuntimeStatModifierTracker.TryAdd' in services, 'Buffs must be tracked'
    disposal = services.split('public void Dispose()', 1)[1]
    assert 'RuntimeStatModifierTracker.RemoveAll(records' in disposal, 'Raid buffs must be removed on session exit'
    assert 'WalkNodeBudget' in services and 'WalkDepthBudget' in services, 'Item tree walk must be bounded'
    assert '"MoveSpeed"' not in services and 'ZombieModeStatNames.MoveSpeed' not in services, \
        'MoveSpeed is an Animator parameter, not a character stat'
    # 委托按出击计，不进存档；写盘只能走剧情服务那一条。
    assert 'SavesSystem' not in bounty, 'Bounty state is per-raid and must not touch saves'
    assert 'baseline = Counter(kind)' in bounty, 'Progress must be measured from an accept-time baseline'
    assert 'BaseThreatTarget = 3' in bounty and 'BaseSalvageTarget = 4' in bounty and 'BaseSurveyTarget = 4' in bounty, \
        'Bounty base targets changed'
    assert 'StarworksFromRound = 3' in bounty, 'Bounty reward escalation changed'
    # 目标只线性增长而保底顶档恒定，没有上限就是可刷的。
    assert 'MaxRounds = 3' in bounty, 'A raid must cap how many contracts can be completed'
    assert 'completedRounds < MaxRounds' in bounty, 'The round cap must actually gate accepting'
    # 退单是「接了才发现做不完」的唯一出口：清场与巡岛的计数源都是持久存档事实，
    # 老档上可能一件都不剩，没有退单就等于把本局委托槽永久卡死。
    abandon = bounty.split('internal bool TryAbandon(out string message)', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'active = SkyIslandBountyKind.None;' in abandon, 'Abandoning must free the contract slot'
    assert 'baseline = 0;' in abandon, 'Abandoning must reset the baseline so re-accepting rebaselines'
    assert 'completedRounds++' not in abandon, 'Abandoning must not count as a completed round'
    # 原设计要求奖励送达与状态推进分开：送不出去时委托必须原样保留。
    claim = bounty.split('internal bool TryClaim(', 1)[1].split('\n        }', 1)[0]
    assert 'if (deliver != null && !deliver(reward))' in claim, 'Claim must deliver before consuming'
    assert claim.index('deliver(reward)') < claim.index('completedRounds++'), \
        'Delivery must be attempted before the round is consumed'
    story = source('SkyIslandWorldStory.cs')
    assert 'contract.TryClaim(reward => session.DropBountyReward(position, reward, round)' in story, \
        'The claim UI must pass the delivery callback, not consume then drop'
    # 谢礼箱不能落在交单锚点上：锚点是苇白本人或风铃集留言板，直接生成会把箱子塞进 NPC/告示牌里
    # 抢同一次交互选择；而且三轮委托的锚点完全相同，箱子会一摞叠在一处，只有最上面那个按得到。
    assert 'BountyRewardBearingStep = 120f' in services, 'Bounty crates must fan out per round'
    assert 'BountyRewardDistance = 3f' in services, 'Bounty crates must stand clear of the hand-in anchor'
    drop = services.split('internal bool DropBountyReward(Vector3 position, SkyIslandLootTier tier, int round)', 1)[1] \
        .split(chr(10) + '        }', 1)[0]
    assert 'BountyRewardBearing + round * BountyRewardBearingStep' in drop, \
        'Each contract round must use its own bearing so crates never stack'
    assert 'SkyIslandRewardCrate.TryFindCratePosition' in drop, \
        'Bounty crates must reuse the shared standable-placement probe'
    # 只派做得完的单：Threats/Survey 的计数源是持久存档事实，老档上可能一件都不剩。
    assert 'session.AvailableBountyProgress(kind) < target' in story, \
        'Contracts must be gated on how much progress this raid can still produce'
    assert 'contract.TryAbandon(out message)' in story, 'The player must always be able to drop a contract'
    assert 'contract.CanAcceptMore' in story, 'The dispatch UI must respect the per-raid round cap'

    # 可完成量必须真的读三个不同寿命的信号源，否则门控是摆设。
    session_src = source('SkyIslandSession.cs')
    available = session_src.split('internal int AvailableBountyProgress(SkyIslandBountyKind kind)', 1)[1] \
        .split(chr(10) + '        }' + chr(10), 1)[0]
    assert 'scavenging.AvailablePoints' in available, 'Salvage availability must come from the scavenging owner'
    assert 'encounters.RemainingClearable' in available, 'Threat availability must exclude already-saved clears'
    # 巡岛按本趟计（2026-09-11 拍板）：按存档首次到访计的话，走遍全岛之后「巡视群岛区域」永久不派。
    assert 'raidRegions.Contains(' in available, 'Survey availability must count regions not yet visited this raid'
    assert 'story.HasVisitedRegion(' not in available, \
        'Survey availability must not read the save-first visit, or the contract dies once the map is explored'
    # 数区域不数 POI 节点：场景包里还有装饰节点 POI_B_Mural，按节点数会把它算成永远去不了的第 13 个区域，
    # 剩 3 个真区域时可完成量算成 4，恰好派得出一张做不完的「巡视群岛区域 ×4」（2026-09-10 全方位审核）。
    survey = available.split('SkyIslandBountyKind.Survey', 1)[1]
    assert 'regionIds' in survey and 'landmarks' not in survey, \
        'Survey availability must count ground regions, not POI nodes (POI_B_Mural is not a region)'
    encounters_src = source('SkyIslandEncounters.cs')
    remaining = encounters_src.split('internal int RemainingClearable', 1)[1].split(chr(10) + '        }', 1)[0]
    # 自动组按出击刷新（短路只留给手动组），所以**不能**再用存档事实过滤可完成量：
    # 沿用旧的 !completed(id) 会让第二次进岛起可完成量恒为 0，「清理航路威胁」永远派不出来。
    assert 'completed(' not in remaining, \
        'Auto encounters respawn each raid; filtering by saved clears zeroes contract availability on revisits'
    assert '!encounter.Manual' in remaining, 'Manual encounters need story prerequisites; do not over-count them'


def check_encounter_refresh():
    """自动组按出击刷新、手动组一次性——这张图能不能算出击图，全押在这一条上。

    历史：所有遭遇（含 13 组自动组）都靠存档 `clearedEncounters` 永久抑制生成，而 39 个
    搜刮点每趟重刷。于是第二次进岛起全岛零敌人、约百件产出（含 ~25 件品质 4–8）无限重复，
    这张 raid 图退化成无风险刷宝台。编译和当时的守卫都查不出来。
    """
    encounters = source('SkyIslandEncounters.cs')
    tick = encounters.split('internal void Tick()', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'if (!BossRushCoop.IsConnected && !encounter.Started && encounter.Manual && completed(encounter.Id))' in tick, \
        'Saved clears may only suppress offline manual encounters; co-op challengers keep personal endings and auto groups respawn each raid'
    # 反例：没有 encounter.Manual 这一项就等于全组永久静音。
    assert 'if (!encounter.Started && completed(encounter.Id)) {' not in tick, \
        'The unconditional short-circuit is what emptied the island on every revisit'
    # 具名剧情对手对本人仍是一次性的；房主旧档不能提前关掉同行的完整挑战。
    session = source('SkyIslandSession.cs')
    assert 'id == "Storm" && (!story.Current.BothBeacons || story.Current.StormResolved)' in session, \
        'The storm must stay one-shot'
    # 判据收在 CanBeginChallenge（剧情面板挂不挂挑战项与点下去共用，2026-09-14 审核 F-28 ②），入口先过它再刷怪。
    begin = encounters.split('internal bool BeginChallenge(string id)', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'if (!CanBeginChallenge(id, out reason)) return false;' in begin, \
        'Starting a manual challenge must go through the shared gate'
    gate = encounters.split('internal bool CanBeginChallenge(string id, out string reason)', 1)[1] \
        .split(chr(10) + '        }', 1)[0]
    assert 'completed(id)' in gate, 'Manual challenges must still be blocked by the saved fact'
    # 剧情装置的前置读的仍是同一份持久事实，重刷的敌群不会把已完成的装置重新锁上。
    rules = source('SkyIslandStoryRules.cs')
    for region in ('D', 'G'):
        assert 'source.EncounterCleared("' + region + '")' in rules, \
            'Beacon prerequisites must keep reading the persistent clear fact: ' + region
    # 战斗探测按半径，不是全图。
    within = encounters.split('internal bool HasLivingEnemiesWithin(Vector3 point, float radius)', 1)[1] \
        .split(chr(10) + '        }', 1)[0]
    assert 'actor.Life.transform.position' in within, 'Proximity must use the live actor position'
    assert 'sqrMagnitude <= squared' in within, 'Proximity must compare squared distances, not call Distance per actor'


def check_session_ownership():
    # 会话每帧子系统 2026-09-29 提取到同一 partial 的 SkyIslandSessionTick.cs（发版审查 A-01），断言照旧针对整个类。
    session = source('SkyIslandSession.cs') + '\n' + source('SkyIslandSessionTick.cs')
    for token in ('scavenging.Tick()', 'scavenging.Dispose()', 'services.Dispose()',
                  'bounty.ReportEncounterCleared()', 'bounty.ReportScavenged', 'bounty.ReportRegionVisited()'):
        assert token in session, 'Session must own the expansion wiring: ' + token
    # 清场回调在存档接受前会每秒重投同一个 id；委托记账必须按 id 幂等，
    # 否则一次延迟保存就把一单委托刷完。区域记账靠 RecordRegionVisited 的新位语义天然幂等。
    assert 'if (bountyCredited.Add(id)) bounty.ReportEncounterCleared();' in session, \
        'Encounter credit must be idempotent against the clear-callback retry loop'
    # 到访记账与区域名共用「脚下那块地」这一个事实源（2026-09-10 全方位审核）。
    # 旧口径「离最近地标 60 米」按作者布局的导航网格复算：主岛上只罩住 30–53% 的可走面积，
    # CS1 / FS3 两座桥的大半段与 C / F 两岛边缘却能提前点亮 S1 / S3 的迷雾并推进「巡视群岛区域」。
    # 几何本身由 tests/SkyIslandRegionResolutionPropertyTest.py 复算并反向验证；这里钉接线。
    assert (ROOT / 'tests/SkyIslandRegionResolutionPropertyTest.py').exists(), \
        'The ground-region geometry property test is missing'
    # 巡岛记账按本趟：同一区域一趟只记一次（HashSet.Add 天然幂等），存档里的首次到访只管点亮地图。
    assert 'story.RecordRegionVisited(standingRegion)' in session, \
        'Region visit must go through the story service with the ground region the player stands on'
    assert 'if (standingRegion != null && raidRegions.Add(standingRegion)) bounty.ReportRegionVisited();' in session, \
        'Survey credit must fire once per region per raid, not only on the first visit ever'
    assert session.count('bounty.ReportRegionVisited()') == 1, 'There must be exactly one survey credit point'
    visit_branch = session.split('story.RecordRegionVisited(standingRegion)', 1)[1].split(chr(10) + '                if (hud', 1)[0]
    assert 'mapFog.Apply(story.Current.visitedRegions);' in visit_branch, \
        'A newly recorded region must light up on the official map'
    assert session.count('RecordRegionVisited(') == 1, 'There must be exactly one region-visit record point'
    update = session.split('private void Update()', 1)[1].split('private bool HudSuppressed()', 1)[0]
    assert 'Nearest(landmarks' not in update, 'Region resolution must not fall back to the nearest landmark'
    index = session.split('private void IndexGroundRegions()', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'SkyIslandStoryService.GroundRegionOf(collider.name)' in index, \
        'Ground regions must be derived from the generator collider naming (COL_Ground_<region>)'
    assert 'groundRegions[collider] = id;' in index and 'regionIds.Add(id)' in index, \
        'The region index must record both the collider map and the region list'
    build = session.split('PrepareMarkers();', 1)[1].split('root.SetActive(true);', 1)[0]
    assert 'IndexGroundRegions();' in build, 'Ground regions must be indexed while the world is assembled'
    story_service = source('SkyIslandStoryService.cs')
    region_of = story_service.split('internal static string GroundRegionOf(string colliderName)', 1)[1] \
        .split(chr(10) + '        }', 1)[0]
    assert 'const string prefix = "COL_Ground_";' in region_of and 'RegionBit(id) == 0 ? null : id' in region_of, \
        'Only colliders named after a real region (A-H, S1-S4) may count; bridges must resolve to null'
    # 折翎的战斗实例用的就是他自己的脸和名字：战败后把剧情体放回原地，玩家会看到
    # 刚打死的人站在自己的尸体和掉落箱旁边，头顶还挂着「聊聊航路」。
    #
    # 判据必须是「本局是否打响过」这一个事实源。用 `!IsBusy && !ZhelingDefeated` 不行：
    # 两个条件延迟不同——最后一名倒下的那一帧 IsBusy 就转 false，而持久 flag 要等
    # encounters.Tick（0.25 s 节流）提交并被存档接受；存档有写屏障时 flag 永远落不下来，
    # 那就是持久可见（CR-2026-09-09-013）。
    assert 'residents.SetVisible("sky_zheling", encounters == null || (BossRushCoop.IsConnected ? !IsStoryChallengeActive("Zheling") : !encounters.WasStartedThisRaid("Zheling")));' in session, \
        'Offline Zheling rests for the raid; co-op Zheling must return after combat for the next eligible participant'
    visibility = session.split('residents.SetVisible("sky_zheling"', 1)[1].split(';', 1)[0]
    assert ': !encounters.WasStartedThisRaid("Zheling")' in visibility, \
        'Offline Zheling visibility must retain the raid-started fact instead of the frame-latency IsBusy query'
    enc_src = source('SkyIslandEncounters.cs')
    assert 'internal bool HasStarted(string id)' in enc_src, \
        'The one-shot "was this group ever fought" fact must live in the encounter owner'
    assert 'encounter.Started || encounter.Cleared' in enc_src, \
        'HasStarted must also cover the save-driven one-shot close, not just this run'
    # 每帧路径不得用闭包 Find：IsBusy/HasStarted 每帧各问两次，闭包捕获等于每帧产生垃圾。
    assert 'encounters.Find(e =>' not in enc_src and 'encounters.Exists(e =>' not in enc_src, \
        'Per-frame encounter lookups must not allocate a closure (AGENTS 4.12)'
    # 面板会把 timeScale 压到 0，而这个暂停是可靠的（ModBehaviour.LateUpdate 排在官方
    # TimeScaleManager.Update 之后）。没有战斗门，搜索点/居民/纪念物就都是战斗中的暂停键，
    # 而且面板里还挂着苔药与整备，等于可以定格战斗再花钱回满血。
    #
    # 2026-09-13：`Talk` 的门从单句变成了复合条件（叠上重入与销毁判断）。断言跟着放宽形状、
    # **但不放宽强度**：仍要求战斗门出现在方法体的**第一条** `if (...) return;` 里，且它必须是
    # 一条纯 `||` 链上的一项——`A || B || BlockedByCombat()` 与原来的单句等价地拦得住，
    # 而 `A && BlockedByCombat()`、`!BlockedByCombat()` 或挪到后面去都拦不住，照样红。
    assert 'internal bool CanOpenStoryPanel(out string reason)' in session, \
        'Story panels need a combat gate; the modal pause is reliable and would otherwise be a free pause button'
    gate = session.split('internal bool CanOpenStoryPanel(out string reason)', 1)[1] \
        .split(chr(10) + '        }', 1)[0]
    assert 'HasHostileEnemiesWithin(player.transform.position, StoryPanelQuietRadius)' in gate, \
        'Story panels must use the shared hostile-radius gate'
    patrol_tick = source('SkyIslandSessionTick.cs')
    hostile = patrol_tick.split('private bool HasHostileEnemiesWithin(Vector3 at, float radius)', 1)[1] \
        .split(chr(10) + '        }', 1)[0]
    hostile = re.sub(r'\s+', '', hostile)
    assert 'return(encounters!=null&&encounters.HasLivingEnemiesWithin(at,radius))||(patrols!=null&&patrols.HasLivingEnemiesWithin(at,radius));' in hostile, \
        'The combat gate must include both legacy encounters and ordinary patrols'

    assert 'StoryPanelQuietRadius' in gate, 'The quiet radius must be a named constant, not a literal'
    # 按半径而不是全图：把一组敌人丢在岛的另一头不该让全岛剧情交互永久失效。
    assert 'HasLivingEnemies)' not in gate, 'A whole-island check would deadlock the story on abandoned enemies'
    story_src = source('SkyIslandWorldStory.cs')
    assert 'private bool BlockedByCombat()' in story_src, 'The gate must have one shared entry point'
    for entry in ('internal void ReadPoint(string key, Action recorded)', 'internal void Talk(string id, Transform speaker)'):
        body = story_src.split(entry, 1)[1].split(chr(10) + '        }', 1)[0]
        assert combat_gate_first(body), 'Story entry point missing the combat gate: ' + entry
    tick = story_src.split('internal void Tick()', 1)[1].split(chr(10) + '        }', 1)[0]
    assert 'presentation.Dispose();' in tick, \
        'An open panel must close itself when combat starts (async spawns finish at timeScale 0)'
    module = source('SkyIslandRuntimeModule.cs')
    for reset in ('SkyIslandLootPools.ResetStaticCaches()', 'SkyIslandEnemyTiers.ResetStaticCaches()',
                  'SkyIslandStormBoss.ResetStaticCaches()'):
        assert reset in module, 'Static caches must be released by the module OnDestroy owner: ' + reset


def check_registration():
    # 新增 .cs 不进编译清单会静默不参与编译（AGENTS 4.1）。
    bat = (ROOT / 'compile_official.bat').read_text(encoding='utf-8', errors='ignore')
    for name in NEW_SOURCES:
        assert (SKY / name).exists(), 'Missing expansion source: ' + name
        assert 'SkyIsland\\' + name in bat, 'Source not registered in compile list: ' + name
    # 共享排除口径也是新增 .cs，同样必须登记，否则静默不参与编译。
    assert (ROOT / 'Config/LootExcludeTagPolicy.cs').exists(), 'Missing shared loot exclusion policy'
    assert 'Config\\LootExcludeTagPolicy.cs' in bat, \
        'Shared loot exclusion policy not registered in compile list'


def main():
    check_loot_anchors()
    check_pools()
    check_crate()
    check_scavenging()
    check_enemy_tiers()
    check_storm_boss()
    check_content_table()
    check_story_contract()
    check_services_and_bounty()
    check_encounter_refresh()
    check_session_ownership()
    check_registration()
    print('PASS SkyIslandContentExpansionGuard')


if __name__ == '__main__':
    main()
