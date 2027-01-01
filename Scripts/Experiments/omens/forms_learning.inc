Cultisyses.Xian.GrantToRealm(e,2);
bool horizon=false;
string[] book=horizon?new[]{"v4.sun_crow","v4.moon_eclipse","v4.venom_moth","v4.fold_space","v4.day_break","v4.black_tide",
 "v4.lob_stone","v4.rolling_stone","v4.rolling_cobble","v4.rock_palm","v4.thunder_palm"}:new[]{"v4.fire_serpent","v4.wind_curtain","v4.fire_curtain","v4.water_veil","v4.ice_screen","v4.spirit_screen"};
foreach(string idSkill in book)Learn(e,idSkill);
bool HasArt(ActorExtend person){
 var moves=new List<ActiveAbilityHandle>();ActiveAbilityService.Collect(person,moves);
 return book.All(k=>moves.Any(x=>x.EntryId==k));
}
