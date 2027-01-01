        if(basis=="v4.give_stone"){
          Learn(person,"v4.settle_board");
          await Frames(3);
          Check(ActiveAbilityService.TryUse(person,ResolveMove(person,"v4.settle_board"),new ActiveAbilityTarget(null,aim,attackKingdom:a.kingdom),ActiveAbilityUseOrigin.Script),"设棋失败");
          await RunFor(1.13f);
          a.setHealth(a.getMaxHealth()/2);point=aim+new Vector2(1.49f,1.49f);
        }
        if(basis=="v4.finish_word"||basis=="v4.erase_word"||basis=="v4.paint_bridge"){
          bool river=basis=="v4.paint_bridge";
          if(river)for(int dy=-4;dy<=4;dy++)GroundAt(-1,dy).setTileTypes(TileLibrary.shallow_waters,null);
          for(int n=0;n<(river?2:1);n++){
            Check((bool)Call(events,"Inscribe",person,true,false),"未能预写第 "+n+" 笔");
            map.buildings.checkContainer();
          }
          point=origin;
        }
        if(basis=="v4.in_picture"){
          for(int n=0;n<3;n++){
            Check((bool)Call(events,"Inscribe",person,true,false),"画境缺第 "+n+" 笔");
            map.buildings.checkContainer();
          }
          Call(events,"ReconcileWorks",manager);
          var hanging=((IList)Read(events,"Works")).Cast<object>().Single(w=>(long)Read(w,"Holder")==a.id);
          var entrance=map.buildings.get((long)Read(hanging,"Building"));
          Stay(a,entrance.current_position+Vector2.left);point=a.current_position;
        }
