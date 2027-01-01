// 双亲、余份与城册生育名额由试场准备。实际出生、传承、入册和召回走正式入口。
var a=Person(5);var b=Person(0);
for(int k=1;b.data.sex==a.data.sex;k++)b=Person(k);
long firstId=a.id,secondId=b.id;
AscendTo(a,0,6);AscendTo(b,1,9);
var spare=(IList)Read(Profile(a),"Reserve");
int Provide(){
    Check(Supply(0,9)&&Supply(0,9),"未备余料");
    Book("StoreExtra",firstId,city.id,Profile(a));
    Check(spare.Count==1,"未存余份");return Number(spare[0],"Serial");
}
int Blood(Actor person){person.data.get("cw.potion.blood",out int value,0);return value;}
int serial=Provide();
var claims=(IDictionary)Read(Ledger(),"People");
int Trait(long id)=>Convert.ToInt32(((IList)Read(claims[id],"Traits"))[0]);
long live=0;
int births=0;
while(live==0&&births++<64){
    var newborn=BabyMaker.makeBaby(a,b);
    Check(Blood(newborn)==40,"实际出生未记双亲灵性");
    if(Profile(newborn)==null)continue;
    live=newborn.id;
    Check(Trait(live)==serial&&spare.Count==0,"现场继承编号不符");
    Use(domain+"PotionAffinity","Birth",newborn,a,b);
    Check(Trait(live)==serial,"重复传承");
}
Check(live>0,"未发生现场传承");
map.units.checkContainer();
int next=Provide();
int year=WorldCalendar.Year(map.getCurWorldTime());
object month=AccessTools.Method(typeof(WorldCalendar),"MonthIndex").Invoke(null,new object[]{map.getCurWorldTime()});
var census=Run("Local",city);
var residents=(IList)Read(census,"Residents");
foreach(var parent in new[]{a,b}){
    parent.finishStatusEffect("invincible");
    var row=Activator.CreateInstance(AccessTools.Inner(registry,"Cohort"),true);
    Set(row,"Species",parent.asset.id);Set(row,"Subspecies",parent.subspecies.id);
    Set(row,"Year",year-parent.getAge());Set(row,"Adult",16);Set(row,"Lifespan",120);
    Check((bool)Run("ReturnResident",parent,city,census,row,month),"亲本不能归册 "+parent.id);
    Set(row,"Spouse",parent==a?secondId:firstId);
}
map.units.checkContainer();await Game.NextFrame();
var workType=AccessTools.Inner(registry,"Work");
var tasks=Array.CreateInstance(workType,residents.Count);
for(int i=residents.Count-2;i<residents.Count;i++){
    var task=Activator.CreateInstance(workType);
    Set(task,"Fertile",true);Set(task,"Births",1);
    tasks.SetValue(task,i);
}
long archived=0;
int rolls=0;
while(archived==0&&rolls++<64){
    var children=(IList)Run("Families",census,tasks,1,year);
    Check(children.Count==1,"配对失败");
    var row=children[0];long id=(long)Call(row,"IdAt",0);
    Check(Number(row,"BirthAffinity")==40,"城册灵性未生效");
    Run("Name",census,city,row);residents.Add(row);
    if(claims.Contains(id))archived=id;
}
Check(archived>0&&Trait(archived)==next&&spare.Count==0,"城册继承失败");
Run("Store",city,census);
await Reload("birthright");
claims=(IDictionary)Read(Ledger(),"People");
Check(Trait(live)==serial&&Trait(archived)==next&&Blood(map.units.get(live))==40,"读档后子代丢失");
var recalled=People.Activate(archived);
Check(recalled?.id==archived&&Blood(recalled)==40&&Trait(archived)==next,"回图后子代血脉或余份丢失");
Validate();
return new{firstId,secondId,live,serial,births,archived,next,rolls,blood=Blood(recalled)};
