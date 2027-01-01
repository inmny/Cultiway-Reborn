"""主图、停钟洞天旁的实战场。出手即冻结主角计划，旁靶只接触当前场内的真判定。"""
import sys
import reprise as p
base=p.script
cases={'ridge':'prism_burst','crystal':'prism_burst','gloom':'prism_burst','closing':'sand_jaws','pounding':'iron_hammer','wheel':'orbit_plate','fork':'forked_flame','sky':'sky_spear','ground':'sky_spear'}
def script(tag):
    mode=tag.split('-')[1]
    seed=base('scene-3-sabre-4-quiet-draw_cut')
    panel=mode in ('wall','pane','lake','glass','glacier')
    basis={'wall':'wind_curtain','pane':'wind_curtain','lake':'fire_curtain','glass':'fire_curtain','glacier':'ice_screen'}.get(mode,cases.get(mode))
    seed=seed.replace('var mantra="v4.draw_cut";','var mantra="v4.'+basis+'";')
    seed=seed.replace('Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);',"""
var waiting=(IDictionary)Read(battle,"Recovery");
waiting[rider.id]=(double)Read(time,"LocalTime")+.01d;
waiting[enemy.id]=(double)Read(time,"LocalTime")+12d;
Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);""")
    seed=seed.replace('var phase=new List<string>();','''Put(local,"Next",(double)Read(time,"LocalTime")+12d);
Check((string)Read(shot,"ability")==mantra,"不是本人试招 "+Read(shot,"ability"));
var phase=new List<string>();''')
    if mode in ('crystal','gloom','ridge'):
        # 敌人和施术者脚点都向北挪四成格。北向画线仍能到达一整格墙背后的第三个靶。
        seed=seed.replace('(Vector3)Call(space,"GetTileCenter",start);','(Vector3)Call(space,"GetTileCenter",start)+Vector3.up*.41f;')
    if mode=='sky':
        seed=seed.replace('(Vector3)Call(space,"GetTileCenter",start);','(Vector3)Call(space,"GetTileCenter",start)+Vector3.forward*(who==enemy?.83f:0);')
    if mode=='wheel':
        seed=seed.replace('Join(enemy,16*32+15)','Join(enemy,16*32+16)')
        seed=seed.replace('var enemy=PartnerAt(1,0);','''var enemy=Human(GroundAt(1,0),1,"问甲").Base;enemy.addTrait("super_health");
enemy.setStatsDirty();enemy.updateStats();enemy.setHealth(enemy.getMaxHealth());enemy.addTrait("madness");''')
    if mode in ('gloom','ridge'):
        seed=seed.replace('Call(space,"PublishTerrain");','''Call(grid,"SetTile",17*32+15,Activator.CreateInstance(tileType,new object[]{TileLibrary.soil_low.id,TopTileLibrary.wall_iron.id}));
    Call(space,"PublishTerrain");''')
    if mode=='ridge':seed=seed.replace('TileLibrary.soil_low.id,TopTileLibrary.wall_iron.id','TileLibrary.mountains.id,null')
    s='''
Vector3 mark=(Vector3)Read(to,"Foot"),startFoot=(Vector3)Read(from,"Foot");
bool foeSide=!(bool)Read(from,"Friendly");
object TestDummy(Vector3 at)=>Call(scene,"Add",at,foeSide,"human",420);
object near=null,diagonal=null,far=null;
'''
    if mode in ('crystal','gloom','ridge'):
        s+='''
near=TestDummy(mark+Vector3.down*.96f);
diagonal=TestDummy(mark+new Vector3(.68f,-.72f));
far=TestDummy(mark+Vector3.up*1.18f);
'''
    if mode=='wheel':
        # 同一次绕身中，内外圈的站位固定，不把人挪到甲片上。
        s+='''
near=TestDummy(startFoot+new Vector3(0,2.82f));
diagonal=TestDummy(startFoot+new Vector3(0,-1.36f));
far=TestDummy(startFoot+new Vector3(0,3.95f));
'''
    if mode=='fork':
        s+='''
near=TestDummy(startFoot+new Vector3(2.11f,.81f));
far=TestDummy(startFoot+new Vector3(2.11f,-.81f));
diagonal=TestDummy(startFoot+new Vector3(2.93f,0f));'''
    seed=seed.replace('var team=Read(space,"Combat");',s+'\nvar team=Read(space,"Combat");')
    seed=seed.replace('var marks=new{other,','''int Loss(object body)=>body==null?-1:420-(int)Read(body,"Health");
var marks=new{start=startFoot.ToString(),mark=mark.ToString(),onAxis=Loss(near),offAxis=Loss(diagonal),beyond=Loss(far),wall=Call(scene,"Wall",new Vector2Int(15,17)),other,''')
    test={
        'crystal':'marks.lost>0&&marks.onAxis>0&&marks.offAxis==0&&marks.beyond>0&&!(bool)marks.wall',
        'ridge':'marks.lost>0&&marks.onAxis>0&&marks.offAxis==0&&marks.beyond==0&&!(bool)marks.wall&&phase.Any(v=>v.StartsWith("Obstacle"))',
        'gloom':'marks.lost>0&&marks.onAxis>0&&marks.offAxis==0&&marks.beyond==0&&(bool)marks.wall&&phase.Any(v=>v.StartsWith("Obstacle"))',
        'fork':'marks.lost==0&&marks.onAxis>0&&marks.offAxis==0&&marks.beyond>0',
        'wheel':'marks.lost>0&&marks.onAxis>0&&marks.offAxis==0&&marks.beyond==0',
    }.get(mode,'marks.lost>0')
    if panel:
        if mode in ('wall','lake','glacier'):
            # 正中落在干土上，离中心两格处的挡面则跨过铁墙或浅水。
            tile="TileLibrary.shallow_waters.id,null" if mode=='lake' else "TileLibrary.soil_low.id,TopTileLibrary.wall_iron.id"
            seed=seed.replace('Call(space,"PublishTerrain");',f'Call(grid,"SetTile",18*32+15,Activator.CreateInstance(tileType,new object[]{{{tile}}}));Call(space,"PublishTerrain");')
        seed=seed[:seed.index('Check((bool)Call(team,"UseHandle"')]+'''
bool accepted=(bool)Call(team,"UseHandle",local,to,ability,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData),null,null);
float paid=energy-Energy(owner,1);
var probe=new{mantra,accepted,paid,held=ActiveAbilityService.ResolveControlState(owner,ability).BlockReason.ToString(),
    mark=mark.ToString(),origin=startFoot.ToString(),wall=Call(scene,"Wall",new Vector2Int(15,18))};
Check('''+('accepted&&paid>0' if mode in ('pane','glass') else '!accepted&&paid==0')+''',"挡面破地 "+Newtonsoft.Json.JsonConvert.SerializeObject(probe));
return probe;
'''+seed[seed.index('}catch(Exception detail)'):]
        return seed
    if mode=='ground':
        return seed[:seed.index('Check((bool)Call(team,"UseHandle"')]+"""
bool accepted=(bool)Call(team,"UseHandle",local,to,ability,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData),null,null);
Check(!accepted&&energy==Energy(owner,0)&&hp==enemy.getHealth(),"未离地仍受理 "+accepted+" 用掉 "+(energy-Energy(owner,0)));
return new{mantra,accepted,paid=energy-Energy(owner,0),lost=hp-enemy.getHealth()};
"""+seed[seed.index('}catch(Exception detail)'):]
    # 记录实战里的脚位与飞行高度，供诊断同地格有人蹲伏、腾空或提前落地的情况。
    seed=seed.replace('var phase=new List<string>();',"""
var phase=new List<string>();
var sightings=new List<object>();
void Witness(){
 if (sightings.Count>=32) return;
 var parts=(IEnumerable)Read(Read(shot,"runner"),"Parts");
 foreach (var part in parts){
    var display=Read(part,"Frame");
    sightings.Add(new{at=(double)Read(time,"LocalTime"),foe=Read(to,"Foot").ToString(),height=Read(to,"Height"),
        tip=Read(display,"Position").ToString(),axis=Read(display,"Forward").ToString(),
        aim=Read(display,"Aim").ToString(),size=Read(display,"ContactSize").ToString(),actual=Read(display,"Size").ToString()});
 }
}
""")
    seed=seed.replace('await Game.WaitUntil(()=>(double)Read(time,"LocalTime")>=until&&((bool)Read(shot,"Ended")||(double)Read(time,"LocalTime")>until+24),2700);',"""
await Game.WaitUntil(()=>{Witness();return (double)Read(time,"LocalTime")>=until&&((bool)Read(shot,"Ended")||(double)Read(time,"LocalTime")>until+24);},2700);""")
    seed=seed.replace('var marks=new{start=', 'var marks=new{sightings,start=')
    return seed.replace('paid>0&&marks.lost>0&&marks.parked','paid>0&&'+test+'&&marks.parked')
if __name__=='__main__':
    p.record.script=script
    p.run(sys.argv[1:] or ['depth-'+key for key in cases])
