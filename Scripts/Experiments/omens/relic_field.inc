var artTags=new[]{Cultiway.Content.ActorTraits.SmithHeart,Cultiway.Content.ActorTraits.SealHeart,Cultiway.Content.ActorTraits.ArrayHeart,Cultiway.Content.ActorTraits.DollHeart};
var artPaths=new[]{CultivateMethods.ForgeWay,CultivateMethods.SealWay,CultivateMethods.FieldWay,CultivateMethods.ThreadWay};
var autoArt=Cultiway.Content.ActorTraits.Artisan.id;
void Enroll(ActorExtend p,int branch,bool auto,int x=0,int y=0){
 foreach(var tag in artTags.Select(t=>t.id).Concat(new[]{Cultiway.Content.ActorTraits.FireStudent.id,Cultiway.Content.ActorTraits.Physician.id,autoArt}))
  if(p.Base.hasTrait(tag))p.Base.removeTrait(tag);
 Arrange(p,x,y,new[]{"沈听雷","朱照雪","林问山","柳千丝"}[branch],artTags[branch].id,false,false);
 if(auto)p.Base.addTrait(autoArt);
 if(branch>0)Learn(p,"v4.fireball");
}
Entity Blank(ActorExtend p)=>Process(p.Base,Process(p.Base,Give(p,ItemShapes.Crystal,"星砂晶"),"Ingot"),"Tempered");
Entity ToolOf(ActorExtend p)=>p.GetItems().FirstOrDefault(it=>it.HasComponent<Cultiway.Content.Crafting.Heirloom>());
Cultiway.Content.Crafting.Heirloom InfoOf(ActorExtend p){
 var piece=ToolOf(p);
 return piece.IsNull?default:piece.GetComponent<Cultiway.Content.Crafting.Heirloom>();
}
ArtStudy Diary(ActorExtend p,int branch)=>p.TryGetComponent(out CultivationPracticeState h)&&h.Arts!=null&&h.Arts.TryGetValue(artPaths[branch].id,out var memo)?memo:null;
bool Perform(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Act",F).Invoke(null,new object[]{p,commit});
bool PassTo(ActorExtend p,bool commit=true)=>(bool)T("Crafting.CraftTradition").GetMethod("Pass",F).Invoke(null,new object[]{p,commit});
void Charge(ActorExtend p,float days=45){
 p.GetCultisys<Xian>().wakan=0;Practice(p,days);p.GetCultisys<Xian>().wakan=80;
}
void Ready(ActorExtend p,int k,int x=0,int y=0){
 Enroll(p,k,false,x,y);TrainFor(p,9);
 Cultisyses.Xian.GrantToRealm(p,3);p.Base.setStatsDirty();p.Base.updateStats();
 p.GetCultisys<Xian>().wakan=80;
}
