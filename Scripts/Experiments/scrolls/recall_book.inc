   double began=map.getCurWorldTime();
   double position()=>map.getCurWorldTime()-began;
   long owner=a.id,visitor=b.id,serial=cast.Id;
   Vector2 targetEnd=end+Vector2.right*2.44f;
   Config.paused=false;
   for(int frame=0;frame<240;frame++){
       await Game.NextFrame();
       double now=position();
       if(!fired&&now>answerAt)
           fired=ActiveAbilityService.TryUse(peer,reply,new ActiveAbilityTarget(null,targetEnd,attackKingdom:b.kingdom),ActiveAbilityUseOrigin.Script);
       if(now>=(frameNo-start)*.05)Collect();
       if(fired&&now>=__AT__&&Vector2.Distance(b.current_position,targetEnd)<.05)break;
       if(now>2.1)break;
   }
   Config.paused=true;
   double cutAt=position();
   int cut=frameNo;
   var prefix=cast.Facts.Select(e=>new{t=e.WorldTime-began,action=e.Phase,target=e.Target,hp=e.HealthLost,
        x=e.Point.x-center.x,y=e.Point.y-center.y,n=e.Strength}).ToArray();
   float reserved=p.GetCultisys<Xian>().wakan;
   var traveller=b.current_position;
   float first=traveller.x-center.x;
   var draft=Call(cast,"CaptureFlight");
   var pending=draft==null?null:Read(draft,"Delayed")as IList;
   FileOf("pending",new{fired,cutAt,first,found=draft!=null,pending=pending?.Count,prefix});
   Check(fired&&pending?.Count==1,"脚印不是一个待决动作");
   string archive=await Save();
   var results=new List<object>();
   foreach(bool readBack in new[]{false,true}){
      if(readBack){
          await Load(archive);Config.setWorldSpeed("x1",false);Time.captureFramerate=20;
          foreach(var panel in panels)if(panel)panel.enabled=false;
          Lock(camera);await Frames(3);
          start=frameNo;
          for(int j=0;j<cut;j++)System.IO.File.Copy(System.IO.Path.Combine(dir,j.ToString("D5")+".jpg"),
              System.IO.Path.Combine(dir,(frameNo++).ToString("D5")+".jpg"));
          a=map.units.get(owner);b=map.units.get(visitor);p=a.GetExtend();
          cast=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().Single(c=>c.Id==serial&&c.Definition==id);
      }
      began=map.getCurWorldTime()-cutAt;
      float current=p.GetCultisys<Xian>().wakan;
      var savedPosition=b.current_position;
      float drift=Vector2.Distance(savedPosition,traveller);
      var cause=new List<object>();
      void Inspect(){
        var side=Read(cast,"Side")as Kingdom;
        bool actual=Cultiway.Core.Skills.Effects.SkillTargetRelationResolver.IsHostile(a,b,side);
        bool common=Cultiway.Core.Skills.Effects.SkillTargetRelationResolver.IsSharedHostile(a,b,side);
        int bodies=((IEnumerable)Call(cast,"Opponents",end,10f,0L)).Cast<object>().Count();
        cause.Add(new{time=position(),a=a.kingdom?.asset?.id,side=side?.asset?.id,b=b.kingdom?.asset?.id,actual,common,bodies,
          listed=a.isInAggroList(b),x=b.current_position.x-center.x,hp=b.getHealth(),mad=b.hasTrait("madness")});
      }
      Inspect();
      var warnings=new List<object>();
      int prior=cast.Facts.Count;
      var brush=Read(cast,"Visuals");
      if(Read(brush,"echoes") is IEnumerable traces)
          foreach(object trace in traces){
              if((Read(trace,"Pattern")as Delegate)?.Method.Name!="FootInTime")continue;
              var echoPoint=(Vector2)Read(Read(trace,"Pose"),"At");
              double remaining=(float)Read(trace,"At")+(float)Read(trace,"Duration")-(float)Read(brush,"Clock");
              warnings.Add(new{x=echoPoint.x-center.x,y=echoPoint.y-center.y,remaining});
          }
      Config.paused=false;
      for(int frame=0;frame<480;++frame){
          await Game.NextFrame();
          if(position()>=(frameNo-start)*.05)Collect();
          if(!cast.Finished&&position()-cutAt>=.16*cause.Count)Inspect();
          if(position()>2.84&&cast.Finished)break;
      }
      Config.paused=true;
      var marks=prefix.Concat(cast.Facts.Skip(prior).Select(e=>new{t=e.WorldTime-began,action=e.Phase,target=e.Target,hp=e.HealthLost,
          x=e.Point.x-center.x,y=e.Point.y-center.y,n=e.Strength})).ToArray();
      var row=new{basis,id,title=Heading(id),readBack,cutAt,cut,serial,owner,visitor,current,reserved,drift,first,paid,agent=targetEnd.x-center.x,
        net=before-p.GetCultisys<Xian>().wakan,continued=savedPosition.x-center.x,finish=b.current_position.x-center.x,
        start,frameNo,cause,marks,warnings,loss=health-b.getHealth(),tier,camera=lens,rise,elapsed=position(),ended=cast.Finished};
      results.Add(row);
      FileOf("proof",results);
   }
   return new{dir,cutAt,serial,visitor,first};
