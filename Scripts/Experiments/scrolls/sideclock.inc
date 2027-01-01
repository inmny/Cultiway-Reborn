string step="__MODE__";
Check((string)Read(shot,"ability")==mantra,"本场已有别的试招");
Put(local,"Next",(double)Read(time,"LocalTime")+15);
long casterNo=rider.id,victimNo=enemy.id,reserveNo=parked.id;
var running=(Cultiway.Content.Visuals.PixelFx.PixelWorldCast)shot;
long castNo=running.Id;
var issued=new List<object>();
var times=new List<double>();
var hits=new List<int>();
var snaps=new List<object>();
double Clock()=>(double)Read(time,"LocalTime");
double began=Clock();
double Opened()=>Convert.ToDouble(T("Visuals.PixelFx.PixelWorldCast").GetProperty("StartedAt",F).GetValue(running));
// 洞天战场没有向主图推送事实。读战场当拍的出手累计和受击者真实血量，不覆盖已有的追招通知。
int observed=0;
int last=hp,totalFollow=0,followed=0;
void Remember(){
  int releases=Convert.ToInt32(Read(scene,"Released"));
  int join=Convert.ToInt32(Read(scene,"FollowUps"));
  double at=Clock()-began;
  if(releases!=observed) {
    Check(releases==observed+1,"单拍多次出手");
    issued.Add(new{at,step=join>followed?"追招":"前招",count=releases});
    times.Add(at);observed=releases;
  }
  totalFollow+=join-followed;followed=join;
  int life=enemy.getHealth();
  if(last!=life){
    issued.Add(new{at,hurt=last-life});hits.Add(last-life);last=life;
  }
}
async Task Wait(double until){
  Call(time,"SetPaused",false);Config.paused=false;
  for(int j=0;j<2600&&Clock()<began+until;j++){await Game.NextFrame();Remember();}
  Config.paused=true;Check(Clock()>=began+until,"洞天停钟");
}
async Task Resume(){
  Config.paused=true;
  var book=Call(running,"CaptureFlight");
  Check(book!=null,"本段并非独立在途动作 "+Clock()+" / "+string.Join("、",running.Facts.Select(f=>f.Phase)));
  int lost=hp-enemy.getHealth();float kept=Energy(owner,0);
  double localTime=Clock(),start=Opened();
  var waiting=(IList)Read(book,"Delayed");
  Remember();
  string checkpoint=await Save();await Load(checkpoint);
  worlds=manager;
  space=Call(worlds,"Get",id);hold=Read(Call(worlds,"Get",other),"Clock");
  time=Read(space,"Clock");
  Check(Math.Abs(Clock()-localTime)<.0001&&Equals(frozen,Read(hold,"LocalTime")),"两界时钟不符");
  rider=map.units.get(casterNo);enemy=map.units.get(victimNo);parked=map.units.get(reserveNo);
  Check(rider!=null&&enemy!=null&&parked!=null,"读回遗失人物");
  owner=rider.GetExtend();
  Check(kept==Energy(owner,0)&&hp-enemy.getHealth()==lost,"恢复时多付或多扣");
  var current=Read(space,"Battle");
  int flights=((IList)Read(current,"Flights")).Count;
  Call(worlds,"Focus",id);Call(time,"SetPaused",false);
  Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);
  scene=Read(Read(space,"Combat"),"scene");
  var active=(IEnumerable)Read(Read(scene,"Casts"),"Active");
  running=active.Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().SingleOrDefault(a=>a.Id==castNo&&(string)Read(a,"ability")==mantra);
  Check(running!=null,"施放不在原界 "+flights+" / "+castNo);
  observed=Convert.ToInt32(Read(scene,"Released"));followed=Convert.ToInt32(Read(scene,"FollowUps"));
  snaps.Add(new{localTime,from=start,after=Opened(),lost,kept,flights,pending=waiting?.Count??0});
}
await Wait(.99);
if(step!="direct")await Resume();
await Wait(2.64);
if(step=="twice")await Resume();
await Wait(5.14);
Remember();
float net=energy-Energy(owner,0);
var result=new{step,castNo,began,elapsed=Clock()-began,snaps,times,totalFollow,hits,issued,net,paid,initial=hp,lost=hp-enemy.getHealth(),
   parked=standby-parked.getHealth(),ended=running.Finished,frozen=Equals(frozen,Read(hold,"LocalTime"))};
Check(result.parked==0&&result.frozen&&result.ended&&times.Count==3&&totalFollow==2&&result.lost>0&&paid>0&&net>paid,"洞天追刃 "+Newtonsoft.Json.JsonConvert.SerializeObject(result));
return result;
}catch(Exception detail){return new{error=detail.ToString()};}
