// 同一支点，触点、格挡、松手均由世界自己产生。
var failed=new List<string>();
bool Has(Actor a,StatusEffectAsset asset)=>Cultiway.Content.Combat.CombatStatusEffects.HasStatus(a,asset);
void Apply(Actor a,StatusEffectAsset asset)=>Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(a,asset,12f,a);
try{
 lens=6.18f;lookAt=center+Vector2.up*.75f;await Fix();Time.captureFramerate=20;
 foreach(var line in new string[]{__TAPES__}){
  var fields=line.Split('/');
  int sample=int.Parse(fields[0]);string school=fields[1],basis=fields[2];tier=int.Parse(fields[3]);
  var words=fields[4].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
  string key=basis.Substring(3);
  int index=Array.IndexOf(elements,school);
  float scale=__COURSE__?7.58f:6.18f;
  var p=Adept(Math.Max(0,index),tier);var a=p.Base;
  var peer=Adept(1,2);var b=peer.Base;
  b.addTrait("super_health");b.setStatsDirty();b.updateStats();
  origin=center-Vector2.right*3.6f;end=center+Vector2.right*2.5f;
  var tile=GroundAt(2);var supply=GroundAt(-4);
  tile.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
  supply.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
  bool allied=" exchange draw_metal borrow_hour veil_mist leach ally_portal spring_well spring_ring ".Contains(" "+key+" ");
  b.setKingdom(allied?a.kingdom:map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild));
  Stay(a,origin);Stay(b,end);
  if(!allied){a.addAggro(b);b.addAggro(a);}
  Vector2 aim=end;ActiveAbilityHandle reply=default;double answerAt=999;bool fired=false;
  var order=new ActiveAbilityTarget(null,aim,attackKingdom:a.kingdom);
  var patients=new List<Actor>();
  __CHOOSE__
  float rise=__COURSE__?1.31f:.75f;
  if(__COURSE__){
    scale=school switch{"earth"=>9.61f,"fire"=>9.51f,"yang"=>9.43f,"wind"=>9.74f,
      "chaos"=>9.73f,"metal"=>9.61f,"poison"=>9.91f,"space"=>9.91f,_=>8.92f};
  }
  if(__COURSE__){
    rise=school switch{"earth"=>3.17f,"fire"=>2.61f,"wind"=>2.27f,"lightning"=>2.43f,"metal"=>2.51f,"yin"=>2.51f,_=>1.97f};
    scale=Math.Max(scale,school switch{"earth"=>12.73f,"wind"=>11.83f,"metal"=>10.78f,"lightning"=>11.45f,"yin"=>10.73f,"ice"=>10.87f,_=>9.73f});
  }
  else {
    rise=1.17f;
    if(" peak_seal thunder_cloud lightning_lane sky_spiral blizzard_vortex day_break fire_tornado bramble_grove sun_crow ".Contains(" "+key+" ")){
       rise=key=="thunder_cloud"?3.83f:2.81f;scale=key=="peak_seal"?11.79f:10.87f;
    } else if(" spring_well spring_ring moon_eclipse frost_bank fireball poison_pool miasma_nest lightning_lane return_origin sinkhole wind_eye mud_pool wind_curtain fire_curtain water_veil rift ground_shade venom_brew black_tide exorcise homing_volley gold_mail ".Contains(" "+key+" "))scale=8.57f;
  }
  if(key=="spring_well"||key=="spring_ring"){scale=15.73f;rise=.61f;}
  if(key=="wind_curtain"||key=="fire_curtain"||key=="water_veil"){scale=11.83f;rise=1.59f;}
  if(key=="spirit_intake")scale=15.91f;
  if(key=="fivefold_ray")scale=10.91f;
  if(key=="fulgur_net"||key=="sky_fence"||key=="ice_cell"||key=="bramble_grove"||key=="well_prison"||key=="yesterday"||key=="time_stop"||key=="black_hole")scale=9.71f;
  // 按全组最外一圈取景。上沿给向上发展的风云留白，中心在地面的术要留足前缘。
  if (!__COURSE__) {
    switch(key) {
      case "hungry_void":case "sinkhole":
        scale=14.73f;rise=.51f;break;
      case "sky_fence":case "fulgur_net":case "black_hole":case "frost_bank":
        scale=13.82f;rise=.92f;break;
      case "poison_pool":case "mud_pool":case "black_tide":
        scale=11.89f;rise=.78f;break;
      case "blizzard_vortex":
        scale=14.26f;rise=1.43f;break;
      case "sky_spiral":case "fire_tornado":
        scale=13.19f;rise=4.36f;break;
      case "time_stop":case "moon_eclipse":case "rift":case "wind_eye":
        scale=10.77f;rise=1.15f;break;
    }
  }
  lookAt=center+Vector2.up*rise;lens=scale;Lock(camera);
  string slot=__COURSE__?(tier>0?"tier":"opening"):basis;
  string id=basis;
  if(__COURSE__&&tier>0)id=Initiate(p,index,tier);
  else{
    Learn(p,id);
    if(words.Length>0){id=ComposeArt(new{Rules=3,Basis=id,Affixes=words}); Learn(p,id);}
  }
  var h=ResolveMove(p,id);await Frames(4);
  if(key=="spring_well"||key=="spring_ring"){
    foreach(var patient in patients.Append(b))patient.setHealth(Math.Max(3,patient.getMaxHealth()/2));
    Check(a.getHealth()<a.getMaxHealth()&&b.getHealth()<b.getMaxHealth(),"开场伤势不对");
  }
  var changes=new List<object>();
  int start=frameNo,health=b.getHealth(),life=a.getHealth();int lastA=life,lastB=health;
  float before=p.GetCultisys<Xian>().wakan;
  bool ok=ActiveAbilityService.TryUse(p,h,order,ActiveAbilityUseOrigin.Script);
  float paid=before-p.GetCultisys<Xian>().wakan;
  var cast=Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().FirstOrDefault(x=>x.Definition==id&&Read(x,"Caster")==a);
  if(!ok||cast==null)failed.Add(key+" "+tier+" "+fields[4]+" "+ActiveAbilityService.ResolveControlState(p,h).BlockReason+" "+ok);
  else{
   double began=map.getCurWorldTime();Config.paused=false;int k=0;
   float minimum=key=="ally_portal"?9.31f:key=="time_stop"?4.67f:key=="spirit_summon"?6.1f:__COURSE__?2.37f:1.78f;
   while((map.getCurWorldTime()-began<minimum||!(bool)Read(cast,"Ended"))&&k++<580){
    await Game.NextFrame();
    var age=map.getCurWorldTime()-began;
    if(!fired&&age>answerAt)fired=ActiveAbilityService.TryUse(peer,reply,new ActiveAbilityTarget(null,key=="yesterday"?end+Vector2.right*2.44f:key=="break_cast"?b.current_position:a.current_position,attackKingdom:b.kingdom),ActiveAbilityUseOrigin.Script);
    if((key=="spring_well"||key=="spring_ring")&&(lastA!=a.getHealth()||lastB!=b.getHealth())){
        lastA=a.getHealth();lastB=b.getHealth();
        changes.Add(new{t=age,lastA,lastB,ma=a.getMaxHealth(),mb=b.getMaxHealth()});
    }
    if(age>=(frameNo-start)*.05)Collect();
   }
   Config.paused=true;
   var marks=cast.Facts.Select(x=>new{t=Math.Round(x.WorldTime-began,3),action=x.Phase,hp=x.HealthLost,target=x.Target,point=new[]{x.Point.x-center.x,x.Point.y-center.y,x.Height},amount=x.Strength}).ToArray();
   bool ended=(bool)Read(cast,"Ended");
   float moved=Vector2.Distance(b.current_position,aim);
   string[] outcome=marks.Select(e=>e.action.Split(' ').Skip(1).FirstOrDefault()??e.action).Distinct().ToArray();
   Check(Read(manager,"FocusedInstanceId")==null,"试招偏离主界");
   evidence.Add(new{sample,words,scale,camera=lens,rise,school,slot,tier,main=true,version=2,practiced=p.GetCultisys<Xian>().level,moved,outcome,
    health,life,changes,recipient=b.id,caster=a.id,
    patients=patients.Select(x=>new{x.id,hp=x.getHealth(),total=x.getMaxHealth(),x=x.current_position.x-center.x,y=x.current_position.y-center.y}).ToArray(),home=new[]{origin.x-center.x,origin.y-center.y},goal=new[]{aim.x-center.x,aim.y-center.y},
    target=new[]{b.current_position.x-center.x,b.current_position.y-center.y},
    poisoned=Has(a,Cultiway.Content.StatusEffects.Poison),sick=Has(b,Cultiway.Content.StatusEffects.Poison),id,basis,title=Heading(id),paid,net=before-p.GetCultisys<Xian>().wakan,
    loss=health-b.getHealth(),self=life-a.getHealth(),start,frameNo,elapsed=map.getCurWorldTime()-began,ended,marks,fired,sourceTile=supply.main_type.id,finalTile=tile.main_type.id});
   FileOf("proof",evidence);
   if(key=="spring_well"||key=="spring_ring"){
       if(!marks.Any(m=>m.action.Contains("Healed")&&patients.Any(unit=>unit.id==m.target)))failed.Add(key+" 泉沿未愈");
       if(marks.Any(m=>m.action.Contains("Healed")&&m.target==b.id)!=(key=="spring_well"))failed.Add(key+" 泉心不符");
   }
   if(key=="ally_portal"&&moved>1.39f)failed.Add(key+" 未实际过门 "+moved);
   if(key=="yesterday"){
       var firstTouch=marks.FirstOrDefault(m=>m.action.StartsWith("V4 Actor ·")&&m.target==b.id);
       var pulls=marks.Where(m=>m.action.StartsWith("V4 Pulled ·")&&m.target==b.id).ToArray();
       if(!fired||firstTouch==null)failed.Add(key+" 踏步或记忆缺失");
       else{
           Vector2 savedFoot=center+new Vector2(firstTouch.point[0],firstTouch.point[1]);
           bool leave=Vector2.Distance(savedFoot,end+Vector2.right*2.44f)>=.2f;
           if(pulls.Length!=(leave?1:0)||Vector2.Distance(b.current_position,savedFoot)>.22f)
               failed.Add(key+" 按印回牵不符 "+firstTouch.point[0]+" 留步 "+moved+" 回牵 "+pulls.Length);
       }
   }
   if(key=="leach"&&(!Has(a,Cultiway.Content.StatusEffects.Poison)||Has(b,Cultiway.Content.StatusEffects.Poison)))failed.Add(key+" 未转毒");
   if(!ended||!marks.Any(x=>x.action.Contains("Released")))failed.Add(key+" "+tier+" "+fields[4]+" 未能离手或收势");
  }
  foreach(var patient in patients)if(patient!=a)Ready(patient,center-Vector2.right*42);
  Ready(a,center-Vector2.right*46);Ready(b,center+Vector2.right*46);
  tile.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);supply.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low);
 }
 return new{dir,failed,count=evidence.Count,frameNo};
}catch(Exception ex){return new{dir,error=ex.ToString()};}
finally{Config.paused=true;Time.captureFramerate=rate;ReleaseView();}
