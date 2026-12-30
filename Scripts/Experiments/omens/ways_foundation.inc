// 预置门前修为与交替经历。正式结婴走自然判定，不写结婴结果。
Grant(e,-1,-1);
e.E.RemoveComponent<Xian>();
Check(YaoAwakeningService.TryAwakenByRain(e),"预置妖身");
Cultisyses.Yao.GrantToRealm(e,1);e.GetCultisys<Yao>().MinorLevel=YaoSetting.QuenchBloodSteps;
Cultisyses.Yao.GrantToRealm(e,2);
e.NewCultisys(Cultisyses.Xian);Cultisyses.Xian.GrantToRealm(e,2);
who.setStatsDirty();who.updateStats();
Check(YaoCoreService.TryStartPreparation(e),"妖躯准备");
Cultisyses.Yao.GrantNextRealm(e);
Check(e.HasComponent<YaoCore>()&&e.HasComponent<Jindan>(),"缺双丹");
Way("SetPace",e,WayPace.Alternate);
for(int turn=0;turn<10;turn++){
 Way("Practised",e,Cultisyses.Yao,1f,null,null);
 Way("Practised",e,Cultisyses.Xian,1f,null,null);
}
var log=(WayLedger)Ledger(e);
