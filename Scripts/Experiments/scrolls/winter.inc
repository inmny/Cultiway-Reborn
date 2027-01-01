// 开局时没有出招也没有身法。只读上个进程留下的个人、两方洞天与同坐标的主图。
var folder=System.IO.Path.Combine(outRoot,"scroll-winter-__BOOK__");
var proof=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"receipt.json")));
Check(run!=(string)proof["run"]&&process!=(int)proof["process"],"游戏未重启");
await Load(folder);
long id=(long)proof["id"],other=(long)proof["other"],casterNo=(long)proof["casterNo"],victimNo=(long)proof["victimNo"],reserveNo=(long)proof["reserveNo"];
string mantra=(string)proof["mantra"];
long castNo=(long)proof["castNo"];
double began=(double)proof["began"],frozen=(double)proof["frozen"];
int standby=(int)proof["standby"],hp=(int)proof["hp"];
float energy=(float)proof["energy"];
var times=proof["before"].ToObject<List<double>>();
var hits=proof["prior"].ToObject<List<int>>();
var worlds=manager;
var space=Call(worlds,"Get",id);var time=Read(space,"Clock");
var hold=Read(Call(worlds,"Get",other),"Clock");
double Clock()=>(double)Read(time,"LocalTime");
bool Frozen()=>Math.Abs((double)Read(hold,"LocalTime")-frozen)<.00001;
Check(Math.Abs(Clock()-(double)proof["saved"])<.00001&&Frozen(),"开局时钟改变");
var rider=map.units.get(casterNo);var enemy=map.units.get(victimNo);var parked=map.units.get(reserveNo);
Check(rider!=null&&enemy!=null&&parked!=null,"读回遗失人物");
var owner=rider.GetExtend();
Check(Learned(owner).Contains(mantra),"未恢复创法所学");
Check(Mathf.Abs(Energy(owner,0)-(float)proof["kept"])<.001f&&hp-enemy.getHealth()==(int)proof["loss"],"恢复即改变支出或受伤");
int last=enemy.getHealth();
int flights=((IList)Read(Read(space,"Battle"),"Flights")).Count;
Call(worlds,"Focus",id);Call(time,"SetPaused",false);
Static("SubWorlds.SubWorldSimulation","MeetResidents",worlds,space);
var scene=Read(Read(space,"Combat"),"scene");
var active=(IEnumerable)Read(Read(scene,"Casts"),"Active");
var running=active.Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().SingleOrDefault(a=>a.Id==castNo&&(string)Read(a,"ability")==mantra);
Check(running!=null,"未找到在途法术 "+flights);
var snapshot=Call(running,"CaptureFlight");
int delayed=((IList)Read(snapshot,"Delayed")).Count;
Check(delayed==(int)proof["pending"],"后招数不符 "+delayed);
int observed=Convert.ToInt32(Read(scene,"Released")),initial=observed,previous=Convert.ToInt32(Read(scene,"FollowUps"));
var issued=new List<object>();
Config.paused=false;
for(int tick=0;tick<2000&&Clock()<began+5.14;tick++){
    await Game.NextFrame();
    double delta=Clock()-began;
    int sent=Convert.ToInt32(Read(scene,"Released"));
    if(observed!=sent){
        Check(sent==observed+1,"一拍多放");
        issued.Add(new{at=delta,step=sent-initial});times.Add(delta);
        observed=sent;
    }
    int left=enemy.getHealth();
    if(left!=last){hits.Add(last-left);issued.Add(new{at=delta,hurt=last-left});last=left;}
}
Config.paused=true;
int later=Convert.ToInt32(Read(scene,"FollowUps"))-previous;
var result=new{run,process,castNo,mantra,flights,delayed,issued,times,hits,later,net=energy-Energy(owner,0),lost=hp-enemy.getHealth(),
    parked=standby-parked.getHealth(),ended=running.Finished,frozen=Frozen()};
Check(Clock()>=began+5.14&&later==delayed&&times.Count==3&&result.ended&&result.frozen&&result.parked==0,"离场或触发不符 "+Newtonsoft.Json.JsonConvert.SerializeObject(result));
return result;
}catch(Exception detail){return new{error=detail.ToString()};}
