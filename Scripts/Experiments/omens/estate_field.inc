// 预置同国两城、已建工坊、练过该门的两位同门。开场之后人物沿各自的真实路径进场。
int branchNo=0;
for(int y=-7;y<=8;y++)for(int x=-14;x<=21;x++){
 var at=Here(x,y);if(at.building!=null)at.building.removeBuildingFinal();
 at.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
 WorldWakanService.SetClean(at.tile_id,100000);
}
map.buildings.checkContainer();
var route=Here(11,0);
for(int x=11;x<=20&&route.zone.city!=null;x++)route=Here(x,0);
Check(route.zone.city==null,"无第二城空地");
void Townsman(Actor a,City village){
 a.joinKingdom(nation);a.setCulture(chief.culture);a.joinLanguage(chief.language);
 if(village!=null)a.joinCity(village);
}
var trader=Patron(11);
PlaceAt(trader.Base,route);
Townsman(trader.Base,null);
var remote=map.cities.buildNewCity(trader.Base,route.zone);
trader.Base.joinCity(remote);map.cities.checkLists();map.kingdoms.checkLists();
trader.Base.setName("沈行舟");
trader.Base.addTrait(Cultiway.Content.ActorTraits.VisitFair.id);
var fellow=Human(Here(-3,-1),0,"小满");
Townsman(fellow.Base,city);
var reserve=Human(Here(-3,-3),0,"青禾");
Townsman(reserve.Base,city);
map.units.checkContainer();
var wayfarer=trader.Base.id;
long colleague=fellow.Base.id,extra=reserve.Base.id;
var assembly=T("Organizations.Registry");
object Ledger()=>assembly.GetProperty("Current",F).GetValue(null);
object home=null,group=null;
long groupId=0;
long buildingId=0;
string raw=null;
void Retake(){
 group=Call(Ledger(),"Get",groupId);home=Read(group,"Home");
 who=map.units.get(id);e=who.GetExtend();trader=map.units.get(wayfarer).GetExtend();
 fellow=map.units.get(colleague).GetExtend();reserve=map.units.get(extra).GetExtend();
}
object Shop(){
 var list=Read(home,"Shops") as IList;
 return list?.Cast<object>().FirstOrDefault(x=>(long)Read(x,"Building")==buildingId);
}
ArtStudy Accounts()=>Shop() is {} sh?(ArtStudy)Read(sh,"Account"):null;
string Phase()=>Shop() is {} sh?(string)Read(sh,"Phase")??"Idle":"Idle";
string Evidence()=>Newtonsoft.Json.JsonConvert.SerializeObject(Shop());
int CountAt(string field)=>Shop() is {} sh?(int)Read(sh,field):0;
Actor AtWork(string field)=>Shop() is {} sh?map.units.get((long)Read(sh,field)):null;
void Brief(ActorExtend p,int k,int x,int y,string alias){
 Ready(p,k,x,y);p.Base.setName(alias);
 Check(Diary(p,k)?.Days>=9,"无实练 "+alias);
}
async Task OpenShop(int k,bool furnished=true){
 branchNo=k;
 Brief(e,k,-6,-1,"顾长庚");Brief(fellow,k,-3,-1,"小满");Brief(reserve,k,-3,-3,"青禾");
 var head=chief.GetExtend();
 head.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{2,10,7,2,2,1,1,0});
 if(!head.HasCultisys<Xian>())head.NewCultisys(Cultisyses.Xian);
 Cultisyses.Xian.GrantToRealm(head,3);
 chief.setName("丹崖子");chief.addTrait("immortal");
 var sect=WorldboxGame.I.Sects.newObject();sect.Setup(chief);WorldboxGame.I.Sects.checkLists();
 Check(sect.JoinSect(who)&&sect.JoinSect(fellow.Base)&&sect.JoinSect(reserve.Base),"无法入门");
 sect.data.name="青崖宗";
 group=Call(Ledger(),"Attach",sect);
 groupId=(long)Read(group,"Id");home=Read(group,"Home");
 Check((long)Read(home,"City")==city.id,"宗门驻地错误");
 if(!furnished)return;
 var asset=k==2?Cultiway.Content.Buildings.SectLiandan:Cultiway.Content.Buildings.SectLianqi;
 var building=map.buildings.addBuilding(asset.id,Here(-5,1),pCheckForBuild:false);
 building.data.set(Cultiway.Const.BuildingDataKeys.SectID_Long,sect.getID());
 buildingId=building.id;
 map.buildings.checkContainer();WorldboxGame.I.Sects.setDirtyBuildings(sect);WorldboxGame.I.Sects.beginChecksBuildings();
 foreach(var tree in new[]{Here(2,3),Here(5,4),Here(13,-3),Here(4,-4)})
  map.buildings.addBuilding("tree_green_1",tree,pCheckForBuild:false);
 map.buildings.checkContainer();await Frames(15);
 Check(building.isUsable()&&!building.isUnderConstruction()&&sect.CountBuildingsOfID(asset.id)>0,"工坊未落地 "+building.isUsable()+" "+building.isUnderConstruction()+" "+sect.CountBuildingsOfID(asset.id)+" "+building.asset.id+" "+building.data.state+" "+building.isAlive()+" "+building.isOnRemove());
 who.addTrait(willing);fellow.Base.addTrait(willing);
 raw=StockFor(trader,k).GetComponent<MaterialLot>().Batch;
 aim=new Vector2(ground.x+2,ground.y+3.5f);viewSize=10.35f;
}
void View(){
 canvas=Resources.FindObjectsOfTypeAll<Canvas>().Where(b=>b.enabled).ToArray();
 Show(true);FrameAt(aim,viewSize);
}
