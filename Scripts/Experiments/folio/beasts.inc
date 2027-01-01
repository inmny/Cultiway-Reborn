// 预置场地、境界与三类血脉。新法术未写入天赋，仍经本人正式领悟、负担妖力。
ActorExtend Animal(string shape,int n=0){
 var unit=map.units.createNewUnit(shape,GroundAt(-4),pAdultAge:true,pSpawnWithItems:false);
 map.units.checkContainer();unit.setName("山泽灵兽"+n);
 unit.addTrait("super_health");unit.setStatsDirty();unit.updateStats();unit.setHealth(unit.getMaxHealth());
 Ready(unit,center-Vector2.right*39);
 return unit.GetExtend();
}
void AgeTo(ActorExtend spirit,int tier){
 spirit.GetCultisys<Yao>().level=tier;spirit.GetCultisys<Yao>().BodyStability=100;
 spirit.SetPowerLevel(Cultisyses.Yao.PowerLevels[tier]);
 spirit.MarkCultiwayStatsDirty();spirit.Base.setStatsDirty();spirit.Base.updateStats();
 spirit.Base.stats[BaseStatses.MaxYaoPower.id]=1000;
 spirit.GetCultisys<Yao>().yao_power=500;
 spirit.Base.data.stamina=100;
}
ActorExtend BeastAdept(int n,int tier){
 var spirit=Animal(new[]{"wolf","rat","chicken","turtle","snake","sheep","snake","fox","chicken"}[n],n);
 Grant(spirit,-1,-1);
 if(spirit.HasCultisys<Xian>())spirit.E.RemoveComponent<Xian>();
 if(n<6){var commoner=new YaoGenome{Version=1};commoner.EnsureLoci();spirit.GetOrAddComponent<YaoGenome>()=commoner;}
 if(n>=6){
    var gene=new YaoGenome{Version=1,PrimaryPurity=.9f,Seed=57,
      PrimaryBloodlineId=new[]{YaoBloodlines.Jiaolong,YaoBloodlines.MoonFox,YaoBloodlines.GoldenCrow}[n-6].Id};
    gene.EnsureLoci();spirit.GetOrAddComponent<YaoGenome>()=gene;
 }
 if(!spirit.HasCultisys<Yao>())Check(YaoAwakeningService.TryAwakenByRain(spirit),"真身未成 "+n+" "+tier+" "+spirit.Base.asset.id);
 AgeTo(spirit,tier);
 if(tier==4){
    YaoHumanFormService.CommitHumanForm(spirit,ref spirit.GetCultisys<Yao>());
    Check(spirit.GetComponent<YaoBody>().ActiveFormId==YaoFormIds.HumanForm,"化形不成 "+n);
    AgeTo(spirit,tier);
 }
 return spirit;
}
