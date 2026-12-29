var artTags=new[]{Cultiway.Content.ActorTraits.LotsHeart,Cultiway.Content.ActorTraits.SurveyHeart,Cultiway.Content.ActorTraits.StarHeart};
var artPaths=new[]{CultivateMethods.LotsWay,CultivateMethods.SurveyWay,CultivateMethods.StarWay};
var willing=Cultiway.Content.ActorTraits.ReadSigns.id;
void Enroll(ActorExtend p,int branch,bool auto,int x=0,int y=0){
 foreach(var tag in artTags.Select(t=>t.id).Concat(new[]{Cultiway.Content.ActorTraits.FireStudent.id,Cultiway.Content.ActorTraits.Physician.id,
  Cultiway.Content.ActorTraits.SmithHeart.id,Cultiway.Content.ActorTraits.SealHeart.id,Cultiway.Content.ActorTraits.ArrayHeart.id,
  Cultiway.Content.ActorTraits.DollHeart.id,Cultiway.Content.ActorTraits.SeedHeart.id,Cultiway.Content.ActorTraits.BeastHeart.id,Cultiway.Content.ActorTraits.HearthHeart.id,Cultiway.Content.ActorTraits.MaltHeart.id,Cultiway.Content.ActorTraits.SilkHeart.id,willing}))
  if(p.Base.hasTrait(tag))p.Base.removeTrait(tag);
 Arrange(p,x,y,new[]{"沈问筮","陆寻龙","谢长庚"}[branch],artTags[branch].id,false,false);
 if(auto)p.Base.addTrait(willing);
}
Augury SignOf(ActorExtend p)=>p.TryGetComponent(out CultivationPracticeState h)?h.Omen:null;
ArtStudy Diary(ActorExtend p,int branch)=>p.TryGetComponent(out CultivationPracticeState h)&&h.Arts!=null&&h.Arts.TryGetValue(artPaths[branch].id,out var memo)?memo:null;
bool Perform(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Act",F).Invoke(null,new object[]{p,commit});
bool Defy(ActorExtend p,bool commit=true)=>(bool)T("OracleArt").GetMethod("Pledge",F).Invoke(null,new object[]{p,commit});
bool Hand(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Pass",F).Invoke(null,new object[]{p,commit});
void Charge(ActorExtend p,float days=24){
 p.GetCultisys<Xian>().wakan=0;Practice(p,days);p.GetCultisys<Xian>().wakan=80;
}
void Ready(ActorExtend p,int k,int x=0,int y=0,int realm=2){
 Enroll(p,k,false,x,y);TrainFor(p,9);
 Cultisyses.Xian.GrantToRealm(p,realm);p.Base.setStatsDirty();p.Base.updateStats();
 p.GetCultisys<Xian>().wakan=80;
}
string Details(ActorExtend p,int k)=>Newtonsoft.Json.JsonConvert.SerializeObject(new{ledger=Diary(p,k),reading=SignOf(p)});
