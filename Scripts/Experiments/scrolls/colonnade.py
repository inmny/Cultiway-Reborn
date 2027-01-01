"""让真实的敌方屏障截断阵位。收集图中每个仍在场的编号与运行中每个法体核对。"""
import json,sys
import stage,findings as f,side_by_side,reel
p=f.p
courts={'portico':('summoning',16,'九道环廊'),'gates':('summoning',17,'万界之门'),
        'bridge':('arcana',14,'七桥连城'),'city':('arcana',16,'浮空魔法城')}
# 试场只标出要看的卷和成品。术名、座次来自本次真实登记。
for k,step in dict(mind=1,healer=1,market=1,weal=3,doll=1,brood=3,mirage=1,rebirth=3,altar=3).items():
    v=p.catalog()['volumes'][k]
    courts[k]=(k,len(v['lessons'])+step,v['forms'][step]['title'])
def script(tag):
    name,k,number=tag.split('-')
    base,sample,title=courts[k]
    task=stage.bank(p.capture(f'post-{base}-{sample}'))
    case=int(number)
    src=(p.here/'colonnade.inc').read_text()
    position={0:(.37,0.),1:(.49,3.11),2:(.18,.27),3:(-.91,1.93),4:(-.64,-2.47),5:(1.72,-1.24),
              6:(2.27,5.02),7:(2.27,4.61),8:(1.19,5.37),9:(1.19,5.05),10:(.48,5.75),
              11:(.48,5.32),12:(-1.41,6.04),13:(.63,5.47)}[case]
    src=src.replace('__GAP__',str(position[1])+'f').replace('__SIDE__',str(position[0])+'f').replace('__FENCE__',str(case!=0).lower())
    target='int start=frameNo,health=b.getHealth()'
    assert target in task
    return task.replace(target,src+'\n  '+target).replace(
        '||!(bool)Read(spell,"Ended"))&&frames++','||!(bool)Read(spell,"Ended")||cover!=null&&!(bool)Read(cover,"Ended"))&&frames++').replace(
        '    if(capture&&map.getCurWorldTime()-began>=','    if(!(bool)Read(spell,"Ended"))Observe(spell,map.getCurWorldTime()-began);\n    if(capture&&map.getCurWorldTime()-began>=').replace(
        'var row=new{','var held=cover?.Facts.Where(e=>e.Phase.Contains("Intercepted")).Select(e=>new{t=e.WorldTime-began,loss=e.Strength}).ToArray();\n   var row=new{aid="v4.spirit_screen",held,watching,failures,screen=fence,where=new[]{boundary.x-center.x,boundary.y-center.y},')
def series(k):
    for n in range(3):yield f'court-{k}-{n}'
def picks(tags):
    for k in (tags or courts):
        if '-'in k:yield k
        else:yield from series(k)
def body(k,number):
    return side_by_side.read(f'court-{k}-{number}')
def assess(d,r):
    def markers(word):return [x for x in r['marks']if x['action'].startswith('V4 '+word+' ·')]
    hits=sum(v.get('hp',0)for v in markers('Damage'))
    length=r['watching'][0]['length']
    blocked=[int(v['action'].split(' · ')[1]) for v in markers('Blocked') if int(v['action'].split(' · ')[1])<length]
    gaps=sum(row['live']not in (0,(1<<length)-1) and row['issued'] for row in r['watching'])>0
    print(d.name,length,'挡',blocked,'屏障受力',len(r.get('held')or []),'损血',hits,'出现空缺',gaps,'时刻不符',len(r['failures']),r['failures'][:1])
    return hits,blocked,gaps
edges=(6,7,8,9,10,11,12,13)
def across(k,take=False,refresh=False):
    # 让同一段屏的末端掠过侧锋，保留无屏、正面与每个试过的角度。
    best=None
    for i in (1,*edges):
        if (refresh and i in edges) or not (p.out/f'court-{k}-{i}'/'proof.json').exists():
            if not take:continue
            p.run([f'court-{k}-{i}'])
        d,r=body(k,i)
        assert not r['failures']
        hits,blocked,gap=assess(d,r)
        n=len(set(blocked))
        if 0<n<r['watching'][0]['length']:
            if not best:best=(d,r)
            if hits:return d,r
    return best or body(k,1)
def display(keys,render=False):
    table=[]
    for k in keys or courts:
        if '-'in k:
            assess(*side_by_side.read(k));continue
        clips=[];rows=[]
        for i,label in enumerate(['无屏','偏置灵屏','正面架屏']):
            d,r=across(k)if i==1 else body(k,i);rows.append(r)
            hits,blocked,gaps=assess(d,r)
            if render:
                assert not r['failures'] and r['screen']==bool(i)
                assert len(r['held']or[])>=len(blocked)
                for row in r['watching']:
                    def present(key):return ' / '.join(str(j+1) for j in range(row['length'])if row[key]&(1<<j))
                    table.append([courts[k][2],label,round(row['t'],4),row['length'],present('actual'),present('live'),present('issued'),present('sent'),*r['where'],d.name])
            clips.append((d,r,label,f'拦下 {len(blocked)} 份 · 总实伤 {hits}'))
        if render:
            assert not rows[0]['held']and any(r['held'] for r in rows[1:])
            assert len(set((tuple(r['setup']),r['id'],r['paid'],r['tier'])for r in rows))==1
            side_by_side.comparison('court_'+k,courts[k][2]+' · 屏前缺位','同境 · 同阵 · 同一来敌','obstacles',clips)
    if render and not keys:f.export('合相与在场阵位','成品 条件 秒 编队总数 仍在场 涂画在场 已离手 涂画已离手 屏横坐标 屏纵坐标 试场',table)
if __name__=='__main__':
    action,*names=sys.argv[1:]
    if action=='take':
        p.record.script=script;p.run(picks(names))
    elif action in ('edge','refresh'):
        p.record.script=script
        for k in names or courts:across(k,True,action=='refresh')
    else:display(names,action=='render')
