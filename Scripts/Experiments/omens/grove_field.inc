var consent=Cultiway.Content.ActorTraits.Nurture.id;
var growTag=Cultiway.Content.ActorTraits.SeedHeart.id;
var beastTag=Cultiway.Content.ActorTraits.BeastHeart.id;
var bondType=T("YaoBeasts.SpiritBond");
var horticulture=T("Crafting.PlantHarvest");
Actor Pet(Actor person)=>(Actor)bondType.GetMethod("Other",F).Invoke(null,new object[]{person});
int Stage(Actor tree)=>tree==null?-1:(int)horticulture.GetMethod("GrowthFrame",F).Invoke(null,new object[]{tree});
int Lessons(Actor life)=>life==null?0:(int)T("LivingArt").GetMethod("Lessons",F).Invoke(null,new object[]{life});
void Begin(ActorExtend p,bool beast,bool automatic,int x=0,int y=0){
 var a=p.Base;
 foreach(var tag in new[]{consent,growTag,beastTag,Cultiway.Content.ActorTraits.FireStudent.id,Cultiway.Content.ActorTraits.Physician.id,Cultiway.Content.ActorTraits.SmithHeart.id,Cultiway.Content.ActorTraits.SealHeart.id,Cultiway.Content.ActorTraits.ArrayHeart.id,Cultiway.Content.ActorTraits.DollHeart.id})
  if(a.hasTrait(tag))a.removeTrait(tag);
 Arrange(p,x,y,beast?"闻溪":"桑青禾",beast?beastTag:growTag,false,false);
 if(automatic)a.addTrait(consent);
}
Entity SeedOf(ActorExtend p){
 var item=Give(p,ItemShapes.Fruit,"霞果","red.fruit");
 var form=T("Crafting.NaturalForm").GetMethod("Create",F).Invoke(null,new object[]{false,2,4,2,2,3,1});
 item.GetComponent<MaterialLot>().NaturalCode=(int)Read(form,"Code");
 return item;
}
Actor Hare(int x=1,int y=0){
 var a=map.units.createNewUnit("rabbit",Here(x,y),pAdultAge:true,pSpawnWithItems:false);
 map.units.checkContainer();
 var pet=a.GetExtend();
 if(pet.HasCultisys<Xian>())pet.E.RemoveComponent<Xian>();
 if(pet.HasCultisys<Magic>())pet.E.RemoveComponent<Magic>();
 if(pet.HasCultisys<Knight>())pet.E.RemoveComponent<Knight>();
 a.subspecies.removeTrait("stomach");a.addTrait("immortal");a.addTrait("super_health");
 a.setName("望舒");pet.MarkCultiwayStatsDirty();a.setStatsDirty();a.updateStats();a.setHealth(a.getMaxHealth());
 PlaceAt(a,Here(x,y));a.clearAttackTarget();
 Check(pet.HasComponent<YaoAwakeningPotential>()&&!pet.HasCultisys<Yao>(),"需未启灵原兽");
 return a;
}
ArtStudy Diary(ActorExtend p,bool beast)=>p.TryGetComponent(out CultivationPracticeState h)&&h.Arts!=null&&h.Arts.TryGetValue((beast?CultivateMethods.WildWay:CultivateMethods.SpringWay).id,out var memo)?memo:null;
bool Perform(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Act",F).Invoke(null,new object[]{p,commit});
bool Hand(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Pass",F).Invoke(null,new object[]{p,commit});
void Charge(ActorExtend p,float days=6){
 p.GetCultisys<Xian>().wakan=0;Practice(p,days);p.GetCultisys<Xian>().wakan=80;
}
void Ready(ActorExtend p,bool beast,int x=0,int y=0){
 Begin(p,beast,false,x,y);TrainFor(p,9);
 Cultisyses.Xian.GrantToRealm(p,3);p.Base.setStatsDirty();p.Base.updateStats();
 p.GetCultisys<Xian>().wakan=80;
}
Actor Alive(long number){
 var a=number>0?map.units.get(number):null;return a!=null&&!a.isRekt()&&a.isAlive()?a:null;
}
string Memo(ActorExtend p,bool animal)=>Newtonsoft.Json.JsonConvert.SerializeObject(Diary(p,animal));
