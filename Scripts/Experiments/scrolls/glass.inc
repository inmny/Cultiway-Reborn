string mirror="v4.__FACE__",assault="v4.__SPELL__",mode="__MODE__";
var foe=enemy.GetExtend();
Learn(owner,mirror);Learn(foe,assault);
var barrier=ResolveMove(owner,mirror);
var blade=ResolveMove(foe,assault);
int hp=enemy.getHealth(),guardHp=rider.getHealth();
float purse=Energy(owner,0),otherPurse=Energy(foe,0);
double Clock()=>(double)Read(time,"LocalTime");
double began=Clock(),impact=-1;
long casterNo=rider.id,victimNo=enemy.id,reserveNo=parked.id;
object team=null,scene=null,from=null,to=null;
var steps=new List<object>();
var snapshots=new List<object>();
object Participant(object who)=>((IDictionary)Read(team,"people")).Values.Cast<object>().Single(x=>Read(x,"Body")==who);
void Meet(){
 var battle=Read(space,"Battle");Call(time,"SetPaused",false);Put(battle,"NextEncounter",0d);
 var waits=(IDictionary)Read(battle,"Recovery");
 waits[rider.id]=Clock()+15;waits[enemy.id]=Clock()+15;
 Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);
 Call(time,"SetPaused",true);
 team=Read(space,"Combat");scene=Read(team,"scene");
 from=Call(scene,"FindPerson",casterNo);to=Call(scene,"FindPerson",victimNo);
 Check(from!=null&&to!=null,"当地未遇");
 foreach(var who in new[]{from,to}){
    var unit=Participant(who);
    Put(unit,"Next",Clock()+15);
 }
 Call(worlds,"Focus",id);
}
IEnumerable<Cultiway.Content.Visuals.PixelFx.PixelWorldCast> FlyingNow()=>((IEnumerable)Read(Read(scene,"Casts"),"Active")).Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>();
Meet();
var seed0=Read(from,"Foot");var seed1=Read(to,"Foot");
bool Use(object who,object target,ActiveAbilityHandle skill){
 return (bool)Call(team,"UseHandle",Participant(who),target,skill,default(Cultiway.Core.Skills.Components.SkillCastRuntimeData),null,null);
}
var mirrorOK=Use(from,to,barrier);
var cast=Read(Participant(from),"FixedCast")as Cultiway.Content.Visuals.PixelFx.PixelWorldCast??FlyingNow().FirstOrDefault(q=>(string)Read(q,"ability")==mirror);
Check(mirrorOK&&cast!=null,"镜术未出 "+mirror+" "+purse+" / "+seed0+" / "+seed1);
long castNo=cast.Id;
Put(Participant(from),"Next",Clock()+15);
float paid=purse-Energy(owner,0),shotCost=0;
bool launched=false;
int previousLaunch=0,previousStop=0,releases=0,stopped=0;
int life=hp,guardLife=guardHp;
int Num(string s)=>Convert.ToInt32(Read(scene,s));
void ReadEngagement(){
 int now=Num("Released"),hits=Num("Intercepts");
 double age=Clock()-began;
 releases+=now-previousLaunch;
 stopped+=hits-previousStop;
 if(hits>previousStop && impact<0)impact=age;
 if(now!=previousLaunch || hits!=previousStop || life!=enemy.getHealth() || guardLife!=rider.getHealth())
     steps.Add(new{age,releases,stopped,loss=hp-enemy.getHealth(),through=guardHp-rider.getHealth()});
 previousLaunch=now;previousStop=hits;
 life=enemy.getHealth();guardLife=rider.getHealth();
}

