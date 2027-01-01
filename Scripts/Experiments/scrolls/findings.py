"""把运行时回执整理为可复验的表。按登记号交叉核对，失败不写作合格。"""
import collections,csv,json,sys
from pathlib import Path
import folio_book as folio
from folio_book import reel,schools
p=reel.p
delivery=reel.delivery/'复验'
catalog=p.catalog()
def answer(tag):
    raw=json.loads((p.out/(tag+'.log')).read_text())['result']
    assert raw['Success'] and 'error'not in raw['Result'],(tag,str(raw.get('Result'))[:157])
    if isinstance(raw['Result'],list):return raw['Result']
    return {k:v for k,v in raw['Result'].items()if k not in ('dir','bare')}
def groups(prefix):
    for path in sorted(p.out.glob(prefix+'-*.log')):
        yield path.stem,answer(path.stem)
def export(filename,head,rows):
    delivery.mkdir(parents=True,exist_ok=True)
    with (delivery/(filename+'.csv')).open('w',newline='',encoding='utf-8-sig')as f:
        table=csv.writer(f)
        labels=head.split()
        table.writerow(labels)
        for row in rows:
            assert len(row)==len(labels),row
            table.writerow(row)
    print(filename,len(rows))

def links():
    parts={}
    for r in (p.out/'edited').glob('*/joins/*.json'):
        f=json.loads(r.read_text())
        parts[r.stem.removesuffix('-joint')]=f['title']
    return parts
def roll():
    labels=links()
    rows=[];fixed=0;names=set();receipts=[]
    for prefix in ('ledger','recall'):
        for tag,r in groups(prefix):
            k=tag.split('-')[-1]
            assert k not in names,k
            names.add(k)
            title=schools.get(k)or labels[k]
            verified=0
            if r.get('kept'):
                assert r['ready']and r['body']
                fixed+=1
                row=['留场保真身',r['number'],720,r['count'],'同一真身和血脉','','','在场','读回后可用']
            else:
                record=json.loads((p.out/tag/'recalled.json').read_text())
                assert record['number']==r['number'] and record['days']==720 and record['same']
                assert record['serial']==record['actual']and not any(record['diff'].values())
                assert len(record['after'])==record['count']==r['count']
                roster=set(record.get('verified',()))
                path=catalog['volumes'].get(k)
                if path:
                    roster.update(path['lessons'])
                    roster.update(chapter['id']for chapter in path['forms'] if chapter.get('id'))
                    roster.update(arm['key']for arm in path.get('joins',[]))
                missing=roster.difference(record['after'])
                assert not missing and roster,(k,missing)
                verified=len(roster)
                weapon=record['serial']
                row=['入册再唤回',record['number'],720,record['count'],'逐项相符',weapon or '',record['actual']or '',
                    '仍是同一人','其中核对本门 '+str(verified)+' 项']
                receipts.append(record)
            rows.append([title,*row,tag])
    assert len(rows)==96 and fixed==10
    export('回城与在场','门路 处理 人物编号 快进天数 读回主动能力数 所学 入册武器编号 读回武器编号 二次唤回 核对 试场',rows)
    (delivery/'在册人物所学.json').write_text(json.dumps(receipts,ensure_ascii=False,indent=1))
def weapon_name(tag):
    return {'white_staff':'白法杖','sword_iron':'铁剑','hands':'空手'}.get(tag,tag)
def lessons():
    rows=[]
    for tag,r in groups('teach'):
        k=tag.split('-')[1];a,b=r['equip'],r['resumed']
        assert a['person']==b['person'] and a['ready'] and b['ready'] and a['owned']and b['owned']and a['kind']==b['kind']
        assert r['count']==r['handed']==len(r['selected'])and r['paid']>0
        proof=json.loads((p.out/tag/'heirs.json').read_text())
        who=proof['numbers']
        assert who[2]==a['person'] and r['loss']>0
        rows.append([schools[k],*who,r['handed'],'同宗听讲通过'if r['lecture']else '未安排听讲',r['paid'],r['net'],r['loss'],weapon_name(a['kind']),tag])
    assert len(rows)==5
    export('传承与读回后出手','传承 师父编号 弟子编号 读书人编号 传授条目 另场讲道 读书人起手支出 另记2.6秒净耗 同期实伤 读回持物 试场',rows)

