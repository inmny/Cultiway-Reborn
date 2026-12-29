// 临近异象的居民由城市接管，不保留在场身份。
(City city,long id) Enroll(WorldTile censusTile){
 var chief=Human(ground,4,"渡头里正").Base;
 var kingdom=map.kingdoms.makeNewCivKingdom(chief);
 chief.setCulture(map.cultures.newCulture(chief,true));chief.joinLanguage(map.languages.newLanguage(chief,true));
 kingdom.setUnitMetas(chief);map.cultures.checkLists();map.languages.checkLists();
 var city=map.cities.buildNewCity(chief,ground.zone);chief.joinCity(city);kingdom.setCapital(city);
 var resident=Human(censusTile,1,"归籍客").Base;
 resident.joinKingdom(kingdom);resident.setCulture(chief.culture);resident.joinLanguage(chief.language);resident.joinCity(city);
 map.cities.checkLists();map.kingdoms.checkLists();
 long id=resident.id;
 var registry=T("Autonomy.PopulationRegister");
 object Roll(string name,params object[] args)=>registry.GetMethod(name,F).Invoke(null,args);
 var row=Activator.CreateInstance(registry.GetNestedType("Cohort",F));
 Put(row,"Species",resident.asset.id);Put(row,"Subspecies",resident.subspecies.id);
 Put(row,"Year",WorldCalendar.Year(map.getCurWorldTime())-resident.getAge());Put(row,"Adult",16);Put(row,"Lifespan",120);
 var ledger=Roll("Local",city);
 var month=typeof(WorldCalendar).GetMethod("MonthIndex",F).Invoke(null,new object[]{map.getCurWorldTime()});
 Check((bool)Roll("ReturnResident",resident,city,ledger,row,month),"守岸者未入册");
 map.units.checkContainer();Roll("Store",city,ledger);
 return (city,id);
}
