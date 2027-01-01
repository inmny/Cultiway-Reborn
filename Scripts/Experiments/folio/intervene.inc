        Actor visitor=null;
        if(i==5){
          var body=Doll(person);
          Check(body!=null,"傀身未现");
          Stay(body,origin+new Vector2(.83f,1.21f));
          if(basis=="v4.puppet_swap")point=body.current_position;
          if(basis=="v4.burst_doll"){Stay(body,aim+Vector2.left*.52f);point=body.current_position;}
        }
        if((i==1 && !help) || basis=="v4.herbal_fog"){
          visitor=Human(ground,1,"门人").Base;
          visitor.setKingdom(a.kingdom);Stay(visitor,basis=="v4.diagnose"?origin+Vector2.up*2:aim+Vector2.up*.85f);
          visitor.setHealth(visitor.getMaxHealth()/3);
        }
        if(basis=="v4.set_bone")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Slow,12,a);
        if(basis=="v4.expel_poison")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Poison,12,a);
        if(basis=="v4.lend_qi")b.GetExtend().GetCultisys<Xian>().wakan=0;
        if(basis=="v4.close_pulse"){
          var victim=b.GetExtend();if(!victim.HasCultisys<Xian>())victim.NewCultisys(Cultisyses.Xian);
          victim.GetCultisys<Xian>().wakan=60;
        }
        if(basis=="v4.melt_pill")a.setHealth(a.getMaxHealth()/3);
        if(basis=="v4.warm_kiln"||basis=="v4.draw_paper"||basis=="v4.mend_relic"||basis=="v4.sew_doll"||basis=="v4.diagnose"||basis=="v4.quench_steel"||basis=="v4.set_flag"){
          a.clearAttackTarget();point=origin;
          if(basis=="v4.warm_kiln"){
            foreach(var pill in person.GetItems().Where(s=>s.HasComponent<Elixir>()).ToArray())person.ExtractSpecialItem(pill);
            Drug(person);Check(Perform(person),"候火");NotesOf(person).Days+=120;
          }
          if(basis=="v4.draw_paper"){
            foreach(var spare in person.GetItems().Where(s=>s.HasComponent<Talisman>()&&!s.HasComponent<Cultiway.Content.Crafting.Heirloom>()).ToArray())person.ExtractSpecialItem(spare);
          }
          if(basis=="v4.mend_relic"||basis=="v4.sew_doll"){
            var tool=ToolOf(person);tool.GetComponent<Cultiway.Content.Crafting.Heirloom>().Wear=6;
            if(basis=="v4.sew_doll")Static("Crafting.InscribedDevices","Recall",tool);
            Ore(person);
          }
          if(basis=="v4.set_flag")Static("Crafting.InscribedDevices","Recall",ToolOf(person));
        }
        if(basis=="v4.move_array"){Stay(a,origin+Vector2.up*2.4f);point=origin;}
        if(basis=="v4.paper_army"){
          var skill=ResolveMove(person,"v4.fireball").Source;
          for(int j=0;j<8;j++)Static("Behaviours.BehCraftTalisman","Engrave",a,skill);
        }
