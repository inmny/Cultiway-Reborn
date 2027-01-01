// 同一亿人城册，独立身份额外分出 49,400 人。只指定新建人物资质和首瓶主材。
await Load(saved);
city=map.cities.list.OrderByDescending(c=>c.units.Count).First();spot=city.getTile();
var census=Run("Local",city);
var year=WorldCalendar.Year(map.getCurWorldTime());
var inputBytes=new FileInfo(Path.Combine(saved,"map.wbox")).Length;
var residents=city.units.First(a=>a.isAlive()&&a.subspecies!=null);
var actors=new List<Actor>();
for(int i=0;i<240;i++){
    var a=map.units.createNewUnit("human",spot,pSubspecies:residents.subspecies,pAdultAge:true,pSpawnWithItems:false);
    a.setCulture(residents.culture);a.joinKingdom(city.kingdom);a.joinCity(city);
    if(a.GetExtend().HasCultisys<Magic>())a.GetExtend().E.RemoveComponent<Magic>();
    a.data.set("cw.potion.blood",100);a.updateStats();actors.Add(a);
}
map.units.checkContainer();
for(int i=0;i<actors.Count;i++){
    Check(Supply(i%6,9)&&Drink(actors[i],i%6,9,true),"未能入门 "+i);
}
var report=new List<object>();
var baseline=(Array)Run("PlanRanges",census,year,1);
foreach(int lanes in new[]{1,4,8}){
    var watch=System.Diagnostics.Stopwatch.StartNew();
    var tasks=(Array)Run("PlanRanges",census,year,lanes);
    watch.Stop();
    Check(baseline.Cast<object>().SequenceEqual(tasks.Cast<object>()),"家庭劳作与生育判据不一致 "+lanes);
    report.Add(new{lanes,rows=tasks.Length,ms=watch.Elapsed.TotalMilliseconds});
}
int active=map.units.getSimpleList().Count;
var labels=new List<string>();
foreach(var race in new[]{Actors.EasternHuman,Actors.Gui}){
    var a=map.units.createNewUnit(race.id,spot,pAdultAge:true,pSpawnWithItems:false);
    labels.Add((string)Use(domain+"PotionNames","Text",a,"Life9.Name"));
}
Check(labels.All(text=>text=="灵农"),"东方称谓失配");
map.units.checkContainer();
var steps=System.Diagnostics.Stopwatch.StartNew();
for(int i=0;i<6;i++)Use(world,"Update");
steps.Stop();
var ids=actors.Select(x=>x.id).ToArray();
await Reload("crowd");
int stored=(int)Run("Count",city);
foreach(long id in ids)Check(Profile(map.units.get(id))!=null&&Arts(map.units.get(id)).Count==1,"密集同档遗失 "+id);
Check(stored==100000000,"未保持城册人口 "+stored);
long bytes=new FileInfo(Path.Combine(Directory.GetDirectories(Path.GetDirectoryName(initial),"crowd-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First(),"map.wbox")).Length;
return new{stored,active,drinkers=ids.Length,labels,report,steps=6,ms=steps.Elapsed.TotalMilliseconds,inputBytes,bytes};
