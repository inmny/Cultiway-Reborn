from pathlib import Path
s=Path('Scripts/UiTests/verify_spell_ink_fields.script').read_text()
s=s.replace('var map = World.world;', '''var map = World.world;
var camera=map.camera;
var dir=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"fields");
Directory.CreateDirectory(dir);
void Photo(string path){
 var old=camera.targetTexture;var active=RenderTexture.active;
 var buffer=RenderTexture.GetTemporary(768,432,24,RenderTextureFormat.ARGB32);
 var shot=new Texture2D(768,432,TextureFormat.RGB24,false);
 try{
  camera.targetTexture=buffer;camera.ResetProjectionMatrix();camera.Render();RenderTexture.active=buffer;
  shot.ReadPixels(new Rect(0,0,768,432),0,0,false);
  File.WriteAllBytes(path,ImageConversion.EncodeToJPG(shot,96));
 }finally{
  camera.targetTexture=old;RenderTexture.active=active;
  RenderTexture.ReleaseTemporary(buffer);UnityEngine.Object.Destroy(shot);
 }
}
''').replace('        for (int j = 0; j < 150','        int frame=0;\n        for (int j = 0; j < 150').replace('            if (!sent', '''            if(map.getCurWorldTime()-start>=frame*.05){
             camera.transform.position = new Vector3(x-1.2f,y+1,camera.transform.position.z);
             camera.orthographicSize=5;
             Photo(Path.Combine(dir,name+"-"+(frame++).ToString("D3")+".jpg"));
            }
            if (!sent''').replace('finally\n{','catch(Exception ex){return new{dir,error=ex.ToString()};}\nfinally\n{').replace('return observations;', 'return new{dir,observations};')
print(s)
