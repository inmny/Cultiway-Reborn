var elder=Person(0);var peer=Person(1);var child=Person(2);
AscendTo(elder,0,2);AscendTo(peer,1,2);
Check((bool)Use(domain+"PotionCongregation","Found",elder),"密会");
var s=Book("SocietyOf",elder.id);
Check((bool)Book("Join",peer.id,s)&&!(bool)Book("Join",peer.id,s),"重复加入");
Check(Supply(0,9)&&Supply(0,9),"血脉余料");
Book("StoreExtra",elder.id,city.id,Profile(elder));
Check((bool)Book("Inherit",child.id,Profile(elder),0,map.getCurWorldTime())&&
    !(bool)Book("Inherit",child.id,Profile(elder),0,map.getCurWorldTime()),"血脉复制");
Use(world,"Track",child.id);
long heir=peer.id;long fallen=elder.id;
Book("Depart",fallen);
Check((long)Read(Book("SocietyOf",heir),"Leader")==heir,"主持人未交接");
var second=city==map.cities.list.First()?map.cities.list.Last():map.cities.list.First();
var cart=map.units.createNewUnit(Actors.Wagon.id,spot,pAdultAge:true,pSpawnWithItems:false);
map.units.checkContainer();
Check(Supply(2,7)&&Supply(2,7)&&(bool)Book("Dispatch",cart.id,city.id,second.id)&&
    (bool)Book("Receive",cart.id,second.id,true)&&!(bool)Book("Receive",cart.id,second.id,true),"交易重复");
Book("Drop",fallen,spot.tile_id,0L,0L);
Check((bool)Book("PickUp",child.id,spot.tile_id)&&!(bool)Book("PickUp",child.id,spot.tile_id),"重复领取");
var beasts=new List<Actor>();
for(int i=0;i<2;i++){
    var unit=map.units.createNewUnit("wolf",spot,pAdultAge:true,pSpawnWithItems:false);
    if(unit.GetExtend().HasCultisys<Xian>())unit.GetExtend().E.RemoveComponent<Xian>();
    unit.finishStatusEffect("stunned");Place(unit,spot);beasts.Add(unit);
}
map.units.checkContainer();
var animal=beasts[0];
var sacrifice=Person(3);
AscendTo(sacrifice,4,8);
Book("Drop",sacrifice.id,spot.tile_id,0L,0L);
Check((bool)Use(domain+"PotionWildlife","Eat",animal,spot,0,false)&&
    !(bool)Use(domain+"PotionWildlife","Eat",animal,spot,0,false),"野兽吞噬");
var extra=Person(4);
AscendTo(extra,3,9);Book("Drop",extra.id,spot.tile_id,0L,0L);
Check((bool)Use(domain+"PotionWildlife","Eat",animal,spot,0,false),"异途径吞噬");
Check((bool)Book("PassWild",beasts[1].id,animal.id,0L,map.getCurWorldTime()),"野兽传承");
Use(world,"Track",beasts[1].id);
long wild=animal.id,young=beasts[1].id;
await Reload("relics");
Check(Arts(map.units.get(wild)).Count==2&&Arts(map.units.get(young)).Count==1,"读回吞噬重复或丢失");
Check((long)Read(Book("SocietyOf",heir),"Leader")==heir,"读回主持人");
return new{fallen,heir,wild,young,trade=true,passed=true};
