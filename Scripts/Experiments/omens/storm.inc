// 所有对照先从同一份升境前存档读入。角色与档名来自 storm_start 回执。
var folder=Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT");
var sheet=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"storm.json")));
var roster=sheet["ids"].ToObject<long[]>();
var origin=(string)sheet["input"];
var burst=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==T("Systems.Render.BreakthroughVisualSystem"));
var layer=Read(burst,"drawing");
int Marks(object pen)=>((IList)Read(pen,"sprites")).Count;
var skyArt=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==T("Systems.Render.SpiritVeinWorldSignSystem"));
var rise=events.GetType().GetMethod("Risen",F);
var people=new List<ActorExtend>();
var heldSigns=new List<object>();
var pivot=new Vector2(116.5f,123.5f);
async Task Restart(float size){
 await Load(origin);
 camera=map.camera;zoom=size;
 Call(manager,"FocusMainWorld");
 FrameAt(pivot,size);await Frames(12);
 people.Clear();heldSigns.Clear();
 Randy.resetSeed(8519);
 foreach(long id in roster)people.Add(map.units.get(id).GetExtend());
}
void EnterAll(int count){
 var sys=Cultisyses.Xian;
 for(int i=0;i<count;i++){
  var e=people[i];
  sys.GrantNextRealm(e);
  Check(sys.GetCurrentLevel(e)==4,"前置境界不符 "+i);
  var evt=new Cultiway.Core.Progression.ProgressionCommittedEvent(e,sys,"sample",Cultiway.Core.Progression.ProgressionKind.Major,Cultiway.Core.Progression.ProgressionMode.Natural,3,4);
  rise.Invoke(null,new object[]{evt});
 }
 heldSigns.AddRange(OmensNow().Cast<object>());
}
void Advance(){
 Step(.05);Call(events,"AdvanceSigns");
 map.buildings.checkContainer();map.units.checkContainer();
}
object[] CaptureLedger()=>heldSigns.Select(s=>{
 var src=Read(s,"Source");var body=Read(s,"Body");
 return (object)new{owner=Read(src,"Owner"),id=Read(s,"Id"),level=Read(src,"Level"),path=Read(src,"Path").ToString(),
 x=Read(src,"X"),y=Read(src,"Y"),space=Read(src,"Space"),phase=Read(s,"Step"),voices=Read(s,"Voices"),fact=Read(s,"FactId"),
 sky=Read(s,"SkyId"),paid=Newtonsoft.Json.JsonConvert.SerializeObject(Read(s,"Budget")),reached=body==null?0:(int)Read(body,"Reached"),material=body==null?0L:(long)Read(body,"Relic")};
}).ToArray();
