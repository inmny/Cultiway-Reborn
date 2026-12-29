var artTags=new[]{Cultiway.Content.ActorTraits.HearthHeart,Cultiway.Content.ActorTraits.MaltHeart,Cultiway.Content.ActorTraits.SilkHeart};
var artPaths=new[]{CultivateMethods.HearthWay,CultivateMethods.VintageWay,CultivateMethods.LoomWay};
var shareTag=Cultiway.Content.ActorTraits.SharedTable.id;
var handyTag=Cultiway.Content.ActorTraits.Artisan.id;
void Enroll(ActorExtend p,int branch,bool auto,int x=0,int y=0){
 foreach(var tag in artTags.Select(t=>t.id).Concat(new[]{Cultiway.Content.ActorTraits.FireStudent.id,Cultiway.Content.ActorTraits.Physician.id,
  Cultiway.Content.ActorTraits.SmithHeart.id,Cultiway.Content.ActorTraits.SealHeart.id,Cultiway.Content.ActorTraits.ArrayHeart.id,
  Cultiway.Content.ActorTraits.DollHeart.id,Cultiway.Content.ActorTraits.SeedHeart.id,Cultiway.Content.ActorTraits.BeastHeart.id,shareTag,handyTag}))
  if(p.Base.hasTrait(tag))p.Base.removeTrait(tag);
 Arrange(p,x,y,new[]{"陆知味","裴松风","云素娘"}[branch],artTags[branch].id,false,false);
 if(auto)p.Base.addTrait(branch==2?handyTag:shareTag);
}
Entity Supply(ActorExtend p,int k,bool native=false){
 if(k==2)return Give(p,ItemShapes.Silk,"月蚕丝");
 if(native)p.Base.addToInventory(k==0?"wheat":"stone",1);
 else Give(p,k==0?ItemShapes.Lotus:ItemShapes.Stone,k==0?"雪莲":"青石");
 return Give(p,ItemShapes.Fruit,"朱果","red.fruit");
}
Entity Product(ActorExtend p)=>p.GetItems().FirstOrDefault(it=>it.HasComponent<Cultiway.Content.Crafting.Serving>()||it.TryGetComponent(out Cultiway.Content.Crafting.Heirloom record)&&record.Method==artPaths[2].id);
Cultiway.Content.Crafting.Heirloom Cloth(ActorExtend p){
 var piece=Product(p);
 return !piece.IsNull&&piece.TryGetComponent(out Cultiway.Content.Crafting.Heirloom value)?value:default;
}
Cultiway.Content.Crafting.Serving Food(ActorExtend p){
 var piece=Product(p);
 return !piece.IsNull&&piece.TryGetComponent(out Cultiway.Content.Crafting.Serving value)?value:default;
}
ArtStudy Diary(ActorExtend p,int branch)=>p.TryGetComponent(out CultivationPracticeState h)&&h.Arts!=null&&h.Arts.TryGetValue(artPaths[branch].id,out var memo)?memo:null;
bool Perform(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Act",F).Invoke(null,new object[]{p,commit});
bool Taste(ActorExtend p,bool commit=true)=>(bool)T("Crafting.TableArt").GetMethod("Taste",F).Invoke(null,new object[]{p,commit});
bool Hand(ActorExtend p,bool commit=true)=>(bool)T("ArtCourse").GetMethod("Pass",F).Invoke(null,new object[]{p,commit});
void Charge(ActorExtend p,float days=45){
 p.GetCultisys<Xian>().wakan=0;Practice(p,days);p.GetCultisys<Xian>().wakan=80;
}
void Ready(ActorExtend p,int k,int x=0,int y=0){
 Enroll(p,k,false,x,y);TrainFor(p,9);
 Cultisyses.Xian.GrantToRealm(p,3);p.Base.setStatsDirty();p.Base.updateStats();
 p.GetCultisys<Xian>().wakan=80;
}
string FormOf(ActorExtend p)=>string.Join("/",p.GetItems().Where(x=>x.HasComponent<MaterialLot>()).Select(x=>x.GetComponent<MaterialLot>().Form).Distinct());
string Details(ActorExtend p,int k)=>Newtonsoft.Json.JsonConvert.SerializeObject(new{page=Diary(p,k),food=Food(p),fabric=Cloth(p),form=FormOf(p)});
void Make(ActorExtend p,int k){
 for(int i=0;i<(k==2?4:2);i++){
  Charge(p);Check(Perform(p),"工序 "+k+" / "+i+" "+Details(p,k));
 }
 Check(!Product(p).IsNull,"交付失败 "+Details(p,k));
}
