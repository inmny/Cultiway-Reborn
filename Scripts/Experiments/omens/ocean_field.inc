// 预置第三方商会和码头，客金与商会库金均由原有钱袋支取。
long bankId=0,vesselId=0;
Actor vessel=null;
Building east=null,west=null;
object Office()=>Read(Call(Ledger(),"Get",bankId),"Home");
int Vault()=>(int)Read(Office(),"Gold");
object ContractPart(string part)=>Shop()!=null&&Read(Shop(),"Cargo") is {} c?Read(c,part):null;
int AmountOf(string part,string name)=>ContractPart(part) is {} row?(int)Read(row,name):0;
int Fund(string name)=>AmountOf("Deposit",name);
int Legs()=>AmountOf("Voyage","Crossings");
bool Afloat()=>ContractPart("Voyage") is {} v&&(bool)Read(v,"Aboard");
void StandSurety(){
 var broker=Human(route,0,"海上散人").Base;
 broker.joinKingdom(abroad);broker.setCulture(chief.culture);broker.joinLanguage(chief.language);
 broker.joinCity(remote);broker.addTrait(Cultiway.Content.ActorTraits.Underwrite.id);
 broker.addMoney(12);broker.makeWait(18);map.units.checkContainer();
 var seed=((IDictionary)T("Organizations.Charter").GetField("Patterns",F).GetValue(null))["Guild"];
 var rule=Call(seed,"Copy");Put(rule,"Entry",Enum.Parse(T("Organizations.Entry"),"Sponsor"));
 var bank=Call(Ledger(),"Found",broker,"四海通宝行",rule,remote);
 Check(bank!=null,"商会立约失败");bankId=(long)Read(bank,"Id");
 Check((bool)Call(Ledger(),"Donate",bank,Office(),broker,10),"未能捐资");
}
async Task OceanStart(int kind,bool ports=true){
 await MarketStart(kind);
 trader.Base.removeTrait(trustGoods);
 if(ports){
  for(int dx=1;dx<=14;dx++)for(int y=0;y<MapBox.height;y++){
   var tile=map.GetTile(ground.x+dx,y);
   if(tile.building!=null)tile.building.removeBuildingFinal();
   tile.setTileTypes(TileLibrary.deep_ocean,null);
  }
  route=Here(18,0);
  var a=Here(12,0);var b=Here(3,0);
  if(route.zone.city==null)remote.addZone(route.zone);
  if(a.zone.city==null)remote.addZone(a.zone);
  if(b.zone.city==null)city.addZone(b.zone);
  PlaceAt(trader.Base,route);PlaceAt(escort.Base,route);
  map.buildings.checkContainer();
  map.map_chunk_manager.allDirty();map.map_chunk_manager.update(1,true);
  Config.paused=false;await Frames(30);Config.paused=true;
  for(int dx=-2;dx<=20;dx++)for(int y=-6;y<=6;y++){var at=Here(dx,y);if(at.Type.road)at.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);}
  east=map.buildings.addBuilding("docks_human",a,pCheckForBuild:false);
  west=map.buildings.addBuilding("docks_human",b,pCheckForBuild:false);
  Check(east!=null&&west!=null,$"码头选址 {east!=null}/{west!=null} {a.zone.city?.id} {b.zone.city?.id} {a.main_type.id} {b.main_type.id}");
  east.completeConstruction();west.completeConstruction();
  Config.paused=false;await Frames(12);Config.paused=true;
  east.component_docks.recalculateOceanTiles();west.component_docks.recalculateOceanTiles();
  Check(route.zone.city==remote&&east.city==remote&&west.city==city&&!route.isSameIsland(Here(-6,-1)),
   $"两岸 {east.city?.id}/{remote.id} {west.city?.id}/{city.id} {route.zone.city?.id} {route.isSameIsland(Here(-6,-1))}");
  vessel=map.units.createNewUnit("boat_transport_human",east.component_docks.tiles_ocean.First());
  vessel.setKingdom(abroad);vessel.joinCity(remote);vessel.setHomeBuilding(east);vessel.makeWait(6);map.units.checkContainer();
  vesselId=vessel.id;
  Config.paused=false;await Game.WaitUntil(()=>remote.hasTransportBoats(),300);Config.paused=true;
  trader.Base.addTrait(Cultiway.Content.ActorTraits.SailTrade.id);
  escort.Base.addTrait(Cultiway.Content.ActorTraits.SailTrade.id);
 }
 trader.Base.addTrait(Cultiway.Content.ActorTraits.DepositOrder.id);
 PlaceAt(trader.Base,route);PlaceAt(escort.Base,route);
 PlaceAt(who,Here(-6,-1));PlaceAt(fellow.Base,Here(-3,-1));
 trader.Base.makeWait(6);escort.Base.makeWait(6);
 StandSurety();
 reserve.Base.addTrait(willing);PlaceAt(reserve.Base,Here(-4,-3));
 var jobs=typeof(Cultiway.ModClass).Assembly.GetType("Cultiway.Core.ActorAI.MainWorldActorTasks").GetProperty("Instance",F).GetValue(null);
 foreach(var a0 in new[]{who,fellow.Base,reserve.Base,escort.Base,trader.Base}){Call(jobs,"Cancel",a0);a0.makeWait(3);}
 trader.Base.addTrait(trustGoods);
 purse=trader.Base.money;floatCash=escort.Base.money;
 aim=new Vector2(ground.x+5,ground.y+1);viewSize=11;
}
string ReportSea()=>$"{Read(home,"Last")} {Evidence()} 船{vessel?.current_tile?.x-ground.x},{vessel?.current_tile?.y-ground.y} 镖{escort.Base.current_tile?.x-ground.x},{escort.Base.current_tile?.y-ground.y} {escort.Base.is_inside_boat} 地{route.zone.city?.id}";
async Task InsuredLot(int kind){
 await OceanStart(kind,false);await Invite();
 Check(HoldsLot(escort,raw)&&!HoldsLot(trader,raw)&&Vault()==8,"未封金转货");
 ReachForge();ReviewShop(.5);ReviewShop(4.2);
 Check(Phase()=="Working"&&Accounts().House.Step==1&&Fund("Balance")==Fund("Total")-Accounts().House.Paid,"首验金额 "+Evidence());
}
void SignReceipt(){
 ReachForge();
 for(int i=0;i<3&&Phase()=="Working";i++)ReviewShop(4.2);
 Check(Phase()=="Returning"&&HoldsLot(escort,Accounts().House.Batch),"原件未返 "+Evidence());
 HandBack();
 Check(Phase()=="Done"&&Fund("Commission")==1&&Fund("Balance")==0&&Vault()==11&&FreightField("Advanced")==0&&
  FreightField("Earned")==3&&HoldsLot(trader,Accounts().House.Batch),"签收账不平 "+Evidence());
}
