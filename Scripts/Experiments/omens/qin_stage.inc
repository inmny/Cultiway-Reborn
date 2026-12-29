var map=World.world;
LocalizedTextManager.instance.setLanguage("cz");
ScrollWindow.hideAllEvent(false);
Config.paused=true;
WorldCalendar.SetDaySeconds(.1f);
WorldLawLibrary.world_law_hunger.toggle(false);
WorldLawLibrary.world_law_disasters_nature.toggle(false);
WorldLawLibrary.world_law_peaceful_monsters.toggle(true);
Randy.resetSeed(38610);
WorldTile Here(int x=0,int y=0)=>map.GetTileSimple(ground.x+x,ground.y+y);
for(int y=-12;y<=12;y++)for(int x=-12;x<=12;x++){
 var at=Here(x,y);if(at.building!=null)at.building.removeBuildingFinal();
 if(x*x+y*y>109||y< -3+x%2&&x> -4){at.setTileTypes(TileLibrary.shallow_waters,null);continue;}
 at.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
 WorldWakanService.SetClean(at.tile_id,3200);WorldWakanService.SetDirty(at.tile_id,0);
}
foreach(var tree in new[]{Here(-3,1),Here(3,1),Here(-5,-2),Here(4,3),Here(-4,4)})
 map.buildings.addBuilding("tree_green_1",tree,pCheckForBuild:false);
map.buildings.checkContainer();
var chief=map.units.createNewUnit("human",Here(-6,3),pAdultAge:true,pSpawnWithItems:false);
map.units.checkContainer();
var nation=map.kingdoms.makeNewCivKingdom(chief);
chief.setCulture(map.cultures.newCulture(chief,true));chief.joinLanguage(map.languages.newLanguage(chief,true));
nation.setUnitMetas(chief);map.cultures.checkLists();map.languages.checkLists();
var city=map.cities.buildNewCity(chief,chief.current_tile.zone);chief.joinCity(city);nation.setCapital(city);
map.cities.checkLists();map.kingdoms.checkLists();
var who=map.units.createNewUnit("human",ground,pAdultAge:true,pSpawnWithItems:false);
map.units.checkContainer();
who.joinKingdom(nation);who.setCulture(chief.culture);who.joinLanguage(chief.language);who.joinCity(city);
who.setName("沈听澜");who.addTrait(Cultiway.Content.ActorTraits.StringHeart.id);who.addTrait(Cultiway.Content.ActorTraits.Cultivator.id);
var e=who.GetExtend();
e.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{0,3,2,0,0,0,0,0});
if(!e.HasCultisys<Xian>())e.NewCultisys(Cultisyses.Xian);
e.MarkCultiwayStatsDirty();who.setStatsDirty();who.updateStats();who.setHealth(who.getMaxHealth());who.setNutrition(who.getMaxNutrition());
who.finishScale();who.stopForce();who.stopMovement();who.current_position=new Vector2(ground.x+.5f,ground.y+.5f);who.setCurrentTile(ground);who.updatePos();
var id=who.id;
var begin=map.getCurWorldTime();
float viewSize=3.65f;
var aim=who.current_position+Vector2.up*.68f;
var canvas=Resources.FindObjectsOfTypeAll<Canvas>().Where(b=>b.enabled).ToArray();
void Lock(Camera c){
 if(c==camera){c.transform.position=new Vector3(aim.x,aim.y,c.transform.position.z);c.orthographicSize=viewSize;}
}
void Follow(){
 aim=who.current_position+Vector2.up*.68f;
 FrameAt(aim,viewSize);
}
void Show(bool on){
 foreach(var b in canvas)if(b)b.enabled=!on;
 if(on)Camera.onPreCull+=Lock;else Camera.onPreCull-=Lock;
 Config.ui_main_hidden=on;
}
RhythmStudy Played()=>e.TryGetComponent(out CultivationPracticeState progress)?progress.rhythm:null;
