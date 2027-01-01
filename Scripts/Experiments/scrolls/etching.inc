// 对每件允许持用的实际兵器取这一招的战魂笔法。测试纹路随握点、段号和受力传递，不开第二场施放。
var tokenType=T("Visuals.PixelFx.InkToken");
var gearCtor=tokenType.GetConstructors(F).Single();
var pigment=T("Visuals.PixelFx.Pigment").GetField("Bronze",F).GetValue(null);
var skill=T("KnightCombat.WeaponCombatProfile");
var jobs=new List<(string name,Delegate body,object origin,object armed)>();
var moves=new HashSet<string>();
var args=poseCtor.GetParameters();
foreach(string group in new[]{"sword","spear","shield","axe","hammer","bow"}){
 var grip=(Delegate)Read(skill.GetMethod("For",F).Invoke(null,new object[]{group}),"Echo");
 foreach(var art in Cultiway.Content.KnightCombat.KnightTechniqueCatalog.GetByWeaponGroup(group)){
    var detail=Read(art,"Accent");
    var edge=(Delegate)Read(detail,"Reflection");
    Check(edge!=null,"未借到锋纹 "+art.id);
    var weapon=gearCtor.Invoke(new object[]{null,0f,0,edge});
    moves.Add(art.id);
    for(int i=0;i<19;i++){
        var v=args.Select(f=>f.DefaultValue).ToArray();
        void Write(string key,object value)=>v[Array.FindIndex(args,a=>a.Name==key)]=value;
        float q=(i+.51f)/19;
        var direction=new Vector2(Mathf.Cos(14.57f*q),Mathf.Sin(14.57f*q));
        var motion=Activator.CreateInstance(T("Visuals.PixelFx.InkMotion"));
        Put(motion,"Carries",i%2==0);Put(motion,"Clearance",new Vector2(Mathf.Sign(direction.x),Mathf.Abs(direction.y)));
        Put(motion,"Ready",1f);Put(motion,"Gather",Mathf.Clamp01(q*5));Put(motion,"Drive",i>3?1f:0f);
        Put(motion,"Train",direction*13.7f);Put(motion,"Follow",direction*.8f);Put(motion,"Reach",Vector2.Perpendicular(direction)*.55f);
        Array.Copy(new object[]{Vector2.one,direction*.47f,Vector2.Perpendicular(direction)*1.1f,i*.142f,q,1.21f,97},v,7);
        Write("flow",motion);Write("section",direction);Write("working",.95f);Write("actionAge",q-.23f);
        Write("behind",direction.y>0);Write("contents",(i%3<<4)|9);
        var plain=poseCtor.Invoke(v);Write("token",weapon);
        jobs.Add((group+"/"+art.id,grip,plain,poseCtor.Invoke(v)));
    }
 }
}
Check(moves.Count==67,"持械术目不齐 "+moves.Count);
object Trace(int i,bool decorated,float density=1f){
 var step=jobs[i];
 var ink=Activator.CreateInstance(linesType,true);Put(ink,"Detail",density);
 step.body.DynamicInvoke(ink,decorated?step.armed:step.origin,pigment);
 return ink;
}
IEnumerable<object> MarksOf(object ink)=>((IEnumerable)Read(ink,"Marks")).Cast<object>();
bool Same(object x,object y)=>(bool)Call(x,"SameParts",y)&&MarksOf(x).SequenceEqual(MarksOf(y));
var examples=new Dictionary<string,int>();
var serial=Enumerable.Range(0,jobs.Count).Select(i=>{
 var key=jobs[i].name;
 var effect=Trace(i,true);
 int extra=MarksOf(effect).Count()-MarksOf(Trace(i,false)).Count();
 examples.TryGetValue(key,out int top);
 examples[key]=Math.Max(extra,top);
 Check(Same(Trace(i,false,.08f),Trace(i,true,.08f)),"远景额外纹路未退 "+key);
 return effect;
}).ToArray();
var scores=new List<object>();
foreach(int width in new[]{1,4,8}){
 var threads=new System.Collections.Concurrent.ConcurrentDictionary<int,byte>();
 await Task.Run(()=>Parallel.For(0,serial.Length,new ParallelOptions{MaxDegreeOfParallelism=width},i=>{
    threads.TryAdd(System.Threading.Thread.CurrentThread.ManagedThreadId,0);
    Check(Same(serial[i],Trace(i,true)),"持物投影不一致 "+jobs[i].name);
 }));
 Check(width==1||threads.Count>1,"没有并发取样");
 scores.Add(new{width,threads=threads.Count});
}
var failed=examples.Where(k=>k.Value<1).Select(k=>k.Key).ToArray();
return new{spells=moves.Count,groups=examples.Count,samples=jobs.Count,commands=serial.Sum(x=>MarksOf(x).Count()),
           min=examples.Values.Min(),max=examples.Values.Max(),scores,failed};
