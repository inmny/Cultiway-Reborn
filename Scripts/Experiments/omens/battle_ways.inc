var field=ground;
WorldTile GroundAt(int x,int y=0)=>map.GetTile(field.x+x,field.y+y);
var center=new Vector2(field.x+.5f,field.y+.5f);
for(int dx=-12;dx<=12;dx++)for(int dy=-7;dy<=7;dy++){
 var spot=GroundAt(dx,dy);
 if(spot.hasBuilding())spot.building.removeBuildingFinal();
 spot.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
}
FrameAt(center,5.5f);
void PairLessons(ActorExtend student,int count){
 for(int n=0;n<count;n++){
  Static("Knowledge.Scholarship","Credit",student,"Knight",1f);
  Static("Knowledge.Scholarship","Credit",student,"Magic",1f);
 }
}
void Ready(Actor actor,Vector2 at){
 actor.clearAttackTarget();actor.finishStatusEffect("invincible");actor.attack_timer=999;
 Lay(actor,at);
}
Actor PartnerAt(int x,int y){
 var foe=map.units.createNewUnit("wolf",GroundAt(x,y),pAdultAge:true,pSpawnWithItems:false);
 map.units.checkContainer();
 foe.addTrait("super_health");foe.setStatsDirty();foe.updateStats();foe.setHealth(foe.getMaxHealth());
 Ready(foe,center+new Vector2(x,y));return foe;
}
async Task RunFor(float seconds){
 var end=map.getCurWorldTime()+seconds;Config.paused=false;await Game.WaitUntil(()=>map.getCurWorldTime()>=end,1200);Config.paused=true;
}
object CastAt(ActorExtend caster,Entity technique,Vector2 at){
 var handle=MoveOf(caster,technique);
 Check(ActiveAbilityService.TryUse(caster,handle,new ActiveAbilityTarget(null,at),ActiveAbilityUseOrigin.Script),
   "施法 "+ActiveAbilityService.ResolveControlState(caster,handle).BlockReason+" "+caster.Base.getMana());
 return Flying().Cast<object>().Single(x=>Read(x,"Caster")==caster.Base);
}
