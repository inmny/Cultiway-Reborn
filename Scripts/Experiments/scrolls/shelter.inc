// 护面和三支来箭已经起手。第一支被挡、后两支在途时存档，不另发指令。
var guard=Adept(0,2);var caster=guard.Base;
// 三名来客均沿用本人阵营，守关人独自敌对。临时把人改成狼群成员不能随档保存。
caster.addTrait("madness");
caster.setKingdom(map.kingdoms_wild.get("mad"));
var archers=new[]{Adept(1,0),Adept(2,0),Adept(3,0)};
string strike="v4.spirit_blade";
var intercept=origin+Vector2.right*2.31f;
caster.addTrait("super_health");caster.setStatsDirty();caster.updateStats();
Stay(caster,origin);Learn(guard,basis);
for(int j=0;j<archers.Length;j++){
  var hostile=archers[j];
  Learn(hostile,strike);
  Stay(hostile.Base,center+Vector2.right*3.88f+Vector2.up*(j==0?0:j==1?1.44f:-1.44f));
  hostile.Base.addAggro(caster);caster.addAggro(hostile.Base);
}
Call(map.sim_object_zones,"recalc");
await Frames(4);
int hp=caster.getHealth();
bool Send(ActorExtend user,string id,Vector2 aim)=>
 ActiveAbilityService.TryUse(user,ResolveMove(user,id),new ActiveAbilityTarget(null,aim,attackKingdom:user.Base.kingdom),ActiveAbilityUseOrigin.Script);
IEnumerable<Cultiway.Content.Visuals.PixelFx.PixelWorldCast> Launched(string id)=>
 Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().Where(k=>k.Definition==id&&!k.Finished);
