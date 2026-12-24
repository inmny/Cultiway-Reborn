// 独立于绘制器的测试配方。只通过部位和材质组合，玩法仍来自原登记。
var cueType=T("OpportunityWorld+Cue");
object Part(string action,string material="None",int parent=-1,float scale=1f,float offset=0f)=>
    Activator.CreateInstance(cueType,Enum.Parse(T("OpportunityWorld+Act"),action),
        Enum.Parse(T("OpportunityWorld+Matter"),material),parent,scale,offset);
object Compose(params object[] parts)
{
    Array data=Array.CreateInstance(cueType,parts.Length);
    for(int i=0;i<parts.Length;i++)data.SetValue(parts[i],i);
    return Activator.CreateInstance(T("OpportunityWorld+Score"),F,null,new object[]{data},null);
}
var pages=Newtonsoft.Json.Linq.JArray.Parse(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String("__SCORE__")));
object[] variants=pages.Select(page=>{
    var data=page["parts"].Select(item=>Part(item["action"].ToObject<string>(),
        item["material"]?.ToObject<string>()??"None",item["from"]?.ToObject<int>()??-1,
        item["scale"]?.ToObject<float>()??1f,item["offset"]?.ToObject<float>()??0f)).ToArray();
    var chain=Compose(data);
    int locked=0;
    foreach(var slot in page["lock"]?.ToObject<int[]>()??Array.Empty<int>())
    {
        Check(slot>=0&&slot<data.Length,"无效的锁定序号");
        locked|=1<<slot;
    }
    return page["seed"]==null?chain:Call(chain,"Vary",page["seed"].ToObject<int>(),locked);
}).ToArray();
