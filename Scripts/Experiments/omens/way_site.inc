// 三人的取舍分别由棋规、原版果丛和已实装的阵网确认。
var fieldhand=Student(2,"林小满",keeper);
var sentry=Student(-2,"晏持炬",keeper);
var white=Student(4,"白问津",pale);
var device=T("Crafting.InscribedDevices");
var dtype=T("Crafting.InscribedDevice");
var get=typeof(Entity).GetMethods(F).Single(m=>m.Name=="TryGetComponent"&&m.IsGenericMethod&&m.GetParameters().Length==1).MakeGenericMethod(dtype);
Entity baseItem=default;
object Device(){
 var args=new object[]{null};
 Check((bool)get.Invoke(baseItem,args),"阵器丢失");return args[0];
}
void Equip(){
 var a=sentry.Base;
 if(!sentry.HasCultisys<Magic>())sentry.NewCultisys(Cultisyses.Magic);
 sentry.GetCultisys<Magic>().level=4;
 sentry.GetCultisys<Xian>().level=4;
 sentry.SetPowerLevel(4f);
 sentry.MarkCultiwayStatsDirty();
 sentry.GetCultisys<Xian>().wakan=1000;
 foreach(var skill in ((IEnumerable<Entity>)typeof(ActorExtend).GetMethod("GetLearnedSkillsInOrder",F).Invoke(sentry,null)).ToArray())
  Cultiway.Core.Skills.SkillOwnershipService.Forget(sentry,skill);
 Learn(sentry,"v4.fireball");
 new BehCraftTalisman().execute(a);
 baseItem=sentry.GetItems().First(x=>x.HasComponent<Talisman>());
 foreach(var place in new[]{Here(0,2),Here(-2),Here(2)}){
  PlaceAt(a,place);
  var bar=Process(a,Process(a,Give(sentry,ItemShapes.Crystal,"导灵晶"),"Ingot"),"Tempered");
  Check((bool)device.GetMethod("Place",F).Invoke(null,new object[]{sentry,baseItem,bar,false}),"布阵失败");
 }
 ((int[])Read(Device(),"Wear"))[2]=(int)device.GetField("Endurance",F).GetRawConstantValue();
 PlaceAt(a,ground);
}
Building[] trees=null;
async Task Orchard(){
 trees=new[]{Here(-2,-1),Here(0,2),Here(2,-1)}.Select(t=>map.buildings.addBuilding("fruit_bush",t,pCheckForBuild:false)).ToArray();
 map.buildings.checkContainer();Step(3);await Frames(4);
 foreach(var bush in trees){
  bush.component_fruit_growth.reset();bush.setHaveResourcesToCollect(false);
 }
 PlaceAt(fieldhand.Base,ground);
 Nature(fieldhand.Base,keeper);
}
int Ripe()=>trees.Count(t=>t.hasResourcesToCollect());
float Delay(Building bush)=>(float)T("Combat.BasicSpells.RipenBerriesCast").GetMethod("ReadDelay",F).Invoke(null,new object[]{bush});
void Bloom(){
 for(int j=0;j<3;j++)trees[j].component_fruit_growth.update(80-j*15);
}
