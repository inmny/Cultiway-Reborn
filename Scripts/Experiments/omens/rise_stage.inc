// 预置前境和本阶修行进度。渡劫镜头用明确标记的提交样例，独立自然突破另测。
var map=World.world;
WorldCalendar.SetDaySeconds(5);
Cultiway.Content.Combat.SkillV4.WorldInfluence.Select(2);
var timeline=new List<object>();
IList SitesNow()=>(IList)Read(events,"Domains");
IList OmensNow()=>(IList)Read(events,"Signs");
object Own(long id)=>SitesNow().Cast<object>().FirstOrDefault(d=>(long)Read(d,"Founder")==id);
object SignFor(long id)=>OmensNow().Cast<object>().FirstOrDefault(s=>(long)Read(Read(s,"Source"),"Owner")==id&&(string)Read(Read(s,"Source"),"SystemId")!=null);
WorldTile Spot(int n)=>map.GetTile(29+37*(n%6),29+39*(n/6));
void Meadow(WorldTile at){
 for(int y=-10;y<=10;y++)for(int x=-13;x<=13;x++){
  var cell=map.GetTile(at.x+x,at.y+y);
  if(cell.building!=null)cell.building.removeBuildingFinal();
  cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
  WorldWakanService.SetClean(cell.tile_id,18);
 }
}
ActorExtend MakeHero(int path,int level,WorldTile at){
 var e=Prepare(paths[path],level-1);
 var a=e.Base;
 a.setCurrentTilePosition(at);a.updatePos();
 if(path==0&&!e.HasCultisys<Xian>())e.NewCultisys(Cultisyses.Xian);
 if(path==1&&!e.HasCultisys<Magic>())e.NewCultisys(Cultisyses.Magic);
 if(path==2&&!e.HasCultisys<Knight>())e.NewCultisys(Cultisyses.Knight);
 if(path==0&&level==3)for(int i=0;i<9;i++)paths[path].GrantNextMinor(e);
 if(path==3&&level==2)e.GetCultisys<Yao>().MinorLevel=YaoSetting.QuenchBloodSteps;
 if(path==3&&level==3)YaoCoreService.TryStartPreparation(e);
 a.setStatsDirty();a.updateStats();a.finishScale();
 return e;
}
string Commit(ActorExtend e,int path,int level){
 var sys=paths[path];var a=e.Base;
 string code="";
 if(path==0&&level==4||path==3&&level>=3){
  sys.GrantNextRealm(e);
  if(sys.GetCurrentLevel(e)!=level)return "未到前置境界";
  var note=new Cultiway.Core.Progression.ProgressionCommittedEvent(e,sys,"sample",Cultiway.Core.Progression.ProgressionKind.Major,Cultiway.Core.Progression.ProgressionMode.Natural,level-1,level);
  events.GetType().GetMethod("Risen",F).Invoke(null,new object[]{note});
  return "提交样例";
 }
 for(int turn=0;turn<96&&sys.GetCurrentLevel(e)<level;turn++){
  if(path==0)e.GetCultisys<Xian>().wakan=a.stats[BaseStatses.MaxWakan.id];
  if(path==1){e.GetCultisys<Magic>().practice.Record(level-1,100);e.GetCultisys<Magic>().spirit=a.stats[BaseStatses.MaxSpirit.id];}
  if(path==2){e.GetCultisys<Knight>().practice.Record(level-1,100);e.GetCultisys<Knight>().vigor=a.stats[BaseStatses.MaxVigor.id];}
  if(path==3){e.GetCultisys<Yao>().BodyStability=90;e.GetCultisys<Yao>().yao_power=a.stats[BaseStatses.MaxYaoPower.id];}
  var result=sys.TryAdvanceNaturally(e);code=result.Code+"/"+result.Reason;
  a.setStatsDirty();a.updateStats();
 }
 return code;
}
void Pass(double secs){
 for(int n=0;n<Math.Round(secs*8);n++){Step(.125);Call(events,"AdvanceSigns");}
}
// 固定步录像中，暂停时新入场的人还未轮到区块更新。只登记真实脚下的格子与所在区块。
ActorExtend Guest(WorldTile tile,int level,string name){
 var person=Human(tile,level,name);
 var a=person.Base;
 a.setCurrentTilePosition(tile);a.updatePos();
 if(!tile.chunk.objects.units_all.Contains(a))tile.chunk.objects.addActor(a);
 bool present=false;tile.doUnits(t=>{if(t==a)present=true;});
 if(!present)tile.addUnit(a);
 return person;
}
