await Load(initial);
var team=map.cities.list.OrderByDescending(c=>c.units.Count).First().units.Where(a=>a.isAlive() && a.isAdult()).Take(3).ToArray();
var a=team[0];var b=team[1];var c=team[2];
var host=AccessTools.Field(typeof(Cultiway.Core.Coordination.CoordinatedActivityService),"Main").GetValue(null);
var discussion=Part("Interaction.Discussion");
var constructor=discussion.GetConstructors(BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public).Single();
object Begin()=>constructor.Invoke(new object[]{host,a,b,null,null,0});
var contact=Part("Interaction.Contact");
var put=typeof(Entity).GetMethods().Single(m=>m.Name=="AddComponent"&&m.IsGenericMethod&&m.GetParameters().Length==1).MakeGenericMethod(contact);
void Reserve(Actor partner){
    var note=Activator.CreateInstance(contact);
    AccessTools.Field(contact,"Partner").SetValue(note,partner.id);
    put.Invoke(a.GetExtend().E,new[]{note});
}
long Target()=> (long)Read(Use("Interaction.Contact","Read",a),"Partner");
void End(object session)=>AccessTools.Method(discussion,"OnEnded").Invoke(session,new object[]{null});
Reserve(b);End(Begin());
Check(Target()==0,"未结束原会面");
Reserve(b);var old=Begin();
b.die(true);Reserve(c);
End(old);
Check(Target()==c.id,"旧会面解除新约定");
// 使用真实隐匿状态和表现层，省略非必需的演出报告。
const string veil="Combat.BasicSpells.VeilSelfPresentation";
Use("Combat.BasicSpells.VeilSelfCast","ConcealSelf",a,1f);
var play=AccessTools.Method(Part(veil),"Play");
var view=play.Invoke(null,new object[]{null,map,a,null,Activator.CreateInstance(play.GetParameters()[4].ParameterType)});
try{
    map.map_stats.world_time+=.35;
    AccessTools.Method(Part(veil),"LateUpdate").Invoke(view,null);
    Check((bool)Read(view,"sank"),"藏影未隐没");
}finally{Use(veil,"Clear");}
Check(Use(veil,"Find",a)==null,"藏影未清理");
return new{partner=Target(),previous=b.id,silent=true};
