   // 落桥之后只给路人指定对岸。走哪块地、能否通行和收桥的时点由游戏结算。
   var artwork=((IEnumerable)Read(events,"Works")).Cast<object>().Single(work=>(long)Read(work,"Holder")==a.id);
   long workId=(long)Read(artwork,"Id"),holder=a.id,carrier=(long)Read(artwork,"Building");
   object FindWork()=>((IEnumerable)Read(events,"Works")).Cast<object>().SingleOrDefault(work=>(long)Read(work,"Id")==workId);
   WorldTile Tile(int key)=>map.GetTile(key%MapBox.width,key/MapBox.width);
   var route=(int[])((int[])Read(artwork,"Path")).Clone();
   int hop=route[1]-route[0],beforeId=route[0]-hop,goalId=route[route.Length-1]+hop;
   var walker=map.units.createNewUnit("human",Tile(beforeId),pAdultAge:true,pSpawnWithItems:false);
   map.units.checkContainer();
   Ready(walker,new Vector2(beforeId%MapBox.width+.5f,beforeId/MapBox.width+.5f));
   int AtFoot()=>Mathf.FloorToInt(walker.current_position.x)+MapBox.width*Mathf.FloorToInt(walker.current_position.y);
   int DeckCount()=>route.Count(k=>Tile(k).top_type==TopTileTypes.SpiritCauseway);
   string Floor(int cell)=>Tile(cell).main_type.id+"/"+Tile(cell).top_type?.id;
   walker.setName("行脚客");
   long guest=walker.id;
   double cutAt=map.getCurWorldTime()-began;
   int cut=frameNo;
   float remainder=Energy(person,i);
   string store=await Save();
   for(int modeIndex=0;modeIndex<4;modeIndex++){
      bool changed=modeIndex>=2,lift=modeIndex==2;
      if(modeIndex>0){
         await Load(store);
         Config.setWorldSpeed("x1",false);
         Time.captureFramerate=20;
         foreach(var pane in panels)if(pane)pane.enabled=false;
         Lock(camera);await Frames(3);
         start=frameNo;
         for(int j=0;j<cut;j++)
             System.IO.File.Copy(System.IO.Path.Combine(dir,j.ToString("D5")+".jpg"),
                 System.IO.Path.Combine(dir,(frameNo++).ToString("D5")+".jpg"));
         walker=map.units.get(guest);
         a=map.units.get(holder);
         person=a.GetExtend();
      }
      walker.makeWait(60f);
      var stamp=FindWork();
      int[] present=stamp==null?Array.Empty<int>():(int[])Read(stamp,"Path");
      var identity=new { author=stamp==null?0:(long)Read(stamp,"Author"), stampOwner=stamp==null?0:(long)Read(stamp,"Holder"),
         source=stamp==null?0:(long)Read(stamp,"Building"),site=stamp==null?-1:(int)Read(stamp,"Site"),
         grade=stamp==null?0:(int)Read(stamp,"Stage"),decks=DeckCount(),ink=stamp==null?0D:(double)Read(stamp,"Supply"),
         same=route.SequenceEqual(present),power=Energy(person,i),cross=AtFoot() };
      FileOf("bank"+modeIndex,identity);
      Check(stamp!=null&&identity.decks==route.Length&&identity.same&&identity.cross==beforeId,"桥面、路径或路人有变");
      began=map.getCurWorldTime()-cutAt;
      double Age()=>map.getCurWorldTime()-began;
      double sent=-1,workChanged=-1,over=-1,vanish=-1;
      int lastCell=-1,lastDeck=-1;
      string accepted="";
      var seenCells=new List<int>();
      var changeLog=new List<object>();
      Config.paused=false;
      for(int n=0;n<322;n++){
         await Game.NextFrame();
         double time=Age();
         var cell=AtFoot();
         if(sent<0&&time-cutAt>.48){
            sent=time;
            walker.cancelAllBeh();walker.stopMovement();walker.clearWait();
            accepted=walker.goTo(Tile(goalId)).ToString();
         }
         if(changed&&workChanged<0&&cell==route[1]){
            workChanged=time;
            if(lift){
               map.buildings.get(carrier).removeBuildingFinal();
               map.buildings.checkContainer();
            }
            else Tile(route[0]).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
         }
         int left=DeckCount();
         if(cell!=lastCell||left!=lastDeck){
            if(cell!=lastCell)seenCells.Add(cell);
            var currentWork=FindWork();
            changeLog.Add(new{time,cell,left,fading=currentWork!=null&&(bool)Read(currentWork,"Fading"),
                gone=currentWork==null||(bool)Read(currentWork,"Destroyed"),walking=walker.is_moving});
            lastCell=cell;lastDeck=left;
         }
         if(changed&&vanish<0&&left==0)vanish=time;
         if(over<0&&cell==goalId){
            over=time;walker.makeWait(1.2f);
         }
         if(time>=(frameNo-start)*.05)Collect();
         if(over>0&&time>over+.91&&(!changed||vanish>0)||time>cutAt+6.54)break;
      }
      Config.paused=true;
      var finalWork=FindWork();
      int leftOnPaper=finalWork==null?0:((int[])Read(finalWork,"Path")).Length;
      var row=new{modeIndex,workId,carrier,guest,holder,route,beforeId,goalId,start,frameNo,elapsed=Age(),sent,accepted,workChanged,
         seenCells,changeLog,over,vanish,leftOnPaper,identity,remainder,
         surfaces=route.Select(Floor).ToArray(),decks=DeckCount(),dry=Tile(route[0]).top_type==TopTileLibrary.grass_low,
         bodyAlive=walker!=null&&walker.isAlive(),arrived=AtFoot(),cutAt,cut,id,basis,paid,net=energy-Energy(person,i),tier,marks,ended,
         title=Heading(id),span,camera=framed,rise=upward};
      films.Add(row);
      FileOf("proof",films);
   }
   return new{dir,cut,cutAt,workId,carrier,guest};
