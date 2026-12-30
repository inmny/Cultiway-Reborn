Call(manager,"FocusMainWorld");await Frames(4);
var art=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==T("ResultArt"));
var batch=Read(art,"batch");
int Count(string field)=>(int)Read(batch,field);
IDictionary Scenes()=>(IDictionary)T("ResultArt").GetField("scenes",F).GetValue(null);
var camera=World.world.camera;
void FrameAt(Vector2 at,float zoom){
 camera.transform.position=new Vector3(at.x,at.y,camera.transform.position.z);
 MoveCamera.instance.forceZoom(zoom);camera.orthographicSize=zoom;World.world.setZoomOrthographic(zoom);
 World.world.console.Hide();Config.ui_main_hidden=true;Tooltip.hideTooltipNow();
}
void Step(double seconds)=>World.world.map_stats.world_time+=seconds;
var display=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.Single(s=>s.GetType()==T("Systems.Render.RealmDisplayRenderSystem"));
var natural=Read(display,"presence");
var inkBatch=Read(natural,"batch");
int Ink(string name)=>(int)Read(inkBatch,name);
IDictionary Tracks()=>(IDictionary)natural.GetType().GetField("previous",F).GetValue(null);
// 读取主界已经登记的画稿，只取名字与身份，不依赖录像是否开启。
bool HasResult(Actor target,string name,Actor source=null)=>Scenes()[0L] is IEnumerable list &&
 list.Cast<object>().Any(t=>(long)Read(t,"Owner")==target.id&&(long)Read(t,"Sender")== (source?.id??0L)&&
 (string)Read(Read(t,"Cue"),"Name")==name);
