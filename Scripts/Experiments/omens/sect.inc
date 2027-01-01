// 只给有持械需求的两卷配置剑器。国运用实际建城与入籍，离开疆域仍会失去出手机会。
void EquipSchool(ActorExtend person,int path){
 var unit=person.Base;
 unit.data.stamina=100;
 if(path==0||path==1)Wear(person,Sword(person));
 if(path!=5)return;
 var centre=World.world.GetTile(field.x-4,field.y);
 var homeland=centre.zone.city;
 if(homeland==null){
  var founder=World.world.units.createNewUnit("human",centre,pAdultAge:true,pSpawnWithItems:false);
  World.world.units.checkContainer();
  var country=World.world.kingdoms.makeNewCivKingdom(founder);
  founder.setCulture(World.world.cultures.newCulture(founder,true));founder.joinLanguage(World.world.languages.newLanguage(founder,true));
  country.setUnitMetas(founder);World.world.cultures.checkLists();World.world.languages.checkLists();
  homeland=World.world.cities.buildNewCity(founder,centre.zone);founder.joinCity(homeland);country.setCapital(homeland);
  World.world.cities.checkLists();World.world.kingdoms.checkLists();
  Ready(founder,center-Vector2.right*35);
 }
 unit.joinKingdom(homeland.kingdom);unit.joinCity(homeland);
}
