// 相同人口分成不同段，计划结果不得依赖线程数或段数，也不能凭空唤出实人。
List<object> SplitPopulation(City city,Actor model,string key) {
 var index=T("Autonomy.PopulationRegister");
 object Roll(string name,params object[] args)=>index.GetMethod(name,F).Invoke(null,args);
var results=new List<object>();
var initial=World.world.units.Count;
int year=WorldCalendar.Year(World.world.getCurWorldTime());
const long first=12500000000L;
int expected=-1;
foreach(int count in new[]{1000000,100000000}){
 expected=-1;
 foreach(int parts in new[]{1,10,1000}){
  int size=count/parts;
  var rows=Enumerable.Range(0,parts).Reverse().Select(i=>new{People=size,Year=year-25,Adult=16,Lifespan=90,
    Subspecies=model.subspecies.id,Species=model.asset.id,Seed=37,Edition=2,Units=new[]{new{First=first+i*size,Length=size}}}).ToArray();
  city.data.set("Cultiway.Residents.V1",Newtonsoft.Json.JsonConvert.SerializeObject(new{Month=1,Residents=rows}));
  Roll("Clear");
  var book=Roll("Local",city);
  foreach(int lanes in new[]{1,4,8}){
   var plan=((Array)Roll("PlanRanges",book,year,lanes)).Cast<object>().ToArray();
   int candidates=plan.Sum(t=>(int)Read(t,"Students"));
   if(expected<0)expected=candidates;
   Check(candidates==expected && plan.Sum(t=>(int)Read(t,"Labour"))==count,"拆段或线程改变结果");
  }
  var snapshot=Cultiway.Content.Autonomy.People.Town(city,key);
  Check(snapshot.Population>=count && initial==World.world.units.Count,"统计人口生成现场人物");
  results.Add(new{count,parts,expected});
 }
}
 return results;
}
