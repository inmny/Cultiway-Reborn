// 同修脚本沿用实际操作者、法术和存档。反射只访问程序集内的入口。
object Static(string domain,string method,params object[] args){
 var k=T(domain).GetMethods(F).Single(x=>x.Name==method&&x.GetParameters().Length==args.Length);
 return k.Invoke(null,args);
}
object Way(string method,params object[] args)=>Static("Ways",method,args);
object Ledger(ActorExtend a)=>Way("Read",a);
Entity MagicSkill(ActorExtend ae,string id){
 if(ae.Base.hasWeapon())ae.Base.equipment.weapon.takeAwayItem();
 ae.Base.equipment.setItem(World.world.items.generateItem(AssetManager.items.get("white_staff"),pTries:0,pActor:ae.Base),ae.Base);
 ae.Base.setStatsDirty();ae.Base.updateStats();
 var skill=(Entity)Static("Combat.SkillV4.LearnedSpellV4Abilities","CreateMagicRecipe",id,ae.Base);
 Check(Cultiway.Core.Skills.SkillOwnershipService.Learn(ae,skill)==Cultiway.Core.Skills.SkillOwnershipResult.Added,"未学会 "+id);
 MagicKnowledgeService.Synchronize(ae);
 return skill;
}
ActiveAbilityHandle MoveOf(ActorExtend who,Entity spell){
 var moves=new List<ActiveAbilityHandle>();ActiveAbilityService.Collect(who,moves);
 return moves.Single(h=>h.Source==spell);
}
IList Flying()=>(IList)T("Visuals.PixelFx.PixelWorldCast").GetField("Active",F).GetValue(null);
void Grant(ActorExtend who,int mage,int knight){
 if(mage>=0){
  if(!who.HasCultisys<Magic>())who.NewCultisys(Cultisyses.Magic);
  Cultisyses.Magic.GrantToRealm(who,mage);
 }else if(who.HasCultisys<Magic>())who.E.RemoveComponent<Magic>();
 if(knight>=0){
  if(!who.HasCultisys<Knight>())who.NewCultisys(Cultisyses.Knight);
  Cultisyses.Knight.GrantToRealm(who,knight);
 }else if(who.HasCultisys<Knight>())who.E.RemoveComponent<Knight>();
 who.MarkCultiwayStatsDirty();who.Base.setStatsDirty();who.Base.updateStats();
 who.Base.setMana(who.Base.getMaxMana());
 if(knight>=0)who.GetCultisys<Knight>().vigor=who.Base.stats[BaseStatses.MaxVigor.id];
}
