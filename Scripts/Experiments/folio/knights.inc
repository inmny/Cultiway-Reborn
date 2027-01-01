// 铁兵器均来自原物品库。只定种族、境界和流派，受理、足路和归还照常进行。
const string GuardId="Cultiway.KnightTechnique.";
string[] groups={"sword","spear","shield","axe","hammer","bow"};
string[] arms={"sword_iron","spear_iron","cultiway_iron_shield","axe_iron","hammer_iron","bow_iron"};
var styles=new[]{KnightStyles.Duelist,KnightStyles.Lancer,KnightStyles.ShieldBearer,KnightStyles.Guardian,KnightStyles.Guardian,KnightStyles.Bowman};
void Issue(Actor a,string code){
 if(a.hasWeapon())a.equipment.weapon.takeAwayItem();
 if(code!=null)a.equipment.setItem(map.items.generateItem(AssetManager.items.get(code),pTries:0,pActor:a),a);
 a.setStatsDirty();a.updateStats();
}
ActorExtend Adept(int i,int tier){
 int n=i<6?i:i%6;
 var holder=Human(GroundAt(-3),0,"骑士"+n);
 if(holder.HasCultisys<Xian>())holder.E.RemoveComponent<Xian>();
 holder.Base.addTrait("super_health");
 Grant(holder,-1,tier);Issue(holder.Base,arms[n]);
 holder.SetPowerLevel(Cultisyses.Knight.PowerLevels[tier]);holder.Base.setHealth(holder.Base.getMaxHealth());
 KnightStyleMasteryService.Master(holder,styles[n]);KnightTechniqueSkills.LearnStyle(holder,styles[n]);
 holder.GetCultisys<Knight>().vigor=holder.Base.stats[BaseStatses.MaxVigor.id];
 Ready(holder.Base,center-Vector2.right*30);return holder;
}
Actor Dummy(Vector2 position){
 var foe=Human(GroundAt(3),0,"比试者").Base;
 foe.addTrait("super_health");foe.setStatsDirty();foe.updateStats();foe.setHealth(foe.getMaxHealth());
 foe.setKingdom(map.kingdoms_wild.get(AssetManager.actor_library.get("wolf").kingdom_id_wild));
 Ready(foe,position);return foe;
}
bool Attack(ActorExtend holder,ActiveAbilityHandle handle,Actor enemy)=>
 ActiveAbilityService.TryUse(holder,handle,new ActiveAbilityTarget(enemy,enemy.current_position,attackKingdom:holder.Base.kingdom),ActiveAbilityUseOrigin.Script);
bool Locked(long id)=>(bool)typeof(ActorExtend).Assembly.GetType("Cultiway.Core.Visuals.ActorActions.ActorActionControl").GetMethod("IsBusy",F,null,new[]{typeof(long)},null).Invoke(null,new object[]{id});
