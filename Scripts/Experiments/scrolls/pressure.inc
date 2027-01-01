// 地图、开局位置、范围与相同的原谱身份固定。正常计时不做重复的串行验画。限制线程的轮次另跑。
const int total=__TOTAL__,lanes=__LANES__,inhabitants=__PEOPLE__;
const bool mix=__MIX__,saveFrames=__DEBUG__;
var managerType=T("Autonomy.PopulationRegister");
int enrolled=0;
if(inhabitants>0){
 var chief=Human(GroundAt(-8,4),1,"守籍人").Base;
 var country=map.kingdoms.makeNewCivKingdom(chief);
 chief.setCulture(map.cultures.newCulture(chief,true));chief.joinLanguage(map.languages.newLanguage(chief,true));
 country.setUnitMetas(chief);map.cultures.checkLists();map.languages.checkLists();
 var town=map.cities.buildNewCity(chief,chief.current_tile.zone);chief.joinCity(town);country.setCapital(town);
 map.cities.checkLists();map.kingdoms.checkLists();
 var now=map.getCurWorldTime();
 var cohort=new{People=inhabitants,Year=WorldCalendar.Year(now)-28,Subspecies=chief.subspecies.id,Species=chief.asset.id,Lifespan=150,Adult=15};
 var month=typeof(WorldCalendar).GetMethod("MonthIndex",F).Invoke(null,new object[]{now});
 town.data.set("Cultiway.Residents.V1",Newtonsoft.Json.JsonConvert.SerializeObject(new{Residents=new[]{cohort},Month=month}));
 managerType.GetMethod("Clear",F).Invoke(null,null);
 enrolled=(int)managerType.GetMethod("Count",F).Invoke(null,new object[]{town});
 Check(enrolled==inhabitants,"人口登记不符");Stay(chief,center-Vector2.right*47);
}
var mainGroup=T("Visuals.PixelFx.PixelWorldCast").GetField("Main",F).GetValue(null);
var paint=Read(mainGroup,"Ink");
var verify=paint.GetType().GetProperty("Verify",F);
var causes=new[]{"metal","wood","lightning","yin","water","ice","wind","earth"};
var castList=new List<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>();
var assembly=typeof(ActorExtend).Assembly;
var jobs=new List<(ActorExtend hand,string id,Vector2 point,Actor mark)>();
var cost=new List<float>();
var names=new List<string>();
int beginning=(int)Read(paint,"Compared");
int bodies=map.units.Count;
var armed=new List<object>();
var measures=new List<object>();
var fills=new List<int>();var spent=new List<float>();
int cells=0,strokes=0,peak=0,peakBrush=0;
bool opposite=false;
var boot=System.Diagnostics.Stopwatch.StartNew();
long bytes=0;
lens=total==1?7.77f:12.72f;
lookAt=center+Vector2.up*1.22f;
var ownerMap=map.map_stats;
try{
 // 录像也从同一份倒计时起步。只让界面和云层退开，不重铺场地或提前解除暂停。
 if(saveFrames){
    foreach(var panel in panels)if(panel)panel.enabled=false;
    foreach(var cloud in clouds)if(cloud)cloud.enabled=false;
 }
 Camera.onPreCull+=Lock;Lock(camera);await Frames(5);
 Time.captureFramerate=20;Config.setWorldSpeed("x1",false);
 var victims=new List<Actor>();
 for(int q=0;q<(total==1?1:8);q++){
    var enemy=map.units.get(marks[q]);
    Stay(enemy,center+new Vector2(4.02f,total==1?0:(q-3.5f)*1.22f));
    victims.Add(enemy);
 }
 for(int i=0;i<total;i++){
    string school=causes[mix?i%causes.Length:0];int n=Array.IndexOf(elements,school);
    var owner=map.units.get(hands[i]).GetExtend();
    var unit=owner.Base;
    Focus(owner);
    owner.SetPowerLevel(Cultisyses.Xian.PowerLevels[4]);
    var x=total==1?-3.15f:-3.07f-i/8*(total>24?.24f:.43f);
    var y=total==1?0:(i%8-3.5f)*1.22f;
    var victim=victims[i%victims.Count];
    Stay(unit,center+new Vector2(x,y));
    unit.addAggro(victim);
    var line=paths[school];var draft=Call(line,"DesignAt",4);string code=(string)Call(draft,"Identity");
    Learn(owner,(string)Read(draft,"Basis"));
    if(Read(draft,"Stages")is Array links)foreach(object link in links)Learn(owner,(string)Read(link,"Spell"));
    Check(Static(V4+"HeavenScrolls","Pass",owner,draft,code)!=null,"未授 "+school);
    jobs.Add((owner,code,victim.current_position,victim));names.Add(Heading(code));
 }
 await Frames(4);
 Randy.resetSeed(734);
 var wait=(int)Read(paint,"Compared");
 // 保留正式工作池的正常计时，另起相同输入的比对轮次。仅把本次画笔分给指定数目的工作区间。
 LensWatch.Attach(mainGroup,paint,assembly,lanes);
 verify.SetValue(paint,lanes>0);
 double startTime=map.getCurWorldTime();
 foreach(var (who,code,where,enemy) in jobs){
    var a=who.Base;
    who.GetCultisys<Xian>().wakan=10000;
    var handle=ResolveMove(who,code);
    bool accepted=ActiveAbilityService.TryUse(who,handle,new ActiveAbilityTarget(null,where,attackKingdom:a.kingdom),ActiveAbilityUseOrigin.Script);
    var action=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().FirstOrDefault(c=>Read(c,"Caster")==a&&c.Definition==code);
    Check(accepted&&action!=null,"未受理 "+Heading(code)+" "+a.current_position+" "+where+" "+ActiveAbilityService.ResolveControlState(who,handle).BlockReason);
    castList.Add(action);
    cost.Add(10000-who.GetCultisys<Xian>().wakan);
 }
 int collected=System.GC.CollectionCount(0);
 double last=0,end=0;int steps=0;double tail=0;
 int liveBefore=map.units.Count;
 boot.Restart();Config.paused=false;
 while(steps++<1800&&end<30){
    await Game.NextFrame();
    end=map.getCurWorldTime()-startTime;
    var tick=LensWatch.Take();
    int currentGc=System.GC.CollectionCount(0),collections=currentGc-collected;collected=currentGc;
    int active=castList.Count(c=>!c.Finished);
    if(active>0)tail=end;
    if(tick.samples>0 || tick.total>0 && active>0){
      cells+=tick.samples;strokes+=tick.marks;
      peak=Math.Max(peak,tick.samples);peakBrush=Math.Max(peakBrush,tick.marks);
      measures.Add(new{step=steps,t=end,active,collections,tick.total,tick.ink,tick.samples,tick.marks,tick.skipped});
    }
    if(saveFrames&&end>=frameNo*.05)Collect();
    if(active==0&&end-tail>1.4)break;
    last=end;
 }
 boot.Stop();Config.paused=true;
 LensWatch.Stop();verify.SetValue(paint,false);
 int compared=(int)Read(paint,"Compared")-wait;
 var results=castList.Select((shot,i)=>new{code=shot.Definition,name=names[i],cost=cost[i],ended=shot.Finished,
    fired=shot.Facts.Count(x=>x.Phase.Contains("Released")),hit=shot.Facts.Count(x=>x.Phase.Contains("Damage")),
    lost=shot.Facts.Sum(x=>x.HealthLost),changes=shot.Facts.Count(x=>x.Phase.Contains("TileChanged")),
    status=shot.Facts.Count(x=>x.Phase.Contains("StatusApplied")),blocked=shot.Facts.Count(x=>x.Phase.Contains("Intercepted"))}).ToArray();
 var fields=Read(mainGroup,"Fields");
 int buffers=((IList)Read(paint,"results")).Count;
 int orphan=Flying().Cast<object>().Count(x=>castList.Cast<object>().Contains(x));
 int remains=((IDictionary)Read(fields,"casts")).Count;
 int pending=((IList)Read(paint,"targets")).Count;
 var threads=LensWatch.Seen.Keys.OrderBy(x=>x).ToArray();
 bool mismatch=(bool)Read(paint,"Mismatch");
 var checkpoint=await Save();
 bytes=new System.IO.DirectoryInfo(checkpoint).GetFiles("*",System.IO.SearchOption.AllDirectories).Sum(f=>f.Length);
 var tested=new{dir,board=new{hands,marks,startTime,x=field.x,y=field.y},total,mix,lanes,enrolled,liveBefore,after=map.units.Count,buffers,orphan,remains,pending,
   compared,mismatch,threads,pool=LensWatch.Names,overlap=LensWatch.Most,peak,peakBrush,cells,strokes,steps,end,tail,frameNo,bytes,run=boot.Elapsed.TotalMilliseconds,
   fees=cost.Sum(),totalReleased=results.Sum(x=>x.fired),loss=results.Sum(x=>x.lost),hits=results.Sum(x=>x.hit)};
 FileOf("pressure",new{tested,measures,results});
 Check(lanes==0||LensWatch.Most>0&&LensWatch.Most<=lanes,"同时工作的人数不符 "+LensWatch.Most);
 Check(!mismatch&&(lanes<=0||compared>0)&&cells>0&&strokes>0,"采样不符");
 Check(results.All(x=>x.ended&&x.fired>0)&&orphan==0&&pending==0&&buffers<=128,"未收势或笔画残留");
 return tested;
}finally{
 LensWatch.Stop();verify.SetValue(paint,false);
 Config.paused=true;Time.captureFramerate=rate;Camera.onPreCull-=Lock;
 if(saveFrames)ReleaseView();
}
}catch(Exception error){return new{dir,error=error.ToString()};}

