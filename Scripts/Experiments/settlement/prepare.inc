// 仅在独立副本中生成试场。两个村使用真实居民、文化和建筑。
Game.Resume();
Config.setWorldSpeed("x1",false);
Config.current_map_template="boring_plains";
Config.customMapSize="small";
Randy.resetSeed(91470);
var old=map.map_stats;
map.generateNewMap();
await Game.WaitUntil(()=>map.map_stats!=old && !SmoothLoader.isLoading() && WorldboxGame.I.SpiritVeins.IsReady,3600);
await ResumeFor(20);
City Place(int people){
    var zone=map.zone_calculator.zones.First(z=>z.canStartCityHere() && z.isGoodForNewCity());
    var t=zone.centerTile;
    var lead=map.units.createNewUnit("human",t,pAdultAge:true,pSpawnWithItems:false);
    var nation=map.kingdoms.makeNewCivKingdom(lead);
    lead.setCulture(map.cultures.newCulture(lead,true));
    lead.joinLanguage(map.languages.newLanguage(lead,true));
    nation.setUnitMetas(lead);
    map.units.checkContainer();map.cultures.checkLists();map.languages.checkLists();
    var town=map.cities.buildNewCity(lead,zone);
    lead.joinCity(town);
    nation.setCapital(town);
    map.cities.checkLists();map.kingdoms.checkLists();
    for(int i=1;i<people;i++){
        var p=map.units.createNewUnit("human",t,pSubspecies:lead.subspecies,pAdultAge:true,pSpawnWithItems:false);
        p.setCulture(lead.culture);p.joinKingdom(nation);p.joinCity(town);p.updateStats();
    }
    map.units.checkContainer();
    return town;
}
var city=Place(26);var other=Place(6);
await ResumeFor(14);
WorldTile Site(City c)=>map.tiles_list.Where(t=>t.zone_city==c&&t.Type.ground&&!t.Type.road&&!t.Type.block&&!t.hasBuilding())
    .OrderBy(t=>Toolbox.SquaredDistTile(c.getTile(),t)).First();
// 建城后可能立即有完工仓库。只移走试场的初始仓库，重现失去货位的村庄。
Refresh();
int stores=city.stockpiles.Count(b=>b.asset.type=="type_stockpile");
foreach(var b in city.stockpiles.Where(b=>b.asset.type=="type_stockpile").ToArray())b.removeBuildingFinal();
Refresh();
var fire=city.getBuildingListOfType("type_bonfire")?.FirstOrDefault(b=>b.isUsable()&&!b.isUnderConstruction())
    ?? BuildAt("bonfire",Site(city));
var store=city.getRandomStockpile();
Check(store!=null && store.asset.type=="type_bonfire" && store.city==city && city.hasStorageBuilding() &&
    city.stockpiles.Count==1 && city.storages.Count(b=>b==store)==1,"篝火未接管 "+
    string.Join(",",city.stockpiles.Select(x=>x.asset.id+" "+x.asset.type+"/"+x.id+"/"+x.city?.id))+" 创建 "+fire.asset.id+"/"+fire.id+"/"+fire.city?.id+" 期待 "+city.id);
fire=store;
foreach(var key in new[]{"bread","wheat","wood","stone"})fire.addResources(key,40);
var bees=AssetManager.tasks_actor.get("collect_honey");
var jobs=bees.list.Select(x=>x.GetType().Name).ToArray();
Check(jobs.Contains("BehCheckHiveHarvest"),"采蜜流程未接入 "+string.Join("/",jobs));
var wood=city.getResourcesAmount("wood");
SimulationLab.SaveSample(initial,new JObject());
return new{stores,town=city.id,rival=other.id,fire=fire.id,wood,people=city.units.Count,stock=city.stockpiles.Count,places=city.zones.Count,jobs};
