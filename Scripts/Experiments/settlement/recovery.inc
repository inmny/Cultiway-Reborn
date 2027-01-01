// 重启后核对三个来自不同世界的现成存档，最后停在六途径名册供天榜读取。
async Task Restore(string name){
    var dir=Directory.GetDirectories(Path.GetDirectoryName(initial),name+"-*")
        .OrderByDescending(d=>File.GetLastWriteTimeUtc(Path.Combine(d,"map.wbox"))).First();
    await Load(dir);
    Validate();
    Check(Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count==0,"重启读回跳项 "+name);
}
int Count(string field)=>((IDictionary)Read(Ledger(),field)).Count;
await Restore("local");
Check(Count("LocalGround")==1&&Count("People")==2,"洞天遗物恢复失败");
await Restore("healer");
Check(Count("LocalGround")==0&&Count("People")==1,"旧世界残留");
var healer=map.units.get(((IDictionary)Read(Ledger(),"People")).Keys.Cast<long>().Single());
Check(Number(Profile(healer),"Rank")==8&&Arts(healer).Count==2,"药剂师记录未恢复");
await Restore("pantheon");
Check(Count("People")==6&&Count("Societies")==6&&Count("LocalGround")==0,"神位名册恢复失败");
int moves=0;
foreach(long id in ((IDictionary)Read(Ledger(),"People")).Keys){
    var a=map.units.get(id);
    Check(Number(Profile(a),"Rank")==0&&Book("SocietyOf",id)!=null,"缺失神位或组织");
    moves+=Arts(a).Count;
}
Check(moves==60,"能力未完全恢复");
return new{moves,divine=Count("People"),societies=Count("Societies"),skipped=0};
