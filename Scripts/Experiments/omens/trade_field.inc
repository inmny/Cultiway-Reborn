var artTags=new[]{Cultiway.Content.ActorTraits.OreHeart,Cultiway.Content.ActorTraits.PaperHeart,Cultiway.Content.ActorTraits.StillHeart};
var artPaths=new[]{CultivateMethods.OreWay,CultivateMethods.PaperWay,CultivateMethods.StillWay};
var commission=Cultiway.Content.ActorTraits.Commission.id;
var willing=Cultiway.Content.ActorTraits.KeepShop.id;
void Enroll(ActorExtend p,int branch,bool auto,int x=0,int y=0){
 foreach(var tag in artTags.Select(t=>t.id).Concat(new[]{Cultiway.Content.ActorTraits.FireStudent.id,Cultiway.Content.ActorTraits.Physician.id,
  Cultiway.Content.ActorTraits.SmithHeart.id,Cultiway.Content.ActorTraits.SealHeart.id,Cultiway.Content.ActorTraits.ArrayHeart.id,
  Cultiway.Content.ActorTraits.DollHeart.id,Cultiway.Content.ActorTraits.SeedHeart.id,Cultiway.Content.ActorTraits.BeastHeart.id,Cultiway.Content.ActorTraits.HearthHeart.id,Cultiway.Content.ActorTraits.MaltHeart.id,Cultiway.Content.ActorTraits.SilkHeart.id,Cultiway.Content.ActorTraits.LotsHeart.id,Cultiway.Content.ActorTraits.SurveyHeart.id,Cultiway.Content.ActorTraits.StarHeart.id,commission,willing}))
  if(p.Base.hasTrait(tag))p.Base.removeTrait(tag);
 Arrange(p,x,y,new[]{"铁听澜","白素笺","林滴翠"}[branch],artTags[branch].id,false,false);
 if(auto)p.Base.addTrait(willing);
}
ArtStudy Diary(ActorExtend p,int branch)=>p.TryGetComponent(out CultivationPracticeState h)&&h.Arts!=null&&h.Arts.TryGetValue(artPaths[branch].id,out var memo)?memo:null;
bool Perform(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Act",F).Invoke(null,new object[]{p,commit});
bool Hand(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Pass",F).Invoke(null,new object[]{p,commit});
void Charge(ActorExtend p,float days=24){
 p.GetCultisys<Xian>().wakan=0;Practice(p,days);p.GetCultisys<Xian>().wakan=80;
}
void Ready(ActorExtend p,int k,int x=0,int y=0,int realm=2){
 Enroll(p,k,false,x,y);TrainFor(p,9);
 Cultisyses.Xian.GrantToRealm(p,realm);p.Base.setStatsDirty();p.Base.updateStats();
 p.GetCultisys<Xian>().wakan=80;
}
Entity StockFor(ActorExtend p,int k)=>Give(p,new[]{ItemShapes.Crystal,ItemShapes.Silk,ItemShapes.Herb}[k],new[]{"赤晶","素丝","青芝"}[k]);
ActorExtend Patron(int x=1){
 var p=Human(Here(x,0),0,"山客");
 p.Base.addTrait(commission);p.Base.addTrait("immortal");p.Base.addTrait("super_health");
 p.Base.setStatsDirty();p.Base.updateStats();p.Base.setHealth(p.Base.getMaxHealth());p.Base.addMoney(30);
 PlaceAt(p.Base,Here(x,0));return p;
}
string Details(ActorExtend p,int k)=>Newtonsoft.Json.JsonConvert.SerializeObject(Diary(p,k));
