"""同一条射路。三名守岸人只用实学，挡面、受力和反照都由本场的技能决定。"""
import sys,json
import stage,reprise as p,side_by_side,reel,findings
books=p.catalog()['volumes']
weapons={}
for k in p.book:
    for j,b in enumerate(books[k]['lessons']):
        if p.catalog()['originals'][b].get('body')in ('WallShape','ScreenShape','MirrorShape'):
            weapons[b[3:]]=(k,j)
def script(tag):
    _,code,mode,*other=tag.split('-')
    k,j=weapons[code]
    body=p.catalog()['originals']['v4.'+code]
    plane=body['body']=='MirrorShape'
    # 最后一项可选守方段位。阵位、镜头和瞄准不变。
    incumbent=int(other[3]) if len(other)>3 and other[3].isdigit() else None
    src=stage.bank(p.capture(f'post-{k}-{j}'if incumbent is None else f'ranks-{k}-{j}-t{incumbent}'))
    extra=(p.here/'interpose.inc').read_text().replace('__CELL__',mode).replace('__MIRROR__','true'if plane else'false')
    supplied,clock,raider=(other+[None]*3)[:3]
    raider=raider or "2"
    also="8"if raider=="mixed"else "-1"
    mage=9 if raider in ('arch','spent') else -1
    if raider=='spent':
        needed=side_by_side.read('screen-'+code+'-1')[1]['paid']
        src=src.replace('float energy=Energy(person,i);',f'person.GetCultisys<Knight>().vigor={needed}f;float energy=Energy(person,i);')
        raider='4'
    if raider=='last':
        needed=int(side_by_side.read('screen-'+code+'-1')[1]['paid'])
        src=src.replace('float energy=Energy(person,i);',f'a.setMana({needed});float energy=Energy(person,i);')
    if raider in ('mixed','arch','last'):raider="4"
    extra=extra.replace("__MAGE__",str(mage))
    extra=extra.replace("__RAIDER__",raider).replace("__ALSO__",also)
    extra=extra.replace('__SPEED__',clock or '.434').replace('__RANGE__',supplied or ('2.85' if plane else '2.76'))
    marker='var handle=ResolveMove(person,id);'
    assert src.count(marker)==1,code
    # 三人里斜出的一剑仍有可能碰到转去侧面的屏。第三组把挡面明确立在身后。
    if len(other)>3 and other[3]=='back':
        extra=extra.replace('origin+Vector2.up*','origin-Vector2.right*')
    raw=src.replace(marker,extra+marker)
    raw=raw.replace('lookAt=center+Vector2.up*upward;lens=framed;', 'framed=8.45f;upward=1.26f;lookAt=center+Vector2.up*upward;lens=framed;')
    step='if(capture&&map.getCurWorldTime()-began>='
    assert raw.count(step)==1
    raw=raw.replace(step,'Aim(map.getCurWorldTime()-began);\n    '+step)
    raw=raw.replace('while((map.getCurWorldTime()-began<duration||',
        'while((map.getCurWorldTime()-began<3.64||parcels.Any(x=>!x.Finished)||echoes.Any(x=>!x.Finished)||')
    raw=raw.replace('   var row=new{','''   var returns=parcels.SelectMany(q=>q.Facts.Select(e=>new{action=e.Phase,t=e.WorldTime-began,hp=e.HealthLost,shield=e.ShieldAbsorbed,target=e.Target,
        x=e.Point.x-center.x,y=e.Point.y-center.y,z=e.Height})).OrderBy(e=>e.t).ToArray();
   float recoil=theirLife.Select((y,m)=>y-line[m].Base.getHealth()).Sum();
   var outbound=echoes.SelectMany(q=>q.Facts.Select(e=>new{action=e.Phase,t=e.WorldTime-began,hp=e.HealthLost,shield=e.ShieldAbsorbed,target=e.Target,
     x=e.Point.x-center.x,y=e.Point.y-center.y,z=e.Height})).OrderBy(e=>e.t).ToArray();
   var row=new{activity,reserves,woven,readyWard,finalWard=Store(),magicRank=__MAGE__,fromLevels=parcels.Select(q=>Read(q,\"CasterPower\")).ToArray(),budget=energy,shieldOwner=a.id,defenderLevel=person.GetPowerLevel(),attackingLevels=line.Select(x=>x.GetPowerLevel()).ToArray(),offeredBy=line.Select(q=>q.Base.id).ToArray(),challengerRank=__RAIDER__,knightRank=__ALSO__,returned=echoes.Count,outbound,comparison,approach,reply=approach,threats,returns,recoil,
    firstCost=theirLife.ToArray(),actual=basis,fought=parcels.Count,over=parcels.All(x=>x.Finished),
    aimLine=new[]{pathOfAttack.x-center.x,pathOfAttack.y-center.y,origin.x-center.x,origin.y-center.y},
    ''')
    # 只观察本场。某一击既打碎护身又扣血时，护力取正式的吸收回执，不能从剩余血量猜。
    loop='while((map.getCurWorldTime()-began<3.64'
    finish='var marks=spell.Facts.Select('
    assert raw.count(loop)==raw.count(finish)==1
    raw=raw.replace(loop,'''var savedBy=new List<object>();
   Action<Actor,float> observed=(target,amount)=>{
     if(target==a)savedBy.Add(new{at=map.getCurWorldTime()-began,amount});
   };
   var waiter=typeof(ActorExtend).GetEvent("ShieldAbsorptionConfirmed",F);
   waiter.GetAddMethod(true).Invoke(null,new object[]{observed});
   try{
   '''+loop)
    raw=raw.replace(finish,''' }finally{waiter.GetRemoveMethod(true).Invoke(null,new object[]{observed});}
   '''+finish)
    raw=raw.replace('var row=new{activity,','var row=new{savedBy,activity,')
    assert 'aimLine='in raw and 'parcels.Any' in raw
    return raw.replace('__MAGE__',str(mage)).replace('__RAIDER__',raider).replace('__ALSO__',also)
