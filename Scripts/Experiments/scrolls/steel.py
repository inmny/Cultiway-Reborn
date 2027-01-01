"""原生兵器按真实段位、持物和动作编排交给演武场，镜头不干预动作。"""
import sys,json
from pathlib import Path
import arms

rank={"edge_light":1,"turn_blade":3,"falling_oath":7,"lance_point":1,"pike_ranks":3,"sky_lance":7,
      "rebound":1,"ward_line":3,"hold_wall":7,"chop":1,"axe_halo":3,"cleft_peak":7,"bell_shock":1,"sunder_iron":3,"landslip":7,
      "wing_arrow":1,"arrowhead":3,"star_shower":7}
event={'Damage':(32,'实伤'),'Blocked':(256,'挡实'),'Ground':(2,'触地'),'Arrived':(1024,'落脚'),'StatusApplied':(262144,'护持生效')}
def measures(lesson,data):
    group=arms.stance[arms.melee.index(lesson)]
    book=data["volumes"][lesson]
    raw={arms.first+a['code']:a for a in book['native']}
    for j,b in enumerate(book['lessons']):
        if b in raw:
            n=raw[b]
            yield b,n['rank'],n
        else:yield b,rank[b[3:]],None

def alternatives(p,school,key,original):
    v=p.catalog()
    if not original:
        for row in p.variants(v['originals'][key]):
            yield dict(Rules=3,Basis=key,Affixes=row),'',','.join(row)
        return
    base=dict(Rules=4,Basis=key,WeaponGroup=arms.stance[arms.melee.index(school)])
    attacks=v['volumes'][school]['joins']
    limits=original['limit']
    choices=original['hit'].split(', ')
    if original['fan']:
        for n,width in [(3,9),(5,21)]:
            yield dict(base,Cadence=dict(Layout=1,Interval=246,Duration=246*(n-1),Extent=width,Together=True)),'',str(n)+'箭同发'
        return
    tick=0
    if limits>=20:
        tick=min(108,limits)
        yield dict(base,Cadence=dict(Layout=0,Extent=tick)),'','抢先 '+str(tick)+' 毫秒'
    route=next((e for e in ('Blocked','Damage','Ground','Arrived','StatusApplied') if e in choices),None)
    if route:
        number,desc=event[route]
        for which in ([1] if tick else [0,2]):
            follow=attacks[which]['second']
            spec=dict(base,AutoFollow=True,On=number,Follow=follow,DamageFrequency=1 if route=="Damage"else 0)
            yield spec,follow,desc+'接'+v['originals'][follow]['title']
        return
    if tick>20:
        yield dict(base,Cadence=dict(Layout=0,Extent=20)),'','抢先 20 毫秒'
        return
    raise RuntimeError('无合法接法 '+key)

def rows(p,k,kind,picks,only=None,which=None):
    data=p.archive() if kind=='pre' else p.catalog()
    v=data['volumes'][k]
    common=arms.measure()
    for j,(b,minimum,base) in enumerate(measures(k,data)):
        if picks and j not in picks:continue
        name=b.removeprefix(arms.first)
        x,y,what=common.get(name,(6.02,0,'aim'))
        if name=='BowVault':x=5.74
        text=data['originals'][b]['title']
        main=(b,b,text,x,y,what)
        if kind in ('post','pre'):
            yield j,9,minimum,main,None,'','',b
        if kind=='ranks':
            for t in range(9):
                if only is not None and only!=t:continue
                yield j,t,minimum,main,None,'','',b
        if kind=='words':
            for u,(variant,next_id,phrase) in enumerate(alternatives(p,k,b,base)):
                if which is not None and u!=which:continue
                yield j,9,minimum,main,variant,next_id,phrase,'mix'+str(u)
    if kind in ('post','pre','ranks'):
        for i,g in enumerate(v['joins']):
            n=len(v['lessons'])+i
            if picks and n not in picks:continue
            key=g['first']
            x,y,what=common.get(key[len(arms.first):],(6.02,0,'aim'))
            main=(g['key'],key,g['link'],x,y,what)
            for t in (range(9) if kind=='ranks' else [9]):
                if only is not None and only!=t:continue
                yield n,t,g['rank'],main,None,g['second'],'','form'+str(i)

