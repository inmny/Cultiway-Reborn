// 真实访客进入两座洞天，给各地独立战场的替身安排相同脚点，逐个核实归属。
var manager=Read(Cultiway.ModClass.I,"SubWorldManager");
var doors=((IEnumerable)Read(Read(WorldboxGame.I.SpiritVeins,"Wonders"),"Sites")).Cast<object>().Take(2).ToArray();
object Room(long entrance)=>((IEnumerable)Read(manager,"Worlds")).Cast<object>().Single(x=>(long)Read(x,"EntranceId")==entrance);
var rooms=doors.Select(d=>Room((long)Read(d,"Entrance"))).ToArray();
var people=new[]{Person(0),Person(1)};
var ids=people.Select(a=>a.id).ToArray();
for(int i=0;i<2;i++){
    var a=people[i];AscendTo(a,2,6);
    Place(a,map.tiles_list[Number(doors[i],"Tile")]);
    Check((bool)Call(manager,"TryEnter",Read(rooms[i],"InstanceId"),a),"过门 "+i);
}
var type=mod.GetType("Cultiway.Core.SubWorlds.Runtime.SubWorldCombat",true);
object Scene(object room)=>Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{room},null);
var left=Scene(rooms[0]);var right=Scene(rooms[1]);
object Fighter(object scene,int x,bool side)=>Call(scene,"Add",new Vector3(x,5,0),side,"human",500);
var source=Fighter(left,5,true);Set(source,"Person",people[0]);
var target=Fighter(left,6,false);var near=Fighter(left,7,false);var far=Fighter(left,10,false);
var foreign=Fighter(right,6,false);
var art=Arts(people[0]).Single(h=>h.EntryId=="Calamity6");
bool Attack(object victim){
    var order=Activator.CreateInstance(Part("Combat.BattleOrder"),BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new object[]{left,source,victim,null},null);
    var ctor=typeof(ActiveAbilityTarget).GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic).Single(k=>k.GetParameters().Length==2);
    var t=(ActiveAbilityTarget)ctor.Invoke(new object[]{order,null});
    return ActiveAbilityService.TryUse(people[0].GetExtend(),art,t,ActiveAbilityUseOrigin.Autonomous);
}
int spirit=Number(Profile(people[0]),"Spirit");
Check(!Attack(foreign)&&Number(Profile(people[0]),"Spirit")==spirit,"跨界误伤或扣费");
Check(Attack(target),"洞天未能出手");
int hit=500-Number(target,"Health"),extra=500-Number(near,"Health");
Check(hit>0&&extra>0&&Number(foreign,"Health")==500&&Number(far,"Health")==500,"同坐标串界或越界");
var roomId=(long)Read(rooms[0],"InstanceId");
var locator=AccessTools.Method(manager.GetType(),"Locate");
object[] request={people[0],null,null};
Check((bool)locator.Invoke(manager,request),"无驻留位置");
var pt=(Vector3)request[2];
int cell=(int)Call(Read(rooms[0],"Grid"),"GetIndex",Mathf.FloorToInt(pt.x),Mathf.FloorToInt(pt.y));
var donor=Person(3);AscendTo(donor,2,9);
Book("Drop",donor.id,cell,0L,roomId);
Check(!((IDictionary)Read(Ledger(),"Ground")).Contains(cell),"主图出现洞天遗物");
await Reload("local");
var field=(IDictionary)Read(Ledger(),"LocalGround");
Check(field.Contains(roomId),"洞天遗物未存读");
Use(domain+"PotionSources","CollectLocal",Room((long)Read(doors[1],"Entrance")));
Check(field.Contains(roomId),"异界领取");
Use(domain+"PotionSources","CollectLocal",Room((long)Read(doors[0],"Entrance")));
Check(!field.Contains(roomId)&&Book("Held",ids[0],Pathway(2),9,false)!=null,"原界未能领取");
Validate();
return new{hit,extra,foreign=Number(foreign,"Health"),cell,roomId,claimed=ids[0]};
