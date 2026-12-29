// 同一处浅滩、真实城仓和领工人。只布置开场，不建莲台、堤基或天象。
Cultiway.Content.Combat.SkillV4.WorldInfluence.Select(3);
DebugConfig.setOption(DebugOption.CityInfiniteResources,false);
for(int x=-49;x<=-33;x++)for(int y=-8;y<=8;y++){
 var cell=Here(x,y);
 if(cell.building!=null)cell.building.removeBuildingFinal();
 cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
}
var chief=Human(Here(-40),0,"堤长").Base;
var nation=map.kingdoms.makeNewCivKingdom(chief);
chief.setCulture(map.cultures.newCulture(chief,true));chief.joinLanguage(map.languages.newLanguage(chief,true));
nation.setUnitMetas(chief);map.cultures.checkLists();map.languages.checkLists();
var city=map.cities.buildNewCity(chief,chief.current_tile.zone);chief.joinCity(city);nation.setCapital(city);
map.cities.checkLists();map.kingdoms.checkLists();
var storeTile=city.zones.SelectMany(z=>z.tiles).First(t=>t.Type.ground&&!t.hasBuilding()&&t.neighboursAll.All(n=>!n.hasBuilding()));
var warehouse=map.buildings.addBuilding("stockpile",storeTile,pCheckForBuild:false);
map.buildings.checkContainer();
var crew=new List<long>();
foreach(int x in new[]{-2,2}){
 var h=map.units.createNewUnit("human",Here(x,-1),pSpawnWithItems:false,pAdultAge:true);
 map.units.checkContainer();h.setCurrentTilePosition(Here(x,-1));h.updatePos();
 h.joinKingdom(nation);h.setCulture(chief.culture);h.joinLanguage(chief.language);h.joinCity(city);
 h.setName(x<0?"负石人":"筑堤人");
 Hold(h);crew.Add(h.id);
}
Hold(chief);
long townId=city.id;
var wind=T("BalefulWindTribulationSkillService");
bool Running()=>(bool)wind.GetMethod("IsInProgress",F).Invoke(null,new object[]{pilgrim});
int Survived(){
 object[] args={pilgrim,0,0};
 wind.GetMethod("TryGetProgress",F).Invoke(null,args);return (int)args[1];
}
void PrepareMaster(){
 Cultisyses.Xian.GrantToRealm(pilgrim,3);
 for(int j=0;j<9;j++)Cultisyses.Xian.GrantNextMinor(pilgrim);
 who.addTrait("super_health");who.addTrait("regeneration");who.setStatsDirty();who.updateStats();who.setHealth(who.getMaxHealth());
 pilgrim.GetCultisys<Xian>().wakan=who.stats[BaseStatses.MaxWakan.id];
 if(pilgrim.E.HasComponent<CultivationBreakthroughState>())pilgrim.E.RemoveComponent<CultivationBreakthroughState>();
}
void PrepareWeather(bool ready){
 var e=Read(events,"Evolution");
 Put(e,"LastSky",-200L);Put(e,"Charge",ready?2d:0d);
 fortune.Heaven.Drawn=0;
 var land=fortune.Land(Here(-3));
 land.Stock.Value=land.Stock.Capacity;
}
string TryRise(){
 pilgrim.GetCultisys<Xian>().wakan=who.stats[BaseStatses.MaxWakan.id];
 var r=Cultisyses.Xian.TryAdvanceNaturally(pilgrim);
 return r.Code+"/"+r.Reason;
}
object Rising()=>Signs().Cast<object>().FirstOrDefault(x=>(long)Read(Read(x,"Source"),"Owner")==master&&(int)Read(Read(x,"Source"),"Level")==4);
object Ferry()=>Ferries().Cast<object>().FirstOrDefault(x=>(long)Read(x,"Founder")==master);
object Pin(object b,int slot)=>((IList)Read(b,"Pins")).Cast<object>().FirstOrDefault(p=>(int)Read(p,"Slot")==slot);
void Cut(object body,int slot){
 var pin=Pin(body,slot);
 if(pin==null)return;
 var tile=map.tiles_list[(int)Read(pin,"Cell")];
 if(tile.building?.id==(long)Read(pin,"Building"))tile.building.removeBuildingFinal();
}
object Lot(long id)=>((IList)Read(events,"Finds")).Cast<object>().FirstOrDefault(o=>(long)Read(o,"Id")==id);
object SkyOf(long id)=>((IList)Read(events,"Skies")).Cast<object>().FirstOrDefault(o=>(long)Read(o,"Id")==id);
int Paving()=>Enumerable.Range(-1,3).Count(x=>Here(x).top_type==TopTileTypes.SpiritCauseway);
void Pass(double seconds){for(int j=0;j<(int)Math.Round(seconds*8);j++){Step(.125);Call(events,"AdvanceSigns");}}
async Task Restore(string path){
 await Load(path);
 bank=map.GetTile(70,72);camera=map.camera;
 who=map.units.get(master);pilgrim=who.GetExtend();city=map.cities.get(townId);
 Hold(who);foreach(long id in crew)Hold(map.units.get(id));
}
// 暂停状态的分步试验不等原版下一帧更新分区。只登记已经在场的角色，不改动站位。
void RegisterHere(Actor person){
 var cell=person.current_tile;
 if(cell!=null&&!cell.chunk.objects.units_all.Contains(person))cell.chunk.objects.addActor(person);
}
