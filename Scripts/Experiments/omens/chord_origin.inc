// 只在开场预置高资质、长寿体质和富灵山谷。没有补气、治疗、催进阶或改写劫数。
foreach(string trait in new[]{"immortal","super_health","regeneration","genius","lucky"})who.addTrait(trait);
e.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{2,10,7,2,2,1,1,0});
e.MarkCultiwayStatsDirty();who.setStatsDirty();who.updateStats();who.setHealth(who.getMaxHealth());
for(int x=-24;x<=24;x++)for(int y=-24;y<=24;y++)WorldWakanService.SetClean(Here(x,y).tile_id,100000);
var wind=T("BalefulWindTribulationSkillService");
bool Running()=>(bool)wind.GetMethod("IsInProgress",F).Invoke(null,new object[]{e});
int Survived(){
 object[] args={e,0,0};
 wind.GetMethod("TryGetProgress",F).Invoke(null,args);return (int)args[1];
}
int Rank()=>e.GetCultisys<Xian>().level;
int Part()=>Rank() switch{
 0=>e.GetComponent<QiRefinementState>().CompletedLayers,
 1=>8-(int)typeof(Cultisyses).GetMethod("RemainingPractice",F).Invoke(null,new object[]{e,1}),
 2=>e.GetComponent<Jindan>().stage,
 3=>e.GetComponent<Yuanying>().stage,
 _=>0};
// 小村备有城仓与劳力。只配开局，不保护后续的迁徙、就业或师承。
map.buildings.addBuilding("stockpile",Here(-6,5),pCheckForBuild:false);
map.buildings.checkContainer();
foreach(int x in new[]{-5,-4,-3,3,4,5}){
 var villager=map.units.createNewUnit("human",Here(x,0),pSpawnWithItems:false,pAdultAge:true);
 map.units.checkContainer();villager.joinKingdom(nation);villager.setCulture(chief.culture);villager.joinLanguage(chief.language);villager.joinCity(city);
}
