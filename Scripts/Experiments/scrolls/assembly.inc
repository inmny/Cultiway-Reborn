// 开场只给双方队列、所学、足量的本人资源和初始敌意。每条阵线从画面上沿往下排。
var orderOfBattle=new int[]{__SEATS__};
var group=orderOfBattle.Select(index=>index==firstArt?left:index==secondArt?right:Adept(index,tier)).ToArray();
int breadth=group.Length/2;
var ids=group.Select(f=>f.Base.id).ToArray();
var roster=group.Select(f=>f.Base).ToArray();
bool Here(int i)=>roster[i].data?.id==ids[i]&&roster[i].isAlive();
Check(first.kingdom!=second.kingdom&&ids.Distinct().Count()==group.Length,"队列相混");
for(int i=0;i<group.Length;i++){
 var p=group[i];var a=p.Base;int index=orderOfBattle[i];
 if(i>1)a.setKingdom(i%2==0?first.kingdom:second.kingdom);
 var verified=Master(p,index);
 float flank=i%2==0?-1:1;
 int row=i/2;
 float shift=1.07f*Math.Abs(row-(breadth-1)*.5f);
 var spot=center+new Vector2(flank*(__REACH__f+shift),((breadth-1)*.5f-row)*2.71f);
 Ready(a,spot);
 a.removeTrait("peaceful");a.removeTrait("super_health");
 a.cancelAllBeh();a.clearWait();a.setStatsDirty();a.updateStats();
 a.setHealth(a.getMaxHealth());a.attack_timer=0;a.data.stamina=100;
 __POWER__
 var h=new List<ActiveAbilityHandle>();ActiveAbilityService.Collect(p,h);
 foreach(var m in h)if(!string.IsNullOrEmpty(m.EntryId)&&m.EntryId.StartsWith("v4.")&&Learned(p).Contains(m.EntryId))
    titleByKey[m.EntryId]=Heading(m.EntryId);
 Check(verified.All(e=>h.Any(x=>x.EntryId==e))&&a.isAlive()&&a.getHealth()==a.getMaxHealth(),"开场不符 "+elements[index]);
 learned.Add(new{verified,actor=a.id,school=elements[index],side=i%2,row,health=a.getHealth(),max=a.getMaxHealth(),
   energy=Energy(p,index),x=spot.x-center.x,y=spot.y-center.y,skills=h.Select(x=>x.EntryId).ToArray()});
}
Call(map.sim_object_zones,"recalc");
lens=12.77f;lookAt=center+Vector2.up*1.41f;
Config.setWorldSpeed("x2",false);Time.captureFramerate=fps;
ActionSimulation.CastStarted+=starts.Add;ActionSimulation.ContactConfirmed+=hits.Add;ActionSimulation.CastEnded+=ends.Add;
double started=map.getCurWorldTime(),elapsed=0,lastThreat=0,decided=-1;
for(int i=0;i<group.Length;i++){
 for(int j=1-i%2;j<group.Length;j+=2)roster[i].addAggro(roster[j]);
 roster[i].setAttackTarget(roster[i^1]);
}
// 不改变对战。人散开时跟随当前交手最密的阵面。脚点另存给片底全场图，离席者留零。
var interest=new double[ids.Length];
for(int i=0;i<ids.Length;i++)interest[i]=-100;
int weaponSeen=0,hitSeen=0,previous=-1,chosen=-1;
double framedAt=-10;
void Attention(long actorID){
   int slot=Array.IndexOf(ids,actorID);
   if(slot>=0)interest[slot]=elapsed;
}
float Square(int i,int j)=>(roster[i].current_position-roster[j].current_position).sqrMagnitude;
void FocusPair(){
   for(;weaponSeen<starts.Count;weaponSeen++)Attention(starts[weaponSeen].SourceId);
   for(;hitSeen<hits.Count;hitSeen++)Attention(hits[hitSeen].TargetId);
   float best=float.NegativeInfinity;
   int anchor=-1;
   int target=-1;
   Vector2 middle=lookAt;
   // 从两侧的活人中挑选距离近、刚有来往的一对。短时间内不抢另一侧的镜头。
   for(int i=0;i<ids.Length;i++){
      if(!Here(i))continue;
      for(int j=1-i%2;j<ids.Length;j+=2){
         if(!Here(j))continue;
         float gap=Mathf.Sqrt(Square(i,j));
         float score=6f-Mathf.Min(16,gap*.42f);
         score+=Mathf.Max(0,7f-2f*(float)(elapsed-interest[i]));
         score+=Mathf.Max(0,4f-2f*(float)(elapsed-interest[j]));
         if(roster[i].attack_target==roster[j])score+=5;
         if(roster[j].attack_target==roster[i])score+=3;
         if(i==chosen){
            score+=1.57f;
            if(elapsed-framedAt<1.52)score+=9;
            if(j==previous)score+=1;
         }
         var centre=Vector2.Lerp(roster[i].current_position,roster[j].current_position,Mathf.Min(.5f,5.5f/Mathf.Max(1,gap)));
         if(Vector2.Distance(lookAt,centre)<10)score+=1.85f;
         if(score<=best)continue;
         best=score;anchor=i;target=j;middle=centre;
      }
   }
   if(anchor<0)return;
   if(anchor!=chosen)framedAt=elapsed;
   chosen=anchor;previous=target;
   var low=middle;
   var high=middle;
   for(int i=0;i<ids.Length;i++){
      if(!Here(i))continue;
      Vector2 pos=roster[i].current_position;
      if(Mathf.Abs(pos.x-middle.x)>14.31f||Mathf.Abs(pos.y-middle.y)>8.17f)continue;
      low=Vector2.Min(low,pos);
      high=Vector2.Max(high,pos+Vector2.up*(.73f+Mathf.Min(4f,roster[i].position_height)));
   }
   var frame=Vector2.Lerp(middle,(low+high)*.5f,.77f)+Vector2.up*1.18f;
   float goal=Mathf.Clamp(Mathf.Max((high.y-low.y)*.61f+4.15f,(high.x-low.x)*.34f+3.73f),7.78f,12.48f);
   if(Vector2.Distance(lookAt,frame)>19.73f){
       lookAt=frame;lens=goal;
   }
   else{
       lookAt=Vector2.Lerp(lookAt,frame,.151f);
       lens=Mathf.Lerp(lens,goal,goal<lens?.113f:.216f);
   }
}


