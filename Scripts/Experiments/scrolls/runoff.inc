// 一条实地山脊平移到北边或南边。参照组平地，不改同伴站位。
int side=__SIDE__;
lens=7.81f;lookAt=center+Vector2.up*.43f;
try{
 await Fix();Time.captureFramerate=20;
 for(int u=-5;u<=5;u++)for(int v=-6;v<=6;v++){
    var plot=GroundAt(u,v);
    if(plot.hasBuilding())plot.building.removeBuildingFinal();
    if(side!=0&&v==side*2&&Math.Abs(u)<=1)plot.setTileTypes(TileLibrary.mountains,null,true);
    else plot.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
 }
 var owner=Adept(1,2);var pivot=owner.Base;
 var north=Human(GroundAt(0,4),1,"隔山").Base;
 var south=Human(GroundAt(0,-4),1,"临水").Base;
 origin=center+Vector2.left*2.6f;Stay(pivot,origin);
 foreach(var patient in new[]{north,south}){
   patient.setKingdom(pivot.kingdom);
   Stay(patient,center+Vector2.up*(patient==north?3.59f:-3.59f));
   Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(patient,Cultiway.Content.StatusEffects.Poison,19f,pivot);
 }
 string basis="v4.wash_circle";Learn(owner,basis);
 string id=ComposeArt(new{Rules=3,Basis=basis,Affixes=new[]{"full_breath","gather_force_deep"}});
 Learn(owner,id);
 await Frames(4);Focus(owner);
 bool Sick(Actor who)=>Cultiway.Content.Combat.CombatStatusEffects.HasStatus(who,Cultiway.Content.StatusEffects.Poison);
 Check(Sick(north)&&Sick(south),"未先中毒");
 double began=map.getCurWorldTime();
 Check(ActiveAbilityService.TryUse(owner,ResolveMove(owner,id),new ActiveAbilityTarget(null,center,attackKingdom:pivot.kingdom),ActiveAbilityUseOrigin.Script),"未受理");
 var trial=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().First(c=>c.Definition==id);
 Config.paused=false;
 int limit=0;
 while((map.getCurWorldTime()-began<2.2||!trial.Finished)&&limit++<230){
   await Game.NextFrame();
   if(map.getCurWorldTime()-began>=frameNo*.05)Collect();
 }
 Config.paused=true;
 var stamps=trial.Facts.Select(m=>new{t=m.WorldTime-began,action=m.Phase,m.Target,x=m.Point.x-center.x,y=m.Point.y-center.y}).ToArray();
 var washed=stamps.Where(m=>m.action.Contains("StatusCleared")).Select(m=>m.Target).ToArray();
 var row=new{id,basis,side,ended=trial.Finished,n=Sick(north),s=Sick(south),north=north.id,south=south.id,washed,marks=stamps,start=0,frameNo,tier=2,camera=lens,rise=lookAt.y-center.y};
 FileOf("proof",new[]{row});
 Check(row.ended&&row.n==(side==1)&&row.s==(side==-1)&&washed.Contains(north.id)==!row.n&&washed.Contains(south.id)==!row.s,
   "浪头与断毒不符 "+Newtonsoft.Json.JsonConvert.SerializeObject(row));
 return new{dir,row.n,row.s,row.washed,frameNo,side};
}finally{Config.paused=true;Time.captureFramerate=rate;ReleaseView();}
