async Task<object> Play(int branch,bool capture,bool distant){
 await Restore(startFile);
 var rootDir=Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT");
 var centre=new Vector2(68.35f,74.7f);float size=distant?52f:8.65f;
 float drift=0;int oldRate=Time.captureFramerate;
 void Lock(Camera cam){
  if(cam!=camera)return;
  cam.transform.position=new Vector3(centre.x,centre.y,cam.transform.position.z);
  cam.orthographicSize=size;
 }
 void Measure(Camera cam){
  if(cam==camera)drift=Math.Max(drift,Math.Max(Vector2.Distance(centre,cam.transform.position),Math.Abs(size-cam.orthographicSize)));
 }
 var ui=Resources.FindObjectsOfTypeAll<Canvas>().Where(c=>c.enabled).ToArray();
 string take="";
 var extra=new List<string>();
 async Task Roll(){
  Config.paused=true;
  Cultiway.Content.Visuals.PixelFx.PixelFxExport.End();
  await Game.WaitUntil(()=>!Cultiway.Content.Visuals.PixelFx.PixelFxExport.Recording,2400);
  var part=Cultiway.Content.Visuals.PixelFx.PixelFxExport.Begin("照水 · 续卷",60,60,rootDir,
   new{scene="同一场景暂停换卷，不跳过模拟时间",branch,distant});
  extra.Add(part);
  Config.paused=false;
 }
 try{
  if(branch==4)PrepareWeather(false);
  FrameAt(centre,size);Camera.onPreCull+=Lock;Camera.onPreRender+=Measure;
  foreach(var c in ui)c.enabled=false;
  await Frames(7);
  if(capture)take=Cultiway.Content.Visuals.PixelFx.PixelFxExport.Begin("照水渡劫 "+branch,60,60,rootDir,
    new{scene="预置元婴九重、体质、资源、城仓与工人，实际九轮煞风、触地和后续交割",branch,distant});
  double matured=-1,gathered=-1;
  double start=Now(),commit=-1,manifest=-1,breakAt=-1,answer=-1,done=-1,plant=-1,accelerate=-1;
  var diag="";
  int wood=city.getResourcesAmount("wood"),stone=city.getResourcesAmount("stone"),healed=0;
  double[] waves=new double[9],steps=new double[5],pavers=new double[3];
  var audit=new List<string>();
  object sign=null,body=null,cross=null,lot=null,sky=null;
  long skyId=0,relic=0,seed=0,anchorId=0;
  string attempt="",result="";
  Time.captureFramerate=20;Config.setWorldSpeed("x1",false);Config.paused=false;
  for(int f=0;f<3500;f++){
   await Frames();double age=Now()-start;
   if(capture&&age>20*(extra.Count+1)&&(age<33||branch==0&&!distant))await Roll();
   if(!who.isAlive())break;
   if(attempt==""&&age>=1)attempt=TryRise();
   if(attempt!=""){
    int n=Survived();
    for(int k=0;k<n;k++)if(waves[k]==0)waves[k]=age;
    if(Running()&&who.getHealth()<who.getMaxHealth()*.35f){who.setHealth(who.getMaxHealth());healed++;}
    if(!Running()&&commit<0){
     if(pathsLevel()<4)result=TryRise();
     if(pathsLevel()==4)commit=age;
    }
   }
   if(commit>0){
    sign??=Rising();cross??=Ferry();
    if(sign!=null){
     int step=(int)Read(sign,"Step");
     if(diag==""&&step>0){
      var src=Read(sign,"Source");
      diag=Read(src,"Path")+"/"+Read(sign,"Settlement")+"/"+Read(src,"X")+","+Read(src,"Y")+" "+Cultiway.Content.Combat.SkillV4.WorldInfluence.Rules.Allowed+" "+string.Join(" ",Enumerable.Range(-3,7).Select(i=>Here(i).Type.id+":"+Here(i).zone?.city?.id+":"+Here(i).building?.asset?.id));
     }
     for(int k=0;k<step;k++)if(steps[k]==0)steps[k]=age;
     if(step>=2&&answer<0)answer=age;
     skyId=(long)Read(sign,"SkyId");
     if(skyId>0)sky??=SkyOf(skyId);
     if(body==null&&(body=Read(sign,"Body"))!=null)manifest=age;
     if(body!=null){
      if(branch==1&&breakAt<0&&age>manifest+1.25){Cut(body,0);breakAt=age;}
      if(branch==2&&breakAt<0&&age>manifest+1.25){Cut(body,2);breakAt=age;}
      relic=(long)Read(body,"Relic");
      if(relic>0)lot??=Lot(relic);
     }
    }
    if(cross!=null){
     if(age>commit+6&&audit.Count<6&&age-commit>=6+audit.Count*1.4){
      var logs=crew.Select(id=>{var a=map.units.get(id);return a==null?"missing":a.current_position+"/"+a.city?.id+"/"+a.is_moving+"/"+a.isWarrior()+"/"+a.canWork()+"/"+a.isImmovable();});
      audit.Add(age+" "+Read(cross,"Banks")+" "+Read(cross,"Hand")+" "+Read(cross,"From")+" "+Read(cross,"To")+" "+Read(cross,"Paid")+" "+city.getResourcesAmount("wood")+" "+string.Join(" ",logs));
     }
     anchorId=(long)Read(cross,"Anchor");
     for(int k=0;k<(int)Read(cross,"Paved");k++)if(pavers[k]==0)pavers[k]=age;
     seed=(long)Read(cross,"Seedling");
     if(seed>0&&plant<0)plant=age;
     if(Ferry()==null&&done<0)done=age;
    }
    if(age-commit>10.5&&accelerate<0){WorldCalendar.SetDaySeconds(.1f);accelerate=age;}
   }
   if(lot!=null){
    if(matured<0&&(bool)Read(lot,"Ripe"))matured=age;
    if(gathered<0&&(int)Read(lot,"Left")==0)gathered=age;
   }
   if(age>(capture?59:30)||(branch>0||distant)&&age>=33)break;
  }
  Config.paused=true;
  int pathsLevel()=>Cultisyses.Xian.GetCurrentLevel(pilgrim);
  int left=city.getResourcesAmount("wood"),stoneLeft=city.getResourcesAmount("stone");
  var budget=sign==null?null:Read(sign,"Budget");
  string Encode(object x)=>Newtonsoft.Json.JsonConvert.SerializeObject(x);
  return new{diag,audit,startFile,take,extra,master,matured,gathered,branch,distant,drift,elapsed=Now()-start,healed,stores,wood,stone,left,stoneLeft,attempt,result,commit,manifest,breakAt,answer,done,plant,accelerate,waves,steps,pavers,
   level=pathsLevel(),alive=who.isAlive(),skyId,sky=sky==null?null:Encode(Read(sky,"Receipt")),relic,ripe=lot==null?null:Read(lot,"Ripe"),stored=lot==null?null:Read(lot,"Stored"),climate=lot==null?null:Read(lot,"Climate"),
   seed,anchorId,paved=Paving(),pillar=map.buildings.get(anchorId)!=null,body=Encode(body),budget=Encode(budget),cross=Encode(cross)};
 }finally{
  Config.paused=true;Time.captureFramerate=oldRate;
  if(Cultiway.Content.Visuals.PixelFx.PixelFxExport.Recording){
   Cultiway.Content.Visuals.PixelFx.PixelFxExport.End();
   await Game.WaitUntil(()=>!Cultiway.Content.Visuals.PixelFx.PixelFxExport.Recording,2400);
  }
  Camera.onPreCull-=Lock;Camera.onPreRender-=Measure;foreach(var c in ui)if(c!=null)c.enabled=true;
  Config.ui_main_hidden=false;
 }
}
