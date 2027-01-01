await Load(initial);
var city=map.cities.list.OrderByDescending(t=>t.units.Count).First();
var fire=city.stockpiles.SingleOrDefault(b=>b.asset.type=="type_bonfire");
Check(fire!=null && city.getResourcesAmount("wood")==40 && city.getResourcesAmount("bread")==40,
    "读回篝火 "+city.stockpiles.Count+" 木 "+city.getResourcesAmount("wood")+" 粮 "+city.getResourcesAmount("bread"));
var ground=map.tiles_list.First(t=>t.zone_city==city && t.Type.ground && !t.Type.block && !t.hasBuilding() &&
    !t.Type.road && t.neighbours.All(n=>!n.hasBuilding()&&n.zone_city==city));
var depot=map.buildings.addBuilding("stockpile",ground);
map.buildings.checkContainer();
depot.setUnderConstruction();
Refresh();
Check(depot.isUnderConstruction() && city.getRandomStockpile()==fire && fire.getResourcesAmount("wood")==40,
    "在建货位提前接收或施工标记缺失 "+depot.isUnderConstruction());
depot.data.resources ??= new CityResources();
var wood=AssetManager.resources.get("wood");
depot.resources.set("wood",wood.maximum-7);
depot.completeConstruction();
Refresh();
int left=fire.getResourcesAmount("wood");
Check(city.stockpiles.Single()==depot && depot.getResourcesAmount("wood")==wood.maximum && left==33 &&
    city.storages.Count(b=>b==fire)==1 && city.getStorageNear(fire.current_tile)==depot,
    $"余货未转入可用仓位 {left}/{depot.getResourcesAmount("wood")} 可取 {city.storages.Count}");
Refresh();
Check(city.getResourcesAmount("wood")==wood.maximum+33,"重建列表库存不守恒");
var destination=Path.Combine(Path.GetDirectoryName(initial),"half-"+Guid.NewGuid().ToString("N"));
SimulationLab.SaveSample(destination,new JObject());
var cityId=city.id;var fireId=fire.id;var depotId=depot.id;
await Load(destination);
city=map.cities.get(cityId);fire=map.buildings.get(fireId);depot=map.buildings.get(depotId);
var skipped=Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count;
Check(skipped==0 && city.getResourcesAmount("wood")==wood.maximum+33 && fire.getResourcesAmount("wood")==33,"余货读回不一致");
depot.takeResource("wood",40);
Refresh();Refresh();
Check(city.getResourcesAmount("wood")==wood.maximum-7 && depot.getResourcesAmount("wood")==wood.maximum-7 &&
    fire.getResourcesAmount("wood")==0 && !city.storages.Contains(fire),"空出仓位后没有接完余货");
return new{cityId,fireId,depotId,left,remaining=city.getResourcesAmount("wood"),skipped};
