// 固定山塘、坡石与两侧林带。两种笔墨使用同一地点和天资。
var artWorks=(IList)Read(events,"Works");
for(int y=-7;y<=7;y++)for(int x=-7;x<=7;x++){
 var fieldTile=Here(x,y);
 if(fieldTile.building!=null)fieldTile.building.removeBuildingFinal();
 if(x==2||x==3)fieldTile.setTileTypes(TileLibrary.shallow_waters,null);
 else if(x< -3&&y>=2)fieldTile.setTileTypes(TileLibrary.mountains,null);
 else fieldTile.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
}
foreach(var place in new[]{Here(-2,2),Here(-4,-2),Here(5,2),Here(4,-1)})map.buildings.addBuilding("tree_green_1",place,pCheckForBuild:false);
map.buildings.checkContainer();
void Apprentice(ActorExtend owner,bool scene,bool publish=false){
 var a=owner.Base;
 foreach(var trait in new[]{Cultiway.Content.ActorTraits.StringHeart,Cultiway.Content.ActorTraits.Strategist,Cultiway.Content.ActorTraits.Mercy,Cultiway.Content.ActorTraits.Wanderer,Cultiway.Content.ActorTraits.PenHeart,Cultiway.Content.ActorTraits.Painter,Cultiway.Content.ActorTraits.Publisher})
  if(a.hasTrait(trait.id))a.removeTrait(trait.id);
 a.addTrait((scene?Cultiway.Content.ActorTraits.Painter:Cultiway.Content.ActorTraits.PenHeart).id);
 if(publish)a.addTrait(Cultiway.Content.ActorTraits.Publisher.id);
 a.setName(scene?"顾南山":"陆怀素");
}
Entity Stock(ActorExtend owner,bool scene)=>Give(owner,scene?ItemShapes.Silk:ItemShapes.Stone,scene?"素绢":"青石");
BrushStudy Page(ActorExtend owner)=>owner.TryGetComponent(out CultivationPracticeState history)?history.brush:null;
void Practice(ActorExtend owner,float days){
 var ctx=new CultivationTriggerContext(owner,CultivationTriggerKind.ActiveTick,CultivationActivityKind.EnvironmentalMeditation,WorldCalendar.DaySeconds*days);
 CultivateMethods.TryDispatch(in ctx);
}
bool Write(ActorExtend owner)=>(bool)Call(events,"Inscribe",owner,true,false);
bool Title(ActorExtend owner,bool receive)=>(bool)Call(events,"Title",owner,receive,true);
void UpdateWorks(){
 Call(events,"AdvanceSigns");
 Call(events,"ReconcileWorks",manager);
}
void Prepare(ActorExtend owner,bool scene,int rank){
 Apprentice(owner,scene);
 owner.GetOrAddComponent<ElementRoot>()=new ElementRoot(new[]{2f,10,7,2,2,1,1,0});
 for(int j=0;j<15;j++){
  owner.GetCultisys<Xian>().wakan=0;
  Practice(owner,12);
  if(owner.GetMainCultibook()!=null&&Page(owner).Days>=55)break;
 }
 Check(owner.GetMainCultibook()!=null&&Page(owner)?.Days>=54,"无主篇或笔势");
 Cultisyses.Xian.GrantToRealm(owner,rank);
 owner.Base.setStatsDirty();owner.Base.updateStats();
 owner.GetCultisys<Xian>().wakan=80;
}
void PlaceAt(Actor a,WorldTile at){
 a.finishScale();a.finishStatusEffect("invincible");a.cancelAllBeh();a.stopForce();a.stopMovement();a.setCurrentTilePosition(at);
 a.current_position=new Vector2(at.x+.5f,at.y+.5f);a.setCurrentTile(at);a.updatePos();
}
