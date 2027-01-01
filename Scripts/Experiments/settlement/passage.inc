var manager=Read(Cultiway.ModClass.I,"SubWorldManager");
var doors=((IEnumerable)Read(Read(WorldboxGame.I.SpiritVeins,"Wonders"),"Sites")).Cast<object>().Take(2).ToArray();
Check(doors.Length==2,"需两座洞天 "+doors.Length);
object Room(long entrance)=>((IEnumerable)Read(manager,"Worlds")).Cast<object>().Single(x=>(long)Read(x,"EntranceId")==entrance);
var rooms=doors.Select(d=>Room((long)Read(d,"Entrance"))).ToArray();
var clocks=rooms.Select(r=>Read(r,"Clock")).ToArray();
var people=new[]{Person(0),Person(1)};
var ids=people.Select(a=>a.id).ToArray();
double TimeOf(Actor a)=>(double)Use(world,"TimeOf",a);
double Spirit(Actor a)=>(double)Call(Profile(a),"Balance",TimeOf(a));
double Wait(Actor a)=>(double)Read(Profile(a),"Next")-TimeOf(a);
for(int i=0;i<2;i++){
    var a=people[i];
    Check(Supply(0,9)&&Drink(a,0,9,true),"入门");
    var p=Profile(a);Set(p,"Spirit",10d);Set(p,"Next",TimeOf(a)+100);
    Place(a,map.tiles_list[Number(doors[i],"Tile")]);
    Check((bool)Call(manager,"TryEnter",Read(rooms[i],"InstanceId"),a),"入界 "+i);
    Check(Math.Abs(Wait(a)-100)<.001,"入界冷却重置");
    Call(clocks[i],"SetPaused",i==1);
}
void Advance(object clock,float seconds){
    Call(clock,"Accumulate",seconds,false);
    while((bool)Read(clock,"HasPendingTick"))Call(clock,"CompleteTick");
}
var first=people[0];var paused=people[1];var start=TimeOf(first);
for(int i=0;i<12;i++)foreach(var clock in clocks)Advance(clock,.5f);
var elapsed=TimeOf(first)-start;
map.map_stats.world_time+=WorldCalendar.DaySeconds*30;
Use(world,"Update");
Check(elapsed>0 && Spirit(first)>10&&Spirit(paused)==10 && Math.Abs(Wait(paused)-100)<.001,"灵性或冷却跨界");
int gain=Number(Profile(first),"Digestion");
Check(gain>0&&Number(Profile(paused),"Digestion")==0,"停钟仍消化或活动界未结算 "+gain+" "+elapsed);
// 触发一次已成功的遗迹采获。物品在本人药袋里，出界后回到本城才可交仓。
Use(domain+"PotionSources","Explore",first);
var treasure=((IList)((IDictionary)Read(Ledger(),"Packs"))[first.id])[0];
int key=Number(treasure,"Key"),serial=Number(treasure,"Serial");
Check(!(bool)Use(world,"Deposit",first,treasure),"隔界入库");
double remain=Wait(first);
await Reload("passage");
first=map.units.get(ids[0]);paused=map.units.get(ids[1]);
Check(Math.Abs(Wait(first)-remain)<.001 && Math.Abs(Wait(paused)-100)<.001,"读档重复换算");
for(int i=0;i<2;i++)Check((bool)Call(manager,"TryLeave",ids[i]),"出界失败 "+i);
Use(world,"Update");
Check(Math.Abs(Wait(first)-remain)<.001&&Math.Abs(Wait(paused)-100)<.001&&Number(Profile(paused),"Digestion")==0,"出界补算主图");
var returned=((IList)((IDictionary)Read(Ledger(),"Packs"))[first.id])[0];
Check(Number(returned,"Serial")==serial&&Number(returned,"Key")==key,"遗迹原件未随身");
Place(first,spot);
Check((bool)Use(world,"Deposit",first,returned)&&!(bool)Use(world,"Deposit",first,returned),"回城重复交仓");
Validate();
return new{elapsed,gain,remain,key,serial,other=Wait(paused),otherDigested=Number(Profile(paused),"Digestion")};
