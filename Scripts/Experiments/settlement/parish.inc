// 主持保留在城册，实际交接只能由离任触发。核对存档、两次换层与线程排序。
var a=Person(5);var peer=Person(4);long successor=peer.id;
object Board()=>AccessTools.Property(Part("Organizations.Registry"),"Current").GetValue(null);
object Society()=>Book("SocietyOf",successor);
object Body()=>Read(Society(),"Group");
a.finishStatusEffect("invincible");
long id=a.id;
AscendTo(a,1,2);AscendTo(peer,3,2);
Check((bool)Use(domain+"PotionCongregation","Found",a)&&(bool)Book("Join",peer.id,Book("SocietyOf",id)),"名册");
long group=(long)Read(Body(),"Id");
var bids=AccessTools.Inner(Part("Organizations.Registry"),"Bid");
var input=Array.CreateInstance(bids,512);
for(int i=0;i<input.Length;i++)input.SetValue(Activator.CreateInstance(bids,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,
    new object[]{group,(long)Read(Body(),"Seat"),(long)Read(Body(),"Revision"),i%2==0?id:successor,0L,
        Read(Read(Body(),"Rule"),"Goals"),(i*17)%43,i%13,i%29,0L,0,0L},null),i);
var serial=(int[])Use("Organizations.Registry","Rank",input,false);
var parallel=(int[])Use("Organizations.Registry","Rank",input,true);
Check(serial.SequenceEqual(parallel),"组织候选排序不一致");
var p=Profile(a);
var trait=((IList)Read(p,"Traits"))[0];
var now=map.getCurWorldTime();
var month=AccessTools.Method(typeof(WorldCalendar),"MonthIndex").Invoke(null,new object[]{now});
var row=Activator.CreateInstance(AccessTools.Inner(registry,"Cohort"),true);
Set(row,"Species",a.asset.id);Set(row,"Subspecies",a.subspecies.id);Set(row,"Year",WorldCalendar.Year(now)-a.getAge());
Set(row,"Adult",16);Set(row,"Lifespan",120);
var census=Run("Local",city);
Set(p,"FrenzyUntil",now+10);
Check(!(bool)Run("ReturnResident",a,city,census,row,month),"发狂时仍收回真身");
Set(p,"FrenzyUntil",0d);
Check((bool)Run("ReturnResident",a,city,census,row,month),"未能归册 "+Use("Persistence.WorldObjectSaveService","BlockedBy",a.GetExtend()));
map.units.checkContainer();await Game.NextFrame();
Check((bool)Run("InDirectory",id),"名册找不到本人");
map.map_stats.world_time+=720*WorldCalendar.DaySeconds;
Use(world,"Update");
await Reload("roll");
int count=map.units.getSimpleList().Count;
var board=Use("Compatibility.GodTools.PotionCensus","Read",Ledger());
Check(map.units.getSimpleList().Count==count&&(bool)Run("InDirectory",id),"统计强制唤醒");
Call(Board(),"Tick",map.getCurWorldTime());
Check((long)Read(Body(),"Id")==group&&(long)Read(Body(),"Chief")==id&&((IList)Read(Body(),"Roster")).Count==2&&
    Number(Body(),"Successions")==0&&(bool)Run("InDirectory",id),"缺席期间被误判为退会");
var returned=People.Activate(id);
Check(returned?.id==id&&Profile(returned)!=null&&Equals(((IList)Read(Profile(returned),"Traits"))[0],trait)
    &&Arts(returned).Count==8&&!Cultisyses.HasAnyCultisys(returned.GetExtend()),"复员人物串号、跨修或原件丢失");
Validate();
Check((bool)Call(Board(),"Contains",Body(),returned)&& (bool)Call(Board(),"Leave",Body(),returned),"复员离任");
Check((long)Read(Body(),"Chief")==successor&&(long)Read(Body(),"Id")==group&&Number(Body(),"Successions")==1,"会号或继任错误");
await Reload("parish");
Check(Number(Body(),"Successions")==1&&((IList)Read(Body(),"Roster")).Count==1,"读档多计继任");
return new{id,group,trait,days=720,active=count,successor,ranked=serial.Length};
