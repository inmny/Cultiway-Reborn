// 从游戏相机直接取帧。各组人物不换机位，不向相机挂额外角色或特效。
var dir=System.IO.Path.Combine(outRoot,"ways-"+Guid.NewGuid().ToString("N"));
System.IO.Directory.CreateDirectory(dir);
int frameNo=0;
var panels=Resources.FindObjectsOfTypeAll<Canvas>().Where(v=>v.enabled).ToArray();
var clouds=UnityEngine.Object.FindObjectsOfType<Cloud>().SelectMany(c=>c.GetComponentsInChildren<SpriteRenderer>()).Where(c=>c.enabled).ToArray();
var lookAt=center+Vector2.up*.92f;float lens=3.32f;
void Lock(Camera view){if(view==camera)FrameAt(lookAt,lens);}
async Task Fix(){
 foreach(var v in panels)v.enabled=false;
 foreach(var cloud in clouds)cloud.enabled=false;
 for(int x=-10;x<=10;x++)for(int y=-6;y<=6;y++){
  var spot=GroundAt(x,y);
  if(y< -1-Math.Abs(x+2)%3 && y< -1 || y<0 && x>6)spot.setTileTypes(TileLibrary.shallow_waters,null);
 }
 foreach(var k in new[]{GroundAt(-5,2),GroundAt(-6,1),GroundAt(5,3),GroundAt(6,2),GroundAt(0,3)}) {
  if(!k.hasBuilding())map.buildings.addBuilding("tree_green_1",k,pCheckForBuild:false);
 }
 map.buildings.checkContainer();
 Camera.onPreCull+=Lock;Lock(camera);
 Config.paused=false;await Frames(12);Config.paused=true;
 foreach(var v in panels)if(v)v.enabled=false;
 await Frames(4);
}
void Collect(){
 Lock(camera);
 RecordFrame(System.IO.Path.Combine(dir,(frameNo++).ToString("D5")+".png"));
}
void ReleaseView(){
 Camera.onPreCull-=Lock;
 foreach(var v in panels)if(v)v.enabled=true;
 foreach(var cloud in clouds)if(cloud)cloud.enabled=true;
 Config.ui_main_hidden=false;Config.paused=true;
}
