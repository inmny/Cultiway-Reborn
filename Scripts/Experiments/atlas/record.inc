// 在同一演武视野抽取独立的前后画层。放大只改副本的试演倍率。
int lo=__LO__,hi=__HI__;
var folder=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"atlas");
Directory.CreateDirectory(folder);
var image=new Texture2D(384,320,TextureFormat.RGBA32,false);
var rows=new List<object>();var failed=new List<string>();
void Capture(object session,string layer,FileStream stream){
 var old=RenderTexture.active;
 try {
  RenderTexture.active=(RenderTexture)Read(session,layer);
  image.ReadPixels(new Rect(0,0,384,320),0,0,false);
  var data=image.GetRawTextureData();stream.Write(data,0,data.Length);
 } finally{RenderTexture.active=old;}
}
try{
 int i=-1;
 foreach(var entry in catalog.Cast<object>().ToArray()){
  i++;
  if(i<lo||i>=hi)continue;
  var id=(string)Read(Read(entry,"Item1"),"Id");
  var basis=(SpellRecipe)Read(entry,"Item2");
  if(!(bool)classify.Invoke(null,new object[]{basis}))continue;
  Rect? fixedView=null;
  for(int mult=1;mult<=2;mult++){
   try{
    var recipe=(SpellRecipe)typeof(SpellRecipe).GetMethod("Copy",flags).Invoke(basis,new object[]{null});
    typeof(SpellRecipe).GetField("TrialScale",flags).SetValue(recipe,(float)mult);
    using var session=(IDisposable)create.Invoke(null,new object[]{recipe});
    if(session==null)throw new Exception("未受理");
    var scene=Read(session,"Scene");var batch=Read(Read(scene,"Casts"),"Ink");
    var viewport=Read(session,"viewport");var draw=viewport.GetType().GetMethod("Draw",flags);
    fixedView??=(Rect)Read(session,"View");
    rehearsal.GetProperty("ComparisonView",flags).SetValue(session,fixedView);
    using var output=File.Create(Path.Combine(folder,id+"-"+mult+".raw"));
    var frames=new List<object>();int peak=0;
    for(int tick=0;tick<300&&!(bool)Read(session,"Finished");tick++){
     advance.Invoke(session,new object[]{.08f});peak=Math.Max(peak,(int)Read(batch,"LastMarks"));
     var events=(SpellEventKind)Read(session,"FrameEvents");
     if(tick>48&&events==0&&tick%5!=0)continue;
     draw.Invoke(viewport,new object[]{fixedView,Read(session,"foreground"),null});
     Capture(session,"Ground",output);Capture(session,"Image",output);
     frames.Add(new{t=Read(scene,"Time"),events=events.ToString()});
    }
    rows.Add(new{i,id,mult,frames,width=fixedView.Value.width,peak,material=Read(basis,"Material"),finished=Read(session,"Finished"),released=Read(scene,"Released")});
   }catch(Exception ex){failed.Add(id+ex.ToString());}
  }
  if(i%4==0)await Game.NextFrame();
 }
 File.WriteAllText(folder+"/rows.json",Newtonsoft.Json.JsonConvert.SerializeObject(rows));
 return new{folder,count=rows.Count,failed};
}catch(Exception e){return new{error=e.ToString()};}
finally{UnityEngine.Object.Destroy(image);}
