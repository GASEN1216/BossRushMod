"""万间的结局落账、眉梢影子和攻击地印。只钉接线，画面好不好看仍要进隔离游戏里看。"""
import re
from cs_source_util import clean_source
from myriad_audit import require, run

BRANCHES='Myriad/MyriadWorld.Branches.cs'
ITEMS='Myriad/MyriadWorld.Items.cs'
ENTRY='Myriad/MyriadEntry.cs'
SAVE='Myriad/MyriadPersistence.cs'
BGM='Audio/BossBgmCoordinator.cs'
SCARE='Myriad/MyriadPeripheralScare.cs'
DARK='Myriad/MyriadDarkness.cs'
NIGHT='Myriad/MyriadWorld.Darkness.cs'
FX='Myriad/MyriadEffects.cs'
FIGHT='Myriad/MyriadEffects.Combat.cs'
RULES='Myriad/MyriadAttackRules.cs'
POSTS='Myriad/MyriadPosts.cs'
CHIEFS='Myriad/MyriadChiefs.cs'
DRUM='Myriad/MyriadDrummer.cs'
WHOLE='Myriad/MyriadWorld.WholeStage.cs'
DOLL='Integration/Myriad/MyriadPaperDouble.cs'
WORN='Integration/Myriad/MyriadPassiveGear.cs'
HELD='Integration/Myriad/MyriadActiveGear.cs'
SHOTS='Integration/Myriad/MyriadShots.cs'
SIGHT='Myriad/MyriadSight.cs'
WORLD='Myriad/MyriadWorld.cs'
ROSTER='Myriad/MyriadRoster.cs'
PAPER='Myriad/MyriadPaper.cs'
ECHO='Myriad/MyriadEcho.cs'
FILES=[BRANCHES,ITEMS,ENTRY,SAVE,BGM,SCARE,DARK,NIGHT,FX,FIGHT,RULES,POSTS,CHIEFS,DRUM,WHOLE,DOLL,WORN,HELD,SHOTS,SIGHT,WORLD,ROSTER,PAPER,ECHO]


