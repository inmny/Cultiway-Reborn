var methods=new[]{CultivateMethods.LotsWay,CultivateMethods.SurveyWay,CultivateMethods.StarWay,
   CultivateMethods.OreWay,CultivateMethods.PaperWay,CultivateMethods.StillWay,CultivateMethods.OreWay,CultivateMethods.OreWay,CultivateMethods.OreWay};
string Topic(ActorExtend p)=>p.GetMainCultibook().CultivateMethodId;
void EquipSchool(ActorExtend p,int i){
 var method=methods[i];
 PracticeBook(p,method);
 var page=new ArtStudy{Days=64,Received=150};
 p.GetOrAddComponent<CultivationPracticeState>().Arts=new Dictionary<string,ArtStudy>{{method.id,page}};
 if(i>=6)p.Base.addMoney(24);
 if(i==0){
   var luck=Qiyun.Read(p,out float cap);luck.Value=cap;luck.Burden=0;p.GetOrAddComponent<Qiyun>()=luck;
 }
 Focus(p);p.GetCultisys<Xian>().wakan=5000;
}
ActorExtend Client(ActorExtend p,Vector2 point){
 var guest=Human(ground,2,"旅商");
 var a=guest.Base;
 a.setKingdom(p.Base.kingdom);
 a.addTrait(Cultiway.Content.ActorTraits.Commission.id);a.addTrait(Cultiway.Content.ActorTraits.KeepShop.id);
 a.addTrait(Cultiway.Content.ActorTraits.Underwrite.id);a.addMoney(35);
 a.setStatsDirty();a.updateStats();a.setHealth(a.getMaxHealth());Ready(a,point);
 return guest;
}
Entity MetalLot(ActorExtend p)=>Give(p,ItemShapes.Crystal,"赤晶");
Entity Sheet(ActorExtend p)=>Process(p.Base,Give(p,ItemShapes.Silk,"苎麻"),"Paper");
Augury Omen(ActorExtend p)=>p.GetComponent<CultivationPracticeState>().Omen;
void DaysOfWork(ActorExtend p){
 NotesOf(p).Days+=12;Focus(p);p.Base.clearAttackTarget();
}
