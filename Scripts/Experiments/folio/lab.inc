ActorExtend SkillStudent(int path,int tier=3){
 var owner=Adept(path,tier);EquipSchool(owner,path);return owner;
}
Config.setWorldSpeed("x1",false);
WorldLawLibrary.world_law_hunger.toggle(false);WorldLawLibrary.world_law_disasters_nature.toggle(false);
var lockStats=new BaseStats();lockStats.addTag("frozen_ai");
var quiet=Cultiway.ModClass.L.StatusEffectLibrary.get("Cultiway.Bench")??Cultiway.Core.Libraries.StatusEffectAsset.StartBuild("Cultiway.Bench").SetStats(lockStats).SetDuration(500).Build();
void Rest(Actor actor,Vector2 spot){
 Ready(actor,spot);Cultiway.Content.Combat.CombatStatusEffects.ApplyStatus(actor,quiet,500,actor);
 actor.setHealth(actor.getMaxHealth());actor.clearAttackTarget();
}
Cultiway.Content.Visuals.PixelFx.PixelWorldCast Dispatch(ActorExtend person,string id,Vector2 aim){
 Learn(person,id);
 var h=ResolveMove(person,id);
 if(!ActiveAbilityService.TryUse(person,h,new ActiveAbilityTarget(null,aim,attackKingdom:person.Base.kingdom),ActiveAbilityUseOrigin.Script))return null;
 return Flying().Cast<Cultiway.Content.Visuals.PixelFx.PixelWorldCast>().SingleOrDefault(x=>x.Definition==id&&Read(x,"Caster")==person.Base);
}
