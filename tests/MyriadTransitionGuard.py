"""万间过渡里的状态归属。挪排、推屋、坠落、撤离和倒下这几段时间，谁停、谁接着走、谁来收尾。

来由是 2026-12-30 交付验收的 MY-032 至 MY-043。每条都在隔离副本里复现或读过调用链，修复后再由本守卫看住接线。
真实画面、手感和帧数不在这里验。
"""
import re
from pathlib import Path

from ArchitectureStructureGuard import extract_method_body
from cs_source_util import clean_source
from myriad_audit import ROOT, require, run

BEATS = 'Myriad/MyriadWorld.Beats.cs'
CHAI = 'Myriad/MyriadWorld.Chai.cs'
PASSAGES = 'Myriad/MyriadWorld.Passages.cs'
TENANTS = 'Myriad/MyriadTenants.cs'
RECOVERY = 'Myriad/MyriadRecovery.cs'
SESSION = 'Myriad/MyriadSession.cs'
WORLD = 'Myriad/MyriadWorld.cs'
EXIT = 'Myriad/MyriadWorld.Extraction.cs'
FALLS = 'Myriad/MyriadFalls.cs'
ANIM = 'Myriad/MyriadAnimation.cs'
STORY = 'Myriad/MyriadWorld.Story.cs'
SERVICES = 'Myriad/MyriadWorld.Services.cs'
RESIDENTS = 'Myriad/MyriadWorld.Residents.cs'
PAIRS = 'Myriad/MyriadWorld.Pairs.cs'
CHIEFS = 'Myriad/MyriadChiefs.cs'
DRUM = 'Myriad/MyriadDrummer.cs'
MASTERS = 'Myriad/MyriadMasters.cs'
POSTS = 'Myriad/MyriadPosts.cs'
FIGHT = 'Myriad/MyriadWorld.WholeFight.cs'
PRESENT = 'Myriad/MyriadWorld.Presentation.cs'
LOOT = 'Myriad/MyriadLoot.cs'
PASSIVE = 'Integration/Myriad/MyriadPassiveGear.cs'
ACTIVE = 'Integration/Myriad/MyriadActiveGear.cs'
FLOW = 'Integration/DeathWraith/DeathWraithSpawnFlow.cs'
LIFE = 'Integration/DeathWraith/DeathWraithLifecycleAndPersistence.cs'
DASH = 'Integration/Bonus/DragonSetBonus_Dash.cs'
SAIL = 'Integration/NewWeapons/StormArms/StormArmsSail.cs'
STAFF = 'Integration/NewWeapons/AstralStaff/AstralStaffController.cs'

NAMED = [BEATS, CHAI, PASSAGES, TENANTS, RECOVERY, SESSION, WORLD, EXIT, FALLS, ANIM, STORY, SERVICES, RESIDENTS, PAIRS,
         CHIEFS, DRUM, MASTERS, POSTS, FIGHT, PRESENT, LOOT, PASSIVE, ACTIVE, FLOW, LIFE, DASH, SAIL, STAFF]
# 整图刷新的调用点要一处不漏，所以把万间目录整个读进来。
FILES = NAMED + sorted(p.relative_to(ROOT).as_posix() for p in (ROOT/'Myriad').glob('*.cs')
                       if p.relative_to(ROOT).as_posix() not in NAMED)

# 这些方法自己就是挪排的一头一尾，或者由所列的门控挡在外面。新增整图刷新要么等 Settled，要么在这里写明缘由。
REFRESH = {
    'StartTowerShift': '推屋起手，屋子还没动',
    'MoveTower': '推屋落锁',
    'BeginSlide': '挪排起手，屋子还没动',
    'TickSlide': '挪排落锁',
    'CatchTowerTurn': 'TowerView 已排除推屋',
    'InstallPassages': '进楼装配，钟还没走',
    'FollowDeck': 'AllowsCounter 已排除挪排和推屋',
    'BindCrystal': 'CrystalReady 已排除挪排和推屋',
    'ReleaseCrystalRoutes': '由 ReleaseCounterRoutes 等 Settled 后调用',
}
HEAD = re.compile(r'\n {8}(?:(?:private|internal|public|protected|static|partial|async)\s+)+[^\n;={}]*?(\w+)\s*\([^\n]*\)\s*\n {8}\{')


def compact(text):
    return re.sub(r'\s+', '', clean_source(text))


def refreshers(text):
    text = clean_source(text).replace('\r\n', '\n')
    heads = [(m.start(), m.group(1)) for m in HEAD.finditer(text)]
    for hit in re.finditer(r'\bNavigation\.Refresh\(\);', text):
        owner = [name for at, name in heads if at < hit.start()]
        yield owner[-1] if owner else '?'


