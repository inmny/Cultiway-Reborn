// 同城两门各设一座同类工坊。客人自携主材，固定站位便于对照远近与口碑。
await OpenShop(0);
var eastHead=Human(Here(8,-1),0,"江照雪");
var eastFirst=Human(Here(6,-1),0,"铁云");
var eastSecond=Human(Here(7,-2),0,"白芷");
foreach(var hand in new[]{eastHead,eastFirst,eastSecond})Townsman(hand.Base,city);
Brief(eastHead,0,8,-1,"江照雪");Brief(eastFirst,0,6,-1,"铁云");Brief(eastSecond,0,7,-2,"白芷");
var secondSect=WorldboxGame.I.Sects.newObject();secondSect.Setup(eastHead.Base);WorldboxGame.I.Sects.checkLists();
Check(secondSect.JoinSect(eastFirst.Base)&&secondSect.JoinSect(eastSecond.Base),"东坊入门");
secondSect.data.name="沧浪门";
var east=Call(Ledger(),"Attach",secondSect);
var eastern=Read(east,"Home");
var eastAsset=Cultiway.Content.Buildings.SectLianqi;
foreach(var tree in new[]{Here(2,3),Here(5,4),Here(4,4),Here(6,3)})if(tree.building!=null)tree.building.removeBuildingFinal();
map.buildings.checkContainer();
var foundry=map.buildings.addBuilding(eastAsset.id,Here(6,1),pCheckForBuild:false);
foundry.data.set(Cultiway.Const.BuildingDataKeys.SectID_Long,secondSect.getID());
map.buildings.checkContainer();WorldboxGame.I.Sects.setDirtyBuildings(secondSect);WorldboxGame.I.Sects.beginChecksBuildings();
eastFirst.Base.addTrait(willing);eastSecond.Base.addTrait(willing);
trader.Base.addMoney(100);trader.Base.removeTrait(Cultiway.Content.ActorTraits.VisitFair.id);
map.units.checkContainer();
Config.paused=false;await Frames(25);Config.paused=true;
PlaceAt(who,Here(-6,-1));PlaceAt(fellow.Base,Here(-4,-1));PlaceAt(reserve.Base,Here(-5,-2));
PlaceAt(eastFirst.Base,Here(5,-1));PlaceAt(eastSecond.Base,Here(7,-1));
PlaceAt(trader.Base,route);trader.Base.addTrait(Cultiway.Content.ActorTraits.VisitFair.id);
var west=group;var western=home;
long westDoor=buildingId,eastDoor=foundry.id;
object Bench(object lodge,long entrance)=>(Read(lodge,"Shops") as IList)?.Cast<object>().FirstOrDefault(x=>(long)Read(x,"Building")==entrance);
void BidBoth(double days,bool reversed){
 Step(days*WorldCalendar.DaySeconds);
 void Bid(object association,object branch)=>Call(Ledger(),"RunShops",association,branch,map.getCurWorldTime());
 if(reversed){Bid(east,eastern);Bid(west,western);}
 else {Bid(west,western);Bid(east,eastern);}
 Call(Ledger(),"SettleMarket");
}
void WorkAt(bool right){
 group=right?east:west;home=right?eastern:western;buildingId=right?eastDoor:westDoor;
 int x=right?6:-5;
 PlaceAt(trader.Base,Here(x,-2));
 PlaceAt(AtWork("Keeper"),Here(x-2,0));PlaceAt(AtWork("Helper"),Here(x+2,0));
 ReviewShop(.1);ReviewShop(4.1);
 Check(CountAt("First")>0,"争单未初验 "+Evidence());
 FinishInspection();
}
string Conditions(){
 var a=new[]{who,fellow.Base,eastFirst.Base,eastSecond.Base};
 return Newtonsoft.Json.JsonConvert.SerializeObject(a.Select(p=>new{p.id,sect=p.GetExtend().sect?.getID(),
  can=Call(Ledger(),"Free",p),w=p.hasTrait(willing),inside=p.isInsideSomething(),
  west=Call(Ledger(),"Worker",west,p),east=Call(Ledger(),"Worker",east,p),
  specialty=Call(Ledger(),"Specialty",p,Cultiway.Const.SectConst.Foundry)!=null,
  near=p.current_tile.isSameIsland(Here(-5,0))}));
}
