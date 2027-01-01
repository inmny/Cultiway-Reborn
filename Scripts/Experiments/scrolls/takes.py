"""分卷实录。每次开新图，仅传授这次试招需要的谱。"""
import sys, json
from pathlib import Path
import reprise as p, appendix as a
schools=[
 'sabre mind mirage','spectre ossuary brood','hostility tempter weal','vow altar mandate astral',
 'reverie causes rebirth footpath balance','script landscape seal pulp','elixir healer sap',
 'smelt forge array doll loom','garden beasts hive tea kitchen wine','lots compass sky market convoy pledge',
 'talon fang plume hide tails antler','flood moonfox sunbird','elements evocation defence summoning',
 'necromancy alteration telepathy arcana','vitality company knpike knshield','knblade knaxe knmaul knbow']
assert set(' '.join(schools).split())==set(p.book)
# 前一件作品占据附近空地，旧病案也会改变可受诊者。逐次从原岸开演。
separate={'v4.paint_bridge','v4.in_picture','v4.finish_word','v4.erase_word','v4.diagnose'}
def separate_lesson(lesson,mode):
    return mode in ('ranks','words')and lesson in separate
def chunks(keys,modes):
    data=p.catalog()
    for mode in modes:
        for k in keys:
            if mode=='post':yield mode+'-'+k;continue
            v=data['volumes'][k];arms=k in p.arms.melee
            limit=4 if mode=='ranks' else 10
            if k in ['landscape','pledge','convoy','market','brood','ossuary','spectre','altar','array','doll']:limit=2 if mode=='ranks' else 4
            if p.book[k] in (11,12):limit=(2 if arms else 3)if mode=='ranks' else 7
            total=len(v['lessons'])+(len(v['forms'])if arms and mode=='ranks'else 0)
            for j in range(0,total,limit):
                group=list(range(j,min(j+limit,total)))
                if not arms:
                    for index in group.copy():
                        if not separate_lesson(v['lessons'][index],mode):continue
                        group.remove(index)
                        for suffix in (['t0','t1','t3','t4']if mode=='ranks'else['w0','w1']):
                            yield f'{mode}-{k}-{index}-{suffix}'
                if group:yield '-'.join([mode,k,*map(str,group)])
def archive(selection):
    if selection=='all':return list(p.book)
    extra={'17':list(p.reference()['volumes'])[:14]+['common'],'18':['loose']}
    return [k for n in selection.split(',')for k in (extra[n] if n in extra else schools[int(n)-1].split()if n.isdigit()else [n])]
def checklist(m):
    roster=p.catalog()
    for k in archive(m):
        if k in p.arms.melee:continue
        volume=roster['volumes'][k]
        unseen=[x for x in volume['lessons'] if not roster['originals'][x]['drawn']]
        print(k,len(volume['lessons']),len(volume['forms']),','.join(unseen))
if __name__=='__main__':
    if sys.argv[1]=='list':checklist(sys.argv[2])
    elif sys.argv[1]=='appendix':
        p.record.script=a.testbed
        for mode in sys.argv[2:]:p.run(a.batches(mode))
    else:p.run(chunks(archive(sys.argv[1]),sys.argv[2:] or ('post','words','ranks')))
