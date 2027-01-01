// 读取蜂农刚交货的存档。预置两名合格工人、一口井、主材、谷物、草药和五株作物。
await Load(Directory.GetDirectories(Path.GetDirectoryName(initial),"apiary-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First());
city=map.cities.list.OrderByDescending(c=>c.units.Count).First();spot=city.getTile();
var candidates=map.tiles_list.Where(t=>t.zone_city==city&&t.Type.ground&&!t.Type.block&&!t.Type.road&&!t.hasBuilding()&&
    t.neighbours.All(n=>!n.hasBuilding()&&n.zone_city==city)).ToList();
var well=BuildAt("well",candidates.First());
var a=Person(0);var b=Person(1);var owner=a.GetExtend();
var stock=city.stockpiles.First();
const string farm="FamilyFarming.FamilyFarmService";
var grain=(string)Use(farm,"HarvestResource",city);
int Amount(string name)=>city.getResourcesAmount(name);
Check(Amount("honey")==1 && (bool)Use(domain+"PotionFormula","HasWater",a),"缺少采蜜结果或水井");
stock.resources.set(grain,12);stock.resources.set("herbs",4);
Check(Supply(0,9)&&Brew(a,0,9,true),"调制失败 "+Use(world,"Block",a,Pathway(0),9));
Check(!Brew(b,0,9,true)&&Amount("herbs")==3&&Amount(grain)==11&&Profile(a)==null,"抢料或持瓶即入门");
Check(Drink(a,0,9,true)&&!Drink(a,0,9,true),"首次服药");
Check(!(bool)Use("Ways","CanDrill",owner)&&!(bool)Use("Cultisyses","AwakenKnight",owner)
    &&!(bool)Use("Cultisyses","TrainKnight",owner,true)&&!YaoAwakeningService.TryAwakenByRain(owner),"服药后绕过门槛");
owner.GetOrAddComponent<Cultiway.Core.Components.ElementRoot>()=Cultiway.Core.Components.ElementRoot.Roll();
Check(!Cultisyses.RecheckAvailableCultisyses(owner)&&!(bool)Use("Cultisyses","AdmitXian",owner,true)&&
    !(bool)Use("Cultisyses","AdmitMagic",owner,true),"服药后借师授入门");
Cultisyses.Knight.GrantToRealm(owner,1);
Check(!Cultisyses.HasAnyCultisys(owner),"服药后直接授境");
var crops=candidates.Where(t=>!t.hasBuilding()&&Toolbox.SquaredDistTile(t,well.current_tile)>16)
    .OrderBy(t=>Toolbox.SquaredDistTile(t,spot)).Take(5).Select(t=>BuildAt("wheat",t)).ToArray();
var art=Arts(a).Single(h=>h.EntryId=="Life9");
Place(a,crops[0].current_tile);
var target=new ActiveAbilityTarget(null,crops[0].current_tile.posV3);
int level=crops[0].component_wheat.getCurrentLevel();
Check(ActiveAbilityService.TryUse(owner,art,target,ActiveAbilityUseOrigin.Player),"催生失败");
Check(crops[0].component_wheat.getCurrentLevel()==level+1&&Number(Profile(a),"Spirit")==84,"催生幅度或扣费错误");
map.map_stats.world_time+=10;
Check(!ActiveAbilityService.TryUse(owner,art,target,ActiveAbilityUseOrigin.Player)&&Number(Profile(a),"Spirit")==84,"空放扣费");
var gains=new List<int>();
for(int i=0;i<4;i++){
    if(i==2)map.map_stats.world_time+=WorldCalendar.DaySeconds;
    Place(a,crops[i].current_tile);
    crops[i].component_wheat.growFull();
    Check((bool)Use(farm,"HarvestGrain",a,crops[i]),"收割失败");
    gains.Add(Number(Profile(a),"Digestion"));
}
Check(gains.Last()==100,"未消化 "+string.Join("/",gains));
Check(Supply(0,8),"药剂师主材");
stock.resources.set("herbs",2);
Check(!Brew(a,0,8,true)&&Amount("honey")==1&&Amount("herbs")==2,"缺料仍扣费");
stock.resources.set("herbs",3);
Check(Brew(a,0,8,true)&&Amount("honey")==0&&Amount("herbs")==0,"调制没有使用蜂蜜");
var key=a.id;
int serial=Number(Book("Held",key,Pathway(0),8,true),"Serial");
await Reload("bottle");a=map.units.get(key);owner=a.GetExtend();
Check(serial==Number(Book("Held",key,Pathway(0),8,true),"Serial")&&Number(Profile(a),"Rank")==9,"药瓶序号或序列错误");
Check(Drink(a,0,8,true)&&!Drink(a,0,8,true)&&Number(Profile(a),"Rank")==8,"服药晋升失败");
var patient=Person(1);
Place(patient,a.current_tile);
patient.data.health=Math.Max(1,patient.getMaxHealth()/2);
int before=patient.getHealth();
var heal=Arts(a).Single(h=>h.EntryId=="Life8");
Check(ActiveAbilityService.TryUse(owner,heal,new ActiveAbilityTarget(patient,patient.GetSimPos()),ActiveAbilityUseOrigin.Autonomous)
    && patient.getHealth()>before,"药剂师未救治");
int healed=patient.getHealth()-before;
await Reload("healer");
a=map.units.get(key);Check(Number(Profile(a),"Rank")==8&&Number(Profile(a),"Digestion")==20&&Arts(a).Count==2,"晋升读档");
return new{serial,gains,healed,rank=8,honey=Amount("honey"),arts=Arts(a).Count};
