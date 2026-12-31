"""A04 关卡身份与装配顺序，循环棋盘和 A01 第 2 步的单层点图契约。"""
import hashlib
import os
import re
import struct
import sys
from myriad_audit import run, require, DESIGN, ROOT
from cs_source_util import clean_source
from ArchitectureStructureGuard import extract_method_body

SCENE = 'Myriad/MyriadRaidScene.cs'
SESSION = 'Myriad/MyriadSession.cs'
SAVE = 'Myriad/MyriadPersistence.cs'
MODULE = 'Myriad/MyriadRuntimeModule.cs'
GRID = 'Myriad/MyriadGrid.cs'
NAV = 'Myriad/MyriadNavigation.cs'
TENANTS = 'Myriad/MyriadTenants.cs'
PROTO = DESIGN+'checks/A01Nav.cs.txt'
SOURCE_ONLY = os.environ.get('BOSSRUSH_GUARD_SOURCE_ONLY') == '1' and '--release' not in sys.argv
FALLS = 'Myriad/MyriadFalls.cs'
EXIT = 'Myriad/MyriadWorld.Extraction.cs'
WORLD = 'Myriad/MyriadWorld.cs'
LANTERNS = 'Myriad/MyriadLanterns.cs'
TOWER = 'Myriad/MyriadDrummer.cs'
DRUMS = 'Myriad/MyriadWorld.Beats.cs'
EAVES = 'Myriad/MyriadWorld.Depth.cs'
DEPTH = 'Myriad/MyriadWorld.DepthRoute.cs'
CHIEFS = 'Myriad/MyriadChiefs.cs'
POSTS = 'Myriad/MyriadPosts.cs'
REWARDS = 'Myriad/MyriadWorld.Items.cs'
PAIRS = 'Myriad/MyriadWorld.Pairs.cs'
OBJECTIVES = 'Myriad/MyriadWorld.Objectives.cs'
ROSTER = 'Myriad/MyriadRoster.cs'
PASSAGES = 'Myriad/MyriadWorld.Passages.cs'
STORY = 'Myriad/MyriadWorld.Story.cs'
BRANCHES = 'Myriad/MyriadWorld.Branches.cs'
PRESENTATION = 'Myriad/MyriadWorld.Presentation.cs'
FILES = [PRESENTATION,EAVES,DEPTH,STORY,BRANCHES,SCENE,SESSION,SAVE,MODULE,GRID,PROTO,NAV,TENANTS,EXIT,WORLD,LANTERNS,TOWER,DRUMS,CHIEFS,POSTS,REWARDS,PAIRS,OBJECTIVES,ROSTER,PASSAGES] + [x for x in [FALLS] if (ROOT/x).is_file()]


def check_guide(path):
    # 这件收藏品也是引路鸟的来源。入口要求固定拓扑，Feather 按三角面序号拆出鸟身和两翼。
    data = path.read_bytes()
    require(struct.unpack_from('<4s4I', data) == (b'BRCM', 1, 6153, 26394, 16),
            '金丝鸟笼顶点或索引数与 ValidGuide / PrepareGuide 不符，无法进入万间')
    indices = 44 + 6153 * 14
    end = indices + 26394 * 2
    require(len(data) == end + 20 + 699064 and
            struct.unpack_from('<5I', data, end) == (1024, 1024, 11, 1, 699064),
            '金丝鸟笼贴图块与 ValidGuide 不符')
    # 只锁 MyriadWorld.Guide.cs 使用的 [6718, 8798) 面段索引，允许修改贴图和顶点着色。
    require(hashlib.sha256(data[indices + 6718 * 6:end]).hexdigest() ==
            '84540f40f375e9611a3c7266e73283846a394fc5ca4367d09dc87792c25ae699',
            '引路鸟拆分面序已变，需重新核对鸟身与两翼')


def ordered(body, *fragments):
    cursor = 0
    for fragment in fragments:
        at = body.find(fragment, cursor)
        if at < 0:
            return False
        cursor = at + len(fragment)
    return True


def check_slab_reuse(nav, cleaned_nav):
    mark_local = extract_method_body(nav, 'privateboolMarkLocal(')
    mark_blocks = extract_method_body(nav, 'privateboolMarkBlocks(')
    dependencies = extract_method_body(nav, 'privatestaticboolKnownSlabDependencies(')
    estimate = extract_method_body(nav, 'privateboolFitsNativeRemoval(')
    reuse = extract_method_body(nav, 'privateboolFitsReusedSlabs(')
    require('typeof(GraphNode).Module.ModuleVersionId==newGuid("3bcd6900-af5c-455b-a2ba-6e66a8c0ac6b");' in nav and
            'KnownSlab=KnownHierarchy&&KnownSlabDependencies();' in nav and
            'Type.GetType("Unity.Collections.CollectionHelper,Unity.Collections",false)?.Module.ModuleVersionId=='
            'newGuid("08fca49f-d4b1-40c6-8ec0-f12c48941bf5")&&'
            'Type.GetType("Unity.Mathematics.math,Unity.Mathematics",false)?.Module.ModuleVersionId=='
            'newGuid("b292f980-f201-4578-b0dd-79ec44fcb690");' in dependencies and
            'if(KnownSlab){if(!ReadNativeBlocks(layer,outintcount,outulongdirty,outintheadroom))returnfalse;'
            'returnMarkBlocks(count,dirty,headroom);}' in mark_local and
            'if(KnownSlab&&FitsNativeRemoval(count,dirty,headroom,outvarremoved))' in mark_blocks and
            'if(bytes<=headroom)returntrue;returnFitsReusedSlabs(count,dirty,removed,headroom,bytes);' in estimate,
            'MyriadNavigation.cs 原生容量估算须由三个 MVID、旧表验证和尾部余量不足共同门控')

    # 只允许读原分配器的元数据并向副本拷贝。限制引用点以排除别名写入和原地释放。
    raw_reuse = extract_method_body(cleaned_nav, 'private bool FitsReusedSlabs(')
    allowed_reads = ['IsCreated', 'IsDebugAllocator', 'ByteSize', 'CopyTo']
    require(re.findall(r'\bsource\s*\.\s*(\w+)', raw_reuse) == allowed_reads and
            len(re.findall(r'\bsource\b', raw_reuse)) == len(allowed_reads) + 1 and
            len(re.findall(r'\bdata\b', raw_reuse)) == 2 and
            reuse.count('.connectionAllocator') == 1 and
            ordered(reuse, 'owner.GetNavmeshBorderData(outvarread);try{read.dependency.Complete();',
                    'varsource=data.hierarhicalNodeData.connectionAllocator;',
                    'if(!source.IsCreated||source.IsDebugAllocator)returnfalse;',
                    'finally{read.UnlockAfter(default(Unity.Jobs.JobHandle));}'),
            'MyriadNavigation.cs 复用估算只在第二把 A* 读锁内读取原分配器，不得写入或转交原对象')

    require(reuse.count('copy.Dispose();') == 1 and reuse.count('read.UnlockAfter(') == 1 and
            ordered(reuse, 'constintlimit=8192;', 'intused=source.ByteSize;',
                    'if((uint)used>limit||used+bytes>limit)returnfalse;',
                    'intcapacity=1024;while(capacity<used)capacity<<=1;',
                    'if(capacity-used!=headroom)returnfalse;',
                    'varcopy=newPathfinding.Collections.SlabAllocator<int>(used+bytes,Unity.Collections.Allocator.Temp);',
                    'try{source.CopyTo(copy);if(copy.ByteSize!=used)returnfalse;',
                    'copy.Allocate(n);', 'returncopy.ByteSize<=capacity;',
                    'finally{copy.Dispose();}', 'finally{read.UnlockAfter(default(Unity.Jobs.JobHandle));}'),
            'MyriadNavigation.cs 独立临时副本须受总容量与旧容量下界约束，并在解锁前单独释放')


