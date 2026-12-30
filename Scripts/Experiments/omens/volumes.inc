// 仅预置书版与读到的页数，两路工时、材料和领悟交由游戏。
CultibookAsset Tome(CultivateMethodAsset path,string title,PracticeClause? clause=null)
 =>Cultiway.Content.Libraries.Manager.CultibookLibrary.AddDynamic(new CultibookAsset{
  id=Guid.NewGuid().ToString(),Name=title,FinalStats=new BaseStats(),
  CultivateMethodId=path.id,Clause=clause,Lines=new byte[]{0,1,2}});
bool SetAides(ActorExtend person,params CultibookAsset[] pages)
 =>(bool)Static("ManualTraining","SetAids",person,pages.Select(p=>p.id).ToArray(),true);
void StudyTwo(ActorExtend person,CultibookAsset main,CultibookAsset extra){
 person.Master(main,90);person.SetMainCultibook(main);person.AddMainCultibookMastery(90);
 Check(!SetAides(person,extra),"读未学过的书");
 person.Master(extra,26);
 Check(SetAides(person,extra),"承载不足 "+extra.Name);
 Way("SetPace",person,WayPace.Alternate);
}
void PractiseDays(ActorExtend a,float n=10){
 var ctx=new CultivationTriggerContext(a,CultivationTriggerKind.ActiveTick,CultivationActivityKind.EnvironmentalMeditation,WorldCalendar.DaySeconds*n);
 Check(CultivateMethods.TryDispatch(in ctx),"无实修 "+a.Base.getName());
}
void Sessions(ActorExtend a,int count){
 for(int j=0;j<count;j++){
  a.GetCultisys<Xian>().wakan=0;
  PractiseDays(a,15);
 }
}
