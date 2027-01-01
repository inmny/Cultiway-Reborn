// 工人、货位与蜂巢均为真实对象。为隔离天气和寻路，预置工人到场与蜜蜂归巢次数。
await Load(initial);
var city=map.cities.list.OrderByDescending(t=>t.units.Count).First();
var store=city.stockpiles.Single();
var worker=city.units.First(a=>a.isAlive() && a.isAdult() && !a.isCarryingResources());
const string api="VillageDuties.VillageApiary";
int CountJobs()=> (int)Use(api,"Jobs",city);
void Arrive(WorldTile place){
    worker.cancelAllBeh();worker.stopForce();worker.stopMovement();worker.setCurrentTilePosition(place);
    worker.current_position=place.posV3;worker.setCurrentTile(place);worker.updatePos();
}
int wood=city.getResourcesAmount("wood");
Check(CountJobs()==1,"未安排建巢工人 "+wood);
var site=(WorldTile)Use(api,"Choose",worker);
Check(site!=null && worker.beh_building_target==null,"未找到本岛空位");
Arrive(site);
worker.beh_tile_target=site;
store.resources.set("wood",1);
Check(!(bool)Use(api,"Tend",worker)&&!site.hasBuilding()&&city.getResourcesAmount("wood")==1,"到场缺料仍建巢");
store.resources.set("wood",wood);
Check(!(bool)Use(api,"Tend",worker),"新建的空巢不应采收");
Refresh();map.units.checkContainer();
var hive=site.building;
Check(hive?.component_beehive!=null && hive.hasResidents() && city.getResourcesAmount("wood")==wood-2,"建巢或扣料异常");
Check(!hive.hasResourcesToCollect()&&city.getResourcesAmount("honey")==0,"未酿蜜先入账");
Check(hive.component_beehive.honey==0,"新建蜂巢带入旧进度");
int onBuilt=city.getResourcesAmount("wood");
void ReturnHome(){
    var bee=hive.residents.Select(id=>map.units.get(id)).First(a=>a!=null && a.getHomeBuilding()==hive && a.isAlive());
    bee.setCurrentTilePosition(site);bee.current_position=site.posV3;bee.setCurrentTile(site);bee.updatePos();
    bee.data.pollen=3;
    new ai.behaviours.BehBeeReturnHome().execute(bee);
    Check(bee.data.pollen==0,"蜜蜂未交花粉");
}
for(int visit=0;visit<4;visit++)ReturnHome();
string halfway=Path.Combine(Path.GetDirectoryName(initial),"blossom-"+Guid.NewGuid().ToString("N"));
long cityNumber=city.id,workerNumber=worker.id,house=hive.id;
SimulationLab.SaveSample(halfway,new JObject());
await Load(halfway);
city=map.cities.get(cityNumber);
worker=map.units.get(workerNumber);
store=city.stockpiles.Single();
hive=map.buildings.get(house);
site=hive.current_tile;
Check(hive.component_beehive.honey==4&&!hive.hasResourcesToCollect(),"半程进度未随建筑恢复");
await ResumeFor(4);
Arrive(site);
for(int visit=4;visit<10;visit++){
    Check(!hive.hasResourcesToCollect(),"未满十次提前成熟");
    ReturnHome();
}
var job=new ai.behaviours.CityBehCheckCitizenTasks();
AccessTools.Method(job.GetType(),"countResources").Invoke(job,new object[]{city,city.tasks});
var choice=(WorldTile)Use(api,"Choose",worker);
Check(city.tasks.hives==1 && CountJobs()==1 && choice==site,
    $"成熟蜂巢未被派工，任务 {city.tasks.hives}/{CountJobs()}，地格 {site.tile_id}/{choice?.tile_id}");
worker.beh_tile_target=site;
Check((bool)Use(api,"Tend",worker),"到场未允许采收");
// 施工中的正式仓库可能已在等蜜期间接过篝火库存，按采收时的真实货位设满。
Refresh();
var currentStores=city.stockpiles.ToArray();
Check(currentStores.Length>0,"没有可用仓位");
foreach(var b in currentStores)b.resources.set("honey",ResourceLibrary.honey.storage_max);
Check(!(bool)Use(api,"Ready",worker) && CountJobs()==0 && hive.hasResourcesToCollect(),$"满仓检查 {CountJobs()} {hive.hasResourcesToCollect()} / {city.hasSpaceForResourceInStockpile(ResourceLibrary.honey)}");
foreach(var b in currentStores)b.resources.set("honey",0);
store=city.getStorageNear(site);
Check((bool)Use(api,"Ready",worker),"空出仓位后未恢复采收");
new ai.behaviours.BehExtractResourcesFromBuilding().execute(worker);
int carried=worker.inventory.getResource("honey");
Check(carried==1 && !(bool)Use(api,"Ready",worker) && !hive.hasResourcesToCollect(),"重复采收");
worker.beh_building_target=store;
new ai.behaviours.BehThrowResources().execute(worker);
Check(city.getResourcesAmount("honey")==1 && worker.inventory.getResource("honey")==0,"入仓结算不符");
var here=site.tile_id;
var town=city.id;
var savedHive=Path.Combine(Path.GetDirectoryName(initial),"apiary-"+Guid.NewGuid().ToString("N"));
SimulationLab.SaveSample(savedHive,new JObject());
await Load(savedHive);
city=map.cities.get(town);
var recovered=map.buildings.get(house);
Check(recovered?.component_beehive?.honey==0 && recovered.hasResidents()&&!recovered.hasResourcesToCollect()&&city.getResourcesAmount("honey")==1&&
    Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count==0,"养蜂存读不一致");
// 模拟最后一名使用者离开后的短窗口。语言对象仍在，资料已被回收，补蜂时必须先清除引用。
var previous=city.language;
var retired=(Language)Activator.CreateInstance(typeof(Language),true);
try{
    Check(retired.data==null&&recovered.current_tile.zone_city==city,"试场语言或蜂巢位置不符");
    city.language=retired;
    var swarm=map.subspecies.newSpecies(AssetManager.actor_library.get("bee"),recovered.current_tile);
    Check(swarm?.data!=null&&city.language==null,"亚种命名保留失效语言");
}finally{city.language=previous;}
return new{town,here,carried,wood,onBuilt,half=4,ripe=10,progress=recovered.component_beehive.honey,stock=city.getResourcesAmount("honey"),resident=recovered.hasResidents(),expiredLanguageCleared=true};