def check_tower_track(code):
    tower, world, tenants = (code[path] for path in (TOWER, WORLD, TENANTS))
    push = extract_method_body(tower, 'privatevoidPushTower(')
    tick = extract_method_body(tower, 'partialvoidTickTower(')
    start = extract_method_body(tower, 'privatevoidStartTowerShift(')
    progress = extract_method_body(tower, 'privatestaticVector2TowerProgress(')
    move = extract_method_body(tower, 'privatevoidMoveTower(')
    align = extract_method_body(tower, 'privatevoidAlignTowerTrack(')
    camera = extract_method_body(world, 'privatevoidTowerView(')
    world_tick = extract_method_body(world, 'internalvoidTick(')
    slide = extract_method_body(tenants, 'internalboolCanSlideTower(')
    clear = extract_method_body(tenants, 'privateboolTowerTurnClear(')
    shade = extract_method_body(code[PRESENTATION], 'privatevoidQuietShade(')

    cross = extract_method_body(push, 'if(drumRules.Double)')
    require(ordered(cross, 'push=MyriadStrike.Both(default,cross);',
                    'if((cross.Rows&(1<<i))!=0)towerOps[n++]=newMyriadTowerShift(true,',
                    'if((cross.Cols&(1<<i))!=0)towerOps[n++]=newMyriadTowerShift(false,') and
            'Telegraph(keeper,home,push,player)' in push and
            ordered(tick, 'if(d.Tell.Pending){', 'if(!ResolveTell(d,player,source))return;',
                    'StartTowerShift(d.Tell.Strike.Move==MyriadMove.Cross?4:1,false);') and
            ordered(start, 'opCount=count;', 'Tenants.Freeze(room,true);', 'room.Link(0);', 'Navigation.Refresh();',
                    'towerCross=towerOps[0].Row!=towerOps[count-1].Row;',
                    'towerReduced=mapData!=null&&mapData.ReducedMotion;',
                    'if(move.Row)x+=move.Step;elsez+=move.Step;',
                    'towerDelta[id]=newVector3(x*MyriadGrid.Pitch,0,z*MyriadGrid.Pitch);'),
            'MyriadDrummer.cs 掌鼓人的十字鼓必须排入两轴的四项实操作，冻结房间并断桥后起步')

    require(ordered(camera, 'GeometryUtility.CalculateFrustumPlanes(game.renderCamera,nextTowerView);',
                    'elseif(towerViewFrame==Time.frameCount-1&&!Traveling&&opCount>0)AlignTowerTrack(actor.transform.position);',
                    'lastTowerView=nextTowerView;', 'towerViewFrame=Time.frameCount;') and
            ordered(align, 'if(id==towerPlayer)continue;',
                    'if(!settle&&!Tenants.CanSlideTower(room,towerBefore[id],dest,player,lastTowerView,nextTowerView))continue;',
                    'Slide(room,dest);') and
            ordered(slide, 'room.Deck!=MyriadDeck.Tower||!frozen.Contains(room))returnfalse;',
                    'GeometryUtility.TestPlanesAABB(previous,newBounds(to+mid,size))||',
                    'GeometryUtility.TestPlanesAABB(current,newBounds(before+mid,size))||',
                    'GeometryUtility.TestPlanesAABB(current,newBounds(room.Position+mid,size)))returnfalse;',
                    'returnTowerTurnClear(room,to,feet,previous,current);') and
            'MyriadGrid.Gap(from.x,from.z,feet.x,feet.z)<6||MyriadGrid.Gap(to.x,to.z,feet.x,feet.z)<6)returnfalse;' in clear and
            'Chasing(g)||(at-feet).sqrMagnitude<36||(at+delta-feet).sqrMagnitude<36||'
            'GeometryUtility.TestPlanesAABB(current,newBounds(at+Vector3.up,body))||'
            'GeometryUtility.TestPlanesAABB(previous,newBounds(at+delta+Vector3.up,body)))returnfalse;' in clear,
            'MyriadWorld.cs 与 MyriadTenants.cs 冻结的鼓楼轨道交接须核对前后帧视锥并保持六米近身保护')

    require('if(opCount>0){if(Current==MyriadDeck.Tower)MoveTower(p);'
            'elseif(Navigation.Ready)MoveTower(towerAnchor,true);}' in world_tick and
            'if(towerReduced&&towerDelta[id]!=Vector3.zero)MarkStill(TowerAt(id),true);' in start and
            ordered(progress, 'if(reduced)returnt<.5f?Vector2.zero:Vector2.one;',
                    'if(!cross)returnnewVector2(both,both);', 'Mathf.SmoothStep(0,1,t*2)',
                    'Mathf.SmoothStep(0,1,t*2-1)', 'returnnewVector2(x,z);') and
            'Mathf.Abs(u-.5f)' in shade and
            ordered(move, 'TowerProgress(t,towerCross,towerReduced);', 'if(towerReduced)QuietShade(t);',
                    'towerBefore[id]=room.Position;', 'newVector3(delta.x*step.x,0,delta.z*step.y);',
                    'Slide(room,dest);', 'if(t<1||!Navigation.Ready)return;',
                    'if(towerReduced&&towerDelta[id]!=Vector3.zero)MarkStill(TowerAt(id),false);',
                    'Navigation.Refresh();', 'Tenants.Freeze(TowerAt(id),false);'),
            'MyriadDrummer.cs 十字鼓两轴按同拍移动，减晕须在中点溶解换位并在落锁时恢复')