def inspect(files):
    code={k:re.sub(r'\s+','',clean_source(v)) for k,v in files.items()}
    require('MyriadHonors.Award("room_for_everyone");}' in code[BRANCHES] and
            'room_for_everyone' not in code[ITEMS],'三种结局都要给「一人一间」')
    require('AdoptEnding(1);' in code[ITEMS] and 'AdoptEnding(2);' in code[BRANCHES] and
            'AdoptEnding(4);' in code[BRANCHES],'三条路都从同一处落账')
    require('MyriadRules.Jukebox(file,story.EndingMask!=0,' in code[BGM],'点唱机不能只认挂牌结局')
    require('"S.again"' in code[ITEMS],'屋子自己转进日头时要告诉玩家得亲手推一回')
    require(code[ENTRY].count('boolcrowned=data.EndingMask==7&&!data.AllHeard;')==2 and
            '(EndingMask==7&&!AllHeard)' in code[SAVE],'三种结局走齐后，黄先生要在门口等着把话说完')
    require('SetActive(ending==4)' in code[ENTRY],'红灯笼只在白灯笼结局后挂出来')

    scare=code[SCARE]
    require('privatevoidPrepare(introws)' in scare and 'Prepare(Rows);' in scare,'影子的图要提前分帧画好')
    require('span=lingering?.34f:.55f;' in scare and 'exit>(level?.7f:.45f)&&!lingering' in scare,'站着甩准星时背侧的影子要自己收掉')
    require('internalvoidPreheat()' in code[DARK] and 'n.Screen.Preheat();' in code[NIGHT],'孤灯黑屏的暗角要在进图时画好')

    fx=code[FX]
    require('if(watching==on)return;watching=on;' in fx and 'beginCameraRendering+=FaceCamera;' in fx and
            'beginCameraRendering-=FaceCamera;' in fx and 'if(!any)Watch(false);' in fx,'镜头回调必须成对，没有光缝就退掉')
    dispose=fx[fx.index('publicvoidDispose()'):] if 'publicvoidDispose()' in fx else ''
    require('Watch(false);' in dispose,'离场时要退掉镜头回调')
    require('BestiaryFxAtlas.VisibleRadius(Tex.BrushRing)*BestiaryAbilityFx.FlatFix' in code[FIGHT],
            '平躺的圆印要补回 Unity 少画的那一截')
    require('newVector3(spread,1f,spread)' in code[FIGHT],'掌印只往四周摊开，不能缩进地板')

    require('internalMyriadStrikeUntil(floatreach)' in code[RULES] and 'returnstrike.Until(far);' in code[POSTS],'墙后的那截要去掉')
    require('if(strike.Move==MyriadMove.Needles)strike=Fit(strike,frame.Position);' in code[CHIEFS],'针雨不能画到墙后面')
    require('guestShot=Fit(guestShot,guestRoom.Position);' in code[DRUM],'门炮不能画到墙后面')
    require('returnwho&&who.characterModel&&!who.characterModel.Hidden;' in code[POSTS],'雾里的人不能靠木屑漏位置')

    # 主角一瞬移，挂在他身上的协程全停。四面循环里随时在瞬移。
    for file in (WORN,HELD,SHOTS):
        require(not re.search(r'(?:who|player|Main)\.StartCoroutine\(',code[file]),'装备的延时动作不能挂在主角身上')
    require('Later(ReleaseStun(' in code[HELD],'定音槌的眩晕解除要由独立的钟来等')
    require('MyriadPaperDouble.Raise(who,MyriadGearRules.DecoyTime,Quiet(),false)' in code[WORN],
            '走马灯的纸人不扑到镜头上，勾了减轻晕动时要安静')
    require(all('MyriadPaperDouble.Draw(2)' in code[k] for k in (WORN,NIGHT)),'纸人的脸要分帧描，不能在翻滚那一刻现画')
    night=code[NIGHT]
    approach=night[night.index('privatevoidApproach('):night.index('privatevoidKeepDoll(')]
    require('if(near&&!blocked)Approach(n,now);' in code[NIGHT],
            '首次凑近的记忆不能依赖声道是否空闲')
    cast=code[PAPER].split('privatevoidCast(',1)[-1].split('privatevoidReceive(',1)[0]
    require('r.TryGetComponent<VLB.BeamGeometryAbstractBase>' in cast and
            'r.TryGetComponent<SodaPointLight>' in cast and 'Draw(r,m.sharedMesh,material)' in cast,
            '纸窗应投出实体，体积光锥和点光范围网格会涂满整个影格')
    require(approach.index('if(Story.PaperMet==0)')<approach.index('MyriadPaperDouble.Raise('),'头一回凑近只散掉，不扑脸')
    for term in ('Reduced','NearDrum(8f)','now<lastCombat+8f','who.IsInAdsInput','who.CurrentAction.Running','!MyriadView.InFrame('):
        require(term in approach,'假你扑脸前少查了一项：'+term)
    require('MarkPaper(2)' in night and 'EndNight(n,p,true);sounds.Whisper("D16"' in night,'纸人烧完，灯要当场复明并记下见过')
    require('leap=jump&&!gentle;' in code[DOLL] and 'MyriadView.InFrame(eye,head)' in code[DOLL],'减轻晕动或没看着它时不扑脸')
    # 第一人称镜头平视，按俯视算的几处都要另走一支。
    for file,term in ((DARK,'if(MyriadView.EyeLevel(cam)&&'),(SCARE,'if(MyriadView.EyeLevel(camera))'),
                      (WHOLE,'!camera||MyriadView.EyeLevel(camera)'),(CHIEFS,'MyriadView.ToFrame(camera,muzzle)'),
                      (SHOTS,'MyriadView.FromFrame(camera,x,y,now.y,outat)')):
        require(term in code[file],'第一人称下会失灵：'+file)
    require('floatangle=level?Vector3.Angle(Ground(aim-p),Ground(at-p)):' in scare,'平视时夹角要在地面上量，不然门边的脸永远不出')
    # 第一人称会关掉主角自己的渲染器。抄不到身子只能不演，不能报错退掉整趟出击。
    echo=code[ECHO]
    require('!renderer.enabled&&!unseen' in echo and 'if(count==0)returnfalse;' in echo,'第一人称下替身要照着关掉的身子抄，抄不到就不演')
    require('BossSignatureFx.IsBody(source,unseen)' in code[DOLL],'第一人称下纸人也要有身子')
    require('try{TickNight(p);}catch(Exceptione){HushNight(e);}' in code[WORLD] and '!hushed' in night,'吓人的戏出错只停它自己')

    # 楼里很黑：身边 4 米，手电 14 米，敌人一个样，头目来了灯亮。owner 2026-12-29 定。
    sight=code[SIGHT]
    require('Ring=4f,Torch=14f,Goggles=20f,TorchAngle=70f;' in sight,'视野是 owner 定的：身边 4 米，手电 14 米')
    dim=sight[sight.index('internalvoidDim('):sight.index('internalfloatGlimpse(')]
    require('far=Mathf.Min(far,beam?Torch:Ring);' in dim and 'angle=beam?TorchAngle:360;' in dim and
            'floatfar=eyes.Far,angle=eyes.Angle;' in dim,'敌人和玩家看得一样远，灯亮了要还回去')
    require('Mathf.Min(far,Torch)' in sight and 'world.Sight.Glimpse(post.AI)' in code[PAPER],'隔着窗纸开枪不能打到手电照不到的地方')
    tick=sight[sight.index('privatevoidTickSight('):sight.index('privatestaticboolNear(')]
    chief=sight[sight.index('privateboolChiefHere('):sight.index('privatevoidDisposeSight(')]
    require('if(ChiefHere(p))brightUntil=now+5;' in tick and
            'boollit=vista||now<brightUntil||TellingEnding||mercyPending||mercyTalking||HoldingKeeper||doorQuiet!=null||stageQuiet!=null;' in tick and
            'Sight.Tick(who,lit,snuffed);' in tick,
            'MyriadSight.cs 头目离开后留灯五秒，保留收手和结局照明，不能从撬缝起整趟常亮')
    require('if(Current==FightDeck&&!Traveling&&!InCloset){varrival=WholeShadow(false);if(rival&&Near(rival,p,23))returntrue;}' in chief,
            'MyriadSight.cs 完整你须在实际战层、活着出场并靠近时才亮灯')
    require('vistaArm||First&&!vistaPlayed' in sight,'头一回进楼要先让人看清檐景')
    require(sight.count('RemoveFromTarget()')==1 and 'DisposeSight();' in code[WORLD],'离场时视野加成要从主角身上摘掉')
    require('MyriadSight.Equip(actor,slot);' in code[ROSTER],'持枪的守楼人里要有带手电的')
    door=code[ENTRY]
    door=door[door.index('classMyriadDoorInteractable'):]
    require('Load().Arrived' in door and 'BossRushConfirmDialog.' in door and '"M.scare_body"' in door and 'ChooseTier' in door,
            '头一回进万间要先问一声，说清楚有扑脸和闪灯')
    return '结局、影子、纸人、第一人称、小光圈与地印接线',[]


