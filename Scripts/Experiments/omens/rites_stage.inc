// 四境八派共用真实书版、寄念和身体领取入口。化神提交镜头由独立全劫复测补足。
var families=new[]{"Blood","Echo","Ossuary","Nest","Battle","Hunger","Dream","Fate"};
IList CrossingsNow()=>(IList)Read(events,"Crossings");
object Shrine(long id)=>Own(id)??CrossingsNow().Cast<object>().FirstOrDefault(c=>(long)Read(c,"Founder")==id);
IList Anchors(object d)=>(IList)Read(d,"Parts");
WorldTile Node(object d,int n)=>map.tiles_list[(int)Read(Anchors(d)[n],"Cell")];
WorldTile GateOf(object d)=>map.tiles_list[(int)Read(d,"From")];
object StateOf(object d)=>Read(d,"Array");
long Spirit(object d)=>(long)Read(StateOf(d),"Spirit");
float EnergyOf(object d)=>(float)Read(StateOf(d),"Held");
void FeedRite(ActorExtend owner,int school){
 if(school==2||school==3){
  owner.Base.setNutrition(owner.Base.getMaxNutrition());
  Source(owner);
 }
 if(school==4){
  var ore=RunStatic("Crafting.NaturalForm","Create",true,1,0,1,2,0,3);
  RunStatic("Crafting.MineralDeposits","Give",owner.Base,ore,"reel/metal/"+owner.Base.id);
 }
}
void Bank(WorldTile tile,int width){
 for(int x=0;x<width;x++)for(int y=-7;y<=7;y++)
  map.GetTile(tile.x+x+2,tile.y+y).setTileTypes(y==0?TileLibrary.shallow_waters:TileLibrary.deep_ocean,null);
}
ActorExtend Founder(int school,int level,WorldTile at,bool material=true){
 Meadow(at);
 if(school==0)Bank(at,level==1?1:3);
 var e=MakeHero(0,level,at);
 Dress(e,school);
 if(material)FeedRite(e,school);
 return e;
}
int Metal(ActorExtend owner)=>owner.GetItems().Sum(i=>i.TryGetComponent(out MaterialLot lot)&&lot.Supports(MaterialStructure.Metal)?lot.Units:0);
