// 从已确认六神的存档分别交割三对不同真神。战利品必须来自地面，不能凭空补一份。
await Load(Directory.GetDirectories(Path.GetDirectoryName(initial),"aspects-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First());
var team=((IDictionary)Read(Ledger(),"People")).Keys.Cast<long>().Select(id=>map.units.get(id)).OrderBy(a=>Number(Profile(a),"Path")).ToArray();
var keepers=new[]{team[0],team[2],team[4]};
var results=new List<object>();
object View(Actor a)=>Use(domain+"PotionAspects","Read",a);
var places=team.Select(x=>x.current_tile).ToArray();
for(int i=0;i<keepers.Length;i++){
    var a=keepers[i];var p=Profile(a);
    int partner=Number(p,"Partner");
    var other=team[partner];
    long former=other.id;
    Check(!(bool)Use(domain+"PotionRites","Begin",a),"未取得第二件实物就显化");
    var at=other.current_tile;
    other.die(true);
    Place(a,at);
    Check(Profile(other)==null&&(bool)Book("PickUp",a.id,at.tile_id),"未能取得配对原件 "+partner);
    Check(Read(Read(View(a),"State"),"Seal").ToString()=="Throne","持有被误当成已掌握");
    Check((bool)Use(domain+"PotionRites","Begin",a)&&!(bool)Use(domain+"PotionRites","Begin",a),"无法合相 "+partner);
    var aspect=View(a);
    Check(Read(Read(aspect,"State"),"Seal").ToString()=="Paired"&&((IList)Read(p,"Pledged")).Count==3,"合相缺件");
    results.Add(new{keeper=a.id,former,main=Read(Read(aspect,"Style"),"Id"),second=Read(Read(aspect,"Partner"),"Id")});
}
var ids=keepers.Select(a=>a.id).ToArray();
var dir=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"pillars-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
var camera=map.camera;
var centre=places[1];
var canvas=Resources.FindObjectsOfTypeAll<Canvas>().Where(b=>b.enabled).ToArray();
var display=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==Part("Systems.Render.RealmDisplayRenderSystem"));
var presence=Read(display,"presence");
IDictionary Tracks()=>(IDictionary)AccessTools.Field(presence.GetType(),"previous").GetValue(null);
void Center(){
    camera.transform.position=new Vector3(centre.x+.5f,centre.y+1.7f,camera.transform.position.z);
    MoveCamera.instance.forceZoom(10);map.setZoomOrthographic(10);Config.ui_main_hidden=true;map.console.Hide();
}
for(int i=0;i<3;i++)Place(keepers[i],places[i]);
try{
    foreach(var b in canvas)if(b)b.enabled=false;
    Center();
    for(int j=-9;j<72;j++){
        Center();map.map_stats.world_time+=.04;await Game.NextFrame();
        if(j<0)continue;
        if(j==4)foreach(var id in ids)Check(Tracks().Contains(id)&&Read(Tracks()[id],"Seal").ToString()=="Paired","合相未入镜 "+id);
        Screen.Capture(Path.Combine(dir,j.ToString("D4")+".png"));
    }
    for(int j=0;j<5;j++)await Game.NextFrame();
}finally{foreach(var b in canvas)if(b)b.enabled=true;Config.ui_main_hidden=false;}
await Reload("seals");
foreach(var id in ids){
    var a=map.units.get(id);
    Check(Read(Read(View(a),"State"),"Seal").ToString()=="Paired"&&Read(View(a),"Partner")!=null,"读档丢失配对");
}
// 卷内使用同一持有人。更换人物后重绘两层，关卷必须归还画布。
var portrait=Activator.CreateInstance(Part("Systems.Render.RealmDisplayRenderSystem+Portrait"),true);
try{
    foreach(var id in ids){
        Check((bool)Call(portrait,"Bind",map.units.get(id).GetExtend()),"卷内未能绑定");
        Call(portrait,"Draw",.43f,new Rect(-8,-8,16,16));
        Check(Read(Read(portrait,"aspect"),"Seal").ToString()=="Paired"&&Read(portrait,"Behind")!=null&&Read(portrait,"Above")!=null,
              "卷内正背两层或双印丢失");
    }
}finally{Call(portrait,"Clear");}
Check(Read(portrait,"Above")==null&&Read(portrait,"Behind")==null,"关卷未释放");
return new{dir,frames=72,ids,results,portraits=ids.Length};