def cases(keys):
    for k in keys or weapons:
        for n in range(3):yield f'screen-{k}-{n}'
def read(tag):
    d,r=side_by_side.read(tag)
    assert r['ended']and r['fought']==(3 if r['comparison']>=2 else 1) and r['over']
    def count(v):return sum(' '+v+' ·'in e['action']for e in r['marks'])
    def taken(v):return sum(' '+v+' ·'in e['action']for e in r['returns'])
    hits=count('Intercepted')
    back=count('Reflected')
    blocked=taken('Blocked')
    issued=taken('Released')
    print(tag,'实发',issued,'挡面',hits,back,'被挡',blocked,'触身',taken('Actor'),'守方损血',r['self'],'来方损血',r['recoil'])
    return d,r,hits,back,blocked,issued
def contrast(render):
    pieces=[]
    evidence=[]
    for n in [1,2]:
        for i in (0,1):
            tag='screen-paint_wall-'+str(i)+('-2.76-.434-1' if n==1 else '')
            d,r,a,b,c,issued=read(tag)
            hits=[e for e in r['returns']if ' Actor ·'in e['action'] and e['target']==r['shieldOwner']]
            harm=sum(e['hp']for e in r['returns'] if ' Damage ·'in e['action'] and e['target']==r['shieldOwner'])
            assert r['challengerRank']==n and issued==1 and c==a==1-i and len(hits)==i
            label=('筑基' if n==1 else '金丹')+'来攻 · '+('偏开' if i else '迎面')
            r['extraEvents']=[[e['t'],'触身'] for e in hits]
            pieces.append((d,r,label,'拦截'if a else f'触身 · 实伤 {harm}'))
            evidence.append([label,r['tier'],r['approach'],r['threats'][0]['due'],issued,c,len(hits),harm,r['self'],tag])
    assert len({(tuple(r['aimLine']),r['camera'],r['rise'],r['id'],r['tier'])for _,r,*_ in pieces})==1
    assert evidence[1][7]==0 and evidence[3][7]>0
    if render:
        findings.export('破壁与触身','来路 守方阶次 来法 来法消耗 来法实发 拦截次数 守方触身 来法实伤 守方净损 试场',evidence)
        side_by_side.comparison('missed_wall','画壁 · 杀机透纸','同一人守岸 · 上下换修为','obstacles',pieces)
