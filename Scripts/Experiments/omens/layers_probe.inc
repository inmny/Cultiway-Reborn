// 从游戏镜头实际提交的批次取数，连同归属一起核对，避免只验证生产者。
var batchType=typeof(ActorExtend).Assembly.GetType("Cultiway.Core.Visuals.WorldEffects.WorldEffectBatch",true);
var painter=Cultiway.ModClass.I.GeneralRenderSystems.ChildSystems.OfType<Cultiway.Core.Visuals.Forms.FormNativeRenderSystem>().Single();
long[] Owners(){
 Call(painter,"OnUpdateGroup");
 var prior=camera.targetTexture;
 var buffer=RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32);
 try{
  camera.targetTexture=buffer;camera.ResetProjectionMatrix();camera.Render();
  var pass=camera.GetComponent<Cultiway.Core.Visuals.Forms.FormNativeScenePass>();
  Check(((IList)Read(pass,"hidden")).Count==0,"相机仍在隐藏原图");
  var view=Read(pass,"effects");
  return ((IEnumerable)Read(view,"order")).Cast<object>().Select(k=>(long)Read(k,"Item2")).ToArray();
 }finally{camera.targetTexture=prior;RenderTexture.ReleaseTemporary(buffer);}
}
