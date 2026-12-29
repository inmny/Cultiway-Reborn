// 在正式生成的奇观内预置小段河道。访客通过门进入，脚点布置只发生在开拍前。
IEnumerable<object> Rooms()=>((IEnumerable)Read(manager,"Worlds")).Cast<object>();
long Key(object room)=>(long)Read(room,"InstanceId");
object Room(long key)=>Rooms().Single(r=>Key(r)==key);
var realmIds=Rooms().Where(r=>Read(r,"Layer")!=null&&(long)Read(r,"EntranceId")>0&&map.buildings.get((long)Read(r,"EntranceId"))?.current_tile!=null).Select(Key).Take(2).ToArray();
object Grid(long key)=>Read(Room(key),"Grid");
object Clock(long key)=>Read(Room(key),"Clock");
double Local(long key)=>(double)Read(Clock(key),"LocalTime");
object Active(long key)=>Ferries().Cast<object>().FirstOrDefault(c=>(long)Read(c,"Space")==key);
var motionType=typeof(ActorExtend).Assembly.GetType("Cultiway.Core.SubWorlds.Runtime.SubWorldMovement");
var getMove=typeof(Entity).GetMethods().Single(m=>m.Name=="TryGetComponent"&&m.GetParameters().Length==1).MakeGenericMethod(motionType);
var setMove=typeof(Entity).GetMethods().Single(m=>m.Name=="AddComponent"&&m.IsGenericMethod&&m.GetParameters().Length==1).MakeGenericMethod(motionType);
object Motion(Entity body){object[] info={null};getMove.Invoke(body,info);return info[0];}
Entity Body(long actor)=>(Entity)Read(((IDictionary)Read(manager,"visitors"))[actor],"Local");
long Identity(long key,long actor){
 object[] args={actor,0L,0L};Check((bool)Call(manager,"TryGetVisitor",args)&&(long)args[1]==key,"访客归属");
 return (long)args[2];
}
int Width(long key)=>(int)Read(Grid(key),"Width");
var centers=new Dictionary<long,int>();
int At(long key,int x,int y=0)=>centers[key]+x+y*Width(key);
Vector3 Place(long key,int tile)=>(Vector3)Call(Room(key),"GetTileCenter",tile);
void Seat(long key,long actor,int tile){
 var body=Body(actor);object movement=Motion(body);
 Put(movement,"CurrentTileIndex",tile);
 setMove.Invoke(body,new[]{movement});
 body.GetComponent<Position>().value=Place(key,tile);
}
var stayStats=new BaseStats();stayStats.addTag("immovable");
var stay=Cultiway.ModClass.L.StatusEffectLibrary.get("Cultiway.Ford.Stay")??
 Cultiway.Core.Libraries.StatusEffectAsset.StartBuild("Cultiway.Ford.Stay").SetStats(stayStats).SetDuration(500f).Build();
void Stand(long person){
 var actor=map.units.get(person);
 Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(actor,stay,500f,actor);
 actor.setStatsDirty();actor.updateStats();
}
long Enter(long key,int x,bool founderRole){
 var gate=map.buildings.get((long)Read(Room(key),"EntranceId")).current_tile;
 var person=Human(map.GetTile(gate.x,gate.y-1),0,founderRole?"照水":"拾莲人");
 person.GetOrAddComponent<ElementRoot>()=new ElementRoot(new[]{2f,3f,1f,1f,1f,0f,1f,0f});
 Cultisyses.Xian.GrantToRealm(person,1);
 if(person.E.HasComponent<CultivationBreakthroughState>())person.E.RemoveComponent<CultivationBreakthroughState>();
 if(founderRole)Dress(person,0);
 Hold(person.Base);
 Check((bool)Call(manager,"TryEnter",key,person.Base),"入界失败");
 Seat(key,person.Base.id,At(key,x));
 ((IDictionary)Read(Read(Room(key),"Layer"),"Arrival"))[person.Base.id]=Local(key)+60;
 Stand(person.Base.id);
 return person.Base.id;
}
string Rise(long id){
 var old=who;var prev=pilgrim;who=map.units.get(id);pilgrim=who.GetExtend();
 try{return Ascend();}finally{who=old;pilgrim=prev;}
}
bool Building(long key,int tile){
 object[] slot={tile,null};return (bool)Call(Read(Room(key),"Buildings"),"TryGetAtTile",slot);
}
string FloorAt(long key,int tile)=>(string)Read(Call(Grid(key),"GetTile",tile),"MainAssetId");
void Soil(long key,int tile,string floor,string top=null){
 object t=Activator.CreateInstance(Call(Grid(key),"GetTile",tile).GetType());Put(t,"MainAssetId",floor);Put(t,"TopAssetId",top);
 Call(Grid(key),"SetTile",tile,t);
}
void Speed(long key,float speed)=>Check((bool)Call(Clock(key),"TrySetLocalSpeed",speed),"时速");
void Tick(long key,float seconds,float multiplier=1){
 Speed(key,multiplier);
 var clock=Clock(key);
 Call(clock,"Accumulate",seconds,false);
 while((bool)Read(clock,"HasPendingTick"))Call(Room(key),"RunTick");
 Speed(key,0);
}
void LensAt(long key){
 Call(manager,"Focus",key);
 FrameAt(((Transform)Call(manager,"EffectOrigin",key)).position+Place(key,At(key,0))+Vector3.up,zoom);
}
void Prepare(long key){
 var room=Room(key);var grid=Grid(key);
 int h=(int)Read(grid,"Height"),w=Width(key);
 var blocked=new HashSet<int>();
 foreach(var door in (IEnumerable)Read(Read(room,"Layer"),"Doors"))blocked.Add((int)Read(door,"Tile"));
 bool Clear(int tile)=>!blocked.Contains(tile)&&!Building(key,tile)&&!(bool)Call(room,"IsProtectedLocalTile",tile);
 var options=Enumerable.Range(0,w*h).Where(t=>t%w>=10&&t%w<w-10&&t/w>=7&&t/w<h-7).OrderBy(t=>Math.Abs(t%w-w/2)+Math.Abs(t/w-h/2));
 centers[key]=options.First(t=>Enumerable.Range(-3,7).All(x=>Enumerable.Range(-2,5).All(y=>Clear(t+x+y*w))));
 for(int y=-6;y<=6;y++)for(int x=-10;x<=10;x++){
  int tile=At(key,x,y);if(!Clear(tile))continue;
  if(Math.Abs(x)<=1)Soil(key,tile,y==0?"shallow_waters":"deep_ocean");
  else Soil(key,tile,"soil_low","grass_low");
 }
 Call(room,"PublishTerrain");Put(Read(room,"Layer"),"Available",.15f);
 Speed(key,0);
}
int Seeds(long actor)=>map.units.get(actor).GetExtend().GetItems().Count(e=>e.TryGetComponent(out MaterialLot lot)&&lot.Part=="lotus.bloom");
object FindBody(long key,long id){
 object[] args={id,null};return (bool)Call(Room(key),"TryGetActor",args)?args[1]:null;
}
void Release(long key,long actorId){
 var actor=map.units.get(actorId);
 Cultiway.Content.Combat.CombatStatusEffects.RemoveStatus(actor,stay);
 Cultiway.Content.Combat.CombatStatusEffects.RemoveStatus(actor,quiet);
 actor.setStatsDirty();actor.updateStats();
 Call(Room(key),"CancelTask",Identity(key,actorId));
}