def stage(p,k,kind,picks,take,only=None,which=None,custom=None):
    def cs(x):
        if isinstance(x,float):return str(x)+'f'
        return json.dumps(x,ensure_ascii=False)
    def reel(row):
        j,t,level,(key,basis,title,x,y,what),d,follow,words,slot=row
        spec='' if not d else json.dumps(d,separators=(',',':'))
        item=[slot,t,key,basis,title,x,y,what,spec,follow,j,level,words]
        return '('+','.join(cs(x) for x in item)+')'
    sheet=[reel(item) for item in (custom if custom is not None else rows(p,k,kind,picks,only,which))]
    if not sheet:raise ValueError((k,kind,picks))
    src=take('basis')
    left=src.index('string design,string follow)[]{')
    right=src.index('\n};',left)
    src=src[:left]+'string design,string follow,int sample,int firstLevel,string changes)[]{\n'+',\n'.join(sheet)+src[right:]
    src=src.replace('kind,design,follow)=trial;', 'kind,design,follow,sample,firstLevel,changes)=trial;')
    src=src.replace('  if(slot.StartsWith("mix"))Randy.resetSeed(3761+i);','  Randy.resetSeed(3761+i+sample*71);')
    src=src.replace('    if(!string.IsNullOrEmpty(design))id=Weave(owner,design);',
        (Path(__file__).parent/'arm.inc').read_text())
    src=src.replace('var row=new{school,slot,tier,id,basis,title,kind,x,y,design,follow,blocked,accepted,guard,furthest,height,','''var row=new{school,slot,tier,id,basis,title,kind,x,y,design,follow,blocked=accepted?null:blocked,accepted,guard,furthest,height,
      sample,firstLevel,words,practiced=realRank,camera=lens,rise=lookAt.y-center.y,elapsed=map.getCurWorldTime()-began,''')
    # 在真正可格挡的阶段只送入一击。错过或者未护住由演武本身记下。
    src=src.replace(' if(before<=0)return 0;', ''' if(before<=0)return 0;
 var act=Read(pending,"Cast");
 if(!(bool)Read(act,"BodyContactEnabled")||Call(act,"Role",-1).ToString()!="Barrier")return 0;''')
    src=src.replace('if(accepted&&actionTime>=defense&&guard<=0&&actor.getHealth()>=mine&&once++<2){',
        'if(accepted&&defense<50&&actionTime>=.069&&guard<=0&&actor.getHealth()>=mine&&once==0){')
    src=src.replace('           guard=TestGuard(actor,incoming,starts.FirstOrDefault(m=>m.SourceId==actor.id).CastId);',
        '''           guard=TestGuard(actor,incoming,starts.FirstOrDefault(m=>m.SourceId==actor.id).CastId);
           if(guard>0||actor.getHealth()<mine)once++;''')
    # 只在定点演武时使用原版附体。避免真实仇恨在收势后触发无关追击，来击、阻拦及已编排的后招照常执行。
    src=src.replace('    Ready(actor,home);actor.makeWait(12);',"""
    ControllableUnit.setControllableCreature(actor);Config.paused=true;
    Check(ControllableUnit.isControllingUnit(actor),"单招演武未能接管");
    Ready(actor,home);actor.makeWait(12);""")
    src=src.replace('  Park(actor,false);Park(target,true);foreach',"""
  if(ControllableUnit.isControllingUnit(actor)){
     ControllableUnit.remove(actor);actor.finishStatusEffect("possessed");actor.setPossessedMovement(false);
     Check(!ControllableUnit.isControllingUnit(actor),"演武未归还控制");
  }
  Park(actor,false);Park(target,true);foreach""")
    src=src.replace('Config.paused=true;Time.captureFramerate=rate;ReleaseView();','Config.paused=true;ControllableUnit.clear(false);Time.captureFramerate=rate;ReleaseView();')
    src=src.replace('var frames=0;',"""var frames=0;var injuries=new List<object>();int prior=target.getHealth();""")
    src=src.replace('var delta=(float)(elapsed-prev);',"""int current=target.getHealth();
        if(current!=prior){injuries.Add(new{t=elapsed,loss=prior-current});prior=current;}
        var delta=(float)(elapsed-prev);""")
    # 近身接触可能先排队，结算回执另到。按同一施放与目标配对，不能把早一拍的零值当成命中结果。
    src=src.replace('ActionSimulation.CastStarted+=starts.Add;',"""
    var receipts=new List<ConstructedQueuedDamage>();
    float attackPower=owner.GetPowerLevel(),targetPower=target.GetExtend().GetPowerLevel();
    ActionSimulation.QueuedDamageConfirmed+=receipts.Add;
    ActionSimulation.CastStarted+=starts.Add;""")
    src=src.replace('ActionSimulation.CastStarted-=starts.Add;',"""
      ActionSimulation.QueuedDamageConfirmed-=receipts.Add;
      ActionSimulation.CastStarted-=starts.Add;""")
    src=src.replace('concrete=hits.Where',"""injuries,attackPower,targetPower,
      payments=receipts.Where(d=>d.SourceId==actor.id&&starts.Any(m=>m.CastId==d.CastId)).Select(d=>new{
        d.CastId,d.TargetId,d.Node,d.Stage,d.TargetContactNumber,contact=d.ContactWorldTime-began,t=d.WorldTime-began,
        d.Damage.SettledCount,d.Damage.HealthLost,d.Damage.ShieldAbsorbed,d.Damage.Immune,d.TargetHealthAfter}).ToArray(),
      concrete=hits.Where""")
    src=src.replace('x.TargetId,x.Stage,x.Node,t=x.WorldTime-began','x.TargetId,x.Stage,x.Node,t=x.WorldTime-began,x.Damage.HealthLost,x.Damage.ShieldAbsorbed,x.DamagePending,x.DamageAttempted,x.TargetHealthBefore,x.TargetHealthAfter')
    src=src.replace("kind=x.Fact.Kind.ToString(),t=x.WorldTime-began",
        "kind=x.Fact.Kind.ToString(),t=x.WorldTime-began,contact=x.Fact.ContactKind.ToString(),point=new[]{x.Fact.Point.x-center.x,x.Fact.Point.y-center.y,x.Fact.Point.z}")
    return src