def dispatch(render=False):
    pieces=[];data=[]
    for rank in ('arch','spent'):
        for i in range(3):
            tag=push('bow_screen',i,rank)
            d,r,held,reflected,blocked,issued=read(tag)
            hits=[e for e in r['returns']if ' Actor ·'in e['action'] and e['target']==r['shieldOwner']]
            harm=sum(e['hp']for e in r['returns'] if ' Damage ·'in e['action']and e['target']==r['shieldOwner'])
            assert r['tier']==7 and r['magicRank']==9 and r['fromLevels']==[10]*issued and all(x['accepted'] for x in r['threats'])
            assert held==blocked==(0 if i==1 else issued) and len(hits)==(i==1)
            assert (r['budget']==r['paid'])==(rank=='spent')
            label=('有余力'if rank=='arch'else'仅够设防')+' · '+['迎面','偏开','错时三发'][i]
            note=f"挡 {held} · 触身 {len(hits)} · 损血 {harm} · 净耗 {r['net']:.2f}"
            r['extraEvents']=[[e['t'],'触身']for e in hits]
            pieces.append((d,r,label,note))
            data.append([label,r['tier'],r['magicRank'],r['budget'],r['paid'],r['net'],issued,held,len(hits),harm,r['self'],tag])
    assert len({(tuple(r['aimLine']),r['camera'],r['rise'],r['id'],r['tier'],r['approach'])for _,r,*_ in pieces})==1
    assert data[1][5]>data[0][5] and data[4][5]==data[3][5]
    if render:
        findings.export('魔力弹与拒马','来路 骑士阶次 法师阶次 守方储备 立桩消耗 斗气净耗 来招实发 拦截次数 守方触身 来招实伤 守方净损 试场',data)
        side_by_side.comparison('arch_guard','拒马 · 透过木桩','圣者来攻 · 苍穹骑士守','obstacles',pieces)
def more(code):
    return side_by_side.read('screen-'+code+'-1')[1]['self']==0
def push(code,index,rank=4):
    distance='2.85' if p.catalog()['originals']['v4.'+code]['body']=='MirrorShape'else '2.76'
    return f"screen-{code}-{index}-{distance}-.434-{rank}"
def absorbs(code):
    r=side_by_side.read('screen-'+code+'-1')[1]
    return any(e.get('shield',0)>0 and e['target']==r['shieldOwner'] for e in r['returns'])
def levels(code):
    yield 2
    if more(code):
        yield 4
        if not absorbs(code) and side_by_side.read(push(code,1,4))[1]['self']==0:
            # 仙路法术从灵气取力。兼修另一条路不会把灵气换算成那条路的最高战力。
            k,j=weapons[code]
            yield 'last' if p.book[k]==11 else '4-2'
def measured(tag):
    if not (p.out/tag/'proof.json').exists():return False
    return 'knightRank'in side_by_side.read(tag)[1]
def wardrobe(entry):
    d,r,*extra=entry
    points=r['reserves']
    active=next(i for i,row in enumerate(points)if row['armour']>0)
    # 法器在进场第一拍以后接到驾驭者。记录第一次接入，不能把它算作回气。
    uses=r['savedBy'];delay=points[active]['at']
    assert r['woven'] and points[active]['at']<.45 and all(q['at']>=delay for q in uses)
    prior=initial=lowest=points[active]['armour']
    took=back=0.
    events=[[delay,'接入',initial,0.,0.]]
    pos=0
    for q in points[active+1:]:
        paid=0
        # 伤害通知中世界钟仍在这一步起点。Aim 在本步结束、世界钟走完以后才读法器。
        while pos<len(uses) and uses[pos]['at']<q['at']-1e-6:
            paid+=uses[pos]['amount'];pos+=1
        if not paid and abs(q['armour']-prior)<1e-4:continue
        recharge=q['armour']-prior+paid
        assert recharge>-.02,(d.name,prior,q,paid)
        prior=q['armour'];lowest=min(lowest,prior)
        took+=paid;back+=max(recharge,0)
        events.append([q['at'],'承力' if paid else '复原',prior,paid,max(0,recharge)])
    assert pos==len(uses) and abs(initial+back-took-r['finalWard'])<.02
    return initial,lowest,events

