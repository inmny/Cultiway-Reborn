        if(basis=="v4.shed_scale")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(a,Cultiway.Content.StatusEffects.Weaken,8,a);
        if(basis=="v4.scent_blood"||basis=="v4.dawn_call"||basis=="v4.blood_track")
          Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Concealed,8,b);
        if(basis=="v4.eat_sun"){
          person.GetCultisys<Yao>().yao_power=1;
          for(int h=0;h<13 && (WorldCalendar.Hour(map.getCurWorldTime())<4||WorldCalendar.Hour(map.getCurWorldTime())>7);h++)
            Step(WorldCalendar.DaySeconds/12);
        }
        if(basis=="v4.call_rain"){
          Ready(b,center+Vector2.right*40);
          b=Human(ground,2,"祈雨人").Base;b.setKingdom(a.kingdom);a.clearAttackTarget();
          Stay(b,origin+Vector2.right*1.18f);await RunFor(.3f);
          point=origin+Vector2.right*.76f;b.setHealth(b.getMaxHealth()/3);a.setHealth(a.getMaxHealth()/2);
        }
        if(basis=="v4.wild_pounce"||basis=="v4.stoop"||basis=="v4.butt"){
          point=origin+Vector2.right*3.8f;
          Stay(b,point+Vector2.right*.87f);
        }
        if(basis=="v4.rebound_scale"||basis=="v4.tusk_guard"||basis=="v4.scale_screen")
          {
          point=origin+Vector2.right*2.07f;
          if(basis!="v4.rebound_scale"){
             point=origin+Vector2.right*.73f+Vector2.up*2.15f;
             for(int x=-5;x<=0;x++)for(int y=1;y<=3;y++){
               var cell=GroundAt(x,y);if(cell.building!=null)cell.building.removeBuildingFinal();
               cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
             }
          }
        }
        if(basis=="v4.cloud_step"||basis=="v4.rainbow_pass"){
          for(int x=-4;x<=1;x++){
            var plot=GroundAt(x);if(plot.building!=null)plot.building.removeBuildingFinal();
            plot.setTileTypes(x==-2?TileLibrary.shallow_waters:TileLibrary.soil_low,x==-2?null:TopTileLibrary.grass_low,true);
          }
          point=center+Vector2.right;
        }
        if(basis=="v4.fox_charm"){
          var wolf=map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild);
          var hare=map.kingdoms_wild.get(AssetManager.actor_library.get("rabbit").kingdom_id_wild);
          if(wolf.isEnemy(hare)){a.setKingdom(wolf);b.setKingdom(hare);}
          else foreach(var wild in AssetManager.actor_library.list){
            if(string.IsNullOrEmpty(wild.kingdom_id_wild))continue;
            var nation=map.kingdoms_wild.get(wild.kingdom_id_wild);
            if(nation!=null&&a.kingdom.isEnemy(nation)){b.setKingdom(nation);break;}
          }
          point=origin+Vector2.right*3.41f;Stay(b,point);a.addAggro(b);
        }
