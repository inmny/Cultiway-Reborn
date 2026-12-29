var fireTag=Cultiway.Content.ActorTraits.FireStudent.id;
var healthTag=Cultiway.Content.ActorTraits.Physician.id;
var volunteer=Cultiway.Content.ActorTraits.Almoner.id;
void BeginArt(ActorExtend p,bool fire,bool automatic,int x=0,int y=0){
 foreach(string tag in new[]{fireTag,healthTag,volunteer})if(p.Base.hasTrait(tag))p.Base.removeTrait(tag);
 Arrange(p,x,y,fire?"温九炉":"叶半夏",fire?fireTag:healthTag,false,false);
 if(automatic)p.Base.addTrait(volunteer);
}
Entity Fruit(ActorExtend owner,int units=100){
 var raw=Give(owner,ItemShapes.Fruit,"山谷朱果","red.fruit");
 raw.GetComponent<ItemLevel>()=ItemLevel.FromValue(35);
 ref var lot=ref raw.GetComponent<MaterialLot>();lot.Units=units;lot.Activity=.94f;lot.Impurity=.08f;
 return raw;
}
ArtStudy Study(ActorExtend owner,bool fire)=>owner.TryGetComponent(out CultivationPracticeState history)&&history.Arts!=null&&history.Arts.TryGetValue((fire?CultivateMethods.Furnace:CultivateMethods.Healing).id,out var page)?page:null;
Cultiway.Content.Crafting.Treatment Chart(ActorExtend patient)=>patient.TryGetComponent(out CultivationPracticeState s)?s.Visit:null;
bool Act(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Act",F).Invoke(null,new object[]{p,commit});
string Summary(ActorExtend p,bool fire)=>Newtonsoft.Json.JsonConvert.SerializeObject(Study(p,fire));
int Pills(ActorExtend p)=>p.GetItems().Count(i=>i.HasComponent<Elixir>());
void Wound(ActorExtend sick){
 var a=sick.Base;
 a.subspecies.removeTrait("stomach");
 if(a.hasTrait("regeneration"))a.removeTrait("regeneration");
 a.finishScale();a.finishStatusEffect("invincible");a.stopMovement();a.stopForce();a.setHealth(a.getMaxHealth());
 a.setHealth(Math.Max(1,(int)(a.getMaxHealth()*.25)));
}
void GiveTime(ActorExtend p,float days=12){
 p.GetCultisys<Xian>().wakan=0;
 Practice(p,days);
}
void Settle(ActorExtend person){
 var t=T("Crafting.ElixirCourse");
 var method=typeof(ActorExtend).GetMethods(F).First(m=>m.Name=="TryGetComponent"&&m.IsGenericMethod&&m.GetParameters().Length==1);
 var args=new object[]{null};
 if((bool)method.MakeGenericMethod(t).Invoke(person,args))Call(args[0],"Settle",person,false,null);
}