def inspect(files):
    code = {name: compact(files[name]) for name in NAMED}

    def body(name, signature):
        found = extract_method_body(code[name], re.sub(r'\s+', '', signature))
        require(found, f'找不到 {name} 的 {signature}')
        return found

    # MY-032：整图刷新要核对四层的格心，滑到一半或推到一半都会抛错，整趟被取消。
    require('privateboolSettled{get{return!shifting&&!TowerMoving&&Navigation.Ready;}}' in code[BEATS], 'Settled 要同时等两边落锁')
    for path in FILES:
        if not path.startswith('Myriad/'):
            continue
        for name in refreshers(files[path]):
            if name in REFRESH:
                continue
            inner = extract_method_body(compact(files[path]), name+'(') if name != '?' else ''
            require(0 <= inner.find('!Settled') < inner.find('Navigation.Refresh();'),
                    f'{path} 的 {name} 没等两边落锁就刷新整图')

    # MY-033：半空断气的箱子接着落，散件也要随桥落下。
    require('elseMyriadTenants.Current?.CatchCorpse(__0,__result.transform);' in code[RECOVERY], '尸体箱没有交给搬运接手')
    catch = body(RECOVERY, 'internal void CatchCorpse(')
    for part in ('g.Actor.CharacterItem!=body', 'Landing=fall.Landing,From=fall.From,Started=fall.Started,Loop=fall.Loop',
                 'tracked.Add(box,corpse);'):
        require(part in catch, '尸体箱要沿用断气者的同一段下落 '+part)
    require('g.Target.GetComponent<InteractablePickup>()' in body(TENANTS, 'private static bool Loose('), '官方拾取物没有刚体也算散件')
    for signature in ('internal void ReleaseBridge(', 'internal void ProtectTurns('):
        require('!Loose(g)' in body(TENANTS, signature), signature+' 漏了散件')

    # MY-034：绳子到顶停在那儿等幕布，写档没成才放回井边。
    require('if(!RopeExtract()){MoveRider(' in code[FALLS], '抓绳撤离成功后不能放手掉回去')
    require('internalvoidHoldRope(){if(ride==Ride.Pulled&&rider)MoveRider(takeoff+Vector3.up*11.5f);}' in code[FALLS] and
            'else{houses?.RestorePoses();houses?.HoldRope();}' in code[SESSION] and
            'if(houses==null||!Ready&&!leaving)return;' in code[ANIM], '黑幕合上前要接着托住绳顶的人，姿势也不能停')
    depart = body(EXIT, 'private void Depart(')
    require('Session.Return();if(disposed||!Session.Ready)return;departed=0;ExitStamps=0;if(ride==Ride.Pulled)' in depart,
            '撤离写档没成时要能再试')

    # MY-035：只有脚下这一层挪动才打断读纸、说话和领赏。
    require('privateboolFloorMoving{get{returnCurrent==MyriadDeck.Tower?opCount!=0:shifting&&moving==Current;}}' in code[BEATS],
            'FloorMoving 只看脚下这一层')
    require('&&!FloorMoving&&' in body(STORY, 'private bool AtPage('), '读纸认错了楼层')
    require('if(reading!=null&&(FloorMoving||Traveling||InCloset))reading.Cancel();' in code[STORY], '别层挪排不能合上纸')
    require('if(staying!=null&&FloorMoving&&' in code[SERVICES], '别层挪排不能打断住客')
    require('&&!FloorMoving&&' in body(RESIDENTS, 'private bool Available('), '住客认错了楼层')
    require('||FloorMoving||' in body(PAIRS, 'internal bool CanClaim('), '选好的赏别层一挪就没了')
    require('if(hallBeats!=rev&&(service==1||service==4||service==5||service==7))' in code[RESIDENTS] and '++hallBeats;' in code[BEATS],
            '只有挑屋子、挑排的几桩受挪排影响')

    # MY-036：遗物落定了，亡魂才出来。跟着脚下的屋走，不在的楼层收起，上 M 图。
    place = body(RECOVERY, 'private void PlaceTombs(')
    require(0 <= place.find('houses.PlaceTomb(body,latest);') < place.find('tombs.Clear();') < place.find('pair.Value();'), '亡魂抢在遗物前头')
    require('MyriadSession.WhenTombSettles(lootbox,delegate{TrySpawnStoredDeathWraithForRaid_DeathWraith(' in code[FLOW], '亡魂没有等遗物落定')
    require('MyriadSession.RecoveryScope?.KeepWraith(wraith);' in code[LIFE], '亡魂没有交给万间照看')
    require('boolhere=home.Deck==Current;' in body(RECOVERY, 'private void TendWraith(') and 'TendWraiths();' in body(WORLD, 'internal void ChangeFloor(')
            and 'if(wraiths.Contains(actor)){TendWraith(actor);return;}' in code[FIGHT], '换层和坠落后要重新收放亡魂')
    # 简单难度官方会留两份遗物，两只亡魂都要管，也都要上图。
    require('wraiths.Contains(actor))return;wraiths.Add(actor);' in code[RECOVERY] and
            'foreach(varactorinwraiths)TendWraith(actor);' in code[RECOVERY], '后来的亡魂顶掉了先来的')
    require('mapData.LostRooms=LostRoomsOn(Current);mapData.SoulRooms=WraithRooms;' in code[PRESENT] and
            code[RECOVERY].count('rooms|=1UL<<') == 2, 'M 图没有标全遗物和亡魂')
    require('newest=info;' in body(RECOVERY, 'internal void ExpectTomb(') and
            'varinfo=spawned[spawned.Count-1];' in body(RECOVERY, 'internal static DeadBodyManager.DeathInfo CreatingTomb(') and
            'varinfo=CreatingTomb(made);' in body(RECOVERY, 'internal void FoundTomb(') and
            'boollatest=!primaryPlaced&&(newest==null||ReferenceEquals(tombs[i].Value,newest));' in place and
            'if(latest)primaryPlaced=true;' in place and
            'if(!body||houses.HasTomb(body)||(pass==0)!=latest)continue;' in place, '多份遗物要先认准最近那一份，放好的不再动')
    require('if(room!=null&&!TombSpace(body,target)&&!InteriorTombNode(room,body,p,outtarget))room=null;' in
            body(RECOVERY, 'internal void PlaceTomb('), '最新一份不能压在先落地的青灯屋遗物上')
    require('TryConsumePendingDeadBodySpawnContext_DeathWraith(position,GetActiveSubSceneId_DeathWraith(),creating?.raidID);' in code[FLOW]
            and 'raidID.HasValue&&context.raidID!=raidID.Value' in code[FLOW], '同坐标的亡魂要跟自己的遗物走')

    # MY-037：背包里的药都认得，认不出的只在柜子里。
    medicine = body(SERVICES, 'private async UniTask<Deal> TryMedicine(')
    require('Loot.Unlabelled(v.Room.Deck,v.Room.Id,Bottle);' in medicine and 'CharacterItem.Inventory' not in medicine, '尝药只能看柜子')
    require('!item.Inspected&&medicine(item)' in body(LOOT, 'internal List<List<Item>> Unlabelled('), '只列没认出来的药')

    # MY-038：千斤坠只挡外力，自己发力的位移先打招呼。
    require('returnMyriadItemRuntime.TakeStride(main)||' in code[PASSIVE], '千斤坠没有放过自己发力的位移')
    require('striding==who&&strideFrame==Time.frameCount;striding=null;' in body(PASSIVE, 'internal static bool TakeStride('), '一次招呼只放一下')
    for path, count in ((DASH, 2), (SAIL, 1), (STAFF, 1)):
        moves = re.findall(r'(MyriadItemRuntime\.Stride\((\w+)\);)?(\w+)\.SetForceMoveVelocity\((?!Vector3\.zero)(?!k\.Velocity)', code[path])
        own = [m for m in moves if m[2] in ('main', 'player')]
        require(len(own) == count and all(m[0] and m[1] == m[2] for m in own), f'{path} 有自己发力的位移没打招呼')

    # MY-039：够不着玩家时隔着门还枪，不再站着挨打。
    require(code[MASTERS].count('AnswerFromInside(d,') == 3, '影子、抽屉和倒吊三位都要会还枪')
    require('if(inside)d.Riled=0;elseif(d.Actor.Health.CurrentHealth<d.LastHealth)d.Riled=Time.time+6f;' in code[MASTERS], '挨了打才还枪')
    require('if(MyriadStrings.Shoots(seen)||StringsCut&&(at-player).sqrMagnitude<MyriadSight.Torch*MyriadSight.Torch){if(!Cover(at,player))FireAt(' in code[CHIEFS] and
            'elseif(StringsCut)AnswerFromInside(d,at,player,1.05f);' in code[CHIEFS], '木头人倒光后牵线人要自己开枪，看不见的远处先惹到他才还手')
    # 抽屉里四样都能卖钱。每趟只发六样，拿完还能抢先拉开打断他；背包满了不算一次。
    claim = body(MASTERS, 'internal void ClaimDrawer(')
    require('privateconstintDrawerStock=6;' in code[MASTERS] and code[MASTERS].count('drawersTaken') == 3 and 'privateintdrawersTaken;' in code[MASTERS],
            '抽屉每趟六样，计数只跟着这一趟的楼走')
    require('boolstocked=drawersTaken<DrawerStock;if(stocked){if(!GrantDoseOrMeal(DrawerItems[kind],shotOwner))return;++drawersTaken;}drawer=copy;' in claim,
            '拿到手才计数，拿满以后不再发东西')
    require('cabinet.Cancel(this);' in claim and 'CombatLine(cabinet.Post,stocked?"B04.hurt":"B04.empty");' in claim and
            'Quests?.DrawerClaimed(drawer.Index,true);' in claim, '空抽屉照样打断他，也照样算委托')
    require('if(!ClearRafter(home,from,from)&&NearestGap(home,from,outgap))d.Duty.Go(gap,false);' in code[MASTERS],
            '梁上客被叫停在桌椅底下时要先挪出来')

    # MY-040：别层挪排时收回本层的起手和钳制。
    require('if(moving!=Current){if(Current==MyriadDeck.Tower)HoldShove();elseHoldTells();return;}' in code[POSTS], '别层挪排没有收回预警')
    hold = body(POSTS, 'private void HoldTells(')
    for part in ('UnbindPlayer();', 'd.Cancel(this);', 'CloseDrawerFront();', 'PauseLights();', 'PauseWhole();'):
        require(part in hold, '收预警漏了 '+part)
    require('keeper.Tell.Strike.Move==MyriadMove.FirstMallet)return;opening=false;keeper.Cancel(this);' in
            body(DRUM, 'private void HoldShove('), '掌鼓人的推排预警也要收，落槌照常')

    # MY-041：退回基地要说明缘故。
    require('lease.SetFailureNotice(MyriadLines.Text("M.fault"));Cancel();' in body(SESSION, 'private void Update('), '出错退回没有说明')
    failed = body(SESSION, 'private IEnumerator LoadGuarded(')
    require('report==null?MyriadLines.Text("M.unopened"):null' in failed and 'lease.SetFailureNotice(words);' in failed, '进楼没成没有说明')

    # MY-042：跨出去就算撤离，进屋先说一声。
    require('if(walkingOut!=room)Narrate("EX06.near");walkingOut=room;' in body(EXIT, 'private bool IntoSunlight('), '日头屋没有事先提醒')

    # MY-043：锁的归属、三更、倒下收对白、鼓令上限。
    require('WasMoving=Post.Actor.movementControl.MovementEnabled||hold?.TakeMotion(Post.Actor)==true;' in code[POSTS] and
            'elseif(!WasMoving||hold?.LeaveMotion(Post.Actor)!=true)' in code[POSTS], '搬屋和岗位共用一个行动开关，要交接')
    require('if(third&&!NightCharge(d,home,at,player))d.Cool=Time.time+.5f;' in code[CHIEFS], '三更冲不出去要接着打更')
    require('if(!Ready||houses==null){houses?.HangUp();return;}' in code[SESSION], '倒下以后要有人收对白')
    require('return"UI.limit";' in body(SERVICES, 'private string DrumBlock(') and 'service==10?DrumBlock()??"UI.full"' in code[RESIDENTS],
            '鼓令带满了要照实说')

    # 换位鼓：两头走不通就不换。
    require('elseif(!Linked(a,b))returnfalse;' in body(ACTIVE, 'internal static bool TrySwapTo('), '别的图里换位要先认路')
    return 'MY-032 至 MY-043 的过渡接线', []


