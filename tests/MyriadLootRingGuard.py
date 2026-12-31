"""验证万间的三圈、固定鼓令、大奖闩锁和真实装填接线。概率与数量另由 MyriadRules 验证。"""
import re
from cs_source_util import clean_source
from ArchitectureStructureGuard import extract_method_body
from myriad_audit import require, run

RULES='Myriad/MyriadLootRules.cs'
FILL='Myriad/MyriadLoot.cs'
SESSION='Myriad/MyriadSession.cs'
WORLD='Myriad/MyriadWorld.cs'
FILES=[RULES,FILL,SESSION,WORLD]


def inspect(files):
    def compact(name):
        return re.sub(r'\s+','',clean_source(files[name]))
    rules=compact(RULES)
    for fragment in [
        'usingRing=BossRush.MoonwatchLootRules;', 'MaxValue=100000,Total=240;',
        'price>=0&&price<=MaxValue;', 'slot==0&&Prize?MoonwatchRules.Red(roll):Ring.Grade(RingId,roll)',
        'Ring.MinCount(Ring.Box.Field,RingId)', 'Ring.MaxCount(Ring.Box.Field,RingId)+1',
        'if(!Visible||Opened)returnfalse;Opened=true;', 'MyriadRules.FixedBoxTokens(beat)',
         'if(gearStopped)Prize=(MyriadPrize)rng.Next(courtyardUnlocked?3:2)',
        'gearStopped=!states.Current(MyriadSite.Gear).Baseline;',
        'if(latch==MyriadLatch.Gear&&!gearStopped)returnfalse;', '!prizeGiven&&', 'prizeGiven|=award;',
        'deck==MyriadDeck.Eaves?40:deck==MyriadDeck.Gallery?130:deck==MyriadDeck.Well?60:10;',
        'if(Boxes.Count-before!=expected', 'Add(ring,MyriadLatch.Sun);']:
        require(fragment in rules,'规则失配 '+fragment)
    require('newMyriadLoot(seed,story.Seams==15,beat,states);' in compact(WORLD),'发奖必须读取本趟房态')
    code=compact(FILL)
    require('newMyriadLootRules(seed,courtyardUnlocked,beat,states);' in code and
            'plan.Stock(box,roll)' in code,'库存必须使用本趟房态')
    for fragment in ['MyriadLootRules.Allowed(','.Quality(','.TryOpen()', 'SkyIslandRewardCrate.AddOfficialStack(',
                     'InteractableLootbox.OnStartLoot+=OnStartLoot;', 'InteractableLootbox.OnStartLoot-=OnStartLoot;',
                     'Health.OnDead+=OnDead;', 'Health.OnDead-=OnDead;', 'view.Close();',
                     'if(!s.Box.Visible&&s.Loot)CloseView(s.Loot);']:
        require(fragment in code,'装填或关箱缺失 '+fragment)
    release=code.split('publicvoidDispose()',1)[1]
    require(0<=release.find('CloseView();')<release.find('Destroy(s.Loot.gameObject);'),'关箱必须早于销毁')
    session=compact(SESSION)
    for method,end in (('internalvoidReturn(','true'),('internalvoidCancel(','false')):
        leave=extract_method_body(session,method)
        require(0<=leave.find('houses?.Loot.CloseView();')<leave.find('lease.ReturnToBase('+end+');'),'返回基地前关箱 '+end)
    return '40 / 130 / 60 / 10 箱，三圈复用望月川，单价上限 100000，关箱早于拆屋',[]


if __name__=='__main__':
    run('MyriadLootRingGuard',FILES,inspect,[(RULES,'MaxValue = 100000','MaxValue = 100001'),
        (RULES,'Ring.Grade(RingId,roll)','Ring.Grade(2,roll)'),(RULES,'courtyardUnlocked ? 3 : 2','3'),
        (WORLD,'story.Seams==15,beat,states','story.Seams==15,beat,default'),
        (RULES,'!states.Current(MyriadSite.Gear)','states.Current(MyriadSite.Gear)'),
        (FILL,'plan.Stock(box,roll)','box.Count(roll)'),(RULES,'!Visible || Opened','!Visible'),(RULES,'!prizeGiven &&','true &&'),
        (FILL,'view.Close();','view.Open(null);'), (SESSION,'houses?.Loot.CloseView();','')])
