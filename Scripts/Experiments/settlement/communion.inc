// 重新启动副本后读回教会。两人进入各自的洞天后不从主世界领物、不改职；返乡只发一次。
var root=Path.GetDirectoryName(initial);
var savedReport=JObject.Parse(File.ReadAllText(Path.Combine(root,"conclave.json")));
long[] ids=savedReport["ids"].ToObject<long[]>();
long stamp=(long)savedReport["association"];
await Load(Directory.GetDirectories(root,"congregation-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First());
city=map.units.get(ids[0]).city;spot=city.getTile();
object Org()=>AccessTools.Property(Part("Organizations.Registry"),"Current").GetValue(null);
object Group()=>Call(Org(),"Get",stamp);
object Church()=>Book("SocietyOf",ids[2]);
object Gift()=>Book("Offer",ids[2]);
var start=Group();var s=Church();
Check(Read(s,"Group")==start&&Number(s,"Anchors")==5&&Number(Gift(),"Serial")== (int)savedReport["gift"],"重启丢失神位或原件");
var guild=Call(Org(),"Get",(long)savedReport["agency"]);
Check((bool)Use("Organizations.Registry","QualifiedBy",guild,ids[1],"护道者",0L)&&
    !(bool)Use("Organizations.Registry","QualifiedBy",start,ids[1],"护道者",0L),"跨组织串用资格");
var manager=Read(Cultiway.ModClass.I,"SubWorldManager");
var doors=((IEnumerable)Read(Read(WorldboxGame.I.SpiritVeins,"Wonders"),"Sites")).Cast<object>().Take(2).ToArray();
object Room(long entrance)=>((IEnumerable)Read(manager,"Worlds")).Cast<object>().Single(x=>(long)Read(x,"EntranceId")==entrance);
var visitors=new[]{ids[1],ids[2]};
var rooms=new List<long>();
for(int i=0;i<2;i++){
    var a=map.units.get(visitors[i]);
    var room=Room((long)Read(doors[i],"Entrance"));
    long key=(long)Read(room,"InstanceId");rooms.Add(key);
    Place(a,map.tiles_list[Number(doors[i],"Tile")]);
    Check((bool)Call(manager,"TryEnter",key,a),"入境 "+i);
    Call(Read(room,"Clock"),"SetPaused",true);
}
var prior=Gift();
Check(rooms.Distinct().Count()==2&&!(bool)Book("Redeem",ids[2],prior)&&
    !(bool)Call(Org(),"Leave",start,map.units.get(ids[1])),"洞天隔空领取或离任");
await Reload("communion");
Check(Group()!=start&&!(bool)Book("Redeem",ids[2],prior)&&Number(Church(),"Anchors")==5,"重读串档");
for(int i=0;i<2;i++){
    var a=map.units.get(visitors[i]);
    Check((long)Use("Organizations.Registry","Where",a)==rooms[i]&&(bool)Call(Org(),"Contains",Group(),a),"过门身份失效");
    Check((bool)Call(manager,"TryLeave",visitors[i]),"返乡 "+i);
    Place(a,spot);
}
var offer=Gift();
Check(!(bool)Book("Redeem",ids[2],prior)&&(bool)Book("Redeem",ids[2],offer)&&!(bool)Book("Redeem",ids[2],offer),"重复出仓");
var deity=map.units.get(ids[0]);var host=map.units.get(ids[6]);Place(host,spot);
var other=Book("Held",ids[0],Pathway(0),1,false);
Check((bool)Book("GrantChurch",ids[0],other),"第二件神赐");
long original=(long)Read(Group(),"Chief");
deity.die(true);
Check((long)Read(Group(),"Chief")==host.id && Number(Group(),"Successions")==0&&
    Book("SocietyOf",original)==null&&Read(Church(),"Group")==Group(),"神位换身更换了教会");
var tile=host.current_tile;var deceased=host.id;
host.die(true);
Check(!(bool)Read(Group(),"Living")&&Church()==null&&!(bool)Book("Protected",ids[3],ids[4]),"神陨残留");
var items=(IList)((IDictionary)Read(Ledger(),"Ground"))[tile.tile_id];
Check(items.Cast<object>().Count(it=>it==other)==1,"公仓掉落重复");
Validate();
await Reload("fallen");
Check(!(bool)Read(Group(),"Living")&&Church()==null&&((IList)Read(Group(),"Roster")).Count==0,"教会重现");
await Load(initial);
Check(Church()==null&&Group()==null,"切回初始世界仍有教会");
return new{stamp,rooms,original,deceased,redeemed=Number(offer,"Serial"),dropped=Number(other,"Serial"),cleared=true};
