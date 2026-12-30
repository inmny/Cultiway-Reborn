// 只预置城、练武场、初学境界、武器与作息意愿。从放开暂停到存盘，不指定行为、工作、训练次数或突破。
var space=city.zones.SelectMany(z=>z.tiles).Where(t=>t.Type.ground&&!t.hasBuilding()&&t.neighboursAll.All(n=>!n.hasBuilding())).OrderBy(t=>Math.Abs(t.x-ground.x)+Math.Abs(t.y-ground.y)).ToArray();
var dummy=map.buildings.addBuilding("training_dummy",space[0],pCheckForBuild:false);
map.buildings.checkContainer();
var entrants=new List<long>();var timeline=new List<string>();
foreach(int pos in new[]{0,-1,1,2}){
 var pupil=pos==0?e:Human(Here(pos),0,"初学"+pos);
 var a=pupil.Base;
 if(a!=who){a.joinKingdom(nation);a.setCulture(chief.culture);a.joinLanguage(chief.language);a.joinCity(city);}
 if(pupil.HasCultisys<Xian>())pupil.E.RemoveComponent<Xian>();
 if(a.hasTrait(Cultiway.Content.ActorTraits.Cultivator.id))a.removeTrait(Cultiway.Content.ActorTraits.Cultivator.id);
 if(a.hasWeapon())a.equipment.weapon.takeAwayItem();
 a.equipment.setItem(map.items.generateItem(AssetManager.items.get("sword_iron"),pTries:0,pActor:a),a);
 a.addTrait("immortal");
 Grant(pupil,0,0);
 pupil.GetCultisys<Knight>().vigor=0;
 pupil.GetCultisys<Magic>().spirit=0;
 a.setHealth(a.getMaxHealth());a.setNutrition(a.getMaxNutrition());a.finishScale();a.stopForce();a.cancelAllBeh();a.clearAttackTarget();
 Way("SetPace",pupil,WayPace.Alternate);
 Way("Choose",pupil,pos%2==0?(BaseCultisysAsset)Cultisyses.Knight:Cultisyses.Magic);
 entrants.Add(a.id);
}
var start=WorldCalendar.DayAt(map.getCurWorldTime());
float AgeDays()=>(float)(WorldCalendar.DayAt(map.getCurWorldTime())-start);
bool Arena()=>Cultiway.Content.KnightCombat.KnightTrainingDummyService.TryFind(who,out var target);
