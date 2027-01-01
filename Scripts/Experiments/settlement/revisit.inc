// 重启独立游戏后按编号核对上一轮蛇毒与全途径名册。
var folder=Path.GetDirectoryName(initial);
async Task LoadLatest(string key){
    var dir=Directory.GetDirectories(folder,key+"-*").OrderByDescending(d=>File.GetLastWriteTimeUtc(Path.Combine(d,"map.wbox"))).First();
    await Load(dir);
    Check(Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count==0,"重启读档跳项 "+key);Validate();
}
var trace=JObject.Parse(File.ReadAllText(Path.Combine(folder,"resonance.json")));
await LoadLatest("resonance");
var a=map.units.get((long)trace["id"]);
var victim=map.units.get((long)trace["who"]);
var status=victim.getStatusesDict();
Check(victim.hasStatus("poisoned")&&victim.hasStatus("slowness"),"状态未续存");
double poison=status["poisoned"].getRemainingTime(),slow=status["slowness"].getRemainingTime();
Check(poison>0&&poison<=6.01&&slow>0&&slow<=2.01,"剩余时间异常");
Check(Number(Profile(a),"Spirit")== (int)trace["balance"],"恢复时重复付款");
await LoadLatest("pantheon");
var names=((IDictionary)Read(Ledger(),"People")).Keys.Cast<long>().SelectMany(k=>Arts(map.units.get(k))).Select(h=>h.EntryId).Distinct().ToList();
Check(names.Count==60&&names.All(name=>Use(domain+"PotionArts","Find",name)!=null),"重启后能力丢失");
return new{poison,slow,abilities=names.Count,skipped=0};
