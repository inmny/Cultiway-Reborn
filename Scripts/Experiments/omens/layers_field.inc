// 固定机位从真正的游戏相机读取。相机目标含深度缓冲。
var outRoot=Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT");
var map=World.world;
void Lay(Actor a,Vector2 point){
 a.finishScale();a.stopForce();a.stopMovement();a.cancelAllBeh();
 var tile=map.GetTile(Mathf.FloorToInt(point.x),Mathf.FloorToInt(point.y));
 a.setCurrentTilePosition(tile);a.current_position=point;a.setCurrentTile(tile);a.updatePos();a.makeWait(60f);
}
void RecordFrame(string path){
 var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
 var buffer=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
 var shot=new Texture2D(1280,720,TextureFormat.RGB24,false);
 try{
  camera.targetTexture=buffer;camera.ResetProjectionMatrix();camera.Render();RenderTexture.active=buffer;
  shot.ReadPixels(new Rect(0,0,1280,720),0,0,false);shot.Apply();
  var bytes=ImageConversion.EncodeToPNG(shot);
  Check(bytes.Length>24000,"取景为空");
  System.IO.File.WriteAllBytes(path,bytes);
 }finally{
  camera.targetTexture=oldTarget;RenderTexture.active=oldActive;
  RenderTexture.ReleaseTemporary(buffer);UnityEngine.Object.Destroy(shot);
 }
}
