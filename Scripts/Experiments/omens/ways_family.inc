// 预置同一部本门心法，三代各自用斗气冲关，第二代先读口诀再结印。
var edition=Tome(CultivateMethods.Standard,"归藏养锋篇");
var family=new[]{e,Human(Here(1),0,"杜惊秋"),Human(Here(2),0,"顾小舟")};
var notes=typeof(ActorExtend).Assembly.GetType("Cultiway.Core.Knowledge.StudyNotes").GetMethod("Read",F);
object Page(ActorExtend actor,string code)=>((IEnumerable)notes.Invoke(null,new object[]{actor})).Cast<object>().Single(x=>(string)Read(x,"Key")==code);
WayBond Pair(ActorExtend a)=>((WayLedger)Ledger(a)).Links.Single();
var stages=new List<string>();
for(int j=0;j<3;j++){
 var p=family[j];var a=p.Base;
 if(j>0){a.joinKingdom(nation);a.setCulture(chief.culture);a.joinLanguage(chief.language);a.joinCity(city);}
 a.clearAttackTarget();a.cancelAllBeh();
 p.GetOrAddComponent<ElementRoot>()=new ElementRoot(new float[]{0,3,2,0,0,0,0,0});
 Cultisyses.Xian.GrantToRealm(p,3-j);
 p.Master(edition,90);p.SetMainCultibook(edition);p.AddMainCultibookMastery(90);
 Grant(p,-1,0);Way("SetPace",p,WayPace.Alternate);Way("Choose",p,Cultisyses.Xian);
}
bool Take(ActorExtend parent,ActorExtend child)=>Enumerable.Range(0,40).Any(_=>parent.TryRecruit(child));
Check(Take(e,family[1]),"未收徒 "+e.CanRecruit()+"/"+e.GetMainCultibookMastery());
Check(Take(family[1],family[2]),"二代收徒失败");
void Prove(ActorExtend a){
 var body=a.Base;
 for(int j=0;j<25&&a.GetCultisys<Knight>().level<3;j++){
  Way("Practised",a,Cultisyses.Xian,1f,null,null);
  Way("Practised",a,Cultisyses.Knight,1f,null,null);
  if(j<5)continue;
  body.setStatsDirty();body.updateStats();
  a.GetCultisys<Xian>().wakan=body.stats[BaseStatses.MaxWakan.id];
  int before=a.GetCultisys<Knight>().level;
  a.GetCultisys<Knight>().practice.Record(before,100);a.GetCultisys<Knight>().vigor=body.stats[BaseStatses.MaxVigor.id];
  var result=Cultisyses.Knight.TryAdvanceNaturally(a);
  stages.Add(result.Code+"/"+result.Reason);
 }
 Check(Pair(a).Depth>=3,"未成 "+string.Join(",",stages)+" "+Newtonsoft.Json.JsonConvert.SerializeObject(Ledger(a)));
 body.setStatsDirty();body.updateStats();a.GetCultisys<Xian>().wakan=body.stats[BaseStatses.MaxWakan.id];a.GetCultisys<Knight>().vigor=body.stats[BaseStatses.MaxVigor.id];
 Check((bool)Way("WriteBook",a,false)&&Pair(a).Written==null,"预览改写书目");
 if(a==e)Way("Visit",a);
 else Check((bool)Way("WriteBook",a,true),"改订未成");
 Check(Pair(a).Written!=null&&!(bool)Way("WriteBook",a,true),"成书或防重 "+Newtonsoft.Json.JsonConvert.SerializeObject(Ledger(a)));
}
Prove(e);
Check(SectRules.CanFoundSect(e),"开山不符 "+SectTraits.HasFoundingResidenceStrategy(who)+" "+e.GetCultisys<Xian>().level);
var school=WorldboxGame.I.Sects.BuildSect(who);
Check(school!=null&&Pair(e).Shelf==school.id&&school.Scriptures.BookIds.Count>=2,"祖本未入阁 "+school?.Scriptures.BookIds.Count+" "+Pair(e).Shelf+" id="+school?.id+" member="+e.sect?.id+" can="+Cultiway.Content.Sects.SectScripturePolicy.CanContribute(who,school));
for(int j=1;j<3;j++){
 var teacher=family[j-1];var student=family[j];var text=Page(teacher,Pair(teacher).Written);
 var lesson=Enum.Parse(T("Knowledge.Lesson"),j==1?"Lecture":"Tuition");
 bool Teach()=>(bool)Static("Knowledge.Scholarship","Receive",student,text,teacher,lesson);
 Check(Teach()&&!Teach(),"传书或重领 "+j+" "+student.sect?.id+" "+teacher.sect?.id);
 Check(Pair(student).Depth==0&&Pair(student).Worked==0&&Pair(student).Teacher==teacher.Base.id&&!((bool)Way("WriteBook",student,true)),"读诀继承功力");
 Prove(student);
}
var ids=family.Select(x=>x.Base.id).ToArray();var keys=family.Select(x=>Pair(x).Written).ToArray();
