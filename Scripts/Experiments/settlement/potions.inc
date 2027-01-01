// 在同一独立副本里读取原始双村。只在调试脚本里访问内部入口，不修改正式权限。
await Load(initial);
const string domain="ExternalPotions.";
const string world=domain+"PotionWorld";
object Ledger()=>AccessTools.Property(Part(world),"Book").GetValue(null);
object Call(object obj,string method,params object[] args)=>AccessTools.Method(obj.GetType(),method).Invoke(obj,args);
object Book(string method,params object[] args)=>Call(Ledger(),method,args);
object Pathway(int n)=>Enum.ToObject(Part(domain+"Pathway"),n);
object Profile(Actor a)=>Use(world,"Get",a);
int Number(object obj,string field)=>Convert.ToInt32(Read(obj,field));
void Set(object obj,string key,object value)=>AccessTools.Field(obj.GetType(),key).SetValue(obj,value);
void Validate()=>Book("Validate");
void Place(Actor a,WorldTile t){
    a.finishScale();a.cancelAllBeh();a.stopMovement();a.stopForce();a.clearAttackTarget();
    a.setCurrentTilePosition(t);a.current_position=t.posV3;a.setCurrentTile(t);a.updatePos();
}
var city=map.cities.list.OrderByDescending(t=>t.units.Count).First();
var spot=city.getTile();
Actor Person(int index){
    var a=city.units.Where(x=>x.isAdult() && x.isAlive()).OrderBy(x=>x.id).ElementAt(index);
    var ext=a.GetExtend();
    if(ext.HasCultisys<Magic>())ext.E.RemoveComponent<Magic>();
    a.data.set("cw.potion.blood",100);
    a.finishStatusEffect("stunned");a.finishStatusEffect("sleeping");a.updateStats();
    Place(a,spot);return a;
}
bool Supply(int path,int rank)=>(bool)Book("Discover",city.id,Pathway(path),rank,0L);
bool Brew(Actor a,int path,int rank,bool keep)=>(bool)Use(world,"Brew",a,Pathway(path),rank,keep);
bool Drink(Actor a,int path,int rank,bool give)=>(bool)Use(world,"Drink",a,Pathway(path),rank,give);
void AscendTo(Actor a,int path,int rank){
    // 显式赐药，消化设满仅供高序列、仪式和交割边界试验。
    for(int k=9;k>=rank;k--){
        Check(Supply(path,k)&&Drink(a,path,k,true),$"赐药失败 {a.id} {path}/{k} "+Use(world,"Block",a,Pathway(path),k));
        Set(Profile(a),"Digestion",100);
    }
}
List<ActiveAbilityHandle> Arts(Actor a){
    var moves=new List<ActiveAbilityHandle>();ActiveAbilityService.Collect(a.GetExtend(),moves);
    return moves.Where(h=>h.ProviderId=="content.external_potions").ToList();
}
async Task Reload(string label){
    Validate();long id=city.id;
    string folder=Path.Combine(Path.GetDirectoryName(initial),label+"-"+Guid.NewGuid().ToString("N"));
    SimulationLab.SaveSample(folder,new JObject());await Load(folder);
    city=map.cities.get(id);spot=city.getTile();
    Check(Cultiway.ModClass.I.WorldSaves.LastReport.Skipped.Count==0,"存档跳项 "+label);
    Validate();
}
