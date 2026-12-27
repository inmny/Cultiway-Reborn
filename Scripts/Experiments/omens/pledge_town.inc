var map=World.world;
var founder=Human(ground,4,"陆清云");
var heir=Human(World.world.GetTile(ground.x+1,ground.y),2,"陆微");
var reader=Human(World.world.GetTile(ground.x,ground.y+1),1,"叶旋");
var master=founder.Base;
master.data.age_overgrowth+=68;
var kingdom=map.kingdoms.makeNewCivKingdom(master);
master.setCulture(map.cultures.newCulture(master,true));master.joinLanguage(map.languages.newLanguage(master,true));
kingdom.setUnitMetas(master);
map.cultures.checkLists();map.languages.checkLists();
var city=map.cities.buildNewCity(master,ground.zone);master.joinCity(city);kingdom.setCapital(city);
foreach(var student in new[]{heir.Base,reader.Base}){
 student.joinKingdom(kingdom);student.setCulture(master.culture);student.joinLanguage(master.language);student.joinCity(city);
}
map.cities.checkLists();map.kingdoms.checkLists();
var registry=T("Autonomy.PopulationRegister");
object Roll(string name,params object[] args)=>registry.GetMethod(name,F).Invoke(null,args);
