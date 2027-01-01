// 固定两名寻物人和落点，模拟预约后原件被捷足先登、同格换物、超时接手。
var a=Person(0);var b=Person(1);var owner=Person(2);
AscendTo(a,0,9);AscendTo(b,0,9);
int cell=spot.tile_id;
const string seek=domain+"PotionSearch";
var pile=(IDictionary)Read(Ledger(),"Ground");
object Scatter(int rank){
    Check((bool)Book("Carry",owner.id,Pathway(0),rank),"预置落点失败");
    Book("Drop",owner.id,cell,0L,0L);
    Use(seek,"Mark",cell);
    return ((IList)pile[cell])[0];
}
object Create(string type,params object[] args)=>Activator.CreateInstance(Part(seek+"+"+type),
    BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,args,null);
bool Reserve(Actor person,object item,double time)=>(bool)Use(seek,"Reserve",person,Create("Goal",cell,0L,item),time);
void Arrive(Actor person)=>Call(Create("Visit",true),"execute",person);
var original=Scatter(8);
Check(Reserve(a,original,25)&&!Reserve(b,original,25),"重复占位");
Check((bool)Use(seek,"Collect",b,spot,false),"先到者未能拾取");
var replacement=Scatter(8);
Arrive(a);
Check(pile.Contains(cell)&&Book("Held",a.id,Pathway(0),8,false)==null,"旧任务误领");
Check(Reserve(b,replacement,1),"未释放");
map.map_stats.world_time+=2;
Check(Reserve(a,replacement,25),"预约过期未开放");Arrive(b);Arrive(a);
Check(Book("Held",a.id,Pathway(0),8,false)==replacement&&Book("Held",b.id,Pathway(0),8,false)==original,"新旧原件错位");
var relic=Scatter(9);
var destination=spot.neighbours.First(t=>(bool)Use(seek,"Safe",t));
double date=(double)Read(relic,"GroundDay");
bool Move(double day)=>(bool)Book("Drift",cell,destination.tile_id,Pathway(0),date+day);
Check(!Move(359)&&Move(360),"漂移日期错误");
Use(domain+"PotionEffects","Awaken",destination,destination.tile_id,Pathway(0),9,date+3600);
map.units.checkContainer();
var wild=map.units.getSimpleList().Single(x=>Profile(x)!=null&&(bool)Read(Profile(x),"Wild")&&
    ((IList)Read(Profile(x),"Swallowed")).Contains(relic));
long host=wild.id;
var fairy=map.units.createNewUnit("fairy",spot,pAdultAge:true,pSpawnWithItems:false);
map.units.checkContainer();long creature=fairy.id;
Check(((IDictionary)Read(Ledger(),"Packs")).Contains(creature),"生物未领主材");
Book("Drop",creature,cell,0L,0L);
await Reload("seeking");
Check(map.units.get(creature)!=null&&!((IDictionary)Read(Ledger(),"Packs")).Contains(creature),"读档补发已掉落原件");
Check(Profile(map.units.get(host))!=null,"活化宿主丢失");
return new{cell,host,creature,original=Number(original,"Serial"),replacement=Number(replacement,"Serial"),kept=true};
