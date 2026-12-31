"""名册按实际 Add、Turf 表重算，双门神计两人，地盘护卫另计。"""
import re
from collections import Counter
from cs_source_util import clean_source
from myriad_audit import require, run

TUNING='Myriad/MyriadCombatTuning.cs'
ROSTER='Myriad/MyriadRoster.cs'
TENANTS='Myriad/MyriadTenants.cs'
TENANT_PATHING='Myriad/MyriadTenants.Pathing.cs'
NAV='Myriad/MyriadNavigation.cs'
WORLD='Myriad/MyriadWorld.Enemies.cs'
BOARD='Myriad/MyriadWorld.cs'
POSTS='Myriad/MyriadPosts.cs'
CHIEFS='Myriad/MyriadChiefs.cs'
ENTRANCE='Myriad/MyriadChiefEntrance.cs'
DRUM='Myriad/MyriadDrummer.cs'
BEASTS='Bestiary/BestiaryRaid.cs'
VISITORS='Myriad/MyriadVisitors.cs'
PAIRS='Myriad/MyriadWorld.Pairs.cs'
GUARDS='Myriad/MyriadGuardPosts.cs'
ANIMATION='Myriad/MyriadAnimation.cs'
MASTERS='Myriad/MyriadMasters.cs'
PAPER='Myriad/MyriadPaper.cs'
OBJECTIVES='Myriad/MyriadWorld.Objectives.cs'
FILES=[TUNING,ROSTER,TENANTS,TENANT_PATHING,WORLD,NAV,BOARD,POSTS,CHIEFS,ENTRANCE,DRUM,BEASTS,VISITORS,MASTERS,PAPER,OBJECTIVES,GUARDS,ANIMATION,PAIRS]


