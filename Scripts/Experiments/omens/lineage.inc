// 预置书版和已学深度，版内收支始终取正式生成表。
CultibookAsset Volume(CultivateMethodAsset origin,int index){
 var pair=Call(origin,"Lesson",index);
 var definition=(PracticeClause)Read(pair,"Item1");
 return Cultiway.Content.Libraries.Manager.CultibookLibrary.AddDynamic(new CultibookAsset{
  id=Guid.NewGuid().ToString(),Name=((string)Read(pair,"Item2")).Localize(),FinalStats=new BaseStats(),
  CultivateMethodId=origin.id,Clause=definition,Lines=new byte[]{0,1,2}});
}
object RunStatic(string type,string name,params object[] values)=>T(type).GetMethod(name,F).Invoke(null,values);
void Days(double n)=>World.world.map_stats.world_time+=WorldCalendar.DaySeconds*n;
void Complete(ActorExtend e)=>RunStatic("PracticeShares","CompleteLot",e);
Actor Partner(ActorExtend e)=>(Actor)RunStatic("YaoBeasts.SpiritBond","Other",e.Base);
ActorExtend House(int index){
 var e=Human(ground,2,"守关人"+index);
 ReadBook(e,Volume(CultivateMethods.KillAbsorb,index));Focus(e);return e;
}
long Source(ActorExtend e,int element=2){
 var dead=Human(ground,1,"来客");
 var values=new float[8];values[element]=2;
 dead.GetOrAddComponent<ElementRoot>()=new ElementRoot(values);
 dead.GetOrAddComponent<XianBase>()=new XianBase{jing=1,qi=1,shen=1};
 long id=dead.Base.id;
 Die(dead,e);
 return id;
}
void Progress(ActorExtend owner,float amount)=>RunStatic("ManualTraining","Progress",owner,Enum.Parse(T("PracticeEvent"),"Rest"),amount);
IDictionary Links()=> (IDictionary)Read(events,"Ties");
object Link(ActorExtend pupil)=>Links()[pupil.Base.id];
ManualStudy Study(ActorExtend owner)=>owner.GetComponent<ActorCultibookState>().Notes.Current;
CultibookAsset Begin(ActorExtend teacher,ActorExtend pupil,int index){
 Focus(teacher);Focus(pupil);
 var learned=Volume(CultivateMethods.Standard,index);ReadBook(teacher,learned);
 pupil.E.AddRelation(new MasterApprenticeRelation{Master=teacher.E,Intimacy=90,RelationTypeId=MasterApprenticeTypes.Nominal.id});
 var entry=RunStatic("Knowledge.Scholarship","MethodPage",learned,100f);
 Check((bool)RunStatic("Knowledge.Scholarship","Receive",pupil,entry,teacher,Enum.Parse(T("Knowledge.Lesson"),"Tuition")),"亲授失败");
 Check(Link(pupil)!=null,"未立约 "+pupil.GetMainCultibook()?.Name+" "+teacher.GetCultisys<Xian>().wakan);
 return learned;
}
