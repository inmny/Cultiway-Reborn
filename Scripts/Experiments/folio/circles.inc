        Actor guest=null;
        if(basis=="v4.cleanse"||basis=="v4.wake")
          Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Weaken,8,b);
        if(basis=="v4.hunting_wisp"||basis=="v4.ether_probe")
          Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Concealed,9,b);
        if(basis=="v4.arc_chain"){guest=PartnerAt(3,1);Stay(guest,aim+Vector2.up*1.56f+Vector2.right*1.21f);a.addAggro(guest);}
        if(basis=="v4.mind_join"){
          Ready(b,center+Vector2.right*40);
          var friend=Adept(0,4);b=friend.Base;b.setKingdom(a.kingdom);Stay(b,aim);
          point=origin+Vector2.right*4.5f;Stay(b,point);await RunFor(.45f);b.setMana(1,false);
        }
        if(basis=="v4.straight_ray"){
          var town=b.kingdom;Ready(b,center+Vector2.right*40);
          b=Human(GroundAt(1),0,"试光").Base;b.addTrait("giant");b.addTrait("super_health");b.setStatsDirty();b.updateStats();
          point=origin+Vector2.right*3.78f;b.setKingdom(town);Stay(b,point);a.addAggro(b);
        }
        if(basis=="v4.mana_snare"){
          var nation=b.kingdom;Ready(b,center+Vector2.right*40);
          var other=Adept(1,2);b=other.Base;b.setKingdom(nation);Stay(b,aim);
          await RunFor(.32f);b.setMana(b.getMaxMana());a.addAggro(b);
        }
        if(basis=="v4.hail_ward"||basis=="v4.threshold"||basis=="v4.counterspell"||basis=="v4.bone_cage"){
          point=origin+Vector2.right*.73f+Vector2.up*2.15f;
          for(int x=-5;x<=0;x++)for(int y=1;y<=3;y++){
              var cell=GroundAt(x,y);if(cell.building!=null)cell.building.removeBuildingFinal();
              cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
          }
        }
        if(basis=="v4.pact"||basis=="v4.banish"||basis=="v4.mend_spirit"||basis=="v4.direct_dead"){
          string prepare=i==3?"v4.conjure":"v4.raise_bones";
          Learn(person,prepare);
          var pact=ResolveMove(person,prepare);
          bool raised=ActiveAbilityService.TryUse(person,pact,new ActiveAbilityTarget(null,origin+Vector2.right*2.48f,attackKingdom:a.kingdom),ActiveAbilityUseOrigin.Script);
          await RunFor(2.03f);
          var soul=Flying().Cast<object>().FirstOrDefault(x=>x.GetType().Name=="SummonedSpirit"&&Read(x,"Source")==a);
          Check(raised&&soul!=null,"未能唤灵 "+basis);
          guest=map.units.get((long)Read(soul,"ActorId"));
          if(basis=="v4.mend_spirit")guest.setHealth(guest.getMaxHealth()/3);
        }
        if(basis=="v4.transcribe"){
          var mage=Adept(0,9);guest=mage.Base;guest.setKingdom(b.kingdom);
          guest.addAggro(a);a.addAggro(guest);Ready(b,center+Vector2.right*39);Stay(guest,aim);
          Learn(mage,"v4.ember_arrow");
          var move=ResolveMove(mage,"v4.ember_arrow");
          Check(ActiveAbilityService.TryUse(mage,move,new ActiveAbilityTarget(null,origin,attackKingdom:guest.kingdom),ActiveAbilityUseOrigin.Script),"示范未出");
          await RunFor(2.41f);
          Check(Static(V4+"ImmortalArts","Pattern",a)!=null,"未留下课业 "+a.getMana()+" "+a.getHealth()+" "+guest.getMana());
        }
        if(basis=="v4.grave_tithe")a.setHealth(a.getMaxHealth()/3);
        if(basis=="v4.dream_charm"||basis=="v4.turn_stone"){
          point=origin+Vector2.right*3.6f;
          Stay(b,point);a.addAggro(b);
        }
        if(basis=="v4.translocate")point=origin+Vector2.right*7.45f;
        if(help)await RunFor(.23f);