def inspect(files):
    source=clean_source(files[TUNING])
    require('ActiveLimit = 16;' in source,'同时活动上限')
    require('clone.setActiveByPlayerDistance = false;' in source,'距离休眠未解除')
    require('clone.forceTracePlayerDistance = 0f;' in source,'不可跨图强制追踪')
    require('Add(deck, MyriadPost.Turf, 1,' in source and 'Add(deck, MyriadPost.Escort, 1,' in source,'地盘成对')
    decks=Counter()
    posts=Counter()
    bosses=Counter()
    for deck,post,n,chief in re.findall(r'Add\(MyriadDeck\.(\w+), MyriadPost\.(\w+), (\d+), "[^"]+"(?:, MyriadChief\.(\w+))?\);',source):
        decks[deck]+=int(n)
        posts[post]+=int(n)
        if chief: bosses[chief]+=int(n)
    territories=set()
    for deck,turf in re.findall(r'Turf\(MyriadDeck\.(\w+), MyriadTurf\.(\w+),',source):
        decks[deck]+=2
        territories.add(turf)
    require(len(territories)==8 and decks==dict(Eaves=17,Gallery=58,Well=31,Tower=5),'地盘或分层人数 '+str(decks))
    require(posts==dict(Guard=26,Artisan=12,Ranger=10,Watchman=8,Marksman=8,Puppet=6,Mover=5,Pusher=3,
                        Named=13,Drummer=4),'岗位数量 '+str(posts))
    require(len(bosses)==12 and bosses['Gates']==2 and sum(bosses.values())==13,'十二位头目与门神双身')
    roster,tenants,pathing,world=(re.sub(r'\s+','',clean_source(files[k])) for k in (ROSTER,TENANTS,TENANT_PATHING,WORLD))
    for token in ['BestiaryRuntimeModule.RegisterModGarrisonSlot(p.Position,-1)', 'MyriadCombatTuning.Tune(',
                  'if(!Team.IsEnemy(actor.Team,Teams.player))throw', 'ReleaseFromPlayerDistanceSleep(actor)',
                  'ReleaseFromPlayerDistanceSleep(candidate.Actor)', 'if(active>=limit&&(spare==null||nearest>=far-8))return;',
                  'if(active>=limit&&spare==null)spare=GateRelief(player,outfar);',
                  'if(p.Slot.Chief==MyriadChief.Gates&&distance<=55*55)continue;',
                  'Outstanding!=0', 'StandDown(spare);--Active;', 'world.Tenants.Register(actor)',
                  'if(!seeker.graphMask.Equals(mask))throw', 'MyriadRules.CarriesFightNoise(',
                  'world.Navigation.Bind(slot.Deck,actor)', 'Actor.BeforeCharacterSpawnLootOnDead-=Handler',
                  'if(current==this)current=null;', 'p.Home.Deck==world.Current','clone.team=Team.IsEnemy(Teams.scav,Teams.player)']:
        require(token in roster,'名册运行时缺少 '+token)
    cap=re.sub(r'\s+','',source)
    require('returncurrent==MyriadDeck.Gallery&&!next.VaultGuard?ActiveLimit-pendingVault:ActiveLimit;' in cap and
            'p.Dead||p.Waiting' in roster and
            'if(here&&VaultGuard(p)){if(!p.Issued||p.Away)++pendingVault;if(!vault)continue;}' in roster and
            'StandDown(p);if(here&&VaultGuard(p))++pendingVault;' in roster and
            'if(!busy&&!VaultGuard(p)&&distance>40*40' in roster and
            'intlimit=MyriadCombatTuning.Available(world.Current,pendingVault,candidate.Slot);' in roster and
            'if(active>=limit){StandDown(spare);--Active;}' in roster,
            '假金库活人首次进入和重返均有预留，退场要重算，实际活跃人数不能越过十六')
    require('g.Mover.SetPositionAndRotation(g.Target.position+delta,g.Target.rotation,false);' in tenants and
            'varto=g.Target.position+delta;' in tenants,'刚体与落物必须沿同一方向平移')
    require('navigation.Bind(room.Deck,g.Actor)' in tenants and 'g.Actor.SetPosition(g.Target.position+delta)' in tenants,
            '换层时的单层图或搬屋跟随缺失')
    for fragment in ['seeker.preProcessPath+=g.Reposition;', 'Seeker.preProcessPath-=Reposition;',
                     'Assign(g,null);', 'Roster?.ChangeFloor(g.Actor,f.Landing);']:
        require(fragment in tenants,'桥面或寻路守卫 '+fragment)
    for fragment in ['path.nnConstraint.graphMask=navigation.Mask(house.Deck);', 'Physics.CapsuleCast(']:
        require(fragment in pathing,'桥面或寻路守卫 '+fragment)
    require('return!MyriadRaidScene.IsActiveScene;' in tenants and 'owner.graphs.Length>0' in tenants,
            '地图组装期间不能将无主 Path 交给 Seeker')
    history=tenants[tenants.find('privatesealedclassBackupAccess<T>'):tenants.find('privatestaticboolInsideBackup')]
    require('Tvalue=list[i];' in history and 'InsideBackup(point(refvalue)-center)' in history and
            'list.RemoveAt(i);' in history and '.GetValue(' not in history and 'entries[i]' not in history,
            '安全位置清理不能逐项装箱，须按当前位置判断')
    require('Mathf.Abs(delta.y)<6&&Mathf.Abs(delta.x)<=12&&Mathf.Abs(delta.z)<=12' in tenants and
            'historyAccess.Forget(history,center);return;' in tenants and 'ForgetFallback(history,center);' in tenants and
            'InsideBackup((Vector3)position.GetValue(history[i])-center)' in tenants and
            'if(!frozen.Contains(room))Forget(from);' in tenants and 'History()?.Clear();' in tenants,
            '历史清理范围、方向、切层清空或反射兼容路径错误')
    require('seeker.CancelCurrentPathRequest(false)' in clean_source(files[NAV]), '取消时不能再次回收旧请求')
    board=re.sub(r'\s+','',clean_source(files[BOARD]))
    # test10 的斥候和风痕离开檐上后仍在按旧巡逻点寻路，收起实例必须先于撤去楼层碰撞。
    beasts,visitors=(re.sub(r'\s+','',clean_source(files[k])) for k in (BEASTS,VISITORS))
    order=[beasts.find(token) for token in ('created=awaitclone.CreateCharacterAsync(',
        '!MyriadWorld.PlaceVisitor(created,position))return;', 'BestiaryActors.Adopt(created,family);',
        '!MyriadWorld.BindVisitor(member))return;', 'live.Add(newLive{Member=member,')]
    require(min(order)>=0 and order==sorted(order) and 'world.Tenants.AdmitVisitor(visitor)' in visitors and
            'g.House.Deck!=MyriadDeck.Eaves' in tenants and 'navigation.Bind(MyriadDeck.Eaves,actor);' in tenants,
            '访客须在官方创建之后按原屋校验落点，登记寻路和屋号后才能纳入刷怪名册')
    floor=board[board.find('internalvoidChangeFloor('):board.find('privatevoidWrap(')]
    order=[floor.find(token) for token in ('Tenants.ShowVisitors(false);','home.Body.detectCollisions=',
                                         'if(destination==MyriadDeck.Eaves)Tenants.ShowVisitors(true);')]
    require(min(order)>=0 and order==sorted(order) and 'Tenants?.ShowVisitors(false);' in visitors and
            'g.VisitorSleeping=true;g.Actor.gameObject.SetActive(false);' in tenants and
            'g.VisitorSleeping=false;g.Actor.gameObject.SetActive(true);' in tenants and
            all('ShiftVisitorPoint(refmember.'+key+',from,room.Position);' in tenants
                for key in ('Home','Destination','LastSeen','ThreatPosition')),
            '访客离层与退场须收起，脚下恢复后才能唤醒同一实例，巡逻与逃跑目标随屋搬运')
    choose=board.find('arrivalRoster=newMyriadRoster(this);')
    score=board.find('foreach(varpostinarrivalRoster.Posts)')
    place=board.find('room.Relocate(Center(room.Deck,CellOf(room.Deck,room.Id),origin))')
    build=board.find('OrientArrival();')
    require(0<=choose<score<place and 0<=build<board.find('Loot.Seal();') and 'ClearEnemies();' in board,
            '入场朝向须在同一份尚未发布的名册上选定，退局必须清理')
    activate='Enemies=arrivalRoster??newMyriadRoster(this);arrivalRoster=null;Enemies.Publish();Tenants.Roster=Enemies;'
    require(activate in world and 0<=world.find('!Navigation.Ready')<world.find(activate),'预选名册未在图发布后交给房客')
    publish=roster.find('internalvoidPublish()')
    register=roster.find('BestiaryRuntimeModule.RegisterModGarrisonSlot(p.Position,-1)')
    require(0<=publish<register<roster.find('current=this;') and roster.count('current=this;')==1,
            '未定向前不能登记全局驻点或提前激活')
    clear=world[world.find('internalvoidClearEnemies()'):]
    require('Tenants.Roster=null;' in clear and 'Enemies?.Dispose();Enemies=null;' in clear and
            'arrivalRoster?.Dispose();arrivalRoster=null;' in clear,'名册退出和中止时清理不完整')
    posts,chiefs,entrance,drum=(re.sub(r'\s+','',clean_source(files[k])) for k in (POSTS,CHIEFS,ENTRANCE,DRUM))
    masters,paper,goals=(re.sub(r'\s+','',clean_source(files[k])) for k in (MASTERS,PAPER,OBJECTIVES))
    guards,poses=(re.sub(r'\s+','',clean_source(files[k])) for k in (GUARDS,ANIMATION))
    require('owner.GuardRoom(slot.Member,outseat)' in roster and
            'seat>=0?GuardPoint(room.Id,seat):StationPoint(post)' in roster and
            'if(p.Seat>=0)DrawPrimary(actor);' in roster and
            'SkyIslandEnemyArmory.WeaponSlot(actor.CharacterItem,true)' in guards and
            '!states.Current(MyriadSite.Armory).Baseline,states.Current(MyriadSite.Tea).Baseline' in guards,
            '空架和茶客须来自既有守屋人名额，保留正式主武器')
    require('RestoreTeaModels();' in poses and 'PoseTeaModels();' in poses and
            'caseMyriadPose.Tea:' in poses and 'caseMyriadPose.DrawGun:' in poses and
            'MyriadRoster.Live?.FetchingGun(__instance)==true' in paper and
            'SeatGuest(p);' in posts and 'ForgetGuest(p);' in posts and 'ClearTea();' in posts and
            'PauseTea();' in posts and 'TickTea(player);' in posts and 'g.Phase=TeaPhase.Armed;g.Release();' in guards,
            '入座、取枪前禁射、受惊、挪排、死亡与退出必须交还手持和行为树')
    stage=re.sub(r'\s+','',clean_source(files[PAIRS]))
    require('if(FetchingGun(p.Actor)){teaAwake=true;continue;}' in stage and
            'world.TeaAttendance(p,false);p.AI.StopMove();' in roster and
            'world.TeaAttendance(candidate,true);' in roster and
            'if(guest.Phase==TeaPhase.Drawing)guest.Phase=TeaPhase.Fetch;' in guards and
            'if(p.Seat>=0&&world.FetchingGun(p.Actor))offer-=18;' in roster and
            'if(p.Seat>=0&&(!p.Issued||world.FetchingGun(p.Actor)))weight-=18;' in roster,
            '戏台不能覆盖取枪路径，休眠前后须还原武器，茶客候补不能反复挤占同一名额')
    call_sites=re.findall(r'CombatLine\(([^;]*)\)',chiefs+posts+masters+paper)
    used=set(re.findall(r'"((?:CALL|B\d\d)\.\w+)"',' '.join(call_sites)))
    wanted={f'B{i:02}.{verb}' for i in range(2,13) for verb in ('call','hurt')} | {'B04.empty','B06.echo'}
    wanted.update('CALL.'+k for k in 'Guard Artisan Ranger Watchman Marksman Mover Pusher Drummer Escort alarm dark lost roll'.split())
    require(used==wanted, '动作喊话缺漏或错键 '+str(sorted(used^wanted)))
    require('world.NoticePost(p);' in roster and 'DousedLamp(id);' in goals and
            'GateExchange(present,room,player);' in masters and 'if(health>0&&health<d.LastHealth)HurtLine(d);' in chiefs and
            'if(d.Counter.CountingAloud)CombatLine(d.Post,"B09.call");' in chiefs,
            '接敌、灭灯、双门神、实际受伤及第 5/6 发的触发链必须完整')
    require('!battleCalls.MaySpeak(now,key)' in chiefs and 'p.Slot.Post==MyriadPost.Puppet||!ActivePost(p)' in chiefs and
            'p.Home.Deck!=Current' in chiefs and 'BossRushUI.IsOfficialHudHidden()' in chiefs and
            'varline=MyriadLines.Pair(key);CallOut(line[0],line[1]);battleCalls.Spoke(now,key);' in chiefs and
            'battleCalls.Hold(Time.time);Duckov.UI.NotificationText.Push(L10n.T(zh,en));' in drum,
            '仅同层活人经 HUD 显示已审台词，避免打断掌鼓人，木人无声')
    require('Enemies.Died-=LostPost;' in posts and 'Enemies.Spawned-=TakePost;' in posts and
            'UnbindPlayer();foreach(vardinduties)Retire(d);duties.Clear();ClearTea();ClearLights();StopChiefs();' in posts and
            'RuntimeStatModifierTracker.RemoveAll(grabbed,"Myriad");canGrabAt=Time.time+MyriadStrings.Bind;captor=null;' in posts,
            '离图必须移除岗位监听、木人约束、滚灯和头目')
    require('if(captor==null&&Time.time>=canGrabAt&&' in posts and
            'canGrabAt=Time.time+MyriadStrings.Bind;captor=null;' in posts and
            'd.PinUntil=Time.time+MyriadStrings.Bind;' in posts and 'Time.time>=captor.PinUntil' in posts,
            '三具木人共同遵守玩家脱身窗口，不能轮流接手')
    require('light.Trail.Step(light.Row,FlatPoint(player),FlatPoint(pos),Time.deltaTime,' in posts and
            'who.CharacterRunSpeed,light.HitPlayer||Traveling||InCloset))Stamp(11);' in posts and
            posts.count('Stamp(11);')==1, '第 11 枚章须沿实际脚点跟灯，不能忽略受击和离层')
    patrol=posts[posts.find('privateboolPatrol('):posts.find('privatestaticboolWatched(')]
    teleport=patrol.find('p.Actor.SetPosition(')
    require(0<=patrol.find('BossSignatureStrike.InView(p.Actor)')<teleport<patrol.find('Tenants.Register(p.Actor)') and
            'gap.sqrMagnitude<2500||(goal-player).sqrMagnitude<2500' in patrol and
            'i==0?MyriadGrid.East:i==1?MyriadGrid.North:MyriadGrid.South;' in posts,
            '巡更须向东绕行，跨边要避开画面和玩家，并更新房客归属')
    require('KeeperHold=1.5f;' in entrance and 'lens.SetTarget(keeperFocus);' in entrance and
            'ReferenceEquals(heldLens.target,keeperFocus)' in entrance and 'heldLens.SetTarget(oldFocus);' in entrance and
            'HideEntrance();chiefCard?.Dispose();chiefCard=null;' in chiefs and 'Object.Destroy(group.gameObject);' in entrance,
            '首领镜头交还或横幅清理路径缺失')
    sequence=['boolfirstBeat=nearby&&NameChief(d);','sounds.Boss(theme,d.Actor,nearby);','if(firstBeat)StrikeGreatDrum(false);']
    positions=[chiefs.find(token) for token in sequence]
    require(min(positions)>=0 and positions==sorted(positions) and
            'boolopeningShot=!KeeperAnnounced||HoldingKeeper;' in drum and 'if(openingShot)return;' in drum and
            'if(Story.Rested)return;' in drum and 'if(!deadDrum&&!foe&&Story.Rested&&Current==MyriadDeck.Tower)' in drum,
            '掌鼓人第一声须与曲首同帧，镜头交还前或已休息未开枪时不能启战')
    counter=drum[drum.find('privateboolStrikeTower('):drum.find('privatevoidStartTowerShift(')]
    require('opening=false;keeper.Cancel(this);' in counter and
            'if(steps!=0&&guestAt>0&&guest.Armed&&room==guestRoom)guest.ShiftAway();' in drum and
            'if(!guest.Armed)ClearGuest();else{guestAt+=Time.time-shoveAt;ShowGuestTell();}' in drum and
            'guestInk?.Dispose();guestInk=null;' in drum and 'guestInk=newMyriadFxInk(guestRoom.Root,guestShot,' in drum,
            '反打不能误发送客，炮屋被移走要取消，否则须补回预警时间')
    # 两轴分段重置会把鼓楼推排拉长至 6 秒。三格、四向、外檐间隙与实物寻路另由 C06Cross 实测。
    motion=drum[drum.find('privatevoidMoveTower('):drum.find('privateconstfloatHeadShare=')]
    order=[motion.find(s) for s in ('(Time.time-shoveAt)/MyriadRules.ShiftSeconds',
        'TowerProgress(t,towerCross,towerReduced)', 'newVector3(delta.x*step.x,0,delta.z*step.y)',
        'if(t<1||!Navigation.Ready)return;', 'towerCells[id]=towerAfter[id];', 'Connect(TowerAt(id));',
        'Navigation.Refresh();', 'Tenants.Freeze(TowerAt(id),false);')]
    require(drum.count('shoveAt=')==1 and min(order)>=0 and order==sorted(order) and
            'if(push.Move==MyriadMove.Cross)WarnCrossLamps(home,push);' in drum and
            'boolsafe=!strike.Covers(FlatPoint(room.Position-home.Position));' in drum,
            '鼓楼十字推排须共用预警判定、一次计时和一次收尾，通路恢复后才可放开演员')
    return '111 名身体，17 / 58 / 31 / 5，8 地盘，12 头目，16 人上限', []