if __name__=='__main__':
    run('MyriadPresentationGuard',FILES,inspect,[
        (BRANCHES,'MyriadHonors.Award("room_for_everyone");',''),
        (BGM,'story.EndingMask != 0','story.Rested'),
        (ENTRY,'data.EndingMask == 7 && !data.AllHeard','false'),
        (ENTRY,'SetActive(ending == 4)','SetActive(ending != 0)'),
        (SCARE,'span=lingering ? .34f : .55f;','span=.55f;'),
        (NIGHT,'n.Screen.Preheat();',''),
        (FX,'beginCameraRendering -= FaceCamera;','beginCameraRendering += FaceCamera;'),
        (FX,'if (!any) Watch(false);',''),
        (FIGHT,' * BestiaryAbilityFx.FlatFix',''),
        (FIGHT,'new Vector3(spread, 1f, spread)','Vector3.one * spread'),
        (POSTS,'return strike.Until(far);','return strike;'),
        (CHIEFS,'strike=Fit(strike,frame.Position);','strike=strike.Until(99);'),
        (DRUM,'guestShot=Fit(guestShot,guestRoom.Position);',''),
        (POSTS,'!who.characterModel.Hidden','true'),
        (HELD,'Later(ReleaseStun(','who.StartCoroutine(ReleaseStun('),
        (WORN,'MyriadGearRules.DecoyTime, Quiet(), false)','MyriadGearRules.DecoyTime, false, true)'),
        (WORN,'MyriadPaperDouble.Draw(2)','MyriadPaperDouble.Draw(9999)'),
        (PAPER,'r.TryGetComponent<SodaPointLight>(out _)','false'),
        (NIGHT,'near && !blocked','near && heard && !blocked'),
        (NIGHT,'now < lastCombat+8f || ',''),
        (NIGHT,'!MyriadView.InFrame(cam, n.EchoAt + Vector3.up*.8f) ||',''),
        (NIGHT,'if (Story.PaperMet == 0)','if (Story.PaperMet == 9)'),
        (DOLL,'leap = jump && !gentle;','leap = jump;'),
        (DARK,'if (MyriadView.EyeLevel(cam) && cam.pixelWidth > 0)','if (false)'),
        (WHOLE,'!camera || MyriadView.EyeLevel(camera)','!camera'),
        (SCARE,'float angle = level ?','float angle = false ?'),
        (ECHO,'if (count == 0) return false;','if (count == 0) throw new Exception();'),
        (ECHO,'&& !unseen',''),
        (DOLL,'IsBody(source, unseen)','IsBody(source)'),
        (WORLD,'try { TickNight(p); }','TickNight(p); try { }'),
        (SIGHT,'Ring = 4f','Ring = 9f'),
        (SIGHT,'Torch = 14f','Torch = 40f'),
        (SIGHT,'far = Mathf.Min(far, beam ? Torch : Ring);',''),
        (SIGHT,'if (ChiefHere(p)) brightUntil = now + 5;',''),
        (SIGHT,'TellingEnding || mercyPending || mercyTalking ||','BranchCinematic ||'),
        (SIGHT,'Current == FightDeck && !Traveling && !InCloset','!Traveling && !InCloset'),
        (SIGHT,'Near(rival, p, 23)','Near(rival, p, 230)'),
        (SIGHT,'.RemoveFromTarget()','.ToString()'),
        (WORLD,'DisposeSight();',''),
        (PAPER,'world.Sight.Glimpse(post.AI)','post.AI.sightDistance'),
        (ROSTER,'MyriadSight.Equip(actor,slot);',''),
        (ENTRY,'"M.scare_body"','"M.scare_title"'),
    ])
