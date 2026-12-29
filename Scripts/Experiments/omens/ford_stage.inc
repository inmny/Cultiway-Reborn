// 只准备一处浅滩、地表供给与修行条件，不造桥、不放莲台、不移动行人。
var map=World.world;
var bank=map.GetTile(70,72);
var view=new Vector2(bank.x+.5f,bank.y+1.45f);
WorldTile Here(int x,int y=0)=>map.GetTile(bank.x+x,bank.y+y);
IList Ferries()=>(IList)Read(events,"Crossings");
IList Signs()=>(IList)Read(events,"Signs");
double Now()=>map.getCurWorldTime();
const float zoom=5.35f;
Randy.resetSeed(71102);
WorldCalendar.SetDaySeconds(5);
Cultiway.Content.Combat.SkillV4.WorldInfluence.Select(2);
for(int x=-14;x<=14;x++)for(int y=-11;y<=11;y++){
 var tile=Here(x,y);
 if(tile.building!=null)tile.building.removeBuildingFinal();
 if(Math.Abs(x)<=1&&Math.Abs(y)<=8)tile.setTileTypes(y==0?TileLibrary.shallow_waters:TileLibrary.deep_ocean,null);
 else tile.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
 WorldWakanService.SetClean(tile.tile_id,12);
}
FrameAt(view,zoom);
var pilgrim=Human(Here(-3),0,"照水");
pilgrim.GetOrAddComponent<ElementRoot>()=new ElementRoot(new[]{2f,3f,1f,1f,1f,0f,1f,0f});
Cultisyses.Xian.GrantToRealm(pilgrim,1);
if(pilgrim.E.HasComponent<CultivationBreakthroughState>())pilgrim.E.RemoveComponent<CultivationBreakthroughState>();
Dress(pilgrim,0);
var who=pilgrim.Base;
who.setStatsDirty();who.updateStats();who.finishScale();
long master=who.id;
var pauseStats=new BaseStats();pauseStats.addTag("frozen_ai");
var quiet=Cultiway.ModClass.L.StatusEffectLibrary.get("Cultiway.Ford.Quiet")??
 Cultiway.Core.Libraries.StatusEffectAsset.StartBuild("Cultiway.Ford.Quiet").SetStats(pauseStats).SetDuration(500f).Build();
void Hold(Actor actor){
 Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(actor,quiet,500f,actor);
 actor.cancelAllBeh();actor.stopMovement();actor.setStatsDirty();actor.updateStats();
}
Hold(who);
Config.setWorldSpeed("x1",false);
await Frames(14);
string Ascend(){
 string result="";
 for(int n=0;n<96&&Cultisyses.Xian.GetCurrentLevel(pilgrim)==1;n++){
  pilgrim.GetCultisys<Xian>().wakan=who.stats[BaseStatses.MaxWakan.id];
  var up=Cultisyses.Xian.TryAdvanceNaturally(pilgrim);
  result=up.Code+"/"+up.Reason;
 }
 return result;
}