if __name__=='__main__':
    run('MyriadRosterGuard',FILES,inspect,[(TUNING,'ActiveLimit = 16','ActiveLimit = 17'),
        (TUNING,'MyriadPost.Guard, 18','MyriadPost.Guard, 19'),
        (TUNING,'setActiveByPlayerDistance = false','setActiveByPlayerDistance = true'),
        (TUNING,'MyriadPost.Named, 2','MyriadPost.Named, 1'),
        (ROSTER,'!Team.IsEnemy(actor.Team,Teams.player)) throw','false) throw'),
        (ROSTER,'ReleaseFromPlayerDistanceSleep(actor)','SkipSleepCheck(actor)'),
        (ROSTER,'active>=limit && (spare==null','active>limit && (spare==null'),
        (ROSTER,'active>=limit && spare==null','active>limit && spare==null'),
        (ROSTER,'MyriadChief.Gates && distance<=55*55','MyriadChief.Gates && distance<=40*40'),
        (ROSTER,'!p.Issued || p.Away) ++pendingVault','!p.Issued) ++pendingVault'),
        (ROSTER,'if (here && VaultGuard(p)) ++pendingVault;',''),
        (ROSTER,'!busy && !VaultGuard(p) && distance>40*40','!busy && distance>40*40'),
        (TUNING,'ActiveLimit - pendingVault','ActiveLimit + pendingVault'),
        (ROSTER,'!seeker.graphMask.Equals(mask)','false'),
        (ROSTER,'MyriadRules.CarriesFightNoise','CanAlwaysHear'),
        (TENANTS,'g.Target.position+delta','g.Target.position-delta'),
        (TENANTS,'g.Actor.SetPosition(g.Target.position+delta)','g.Actor.SetPosition(g.Target.position-delta)'),
        (TENANTS,'var to=g.Target.position+delta','var to=g.Target.position-delta'),
        (TENANTS,'Seeker.preProcessPath-=Reposition;','Seeker.preProcessPath+=Reposition;'),
        (TENANTS,'Roster?.ChangeFloor(g.Actor,f.Landing);','Roster=null;'),
        (TENANTS,'owner.graphs.Length>0','owner.graphs.Length>=0'),
        (TENANT_PATHING,'path.nnConstraint.graphMask=navigation.Mask(house.Deck);','path.nnConstraint.graphMask=navigation.Mask(MyriadDeck.Eaves);'),
        (NAV,'seeker.CancelCurrentPathRequest(false)','seeker.CancelCurrentPathRequest()'),
        (BOARD,'foreach(var post in arrivalRoster.Posts)','foreach(var post in differentRoster.Posts)'),
        (BOARD,'OrientArrival();','SkipArrival();'),
        (BEASTS,'!MyriadWorld.PlaceVisitor(created, position)','false'),
        (BEASTS,'!MyriadWorld.BindVisitor(member)','false'),
        (BOARD,'Tenants.ShowVisitors(false);',''),
        (VISITORS,'Tenants?.ShowVisitors(false);',''),
        (TENANTS,'ShiftVisitorPoint(ref member.Home,from,room.Position);',''),
        (TENANTS,'ShiftVisitorPoint(ref member.Destination,from,room.Position);',''),
        (TENANTS,'g.VisitorSleeping=false;','g.VisitorSleeping=true;'),
        (WORLD,'Enemies=arrivalRoster ?? new MyriadRoster(this);','Enemies=new MyriadRoster(this);'),
        (WORLD,'Enemies.Publish();','Enemies.PublishLater();'),
        (WORLD,'arrivalRoster?.Dispose();','arrivalRoster=null;'),
        (ROSTER,'current=this;','current=null;'),
        (TENANTS,'T value=list[i];','T value=(T)entries[i];'),
        (TENANTS,'point(ref value)-center','point(ref value)+center'),
        (TENANTS,'ForgetFallback(history,center);','return;'),
        (TENANTS,'if (!frozen.Contains(room)) Forget(from);','if (!frozen.Contains(room)) Forget(to);'),
        (POSTS,'RuntimeStatModifierTracker.RemoveAll(grabbed,','RuntimeStatModifierTracker.RemoveAll(ignored,'),
        (POSTS,'Time.time>=canGrabAt','Time.time>=d.Next'),
        (POSTS,'canGrabAt=Time.time+MyriadStrings.Bind;','canGrabAt=Time.time;'),
        (POSTS,'who.CharacterRunSpeed,light.HitPlayer','who.CharacterRunSpeed,false'),
        (POSTS,'BossSignatureStrike.InView(p.Actor)','false'),
        (POSTS,'i==0 ? MyriadGrid.East','i==0 ? MyriadGrid.West'),
        (PAIRS,'if (FetchingGun(p.Actor)) { teaAwake = true; continue; }',''),
        (ROSTER,'world.TeaAttendance(p,false);',''),
        (ROSTER,'world.TeaAttendance(candidate,true);',''),
        (ROSTER,'offer-=18;','offer+=18;'),
        (GUARDS,'!states.Current(MyriadSite.Armory).Baseline','states.Current(MyriadSite.Armory).Baseline'),
        (ROSTER,'if (p.Seat>=0) DrawPrimary(actor);',''),
        (PAPER,'MyriadRoster.Live?.FetchingGun(__instance) == true','false'),
        (ANIMATION,'RestoreTeaModels();',''),
        (POSTS,'ForgetGuest(p);',''),
        (POSTS,'PauseTea();',''),
        (CHIEFS,'!battleCalls.MaySpeak(now,key)','false'),
        (CHIEFS,'p.Slot.Post==MyriadPost.Puppet || !ActivePost(p)','!ActivePost(p)'),
        (CHIEFS,'if (d.Counter.CountingAloud)','if (true)'),
        (MASTERS,'GateExchange(present,room,player);',''),
        (PAPER,'world.CombatLine(post, "CALL.Marksman");','return;'),
        (OBJECTIVES,'DousedLamp(id);',''),
        (CHIEFS,'chiefCard?.Dispose();','chiefCard?.Hide();'),
        (ENTRANCE,'heldLens.SetTarget(oldFocus);','heldLens.SetTarget(keeperFocus);'),
        (CHIEFS,'if (firstBeat) StrikeGreatDrum(false);','if (!firstBeat) StrikeGreatDrum(false);'),
        (DRUM,'if (openingShot) return;','if (!openingShot) return;'),
        (DRUM,'if (!deadDrum && !foe && Story.Rested','if (!foe && Story.Rested'),
        (DRUM,'if (Story.Rested) return;','if (false) return;'),
        (DRUM,'(Time.time-shoveAt)/MyriadRules.ShiftSeconds','(Time.time-shoveAt)/(2f*MyriadRules.ShiftSeconds)'),
        (DRUM,'delta.z*step.y','delta.z*step.x'),
        (DRUM,'bool safe=!strike.Covers','bool safe=strike.Covers'),
        (DRUM,'guestAt+=Time.time-shoveAt;','guestAt=Time.time;'),
        (DRUM,'guest.ShiftAway();','guest=default;'),
        (DRUM,'guestInk?.Dispose();','guestInk=null;')])
