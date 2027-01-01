// 预置双村和一辆车，实际扣货后存读，直接调用正常马车到站处理。
var a=Person(0);
var second=map.cities.list.First(c=>c!=city);
long destination=second.id;
var store=city.stockpiles.First();
store.resources.set("herbs",6);a.addToInventory("herbs",1);
int carried=a.inventory.getResource("herbs");
bool visited=false;
bool Pay(bool accept)=>(bool)Use("Autonomy.SettlementStock","Supply",a,
    new Func<bool>(()=>{visited=true;return accept;}),new (string,int)[]{("herbs",carried),("herbs",2)});
Check(!Pay(false)&&visited&&a.inventory.getResource("herbs")==carried&&store.getResourcesAmount("herbs")==6,"领料失败未原位退还");
Check(Pay(true)&&a.inventory.getResource("herbs")==0&&store.getResourcesAmount("herbs")==4,"同料分次扣取");
for(int i=0;i<3;i++){
    Check(Supply(2,9)&&(bool)Book("Brew",a.id,city.id,Pathway(2),9,true),"成品预置");
    var bottle=Book("Held",a.id,Pathway(2),9,true);
    Place(a,second.getTile());
    Check(!(bool)Use(world,"Deposit",a,bottle),"异地入库");
    Place(a,spot);Check((bool)Use(world,"Deposit",a,bottle),"药瓶未入库");
}
var wagon=map.units.createNewUnit(Actors.Wagon.id,spot,pAdultAge:true,pSpawnWithItems:false);
map.units.checkContainer();
long cart=wagon.id;
bool Aboard()=>((IDictionary)Read(Ledger(),"Packs")).Contains(cart);
bool LoadGoods(){
    bool before=Aboard();Use("Autonomy.SettlementStock","Depart",wagon,city,second);
    return !before&&Aboard();
}
bool Off(City port,bool delivered){
    bool before=Aboard();Use("Autonomy.SettlementStock","Arrive",wagon,port,delivered);
    return before&&!Aboard();
}
object Cargo()=>((IList)((IDictionary)Read(Ledger(),"Packs"))[cart])[0];
int Shelves(long town)=>((IList)((IDictionary)Read(Ledger(),"Shelves"))[town])?.Count??0;
Check(LoadGoods()&&!LoadGoods()&&!Off(city,true)&&!Off(second,false),"重复领取、错站或空驶冒领");
int serial=Number(Cargo(),"Serial");
Check(Shelves(city.id)==2&&Shelves(destination)==0&&Book("Held",cart,Pathway(2),9,true)==null,"在途货物被使用");
wagon.addToInventory("herbs",1);
await Reload("shipping");
wagon=map.units.get(cart);second=map.cities.get(destination);
Check(wagon!=null&&serial==Number(Cargo(),"Serial")&&(long)Read(Cargo(),"Destination")==destination,"读回丢货");
var rival=map.units.createNewUnit(Actors.Wagon.id,spot,pAdultAge:true,pSpawnWithItems:false);
map.units.checkContainer();
Use("Autonomy.SettlementStock","Depart",rival,city,second);
Check(!((IDictionary)Read(Ledger(),"Packs")).Contains(rival.id)&&Shelves(city.id)==2,"读档后重复承运同一缺货");
const string service="Systems.Logic.WagonTransportSystem";
var route=Activator.CreateInstance(Part(service+"+Route"),true);Set(route,"InTransit",true);
Place(wagon,second.getTile());
Use(service,"Deliver",route,wagon,second,second.stockpiles.First());
Check(Shelves(destination)==1&&!Off(second,true)&&Number(Book("Ready",0L,destination,Pathway(2),9),"Serial")==serial,"交货错误");
Place(wagon,spot);
Check(Supply(1,8)&&Supply(1,8)&&LoadGoods()&&Off(city,false)&&!Off(city,false),"退货失败");
Check(LoadGoods(),"退回的主材不能再发车");
int raw=Number(Cargo(),"Serial");
wagon.die(true);
var ground=(IDictionary)Read(Ledger(),"Ground");
Check(ground.Contains(spot.tile_id)&&((IList)ground[spot.tile_id]).Cast<object>().Any(it=>Number(it,"Serial")==raw&&Number(it,"Key")==18&&(long)Read(it,"Origin")==0),"车毁未掉落");
Validate();
return new{cart,destination,serial,raw,rollback=visited,receipt=Shelves(destination),wreck=true};