async Task ReadBack(){
  Config.paused=true;ReadEngagement();
  double hour=Clock();
  float ours=Energy(owner,0),theirs=Energy(foe,0);
  var spells=FlyingNow().Where(x=>!x.Finished).ToList();
  var current=spells.SingleOrDefault(q=>q.Id==castNo);
  var state=current==null?null:Call(current,"CaptureFlight");
  int pending=state==null?0:((IList)Read(state,"Parts")).Count;
  int crossings=0;
  var outstanding=state==null?null:Read(state,"Pending")as IList;
  int receipts=outstanding?.Count??0,retired=0,returned=0;
  if(state!=null)foreach(var part in (IEnumerable)Read(state,"Parts")){
      if((bool)Read(part,"Retired"))retired++;
      if(Read(part,"Loan")!=null)returned++;
  }
  if(state!=null)foreach(var part in (IEnumerable)Read(state,"Parts"))
      if(part.GetType().GetField("Crossings",F)?.GetValue(part) is IList feet)crossings+=feet.Count;
  string checkpoint=await Save();
  await Load(checkpoint);
  worlds=manager;
  space=Call(worlds,"Get",id);time=Read(space,"Clock");
  hold=Read(Call(worlds,"Get",other),"Clock");
  Check(Math.Abs(Clock()-hour)<.0001&&Equals(frozen,Read(hold,"LocalTime")),"旁界误走");
  rider=map.units.get(casterNo);enemy=map.units.get(victimNo);parked=map.units.get(reserveNo);
  owner=rider.GetExtend();foe=enemy.GetExtend();
  Check(life==enemy.getHealth()&&guardLife==rider.getHealth(),"续战前已含实伤");
  Check(Math.Abs(ours-Energy(owner,0))<.001f && Math.Abs(theirs-Energy(foe,0))<.001f,"重复扣费");
  int flights=((IList)Read(Read(space,"Battle"),"Flights")).Count;
  var beforeScene=scene;
  Call(worlds,"Focus",id);Meet();
  Check(beforeScene!=scene,"读回仍引用旧战场");
  // 新战场从零计数。MeetResidents 会立即跑第一拍，不能把那一拍产生的触点当成旧基线。
  int receivedAtLoad=Num("Released"),interceptedAtLoad=Num("Intercepts");
  previousLaunch=previousStop=0;
  ReadEngagement();
  bool found=FlyingNow().Any(x=>x.Id==castNo&&(string)Read(x,"ability")==mirror);
  snapshots.Add(new{age=hour-began,frozen=Equals(frozen,Read(hold,"LocalTime")),found,pending,flights,crossings,receipts,retired,returned,receivedAtLoad,interceptedAtLoad,ours,theirs,life,guardLife});
}
double delay=__DELAY__d;
// 普通火球有约五个当地时步，剑气只有四步，第二个存点必须在受伤之前。
double returnWindow=mode=="laid"?1.33d:assault=="v4.fireball"?.148d:.072d;
bool once=false,twice=false;
for(int j=0;j<900&&Clock()-began<5.4;j++){
  double age=Clock()-began;
  if(!launched&&age>=delay){
    bool fired=Use(to,from,blade);
    shotCost=otherPurse-Energy(foe,0);
    Check(fired,"来招未出 "+assault+" / "+otherPurse);
    launched=true;Put(Participant(to),"Next",Clock()+15);
  }
  Call(time,"SetPaused",false);Config.paused=false;
  await Game.NextFrame();Config.paused=true;ReadEngagement();
  if(impact<0 || mode=="direct")continue;
  if(!once && (mode=="caught"||mode=="twice" || Clock()-began>=impact+returnWindow)){
      once=true;await ReadBack();
  }else if(mode=="twice"&&!twice&&Clock()-began>=impact+returnWindow){
      twice=true;await ReadBack();
  }
}
ReadEngagement();
var record=new{mirror,assault,mode,delay,began,age=Clock()-began,id,other,impact,releases,stopped,
  paid,shotCost,net=purse-Energy(owner,0),due=otherPurse-Energy(foe,0),loss=hp-enemy.getHealth(),through=guardHp-rider.getHealth(),
  mainLoss=standby-parked.getHealth(),frozen=Equals(frozen,Read(hold,"LocalTime")),steps,snapshots,retained=FlyingNow().Count(x=>!x.Finished)};
Check(record.age>=5.37&&paid>0&&shotCost>0 &&record.frozen&&record.mainLoss==0,"初始条件 "+Newtonsoft.Json.JsonConvert.SerializeObject(record));
return record;
}catch(Exception detail){return new{error=detail.ToString()};}
