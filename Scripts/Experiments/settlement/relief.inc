// 在同一月放入两队流民。先留五个空床，等读回后再开放剩余床位。
await Load(initial);
var city=map.cities.list.OrderByDescending(c=>c.units.Count).First();
var local=city.units.First(a=>a.isAlive()&&a.subspecies!=null);
long town=city.id;
double now=map.getCurWorldTime();
long month=(long)AccessTools.Method(typeof(WorldCalendar),"MonthIndex").Invoke(null,new object[]{now});
Check(WorldLawLibrary.world_law_civ_migrants.isEnabled(),"试场未开迁徙");
var groups=(IList)Run("Refugees");
Check(groups.Count==0,"试场已有流民");
var type=AccessTools.Inner(registry,"Census");
foreach(int size in new[]{3,4}){
    var row=new JObject{
        ["People"]=size,["Species"]=local.asset.id,["Subspecies"]=local.subspecies.id,
        ["Year"]=WorldCalendar.Year(now)-24,["Adult"]=15,["Lifespan"]=100,["Rations"]=size*100
    };
    var item=new JObject{["Month"]=month,["LastTile"]=city.getTile().tile_id,["Country"]=city.kingdom.id,
        ["Residents"]=new JArray(row)}.ToObject(type);
    Run("Recount",item,city.kingdom.id);
    groups.Add(item);
}
Run("StoreRefugees");
int Count()=> (int)Run("Count",city);
long Left()=> (long)Run("DisplacedCount");
int before=Count();
city.status.housing_total=(int)Run("Residents",city)+5;
Check(Left()==7,"预置人数不符");
Run("Settle",now);
int first=Count()-before;
Check(first==5 && Left()==2 && groups.Count==1,$"分批安置异常 {first}/{Left()}/{groups.Count}");
city.status.housing_total+=2;
Run("Settle",now);
Check(Count()==before+5&&Left()==2,"同月重复入城");
var folder=Path.Combine(Path.GetDirectoryName(initial),"relief-"+Guid.NewGuid().ToString("N"));
SimulationLab.SaveSample(folder,new JObject());
await Load(folder);
city=map.cities.get(town);
Check(Count()==before+5&&Left()==2,"读回流民人数变化");
city.status.housing_total=(int)Run("Residents",city)+2;
double later=now+31*WorldCalendar.DaySeconds;
Run("Tick",city,later);
Run("Settle",later);
Check(Count()==before+7&&Left()==0,$"次月安置 {Count()-before}/{Left()}");
return new{first,arrived=Count()-before,waiting=Left()};
