// 真实访客进入两座洞天，同一画层轮换空间，暂停时原地保留上一拍。
var manager=Read(Cultiway.ModClass.I,"SubWorldManager");
var doors=((IEnumerable)Read(Read(WorldboxGame.I.SpiritVeins,"Wonders"),"Sites")).Cast<object>().Take(2).ToArray();
object Room(long entrance)=>((IEnumerable)Read(manager,"Worlds")).Cast<object>().Single(x=>(long)Read(x,"EntranceId")==entrance);
var rooms=doors.Select(d=>Room((long)Read(d,"Entrance"))).ToArray();
var people=new[]{Person(0),Person(1)};
var ids=people.Select(a=>a.id).ToArray();
for(int i=0;i<2;i++){
    var a=people[i];AscendTo(a,2+i,2);
    Place(a,map.tiles_list[Number(doors[i],"Tile")]);
    Check((bool)Call(manager,"TryEnter",Read(rooms[i],"InstanceId"),a),"过门 "+i);
}
var view=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==Part("Systems.Render.RealmDisplayRenderSystem"));
var presence=Read(view,"presence");
IDictionary Tracks()=>(IDictionary)AccessTools.Field(presence.GetType(),"previous").GetValue(null);
var results=new List<object>();
async Task See(int i){
    var who=map.units.get(ids[i]);
    var here=Room((long)Read(doors[i],"Entrance"));
    long key=(long)Read(here,"InstanceId");
    Call(manager,"Focus",key);
    var clock=Read(here,"Clock");
    Call(clock,"SetPaused",true);
    object[] request={who,null,null};
    Check((bool)AccessTools.Method(manager.GetType(),"Locate").Invoke(manager,request),"没有当地脚点");
    var foot=(Vector3)request[2];
    var origin=(Transform)Call(manager,"EffectOrigin",key);
    for(int j=0;j<12;j++){
        var at=origin.position+foot;
        map.camera.transform.position=new Vector3(at.x,at.y,map.camera.transform.position.z);
        MoveCamera.instance.forceZoom(10);map.setZoomOrthographic(10);
        await Game.NextFrame();
    }
    var present=Tracks();
    Check(present.Contains(who.id)&&!present.Contains(ids[1-i]),"串界或未见本人 "+i+"/"+present.Count+" "+origin.position+" "+foot);
    var track=present[who.id];
    double now=(double)Read(track,"Time");
    Check((long)Read(track,"Space")==key&&Number(track,"Level")==7,"层级错误");
    map.map_stats.world_time+=30;
    for(int j=0;j<8;j++)await Game.NextFrame();
    Check((double)Read(Tracks()[who.id],"Time")==now,"停钟后偷跑");
    results.Add(new{key,person=who.id,now,school=Read(track,"School")});
}
await See(0);await See(1);Call(manager,"FocusMainWorld");
await Reload("visitors");
await See(1);await See(0);Call(manager,"FocusMainWorld");
foreach(long id in ids)Check((bool)Call(manager,"TryLeave",id),"离场失败");
await Load(initial);
for(int i=0;i<6;i++)await Game.NextFrame();
foreach(long id in ids)Check(!Tracks().Contains(id),"切换存档后轨迹残留");
return new{results,cleared=true};
