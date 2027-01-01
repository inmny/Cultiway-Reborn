// 重启游戏后再用各试场的结果编号取回原件，期间切换到多个独立存档。
async Task<JObject> Restore(string label,string sample){
    var root=Path.GetDirectoryName(initial);
    var stamp=JObject.Parse(File.ReadAllText(Path.Combine(root,label+".json")));
    string dir=Directory.GetDirectories(root,sample+"-*")
        .OrderByDescending(d=>File.GetLastWriteTimeUtc(Path.Combine(d,"map.wbox"))).First();
    await Load(dir);
    Check(Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count==0,"重启后跳项 "+sample);
    Validate();return stamp;
}
var freight=await Restore("shipping","shipping");
long cart=(long)freight["cart"];
var item=((IList)((IDictionary)Read(Ledger(),"Packs"))[cart])[0];
Check(map.units.get(cart)!=null&&Number(item,"Serial")== (int)freight["serial"]&&
    (long)Read(item,"Destination")== (long)freight["destination"],"重启后运单丢失");
var kin=await Restore("birthright","birthright");
var members=(IDictionary)Read(Ledger(),"People");
int Trait(long id)=>Convert.ToInt32(((IList)Read(members[id],"Traits"))[0]);
Check(Trait((long)kin["live"])==(int)kin["serial"]&&Trait((long)kin["archived"])==(int)kin["next"]&&
    (bool)Run("InDirectory",(long)kin["archived"]),"重启后子代丢失");
var search=await Restore("search","seeking");
Check((bool)Read(Profile(map.units.get((long)search["host"])),"Wild")&&
    !((IDictionary)Read(Ledger(),"Packs")).Contains((long)search["creature"]),"读回宿主或生物原件错误");
await Load(initial);
Check(((IDictionary)Read(Ledger(),"People")).Count==0&&((IDictionary)Read(Ledger(),"Ground")).Count==0,"跨档残留");
return new{cart,heir=(long)kin["archived"],host=(long)search["host"],skipped=0,clean=true};