def flight():
    rows=[]
    for baseline,modes,group in [('real',['real','early','delayed','child','twice'],'离手排程'),
        ('hitreal',['hitreal','hit'],'实伤排程与后排'),
        ('bearreal',['bearreal','bear'],'越过矮身'),
        ('wallreal',['wallreal','wall'],'追刃受阻')]:
        reference=None
        for term in modes:
            r=answer('branch-'+term)
            events=r['track']
            stamps=[e['at']for e in events if 'Released'in e['phase']]
            sample=(stamps,r['paid'],r['life'],r['hits'])
            if term==baseline:reference=sample
            assert len(stamps)==3 and reference==sample and r['ended'],(term,reference,sample)
            for s in r['photos']:
                assert abs(s['loadedClock']['start']-s['savedClock']['start'])<1.e-5,s
            rows.append([group,'、'.join(s['caption']for s in r['photos'])or'原地继续',*stamps,
              r['paid'],r['hits'],r['life'],sum('Obstacle'in e['phase'] for e in events),term])
    export('追刃存读时刻','对照 保存时点 前招秒 追刃一秒 追刃二秒 实耗 实伤次数 总损血 遇阻次数 试场',rows)


def scene_title(key):
    if key in catalog['originals']:return folio.spell(key)
    for group,book in catalog['volumes'].items():
        for j,stage in enumerate(book['forms']):
            if (stage.get('id')or book['joins'][j]['key'])==key:return stage['title']
    raise KeyError(key)
def worlds():
    rows=[];trials=[]
    names=links()
    for tag,r in [*groups('scene'),*groups('chamber'),*groups('range-room')]:
        refusals=r.get('released')==False
        assert r['frozen'] and r['id']!=r['other']
        if not refusals:
            assert r['paid']>0 and r['ended']and r['lost']>0 and not r['parked'],tag
        else:
            assert r['spent']==0 and r['paid']==0 and tag=='chamber-aether_house'
        if r.get('far'):assert not r['pending']and r['cost']==2
        name=names[tag[8:]]if tag.startswith('chamber-')else scene_title(r['mantra'])
        if tag.startswith('range-room-'):
            near=tag.endswith('in')
            assert bool(r['continuation'])==near and (r['net']>r['paid'])==near
            name+=' · 相隔 '+str(round(r['gap'],2))+' 格'
        trials.append({'name':name,'test':tag,**r})
        rows.append([name,r['id'],r['other'],'停钟','未受理'if refusals else '已收势',r['paid'],r.get('lost',''),r.get('parked',''),
            r.get('chain',len(r.get('continuation',[]))),r.get('cost',''),tag])
    assert len(rows)==27,len(rows)
    export('活动洞天与停钟旁界','术名 活动界 旁界 旁界时钟 结果 起手耗 当地实伤 主图损血 另行出手回执数 同场契伴实付气血 试场',rows)
    (delivery/'洞天出手.json').write_text(json.dumps(trials,ensure_ascii=False,indent=1))
    checks=[]
    scenes={'crystal':'四向迸光','gloom':'铁墙断光','ridge':'山脊断光','fork':'中空双焰','wheel':'甲片的内外圈',
        'glacier':'冰屏受阻','glass':'火幕前方可行','lake':'水面火幕','wall':'风屏受阻','pane':'风屏前方可行',
        'ground':'来敌未离地','sky':'来敌腾空','pounding':'锤震','closing':'砂板夹击'}
    for tag,r in groups('depth'):
        k=tag.split('-')[-1]
        assert r.get('accepted',True)==(k not in ('glacier','lake','wall','ground'))==(r['paid']>0)
        if 'parked'in r:assert not r['parked']and r['frozen']and r['ended']
        if r.get('onAxis',-1)>=0:
            assert r['onAxis']>0 and r['offAxis']==0 and (r['beyond']>0)==(k in ('crystal','fork'))
        def point(field):return r[field]if r.get(field,-1)>=0 else ''
        checks.append([scenes[k],scene_title(r['mantra']),'拒绝' if not r['paid'] else '受理',r['paid'],point('lost'),
            point('onAxis'),point('offAxis'),point('beyond'),tag])
    assert len(checks)==14
    export('洞天站位与遮挡','试法 术名 起手 实付 主靶实伤 轴上实伤 斜侧或内圈实伤 远侧实伤 试场',checks)
