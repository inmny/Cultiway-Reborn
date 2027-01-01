// 预置阶位和消化，创立、换任、改制、查找和读档均经正式入口。
var home=Path.GetDirectoryName(initial);
var last=Path.Combine(home,"circle-sample.json");
bool reopened=false;
if(File.Exists(last)){
    var sample=JObject.Parse(File.ReadAllText(last));
    await Load((string)sample["folder"]);
    foreach(var item in sample["entries"]){
        var body=Book("SocietyOf",(long)item["person"]);
        Check(body!=null&&(string)Read(body,"Title")==(string)item["title"]&&
            (string)Read(Read(body,"Group"),"Name")==(string)item["title"],"更换词库或命名模组后会名变化");
    }
    reopened=true;
    await Load(initial);
    city=map.cities.list.OrderByDescending(c=>c.units.Count).First();spot=city.getTile();
}
var people=Enumerable.Range(0,13).Select(Person).ToArray();
var ids=people.Select(a=>a.id).ToArray();
var naming=Part(domain+"CircleNames");
var propose=naming.GetMethod("Propose",BindingFlags.Static|BindingFlags.NonPublic);
object Circle(int i)=>Book("SocietyOf",ids[i]);
string Title(int i)=>(string)Read(Circle(i),"Title");
bool Found(int i)=>(bool)Use(domain+"PotionCongregation","Found",people[i]);
var names=new List<string>();var options=new List<string>();
for(int i=0;i<12;i++){
    int path=i%6;
    if(propose!=null){
        var example=(string)propose.Invoke(null,new object[]{Pathway(path),people[i],1234+i});
        Check(!string.IsNullOrEmpty(example),"中文名规则没有返回 "+path);
        options.Add(example);
    }
    AscendTo(people[i],path,i==0?1:2);
    Check(Found(i),"创会 "+i);
    string title=Title(i);
    var group=Read(Circle(i),"Group");
    Check(!title.Contains("·")&&title.Length>=2&&title.Length<=10&&title==(string)Read(group,"Name"),"名称不一致 "+title);
    names.Add(title);
}
Check(names.Distinct().Count()==12,"会名重复");
var duplicate=Activator.CreateInstance(Part(domain+"PotionSociety"),true);
foreach(var field in new[]{"Founder","FounderName","HomeCity","Founded"})Set(duplicate,field,Read(Circle(0),field));
var variant=(string)Use(domain+"CircleNames","Generate",duplicate,Pathway(0));
Check(!names.Contains(variant)&&(string)Use(domain+"CircleNames","Stem",variant)!=(string)Use(domain+"CircleNames","Stem",names[0]),"没有避开重名");
var directory=typeof(Cultiway.Content.UI.WindowPotionSocieties);
var output=Path.Combine(Environment.GetEnvironmentVariable("CULTIWAY_DEV_OUTPUT"),"circles.png");
try{
    for(int f=0;f<160;f++)await Game.NextFrame();
    AccessTools.Method(directory,"Open").Invoke(null,new object[]{ids[0]});
    for(int f=0;f<36;f++)await Game.NextFrame();
    var window=UnityEngine.Object.FindObjectOfType<Cultiway.Content.UI.WindowPotionSocieties>();
    Check(window!=null,"名录未打开");
    Screen.Capture(output);for(int f=0;f<5;f++)await Game.NextFrame();
    var search=(UnityEngine.UI.InputField)Read(window,"search");
    search.text=names[1];await Game.NextFrame();
    Check(((IList)Read(window,"matches")).Contains(Circle(1)),"会名搜索");
    search.text=(string)Read(Circle(2),"FounderName");await Game.NextFrame();
    Check(((IList)Read(window,"matches")).Contains(Circle(2)),"创立者搜索");
}finally{ScrollWindow.hideAllEvent(false);}
AscendTo(people[12],3,2);
Check((bool)Book("Join",ids[12],Circle(1)),"接任者入会");
Book("Depart",ids[1]);
Check(Title(12)==names[1],"继任改名");
Check(Supply(0,1)&&Supply(0,1)&&(bool)Use(domain+"PotionRites","Begin",people[0]),"仪式");
Set(Profile(people[0]),"Progress",Number(Profile(people[0]),"Goal"));
Check((bool)Book("Ascend",ids[0]),"登神");
var church=Title(0);
Check(church==(string)Use(domain+"CircleNames","Stem",names[0])+"教会"&&church==(string)Read(Read(Circle(0),"Group"),"Name"),"改制 "+church);
// 改制和换任后，原名与已经离任的创立者仍然可查。
try{
    AccessTools.Method(directory,"Open").Invoke(null,new object[]{ids[0]});
    for(int frame=0;frame<24;frame++)await Game.NextFrame();
    var window=UnityEngine.Object.FindObjectOfType<Cultiway.Content.UI.WindowPotionSocieties>();
    var search=(UnityEngine.UI.InputField)Read(window,"search");
    search.text=names[0];await Game.NextFrame();
    Check(((IList)Read(window,"matches")).Contains(Circle(0)),"改制后用会名找不到教会");
    search.text=(string)Read(Circle(12),"FounderName");await Game.NextFrame();
    Check(((IList)Read(window,"matches")).Contains(Circle(12)),"离任创立者无法查找原会");
}finally{ScrollWindow.hideAllEvent(false);}
Set(Circle(2),"CircleName",null);
await Reload("circles");
var restored=Title(2);
Check(!restored.Contains("·")&&Title(12)==names[1]&&Title(0)==church,"旧会补名、继任或教会读档");
await Reload("circles");
Check(Title(2)==restored&&Title(12)==names[1]&&Title(0)==church,"重复读档改名");
for(int i=3;i<12;i++)Check(names[i]==Title(i),"普通会名漂移");
var folder=Directory.GetDirectories(home,"circles-*").OrderByDescending(Directory.GetLastWriteTimeUtc).First();
var entries=Enumerable.Range(0,13).Where(i=>i!=1).Select(i=>new{person=ids[i],title=Title(i)}).ToArray();
File.WriteAllText(last,Newtonsoft.Json.JsonConvert.SerializeObject(new{folder,entries}));
return new{names,church,restored,heir=Title(12),variant,reopened,options,plugin=propose!=null,file=output};