if __name__ == '__main__':
    run('MyriadTransitionGuard', FILES, inspect, [
        (BEATS, '!shifting && !TowerMoving && Navigation.Ready', '!shifting && Navigation.Ready'),
        (CHAI, 't < 1 || !Settled', 't < 1 || !Navigation.Ready'),
        (PASSAGES, 'rewards.CourtyardTaken || !Settled', 'rewards.CourtyardTaken || !Navigation.Ready'),
        ('Myriad/MyriadBackRoom.cs', 'if (!Settled) return;', 'if (!Navigation.Ready) return;'),
        ('Myriad/MyriadVisitors.cs', '|| Traveling || !Settled) return;', '|| Traveling) return;'),
        (RECOVERY, 'else MyriadTenants.Current?.CatchCorpse(__0,__result.transform);', ''),
        (RECOVERY, 'Started=fall.Started', 'Started=Time.time'),
        (TENANTS, ' || g.Target.GetComponent<InteractablePickup>()', ''),
        (FALLS, 'if(!RopeExtract())', 'if(RopeExtract())'),
        (SESSION, ' houses?.HoldRope();', ''),
        (ANIM, ' && !leaving', ''),
        (EXIT, 'if (disposed || !Session.Ready) return;', 'if (!disposed) return;'),
        (BEATS, 'shifting && moving==Current; }', 'shifting; }'),
        (STORY, 'CanUseSite() && !FloorMoving', 'CanUseSite() && !shifting'),
        (STORY, '(FloorMoving || Traveling || InCloset)) reading', '(shifting || Traveling || InCloset)) reading'),
        (SERVICES, 'staying != null && FloorMoving', 'staying != null && shifting'),
        (RESIDENTS, '!Traveling && !FloorMoving &&', '!Traveling && !shifting &&'),
        (PAIRS, '|| FloorMoving || TokenBusy', '|| shifting || TokenBusy'),
        (RESIDENTS, 'hallBeats != rev && (', 'hallBeats != rev || ('),
        (RECOVERY, 'if(pair.Key)pair.Value();', ''),
        (FLOW, 'MyriadSession.WhenTombSettles(lootbox, delegate', 'Later(lootbox, delegate'),
        (LIFE, 'MyriadSession.RecoveryScope?.KeepWraith(wraith);', ''),
        (WORLD, 'TendWraiths();', ''),
        (RECOVERY, 'wraiths.Add(actor);', 'wraiths.Clear();wraiths.Add(actor);'),
        (PRESENT, 'mapData.SoulRooms = WraithRooms;', 'mapData.SoulRooms = 0;'),
        (RECOVERY, '(pass==0)!=latest', '(pass==0)==latest'),
        (RECOVERY, ' || houses.HasTomb(body)', ''),
        (RECOVERY, 'CreatingTomb(made);', 'null;'),
        (RECOVERY, 'ReferenceEquals(tombs[i].Value,newest)', 'true'),
        (RECOVERY, 'if(latest)primaryPlaced=true;', ''),
        (RECOVERY, 'room!=null && !TombSpace(body,target)', 'room!=null'),
        (FLOW, 'context.raidID != raidID.Value', 'false'),
        (LOOT, '!item.Inspected && medicine(item)', 'medicine(item)'),
        (PASSIVE, 'MyriadItemRuntime.TakeStride(main) || ', ''),
        (PASSIVE, 'striding = null;', ''),
        (DASH, 'MyriadItemRuntime.Stride(main);', ''),
        (SAIL, 'MyriadItemRuntime.Stride(player);', ''),
        (STAFF, 'MyriadItemRuntime.Stride(player);', ''),
        (MASTERS, 'ClearShadows(); AnswerFromInside(d,at,player,1.05f); return;', 'ClearShadows(); return;'),
        (CHIEFS, ' || StringsCut && (at-player).sqrMagnitude<MyriadSight.Torch*MyriadSight.Torch', ''),
        (CHIEFS, 'else if (StringsCut) AnswerFromInside(d,at,player,1.05f);', ''),
        (MASTERS, '!ClearRafter(home,from,from) && ', 'false && '),
        (MASTERS, 'DrawerStock=6;', 'DrawerStock=9999;'),
        (MASTERS, 'if (stocked)', 'if (true)'),
        (MASTERS, '++drawersTaken;', ''),
        (MASTERS, 'stocked ? "B04.hurt" : "B04.empty"', '"B04.hurt"'),
        (POSTS, 'if (Current==MyriadDeck.Tower) HoldShove();', 'if (Current==MyriadDeck.Tower) return;'),
        (POSTS, 'else HoldTells();', ''),
        (POSTS, 'PauseLights();', ''),
        (POSTS, 'PauseWhole();', ''),
        (DRUM, 'keeper.Tell.Strike.Move==MyriadMove.FirstMallet) return;', 'keeper.Tell.Strike.Move!=MyriadMove.FirstMallet) return;'),
        (SESSION, 'lease.SetFailureNotice(MyriadLines.Text("M.fault"));', ''),
        (SESSION, 'lease.SetFailureNotice(words); ', ''),
        (EXIT, 'if (walkingOut != room) Narrate("EX06.near");', ''),
        (POSTS, ' || hold?.TakeMotion(Post.Actor)==true', ''),
        (POSTS, 'hold?.LeaveMotion(Post.Actor)!=true', 'true'),
        (CHIEFS, 'd.Cool=Time.time+.5f;', 'return;'),
        (SESSION, 'houses?.HangUp(); ', ''),
        (SERVICES, 'return "UI.limit";', 'return "UI.full";'),
        (ACTIVE, 'else if (!Linked(a, b)) return false;', '')])
