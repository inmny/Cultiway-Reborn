if(key=="revive_ally"){
 Civic(p,5);var friend=Human(tile,2,"归客");Civic(friend,5);
 friend.Base.data.age_overgrowth+=45;friend.GetOrAddComponent<XianBase>()=new XianBase{jing=1,qi=1,shen=1};
 long original=friend.Base.id;Hit(friend,b,friend.Base.getMaxHealth()*3);friend.Base.checkDeath();
 Config.paused=false;await Game.WaitUntil(()=>map.units.get(original)==null,1400);Config.paused=true;
 await RunFor(.32f);aim=(Vector3)Read(Pending()[original],"Point");Stay(a,origin);Ready(b,center+Vector2.right*44);
}
if(key=="spirit_intake"||key=="cleanse_miasma"||key=="fivefold_ray"){
 aim=center+Vector2.right*2;
 p.GetCultisys<Xian>().wakan=300;
 for(int i=-21;i<=21;i++)for(int j=-21;j<=21;j++){
    var site=GroundAt(i+2,j);if(site==null)continue;
    if(key=="cleanse_miasma")WorldWakanService.SetDirty(site.tile_id,300);
    else WorldWakanService.SetClean(site.tile_id,WorldWakanService.DefaultCleanBackground+260);
 }
 WorldWakanService.SetClean(tile.tile_id,49);
}
if(key=="yesterday"){
 Stay(b,end);Learn(peer,"v4.wind_step");reply=ResolveMove(peer,"v4.wind_step");answerAt=.56;
}
if(key=="time_stop"){
 aim=center;Stay(b,center+Vector2.right*4.87f);
 Learn(peer,"v4.fireball");reply=ResolveMove(peer,"v4.fireball");answerAt=.05;
}
if(key=="black_hole")aim=end-Vector2.right*1.61f;
if(key=="sun_crow"||key=="day_break")Apply(b,Cultiway.Content.StatusEffects.Concealed);
if(key=="return_origin"||key=="hungry_void")Apply(b,Cultiway.Content.StatusEffects.HasteBlessing);
if(key=="water_veil"||key=="wind_curtain"||key=="fire_curtain"){
 for(int u=-3;u<=1;u++)for(int w=-12;w<=12;w++)GroundAt(u,w).setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,true);
 aim=origin+Vector2.right*2.4f;Learn(peer,"v4.spirit_blade");reply=ResolveMove(peer,"v4.spirit_blade");answerAt=.48;
}
if(key=="restore_land"){
 origin=aim-Vector2.right*3;Stay(a,origin);
 Ready(b,center+Vector2.right*44);
 Cultiway.Content.Combat.SkillV4.WorldInfluence.Select(2);
 Cultiway.Content.Combat.SkillV4.WorldInfluence.Rules.Threshold=1.1f;
 Cultiway.Content.Combat.SkillV4.WorldInfluence.Rules.Allowed &= ~Cultiway.Content.Combat.SkillV4.WorldImpact.Recover;
 foreach(var ruleHistory in new[]{WorldLawLibrary.world_law_gaias_covenant,WorldLawLibrary.world_law_grow_grass,WorldLawLibrary.world_law_biome_overgrowth,WorldLawLibrary.world_law_vegetation_random_seeds})
   if(ruleHistory.isEnabled())ruleHistory.toggle(false);
 for(int dy=-2;dy<=2;dy++)for(int dx=0;dx<5;dx++)GroundAt(dx,dy).setTileTypes(TileLibrary.hills,null,true);
 var smith=Adept(4,4);Stay(smith.Base,origin+Vector2.up*.45f);
 Learn(smith,"v4.hanging_blade");await Frames(3);
 Check(ActiveAbilityService.TryUse(smith,ResolveMove(smith,"v4.hanging_blade"),order,ActiveAbilityUseOrigin.Script),"未能落剑");
 await RunFor(1.65f);
 Ready(smith.Base,center-Vector2.right*43);
 WorldTile scar=null;float best=999f;
 for(int x=0;x<5;x++)for(int y=-2;y<=2;y++){
   var candidate=GroundAt(x,y);float distance=(x-2)*(x-2)+y*y;
   if(distance>=best||!Cultiway.Content.Combat.SkillV4.WorldInfluence.CanRepair(candidate))continue;
   scar=candidate;best=distance;
 }
 if(scar!=null){
   tile=scar;aim=new Vector2(scar.x+.5f,scar.y+.5f);
   Stay(a,center-Vector2.right*1.17f);
 }
 Check(Cultiway.Content.Combat.SkillV4.WorldInfluence.CanRepair(tile),"未曾留下可修战损 "+tile.main_type?.id+" "+tile.top_type?.id+" "+Cultiway.Content.Combat.SkillV4.WorldInfluence.Pending+" "+tile.isOnFire()+" "+tile.isFrozen());
}
if(key=="ally_portal"||key=="spirit_summon"){
 Ready(b,center+Vector2.right*44);
 if(key=="ally_portal"){
   aim+=Vector2.right;scale=7.55f;
   Stay(b,origin+Vector2.right*1.8f);b.clearAttackTarget();a.clearAttackTarget();
 }
}
if(key=="spring_well"||key=="spring_ring"){
  aim=center+Vector2.right*.5f;
  Stay(a,aim-Vector2.right*2.41f);Stay(b,aim);a.clearAttackTarget();b.clearAttackTarget();
  origin=a.current_position;
  // 同一镜位与站位，保留四位不同距离的伤者。术的内外沿随修为自然变化。
  patients.Add(a);
  foreach(var radius in new[]{3.65f,5.51f,8.44f}){
     var wounded=Human(GroundAt(3),1,"问药");
     wounded.Base.setKingdom(a.kingdom);
     Stay(wounded.Base,aim+new Vector2(.99f,.14f)*radius);
     patients.Add(wounded.Base);
  }
}
if(key=="nurture"){
 Ready(b,center+Vector2.right*44);b=map.units.createNewUnit(Actors.Plant.id,tile,pAdultAge:true);map.units.checkContainer();
 b.data.set("cultiway.nature.1",0);b.data.set("cultiway.plant.variety","grass.leaf");
 b.data.set("cultiway.lotus.bloom",0f);b.data.set("cultiway.lotus.regrow",0f);
}
if(key=="first_aid"){Apply(a,Cultiway.Content.StatusEffects.Poison);aim=a.current_position;}
if(key=="break_cast"){Learn(peer,"v4.spirit_screen");reply=ResolveMove(peer,"v4.spirit_screen");answerAt=.17;}
if(key=="stoke"){BeginBrew(a);aim=a.current_position;}
if(key=="petrify"||key=="charm"){aim=origin+Vector2.right*4;Stay(b,aim);}
order=new ActiveAbilityTarget(key=="petrify"||key=="charm"||key=="homing_volley"?b:null,aim,attackKingdom:a.kingdom);
