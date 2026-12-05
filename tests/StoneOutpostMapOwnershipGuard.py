"""借官方地图的会话（石堡前哨、百兽厅）：地图归会话所有，复用官方 UI，禁止把临时标记写进地堡存档。

官方地图窗口的四个钩子共用 Utilities/MiniMapLeaseHooks.cs：同一时刻一个 owner，owner 在 Dispose 里 Release。
"""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
folder = ROOT / 'DebugAndTools/ArenaPrototype'
mapping = (folder / 'StoneOutpostMap.cs').read_text(encoding='utf-8-sig')
lease = (folder / 'StoneOutpostMapDataLease.cs').read_text(encoding='utf-8-sig')
session = (folder / 'ArenaPrototypeSession.cs').read_text(encoding='utf-8-sig')
hooks = (ROOT / 'Utilities/MiniMapLeaseHooks.cs').read_text(encoding='utf-8-sig')
hall = (ROOT / 'Integration/BeastHollow/BeastHollowMap.cs').read_text(encoding='utf-8-sig')
hall_session = (ROOT / 'Integration/BeastHollow/BeastHollowSession.cs').read_text(encoding='utf-8-sig')
errors = []
for token in ('map.Apply(arena, origin)', 'map.MarkSearched(marker.name)', 'map.Tick()', 'map.Dispose()'):
    if token not in session:
        errors.append('会话地图生命周期缺少 ' + token)
close = session.split('internal void Close(', 1)[1]
if close.index('map.Dispose()') > close.index('sceneLease.Release('):
    errors.append('地图数据须在场景卸载前返还')
for token in ('ReferenceEquals(target.maps, ownedMaps)', 'target.maps = previousMaps', 'settings = null',
              'target.combinedSprite = previousSprite', 'target.combinedCenter = previousCenter', 'target.combinedSize = previousSize'):
    if token not in lease:
        errors.append('地图租约缺少 ' + token)
for token in ('Active = null', 'map.OwnsDisplay(__instance.Master)', 'map.PlacePin(world)', 'map.OwnsPoint(poi)',
              'map.BeforeOpen()', 'map.RefreshTitle(__instance)', 'throw new InvalidOperationException("官方地图已有 owner")'):
    if token not in hooks:
        errors.append('官方地图钩子缺少 ' + token)
for name, text in (('StoneOutpostMap', mapping), ('BeastHollowMap', hall)):
    for token in ('IMiniMapLeaseOwner', 'MiniMapLeaseHooks.Take(this)', 'MiniMapLeaseHooks.Release(this)',
                  'pointsRoot.SetActive(false)', 'new StoneOutpostMapDataLease(', 'view.LoadCurrent()'):
        if token not in text:
            errors.append(name + ' 缺少 ' + token)
    if '[HarmonyPatch' in text:
        errors.append(name + ' 不再自开地图补丁，走 MiniMapLeaseHooks')
    # 官方 PointsOfInterests 是 List：停用状态下 Setup 再启用会登记两回，离场后地图条目指向已销毁的点、每帧空引用。
    if 'obj.SetActive(false)' in text or 'obj.SetActive(true)' in text:
        errors.append(name + ' 的地图点要先启用再 Setup，不能停用着 Setup 再 SetActive(true)')
for token in ('Object.Destroy(sprite)', 'Object.Destroy(texture)', 'MAP_READY'):
    if token not in mapping:
        errors.append('前哨地图资源约束缺少 ' + token)
# 百兽厅底图是 ModSprites 借的：不许销毁。
if 'Object.Destroy(sprite)' in hall or 'Destroy(texture)' in hall:
    errors.append('百兽厅地图不得销毁 ModSprites 借出的底图')
hall_close = hall_session.split('internal void Close(', 1)[1]
if 'map = new BeastHollowMap(' not in hall_session:
    errors.append('百兽厅会话缺少 map = new BeastHollowMap(')
if 'map.Dispose()' not in hall_close or hall_close.index('map.Dispose()') > hall_close.index('scenery.Dispose()'):
    errors.append('百兽厅地图须在拆景之前还回去')
for token in ('MapMarkerManager.Request(', 'SavesSystem.Save', 'PlayerPrefs.Set', 'SceneInfoCollection.Entries.Add',
              'new Canvas', 'Resources.GetBuiltinResource'):
    if token in mapping + lease + hooks + hall:
        errors.append('借官方地图的会话不允许 ' + token)
compile_text = (ROOT / 'compile_official.bat').read_text(encoding='utf-8-sig')
for path in ('DebugAndTools\\ArenaPrototype\\StoneOutpostMap.cs', 'DebugAndTools\\ArenaPrototype\\StoneOutpostMapDataLease.cs',
             'DebugAndTools\\ArenaPrototype\\StoneOutpostMapRaster.cs', 'Utilities\\MiniMapLeaseHooks.cs',
             'Integration\\BeastHollow\\BeastHollowMap.cs'):
    if path not in compile_text:
        errors.append('编译清单缺少 ' + path)
if 'xcopy /Y /I "Assets\\Bestiary\\Hollow\\*.png" ' not in compile_text:
    errors.append('构建没有部署百兽厅地图 hall_map.png')
if errors:
    raise SystemExit('StoneOutpostMapOwnershipGuard: FAIL\n' + '\n'.join(errors))
print('StoneOutpostMapOwnershipGuard: PASS')
