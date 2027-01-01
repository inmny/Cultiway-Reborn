await Load(initial);
var book=AssetManager.unit_hand_tools.get("book");
var study=AssetManager.tasks_actor.get(Cultiway.Content.VillageDuties.VillageEducationService.TaskId);
Check(book!=null && study.force_hand_tool==book.id && study.cached_hand_tool_asset==book,"上学用书未绑定");

var city=map.cities.list.OrderByDescending(t=>t.units.Count).First();
var other=map.cities.list.First(t=>t!=city);
var fire=city.stockpiles.Single();
const string service="Systems.Logic.WagonTransportSystem";
bool Valid(Building station,City owner)=>(bool)Use(service,"ValidStation",station,owner);
Check(Valid(fire,city)&&!Valid(fire,other)&&!Valid(null,city),"车站归属验证不符");
var target=map.tiles_list.First(t=>t.zone_city==other && t.Type.ground && !t.Type.block && !t.hasBuilding() &&
    !t.Type.road && t.neighbours.All(n=>!n.hasBuilding()&&n.zone_city==other));
var depot=map.buildings.addBuilding("stockpile",target);
map.buildings.checkContainer();
depot.setUnderConstruction();
Refresh();
Check(!Valid(depot,other),"在建站点提前通车");
// 在暂停的试场预置一条途中失车、停靠点已失配的路线，交回实际调度器。
var system=AccessTools.Field(Part(service),"instance").GetValue(null);
var routes=(IDictionary)Read(system,"routes");
var routeType=Part(service+"+Route");
var route=Activator.CreateInstance(routeType,true);
void Set(string key,object value)=>AccessTools.Field(routeType,key).SetValue(route,value);
Set("Origin",city.id);Set("Destination",other.id);Set("Vehicle",long.MaxValue);
Set("Tiles",new[]{fire.current_tile.tile_id,fire.current_tile.tile_id});
Set("InTransit",true);Set("Returning",true);Set("Serving",true);
routes[city.id]=route;
int wood=city.getResourcesAmount("wood");
AccessTools.Method(system.GetType(),"RefreshRoutes").Invoke(system,new object[]{0d});
Check(!(bool)Read(route,"Returning") && !(bool)Read(route,"InTransit") && !(bool)Read(route,"Serving") &&
    (bool)Read(route,"NeedsRepair") && Read(route,"Wagon")==null && city.getResourcesAmount("wood")==wood,"失车后仍接客或扣料");
depot.completeConstruction();Refresh();
Check(Valid(depot,other),"完工后无法恢复车站");

var check=AccessTools.Method(mod.GetType("Cultiway.Patch.PatchCity",true),"HasRatColony");
var wild=map.zone_calculator.zones.First(z=>z.city==null&&z.centerTile.Type.ground&&
    !AssetManager.actor_library.get("rat").units.Any(a=>a.current_tile?.zone==z));
var zoneSet=new HashSet<TileZone>{wild};
bool Colony()=>(bool)check.Invoke(null,new object[]{zoneSet});
Actor Spawn()=>map.units.createNewUnit("rat",wild.centerTile,pAdultAge:true);
for(int i=0;i<4;i++)Spawn();
map.units.checkContainer();
Check(!Colony(),"四鼠不足成群");
var fifth=Spawn();
map.units.checkContainer();
Check(Colony(),"五只活鼠未识别");
zoneSet.Clear();Check(!Colony(),"已移交的村域仍计数");
zoneSet.Add(wild);fifth.die(true);
Check(!Colony(),"死鼠仍计数");
return new{tool=book.id,stationRecovered=true,serviceStopped=true,wood,threshold=5,deadExcluded=true};