def inspect(files):
    cleaned = {k:clean_source(v) for k,v in files.items()}
    code = {k:re.sub(r'\s+','',v) for k,v in cleaned.items()}
    for key, expected in [('SceneId','BossRush_Myriad'),('ScenePath','Assets/Myriad/MyriadRaid.unity'),
                          ('SceneGuid','bea0cc01dc530144a8ca0e59b8e94d50'),('World','MyriadWorld'),
                          ('Bundle','Assets/arenas/myriad_raid'),('SpawnMarkerPath','Markers/PlayerSpawn')]:
        require(key+'="'+expected+'"' in code[SCENE], key)
    for token in ['"Markers/Exits"','"Markers/StartPoints/PlayerSpawn"','Identity=Identity','SceneId,ScenePath,SceneGuid,NameKey']:
        require(token in code[SCENE], '缺失场景契约 '+token)
    for op in ('Register','Unregister'):
        require('ModRaidSceneBridge.'+op+'(MyriadRaidScene.Identity);' in code[MODULE],op)
    required = {
        'Bundle':'arenas/myriad_raid', 'EntryBundle':'arenas/myriad_entry',
        'MyriadKits.Path':'Myriad/myriad_rooms', 'MyriadSurface.Path':'Myriad/myriad_surface',
        'MyriadSunveil.BundlePath':'arenas/myriad_sunveil', 'MyriadEffects.BundlePath':'Myriad/myriad_fx',
        'MyriadEquipmentModels.GearPath':'Myriad/myriad_gear', 'CurtainBundle':'arenas/myriad_curtain'}
    checked = dict(re.findall(r'ValidBundle\(resolve\(([\w.]+)\),"([^"]+)",head\)', code[SCENE]))
    require(checked.keys()==required.keys() and len(set(checked.values()))==8 and
            'ValidGuide(resolve(GuideModel))' in code[SCENE] and
            'CheckAssets(relative=>BossRushPacks.AssetPath(relative))' in code[SCENE], '出发前缺包检查不全')
    pending=[]
    guide = 'Assets/Collectibles/Models/myriad_gilt_cage.brcm'
    require('GuideModel="'+guide+'"' in code[SCENE], '引路鸟来源与出发校验不符')
    if SOURCE_ONLY and not (ROOT/guide).exists():
        pending.append(guide)
    else:
        check_guide(ROOT/guide)
    for key, name in required.items():
        expected = checked[key]
        require(expected == 'BuildPlayer-MyriadRaid.sharedAssets' if key == 'Bundle' else
                re.fullmatch(r'CAB-[0-9a-f]{16}', expected), '出发前资源目录身份格式错误 '+name)
        path = ROOT/'Assets'/name
        if SOURCE_ONLY and not path.exists():
            pending.append('Assets/'+name)
            continue
        with path.open('rb') as fp:
            header = fp.read(4096)
        size = int.from_bytes(header[39:43], 'big')
        require(header.startswith(b'UnityFS\0\0\0\0\x085.x.x\0' + b'2022.3.') and
                checked[key].encode('ascii') in header[64:64+size], '重新核对烘焙包的格式与目录身份 '+name)
    s=code[SESSION]
    cursor=0
    for token in ('MyriadEquipmentModels.VerifyRaidModels();','kits.PrepareGuide();','lease.BeginLoad();',
                  'ModRaidOfficialContract.Verify(profile,map,outreason)','lease.MarkInitialized();',
                  'Actionassemble=()=>{PaperLights.Bind(world);','houses.StartClocks();','houses.InstallPairs();',
                  'houses.InstallRides();','PlaceTombs();','houses.PrepareEnemies();',
                  'MyriadRuntimeModule.Persistence.Enter(beat,assemble)','ready=true;','ConfirmEntry(report);'):
        cursor=s.find(token,cursor)
        require(cursor>=0,'装配顺序或校验丢失 '+token)
    require(s.count('Persistence.Enter(')==1,'只能在装配回调中提交一次入场')
    entry=code[SAVE].split('internalboolEnter(',1)[-1].split('internalboolStage(',1)[0]
    require('if(!active)Leaving();' in entry and
            0<=entry.find('assemble?.Invoke();')<entry.find('runSlot!=slot')<entry.find('data.Arrived=true;')<
            entry.find('data.Visits++;')<entry.find('data.LastBeat=pattern;')<entry.find('Commit(data,slot)')<
            entry.find('active=true;'), '装配异常或切槽必须保留首访、次数和鼓谱')
    depart = extract_method_body(s, 'internalvoidReturn(')
    release = extract_method_body(s, 'privatevoidRelease(')
    arrived = extract_method_body(s, 'privatevoidAfterUnload(')
    require(ordered(depart, 'if(!MyriadRuntimeModule.Persistence.Extract(houses.ExitLights,houses.ExitStamps))return;',
                    'homeVisit=MyriadRuntimeModule.Persistence.PendingHomeVisit;', 'ready=false;', 'leaving=true;',
                    'InputManager.DisableInput(block);', 'lease.ReturnToBase(true);')
            and s.count('lease.ReturnToBase(true)') == 1, '真撤离提交后，带本趟回访凭据返回基地')
    # MY-034：官方黑幕要一秒才合上。撤离当帧拆楼，玩家会看见一片空场。
    require('Release();' not in depart and
            'if(leaving){if(Duckov.UI.View.ActiveViewisDuckov.UI.ClosureView||!lease.IsReturning)Release();' in
            extract_method_body(s, 'privatevoidUpdate('), '撤离后楼要留到结算页盖住画面，返程没走成也要交还租约')
    require('if(lease!=null)lease.Release(AfterUnload);' in release and s.count('.ConfirmHome(') == 1 and
            ordered(arrived, 'if(homeVisit!=null&&SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name)){',
                    'MyriadRuntimeModule.Persistence?.ConfirmHome(homeVisit);'),
            '官方返航重试结束后才可在基地确认 A 线回访')
    require('Cols=8,Rows=6,Count=Cols*Rows;' in code[GRID] and 'Pitch=24,Width=Cols*Pitch,Height=Rows*Pitch;' in code[GRID],
            '8 × 6，每格 24 米')
    # owner 已同意 §2.8 第二步。点图不再分配 128² 个 Recast 空瓦片，但必须保留 graph mask 上限。
    for path in (PROTO,NAV):
        if SOURCE_ONLY and path == PROTO and path not in code:
            pending.append(PROTO)
            continue
        nav=code[path]
        require('AddGraph<PointGraph>()' in nav and 'graphIndex>=32' in nav and '.maxDistance=-1' in nav,
                path+' 不安全的图编号或自动连边')
        require('GraphNode.Connect(' in nav and 'GraphNode.Disconnect(' in nav, path+' 需双向增减门口边')
    for fragment in ('newFloor[4]', 'graph.optimizeForSparseGraph=false;', 'Nodes[i].position=(Int3)Next.Point(i);',
                     'seeker.graphMask=mask;', 'Mathf.Abs(position.y-layer.Origin.y)>=6f',
                     'if(layer.Dirty)Rollback(layer,context);', 'relocate(r.Home,r.Published.Position);',
                     'owner.data.RemoveGraph(layer.Graph);'):
        require(fragment in code[NAV],'跨层或失败退回约束 '+fragment)
    move=code[NAV].split('privatevoidMoveOne(',1)[-1].split('catch(Exceptionex)',1)[0]
    require(0<=move.find('!CanPublish(r.Home,r.Next.Position)')<move.find('relocate(r.Home,r.Next.Position);')<
            move.find('r.Detach();')<move.find('r.Attach();')<move.find('MarkMove(r);')<move.find('r.Published=r.Next;'),
            '换边发布前复查可见性，完成双向断接及区块重算标记后才确认新址')
    settle='if(KnownSlab)context.EnsureValidFloodFill();'
    require(0 <= move.find(settle) < move.find('r.Detach();') < move.find('MarkMove(r);')
            < move.rfind(settle) < move.find('r.Published=r.Next;'),
            '按当前分配器估算余量时，必须在同一写入工作项内结清前序更新和本次重算')
    nav=code[NAV]
    read_blocks = extract_method_body(nav, 'privateboolReadNativeBlocks(')
    removal = extract_method_body(nav, 'privateboolFitsNativeRemoval(')
    require(ordered(read_blocks, 'read.dependency.Complete();', 'varallocator=blocks.connectionAllocator;',
                    'headroom=capacity-used;',
                    'if(index!=-1&&(index<4||index>used-4||(index&3)!=0))returnfalse;',
                    'varspan=allocator.GetSpan(index);',
                    'if((uint)span.Length>=count||(index!=-1&&span.Length>(used-index)/4))returnfalse;',
                    'if((uint)other>=children.Length)returnfalse;', 'intslot=slots[other];',
                    'if((neighbors&(bit-1))!=adjacent[i])returnfalse;', 'finally{read.UnlockAfter(') and
            'bytes+=ShrinkBytes(adjacent[i],adjacent[i]&~removed);' in removal,
            'MyriadNavigation.cs 原生旧表须在读锁内限制索引、长度和回边，按递归拆区的最坏情况估算')
    check_slab_reuse(nav, cleaned[NAV])
    require('if(!KnownHierarchy||!MarkLocal(room.Layer))MarkFloor(room.Layer);' in code[NAV] and
            'graph.nodes[i].SetConnectivityDirty();' in code[NAV] and
            'foreach(varnodeinroom.Nodes)node.SetConnectivityDirty();' in code[NAV] and
            'sizes[i]<128||ChangesSlab(adjacent[i],adjacent[i]&~dirty)' in code[NAV] and
            'while(previous!=dirty);' in code[NAV] and 'samples[i].SetConnectivityDirty();' in code[NAV],
            'A* 单间移位需覆盖小邻区、整圈回边缩容与未知结构的整层回退')
    for fragment in ('booltower=room.Deck==MyriadDeck.Tower;', 'returnx*x+z*z>=2500f;',
                     'Chasing(g)||!Offscreen(', 'g.Actor.SetPosition(g.Target.position+delta);',
                     'ShiftTargets(room,from);', 'aim.World=room.Position+aim.Local;', 'if(aim.Room!=room)returnfalse;',
                     'if(ShiftTarget(refg.Patrol,g.AI.patrolPosition,room,from))g.AI.patrolPosition=g.Patrol.World;',
                     'if(ShiftTarget(refg.Notice,sound(g.AI),room,from))sound(g.AI)=g.Notice.World;', 'MyriadNavigation.Cancel(g.Route.seeker);',
                     'g.Pause.Pause();', 'g.Pause.Resume();', 'history.RemoveAt(i);',
                     'InteractablePickup.OnPickupSuccess+=Pickup;', 'InteractablePickup.OnPickupSuccess-=Pickup;'):
        require(fragment in code[TENANTS],'房屋搬运约束 '+fragment)
    require('g.Mover.SetPositionAndRotation(g.Target.position+delta,g.Target.rotation,false);' in code[TENANTS],
            '随屋移动不能逐次卸载再唤醒整棵角色树')
    require('clone.skillPfbisSkill_Grenadethrower&&thrower.isLandmine' in code[ROSTER] and
            'clone.hasSkill=false;clone.skillPfb=null;' in code[ROSTER] and 'source.hasSkill=' not in code[ROSTER],
            '檐客和梁上客不能在客房持续投放官方猎人常驻地雷，不能更改底模')
    # 鼓楼半格离层实测曾破坏其他层下一次刷新。离层与外部重扫都要覆盖。
    require('if(Current==MyriadDeck.Tower)LeaveTowerFloor();Enemies?.LeaveFloor(destination);Current=destination;' in code[WORLD],
            '先结清鼓楼在途横纵排，再停用旧层角色')
    require('while(opCount>0&&Navigation.Ready)MoveTower(towerAnchor,true);' in code[TOWER] and
            'towerLocked=opCount>0;' in code[TOWER] and
            'elseif(Navigation.Ready)MoveTower(towerAnchor,true);' in code[WORLD],
            '重扫期间保留闸门，次帧沿旧锚点收尾')
    require('if(!Traveling&&!InCloset&&!TowerMoving)Wrap(p);' in code[WORLD],
            '鼓楼挪动、换层和柜内禁用常规换边，其他层在鼓变中仍需循环')
    require('returnroom.Deck==MyriadDeck.Tower?TowerMoving:shifting&&room.Deck==moving&&held[room.Id];' in code[WORLD] and
            '||OnTrack(home))continue;' in code[WORLD] and 'if(!main||OnTrack(room)||' in code[WORLD] and
            'varnearest=NearestCopy(arrive[i],p);' in code[DRUMS],
            '已上轨的屋不能走普通换边队列。排队和实际搬运都要拦，落锁按当前脚点选最近一圈')
    require('if(small)player=TowerFocus(player);' in code[WORLD] and
            'vardelta=target-TowerFocus(p);if(Mathf.Max(Mathf.Abs(delta.x),Mathf.Abs(delta.z))>48f)returnfalse;' in code[WORLD] and
            'varfocus=settle?player:TowerFocus(player);' in code[TOWER] and
            all('MyriadGrid.Nearest(dest.'+axis+',focus.'+axis+',96)' in code[TOWER] for axis in 'xz') and
            'if(!Offscreen(from+center,size)||!Offscreen(destination+center,size))returnfalse;' in code[TENANTS],
            '鼓楼开镜前移、反打、掌鼓人横纵移排共用取景中心，普通换边新旧两端都要离屏')
    dispose = extract_method_body(code[WORLD], 'publicvoidDispose(')
    release = extract_method_body(code[EAVES], 'privatevoidReleaseDistantBatches(')
    require('ReleaseDistantBatches();' in dispose and
            'RenderPipelineManager.beginCameraRendering-=BeginDistantBatches;' in release and
            'RenderPipelineManager.endCameraRendering-=EndDistantBatches;' in release and
            'RestoreDistantPieces();' in release and 'Object.Destroy(page.Mesh);' in release,
            '远檐相机必须退订、还原原件并回收每块动态网格')
    watch = extract_method_body(code[LANTERNS], 'privatevoidWatchLanternView(')
    restore = extract_method_body(code[LANTERNS], 'privatevoidRestoreLanternView(')
    require('WatchLanternView(true);' in extract_method_body(code[WORLD], 'internalIEnumeratorBuild(') and
            'if(watchingLamps==watch)return;watchingLamps=watch;'
            'if(watch){RenderPipelineManager.beginCameraRendering+=BeginLanternView;'
            'RenderPipelineManager.endCameraRendering+=EndLanternView;}'
            'else{RenderPipelineManager.beginCameraRendering-=BeginLanternView;'
            'RenderPipelineManager.endCameraRendering-=EndLanternView;RestoreLanternView();}' in watch and
            'foreach(varlampinculledLamps)if(lamp)lamp.forceRenderingOff=false;culledLamps.Clear();' in restore and
            'if(culledLamps.Count!=0)RestoreLanternView();' in extract_method_body(code[LANTERNS], 'privatevoidEndLanternView('),
            'MyriadLanterns.cs 建图时订阅相机，绘制结束或退订两端后须恢复所有灯架再清空列表')
    require('depthFirst=newMyriadDepthFirst(Rooms,Library.Material.shader);WatchLanternView(true);' in extract_method_body(code[WORLD], 'internalIEnumeratorBuild(') and
            'camera!=GameCamera.Instance.renderCamera||camera.stereoEnabled)return;depthFirst?.Enqueue(camera);' in
            extract_method_body(code[LANTERNS], 'privatevoidBeginLanternView('),
            '房屋装完才标记，只给玩家主镜头先画深度')
    require('Current=destination;WatchTowerView(destination==MyriadDeck.Tower);' in code[WORLD] and
            'disposed=true;WatchLanternView(false);WatchTowerView(false);' in dispose and
            'if(watch)GameCamera.OnCameraPosUpdate+=TowerView;elseGameCamera.OnCameraPosUpdate-=TowerView;' in code[WORLD] and
            'if(towerViewFrame==Time.frameCount-1&&!Traveling&&!TowerMoving)CatchTowerTurn(actor.transform.position);' in code[WORLD] and
            'if(to==from||!Tenants.CanTurnTower(room,to,feet,lastTowerView,nextTowerView))continue;' in code[WORLD] and
            'if(!Navigation.PrepareTower())return;' in code[WORLD] and
            'Transfer(room,to);}if(beganAt==0)return;Navigation.Refresh();' in code[WORLD] and
            'pending!=null&&pending.Home.Deck==MyriadDeck.Tower&&!disposed&&owner&&owner==AstarPath.active&&!owner.isScanning' in code[NAV],
            '反打在官方定镜后处理，退场退订。仅鼓楼待办可以提前完成，动过的屋和寻路一次发布')
    require('room.Deck!=MyriadDeck.Tower||frozen.Contains(room))returnfalse;' in code[TENANTS] and
            '!GeometryUtility.TestPlanesAABB(current,target)||GeometryUtility.TestPlanesAABB(previous,target)||' in code[TENANTS] and
            'GeometryUtility.TestPlanesAABB(current,newBounds(from+Vector3.up*3.5f,size)))returnfalse;' in code[TENANTS] and
            'MyriadGrid.Gap(from.x,from.z,feet.x,feet.z)<6||MyriadGrid.Gap(to.x,to.z,feet.x,feet.z)<6' in code[TENANTS] and
            'Chasing(g)||(at-feet).sqrMagnitude<36||(at+delta-feet).sqrMagnitude<36||' in code[TENANTS] and
            'GeometryUtility.TestPlanesAABB(previous,newBounds(at+delta+Vector3.up,body)))returnfalse;' in code[TENANTS],
            '反打只补上帧不可见的新位置，不能带走本帧看得见的楼板、追兵或近身角色')
    check_tower_track(code)
    require('intlayer=(int)moving;RevealTracks(p);' in code[DRUMS] and
            'if(!continuous&&Current!=MyriadDeck.Tower)distantTracks|=1UL<<i;' in code[DRUMS] and
            'varspan=VisibleRows(moving,p);' in code[DRUMS] and
            'if(TrackInView(at,delta,p,span)){slideTrack[j,i]=true;if(stillBeat&&!animated[i])MarkStill(ById[(int)moving,i],true);animated[i]=true;}' in code[DRUMS] and
            'constfloatlimit=49f+12f+3f;' in code[DEPTH] and
            'if(!cam||main&&main.IsInAdsInput)returnfull;' in code[DEPTH],
            '起鼓后开镜或移动时，逐段增补视野内整排，减晕仍需标记中点淡出')
    start = extract_method_body(code[DRUMS], 'privateboolCanStartBeat(')
    confirm = extract_method_body(code[DRUMS], 'privateboolTryBeat(')
    require(ordered(start, 'if(Current==MyriadDeck.Tower)returnCanCounter&&Navigation.Ready;',
                          'if(SoundingBeat||shifting||TowerMoving||Traveling||TokenBusy||striking||',
                          '!CanUseSite()||!Navigation.Ready)returnfalse;',
                          'varrhythm=Current==MyriadDeck.Well?wellClock:galleryClock;',
                          'returnrhythm.Due<=0||rhythm.Due-Time.time>5f;') and
            ordered(confirm, 'if(Current==MyriadDeck.Tower||', '||!CanStartBeat())returnfalse;',
                             'returnBeginToken(()=>BeginManual(shift));') and
            'CanStart=CanStartBeat,' in code[PRESENTATION],
            'M 图预演与回调须同判，两层起槌、鼓楼未停、最后五秒都不能确认')
    for fragment in ('if(SoundingBeat||shifting||TowerMoving||Traveling||!Navigation.Ready||Current==MyriadDeck.Tower)',
                     'if(left>0||shifting||TowerMoving||!Navigation.Ready)return;',
                     'if(Traveling&&(heldRail==null||deck!=Current||leavingRail>=0||Time.time-boarded<.48f))return;',
                     'if(i==player&&heldRail==null&&home.Doors!=doors)ProtectThreshold(home,doors,p);'):
        require(fragment in code[DRUMS],'鼓楼未收尾时不得再发鼓令或自然挪排')
    for fragment in ('if(WaitToSound(rhythm))', 'if(d.Winding&&d.Ready<=rhythm.Due&&d.Post.Alive',
                     'if(interrupted.Warned)ClearWarning(deck==MyriadDeck.Well);',
                     'if(!natural&&rhythm.Due>0)rhythm.Due=Mathf.Max(rhythm.Due,Time.time+MyriadRules.LampWarning(Pattern));'):
        require(fragment in code[DRUMS],'搬屋匠与自然拍冲突时须清旧灯并完整预告新布局')
    beat=code[DRUMS]
    for piece in ('BeginToken(()=>BeginManual(shift))',
                  'boolBeginManual(MyriadShiftshift){returnBeginSingle(shift,SlideSource.DrumToken);}',
                  'CharacterMainControl.Main.transform.position,source);', 'BeginSlide(deck,future,p,SlideSource.Clock);',
                  'SlideSourcesource){paper?.FinishExposure();slideSource=source;moving=deck;if(!natural)',
                  'boolnatural{get{returnslideSource==SlideSource.Clock;}}',
                  'boolplayerOrder=slideSource==SlideSource.DrumToken&&moving==MyriadDeck.Gallery;',
                  'ItemsShifted(playerOrder);', 'PairsShifted(playerOrder);'):
        require(piece in beat,'只有鼓令可以替玩家推进主线与挪排委托 '+piece)
    require('BeginSingle(shift,SlideSource.Crank);' in code[POSTS] and 'BeginManual(' not in code[POSTS] and
            'BeginSlide(MyriadDeck.Well,future,player,SlideSource.InkLine);' in code[CHIEFS],
            '绞盘和墨线必须保留各自来源')
    require('CanHang(){returnAtLintel()&&keeperDown&&PlateInSun;}' in code[REWARDS] and
            'PlateInSun{get{returnmovedToSun&&Gallery.SunRoom==MyriadGrid.LowDoor;}}' in code[REWARDS] and
            'movedToSun=keeperDown&&manual;' in code[REWARDS] and
            'PairJoined?.Invoke(pair,manual);' in code[PAIRS] and
            'SunReached?.Invoke(sunlit.Id,manual);' in code[PAIRS] and
            'Quests?.Joined(pair,manual,Gallery,Showing);' in code[OBJECTIVES] and
            'Quests?.ReachedSun(id,manual);' in code[OBJECTIVES], '主线与 Q02 Q03 Q13 必须保留玩家挪排条件')
    require('if(!Navigation.Ready||shifting||TowerMoving||Traveling)return;' in code[CHIEFS],
            '弹线的不得在鼓楼半格时推排')
    require('InCloset&&!shifting&&!Traveling&&!TowerMoving&&p.y>210f' in code[WORLD] and
            'Wrap(ClosetExit(p.z>0?1-innerId:innerId));' in code[WORLD] and
            'elseif(InCloset){if(remaining>=51)continue;}' in code[WORLD] and
            'elseif(!small&&(remaining<51||MyriadGrid.Gap(p.x,p.z,player.x,player.z)<51))continue;' in code[WORLD] and
            '!(InCloset&&p.y-room.Position.y>64f)' in code[WORLD] and
            'player.y>210f&&player.y-center.y>64f' in code[TENANTS] and
            'closets[innerId]==site.Room&&ExitLinked(site.To)' in code[PASSAGES] and
            'returnLandingLinked(ClosetExit(index));' in code[PASSAGES] and
            'MyriadGrid.Gap(nearest.x,nearest.z,feet.x,feet.z)<51)returnfalse;' in code[PASSAGES],
            '预接衣柜出口的实体邻屋时仍须确保玩家与旧位、新位均隔层且离得足够远')
    require('elseif(PreparingLanding&&!shifting&&!TowerMoving)Wrap(arriveAt,true);' in code[WORLD] and
            'if(preparing){if(!LandingNeighbor(x,z,player))continue;}' in code[WORLD] and
            'if(well?LandingNeighbor(nearest.x,nearest.z,feet):' in code[PASSAGES] and
            'Math.Abs(x-feet.x)<=3*24+6&&Math.Abs(z-feet.z)<=2*24+6' in code[PASSAGES] and
            'LandingLinked(arriveAt,true)' in code[FALLS],
            '井底回檐时，预接与遮蔽结束均应检查落点四周 7×5 的实体房间')
    require('LiftIds={CentralHoist,34,46}' in code[FALLS] and
            'AddRide(central,"go",TowerCall,1.68f);' in code[FALLS] and
            'TowerRide(MyriadDeck.Well,CentralHoist);' in code[FALLS] and
            'AddDeparture(5,ById[(int)MyriadDeck.Well,CentralHoist],Vector3.zero,12f);' in code[EXIT],
            '中央升斗兼上鼓楼与 EX-5 的两个入口，返回同一间')
    if FALLS not in code: pending.append('A08 正式三层落点与 12 米层高')
    else: require('12f' in code[FALLS] and 'MyriadDeck' in code[FALLS],'三层落差')
    require('TickExtraction();' in code[WORLD] and 'Session.Return();' in code[EXIT], '撤离没有接到结算')
    e = code[EXIT]
    for test in ('LampCount>=3', 'TryDebit(3000L,true,true,"Myriad")', 'TotalWeight<=.70f*who.MaxWeight',
                 'pausedUntil>Time.time', 'if(ropeCaught){Depart(4);return;}', 'IntoSunlight(at)){Depart(6);return;}',
                 'newSkyIslandExtractionCountdown(point,seconds)', 'timeInside>=here.Hold'):
        require(test in e, '撤离条件 '+test)
    require(re.findall(r'AddDeparture\(([1235]),[^;]*?,(\d+)f\);',e) ==
            [('1','10'), ('1','10'), ('2','8'), ('3','5'), ('5','12')], '两间青灯屋及各处撤离读秒')
    require('Persistence.Load().ForVisit()' in code[SESSION] and 'i>=2&&!Story.SecondChapter' in code[STORY] and
            'save.ShownEndings(d)<<13' in code[STORY], '趟数、揭晓或前章线索门槛缺失')
    require('RecordLoopHit()' in e and 'return!LandlordExit&&WouldLoop(area)' in e and
            e.count('if(LandlordExit&&WouldLoop(area))returntrue;') == 2 and
            'Depart(here.Route==-2?2:here.Route)' in e, '东家通行必须能见圈、能离场并按檐门记灯')
    branch = code[BRANCHES]
    require('Story.FakeLoopHits<3' in branch and all('Finished('+q+')' in branch for q in ('590410','590411')) and
            'walkedFromOutside=false;ReadRow(manual);' in code[REWARDS] and
            '!Story.Carved||takingOver||!MyriadMapPlan.DeedRow(Gallery)' in branch and
            '!manual||planCount!=1||!MyriadMapPlan.MovedDeedRoom(' in branch and
            'if(!retired&&elapsed>=5f)' in branch and 'if(!walkedFromOutside' in branch,
            '刻名缺少假门、委托、三间成线或走入条件')
    require('Story.Hidden==7&&Story.Chalk' in branch and 'Persistence?.WinWhole()' in branch and
            'Persistence?.TakeOver()' in branch and 'if(Story.Blank&&!HangPlaque(CommitKeeperMercy))return;' in branch,
            '隐藏线或结局未接入实际交互')
    return '身份、出生、撤离、装配回执与 192 × 144 米循环，生产 PointGraph',pending


