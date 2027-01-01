 // 环境、施术者与目标由脚本预置。每次走同一选招、支付和放行，不人工生成命中。
 const string key="__KEY__",basis="v4.__BASIS__";
 int slot=__SLOT__,tier=4;
 bool stream=key=="channel",frost=key=="frost",fire=key=="spark",guard=key=="guard",spring=key=="spring";
 bool toxin=basis=="v4.poison_pool",escort=key=="gear"||key=="rabbit"||key=="image";
 bool absent=slot==3&&frost||slot==1&&key=="image"||slot==2&&(key=="rabbit"||key=="gear");
 lens=key=="image"?10.95f:stream?9.98f:escort||fire?8.34f:7.55f;
 lookAt=center+Vector2.up*(key=="image"?2.96f:stream?2.43f:1.29f);
 origin=center+new Vector2(-3.22f,-1.31f);
 aim=center+Vector2.right*(toxin?.26f:3.05f);
 var point=stream?center:guard||spring?origin:aim;
 Lock(camera);
 // 借势围着目标找水，最近一岸之外还要再量够七格半。
 bool nearOnly=frost&&slot!=1;
 for(int x=-7;x<=(nearOnly?11:6);x++)for(int y=nearOnly?-8:-5;y<=(nearOnly?8:5);y++){
   var u=GroundAt(x,y);
   if(u.hasBuilding())u.building.removeBuildingFinal();
   if(u.isOnFire())u.stopFire();
   if(u.isFrozen())u.unfreeze(99);
   if((stream||frost)&&slot!=1&&slot!=3&&x>=-2&&x<1&&y<=4+(x==-1?1:0))
      u.setTileTypes(TileLibrary.shallow_waters,null,true);
   else u.setTileTypes(TileLibrary.soil_low,frost&&slot==2&&x==1?TopTileLibrary.wall_iron:TopTileLibrary.grass_low,true);
 }
 map.buildings.checkContainer();
 Actor carrier=null;
 __SETUP__
 var a=person.Base;
 var b=PartnerAt(3,0);
 if(key=="rabbit"){
    var pet=carrier.GetExtend();
    Ready(carrier,center-Vector2.right*38);
    if(!pet.HasCultisys<Yao>())Check(YaoAwakeningService.TryAwakenByRain(pet),"未得灵身");
    pet.GetCultisys<Yao>().BodyStability=100;
    carrier.setKingdom(a.kingdom);
    Check(carrier.isAlive()&&pet.HasComponent<YaoBody>(),"未成灵身");
 }
 var at=center+new Vector2(-1.29f,2.39f);
 if(carrier!=null)Stay(carrier,slot==2?center+new Vector2(2.55f,4.98f):at);
 Stay(a,origin);Stay(b,aim);
 a.checkFlipAgainstTargetPosition(aim);
 if(carrier!=null)carrier.checkFlipAgainstTargetPosition(aim);
 a.addAggro(b);b.addAggro(a);
 if(fire)foreach(var cell in new[]{(-2,0),(0,3),(1,-2),(-1,2),(1,0)})GroundAt(cell.Item1,cell.Item2).startFire(pForce:true);
 string Draft(string art,string word=null,string next=null,Kinetic when=Kinetic.StatusApplied,bool many=false,int timing=0){
   Learn(person,art);
   if(word==null&&next==null&&!many)return art;
   var terms=new List<string>();if(word!=null)terms.Add(word);
   var spec=Newtonsoft.Json.Linq.JObject.FromObject(new{Rules=3,Basis=art,Affixes=terms});
   if(many)spec["Cadence"]=Newtonsoft.Json.Linq.JObject.FromObject(new{Layout=3,Extent=4,Duration=2040,Interval=510,Together=false});
   if(next!=null){spec["On"]=(int)when;spec["Follow"]=next;spec["AutoFollow"]=true;}
   if(timing>0)spec["Imprint"]=timing;
   string learned=ComposeArt(spec);
   Learn(person,learned);
   return learned;
 }
 string Company(string name,string word,string[] companions,int relation,int wave){
    Learn(person,name);
    foreach(var extra in companions)Learn(person,extra);
    Learn(person,"v4.fire_pillar");
    var created=ComposeArt(new{
        Rules=3,Basis=name,Companions=companions,Affixes=new[]{word},
        Swarm=new{From=1,To=0,Beat=105,Window=860,Bond=relation,Returns=1,Wave=wave,Spacing=145,Shift=340,Extent=13,Distribute=false},
        Stages=new[]{new{On=32,Spell="v4.fire_pillar",Limit=2}}
    });
    Learn(person,created);
    return created;
 }
 string id=stream?Draft(basis,"conduct_through_water",Draft("v4.ice_lance","borrow_release_deep",many:true),Kinetic.WaterReached):
    spring?Draft(basis,next:Draft("v4.water_orb","imprint_release",many:true),when:Kinetic.Healed):
    guard?Draft(basis,next:Draft("v4.fireball","imprint_release"),timing:3):
    toxin?Draft(basis,next:Draft("v4.fire_pillar","imprint_release",many:key=="incense"),timing:key=="ashes"?5:key=="smoke"?4:0):
    key=="rabbit"?Company(basis,"companion_release",new[]{"v4.wind_cut","v4.ice_lance"},2,2):
    escort?Company(basis,key=="image"?"dharma_release":"device_release",new[]{"v4.ice_lance"},1,4):
    key=="sword"?Draft(basis,slot==0?"artifact_release":null,many:true, next:null):
    Draft(basis,fire?"borrow_release_master":"borrow_release_deep",many:true);
 await Frames(3);
 a.data.stamina=100;person.GetCultisys<Xian>().wakan=5000;
 if(key=="image"&&slot==0){
   a.setAttackTarget(b);
   var form=new CoreFormationSnapshot{
      version=CoreFormationSnapshot.CurrentVersion,signature="scrolls.soul",
      realm=CoreFormationRealm.Yuanshen,canonical_name="鹤影承灯",finalized=true,strength=4f,refinement=5,
      composition=ElementComposition.Static.Earth,stats=Array.Empty<CoreFormationStatValue>(),
      semantics=Array.Empty<Cultiway.Core.Semantics.SemanticContribution>(),
      atoms=new[]{new CoreFormationAtomState{atom_id=Cultiway.Content.CoreFormationAtoms.ManifestPrimalBody.id,weight=1f,awakening_stage=0}}
   };
   person.GetOrAddComponent<Yuanshen>().formation=form;
   person.GetOrAddComponent<Yuanshen>().stage=8;
   person.MarkCultiwayStatsDirty();a.setStatsDirty();a.updateStats();
   var statue=new ActiveAbilityHandle("content.yuanshen_advanced",person.E,"dharma");
   Check(ActiveAbilityService.TryUse(person,statue,new ActiveAbilityTarget(null,origin+new Vector2(2,2.4f)),ActiveAbilityUseOrigin.Script),"战斗法相未立");
 }
 if(spring&&slot==0)a.setHealth(a.getMaxHealth()/2);
 Check(Learned(person).Contains(id),"未授 "+id);
 var handle=ResolveMove(person,id);
 var target=new ActiveAbilityTarget(guard?a:null,point,attackKingdom:a.kingdom);
 float initial=person.GetCultisys<Xian>().wakan;
 int before=b.getHealth(),life=a.getHealth(),first=frameNo;
 bool possible=ActiveAbilityService.CanUse(person,handle,target);
 bool use=ActiveAbilityService.TryUse(person,handle,target,ActiveAbilityUseOrigin.Script);
 double began=map.getCurWorldTime(),shift=-1;
 float paid=initial-person.GetCultisys<Xian>().wakan;
 var spell=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().FirstOrDefault(c=>c.Definition==id&&Read(c,"Caster")==a);
 Check(!use||spell!=null,"未取得实际施法 "+id);
 var initially=carrier==null?Vector2.zero:carrier.current_position-center;
 bool sealedOff=false;
 int tickLimit=0;
 Config.paused=false;
 while((map.getCurWorldTime()-began<(toxin?4.76d:4.66d)||spell!=null&&!spell.Finished)&&++tickLimit<=440){
   await Game.NextFrame();
   double elapsed=map.getCurWorldTime()-began;
   if(elapsed>=(frameNo-first)*.05)Collect();
   if(shift>=0)continue;
   if(fire&&slot>0&&elapsed>1.28){
      for(int dx=-11;dx<=11;dx++)for(int dy=-9;dy<=9;dy++)GroundAt(dx,dy).stopFire();
      if(slot==2)GroundAt(4,4).startFire(pForce:true);
      shift=elapsed;
   }
   if(guard&&slot==0&&elapsed>.48&&spell.Facts.Any(e=>e.Phase.Contains("StatusApplied"))){
      var iron=ElementComposition.Static.Iron;
      person.GetHit(10f,ref iron,b,AttackType.Other,ignore_damage_reduction:true,attacker_power_level_override:person.GetPowerLevel());
      shift=elapsed;
   }
   if(carrier!=null&&slot==1&&elapsed>.45&&spell!=null&&spell.Facts.Any(m=>m.Phase.Contains("Released")&&m.Height>.1)){
      var block=Cultiway.Content.StatusEffects.Silence;
      CombatMark.ApplyConfirmedStatus(carrier,block,3.7f,b,Math.Max(person.GetPowerLevel(),carrier.GetExtend().GetPowerLevel()));
      sealedOff=CombatMark.HasStatus(carrier,block);
      shift=elapsed;
   }
   if(toxin&&slot==(key=="ashes"?0:1)&&elapsed>1.27&&CombatMark.TryGetStatus(b,Cultiway.Content.StatusEffects.Poison,a,out var state))
      if(CombatMark.CleanseNegativeStatuses(b)>0)shift=elapsed;
 }
 Config.paused=true;
 var marks=spell?.Facts.Select(m=>new{t=Math.Round(m.WorldTime-began,4),action=m.Phase,target=m.Target,hp=m.HealthLost,
    x=m.Point.x-center.x,y=m.Point.y-center.y,z=m.Height}).ToArray();
 var end=carrier==null?Vector2.zero:carrier.current_position-center;
 var row=new{key,slot,basis,id,title="__TITLE__",tier,start=first,frameNo,elapsed=map.getCurWorldTime()-began,camera=lens,rise=lookAt.y-center.y,
     setup=new[]{origin.x-center.x,origin.y-center.y,aim.x-center.x,aim.y-center.y,point.x-center.x,point.y-center.y},
     mount=carrier?.id??0,station=new[]{initially.x,initially.y,end.x,end.y},paid,net=initial-person.GetCultisys<Xian>().wakan,shift,
     sealedOff,possible,use,gain=a.getHealth()-life,loss=before-b.getHealth(),refused=absent&&!use,ended=spell==null||spell.Finished,
     marks=(object)marks??new object[0]};
 FileOf("proof",new[]{row});
 Check(row.ended&&use!=absent&&possible==use,"受理 "+use+" 预检 "+possible+" 是否该拒绝 "+absent);
 if(!use)Check(Mathf.Abs(paid)<.01f&&marks==null,"未放行仍收钱");
 return new{dir,key,slot,possible,use,events=marks?.Length,shift,sealedOff,row.gain,row.loss,row.net};
}finally{Config.paused=true;Time.captureFramerate=rate;if(capture)ReleaseView();}
}catch(Exception ex){return new{dir,error=ex.ToString()};}
