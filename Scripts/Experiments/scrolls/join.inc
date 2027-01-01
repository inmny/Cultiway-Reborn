 // 合参前先授两门原术，撤走一门时只会保留自己的出招。预置的是已学、成长与依托。
 string key="__KEY__";string exercise="__MODE__";
 bool striding=(key=="walking_post"&&(exercise=="cast"||exercise=="without"||exercise=="save"))||exercise=="march"||exercise=="unmounted"||exercise=="trail";
 bool withdrawn=exercise=="unmounted"||exercise=="without"||exercise=="alone",persist=exercise=="trail"||exercise=="save"||exercise=="carry";
 var links=(IDictionary)T(V4+"HeavenScrolls").GetField("Links",F).GetValue(null);
 var blueprint=links[key];var stage=((Array)Read(blueprint,"Stages")).GetValue(0);
 string basis=(string)Read(blueprint,"Basis"),aid=(string)Read(stage,"Spell");
 string route=Read(stage,"Use").ToString();
 string id=(string)Call(blueprint,"Identity");
 var definition=members[basis];
 string title=Read(definition,"Label").ToString();
 int tier=4;
 void Keep(ActorExtend p,CultibookAsset head,CultibookAsset side){
  if(p.GetMainCultibook()!=head)ReadBook(p,head);
  p.Master(side,92);Focus(p);
  Check(SetAides(p,side),"辅修未就 "+side.Name);
  Way("SetPace",p,WayPace.Alternate);
  for(int j=0;j<20;j++){
    var lesson=j%2==0?head:side;
    Way("Practised",p,Cultisyses.Xian,1f,lesson.GetCultivateMethod(),lesson);
  }
  Check(Way("Practising",p,side.CultivateMethodId)!=null,"旁修未认 "+side.Name);
 }
 void EquipBlade(Actor unit){
  if(unit.hasWeapon())unit.equipment.weapon.takeAwayItem();
  unit.equipment.setItem(map.items.generateItem(AssetManager.items.get("sword_iron"),pTries:0,pActor:unit),unit);
  unit.setStatsDirty();unit.updateStats();
 }
 Actor friend=null,carrier=null;
 bool close=key=="vigor_blade"||key=="spirit_body";
 bool bench=key=="running_script"||key=="grave_bloom";
 bool guard=key=="ice_mirror",stride=basis=="v4.wind_step";
 origin=center+Vector2.left*(bench?.53f:close?.95f:3.11f);
 aim=center+Vector2.right*(close?.6f:2.26f);
 lookAt=center+Vector2.up*(close?.78f:1.09f);
 lens=bench?3.6f:close?4.97f:7.29f;
 if(key=="blade_chorus"||key=="echo_song"){lens=10.1f;lookAt=center+Vector2.up*1.28f;}
 if(key=="aether_house"||key=="walking_post"){lens=11.7f;lookAt=center+Vector2.up*3.15f;}
 Lock(camera);
 var point=aim;
 __SETUP__
 var b=guard?Human(GroundAt(3),3,"问剑").Base:PartnerAt(2,0);
 if(guard)b.setKingdom(map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild));
 if(stride)aim+=Vector2.right*.56f;
 if(key=="walking_post")aim=point+Vector2.right*(striding?32f:.5f);
 if(bench)aim+=Vector2.right*19;
 if(key=="aether_house")aim+=Vector2.left*.43f;
 if(!bench&&!striding){a.addAggro(b);b.addAggro(a);}
 Stay(a,origin);Stay(b,aim);
 if(bench||striding)a.clearAttackTarget();
 float WaitingFor(Actor unit){
    var state=typeof(ActorExtend).Assembly.GetType("Cultiway.Core.Combat.Tactical.CombatWorldService",true);
    var states=(IDictionary)state.GetField("ActorStates",F).GetValue(null);
    return states.Contains(unit.id)?(float)((double)Read(states[unit.id],"MovementPausedUntil")-map.getCurWorldTime()):-1f;
 }
 await Frames(3);
 a.data.stamina=100;person.GetCultisys<Xian>().wakan=5000;
 if(friend!=null)friend.setHealth(Math.Max(1,friend.getMaxHealth()/4));
 // 预置修行时收到的领悟先结清，不能让旧的入门机会占用试招的第一拍。
 for(int entry=0;entry<64&&person.E.TryGetComponent(out Cultiway.Content.Skills.SkillStudyState pendingLesson)&&pendingLesson.Pending;entry++)
    Static("Skills.SkillStudy","ProcessCreation");
 Learn(person,basis);Learn(person,aid);
 var known=Learned(person);
 Check(known.Contains(aid)&&known.Contains(basis),"两术未齐 "+string.Join("/",known));
 // 找到每六次机会里实际能选到合参的那次抽签，之后不再干预法术、接触与消耗。
 string learned=null;
 for(int attempt=0;attempt<160 && !Learned(person).Contains(id);attempt++){
   var eligible=(HashSet<string>)Static(V4+"LearnedSpellV4Abilities","KnownRecipes",person,(bool?)false);
   var coin=new System.Random(attempt);if(eligible.Count>=4 && coin.Next(12)==0||coin.Next(6)!=0)continue;
   learned=(string)Static(V4+"HeavenScrolls","Study",person,eligible,new System.Random(attempt));
   if(learned!=id)break;
 }
 Check(Learned(person).Contains(id),"合参未授 "+key+" "+learned+" "+string.Join("/",known));
 if(withdrawn&&route!="Follow"){
   Cultiway.Core.Skills.SkillOwnershipService.Forget(person,ResolveMove(person,aid).Source);
   Check(!Learned(person).Contains(aid),"撤术未生效");
 }
 if(withdrawn&&route=="Follow")id=basis;
 if(persist){
    long me=a.id,them=b.id,shell=carrier?.id??0,fellow=friend?.id??0;
    var save=await Save();await Load(save);
    a=map.units.get(me);b=map.units.get(them);person=a.GetExtend();
    Check(Learned(person).Contains(id)&&Learned(person).Contains(aid)&&Learned(person).Contains(basis),"读档未保留两篇");
    if(shell>0)carrier=map.units.get(shell); if(fellow>0)friend=map.units.get(fellow);
    Stay(a,origin);Stay(b,aim);
    if(!bench&&!striding){a.addAggro(b);b.addAggro(a);}
 }
 bool knowsAtStart=Learned(person).Contains(aid);
 var resumed=-1d;
 var handle=ResolveMove(person,id);
 var priorHealth=b.getHealth();var priorFriend=friend?.getHealth()??0;
 float vigor=person.HasCultisys<Knight>()?person.GetCultisys<Knight>().vigor:0;
 float yao=person.HasCultisys<Yao>()?person.GetCultisys<Yao>().yao_power:0;
 float mana=a.getMana();float energy=person.GetCultisys<Xian>().wakan;
 var lotBefore=Balance(person).Lot.Count;
 var itemBefore=person.GetItems().Count(it=>it.HasComponent<Talisman>());
 double essence=Balance(person).Essence;
 int firstFrame=frameNo;
 bool ok=ActiveAbilityService.TryUse(person,handle,
     new ActiveAbilityTarget(Read(definition,"TargetMode").ToString()=="Object"?b:null,point,attackKingdom:a.kingdom),ActiveAbilityUseOrigin.Script);
 var spell=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().FirstOrDefault(x=>x.Definition==id&&Read(x,"Caster")==a);
 Check(ok&&spell!=null,"未放行 "+key+" "+ActiveAbilityService.ResolveControlState(person,handle).BlockReason+" "+Read(definition,"TargetMode")+" "+a.current_position+" "+point);
 if(guard){
   Learn(b.GetExtend(),"v4.spirit_blade");
   var enemy=ResolveMove(b.GetExtend(),"v4.spirit_blade");
   Check(ActiveAbilityService.TryUse(b.GetExtend(),enemy,new ActiveAbilityTarget(null,origin),ActiveAbilityUseOrigin.Script),"无人试剑");
 }
 double began=map.getCurWorldTime();
 var seen=new List<object>();var steps=new List<object>();
 int limit=0,firstCount=-1;long moves=0;
 float swell=0;string likeness=null;
 bool shifted=false,arrivedAtMark=false;
 float maxTravel=0;int moving=0;float speed=-1;
 Vector2 from=carrier?.current_position??Vector2.zero;
 var use=new List<object>();
 object CoreProbe(string klass,string method,object param)=>
   typeof(ActorExtend).Assembly.GetType("Cultiway.Core."+klass,true).GetMethod(method,F).Invoke(null,new[]{param});
 var called=new Action<string,Cultiway.Core.Skills.Spells.SpellEventKind>((name,ev)=>use.Add(new{name,ev=ev.ToString(),t=map.getCurWorldTime()-began}));
 Put(spell,"OnFollowRelease",called);
 Config.paused=false;
 while((map.getCurWorldTime()-began<2.35 || !spell.Finished) && ++limit<=440){
   await Game.NextFrame();
   if(capture && map.getCurWorldTime()-began>=(frameNo-firstFrame)*.05)Collect();
   if(withdrawn&&route!="Follow"&&resumed<0&&Learned(person).Contains(aid))resumed=map.getCurWorldTime()-began;
   var part=((IEnumerable)Read(Read(spell,"runner"),"Parts")).Cast<object>().FirstOrDefault();
   var state=Call(spell,"ReadPulse",0);
   if(shifted){
     // 路线对照只指定到达目的地后停步，防止机关到场后另择任务。中途的寻路、推力和跟随仍由游戏结算。
     if(striding&&!arrivedAtMark&&Vector2.Distance(carrier.current_position,center+new Vector2(3,1))<.021f){
        arrivedAtMark=true;
        carrier.cancelAllBeh();carrier.stopMovement();carrier.makeWait(12f);
     }
     if(carrier.is_moving)moving++;
     speed=carrier.stats["speed"];
     if(limit%3==0)steps.Add(new{t=map.getCurWorldTime()-began,x=carrier.current_position.x-center.x,y=carrier.current_position.y-center.y,
        moving=carrier.is_moving,locked=carrier.isImmovable(),idle=carrier.isAiFrozen(),timer=Read(carrier,"timer_action"),
        ended=Read(carrier,"_update_done"),height=carrier.position_height,delta=Read(carrier,"_current_combined_movement_speed"),
        where=carrier.next_step_position.ToString(),target=carrier.tile_target?.posV3.ToString(),destination=Read(carrier,"_next_step_tile")?.ToString(),
        frozen=CoreProbe("Combat.Tactical.CombatWorldService","ShouldPauseMovement",carrier),
        disabled=CoreProbe("Combat.CombatControl","BlocksMovement",carrier),controller=CoreProbe("Visuals.ActorActions.ActorActionControl","StopsMovement",carrier.id),
        who=carrier.id,owner=a.id,king=carrier.kingdom?.id,ally=a.kingdom?.id,enemy=b.kingdom?.id, stunned=carrier.is_unconscious,
        recover=carrier.attack_timer,focus=carrier.attack_target?.getID(),pause=WaitingFor(carrier),
        noWalk=Read(carrier,"is_immovable"),force=Read(carrier,"under_forces"),job=carrier.ai.task?.id});
     maxTravel=Math.Max(maxTravel,Vector2.Distance(from,carrier.current_position));
   }
   if(part!=null)swell=Mathf.Max(swell,(float)Read(part,"StoredArea"));
   if(state!=null){
      if(firstCount<0&&(int)Read(state,"Count")>0)firstCount=(int)Read(state,"Count");
      if(Read(state,"Likeness") is ActorAsset model)likeness=model.id;
      if((long)Read(state,"Carrier")>0 && part!=null){
         var at=(Vector3)Read(Read(part,"Frame"),"Position");
         if(shifted && (carrier.current_position-(Vector2)at).magnitude<.1f)moves++;
         seen.Add(new{t=map.getCurWorldTime()-began,x=at.x-center.x,y=at.y-center.y});
      }
   }
   if(!shifted&&carrier!=null&&map.getCurWorldTime()-began>=1.47){
     // 给两幅画中同一只机关下达同一段移位。阵心由在场机关本身决定。
     carrier.cancelAllBeh();carrier.stopMovement();carrier.clearWait();
     var tile=GroundAt(3,1);
     Check(tile.Type.ground&&!tile.Type.block&&!tile.hasBuilding(),"机关前路有阻");
     from=carrier.current_position;
     if(exercise=="gust"||exercise=="alone"||exercise=="carry")
        carrier.addForce(4.92f,2.24f,.85f,false,true);
     else carrier.goTo(tile);
     shifted=true;
   }
 }
 Config.paused=true;
 var marks=spell.Facts.Select(x=>new{t=Math.Round(x.WorldTime-began,3),action=x.Phase,hp=x.HealthLost,target=x.Target,amount=x.Strength,x=x.Point.x-center.x,y=x.Point.y-center.y}).ToArray();
 float thunder(){
   float sum=0;
   foreach(var gear in person.GetItems())if(gear.TryGetComponent(out ArtifactStorageState cell))
     sum+=ArtifactStorageOperations.GetAmount(cell,"thunder");
   return sum;
 }
 float charge=thunder();
 var row=new{basis,knowsAtStart,resumed,aid,id,key,route,exercise,learned,tier,title=Heading(id),start=firstFrame,frameNo,camera=lens,
   rise=lookAt.y-center.y,maxTravel,moving,speed,arrivedAtMark,steps,marks,seen,firstCount,moves,swell,likeness,use,charge,
   net=energy-person.GetCultisys<Xian>().wakan,loss=priorHealth-b.getHealth(),
   gain=(friend?.getHealth()??0)-priorFriend,elapsed=map.getCurWorldTime()-began,ended=spell.Finished,
   blood=essence-Balance(person).Essence,raw=Balance(person).Raw,remains=lotBefore-Balance(person).Lot.Count,
   paper=person.GetItems().Count(it=>it.HasComponent<Talisman>())-itemBefore,
   mana=mana-a.getMana(),yao=yao-(person.HasCultisys<Yao>()?person.GetCultisys<Yao>().yao_power:0),
   vigor=vigor-(person.HasCultisys<Knight>()?person.GetCultisys<Knight>().vigor:0)};
 FileOf("proof",new[]{row});
 Check(spell.Finished && marks.Any(m=>m.action.Contains("Released")),"未出手或未收势");
 if(withdrawn && route!="Follow")Check(!knowsAtStart&&resumed<0,"辅术自行重学 "+resumed);
 if(route!="Borrow")Check(withdrawn?use.Count==0:use.Count>0,"后招数量 "+use.Count);
 if(key=="grave_bloom")Check(row.remains==(withdrawn?0:1),"遗骸去向 "+row.remains);
 if(key=="running_script")Check(row.paper==(withdrawn?0:1),"符纸去向 "+row.paper);
 if(key=="bolt_forging")Check(charge==(withdrawn?0:6),"余电变化 "+charge);
 if(striding)Check(arrivedAtMark,"未能行至预设阵眼");
 if(carrier!=null)Check(maxTravel>.76f && (withdrawn?moves==0:moves>0),"携阵行走不符 "+maxTravel+" / "+moves+" / "+speed+" / "+moving);
 return new{dir,key,exercise,knowsAtStart,resumed,maxTravel,charge,firstCount,moves,likeness,swell,row.net,row.yao,row.mana,row.vigor,row.paper,row.remains,row.gain,row.raw,row.blood,row.loss,use=use.Count};
}finally{Config.paused=true;Time.captureFramerate=rate;if(capture)ReleaseView();}
}catch(Exception ex){return new{dir,error=ex.ToString()};}