if __name__=='__main__':
    nav_newline = '\r\n' if b'\r\n' in (ROOT/NAV).read_bytes() else '\n'
    read_wait = 'read.dependency.Complete();' + nav_newline + ' ' * 16
    probes = [
        (STORY,'i >= 2 && !Story.SecondChapter','i >= 3 && !Story.SecondChapter'),
        (SESSION,'Persistence.Load().ForVisit()','Persistence.Load()'),
        (EXIT,'here.Route == -2 ? 2 : here.Route','here.Route'),
        (BRANCHES,'Finished(590410)','Finished(590409)'),
        (BRANCHES,'!HangPlaque(CommitKeeperMercy)','false'),
        (BRANCHES,'Story.Hidden == 7','Story.Hidden != 0'),
        (SCENE,'BossRush_Myriad"','BossRush_Myriad2"'),(SCENE,'Markers/PlayerSpawn','Markers/BadSpawn'),
        (GRID,'Cols = 8','Cols = 9'),(PROTO,'graph.graphIndex>=32','graph.graphIndex>32'),
        (SESSION,'ConfirmEntry(report)','ConfirmEntry(null)'),
        (SESSION,'homeVisit = MyriadRuntimeModule.Persistence.PendingHomeVisit;', 'homeVisit = null;'),
        (SESSION,'lease.Release(AfterUnload);','lease.Release(null);'),
        (SESSION,'homeVisit != null && SceneRuntimeGate.IsBaseHubSceneName(SceneManager.GetActiveScene().name)','homeVisit != null'),
        (SESSION,'Persistence?.ConfirmHome(homeVisit);','Persistence?.ConfirmHome(null);'),
        (SESSION,'houses.InstallRides();',''), (SESSION,'Persistence.Enter(beat, assemble)','Persistence.Enter(beat)'),
        (SAVE,'assemble?.Invoke();',''), (SAVE,'if (!active) Leaving();',''),
        (SCENE,'resolve(MyriadSunveil.BundlePath)','resolve(EntryBundle)'),
        (SCENE,'resolve(MyriadEffects.BundlePath)','resolve(Bundle)'),
        (SCENE,'resolve(MyriadEquipmentModels.GearPath)','resolve(Bundle)'),
        (SCENE,'ValidGuide(resolve(GuideModel))','true'), (SCENE,'CAB-37ce3a431ab9edaa','CAB-foreign'),
        (NAV,'graph.graphIndex>=32','graph.graphIndex>32'), (NAV,'graph.optimizeForSparseGraph=false','graph.optimizeForSparseGraph=true'),
        (NAV,'if (layer.Dirty) Rollback','if (false) Rollback'),
        (NAV,'if (KnownSlab) context.EnsureValidFloodFill();',''),
        (NAV,'bytes<=headroom','true'),
        (NAV,read_wait+'var hierarchy=','var hierarchy='),
        (NAV,read_wait+'var source=','var source='),
        (NAV,'KnownHierarchy && KnownSlabDependencies()','KnownHierarchy'),
        (NAV,'used+bytes>limit','used>limit'),
        (NAV,'source.CopyTo(copy);','copy.CopyTo(source);'),
        (NAV,'copy.Allocate(n);','source.Allocate(n);'),
        (NAV,'return copy.ByteSize<=capacity;','return copy.ByteSize<=capacity+bytes;'),
        (NAV,'finally { copy.Dispose(); }','finally { }'),
        (NAV,'(neighbors & (bit-1))!=adjacent[i]','false'),
        (NAV,'index>used-4','false'),
        (NAV,'span.Length>(used-index)/4','false'),
        (NAV,'adjacent[i] & ~removed','adjacent[i] & ~dirty'),
        (NAV,'MarkMove(r);',''), (NAV,'!KnownHierarchy || !MarkLocal','!MarkLocal'),
        (NAV,'sizes[i]<128 || ChangesSlab','ChangesSlab'), (NAV,'while (previous!=dirty);','while (false);'),
        (TENANTS,'x*x+z*z>=2500f','x*x+z*z>=2499f'),(TENANTS,'g.Pause.Pause();','g.Pause.Resume();'),
        (TENANTS,'sound(g.AI)=g.Notice.World','sound(g.AI)=g.Patrol.World'),
        (TENANTS,'g.AI.patrolPosition=g.Patrol.World','g.AI.patrolPosition+=delta'),
        (TENANTS,'if (aim.Room!=room) return false;',''),
        (TENANTS,'g.Mover.SetPositionAndRotation(g.Target.position+delta,g.Target.rotation,false);','g.Actor.SetPosition(g.Target.position+delta);'),
        (ROSTER,'clone.hasSkill=false;','source.hasSkill=false;'),
        (WORLD,'if(Current==MyriadDeck.Tower)LeaveTowerFloor();',''),
        (WORLD,'else if(Navigation.Ready)MoveTower(towerAnchor,true);',''),
        (TOWER,'while (opCount>0 && Navigation.Ready)','if (opCount>0 && Navigation.Ready)'),
        (TOWER,'towerLocked=opCount>0;','towerLocked=false;'),
        (POSTS,'BeginSingle(shift,SlideSource.Crank);','BeginManual(shift);'),
        (CHIEFS,'player,SlideSource.InkLine','player,SlideSource.DrumToken'),
        (DRUMS,'p,SlideSource.Clock','p,SlideSource.DrumToken'),
        (DRUMS,'slideSource==SlideSource.DrumToken && moving','!natural && moving'),
        (DRUMS,'paper?.FinishExposure();',''),
        (DRUMS,'ItemsShifted(playerOrder);','ItemsShifted(!natural);'),
        (DRUMS,'PairsShifted(playerOrder);','PairsShifted(!natural);'),
        (REWARDS,'AtLintel() && keeperDown && PlateInSun','AtLintel() && PlateInSun'),
        (REWARDS,'walkedFromOutside = false;',''),
        (REWARDS,'movedToSun = keeperDown && manual;', 'movedToSun = keeperDown;'),
        (REWARDS,'ReadRow(manual);','ReadRow(true);'),
        (BRANCHES,'!manual || planCount != 1','planCount != 1'),
        (BRANCHES,'!retired && elapsed >= 5f','!retired && elapsed >= 6.6f'),
        (PAIRS,'PairJoined?.Invoke(pair, manual);','PairJoined?.Invoke(pair, true);'),
        (OBJECTIVES,'Quests?.ReachedSun(id, manual);','Quests?.ReachedSun(id, true);'),
        (DRUMS,'if(WaitToSound(rhythm))','if(false)'),
        (DRUMS,'d.Winding && d.Ready<=rhythm.Due','d.Winding && d.Ready>rhythm.Due'),
        (DRUMS,'if(interrupted.Warned)ClearWarning(deck==MyriadDeck.Well);',''),
        (DRUMS,'Time.time+MyriadRules.LampWarning(Pattern));','Time.time);'),
        (DRUMS,'TowerMoving || Traveling || TokenBusy ||','Traveling || TokenBusy ||'),
        (DRUMS,'rhythm.Due - Time.time > 5f','rhythm.Due - Time.time >= 5f'),
        (DRUMS,' || !CanStartBeat()) return false;',') return false;'),
        (PRESENTATION,'CanStart = CanStartBeat,','CanStart = () => true,'),
        (DRUMS,'TowerMoving || Traveling || !Navigation.Ready ||','Traveling || !Navigation.Ready ||'),
        (DRUMS,'left>0 || shifting || TowerMoving || !Navigation.Ready','left>0 || shifting || !Navigation.Ready'),
        (DRUMS,'heldRail==null || deck!=Current || leavingRail>=0','heldRail==null || leavingRail>=0'),
        (DRUMS,'i==player && heldRail==null && home.Doors!=doors','i==player && home.Doors!=doors'),
        (CHIEFS,'!Navigation.Ready || shifting || TowerMoving || Traveling','!Navigation.Ready || shifting || Traveling'),
        (SESSION,'houses.ExitLights','0'), (WORLD,'TickExtraction();',''),
        (EXIT,'LampCount >= 3','LampCount >= 2'),(EXIT,'TryDebit(3000L','TryDebit(300L'),
        (EXIT,'<= .70f * who.MaxWeight','<= .80f * who.MaxWeight'),
        (EXIT,'return pausedUntil > Time.time','return true'),
        (EXIT,'Vector3.zero, 12f);','Vector3.zero, 5f);'),
        (WORLD,'!TowerMoving)Wrap(p);','true)Wrap(p);'),
        (WORLD,' || OnTrack(home))continue;',')continue;'),
        (WORLD,'!main || OnTrack(room) ||','!main ||'),
        (DRUMS,'NearestCopy(arrive[i],p);','arrive[i];'),
        (WORLD,'? TowerMoving : shifting && room.Deck==moving','? shifting : shifting && room.Deck==moving'),
        (WORLD,'if(small)player=TowerFocus(player);',''),
        (WORLD,'var delta=target-TowerFocus(p);','var delta=target-p;'),
        (WORLD,'ReleaseDistantBatches();',''),
        (EAVES,'RenderPipelineManager.endCameraRendering-=EndDistantBatches;',''),
        (EAVES,'Object.Destroy(page.Mesh);',''),
        (WORLD,'WatchTowerView(false);',''),
        (WORLD,'WatchLanternView(true);',''),
        (WORLD,'WatchLanternView(false);',''),
        (LANTERNS,'RenderPipelineManager.endCameraRendering -= EndLanternView;',''),
        (LANTERNS,'                RestoreLanternView();',''),
        (LANTERNS,'lamp.forceRenderingOff = false;','lamp.forceRenderingOff = true;'),
        (LANTERNS,'culledLamps.Clear();',''),
        (LANTERNS,'depthFirst?.Enqueue(camera);',''),
        (WORLD,'depthFirst=new MyriadDepthFirst(Rooms,Library.Material.shader);',''),
        (WORLD,'towerViewFrame==Time.frameCount-1 && !Traveling && !TowerMoving','true'),
        (WORLD,'if(!Navigation.PrepareTower())return;',''),
        (WORLD,'if(beganAt==0)return;','if(beganAt!=0)return;'),
        (NAV,'pending.Home.Deck==MyriadDeck.Tower','true'),
        (TENANTS,'GeometryUtility.TestPlanesAABB(previous,target)','false'),
        (TENANTS,'GeometryUtility.TestPlanesAABB(current,new Bounds(from+Vector3.up*3.5f,size))','false'),
        (TENANTS,'MyriadGrid.Gap(to.x,to.z,feet.x,feet.z)<6','false'),
        (TENANTS,'Chasing(g) || (at-feet)','(at-feet)'),
        (TOWER,'settle ? player : TowerFocus(player);','player;'),
        (TOWER,'d.Tell.Strike.Move==MyriadMove.Cross?4:1','1'),
        (TOWER,'new MyriadTowerShift(false,(col+i)&3,sign)','new MyriadTowerShift(true,(col+i)&3,sign)'),
        (TOWER,'if (reduced) return t<.5f','if (reduced) return t<.6f'),
        (TOWER,'if (towerReduced) QuietShade(t);',''),
        (TOWER,'Tenants.CanSlideTower(room,towerBefore[id],dest,player,lastTowerView,nextTowerView)','Tenants.CanMove(room,dest)'),
        (WORLD,'AlignTowerTrack(actor.transform.position);','CatchTowerTurn(actor.transform.position);'),
        (TENANTS,'|| !frozen.Contains(room))return false;','|| frozen.Contains(room))return false;'),
        (TENANTS,'TestPlanesAABB(current,new Bounds(before+mid,size))','TestPlanesAABB(previous,new Bounds(before+mid,size))'),
        (TOWER,'MyriadGrid.Nearest(dest.z,focus.z,96)','MyriadGrid.Nearest(dest.z,player.z,96)'),
        (TENANTS,' || !Offscreen(destination+center,size)',''),
        (DRUMS,'RevealTracks(p);',''),
        (DRUMS,'distantTracks|=1UL<<i;','distantTracks=0;'),
        (DRUMS,'if(stillBeat && !animated[i])MarkStill(ById[(int)moving,i],true);',''),
        (DEPTH,'49f + 12f + 3f','49f + 3f'),
        (DEPTH,' || main && main.IsInAdsInput',''),
        (WORLD,'TowerMoving && p.y>210f','TowerMoving'),
        (WORLD,'p.z>0 ? 1-innerId : innerId','innerId'),
        (WORLD,'InCloset && p.y-room.Position.y>64f','InCloset'),
        (TENANTS,'player.y-center.y>64f','player.y-center.y>14f'),
        (WORLD,'if(remaining>=51)continue;', 'if(remaining>=24)continue;'),
        (WORLD,'!LandingNeighbor(x,z,player)', 'false'),
        (FALLS,'!LandingLinked(arriveAt,true)', 'false'),
        (PASSAGES,'3*24+6', '2*24+6'),
        (PASSAGES,'&& ExitLinked(site.To)',''),
        (PASSAGES,'nearest.z,feet.x,feet.z)<51','nearest.z,feet.x,feet.z)<24'),
        (FALLS,'TowerRide(MyriadDeck.Well,CentralHoist)','TowerRide(MyriadDeck.Well,30)'),
        (EXIT,'Depart(6);','Depart(1);'),
        (SESSION,'leaving = true;','Release();'),
        (SESSION,' || !lease.IsReturning','')]
    if SOURCE_ONLY and not (ROOT/PROTO).exists():
        FILES.remove(PROTO)
        probes = [p for p in probes if p[0] != PROTO]
    missing = []
    def check(files):
        report, pending = inspect(files)
        if not missing:
            missing.extend(pending)
        return report, pending
    run('MyriadRaidGuard',FILES,check,probes)
    if SOURCE_ONLY and missing:
        print('MyriadRaidGuard: PARTIAL 缺少私有原型或包头', ', '.join(missing))
        sys.exit(2)
