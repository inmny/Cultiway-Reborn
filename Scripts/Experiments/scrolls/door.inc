   // 左下的同伴在门圈外一步，右门内还有一位返程者。狼也守在近门，敌我由原版阵营判定。
   int crossingMode=__MODE__;
   var mouth=center-Vector2.right*2;
   var otherSide=center+Vector2.right*4;
   var expectedArrival=map.GetTileSimple((int)otherSide.x,(int)otherSide.y);
   Check(expectedArrival!=null,"远门");
   var escort=b.GetExtend();
   if(!escort.HasCultisys<Xian>())escort.NewCultisys(Cultisyses.Xian);
   escort.GetCultisys<Xian>().level=2;
   escort.GetCultisys<Xian>().wakan=720;
   escort.SetPowerLevel(Cultisyses.Xian.PowerLevels[2]);
   var returningFriend=Human(GroundAt(4),1,"还乡客").Base;
   returningFriend.setKingdom(a.kingdom);
   var wolf=PartnerAt(-2,-1);
   wolf.setKingdom(map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild));
   var beforeStep=mouth+Vector2.up*1.37f;
   Stay(b,beforeStep);Stay(returningFriend,otherSide-Vector2.up*.51f);Stay(wolf,mouth-Vector2.up*.69f);
   Check(wolf.kingdom!=a.kingdom&&b.kingdom==a.kingdom,"两端阵营");
   a.addAggro(wolf);wolf.addAggro(a);
   Learn(escort,"v4.side_shade_step");
   var sidle=ResolveMove(escort,"v4.side_shade_step");
   var journey=new List<object>();
   var eventsSeen=new List<object>();
   var companions=new[]{b,returningFriend,wolf};
   var membersAtGate=companions.Select(h=>h.id).ToArray();
   var previousAt=companions.Select(h=>h.current_position).ToArray();
   var entrance=previousAt.Select(t=>new[]{t.x-center.x,t.y-center.y}).ToArray();
   bool ordered=false;
   double footAt=-1;
   void Encounter(double t){
     if(crossingMode==1&&!ordered&&t>.83){
        ordered=ActiveAbilityService.TryUse(escort,sidle,new ActiveAbilityTarget(null,mouth,attackKingdom:b.kingdom),
           ActiveAbilityUseOrigin.Script);
        Check(ordered,"未踏步 "+ActiveAbilityService.ResolveControlState(escort,sidle).BlockReason);
        footAt=t;
     }
     for(int j=0;j<companions.Length;j++){
         var there=companions[j].current_position;
         var startAt=previousAt[j];
         float gap=Vector2.Distance(there,startAt);
         if(gap<.0001f)continue;
         journey.Add(new{member=j,id=companions[j].id,t,gap,x=there.x-center.x,y=there.y-center.y});
         if(gap>3.1f)eventsSeen.Add(new{member=j,t,gap});
         previousAt[j]=there;
     }
   }
   Call(map.sim_object_zones,"recalc");
