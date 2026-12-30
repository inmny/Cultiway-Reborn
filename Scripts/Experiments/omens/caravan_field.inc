// 邻国货主、独立镖师与宗门工坊。每次亲自交件，移动用原有寻路。
ActorExtend escort=null;
Kingdom abroad=null;
long rider=0;
var across=Cultiway.Content.ActorTraits.ForeignMarket.id;
var trustGoods=Cultiway.Content.ActorTraits.EntrustGoods.id;
var carry=Cultiway.Content.ActorTraits.Freight.id;
int purse=0,floatCash=0;
async Task MarketStart(int kind,bool foreign=true){
 await OpenShop(kind);
 if(foreign){
 var ruler=Human(route,0,"楚王");
 ruler.Base.setCulture(chief.culture);ruler.Base.joinLanguage(chief.language);
 abroad=map.kingdoms.makeNewCivKingdom(ruler.Base);
 remote.setKingdom(abroad);
 abroad.setCapital(remote);
 ruler.Base.joinCity(remote);
 trader.Base.joinKingdom(abroad);
 if(trader.Base.city!=remote)trader.Base.joinCity(remote);
 }else abroad=nation;
 trader.Base.removeTrait(Cultiway.Content.ActorTraits.VisitFair.id);
 trader.Base.addTrait(across);
 escort=Human(route,0,"凌渡");
 escort.Base.joinKingdom(abroad);escort.Base.setCulture(chief.culture);escort.Base.joinLanguage(chief.language);
 escort.Base.joinCity(remote);escort.Base.addTrait(across);escort.Base.addTrait(carry);
 escort.Base.addTrait("immortal");escort.Base.addTrait("super_health");escort.Base.addMoney(16);
 escort.Base.setStatsDirty();escort.Base.updateStats();escort.Base.setHealth(escort.Base.getMaxHealth());
 rider=escort.Base.id;
 map.units.checkContainer();map.kingdoms.checkLists();map.cities.checkLists();
 // 让地图更新道路、国籍和在册成员，随后再布置开拍站位。
 Config.paused=false;await Frames(32);Config.paused=true;
 map.units.prepareForMetaChecks();map.cities.beginChecksUnits();
 PlaceAt(who,Here(-6,-1));PlaceAt(fellow.Base,Here(-3,-1));
 trader.Base.addTrait(trustGoods);
 PlaceAt(trader.Base,route);PlaceAt(escort.Base,route);
 trader.Base.makeWait(6);escort.Base.makeWait(6);
 purse=trader.Base.money;floatCash=escort.Base.money;
 Check((!foreign||abroad!=nation)&&remote.kingdom==abroad&&trader.Base.kingdom==abroad&&!nation.isEnemy(abroad),"两国未通商");
}
int FreightField(string field)=>Shop()!=null&&Read(Shop(),"Cargo") is {} way?(int)Read(way,field):0;
int RecordOf(object floor,string field)=>floor!=null&&Read(floor,"History") is {} h?(int)Read(h,field):0;
bool HoldsLot(ActorExtend owner,string token)=>owner.GetItems().Any(x=>x.TryGetComponent(out MaterialLot m)&&m.Batch==token);
void ReloadCaravan(){
 Retake();escort=map.units.get(rider).GetExtend();abroad=trader.Base.kingdom;nation=who.kingdom;remote=trader.Base.city;city=who.city;
 route=map.tiles_list[(int)Read(Shop(),"ReturnTile")];
}
void ReachForge(){
 PlaceAt(escort.Base,Here(-5,-2));
 PlaceAt(AtWork("Keeper"),Here(-7,0));
 PlaceAt(AtWork("Helper"),Here(-3,0));
}
void HandBack(){
 var door=map.tiles_list[(int)Read(Shop(),"ReturnTile")];
 PlaceAt(escort.Base,door);PlaceAt(trader.Base,door);ReviewShop(.5);
}
async Task SendOut(int k){
 await MarketStart(k);await Invite();
 Check(HoldsLot(escort,raw)&&!HoldsLot(trader,raw),"未持原货");
 ReachForge();ReviewShop(.5);ReviewShop(4.2);
 Check(Phase()=="Working"&&Accounts().House.Step==1,"初验未完 "+Evidence());
}
void FinishFreight(){
 ReachForge();
 for(int i=0;i<3&&Phase()=="Working";i++)ReviewShop(4.2);
 Check(Phase()=="Returning"&&HoldsLot(escort,Accounts().House.Batch),"原件不在镖师 "+Evidence());
 HandBack();
 Check(Phase()=="Done"&&FreightField("Earned")==3&&FreightField("Repaid")==Accounts().House.Quote&&
  !HoldsLot(escort,Accounts().House.Batch)&&HoldsLot(trader,Accounts().House.Batch),"原货未交割 "+Evidence());
}
// 直接从同一游戏相机取景，避免窗口换分辨率后读取到空白帧。
void RecordFrame(string path){
 var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
 var buffer=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
 var shot=new Texture2D(1280,720,TextureFormat.RGB24,false);
 try{
  camera.targetTexture=buffer;camera.Render();RenderTexture.active=buffer;
  shot.ReadPixels(new Rect(0,0,1280,720),0,0,false);shot.Apply();
  var bytes=ImageConversion.EncodeToPNG(shot);
  Check(bytes.Length>24000,"取景为空");
  System.IO.File.WriteAllBytes(path,bytes);
 }finally{
  camera.targetTexture=oldTarget;RenderTexture.active=oldActive;
  RenderTexture.ReleaseTemporary(buffer);UnityEngine.Object.Destroy(shot);
 }
}