float Barrier(object cast)=>((IEnumerable)Read(Read(cast,"runner"),"Parts")).Cast<object>().Select(p=>(float)Read(p,"Barrier")).Sum();
foreach(var f in archers){
  Check(Cultiway.Core.Skills.Effects.SkillTargetRelationResolver.IsHostile(f.Base,caster,f.Base.kingdom),"两边不是对手");
  Check(!archers.Any(o=>o!=f&&Cultiway.Core.Skills.Effects.SkillTargetRelationResolver.IsHostile(f.Base,o.Base,f.Base.kingdom)),"三人未成同队");
}
var unitNo=caster.id;
float startPower=guard.GetCultisys<Xian>().wakan;
double startTime=map.getCurWorldTime();
double Age()=>map.getCurWorldTime()-startTime;
Check(Send(guard,basis,intercept),"没有施放护面 "+basis);
var cover=Launched(basis).Single();
int shots=0;
var missiles=new List<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>();
float full=0;
bool ready=false;
Config.paused=false;
for(int n=0;n<280&&!cover.Finished;n++){
 await Game.NextFrame();
 if(Age()>=frameNo*.05)Collect();
 full=Mathf.Max(full,Barrier(cover));
 if(shots<3&&Age()>=.06+shots*.133){
    var enemy=archers[shots];
    Check(Send(enemy,strike,origin),"箭未发 "+shots);
    missiles.Add(Launched(strike).Single(s=>Read(s,"Caster")==enemy.Base));shots++;
 }
 if(shots<3||cover.Finished||!cover.Facts.Any(m=>m.Phase.Contains("Intercepted")))continue;
 if(Call(cover,"CaptureFlight")!=null&&missiles.Skip(1).All(m=>!m.Finished&&Call(m,"CaptureFlight")!=null)){
    ready=true;break;
 }
}
Config.paused=true;
var existing=cover.Facts.Select(e=>new{t=e.WorldTime-startTime,action=e.Phase,target=e.Target,hp=e.HealthLost}).ToArray();
var last=missiles.Select(m=>m.Facts.Select(e=>new{t=e.WorldTime-startTime,e.Phase,e.Target,e.HealthLost}).ToArray()).ToArray();
var left=Barrier(cover);var savedAt=Age();
FileOf("bar",new{ready,left,full,existing,last,shots,savedAt,unitNo,allies=archers.Select(member=>member.Base.id)});
if(!ready)return new{dir,ready,existing.Length,left,full};
var receipt=Call(cover,"CaptureFlight");
var piece=((IEnumerable)Read(receipt,"Parts")).Cast<object>().Single();
float age=(float)Read(piece,"Age");
float force=guard.GetCultisys<Xian>().wakan;
var coverNo=cover.Id;
var airborne=missiles.Skip(1).Select(m=>m.Id).ToArray();
var previousHealth=caster.getHealth();
int cut=frameNo;
string where=await Save();
foreach(bool reload in new[]{false,true}){
 int firstFrame=0;
 if(reload){
   await Load(where);Time.captureFramerate=20;Config.setWorldSpeed("x1",false);
   foreach(var v in panels)if(v)v.enabled=false;
   Lock(camera);await Frames(4);
   firstFrame=frameNo;
   for(int j=0;j<cut;j++)System.IO.File.Copy(System.IO.Path.Combine(dir,j.ToString("D5")+".jpg"),
      System.IO.Path.Combine(dir,(frameNo++).ToString("D5")+".jpg"));
   caster=map.units.get(unitNo);guard=caster.GetExtend();
   cover=Launched(basis).Single(s=>s.Id==coverNo);
 }
 var later=airborne.Select(k=>Launched(strike).Single(s=>s.Id==k)).ToArray();
 float cost=guard.GetCultisys<Xian>().wakan;
 var campNow=Read(cover,"Side")as Kingdom;
 var sides=later.Select(q=>(Read(q,"Side")as Kingdom)).Select(k=>new{shooting=k?.asset?.id,opposed=k?.isEnemy(campNow),defending=campNow?.asset?.id}).ToArray();
 float hold=Barrier(cover);
 int health=caster.getHealth();
 var item=((IEnumerable)Read(Call(cover,"CaptureFlight"),"Parts")).Cast<object>().Single();
 float again=(float)Read(item,"Age");
 int startMark=cover.Facts.Count;
 startTime=map.getCurWorldTime()-savedAt;
 double stopped=-1;
 Config.paused=false;
 for(int n=0;n<480;n++){
   await Game.NextFrame();
   if(Age()>=(frameNo-firstFrame)*.05)Collect();
   if(cover.Finished&&stopped<0)stopped=Age();
   if(cover.Finished&&later.All(s=>s.Finished)&&Age()>1.78)break;
 }
 Config.paused=true;
 var marks=existing.Concat(cover.Facts.Skip(startMark).Select(e=>new{t=e.WorldTime-startTime,action=e.Phase,target=e.Target,hp=e.HealthLost})).ToArray();
 var outcomes=later.Select(s=>new{s.Id,block=s.Facts.Count(m=>m.Phase.StartsWith("V4 Blocked")),hurt=s.Facts.Sum(m=>m.HealthLost),
    release=s.Facts.Count(m=>m.Phase.StartsWith("V4 Released"))}).ToArray();
 var recordLine=new{basis,id=basis,aid=strike,sides,title=Heading(basis),tier=2,reload,savedAt,full,left,hold,age,again,force,cost,previousHealth,
  health,loss=hp-caster.getHealth(),paid=startPower-force,net=startPower-guard.GetCultisys<Xian>().wakan,coverNo,unitNo,outcomes,stopped,marks,cut,
  ended=cover.Finished&&later.All(s=>s.Finished),camera=lens,rise=lookAt.y-center.y,start=firstFrame,frameNo,elapsed=Age()};
 evidence.Add(recordLine);
 FileOf("proof",evidence);
}
return new{dir,coverNo,ready,left,full,savedAt,frameNo};
}finally{Config.paused=true;Time.captureFramerate=rate;ReleaseView();}
}catch(Exception error){return new{dir,error=error.ToString()};}
