        if(basis=="v4.spirit_erode"){
          var victim=b.GetExtend();
          if(!victim.HasCultisys<Xian>())victim.NewCultisys(Cultisyses.Xian);
          victim.GetCultisys<Xian>().wakan=65;Stay(b,point);
        }
        if(basis=="v4.sense"||basis=="v4.reveal_gleam"){
          Stay(b,point);Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Concealed,12,b);
        }
        if(basis=="v4.fetch"){
           Ready(b,center+Vector2.right*46);
           b=Human(GroundAt(2),2,"行脚人").Base;b.setKingdom(a.kingdom);
           Stay(b,aim);a.clearAttackTarget();Give(person,ItemShapes.Stone,"还玉");
        }
        if(basis=="v4.dawn_chime"){
          Stay(b,point);
          Static("Combat.BasicSpells.DuskLullCast","TrySleep",b);
        }
