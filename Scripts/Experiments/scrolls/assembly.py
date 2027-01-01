"""真实的多对多选招。视频的两排分别对应左、右队，术名和余血按在场日志滚动。"""
import sys, json, subprocess
from pathlib import Path
import duels, bouts, findings, replay
p=duels.p
choices={
    'ford':(0,'六脉争渡','sabre mind sword astral body mirage',3.27),
    'crossing':(0,'六脉争渡 · 追至洞前','sabre mind sword astral body mirage',3.27),
    'spire':(32,'八院斗法','defence summoning arcana telepathy elements evocation necromancy alteration',3.74)
}
def script(tag):
    _,name,seed=tag.split('-')
    i,title,order,reach=choices[name]
    n,a,b=duels.roster[i]
    first,second,*rest=order.split()
    ready=duels.script(f'fight-{i}-{first}-{second}-0-6.27-{seed}-shore-steady-clans')
    ready=ready.replace(duels.master([first,second]),duels.master(order.split()))
    start=ready.index(' foreach(var p in new[]{left,right})')
    stop=ready.index('}finally{',start)
    main=(p.here/'assembly.inc').read_text()
    main=main.replace('__POWER__','a.setMana(a.getMaxMana());'if n==11 else 'p.GetCultisys<Xian>().wakan=5000;')
    main=main.replace('__REACH__',str(reach)).replace('__DURATION__','2100' if name=='crossing' else '315')
    deck=duels.books[n].split()
    main=main.replace('__SEATS__',','.join(str(deck.index(q))for q in order.split()))
    # 录制相机完成渲染后、归还目标纹理前，读回屏幕落点。只供播放器选人查看。
    source=ready[:start]+main+ready[stop:]
    source=source.replace('void RecordFrame(string path){','Action sight=null;\nvoid RecordFrame(string path){')
    return source.replace('camera.Render();','camera.Render();sight?.Invoke();')
def tag(name):return f'assembly-{name}-8571'
def read(name):
    root=p.out/tag(name)
    succeeded=findings.answer(root.name)
    d=json.loads((root/'duel.json').read_text())
    assert d['frameNo']==succeeded['frameNo']and d['sample'][-1]==succeeded['final']
    assert all('fieldPoints'in s for s in d['sample'])
    actors=d['learned'];total=len(actors)
    names={**bouts.lexicon(),**d['titleByKey']}
    mapping={v['actor']:i for i,v in enumerate(actors)}
    log=[]
    for e in d['actions']+d['weapon']:
        code=e.get('Definition')or e.get('AbilityId')
        if code and not code.endswith('.Stroke')and code in names and e['actor']in mapping:
            log.append(dict(at=round(e['t'],3),side=mapping[e['actor']],key=code,label=names[code]))
    log.sort(key=lambda m:m['at'])
    assert len(d['sample'])==d['frameNo'] and abs(d['elapsed']-d['frameNo']/20)<.17
    import chronicles
    assert not chronicles.outdated(d) and total==len(mapping)
    assert all(len(s['points'])==len(s['hp'])==total for s in d['sample'])
    members=[]
    ending=d['sample'][-1]
    for i,who in enumerate(actors):
        assert who['max']==who['health'] and set(who['verified'])<=set(who['skills'])
        used=[s['key'] for s in log if s['side']==i]
        picked=list(dict.fromkeys(v for v in used if v in who['verified']))
        members.append(dict(key=who['school'],title=findings.schools[who['school']],rank=bouts.reel.level_names(who['school'])[-1],
               nativeCast=picked,health=who['health'],max=who['max'],unit=who['actor'],
               learned=[names.get(v,v) for v in who['verified']],used=list(dict.fromkeys(names.get(v,v) for v in used)),left=ending['hp'][i]))
    status=['两队皆倒','甲胜','乙胜','脱战'if d['departed']else'未决'][ending['alive']]
    print(name,round(d['elapsed'],2),status,[f"{x['title']} {x['left']}/{x['max']} 出{len(x['nativeCast'])}式" for x in members])
    return root,d,log,members,status

