// 录制固定步进的正式画面。预置场地、书版与储备，武器和身体的结算均沿用游戏入口。
WorldCalendar.SetDaySeconds(5f);
// 优先在林缘取景，保留周围原版地貌。
bool Grass(WorldTile t)=>t!=null&&t.Type.ground&&!t.Type.block&&!t.Type.damage_units&&!t.Type.mountains&&!t.Type.rocks;
var patch=World.world.tiles_list.Where(t=>t.x>18&&t.y>12&&t.x<MapBox.width-18&&t.y<MapBox.height-12&&Grass(t))
 .FirstOrDefault(t=>Enumerable.Range(-5,11).All(x=>Enumerable.Range(-3,9).All(y=>{
  var spot=World.world.GetTile(t.x+x,t.y+y);
  return Grass(spot)&&(Math.Abs(x)>3||!spot.hasBuilding()&&(Math.Abs(x)>2||Math.Abs(y)>1||spot.top_type==TopTileLibrary.grass_low));
 })));
if(patch!=null)ground=patch;
var court=new Vector2(ground.x+.5f,ground.y+.5f);
var records=new List<object>();
var offstage=World.world.GetTile(ground.x+13,ground.y);
if(patch==null)for(int x=-7;x<=7;x++)for(int y=-3;y<=5;y++){
 var tile=World.world.GetTile(ground.x+x,ground.y+y);
 if(tile.building!=null)tile.building.removeBuildingFinal();
 tile.setTileTypes(TileLibrary.soil_low, TopTileLibrary.grass_low);
}
void Place(Actor a,float offset,float y=0){
 var point=court+new Vector2(offset,y);
 a.finishScale();a.stopMovement();a.stopForce();a.cancelAllBeh();
 a.current_position=point;a.setCurrentTile(World.world.GetTile((int)point.x,(int)point.y));a.updatePos();
}
ActorExtend Visitor(string name,int level=1){
 var e=Human(offstage,level,name);Focus(e);return e;
}
var cast=new List<Actor>();
void Stage(Actor a,float x=0,float y=0){Place(a,x,y);cast.Add(a);}
void Clear(){
 foreach(var a in cast)Place(a,13);
 cast.Clear();Step(2.1);
}
var view=court+Vector2.up*.87f;
float zoom=3.5f;
async Task Take(string title,Action act,int duration=54,int actionFrame=7,Action<int> animate=null){
 FrameAt(view,zoom);await Frames(6);
 var folder=Cultiway.Content.Visuals.PixelFx.PixelFxExport.Begin(title,60f,60,Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),
  new{step=1d/30,scene="脚本预置人物、书版和资源，固定步进，按真实结果绘制"});
 var active=typeof(Cultiway.Content.Visuals.PixelFx.PixelFxExport).GetField("active",F).GetValue(null);
 int peak=0;
 for(int i=0;i<duration+14;i++){
  if(i==actionFrame)act();
  animate?.Invoke(i);
  FrameAt(view,zoom);
  await Game.WaitUntil(()=>(int)Read(active,"frameCount")>i||!Cultiway.Content.Visuals.PixelFx.PixelFxExport.Recording,180);
  Step(1d/30);
  peak=Math.Max(peak,Count("LastMarks"));
 }
 Cultiway.Content.Visuals.PixelFx.PixelFxExport.End();
 await Game.WaitUntil(()=>!Cultiway.Content.Visuals.PixelFx.PixelFxExport.Recording,2500);
 Check(Cultiway.Content.Visuals.PixelFx.PixelFxExport.LastError==null,"录像失败 "+Cultiway.Content.Visuals.PixelFx.PixelFxExport.LastError);
 records.Add(new{title,folder,peak,frames=Read(active,"frameCount")});
}
FrameAt(view,zoom);await Frames(18);
