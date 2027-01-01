// 单独验证号令。队友、靶子起手不干预首击。合击的动作仍需在出手时任职、就位并且能扣费。
 const string scenario="__MODE__";
 // 实伤回执以未披甲的普通对手检查。身披高阶护甲的骑士另由整场斗法记录免伤结果。
 var chief=second;
 Ready(first,center-Vector2.right*28);
 first=PartnerAt(-2,0);first.setKingdom(map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild));
 Ready(first,center-Vector2.right*1.83f);
 for(int n=0;n<team.Count;n++)Ready(team[n],center+new Vector2(3.16f,(n-1)*1.49f));
 Call(map.sim_object_zones,"recalc");
 var release=ResolveMove(right,scenario=="order"?"v4.full_attack":"v4.legion");
 foreach(var spectator in team.Append(first).Append(chief)){
    spectator.clearAttackTarget();spectator.cancelAllBeh();spectator.stopMovement();spectator.makeWait(12f);
    spectator.attack_timer=spectator==first?12f:0;
 }
 first.addAggro(chief);chief.addAggro(first);chief.setAttackTarget(first);
 void MoveAway(){
   for(int i=0;i<team.Count;i++)Ready(team[i],center+new Vector2(16+i,0));
   Call(map.sim_object_zones,"recalc");
 }
 float Partners()=>(float)Read(ActiveAbilityService.ResolveTacticalProfile(right,release,first),"Assistance");
 if(scenario=="far")MoveAway();
 var prior=Partners();float energy=right.GetCultisys<Knight>().vigor;
 bool used=ActiveAbilityService.TryUse(right,release,new ActiveAbilityTarget(first,first.current_position,attackKingdom:chief.kingdom),ActiveAbilityUseOrigin.Script);
 float paid=energy-right.GetCultisys<Knight>().vigor;
 if(scenario=="far"){
    Check(prior==0&&!used&&paid==0,"不在场仍能借人 "+prior+" / "+used+" / "+paid);
    return new{dir,scenario,prior,used,paid};
 }
 Check(prior>0&&used&&paid>0,"不能起令 "+prior+" / "+used+" / "+paid+" / "+ActiveAbilityService.ResolveControlState(right,release).BlockReason);
 var firstCall=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().Single(r=>Read(r,"Source")==chief&&r.Definition==release.EntryId);
 double lostAt=-1,stop=-1;int samples=0,pendingSamples=0;
 if(scenario=="evade")Ready(first,center+new Vector2(-18,0));
 bool moved=false;
 var signalSet=T("Concord").GetField("pending",F).GetValue(null);
 var log=new List<object>();
 Config.paused=false;
 while(elapsed<8&&samples++<600){
    await Game.NextFrame();
    elapsed=map.getCurWorldTime()-started;
    if((bool)Call(signalSet,"Contains",chief.id))pendingSamples++;
    bool injured=firstCall.Facts.Any(f=>f.HealthLost>0);
    if(injured&&lostAt<0)lostAt=elapsed;
    if(injured&&!moved&&scenario=="retreat"){MoveAway();moved=true;}
    if(firstCall.Finished&&stop<0)stop=elapsed;
    foreach(object plan in allSignals)
        if(!lines.ContainsKey(plan)&&(long)Read(plan,"chief")==secondId){
           lines.Add(plan,elapsed);
           log.Add(new{elapsed,formation=((IEnumerable)Read(plan,"team")).Cast<Actor>().Select(unit=>new{
              unit.id,weapon=unit.getWeaponAsset()?.id,distance=Vector2.Distance(unit.current_position,first.current_position),
              choice=Call(plan,"Choice",unit).ToString(),unit.attack_timer}).ToArray()});
        }
    if(samples%5==0||firstCall.Finished&&elapsed-stop<.2)log.Add(new{elapsed,partners=Partners(),lostAt,stop,
       waiting=Read(signalSet,"Count"),acting=Static("Concord","Occupied",chief),own=Read(firstCall,"OnEnded")!=null,
       busy=Static("Visuals.PixelFx.PixelWorldCast","IsBusy",chief),ready=team.Select(u=>Static("Concord","Free",u,true)).ToArray()});
    if(elapsed>=frameNo/(double)fps)Collect();
 }
 Config.paused=true;
 var answered=lines.Select(q=>new{when=q.Value,guards=(int)Read(q.Key,"Guards"),shots=(int)Read(q.Key,"Shots"),
       charges=(int)Read(q.Key,"Charges"),result=Read(q.Key,"Result"),done=(bool)Read(q.Key,"Finished")}).ToList();
 int count=answered.Sum(v=>v.guards+v.charges+v.shots);
 var reports=firstCall.Facts.Select(e=>new{action=e.Phase,hp=e.HealthLost,t=e.WorldTime-started}).ToArray();
 string name=release.EntryId;
 bool grouped=scenario=="order"||scenario=="legion";
 var proof=new{scenario,prior,used,paid,lostAt,stop,pendingSamples,answered,count,frameNo,log,name,reports};
 FileOf("signal",proof);
 Check((scenario=="evade"?lostAt<0:lostAt>=0)&&stop>0,"未依预期接敌 "+lostAt+" / "+stop);
 Check(grouped?count>0&&answered.All(x=>x.when>=stop-.05&&x.done):count==0,"应令人数或时序不符 "+count+" / "+pendingSamples+" / "+answered.Count);
 Check(team.Append(chief).All(x=>!(bool)Static("Concord","Occupied",x)),"收阵未归还同伴");
 return new{dir,scenario,prior,used,paid,lostAt,stop,pendingSamples,answered,count};
