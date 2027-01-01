"""六类兵器逐招用原站位试演。持械招和手势法均从正式主动能力入口受理。"""
import re,json
from pathlib import Path
from books import books
here=Path(__file__).resolve().parent
melee=books[12].split()[:6]
stance=['sword','spear','shield','axe','hammer','bow']
first='Cultiway.KnightTechnique.'
# 同级的变式始终用同一招起手，真实触点转交不同方向的后招。
lead=['CommittedStrike','ArmorPiercingThrust','ShieldButt','AxeReturn','HammerCrush','BowQuick']
# 兵器以实际开放等级选教学动作，不强行让低阶学会高阶绝招。
pageant=[
 'SwordGapThrust CommittedStrike v4.edge_light SwordSideRiposte SwordLowCheck SwordTurnCut @0 SwordCrosscut LegendaryFlurry @2',
 'ArmorPiercingThrust v4.lance_point ArmorPiercingThrust* SpearSweep SpearTrip @0 @1 SpearBreach SpearBlossom @2',
 'ShieldButt v4.rebound ShieldLean ShieldRiposte @0 ShieldCast @1 ShieldSweep ShieldAdvance @2',
 'AxeReturn AxeChase AxeCast AxeHook AxeRise @0 @1 AxeThreeSteps AxeWhirl @2',
 'HammerShove HammerChase v4.bell_shock HammerCrush HammerSweep @0 @1 HammerQuake HammerDouble @2',
 'BowQuick v4.wing_arrow BowQuick* BowSide BowCharged @0 BowThree BowPierce BowVolley @2']
def measure():
    reference=(here.parents[1]/'ActorActionTests/record_held_catalog.script').read_text()
    result={}
    for name,x,y,kind in re.findall(r'\("(\w+)", "[^"]+", ([-.\d]+)f, ([-.\d]+)f, [.\d]+f, "(\w+)"\)',reference):
        result.setdefault(name,(float(x),float(y),kind))
    result.update(BowRetreat=(3.1,0,'aim'),ArmorPiercingThrust=(1.94,-.06,'hit'),HammerCrush=(1.2,0,'crushhammer'),AxeCast=(3.43,0,'toss'),ShieldButt=(.83,0,'hit'),ShieldCast=(3.19,0,'toss'),ShieldLean=(.88,0,'lean'),
      GuardStance=(1.35,0,'guard'),GuardianBulwark=(1.8,0,'guard'),Repulse=(1.54,0,'hit'))
    return result

def index(output):
    read=lambda k:json.loads((output/k).read_text())
    native=read('steel/forms.json')
    learned=read('knaves/paths.json')
    catalog=read('catalog/all.json')
    for i,arm in enumerate(stance):
        contacts=learned[arm]['prepared']
        raw=native[arm]
        # 同一门守护者招式只在一套兵器里计数，另一套保留共用入口。
        base=[first+a['code'] for a in raw if not(i==3 and a['code'] in ('GuardStance','Repulse','GuardianBulwark'))]
        for r in raw:catalog['originals'][first+r['code']]=dict(title=r['name'],note=r['description'],traits=[])
        stages=[a['link'] for a in contacts]
        grade=[dict(title=a['link'],level=9 if j==2 else a['rank'],extra=j<2)for j,a in enumerate(contacts)]
        catalog['volumes'][melee[i]]=dict(lessons=base+[a['second']for a in contacts],keys=pageant[i].split(),forms=grade,
                joins=contacts,native=raw)
    return catalog

def tapes(tag,output):
    _,mode,path,*fields=tag.split('-')
    i=melee.index(path)
    arm=stance[i]
    catalog=index(output)
    book=catalog['volumes'][path]
    contacts=book['joins']
    raw={a['code']:a for a in book['native']}
    setup=measure()
    if mode=='basis':
        picks=[(x,9,x) for x in book['lessons']]
    elif mode=='forms':picks=[('form'+str(j),9,'@'+str(j))for j in range(2)]
    elif mode=='mix':picks=[('mix'+str(j),9,lead[i])for j in range(6)]
    elif mode in ('tier','upper'):
        picks=[('tier',j,name)for j,name in enumerate(book['keys']) if (j<5)==(mode=='tier')]
    else:raise ValueError(mode)
    input=[]
    for n,(slot,tier,value) in enumerate(picks):
        if fields and str(n) not in fields:continue
        vary=int(slot[3:]) if slot.startswith('mix')else 1 if value.endswith('*') else 0
        title=''
        if value.startswith('@'):
            spec=contacts[int(value[1])]
            native=spec['first'][len(first):]
            key=spec['key'];title=spec['link']
        elif value.startswith('v4.'):
            native=''
            key=value
        else:
            native=value.replace(first,'').rstrip('*');key=first+native
        basis=first+native if native else key
        if not title:title=catalog['originals'][basis]['title']
        gap,y,kind=setup.get(native,(6.02 if i!=5 or native!='BowVault' else 5.74,0,'aim'))
        follow=''
        design=''
        if vary:
            # 扈从尚不能作武技变式，第二阶用真实原式或同门能力。
            if tier<3:
                title=title+' · 稳式'
            else:
                start=raw[native]
                draft=dict(Rules=4,Basis=basis,WeaponGroup=arm)
                if vary in (1,4,5):
                    if start['fan']:draft['Cadence']=dict(Layout=1,Interval=280,Duration=840,Extent=12,Together=True)
                    else:draft['Cadence']=dict(Layout=0,Extent=min(start['limit'],65))
                if vary>=2:
                    follow=contacts[{2:0,3:1,4:1,5:2}[vary]]['second']
                    draft.update(Follow=follow,AutoFollow=True,On=32,DamageFrequency=1)
                design=json.dumps(draft,separators=(',',':'))
                title=['原式','四箭扇射' if start['fan']else '缩短起手','接 '+catalog['originals'][contacts[0]['second']]['title'],
                  '接 '+catalog['originals'][contacts[1]['second']]['title'],'扇射连用' if start['fan'] else '快招连用','扇射接落阵' if start['fan'] else '快招接落阵'][vary]
        if slot=='tier' and value.endswith('*') and i==1:
            # 低阶实际学过的第二招来自练气。
            key=basis='v4.spark_punch';gap=5.62;kind='aim';title=catalog['originals'][key]['title']
        if slot=='tier' and value.endswith('*') and i==5:
            key=basis='v4.awe';gap=6.02;kind='aim';title=catalog['originals'][key]['title']
        if value.startswith('@'):follow=spec['second']
        input.append((slot,tier,key,basis,title,gap,y,kind,design,follow))
    def cs(x):return str(x)+'f' if isinstance(x,float) else json.dumps(x,ensure_ascii=False)
    def tupleOf(row):return '('+','.join(cs(x) for x in row)+')'
    return (here/'armory.script').read_text().replace('__TAPES__',',\n'.join(map(tupleOf,input))).replace('__N__',str(i)).replace('__NAME__',path)
