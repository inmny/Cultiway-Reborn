// 统一授予进阶。固定草地、人物站位、镜头与时间步长。只看稳定状态，剔除一次性的突破演出。
var panels=Resources.FindObjectsOfTypeAll<Canvas>().Where(x=>x.enabled).ToArray();
var clouds=UnityEngine.Object.FindObjectsOfType<Cloud>().SelectMany(x=>x.GetComponentsInChildren<SpriteRenderer>()).Where(x=>x.enabled).ToArray();
var expected=new Dictionary<long,string>();
var schools=new Dictionary<long,string>();
var verified=new List<object>();
var tally=System.IO.Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"grid-"+Guid.NewGuid().ToString("N")+".json");
var paths=new Cultiway.Core.Libraries.BaseCultisysAsset[]{Cultisyses.Xian,Cultisyses.Magic,Cultisyses.Knight,Cultisyses.Yao};
var lens=court+Vector2.up*1.39f;
zoom=6.4f;view=lens;
int sampled=0;float deviation=0;
void LockView(Camera cam){
 if(cam!=camera)return;
 cam.transform.position=new Vector3(lens.x,lens.y,cam.transform.position.z);
 cam.orthographicSize=zoom;
}
void Measure(Camera cam){
 if(cam!=camera)return;
 sampled++;
 deviation=Math.Max(deviation,Math.Max(Math.Abs(cam.orthographicSize-zoom),Vector2.Distance(lens,cam.transform.position)));
}
ActorExtend Prepare(Cultiway.Core.Libraries.BaseCultisysAsset path,int level){
 var animal=path==Cultisyses.Yao;
 var actor=World.world.units.createNewUnit(animal?"wolf":"human",offstage,pAdultAge:true,pSpawnWithItems:false);
 World.world.units.checkContainer();
 var e=actor.GetExtend();
 e.GetOrAddComponent<ElementRoot>()=new ElementRoot(new[]{0f,1.5f,2.5f,0f,0f,0f,0f,1f});
 // 只挑当前体系对照，移除试演人物随机附带的其他修炼资质。
 if(path!=Cultisyses.Magic&&e.E.HasComponent<Magic>())e.E.RemoveComponent<Magic>();
 if(path!=Cultisyses.Knight&&e.E.HasComponent<Knight>())e.E.RemoveComponent<Knight>();
 if(path!=Cultisyses.Xian&&e.E.HasComponent<Xian>())e.E.RemoveComponent<Xian>();
 if(animal){
  Check(YaoAwakeningService.TryAwakenByRain(e)||e.HasCultisys<Yao>(),"未启灵");
  if(level>=1)path.GrantToRealm(e,1);
  if(level>=2){
   e.GetCultisys<Yao>().MinorLevel=YaoSetting.QuenchBloodSteps;
   path.GrantToRealm(e,2);
   actor.setStatsDirty();actor.updateStats();
  }
  if(level>=3){
   Check(YaoCoreService.TryStartPreparation(e),"妖丹未准备");
   path.GrantNextRealm(e);
  }
  if(level==4){
   path.GrantNextRealm(e);
   Check(e.GetComponent<YaoBody>().TryGetForm(YaoFormIds.HumanForm,out _),"未生成可用人形");
   YaoFormPlanService.TrySwitchForm(e,YaoFormIds.HumanForm);
  }
 }else path.GrantToRealm(e,level);
 int actual=path.GetCurrentLevel(e);
 Check(actual==level,"未进阶 "+path.id+" "+level+" / "+actual);
 if(e.E.HasComponent<CultivationBreakthroughState>())e.E.RemoveComponent<CultivationBreakthroughState>();
 actor.setStatsDirty();actor.updateStats();actor.finishScale();actor.finishStatusEffect("invincible");actor.setHealth(actor.getMaxHealth());
 expected[actor.id]=path.id+"."+level;
 Place(actor,16);return e;
}
async Task Row(string title,ActorExtend[] row){
 Clear();
 for(int i=0;i<row.Length;i++)Stage(row[i].Base,(i-(row.Length-1)*.5f)*4.26f);
 FrameAt(lens,zoom);await Frames(10);
 var ids=row.Select(e=>e.Base.id).ToArray();
 Check(ids.All(id=>Tracks().Contains(id)),"人物缺席 "+title+" "+string.Join(",",ids)+" "+Tracks().Count);
 var stages=ids.Select(id=>Read(Tracks()[id],"SystemId")+"."+Read(Tracks()[id],"Level")).ToArray();
 for(int i=0;i<row.Length;i++){
  Check(stages[i]==expected[ids[i]],"显示错位 "+stages[i]);
  if(schools.TryGetValue(ids[i],out var name))Check((string)Read(Tracks()[ids[i]],"School")==name,"主形错位 "+name+" "+stages[i]+" "+Read(Tracks()[ids[i]],"School"));

 }
 int compared=Ink("Compared"),prior=sampled;
 await Take(title,()=>{foreach(var e in row)RunStatic("Systems.Render.CultivationPulseRenderSystem","ShowPractice",e.Base,paths.First(p=>p.id==(string)Read(Tracks()[e.Base.id],"SystemId")),1f);},94,36);
 Check(deviation<.001&&sampled>prior,"机位偏移 "+deviation+"/"+sampled);
 Check(Ink("Compared")>compared&&!(bool)Read(inkBatch,"Mismatch"),"并行抽检不符");
 verified.Add(new{title,stages,signs=ids.Select(id=>(string)Read(Tracks()[id],"School")??"").ToArray(),zoom,sampled,deviation,x=lens.x,y=lens.y,compared=Ink("Compared")-compared,marks=Ink("LastMarks")});
 // 每段单独落盘，保留与画面同次运行的取景和等级核对结果。
 System.IO.File.WriteAllText(tally,Newtonsoft.Json.JsonConvert.SerializeObject(new{records,verified}));
}
async Task Grid(Func<Task> show,WorldTile fixedSite=null){
try{
 Camera.onPreCull+=LockView;Camera.onPreRender+=Measure;
 foreach(var panel in panels)panel.enabled=false;
 foreach(var cloud in clouds)cloud.forceRenderingOff=true;
 // 仅在开录前选一次空场，避免云、山体或大景遮挡最左侧人物。各段共用选定位置。
 int best=int.MaxValue;var chosen=ground;
 var target=new RenderTexture(320,180,24,RenderTextureFormat.ARGB32);
 target.Create();var image=new Texture2D(320,180,TextureFormat.RGBA32,false);
 var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
 try{
  foreach(var area in fixedSite!=null ? new[]{fixedSite} : new[]{ground,World.world.GetTile(70,72),World.world.GetTile(140,168),World.world.GetTile(180,80),World.world.GetTile(80,160)}){
   if(area==null)continue;
   for(int x=-12;x<=12;x++)for(int y=-6;y<=9;y++){
    var tile=World.world.GetTile(area.x+x,area.y+y);
    if(tile==null)continue;
    if(tile.hasBuilding())tile.building.removeBuildingFinal();
    tile.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
   }
   lens=new Vector2(area.x+.5f,area.y+1.89f); FrameAt(lens,zoom);await Frames(12);
   camera.targetTexture=target;camera.Render();RenderTexture.active=target;
   image.ReadPixels(new Rect(0,0,320,180),0,0,false);image.Apply();
   camera.targetTexture=oldTarget;RenderTexture.active=oldActive;
   int cost=0;
   for(int x=8;x<312;x+=2)for(int y=52;y<135;y+=2){
    var color=image.GetPixel(x,y);
    if(color.g-color.b<.21f||color.g<color.r)cost++;
   }
   if(cost<best){best=cost;chosen=area;}
   if(best<15)break;
  }
 }finally{
  camera.targetTexture=oldTarget;RenderTexture.active=oldActive;
  target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(image);
 }
 ground=chosen;court=new Vector2(ground.x+.5f,ground.y+.5f);
 lens=court+Vector2.up*1.39f;view=lens;
 offstage=World.world.GetTile(ground.x+16,ground.y);
 FrameAt(lens,zoom);await Frames(10);
 sampled=0;deviation=0;
 inkBatch.GetType().GetProperty("Verify",F).SetValue(inkBatch,true);
 await show();
}finally{
 Camera.onPreCull-=LockView;Camera.onPreRender-=Measure;
 if(Cultiway.Content.Visuals.PixelFx.PixelFxExport.Recording)Cultiway.Content.Visuals.PixelFx.PixelFxExport.End();
 inkBatch.GetType().GetProperty("Verify",F).SetValue(inkBatch,false);
 foreach(var cloud in clouds)if(cloud!=null)cloud.forceRenderingOff=false;
 foreach(var panel in panels)if(panel!=null)panel.enabled=true;
 Config.ui_main_hidden=false;
}
}
