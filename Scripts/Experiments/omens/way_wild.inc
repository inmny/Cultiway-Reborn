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
// 山中独居，开场只造出一名凡人，铺设地气与山林，不给同伴和师父。
for(int y=4-ground.y;y<MapBox.height-ground.y-4;y++)for(int x=4-ground.x;x<MapBox.width-ground.x-4;x++){
 var at=Here(x,y);if(at.building!=null)at.building.removeBuildingFinal();
 if(Math.Abs(x)>ground.x-10||Math.Abs(y)>ground.y-10){at.setTileTypes(TileLibrary.mountains,null);continue;}
 at.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
 WorldWakanService.SetClean(at.tile_id,100000);WorldWakanService.SetDirty(at.tile_id,0);
 if(x%4==1&&y%4==1)map.buildings.addBuilding("fruit_bush",at,pCheckForBuild:false);
 else if((x!=0||y!=0)&&(x*x+7*y*y+2*x*y)%37==4)map.buildings.addBuilding("tree_green_1",at,pCheckForBuild:false);
}
map.buildings.checkContainer();Config.paused=false;await Frames(60);Config.paused=true;
var who=map.units.createNewUnit("human",ground,pAdultAge:true,pSpawnWithItems:false);
map.units.checkContainer();

// 独居场景采用原版无进食需求的体质，避免唯一居民被反复派往海面寻食。
who.subspecies.removeTrait("stomach");
who.setName("陆无涯");who.addTrait(Cultiway.Content.ActorTraits.Wanderer.id);who.addTrait(Cultiway.Content.ActorTraits.Cultivator.id);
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
// 只在开场预置高资质、长寿体质和富灵山谷。没有补气、治疗、催进阶或改写劫数。
foreach(string trait in new[]{"immortal","super_health","regeneration","genius","lucky"})who.addTrait(trait);
e.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{2,10,7,2,2,1,1,0});
e.MarkCultiwayStatsDirty();who.setStatsDirty();who.updateStats();who.setHealth(who.getMaxHealth());
for(int x=-24;x<=24;x++)for(int y=-24;y<=24;y++)WorldWakanService.SetClean(Here(x,y).tile_id,100000);
var wind=T("BalefulWindTribulationSkillService");
bool Running()=>(bool)wind.GetMethod("IsInProgress",F).Invoke(null,new object[]{e});
int Survived(){
 object[] args={e,0,0};
 wind.GetMethod("TryGetProgress",F).Invoke(null,args);return (int)args[1];
}
int Rank()=>e.GetCultisys<Xian>().level;
int Part()=>Rank() switch{
 0=>e.GetComponent<QiRefinementState>().CompletedLayers,
 1=>8-(int)typeof(Cultisyses).GetMethod("RemainingPractice",F).Invoke(null,new object[]{e,1}),
 2=>e.GetComponent<Jindan>().stage,
 3=>e.GetComponent<Yuanying>().stage,
 _=>0};
