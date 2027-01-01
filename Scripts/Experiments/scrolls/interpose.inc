  // 同一试场保留三名对手。前两格仅中央一人出手，第三格三人按同一条来路错时起手。
  int comparison=__CELL__;
  bool turnsBack=__MIRROR__;
  string approach=__MAGE__>=0?"v4.mana_bullet":turnsBack?"v4.fireball":"v4.spirit_blade";
  var pathOfAttack=center+Vector2.right*(turnsBack?1.28f:3.41f);
  var shieldAt=origin+Vector2.right*__RANGE__f;
  point=(comparison&1)!=0?origin+Vector2.up*__RANGE__f:shieldAt;
  Ready(b,center+Vector2.right*35);
  a.addTrait("super_health");a.setStatsDirty();a.updateStats();a.setHealth(a.getMaxHealth());
  var line=new List<ActorExtend>();
  var marksmen=new List<ActiveAbilityHandle>();
  var theirLife=new List<int>();
  var parcels=new List<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>();
  var echoes=new List<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>();
  var threats=new List<object>();
  int shotIndex=0;
  var activity=new HashSet<string>();
  var reserves=new List<object>();
  // 只读实际持有的护身法器。受理、消耗、复原和承伤仍由本来的法器规则处理。
  var garb=person.GetItems().Where(o=>o.HasComponent<ArtifactAbilityRuntime>()).ToArray();
  float Store(){
     float stored=0;
     foreach(var obj in garb){
       if(obj.IsNull||!obj.TryGetComponent(out ArtifactAbilityRuntime runtime)||!runtime.attached) continue;
       foreach(var ability in runtime.abilities)
        foreach(var value in ability.values ?? Array.Empty<ArtifactAbilityValue>())
          if(value.key=="shield_current")stored+=value.number;
     }
     return stored;
  }
  float readyWard=Store();
  var woven=garb.Select(o=>o.Id).ToArray();
  for(int member=0;member<3;member++){
     var pupil=Human(GroundAt(4,member),__RAIDER__,"守岸人"+member);
     Grant(pupil,__MAGE__,__ALSO__);
     pupil.SetPowerLevel(Cultisyses.Xian.PowerLevels[__RAIDER__]);
     int magicRank=__MAGE__;
     if(magicRank>=0)pupil.UpgradePowerLevel(Cultisyses.Magic.PowerLevels[magicRank]);
     int sideGrade=__ALSO__;
     if(sideGrade>=0){
         Check(pupil.GetCultisys<Knight>().level==sideGrade,"未兼修指定骑士段位");
         pupil.UpgradePowerLevel(Cultisyses.Knight.PowerLevels[sideGrade]);
     }
     Focus(pupil);pupil.GetCultisys<Xian>().wakan=1200;
     if(magicRank>=0){
         pupil.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{3,3,3,3,3,3,3,3});
         pupil.GetCultisys<Magic>().spirit=pupil.Base.stats[BaseStatses.MaxSpirit.id];
         MagicSkill(pupil,approach);
     }else Learn(pupil,approach);
     var fighter=pupil.Base;
     fighter.setKingdom(map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild));
     Check(fighter.kingdom!=a.kingdom,"误入本门");
     fighter.addTrait("super_health");fighter.setStatsDirty();fighter.updateStats();
     if(magicRank>=0)fighter.setMana(fighter.getMaxMana());
     float expected=Mathf.Max(magicRank>=0?Cultisyses.Magic.PowerLevels[magicRank]:0,Cultisyses.Xian.PowerLevels[__RAIDER__],
         sideGrade>=0?Cultisyses.Knight.PowerLevels[sideGrade]:0);
     Check(pupil.GetCultisys<Xian>().CurrLevel==__RAIDER__&&Mathf.Approximately(pupil.GetPowerLevel(),expected),
         "来招境界不符 "+pupil.GetPowerLevel()+" / "+expected);
     line.Add(pupil);marksmen.Add(ResolveMove(pupil,approach));
     var startAt=pathOfAttack+Vector2.up*(member==0?0:member==1?1.44f:-1.44f);
     Stay(fighter,startAt);
     fighter.checkFlipAgainstTargetPosition(origin);
     theirLife.Add(fighter.getHealth());
     fighter.addAggro(a);a.addAggro(fighter);
  }
  a.checkFlipAgainstTargetPosition(pathOfAttack);
  Call(map.sim_object_zones,"recalc");
  int offered=comparison>=2?3:1;
  double planned=turnsBack?0:__SPEED__d;
  void Aim(double now){
    reserves.Add(new{at=now,armour=Store(),current=Energy(person,i),hp=a.getHealth(),x=a.current_position.x-origin.x,y=a.current_position.y-origin.y});
    foreach(var skill in Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>())
      if(Read(skill,"Caster")==a)activity.Add(skill.Definition);
    if(turnsBack)foreach(var wave in Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>()){
       if(wave.Definition==approach&&Read(wave,"Caster")==a&&!echoes.Contains(wave))echoes.Add(wave);
    }
    if(shotIndex>=offered||now<planned+shotIndex*.385)return;
    int next=shotIndex++;
    var ownerOfShot=line[next];var casterOfShot=ownerOfShot.Base;
    float Charge()=>__MAGE__>=0?casterOfShot.getMana():ownerOfShot.GetCultisys<Xian>().wakan;
    float reserve=Charge();
    bool accepted=ActiveAbilityService.TryUse(ownerOfShot,marksmen[next],
     new ActiveAbilityTarget(null,origin,attackKingdom:casterOfShot.kingdom),ActiveAbilityUseOrigin.Script);
    float due=reserve-Charge();
    threats.Add(new{source=casterOfShot.id,at=now,accepted,due});
    Check(accepted,"发招受阻 "+next+" "+approach+" "+reserve+" "+ActiveAbilityService.ResolveControlState(ownerOfShot,marksmen[next]).BlockReason);
    parcels.Add(Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().Single(q=>q.Definition==approach&&Read(q,"Caster")==casterOfShot));
  }
