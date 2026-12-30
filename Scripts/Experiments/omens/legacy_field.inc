// 只在布置场地时解除旧的行程。供各组经营对照读取同一套账。
var hive=Cultiway.Content.ActorTraits.HiveHeart.id;
var tea=Cultiway.Content.ActorTraits.TeaHeart.id;
var nurture=Cultiway.Content.ActorTraits.Nurture.id;
var sharing=Cultiway.Content.ActorTraits.SharedTable.id;
var heritage=T("Crafting.PlantHarvest");
void Lesson(ActorExtend owner,string path,string name,int x=0,int y=0){
 foreach(var trait in typeof(Cultiway.Content.ActorTraits).GetProperties(F).Where(p=>p.Name.EndsWith("Heart")||p.Name is "KeepShop" or "Nurture" or "SharedTable" or "Almoner" or "Artisan" or "Physician" or "FireStudent"))
  if(trait.GetValue(null) is ActorTrait tag&&owner.Base.hasTrait(tag.id))owner.Base.removeTrait(tag.id);
 Arrange(owner,x,y,name,path,false,false);TrainFor(owner,9);
 Cultisyses.Xian.GrantToRealm(owner,3);owner.Base.setStatsDirty();owner.Base.updateStats();owner.GetCultisys<Xian>().wakan=80;
}
ArtStudy Notes(ActorExtend p)=>p.GetComponent<CultivationPracticeState>().Arts.Values.OrderByDescending(n=>n.Days).First();
bool Attend(ActorExtend p,float days=9){Charge(p,days);return Perform(p);}
object Journal()=>Shop() is {} s?Read(s,"Record"):null;
int TotalOf(string field)=>Journal() is {} entry?(int)Read(entry,field):0;
string Film(string key){
 var root=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),key+"-"+Guid.NewGuid().ToString("N"));
 System.IO.Directory.CreateDirectory(root);return root;
}
void Fresh(Actor a,WorldTile tile){
 var jobs=typeof(Cultiway.ModClass).Assembly.GetType("Cultiway.Core.ActorAI.MainWorldActorTasks").GetProperty("Instance",F).GetValue(null);
 Call(jobs,"Cancel",a);PlaceAt(a,tile);a.makeWait(3);
}
async Task FirstLot(){
 await OpenShop(0);trader.Base.removeTrait(Cultiway.Content.ActorTraits.DepositOrder.id);
 reserve.Base.addTrait(willing);
 foreach(var hand in new[]{who,fellow.Base,reserve.Base})Fresh(hand,hand.current_tile);
 await FirstInspection();
}
void Sell(bool dirty){
 var door=Accounts().House.Site;
 WorldWakanService.SetClean(door,dirty?0:10000);
 WorldWakanService.SetDirty(door,dirty?10000:0);
 FinishInspection();
 Check(Journal()!=null,"未开回验");
}
MaterialLot HeldLot()=>trader.GetItems().First(x=>x.TryGetComponent(out MaterialLot v)&&v.Batch==Accounts().House.Batch).GetComponent<MaterialLot>();
