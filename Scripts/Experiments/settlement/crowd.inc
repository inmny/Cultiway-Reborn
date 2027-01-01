// 同一亿人城册，独立身份额外分出 49,400 人。预置入门资格和一名创教者的仪式进度。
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
var head=Person(0);
Check(!actors.Contains(head),"主持与名册重复");
AscendTo(head,0,1);
Check(Supply(0,1)&&Supply(0,1)&&(bool)Use(domain+"PotionRites","Begin",head),"密集试场立誓");
Set(Profile(head),"Progress",Number(Profile(head),"Goal"));
Check((bool)Book("Ascend",head.id),"密集试场登神");
long leader=head.id;
var society=Book("SocietyOf",leader);
long charter=(long)Read(society,"Organization");
foreach(var a in actors)Check((bool)Book("Join",a.id,society),"未入会 "+a.id);
Check(Number(society,"Anchors")==actors.Count,"预置成员重复");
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
// 调度中普通居民可能自然入教。按保存前的全体身份比对，另逐人核验两百四十名入门者。
int before=Number(society,"Anchors");
var registered=((IDictionary)Read(society,"Members")).Keys.Cast<long>().OrderBy(x=>x).ToArray();
await Reload("crowd");
int stored=(int)Run("Count",city);
foreach(long id in ids)Check(Profile(map.units.get(id))!=null&&Arts(map.units.get(id)).Count==1,"密集同档遗失 "+id);
society=Book("SocietyOf",leader);
var body=Read(society,"Group");
int anchors=Number(society,"Anchors");
var roster=((IEnumerable)Read(body,"Roster")).Cast<long>().OrderBy(x=>x).ToArray();
Check((long)Read(body,"Id")==charter&&anchors==before&&anchors>=ids.Length&&roster.Length==anchors+1&&
    registered.SequenceEqual(roster)&&registered.All(id=>Book("SocietyOf",id)==society)&&
    ((IDictionary)Read(body,"Members")).Count==0&&ids.All(id=>Book("SocietyOf",id)==society),
    "重复名册、锚点或登记遗失 "+before+"/"+anchors+" 本会人数 "+roster.Length);
Check(stored==100000000,"未保持城册人口 "+stored);
long bytes=new FileInfo(Path.Combine(Directory.GetDirectories(Path.GetDirectoryName(initial),"crowd-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First(),"map.wbox")).Length;
return new{stored,active,leader,charter,anchors,admitted=before-ids.Length,drinkers=ids.Length,labels,report,steps=6,ms=steps.Elapsed.TotalMilliseconds,inputBytes,bytes};