def native(rows,p,k):
    """成品沿用真实首招，另行比对接续门槛和接招结果。"""
    import collections
    shots={'pre':{},'post':{},'words':{},'ranks':{}}
    for mode,found in rows.items():
        if mode not in shots:continue
        for d,r in found.values():
            if r.get('school')!=k:continue
            if 'sample' not in r and mode!='pre':continue
            key=r['id']
            if mode=='ranks':key=(r['sample'],r['tier'])
            if mode=='words':key=(r['sample'],r['slot'])
            shots[mode][key]=(d,r)
    return shots

def label(r):
    if r.get("blocked")not in (None,"None",""):return "未到开放段位  ·  未扣费"
    result=[]
    if r.get('guard',0)>0:result.append('格挡 '+str(round(r["guard"])))
    if r.get('contacts',0):result.append('接触 '+str(r['contacts']))
    if r.get('follow'):
        if continued(r):result.append("后招已发")
        elif r.get('follow'):result.append("未接出")
    if not result and r.get('loss',0)>0:result.append('对手失血 '+str(r['loss']))
    return ' · '.join(result)
def reels(p,data,k,lv,meta,word):
    s=native(data,p,k)
    book=p.catalog()['volumes'][k]
    summary=[]
    for j,t,start,(key,basis,title,x,y,what),d,n,v,slot in rows(p,k,'post',[]):
        base=s['post'].get(key);previous=s['pre'].get(key)
        if not base:continue
        block=slot.startswith('form')
        code=slot if block else basis.split('.')[-1]
        if previous:
            yield meta(k,code,'pair'),k,'接招 · 重制前后'if block else'重制前后',title,'pair',[
                (*previous,'重制前',label(previous[1])),(*base,'本次重制',label(base[1]))],lv[9]
        tiers=[]
        for i in range(10):
            clip=base if i==9 else s['ranks'].get((j,i))
            if not clip:break
            tiers.append((*clip,lv[i],label(clip[1])))
        if len(tiers)==10:yield meta(k,code,'ranks'),k,'接招 · 段位'if block else'各阶修为',title,'ranks',tiers,None
        if block:
            desc=book['joins'][j-len(book['lessons'])]
            summary.append((*base,title,{'Damage':'实伤','Blocked':'挡实','Ground':'触地'}.get(desc['when'],'实效')+'接'+p.catalog()['originals'][desc['second']]['title']))
            continue
        line=[(*base,'原式',label(base[1]))]
        for variant in ('mix0','mix1'):
            mod=s['words'].get((j,variant))
            if not mod:break
            titleOf=word(mod[1]['words']) if basis.startswith('v4.') else mod[1]['words'][0]
            line.append((*mod,titleOf,label(mod[1])))
        if len(line)==3:yield meta(k,code,'words'),k,'同阶编法',title,'words',line,lv[-1]
    if len(summary)==3:
        yield meta(k,'main','grades'),k,'同阶衔接','持兵应变与战魂','grades',summary,lv[-1]

def continued(r):
    if not r.get('follow'):return True
    accepted=('V4 接续受理 · '+r['follow'])
    marks=[m['action'] for m in r.get('marks',())]
    return accepted in marks and any(x.startswith('V4 Released · ') for x in marks[marks.index(accepted)+1:])

def verify(p,files,k,mode):
    collected=native(files,p,k)
    for j,t,start,(key,basis,title,x,y,what),d,n,changes,slot in rows(p,k,mode,[]):
        lookup=(j,slot)if mode=='words'else(j,t)if mode=='ranks'else key
        shot=collected[mode].get(lookup)
        if not shot:
            yield j,t,slot,'缺拍';continue
        r=shot[1]
        if r['tier']!=t or r.get('practiced',t)!=t or r.get('sample',j)!=j or r['basis']!=basis:
            yield j,t,slot,'身份有误';continue
        if t<start:
            if r.get("gate")!="Unlearned" or r.get("paid")!=0:yield j,t,slot,'未守段位'
        elif not r.get("accepted") or not r.get("ended"):yield j,t,slot,'未收势'
        elif not continued(r):yield j,t,slot,'未接出后招'
        elif not r.get('follow') and r.get('uses',0)>1:yield j,t,slot,'混入另一招'
        elif mode=='words'and (r['id']==basis or json.loads(r['design'])!=d):yield j,t,slot,'改编不符'
        elif mode!='pre' and r.get('sample')is None:yield j,t,slot,'未有回执'
        elif mode=='pre' and not r.get('camera'):yield j,t,slot,'旧镜位'
