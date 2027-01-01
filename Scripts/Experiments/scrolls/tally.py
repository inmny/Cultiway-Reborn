"""分开读离手、触身和伤损。没有实伤的法术保留其实际疗伤、修补、解咒与阵地变化。"""
from collections import Counter
import outcomes

def measure(row,version='post'):
    native=row.get('basis','').startswith('Cultiway.KnightTechnique.')
    marks=row.get('marks',[])
    tally=Counter()
    targets=set()
    for q in marks:
        event=q['action'].removeprefix('V4 ').split(' · ')[0]
        tally[event]+=1
        if event=='Actor'and q.get('target'):targets.add(q['target'])
        if event=='Damage' and q.get('hp',0)>0:tally['hurt']+=q['hp']
    if native:
        # 原生持械动作和后招可能报告同一伤势，不能把伤害回执再加到两侧气血差上。
        tally['grip']=sum(1 for e in row.get('actions',[])if e['kind']=='Released')
        tally['body']=row.get('contacts',0)
        tally['loss']=row.get('loss',0)
    chain=outcomes.events(row,version)
    tally['people']=len(targets)
    tally['state']=('后招已发'if chain[2] is not None else'已受理未发'if chain[1]is not None else'未接出')if chain else ''
    return tally

def caption(row,version='post'):
    if not row.get('ended')or row.get('gate')=='Unlearned':return ''
    q=measure(row,version)
    cues=[]
    if row.get('basis','').startswith('Cultiway.KnightTechnique.'):
        if q['body']:cues.append('兵器接触 '+str(q['body'])+' 次')
        if q['loss']>0:cues.append('对手净失血 '+str(q['loss']))
    else:
        if q['Released']>1:cues.append('离手 '+str(q['Released'])+' 次')
        if q['people']:cues.append('触身 '+str(q['people'])+' 人')
        if q['hurt']:cues.append('实伤 '+str(q['hurt']))
    for name,tag in [('Healed','疗伤'),('StatusCleared','解去状态'),('Intercepted','拦截'),
                     ('Repaired','修复'),('TileChanged','改地'),('Grown','催生'),('ResourceRestored','补入'),
                     ('ResourceDrained','取走'),('Pulled','牵动'),('StatusApplied','施加状态')]:
        if len(cues)>=4:break
        if q[name]:cues.append(tag+' '+str(q[name])+' 次')
    if q['state']and not row.get('follow'):cues.append(q['state'])
    return ' · '.join(cues)

def ledger(short=False):
    import reel,folio_book as book,findings,editions
    source=reel.collect()
    shelf,mentions=book.contents()
    altered=editions.issued()
    groups=Counter();seen=set();table=[]
    for k in list(reel.stage_of)+list(reel.p.shoot.schools):
        for f,_,_,title,mode,clips,level in [*reel.arranges(source,k),*editions.jobs(source,[k],altered)]:
            if mode!='words':continue
            first=clips[0][1]['id']
            item=shelf[mentions[first]]
            assert len(clips)==1+len(editions.choices(first)) and len({u[1]['id']for u in clips})==len(clips),first
            assert len({u[1]['tier']for u in clips})==1
            assert first not in seen
            seen.add(first)
            groups[item['group']]+=1
            for d,r,label,aside in clips:
                q=measure(r)
                native=r['basis'].startswith('Cultiway.KnightTechnique.')
                times=[m['t']for m in r['marks']if ' Released ·'in m['action']]
                if native:times=[m['t']for m in r.get('actions',[]) if m['kind']=='Released']+times
                table.append([book.schools[k],title,item['group'],level,label,
                    round(min(times),4)if times else '',q['grip'],q['Released'],q['body'],q['people'],q['Actor'],
                    q['hurt']if not native else '',q['loss']if native else '',q['Healed'],q['Intercepted'],
                    q['StatusApplied'],q['StatusCleared'],q['TileChanged'],q['state'],r['id'],d.name,str(f)])
    print(dict(groups),len(seen),'项',len(table),'格')
    if short:return
    assert len(seen)==1454 and len(table)==sum(1+len(editions.choices(x))for x in seen)
    findings.export('同境词条实际结果','门路 名称 分类 所在境界 出手方式 第一次离手秒 持械发力次数 法体离手次数 兵器碰触次数 法术触身人数 法术触身次数 法术实伤 持械对手净失血 实际治疗次数 拦截次数 施加状态次数 解除状态次数 改地次数 后招 施法编号 试场 影片',table)

if __name__=='__main__':
    import sys
    ledger('--brief'in sys.argv)
