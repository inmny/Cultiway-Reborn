"""同一借势谱在活动洞天寻水，主图、旁界、镜头内外都可能另有水源。"""
import sys,json
import reprise as p,findings
base=p.script
cases=['dry','pool','edge','recede','quench']
def script(tag):
    condition=tag.split('-')[-1]
    src=base('scene-3-mind-4-quiet-thread_pull')
    src=src[:src.index('var mantra="v4.thread_pull";')]
    src=src.replace('Join(rider,16*32+13);','''// 让主图和停钟世界同号地块都有水。试场的水只用本层地形，不往预览素材表里填字。
var mainTile=map.GetTile(18,16);
mainTile.setTileTypes(TileLibrary.shallow_waters,null,true);
var otherRoom=Call(worlds,"Get",other);
var otherGrid=Read(otherRoom,"Grid");
object River()=>Activator.CreateInstance(tileType,new object[]{"shallow_waters",null});
object Bank()=>Activator.CreateInstance(tileType,new object[]{"soil_low","grass_low"});
int waterCell=16*32+18;
Call(otherGrid,"SetTile",waterCell,River());
Call(otherRoom,"PublishTerrain");
Join(rider,16*32+13);''')
    src=src.replace('Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);','''var waits=(IDictionary)Read(battle,"Recovery");
waits[rider.id]=(double)Read(time,"LocalTime")+.03;waits[enemy.id]=(double)Read(time,"LocalTime")+16;
Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);''')
    return src+'''
string mode="__CASE__";
string basis="v4.ice_lance";
Learn(owner,basis);
var mantra=ComposeArt(new{Rules=3,Basis=basis,Affixes=new[]{"borrow_release_deep"},
  Cadence=new{Layout=3,Extent=4,Duration=2040,Interval=510,Together=false}});
Learn(owner,mantra);
var ability=ResolveMove(owner,mantra);
var team=Read(space,"Combat");
var local=((IDictionary)Read(team,"people")).Values.Cast<object>().First(x=>Read(x,"Body")==from);
Put(local,"Next",(double)Read(time,"LocalTime")+15);
int hp=enemy.getHealth();float energy=Energy(owner,3);
bool Can()=>ActiveAbilityService.CanUse(owner,ability,aim);
bool waterOuter=mainTile.Type.liquid;
bool dry=Can();
int site=mode=="edge"?16*32+27:waterCell;
void Alter(bool wet){
    Call(grid,"SetTile",site,wet?River():Bank());
    Call(space,"PublishTerrain");
}
if(mode!="dry")Alter(true);
bool first=Can();
if(mode=="recede")Alter(false);
bool possible=Can();
bool accepted=(bool)Call(team,"UseHandle",local,to,ability,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData),null,null);
var shot=Read(local,"FixedCast")as Cultiway.Content.Visuals.PixelFx.PixelWorldCast;
// UseHandle 会改写行动恢复时刻。在受理之后再让双方等候，避免把自主施放计入这一招。
foreach(object watcher in ((IDictionary)Read(team,"people")).Values)
    Put(watcher,"Next",(double)Read(time,"LocalTime")+15);
float paid=energy-Energy(owner,3);
double start=(double)Read(time,"LocalTime"),removed=-1;
var releaseMarks=new List<Cultiway.Core.Skills.Spells.SpellEvent>();
if(accepted){
    Check(shot!=null&&(string)Read(shot,"ability")==mantra,"未取得借水冰锋");
    // 洞天不发布主图的录像事件，只追踪本人这一招在本界发出的实际回执。
    var action=Read(shot,"OnPrincipalEvent") as Action<Cultiway.Core.Skills.Spells.SpellEvent>;
    action+=releaseMarks.Add;
    Put(shot,"OnPrincipalEvent",action);
    Call(time,"SetPaused",false);Config.paused=false;
    for(int n=0;n<784;n++){
        await Game.NextFrame();
        double current=(double)Read(time,"LocalTime")-start;
        if(mode=="quench"&&removed<0&&releaseMarks.Any(e=>e.Kind==Cultiway.Core.Skills.Spells.SpellEventKind.Released)){
            removed=current;Alter(false);
        }
        if((bool)Read(shot,"Ended"))break;
        if(current>12)break;
    }
    Config.paused=true;
}
var marks=releaseMarks.Select(e=>new{Phase=e.Kind.ToString(),e.Amount,e.Target,x=e.Point.x,y=e.Point.y,z=e.Point.z}).ToArray();
var row=new{mode,id,other,mantra,site,first,possible,accepted,paid,removed,waterOuter,dry,allReleased=Read(scene,"Released"),
    ended=shot!=null&&(bool)Read(shot,"Ended"),marks,net=energy-Energy(owner,3),hp,lost=hp-enemy.getHealth(),outerLoss=standby-parked.getHealth(),
    sealedRoom=Equals(frozen,Read(hold,"LocalTime")),local=(string)Read(Call(grid,"GetTile",site),"MainAssetId"),
    opposite=(string)Read(Call(otherGrid,"GetTile",waterCell),"MainAssetId")};
Check(!dry&&possible==accepted,"已识别的水源与施放结果不一致 "+Newtonsoft.Json.JsonConvert.SerializeObject(row));
return row;
}catch(Exception error){return new{error=error.ToString()};}
'''.replace('__CASE__',condition)
def report(keys):
    rows=[]
    for k in keys or cases:
        r=findings.answer('estuary-'+k)
        points=[(v['x'],v['y'])for v in r.get('marks')or[]if v['Phase']=='Released']
        print(k,r['dry'],r['first'],r['possible'],r['accepted'],r['paid'],r['lost'],r['removed'],points)
        assert r['waterOuter']and not r['outerLoss'] and r['sealedRoom']and r['opposite']=='shallow_waters'
        assert not r['dry']and r['first']==(k in ('recede','pool','quench'))
        assert r['possible']==r['accepted']==(k in ('pool','quench'))
        if r['accepted']:
            assert r['ended']and r['paid']>0 and r['lost']>0
            assert len(points)==r['allReleased']==(1 if k=='quench'else 5)
            assert sum(e['Amount']for e in r['marks']if e['Phase']=='Damage')==r['lost']
            assert sum(e['Phase']=='Interrupted'for e in r['marks'])==(4 if k=='quench'else 0)
            assert all(abs(x-18.5)<.1 and abs(y-16.5)<.1 for x,y in points)
        else:assert r['paid']==r['net']==r['lost']==0 and not r['marks']
        rows.append([k,r['mantra'],r['id'],r['other'],r['site'],r['first'],r['possible'],r['accepted'],r['paid'],r['net'],len(points),r['lost'],r['outerLoss'],r['sealedRoom'],r['local']])
    if not keys:findings.export('隔界借水','布置 术谱 所在界 停钟界 取水格 初次选招 临发核对 实际受理 实付 净耗 离手次数 当地损血 主图损血 旁界停钟 最终地形',rows)
if __name__=='__main__':
    act,*items=sys.argv[1:]
    if act=='take':
        p.record.script=script;p.run('estuary-'+k for k in items or cases)
    else:report(items)