int visits=0;
var points=new int[ids.Length];
sight=()=>{
  for(int i=0;i<ids.Length;i++){
   points[i]=0;
   if(!Here(i))continue;
   var unit=roster[i];
   var foot=unit.current_position+unit.move_jump_offset+Vector2.up*unit.position_height;
   var spot=camera.WorldToViewportPoint(new Vector3(foot.x,foot.y,unit.position_height));
   int x=Mathf.RoundToInt(1280*spot.x);
   int y=Mathf.RoundToInt(720*(1-spot.y));
   if(x>0&&x<1280&&y>0&&y<720)points[i]=y*1280+x;
  }
};
Config.paused=false;
while(elapsed<__DURATION__){
 await Game.NextFrame();elapsed=map.getCurWorldTime()-started;
 foreach(Cultiway.Content.Visuals.PixelFx.PixelWorldCast cast in Flying()){
   if(!seen.Add(cast.Id))continue;
   var owner=Read(cast,"Source") as Actor;
   int index=Array.IndexOf(roster,owner);if(index<0||owner.data?.id!=ids[index])continue;
   Attention(ids[index]);
   tracked.Add(cast);
   actions.Add(new{t=elapsed,cast.Definition,actor=ids[index],cast.Id});
 }

 int alive=0;
 bool engaged=false;
 for(int i=0;i<roster.Length;i++){
   if(!Here(i))continue;
   alive|=1<<(i&1);
   if(roster[i].has_attack_target&&roster[i].attack_target is Actor foe){
      int j=Array.IndexOf(roster,foe);
      if(j>=0&&Here(j)&&(j&1)!=(i&1))engaged=true;
   }
 }
 if(alive==3){
    FocusPair();
 }else if(decided<0)decided=elapsed;
 int attempts=tracked.Count+starts.Count(x=>ids.Contains(x.SourceId))+hits.Count(x=>ids.Contains(x.TargetId));
 if(engaged||attempts>visits)lastThreat=elapsed;
 visits=attempts;
 if(elapsed>=frameNo/(double)fps){
   Collect();
   var hp=Enumerable.Range(0,ids.Length).Select(i=>Here(i)?roster[i].getHealth():0).ToArray();
   var fieldPoints=roster.SelectMany((a,i)=>Here(i)?new[]{a.current_position.x-center.x,a.current_position.y-center.y}:new float[2]).ToArray();
   sample.Add(new{t=elapsed,hp,alive,lens,points=points.ToArray(),fieldPoints,chosen,previous,cx=lookAt.x-center.x,cy=lookAt.y-center.y});
 }
 if(decided>=0&&elapsed-decided>2.7&&tracked.All(c=>c.Finished))break;
 if(elapsed-lastThreat>16)break;
}
Config.paused=true;
var timeline=tracked.SelectMany(c=>c.Facts.Select(f=>new{c.Id,t=Math.Round(f.WorldTime-started,3),f.Phase,f.HealthLost,f.Target})).ToArray();
FileOf("events",timeline);
var weapon=starts.Where(x=>ids.Contains(x.SourceId)).Select(x=>new{t=x.WorldTime-started,actor=x.SourceId,x.AbilityId,x.CastId}).ToArray();
var duel=new{scope=stage,departed=decided<0&&elapsed-lastThreat>16,decided,titleByKey,tier,seed,limit,learned,fps,frameNo,
    elapsed,actions,weapon,sample};
FileOf("duel",duel);
return new{dir,frameNo,elapsed,decided,duel.departed,weapons=weapon.Length,total=actions.Count,final=sample.Last()};