def fractures():
    rows=[]
    for tag,r in groups('fracture'):
        pair=json.loads((p.out/tag/'proof.json').read_text())
        assert len(pair)==2
        measure=[]
        for proof in pair:
            assert proof['castNo']==r['castNo'] and proof['safe']==0 and proof['hurt']>0 and proof['ended']
            events=[(m['Target'],round(m['t'],4),m['HealthLost']) for m in proof['later']]
            assert sum(e[2]for e in events)==proof['hurt']
            measure.append((events,proof['paid'],proof['mask'],proof['placed'],proof['leftGuard'],proof['first'],proof['other']))
            rows.append([scene_title(proof['basis']),'读回现场'if proof['persist']else'原地继续',proof['castNo'],round(proof['cutAt'],3),
                proof['placed'],proof['mask'],proof['leftGuard'],proof['paid'],proof['safe'],proof['hurt'],
                '、'.join(str(e[1])for e in events),tag])
        assert measure[0]==measure[1],(tag,measure)
    assert len(rows)==10
    export('破阵读回','术名 条件 动作号 施法后存档秒 已立数量 断边标记 剩余承力 剩余灵力 缺口一侧损血 完整一侧损血 存档后受击秒 试场',rows)

def clocks():
    rows=[];sides=[];origin=None
    for label,mode,n in [('直接施放','direct',0),('曾读一次','late',1),('曾读两次','twice',2)]:
        t='sideclock-'+mode
        r=answer(t)
        assert len(r['snaps'])==n and r['totalFollow']==2 and len(r['times'])==3 and not r['parked']and r['ended'] and r['frozen']
        for f in r['snaps']:
            assert f['from']==f['after'] and f['flights']==1
        actual=(r['times'],r['hits'],r['net'],r['paid'],r['lost'])
        assert r['lost']==sum(r['hits'])
        if origin is None:origin=actual
        assert origin==actual,(mode,origin,actual)
        fmt=lambda q:'、'.join(str(round(v,4))for v in q)
        rows.append([label,fmt(f['localTime']for f in r['snaps']),fmt(f['pending']for f in r['snaps']),fmt(r['times']),
                 fmt(m['at']for m in r['issued']if 'hurt'in m),fmt(r['hits']),r['lost'],r['paid'],r['net'],r['parked'],'仍停钟',t])
        sides.append(r)
    export('洞天追刃读回','对照 当地存档时刻秒 待发数 当地出手时刻秒 当地受创时刻秒 分次实损 总实损 首付 总耗 主图损血 旁界 试场',rows)
    (delivery/'洞天追刃各拍.json').write_text(json.dumps(sides,ensure_ascii=False,indent=1))


