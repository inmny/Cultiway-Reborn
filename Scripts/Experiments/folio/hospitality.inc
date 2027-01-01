        var household=new List<Actor>();
        if(i==1||i==2&&basis!="v4.split_hive"){var guest=ResidentOf(person);Stay(guest,origin+new Vector2(1.12f,.81f));household.Add(guest);}
        if(basis=="v4.same_breath"||basis=="v4.moult"){var patient=ResidentOf(person);patient.setHealth(patient.getMaxHealth()/3);}
        if(basis=="v4.clear_tea"||basis=="v4.taste_venom")Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(basis=="v4.clear_tea"?b:a,Cultiway.Content.StatusEffects.Poison,10,a);
        if(basis=="v4.sweet_return"||basis=="v4.nourish")b.GetExtend().GetCultisys<Xian>().wakan=0;
        if(i==5&&(basis=="v4.drunk_step"||basis=="v4.drunk_fist"||basis=="v4.sober"||basis=="v4.hold_wine"))
           Check((int)Static("Crafting.TableArt","Portion",person,CultivateMethods.VintageWay,true,true)>0,"酒未开");
        if(basis=="v4.mend_robe"){a.clearAttackTarget();ToolOf(person).GetComponent<Cultiway.Content.Crafting.Heirloom>().Wear=6;Give(person,ItemShapes.Silk,"雪丝");}
        if(basis=="v4.sow_lot"){
          var root=ResidentOf(person);
          Ready(root,center-Vector2.right*37);NotesOf(person).Care=null;SeedOf(person);point=origin;
        }
        if(basis=="v4.graft"||basis=="v4.pollinate"){
          var artist=Human(ground,2,"种植人");
          Stay(artist.Base,origin+Vector2.right*2);
          for(int h=0;h<2;h++){
            if(h==0&&i==0)continue;
            var cell=h==1?GroundAt(0,0):GroundAt(-3,0);
            if(cell.building!=null)cell.building.removeBuildingFinal();
            Ready(artist.Base,new Vector2(cell.x+.5f,cell.y+.5f));
            cell.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
            var parts=new object[]{artist.Base,SeedOf(artist),cell,0L};
            Check((bool)Static("Crafting.PlantHarvest","SowAt",parts),"没有对株 "+h);
            map.units.checkContainer();
            var bloom=map.units.get((long)parts[3]);household.Add(bloom);
            if(i==0){
              NotesOf(person).Care.Child=bloom.id;
              ResidentOf(person).data.set("cw.strain",3);point=bloom.current_position;
            }
          }
          Ready(artist.Base,center-Vector2.right*41);
        }
        if(basis=="v4.split_hive"){
          var first=ResidentOf(person);
          household.Add(first);first.setNutrition(first.getMaxNutrition());
          a.clearAttackTarget();Ready(b,center+Vector2.right*42);
          var found=false;
          for(int h=0;h<16;h++){
            var mate=Wild("beetle",-2,1);mate.setNutrition(mate.getMaxNutrition());household.Add(mate);
            if((bool)Static("Pasture","Pair",first,mate)&&(bool)Static("Pasture","Parent",mate)){found=true;break;}
            Ready(mate,center+Vector2.right*40);
          }
          await RunFor(.22f);
          Check(found&&(bool)Static("Pasture","Parent",first),"无双亲 "+found+" "+first.canBreed());
          var book=NotesOf(person);
          Check((bool)Static("Farmstead","Pair",person,book,first,false),"未成对 "+book.Days+" "+book.Next+" "+first.isFighting()+" "+household.Last().isFighting());
          point=origin;
        }
        if(basis=="v4.share_tea"||basis=="v4.split_meal"||basis=="v4.feast"){
          a.clearAttackTarget();point=origin;
          for(int h=0;h<3;h++){
            var diner=Human(ground,2,"同席客");
            diner.Base.setKingdom(a.kingdom);diner.Base.addTrait(Cultiway.Content.ActorTraits.SharedTable.id);
            var mana=new BaseStats();mana[BaseStatses.MaxWakan.id]=1000;diner.GetOrAddComponent<PermanentStats>()=new PermanentStats{Stats=mana};
            diner.MarkCultiwayStatsDirty();diner.Base.setStatsDirty();diner.Base.updateStats();diner.Base.clearAttackTarget();diner.Base.setNutrition(20);diner.GetCultisys<Xian>().wakan=0;
            Stay(diner.Base,origin+new Vector2(1.89f,h-1));household.Add(diner.Base);
          }
        }
        if(basis=="v4.sprout_pulse"){
          var plot=GroundAt(2);if(plot.building!=null)plot.building.removeBuildingFinal();
          plot.setTileTypes(TileLibrary.soil_low,TopTileLibrary.field);
          var crop=map.buildings.addBuilding("wheat",plot,pCheckForBuild:false);crop.component_wheat.update(crop.asset.growth_time);map.buildings.checkContainer();point=center+Vector2.right*2;
        }
        if(basis=="v4.twin_gaze"||basis=="v4.scout"||basis=="v4.disperse_haze")
           Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Concealed,12,b);
