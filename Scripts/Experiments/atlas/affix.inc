// 只在已有的候选中取影响体量、阵位、航向和折返的词条。每份草稿独立编译，不登记到世界。
var rows=new List<object>();var errors=new List<string>();
var options=Find("SpellV4Catalog").GetMethod("AffixOptions",flags);
var compile=Find("SpellV4Creations").GetMethod("TryCompile",flags);
var design=Find("SpellV4Design");
var choose=new HashSet<string>{"gather_force_deep","scale_growth","scale_intake","scale_divide","scale_store",
 "sky_fall","arc","flank_flight","dive_flight","orbit_release_deep","return_sweep","row_three","three_beats"};
var folder=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"affixes");
Directory.CreateDirectory(folder);
try{
 foreach(var entry in catalog.Cast<object>().ToArray()){
  string id=(string)Read(Read(entry,"Item1"),"Id");
  if(!(bool)classify.Invoke(null,new object[]{Read(entry,"Item2")}))continue;
  foreach(var kind in ((string[])options.Invoke(null,new object[]{id})).Where(choose.Contains)){
   try{
    object spec=Newtonsoft.Json.Linq.JObject.FromObject(new{Rules=3,Basis=id,Affixes=new[]{kind}}).ToObject(design);
    object product=compile.Invoke(null,new[]{spec});
    if(product==null){errors.Add(id+" "+kind+" 组合被拒");continue;}
    var recipe=Read(product,"Recipe");
    using var session=(IDisposable)create.Invoke(null,new[]{recipe});
    if(session==null){errors.Add(id+" "+kind+" 无法演武");continue;}
    var scene=Read(session,"Scene");var ink=Read(Read(scene,"Casts"),"Ink");
    int peak=0;
    for(int t=0;t<300&&!(bool)Read(session,"Finished");t++){
     advance.Invoke(session,new object[]{.106f});
     peak=Math.Max(peak,(int)Read(ink,"LastMarks"));
    }
    rows.Add(new{id,kind,peak,finished=Read(session,"Finished"),released=Read(scene,"Released"),events=Read(session,"Events").ToString()});
   }catch(Exception e){errors.Add(id+" "+kind+" "+e.GetBaseException().Message);}
  }
  await Game.NextFrame();
 }
 File.WriteAllText(folder+"/trials.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{rows,errors}));
 return new{dir=folder,count=rows.Count,fail=errors.Count,head=errors.Take(4).ToArray()};
}catch(Exception e){return new{error=e.ToString()};}