// 计时只在这次实机脚本内有效。主线程合并和实战运算不替换，正常计时轮直接使用生产工作池。
public static class LensWatch{
 static Harmony hook;static object active,painter;static int width;
 static double total,ink;static int samples,marks,skipped;
 static FieldInfo s,m,k;
 public static readonly System.Collections.Concurrent.ConcurrentDictionary<int,int> Seen=new System.Collections.Concurrent.ConcurrentDictionary<int,int>();
 public static void Attach(object group,object brush,Assembly asm,int number){
    active=group;painter=brush;width=number;Most=working=0;Names.Clear();Seen.Clear();
    hook=new Harmony("cw.ink.probe."+Guid.NewGuid().ToString("N"));
    s=AccessTools.Field(brush.GetType(),"LastSamples");m=AccessTools.Field(brush.GetType(),"LastMarks");k=AccessTools.Field(brush.GetType(),"LastSkipped");
    hook.Patch(AccessTools.Method(group.GetType(),"AdvanceTo"),prefix:new HarmonyMethod(typeof(LensWatch),nameof(Begin)),postfix:new HarmonyMethod(typeof(LensWatch),nameof(Finish)));
    hook.Patch(AccessTools.Method(brush.GetType(),"Draw"),prefix:new HarmonyMethod(typeof(LensWatch),nameof(Begin)),postfix:new HarmonyMethod(typeof(LensWatch),nameof(Finish)));
    if(width>0)hook.Patch(AccessTools.Method(asm.GetType("Cultiway.Core.Performance.SimulationRange"),"Run"),
        prefix:new HarmonyMethod(typeof(LensWatch),nameof(Width)));
 }
 public static void Begin(out long __state)=>__state=System.Diagnostics.Stopwatch.GetTimestamp();
 public static void Finish(object __instance,long __state){
    var elapsed=(System.Diagnostics.Stopwatch.GetTimestamp()-__state)*1000.0/System.Diagnostics.Stopwatch.Frequency;
    if(__instance==active)total+=elapsed;
    if(__instance!=painter)return;
    ink+=elapsed;
    samples+=(int)s.GetValue(painter);marks+=(int)m.GetValue(painter);skipped+=(int)k.GetValue(painter);
 }
 // 调整一份画稿分给几个连续区间。仍由游戏的工作池调度，绝不在验证脚本中另开并行循环。
 // 单轮可能有不同的工人接班，因此分别记整场出现过的线程和同一时间确实在画的最大人数。
 static int working;
 public static int Most;
 public static readonly System.Collections.Concurrent.ConcurrentDictionary<int,string> Names=new System.Collections.Concurrent.ConcurrentDictionary<int,string>();
 public static void Width(int count,ref int grain,ref Action<int> compute){
    if(width<=0||compute.Target!=painter)return;
    grain=Math.Max(grain,(count+width-1)/width);
    var original=compute;
    compute=i=>{
       int id=Environment.CurrentManagedThreadId;
       if(Seen.TryAdd(id,1))Names.TryAdd(id,System.Threading.Thread.CurrentThread.Name??"");
       int live=System.Threading.Interlocked.Increment(ref working);
       try{
          int held;
          do{held=System.Threading.Volatile.Read(ref Most);if(held>=live)break;}
          while(System.Threading.Interlocked.CompareExchange(ref Most,live,held)!=held);
          original(i);
       }finally{System.Threading.Interlocked.Decrement(ref working);}
    };
 }
 public static (double total,double ink,int samples,int marks,int skipped) Take(){
    var r=(total,ink,samples,marks,skipped);total=ink=0;samples=marks=skipped=0;return r;
 }
 public static void Stop(){
    if(hook==null)return;
    hook.UnpatchSelf();hook=null;painter=active=null;
 }
}