def threads():
    reports={t:answer(t) for t in ('formations','brushes','etching','tempo','catalog','bindings','knaves')}
    rows=[]
    for t,label in [('formations','阵位'),('brushes','法术形体'),('etching','兵器锋纹')]:
        r=reports[t]
        if t=='formations':
            series=r;n=series[0]['paths'];amount=series[0]['checks'];commands=series[0]['positions']
        else:
            series=r.get('results')or r['scores']
            n=r.get('patterns')or r['groups']
            amount=r['samples'];commands=r['commands']
        for i,q in enumerate(series):
            cap=q.get('width')or q['lanes'];active=q.get('threads')or q['workers']
            assert cap==(1,4,8)[i]and(active==1 if cap==1 else active>1)
            rows.append([label,n,amount,commands,cap,active,'与同输入逐一相符',t])
    a,b=reports['catalog'],reports['bindings']
    assert a['total']==861 and a['volumes']==81 and a['compiled']==508 and not a['issues'] and not b['issues']
    assert b['fresh']==796 and b['weapons']==67 and b['emblems']==81 and b['branches']==134
    assert reports['tempo']['count']==70 and not reports['tempo']['failed'] and not reports['knaves']['missed']
    assert reports['etching']['spells']==67 and not reports['etching']['failed']
    export('并行核对','试项 各组数 每轮取样数 笔画或阵位数 同时参与上限 轮内出现的线程编号数 结果 试场',rows)
    (delivery/'装配与并行.json').write_text(json.dumps(reports,ensure_ascii=False,indent=1))
def landing():
    rows=[]
    for tag,r in groups('land'):
        held=tag=='land-wall'
        assert r['parked']==0 and r['frozen'] and r['ended'] and r['lost']>0
        assert bool(r['continuation'])!=held and (r['net']>r['paid'])!=held
        moved=[e for e in r['witness'] if e['kind']in ('Arrived','Pulled') and e['Amount']>0 and e['foot']]
        assert held or tag=='land-fall'or moved,tag
        if held:assert not moved and not r['travel']and any(e['kind']=='Blocked'for e in r['witness'])
        damage=next((e for e in r['witness']if e['kind']=='Damage'),None)
        assert damage
        rows.append([scene_title(r['mantra']),scene_title(r['extra']),'背靠铁墙' if held else '平地',
           damage['point'],damage['foot'],round(moved[0]['Amount'],3)if moved else 0,
           moved[0]['foot']if moved else '',r['paid'],r['net'],len(r['continuation']),r['lost'],tag])
    assert len(rows)==6
    export('收脚与反制','成品 后招 地形 首次实伤触点 受伤时的脚点 首次实移格 收脚处 起手费 总耗 后招放出次数 全程损血 试场',rows)

def pairings():
    import unions,joins
    table=[]
    for key in joins.schools:
        def take(k):return json.loads((p.out/('join-'+key+'-'+k)/'proof.json').read_text())[0]
        x,y=take('without'),take('cast')
        assert x['basis']==y['basis'] and x['aid']==y['aid']and x['ended']and y['ended']
        a,b=folio.spell(y['basis']),folio.spell(y['aid'])
        if key=='walking_post':
            carry=take('save')
            assert x['moves']==0 and y['moves']>0 and carry['moves']>0
            early,result='阵脚不动','机关实移 %.2f 格，读回场 %.2f 格'%(y['maxTravel'],carry['maxTravel'])
        else:early,result=unions.proof(key,x,y,a,b)
        kind={'Borrow':'借法','Post':'阵脚发令','Beat':'逐拍','Relay':'另一路出手','Follow':'接续'}[y['route']]
        table.append([y['title'],kind,a,b,early,result,*[r.get(col)for r in [x,y]for col in ('net','vigor','yao','mana')],key])
    assert len(table)==22
    export('同修实效','成品 方式 起手 辅术 单独或断供 两门在身 单传灵力 单传斗气 单传妖力 单传魔力 同修灵力 同修斗气 同修妖力 同修魔力 试场',table)
if __name__=='__main__':
    options=[roll,lessons,worlds,fractures,flight,clocks,threads,landing,pairings]
    run={f.__name__:f for f in options}
    for step in sys.argv[1:] or run:run[step]()
