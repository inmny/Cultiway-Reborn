// 本项直接预置九转，再验证自然结婴。
for(int j=0;j<9;j++)Cultisyses.Xian.GrantNextMinor(e);
Check(log.Twin==null&&log.Assisted==0&&log.Links.Count==1,"授予冒充自然双丹");
var path=Cultisyses.Xian;
var history=new List<string>();
for(int turn=0;turn<50&&!e.HasComponent<Yuanying>();turn++){
 who.setStatsDirty();who.updateStats();
 e.GetCultisys<Yao>().yao_power=who.stats[BaseStatses.MaxYaoPower.id];
 e.GetCultisys<Xian>().wakan=who.stats[BaseStatses.MaxWakan.id];
 float before=e.GetCultisys<Yao>().yao_power;
 path.QueryProgression(e);
 Check(e.GetCultisys<Yao>().yao_power==before,"预览扣费");
 var result=path.TryAdvanceNaturally(e);
 history.Add(result.Code+"/"+result.Reason);
}
Check(log.Twin?.Share>0&&e.HasComponent<Yuanying>()&&log.Assisted>0,"未结双婴 "+string.Join(",",history)+" "+Newtonsoft.Json.JsonConvert.SerializeObject(log));
float main=e.GetComponent<Yuanying>().strength,share=log.Twin.Share;
Check(Math.Abs(main-4*share)<.001,"心神不守恒");
