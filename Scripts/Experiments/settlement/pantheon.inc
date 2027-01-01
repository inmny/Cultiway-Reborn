// 六途径全序列，赐药并预置逐级消化和仪式目标。原件限额、锁定、夺位、登神、统计均走正式入口。
var ids=new List<long>();
var capacities=new List<int>();
var names=new HashSet<string>();
for(int i=0;i<6;i++){
    var a=Person(i);ids.Add(a.id);
    AscendTo(a,i,1);
    Check(Arts(a).Count==9 && Supply(i,1)&&Supply(i,1)&&!Supply(i,1),"序列一限额 "+i);
    Check((bool)Use(domain+"PotionCongregation","Found",a),"创建密会失败");
    Check((bool)Use(domain+"PotionRites","Begin",a)&&!(bool)Use(domain+"PotionRites","Begin",a),"重复锁定");
    Check(!(bool)Book("Ascend",a.id),"未完成仪式登神");
    Validate();
}
await Reload("oaths");
for(int i=0;i<6;i++){
    var a=map.units.get(ids[i]);var p=Profile(a);
    Check((bool)Read(p,"Active"),"仪式读回 "+i);
    Set(p,"Progress",Number(p,"Goal"));
    Check((bool)Book("Ascend",a.id)&&!(bool)Book("Ascend",a.id),"重复登神 "+i);
    Check(!(bool)Use(domain+"PotionCongregation","Found",a)&&(bool)Read(Book("SocietyOf",a.id),"Church"),"教会未接续");
    var moves=Arts(a);
    Check(moves.Count==10,"能力数 "+moves.Count);
    foreach(var move in moves){
        Check(names.Add(move.EntryId)&&ActiveAbilityService.ResolveRange(a.GetExtend(),move)>0 &&
            ActiveAbilityService.GetChannels(a.GetExtend(),move)!=ActiveAbilityChannel.None,"未接入能力 "+move.EntryId);
        var text=(string)Use(domain+"PotionNames","Text",a,move.EntryId);
        Check(!string.IsNullOrWhiteSpace(text)&&!text.StartsWith("Cultiway."),"缺少能力名 "+move.EntryId);
        if(move.EntryId=="Calamity0")Check(ActiveAbilityService.ResolveEffectRadius(a.GetExtend(),move)==6,"灾祸之城范围");
    }
    a.setStatsDirty();a.updateStats();int hp=a.getMaxHealth();
    a.setStatsDirty();a.updateStats();
    Check(a.getMaxHealth()==hp,"属性重复叠加");capacities.Add(hp);
}
await Reload("pantheon");
var census=((IEnumerable)Use("Compatibility.GodTools.PotionCensus","Read",Ledger())).Cast<object>().ToArray();
Check(census.Length==6,"天榜途径缺失");
for(int i=0;i<6;i++){
    var a=map.units.get(ids[i]);a.updateStats();
    Check(Number(Profile(a),"Rank")==0 && Arts(a).Count==10 && a.getMaxHealth()==capacities[i],
        $"读档属性不符 {i} {a.getMaxHealth()}/{capacities[i]}");
    Check(Number(census[i],"People")==1,"天榜人数 "+i);
}
return new{ids,abilities=names.Count,capacities,churches=((IDictionary)Read(Ledger(),"Societies")).Count};
