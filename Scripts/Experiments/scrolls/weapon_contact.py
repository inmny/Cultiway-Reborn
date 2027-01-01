"""从实拍中配对前招触身后有、无实伤的两次出手，保留没接到后招的实况。"""
import collections,json
import findings,reel,steel

def pairable(before,after,required=None):
    same=('id','tier','basis','follow','design','x','y','camera','rise','words','practiced','paid')
    return (all(before.get(k)==after.get(k)for k in same)
            and all(row.get('accepted')and row['ended']and row['contacts']==1
                    and len(row.get('concrete',[]))==1 and row['concrete'][0].get('DamagePending')
                    for row in (before,after))
            and before['loss']==0 and before.get('injuries')==[] and not before.get('marks')
            and after['loss']>0 and steel.continued(after) and len(after.get('payments',[]))==1
            and (required or json.loads(before['design']).get('trigger'))=='Damage')

def matched():
    # 晚些时候补录的全景可能已经换过镜位。只取同一镜位的成对片段。
    prior=collections.defaultdict(list)
    pairs={}
    for f in sorted(reel.p.out.glob('lesson-*/proof.json'),key=lambda f:f.stat().st_mtime):
        for row in json.loads(f.read_text()):
            if not row.get('concrete')or not row.get('follow')or row['choice']<0:continue
            name=(row['school'],str(row['formIndex'])+'w'+str(row['choice']))
            if row['loss']==0:
                prior[name].append((f.parent,row))
                continue
            d,after=f.parent,row
            source=next(((q,r)for q,r in reversed(prior[name])if pairable(r,after)),None)
            if not source:continue
            hit=after['concrete'][0]
            pay=after['payments'][0]
            touch=next(a for a in after['actions']if a['kind']=='Contact')
            assert pay['CastId']==touch['CastId']and pay['TargetId']==hit['TargetId']
            assert pay['SettledCount']==1 and abs(pay['contact']-hit['t'])<.0001
            assert hit['TargetHealthBefore']-pay['TargetHealthAfter']==pay['HealthLost']>0
            pairs[name]=(source,(d,after))
    return pairs

def basis():
    """另找同一版本的原定接法，比较已结算为零和正常扣血的实战。"""
    import film
    registered={v['key']:v['when'] for t in reel.p.archive()['volumes'].values()for v in t.get('joins',[])}
    after=reel.collect()['pre']
    seen=set()
    for f in sorted(reel.p.out.glob('pre-*/proof.json'),key=lambda f:f.stat().st_mtime,reverse=True):
        for r in json.loads(f.read_text()):
            key=r['id']
            if key in seen or registered.get(key)!='Damage' or key not in after:continue
            d,other=after[key]
            if not pairable(r,other,registered[key]):continue
            if not film.available(f.parent,r['start'],r['frameNo']):continue
            if not all(len(a.get('payments',[]))==1 for a in (r,other)):continue
            amounts=[]
            for a in (r,other):
                b=a['payments'][0];c=a['concrete'][0]
                assert b['CastId']==next(item['CastId']for item in a['actions']if item['kind']=='Contact')
                assert b['TargetId']==c['TargetId'] and abs(b['contact']-c['t'])<.0001
                assert b['SettledCount']==1 and b['TargetHealthAfter']==c['TargetHealthBefore']-b['HealthLost']
                assert a['attackPower']==a['targetPower']
                amounts.append(b['HealthLost'])
                a['extraEvents']=[[c['t'],'前招触身'],[b['t'],'实伤 '+str(b['HealthLost'])]]
            assert amounts[0]==0<amounts[1]
            seen.add(key)
            yield ((f.parent,r,'触身 · 未扣血','没有接出后招'),
                   (d,other,'前招实伤 '+str(amounts[1]),'接招后共伤 '+str(other['loss'])))

def render():
    groups=collections.defaultdict(list)
    ledger=[]
    for (school,key),(first,last) in sorted(matched().items()):
        left=first[1];right=last[1]
        words=reel.word(left['words'])
        hit=right['payments'][0]['HealthLost']
        for d,r in (first,last):
            r['extraEvents']=[[r['concrete'][0]['t'],'前招触身']]
            if r is right:
                r['extraEvents'].append([r['payments'][0]['t'],f'前招实伤 {hit}'])
            label='前招 0 · 未接'if r is left else f'前招 {hit} · 接招后共伤 {r["loss"]}'
            groups[school,r['formIndex']].append((d,r,words,label))
            ledger.append((r['title'],words,d.name,r['start'],r['id'],r['tier']+1,r['paid'],round(r['concrete'][0]['t'],4),
                round(r['payments'][0]['t'],4)if r is right else '未记录', hit if r is right else '未见扣血',
                r['loss'],'接出'if steel.continued(r)else '未接'))
    assert groups,'原片中没有两次同机位、同词条、同技法的完整实拍'
    for (k,i),series in groups.items():
        first=series[0][1]
        name='touch_'+k+'_'+str(i)
        print(name,reel.compose(reel.meta('obstacles',name,'field',19),'obstacles','触身与接招',
              first['title'],'field',series,reel.level_names(k)[first['tier']]))
    for series in basis():
        d,r,*_=series[0]
        k=r['school']
        name='witness_'+k+'_'+str(r['sample'])
        print(name,reel.compose(reel.meta('obstacles',name,'field',19),'obstacles','旧版 · 原定接法',
                      r['title']+' · 实伤','field',series,reel.level_names(k)[r['tier']]))
        for d,r,*_ in series:
            bill=r['payments'][0]
            ledger.append((r['title'],'旧版原定接法',d.name,r['start'],r['id'],r['tier']+1,r['paid'],round(bill['contact'],4),
                           round(bill['t'],4),bill['HealthLost'],r['loss'],'接出'if steel.continued(r)else '未接'))
    findings.export('前招触身与接招','技法 词条 试场 起帧 登记号 阶次 支出 触身时刻 结算时刻 前招实伤 全程扣血 后招',ledger)

if __name__=='__main__':render()