def overview(signs,d,members,marks):
    """原片下沿显示开战地和两队的方位。画面外的角色可以在小图上找回。"""
    rows=d['sample']
    assert min(s['lens'] for s in rows)>0 and max(s['lens'] for s in rows)<14
    count=len(rows)
    pace=d['fps']
    end=count/pace
    cmap=['80decb','f6b57d']
    signs.bar(18,831,0,end,266,60,'172f32')
    signs.text(29,838,0,end,'全  场',17,'e1c88f')
    signs.text(29,866,0,end,'北 ↑',17,'91b2ae')
    signs.text(1004,832,0,end,'近 景',18,'94b4a8')
    signs.text(1004,862,0,end,'格数',18,'94b4a8')
    def active(s):
        return [(i,x,y)for i,(x,y)in enumerate(zip(s['fieldPoints'][::2],s['fieldPoints'][1::2])) if s['hp'][i]]
    def extent(s):
        points=active(s)
        if not points:return 0,0,.52
        u=[x for i,x,y in points]
        v=[y for i,x,y in points]
        return (min(u)+max(u))*.5,(min(v)+max(v))*.5,min(7.25,171/max(1,max(u)-min(u)),47/max(1,max(v)-min(v)))
    def name(i):return ['甲','乙'][i%2]+str(i//2+1)+' '+members[i]['title']
    cx,cy,step=extent(rows[0])
    for f in range(0,count,3):
        r=rows[f]
        x,y,q=extent(r)
        cx+=.69*(x-cx)
        cy+=.69*(y-cy)
        step=min(q,step*1.031)
        start=f/pace
        stop=min(end,(f+3)/pace)
        # 小图自适应缩放，墨点每三帧取一次实录。
        a=r['chosen'];b=r['previous']
        px,py=178,861
        def pos(x,y):
            return min(277,max(86,round(px+(x-cx)*step))),min(885,max(836,round(py-(y-cy)*step)))
        def on(u):return u>=0 and r['hp'][u]>0
        pair=[i for i in (a,b)if on(i)]
        for slot,i in enumerate(pair):
            signs.text(1070+99*slot,832,start,stop,name(i),min(18,93//len(name(i))),cmap[i%2])
        if len(pair)==2:
            def foot(i):return r['fieldPoints'][i*2:i*2+2]
            delta=sum((j-k)**2 for j,k in zip(foot(a),foot(b)))**.5
            signs.text(1070,862,start,stop,'相距 %.1f'%delta,18,'f7edc7')
        else:signs.text(1070,862,start,stop,'余波',18,'f7edc7')
        for i,u,v in sorted(active(r),key=lambda p:p[0]in pair):
            qx,qy=pos(u,v)
            if i in pair:signs.bar(qx-5,qy-5,start,stop,11,11,'e1c873',1)
            signs.bar(qx-4,qy-4,start,stop,9,9,'0f2227',2)
            signs.bar(qx-3,qy-3,start,stop,7,7,cmap[i%2],3)
            for j in range(f,min(count,f+3)):
                if marks[i][j]==0 and rows[j]['hp'][i]>0:
                    marks[i][j]=-(qy*1280+qx)
    assert all((p!=0)==(s['hp'][i]>0)for i,path in enumerate(marks)for s,p in zip(rows,path))

def render(name):
    root,d,log,members,status=read(name)
    count=d['frameNo'];fps=d['fps'];end=count/fps;size=len(members)//2
    assert fps==20 and len(members)==size*2 and log
    import film
    assert film.available(root,0,count),root
    title=choices[name][1]
    rel=Path('19-合参斗法/crossing')/f'{name}-duel.mp4'
    dest=bouts.export/rel
    metadata=bouts.reel.parts/rel.with_suffix('.json')
    metadata.parent.mkdir(parents=True,exist_ok=True)
    dest.parent.mkdir(parents=True,exist_ok=True)
    signs=replay.Signs()
    signs.text(640,7,0,end,'诸 天 万 法',18,'bedfd4',8)
    signs.text(640,30,0,end,title,30,'ecc382',8,'Head')
    signs.text(640,71,0,end,'甲阵    对    乙阵',19,'d8cbae',8)
    signs.text(640,833,0,end,'两阵自上而下排定  ·  预置所学与敌意  ·  满血开战  ·  原速',21,'bdd4cb',8)
    last=min(end-.62,d['decided'] if d['decided']>0 else end-1.57)
    signs.text(640,866,0,last,'上栏随实战记录各人气血与最近一招',19,'c6c5ae',8)
    signs.text(640,862,last,end,status,25,'ffdf9a',8,'Head')
    for i,who in enumerate(members):
        right=i%2
        col=['80decb','f6b57d'][right]
        y=(12 if size==3 else 3)+(i//2)*(30 if size==3 else 25)
        def label(x,begin,until,words,px,color,side=7):
            signs.text(1280-x if right else x,y,begin,until,words,px,color,16-side if right else side)
        label(19,0,end,['甲','乙'][right]+str(i//2+1),20,col)
        label(63,0,end,who['title'],min(22,117//len(who['title'])),'fff3dc')
        signs.bar(1280-191-98 if right else 191,y+9,0,end,98,5,'365354')
        changes=[]
        for j,s in enumerate(d['sample']):
            hp=s['hp'][i]
            if not changes or changes[-1][1]!=hp:changes.append((j/fps,hp))
        for j,(begin,hp)in enumerate(changes):
            until=changes[j+1][0] if j+1<len(changes)else end
            w=round(98*min(1,max(0,hp)/who['max']))
            signs.bar(1280-191-w if right else 191,y+9,begin,until,w,5,col,2)
            label(360,begin,until,hp if hp else '离场',20,'fff4df' if hp else 'c09785',9)
        own=[e for e in log if e['side']==i and 0<=e['at']<end]
        for j,e in enumerate(own):
            until=min(own[j+1]['at'] if j+1<len(own)else end,e['at']+2.2)
            label(385,e['at'],until,e['label'],min(21,175//len(e['label'])),col)
    marks=[list(row)for row in zip(*(e['points']for e in d['sample']))]
    for point in marks:assert any(point),name
    overview(signs,d,members,marks)
    bouts.encode(root,signs,dest,count)
    metadata.write_text(json.dumps(dict(school='sparring',title=title,kind='合阵斗法',mode='duel',file=rel.as_posix(),section=19,
         size=[1280,900],total=count,frames=count,vs=members,log=log,seed=d['seed'],source=root.name,status=status,setup='满血开战',
         scenario=[f'每队 {size} 人','开场甲左乙右','各列从上往下排','全场图随两阵位置缩放','下栏列出跟拍人物和相距格数'],alternate='assembly',bonus=True,match=50+list(choices).index(name),
         duration=end,shots=[],places=marks),ensure_ascii=False,separators=(',',':')))
    print(title,end,'秒',len(log),'次出手',flush=True)
    return [[title,status,end,['甲','乙'][i%2]+str(i//2+1),who['title'],who['rank'],who['max'],who['left'],len(who['learned']),
         len(who['nativeCast']),'、'.join(who['used']),d['seed'],rel.as_posix()]for i,who in enumerate(members)]

if __name__=='__main__':
    what,*items=sys.argv[1:]
    if what=='take':
        p.record.script=script
        for name in items or choices:p.run([tag(name)],timeout=2700 if name=='crossing' else 600)
    elif what=='render':
        rows=[r for key in items or choices for r in render(key)]
        if not items:findings.export('两阵交手','战场 结局 秒 位置 门路 境界 初始气血 剩余气血 已授门数 用过本门招数 实际出手 种子 录像',rows)
    elif what=='report':
        for key in items or choices:read(key)
    else:raise ValueError(what)