def layers(code):
    # 横向固定来剑的修为和次序，纵向只改变同一块屏的朝向。
    for direction,label in enumerate(('正挡','侧挡','背挡')):
        for rank in (2,4):
            for group in (0,2):
                mode=group+int(direction>0)
                tag=(f'screen-{code}-{mode}' if rank==2 else push(code,mode,rank)) if direction<2 else push(code,mode,str(rank)+'-back')
                yield tag, mode, rank,label+(' · 一剑' if group==0 else ' · 三剑')

def verify(keys=(),render=False):
    reports=[];recovery=[]
    for code in keys or weapons:
        frames=[];record=[]
        guarded=absorbs(code)
        headings=['迎面','偏到一侧']+(['迎面三招','偏开三招'] if guarded else ['错时三招'])
        schedule=[(f'screen-{code}-{j}'if rank==2 else push(code,j,rank),j,rank,caption)
                  for rank in levels(code) for j,caption in enumerate(headings)]
        if guarded:schedule=list(layers(code))
        for tag,n,rank,caption in schedule:
            if len(schedule)>3:caption={2:'金丹',4:'化神','last':'化神 · 仅够施法','4-2':'化神 · 正骑士守'}[rank]+' · '+caption
            d,r,hit,back,blocked,issued=read(tag)
            assert r['basis']=='v4.'+code and n==r['comparison']and r['fought']==issued
            shot=p.catalog()['originals'][r['approach']]['title']
            score=f'反照 {back} 次' if back else f'拦截 {hit} 次'
            attempted=[e for e in r['returns'] if ' Actor ·'in e['action']and e['target']==r['shieldOwner']]
            struck=[e for e in r['returns'] if ' Damage ·'in e['action']and e['target']==r['shieldOwner']]
            replyHits=[e for e in r['outbound'] if ' Actor ·'in e['action']and e['target']in r['offeredBy']]
            harm=sum(e['hp'] for e in struck)
            recoil=sum(e['hp'] for e in r['outbound'] if ' Damage ·'in e['action']and e['target']in r['offeredBy'])
            note=score+f" · 触身 {len(attempted)} · 实伤 {harm}"
            body=[e for e in r['returns']if ' Blocked ·'in e['action']and e['target']==r['shieldOwner']]
            if body:note=score+f" · 身挡 {len(body)} · 实伤 {harm}"
            shield=sum(q['shield']for q in body) if all('shield'in q for q in body)else None
            if 'savedBy' in r:
                # 屏外拦截不消耗法器护力。某一击若仍有余伤，事件可能只写损血。
                confirmed=sum(v['amount'] for v in r['savedBy'])
                assert confirmed+.01>=shield,(tag,confirmed,shield)
                shield=confirmed
            if shield is not None and body:
                assert shield>0
                note=score+f' · 护身吸收 {shield:.1f} · 实伤 {harm}'
            if back:note=f"反照 {back} · 回锋触身 {len(replyHits)} · 实伤 {harm}"
            attacking=2 if rank==2 else 4
            assert r['challengerRank']==attacking and r['returned']==back
            assert r['knightRank']==-1 and r.get('magicRank',-1)==-1
            assert all(q==attacking+1 for q in r['attackingLevels'])
            if 'fromLevels'in r:assert r['fromLevels']==[attacking+1]*r['fought']
            if rank=='last':
                assert r['budget']==r['paid'] and r['tier']==7
                note+=f" · 余力 {r['budget']-r['net']:g}"
            if rank=='4-2':assert r['tier']==2
            assert not any(e['target']==r['shieldOwner'] and e['hp']>0 for e in r['outbound'])
            times=[]
            for e in r['returns']:
                if ' Released ·'in e['action']:times.append([e['t'],f'来招第{len(times)+1}记'])
            victim=next((e for e in r['returns'] if e['hp']>0),None)
            if victim:times.append([victim['t'],'来招实伤'])
            if attempted:times.append([attempted[0]['t'],'来招触身'])
            if r.get('savedBy'):
                times+=[[next(f['at']for f in r['reserves']if f['at']>q['at']+1e-6),f"护身吸收 {q['amount']:.1f}"]for q in r['savedBy']]
            elif body:times.append([body[0]['t'],'护身挡下'])
            if replyHits:times.append([replyHits[0]['t'],'反照触身'])
            if back:
                assert p.catalog()['originals'][r['basis']]['body']=='MirrorShape'
            first=low=None
            if guarded:
                first,low,events=wardrobe((d,r))
                for time,what,energy,spent,recovered in events:
                    recovery.append([r['title'],caption,round(time,3),what,round(energy,4),round(spent,4),round(recovered,4),d.name])
            reports.append([r['title'],p.catalog()['originals'][r['approach']]['title'],caption,issued,hit,back,blocked,
                         len(attempted),len(body),harm,r['returned'],len(replyHits),recoil,r['self'],r['recoil'],r['paid'],r['net'],r['tier'],r['challengerRank'],r['knightRank'],shield,r.get('defenderLevel'),(r.get('attackingLevels')or[None])[0],
                         (r.get('fromLevels')or[None])[0],r.get('budget'),first,low,r.get('finalWard'),tag])
            r['extraEvents']=times
            frames.append((d,r,caption,note))
            record.append(dict(held=hit or back,left=r['self'],contact=len(attempted),harm=harm,back=back,absorbed=shield or 0))
        assert len({(tuple(r['aimLine']),r['camera'],r['rise'],r['id'])for d,r,*_ in frames})==1
        for r,(_,_,rank,_)in zip((q[1]for q in frames),schedule):
            assert r['tier']==(2 if rank=='4-2' else frames[0][1]['tier'])
        if guarded:
            for j in range(4):
                face,side,back=record[j::4]
                assert face['held']>side['held']>=back['held']==0 and face['contact']==0
                assert 0<side['contact']<=back['contact']==(3 if j%2 else 1)
                assert back['absorbed']>face['absorbed'] and side['absorbed']>face['absorbed']
            assert record[-1]['harm']>record[-5]['harm'] and record[-1]['absorbed']>0,(code,record)
        else:
            for i in range(0,len(record),len(headings)):
                a,b,c=record[i:i+3]
                assert a['held']and not b['held']and b['contact']>a['contact'],code
                if p.catalog()['originals'][r['basis']]['body']=='MirrorShape':assert a['back']==1
            assert record[-2]['harm']>record[-3]['harm'],(code,record)
        if render:
            side_by_side.comparison('ward_'+code,r['title']+' · 挡面试锋',shot+' · 同一条来路','obstacles',frames)
    if not keys:contrast(render)
    if render and not keys:
        findings.export('法器承伤与复原','守术 条件 秒 动作 剩余护力 本拍吸收 本拍恢复 试场',recovery)
        findings.export('挡面与反照','挡面 来势 条件 实发数 拦截次数 反照次数 来法被挡次数 守方触身 身挡 来招实伤 反照发数 反照触身 反照实伤 守方损血 来方损血 守术起手耗 守术净耗 阶次 来招仙路阶次 来招骑士阶次 护身吸收 守方战力 来方战力 实际出招修为 守方开场储备 接入时法器护力 最低法器护力 结束法器护力 试场',reports)
