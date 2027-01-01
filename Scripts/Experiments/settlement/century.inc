// 双村起档。只在开局给六名主持人、六名新人供药，设置消化及一份立誓材料。其后只用游戏速度和日长。
var ids=Enumerable.Range(0,12).Select(Person).Select(a=>a.id).ToArray();
for(int i=0;i<6;i++){
    var actor=map.units.get(ids[i]);var novice=map.units.get(ids[i+6]);
    AscendTo(actor,i,i==0?1:2);
    Check((bool)Use(domain+"PotionCongregation","Found",actor),"立会 "+i);
    Check(Supply(i,9)&&Drink(novice,i,9,true)&&(bool)Book("Join",novice.id,Book("SocietyOf",actor.id)),"新人 "+i);
}
Check(Supply(0,1)&&Supply(0,1)&&(bool)Use(domain+"PotionRites","Begin",map.units.get(ids[0])),"生命立誓");
var folder=Path.GetDirectoryName(initial);
string log=Path.Combine(folder,"century.jsonl");
File.WriteAllText(log,"");
var watch=System.Diagnostics.Stopwatch.StartNew();
var speed=Config.time_scale_asset.id;int vSync=QualitySettings.vSyncCount,cap=Application.targetFrameRate;
float oldDay=WorldCalendar.DaySeconds;
double Day()=>WorldCalendar.DayAt(map.getCurWorldTime());
double start=Day();
var records=new List<object>();
IDictionary Table(string name)=>(IDictionary)Read(Ledger(),name);
string Signature(){
    Validate();
    var rows=new List<string>();
    foreach(var pair in Table("Societies").Values.Cast<object>().OrderBy(s=>(long)Read(s,"Organization"))){
        var group=Read(pair,"Group");var members=(IDictionary)Read(pair,"Members");
        var roster=((IEnumerable)Read(group,"Roster")).Cast<long>().OrderBy(id=>id).ToArray();
        Check(roster.SequenceEqual(members.Keys.Cast<long>().OrderBy(id=>id))&&
            roster.All(id=>Book("SocietyOf",id)==pair)&&Equals(Read(pair,"Leader"),Read(group,"Chief")),"组织索引");
        rows.Add(Read(pair,"Organization")+"/"+Read(pair,"Leader")+"/"+Read(pair,"Church")+"/"+
            string.Join(",",roster.Select(id=>id+"="+members[id]))+"/"+((IList)Read(pair,"Vault")).Count);
    }
    foreach(long id in Table("People").Keys.Cast<long>().OrderBy(x=>x)){
        var p=Table("People")[id];
        rows.Add(id+"/"+Number(p,"Path")+"/"+Number(p,"Rank")+"/"+Number(p,"Digestion")+"/"+Number(p,"Progress")+"/"+Number(p,"AuthorityProgress"));
    }
    return string.Join("|",rows);
}
async Task Save(int years){
    string mark=Signature();
    double day=Day();
    var path=Path.Combine(folder,"year-"+years);
    SimulationLab.SaveSample(path,new JObject());
    await Load(path);
    var issues=Cultiway.ModClass.I.WorldSaves.LastReport.Skipped;
    Check(issues.Count==0,"存档跳项 "+years+"/"+string.Join(",",issues));
    Check(mark==Signature()&&Math.Abs(Day()-day)<.01,"重读后名册、进度或日期变化 "+years+" "+day+"/"+Day());
    var people=Table("People").Values.Cast<object>().ToArray();
    var groups=Table("Societies").Values.Cast<object>().ToArray();
    var sample=new{years,days=Day()-start,wall=watch.Elapsed.TotalSeconds,world=map.getCivWorldPopulation(),towns=map.cities.list.Count,
        born=map.map_stats.creaturesBorn,deaths=map.map_stats.deaths,actors=map.units.Count,people=people.Length,
        members=groups.Sum(s=>((IDictionary)Read(s,"Members")).Count),groups=groups.Length,
        churches=groups.Count(s=>(bool)Read(s,"Church")),ranks=people.GroupBy(p=>Number(p,"Rank")).ToDictionary(g=>g.Key,g=>g.Count()),
        issued=Table("Issued").Values.Cast<int>().Sum(),ground=Table("Ground").Count,guards=Table("Guards").Count,
        active=people.Count(p=>(bool)Read(p,"Active")),skipped=issues.Count,bytes=new FileInfo(Path.Combine(path,"map.wbox")).Length};
    records.Add(sample);File.AppendAllText(log,Newtonsoft.Json.JsonConvert.SerializeObject(sample)+"\n");
}
Config.setWorldSpeed("x40",false);
var rate=Config.time_scale_asset;bool skip=rate.render_skip;
try{
    QualitySettings.vSyncCount=0;Application.targetFrameRate=240;
    Check(WorldCalendar.SetDaySeconds(.1f),"日长不可用");
    await Save(0);
    foreach(int years in new[]{1,10,25,50,75,100}){
        Game.Resume();Config.paused=false;Config.setWorldSpeed("x40",false);rate.render_skip=true;
        double last=Day(),advanced=watch.Elapsed.TotalSeconds;
        while(Day()-start<years*360d){
            await Game.NextFrame();
            if(Day()>last){last=Day();advanced=watch.Elapsed.TotalSeconds;}
            Check(watch.Elapsed.TotalSeconds-advanced<18,"世界时钟停止 "+last);
            if(watch.Elapsed.TotalSeconds>448)throw new Exception("长跑到 "+(Day()-start)/360+" 年");
        }
        await Pause();
        await Save(years);
    }
    await Load(initial);
    Check(Table("Societies").Count==0&&Table("People").Count==0,"试场切换后残留");
    return new{records,clean=true,speed="x40",day=.1};
}finally{
    Config.paused=true;rate.render_skip=skip;Config.setWorldSpeed(speed,false);
    QualitySettings.vSyncCount=vSync;Application.targetFrameRate=cap;WorldCalendar.SetDaySeconds(oldDay);
}
