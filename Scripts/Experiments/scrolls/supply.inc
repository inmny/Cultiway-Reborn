bool work=" transplant exchange draw_metal divert move_rock breath dissolve purify meld ".Contains(" "+key+" ");
bool ward=" gold_mail veil_mist borrow_hour heart_fire blood_oath venom_brew leach ".Contains(" "+key+" ");
bool walk=" earth_pass fire_pass storm_pass ride_gale ".Contains(" "+key+" ");
if(work||ward){b.setKingdom(a.kingdom);a.clearAttackTarget();b.clearAttackTarget();}
origin=center-Vector2.right*(walk?2:3);end=center+Vector2.right*(walk?1.5f:2);
Stay(a,origin);Stay(b,work&&key!="exchange"&&key!="draw_metal"?center+Vector2.right*43:walk?end+Vector2.right*.7f:end);
if(key=="transplant"){b=map.units.createNewUnit(Actors.Plant.id,tile,pAdultAge:true);map.units.checkContainer();Stay(b,end);}
if(key=="draw_metal"){
 var item=SpecialItemUtils.StartBuild(ItemShapes.Herb,map.getCurWorldTime(),"庚金",1000000,"human")
  .AddComponent(ItemLevel.FromValue(5)).AddComponent(new MaterialLot{Structure=MaterialStructure.Metal}).AddTag<TagIngredient>().Build();
 peer.AddSpecialItem(item);
}
if(key=="move_rock")supply.setTileTypes(TileLibrary.hills,null);
if(key=="divert")supply.setTileTypes(TileLibrary.shallow_waters,null);
if(key=="breath"||key=="blood_oath")p.GetCultisys<Xian>().wakan=20;
if(work){WorldWakanService.SetClean(tile.tile_id,1000);WorldWakanService.SetDirty(tile.tile_id,60);}
if(key=="venom_brew")Apply(a,Cultiway.Content.StatusEffects.Poison);
if(key=="leach")Apply(b,Cultiway.Content.StatusEffects.Poison);
if(key=="exorcise"||key=="sever")Apply(b,Cultiway.Content.StatusEffects.GuardBlessing);
if(key=="borrow_hour")b.attack_timer=2;
aim=key=="cold_mirror"?center:(key=="sinkhole"||key=="wind_eye"?end-Vector2.right*1.25f:end);
bool self=key=="gold_mail"||key=="heart_fire"||key=="blood_oath"||key=="venom_brew";
order=new ActiveAbilityTarget(self?a:null,self?origin:aim,attackKingdom:a.kingdom);
if(key=="cold_mirror"){Learn(peer,"v4.fireball");reply=ResolveMove(peer,"v4.fireball");answerAt=0;}
