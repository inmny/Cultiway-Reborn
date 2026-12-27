var method=CultivateMethods.KillAbsorb;
var rule=(PracticeClause)Read(Read(method,"Teaching"),"Item1");
var volume=Cultiway.Content.Libraries.Manager.CultibookLibrary.AddDynamic(new CultibookAsset{
 id=Guid.NewGuid().ToString(),Name="赤河换骨经",FinalStats=new BaseStats(),CultivateMethodId=method.id,Clause=rule,Lines=new byte[]{0,1,2}});
void Teach(ActorExtend e){
 e.Master(volume,100);e.SetMainCultibook(volume);e.AddMainCultibookMastery(100);
 e.Base.finishScale();e.Base.finishStatusEffect("invincible");e.Base.cancelAllBeh();e.Base.stopForce();e.Base.stopMovement();
 e.Base.setStatsDirty();e.Base.updateStats();e.Base.setHealth(e.Base.getMaxHealth());
}
void Hit(ActorExtend e, Actor from,float amount){
 var impact=ElementComposition.Static.Iron;
 e.Base.finishStatusEffect("invincible");e.Base.attackedBy=from;
 e.GetHit(amount,ref impact,from,AttackType.Other,ignore_damage_reduction:true,attacker_power_level_override:20f);
}
PracticeReserve Balance(ActorExtend e)=>(PracticeReserve)(T("PracticeShares").GetMethod("Read",F).Invoke(null,new object[]{e})??default(PracticeReserve));
void Die(ActorExtend victim,ActorExtend attacker){
 victim.Base.attackedBy=attacker.Base;
 victim.Base.data.health=0;
 victim.Base.checkDeath();
 Check(!victim.Base.isAlive(),"没有实际死亡");
}
var revive=T("Combat.SkillV4.ReviveAllyV4");
IDictionary Pending()=>(IDictionary)revive.GetField("deaths",F).GetValue(null);
int Parts(ActorExtend e)=>e.GetItems().Count(x=>x.HasComponent<MaterialLot>());
