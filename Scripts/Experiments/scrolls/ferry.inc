 // 试招员在同一片曲岸上把两门实法放在一起。起手时点和所学由试场指定，移动、伤损、友军和隐身依现场决定。
 const string piece="__SCENE__",basis="v4.__FIRST__",reply="__REPLY__";
 int tier=2;
 int slot=__SLOT__;
 bool empty=piece=="image",reveal=piece=="lamp",block=(piece=="thread"||piece=="clash")&&slot==1;
 float gap=__GAP__f;
 float offset=empty?gap-3.68f:gap*.5f;
 aim=center+Vector2.right*offset;
 origin=aim-Vector2.right*gap;
 Vector2 at=empty?center:reveal&&slot==1?center+new Vector2(-.43f,-2.3f):aim;
 Vector2 step=piece=="edge"?Vector2.right:piece=="dodge"&&slot==3?Vector2.down:Vector2.up;
 Vector2 away=empty?center:reveal?aim:reply=="v4.side_shade_step"?aim+step*2.67f:origin;
 for(int x=-5;x<=5;x++)for(int y=-4;y<=4;y++){
    var site=GroundAt(x,y);
    if(site.hasBuilding())site.building.removeBuildingFinal();
    site.setTileTypes(TileLibrary.soil_low,block&&x==0&&Math.Abs(y)<2?TopTileLibrary.wall_iron:TopTileLibrary.grass_low,true);
 }
 map.buildings.checkContainer();
 lens=__LENS__f;
 lookAt=center+Vector2.up*1.09f;
 Lock(camera);
 var first=Adept(__ROLE__,tier);int foeTier=__CHALLENGER__;var second=Adept(__FOE__,foeTier);
 var a=first.Base;var b=second.Base;
 b.setKingdom(map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild));
 Check(b.kingdom!=a.kingdom,"原本同一方");
 foreach(var u in new[]{a,b}){
    u.addTrait("super_health");u.setStatsDirty();u.updateStats();
    u.setHealth(u.getMaxHealth());u.data.stamina=100;
 }
 Stay(a,origin);Stay(b,aim);
 a.checkFlipAgainstTargetPosition(aim);b.checkFlipAgainstTargetPosition(origin);
 a.addAggro(b);b.addAggro(a);
 Learn(first,basis);
 if(reply!="")Learn(second,reply);
 await Frames(4);
 var forward=ResolveMove(first,basis);
 var backward=reply!=""?ResolveMove(second,reply):default;
 if(piece=="eyes")second.GetCultisys<Xian>().wakan=new[]{0f,3f,40f}[slot];
 var eye=second.GetCultisys<Xian>().wakan;
 int initialA=a.getHealth(),initialB=b.getHealth();
 var orderLog=new List<object>();
 var steps=new List<object>();
 var sceneCasts=new List<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>();
 string signature="";
 bool Concealed()=>CombatMark.HasStatus(b,Cultiway.Content.StatusEffects.Concealed);
 bool firstTaken=false,secondTaken=reply=="";
 double startTime=map.getCurWorldTime(),clock=0;
 float largest=0;
 void Use(ActorExtend who,ActiveAbilityHandle skill,string code,Vector2 point,bool self=false){
   var unit=who.Base;
   var goal=new ActiveAbilityTarget(self?unit:null,point,attackKingdom:unit.kingdom);
   float initial=who.GetCultisys<Xian>().wakan;
   bool can=ActiveAbilityService.CanUse(who,skill,goal);
   bool use=ActiveAbilityService.TryUse(who,skill,goal,ActiveAbilityUseOrigin.Script);
   float due=initial-who.GetCultisys<Xian>().wakan;
   orderLog.Add(new{code,person=unit.id,can,use,due,clock});
   Check(can==use&&(use||due==0),"受理状态不符 "+code+" / "+due);
   if(!use)return;
   var shot=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>()
       .Single(c=>c.Definition==code&&Read(c,"Caster")==unit);
   sceneCasts.Add(shot);
 }
 var echoes=new List<object>();
 bool wave=false;
 void Report(){
    if(empty&&!wave)wave=sceneCasts.Any(q=>q.Definition==reply&&Read(q,"strike")!=null);
    if(empty&&sceneCasts.Count>0){
        var ally=sceneCasts[0].Facts.FirstOrDefault(x=>x.Phase.Contains("Arrived")&&x.Target>0).Target;
        if(ally>0&&map.units.get(ally) is Actor decoy&&decoy.isAlive()){
          var pos=decoy.current_position-center;
          echoes.Add(new{clock,ally,pos.x,pos.y,height=decoy.position_height,kingdom=decoy.kingdom?.id,
              hostile=decoy.kingdom!=b.kingdom,health=decoy.getHealth()});
        }
    }
    float delta=Vector2.Distance(b.current_position,aim);
    largest=Mathf.Max(largest,delta);
    var place=b.current_position-center;
    string mark=Mathf.RoundToInt(place.x*100)+"/"+Mathf.RoundToInt(place.y*100)+"/"+Concealed();
    if(signature==mark)return;
    signature=mark;
    steps.Add(new{clock,hidden=Concealed(),place.x,place.y,delta});
 }
 int limit=0;
 Config.paused=false;
 while(++limit<422){
   if(!firstTaken&&clock>=__LEAD__d){Use(first,forward,basis,at);firstTaken=true;}
   if(!secondTaken&&clock>=__DELAY__d){Use(second,backward,reply,away,reply=="v4.veil_self");secondTaken=true;}
   await Game.NextFrame();
   clock=map.getCurWorldTime()-startTime;
   if(clock>=frameNo*.05d){Collect();Report();}
   if(clock>__END__d&&sceneCasts.All(c=>c.Finished))break;
 }
 Config.paused=true;
 var marks=sceneCasts.SelectMany(c=>c.Facts.Select(m=>new{
    id=c.Definition,t=Math.Round(m.WorldTime-startTime,3),action=m.Phase,target=m.Target,hp=m.HealthLost,
    x=m.Point.x-center.x,y=m.Point.y-center.y,z=m.Height,amount=m.Strength})).OrderBy(m=>m.t).ToArray();
 var row=new{piece,slot,foeTier=second.GetCultisys<Xian>().CurrLevel,wave,echoes,basis,id=basis,reply,title="__TITLE__",tier,start=0,frameNo,elapsed=clock,camera=lens,
    rise=lookAt.y-center.y,setup=new[]{origin.x-center.x,origin.y-center.y,aim.x-center.x,aim.y-center.y},
    mark=new[]{at.x-center.x,at.y-center.y},actor=a.id,victim=b.id,eye,remains=second.GetCultisys<Xian>().wakan,
    history=orderLog,steps,largest,hidden=Concealed(),moved=Vector2.Distance(b.current_position,aim),
    paid=5000-first.GetCultisys<Xian>().wakan,hpA=initialA-a.getHealth(),hpB=initialB-b.getHealth(),
    ended=sceneCasts.All(c=>c.Finished),marks};
 FileOf("proof",new[]{row});
 return new{dir,piece,slot,clock,orderLog,largest,row.hidden,row.moved,row.hpA,row.hpB,row.ended};
}finally{Config.paused=true;Time.captureFramerate=rate;if(capture)ReleaseView();}
}catch(Exception detail){return new{dir,error=detail.ToString()};}
