// 同一亿人城册上预置六途径各二十名半神。只检查真实近景、退远和回到原世界后的画层。
await Load(saved);
city=map.cities.list.OrderByDescending(c=>c.units.Count).First();spot=city.getTile();
var residents=city.units.First(a=>a.isAlive()&&a.subspecies!=null);
var actors=new List<Actor>();
for(int i=0;i<120;i++){
    var a=map.units.createNewUnit("human",spot,pSubspecies:residents.subspecies,pAdultAge:true,pSpawnWithItems:false);
    a.setCulture(residents.culture);a.joinKingdom(city.kingdom);a.joinCity(city);
    if(a.GetExtend().HasCultisys<Magic>())a.GetExtend().E.RemoveComponent<Magic>();
    a.data.set("cw.potion.blood",100);a.updateStats();actors.Add(a);
}
map.units.checkContainer();

var ground=map.tiles_list.First(t=>t.x>25&&t.y>25&&t.x<MapBox.width-25&&t.y<MapBox.height-25&&t.zone_city==null&&
    Enumerable.Range(-16,33).All(i=>map.GetTile(t.x+i,t.y).Type.ground&&!map.GetTile(t.x+i,t.y).Type.block));
for(int i=0;i<actors.Count;i++){
    var a=actors[i];AscendTo(a,i%6,4);
    var t=map.GetTile(ground.x-14+i%15*2,ground.y-7+i/15*2);
    t.setTileTypes(TileLibrary.soil_low,null);
    Place(a,t);a.setStatsDirty();a.updateStats();
}
Refresh();
var camera=map.camera;
var renderer=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==Part("Systems.Render.RealmDisplayRenderSystem"));
var presence=Read(renderer,"presence");
var ink=Read(presence,"batch");
var verify=AccessTools.Property(ink.GetType(),"Verify");
IDictionary Tracks()=>(IDictionary)AccessTools.Field(presence.GetType(),"previous").GetValue(null);

async Task LookAt(int zoom){
    for(int j=0;j<12;j++){
        camera.transform.position=new Vector3(ground.x+.5f,ground.y+.5f,camera.transform.position.z);
        MoveCamera.instance.forceZoom(zoom);map.setZoomOrthographic(zoom);await Game.NextFrame();
    }
}
try{
    verify.SetValue(ink,true);
    int start=Number(ink,"Compared");
    await LookAt(10);
    int visible=actors.Count(a=>a.is_visible);
    int near=actors.Count(a=>Tracks().Contains(a.id));
    int marks=Number(ink,"LastMarks");
    Check(visible>=100&&near>0&&Tracks().Count<=48&&marks>0,"近景人数异常 "+visible+"/"+near+"/"+Tracks().Count+"/"+marks);
    var shown=actors.First(a=>Tracks().Contains(a.id));
    Set(Profile(shown),"HiddenUntil",map.getCurWorldTime()+10d);
    await LookAt(10);
    Check(!Tracks().Contains(shown.id),"隐匿残影");
    Set(Profile(shown),"HiddenUntil",0d);
    await LookAt(80);
    int far=actors.Count(a=>Tracks().Contains(a.id));
    Check(far==0,"远景残影 "+far);
    await LookAt(10);
    int restored=actors.Count(a=>Tracks().Contains(a.id));
    int compared=Number(ink,"Compared")-start;
    Check(restored==near&&compared>0&&!(bool)Read(ink,"Mismatch"),"返回近景异常 "+restored+"/"+near+"/"+compared);
    // 让原版寻路接手移动。检查同一人确实离开出发点，且画层更新了脚点和拖尾。
    var starts=actors.ToDictionary(a=>a.id,a=>a.current_position);
    foreach(var a in actors)a.goTo(ground);
    var moved=new HashSet<long>();
    try{
        Game.Resume();Config.paused=false;
        for(int frame=0;frame<48;frame++){
            await Game.NextFrame();
            foreach(var a in actors){
                if(!Tracks().Contains(a.id)||moved.Contains(a.id))continue;
                var track=Tracks()[a.id];
                var foot=(Vector2)Read(track,"At");
                if((a.current_position-starts[a.id]).sqrMagnitude>.04f&&(foot-starts[a.id]).sqrMagnitude>.01f&&
                    (foot-a.current_position).sqrMagnitude<1&&((Vector2)Read(track,"Wake")).sqrMagnitude>.0001f)
                    moved.Add(a.id);
            }
        }
    }finally{await Pause();}
    compared=Number(ink,"Compared")-start;
    Check(moved.Count>0&&!(bool)Read(ink,"Mismatch"),"走动时未跟随脚点或并行绘制不符 "+moved.Count);
    Validate();
    await Load(initial);
    Check(((IDictionary)Read(Ledger(),"People")).Count==0,"旧身份残留");
    return new{visible,near,far,restored,marks,compared,walking=moved.Count};
}finally{verify.SetValue(ink,false);}
