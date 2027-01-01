"""只转瞄准和来敌，不旋转录像。演员真身站定，同一招沿五个来向重新施放。"""
import json,math,sys
from pathlib import Path
import stage,side_by_side,reel,findings,precursor
p=reel.p
sights={
  'flame':('post-sabre-5',1.75,11.53,.44),
  'hilt':('post-sabre-1',1.71,6.42,.59),
  'banks':('post-sabre-13',6.10,10.86,.79),
  'sleeve':('words-sabre-11-w1',6.10,11.43,1.77),
  'cut':('post-sabre-17',6.10,13.71,.96),
  'thread':('post-mind-18',6.10,9.68,1.24),
  'army':('post-hostility-11',6.10,11.67,2.41),
  'brazier':('post-elixir-11',6.10,11.61,2.23),
  'fresco':('post-landscape-11',6.10,11.74,2.31),
  'cup':('post-tea-11',6.10,12.85,1.29),
  'flight':('post-plume-11',6.10,12.36,1.76),
  'coil':('post-tails-11',1.71,10.43,1.71),
  'hook':('post-talon-12',1.71,7.62,1.16),
  'channel':('post-evocation-18',6.10,12.69,.77),
  'fist':('post-vitality-17',6.10,13.69,1.216),
  'flag':('post-company-17',1.71,11.27,2.04),
  'shoe':('post-body-14',4.16,9.41,1.63),
  'slip':('post-knmaul-15',3.72,11.49,.48),
  'crack':('post-tile-135',2.05,8.48,.91),
  'kiln':('post-elixir-7',4.16,9.63,1.18),
  'star':('post-astral-4',4.16,9.88,2.24)
}
directions={'north':(0,1,'正北'),'south':(0,-1,'正南'),'slope':(.6,.8,'斜向东北'),'west':(-1,0,'正西'),'east':(1,0,'正东')}
def script(tag):
    if tag.startswith('ford-'):
        width=tag.split('-')[1]
        src=stage.bank(p.capture('post-landscape-4'))
        src=src.replace('int streamWidth=3;',f'int streamWidth={width};')
        if tag.endswith('south'):
            src=src.replace('bool downstream=true;','bool downstream=false;').replace('origin=center-Vector2.right*2.8f;','origin=center-Vector2.up*2.8f;')
        check='''
     Check(notes!=null,"落板时没记下实桥两端");
     var bankFrom=(Vector2)Read(notes,"Start");
     var bankTo=(Vector2)Read(notes,"End");
     var axis=(bankTo-bankFrom).normalized;
     Check(bridgeTiles==__WIDTH__&&Math.Abs(Vector2.Distance(bankFrom,bankTo)-bridgeTiles)<.01f,"水程与实物不符");
     for(int step=0;step<bridgeTiles;step++){
       var toe=bankFrom+axis*(step+1);
       Check(Vector2.Distance(toe,new Vector2(bridge[step]%MapBox.width+.5f,bridge[step]/MapBox.width+.5f))<.001f,"桥板未落在路上");
     }
     span=new[]{bankFrom.x-center.x,bankFrom.y-center.y,bankTo.x-center.x,bankTo.y-center.y};
'''.replace('__WIDTH__',width)
        stamp='   }\n   if(!ended||!'
        assert src.count(stamp)==1
        # 术散就会释放交割记录。桥仍在世界里，作画的两端应在落板时记下。
        snap='    if(capture&&map.getCurWorldTime()-began>=(frameNo-start)*.05)Collect();'
        assert src.count(snap)==1
        src=src.replace('Config.paused=false;int frames=0;', 'object notes=null;Config.paused=false;int frames=0;').replace(
            snap,'''    if(notes==null&&Call(spell,"ReadPulse",0)is object value&&Convert.ToSingle(Read(value,"Delivered"))>0)notes=value;
'''+snap)
        return src.replace('int bridgeTiles=0;','int bridgeTiles=0;float[] span=null;').replace(
            stamp,check+stamp).replace('var row=new{bridgeTiles,','var row=new{span,bridgeTiles,')
    if tag=='circle-foot':
        return stage.bank(p.capture('ranks-astral-5')).replace('point=center-Vector2.right*1.65586f;','')
    _,key,where=tag.split('-')
    task,gap,rise,offset=sights[key]
    dx,dy,caption=directions.get(where,directions['east'])
    school=task.split('-')[1]
    if school=='tile':
        import appendix
        source=appendix.testbed(task+'-'+where)
        assert 'var sightLine=' in source
        import re
        title=p.catalog()['originals'][re.search(r'\(id: "(v4\.\w+)", aim:',source)[1]]['title']
        source=re.sub('var sightLine=[^;]+;',f'var sightLine=new Vector2({dx}f,{dy}f);',source)
        source=source.replace('results.Add(new{sample.school,','results.Add(new{title="'+title+'",net=initial-owner.GetCultisys<Xian>().wakan,setup=new[]{casterStart.x-source.x,casterStart.y-source.y,targetStart.x-source.x,targetStart.y-source.y},sample.school,')
        return source
    if school in p.shoot.schools:
        producer=p.record.script
        try:
            precursor.enable()
            source=stage.bank(precursor.script(task))
        finally:p.record.script=producer
    else:source=stage.bank(p.capture(task))
    if school in p.arms.melee:
        source=source.replace('var home=center-Vector2.right*1.89f;','var home=center;').replace(
            'var spot=home+new Vector2(x,y);',f'x={dx}f*{gap}f;y={dy}f*{gap}f;var spot=home+new Vector2(x,y);')
        source=source.replace('lookAt=center+Vector2.up*rise;lens=view;',f'view={rise}f;rise={offset}f;lookAt=center+Vector2.up*rise;lens=view;')
        source=source.replace('int start=frameNo;int hp=','var setup=new[]{actor.current_position.x-center.x,actor.current_position.y-center.y,target.current_position.x-center.x,target.current_position.y-center.y};int start=frameNo;int hp=')
        return source.replace('var row=new{school,slot,tier,','var row=new{setup,school,slot,tier,')
    # 同心地面和等距的接触过程。火镰的窄道另加一格铁墙，目标仍站在原位置。
    anchor='center'
    wall=''
    if where in ('clear','wall'):
        assert key=='flame'
        gap=1.96
        anchor='center-Vector2.right*.99f'
        if where=='wall':
            wall='GroundAt(0).setTileTypes(TileLibrary.soil_low,TopTileLibrary.wall_iron,true);'
    mark='  var person=Adept(i,tier);'
    assert mark in source
    source=source.replace(mark,f'''  framed={rise}f;upward={offset}f;
  lookAt=center+Vector2.up*upward;lens=framed;Lock(camera);
  for(int xx=-10;xx<=10;xx++)for(int yy=-10;yy<=10;yy++){{
      if(xx*xx+yy*yy>104)continue;
      var foot=GroundAt(xx,yy);
      if(foot.hasBuilding())foot.building.removeBuildingFinal();
      foot.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
  }}
  map.buildings.checkContainer();{wall}
  var bearing=new Vector2({dx}f,{dy}f);
'''+mark)
    mark='var handle=ResolveMove(person,id);'
    assert mark in source
    source=source.replace(mark,f'''  origin={anchor};
  point=origin+bearing*{gap}f;
  Stay(a,origin);Stay(b,point);a.checkFlipAgainstTargetPosition(point);
'''+mark,1)
    source=source.replace('action=x.Phase,hp=x.HealthLost,target=x.Target}', 'action=x.Phase,hp=x.HealthLost,target=x.Target,point=new[]{x.Point.x-center.x,x.Point.y-center.y,x.Height}}')
    return source

