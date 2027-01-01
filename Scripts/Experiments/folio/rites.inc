        var pet=Partner(person);
        if(pet!=null){
          Stay(pet,basis=="v4.corpse_burst"?aim-Vector2.right*.78f:origin+new Vector2(-.81f,.67f));
          if(basis=="v4.stitch_dead"||basis=="v4.life_gu")pet.setHealth(pet.getMaxHealth()/2);
          if(basis=="v4.corpse_burst")point=pet.current_position;
        }
        if(basis=="v4.soul_lamp")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Concealed,10,b);
        if(basis=="v4.spirit_gu"){
          var ext=b.GetExtend();if(!ext.HasCultisys<Xian>())ext.NewCultisys(Cultisyses.Xian);
          ext.GetCultisys<Xian>().wakan=20;
        }
