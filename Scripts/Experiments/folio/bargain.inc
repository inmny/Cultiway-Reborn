        ActorExtend guest=null;
        if(Read(definition,"Role").ToString()=="Support"&&!help){
          a.clearAttackTarget();Ready(b,center+Vector2.right*45);
          point=origin;
        }
        if(basis=="v4.chart_star"||basis=="v4.paper_crane"||basis=="v4.clear_pass")
          Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Concealed,8,b);
        if(basis=="v4.marrow"||i==5&&slot=="tier"){
          if(!b.GetExtend().HasCultisys<Xian>())b.GetExtend().NewCultisys(Cultisyses.Xian);b.GetExtend().GetCultisys<Xian>().wakan=62;
        }
        if(basis=="v4.lamp_vow"||basis=="v4.change_lot"||basis=="v4.move_breath"||basis=="v4.starlit"||basis=="v4.shift_star"){
          Check(Perform(person),"无法预卜");DaysOfWork(person);
          var sign=Omen(person);
          if(basis=="v4.move_breath"||basis=="v4.starlit"||basis=="v4.shift_star")Step(3.01*WorldCalendar.DaySeconds);
          if(basis=="v4.shift_star"){
            Check(Perform(person),"未复验");DaysOfWork(person);
            Check(Omen(person).Shelter>0,"天时已改");
            guest=Human(ground,2,"同道");
            guest.Base.setKingdom(a.kingdom);EquipSchool(guest,i);guest.Base.addTrait(Cultiway.Content.ActorTraits.ReadSigns.id);
            Stay(guest.Base,origin+Vector2.right*1.71f);await Frames(5);
          }
        }
        if(basis=="v4.turn_soil"||basis=="v4.call_spring"){
          var from=a.current_tile.neighboursAll.First(c=>c.building==null);
          from.setTileTypes(basis=="v4.turn_soil"?TileLibrary.soil_high:TileLibrary.shallow_waters,null,true);
          var to=GroundAt(2);if(to.building!=null)to.building.removeBuildingFinal();
          to.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);point=new Vector2(to.x+.5f,to.y+.5f);
        }
        if(basis=="v4.melt_ore")MetalLot(person);
        if(basis=="v4.temper_ore")Process(a,MetalLot(person),"Ingot");
        if(basis=="v4.cast_weapon"||basis=="v4.forge_ward")Ore(person);
        if(basis=="v4.make_sheet")Give(person,ItemShapes.Silk,"桑皮");
        if(basis=="v4.fold_paper")Sheet(person);
        if(basis=="v4.paper_substitute"||basis=="v4.paper_man")
          for(int h=0;h<(basis=="v4.paper_man"?6:1);h++)Process(a,Sheet(person),"Folded");
        if(basis=="v4.distil")Process(a,Give(person,ItemShapes.Herb,"夜露草"),"Extract");
        if(basis=="v4.condense_juice")Give(person,ItemShapes.Herb,"夜露草");
        if(basis=="v4.restore_form"){
          Process(a,Process(a,Give(person,ItemShapes.Herb,"夜露草"),"Extract"),"Refined");
          Stay(b,aim);point=aim;
          Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(b,Cultiway.Content.StatusEffects.Poison,12,a);
        }
        if(basis=="v4.separate"){
          var mineral=MetalLot(person);var form=Static("Crafting.NaturalForm","Create",true,2,4,2,2,3,1);
          mineral.GetComponent<MaterialLot>().Part="ore.crystal";
          mineral.GetComponent<MaterialLot>().NaturalCode=(int)Read(form,"Code");
        }
        if(basis=="v4.trace_item"||basis=="v4.bear_omen"||basis=="v4.gather_ore"||
           (i>=6&&Read(definition,"Role").ToString()=="Support"&&!help)){
           var end=origin+Vector2.right*2.81f;
           guest=Client(person,end);Stay(guest.Base,end);
           var mineral=MetalLot(guest);
           if(basis=="v4.gather_ore")mineral.GetComponent<MaterialLot>().Structure|=MaterialStructure.Metal;
           await RunFor(.18f);Stay(guest.Base,end);a.clearAttackTarget();point=end;
           if(i>=6&&basis!="v4.share_gold"&&basis!="v4.sign_note"){
             Check(Perform(person)&&NotesOf(person).House?.Client==guest.Base.id,"未受雇 "+basis);
             if(basis=="v4.assay"||basis=="v4.price_lot"||basis=="v4.swap_stock"){
               MetalLot(person);
               if(basis=="v4.price_lot"||basis=="v4.swap_stock")Check((bool)Static(V4+"ImmortalArts","Estimate",person,true,false),"未鉴");
               if(basis=="v4.swap_stock"){
                 Check((bool)Static(V4+"ImmortalArts","Estimate",person,true,true),"未估");
                 DaysOfWork(person);Check(Perform(person),"未锻");DaysOfWork(person);Check(Perform(person),"未淬");
                 var parcel=MetalLot(guest);parcel.GetComponent<MaterialLot>().Units=100;
               }
             }
             if(basis=="v4.reclaim_gold"||basis=="v4.broken_word")
               Check((bool)Static("Crafting.TradePractice","Margin",person,true,-2),"未担保");
           }
        }
        if(basis=="v4.guard_patron"||basis=="v4.forge_ward"){Stay(b,aim);point=aim;}
