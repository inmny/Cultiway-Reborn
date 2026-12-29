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