def name(key,where):return 'bearing-'+key+'-'+where
def routes(keys=()):
    if not keys:yield 'circle-foot';yield from crossings
    for k in keys or sights:
        for axis in directions:yield name(k,axis)
        if k=='flame':
            for axis in ('wall','clear'):yield name(k,axis)
def missing(tag):
    f=p.out/tag/'proof.json'
    if not f.is_file():return True
    a=json.loads(f.read_text())
    count=4 if tag=='circle-foot'else 1
    return len(a)!=count or any(not reel.audit.gaps.passed(r) for r in a)
crossings=('ford-1','ford-2','ford-3','ford-3-south')
def banks(render):
    grid=[]
    for item in crossings:
        d,r=side_by_side.read(item)
        x,y,u,v=r['span']
        length=r['bridgeTiles']
        assert length==int(item.split('-')[1]) and math.hypot(u-x,v-y)==length
        print(item,r['span'],r['net'])
        grid.append((d,r,str(length)+' 格浅水',('南北' if v!=y else '东西')+' · 全段可通'))
    if render:side_by_side.comparison('turn_span','画桥 · 朱栏沿墨落','金丹 · 按实桥铺板','obstacles',grid)

def foot(render):
    # 先对齐同一轮的固定地面，再用战斗中原有的刃口换算。两组中敌我所在处完全相同。
    key='v4.moon_crescent'
    main=reel.collect()
    origin=main['post'][key]
    frames=[]
    for follow in (False,True):
        for i,title in enumerate(reel.level_names('astral')):
            d,r=origin if i==2 else side_by_side.read('circle-foot',i-(i>2))if follow else main['ranks'][key,i]
            assert r['id']==key and r['practiced']==i and r['setup'][:4]==origin[1]['setup'][:4]
            if not follow:assert abs(r['setup'][4]-origin[1]['setup'][4])<.001
            if follow:assert any('Damage ·'in m['action'] for m in r['marks']),title
            loss=sum(m['hp']for m in r['marks']if 'Damage ·'in m['action'])
            frames.append((d,r,title+' · '+('照脚点'if follow else'定圆心'),'实伤 '+str(loss) if loss else '未伤人'))
    print('伏月',[(q[2],round(q[1]['setup'][4],2),q[3])for q in frames])
    if render:side_by_side.comparison('turn_crescent','伏月 · 空心刃带','定圆心与按刃口瞄准','obstacles',frames)

