"""天地十四道、通用与散术。逐项核对新载入的主图、实授的境界和有效出手。"""
import json,sys
from collections import defaultdict,Counter
import appendix as a,gaps

p=a.p
db=a.banks()
reverse={i:(code,n) for code,g in db.items() for n,(k,i) in enumerate(g)if code!='rivers'}
def key(kind,code,j,t,w):
    return kind,code,j,t,tuple(w)
def load():
    fresh={}
    for d,r in gaps.clips():
        if gaps.alternate(d):continue
        if r.get('version')!=2 or not r.get('main') or r['tier']!=r['practiced'] or not gaps.passed(r):continue
        m,code=d.name.split('-')[:2]
        if code not in db:continue
        # 云发和天降从更高处显形。各境、新旧和同境三格要有同样的上沿。
        if code!='rivers' and p.high(r['basis']) and r['camera']+r['rise']<8.23:continue
        fresh[key(m,code,r['sample'],r['tier'],r.get('words',[]))]=(d,r)
    return fresh
def expected(kind,parts='tile,hand,supply,rivers'):
    for code in parts.split(','):
        if kind=='opening':
            if code!='rivers':continue
            for j in range(0,len(db[code]),4):
                yield key(kind,code,j,0,[]),db[code][j][0]
            continue
        if code=='rivers' and kind not in ('pre','post'):continue
        source=p.archive() if kind=='pre' else p.catalog()
        for j,(k,i) in enumerate(db[code]):
            if code=='rivers':
                yield key(kind,code,j,i,[]),k
            elif kind=='ranks':
                for t in (0,1,3,4):yield key(kind,code,j,t,[]),k
            elif kind=='words':
                for w in p.variants(source['originals'][i]):yield key(kind,code,j,2,w),k
            else:yield key(kind,code,j,2,[]),k
def batch(kind,verified,subset,parts,force=False):
    missing=defaultdict(lambda:defaultdict(list))
    counters=Counter()
    for issue,k in expected(kind,parts):
        mode,code,j,t,w=issue
        if subset!='all' and k not in subset.split(','):continue
        counters['全部']+=1
        if not force and issue in verified:
            counters['实录合格']+=1;continue
        missing[code][j].append(issue)
    print(kind, dict(counters))
    for code,picks in missing.items():
        many=[]
        for j,items in picks.items():
            _,_,_,t,w=items[0]
            if code=='tile' and kind in ('pre','post') and not force:
                # 地块操作失败后重开同样的试场，避免上一门留下的火、泥滩或护幕碰巧覆盖目标。
                yield f'{kind}-{code}-{j}'
            elif kind in ('ranks','words') and (len(items)==1 or code=='tile' and not force):
                # 遗留的火、冻面与护墙属于场地。补拍时让受影响的每个版本从同样的新图单独开始。
                for _,_,_,t,w in items:
                    if kind=='words':
                        available=p.variants(p.catalog()['originals'][db[code][j][1]])
                        s='w'+str(available.index(list(w)))
                    else:s='t'+str(t)
                    yield f'{kind}-{code}-{j}-{s}'
            else:many.append(j)
        count=1 if code!='tile' else {'ranks':3,'words':6}.get(kind,11)
        for i in range(0,len(many),count):
            yield '-'.join([kind,code,*map(str,many[i:i+count])])
def result(r):
    return {m['action'].split(' ·')[0].removeprefix('V4 ')for m in r['marks']}
def contacts():
    data=load()
    for (kind,code,j,t,w),(d,r)in data.items():
        if kind not in ('pre','post'):continue
        if kind=='pre' and code!='rivers':continue
        if not r.get('releasedControl',True):print('核对控制',r['basis'],d.name)
        outcomes=result(r)-{'Scale','Released','Travelled','Expired'}
        name=r.get('title')or p.catalog()['originals'][r['basis']]['title']
        print(kind,code,j,name,'/'.join(sorted(outcomes)),r['frameNo']-r['start'],r.get('loss',0))
def shields():
    selected={}
    for d,r in gaps.clips():
        if r.get('version')!=2 or r.get('basis') not in ('v4.clay_guard','v4.ricochet_needle','v4.sweep_ray') or not d.name.startswith(('verify-','post-')):continue
        selected[(d.name if d.name.startswith('verify-') else 'post',r['basis'])]=(d,r)
    passed_count=0
    for d,r in selected.values():
        damage=[m for m in r['marks']if m['action'].startswith('V4 Damage')]
        hit=[m for m in r['marks']if m['action'].startswith('V4 Reflected')]
        walls=[m for m in r['marks']if m['action'].startswith('V4 Obstacle')]
        if r['basis']=='v4.clay_guard':
            shattered='shatter'in d.name
            s=sorted(r['ward'],key=lambda v:v['after'])
            ground='Ground'in result(r)
            ok=len(s)==2 and ground!=shattered and s[1]['absorbed']==0 and s[1]['hp']>0 and s[0]['absorbed']>0 and (s[0]['hp']>0)==shattered
            print('陶盾', d.name, ground,s,ok)
        elif r['basis']=='v4.sweep_ray':
            good=[x['target']for x in damage]
            ok=r['frontSaved'] and good==r['wings'][1:][::-1] and len(walls)==1 and abs(walls[0]['point'][0]-68)<.08
            print('转辉',d.name,good,r['wings'],r['frontSaved'],[x['point']for x in walls],ok)
        else:
            ok=len(hit)==1 and abs(hit[0]['point'][0]-68)<.03 and len(damage)==1 and damage[0]['target']==r['subject']and damage[0]['point'][0]<67.3 and damage[0]['t']>=hit[0]['t']
            print('回针',d.name,[x['point']for x in hit],[x['point']for x in damage],ok)
        if ok and r.get('releasedControl') and gaps.passed(r):passed_count+=1
    assert passed_count==len(selected)and passed_count>=6,(passed_count,len(selected))
if __name__=='__main__':
    a.p.record.script=a.testbed
    if sys.argv[1]=='contacts':contacts()
    elif sys.argv[1]=='shields':shields()
    else:
        verified=load()
        modes=sys.argv[2].split(',')
        subset=sys.argv[3]if len(sys.argv)>3 else'all'
        parts=sys.argv[4]if len(sys.argv)>4 else'tile,hand,supply,rivers'
        for mode in modes:
            runs=list(batch(mode,verified,subset,parts,sys.argv[1]=='redo'))
            print(len(runs),'组',*runs[:8])
            if sys.argv[1]in('fix','redo'):p.run(runs)