if __name__=='__main__':
    what,*items=sys.argv[1:]
    if what in ('take','pick','fix'):
        p.record.script=script
        p.run(items if what=='pick'else(tag for tag in cases(items)if what=='take'or not(p.out/tag/'proof.json').exists()))
    elif what=='misc':
        p.record.script=script
        p.run(['screen-paint_wall-0-2.76-.434-1','screen-paint_wall-1-2.76-.434-1'])
    elif what=='side':
        p.record.script=script
        for k in items or weapons:
            if absorbs(k):p.run([f'screen-{k}-3',push(k,3,4)])
    elif what=='layers':
        p.record.script=script
        for k in items or weapons:
            if absorbs(k):
                p.run(row[0] for row in layers(k))
    elif what=='higher':
        p.record.script=script
        for k in items or weapons:
            for n in levels(k):
                if n==2:continue
                p.run(push(k,j,n) for j in range(4 if absorbs(k) else 3) if not measured(push(k,j,n)))
    elif what=='dispatch':dispatch('render' in items)
    elif what=='contrast':contrast('render' in items)
    elif what=='brief':
        paths=sorted(p.out.glob('screen-*/proof.json'))
        for path in paths:
            try:read(path.parent.name)
            except Exception:print('未拍全',path.parent.name)
    elif what=='list':print(weapons)
    elif what in ('report','render'):verify(items,what=='render')