def run(keys,render=False):
    if not keys:foot(render);banks(render)
    rows=[]
    def shot(k,where,angle):
        d,t=side_by_side.read(name(k,where))
        distance=sights[k][1]if where in directions else 1.96
        delta=t['setup'];dx=delta[2]-delta[0];dy=delta[3]-delta[1]
        expect=directions.get(where,directions['east'])
        assert abs(dx-expect[0]*distance)<.014 and abs(dy-expect[1]*distance)<.014, (k,delta)
        hit=[m for m in t['marks'] if 'Damage ·' in m['action']]
        obstacle=[m for m in t['marks'] if 'Obstacle ·' in m['action']]
        launch=[m['t'] for m in t['marks'] if 'Released ·' in m['action']]
        note=f"命中 {len(hit)} 次 · 实伤 {sum(m['hp'] for m in hit)}" if hit else '无实伤'
        if obstacle:note='遇阻 · '+note
        rows.append([t['title'],angle,distance,t['camera'],t['rise'],t['tier'],t['paid'],t['net'],launch[0],
            len(hit),sum(m['hp'] for m in hit),len(obstacle),t['id'],d.name])
        print(t['title'],angle,note,d.name)
        return d,t,angle,note
    for k in keys or sights:
        pieces=[shot(k,v,desc) for v,(_,_,desc) in directions.items()]
        row=pieces[0][1]
        assert len({(r['id'],r['paid'],r['tier'],r['camera'],r['rise'])for _,r,*_ in pieces})==1,k
        if render:
            heading='五向出手'if k!='sleeve'else'法相五向出手'
            side_by_side.comparison('turn_'+k,row['title']+' · '+heading,reel.level_names(row['school'])[row['tier']]+' · 同距同位','obstacles',pieces)
        if k=='flame':
            pair=[shot(k,kind,label)for kind,label in [('clear','平地'),('wall','隔一格铁墙')]]
            x,y=[q[1]for q in pair]
            assert x['setup']==y['setup']and x['id']==y['id'] and x['paid']==y['paid']
            assert any('Damage ·'in m['action'] for m in x['marks'])
            assert not any('Damage ·'in m['action'] for m in y['marks'])and any('Obstacle ·'in m['action'] for m in y['marks'])
            if render:side_by_side.comparison('turn_wall','火镰 · 隔墙收刃','金丹 · 同一地格换墙','obstacles',pair)
    if render and not keys:
        findings.export('方向与火镰受阻','术名 朝向 距离格 镜头半高 视点抬高 阶次 起手实付 净耗 离手秒 实伤次数 实伤之和 遇阻次数 术式编号 试场',rows)

if __name__=='__main__':
    action,*keys=sys.argv[1:]
    if action in ('take','fix','pick'):
        p.record.script=script
        p.run(keys if action=='pick' else (t for t in routes(keys)if action=='take'or missing(t)))
    elif action in ('report','render'):run(keys,action=='render')
    else:print([t for t in routes(keys)if missing(t)])
