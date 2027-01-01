// 登记两次错拍的后招。分别在主招存续、只余等待、第一道追刃已离手时切档。
const string mode="__MODE__";
bool missed=mode.StartsWith("wall");
bool borrowBear=mode.Contains("bear");
bool onHit=mode.Contains("hit")||missed||borrowBear;
var student=Adept(1,2);
var who=student.Base;
var opponent=PartnerAt(3,0);
var originPoint=center-Vector2.right*3.21f;
var targetPoint=center+Vector2.right*2.98f;
Stay(who,originPoint);Stay(opponent,targetPoint);
opponent.setKingdom(map.kingdoms_wild.get("mad"));
who.addAggro(opponent);opponent.addAggro(who);
long enemy=opponent.id,sender=who.id;
string main="v4.thunder_writ",reply="v4.spirit_blade";
long rearId=0;
if(onHit){
 var rear=borrowBear?map.units.createNewUnit("bear",GroundAt(9,1),pAdultAge:true,pSpawnWithItems:false):
      Human(GroundAt(9,1),2,"受刃人").Base;
 map.units.checkContainer();
 if(borrowBear){rear.addTrait("super_health");rear.setStatsDirty();rear.updateStats();rear.setHealth(rear.getMaxHealth());}
 // 临时改阵营在原版读档后会随种族重选。双方的敌意在两个分支中都由同一项正式特质维持。
 rear.addTrait("madness");rear.setKingdom(opponent.kingdom);
 Stay(rear,center+new Vector2(9f,missed?-1f:1f));rearId=rear.id;
 who.addAggro(rear);rear.addAggro(who);
}
Learn(student,main);Learn(student,reply);
string book=ComposeArt(new{Rules=3,Basis=main,Stages=new[]{new{Spell=reply,On=onHit?32:1,Delay=1460,Limit=1,Repeat=2,Interval=1230}}});
Learn(student,book);await Frames(4);Focus(student);
float before=student.GetCultisys<Xian>().wakan;
var request=new ActiveAbilityTarget(null,targetPoint,attackKingdom:who.kingdom);
Check(ActiveAbilityService.TryUse(student,ResolveMove(student,book),request,ActiveAbilityUseOrigin.Script),"连术未受理");
Cultiway.Content.Visuals.PixelFx.PixelWorldCast Active()=>Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().SingleOrDefault(c=>c.Definition==book);
var flight=Active();Check(flight!=null,"未见法体");
var track=new List<(double at,string phase,long target,int loss,float x,float y,float z)>();
var photos=new List<object>();
var people=new List<object>();
void RollCall(string when){
 foreach(long k in new[]{enemy,rearId}){
    var actor=map.units.get(k);if(actor==null)continue;
    people.Add(new{when,actor.id,body=actor.asset.id,team=actor.kingdom?.id,side=who.kingdom?.id,
      hostile=Cultiway.Core.Skills.Effects.SkillTargetRelationResolver.IsHostile(who,actor),
      health=actor.getHealth(),at=(actor.current_position-center).ToString("F3"),z=actor.position_height,
      height=T("Combat.SpatialActorPose").GetMethods(F).Single(m=>m.Name=="Height"&&m.GetParameters().Length==1).Invoke(null,new object[]{actor})});
 }
}
RollCall("开始");
double now=map.getCurWorldTime();
double elapsed=0;
void Remember(){
 foreach(var f in flight.Facts)track.Add((Math.Round(elapsed+f.WorldTime-now,3),f.Phase,f.Target,f.HealthLost,(float)Math.Round(f.Point.x-center.x,3),(float)Math.Round(f.Point.y-center.y,3),(float)Math.Round(f.Height,3)));
}
async Task Keep(string caption,int pending,bool inFlight){
 var snapshot=Call(flight,"CaptureFlight");
 Check(snapshot!=null,"在途段未收录 "+caption+" "+Newtonsoft.Json.JsonConvert.SerializeObject(flight.Facts.Select(f=>f.Phase)));
 var delayed=Read(snapshot,"Delayed") as IList;
 int waits=delayed?.Count??0;
 var records=((IEnumerable)Read(snapshot,"Parts")).Cast<object>().Select(p=>new{
  type=(string)Read(p,"Shape"),path=Read(p,"Trail"),done=(bool)Read(p,"Retired")
 }).ToArray();
 Check(waits==pending&&(!inFlight||records.Any(x=>!x.done&&x.path!=null)),
  "存入阶段不符 "+caption+" "+waits+" / "+Newtonsoft.Json.JsonConvert.SerializeObject(records));
 int current=opponent.getHealth();float cost=student.GetCultisys<Xian>().wakan;
 double Started()=>Convert.ToDouble(T("Visuals.PixelFx.PixelWorldCast").GetProperty("StartedAt",F).GetValue(flight));
 var savedClock=new{world=map.getCurWorldTime(),start=Started(),updated=Read(flight,"elapsed"),interval=Read(snapshot,"Time")};
 long castNo=flight.Id;
 Remember();
 elapsed+=map.getCurWorldTime()-now;
 var path=await Save();
 await Load(path);
 now=map.getCurWorldTime();
 flight=Active();who=map.units.get(sender);opponent=map.units.get(enemy);student=who.GetExtend();
 Check(flight!=null&&flight.Id==castNo&&opponent.getHealth()==current&&Mathf.Abs(student.GetCultisys<Xian>().wakan-cost)<.01f,
 "归档重放或实证丢失 "+caption+" / "+castNo+" / "+flight?.Id);
 var loadedClock=new{world=map.getCurWorldTime(),start=Started(),updated=Read(flight,"elapsed")};
 RollCall(caption);photos.Add(new{caption,waits,records,current,cost,elapsed,savedClock,loadedClock});
}
async Task Through(string phase){
 Config.paused=false;
 await Game.WaitUntil(()=>flight.Facts.Any(t=>t.Phase.Contains(phase))||flight.Finished||map.getCurWorldTime()-now>6,400);
 Config.paused=true;
 Check(flight.Facts.Any(t=>t.Phase.Contains(phase)),"缺少 "+phase+" / "+string.Join(",",flight.Facts.Select(x=>x.Phase)));
}
await Through(onHit?"Damage":"Released");
if(mode=="early")await Keep("主术刚离手",2,false);
if(mode=="delayed"||mode=="twice"||mode=="hit"||mode=="wall"||mode=="bear"){
 await RunFor(onHit?.36f:1.02f);
 await Keep("主术已消，尚有两拍",2,false);
}
if(mode=="child"||mode=="twice"||mode=="hit"||mode=="wall"||mode=="bear"){
 await Through("Released · 1");
 await Keep("第一道追刃已离手",1,true);
}
await RunFor(5.28f);
Remember();
var outs=track.Where(x=>x.phase.Contains("Released")).ToArray();
var injuries=track.Where(x=>x.phase.Contains("Damage")&&(x.target==enemy||rearId!=0&&x.target==rearId)).ToArray();
float paid=before-student.GetCultisys<Xian>().wakan;
RollCall("收势");var proof=new{mode,people,book,photos,enemy,rearId,track=track.Select(s=>new{s.at,s.phase,s.target,s.loss,s.x,s.y,s.z}).ToArray(),ended=flight.Finished,paid,outgoing=outs.Length,hits=injuries.Length,life=injuries.Sum(x=>x.loss)};
int blocked=track.Count(p=>p.phase.Contains("Obstacle"));
// 矮的熊身只高半格，追刃从头顶飞过去，仍须撞上远处的树。
bool agreed=(missed||borrowBear)?injuries.Length==1&&blocked==2:injuries.Length==3&&blocked==0&&
   injuries.Count(p=>p.target==enemy)==(onHit?1:3)&&injuries.Count(p=>p.target==rearId)==(onHit?2:0);
Check(flight.Finished && outs.Length==3 && agreed && Mathf.Abs(paid-17f)<.01f && Math.Abs(outs[2].at-outs[1].at-1.23)<.15,
 "后招错拍、重复或落空 "+Newtonsoft.Json.JsonConvert.SerializeObject(proof));
return proof;
