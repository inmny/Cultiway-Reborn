// 双村改成同国，在两城各预置码头和车站。指定停靠动作，实际到站收益由游戏结算。
var other=map.cities.list.First(c=>c!=city);
other.setKingdom(city.kingdom);
WorldTile Site(City town)=>map.tiles_list.Where(t=>t.zone_city==town&&t.Type.ground&&!t.hasBuilding()&&!t.Type.block)
    .OrderByDescending(t=>t.neighbours.Count(n=>!n.hasBuilding())).First();
Building Stop(City town,string kind){
    var site=Site(town);
    var stop=BuildAt(kind,site);stop.setKingdom(town.kingdom);
    Check(stop.city==town&&stop.isUsable(),"无效站点 "+kind);
    return stop;
}
int Stock(City port,int rank)=>(int)Book("Stock",port.id,Pathway(0),rank);
var from=Stop(city,Buildings.TrainStation.id);var to=Stop(other,Buildings.TrainStation.id);
var train=map.units.createNewUnit(Actors.Train.id,from.current_tile,pAdultAge:true,pSpawnWithItems:false);
train.setHomeBuilding(from);train.joinCity(city);train.joinKingdom(city.kingdom);
train.getActorComponent<Cultiway.Content.ActorComponents.Train>().SetCars(new[]{Cultiway.Content.Railways.TrainCarKind.Cargo});
map.units.checkContainer();
var vehicle=Activator.CreateInstance(Part("Railways.RailwayVehicle"),true);
Set(vehicle,"Actor",train);Set(vehicle,"Home",from.id);Set(vehicle,"Station",to.id);Set(vehicle,"Country",city.kingdom.id);
// 先用一份已预订的草药核对库存可用量和生产实扣。
var worker=Person(0);
var fleet=(IDictionary)AccessTools.Field(Part("Railways.RailwayFleetService"),"vehicles").GetValue(null);
var freight=Read(vehicle,"Freight");
Set(freight,"State",Enum.Parse(Part("Railways.RailwayFreightState"),"Reserved"));
Set(freight,"SourceCity",city.id);
((IDictionary)Read(freight,"Amounts"))["herbs"]=1;
var stock=city.stockpiles.First();
stock.resources.set("herbs",3);city._storage_version++;
int available=(int)Use("Autonomy.SettlementStock","OnHand",worker,"herbs");
fleet.Add(train.id,vehicle);
try{
    Check(available>=3&&(int)Use("Autonomy.SettlementStock","OnHand",worker,"herbs")==available-1,"未扣预留");
    Check(!(bool)Use("Autonomy.SettlementStock","Supply",worker,new Func<bool>(()=>true),
        new (string,int)[]{("herbs",available)})&&stock.getResourcesAmount("herbs")==3,"挪用了铁路预留");
}finally{fleet.Remove(train.id);}
var trade=Read(vehicle,"Trade");
Set(trade,"Active",true);Set(trade,"OriginCity",city.id);Set(trade,"Country",city.kingdom.id);Set(trade,"Target",to.id);
Check(Supply(0,8)&&Supply(0,8),"列车备货");
Use("Autonomy.SettlementStock","Depart",train,city,other);
Check(Stock(city,8)==1&&Stock(other,8)==0,"列车未装运");
Place(train,to.current_tile);
for(int i=0;i<2;i++)Use("Railways.RailwayTradeService","OnStop",vehicle,to,true);
int gold=train.inventory.getResource("gold");
Check(gold==5&&Stock(other,8)==1,"列车到站 "+gold+" "+Stock(other,8));
long locomotive=train.id;
Place(train,from.current_tile);
Check(Supply(0,9)&&Supply(0,9),"报废列车备货");
Use("Autonomy.SettlementStock","Depart",train,city,other);
var packs=(IDictionary)Read(Ledger(),"Packs");
var cargo=((IList)packs[locomotive])[0];
int wreck=Number(cargo,"Serial");
train.die(true,AttackType.None,false,false);
Check(!packs.Contains(locomotive)&&((IDictionary)Read(Ledger(),"Ground")).Values.Cast<IList>().Any(items=>items.Contains(cargo))
    &&(long)Read(cargo,"Origin")==0,"报废跳过死亡统计后仍在占货");
var blank=map.zone_calculator.zones.Where(z=>z.city==null && z.centerTile.x>25 && z.centerTile.y>20 &&
    z.centerTile.x<MapBox.width-35 && z.centerTile.y<MapBox.height-25).ToArray();
var start=blank.First(z=>blank.Any(w=>w.centerTile.y==z.centerTile.y && w.centerTile.x==z.centerTile.x+16)).centerTile;
var end=map.GetTile(start.x+16,start.y);
city.addZone(start.zone);
other.addZone(end.zone);
for(int x=start.x-10;x<=end.x+10;x++)
for(int y=start.y-10;y<=start.y+10;y++) map.GetTile(x,y).setTileTypes(TileLibrary.deep_ocean,null);
await ResumeFor(15);
var home=BuildAt("docks_human",start);var destination=BuildAt("docks_human",end);
await ResumeFor(8);
home.component_docks.recalculateOceanTiles();destination.component_docks.recalculateOceanTiles();
var sea=home.component_docks.tiles_ocean.First();
var ship=map.units.createNewUnit("boat_trading_human",sea,pAdultAge:true,pSpawnWithItems:false);
map.units.checkContainer();
home.component_docks.addBoatToDock(ship);
ship.joinKingdom(city.kingdom);
if(sea.region.island.docks?.Contains(destination.component_docks)!=true)sea.region.island.addDock(destination);
Check(Supply(0,7)&&Supply(0,7),"商船备货");
new ai.behaviours.BehBoatFindTargetForTrade().execute(ship);
Check(ship.beh_building_target==destination&&Stock(city,7)==1&&Stock(other,7)==0,"商船选港或装船失败");
var pier=destination.component_docks.tiles_ocean.First();
ship.setCurrentTilePosition(pier);ship.current_position=pier.posV3;ship.setCurrentTile(pier);ship.updatePos();
new ai.behaviours.BehStayInBuildingTarget(2,5).execute(ship);
new ai.behaviours.BehBoatMakeTrade().execute(ship);
int profit=ship.inventory.getResource("gold");
Check(profit==5&&Stock(other,7)==1,"商船未交付");
Validate();
return new{train=locomotive,wreck,reserved=1,ship=ship.id,gold,profit,rail=Stock(other,8),sea=Stock(other,7)};
