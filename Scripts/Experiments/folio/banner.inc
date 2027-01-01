        var lineMates=new List<Actor>();
        if(i>=7){
          var knight=Adept(5,tier);
          knight.Base.setKingdom(a.kingdom);knight.Base.makeWait(35);
          Stay(knight.Base,origin-Vector2.right*1.49f+Vector2.up*1.41f);
          lineMates.Add(knight.Base);
          await RunFor(.3f);
          if(help){Issue(b,"sword_iron");Stay(b,aim);}
          Static("KnightCombat.KnightLessons","Train",person);
        }
        if(basis=="v4.blood_dash"||basis=="v4.mass_charge"){
          point=origin+Vector2.right*3.48f;Stay(b,point+Vector2.right*.82f);
        }
        if(basis=="v4.steady_breath")
          Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(a,Cultiway.Content.StatusEffects.Weaken,12,a);
        if(basis=="v4.vigor_wing"){
          person.GetCultisys<Knight>().breath.Exercises=3;
          point=origin+Vector2.right*4.85f;
        }
        if(basis=="v4.bow_screen")
          for(int x=-5;x<=0;x++)for(int y=1;y<=3;y++){
            var cell=GroundAt(x,y);if(cell.building!=null)cell.building.removeBuildingFinal();
            cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
          }
