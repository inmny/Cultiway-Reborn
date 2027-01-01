"""比对地裂的实际落点、两个止点和两侧的受击者。复用同一块岸，受阻组只换一排地。"""
import json,sys
import appendix,side_by_side,findings,turns
p=appendix.p
aims={**{k:v[-1] for k,v in turns.directions.items()},'water':'北接浅滩','wall':'南抵铁墙'}
def script(tag):
    variant=tag.split('-')[1]
    facing=variant if variant in turns.directions else 'east'
    scene=appendix.testbed('post-tile-104-'+facing)
    scenario={'water':'2','wall':'-2'}.get(variant,'0')
    start='''
        var lineOfStrike=Vector2.Perpendicular(sightLine);
        var ledge=__LEDGE__;
        if(ledge!=0)for(int x=-2;x<=2;x++){
           var cell=Tile(point+Vector2.right*x+lineOfStrike*ledge);
           if(ledge>0)cell.setTileTypes(TileLibrary.shallow_waters,null,true);
           else cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.wall_iron,true);
        }
        var ends=new[]{Make(point-lineOfStrike*4.23f,Actors.Gui.id),Make(point+lineOfStrike*4.23f,Actors.Gui.id)};
        foreach(var end in ends){
          end.setKingdom(target.kingdom);
          caster.addAggro(end);end.addAggro(caster);
        }
        var edgeReadings=new List<object>();
        var sideIds=ends.Select(x=>x.id).ToArray();
        for(int iWatch=0;iWatch<6;iWatch++)await Game.NextFrame();
        foreach(Actor end in ends)Place(end,end.current_position);
'''
    marker='        if(orbitPlate)caster.setFlip(sightLine.x>=0);'
    assert scene.count(marker)==1
    scene=scene.replace(marker,start.replace('__LEDGE__',scenario)+marker)
    marker='double age = World.world.getCurWorldTime() - started;'
    probe='''
            if(Read(cast,"Visuals")is object painting&&Read(painting,"echoes")is System.Collections.IEnumerable echoes){
                foreach(object brush in echoes){
                    if((Read(brush,"Pattern")as Delegate)?.Method.Name!="FireFault")continue;
                    object pose=Read(brush,"Pose");
                    var end=(Vector2)Read(pose,"Section");
                    var toe=(Vector2)Read(pose,"At");
                    var x=(Vector2)Read(pose,"X");
                    var y=(Vector2)Read(pose,"Y");
                    edgeReadings.Add(new{age,left=end.x,right=end.y,error=Vector2.Distance(toe,point),
                       side=Vector2.Dot(x,lineOfStrike),wide=y.magnitude});
                }
            }
'''
    assert scene.count(marker)==1
    return scene.replace(marker,marker+probe).replace('releasedControl=!HoldsMovement(caster),',
      'releasedControl=!HoldsMovement(caster),edgeReadings,sideIds,ledge,')
def read(name):
    path,r=side_by_side.read('scarp-'+name)
    changes=r['edgeReadings']
    main=r['subject']
    touches=[m['target']for m in r['marks']if m['action'].startswith('V4 Damage') and m['hp']>0]
    y=[main,*r['sideIds']]
    hits=[touches.count(v)for v in y]
    first=changes[0]if changes else {}
    print(name,hits,len(changes),first)
    assert changes and max(c['error'] for c in changes)<.001 and min(c['side'] for c in changes)>.999
    assert all(abs(c[k]-first[k])<.001 for k in ('left','right','wide')for c in changes)
    assert hits==[1,int(name!='wall'),int(name!='water')],(name,hits)
    assert (-first['left']>4.23)==(name!='wall')and(first['right']>4.23)==(name!='water')
    assert r['tier']==r['practiced']==2 and r['id']=='v4.flare_crack'
    return (path,r,aims[name],f"触及 {sum(hits)} 人 · 实伤 {r['loss']}"),[aims[name],first['error'],round(first['left'],3),
       round(first['right'],3),round(first['wide'],3),*hits,r['loss'],path.name]
if __name__=='__main__':
    action,*some=sys.argv[1:]
    if action=='take':
        p.record.script=script;p.run('scarp-'+q for q in some or aims)
    else:
        results={k:read(k) for k in some or aims}
        if action=='render':
            for key,title,where in [('fault_banks','火裂 · 断于水岸与铁墙',['east','water','wall']),('fault_five','火裂 · 五方起地',turns.directions)]:
                pieces=[results[n][0]for n in where]
                assert len({(tuple(q['home']),q['camera'],q['rise'],q['pan']) for path,q,*_ in pieces})==1
                if key=='fault_banks':assert len({tuple(q['goal']) for path,q,*_ in pieces})==1
                side_by_side.comparison(key,title,'金丹 · 两端各站一人','obstacles',pieces)
            findings.export('火裂与地脚','来向 中线偏移 负端 正端 半宽 中央受伤次数 负端受伤次数 正端受伤次数 实伤 试场',[x[1]for x in results.values()])
